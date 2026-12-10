using TMPro;
using UcakOyunu.Core;
using UcakOyunu.Flight;
using UcakOyunu.UI;
using Unity.Cinemachine;
using Unity.Cinemachine.TargetTracking;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.OnScreen;
using UnityEngine.InputSystem.UI;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

namespace UcakOyunu.EditorTools
{
    /// <summary>Uçuş test sahnesini (zemin, engeller, ışık, post-process, kamera, HUD) sıfırdan kurar.</summary>
    public static class FlightTestSceneBuilder
    {
        public const string ScenePath = "Assets/_Game/Scenes/FlightTest.unity";
        public const string VolumeProfilePath = "Assets/_Game/Settings/FlightVolumeProfile.asset";
        private const string TmpEssentials = "Packages/com.unity.ugui/Package Resources/TMP Essential Resources.unitypackage";

        [MenuItem("Tools/UcakOyunu/0. TextMeshPro Temel Kaynaklarını İçe Aktar")]
        public static void ImportTmpEssentials()
        {
            if (AssetDatabase.IsValidFolder("Assets/TextMesh Pro")) return;
            AssetDatabase.ImportPackage(TmpEssentials, false);
            AssetDatabase.Refresh();
        }

        [MenuItem("Tools/UcakOyunu/3. Uçuş Test Sahnesini Kur")]
        public static void Build()
        {
            if (!AssetDatabase.IsValidFolder("Assets/TextMesh Pro"))
            {
                Debug.LogError("[UcakOyunu] Önce 'TextMeshPro Temel Kaynaklarını İçe Aktar' çalıştırılmalı.");
                return;
            }

            AircraftDataSetup.EnsureFolder("Assets/_Game/Scenes");
            AircraftDataSetup.EnsureFolder("Assets/_Game/Settings");

            if (AssetDatabase.LoadAssetAtPath<GameObject>(PlaceholderPlaneBuilder.PrefabPath) == null)
                PlaceholderPlaneBuilder.Build();

            var scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);

            // NewScene kullanılmayan asset'leri boşaltır: referansları sahne oluştuktan SONRA yükle.
            var tuning = AircraftDataSetup.GetOrCreateTuning();
            var aircraft = AircraftDataSetup.LoadAllAircraft();
            var placeholder = AssetDatabase.LoadAssetAtPath<GameObject>(PlaceholderPlaneBuilder.PrefabPath);

            var camera = Camera.main;
            var sun = Object.FindFirstObjectByType<Light>();
            SetupLighting(sun);
            SetupCamera(camera);
            CreateVolume();
            CreateEnvironment();

            var spawn = new GameObject("SpawnPoint").transform;
            spawn.SetPositionAndRotation(new Vector3(0f, 120f, -250f), Quaternion.identity);

            var cameraEffects = CreateFlightCamera();

            var game = new GameObject("FlightTest");
            var input = game.AddComponent<PlayerFlightInput>();
            var bootstrap = game.AddComponent<FlightTestBootstrap>();

            var hud = CreateHud(bootstrap);
            CreateEventSystem();

            var so = new SerializedObject(bootstrap);
            so.FindProperty("tuning").objectReferenceValue = tuning;
            var list = so.FindProperty("aircraft");
            list.arraySize = aircraft.Length;
            for (int i = 0; i < aircraft.Length; i++) list.GetArrayElementAtIndex(i).objectReferenceValue = aircraft[i];
            so.FindProperty("placeholderModel").objectReferenceValue = placeholder;
            so.FindProperty("spawnPoint").objectReferenceValue = spawn;
            so.FindProperty("playerInput").objectReferenceValue = input;
            so.FindProperty("cameraEffects").objectReferenceValue = cameraEffects;
            so.FindProperty("hud").objectReferenceValue = hud;
            so.ApplyModifiedPropertiesWithoutUndo();

            EditorSceneManager.SaveScene(scene, ScenePath);
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
            Debug.Log($"[UcakOyunu] Uçuş test sahnesi hazır: {ScenePath}");
        }

        private static void SetupLighting(Light sun)
        {
            if (sun != null)
            {
                sun.transform.rotation = Quaternion.Euler(42f, -35f, 0f);
                sun.color = new Color(1f, 0.95f, 0.86f);
                sun.intensity = 1.25f;
                sun.shadows = LightShadows.Soft;
                RenderSettings.sun = sun;
            }

            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogDensity = 0.00045f;
            RenderSettings.fogColor = new Color(0.72f, 0.8f, 0.9f);
            RenderSettings.ambientMode = AmbientMode.Skybox;
        }

        private static void SetupCamera(Camera camera)
        {
            camera.farClipPlane = 4000f;
            camera.nearClipPlane = 0.3f;
            camera.GetUniversalAdditionalCameraData().renderPostProcessing = true;
            if (camera.GetComponent<CinemachineBrain>() == null) camera.gameObject.AddComponent<CinemachineBrain>();
        }

        private static void CreateVolume()
        {
            var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(VolumeProfilePath);
            if (profile == null)
            {
                profile = ScriptableObject.CreateInstance<VolumeProfile>();
                AssetDatabase.CreateAsset(profile, VolumeProfilePath);

                var tone = profile.Add<Tonemapping>(true);
                tone.mode.Override(TonemappingMode.ACES);
                var bloom = profile.Add<Bloom>(true);
                bloom.intensity.Override(0.6f);
                bloom.threshold.Override(0.95f);
                var vignette = profile.Add<Vignette>(true);
                vignette.intensity.Override(0.22f);
                var color = profile.Add<ColorAdjustments>(true);
                color.saturation.Override(12f);
                color.postExposure.Override(0.1f);

                foreach (var component in profile.components)
                {
                    component.hideFlags = HideFlags.HideInInspector | HideFlags.HideInHierarchy;
                    AssetDatabase.AddObjectToAsset(component, profile);
                }
                EditorUtility.SetDirty(profile);
                AssetDatabase.SaveAssets();
            }

            var go = new GameObject("Global Volume");
            var volume = go.AddComponent<Volume>();
            volume.isGlobal = true;
            volume.sharedProfile = profile;
        }

        private static void CreateEnvironment()
        {
            var env = new GameObject("Environment").transform;

            var groundMat = EditorAssetUtil.LitMaterial("M_Ground", Color.white, 0.08f);
            groundMat.SetTexture("_BaseMap", EditorAssetUtil.GridTexture());
            groundMat.SetTextureScale("_BaseMap", new Vector2(120f, 120f));
            EditorUtility.SetDirty(groundMat);

            var ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
            ground.name = "Ground";
            ground.transform.SetParent(env, false);
            ground.transform.localScale = new Vector3(600f, 1f, 600f); // 6 km
            ground.GetComponent<MeshRenderer>().sharedMaterial = groundMat;
            ground.isStatic = true;

            // Hız referansı için sütunlar
            var pillarMat = EditorAssetUtil.LitMaterial("M_Pillar", new Color(0.86f, 0.86f, 0.9f), 0.25f);
            var pillarDark = EditorAssetUtil.LitMaterial("M_PillarDark", new Color(0.35f, 0.38f, 0.45f), 0.25f);
            var random = new System.Random(42);
            var pillars = new GameObject("Pillars").transform;
            pillars.SetParent(env, false);
            for (int i = 0; i < 90; i++)
            {
                float x = (float)(random.NextDouble() * 3600 - 1800);
                float z = (float)(random.NextDouble() * 3600 - 1800);
                if (Mathf.Abs(x) < 80f && z > -400f && z < 1800f) continue; // halka koridoru boş kalsın
                float h = 60f + (float)random.NextDouble() * 220f;
                float w = 18f + (float)random.NextDouble() * 22f;
                var p = GameObject.CreatePrimitive(PrimitiveType.Cube);
                p.name = $"Pillar_{i:00}";
                p.transform.SetParent(pillars, false);
                p.transform.localPosition = new Vector3(x, h * 0.5f, z);
                p.transform.localScale = new Vector3(w, h, w);
                p.GetComponent<MeshRenderer>().sharedMaterial = i % 3 == 0 ? pillarDark : pillarMat;
                p.isStatic = true;
            }

            // Halka parkuru (Faz 3'te RingGate tetikleyicileri eklenecek)
            var ringMat = EditorAssetUtil.LitMaterial("M_Ring", new Color(1f, 0.45f, 0.08f), 0.5f, 0f,
                new Color(1f, 0.35f, 0.05f) * 1.6f);
            var rings = new GameObject("Rings").transform;
            rings.SetParent(env, false);
            for (int i = 0; i < 8; i++)
            {
                var pos = new Vector3(Mathf.Sin(i * 0.9f) * 45f, 120f + Mathf.Sin(i * 0.6f) * 35f, 150f + i * 200f);
                CreateRing(rings, $"Ring_{i + 1:00}", pos, 22f, ringMat);
            }
        }

        private static void CreateRing(Transform parent, string name, Vector3 position, float radius, Material mat)
        {
            const int segments = 18;
            var ring = new GameObject(name).transform;
            ring.SetParent(parent, false);
            ring.localPosition = position;
            float segLength = 2f * Mathf.PI * radius / segments * 1.08f;
            for (int s = 0; s < segments; s++)
            {
                float a = s * Mathf.PI * 2f / segments;
                var seg = GameObject.CreatePrimitive(PrimitiveType.Cube);
                seg.name = $"Seg_{s:00}";
                seg.transform.SetParent(ring, false);
                seg.transform.localPosition = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f) * radius;
                seg.transform.localRotation = Quaternion.Euler(0f, 0f, a * Mathf.Rad2Deg + 90f);
                seg.transform.localScale = new Vector3(segLength, 2.2f, 2.2f);
                seg.GetComponent<MeshRenderer>().sharedMaterial = mat;
                seg.isStatic = true;
            }
        }

        private static FlightCameraEffects CreateFlightCamera()
        {
            var go = new GameObject("FlightCamera");
            var vcam = go.AddComponent<CinemachineCamera>();
            var lens = vcam.Lens;
            lens.FieldOfView = 60f;
            lens.NearClipPlane = 0.3f;
            lens.FarClipPlane = 4000f;
            vcam.Lens = lens;

            var follow = go.AddComponent<CinemachineFollow>();
            follow.FollowOffset = new Vector3(0f, 3.4f, -14f);
            // Yatış hariç uçağın çerçevesini izle; dünya "yukarı"sını FlightCameraEffects kısmen yatırır.
            follow.TrackerSettings.BindingMode = BindingMode.LockToTargetNoRoll;
            follow.TrackerSettings.PositionDamping = new Vector3(0.12f, 0.12f, 0.08f);
            follow.TrackerSettings.AngularDampingMode = AngularDampingMode.Quaternion;
            follow.TrackerSettings.QuaternionDamping = 0.2f;

            // Uçağın biraz önüne bak → uçak ekranın alt-orta kısmında kalır, yol görünür.
            var aim = go.AddComponent<CinemachineRotationComposer>();
            aim.TargetOffset = new Vector3(0f, 0f, 14f);
            aim.Damping = new Vector2(0.15f, 0.15f);

            go.AddComponent<CinemachineImpulseSource>();
            go.AddComponent<CinemachineImpulseListener>();
            return go.AddComponent<FlightCameraEffects>();
        }

        // ---------- HUD ----------

        private static FlightHud CreateHud(FlightTestBootstrap bootstrap)
        {
            var canvasGo = new GameObject("HUD", typeof(RectTransform));
            var canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            canvasGo.AddComponent<GraphicRaycaster>();
            var root = canvasGo.transform;

            var knob = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/Knob.psd");
            var panel = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UISprite.psd");

            // Sol üst: uçak adı, hız, irtifa, boost
            var name = Text(root, "AircraftName", "Serçe", 34, new Vector2(0f, 1f), new Vector2(40f, -30f), new Vector2(600f, 50f), TextAlignmentOptions.TopLeft);
            name.color = new Color(1f, 0.85f, 0.4f);
            var speed = Text(root, "Speed", "0 km/s", 58, new Vector2(0f, 1f), new Vector2(40f, -78f), new Vector2(600f, 70f), TextAlignmentOptions.TopLeft);
            speed.fontStyle = FontStyles.Bold;
            var altitude = Text(root, "Altitude", "İRTİFA 0 m", 30, new Vector2(0f, 1f), new Vector2(40f, -150f), new Vector2(600f, 44f), TextAlignmentOptions.TopLeft);

            var boostBg = Panel(root, "BoostBar", panel, new Color(0f, 0f, 0f, 0.45f), new Vector2(0f, 1f), new Vector2(40f, -205f), new Vector2(360f, 22f));
            var fill = Panel(boostBg.transform, "Fill", panel, new Color(0.2f, 0.85f, 1f), new Vector2(0f, 0.5f), Vector2.zero, new Vector2(360f, 22f));
            fill.rectTransform.pivot = new Vector2(0f, 0.5f);
            fill.type = Image.Type.Filled;
            fill.fillMethod = Image.FillMethod.Horizontal;
            fill.fillOrigin = 0;

            // Üst orta: ipucu
            var hint = Text(root, "Hint", "Klavye: WASD/Ok yön · Q/E dümen · Shift boost · Space fren · 1-8 uçak · R yeniden · T joystick/tilt",
                22, new Vector2(0.5f, 1f), new Vector2(0f, -24f), new Vector2(1400f, 40f), TextAlignmentOptions.Top);
            hint.color = new Color(1f, 1f, 1f, 0.6f);

            // Sağ üst: sonraki uçak
            var next = Panel(root, "NextAircraftButton", panel, new Color(0.08f, 0.1f, 0.14f, 0.7f), new Vector2(1f, 1f), new Vector2(-40f, -30f), new Vector2(260f, 80f));
            next.rectTransform.pivot = new Vector2(1f, 1f);
            var button = next.gameObject.AddComponent<Button>();
            UnityEventTools.AddPersistentListener(button.onClick, bootstrap.NextAircraft);
            Text(next.transform, "Label", "SONRAKİ UÇAK", 28, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(260f, 80f), TextAlignmentOptions.Center);

            // Orta: kaza
            var crashed = Text(root, "CrashedPanel", "DÜŞTÜN!", 120, new Vector2(0.5f, 0.5f), new Vector2(0f, 80f), new Vector2(1000f, 160f), TextAlignmentOptions.Center);
            crashed.color = new Color(1f, 0.3f, 0.25f);
            crashed.fontStyle = FontStyles.Bold;
            crashed.gameObject.SetActive(false);

            // Sol alt: sanal joystick
            var stickBase = Panel(root, "StickBase", knob, new Color(1f, 1f, 1f, 0.18f), new Vector2(0f, 0f), new Vector2(260f, 240f), new Vector2(300f, 300f));
            var stickKnob = Panel(stickBase.transform, "StickKnob", knob, new Color(1f, 1f, 1f, 0.75f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(140f, 140f));
            var stick = stickKnob.gameObject.AddComponent<OnScreenStick>();
            stick.controlPath = "<Gamepad>/leftStick";
            stick.movementRange = 110f;

            // Sağ alt: boost ve fren
            var boost = Panel(root, "BoostButton", knob, new Color(1f, 0.55f, 0.1f, 0.8f), new Vector2(1f, 0f), new Vector2(-200f, 200f), new Vector2(220f, 220f));
            boost.gameObject.AddComponent<OnScreenButton>().controlPath = "<Gamepad>/buttonSouth";
            Text(boost.transform, "Label", "BOOST", 38, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(220f, 80f), TextAlignmentOptions.Center).raycastTarget = false;

            var brake = Panel(root, "BrakeButton", knob, new Color(0.75f, 0.8f, 0.9f, 0.55f), new Vector2(1f, 0f), new Vector2(-430f, 140f), new Vector2(150f, 150f));
            brake.gameObject.AddComponent<OnScreenButton>().controlPath = "<Gamepad>/buttonEast";
            Text(brake.transform, "Label", "FREN", 30, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(150f, 60f), TextAlignmentOptions.Center).raycastTarget = false;

            var hud = canvasGo.AddComponent<FlightHud>();
            var so = new SerializedObject(hud);
            so.FindProperty("speedText").objectReferenceValue = speed;
            so.FindProperty("altitudeText").objectReferenceValue = altitude;
            so.FindProperty("aircraftNameText").objectReferenceValue = name;
            so.FindProperty("boostFill").objectReferenceValue = fill;
            so.FindProperty("crashedPanel").objectReferenceValue = crashed.gameObject;
            so.ApplyModifiedPropertiesWithoutUndo();
            return hud;
        }

        private static void CreateEventSystem()
        {
            var go = new GameObject("EventSystem");
            go.AddComponent<EventSystem>();
            go.AddComponent<InputSystemUIInputModule>();
        }

        private static TextMeshProUGUI Text(Transform parent, string name, string text, float size, Vector2 anchor,
            Vector2 position, Vector2 dimensions, TextAlignmentOptions alignment)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = rt.anchorMax = anchor;
            rt.pivot = anchor;
            rt.anchoredPosition = position;
            rt.sizeDelta = dimensions;
            var tmp = go.AddComponent<TextMeshProUGUI>();
            tmp.text = text;
            tmp.fontSize = size;
            tmp.alignment = alignment;
            tmp.color = Color.white;
            tmp.raycastTarget = false;
            tmp.textWrappingMode = TextWrappingModes.NoWrap;
            return tmp;
        }

        private static Image Panel(Transform parent, string name, Sprite sprite, Color color, Vector2 anchor,
            Vector2 position, Vector2 size)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = rt.anchorMax = anchor;
            rt.pivot = new Vector2(0.5f, 0.5f);
            if (anchor == new Vector2(0f, 1f)) rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = position;
            rt.sizeDelta = size;
            var image = go.AddComponent<Image>();
            image.sprite = sprite;
            image.type = sprite != null && sprite.border != Vector4.zero ? Image.Type.Sliced : Image.Type.Simple;
            image.color = color;
            return image;
        }
    }
}
