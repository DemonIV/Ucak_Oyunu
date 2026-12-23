using UcakOyunu.Flight;
using UcakOyunu.World;
using UnityEngine;

namespace UcakOyunu.Combat
{
    /// <summary>
    /// Düşman pilotu: oyuncuyla aynı uçuş fiziğini joystick girdisiyle sürer.
    /// Dolan (saldırı sırası bekler) → Saldır (önleme noktasına uç, kısa atışlar) → Çekil (uzaklaş) → Dolan.
    /// Beceri (0..1): tepki hızı, dönüş sertliği, atış sıklığı.
    /// </summary>
    public sealed class EnemyPilot : MonoBehaviour, IFlightInput
    {
        public enum PilotState { Loiter, Attack, BreakOff }

        private const float LoiterRadius = 420f;
        private const float BreakDistance = 95f;
        private const float FireRange = 380f;
        private const float FireAngle = 8f;
        private const float MinAltitude = 110f;
        private const float MaxAltitude = 620f;

        private CombatUnit _unit;
        private CombatUnit _target;
        private AircraftGun _gun;
        private AttackSlots _slots;
        private Vector3 _arenaCenter;
        private float _arenaRadius;
        private float _skill;
        private System.Random _random;

        private float _side;
        private float _thinkTimer;
        private float _stateUntil;
        private float _evadeReadyAt;
        private float _burstTimer;
        private bool _bursting;
        private Vector3 _desired;
        private Vector3 _breakDirection;

        public PilotState State { get; private set; }
        public Vector2 Steer { get; private set; }
        public float Yaw => 0f;
        public float Throttle { get; private set; } = 1f;
        public bool Boost => false;
        public bool Fire => _bursting;

        public static EnemyPilot Attach(CombatUnit unit, CombatUnit target, AircraftGun gun, AttackSlots slots, float skill,
            Vector3 arenaCenter, float arenaRadius, int seed)
        {
            var pilot = unit.gameObject.AddComponent<EnemyPilot>();
            pilot._unit = unit;
            pilot._target = target;
            pilot._gun = gun;
            pilot._slots = slots;
            pilot._skill = Mathf.Clamp01(skill);
            pilot._arenaCenter = arenaCenter;
            pilot._arenaRadius = arenaRadius;
            pilot._random = new System.Random(seed);
            pilot._side = pilot._random.Next(2) == 0 ? -1f : 1f;
            pilot._desired = unit.Forward;
            unit.Hit += pilot.OnHit;
            unit.Died += pilot.OnDied;
            unit.Aircraft.AutoLevelAssist = false; // yatışı pilot yönetir
            unit.Aircraft.SetInput(pilot);
            return pilot;
        }

        private void OnDestroy() => _slots?.Release(this);

        private void OnDied(CombatUnit _)
        {
            _slots.Release(this);
            _bursting = false;
            Steer = Vector2.zero;
            enabled = false;
        }

        private void OnHit(CombatUnit attacker, float damage)
        {
            if (Time.time < _evadeReadyAt || State == PilotState.BreakOff) return;
            if (Range(0f, 1f) > Mathf.Lerp(0.08f, 0.35f, _skill)) return;
            _evadeReadyAt = Time.time + 5f;
            StartBreakOff();
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f) return;

            _thinkTimer -= dt;
            if (_thinkTimer <= 0f)
            {
                _thinkTimer = Mathf.Lerp(0.3f, 0.1f, _skill);
                Think();
            }

            Steer = Vector2.ClampMagnitude(PilotSteering.Toward(_unit.Aircraft, _desired), Mathf.Lerp(0.4f, 0.95f, _skill));
            UpdateGun(dt);
        }

        // ---------------- Karar ----------------

        private void Think()
        {
            UpdateState();
            Throttle = Mathf.Lerp(0.5f, 0.9f, _skill); // gezinirken yavaş → oyuncu kuyruğa girebilsin
            switch (State)
            {
                case PilotState.Attack:
                    AttackRun();
                    break;
                case PilotState.BreakOff:
                    // Düz ve yavaş kaçış: oyuncunun kuyruğa girip vurabileceği pencere.
                    _desired = _breakDirection;
                    Throttle = Mathf.Lerp(0.3f, 0.75f, _skill);
                    break;
                default:
                    Loiter();
                    break;
            }
            StaySafe();
        }

        private void UpdateState()
        {
            switch (State)
            {
                case PilotState.BreakOff:
                    if (Time.time >= _stateUntil) State = PilotState.Loiter;
                    break;
                case PilotState.Loiter:
                    if (!_target.IsAlive || !_slots.TryTake(this)) break;
                    State = PilotState.Attack;
                    _stateUntil = Time.time + Range(6f, 10f);
                    break;
                case PilotState.Attack:
                    if (!_target.IsAlive)
                    {
                        _slots.Release(this);
                        State = PilotState.Loiter;
                    }
                    else if (Time.time >= _stateUntil || Vector3.Distance(_unit.Position, _target.Position) < BreakDistance)
                    {
                        StartBreakOff();
                    }
                    break;
            }
        }

        private void StartBreakOff()
        {
            _slots.Release(this); // sıra başkasına geçsin
            State = PilotState.BreakOff;
            _stateUntil = Time.time + Range(4f, 7f) * Mathf.Lerp(1.2f, 0.7f, _skill);
            _side = Range(0f, 1f) < 0.5f ? -1f : 1f;
            Vector3 forward = Flat(_unit.Forward, Vector3.forward);
            _breakDirection = Quaternion.AngleAxis(_side * Range(40f, 100f), Vector3.up) * forward
                              + Vector3.up * Mathf.Clamp((_arenaCenter.y - _unit.Position.y) / 500f + Range(-0.15f, 0.15f), -0.4f, 0.4f);
        }

        private void AttackRun()
        {
            _desired = LeadPoint() - _unit.Position;
            float distance = _desired.magnitude;

            // Kuyruktaysa yavaşla, öne geçme.
            bool behindTarget = Vector3.Dot(_target.Forward, _desired / Mathf.Max(1f, distance)) > 0.4f;
            if (behindTarget && distance < 220f) Throttle = 0.35f;
            else if (distance > 500f) Throttle = 1f;
        }

        private void Loiter()
        {
            Vector3 center = _target.IsAlive ? _target.Position : _arenaCenter;
            Vector3 radial = Flat(_unit.Position - center, -_unit.Forward);
            Vector3 point = center + Quaternion.AngleAxis(_side * 35f, Vector3.up) * radial * LoiterRadius;
            point.y = Mathf.Clamp(center.y + 40f, MinAltitude + 60f, MaxAltitude - 60f);
            point.y = Mathf.Max(point.y, MapEnvironment.GroundHeight(point.x, point.z) + MinAltitude + 80f);
            _desired = point - _unit.Position;
        }

        /// <summary>Savaş alanından çıkma, yere/engele çarpma.</summary>
        private void StaySafe()
        {
            Vector3 position = _unit.Position;
            Vector3 toCenter = _arenaCenter - position;
            if (new Vector2(toCenter.x, toCenter.z).magnitude > _arenaRadius) _desired = toCenter;

            _desired.Normalize();
            // Taban irtifası zemine göre (dağlık haritalar); 2 sn ilerideki zemin de hesaba katılır.
            Vector3 ahead = position + _unit.Forward * (_unit.Aircraft.Speed * 2f);
            float ground = Mathf.Max(0f, MapEnvironment.GroundHeight(position.x, position.z),
                MapEnvironment.GroundHeight(ahead.x, ahead.z));
            float altitude = position.y - ground;
            if (altitude < MinAltitude) _desired.y = Mathf.Max(_desired.y, 0.35f);
            else if (altitude < MinAltitude + 70f) _desired.y = Mathf.Max(_desired.y, -0.1f);
            else if (position.y > Mathf.Max(MaxAltitude, ground + MinAltitude + 220f)) _desired.y = Mathf.Min(_desired.y, -0.25f);

            Vector3 start = position + _unit.Forward * 8f;
            if (!Physics.SphereCast(start, 9f, _unit.Forward, out var hit, _unit.Aircraft.Speed * 2f,
                    Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) || hit.rigidbody != null) return;

            Vector3 forward = Flat(_unit.Forward, Vector3.forward);
            Vector3 right = Vector3.Cross(Vector3.up, forward);
            float away = Vector3.Dot(hit.collider.bounds.center - position, right) > 0f ? -1f : 1f;
            _desired = forward + right * (away * 1.2f) + Vector3.up * 0.5f;
        }

        // ---------------- Ateş ----------------

        private void UpdateGun(float dt)
        {
            bool canFire = false;
            Vector3 direction = _unit.Forward;
            if (State == PilotState.Attack && _target.IsAlive &&
                Vector3.Distance(_unit.Position, _target.Position) < FireRange)
            {
                Vector3 lead = LeadPoint() - _unit.Position;
                if (Vector3.Angle(_unit.Forward, lead) < FireAngle)
                {
                    canFire = true;
                    direction = lead.normalized;
                }
            }

            // Kısa atışlar: ateş / bekle.
            _burstTimer -= dt;
            if (_burstTimer <= 0f)
            {
                _bursting = !_bursting;
                _burstTimer = _bursting ? Mathf.Lerp(0.5f, 1.2f, _skill) : Mathf.Lerp(2.2f, 0.8f, _skill);
            }
            _gun.Tick(dt, canFire && _bursting, direction);
        }

        private Vector3 LeadPoint()
        {
            CombatMath.TryGetLeadPoint(_unit.Position, _unit.Velocity, _target.Position, _target.Velocity,
                CombatField.BulletSpeed, out Vector3 point);
            return point;
        }

        // ---------------- Yardımcılar ----------------

        private float Range(float min, float max) => min + (float)_random.NextDouble() * (max - min);

        private static Vector3 Flat(Vector3 v, Vector3 fallback)
        {
            v.y = 0f;
            if (v.sqrMagnitude < 1e-3f) v = new Vector3(fallback.x, 0f, fallback.z);
            return v.sqrMagnitude < 1e-3f ? Vector3.forward : v.normalized;
        }
    }
}
