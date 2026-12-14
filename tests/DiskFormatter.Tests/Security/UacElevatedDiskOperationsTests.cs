using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using DiskFormatter.Core.Entities;
using DiskFormatter.Core.Enums;
using DiskFormatter.Core.Interfaces;
using DiskFormatter.Core.Models;
using DiskFormatter.Infrastructure.Security;
using Xunit;

namespace DiskFormatter.Tests.Security
{
    public sealed class UacElevatedDiskOperationsTests
    {
        [Fact]
        public void MapExitCodeToResult_MapsFailureToFriendlyMessage()
        {
            OperationResult locked = UacElevatedDiskOperations.MapExitCodeToResult((int)HelperExitCode.VolumeInUseOrLocked);
            OperationResult fat32 = UacElevatedDiskOperations.MapExitCodeToResult((int)HelperExitCode.Fat32VolumeTooLarge);
            OperationResult ok = UacElevatedDiskOperations.MapExitCodeToResult((int)HelperExitCode.Success);

            Assert.False(locked.IsSuccess);
            Assert.Contains("em uso", locked.Message);
            Assert.False(fat32.IsSuccess);
            Assert.Contains("32 GB", fat32.Message);
            Assert.True(ok.IsSuccess);
        }

        [Fact]
        public async Task FormatVolumeAsync_OsProtectedDevice_BlocksBeforeSpawningHelper()
        {
            var ops = new UacElevatedDiskOperations(new NoOpAuditLogger(), "nonexistent-helper.exe");
            var osDevice = new StorageDevice(
                @"\\.\PHYSICALDRIVE0",
                0,
                "SSD SO",
                "NVMe",
                250_000_000_000,
                600_000_000,
                FileSystemType.Ntfs,
                "Windows",
                containsOperatingSystem: true,
                maskedSerial: "ID-OS123",
                partitions: new[]
                {
                    new PartitionInfo("P0", "C:", "Windows", FileSystemType.Ntfs, 249_000_000_000, 100_000_000_000, false, true)
                });

            OperationResult result = await ops.FormatVolumeAsync(
                osDevice,
                new FormatRequest(0, "C:", FileSystemType.Ntfs, "Novo", FormatMode.Quick, "Windows"));

            Assert.False(result.IsSuccess);
            Assert.Equal("SAFETY_BLOCKED", result.ErrorCode);
        }

        [Fact]
        public async Task RenameLabelAsync_UnmountedTarget_BlocksBeforeSpawningHelper()
        {
            var ops = new UacElevatedDiskOperations(new NoOpAuditLogger(), "nonexistent-helper.exe");
            var rawDevice = new StorageDevice(
                @"\\.\PHYSICALDRIVE2",
                2,
                "Disco RAW",
                "USB",
                32_000_000_000,
                0,
                FileSystemType.Unknown,
                string.Empty,
                containsOperatingSystem: false,
                maskedSerial: "ID-RAW123",
                partitions: System.Array.Empty<PartitionInfo>());

            OperationResult result = await ops.RenameLabelAsync(rawDevice, new RenameLabelRequest(2, "DISCO 2", "Novo"));

            Assert.False(result.IsSuccess);
            Assert.Equal("SAFETY_BLOCKED", result.ErrorCode);
        }

        [Fact]
        public void BuildArguments_WithQuotesOrBackslash_ThrowsArgumentException()
        {
            Assert.Throws<System.ArgumentException>(() =>
                UacElevatedDiskOperations.BuildRenameArguments(new RenameLabelRequest(1, "E:", "Bad\"Label")));

            Assert.Throws<System.ArgumentException>(() =>
                UacElevatedDiskOperations.BuildFormatArguments(
                    new FormatRequest(1, "E:\\", FileSystemType.Ntfs, "Ok", FormatMode.Quick, "E:")));
        }

        [Fact]
        public async Task RenameLabelAsync_TargetPartitionFat32WithLongLabel_RejectsUsingPartitionFileSystem()
        {
            var ops = new UacElevatedDiskOperations(new NoOpAuditLogger(), "nonexistent-helper.exe");
            var multiPartitionDisk = new StorageDevice(
                @"\\.\PHYSICALDRIVE1",
                1,
                "Disk Multi",
                "USB",
                64_000_000_000,
                0,
                FileSystemType.Ntfs,
                "NTFS_PART",
                containsOperatingSystem: false,
                maskedSerial: "ID-MULTI1",
                partitions: new[]
                {
                    new PartitionInfo("P0", "D:", "NTFS_PART", FileSystemType.Ntfs, 32_000_000_000, 10_000_000_000, false, false),
                    new PartitionInfo("P1", "E:", "FAT32_PART", FileSystemType.Fat32, 32_000_000_000, 10_000_000_000, false, false)
                });

            OperationResult result = await ops.RenameLabelAsync(
                multiPartitionDisk,
                new RenameLabelRequest(1, "E:", "ROTULO_MAIOR_QUE_11"));

            Assert.False(result.IsSuccess);
            Assert.Equal("INVALID_LABEL", result.ErrorCode);
        }

        private sealed class NoOpAuditLogger : ILgpdAuditLogger
        {
            public Task LogAsync(LgpdAuditEntry entry, CancellationToken cancellationToken = default) => Task.CompletedTask;
            public Task<IReadOnlyList<LgpdAuditEntry>> GetEntriesAsync(CancellationToken cancellationToken = default) =>
                Task.FromResult<IReadOnlyList<LgpdAuditEntry>>(System.Array.Empty<LgpdAuditEntry>());
            public Task ClearAllLogsAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
        }
    }
}
