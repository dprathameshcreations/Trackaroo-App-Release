namespace SubscriptionManager.Utilities
{
    /// <summary>
    /// Represents user-specific notification preferences, stored locally.
    /// </summary>
    public class NotificationSettings
    {
        public int NotificationIntervalMinutes { get; set; } = 60;
        public int NotificationVisibilitySeconds { get; set; } = 10;
        public int SnoozeDurationMinutes { get; set; } = 15;
        public int EmailReminderDays { get; set; } = 14;
        public int EmailReminderFrequencyDays { get; set; } = 7;
        public bool EnableEmailNotifications { get; set; } = false;
        public bool EmailOnUpdate { get; set; } = false;
        public bool EmailOnDelete { get; set; } = false;
        public bool EmailReminderOn { get; set; } = false;
    }
}
