using UcakOyunu.Flight;
using UnityEngine;

namespace UcakOyunu.Combat
{
    /// <summary>
    /// Hedefi izleyen füze. Dönüş hızı sınırlıdır; keskin dönen hedef kurtulabilir.
    /// Görünüm: roket alevi (afterburner alevinin kısa hali), motor parlaması, yol boyunca bırakılan beyaz duman
    /// (sahnedeki ortak sistemde: füze patlasa da iz havada dağılarak kaybolur).
    /// </summary>
    public sealed class Missile : MonoBehaviour
    {
        [SerializeField] private float startBoost = 40f;
        [SerializeField] private float maxSpeed = 240f;
        [SerializeField] private float acceleration = 160f;
        [Tooltip("derece/sn")]
        [SerializeField] private float turnRate = 110f;
        [SerializeField] private float lifetime = 6f;
        [SerializeField] private float blastRadius = 9f;

        [Header("Görünüm")]
        [SerializeField] private AfterburnerFlame motor;
        [Tooltip("Motor ışığı: kameraya dönük parlama dörtgeni")]
        [SerializeField] private Transform glow;
        [Tooltip("Duman izi aralığı (m)")]
        [SerializeField] private float smokeSpacing = 2.6f;

        private CombatField _field;
        private CombatUnit _owner;
        private CombatUnit _target;
        private float _damage;
        private float _speed;
        private float _age;
        private float _smokeCarry;
        private float _glowSize = -1f;

        public void Launch(CombatField field, CombatUnit owner, CombatUnit target, float damage)
        {
            _field = field;
            _owner = owner;
            _target = target;
            _damage = damage;
            _speed = owner.Aircraft.Speed + startBoost;
            transform.SetPositionAndRotation(owner.Position + owner.Forward * 4f - owner.transform.up * 1.4f, owner.transform.rotation);
            if (glow != null && _glowSize < 0f) _glowSize = glow.localScale.x;
            _smokeCarry = 0f;
            if (field.Effects != null) field.Effects.Launch(transform.position, transform.forward * _speed);
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            _age += dt;
            if (_age >= lifetime)
            {
                Explode(false);
                return;
            }

            _speed = Mathf.MoveTowards(_speed, Mathf.Max(maxSpeed, _speed), acceleration * dt);
            bool hasTarget = _target != null && _target.IsAlive;
            if (hasTarget)
            {
                // Füzenin hızı atıcınınkini zaten içerir → önleme hesabında atıcı duruyor sayılır.
                CombatMath.TryGetLeadPoint(transform.position, Vector3.zero, _target.Position, _target.Velocity, _speed, out Vector3 aim);
                var wanted = Quaternion.LookRotation(aim - transform.position);
                transform.rotation = Quaternion.RotateTowards(transform.rotation, wanted, turnRate * dt);
            }

            Vector3 from = transform.position;
            Vector3 to = from + transform.forward * (_speed * dt);
            transform.position = to;
            Exhaust(dt, from, to);

            if (hasTarget && CombatMath.SegmentHitsSphere(from, to, _target.Position, blastRadius))
            {
                Explode(true);
            }
            else if (CombatField.HitsObstacle(from, to, out Vector3 point))
            {
                transform.position = point;
                Explode(false);
            }
        }

        /// <summary>Roket alevi, titreyen motor ışığı, yol boyunca beyaz duman (ilk metrelerde sıcak, sonra genişleyip dağılır).</summary>
        private void Exhaust(float dt, Vector3 from, Vector3 to)
        {
            if (motor != null) motor.Tick(dt, 1f, true, true);
            if (glow != null) glow.localScale = Vector3.one * (_glowSize * Random.Range(0.85f, 1.15f));
            if (_field == null || _field.Effects == null) return;
            Vector3 back = -transform.forward * 1.9f; // lülenin arkası
            // Gerçek füze izi: dibinde 2 m, dağılırken 10 m genişliğe ulaşır, havada 5-7 sn kalır.
            VfxEmit.Along(_field.Effects.MissileSmoke, from + back, to + back, smokeSpacing, ref _smokeCarry,
                Vector3.up * 0.5f, 0.9f, 1.1f, Random.Range(5f, 7f), new Color(0.95f, 0.95f, 0.93f, 0.6f));
        }

        private void Explode(bool hit)
        {
            _field.Effects.Explosion(transform.position);
            if (hit && _owner != null) _field.ReportHit(_owner, _target, _damage);
            Destroy(gameObject);
        }
    }
}
