using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Windows.Devices.Bluetooth;
using Windows.Devices.Bluetooth.GenericAttributeProfile;
using Windows.Devices.Enumeration;
using Windows.Foundation;
using Windows.Storage.Streams;

namespace BluetoothBattery
{
    internal sealed class DeviceReading
    {
        public string Key;
        public string Name;
        public int? Percent;
        public bool ConnectionConfirmed;
    }

    internal sealed class BluetoothSnapshot
    {
        public DeviceReading[] Devices;
        public bool ConnectionQueryFailed;
        public bool PropertyQueryFailed;
        public string ConnectionQueryError;
    }

    internal static class BluetoothReader
    {
        private const string ConnectedKey = "System.Devices.Aep.IsConnected";
        private const string ContainerKey = "System.Devices.Aep.ContainerId";
        private const string AddressKey = "System.Devices.Aep.DeviceAddress";
        private static readonly string[] EndpointProperties = { ConnectedKey, ContainerKey, AddressKey };

        private sealed class Endpoint
        {
            public DeviceInformation Device;
            public bool LowEnergy;
            public string Address;
            public Guid Container;
        }

        private sealed class EndpointScan
        {
            public Endpoint[] Devices;
            public string Error;
        }

        public static async Task<BluetoothSnapshot> ReadAsync()
        {
            var snapshot = new BluetoothSnapshot();
            PnpDevice[] properties = new PnpDevice[0];
            try
            {
                properties = PnpDevice.Read().ToArray();
            }
            catch (Win32Exception)
            {
                snapshot.PropertyQueryFailed = true;
            }

            var scans = await Task.WhenAll(FindEndpointsAsync(false), FindEndpointsAsync(true));
            var errors = scans.Where(scan => scan.Error != null).Select(scan => scan.Error).ToArray();
            snapshot.ConnectionQueryFailed = errors.Length > 0;
            snapshot.ConnectionQueryError = string.Join("; ", errors);

            var connected = scans.SelectMany(scan => scan.Devices).ToArray();
            var groups = connected.GroupBy(endpoint => EndpointKey(endpoint, properties), StringComparer.OrdinalIgnoreCase);
            var live = await Task.WhenAll(groups.Select(group => ReadDeviceAsync(group.Key, group.ToArray(), properties)));
            IEnumerable<DeviceReading> readings = live;
            if (snapshot.ConnectionQueryFailed)
            {
                var liveKeys = new HashSet<string>(live.Select(device => device.Key), StringComparer.OrdinalIgnoreCase);
                var fallback = properties.GroupBy(node => DeviceKey(node), StringComparer.OrdinalIgnoreCase)
                    .Where(group => !liveKeys.Contains(group.Key) && !group.Any(node => connected.Any(endpoint => Matches(endpoint, node))))
                    .Select(group => ReadWindowsDevice(group.Key, group.OrderByDescending(node => node.IsDeviceNode).ToArray()))
                    .Where(device => device != null);
                readings = readings.Concat(fallback);
            }
            snapshot.Devices = readings.OrderByDescending(device => device.ConnectionConfirmed)
                .ThenBy(device => !device.Percent.HasValue)
                .ThenBy(device => device.Percent)
                .ThenBy(device => device.Name, StringComparer.CurrentCultureIgnoreCase)
                .ToArray();
            return snapshot;
        }

        private static async Task<EndpointScan> FindEndpointsAsync(bool lowEnergy)
        {
            try
            {
                string selector = lowEnergy
                    ? BluetoothLEDevice.GetDeviceSelectorFromPairingState(true)
                    : BluetoothDevice.GetDeviceSelectorFromPairingState(true);
                using (var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(7)))
                {
                    var devices = await DeviceInformation.FindAllAsync(
                        selector, EndpointProperties, DeviceInformationKind.AssociationEndpoint).CompleteAsync(timeout.Token);
                    return new EndpointScan
                    {
                        Devices = devices.Where(device => Equals(Property(device, ConnectedKey), true))
                            .Select(device => new Endpoint
                            {
                                Device = device,
                                LowEnergy = lowEnergy,
                                Address = NormalizeAddress(Property(device, AddressKey) as string),
                                Container = Property(device, ContainerKey) as Guid? ?? Guid.Empty
                            })
                            .ToArray()
                    };
                }
            }
            catch (Exception ex)
            {
                if (!IsWindowsDeviceError(ex))
                    throw;

                return new EndpointScan
                {
                    Devices = new Endpoint[0],
                    Error = (lowEnergy ? "LE" : "Classic") + " " + ex.GetType().Name + " (0x" + ex.HResult.ToString("X8") + ")"
                };
            }
        }

        private static string DeviceKey(PnpDevice node)
        {
            return node.Container != Guid.Empty ? node.Container.ToString() : node.Address ?? node.InstanceId;
        }

        private static string EndpointKey(Endpoint endpoint, PnpDevice[] properties)
        {
            if (endpoint.Container != Guid.Empty)
                return endpoint.Container.ToString();

            var node = properties.FirstOrDefault(property => property.Container != Guid.Empty && Matches(endpoint, property));
            return node == null ? endpoint.Address ?? endpoint.Device.Id : DeviceKey(node);
        }

        private static bool Matches(Endpoint endpoint, PnpDevice device)
        {
            return (endpoint.Container != Guid.Empty && device.Container == endpoint.Container)
                || (endpoint.Address != null && device.Address == endpoint.Address);
        }

        private static object Property(DeviceInformation device, string key)
        {
            object value;
            return device.Properties.TryGetValue(key, out value) ? value : null;
        }

        internal static string NormalizeAddress(string address)
        {
            if (string.IsNullOrWhiteSpace(address))
                return null;

            string normalized = address.Replace(":", "").Replace("-", "");
            return normalized.Length == 12 && normalized.All(Uri.IsHexDigit)
                ? normalized.ToUpperInvariant()
                : null;
        }

        private static DeviceReading ReadWindowsDevice(string key, PnpDevice[] nodes)
        {
            var device = nodes[0];
            int? percent = nodes.Select(node => node.Percent).FirstOrDefault(value => value.HasValue);
            bool? connected = PnpDevice.ReadConnection(device.Container);
            if (connected == false || (connected == null && !percent.HasValue))
                return null;

            return new DeviceReading { Key = key, Name = device.Name, Percent = percent, ConnectionConfirmed = connected == true };
        }

        private static async Task<DeviceReading> ReadDeviceAsync(string key, Endpoint[] endpoints, PnpDevice[] properties)
        {
            string name = endpoints.Select(endpoint => endpoint.Device.Name)
                .FirstOrDefault(value => !string.IsNullOrWhiteSpace(value)) ?? "이름 없는 기기";
            var property = properties
                .Where(p => p.Percent.HasValue && endpoints.Any(e => Matches(e, p)))
                .OrderByDescending(p => p.IsDeviceNode)
                .FirstOrDefault();
            int? percent = property != null ? property.Percent : await ReadLowEnergyAsync(endpoints);
            return new DeviceReading { Key = key, Name = name, Percent = percent, ConnectionConfirmed = true };
        }

        private static async Task<int?> ReadLowEnergyAsync(Endpoint[] endpoints)
        {
            using (var totalTimeout = new CancellationTokenSource(TimeSpan.FromSeconds(9)))
            {
                foreach (var endpoint in endpoints.Where(item => item.LowEnergy))
                {
                    if (totalTimeout.IsCancellationRequested)
                        break;

                    using (var timeout = CancellationTokenSource.CreateLinkedTokenSource(totalTimeout.Token))
                    {
                        timeout.CancelAfter(TimeSpan.FromSeconds(4));
                        int? percent = await ReadLowEnergyEndpointAsync(endpoint, timeout.Token);
                        if (percent.HasValue)
                            return percent;
                    }
                }
            }
            return null;
        }

        private static async Task<int?> ReadLowEnergyEndpointAsync(Endpoint endpoint, CancellationToken token)
        {
            try
            {
                using (var device = await BluetoothLEDevice.FromIdAsync(endpoint.Device.Id).CompleteAsync(token))
                {
                    if (device == null)
                        return null;

                    var services = await device.GetGattServicesForUuidAsync(GattServiceUuids.Battery, BluetoothCacheMode.Cached)
                        .CompleteAsync(token);
                    try
                    {
                        if (services.Status != GattCommunicationStatus.Success)
                            return null;

                        foreach (var service in services.Services)
                        {
                            var characteristics = await service.GetCharacteristicsForUuidAsync(
                                GattCharacteristicUuids.BatteryLevel, BluetoothCacheMode.Cached).CompleteAsync(token);
                            if (characteristics.Status != GattCommunicationStatus.Success)
                                continue;

                            foreach (var characteristic in characteristics.Characteristics)
                            {
                                if ((characteristic.CharacteristicProperties & GattCharacteristicProperties.Read) == 0)
                                    continue;

                                var value = await characteristic.ReadValueAsync(BluetoothCacheMode.Uncached).CompleteAsync(token);
                                if (value.Status != GattCommunicationStatus.Success || value.Value == null || value.Value.Length != 1)
                                    continue;

                                using (var reader = DataReader.FromBuffer(value.Value))
                                {
                                    int percent = reader.ReadByte();
                                    if (percent <= 100)
                                        return percent;
                                }
                            }
                        }
                    }
                    finally
                    {
                        foreach (var service in services.Services)
                            service.Dispose();
                    }
                }
            }
            catch (Exception ex)
            {
                if (!IsWindowsDeviceError(ex))
                    throw;

                // Access can change while a Bluetooth device goes to sleep or disconnects.
            }
            return null;
        }

        private static bool IsWindowsDeviceError(Exception ex)
        {
            return ex is COMException || ex is UnauthorizedAccessException || ex is OperationCanceledException
                || ex is InvalidOperationException;
        }

        private static async Task<T> CompleteAsync<T>(this IAsyncOperation<T> operation, CancellationToken token)
        {
            var completion = new TaskCompletionSource<T>(TaskCreationOptions.RunContinuationsAsynchronously);
            operation.Completed = (finished, status) =>
            {
                try
                {
                    if (status == AsyncStatus.Completed)
                        completion.TrySetResult(finished.GetResults());
                    else if (status == AsyncStatus.Canceled)
                        completion.TrySetCanceled();
                    else
                        completion.TrySetException(finished.ErrorCode ?? new InvalidOperationException("Windows device query failed."));
                }
                catch (Exception ex)
                {
                    completion.TrySetException(ex);
                }
            };

            using (token.Register(() =>
            {
                if (!completion.TrySetCanceled())
                    return;

                try
                {
                    operation.Cancel();
                }
                catch (Exception ex)
                {
                    if (!IsWindowsDeviceError(ex))
                        throw;
                }
            }))
            {
                return await completion.Task.ConfigureAwait(false);
            }
        }
    }

    internal sealed class PnpDevice
    {
        private const uint PresentDevices = 0x02;
        private const uint AllClasses = 0x04;
        private const uint ByteType = 0x03;
        private const uint GuidType = 0x0D;
        private const uint BooleanType = 0x11;
        private const uint StringType = 0x12;
        private const int DeviceContainerObject = 2;
        private const uint SystemPropertyStore = 0;
        private const int NoMoreItems = 259;
        private static readonly DevicePropertyKey BatteryKey = new DevicePropertyKey("104ea319-6ee2-4701-bd47-8ddbf425bbe5", 2);
        private static readonly DevicePropertyKey ContainerKey = new DevicePropertyKey("8c7ed206-3f8a-4827-b3ab-ae9e1faefc6c", 2);
        private static readonly DevicePropertyKey FriendlyNameKey = new DevicePropertyKey("a45c254e-df1c-4efd-8020-67d146a850e0", 14);
        private static readonly DevicePropertyKey DescriptionKey = new DevicePropertyKey("a45c254e-df1c-4efd-8020-67d146a850e0", 2);
        private static readonly DevicePropertyKey ConnectedKey = new DevicePropertyKey("78c34fc8-104a-4aca-9ea4-524d52996e57", 55);

        public string InstanceId;
        public string Address;
        public Guid Container;
        public string Name;
        public int? Percent;
        public bool IsDeviceNode;

        public static IEnumerable<PnpDevice> Read()
        {
            foreach (string bus in new[] { "BTHENUM", "BTHLE", "BTHLEDEVICE" })
            {
                var set = SetupDiGetClassDevsW(IntPtr.Zero, bus, IntPtr.Zero, PresentDevices | AllClasses);
                if (set == new IntPtr(-1))
                    throw new Win32Exception();

                try
                {
                    byte[] buffer = new byte[1024];
                    for (uint index = 0; ; index++)
                    {
                        var node = new DeviceInfoData { Size = (uint)Marshal.SizeOf(typeof(DeviceInfoData)) };
                        if (!SetupDiEnumDeviceInfo(set, index, ref node))
                        {
                            int error = Marshal.GetLastWin32Error();
                            if (error != NoMoreItems)
                                throw new Win32Exception(error);
                            break;
                        }

                        uint size;
                        int? percent = ReadProperty(set, ref node, BatteryKey, ByteType, buffer, out size)
                            && size == 1 && buffer[0] <= 100 ? (int?)buffer[0] : null;
                        var id = new StringBuilder(256);
                        if (!SetupDiGetDeviceInstanceIdW(set, ref node, id, (uint)id.Capacity, out size))
                            continue;

                        string instanceId = id.ToString();
                        string hardwareId = instanceId.Split('\\').Skip(1).FirstOrDefault() ?? "";
                        string address = hardwareId.StartsWith("DEV_", StringComparison.OrdinalIgnoreCase)
                            ? BluetoothReader.NormalizeAddress(hardwareId.Substring(4))
                            : null;
                        if (address == null && !percent.HasValue)
                            continue;

                        Guid container = ReadProperty(set, ref node, ContainerKey, GuidType, buffer, out size) && size == 16
                            ? new Guid(buffer.Take(16).ToArray()) : Guid.Empty;

                        yield return new PnpDevice
                        {
                            InstanceId = instanceId,
                            Container = container,
                            Address = address,
                            IsDeviceNode = address != null,
                            Percent = percent,
                            Name = ReadString(set, ref node, FriendlyNameKey, buffer)
                                ?? ReadString(set, ref node, DescriptionKey, buffer)
                                ?? "이름 없는 기기"
                        };
                    }
                }
                finally
                {
                    SetupDiDestroyDeviceInfoList(set);
                }
            }
        }

        public static bool? ReadConnection(Guid container)
        {
            if (container == Guid.Empty)
                return null;

            var key = new CompoundKey { Key = ConnectedKey, Store = SystemPropertyStore };
            IntPtr result;
            uint count;
            int status;
            try
            {
                status = DevGetObjectProperties(DeviceContainerObject, container.ToString("B"), 0, 1, ref key, out count, out result);
            }
            catch (EntryPointNotFoundException)
            {
                return null;
            }

            if (status < 0 || result == IntPtr.Zero)
                return null;

            try
            {
                if (count != 1)
                    return null;

                var property = (DeviceProperty)Marshal.PtrToStructure(result, typeof(DeviceProperty));
                if (property.Type != BooleanType || property.Size != 1 || property.Buffer == IntPtr.Zero)
                    return null;
                return Marshal.ReadByte(property.Buffer) != 0;
            }
            finally
            {
                DevFreeObjectProperties(count, result);
            }
        }

        private static string ReadString(IntPtr set, ref DeviceInfoData node, DevicePropertyKey key, byte[] buffer)
        {
            uint size;
            if (!ReadProperty(set, ref node, key, StringType, buffer, out size) || size <= 2)
                return null;
            return Encoding.Unicode.GetString(buffer, 0, (int)size - 2);
        }

        private static bool ReadProperty(IntPtr set, ref DeviceInfoData node, DevicePropertyKey key, uint expectedType,
            byte[] buffer, out uint size)
        {
            uint actualType;
            return SetupDiGetDevicePropertyW(set, ref node, ref key, out actualType, buffer, (uint)buffer.Length, out size, 0)
                && actualType == expectedType && size <= buffer.Length;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct DeviceInfoData
        {
            public uint Size;
            public Guid ClassGuid;
            public uint DevInst;
            public IntPtr Reserved;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct DevicePropertyKey
        {
            public Guid Format;
            public uint Id;

            public DevicePropertyKey(string format, uint id)
            {
                Format = new Guid(format);
                Id = id;
            }
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct CompoundKey
        {
            public DevicePropertyKey Key;
            public uint Store;
            public IntPtr Locale;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct DeviceProperty
        {
            public CompoundKey Key;
            public uint Type;
            public uint Size;
            public IntPtr Buffer;
        }

        [DllImport("cfgmgr32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
        private static extern int DevGetObjectProperties(int objectType, string id, uint flags, uint keyCount,
            ref CompoundKey key, out uint propertyCount, out IntPtr properties);

        [DllImport("cfgmgr32.dll", ExactSpelling = true)]
        private static extern void DevFreeObjectProperties(uint propertyCount, IntPtr properties);

        [DllImport("setupapi.dll", CharSet = CharSet.Unicode, ExactSpelling = true, SetLastError = true)]
        private static extern IntPtr SetupDiGetClassDevsW(IntPtr classGuid, string enumerator, IntPtr parent, uint flags);

        [DllImport("setupapi.dll", SetLastError = true)]
        private static extern bool SetupDiEnumDeviceInfo(IntPtr set, uint index, ref DeviceInfoData node);

        [DllImport("setupapi.dll", CharSet = CharSet.Unicode, ExactSpelling = true, SetLastError = true)]
        private static extern bool SetupDiGetDeviceInstanceIdW(IntPtr set, ref DeviceInfoData node,
            StringBuilder instanceId, uint capacity, out uint required);

        [DllImport("setupapi.dll", ExactSpelling = true, SetLastError = true)]
        private static extern bool SetupDiGetDevicePropertyW(IntPtr set, ref DeviceInfoData node, ref DevicePropertyKey key,
            out uint type, [Out] byte[] buffer, uint capacity, out uint required, uint flags);

        [DllImport("setupapi.dll", SetLastError = true)]
        private static extern bool SetupDiDestroyDeviceInfoList(IntPtr set);
    }
}
