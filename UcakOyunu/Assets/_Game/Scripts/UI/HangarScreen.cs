using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UcakOyunu.Core;
using UcakOyunu.Data;
using UcakOyunu.Meta;
using UcakOyunu.Modes;
using UcakOyunu.Monetization;
using UcakOyunu.World;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace UcakOyunu.UI
{
    /// <summary>
    /// Ana menü + garaj: uçakları gez, satın al/seç, statları yükselt, bedava coin (reklam), harita (gündüz/gece) ve bölüm seç, uç.
    /// </summary>
    public sealed class HangarScreen : MonoBehaviour
    {
        [Header("Üst bar")]
        [SerializeField] private TMP_Text coinsText;
        [SerializeField] private TMP_Text levelText;
        [SerializeField] private Image levelFill;
        [SerializeField] private TMP_Text xpText;
        [SerializeField] private TMP_Text goalText;
        [SerializeField] private GameObject goalBox;

        [Header("Uçak")]
        [SerializeField] private HangarTurntable turntable;
        [SerializeField] private TMP_Text aircraftNameText;
        [SerializeField] private TMP_Text eraText;
        [SerializeField] private TMP_Text descriptionText;
        [SerializeField] private TMP_Text pageText;
        [SerializeField] private Button previousButton;
        [SerializeField] private Button nextButton;
        [SerializeField] private StatRowView[] statRows = Array.Empty<StatRowView>();
        [SerializeField] private Button actionButton;
        [SerializeField] private Image actionImage;
        [SerializeField] private TMP_Text actionLabel;
        [SerializeField] private GameObject premiumBadge;

        [Header("Alt bar")]
        [SerializeField] private Button playButton;
        [SerializeField] private TMP_Text playSubLabel;
        [SerializeField] private Button freeCoinsButton;
        [SerializeField] private TMP_Text freeCoinsLabel;
        [SerializeField] private Button settingsButton;
        [SerializeField] private SettingsPanel settings;

        [Header("Bölüm seçimi")]
        [SerializeField] private GameObject coursePanel;
        [SerializeField] private Button courseBackButton;
        [SerializeField] private Button[] modeTabs = Array.Empty<Button>();
        [SerializeField] private TMP_Text[] modeTabLabels = Array.Empty<TMP_Text>();
        [SerializeField] private GameObject courseGrid;
        [SerializeField] private TMP_Text modeInfoText;
        [SerializeField] private CourseCardView tutorialCard;
        [SerializeField] private CourseCardView[] courseCards = Array.Empty<CourseCardView>();

        [Header("Harita seçimi")]
        [SerializeField] private GameObject mapPanel;
        [SerializeField] private Button mapBackButton;
        [SerializeField] private Button mapContinueButton;
        [SerializeField] private TMP_Text mapHintText;
        [SerializeField] private MapCardView[] mapCards = Array.Empty<MapCardView>();
        [SerializeField] private TMP_Text courseMapText;

        [Header("Bildirim")]
        [SerializeField] private GameObject toastRoot;
        [SerializeField] private TMP_Text toastText;

        [Header("Renkler")]
        [SerializeField] private Color selectedColor = new Color(0.2f, 0.55f, 0.3f, 0.95f);
        [SerializeField] private Color ownedColor = new Color(0.15f, 0.45f, 0.85f, 0.95f);
        [SerializeField] private Color buyColor = new Color(0.95f, 0.55f, 0.1f, 0.95f);
        [SerializeField] private Color lockedColor = new Color(0.3f, 0.32f, 0.36f, 0.95f);
        [SerializeField] private Color premiumColor = new Color(0.55f, 0.3f, 0.85f, 0.95f);
        [SerializeField] private Color tabActive = new Color(0.95f, 0.55f, 0.1f, 1f);
        [SerializeField] private Color tabIdle = new Color(0.12f, 0.16f, 0.22f, 0.95f);

        private static readonly GameModeType[] Modes =
            { GameModeType.Arcade, GameModeType.Race, GameModeType.Dogfight, GameModeType.FreeFlight };

        private List<AircraftData> _aircraft;
        private int _index;
        private GameModeType _mode = GameModeType.Arcade;
        private MapData _map;
        private bool _night;
        private Coroutine _toast;

        private static ProgressionService Progression => GameServices.Progression;
        private static GameConfig Config => GameServices.Config;
        private AircraftData Browsed => _aircraft[_index];

        private void Start()
        {
            GameServices.EnsureInitialized();
            _aircraft = Config.aircraft;
            _index = Mathf.Max(0, _aircraft.IndexOf(Progression.SelectedAircraft));

            previousButton.onClick.AddListener(() => Browse(-1));
            nextButton.onClick.AddListener(() => Browse(1));
            actionButton.onClick.AddListener(OnActionClicked);
            foreach (var row in statRows) row.UpgradeClicked += OnUpgradeClicked;
            playButton.onClick.AddListener(OpenMapSelect);
            freeCoinsButton.onClick.AddListener(OnFreeCoinsClicked);
            settingsButton.onClick.AddListener(settings.Show);
            settings.ProgressReset += SceneFlow.GoToHangar;
            courseBackButton.onClick.AddListener(BackToMaps);
            for (int i = 0; i < modeTabs.Length && i < Modes.Length; i++)
            {
                var mode = Modes[i];
                modeTabs[i].onClick.AddListener(() => SelectMode(mode));
            }
            tutorialCard.Clicked += SceneFlow.PlayCourse;
            foreach (var card in courseCards) card.Clicked += SceneFlow.PlayCourse;
            mapBackButton.onClick.AddListener(() => mapPanel.SetActive(false));
            mapContinueButton.onClick.AddListener(OpenCourseSelect);
            foreach (var card in mapCards)
            {
                card.Clicked += OnMapClicked;
                card.TimeClicked += OnMapTimeClicked;
            }

            _map = Config.FindMap(GameSettings.SelectedMapId);
            if (_map == null || !Progression.IsMapUnlocked(_map)) _map = Config.DefaultMap;
            _night = GameSettings.NightMode;

            Progression.Changed += Refresh;
            mapPanel.SetActive(false);
            coursePanel.SetActive(false);
            toastRoot.SetActive(false);

            ShowAircraft();
            Refresh();
            AnnounceUnlocks();
        }

        private void OnDestroy()
        {
            if (Progression != null) Progression.Changed -= Refresh;
        }

        private void Update()
        {
            var keyboard = Keyboard.current;
            if (keyboard == null) return;
            if (keyboard.escapeKey.wasPressedThisFrame)
            {
                if (coursePanel.activeSelf) BackToMaps();
                else if (mapPanel.activeSelf) mapPanel.SetActive(false);
            }
            if (coursePanel.activeSelf || mapPanel.activeSelf) return;
            if (keyboard.leftArrowKey.wasPressedThisFrame) Browse(-1);
            if (keyboard.rightArrowKey.wasPressedThisFrame) Browse(1);
        }

        // ---------------- Uçak gezme ----------------

        private void Browse(int step)
        {
            _index = (_index + step + _aircraft.Count) % _aircraft.Count;
            ShowAircraft();
            Refresh();
        }

        private void ShowAircraft() => turntable.Show(Browsed, Config.ModelFor(Browsed));

        private void Refresh()
        {
            RefreshTopBar();
            RefreshAircraft();
            RefreshBottomBar();
            if (mapPanel.activeSelf) RefreshMaps();
            if (coursePanel.activeSelf) RefreshCourses();
        }

        private void RefreshTopBar()
        {
            coinsText.text = TextUtil.Coins(Progression.Coins);
            levelText.text = $"SEVİYE {Progression.Level}";
            levelFill.fillAmount = Progression.LevelProgress01;
            xpText.text = Progression.IsMaxLevel ? "MAKS" : $"{Progression.Xp}/{Progression.XpForNextLevel} XP";

            var goal = NextGoal();
            if (goalBox != null) goalBox.SetActive(goal != null);
            if (goal == null) goalText.text = string.Empty;
            else
            {
                int missing = Progression.MissingCoinsFor(goal.coinPrice);
                goalText.text = missing > 0
                    ? $"{goal.displayName} için {TextUtil.Coins(missing)} coin kaldı"
                    : $"{goal.displayName} satın alınabilir!";
            }
        }

        /// <summary>Seviyesi yeten, sahip olunmayan en ucuz coin'li uçak (oyuncuya hedef göstermek için).</summary>
        private AircraftData NextGoal()
        {
            AircraftData best = null;
            foreach (var a in _aircraft)
            {
                if (a.unlockType != UnlockType.Coins || Progression.Owns(a) || a.requiredPlayerLevel > Progression.Level) continue;
                if (best == null || a.coinPrice < best.coinPrice) best = a;
            }
            return best;
        }

        private void RefreshAircraft()
        {
            var data = Browsed;
            aircraftNameText.text = TextUtil.UpperTr(data.displayName);
            eraText.text = EraName(data.era);
            descriptionText.text = data.description;
            pageText.text = $"{_index + 1}/{_aircraft.Count}";
            premiumBadge.SetActive(data.IsPremium);

            bool owned = Progression.Owns(data);
            var upgrades = Progression.GetUpgrades(data);
            var stats = Progression.GetStats(data);
            foreach (var row in statRows)
            {
                int cost = Progression.GetUpgradeCost(data, row.Stat);
                row.Show(data.baseStats.Get(row.Stat), stats.Get(row.Stat), upgrades.Get(row.Stat), data.maxUpgradeLevel,
                    cost, owned, cost >= 0 && Progression.Coins >= cost);
            }

            switch (Progression.GetState(data))
            {
                case AircraftState.Selected:
                    SetAction("SEÇİLİ", selectedColor, false);
                    break;
                case AircraftState.Owned:
                    SetAction("SEÇ", ownedColor, true);
                    break;
                case AircraftState.Buyable:
                    SetAction($"SATIN AL  {TextUtil.Coins(data.coinPrice)}", buyColor, true);
                    break;
                case AircraftState.NotEnoughCoins:
                    SetAction($"SATIN AL  {TextUtil.Coins(data.coinPrice)}\n<size=65%>{TextUtil.Coins(Progression.MissingCoinsFor(data.coinPrice))} coin eksik</size>",
                        Color.Lerp(buyColor, lockedColor, 0.45f), true);
                    break;
                case AircraftState.LevelLocked:
                    SetAction($"SEVİYE {data.requiredPlayerLevel} GEREKLİ", lockedColor, true);
                    break;
                case AircraftState.Premium:
                    SetAction("PREMIUM\n<size=65%>Mağaza yakında</size>", premiumColor, true);
                    break;
            }
        }

        private void SetAction(string label, Color color, bool interactable)
        {
            actionLabel.text = label;
            actionImage.color = color;
            actionButton.interactable = interactable;
        }

        private void RefreshBottomBar()
        {
            var selected = Progression.SelectedAircraft;
            playSubLabel.text = selected != null ? $"{selected.displayName} ile" : string.Empty;

            int left = Progression.RewardedCoinsLeftToday(DateTime.Now);
            int amount = Config.economy.rewardedFreeCoins;
            freeCoinsLabel.text = left > 0
                ? $"+{amount} COIN\n<size=65%>Reklam izle ({left}/{Config.economy.rewardedFreeCoinsDailyLimit})</size>"
                : "+COIN\n<size=65%>Yarın tekrar gel</size>";
            freeCoinsButton.interactable = left > 0;
        }

        private void OnActionClicked()
        {
            var data = Browsed;
            switch (Progression.GetState(data))
            {
                case AircraftState.Owned:
                    Progression.Select(data);
                    Toast($"{data.displayName} seçildi");
                    break;
                case AircraftState.Buyable:
                case AircraftState.NotEnoughCoins:
                    var result = Progression.TryBuyAircraft(data);
                    if (result == PurchaseResult.Success) Toast($"{data.displayName} artık senin!");
                    else if (result == PurchaseResult.NotEnoughCoins)
                        Toast($"{TextUtil.Coins(Progression.MissingCoinsFor(data.coinPrice))} coin eksik. Parkurlarda kazan ya da reklam izle!");
                    break;
                case AircraftState.LevelLocked:
                    Toast($"{data.displayName} seviye {data.requiredPlayerLevel}'de açılır. Parkurlarda XP kazan!");
                    break;
                case AircraftState.Premium:
                    Toast("Premium uçaklar mağaza açılınca satın alınabilecek.");
                    break;
            }
        }

        private void OnUpgradeClicked(StatType stat)
        {
            var data = Browsed;
            switch (Progression.TryUpgrade(data, stat))
            {
                case PurchaseResult.Success:
                    Toast($"{StatNames.Get(stat)} yükseltildi!");
                    break;
                case PurchaseResult.NotEnoughCoins:
                    Toast($"{TextUtil.Coins(Progression.MissingCoinsFor(Progression.GetUpgradeCost(data, stat)))} coin eksik.");
                    break;
                case PurchaseResult.NotOwned:
                    Toast("Önce uçağı satın almalısın.");
                    break;
                case PurchaseResult.MaxLevel:
                    Toast("Bu stat en üst seviyede.");
                    break;
            }
        }

        private void OnFreeCoinsClicked()
        {
            if (Progression.RewardedCoinsLeftToday(DateTime.Now) <= 0)
            {
                Toast("Bugünlük hakkın bitti, yarın tekrar gel!");
                return;
            }
            if (!GameServices.Ads.IsRewardedReady(AdPlacements.FreeCoins))
            {
                Toast("Reklam hazır değil, biraz sonra tekrar dene.");
                return;
            }
            GameServices.Ads.ShowRewarded(AdPlacements.FreeCoins, rewarded =>
            {
                if (rewarded && Progression.ClaimRewardedCoins(DateTime.Now))
                    Toast($"+{Config.economy.rewardedFreeCoins} coin!");
            });
        }

        private void AnnounceUnlocks()
        {
            var rewards = SceneFlow.LastRewards;
            SceneFlow.LastRewards = null;
            if (rewards == null) return;
            foreach (var map in Config.maps)
                if (map != null && map.requiredLevel > rewards.levelBefore && map.requiredLevel <= rewards.levelAfter)
                    Toast($"Seviye {rewards.levelAfter}! Yeni harita açıldı: {map.displayName}");
            if (rewards.unlockedAircraft.Count == 0) return;

            var unlocked = rewards.unlockedAircraft[0];
            int index = _aircraft.IndexOf(unlocked);
            if (index < 0) return;
            _index = index;
            ShowAircraft();
            Refresh();
            Toast($"Seviye {rewards.levelAfter}! {unlocked.displayName} artık satın alınabilir.");
        }

        // ---------------- Harita seçimi ----------------

        private void OpenMapSelect()
        {
            mapPanel.SetActive(true);
            RefreshMaps();
        }

        private void RefreshMaps()
        {
            var maps = Config.maps;
            for (int i = 0; i < mapCards.Length; i++)
            {
                var map = i < maps.Count ? maps[i] : null;
                mapCards[i].Show(map, Progression.IsMapUnlocked(map), map == _map, _night, map != null ? ModesOn(map) : string.Empty);
            }
            if (mapHintText != null)
                mapHintText.text = _map != null ? $"{_map.displayName}  ·  {(_night ? "Gece" : "Gündüz")}  ·  {_map.description}" : string.Empty;
        }

        private static string ModesOn(MapData map)
        {
            var names = new List<string>();
            foreach (var mode in Modes)
                if (Config.CoursesFor(mode, map).Count > 0) names.Add(ModeNames.Get(mode));
            return names.Count > 0 ? string.Join(" · ", names) : "Yakında";
        }

        private void OnMapClicked(MapData map) => SelectMap(map, _night);

        private void OnMapTimeClicked(MapData map, bool night) => SelectMap(map, night);

        private void SelectMap(MapData map, bool night)
        {
            if (!Progression.IsMapUnlocked(map))
            {
                Toast($"{map.displayName} seviye {map.requiredLevel}'te açılır. Parkurlarda XP kazan!");
                return;
            }
            _map = map;
            _night = night;
            GameSettings.SelectedMapId = map.id;
            GameSettings.NightMode = night;
            RefreshMaps();
        }

        // ---------------- Bölüm seçimi ----------------

        private void OpenCourseSelect()
        {
            if (_map == null || !Progression.IsMapUnlocked(_map)) _map = Config.DefaultMap;
            mapPanel.SetActive(false);
            coursePanel.SetActive(true);
            var mode = SceneFlow.LastMode;
            if (!Progression.IsModeUnlocked(mode) || !IsPlayable(mode))
            {
                mode = GameModeType.Arcade;
                foreach (var m in Modes)
                    if (Progression.IsModeUnlocked(m) && IsPlayable(m)) { mode = m; break; }
            }
            SelectMode(mode);
        }

        /// <summary>Bölüm panelinden harita seçimine geri dön.</summary>
        private void BackToMaps()
        {
            coursePanel.SetActive(false);
            OpenMapSelect();
        }

        private bool IsPlayable(GameModeType mode) => Config.CoursesFor(mode, _map).Count > 0;

        private void SelectMode(GameModeType mode)
        {
            bool unlocked = Progression.IsModeUnlocked(mode);
            if (!unlocked || !IsPlayable(mode))
            {
                Toast(unlocked
                    ? $"{ModeNames.Get(mode)} bu haritada yok. Başka bir harita seç!"
                    : $"{ModeNames.Get(mode)} seviye {Config.economy.UnlockLevel(mode)}'de açılır.");
                return;
            }

            _mode = mode;
            for (int i = 0; i < modeTabs.Length && i < Modes.Length; i++)
                modeTabs[i].GetComponent<Image>().color = Modes[i] == mode ? tabActive : tabIdle;
            courseGrid.SetActive(true);
            RefreshCourses();
        }

        private void RefreshCourses()
        {
            for (int i = 0; i < modeTabLabels.Length && i < Modes.Length; i++)
            {
                var mode = Modes[i];
                string sub = !Progression.IsModeUnlocked(mode) ? $"Seviye {Config.economy.UnlockLevel(mode)}"
                    : IsPlayable(mode) ? $"{Progression.TotalStars(mode, _map)} yıldız"
                    : "Bu haritada yok";
                modeTabLabels[i].text = $"{ModeNames.Upper(mode)}\n<size=65%>{sub}</size>";
            }

            if (courseMapText != null)
                courseMapText.text = _map != null ? $"{TextUtil.UpperTr(_map.displayName)}  ·  {(_night ? "GECE" : "GÜNDÜZ")}" : string.Empty;

            // Kartlar sırayla dolar: eğitimin haritasında Arcade'in ilk yuvası eğitim, diğerlerinde doğrudan 1. bölüm.
            var courses = Config.CoursesFor(_mode, _map);
            bool arcade = _mode == GameModeType.Arcade && Config.tutorialCourse != null && Config.MapOf(Config.tutorialCourse) == _map;
            if (arcade) ShowCard(tutorialCard, Config.tutorialCourse, 0);
            else ShowCard(tutorialCard, courses.Count > 0 ? courses[0] : null, 1);

            int offset = arcade ? 0 : 1;
            for (int i = 0; i < courseCards.Length; i++)
            {
                int index = i + offset;
                ShowCard(courseCards[i], index < courses.Count ? courses[index] : null, index + 1);
            }

            if (modeInfoText != null)
                modeInfoText.text = $"Uçak: {Progression.SelectedAircraft?.displayName}  ·  " + _mode switch
                {
                    GameModeType.Race => "İlk 3'e gir, sonraki yarışı aç. Hız ve ivme burada kazandırır!",
                    GameModeType.Dogfight => "Düşman dalgalarını temizle. Ateş, dayanıklılık ve manevra burada kazandırır!",
                    GameModeType.FreeFlight => "Haritayı gez, görevleri tamamla, piste in.",
                    _ => "Halkalardan geç, süreyi kısalt, 3 yıldızı topla!"
                };
        }

        private static void ShowCard(CourseCardView card, CourseData course, int number)
        {
            var progress = course != null ? Progression.GetCourseProgress(course.id) : null;
            card.Show(course, number, Progression.IsCourseUnlocked(course), progress?.bestStars ?? 0, progress?.bestTime ?? 0f);
        }

        // ---------------- Bildirim ----------------

        private void Toast(string message)
        {
            if (_toast != null) StopCoroutine(_toast);
            _toast = StartCoroutine(ToastRoutine(message));
        }

        private IEnumerator ToastRoutine(string message)
        {
            toastRoot.SetActive(true);
            toastText.text = message;
            yield return new WaitForSecondsRealtime(2.6f);
            toastRoot.SetActive(false);
            _toast = null;
        }

        private static string EraName(AircraftEra era) => era switch
        {
            AircraftEra.Propeller => "PERVANELİ",
            AircraftEra.EarlyJet => "İLK JET",
            AircraftEra.ModernJet => "MODERN JET",
            AircraftEra.NextGen => "YENİ NESİL",
            _ => era.ToString()
        };
    }
}
