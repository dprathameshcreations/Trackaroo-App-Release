using System;
using System.Text.Json.Serialization;

namespace SubscriptionManager.Models
{
    public class Subscription
    {
        public string Id { get; set; } = string.Empty;

        [JsonIgnore]
        public bool IsExpired => ExpiryDateTime < DateTime.Now;

        [JsonPropertyName("name")]
        public string Name { get; set; } = string.Empty;

        [JsonPropertyName("category")]
        public string Category { get; set; } = string.Empty;

        [JsonPropertyName("expiryDate")]
        public string ExpiryDate { get; set; } = string.Empty;

        [JsonPropertyName("cost")]
        public double Cost { get; set; }

        [JsonPropertyName("billingCycle")]
        public string BillingCycle { get; set; } = "Monthly";

        [JsonPropertyName("monthlyCost")]
        public double MonthlyCost
        {
            get
            {
                // FIXED: Compute monthly cost based on billing cycle
                return BillingCycle == "Yearly" ? Cost / 12 : Cost;
            }
            set { } // Not used, but for serialization
        }

        [JsonPropertyName("currency")]
        public string Currency { get; set; } = "INR";

        [JsonPropertyName("notes")]
        public string Notes { get; set; } = string.Empty;

        // UI-only and computed properties (NEVER sent to backend)
        [JsonIgnore]
        public DateTime ExpiryDateUI
        {
            get => DateTime.TryParse(ExpiryDate, out var dt) ? dt.ToLocalTime().Date : DateTime.MinValue;
            set => ExpiryDate = value.ToUniversalTime().ToString("o");
        }

        [JsonIgnore]
        public DateTime ExpiryDateTime => DateTime.TryParse(ExpiryDate, out var dt) ? dt.ToLocalTime() : DateTime.MinValue;

        [JsonIgnore]
        public string CostDisplaySuffix => "per " + (BillingCycle == "Yearly" ? "year" : "month");
    }

    // --- STRICT DTO for API calls (only these fields are sent to backend) ---
    public class SubscriptionDto
    {
        [JsonPropertyName("id")]
        public string Id { get; set; } = string.Empty;

        [JsonPropertyName("name")]
        public string Name { get; set; } = string.Empty;

        [JsonPropertyName("category")]
        public string Category { get; set; } = "Other";

        [JsonPropertyName("expiryDate")]
        public string ExpiryDate { get; set; } = string.Empty;

        [JsonPropertyName("cost")]
        public double Cost { get; set; }

        [JsonPropertyName("billingCycle")]
        public string BillingCycle { get; set; } = "Monthly";

        [JsonPropertyName("currency")]
        public string Currency { get; set; } = "INR";

        [JsonPropertyName("notes")]
        public string Notes { get; set; } = string.Empty;
    }

    public record UserSettings(string? RememberedLogin);
}
