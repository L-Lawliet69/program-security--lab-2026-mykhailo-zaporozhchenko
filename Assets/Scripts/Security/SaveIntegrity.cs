#nullable enable
using System;
using System.Security.Cryptography;
using System.Text;

namespace Freekick.Security
{
    /// <summary>
    /// Забезпечує контроль цілісності локальних файлів збережень (accounts.json / save.json)
    /// за допомогою криптографічного підпису HMAC-SHA256.
    /// </summary>
    public sealed class SaveIntegrity
    {
        private readonly byte[] _hmacKey;

        public SaveIntegrity(byte[] hmacKey)
        {
            if (hmacKey == null || hmacKey.Length < 16)
            {
                throw new ArgumentException("Ключ HMAC-SHA256 має містити щонайменше 16 байтів.", nameof(hmacKey));
            }

            _hmacKey = (byte[])hmacKey.Clone();
        }

        public SaveIntegrity(string keySeed)
        {
            if (string.IsNullOrWhiteSpace(keySeed))
            {
                throw new ArgumentException("Ключ HMAC не може бути порожнім.", nameof(keySeed));
            }

            using var sha256 = SHA256.Create();
            _hmacKey = sha256.ComputeHash(Encoding.UTF8.GetBytes(keySeed));
        }

        /// <summary>
        /// Обчислює HMAC-SHA256 підпис у форматі Base64 для текстового вмісту збереження.
        /// </summary>
        public string ComputeSignature(string payload)
        {
            byte[] data = Encoding.UTF8.GetBytes(payload ?? string.Empty);
            using var hmac = new HMACSHA256(_hmacKey);
            byte[] mac = hmac.ComputeHash(data);
            return Convert.ToBase64String(mac);
        }

        /// <summary>
        /// Перевіряє підпис цілісності у константному часі.
        /// </summary>
        public bool VerifySignature(string payload, string signatureBase64)
        {
            if (string.IsNullOrWhiteSpace(signatureBase64))
            {
                return false;
            }

            try
            {
                byte[] expected = Convert.FromBase64String(ComputeSignature(payload));
                byte[] actual = Convert.FromBase64String(signatureBase64);
                return expected.Length == actual.Length &&
                       CryptographicOperations.FixedTimeEquals(expected, actual);
            }
            catch (FormatException)
            {
                return false;
            }
        }
    }
}
