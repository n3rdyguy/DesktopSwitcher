using System;
using System.Diagnostics;
using System.IO;
using System.Text;

namespace DesktopSwitcher
{
    /// <summary>
    /// Thread-safe file logger. Writes to %LocalAppData%\DesktopSwitcher\desktopswitcher.log
    /// When the file exceeds MaxLogBytes it is trimmed, keeping the newest ~KeepBytes.
    /// Respects Settings.LoggingEnabled.
    /// </summary>
    internal static class Logger
    {
        private static readonly object _lock = new object();
        private static readonly string _logDir;
        private static readonly string _logPath;
        private static readonly int _pid = Process.GetCurrentProcess().Id;
        private static bool _initialized;
        private static int _writesSinceTrimCheck;

        // Soft cap: when exceeded, drop oldest content and keep the newest ~KeepBytes.
        private const long MaxLogBytes = 2L * 1024 * 1024; // 2 MB
        private const long KeepBytes = 1L * 1024 * 1024;   // keep last ~1 MB after roll
        private const int TrimCheckEveryNWrites = 25;

        public static string LogDirectory => _logDir;
        public static string LogPath => _logPath;

        static Logger()
        {
            _logDir = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "DesktopSwitcher");
            _logPath = Path.Combine(_logDir, "desktopswitcher.log");
        }

        public static void Init()
        {
            lock (_lock)
            {
                if (_initialized) return;
                try
                {
                    Directory.CreateDirectory(_logDir);
                    TrimIfNeeded(force: true);
                    _initialized = true;
                    // Always record start/stop of logging itself when enabled
                    WriteLineInternal("===== DesktopSwitcher started =====", force: true);
                    WriteLineInternal(
                        $"PID={Process.GetCurrentProcess().Id}  OS={Environment.OSVersion}  .NET={Environment.Version}  LoggingEnabled={Settings.LoggingEnabled}",
                        force: true);
                    WriteLineInternal($"Log file: {_logPath} (max {MaxLogBytes / (1024 * 1024)} MB, keep ~{KeepBytes / (1024 * 1024)} MB on roll)", force: true);
                }
                catch
                {
                    // Logging must never take down the app
                    _initialized = true;
                }
            }
        }

        public static void Info(string message) => Write("INFO", message);
        public static void Warn(string message) => Write("WARN", message);
        public static void Error(string message, Exception? ex = null)
        {
            if (ex == null)
                Write("ERROR", message);
            else
                Write("ERROR", message + " | " + ex.GetType().Name + ": " + ex.Message + Environment.NewLine + ex.ToString());
        }

        /// <summary>
        /// Log entry/exit of an operation. If the process freezes, the last "ENTER" without a matching "EXIT"
        /// is the operation that was running when it locked up.
        /// </summary>
        public static void Enter(string operation) => Write("ENTER", operation);
        public static void Exit(string operation, string? detail = null)
        {
            Write("EXIT", detail == null ? operation : operation + " | " + detail);
        }

        /// <summary>
        /// Called when the user toggles logging. Writes a marker line even if just disabled
        /// so the file shows when logging was turned off.
        /// </summary>
        public static void SetLoggingEnabled(bool enabled)
        {
            lock (_lock)
            {
                try
                {
                    if (!_initialized) Init();
                    Settings.LoggingEnabled = enabled;
                    Settings.Save();
                    // Marker always written so the toggle is auditable
                    WriteLineInternal(enabled
                        ? "[INFO] Logging enabled by user"
                        : "[INFO] Logging disabled by user", force: true);
                }
                catch
                {
                    // swallow
                }
            }
        }

        public static void Write(string level, string message)
        {
            lock (_lock)
            {
                try
                {
                    if (!_initialized) Init();
                    if (!Settings.LoggingEnabled) return;
                    WriteLineInternal($"[{level}] {message}", force: false);
                }
                catch
                {
                    // swallow
                }
            }
        }

        private static void WriteLineInternal(string line, bool force)
        {
            if (!force && !Settings.LoggingEnabled) return;

            // Include PID so concurrent instances (or pre-mutex leftovers) are distinguishable.
            string stamped = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss.fff") + " [pid=" + _pid + "] " + line;
            try
            {
                File.AppendAllText(_logPath, stamped + Environment.NewLine, Encoding.UTF8);
                _writesSinceTrimCheck++;
                if (_writesSinceTrimCheck >= TrimCheckEveryNWrites)
                {
                    _writesSinceTrimCheck = 0;
                    TrimIfNeeded(force: false);
                }
            }
            catch
            {
                // ignore I/O failures
            }
            Debug.WriteLine("[DesktopSwitcher] " + stamped);
        }

        /// <summary>
        /// If the log exceeds MaxLogBytes, rewrite it keeping only the newest ~KeepBytes
        /// (aligned to a line boundary) so the file rolls in place without a second .old file growing forever.
        /// </summary>
        private static void TrimIfNeeded(bool force)
        {
            try
            {
                if (!File.Exists(_logPath)) return;

                long len = new FileInfo(_logPath).Length;
                if (len < MaxLogBytes) return;

                // Read from (len - KeepBytes), skip a partial first line, keep the rest.
                long start = Math.Max(0, len - KeepBytes);
                string kept;

                using (var fs = new FileStream(_logPath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
                {
                    fs.Seek(start, SeekOrigin.Begin);
                    using var reader = new StreamReader(fs, Encoding.UTF8, detectEncodingFromByteOrderMarks: true, bufferSize: 4096, leaveOpen: false);
                    if (start > 0)
                    {
                        // Drop the partial line at the cut point
                        reader.ReadLine();
                    }
                    kept = reader.ReadToEnd();
                }

                string header =
                    DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss.fff") +
                    " ===== log rolled (exceeded " + (MaxLogBytes / (1024 * 1024)) +
                    " MB; kept newest ~" + (KeepBytes / (1024 * 1024)) + " MB) =====" +
                    Environment.NewLine;

                File.WriteAllText(_logPath, header + kept, Encoding.UTF8);
                _writesSinceTrimCheck = 0;
                Debug.WriteLine("[DesktopSwitcher] Log trimmed to ~" + KeepBytes + " bytes");
            }
            catch
            {
                // ignore
            }
        }

        /// <summary>
        /// Tries to open the log folder in Explorer (Windows).
        /// </summary>
        public static void OpenLogFolder()
        {
            try
            {
                Directory.CreateDirectory(_logDir);
                Process.Start(new ProcessStartInfo
                {
                    FileName = "explorer.exe",
                    Arguments = "\"" + _logDir + "\"",
                    UseShellExecute = true
                });
            }
            catch (Exception ex)
            {
                Debug.WriteLine("OpenLogFolder failed: " + ex.Message);
            }
        }
    }
}
