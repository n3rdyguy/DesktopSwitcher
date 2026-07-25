# DesktopSwitcher

[![Project site](https://img.shields.io/badge/site-n3rdyguy.github.io%2FDesktopSwitcher-58a6ff?style=flat-square)](https://n3rdyguy.github.io/DesktopSwitcher/)

Small Windows app that shows **clickable numbered squares directly in the system tray** (notification area) for switching virtual desktops. No keyboard shortcuts are used.

**Project page:** https://n3rdyguy.github.io/DesktopSwitcher/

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
5. **Pin the app to the tray** so the squares stay visible (see below).

## Pin icons to the tray (always show)

Windows may hide tray icons in the **overflow** area (the **^** chevron next to the clock). DesktopSwitcher creates one icon per desktop, so you want them pinned — otherwise they can disappear into the overflow and switching becomes awkward.

You only need to do this once; Windows remembers the setting.

### Windows 11

1. Open **Settings** (Win + I).
2. Go to **Personalization** → **Taskbar**.
3. Scroll to **Other system tray icons** and open **Taskbar corner overflow** (wording may vary slightly by Windows version).
4. Find **DesktopSwitcher** and turn it **On**.

All numbered squares should now stay on the taskbar instead of hiding behind **^**.

### Windows 10

1. Right-click the **taskbar** → **Taskbar settings**.
2. Under **Notification area**, click **Select which icons appear on the taskbar**.
3. Find **DesktopSwitcher** and set the switch to **On**.

**Optional shortcut (Windows 10):** Click **^** in the notification area, then drag the DesktopSwitcher icon(s) onto the visible part of the tray. If they still hide after a restart, use the settings steps above.

### Still hidden?

- Make sure DesktopSwitcher is running (you should see at least one square, or check Task Manager).
- After adding or removing virtual desktops, the icon count changes — if a new icon appears in overflow, repeat the steps above.
- On some PCs the setting is under **Settings** → **System** → **Notifications** → **Select which icons appear on the taskbar**.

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
- Icons in the "hidden" overflow? → Pin DesktopSwitcher in taskbar settings (see **Pin icons to the tray** above).
- App locks up / tray icons stop responding? → Check the log file (see above). Restart the app, reproduce once, then share the last lines of the log.

## Technical

Uses the real `IVirtualDesktopManagerInternal` COM interface (same technique as popular open-source virtual desktop tools). No SendKeys or hotkey simulation.

## License

MIT (interoperability code adapted from public sources including MScholtes/VirtualDesktop)
