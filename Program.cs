using System;
using System.ComponentModel;
using System.Diagnostics;
using System.Drawing;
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
            if (args.Length == 1 && args[0] == "--unregister-installed-startup")
                return StartupRegistration.RemoveForExecutable(Application.ExecutablePath) ? 0 : 1;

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
        private readonly Label title;
        private readonly Label subtitle;
        private readonly Label summary;
        private readonly Label updated;
        private readonly Panel scroller;
        private BatterySettings settings;
        private UiText text;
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
            text = new UiText(settings.Language);
            timer.Interval = settings.IntervalSeconds * 1000;
            theme = BatteryTheme.Resolve(settings.Theme);
            Text = text[demo ? TextId.DemoTitle : TextId.App];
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
            masthead.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 145));
            masthead.RowStyles.Add(new RowStyle(SizeType.Percent, 64));
            masthead.RowStyles.Add(new RowStyle(SizeType.Percent, 36));
            title = MakeLabel(text[TextId.App], titleFont, Color.White, ContentAlignment.MiddleLeft);
            title.AutoEllipsis = true;
            masthead.Controls.Add(title, 0, 0);
            subtitle = MakeLabel(text[demo ? TextId.DemoSubtitle : TextId.Subtitle], normalFont, theme.HeaderMuted,
                ContentAlignment.MiddleLeft);
            masthead.Controls.Add(subtitle, 0, 1);
            refreshButton = new AppButton
            {
                Text = text[TextId.Refresh], Font = boldFont, ForeColor = theme.ActionText, BackColor = theme.Action, Margin = Padding.Empty
            };
            refreshButton.AccessibleDescription = text[TextId.RefreshHelp];
            refreshButton.Anchor = AnchorStyles.Left | AnchorStyles.Right;
            refreshButton.Height = 39;
            refreshButton.Click += async (sender, args) => await RefreshReadingsAsync();
            masthead.Controls.Add(refreshButton, 1, 0);
            preferences = new AppButton
            {
                Text = text[TextId.Settings], Font = boldFont, ForeColor = Color.White, BackColor = theme.Header,
                Anchor = AnchorStyles.Left | AnchorStyles.Right, Height = 32, Margin = Padding.Empty,
                Outline = theme.HeaderOutline
            };
            preferences.Click += (sender, args) => OpenSettings();
            masthead.Controls.Add(preferences, 1, 1);
            root.Controls.Add(masthead, 0, 0);

            summary = MakeLabel(text[TextId.Checking], boldFont, theme.Ink, ContentAlignment.MiddleLeft);
            summary.AutoEllipsis = true;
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
            bluetoothSettingsButton = MakeButton(text[TextId.WindowsBluetooth], theme.Accent, theme.Background);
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
            tray = new BatteryTray(appIcon, text, RestoreFromTray, () => BeginInvoke(new Action(OpenSettings)),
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
            bool languageChanged = settings.Language != selected.Language;
            bool saveFailed = !demo && !selected.Save();
            bool startupFailed = !demo && startup.HasValue
                && !StartupRegistration.SetEnabled(startup.Value, Application.ExecutablePath);
            settings = selected;
            if (languageChanged)
                ApplyLanguage();
            timer.Interval = settings.IntervalSeconds * 1000;
            if (thresholdChanged)
                lowBattery = new LowBatteryAlert();
            var oldTheme = theme;
            ApplyTheme();
            if (oldTheme == theme && (thresholdChanged || languageChanged))
                Rerender();
            UpdateStatusText();
            if (saveFailed || startupFailed)
            {
                var message = new System.Collections.Generic.List<string>();
                if (saveFailed)
                    message.Add(text[TextId.SaveFailed]);
                if (startupFailed)
                    message.Add(text[TextId.StartupFailed]);
                MessageBox.Show(this, string.Join(Environment.NewLine, message), Text, MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
        }

        private void ApplyLanguage()
        {
            text = new UiText(settings.Language);
            Text = text[demo ? TextId.DemoTitle : TextId.App];
            title.Text = text[TextId.App];
            subtitle.Text = text[demo ? TextId.DemoSubtitle : TextId.Subtitle];
            refreshButton.Text = text[TextId.Refresh];
            refreshButton.AccessibleDescription = text[TextId.RefreshHelp];
            preferences.Text = text[TextId.Settings];
            bluetoothSettingsButton.Text = text[TextId.WindowsBluetooth];
            if (!readingFailed && currentSnapshot == null)
                summary.Text = text[TextId.Checking];
            if (demo && currentSnapshot != null)
                currentSnapshot = DemoSnapshot();
            tray.ApplyLanguage(text);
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
                return text[TextId.BatteryUnavailable];
            return text[currentSnapshot == null ? TextId.Checking : TextId.NoDevices];
        }

        private void ShowPreview(Point anchor, Rectangle iconBounds)
        {
            alertPreview.Hide();
            preview.Open(anchor, iconBounds, theme, text, currentSnapshot, PreviewPlaceholder(), settings.AlertThreshold);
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
                    alertPreview.OpenAlert(bounds, theme, text, due, settings.AlertThreshold);
                    System.Media.SystemSounds.Exclamation.Play();
                    return true;
                }
            }

            return tray.NotifyLowBattery(due);
        }

        private void UpdatePreview()
        {
            if (preview.Visible)
                preview.Render(theme, text, currentSnapshot, PreviewPlaceholder(), settings.AlertThreshold);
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
                updated.Text = text[TextId.RefreshRetry];
            else if (demo)
                updated.Text = text[TextId.SampleData];
            else
                updated.Text = (lastChecked.HasValue
                    ? text.Format(TextId.LastChecked, lastChecked.Value.ToString("HH:mm:ss", text.Culture)) + "  ·  " : "")
                    + text.Format(TextId.RefreshInterval, settings.IntervalSeconds);
        }

        private void ShowReadError()
        {
            summary.Text = text[TextId.ScanFailed];
            SetContent("error", MakeEmptyState(text[TextId.BatteryUnavailable], text[TextId.BluetoothRetry]));
        }

        private void Render(BluetoothSnapshot snapshot)
        {
            if (snapshot.Devices.Length == 0)
            {
                bool unavailable = snapshot.ConnectionQueryFailed && snapshot.PropertyQueryFailed;
                summary.Text = text[unavailable ? TextId.ScanFailed : TextId.EmptyCount];
                string description = unavailable
                    ? text[TextId.BluetoothRetry] : text[TextId.ConnectAndRefresh];
                string title = text[unavailable ? TextId.ListUnavailable : TextId.NoDevices];
                SetContent(title, MakeEmptyState(title, description));
                return;
            }

            int withBattery = snapshot.Devices.Count(device => device.Percent.HasValue);
            int confirmed = snapshot.Devices.Count(device => device.ConnectionConfirmed);
            summary.Text = text.Format(TextId.DeviceCounts, confirmed, withBattery);
            if (confirmed < snapshot.Devices.Length)
                summary.Text += "  ·  " + text.Format(TextId.UnconfirmedCount, snapshot.Devices.Length - confirmed);

            string content = string.Join("\n", snapshot.Devices.Select(device => (device.Name ?? "").Length + ":" + device.Name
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

            string deviceName = text.DeviceName(device);
            var name = MakeLabel(deviceName, boldFont, theme.Ink, ContentAlignment.MiddleLeft);
            name.AutoEllipsis = true;
            name.AccessibleName = deviceName;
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
                detail.Controls.Add(MakeLabel(text[TextId.CachedReading], smallFont, theme.Muted, ContentAlignment.TopLeft), 0, 1);
                card.Controls.Add(detail, 0, 0);
            }

            if (device.Percent.HasValue)
            {
                int percent = device.Percent.Value;
                bool low = percent <= settings.AlertThreshold;
                Color color = low ? theme.Low : theme.Ink;
                card.Controls.Add(new BatteryBar(percent, theme, low)
                    { Dock = DockStyle.Fill, Margin = Padding.Empty }, 1, 0);
                var value = MakeLabel(text.Format(TextId.Percent, percent), percentFont, color, ContentAlignment.MiddleRight);
                value.AccessibleName = text.Format(TextId.BatteryPercent, percent);
                card.Controls.Add(value, 2, 0);
            }
            else
            {
                var unknown = MakeLabel(text[TextId.UnknownCharge], smallFont, theme.Muted, ContentAlignment.MiddleRight);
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
                MessageBox.Show(this, text[TextId.OpenWindowsBluetooth], Text, MessageBoxButtons.OK, MessageBoxIcon.Information);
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

        private BluetoothSnapshot DemoSnapshot()
        {
            return new BluetoothSnapshot
            {
                Devices = new[]
                {
                    new DeviceReading { Name = text[TextId.DemoEarbuds], Percent = 18, ConnectionConfirmed = true },
                    new DeviceReading { Name = text[TextId.DemoMouse], Percent = 74, ConnectionConfirmed = true },
                    new DeviceReading { Name = text[TextId.DemoKeyboard], Percent = 100, ConnectionConfirmed = true },
                    new DeviceReading { Name = text[TextId.DemoController], ConnectionConfirmed = true }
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
