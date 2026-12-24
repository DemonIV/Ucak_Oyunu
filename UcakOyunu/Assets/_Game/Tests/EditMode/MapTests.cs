using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UcakOyunu.Data;
using UcakOyunu.Meta;
using UcakOyunu.Modes;
using UcakOyunu.World;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace UcakOyunu.Tests
{
    /// <summary>Haritalar: bölüm-harita bağları, Buzul Fiyortu rotalarının araziye çarpmaması, prefab bütçesi, gündüz/gece ayarları.</summary>
    public sealed class MapTests
    {
        private const string ConfigPath = "Assets/_Game/Resources/GameConfig.asset";
        private const string FjordPrefabPath = "Assets/_Game/Art/Maps/BuzulFiyortu/Map_BuzulFiyortu.prefab";

        private static GameConfig Config => AssetDatabase.LoadAssetAtPath<GameConfig>(ConfigPath);
        private static MapData Fjord => Config.FindMap("buzul");

        private static IEnumerable<CourseData> AllCourses(GameConfig config)
        {
            if (config.tutorialCourse != null) yield return config.tutorialCourse;
            foreach (var mode in new[] { GameModeType.Arcade, GameModeType.Race, GameModeType.Dogfight, GameModeType.FreeFlight })
                foreach (var course in config.CoursesFor(mode))
                    yield return course;
        }

        // ---------------- Haritalar ve bölümler ----------------

        [Test]
        public void Config_HasCityIslandAndFjord_CityFirst()
        {
            var config = Config;
            var ids = config.maps.Select(m => m.id).ToList();
            CollectionAssert.AllItemsAreUnique(ids);
            CollectionAssert.IsSubsetOf(new[] { "kiyi", "takimada", "buzul" }, ids);
            Assert.That(config.DefaultMap.id, Is.EqualTo("kiyi"));
            foreach (var map in config.maps)
            {
                Assert.That(map.displayName, Is.Not.Empty, map.id);
                Assert.That(map.dayPreview, Is.Not.Null, $"{map.id}: gündüz önizlemesi yok");
                Assert.That(map.nightPreview, Is.Not.Null, $"{map.id}: gece önizlemesi yok");
            }
        }

        [Test]
        public void EveryCourse_HasAMapFromConfig_AndEveryMapHasCourses()
        {
            var config = Config;
            foreach (var course in AllCourses(config))
            {
                Assert.That(course.map, Is.Not.Null, $"{course.id}: harita atanmamış");
                CollectionAssert.Contains(config.maps, course.map, course.id);
            }
            foreach (var map in config.maps)
                Assert.That(AllCourses(config).Any(c => c.map == map), Is.True, $"{map.id}: hiç bölüm yok");
            Assert.That(config.MapOf(config.tutorialCourse), Is.SameAs(config.DefaultMap));
            Assert.That(config.CoursesFor(GameModeType.FreeFlight, config.FindMap("takimada")).Count, Is.EqualTo(6), "adadaki 6 görev");
            Assert.That(config.freeFlightMissions.All(f => f.map.id == "takimada" || f.map.id == "buzul"), Is.True);
        }

        [Test]
        public void Fjord_HasArcadeRaceAndDogfight_UnlockedAtLevelThree()
        {
            var config = Config;
            var fjord = Fjord;
            Assert.That(config.CoursesFor(GameModeType.Arcade, fjord).Count, Is.GreaterThanOrEqualTo(2));
            Assert.That(config.CoursesFor(GameModeType.Race, fjord).Count, Is.GreaterThanOrEqualTo(1));
            Assert.That(config.CoursesFor(GameModeType.Dogfight, fjord).Count, Is.GreaterThanOrEqualTo(1));
            Assert.That(fjord.requiredLevel, Is.EqualTo(3));
            Assert.That(fjord.environmentPrefab, Is.Not.Null);
            Assert.That(fjord.heightField, Is.Not.Null);
        }

        // ---------------- Rotalar arazinin üstünde ----------------

        [Test]
        public void HeightField_MatchesBlenderData()
        {
            var field = Fjord.heightField;
            Assert.That(field.IsValid, Is.True, "yükseklik verisi okunamadı");
            Assert.That(field.Resolution, Is.EqualTo(641));
            Assert.That(field.Sample(3100f, 900f), Is.EqualTo(258f).Within(1f), "donmuş göl seviyesi");
            Assert.That(field.Sample(200f, -5800f), Is.LessThan(0f), "fiyort ağzının önü deniz olmalı");
            Assert.That(field.Sample(-1500f, 2500f), Is.GreaterThan(150f), "fiyortun batısı dağ olmalı");
        }

        [Test]
        public void FjordArcadeGates_AndStraightLegs_ClearTheTerrain()
        {
            var field = Fjord.heightField;
            foreach (var course in Config.CoursesFor(GameModeType.Arcade, Fjord))
            {
                Vector3 previous = course.spawnPosition;
                Assert.That(previous.y - field.MaxInDisk(previous.x, previous.z, 30f), Is.GreaterThan(25f), $"{course.id}: başlangıç");
                for (int i = 0; i < course.GateCount; i++)
                {
                    var gate = course.gates[i];
                    float bottom = gate.position.y - gate.radius;
                    Assert.That(bottom - field.MaxInDisk(gate.position.x, gate.position.z, gate.radius + 10f), Is.GreaterThan(8f),
                        $"{course.id}: {i + 1}. halkanın altı araziye çok yakın");
                    float clearance = LegClearance(field, previous, gate.position, 20f);
                    Assert.That(clearance, Is.GreaterThan(20f), $"{course.id}: {i}→{i + 1} hattı araziye {clearance:0} m yaklaşıyor");
                    previous = gate.position;
                }
            }
        }

        [Test]
        public void FjordRaceLoop_AndRivalLanes_ClearTheTerrain()
        {
            var field = Fjord.heightField;
            foreach (var race in Config.CoursesFor(GameModeType.Race, Fjord).Cast<RaceData>())
            {
                var path = race.BuildPath();
                for (float d = -race.startDistance; d < path.Length; d += 8f)
                {
                    Vector3 p = path.Position(d);
                    Vector3 t = path.Tangent(d);
                    var side = new Vector3(t.z, 0f, -t.x).normalized;
                    Assert.That(p.y - field.MaxInDisk(p.x, p.z, 20f), Is.GreaterThan(18f), $"{race.id}: {d:0} m'de eğri araziye yakın");
                    foreach (float lane in new[] { -20f, 20f })
                    {
                        Vector3 q = p + side * lane;
                        Assert.That(q.y - field.Sample(q.x, q.z), Is.GreaterThan(15f), $"{race.id}: {d:0} m'de {lane:+0;-0} m şeridi araziye yakın");
                    }
                }
            }
        }

        [Test]
        public void FjordClimbs_AreFlyable()
        {
            foreach (var course in Config.CoursesFor(GameModeType.Arcade, Fjord).Concat(Config.CoursesFor(GameModeType.Race, Fjord)))
            {
                Vector3 previous = course.spawnPosition;
                foreach (var gate in course.gates)
                {
                    Vector3 leg = gate.position - previous;
                    float slope = Mathf.Abs(leg.y) / Mathf.Max(1f, new Vector2(leg.x, leg.z).magnitude);
                    Assert.That(slope, Is.LessThan(0.42f), $"{course.id}: {leg.y:0} m irtifa farkı çok dik");
                    previous = gate.position;
                }
            }
        }

        [Test]
        public void FjordDogfight_SpawnAndArenaAreAboveTerrain()
        {
            var field = Fjord.heightField;
            foreach (var mission in Config.CoursesFor(GameModeType.Dogfight, Fjord).Cast<DogfightData>())
            {
                Assert.That(mission.spawnPosition.y - field.MaxInDisk(mission.spawnPosition.x, mission.spawnPosition.z, 200f), Is.GreaterThan(100f));
                Assert.That(mission.arenaCenter.y - field.MaxInDisk(mission.arenaCenter.x, mission.arenaCenter.z, 200f), Is.GreaterThan(100f));
                Vector3 offset = mission.spawnPosition - mission.arenaCenter;
                Assert.That(new Vector2(offset.x, offset.z).magnitude, Is.LessThan(mission.arenaRadius), "başlangıç savaş alanının içinde olmalı");
                Assert.That(mission.ceiling, Is.GreaterThan(mission.arenaCenter.y + 300f));
                Assert.That(Fjord.worldHalfSize, Is.GreaterThan(Mathf.Abs(mission.spawnPosition.z) + 200f));
            }
        }

        // ---------------- Fiyortta Serbest Uçuş ----------------

        private static Runway[] FjordRunways() =>
            AssetDatabase.LoadAssetAtPath<GameObject>(FjordPrefabPath).GetComponentsInChildren<Runway>(true);

        [Test]
        public void FjordRunways_AreFlat_AndHaveAClearApproach()
        {
            var field = Fjord.heightField;
            var runways = FjordRunways();
            CollectionAssert.AreEquivalent(new[] { "ada", "gol" }, runways.Select(r => r.Id).ToArray());
            foreach (var runway in runways)
            {
                var t = runway.transform;
                float surface = t.position.y - IslandMap.RunwayThickness;
                for (float along = -0.5f; along <= 0.5f; along += 0.125f)
                for (float across = -0.5f; across <= 0.5f; across += 0.5f)
                {
                    Vector3 p = t.TransformPoint(new Vector3(across * 40f, 0f, along * 560f));
                    Assert.That(field.Sample(p.x, p.z), Is.EqualTo(surface).Within(0.6f), $"{runway.DisplayName}: pist düz değil ({along:0.00}, {across})");
                }

                int clear = 0;
                foreach (var direction in new[] { t.forward, -t.forward })
                {
                    Vector3 threshold = runway.Threshold(direction);
                    bool ok = true;
                    for (float d = 0f; d <= 1500f && ok; d += 25f)
                    {
                        // Eşiğin hemen önü pist düzlüğü (önlük); ötesinde 4° süzülüş hattının en az 8 m altı.
                        Vector3 p = threshold - direction * d;
                        float terrain = field.MaxInDisk(p.x, p.z, 25f);
                        float glide = runway.Center.y + d * Mathf.Tan(4f * Mathf.Deg2Rad) + 4f;
                        ok = d < 120f ? terrain < runway.Center.y + 5f : terrain < glide - 8f;
                    }
                    if (ok) clear++;
                }
                Assert.That(clear, Is.GreaterThanOrEqualTo(runway.Id == "ada" ? 2 : 1), $"{runway.DisplayName}: açık yaklaşma yönü yok");
            }
        }

        [Test]
        public void FjordFlights_UseFjordRunways_AndTargetsSitRight()
        {
            var field = Fjord.heightField;
            var ids = FjordRunways().Select(r => r.Id).ToList();
            var flights = Config.CoursesFor(GameModeType.FreeFlight, Fjord).Cast<FreeFlightData>().ToList();
            Assert.That(flights.Count, Is.InRange(2, 6));
            foreach (var mission in flights)
            {
                CollectionAssert.Contains(ids, mission.startRunwayId, mission.displayName);
                Assert.That(mission.HasLanding, Is.True, mission.displayName);
                foreach (var task in mission.tasks)
                {
                    if (!string.IsNullOrEmpty(task.runwayId)) CollectionAssert.Contains(ids, task.runwayId, $"{mission.displayName}: {task.label}");
                    foreach (var p in task.points)
                    {
                        float ground = Mathf.Max(0f, field.Sample(p.x, p.z));
                        switch (task.type)
                        {
                            case FlightTaskType.Balloon:
                                Assert.That(p.y - field.MaxInDisk(p.x, p.z, 30f), Is.GreaterThan(40f), $"{mission.displayName}: balon araziye yakın");
                                break;
                            case FlightTaskType.Deliver:
                                Assert.That(p.y, Is.EqualTo(ground).Within(6f), $"{mission.displayName}: {task.label} hedefi yerde olmalı");
                                break;
                            case FlightTaskType.Photo:
                                Assert.That(p.y - field.MaxInDisk(p.x, p.z, 40f), Is.GreaterThan(20f), $"{mission.displayName}: fotoğraf noktası havada olmalı");
                                break;
                        }
                    }
                }
            }
        }

        private static float LegClearance(MapHeightField field, Vector3 a, Vector3 b, float radius)
        {
            float best = float.MaxValue;
            int steps = Mathf.Max(2, Mathf.CeilToInt(Vector3.Distance(a, b) / 10f));
            for (int i = 0; i <= steps; i++)
            {
                Vector3 p = Vector3.Lerp(a, b, i / (float)steps);
                best = Mathf.Min(best, p.y - field.MaxInDisk(p.x, p.z, radius));
            }
            return best;
        }

        // ---------------- Prefab ve ışık ----------------

        [Test]
        public void FjordPrefab_HasCollisionWaterLodsAndStaysInBudget()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(FjordPrefabPath);
            Assert.That(prefab, Is.Not.Null);
            var renderers = prefab.GetComponentsInChildren<Renderer>(true);
            Assert.That(renderers.Length, Is.LessThan(120), "en çok ~40'ı aynı anda görünmeli (çizim çağrısı bütçesi)");
            foreach (var r in renderers)
                Assert.That(r.sharedMaterials.All(m => m != null), Is.True, $"{r.name}: malzemesi eksik");

            Assert.That(prefab.transform.Find("Water"), Is.Not.Null);
            var ground = prefab.transform.Find("GroundCollider");
            Assert.That(ground != null && ground.GetComponent<BoxCollider>() != null, Is.True, "deniz yüzeyinde çarpışma kutusu yok");
            Assert.That(prefab.GetComponentsInChildren<MeshCollider>(true).Length, Is.GreaterThanOrEqualTo(25));
            Assert.That(prefab.GetComponentsInChildren<LODGroup>(true).Length, Is.GreaterThanOrEqualTo(10));

            var terrain = prefab.transform.Find("Terrain").GetComponentsInChildren<Renderer>(true);
            Assert.That(terrain.All(r => r.shadowCastingMode == ShadowCastingMode.Off), Is.True,
                "arazi gölge çizmemeli: dağ gölgeleri pişmiş, gerçek zamanlı gölge 50 m");
            Assert.That(PlayerSettings.bakeCollisionMeshes, Is.True, "okunamaz arazi örgüleri için çarpıştırıcılar önceden pişmeli");

            var night = prefab.GetComponentsInChildren<DayNightObject>(true);
            Assert.That(night.Any(n => n.Mode == DayNightObject.Visibility.NightOnly), Is.True);
        }

        [Test]
        public void MapShaders_CompileWithoutErrors()
        {
            foreach (var name in new[] { "UcakOyunu/Vertex Color Lit", "UcakOyunu/Glow Additive", "UcakOyunu/Night Sky", "UcakOyunu/City Atlas Lit" })
            {
                var shader = Shader.Find(name);
                Assert.That(shader, Is.Not.Null, name);
                Assert.That(ShaderUtil.ShaderHasError(shader), Is.False, name);
            }
        }

        [Test]
        public void NightPresets_AreComplete_AndFjordDayFollowsBakedSun()
        {
            foreach (var map in Config.maps)
            {
                var night = map.night;
                Assert.That(night.apply, Is.True, map.id);
                Assert.That(night.skybox, Is.Not.Null, map.id);
                Assert.That(night.reflection, Is.Not.Null, $"{map.id}: gece yansıması yok (gündüz göğü sularda parlar)");
                Assert.That(night.fogDensity, Is.GreaterThan(0f), map.id);
                Assert.That(night.sunIntensity, Is.InRange(0.2f, 1.2f), map.id);
            }
            var day = Fjord.day;
            Assert.That(day.apply, Is.True);
            var meta = JsonUtility.FromJson<SunMeta>(System.IO.File.ReadAllText("Assets/_Game/Art/Maps/BuzulFiyortu/Fjord_Meta.json"));
            Assert.That(day.sunEuler.x, Is.EqualTo(meta.sunEuler.x).Within(0.01f), "güneş açısı Blender'daki pişmiş gölgeyle aynı olmalı");
            Assert.That(day.sunEuler.y, Is.EqualTo(meta.sunEuler.y).Within(0.01f));
            Assert.That(Fjord.night.skybox.GetFloat("_AuroraIntensity"), Is.GreaterThan(0f), "fiyort gecesinde kutup ışıkları");
        }

        [System.Serializable]
        private sealed class SunMeta
        {
            public Vector3 sunEuler;
        }

        [Test]
        public void CityNightMaterials_GlowThroughWindows()
        {
            var city = Config.FindMap("kiyi");
            Assert.That(city.nightMaterials.Count, Is.EqualTo(1), "şehrin tek malzemesi, tek gece sürümü");
            var swap = city.nightMaterials[0];
            Assert.That(swap.from.shader.name, Is.EqualTo("UcakOyunu/City Atlas Lit"));
            Assert.That(swap.from.GetFloat("_EmissionStrength"), Is.EqualTo(0f), "gündüz pencereler yanmaz");
            Assert.That(swap.to.shader, Is.SameAs(swap.from.shader));
            Assert.That(swap.to.GetFloat("_EmissionStrength"), Is.GreaterThan(1f));
            Assert.That(swap.to.GetTexture("_EmissionArray"), Is.InstanceOf<Texture2DArray>());
        }

        // ---------------- Haritaya göre ilerleme ----------------

        private readonly List<Object> _created = new List<Object>();

        [TearDown]
        public void TearDown()
        {
            foreach (var o in _created) Object.DestroyImmediate(o);
            _created.Clear();
        }

        private T Make<T>() where T : ScriptableObject
        {
            var o = ScriptableObject.CreateInstance<T>();
            _created.Add(o);
            return o;
        }

        private CourseData Course(string id, MapData map)
        {
            var c = Make<CourseData>();
            c.id = id;
            c.map = map;
            c.gates = new List<GatePose> { new GatePose(Vector3.forward * 100f, Vector3.forward, 20f) };
            return c;
        }

        [Test]
        public void Progression_MapsUnlockByLevel_AndCoursesChainWithinEachMap()
        {
            var config = Make<GameConfig>();
            config.economy = Make<EconomyConfig>();
            var starter = Make<AircraftData>();
            starter.id = PlayerProfile.StarterAircraftId;
            starter.unlockType = UnlockType.Free;
            config.aircraft = new List<AircraftData> { starter };
            var city = Make<MapData>();
            city.id = "a";
            var fjord = Make<MapData>();
            fjord.id = "b";
            fjord.requiredLevel = 3;
            config.maps = new List<MapData> { city, fjord };
            var a1 = Course("a1", city);
            var b1 = Course("b1", fjord);
            var a2 = Course("a2", city);
            var b2 = Course("b2", fjord);
            config.arcadeCourses = new List<CourseData> { a1, b1, a2, b2 };

            var profile = PlayerProfile.CreateNew(0);
            var p = new ProgressionService(profile, config);
            Assert.That(p.IsCourseUnlocked(a1), Is.True);
            Assert.That(p.IsCourseUnlocked(a2), Is.False, "aynı haritadaki önceki bölüm bitmeden açılmaz");
            Assert.That(p.IsMapUnlocked(fjord), Is.False);
            Assert.That(p.IsCourseUnlocked(b1), Is.False, "harita seviyesi gelmeden açılmaz");

            p.ApplyRunResult(a1, new RunResult(1, 1, 10f, true, 3));
            Assert.That(p.IsCourseUnlocked(a2), Is.True, "araya başka haritanın bölümü girse de zincir haritanın içinde");

            profile.level = 3;
            Assert.That(p.IsMapUnlocked(fjord), Is.True);
            Assert.That(p.IsCourseUnlocked(b1), Is.True, "haritanın ilk bölümü, diğer haritanın ilerlemesinden bağımsız");
            Assert.That(p.IsCourseUnlocked(b2), Is.False);

            Assert.That(config.NextCourse(a1), Is.SameAs(a2));
            Assert.That(config.NextCourse(b1), Is.SameAs(b2));
            Assert.That(config.NextCourse(a2), Is.Null);
            CollectionAssert.AreEqual(new[] { b1, b2 }, config.CoursesFor(GameModeType.Arcade, fjord));
            Assert.That(p.TotalStars(GameModeType.Arcade, city), Is.EqualTo(3));
            Assert.That(p.TotalStars(GameModeType.Arcade, fjord), Is.EqualTo(0));
        }
    }
}
