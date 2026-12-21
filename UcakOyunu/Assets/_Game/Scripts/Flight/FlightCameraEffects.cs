using System;
using UcakOyunu.Core;
using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.InputSystem;

namespace UcakOyunu.Flight
{
    /// <summary>
    /// Uçuş kamerası hissi:
    /// - Ufuk çoğunlukla sabit kalır; uçak yatınca kamera sadece kısmen yatar (mobilde mide bulandırmaz).
    ///   Dikey manevralarda (tırmanış/dalış/looping) kamera uçağın yönüne tamamen uyar.
    /// - Hıza/boost'a göre FOV genişler, kazada kamera sarsılır.
    /// - Kokpit görünümü: ikinci kamera pilotun gözüne kilitlenir (KAMERA düğmesi, editörde C). Tercih kaydedilir;
    ///   kazada dış görünüme geçilir.
    /// CinemachineCamera objesine eklenir; hedef uçak <see cref="SetTarget"/> ile verilir.
    /// </summary>
    [RequireComponent(typeof(CinemachineCamera))]
    [DefaultExecutionOrder(-200)]
    public sealed class FlightCameraEffects : MonoBehaviour
    {
        [SerializeField] private AircraftController target;

        [Header("Yatış (roll) takibi")]
        [Tooltip("Düz uçuşta kameranın uçağın yatışına uyma oranı (0 = ufuk sabit, 1 = tamamen uçakla döner)")]
        [Range(0f, 1f)] [SerializeField] private float rollFollow = 0.3f;
        [Tooltip("Yukarı vektörün yumuşatma hızı")]
        [SerializeField] private float upResponse = 6f;

        [Header("FOV")]
        [SerializeField] private float baseFov = 60f;
        [SerializeField] private float maxSpeedFov = 70f;
        [SerializeField] private float boostFov = 80f;
        [SerializeField] private float fovResponse = 4f;

        [Header("Sarsıntı")]
        [SerializeField] private float crashImpulse = 2.5f;

        [Header("Kokpit görünümü")]
        [Tooltip("Pilotun gözüne kilitlenen ikinci kamera (kapalı durur)")]
        [SerializeField] private CinemachineCamera cockpitCamera;
        [Tooltip("Kokpit katmanını dış modelin üstüne çizen üst kamera (ana kameranın çocuğu)")]
        [SerializeField] private Camera cockpitOverlay;
        [SerializeField] private float cockpitFov = 62f;
        [SerializeField] private float cockpitBoostFov = 70f;

        private CinemachineCamera _camera;
        private CinemachineImpulseSource _impulse;
        private Transform _upReference;
        private Vector3 _up = Vector3.up;
        private AircraftVisuals _visuals;
        private InputAction _toggleView;

        /// <summary>Şu an kokpitten mi bakılıyor.</summary>
        public bool CockpitActive { get; private set; }
        public CinemachineCamera CockpitCamera => cockpitCamera;
        public event Action<bool> ViewChanged;

        private void Awake()
        {
            _camera = GetComponent<CinemachineCamera>();
            _impulse = GetComponent<CinemachineImpulseSource>();
            _upReference = new GameObject("FlightCameraUp").transform;
            _upReference.SetParent(transform, false);

            _toggleView = new InputAction("ToggleView", InputActionType.Button);
            _toggleView.AddBinding("<Keyboard>/c");
            _toggleView.AddBinding("<Gamepad>/select"); // ekrandaki KAMERA düğmesi (OnScreenButton)
            if (cockpitCamera != null) cockpitCamera.gameObject.SetActive(false);
            if (cockpitOverlay != null) cockpitOverlay.gameObject.SetActive(false);
        }

        private void OnEnable()
        {
            if (target != null) Subscribe(target);
            var brain = FindBrain();
            if (brain != null) brain.WorldUpOverride = _upReference;
            _toggleView.Enable();
        }

        private void OnDisable()
        {
            if (target != null) Unsubscribe(target);
            var brain = FindBrain();
            if (brain != null && brain.WorldUpOverride == _upReference) brain.WorldUpOverride = null;
            _toggleView.Disable();
        }

        private void OnDestroy() => _toggleView?.Dispose();

        private static CinemachineBrain FindBrain()
        {
            var main = Camera.main;
            return main != null ? main.GetComponent<CinemachineBrain>() : null;
        }

        public void SetTarget(AircraftController aircraft)
        {
            if (target != null) Unsubscribe(target);
            if (_visuals != null) _visuals.SetCockpitView(false); // önceki uçak dışarıdan görünsün
            target = aircraft;
            _visuals = target != null ? target.GetComponentInChildren<AircraftVisuals>(true) : null;
            if (target == null)
            {
                ApplyView();
                return;
            }
            _camera.Follow = target.transform;
            _camera.LookAt = target.transform;
            _up = Vector3.up;
            _camera.PreviousStateIsValid = false; // yeni uçağa anında geç
            if (cockpitCamera != null && _visuals != null && _visuals.CockpitEye != null)
            {
                cockpitCamera.Follow = _visuals.CockpitEye;
                cockpitCamera.LookAt = null;
                cockpitCamera.PreviousStateIsValid = false;
            }
            if (isActiveAndEnabled) Subscribe(target);
            ApplyView();
        }

        private void Subscribe(AircraftController aircraft) => aircraft.Crashed += OnCrashed;
        private void Unsubscribe(AircraftController aircraft) => aircraft.Crashed -= OnCrashed;

        public void Shake(float force)
        {
            if (_impulse != null) _impulse.GenerateImpulse(force);
        }

        private void OnCrashed(Collision _)
        {
            ApplyView(); // kazayı dışarıdan göster
            Shake(crashImpulse);
        }

        /// <summary>Kokpit ↔ dış görünüm (tercih kaydedilir).</summary>
        public void ToggleView()
        {
            GameSettings.CockpitView = !GameSettings.CockpitView;
            ApplyView();
        }

        /// <summary>Tercihe ve duruma göre görünümü uygular (kazada ve kokpiti olmayan uçakta dış görünüm).</summary>
        public void ApplyView()
        {
            bool cockpit = GameSettings.CockpitView && cockpitCamera != null && target != null && !target.IsCrashed &&
                           _visuals != null && _visuals.HasCockpit;
            if (_visuals != null) _visuals.SetCockpitView(cockpit);
            if (cockpitOverlay != null && cockpitOverlay.gameObject.activeSelf != cockpit) cockpitOverlay.gameObject.SetActive(cockpit);
            if (cockpitCamera != null && cockpitCamera.gameObject.activeSelf != cockpit)
            {
                cockpitCamera.gameObject.SetActive(cockpit);
                if (cockpit)
                {
                    cockpitCamera.PreviousStateIsValid = false;
                    var lens = cockpitCamera.Lens;
                    lens.FieldOfView = cockpitFov;
                    cockpitCamera.Lens = lens;
                }
                else
                {
                    _camera.PreviousStateIsValid = false; // dış kamera eski yerinden süzülmesin
                }
            }
            if (cockpit == CockpitActive) return;
            CockpitActive = cockpit;
            ViewChanged?.Invoke(cockpit);
        }

        private void Update()
        {
            if (_toggleView.WasPressedThisFrame() && target != null) ToggleView();
        }

        private void LateUpdate()
        {
            if (target == null) return;
            float dt = Time.deltaTime;
            UpdateUp(dt);
            UpdateFov(dt);
        }

        private void UpdateUp(float dt)
        {
            Transform t = target.transform;
            // Dikeye yaklaştıkça uçağın yukarı vektörünü tamamen izle (dejenere bakış açısını önler).
            float vertical = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.55f, 0.92f, Mathf.Abs(t.forward.y)));
            float follow = target.IsCrashed ? 0f : Mathf.Lerp(rollFollow, 1f, vertical);
            Vector3 desired = Vector3.Slerp(Vector3.up, t.up, follow);
            _up = Vector3.Slerp(_up, desired, 1f - Mathf.Exp(-upResponse * dt)).normalized;
            _upReference.rotation = Quaternion.FromToRotation(Vector3.up, _up);
        }

        private void UpdateFov(float dt)
        {
            float k = 1f - Mathf.Exp(-fovResponse * dt);
            if (CockpitActive && cockpitCamera != null)
            {
                float inside = target.IsBoosting ? cockpitBoostFov : Mathf.Lerp(cockpitFov, cockpitFov + 4f, target.Speed01);
                var cockpitLens = cockpitCamera.Lens;
                cockpitLens.FieldOfView = Mathf.Lerp(cockpitLens.FieldOfView, inside, k);
                cockpitCamera.Lens = cockpitLens;
            }

            float desired = target.IsBoosting
                ? boostFov
                : Mathf.Lerp(baseFov, maxSpeedFov, target.Speed01);
            if (target.IsCrashed) desired = baseFov;

            var lens = _camera.Lens;
            lens.FieldOfView = Mathf.Lerp(lens.FieldOfView, desired, k);
            _camera.Lens = lens;
        }
    }
}
