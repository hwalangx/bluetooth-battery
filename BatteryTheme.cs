using System;
using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
using System.Security;
using System.Windows.Forms;
using Microsoft.Win32;

namespace BluetoothBattery
{
    internal enum ThemeMode { System, Light, Dark }

    internal sealed class BatteryTheme
    {
        private const string WindowsThemeKey = @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize";
        private static readonly BatteryTheme Light = new BatteryTheme
        {
            Background = Color.FromArgb(242, 246, 250), Surface = Color.White, Ink = Color.FromArgb(25, 42, 60),
            Muted = Color.FromArgb(77, 97, 119), Accent = Color.FromArgb(14, 108, 139), Line = Color.FromArgb(221, 231, 242),
            Low = Color.FromArgb(171, 32, 40), LowTrack = Color.FromArgb(246, 219, 222),
            Action = Color.FromArgb(14, 108, 139), ActionText = Color.White,
            Header = Color.FromArgb(17, 40, 62), HeaderMuted = Color.FromArgb(179, 209, 226),
            HeaderOutline = Color.FromArgb(92, 128, 155)
        };

        private static readonly BatteryTheme Dark = new BatteryTheme
        {
            IsDark = true,
            Background = Color.FromArgb(9, 9, 9), Surface = Color.FromArgb(23, 23, 23), Ink = Color.FromArgb(245, 245, 245),
            Muted = Color.FromArgb(175, 175, 175), Accent = Color.FromArgb(183, 183, 183), Line = Color.FromArgb(53, 53, 53),
            Low = Color.FromArgb(255, 89, 98), LowTrack = Color.FromArgb(72, 29, 33),
            Action = Color.FromArgb(230, 230, 230), ActionText = Color.FromArgb(17, 17, 17),
            Header = Color.FromArgb(5, 5, 5), HeaderMuted = Color.FromArgb(175, 175, 175),
            HeaderOutline = Color.FromArgb(84, 84, 84)
        };

        public bool IsDark;
        public Color Background;
        public Color Surface;
        public Color Ink;
        public Color Muted;
        public Color Accent;
        public Color Line;
        public Color Low;
        public Color LowTrack;
        public Color Action;
        public Color ActionText;
        public Color Header;
        public Color HeaderMuted;
        public Color HeaderOutline;

        public static BatteryTheme Resolve(ThemeMode mode)
        {
            if (mode == ThemeMode.System)
            {
                try
                {
                    using (var key = Registry.CurrentUser.OpenSubKey(WindowsThemeKey))
                        return key != null && Equals(key.GetValue("AppsUseLightTheme"), 0) ? Dark : Light;
                }
                catch (SecurityException) { }
                catch (UnauthorizedAccessException) { }
                catch (IOException) { }
            }
            return mode == ThemeMode.Dark ? Dark : Light;
        }

        public void ApplyWindowFrame(Form form)
        {
            if (!form.IsHandleCreated)
                return;

            const int UseImmersiveDarkMode = 20;
            const int CaptionColor = 35;
            const int TextColor = 36;
            int dark = IsDark ? 1 : 0;
            int caption = IsDark ? ColorTranslator.ToWin32(Header) : -1;
            int text = IsDark ? ColorTranslator.ToWin32(Ink) : -1;
            DwmSetWindowAttribute(form.Handle, UseImmersiveDarkMode, ref dark, sizeof(int));
            DwmSetWindowAttribute(form.Handle, CaptionColor, ref caption, sizeof(int));
            DwmSetWindowAttribute(form.Handle, TextColor, ref text, sizeof(int));
        }

        [DllImport("dwmapi.dll", ExactSpelling = true)]
        private static extern int DwmSetWindowAttribute(IntPtr window, int attribute, ref int value, int size);
    }
}
