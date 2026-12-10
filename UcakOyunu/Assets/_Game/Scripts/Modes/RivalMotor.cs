using UcakOyunu.Data;
using UnityEngine;

namespace UcakOyunu.Modes
{
    /// <summary>
    /// Yarış rakibinin hız mantığı (saf C#). Hız, ivme, boost ve viraj kaybı uçağın statlarından gelir;
    /// oyuncuyla arayı biraz kapatan hafif bir "lastik bant" vardır, ama sonucu statlar ve uçuş belirler.
    /// </summary>
    public sealed class RivalMotor
    {
        /// <summary>Oyuncudan bu kadar uzaktayken lastik bant tam güçte (m).</summary>
        public const float RubberDistance = 350f;
        /// <summary>Lastik bandın hıza en çok etkisi (0.05 = ±%5).</summary>
        public const float RubberStrength = 0.05f;
        /// <summary>Uçağın dönebildiği en keskin virajda kaybettiği hız oranı.</summary>
        public const float CornerSlowdown = 0.35f;
        /// <summary>Viraj bu zorluktan azsa (0-1) boost kullanır.</summary>
        private const float BoostTurnLimit = 0.35f;
        private const float StartSpeedFraction = 0.7f;

        private readonly FlightParams _params;
        private readonly FlightTuning _tuning;
        private readonly float _skill;
        private float _boostEnergy = 1f;

        public float Distance { get; private set; }
        public float Speed { get; private set; }
        public bool Boosting { get; private set; }
        public float Speed01 => Mathf.Clamp01(Speed / _params.maxSpeed);

        public RivalMotor(FlightParams parameters, FlightTuning tuning, float skill, float startDistance)
        {
            _params = parameters;
            _tuning = tuning;
            _skill = skill;
            Distance = startDistance;
            Speed = parameters.maxSpeed * StartSpeedFraction;
        }

        /// <param name="curvature">Yolun o noktadaki eğriliği (radyan/m).</param>
        /// <param name="playerDistance">Oyuncunun yarış boyunca aldığı yol (m).</param>
        public void Tick(float dt, float curvature, float playerDistance)
        {
            float turnRate = Mathf.Max(0.01f, _params.bankTurnRate * Mathf.Deg2Rad);
            float turnLoad = Mathf.Clamp01(Mathf.Abs(curvature) * Speed / turnRate);
            UpdateBoost(dt, turnLoad < BoostTurnLimit);

            float gap = Mathf.Clamp((playerDistance - Distance) / RubberDistance, -1f, 1f);
            float target = _params.maxSpeed * _skill * (1f + gap * RubberStrength) * (1f - CornerSlowdown * turnLoad);
            if (Boosting) target *= _tuning.boostSpeedMultiplier;

            float rate = target > Speed
                ? _params.acceleration * (Boosting ? _tuning.boostAccelerationMultiplier : 1f)
                : _params.deceleration;
            Speed = Mathf.MoveTowards(Speed, target, rate * dt);
            Distance += Speed * dt;
        }

        private void UpdateBoost(float dt, bool straight)
        {
            if (Boosting)
            {
                _boostEnergy -= dt / Mathf.Max(0.1f, _params.boostDuration);
                if (_boostEnergy <= 0f || !straight) Boosting = false;
                _boostEnergy = Mathf.Max(0f, _boostEnergy);
                return;
            }
            _boostEnergy = Mathf.Min(1f, _boostEnergy + _tuning.boostRechargePerSecond * dt);
            if (straight && _boostEnergy >= 1f) Boosting = true;
        }
    }
}
