using System.Collections.Generic;
using UcakOyunu.Core;
using UnityEngine;
using UnityEngine.Rendering;

namespace UcakOyunu.World
{
    /// <summary>
    /// Mod sahnesinde haritayı kurar: oynanacak bölümün haritası sahnenin yerleşik çevresinden (şehir, ada) farklıysa
    /// yerleşik çevreyi kapatıp haritanın prefabını yükler; seçili gündüz/gece ışığını uygular, gece malzemelerini değiştirir.
    /// Diğer bileşenlerden önce çalışır (yerleşik çevre kapanınca şehir binaları hiç üretilmez).
    /// </summary>
    [DefaultExecutionOrder(-500)]
    public sealed class MapEnvironment : MonoBehaviour
    {
        public static readonly int BakedSunId = Shader.PropertyToID("_UO_BakedSun");

        [SerializeField] private MapData defaultMap;
        [Tooltip("Sahnenin kendi çevresi; başka bir harita seçilince kapanır")]
        [SerializeField] private GameObject builtInEnvironment;
        [SerializeField] private Light sun;

        private GameObject _environment;

        /// <summary>Şu an uçulan harita (sahne dışında null).</summary>
        public static MapData Current { get; private set; }
        public static bool IsNight { get; private set; }
        public static GameObject Environment { get; private set; }

        public static float WorldHalfSize(float fallback) => Current != null ? Current.worldHalfSize : fallback;

        /// <summary>Zemin yüksekliği (m); harita yoksa ya da yükseklik alanı yoksa 0.</summary>
        public static float GroundHeight(float x, float z) => Current != null ? Current.GroundHeight(x, z) : 0f;

        /// <summary>
        /// Uçulan yüzey (kara ya da deniz; 0'ın altına inmez). Yükseklik alanı olmayan haritada Serbest Uçuş adaları
        /// (<see cref="IslandMap"/>) kabul edilir: yerleşik şehirde Serbest Uçuş yok.
        /// </summary>
        public static float Surface(float x, float z) =>
            Current != null && Current.heightField != null ? Mathf.Max(0f, Current.heightField.Sample(x, z)) : IslandMap.Surface(x, z);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Current = null;
            IsNight = false;
            Environment = null;
        }

        private void Awake()
        {
            GameServices.EnsureInitialized();
            var course = GameServices.Config.FindCourse(SceneFlow.PendingCourseId);
            var map = course != null && course.map != null ? course.map : defaultMap;
            Setup(map, GameSettings.NightMode);
        }

        private void Start()
        {
            // Şehir binaları OnEnable'da üretilir; gece malzemeleri üretimden sonra takılır.
            if (IsNight && Current != null) SwapMaterials(_environment, Current.nightMaterials);
        }

        private void OnDestroy()
        {
            if (Environment == _environment) Environment = null;
            Shader.SetGlobalFloat(BakedSunId, 1f);
        }

        private void Setup(MapData map, bool night)
        {
            Current = map;
            IsNight = night;
            _environment = builtInEnvironment;
            if (map != null && map != defaultMap && map.environmentPrefab != null)
            {
                if (builtInEnvironment != null) builtInEnvironment.SetActive(false);
                _environment = Instantiate(map.environmentPrefab);
                _environment.name = map.environmentPrefab.name;
            }
            Environment = _environment;
            if (map == null) return;
            ApplyLighting(map.Preset(night), sun);
            ApplyDayNight(_environment, night);
        }

        /// <summary>Işık önayarını sahneye uygular (önizleme görüntüsü üreten editör aracı da kullanır).</summary>
        public static void ApplyLighting(LightingPreset preset, Light sun)
        {
            Shader.SetGlobalFloat(BakedSunId, preset.apply ? preset.bakedSun : 1f);
            if (!preset.apply) return;

            if (sun != null)
            {
                sun.transform.rotation = Quaternion.Euler(preset.sunEuler);
                sun.color = preset.sunColor;
                sun.intensity = preset.sunIntensity;
                sun.shadowStrength = preset.shadowStrength;
                RenderSettings.sun = sun;
            }
            if (preset.skybox != null) RenderSettings.skybox = preset.skybox;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = preset.ambientSky;
            RenderSettings.ambientEquatorColor = preset.ambientEquator;
            RenderSettings.ambientGroundColor = preset.ambientGround;
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = preset.fogColor;
            RenderSettings.fogDensity = preset.fogDensity;
            RenderSettings.reflectionIntensity = preset.reflectionIntensity;
            if (preset.reflection != null)
            {
                RenderSettings.defaultReflectionMode = DefaultReflectionMode.Custom;
                RenderSettings.customReflectionTexture = preset.reflection;
            }
        }

        public static void ApplyDayNight(GameObject root, bool night)
        {
            if (root == null) return;
            foreach (var item in root.GetComponentsInChildren<DayNightObject>(true)) item.Apply(night);
        }

        /// <summary>Kökün altındaki tüm görüntüleyicilerde eşleşen malzemeleri değiştirir (paylaşılan asset'lere dokunmaz).</summary>
        public static void SwapMaterials(GameObject root, List<MaterialSwap> swaps)
        {
            if (root == null || swaps == null || swaps.Count == 0) return;
            var lookup = new Dictionary<Material, Material>();
            foreach (var swap in swaps)
                if (swap.from != null && swap.to != null) lookup[swap.from] = swap.to;
            if (lookup.Count == 0) return;

            foreach (var renderer in root.GetComponentsInChildren<Renderer>(true))
            {
                var materials = renderer.sharedMaterials;
                bool changed = false;
                for (int i = 0; i < materials.Length; i++)
                {
                    if (materials[i] == null || !lookup.TryGetValue(materials[i], out var replacement)) continue;
                    materials[i] = replacement;
                    changed = true;
                }
                if (changed) renderer.sharedMaterials = materials;
            }
        }
    }
}
