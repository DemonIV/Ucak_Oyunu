using System.Collections.Generic;
using NUnit.Framework;
using UcakOyunu.Data;
using UcakOyunu.Meta;
using UcakOyunu.Modes;
using UnityEngine;
using Object = UnityEngine.Object;

namespace UcakOyunu.Tests
{
    public sealed class RaceTests
    {
        private readonly List<Object> _created = new List<Object>();
        private GameConfig _config;
        private RaceData _race1, _race2;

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

            _race1 = Race("yaris1");
            _race2 = Race("yaris2");
            _config.raceCourses = new List<RaceData> { _race1, _race2 };
        }

        [TearDown]
        public void TearDown()
        {
            foreach (var o in _created) Object.DestroyImmediate(o);
            _created.Clear();
        }

        // ---------------- Rota ----------------

        [Test]
        public void Path_PassesThroughGates_AndLoops()
        {
            var path = _race1.BuildPath();
            for (int i = 0; i < _race1.GateCount; i++)
                Assert.That(Vector3.Distance(path.Position(path.PointDistance(i)), _race1.gates[i].position), Is.LessThan(0.5f));

            Assert.That(Vector3.Distance(path.Position(0f), path.Position(path.Length)), Is.LessThan(0.5f));
            Assert.That(Vector3.Distance(path.Position(-100f), path.Position(path.Length - 100f)), Is.LessThan(0.5f));
            // 500 m yarıçaplı çember: 2πr ≈ 3142
            Assert.That(path.Length, Is.EqualTo(Mathf.PI * 1000f).Within(60f));
        }

        [Test]
        public void Path_CurvatureSignFollowsTurnDirection()
        {
            var path = _race1.BuildPath(); // saat yönünde = sağa dönüş
            Assert.That(path.Curvature(200f), Is.EqualTo(1f / 500f).Within(0.0006f));
        }

        [Test]
        public void Path_CheckpointDistancesIncreaseAcrossLaps()
        {
            var path = _race1.BuildPath();
            float previous = -1f;
            for (int i = 0; i < _race1.CheckpointCount; i++)
            {
                float d = path.CheckpointDistance(i);
                Assert.That(d, Is.GreaterThan(previous));
                previous = d;
            }
            Assert.That(previous, Is.EqualTo(path.Length * _race1.laps).Within(0.1f), "Son kontrol noktası = bitiş çizgisi");
        }

        [Test]
        public void Path_DistanceTo_MeasuresDeviation()
        {
            var path = _race1.BuildPath();
            Vector3 onTrack = path.Position(150f);
            Assert.That(path.DistanceTo(onTrack, 0f, 400f), Is.LessThan(13f));
            Assert.That(path.DistanceTo(onTrack + Vector3.up * 200f, 0f, 400f), Is.EqualTo(200f).Within(5f));
        }

        // ---------------- Rakipler ----------------

        [Test]
        public void Rival_FasterAircraftFinishesFirst()
        {
            float slow = FinishTime(new AircraftStats(25, 30, 55, 30, 15), 0.95f);
            float fast = FinishTime(new AircraftStats(60, 55, 45, 50, 50), 0.95f);
            Assert.That(fast, Is.LessThan(slow));
        }

        [Test]
        public void Rival_SkillMatters()
        {
            var stats = new AircraftStats(35, 35, 70, 40, 35);
            Assert.That(FinishTime(stats, 1f), Is.LessThan(FinishTime(stats, 0.85f)));
        }

        [Test]
        public void Rival_RubberBandIsLimited()
        {
            var stats = new AircraftStats(35, 35, 70, 40, 35);
            float behindPlayer = FinishTime(stats, 0.95f, 5000f);
            float aheadOfPlayer = FinishTime(stats, 0.95f, -5000f);
            Assert.That(behindPlayer, Is.LessThan(aheadOfPlayer), "Geride kalan rakip biraz hızlanmalı");
            Assert.That(aheadOfPlayer / behindPlayer, Is.LessThan(1.15f), "Lastik bant yarışı belirlememeli");
        }

        // ---------------- Ödül ve kilitler ----------------

        [Test]
        public void RacePosition_GivesStarsAndCoins()
        {
            var economy = _config.economy;
            Assert.That(StarRating.ForRacePosition(1), Is.EqualTo(3));
            Assert.That(StarRating.ForRacePosition(3), Is.EqualTo(1));
            Assert.That(StarRating.ForRacePosition(4), Is.EqualTo(0));
            Assert.That(StarRating.ForRacePosition(6), Is.EqualTo(0));
            Assert.That(economy.RaceCoins(1), Is.EqualTo(150));
            Assert.That(economy.RaceCoins(2), Is.EqualTo(80));
            Assert.That(economy.RaceCoins(3), Is.EqualTo(40));
            Assert.That(economy.RaceCoins(4), Is.EqualTo(economy.raceParticipationCoins));
        }

        [Test]
        public void Races_AreLockedUntilModeUnlocks()
        {
            var p = NewService(1);
            Assert.That(p.IsCourseUnlocked(_race1), Is.False);
            Assert.That(NewService(_config.economy.raceUnlockLevel).IsCourseUnlocked(_race1), Is.True);
        }

        [Test]
        public void PodiumUnlocksNextRace_AndPaysFirstClearOnce()
        {
            var p = NewService(_config.economy.raceUnlockLevel);
            var last = p.ApplyRaceResult(_race1, 4, 90f);
            Assert.That(last.TotalCoins, Is.EqualTo(_config.economy.raceParticipationCoins));
            Assert.That(last.firstClear, Is.False);
            Assert.That(p.IsCourseUnlocked(_race2), Is.False, "4.lük sonraki yarışı açmamalı");
            Assert.That(p.GetCourseProgress(_race1.id).bestTime, Is.EqualTo(0f));

            var third = p.ApplyRaceResult(_race1, 3, 88f);
            Assert.That(third.TotalCoins, Is.EqualTo(40 + _config.economy.firstClearBonusCoins));
            Assert.That(p.IsCourseUnlocked(_race2), Is.True);

            var first = p.ApplyRaceResult(_race1, 1, 80f);
            Assert.That(first.TotalCoins, Is.EqualTo(150));
            Assert.That(first.newBestTime, Is.True);
            Assert.That(p.BestStars(_race1), Is.EqualTo(3));
        }

        [Test]
        public void TotalStars_AreCountedPerMode()
        {
            var p = NewService(_config.economy.raceUnlockLevel);
            p.ApplyRaceResult(_race1, 2, 90f);
            Assert.That(p.TotalStars(GameModeType.Race), Is.EqualTo(2));
            Assert.That(p.TotalStars(GameModeType.Arcade), Is.EqualTo(0));
        }

        [Test]
        public void GameConfig_FindsRacesAndNextRace()
        {
            Assert.That(_config.FindCourse("yaris2"), Is.SameAs(_race2));
            Assert.That(_config.NextCourse(_race1), Is.SameAs(_race2));
            Assert.That(_config.NextCourse(_race2), Is.Null);
        }

        [Test]
        public void ProjectAssets_RacesAreValid()
        {
            var config = Resources.Load<GameConfig>(GameConfig.ResourcePath);
            // Şehirdeki 3 yarış şehrin sınırları içinde; fiyort yarışının araziyle ilişkisi MapTests'te.
            Assert.That(config.CoursesFor(GameModeType.Race, config.DefaultMap), Has.Count.EqualTo(3));
            var ids = new HashSet<string>();
            foreach (var race in config.raceCourses)
            {
                Assert.That(ids.Add(race.id), Is.True, race.id);
                Assert.That(race.rivals.Count, Is.InRange(3, 5), race.displayName);
                foreach (var rival in race.rivals) Assert.That(rival.aircraft, Is.Not.Null, race.displayName);
                if (config.MapOf(race) != config.DefaultMap) continue;

                var path = race.BuildPath();
                for (float d = 0f; d < path.Length; d += 20f)
                {
                    Vector3 p = path.Position(d);
                    Assert.That(p.y, Is.InRange(80f, 600f), $"{race.displayName} irtifa @ {d:0} m");
                    Assert.That(Mathf.Max(Mathf.Abs(p.x), Mathf.Abs(p.z)), Is.LessThan(2500f), race.displayName);
                }
            }
        }

        // ---------------- yardımcılar ----------------

        /// <param name="playerGap">Oyuncu hep bu kadar önde (+) ya da geride (-).</param>
        private float FinishTime(AircraftStats stats, float skill, float playerGap = 0f)
        {
            var path = _race1.BuildPath();
            float finish = path.CheckpointDistance(_race1.CheckpointCount - 1);
            var motor = new RivalMotor(_config.flightTuning.Evaluate(stats), _config.flightTuning, skill, -_race1.startDistance);
            const float dt = 1f / 60f;
            float time = 0f;
            while (motor.Distance < finish)
            {
                motor.Tick(dt, path.Curvature(motor.Distance), motor.Distance + playerGap);
                time += dt;
                Assert.That(time, Is.LessThan(600f), "Rakip yarışı bitiremedi");
            }
            return time;
        }

        private ProgressionService NewService(int level)
        {
            var profile = PlayerProfile.CreateNew(0);
            profile.level = level;
            return new ProgressionService(profile, _config);
        }

        private T Make<T>() where T : ScriptableObject
        {
            var o = ScriptableObject.CreateInstance<T>();
            _created.Add(o);
            return o;
        }

        private RaceData Race(string id)
        {
            var race = Make<RaceData>();
            race.id = id;
            race.displayName = id;
            race.laps = 2;
            for (int i = 0; i < 8; i++)
            {
                float angle = i * Mathf.PI * 2f / 8f;
                var direction = new Vector3(Mathf.Sin(angle), 0f, Mathf.Cos(angle));
                race.gates.Add(new GatePose(direction * 500f + Vector3.up * 150f, Vector3.Cross(Vector3.up, direction), 30f));
            }
            return race;
        }
    }
}
