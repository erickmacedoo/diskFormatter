using System;
using System.Collections.ObjectModel;
using System.Globalization;
using System.Threading.Tasks;
using System.Windows.Input;
using DiskFormatter.Core.Interfaces;
using DiskFormatter.Core.Models;

namespace DiskFormatter.UI.ViewModels
{
    /// <summary>
    /// ViewModel do visualizador de logs locais anonimizados e exclusão pelo titular (LGPD Art. 18).
    /// </summary>
    public sealed class LgpdLogsViewModel : ViewModelBase
    {
        private readonly ILgpdAuditLogger _auditLogger;
        private string _statusText = string.Empty;

        public LgpdLogsViewModel(ILgpdAuditLogger auditLogger)
        {
            _auditLogger = auditLogger ?? throw new ArgumentNullException(nameof(auditLogger));
            Entries = new ObservableCollection<LgpdLogRowViewModel>();
            ClearLogsCommand = new RelayCommand(async _ => await ClearAsync().ConfigureAwait(true));
        }

        public ObservableCollection<LgpdLogRowViewModel> Entries { get; }

        public string StatusText
        {
            get => _statusText;
            private set => SetProperty(ref _statusText, value);
        }

        public ICommand ClearLogsCommand { get; }

        public async Task LoadAsync()
        {
            Entries.Clear();
            var items = await _auditLogger.GetEntriesAsync().ConfigureAwait(true);
            for (int i = items.Count - 1; i >= 0; i--)
            {
                Entries.Add(new LgpdLogRowViewModel(items[i]));
            }

            StatusText = Entries.Count == 0
                ? "Nenhum registro local armazenado."
                : $"{Entries.Count} registro(s) locais anonimizados (sem dados pessoais ou serial bruto).";
        }

        private async Task ClearAsync()
        {
            await _auditLogger.ClearAllLogsAsync().ConfigureAwait(true);
            Entries.Clear();
            StatusText = "Histórico local removido permanentemente conforme solicitação do titular (LGPD).";
        }
    }

    public sealed class LgpdLogRowViewModel
    {
        public LgpdLogRowViewModel(LgpdAuditEntry entry)
        {
            TimestampDisplay = entry.TimestampUtc.ToLocalTime().ToString("dd/MM/yyyy HH:mm:ss", CultureInfo.GetCultureInfo("pt-BR"));
            ActionDisplay = entry.Action.ToString();
            MaskedDeviceId = entry.MaskedDeviceId;
            FileSystemDisplay = entry.TargetFileSystem.ToString().ToUpperInvariant();
            OutcomeDisplay = entry.Success ? "Sucesso" : $"Falha ({entry.SanitizedErrorCode ?? "ERRO"})";
        }

        public string TimestampDisplay { get; }
        public string ActionDisplay { get; }
        public string MaskedDeviceId { get; }
        public string FileSystemDisplay { get; }
        public string OutcomeDisplay { get; }
    }
}
