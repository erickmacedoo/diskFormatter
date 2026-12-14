using System;
using System.Collections.Generic;
using DiskFormatter.Core.Enums;

namespace DiskFormatter.Core.Entities
{
    /// <summary>
    /// Representa um dispositivo físico de armazenamento conectado à máquina.
    /// </summary>
    public sealed class StorageDevice
    {
        public StorageDevice(
            string deviceId,
            int diskIndex,
            string manufacturerModel,
            string interfaceType,
            long totalCapacityBytes,
            long systemReservedBytes,
            FileSystemType primaryFileSystem,
            string currentLabel,
            bool containsOperatingSystem,
            string maskedSerial,
            IReadOnlyList<PartitionInfo> partitions)
        {
            DeviceId = !string.IsNullOrWhiteSpace(deviceId)
                ? deviceId
                : throw new ArgumentException("DeviceId é obrigatório.", nameof(deviceId));
            DiskIndex = diskIndex >= 0 ? diskIndex : throw new ArgumentOutOfRangeException(nameof(diskIndex));
            ManufacturerModel = string.IsNullOrWhiteSpace(manufacturerModel)
                ? "Dispositivo Desconhecido"
                : manufacturerModel.Trim();
            InterfaceType = string.IsNullOrWhiteSpace(interfaceType) ? "Desconhecida" : interfaceType.Trim();
            TotalCapacityBytes = totalCapacityBytes >= 0 ? totalCapacityBytes : 0;
            SystemReservedBytes = systemReservedBytes >= 0 ? systemReservedBytes : 0;
            PrimaryFileSystem = primaryFileSystem;
            CurrentLabel = currentLabel ?? string.Empty;
            ContainsOperatingSystem = containsOperatingSystem;
            MaskedSerial = string.IsNullOrWhiteSpace(maskedSerial) ? "N/D" : maskedSerial;
            Partitions = partitions ?? Array.Empty<PartitionInfo>();
        }

        public string DeviceId { get; }
        public int DiskIndex { get; }
        public string ManufacturerModel { get; }
        public string InterfaceType { get; }
        public long TotalCapacityBytes { get; }
        public long SystemReservedBytes { get; }
        public FileSystemType PrimaryFileSystem { get; }
        public string CurrentLabel { get; }
        public bool ContainsOperatingSystem { get; }

        /// <summary>
        /// Identificador mascarado compatível com LGPD (nunca expõe o número de série bruto em logs/UI).
        /// </summary>
        public string MaskedSerial { get; }

        public IReadOnlyList<PartitionInfo> Partitions { get; }

        /// <summary>
        /// Indica se o dispositivo está protegido contra modificação ou formatação.
        /// </summary>
        public bool IsProtected => ContainsOperatingSystem;
    }
}
