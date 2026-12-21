using System;
using UnityEngine;

namespace UcakOyunu.Flight
{
    public enum GaugeKind
    {
        /// <summary>Gösterge hızı (km/sa).</summary>
        Airspeed,
        /// <summary>İrtifa, ibre 1000 m'de bir tur atar.</summary>
        Altitude,
        /// <summary>İrtifa, kısa ibre 10 000 m'de bir tur.</summary>
        AltitudeThousands,
        /// <summary>Tırmanma hızı (m/sn).</summary>
        VerticalSpeed,
        /// <summary>Gaz / devir (boost'ta tavan).</summary>
        Throttle,
        /// <summary>Pusula kartı: yön kadar döner.</summary>
        Heading,
        /// <summary>Yapay ufuk: yatış kadar döner, yunuslamayı doku kaydırarak gösterir.</summary>
        Attitude,
    }

    [Serializable]
    public struct Gauge
    {
        public Transform needle;
        public GaugeKind kind;
        public float min, max;
        [Tooltip("min ve max değerin ibre açısı (derece, saat yönünde, 0 = yukarı)")]
        public float minAngle, maxAngle;
    }

    /// <summary>Kokpit panelindeki canlı göstergeler: ibreler, pusula, yapay ufuk.</summary>
    public sealed class CockpitInstruments : MonoBehaviour
    {
        [SerializeField] private Gauge[] gauges = Array.Empty<Gauge>();
        [Tooltip("Yapay ufuk dokusunda 1 derece yunuslamanın UV kayması")]
        [SerializeField] private float attitudeUvPerDegree = 0.25f / 90f;
        [SerializeField] private float response = 8f;

        private AircraftController _aircraft;
        private float[] _values;
        private Material[] _attitudeMaterials;

        public Gauge[] Gauges => gauges;

        private void OnEnable()
        {
            _aircraft = GetComponentInParent<AircraftController>();
            _values = new float[gauges.Length];
            if (!Application.isPlaying) return;
            _attitudeMaterials = new Material[gauges.Length];
            for (int i = 0; i < gauges.Length; i++)
            {
                if (gauges[i].kind != GaugeKind.Attitude || gauges[i].needle == null) continue;
                var r = gauges[i].needle.GetComponent<Renderer>();
                if (r != null) _attitudeMaterials[i] = r.material; // kopya: asset değişmesin
            }
        }

        private void OnDestroy()
        {
            if (_attitudeMaterials == null) return;
            foreach (var m in _attitudeMaterials)
                if (m != null) Destroy(m);
        }

        private void LateUpdate()
        {
            if (_aircraft == null) return;
            float k = 1f - Mathf.Exp(-response * Time.deltaTime);
            CockpitHud.Attitude(_aircraft.transform, out float pitch, out float bank, out float heading);

            for (int i = 0; i < gauges.Length; i++)
            {
                var g = gauges[i];
                if (g.needle == null) continue;
                switch (g.kind)
                {
                    case GaugeKind.Heading:
                        g.needle.localRotation = Quaternion.Euler(0f, 0f, heading);
                        continue;
                    case GaugeKind.Attitude:
                        g.needle.localRotation = Quaternion.Euler(0f, 0f, bank);
                        if (_attitudeMaterials != null && _attitudeMaterials[i] != null)
                            _attitudeMaterials[i].mainTextureOffset = new Vector2(0f, Mathf.Clamp(pitch, -80f, 80f) * attitudeUvPerDegree);
                        continue;
                }

                float target = Value(g.kind);
                _values[i] = Mathf.Lerp(_values[i], target, k);
                float angle = g.kind == GaugeKind.Altitude || g.kind == GaugeKind.AltitudeThousands
                    ? Mathf.Repeat(_values[i], g.max) / g.max * 360f
                    : Mathf.Lerp(g.minAngle, g.maxAngle, Mathf.InverseLerp(g.min, g.max, _values[i]));
                g.needle.localRotation = Quaternion.Euler(0f, 0f, -angle);
            }
        }

        private float Value(GaugeKind kind) => kind switch
        {
            GaugeKind.Airspeed => _aircraft.DisplaySpeed,
            GaugeKind.Altitude => Mathf.Max(0f, _aircraft.Altitude),
            GaugeKind.AltitudeThousands => Mathf.Max(0f, _aircraft.Altitude),
            GaugeKind.VerticalSpeed => _aircraft.VerticalSpeed,
            GaugeKind.Throttle => _aircraft.IsCrashed ? 0f : (_aircraft.IsBoosting ? 1f : 0.55f + 0.35f * (_aircraft.Input?.Throttle ?? 1f)),
            _ => 0f,
        };
    }
}
