using System.Collections.Generic;
using UcakOyunu.Meta;
using UcakOyunu.Modes;
using UnityEditor;
using UnityEngine;

namespace UcakOyunu.EditorTools
{
    /// <summary>
    /// Ekonomi ayarları, Arcade parkurları (+ yarışlar, Dogfight ve Serbest Uçuş görevleri) ve Resources/GameConfig.asset'i oluşturur/günceller.
    /// Parkurlar tohumlu (seed) rastgele yürüyüşle üretilir → her çalıştırmada aynı sonuç.
    /// </summary>
    public static class MetaSetup
    {
        public const string EconomyPath = AircraftDataSetup.DataFolder + "/EconomyConfig.asset";
        public const string CourseFolder = AircraftDataSetup.DataFolder + "/Courses";
        public const string GameConfigPath = "Assets/_Game/Resources/GameConfig.asset";

        private sealed class CourseSpec
        {
            public string Id, Name, Description;
            public int Gates;
            public float Radius, MaxTurn, MaxClimb, SpacingMin, SpacingMax;
            /// <summary>3 yıldız için gereken ortalama hız (m/s). Serçe ~80, Doğan ~92 ortalar.</summary>
            public float ThreeStarSpeed;
            public bool Alternate, Tutorial;
            public int Seed;
            public Vector3 Spawn;
            public float SpawnHeading;
        }

        // Zorluk: halka sayısı ↑, yarıçap ↓, dönüş/tırmanış ↑, 3 yıldız hızı ↑ (daha iyi uçak/yükseltme ister).
        private static readonly CourseSpec[] Specs =
        {
            new CourseSpec { Id = "egitim", Name = "Eğitim Uçuşu", Description = "Halkalardan geçmeyi öğren.", Tutorial = true,
                Gates = 4, Radius = 30f, MaxTurn = 10f, MaxClimb = 3f, SpacingMin = 300f, SpacingMax = 330f, ThreeStarSpeed = 55f,
                Seed = 7, Spawn = new Vector3(0f, 130f, -2200f), SpawnHeading = 0f },
            new CourseSpec { Id = "isinma", Name = "Isınma Turu", Description = "Geniş halkalar, yumuşak dönüşler.",
                Gates = 10, Radius = 26f, MaxTurn = 22f, MaxClimb = 6f, SpacingMin = 240f, SpacingMax = 300f, ThreeStarSpeed = 70f,
                Seed = 11, Spawn = new Vector3(-1800f, 140f, -2000f), SpawnHeading = 30f },
            new CourseSpec { Id = "yilan", Name = "Yılan Yolu", Description = "Sağa, sola, sağa... Yatarak dön!", Alternate = true,
                Gates = 12, Radius = 24f, MaxTurn = 34f, MaxClimb = 6f, SpacingMin = 220f, SpacingMax = 270f, ThreeStarSpeed = 72f,
                Seed = 23, Spawn = new Vector3(1800f, 150f, -2000f), SpawnHeading = -20f },
            new CourseSpec { Id = "ruzgar", Name = "Rüzgâr Koridoru", Description = "İnişler ve çıkışlar. Dalışta hızlanırsın.",
                Gates = 14, Radius = 22f, MaxTurn = 30f, MaxClimb = 12f, SpacingMin = 230f, SpacingMax = 290f, ThreeStarSpeed = 78f,
                Seed = 37, Spawn = new Vector3(-2000f, 160f, 400f), SpawnHeading = 90f },
            new CourseSpec { Id = "sahin", Name = "Şahin Dalışı", Description = "Keskin dönüşler, küçük halkalar.",
                Gates = 16, Radius = 20f, MaxTurn = 38f, MaxClimb = 16f, SpacingMin = 220f, SpacingMax = 280f, ThreeStarSpeed = 84f,
                Seed = 51, Spawn = new Vector3(2000f, 170f, 600f), SpawnHeading = -90f },
            new CourseSpec { Id = "firtina", Name = "Fırtına Rotası", Description = "En uzun ve en zor parkur. Hızlı bir uçak iste!",
                Gates = 20, Radius = 18f, MaxTurn = 45f, MaxClimb = 18f, SpacingMin = 210f, SpacingMax = 270f, ThreeStarSpeed = 90f,
                Seed = 73, Spawn = new Vector3(0f, 180f, 2200f), SpawnHeading = 180f },
        };

        private const float MinAltitude = 60f;
        private const float MaxAltitude = 360f;
        private const float BoundsSoft = 2000f;
        private const float FlownPathFactor = 1.08f;

        [MenuItem("Tools/UcakOyunu/5. Ekonomi, Parkurlar ve GameConfig")]
        public static void CreateAll()
        {
            var economy = GetOrCreateEconomy();
            var courses = new List<CourseData>();
            foreach (var spec in Specs) courses.Add(CreateCourse(spec));

            AircraftDataSetup.EnsureFolder("Assets/_Game/Resources");
            var config = AssetDatabase.LoadAssetAtPath<GameConfig>(GameConfigPath);
            if (config == null)
            {
                config = ScriptableObject.CreateInstance<GameConfig>();
                AssetDatabase.CreateAsset(config, GameConfigPath);
            }

            config.flightTuning = AircraftDataSetup.GetOrCreateTuning();
            config.economy = economy;
            config.aircraft = new List<Data.AircraftData>(AircraftDataSetup.LoadAllAircraft());
            config.placeholderModel = AssetDatabase.LoadAssetAtPath<GameObject>(PlaceholderPlaneBuilder.PrefabPath);
            config.tutorialCourse = courses.Find(c => c.isTutorial);
            config.arcadeCourses = courses.FindAll(c => !c.isTutorial);
            config.raceCourses = RaceSetup.CreateAll(config);
            config.dogfightMissions = DogfightSetup.CreateAll(config);
            config.freeFlightMissions = FreeFlightSetup.CreateAll();
            MapSetup.CreateAll(config); // haritalar + bölümlerin haritaları + fiyort bölümleri
            EditorUtility.SetDirty(config);
            AssetDatabase.SaveAssets();

            foreach (var c in courses)
                Debug.Log($"[UcakOyunu] Parkur {c.displayName}: {c.GateCount} halka, {c.PathLength():0} m, 3★ {c.threeStarTime:0} sn, 2★ {c.twoStarTime:0} sn");
        }

        public static EconomyConfig GetOrCreateEconomy()
        {
            var economy = AssetDatabase.LoadAssetAtPath<EconomyConfig>(EconomyPath);
            if (economy != null) return economy;

            economy = ScriptableObject.CreateInstance<EconomyConfig>();
            // "Zor ama adil": tekrar oynanan 3 yıldızlı bir bölüm ~60-90 coin. Doğan (2.500) ≈ 30 koşu + reklam ödülleri.
            economy.startingCoins = 0;
            economy.tutorialRewardCoins = 200;
            economy.coinsPerGate = 3;
            economy.starBonusCoins = new[] { 0, 10, 20, 35 };
            economy.firstClearBonusCoins = 60;
            economy.failedRunCoinFactor = 0.5f;
            economy.xpPerRun = 15;
            economy.xpPerStar = 10;
            economy.xpFirstClear = 25;
            economy.levelXpBase = 100;
            economy.levelXpGrowth = 60;
            economy.maxLevel = 50;
            economy.rewardedFreeCoins = 100;
            economy.rewardedFreeCoinsDailyLimit = 3;
            economy.revivesPerRun = 1;
            AssetDatabase.CreateAsset(economy, EconomyPath);
            return economy;
        }

        private static CourseData CreateCourse(CourseSpec spec)
        {
            AircraftDataSetup.EnsureFolder(CourseFolder);
            int order = System.Array.IndexOf(Specs, spec);
            string path = $"{CourseFolder}/Course_{order:00}_{spec.Id}.asset";
            var course = AssetDatabase.LoadAssetAtPath<CourseData>(path);
            if (course == null)
            {
                course = ScriptableObject.CreateInstance<CourseData>();
                AssetDatabase.CreateAsset(course, path);
            }

            course.id = spec.Id;
            course.displayName = spec.Name;
            course.description = spec.Description;
            course.order = order;
            course.isTutorial = spec.Tutorial;
            course.spawnPosition = spec.Spawn;
            course.spawnForward = HeadingToDirection(spec.SpawnHeading);
            course.gates = GenerateGates(spec);

            float flown = course.PathLength() * FlownPathFactor;
            course.threeStarTime = Mathf.Ceil(flown / spec.ThreeStarSpeed);
            course.twoStarTime = Mathf.Ceil(flown / (spec.ThreeStarSpeed * 0.78f));
            EditorUtility.SetDirty(course);
            return course;
        }

        private static List<GatePose> GenerateGates(CourseSpec spec)
        {
            var random = new System.Random(spec.Seed);
            float Range(float min, float max) => min + (float)random.NextDouble() * (max - min);

            var points = new List<Vector3>();
            Vector3 position = spec.Spawn;
            float heading = spec.SpawnHeading;
            float altitude = spec.Spawn.y;
            float previousTurn = 0f;

            for (int i = 0; i < spec.Gates; i++)
            {
                float turn;
                if (i == 0) turn = 0f; // ilk halka düz karşıda
                else if (spec.Alternate) turn = (i % 2 == 0 ? 1f : -1f) * Range(0.6f, 1f) * spec.MaxTurn;
                else turn = Mathf.Lerp(previousTurn, Range(-spec.MaxTurn, spec.MaxTurn), 0.65f);

                // Haritanın kenarına yaklaşınca merkeze doğru dön.
                var flat = new Vector2(position.x, position.z);
                if (flat.magnitude > BoundsSoft)
                {
                    float toCenter = Mathf.Atan2(-position.x, -position.z) * Mathf.Rad2Deg;
                    turn = Mathf.Clamp(Mathf.DeltaAngle(heading, toCenter), -spec.MaxTurn, spec.MaxTurn);
                }
                previousTurn = turn;
                heading += turn;

                float distance = i == 0 ? spec.SpacingMax * 1.25f : Range(spec.SpacingMin, spec.SpacingMax);
                float climb = i == 0 ? 0f : Range(-spec.MaxClimb, spec.MaxClimb);
                altitude = Mathf.Clamp(altitude + Mathf.Tan(climb * Mathf.Deg2Rad) * distance, MinAltitude, MaxAltitude);

                position += HeadingToDirection(heading) * distance;
                position.y = altitude;
                points.Add(position);
            }

            var gates = new List<GatePose>(points.Count);
            for (int i = 0; i < points.Count; i++)
            {
                Vector3 previous = i == 0 ? spec.Spawn : points[i - 1];
                Vector3 next = i == points.Count - 1 ? points[i] + (points[i] - previous) : points[i + 1];
                Vector3 forward = (next - previous).normalized;
                forward.y *= 0.5f; // halkalar fazla yatmasın
                gates.Add(new GatePose(points[i], forward.normalized, spec.Radius));
            }
            return gates;
        }

        private static Vector3 HeadingToDirection(float headingDegrees)
        {
            float r = headingDegrees * Mathf.Deg2Rad;
            return new Vector3(Mathf.Sin(r), 0f, Mathf.Cos(r));
        }

        /// <summary>Sahne kurulumu için: tüm parkurların başlangıçtan son halkaya çizgi parçaları.</summary>
        public static List<(Vector3 a, Vector3 b)> AllCourseSegments(GameConfig config)
        {
            var segments = new List<(Vector3, Vector3)>();
            // Yalnız şehirde uçulan parkurlar (şehir binaları bu hatların altında alçak kalır).
            var city = config.DefaultMap;
            var all = config.arcadeCourses.FindAll(c => c != null && config.MapOf(c) == city);
            if (config.tutorialCourse != null) all.Add(config.tutorialCourse);
            foreach (var course in all)
            {
                Vector3 previous = course.spawnPosition - course.spawnForward * 200f;
                foreach (var gate in course.gates)
                {
                    segments.Add((previous, gate.position));
                    previous = gate.position;
                }
                segments.Add((previous, previous + course.gates[course.gates.Count - 1].forward * 300f));
            }
            return segments;
        }
    }
}
