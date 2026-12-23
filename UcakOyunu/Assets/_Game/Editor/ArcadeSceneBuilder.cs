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
    /// <summary>Arcade sahnesi: tüm halka parkurlarının oynandığı tek sahne (parkur GameConfig'ten gelir).</summary>
    public static class ArcadeSceneBuilder
    {
        public const string ScenePath = "Assets/_Game/Scenes/Arcade.unity";
        internal const float PillarClearance = 120f;
        /// <summary>Parkur hattının altında binalara bırakılan boşluk (m).</summary>
        internal const float CityClearance = 45f;

        [MenuItem("Tools/UcakOyunu/Sahneler/Arcade Sahnesini Kur")]
        public static void Build()
        {
            if (!FlightTestSceneBuilder.RequireTmp()) return;
            AircraftDataSetup.EnsureFolder("Assets/_Game/Scenes");

            var scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
            var config = AssetDatabase.LoadAssetAtPath<GameConfig>(MetaSetup.GameConfigPath);
            if (config == null)
            {
                Debug.LogError("[UcakOyunu] Önce '5. Ekonomi, Parkurlar ve GameConfig' çalıştırılmalı.");
                return;
            }

            SceneKit.SetupDaylight(Object.FindFirstObjectByType<Light>());
            SceneKit.SetupFlightCamera(Camera.main);
            SceneKit.CreateVolume();
            var segments = MetaSetup.AllCourseSegments(config);
            var city = CityBuilder.Create(CityBuilder.CapsFromSegments(segments, PillarClearance, CityClearance), 4242);
            SceneKit.AddMapEnvironment(MapSetup.KiyiId, city.transform.parent.gameObject);

            var cameraEffects = SceneKit.CreateFlightCameraRig();
            var player = new GameObject("PlayerInput").AddComponent<PlayerFlightInput>();

            var modeGo = new GameObject("ArcadeMode");
            var mode = modeGo.AddComponent<ArcadeMode>();
            var courseRoot = new GameObject("Course").transform;
            courseRoot.SetParent(modeGo.transform, false);

            var canvas = UiKit.CreateScreen("HUD");
            var flightHud = SceneKit.CreateFlightHud(canvas, false);
            var controls = new List<GameObject>(SceneKit.CreateFlightControls(canvas));
            var hud = CreateArcadeHud(canvas, controls);

            var settings = MenuPanels.CreateSettings(canvas, false);
            var pause = CreatePauseMenu(canvas, settings);
            settings.transform.SetAsLastSibling(); // duraklatma menüsünün üstünde açılsın
            var crash = CreateCrashPanel(canvas);
            var results = CreateResultsPanel(canvas);
            UiKit.CreateEventSystem();

            UiKit.Set(mode, ("playerInput", player), ("cameraEffects", cameraEffects), ("flightHud", flightHud),
                ("hud", hud), ("pauseMenu", pause), ("crashPanel", crash), ("resultsPanel", results), ("courseRoot", courseRoot));
            SetGateMaterials(mode);

            EditorSceneManager.SaveScene(scene, ScenePath);
            Debug.Log($"[UcakOyunu] Arcade sahnesi hazır: {ScenePath}");
        }

        // ---------------- Yarış ve Dogfight sahneleriyle ortak parçalar ----------------

        internal static void SetGateMaterials(CourseModeBase mode)
        {
            UiKit.Set(mode,
                ("gateUpcoming", GateMaterial("M_GateUpcoming", new Color(0.75f, 0.85f, 1f), new Color(0.3f, 0.45f, 0.7f) * 0.8f)),
                ("gateNext", GateMaterial("M_GateNext", new Color(1f, 0.5f, 0.1f), new Color(1f, 0.42f, 0.06f) * 3f)),
                ("gatePassed", GateMaterial("M_GatePassed", new Color(0.3f, 1f, 0.45f), new Color(0.2f, 1f, 0.35f) * 2.5f)),
                ("gateMissed", GateMaterial("M_GateMissed", new Color(1f, 0.25f, 0.2f), new Color(1f, 0.15f, 0.1f) * 2.5f)));
        }

        private static Material GateMaterial(string name, Color color, Color emission) =>
            EditorAssetUtil.LitMaterial(name, color, 0.6f, 0.1f, emission);

        internal static bool NearAnySegment(List<(Vector3 a, Vector3 b)> segments, float x, float z, float clearance)
        {
            var p = new Vector2(x, z);
            foreach (var (a, b) in segments)
            {
                var a2 = new Vector2(a.x, a.z);
                var b2 = new Vector2(b.x, b.z);
                var ab = b2 - a2;
                float t = ab.sqrMagnitude > 0f ? Mathf.Clamp01(Vector2.Dot(p - a2, ab) / ab.sqrMagnitude) : 0f;
                if (Vector2.Distance(p, a2 + ab * t) < clearance) return true;
            }
            return false;
        }

        // ---------------- HUD ----------------

        internal static ArcadeHud CreateArcadeHud(Transform canvas, List<GameObject> controls)
        {
            var time = UiKit.Text(canvas, "Time", "0:00.0", 64, UiKit.TopCenter, new Vector2(0f, -24f), new Vector2(420f, 80f), TextAlignmentOptions.Top);
            time.fontStyle = FontStyles.Bold;
            var gates = UiKit.Text(canvas, "Gates", "HALKA 0/0", 32, UiKit.TopCenter, new Vector2(0f, -104f), new Vector2(420f, 44f), TextAlignmentOptions.Top);
            var coins = UiKit.Text(canvas, "RunCoins", "+0", 50, UiKit.TopRight, new Vector2(-170f, -40f), new Vector2(300f, 70f), TextAlignmentOptions.TopRight);
            coins.color = UiKit.Gold;
            coins.fontStyle = FontStyles.Bold;

            var pause = UiKit.Button(canvas, "PauseButton", "II", 46, new Color(0.08f, 0.1f, 0.14f, 0.75f), UiKit.TopRight,
                new Vector2(-30f, -30f), new Vector2(110f, 110f));
            controls.Add(pause.gameObject);

            var countdown = UiKit.Text(canvas, "Countdown", "3", 200, UiKit.Center, new Vector2(0f, 80f), new Vector2(900f, 260f), TextAlignmentOptions.Center, UiKit.Center);
            countdown.fontStyle = FontStyles.Bold;
            var message = UiKit.Text(canvas, "Message", "HALKA!", 72, UiKit.Center, new Vector2(0f, 260f), new Vector2(1200f, 120f), TextAlignmentOptions.Center, UiKit.Center);
            message.fontStyle = FontStyles.Bold;
            var warning = UiKit.Text(canvas, "Warning", "PARKURA DÖN!", 56, UiKit.Center, new Vector2(0f, 160f), new Vector2(1200f, 90f), TextAlignmentOptions.Center, UiKit.Center);
            warning.color = new Color(1f, 0.35f, 0.3f);
            warning.fontStyle = FontStyles.Bold;

            var titlePanel = UiKit.Image(canvas, "TitlePanel", UiKit.Dark, UiKit.TopCenter, new Vector2(0f, -200f), new Vector2(1100f, 190f), UiKit.Rounded);
            var title = UiKit.Text(titlePanel.transform, "Title", "Parkur", 72, UiKit.TopCenter, new Vector2(0f, -18f), new Vector2(1050f, 90f), TextAlignmentOptions.Center);
            title.fontStyle = FontStyles.Bold;
            var subtitle = UiKit.Text(titlePanel.transform, "Subtitle", "", 32, UiKit.TopCenter, new Vector2(0f, -115f), new Vector2(1050f, 50f), TextAlignmentOptions.Center);
            subtitle.color = new Color(1f, 1f, 1f, 0.75f);

            var hintPanel = UiKit.Image(canvas, "HintPanel", UiKit.Dark, UiKit.BottomCenter, new Vector2(0f, 200f), new Vector2(980f, 124f), UiKit.Rounded);
            var hint = UiKit.Label(hintPanel.transform, "İpucu", 30);
            hint.fontStyle = FontStyles.Normal;
            hint.textWrappingMode = TextWrappingModes.Normal;

            var indicator = CreateGateIndicator(canvas);

            var hud = canvas.gameObject.AddComponent<ArcadeHud>();
            UiKit.Set(hud, ("timeText", time), ("gateText", gates), ("coinText", coins), ("countdownText", countdown),
                ("messageText", message), ("warningText", warning), ("hintText", hint), ("hintPanel", hintPanel.gameObject),
                ("titleText", title), ("subtitleText", subtitle), ("titlePanel", titlePanel.gameObject),
                ("indicator", indicator), ("pauseButton", pause));
            UiKit.SetArray(hud, "controls", controls.ToArray());
            return hud;
        }

        private static GateIndicator CreateGateIndicator(Transform canvas)
        {
            var rootRect = UiKit.Stretch(canvas, "GateIndicator");
            rootRect.SetAsFirstSibling(); // diğer HUD öğelerinin altında kalsın

            var marker = UiKit.Image(rootRect, "OnScreenMarker", new Color(0f, 0f, 0f, 0.45f), UiKit.Center, Vector2.zero,
                new Vector2(170f, 46f), UiKit.Rounded, UiKit.Center);
            marker.raycastTarget = false;
            var distance = UiKit.Label(marker.transform, "0 m", 28, UiKit.Gold);

            var edge = UiKit.Rect(rootRect, "EdgeArrow", UiKit.Center, Vector2.zero, new Vector2(120f, 120f), UiKit.Center);
            var arrow = UiKit.Image(edge, "Arrow", UiKit.Orange, UiKit.Center, new Vector2(0f, 0f), new Vector2(96f, 96f),
                EditorAssetUtil.ArrowSprite(), UiKit.Center);
            arrow.raycastTarget = false;
            var edgeDistance = UiKit.Text(edge, "Distance", "0 m", 26, UiKit.Center, new Vector2(0f, -72f), new Vector2(200f, 36f),
                TextAlignmentOptions.Center, UiKit.Center);
            edgeDistance.color = UiKit.Gold;

            var indicator = rootRect.gameObject.AddComponent<GateIndicator>();
            UiKit.Set(indicator, ("onScreenMarker", marker.rectTransform), ("edgeArrow", edge),
                ("edgeArrowGraphic", arrow.rectTransform), ("distanceText", distance), ("edgeDistanceText", edgeDistance));
            return indicator;
        }

        // ---------------- Paneller ----------------

        internal static PauseMenu CreatePauseMenu(Transform canvas, SettingsPanel settings)
        {
            var box = MenuPanels.Modal(canvas, "PauseMenu", new Vector2(640f, 720f), out var owner, out var root);
            MenuPanels.Title(box, "DURAKLATILDI");
            var resume = UiKit.Button(box, "ResumeButton", "DEVAM", 40, UiKit.Orange, UiKit.TopCenter, new Vector2(0f, -150f), new Vector2(480f, 110f));
            var restart = UiKit.Button(box, "RestartButton", "YENİDEN BAŞLA", 34, UiKit.Blue, UiKit.TopCenter, new Vector2(0f, -285f), new Vector2(480f, 110f));
            var settingsButton = UiKit.Button(box, "SettingsButton", "AYARLAR", 34, UiKit.Grey, UiKit.TopCenter, new Vector2(0f, -420f), new Vector2(480f, 110f));
            var hangar = UiKit.Button(box, "HangarButton", "HANGARA DÖN", 34, UiKit.Grey, UiKit.TopCenter, new Vector2(0f, -555f), new Vector2(480f, 110f));

            var menu = owner.AddComponent<PauseMenu>();
            UiKit.Set(menu, ("root", root), ("resumeButton", resume), ("restartButton", restart),
                ("settingsButton", settingsButton), ("hangarButton", hangar), ("settings", settings));
            return menu;
        }

        internal static CrashPanel CreateCrashPanel(Transform canvas)
        {
            var box = MenuPanels.Modal(canvas, "CrashPanel", new Vector2(1000f, 580f), out var owner, out var root);
            var title = MenuPanels.Title(box, "DÜŞTÜN!", 96f, -30f);
            title.color = new Color(1f, 0.35f, 0.3f);
            var info = UiKit.Text(box, "Info", "Halka 0/0", 32, UiKit.TopCenter, new Vector2(0f, -160f), new Vector2(900f, 90f), TextAlignmentOptions.Center);
            info.textWrappingMode = TextWrappingModes.Normal;

            // Dikey yığın: devam hakkı yoksa (düğme gizli) Tekrar/Bitir yukarı kayar, boşluk kalmaz.
            var stack = UiKit.Group(box, "Buttons", UiKit.TopCenter, new Vector2(0f, -260f), new Vector2(600f, 290f), true, 30f, TextAnchor.UpperCenter);
            var revive = UiKit.Button(stack, "ReviveButton", "DEVAM ET\n<size=60%>Kısa reklam izle</size>", 44, UiKit.Orange,
                UiKit.Center, Vector2.zero, new Vector2(560f, 140f));
            var row = UiKit.Group(stack, "Row", UiKit.Center, Vector2.zero, new Vector2(600f, 110f), false, 24f);
            var retry = UiKit.Button(row, "RetryButton", "TEKRAR", 34, UiKit.Blue, UiKit.Center, Vector2.zero, new Vector2(270f, 110f));
            var giveUp = UiKit.Button(row, "GiveUpButton", "BİTİR", 34, UiKit.Grey, UiKit.Center, Vector2.zero, new Vector2(270f, 110f));

            var panel = owner.AddComponent<CrashPanel>();
            UiKit.Set(panel, ("root", root), ("infoText", info), ("reviveButton", revive), ("retryButton", retry), ("giveUpButton", giveUp),
                ("box", box));
            return panel;
        }

        internal static ResultsPanel CreateResultsPanel(Transform canvas)
        {
            var box = MenuPanels.Modal(canvas, "ResultsPanel", new Vector2(1240f, 940f), out var owner, out var root);
            var title = MenuPanels.Title(box, "PARKUR TAMAMLANDI", 58f, -36f);
            var stars = MenuPanels.Stars(box, UiKit.TopCenter, new Vector2(0f, -200f), 140f, 170f);

            var time = UiKit.Text(box, "Time", "Süre 0:00.0", 34, UiKit.TopCenter, new Vector2(0f, -290f), new Vector2(1150f, 50f), TextAlignmentOptions.Center);
            var gates = UiKit.Text(box, "Gates", "Halka 0/0", 30, UiKit.TopCenter, new Vector2(0f, -342f), new Vector2(1150f, 44f), TextAlignmentOptions.Center);
            gates.color = new Color(1f, 1f, 1f, 0.7f);

            var breakdown = UiKit.Text(box, "CoinBreakdown", "", 32, UiKit.TopLeft, new Vector2(90f, -420f), new Vector2(560f, 180f), TextAlignmentOptions.TopLeft);
            var total = UiKit.Text(box, "TotalCoins", "+0 COIN", 58, UiKit.TopRight, new Vector2(-90f, -410f), new Vector2(520f, 80f), TextAlignmentOptions.TopRight);
            total.color = UiKit.Gold;
            total.fontStyle = FontStyles.Bold;
            var xp = UiKit.Text(box, "Xp", "+0 XP", 34, UiKit.TopRight, new Vector2(-90f, -495f), new Vector2(520f, 50f), TextAlignmentOptions.TopRight);
            var levelText = UiKit.Text(box, "Level", "SEVİYE 1", 28, UiKit.TopRight, new Vector2(-90f, -552f), new Vector2(520f, 40f), TextAlignmentOptions.TopRight);
            var levelFill = UiKit.Bar(box, "LevelBar", UiKit.TopRight, new Vector2(-90f, -600f), new Vector2(520f, 22f),
                new Color(0f, 0f, 0f, 0.45f), new Color(0.45f, 0.85f, 1f));

            var banner = UiKit.Image(box, "LevelUpBanner", UiKit.Orange, UiKit.TopCenter, new Vector2(0f, -645f), new Vector2(1080f, 120f), UiKit.Rounded);
            var bannerText = UiKit.Label(banner.transform, "SEVİYE 2!", 30);
            bannerText.textWrappingMode = TextWrappingModes.Normal;

            // Yatay sıra: x2 / Sonraki gizlendiğinde kalan düğmeler ortalanır.
            var row = UiKit.Group(box, "Buttons", UiKit.BottomCenter, new Vector2(0f, 40f), new Vector2(1180f, 120f), false, 24f);
            var doubleButton = UiKit.Button(row, "DoubleButton", "x2 COIN", 34, UiKit.Purple, UiKit.Center, Vector2.zero, new Vector2(320f, 120f), out var doubleLabel);
            var retry = UiKit.Button(row, "RetryButton", "TEKRAR", 34, UiKit.Blue, UiKit.Center, Vector2.zero, new Vector2(230f, 120f));
            var next = UiKit.Button(row, "NextButton", "SONRAKİ BÖLÜM", 30, UiKit.Orange, UiKit.Center, Vector2.zero, new Vector2(320f, 120f), out var nextLabel);
            var hangar = UiKit.Button(row, "HangarButton", "HANGAR", 34, UiKit.Grey, UiKit.Center, Vector2.zero, new Vector2(230f, 120f));

            var panel = owner.AddComponent<ResultsPanel>();
            UiKit.Set(panel, ("root", root), ("titleText", title), ("timeText", time), ("gatesText", gates),
                ("coinBreakdownText", breakdown), ("totalCoinsText", total), ("xpText", xp), ("levelFill", levelFill),
                ("levelText", levelText), ("levelUpBanner", banner.gameObject), ("levelUpText", bannerText),
                ("doubleButton", doubleButton), ("doubleLabel", doubleLabel), ("retryButton", retry), ("nextButton", next),
                ("nextLabel", nextLabel), ("hangarButton", hangar));
            UiKit.SetArray(panel, "stars", stars);
            return panel;
        }
    }
}
