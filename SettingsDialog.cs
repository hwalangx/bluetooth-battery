using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.Windows.Forms;

namespace BluetoothBattery
{
    internal sealed class AppButton : Button
    {
        public Color Outline = Color.Transparent;

        public AppButton()
        {
            FlatStyle = FlatStyle.Flat;
            FlatAppearance.BorderSize = 0;
            SetStyle(ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            Cursor = Cursors.Hand;
            UseMnemonic = false;
        }

        protected override void OnPaint(PaintEventArgs args)
        {
            int width = ClientSize.Width - 2;
            int height = ClientSize.Height - 2;
            if (width <= 0 || height <= 0)
                return;

            var graphics = args.Graphics;
            graphics.Clear(Parent != null ? Parent.BackColor : BackColor);
            graphics.SmoothingMode = SmoothingMode.AntiAlias;
            int corner = Math.Min(Math.Min(width, height), (int)Math.Round(16 * graphics.DpiX / 96));
            var body = new Rectangle(1, 1, width, height);
            using (var path = new GraphicsPath())
            {
                path.AddArc(body.Left, body.Top, corner, corner, 180, 90);
                path.AddArc(body.Right - corner, body.Top, corner, corner, 270, 90);
                path.AddArc(body.Right - corner, body.Bottom - corner, corner, corner, 0, 90);
                path.AddArc(body.Left, body.Bottom - corner, corner, corner, 90, 90);
                path.CloseFigure();
                bool hovered = Enabled && ClientRectangle.Contains(PointToClient(Cursor.Position));
                using (var fill = new SolidBrush(hovered ? ControlPaint.Light(BackColor, 0.12f) : BackColor))
                    graphics.FillPath(fill, path);
                if (Outline.A > 0)
                    using (var stroke = new Pen(Outline))
                        graphics.DrawPath(stroke, path);
            }

            TextRenderer.DrawText(graphics, Text, Font, ClientRectangle, Enabled ? ForeColor : ControlPaint.Dark(ForeColor),
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis);
            if (Focused && ShowFocusCues)
                ControlPaint.DrawFocusRectangle(graphics, Rectangle.Inflate(body, -5, -5), ForeColor, BackColor);
        }
    }

    internal sealed class SettingsDialog : Form
    {
        private readonly Font normal = new Font("맑은 고딕", 10);
        private readonly Font bold = new Font("맑은 고딕", 10, FontStyle.Bold);
        private readonly Font small = new Font("맑은 고딕", 9);
        private readonly Font title = new Font("맑은 고딕", 20, FontStyle.Bold);
        private readonly TextBox intervalInput;
        private readonly TextBox thresholdInput;
        private readonly CheckBox startupEnabled;
        private readonly bool? initialStartup;
        private readonly CheckBox minimizeToTray;
        private readonly CheckBox startInTray;
        private readonly Label error;
        private readonly RadioButton[] themeChoices;
        private readonly RadioButton[] languageChoices;
        private readonly UiText text;
        private BatteryTheme palette;
        private readonly AppButton cancel;
        private readonly AppButton save;
        private bool fontsDisposed;

        public BatterySettings SelectedSettings { get; private set; }
        public bool? SelectedStartup { get; private set; }

        public SettingsDialog(BatterySettings settings, bool? startup)
        {
            initialStartup = startup;
            palette = BatteryTheme.Resolve(settings.Theme);
            text = new UiText(settings.Language);
            Text = text[TextId.SettingsTitle];
            FormBorderStyle = FormBorderStyle.FixedDialog;
            StartPosition = FormStartPosition.CenterParent;
            ShowInTaskbar = false;
            MaximizeBox = MinimizeBox = false;
            AutoScaleDimensions = new SizeF(96F, 96F);
            AutoScaleMode = AutoScaleMode.Dpi;
            ClientSize = new Size(532, 604);
            AutoScroll = true;
            Font = normal;

            var root = new TableLayoutPanel
            {
                Dock = DockStyle.Top, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink,
                Padding = new Padding(26, 16, 26, 20), ColumnCount = 1, RowCount = 13
            };
            foreach (int height in new[] { 48, 26, 50, 26, 50, 72, 72, 28, 35, 35, 35, 28, 48 })
                root.RowStyles.Add(new RowStyle(SizeType.Absolute, height));
            Controls.Add(root);
            root.Controls.Add(Label(text[TextId.Settings], title, false), 0, 0);
            root.Controls.Add(Label(text[TextId.Theme], bold, false), 0, 1);
            root.Controls.Add(Choices(new[] { text[TextId.System], text[TextId.Light], text[TextId.Dark] },
                (int)settings.Theme, out themeChoices), 0, 2);
            root.Controls.Add(Label(text[TextId.Language], bold, false), 0, 3);
            root.Controls.Add(Choices(new[] { "English", "한국어", "日本語", "Deutsch" }, (int)settings.Language, out languageChoices), 0, 4);

            root.Controls.Add(NumberRow(text[TextId.PollInterval], text[TextId.SecondsRange], text[TextId.SecondsUnit], settings.IntervalSeconds, 4, out intervalInput), 0, 5);
            root.Controls.Add(NumberRow(text[TextId.AlertThreshold], text[TextId.ThresholdHint], "%", settings.AlertThreshold, 2, out thresholdInput), 0, 6);
            root.Controls.Add(Label(text[TextId.StartupSection], bold, false), 0, 7);
            startupEnabled = Option(text[TextId.StartupEnabled], startup == true);
            startupEnabled.Enabled = startup.HasValue;
            if (!startup.HasValue)
                startupEnabled.AccessibleDescription = text[TextId.StartupUnavailable];
            minimizeToTray = Option(text[TextId.MinimizeToTray], settings.MinimizeToTray);
            startInTray = Option(text[TextId.StartInTray], settings.StartInTray);
            root.Controls.Add(startupEnabled, 0, 8);
            root.Controls.Add(minimizeToTray, 0, 9);
            root.Controls.Add(startInTray, 0, 10);
            error = Label("", small, false);
            error.Tag = "error";
            root.Controls.Add(error, 0, 11);

            var actions = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.RightToLeft, WrapContents = false };
            save = new AppButton { Text = text[TextId.Save], Font = bold, Size = new Size(104, 40), Margin = Padding.Empty };
            cancel = new AppButton { Text = text[TextId.Cancel], Font = bold, Size = new Size(104, 40), Margin = new Padding(0, 0, 8, 0), DialogResult = DialogResult.Cancel };
            save.Click += (sender, args) => SaveSelection();
            actions.Controls.Add(save);
            actions.Controls.Add(cancel);
            root.Controls.Add(actions, 0, 12);
            AcceptButton = save;
            CancelButton = cancel;
            foreach (var choice in themeChoices)
                choice.CheckedChanged += (sender, args) => { if (((RadioButton)sender).Checked) UpdatePalette(); };
            foreach (var choice in languageChoices)
                choice.CheckedChanged += (sender, args) => { if (((RadioButton)sender).Checked) PaintChoices(languageChoices); };
            UpdatePalette();
        }

        private Control Choices(string[] names, int selected, out RadioButton[] choices)
        {
            var row = new TableLayoutPanel
            {
                Dock = DockStyle.Fill, ColumnCount = names.Length, RowCount = 1, Margin = new Padding(0, 0, 0, 10)
            };
            choices = new RadioButton[names.Length];
            for (int index = 0; index < names.Length; index++)
            {
                row.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f / names.Length));
                var choice = new RadioButton
                {
                    Text = names[index], Appearance = Appearance.Button, FlatStyle = FlatStyle.Flat,
                    Font = bold, Dock = DockStyle.Fill, Margin = new Padding(0, 0, index == names.Length - 1 ? 0 : 7, 0),
                    TextAlign = ContentAlignment.MiddleCenter, Cursor = Cursors.Hand, UseVisualStyleBackColor = false,
                    Checked = index == selected
                };
                choice.FlatAppearance.BorderSize = 1;
                choices[index] = choice;
                row.Controls.Add(choice, index, 0);
            }
            return row;
        }

        private CheckBox Option(string text, bool enabled)
        {
            return new CheckBox
            {
                Text = text, Checked = enabled, Dock = DockStyle.Fill, Font = normal, FlatStyle = FlatStyle.Flat,
                CheckAlign = ContentAlignment.MiddleLeft, TextAlign = ContentAlignment.MiddleLeft,
                Padding = new Padding(12, 0, 0, 0), Margin = new Padding(0, 0, 0, 3),
                Cursor = Cursors.Hand, UseVisualStyleBackColor = false
            };
        }

        private ThemeMode ChosenTheme
        {
            get
            {
                int selected = Array.FindIndex(themeChoices, choice => choice.Checked);
                return selected < 0 ? ThemeMode.System : (ThemeMode)selected;
            }
        }

        private Control NumberRow(string text, string hint, string unit, int value, int maxLength, out TextBox input)
        {
            var row = new TableLayoutPanel
            {
                Dock = DockStyle.Fill, ColumnCount = 3, RowCount = 2,
                Margin = new Padding(0, 0, 0, 9), Padding = new Padding(12, 7, 12, 7), Tag = "input"
            };
            row.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            row.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 86));
            row.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 32));
            row.RowStyles.Add(new RowStyle(SizeType.Percent, 55));
            row.RowStyles.Add(new RowStyle(SizeType.Percent, 45));
            row.Controls.Add(Label(text, bold, false), 0, 0);
            row.Controls.Add(Label(hint, small, true), 0, 1);
            input = new TextBox
            {
                Text = value.ToString(CultureInfo.InvariantCulture), MaxLength = maxLength,
                AccessibleName = text + " " + unit, Anchor = AnchorStyles.Left | AnchorStyles.Right,
                TextAlign = HorizontalAlignment.Right, Font = bold, BorderStyle = BorderStyle.FixedSingle,
                Margin = new Padding(0, 0, 8, 0)
            };
            row.Controls.Add(input, 1, 0);
            row.SetRowSpan(input, 2);
            var suffix = Label(unit, small, true);
            row.Controls.Add(suffix, 2, 0);
            row.SetRowSpan(suffix, 2);
            return row;
        }

        private static Label Label(string text, Font font, bool muted)
        {
            return new Label
            {
                Text = text, Font = font, Dock = DockStyle.Fill, Margin = Padding.Empty,
                TextAlign = ContentAlignment.MiddleLeft, Tag = muted ? "muted" : null, UseMnemonic = false
            };
        }

        private void UpdatePalette()
        {
            palette = BatteryTheme.Resolve(ChosenTheme);
            BackColor = palette.Background;
            palette.ApplyWindowFrame(this);
            ColorControls(this);
            PaintChoices(themeChoices);
            PaintChoices(languageChoices);
            save.ForeColor = palette.ActionText;
            save.BackColor = palette.Action;
            cancel.ForeColor = palette.Ink;
            cancel.BackColor = palette.Surface;
            cancel.Outline = palette.Line;
            cancel.Invalidate();
        }

        private void PaintChoices(RadioButton[] choices)
        {
            foreach (var choice in choices)
            {
                choice.BackColor = palette.Surface;
                choice.ForeColor = choice.Checked ? palette.ActionText : palette.Ink;
                choice.FlatAppearance.CheckedBackColor = palette.Action;
                choice.FlatAppearance.MouseOverBackColor = choice.Checked ? palette.Action : palette.Line;
                choice.FlatAppearance.BorderColor = choice.Checked ? palette.Action : palette.Line;
                choice.Invalidate();
            }
        }

        protected override void OnHandleCreated(EventArgs args)
        {
            base.OnHandleCreated(args);
            if (palette != null)
                palette.ApplyWindowFrame(this);
        }

        protected override void OnLoad(EventArgs args)
        {
            base.OnLoad(args);
            int available = (Owner == null ? Screen.FromControl(this) : Screen.FromControl(Owner)).WorkingArea.Height;
            Height = Math.Min(Height, available);
        }

        private void ColorControls(Control parent)
        {
            foreach (Control control in parent.Controls)
            {
                if (Equals(control.Tag, "input") || control is TextBox || control is CheckBox)
                    control.BackColor = palette.Surface;
                if (control is Label || control is TextBox || control is CheckBox)
                    control.ForeColor = Equals(control.Tag, "error") ? palette.Low :
                        Equals(control.Tag, "muted") ? palette.Muted : palette.Ink;
                ColorControls(control);
            }
        }

        private void SaveSelection()
        {
            int interval;
            int threshold;
            if (!ReadNumber(intervalInput, BatterySettings.MinimumIntervalSeconds, BatterySettings.MaximumIntervalSeconds, out interval))
            {
                error.Text = text[TextId.InvalidInterval];
                intervalInput.SelectAll();
                intervalInput.Focus();
                return;
            }
            if (!ReadNumber(thresholdInput, BatterySettings.MinimumThreshold, BatterySettings.MaximumThreshold, out threshold))
            {
                error.Text = text[TextId.InvalidThreshold];
                thresholdInput.SelectAll();
                thresholdInput.Focus();
                return;
            }
            int selectedLanguage = Array.FindIndex(languageChoices, choice => choice.Checked);
            var language = selectedLanguage < 0 ? UiText.DefaultLanguage() : (UiLanguage)selectedLanguage;
            SelectedSettings = new BatterySettings(ChosenTheme, interval, threshold, minimizeToTray.Checked, startInTray.Checked, language);
            SelectedStartup = startupEnabled.Enabled && startupEnabled.Checked != initialStartup
                ? (bool?)startupEnabled.Checked : null;
            DialogResult = DialogResult.OK;
        }

        private static bool ReadNumber(TextBox input, int min, int max, out int number)
        {
            return int.TryParse(input.Text.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out number)
                && number >= min && number <= max;
        }

        protected override void Dispose(bool disposing)
        {
            base.Dispose(disposing);
            if (disposing && !fontsDisposed)
            {
                fontsDisposed = true;
                normal.Dispose();
                bold.Dispose();
                small.Dispose();
                title.Dispose();
            }
        }
    }
}
