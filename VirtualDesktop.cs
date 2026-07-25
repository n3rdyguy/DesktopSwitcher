// Windows 10 version (1809-22H2+)
// Stripped & adapted from Markus Scholtes VirtualDesktop for DesktopSwitcher
// Correct interfaces/GUIDs for Win10

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;
using DesktopSwitcher;

namespace VirtualDesktop
{
	#region COM API
	internal static class Guids
	{
		public static readonly Guid CLSID_ImmersiveShell = new Guid("C2F03A33-21F5-47FA-B4BB-156362A2F239");
		public static readonly Guid CLSID_VirtualDesktopManagerInternal = new Guid("C5E0CDCA-7B6E-41B2-9FC4-D93975CC467B");
		public static readonly Guid CLSID_VirtualDesktopManager = new Guid("AA509086-5CA9-4C25-8F95-589D3C07B48A");
		public static readonly Guid CLSID_VirtualDesktopPinnedApps = new Guid("B5A399E7-1C87-46B8-88E9-FC5747B171BD");
	}

	[StructLayout(LayoutKind.Sequential)]
	internal struct Size
	{
		public int X;
		public int Y;
	}

	[StructLayout(LayoutKind.Sequential)]
	internal struct Rect
	{
		public int Left;
		public int Top;
		public int Right;
		public int Bottom;
	}

	internal enum APPLICATION_VIEW_CLOAK_TYPE : int
	{
		AVCT_NONE = 0,
		AVCT_DEFAULT = 1,
		AVCT_VIRTUAL_DESKTOP = 2
	}

	[ComImport]
	[InterfaceType(ComInterfaceType.InterfaceIsIInspectable)]
	[Guid("372E1D3B-38D3-42E4-A15B-8AB2B178F513")]
	internal interface IApplicationView
	{
		int SetFocus();
		int SwitchTo();
		int TryInvokeBack(IntPtr callback);
		int GetThumbnailWindow(out IntPtr hwnd);
		int GetMonitor(out IntPtr immersiveMonitor);
		int GetVisibility(out int visibility);
		int SetCloak(APPLICATION_VIEW_CLOAK_TYPE cloakType, int unknown);
		int GetPosition(ref Guid guid, out IntPtr position);
		int SetPosition(ref IntPtr position);
		int InsertAfterWindow(IntPtr hwnd);
		int GetExtendedFramePosition(out Rect rect);
		int GetAppUserModelId([MarshalAs(UnmanagedType.LPWStr)] out string id);
		int SetAppUserModelId(string id);
		int IsEqualByAppUserModelId(string id, out int result);
		int GetViewState(out uint state);
		int SetViewState(uint state);
		int GetNeediness(out int neediness);
		int GetLastActivationTimestamp(out ulong timestamp);
		int SetLastActivationTimestamp(ulong timestamp);
		int GetVirtualDesktopId(out Guid guid);
		int SetVirtualDesktopId(ref Guid guid);
		int GetShowInSwitchers(out int flag);
		int SetShowInSwitchers(int flag);
		int GetScaleFactor(out int factor);
		int CanReceiveInput(out bool canReceiveInput);
		int GetCompatibilityPolicyType(out int flags);
		int SetCompatibilityPolicyType(int flags);
		int GetSizeConstraints(IntPtr monitor, out Size size1, out Size size2);
		int GetSizeConstraintsForDpi(uint uint1, out Size size1, out Size size2);
		int SetSizeConstraintsForDpi(ref uint uint1, ref Size size1, ref Size size2);
		int OnMinSizePreferencesUpdated(IntPtr hwnd);
		int ApplyOperation(IntPtr operation);
		int IsTray(out bool isTray);
		int IsInHighZOrderBand(out bool isInHighZOrderBand);
		int IsSplashScreenPresented(out bool isSplashScreenPresented);
		int Flash();
		int GetRootSwitchableOwner(out IApplicationView rootSwitchableOwner);
		int EnumerateOwnershipTree(out IObjectArray ownershipTree);
		int GetEnterpriseId([MarshalAs(UnmanagedType.LPWStr)] out string enterpriseId);
		int IsMirrored(out bool isMirrored);
		int Unknown1(out int unknown);
		int Unknown2(out int unknown);
		int Unknown3(out int unknown);
		int Unknown4(out int unknown);
		int Unknown5(out int unknown);
		int Unknown6(int unknown);
		int Unknown7();
		int Unknown8(out int unknown);
		int Unknown9(int unknown);
		int Unknown10(int unknownX, int unknownY);
		int Unknown11(int unknown);
		int Unknown12(out Size size1);
	}

	[ComImport]
	[InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
	[Guid("1841C6D7-4F9D-42C0-AF41-8747538F10E5")]
	internal interface IApplicationViewCollection
	{
		int GetViews(out IObjectArray array);
		int GetViewsByZOrder(out IObjectArray array);
		int GetViewsByAppUserModelId(string id, out IObjectArray array);
		int GetViewForHwnd(IntPtr hwnd, out IApplicationView view);
		int GetViewForApplication(object application, out IApplicationView view);
		int GetViewForAppUserModelId(string id, out IApplicationView view);
		int GetViewInFocus(out IntPtr view);
		int Unknown1(out IntPtr view);
		void RefreshCollection();
		int RegisterForApplicationViewChanges(object listener, out int cookie);
		int UnregisterForApplicationViewChanges(int cookie);
	}

	// Win10 IVirtualDesktop (no name methods on main interface)
	[ComImport]
	[InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
	[Guid("FF72FFDD-BE7E-43FC-9C03-AD81681E88E4")]
	internal interface IVirtualDesktop
	{
		bool IsViewVisible(IApplicationView view);
		Guid GetId();
	}

	[ComImport]
	[InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
	[Guid("F31574D6-B682-4CDC-BD56-1827860ABEC6")]
	internal interface IVirtualDesktopManagerInternal
	{
		int GetCount();
		void MoveViewToDesktop(IApplicationView view, IVirtualDesktop desktop);
		bool CanViewMoveDesktops(IApplicationView view);
		IVirtualDesktop GetCurrentDesktop();
		void GetDesktops(out IObjectArray desktops);
		[PreserveSig]
		int GetAdjacentDesktop(IVirtualDesktop from, int direction, out IVirtualDesktop desktop);
		void SwitchDesktop(IVirtualDesktop desktop);
		IVirtualDesktop CreateDesktop();
		void RemoveDesktop(IVirtualDesktop desktop, IVirtualDesktop fallback);
		IVirtualDesktop FindDesktop(ref Guid desktopid);
	}

	[ComImport]
	[InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
	[Guid("0F3A72B0-4566-487E-9A33-4ED302F6D6CE")]
	internal interface IVirtualDesktopManagerInternal2
	{
		int GetCount();
		void MoveViewToDesktop(IApplicationView view, IVirtualDesktop desktop);
		bool CanViewMoveDesktops(IApplicationView view);
		IVirtualDesktop GetCurrentDesktop();
		void GetDesktops(out IObjectArray desktops);
		[PreserveSig]
		int GetAdjacentDesktop(IVirtualDesktop from, int direction, out IVirtualDesktop desktop);
		void SwitchDesktop(IVirtualDesktop desktop);
		IVirtualDesktop CreateDesktop();
		void RemoveDesktop(IVirtualDesktop desktop, IVirtualDesktop fallback);
		IVirtualDesktop FindDesktop(ref Guid desktopid);
		void Unknown1(IVirtualDesktop desktop, out IntPtr unknown1, out IntPtr unknown2);
		void SetName(IVirtualDesktop desktop, [MarshalAs(UnmanagedType.HString)] string name);
	}

	[ComImport]
	[InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
	[Guid("A5CD92FF-29BE-454C-8D04-D82879FB3F1B")]
	internal interface IVirtualDesktopManager
	{
		bool IsWindowOnCurrentVirtualDesktop(IntPtr topLevelWindow);
		Guid GetWindowDesktopId(IntPtr topLevelWindow);
		void MoveWindowToDesktop(IntPtr topLevelWindow, ref Guid desktopId);
	}

	[ComImport]
	[InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
	[Guid("4CE81583-1E4C-4632-A621-07A53543148F")]
	internal interface IVirtualDesktopPinnedApps
	{
		bool IsAppIdPinned(string appId);
		void PinAppID(string appId);
		void UnpinAppID(string appId);
		bool IsViewPinned(IApplicationView applicationView);
		void PinView(IApplicationView applicationView);
		void UnpinView(IApplicationView applicationView);
	}

	[ComImport]
	[InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
	[Guid("92CA9DCD-5622-4BBA-A805-5E9F541BD8C9")]
	internal interface IObjectArray
	{
		void GetCount(out int count);
		void GetAt(int index, ref Guid iid, [MarshalAs(UnmanagedType.Interface)] out object obj);
	}

	[ComImport]
	[InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
	[Guid("6D5140C1-7436-11CE-8034-00AA006009FA")]
	internal interface IServiceProvider10
	{
		[return: MarshalAs(UnmanagedType.IUnknown)]
		object QueryService(ref Guid service, ref Guid riid);
	}
	#endregion

	#region COM wrapper
	internal static class DesktopManager
	{
		// RPC / disconnect HRESULTs seen when explorer/shell COM dies while we hold proxies.
		private const uint RPC_S_SERVER_UNAVAILABLE = 0x800706BA;
		private const uint RPC_S_CALL_FAILED = 0x800706BE;
		private const uint RPC_S_CALL_FAILED_DNE = 0x800706BF;
		private const uint RPC_E_DISCONNECTED = 0x80010108;
		private const uint RPC_E_SERVERFAULT = 0x80010105;
		private const uint REGDB_E_CLASSNOTREG = 0x80040154;
		private const uint CO_E_SERVER_EXEC_FAILURE = 0x80080005;

		// While explorer is restarting, ImmersiveShell often returns CLASSNOTREG; retry periodically.
		private static readonly TimeSpan ReinitMinInterval = TimeSpan.FromSeconds(3);

		private static readonly object Sync = new object();
		private static object? _shellObj;
		private static object? _vdmObj;
		private static DateTime _lastReinitAttemptUtc = DateTime.MinValue;
		private static int _consecutiveReinitFailures;
		private static bool _comReady;

		static DesktopManager()
		{
			// First init: throw if shell is unavailable at process start (same as before).
			CreateAndAssignComObjects(isReinit: false);
			_comReady = true;
		}

		internal static IVirtualDesktopManagerInternal VirtualDesktopManagerInternal = null!;
		internal static IVirtualDesktopManagerInternal2? VirtualDesktopManagerInternal2;
		internal static IVirtualDesktopManager VirtualDesktopManager = null!;
		internal static IApplicationViewCollection ApplicationViewCollection = null!;
		internal static IVirtualDesktopPinnedApps VirtualDesktopPinnedApps = null!;

		/// <summary>
		/// True when the failure is likely a dead shell COM server (explorer restart, etc.).
		/// </summary>
		internal static bool IsComServerDead(Exception ex)
		{
			for (Exception? e = ex; e != null; e = e.InnerException)
			{
				if (e is COMException ce)
				{
					uint hr = unchecked((uint)ce.ErrorCode);
					if (hr == RPC_S_SERVER_UNAVAILABLE ||
					    hr == RPC_S_CALL_FAILED ||
					    hr == RPC_S_CALL_FAILED_DNE ||
					    hr == RPC_E_DISCONNECTED ||
					    hr == RPC_E_SERVERFAULT ||
					    hr == REGDB_E_CLASSNOTREG ||
					    hr == CO_E_SERVER_EXEC_FAILURE)
						return true;
				}
				// After a failed re-init we used to leave nulls → NRE on every poll.
				if (e is NullReferenceException || e is InvalidOperationException)
					return true;
			}
			return false;
		}

		/// <summary>
		/// Run a COM call; on dead-server HRESULTs (or missing proxies), re-create ImmersiveShell and retry.
		/// </summary>
		internal static T Invoke<T>(Func<T> action)
		{
			if (!_comReady || VirtualDesktopManagerInternal == null)
			{
				var placeholder = new InvalidOperationException("Virtual Desktop COM not ready (shell may be restarting)");
				if (!TryReinitialize(placeholder))
					throw placeholder;
			}

			try
			{
				return action();
			}
			catch (Exception ex) when (IsComServerDead(ex))
			{
				if (!TryReinitialize(ex))
					throw;
				return action();
			}
		}

		internal static void Invoke(Action action)
		{
			Invoke(() => { action(); return 0; });
		}

		/// <summary>
		/// Rebuild ImmersiveShell / virtual-desktop proxies. Safe to call repeatedly while explorer is down;
		/// attempts are throttled. On failure, previous live proxies are kept when possible (no null wipe).
		/// </summary>
		internal static bool TryReinitialize(Exception cause)
		{
			lock (Sync)
			{
				// Throttle: explorer restart can take several seconds; avoid log spam every poll.
				DateTime now = DateTime.UtcNow;
				if (_lastReinitAttemptUtc != DateTime.MinValue &&
				    (now - _lastReinitAttemptUtc) < ReinitMinInterval &&
				    !_comReady)
				{
					return false;
				}
				// If we still think we're ready, always allow an attempt after a live RPC failure
				// (caller just saw 0x800706BA). Still avoid hammering if last try was milliseconds ago.
				if (_comReady && (now - _lastReinitAttemptUtc) < TimeSpan.FromMilliseconds(500))
					return false;

				_lastReinitAttemptUtc = now;

				string causeText = cause.GetType().Name + ": " + cause.Message;
				if (cause is COMException ce0)
					causeText += $" (0x{unchecked((uint)ce0.ErrorCode):X8})";

				Logger.Warn("Virtual Desktop COM unavailable — re-initializing. Cause: " + causeText);

				try
				{
					// Build a complete new set first; only then swap and release the old set.
					// That way a failed re-init (CLASSNOTREG while explorer is down) does not
					// leave VirtualDesktopManagerInternal == null → endless NREs.
					var fresh = CreateComBundle();
					var oldShell = _shellObj;
					var oldVdm = _vdmObj;
					var oldInternal = VirtualDesktopManagerInternal;
					var oldInternal2 = VirtualDesktopManagerInternal2;
					var oldVdmIface = VirtualDesktopManager;
					var oldViews = ApplicationViewCollection;
					var oldPinned = VirtualDesktopPinnedApps;

					_shellObj = fresh.ShellObj;
					_vdmObj = fresh.VdmObj;
					VirtualDesktopManagerInternal = fresh.ManagerInternal;
					VirtualDesktopManagerInternal2 = fresh.ManagerInternal2;
					VirtualDesktopManager = fresh.Manager;
					ApplicationViewCollection = fresh.Views;
					VirtualDesktopPinnedApps = fresh.Pinned;
					_comReady = true;
					_consecutiveReinitFailures = 0;

					// Release previous proxies after successful swap (best-effort).
					SafeReleaseObj(ref oldShell);
					SafeReleaseObj(ref oldVdm);
					SafeRelease(ref oldInternal);
					SafeRelease(ref oldInternal2);
					SafeRelease(ref oldVdmIface);
					SafeRelease(ref oldViews);
					SafeRelease(ref oldPinned);

					Logger.Info("Virtual Desktop COM re-init succeeded");
					Logger.Exit("DesktopManager COM re-init", "ok");
					return true;
				}
				catch (Exception ex)
				{
					_consecutiveReinitFailures++;
					_comReady = VirtualDesktopManagerInternal != null; // keep true only if old proxies still present

					// First failure and every 10th: full detail; otherwise one-line warn.
					bool verbose = _consecutiveReinitFailures == 1 || (_consecutiveReinitFailures % 10) == 0;
					if (verbose)
						Logger.Error(
							"Virtual Desktop COM re-init failed (#" + _consecutiveReinitFailures +
							"). Will retry when shell is back. " + ex.GetType().Name + ": " + ex.Message, ex);
					else
						Logger.Warn(
							"Virtual Desktop COM re-init failed (#" + _consecutiveReinitFailures + "): " + ex.Message);

					// If proxies are known-dead or already null, clear ready so Invoke keeps retrying.
					if (VirtualDesktopManagerInternal == null || IsComServerDead(cause))
						_comReady = false;

					return false;
				}
			}
		}

		private readonly struct ComBundle
		{
			public object ShellObj { get; init; }
			public object VdmObj { get; init; }
			public IVirtualDesktopManagerInternal ManagerInternal { get; init; }
			public IVirtualDesktopManagerInternal2? ManagerInternal2 { get; init; }
			public IVirtualDesktopManager Manager { get; init; }
			public IApplicationViewCollection Views { get; init; }
			public IVirtualDesktopPinnedApps Pinned { get; init; }
		}

		private static void CreateAndAssignComObjects(bool isReinit)
		{
			if (isReinit)
				Logger.Enter("DesktopManager COM re-init");
			else
				Logger.Enter("DesktopManager COM init");

			var bundle = CreateComBundle();
			_shellObj = bundle.ShellObj;
			_vdmObj = bundle.VdmObj;
			VirtualDesktopManagerInternal = bundle.ManagerInternal;
			VirtualDesktopManagerInternal2 = bundle.ManagerInternal2;
			VirtualDesktopManager = bundle.Manager;
			ApplicationViewCollection = bundle.Views;
			VirtualDesktopPinnedApps = bundle.Pinned;

			Logger.Exit(isReinit ? "DesktopManager COM re-init" : "DesktopManager COM init", "ok");
		}

		private static ComBundle CreateComBundle()
		{
			Type? shellType = Type.GetTypeFromCLSID(Guids.CLSID_ImmersiveShell)
				?? throw new InvalidOperationException("CLSID_ImmersiveShell not found.");
			object shellObj = Activator.CreateInstance(shellType)
				?? throw new InvalidOperationException("Failed to create ImmersiveShell instance.");
			var shell = (IServiceProvider10)shellObj;

			var managerInternal = (IVirtualDesktopManagerInternal)shell.QueryService(
				Guids.CLSID_VirtualDesktopManagerInternal, typeof(IVirtualDesktopManagerInternal).GUID);

			IVirtualDesktopManagerInternal2? managerInternal2 = null;
			try
			{
				managerInternal2 = (IVirtualDesktopManagerInternal2)shell.QueryService(
					Guids.CLSID_VirtualDesktopManagerInternal, typeof(IVirtualDesktopManagerInternal2).GUID);
				Logger.Info("IVirtualDesktopManagerInternal2 available");
			}
			catch (Exception ex2)
			{
				Logger.Info("IVirtualDesktopManagerInternal2 not available: " + ex2.Message);
			}

			Type? vdmType = Type.GetTypeFromCLSID(Guids.CLSID_VirtualDesktopManager)
				?? throw new InvalidOperationException("CLSID_VirtualDesktopManager not found.");
			object vdmObj = Activator.CreateInstance(vdmType)
				?? throw new InvalidOperationException("Failed to create VirtualDesktopManager instance.");

			var manager = (IVirtualDesktopManager)vdmObj;
			var views = (IApplicationViewCollection)shell.QueryService(
				typeof(IApplicationViewCollection).GUID, typeof(IApplicationViewCollection).GUID);
			var pinned = (IVirtualDesktopPinnedApps)shell.QueryService(
				Guids.CLSID_VirtualDesktopPinnedApps, typeof(IVirtualDesktopPinnedApps).GUID);

			return new ComBundle
			{
				ShellObj = shellObj,
				VdmObj = vdmObj,
				ManagerInternal = managerInternal,
				ManagerInternal2 = managerInternal2,
				Manager = manager,
				Views = views,
				Pinned = pinned
			};
		}

		private static void SafeRelease<T>(ref T? com) where T : class
		{
			if (com == null) return;
			try
			{
				if (Marshal.IsComObject(com))
					Marshal.FinalReleaseComObject(com);
			}
			catch { /* ignore */ }
			com = null;
		}

		private static void SafeReleaseObj(ref object? com)
		{
			if (com == null) return;
			try
			{
				if (Marshal.IsComObject(com))
					Marshal.FinalReleaseComObject(com);
			}
			catch { /* ignore */ }
			com = null;
		}

		internal static IVirtualDesktop GetDesktop(int index)
		{
			return Invoke(() =>
			{
				int count = VirtualDesktopManagerInternal.GetCount();
				if (index < 0 || index >= count) throw new ArgumentOutOfRangeException(nameof(index));
				IObjectArray desktops;
				VirtualDesktopManagerInternal.GetDesktops(out desktops);
				object objdesktop;
				desktops.GetAt(index, typeof(IVirtualDesktop).GUID, out objdesktop);
				Marshal.ReleaseComObject(desktops);
				return (IVirtualDesktop)objdesktop;
			});
		}

		internal static int GetDesktopIndex(IVirtualDesktop desktop)
		{
			return Invoke(() =>
			{
				int index = -1;
				Guid idSearch = desktop.GetId();
				IObjectArray desktops;
				VirtualDesktopManagerInternal.GetDesktops(out desktops);
				object objdesktop;
				int total = VirtualDesktopManagerInternal.GetCount();
				for (int i = 0; i < total; i++)
				{
					desktops.GetAt(i, typeof(IVirtualDesktop).GUID, out objdesktop);
					if (idSearch.CompareTo(((IVirtualDesktop)objdesktop).GetId()) == 0)
					{
						index = i;
						break;
					}
				}
				Marshal.ReleaseComObject(desktops);
				return index;
			});
		}

		internal static IApplicationView GetApplicationView(this IntPtr hWnd)
		{
			return Invoke(() =>
			{
				IApplicationView view;
				ApplicationViewCollection.GetViewForHwnd(hWnd, out view);
				return view;
			});
		}
	}
	#endregion

	#region public interface
	public class Desktop
	{
		[DllImport("User32.dll", CharSet = CharSet.Auto, SetLastError = true)]
		private static extern IntPtr FindWindow(string lpClassName, string lpWindowName);

		[DllImport("user32.dll")]
		private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out int lpdwProcessId);

		[DllImport("kernel32.dll")]
		static extern uint GetCurrentThreadId();

		[DllImport("user32.dll")]
		static extern bool AttachThreadInput(uint idAttach, uint idAttachTo, bool fAttach);

		[DllImport("user32.dll")]
		private static extern IntPtr GetForegroundWindow();

		[DllImport("user32.dll")]
		[return: MarshalAs(UnmanagedType.Bool)]
		static extern bool SetForegroundWindow(IntPtr hWnd);

		[DllImport("user32.dll")]
		static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);
		private const int SW_MINIMIZE = 6;

		private static readonly Guid AppOnAllDesktops = new Guid("BB64D5B7-4DE3-4AB2-A87C-DB7601AEA7DC");
		private static readonly Guid WindowOnAllDesktops = new Guid("C2DDEA68-66F2-4CF9-8264-1BFD00FBBBAC");

		private IVirtualDesktop ivd;
		private Desktop(IVirtualDesktop desktop) { this.ivd = desktop; }

		public override int GetHashCode() => ivd.GetHashCode();

		public override bool Equals(object? obj)
		{
			var desk = obj as Desktop;
			return desk != null && object.ReferenceEquals(this.ivd, desk.ivd);
		}

		public static int Count
		{
			get
			{
				return DesktopManager.Invoke(() => DesktopManager.VirtualDesktopManagerInternal.GetCount());
			}
		}

		public static Desktop Current
		{
			get
			{
				return DesktopManager.Invoke(() =>
					new Desktop(DesktopManager.VirtualDesktopManagerInternal.GetCurrentDesktop()));
			}
		}

		public static Desktop FromIndex(int index)
		{
			return new Desktop(DesktopManager.GetDesktop(index));
		}

		public int Index
		{
			get { return DesktopManager.GetDesktopIndex(ivd); }
		}

		public Guid Id
		{
			get { return ivd.GetId(); }
		}

		public bool IsVisible
		{
			get
			{
				return DesktopManager.Invoke(() =>
					object.ReferenceEquals(ivd, DesktopManager.VirtualDesktopManagerInternal.GetCurrentDesktop()));
			}
		}

		public Desktop? Left
		{
			get
			{
				return DesktopManager.Invoke(() =>
				{
					IVirtualDesktop desktop;
					int hr = DesktopManager.VirtualDesktopManagerInternal.GetAdjacentDesktop(ivd, 3, out desktop); // 3 = LeftDirection
					if (hr == 0)
						return new Desktop(desktop);
					return null;
				});
			}
		}

		public Desktop? Right
		{
			get
			{
				return DesktopManager.Invoke(() =>
				{
					IVirtualDesktop desktop;
					int hr = DesktopManager.VirtualDesktopManagerInternal.GetAdjacentDesktop(ivd, 4, out desktop); // 4 = RightDirection
					if (hr == 0)
						return new Desktop(desktop);
					return null;
				});
			}
		}

		/// <summary>
		/// Returns all desktops in the visual left-to-right order as shown in Task View / taskbar.
		/// This walks using Left/Right instead of relying on the raw GetDesktops array order.
		/// </summary>
		public static List<Desktop> GetDesktopsInOrder()
		{
			var list = new List<Desktop>();
			try
			{
				int count = Count;
				if (count == 0)
					return list;

				Desktop current = Current;

				Desktop? d = current;

				// Walk to the leftmost desktop (with safety limit)
				int safety = 0;
				while (d != null && d.Left != null && safety++ < 32)
				{
					d = d.Left;
				}

				// Now walk right and collect
				safety = 0;
				while (d != null && safety++ < 32)
				{
					list.Add(d);
					d = d.Right;
				}

				if (list.Count == 0)
				{
					list.Add(current);
				}

				if (list.Count != count)
				{
					Logger.Warn($"GetDesktopsInOrder: walked {list.Count} desktops but Count={count}");
				}
			}
			catch (Exception ex)
			{
				Logger.Warn("GetDesktopsInOrder error: " + ex.Message + " — falling back to index order");
				// Fallback to raw array order (may be wrong after reordering)
				list.Clear();
				try
				{
					int c = Count;
					for (int i = 0; i < c; i++)
					{
						try { list.Add(FromIndex(i)); } catch { }
					}
				}
				catch (Exception ex2)
				{
					Logger.Error("GetDesktopsInOrder fallback also failed", ex2);
				}
			}
			return list;
		}

		/// <summary>
		/// Find a desktop by its unique ID (GUID). Used for persistent icon click handlers.
		/// </summary>
		public static Desktop? FromId(Guid id)
		{
			try
			{
				foreach (var d in GetDesktopsInOrder())
				{
					if (d.Id == id)
						return d;
				}
			}
			catch { /* fall through */ }

			try { return Current; } catch { return null; }
		}

		public void MakeVisible()
		{
			// AttachThreadInput + SwitchDesktop can hang if Windows shell is busy.
			// Matching ENTER without EXIT in the log means this path never returned.
			bool attachedDesktop = false;
			bool attachedForeground = false;
			uint desktopThreadId = 0;
			uint foregroundThreadId = 0;
			uint currentThreadId = 0;

			try
			{
				Logger.Enter("MakeVisible FindWindow(Progman)");
				IntPtr hWnd = FindWindow("Progman", "Program Manager");
				Logger.Exit("MakeVisible FindWindow(Progman)", "hWnd=" + hWnd);

				int dummy;
				desktopThreadId = GetWindowThreadProcessId(hWnd, out dummy);
				foregroundThreadId = GetWindowThreadProcessId(GetForegroundWindow(), out dummy);
				currentThreadId = GetCurrentThreadId();
				Logger.Info($"MakeVisible threads: desktop={desktopThreadId} foreground={foregroundThreadId} current={currentThreadId}");

				if ((desktopThreadId != 0) && (foregroundThreadId != 0) && (foregroundThreadId != currentThreadId))
				{
					Logger.Enter("MakeVisible AttachThreadInput");
					attachedDesktop = AttachThreadInput(desktopThreadId, currentThreadId, true);
					attachedForeground = AttachThreadInput(foregroundThreadId, currentThreadId, true);
					SetForegroundWindow(hWnd);
					if (attachedForeground) AttachThreadInput(foregroundThreadId, currentThreadId, false);
					if (attachedDesktop) AttachThreadInput(desktopThreadId, currentThreadId, false);
					attachedForeground = false;
					attachedDesktop = false;
					Logger.Exit("MakeVisible AttachThreadInput");
				}

				// Prefer FindDesktop(GUID): after COM re-init the cached IVirtualDesktop can be stale.
				Guid desktopId = DesktopManager.Invoke(() => ivd.GetId());
				Logger.Enter("MakeVisible SwitchDesktop Id=" + desktopId);
				DesktopManager.Invoke(() =>
				{
					Guid id = desktopId;
					IVirtualDesktop target = DesktopManager.VirtualDesktopManagerInternal.FindDesktop(ref id);
					DesktopManager.VirtualDesktopManagerInternal.SwitchDesktop(target);
				});
				Logger.Exit("MakeVisible SwitchDesktop");

				ShowWindow(hWnd, SW_MINIMIZE);
			}
			catch (Exception ex)
			{
				// Log but do not crash the app
				Logger.Error("MakeVisible failed", ex);
				throw; // Let caller decide how to notify user
			}
			finally
			{
				// Always detach if we still hold AttachThreadInput (can freeze input routing)
				try
				{
					if (attachedForeground && foregroundThreadId != 0 && currentThreadId != 0)
						AttachThreadInput(foregroundThreadId, currentThreadId, false);
					if (attachedDesktop && desktopThreadId != 0 && currentThreadId != 0)
						AttachThreadInput(desktopThreadId, currentThreadId, false);
				}
				catch (Exception ex)
				{
					Logger.Warn("MakeVisible detach cleanup failed: " + ex.Message);
				}
			}
		}
	}
	#endregion
}
