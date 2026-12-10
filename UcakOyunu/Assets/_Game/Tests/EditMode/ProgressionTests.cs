using System;
using System.Collections.Generic;
using NUnit.Framework;
using UcakOyunu.Data;
using UcakOyunu.Meta;
using UcakOyunu.Modes;
using UnityEngine;
using Object = UnityEngine.Object;

namespace UcakOyunu.Tests
{
    public sealed class ProgressionTests
    {
        private readonly List<Object> _created = new List<Object>();
        private GameConfig _config;
        private AircraftData _serce, _dogan, _kartal, _hayalet;
        private CourseData _tutorial, _course1, _course2;

        [SetUp]
        public void SetUp()
        {
            var economy = Make<EconomyConfig>();
            _config = Make<GameConfig>();
            _config.economy = economy;

            _serce = Aircraft("serce", UnlockType.Free, 0, 1, 25);
            _dogan = Aircraft("dogan", UnlockType.Coins, 2500, 1, 40);
            _kartal = Aircraft("kartal", UnlockType.Coins, 6000, 3, 100);
            _hayalet = Aircraft("hayalet", UnlockType.RealMoney, 0, 1, 1800);
            _config.aircraft = new List<AircraftData> { _serce, _dogan, _kartal, _hayalet };

            _tutorial = Course("egitim", 4, true);
            _course1 = Course("bir", 10, false);
            _course2 = Course("iki", 12, false);
            _config.tutorialCourse = _tutorial;
            _config.arcadeCourses = new List<CourseData> { _course1, _course2 };
        }

        [TearDown]
        public void TearDown()
        {
            foreach (var o in _created) Object.DestroyImmediate(o);
            _created.Clear();
        }

        private ProgressionService NewService(int coins = 0) =>
            new ProgressionService(PlayerProfile.CreateNew(coins), _config);

        [Test]
        public void NewProfile_OwnsOnlyStarter()
        {
            var p = NewService();
            Assert.That(p.Owns(_serce), Is.True);
            Assert.That(p.Owns(_dogan), Is.False);
            Assert.That(p.SelectedAircraft, Is.SameAs(_serce));
            Assert.That(p.GetState(_serce), Is.EqualTo(AircraftState.Selected));
            Assert.That(p.Level, Is.EqualTo(1));
        }

        [Test]
        public void AddXp_LevelsUpAndCarriesOverflow()
        {
            var p = NewService(); // seviye 1→2: 100, 2→3: 160
            Assert.That(p.AddXp(170), Is.EqualTo(1));
            Assert.That(p.Level, Is.EqualTo(2));
            Assert.That(p.Xp, Is.EqualTo(70));
            Assert.That(p.AddXp(90), Is.EqualTo(1));
            Assert.That(p.Level, Is.EqualTo(3));
            Assert.That(p.Xp, Is.EqualTo(0));
        }

        [Test]
        public void BuyAircraft_RequiresCoinsAndLevel()
        {
            var p = NewService();
            Assert.That(p.TryBuyAircraft(_dogan), Is.EqualTo(PurchaseResult.NotEnoughCoins));
            Assert.That(p.GetState(_dogan), Is.EqualTo(AircraftState.NotEnoughCoins));

            p.AddCoins(6000);
            Assert.That(p.GetState(_kartal), Is.EqualTo(AircraftState.LevelLocked));
            Assert.That(p.TryBuyAircraft(_kartal), Is.EqualTo(PurchaseResult.LevelTooLow));
            Assert.That(p.Coins, Is.EqualTo(6000), "Başarısız satın alma coin harcamamalı");

            Assert.That(p.TryBuyAircraft(_dogan), Is.EqualTo(PurchaseResult.Success));
            Assert.That(p.Coins, Is.EqualTo(3500));
            Assert.That(p.Owns(_dogan), Is.True);
            Assert.That(p.SelectedAircraft, Is.SameAs(_dogan), "Yeni alınan uçak seçilmeli");
            Assert.That(p.TryBuyAircraft(_dogan), Is.EqualTo(PurchaseResult.AlreadyOwned));
        }

        [Test]
        public void PremiumAircraft_CannotBeBoughtWithCoins()
        {
            var p = NewService(1_000_000);
            Assert.That(p.GetState(_hayalet), Is.EqualTo(AircraftState.Premium));
            Assert.That(p.TryBuyAircraft(_hayalet), Is.EqualTo(PurchaseResult.RequiresRealMoney));
            Assert.That(p.Coins, Is.EqualTo(1_000_000));

            p.GrantAircraft(_hayalet);
            Assert.That(p.Owns(_hayalet), Is.True);
        }

        [Test]
        public void Upgrade_SpendsCoins_RaisesStat_AndCapsAtMax()
        {
            var p = NewService(100_000);
            int expectedSpent = 0;
            for (int level = 0; level < _serce.maxUpgradeLevel; level++)
            {
                expectedSpent += _serce.GetUpgradeCost(level);
                Assert.That(p.TryUpgrade(_serce, StatType.Speed), Is.EqualTo(PurchaseResult.Success));
            }
            Assert.That(p.TryUpgrade(_serce, StatType.Speed), Is.EqualTo(PurchaseResult.MaxLevel));
            Assert.That(p.Coins, Is.EqualTo(100_000 - expectedSpent));
            Assert.That(p.GetStats(_serce).speed,
                Is.EqualTo(_serce.baseStats.speed + _serce.maxUpgradeLevel * _serce.pointsPerUpgradeLevel));
            Assert.That(p.GetUpgradeCost(_serce, StatType.Speed), Is.EqualTo(-1));
        }

        [Test]
        public void Upgrade_RequiresOwnershipAndCoins()
        {
            var p = NewService(10);
            Assert.That(p.TryUpgrade(_dogan, StatType.Speed), Is.EqualTo(PurchaseResult.NotOwned));
            Assert.That(p.TryUpgrade(_serce, StatType.Speed), Is.EqualTo(PurchaseResult.NotEnoughCoins));
            Assert.That(p.GetUpgrades(_serce).speed, Is.EqualTo(0));
        }

        [Test]
        public void StarRating_Thresholds()
        {
            _course1.threeStarTime = 40f;
            _course1.twoStarTime = 55f;
            Assert.That(StarRating.Evaluate(_course1, 10, 10, 39f, true), Is.EqualTo(3));
            Assert.That(StarRating.Evaluate(_course1, 10, 10, 50f, true), Is.EqualTo(2));
            Assert.That(StarRating.Evaluate(_course1, 9, 10, 30f, true), Is.EqualTo(2), "%90 halka 3 yıldız vermez");
            Assert.That(StarRating.Evaluate(_course1, 8, 10, 30f, true), Is.EqualTo(1));
            Assert.That(StarRating.Evaluate(_course1, 10, 10, 80f, true), Is.EqualTo(1));
            Assert.That(StarRating.Evaluate(_course1, 4, 10, 30f, true), Is.EqualTo(0));
            Assert.That(StarRating.Evaluate(_course1, 10, 10, 30f, false), Is.EqualTo(0));
        }

        [Test]
        public void FirstClear_IsPaidOnce_AndUnlocksNextCourse()
        {
            var p = NewService();
            var economy = _config.economy;
            Assert.That(p.IsCourseUnlocked(_course1), Is.True);
            Assert.That(p.IsCourseUnlocked(_course2), Is.False);

            var first = p.ApplyRunResult(_course1, new RunResult(10, 10, 30f, true, 3));
            Assert.That(first.firstClear, Is.True);
            Assert.That(first.TotalCoins, Is.EqualTo(10 * economy.coinsPerGate + economy.StarBonus(3) + economy.firstClearBonusCoins));
            Assert.That(p.Coins, Is.EqualTo(first.TotalCoins));
            Assert.That(p.IsCourseUnlocked(_course2), Is.True);

            var second = p.ApplyRunResult(_course1, new RunResult(10, 10, 28f, true, 3));
            Assert.That(second.firstClear, Is.False);
            Assert.That(second.firstClearCoins, Is.EqualTo(0));
            Assert.That(second.newBestTime, Is.True);
            Assert.That(p.GetCourseProgress(_course1.id).bestTime, Is.EqualTo(28f));
        }

        [Test]
        public void FailedRun_GivesHalfGateCoins_AndDoesNotComplete()
        {
            var p = NewService();
            var rewards = p.ApplyRunResult(_course1, new RunResult(6, 10, 20f, false, 0));
            Assert.That(rewards.gateCoins, Is.EqualTo(Mathf.FloorToInt(6 * _config.economy.coinsPerGate * 0.5f)));
            Assert.That(rewards.starCoins, Is.EqualTo(0));
            Assert.That(rewards.firstClear, Is.False);
            Assert.That(p.IsCompleted(_course1), Is.False);
            Assert.That(p.IsCourseUnlocked(_course2), Is.False);
        }

        [Test]
        public void Tutorial_SetsFlag_AndPaysTutorialReward()
        {
            var p = NewService();
            var rewards = p.ApplyRunResult(_tutorial, new RunResult(4, 4, 25f, true, 3));
            Assert.That(p.Profile.tutorialCompleted, Is.True);
            Assert.That(rewards.firstClearCoins, Is.EqualTo(_config.economy.tutorialRewardCoins));
        }

        [Test]
        public void LevelUp_ReportsUnlockedModesAndAircraft()
        {
            _config.economy.levelXpBase = 10;
            _config.economy.levelXpGrowth = 0;
            var p = NewService();
            var rewards = p.ApplyRunResult(_course1, new RunResult(10, 10, 30f, true, 3)); // 70 XP → seviye 8
            Assert.That(rewards.LeveledUp, Is.True);
            Assert.That(rewards.levelAfter, Is.EqualTo(8));
            Assert.That(rewards.unlockedModes, Has.Member(GameModeType.Race));
            Assert.That(rewards.unlockedModes, Has.Member(GameModeType.Dogfight));
            Assert.That(rewards.unlockedModes, Has.No.Member(GameModeType.FreeFlight));
            Assert.That(rewards.unlockedAircraft, Has.Member(_kartal));
            Assert.That(p.IsModeUnlocked(GameModeType.Dogfight), Is.True);
        }

        [Test]
        public void RewardedCoins_HaveDailyLimit()
        {
            var p = NewService();
            var day = new DateTime(2026, 12, 10, 12, 0, 0);
            int limit = _config.economy.rewardedFreeCoinsDailyLimit;
            for (int i = 0; i < limit; i++) Assert.That(p.ClaimRewardedCoins(day), Is.True);
            Assert.That(p.ClaimRewardedCoins(day), Is.False);
            Assert.That(p.Coins, Is.EqualTo(limit * _config.economy.rewardedFreeCoins));
            Assert.That(p.RewardedCoinsLeftToday(day.AddDays(1)), Is.EqualTo(limit));
            Assert.That(p.ClaimRewardedCoins(day.AddDays(1)), Is.True);
        }

        [Test]
        public void DoubleRunCoins_WorksOnlyOnce()
        {
            var p = NewService();
            var rewards = p.ApplyRunResult(_course1, new RunResult(10, 10, 30f, true, 2));
            int afterRun = p.Coins;
            Assert.That(p.DoubleRunCoins(rewards), Is.True);
            Assert.That(p.Coins, Is.EqualTo(afterRun + rewards.TotalCoins));
            Assert.That(p.DoubleRunCoins(rewards), Is.False);
        }

        // ---------------- yardımcılar ----------------

        private T Make<T>() where T : ScriptableObject
        {
            var o = ScriptableObject.CreateInstance<T>();
            _created.Add(o);
            return o;
        }

        private AircraftData Aircraft(string id, UnlockType unlock, int price, int level, int upgradeBase)
        {
            var a = Make<AircraftData>();
            a.id = id;
            a.displayName = id;
            a.unlockType = unlock;
            a.coinPrice = price;
            a.requiredPlayerLevel = level;
            a.baseStats = new AircraftStats(30, 30, 50, 30, 20);
            a.upgradeBaseCost = upgradeBase;
            a.maxUpgradeLevel = 5;
            a.pointsPerUpgradeLevel = 2;
            a.upgradeCostGrowth = 1.6f;
            return a;
        }

        private CourseData Course(string id, int gates, bool tutorial)
        {
            var c = Make<CourseData>();
            c.id = id;
            c.displayName = id;
            c.isTutorial = tutorial;
            c.gates = new List<GatePose>();
            for (int i = 0; i < gates; i++)
                c.gates.Add(new GatePose(new Vector3(0f, 100f, i * 200f), Vector3.forward, 20f));
            return c;
        }
    }
}
