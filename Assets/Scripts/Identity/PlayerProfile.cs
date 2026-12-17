#nullable enable
using System;
using System.Collections.Generic;

namespace Freekick.Identity
{
    /// <summary>
    /// Модель облікового запису гравця у системі Freekick.
    /// Зберігає ідентифікатори, хешовані автентифікаційні дані та параметри MFA.
    /// </summary>
    public sealed class PlayerProfile
    {
        public string Id { get; set; } = Guid.NewGuid().ToString();
        public string Email { get; set; } = string.Empty;
        public string Nickname { get; set; } = string.Empty;
        public string PasswordHash { get; set; } = string.Empty;
        public string PasswordSalt { get; set; } = string.Empty;
        public int PasswordIterations { get; set; } = 120_000;
        public string ActiveCharacterId { get; set; } = "default_hero_01";
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

        // Багатофакторна автентифікація (опційна TOTP 2FA + одноразові резервні коди)
        public bool IsMfaEnabled { get; set; }
        public string TotpSecret { get; set; } = string.Empty;
        public string BackupCodesSalt { get; set; } = string.Empty;
        public List<string> BackupCodeHashes { get; set; } = new List<string>();

        // Захист від перебору пароля (Rate Limiting / Lockout)
        public int FailedLoginAttempts { get; set; }
        public DateTime? LockoutUntilUtc { get; set; }
    }
}
