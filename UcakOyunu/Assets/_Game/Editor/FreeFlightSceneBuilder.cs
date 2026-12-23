using System.Collections.Generic;
using UcakOyunu.Flight;
using UcakOyunu.Meta;
using UcakOyunu.Modes;
using UcakOyunu.World;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace UcakOyunu.EditorTools
{
    /// <summary>Serbest Uçuş sahnesi: tüm ada görevlerinin oynandığı tek sahne (görev GameConfig'ten gelir).</summary>
    public static class FreeFlightSceneBuilder
    {
        public const string ScenePath = "Assets/_Game/Scenes/FreeFlight.unity";

        [MenuItem("Tools/UcakOyunu/Sahneler/Serbest Uçuş Sahnesini Kur")]
        public static void Build()
        {
            if (!FlightTestSceneBuilder.RequireTmp()) return;
            AircraftDataSetup.EnsureFolder("Assets/_Game/Scenes");

            var scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
            var config = AssetDatabase.LoadAssetAtPath<GameConfig>(MetaSetup.GameConfigPath);
            if (config == null || config.freeFlightMissions.Count == 0)
            {
                Debug.LogError("[UcakOyunu] Önce '5. Ekonomi, Parkurlar ve GameConfig' çalıştırılmalı.");
                return;
            }

            SceneKit.SetupDaylight(Object.FindFirstObjectByType<Light>());
            SceneKit.SetupFlightCamera(Camera.main);
            SceneKit.CreateVolume();
            // Adalar uzaktan seçilsin: sis, parkur sahnelerinden daha seyrek.
            RenderSettings.fogDensity = 0.00036f;
            // Işık pişirilmediği için gökyüzünden gelen ortam ışığı zayıf: dağların gölgeli yüzü simsiyah kalıyordu.
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.56f, 0.64f, 0.76f);
            RenderSettings.ambientEquatorColor = new Color(0.46f, 0.5f, 0.54f);
            RenderSettings.ambientGroundColor = new Color(0.3f, 0.31f, 0.27f);
            var runways = IslandBuilder.Build();
            SceneKit.AddMapEnvironment(MapSetup.TakimadaId, GameObject.Find("World"));

            var cameraEffects = SceneKit.CreateFlightCameraRig();
            var player = new GameObject("PlayerInput").AddComponent<PlayerFlightInput>();

            var modeGo = new GameObject("FreeFlightMode");
            var mode = modeGo.AddComponent<FreeFlightMode>();
            var courseRoot = Child(modeGo.transform, "Course");
            var markerRoot = Child(modeGo.transform, "Markers");
            var templates = Child(modeGo.transform, "Templates");

            var canvas = UiKit.CreateScreen("HUD");
            var flightHud = SceneKit.CreateFlightHud(canvas, false);
            var controls = new List<GameObject>(SceneKit.CreateFlightControls(canvas));
            var hud = ArcadeSceneBuilder.CreateArcadeHud(canvas, controls);

            var settings = MenuPanels.CreateSettings(canvas, false);
            var pause = ArcadeSceneBuilder.CreatePauseMenu(canvas, settings);
            settings.transform.SetAsLastSibling(); // duraklatma menüsünün üstünde açılsın
            var crash = ArcadeSceneBuilder.CreateCrashPanel(canvas);
            var results = ArcadeSceneBuilder.CreateResultsPanel(canvas);
            UiKit.CreateEventSystem();

            UiKit.Set(mode, ("playerInput", player), ("cameraEffects", cameraEffects), ("flightHud", flightHud),
                ("hud", hud), ("pauseMenu", pause), ("crashPanel", crash), ("resultsPanel", results), ("courseRoot", courseRoot),
                ("markerRoot", markerRoot), ("balloonMarker", BalloonTemplate(templates)), ("photoMarker", PhotoTemplate(templates)),
                ("deliverMarker", DeliverTemplate(templates)), ("crateTemplate", CrateTemplate(templates)));
            UiKit.SetArray(mode, "runways", runways);
            ArcadeSceneBuilder.SetGateMaterials(mode);

            EditorSceneManager.SaveScene(scene, ScenePath);
            Debug.Log($"[UcakOyunu] Serbest Uçuş sahnesi hazır: {ScenePath}");
        }

        // ---------------- Görev işaretleri (kapalı duran şablonlar) ----------------

        private static TaskMarker BalloonTemplate(Transform parent)
        {
            var root = Template(parent, "BalloonMarker");
            var red = EditorAssetUtil.LitMaterial("M_Balloon", new Color(0.95f, 0.25f, 0.2f), 0.45f, 0f, new Color(0.5f, 0.06f, 0.04f));
            var stripe = EditorAssetUtil.LitMaterial("M_BalloonStripe", new Color(1f, 0.85f, 0.3f), 0.45f, 0f, new Color(0.45f, 0.32f, 0.05f));
            var basket = EditorAssetUtil.LitMaterial("M_ShipDeck", new Color(0.45f, 0.32f, 0.22f), 0.1f);
            Visual(PrimitiveType.Sphere, "Envelope", root, new Vector3(0f, 4f, 0f), new Vector3(26f, 30f, 26f), red);
            Visual(PrimitiveType.Sphere, "Stripe", root, new Vector3(0f, 4f, 0f), new Vector3(27f, 9f, 27f), stripe);
            Visual(PrimitiveType.Cube, "Basket", root, new Vector3(0f, -17f, 0f), new Vector3(5f, 4f, 5f), basket);
            Visual(PrimitiveType.Cylinder, "Ropes", root, new Vector3(0f, -13f, 0f), new Vector3(3f, 3f, 3f), basket);
            return Finish(root, 3f, 4f);
        }

        private static TaskMarker PhotoTemplate(Transform parent)
        {
            var root = Template(parent, "PhotoMarker");
            Beam(root, "M_BeamPhoto", new Color(0.35f, 0.85f, 1f, 0.28f), 12f);
            return Finish(root, 0f, 40f);
        }

        private static TaskMarker DeliverTemplate(Transform parent)
        {
            var root = Template(parent, "DeliverMarker");
            Beam(root, "M_BeamDeliver", new Color(1f, 0.6f, 0.15f, 0.28f), 9f);
            var ring = new GameObject("Ring");
            ring.transform.SetParent(root, false);
            ring.transform.localPosition = new Vector3(0f, 14f, 0f);
            ring.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            ring.transform.localScale = Vector3.one * 80f;
            ring.AddComponent<MeshFilter>().sharedMesh = EditorAssetUtil.RingMeshAsset();
            var renderer = ring.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = EditorAssetUtil.LitMaterial("M_GateNext", new Color(1f, 0.5f, 0.1f), 0.6f, 0.1f, new Color(1f, 0.42f, 0.06f) * 3f);
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            return Finish(root, 0f, 50f);
        }

        private static void Beam(Transform root, string materialName, Color color, float width) =>
            Visual(PrimitiveType.Cylinder, "Beam", root, new Vector3(0f, 180f, 0f), new Vector3(width, 260f, width),
                EditorAssetUtil.GlowMaterial(materialName, color));

        private static SupplyCrate CrateTemplate(Transform parent)
        {
            var root = Template(parent, "SupplyCrate");
            var wood = EditorAssetUtil.LitMaterial("M_ShipDeck", new Color(0.45f, 0.32f, 0.22f), 0.1f);
            var chute = EditorAssetUtil.LitMaterial("M_Balloon", new Color(0.95f, 0.25f, 0.2f), 0.45f, 0f, new Color(0.5f, 0.06f, 0.04f));
            Visual(PrimitiveType.Cube, "Crate", root, Vector3.zero, Vector3.one * 2.6f, wood);
            Visual(PrimitiveType.Sphere, "Parachute", root, new Vector3(0f, 7f, 0f), new Vector3(9f, 4f, 9f), chute);
            return root.gameObject.AddComponent<SupplyCrate>();
        }

        private static TaskMarker Finish(Transform root, float bob, float focusHeight)
        {
            var marker = root.gameObject.AddComponent<TaskMarker>();
            UiKit.SetFloat(marker, "bobAmount", bob);
            UiKit.SetFloat(marker, "focusHeight", focusHeight);
            return marker;
        }

        private static Transform Template(Transform parent, string name)
        {
            var root = Child(parent, name);
            root.gameObject.SetActive(false);
            return root;
        }

        private static Transform Child(Transform parent, string name)
        {
            var child = new GameObject(name).transform;
            child.SetParent(parent, false);
            return child;
        }

        private static void Visual(PrimitiveType type, string name, Transform parent, Vector3 position, Vector3 scale, Material material) =>
            EditorAssetUtil.VisualPrimitive(type, name, parent, position, scale, material)
                .GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
    }
}
