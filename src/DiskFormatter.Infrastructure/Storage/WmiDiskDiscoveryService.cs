using System;
using System.Collections.Generic;
using System.Globalization;
using System.Management;
using System.Threading;
using System.Threading.Tasks;
using DiskFormatter.Core.Entities;
using DiskFormatter.Core.Interfaces;

namespace DiskFormatter.Infrastructure.Storage
{
    /// <summary>
    /// Adaptador de descoberta de discos via WMI (Win32_DiskDrive, Win32_DiskPartition e Win32_LogicalDisk),
    /// compatível com Windows 7 SP1, Windows 10 e Windows 11 sem exigir privilégios administrativos.
    /// </summary>
    public sealed class WmiDiskDiscoveryService : IDiskDiscoveryService
    {
        public Task<IReadOnlyList<StorageDevice>> GetConnectedDevicesAsync(CancellationToken cancellationToken = default)
        {
            return Task.Run(() => QueryDevices(cancellationToken), cancellationToken);
        }

        private static IReadOnlyList<StorageDevice> QueryDevices(CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();

            var drives = QueryDiskDrives(cancellationToken);
            var partitions = QueryPartitions(cancellationToken);
            var logicalDisks = QueryLogicalDisks(cancellationToken);
            var diskToPartitions = QueryAssociations("SELECT Antecedent, Dependent FROM Win32_DiskDriveToDiskPartition", cancellationToken);
            var logicalToPartitions = QueryAssociations("SELECT Antecedent, Dependent FROM Win32_LogicalDiskToPartition", cancellationToken);

            return WmiDiskMapper.Map(
                drives,
                partitions,
                logicalDisks,
                diskToPartitions,
                logicalToPartitions);
        }

        private static List<WmiDiskDriveRecord> QueryDiskDrives(CancellationToken cancellationToken)
        {
            var results = new List<WmiDiskDriveRecord>();
            using (var searcher = new ManagementObjectSearcher(
                "SELECT DeviceID, Index, Model, Manufacturer, InterfaceType, Size, SerialNumber FROM Win32_DiskDrive"))
            using (ManagementObjectCollection objects = searcher.Get())
            {
                foreach (ManagementBaseObject obj in objects)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    string deviceId = Convert.ToString(obj["DeviceID"], CultureInfo.InvariantCulture) ?? string.Empty;
                    if (string.IsNullOrWhiteSpace(deviceId))
                    {
                        continue;
                    }

                    results.Add(new WmiDiskDriveRecord(
                        deviceId,
                        SafeToInt32(obj["Index"]),
                        Convert.ToString(obj["Model"], CultureInfo.InvariantCulture),
                        Convert.ToString(obj["Manufacturer"], CultureInfo.InvariantCulture),
                        Convert.ToString(obj["InterfaceType"], CultureInfo.InvariantCulture),
                        SafeToInt64(obj["Size"]),
                        Convert.ToString(obj["SerialNumber"], CultureInfo.InvariantCulture)));
                }
            }

            return results;
        }

        private static List<WmiPartitionRecord> QueryPartitions(CancellationToken cancellationToken)
        {
            var results = new List<WmiPartitionRecord>();
            using (var searcher = new ManagementObjectSearcher(
                "SELECT DeviceID, DiskIndex, Type, Size, BootPartition, PrimaryPartition FROM Win32_DiskPartition"))
            using (ManagementObjectCollection objects = searcher.Get())
            {
                foreach (ManagementBaseObject obj in objects)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    string deviceId = Convert.ToString(obj["DeviceID"], CultureInfo.InvariantCulture) ?? string.Empty;
                    if (string.IsNullOrWhiteSpace(deviceId))
                    {
                        continue;
                    }

                    results.Add(new WmiPartitionRecord(
                        deviceId,
                        SafeToInt32(obj["DiskIndex"]),
                        Convert.ToString(obj["Type"], CultureInfo.InvariantCulture),
                        SafeToInt64(obj["Size"]),
                        SafeToBool(obj["BootPartition"]),
                        SafeToBool(obj["PrimaryPartition"])));
                }
            }

            return results;
        }

        private static List<WmiLogicalDiskRecord> QueryLogicalDisks(CancellationToken cancellationToken)
        {
            var results = new List<WmiLogicalDiskRecord>();
            using (var searcher = new ManagementObjectSearcher(
                "SELECT DeviceID, VolumeName, FileSystem, Size, FreeSpace, DriveType FROM Win32_LogicalDisk"))
            using (ManagementObjectCollection objects = searcher.Get())
            {
                foreach (ManagementBaseObject obj in objects)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    string deviceId = Convert.ToString(obj["DeviceID"], CultureInfo.InvariantCulture) ?? string.Empty;
                    if (string.IsNullOrWhiteSpace(deviceId))
                    {
                        continue;
                    }

                    results.Add(new WmiLogicalDiskRecord(
                        deviceId,
                        Convert.ToString(obj["VolumeName"], CultureInfo.InvariantCulture),
                        Convert.ToString(obj["FileSystem"], CultureInfo.InvariantCulture),
                        SafeToInt64(obj["Size"]),
                        SafeToInt64(obj["FreeSpace"]),
                        SafeToInt32(obj["DriveType"])));
                }
            }

            return results;
        }

        private static List<WmiAssociationRecord> QueryAssociations(string query, CancellationToken cancellationToken)
        {
            var results = new List<WmiAssociationRecord>();
            using (var searcher = new ManagementObjectSearcher(query))
            using (ManagementObjectCollection objects = searcher.Get())
            {
                foreach (ManagementBaseObject obj in objects)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    string antecedent = WmiDiskMapper.ExtractWmiDeviceId(Convert.ToString(obj["Antecedent"], CultureInfo.InvariantCulture));
                    string dependent = WmiDiskMapper.ExtractWmiDeviceId(Convert.ToString(obj["Dependent"], CultureInfo.InvariantCulture));

                    if (!string.IsNullOrWhiteSpace(antecedent) && !string.IsNullOrWhiteSpace(dependent))
                    {
                        results.Add(new WmiAssociationRecord(antecedent, dependent));
                    }
                }
            }

            return results;
        }

        private static int SafeToInt32(object? value)
        {
            if (value == null || value is DBNull)
            {
                return 0;
            }

            string text = Convert.ToString(value, CultureInfo.InvariantCulture) ?? string.Empty;
            return int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out int parsed) ? parsed : 0;
        }

        private static long SafeToInt64(object? value)
        {
            if (value == null || value is DBNull)
            {
                return 0;
            }

            string text = Convert.ToString(value, CultureInfo.InvariantCulture) ?? string.Empty;
            return long.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out long parsed) ? parsed : 0;
        }

        private static bool SafeToBool(object? value)
        {
            if (value == null || value is DBNull)
            {
                return false;
            }

            string text = Convert.ToString(value, CultureInfo.InvariantCulture) ?? string.Empty;
            return bool.TryParse(text, out bool parsed) && parsed;
        }
    }
}
