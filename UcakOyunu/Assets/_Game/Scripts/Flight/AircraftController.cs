using System;
using UcakOyunu.Data;
using UnityEngine;

namespace UcakOyunu.Flight
{
    /// <summary>
    /// Arcade uçuş modeli. Statları <see cref="FlightTuning"/> ile fiziğe çevirir ve Rigidbody'yi sürer.
    /// Uçak her zaman burnunun baktığı yöne gider; hız, ivme, dönüş oranları uçağın statlarından gelir.
    /// </summary>
    [RequireComponent(typeof(Rigidbody))]
    [DisallowMultipleComponent]
    public sealed class AircraftController : MonoBehaviour, IAircraftVisualState
    {
        [SerializeField] private FlightTuning tuning;
        [SerializeField] private AircraftData data;
        [Tooltip("IFlightInput uygulayan bileşen (ör. PlayerFlightInput). Boşsa üst objelerde aranır.")]
        [SerializeField] private MonoBehaviour inputSource;
        [Tooltip("Kalkışta azami hızın bu oranıyla başlar")]
        [Range(0f, 1f)] [SerializeField] private float startSpeedFraction = 0.7f;
        [Tooltip("Kanat düzeltme yardımı (ayarlardan kapatılabilir)")]
        [SerializeField] private bool autoLevelAssist = true;
        [Tooltip("Bu katmanlardaki çarpışmalar kaza sayılır")]
        [SerializeField] private LayerMask crashLayers = ~0;

        private Rigidbody _body;
        private IFlightInput _input = NullFlightInput.Instance;
        private FlightParams _params;
        private AircraftStats _stats;
        private float _speed;
        private float _boostEnergy = 1f;
        private bool _boosting;
        private bool _initialized;

        // Pistte: kalkışta azami hızın bu oranında burun kaldırılabilir; oyuncu çekmezse biraz sonra kendiliğinden kalkar.
        private const float LiftoffSpeedFraction = 0.45f;
        private const float AutoLiftSpeedFraction = 0.65f;
        private const float LiftoffPitch = 9f;
        private const float GroundTurnRate = 45f;
        private const float RollOutTime = 2.5f;
        private float _groundY;
        private bool _rollingOut;
        private float _rollOutRate;

        public event Action<Collision> Crashed;
        public event Action<bool> BoostStateChanged;

        public AircraftData Data => data;
        public FlightTuning Tuning => tuning;
        public AircraftStats Stats => _stats;
        public FlightParams Params => _params;
        public IFlightInput Input => _input;
        public float Speed => _speed;
        /// <summary>0..1 (boost dahil olmayan azami hıza göre).</summary>
        public float Speed01 => _params.maxSpeed > 0f ? Mathf.Clamp01(_speed / _params.maxSpeed) : 0f;
        public float BoostEnergy01 => _boostEnergy;
        public bool IsBoosting => _boosting;
        public bool IsCrashed { get; private set; }
        /// <summary>Pistte, tekerleklerin üstünde.</summary>
        public bool IsGrounded { get; private set; }
        /// <summary>Dikey hız (m/s, yukarı +).</summary>
        public float VerticalSpeed => IsCrashed || IsGrounded ? 0f : transform.forward.y * _speed;
        public float Altitude => transform.position.y;
        public int DisplaySpeed => tuning != null ? tuning.ToDisplaySpeed(_speed) : Mathf.RoundToInt(_speed * 3.6f);

        public bool AutoLevelAssist
        {
            get => autoLevelAssist;
            set => autoLevelAssist = value;
        }

        private void Awake()
        {
            _body = GetComponent<Rigidbody>();
            _body.useGravity = false;
            _body.interpolation = RigidbodyInterpolation.Interpolate;
            _body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            _body.angularDamping = 0f;

            if (_input == NullFlightInput.Instance)
            {
                var source = inputSource as IFlightInput ?? GetComponentInParent<IFlightInput>();
                if (source != null) _input = source;
            }
        }

        private void Start()
        {
            if (!_initialized && tuning != null && data != null)
                Initialize(data, data.baseStats, tuning, _input);
        }

        /// <summary>Uçağı verilen statlarla hazırlar (yükseltmeler uygulanmış statlar verilmeli).</summary>
        public void Initialize(AircraftData aircraft, AircraftStats stats, FlightTuning flightTuning, IFlightInput input)
        {
            data = aircraft;
            tuning = flightTuning != null ? flightTuning : tuning;
            if (tuning == null)
            {
                Debug.LogError($"[{nameof(AircraftController)}] FlightTuning atanmamış.", this);
                enabled = false;
                return;
            }

            _stats = stats.Clamped();
            _params = tuning.Evaluate(_stats);
            _input = input ?? NullFlightInput.Instance;
            _speed = _params.maxSpeed * startSpeedFraction;
            _boostEnergy = 1f;
            _boosting = false;
            IsCrashed = false;
            IsGrounded = false;
            _rollingOut = false;
            _body.useGravity = false;
            _body.linearVelocity = transform.forward * _speed;
            _body.angularVelocity = Vector3.zero;
            _initialized = true;
        }

        public void SetInput(IFlightInput input) => _input = input ?? NullFlightInput.Instance;

        private void FixedUpdate()
        {
            if (!_initialized || IsCrashed) return;

            float dt = Time.fixedDeltaTime;
            if (IsGrounded)
            {
                UpdateGround(dt);
                return;
            }
            UpdateBoost(dt);
            UpdateSpeed(dt);
            UpdateRotation(dt);

            _body.linearVelocity = transform.forward * _speed;
            _body.angularVelocity = Vector3.zero;
        }

        private void UpdateBoost(float dt)
        {
            bool wantsBoost = _input.Boost;
            bool next = _boosting;

            if (_boosting)
            {
                _boostEnergy -= dt / Mathf.Max(0.1f, _params.boostDuration);
                if (_boostEnergy <= 0f || !wantsBoost)
                {
                    _boostEnergy = Mathf.Max(0f, _boostEnergy);
                    next = false;
                }
            }
            else
            {
                _boostEnergy = Mathf.Min(1f, _boostEnergy + tuning.boostRechargePerSecond * dt);
                if (wantsBoost && _boostEnergy >= tuning.boostMinimumToStart) next = true;
            }

            if (next != _boosting)
            {
                _boosting = next;
                BoostStateChanged?.Invoke(_boosting);
            }
        }

        private void UpdateSpeed(float dt)
        {
            float throttle = Mathf.Clamp01(_input.Throttle);
            float cruise = _params.maxSpeed * Mathf.Lerp(tuning.minThrottleSpeedFraction, 1f, throttle);
            float target = _boosting ? _params.maxSpeed * tuning.boostSpeedMultiplier : cruise;

            float rate = target > _speed
                ? _params.acceleration * (_boosting ? tuning.boostAccelerationMultiplier : 1f)
                : _params.deceleration;
            _speed = Mathf.MoveTowards(_speed, target, rate * dt);

            // Dalışta hızlan, tırmanışta yavaşla.
            _speed -= transform.forward.y * tuning.gravitySpeedEffect * dt;

            float minSpeed = _params.maxSpeed * tuning.minThrottleSpeedFraction * 0.8f;
            float maxSpeed = _params.maxSpeed * tuning.boostSpeedMultiplier * 1.1f;
            _speed = Mathf.Clamp(_speed, minSpeed, maxSpeed);
        }

        private void UpdateRotation(float dt)
        {
            Vector2 steer = Vector2.ClampMagnitude(_input.Steer, 1f);
            float yawInput = Mathf.Clamp(_input.Yaw, -1f, 1f);
            float maneuver = tuning.ManeuverFactor(Speed01);

            // Yerel eksenlerde: +X burnu aşağı, +Z sola yatırır, +Y sağa çevirir.
            float pitch = -steer.y * _params.pitchRate * maneuver;
            float roll = -steer.x * _params.rollRate * maneuver;
            float yaw = yawInput * _params.yawRate * maneuver;

            Vector3 forward = transform.forward;
            bool nearVertical = Mathf.Abs(forward.y) > 0.95f;

            if (autoLevelAssist && Mathf.Abs(steer.x) < 0.1f && !nearVertical)
            {
                // Sağa yatıkken açı negatif; düzeltmek için sola (+Z) yatır.
                float bankAngle = CurrentBankAngle();
                roll += Mathf.Clamp(-bankAngle * tuning.autoLevelStrength, -_params.rollRate, _params.rollRate) *
                        (1f - Mathf.Abs(steer.x) * 10f);
            }

            Quaternion local = Quaternion.Euler(pitch * dt, yaw * dt, roll * dt);
            Quaternion rotation = _body.rotation * local;

            // Yatışla koordineli dönüş (dünya Y ekseni etrafında): sağa yatınca sağa döner.
            if (!nearVertical)
            {
                float rightY = (rotation * Vector3.right).y; // sağ kanat aşağıdaysa negatif
                float bankYaw = -rightY * _params.bankTurnRate * maneuver * dt;
                rotation = Quaternion.AngleAxis(bankYaw, Vector3.up) * rotation;
            }

            _body.MoveRotation(rotation);
        }

        // ---------------- Pist: kalkış ve iniş ----------------

        /// <summary>Uçağı pistte, durur halde kalkışa hazırlar.</summary>
        /// <param name="groundY">Yerdeyken uçak merkezinin yüksekliği.</param>
        public void PlaceOnGround(float groundY)
        {
            _groundY = groundY;
            _speed = 0f;
            _rollingOut = false;
            IsGrounded = true;
            _body.linearVelocity = Vector3.zero;
        }

        /// <summary>Uçak piste değdi. <paramref name="stop"/> ise yavaşlayıp durur, değilse hızlanıp yeniden kalkar.</summary>
        public void TouchDown(float groundY, bool stop)
        {
            _groundY = groundY;
            _rollingOut = stop;
            _rollOutRate = _speed / RollOutTime;
            IsGrounded = true;
            if (!_boosting) return;
            _boosting = false;
            BoostStateChanged?.Invoke(false);
        }

        /// <summary>Pistte duran uçağı yeniden kalkışa geçirir.</summary>
        public void BeginTakeoff() => _rollingOut = false;

        private void UpdateGround(float dt)
        {
            if (_rollingOut) _speed = Mathf.MoveTowards(_speed, 0f, _rollOutRate * dt);
            else _speed = Mathf.MoveTowards(_speed, _params.maxSpeed * AutoLiftSpeedFraction,
                _params.acceleration * Mathf.Clamp01(_input.Throttle) * dt);

            // Kanatlar ve burun düzelir; direksiyon yalnızca yönü değiştirir.
            Vector2 steer = Vector2.ClampMagnitude(_input.Steer, 1f);
            float turn = Mathf.Clamp(steer.x + _input.Yaw, -1f, 1f) * GroundTurnRate * Mathf.InverseLerp(0f, 8f, _speed) * dt;
            Vector3 heading = Vector3.ProjectOnPlane(transform.forward, Vector3.up).normalized;
            if (heading.sqrMagnitude < 0.5f) heading = Vector3.forward;
            heading = Quaternion.AngleAxis(turn, Vector3.up) * heading;
            _body.MoveRotation(Quaternion.RotateTowards(_body.rotation, Quaternion.LookRotation(heading), 90f * dt));
            _body.linearVelocity = heading * _speed + Vector3.up * ((_groundY - _body.position.y) * 6f);
            _body.angularVelocity = Vector3.zero;

            if (_rollingOut) return;
            bool pulled = steer.y > 0.2f && _speed >= _params.maxSpeed * LiftoffSpeedFraction;
            if (!pulled && _speed < _params.maxSpeed * AutoLiftSpeedFraction - 0.1f) return;
            IsGrounded = false;
            _body.MoveRotation(Quaternion.LookRotation(heading) * Quaternion.Euler(-LiftoffPitch, 0f, 0f));
        }

        /// <summary>Ufka göre yatış açısı (derece). Sağa yatıkken negatif.</summary>
        public float CurrentBankAngle()
        {
            Vector3 forward = transform.forward;
            Vector3 levelUp = Vector3.ProjectOnPlane(Vector3.up, forward);
            if (levelUp.sqrMagnitude < 1e-4f) return 0f;
            return Vector3.SignedAngle(transform.up, levelUp.normalized, forward) * -1f;
        }

        private void OnCollisionEnter(Collision collision)
        {
            if (IsCrashed || !_initialized) return;
            if ((crashLayers.value & (1 << collision.gameObject.layer)) == 0) return;
            Crash(collision);
        }

        /// <summary>Uçağı düşürür (çarpışma, can bitmesi vb.).</summary>
        public void Crash(Collision collision = null)
        {
            if (IsCrashed) return;
            IsCrashed = true;
            IsGrounded = false;
            _speed = 0f; // HUD hız göstergesi kaza anında sıfırlanır
            if (_boosting)
            {
                _boosting = false;
                BoostStateChanged?.Invoke(false);
            }
            _body.useGravity = true;
            _body.linearVelocity *= 0.35f;
            Crashed?.Invoke(collision);
        }

        /// <summary>Kazadan sonra "Devam et" için uçağı verilen noktada yeniden başlatır.</summary>
        public void Revive(Vector3 position, Quaternion rotation)
        {
            transform.SetPositionAndRotation(position, rotation);
            _body.position = position;
            _body.rotation = rotation;
            Initialize(data, _stats, tuning, _input);
        }
    }
}
