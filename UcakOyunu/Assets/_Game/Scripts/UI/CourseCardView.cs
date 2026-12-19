using System;
using TMPro;
using UcakOyunu.Modes;
using UnityEngine;
using UnityEngine.UI;

namespace UcakOyunu.UI
{
    /// <summary>Bölüm seçiminde tek bir parkur kartı.</summary>
    public sealed class CourseCardView : MonoBehaviour
    {
        [SerializeField] private Button button;
        [SerializeField] private Image background;
        [SerializeField] private TMP_Text numberText;
        [SerializeField] private TMP_Text nameText;
        [SerializeField] private TMP_Text infoText;
        [SerializeField] private Image[] stars = Array.Empty<Image>();
        [SerializeField] private GameObject lockIcon;
        [SerializeField] private Color unlockedColor = new Color(0.12f, 0.2f, 0.32f, 0.95f);
        [SerializeField] private Color lockedColor = new Color(0.1f, 0.11f, 0.14f, 0.97f);
        [SerializeField] private Color starOn = new Color(1f, 0.8f, 0.2f);
        [SerializeField] private Color starOff = new Color(1f, 1f, 1f, 0.15f);

        private CourseData _course;

        public event Action<CourseData> Clicked;

        private void Awake() => button.onClick.AddListener(() =>
        {
            if (_course != null) Clicked?.Invoke(_course);
        });

        public void Show(CourseData course, int number, bool unlocked, int bestStars, float bestTime)
        {
            _course = course;
            gameObject.SetActive(course != null);
            if (course == null) return;

            numberText.text = number > 0 ? number.ToString() : "E";
            nameText.text = course.displayName;
            infoText.text = InfoLine(course, unlocked, bestTime);
            background.color = unlocked ? unlockedColor : lockedColor;
            button.interactable = unlocked;
            lockIcon.SetActive(!unlocked);
            for (int i = 0; i < stars.Length; i++)
            {
                stars[i].gameObject.SetActive(unlocked);
                stars[i].color = i < bestStars ? starOn : starOff;
            }
        }

        private static string InfoLine(CourseData course, bool unlocked, float bestTime)
        {
            string best = bestTime > 0f ? $" · En iyi {ArcadeHud.FormatTime(bestTime)}" : null;
            switch (course)
            {
                case RaceData race:
                    if (!unlocked) return "Önceki yarışta ilk 3'e gir";
                    return $"{race.laps} tur" + (best ?? $" · {race.RacerCount} uçak");
                case DogfightData mission:
                    if (!unlocked) return "Önceki görevi tamamla";
                    return $"{mission.EnemyCount} düşman" + (best ?? $" · {mission.waves.Count} dalga");
                case FreeFlightData flight:
                    if (!unlocked) return "Önceki görevi tamamla";
                    return $"{flight.rewardCoins} coin" +
                           (best ?? (flight.freeRoam ? " · Süresiz gezinti" : flight.timeLimit > 0f ? $" · Süre {ArcadeHud.FormatTime(flight.timeLimit)}" : null));
                default:
                    if (!unlocked) return "Önceki bölümü bitir";
                    return $"{course.GateCount} halka" + best;
            }
        }
    }
}
