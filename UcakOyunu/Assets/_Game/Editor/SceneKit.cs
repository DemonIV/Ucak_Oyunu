using System;
using TMPro;
using UcakOyunu.Flight;
using UcakOyunu.UI;
using UcakOyunu.World;
using Unity.Cinemachine;
using Unity.Cinemachine.TargetTracking;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem.OnScreen;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

namespace UcakOyunu.EditorTools
{
    /// <summary>Uçuş sahnelerinin ortak parçaları: ışık, post-process, zemin/engeller, uçuş kamerası, uçuş HUD'u ve kontroller.</summary>
    public static class SceneKit
    {
        public const string VolumeProfilePath = "Assets/_Game/Settings/FlightVolumeProfile.asset";

        public static void SetupDaylight(Light sun)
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

        /// <summary>
        /// Harita yükleyicisi: sahnenin yerleşik çevresi (şehir/ada) <paramref name="mapId"/> haritasıdır; başka haritanın bölümü
        /// oynanınca o haritanın prefabı yüklenir. Gündüz/gece ışığını da uygular. Güneş: RenderSettings.sun (SetupDaylight'tan sonra çağır).
        /// </summary>
        public static MapEnvironment AddMapEnvironment(string mapId, GameObject builtInEnvironment)
        {
            var map = MapSetup.LoadMap(mapId);
            if (map == null) Debug.LogWarning($"[UcakOyunu] '{mapId}' haritası yok: önce '5. Ekonomi, Parkurlar ve GameConfig' çalıştır.");
            var environment = new GameObject("MapEnvironment").AddComponent<MapEnvironment>();
            UiKit.Set(environment, ("defaultMap", map), ("builtInEnvironment", builtInEnvironment), ("sun", RenderSettings.sun));
            return environment;
        }

        public static void SetupFlightCamera(Camera camera)
        {
            camera.farClipPlane = 4000f;
            camera.nearClipPlane = 0.3f;
            camera.GetUniversalAdditionalCameraData().renderPostProcessing = true;
            var brain = camera.GetComponent<CinemachineBrain>();
            if (brain == null) brain = camera.gameObject.AddComponent<CinemachineBrain>();
            CreateCockpitOverlay(camera);
            // Kokpit ↔ dış görünüm geçişi anında (kamera uçağın içinden süzülmesin).
            brain.DefaultBlend = new CinemachineBlendDefinition(CinemachineBlendDefinition.Styles.Cut, 0f);
        }

        /// <summary>
        /// Kokpit katmanı ana kameradan çıkarılır ve üst (overlay) kamerayla en son çizilir: dış modelin burnu, kapakları
        /// panelin önüne geçemez. Yalnız kokpit görünümünde açılır.
        /// </summary>
        private static void CreateCockpitOverlay(Camera camera)
        {
            int layer = CockpitBuilder.EnsureLayer();
            camera.cullingMask &= ~(1 << layer);
            var data = camera.GetUniversalAdditionalCameraData();
            data.cameraStack.RemoveAll(c => c == null || c.name == CockpitOverlayName);

            var go = new GameObject(CockpitOverlayName);
            go.transform.SetParent(camera.transform, false);
            var overlay = go.AddComponent<Camera>();
            overlay.cullingMask = 1 << layer;
            overlay.nearClipPlane = 0.02f;
            overlay.farClipPlane = 8f;
            overlay.fieldOfView = camera.fieldOfView;
            var overlayData = overlay.GetUniversalAdditionalCameraData();
            overlayData.renderType = CameraRenderType.Overlay;
            overlayData.renderShadows = false;
            overlayData.renderPostProcessing = false;
            data.cameraStack.Add(overlay);
            UiKit.Set(go.AddComponent<CameraFovSync>(), "source", camera);
            go.SetActive(false);
        }

        public const string CockpitOverlayName = "CockpitOverlayCamera";

        public static VolumeProfile GetOrCreateVolumeProfile()
        {
            AircraftDataSetup.EnsureFolder("Assets/_Game/Settings");
            var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(VolumeProfilePath);
            if (profile != null) return profile;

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
            return profile;
        }

        public static Volume CreateVolume()
        {
            var go = new GameObject("Global Volume");
            var volume = go.AddComponent<Volume>();
            volume.isGlobal = true;
            volume.sharedProfile = GetOrCreateVolumeProfile();
            return volume;
        }

        /// <summary>6 km zemin + hız referansı için sütunlar. isBlocked(x,z) true dönen yerlere sütun konmaz.</summary>
        public static Transform CreateGroundAndPillars(Func<float, float, bool> isBlocked, int pillarCount = 90, int seed = 42)
        {
            var env = new GameObject("Environment").transform;

            var groundMat = EditorAssetUtil.LitMaterial("M_Ground", Color.white, 0.08f);
            groundMat.SetTexture("_BaseMap", EditorAssetUtil.GridTexture());
            groundMat.SetTextureScale("_BaseMap", new Vector2(120f, 120f));
            EditorUtility.SetDirty(groundMat);

            var ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
            ground.name = "Ground";
            ground.transform.SetParent(env, false);
            ground.transform.localScale = new Vector3(600f, 1f, 600f);
            ground.GetComponent<MeshRenderer>().sharedMaterial = groundMat;
            ground.isStatic = true;

            var pillarMat = EditorAssetUtil.LitMaterial("M_Pillar", new Color(0.86f, 0.86f, 0.9f), 0.25f);
            var pillarDark = EditorAssetUtil.LitMaterial("M_PillarDark", new Color(0.35f, 0.38f, 0.45f), 0.25f);
            var random = new System.Random(seed);
            var pillars = new GameObject("Pillars").transform;
            pillars.SetParent(env, false);
            int placed = 0;
            for (int attempt = 0; attempt < pillarCount * 4 && placed < pillarCount; attempt++)
            {
                float x = (float)(random.NextDouble() * 5200 - 2600);
                float z = (float)(random.NextDouble() * 5200 - 2600);
                float h = 60f + (float)random.NextDouble() * 220f;
                float w = 18f + (float)random.NextDouble() * 22f;
                if (isBlocked != null && isBlocked(x, z)) continue;

                var p = GameObject.CreatePrimitive(PrimitiveType.Cube);
                p.name = $"Pillar_{placed:000}";
                p.transform.SetParent(pillars, false);
                p.transform.localPosition = new Vector3(x, h * 0.5f, z);
                p.transform.localScale = new Vector3(w, h, w);
                p.GetComponent<MeshRenderer>().sharedMaterial = placed % 3 == 0 ? pillarDark : pillarMat;
                p.isStatic = true;
                placed++;
            }
            return env;
        }

        public static FlightCameraEffects CreateFlightCameraRig()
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
            var effects = go.AddComponent<FlightCameraEffects>();
            UiKit.Set(effects, "cockpitCamera", CreateCockpitCamera());
            var overlay = Camera.main != null ? Camera.main.transform.Find(CockpitOverlayName) : null;
            if (overlay != null) UiKit.Set(effects, "cockpitOverlay", overlay.GetComponent<Camera>());
            return effects;
        }

        /// <summary>Pilotun gözüne kilitli kamera: konum ve dönüş uçakla bire bir (kapalı durur, FlightCameraEffects açar).</summary>
        private static CinemachineCamera CreateCockpitCamera()
        {
            var go = new GameObject("CockpitCamera");
            var vcam = go.AddComponent<CinemachineCamera>();
            var lens = vcam.Lens;
            lens.FieldOfView = 62f;
            lens.NearClipPlane = 0.03f;
            lens.FarClipPlane = 4000f;
            vcam.Lens = lens;
            go.AddComponent<CinemachineHardLockToTarget>();
            go.AddComponent<CinemachineRotateWithFollowTarget>();
            var listener = go.AddComponent<CinemachineImpulseListener>();
            listener.Gain = 0.35f; // kokpitte sarsıntı hafif
            go.SetActive(false);
            return vcam;
        }

        /// <summary>Sol üst: uçak adı, hız, irtifa, boost çubuğu. FlightHud bileşenini canvas'a ekler.</summary>
        public static FlightHud CreateFlightHud(Transform canvas, bool withCrashText = true)
        {
            var name = UiKit.Text(canvas, "AircraftName", "Serçe", 34, UiKit.TopLeft, new Vector2(40f, -30f), new Vector2(600f, 50f), TextAlignmentOptions.TopLeft);
            name.color = UiKit.Gold;
            var speed = UiKit.Text(canvas, "Speed", "0 km/s", 58, UiKit.TopLeft, new Vector2(40f, -78f), new Vector2(600f, 70f), TextAlignmentOptions.TopLeft);
            speed.fontStyle = FontStyles.Bold;
            var altitude = UiKit.Text(canvas, "Altitude", "İRTİFA 0 m", 30, UiKit.TopLeft, new Vector2(40f, -150f), new Vector2(600f, 44f), TextAlignmentOptions.TopLeft);
            var fill = UiKit.Bar(canvas, "BoostBar", UiKit.TopLeft, new Vector2(40f, -205f), new Vector2(360f, 22f),
                new Color(0f, 0f, 0f, 0.45f), new Color(0.2f, 0.85f, 1f));
            fill.fillAmount = 1f;

            var hud = canvas.gameObject.AddComponent<FlightHud>();
            UiKit.Set(hud, ("speedText", speed), ("altitudeText", altitude), ("aircraftNameText", name), ("boostFill", fill));

            var stall = UiKit.Text(canvas, "StallWarning", "TUTUNMA KAYBI!  BURNU İNDİR", 52, UiKit.Center, new Vector2(0f, 330f),
                new Vector2(1200f, 80f), TextAlignmentOptions.Center, UiKit.Center);
            stall.color = new Color(1f, 0.55f, 0.15f);
            stall.fontStyle = FontStyles.Bold;
            stall.gameObject.SetActive(false);
            UiKit.Set(hud, "stallWarning", stall.gameObject);

            if (withCrashText)
            {
                var crashed = UiKit.Text(canvas, "CrashedText", "DÜŞTÜN!", 120, UiKit.Center, new Vector2(0f, 200f), new Vector2(1000f, 160f), TextAlignmentOptions.Center);
                crashed.color = new Color(1f, 0.3f, 0.25f);
                crashed.fontStyle = FontStyles.Bold;
                crashed.gameObject.SetActive(false);
                UiKit.Set(hud, "crashedPanel", crashed.gameObject);
            }
            return hud;
        }

        /// <summary>Sanal joystick (sol alt), BOOST ve FREN (sağ alt). Oluşan kök objeleri döndürür.</summary>
        public static GameObject[] CreateFlightControls(Transform canvas)
        {
            var stickBase = UiKit.Image(canvas, "StickBase", new Color(1f, 1f, 1f, 0.18f), UiKit.BottomLeft,
                new Vector2(260f, 240f), new Vector2(300f, 300f), UiKit.Knob, UiKit.Center);
            var stickKnob = UiKit.Image(stickBase.transform, "StickKnob", new Color(1f, 1f, 1f, 0.75f), UiKit.Center,
                Vector2.zero, new Vector2(140f, 140f), UiKit.Knob);
            var stick = stickKnob.gameObject.AddComponent<OnScreenStick>();
            stick.controlPath = "<Gamepad>/leftStick";
            stick.movementRange = 110f;

            var boost = UiKit.Image(canvas, "BoostButton", new Color(1f, 0.55f, 0.1f, 0.8f), UiKit.BottomRight,
                new Vector2(-200f, 200f), new Vector2(220f, 220f), UiKit.Knob, UiKit.Center);
            boost.gameObject.AddComponent<OnScreenButton>().controlPath = "<Gamepad>/buttonSouth";
            UiKit.Label(boost.transform, "BOOST", 38);

            var brake = UiKit.Image(canvas, "BrakeButton", new Color(0.75f, 0.8f, 0.9f, 0.55f), UiKit.BottomRight,
                new Vector2(-430f, 140f), new Vector2(150f, 150f), UiKit.Knob, UiKit.Center);
            brake.gameObject.AddComponent<OnScreenButton>().controlPath = "<Gamepad>/buttonEast";
            UiKit.Label(brake.transform, "FREN", 30);

            // Kokpit / dış görünüm (FlightCameraEffects <Gamepad>/select dinler; editörde C).
            var view = UiKit.Image(canvas, "ViewButton", new Color(0.08f, 0.1f, 0.14f, 0.75f), UiKit.TopRight,
                new Vector2(-30f, -160f), new Vector2(110f, 110f), UiKit.Rounded);
            view.gameObject.AddComponent<OnScreenButton>().controlPath = "<Gamepad>/select";
            UiKit.Image(view.transform, "Icon", Color.white, UiKit.Center, Vector2.zero, new Vector2(72f, 72f), EditorAssetUtil.CameraSprite(), UiKit.Center)
                .raycastTarget = false;

            // AKROBASİ: basıldığı anki joystick yönü (sağ/sol tonoz, geri looping, ileri Split-S, orta Immelmann).
            var aerobatic = UiKit.Image(canvas, "AerobaticButton", new Color(0.3f, 0.6f, 0.95f, 0.8f), UiKit.BottomRight,
                new Vector2(-200f, 610f), new Vector2(150f, 150f), UiKit.Knob, UiKit.Center);
            aerobatic.gameObject.AddComponent<OnScreenButton>().controlPath = "<Gamepad>/leftShoulder";
            UiKit.Label(aerobatic.transform, "AKROBASİ", 24);

            return new[] { stickBase.gameObject, boost.gameObject, brake.gameObject, view.gameObject, aerobatic.gameObject };
        }
    }
}
