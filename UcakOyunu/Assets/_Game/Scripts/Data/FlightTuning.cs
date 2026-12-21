using UnityEngine;

namespace UcakOyunu.Data
{
    /// <summary>
    /// Statlardan (1-100) hesaplanan, uçuşta kullanılan somut değerler.
    /// </summary>
    public readonly struct FlightParams
    {
        public readonly float maxSpeed;        // m/s
        public readonly float acceleration;    // m/s^2
        public readonly float deceleration;    // m/s^2
        public readonly float pitchRate;       // derece/sn
        public readonly float rollRate;        // derece/sn
        public readonly float yawRate;         // derece/sn
        public readonly float bankTurnRate;    // yatışla dönüş, derece/sn
        public readonly float boostDuration;   // sn (tam depo)
        public readonly float maxHealth;
        public readonly float fireRate;        // atış/sn
        public readonly float damage;          // atış başına

        public FlightParams(float maxSpeed, float acceleration, float deceleration, float pitchRate, float rollRate,
            float yawRate, float bankTurnRate, float boostDuration, float maxHealth, float fireRate, float damage)
        {
            this.maxSpeed = maxSpeed;
            this.acceleration = acceleration;
            this.deceleration = deceleration;
            this.pitchRate = pitchRate;
            this.rollRate = rollRate;
            this.yawRate = yawRate;
            this.bankTurnRate = bankTurnRate;
            this.boostDuration = boostDuration;
            this.maxHealth = maxHealth;
            this.fireRate = fireRate;
            this.damage = damage;
        }
    }

    /// <summary>
    /// Tüm uçaklar için ortak "stat → fizik" ayarları. Denge değişikliği kod değil bu asset üzerinden yapılır.
    /// </summary>
    [CreateAssetMenu(fileName = "FlightTuning", menuName = "UcakOyunu/Flight Tuning", order = 1)]
    public sealed class FlightTuning : ScriptableObject
    {
        [Header("Hız (stat: Hız)")]
        [Tooltip("Stat 1 → x, stat 100 → y (m/s)")]
        public Vector2 maxSpeedRange = new Vector2(50f, 160f);
        [Tooltip("Fren basılıyken azami hızın oranı")]
        [Range(0.1f, 1f)] public float minThrottleSpeedFraction = 0.4f;
        [Tooltip("Ekranda gösterilen hız = m/s * 3.6 * bu çarpan (arcade hissi için)")]
        public float speedDisplayMultiplier = 2.5f;

        [Header("İvme (stat: İvme)")]
        public Vector2 accelerationRange = new Vector2(8f, 45f);
        [Tooltip("Yavaşlama = ivme * bu çarpan")]
        public float decelerationMultiplier = 1.5f;
        [Tooltip("Tam boost deposu süresi (sn), ivme statıyla artar")]
        public Vector2 boostDurationRange = new Vector2(2.5f, 5f);
        [Tooltip("Boost'ta azami hız çarpanı")]
        public float boostSpeedMultiplier = 1.3f;
        [Tooltip("Boost'ta ivme çarpanı")]
        public float boostAccelerationMultiplier = 1.8f;
        [Tooltip("Boost deposunun saniyede dolma oranı (0-1)")]
        public float boostRechargePerSecond = 0.15f;
        [Tooltip("Boost başlatmak için gereken asgari depo")]
        [Range(0f, 1f)] public float boostMinimumToStart = 0.15f;

        [Header("Manevra (stat: Manevra)")]
        public Vector2 pitchRateRange = new Vector2(45f, 120f);
        public Vector2 rollRateRange = new Vector2(100f, 270f);
        public Vector2 yawRateRange = new Vector2(15f, 40f);
        [Tooltip("Yatış açısından gelen dönüş = pitchRate * bu oran")]
        [Range(0f, 1.5f)] public float bankTurnFactor = 0.65f;
        [Tooltip("Azami hızda manevra kabiliyetindeki düşüş (0.25 = %25 daha az)")]
        [Range(0f, 0.9f)] public float highSpeedManeuverPenalty = 0.25f;

        [Header("Kontrol hissi")]
        [Tooltip("Kumanda tepkisi (1/sn): stat 1 → x, 100 → y. Yüksek = uçak komuta daha çabuk oturur")]
        public Vector2 controlResponseRange = new Vector2(5f, 12f);
        [Tooltip("Joystick sonuna kadar çekilince ek yunuslama payı (keskin dönüş; hızı da daha çok yer)")]
        [Range(0f, 0.6f)] public float hardPullBonus = 0.25f;

        [Header("Enerji")]
        [Tooltip("Tam çekişte seyir hızından kayıp oranı (sert dönüş hız yer; boost ve dalışla geri kazanılır)")]
        [Range(0f, 0.6f)] public float turnSpeedLoss = 0.18f;
        [Tooltip("Bu hızın (azami hıza oranı) altında tutunma kaybı: burun düşer, kumanda zayıflar")]
        [Range(0.1f, 0.6f)] public float stallSpeedFraction = 0.27f;
        [Tooltip("Uçağın düşebileceği en düşük hız (azami hıza oranı)")]
        [Range(0.05f, 0.5f)] public float minFlightSpeedFraction = 0.22f;
        [Tooltip("İtki hedef hıza bu bant içinde (azami hıza oranı) azalarak yaklaşır: motor yerçekimini her zaman yenemez")]
        [Range(0.05f, 0.6f)] public float thrustTaperFraction = 0.25f;
        [Tooltip("Dik tırmanışta itki kaybı (0..1): fren + dik tırmanış tutunma kaybına götürür")]
        [Range(0f, 0.9f)] public float climbThrustLoss = 0.6f;

        /// <summary>Sabit tırmanışta (sinüs = burun yüksekliği) motorun hedefin ne kadar altında dengelendiği (m/s).</summary>
        public float ClimbSpeedDeficit(float maxSpeed, float acceleration, float climbSine)
        {
            float push = acceleration * (1f - climbThrustLoss * Mathf.Max(0f, climbSine));
            return push > 1e-4f ? gravitySpeedEffect * climbSine * maxSpeed * thrustTaperFraction / push : float.PositiveInfinity;
        }
        [Tooltip("Tutunma kaybında burnun düşme hızı (derece/sn)")]
        public float stallNoseDrop = 55f;
        [Tooltip("Tutunma kaybında kumandanın etkisi (1 = tam)")]
        [Range(0f, 1f)] public float stallControl = 0.35f;

        [Header("Akrobasi")]
        [Tooltip("Akrobasi dönüş hızı, uçağın kendi yunuslama/yatış hızının bu katı")]
        public float aerobaticRateMultiplier = 1.15f;
        [Tooltip("Looping/Immelmann için en düşük yunuslama hızı (derece/sn): ağır uçak da hareketi bitirebilsin")]
        public float aerobaticMinPitchRate = 75f;
        [Tooltip("İki akrobasi arası bekleme (sn)")]
        public float aerobaticCooldown = 0.4f;

        [Header("Yerçekimi hissi")]
        [Tooltip("Dalışta hızlanma / tırmanışta yavaşlama (m/s^2)")]
        public float gravitySpeedEffect = 12f;

        [Header("Yardım")]
        [Tooltip("Yatış girişi yokken kanatları düzeltme gücü")]
        public float autoLevelStrength = 1.6f;

        [Header("Dayanıklılık / Ateş (stat: Dayanıklılık, Ateş)")]
        public Vector2 healthRange = new Vector2(100f, 400f);
        public Vector2 fireRateRange = new Vector2(6f, 14f);
        public Vector2 damageRange = new Vector2(8f, 20f);

        private static float Map(Vector2 range, float t01) => Mathf.Lerp(range.x, range.y, t01);

        public FlightParams Evaluate(AircraftStats stats)
        {
            stats = stats.Clamped();
            float spd = stats.Normalized(StatType.Speed);
            float acc = stats.Normalized(StatType.Acceleration);
            float man = stats.Normalized(StatType.Maneuver);
            float dur = stats.Normalized(StatType.Durability);
            float fire = stats.Normalized(StatType.Firepower);

            float acceleration = Map(accelerationRange, acc);
            float pitchRate = Map(pitchRateRange, man);

            return new FlightParams(
                maxSpeed: Map(maxSpeedRange, spd),
                acceleration: acceleration,
                deceleration: acceleration * decelerationMultiplier,
                pitchRate: pitchRate,
                rollRate: Map(rollRateRange, man),
                yawRate: Map(yawRateRange, man),
                bankTurnRate: pitchRate * bankTurnFactor,
                boostDuration: Map(boostDurationRange, acc),
                maxHealth: Map(healthRange, dur),
                fireRate: Map(fireRateRange, fire),
                damage: Map(damageRange, fire));
        }

        /// <summary>Hıza bağlı manevra çarpanı: yavaşken 1, azami hızda (1 - ceza).</summary>
        public float ManeuverFactor(float speed01)
        {
            float t = Mathf.Clamp01(speed01);
            return 1f - highSpeedManeuverPenalty * t * t;
        }

        /// <summary>m/s → ekranda gösterilecek km/sa.</summary>
        public int ToDisplaySpeed(float metersPerSecond) =>
            Mathf.RoundToInt(metersPerSecond * 3.6f * speedDisplayMultiplier);
    }
}
