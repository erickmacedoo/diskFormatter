using System.Windows;
using DiskFormatter.UI.ViewModels;

namespace DiskFormatter.UI.Views
{
    /// <summary>
    /// Janela principal da aplicação DiskFormatter.
    /// </summary>
    public partial class MainWindow : Window
    {
        public MainWindow()
        {
            InitializeComponent();
            Loaded += async (_, _) =>
            {
                if (DataContext is MainViewModel vm)
                {
                    await vm.LoadDevicesAsync().ConfigureAwait(true);
                    vm.StartDeviceMonitoring();
                }
            };
            Closed += (_, _) =>
            {
                if (DataContext is MainViewModel vm)
                {
                    vm.Dispose();
                }
            };
        }
    }
}
