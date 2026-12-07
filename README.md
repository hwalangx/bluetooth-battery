# Bluetooth Battery

**English** · [한국어](README.ko.md)

A Bluetooth battery monitor for Windows 10 and 11. Check battery levels for headphones, mice, keyboards, and game controllers from the system tray. Set a low-battery threshold to get an alert and see affected devices in red.

## Download and run

Download a package from the [latest GitHub release](https://github.com/hwalangx/bluetooth-battery/releases/latest).

- **MSI installer** — open `BluetoothBattery.msi` and select **Install**. The installer adds **Bluetooth Battery** to the Start menu and installs for your Windows user account.
- **Portable EXE** — open `BluetoothBattery.exe` directly.

Connect a paired Bluetooth device in Windows, then press **F5** or select **Refresh**. Supports Windows 10 version 1809 or later and Windows 11.

## Screenshots

The app is shown in English and dark mode with sample devices.

### Main window

![Dark main window showing battery levels and a red low-battery bar](docs/images/en/main-window.png)

### Tray preview

![Tray preview showing battery bars and a red 18 percent reading](docs/images/en/tray-preview.png)

### Settings

![Settings for theme, language, polling, low-battery alerts, Windows sign-in, and tray behavior](docs/images/en/settings.png)

## Settings and tray behavior

Open **Settings** in the main window or the tray icon's right-click menu.

| Setting | Options | Default |
| --- | --- | --- |
| Language | English, Korean, Japanese, or German | Windows UI language if supported, otherwise English |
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

To build the MSI after building the EXE, pass the WiX Toolset 3.14 binaries folder to `build-installer.ps1`. [WiX Toolset binaries](https://github.com/wixtoolset/wix3/releases/tag/wix3141rtm)

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\build-installer.ps1 -WixBin 'C:\path\to\wix\bin'
```

## License

Bluetooth Battery is released under the [MIT License](LICENSE).
