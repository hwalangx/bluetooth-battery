using System;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace BluetoothBattery
{
    internal sealed class TrayPreview : Form
    {
        private readonly Font normal = new Font("맑은 고딕", 9);
        private readonly Font strong = new Font("맑은 고딕", 9, FontStyle.Bold);
        private readonly TableLayoutPanel rows;
        private readonly bool isAlert;
        private readonly Timer lifetime;
        private Point anchor;
        private Rectangle iconBounds;
        private Rectangle hoverArea;
        private int outsideTicks;
        public event EventHandler AlertActivated;

        public TrayPreview(bool isAlert = false)
        {
            this.isAlert = isAlert;
            lifetime = new Timer { Interval = isAlert ? 8000 : 90 };
            AutoScaleMode = AutoScaleMode.None;
            FormBorderStyle = FormBorderStyle.FixedSingle;
            ControlBox = false;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.Manual;
            TopMost = true;
            rows = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2 };
            Controls.Add(rows);
            if (isAlert)
            {
                rows.Click += OnAlertClick;
                lifetime.Tick += (sender, args) => Hide();
            }
            else
            {
                lifetime.Tick += (sender, args) =>
                {
                    var pointer = Cursor.Position;
                    if (hoverArea.Contains(pointer) || Bounds.Contains(pointer))
                        outsideTicks = 0;
                    else if (++outsideTicks >= 3)
                        Hide();
                };
            }
        }

        protected override bool ShowWithoutActivation { get { return true; } }

        protected override CreateParams CreateParams
        {
            get
            {
                var parameters = base.CreateParams;
                parameters.ExStyle |= 0x08000000 | 0x00000080; // WS_EX_NOACTIVATE | WS_EX_TOOLWINDOW
                return parameters;
            }
        }

        public void Open(Point point, Rectangle bounds, BatteryTheme theme, UiText text, BluetoothSnapshot snapshot, string placeholder, int threshold)
        {
            if (Visible)
            {
                if (bounds.Contains(point))
                {
                    outsideTicks = 0;
                    hoverArea = bounds;
                    hoverArea.Inflate(6, 6);
                }
                return;
            }

            anchor = point;
            iconBounds = bounds;
            outsideTicks = 0;
            Render(theme, text, snapshot, placeholder, threshold);
            Show();
        }

        public void Render(BatteryTheme theme, UiText text, BluetoothSnapshot snapshot, string placeholder, int threshold)
        {
            RenderRows(theme, text, snapshot == null ? new DeviceReading[0] : snapshot.Devices, placeholder, threshold);
        }

        public void OpenAlert(Rectangle bounds, BatteryTheme theme, UiText text, DeviceReading[] devices, int threshold)
        {
            anchor = new Point(bounds.Left + bounds.Width / 2, bounds.Top + bounds.Height / 2);
            iconBounds = bounds;
            RenderRows(theme, text, devices, "", threshold);
            lifetime.Stop();
            if (!Visible)
                Show();
            lifetime.Start();
        }

        private void RenderRows(BatteryTheme theme, UiText text, DeviceReading[] devices, string placeholder, int threshold)
        {
            using (var graphics = CreateGraphics())
            {
                float scale = graphics.DpiX / 96f;
                var area = Screen.FromPoint(anchor).WorkingArea;
                int headerHeight = (int)Math.Round(32 * scale);
                int labelHeight = (int)Math.Round(25 * scale);
                int graphHeight = (int)Math.Round(15 * scale);
                int rowHeight = labelHeight + graphHeight;
                int padding = (int)Math.Round(12 * scale);
                int width = Math.Min(area.Width, (int)Math.Round(350 * scale));
                int gap = (int)Math.Round(5 * scale);
                int margin = (int)Math.Round(6 * scale);
                hoverArea = iconBounds.IsEmpty ? new Rectangle(anchor, Size.Empty) : iconBounds;
                hoverArea.Inflate(margin, margin);
                int maxDevices = Math.Max(1, Math.Min(8, (area.Height - padding * 2 - headerHeight * 2) / rowHeight));
                int hidden = Math.Max(0, devices.Length - maxDevices);

                rows.SuspendLayout();
                foreach (var control in rows.Controls.Cast<Control>().ToArray())
                    control.Dispose();
                rows.ColumnStyles.Clear();
                rows.RowStyles.Clear();
                rows.RowCount = 0;
                rows.BackColor = theme.Surface;
                rows.Padding = new Padding(padding);
                rows.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
                int percentWidth = TextRenderer.MeasureText(graphics, text[TextId.UnknownCharge], strong).Width + gap;
                rows.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, Math.Max(percentWidth, (int)Math.Round(72 * scale))));
                AddFullRow(text[isAlert ? TextId.LowBattery : TextId.App], strong, isAlert ? theme.Low : theme.Ink, headerHeight);
                if (devices.Length == 0)
                    AddFullRow(placeholder, normal, theme.Muted, labelHeight);

                foreach (var device in devices.Take(maxDevices))
                {
                    int row = AddRow(labelHeight);
                    string name = text.DeviceName(device) + (device.ConnectionConfirmed ? "" : " · " + text[TextId.Unconfirmed]);
                    AddControl(MakeLabel(name, normal, theme.Ink, ContentAlignment.MiddleLeft), 0, row);
                    bool low = device.Percent.HasValue && device.Percent.Value <= threshold;
                    string percent = device.Percent.HasValue ? text.Format(TextId.Percent, device.Percent.Value) : text[TextId.UnknownCharge];
                    Color color = low ? theme.Low : device.Percent.HasValue ? theme.Ink : theme.Muted;
                    AddControl(MakeLabel(percent, strong, color, ContentAlignment.MiddleRight), 1, row);
                    if (device.Percent.HasValue)
                    {
                        var graph = new BatteryBar(device.Percent.Value, theme, low)
                            { Dock = DockStyle.Fill, Margin = new Padding(0, 0, 0, gap) };
                        AddControl(graph, 0, AddRow(graphHeight));
                        rows.SetColumnSpan(graph, 2);
                    }
                    else
                    {
                        AddRow(gap);
                    }
                }
                if (hidden > 0)
                    AddFullRow(text.Format(isAlert ? TextId.MoreInAlert : TextId.MoreInTray, hidden),
                        normal, theme.Muted, headerHeight);
                rows.ResumeLayout();

                int contentHeight = (int)rows.RowStyles.Cast<RowStyle>().Sum(row => row.Height);
                ClientSize = new Size(width - (int)Math.Round(4 * scale), contentHeight + padding * 2);
                Location = Place(area, iconBounds, Size, gap);
            }
        }

        internal static Point Place(Rectangle workArea, Rectangle icon, Size size, int gap)
        {
            int x = icon.Left + (icon.Width - size.Width) / 2;
            int above = icon.Top - size.Height - gap;
            int y = above >= workArea.Top ? above : icon.Bottom + gap;
            return new Point(Math.Max(workArea.Left, Math.Min(x, workArea.Right - size.Width)),
                Math.Max(workArea.Top, Math.Min(y, workArea.Bottom - size.Height)));
        }

        protected override void OnVisibleChanged(EventArgs args)
        {
            base.OnVisibleChanged(args);
            lifetime.Enabled = Visible;
        }

        private int AddRow(int height)
        {
            int row = rows.RowCount++;
            rows.RowStyles.Add(new RowStyle(SizeType.Absolute, height));
            return row;
        }

        private void AddFullRow(string text, Font font, Color color, int height)
        {
            var label = MakeLabel(text, font, color, ContentAlignment.MiddleLeft);
            AddControl(label, 0, AddRow(height));
            rows.SetColumnSpan(label, 2);
        }

        private void AddControl(Control control, int column, int row)
        {
            if (isAlert)
            {
                control.Cursor = Cursors.Hand;
                control.Click += OnAlertClick;
            }
            rows.Controls.Add(control, column, row);
        }

        private void OnAlertClick(object sender, EventArgs args)
        {
            Hide();
            var activated = AlertActivated;
            if (activated != null)
                activated(this, EventArgs.Empty);
        }

        private static Label MakeLabel(string text, Font font, Color color, ContentAlignment alignment)
        {
            return new Label
            {
                Text = text, Font = font, ForeColor = color, Dock = DockStyle.Fill, Margin = Padding.Empty,
                AutoEllipsis = true, TextAlign = alignment, UseMnemonic = false
            };
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
                lifetime.Stop();
            base.Dispose(disposing);
            if (disposing)
            {
                lifetime.Dispose();
                normal.Dispose();
                strong.Dispose();
            }
        }
    }
}
