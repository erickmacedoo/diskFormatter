using System.Windows;

namespace DiskFormatter.UI.Views
{
    public partial class FormatConfirmationDialog : Window
    {
        public FormatConfirmationDialog()
        {
            InitializeComponent();
        }

        private void ConfirmButton_Click(object sender, RoutedEventArgs e)
        {
            DialogResult = true;
            Close();
        }
    }
}
