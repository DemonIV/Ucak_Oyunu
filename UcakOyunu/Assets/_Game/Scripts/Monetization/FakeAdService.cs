using System;
using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace UcakOyunu.Monetization
{
    /// <summary>
    /// Geliştirme için sahte reklam: ekranı kısa süre "TEST REKLAMI" ile kaplar, sonra ödülü verir.
    /// Akışı (devam et, x2 coin, bedava coin) gerçek SDK olmadan uçtan uca test etmeyi sağlar.
    /// </summary>
    public sealed class FakeAdService : MonoBehaviour, IAdService
    {
        [SerializeField] private float duration = 1.6f;

        private GameObject _overlay;
        private TMP_Text _label;
        private bool _showing;

        public bool IsRewardedReady(string placement) => !_showing;

        public void ShowRewarded(string placement, Action<bool> onComplete)
        {
            if (_showing)
            {
                onComplete?.Invoke(false);
                return;
            }
            StartCoroutine(Show(placement, onComplete));
        }

        private IEnumerator Show(string placement, Action<bool> onComplete)
        {
            _showing = true;
            EnsureOverlay();
            _overlay.SetActive(true);

            float end = Time.realtimeSinceStartup + duration;
            while (Time.realtimeSinceStartup < end)
            {
                int left = Mathf.CeilToInt(end - Time.realtimeSinceStartup);
                _label.SetText("TEST REKLAMI\n<size=50%>{0} sn — yerleşim: " + placement + "</size>", left);
                yield return null;
            }

            _overlay.SetActive(false);
            _showing = false;
            onComplete?.Invoke(true);
        }

        private void EnsureOverlay()
        {
            if (_overlay != null) return;

            _overlay = new GameObject("FakeAdOverlay", typeof(RectTransform));
            _overlay.transform.SetParent(transform, false);
            var canvas = _overlay.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 2000;
            var scaler = _overlay.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            _overlay.AddComponent<GraphicRaycaster>(); // alttaki UI'a dokunmayı engeller

            var bg = new GameObject("Background", typeof(RectTransform)).AddComponent<Image>();
            bg.transform.SetParent(_overlay.transform, false);
            var bgRect = bg.rectTransform;
            bgRect.anchorMin = Vector2.zero;
            bgRect.anchorMax = Vector2.one;
            bgRect.offsetMin = bgRect.offsetMax = Vector2.zero;
            bg.color = new Color(0.05f, 0.06f, 0.1f, 0.96f);

            _label = new GameObject("Label", typeof(RectTransform)).AddComponent<TextMeshProUGUI>();
            _label.transform.SetParent(_overlay.transform, false);
            var labelRect = _label.rectTransform;
            labelRect.anchorMin = Vector2.zero;
            labelRect.anchorMax = Vector2.one;
            labelRect.offsetMin = labelRect.offsetMax = Vector2.zero;
            _label.alignment = TextAlignmentOptions.Center;
            _label.fontSize = 90;
            _label.color = Color.white;
            _overlay.SetActive(false);
        }
    }
}
