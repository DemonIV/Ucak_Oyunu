using UnityEngine;

namespace UcakOyunu.World
{
    public enum LandingGrade
    {
        Soft,
        Hard,
        Crash
    }

    /// <summary>İniş kuralları. Affedici: yalnızca çok dik, çok yatık ya da burun üstü iniş kaza sayılır.</summary>
    public static class LandingRules
    {
        /// <summary>Bu alçalma hızına (m/s) kadar "yumuşak".</summary>
        public const float SoftSinkRate = 6f;
        public const float MaxSinkRate = 14f;
        public const float MaxBank = 30f;
        public const float MaxNoseDown = 18f;
        /// <summary>Bu azami hıza (m/s) kadar sınırlar aynen geçerli; daha hızlı uçakta aynı oranda gevşer.</summary>
        public const float ReferenceSpeed = 80f;

        /// <param name="sinkRate">Alçalma hızı (m/s, aşağı +).</param>
        /// <param name="bank">Yatış (derece).</param>
        /// <param name="noseDown">Burnun ufkun altına açısı (derece).</param>
        /// <param name="maxSpeed">Uçağın azami hızı (m/s): jet aynı açıyla süzülürken daha hızlı alçalır.</param>
        public static LandingGrade Evaluate(float sinkRate, float bank, float noseDown, float maxSpeed = ReferenceSpeed)
        {
            sinkRate /= Mathf.Max(1f, maxSpeed / ReferenceSpeed);
            if (sinkRate > MaxSinkRate || Mathf.Abs(bank) > MaxBank || noseDown > MaxNoseDown) return LandingGrade.Crash;
            return sinkRate <= SoftSinkRate ? LandingGrade.Soft : LandingGrade.Hard;
        }
    }
}
