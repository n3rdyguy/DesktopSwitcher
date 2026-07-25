using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;
using VirtualDesktop;

namespace DesktopSwitcher
{
    internal static class Program
    {
        // Keep a strong reference so the OS mutex is not released while the app runs.
        private static Mutex? _singleInstanceMutex;

        /// <summary>
        /// Signaled by a new instance so the running instance can dispose tray icons and exit cleanly.
        /// Manual-reset: new instance Sets, then Resets after the old process is gone.
        /// </summary>
        internal static EventWaitHandle? ShutdownRequestEvent;

        private const string SingleInstanceMutexName = "Local\\DesktopSwitcher_SingleInstance_v1";
        private const string ShutdownEventName = "Local\\DesktopSwitcher_ShutdownRequest_v1";

        private const int GracefulExitWaitMs = 4000;
        private const int KillWaitMs = 4000;

        [STAThread]
        static void Main()
        {
            Settings.Load();
            Logger.Init();
            Logger.Info("Main() entered");

            if (!TryTakeSingleInstance())
            {
                Logger.Warn("Could not obtain single-instance lock after cleaning leftover processes — exiting");
                MessageBox.Show(
                    "Desktop Switcher could not start cleanly.\n\n" +
                    "Another copy may still be running or locked.\n" +
                    "End DesktopSwitcher.exe in Task Manager and try again.\n\n" +
                    "Log file:\n" + Logger.LogPath,
                    "Desktop Switcher",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Warning);
                return;
            }

            ApplicationConfiguration.Initialize();
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);

            // Catch unhandled exceptions so they don't show ugly .NET crash popups
            Application.ThreadException += (sender, e) => HandleGlobalException(e.Exception);
            AppDomain.CurrentDomain.UnhandledException += (sender, e) => HandleGlobalException(e.ExceptionObject as Exception);

            try
            {
                Logger.Enter("Startup COM probe (Desktop.Count)");
                int test = Desktop.Count;
                Logger.Exit("Startup COM probe (Desktop.Count)", "Count=" + test);
            }
            catch (Exception ex)
            {
                Logger.Error("Failed to initialize Virtual Desktop access", ex);
                MessageBox.Show(
                    "Failed to initialize Virtual Desktop access.\n\n" +
                    "This app uses internal Windows APIs that work on Windows 10.\n" +
                    "Error: " + ex.Message + "\n\n" +
                    "Make sure you have multiple virtual desktops created (use Task View or Win+Ctrl+D).\n\n" +
                    "Log file:\n" + Logger.LogPath,
                    "DesktopSwitcher - Error",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Error);
                ReleaseSingleInstance();
                return;
            }

            Logger.Info("Starting tray application context");
            try
            {
                Application.Run(new TrayAppContext());
                Logger.Info("Application.Run returned (app shutting down)");
            }
            finally
            {
                ReleaseSingleInstance();
                try { ShutdownRequestEvent?.Dispose(); } catch { }
                ShutdownRequestEvent = null;
            }
        }

        /// <summary>
        /// Ensure we are the only running copy. Asks the previous instance to dispose tray icons
        /// and exit; hard-kills only if it does not leave; refreshes the shell tray for ghost icons.
        /// </summary>
        private static bool TryTakeSingleInstance()
        {
            try
            {
                EnsureShutdownEvent();
                // Clear any stale signal so we do not shut ourselves down right after start.
                try { ShutdownRequestEvent?.Reset(); } catch { }

                ReplaceOtherInstances();

                for (int attempt = 0; attempt < 6; attempt++)
                {
                    if (TryAcquireMutex())
                    {
                        // Ready for the next re-launch to signal us.
                        try { ShutdownRequestEvent?.Reset(); } catch { }
                        return true;
                    }

                    if (attempt == 0 || attempt == 2 || attempt == 4)
                        ReplaceOtherInstances();

                    Thread.Sleep(250);
                }

                return false;
            }
            catch (Exception ex)
            {
                // Prefer running if the mutex cannot be created.
                Logger.Warn("Single-instance mutex failed (continuing anyway): " + ex.Message);
                return true;
            }
        }

        private static void EnsureShutdownEvent()
        {
            if (ShutdownRequestEvent != null)
                return;
            try
            {
                ShutdownRequestEvent = new EventWaitHandle(
                    initialState: false,
                    mode: EventResetMode.ManualReset,
                    name: ShutdownEventName);
            }
            catch (Exception ex)
            {
                Logger.Warn("Could not create shutdown event: " + ex.Message);
                ShutdownRequestEvent = null;
            }
        }

        private static bool TryAcquireMutex()
        {
            try
            {
                _singleInstanceMutex?.Dispose();
            }
            catch { /* ignore */ }
            _singleInstanceMutex = null;

            try
            {
                var mutex = new Mutex(initiallyOwned: true, SingleInstanceMutexName, out bool createdNew);
                if (createdNew)
                {
                    _singleInstanceMutex = mutex;
                    return true;
                }

                // Another process still owns it.
                try { mutex.Dispose(); } catch { }
                return false;
            }
            catch (AbandonedMutexException)
            {
                // Previous owner died without releasing — we now own it.
                try
                {
                    _singleInstanceMutex = new Mutex(initiallyOwned: true, SingleInstanceMutexName, out bool createdNew);
                    if (!createdNew)
                    {
                        try
                        {
                            if (_singleInstanceMutex.WaitOne(0))
                                return true;
                        }
                        catch (AbandonedMutexException)
                        {
                            return true;
                        }
                        return false;
                    }
                    return true;
                }
                catch (AbandonedMutexException)
                {
                    return true;
                }
            }
        }

        /// <summary>
        /// 1) Signal running instance to hide/dispose NotifyIcons and exit.
        /// 2) Wait for it to leave.
        /// 3) Hard-kill stragglers.
        /// 4) Nudge the notification area so ghost icons from Kill disappear.
        /// </summary>
        private static void ReplaceOtherInstances()
        {
            var others = GetOtherDesktopSwitcherProcesses();
            if (others.Count == 0)
                return;

            Logger.Info("Found " + others.Count + " other DesktopSwitcher process(es); requesting graceful exit (tray cleanup)");

            // Ask living instances to dispose tray icons on the UI thread, then Application.Exit.
            SignalGracefulShutdown();

            if (WaitForProcessesExit(others, GracefulExitWaitMs))
            {
                Logger.Info("Previous instance(s) exited after graceful shutdown request");
                DisposeProcessList(others);
                // Shell usually removes icons on clean Dispose; still refresh in case of lag.
                RefreshNotificationArea();
                return;
            }

            Logger.Warn("Previous instance did not exit in time — forcing kill (may leave ghost tray icons briefly)");
            foreach (Process p in others)
            {
                try
                {
                    if (p.HasExited)
                        continue;
                    Logger.Warn($"Killing leftover DesktopSwitcher PID={p.Id}");
                    p.Kill(entireProcessTree: true);
                    if (!p.WaitForExit(KillWaitMs))
                        Logger.Warn($"PID={p.Id} did not exit within {KillWaitMs}ms after Kill");
                    else
                        Logger.Info($"Killed leftover process PID={p.Id}");
                }
                catch (Exception ex)
                {
                    Logger.Warn($"Could not kill DesktopSwitcher PID={p.Id}: " + ex.Message);
                }
            }

            DisposeProcessList(others);
            // Ghost icons (process died without NIM_DELETE) — sweep the tray with synthetic mouse moves.
            RefreshNotificationArea();
        }

        private static void SignalGracefulShutdown()
        {
            try
            {
                EnsureShutdownEvent();
                if (ShutdownRequestEvent != null)
                {
                    ShutdownRequestEvent.Set();
                    Logger.Info("Signaled graceful shutdown event for other instance(s)");
                    return;
                }
            }
            catch (Exception ex)
            {
                Logger.Warn("Signal graceful shutdown failed: " + ex.Message);
            }

            // Fallback: open by name if our handle is missing
            try
            {
                using var ev = EventWaitHandle.OpenExisting(ShutdownEventName);
                ev.Set();
                Logger.Info("Signaled graceful shutdown via OpenExisting");
            }
            catch (WaitHandleCannotBeOpenedException)
            {
                Logger.Info("No shutdown event listener (old build or already gone)");
            }
            catch (Exception ex)
            {
                Logger.Warn("OpenExisting shutdown signal failed: " + ex.Message);
            }
        }

        private static List<Process> GetOtherDesktopSwitcherProcesses()
        {
            var list = new List<Process>();
            int selfPid = Process.GetCurrentProcess().Id;
            string? selfPath = null;
            try { selfPath = Process.GetCurrentProcess().MainModule?.FileName; } catch { /* ignore */ }

            Process[] all;
            try
            {
                all = Process.GetProcessesByName("DesktopSwitcher");
            }
            catch (Exception ex)
            {
                Logger.Warn("Could not enumerate DesktopSwitcher processes: " + ex.Message);
                return list;
            }

            foreach (Process p in all)
            {
                try
                {
                    if (p.Id == selfPid)
                    {
                        p.Dispose();
                        continue;
                    }

                    try
                    {
                        string? otherPath = p.MainModule?.FileName;
                        if (selfPath != null && otherPath != null &&
                            !string.Equals(selfPath, otherPath, StringComparison.OrdinalIgnoreCase))
                        {
                            Logger.Info($"Skipping PID={p.Id} (different path: {otherPath})");
                            p.Dispose();
                            continue;
                        }
                    }
                    catch
                    {
                        // MainModule can throw; keep process for kill-by-name.
                    }

                    list.Add(p);
                }
                catch
                {
                    try { p.Dispose(); } catch { }
                }
            }

            return list;
        }

        private static bool WaitForProcessesExit(List<Process> processes, int timeoutMs)
        {
            if (processes.Count == 0)
                return true;

            var sw = Stopwatch.StartNew();
            while (sw.ElapsedMilliseconds < timeoutMs)
            {
                bool anyAlive = false;
                foreach (Process p in processes)
                {
                    try
                    {
                        if (!p.HasExited)
                        {
                            anyAlive = true;
                            break;
                        }
                    }
                    catch
                    {
                        // Treat as gone
                    }
                }
                if (!anyAlive)
                    return true;
                Thread.Sleep(100);
            }
            return false;
        }

        private static void DisposeProcessList(List<Process> processes)
        {
            foreach (Process p in processes)
            {
                try { p.Dispose(); } catch { }
            }
            processes.Clear();
        }

        /// <summary>
        /// Windows leaves tray icons for killed processes until the pointer moves over them.
        /// Walk the notification area with WM_MOUSEMOVE so ghost icons disappear after a forced kill.
        /// </summary>
        private static void RefreshNotificationArea()
        {
            try
            {
                Logger.Info("Refreshing notification area (clear ghost tray icons)");
                IntPtr taskbar = FindWindow("Shell_TrayWnd", null);
                if (taskbar == IntPtr.Zero)
                    return;

                // Overflow chevron area (Windows 10+)
                IntPtr notify = FindWindowEx(taskbar, IntPtr.Zero, "TrayNotifyWnd", null);
                if (notify != IntPtr.Zero)
                    SweepWindowWithMouseMove(notify);

                // Toolbars that host icons (classic / expanded tray)
                SweepToolbarIcons(taskbar);

                // Overflow window (hidden icons popup) — class varies; best-effort
                IntPtr overflow = FindWindow("NotifyIconOverflowWindow", null);
                if (overflow != IntPtr.Zero)
                {
                    SweepWindowWithMouseMove(overflow);
                    SweepToolbarIcons(overflow);
                }
            }
            catch (Exception ex)
            {
                Logger.Warn("RefreshNotificationArea failed: " + ex.Message);
            }
        }

        private static void SweepToolbarIcons(IntPtr parent)
        {
            // Recurse children looking for ToolbarWindow32 (where notify icons live)
            IntPtr child = IntPtr.Zero;
            while (true)
            {
                child = FindWindowEx(parent, child, null, null);
                if (child == IntPtr.Zero)
                    break;

                var cls = new System.Text.StringBuilder(256);
                GetClassName(child, cls, cls.Capacity);
                string name = cls.ToString();
                if (name is "ToolbarWindow32" or "SysPager" or "TrayNotifyWnd" or "NotifyIconOverflowWindow")
                    SweepWindowWithMouseMove(child);

                SweepToolbarIcons(child);
            }
        }

        private static void SweepWindowWithMouseMove(IntPtr hwnd)
        {
            if (hwnd == IntPtr.Zero)
                return;
            if (!GetClientRect(hwnd, out RECT rect))
                return;

            const uint WM_MOUSEMOVE = 0x0200;
            // Step across the client area so the shell discards icons whose host process is gone.
            for (int y = 0; y <= Math.Max(rect.Bottom, 16); y += 8)
            {
                for (int x = 0; x <= Math.Max(rect.Right, 16); x += 8)
                {
                    int lParam = (y << 16) | (x & 0xFFFF);
                    SendMessage(hwnd, WM_MOUSEMOVE, IntPtr.Zero, (IntPtr)lParam);
                }
            }
        }

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern IntPtr FindWindow(string? lpClassName, string? lpWindowName);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern IntPtr FindWindowEx(IntPtr hwndParent, IntPtr hwndChildAfter, string? lpszClass, string? lpszWindow);

        [DllImport("user32.dll")]
        private static extern bool GetClientRect(IntPtr hWnd, out RECT lpRect);

        [DllImport("user32.dll")]
        private static extern IntPtr SendMessage(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern int GetClassName(IntPtr hWnd, System.Text.StringBuilder lpClassName, int nMaxCount);

        [StructLayout(LayoutKind.Sequential)]
        private struct RECT
        {
            public int Left, Top, Right, Bottom;
        }

        private static void ReleaseSingleInstance()
        {
            try
            {
                if (_singleInstanceMutex != null)
                {
                    try { _singleInstanceMutex.ReleaseMutex(); } catch { }
                    _singleInstanceMutex.Dispose();
                    _singleInstanceMutex = null;
                }
            }
            catch { /* ignore */ }
        }

        private static void HandleGlobalException(Exception? ex)
        {
            if (ex == null) return;
            Logger.Error("Unhandled exception", ex);
        }
    }

    public class TrayAppContext : ApplicationContext
    {
        private readonly List<(NotifyIcon Icon, Guid Id)> _items = new List<(NotifyIcon Icon, Guid Id)>();
        private readonly ContextMenuStrip _contextMenu;
        private readonly System.Windows.Forms.Timer _pollTimer;

        private int _lastCount = -1;
        private Guid _lastCurrentId = Guid.Empty;
        private int _pollTickCount;
        private int _consecutivePollErrors;
        private int _consecutiveComFailures;

        // Easy to tweak icon appearance
        // For maximum testing size, use very large values (e.g. 64 + 36f)
        private const int IconSize = 36;
        private const float NumberFontSize = 28f;

        // Heartbeat to the log every N polls so you can see if the UI timer is still running.
        private const int HeartbeatEveryNPolls = 20; // ~18 seconds at 900ms interval

        // While COM is down, log first failure then every Nth poll (avoid multi-MB log spam).
        private const int ComFailureLogEveryN = 20;

        // NOTE: The space *between* the numbered squares (margin in the tray)
        // is mostly controlled by Windows itself, not by this app.
        // Larger IconSize will make the squares bigger and indirectly increase
        // the visible gaps because Windows adds padding around each NotifyIcon.
        // If you want precise control over the gap between squares,
        // we would need to switch to a single combined tray icon.

        /// <summary>
        /// Shows a non-modal notification in the tray (balloon tip) instead of a blocking MessageBox popup.
        /// This is much less intrusive for a tray-only app.
        /// </summary>
        private void ShowTrayNotification(string title, string message, ToolTipIcon icon = ToolTipIcon.Info, int timeoutMs = 3000)
        {
            try
            {
                if (_items != null && _items.Count > 0)
                {
                    // Try to use an active icon if possible, otherwise the first one
                    NotifyIcon target = _items[0].Icon;
                    for (int i = 0; i < _items.Count; i++)
                    {
                        // Simple heuristic: use one near the middle or first
                        if (i == Math.Min(_items.Count / 2, _items.Count - 1))
                        {
                            target = _items[i].Icon;
                            break;
                        }
                    }
                    target.ShowBalloonTip(timeoutMs, title, message, icon);
                }
                else
                {
                    Logger.Info($"Tray notification (no icon): {title}: {message}");
                }
            }
            catch (Exception ex)
            {
                Logger.Warn("Balloon notification failed: " + ex.Message);
            }
        }

        public TrayAppContext()
        {
            Logger.Info("TrayAppContext constructor");

            // When a second instance starts it signals this event; we dispose tray icons then exit
            // so Windows does not leave ghost notification icons.
            StartShutdownListener();

            // Shared context menu for all icons
            _contextMenu = new ContextMenuStrip();
            var refreshItem = new ToolStripMenuItem("Refresh desktops");
            refreshItem.Click += (s, e) => ForceFullRefresh();
            var reverseOrderItem = new ToolStripMenuItem("Reverse tray icon order");
            reverseOrderItem.Click += (s, e) => ToggleTrayIconOrder();
            var loggingItem = new ToolStripMenuItem("Enable logging")
            {
                Checked = Settings.LoggingEnabled,
                CheckOnClick = true
            };
            loggingItem.CheckedChanged += (s, e) =>
            {
                bool on = loggingItem.Checked;
                Logger.SetLoggingEnabled(on);
                ShowTrayNotification(
                    "Desktop Switcher",
                    on ? "Logging enabled." : "Logging disabled.",
                    ToolTipIcon.Info,
                    2000);
            };
            var openLogItem = new ToolStripMenuItem("Open log folder");
            openLogItem.Click += (s, e) =>
            {
                Logger.Info("User opened log folder from menu");
                Logger.OpenLogFolder();
            };
            var exitItem = new ToolStripMenuItem("Exit");
            exitItem.Click += (s, e) => ExitApp();

            _contextMenu.Items.Add(refreshItem);
            _contextMenu.Items.Add(reverseOrderItem);
            _contextMenu.Items.Add(new ToolStripSeparator());
            _contextMenu.Items.Add(loggingItem);
            _contextMenu.Items.Add(openLogItem);
            _contextMenu.Items.Add(new ToolStripSeparator());
            _contextMenu.Items.Add(exitItem);

            // Initial creation of persistent tray icons
            try
            {
                Logger.Enter("Initial RefreshTrayIcons");
                RefreshTrayIcons();
                Logger.Exit("Initial RefreshTrayIcons", "Icons=" + _items.Count);
            }
            catch (Exception ex)
            {
                Logger.Error("Initial refresh failed", ex);
                ShowTrayNotification("Desktop Switcher", "Started with limited functionality.", ToolTipIcon.Warning);
            }

            // Poll for external changes (new desktop created, switched via Task View / hotkeys, removed)
            _pollTimer = new System.Windows.Forms.Timer { Interval = 900 };
            _pollTimer.Tick += (s, e) => CheckForChanges();
            _pollTimer.Start();
            Logger.Info("Poll timer started (interval=900ms). Heartbeat every " + HeartbeatEveryNPolls + " polls.");
        }

        private void CheckForChanges()
        {
            // If the app freezes, the last log lines before silence point at the stuck operation.
            // A missing EXIT after ENTER means that call never returned.
            try
            {
                _pollTickCount++;
                bool heartbeat = (_pollTickCount % HeartbeatEveryNPolls) == 0;

                if (heartbeat)
                    Logger.Enter("Poll heartbeat #" + _pollTickCount);

                int? count = null;
                Guid? currentId = null;
                Exception? countEx = null;
                Exception? currentEx = null;

                try
                {
                    if (heartbeat) Logger.Enter("Desktop.Count");
                    count = Desktop.Count;
                    if (heartbeat) Logger.Exit("Desktop.Count", "Count=" + count);
                }
                catch (Exception ex)
                {
                    countEx = ex;
                }

                try
                {
                    if (heartbeat) Logger.Enter("Desktop.Current.Id");
                    currentId = Desktop.Current.Id;
                    if (heartbeat) Logger.Exit("Desktop.Current.Id", "Id=" + currentId);
                }
                catch (Exception ex)
                {
                    currentEx = ex;
                }

                // Both failed: keep last-known state; do not treat as count=0 (that wiped icons in the log).
                if (count == null && currentId == null)
                {
                    LogComPollFailure(countEx ?? currentEx!);
                    if (heartbeat)
                    {
                        Logger.Exit(
                            "Poll heartbeat #" + _pollTickCount,
                            "COM down; last count=" + _lastCount + " icons=" + _items.Count);
                    }
                    return;
                }

                // Partial success: fill gaps with last good values for comparison only.
                int effectiveCount = count ?? (_lastCount >= 0 ? _lastCount : 0);
                Guid effectiveCurrent = currentId ?? _lastCurrentId;

                if (countEx != null || currentEx != null)
                {
                    // One of two calls failed — rate-limited note, still use the good value.
                    LogComPollFailure(countEx ?? currentEx!);
                }
                else if (_consecutiveComFailures > 0)
                {
                    Logger.Info(
                        "Virtual Desktop COM recovered after " + _consecutiveComFailures +
                        " failed poll(s); count=" + effectiveCount);
                    _consecutiveComFailures = 0;
                }

                if ((count != null && count.Value != _lastCount) ||
                    (currentId != null && currentId.Value != _lastCurrentId))
                {
                    Logger.Info(
                        $"Change detected: count {_lastCount}->{effectiveCount}, current {_lastCurrentId}->{effectiveCurrent}");
                    Logger.Enter("RefreshTrayIcons (from poll)");
                    RefreshTrayIcons();
                    Logger.Exit("RefreshTrayIcons (from poll)", "Icons=" + _items.Count);
                }

                if (heartbeat)
                    Logger.Exit("Poll heartbeat #" + _pollTickCount, "count=" + effectiveCount + " icons=" + _items.Count);

                _consecutivePollErrors = 0;
            }
            catch (Exception ex)
            {
                _consecutivePollErrors++;
                if (_consecutivePollErrors == 1 || (_consecutivePollErrors % ComFailureLogEveryN) == 0)
                    Logger.Warn($"Poll error #{_consecutivePollErrors} (ignored): " + ex.Message);
                // Do not show popup for normal polling glitches
            }
        }

        /// <summary>
        /// Rate-limited COM poll failure log (1st failure, then every ComFailureLogEveryN polls).
        /// </summary>
        private void LogComPollFailure(Exception ex)
        {
            _consecutiveComFailures++;
            bool shouldLog = _consecutiveComFailures == 1 ||
                             (_consecutiveComFailures % ComFailureLogEveryN) == 0;

            if (!shouldLog)
                return;

            string hr = ex is System.Runtime.InteropServices.COMException ce
                ? $" (0x{unchecked((uint)ce.ErrorCode):X8})"
                : "";
            Logger.Warn(
                "Desktop COM poll failed" + hr + " (poll-fail #" + _consecutiveComFailures +
                "; COM re-init runs automatically on RPC errors): " + ex.Message);
        }

        /// <summary>
        /// Smart refresh: only fully recreates the NotifyIcons when the number of desktops
        /// or their visual order changes. On simple switches we only update the icon bitmaps.
        /// </summary>
        private void RefreshTrayIcons()
        {
            try
            {
                Logger.Enter("Desktop.GetDesktopsInOrder");
                var ordered = Desktop.GetDesktopsInOrder();
                Logger.Exit("Desktop.GetDesktopsInOrder", "Count=" + ordered.Count);

                var newIds = ordered.Select(d => d.Id).ToList();
                int newCount = newIds.Count;

                bool countChanged = newCount != _items.Count;
                bool orderChanged = false;

                if (!countChanged)
                {
                    for (int i = 0; i < newCount; i++)
                    {
                        if (_items[i].Id != newIds[i])
                        {
                            orderChanged = true;
                            break;
                        }
                    }
                }

                if (countChanged || orderChanged)
                {
                    Logger.Info($"Full rebuild (countChanged={countChanged}, orderChanged={orderChanged})");
                    FullRebuildIcons(ordered);
                }
                else
                {
                    Logger.Info("Highlight-only update");
                    UpdateHighlights(ordered);
                }

                _lastCount = newCount;
                try { _lastCurrentId = Desktop.Current.Id; } catch { _lastCurrentId = Guid.Empty; }
            }
            catch (Exception ex)
            {
                Logger.Error("Refresh error", ex);
                // Only notify on real problems, not every transient glitch
                if (!(ex is InvalidOperationException) && !(ex is ArgumentException))
                {
                    ShowTrayNotification("Desktop Switcher", "Problem refreshing desktop list.", ToolTipIcon.Warning);
                }
            }
        }

        /// <summary>
        /// Flip shell-add order and rebuild. Windows cannot sort tray icons; we can only
        /// change the sequence in which we call NIM_ADD. The preferred direction is stored
        /// in settings so it survives restarts.
        /// </summary>
        private void ToggleTrayIconOrder()
        {
            Settings.CreateHighestNumberFirst = !Settings.CreateHighestNumberFirst;
            Settings.Save();
            Logger.Info($"Tray icon shell order toggled: CreateHighestNumberFirst={Settings.CreateHighestNumberFirst}");
            try
            {
                ForceFullRefresh();
                ShowTrayNotification(
                    "Desktop Switcher",
                    Settings.CreateHighestNumberFirst
                        ? "Tray add order: highest number first (N…1)."
                        : "Tray add order: lowest number first (1…N).",
                    ToolTipIcon.Info);
            }
            catch (Exception ex)
            {
                Logger.Error("Toggle tray order failed", ex);
            }
        }

        private void FullRebuildIcons(List<Desktop> ordered)
        {
            Logger.Enter("FullRebuildIcons");

            // Dispose old persistent icons (this is the only time we close/recreate them)
            foreach (var (icon, _) in _items)
            {
                try { icon.Visible = false; icon.Dispose(); } catch { }
            }
            _items.Clear();

            // Give the shell a moment to remove the old icons before we re-add.
            // Without this, old + new icons can interleave and look "random".
            try
            {
                Application.DoEvents();
                System.Threading.Thread.Sleep(100);
            }
            catch { /* ignore */ }

            // Windows has no public API to reorder tray icons. Order is determined by the
            // sequence of NIM_ADD and which end of the notification area receives new icons.
            // CreateHighestNumberFirst is user-togglable (right-click → Reverse tray icon order).
            int n = ordered.Count;
            var slots = new (NotifyIcon Icon, Guid Id)?[n];
            bool highestFirst = Settings.CreateHighestNumberFirst;

            Logger.Info($"Creating {n} tray icons (CreateHighestNumberFirst={highestFirst})");

            // 1) Create all icons hidden so NIM_ADD order is under our control when we show them.
            for (int i = 0; i < n; i++)
            {
                try
                {
                    var desk = ordered[i];
                    int num = i + 1;
                    var ni = CreatePersistentIcon(desk, num, showImmediately: false);
                    slots[i] = (ni, desk.Id);
                }
                catch (Exception ex)
                {
                    Logger.Warn("Failed to create icon for desktop " + (i + 1) + ": " + ex.Message);
                }
            }

            // 2) Reveal in the configured shell order (each Visible=true ≈ NIM_ADD / show).
            if (highestFirst)
            {
                for (int i = n - 1; i >= 0; i--)
                    ShowTraySlot(slots, i);
            }
            else
            {
                for (int i = 0; i < n; i++)
                    ShowTraySlot(slots, i);
            }

            for (int i = 0; i < n; i++)
            {
                if (slots[i] is { } item)
                    _items.Add(item);
            }

            try { UpdateHighlights(ordered); } catch (Exception ex) { Logger.Warn("UpdateHighlights after rebuild failed: " + ex.Message); }
            Logger.Exit("FullRebuildIcons", "Icons=" + _items.Count);
        }

        private static void ShowTraySlot((NotifyIcon Icon, Guid Id)?[] slots, int index)
        {
            if (slots[index] is not { } item) return;
            try
            {
                Logger.Info($"  shell-show Desktop {index + 1} Id={item.Id}");
                item.Icon.Visible = true;
                Application.DoEvents();
                System.Threading.Thread.Sleep(40);
            }
            catch (Exception ex)
            {
                Logger.Warn($"shell-show Desktop {index + 1} failed: " + ex.Message);
            }
        }

        private NotifyIcon CreatePersistentIcon(Desktop desk, int num, bool showImmediately = true)
        {
            Guid id = desk.Id;

            NotifyIcon ni;
            try
            {
                ni = new NotifyIcon
                {
                    Visible = showImmediately,
                    Icon = CreateDesktopIcon(num, false),
                    Text = $"Desktop {num}",
                    ContextMenuStrip = _contextMenu
                };
            }
            catch (Exception ex)
            {
                Logger.Error("NotifyIcon creation failed for desktop " + num, ex);
                throw;
            }

            ni.MouseClick += (sender, e) =>
            {
                if (e.Button == MouseButtons.Left)
                {
                    try
                    {
                        Logger.Enter("Switch click Desktop " + num + " Id=" + id);
                        var target = Desktop.FromId(id);
                        if (target != null)
                        {
                            Logger.Enter("MakeVisible Desktop " + num);
                            target.MakeVisible();
                            Logger.Exit("MakeVisible Desktop " + num);
                            UpdateHighlightsOnly();
                            Logger.Exit("Switch click Desktop " + num, "ok");
                        }
                        else
                        {
                            Logger.Warn("FromId returned null for " + id);
                            Logger.Exit("Switch click Desktop " + num, "target null");
                        }
                    }
                    catch (Exception ex)
                    {
                        Logger.Error("Switch failed for desktop " + num, ex);
                        ShowTrayNotification("Desktop Switcher", "Could not switch to that desktop right now.", ToolTipIcon.Warning);
                    }
                }
            };

            return ni;
        }

        private void UpdateHighlights(List<Desktop> ordered)
        {
            Guid currId;
            try { currId = Desktop.Current.Id; } catch (Exception ex) { Logger.Warn("UpdateHighlights: Current.Id failed: " + ex.Message); return; }

            for (int i = 0; i < _items.Count; i++)
            {
                try
                {
                    var (ni, id) = _items[i];
                    bool active = (id == currId);
                    int num = i + 1;

                    // Dispose previous icon handle to avoid GDI leaks that can freeze the shell over time
                    var old = ni.Icon;
                    ni.Icon = CreateDesktopIcon(num, active);
                    try { old?.Dispose(); } catch { }

                    ni.Text = $"Desktop {num}";
                }
                catch (Exception ex)
                {
                    Logger.Warn("Update highlight failed for item " + i + ": " + ex.Message);
                }
            }
        }

        /// <summary>
        /// Lightweight version called immediately after clicking a square to switch.
        /// No recreation of NotifyIcons at all.
        /// </summary>
        private void UpdateHighlightsOnly()
        {
            Guid currId;
            try { currId = Desktop.Current.Id; } catch (Exception ex) { Logger.Warn("UpdateHighlightsOnly: Current.Id failed: " + ex.Message); return; }

            for (int i = 0; i < _items.Count; i++)
            {
                try
                {
                    var (ni, id) = _items[i];
                    bool active = (id == currId);
                    int num = i + 1;

                    var old = ni.Icon;
                    ni.Icon = CreateDesktopIcon(num, active);
                    try { old?.Dispose(); } catch { }

                    ni.Text = $"Desktop {num}  ({(active ? "current" : "click to switch")}) [IconSize={IconSize}, Font={NumberFontSize}]";
                }
                catch (Exception ex)
                {
                    Logger.Warn("Update highlight only failed: " + ex.Message);
                }
            }
        }

        private void ForceFullRefresh()
        {
            try
            {
                Logger.Info("Manual ForceFullRefresh");
                Logger.Enter("ForceFullRefresh GetDesktopsInOrder");
                var ordered = Desktop.GetDesktopsInOrder();
                Logger.Exit("ForceFullRefresh GetDesktopsInOrder", "Count=" + ordered.Count);
                FullRebuildIcons(ordered);
            }
            catch (Exception ex)
            {
                Logger.Error("Manual refresh failed", ex);
                ShowTrayNotification("Desktop Switcher", "Refresh failed: " + ex.Message, ToolTipIcon.Warning);
            }
        }

        /// <summary>
        /// Creates a square icon with the desktop number.
        /// Active desktop gets a prominent blue square.
        /// </summary>
        private Icon CreateDesktopIcon(int number, bool isActive)
        {
            int size = IconSize;
            using var bmp = new Bitmap(size, size);
            using var g = Graphics.FromImage(bmp);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(Color.Transparent);

            var rect = new Rectangle(2, 2, size - 5, size - 5);

            Color bg, border, textColor;
            if (isActive)
            {
                bg = Color.FromArgb(0, 120, 215);      // Windows accent blue
                border = Color.FromArgb(100, 180, 255);
                textColor = Color.White;
            }
            else
            {
                bg = Color.FromArgb(70, 70, 70);
                border = Color.FromArgb(110, 110, 110);
                textColor = Color.FromArgb(230, 230, 230);
            }

            using (var path = RoundedRect(rect, 6))
            {
                using (var brush = new SolidBrush(bg))
                    g.FillPath(brush, path);

                using (var pen = new Pen(border, 1.5f))
                    g.DrawPath(pen, path);
            }

            using (var font = new Font("Segoe UI", NumberFontSize, FontStyle.Bold, GraphicsUnit.Pixel))
            {
                string txt = number.ToString();
                var sz = g.MeasureString(txt, font);
                float x = (size - sz.Width) / 2f;
                float y = (size - sz.Height) / 2f - 1;

                // soft shadow for readability
                using (var shadow = new SolidBrush(Color.FromArgb(80, 0, 0, 0)))
                    g.DrawString(txt, font, shadow, x + 0.8f, y + 0.8f);

                using (var br = new SolidBrush(textColor))
                    g.DrawString(txt, font, br, x, y);
            }

            IntPtr hIcon = bmp.GetHicon();
            // Icon.FromHandle does not take ownership of the HICON in a way that always frees it;
            // Clone + DestroyIcon is safer against GDI handle leaks that can lock up the tray over time.
            using (var tmp = Icon.FromHandle(hIcon))
            {
                var clone = (Icon)tmp.Clone();
                DestroyIcon(hIcon);
                return clone;
            }
        }

        [System.Runtime.InteropServices.DllImport("user32.dll", CharSet = System.Runtime.InteropServices.CharSet.Auto)]
        private static extern bool DestroyIcon(IntPtr handle);

        private static GraphicsPath RoundedRect(Rectangle rect, int radius)
        {
            var path = new GraphicsPath();
            int d = radius * 2;
            path.AddArc(rect.X, rect.Y, d, d, 180, 90);
            path.AddArc(rect.Right - d, rect.Y, d, d, 270, 90);
            path.AddArc(rect.Right - d, rect.Bottom - d, d, d, 0, 90);
            path.AddArc(rect.X, rect.Bottom - d, d, d, 90, 90);
            path.CloseFigure();
            return path;
        }

        private bool _exiting;

        /// <summary>
        /// Watch for a re-launch of DesktopSwitcher.exe. The new process Sets a named event;
        /// we tear down NotifyIcons on the UI thread so the shell removes them before we die.
        /// </summary>
        private void StartShutdownListener()
        {
            try
            {
                if (Program.ShutdownRequestEvent == null)
                    return;

                var ui = SynchronizationContext.Current;
                RegisteredWaitHandle? reg = null;
                reg = ThreadPool.RegisterWaitForSingleObject(
                    Program.ShutdownRequestEvent,
                    (state, timedOut) =>
                    {
                        try
                        {
                            Logger.Info("Graceful shutdown signal received (another instance is starting)");
                            void exit()
                            {
                                try { ExitApp(replacedByNewInstance: true); } catch { /* ignore */ }
                            }

                            if (ui != null)
                                ui.Post(_ => exit(), null);
                            else
                            {
                                // Fallback: try to marshal via any live tray icon handle
                                try
                                {
                                    ContextMenuStrip? menu = _items.Count > 0 ? _items[0].Icon?.ContextMenuStrip : null;
                                    if (menu != null && menu.IsHandleCreated)
                                        menu.BeginInvoke(exit);
                                    else
                                        exit();
                                }
                                catch
                                {
                                    exit();
                                }
                            }
                        }
                        catch (Exception ex)
                        {
                            Logger.Warn("Shutdown listener callback failed: " + ex.Message);
                        }
                        finally
                        {
                            try { reg?.Unregister(null); } catch { }
                        }
                    },
                    state: null,
                    millisecondsTimeOutInterval: -1,
                    executeOnlyOnce: true);

                Logger.Info("Shutdown listener registered (re-launch will clear tray icons)");
            }
            catch (Exception ex)
            {
                Logger.Warn("StartShutdownListener failed: " + ex.Message);
            }
        }

        private void ExitApp() => ExitApp(replacedByNewInstance: false);

        private void ExitApp(bool replacedByNewInstance)
        {
            if (_exiting)
                return;
            _exiting = true;

            Logger.Info(replacedByNewInstance
                ? "Exit requested (replaced by new instance) — disposing tray icons"
                : "Exit requested");

            try
            {
                _pollTimer.Stop();
                _pollTimer.Dispose();
            }
            catch (Exception ex)
            {
                Logger.Warn("Timer dispose: " + ex.Message);
            }

            // Visible=false + Dispose issues NIM_DELETE so the shell drops our icons immediately.
            foreach (var (icon, _) in _items)
            {
                try
                {
                    icon.Visible = false;
                    icon.Dispose();
                }
                catch { }
            }
            _items.Clear();

            try { _contextMenu.Dispose(); } catch { }

            // Give the shell a beat to process NIM_DELETE before the process ends.
            if (replacedByNewInstance)
            {
                try { Thread.Sleep(150); } catch { }
            }

            Logger.Info("Exiting Application");
            Application.Exit();
        }
    }
}
