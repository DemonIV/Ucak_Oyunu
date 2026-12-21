using System.Linq;
using NUnit.Framework;
using UcakOyunu.Core;
using UcakOyunu.Data;
using UcakOyunu.Flight;
using UcakOyunu.Meta;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace UcakOyunu.Tests
{
    /// <summary>Kokpit görünümü: her uçakta doğru tür kokpit, göz kanopide, kamera kurulumu, tutum hesabı.</summary>
    public sealed class CockpitTests
    {
        private static GameConfig Config => Resources.Load<GameConfig>(GameConfig.ResourcePath);

        private static bool HasPropeller(GameObject prefab) => new SerializedObject(prefab.GetComponent<AircraftVisuals>())
            .FindProperty("propellers").arraySize > 0;

        [Test]
        public void EveryAircraft_HasAHiddenCockpit_OfTheRightKind_OnTheCockpitLayer()
        {
            int layer = LayerMask.NameToLayer("Cockpit");
            Assert.GreaterOrEqual(layer, 8, "Cockpit katmanı yok");
            foreach (var data in Config.aircraft)
            {
                var prefab = data.modelPrefab;
                var visuals = prefab.GetComponent<AircraftVisuals>();
                Assert.IsTrue(visuals.HasCockpit, $"{data.id}: kokpit yok");
                Assert.IsFalse(visuals.Cockpit.activeSelf, $"{data.id}: kokpit dışarıdan görünmemeli");
                Assert.IsTrue(visuals.CockpitEye.IsChildOf(visuals.Cockpit.transform), $"{data.id}: göz kokpitin içinde olmalı");

                bool jetHud = visuals.Cockpit.GetComponentInChildren<CockpitHud>(true) != null;
                Assert.AreEqual(!HasPropeller(prefab), jetHud, $"{data.id}: jette HUD, pervanelide analog panel olmalı");
                Assert.IsNotNull(visuals.Cockpit.GetComponentInChildren<CockpitInstruments>(true), $"{data.id}: gösterge yok");
                foreach (var t in visuals.Cockpit.GetComponentsInChildren<Transform>(true))
                    Assert.AreEqual(layer, t.gameObject.layer, $"{data.id}/{t.name}: kokpit katmanında değil (dış model önüne geçer)");
            }
        }

        [Test]
        public void Eye_SitsInsideTheAircraft_NearTheNose()
        {
            foreach (var data in Config.aircraft)
            {
                var go = (GameObject)PrefabUtility.InstantiatePrefab(data.modelPrefab);
                try
                {
                    var eye = go.GetComponent<AircraftVisuals>().CockpitEye.position;
                    var bounds = new Bounds();
                    bool first = true;
                    foreach (var r in go.GetComponentsInChildren<MeshRenderer>())
                    {
                        if (first) { bounds = r.bounds; first = false; }
                        else bounds.Encapsulate(r.bounds);
                    }
                    Assert.IsTrue(bounds.Contains(eye), $"{data.id}: göz {eye} uçağın dışında {bounds}");
                    Assert.Less(Mathf.Abs(eye.x), 0.01f, $"{data.id}: göz ortada değil");
                    Assert.Greater(eye.z, bounds.center.z - bounds.extents.z * 0.2f, $"{data.id}: göz kuyruğa yakın");
                }
                finally
                {
                    Object.DestroyImmediate(go);
                }
            }
        }

        [Test]
        public void CockpitView_ShowsInterior_HidesCanopy_AndBack()
        {
            var data = Config.aircraft.First(a => a.id == "yildirim");
            var go = (GameObject)PrefabUtility.InstantiatePrefab(data.modelPrefab);
            try
            {
                var visuals = go.GetComponent<AircraftVisuals>();
                var canopy = new SerializedObject(visuals).FindProperty("hideInCockpit");
                Assert.Greater(canopy.arraySize, 0, "kanopi camı listede yok");
                var glass = (Renderer)canopy.GetArrayElementAtIndex(0).objectReferenceValue;

                visuals.SetCockpitView(true);
                Assert.IsTrue(visuals.CockpitVisible);
                Assert.IsFalse(glass.enabled, "kokpitten bakarken cam gizlenmeli (gölgesi paneli karartmasın)");
                visuals.SetCockpitView(false);
                Assert.IsFalse(visuals.CockpitVisible);
                Assert.IsTrue(glass.enabled);
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void Attitude_ReadsPitchBankAndHeading()
        {
            var t = new GameObject("Attitude").transform;
            try
            {
                t.rotation = Quaternion.Euler(-10f, 90f, 0f); // burun 10° yukarı, doğuya
                CockpitHud.Attitude(t, out float pitch, out float bank, out float heading);
                Assert.AreEqual(10f, pitch, 0.1f);
                Assert.AreEqual(0f, bank, 0.1f);
                Assert.AreEqual(90f, heading, 0.1f);

                t.rotation = Quaternion.Euler(0f, 0f, -30f); // sağ kanat aşağı
                CockpitHud.Attitude(t, out pitch, out bank, out heading);
                Assert.AreEqual(30f, bank, 0.1f, "sağa yatış pozitif olmalı");
                Assert.AreEqual(0f, heading, 0.1f);
            }
            finally
            {
                Object.DestroyImmediate(t.gameObject);
            }
        }

        [Test]
        public void CockpitPreference_IsRemembered()
        {
            bool original = GameSettings.CockpitView;
            try
            {
                GameSettings.CockpitView = true;
                Assert.IsTrue(GameSettings.CockpitView);
                GameSettings.CockpitView = false;
                Assert.IsFalse(GameSettings.CockpitView);
            }
            finally
            {
                GameSettings.CockpitView = original;
            }
        }

        [Test]
        public void CockpitTextures_AreSharpOnIos()
        {
            foreach (var name in new[] { "T_Cockpit_JetPanel", "T_Cockpit_PropPanel", "T_Cockpit_Attitude", "T_Cockpit_Compass" })
            {
                var importer = (TextureImporter)AssetImporter.GetAtPath($"Assets/_Game/Art/Cockpit/{name}.png");
                Assert.IsNotNull(importer, $"{name} yok");
                Assert.AreEqual(TextureWrapMode.Clamp, importer.wrapMode, $"{name}: kenar taşması");
                Assert.AreEqual(TextureImporterFormat.ASTC_4x4, importer.GetPlatformTextureSettings("iPhone").format, $"{name}: iOS sıkıştırması");
            }
        }
    }
}
