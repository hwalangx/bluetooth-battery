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
        private readonly Timer hoverTimer = new Timer { Interval = 90 };
        private Point anchor;
        private Rectangle iconBounds;
        private Rectangle hoverArea;
        private int outsideTicks;

        public TrayPreview()
        {
            AutoScaleMode = AutoScaleMode.None;
            FormBorderStyle = FormBorderStyle.FixedSingle;
            ControlBox = false;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.Manual;
            TopMost = true;
            rows = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2 };
            Controls.Add(rows);
            hoverTimer.Tick += (sender, args) =>
            {
                var pointer = Cursor.Position;
                if (hoverArea.Contains(pointer) || Bounds.Contains(pointer))
                    outsideTicks = 0;
                else if (++outsideTicks >= 3)
                    Hide();
            };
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

        public void Open(Point point, Rectangle bounds, BatteryTheme theme, BluetoothSnapshot snapshot, string placeholder, int threshold)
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
            Render(theme, snapshot, placeholder, threshold);
            Show();
        }

        public void Render(BatteryTheme theme, BluetoothSnapshot snapshot, string placeholder, int threshold)
        {
            using (var graphics = CreateGraphics())
            {
                float scale = graphics.DpiX / 96f;
                var area = Screen.FromPoint(anchor).WorkingArea;
                int rowHeight = (int)Math.Round(30 * scale);
                int padding = (int)Math.Round(12 * scale);
                int width = Math.Min(area.Width, (int)Math.Round(350 * scale));
                int gap = (int)Math.Round(5 * scale);
                int margin = (int)Math.Round(6 * scale);
                hoverArea = iconBounds.IsEmpty ? new Rectangle(anchor, Size.Empty) : iconBounds;
                hoverArea.Inflate(margin, margin);
                int maxDevices = Math.Max(1, Math.Min(8, (area.Height - padding * 2) / rowHeight - 2));
                var devices = snapshot == null ? new DeviceReading[0] : snapshot.Devices;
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
                int percentWidth = TextRenderer.MeasureText(graphics, "확인 불가", strong).Width + gap;
                rows.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, Math.Max(percentWidth, (int)Math.Round(72 * scale))));
                AddFullRow("블루투스 배터리", strong, theme.Ink, rowHeight);
                if (devices.Length == 0)
                    AddFullRow(placeholder, normal, theme.Muted, rowHeight);

                foreach (var device in devices.Take(maxDevices))
                {
                    int row = AddRow(rowHeight);
                    string name = device.Name + (device.ConnectionConfirmed ? "" : " · 연결 미확인");
                    rows.Controls.Add(MakeLabel(name, normal, theme.Ink, ContentAlignment.MiddleLeft), 0, row);
                    bool low = device.Percent.HasValue && device.Percent.Value <= threshold;
                    string percent = device.Percent.HasValue ? device.Percent.Value + "%" : "확인 불가";
                    Color color = low ? theme.Low : device.Percent.HasValue ? theme.Ink : theme.Muted;
                    rows.Controls.Add(MakeLabel(percent, strong, color, ContentAlignment.MiddleRight), 1, row);
                }
                if (hidden > 0)
                    AddFullRow("외 " + hidden + "개 · 아이콘을 눌러 전체 보기", normal, theme.Muted, rowHeight);
                rows.ResumeLayout();

                ClientSize = new Size(width - (int)Math.Round(4 * scale), rows.RowCount * rowHeight + padding * 2);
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
            hoverTimer.Enabled = Visible;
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
            rows.Controls.Add(label, 0, AddRow(height));
            rows.SetColumnSpan(label, 2);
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
                hoverTimer.Stop();
            base.Dispose(disposing);
            if (disposing)
            {
                hoverTimer.Dispose();
                normal.Dispose();
                strong.Dispose();
            }
        }
    }
}
