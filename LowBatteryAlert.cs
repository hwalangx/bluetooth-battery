using System;
using System.Collections.Generic;
using System.Linq;

namespace BluetoothBattery
{
    internal sealed class LowBatteryAlert
    {
        private readonly HashSet<string> notified = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        public DeviceReading[] FindDue(IEnumerable<DeviceReading> devices, int threshold)
        {
            int resetThreshold = Math.Min(100, threshold + 5);
            var due = new List<DeviceReading>();
            foreach (var device in devices.Where(device => device.ConnectionConfirmed && device.Percent.HasValue))
            {
                if (device.Percent >= resetThreshold)
                    notified.Remove(device.Key);
                else if (device.Percent <= threshold && !notified.Contains(device.Key))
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
