using UnityEngine;

namespace UcakOyunu.Combat
{
    /// <summary>Hedefi izleyen füze. Dönüş hızı sınırlıdır; keskin dönen hedef kurtulabilir.</summary>
    public sealed class Missile : MonoBehaviour
    {
        [SerializeField] private float startBoost = 40f;
        [SerializeField] private float maxSpeed = 240f;
        [SerializeField] private float acceleration = 160f;
        [Tooltip("derece/sn")]
        [SerializeField] private float turnRate = 110f;
        [SerializeField] private float lifetime = 6f;
        [SerializeField] private float blastRadius = 9f;

        private CombatField _field;
        private CombatUnit _owner;
        private CombatUnit _target;
        private float _damage;
        private float _speed;
        private float _age;

        public void Launch(CombatField field, CombatUnit owner, CombatUnit target, float damage)
        {
            _field = field;
            _owner = owner;
            _target = target;
            _damage = damage;
            _speed = owner.Aircraft.Speed + startBoost;
            transform.SetPositionAndRotation(owner.Position + owner.Forward * 4f - owner.transform.up * 1.4f, owner.transform.rotation);
            foreach (var trail in GetComponentsInChildren<TrailRenderer>()) trail.Clear();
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

        private void Explode(bool hit)
        {
            _field.Effects.Explosion(transform.position);
            if (hit && _owner != null) _field.ReportHit(_owner, _target, _damage);
            Destroy(gameObject);
        }
    }
}
