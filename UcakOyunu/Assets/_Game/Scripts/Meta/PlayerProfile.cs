using System;
using System.Collections.Generic;
using UcakOyunu.Data;

namespace UcakOyunu.Meta
{
    /// <summary>
    /// Kalıcı oyuncu verisi (JSON). Alan eklemek serbest; alan adı DEĞİŞTİRMEK/silmek eski kayıtları bozar.
    /// Şema değişirse <see cref="CurrentVersion"/> artırılır ve SaveService'te taşıma yazılır.
    /// </summary>
    [Serializable]
    public sealed class PlayerProfile
    {
        public const int CurrentVersion = 1;
        public const string StarterAircraftId = "serce";

        public int version = CurrentVersion;
        public int coins;
        /// <summary>Mevcut seviyedeki XP (seviye atlayınca sıfırlanır, artan kısım devreder).</summary>
        public int xp;
        public int level = 1;
        public int totalXp;

        public string selectedAircraftId = StarterAircraftId;
        public List<string> ownedAircraft = new List<string> { StarterAircraftId };
        public List<AircraftUpgradeEntry> upgrades = new List<AircraftUpgradeEntry>();
        public List<CourseProgressEntry> courses = new List<CourseProgressEntry>();

        public bool tutorialCompleted;
        public bool adsRemoved;
        public int sessionCount;
        public int runCount;

        /// <summary>Ödüllü reklamla bedava coin: gün anahtarı (yyyyMMdd) ve o günkü kullanım.</summary>
        public int rewardedCoinsDay;
        public int rewardedCoinsClaims;

        public long createdUtcTicks;
        public long lastSaveUtcTicks;

        public static PlayerProfile CreateNew(int startingCoins)
        {
            return new PlayerProfile
            {
                coins = startingCoins,
                createdUtcTicks = DateTime.UtcNow.Ticks
            };
        }

        /// <summary>JSON'dan gelen eksik alanları güvenli varsayılanlara çeker.</summary>
        public void Sanitize()
        {
            ownedAircraft ??= new List<string>();
            upgrades ??= new List<AircraftUpgradeEntry>();
            courses ??= new List<CourseProgressEntry>();
            if (!ownedAircraft.Contains(StarterAircraftId)) ownedAircraft.Insert(0, StarterAircraftId);
            if (string.IsNullOrEmpty(selectedAircraftId) || !ownedAircraft.Contains(selectedAircraftId))
                selectedAircraftId = StarterAircraftId;
            if (level < 1) level = 1;
            if (coins < 0) coins = 0;
            if (xp < 0) xp = 0;
        }
    }

    [Serializable]
    public sealed class AircraftUpgradeEntry
    {
        public string aircraftId;
        public UpgradeLevels levels;
    }

    [Serializable]
    public sealed class CourseProgressEntry
    {
        public string courseId;
        public int bestStars;
        public float bestTime;
        public int bestScore;
        public bool completed;
    }
}
