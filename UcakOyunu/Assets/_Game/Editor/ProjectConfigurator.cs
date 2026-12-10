using UnityEditor;
using UnityEditor.Build;
using UnityEngine;

namespace UcakOyunu.EditorTools
{
    /// <summary>Mobil (Android öncelikli) oyuncu ayarları.</summary>
    public static class ProjectConfigurator
    {
        // Yayından önce kendi alan adınla değiştir (ör. com.studyoadi.ucakoyunu). Yayından sonra değişmez!
        public const string ApplicationId = "com.ucakoyunu.game";

        [MenuItem("Tools/UcakOyunu/4. Mobil Proje Ayarlarını Uygula")]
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

            // Android: Play Store 64-bit ister → IL2CPP + ARM64
            var android = NamedBuildTarget.Android;
            PlayerSettings.SetApplicationIdentifier(android, ApplicationId);
            PlayerSettings.SetScriptingBackend(android, ScriptingImplementation.IL2CPP);
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
            PlayerSettings.Android.bundleVersionCode = 1;

            // Editörde mobil kalite kademesiyle çalış (gerçek cihaza yakın görüntü)
            string[] names = QualitySettings.names;
            for (int i = 0; i < names.Length; i++)
                if (names[i] == "Mobile") QualitySettings.SetQualityLevel(i, true);

            AssetDatabase.SaveAssets();
            Debug.Log($"[UcakOyunu] Mobil ayarlar uygulandı. Uygulama kimliği: {ApplicationId}");
        }

        [MenuItem("Tools/UcakOyunu/Tüm Kurulumu Çalıştır")]
        public static void RunAll()
        {
            FlightTestSceneBuilder.ImportTmpEssentials();
            AircraftDataSetup.CreateAll();
            PlaceholderPlaneBuilder.Build();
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
                new EditorBuildSettingsScene(FlightTestSceneBuilder.ScenePath, true),
            };
            Debug.Log("[UcakOyunu] Sahneler kuruldu: Boot → Hangar → Arcade / Race / Dogfight (+ FlightTest)");
        }
    }
}
