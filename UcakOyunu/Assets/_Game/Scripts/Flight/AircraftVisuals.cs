using System;
using UnityEngine;

namespace UcakOyunu.Flight
{
    public enum ControlSurfaceType
    {
        AileronLeft,
        AileronRight,
        Elevator,
        Rudder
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
    /// Modeli canlı gösteren her şey: pervane dönüşü, hareketli kontrol yüzeyleri, afterburner, kanat ucu izleri.
    /// Model prefabının köküne eklenir; referanslar boş bırakılabilir.
    /// </summary>
    public sealed class AircraftVisuals : MonoBehaviour
    {
        [Header("Pervane")]
        [SerializeField] private Transform[] propellers = Array.Empty<Transform>();
        [SerializeField] private Vector3 propellerLocalAxis = Vector3.forward;
        [SerializeField] private float propellerIdleRpm = 600f;
        [SerializeField] private float propellerMaxRpm = 2600f;
        [Tooltip("Hızlı dönerken gösterilecek bulanık disk (opsiyonel)")]
        [SerializeField] private GameObject propellerBlurDisc;

        [Header("Kontrol yüzeyleri")]
        [SerializeField] private ControlSurface[] surfaces = Array.Empty<ControlSurface>();
        [SerializeField] private float surfaceResponse = 10f;

        [Header("Jet")]
        [SerializeField] private ParticleSystem[] afterburners = Array.Empty<ParticleSystem>();
        [SerializeField] private Light[] afterburnerLights = Array.Empty<Light>();
        [SerializeField] private float afterburnerLightIntensity = 3f;

        [Header("İzler")]
        [SerializeField] private TrailRenderer[] wingtipTrails = Array.Empty<TrailRenderer>();
        [Tooltip("Bu hız oranının (0-1) veya keskin dönüşün üzerinde izler görünür")]
        [Range(0f, 1f)] [SerializeField] private float trailSpeedThreshold = 0.85f;

        private AircraftController _controller;
        private Quaternion[] _surfaceRest;
        private float[] _surfaceCurrent;
        private float _propellerAngle;

        private void Awake()
        {
            _controller = GetComponentInParent<AircraftController>();
            _surfaceRest = new Quaternion[surfaces.Length];
            _surfaceCurrent = new float[surfaces.Length];
            for (int i = 0; i < surfaces.Length; i++)
                if (surfaces[i].transform != null) _surfaceRest[i] = surfaces[i].transform.localRotation;
        }

        private void LateUpdate()
        {
            if (_controller == null) return;
            float dt = Time.deltaTime;
            IFlightInput input = _controller.Input;
            bool alive = !_controller.IsCrashed;

            UpdatePropellers(dt, alive ? input.Throttle : 0f, alive);
            UpdateSurfaces(dt, alive ? input.Steer : Vector2.zero, alive ? input.Yaw : 0f);
            UpdateJet(alive && _controller.IsBoosting);
            UpdateTrails(alive, input.Steer);
        }

        private void UpdatePropellers(float dt, float throttle, bool alive)
        {
            if (propellers.Length == 0) return;
            float rpm = alive ? Mathf.Lerp(propellerIdleRpm, propellerMaxRpm, 0.4f + 0.6f * throttle) : propellerIdleRpm * 0.3f;
            if (_controller.IsBoosting) rpm *= 1.2f;
            _propellerAngle = (_propellerAngle + rpm * 6f * dt) % 360f; // rpm * 360 / 60
            Quaternion spin = Quaternion.AngleAxis(_propellerAngle, propellerLocalAxis);
            foreach (var prop in propellers)
                if (prop != null) prop.localRotation = spin;
            if (propellerBlurDisc != null) propellerBlurDisc.SetActive(rpm > 1200f);
        }

        private void UpdateSurfaces(float dt, Vector2 steer, float yaw)
        {
            float k = 1f - Mathf.Exp(-surfaceResponse * dt);
            for (int i = 0; i < surfaces.Length; i++)
            {
                var s = surfaces[i];
                if (s.transform == null) continue;
                float target = s.type switch
                {
                    ControlSurfaceType.AileronLeft => -steer.x,
                    ControlSurfaceType.AileronRight => steer.x,
                    // Pivot ön kenarda, parça -Z'ye uzanır: +açı (X) arka kenarı kaldırır, +açı (Y) sola çevirir.
                    ControlSurfaceType.Elevator => steer.y,
                    ControlSurfaceType.Rudder => -yaw,
                    _ => 0f
                } * s.maxAngle;
                _surfaceCurrent[i] = Mathf.Lerp(_surfaceCurrent[i], target, k);
                Vector3 axis = s.localAxis.sqrMagnitude > 0f ? s.localAxis : Vector3.right;
                s.transform.localRotation = _surfaceRest[i] * Quaternion.AngleAxis(_surfaceCurrent[i], axis);
            }
        }

        private void UpdateJet(bool boosting)
        {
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
            bool show = alive && (_controller.Speed01 >= trailSpeedThreshold || _controller.IsBoosting || Mathf.Abs(steer.y) > 0.7f);
            foreach (var t in wingtipTrails)
                if (t != null) t.emitting = show;
        }
    }
}
