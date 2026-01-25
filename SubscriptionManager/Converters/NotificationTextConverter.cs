using System;
using System.Globalization;
using System.Windows.Data;

namespace SubscriptionManager.Converters
{
    public class NotificationTextConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            // This converter now correctly handles the NotificationItem record
            if (value is MainWindow.NotificationItem item)
            {
                if (item.Days < 0)
                {
                    return $"{item.Name} expired {Math.Abs(item.Days)} days ago.";
                }
                if (item.Days == 0)
                {
                    return $"{item.Name} expires today!";
                }
                return $"{item.Name} expires in {item.Days} days.";
            }
            return string.Empty;
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        {
            throw new NotImplementedException();
        }
    }
}
