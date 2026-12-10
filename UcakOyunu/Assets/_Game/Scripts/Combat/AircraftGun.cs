using UnityEngine;

namespace UcakOyunu.Combat
{
    /// <summary>Makineli: kanatlardan sırayla ateş eder. Atış hızı ve hasar uçağın Ateş statından gelir.</summary>
    public sealed class AircraftGun : MonoBehaviour
    {
        private static readonly Vector3 Muzzle = new Vector3(1.7f, -0.2f, 4.5f);

        private CombatUnit _unit;
        private CombatField _field;
        private float _interval;
        private float _damage;
        private float _spread;
        private float _cooldown;
        private bool _right;

        public static AircraftGun Attach(CombatUnit unit, CombatField field, float fireRate, float damage, float spreadDegrees)
        {
            var gun = unit.gameObject.AddComponent<AircraftGun>();
            gun._unit = unit;
            gun._field = field;
            gun._interval = 1f / Mathf.Max(0.1f, fireRate);
            gun._damage = damage;
            gun._spread = spreadDegrees;
            return gun;
        }

        public void Tick(float dt, bool trigger, Vector3 direction)
        {
            _cooldown -= dt;
            if (!trigger || _cooldown > 0f) return;
            _cooldown = _interval;
            _right = !_right;
            var offset = new Vector3(_right ? Muzzle.x : -Muzzle.x, Muzzle.y, Muzzle.z);
            _field.Fire(_unit, transform.TransformPoint(offset), CombatMath.Spread(direction, _spread), _damage);
        }
    }
}
