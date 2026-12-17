#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using Freekick.Security;

namespace Freekick.Identity
{
    /// <summary>
    /// Локальне файлове сховище профілів гравців у форматі JSON,
    /// захищене контрольним підписом HMAC-SHA256 та атомарним записом через тимчасовий файл.
    /// </summary>
    public sealed class JsonFileSaveStorage : ISaveStorage
    {
        private readonly string _filePath;
        private readonly SaveIntegrity _integrity;
        private readonly JsonSerializerOptions _jsonOptions = new JsonSerializerOptions
        {
            WriteIndented = true
        };

        private sealed class StorageEnvelope
        {
            public List<PlayerProfile> Profiles { get; set; } = new List<PlayerProfile>();
            public string HmacSignature { get; set; } = string.Empty;
        }

        public JsonFileSaveStorage(string filePath, SaveIntegrity integrity)
        {
            if (string.IsNullOrWhiteSpace(filePath))
            {
                throw new ArgumentException("Шлях до файлу збереження не може бути порожнім.", nameof(filePath));
            }

            _filePath = filePath;
            _integrity = integrity ?? throw new ArgumentNullException(nameof(integrity));
        }

        public bool ExistsNickname(string normalizedNickname)
        {
            return LoadProfilesInternal().Any(p =>
                string.Equals(p.Nickname, normalizedNickname, StringComparison.OrdinalIgnoreCase));
        }

        public bool ExistsEmail(string normalizedEmail)
        {
            return LoadProfilesInternal().Any(p =>
                string.Equals(p.Email, normalizedEmail, StringComparison.OrdinalIgnoreCase));
        }

        public PlayerProfile? FindByLogin(string normalizedLogin)
        {
            if (string.IsNullOrWhiteSpace(normalizedLogin))
            {
                return null;
            }

            return LoadProfilesInternal().FirstOrDefault(p =>
                string.Equals(p.Email, normalizedLogin, StringComparison.OrdinalIgnoreCase) ||
                string.Equals(p.Nickname, normalizedLogin, StringComparison.OrdinalIgnoreCase));
        }

        public PlayerProfile? FindById(string id)
        {
            if (string.IsNullOrWhiteSpace(id))
            {
                return null;
            }

            return LoadProfilesInternal().FirstOrDefault(p =>
                string.Equals(p.Id, id, StringComparison.Ordinal));
        }

        public void SaveProfile(PlayerProfile profile)
        {
            if (profile == null)
            {
                throw new ArgumentNullException(nameof(profile));
            }

            List<PlayerProfile> profiles = LoadProfilesInternal();
            int index = profiles.FindIndex(p => string.Equals(p.Id, profile.Id, StringComparison.Ordinal));
            if (index >= 0)
            {
                profiles[index] = profile;
            }
            else
            {
                profiles.Add(profile);
            }

            PersistProfilesInternal(profiles);
        }

        public IReadOnlyList<PlayerProfile> LoadAllProfiles()
        {
            return LoadProfilesInternal();
        }

        private List<PlayerProfile> LoadProfilesInternal()
        {
            if (!File.Exists(_filePath))
            {
                return new List<PlayerProfile>();
            }

            string rawJson = File.ReadAllText(_filePath, Encoding.UTF8);
            if (string.IsNullOrWhiteSpace(rawJson))
            {
                return new List<PlayerProfile>();
            }

            StorageEnvelope? envelope = JsonSerializer.Deserialize<StorageEnvelope>(rawJson, _jsonOptions);
            if (envelope == null)
            {
                throw new InvalidDataException("Файл збереження пошкоджено або має недійсний формат JSON.");
            }

            string payloadJson = JsonSerializer.Serialize(envelope.Profiles, _jsonOptions);
            if (!_integrity.VerifySignature(payloadJson, envelope.HmacSignature))
            {
                throw new InvalidDataException("Порушено цілісність файлу збереження (невідповідність HMAC-SHA256).");
            }

            return envelope.Profiles;
        }

        private void PersistProfilesInternal(List<PlayerProfile> profiles)
        {
            string? directory = Path.GetDirectoryName(_filePath);
            if (!string.IsNullOrEmpty(directory))
            {
                Directory.CreateDirectory(directory);
            }

            string payloadJson = JsonSerializer.Serialize(profiles, _jsonOptions);
            string signature = _integrity.ComputeSignature(payloadJson);

            var envelope = new StorageEnvelope
            {
                Profiles = profiles,
                HmacSignature = signature
            };

            string finalJson = JsonSerializer.Serialize(envelope, _jsonOptions);
            string tempPath = _filePath + ".tmp";
            File.WriteAllText(tempPath, finalJson, Encoding.UTF8);
            File.Move(tempPath, _filePath, overwrite: true);
        }
    }
}
