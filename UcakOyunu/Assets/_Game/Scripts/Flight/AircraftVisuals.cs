using System;
using UnityEngine;

namespace UcakOyunu.Flight
{
    public enum ControlSurfaceType
    {
        AileronLeft,
        AileronRight,
        Elevator,
        Rudder,
        /// <summary>Hareketli stabilize: yunuslama + yatış (sol/sağ ters yönde). Kanatçığı olmayan jetler (ör. Hayalet).</summary>
        ElevonLeft,
        ElevonRight,
        /// <summary>Burundaki hareketli kanatçık: çekişte arka kenarı iner (burnu yukarı iter).</summary>
        Canard
    }

    [Serializable]
    public struct ControlSurface
    {
        public Transform transform;
        public ControlSurfaceType type;
        [Tooltip("Menteşe ekseni (yerel)")] public Vector3 localAxis;
        [Tooltip("Azami sapma (derece)")] public float maxAngle;
    }

    /// <summary>
    /// Modeli canlı gösteren her şey: pervane dönüşü, hareketli kontrol yüzeyleri, afterburner alevi, kanat ucu izleri, kokpit içi.
    /// Model prefabının köküne eklenir; referanslar boş bırakılabilir.
    /// </summary>
    public sealed class AircraftVisuals : MonoBehaviour
    {
        [Header("Pervane")]
        [SerializeField] private Transform[] propellers = Array.Empty<Transform>();
        [SerializeField] private Vector3 propellerLocalAxis = Vector3.forward;
        [SerializeField] private float propellerIdleRpm = 600f;
        [SerializeField] private float propellerMaxRpm = 2600f;
        [Tooltip("Palaların çizicileri: yüksek devirde gizlenir (disk yoksa hep görünür)")]
        [SerializeField] private Renderer[] propellerBlades = Array.Empty<Renderer>();
        [Tooltip("Yüksek devirde palaların yerini alan yarı saydam dönme diskleri (opsiyonel)")]
        [SerializeField] private Renderer[] propellerDiscs = Array.Empty<Renderer>();

        [Header("Kontrol yüzeyleri")]
        [SerializeField] private ControlSurface[] surfaces = Array.Empty<ControlSurface>();
        [SerializeField] private float surfaceResponse = 10f;
        [Tooltip("Elevonlarda yatış payı (0: yalnız yunuslama)")]
        [Range(0f, 1f)] [SerializeField] private float elevonRollMix = 0.5f;

        [Header("Jet")]
        [SerializeField] private AfterburnerFlame[] flames = Array.Empty<AfterburnerFlame>();
        [SerializeField] private ParticleSystem[] afterburners = Array.Empty<ParticleSystem>();
        [SerializeField] private Light[] afterburnerLights = Array.Empty<Light>();
        [SerializeField] private float afterburnerLightIntensity = 3f;

        [Header("Kokpit")]
        [Tooltip("Pilotun gözü: kokpit kamerası buna bağlanır")]
        [SerializeField] private Transform cockpitEye;
        [Tooltip("Kokpit içi (panel, HUD, kanopi çerçevesi); yalnız kokpit görünümünde açılır")]
        [SerializeField] private GameObject cockpit;
        [Tooltip("Kokpitten bakarken gizlenen dış parçalar (kanopi camı: gölgesi kokpiti karartmasın)")]
        [SerializeField] private Renderer[] hideInCockpit = Array.Empty<Renderer>();

        [Header("İzler")]
        [SerializeField] private TrailRenderer[] wingtipTrails = Array.Empty<TrailRenderer>();
        [Tooltip("Boost'ta ya da joystick bu oranın üzerinde çekilince izler görünür")]
        [Range(0f, 1f)] [SerializeField] private float trailSteerThreshold = 0.7f;

        private IAircraftVisualState _state;

        public Transform CockpitEye => cockpitEye;
        public GameObject Cockpit => cockpit;
        public bool HasCockpit => cockpitEye != null && cockpit != null;
        public bool CockpitVisible => cockpit != null && cockpit.activeSelf;

        private static MaterialPropertyBlock _faintDisc;

        /// <summary>Kokpit görünümü: iç mekânı açar, kanopi camını gizler, pervane diskini soluklaştırır (önü kapatmasın).</summary>
        public void SetCockpitView(bool on)
        {
            if (cockpit != null && cockpit.activeSelf != on) cockpit.SetActive(on);
            foreach (var r in hideInCockpit)
                if (r != null) r.enabled = !on;
            if (on && _faintDisc == null)
            {
                _faintDisc = new MaterialPropertyBlock();
                _faintDisc.SetColor("_Color", new Color(1f, 1f, 1f, 0.3f));
            }
            foreach (var d in propellerDiscs)
                if (d != null) d.SetPropertyBlock(on ? _faintDisc : null);
        }
        private Quaternion[] _surfaceRest;
        private float[] _surfaceCurrent;
        private float _propellerAngle;
        private float _discAngle;

        private void Awake()
        {
            _surfaceRest = new Quaternion[surfaces.Length];
            _surfaceCurrent = new float[surfaces.Length];
            for (int i = 0; i < surfaces.Length; i++)
                if (surfaces[i].transform != null) _surfaceRest[i] = surfaces[i].transform.localRotation;
        }

        // Awake'te değil: AircraftFactory modeli, uçuş bileşeninden ÖNCE oluşturur.
        private void Start() => _state = GetComponentInParent<IAircraftVisualState>();

        private void LateUpdate()
        {
            float dt = Time.deltaTime;
            if (_state == null)
            {
                SpinPropellers(dt, propellerIdleRpm * 0.3f); // Hangar: pervane boşta ağır ağır döner
                foreach (var f in flames)
                    if (f != null) f.Tick(dt, 0f, false, false);
                return;
            }

            IFlightInput input = _state.Input;
            bool alive = !_state.IsCrashed;

            UpdatePropellers(dt, alive ? input.Throttle : 0f, alive);
            UpdateSurfaces(dt, alive ? input.Steer : Vector2.zero, alive ? input.Yaw : 0f);
            UpdateJet(dt, alive ? input.Throttle : 0f, alive && _state.IsBoosting, alive);
            UpdateTrails(alive, input.Steer);
        }

        private void UpdatePropellers(float dt, float throttle, bool alive)
        {
            float rpm = alive ? Mathf.Lerp(propellerIdleRpm, propellerMaxRpm, 0.4f + 0.6f * throttle) : propellerIdleRpm * 0.3f;
            if (_state.IsBoosting) rpm *= 1.2f;
            SpinPropellers(dt, rpm);
        }

        /// <summary>Bu devrin üstünde tek tek palalar seçilmez (60 karede kesik kesik görünürler): disk gösterilir.</summary>
        public const float DiscRpm = 1200f;

        public void SpinPropellers(float dt, float rpm)
        {
            if (propellers.Length == 0) return;
            _propellerAngle = (_propellerAngle + rpm * 6f * dt) % 360f; // rpm * 360 / 60
            Quaternion spin = Quaternion.AngleAxis(_propellerAngle, propellerLocalAxis);
            foreach (var prop in propellers)
                if (prop != null) prop.localRotation = spin;

            if (propellerDiscs.Length == 0) return;
            bool disc = rpm > DiscRpm;
            foreach (var blade in propellerBlades)
                if (blade != null) blade.enabled = !disc;
            _discAngle = (_discAngle + rpm * 0.2f * dt) % 360f; // izler ağır ağır kayar: hareket hissi, titreme yok
            Quaternion drift = Quaternion.AngleAxis(_discAngle, propellerLocalAxis);
            foreach (var d in propellerDiscs)
            {
                if (d == null) continue;
                d.enabled = disc;
                d.transform.localRotation = drift;
            }
        }

        private void UpdateSurfaces(float dt, Vector2 steer, float yaw)
        {
            float k = 1f - Mathf.Exp(-surfaceResponse * dt);
            for (int i = 0; i < surfaces.Length; i++)
            {
                var s = surfaces[i];
                if (s.transform == null) continue;
                float target = SurfaceCommand(s.type, steer, yaw, elevonRollMix) * s.maxAngle;
                _surfaceCurrent[i] = Mathf.Lerp(_surfaceCurrent[i], target, k);
                Vector3 axis = s.localAxis.sqrMagnitude > 0f ? s.localAxis : Vector3.right;
                s.transform.localRotation = _surfaceRest[i] * Quaternion.AngleAxis(_surfaceCurrent[i], axis);
            }
        }

        /// <summary>
        /// Yüzeyin -1..1 sapma komutu. Kural: pivot ön kenarda, parça -Z'ye uzanır; +açı (X ekseni) arka kenarı kaldırır,
        /// +açı (Y ekseni) arka kenarı sola çevirir. Sağa yatış: sağ arka kenar kalkar, sol iner.
        /// </summary>
        public static float SurfaceCommand(ControlSurfaceType type, Vector2 steer, float yaw, float elevonRollMix) => type switch
        {
            ControlSurfaceType.AileronLeft => -steer.x,
            ControlSurfaceType.AileronRight => steer.x,
            ControlSurfaceType.Elevator => steer.y,
            ControlSurfaceType.Rudder => -yaw,
            ControlSurfaceType.Canard => -steer.y,
            ControlSurfaceType.ElevonLeft => Mathf.Clamp(steer.y - steer.x * elevonRollMix, -1f, 1f),
            ControlSurfaceType.ElevonRight => Mathf.Clamp(steer.y + steer.x * elevonRollMix, -1f, 1f),
            _ => 0f
        };

        private void UpdateJet(float dt, float throttle, bool boosting, bool alive)
        {
            foreach (var f in flames)
                if (f != null) f.Tick(dt, throttle, boosting, alive);
            foreach (var ps in afterburners)
            {
                if (ps == null) continue;
                if (boosting && !ps.isEmitting) ps.Play();
                else if (!boosting && ps.isEmitting) ps.Stop(true, ParticleSystemStopBehavior.StopEmitting);
            }
            foreach (var l in afterburnerLights)
                if (l != null) l.intensity = Mathf.MoveTowards(l.intensity, boosting ? afterburnerLightIntensity : 0f, Time.deltaTime * 12f);
        }

        private void UpdateTrails(bool alive, Vector2 steer)
        {
            bool show = alive && (_state.IsBoosting || Mathf.Abs(steer.y) > trailSteerThreshold);
            foreach (var t in wingtipTrails)
                if (t != null) t.emitting = show;
        }
    }
}
