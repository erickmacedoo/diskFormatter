using System;
using DiskFormatter.Core.Entities;
using DiskFormatter.Core.Enums;
using DiskFormatter.Core.Models;
using DiskFormatter.Core.Validators;
using Xunit;

namespace DiskFormatter.Tests.Validators
{
    public sealed class DiskSafetyGuardTests
    {
        [Fact]
        public void ValidateDeviceMutable_OperatingSystemDisk_IsBlocked()
        {
            var osDevice = new StorageDevice(
                @"\\.\PHYSICALDRIVE0",
                0,
                "Samsung SSD 980 1TB",
                "NVMe",
                1_000_000_000_000,
                616_000_000,
                FileSystemType.Ntfs,
                "Windows",
                containsOperatingSystem: true,
                maskedSerial: "ID-12345678",
                partitions: new[]
                {
                    new PartitionInfo("Disk0_P1", "C:", "Windows", FileSystemType.Ntfs, 999_000_000_000, 500_000_000_000, false, true)
                });

            ValidationResult result = DiskSafetyGuard.ValidateDeviceMutable(osDevice, "C:");

            Assert.False(result.IsValid);
            Assert.Contains("Sistema Operacional", result.ErrorMessage);
        }

        [Fact]
        public void ValidateLabelMutable_OperatingSystemDrive_ReturnsSuccess()
        {
            var osDevice = new StorageDevice(
                @"\\.\PHYSICALDRIVE0",
                0,
                "Samsung SSD 980 1TB",
                "NVMe",
                1_000_000_000_000,
                616_000_000,
                FileSystemType.Ntfs,
                "Windows",
                containsOperatingSystem: true,
                maskedSerial: "ID-12345678",
                partitions: new[]
                {
                    new PartitionInfo("Disk0_P1", "C:", "Windows", FileSystemType.Ntfs, 999_000_000_000, 500_000_000_000, false, true)
                });

            ValidationResult result = DiskSafetyGuard.ValidateLabelMutable(osDevice, "C:");

            Assert.True(result.IsValid);
        }

        [Fact]
        public void ValidateLabelMutable_SystemReservedOrUnmountedTarget_IsBlocked()
        {
            var device = new StorageDevice(
                @"\\.\PHYSICALDRIVE0",
                0,
                "Samsung SSD 980 1TB",
                "NVMe",
                1_000_000_000_000,
                616_000_000,
                FileSystemType.Ntfs,
                "Windows",
                containsOperatingSystem: true,
                maskedSerial: "ID-12345678",
                partitions: new[]
                {
                    new PartitionInfo("Disk0_P0", "Z:", "EFI", FileSystemType.Fat32, 100_000_000, 50_000_000, isSystemReserved: true, isBootOrOsVolume: false)
                });

            ValidationResult reservedResult = DiskSafetyGuard.ValidateLabelMutable(device, "Z:");
            ValidationResult rawResult = DiskSafetyGuard.ValidateLabelMutable(device, "DISCO 0");

            Assert.False(reservedResult.IsValid);
            Assert.False(rawResult.IsValid);
        }

        [Fact]
        public void ValidateFormatRequest_RemovableDiskWithoutDoubleConfirmation_IsBlocked()
        {
            StorageDevice usbDisk = CreateRemovableDisk();
            var request = new FormatRequest(
                1,
                "E:",
                FileSystemType.ExFat,
                "MeuUSB",
                FormatMode.Quick,
                confirmationText: "TEXTO_ERRADO");

            ValidationResult result = DiskSafetyGuard.ValidateFormatRequest(usbDisk, request);

            Assert.False(result.IsValid);
            Assert.Contains("Confirmação dupla", result.ErrorMessage);
        }

        [Fact]
        public void ValidateFormatRequest_RemovableDiskWithValidConfirmation_ReturnsSuccess()
        {
            StorageDevice usbDisk = CreateRemovableDisk();
            var request = new FormatRequest(
                1,
                "E:",
                FileSystemType.ExFat,
                "NovoUSB",
                FormatMode.Full,
                confirmationText: "USB_ANTIGO");

            ValidationResult result = DiskSafetyGuard.ValidateFormatRequest(usbDisk, request);

            Assert.True(result.IsValid);
        }

        private static StorageDevice CreateRemovableDisk()
        {
            return new StorageDevice(
                @"\\.\PHYSICALDRIVE1",
                1,
                "Kingston DataTraveler 3.0",
                "USB",
                32_000_000_000,
                0,
                FileSystemType.Fat32,
                "USB_ANTIGO",
                containsOperatingSystem: false,
                maskedSerial: "ID-ABCDEF01",
                partitions: new[]
                {
                    new PartitionInfo("Disk1_P1", "E:", "USB_ANTIGO", FileSystemType.Fat32, 32_000_000_000, 16_000_000_000, false, false)
                });
        }
    }
}
