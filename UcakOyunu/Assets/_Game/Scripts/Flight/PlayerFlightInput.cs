using UcakOyunu.Core;
using UnityEngine;
using UnityEngine.InputSystem;

namespace UcakOyunu.Flight
{
    /// <summary>
    /// Oyuncu girdisi: sanal joystick (OnScreenStick → &lt;Gamepad&gt;/leftStick), telefon eğme (ivmeölçer),
    /// editörde klavye/gamepad. Ekran düğmeleri: Boost = &lt;Gamepad&gt;/buttonSouth, Fren = &lt;Gamepad&gt;/buttonEast,
    /// Ateş = &lt;Gamepad&gt;/buttonWest, Füze = &lt;Gamepad&gt;/buttonNorth.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class PlayerFlightInput : MonoBehaviour, IFlightInput, IManeuverInput
    {
        [Header("Tilt")]
        [Tooltip("Bu kadar eğim (g cinsinden) tam girişe karşılık gelir")]
        [SerializeField] private float tiltFullDeflection = 0.35f;
        [SerializeField] [Range(0f, 0.3f)] private float tiltDeadZone = 0.04f;
        [Tooltip("Eğim sinyali yumuşatma (yüksek = daha hızlı tepki)")]
        [SerializeField] private float tiltSmoothing = 12f;

        [Header("Joystick")]
        [SerializeField] [Range(0f, 0.3f)] private float stickDeadZone = 0.08f;
        [Tooltip("Joystick eğrisi: 1 = doğrusal, 2 = merkezde daha hassas kontrol")]
        [SerializeField] [Range(1f, 3f)] private float stickExponent = 1.6f;

        private InputAction _steer;
        private InputAction _yaw;
        private InputAction _boost;
        private InputAction _brake;
        private InputAction _fire;
        private InputAction _missile;
        private InputAction _maneuver;
        private bool _maneuverQueued;

        private ControlScheme _scheme;
        private bool _invertPitch;
        private float _sensitivity = 1f;
        private Vector3 _tiltNeutral = new Vector3(0f, 0f, -0.7f);
        private Vector2 _tiltFiltered;

        public Vector2 Steer { get; private set; }
        public float Yaw { get; private set; }
        public float Throttle { get; private set; } = 1f;
        public bool Boost { get; private set; }
        public bool Fire { get; private set; }
        /// <summary>Füze düğmesine bu karede basıldı mı.</summary>
        public bool MissilePressed { get; private set; }

        public ControlScheme Scheme => _scheme;

        private void Awake()
        {
            _steer = new InputAction("Steer", InputActionType.Value, expectedControlType: "Vector2");
            _steer.AddBinding("<Gamepad>/leftStick");
            _steer.AddCompositeBinding("2DVector")
                .With("Up", "<Keyboard>/w").With("Down", "<Keyboard>/s")
                .With("Left", "<Keyboard>/a").With("Right", "<Keyboard>/d");
            _steer.AddCompositeBinding("2DVector")
                .With("Up", "<Keyboard>/upArrow").With("Down", "<Keyboard>/downArrow")
                .With("Left", "<Keyboard>/leftArrow").With("Right", "<Keyboard>/rightArrow");

            _yaw = new InputAction("Yaw", InputActionType.Value, expectedControlType: "Axis");
            _yaw.AddCompositeBinding("1DAxis").With("Negative", "<Keyboard>/q").With("Positive", "<Keyboard>/e");
            _yaw.AddBinding("<Gamepad>/rightStick/x");

            _boost = new InputAction("Boost", InputActionType.Button);
            _boost.AddBinding("<Keyboard>/leftShift");
            _boost.AddBinding("<Gamepad>/buttonSouth");

            _brake = new InputAction("Brake", InputActionType.Button);
            _brake.AddBinding("<Keyboard>/space");
            _brake.AddBinding("<Gamepad>/buttonEast");

            _fire = new InputAction("Fire", InputActionType.Button);
            _fire.AddBinding("<Keyboard>/f");
            _fire.AddBinding("<Gamepad>/buttonWest");

            _missile = new InputAction("Missile", InputActionType.Button);
            _missile.AddBinding("<Keyboard>/r");
            _missile.AddBinding("<Gamepad>/buttonNorth");

            // AKROBASİ: basıldığı anki joystick yönü hareketi seçer (ekran düğmesi <Gamepad>/leftShoulder).
            _maneuver = new InputAction("Maneuver", InputActionType.Button);
            _maneuver.AddBinding("<Keyboard>/x");
            _maneuver.AddBinding("<Gamepad>/leftShoulder");
        }

        private void OnEnable()
        {
            _steer.Enable();
            _yaw.Enable();
            _boost.Enable();
            _brake.Enable();
            _fire.Enable();
            _missile.Enable();
            _maneuver.Enable();
            GameSettings.Changed += ApplySettings;
            ApplySettings();
        }

        private void OnDisable()
        {
            GameSettings.Changed -= ApplySettings;
            _steer.Disable();
            _yaw.Disable();
            _boost.Disable();
            _brake.Disable();
            _fire.Disable();
            _missile.Disable();
            _maneuver.Disable();
            _maneuverQueued = false;
            if (Accelerometer.current != null && Accelerometer.current.enabled)
                InputSystem.DisableDevice(Accelerometer.current);
        }

        private void OnDestroy()
        {
            _steer?.Dispose();
            _yaw?.Dispose();
            _boost?.Dispose();
            _brake?.Dispose();
            _fire?.Dispose();
            _missile?.Dispose();
            _maneuver?.Dispose();
        }

        /// <summary>Akrobasi düğmesine basıldı mı (bir kez döner, sonra sıfırlanır).</summary>
        public bool ConsumeManeuver()
        {
            bool queued = _maneuverQueued;
            _maneuverQueued = false;
            return queued;
        }

        private void ApplySettings()
        {
            _scheme = GameSettings.ControlScheme;
            _invertPitch = GameSettings.InvertPitch;
            _sensitivity = GameSettings.Sensitivity;

            if (_scheme == ControlScheme.Tilt && Accelerometer.current != null)
            {
                if (!Accelerometer.current.enabled) InputSystem.EnableDevice(Accelerometer.current);
                Calibrate();
            }
        }

        /// <summary>Telefonun şu anki tutuluş açısını "düz uçuş" kabul eder.</summary>
        public void Calibrate()
        {
            if (Accelerometer.current != null && Accelerometer.current.enabled)
                _tiltNeutral = Accelerometer.current.acceleration.ReadValue();
            _tiltFiltered = Vector2.zero;
        }

        private void Update()
        {
            Vector2 steer = ReadStick();

            // Tilt modunda klavye/joystick yine çalışır; ivmeölçer varsa onu ekler.
            if (_scheme == ControlScheme.Tilt) steer += ReadTilt();

            steer = Vector2.ClampMagnitude(steer * _sensitivity, 1f);
            if (_invertPitch) steer.y = -steer.y;

            Steer = steer;
            Yaw = Mathf.Clamp(_yaw.ReadValue<float>(), -1f, 1f);
            Throttle = _brake.IsPressed() ? 0f : 1f;
            Boost = _boost.IsPressed();
            Fire = _fire.IsPressed();
            MissilePressed = _missile.WasPressedThisFrame();
            if (_maneuver.WasPressedThisFrame()) _maneuverQueued = true;
        }

        private Vector2 ReadStick()
        {
            Vector2 raw = Vector2.ClampMagnitude(_steer.ReadValue<Vector2>(), 1f);
            float magnitude = raw.magnitude;
            if (magnitude < stickDeadZone) return Vector2.zero;
            float scaled = Mathf.InverseLerp(stickDeadZone, 1f, magnitude);
            return raw / magnitude * Mathf.Pow(scaled, stickExponent);
        }

        private Vector2 ReadTilt()
        {
            var accelerometer = Accelerometer.current;
            if (accelerometer == null || !accelerometer.enabled) return Vector2.zero;

            Vector3 a = accelerometer.acceleration.ReadValue();
            Vector3 delta = a - _tiltNeutral;

            // Cihaz eksenleri dikey (portrait) tutuşa göredir; yatay tutuşa çevir.
            float rollRaw = Screen.orientation == ScreenOrientation.LandscapeRight ? delta.y : -delta.y;
            float pitchRaw = delta.z;

            var target = new Vector2(ApplyDeadZone(rollRaw), ApplyDeadZone(pitchRaw)) / tiltFullDeflection;
            target = Vector2.ClampMagnitude(target, 1f);
            _tiltFiltered = Vector2.Lerp(_tiltFiltered, target, 1f - Mathf.Exp(-tiltSmoothing * Time.unscaledDeltaTime));
            return _tiltFiltered;
        }

        private float ApplyDeadZone(float value)
        {
            float abs = Mathf.Abs(value);
            if (abs < tiltDeadZone) return 0f;
            return Mathf.Sign(value) * (abs - tiltDeadZone);
        }
    }
}
