using TMPro;
using UnityEngine;

namespace UcakOyunu.UI
{
    /// <summary>
    /// Sıradaki halkayı gösterir: ekrandaysa halkanın altında mesafe etiketi, değilse ekran kenarında yön oku.
    /// Tam ekran bir RectTransform üzerinde durur (Screen Space Overlay canvas).
    /// </summary>
    public sealed class GateIndicator : MonoBehaviour
    {
        [SerializeField] private RectTransform onScreenMarker;
        [Tooltip("Kenarda konumlanan kök (dönmez; mesafe yazısını taşır)")]
        [SerializeField] private RectTransform edgeArrow;
        [Tooltip("Hedefe dönen ok görseli (edgeArrow'un çocuğu)")]
        [SerializeField] private RectTransform edgeArrowGraphic;
        [SerializeField] private TMP_Text distanceText;
        [SerializeField] private TMP_Text edgeDistanceText;
        [Tooltip("Ok ekran kenarından bu kadar içeride durur (piksel, ekran ölçeğinde)")]
        [SerializeField] private float edgeMargin = 110f;
        [SerializeField] private float markerOffsetY = -60f;

        private Transform _target;
        private Transform _from;
        private Camera _camera;
        private RectTransform _rect;
        private int _lastDistance = -1;

        private void Awake()
        {
            _rect = (RectTransform)transform;
            Hide();
        }

        public void SetTarget(Transform target, Transform from)
        {
            _target = target;
            _from = from;
            if (target == null) Hide();
        }

        private void LateUpdate()
        {
            if (_target == null || !_target.gameObject.activeInHierarchy)
            {
                Hide();
                return;
            }

            if (_camera == null) _camera = Camera.main;
            if (_camera == null) return;

            int distance = _from != null ? Mathf.RoundToInt(Vector3.Distance(_from.position, _target.position)) : 0;
            if (distance != _lastDistance)
            {
                _lastDistance = distance;
                if (distanceText != null) distanceText.SetText("{0} m", distance);
                if (edgeDistanceText != null) edgeDistanceText.SetText("{0} m", distance);
            }

            Vector3 screen = _camera.WorldToScreenPoint(_target.position);
            bool behind = screen.z < 0f;
            float margin = edgeMargin * ScaleFactor();
            bool inside = !behind && screen.x > margin && screen.x < Screen.width - margin &&
                          screen.y > margin && screen.y < Screen.height - margin;

            if (inside)
            {
                SetVisible(onScreenMarker, true);
                SetVisible(edgeArrow, false);
                Place(onScreenMarker, (Vector2)screen + new Vector2(0f, markerOffsetY * ScaleFactor()));
                return;
            }

            var center = new Vector2(Screen.width * 0.5f, Screen.height * 0.5f);
            Vector2 direction;
            if (behind)
            {
                // Hedef arkada: oku sol/sağ kenara koy ki oyuncu hangi yöne döneceğini görsün
                // (alt kenar hem anlamsız hem de ipucu paneliyle çakışıyordu).
                Vector3 local = _camera.transform.InverseTransformPoint(_target.position);
                float side = local.x >= 0f ? 1f : -1f;
                float vertical = Mathf.Clamp(local.y / Mathf.Max(1f, Mathf.Abs(local.z)), -0.4f, 0.4f);
                direction = new Vector2(side * Screen.width, vertical * Screen.height);
            }
            else
            {
                direction = (Vector2)screen - center;
            }
            if (direction.sqrMagnitude < 1f) direction = Vector2.right;

            float halfWidth = Screen.width * 0.5f - margin;
            float halfHeight = Screen.height * 0.5f - margin;
            float scale = Mathf.Min(halfWidth / Mathf.Max(0.001f, Mathf.Abs(direction.x)),
                halfHeight / Mathf.Max(0.001f, Mathf.Abs(direction.y)));
            Vector2 edgePoint = center + direction * scale;

            SetVisible(onScreenMarker, false);
            SetVisible(edgeArrow, true);
            Place(edgeArrow, edgePoint);
            float angle = Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg - 90f;
            if (edgeArrowGraphic != null) edgeArrowGraphic.localRotation = Quaternion.Euler(0f, 0f, angle);
        }

        private float ScaleFactor()
        {
            var canvas = GetComponentInParent<Canvas>();
            return canvas != null ? canvas.scaleFactor : 1f;
        }

        private void Place(RectTransform element, Vector2 screenPoint)
        {
            if (RectTransformUtility.ScreenPointToLocalPointInRectangle(_rect, screenPoint, null, out var local))
                element.anchoredPosition = local;
        }

        private void Hide()
        {
            SetVisible(onScreenMarker, false);
            SetVisible(edgeArrow, false);
        }

        private static void SetVisible(RectTransform element, bool visible)
        {
            if (element != null && element.gameObject.activeSelf != visible) element.gameObject.SetActive(visible);
        }
    }
}
