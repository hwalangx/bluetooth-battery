using System;
using System.ComponentModel;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace BluetoothBattery
{
    internal static class Program
    {
        [STAThread]
        private static int Main(string[] args)
        {
            if (args.Length == 2 && args[0] == "--check")
                return Check(args[1]);

            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            using (var context = new ApplicationContext())
            using (var form = new BatteryWindow(args.Length == 1 && args[0] == "--demo"))
            {
                form.FormClosed += (sender, eventArgs) => context.ExitThread();
                form.ScheduleStartup();
                Application.Run(context);
            }
            return 0;
        }

        private static int Check(string path)
        {
            try
            {
                var result = Task.Run<BluetoothSnapshot>(() => BluetoothReader.ReadAsync()).GetAwaiter().GetResult();
                File.WriteAllLines(path, new[]
                {
                    "devices=" + result.Devices.Length,
                    "confirmed_connected=" + result.Devices.Count(device => device.ConnectionConfirmed),
                    "with_battery_level=" + result.Devices.Count(device => device.Percent.HasValue),
                    "connection_query_failed=" + result.ConnectionQueryFailed,
                    "connection_query_error=" + result.ConnectionQueryError,
                    "property_query_failed=" + result.PropertyQueryFailed
                });
                return result.ConnectionQueryFailed && result.PropertyQueryFailed ? 1 : 0;
            }
            catch (Exception ex)
            {
                File.WriteAllText(path, ex.ToString());
                return 1;
            }
        }
    }

    internal sealed class BatteryWindow : Form
    {
        private readonly Font titleFont = new Font("맑은 고딕", 24, FontStyle.Bold);
        private readonly Font normalFont = new Font("맑은 고딕", 10);
        private readonly Font boldFont = new Font("맑은 고딕", 10, FontStyle.Bold);
        private readonly Font smallFont = new Font("맑은 고딕", 9);
        private readonly Font percentFont = new Font("Segoe UI", 16, FontStyle.Bold);
        private readonly bool demo;
        private readonly Timer timer = new Timer();
        private readonly Icon appIcon;
        private readonly BatteryTray tray;
        private readonly TrayPreview preview;
        private readonly TrayPreview alertPreview;
        private LowBatteryAlert lowBattery = new LowBatteryAlert();
        private readonly AppButton refreshButton;
        private readonly AppButton preferences;
        private readonly Button bluetoothSettingsButton;
        private readonly TableLayoutPanel masthead;
        private readonly Label subtitle;
        private readonly Label summary;
        private readonly Label updated;
        private readonly Panel scroller;
        private BatterySettings settings;
        private BatteryTheme theme;
        private SettingsDialog activeSettings;
        private BluetoothSnapshot currentSnapshot;
        private DateTime? lastChecked;
        private FormWindowState lastWindowState;
        private string previousContent;
        private bool readingFailed;
        private bool refreshing;
        private bool restoring;
        private bool hiddenToTray;
        private bool monitoringStarted;
        private bool resourcesDisposed;

        public BatteryWindow(bool demo)
        {
            this.demo = demo;
            settings = demo ? BatterySettings.Defaults : BatterySettings.Load();
            timer.Interval = settings.IntervalSeconds * 1000;
            theme = BatteryTheme.Resolve(settings.Theme);
            Text = demo ? "블루투스 배터리 (예시)" : "블루투스 배터리";
            using (var image = Assembly.GetExecutingAssembly().GetManifestResourceStream("BluetoothBattery.App.ico"))
                appIcon = new Icon(image, SystemInformation.IconSize);
            Icon = appIcon;
            StartPosition = FormStartPosition.CenterScreen;
            AutoScaleDimensions = new SizeF(96F, 96F);
            AutoScaleMode = AutoScaleMode.Dpi;
            MinimumSize = new Size(510, 418);
            ClientSize = new Size(698, 560);
            Font = normalFont;
            BackColor = theme.Background;

            var root = new TableLayoutPanel
            {
                Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 4, Margin = Padding.Empty
            };
            root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 126));
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 52));
            root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 60));
            Controls.Add(root);

            masthead = new TableLayoutPanel
            {
                Dock = DockStyle.Fill, Margin = Padding.Empty, Padding = new Padding(24, 20, 24, 15),
                ColumnCount = 2, RowCount = 2, BackColor = theme.Header
            };
            masthead.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            masthead.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 128));
            masthead.RowStyles.Add(new RowStyle(SizeType.Percent, 64));
            masthead.RowStyles.Add(new RowStyle(SizeType.Percent, 36));
            var title = MakeLabel("블루투스 배터리", titleFont, Color.White, ContentAlignment.MiddleLeft);
            masthead.Controls.Add(title, 0, 0);
            subtitle = MakeLabel(demo ? "예시 기기 미리보기" : "기기별 배터리 잔량", normalFont, theme.HeaderMuted,
                ContentAlignment.MiddleLeft);
            masthead.Controls.Add(subtitle, 0, 1);
            refreshButton = new AppButton
            {
                Text = "새로 고침", Font = boldFont, ForeColor = theme.ActionText, BackColor = theme.Action, Margin = Padding.Empty
            };
            refreshButton.AccessibleDescription = "배터리 정보를 다시 읽습니다. 단축키 F5.";
            refreshButton.Anchor = AnchorStyles.Left | AnchorStyles.Right;
            refreshButton.Height = 39;
            refreshButton.Click += async (sender, args) => await RefreshReadingsAsync();
            masthead.Controls.Add(refreshButton, 1, 0);
            preferences = new AppButton
            {
                Text = "설정", Font = boldFont, ForeColor = Color.White, BackColor = theme.Header,
                Anchor = AnchorStyles.Left | AnchorStyles.Right, Height = 32, Margin = Padding.Empty,
                Outline = theme.HeaderOutline
            };
            preferences.Click += (sender, args) => OpenSettings();
            masthead.Controls.Add(preferences, 1, 1);
            root.Controls.Add(masthead, 0, 0);

            summary = MakeLabel("기기 확인 중…", boldFont, theme.Ink, ContentAlignment.MiddleLeft);
            summary.Padding = new Padding(24, 3, 24, 0);
            root.Controls.Add(summary, 0, 1);

            scroller = new Panel
            {
                Dock = DockStyle.Fill, AutoScroll = true, Margin = new Padding(24, 0, 24, 0),
                BackColor = theme.Background
            };
            root.Controls.Add(scroller, 0, 2);

            var footer = new TableLayoutPanel
            {
                Dock = DockStyle.Fill, Margin = Padding.Empty, Padding = new Padding(24, 6, 24, 9),
                ColumnCount = 2, RowCount = 1
            };
            footer.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            footer.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            updated = MakeLabel("", smallFont, theme.Muted, ContentAlignment.MiddleLeft);
            footer.Controls.Add(updated, 0, 0);
            bluetoothSettingsButton = MakeButton("Bluetooth 설정 열기", theme.Accent, theme.Background);
            bluetoothSettingsButton.Padding = new Padding(6, 0, 6, 0);
            bluetoothSettingsButton.AutoSize = true;
            bluetoothSettingsButton.Anchor = AnchorStyles.Right;
            bluetoothSettingsButton.Height = 36;
            bluetoothSettingsButton.Click += OpenBluetoothSettings;
            footer.Controls.Add(bluetoothSettingsButton, 1, 0);
            root.Controls.Add(footer, 0, 3);

            preview = new TrayPreview();
            alertPreview = new TrayPreview(true);
            alertPreview.AlertActivated += (sender, args) => RestoreFromTray();
            tray = new BatteryTray(appIcon, RestoreFromTray, () => BeginInvoke(new Action(OpenSettings)),
                Close, RecoverWindow, ShowPreview, HideTrayPreviews);
            HandleCreated += (sender, args) => theme.ApplyWindowFrame(this);
            theme.ApplyWindowFrame(this);
            Resize += (sender, args) =>
            {
                if (restoring || resourcesDisposed)
                    return;

                if (WindowState == FormWindowState.Minimized)
                {
                    if (settings.MinimizeToTray && tray.EnsureRegistered())
                    {
                        hiddenToTray = true;
                        Hide();
                    }
                }
                else
                {
                    lastWindowState = WindowState;
                }
            };
            timer.Tick += async (sender, args) => await RefreshReadingsAsync();
            Shown += async (sender, args) => await StartMonitoringAsync();
        }

        public void ScheduleStartup()
        {
            CreateHandle();
            BeginInvoke(new Action(Start));
        }

        private async void Start()
        {
            if (resourcesDisposed)
                return;

            if (settings.StartInTray)
            {
                for (int attempt = 0; attempt < 5 && !resourcesDisposed; attempt++)
                {
                    if (tray.EnsureRegistered())
                    {
                        hiddenToTray = true;
                        await StartMonitoringAsync();
                        return;
                    }
                    if (attempt < 4)
                        await Task.Delay(350);
                }
            }
            if (!resourcesDisposed)
                Show();
        }

        private async Task StartMonitoringAsync()
        {
            if (monitoringStarted || resourcesDisposed)
                return;

            monitoringStarted = true;
            tray.EnsureRegistered();
            await RefreshReadingsAsync();
            if (!resourcesDisposed && !demo)
                timer.Start();
        }

        private void ApplyTheme()
        {
            var selectedTheme = BatteryTheme.Resolve(settings.Theme);
            if (theme == selectedTheme)
                return;

            theme = selectedTheme;
            theme.ApplyWindowFrame(this);
            BackColor = scroller.BackColor = bluetoothSettingsButton.BackColor = theme.Background;
            masthead.BackColor = preferences.BackColor = theme.Header;
            subtitle.ForeColor = theme.HeaderMuted;
            preferences.Outline = theme.HeaderOutline;
            preferences.Invalidate();
            summary.ForeColor = theme.Ink;
            updated.ForeColor = theme.Muted;
            refreshButton.ForeColor = theme.ActionText;
            refreshButton.BackColor = theme.Action;
            bluetoothSettingsButton.ForeColor = theme.Accent;
            Rerender();
        }

        private void Rerender()
        {
            alertPreview.Hide();
            previousContent = null;
            if (readingFailed)
                ShowReadError();
            else if (currentSnapshot != null)
                Render(currentSnapshot);
            UpdatePreview();
        }

        private void OpenSettings()
        {
            if (resourcesDisposed)
                return;
            if (activeSettings != null)
            {
                activeSettings.Activate();
                return;
            }

            RestoreFromTray();
            bool? startup = demo ? false : StartupRegistration.ReadEnabled();
            using (var dialog = new SettingsDialog(settings, startup))
            {
                activeSettings = dialog;
                try
                {
                    if (dialog.ShowDialog(this) == DialogResult.OK)
                        ApplySettings(dialog.SelectedSettings, dialog.SelectedStartup);
                }
                finally
                {
                    activeSettings = null;
                }
            }
        }

        private void ApplySettings(BatterySettings selected, bool? startup)
        {
            bool thresholdChanged = settings.AlertThreshold != selected.AlertThreshold;
            bool saveFailed = !demo && !selected.Save();
            bool startupFailed = !demo && startup.HasValue
                && !StartupRegistration.SetEnabled(startup.Value, Application.ExecutablePath);
            settings = selected;
            timer.Interval = settings.IntervalSeconds * 1000;
            if (thresholdChanged)
                lowBattery = new LowBatteryAlert();
            var oldTheme = theme;
            ApplyTheme();
            if (oldTheme == theme && thresholdChanged)
                Rerender();
            UpdateStatusText();
            if (saveFailed || startupFailed)
            {
                var message = new System.Collections.Generic.List<string>();
                if (saveFailed)
                    message.Add("이번 실행에는 적용했지만 앱 설정을 저장하지 못했습니다.");
                if (startupFailed)
                    message.Add("Windows 자동 시작 설정을 변경하지 못했습니다.");
                MessageBox.Show(this, string.Join(Environment.NewLine, message), Text, MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
        }

        private void RestoreFromTray()
        {
            if (resourcesDisposed)
                return;

            HideTrayPreviews();
            if (activeSettings != null)
            {
                activeSettings.Activate();
                return;
            }
            restoring = true;
            try
            {
                hiddenToTray = false;
                if (!Visible)
                    Show();
                if (WindowState != lastWindowState)
                    WindowState = lastWindowState;
                Activate();
            }
            finally
            {
                restoring = false;
            }
        }

        private void RecoverWindow()
        {
            if (hiddenToTray)
                RestoreFromTray();
        }

        protected override void WndProc(ref Message message)
        {
            base.WndProc(ref message);
            if ((message.Msg == 0x001A || message.Msg == 0x031A) && !resourcesDisposed
                && tray != null && settings.Theme == ThemeMode.System)
                ApplyTheme();
        }

        private string PreviewPlaceholder()
        {
            if (readingFailed || (currentSnapshot != null && currentSnapshot.ConnectionQueryFailed && currentSnapshot.PropertyQueryFailed))
                return "배터리 정보를 확인할 수 없어요";
            return currentSnapshot == null ? "기기 확인 중…" : "표시할 블루투스 기기가 없어요";
        }

        private void ShowPreview(Point anchor, Rectangle iconBounds)
        {
            alertPreview.Hide();
            preview.Open(anchor, iconBounds, theme, currentSnapshot, PreviewPlaceholder(), settings.AlertThreshold);
        }

        private void HideTrayPreviews()
        {
            preview.Hide();
            alertPreview.Hide();
        }

        private bool NotifyLowBattery(DeviceReading[] due)
        {
            if (due.Length == 0)
                return false;

            if (!preview.Visible && tray.CanShowGraphicalAlert())
            {
                var bounds = tray.GetIconBounds();
                if (!bounds.IsEmpty)
                {
                    alertPreview.OpenAlert(bounds, theme, due, settings.AlertThreshold);
                    System.Media.SystemSounds.Exclamation.Play();
                    return true;
                }
            }

            return tray.NotifyLowBattery(due);
        }

        private void UpdatePreview()
        {
            if (preview.Visible)
                preview.Render(theme, currentSnapshot, PreviewPlaceholder(), settings.AlertThreshold);
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if (keyData == Keys.F5)
            {
                refreshButton.PerformClick();
                return true;
            }
            return base.ProcessCmdKey(ref msg, keyData);
        }

        private async Task RefreshReadingsAsync()
        {
            if (refreshing || resourcesDisposed)
                return;

            refreshing = true;
            refreshButton.Enabled = false;
            try
            {
                if (!demo)
                    tray.EnsureRegistered();
                var result = demo ? DemoSnapshot() : await Task.Run<BluetoothSnapshot>(() => BluetoothReader.ReadAsync());
                if (IsDisposed)
                    return;

                readingFailed = false;
                currentSnapshot = result;
                ApplyTheme();
                Render(result);
                UpdatePreview();
                if (!demo)
                {
                    var due = lowBattery.FindDue(result.Devices, settings.AlertThreshold);
                    if (NotifyLowBattery(due))
                        lowBattery.MarkNotified(due);
                }
                lastChecked = DateTime.Now;
                UpdateStatusText();
            }
            catch (Exception)
            {
                if (IsDisposed)
                    return;

                readingFailed = true;
                currentSnapshot = null;
                ShowReadError();
                UpdatePreview();
                UpdateStatusText();
            }
            finally
            {
                refreshing = false;
                if (!IsDisposed)
                    refreshButton.Enabled = true;
            }
        }

        private void UpdateStatusText()
        {
            if (readingFailed)
                updated.Text = "새로 고침을 눌러 다시 시도할 수 있어요.";
            else if (demo)
                updated.Text = "예시 데이터";
            else
                updated.Text = (lastChecked.HasValue
                    ? "최근 확인 " + lastChecked.Value.ToString("HH:mm:ss", CultureInfo.InvariantCulture) + "  ·  " : "")
                    + settings.IntervalSeconds.ToString("N0", CultureInfo.CurrentCulture) + "초마다 자동 확인";
        }

        private void ShowReadError()
        {
            summary.Text = "기기 확인 실패";
            SetContent("error", MakeEmptyState("배터리 정보를 가져오지 못했어요", "Bluetooth 설정을 확인한 뒤 다시 시도해 주세요."));
        }

        private void Render(BluetoothSnapshot snapshot)
        {
            if (snapshot.Devices.Length == 0)
            {
                bool unavailable = snapshot.ConnectionQueryFailed && snapshot.PropertyQueryFailed;
                summary.Text = unavailable ? "기기 확인 실패" : "표시할 기기 0개";
                string description = unavailable
                    ? "Bluetooth 설정을 확인한 뒤 다시 시도해 주세요."
                    : "Windows에서 기기를 연결한 뒤 새로 고침을 눌러 주세요.";
                string title = unavailable ? "기기 목록을 가져오지 못했어요" : "표시할 블루투스 기기가 없어요";
                SetContent(title, MakeEmptyState(title, description));
                return;
            }

            int withBattery = snapshot.Devices.Count(device => device.Percent.HasValue);
            int confirmed = snapshot.Devices.Count(device => device.ConnectionConfirmed);
            summary.Text = "연결된 기기 " + confirmed + "개  ·  잔량 표시 " + withBattery + "개";
            if (confirmed < snapshot.Devices.Length)
                summary.Text += "  ·  연결 미확인 " + (snapshot.Devices.Length - confirmed) + "개";

            string content = string.Join("\n", snapshot.Devices.Select(device => device.Name.Length + ":" + device.Name
                + "|" + device.Percent + "|" + device.ConnectionConfirmed));
            if (previousContent == content)
                return;

            var list = new TableLayoutPanel
            {
                Dock = DockStyle.Top, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink,
                Margin = Padding.Empty, ColumnCount = 1, RowCount = snapshot.Devices.Length
            };
            list.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            foreach (var device in snapshot.Devices)
            {
                list.RowStyles.Add(new RowStyle(SizeType.Absolute, ScalePx(80)));
                list.Controls.Add(MakeDeviceRow(device));
            }
            SetContent(content, list);
        }

        private Control MakeDeviceRow(DeviceReading device)
        {
            var separator = new Panel { Dock = DockStyle.Fill, BackColor = theme.Line, Padding = new Padding(1), Margin = new Padding(0, 0, 0, ScalePx(8)) };
            var card = new TableLayoutPanel
            {
                Dock = DockStyle.Fill, Margin = Padding.Empty, Padding = new Padding(ScalePx(14), 0, ScalePx(14), 0),
                ColumnCount = 3, RowCount = 1, BackColor = theme.Surface
            };
            card.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            card.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            card.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, ScalePx(102)));
            card.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, ScalePx(132)));
            separator.Controls.Add(card);

            var name = MakeLabel(device.Name, boldFont, theme.Ink, ContentAlignment.MiddleLeft);
            name.AutoEllipsis = true;
            name.AccessibleName = device.Name;
            if (device.ConnectionConfirmed)
            {
                card.Controls.Add(name, 0, 0);
            }
            else
            {
                var detail = new TableLayoutPanel { Dock = DockStyle.Fill, Margin = Padding.Empty, ColumnCount = 1, RowCount = 2 };
                detail.RowStyles.Add(new RowStyle(SizeType.Percent, 58));
                detail.RowStyles.Add(new RowStyle(SizeType.Percent, 42));
                name.TextAlign = ContentAlignment.BottomLeft;
                detail.Controls.Add(name, 0, 0);
                detail.Controls.Add(MakeLabel("Windows에 기록된 값", smallFont, theme.Muted, ContentAlignment.TopLeft), 0, 1);
                card.Controls.Add(detail, 0, 0);
            }

            if (device.Percent.HasValue)
            {
                int percent = device.Percent.Value;
                bool low = percent <= settings.AlertThreshold;
                Color color = low ? theme.Low : theme.Ink;
                card.Controls.Add(new BatteryBar(percent, theme, low)
                    { Dock = DockStyle.Fill, Margin = Padding.Empty }, 1, 0);
                var value = MakeLabel(percent + "%", percentFont, color, ContentAlignment.MiddleRight);
                value.AccessibleName = "배터리 잔량 " + percent + "퍼센트";
                card.Controls.Add(value, 2, 0);
            }
            else
            {
                var unknown = MakeLabel("잔량 확인 불가", smallFont, theme.Muted, ContentAlignment.MiddleRight);
                card.Controls.Add(unknown, 2, 0);
            }
            return separator;
        }

        private Control MakeEmptyState(string title, string description)
        {
            var card = new TableLayoutPanel
            {
                BackColor = theme.Surface, Dock = DockStyle.Fill, Margin = Padding.Empty,
                Padding = new Padding(ScalePx(16)), ColumnCount = 1, RowCount = 4
            };
            card.RowStyles.Add(new RowStyle(SizeType.Percent, 50));
            card.RowStyles.Add(new RowStyle(SizeType.Absolute, ScalePx(31)));
            card.RowStyles.Add(new RowStyle(SizeType.Absolute, ScalePx(31)));
            card.RowStyles.Add(new RowStyle(SizeType.Percent, 50));
            card.Controls.Add(MakeLabel(title, boldFont, theme.Ink, ContentAlignment.MiddleCenter), 0, 1);
            card.Controls.Add(MakeLabel(description, smallFont, theme.Muted, ContentAlignment.MiddleCenter), 0, 2);
            return card;
        }

        private void SetContent(string content, Control control)
        {
            if (previousContent == content)
            {
                control.Dispose();
                return;
            }

            previousContent = content;
            var position = scroller.AutoScrollPosition;
            scroller.SuspendLayout();
            foreach (var existing in scroller.Controls.Cast<Control>().ToArray())
                existing.Dispose();
            scroller.Controls.Add(control);
            scroller.ResumeLayout(true);
            scroller.AutoScrollPosition = new Point(-position.X, -position.Y);
        }

        private void OpenBluetoothSettings(object sender, EventArgs args)
        {
            try
            {
                Process.Start(new ProcessStartInfo("ms-settings:bluetooth") { UseShellExecute = true });
            }
            catch (Win32Exception)
            {
                MessageBox.Show(this, "Windows 설정에서 Bluetooth를 검색해 주세요.", Text, MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
        }

        private int ScalePx(int value)
        {
            return (int)Math.Round(value * CurrentAutoScaleDimensions.Width / 96);
        }

        private static Label MakeLabel(string text, Font font, Color color, ContentAlignment alignment)
        {
            return new Label
            {
                Text = text, Dock = DockStyle.Fill, Font = font, ForeColor = color, Margin = Padding.Empty,
                TextAlign = alignment, UseMnemonic = false
            };
        }

        private Button MakeButton(string text, Color foreground, Color background)
        {
            var button = new Button
            {
                Text = text, Font = boldFont, ForeColor = foreground, BackColor = background, Margin = Padding.Empty,
                FlatStyle = FlatStyle.Flat, UseVisualStyleBackColor = false
            };
            button.FlatAppearance.BorderSize = 0;
            return button;
        }

        private static BluetoothSnapshot DemoSnapshot()
        {
            return new BluetoothSnapshot
            {
                Devices = new[]
                {
                    new DeviceReading { Name = "무선 이어폰", Percent = 18, ConnectionConfirmed = true },
                    new DeviceReading { Name = "블루투스 마우스", Percent = 74, ConnectionConfirmed = true },
                    new DeviceReading { Name = "무선 키보드", Percent = 100, ConnectionConfirmed = true },
                    new DeviceReading { Name = "게임 컨트롤러", ConnectionConfirmed = true }
                }
            };
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing && !resourcesDisposed)
            {
                resourcesDisposed = true;
                timer.Dispose();
                tray.Dispose();
                preview.Dispose();
                alertPreview.Dispose();
                base.Dispose(disposing);
                appIcon.Dispose();
                titleFont.Dispose();
                normalFont.Dispose();
                boldFont.Dispose();
                smallFont.Dispose();
                percentFont.Dispose();
                return;
            }
            base.Dispose(disposing);
        }

    }
}
