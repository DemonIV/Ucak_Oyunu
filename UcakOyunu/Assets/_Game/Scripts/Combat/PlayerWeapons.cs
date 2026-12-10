using System.Collections.Generic;
using UnityEngine;

namespace UcakOyunu.Combat
{
    /// <summary>Oyuncunun silahları: hedef seçimi, nişan yardımı, (istenirse otomatik) makineli, kilitlenme ve füze.</summary>
    public sealed class PlayerWeapons : MonoBehaviour
    {
        public const float GunRange = 460f;
        public const int MaxMissiles = 2;

        private const float TargetAngle = 40f;
        private const float TargetRange = 1100f;
        private const float TargetSwitchMargin = 8f; // derece: hedef sürekli zıplamasın
        private const float AssistAngle = 7f;
        private const float LockAngle = 16f;
        private const float LockRange = 700f;
        private const float LockTime = 1.1f;
        private const float LoseTime = 0.6f;
        private const float MissileReload = 9f;
        private const float MissileDamageFactor = 9f; // makineli mermisinin kaç katı
        private const float GunSpread = 0.35f;

        private CombatUnit _unit;
        private CombatField _field;
        private AircraftGun _gun;
        private IReadOnlyList<CombatUnit> _enemies;
        private float _missileDamage;
        private float _reload;

        public CombatUnit Target { get; private set; }
        public LockOn<CombatUnit> Lock { get; } = new LockOn<CombatUnit>(LockTime, LoseTime);
        public int Missiles { get; private set; } = MaxMissiles;
        /// <summary>Sıradaki füzenin dolma oranı (0..1).</summary>
        public float Reload01 => Missiles >= MaxMissiles ? 1f : Mathf.Clamp01(_reload / MissileReload);
        /// <summary>Hedef menzilde: nişan noktası gösterilir.</summary>
        public bool InRange { get; private set; }
        /// <summary>Şimdi ateş edilirse mermiler hedefe gider.</summary>
        public bool OnTarget { get; private set; }
        public Vector3 LeadPoint { get; private set; }

        public static PlayerWeapons Attach(CombatUnit unit, CombatField field, IReadOnlyList<CombatUnit> enemies)
        {
            var weapons = unit.gameObject.AddComponent<PlayerWeapons>();
            var p = unit.Aircraft.Params;
            weapons._unit = unit;
            weapons._field = field;
            weapons._enemies = enemies;
            weapons._missileDamage = p.damage * MissileDamageFactor;
            weapons._gun = AircraftGun.Attach(unit, field, p.fireRate, p.damage, GunSpread);
            return weapons;
        }

        public void Tick(float dt, bool autoFire)
        {
            SelectTarget();
            UpdateAim();
            Lock.Tick(dt, LockCandidate());

            bool trigger = _unit.Aircraft.Input.Fire || (autoFire && OnTarget);
            _gun.Tick(dt, trigger, OnTarget ? (LeadPoint - _unit.Position).normalized : _unit.Forward);

            if (Missiles >= MaxMissiles) return;
            _reload += dt;
            if (_reload < MissileReload) return;
            _reload = 0f;
            Missiles++;
        }

        public bool TryLaunchMissile()
        {
            if (Missiles <= 0 || !Lock.IsLocked || !Lock.Target.IsAlive) return false;
            Missiles--;
            _field.LaunchMissile(_unit, Lock.Target, _missileDamage);
            return true;
        }

        public void ClearTarget()
        {
            Target = null;
            OnTarget = InRange = false;
            Lock.Reset();
        }

        private float AngleTo(Vector3 point) => Vector3.Angle(_unit.Forward, point - _unit.Position);
        private float DistanceTo(CombatUnit unit) => Vector3.Distance(_unit.Position, unit.Position);

        private void SelectTarget()
        {
            CombatUnit best = null;
            float bestScore = float.MaxValue;
            for (int i = 0; i < _enemies.Count; i++)
            {
                var enemy = _enemies[i];
                if (!enemy.IsAlive) continue;
                float distance = DistanceTo(enemy);
                float angle = AngleTo(enemy.Position);
                if (distance > TargetRange || angle > TargetAngle) continue;
                float score = angle + distance * 0.02f - (enemy == Target ? TargetSwitchMargin : 0f);
                if (score >= bestScore) continue;
                best = enemy;
                bestScore = score;
            }
            Target = best;
        }

        private void UpdateAim()
        {
            OnTarget = InRange = false;
            if (Target == null || DistanceTo(Target) > GunRange) return;
            InRange = CombatMath.TryGetLeadPoint(_unit.Position, _unit.Velocity, Target.Position, Target.Velocity,
                CombatField.BulletSpeed, out Vector3 lead);
            LeadPoint = lead;
            OnTarget = InRange && AngleTo(lead) <= AssistAngle;
        }

        private CombatUnit LockCandidate()
        {
            if (Target == null) return null;
            return AngleTo(Target.Position) <= LockAngle && DistanceTo(Target) <= LockRange ? Target : null;
        }
    }
}
