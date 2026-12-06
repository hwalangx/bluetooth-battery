# 블루투스 배터리

Windows에 연결된 블루투스 기기의 배터리 잔량을 확인하는 앱입니다. Windows 10 1809 이상과 Windows 11에서 사용할 수 있습니다.

- 최소화하면 알림 영역에서 계속 실행됩니다. 아이콘에 마우스를 올리면 아이콘 위에 잔량 목록이 열리고, 아이콘을 클릭하면 앱 창으로 돌아갑니다.
- 앱 상단이나 트레이 우클릭 메뉴의 **설정**에서 수집 주기(5~3,600초), 알림 기준(1~99%), 시스템·라이트·다크 테마를 바꿀 수 있습니다. 설정은 Windows 사용자별로 저장됩니다.
- 기본값은 30초마다 확인, 20% 이하 알림입니다. 같은 기기는 기준보다 5%p 높은 잔량(최대 100%)까지 회복된 뒤 다시 기준 이하로 내려가면 알림을 받습니다.
- 창에서 `F5`로 즉시 새로 고침할 수 있습니다.

Windows가 보고한 배터리 값을 먼저 사용합니다. 가능한 기기에서는 Bluetooth LE 표준 배터리 서비스에서 잔량을 읽습니다. 기기에 따라 잔량을 가져올 수 없거나 Windows에 기록된 마지막 값만 표시될 수 있습니다.

## 빌드와 실행

프로젝트 폴더에서 Windows PowerShell을 엽니다. Windows에 포함된 .NET Framework 컴파일러와 Windows Runtime 메타데이터를 사용합니다.

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\build.ps1
.\BluetoothBattery.exe
```
