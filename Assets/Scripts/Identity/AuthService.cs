#nullable enable
using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using Freekick.Security;

namespace Freekick.Identity
{
    /// <summary>
    /// Сервіс ідентифікації, автентифікації (пароль + опційна TOTP 2FA) та управління сесіями у Freekick.
    /// </summary>
    public sealed class AuthService
    {
        public const int MaxFailedAttempts = 5;
        public static readonly TimeSpan LockoutDuration = TimeSpan.FromMinutes(1);
        public static readonly TimeSpan DefaultSessionLifetime = TimeSpan.FromHours(24);

        private static readonly Regex NicknameRegex = new Regex("^[a-zA-Z0-9_-]{3,20}$", RegexOptions.Compiled);
        private static readonly Regex EmailRegex = new Regex(@"^[^@\s]+@[^@\s]+\.[^@\s]+$", RegexOptions.Compiled);

        private readonly ISaveStorage _storage;
        private readonly Func<DateTime> _utcNowProvider;

        public AuthSession? CurrentSession { get; private set; }
        public bool IsAuthenticated => CurrentSession != null && CurrentSession.IsValid(_utcNowProvider());

        public AuthService(ISaveStorage storage, Func<DateTime>? utcNowProvider = null)
        {
            _storage = storage ?? throw new ArgumentNullException(nameof(storage));
            _utcNowProvider = utcNowProvider ?? (() => DateTime.UtcNow);
        }

        /// <summary>
        /// Реєструє нового гравця з унікальними (без урахування регістру) email та нікнеймом.
        /// </summary>
        public AuthResult Register(string email, string nickname, string password)
        {
            string normalizedEmail = (email ?? string.Empty).Trim().ToLowerInvariant();
            string trimmedNickname = (nickname ?? string.Empty).Trim();
            string normalizedNickname = trimmedNickname.ToLowerInvariant();

            if (!EmailRegex.IsMatch(normalizedEmail))
            {
                return AuthResult.Fail(AuthStatus.ValidationError, "Некоректний формат електронної пошти.");
            }

            if (!NicknameRegex.IsMatch(trimmedNickname))
            {
                return AuthResult.Fail(
                    AuthStatus.ValidationError,
                    "Нікнейм має містити 3–20 символів (лише латинські літери, цифри, '_' або '-').");
            }

            if (string.IsNullOrEmpty(password) || password.Length < 8)
            {
                return AuthResult.Fail(AuthStatus.ValidationError, "Пароль має містити щонайменше 8 символів.");
            }

            if (_storage.ExistsEmail(normalizedEmail))
            {
                return AuthResult.Fail(AuthStatus.ValidationError, "Обліковий запис із такою поштою вже існує.");
            }

            if (_storage.ExistsNickname(normalizedNickname))
            {
                return AuthResult.Fail(AuthStatus.ValidationError, "Цей нікнейм уже зайнятий.");
            }

            string salt = PasswordHasher.GenerateSalt();
            string hash = PasswordHasher.HashPassword(password, salt, PasswordHasher.DefaultIterations);

            var profile = new PlayerProfile
            {
                Email = normalizedEmail,
                Nickname = trimmedNickname,
                PasswordHash = hash,
                PasswordSalt = salt,
                PasswordIterations = PasswordHasher.DefaultIterations,
                CreatedAt = _utcNowProvider()
            };

            _storage.SaveProfile(profile);
            return AuthResult.Ok(profile, message: "Реєстрація успішна.");
        }

        /// <summary>
        /// Виконує вхід за нікнеймом або email, паролем і (за потреби) другим фактором TOTP / резервним кодом.
        /// </summary>
        public AuthResult Login(string login, string password, string? mfaCode = null)
        {
            if (string.IsNullOrWhiteSpace(login) || string.IsNullOrEmpty(password))
            {
                return AuthResult.Fail(AuthStatus.ValidationError, "Введіть логін (email або нікнейм) і пароль.");
            }

            string normalizedLogin = login.Trim().ToLowerInvariant();
            PlayerProfile? profile = _storage.FindByLogin(normalizedLogin);
            if (profile == null)
            {
                return AuthResult.Fail(AuthStatus.InvalidCredentials, "Невірний логін або пароль.");
            }

            DateTime now = _utcNowProvider();
            if (profile.LockoutUntilUtc.HasValue && profile.LockoutUntilUtc.Value > now)
            {
                return AuthResult.Fail(
                    AuthStatus.AccountLocked,
                    "Обліковий запис тимчасово заблоковано через перевищення кількості невдалих спроб входу.");
            }

            if (!PasswordHasher.VerifyPassword(password, profile.PasswordHash, profile.PasswordSalt, profile.PasswordIterations))
            {
                RegisterFailedAttempt(profile, now);
                return AuthResult.Fail(AuthStatus.InvalidCredentials, "Невірний логін або пароль.");
            }

            if (profile.IsMfaEnabled)
            {
                if (string.IsNullOrWhiteSpace(mfaCode))
                {
                    return AuthResult.Fail(
                        AuthStatus.RequiresMfa,
                        "Потрібен 6-значний код TOTP з автентифікатора або резервний код відновлення.");
                }

                if (!VerifySecondFactor(profile, mfaCode, now))
                {
                    RegisterFailedAttempt(profile, now);
                    return AuthResult.Fail(AuthStatus.InvalidMfaCode, "Невірний код двофакторної автентифікації.");
                }
            }

            profile.FailedLoginAttempts = 0;
            profile.LockoutUntilUtc = null;
            _storage.SaveProfile(profile);

            CurrentSession?.Invalidate();
            CurrentSession = new AuthSession(profile.Id, profile.Nickname, profile.Email, DefaultSessionLifetime, now);
            return AuthResult.Ok(profile, CurrentSession, "Вхід виконано успішно.");
        }

        /// <summary>
        /// Починає налаштування TOTP 2FA для поточного автентифікованого користувача.
        /// </summary>
        public MfaSetupInfo BeginMfaSetup()
        {
            PlayerProfile profile = RequireAuthenticatedProfile();
            string secret = TotpService.GenerateSecret();
            string uri = TotpService.BuildProvisioningUri(profile.Nickname, secret);
            List<string> backupCodes = TotpService.GenerateBackupCodes();
            return new MfaSetupInfo(secret, uri, backupCodes);
        }

        /// <summary>
        /// Активує TOTP 2FA після підтвердження валідним 6-значним кодом та зберігає хеші резервних кодів.
        /// </summary>
        public AuthResult ConfirmEnableMfa(MfaSetupInfo setupInfo, string totpCode)
        {
            PlayerProfile profile = RequireAuthenticatedProfile();

            if (!TotpService.VerifyCode(setupInfo.SecretBase32, totpCode, _utcNowProvider()))
            {
                return AuthResult.Fail(AuthStatus.InvalidMfaCode, "Код підтвердження TOTP недійсний.");
            }

            string backupSalt = PasswordHasher.GenerateSalt();
            var hashedBackupCodes = new List<string>(setupInfo.BackupCodes.Count);
            foreach (string code in setupInfo.BackupCodes)
            {
                hashedBackupCodes.Add(PasswordHasher.HashRecoveryCode(code, backupSalt));
            }

            profile.IsMfaEnabled = true;
            profile.TotpSecret = setupInfo.SecretBase32;
            profile.BackupCodesSalt = backupSalt;
            profile.BackupCodeHashes = hashedBackupCodes;
            _storage.SaveProfile(profile);

            return AuthResult.Ok(profile, CurrentSession, "Двофакторну автентифікацію (TOTP) активовано.");
        }

        /// <summary>
        /// Вимикає 2FA після повторної перевірки пароля та чинного коду MFA.
        /// </summary>
        public AuthResult DisableMfa(string currentPassword, string mfaCode)
        {
            PlayerProfile profile = RequireAuthenticatedProfile();

            if (!PasswordHasher.VerifyPassword(currentPassword, profile.PasswordHash, profile.PasswordSalt, profile.PasswordIterations))
            {
                return AuthResult.Fail(AuthStatus.InvalidCredentials, "Невірний поточний пароль.");
            }

            if (profile.IsMfaEnabled && !VerifySecondFactor(profile, mfaCode, _utcNowProvider()))
            {
                return AuthResult.Fail(AuthStatus.InvalidMfaCode, "Невірний код MFA.");
            }

            profile.IsMfaEnabled = false;
            profile.TotpSecret = string.Empty;
            profile.BackupCodesSalt = string.Empty;
            profile.BackupCodeHashes.Clear();
            _storage.SaveProfile(profile);

            return AuthResult.Ok(profile, CurrentSession, "Двофакторну автентифікацію вимкнено.");
        }

        /// <summary>
        /// Змінює пароль поточного користувача після перевірки старого пароля (та MFA, якщо увімкнено).
        /// </summary>
        public AuthResult ChangePassword(string currentPassword, string newPassword, string? mfaCode = null)
        {
            PlayerProfile profile = RequireAuthenticatedProfile();

            if (!PasswordHasher.VerifyPassword(currentPassword, profile.PasswordHash, profile.PasswordSalt, profile.PasswordIterations))
            {
                return AuthResult.Fail(AuthStatus.InvalidCredentials, "Невірний поточний пароль.");
            }

            if (string.IsNullOrEmpty(newPassword) || newPassword.Length < 8)
            {
                return AuthResult.Fail(AuthStatus.ValidationError, "Новий пароль має містити щонайменше 8 символів.");
            }

            if (profile.IsMfaEnabled && (string.IsNullOrWhiteSpace(mfaCode) || !VerifySecondFactor(profile, mfaCode, _utcNowProvider())))
            {
                return AuthResult.Fail(AuthStatus.InvalidMfaCode, "Для зміни пароля потрібен дійсний код MFA.");
            }

            string newSalt = PasswordHasher.GenerateSalt();
            profile.PasswordSalt = newSalt;
            profile.PasswordHash = PasswordHasher.HashPassword(newPassword, newSalt, PasswordHasher.DefaultIterations);
            profile.PasswordIterations = PasswordHasher.DefaultIterations;
            _storage.SaveProfile(profile);

            return AuthResult.Ok(profile, CurrentSession, "Пароль успішно змінено.");
        }

        /// <summary>
        /// Повертає профіль поточного автентифікованого користувача або null, якщо сесія неактивна.
        /// </summary>
        public PlayerProfile? GetCurrentProfile()
        {
            if (!IsAuthenticated || CurrentSession == null)
            {
                return null;
            }

            return _storage.FindById(CurrentSession.UserId);
        }

        /// <summary>
        /// Завершує активний сеанс користувача та очищує стан авторизації у пам'яті.
        /// </summary>
        public void Logout()
        {
            CurrentSession?.Invalidate();
            CurrentSession = null;
        }

        private PlayerProfile RequireAuthenticatedProfile()
        {
            if (!IsAuthenticated || CurrentSession == null)
            {
                throw new InvalidOperationException("Користувач не автентифікований або сесія завершилась.");
            }

            return _storage.FindById(CurrentSession.UserId)
                ?? throw new InvalidOperationException("Профіль поточної сесії не знайдено у сховищі.");
        }

        private bool VerifySecondFactor(PlayerProfile profile, string code, DateTime utcNow)
        {
            if (TotpService.VerifyCode(profile.TotpSecret, code, new DateTimeOffset(utcNow, TimeSpan.Zero)))
            {
                return true;
            }

            for (int i = 0; i < profile.BackupCodeHashes.Count; i++)
            {
                if (PasswordHasher.VerifyRecoveryCode(code, profile.BackupCodeHashes[i], profile.BackupCodesSalt))
                {
                    profile.BackupCodeHashes.RemoveAt(i);
                    return true;
                }
            }

            return false;
        }

        private void RegisterFailedAttempt(PlayerProfile profile, DateTime now)
        {
            profile.FailedLoginAttempts++;
            if (profile.FailedLoginAttempts >= MaxFailedAttempts)
            {
                profile.LockoutUntilUtc = now.Add(LockoutDuration);
            }
            _storage.SaveProfile(profile);
        }
    }
}
