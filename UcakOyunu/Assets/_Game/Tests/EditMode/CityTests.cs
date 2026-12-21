using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UcakOyunu.World;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace UcakOyunu.Tests
{
    /// <summary>Kıyı şehri: harita kuralları, uçuş hattı sınırları, üretim bütçesi, sahnelere bağlantı.</summary>
    public sealed class CityTests
    {
        private static readonly string[] CityScenes =
        {
            "Assets/_Game/Scenes/Arcade.unity", "Assets/_Game/Scenes/Race.unity", "Assets/_Game/Scenes/Dogfight.unity",
        };

        [Test]
        public void Layout_IsTheSameForTheSameSeed()
        {
            var a = CityLayout.Generate(11, null);
            var b = CityLayout.Generate(11, null);
            Assert.AreEqual(a.buildings.Count, b.buildings.Count);
            Assert.AreEqual(a.primitives.Count, b.primitives.Count);
            Assert.AreEqual(a.solids.Count, b.solids.Count);
            for (int i = 0; i < a.buildings.Count; i += 97)
                Assert.AreEqual(a.buildings[i].Top, b.buildings[i].Top, 1e-4f);
        }

        [Test]
        public void Buildings_StandOnLand_InsideTheirBlock_BelowTheSkyline()
        {
            var layout = CityLayout.Generate(5, null);
            Assert.Greater(layout.buildings.Count, 3000, "şehir seyrek");
            foreach (var b in layout.buildings)
            {
                Assert.IsNotEmpty(b.tiers);
                Rect f = b.tiers[0].footprint;
                int bx = Mathf.FloorToInt(f.center.x / CityLayout.Block), bz = Mathf.FloorToInt(f.center.y / CityLayout.Block);
                Assert.IsFalse(CityLayout.IsWater(bx, bz), $"bina suda: {f.center}");
                Rect area = CityLayout.Buildable(bx, bz);
                foreach (var t in b.tiers)
                {
                    Assert.GreaterOrEqual(t.footprint.xMin, area.xMin - 0.01f, "bina kaldırıma taşıyor");
                    Assert.LessOrEqual(t.footprint.xMax, area.xMax + 0.01f, "bina kaldırıma taşıyor");
                    Assert.GreaterOrEqual(t.footprint.yMin, area.yMin - 0.01f, "bina kaldırıma taşıyor");
                    Assert.LessOrEqual(t.footprint.yMax, area.yMax + 0.01f, "bina kaldırıma taşıyor");
                    Assert.Greater(t.top, t.bottom, "kat yüksekliği yok");
                }
                Assert.LessOrEqual(b.Top, 330f, "gökdelen fazla yüksek");
                Assert.GreaterOrEqual(b.Top, CityLayout.MinBuilding - 0.01f);
            }
        }

        [Test]
        public void HeightCaps_KeepBuildingsUnderTheFlightLine()
        {
            // Merkezden geçen alçak bir hat: yakınında hiçbir şey hattın 45 m altından yükseğe çıkmaz.
            var cap = new CityHeightCap(new Vector3(-2600f, 150f, -900f), new Vector3(2600f, 150f, -900f), 120f, 45f);
            var free = CityLayout.Generate(3, null);
            var capped = CityLayout.Generate(3, new[] { cap });

            bool Near(Bounds s) => Mathf.Abs(s.center.z - (-900f)) - s.extents.z < 120f;
            Assert.IsTrue(free.solids.Any(s => Near(s) && s.max.y > 105f), "sınırsız şehirde hat boyunca yüksek bina olmalı");
            foreach (var s in capped.solids.Where(Near))
                Assert.LessOrEqual(s.max.y, 105.01f, $"hattın altında yüksek bina: {s.center} tepe {s.max.y:0.0}");
        }

        [Test]
        public void City_HasRiversParksBridgesLandmarkAndBoats()
        {
            var layout = CityLayout.Generate(9, null);
            Assert.IsTrue(CityLayout.IsWater(-13, 0) && CityLayout.IsWater(-12, 0), "batı nehri");
            Assert.IsTrue(CityLayout.IsWater(10, 0), "doğu kanalı");
            Assert.IsTrue(CityLayout.IsWater(0, -16), "körfez");
            Assert.IsFalse(CityLayout.IsWater(0, 0), "merkez kara");
            Assert.Greater(layout.ParkBlocks, 20, "park az");
            Assert.IsFalse(float.IsNaN(layout.landmark.x), "seyir kulesi yok");
            Assert.Greater(layout.primitives.Count(p => p.solid == CitySolid.Hull), 10, "tekne az");
            Assert.Greater(layout.primitives.Count(p => p.solid == CitySolid.Beam), 40, "asma köprü halatı yok");
            Assert.Greater(layout.quays.Count, 100, "rıhtım yok");
        }

        [Test]
        public void Generator_BuildsHiddenChunksWithColliders_WithinMobileBudget()
        {
            var go = new GameObject("CityTest");
            try
            {
                var generator = go.AddComponent<CityGenerator>(); // editörde de kurar (ExecuteAlways)
                Assert.IsNotNull(generator.Root, "şehir kurulmadı");
                Assert.AreEqual(HideFlags.HideAndDontSave, generator.Root.hideFlags, "editörde üretilen şehir sahneye kaydedilmemeli");
                Assert.Less(generator.TriangleCount, 320000, "telefon için fazla üçgen");
                Assert.Greater(generator.ChunkCount, 20);
                var colliders = generator.Root.GetComponentsInChildren<BoxCollider>(true);
                Assert.AreEqual(generator.Layout.solids.Count, colliders.Length, "her bina kademesi çarpışmalı");
                foreach (var r in generator.Root.GetComponentsInChildren<MeshRenderer>(true))
                    Assert.LessOrEqual(r.sharedMaterials.Length, 9, "bölge başına en çok 9 malzeme");

                var root = generator.Root;
                Object.DestroyImmediate(go);
                go = null;
                Assert.IsTrue(root == null, "jeneratör silinince şehir de silinmeli");
            }
            finally
            {
                if (go != null) Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void FlightScenes_UseTheCity_InsteadOfPillars()
        {
            string guid = AssetDatabase.AssetPathToGUID("Assets/_Game/Scripts/World/CityGenerator.cs");
            string water = AssetDatabase.AssetPathToGUID("Assets/_Game/Scripts/World/WaterSurface.cs");
            foreach (var path in CityScenes)
            {
                string text = System.IO.File.ReadAllText(path);
                StringAssert.Contains(guid, text, $"{path}: şehir yok");
                StringAssert.Contains(water, text, $"{path}: deniz yok");
                StringAssert.DoesNotContain("Pillar_", text, $"{path}: eski sütunlar duruyor");
                StringAssert.Contains("CockpitOverlayCamera", text, $"{path}: kokpit kamerası yok");
            }
        }

        [Test]
        public void CityTextures_AreSharpOnIos()
        {
            var paths = new List<string> { "Assets/_Game/Art/City/T_City_Roof.png", "Assets/_Game/Art/City/T_City_Street.png" };
            foreach (var name in CityLayout.FacadeNames) paths.Add($"Assets/_Game/Art/City/T_City_{name}.png");
            foreach (var path in paths)
            {
                var importer = (TextureImporter)AssetImporter.GetAtPath(path);
                Assert.IsNotNull(importer, $"{path} yok");
                Assert.IsTrue(importer.mipmapEnabled, $"{path}: mipmap kapalı");
                Assert.GreaterOrEqual(importer.anisoLevel, 4, $"{path}: eğik açıda bulanık");
                var ios = importer.GetPlatformTextureSettings("iPhone");
                Assert.IsTrue(ios.overridden, $"{path}: iOS ayarı yok");
                Assert.AreEqual(TextureImporterFormat.ASTC_4x4, ios.format, $"{path}: iOS sıkıştırması");
            }
        }
    }
}
