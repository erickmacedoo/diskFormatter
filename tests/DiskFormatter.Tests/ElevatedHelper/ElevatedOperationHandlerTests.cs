using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using DiskFormatter.Core.Entities;
using DiskFormatter.Core.Enums;
using DiskFormatter.Core.Interfaces;
using DiskFormatter.Core.Models;
using DiskFormatter.ElevatedHelper.Execution;
using Xunit;

namespace DiskFormatter.Tests.ElevatedHelper
{
    public sealed class ElevatedOperationHandlerTests
    {
        [Fact]
        public async Task ExecuteAsync_OperatingSystemDrive_ReturnsOsDiskBlockedWithoutCallingExecutor()
        {
            var executor = new FakeNativeVolumeExecutor();
            var handler = new ElevatedOperationHandler(
                new FakeDiscoveryService(CreateSampleDevices()),
                executor,
                systemDriveRoot: @"C:\");

            HelperExitCode result = await handler.ExecuteAsync(new[]
            {
                "--action", "format-volume",
                "--disk", "0",
                "--volume", "C:",
                "--fs", "Ntfs",
                "--mode", "quick",
                "--label", "Hack"
            });

            Assert.Equal(HelperExitCode.OperatingSystemDiskBlocked, result);
            Assert.False(executor.WasAnyOperationCalled);
        }

        [Fact]
        public async Task ExecuteAsync_RenameLabelWithDangerousChars_ReturnsInvalidLabel()
        {
            var executor = new FakeNativeVolumeExecutor();
            var handler = new ElevatedOperationHandler(
                new FakeDiscoveryService(CreateSampleDevices()),
                executor,
                systemDriveRoot: @"C:\");

            HelperExitCode result = await handler.ExecuteAsync(new[]
            {
                "--action", "rename-label",
                "--disk", "1",
                "--volume", "E:",
                "--label", "Meu&Disco"
            });

            Assert.Equal(HelperExitCode.InvalidLabel, result);
            Assert.False(executor.WasAnyOperationCalled);
        }

        [Fact]
        public async Task ExecuteAsync_ValidRenameLabel_CallsNativeSetVolumeLabel()
        {
            var executor = new FakeNativeVolumeExecutor();
            var handler = new ElevatedOperationHandler(
                new FakeDiscoveryService(CreateSampleDevices()),
                executor,
                systemDriveRoot: @"C:\");

            HelperExitCode result = await handler.ExecuteAsync(new[]
            {
                "--action", "rename-label",
                "--disk", "1",
                "--volume", "E:",
                "--label", "BACKUP_USB"
            });

            Assert.Equal(HelperExitCode.Success, result);
            Assert.Equal("E:", executor.LastRenamedDrive);
            Assert.Equal("BACKUP_USB", executor.LastRenamedLabel);
        }

        [Fact]
        public async Task ExecuteAsync_RenameLabelOnOperatingSystemDrive_CallsNativeSetVolumeLabel()
        {
            var executor = new FakeNativeVolumeExecutor();
            var handler = new ElevatedOperationHandler(
                new FakeDiscoveryService(CreateSampleDevices()),
                executor,
                systemDriveRoot: @"C:\");

            HelperExitCode result = await handler.ExecuteAsync(new[]
            {
                "--action", "rename-label",
                "--disk", "0",
                "--volume", "C:",
                "--label", "SISTEMA_PRINCIPAL"
            });

            Assert.Equal(HelperExitCode.Success, result);
            Assert.Equal("C:", executor.LastRenamedDrive);
            Assert.Equal("SISTEMA_PRINCIPAL", executor.LastRenamedLabel);
        }

        [Fact]
        public async Task ExecuteAsync_ValidFullFormat_CallsNativeFormatMountedVolumeWithQuickFalse()
        {
            var executor = new FakeNativeVolumeExecutor();
            var handler = new ElevatedOperationHandler(
                new FakeDiscoveryService(CreateSampleDevices()),
                executor,
                systemDriveRoot: @"C:\");

            HelperExitCode result = await handler.ExecuteAsync(new[]
            {
                "--action", "format-volume",
                "--disk", "1",
                "--volume", "E:",
                "--fs", "ExFat",
                "--mode", "full",
                "--label", "LGPD_LIMPO"
            });

            Assert.Equal(HelperExitCode.Success, result);
            Assert.Equal("E:", executor.LastFormattedDrive);
            Assert.Equal(FileSystemType.ExFat, executor.LastFormattedFs);
            Assert.False(executor.LastQuickFormat);
            Assert.Equal("LGPD_LIMPO", executor.LastFormattedLabel);
        }

        [Fact]
        public async Task ExecuteAsync_Fat32Over32Gb_ReturnsFat32VolumeTooLarge()
        {
            var executor = new FakeNativeVolumeExecutor();
            var largeUsb = new StorageDevice(
                @"\\.\PHYSICALDRIVE2",
                2,
                "Large USB 128GB",
                "USB",
                128L * 1024 * 1024 * 1024,
                0,
                FileSystemType.ExFat,
                "BIG",
                containsOperatingSystem: false,
                maskedSerial: "ID-BIG00001",
                partitions: new[]
                {
                    new PartitionInfo("P2", "F:", "BIG", FileSystemType.ExFat, 128L * 1024 * 1024 * 1024, 64L * 1024 * 1024 * 1024, false, false)
                });

            var handler = new ElevatedOperationHandler(
                new FakeDiscoveryService(new[] { largeUsb }),
                executor,
                systemDriveRoot: @"C:\");

            HelperExitCode result = await handler.ExecuteAsync(new[]
            {
                "--action", "format-volume",
                "--disk", "2",
                "--volume", "F:",
                "--fs", "Fat32",
                "--mode", "quick",
                "--label", "FAT32_TEST"
            });

            Assert.Equal(HelperExitCode.Fat32VolumeTooLarge, result);
            Assert.False(executor.WasAnyOperationCalled);
        }

        [Fact]
        public void BuildDiskPartScript_GeneratesExpectedCommandsSafely()
        {
            string script = WindowsNativeVolumeExecutor.BuildDiskPartScript(2, FileSystemType.Ntfs, quickFormat: false, "DADOS");

            Assert.Contains("select disk 2", script);
            Assert.Contains("clean", script);
            Assert.Contains("create partition primary", script);
            Assert.Contains("format fs=ntfs label=\"DADOS\"", script);
            Assert.DoesNotContain("quick", script);
        }

        [Theory]
        [InlineData(0u, FileSystemType.Ntfs, HelperExitCode.Success)]
        [InlineData(2u, FileSystemType.Ntfs, HelperExitCode.VolumeInUseOrLocked)]
        [InlineData(4u, FileSystemType.Ntfs, HelperExitCode.OperatingSystemDiskBlocked)]
        [InlineData(10u, FileSystemType.Fat32, HelperExitCode.Fat32VolumeTooLarge)]
        public void MapWmiFormatReturnCode_MapsWindowsCodesCorrectly(uint code, FileSystemType fs, HelperExitCode expected)
        {
            HelperExitCode mapped = WindowsNativeVolumeExecutor.MapWmiFormatReturnCode(code, fs);
            Assert.Equal(expected, mapped);
        }

        private static IReadOnlyList<StorageDevice> CreateSampleDevices()
        {
            return new[]
            {
                new StorageDevice(
                    @"\\.\PHYSICALDRIVE0",
                    0,
                    "SSD Sistema",
                    "NVMe",
                    256_000_000_000,
                    600_000_000,
                    FileSystemType.Ntfs,
                    "Windows",
                    containsOperatingSystem: true,
                    maskedSerial: "ID-OS001",
                    partitions: new[]
                    {
                        new PartitionInfo("P0", "C:", "Windows", FileSystemType.Ntfs, 255_000_000_000, 100_000_000_000, false, true)
                    }),
                new StorageDevice(
                    @"\\.\PHYSICALDRIVE1",
                    1,
                    "Kingston DataTraveler",
                    "USB",
                    16_000_000_000,
                    0,
                    FileSystemType.Ntfs,
                    "USB",
                    containsOperatingSystem: false,
                    maskedSerial: "ID-USB01",
                    partitions: new[]
                    {
                        new PartitionInfo("P1", "E:", "USB", FileSystemType.Ntfs, 16_000_000_000, 8_000_000_000, false, false)
                    })
            };
        }

        private sealed class FakeDiscoveryService : IDiskDiscoveryService
        {
            private readonly IReadOnlyList<StorageDevice> _devices;
            public FakeDiscoveryService(IReadOnlyList<StorageDevice> devices) => _devices = devices;
            public Task<IReadOnlyList<StorageDevice>> GetConnectedDevicesAsync(CancellationToken cancellationToken = default) =>
                Task.FromResult(_devices);
        }

        private sealed class FakeNativeVolumeExecutor : INativeVolumeExecutor
        {
            public bool WasAnyOperationCalled { get; private set; }
            public string? LastRenamedDrive { get; private set; }
            public string? LastRenamedLabel { get; private set; }
            public string? LastFormattedDrive { get; private set; }
            public FileSystemType LastFormattedFs { get; private set; }
            public bool LastQuickFormat { get; private set; }
            public string? LastFormattedLabel { get; private set; }

            public HelperExitCode RenameVolumeLabel(string driveLetter, string newLabel)
            {
                WasAnyOperationCalled = true;
                LastRenamedDrive = driveLetter;
                LastRenamedLabel = newLabel;
                return HelperExitCode.Success;
            }

            public HelperExitCode FormatMountedVolume(string driveLetter, FileSystemType fileSystem, bool quickFormat, string label)
            {
                WasAnyOperationCalled = true;
                LastFormattedDrive = driveLetter;
                LastFormattedFs = fileSystem;
                LastQuickFormat = quickFormat;
                LastFormattedLabel = label;
                return HelperExitCode.Success;
            }

            public HelperExitCode InitializeAndFormatRawDisk(int diskIndex, FileSystemType fileSystem, bool quickFormat, string label)
            {
                WasAnyOperationCalled = true;
                return HelperExitCode.Success;
            }
        }
    }
}
