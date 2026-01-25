using System;
using System.Windows;
using SubscriptionManager.Utilities; // For AppSettingsManager
using Velopack;

namespace SubscriptionManager
{
    public class Program
    {
        [STAThread]
        public static void Main(string[] args)
        {
            try
            {
                // Velopack startup hook (for updating)
                VelopackApp.Build().Run();

                // --- CRITICAL FIX: Load settings BEFORE initializing the app ---
                AppSettingsManager.LoadSettings();

                var app = new App();
                app.InitializeComponent();
                app.Run();
            }
            catch (Exception ex)
            {
                MessageBox.Show("A critical error occurred during startup:\n\n" + ex.Message,
                    "Startup Error", MessageBoxButton.OK, MessageBoxImage.Error);
                Environment.Exit(1);
            }
        }
    }
}