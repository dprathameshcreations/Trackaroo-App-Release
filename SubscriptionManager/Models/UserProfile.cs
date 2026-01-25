using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace SubscriptionManager.Models
{
    public class UserProfile
    {
        [JsonPropertyName("displayName")]
        public string? DisplayName { get; set; }

        [JsonPropertyName("phoneNumber")]
        public string? PhoneNumber { get; set; }

        [JsonPropertyName("teamIds")]
        public List<string> TeamIds { get; set; } = new List<string>(); // FIXED: List<string>

        [JsonPropertyName("email")]
        public string? Email { get; set; }
    }
}