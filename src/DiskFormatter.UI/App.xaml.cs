using System.Windows;
using DiskFormatter.Infrastructure.Logging;
using DiskFormatter.Infrastructure.Security;
using DiskFormatter.Infrastructure.Storage;
using DiskFormatter.UI.ViewModels;
using DiskFormatter.UI.Views;

namespace DiskFormatter.UI
{
    /// <summary>
    /// Ponto de entrada da aplicação WPF executada com privilégio padrão (asInvoker).
    /// </summary>
    public partial class App : Application
    {
        protected override void OnStartup(StartupEventArgs e)
        {
            base.OnStartup(e);

            var auditLogger = new LocalLgpdAuditLogger();
            var discoveryService = new WmiDiskDiscoveryService();
            var elevatedOperations = new UacElevatedDiskOperations(auditLogger);
            var dialogService = new WpfDialogService();
            var deviceWatcher = new WmiDeviceChangeWatcher();

            var mainViewModel = new MainViewModel(
                discoveryService,
                elevatedOperations,
                auditLogger,
                dialogService,
                deviceWatcher);

            var mainWindow = new MainWindow
            {
                DataContext = mainViewModel
            };

            mainWindow.Show();
        }
    }
}
