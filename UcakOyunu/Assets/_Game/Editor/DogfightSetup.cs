using System.Collections.Generic;
using UcakOyunu.Meta;
using UcakOyunu.Modes;
using UnityEditor;
using UnityEngine;

namespace UcakOyunu.EditorTools
{
    /// <summary>Dogfight görevlerini (düşman dalgaları) oluşturur/günceller (MetaSetup çağırır).</summary>
    public static class DogfightSetup
    {
        public const string MissionFolder = AircraftDataSetup.DataFolder + "/Dogfights";

        private sealed class MissionSpec
        {
            public string Id, Name, Description;
            public float HealthScale, DamageScale;
            public int MaxAttackers;
            /// <summary>Dalgalar; her dalgada (uçak, adet, beceri).</summary>
            public (string aircraft, int count, float skill)[][] Waves;
        }

        private static readonly Vector3 Spawn = new Vector3(0f, 280f, -900f);

        // Zorluk: düşman sayısı ↑, düşman uçakları ↑, beceri ↑, aynı anda saldıran ↑.
        // 1: Serçe ile geçilir · 2: Doğan/Kartal sınıfı ister · 3: Şimşek sınıfı ister.
        private static readonly MissionSpec[] Specs =
        {
            new MissionSpec { Id = "savas_devriye", Name = "Sınır Devriyesi", Description = "İlk görev: acemi pilotlar.",
                HealthScale = 0.55f, DamageScale = 0.4f, MaxAttackers = 1,
                Waves = new[]
                {
                    new[] { ("serce", 2, 0.25f) },
                    new[] { ("serce", 2, 0.35f) },
                    new[] { ("serce", 3, 0.4f) }
                } },
            new MissionSpec { Id = "savas_bulut", Name = "Bulut Avı", Description = "Çevik avcılar ve zırhlı bir lider.",
                HealthScale = 0.6f, DamageScale = 0.6f, MaxAttackers = 2,
                Waves = new[]
                {
                    new[] { ("dogan", 3, 0.4f) },
                    new[] { ("dogan", 2, 0.45f), ("kartal", 1, 0.45f) },
                    new[] { ("dogan", 3, 0.5f), ("kartal", 1, 0.55f) }
                } },
            new MissionSpec { Id = "savas_kizil", Name = "Kızıl Filo", Description = "Jetlerden oluşan seçkin filo.",
                HealthScale = 0.7f, DamageScale = 0.7f, MaxAttackers = 3,
                Waves = new[]
                {
                    new[] { ("dogan", 3, 0.55f) },
                    new[] { ("kartal", 2, 0.6f), ("simsek", 1, 0.55f) },
                    new[] { ("simsek", 3, 0.6f) },
                    new[] { ("simsek", 2, 0.65f), ("atmaca", 2, 0.75f) }
                } },
        };

        public static List<DogfightData> CreateAll(GameConfig config)
        {
            AircraftDataSetup.EnsureFolder(MissionFolder);
            var missions = new List<DogfightData>();
            for (int i = 0; i < Specs.Length; i++) missions.Add(CreateMission(Specs[i], i, config));
            return missions;
        }

        private static DogfightData CreateMission(MissionSpec spec, int order, GameConfig config)
        {
            string path = $"{MissionFolder}/Dogfight_{order + 1:00}_{spec.Id}.asset";
            var mission = AssetDatabase.LoadAssetAtPath<DogfightData>(path);
            if (mission == null)
            {
                mission = ScriptableObject.CreateInstance<DogfightData>();
                AssetDatabase.CreateAsset(mission, path);
            }

            mission.id = spec.Id;
            mission.displayName = spec.Name;
            mission.description = spec.Description;
            mission.order = order;
            mission.spawnPosition = Spawn;
            mission.spawnForward = Vector3.forward;
            mission.enemyHealthScale = spec.HealthScale;
            mission.enemyDamageScale = spec.DamageScale;
            mission.maxAttackers = spec.MaxAttackers;

            mission.waves = new List<DogfightWave>();
            foreach (var waveSpec in spec.Waves)
            {
                var wave = new DogfightWave();
                foreach (var (aircraftId, count, skill) in waveSpec)
                {
                    var aircraft = config.FindAircraft(aircraftId);
                    if (aircraft == null) Debug.LogError($"[UcakOyunu] {spec.Name}: '{aircraftId}' uçağı yok.");
                    wave.enemies.Add(new DogfightEnemySpec { aircraft = aircraft, count = count, skill = skill });
                }
                mission.waves.Add(wave);
            }

            EditorUtility.SetDirty(mission);
            Debug.Log($"[UcakOyunu] Dogfight {mission.displayName}: {mission.waves.Count} dalga, {mission.EnemyCount} düşman");
            return mission;
        }
    }
}
