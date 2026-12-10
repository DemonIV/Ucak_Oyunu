using System.IO;
using UcakOyunu.Data;
using UnityEditor;
using UnityEngine;

namespace UcakOyunu.EditorTools
{
    /// <summary>FlightTuning ve 8 uçağın veri asset'lerini plandaki değerlerle oluşturur/günceller.</summary>
    public static class AircraftDataSetup
    {
        public const string DataFolder = "Assets/_Game/Data";
        public const string AircraftFolder = DataFolder + "/Aircraft";
        public const string TuningPath = DataFolder + "/FlightTuning.asset";

        private readonly struct Def
        {
            public readonly string Id, Name, Description;
            public readonly AircraftEra Era;
            public readonly AircraftStats Stats;
            public readonly UnlockType Unlock;
            public readonly int Price, Level, UpgradeBase;
            public readonly string Product;

            public Def(string id, string name, AircraftEra era, AircraftStats stats, UnlockType unlock, int price,
                int level, int upgradeBase, string product, string description)
            {
                Id = id; Name = name; Era = era; Stats = stats; Unlock = unlock; Price = price; Level = level;
                UpgradeBase = upgradeBase; Product = product; Description = description;
            }
        }

        // Plan §3.1 ve §5 — kurgusal isimler; gerçek marka/model adı kullanılmaz.
        private static readonly Def[] Defs =
        {
            new Def("serce", "Serçe", AircraftEra.Propeller, new AircraftStats(25, 30, 55, 30, 15), UnlockType.Free, 0, 1, 25, null,
                "Pervaneli eğitim uçağı. Yavaş ama affedici; uçmayı öğrenmek için ideal."),
            new Def("dogan", "Doğan", AircraftEra.Propeller, new AircraftStats(35, 35, 70, 40, 35), UnlockType.Coins, 2500, 1, 40, null,
                "Çevik pervaneli avcı. Dar parkurlarda rakipsiz manevra."),
            new Def("kartal", "Kartal", AircraftEra.Propeller, new AircraftStats(40, 30, 45, 70, 50), UnlockType.Coins, 6000, 3, 100, null,
                "Ağır zırhlı pervaneli. Hantal ama darbelere dayanıklı."),
            new Def("simsek", "Şimşek", AircraftEra.EarlyJet, new AircraftStats(60, 55, 45, 50, 50), UnlockType.Coins, 15000, 6, 250, null,
                "İlk jet. Pervanelilerin hayal edemeyeceği hız."),
            new Def("atmaca", "Atmaca", AircraftEra.EarlyJet, new AircraftStats(70, 65, 60, 55, 60), UnlockType.Coins, 35000, 8, 580, null,
                "Dengeli jet. Hız ve manevra bir arada."),
            new Def("yildirim", "Yıldırım", AircraftEra.ModernJet, new AircraftStats(80, 75, 75, 65, 70), UnlockType.Coins, 80000, 10, 1300, null,
                "Modern çok rollü jet. Her modda güçlü."),
            new Def("hayalet", "Hayalet", AircraftEra.NextGen, new AircraftStats(88, 85, 82, 70, 80), UnlockType.RealMoney, 0, 1, 1800, "ucak_hayalet",
                "Görünmez avcı. Üstün hız ve ivme."),
            new Def("anka", "Anka", AircraftEra.NextGen, new AircraftStats(95, 92, 90, 80, 88), UnlockType.RealMoney, 0, 1, 2200, "ucak_anka",
                "Geleceğin savaş uçağı. Göklerin efsanesi."),
        };

        [MenuItem("Tools/UcakOyunu/1. Uçak Verilerini Oluştur")]
        public static void CreateAll()
        {
            EnsureFolder(AircraftFolder);
            GetOrCreateTuning();

            for (int i = 0; i < Defs.Length; i++)
            {
                var d = Defs[i];
                string path = $"{AircraftFolder}/Aircraft_{i + 1:00}_{d.Id}.asset";
                var asset = AssetDatabase.LoadAssetAtPath<AircraftData>(path);
                if (asset == null)
                {
                    asset = ScriptableObject.CreateInstance<AircraftData>();
                    AssetDatabase.CreateAsset(asset, path);
                }

                asset.id = d.Id;
                asset.displayName = d.Name;
                asset.description = d.Description;
                asset.era = d.Era;
                asset.sortOrder = i;
                asset.baseStats = d.Stats;
                asset.unlockType = d.Unlock;
                asset.coinPrice = d.Price;
                asset.requiredPlayerLevel = d.Level;
                asset.iapProductId = d.Product;
                asset.upgradeBaseCost = d.UpgradeBase;
                asset.maxUpgradeLevel = 5;
                asset.pointsPerUpgradeLevel = 2;
                asset.upgradeCostGrowth = 1.6f;
                EditorUtility.SetDirty(asset);
            }

            AssetDatabase.SaveAssets();
            Debug.Log($"[UcakOyunu] {Defs.Length} uçak verisi hazır: {AircraftFolder}");
        }

        public static FlightTuning GetOrCreateTuning()
        {
            EnsureFolder(DataFolder);
            var tuning = AssetDatabase.LoadAssetAtPath<FlightTuning>(TuningPath);
            if (tuning != null) return tuning;
            tuning = ScriptableObject.CreateInstance<FlightTuning>();
            AssetDatabase.CreateAsset(tuning, TuningPath);
            AssetDatabase.SaveAssets();
            return tuning;
        }

        public static AircraftData[] LoadAllAircraft()
        {
            var guids = AssetDatabase.FindAssets("t:AircraftData", new[] { AircraftFolder });
            var list = new AircraftData[guids.Length];
            for (int i = 0; i < guids.Length; i++)
                list[i] = AssetDatabase.LoadAssetAtPath<AircraftData>(AssetDatabase.GUIDToAssetPath(guids[i]));
            System.Array.Sort(list, (a, b) => a.sortOrder.CompareTo(b.sortOrder));
            return list;
        }

        public static void EnsureFolder(string path)
        {
            path = path.Replace('\\', '/');
            if (AssetDatabase.IsValidFolder(path)) return;
            string parent = Path.GetDirectoryName(path)?.Replace('\\', '/');
            if (!string.IsNullOrEmpty(parent)) EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
        }
    }
}
