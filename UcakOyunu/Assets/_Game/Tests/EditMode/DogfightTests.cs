using System.Collections.Generic;
using NUnit.Framework;
using UcakOyunu.Combat;
using UcakOyunu.Data;
using UcakOyunu.Meta;
using UcakOyunu.Modes;
using UnityEngine;
using Object = UnityEngine.Object;

namespace UcakOyunu.Tests
{
    public sealed class DogfightTests
    {
        private readonly List<Object> _created = new List<Object>();
        private GameConfig _config;
        private DogfightData _mission1, _mission2;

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

            _mission1 = Mission("gorev1", starter);
            _mission2 = Mission("gorev2", starter);
            _config.dogfightMissions = new List<DogfightData> { _mission1, _mission2 };
        }

        [TearDown]
        public void TearDown()
        {
            foreach (var o in _created) Object.DestroyImmediate(o);
            _created.Clear();
        }

        // ---------------- Can ----------------

        [Test]
        public void Health_DiesOnce_AndRepairDoesNotResurrect()
        {
            var health = new Health(100f);
            int deaths = 0;
            health.Died += () => deaths++;

            health.Damage(60f);
            health.Repair(0.15f);
            Assert.That(health.Current, Is.EqualTo(55f).Within(0.01f));
            health.Damage(500f);
            health.Damage(10f);
            Assert.That(health.IsDead, Is.True);
            Assert.That(deaths, Is.EqualTo(1));
            health.Repair(0.5f);
            Assert.That(health.IsDead, Is.True, "Onarım ölüyü diriltmemeli");

            health.Revive(0.7f);
            Assert.That(health.Fraction, Is.EqualTo(0.7f).Within(0.01f));
            health.Damage(100f);
            Assert.That(deaths, Is.EqualTo(2), "Dirilen uçak yeniden ölebilmeli");
        }

        [Test]
        public void Health_RepairIsCapped()
        {
            var health = new Health(100f);
            health.Damage(5f);
            health.Repair(0.5f);
            Assert.That(health.Current, Is.EqualTo(100f));
        }

        // ---------------- Nişan ----------------

        [Test]
        public void LeadPoint_BulletMeetsMovingTarget()
        {
            Vector3 shooter = Vector3.zero, shooterVelocity = new Vector3(0f, 0f, 70f);
            Vector3 target = new Vector3(50f, 20f, 300f), targetVelocity = new Vector3(60f, -5f, 10f);
            Assert.That(CombatMath.TryGetLeadPoint(shooter, shooterVelocity, target, targetVelocity, 420f, out Vector3 aim), Is.True);

            // Mermi (atıcı hızı + mermi hızı) ile hedefin en yakın mesafesi çok küçük olmalı.
            Vector3 bulletVelocity = (aim - shooter).normalized * 420f + shooterVelocity;
            float closest = float.MaxValue;
            for (float t = 0f; t < 2f; t += 0.001f)
                closest = Mathf.Min(closest, Vector3.Distance(shooter + bulletVelocity * t, target + targetVelocity * t));
            Assert.That(closest, Is.LessThan(1f));
        }

        [Test]
        public void LeadPoint_FailsWhenTargetIsFasterAndFleeing()
        {
            Assert.That(CombatMath.TryGetLeadPoint(Vector3.zero, Vector3.zero, Vector3.forward * 100f, Vector3.forward * 500f, 420f,
                out Vector3 aim), Is.False);
            Assert.That(aim, Is.EqualTo(Vector3.forward * 100f));
        }

        [Test]
        public void FastBullet_DoesNotTunnelThroughTarget()
        {
            Vector3 from = Vector3.zero, to = Vector3.forward * 20f; // tek karede 20 m
            Assert.That(CombatMath.SegmentHitsSphere(from, to, new Vector3(0f, 3f, 10f), 4f), Is.True);
            Assert.That(CombatMath.SegmentHitsSphere(from, to, new Vector3(0f, 6f, 10f), 4f), Is.False);
            Assert.That(CombatMath.SegmentHitsSphere(from, to, new Vector3(0f, 0f, 30f), 4f), Is.False);
        }

        // ---------------- Kilit ve saldırı sırası ----------------

        [Test]
        public void LockOn_FillsWhileInCone_AndDrainsOutside()
        {
            var lockOn = new LockOn<string>(1f, 0.5f);
            lockOn.Tick(0.6f, "a");
            Assert.That(lockOn.IsLocked, Is.False);
            lockOn.Tick(0.5f, "a");
            Assert.That(lockOn.IsLocked, Is.True);

            lockOn.Tick(0.1f, "b");
            Assert.That(lockOn.IsLocked, Is.False, "Hedef değişince kilit sıfırlanmalı");
            Assert.That(lockOn.Target, Is.EqualTo("b"));

            lockOn.Tick(1f, null);
            Assert.That(lockOn.Target, Is.Null);
        }

        [Test]
        public void AttackSlots_LimitSimultaneousAttackers()
        {
            var slots = new AttackSlots(2);
            object a = new object(), b = new object(), c = new object();
            Assert.That(slots.TryTake(a) && slots.TryTake(b) && slots.TryTake(a), Is.True);
            Assert.That(slots.TryTake(c), Is.False);
            slots.Release(a);
            Assert.That(slots.TryTake(c), Is.True);
            Assert.That(slots.Used, Is.EqualTo(2));
        }

        // ---------------- Pilot ----------------

        [Test]
        public void Pilot_SteersTowardTarget()
        {
            Assert.That(PilotSteering.Compute(Vector3.forward, 0f, Vector3.right).x, Is.GreaterThan(0.5f), "sağdaki hedef → sağa yat");
            Assert.That(PilotSteering.Compute(Vector3.forward, 0f, Vector3.left).x, Is.LessThan(-0.5f), "soldaki hedef → sola yat");
            Assert.That(PilotSteering.Compute(Vector3.forward, 0f, new Vector3(0f, 1f, 1f)).y, Is.GreaterThan(0.5f), "yukarıdaki hedef → burun yukarı");
            Assert.That(PilotSteering.Compute(Vector3.forward, 0f, new Vector3(0f, -1f, 1f)).y, Is.LessThan(-0.5f), "aşağıdaki hedef → burun aşağı");
            Assert.That(PilotSteering.Compute(Vector3.forward, 60f, new Vector3(1f, 0f, 1f)).y, Is.GreaterThan(0.3f), "yatıkken dönüşe çek");
            Assert.That(PilotSteering.Compute(Vector3.forward, 40f, Vector3.forward).x, Is.LessThan(-0.5f), "düz uçarken kanatları düzelt");
        }

        // ---------------- Ödül ve kilitler ----------------

        [Test]
        public void Stars_DependOnRemainingHealth()
        {
            Assert.That(StarRating.ForDogfight(true, 0.6f, 0), Is.EqualTo(3));
            Assert.That(StarRating.ForDogfight(true, 0.59f, 0), Is.EqualTo(2));
            Assert.That(StarRating.ForDogfight(true, 0.29f, 0), Is.EqualTo(1));
            Assert.That(StarRating.ForDogfight(true, 1f, 1), Is.EqualTo(1), "Reklamla devam eden en çok 1 yıldız");
            Assert.That(StarRating.ForDogfight(false, 1f, 0), Is.EqualTo(0));
        }

        [Test]
        public void Rewards_VictoryPaysFull_DefeatPaysHalf_AndUnlocksNext()
        {
            var economy = _config.economy;
            var p = NewService(economy.dogfightUnlockLevel);
            Assert.That(p.IsCourseUnlocked(_mission1), Is.True);

            var lost = p.ApplyDogfightResult(_mission1, 3, 40f, false, 0);
            Assert.That(lost.TotalCoins, Is.EqualTo(Mathf.FloorToInt(3 * economy.dogfightCoinsPerKill * economy.failedRunCoinFactor)));
            Assert.That(p.IsCourseUnlocked(_mission2), Is.False);
            Assert.That(p.GetCourseProgress(_mission1.id).bestTime, Is.EqualTo(0f));

            var won = p.ApplyDogfightResult(_mission1, 4, 60f, true, 3);
            Assert.That(won.TotalCoins, Is.EqualTo(4 * economy.dogfightCoinsPerKill + economy.StarBonus(3) + economy.firstClearBonusCoins));
            Assert.That(p.IsCourseUnlocked(_mission2), Is.True);
            Assert.That(p.TotalStars(GameModeType.Dogfight), Is.EqualTo(3));
            Assert.That(p.TotalStars(GameModeType.Arcade), Is.EqualTo(0));
        }

        [Test]
        public void Missions_AreLockedUntilModeUnlocks()
        {
            Assert.That(NewService(_config.economy.dogfightUnlockLevel - 1).IsCourseUnlocked(_mission1), Is.False);
        }

        [Test]
        public void GameConfig_FindsMissionsAndNextMission()
        {
            Assert.That(_config.FindCourse("gorev2"), Is.SameAs(_mission2));
            Assert.That(_config.NextCourse(_mission1), Is.SameAs(_mission2));
            Assert.That(_config.NextCourse(_mission2), Is.Null);
            Assert.That(_mission1.IsPlayable, Is.True, "Halkasız görev de oynanabilir");
        }

        [Test]
        public void ProjectAssets_MissionsAreValid()
        {
            var config = Resources.Load<GameConfig>(GameConfig.ResourcePath);
            // Şehirdeki 3 görev zorlaşarak sıralanır; diğer haritaların görevleri kendi sıralarında (MapTests).
            Assert.That(config.CoursesFor(GameModeType.Dogfight, config.DefaultMap), Has.Count.EqualTo(3));
            var ids = new HashSet<string>();
            int previous = 0;
            foreach (var mission in config.dogfightMissions)
            {
                Assert.That(ids.Add(mission.id), Is.True, mission.id);
                if (config.MapOf(mission) == config.DefaultMap)
                {
                    Assert.That(mission.EnemyCount, Is.GreaterThan(previous), $"{mission.displayName} öncekinden kalabalık olmalı");
                    previous = mission.EnemyCount;
                }
                foreach (var wave in mission.waves)
                {
                    Assert.That(wave.Count, Is.InRange(1, 6), "HUD'da 6 düşman işareti var");
                    foreach (var enemy in wave.enemies) Assert.That(enemy.aircraft, Is.Not.Null, mission.displayName);
                }

                // GDD: tekrar oynanan 3 yıldızlı zafer 100–250 coin.
                int reward = mission.EnemyCount * config.economy.dogfightCoinsPerKill + config.economy.StarBonus(3);
                Assert.That(reward, Is.InRange(100, 250), mission.displayName);
            }
        }

        // ---------------- yardımcılar ----------------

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

        private DogfightData Mission(string id, AircraftData enemy)
        {
            var mission = Make<DogfightData>();
            mission.id = id;
            mission.displayName = id;
            for (int i = 0; i < 2; i++)
            {
                var wave = new DogfightWave();
                wave.enemies.Add(new DogfightEnemySpec { aircraft = enemy, count = 2, skill = 0.3f });
                mission.waves.Add(wave);
            }
            return mission;
        }
    }
}
