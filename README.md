# Bluetooth Battery

**English** · [한국어](README.ko.md)

A portable Windows app that shows battery levels for connected Bluetooth devices. Low readings appear in red in the main window, tray preview, and graphical low-battery alert.

## Download and run

1. Download `BluetoothBattery.exe` from the [latest GitHub release](https://github.com/hwalangx/bluetooth-battery/releases/latest).
2. Connect a paired Bluetooth device in Windows, then open the downloaded app.
3. Press **F5** or select **Refresh** to check battery levels immediately.

Supports Windows 10 version 1809 or later and Windows 11. The app's interface is in Korean.

## Screenshots

The app is shown in dark mode with sample devices.

### Main window

![Dark main window showing battery levels and a red low-battery bar](docs/images/main-window.png)

### Tray preview

![Tray preview showing battery bars and a red 18 percent reading](docs/images/tray-preview.png)

### Settings

![Settings for theme, polling, low-battery alerts, Windows sign-in, and tray behavior](docs/images/settings.png)

## Settings and tray behavior

Open **설정** (Settings) in the main window or the tray icon's right-click menu.

| Setting | Options | Default |
| --- | --- | --- |
| Theme | System, light, or dark | System |
| Refresh interval | 5–3,600 seconds | 30 seconds |
| Low-battery alert threshold | 1–99% | 20% |
| Start at Windows sign-in | On or off | Off |
| Minimize to tray | On or off | On |
| Start in tray | On or off | Off |

Hover over the tray icon for a battery summary, or click it to reopen the window. To run in the background at sign-in, turn on both **Start at Windows sign-in** and **Start in tray**. Settings are saved per Windows user.

Alerts trigger at or below the chosen threshold for connected devices. A device can alert again after its charge reaches five percentage points above the threshold, capped at 100%, and then drops to the threshold or below.

The app uses Windows-reported battery values first. It can also query the standard Bluetooth Low Energy Battery Service. Some devices provide only a last-known value or no reading.

## Build and run

Open Windows PowerShell in the project folder. The build uses the .NET Framework compiler and Windows Runtime metadata included with Windows.

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\build.ps1
.\BluetoothBattery.exe
```

To open the app with sample devices, run `.\BluetoothBattery.exe --demo`.
