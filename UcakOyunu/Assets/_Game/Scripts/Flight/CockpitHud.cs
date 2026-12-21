using TMPro;
using UnityEngine;

namespace UcakOyunu.Flight
{
    /// <summary>
    /// Jet kokpitindeki HUD camı: yunuslama merdiveni, ufuk, hız, irtifa, yön. Kanvas pilotun gözünün tam önündedir
    /// (merkezi = uçağın burnunun gösterdiği yer), bu yüzden ufuk çizgisi gerçek ufkun üstüne oturur. 1 kanvas birimi = 1 mm.
    /// </summary>
    public sealed class CockpitHud : MonoBehaviour
    {
        [SerializeField] private RectTransform ladder;
        [SerializeField] private RectTransform[] rungs = System.Array.Empty<RectTransform>();
        [SerializeField] private float[] rungAngles = System.Array.Empty<float>();
        [SerializeField] private TMP_Text speedText;
        [SerializeField] private TMP_Text altitudeText;
        [SerializeField] private TMP_Text headingText;
        [Tooltip("Gözden HUD düzlemine uzaklık (kanvas birimi)")]
        [SerializeField] private float distance = 620f;
        [Tooltip("Merdivende gösterilen açı aralığı (±derece)")]
        [SerializeField] private float visibleAngle = 13f;

        private AircraftController _aircraft;
        private int _speed = int.MinValue, _altitude = int.MinValue, _heading = int.MinValue;

        private void OnEnable()
        {
            _aircraft = GetComponentInParent<AircraftController>();
            _speed = _altitude = _heading = int.MinValue;
        }

        private void LateUpdate()
        {
            if (_aircraft == null) return;
            Transform t = _aircraft.transform;
            Attitude(t, out float pitch, out float bank, out float heading);

            if (ladder != null) ladder.localRotation = Quaternion.Euler(0f, 0f, bank);
            for (int i = 0; i < rungs.Length && i < rungAngles.Length; i++)
            {
                if (rungs[i] == null) continue;
                float delta = rungAngles[i] - pitch;
                bool show = Mathf.Abs(delta) < visibleAngle;
                if (rungs[i].gameObject.activeSelf != show) rungs[i].gameObject.SetActive(show);
                if (show) rungs[i].anchoredPosition = new Vector2(0f, distance * Mathf.Tan(delta * Mathf.Deg2Rad));
            }

            int speed = _aircraft.DisplaySpeed;
            if (speed != _speed && speedText != null) speedText.SetText("{0}", _speed = speed);
            int altitude = Mathf.RoundToInt(_aircraft.Altitude);
            if (altitude != _altitude && altitudeText != null) altitudeText.SetText("{0}", _altitude = altitude);
            int h = Mathf.RoundToInt(heading) % 360;
            if (h != _heading && headingText != null)
            {
                _heading = h;
                headingText.text = h.ToString("000");
            }
        }

        /// <summary>Yunuslama (burun yukarı +), yatış (sağa yatış +, derece) ve pusula yönü (0 = +Z, 90 = +X).</summary>
        public static void Attitude(Transform t, out float pitch, out float bank, out float heading)
        {
            Vector3 f = t.forward;
            pitch = Mathf.Asin(Mathf.Clamp(f.y, -1f, 1f)) * Mathf.Rad2Deg;
            Vector3 level = Vector3.Cross(Vector3.up, f);
            if (level.sqrMagnitude < 1e-4f) level = t.right;
            bank = -Vector3.SignedAngle(level.normalized, t.right, f);
            heading = Mathf.Repeat(Mathf.Atan2(f.x, f.z) * Mathf.Rad2Deg, 360f);
        }
    }
}
