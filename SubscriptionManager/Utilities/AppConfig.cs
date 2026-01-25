using System;
using System.IO;
using System.Reflection;
using System.Text.Json;

namespace SubscriptionManager.Utilities
{
    /// <summary>
    /// Represents the application's configuration loaded from appsettings.json.
    /// </summary>
    public class AppConfig
    {
        public static class ApiConfig
        {
            public const string ApiBaseUrl = "https://us-central1-trackarooapp-e62ef.cloudfunctions.net/api";
        }
        public FirebaseSettings Firebase { get; set; } = new FirebaseSettings();
        public GeminiApiSettings GeminiApi { get; set; } = new GeminiApiSettings();
        public DeveloperSettings Developer { get; set; } = new DeveloperSettings();
        public string ApiBaseUrl { get; set; } = string.Empty;
        public class FirebaseSettings
        {
            public string ApiKey { get; set; } = string.Empty;
            public string ProjectId { get; set; } = string.Empty;
        }
        public class GeminiApiSettings
        {
            public string ApiKey { get; set; } = string.Empty;
        }
        public class DeveloperSettings
        {
            public string DeveloperEmail { get; set; } = string.Empty;
        }
    }

    /// <summary>
    /// Manages loading and accessing application settings from an embedded resource.
    /// </summary>
    public static class AppSettingsManager
    {
        public static AppConfig? Config { get; private set; }

        /// <summary>
        /// Loads settings from the embedded appsettings.json resource file.
        /// This method should be called once at application startup.
        /// </summary>
        public static void LoadSettings()
        {
            try
            {
                var assembly = Assembly.GetExecutingAssembly();
                var resourceName = "SubscriptionManager.appsettings.json";
                using (Stream? stream = assembly.GetManifestResourceStream(resourceName))
                {
                    if (stream == null)
                        throw new FileNotFoundException($"The embedded resource '{resourceName}' was not found. Ensure the Build Action is set to 'Embedded resource'.");
                    using (StreamReader reader = new StreamReader(stream))
                    {
                        string json = reader.ReadToEnd();
                        Config = JsonSerializer.Deserialize<AppConfig>(json); // PATCHED LINE
                    }
                }
                if (Config == null ||
                    string.IsNullOrWhiteSpace(Config.Firebase.ApiKey) ||
                    string.IsNullOrWhiteSpace(Config.Firebase.ProjectId))
                {
                    throw new InvalidOperationException("Firebase API Key or Project ID is missing from the embedded appsettings.json. Please check the configuration file.");
                }
            }
            catch (JsonException ex)
            {
                throw new InvalidOperationException($"Error parsing the embedded appsettings.json. Please ensure it is a valid JSON file. Details: {ex.Message}");
            }
        }
    }
}