#nullable enable
using System.Collections.Generic;

namespace Freekick.Identity
{
    /// <summary>
    /// Абстракція сховища профілів гравців (локальний JSON з HMAC або SQLite).
    /// </summary>
    public interface ISaveStorage
    {
        bool ExistsNickname(string normalizedNickname);
        bool ExistsEmail(string normalizedEmail);
        PlayerProfile? FindByLogin(string normalizedLogin);
        PlayerProfile? FindById(string id);
        void SaveProfile(PlayerProfile profile);
        IReadOnlyList<PlayerProfile> LoadAllProfiles();
    }
}
