using SubscriptionManager.Models;
using SubscriptionManager.Utilities;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading.Tasks;

namespace SubscriptionManager
{
    public partial class FirebaseAuthRestClient
    {
        private readonly string _apiKey;
        private readonly HttpClient _httpClient;
        private const string BaseFunctionsUrl = "https://api-kl7d2hn5ba-uc.a.run.app";

        public string? IdToken { get; private set; }
        public string? RefreshToken { get; private set; }
        public string? LocalId { get; private set; }
        public string? Email { get; private set; }

        public FirebaseAuthRestClient(string apiKey)
        {
            _apiKey = apiKey;
            _httpClient = new HttpClient();
        }

        private async Task<T?> CallFunctionAsync<T>(string endpoint, object? payload = null, bool requireAuth = true)
        {
            string functionUrl = $"{BaseFunctionsUrl}/{endpoint}";
            var requestData = new { data = payload ?? new object() };
            var content = new StringContent(JsonSerializer.Serialize(requestData), Encoding.UTF8, "application/json");

            _httpClient.DefaultRequestHeaders.Authorization = null;
            if (requireAuth)
            {
                if (string.IsNullOrEmpty(IdToken)) await RefreshAccessToken();
                if (string.IsNullOrEmpty(IdToken)) throw new Exception("User is not authenticated. Please log in again.");
                _httpClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", IdToken);
            }

            var response = await _httpClient.PostAsync(functionUrl, content);
            var responseContent = await response.Content.ReadAsStringAsync();

            if (!response.IsSuccessStatusCode)
            {
                throw new Exception(ExtractFirebaseErrorMessage(responseContent));
            }

            if (string.IsNullOrWhiteSpace(responseContent))
            {
                if (default(T) != null) // Check if T is a non-nullable type
                {
                    throw new Exception($"The server returned an empty response for an operation that expected a '{typeof(T).Name}' result.");
                }
                return default; // Return null for nullable types
            }

            using var doc = JsonDocument.Parse(responseContent);
            var root = doc.RootElement;

            if (root.TryGetProperty("result", out var resultEl))
            {
                if (typeof(T) == typeof(string) && resultEl.ValueKind == JsonValueKind.String)
                {
                    return (T?)(object?)resultEl.GetString();
                }

                var resultJson = resultEl.GetRawText();
                return JsonSerializer.Deserialize<T>(resultJson, new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
            }

            throw new Exception($"The server response was not in the expected format. Details: {responseContent}");
        }

        #region Direct Firebase Auth Methods
        public async Task<bool> SignInWithEmailPassword(string email, string password)
        {
            // ✅ FIX 1: Explicitly clear the Authorization header.
            // This prevents "Request had invalid authentication credentials" errors (Session Expired)
            // caused by sending an old/different Bearer token to the Identity Toolkit API.
            _httpClient.DefaultRequestHeaders.Authorization = null;

            var requestBody = new { email, password, returnSecureToken = true };
            var jsonBody = JsonSerializer.Serialize(requestBody);
            var content = new StringContent(jsonBody, Encoding.UTF8, "application/json");

            var response = await _httpClient.PostAsync(
                $"https://identitytoolkit.googleapis.com/v1/accounts:signInWithPassword?key={_apiKey}",
                content);
            var responseContent = await response.Content.ReadAsStringAsync();

            System.Diagnostics.Debug.WriteLine($"[DEBUG] Firebase response: {responseContent}");

            if (response.IsSuccessStatusCode)
            {
                try
                {
                    var authResponse = JsonSerializer.Deserialize<FirebaseAuthResponse>(responseContent);
                    IdToken = authResponse?.IdToken;
                    RefreshToken = authResponse?.RefreshToken;
                    LocalId = authResponse?.LocalId;
                    Email = authResponse?.Email;
                    return authResponse != null;
                }
                catch (Exception ex)
                {
                    // Log the raw response for debugging.
                    System.Diagnostics.Debug.WriteLine($"[DEBUG] JSON parsing error: {ex.Message}");
                    throw new Exception($"Failed to parse authentication response from Firebase.\nRaw response: {responseContent}");
                }
            }
            else
            {
                // Use the extractor to get a friendly message (e.g., "Incorrect password")
                string errorMessage = ExtractFirebaseErrorMessage(responseContent);
                throw new Exception(errorMessage);
            }
        }


        public async Task<bool> SendPasswordResetEmailAsync(string email)
        {
            // ✅ FIX: Clear header here too
            _httpClient.DefaultRequestHeaders.Authorization = null;

            var requestBody = new { requestType = "PASSWORD_RESET", email };
            var jsonBody = JsonSerializer.Serialize(requestBody);
            var content = new StringContent(jsonBody, Encoding.UTF8, "application/json");
            var response = await _httpClient.PostAsync($"https://identitytoolkit.googleapis.com/v1/accounts:sendOobCode?key={_apiKey}", content);
            if (!response.IsSuccessStatusCode)
            {
                var errorContent = await response.Content.ReadAsStringAsync();
                throw new Exception(ExtractFirebaseErrorMessage(errorContent));
            }
            return true;
        }

        public async Task ChangePasswordAsync(string newPassword)
        {
            if (string.IsNullOrEmpty(IdToken)) throw new Exception("User is not authenticated. Please log in again.");

            // ✅ FIX: Clear header here too (Identity Toolkit doesn't use the header for this call usually, but safer to clear)
            _httpClient.DefaultRequestHeaders.Authorization = null;

            var requestBody = new { idToken = IdToken, password = newPassword, returnSecureToken = true };
            var jsonBody = JsonSerializer.Serialize(requestBody);
            var content = new StringContent(jsonBody, Encoding.UTF8, "application/json");
            var response = await _httpClient.PostAsync($"https://identitytoolkit.googleapis.com/v1/accounts:update?key={_apiKey}", content);
            var responseContent = await response.Content.ReadAsStringAsync();
            if (!response.IsSuccessStatusCode) { throw new Exception(ExtractFirebaseErrorMessage(responseContent)); }
        }

        public async Task RefreshAccessToken()
        {
            if (string.IsNullOrEmpty(RefreshToken)) return;

            // ✅ FIX: Clear header for token refresh
            _httpClient.DefaultRequestHeaders.Authorization = null;

            var requestBody = new { grant_type = "refresh_token", refresh_token = RefreshToken };
            var jsonBody = JsonSerializer.Serialize(requestBody);
            var content = new StringContent(jsonBody, Encoding.UTF8, "application/json");
            var response = await _httpClient.PostAsync($"https://securetoken.googleapis.com/v1/token?key={_apiKey}", content);
            var responseContent = await response.Content.ReadAsStringAsync();
            if (response.IsSuccessStatusCode)
            {
                var refreshResponse = JsonSerializer.Deserialize<FirebaseRefreshResponse>(responseContent);
                if (refreshResponse is null) throw new Exception("Failed to parse token refresh response.");
                IdToken = refreshResponse.IdToken;
                RefreshToken = refreshResponse.RefreshToken;
            }
            else
            {
                SignOut();
                throw new Exception("Session expired. Please log in again.");
            }
        }

        public void SignOut()
        {
            IdToken = null;
            RefreshToken = null;
            LocalId = null;
            Email = null;
            // ✅ FIX: Ensure header is cleared on sign out
            _httpClient.DefaultRequestHeaders.Authorization = null;
        }
        #endregion

        #region Cloud Function API Calls
        public async Task SignUpAndCreateProfile(string email, string password, string displayName, string phoneNumber)
        {
            string functionUrl = $"{BaseFunctionsUrl}/auth/signUpAndCreateProfile";
            var payload = new { email, password, displayName, phoneNumber };
            var requestData = new { data = payload };
            var content = new StringContent(JsonSerializer.Serialize(requestData), Encoding.UTF8, "application/json");

            // Note: Cloud Functions might use the header if present, but this is a public endpoint.
            // CallFunctionAsync handles the header logic (clearing it then setting it if required),
            // but we are using PostAsync manually here for specific error handling maybe?
            // Actually CallFunctionAsync is NOT used here, so we should clear headers manually.
            _httpClient.DefaultRequestHeaders.Authorization = null;

            var response = await _httpClient.PostAsync(functionUrl, content);

            if (!response.IsSuccessStatusCode)
            {
                var errorContent = await response.Content.ReadAsStringAsync();
                // This uses the extractor, so SignUp errors will also be friendly now
                throw new Exception(ExtractFirebaseErrorMessage(errorContent));
            }

            await SignInWithEmailPassword(email, password);
        }

        public async Task<UserDataPayload?> GetUserData() => await CallFunctionAsync<UserDataPayload?>("users/getUserData");
        public async Task UpdateUserProfile(string displayName, string phoneNumber) => await CallFunctionAsync<object>("users/updateUserProfile", new { displayName, phoneNumber });
        public async Task DeleteAccountAndCleanup() => await CallFunctionAsync<object>("users/deleteAccountAndCleanup");

        public async Task<Team?> CreateTeam(string name) => await CallFunctionAsync<Team?>("teams/create", new { name });

        // ✅ ADDED: Missing DeleteTeam method
        public async Task DeleteTeam(string teamId) => await CallFunctionAsync<object>("teams/delete", new { teamId });

        public async Task<Team?> JoinTeam(string inviteCode) => await CallFunctionAsync<Team?>("teams/join", new { inviteCode });
        public async Task<List<TeamMemberViewModel>?> GetTeamMembers(string teamId) => await CallFunctionAsync<List<TeamMemberViewModel>?>("teams/getMembers", new { teamId });
        public async Task UpdateUserRole(string teamId, string targetUserId, bool isAdmin) => await CallFunctionAsync<object>("teams/updateUserRole", new { teamId, targetUserId, isAdmin });
        public async Task RemoveUserFromTeam(string teamId, string targetUserId) => await CallFunctionAsync<object>("teams/removeUser", new { teamId, targetUserId });
        public async Task<List<ActivityLogEntry>?> GetActivityLog(string teamId) => await CallFunctionAsync<List<ActivityLogEntry>?>("teams/getActivityLog", new { teamId });

        public async Task<List<Subscription>?> GetSubscriptions(string teamId) => await CallFunctionAsync<List<Subscription>?>("subscriptions/get", new { teamId });

        public async Task<Subscription> SaveSubscription(string teamId, SubscriptionDto subscriptionDto) => (await CallFunctionAsync<Subscription>("subscriptions/save", new { teamId, subscription = subscriptionDto }))!;

        public async Task DeleteSubscription(string teamId, string subscriptionId) => await CallFunctionAsync<object>("subscriptions/delete", new { teamId, subscriptionId });

        public async Task<string?> GetCategorySuggestion(string subscriptionName)
        {
            var payload = new { name = subscriptionName };
            // Reuse the generic caller to keep headers and error handling consistent
            return await CallFunctionAsync<string>("subscriptions/getCategorySuggestion", payload);
        }


        public async Task<EmailSettings?> GetEmailSettings(string teamId) => await CallFunctionAsync<EmailSettings?>("email/getSettings", new { teamId });
        public async Task SaveEmailSettings(string teamId, EmailSettings settings) => await CallFunctionAsync<object>("email/saveSettings", new { teamId, settings });
        public async Task<List<string>?> GetEmailRecipients(string teamId) => await CallFunctionAsync<List<string>?>("email/getRecipients", new { teamId });
        public async Task AddEmailRecipient(string teamId, string email) => await CallFunctionAsync<object>("email/addRecipient", new { teamId, email });
        public async Task RemoveEmailRecipient(string teamId, string email) => await CallFunctionAsync<object>("email/removeRecipient", new { teamId, email });
        public async Task SendNotificationEmail(string teamId, string subject, string body) => await CallFunctionAsync<object>("email/sendNotification", new { teamId, subject, body });

        public async Task RemoveUser(string teamId, string targetUserId)
        {
            await CallFunctionAsync<object>("teams/removeUser", new { teamId, targetUserId });
        }
        #endregion
        #region Admin Utilities

        public async Task<bool> VerifyAdminAsync()
        {
            if (string.IsNullOrEmpty(IdToken))
            {
                throw new Exception("User is not authenticated. Please log in again.");
            }

            try
            {
                var request = new HttpRequestMessage(HttpMethod.Get, $"{BaseFunctionsUrl}/admin/verify");

                // Clear headers first to be safe, then add specific one
                _httpClient.DefaultRequestHeaders.Authorization = null;
                request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", IdToken);

                var response = await _httpClient.SendAsync(request);
                var responseContent = await response.Content.ReadAsStringAsync();

                if (response.IsSuccessStatusCode)
                {
                    Debug.WriteLine("[DEBUG] Admin verification success: " + responseContent);
                    return true;
                }
                else
                {
                    Debug.WriteLine("[DEBUG] Admin verification failed: " + responseContent);
                    return false;
                }
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"[DEBUG] Exception during admin verification: {ex.Message}");
                return false;
            }
        }

        #endregion

        #region Error Handling
        // ✅ UPDATED: Robust error extractor with friendly message mapping
        private string ExtractFirebaseErrorMessage(string content)
        {
            try
            {
                // 1. Try parsing FunctionErrorPayload (from Cloud Functions)
                try
                {
                    var functionError = JsonSerializer.Deserialize<FunctionErrorPayload>(content);
                    if (!string.IsNullOrWhiteSpace(functionError?.Error))
                    {
                        return MapToFriendlyMessage(functionError.Error);
                    }
                }
                catch { /* Ignore and try next format */ }

                // 2. Try parsing FirebaseErrorResponse (from Identity Toolkit REST API)
                try
                {
                    var authError = JsonSerializer.Deserialize<FirebaseErrorResponse>(content);
                    string? message = authError?.Error?.Message;
                    if (!string.IsNullOrWhiteSpace(message))
                    {
                        return MapToFriendlyMessage(message);
                    }
                }
                catch { /* Ignore and try next format */ }

                // 3. Try parsing generic JSON error structure
                using (JsonDocument doc = JsonDocument.Parse(content))
                {
                    if (doc.RootElement.ValueKind == JsonValueKind.Object)
                    {
                        if (doc.RootElement.TryGetProperty("error", out JsonElement errorElement))
                        {
                            if (errorElement.ValueKind == JsonValueKind.Object && errorElement.TryGetProperty("message", out JsonElement messageElement))
                            {
                                return MapToFriendlyMessage(messageElement.GetString());
                            }
                            else if (errorElement.ValueKind == JsonValueKind.String)
                            {
                                return MapToFriendlyMessage(errorElement.GetString());
                            }
                        }
                    }
                }

                return "An unknown error occurred. Please try again.";
            }
            catch
            {
                // Fallback for non-JSON or weird responses
                return "An unexpected error occurred connecting to the server.";
            }
        }

        // ✅ NEW: Helper to map technical codes to user-friendly text
        private string MapToFriendlyMessage(string? technicalMessage)
        {
            if (string.IsNullOrEmpty(technicalMessage)) return "An unknown error occurred.";

            string msg = technicalMessage.Trim();

            // Specific Google API Infrastructure errors
            // This fixes the "Session Expired" error when re-verifying password
            if (msg.Contains("Request had invalid authentication credentials")) return "Your session has expired. Please log in again.";
            if (msg.Contains("UNAUTHENTICATED")) return "Your session has expired. Please log in again.";

            // Standard Firebase Auth Error Codes
            if (msg.Contains("EMAIL_NOT_FOUND")) return "No account found with this email address.";
            if (msg.Contains("INVALID_PASSWORD")) return "Incorrect password. Please try again.";
            if (msg.Contains("MISSING_PASSWORD")) return "Please enter your password.";
            if (msg.Contains("USER_DISABLED")) return "This account has been disabled. Contact support.";
            if (msg.Contains("EMAIL_EXISTS")) return "An account with this email already exists.";
            if (msg.Contains("TOO_MANY_ATTEMPTS_TRY_LATER")) return "Too many failed login attempts. Please wait a while and try again.";
            if (msg.Contains("INVALID_EMAIL")) return "The email address is invalid.";
            if (msg.Contains("WEAK_PASSWORD")) return "Password should be at least 6 characters.";
            if (msg.Contains("OPERATION_NOT_ALLOWED")) return "Login is currently disabled.";
            if (msg.Contains("EXPIRED_OOB_CODE")) return "The reset link has expired. Please request a new one.";
            if (msg.Contains("INVALID_OOB_CODE")) return "The reset link is invalid.";

            // Clean up standard error prefixes if no map found
            if (msg.StartsWith("Error: ")) return msg.Substring(7);

            // Clean up underscores if it's a raw code
            if (msg.Contains("_")) return msg.Replace("_", " ").ToLower();

            return msg;
        }
        #endregion
    }

    #region Supporting Records
    public record FirebaseAuthResponse([property: JsonPropertyName("idToken")] string IdToken, [property: JsonPropertyName("refreshToken")] string RefreshToken, [property: JsonPropertyName("localId")] string LocalId, [property: JsonPropertyName("email")] string Email);
    public record FirebaseRefreshResponse([property: JsonPropertyName("id_token")] string IdToken, [property: JsonPropertyName("refresh_token")] string RefreshToken);
    public record FirebaseErrorResponse([property: JsonPropertyName("error")] FirebaseErrorDetail Error);
    public record FirebaseErrorDetail([property: JsonPropertyName("message")] string Message);
    public record FunctionErrorPayload([property: JsonPropertyName("error")] string Error);
    public class UserDataPayload
    {
        public UserProfile UserProfile { get; set; } = new();
        public List<Team> Teams { get; set; } = new();
    }

    #endregion
}