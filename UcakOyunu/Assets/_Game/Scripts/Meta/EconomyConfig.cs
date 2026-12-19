using UnityEngine;

namespace UcakOyunu.Meta
{
    public enum GameModeType
    {
        Arcade = 0,
        Race = 1,
        Dogfight = 2,
        FreeFlight = 3
    }

    /// <summary>
    /// Ekonomi ve ilerleme sayıları. Faz 5'te Remote Config bu değerleri sunucudan ezecek.
    /// </summary>
    [CreateAssetMenu(fileName = "EconomyConfig", menuName = "UcakOyunu/Economy Config", order = 2)]
    public sealed class EconomyConfig : ScriptableObject
    {
        [Header("Başlangıç")]
        [Min(0)] public int startingCoins;
        [Tooltip("Eğitim uçuşu bitince verilen coin")]
        [Min(0)] public int tutorialRewardCoins = 200;

        [Header("Arcade ödülleri")]
        [Min(0)] public int coinsPerGate = 3;
        [Tooltip("0, 1, 2, 3 yıldız için ek coin")]
        public int[] starBonusCoins = { 0, 10, 20, 35 };
        [Tooltip("Bir parkuru ilk kez bitirme bonusu")]
        [Min(0)] public int firstClearBonusCoins = 60;
        [Tooltip("Düşüp bitiremeyince geçilen halka coin'inin verilen oranı")]
        [Range(0f, 1f)] public float failedRunCoinFactor = 0.5f;

        [Header("Yarış ödülleri")]
        [Tooltip("1., 2., 3. için coin")]
        public int[] racePositionCoins = { 150, 80, 40 };
        [Tooltip("İlk 3'e giremeyene")]
        [Min(0)] public int raceParticipationCoins = 10;

        [Header("Dogfight ödülleri")]
        [Tooltip("Düşürülen uçak başına (yenilince yarısı, bkz. failedRunCoinFactor)")]
        [Min(0)] public int dogfightCoinsPerKill = 12;

        [Header("Serbest Uçuş ödülleri (görevin kendi ödülü FreeFlightData'da)")]
        [Tooltip("Gezintide toplanan balon başına")]
        [Min(0)] public int freeFlightCoinsPerBalloon = 5;

        [Header("XP")]
        [Min(0)] public int xpPerRun = 15;
        [Min(0)] public int xpPerStar = 10;
        [Min(0)] public int xpFirstClear = 25;
        [Tooltip("Seviye 1→2 için gereken XP")]
        [Min(1)] public int levelXpBase = 100;
        [Tooltip("Her seviyede gereken XP artışı")]
        [Min(0)] public int levelXpGrowth = 60;
        [Min(2)] public int maxLevel = 50;

        [Header("Mod açılış seviyeleri")]
        [Min(1)] public int raceUnlockLevel = 3;
        [Min(1)] public int dogfightUnlockLevel = 6;
        [Min(1)] public int freeFlightUnlockLevel = 10;

        [Header("Reklam ödülleri")]
        [Tooltip("Hangar'da 'reklam izle, coin kazan' ödülü")]
        [Min(0)] public int rewardedFreeCoins = 100;
        [Min(0)] public int rewardedFreeCoinsDailyLimit = 3;
        [Tooltip("Koşu başına reklamla devam hakkı")]
        [Min(0)] public int revivesPerRun = 1;

        public int XpRequiredForNextLevel(int level) => levelXpBase + Mathf.Max(0, level - 1) * levelXpGrowth;

        public int UnlockLevel(GameModeType mode) => mode switch
        {
            GameModeType.Race => raceUnlockLevel,
            GameModeType.Dogfight => dogfightUnlockLevel,
            GameModeType.FreeFlight => freeFlightUnlockLevel,
            _ => 1
        };

        /// <summary>Yarışı position. (1'den başlar) bitirmenin coin ödülü.</summary>
        public int RaceCoins(int position) =>
            racePositionCoins != null && position >= 1 && position <= racePositionCoins.Length
                ? racePositionCoins[position - 1]
                : raceParticipationCoins;

        public int StarBonus(int stars) =>
            starBonusCoins != null && stars >= 0 && stars < starBonusCoins.Length ? starBonusCoins[stars] : 0;
    }
}
