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

            float scale = ScaleFactor();
            bool onScreen = ScreenMarker.Project(_camera, _target.position, edgeMargin * scale, out Vector2 point, out float angle);
            ScreenMarker.SetVisible(onScreenMarker, onScreen);
            ScreenMarker.SetVisible(edgeArrow, !onScreen);
            if (onScreen)
            {
                ScreenMarker.Place(_rect, onScreenMarker, point + new Vector2(0f, markerOffsetY * scale));
                return;
            }
            ScreenMarker.Place(_rect, edgeArrow, point);
            if (edgeArrowGraphic != null) edgeArrowGraphic.localRotation = Quaternion.Euler(0f, 0f, angle);
        }

        private float ScaleFactor()
        {
            var canvas = GetComponentInParent<Canvas>();
            return canvas != null ? canvas.scaleFactor : 1f;
        }

        private void Hide()
        {
            ScreenMarker.SetVisible(onScreenMarker, false);
            ScreenMarker.SetVisible(edgeArrow, false);
        }
    }
}
