using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace SubscriptionManager.Models
{
    public class Team
    {
        public string Id { get; set; } = string.Empty;

        [JsonPropertyName("name")]
        public string Name { get; set; } = string.Empty;

        [JsonPropertyName("memberIds")]
        public List<string> MemberIds { get; set; } = new List<string>(); // FIXED: List<string>

        [JsonPropertyName("adminIds")]
        public List<string> AdminIds { get; set; } = new List<string>(); // FIXED: List<string>

        public Team()
        {
            Id = string.Empty;
            Name = string.Empty;
            MemberIds = new List<string>();
            AdminIds = new List<string>();
        }
    }
}
