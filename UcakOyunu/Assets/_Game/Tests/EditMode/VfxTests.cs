using System.Linq;
using NUnit.Framework;
using UcakOyunu.Flight;
using UcakOyunu.Meta;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace UcakOyunu.Tests
{
    /// <summary>Motor ve füze efektleri: kurulum, iz bırakma aralığı, malzemeler, sahne bağlantısı.</summary>
    public sealed class VfxTests
    {
        private static GameConfig Config => Resources.Load<GameConfig>(GameConfig.ResourcePath);

        [Test]
        public void EveryAircraft_HasEngineEffects_AtItsEngines()
        {
            foreach (var data in Config.aircraft)
            {
                var prefab = data.modelPrefab;
                var fx = prefab.GetComponentInChildren<EngineEffects>(true);
                Assert.IsNotNull(fx, $"{data.id}: motor efekti yok");
                Assert.IsNotNull(fx.Smoke, $"{data.id}: duman sistemi yok");
                Assert.IsNotNull(fx.Fire, $"{data.id}: ateş sistemi yok");
                Assert.IsNotNull(fx.Glow, $"{data.id}: parlama sistemi yok");
                Assert.IsNotEmpty(fx.Exhausts, $"{data.id}: egzoz noktası yok");
                Assert.IsNotNull(fx.Vapor, $"{data.id}: kanat buharı yok");
                Assert.AreEqual(2, fx.Wingtips.Length, $"{data.id}: iki kanat ucu olmalı");
                Assert.Greater(Vector3.Distance(fx.Wingtips[0].position, fx.Wingtips[1].position), 5f, $"{data.id}: kanat açıklığı");

                var flames = prefab.GetComponentsInChildren<AfterburnerFlame>(true);
                Assert.AreEqual(flames.Length > 0, fx.IsJet, $"{data.id}: jet/pervane türü yanlış");
                if (fx.IsJet)
                {
                    CollectionAssert.AreEquivalent(flames.Select(f => f.transform), fx.Exhausts, $"{data.id}: jette egzoz = lüleler");
                    continue;
                }

                // Pervaneli: egzozlar motorların arkasında, gövdenin içinde değil yanında/altında.
                var hubs = new SerializedObject(prefab.GetComponent<AircraftVisuals>()).FindProperty("propellers");
                float frontHub = float.MinValue;
                for (int i = 0; i < hubs.arraySize; i++)
                    frontHub = Mathf.Max(frontHub, ((Transform)hubs.GetArrayElementAtIndex(i).objectReferenceValue).position.z);
                foreach (var e in fx.Exhausts)
                    Assert.Less(e.position.z, frontHub, $"{data.id}/{e.name}: egzoz pervanenin önünde");
            }
        }

        [Test]
        public void EffectSystems_AreHandDrivenWorldSpace_WithTheParticleShader()
        {
            foreach (var data in Config.aircraft)
            {
                var fx = data.modelPrefab.GetComponentInChildren<EngineEffects>(true);
                foreach (var system in new[] { fx.Smoke, fx.Fire, fx.Glow })
                {
                    Assert.AreEqual(ParticleSystemSimulationSpace.World, system.main.simulationSpace, $"{data.id}/{system.name}: iz dünyada kalmalı");
                    Assert.IsFalse(system.emission.enabled, $"{data.id}/{system.name}: kendiliğinden yaymamalı (VfxEmit bırakır)");
                    var renderer = system.GetComponent<ParticleSystemRenderer>();
                    Assert.AreEqual("UcakOyunu/Particle", renderer.sharedMaterial.shader.name, $"{data.id}/{system.name}");
                }
                if (fx.Smoke.textureSheetAnimation.enabled)
                    Assert.LessOrEqual(fx.Smoke.textureSheetAnimation.frameOverTime.constantMax, 1f, "kare zamanı 0..1 olmalı (fazlası boş kareye düşer)");
            }
        }

        [Test]
        public void Along_LeavesEvenlySpacedParticles_AndCarriesTheRemainder()
        {
            var go = new GameObject("VfxAlongTest");
            try
            {
                var system = go.AddComponent<ParticleSystem>();
                var emission = system.emission;
                emission.enabled = false;
                float carry = 0f;
                Assert.AreEqual(5, VfxEmit.Along(system, Vector3.zero, new Vector3(10f, 0f, 0f), 2f, ref carry, Vector3.zero, 0f, 1f, 1f, Color.white));
                Assert.AreEqual(0f, carry, 1e-4f);
                Assert.AreEqual(0, VfxEmit.Along(system, new Vector3(10f, 0f, 0f), new Vector3(11f, 0f, 0f), 2f, ref carry, Vector3.zero, 0f, 1f, 1f, Color.white));
                Assert.AreEqual(1f, carry, 1e-4f, "kısa adım birikmeli");
                Assert.AreEqual(2, VfxEmit.Along(system, new Vector3(11f, 0f, 0f), new Vector3(14f, 0f, 0f), 2f, ref carry, Vector3.zero, 0f, 1f, 1f, Color.white));
                Assert.AreEqual(0f, carry, 1e-4f);
                Assert.AreEqual(0, VfxEmit.Along(null, Vector3.zero, Vector3.one, 1f, ref carry, Vector3.zero, 0f, 1f, 1f, Color.white));
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void Materials_BlendSmokeOverAndLightAdditively()
        {
            var smoke = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Game/Art/VFX/M_VFX_Smoke.mat");
            var glow = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Game/Art/VFX/M_VFX_Glow.mat");
            var fire = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Game/Art/VFX/M_VFX_Fire.mat");
            Assert.AreEqual(0f, smoke.GetFloat("_Additive"), "duman örtmeli");
            Assert.AreEqual(1f, glow.GetFloat("_Additive"), "parlama yalnız ışık eklemeli");
            Assert.Greater(fire.GetFloat("_Brightness"), 1f, "ateş bloom eşiğini aşmalı");
            foreach (var name in new[] { "T_VFX_Smoke", "T_VFX_Fire", "T_VFX_Glow", "T_VFX_Ring" })
            {
                var importer = (TextureImporter)AssetImporter.GetAtPath($"Assets/_Game/Art/VFX/{name}.png");
                Assert.IsNotNull(importer, $"{name} yok");
                Assert.AreEqual(TextureWrapMode.Clamp, importer.wrapMode, $"{name}: kenar taşması");
                Assert.AreEqual(TextureImporterAlphaSource.FromInput, importer.alphaSource, $"{name}: alfa yoğunluktur");
            }
        }

        [Test]
        public void Missile_HasFinsAndBody_OfMissileSize()
        {
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>("Assets/_Game/Art/VFX/Missile.asset");
            Assert.IsNotNull(mesh, "füze mesh'i yok");
            Assert.AreEqual(2, mesh.subMeshCount, "gövde + koyu parçalar");
            Assert.AreEqual(3.5f, mesh.bounds.size.z, 0.2f, "füze boyu");
            Assert.Greater(mesh.bounds.size.x, 0.6f, "kuyruk kanatları yok");
        }

        [Test]
        public void DogfightScene_HasMissileSmoke_Explosion_AndMotorGlow()
        {
            string text = System.IO.File.ReadAllText("Assets/_Game/Scenes/Dogfight.unity");
            foreach (var name in new[] { "MissileSmoke", "Fireball", "BlastSmoke", "Debris", "Shockwave", "BlastLight", "MissileTemplate", "Motor", "Glow" })
                StringAssert.Contains($"m_Name: {name}", text, $"Dogfight sahnesinde {name} yok");
        }
    }
}
