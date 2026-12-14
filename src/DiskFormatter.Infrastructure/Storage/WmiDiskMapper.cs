using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using DiskFormatter.Core.Entities;
using DiskFormatter.Core.Enums;
using DiskFormatter.Core.Security;

namespace DiskFormatter.Infrastructure.Storage
{
    /// <summary>
    /// Converte registros brutos WMI em entidades de domínio StorageDevice,
    /// calculando espaço reservado para o sistema, rótulo, sistema de arquivos e proteção do SO.
    /// </summary>
    public static class WmiDiskMapper
    {
        private static readonly string[] GenericManufacturers =
        {
            "(unidades de disco padrão)",
            "(standard disk drives)",
            "standard disk drives",
            "(unidades de disco padrao)"
        };

        public static IReadOnlyList<StorageDevice> Map(
            IReadOnlyList<WmiDiskDriveRecord> drives,
            IReadOnlyList<WmiPartitionRecord> partitions,
            IReadOnlyList<WmiLogicalDiskRecord> logicalDisks,
            IReadOnlyList<WmiAssociationRecord> diskToPartitions,
            IReadOnlyList<WmiAssociationRecord> logicalDiskToPartitions,
            string? systemDriveRoot = null)
        {
            if (drives == null || drives.Count == 0)
            {
                return Array.Empty<StorageDevice>();
            }

            string normalizedOsDrive = NormalizeDriveLetter(
                string.IsNullOrWhiteSpace(systemDriveRoot)
                    ? Path.GetPathRoot(Environment.SystemDirectory)
                    : systemDriveRoot);

            var partitionById = (partitions ?? Array.Empty<WmiPartitionRecord>())
                .Where(p => !string.IsNullOrWhiteSpace(p.DeviceId))
                .ToDictionary(p => p.DeviceId, StringComparer.OrdinalIgnoreCase);

            var logicalById = (logicalDisks ?? Array.Empty<WmiLogicalDiskRecord>())
                .Where(l => !string.IsNullOrWhiteSpace(l.DeviceId))
                .ToDictionary(l => l.DeviceId, StringComparer.OrdinalIgnoreCase);

            var partitionIdsByDisk = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);
            foreach (var assoc in diskToPartitions ?? Array.Empty<WmiAssociationRecord>())
            {
                if (!partitionIdsByDisk.TryGetValue(assoc.AntecedentDeviceId, out var list))
                {
                    list = new List<string>();
                    partitionIdsByDisk[assoc.AntecedentDeviceId] = list;
                }

                list.Add(assoc.DependentDeviceId);
            }

            var logicalIdsByPartition = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);
            foreach (var assoc in logicalDiskToPartitions ?? Array.Empty<WmiAssociationRecord>())
            {
                if (!logicalIdsByPartition.TryGetValue(assoc.AntecedentDeviceId, out var list))
                {
                    list = new List<string>();
                    logicalIdsByPartition[assoc.AntecedentDeviceId] = list;
                }

                list.Add(assoc.DependentDeviceId);
            }

            var result = new List<StorageDevice>();

            foreach (WmiDiskDriveRecord drive in drives.OrderBy(d => d.Index))
            {
                var drivePartitions = CollectDrivePartitions(drive, partitionById, partitionIdsByDisk);
                var mappedPartitions = new List<PartitionInfo>();
                long systemReservedBytes = 0;
                bool containsOs = false;

                foreach (WmiPartitionRecord part in drivePartitions)
                {
                    WmiLogicalDiskRecord? logical = null;
                    if (logicalIdsByPartition.TryGetValue(part.DeviceId, out var logicalIds))
                    {
                        foreach (string lid in logicalIds)
                        {
                            if (logicalById.TryGetValue(lid, out var found))
                            {
                                logical = found;
                                break;
                            }
                        }
                    }

                    string? driveLetter = logical != null ? NormalizeDriveLetter(logical.DeviceId) : null;
                    bool isOsVolume = !string.IsNullOrEmpty(driveLetter) &&
                                      string.Equals(driveLetter, normalizedOsDrive, StringComparison.OrdinalIgnoreCase);

                    bool isSystemReserved = IsSystemReservedPartition(part, logical, isOsVolume);

                    if (isSystemReserved)
                    {
                        systemReservedBytes += part.SizeBytes;
                    }

                    if (isOsVolume)
                    {
                        containsOs = true;
                    }

                    mappedPartitions.Add(new PartitionInfo(
                        part.DeviceId,
                        driveLetter,
                        logical?.VolumeName ?? string.Empty,
                        ParseFileSystem(logical?.FileSystem),
                        logical != null && logical.SizeBytes > 0 ? logical.SizeBytes : part.SizeBytes,
                        logical?.FreeSpaceBytes ?? 0,
                        isSystemReserved,
                        isOsVolume));
                }

                PartitionInfo? primaryPartition =
                    mappedPartitions.FirstOrDefault(p => p.IsBootOrOsVolume) ??
                    mappedPartitions.FirstOrDefault(p => !p.IsSystemReserved && !string.IsNullOrWhiteSpace(p.DriveLetter)) ??
                    mappedPartitions.FirstOrDefault();

                string manufacturerModel = FormatManufacturerModel(drive.Manufacturer, drive.Model);
                string maskedSerial = DataMaskingHelper.MaskSerial(drive.SerialNumber);

                result.Add(new StorageDevice(
                    drive.DeviceId,
                    drive.Index,
                    manufacturerModel,
                    string.IsNullOrWhiteSpace(drive.InterfaceType) ? "Desconhecida" : drive.InterfaceType!,
                    drive.SizeBytes,
                    systemReservedBytes,
                    primaryPartition?.FileSystem ?? FileSystemType.Unknown,
                    primaryPartition?.Label ?? string.Empty,
                    containsOs,
                    maskedSerial,
                    mappedPartitions));
            }

            return result
                .OrderByDescending(d => d.ContainsOperatingSystem)
                .ThenBy(d => d.DiskIndex)
                .ToList();
        }

        public static string ExtractWmiDeviceId(string? wmiReference)
        {
            if (string.IsNullOrWhiteSpace(wmiReference))
            {
                return string.Empty;
            }

            const string token = "DeviceID=\"";
            int start = wmiReference!.IndexOf(token, StringComparison.OrdinalIgnoreCase);
            if (start < 0)
            {
                return string.Empty;
            }

            start += token.Length;
            int end = wmiReference.LastIndexOf('"');
            if (end <= start)
            {
                return string.Empty;
            }

            string raw = wmiReference.Substring(start, end - start);
            return raw.Replace("\\\\", "\\").Replace("\\\"", "\"");
        }

        public static FileSystemType ParseFileSystem(string? fileSystem)
        {
            if (string.IsNullOrWhiteSpace(fileSystem))
            {
                return FileSystemType.Unknown;
            }

            switch (fileSystem!.Trim().ToUpperInvariant())
            {
                case "NTFS":
                    return FileSystemType.Ntfs;
                case "EXFAT":
                    return FileSystemType.ExFat;
                case "FAT32":
                case "FAT":
                    return FileSystemType.Fat32;
                case "REFS":
                    return FileSystemType.Refs;
                default:
                    return FileSystemType.Unknown;
            }
        }

        private static List<WmiPartitionRecord> CollectDrivePartitions(
            WmiDiskDriveRecord drive,
            Dictionary<string, WmiPartitionRecord> partitionById,
            Dictionary<string, List<string>> partitionIdsByDisk)
        {
            var collected = new List<WmiPartitionRecord>();

            if (partitionIdsByDisk.TryGetValue(drive.DeviceId, out var ids))
            {
                foreach (string pid in ids)
                {
                    if (partitionById.TryGetValue(pid, out var part))
                    {
                        collected.Add(part);
                    }
                }
            }

            if (collected.Count == 0)
            {
                collected.AddRange(partitionById.Values.Where(p => p.DiskIndex == drive.Index));
            }

            return collected;
        }

        private static bool IsSystemReservedPartition(
            WmiPartitionRecord partition,
            WmiLogicalDiskRecord? logical,
            bool isOsVolume)
        {
            if (isOsVolume)
            {
                return false;
            }

            string type = (partition.Type ?? string.Empty).Trim();

            if (type.IndexOf("GPT: System", StringComparison.OrdinalIgnoreCase) >= 0 ||
                type.IndexOf("GPT: Unknown", StringComparison.OrdinalIgnoreCase) >= 0 ||
                type.IndexOf("EFI", StringComparison.OrdinalIgnoreCase) >= 0 ||
                type.IndexOf("MSR", StringComparison.OrdinalIgnoreCase) >= 0 ||
                type.IndexOf("Recovery", StringComparison.OrdinalIgnoreCase) >= 0 ||
                type.IndexOf("Recuperação", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return true;
            }

            // Partições sem letra de unidade que são marcadas como boot/não primárias de dados
            if (logical == null && (partition.BootPartition || !partition.PrimaryPartition))
            {
                return true;
            }

            if (logical != null && string.IsNullOrWhiteSpace(logical.DeviceId) && partition.BootPartition)
            {
                return true;
            }

            return false;
        }

        private static string FormatManufacturerModel(string? manufacturer, string? model)
        {
            string cleanModel = string.IsNullOrWhiteSpace(model) ? string.Empty : model!.Trim();
            string cleanManufacturer = string.IsNullOrWhiteSpace(manufacturer) ? string.Empty : manufacturer!.Trim();

            if (!string.IsNullOrEmpty(cleanManufacturer))
            {
                bool isGeneric = GenericManufacturers.Any(g =>
                    string.Equals(g, cleanManufacturer, StringComparison.OrdinalIgnoreCase));

                if (!isGeneric &&
                    cleanModel.IndexOf(cleanManufacturer, StringComparison.OrdinalIgnoreCase) < 0)
                {
                    return string.IsNullOrEmpty(cleanModel)
                        ? cleanManufacturer
                        : $"{cleanManufacturer} {cleanModel}";
                }
            }

            return string.IsNullOrEmpty(cleanModel) ? "Dispositivo de Armazenamento" : cleanModel;
        }

        private static string NormalizeDriveLetter(string? raw)
        {
            if (string.IsNullOrWhiteSpace(raw))
            {
                return string.Empty;
            }

            string trimmed = raw!.Trim().TrimEnd('\\', '/');
            return trimmed.EndsWith(":", StringComparison.Ordinal)
                ? trimmed.ToUpperInvariant()
                : trimmed.ToUpperInvariant() + ":";
        }
    }
}
