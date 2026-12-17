#nullable enable
using System;
using Freekick.Security;

namespace Freekick.Identity
{
    /// <summary>
    /// Стан активного автентифікованого сеансу користувача у пам'яті клієнта.
    /// </summary>
    public sealed class AuthSession
    {
        public string SessionId { get; }
        public string UserId { get; }
        public string Nickname { get; }
        public string Email { get; }
        public DateTime IssuedAtUtc { get; }
        public DateTime ExpiresAtUtc { get; private set; }
        public bool IsRevoked { get; private set; }

        public AuthSession(
            string userId,
            string nickname,
            string email,
            TimeSpan? lifetime = null,
            DateTime? utcNow = null)
        {
            DateTime now = utcNow ?? DateTime.UtcNow;
            SessionId = CryptoRandom.GenerateToken(32);
            UserId = userId;
            Nickname = nickname;
            Email = email;
            IssuedAtUtc = now;
            ExpiresAtUtc = now.Add(lifetime ?? TimeSpan.FromHours(24));
            IsRevoked = false;
        }

        /// <summary>
        /// Перевіряє, чи дійсна сесія на заданий момент часу.
        /// </summary>
        public bool IsValid(DateTime? utcNow = null)
        {
            DateTime now = utcNow ?? DateTime.UtcNow;
            return !IsRevoked && now < ExpiresAtUtc;
        }

        /// <summary>
        /// Оновлює термін дії сесії при активній взаємодії користувача (sliding expiration).
        /// </summary>
        public void Touch(TimeSpan? extension = null, DateTime? utcNow = null)
        {
            if (IsRevoked)
            {
                return;
            }

            DateTime now = utcNow ?? DateTime.UtcNow;
            if (now < ExpiresAtUtc)
            {
                ExpiresAtUtc = now.Add(extension ?? TimeSpan.FromHours(24));
            }
        }

        /// <summary>
        /// Примусово завершує сесію під час виходу користувача.
        /// </summary>
        public void Invalidate()
        {
            IsRevoked = true;
        }
    }
}
