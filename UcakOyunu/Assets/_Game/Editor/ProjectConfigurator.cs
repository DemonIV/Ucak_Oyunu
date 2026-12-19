using UnityEditor;
using UnityEditor.Build;
using UnityEngine;

namespace UcakOyunu.EditorTools
{
    /// <summary>iOS (App Store) oyuncu ayarları. Oyun yalnızca App Store'da yayınlanır.</summary>
    public static class ProjectConfigurator
    {
        // Yayından önce kendi alan adınla değiştir (ör. com.studyoadi.ucakoyunu). Yayından sonra değişmez!
        public const string ApplicationId = "com.ucakoyunu.game";

        /// <summary>App Store'a her yeni yüklemede artırılmalı.</summary>
        private const string BuildNumber = "1";

        [MenuItem("Tools/UcakOyunu/4. iOS Proje Ayarlarını Uygula")]
        public static void Apply()
        {
            PlayerSettings.companyName = "UcakOyunu";
            PlayerSettings.productName = "Uçak Oyunu";
            PlayerSettings.bundleVersion = "0.1.0";

            // Yatay, otomatik döndürme (iki yatay yön)
            PlayerSettings.defaultInterfaceOrientation = UIOrientation.AutoRotation;
            PlayerSettings.allowedAutorotateToPortrait = false;
            PlayerSettings.allowedAutorotateToPortraitUpsideDown = false;
            PlayerSettings.allowedAutorotateToLandscapeLeft = true;
            PlayerSettings.allowedAutorotateToLandscapeRight = true;

            var ios = NamedBuildTarget.iOS;
            PlayerSettings.SetApplicationIdentifier(ios, ApplicationId);
            PlayerSettings.SetScriptingBackend(ios, ScriptingImplementation.IL2CPP);
            PlayerSettings.iOS.buildNumber = BuildNumber;
            PlayerSettings.iOS.targetDevice = iOSTargetDevice.iPhoneAndiPad;
            PlayerSettings.iOS.targetOSVersionString = "15.0";
            PlayerSettings.iOS.requiresFullScreen = true; // yalnızca yatay oyun: iPad'de bölünmüş ekran yok
            PlayerSettings.statusBarHidden = true;
            // Joystick ekranın altında: ilk kaydırma oyunu kapatmasın.
            PlayerSettings.iOS.hideHomeButton = false;
            PlayerSettings.iOS.deferSystemGesturesMode = UnityEngine.iOS.SystemGestureDeferMode.All;
            if (EditorUserBuildSettings.activeBuildTarget != BuildTarget.iOS)
                EditorUserBuildSettings.SwitchActiveBuildTargetAsync(BuildTargetGroup.iOS, BuildTarget.iOS);

            // Editörde mobil kalite kademesiyle çalış (gerçek cihaza yakın görüntü)
            string[] names = QualitySettings.names;
            for (int i = 0; i < names.Length; i++)
                if (names[i] == "Mobile") QualitySettings.SetQualityLevel(i, true);
            ApplyRendering();

            AssetDatabase.SaveAssets();
            Debug.Log($"[UcakOyunu] iOS ayarları uygulandı. Uygulama kimliği: {ApplicationId}");
        }

        public const string MobilePipelinePath = "Assets/Settings/Mobile_RPAsset.asset";

        /// <summary>
        /// Model keskinliği: tam çözünürlük (render scale 1), 4x MSAA (Apple GPU'larında karo belleğinde çözülür, ucuz),
        /// 2048 gölge haritası (uçağın kendi üstüne düşen gölgesi tırtıklı olmasın).
        /// </summary>
        public static void ApplyRendering()
        {
            var asset = AssetDatabase.LoadAssetAtPath<ScriptableObject>(MobilePipelinePath);
            if (asset == null)
            {
                Debug.LogWarning($"[UcakOyunu] {MobilePipelinePath} yok, render ayarları atlandı.");
                return;
            }
            var so = new SerializedObject(asset);
            so.FindProperty("m_RenderScale").floatValue = 1f;
            so.FindProperty("m_MSAA").intValue = 4;
            so.FindProperty("m_MainLightShadowmapResolution").intValue = 2048;
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(asset);
        }

        [MenuItem("Tools/UcakOyunu/Tüm Kurulumu Çalıştır")]
        public static void RunAll()
        {
            FlightTestSceneBuilder.ImportTmpEssentials();
            AircraftDataSetup.CreateAll();
            PlaceholderPlaneBuilder.Build();
            RealAircraftBuilder.BuildAll();
            MetaSetup.CreateAll();
            Apply();
            BuildAllScenes();
        }

        [MenuItem("Tools/UcakOyunu/6. Tüm Sahneleri Kur")]
        public static void BuildAllScenes()
        {
            FlightTestSceneBuilder.Build();
            ArcadeSceneBuilder.Build();
            RaceSceneBuilder.Build();
            DogfightSceneBuilder.Build();
            FreeFlightSceneBuilder.Build();
            HangarSceneBuilder.Build();
            HangarSceneBuilder.BuildBoot();

            // Boot ilk sahne olmalı; FlightTest geliştirme için listede ama sona.
            EditorBuildSettings.scenes = new[]
            {
                new EditorBuildSettingsScene(HangarSceneBuilder.BootPath, true),
                new EditorBuildSettingsScene(HangarSceneBuilder.HangarPath, true),
                new EditorBuildSettingsScene(ArcadeSceneBuilder.ScenePath, true),
                new EditorBuildSettingsScene(RaceSceneBuilder.ScenePath, true),
                new EditorBuildSettingsScene(DogfightSceneBuilder.ScenePath, true),
                new EditorBuildSettingsScene(FreeFlightSceneBuilder.ScenePath, true),
                new EditorBuildSettingsScene(FlightTestSceneBuilder.ScenePath, true),
            };
            Debug.Log("[UcakOyunu] Sahneler kuruldu: Boot → Hangar → Arcade / Race / Dogfight / FreeFlight (+ FlightTest)");
        }
    }
}
