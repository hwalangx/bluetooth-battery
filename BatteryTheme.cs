using System;
using System.Drawing;
using System.IO;
using System.Security;
using Microsoft.Win32;

namespace BluetoothBattery
{
    internal enum ThemeMode { System, Light, Dark }

    internal sealed class BatteryTheme
    {
        private const string AppKey = @"Software\BluetoothBattery";
        private const string WindowsThemeKey = @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize";
        internal static readonly Color Header = Color.FromArgb(17, 40, 62);
        internal static readonly Color HeaderMuted = Color.FromArgb(179, 209, 226);

        private static readonly BatteryTheme Light = new BatteryTheme
        {
            Background = Color.FromArgb(242, 246, 250), Surface = Color.White, Ink = Color.FromArgb(25, 42, 60),
            Muted = Color.FromArgb(77, 97, 119), Accent = Color.FromArgb(14, 108, 139), Line = Color.FromArgb(221, 231, 242),
            Low = Color.FromArgb(171, 55, 50), Action = Color.FromArgb(14, 108, 139), ActionText = Color.White
        };

        private static readonly BatteryTheme Dark = new BatteryTheme
        {
            Background = Color.FromArgb(12, 24, 38), Surface = Color.FromArgb(22, 38, 57), Ink = Color.FromArgb(236, 245, 253),
            Muted = Color.FromArgb(173, 195, 214), Accent = Color.FromArgb(110, 212, 232), Line = Color.FromArgb(48, 68, 88),
            Low = Color.FromArgb(255, 150, 142), Action = Color.FromArgb(105, 207, 226), ActionText = Color.FromArgb(14, 37, 52)
        };

        public Color Background;
        public Color Surface;
        public Color Ink;
        public Color Muted;
        public Color Accent;
        public Color Line;
        public Color Low;
        public Color Action;
        public Color ActionText;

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

        public static ThemeMode Load()
        {
            try
            {
                using (var key = Registry.CurrentUser.OpenSubKey(AppKey))
                {
                    int? value = key == null ? null : key.GetValue("Theme") as int?;
                    if (value >= (int)ThemeMode.System && value <= (int)ThemeMode.Dark)
                        return (ThemeMode)value.Value;
                }
            }
            catch (SecurityException) { }
            catch (UnauthorizedAccessException) { }
            catch (IOException) { }
            return ThemeMode.System;
        }

        public static void Save(ThemeMode mode)
        {
            try
            {
                using (var key = Registry.CurrentUser.CreateSubKey(AppKey))
                    if (key != null)
                        key.SetValue("Theme", (int)mode, RegistryValueKind.DWord);
            }
            catch (SecurityException) { }
            catch (UnauthorizedAccessException) { }
            catch (IOException) { }
        }
    }
}
