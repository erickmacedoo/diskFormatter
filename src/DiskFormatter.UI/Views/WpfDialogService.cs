using System.Threading.Tasks;
using System.Windows;
using DiskFormatter.UI.ViewModels;

namespace DiskFormatter.UI.Views
{
    /// <summary>
    /// Implementação WPF do serviço de diálogos modais.
    /// </summary>
    public sealed class WpfDialogService : IDialogService
    {
        public bool ShowFormatConfirmation(FormatConfirmationViewModel viewModel)
        {
            var dialog = new FormatConfirmationDialog
            {
                DataContext = viewModel,
                Owner = Application.Current?.MainWindow
            };

            return dialog.ShowDialog() == true;
        }

        public Task ShowLgpdLogsAsync(LgpdLogsViewModel viewModel)
        {
            var dialog = new LgpdLogsDialog
            {
                DataContext = viewModel,
                Owner = Application.Current?.MainWindow
            };

            dialog.ShowDialog();
            return Task.CompletedTask;
        }
    }
}
