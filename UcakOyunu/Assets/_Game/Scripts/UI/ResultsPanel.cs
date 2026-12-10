using System;
using System.Collections;
using System.Text;
using TMPro;
using UcakOyunu.Meta;
using UcakOyunu.Modes;
using UnityEngine;
using UnityEngine.UI;

namespace UcakOyunu.UI
{
    /// <summary>Koşu sonu: yıldızlar, süre, coin dökümü, XP/seviye, açılanlar, x2 reklam ve sonraki adım.</summary>
    public sealed class ResultsPanel : MonoBehaviour
    {
        [SerializeField] private GameObject root;
        [SerializeField] private TMP_Text titleText;
        [SerializeField] private Image[] stars = Array.Empty<Image>();
        [SerializeField] private TMP_Text timeText;
        [SerializeField] private TMP_Text gatesText;
        [SerializeField] private TMP_Text coinBreakdownText;
        [SerializeField] private TMP_Text totalCoinsText;
        [SerializeField] private TMP_Text xpText;
        [SerializeField] private Image levelFill;
        [SerializeField] private TMP_Text levelText;
        [SerializeField] private GameObject levelUpBanner;
        [SerializeField] private TMP_Text levelUpText;
        [SerializeField] private Button doubleButton;
        [SerializeField] private TMP_Text doubleLabel;
        [SerializeField] private Button retryButton;
        [SerializeField] private Button nextButton;
        [SerializeField] private TMP_Text nextLabel;
        [SerializeField] private Button hangarButton;
        [SerializeField] private Color starOn = new Color(1f, 0.8f, 0.2f);
        [SerializeField] private Color starOff = new Color(1f, 1f, 1f, 0.15f);

        public event Action DoubleClicked;
        public event Action RetryClicked;
        public event Action NextClicked;
        public event Action HangarClicked;

        private void Awake()
        {
            doubleButton.onClick.AddListener(() => DoubleClicked?.Invoke());
            retryButton.onClick.AddListener(() => RetryClicked?.Invoke());
            nextButton.onClick.AddListener(() => NextClicked?.Invoke());
            hangarButton.onClick.AddListener(() => HangarClicked?.Invoke());
            root.SetActive(false);
        }

        public void Show(RunRewards rewards, CourseData course, bool hasNext, bool canDouble, ProgressionService progression)
        {
            root.SetActive(true);
            var r = rewards.result;

            titleText.text = r.finished
                ? (course.isTutorial ? "EĞİTİM TAMAMLANDI!" : $"{TextUtil.UpperTr(course.displayName)} TAMAMLANDI")
                : "UÇAK DÜŞTÜ";
            titleText.color = r.finished ? Color.white : new Color(1f, 0.45f, 0.4f);

            var best = progression.GetCourseProgress(course.id);
            string bestLine = best != null && best.bestTime > 0f ? $"   ·   En iyi {ArcadeHud.FormatTime(best.bestTime)}" : string.Empty;
            timeText.text = $"Süre {ArcadeHud.FormatTime(r.time)}{bestLine}" + (rewards.newBestTime ? "   <color=#7CFF8A>YENİ REKOR!</color>" : string.Empty);
            gatesText.text = $"Halka {r.gatesPassed}/{r.totalGates}";

            var sb = new StringBuilder();
            sb.Append("Halkalar  +").Append(rewards.gateCoins);
            if (!r.finished) sb.Append("  <size=80%>(yarısı)</size>");
            if (rewards.starCoins > 0) sb.Append("\nYıldız bonusu  +").Append(rewards.starCoins);
            if (rewards.firstClearCoins > 0) sb.Append(course.isTutorial ? "\nEğitim ödülü  +" : "\nİlk bitiriş  +").Append(rewards.firstClearCoins);
            coinBreakdownText.text = sb.ToString();

            levelUpBanner.SetActive(rewards.LeveledUp);
            if (rewards.LeveledUp) levelUpText.text = BuildLevelUpText(rewards);

            nextButton.gameObject.SetActive(hasNext);
            if (nextLabel != null) nextLabel.text = "SONRAKİ BÖLÜM";

            Refresh(rewards, canDouble, progression);
            StopAllCoroutines();
            StartCoroutine(AnimateStars(r.stars));
        }

        public void Refresh(RunRewards rewards, bool canDouble, ProgressionService progression)
        {
            int total = rewards.TotalCoins * (rewards.doubled ? 2 : 1);
            totalCoinsText.text = rewards.doubled ? $"+{total} COIN  <size=70%>(x2)</size>" : $"+{total} COIN";
            xpText.text = $"+{rewards.xp} XP";
            levelText.text = $"SEVİYE {progression.Level}";
            levelFill.fillAmount = progression.LevelProgress01;

            doubleButton.gameObject.SetActive(canDouble);
            if (doubleLabel != null) doubleLabel.text = $"x2 COIN  (+{rewards.TotalCoins})\n<size=65%>Reklam izle</size>";
        }

        private static string BuildLevelUpText(RunRewards rewards)
        {
            var sb = new StringBuilder($"SEVİYE {rewards.levelAfter}!");
            foreach (var mode in rewards.unlockedModes) sb.Append("\nYeni mod açıldı: ").Append(ModeNames.Get(mode));
            foreach (var aircraft in rewards.unlockedAircraft) sb.Append("\nSatın alınabilir: ").Append(aircraft.displayName);
            return sb.ToString();
        }

        private IEnumerator AnimateStars(int earned)
        {
            for (int i = 0; i < stars.Length; i++)
            {
                stars[i].color = starOff;
                stars[i].rectTransform.localScale = Vector3.one;
            }

            yield return new WaitForSecondsRealtime(0.25f);
            for (int i = 0; i < Mathf.Min(earned, stars.Length); i++)
            {
                var star = stars[i];
                star.color = starOn;
                float t = 0f;
                while (t < 0.25f)
                {
                    t += Time.unscaledDeltaTime;
                    float k = Mathf.Clamp01(t / 0.25f);
                    star.rectTransform.localScale = Vector3.one * Mathf.Lerp(1.8f, 1f, 1f - (1f - k) * (1f - k));
                    yield return null;
                }
                star.rectTransform.localScale = Vector3.one;
            }
        }
    }

    public static class ModeNames
    {
        public static string Get(GameModeType mode) => mode switch
        {
            GameModeType.Arcade => "Arcade Parkur",
            GameModeType.Race => "Hava Yarışı",
            GameModeType.Dogfight => "Dogfight",
            GameModeType.FreeFlight => "Serbest Uçuş",
            _ => mode.ToString()
        };
    }
}
