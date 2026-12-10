using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace UcakOyunu.Combat
{
    /// <summary>
    /// Savaş alanı: uçakların listesi, mermiler ve füzeler. Mermiler havuzludur ve çarpışması elle hesaplanır
    /// (hızlı mermiler fizik motorunda hedefin içinden geçebilir, üstelik mobilde pahalıdır).
    /// </summary>
    public sealed class CombatField : MonoBehaviour
    {
        public const float BulletSpeed = 420f;
        public const float BulletRange = 520f;
        private const int Capacity = 96;

        [SerializeField] private CombatEffects effects;
        [SerializeField] private Mesh tracerMesh;
        [SerializeField] private Material playerTracer;
        [SerializeField] private Material enemyTracer;
        [SerializeField] private Vector3 tracerScale = new Vector3(0.22f, 0.22f, 8f);
        [Tooltip("Sahnedeki kapalı füze kalıbı")]
        [SerializeField] private Missile missileTemplate;

        private struct Bullet
        {
            public bool active;
            public Vector3 position, velocity;
            public float life, damage;
            public CombatUnit owner;
            public Transform view;
            public MeshRenderer renderer;
        }

        private readonly List<CombatUnit> _units = new List<CombatUnit>();
        private Bullet[] _bullets;
        private int _next;

        /// <summary>Mermi ya da füze isabet etti: saldıran, hedef.</summary>
        public event Action<CombatUnit, CombatUnit> HitLanded;

        public CombatEffects Effects => effects;

        private void Awake()
        {
            _bullets = new Bullet[Capacity];
            for (int i = 0; i < Capacity; i++)
            {
                var go = new GameObject("Bullet");
                go.transform.SetParent(transform, false);
                go.transform.localScale = tracerScale;
                go.AddComponent<MeshFilter>().sharedMesh = tracerMesh;
                var view = go.AddComponent<MeshRenderer>();
                view.shadowCastingMode = ShadowCastingMode.Off;
                view.receiveShadows = false;
                go.SetActive(false);
                _bullets[i].view = go.transform;
                _bullets[i].renderer = view;
            }
        }

        public void Add(CombatUnit unit) => _units.Add(unit);
        public void Remove(CombatUnit unit) => _units.Remove(unit);

        public void Fire(CombatUnit owner, Vector3 position, Vector3 direction, float damage)
        {
            ref var b = ref _bullets[_next];
            _next = (_next + 1) % Capacity;
            b.active = true;
            b.position = position;
            b.velocity = direction * BulletSpeed + owner.Velocity;
            b.life = BulletRange / BulletSpeed;
            b.damage = damage;
            b.owner = owner;
            b.renderer.sharedMaterial = owner.Team == CombatTeam.Player ? playerTracer : enemyTracer;
            Place(ref b);
            b.view.gameObject.SetActive(true);
        }

        public void LaunchMissile(CombatUnit owner, CombatUnit target, float damage)
        {
            var missile = Instantiate(missileTemplate, transform);
            missile.gameObject.SetActive(true);
            missile.Launch(this, owner, target, damage);
        }

        public void ReportHit(CombatUnit attacker, CombatUnit target, float damage)
        {
            if (!target.IsAlive) return;
            target.TakeDamage(damage, attacker);
            HitLanded?.Invoke(attacker, target);
        }

        /// <summary>Zemin ya da engel (uçaklar hariç) from-to arasında mı.</summary>
        public static bool HitsObstacle(Vector3 from, Vector3 to, out Vector3 point)
        {
            bool hit = Physics.Linecast(from, to, out var info, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) &&
                       info.rigidbody == null;
            point = hit ? info.point : to;
            return hit;
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f) return;
            for (int i = 0; i < _bullets.Length; i++)
                if (_bullets[i].active) Step(ref _bullets[i], dt);
        }

        private void Step(ref Bullet b, float dt)
        {
            Vector3 from = b.position;
            Vector3 to = from + b.velocity * dt;
            b.life -= dt;

            if (b.owner == null || b.life <= 0f)
            {
                Stop(ref b);
                return;
            }

            for (int i = 0; i < _units.Count; i++)
            {
                var unit = _units[i];
                if (unit.Team == b.owner.Team || !unit.IsAlive) continue;
                if (!CombatMath.SegmentHitsSphere(from, to, unit.Position, unit.HitRadius)) continue;
                effects.Sparks(unit.Position);
                Stop(ref b);
                ReportHit(b.owner, unit, b.damage); // liste değişebilir → hemen çık
                return;
            }

            if (HitsObstacle(from, to, out Vector3 point))
            {
                effects.Sparks(point);
                Stop(ref b);
                return;
            }

            b.position = to;
            Place(ref b);
        }

        private static void Place(ref Bullet b) =>
            b.view.SetPositionAndRotation(b.position, Quaternion.LookRotation(b.velocity));

        private static void Stop(ref Bullet b)
        {
            b.active = false;
            b.view.gameObject.SetActive(false);
        }
    }
}
