using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace BluetoothBattery
{
    internal sealed class BatteryBar : Control
    {
        private readonly int percent;
        private readonly Color fillColor;
        private readonly Color trackColor;

        public BatteryBar(int percent, BatteryTheme theme, bool low)
        {
            this.percent = Math.Max(0, Math.Min(100, percent));
            fillColor = low ? theme.Low : theme.Accent;
            trackColor = low ? theme.LowTrack : theme.Line;
            SetStyle(ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            TabStop = false;
        }

        protected override void OnPaint(PaintEventArgs args)
        {
            base.OnPaint(args);
            int height = Math.Min(Height, Math.Max(4, (int)Math.Round(args.Graphics.DpiY * 6 / 96)));
            if (Width < 1 || height < 1)
                return;

            int top = (Height - height) / 2;
            args.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            using (var track = new SolidBrush(trackColor))
            using (var fill = new SolidBrush(fillColor))
            {
                DrawBar(args.Graphics, track, new Rectangle(0, top, Width, height));
                int filled = percent == 0 ? 0 : Math.Max(1, (int)Math.Round(Width * percent / 100.0));
                if (filled > 0)
                    DrawBar(args.Graphics, fill, new Rectangle(0, top, filled, height));
            }
        }

        private static void DrawBar(Graphics graphics, Brush brush, Rectangle bounds)
        {
            int round = Math.Min(bounds.Width, bounds.Height);
            using (var path = new GraphicsPath())
            {
                path.AddArc(bounds.Left, bounds.Top, round, bounds.Height, 90, 180);
                path.AddArc(bounds.Right - round, bounds.Top, round, bounds.Height, 270, 180);
                path.CloseFigure();
                graphics.FillPath(brush, path);
            }
        }
    }
}
