using System;
using DiskFormatter.Core.Enums;

namespace DiskFormatter.Core.Entities
{
    /// <summary>
    /// Representa uma partição ou volume lógico associado a um disco físico.
    /// </summary>
    public sealed class PartitionInfo
    {
        public PartitionInfo(
            string partitionId,
            string? driveLetter,
            string label,
            FileSystemType fileSystem,
            long totalBytes,
            long freeBytes,
            bool isSystemReserved,
            bool isBootOrOsVolume)
        {
            PartitionId = !string.IsNullOrWhiteSpace(partitionId)
                ? partitionId
                : throw new ArgumentException("Identificador da partição é obrigatório.", nameof(partitionId));
            DriveLetter = string.IsNullOrWhiteSpace(driveLetter) ? null : driveLetter!.Trim();
            Label = label ?? string.Empty;
            FileSystem = fileSystem;
            TotalBytes = totalBytes >= 0 ? totalBytes : 0;
            FreeBytes = freeBytes >= 0 ? freeBytes : 0;
            IsSystemReserved = isSystemReserved;
            IsBootOrOsVolume = isBootOrOsVolume;
        }

        public string PartitionId { get; }
        public string? DriveLetter { get; }
        public string Label { get; }
        public FileSystemType FileSystem { get; }
        public long TotalBytes { get; }
        public long FreeBytes { get; }

        /// <summary>
        /// Indica partições de sistema, EFI, MSR ou recuperação reservadas pelo Windows.
        /// </summary>
        public bool IsSystemReserved { get; }

        /// <summary>
        /// Indica se esta partição contém o sistema operacional ou arquivos de inicialização.
        /// </summary>
        public bool IsBootOrOsVolume { get; }
    }
}
