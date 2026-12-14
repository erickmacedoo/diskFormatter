using System.Collections.Generic;
using DiskFormatter.Core.Entities;
using DiskFormatter.Core.Enums;
using DiskFormatter.Infrastructure.Storage;
using Xunit;

namespace DiskFormatter.Tests.Storage
{
    public sealed class WmiDiskMapperTests
    {
        [Fact]
        public void Map_GptOperatingSystemDisk_ComputesSystemReservedDetectsOsAndMasksSerial()
        {
            var drives = new[]
            {
                new WmiDiskDriveRecord(
                    @"\\.\PHYSICALDRIVE0",
                    0,
                    "Samsung SSD 980 250GB",
                    "(Unidades de disco padrão)",
                    "NVMe",
                    256_052_966_400,
                    "RAW_SECRET_SERIAL_999")
            };

            var partitions = new[]
            {
                new WmiPartitionRecord("Disk #0, Partition #0", 0, "GPT: System", 104_857_600, true, true),
                new WmiPartitionRecord("Disk #0, Partition #1", 0, "GPT: Basic Data", 255_378_175_488, false, true),
                new WmiPartitionRecord("Disk #0, Partition #2", 0, "GPT: Unknown", 557_842_432, false, false)
            };

            var logicalDisks = new[]
            {
                new WmiLogicalDiskRecord("C:", "WindowsSO", "NTFS", 255_378_173_952, 190_000_000_000, 3)
            };

            var diskToPart = new[]
            {
                new WmiAssociationRecord(@"\\.\PHYSICALDRIVE0", "Disk #0, Partition #0"),
                new WmiAssociationRecord(@"\\.\PHYSICALDRIVE0", "Disk #0, Partition #1"),
                new WmiAssociationRecord(@"\\.\PHYSICALDRIVE0", "Disk #0, Partition #2")
            };

            var partToLogical = new[]
            {
                new WmiAssociationRecord("Disk #0, Partition #1", "C:")
            };

            IReadOnlyList<StorageDevice> result = WmiDiskMapper.Map(
                drives,
                partitions,
                logicalDisks,
                diskToPart,
                partToLogical,
                systemDriveRoot: @"C:\");

            StorageDevice osDisk = Assert.Single(result);
            Assert.Equal("Samsung SSD 980 250GB", osDisk.ManufacturerModel);
            Assert.Equal(104_857_600 + 557_842_432, osDisk.SystemReservedBytes);
            Assert.Equal(FileSystemType.Ntfs, osDisk.PrimaryFileSystem);
            Assert.Equal("WindowsSO", osDisk.CurrentLabel);
            Assert.True(osDisk.ContainsOperatingSystem);
            Assert.True(osDisk.IsProtected);
            Assert.DoesNotContain("RAW_SECRET_SERIAL_999", osDisk.MaskedSerial);
            Assert.StartsWith("ID-", osDisk.MaskedSerial);
        }

        [Fact]
        public void Map_UsbDriveWithMultipleDataPartitions_PreservesAllDataPartitions()
        {
            var drives = new[]
            {
                new WmiDiskDriveRecord(
                    @"\\.\PHYSICALDRIVE1",
                    1,
                    "DataTraveler 3.0",
                    "Kingston",
                    "USB",
                    64_000_000_000,
                    "USB123")
            };

            var partitions = new[]
            {
                new WmiPartitionRecord("Disk #1, Partition #0", 1, "Installable File System", 32_000_000_000, false, true),
                new WmiPartitionRecord("Disk #1, Partition #1", 1, "Installable File System", 32_000_000_000, false, true)
            };

            var logicalDisks = new[]
            {
                new WmiLogicalDiskRecord("D:", "DADOS_A", "exFAT", 32_000_000_000, 10_000_000_000, 2),
                new WmiLogicalDiskRecord("E:", "DADOS_B", "FAT32", 32_000_000_000, 20_000_000_000, 2)
            };

            var diskToPart = new[]
            {
                new WmiAssociationRecord(@"\\.\PHYSICALDRIVE1", "Disk #1, Partition #0"),
                new WmiAssociationRecord(@"\\.\PHYSICALDRIVE1", "Disk #1, Partition #1")
            };

            var partToLogical = new[]
            {
                new WmiAssociationRecord("Disk #1, Partition #0", "D:"),
                new WmiAssociationRecord("Disk #1, Partition #1", "E:")
            };

            IReadOnlyList<StorageDevice> result = WmiDiskMapper.Map(
                drives,
                partitions,
                logicalDisks,
                diskToPart,
                partToLogical,
                systemDriveRoot: @"C:\");

            StorageDevice usb = Assert.Single(result);
            Assert.Equal("Kingston DataTraveler 3.0", usb.ManufacturerModel);
            Assert.False(usb.ContainsOperatingSystem);
            Assert.Equal(0, usb.SystemReservedBytes);
            Assert.Equal(2, usb.Partitions.Count);
            Assert.Equal(FileSystemType.ExFat, usb.PrimaryFileSystem);
            Assert.Equal("DADOS_A", usb.CurrentLabel);
        }

        [Fact]
        public void ExtractWmiDeviceId_UnescapesBackslashesCorrectly()
        {
            const string rawRef = @"\\MYPC\root\cimv2:Win32_DiskDrive.DeviceID=""\\\\.\\PHYSICALDRIVE0""";
            string extracted = WmiDiskMapper.ExtractWmiDeviceId(rawRef);
            Assert.Equal(@"\\.\PHYSICALDRIVE0", extracted);
        }

        [Fact]
        public void Map_AlwaysPlacesOperatingSystemDiskFirst_ThenOrdersByWindowsDiskIndex()
        {
            var drives = new[]
            {
                new WmiDiskDriveRecord(@"\\.\PHYSICALDRIVE3", 3, "Rack Bay 3", "Seagate", "USB", 1_000_000_000_000, "S3"),
                new WmiDiskDriveRecord(@"\\.\PHYSICALDRIVE1", 1, "Rack Bay 1", "Seagate", "USB", 1_000_000_000_000, "S1"),
                new WmiDiskDriveRecord(@"\\.\PHYSICALDRIVE2", 2, "OS NVMe", "Samsung", "NVMe", 500_000_000_000, "S2"),
                new WmiDiskDriveRecord(@"\\.\PHYSICALDRIVE0", 0, "Rack Bay 0", "WD", "SATA", 2_000_000_000_000, "S0")
            };

            var partitions = new[]
            {
                new WmiPartitionRecord("Disk #2, Partition #0", 2, "GPT: Basic Data", 500_000_000_000, true, true)
            };

            var logicalDisks = new[]
            {
                new WmiLogicalDiskRecord("C:", "Windows", "NTFS", 500_000_000_000, 200_000_000_000, 3)
            };

            var diskToPart = new[]
            {
                new WmiAssociationRecord(@"\\.\PHYSICALDRIVE2", "Disk #2, Partition #0")
            };

            var partToLogical = new[]
            {
                new WmiAssociationRecord("Disk #2, Partition #0", "C:")
            };

            IReadOnlyList<StorageDevice> result = WmiDiskMapper.Map(
                drives,
                partitions,
                logicalDisks,
                diskToPart,
                partToLogical,
                systemDriveRoot: @"C:\");

            Assert.Equal(4, result.Count);
            Assert.True(result[0].ContainsOperatingSystem);
            Assert.Equal(2, result[0].DiskIndex);
            Assert.Equal(0, result[1].DiskIndex);
            Assert.Equal(1, result[2].DiskIndex);
            Assert.Equal(3, result[3].DiskIndex);
        }
    }
}
