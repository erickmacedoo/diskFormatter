using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using DiskFormatter.Core.Entities;
using DiskFormatter.Core.Enums;
using DiskFormatter.Core.Interfaces;
using DiskFormatter.Core.Models;
using DiskFormatter.Core.Validators;

namespace DiskFormatter.ElevatedHelper.Execution
{
    /// <summary>
    /// Orquestra validação defensiva e execução privilegiada no processo elevado.
    /// </summary>
    public sealed class ElevatedOperationHandler
    {
        private const long Fat32WindowsLimitBytes = 32L * 1024 * 1024 * 1024;

        private readonly IDiskDiscoveryService _discoveryService;
        private readonly INativeVolumeExecutor _volumeExecutor;
        private readonly string _systemDriveRoot;

        public ElevatedOperationHandler(
            IDiskDiscoveryService discoveryService,
            INativeVolumeExecutor volumeExecutor,
            string? systemDriveRoot = null)
        {
            _discoveryService = discoveryService ?? throw new ArgumentNullException(nameof(discoveryService));
            _volumeExecutor = volumeExecutor ?? throw new ArgumentNullException(nameof(volumeExecutor));
            _systemDriveRoot = NormalizeDriveToken(
                string.IsNullOrWhiteSpace(systemDriveRoot)
                    ? Path.GetPathRoot(Environment.SystemDirectory)
                    : systemDriveRoot);
        }

        public async Task<HelperExitCode> ExecuteAsync(
            string[] args,
            CancellationToken cancellationToken = default)
        {
            Dictionary<string, string> parsed = ParseArguments(args);

            if (!parsed.TryGetValue("--action", out string? action) || string.IsNullOrWhiteSpace(action))
            {
                return HelperExitCode.InvalidArguments;
            }

            if (!parsed.TryGetValue("--volume", out string? targetVolume) || string.IsNullOrWhiteSpace(targetVolume))
            {
                return HelperExitCode.MissingTargetVolume;
            }

            int? parsedDiskIndex = null;
            if (parsed.TryGetValue("--disk", out string? diskRaw) &&
                int.TryParse(diskRaw, out int diskIdx) &&
                diskIdx >= 0)
            {
                parsedDiskIndex = diskIdx;
            }

            IReadOnlyList<StorageDevice> devices = await _discoveryService
                .GetConnectedDevicesAsync(cancellationToken)
                .ConfigureAwait(false);

            StorageDevice? targetDevice = FindTargetDevice(devices, parsedDiskIndex, targetVolume);
            if (targetDevice == null)
            {
                return HelperExitCode.DeviceOrVolumeNotFound;
            }

            parsed.TryGetValue("--label", out string? label);
            string safeLabel = label ?? string.Empty;

            if (string.Equals(action, "rename-label", StringComparison.OrdinalIgnoreCase))
            {
                return ExecuteRename(targetDevice, targetVolume, safeLabel);
            }

            if (string.Equals(action, "format-volume", StringComparison.OrdinalIgnoreCase))
            {
                string normalizedTargetToken = NormalizeDriveToken(targetVolume);
                if (!string.IsNullOrEmpty(normalizedTargetToken) &&
                    string.Equals(normalizedTargetToken, _systemDriveRoot, StringComparison.OrdinalIgnoreCase))
                {
                    return HelperExitCode.OperatingSystemDiskBlocked;
                }

                ValidationResult safety = DiskSafetyGuard.ValidateDeviceMutable(targetDevice, targetVolume);
                if (!safety.IsValid)
                {
                    return HelperExitCode.OperatingSystemDiskBlocked;
                }

                return ExecuteFormat(parsed, targetDevice, targetVolume, safeLabel);
            }

            return HelperExitCode.InvalidArguments;
        }

        private HelperExitCode ExecuteRename(StorageDevice targetDevice, string targetVolume, string newLabel)
        {
            if (!WindowsNativeVolumeExecutor.TryNormalizeDriveLetter(targetVolume, out string normalizedDrive))
            {
                return HelperExitCode.InvalidArguments;
            }

            ValidationResult labelSafety = DiskSafetyGuard.ValidateLabelMutable(targetDevice, normalizedDrive);
            if (!labelSafety.IsValid)
            {
                return HelperExitCode.OperatingSystemDiskBlocked;
            }

            PartitionInfo? partition = targetDevice.Partitions.FirstOrDefault(p =>
                string.Equals(p.DriveLetter, normalizedDrive, StringComparison.OrdinalIgnoreCase));

            FileSystemType currentFs = partition?.FileSystem ?? targetDevice.PrimaryFileSystem;
            ValidationResult labelCheck = VolumeLabelValidator.Validate(newLabel, currentFs, allowEmpty: true);
            if (!labelCheck.IsValid)
            {
                return HelperExitCode.InvalidLabel;
            }

            return _volumeExecutor.RenameVolumeLabel(normalizedDrive, newLabel);
        }

        private HelperExitCode ExecuteFormat(
            Dictionary<string, string> parsed,
            StorageDevice targetDevice,
            string targetVolume,
            string newLabel)
        {
            if (!parsed.TryGetValue("--fs", out string? fsRaw) ||
                !Enum.TryParse(fsRaw, true, out FileSystemType targetFs) ||
                (targetFs != FileSystemType.Ntfs &&
                 targetFs != FileSystemType.ExFat &&
                 targetFs != FileSystemType.Fat32))
            {
                return HelperExitCode.UnsupportedFileSystem;
            }

            ValidationResult labelCheck = VolumeLabelValidator.Validate(newLabel, targetFs, allowEmpty: true);
            if (!labelCheck.IsValid)
            {
                return HelperExitCode.InvalidLabel;
            }

            bool quickFormat = !parsed.TryGetValue("--mode", out string? modeRaw) ||
                               !string.Equals(modeRaw, "full", StringComparison.OrdinalIgnoreCase);

            if (WindowsNativeVolumeExecutor.TryNormalizeDriveLetter(targetVolume, out string normalizedDrive))
            {
                PartitionInfo? partition = targetDevice.Partitions.FirstOrDefault(p =>
                    string.Equals(p.DriveLetter, normalizedDrive, StringComparison.OrdinalIgnoreCase));

                long targetSize = partition != null && partition.TotalBytes > 0
                    ? partition.TotalBytes
                    : targetDevice.TotalCapacityBytes;

                if (targetFs == FileSystemType.Fat32 && targetSize > Fat32WindowsLimitBytes)
                {
                    return HelperExitCode.Fat32VolumeTooLarge;
                }

                return _volumeExecutor.FormatMountedVolume(normalizedDrive, targetFs, quickFormat, newLabel);
            }

            if (targetFs == FileSystemType.Fat32 && targetDevice.TotalCapacityBytes > Fat32WindowsLimitBytes)
            {
                return HelperExitCode.Fat32VolumeTooLarge;
            }

            return _volumeExecutor.InitializeAndFormatRawDisk(
                targetDevice.DiskIndex,
                targetFs,
                quickFormat,
                newLabel);
        }

        private static StorageDevice? FindTargetDevice(
            IReadOnlyList<StorageDevice> devices,
            int? diskIndex,
            string targetVolume)
        {
            if (diskIndex.HasValue)
            {
                StorageDevice? byIndex = devices.FirstOrDefault(d => d.DiskIndex == diskIndex.Value);
                if (byIndex != null)
                {
                    return byIndex;
                }
            }

            if (WindowsNativeVolumeExecutor.TryNormalizeDriveLetter(targetVolume, out string normalizedDrive))
            {
                return devices.FirstOrDefault(d =>
                    d.Partitions.Any(p => string.Equals(p.DriveLetter, normalizedDrive, StringComparison.OrdinalIgnoreCase)));
            }

            return null;
        }

        private static Dictionary<string, string> ParseArguments(string[] args)
        {
            var dict = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            if (args == null)
            {
                return dict;
            }

            for (int i = 0; i < args.Length - 1; i++)
            {
                if (args[i].StartsWith("--", StringComparison.Ordinal))
                {
                    dict[args[i]] = args[i + 1];
                    i++;
                }
            }

            return dict;
        }

        private static string NormalizeDriveToken(string? volume)
        {
            if (string.IsNullOrWhiteSpace(volume))
            {
                return string.Empty;
            }

            return volume!.Trim().TrimEnd('\\', '/').TrimEnd(':').ToUpperInvariant();
        }
    }
}
