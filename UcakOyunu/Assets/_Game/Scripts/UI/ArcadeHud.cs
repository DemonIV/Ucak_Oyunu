using System;
using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace UcakOyunu.UI
{
    /// <summary>Halkalı modların (Arcade, Yarış) uçuş HUD'u: süre, halka/tur sayacı, coin, geri sayım, mesajlar, ipuçları, halka göstergesi.</summary>
    public sealed class ArcadeHud : MonoBehaviour
    {
        [SerializeField] private TMP_Text timeText;
        [SerializeField] private TMP_Text gateText;
        [SerializeField] private TMP_Text coinText;
        [SerializeField] private TMP_Text countdownText;
        [SerializeField] private TMP_Text messageText;
        [SerializeField] private TMP_Text warningText;
        [SerializeField] private TMP_Text hintText;
        [SerializeField] private GameObject hintPanel;
        [SerializeField] private TMP_Text titleText;
        [SerializeField] private TMP_Text subtitleText;
        [SerializeField] private GameObject titlePanel;
        [SerializeField] private GateIndicator indicator;
        [SerializeField] private Button pauseButton;
        [Tooltip("Joystick, boost, fren, duraklat — sonuç ekranında gizlenir")]
        [SerializeField] private GameObject[] controls = Array.Empty<GameObject>();
        [SerializeField] private Color passColor = new Color(0.45f, 1f, 0.55f);
        [SerializeField] private Color missColor = new Color(1f, 0.35f, 0.3f);

        private int _lastTenths = -1;
        private Coroutine _message;
        private Coroutine _countdownPop;

        public event Action PauseClicked;
        public GateIndicator Indicator => indicator;

        private void Awake()
        {
            if (pauseButton != null) pauseButton.onClick.AddListener(() => PauseClicked?.Invoke());
            ShowCountdown(null);
            HideWarning();
            ShowHint(null);
            HideTitle();
            if (messageText != null) messageText.gameObject.SetActive(false);
        }

        public static string FormatTime(float seconds)
        {
            seconds = Mathf.Max(0f, seconds);
            int minutes = (int)(seconds / 60f);
            float rest = seconds - minutes * 60f;
            return $"{minutes}:{rest:00.0}";
        }

        public void SetTime(float seconds)
        {
            int tenths = Mathf.FloorToInt(seconds * 10f);
            if (tenths == _lastTenths || timeText == null) return;
            _lastTenths = tenths;
            timeText.text = FormatTime(tenths / 10f);
        }

        public void SetGates(int passed, int total)
        {
            if (gateText != null) gateText.SetText("HALKA {0}/{1}", passed, total);
        }

        /// <summary>Halka sayacının yerine serbest metin (yarışta "TUR 1/2").</summary>
        public void SetGateLabel(string text)
        {
            if (gateText != null) gateText.text = text;
        }

        public void SetCoinsVisible(bool visible)
        {
            if (coinText != null) coinText.gameObject.SetActive(visible);
        }

        public void SetCoins(int coins)
        {
            if (coinText != null) coinText.SetText("+{0}", coins);
        }

        public void ShowCountdown(string text)
        {
            if (countdownText == null) return;
            bool show = !string.IsNullOrEmpty(text);
            countdownText.gameObject.SetActive(show);
            if (!show) return;
            countdownText.text = text;
            if (_countdownPop != null) StopCoroutine(_countdownPop);
            _countdownPop = StartCoroutine(Pop(countdownText.rectTransform, 1.6f, 0.25f));
        }

        public void ShowTitle(string title, string subtitle)
        {
            if (titlePanel != null) titlePanel.SetActive(true);
            if (titleText != null) titleText.text = title;
            if (subtitleText != null) subtitleText.text = subtitle;
        }

        public void HideTitle()
        {
            if (titlePanel != null) titlePanel.SetActive(false);
        }

        public void ShowHint(string text)
        {
            bool show = !string.IsNullOrEmpty(text);
            if (hintPanel != null) hintPanel.SetActive(show);
            if (show && hintText != null) hintText.text = text;
        }

        public void ShowWarning(string text)
        {
            if (warningText == null) return;
            warningText.gameObject.SetActive(true);
            warningText.text = text;
        }

        public void HideWarning()
        {
            if (warningText != null) warningText.gameObject.SetActive(false);
        }

        public void FlashGate(bool passed)
        {
            ShowMessage(passed ? "HALKA!" : "KAÇTI", passed ? passColor : missColor, 0.55f);
            if (passed && coinText != null) StartCoroutine(Pop(coinText.rectTransform, 1.35f, 0.2f));
        }

        public void ShowMessage(string text, Color color, float duration)
        {
            if (messageText == null) return;
            if (_message != null) StopCoroutine(_message);
            _message = StartCoroutine(MessageRoutine(text, color, duration));
        }

        public void SetControlsVisible(bool visible)
        {
            foreach (var c in controls)
                if (c != null) c.SetActive(visible);
            if (!visible && indicator != null) indicator.SetTarget(null, null);
        }

        private IEnumerator MessageRoutine(string text, Color color, float duration)
        {
            messageText.gameObject.SetActive(true);
            messageText.text = text;
            var rect = messageText.rectTransform;
            float t = 0f;
            while (t < duration)
            {
                t += Time.unscaledDeltaTime;
                float k = t / duration;
                rect.localScale = Vector3.one * Mathf.Lerp(1.25f, 1f, Mathf.Clamp01(k * 4f));
                color.a = k < 0.7f ? 1f : Mathf.Lerp(1f, 0f, (k - 0.7f) / 0.3f);
                messageText.color = color;
                yield return null;
            }
            messageText.gameObject.SetActive(false);
            _message = null;
        }

        private static IEnumerator Pop(RectTransform target, float from, float duration)
        {
            float t = 0f;
            while (t < duration)
            {
                t += Time.unscaledDeltaTime;
                float k = Mathf.Clamp01(t / duration);
                target.localScale = Vector3.one * Mathf.Lerp(from, 1f, 1f - (1f - k) * (1f - k));
                yield return null;
            }
            target.localScale = Vector3.one;
        }
    }
}
