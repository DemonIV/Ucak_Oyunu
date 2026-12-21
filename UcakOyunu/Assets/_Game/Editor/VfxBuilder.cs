using System;
using System.Collections.Generic;
using UcakOyunu.Combat;
using UcakOyunu.Flight;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace UcakOyunu.EditorTools
{
    /// <summary>
    /// Efektler: kodla üretilen duman/ateş/parlama/halka dokuları (UcakOyunu/Particle shader'ı), savaş efektleri
    /// (patlama, füze dumanı), füze gövdesi ve uçak motor efektleri. Telefonda ucuz: her efekt türü tek parçacık
    /// sistemidir, parçacıklar elle bırakılır.
    /// </summary>
    public static class VfxBuilder
    {
        public const string Folder = "Assets/_Game/Art/VFX";
        public const string ShaderName = "UcakOyunu/Particle";

        // ---------------- Malzemeler ----------------

        public static Material Smoke => GetMaterial("M_VFX_Smoke", SmokeTexture(), 0f, 1f);
        public static Material Fire => GetMaterial("M_VFX_Fire", FireTexture(), 0.55f, 2.4f);
        public static Material Glow => GetMaterial("M_VFX_Glow", GlowTexture(), 1f, 3f);
        public static Material Spark => GetMaterial("M_VFX_Spark", GlowTexture(), 1f, 4f);
        public static Material Ring => GetMaterial("M_VFX_Ring", RingTexture(), 1f, 1.6f);
        public static Material Trail => GetMaterial("M_VFX_Trail", GlowTexture(), 0f, 1f);

        private static Material GetMaterial(string name, Texture2D texture, float additive, float brightness)
        {
            AircraftDataSetup.EnsureFolder(Folder);
            string path = $"{Folder}/{name}.mat";
            var shader = Shader.Find(ShaderName);
            if (shader == null) throw new InvalidOperationException($"{ShaderName} shader'ı bulunamadı.");
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, path);
            }
            mat.shader = shader;
            mat.SetTexture("_MainTex", texture);
            mat.SetFloat("_Additive", additive);
            mat.SetFloat("_Brightness", brightness);
            mat.enableInstancing = false;
            EditorUtility.SetDirty(mat);
            return mat;
        }

        // ---------------- Savaş efektleri ----------------

        public static CombatEffects CreateCombatEffects(Transform parent)
        {
            var root = new GameObject("Effects").transform;
            root.SetParent(parent, false);

            var flash = Emitter(root, "Flash", 32, Glow, false);
            Fade(flash, (Color.white, 0f, 1f), (Color.white, 1f, 0f));
            Size(flash, 1f, Curve((0f, 0.6f), (0.2f, 1f), (1f, 0.4f)));

            var fireball = Emitter(root, "Fireball", 400, Fire, true);
            Fade(fireball, (Color.white, 0f, 1f), (new Color(1f, 0.85f, 0.7f), 0.35f, 1f), (new Color(0.5f, 0.38f, 0.33f), 0.75f, 0.6f), (new Color(0.25f, 0.23f, 0.22f), 1f, 0f));
            Size(fireball, 2.8f, Curve((0f, 0.3f), (0.15f, 0.65f), (1f, 1f)));
            Spin(fireball, 0.8f);
            Drag(fireball, 3f);

            var blastSmoke = Emitter(root, "BlastSmoke", 500, Smoke, true);
            // Önce ateş topu görünsün; duman, ateş sönerken koyulaşır.
            Fade(blastSmoke, (Color.white, 0f, 0f), (Color.white, 0.18f, 0.15f), (Color.white, 0.32f, 1f), (Color.white, 0.65f, 0.6f), (Color.white, 1f, 0f));
            Size(blastSmoke, 2.6f, Curve((0f, 0.3f), (0.25f, 0.6f), (1f, 1f)));
            Spin(blastSmoke, 0.3f);
            Drag(blastSmoke, 1.6f);
            Rise(blastSmoke, 1.2f);

            var debris = Emitter(root, "Debris", 200, Spark, false);
            Stretch(debris, 0.03f, 2f);
            Fade(debris, (new Color(1f, 0.9f, 0.6f), 0f, 1f), (new Color(1f, 0.45f, 0.15f), 0.5f, 1f), (new Color(0.4f, 0.1f, 0.05f), 1f, 0f));
            var debrisMain = debris.main;
            debrisMain.gravityModifier = 1f;
            Drag(debris, 0.6f);
            SmokeTrails(debris);

            var shockwave = Emitter(root, "Shockwave", 8, Ring, false);
            Fade(shockwave, (Color.white, 0f, 1f), (Color.white, 1f, 0f));
            Size(shockwave, 48f, Curve((0f, 0.06f), (0.3f, 0.6f), (1f, 1f)));

            var sparks = Emitter(root, "Sparks", 400, Spark, false);
            Stretch(sparks, 0.05f, 1.5f);
            Fade(sparks, (new Color(1f, 1f, 0.85f), 0f, 1f), (new Color(1f, 0.55f, 0.15f), 1f, 0f));
            var sparksMain = sparks.main;
            sparksMain.gravityModifier = 0.5f;

            var missileSmoke = Emitter(root, "MissileSmoke", 3000, Smoke, true);
            // İlk anda motorun ışığıyla sıcak renkli, hemen beyaza döner; genişleyip dağılır.
            Fade(missileSmoke, (new Color(1f, 0.82f, 0.58f), 0f, 0.3f), (new Color(1f, 0.93f, 0.82f), 0.012f, 1f), (Color.white, 0.035f, 0.92f),
                (new Color(0.92f, 0.92f, 0.92f), 0.5f, 0.55f), (new Color(0.88f, 0.88f, 0.88f), 1f, 0f));
            Size(missileSmoke, 7.5f, Curve((0f, 0.2f), (0.1f, 0.34f), (1f, 1f)));
            Spin(missileSmoke, 0.25f);
            Rise(missileSmoke, 0.25f);

            var lightGo = new GameObject("BlastLight");
            lightGo.transform.SetParent(root, false);
            var light = lightGo.AddComponent<Light>();
            light.type = LightType.Point;
            light.range = 90f;
            light.color = new Color(1f, 0.72f, 0.42f);
            light.intensity = 0f;
            light.shadows = LightShadows.None;
            light.enabled = false;

            var effects = root.gameObject.AddComponent<CombatEffects>();
            UiKit.Set(effects, ("flash", flash), ("fireball", fireball), ("blastSmoke", blastSmoke), ("debris", debris),
                ("shockwave", shockwave), ("sparks", sparks), ("missileSmoke", missileSmoke), ("blastLight", light));
            return effects;
        }

        // ---------------- Füze ----------------

        /// <summary>Sahnedeki kapalı füze kalıbı: kanatçıklı gövde, roket alevi, motor parlaması.</summary>
        public static Missile CreateMissile(Transform parent)
        {
            var go = new GameObject("MissileTemplate");
            go.transform.SetParent(parent, false);

            var body = new GameObject("Body");
            body.transform.SetParent(go.transform, false);
            body.AddComponent<MeshFilter>().sharedMesh = MissileMesh();
            var renderer = body.AddComponent<MeshRenderer>();
            renderer.sharedMaterials = new[]
            {
                EditorAssetUtil.LitMaterial("M_MissileBody", new Color(0.9f, 0.9f, 0.88f), 0.55f, 0.15f),
                EditorAssetUtil.LitMaterial("M_MissileDark", new Color(0.16f, 0.17f, 0.18f), 0.45f, 0.3f),
            };
            renderer.shadowCastingMode = ShadowCastingMode.Off;

            // Roket alevi: afterburner alevinin ince, uzun ve sürekli tutuşmuş hali.
            var motor = AfterburnerFlameBuilder.Add(go.transform, "Motor", new Vector3(0f, 0f, -1.62f), 0.085f);
            var so = new SerializedObject(motor);
            so.FindProperty("boostLength").floatValue = 22f;
            so.FindProperty("boostIntensity").floatValue = 2.4f;
            so.FindProperty("flicker").floatValue = 0.22f;
            so.FindProperty("response").floatValue = 30f;
            so.ApplyModifiedPropertiesWithoutUndo();

            var glow = new GameObject("Glow");
            glow.transform.SetParent(go.transform, false);
            glow.transform.localPosition = new Vector3(0f, 0f, -1.75f);
            glow.transform.localScale = Vector3.one * 2.4f;
            glow.AddComponent<MeshFilter>().sharedMesh = GlowQuad();
            var glowRenderer = glow.AddComponent<MeshRenderer>();
            glowRenderer.sharedMaterial = Glow;
            glowRenderer.shadowCastingMode = ShadowCastingMode.Off;
            glowRenderer.receiveShadows = false;
            glow.AddComponent<Billboard>();

            var missile = go.AddComponent<Missile>();
            UiKit.Set(missile, ("motor", motor), ("glow", glow.transform));
            go.SetActive(false);
            return missile;
        }

        /// <summary>
        /// 3,5 m füze: silindir gövde, sivri burun (koyu radom), dört kuyruk kanadı, dört ön kanatçık, koyu bant ve lüle.
        /// +Z burun. Alt mesh 0 beyaz gövde, 1 koyu parçalar.
        /// </summary>
        public static Mesh MissileMesh()
        {
            const int sides = 14;
            const float r = 0.1f;
            var kit = new MeshKit();
            kit.Reserve(2);

            void Ring(int sub, float z0, float r0, float z1, float r1)
            {
                for (int i = 0; i < sides; i++)
                {
                    float a0 = Mathf.PI * 2f * i / sides, a1 = Mathf.PI * 2f * (i + 1) / sides;
                    var d0 = new Vector3(Mathf.Cos(a0), Mathf.Sin(a0), 0f);
                    var d1 = new Vector3(Mathf.Cos(a1), Mathf.Sin(a1), 0f);
                    Vector3 outward = (d0 + d1).normalized + Vector3.forward * ((r0 - r1) / Mathf.Max(0.01f, z1 - z0));
                    kit.Quad(sub, d0 * r0 + Vector3.forward * z0, d1 * r0 + Vector3.forward * z0,
                        d1 * r1 + Vector3.forward * z1, d0 * r1 + Vector3.forward * z1, outward);
                }
            }

            Ring(1, -1.62f, 0.082f, -1.55f, 0.092f); // lüle
            Ring(0, -1.55f, r, 0.38f, r);
            Ring(1, 0.38f, r, 0.5f, r);               // harp başlığı bandı
            Ring(0, 0.5f, r, 1.15f, r);
            // Burun: yuvarlatılmış ogiv, ucu koyu radom.
            const int noseSteps = 6;
            for (int s = 0; s < noseSteps; s++)
            {
                float t0 = s / (float)noseSteps, t1 = (s + 1) / (float)noseSteps;
                float z0 = 1.15f + 0.7f * t0, z1 = 1.15f + 0.7f * t1;
                float r0 = r * Mathf.Sqrt(1f - t0 * t0), r1 = r * Mathf.Sqrt(Mathf.Max(0f, 1f - t1 * t1));
                Ring(s >= noseSteps - 3 ? 1 : 0, z0, r0, z1, Mathf.Max(0.004f, r1));
            }

            // Kanatlar (artı düzeninde, ince yamuk levhalar).
            void Fin(int sub, float angle, float zRoot0, float zRoot1, float zTip0, float zTip1, float span, float thickness)
            {
                var rot = Quaternion.AngleAxis(angle, Vector3.forward);
                Vector3 outDir = rot * Vector3.up, side = rot * Vector3.right * (thickness * 0.5f);
                Vector3 rootFront = outDir * r * 0.9f + Vector3.forward * zRoot1, rootBack = outDir * r * 0.9f + Vector3.forward * zRoot0;
                Vector3 tipFront = outDir * (r + span) + Vector3.forward * zTip1, tipBack = outDir * (r + span) + Vector3.forward * zTip0;
                kit.Quad(sub, rootBack + side, rootFront + side, tipFront + side, tipBack + side, side);
                kit.Quad(sub, rootBack - side, rootFront - side, tipFront - side, tipBack - side, -side);
                kit.Quad(sub, tipBack - side, tipFront - side, tipFront + side, tipBack + side, outDir);
                kit.Quad(sub, rootFront - side, tipFront - side, tipFront + side, rootFront + side, Vector3.forward + outDir * 0.3f);
            }
            for (int i = 0; i < 4; i++)
            {
                float a = i * 90f;
                Fin(0, a, -1.52f, -1.1f, -1.52f, -1.36f, 0.24f, 0.014f);
                Fin(1, a, 0.78f, 0.98f, 0.8f, 0.9f, 0.12f, 0.01f);
            }
            var mesh = kit.ToMesh("Missile");
            return SaveMesh(mesh);
        }

        /// <summary>Kameraya çevrilen 1x1 parlama dörtgeni (köşe renkleri beyaz: shader parçacık rengiyle çarpar).</summary>
        private static Mesh GlowQuad()
        {
            var mesh = new Mesh { name = "GlowQuad" };
            mesh.SetVertices(new[] { new Vector3(-0.5f, -0.5f, 0f), new Vector3(0.5f, -0.5f, 0f), new Vector3(0.5f, 0.5f, 0f), new Vector3(-0.5f, 0.5f, 0f) });
            mesh.SetUVs(0, new[] { new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(0f, 1f) });
            mesh.SetColors(new[] { Color.white, Color.white, Color.white, Color.white });
            mesh.SetNormals(new[] { Vector3.back, Vector3.back, Vector3.back, Vector3.back });
            mesh.SetTriangles(new[] { 0, 2, 1, 0, 3, 2 }, 0);
            mesh.RecalculateBounds();
            return SaveMesh(mesh);
        }

        private static Mesh SaveMesh(Mesh mesh)
        {
            AircraftDataSetup.EnsureFolder(Folder);
            string path = $"{Folder}/{mesh.name}.asset";
            var existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (existing == null)
            {
                AssetDatabase.CreateAsset(mesh, path);
                return mesh;
            }
            EditorUtility.CopySerialized(mesh, existing);
            Object.DestroyImmediate(mesh);
            EditorUtility.SetDirty(existing);
            return existing;
        }

        // ---------------- Uçak motoru ----------------

        /// <summary>
        /// Uçak prefabına motor efektlerini ekler. Jette egzoz = alev nesneleri (lüle ağzı); pervanelide her motorun
        /// arkasında egzoz boruları (burun motorunda iki yanda, kanat motorunda motor yuvasının altında).
        /// </summary>
        public static EngineEffects AddEngineEffects(Transform root, IReadOnlyList<Transform> nozzles, IReadOnlyList<Transform> propellers,
            IReadOnlyList<Transform> wingtips)
        {
            var fx = new GameObject("EngineFX").transform;
            fx.SetParent(root, false);
            bool jet = nozzles.Count > 0;
            var exhausts = new List<Transform>();
            if (jet)
            {
                exhausts.AddRange(nozzles);
            }
            else
            {
                foreach (var prop in propellers)
                {
                    Vector3 hub = root.InverseTransformPoint(prop.position);
                    bool nose = Mathf.Abs(hub.x) < 0.5f;
                    if (nose)
                    {
                        exhausts.Add(Point(fx, $"Exhaust_{exhausts.Count}", hub + new Vector3(-0.42f, -0.12f, -1.15f)));
                        exhausts.Add(Point(fx, $"Exhaust_{exhausts.Count}", hub + new Vector3(0.42f, -0.12f, -1.15f)));
                    }
                    else
                    {
                        exhausts.Add(Point(fx, $"Exhaust_{exhausts.Count}", hub + new Vector3(0f, -0.25f, -1.7f)));
                    }
                }
            }

            var smoke = Emitter(fx, "FX_Smoke", 700, Smoke, true);
            // Lüleden çıktığı an görünür: kovalama kamerası izin yalnız ilk metrelerini görür.
            Fade(smoke, (Color.white, 0f, 0.85f), (Color.white, 0.08f, 1f), (Color.white, 0.45f, 0.7f), (Color.white, 1f, 0f));
            Size(smoke, 3f, Curve((0f, 0.3f), (0.2f, 0.55f), (1f, 1f)));
            Spin(smoke, 0.35f);
            Drag(smoke, 0.8f);
            Rise(smoke, 0.6f);

            var fire = Emitter(fx, "FX_Fire", 250, Fire, true);
            Fade(fire, (Color.white, 0f, 1f), (new Color(1f, 0.8f, 0.6f), 0.5f, 0.85f), (new Color(0.5f, 0.35f, 0.3f), 1f, 0f));
            Size(fire, 1.6f, Curve((0f, 0.6f), (0.3f, 1f), (1f, 0.7f)));
            Spin(fire, 1.2f);
            Drag(fire, 2f);

            var glow = Emitter(fx, "FX_Glow", 24, Glow, false);
            Fade(glow, (Color.white, 0f, 1f), (Color.white, 1f, 0f));
            Size(glow, 1f, Curve((0f, 0.7f), (0.25f, 1f), (1f, 0.3f)));

            var vapor = Emitter(fx, "FX_Vapor", 400, Smoke, true);
            Fade(vapor, (Color.white, 0f, 0.5f), (Color.white, 0.2f, 1f), (Color.white, 0.6f, 0.7f), (Color.white, 1f, 0f));
            Size(vapor, 1.4f, Curve((0f, 0.6f), (1f, 1f)));

            var effects = fx.gameObject.AddComponent<EngineEffects>();
            var so = new SerializedObject(effects);
            var list = so.FindProperty("exhausts");
            list.arraySize = exhausts.Count;
            for (int i = 0; i < exhausts.Count; i++) list.GetArrayElementAtIndex(i).objectReferenceValue = exhausts[i];
            so.FindProperty("jet").boolValue = jet;
            so.FindProperty("smoke").objectReferenceValue = smoke;
            so.FindProperty("fire").objectReferenceValue = fire;
            so.FindProperty("glow").objectReferenceValue = glow;
            so.FindProperty("vapor").objectReferenceValue = vapor;
            var tips = so.FindProperty("wingtips");
            tips.arraySize = wingtips.Count;
            for (int i = 0; i < wingtips.Count; i++) tips.GetArrayElementAtIndex(i).objectReferenceValue = wingtips[i];
            so.ApplyModifiedPropertiesWithoutUndo();
            return effects;
        }

        private static Transform Point(Transform parent, string name, Vector3 localInRoot)
        {
            var t = new GameObject(name).transform;
            t.SetParent(parent, false);
            t.localPosition = localInRoot; // EngineFX kökün başında, döndürülmemiş
            return t;
        }

        // ---------------- Parçacık sistemi kurucuları ----------------

        /// <summary>Kendiliğinden yaymayan, dünya uzayında çalışan sistem (parçacıklar VfxEmit ile bırakılır).</summary>
        private static ParticleSystem Emitter(Transform parent, string name, int max, Material material, bool flipbook)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var system = go.AddComponent<ParticleSystem>();
            var main = system.main;
            main.loop = true;
            main.playOnAwake = true;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = max;
            main.startLifetime = 1f;
            main.startSpeed = 0f;
            main.startSize = 1f;
            main.cullingMode = ParticleSystemCullingMode.AlwaysSimulate;

            var emission = system.emission;
            emission.enabled = false;
            var shape = system.shape;
            shape.enabled = false;

            if (flipbook)
            {
                var sheet = system.textureSheetAnimation;
                sheet.enabled = true;
                sheet.mode = ParticleSystemAnimationMode.Grid;
                sheet.numTilesX = 2;
                sheet.numTilesY = 2;
                sheet.animation = ParticleSystemAnimationType.WholeSheet;
                // Her parçacık ömrü boyunca rastgele bir karede kalır (kare zamanı 0..1 tüm sayfa).
                sheet.frameOverTime = new ParticleSystem.MinMaxCurve(0f, 0.999f);
                sheet.startFrame = new ParticleSystem.MinMaxCurve(0f);
            }

            var renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = material;
            renderer.renderMode = ParticleSystemRenderMode.Billboard;
            renderer.sortMode = ParticleSystemSortMode.Distance;
            renderer.maxParticleSize = 3f;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.lightProbeUsage = LightProbeUsage.Off;
            renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
            return system;
        }

        private static void Fade(ParticleSystem system, params (Color color, float time, float alpha)[] keys)
        {
            var module = system.colorOverLifetime;
            module.enabled = true;
            var colors = new GradientColorKey[keys.Length];
            var alphas = new GradientAlphaKey[keys.Length];
            for (int i = 0; i < keys.Length; i++)
            {
                colors[i] = new GradientColorKey(keys[i].color, keys[i].time);
                alphas[i] = new GradientAlphaKey(keys[i].alpha, keys[i].time);
            }
            var gradient = new Gradient();
            gradient.SetKeys(colors, alphas);
            module.color = new ParticleSystem.MinMaxGradient(gradient);
        }

        private static void Size(ParticleSystem system, float multiplier, AnimationCurve curve)
        {
            var module = system.sizeOverLifetime;
            module.enabled = true;
            module.size = new ParticleSystem.MinMaxCurve(multiplier, curve);
        }

        private static AnimationCurve Curve(params (float time, float value)[] keys)
        {
            var curve = new AnimationCurve();
            foreach (var (time, value) in keys) curve.AddKey(new Keyframe(time, value));
            for (int i = 0; i < curve.length; i++) curve.SmoothTangents(i, 0f);
            return curve;
        }

        private static void Spin(ParticleSystem system, float radiansPerSecond)
        {
            var module = system.rotationOverLifetime;
            module.enabled = true;
            module.z = new ParticleSystem.MinMaxCurve(-radiansPerSecond, radiansPerSecond);
        }

        private static void Drag(ParticleSystem system, float drag)
        {
            var module = system.limitVelocityOverLifetime;
            module.enabled = true;
            module.limit = new ParticleSystem.MinMaxCurve(1000f);
            module.drag = new ParticleSystem.MinMaxCurve(drag);
            module.multiplyDragByParticleSize = false;
            module.multiplyDragByParticleVelocity = false;
        }

        /// <summary>Sıcak duman yükselir.</summary>
        private static void Rise(ParticleSystem system, float acceleration)
        {
            var module = system.forceOverLifetime;
            module.enabled = true;
            module.space = ParticleSystemSimulationSpace.World;
            module.x = new ParticleSystem.MinMaxCurve(0f);
            module.y = new ParticleSystem.MinMaxCurve(acceleration);
            module.z = new ParticleSystem.MinMaxCurve(0f);
        }

        private static void Stretch(ParticleSystem system, float velocityScale, float lengthScale)
        {
            var renderer = system.GetComponent<ParticleSystemRenderer>();
            renderer.renderMode = ParticleSystemRenderMode.Stretch;
            renderer.velocityScale = velocityScale;
            renderer.lengthScale = lengthScale;
            renderer.sortMode = ParticleSystemSortMode.None;
        }

        /// <summary>Savrulan enkaz parçalarının arkasında incelen koyu duman şeridi.</summary>
        private static void SmokeTrails(ParticleSystem system)
        {
            var trails = system.trails;
            trails.enabled = true;
            trails.mode = ParticleSystemTrailMode.PerParticle;
            trails.ratio = 1f;
            trails.lifetime = new ParticleSystem.MinMaxCurve(0.55f);
            trails.minVertexDistance = 0.8f;
            trails.worldSpace = true;
            trails.dieWithParticles = false;
            trails.sizeAffectsWidth = true;
            trails.inheritParticleColor = false;
            trails.widthOverTrail = new ParticleSystem.MinMaxCurve(2.2f, AnimationCurve.Linear(0f, 1f, 1f, 0.2f));
            var gradient = new Gradient();
            gradient.SetKeys(new[] { new GradientColorKey(new Color(0.25f, 0.24f, 0.23f), 0f), new GradientColorKey(new Color(0.35f, 0.34f, 0.33f), 1f) },
                new[] { new GradientAlphaKey(0.75f, 0f), new GradientAlphaKey(0f, 1f) });
            trails.colorOverTrail = new ParticleSystem.MinMaxGradient(gradient);
            system.GetComponent<ParticleSystemRenderer>().trailMaterial = Trail;
        }

        // ---------------- Dokular ----------------

        public static Texture2D SmokeTexture() => Texture("T_VFX_Smoke", 512, (x, y) => PuffTile(x, y, 512, false));
        public static Texture2D FireTexture() => Texture("T_VFX_Fire", 512, (x, y) => PuffTile(x, y, 512, true));

        public static Texture2D GlowTexture() => Texture("T_VFX_Glow", 128, (x, y) =>
        {
            float u = (x + 0.5f) / 64f - 1f, v = (y + 0.5f) / 64f - 1f;
            float r = Mathf.Sqrt(u * u + v * v);
            float a = Mathf.Pow(Mathf.Clamp01(1f - r), 2.4f) + 0.35f * Mathf.Exp(-r * r * 40f);
            return new Color(1f, 1f, 1f, Mathf.Clamp01(a));
        });

        public static Texture2D RingTexture() => Texture("T_VFX_Ring", 256, (x, y) =>
        {
            float u = (x + 0.5f) / 128f - 1f, v = (y + 0.5f) / 128f - 1f;
            float r = Mathf.Sqrt(u * u + v * v);
            float ring = Mathf.Exp(-Mathf.Pow((r - 0.86f) / 0.06f, 2f));
            float fill = 0.12f * Mathf.Pow(Mathf.Clamp01(r / 0.86f), 3f) * (r < 0.86f ? 1f : 0f);
            return new Color(1f, 1f, 1f, Mathf.Clamp01(ring + fill));
        });

        /// <summary>
        /// 2x2 karelik duman / ateş topu: her karede birkaç yumuşak küre + değer gürültüsü → kabarık bulut.
        /// Duman: açık gri, alfa = yoğunluk. Ateş: yoğun yerde beyaz-sarı, sonra turuncu, kenarda koyu kırmızı.
        /// </summary>
        private static Color PuffTile(int x, int y, int size, bool fire)
        {
            int half = size / 2;
            int tile = (y / half) * 2 + x / half;
            float u = ((x % half) + 0.5f) / half * 2f - 1f;
            float v = ((y % half) + 0.5f) / half * 2f - 1f;
            int seed = tile * 7919 + (fire ? 104729 : 0);

            float density = 0f;
            var random = new System.Random(seed);
            for (int i = 0; i < 7; i++)
            {
                float angle = (float)random.NextDouble() * Mathf.PI * 2f;
                float dist = (float)random.NextDouble() * 0.3f;
                float radius = 0.42f + (float)random.NextDouble() * 0.3f; // bulut karenin çoğunu doldursun
                float dx = u - Mathf.Cos(angle) * dist, dy = v - Mathf.Sin(angle) * dist;
                float k = Mathf.Clamp01(1f - Mathf.Sqrt(dx * dx + dy * dy) / radius);
                density += k * k * (3f - 2f * k);
            }
            float detail = Fbm(u * (fire ? 4.5f : 3f) + seed * 0.013f, v * (fire ? 4.5f : 3f) - seed * 0.007f);
            density = Mathf.Clamp01(density * 0.9f) * Mathf.Lerp(0.5f, 1.2f, detail);
            float edge = Mathf.Clamp01((1f - Mathf.Sqrt(u * u + v * v)) / 0.2f);
            density = Mathf.Clamp01(density * edge);

            if (!fire)
            {
                float shade = Mathf.Lerp(0.78f, 1f, Fbm(u * 6f + 3.1f, v * 6f + seed * 0.01f));
                return new Color(shade, shade, shade, Mathf.SmoothStep(0f, 1f, density));
            }
            Color col = density > 0.7f ? Color.Lerp(new Color(1f, 0.62f, 0.2f), new Color(1f, 0.95f, 0.78f), (density - 0.7f) / 0.3f)
                : density > 0.35f ? Color.Lerp(new Color(0.75f, 0.2f, 0.05f), new Color(1f, 0.62f, 0.2f), (density - 0.35f) / 0.35f)
                : Color.Lerp(new Color(0.2f, 0.12f, 0.08f), new Color(0.75f, 0.2f, 0.05f), density / 0.35f);
            return new Color(col.r, col.g, col.b, Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(density * 1.4f)));
        }

        private static float Fbm(float x, float y)
        {
            float sum = 0f, amp = 0.5f, norm = 0f;
            for (int o = 0; o < 4; o++)
            {
                sum += amp * Mathf.PerlinNoise(x + 37.1f * o, y + 11.7f * o);
                norm += amp;
                x *= 2.03f;
                y *= 2.03f;
                amp *= 0.5f;
            }
            return sum / norm;
        }

        private static Texture2D Texture(string name, int size, Func<int, int, Color> pixel)
        {
            AircraftDataSetup.EnsureFolder(Folder);
            string path = $"{Folder}/{name}.png";
            var existing = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            if (existing != null) return existing;

            var pixels = new Color[size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
                pixels[y * size + x] = pixel(x, y);
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            tex.SetPixels(pixels);
            tex.Apply();
            System.IO.File.WriteAllBytes(path, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(path);

            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.textureType = TextureImporterType.Default;
            importer.alphaSource = TextureImporterAlphaSource.FromInput;
            importer.alphaIsTransparency = true;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.mipmapEnabled = true;
            importer.filterMode = FilterMode.Bilinear;
            importer.SetPlatformTextureSettings(new TextureImporterPlatformSettings
            {
                name = "iPhone", overridden = true, maxTextureSize = size, format = TextureImporterFormat.ASTC_5x5,
            });
            importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        [MenuItem("Tools/UcakOyunu/Efektler/Efekt Dokularını Yeniden Üret")]
        public static void RegenerateTextures()
        {
            foreach (var name in new[] { "T_VFX_Smoke", "T_VFX_Fire", "T_VFX_Glow", "T_VFX_Ring" })
                AssetDatabase.DeleteAsset($"{Folder}/{name}.png");
            _ = Smoke; _ = Fire; _ = Glow; _ = Ring;
            AssetDatabase.SaveAssets();
        }
    }
}
