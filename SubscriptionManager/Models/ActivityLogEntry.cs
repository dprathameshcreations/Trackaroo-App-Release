using System;
using System.Text.Json.Serialization;

namespace SubscriptionManager.Models
{
    public class ActivityLogEntry
    {
        public string Id { get; set; } = string.Empty;

        // FIXED: Firestore Timestamp is now a standard string
        [JsonPropertyName("timestamp")]
        public string Timestamp { get; set; } = string.Empty;

        [JsonPropertyName("userDisplayName")]
        public string UserDisplayName { get; set; } = string.Empty;

        [JsonPropertyName("action")]
        public string Action { get; set; } = string.Empty;

        [JsonIgnore]
        public string TimestampDisplay => DateTime.TryParse(Timestamp, out var dt)
            ? dt.ToLocalTime().ToString("g")
            : "Invalid date";
    }
}
