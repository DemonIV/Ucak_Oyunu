using System;
using System.Collections.Generic;
using UnityEngine;

namespace UcakOyunu.World
{
    /// <summary>Gündüz ya da gece ışığı: güneş/ay, gökyüzü, ortam ışığı, sis ve yansıma.</summary>
    [Serializable]
    public struct LightingPreset
    {
        [Tooltip("Kapalıysa sahnenin kendi ışığı kalır (yerleşik haritaların gündüzü)")]
        public bool apply;
        public Vector3 sunEuler;
        public Color sunColor;
        [Min(0f)] public float sunIntensity;
        [Range(0f, 1f)] public float shadowStrength;
        public Material skybox;
        public Color ambientSky;
        public Color ambientEquator;
        public Color ambientGround;
        public Color fogColor;
        [Min(0f)] public float fogDensity;
        [Range(0f, 1f)] public float reflectionIntensity;
        [Tooltip("Boşsa gökyüzünden gelen varsayılan yansıma kalır")]
        public Cubemap reflection;
        [Tooltip("Arazideki pişmiş güneş gölgesinin etkisi: gündüz 1, gece 0 (ay başka yönden vurur)")]
        [Range(0f, 1f)] public float bakedSun;
    }

    [Serializable]
    public struct MaterialSwap
    {
        public Material from;
        public Material to;
    }

    /// <summary>
    /// Bir harita: hangi çevrede uçulur, menüde nasıl görünür, gündüz ve gece ışığı.
    /// Bölümler (<see cref="Modes.CourseData.map"/>) haritaya bağlıdır; mod sahnesi seçilen haritanın çevresini kurar
    /// (<see cref="MapEnvironment"/>).
    /// </summary>
    [CreateAssetMenu(fileName = "Map_", menuName = "UcakOyunu/Map Data", order = 6)]
    public sealed class MapData : ScriptableObject
    {
        [Tooltip("Ayarlarda kullanılan sabit kimlik. Yayından sonra DEĞİŞTİRME.")]
        public string id;
        public string displayName;
        [TextArea(1, 3)] public string description;
        public int order;
        [Min(1)] public int requiredLevel = 1;

        [Header("Dünya")]
        [Tooltip("Boşsa mod sahnesinin yerleşik çevresi (şehir, ada) kullanılır")]
        public GameObject environmentPrefab;
        [Tooltip("Boşsa zemin her yerde deniz seviyesi (0) kabul edilir")]
        public MapHeightField heightField;
        [Tooltip("Uçuş alanının yarı genişliği (m); dışına çıkınca uyarı verilir")]
        [Min(500f)] public float worldHalfSize = 2900f;

        [Header("Menü")]
        public Sprite dayPreview;
        public Sprite nightPreview;
        public Color accent = Color.white;

        [Header("Işık")]
        public LightingPreset day;
        public LightingPreset night;
        [Tooltip("Gece bu malzemeler gece sürümleriyle değişir (ışıklı pencereler, yanan fener)")]
        public List<MaterialSwap> nightMaterials = new List<MaterialSwap>();

        public LightingPreset Preset(bool isNight) => isNight ? night : day;

        public Sprite Preview(bool isNight) => isNight && nightPreview != null ? nightPreview : dayPreview;

        /// <summary>Zeminin (kara ya da su altı tabanı) yüksekliği; yükseklik alanı yoksa 0.</summary>
        public float GroundHeight(float x, float z) => heightField != null ? heightField.Sample(x, z) : 0f;

        private void OnValidate()
        {
            if (string.IsNullOrWhiteSpace(id)) id = name.Replace("Map_", string.Empty).ToLowerInvariant();
        }
    }
}
