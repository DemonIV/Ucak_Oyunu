using System.Collections.Generic;
using UcakOyunu.Modes;
using UcakOyunu.World;
using UnityEditor;
using UnityEngine;

namespace UcakOyunu.EditorTools
{
    /// <summary>Serbest Uçuş görevlerini oluşturur/günceller (MetaSetup çağırır). Yerler <see cref="IslandMap"/>'ten gelir.</summary>
    public static class FreeFlightSetup
    {
        public const string MissionFolder = AircraftDataSetup.DataFolder + "/FreeFlights";
        /// <summary>Teslimatta hedefin bu kadar (m) üstünden geçilmeli.</summary>
        private const float DropHeight = 140f;
        private const float DropRadius = 90f;

        private sealed class MissionSpec
        {
            public string Id, Name, Description;
            /// <summary>Kalkış pisti; boşsa havada başlar (Spawn, SpawnHeading).</summary>
            public string StartRunway;
            public Vector3 Spawn;
            public float SpawnHeading;
            public int Coins;
            public float TimeLimit, ThreeStar = 60f, TwoStar = 90f;
            public bool FreeRoam;
            public List<FlightTask> Tasks;
            public List<GatePose> Gates = new List<GatePose>();
        }

        public static List<FreeFlightData> CreateAll()
        {
            AircraftDataSetup.EnsureFolder(MissionFolder);
            var missions = new List<FreeFlightData>();
            var specs = Specs();
            for (int i = 0; i < specs.Length; i++) missions.Add(CreateMission(specs[i], i));
            return missions;
        }

        // Zorluk: gezinti → teslimat → keşif → halka (süre) → arama-kurtarma (süre) → dağ pistine iniş (süre).
        private static MissionSpec[] Specs() => new[]
        {
            new MissionSpec
            {
                Id = "ucus_gezinti", Name = "Ada Gezintisi", Description = "Süre yok: gez, balonları topla, istediğin piste in.",
                StartRunway = IslandMap.MainRunway, Coins = 80, FreeRoam = true,
                Tasks = new List<FlightTask>
                {
                    Balloons("Balonları topla", "Hızlanınca joystick'i yukarı çek ve kalk. Balonların içinden geç!",
                        P(330f, -700f, 80f), P(760f, -520f, 110f), P(1020f, -120f, 100f), P(950f, 300f, 110f),
                        P(1250f, 700f, 130f), P(760f, 1180f, 150f), P(40f, 1230f, 130f), P(-600f, 1050f, 120f),
                        P(-1000f, 520f, 110f), P(-900f, -20f, 90f), P(-1060f, -420f, 90f), P(-760f, -760f, 80f)),
                    Land("Bir piste in", "Halkaları izle, pist yaklaşınca FREN'e bas ve yavaşça alçal.", null)
                }
            },
            new MissionSpec
            {
                Id = "ucus_posta", Name = "Posta Uçuşu", Description = "Köye ve fenere yardım bırak, havaalanına dön.",
                StartRunway = IslandMap.MainRunway, Coins = 90, ThreeStar = 85f, TwoStar = 120f,
                Tasks = new List<FlightTask>
                {
                    Deliver("Köye yardım bırak", "Alçaktan köyün üstünden geç: kutu kendiliğinden bırakılır.", IslandMap.Village),
                    Deliver("Fenere erzak bırak", "Deniz fenerinin üstünden alçaktan geç.", IslandMap.Lighthouse),
                    Land("Merkez Havaalanı'na in", "Halkaları izle, FREN'e bas ve yavaşça alçal.", IslandMap.MainRunway)
                }
            },
            new MissionSpec
            {
                Id = "ucus_kasif", Name = "Ada Kâşifi", Description = "Adaların dört köşesini fotoğrafla.",
                StartRunway = IslandMap.MainRunway, Coins = 130, ThreeStar = 155f, TwoStar = 205f,
                Tasks = new List<FlightTask>
                {
                    Photos("Fotoğrafla", "Işık sütunlarının yanından geç: fotoğraf kendiliğinden çekilir. Sıra sana kalmış!", 150f, false,
                        At(IslandMap.Lighthouse), At(IslandMap.Ruins), At(IslandMap.Peak), At(IslandMap.Shipwreck)),
                    Land("Bir piste in", "Fotoğraflar tamam! En yakın piste in.", null)
                }
            },
            new MissionSpec
            {
                Id = "ucus_kanyon", Name = "Kanyon Koşusu", Description = "Kanyonun içinden alçaktan geç, adayı dolan.",
                Spawn = new Vector3(IslandMap.CanyonX(80f) - 40f, 110f, -520f), SpawnHeading = 0f,
                Coins = 100, TimeLimit = 115f, ThreeStar = 72f, TwoStar = 92f,
                Tasks = new List<FlightTask> { new FlightTask { type = FlightTaskType.Gates, label = "Halkalar", hint = "Kanyon duvarlarına dikkat! Kaçan halka 4 saniye ceza." } },
                Gates = CanyonGates()
            },
            new MissionSpec
            {
                Id = "ucus_kurtarma", Name = "Kurtarma Operasyonu", Description = "Kayıp gemiyi bul, yardım bırak, Adacık'a in.",
                StartRunway = IslandMap.MainRunway, Coins = 140, TimeLimit = 210f, ThreeStar = 120f, TwoStar = 160f,
                Tasks = new List<FlightTask>
                {
                    Photos("Batık gemiyi bul", "Gemi doğu kıyısının açığında kayboldu. Işık sütununu gözünle ara!", 220f, true, At(IslandMap.Shipwreck)),
                    Deliver("Gemiye can salı bırak", "Geri dön ve geminin üstünden alçaktan geç.", IslandMap.Shipwreck),
                    Land("Adacık Pisti'ne in", "Pist güneyde. Halkaları izle, FREN'le yavaşla.", IslandMap.IsletRunway)
                }
            },
            new MissionSpec
            {
                Id = "ucus_yuva", Name = "Kartal Yuvası", Description = "Dağın tepesindeki kısa piste in.",
                StartRunway = IslandMap.IsletRunway, Coins = 190, TimeLimit = 170f, ThreeStar = 95f, TwoStar = 125f,
                Tasks = new List<FlightTask>
                {
                    Balloons("Zirveyi dolan", "Dağın çevresindeki balonları sırayla ya da istediğin gibi topla.",
                        P(1350f, 100f, 170f), P(430f, 640f, 70f), P(-150f, 1080f, 200f), P(520f, 1420f, 290f)),
                    Land("Kartal Yuvası'na in", "Kısa pist! Erken yavaşla, burnunu fazla eğme.", IslandMap.PeakRunway)
                }
            },
        };

        private static List<GatePose> CanyonGates()
        {
            var points = new List<Vector3>();
            for (float z = 60f; z <= 1180f; z += 112f)
            {
                float x = IslandMap.CanyonX(z);
                // Kanyon tabanı: önde ve arkada da duvara değmesin.
                float ground = Mathf.Max(IslandMap.Surface(x, z), Mathf.Max(IslandMap.Surface(x, z - 50f), IslandMap.Surface(x, z + 50f)));
                points.Add(new Vector3(x, ground + 48f, z));
            }
            points.Add(P(260f, 1440f, 130f));
            points.Add(P(720f, 1430f, 150f));
            points.Add(P(1150f, 1180f, 140f));
            points.Add(P(1360f, 720f, 120f));
            points.Add(P(1300f, 200f, 100f));
            points.Add(P(1020f, -220f, 100f));

            var gates = new List<GatePose>();
            for (int i = 0; i < points.Count; i++)
            {
                Vector3 previous = points[Mathf.Max(0, i - 1)];
                Vector3 next = points[Mathf.Min(points.Count - 1, i + 1)];
                Vector3 forward = (next - previous).normalized;
                forward.y *= 0.5f;
                gates.Add(new GatePose(points[i], forward, 24f));
            }
            return gates;
        }

        // ---------------- Adım yardımcıları ----------------

        private static Vector3 P(float x, float z, float above) => IslandMap.Above(x, z, above);
        private static Vector3 At(Vector2 place) => IslandMap.Above(place, 60f);

        private static FlightTask Balloons(string label, string hint, params Vector3[] points) =>
            new FlightTask { type = FlightTaskType.Balloon, label = label, hint = hint, points = new List<Vector3>(points), radius = 36f };

        private static FlightTask Photos(string label, string hint, float radius, bool hideDirection, params Vector3[] points) =>
            new FlightTask
            {
                type = FlightTaskType.Photo, label = label, hint = hint, points = new List<Vector3>(points), radius = radius,
                hideDirection = hideDirection
            };

        private static FlightTask Deliver(string label, string hint, Vector2 place) =>
            new FlightTask
            {
                type = FlightTaskType.Deliver, label = label, hint = hint, points = new List<Vector3> { IslandMap.Above(place, 0f) },
                radius = DropRadius, maxHeight = DropHeight
            };

        private static FlightTask Land(string label, string hint, string runwayId) =>
            new FlightTask { type = FlightTaskType.Land, label = label, hint = hint, runwayId = runwayId };

        // ---------------- Asset ----------------

        private static FreeFlightData CreateMission(MissionSpec spec, int order)
        {
            string path = $"{MissionFolder}/Flight_{order + 1:00}_{spec.Id}.asset";
            var mission = AssetDatabase.LoadAssetAtPath<FreeFlightData>(path);
            if (mission == null)
            {
                mission = ScriptableObject.CreateInstance<FreeFlightData>();
                AssetDatabase.CreateAsset(mission, path);
            }

            mission.id = spec.Id;
            mission.displayName = spec.Name;
            mission.description = spec.Description;
            mission.order = order;
            mission.startRunwayId = spec.StartRunway;
            mission.spawnPosition = spec.Spawn;
            mission.spawnForward = Quaternion.Euler(0f, spec.SpawnHeading, 0f) * Vector3.forward;
            if (!string.IsNullOrEmpty(spec.StartRunway))
            {
                if (IslandMap.TryGetRunway(spec.StartRunway, out var site))
                {
                    mission.spawnPosition = site.TakeoffPoint;
                    mission.spawnForward = site.Forward;
                }
                else
                {
                    Debug.LogError($"[UcakOyunu] {spec.Name}: '{spec.StartRunway}' pisti haritada yok.");
                }
            }

            mission.tasks = spec.Tasks;
            mission.gates = spec.Gates;
            mission.rewardCoins = spec.Coins;
            mission.timeLimit = spec.TimeLimit;
            mission.threeStarTime = spec.ThreeStar;
            mission.twoStarTime = spec.TwoStar;
            mission.freeRoam = spec.FreeRoam;
            EditorUtility.SetDirty(mission);
            Debug.Log($"[UcakOyunu] Serbest Uçuş {mission.displayName}: {mission.tasks.Count} adım, {mission.rewardCoins} coin");
            return mission;
        }
    }
}
