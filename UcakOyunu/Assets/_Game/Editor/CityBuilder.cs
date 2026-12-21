using System.Collections.Generic;
using UcakOyunu.World;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace UcakOyunu.EditorTools
{
    /// <summary>
    /// Uçuş sahnelerine kıyı şehrini kurar: deniz, görünmez zemin çarpıştırıcısı ve <see cref="CityGenerator"/>
    /// (binalar sahne açılırken üretilir). Parkur hatları <see cref="CityHeightCap"/> olarak verilir; altlarına yüksek bina dikilmez.
    /// </summary>
    public static class CityBuilder
    {
        public const string MaterialFolder = CityTextures.Folder;
        private const float SeaSize = 16000f;

        public static CityGenerator Create(IEnumerable<CityHeightCap> caps, int seed)
        {
            var materials = Materials();
            RenderSettings.skybox = IslandBuilder.Sky();
            // Şehir uzaktan seçilsin (silüet), ama kenarı sisle denize karışsın.
            RenderSettings.fogDensity = 0.0003f;

            var world = new GameObject("City").transform;
            CreateSea(world);

            // Kara ve deniz için tek, kalın zemin kutusu (y = 0): hızlı uçak ince yüzeyin içinden geçmesin.
            var ground = new GameObject("GroundCollider");
            ground.transform.SetParent(world, false);
            var box = ground.AddComponent<BoxCollider>();
            box.center = new Vector3(0f, -10f, 0f);
            box.size = new Vector3(SeaSize, 20f, SeaSize);

            var go = new GameObject("CityGenerator");
            go.transform.SetParent(world, false);
            var generator = go.AddComponent<CityGenerator>();
            var so = new SerializedObject(generator);
            var mats = so.FindProperty("materials");
            mats.arraySize = materials.Length;
            for (int i = 0; i < materials.Length; i++) mats.GetArrayElementAtIndex(i).objectReferenceValue = materials[i];
            so.FindProperty("seed").intValue = seed;
            var capList = new List<CityHeightCap>(caps ?? new CityHeightCap[0]);
            var capProp = so.FindProperty("heightCaps");
            capProp.arraySize = capList.Count;
            for (int i = 0; i < capList.Count; i++)
            {
                var e = capProp.GetArrayElementAtIndex(i);
                e.FindPropertyRelative("from").vector3Value = capList[i].from;
                e.FindPropertyRelative("to").vector3Value = capList[i].to;
                e.FindPropertyRelative("radius").floatValue = capList[i].radius;
                e.FindPropertyRelative("clearance").floatValue = capList[i].clearance;
            }
            so.ApplyModifiedPropertiesWithoutUndo();
            generator.Build(); // editörde hemen görünsün (OnEnable boş ayarla kurmuştu)
            Debug.Log($"[UcakOyunu] Şehir: {generator.Layout.buildings.Count} bina, {generator.TriangleCount} üçgen, " +
                      $"{generator.ChunkCount} bölge, {generator.Layout.solids.Count} çarpıştırıcı, {capList.Count} yükseklik sınırı");
            return generator;
        }

        /// <summary>Parkur çizgilerinden yükseklik sınırları: hattın yatay <paramref name="radius"/> yakınında binalar hattın <paramref name="clearance"/> altında kalır.</summary>
        public static List<CityHeightCap> CapsFromSegments(IEnumerable<(Vector3 a, Vector3 b)> segments, float radius, float clearance)
        {
            var caps = new List<CityHeightCap>();
            foreach (var (a, b) in segments) caps.Add(new CityHeightCap(a, b, radius, clearance));
            return caps;
        }

        // ---------------- Malzemeler ----------------

        public static Material[] Materials()
        {
            CityTextures.EnsureAll(false);
            var result = new Material[CityLayout.MaterialCount];
            for (int i = 0; i < CityLayout.FacadeCount; i++)
            {
                bool glass = i <= 2;
                result[i] = Textured($"M_City_{CityLayout.FacadeNames[i]}", CityTextures.FacadePath(i), glass ? 0.12f : 0f);
            }
            result[CityLayout.RoofMaterial] = Textured("M_City_Roof", CityTextures.RoofPath, 0f);
            result[CityLayout.GroundMaterial] = Textured("M_City_Street", CityTextures.GroundPath, 0f);

            var props = GetMaterial("M_City_Props");
            props.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(CityTextures.PalettePath));
            props.SetColor("_BaseColor", Color.white);
            props.SetFloat("_Smoothness", 0.2f);
            props.SetFloat("_Metallic", 0f);
            EditorUtility.SetDirty(props);
            result[CityLayout.PropMaterial] = props;
            AssetDatabase.SaveAssets();
            return result;
        }

        /// <summary>Doku alfası = parlaklık (cam parlar, duvar mat).</summary>
        private static Material Textured(string name, string texturePath, float metallic)
        {
            var mat = GetMaterial(name);
            mat.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(texturePath));
            mat.SetColor("_BaseColor", Color.white);
            mat.SetFloat("_Smoothness", 1f);
            mat.SetFloat("_Metallic", metallic);
            mat.SetFloat("_SmoothnessTextureChannel", 1f);
            mat.EnableKeyword("_SMOOTHNESS_TEXTURE_ALBEDO_CHANNEL_A");
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static Material GetMaterial(string name)
        {
            AircraftDataSetup.EnsureFolder(MaterialFolder);
            string path = $"{MaterialFolder}/{name}.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(EditorAssetUtil.LitShader);
                AssetDatabase.CreateAsset(mat, path);
            }
            mat.shader = EditorAssetUtil.LitShader;
            mat.enableInstancing = false;
            return mat;
        }

        private static void CreateSea(Transform world)
        {
            var mat = GetMaterial("M_City_Sea");
            mat.SetTexture("_BaseMap", null);
            mat.SetColor("_BaseColor", new Color(0.07f, 0.23f, 0.31f));
            mat.SetFloat("_Smoothness", 0.93f);
            mat.SetFloat("_Metallic", 0f);
            mat.SetTexture("_BumpMap", AssetDatabase.LoadAssetAtPath<Texture2D>(CityTextures.WaterNormalPath));
            mat.SetFloat("_BumpScale", 0.55f);
            mat.EnableKeyword("_NORMALMAP");
            // Düzlemin UV'si 0..1: 16 km'de 400 tekrar = 40 m'de bir dalga deseni.
            mat.SetTextureScale("_BaseMap", new Vector2(SeaSize / 40f, SeaSize / 40f));
            EditorUtility.SetDirty(mat);

            var sea = EditorAssetUtil.VisualPrimitive(PrimitiveType.Plane, "Sea", world, new Vector3(0f, CityLayout.WaterLevel, 0f),
                new Vector3(SeaSize / 10f, 1f, SeaSize / 10f), mat);
            var renderer = sea.GetComponent<MeshRenderer>();
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = true;
            sea.AddComponent<WaterSurface>();
        }
    }
}
