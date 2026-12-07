using System;
using System.Drawing;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace BluetoothBattery
{
    internal sealed class BatteryTray : NativeWindow, IDisposable
    {
        private const int CallbackMessage = 0x8001;
        private const uint IconId = 1;
        private const uint AddIcon = 0;
        private const uint ModifyIcon = 1;
        private const uint DeleteIcon = 2;
        private const uint ReturnFocus = 3;
        private const uint SetVersion = 4;
        private const int OpenPreviewEvent = 0x406;
        private const int ClosePreviewEvent = 0x407;
        private const int MouseMoveEvent = 0x0200;
        private const int ContextMenuEvent = 0x007B;
        private const int SelectEvent = 0x400;
        private const int KeySelectEvent = 0x401;
        private const int NotificationClickEvent = 0x405;
        private static readonly int TaskbarCreated = RegisterWindowMessageW("TaskbarCreated");
        private readonly Icon icon;
        private readonly ContextMenuStrip menu;
        private readonly Action openWindow;
        private readonly Action recoverWindow;
        private readonly Action<Point, Rectangle> showPreview;
        private readonly Action hidePreview;
        private UiText text;
        private readonly Timer pendingHover = new Timer { Interval = 350 };
        private Point lastIconPointer;
        private bool registered;

        public BatteryTray(Icon icon, UiText text, Action openWindow, Action openSettings, Action exit, Action recoverWindow,
            Action<Point, Rectangle> showPreview, Action hidePreview)
        {
            this.icon = new Icon(icon, SystemInformation.SmallIconSize);
            this.openWindow = openWindow;
            this.recoverWindow = recoverWindow;
            this.showPreview = showPreview;
            this.hidePreview = hidePreview;
            menu = new ContextMenuStrip();
            menu.Items.Add(text[TextId.OpenApp], null, (sender, args) => openWindow());
            menu.Items.Add(text[TextId.Settings], null, (sender, args) => openSettings());
            menu.Items.Add(text[TextId.Exit], null, (sender, args) => exit());
            this.text = text;
            menu.Closed += (sender, args) =>
            {
                if (registered && args.CloseReason == ToolStripDropDownCloseReason.Keyboard)
                    Send(ReturnFocus, CreateData());
                PostMessageW(Handle, 0, IntPtr.Zero, IntPtr.Zero);
            };
            pendingHover.Tick += (sender, args) =>
            {
                pendingHover.Stop();
                Point pointer = Cursor.Position;
                Rectangle bounds = ResolveHoverBounds(lastIconPointer, GetIconBounds(), SystemInformation.SmallIconSize);
                if (!menu.Visible && bounds.Contains(pointer))
                    showPreview(pointer, bounds);
            };
            CreateHandle(new CreateParams { Caption = "Bluetooth Battery notification area" });
        }

        public bool EnsureRegistered()
        {
            if (registered)
                return true;

            var data = CreateData();
            data.Flags = 0x07; // NIF_MESSAGE | NIF_ICON | NIF_TIP
            data.Callback = CallbackMessage;
            data.Icon = icon.Handle;
            data.Tooltip = text[TextId.App];
            if (!Send(AddIcon, data))
                return false;

            data = CreateData();
            data.Version = 4;
            registered = Send(SetVersion, data);
            if (!registered)
                Send(DeleteIcon, CreateData());
            return registered;
        }

        public void ApplyLanguage(UiText selected)
        {
            text = selected;
            menu.Items[0].Text = text[TextId.OpenApp];
            menu.Items[1].Text = text[TextId.Settings];
            menu.Items[2].Text = text[TextId.Exit];
            if (registered)
            {
                var data = CreateData();
                data.Flags = 0x04; // NIF_TIP
                data.Tooltip = text[TextId.App];
                Send(ModifyIcon, data);
            }
        }

        public bool NotifyLowBattery(DeviceReading[] devices)
        {
            if (devices.Length == 0 || !EnsureRegistered())
                return false;

            var data = CreateData();
            data.Flags = 0x10; // NIF_INFO
            data.InfoFlags = 2 | 0x80; // NIIF_WARNING | NIIF_RESPECT_QUIET_TIME
            data.InfoTitle = text[TextId.LowBattery];
            data.Info = string.Join("\n", devices.Take(3).Select(device =>
                ShortName(text.DeviceName(device)) + "  " + text.Format(TextId.Percent, device.Percent)));
            if (devices.Length > 3)
                data.Info += "\n" + text.Format(TextId.MoreDevices, devices.Length - 3);
            return Send(ModifyIcon, data);
        }

        private static string ShortName(string name)
        {
            string clean = name.Replace('\r', ' ').Replace('\n', ' ');
            if (clean.Length <= 45)
                return clean;
            int end = char.IsHighSurrogate(clean[43]) ? 43 : 44;
            return clean.Substring(0, end) + "…";
        }

        protected override void WndProc(ref Message message)
        {
            if (TaskbarCreated != 0 && message.Msg == TaskbarCreated)
            {
                registered = false;
                DismissPreview();
                if (!EnsureRegistered())
                    recoverWindow();
            }
            else if (message.Msg == CallbackMessage)
            {
                long callback = message.LParam.ToInt64();
                if (((callback >> 16) & 0xFFFF) != IconId)
                    return;

                switch ((int)(callback & 0xFFFF))
                {
                    case MouseMoveEvent:
                        if (!menu.Visible)
                        {
                            lastIconPointer = Cursor.Position;
                            pendingHover.Start();
                        }
                        break;
                    case OpenPreviewEvent:
                        pendingHover.Stop();
                        if (!menu.Visible)
                        {
                            Point cursor = Cursor.Position;
                            showPreview(cursor, ResolveHoverBounds(cursor, GetIconBounds(), SystemInformation.SmallIconSize));
                        }
                        break;
                    case ClosePreviewEvent:
                        // Explorer can send this while the pointer is still over the icon.
                        // The popup follows the actual cursor instead of closing on this message.
                        break;
                    case SelectEvent:
                    case KeySelectEvent:
                    case NotificationClickEvent:
                        DismissPreview();
                        openWindow();
                        break;
                    case ContextMenuEvent:
                        DismissPreview();
                        var iconBounds = GetIconBounds();
                        var pointer = Cursor.Position;
                        // The cursor is usually still over the icon. Keyboard activation can leave it elsewhere.
                        var menuPoint = iconBounds.IsEmpty || iconBounds.Contains(pointer)
                            ? pointer : new Point(iconBounds.Left + iconBounds.Width / 2, iconBounds.Top);
                        SetForegroundWindow(Handle);
                        menu.Show(menuPoint);
                        break;
                }
                return;
            }
            base.WndProc(ref message);
        }

        internal static Rectangle ResolveHoverBounds(Point pointer, Rectangle shellBounds, Size iconSize)
        {
            if (shellBounds.Contains(pointer))
                return shellBounds;

            // Overflow icons can report the chevron's bounds, rather than their visible bounds.
            return new Rectangle(pointer.X - iconSize.Width / 2 - 2, pointer.Y - iconSize.Height / 2 - 2,
                iconSize.Width + 4, iconSize.Height + 4);
        }

        private void DismissPreview()
        {
            pendingHover.Stop();
            hidePreview();
        }

        public Rectangle GetIconBounds()
        {
            var identifier = new IconIdentifier
            {
                Size = (uint)Marshal.SizeOf(typeof(IconIdentifier)), Window = Handle, Id = IconId
            };
            NativeRectangle bounds;
            return Shell_NotifyIconGetRect(ref identifier, out bounds) == 0
                ? Rectangle.FromLTRB(bounds.Left, bounds.Top, bounds.Right, bounds.Bottom) : Rectangle.Empty;
        }

        public bool CanShowGraphicalAlert()
        {
            const int AcceptsNotifications = 5;
            int state;
            return registered && SHQueryUserNotificationState(out state) == 0 && state == AcceptsNotifications;
        }

        private IconData CreateData()
        {
            return new IconData { Size = (uint)Marshal.SizeOf(typeof(IconData)), Window = Handle, Id = IconId };
        }

        private static bool Send(uint command, IconData data)
        {
            return Shell_NotifyIconW(command, ref data);
        }

        public void Dispose()
        {
            pendingHover.Dispose();
            menu.Dispose();
            if (registered)
                Send(DeleteIcon, CreateData());
            registered = false;
            DestroyHandle();
            icon.Dispose();
        }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct IconData
        {
            public uint Size;
            public IntPtr Window;
            public uint Id;
            public uint Flags;
            public uint Callback;
            public IntPtr Icon;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string Tooltip;
            public uint State;
            public uint StateMask;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 256)] public string Info;
            public uint Version;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 64)] public string InfoTitle;
            public uint InfoFlags;
            public Guid Guid;
            public IntPtr BalloonIcon;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct IconIdentifier
        {
            public uint Size;
            public IntPtr Window;
            public uint Id;
            public Guid Guid;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct NativeRectangle
        {
            public int Left;
            public int Top;
            public int Right;
            public int Bottom;
        }

        [DllImport("shell32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
        private static extern bool Shell_NotifyIconW(uint message, ref IconData data);
        [DllImport("shell32.dll", ExactSpelling = true)]
        private static extern int Shell_NotifyIconGetRect(ref IconIdentifier identifier, out NativeRectangle bounds);
        [DllImport("shell32.dll", ExactSpelling = true)]
        private static extern int SHQueryUserNotificationState(out int state);
        [DllImport("user32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
        private static extern int RegisterWindowMessageW(string message);
        [DllImport("user32.dll", ExactSpelling = true)]
        private static extern bool SetForegroundWindow(IntPtr window);
        [DllImport("user32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
        private static extern bool PostMessageW(IntPtr window, uint message, IntPtr wParam, IntPtr lParam);
    }
}
