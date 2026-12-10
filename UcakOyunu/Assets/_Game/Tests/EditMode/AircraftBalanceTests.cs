using System.Linq;
using NUnit.Framework;
using UcakOyunu.Data;
using UnityEditor;
using UnityEngine;

namespace UcakOyunu.Tests
{
    /// <summary>Stat sistemi ve 8 uçaklık kadronun plandaki kurallara uyduğunu doğrular.</summary>
    public class AircraftBalanceTests
    {
        private const string AircraftFolder = "Assets/_Game/Data/Aircraft";
        private const string TuningPath = "Assets/_Game/Data/FlightTuning.asset";

        private static AircraftData[] LoadAircraft() =>
            AssetDatabase.FindAssets("t:AircraftData", new[] { AircraftFolder })
                .Select(g => AssetDatabase.LoadAssetAtPath<AircraftData>(AssetDatabase.GUIDToAssetPath(g)))
                .OrderBy(a => a.sortOrder)
                .ToArray();

        private static FlightTuning LoadTuning() => AssetDatabase.LoadAssetAtPath<FlightTuning>(TuningPath);

        [Test]
        public void Tuning_HigherStats_GiveHigherFlightValues()
        {
            var tuning = ScriptableObject.CreateInstance<FlightTuning>();
            var low = tuning.Evaluate(new AircraftStats(10, 10, 10, 10, 10));
            var high = tuning.Evaluate(new AircraftStats(90, 90, 90, 90, 90));

            Assert.Greater(high.maxSpeed, low.maxSpeed);
            Assert.Greater(high.acceleration, low.acceleration);
            Assert.Greater(high.pitchRate, low.pitchRate);
            Assert.Greater(high.rollRate, low.rollRate);
            Assert.Greater(high.maxHealth, low.maxHealth);
            Assert.Greater(high.fireRate, low.fireRate);
            Object.DestroyImmediate(tuning);
        }

        [Test]
        public void Tuning_ManeuverDropsAtHighSpeed()
        {
            var tuning = ScriptableObject.CreateInstance<FlightTuning>();
            Assert.AreEqual(1f, tuning.ManeuverFactor(0f), 1e-4f);
            Assert.Less(tuning.ManeuverFactor(1f), tuning.ManeuverFactor(0.5f));
            Assert.Greater(tuning.ManeuverFactor(1f), 0f);
            Object.DestroyImmediate(tuning);
        }

        [Test]
        public void Roster_HasEightAircraftWithUniqueIds()
        {
            var aircraft = LoadAircraft();
            Assert.AreEqual(8, aircraft.Length, "Plan 8 uçak öngörüyor");
            Assert.AreEqual(8, aircraft.Select(a => a.id).Distinct().Count(), "Uçak kimlikleri benzersiz olmalı");
            Assert.IsNotNull(LoadTuning(), "FlightTuning asset'i eksik");
        }

        [Test]
        public void Roster_FirstIsFree_LastTwoAreRealMoneyOnly()
        {
            var aircraft = LoadAircraft();
            Assert.AreEqual(UnlockType.Free, aircraft[0].unlockType);
            for (int i = 1; i < 6; i++)
            {
                Assert.AreEqual(UnlockType.Coins, aircraft[i].unlockType, aircraft[i].displayName);
                Assert.Greater(aircraft[i].coinPrice, aircraft[i - 1].coinPrice, "Coin fiyatları artmalı");
            }
            foreach (var premium in aircraft.Skip(6))
            {
                Assert.AreEqual(UnlockType.RealMoney, premium.unlockType, premium.displayName);
                Assert.IsFalse(string.IsNullOrEmpty(premium.iapProductId), $"{premium.displayName} ürün kimliği yok");
            }
        }

        [Test]
        public void Roster_JetEraIsFasterThanPropellerEra_AndPremiumIsTop()
        {
            var aircraft = LoadAircraft();
            var tuning = LoadTuning();
            float bestProp = aircraft.Where(a => a.era == AircraftEra.Propeller).Max(a => tuning.Evaluate(a.baseStats).maxSpeed);
            float slowestJet = aircraft.Where(a => a.era != AircraftEra.Propeller).Min(a => tuning.Evaluate(a.baseStats).maxSpeed);
            Assert.Greater(slowestJet, bestProp, "En yavaş jet bile en hızlı pervaneliden hızlı olmalı");

            var bestCoinPlane = aircraft.Where(a => a.unlockType == UnlockType.Coins).OrderBy(a => a.sortOrder).Last();
            foreach (var premium in aircraft.Where(a => a.IsPremium))
                foreach (var stat in AircraftStats.All)
                    Assert.GreaterOrEqual(premium.baseStats.Get(stat), bestCoinPlane.baseStats.Get(stat),
                        $"{premium.displayName} {stat} temel değeri {bestCoinPlane.displayName}'dan düşük");
        }

        [Test]
        public void Upgrades_AreCappedAndCostsGrow()
        {
            var data = ScriptableObject.CreateInstance<AircraftData>();
            data.baseStats = new AircraftStats(98, 50, 50, 50, 50);
            data.maxUpgradeLevel = 5;
            data.pointsPerUpgradeLevel = 2;
            data.upgradeBaseCost = 100;

            var maxed = data.GetStats(new UpgradeLevels { speed = 5, acceleration = 5 });
            Assert.AreEqual(AircraftStats.Max, maxed.speed, "Stat 100'ü geçmemeli");
            Assert.AreEqual(60, maxed.acceleration);
            Assert.AreEqual(50, maxed.maneuver);

            Assert.AreEqual(100, data.GetUpgradeCost(0));
            Assert.Greater(data.GetUpgradeCost(1), data.GetUpgradeCost(0));
            Assert.AreEqual(-1, data.GetUpgradeCost(5), "Maks seviyede yükseltme yok");
            Object.DestroyImmediate(data);
        }
    }
}
