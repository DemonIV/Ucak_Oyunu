using System.Collections;
using UnityEngine;

namespace UcakOyunu.Modes
{
    /// <summary>Görev hedefinin görseli (balon, ışık sütunu, teslimat çemberi). Sahnede kapalı duran şablondan çoğaltılır.</summary>
    public sealed class TaskMarker : MonoBehaviour
    {
        [Tooltip("Bu kadar (m) aşağı yukarı salınır; 0 = sabit")]
        [SerializeField] private float bobAmount;
        [Tooltip("Yön göstergesi bu kadar (m) yukarıyı işaret eder")]
        [SerializeField] private float focusHeight;

        private Transform _focus;
        private Vector3 _base;
        private float _phase;
        private bool _completed;

        /// <summary>Yön göstergesinin hedefi.</summary>
        public Transform Focus => _focus != null ? _focus : transform;

        public static TaskMarker Spawn(TaskMarker template, Transform parent, Vector3 position)
        {
            var marker = Instantiate(template, position, Quaternion.identity, parent);
            marker._base = position;
            marker._phase = position.x * 0.013f + position.z * 0.007f;
            marker._focus = new GameObject("Focus").transform;
            marker._focus.SetParent(marker.transform, false);
            marker._focus.localPosition = Vector3.up * marker.focusHeight;
            marker.gameObject.SetActive(true);
            return marker;
        }

        /// <summary>Hedef yapıldı: kısa bir patlama animasyonuyla kaybolur.</summary>
        public void Complete()
        {
            if (_completed) return;
            _completed = true;
            StartCoroutine(Burst());
        }

        private void Update()
        {
            if (bobAmount <= 0f || _completed) return;
            transform.position = _base + Vector3.up * (Mathf.Sin(Time.time * 1.3f + _phase) * bobAmount);
        }

        private IEnumerator Burst()
        {
            Vector3 scale = transform.localScale;
            float t = 0f;
            while (t < 0.3f)
            {
                t += Time.deltaTime;
                float k = Mathf.Clamp01(t / 0.3f);
                transform.localScale = scale * (k < 0.4f ? Mathf.Lerp(1f, 1.4f, k / 0.4f) : Mathf.Lerp(1.4f, 0f, (k - 0.4f) / 0.6f));
                yield return null;
            }
            Destroy(gameObject);
        }
    }
}
