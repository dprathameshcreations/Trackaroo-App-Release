using System;
using System.Globalization;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Markup;
using SubscriptionManager.Converters;

namespace SubscriptionManager
{
    public partial class App : Application
    {
        protected override void OnStartup(StartupEventArgs e)
        {
            // --- CURRENCY FIX: Set the culture for the entire application ---
            var cultureInfo = new CultureInfo("en-IN");
            Thread.CurrentThread.CurrentCulture = cultureInfo;
            Thread.CurrentThread.CurrentUICulture = cultureInfo;
            FrameworkElement.LanguageProperty.OverrideMetadata(
                typeof(FrameworkElement),
                new FrameworkPropertyMetadata(XmlLanguage.GetLanguage(cultureInfo.IetfLanguageTag))
            );
            base.OnStartup(e);

            var mainWindow = new MainWindow();
            if (e.Args.Contains("-background"))
                mainWindow.StartInBackground();
            else
                mainWindow.Show();
        }
    }
}