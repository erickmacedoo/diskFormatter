using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using DiskFormatter.Core.Entities;
using DiskFormatter.Core.Enums;
using DiskFormatter.Core.Interfaces;
using DiskFormatter.Core.Models;
using DiskFormatter.UI.ViewModels;
using Xunit;

namespace DiskFormatter.Tests.ViewModels
{
    public sealed class MainViewModelTests
    {
        [Fact]
        public void IsQuickFormat_IsCheckedByDefault_AndUpdatesLgpdNoticeWhenUnchecked()
        {
            using var vm = CreateViewModel();

            Assert.True(vm.IsQuickFormat);
            Assert.Equal(FormatMode.Quick, vm.SelectedFormatMode);
            Assert.Contains("ainda podem ser recuperados", vm.LgpdSanitizationNotice);

            vm.IsQuickFormat = false;

            Assert.Equal(FormatMode.Full, vm.SelectedFormatMode);
            Assert.Contains("Formatação Completa", vm.LgpdSanitizationNotice);
        }

        [Fact]
        public async Task ApplyLabelAsync_UpdatesColumnLabelOnSuccess_AndBlocksOsDisk()
        {
            var osDisk = new StorageDevice(
                @"\\.\PHYSICALDRIVE0",
                0,
                "SSD Sistema",
                "NVMe",
                250_000_000_000,
                600_000_000,
                FileSystemType.Ntfs,
                "Windows",
                containsOperatingSystem: true,
                maskedSerial: "ID-OS000001",
                partitions: new[]
                {
                    new PartitionInfo("P0", "C:", "Windows", FileSystemType.Ntfs, 249_000_000_000, 100_000_000_000, false, true)
                });

            var usbDisk = new StorageDevice(
                @"\\.\PHYSICALDRIVE1",
                1,
                "Kingston DataTraveler",
                "USB",
                16_000_000_000,
                0,
                FileSystemType.ExFat,
                "ANTIGO",
                containsOperatingSystem: false,
                maskedSerial: "ID-USB00002",
                partitions: new[]
                {
                    new PartitionInfo("P1", "E:", "ANTIGO", FileSystemType.ExFat, 16_000_000_000, 8_000_000_000, false, false)
                });

            var fakeOps = new FakeElevatedOperations();
            var fakeDialogs = new FakeDialogService(confirmFormat: true, typedConfirmation: "Windows");
            using var vm = CreateViewModel(new[] { osDisk, usbDisk }, fakeOps, fakeDialogs);

            await vm.LoadDevicesAsync();
            Assert.Equal(2, vm.Devices.Count);
            Assert.True(vm.Devices[0].IsProtected);
            Assert.False(vm.Devices[0].IsEditable);
            Assert.True(vm.Devices[0].CanEditLabel);
            Assert.True(vm.Devices[0].CanApplyLabel);

            // Renomear rótulo do disco do SO é permitido e atualiza a coluna Rótulo
            vm.Devices[0].PendingLabel = "Sistema_Principal";
            await vm.ApplyLabelAsync(vm.Devices[0]);
            Assert.NotNull(fakeOps.LastRenameRequest);
            Assert.Equal("C:", fakeOps.LastRenameRequest!.TargetVolume);
            Assert.Equal("Sistema_Principal", vm.Devices[0].CurrentLabel);

            // Formatar o disco do SO continua estritamente bloqueado
            await vm.FormatDeviceAsync(vm.Devices[0]);
            Assert.Null(fakeOps.LastFormatRequest);

            // Renomear disco removível atualiza a coluna Rótulo imediatamente
            vm.Devices[1].PendingLabel = "MEU_BACKUP";
            await vm.ApplyLabelAsync(vm.Devices[1]);
            Assert.Equal("MEU_BACKUP", fakeOps.LastRenameRequest!.NewLabel);
            Assert.Equal("MEU_BACKUP", vm.Devices[1].CurrentLabel);
            Assert.Equal("MEU_BACKUP", vm.Devices[1].PendingLabel);
        }

        [Fact]
        public async Task FormatDeviceAsync_WhenDoubleConfirmed_PassesPendingLabelAndMode()
        {
            var usbDisk = new StorageDevice(
                @"\\.\PHYSICALDRIVE1",
                1,
                "SanDisk Ultra",
                "USB",
                32_000_000_000,
                0,
                FileSystemType.Ntfs,
                "PENDRIVE",
                containsOperatingSystem: false,
                maskedSerial: "ID-USB00003",
                partitions: new[]
                {
                    new PartitionInfo("P1", "F:", "PENDRIVE", FileSystemType.Ntfs, 32_000_000_000, 10_000_000_000, false, false)
                });

            var fakeOps = new FakeElevatedOperations();
            var fakeDialogs = new FakeDialogService(confirmFormat: true, typedConfirmation: "PENDRIVE");
            using var vm = CreateViewModel(new[] { usbDisk }, fakeOps, fakeDialogs);

            await vm.LoadDevicesAsync();
            vm.IsQuickFormat = false;
            vm.Devices[0].PendingLabel = "LIMPO_LGPD";
            vm.Devices[0].SelectedTargetFileSystem = FileSystemType.ExFat;

            await vm.FormatDeviceAsync(vm.Devices[0]);

            Assert.NotNull(fakeOps.LastFormatRequest);
            Assert.Equal(FormatMode.Full, fakeOps.LastFormatRequest!.Mode);
            Assert.Equal(FileSystemType.ExFat, fakeOps.LastFormatRequest.TargetFileSystem);
            Assert.Equal("LIMPO_LGPD", fakeOps.LastFormatRequest.NewLabel);
        }

        [Fact]
        public async Task LoadDevicesAsync_PlacesOsDiskAtPositionZero_ThenOrdersByDiskIndexAndExposesBayBadge()
        {
            var bay3 = new StorageDevice(@"\\.\PHYSICALDRIVE3", 3, "Seagate 2TB", "USB", 2_000_000_000_000, 0, FileSystemType.Ntfs, "BAY3", false, "ID-B3", Array.Empty<PartitionInfo>());
            var bay1 = new StorageDevice(@"\\.\PHYSICALDRIVE1", 1, "Seagate 2TB", "USB", 2_000_000_000_000, 0, FileSystemType.Ntfs, "BAY1", false, "ID-B1", Array.Empty<PartitionInfo>());
            var osDisk = new StorageDevice(@"\\.\PHYSICALDRIVE0", 0, "SSD SO", "NVMe", 256_000_000_000, 600_000_000, FileSystemType.Ntfs, "SO", true, "ID-OS", Array.Empty<PartitionInfo>());

            using var vm = CreateViewModel(new[] { bay3, bay1, osDisk });

            await vm.LoadDevicesAsync();

            Assert.Equal(3, vm.Devices.Count);
            Assert.True(vm.Devices[0].IsProtected);
            Assert.Equal("Disco #0", vm.Devices[0].DiskPositionBadge);
            Assert.Equal("Disco #1", vm.Devices[1].DiskPositionBadge);
            Assert.Equal("Disco #3", vm.Devices[2].DiskPositionBadge);
        }

        [Fact]
        public async Task DeviceWatcher_WhenDevicesChangedFires_RefreshesListAutomatically()
        {
            var initial = new StorageDevice(@"\\.\PHYSICALDRIVE0", 0, "SSD SO", "NVMe", 256_000_000_000, 0, FileSystemType.Ntfs, "SO", true, "ID-OS", Array.Empty<PartitionInfo>());
            var hotPlugged = new StorageDevice(@"\\.\PHYSICALDRIVE1", 1, "Rack HD", "USB", 1_000_000_000_000, 0, FileSystemType.ExFat, "NOVO", false, "ID-HP", Array.Empty<PartitionInfo>());

            var discovery = new MutableFakeDiscoveryService(new[] { initial });
            using var watcher = new FakeDeviceChangeWatcher();

            using (var vm = new MainViewModel(discovery, new FakeElevatedOperations(), new FakeAuditLogger(), null, watcher))
            {
                await vm.LoadDevicesAsync();
                vm.StartDeviceMonitoring();
                Assert.Single(vm.Devices);

                discovery.Devices = new[] { initial, hotPlugged };
                watcher.RaiseChanged();

                for (int i = 0; i < 80 && (vm.Devices.Count < 2 || !vm.StatusMessage.Contains("atualizada automaticamente")); i++)
                {
                    await Task.Delay(25);
                }

                Assert.Equal(2, vm.Devices.Count);
                Assert.Equal("Disco #1", vm.Devices[1].DiskPositionBadge);
                Assert.Contains("atualizada automaticamente", vm.StatusMessage);
            }
        }

        private static MainViewModel CreateViewModel(
            IReadOnlyList<StorageDevice>? devices = null,
            FakeElevatedOperations? ops = null,
            FakeDialogService? dialogs = null)
        {
            return new MainViewModel(
                new FakeDiscoveryService(devices ?? Array.Empty<StorageDevice>()),
                ops ?? new FakeElevatedOperations(),
                new FakeAuditLogger(),
                dialogs ?? new FakeDialogService(false, string.Empty));
        }

        private sealed class FakeDiscoveryService : IDiskDiscoveryService
        {
            private readonly IReadOnlyList<StorageDevice> _devices;

            public FakeDiscoveryService(IReadOnlyList<StorageDevice> devices) => _devices = devices;

            public Task<IReadOnlyList<StorageDevice>> GetConnectedDevicesAsync(CancellationToken cancellationToken = default) =>
                Task.FromResult(_devices);
        }

        private sealed class FakeElevatedOperations : IElevatedDiskOperations
        {
            public RenameLabelRequest? LastRenameRequest { get; private set; }
            public FormatRequest? LastFormatRequest { get; private set; }

            public Task<OperationResult> RenameLabelAsync(StorageDevice targetDevice, RenameLabelRequest request, CancellationToken cancellationToken = default)
            {
                LastRenameRequest = request;
                return Task.FromResult(OperationResult.Ok("Rótulo atualizado."));
            }

            public Task<OperationResult> FormatVolumeAsync(StorageDevice targetDevice, FormatRequest request, CancellationToken cancellationToken = default)
            {
                LastFormatRequest = request;
                return Task.FromResult(OperationResult.Ok("Formatação concluída."));
            }
        }

        private sealed class FakeAuditLogger : ILgpdAuditLogger
        {
            public Task LogAsync(LgpdAuditEntry entry, CancellationToken cancellationToken = default) => Task.CompletedTask;

            public Task<IReadOnlyList<LgpdAuditEntry>> GetEntriesAsync(CancellationToken cancellationToken = default) =>
                Task.FromResult<IReadOnlyList<LgpdAuditEntry>>(Array.Empty<LgpdAuditEntry>());

            public Task ClearAllLogsAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
        }

        private sealed class FakeDialogService : IDialogService
        {
            private readonly bool _confirmFormat;
            private readonly string _typedConfirmation;

            public FakeDialogService(bool confirmFormat, string typedConfirmation)
            {
                _confirmFormat = confirmFormat;
                _typedConfirmation = typedConfirmation;
            }

            public bool ShowFormatConfirmation(FormatConfirmationViewModel viewModel)
            {
                viewModel.ConfirmationInput = _typedConfirmation;
                return _confirmFormat && viewModel.CanConfirm;
            }

            public Task ShowLgpdLogsAsync(LgpdLogsViewModel viewModel) => Task.CompletedTask;
        }

        private sealed class MutableFakeDiscoveryService : IDiskDiscoveryService
        {
            public MutableFakeDiscoveryService(IReadOnlyList<StorageDevice> devices) => Devices = devices;
            public IReadOnlyList<StorageDevice> Devices { get; set; }

            public Task<IReadOnlyList<StorageDevice>> GetConnectedDevicesAsync(CancellationToken cancellationToken = default) =>
                Task.FromResult(Devices);
        }

        private sealed class FakeDeviceChangeWatcher : IDeviceChangeWatcher
        {
            public event EventHandler? DevicesChanged;
            public bool IsStarted { get; private set; }

            public void Start() => IsStarted = true;
            public void StopMonitoring() => IsStarted = false;
            public void Dispose() => IsStarted = false;
            public void RaiseChanged() => DevicesChanged?.Invoke(this, EventArgs.Empty);
        }
    }
}
