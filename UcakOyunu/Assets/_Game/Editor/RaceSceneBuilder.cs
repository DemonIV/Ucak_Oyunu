using System.Collections.Generic;
using TMPro;
using UcakOyunu.Flight;
using UcakOyunu.Meta;
using UcakOyunu.Modes;
using UcakOyunu.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

namespace UcakOyunu.EditorTools
{
    /// <summary>Hava yarışı sahnesi: tüm yarışların oynandığı tek sahne (yarış GameConfig'ten gelir).</summary>
    public static class RaceSceneBuilder
    {
        public const string ScenePath = "Assets/_Game/Scenes/Race.unity";
        private const int MaxRivals = 5;

        [MenuItem("Tools/UcakOyunu/Sahneler/Yarış Sahnesini Kur")]
        public static void Build()
        {
            if (!FlightTestSceneBuilder.RequireTmp()) return;
            AircraftDataSetup.EnsureFolder("Assets/_Game/Scenes");

            var scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
            var config = AssetDatabase.LoadAssetAtPath<GameConfig>(MetaSetup.GameConfigPath);
            if (config == null || config.raceCourses.Count == 0)
            {
                Debug.LogError("[UcakOyunu] Önce '5. Ekonomi, Parkurlar ve GameConfig' çalıştırılmalı.");
                return;
            }

            SceneKit.SetupDaylight(Object.FindFirstObjectByType<Light>());
            SceneKit.SetupFlightCamera(Camera.main);
            SceneKit.CreateVolume();
            var segments = RaceSetup.AllSegments(config);
            var city = CityBuilder.Create(CityBuilder.CapsFromSegments(segments, ArcadeSceneBuilder.PillarClearance, ArcadeSceneBuilder.CityClearance), 7373);
            SceneKit.AddMapEnvironment(MapSetup.KiyiId, city.transform.parent.gameObject);

            var cameraEffects = SceneKit.CreateFlightCameraRig();
            var player = new GameObject("PlayerInput").AddComponent<PlayerFlightInput>();

            var modeGo = new GameObject("RaceMode");
            var mode = modeGo.AddComponent<RaceMode>();
            var courseRoot = new GameObject("Course").transform;
            courseRoot.SetParent(modeGo.transform, false);

            var canvas = UiKit.CreateScreen("HUD");
            var flightHud = SceneKit.CreateFlightHud(canvas, false);
            var controls = new List<GameObject>(SceneKit.CreateFlightControls(canvas));
            var hud = ArcadeSceneBuilder.CreateArcadeHud(canvas, controls);
            var raceHud = CreateRaceHud(canvas);

            var settings = MenuPanels.CreateSettings(canvas, false);
            var pause = ArcadeSceneBuilder.CreatePauseMenu(canvas, settings);
            settings.transform.SetAsLastSibling(); // duraklatma menüsünün üstünde açılsın
            var results = ArcadeSceneBuilder.CreateResultsPanel(canvas);
            UiKit.CreateEventSystem();

            UiKit.Set(mode, ("playerInput", player), ("cameraEffects", cameraEffects), ("flightHud", flightHud),
                ("hud", hud), ("raceHud", raceHud), ("pauseMenu", pause), ("resultsPanel", results), ("courseRoot", courseRoot));
            UiKit.SetFloat(mode, "lostTimeout", 3f); // yarışta beklemek pahalı
            ArcadeSceneBuilder.SetGateMaterials(mode);

            EditorSceneManager.SaveScene(scene, ScenePath);
            Debug.Log($"[UcakOyunu] Yarış sahnesi hazır: {ScenePath}");
        }

        private static RaceHud CreateRaceHud(Transform canvas)
        {
            var tagRoot = UiKit.Stretch(canvas, "RivalTags");
            tagRoot.SetAsFirstSibling(); // diğer HUD öğelerinin altında kalsın
            var tags = new Object[MaxRivals];
            for (int i = 0; i < MaxRivals; i++)
            {
                var tag = UiKit.Image(tagRoot, $"Tag_{i + 1}", new Color(0f, 0f, 0f, 0.5f), UiKit.Center, Vector2.zero,
                    new Vector2(160f, 40f), UiKit.Rounded, UiKit.Center);
                tag.raycastTarget = false;
                UiKit.Label(tag.transform, "Rakip", 25);
                tags[i] = tag.rectTransform;
            }

            var root = UiKit.Stretch(canvas, "RaceInfo");
            var position = UiKit.Text(root, "Position", "1/4", 110, UiKit.TopRight, new Vector2(-170f, -18f), new Vector2(360f, 120f),
                TextAlignmentOptions.TopRight);
            position.fontStyle = FontStyles.Bold;
            // Sıralama paneli yarışçı sayısına göre uzar.
            var panel = UiKit.Image(root, "StandingsPanel", new Color(0.06f, 0.08f, 0.12f, 0.6f), UiKit.TopRight,
                new Vector2(-30f, -160f), new Vector2(250f, 100f), UiKit.Rounded);
            panel.raycastTarget = false;
            var layout = panel.gameObject.AddComponent<VerticalLayoutGroup>();
            layout.padding = new RectOffset(18, 18, 12, 12);
            // AddComponent editörde bunları kapalı başlatır; açık olmazsa panel metne göre uzamaz.
            layout.childControlWidth = layout.childControlHeight = true;
            layout.childForceExpandHeight = false;
            panel.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            var standings = UiKit.Text(panel.transform, "Standings", "", 30, UiKit.TopLeft, Vector2.zero, new Vector2(214f, 80f),
                TextAlignmentOptions.TopLeft);

            var raceHud = canvas.gameObject.AddComponent<RaceHud>();
            UiKit.Set(raceHud, ("root", root.gameObject), ("positionText", position), ("standingsText", standings), ("tagRoot", tagRoot));
            UiKit.SetArray(raceHud, "tags", tags);
            return raceHud;
        }
    }
}
