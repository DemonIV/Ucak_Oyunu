using System.Collections.Generic;
using NUnit.Framework;
using UcakOyunu.Data;
using UcakOyunu.Meta;
using UcakOyunu.Modes;
using UcakOyunu.UI;
using UcakOyunu.World;
using UnityEngine;
using Object = UnityEngine.Object;

namespace UcakOyunu.Tests
{
    public sealed class FreeFlightTests
    {
        private readonly List<Object> _created = new List<Object>();
        private GameConfig _config;
        private FreeFlightData _mission1, _mission2;

        [SetUp]
        public void SetUp()
        {
            _config = Make<GameConfig>();
            _config.economy = Make<EconomyConfig>();
            _config.flightTuning = Make<FlightTuning>();

            var starter = Make<AircraftData>();
            starter.id = PlayerProfile.StarterAircraftId;
            starter.unlockType = UnlockType.Free;
            _config.aircraft = new List<AircraftData> { starter };

            _mission1 = Mission("ucus1", Points(FlightTaskType.Deliver, Vector3.zero), Land("merkez"));
            _mission2 = Mission("ucus2", Points(FlightTaskType.Photo, Vector3.zero));
            _config.freeFlightMissions = new List<FreeFlightData> { _mission1, _mission2 };
        }

        [TearDown]
        public void TearDown()
        {
            foreach (var o in _created) Object.DestroyImmediate(o);
            _created.Clear();
        }

        // ---------------- İniş ----------------

        [TestCase(3f, 0f, 2f, ExpectedResult = LandingGrade.Soft)]
        [TestCase(6f, 15f, 5f, ExpectedResult = LandingGrade.Soft)]
        [TestCase(10f, 0f, 6f, ExpectedResult = LandingGrade.Hard)]
        [TestCase(20f, 0f, 10f, ExpectedResult = LandingGrade.Crash)]
        [TestCase(3f, -50f, 2f, ExpectedResult = LandingGrade.Crash)]
        [TestCase(8f, 0f, 25f, ExpectedResult = LandingGrade.Crash)]
        public LandingGrade Landing_IsGraded(float sinkRate, float bank, float noseDown) =>
            LandingRules.Evaluate(sinkRate, bank, noseDown);

        [Test]
        public void Landing_FasterAircraft_GetsProportionalLimits()
        {
            Assert.That(LandingRules.Evaluate(10f, 0f, 5f, 77f), Is.EqualTo(LandingGrade.Hard));
            Assert.That(LandingRules.Evaluate(10f, 0f, 5f, 154f), Is.EqualTo(LandingGrade.Soft));
            Assert.That(LandingRules.Evaluate(30f, 0f, 12f, 154f), Is.EqualTo(LandingGrade.Crash));
        }

        [Test]
        public void Runway_DetectsAircraftOverIt()
        {
            var runway = MakeRunway(new RunwaySite("x", "X", new Vector2(100f, 50f), 20f, 90f, 400f, 30f, 40f));
            Assert.That(runway.IsOver(new Vector3(250f, 30f, 50f), out float height), Is.True, "Doğu yönündeki pistin üstü");
            Assert.That(height, Is.EqualTo(30f - 20f - IslandMap.RunwayThickness).Within(0.01f));
            Assert.That(runway.IsOver(new Vector3(100f, 30f, 90f), out _), Is.False, "Pistin yanı");
            Assert.That(runway.IsOver(new Vector3(320f, 30f, 50f), out _), Is.False, "Pistin ötesi");
        }

        [Test]
        public void Runway_LandingDirection_DependsOnApproachSide()
        {
            var runway = MakeRunway(new RunwaySite("x", "X", Vector2.zero, 10f, 0f, 400f, 30f, 40f));
            Assert.That(runway.LandingDirection(new Vector3(0f, 80f, -1500f)).z, Is.GreaterThan(0.9f));
            Assert.That(runway.LandingDirection(new Vector3(0f, 80f, 1500f)).z, Is.LessThan(-0.9f));
            Assert.That(runway.Threshold(Vector3.forward).z, Is.EqualTo(-200f).Within(0.01f));
        }

        // ---------------- Görev adımları ----------------

        [Test]
        public void Deliver_RequiresLowPass()
        {
            var task = Points(FlightTaskType.Deliver, new Vector3(0f, 20f, 0f));
            task.radius = 90f;
            task.maxHeight = 140f;
            Vector3 target = task.points[0];
            Assert.That(task.IsReached(target, new Vector3(50f, 120f, 0f)), Is.True);
            Assert.That(task.IsReached(target, new Vector3(50f, 200f, 0f)), Is.False, "Çok yüksek");
            Assert.That(task.IsAbove(target, new Vector3(50f, 200f, 0f)), Is.True);
            Assert.That(task.IsReached(target, new Vector3(150f, 60f, 0f)), Is.False, "Uzak");
        }

        [Test]
        public void Progress_PointsInAnyOrder_ThenLanding()
        {
            var balloons = Points(FlightTaskType.Balloon, Vector3.zero, new Vector3(500f, 0f, 0f));
            var progress = new MissionProgress(Mission("m", balloons, Land("merkez")));
            Assert.That(progress.GoalsTotal, Is.EqualTo(3));

            Assert.That(progress.CanLandAt("merkez"), Is.False, "Balonlar bitmeden iniş sayılmaz");
            Assert.That(progress.TryReach(new Vector3(500f, 0f, 5f), out int point), Is.True);
            Assert.That(point, Is.EqualTo(1));
            Assert.That(progress.TryReach(new Vector3(500f, 0f, 5f), out _), Is.False, "Aynı balon iki kez alınmaz");
            Assert.That(progress.TryReach(Vector3.zero, out _), Is.True);

            Assert.That(progress.Current.type, Is.EqualTo(FlightTaskType.Land));
            Assert.That(progress.CanLandAt("yayla"), Is.False);
            Assert.That(progress.CanLandAt("merkez"), Is.True);
            progress.Land();
            Assert.That(progress.IsComplete, Is.True);
            Assert.That(progress.Fraction, Is.EqualTo(1f));
        }

        [Test]
        public void Progress_Gates_AdvanceInOrder()
        {
            var mission = Mission("m", new FlightTask { type = FlightTaskType.Gates });
            mission.gates = new List<GatePose>
            {
                new GatePose(Vector3.zero, Vector3.forward, 20f), new GatePose(Vector3.forward * 200f, Vector3.forward, 20f)
            };
            var progress = new MissionProgress(mission);
            progress.PassGate();
            Assert.That(progress.Done, Is.EqualTo(1));
            Assert.That(progress.IsComplete, Is.False);
            progress.PassGate();
            Assert.That(progress.IsComplete, Is.True);
        }

        [Test]
        public void Progress_FreeRoam_EndsWithAnyLanding()
        {
            var mission = Mission("m", Points(FlightTaskType.Balloon, Vector3.zero, Vector3.one * 500f), Land(null));
            mission.freeRoam = true;
            var progress = new MissionProgress(mission);
            Assert.That(progress.CanLandAt("yayla"), Is.True);
            progress.Land();
            Assert.That(progress.IsComplete, Is.True);
        }

        [Test]
        public void Progress_SkipsTasksWithoutGoals()
        {
            var progress = new MissionProgress(Mission("m", Points(FlightTaskType.Balloon), Land("merkez")));
            Assert.That(progress.Current.type, Is.EqualTo(FlightTaskType.Land));
        }

        // ---------------- Yıldız ve ödül ----------------

        [Test]
        public void Stars_FollowTimeAndLanding()
        {
            _mission1.threeStarTime = 60f;
            _mission1.twoStarTime = 90f;
            Assert.That(StarRating.ForMission(_mission1, false, 10f, true, 1f), Is.EqualTo(0));
            Assert.That(StarRating.ForMission(_mission1, true, 55f, true, 1f), Is.EqualTo(3));
            Assert.That(StarRating.ForMission(_mission1, true, 55f, false, 1f), Is.EqualTo(2), "Sert iniş 3 yıldız olmaz");
            Assert.That(StarRating.ForMission(_mission1, true, 80f, true, 1f), Is.EqualTo(2));
            Assert.That(StarRating.ForMission(_mission1, true, 200f, true, 1f), Is.EqualTo(1));
        }

        [Test]
        public void Stars_FreeRoam_FollowBalloons()
        {
            _mission1.freeRoam = true;
            Assert.That(StarRating.ForMission(_mission1, true, 9999f, false, 0f), Is.EqualTo(0), "Kalkıp hemen inmek yıldız vermez");
            Assert.That(StarRating.ForMission(_mission1, true, 9999f, false, 0.2f), Is.EqualTo(1));
            Assert.That(StarRating.ForMission(_mission1, true, 9999f, false, 0.5f), Is.EqualTo(2));
            Assert.That(StarRating.ForMission(_mission1, true, 9999f, false, 1f), Is.EqualTo(3));
        }

        [Test]
        public void Reward_FullWhenFinished_PartialWhenNot()
        {
            var progression = Progression(out _);
            var failed = progression.ApplyMissionResult(_mission1, 1, 2, 0, 30f, false, 0);
            Assert.That(failed.missionCoins, Is.EqualTo(25), "100 coin × yarısı yapıldı × yarım ödül");
            Assert.That(progression.IsCompleted(_mission1), Is.False);

            var done = progression.ApplyMissionResult(_mission1, 2, 2, 0, 50f, true, 3);
            Assert.That(done.missionCoins, Is.EqualTo(100));
            Assert.That(done.firstClear, Is.True);
            Assert.That(done.TotalCoins, Is.EqualTo(100 + _config.economy.StarBonus(3) + _config.economy.firstClearBonusCoins));
        }

        [Test]
        public void Reward_FreeRoam_PaysByBalloons_AndHasNoBestTime()
        {
            _mission1.freeRoam = true;
            _mission1.tasks = new List<FlightTask> { Points(FlightTaskType.Balloon, new Vector3[8]), Land(null) };
            var progression = Progression(out _);
            Assert.That(progression.ApplyMissionResult(_mission1, 0, 9, 0, 16f, true, 0).TotalCoins, Is.EqualTo(0), "Boş gezinti kazandırmaz");

            var rewards = progression.ApplyMissionResult(_mission1, 5, 9, 4, 80f, true, 2);
            Assert.That(rewards.missionCoins, Is.EqualTo(50), "Balonların yarısı = ödülün yarısı");
            Assert.That(rewards.balloonCoins, Is.EqualTo(4 * _config.economy.freeFlightCoinsPerBalloon));
            Assert.That(progression.GetCourseProgress(_mission1.id).bestTime, Is.EqualTo(0f));
        }

        [Test]
        public void Missions_UnlockWithLevel_ThenInOrder()
        {
            var progression = Progression(out var profile);
            profile.level = _config.economy.freeFlightUnlockLevel - 1;
            Assert.That(progression.IsCourseUnlocked(_mission1), Is.False);
            profile.level = _config.economy.freeFlightUnlockLevel;
            Assert.That(progression.IsCourseUnlocked(_mission1), Is.True);
            Assert.That(progression.IsCourseUnlocked(_mission2), Is.False);
            progression.ApplyMissionResult(_mission1, 2, 2, 0, 50f, true, 1);
            Assert.That(progression.IsCourseUnlocked(_mission2), Is.True);
            Assert.That(_config.FindCourse("ucus2"), Is.SameAs(_mission2));
        }

        // ---------------- Harita ve gerçek görevler ----------------

        [Test]
        public void Map_RunwaysAreFlat()
        {
            foreach (var site in IslandMap.Runways)
            for (float along = -0.5f; along <= 0.5f; along += 0.1f)
            for (int side = -1; side <= 1; side++)
            {
                Vector3 p = site.Center + site.Forward * (along * (site.length + 160f)) + site.Rotation * Vector3.right * (side * site.width * 0.5f);
                Assert.That(IslandMap.Height(p.x, p.z), Is.EqualTo(site.elevation).Within(0.3f), $"{site.displayName} {along}");
            }
        }

        [Test]
        public void Map_ApproachesAreClearOfTerrain()
        {
            foreach (var site in IslandMap.Runways)
            {
                int clear = 0;
                for (int direction = -1; direction <= 1; direction += 2) // iki yönden en az biri açık olmalı
                {
                    bool ok = true;
                    for (float d = 0f; d <= 1000f; d += 20f)
                    {
                        Vector3 p = site.Center - site.Forward * (direction * (site.length * 0.5f + d)) + Vector3.up * (8f + d * 0.14f);
                        if (IslandMap.Surface(p.x, p.z) > p.y - 2f) ok = false;
                    }
                    if (ok) clear++;
                }
                Assert.That(clear, Is.GreaterThan(0), site.displayName);
            }
        }

        [Test]
        public void ShippedMissions_AreConsistent()
        {
            var config = Resources.Load<GameConfig>(GameConfig.ResourcePath);
            Assert.That(config, Is.Not.Null);
            foreach (var map in config.maps)
                Assert.That(config.CoursesFor(GameModeType.FreeFlight, map).Count, Is.LessThanOrEqualTo(6), $"{map.displayName}: Hangar'da 6 kart var");
            foreach (var mission in config.freeFlightMissions)
            {
                Assert.That(mission.IsPlayable, Is.True, mission.displayName);
                Assert.That(mission.rewardCoins, Is.InRange(80, 300), mission.displayName);
                Assert.That(mission.twoStarTime, Is.GreaterThanOrEqualTo(mission.threeStarTime), mission.displayName);
                if (mission.timeLimit > 0f) Assert.That(mission.timeLimit, Is.GreaterThan(mission.twoStarTime), mission.displayName);
                // Ada haritası denetimleri yalnız Takımada görevleri için; fiyort görevlerini MapTests denetler.
                if (config.MapOf(mission) != config.FindMap("takimada")) continue;
                if (!string.IsNullOrEmpty(mission.startRunwayId))
                    Assert.That(IslandMap.TryGetRunway(mission.startRunwayId, out _), Is.True, mission.displayName);

                foreach (var task in mission.tasks)
                {
                    Assert.That(mission.GoalCount(task), Is.GreaterThan(0), $"{mission.displayName}: {task.label}");
                    if (!string.IsNullOrEmpty(task.runwayId))
                        Assert.That(IslandMap.TryGetRunway(task.runwayId, out _), Is.True, $"{mission.displayName}: {task.runwayId}");
                    if (task.type == FlightTaskType.Balloon)
                        foreach (var p in task.points)
                            Assert.That(p.y, Is.GreaterThan(IslandMap.Surface(p.x, p.z) + 50f), $"{mission.displayName}: balon yere yakın");
                }
                foreach (var gate in mission.gates)
                    Assert.That(gate.position.y - gate.radius, Is.GreaterThan(IslandMap.Surface(gate.position.x, gate.position.z)),
                        $"{mission.displayName}: halka araziye gömülü");
            }
        }

        // ---------------- Güvenli alan (iPhone çentiği) ----------------

        [Test]
        public void SafeArea_ConvertsPixelsToAnchors()
        {
            Assert.That(SafeArea.TryGetAnchors(new Rect(177f, 63f, 2202f, 1116f), new Vector2(2556f, 1179f), out var min, out var max), Is.True);
            Assert.That(min.x, Is.EqualTo(177f / 2556f).Within(1e-4f));
            Assert.That(max.x, Is.EqualTo(2379f / 2556f).Within(1e-4f));
            Assert.That(min.y, Is.EqualTo(63f / 1179f).Within(1e-4f));
            Assert.That(max.y, Is.EqualTo(1f).Within(1e-4f));
            Assert.That(SafeArea.TryGetAnchors(default, new Vector2(100f, 100f), out _, out _), Is.False);
        }

        // ---------------- Yardımcılar ----------------

        private ProgressionService Progression(out PlayerProfile profile)
        {
            profile = PlayerProfile.CreateNew(0);
            profile.level = _config.economy.freeFlightUnlockLevel;
            return new ProgressionService(profile, _config);
        }

        private FreeFlightData Mission(string id, params FlightTask[] tasks)
        {
            var mission = Make<FreeFlightData>();
            mission.id = id;
            mission.displayName = id;
            mission.rewardCoins = 100;
            mission.tasks = new List<FlightTask>(tasks);
            return mission;
        }

        private static FlightTask Points(FlightTaskType type, params Vector3[] points) =>
            new FlightTask { type = type, points = new List<Vector3>(points), radius = 40f };

        private static FlightTask Land(string runwayId) => new FlightTask { type = FlightTaskType.Land, runwayId = runwayId };

        private Runway MakeRunway(RunwaySite site)
        {
            var go = new GameObject("Runway");
            _created.Add(go);
            var runway = go.AddComponent<Runway>();
            runway.Configure(site);
            return runway;
        }

        private T Make<T>() where T : ScriptableObject
        {
            var o = ScriptableObject.CreateInstance<T>();
            _created.Add(o);
            return o;
        }
    }
}
