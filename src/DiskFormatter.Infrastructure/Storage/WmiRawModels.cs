namespace DiskFormatter.Infrastructure.Storage
{
    /// <summary>
    /// Registro bruto de Win32_DiskDrive para desacoplar consultas WMI da lógica de mapeamento.
    /// </summary>
    public sealed class WmiDiskDriveRecord
    {
        public WmiDiskDriveRecord(
            string deviceId,
            int index,
            string? model,
            string? manufacturer,
            string? interfaceType,
            long sizeBytes,
            string? serialNumber)
        {
            DeviceId = deviceId;
            Index = index;
            Model = model;
            Manufacturer = manufacturer;
            InterfaceType = interfaceType;
            SizeBytes = sizeBytes;
            SerialNumber = serialNumber;
        }

        public string DeviceId { get; }
        public int Index { get; }
        public string? Model { get; }
        public string? Manufacturer { get; }
        public string? InterfaceType { get; }
        public long SizeBytes { get; }
        public string? SerialNumber { get; }
    }

    /// <summary>
    /// Registro bruto de Win32_DiskPartition.
    /// </summary>
    public sealed class WmiPartitionRecord
    {
        public WmiPartitionRecord(
            string deviceId,
            int diskIndex,
            string? type,
            long sizeBytes,
            bool bootPartition,
            bool primaryPartition)
        {
            DeviceId = deviceId;
            DiskIndex = diskIndex;
            Type = type;
            SizeBytes = sizeBytes;
            BootPartition = bootPartition;
            PrimaryPartition = primaryPartition;
        }

        public string DeviceId { get; }
        public int DiskIndex { get; }
        public string? Type { get; }
        public long SizeBytes { get; }
        public bool BootPartition { get; }
        public bool PrimaryPartition { get; }
    }

    /// <summary>
    /// Registro bruto de Win32_LogicalDisk.
    /// </summary>
    public sealed class WmiLogicalDiskRecord
    {
        public WmiLogicalDiskRecord(
            string deviceId,
            string? volumeName,
            string? fileSystem,
            long sizeBytes,
            long freeSpaceBytes,
            int driveType)
        {
            DeviceId = deviceId;
            VolumeName = volumeName;
            FileSystem = fileSystem;
            SizeBytes = sizeBytes;
            FreeSpaceBytes = freeSpaceBytes;
            DriveType = driveType;
        }

        public string DeviceId { get; }
        public string? VolumeName { get; }
        public string? FileSystem { get; }
        public long SizeBytes { get; }
        public long FreeSpaceBytes { get; }
        public int DriveType { get; }
    }

    /// <summary>
    /// Associação entre objetos WMI (Antecedent -> Dependent).
    /// </summary>
    public sealed class WmiAssociationRecord
    {
        public WmiAssociationRecord(string antecedentDeviceId, string dependentDeviceId)
        {
            AntecedentDeviceId = antecedentDeviceId;
            DependentDeviceId = dependentDeviceId;
        }

        public string AntecedentDeviceId { get; }
        public string DependentDeviceId { get; }
    }
}
