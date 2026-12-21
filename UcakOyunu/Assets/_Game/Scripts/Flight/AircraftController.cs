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

        // Kumanda ataleti: anlık dönüş hızları (derece/sn; x yunuslama + burun aşağı, y sapma, z yatış + sola).
        private Vector3 _rates;
        private AerobaticPhase[] _phases = System.Array.Empty<AerobaticPhase>();
        private int _phase;
        private float _phaseLeft;
        private float _aerobaticReadyAt;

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
        /// <summary>Akrobasi başladı (HUD adını gösterir).</summary>
        public event Action<Aerobatic> AerobaticStarted;
        /// <summary>Akrobasi yapılamadı (Split-S için aşağıda yer yok).</summary>
        public event Action<Aerobatic> AerobaticRefused;

        /// <summary>Süren akrobasi (yoksa None): bu sırada joystick devre dışı.</summary>
        public Aerobatic CurrentAerobatic { get; private set; }
        /// <summary>Tutunma kaybı: hız çok düştü, burun düşüyor, kumanda zayıf.</summary>
        public bool IsStalled { get; private set; }
        /// <summary>Anlık dönüş hızları (derece/sn): x yunuslama (+ aşağı), y sapma, z yatış (+ sola).</summary>
        public Vector3 AngularRates => _rates;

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
            _rates = Vector3.zero;
            CurrentAerobatic = Aerobatic.None;
            IsStalled = false;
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
            if (_input is IManeuverInput maneuvers && maneuvers.ConsumeManeuver())
                TryStartAerobatic(FlightManeuvers.Choose(_input.Steer, out int side), side);
            UpdateSpeed(dt);
            if (CurrentAerobatic != Aerobatic.None) UpdateAerobatic(dt);
            else UpdateRotation(dt);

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
            // Sert çekiş hız yer: dönüşte enerji kaybı (boost ve dalışla geri kazanılır).
            float load = _params.pitchRate > 0f ? Mathf.Abs(_rates.x) / _params.pitchRate : 0f;
            target *= FlightManeuvers.TurnSpeedFactor(load, tuning.turnSpeedLoss);

            float rate = _params.deceleration;
            if (target > _speed)
            {
                // İtki hedefe yaklaştıkça azalır ve tırmanışta zayıflar: dik tırmanış hız yer, fren + dik tırmanış tutunma kaybettirir.
                float band = Mathf.Max(1f, _params.maxSpeed * tuning.thrustTaperFraction);
                float climb = 1f - tuning.climbThrustLoss * Mathf.Max(0f, transform.forward.y);
                rate = _params.acceleration * (_boosting ? tuning.boostAccelerationMultiplier : 1f) *
                       Mathf.Clamp01((target - _speed) / band) * climb;
            }
            _speed = Mathf.MoveTowards(_speed, target, rate * dt);

            // Dalışta hızlan, tırmanışta yavaşla.
            _speed -= transform.forward.y * tuning.gravitySpeedEffect * dt;

            float minSpeed = _params.maxSpeed * tuning.minFlightSpeedFraction;
            float maxSpeed = _params.maxSpeed * tuning.boostSpeedMultiplier * 1.1f;
            _speed = Mathf.Clamp(_speed, minSpeed, maxSpeed);

            // Tutunma kaybı: dik tırmanışta hızı bitirmiş, ivmesi zayıf uçak. Toparlanınca biter (eşikte titreşmesin).
            if (CurrentAerobatic != Aerobatic.None) return;
            float stall = _params.maxSpeed * tuning.stallSpeedFraction;
            if (!IsStalled && _speed < stall) IsStalled = true;
            else if (IsStalled && _speed > stall * 1.25f) IsStalled = false;
        }

        /// <summary>Akrobasi başlatır (pistte, düşerken, başka akrobasi sürerken ya da bekleme bitmeden başlamaz).</summary>
        public bool TryStartAerobatic(Aerobatic kind, int side)
        {
            if (kind == Aerobatic.None || CurrentAerobatic != Aerobatic.None || !_initialized || IsCrashed || IsGrounded ||
                Time.time < _aerobaticReadyAt) return false;
            if (kind == Aerobatic.SplitS && !HasRoomToDive())
            {
                AerobaticRefused?.Invoke(kind);
                return false;
            }
            _phases = FlightManeuvers.Phases(kind, side, _params.pitchRate, _params.rollRate, tuning);
            if (_phases.Length == 0) return false;
            _phase = 0;
            _phaseLeft = _phases[0].angle;
            CurrentAerobatic = kind;
            IsStalled = false;
            AerobaticStarted?.Invoke(kind);
            return true;
        }

        /// <summary>Split-S yarım looping çapı kadar alçalır: altında zemin/bina varsa yapılmaz.</summary>
        private bool HasRoomToDive()
        {
            float rate = Mathf.Max(tuning.aerobaticMinPitchRate, _params.pitchRate * tuning.aerobaticRateMultiplier) * Mathf.Deg2Rad;
            float diameter = 2f * _speed / Mathf.Max(0.1f, rate);
            return !Physics.Raycast(transform.position, Vector3.down, diameter + 40f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        }

        private void UpdateAerobatic(float dt)
        {
            var p = _phases[_phase];
            float step = Mathf.Min(p.rate * dt, _phaseLeft);
            _phaseLeft -= step;
            _rates = p.axis * p.rate;
            _body.MoveRotation(_body.rotation * Quaternion.AngleAxis(step, p.axis));
            if (_phaseLeft > 1e-3f) return;
            if (++_phase < _phases.Length)
            {
                _phaseLeft = _phases[_phase].angle;
                return;
            }
            CurrentAerobatic = Aerobatic.None;
            _rates = Vector3.zero; // hareket temiz bitsin, savrulmasın
            _aerobaticReadyAt = Time.time + tuning.aerobaticCooldown;
        }

        private void UpdateRotation(float dt)
        {
            Vector2 steer = Vector2.ClampMagnitude(_input.Steer, 1f);
            float yawInput = Mathf.Clamp(_input.Yaw, -1f, 1f);
            float maneuver = tuning.ManeuverFactor(Speed01);
            // Joystick sonuna kadar çekilince daha keskin döner (hızı da daha çok yer).
            float pull = Mathf.Abs(steer.y);
            float hardPull = pull > 0.8f ? 1f + tuning.hardPullBonus * (pull - 0.8f) / 0.2f : 1f;

            // Yerel eksenlerde: +X burnu aşağı, +Z sola yatırır, +Y sağa çevirir.
            float pitch = -steer.y * _params.pitchRate * maneuver * hardPull;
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

            if (IsStalled)
            {
                pitch *= tuning.stallControl;
                roll *= tuning.stallControl;
                yaw *= tuning.stallControl;
            }

            // Kumanda ataleti: çevik uçak komuta daha çabuk oturur; yatış yunuslamadan hızlı.
            float response = Mathf.Lerp(tuning.controlResponseRange.x, tuning.controlResponseRange.y, _stats.Normalized(StatType.Maneuver));
            float k = 1f - Mathf.Exp(-response * dt);
            float kRoll = 1f - Mathf.Exp(-response * 1.5f * dt);
            _rates = new Vector3(Mathf.Lerp(_rates.x, pitch, k), Mathf.Lerp(_rates.y, yaw, k), Mathf.Lerp(_rates.z, roll, kRoll));

            Quaternion local = Quaternion.Euler(_rates.x * dt, _rates.y * dt, _rates.z * dt);
            Quaternion rotation = _body.rotation * local;

            // Yatışla koordineli dönüş (dünya Y ekseni etrafında): sağa yatınca sağa döner.
            if (!nearVertical)
            {
                float rightY = (rotation * Vector3.right).y; // sağ kanat aşağıdaysa negatif
                float bankYaw = -rightY * _params.bankTurnRate * maneuver * dt;
                rotation = Quaternion.AngleAxis(bankYaw, Vector3.up) * rotation;
            }

            if (IsStalled)
            {
                // Kanat tutunmuyor: burun yere doğru düşer, dalışla hız toplanır.
                Vector3 nose = rotation * Vector3.forward;
                Vector3 axis = Vector3.Cross(nose, Vector3.down);
                if (axis.sqrMagnitude > 1e-4f) rotation = Quaternion.AngleAxis(tuning.stallNoseDrop * dt, axis.normalized) * rotation;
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
