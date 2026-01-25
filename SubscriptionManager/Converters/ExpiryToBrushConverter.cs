using System;
using System.Globalization;
using System.Windows;
using System.Windows.Data;
using System.Windows.Media;

namespace SubscriptionManager.Converters
{
    public class ExpiryToBrushConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            // The 'value' is now the ExpiryDate string from the Subscription model
            if (value is string dateString)
            {
                // We need to parse the string back into a DateTime object
                if (DateTime.TryParse(dateString, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out DateTime expiryDate))
                {
                    double days = (expiryDate.Date - DateTime.Now.Date).TotalDays;

                    if (days < 0)
                    {
                        // Expired - Use the ErrorBrush (Red)
                        return (Brush)Application.Current.FindResource("ErrorBrush");
                    }
                    if (days <= 30) // Changed from 7 to 30 to match dashboard logic
                    {
                        // Expiring Soon - Use the WarningBrush (Yellow/Orange)
                        return (Brush)Application.Current.FindResource("WarningBrush");
                    }
                }
            }
            // Active and not expiring soon - Use the SuccessBrush (Green)
            return (Brush)Application.Current.FindResource("SuccessBrush");
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        {
            throw new NotImplementedException();
        }
    }
}