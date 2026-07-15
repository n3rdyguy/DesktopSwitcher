# DesktopSwitcher

Small Windows app that shows **clickable numbered squares directly in the system tray** (notification area) for switching virtual desktops. No keyboard shortcuts are used.

## Features

- Creates one small square icon per virtual desktop directly in the tray.
- The **current** desktop is highlighted in blue.
- Click any square to switch to that desktop instantly (direct COM API, no simulated keys).
- Automatically detects when you create, remove, or switch desktops elsewhere (Task View, etc.) and updates the squares.
- Tray icon order is controlled by add sequence (Windows has no official reorder API). Right-click → **Reverse tray icon order** if they show as 3,2,1 instead of 1,2,3 (preference is saved).
- Right-click any square → "Refresh desktops", "Reverse tray icon order", "Open log folder", or "Exit".
- Works on Windows 10 (and 11).

## Important: Windows 10

This version uses the correct Windows 10 COM interfaces.

**You must create multiple desktops first** using:
- `Win + Tab` → New desktop, or
- `Win + Ctrl + D`

If Windows only has 1 desktop, the app will correctly show only 1 square.

## Requirements

- Windows 10 (or 11)
- .NET 10 Desktop Runtime: https://dotnet.microsoft.com/download/dotnet/10.0

## How to run

1. Get `DesktopSwitcher.exe` (from `publish` folder after build, or the one you built).
2. Double-click it.
3. You should immediately see several small numbered squares appear in your system tray / notification area.
4. Click them to switch.
5. If some icons are hidden in the overflow area, right-click the taskbar → Taskbar settings → "Select which icons appear on the taskbar" and turn on DesktopSwitcher.

## Building

```powershell
# Fast small build (requires .NET 10 Desktop Runtime on target PC)
dotnet build -c Release

# Run the exe from:
# bin\Release\net10.0-windows\DesktopSwitcher.exe

# Optional: fully standalone single-file version (large, no runtime needed)
dotnet publish -c Release -r win-x64 -p:PublishSingleFile=true -p:SelfContained=true
```

## Debugging / log file

The app can write a continuous debug log to:

```
%LocalAppData%\DesktopSwitcher\desktopswitcher.log
```

Typical full path:

```
C:\Users\<YourName>\AppData\Local\DesktopSwitcher\desktopswitcher.log
```

Right-click any tray square:

- **Enable logging** — toggle file logging on/off (remembered after restart; on by default)
- **Open log folder** — open the folder in Explorer

### Log size

When the log exceeds **2 MB**, it is rolled in place: oldest lines are discarded and the newest **~1 MB** is kept. The file will not grow without bound.

### How to use the log when the app freezes

1. Ensure **Enable logging** is checked, then reproduce the freeze.
2. Leave the frozen app running (do not kill it yet if you can avoid it).
3. Open the log file in Notepad.
4. Look at the **last few lines**:
   - Heartbeats every ~18s (`Poll heartbeat #N`) mean the UI timer is still alive.
   - If heartbeats stop, the UI thread is stuck.
   - An `[ENTER] ...` line **without** a matching `[EXIT] ...` is the operation that hung (common suspects: `SwitchDesktop`, `AttachThreadInput`, `GetDesktopsInOrder`, `Desktop.Count`).
5. Copy those last ~30 lines when reporting the issue.

## Troubleshooting

- Only one square appears? → You only have one virtual desktop. Create more with Win+Tab or Win+Ctrl+D, then right-click a tray square → Refresh.
- Nothing appears / error on start? → Make sure the .NET 10 Windows Desktop Runtime is installed. Run as normal user.
- Icons in the "hidden" overflow? → Customize notification area visibility in Windows settings.
- App locks up / tray icons stop responding? → Check the log file (see above). Restart the app, reproduce once, then share the last lines of the log.

## Technical

Uses the real `IVirtualDesktopManagerInternal` COM interface (same technique as popular open-source virtual desktop tools). No SendKeys or hotkey simulation.

## License

MIT (interoperability code adapted from public sources including MScholtes/VirtualDesktop)
