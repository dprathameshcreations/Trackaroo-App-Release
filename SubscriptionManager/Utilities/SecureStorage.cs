// --- All other files (Models, Utilities) are unchanged from what you provided ---
// --- SecureStorage.cs ---
namespace SubscriptionManager.Utilities
{
    using System;
    using System.Security.Cryptography;
    using System.Text;

    public static class SecureStorage
    {
        private static readonly byte[] s_entropy = { 1, 22, 37, 41, 59, 68, 73, 86, 99, 101, 112, 127, 13, 14, 15, 16 };

        public static string EncryptString(string plainText)
        {
            if (string.IsNullOrWhiteSpace(plainText)) return string.Empty;
            byte[] plainTextBytes = Encoding.UTF8.GetBytes(plainText);
            byte[] encryptedBytes = ProtectedData.Protect(plainTextBytes, s_entropy, DataProtectionScope.CurrentUser);
            return Convert.ToBase64String(encryptedBytes);
        }

        public static string DecryptString(string encryptedText)
        {
            if (string.IsNullOrWhiteSpace(encryptedText)) return string.Empty;
            try
            {
                byte[] encryptedBytes = Convert.FromBase64String(encryptedText);
                byte[] decryptedBytes = ProtectedData.Unprotect(encryptedBytes, s_entropy, DataProtectionScope.CurrentUser);
                return Encoding.UTF8.GetString(decryptedBytes);
            }
            catch (Exception) { return string.Empty; }
        }
    }
}