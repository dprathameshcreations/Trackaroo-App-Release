using System.Text.Json.Serialization;

namespace SubscriptionManager.Models
{
    public class EmailSettings
    {
        [JsonPropertyName("smtpServer")]
        public string SmtpServer { get; set; } = string.Empty;

        [JsonPropertyName("smtpPort")]
        public int SmtpPort { get; set; }

        [JsonPropertyName("username")]
        public string Username { get; set; } = string.Empty;

        [JsonPropertyName("password")]
        public string Password { get; set; } = string.Empty;

        [JsonPropertyName("fromAddress")]
        public string FromAddress { get; set; } = string.Empty;
    }
}
