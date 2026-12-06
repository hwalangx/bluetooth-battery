using System;
using System.Collections.Generic;
using System.Linq;

namespace BluetoothBattery
{
    internal sealed class LowBatteryAlert
    {
        public const int Threshold = 20;
        private const int ResetThreshold = 25;
        private readonly HashSet<string> notified = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        public DeviceReading[] FindDue(IEnumerable<DeviceReading> devices)
        {
            var due = new List<DeviceReading>();
            foreach (var device in devices.Where(device => device.ConnectionConfirmed && device.Percent.HasValue))
            {
                if (device.Percent >= ResetThreshold)
                    notified.Remove(device.Key);
                else if (device.Percent <= Threshold && !notified.Contains(device.Key))
                    due.Add(device);
            }
            return due.ToArray();
        }

        public void MarkNotified(IEnumerable<DeviceReading> devices)
        {
            foreach (var device in devices)
                notified.Add(device.Key);
        }
    }
}
