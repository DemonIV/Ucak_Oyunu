using System.Collections.Generic;
using UcakOyunu.Meta;
using UcakOyunu.Modes;
using UnityEditor;
using UnityEngine;

namespace UcakOyunu.EditorTools
{
    /// <summary>
    /// Hava yarışı turlarını ve rakiplerini oluşturur/günceller (MetaSetup çağırır).
    /// Her tur, yarıçapı ve irtifası tohumlu rastgele oynatılmış bir çemberdir → her çalıştırmada aynı sonuç.
    /// </summary>
    public static class RaceSetup
    {
        public const string RaceFolder = AircraftDataSetup.DataFolder + "/Races";

        private sealed class RaceSpec
        {
            public string Id, Name, Description;
            public Vector3 Center; // y = ortalama irtifa
            public float Radius, RadiusVariation, AltitudeVariation, GateRadius;
            public int Gates, Laps, Seed;
            public bool Clockwise;
            public (string pilot, string aircraft, float skill)[] Rivals;
        }

        // Zorluk: rakip sayısı ↑, rakip uçakları ↑, halka yarıçapı ↓, tur kıvrımları ↑.
        // 1: iyi uçulan Serçe kazanır · 2: Doğan sınıfı ister · 3: Şimşek sınıfı ister.
        private static readonly RaceSpec[] Specs =
        {
            new RaceSpec { Id = "yaris_meltem", Name = "Meltem Kupası", Description = "Geniş virajlı ilk yarış.",
                Center = new Vector3(-700f, 170f, -700f), Radius = 520f, RadiusVariation = 0.1f, AltitudeVariation = 20f,
                GateRadius = 36f, Gates = 8, Laps = 2, Seed = 101, Clockwise = true,
                Rivals = new[] { ("Meltem", "serce", 0.84f), ("Lodos", "serce", 0.91f), ("Poyraz", "serce", 0.97f) } },
            new RaceSpec { Id = "yaris_bora", Name = "Bora Grand Prix", Description = "Kıvrımlı üç tur. Çevik bir uçak iste!",
                Center = new Vector3(800f, 200f, -600f), Radius = 560f, RadiusVariation = 0.12f, AltitudeVariation = 40f,
                GateRadius = 32f, Gates = 10, Laps = 3, Seed = 202, Clockwise = false,
                Rivals = new[] { ("Lodos", "serce", 0.95f), ("Keşişleme", "dogan", 0.88f), ("Bora", "kartal", 0.88f), ("Poyraz", "dogan", 0.97f) } },
            new RaceSpec { Id = "yaris_karayel", Name = "Karayel Şampiyonası", Description = "Jetlerle hız yarışı.",
                Center = new Vector3(0f, 240f, 800f), Radius = 720f, RadiusVariation = 0.13f, AltitudeVariation = 60f,
                GateRadius = 28f, Gates = 12, Laps = 3, Seed = 303, Clockwise = true,
                Rivals = new[] { ("Keşişleme", "dogan", 0.98f), ("Bora", "kartal", 0.98f), ("Samyeli", "simsek", 0.88f), ("Poyraz", "simsek", 0.95f), ("Karayel", "atmaca", 0.92f) } },
        };

        public static List<RaceData> CreateAll(GameConfig config)
        {
            AircraftDataSetup.EnsureFolder(RaceFolder);
            var races = new List<RaceData>();
            for (int i = 0; i < Specs.Length; i++) races.Add(CreateRace(Specs[i], i, config));
            return races;
        }

        private static RaceData CreateRace(RaceSpec spec, int order, GameConfig config)
        {
            string path = $"{RaceFolder}/Race_{order + 1:00}_{spec.Id}.asset";
            var race = AssetDatabase.LoadAssetAtPath<RaceData>(path);
            if (race == null)
            {
                race = ScriptableObject.CreateInstance<RaceData>();
                AssetDatabase.CreateAsset(race, path);
            }

            race.id = spec.Id;
            race.displayName = spec.Name;
            race.description = spec.Description;
            race.order = order;
            race.laps = spec.Laps;

            var points = GeneratePoints(spec);
            var trackPath = new RaceTrackPath(points);
            race.gates = new List<GatePose>(points.Count);
            for (int i = 0; i < points.Count; i++)
            {
                Vector3 forward = trackPath.Tangent(trackPath.PointDistance(i));
                forward.y *= 0.5f; // halkalar fazla yatmasın
                race.gates.Add(new GatePose(points[i], forward, spec.GateRadius));
            }

            race.spawnPosition = trackPath.Position(-race.startDistance);
            race.spawnForward = trackPath.Tangent(-race.startDistance);

            race.rivals = new List<RaceRivalSpec>();
            foreach (var (pilot, aircraftId, skill) in spec.Rivals)
            {
                var aircraft = config.FindAircraft(aircraftId);
                if (aircraft == null) Debug.LogError($"[UcakOyunu] {spec.Name}: '{aircraftId}' uçağı yok.");
                race.rivals.Add(new RaceRivalSpec { pilotName = pilot, aircraft = aircraft, skill = skill });
            }

            EditorUtility.SetDirty(race);
            Debug.Log($"[UcakOyunu] Yarış {race.displayName}: {race.GateCount} halka, {race.laps} tur × {trackPath.Length:0} m, {race.RacerCount} uçak");
            return race;
        }

        private static List<Vector3> GeneratePoints(RaceSpec spec)
        {
            var random = new System.Random(spec.Seed);
            float Signed() => (float)random.NextDouble() * 2f - 1f;

            var points = new List<Vector3>(spec.Gates);
            for (int i = 0; i < spec.Gates; i++)
            {
                float angle = (spec.Clockwise ? 1f : -1f) * i * Mathf.PI * 2f / spec.Gates;
                float radius = spec.Radius * (1f + Signed() * spec.RadiusVariation);
                points.Add(spec.Center + new Vector3(Mathf.Sin(angle) * radius, Signed() * spec.AltitudeVariation, Mathf.Cos(angle) * radius));
            }
            return points;
        }

        /// <summary>Sahne kurulumu için: tüm yarış rotaları, kısa çizgi parçaları olarak.</summary>
        public static List<(Vector3 a, Vector3 b)> AllSegments(GameConfig config)
        {
            const int pieces = 80;
            var segments = new List<(Vector3, Vector3)>();
            foreach (var race in config.raceCourses)
            {
                if (race == null || config.MapOf(race) != config.DefaultMap) continue; // yalnız şehirdeki yarışlar
                var path = race.BuildPath();
                for (int i = 0; i < pieces; i++)
                    segments.Add((path.Position(path.Length * i / pieces), path.Position(path.Length * (i + 1) / pieces)));
            }
            return segments;
        }
    }
}
