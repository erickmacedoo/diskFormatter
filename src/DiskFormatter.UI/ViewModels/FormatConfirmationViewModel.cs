using System;
using DiskFormatter.Core.Entities;
using DiskFormatter.Core.Enums;
using DiskFormatter.Core.Validators;

namespace DiskFormatter.UI.ViewModels
{
    /// <summary>
    /// ViewModel do modal de confirmação dupla antes de qualquer formatação.
    /// </summary>
    public sealed class FormatConfirmationViewModel : ViewModelBase
    {
        private string _confirmationInput = string.Empty;

        public FormatConfirmationViewModel(
            StorageDevice device,
            string targetVolume,
            FileSystemType targetFileSystem,
            string targetLabel,
            FormatMode mode)
        {
            Device = device ?? throw new ArgumentNullException(nameof(device));
            TargetVolume = targetVolume;
            TargetFileSystem = targetFileSystem;
            TargetLabel = string.IsNullOrWhiteSpace(targetLabel) ? "(Sem rótulo)" : targetLabel.Trim();
            Mode = mode;
            ExpectedToken = DiskSafetyGuard.GetExpectedConfirmationToken(device, targetVolume);
        }

        public StorageDevice Device { get; }
        public string TargetVolume { get; }
        public FileSystemType TargetFileSystem { get; }
        public string TargetLabel { get; }
        public FormatMode Mode { get; }
        public string ExpectedToken { get; }

        public string DeviceSummary =>
            $"{Device.ManufacturerModel} ({DiskItemViewModel.FormatBytes(Device.TotalCapacityBytes)})";

        public string OperationSummary =>
            $"Volume: {TargetVolume} • Sistema de arquivos: {TargetFileSystem.ToString().ToUpperInvariant()} • Rótulo: {TargetLabel}";

        public string ModeSummary => Mode == FormatMode.Quick
            ? "Formatação Rápida (dados anteriores podem permanecer recuperáveis por software especializado)"
            : "Formatação Total (sobrescrita completa dos setores — recomendada pela LGPD para descarte seguro)";

        public string ConfirmationHint =>
            $"Para confirmar a exclusão irreversível dos dados, digite \"{ExpectedToken}\" (ou \"DISCO {Device.DiskIndex}\"):";

        public string ConfirmationInput
        {
            get => _confirmationInput;
            set
            {
                if (SetProperty(ref _confirmationInput, value))
                {
                    OnPropertyChanged(nameof(CanConfirm));
                }
            }
        }

        public bool CanConfirm
        {
            get
            {
                if (string.IsNullOrWhiteSpace(ConfirmationInput))
                {
                    return false;
                }

                string typed = ConfirmationInput.Trim();
                return string.Equals(typed, ExpectedToken, StringComparison.OrdinalIgnoreCase) ||
                       string.Equals(typed, $"DISCO {Device.DiskIndex}", StringComparison.OrdinalIgnoreCase);
            }
        }
    }
}
