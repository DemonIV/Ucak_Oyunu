using Unity.Cinemachine;
using UnityEngine;

namespace UcakOyunu.Flight
{
    /// <summary>
    /// Uçuş kamerası hissi:
    /// - Ufuk çoğunlukla sabit kalır; uçak yatınca kamera sadece kısmen yatar (mobilde mide bulandırmaz).
    ///   Dikey manevralarda (tırmanış/dalış/looping) kamera uçağın yönüne tamamen uyar.
    /// - Hıza/boost'a göre FOV genişler, kazada kamera sarsılır.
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

        private CinemachineCamera _camera;
        private CinemachineImpulseSource _impulse;
        private Transform _upReference;
        private Vector3 _up = Vector3.up;

        private void Awake()
        {
            _camera = GetComponent<CinemachineCamera>();
            _impulse = GetComponent<CinemachineImpulseSource>();
            _upReference = new GameObject("FlightCameraUp").transform;
            _upReference.SetParent(transform, false);
        }

        private void OnEnable()
        {
            if (target != null) Subscribe(target);
            var brain = FindBrain();
            if (brain != null) brain.WorldUpOverride = _upReference;
        }

        private void OnDisable()
        {
            if (target != null) Unsubscribe(target);
            var brain = FindBrain();
            if (brain != null && brain.WorldUpOverride == _upReference) brain.WorldUpOverride = null;
        }

        private static CinemachineBrain FindBrain()
        {
            var main = Camera.main;
            return main != null ? main.GetComponent<CinemachineBrain>() : null;
        }

        public void SetTarget(AircraftController aircraft)
        {
            if (target != null) Unsubscribe(target);
            target = aircraft;
            if (target == null) return;
            _camera.Follow = target.transform;
            _camera.LookAt = target.transform;
            _up = Vector3.up;
            _camera.PreviousStateIsValid = false; // yeni uçağa anında geç
            if (isActiveAndEnabled) Subscribe(target);
        }

        private void Subscribe(AircraftController aircraft) => aircraft.Crashed += OnCrashed;
        private void Unsubscribe(AircraftController aircraft) => aircraft.Crashed -= OnCrashed;

        public void Shake(float force)
        {
            if (_impulse != null) _impulse.GenerateImpulse(force);
        }

        private void OnCrashed(Collision _) => Shake(crashImpulse);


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
            float desired = target.IsBoosting
                ? boostFov
                : Mathf.Lerp(baseFov, maxSpeedFov, target.Speed01);
            if (target.IsCrashed) desired = baseFov;

            var lens = _camera.Lens;
            lens.FieldOfView = Mathf.Lerp(lens.FieldOfView, desired, 1f - Mathf.Exp(-fovResponse * dt));
            _camera.Lens = lens;
        }
    }
}
