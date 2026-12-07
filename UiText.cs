using System;
using System.Collections.Generic;
using System.Globalization;

namespace BluetoothBattery
{
    internal enum UiLanguage { English, Korean, Japanese, German }

    internal enum TextId
    {
        App, DemoTitle, DemoSubtitle, Subtitle, Refresh, RefreshHelp, Settings, Checking, WindowsBluetooth,
        SaveFailed, StartupFailed, BatteryUnavailable, NoDevices, RefreshRetry, SampleData, LastChecked, RefreshInterval,
        ScanFailed, BluetoothRetry, ConnectAndRefresh, ListUnavailable, EmptyCount, DeviceCounts, UnconfirmedCount,
        CachedReading, BatteryPercent, UnknownCharge, OpenWindowsBluetooth, UnnamedDevice, DemoEarbuds, DemoMouse,
        DemoKeyboard, DemoController, OpenApp, Exit, LowBattery, MoreDevices, MoreInAlert, MoreInTray,
        SettingsTitle, Theme, System, Light, Dark, Language, PollInterval, SecondsRange, SecondsUnit, AlertThreshold,
        ThresholdHint, StartupSection, StartupEnabled, StartupUnavailable, MinimizeToTray, StartInTray, Save, Cancel,
        InvalidInterval, InvalidThreshold, Unconfirmed, Percent
    }

    internal sealed class UiText
    {
        private static readonly CultureInfo[] Cultures = {
            CultureInfo.GetCultureInfo("en-US"), CultureInfo.GetCultureInfo("ko-KR"),
            CultureInfo.GetCultureInfo("ja-JP"), CultureInfo.GetCultureInfo("de-DE")
        };

        // Columns follow UiLanguage order. The native language names in Settings are always shown as written.
        private static readonly Dictionary<TextId, string[]> Strings = new Dictionary<TextId, string[]>
        {
            { TextId.App, new[] { "Bluetooth Battery", "블루투스 배터리", "Bluetooth バッテリー", "Bluetooth-Akku" } },
            { TextId.DemoTitle, new[] { "Bluetooth Battery (Demo)", "블루투스 배터리 (예시)", "Bluetooth バッテリー（デモ）", "Bluetooth-Akku (Demo)" } },
            { TextId.DemoSubtitle, new[] { "Sample devices", "예시 기기 미리보기", "サンプルデバイス", "Beispielgeräte" } },
            { TextId.Subtitle, new[] { "Battery levels by device", "기기별 배터리 잔량", "デバイスごとのバッテリー残量", "Akkustand pro Gerät" } },
            { TextId.Refresh, new[] { "Refresh", "새로 고침", "更新", "Aktualisieren" } },
            { TextId.RefreshHelp, new[] { "Check battery levels. Shortcut F5.", "배터리 정보를 다시 읽습니다. 단축키 F5.", "バッテリー残量を確認します。ショートカットは F5 です。", "Akkustand prüfen. Tastenkürzel F5." } },
            { TextId.Settings, new[] { "Settings", "설정", "設定", "Einstellungen" } },
            { TextId.Checking, new[] { "Checking devices…", "기기 확인 중…", "デバイスを確認中…", "Geräte werden geprüft…" } },
            { TextId.WindowsBluetooth, new[] { "Bluetooth settings", "Bluetooth 설정 열기", "Bluetooth 設定を開く", "Bluetooth-Einstellungen" } },
            { TextId.SaveFailed, new[] { "Settings were applied for this session but could not be saved.", "이번 실행에는 적용했지만 앱 설정을 저장하지 못했습니다.", "このセッションには適用しましたが、設定を保存できませんでした。", "Die Einstellungen gelten für diese Sitzung, konnten aber nicht gespeichert werden." } },
            { TextId.StartupFailed, new[] { "Could not change Windows startup settings.", "Windows 자동 시작 설정을 변경하지 못했습니다.", "Windows の自動起動設定を変更できませんでした。", "Der Windows-Autostart konnte nicht geändert werden." } },
            { TextId.BatteryUnavailable, new[] { "Battery levels are unavailable", "배터리 정보를 확인할 수 없어요", "バッテリー残量を取得できません", "Akkustand nicht verfügbar" } },
            { TextId.NoDevices, new[] { "No Bluetooth devices to show", "표시할 블루투스 기기가 없어요", "表示できる Bluetooth デバイスがありません", "Keine Bluetooth-Geräte verfügbar" } },
            { TextId.RefreshRetry, new[] { "Select Refresh to try again.", "새로 고침을 눌러 다시 시도할 수 있어요.", "［更新］を押して再試行してください。", "Zum Wiederholen auf „Aktualisieren“ klicken." } },
            { TextId.SampleData, new[] { "Sample data", "예시 데이터", "サンプルデータ", "Beispieldaten" } },
            { TextId.LastChecked, new[] { "Last checked {0}", "최근 확인 {0}", "最終確認 {0}", "Letzte Prüfung {0}" } },
            { TextId.RefreshInterval, new[] { "Checks every {0:N0} s", "{0:N0}초마다 자동 확인", "{0:N0} 秒ごとに自動確認", "Prüfung alle {0:N0} s" } },
            { TextId.ScanFailed, new[] { "Device check failed", "기기 확인 실패", "デバイスの確認に失敗しました", "Geräteprüfung fehlgeschlagen" } },
            { TextId.BluetoothRetry, new[] { "Check Windows Bluetooth settings and try again.", "Bluetooth 설정을 확인한 뒤 다시 시도해 주세요.", "Windows の Bluetooth 設定を確認して再試行してください。", "Bluetooth-Einstellungen prüfen und erneut versuchen." } },
            { TextId.ConnectAndRefresh, new[] { "Connect a device in Windows and select Refresh.", "Windows에서 기기를 연결한 뒤 새로 고침을 눌러 주세요.", "Windows でデバイスを接続し、［更新］を押してください。", "Ein Gerät in Windows verbinden und „Aktualisieren“ wählen." } },
            { TextId.ListUnavailable, new[] { "Could not load the device list", "기기 목록을 가져오지 못했어요", "デバイス一覧を取得できません", "Geräteliste konnte nicht geladen werden" } },
            { TextId.EmptyCount, new[] { "Devices shown: 0", "표시할 기기 0개", "表示可能なデバイス 0 台", "Angezeigte Geräte: 0" } },
            { TextId.DeviceCounts, new[] { "Connected: {0}  ·  With battery level: {1}", "연결된 기기 {0}개  ·  잔량 표시 {1}개", "接続済み {0} 台  ·  残量表示 {1} 台", "Verbunden: {0}  ·  Mit Akkustand: {1}" } },
            { TextId.UnconfirmedCount, new[] { "Connection unconfirmed: {0}", "연결 미확인 {0}개", "接続未確認 {0} 台", "Verbindung ungeprüft: {0}" } },
            { TextId.CachedReading, new[] { "Last reported by Windows", "Windows에 기록된 값", "Windows に記録された値", "Letzter Windows-Wert" } },
            { TextId.BatteryPercent, new[] { "Battery level {0} percent", "배터리 잔량 {0}퍼센트", "バッテリー残量 {0} パーセント", "Akkustand {0} Prozent" } },
            { TextId.UnknownCharge, new[] { "Unavailable", "잔량 확인 불가", "残量不明", "Nicht verfügbar" } },
            { TextId.OpenWindowsBluetooth, new[] { "Search for Bluetooth in Windows Settings.", "Windows 설정에서 Bluetooth를 검색해 주세요.", "Windows の設定で Bluetooth を検索してください。", "In den Windows-Einstellungen nach Bluetooth suchen." } },
            { TextId.UnnamedDevice, new[] { "Unnamed device", "이름 없는 기기", "名前のないデバイス", "Unbenanntes Gerät" } },
            { TextId.DemoEarbuds, new[] { "Wireless earbuds", "무선 이어폰", "ワイヤレスイヤホン", "Kabellose Ohrhörer" } },
            { TextId.DemoMouse, new[] { "Bluetooth mouse", "블루투스 마우스", "Bluetooth マウス", "Bluetooth-Maus" } },
            { TextId.DemoKeyboard, new[] { "Wireless keyboard", "무선 키보드", "ワイヤレスキーボード", "Kabellose Tastatur" } },
            { TextId.DemoController, new[] { "Game controller", "게임 컨트롤러", "ゲームコントローラー", "Gamecontroller" } },
            { TextId.OpenApp, new[] { "Open Bluetooth Battery", "블루투스 배터리 열기", "Bluetooth バッテリーを開く", "Bluetooth-Akku öffnen" } },
            { TextId.Exit, new[] { "Exit", "종료", "終了", "Beenden" } },
            { TextId.LowBattery, new[] { "Low Bluetooth battery", "블루투스 배터리 부족", "Bluetooth バッテリー残量低下", "Niedriger Bluetooth-Akkustand" } },
            { TextId.MoreDevices, new[] { "+{0} more", "외 {0}개 기기", "ほか {0} 台", "+{0} weitere" } },
            { TextId.MoreInAlert, new[] { "+{0} more · Click to open", "외 {0}개 · 알림을 눌러 전체 보기", "ほか {0} 台 · 通知をクリックして表示", "+{0} weitere · Zum Öffnen klicken" } },
            { TextId.MoreInTray, new[] { "+{0} more · Click the tray icon", "외 {0}개 · 아이콘을 눌러 전체 보기", "ほか {0} 台 · アイコンをクリックして表示", "+{0} weitere · Auf das Symbol klicken" } },
            { TextId.SettingsTitle, new[] { "Bluetooth Battery Settings", "블루투스 배터리 설정", "Bluetooth バッテリーの設定", "Bluetooth-Akku-Einstellungen" } },
            { TextId.Theme, new[] { "Theme", "화면 테마", "テーマ", "Design" } },
            { TextId.System, new[] { "System", "시스템", "システム", "System" } },
            { TextId.Light, new[] { "Light", "라이트", "ライト", "Hell" } },
            { TextId.Dark, new[] { "Dark", "다크", "ダーク", "Dunkel" } },
            { TextId.Language, new[] { "Language", "언어", "言語", "Sprache" } },
            { TextId.PollInterval, new[] { "Refresh interval", "수집 주기", "更新間隔", "Aktualisierungsintervall" } },
            { TextId.SecondsRange, new[] { "5–3,600 seconds", "5~3,600초", "5～3,600 秒", "5–3.600 Sekunden" } },
            { TextId.SecondsUnit, new[] { "s", "초", "秒", "s" } },
            { TextId.AlertThreshold, new[] { "Low-battery threshold", "배터리 알림 기준", "バッテリー警告のしきい値", "Schwelle für Akkuwarnung" } },
            { TextId.ThresholdHint, new[] { "Alert at or below this level", "설정한 잔량 이하에서 알림", "この残量以下で通知", "Warnung bei oder unter diesem Wert" } },
            { TextId.StartupSection, new[] { "Startup and tray", "시작 및 트레이", "起動と通知領域", "Start und Infobereich" } },
            { TextId.StartupEnabled, new[] { "Start at Windows sign-in", "Windows 로그인 시 자동 시작", "Windows へのサインイン時に起動", "Bei Windows-Anmeldung starten" } },
            { TextId.StartupUnavailable, new[] { "Windows startup settings are unavailable.", "Windows 자동 시작 설정을 확인할 수 없습니다.", "Windows の自動起動設定を確認できません。", "Die Windows-Autostarteinstellungen sind nicht verfügbar." } },
            { TextId.MinimizeToTray, new[] { "Minimize to tray", "최소화 시 트레이로 보내기", "最小化時に通知領域に格納", "In den Infobereich minimieren" } },
            { TextId.StartInTray, new[] { "Start in tray", "앱 시작 시 트레이에서 시작", "起動時に通知領域に格納", "Im Infobereich starten" } },
            { TextId.Save, new[] { "Save", "저장", "保存", "Speichern" } },
            { TextId.Cancel, new[] { "Cancel", "취소", "キャンセル", "Abbrechen" } },
            { TextId.InvalidInterval, new[] { "Enter a whole number from 5 to 3,600 seconds.", "수집 주기는 5~3,600초 사이의 정수로 입력해 주세요.", "5～3,600 秒の整数を入力してください。", "Eine ganze Zahl von 5 bis 3.600 Sekunden eingeben." } },
            { TextId.InvalidThreshold, new[] { "Enter a whole number from 1 to 99%.", "알림 기준은 1~99% 사이의 정수로 입력해 주세요.", "1～99% の整数を入力してください。", "Eine ganze Zahl von 1 bis 99 % eingeben." } },
            { TextId.Unconfirmed, new[] { "Unconfirmed", "연결 미확인", "接続未確認", "Ungeprüft" } },
            { TextId.Percent, new[] { "{0}%", "{0}%", "{0}%", "{0} %" } }
        };

        private readonly int languageIndex;
        public readonly CultureInfo Culture;

        public UiText(UiLanguage language)
        {
            languageIndex = (int)language;
            Culture = Cultures[languageIndex];
        }

        public static UiLanguage DefaultLanguage()
        {
            switch (CultureInfo.CurrentUICulture.TwoLetterISOLanguageName)
            {
                case "ko": return UiLanguage.Korean;
                case "ja": return UiLanguage.Japanese;
                case "de": return UiLanguage.German;
                default: return UiLanguage.English;
            }
        }

        public string this[TextId id]
        {
            get { return Strings[id][languageIndex]; }
        }

        public string Format(TextId id, params object[] values)
        {
            return string.Format(Culture, this[id], values);
        }

        public string DeviceName(DeviceReading device)
        {
            return string.IsNullOrWhiteSpace(device.Name) ? this[TextId.UnnamedDevice] : device.Name;
        }
    }
}
