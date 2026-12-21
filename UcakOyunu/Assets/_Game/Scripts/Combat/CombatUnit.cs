using System;
using UcakOyunu.Flight;
using UnityEngine;

namespace UcakOyunu.Combat
{
    /// <summary>
    /// Savaşan uçak (oyuncu ya da düşman): can, takım, vurulma yarıçapı. Canı biten uçak düşer;
    /// yere/engele çarpan uçağın canı biter.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class CombatUnit : MonoBehaviour
    {
        private CombatEffects _effects;
        private EngineEffects _engine;
        private float _invulnerableUntil;

        public CombatTeam Team { get; private set; }
        public AircraftController Aircraft { get; private set; }
        public Health Health { get; private set; }
        public float HitRadius { get; private set; }
        public bool IsAlive => !Health.IsDead;
        public Vector3 Position => transform.position;
        public Vector3 Forward => transform.forward;
        public Vector3 Velocity => transform.forward * Aircraft.Speed;

        /// <summary>Vuruldu: saldıran ve hasar.</summary>
        public event Action<CombatUnit, float> Hit;
        public event Action<CombatUnit> Died;

        public static CombatUnit Attach(AircraftController aircraft, CombatTeam team, float maxHealth, float hitRadius,
            CombatEffects effects)
        {
            var unit = aircraft.gameObject.AddComponent<CombatUnit>();
            unit.Team = team;
            unit.Aircraft = aircraft;
            unit.HitRadius = hitRadius;
            unit._effects = effects;
            unit.Health = new Health(maxHealth);
            unit.Health.Died += unit.OnHealthGone;
            aircraft.Crashed += unit.OnCrashed;
            unit._engine = aircraft.GetComponentInChildren<EngineEffects>(true);
            // Patlamayı bu sınıf gösterir; motor efekti yalnız yangın ve dumanı üstlenir.
            if (unit._engine != null) unit._engine.SuppressCrashBurst = true;
            return unit;
        }

        private void OnDestroy()
        {
            if (Aircraft != null) Aircraft.Crashed -= OnCrashed;
        }

        public void TakeDamage(float damage, CombatUnit attacker)
        {
            if (!IsAlive || Time.time < _invulnerableUntil) return;
            Hit?.Invoke(attacker, damage);
            Health.Damage(damage);
        }

        public void SetInvulnerable(float seconds) => _invulnerableUntil = Time.time + seconds;

        private void OnCrashed(Collision _)
        {
            if (IsAlive) Health.Damage(Health.Max); // yere/engele çarptı
        }

        private void OnHealthGone()
        {
            if (_effects != null) _effects.Explosion(transform.position);
            if (!Aircraft.IsCrashed) Aircraft.Crash();
            Died?.Invoke(this);
        }

        /// <summary>Hasarlı motor duman, ağır hasarda alev çıkarır (reklamla devamda can dolunca söner).</summary>
        private void Update()
        {
            if (_engine != null) _engine.SetDamage(1f - Health.Fraction);
        }
    }
}
