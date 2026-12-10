using TMPro;
using UcakOyunu.Core;
using UcakOyunu.Flight;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace UcakOyunu.EditorTools
{
    /// <summary>Uçuş test sahnesi: tüm uçakları serbestçe denemek için (1-8 ile uçak değiştir).</summary>
    public static class FlightTestSceneBuilder
    {
        public const string ScenePath = "Assets/_Game/Scenes/FlightTest.unity";
        private const string TmpEssentials = "Packages/com.unity.ugui/Package Resources/TMP Essential Resources.unitypackage";

        [MenuItem("Tools/UcakOyunu/0. TextMeshPro Temel Kaynaklarını İçe Aktar")]
        public static void ImportTmpEssentials()
        {
            if (AssetDatabase.IsValidFolder("Assets/TextMesh Pro")) return;
            AssetDatabase.ImportPackage(TmpEssentials, false);
            AssetDatabase.Refresh();
        }

        public static bool RequireTmp()
        {
            if (AssetDatabase.IsValidFolder("Assets/TextMesh Pro")) return true;
            Debug.LogError("[UcakOyunu] Önce 'TextMeshPro Temel Kaynaklarını İçe Aktar' çalıştırılmalı.");
            return false;
        }

        [MenuItem("Tools/UcakOyunu/Sahneler/Uçuş Test Sahnesini Kur")]
        public static void Build()
        {
            if (!RequireTmp()) return;
            AircraftDataSetup.EnsureFolder("Assets/_Game/Scenes");
            if (AssetDatabase.LoadAssetAtPath<GameObject>(PlaceholderPlaneBuilder.PrefabPath) == null)
                PlaceholderPlaneBuilder.Build();

            var scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);

            // NewScene kullanılmayan asset'leri boşaltır: referansları sahne oluştuktan SONRA yükle.
            var tuning = AircraftDataSetup.GetOrCreateTuning();
            var aircraft = AircraftDataSetup.LoadAllAircraft();
            var placeholder = AssetDatabase.LoadAssetAtPath<GameObject>(PlaceholderPlaneBuilder.PrefabPath);

            SceneKit.SetupDaylight(Object.FindFirstObjectByType<Light>());
            SceneKit.SetupFlightCamera(Camera.main);
            SceneKit.CreateVolume();
            var env = SceneKit.CreateGroundAndPillars((x, z) => Mathf.Abs(x) < 80f && z > -400f && z < 1800f);
            CreateDecorativeRings(env);

            var spawn = new GameObject("SpawnPoint").transform;
            spawn.SetPositionAndRotation(new Vector3(0f, 120f, -250f), Quaternion.identity);

            var cameraEffects = SceneKit.CreateFlightCameraRig();

            var game = new GameObject("FlightTest");
            var input = game.AddComponent<PlayerFlightInput>();
            var bootstrap = game.AddComponent<FlightTestBootstrap>();

            var canvas = UiKit.CreateCanvas("HUD");
            var hud = SceneKit.CreateFlightHud(canvas.transform);
            SceneKit.CreateFlightControls(canvas.transform);

            var hint = UiKit.Text(canvas.transform, "Hint",
                "Klavye: WASD/Ok yön · Q/E dümen · Shift boost · Space fren · 1-8 uçak · R yeniden · T joystick/tilt",
                22, UiKit.TopCenter, new Vector2(0f, -24f), new Vector2(1400f, 40f), TextAlignmentOptions.Top);
            hint.color = new Color(1f, 1f, 1f, 0.6f);

            var next = UiKit.Button(canvas.transform, "NextAircraftButton", "SONRAKİ UÇAK", 28,
                new Color(0.08f, 0.1f, 0.14f, 0.7f), UiKit.TopRight, new Vector2(-40f, -30f), new Vector2(260f, 80f));
            UnityEventTools.AddPersistentListener(next.onClick, bootstrap.NextAircraft);
            UiKit.CreateEventSystem();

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
            Debug.Log($"[UcakOyunu] Uçuş test sahnesi hazır: {ScenePath}");
        }

        private static void CreateDecorativeRings(Transform env)
        {
            var ringMat = EditorAssetUtil.LitMaterial("M_Ring", new Color(1f, 0.45f, 0.08f), 0.5f, 0f,
                new Color(1f, 0.35f, 0.05f) * 1.6f);
            var rings = new GameObject("Rings").transform;
            rings.SetParent(env, false);
            for (int i = 0; i < 8; i++)
            {
                var ring = new GameObject($"Ring_{i + 1:00}");
                ring.transform.SetParent(rings, false);
                ring.transform.localPosition = new Vector3(Mathf.Sin(i * 0.9f) * 45f, 120f + Mathf.Sin(i * 0.6f) * 35f, 150f + i * 200f);
                ring.transform.localScale = Vector3.one * 22f;
                ring.AddComponent<MeshFilter>().sharedMesh = EditorAssetUtil.RingMeshAsset();
                ring.AddComponent<MeshRenderer>().sharedMaterial = ringMat;
                ring.isStatic = true;
            }
        }
    }
}
