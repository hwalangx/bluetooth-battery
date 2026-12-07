# 블루투스 배터리

[English](README.md) · **한국어**

Windows 10·11에서 블루투스 이어폰, 마우스, 키보드, 게임 컨트롤러의 배터리 잔량을 시스템 트레이에서 확인할 수 있습니다. 잔량이 설정한 기준 이하가 되면 저전력 알림을 보내고, 해당 기기의 잔량을 빨간색으로 표시합니다.

## 다운로드 및 실행

[최신 GitHub 릴리스](https://github.com/hwalangx/bluetooth-battery/releases/latest)에서 원하는 파일을 내려받습니다.

- **MSI 설치형**은 `BluetoothBattery.msi`를 열고 **Install**을 누릅니다. 현재 Windows 계정에 설치되며 시작 메뉴에 **Bluetooth Battery**가 추가됩니다.
- **EXE 휴대용**은 `BluetoothBattery.exe`를 바로 실행합니다.

Windows에서 블루투스 기기를 연결하고 **새로 고침**이나 **F5**를 누르면 잔량을 확인할 수 있습니다. Windows 10 버전 1809 이상과 Windows 11을 지원합니다.

## 앱 화면

예시 기기를 사용해 다크 테마 화면을 캡처했습니다.

### 메인 창

![다크 테마 메인 창에서 기기별 잔량과 빨간색 저전력 막대를 표시한 화면](docs/images/main-window.png)

### 트레이 요약

![기기별 잔량 막대와 18%를 빨간색으로 표시한 트레이 요약 화면](docs/images/tray-preview.png)

### 설정

![화면 테마, 언어, 수집 주기, 배터리 알림 기준, 자동 시작과 트레이 옵션을 설정하는 화면](docs/images/settings.png)

## 설정과 트레이 동작

앱 상단이나 트레이 아이콘의 우클릭 메뉴에서 **설정**을 엽니다.

| 설정 | 선택 항목 | 기본값 |
| --- | --- | --- |
| 언어 | 영어, 한국어, 일본어, 독일어 | 지원하는 Windows 표시 언어, 그 외에는 영어 |
| 화면 테마 | 시스템, 라이트, 다크 | 시스템 |
| 수집 주기 | 5~3,600초 | 30초 |
| 배터리 알림 기준 | 1~99% | 20% |
| Windows 로그인 시 자동 시작 | 켜기 또는 끄기 | 꺼짐 |
| 최소화 시 트레이로 보내기 | 켜기 또는 끄기 | 켜짐 |
| 앱 시작 시 트레이에서 시작 | 켜기 또는 끄기 | 꺼짐 |

트레이 아이콘에 마우스를 올리면 잔량 요약이 나타나고, 클릭하면 앱 창이 다시 열립니다. 로그인할 때 창을 띄우지 않고 시작하려면 **Windows 로그인 시 자동 시작**과 **앱 시작 시 트레이에서 시작**을 함께 켜세요. 설정은 Windows 사용자별로 저장됩니다.

연결된 기기의 잔량이 기준 이하이면 알림을 보냅니다. 같은 기기는 기준보다 5%p 높은 잔량(최대 100%)까지 회복된 뒤 다시 기준 이하로 내려가면 알림을 받습니다.

Windows가 보고한 배터리 값을 먼저 사용하고, 가능한 기기에서는 Bluetooth LE 표준 배터리 서비스에서 잔량을 읽습니다. 기기에 따라 Windows에 기록된 마지막 값만 표시되거나 잔량을 확인할 수 없을 수 있습니다.

## 빌드와 실행

프로젝트 폴더에서 Windows PowerShell을 엽니다. Windows에 포함된 .NET Framework 컴파일러와 Windows Runtime 메타데이터를 사용합니다.

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\build.ps1
.\BluetoothBattery.exe
```

예시 기기를 보려면 `.\BluetoothBattery.exe --demo`로 실행하세요.

MSI를 빌드하려면 먼저 EXE를 빌드한 뒤, WiX Toolset 3.14 실행 파일이 들어 있는 폴더를 지정하세요. [WiX Toolset 바이너리](https://github.com/wixtoolset/wix3/releases/tag/wix3141rtm)

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\build-installer.ps1 -WixBin 'C:\path\to\wix\bin'
```

## 라이선스

블루투스 배터리는 [MIT 라이선스](LICENSE)로 배포합니다.
