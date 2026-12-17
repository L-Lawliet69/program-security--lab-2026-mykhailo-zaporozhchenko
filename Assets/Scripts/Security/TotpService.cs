#nullable enable
using System;
using System.Collections.Generic;
using System.Security.Cryptography;
using System.Text;

namespace Freekick.Security
{
    /// <summary>
    /// Реалізація багатофакторної автентифікації за стандартом TOTP (RFC 6238)
    /// із підтримкою 6-значних одноразових кодів та резервних кодів відновлення.
    /// </summary>
    public static class TotpService
    {
        private const string Base32Alphabet = "ABCDEFGHIJKLMNOPQRSTUVWXYZ234567";
        public const int DefaultStepSeconds = 30;
        public const int DefaultDigits = 6;
        public const int DefaultSecretBytes = 20;

        /// <summary>
        /// Генерує новий 160-бітний секрет TOTP у кодуванні Base32.
        /// </summary>
        public static string GenerateSecret(int byteLength = DefaultSecretBytes)
        {
            return Base32Encode(CryptoRandom.GenerateBytes(byteLength));
        }

        /// <summary>
        /// Формує URI формату otpauth:// для додавання у додаток-автентифікатор (Google Authenticator, Aegis тощо).
        /// </summary>
        public static string BuildProvisioningUri(string accountLabel, string secretBase32, string issuer = "Freekick")
        {
            string escapedIssuer = Uri.EscapeDataString(issuer);
            string escapedLabel = Uri.EscapeDataString($"{issuer}:{accountLabel}");
            return $"otpauth://totp/{escapedLabel}?secret={secretBase32}&issuer={escapedIssuer}&algorithm=SHA1&digits={DefaultDigits}&period={DefaultStepSeconds}";
        }

        /// <summary>
        /// Генерує поточний 6-значний TOTP-код для заданого моменту UTC.
        /// </summary>
        public static string GenerateCode(string secretBase32, DateTimeOffset? utcNow = null, int stepOffset = 0)
        {
            byte[] key = Base32Decode(secretBase32);
            long unixSeconds = (utcNow ?? DateTimeOffset.UtcNow).ToUnixTimeSeconds();
            long counter = (unixSeconds / DefaultStepSeconds) + stepOffset;

            byte[] counterBytes = BitConverter.GetBytes(counter);
            if (BitConverter.IsLittleEndian)
            {
                Array.Reverse(counterBytes);
            }

            using var hmac = new HMACSHA1(key);
            byte[] hash = hmac.ComputeHash(counterBytes);

            int offset = hash[^1] & 0x0F;
            int binaryCode =
                ((hash[offset] & 0x7F) << 24) |
                ((hash[offset + 1] & 0xFF) << 16) |
                ((hash[offset + 2] & 0xFF) << 8) |
                (hash[offset + 3] & 0xFF);

            int otp = binaryCode % 1_000_000;
            return otp.ToString("D6");
        }

        /// <summary>
        /// Перевіряє 6-значний TOTP-код з допуском розсинхронізації годинника (±1 часовий слот).
        /// </summary>
        public static bool VerifyCode(string secretBase32, string code, DateTimeOffset? utcNow = null, int allowedDriftSteps = 1)
        {
            if (string.IsNullOrWhiteSpace(secretBase32) || string.IsNullOrWhiteSpace(code))
            {
                return false;
            }

            string normalized = code.Trim();
            if (normalized.Length != DefaultDigits)
            {
                return false;
            }

            byte[] inputBytes = Encoding.ASCII.GetBytes(normalized);
            bool matched = false;

            try
            {
                for (int offset = -allowedDriftSteps; offset <= allowedDriftSteps; offset++)
                {
                    string expected = GenerateCode(secretBase32, utcNow, offset);
                    byte[] expectedBytes = Encoding.ASCII.GetBytes(expected);
                    if (CryptographicOperations.FixedTimeEquals(inputBytes, expectedBytes))
                    {
                        matched = true;
                    }
                }
            }
            catch (FormatException)
            {
                return false;
            }

            return matched;
        }

        /// <summary>
        /// Генерує набір одноразових резервних кодів відновлення у форматі XXXX-XXXX.
        /// </summary>
        public static List<string> GenerateBackupCodes(int count = 8)
        {
            const string chars = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";
            var codes = new List<string>(count);
            Span<char> buf = stackalloc char[9];

            for (int i = 0; i < count; i++)
            {
                for (int j = 0; j < 9; j++)
                {
                    if (j == 4)
                    {
                        buf[j] = '-';
                    }
                    else
                    {
                        buf[j] = chars[RandomNumberGenerator.GetInt32(chars.Length)];
                    }
                }
                codes.Add(new string(buf));
            }

            return codes;
        }

        public static string Base32Encode(byte[] data)
        {
            if (data.Length == 0)
            {
                return string.Empty;
            }

            var sb = new StringBuilder((data.Length * 8 + 4) / 5);
            int buffer = data[0];
            int next = 1;
            int bitsLeft = 8;

            while (bitsLeft > 0 || next < data.Length)
            {
                if (bitsLeft < 5)
                {
                    if (next < data.Length)
                    {
                        buffer <<= 8;
                        buffer |= data[next++] & 0xFF;
                        bitsLeft += 8;
                    }
                    else
                    {
                        int pad = 5 - bitsLeft;
                        buffer <<= pad;
                        bitsLeft += pad;
                    }
                }

                int index = (buffer >> (bitsLeft - 5)) & 0x1F;
                bitsLeft -= 5;
                sb.Append(Base32Alphabet[index]);
            }

            return sb.ToString();
        }

        public static byte[] Base32Decode(string base32)
        {
            if (string.IsNullOrWhiteSpace(base32))
            {
                return Array.Empty<byte>();
            }

            string clean = base32.Trim().TrimEnd('=').Replace(" ", string.Empty).ToUpperInvariant();
            var output = new List<byte>(clean.Length * 5 / 8);
            int buffer = 0;
            int bitsLeft = 0;

            foreach (char c in clean)
            {
                int val = Base32Alphabet.IndexOf(c);
                if (val < 0)
                {
                    throw new FormatException($"Некоректний символ Base32: '{c}'.");
                }

                buffer <<= 5;
                buffer |= val & 0x1F;
                bitsLeft += 5;

                if (bitsLeft >= 8)
                {
                    output.Add((byte)((buffer >> (bitsLeft - 8)) & 0xFF));
                    bitsLeft -= 8;
                }
            }

            return output.ToArray();
        }
    }
}
