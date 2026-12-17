#nullable enable
using System;
using System.Security.Cryptography;
using System.Text;

namespace Freekick.Security
{
    /// <summary>
    /// Сервіс криптографічного хешування паролів (PBKDF2-HMAC-SHA256 з індивідуальною сіллю)
    /// та порівняння хешів у константному часі для захисту від атак за часом.
    /// </summary>
    public static class PasswordHasher
    {
        public const int DefaultSaltBytes = 16;
        public const int DefaultHashBytes = 32;
        public const int DefaultIterations = 120_000;

        /// <summary>
        /// Генерує індивідуальну криптографічно випадкову сіль у Base64.
        /// </summary>
        public static string GenerateSalt(int sizeBytes = DefaultSaltBytes)
        {
            return Convert.ToBase64String(CryptoRandom.GenerateBytes(sizeBytes));
        }

        /// <summary>
        /// Обчислює PBKDF2-HMAC-SHA256 хеш пароля з переданою сіллю.
        /// </summary>
        public static string HashPassword(string password, string saltBase64, int iterations = DefaultIterations)
        {
            if (string.IsNullOrEmpty(password))
            {
                throw new ArgumentException("Пароль не може бути порожнім.", nameof(password));
            }
            if (string.IsNullOrWhiteSpace(saltBase64))
            {
                throw new ArgumentException("Сіль не може бути порожньою.", nameof(saltBase64));
            }
            if (iterations < 100_000)
            {
                throw new ArgumentOutOfRangeException(nameof(iterations), "Кількість ітерацій PBKDF2 має бути >= 100 000.");
            }

            byte[] salt = Convert.FromBase64String(saltBase64);
            byte[] passwordBytes = Encoding.UTF8.GetBytes(password);

            try
            {
                using var pbkdf2 = new Rfc2898DeriveBytes(passwordBytes, salt, iterations, HashAlgorithmName.SHA256);
                byte[] hash = pbkdf2.GetBytes(DefaultHashBytes);
                return Convert.ToBase64String(hash);
            }
            finally
            {
                CryptographicOperations.ZeroMemory(passwordBytes);
            }
        }

        /// <summary>
        /// Перевіряє відповідність пароля збереженому хешу у константному часі.
        /// </summary>
        public static bool VerifyPassword(
            string password,
            string storedHashBase64,
            string saltBase64,
            int iterations = DefaultIterations)
        {
            if (string.IsNullOrEmpty(password) ||
                string.IsNullOrWhiteSpace(storedHashBase64) ||
                string.IsNullOrWhiteSpace(saltBase64) ||
                iterations < 100_000)
            {
                return false;
            }

            try
            {
                string computedHashBase64 = HashPassword(password, saltBase64, iterations);
                byte[] computedBytes = Convert.FromBase64String(computedHashBase64);
                byte[] storedBytes = Convert.FromBase64String(storedHashBase64);

                return computedBytes.Length == storedBytes.Length &&
                       CryptographicOperations.FixedTimeEquals(computedBytes, storedBytes);
            }
            catch (FormatException)
            {
                return false;
            }
        }

        /// <summary>
        /// Обчислює SHA-256 хеш для високоеентропійних одноразових резервних кодів відновлення.
        /// </summary>
        public static string HashRecoveryCode(string code, string saltBase64)
        {
            byte[] salt = Convert.FromBase64String(saltBase64);
            byte[] codeBytes = Encoding.UTF8.GetBytes(code.Trim().ToUpperInvariant());
            byte[] combined = new byte[salt.Length + codeBytes.Length];
            Buffer.BlockCopy(salt, 0, combined, 0, salt.Length);
            Buffer.BlockCopy(codeBytes, 0, combined, salt.Length, codeBytes.Length);

            using var sha256 = SHA256.Create();
            byte[] digest = sha256.ComputeHash(combined);
            return Convert.ToBase64String(digest);
        }

        /// <summary>
        /// Перевіряє резервний код у константному часі.
        /// </summary>
        public static bool VerifyRecoveryCode(string code, string storedHashBase64, string saltBase64)
        {
            if (string.IsNullOrWhiteSpace(code) || string.IsNullOrWhiteSpace(storedHashBase64))
            {
                return false;
            }

            try
            {
                byte[] computed = Convert.FromBase64String(HashRecoveryCode(code, saltBase64));
                byte[] stored = Convert.FromBase64String(storedHashBase64);
                return computed.Length == stored.Length &&
                       CryptographicOperations.FixedTimeEquals(computed, stored);
            }
            catch (FormatException)
            {
                return false;
            }
        }
    }
}
