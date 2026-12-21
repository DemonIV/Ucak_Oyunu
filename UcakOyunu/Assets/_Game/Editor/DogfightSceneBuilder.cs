using System.Collections.Generic;
using TMPro;
using UcakOyunu.Combat;
using UcakOyunu.Flight;
using UcakOyunu.Meta;
using UcakOyunu.Modes;
using UcakOyunu.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem.OnScreen;
using UnityEngine.Rendering;
using UnityEngine.UI;

namespace UcakOyunu.EditorTools
{
    /// <summary>Dogfight sahnesi: tüm hava savaşı görevlerinin oynandığı tek sahne (görev GameConfig'ten gelir).</summary>
    public static class DogfightSceneBuilder
    {
        public const string ScenePath = "Assets/_Game/Scenes/Dogfight.unity";
        private const int MaxMarkers = 6;

        [MenuItem("Tools/UcakOyunu/Sahneler/Dogfight Sahnesini Kur")]
        public static void Build()
        {
            if (!FlightTestSceneBuilder.RequireTmp()) return;
            AircraftDataSetup.EnsureFolder("Assets/_Game/Scenes");

            var scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
            var config = AssetDatabase.LoadAssetAtPath<GameConfig>(MetaSetup.GameConfigPath);
            if (config == null || config.dogfightMissions.Count == 0)
            {
                Debug.LogError("[UcakOyunu] Önce '5. Ekonomi, Parkurlar ve GameConfig' çalıştırılmalı.");
                return;
            }

            SceneKit.SetupDaylight(Object.FindFirstObjectByType<Light>());
            SceneKit.SetupFlightCamera(Camera.main);
            SceneKit.CreateVolume();
            // Başlangıç koridoru alçak kalsın: oyuncu ilk saniyelerde engelle uğraşmasın.
            CityBuilder.Create(new[] { new World.CityHeightCap(new Vector3(0f, 280f, -1300f), new Vector3(0f, 280f, 300f), 130f, 120f) }, 9119);

            var cameraEffects = SceneKit.CreateFlightCameraRig();
            var player = new GameObject("PlayerInput").AddComponent<PlayerFlightInput>();
            var field = CreateCombatField();

            var modeGo = new GameObject("DogfightMode");
            var mode = modeGo.AddComponent<DogfightMode>();
            var courseRoot = new GameObject("Course").transform;
            courseRoot.SetParent(modeGo.transform, false);

            var canvas = UiKit.CreateScreen("HUD");
            var flightHud = SceneKit.CreateFlightHud(canvas, false);
            var controls = new List<GameObject>(SceneKit.CreateFlightControls(canvas));
            var dogfightHud = CreateDogfightHud(canvas, controls);
            var hud = ArcadeSceneBuilder.CreateArcadeHud(canvas, controls);

            var settings = MenuPanels.CreateSettings(canvas, false);
            var pause = ArcadeSceneBuilder.CreatePauseMenu(canvas, settings);
            settings.transform.SetAsLastSibling(); // duraklatma menüsünün üstünde açılsın
            var crash = ArcadeSceneBuilder.CreateCrashPanel(canvas);
            var results = ArcadeSceneBuilder.CreateResultsPanel(canvas);
            UiKit.CreateEventSystem();

            UiKit.Set(mode, ("playerInput", player), ("cameraEffects", cameraEffects), ("flightHud", flightHud),
                ("hud", hud), ("pauseMenu", pause), ("resultsPanel", results), ("courseRoot", courseRoot),
                ("field", field), ("dogfightHud", dogfightHud), ("crashPanel", crash));

            EditorSceneManager.SaveScene(scene, ScenePath);
            Debug.Log($"[UcakOyunu] Dogfight sahnesi hazır: {ScenePath}");
        }

        // ---------------- Savaş alanı ----------------

        private static CombatField CreateCombatField()
        {
            var go = new GameObject("CombatField");
            var field = go.AddComponent<CombatField>();
            var effects = CreateEffects(go.transform);
            var template = CreateMissileTemplate(go.transform);
            UiKit.Set(field,
                ("effects", effects),
                ("tracerMesh", Resources.GetBuiltinResource<Mesh>("Cube.fbx")),
                ("playerTracer", EditorAssetUtil.LitMaterial("M_TracerPlayer", new Color(1f, 0.85f, 0.4f), 0.2f, 0f, new Color(1f, 0.75f, 0.25f) * 4f)),
                ("enemyTracer", EditorAssetUtil.LitMaterial("M_TracerEnemy", new Color(1f, 0.3f, 0.2f), 0.2f, 0f, new Color(1f, 0.2f, 0.1f) * 4f)),
                ("missileTemplate", template));
            return field;
        }

        private static Missile CreateMissileTemplate(Transform parent)
        {
            var go = new GameObject("MissileTemplate");
            go.transform.SetParent(parent, false);
            var body = EditorAssetUtil.LitMaterial("M_Missile", new Color(0.9f, 0.9f, 0.92f), 0.5f, 0.2f);
            EditorAssetUtil.VisualPrimitive(PrimitiveType.Cylinder, "Body", go.transform, Vector3.zero,
                new Vector3(0.4f, 1.3f, 0.4f), body, new Vector3(90f, 0f, 0f));
            EditorAssetUtil.VisualPrimitive(PrimitiveType.Sphere, "Nose", go.transform, new Vector3(0f, 0f, 1.3f),
                new Vector3(0.4f, 0.4f, 0.9f), EditorAssetUtil.LitMaterial("M_TracerEnemy", new Color(1f, 0.3f, 0.2f), 0.2f, 0f, new Color(1f, 0.2f, 0.1f) * 4f));

            var trailGo = new GameObject("Trail");
            trailGo.transform.SetParent(go.transform, false);
            trailGo.transform.localPosition = new Vector3(0f, 0f, -1.4f);
            var trail = trailGo.AddComponent<TrailRenderer>();
            trail.sharedMaterial = EditorAssetUtil.TrailMaterial();
            trail.time = 0.9f;
            trail.minVertexDistance = 2f;
            trail.widthCurve = new AnimationCurve(new Keyframe(0f, 0.7f), new Keyframe(1f, 1.8f));
            trail.colorGradient = Gradient((new Color(1f, 0.8f, 0.5f), 0f, 0.9f), (new Color(0.9f, 0.9f, 0.9f), 0.15f, 0.6f), (new Color(0.8f, 0.8f, 0.8f), 1f, 0f));
            trail.shadowCastingMode = ShadowCastingMode.Off;

            var missile = go.AddComponent<Missile>();
            go.SetActive(false);
            return missile;
        }

        private static CombatEffects CreateEffects(Transform parent)
        {
            var root = new GameObject("Effects").transform;
            root.SetParent(parent, false);

            var explosion = Particles(root, "Explosion", 500, (0.5f, 1.3f), (4f, 26f), (2.5f, 7f), 1.5f);
            SetColor(explosion, (new Color(1f, 0.95f, 0.7f), 0f, 1f), (new Color(1f, 0.55f, 0.15f), 0.25f, 0.9f), (new Color(0.2f, 0.18f, 0.17f), 0.6f, 0.6f), (new Color(0.1f, 0.1f, 0.1f), 1f, 0f));
            SetSize(explosion, 0.5f, 1.4f);
            var drag = explosion.limitVelocityOverLifetime;
            drag.enabled = true;
            drag.limit = 3f;
            drag.dampen = 0.08f;

            var sparks = Particles(root, "Sparks", 300, (0.15f, 0.4f), (10f, 32f), (0.25f, 0.6f), 0.5f);
            SetColor(sparks, (new Color(1f, 1f, 0.8f), 0f, 1f), (new Color(1f, 0.6f, 0.15f), 1f, 0f));
            var stretch = sparks.GetComponent<ParticleSystemRenderer>();
            stretch.renderMode = ParticleSystemRenderMode.Stretch;
            stretch.lengthScale = 1.5f;
            stretch.velocityScale = 0.06f;

            var smoke = Particles(root, "Smoke", 400, (1f, 1.8f), (0f, 1.5f), (1.4f, 2.6f), 0.4f);
            SetColor(smoke, (new Color(0.25f, 0.24f, 0.24f), 0f, 0.6f), (new Color(0.3f, 0.3f, 0.3f), 1f, 0f));
            SetSize(smoke, 0.7f, 2.2f);

            var effects = root.gameObject.AddComponent<CombatEffects>();
            UiKit.Set(effects, ("explosion", explosion), ("sparks", sparks), ("smoke", smoke));
            return effects;
        }

        /// <summary>Kendiliğinden yaymayan, dünya uzayında çalışan parçacık sistemi (CombatEffects Emit ile kullanır).</summary>
        private static ParticleSystem Particles(Transform parent, string name, int max, (float min, float max) life,
            (float min, float max) speed, (float min, float max) size, float radius)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var system = go.AddComponent<ParticleSystem>();

            var main = system.main;
            main.loop = true;
            main.playOnAwake = true;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = max;
            main.startLifetime = new ParticleSystem.MinMaxCurve(life.min, life.max);
            main.startSpeed = new ParticleSystem.MinMaxCurve(speed.min, speed.max);
            main.startSize = new ParticleSystem.MinMaxCurve(size.min, size.max);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);

            var emission = system.emission;
            emission.enabled = false;
            var shape = system.shape;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = radius;

            var renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = EditorAssetUtil.ParticleMaterial();
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            return system;
        }

        private static void SetColor(ParticleSystem system, params (Color color, float time, float alpha)[] keys)
        {
            var module = system.colorOverLifetime;
            module.enabled = true;
            module.color = Gradient(keys);
        }

        private static void SetSize(ParticleSystem system, float from, float to)
        {
            var module = system.sizeOverLifetime;
            module.enabled = true;
            module.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, from, 1f, to));
        }

        private static Gradient Gradient(params (Color color, float time, float alpha)[] keys)
        {
            var colors = new GradientColorKey[keys.Length];
            var alphas = new GradientAlphaKey[keys.Length];
            for (int i = 0; i < keys.Length; i++)
            {
                colors[i] = new GradientColorKey(keys[i].color, keys[i].time);
                alphas[i] = new GradientAlphaKey(keys[i].alpha, keys[i].time);
            }
            var gradient = new Gradient();
            gradient.SetKeys(colors, alphas);
            return gradient;
        }

        // ---------------- HUD ----------------

        private static DogfightHud CreateDogfightHud(Transform canvas, List<GameObject> controls)
        {
            // Hasar kızarması ve işaretler diğer HUD öğelerinin altında kalsın.
            var flashRect = UiKit.Stretch(canvas.root, "DamageFlash");
            flashRect.SetAsFirstSibling();
            var flash = flashRect.gameObject.AddComponent<Image>();
            flash.sprite = EditorAssetUtil.VignetteSprite();
            flash.color = new Color(1f, 0.08f, 0.05f, 0f);
            flash.raycastTarget = false;

            var overlay = UiKit.Stretch(canvas, "CombatOverlay");
            overlay.SetAsFirstSibling();
            var markers = new Object[MaxMarkers];
            for (int i = 0; i < MaxMarkers; i++) markers[i] = CreateMarker(overlay, i);

            var lead = UiKit.Image(overlay, "LeadMarker", new Color(1f, 0.35f, 0.25f, 0.95f), UiKit.Center, Vector2.zero,
                new Vector2(46f, 46f), EditorAssetUtil.RingSprite(), UiKit.Center);
            lead.raycastTarget = false;
            var crosshair = UiKit.Image(overlay, "Crosshair", Color.white, UiKit.Center, Vector2.zero, new Vector2(110f, 110f),
                EditorAssetUtil.CrosshairSprite(), UiKit.Center);
            crosshair.raycastTarget = false;

            var root = UiKit.Stretch(canvas, "CombatInfo");
            var health = UiKit.Bar(root, "HealthBar", UiKit.TopLeft, new Vector2(40f, -242f), new Vector2(360f, 36f),
                new Color(0f, 0f, 0f, 0.5f), new Color(0.4f, 0.9f, 0.45f));
            health.fillAmount = 1f;
            var healthText = UiKit.Label(health.transform.parent, "CAN %100", 24);

            var lockText = UiKit.Text(root, "LockText", "KİLİTLENDİ  ·  FÜZE HAZIR", 38, UiKit.Center, new Vector2(0f, -190f),
                new Vector2(800f, 60f), TextAlignmentOptions.Center, UiKit.Center);
            lockText.color = new Color(1f, 0.3f, 0.2f);
            lockText.fontStyle = FontStyles.Bold;

            var fire = RoundButton(canvas, "FireButton", new Color(0.95f, 0.75f, 0.15f, 0.75f), new Vector2(-430f, 330f), 170f, "<Gamepad>/buttonWest");
            UiKit.Label(fire.transform, "ATEŞ", 36);
            var missile = RoundButton(canvas, "MissileButton", new Color(0.9f, 0.2f, 0.15f, 0.95f), new Vector2(-200f, 430f), 150f, "<Gamepad>/buttonNorth");
            var reload = UiKit.Image(missile.transform, "Reload", new Color(1f, 1f, 1f, 0.25f), UiKit.Center, Vector2.zero,
                new Vector2(150f, 150f), UiKit.Knob, UiKit.Center);
            reload.type = Image.Type.Filled;
            reload.fillMethod = Image.FillMethod.Radial360;
            reload.fillOrigin = (int)Image.Origin360.Top;
            reload.raycastTarget = false;
            var missileLabel = UiKit.Label(missile.transform, "FÜZE\n2", 32);
            controls.Add(fire.gameObject);
            controls.Add(missile.gameObject);

            var hud = canvas.gameObject.AddComponent<DogfightHud>();
            UiKit.Set(hud, ("root", root.gameObject), ("overlay", overlay), ("crosshair", crosshair.rectTransform),
                ("crosshairImage", crosshair), ("leadMarker", lead.rectTransform), ("healthFill", health), ("healthText", healthText),
                ("damageFlash", flash), ("missileImage", missile), ("missileReload", reload), ("missileLabel", missileLabel),
                ("lockText", lockText));
            UiKit.SetArray(hud, "markers", markers);
            return hud;
        }

        private static Image RoundButton(Transform canvas, string name, Color color, Vector2 position, float size, string control)
        {
            var image = UiKit.Image(canvas, name, color, UiKit.BottomRight, position, new Vector2(size, size), UiKit.Knob, UiKit.Center);
            image.gameObject.AddComponent<OnScreenButton>().controlPath = control;
            return image;
        }

        private static EnemyMarker CreateMarker(Transform overlay, int index)
        {
            var rect = UiKit.Stretch(overlay, $"EnemyMarker_{index + 1}");

            var frame = UiKit.Image(rect, "Frame", Color.white, UiKit.Center, Vector2.zero, new Vector2(92f, 92f),
                EditorAssetUtil.BracketSprite(), UiKit.Center);
            frame.raycastTarget = false;
            var health = UiKit.Bar(frame.transform, "Health", UiKit.Center, new Vector2(0f, -60f), new Vector2(84f, 12f),
                new Color(0f, 0f, 0f, 0.55f), new Color(1f, 0.3f, 0.25f), UiKit.Center);
            health.raycastTarget = false;
            health.transform.parent.GetComponent<Image>().raycastTarget = false;
            var distance = UiKit.Text(frame.transform, "Distance", "0 m", 24, UiKit.Center, new Vector2(0f, -84f),
                new Vector2(160f, 30f), TextAlignmentOptions.Center, UiKit.Center);
            var ring = UiKit.Image(frame.transform, "LockRing", Color.white, UiKit.Center, Vector2.zero, new Vector2(126f, 126f),
                EditorAssetUtil.RingSprite(), UiKit.Center);
            ring.type = Image.Type.Filled;
            ring.fillMethod = Image.FillMethod.Radial360;
            ring.fillOrigin = (int)Image.Origin360.Top;
            ring.raycastTarget = false;

            var arrow = UiKit.Image(rect, "EdgeArrow", Color.white, UiKit.Center, Vector2.zero, new Vector2(72f, 72f),
                EditorAssetUtil.ArrowSprite(), UiKit.Center);
            arrow.raycastTarget = false;

            var marker = rect.gameObject.AddComponent<EnemyMarker>();
            UiKit.Set(marker, ("frame", frame.rectTransform), ("frameImage", frame), ("healthFill", health), ("distanceText", distance),
                ("lockRing", ring), ("edgeArrow", arrow.rectTransform), ("edgeArrowImage", arrow));
            return marker;
        }
    }
}
