#nullable enable
using System.Collections.Generic;

namespace Freekick.Identity
{
    public enum AuthStatus
    {
        Success = 0,
        ValidationError = 1,
        InvalidCredentials = 2,
        RequiresMfa = 3,
        InvalidMfaCode = 4,
        AccountLocked = 5,
        NotAuthenticated = 6
    }

    public sealed class AuthResult
    {
        public AuthStatus Status { get; }
        public bool IsSuccess => Status == AuthStatus.Success;
        public string Message { get; }
        public PlayerProfile? Profile { get; }
        public AuthSession? Session { get; }

        private AuthResult(AuthStatus status, string message, PlayerProfile? profile = null, AuthSession? session = null)
        {
            Status = status;
            Message = message;
            Profile = profile;
            Session = session;
        }

        public static AuthResult Ok(PlayerProfile profile, AuthSession? session = null, string message = "Успішно.")
            => new AuthResult(AuthStatus.Success, message, profile, session);

        public static AuthResult Fail(AuthStatus status, string message)
            => new AuthResult(status, message);
    }

    public sealed class MfaSetupInfo
    {
        public string SecretBase32 { get; }
        public string ProvisioningUri { get; }
        public IReadOnlyList<string> BackupCodes { get; }

        public MfaSetupInfo(string secretBase32, string provisioningUri, IReadOnlyList<string> backupCodes)
        {
            SecretBase32 = secretBase32;
            ProvisioningUri = provisioningUri;
            BackupCodes = backupCodes;
        }
    }
}
