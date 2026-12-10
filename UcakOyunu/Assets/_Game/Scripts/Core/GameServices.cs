using System;
using UcakOyunu.Meta;
using UcakOyunu.Monetization;
using UnityEngine;

namespace UcakOyunu.Core
{
    /// <summary>
    /// Oyun genelindeki servislere tek erişim noktası. İlk erişimde (hangi sahneden başlanırsa başlansın)
    /// config'i yükler, profili okur ve kalıcı <see cref="ServicesHost"/> objesini kurar.
    /// </summary>
    public static class GameServices
    {
        private static SaveService _save;
        private static bool _dirty;

        public static bool IsReady { get; private set; }
        public static GameConfig Config { get; private set; }
        public static PlayerProfile Profile { get; private set; }
        public static ProgressionService Progression { get; private set; }
        public static IAdService Ads { get; private set; }
        public static ServicesHost Host { get; private set; }
        public static SaveLoadStatus LoadStatus { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            _save = null;
            _dirty = false;
            IsReady = false;
            Config = null;
            Profile = null;
            Progression = null;
            Ads = null;
            Host = null;
        }

        public static void EnsureInitialized()
        {
            if (IsReady) return;

            Config = Resources.Load<GameConfig>(GameConfig.ResourcePath);
            if (Config == null)
                throw new InvalidOperationException(
                    "Resources/GameConfig.asset bulunamadı. Tools > UcakOyunu > Tüm Kurulumu Çalıştır.");

            _save = new SaveService(Application.persistentDataPath);
            Profile = _save.Load(Config.economy.startingCoins, out var status);
            LoadStatus = status;
            Profile.sessionCount++;

            Progression = new ProgressionService(Profile, Config);
            Progression.Changed += MarkDirty;

            var hostGo = new GameObject("[GameServices]");
            UnityEngine.Object.DontDestroyOnLoad(hostGo);
            Host = hostGo.AddComponent<ServicesHost>();
            Ads = hostGo.AddComponent<FakeAdService>();

            IsReady = true;
            Save();
            Debug.Log($"[GameServices] Hazır. Kayıt: {status}, oturum {Profile.sessionCount}, coin {Profile.coins}, seviye {Profile.level}");
        }

        public static void MarkDirty() => _dirty = true;

        /// <summary>Değişiklik varsa diske yazar (ServicesHost her karenin sonunda çağırır).</summary>
        public static void FlushIfDirty()
        {
            if (_dirty) Save();
        }

        public static void Save()
        {
            if (_save == null || Profile == null) return;
            try
            {
                _save.Save(Profile);
                _dirty = false;
            }
            catch (Exception e)
            {
                Debug.LogError($"[GameServices] Kayıt yazılamadı: {e.Message}");
            }
        }

        /// <summary>Tüm ilerlemeyi siler ve yeni profille başlar (ayarlar → "İlerlemeyi sıfırla").</summary>
        public static void ResetProgress()
        {
            EnsureInitialized();
            _save.DeleteAll();
            Profile = PlayerProfile.CreateNew(Config.economy.startingCoins);
            Progression.Changed -= MarkDirty;
            Progression = new ProgressionService(Profile, Config);
            Progression.Changed += MarkDirty;
            Save();
        }
    }
}
