#nullable enable
using System;
using System.Security.Cryptography;

namespace Freekick.Security
{
    /// <summary>
    /// Криптографічно стійкий генератор випадкових даних (CSPRNG).
    /// Використовується для генерації солей, токенів сесій, секретів TOTP та резервних кодів.
    /// </summary>
    public static class CryptoRandom
    {
        /// <summary>
        /// Генерує масив криптографічно випадкових байтів заданої довжини.
        /// </summary>
        public static byte[] GenerateBytes(int length)
        {
            if (length <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(length), "Довжина має бути додатним числом.");
            }

            byte[] buffer = new byte[length];
            RandomNumberGenerator.Fill(buffer);
            return buffer;
        }

        /// <summary>
        /// Генерує криптографічно випадковий токен у форматі Base64URL (без символів '+', '/', '=').
        /// </summary>
        public static string GenerateToken(int byteLength = 32)
        {
            byte[] bytes = GenerateBytes(byteLength);
            return Convert.ToBase64String(bytes)
                .Replace('+', '-')
                .Replace('/', '_')
                .TrimEnd('=');
        }

        /// <summary>
        /// Рівноймовірне криптографічне жеребкування першого удару (true / false).
        /// </summary>
        public static bool CoinToss()
        {
            return RandomNumberGenerator.GetInt32(0, 2) == 0;
        }
    }
}
