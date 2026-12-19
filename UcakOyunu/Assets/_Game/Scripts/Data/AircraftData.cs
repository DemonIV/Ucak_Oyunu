using UnityEngine;

namespace UcakOyunu.Data
{
    public enum UnlockType
    {
        /// <summary>Başlangıçta açık.</summary>
        Free,
        /// <summary>Oyun içi coin + oyuncu seviyesi ile açılır.</summary>
        Coins,
        /// <summary>Sadece gerçek parayla (IAP) açılır.</summary>
        RealMoney
    }

    public enum AircraftEra
    {
        Propeller,
        EarlyJet,
        ModernJet,
        NextGen
    }

    /// <summary>
    /// Tek bir uçağın tüm tasarım verisi. Yeni uçak = yeni asset + model prefabı; kod değişmez.
    /// </summary>
    [CreateAssetMenu(fileName = "Aircraft_", menuName = "UcakOyunu/Aircraft Data", order = 0)]
    public sealed class AircraftData : ScriptableObject
    {
        [Header("Kimlik")]
        [Tooltip("Kayıt dosyasında kullanılan sabit kimlik. Yayından sonra DEĞİŞTİRME.")]
        public string id;
        public string displayName;
        [TextArea(2, 4)] public string description;
        public AircraftEra era;
        [Tooltip("Hangar/garaj sıralaması")] public int sortOrder;

        [Header("Statlar (1-100)")]
        public AircraftStats baseStats = new AircraftStats(30, 30, 50, 30, 20);

        [Header("Açılış")]
        public UnlockType unlockType = UnlockType.Coins;
        [Min(0)] public int coinPrice;
        [Min(1)] public int requiredPlayerLevel = 1;
        [Tooltip("Sadece RealMoney için: mağaza ürün kimliği")]
        public string iapProductId;

        [Header("Görsel")]
        [Tooltip("Uçuş rig'inin altına yerleştirilecek görsel model (AircraftVisuals içerebilir). Boşsa yer tutucu kullanılır.")]
        public GameObject modelPrefab;
        [Tooltip("Hangar kartı için ikon (opsiyonel)")]
        public Sprite icon;
        [Tooltip("Model bize ait değilse lisansın istediği kredi (eser, yazar, link, lisans, değişiklik). Krediler ekranında gösterilir.")]
        [TextArea(2, 5)] public string modelCredit;

        [Header("Yükseltme")]
        [Min(0)] public int upgradeBaseCost = 300;
        [Range(0, 10)] public int maxUpgradeLevel = 5;
        [Range(1, 10)] public int pointsPerUpgradeLevel = 3;
        [Tooltip("Her seviyede maliyet çarpanı")]
        [Min(1f)] public float upgradeCostGrowth = 1.6f;

        public bool IsPremium => unlockType == UnlockType.RealMoney;

        /// <summary>Yükseltmeler uygulanmış statlar (1-100 aralığına sıkıştırılmış).</summary>
        public AircraftStats GetStats(UpgradeLevels levels)
        {
            var result = baseStats;
            foreach (var t in AircraftStats.All)
            {
                int level = Mathf.Clamp(levels.Get(t), 0, maxUpgradeLevel);
                result = result.With(t, baseStats.Get(t) + level * pointsPerUpgradeLevel);
            }
            return result.Clamped();
        }

        /// <summary>currentLevel'dan bir sonraki seviyeye geçişin coin maliyeti. Maks seviyedeyse -1.</summary>
        public int GetUpgradeCost(int currentLevel)
        {
            if (currentLevel >= maxUpgradeLevel) return -1;
            return Mathf.RoundToInt(upgradeBaseCost * Mathf.Pow(upgradeCostGrowth, currentLevel));
        }

        private void OnValidate()
        {
            baseStats = baseStats.Clamped();
            if (string.IsNullOrWhiteSpace(id)) id = name.Replace("Aircraft_", string.Empty).ToLowerInvariant();
        }
    }
}
