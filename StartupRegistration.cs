using System;
using System.IO;
using System.Security;
using Microsoft.Win32;

namespace BluetoothBattery
{
    internal static class StartupRegistration
    {
        private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
        private const string ValueName = "BluetoothBattery";
        private const int MaximumCommandLength = 260;

        public static bool? ReadEnabled()
        {
            try
            {
                using (var key = Registry.CurrentUser.OpenSubKey(RunKey))
                    return key != null && key.GetValue(ValueName) is string;
            }
            catch (Exception ex)
            {
                if (!IsRegistryError(ex))
                    throw;
                return null;
            }
        }

        public static bool SetEnabled(bool enabled, string executable)
        {
            string command = "\"" + executable + "\"";
            if (enabled && command.Length > MaximumCommandLength)
                return false;

            try
            {
                using (var key = enabled ? Registry.CurrentUser.CreateSubKey(RunKey) : Registry.CurrentUser.OpenSubKey(RunKey, true))
                {
                    if (key == null)
                        return !enabled;

                    UpdateEntry(key, enabled ? command : null);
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

        internal static void UpdateEntry(RegistryKey key, string command)
        {
            var current = key.GetValue(ValueName);
            if (command == null)
            {
                if (current != null)
                    key.DeleteValue(ValueName, false);
            }
            else if (!string.Equals(current as string, command, StringComparison.OrdinalIgnoreCase))
            {
                key.SetValue(ValueName, command, RegistryValueKind.String);
            }
        }

        public static bool RemoveForExecutable(string executable)
        {
            try
            {
                using (var key = Registry.CurrentUser.OpenSubKey(RunKey, true))
                {
                    if (key != null && string.Equals(key.GetValue(ValueName) as string, "\"" + executable + "\"",
                        StringComparison.OrdinalIgnoreCase))
                        key.DeleteValue(ValueName, false);
                }
                return true;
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
