using UnityEngine;

namespace UcakOyunu.UI
{
    /// <summary>
    /// Arayüzü ekranın güvenli alanında tutar: iPhone'da çentik / Dynamic Island ve ana ekran çubuğunun altına girmez.
    /// Canvas'ın altındaki tam ekran RectTransform'a eklenir.
    /// </summary>
    [RequireComponent(typeof(RectTransform))]
    public sealed class SafeArea : MonoBehaviour
    {
        private RectTransform _rect;
        private Rect _applied;
        private Vector2Int _screen;

        private void Awake()
        {
            _rect = (RectTransform)transform;
            Apply();
        }

        private void Update()
        {
            // Telefon ters çevrilince çentik öbür tarafa geçer.
            if (_applied != Screen.safeArea || _screen.x != Screen.width || _screen.y != Screen.height) Apply();
        }

        private void Apply()
        {
            _applied = Screen.safeArea;
            _screen = new Vector2Int(Screen.width, Screen.height);
            if (!TryGetAnchors(_applied, _screen, out var min, out var max)) return;
            _rect.anchorMin = min;
            _rect.anchorMax = max;
            _rect.offsetMin = _rect.offsetMax = Vector2.zero;
        }

        /// <summary>Piksel cinsinden güvenli alanı 0..1 çapalara çevirir.</summary>
        public static bool TryGetAnchors(Rect safeArea, Vector2 screen, out Vector2 min, out Vector2 max)
        {
            min = Vector2.zero;
            max = Vector2.one;
            if (screen.x <= 0f || screen.y <= 0f || safeArea.width <= 0f || safeArea.height <= 0f) return false;
            min = new Vector2(Mathf.Clamp01(safeArea.xMin / screen.x), Mathf.Clamp01(safeArea.yMin / screen.y));
            max = new Vector2(Mathf.Clamp01(safeArea.xMax / screen.x), Mathf.Clamp01(safeArea.yMax / screen.y));
            return true;
        }
    }
}
