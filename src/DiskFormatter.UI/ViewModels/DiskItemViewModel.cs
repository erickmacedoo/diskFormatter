using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Globalization;
using System.Linq;
using System.Windows.Input;
using DiskFormatter.Core.Entities;
using DiskFormatter.Core.Enums;
using DiskFormatter.Core.Models;
using DiskFormatter.Core.Validators;

namespace DiskFormatter.UI.ViewModels
{
    /// <summary>
    /// Representa um dispositivo físico na interface WPF, com suporte a expansão de múltiplas
    /// partições de dados, edição de rótulo e seleção de sistema de arquivos.
    /// </summary>
    public sealed class DiskItemViewModel : ViewModelBase
    {
        private const long Fat32WindowsLimitBytes = 32L * 1024 * 1024 * 1024;

        private string _currentLabel;
        private string _pendingLabel;
        private FileSystemType _selectedTargetFileSystem;
        private bool _isExpanded;
        private PartitionInfo? _selectedPartition;
        private string _labelValidationError = string.Empty;

        public DiskItemViewModel(StorageDevice device)
        {
            Device = device ?? throw new ArgumentNullException(nameof(device));
            DataPartitions = new ObservableCollection<PartitionInfo>(
                device.Partitions.Where(p => !p.IsSystemReserved));

            _selectedPartition = DataPartitions.FirstOrDefault(p => p.IsBootOrOsVolume)
                ?? DataPartitions.FirstOrDefault(p => !string.IsNullOrWhiteSpace(p.DriveLetter))
                ?? DataPartitions.FirstOrDefault();

            _currentLabel = _selectedPartition?.Label ?? device.CurrentLabel;
            _pendingLabel = _currentLabel;
            _selectedTargetFileSystem = ResolveDefaultTargetFileSystem(
                _selectedPartition?.FileSystem ?? device.PrimaryFileSystem);

            ToggleExpandCommand = new RelayCommand(_ => IsExpanded = !IsExpanded, _ => HasMultipleDataPartitions);
        }

        public StorageDevice Device { get; }
        public ObservableCollection<PartitionInfo> DataPartitions { get; }

        public bool HasMultipleDataPartitions => DataPartitions.Count > 1;
        public bool IsProtected => Device.IsProtected;
        public bool IsEditable => !Device.IsProtected;
        public bool HasMountedVolume =>
            !string.IsNullOrWhiteSpace(SelectedPartition?.DriveLetter) ||
            DataPartitions.Any(p => !string.IsNullOrWhiteSpace(p.DriveLetter));
        public bool CanEditLabel => !Device.IsProtected || HasMountedVolume;
        public bool CanApplyLabel => HasMountedVolume;
        public int DiskIndex => Device.DiskIndex;
        public string DiskPositionBadge => $"Disco #{Device.DiskIndex}";
        public string DevicePathTooltip => $"{Device.DeviceId} ({Device.InterfaceType})";

        public string ManufacturerModel => Device.ManufacturerModel;
        public string InterfaceType => Device.InterfaceType;
        public string TotalCapacityDisplay => FormatBytes(Device.TotalCapacityBytes);
        public string SystemReservedDisplay => FormatBytes(Device.SystemReservedBytes);
        public string ProtectionBadge => Device.IsProtected ? "Sistema / Protegido" : "Disponível";
        public string MaskedSerialDisplay => Device.MaskedSerial;

        public string CurrentFileSystemDisplay
        {
            get
            {
                FileSystemType fs = SelectedPartition?.FileSystem ?? Device.PrimaryFileSystem;
                return fs == FileSystemType.Unknown ? "N/D" : fs.ToString().ToUpperInvariant();
            }
        }

        public string DisplayLabel =>
            string.IsNullOrWhiteSpace(CurrentLabel) ? "(Sem rótulo)" : CurrentLabel;

        public string CurrentLabel
        {
            get => _currentLabel;
            set
            {
                if (SetProperty(ref _currentLabel, value))
                {
                    OnPropertyChanged(nameof(DisplayLabel));
                }
            }
        }

        public string PendingLabel
        {
            get => _pendingLabel;
            set
            {
                if (SetProperty(ref _pendingLabel, value))
                {
                    ValidatePendingLabel();
                }
            }
        }

        public string LabelValidationError
        {
            get => _labelValidationError;
            private set => SetProperty(ref _labelValidationError, value);
        }

        public FileSystemType SelectedTargetFileSystem
        {
            get => _selectedTargetFileSystem;
            set
            {
                if (SetProperty(ref _selectedTargetFileSystem, value))
                {
                    ValidatePendingLabel();
                    OnPropertyChanged(nameof(IsFat32SizeWarningVisible));
                }
            }
        }

        public PartitionInfo? SelectedPartition
        {
            get => _selectedPartition;
            set
            {
                if (SetProperty(ref _selectedPartition, value))
                {
                    if (value != null)
                    {
                        CurrentLabel = value.Label;
                        PendingLabel = value.Label;
                    }

                    OnPropertyChanged(nameof(PrimaryTargetVolume));
                    OnPropertyChanged(nameof(CurrentFileSystemDisplay));
                    OnPropertyChanged(nameof(IsFat32SizeWarningVisible));
                    OnPropertyChanged(nameof(HasMountedVolume));
                    OnPropertyChanged(nameof(CanEditLabel));
                    OnPropertyChanged(nameof(CanApplyLabel));
                }
            }
        }

        public bool IsExpanded
        {
            get => _isExpanded;
            set => SetProperty(ref _isExpanded, value);
        }

        public ICommand ToggleExpandCommand { get; }

        public IReadOnlyList<FileSystemType> AvailableTargetFileSystems { get; } = new[]
        {
            FileSystemType.Ntfs,
            FileSystemType.ExFat,
            FileSystemType.Fat32
        };

        public string PrimaryTargetVolume =>
            SelectedPartition?.DriveLetter
            ?? Device.Partitions.FirstOrDefault(p => !p.IsSystemReserved && !string.IsNullOrWhiteSpace(p.DriveLetter))?.DriveLetter
            ?? $"DISCO {Device.DiskIndex}";

        public bool IsFat32SizeWarningVisible
        {
            get
            {
                if (SelectedTargetFileSystem != FileSystemType.Fat32)
                {
                    return false;
                }

                long targetBytes = SelectedPartition?.TotalBytes > 0
                    ? SelectedPartition.TotalBytes
                    : Device.TotalCapacityBytes;

                return targetBytes > Fat32WindowsLimitBytes;
            }
        }

        public ValidationResult ValidatePendingLabel(bool allowEmpty = true)
        {
            ValidationResult validation = VolumeLabelValidator.Validate(
                PendingLabel,
                SelectedTargetFileSystem,
                allowEmpty);

            LabelValidationError = validation.IsValid ? string.Empty : (validation.ErrorMessage ?? string.Empty);
            return validation;
        }

        public static string FormatBytes(long bytes)
        {
            if (bytes <= 0)
            {
                return "0 B";
            }

            string[] units = { "B", "KB", "MB", "GB", "TB" };
            double size = bytes;
            int unitIndex = 0;

            while (size >= 1024 && unitIndex < units.Length - 1)
            {
                size /= 1024;
                unitIndex++;
            }

            return string.Format(CultureInfo.GetCultureInfo("pt-BR"), "{0:0.##} {1}", size, units[unitIndex]);
        }

        private static FileSystemType ResolveDefaultTargetFileSystem(FileSystemType current)
        {
            if (current == FileSystemType.Ntfs ||
                current == FileSystemType.ExFat ||
                current == FileSystemType.Fat32)
            {
                return current;
            }

            return FileSystemType.Ntfs;
        }
    }
}
