using TMPro;
using UcakOyunu.Core;
using UcakOyunu.Data;
using UcakOyunu.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

namespace UcakOyunu.EditorTools
{
    /// <summary>Hangar (ana menü + garaj + harita ve bölüm seçimi) ve Boot sahnelerini kurar.</summary>
    public static class HangarSceneBuilder
    {
        public const string HangarPath = "Assets/_Game/Scenes/Hangar.unity";
        public const string BootPath = "Assets/_Game/Scenes/Boot.unity";

        private static readonly StatType[] StatOrder =
            { StatType.Speed, StatType.Acceleration, StatType.Maneuver, StatType.Durability, StatType.Firepower };

        [MenuItem("Tools/UcakOyunu/Sahneler/Hangar Sahnesini Kur")]
        public static void Build()
        {
            if (!FlightTestSceneBuilder.RequireTmp()) return;
            AircraftDataSetup.EnsureFolder("Assets/_Game/Scenes");
            var scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);

            var turntable = CreateStage(Camera.main, Object.FindFirstObjectByType<Light>());
            SceneKit.CreateVolume();

            var canvas = UiKit.CreateScreen("HangarUI");
            var screen = canvas.gameObject.AddComponent<HangarScreen>();

            // Arka planda sürükleme alanı (diğer UI'ların altında)
            var drag = UiKit.Stretch(canvas, "DragArea");
            drag.gameObject.AddComponent<Image>().color = new Color(0f, 0f, 0f, 0f);
            UiKit.Set(drag.gameObject.AddComponent<TurntableDragArea>(), "turntable", turntable);

            CreateTopBar(canvas, screen);
            CreateAircraftPanel(canvas, screen);
            CreateCarouselAndPlay(canvas, screen);
            var settings = MenuPanels.CreateSettings(canvas, true);
            CreateMapPanel(canvas, screen);
            CreateCoursePanel(canvas, screen); // açılınca harita paneli gizlenir; geri tuşu harita seçimine döner
            settings.transform.SetAsLastSibling();
            CreateToast(canvas, screen);
            UiKit.CreateEventSystem();

            UiKit.Set(screen, ("turntable", turntable), ("settings", settings));

            EditorSceneManager.SaveScene(scene, HangarPath);
            Debug.Log($"[UcakOyunu] Hangar sahnesi hazır: {HangarPath}");
        }

        [MenuItem("Tools/UcakOyunu/Sahneler/Boot Sahnesini Kur")]
        public static void BuildBoot()
        {
            if (!FlightTestSceneBuilder.RequireTmp()) return;
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            var cameraGo = new GameObject("Main Camera") { tag = "MainCamera" };
            var camera = cameraGo.AddComponent<Camera>();
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(0.03f, 0.04f, 0.06f);

            var canvas = UiKit.CreateCanvas("BootUI").transform;
            var title = UiKit.Text(canvas, "Title", "UÇAK OYUNU", 140, UiKit.Center, new Vector2(0f, 60f), new Vector2(1600f, 180f),
                TextAlignmentOptions.Center, UiKit.Center);
            title.color = UiKit.Orange;
            title.fontStyle = FontStyles.Bold;
            var loading = UiKit.Text(canvas, "Loading", "Yükleniyor...", 34, UiKit.Center, new Vector2(0f, -80f), new Vector2(800f, 50f),
                TextAlignmentOptions.Center, UiKit.Center);
            loading.color = new Color(1f, 1f, 1f, 0.6f);

            new GameObject("BootLoader").AddComponent<BootLoader>();
            EditorSceneManager.SaveScene(scene, BootPath);
            Debug.Log($"[UcakOyunu] Boot sahnesi hazır: {BootPath}");
        }

        // ---------------- 3B sahne ----------------

        private static HangarTurntable CreateStage(Camera camera, Light sun)
        {
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(0.04f, 0.05f, 0.08f);
            camera.fieldOfView = 40f;
            camera.transform.position = new Vector3(0f, 4.6f, -22f);
            camera.transform.rotation = Quaternion.LookRotation(new Vector3(-3.4f, 1.6f, 0f) - camera.transform.position);
            camera.GetUniversalAdditionalCameraData().renderPostProcessing = true;

            RenderSettings.fog = false;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.28f, 0.31f, 0.4f);
            RenderSettings.ambientEquatorColor = new Color(0.16f, 0.17f, 0.22f);
            RenderSettings.ambientGroundColor = new Color(0.05f, 0.05f, 0.06f);

            // Gökyüzü yansıması parlak zemini griye boyuyordu; hangar kapalı bir mekân.
            RenderSettings.reflectionIntensity = 0.25f;

            if (sun != null)
            {
                // Kamera tarafından (önden-soldan) aydınlat: uçağın görünen yüzü ışık alsın.
                sun.transform.rotation = Quaternion.Euler(42f, -25f, 0f);
                sun.color = new Color(0.9f, 0.93f, 1f);
                sun.intensity = 1.1f;
                sun.shadows = LightShadows.Soft;
            }

            var stage = new GameObject("Stage").transform;
            var floorMat = EditorAssetUtil.LitMaterial("M_HangarFloor", new Color(0.07f, 0.08f, 0.1f), 0.4f, 0.2f);
            var platformMat = EditorAssetUtil.LitMaterial("M_HangarPlatform", new Color(0.2f, 0.22f, 0.26f), 0.65f, 0.6f);
            var wallMat = EditorAssetUtil.LitMaterial("M_HangarWall", new Color(0.06f, 0.07f, 0.09f), 0.3f);
            var glowMat = EditorAssetUtil.LitMaterial("M_HangarGlow", new Color(1f, 0.55f, 0.15f), 0.5f, 0f, new Color(1f, 0.45f, 0.08f) * 2.2f);
            // Koyu taban renk + ölçülü emisyon: ışıkla patlayıp beyaza dönmesin, bloom'da hafif parlasın.
            var stripMat = EditorAssetUtil.LitMaterial("M_HangarStrip", new Color(0.08f, 0.1f, 0.14f), 0.5f, 0f, new Color(0.3f, 0.45f, 0.85f) * 0.9f);

            var floor = GameObject.CreatePrimitive(PrimitiveType.Plane);
            floor.name = "Floor";
            floor.transform.SetParent(stage, false);
            floor.transform.localScale = new Vector3(10f, 1f, 10f);
            floor.GetComponent<MeshRenderer>().sharedMaterial = floorMat;

            EditorAssetUtil.VisualPrimitive(PrimitiveType.Cylinder, "Platform", stage, new Vector3(0f, 0.12f, 0f),
                new Vector3(12f, 0.12f, 12f), platformMat);
            var ring = new GameObject("PlatformGlow");
            ring.transform.SetParent(stage, false);
            ring.transform.localPosition = new Vector3(0f, 0.26f, 0f);
            ring.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            ring.transform.localScale = new Vector3(6.05f, 6.05f, 0.6f);
            ring.AddComponent<MeshFilter>().sharedMesh = EditorAssetUtil.RingMeshAsset();
            ring.AddComponent<MeshRenderer>().sharedMaterial = glowMat;

            EditorAssetUtil.VisualPrimitive(PrimitiveType.Cube, "BackWall", stage, new Vector3(0f, 15f, 30f), new Vector3(90f, 30f, 1f), wallMat);
            // Arka duvarda dikey ışık panelleri (yatay ince şeritler geniş ekranda kırık çizgi gibi görünüyordu).
            float[] stripX = { -30f, -19f, -8f, 8f, 19f, 30f };
            for (int i = 0; i < stripX.Length; i++)
                EditorAssetUtil.VisualPrimitive(PrimitiveType.Cube, $"LightPanel_{i}", stage, new Vector3(stripX[i], 8f, 29.3f),
                    new Vector3(0.6f, 11f, 0.3f), stripMat);
            EditorAssetUtil.VisualPrimitive(PrimitiveType.Cube, "BaseLight", stage, new Vector3(0f, 0.6f, 29.3f),
                new Vector3(80f, 0.5f, 0.3f), stripMat);
            EditorAssetUtil.VisualPrimitive(PrimitiveType.Cube, "LeftWall", stage, new Vector3(-34f, 15f, 5f), new Vector3(1f, 30f, 60f), wallMat);
            EditorAssetUtil.VisualPrimitive(PrimitiveType.Cube, "RightWall", stage, new Vector3(34f, 15f, 5f), new Vector3(1f, 30f, 60f), wallMat);

            var spot = new GameObject("KeySpot").AddComponent<Light>();
            spot.type = LightType.Spot;
            spot.transform.SetParent(stage, false);
            spot.transform.position = new Vector3(-2f, 14f, -6f);
            spot.transform.rotation = Quaternion.LookRotation(new Vector3(0f, 1.5f, 0f) - spot.transform.position);
            spot.spotAngle = 55f;
            spot.range = 40f;
            spot.intensity = 160f; // URP'de ters kare sönüm: ~14 m'de anlamlı ışık için yüksek değer gerekir
            spot.color = new Color(1f, 0.96f, 0.9f);
            spot.shadows = LightShadows.Soft;

            var rim = new GameObject("RimLight").AddComponent<Light>();
            rim.type = LightType.Point;
            rim.transform.SetParent(stage, false);
            rim.transform.position = new Vector3(3f, 5f, 9f);
            rim.range = 22f;
            rim.intensity = 45f;
            rim.color = new Color(0.4f, 0.6f, 1f);

            var turntableGo = new GameObject("Turntable");
            turntableGo.transform.SetParent(stage, false);
            var pivot = new GameObject("Pivot").transform;
            pivot.SetParent(turntableGo.transform, false);
            pivot.localPosition = new Vector3(0f, 2.3f, 0f);
            pivot.localRotation = Quaternion.Euler(0f, 210f, 0f);
            var turntable = turntableGo.AddComponent<HangarTurntable>();
            UiKit.Set(turntable, "pivot", pivot);
            return turntable;
        }

        // ---------------- Arayüz ----------------

        private static void CreateTopBar(Transform canvas, HangarScreen screen)
        {
            var levelBox = UiKit.Image(canvas, "LevelBox", UiKit.Dark, UiKit.TopLeft, new Vector2(30f, -24f), new Vector2(440f, 100f), UiKit.Rounded);
            var level = UiKit.Text(levelBox.transform, "Level", "SEVİYE 1", 34, UiKit.TopLeft, new Vector2(24f, -12f), new Vector2(220f, 44f), TextAlignmentOptions.TopLeft);
            level.fontStyle = FontStyles.Bold;
            var xp = UiKit.Text(levelBox.transform, "Xp", "0/100 XP", 24, UiKit.TopRight, new Vector2(-24f, -18f), new Vector2(180f, 36f), TextAlignmentOptions.TopRight);
            xp.color = new Color(1f, 1f, 1f, 0.7f);
            var fill = UiKit.Bar(levelBox.transform, "XpBar", UiKit.BottomLeft, new Vector2(24f, 18f), new Vector2(392f, 20f),
                new Color(0f, 0f, 0f, 0.5f), new Color(0.45f, 0.85f, 1f));

            var goalBox = UiKit.Image(canvas, "GoalBox", new Color(0.03f, 0.04f, 0.07f, 0.78f), UiKit.TopCenter, new Vector2(0f, -38f),
                new Vector2(640f, 60f), UiKit.Rounded);
            goalBox.raycastTarget = false;
            var goal = UiKit.Text(goalBox.transform, "Goal", "", 28, UiKit.Center, Vector2.zero, new Vector2(620f, 50f), TextAlignmentOptions.Center);
            goal.color = new Color(1f, 0.88f, 0.55f);
            goal.textWrappingMode = TextWrappingModes.NoWrap;
            goal.enableAutoSizing = true;
            goal.fontSizeMin = 18f;
            goal.fontSizeMax = 28f;

            var coinBox = UiKit.Image(canvas, "CoinBox", UiKit.Dark, UiKit.TopRight, new Vector2(-170f, -24f), new Vector2(360f, 100f), UiKit.Rounded);
            UiKit.Image(coinBox.transform, "CoinIcon", UiKit.Gold, UiKit.MiddleLeft, new Vector2(22f, 0f), new Vector2(60f, 60f), UiKit.Knob, new Vector2(0f, 0.5f));
            var coins = UiKit.Text(coinBox.transform, "Coins", "0", 46, UiKit.TopRight, new Vector2(-24f, -20f), new Vector2(250f, 60f), TextAlignmentOptions.TopRight);
            coins.fontStyle = FontStyles.Bold;

            var settingsButton = UiKit.Button(canvas, "SettingsButton", "≡", 64, UiKit.Dark, UiKit.TopRight, new Vector2(-30f, -24f), new Vector2(120f, 100f));

            UiKit.Set(screen, ("levelText", level), ("xpText", xp), ("levelFill", fill), ("goalText", goal), ("goalBox", goalBox.gameObject),
                ("coinsText", coins), ("settingsButton", settingsButton));
        }

        private static void CreateAircraftPanel(Transform canvas, HangarScreen screen)
        {
            var panel = UiKit.Image(canvas, "AircraftPanel", new Color(0.06f, 0.08f, 0.12f, 0.82f), UiKit.TopLeft,
                new Vector2(30f, -145f), new Vector2(700f, 905f), UiKit.Rounded).transform;

            var name = UiKit.Text(panel, "Name", "SERÇE", 64, UiKit.TopLeft, new Vector2(40f, -26f), new Vector2(620f, 80f), TextAlignmentOptions.TopLeft);
            name.fontStyle = FontStyles.Bold;
            var era = UiKit.Text(panel, "Era", "PERVANELİ", 28, UiKit.TopLeft, new Vector2(42f, -108f), new Vector2(400f, 40f), TextAlignmentOptions.TopLeft);
            era.color = UiKit.Orange;
            var badge = UiKit.Image(panel, "PremiumBadge", UiKit.Purple, UiKit.TopRight, new Vector2(-40f, -104f), new Vector2(200f, 46f), UiKit.Rounded);
            UiKit.Label(badge.transform, "PREMIUM", 24);
            var description = UiKit.Text(panel, "Description", "", 26, UiKit.TopLeft, new Vector2(42f, -158f), new Vector2(620f, 84f), TextAlignmentOptions.TopLeft);
            description.textWrappingMode = TextWrappingModes.Normal;
            description.color = new Color(1f, 1f, 1f, 0.78f);

            var rows = new StatRowView[StatOrder.Length];
            for (int i = 0; i < StatOrder.Length; i++)
                rows[i] = CreateStatRow(panel, StatOrder[i], new Vector2(40f, -262f - i * 102f));

            var action = UiKit.Button(panel, "ActionButton", "SEÇ", 40, UiKit.Blue, UiKit.BottomCenter, new Vector2(0f, 34f),
                new Vector2(620f, 116f), out var actionLabel);

            UiKit.Set(screen, ("aircraftNameText", name), ("eraText", era), ("premiumBadge", badge.gameObject),
                ("descriptionText", description), ("actionButton", action), ("actionImage", action.GetComponent<Image>()),
                ("actionLabel", actionLabel));
            UiKit.SetArray(screen, "statRows", rows);
        }

        private static StatRowView CreateStatRow(Transform panel, StatType stat, Vector2 position)
        {
            var row = UiKit.Rect(panel, $"Stat_{stat}", UiKit.TopLeft, position, new Vector2(620f, 92f));
            var name = UiKit.Text(row, "Name", "", 26, UiKit.TopLeft, new Vector2(0f, -4f), new Vector2(250f, 34f), TextAlignmentOptions.TopLeft);
            name.fontStyle = FontStyles.Bold;
            var pips = UiKit.Text(row, "Level", "○○○○○", 22, UiKit.TopLeft, new Vector2(250f, -8f), new Vector2(140f, 30f), TextAlignmentOptions.TopLeft);
            pips.color = UiKit.Gold;
            var value = UiKit.Text(row, "Value", "0", 28, UiKit.TopLeft, new Vector2(330f, -2f), new Vector2(110f, 36f), TextAlignmentOptions.TopRight);

            var barBg = UiKit.Image(row, "Bar", new Color(0f, 0f, 0f, 0.5f), UiKit.TopLeft, new Vector2(0f, -46f), new Vector2(440f, 24f), UiKit.Rounded);
            var upgradeFill = FilledImage(barBg.transform, "UpgradeFill", new Color(0.45f, 1f, 0.55f), new Vector2(440f, 24f));
            var baseFill = FilledImage(barBg.transform, "BaseFill", new Color(0.55f, 0.8f, 1f), new Vector2(440f, 24f));

            var button = UiKit.Button(row, "UpgradeButton", "", 1, new Color(0.18f, 0.24f, 0.34f, 1f), UiKit.TopRight,
                new Vector2(0f, -2f), new Vector2(160f, 80f));
            Object.DestroyImmediate(button.transform.Find("Label").gameObject);
            var caption = UiKit.Text(button.transform, "Caption", "YÜKSELT", 18, UiKit.TopCenter, new Vector2(0f, -8f), new Vector2(150f, 26f), TextAlignmentOptions.Center);
            caption.color = new Color(1f, 1f, 1f, 0.7f);
            var cost = UiKit.Text(button.transform, "Cost", "0", 30, UiKit.BottomCenter, new Vector2(0f, 8f), new Vector2(150f, 40f), TextAlignmentOptions.Center);
            cost.fontStyle = FontStyles.Bold;

            var view = row.gameObject.AddComponent<StatRowView>();
            UiKit.SetEnum(view, "stat", (int)stat);
            UiKit.Set(view, ("nameText", name), ("baseFill", baseFill), ("upgradeFill", upgradeFill), ("valueText", value),
                ("levelText", pips), ("upgradeButton", button), ("costText", cost));
            return view;
        }

        private static Image FilledImage(Transform parent, string name, Color color, Vector2 size)
        {
            var image = UiKit.Image(parent, name, color, UiKit.MiddleLeft, Vector2.zero, size, EditorAssetUtil.WhiteSprite(), UiKit.MiddleLeft);
            image.type = Image.Type.Filled;
            image.fillMethod = Image.FillMethod.Horizontal;
            image.fillOrigin = 0;
            image.fillAmount = 0.5f;
            image.raycastTarget = false;
            return image;
        }

        private static void CreateCarouselAndPlay(Transform canvas, HangarScreen screen)
        {
            // Ekran merkezine göre: geniş ekranlarda (Expand) uçağın ekrandaki yeri de merkeze göre sabit kalır.
            var prev = UiKit.Button(canvas, "PreviousButton", "◄", 48, UiKit.Dark, UiKit.Center, new Vector2(-120f, 0f), new Vector2(110f, 130f), UiKit.Center);
            var next = UiKit.Button(canvas, "NextButton", "►", 48, UiKit.Dark, UiKit.Center, new Vector2(730f, 0f), new Vector2(110f, 130f), UiKit.Center);
            var page = UiKit.Text(canvas, "Page", "1/8", 30, UiKit.Center, new Vector2(305f, -290f), new Vector2(200f, 44f),
                TextAlignmentOptions.Center, UiKit.Center);
            page.color = new Color(1f, 1f, 1f, 0.6f);

            var play = UiKit.Button(canvas, "PlayButton", "", 1, UiKit.Orange, UiKit.BottomRight, new Vector2(-30f, 30f), new Vector2(440f, 150f));
            Object.DestroyImmediate(play.transform.Find("Label").gameObject);
            var playLabel = UiKit.Text(play.transform, "Title", "UÇ", 70, UiKit.TopCenter, new Vector2(0f, -10f), new Vector2(420f, 90f), TextAlignmentOptions.Center);
            playLabel.fontStyle = FontStyles.Bold;
            var playSub = UiKit.Text(play.transform, "Sub", "Serçe ile", 26, UiKit.BottomCenter, new Vector2(0f, 14f), new Vector2(420f, 36f), TextAlignmentOptions.Center);
            playSub.color = new Color(1f, 1f, 1f, 0.85f);

            var free = UiKit.Button(canvas, "FreeCoinsButton", "+100 COIN", 32, UiKit.Purple, UiKit.BottomRight, new Vector2(-30f, 200f),
                new Vector2(320f, 110f), out var freeLabel);

            UiKit.Set(screen, ("previousButton", prev), ("nextButton", next), ("pageText", page), ("playButton", play),
                ("playSubLabel", playSub), ("freeCoinsButton", free), ("freeCoinsLabel", freeLabel));
        }

        private static void CreateCoursePanel(Transform canvas, HangarScreen screen)
        {
            var panel = UiKit.Stretch(canvas, "CoursePanel");
            UiKit.Backdrop(panel, "Backdrop", new Color(0.03f, 0.04f, 0.07f, 0.94f));

            var back = UiKit.Button(panel, "BackButton", "◄", 48, UiKit.Grey, UiKit.TopLeft, new Vector2(30f, -30f), new Vector2(130f, 100f));
            var title = UiKit.Text(panel, "Title", "BÖLÜM SEÇ", 56, UiKit.TopLeft, new Vector2(190f, -44f), new Vector2(800f, 70f), TextAlignmentOptions.TopLeft);
            title.fontStyle = FontStyles.Bold;
            var mapInfo = UiKit.Text(panel, "MapInfo", "", 34, UiKit.TopRight, new Vector2(-40f, -54f), new Vector2(1000f, 56f), TextAlignmentOptions.TopRight);
            mapInfo.color = UiKit.Gold;
            mapInfo.fontStyle = FontStyles.Bold;
            UiKit.Set(screen, "courseMapText", mapInfo);

            string[] tabNames = { "ARCADE", "HAVA YARIŞI", "DOGFIGHT", "SERBEST UÇUŞ" };
            var tabs = new Button[4];
            var tabLabels = new TextMeshProUGUI[4];
            for (int i = 0; i < 4; i++)
                tabs[i] = UiKit.Button(panel, $"Tab_{i}", tabNames[i], 30, UiKit.Grey, UiKit.TopCenter,
                    new Vector2(-630f + i * 420f, -160f), new Vector2(400f, 110f), out tabLabels[i]);

            var grid = UiKit.Stretch(panel, "CourseGrid");
            var tutorialCard = CreateCourseCard(grid, "Card_Tutorial", new Vector2(-580f, 0f));
            var cards = new CourseCardView[5];
            Vector2[] positions =
            {
                new Vector2(0f, 0f), new Vector2(580f, 0f),
                new Vector2(-580f, -270f), new Vector2(0f, -270f), new Vector2(580f, -270f)
            };
            for (int i = 0; i < cards.Length; i++) cards[i] = CreateCourseCard(grid, $"Card_{i + 1}", positions[i]);

            var info = UiKit.Text(panel, "Info", "", 28, UiKit.BottomCenter, new Vector2(0f, 40f), new Vector2(1600f, 44f), TextAlignmentOptions.Center);
            info.color = new Color(1f, 1f, 1f, 0.7f);

            UiKit.Set(screen, ("coursePanel", panel.gameObject), ("courseBackButton", back), ("courseGrid", grid.gameObject),
                ("modeInfoText", info), ("tutorialCard", tutorialCard));
            UiKit.SetArray(screen, "modeTabs", tabs);
            UiKit.SetArray(screen, "modeTabLabels", tabLabels);
            UiKit.SetArray(screen, "courseCards", cards);
        }

        // ---------------- Harita seçimi ----------------

        private static void CreateMapPanel(Transform canvas, HangarScreen screen)
        {
            var panel = UiKit.Stretch(canvas, "MapPanel");
            UiKit.Backdrop(panel, "Backdrop", new Color(0.03f, 0.04f, 0.07f, 0.94f));

            var back = UiKit.Button(panel, "BackButton", "◄", 48, UiKit.Grey, UiKit.TopLeft, new Vector2(30f, -30f), new Vector2(130f, 100f));
            var title = UiKit.Text(panel, "Title", "HARİTA SEÇ", 56, UiKit.TopLeft, new Vector2(190f, -44f), new Vector2(800f, 70f), TextAlignmentOptions.TopLeft);
            title.fontStyle = FontStyles.Bold;
            var subtitle = UiKit.Text(panel, "Subtitle", "Haritayı seç, altından gündüz ya da gece uçuşunu belirle.", 30, UiKit.TopLeft,
                new Vector2(190f, -118f), new Vector2(1400f, 44f), TextAlignmentOptions.TopLeft);
            subtitle.color = new Color(1f, 1f, 1f, 0.6f);

            var cards = new MapCardView[3];
            for (int i = 0; i < cards.Length; i++) cards[i] = CreateMapCard(panel, $"Map_{i}", new Vector2(-600f + i * 600f, 60f));

            var hint = UiKit.Text(panel, "Hint", "", 28, UiKit.BottomLeft, new Vector2(60f, 70f), new Vector2(1300f, 44f), TextAlignmentOptions.Left);
            hint.color = new Color(1f, 1f, 1f, 0.7f);
            hint.enableAutoSizing = true;
            hint.fontSizeMin = 20f;
            hint.fontSizeMax = 28f;
            var next = UiKit.Button(panel, "ContinueButton", "BÖLÜMLER  ►", 40, UiKit.Orange, UiKit.BottomRight, new Vector2(-40f, 36f), new Vector2(420f, 110f));

            UiKit.Set(screen, ("mapPanel", panel.gameObject), ("mapBackButton", back), ("mapContinueButton", next), ("mapHintText", hint));
            UiKit.SetArray(screen, "mapCards", cards);
        }

        private static MapCardView CreateMapCard(Transform parent, string name, Vector2 position)
        {
            var frame = UiKit.Image(parent, name, new Color(0.12f, 0.16f, 0.22f, 0.95f), UiKit.Center, position, new Vector2(572f, 492f), UiKit.Rounded, UiKit.Center);
            var button = frame.gameObject.AddComponent<Button>();
            var card = UiKit.Image(frame.transform, "Card", UiKit.Panel, UiKit.Center, Vector2.zero, new Vector2(552f, 472f), UiKit.Rounded, UiKit.Center);
            card.raycastTarget = false;
            var preview = UiKit.Image(card.transform, "Preview", Color.white, UiKit.TopCenter, new Vector2(0f, -10f), new Vector2(532f, 300f), null, UiKit.TopCenter);
            preview.raycastTarget = false;
            var shade = UiKit.Image(preview.transform, "Shade", new Color(0f, 0f, 0f, 0f), UiKit.Center, Vector2.zero, new Vector2(532f, 300f), null, UiKit.Center);
            shade.raycastTarget = false;

            var title = UiKit.Text(card.transform, "Name", "HARİTA", 40, UiKit.TopLeft, new Vector2(22f, -322f), new Vector2(508f, 54f), TextAlignmentOptions.TopLeft);
            title.fontStyle = FontStyles.Bold;
            title.enableAutoSizing = true;
            title.fontSizeMin = 28f;
            title.fontSizeMax = 40f;
            var info = UiKit.Text(card.transform, "Info", "", 26, UiKit.TopLeft, new Vector2(22f, -382f), new Vector2(508f, 76f), TextAlignmentOptions.TopLeft);
            info.color = new Color(1f, 1f, 1f, 0.75f);
            info.textWrappingMode = TextWrappingModes.Normal;

            var lockBadge = UiKit.Image(card.transform, "Lock", new Color(0f, 0f, 0f, 0.72f), UiKit.TopCenter, new Vector2(0f, -105f), new Vector2(300f, 110f), UiKit.Rounded, UiKit.TopCenter);
            lockBadge.raycastTarget = false;
            var lockTitle = UiKit.Text(lockBadge.transform, "Title", "KİLİTLİ", 30, UiKit.TopCenter, new Vector2(0f, -10f), new Vector2(280f, 44f), TextAlignmentOptions.Center);
            lockTitle.fontStyle = FontStyles.Bold;
            var lockText = UiKit.Text(lockBadge.transform, "Level", "SEVİYE 3", 26, UiKit.TopCenter, new Vector2(0f, -58f), new Vector2(280f, 40f), TextAlignmentOptions.Center);
            lockText.color = UiKit.Gold;

            // Haritanın altında gündüz / gece
            var day = TimeButton(frame.transform, "DayButton", "GÜNDÜZ", EditorAssetUtil.SunSprite(), new Vector2(-141f, -296f), out var dayImage);
            var night = TimeButton(frame.transform, "NightButton", "GECE", EditorAssetUtil.MoonSprite(), new Vector2(141f, -296f), out var nightImage);

            var view = frame.gameObject.AddComponent<MapCardView>();
            UiKit.Set(view, ("button", button), ("frame", frame), ("preview", preview), ("previewShade", shade), ("nameText", title),
                ("infoText", info), ("lockBadge", lockBadge.gameObject), ("lockText", lockText), ("dayButton", day), ("nightButton", night),
                ("dayImage", dayImage), ("nightImage", nightImage));
            return view;
        }

        private static Button TimeButton(Transform parent, string name, string label, Sprite icon, Vector2 position, out Image image)
        {
            var button = UiKit.Button(parent, name, label, 30, new Color(0.18f, 0.21f, 0.27f, 0.95f), UiKit.Center, position,
                new Vector2(270f, 86f), out var text, UiKit.Center);
            image = button.GetComponent<Image>();
            UiKit.Image(button.transform, "Icon", Color.white, UiKit.MiddleLeft, new Vector2(30f, 0f), new Vector2(48f, 48f), icon, new Vector2(0f, 0.5f))
                .raycastTarget = false;
            ((RectTransform)text.transform).offsetMin = new Vector2(78f, 8f);
            text.alignment = TextAlignmentOptions.Left;
            return button;
        }

        private static CourseCardView CreateCourseCard(Transform parent, string name, Vector2 position)
        {
            var bg = UiKit.Image(parent, name, UiKit.Panel, UiKit.Center, position + new Vector2(0f, 120f), new Vector2(540f, 220f), UiKit.Rounded, UiKit.Center);
            var button = bg.gameObject.AddComponent<Button>();
            var circle = UiKit.Image(bg.transform, "NumberCircle", UiKit.Orange, UiKit.MiddleLeft, new Vector2(30f, 10f), new Vector2(110f, 110f), UiKit.Knob, new Vector2(0f, 0.5f));
            var number = UiKit.Label(circle.transform, "1", 56);
            var title = UiKit.Text(bg.transform, "Name", "Parkur", 38, UiKit.TopLeft, new Vector2(165f, -28f), new Vector2(360f, 50f), TextAlignmentOptions.TopLeft);
            title.fontStyle = FontStyles.Bold;
            title.textWrappingMode = TextWrappingModes.NoWrap;
            title.enableAutoSizing = true;
            title.fontSizeMin = 26f;
            title.fontSizeMax = 38f;
            var info = UiKit.Text(bg.transform, "Info", "", 24, UiKit.TopLeft, new Vector2(165f, -88f), new Vector2(360f, 40f), TextAlignmentOptions.TopLeft);
            info.color = new Color(1f, 1f, 1f, 0.75f);
            var stars = MenuPanels.Stars(bg.transform, UiKit.BottomLeft, new Vector2(240f, 48f), 56f, 66f);
            // Kilit rozeti yıldızların yerinde durur (kilitliyken yıldız gizli) → uzun bölüm adlarıyla çakışmaz.
            var lockIcon = UiKit.Image(bg.transform, "Lock", new Color(0f, 0f, 0f, 0.6f), UiKit.BottomLeft, new Vector2(165f, 26f), new Vector2(150f, 44f), UiKit.Rounded);
            UiKit.Label(lockIcon.transform, "KİLİTLİ", 22);

            var view = bg.gameObject.AddComponent<CourseCardView>();
            UiKit.Set(view, ("button", button), ("background", bg), ("numberText", number), ("nameText", title),
                ("infoText", info), ("lockIcon", lockIcon.gameObject));
            UiKit.SetArray(view, "stars", stars);
            return view;
        }

        private static void CreateToast(Transform canvas, HangarScreen screen)
        {
            var toast = UiKit.Image(canvas, "Toast", new Color(0.05f, 0.07f, 0.1f, 0.95f), UiKit.TopCenter, new Vector2(0f, -96f),
                new Vector2(1100f, 84f), UiKit.Rounded);
            toast.raycastTarget = false;
            var text = UiKit.Label(toast.transform, "", 30);
            text.fontStyle = FontStyles.Normal;
            UiKit.Set(screen, ("toastRoot", toast.gameObject), ("toastText", text));
        }
    }
}
