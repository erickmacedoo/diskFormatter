using System.Threading.Tasks;

namespace DiskFormatter.UI.ViewModels
{
    /// <summary>
    /// Abstração para abertura de diálogos modais mantendo ViewModels desacoplados e testáveis.
    /// </summary>
    public interface IDialogService
    {
        bool ShowFormatConfirmation(FormatConfirmationViewModel viewModel);
        Task ShowLgpdLogsAsync(LgpdLogsViewModel viewModel);
    }
}
