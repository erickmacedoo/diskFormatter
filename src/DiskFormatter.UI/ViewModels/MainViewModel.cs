using System;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Input;
using DiskFormatter.Core.Enums;
using DiskFormatter.Core.Interfaces;
using DiskFormatter.Core.Models;
using DiskFormatter.Core.Validators;

namespace DiskFormatter.UI.ViewModels
{
    /// <summary>
    /// ViewModel principal da aplicação: coordena leitura WMI, submissão de rótulo,
    /// checkbox Formatação Rápida (marcada por padrão), confirmação dupla e auditoria LGPD.
    /// </summary>
    public sealed class MainViewModel : ViewModelBase, IDisposable
    {
        private readonly IDiskDiscoveryService _discoveryService;
        private readonly IElevatedDiskOperations _elevatedOperations;
        private readonly ILgpdAuditLogger _auditLogger;
        private readonly IDialogService? _dialogService;
        private readonly IDeviceChangeWatcher? _deviceWatcher;
        private readonly SynchronizationContext? _uiContext;

        private bool _isQuickFormat = true;
        private string _statusMessage = "Pronto. Modo somente leitura ativo.";
        private bool _isBusy;
        private bool _pendingAutoRefresh;
        private bool _disposed;

        public MainViewModel(
            IDiskDiscoveryService discoveryService,
            IElevatedDiskOperations elevatedOperations,
            ILgpdAuditLogger auditLogger,
            IDialogService? dialogService = null,
            IDeviceChangeWatcher? deviceWatcher = null)
        {
            _discoveryService = discoveryService ?? throw new ArgumentNullException(nameof(discoveryService));
            _elevatedOperations = elevatedOperations ?? throw new ArgumentNullException(nameof(elevatedOperations));
            _auditLogger = auditLogger ?? throw new ArgumentNullException(nameof(auditLogger));
            _dialogService = dialogService;
            _deviceWatcher = deviceWatcher;
            _uiContext = SynchronizationContext.Current;

            if (_deviceWatcher != null)
            {
                _deviceWatcher.DevicesChanged += OnDeviceWatcherChanged;
            }

            Devices = new ObservableCollection<DiskItemViewModel>();
            RefreshCommand = new RelayCommand(async _ => await LoadDevicesAsync().ConfigureAwait(true), _ => !IsBusy);
            ApplyLabelCommand = new RelayCommand(
                async param => await ApplyLabelAsync(param as DiskItemViewModel).ConfigureAwait(true),
                param => !IsBusy && param is DiskItemViewModel item && item.CanApplyLabel);
            FormatCommand = new RelayCommand(
                async param => await FormatDeviceAsync(param as DiskItemViewModel).ConfigureAwait(true),
                param => !IsBusy && param is DiskItemViewModel item && item.IsEditable);
            OpenLgpdLogsCommand = new RelayCommand(
                async _ => await OpenLgpdLogsAsync().ConfigureAwait(true),
                _ => !IsBusy);
            ClearLgpdLogsCommand = new RelayCommand(
                async _ => await ClearLogsAsync().ConfigureAwait(true),
                _ => !IsBusy);
        }

        public ObservableCollection<DiskItemViewModel> Devices { get; }

        /// <summary>
        /// Caixa de seleção "Formatação Rápida" iniciada marcada por padrão.
        /// Desmarcar executa Formatação Total (sobrescrita completa).
        /// </summary>
        public bool IsQuickFormat
        {
            get => _isQuickFormat;
            set
            {
                if (SetProperty(ref _isQuickFormat, value))
                {
                    OnPropertyChanged(nameof(LgpdSanitizationNotice));
                    OnPropertyChanged(nameof(SelectedFormatMode));
                }
            }
        }

        public FormatMode SelectedFormatMode => IsQuickFormat ? FormatMode.Quick : FormatMode.Full;

        public string LgpdSanitizationNotice => IsQuickFormat
            ? "Formatação Rápida: apaga apenas o índice dos arquivos e conclui bem mais rápido, porém os dados antigos ainda podem ser recuperados por programas específicos. Para apagar tudo de forma definitiva, desmarque esta caixa."
            : "Formatação Completa: apaga e sobrescreve todo o espaço do disco, levando mais tempo para concluir. Os arquivos antigos são removidos de forma definitiva e não podem ser recuperados.";

        public string StatusMessage
        {
            get => _statusMessage;
            private set => SetProperty(ref _statusMessage, value);
        }

        public bool IsBusy
        {
            get => _isBusy;
            private set => SetProperty(ref _isBusy, value);
        }

        public ICommand RefreshCommand { get; }
        public ICommand ApplyLabelCommand { get; }
        public ICommand FormatCommand { get; }
        public ICommand OpenLgpdLogsCommand { get; }
        public ICommand ClearLgpdLogsCommand { get; }

        public void StartDeviceMonitoring()
        {
            if (!_disposed)
            {
                _deviceWatcher?.Start();
            }
        }

        public async Task LoadDevicesAsync(bool isAutoRefresh = false)
        {
            if (IsBusy)
            {
                _pendingAutoRefresh = true;
                return;
            }

            IsBusy = true;
            try
            {
                Devices.Clear();
                var list = await _discoveryService.GetConnectedDevicesAsync().ConfigureAwait(true);
                foreach (var device in list
                    .OrderByDescending(d => d.ContainsOperatingSystem)
                    .ThenBy(d => d.DiskIndex))
                {
                    Devices.Add(new DiskItemViewModel(device));
                }

                if (Devices.Count == 0)
                {
                    StatusMessage = "Nenhum dispositivo físico detectado.";
                }
                else
                {
                    StatusMessage = isAutoRefresh
                        ? $"Lista atualizada automaticamente: {Devices.Count} dispositivo(s) conectado(s)."
                        : $"{Devices.Count} dispositivo(s) de armazenamento detectado(s) em modo somente leitura.";
                }
            }
            catch (Exception ex)
            {
                StatusMessage = $"Falha ao consultar dispositivos WMI: {ex.Message}";
            }
            finally
            {
                IsBusy = false;
                if (_pendingAutoRefresh && !_disposed)
                {
                    _pendingAutoRefresh = false;
                    await LoadDevicesAsync(isAutoRefresh: true).ConfigureAwait(true);
                }
            }
        }

        public async Task ApplyLabelAsync(DiskItemViewModel? item)
        {
            if (item == null)
            {
                return;
            }

            ValidationResult safety = DiskSafetyGuard.ValidateLabelMutable(item.Device, item.PrimaryTargetVolume);
            if (!safety.IsValid)
            {
                StatusMessage = safety.ErrorMessage!;
                return;
            }

            ValidationResult labelValidation = VolumeLabelValidator.Validate(
                item.PendingLabel,
                item.SelectedPartition?.FileSystem ?? item.Device.PrimaryFileSystem,
                allowEmpty: true);

            if (!labelValidation.IsValid)
            {
                item.ValidatePendingLabel();
                StatusMessage = labelValidation.ErrorMessage!;
                return;
            }

            IsBusy = true;
            try
            {
                var request = new RenameLabelRequest(
                    item.Device.DiskIndex,
                    item.PrimaryTargetVolume,
                    item.PendingLabel?.Trim() ?? string.Empty);

                OperationResult result = await _elevatedOperations
                    .RenameLabelAsync(item.Device, request)
                    .ConfigureAwait(true);

                if (result.IsSuccess)
                {
                    item.CurrentLabel = request.NewLabel;
                    item.PendingLabel = request.NewLabel;
                }

                StatusMessage = result.Message;
            }
            finally
            {
                IsBusy = false;
                if (_pendingAutoRefresh && !_disposed)
                {
                    _pendingAutoRefresh = false;
                    await LoadDevicesAsync(isAutoRefresh: true).ConfigureAwait(true);
                }
            }
        }

        public async Task FormatDeviceAsync(DiskItemViewModel? item)
        {
            if (item == null)
            {
                return;
            }

            ValidationResult safety = DiskSafetyGuard.ValidateDeviceMutable(item.Device, item.PrimaryTargetVolume);
            if (!safety.IsValid)
            {
                StatusMessage = safety.ErrorMessage!;
                return;
            }

            ValidationResult labelValidation = item.ValidatePendingLabel(allowEmpty: true);
            if (!labelValidation.IsValid)
            {
                StatusMessage = labelValidation.ErrorMessage!;
                return;
            }

            var confirmationVm = new FormatConfirmationViewModel(
                item.Device,
                item.PrimaryTargetVolume,
                item.SelectedTargetFileSystem,
                item.PendingLabel,
                SelectedFormatMode);

            if (_dialogService == null || !_dialogService.ShowFormatConfirmation(confirmationVm))
            {
                StatusMessage = "Formatação cancelada pelo usuário.";
                return;
            }

            IsBusy = true;
            try
            {
                var request = new FormatRequest(
                    item.Device.DiskIndex,
                    item.PrimaryTargetVolume,
                    item.SelectedTargetFileSystem,
                    item.PendingLabel?.Trim() ?? string.Empty,
                    SelectedFormatMode,
                    confirmationVm.ConfirmationInput);

                OperationResult result = await _elevatedOperations
                    .FormatVolumeAsync(item.Device, request)
                    .ConfigureAwait(true);

                StatusMessage = result.Message;
                if (result.IsSuccess)
                {
                    await LoadDevicesAsync().ConfigureAwait(true);
                }
            }
            finally
            {
                IsBusy = false;
                if (_pendingAutoRefresh && !_disposed)
                {
                    _pendingAutoRefresh = false;
                    await LoadDevicesAsync(isAutoRefresh: true).ConfigureAwait(true);
                }
            }
        }

        private async Task OpenLgpdLogsAsync()
        {
            if (_dialogService == null)
            {
                return;
            }

            var vm = new LgpdLogsViewModel(_auditLogger);
            await vm.LoadAsync().ConfigureAwait(true);
            await _dialogService.ShowLgpdLogsAsync(vm).ConfigureAwait(true);
        }

        private async Task ClearLogsAsync()
        {
            IsBusy = true;
            try
            {
                await _auditLogger.ClearAllLogsAsync().ConfigureAwait(true);
                StatusMessage = "Histórico local de auditoria LGPD removido permanentemente.";
            }
            finally
            {
                IsBusy = false;
            }
        }

        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            if (_deviceWatcher != null)
            {
                _deviceWatcher.DevicesChanged -= OnDeviceWatcherChanged;
                _deviceWatcher.StopMonitoring();
                _deviceWatcher.Dispose();
            }
        }

        private void OnDeviceWatcherChanged(object? sender, EventArgs e)
        {
            if (_disposed)
            {
                return;
            }

            if (_uiContext != null)
            {
                _uiContext.Post(_ => _ = HandleExternalDeviceChangeAsync(), null);
            }
            else
            {
                _ = HandleExternalDeviceChangeAsync();
            }
        }

        private async Task HandleExternalDeviceChangeAsync()
        {
            if (_disposed)
            {
                return;
            }

            if (IsBusy)
            {
                _pendingAutoRefresh = true;
                return;
            }

            await LoadDevicesAsync(isAutoRefresh: true).ConfigureAwait(true);
        }
    }
}
