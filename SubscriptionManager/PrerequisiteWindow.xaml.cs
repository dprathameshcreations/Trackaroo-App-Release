using System.Diagnostics;
using System.Windows;
using System.Windows.Navigation;

namespace SubscriptionManager
{
    public partial class PrerequisiteWindow : Window
    {
        public PrerequisiteWindow()
        {
            InitializeComponent();
        }

        private void Hyperlink_RequestNavigate(object sender, RequestNavigateEventArgs e)
        {
            // Use Process.Start to open the URL in the user's default browser.
            // This is safer than using the URL directly.
            Process.Start(new ProcessStartInfo(e.Uri.AbsoluteUri) { UseShellExecute = true });
            e.Handled = true;
        }

        private void CloseButton_Click(object sender, RoutedEventArgs e)
        {
            Application.Current.Shutdown();
        }
    }
}
