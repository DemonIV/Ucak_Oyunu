using UcakOyunu.Data;
using UcakOyunu.Flight;
using UnityEngine;
using UnityEngine.EventSystems;

namespace UcakOyunu.UI
{
    /// <summary>
    /// Hangar'daki döner platform: gezilen uçağın modelini gösterir, yavaşça döner, parmakla çevrilebilir.
    /// Sürükleme için ekrandaki şeffaf bir UI alanına <see cref="TurntableDragArea"/> konur.
    /// </summary>
    public sealed class HangarTurntable : MonoBehaviour
    {
        [SerializeField] private Transform pivot;
        [SerializeField] private float idleSpeed = 14f;
        [SerializeField] private float dragSensitivity = 0.35f;
        [SerializeField] private float swapDuration = 0.25f;

        private GameObject _current;
        private float _angularVelocity;
        private float _dragTime = -10f;
        private float _swapTime = -10f;

        public void Show(AircraftData data, GameObject model)
        {
            if (_current != null) Destroy(_current);
            _current = null;
            if (model == null) return;

            _current = AircraftFactory.CreateVisual(model, pivot);
            _current.name = $"Display_{data.id}";
            // Uçuş bileşenleri (Rigidbody vb.) yok; AircraftVisuals boşta pervane döndürür.
            _swapTime = Time.unscaledTime;
            _current.transform.localScale = Vector3.one * 0.6f;
        }

        public void Drag(float deltaX)
        {
            pivot.Rotate(0f, -deltaX * dragSensitivity, 0f, Space.World);
            _angularVelocity = -deltaX * dragSensitivity / Mathf.Max(Time.unscaledDeltaTime, 0.001f);
            _dragTime = Time.unscaledTime;
        }

        private void Update()
        {
            float dt = Time.unscaledDeltaTime;
            bool dragging = Time.unscaledTime - _dragTime < 0.05f;
            if (!dragging)
            {
                _angularVelocity = Mathf.Lerp(_angularVelocity, idleSpeed, 1f - Mathf.Exp(-2.5f * dt));
                pivot.Rotate(0f, _angularVelocity * dt, 0f, Space.World);
            }

            if (_current != null)
            {
                float k = Mathf.Clamp01((Time.unscaledTime - _swapTime) / swapDuration);
                float eased = 1f - (1f - k) * (1f - k) * (1f - k);
                _current.transform.localScale = Vector3.one * Mathf.Lerp(0.6f, 1f, eased);
            }
        }
    }
}
