using System;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using UnityEngine;

namespace UcakOyunu.Meta
{
    public enum SaveLoadStatus
    {
        /// <summary>Kayıt yoktu, yeni profil oluşturuldu.</summary>
        New,
        Loaded,
        /// <summary>Ana dosya bozuk/oynanmış; yedekten dönüldü.</summary>
        RecoveredFromBackup,
        /// <summary>Ana dosya ve yedek kullanılamadı; yeni profil oluşturuldu.</summary>
        ResetCorrupted
    }

    /// <summary>
    /// Profili JSON + SHA256 imzasıyla saklar. Yazma atomiktir (önce geçici dosya, sonra yer değiştirme)
    /// ve bir önceki kayıt .bak olarak tutulur. İmza el ile düzenlemeyi engellemek içindir; gerçek hile
    /// koruması (sunucu doğrulaması) Faz 5'te Cloud Save ile gelir.
    /// </summary>
    public sealed class SaveService
    {
        [Serializable]
        private sealed class Envelope
        {
            public int version;
            public string payload;
            public string hash;
        }

        private const string Salt = "ucak-oyunu::profil::v1";
        private readonly string _path;
        private readonly string _backupPath;
        private readonly string _tempPath;

        public string FilePath => _path;

        public SaveService(string directory, string fileName = "profile.json")
        {
            Directory.CreateDirectory(directory);
            _path = Path.Combine(directory, fileName);
            _backupPath = _path + ".bak";
            _tempPath = _path + ".tmp";
        }

        public PlayerProfile Load(int startingCoins, out SaveLoadStatus status)
        {
            if (TryRead(_path, out var profile))
            {
                status = SaveLoadStatus.Loaded;
                return profile;
            }

            bool mainExists = File.Exists(_path);
            if (TryRead(_backupPath, out profile))
            {
                status = SaveLoadStatus.RecoveredFromBackup;
                Debug.LogWarning("[SaveService] Ana kayıt okunamadı, yedekten dönüldü.");
                return profile;
            }

            status = mainExists ? SaveLoadStatus.ResetCorrupted : SaveLoadStatus.New;
            if (mainExists) Debug.LogWarning("[SaveService] Kayıt bozuk ve yedek yok; yeni profil oluşturuldu.");
            return PlayerProfile.CreateNew(startingCoins);
        }

        public void Save(PlayerProfile profile)
        {
            profile.lastSaveUtcTicks = DateTime.UtcNow.Ticks;
            string payload = JsonUtility.ToJson(profile);
            var envelope = new Envelope { version = profile.version, payload = payload, hash = Hash(payload) };

            File.WriteAllText(_tempPath, JsonUtility.ToJson(envelope), Encoding.UTF8);
            if (File.Exists(_path)) File.Copy(_path, _backupPath, true);
            if (File.Exists(_path)) File.Delete(_path);
            File.Move(_tempPath, _path);
        }

        public void DeleteAll()
        {
            foreach (var p in new[] { _path, _backupPath, _tempPath })
                if (File.Exists(p)) File.Delete(p);
        }

        private static bool TryRead(string path, out PlayerProfile profile)
        {
            profile = null;
            if (!File.Exists(path)) return false;
            try
            {
                var envelope = JsonUtility.FromJson<Envelope>(File.ReadAllText(path, Encoding.UTF8));
                if (envelope == null || string.IsNullOrEmpty(envelope.payload)) return false;
                if (!string.Equals(envelope.hash, Hash(envelope.payload), StringComparison.Ordinal)) return false;
                profile = JsonUtility.FromJson<PlayerProfile>(envelope.payload);
                if (profile == null) return false;
                Migrate(profile);
                profile.Sanitize();
                return true;
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[SaveService] {Path.GetFileName(path)} okunamadı: {e.Message}");
                return false;
            }
        }

        private static void Migrate(PlayerProfile profile)
        {
            // Şema sürümü arttığında eski kayıtları burada dönüştür.
            profile.version = PlayerProfile.CurrentVersion;
        }

        private static string Hash(string payload)
        {
            using var sha = SHA256.Create();
            byte[] bytes = sha.ComputeHash(Encoding.UTF8.GetBytes(Salt + payload));
            var sb = new StringBuilder(bytes.Length * 2);
            foreach (byte b in bytes) sb.Append(b.ToString("x2"));
            return sb.ToString();
        }
    }
}
