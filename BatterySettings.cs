using System;
using System.Globalization;
using System.IO;
using System.Security;
using Microsoft.Win32;

namespace BluetoothBattery
{
    internal sealed class BatterySettings
    {
        private const string RegistryPath = @"Software\BluetoothBattery";
        public const int MinimumIntervalSeconds = 5;
        public const int MaximumIntervalSeconds = 3600;
        public const int MinimumThreshold = 1;
        public const int MaximumThreshold = 99;
        public static readonly BatterySettings Defaults = new BatterySettings(ThemeMode.System, 30, 20, true, false, UiText.DefaultLanguage());

        public readonly ThemeMode Theme;
        public readonly int IntervalSeconds;
        public readonly int AlertThreshold;
        public readonly bool MinimizeToTray;
        public readonly bool StartInTray;
        public readonly UiLanguage Language;

        public BatterySettings(ThemeMode theme, int intervalSeconds, int alertThreshold, bool minimizeToTray, bool startInTray, UiLanguage language)
        {
            Theme = theme;
            IntervalSeconds = intervalSeconds;
            AlertThreshold = alertThreshold;
            MinimizeToTray = minimizeToTray;
            StartInTray = startInTray;
            Language = language;
        }

        public static BatterySettings Load()
        {
            try
            {
                using (var key = Registry.CurrentUser.OpenSubKey(RegistryPath))
                {
                    if (key == null)
                        return Defaults;

                    var oldTheme = key.GetValue("Theme") as int?;
                    return Parse(key.GetValue("Settings") as string, oldTheme);
                }
            }
            catch (Exception ex)
            {
                if (!IsRegistryError(ex))
                    throw;
                return Defaults;
            }
        }

        internal static BatterySettings Parse(string serialized, int? legacyTheme)
        {
            var values = (serialized ?? "").Split('|');
            int theme, interval, threshold;
            if ((values.Length == 3 || values.Length == 5 || values.Length == 6) &&
                int.TryParse(values[0], NumberStyles.None, CultureInfo.InvariantCulture, out theme) &&
                Enum.IsDefined(typeof(ThemeMode), theme) &&
                int.TryParse(values[1], NumberStyles.None, CultureInfo.InvariantCulture, out interval) &&
                interval >= MinimumIntervalSeconds && interval <= MaximumIntervalSeconds &&
                int.TryParse(values[2], NumberStyles.None, CultureInfo.InvariantCulture, out threshold) &&
                threshold >= MinimumThreshold && threshold <= MaximumThreshold)
            {
                bool minimize = values.Length < 5 || values[3] != "0";
                bool startInTray = values.Length >= 5 && values[4] == "1";
                int language;
                var selected = values.Length == 6 && int.TryParse(values[5], NumberStyles.None, CultureInfo.InvariantCulture, out language)
                    && Enum.IsDefined(typeof(UiLanguage), language) ? (UiLanguage)language : Defaults.Language;
                return new BatterySettings((ThemeMode)theme, interval, threshold, minimize, startInTray, selected);
            }

            return legacyTheme.HasValue && Enum.IsDefined(typeof(ThemeMode), legacyTheme.Value)
                ? new BatterySettings((ThemeMode)legacyTheme.Value, Defaults.IntervalSeconds, Defaults.AlertThreshold,
                    Defaults.MinimizeToTray, Defaults.StartInTray, Defaults.Language)
                : Defaults;
        }

        public bool Save()
        {
            try
            {
                using (var key = Registry.CurrentUser.CreateSubKey(RegistryPath))
                {
                    if (key == null)
                        return false;

                    key.SetValue("Settings", string.Format(CultureInfo.InvariantCulture, "{0}|{1}|{2}|{3}|{4}|{5}",
                        (int)Theme, IntervalSeconds, AlertThreshold, MinimizeToTray ? 1 : 0, StartInTray ? 1 : 0, (int)Language),
                        RegistryValueKind.String);
                    return true;
                }
            }
            catch (Exception ex)
            {
                if (!IsRegistryError(ex))
                    throw;
                return false;
            }
        }

        private static bool IsRegistryError(Exception ex)
        {
            return ex is SecurityException || ex is UnauthorizedAccessException || ex is IOException;
        }
    }
}
