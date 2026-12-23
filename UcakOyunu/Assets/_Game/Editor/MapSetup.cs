using System.Collections.Generic;
using System.IO;
using UcakOyunu.Meta;
using UcakOyunu.Modes;
using UcakOyunu.World;
using UnityEditor;
using UnityEngine;

namespace UcakOyunu.EditorTools
{
    /// <summary>
    /// Haritaları (Kıyı Şehri, Takımada, Buzul Fiyortu), gündüz/gece ışıklarını, gece gökyüzünü ve şehrin gece malzemelerini kurar;
    /// bölümleri haritalarına bağlar ve fiyort bölümlerini GameConfig listelerine ekler (MetaSetup çağırır).
    /// </summary>
    public static class MapSetup
    {
        public const string MapFolder = AircraftDataSetup.DataFolder + "/Maps";
        public const string SkyFolder = "Assets/_Game/Art/Maps/Sky";
        public const string PreviewFolder = "Assets/_Game/Art/Maps/Previews";
        public const string NightSkyPath = SkyFolder + "/T_NightSky.png";
        public const string NightSkyMaterialPath = SkyFolder + "/M_NightSky.mat";
        public const string AuroraSkyMaterialPath = SkyFolder + "/M_NightSkyAurora.mat";
        public const string NightSkyShaderName = "UcakOyunu/Night Sky";
        public const string NightReflectionPath = SkyFolder + "/C_NightReflection.cubemap";
        public const string KiyiId = "kiyi", TakimadaId = "takimada", BuzulId = "buzul";

        /// <summary>
        /// Gece ışığının (ay) yönü; gökyüzü dokusundaki ay da bu yöndedir. Güneydoğuda, fiyortun gündüz güneşine yakın:
        /// kuzeye (kutup ışıklarına) uçarken zirveler ay ışığında kalır, pişmiş dağ gölgeleri gece de tutarlı olur.
        /// </summary>
        public static readonly Vector3 MoonEuler = new Vector3(34f, -48f, 0f);

        public static string MapPath(string id) => $"{MapFolder}/Map_{id}.asset";
        public static MapData LoadMap(string id) => AssetDatabase.LoadAssetAtPath<MapData>(MapPath(id));

        [MenuItem("Tools/UcakOyunu/Haritalar/Haritaları ve Fiyort Bölümlerini Kur")]
        public static void CreateAllFromMenu()
        {
            var config = AssetDatabase.LoadAssetAtPath<GameConfig>(MetaSetup.GameConfigPath);
            if (config == null)
            {
                Debug.LogError("[UcakOyunu] Önce '5. Ekonomi, Parkurlar ve GameConfig' çalıştırılmalı.");
                return;
            }
            CreateAll(config);
        }

        public static void CreateAll(GameConfig config)
        {
            AircraftDataSetup.EnsureFolder(MapFolder);
            var nightSky = NightSkyMaterial(false);
            var auroraSky = NightSkyMaterial(true);
            var reflection = NightReflection();

            var kiyi = GetOrCreate(KiyiId);
            kiyi.displayName = "Kıyı Şehri";
            kiyi.description = "Gökdelenler, kırmızı köprü ve liman.";
            kiyi.order = 0;
            kiyi.requiredLevel = 1;
            kiyi.environmentPrefab = null;
            kiyi.heightField = null;
            kiyi.worldHalfSize = 2900f;
            kiyi.accent = new Color(0.95f, 0.55f, 0.1f);
            kiyi.day = new LightingPreset { apply = false, bakedSun = 1f };
            kiyi.night = Night(nightSky, reflection, new Color(0.07f, 0.095f, 0.15f), 0.0004f, 0.45f);
            kiyi.nightMaterials = CityNightSwaps();

            var takimada = GetOrCreate(TakimadaId);
            takimada.displayName = "Takımada";
            takimada.description = "Adalar, pistler, köy ve deniz feneri.";
            takimada.order = 1;
            takimada.requiredLevel = 1;
            takimada.environmentPrefab = null;
            takimada.heightField = null;
            takimada.worldHalfSize = 2900f;
            takimada.accent = new Color(0.2f, 0.75f, 0.55f);
            takimada.day = new LightingPreset { apply = false, bakedSun = 1f };
            takimada.night = Night(nightSky, reflection, new Color(0.07f, 0.095f, 0.15f), 0.00038f, 0.6f);
            takimada.nightMaterials = new List<MaterialSwap>();

            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(FjordBuilder.PrefabPath);
            if (prefab == null) prefab = FjordBuilder.Build();
            var buzul = GetOrCreate(BuzulId);
            buzul.displayName = "Buzul Fiyortu";
            buzul.description = "Karlı zirveler, buzul dili, donmuş göl ve dar bir kanyon.";
            buzul.order = 2;
            buzul.requiredLevel = 3;
            buzul.environmentPrefab = prefab;
            buzul.heightField = AssetDatabase.LoadAssetAtPath<MapHeightField>(FjordBuilder.HeightFieldPath);
            buzul.worldHalfSize = 5850f;
            buzul.accent = new Color(0.45f, 0.8f, 1f);
            buzul.day = new LightingPreset
            {
                apply = true,
                sunEuler = FjordBuilder.SunEuler(),
                sunColor = new Color(1f, 0.95f, 0.88f),
                sunIntensity = 1.35f,
                shadowStrength = 0.85f,
                skybox = IslandBuilder.Sky(),
                ambientSky = new Color(0.68f, 0.76f, 0.9f),
                ambientEquator = new Color(0.58f, 0.62f, 0.68f),
                ambientGround = new Color(0.32f, 0.3f, 0.28f),
                fogColor = new Color(0.76f, 0.83f, 0.91f),
                fogDensity = 0.0003f,
                reflectionIntensity = 1f,
                bakedSun = 1f,
            };
            buzul.night = Night(auroraSky, reflection, new Color(0.07f, 0.1f, 0.15f), 0.00032f, 0.8f);
            buzul.nightMaterials = new List<MaterialSwap>
            {
                new MaterialSwap { from = FjordBuilder.LoadMaterial("M_Fjord_Windows"), to = FjordBuilder.LoadMaterial("M_Fjord_WindowsNight") },
                new MaterialSwap { from = FjordBuilder.LoadMaterial("M_Fjord_Lamp"), to = FjordBuilder.LoadMaterial("M_Fjord_LampNight") },
            };

            foreach (var map in new[] { kiyi, takimada, buzul })
            {
                AssignPreviews(map);
                EditorUtility.SetDirty(map);
            }
            config.maps = new List<MapData> { kiyi, takimada, buzul };

            // Fiyort bölümleri her seferinde yeniden eklenir; diğer bölümler yerleşik haritalarına bağlanır.
            config.arcadeCourses.RemoveAll(c => c == null || c.map == buzul);
            config.raceCourses.RemoveAll(c => c == null || c.map == buzul);
            config.dogfightMissions.RemoveAll(c => c == null || c.map == buzul);
            config.freeFlightMissions.RemoveAll(c => c == null || c.map == buzul);
            foreach (var c in config.arcadeCourses) SetMap(c, kiyi);
            foreach (var c in config.raceCourses) SetMap(c, kiyi);
            foreach (var c in config.dogfightMissions) SetMap(c, kiyi);
            foreach (var c in config.freeFlightMissions) SetMap(c, takimada);
            SetMap(config.tutorialCourse, kiyi);

            var fjord = FjordBuilder.CreateCourses(config, buzul);
            config.arcadeCourses.AddRange(fjord.arcade);
            config.raceCourses.AddRange(fjord.races);
            config.dogfightMissions.AddRange(fjord.dogfights);
            config.freeFlightMissions.AddRange(fjord.flights);
            EditorUtility.SetDirty(config);
            AssetDatabase.SaveAssets();
            Debug.Log($"[UcakOyunu] Haritalar: {config.maps.Count} ({string.Join(", ", config.maps.ConvertAll(m => m.displayName))}); " +
                      $"fiyort: {fjord.arcade.Count} parkur, {fjord.races.Count} yarış, {fjord.dogfights.Count} dogfight, {fjord.flights.Count} serbest uçuş");
        }

        private static void SetMap(CourseData course, MapData map)
        {
            if (course == null || course.map == map) return;
            course.map = map;
            EditorUtility.SetDirty(course);
        }

        private static MapData GetOrCreate(string id)
        {
            var map = LoadMap(id);
            if (map != null) return map;
            map = ScriptableObject.CreateInstance<MapData>();
            map.id = id;
            AssetDatabase.CreateAsset(map, MapPath(id));
            return map;
        }

        private static void AssignPreviews(MapData map)
        {
            map.dayPreview = AssetDatabase.LoadAssetAtPath<Sprite>(PreviewPath(map.id, false));
            map.nightPreview = AssetDatabase.LoadAssetAtPath<Sprite>(PreviewPath(map.id, true));
        }

        public static string PreviewPath(string id, bool night) => $"{PreviewFolder}/T_Map_{id}_{(night ? "Gece" : "Gunduz")}.png";

        /// <summary>Gece önayarı. <paramref name="moon"/>: ay ışığı gücü (şehirde düşük: pencereler öne çıksın; karlı fiyortta yüksek).</summary>
        private static LightingPreset Night(Material sky, Cubemap reflection, Color fog, float density, float moon) => new LightingPreset
        {
            apply = true,
            sunEuler = MoonEuler,
            sunColor = new Color(0.6f, 0.7f, 1f),
            sunIntensity = moon,
            shadowStrength = 0.7f,
            skybox = sky,
            ambientSky = new Color(0.19f, 0.23f, 0.37f),
            ambientEquator = new Color(0.11f, 0.13f, 0.19f),
            ambientGround = new Color(0.04f, 0.04f, 0.05f),
            fogColor = fog,
            fogDensity = density,
            reflectionIntensity = 0.4f,
            reflection = reflection,
            bakedSun = 0.8f,
        };

        // ---------------- Gece gökyüzü ----------------

        private static float Hash(int x, int y, int salt)
        {
            unchecked
            {
                uint h = (uint)(x * 374761393) ^ (uint)(y * 668265263) ^ (uint)(salt * 2147483647);
                h = (h ^ (h >> 13)) * 1274126177u;
                h ^= h >> 16;
                return (h & 0xFFFFFF) / (float)0x1000000;
            }
        }

        /// <summary>
        /// Panorama (enlem-boylam) yıldızlı gök: ufukta lacivert parıltı, Samanyolu şeridi, ay (gece ışığı yönünde).
        /// <paramref name="aurora"/>: kuzey göğünde hareketli kutup ışıkları (gökyüzünün parçası: dağların arkasında kalır).
        /// </summary>
        public static Material NightSkyMaterial(bool aurora)
        {
            AircraftDataSetup.EnsureFolder(SkyFolder);
            if (AssetDatabase.LoadAssetAtPath<Texture2D>(NightSkyPath) == null) WriteNightSky();
            var shader = Shader.Find(NightSkyShaderName) ?? throw new System.InvalidOperationException($"{NightSkyShaderName} gölgelendiricisi yok.");
            string path = aurora ? AuroraSkyMaterialPath : NightSkyMaterialPath;
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, path);
            }
            mat.shader = shader;
            mat.SetTexture("_MainTex", AssetDatabase.LoadAssetAtPath<Texture2D>(NightSkyPath));
            mat.SetFloat("_Exposure", 1f);
            mat.SetTexture("_AuroraTex", aurora ? FjordBuilder.AuroraTexture() : null);
            mat.SetColor("_AuroraLow", new Color(0.25f, 1f, 0.55f));
            mat.SetColor("_AuroraHigh", new Color(0.5f, 0.35f, 1f));
            mat.SetFloat("_AuroraIntensity", aurora ? 1.1f : 0f);
            mat.SetFloat("_AuroraAzimuth", 0f);
            mat.SetFloat("_AuroraWidth", 130f);
            mat.SetFloat("_AuroraSpeed", 0.004f);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static void WriteNightSky()
        {
            const int width = 2048, height = 1024;
            var pixels = new Color[width * height];
            Vector3 toMoon = -(Quaternion.Euler(MoonEuler) * Vector3.forward);
            for (int y = 0; y < height; y++)
            {
                float v = (y + 0.5f) / height;
                float elevation = (v - 0.5f) * Mathf.PI;        // -90..90 derece
                for (int x = 0; x < width; x++)
                {
                    float u = (x + 0.5f) / width;
                    float longitude = (0.5f - u) * 2f * Mathf.PI;
                    var dir = new Vector3(Mathf.Cos(longitude) * Mathf.Cos(elevation), Mathf.Sin(elevation), Mathf.Sin(longitude) * Mathf.Cos(elevation));
                    float up = Mathf.Clamp01(dir.y);
                    Color c = Color.Lerp(new Color(0.075f, 0.1f, 0.16f), new Color(0.012f, 0.02f, 0.05f), Mathf.Pow(up, 0.45f));
                    if (dir.y < 0f) c = Color.Lerp(new Color(0.06f, 0.075f, 0.11f), new Color(0.02f, 0.025f, 0.035f), Mathf.Clamp01(-dir.y * 3f));
                    // Samanyolu: eğik bir büyük çember boyunca soluk, lekeli şerit
                    float band = Mathf.Abs(Vector3.Dot(dir, new Vector3(0.35f, 0.55f, -0.76f).normalized));
                    float milky = Mathf.Clamp01(1f - band / 0.22f) * up;
                    milky *= 0.55f + 0.45f * Hash(x / 23, y / 23, 5);
                    c += new Color(0.05f, 0.055f, 0.07f) * milky;
                    // Ay: çevresinde hale
                    float moon = Vector3.Dot(dir, toMoon);
                    if (moon > 0.9997f) c = new Color(0.93f, 0.94f, 0.9f);
                    else if (moon > 0.995f) c += new Color(0.1f, 0.11f, 0.14f) * Mathf.InverseLerp(0.995f, 0.9997f, moon);
                    else if (moon > 0.96f) c += new Color(0.025f, 0.03f, 0.045f) * Mathf.InverseLerp(0.96f, 0.995f, moon);
                    pixels[y * width + x] = c;
                }
            }
            // Yıldızlar (ufkun üstünde; kutba yakın sıkışmayı düzeltmek için enleme göre seyreltilir)
            for (int i = 0; i < 9000; i++)
            {
                int x = Mathf.FloorToInt(Hash(i, 1, 11) * width);
                int y = height / 2 + 4 + Mathf.FloorToInt(Hash(i, 2, 11) * (height / 2 - 4));
                float elevation = ((y + 0.5f) / height - 0.5f) * Mathf.PI;
                if (Hash(i, 3, 11) > Mathf.Cos(elevation)) continue;
                float b = Mathf.Pow(Hash(i, 4, 11), 6f) * 0.9f + 0.12f;
                var tint = Color.Lerp(new Color(0.75f, 0.82f, 1f), new Color(1f, 0.9f, 0.75f), Hash(i, 5, 11));
                int index = y * width + x;
                pixels[index] = Color.Lerp(pixels[index], tint, b);
                if (b > 0.55f)
                    foreach (int n in new[] { index + 1, index - 1, index + width, index - width })
                        if (n >= 0 && n < pixels.Length) pixels[n] = Color.Lerp(pixels[n], tint, b * 0.35f);
            }
            var tex = new Texture2D(width, height, TextureFormat.RGBA32, false);
            tex.SetPixels(pixels);
            tex.Apply();
            File.WriteAllBytes(NightSkyPath, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(NightSkyPath);
            var importer = (TextureImporter)AssetImporter.GetAtPath(NightSkyPath);
            importer.textureType = TextureImporterType.Default;
            importer.sRGBTexture = true;
            importer.alphaSource = TextureImporterAlphaSource.None;
            importer.mipmapEnabled = false;
            importer.wrapModeU = TextureWrapMode.Repeat;
            importer.wrapModeV = TextureWrapMode.Clamp;
            importer.filterMode = FilterMode.Bilinear;
            importer.maxTextureSize = 2048;
            importer.SetPlatformTextureSettings(new TextureImporterPlatformSettings
            {
                name = "iPhone", overridden = true, maxTextureSize = 2048, format = TextureImporterFormat.ASTC_6x6,
            });
            importer.SaveAndReimport();
        }

        /// <summary>Gece varsayılan yansıması: koyu lacivert gök, karanlık zemin (gündüz gökyüzü sularda parlamasın).</summary>
        public static Cubemap NightReflection()
        {
            AircraftDataSetup.EnsureFolder(SkyFolder);
            var existing = AssetDatabase.LoadAssetAtPath<Cubemap>(NightReflectionPath);
            if (existing != null) return existing;
            const int size = 32;
            var cube = new Cubemap(size, TextureFormat.RGBA32, false);
            var faces = new[] { CubemapFace.PositiveX, CubemapFace.NegativeX, CubemapFace.PositiveY, CubemapFace.NegativeY, CubemapFace.PositiveZ, CubemapFace.NegativeZ };
            foreach (var face in faces)
            {
                var pixels = new Color[size * size];
                for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float a = (x + 0.5f) / size * 2f - 1f, b = (y + 0.5f) / size * 2f - 1f;
                    Vector3 dir = face switch
                    {
                        CubemapFace.PositiveX => new Vector3(1f, -b, -a),
                        CubemapFace.NegativeX => new Vector3(-1f, -b, a),
                        CubemapFace.PositiveY => new Vector3(a, 1f, b),
                        CubemapFace.NegativeY => new Vector3(a, -1f, -b),
                        CubemapFace.PositiveZ => new Vector3(a, -b, 1f),
                        _ => new Vector3(-a, -b, -1f),
                    };
                    float up = dir.normalized.y;
                    pixels[y * size + x] = up >= 0f
                        ? Color.Lerp(new Color(0.06f, 0.08f, 0.13f), new Color(0.015f, 0.025f, 0.055f), Mathf.Sqrt(up))
                        : new Color(0.02f, 0.025f, 0.035f);
                }
                cube.SetPixels(pixels, face);
            }
            cube.Apply();
            AssetDatabase.CreateAsset(cube, NightReflectionPath);
            return cube;
        }

        // ---------------- Şehir gece malzemeleri ----------------

        /// <summary>Cephe malzemelerinin gece sürümleri: camların bir kısmı sıcak sarı/beyaz yanar (ışıma dokusu cepheden üretilir).</summary>
        public static List<MaterialSwap> CityNightSwaps()
        {
            var swaps = new List<MaterialSwap>();
            CityTextures.EnsureAll(false);
            for (int i = 0; i < CityLayout.FacadeCount; i++)
            {
                string name = CityLayout.FacadeNames[i];
                var day = AssetDatabase.LoadAssetAtPath<Material>($"{CityBuilder.MaterialFolder}/M_City_{name}.mat");
                if (day == null)
                {
                    Debug.LogWarning($"[UcakOyunu] M_City_{name} yok: önce şehir kurulmalı (Arcade sahnesi).");
                    continue;
                }
                string emissionPath = $"{CityTextures.Folder}/T_City_{name}_Night.png";
                if (AssetDatabase.LoadAssetAtPath<Texture2D>(emissionPath) == null) WriteWindowLights(CityTextures.FacadePath(i), emissionPath, i);

                string nightPath = $"{CityBuilder.MaterialFolder}/M_City_{name}_Night.mat";
                var night = AssetDatabase.LoadAssetAtPath<Material>(nightPath);
                if (night == null)
                {
                    night = new Material(day);
                    AssetDatabase.CreateAsset(night, nightPath);
                }
                night.CopyPropertiesFromMaterial(day);
                night.SetTexture("_EmissionMap", AssetDatabase.LoadAssetAtPath<Texture2D>(emissionPath));
                night.SetColor("_EmissionColor", Color.white * 3f);
                night.EnableKeyword("_EMISSION");
                night.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
                EditorUtility.SetDirty(night);
                swaps.Add(new MaterialSwap { from = day, to = night });
            }
            return swaps;
        }

        private static void WriteWindowLights(string facadePath, string outPath, int style)
        {
            var source = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            source.LoadImage(File.ReadAllBytes(facadePath));
            int size = source.width;
            int cell = size / CityLayout.TileBays;
            var src = source.GetPixels32();
            var pixels = new Color32[src.Length];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                int i = y * size + x;
                if (src[i].a < 214) continue;            // yalnız cam (parlaklık ≥ 0.84)
                int bay = x / cell, floor = y / cell;
                float lit = Hash(bay, floor, style * 17 + 3);
                if (lit > 0.6f) continue;
                float warm = Hash(bay, floor, style * 17 + 9);
                var c = warm < 0.75f ? new Color(1f, 0.78f, 0.46f) : new Color(0.82f, 0.9f, 1f);
                c *= 0.55f + 0.45f * Hash(bay, floor, style * 17 + 5);
                pixels[i] = c;
            }
            Object.DestroyImmediate(source);
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            tex.SetPixels32(pixels);
            tex.Apply();
            File.WriteAllBytes(outPath, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(outPath);
            var importer = (TextureImporter)AssetImporter.GetAtPath(outPath);
            importer.sRGBTexture = true;
            importer.alphaSource = TextureImporterAlphaSource.None;
            importer.mipmapEnabled = true;
            importer.filterMode = FilterMode.Trilinear;
            importer.anisoLevel = 8;
            importer.maxTextureSize = 1024;
            importer.SetPlatformTextureSettings(new TextureImporterPlatformSettings
            {
                name = "iPhone", overridden = true, maxTextureSize = 1024, format = TextureImporterFormat.ASTC_6x6,
            });
            importer.SaveAndReimport();
        }
    }
}
