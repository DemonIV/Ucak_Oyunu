using System;
using UcakOyunu.Data;
using UcakOyunu.Modes;
using UcakOyunu.World;
using UnityEngine;

namespace UcakOyunu.Meta
{
    public enum PurchaseResult
    {
        Success,
        AlreadyOwned,
        NotEnoughCoins,
        LevelTooLow,
        RequiresRealMoney,
        NotOwned,
        MaxLevel,
        Invalid
    }

    public enum AircraftState
    {
        Selected,
        Owned,
        Buyable,
        NotEnoughCoins,
        LevelLocked,
        Premium
    }

    /// <summary>
    /// Coin, XP/seviye, uçak sahipliği, yükseltmeler ve parkur ilerlemesi. Saf C#: kayıt yapmaz,
    /// sadece <see cref="Changed"/> yayınlar (GameServices kaydeder) → birim testine uygun.
    /// </summary>
    public sealed class ProgressionService
    {
        private readonly PlayerProfile _profile;
        private readonly GameConfig _config;
        private EconomyConfig Economy => _config.economy;

        public event Action Changed;

        public ProgressionService(PlayerProfile profile, GameConfig config)
        {
            _profile = profile ?? throw new ArgumentNullException(nameof(profile));
            _config = config != null ? config : throw new ArgumentNullException(nameof(config));
            if (_config.economy == null) throw new ArgumentException("GameConfig.economy atanmamış.", nameof(config));
            _profile.Sanitize();
        }

        public PlayerProfile Profile => _profile;
        public GameConfig Config => _config;
        public int Coins => _profile.coins;
        public int Level => _profile.level;
        public int Xp => _profile.xp;
        public bool IsMaxLevel => _profile.level >= Economy.maxLevel;
        public int XpForNextLevel => Economy.XpRequiredForNextLevel(_profile.level);
        public float LevelProgress01 => IsMaxLevel ? 1f : Mathf.Clamp01((float)_profile.xp / XpForNextLevel);

        // ---------------- Coin & XP ----------------

        public void AddCoins(int amount)
        {
            if (amount <= 0) return;
            _profile.coins = SafeAdd(_profile.coins, amount);
            Changed?.Invoke();
        }

        public bool TrySpend(int amount)
        {
            if (amount < 0 || _profile.coins < amount) return false;
            _profile.coins -= amount;
            Changed?.Invoke();
            return true;
        }

        /// <summary>XP ekler, gerekirse seviye atlatır. Kazanılan seviye sayısını döndürür.</summary>
        public int AddXp(int amount)
        {
            if (amount <= 0) return 0;
            int gained = 0;
            _profile.totalXp = SafeAdd(_profile.totalXp, amount);
            _profile.xp = SafeAdd(_profile.xp, amount);
            while (_profile.level < Economy.maxLevel && _profile.xp >= Economy.XpRequiredForNextLevel(_profile.level))
            {
                _profile.xp -= Economy.XpRequiredForNextLevel(_profile.level);
                _profile.level++;
                gained++;
            }
            if (_profile.level >= Economy.maxLevel) _profile.xp = 0;
            Changed?.Invoke();
            return gained;
        }

        public bool IsModeUnlocked(GameModeType mode) => _profile.level >= Economy.UnlockLevel(mode);

        /// <summary>Harita oyuncu seviyesi yetince açılır (harita yoksa açık).</summary>
        public bool IsMapUnlocked(MapData map) => map == null || _profile.level >= map.requiredLevel;

        // ---------------- Uçaklar ----------------

        public bool Owns(AircraftData aircraft) =>
            aircraft != null && (aircraft.unlockType == UnlockType.Free || _profile.ownedAircraft.Contains(aircraft.id));

        public AircraftData SelectedAircraft
        {
            get
            {
                var selected = _config.FindAircraft(_profile.selectedAircraftId);
                if (selected != null && Owns(selected)) return selected;
                return _config.FindAircraft(PlayerProfile.StarterAircraftId) ??
                       (_config.aircraft.Count > 0 ? _config.aircraft[0] : null);
            }
        }

        public AircraftState GetState(AircraftData aircraft)
        {
            if (Owns(aircraft)) return aircraft.id == SelectedAircraft?.id ? AircraftState.Selected : AircraftState.Owned;
            if (aircraft.unlockType == UnlockType.RealMoney) return AircraftState.Premium;
            if (_profile.level < aircraft.requiredPlayerLevel) return AircraftState.LevelLocked;
            return _profile.coins >= aircraft.coinPrice ? AircraftState.Buyable : AircraftState.NotEnoughCoins;
        }

        public PurchaseResult TryBuyAircraft(AircraftData aircraft)
        {
            if (aircraft == null) return PurchaseResult.Invalid;
            if (Owns(aircraft)) return PurchaseResult.AlreadyOwned;
            if (aircraft.unlockType == UnlockType.RealMoney) return PurchaseResult.RequiresRealMoney;
            if (_profile.level < aircraft.requiredPlayerLevel) return PurchaseResult.LevelTooLow;
            if (!TrySpendSilently(aircraft.coinPrice)) return PurchaseResult.NotEnoughCoins;

            _profile.ownedAircraft.Add(aircraft.id);
            _profile.selectedAircraftId = aircraft.id;
            Changed?.Invoke();
            return PurchaseResult.Success;
        }

        /// <summary>Gerçek para satın alımı ya da hediye için (IAP doğrulamasından SONRA çağrılır).</summary>
        public void GrantAircraft(AircraftData aircraft)
        {
            if (aircraft == null || Owns(aircraft)) return;
            _profile.ownedAircraft.Add(aircraft.id);
            Changed?.Invoke();
        }

        public bool Select(AircraftData aircraft)
        {
            if (!Owns(aircraft)) return false;
            if (_profile.selectedAircraftId == aircraft.id) return true;
            _profile.selectedAircraftId = aircraft.id;
            Changed?.Invoke();
            return true;
        }

        public int MissingCoinsFor(int price) => Mathf.Max(0, price - _profile.coins);

        // ---------------- Yükseltmeler ----------------

        public UpgradeLevels GetUpgrades(AircraftData aircraft)
        {
            var entry = FindUpgradeEntry(aircraft?.id);
            return entry != null ? entry.levels : default;
        }

        public AircraftStats GetStats(AircraftData aircraft) => aircraft.GetStats(GetUpgrades(aircraft));

        /// <summary>Bir sonraki seviyenin maliyeti; maks seviyedeyse -1.</summary>
        public int GetUpgradeCost(AircraftData aircraft, StatType stat) =>
            aircraft.GetUpgradeCost(GetUpgrades(aircraft).Get(stat));

        public PurchaseResult TryUpgrade(AircraftData aircraft, StatType stat)
        {
            if (aircraft == null) return PurchaseResult.Invalid;
            if (!Owns(aircraft)) return PurchaseResult.NotOwned;

            var levels = GetUpgrades(aircraft);
            int current = levels.Get(stat);
            int cost = aircraft.GetUpgradeCost(current);
            if (cost < 0) return PurchaseResult.MaxLevel;
            if (!TrySpendSilently(cost)) return PurchaseResult.NotEnoughCoins;

            var entry = FindUpgradeEntry(aircraft.id);
            if (entry == null)
            {
                entry = new AircraftUpgradeEntry { aircraftId = aircraft.id };
                _profile.upgrades.Add(entry);
            }
            entry.levels = levels.With(stat, current + 1);
            Changed?.Invoke();
            return PurchaseResult.Success;
        }

        // ---------------- Parkurlar ----------------

        public CourseProgressEntry GetCourseProgress(string courseId)
        {
            foreach (var c in _profile.courses)
                if (c.courseId == courseId) return c;
            return null;
        }

        public int BestStars(CourseData course) => course != null ? GetCourseProgress(course.id)?.bestStars ?? 0 : 0;
        public bool IsCompleted(CourseData course) => course != null && (GetCourseProgress(course.id)?.completed ?? false);

        /// <summary>
        /// Modu açıksa ilk bölüm açıktır; diğerleri bir öncekini en az 1 yıldızla bitirince açılır
        /// (yarışta 1 yıldız = ilk 3).
        /// </summary>
        public bool IsCourseUnlocked(CourseData course)
        {
            if (course == null) return false;
            if (course.isTutorial) return true;
            if (!IsModeUnlocked(course.Mode)) return false;
            var map = _config.MapOf(course);
            if (!IsMapUnlocked(map)) return false;
            int index = _config.CourseIndex(course);
            if (index < 0) return false;
            // Her harita kendi içinde sırayla açılır: aynı haritadaki bir önceki bölüm bitmeli.
            var list = _config.CoursesFor(course.Mode);
            for (int i = index - 1; i >= 0; i--)
                if (list[i] != null && _config.MapOf(list[i]) == map) return IsCompleted(list[i]);
            return true;
        }

        /// <summary>Moddaki bölümlerden toplanan yıldız (Arcade'de eğitim dahil).</summary>
        public int TotalStars(GameModeType mode)
        {
            int total = mode == GameModeType.Arcade ? BestStars(_config.tutorialCourse) : 0;
            foreach (var course in _config.CoursesFor(mode)) total += BestStars(course);
            return total;
        }

        /// <summary>Moddaki bölümlerden bu haritada toplanan yıldız (eğitim kendi haritasında sayılır).</summary>
        public int TotalStars(GameModeType mode, MapData map)
        {
            int total = mode == GameModeType.Arcade && _config.tutorialCourse != null && _config.MapOf(_config.tutorialCourse) == map
                ? BestStars(_config.tutorialCourse) : 0;
            foreach (var course in _config.CoursesFor(mode, map)) total += BestStars(course);
            return total;
        }

        /// <summary>Koşu sonucunu ödüllere çevirir, profile uygular ve dökümü döndürür.</summary>
        public RunRewards ApplyRunResult(CourseData course, RunResult result)
        {
            int gateCoins = result.gatesPassed * Economy.coinsPerGate;
            if (!result.finished) gateCoins = Mathf.FloorToInt(gateCoins * Economy.failedRunCoinFactor);
            return Commit(course, new RunRewards
            {
                result = result,
                gateCoins = gateCoins,
                starCoins = Economy.StarBonus(result.stars)
            });
        }

        /// <summary>Yarış sonucunu (position: 1'den başlar) ödüllere çevirir, profile uygular ve dökümü döndürür.</summary>
        public RunRewards ApplyRaceResult(RaceData race, int position, float time)
        {
            int checkpoints = race.CheckpointCount;
            return Commit(race, new RunRewards
            {
                result = new RunResult(checkpoints, checkpoints, time, true, StarRating.ForRacePosition(position)),
                racePosition = position,
                positionCoins = Economy.RaceCoins(position)
            });
        }

        /// <summary>Dogfight sonucunu ödüllere çevirir, profile uygular ve dökümü döndürür.</summary>
        public RunRewards ApplyDogfightResult(DogfightData mission, int kills, float time, bool won, int stars)
        {
            int killCoins = kills * Economy.dogfightCoinsPerKill;
            if (!won) killCoins = Mathf.FloorToInt(killCoins * Economy.failedRunCoinFactor);
            return Commit(mission, new RunRewards
            {
                result = new RunResult(kills, mission.EnemyCount, time, won, stars),
                killCoins = killCoins,
                starCoins = Economy.StarBonus(stars)
            });
        }

        /// <summary>
        /// Serbest Uçuş görevinin sonucunu ödüllere çevirir. Yarım kalan görev, yapılan hedef oranında
        /// (bkz. failedRunCoinFactor) ödül verir; gezintide ödül toplanan balon oranındadır (kalkıp hemen inen kazanmaz).
        /// </summary>
        public RunRewards ApplyMissionResult(FreeFlightData mission, int goalsDone, int goalsTotal, int balloons, float time,
            bool finished, int stars)
        {
            float done = goalsTotal > 0 ? (float)goalsDone / goalsTotal : 0f;
            float share = finished ? 1f : mission.freeRoam ? 0f : done * Economy.failedRunCoinFactor;
            if (mission.freeRoam && mission.BalloonCount > 0) share *= Mathf.Clamp01((float)balloons / mission.BalloonCount);
            int missionCoins = Mathf.FloorToInt(mission.rewardCoins * share);
            return Commit(mission, new RunRewards
            {
                result = new RunResult(goalsDone, goalsTotal, time, finished, stars),
                missionCoins = missionCoins,
                balloonCoins = mission.freeRoam ? balloons * Economy.freeFlightCoinsPerBalloon : 0,
                starCoins = Economy.StarBonus(stars)
            });
        }

        /// <summary>İlk bitiriş bonusu, XP, en iyi sonuç kaydı ve seviye atlama: tüm modlarda ortak.</summary>
        private RunRewards Commit(CourseData course, RunRewards rewards)
        {
            var result = rewards.result;
            rewards.courseId = course.id;
            rewards.levelBefore = _profile.level;

            var progress = GetCourseProgress(course.id);
            rewards.previousBestStars = progress?.bestStars ?? 0;
            bool wasCompleted = progress?.completed ?? false;
            bool cleared = result.finished && result.stars > 0;

            if (cleared && !wasCompleted)
            {
                rewards.firstClear = true;
                rewards.firstClearCoins = course.isTutorial ? Economy.tutorialRewardCoins : Economy.firstClearBonusCoins;
            }

            // XP
            int xp = result.finished ? Economy.xpPerRun : Economy.xpPerRun / 2;
            xp += result.stars * Economy.xpPerStar;
            if (rewards.firstClear) xp += Economy.xpFirstClear;
            rewards.xp = xp;

            // Kayıt: en iyi sonuçlar
            if (progress == null)
            {
                progress = new CourseProgressEntry { courseId = course.id };
                _profile.courses.Add(progress);
            }
            if (cleared)
            {
                progress.completed = true;
                if (course.IsTimed && (progress.bestTime <= 0f || result.time < progress.bestTime))
                {
                    rewards.newBestTime = progress.bestTime > 0f;
                    progress.bestTime = result.time;
                }
            }
            progress.bestStars = Mathf.Max(progress.bestStars, result.stars);
            if (course.isTutorial && result.finished) _profile.tutorialCompleted = true;
            _profile.runCount++;

            // Uygula (açılan mod/uçakları seviye öncesi/sonrası karşılaştırarak bul)
            int levelBefore = _profile.level;
            _profile.coins = SafeAdd(_profile.coins, rewards.TotalCoins);
            AddXp(rewards.xp);
            rewards.levelAfter = _profile.level;

            if (rewards.LeveledUp)
            {
                foreach (GameModeType mode in Enum.GetValues(typeof(GameModeType)))
                {
                    int unlock = Economy.UnlockLevel(mode);
                    if (unlock > levelBefore && unlock <= _profile.level) rewards.unlockedModes.Add(mode);
                }
                foreach (var a in _config.aircraft)
                {
                    if (a == null || a.unlockType != UnlockType.Coins || Owns(a)) continue;
                    if (a.requiredPlayerLevel > levelBefore && a.requiredPlayerLevel <= _profile.level)
                        rewards.unlockedAircraft.Add(a);
                }
            }

            Changed?.Invoke();
            return rewards;
        }

        /// <summary>Ödüllü reklamdan sonra koşunun coin'ini ikiye katlar (bir kez).</summary>
        public bool DoubleRunCoins(RunRewards rewards)
        {
            if (rewards == null || rewards.doubled || rewards.TotalCoins <= 0) return false;
            rewards.doubled = true;
            AddCoins(rewards.TotalCoins);
            return true;
        }

        public void MarkTutorialCompleted()
        {
            if (_profile.tutorialCompleted) return;
            _profile.tutorialCompleted = true;
            Changed?.Invoke();
        }

        // ---------------- Ödüllü reklam: bedava coin ----------------

        public int RewardedCoinsLeftToday(DateTime now)
        {
            int day = DayKey(now);
            int used = _profile.rewardedCoinsDay == day ? _profile.rewardedCoinsClaims : 0;
            return Mathf.Max(0, Economy.rewardedFreeCoinsDailyLimit - used);
        }

        public bool ClaimRewardedCoins(DateTime now)
        {
            if (RewardedCoinsLeftToday(now) <= 0) return false;
            int day = DayKey(now);
            if (_profile.rewardedCoinsDay != day)
            {
                _profile.rewardedCoinsDay = day;
                _profile.rewardedCoinsClaims = 0;
            }
            _profile.rewardedCoinsClaims++;
            AddCoins(Economy.rewardedFreeCoins);
            return true;
        }

        // ---------------- Yardımcılar ----------------

        private bool TrySpendSilently(int amount)
        {
            if (amount < 0 || _profile.coins < amount) return false;
            _profile.coins -= amount;
            return true;
        }

        private AircraftUpgradeEntry FindUpgradeEntry(string aircraftId)
        {
            if (string.IsNullOrEmpty(aircraftId)) return null;
            foreach (var e in _profile.upgrades)
                if (e.aircraftId == aircraftId) return e;
            return null;
        }

        private static int SafeAdd(int a, int b) => (int)Math.Min(int.MaxValue, (long)a + b);
        private static int DayKey(DateTime t) => t.Year * 10000 + t.Month * 100 + t.Day;
    }
}
