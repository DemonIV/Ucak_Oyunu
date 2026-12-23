using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using UcakOyunu.Meta;
using UcakOyunu.Modes;
using UcakOyunu.World;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace UcakOyunu.EditorTools
{
    /// <summary>
    /// Buzul Fiyortu: Blender çıktısını (art-source/blender/build_fjord.py) içe aktarır ve oyunda yüklenen prefabı kurar:
    /// LOD'lu arazi parçaları (çarpışmalı), ağaçlar, köy, fener, buzdağları, su, zemin kutusu ve gece fener huzmesi.
    /// Ayrıca yükseklik alanı asset'ini ve fiyortun bölümlerini (Fjord_Meta.json'daki rotalardan) oluşturur.
    /// </summary>
    public static class FjordBuilder
    {
        public const string ArtFolder = "Assets/_Game/Art/Maps/BuzulFiyortu";
        public const string FbxPath = ArtFolder + "/BuzulFiyortu.fbx";
        public const string HeightBytesPath = ArtFolder + "/Fjord_Height.bytes";
        public const string MetaPath = ArtFolder + "/Fjord_Meta.json";
        public const string PrefabPath = ArtFolder + "/Map_BuzulFiyortu.prefab";
        public const string MaterialFolder = ArtFolder + "/Materials";
        public const string HeightFieldPath = MapSetup.MapFolder + "/Height_BuzulFiyortu.asset";
        public const string VertexShaderName = "UcakOyunu/Vertex Color Lit";
        public const string GlowShaderName = "UcakOyunu/Glow Additive";
        private const float WaterSize = 14000f;

        // ---------------- Blender meta verisi ----------------

        [Serializable]
        public sealed class V3
        {
            public float x, y, z;
            public Vector3 Vector => new Vector3(x, y, z);
        }

        [Serializable]
        public sealed class CourseJson
        {
            public string id;
            public string kind;
            public float radius;
            public V3 spawn;
            public V3[] points;
            public float arenaRadius;
            public float ceiling;
        }

        [Serializable]
        public sealed class RunwayJson
        {
            public string id;
            public string name;
            public float x, z, elevation, heading, length, width;

            public RunwaySite Site => new RunwaySite(id, name, new Vector2(x, z), elevation, heading, length, width, 40f);
        }

        [Serializable]
        public sealed class PoisJson
        {
            public V3 lighthouse;
            public V3 village;
            public V3 lakeCamp;
            public V3 glacierPhoto;
            public V3 valleyFallsPhoto;
            public V3 gorgeFallsPhoto;
        }

        [Serializable]
        public sealed class MetaJson
        {
            public float extent;
            public int n;
            public float heightScale;
            public float heightOffset;
            public float waterLevel;
            public V3 sunEuler;
            public V3 village;
            public V3 lighthouseLamp;
            public V3 lake;
            public V3 glacierFront;
            public CourseJson[] courses;
            public RunwayJson[] runways;
            public PoisJson pois;
            public V3[] balloons;
        }

        public static MetaJson LoadMeta()
        {
            if (!File.Exists(MetaPath)) throw new FileNotFoundException($"{MetaPath} yok: önce Blender betiğini çalıştır (art-source/blender/build_fjord.py).");
            return JsonUtility.FromJson<MetaJson>(File.ReadAllText(MetaPath));
        }

        public static Vector3 SunEuler()
        {
            var meta = LoadMeta();
            return meta.sunEuler != null ? meta.sunEuler.Vector : new Vector3(32f, -50f, 0f);
        }

        // ---------------- Prefab ----------------

        [MenuItem("Tools/UcakOyunu/Haritalar/Buzul Fiyortu Prefabını Kur")]
        public static GameObject Build()
        {
            ConfigureImporter();
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(FbxPath);
            if (model == null)
            {
                Debug.LogError($"[UcakOyunu] {FbxPath} yok: önce Blender betiğini çalıştır.");
                return null;
            }

            var meta = LoadMeta();
            BuildHeightField(meta);
            EnsureCollisionPrebake();
            var mats = Materials();

            var root = new GameObject("Map_BuzulFiyortu");
            var terrain = Child(root.transform, "Terrain");
            var vegetation = Child(root.transform, "Trees");
            var props = Child(root.transform, "Props");

            var chunkRx = new Regex(@"^Chunk_(\d+)_(\d+)_L(\d)$");
            var treeRx = new Regex(@"^Trees_(\d+)_(\d+)$");
            var chunks = new Dictionary<string, SortedDictionary<int, MeshRenderer>>();
            int triangles = 0, colliders = 0;

            foreach (Transform source in model.transform)
            {
                var filter = source.GetComponent<MeshFilter>();
                if (filter == null || filter.sharedMesh == null) continue;
                triangles += (int)(filter.sharedMesh.GetIndexCount(0) / 3);

                var match = chunkRx.Match(source.name);
                if (match.Success)
                {
                    string key = $"Chunk_{match.Groups[1].Value}_{match.Groups[2].Value}";
                    int lod = int.Parse(match.Groups[3].Value);
                    if (!chunks.TryGetValue(key, out var lods)) chunks[key] = lods = new SortedDictionary<int, MeshRenderer>();
                    var holder = terrain.Find(key) ?? Child(terrain, key);
                    var renderer = MeshObject(holder, source, mats["terrain"], false, lod == 0);
                    if (lod == 0) colliders++;
                    lods[lod] = renderer;
                    continue;
                }

                if (treeRx.IsMatch(source.name))
                {
                    var trees = MeshObject(vegetation, source, mats["props"], true, false);
                    var group = trees.gameObject.AddComponent<LODGroup>();
                    group.SetLODs(new[] { new LOD(0.3f, new Renderer[] { trees }) });
                    group.RecalculateBounds();
                    group.size = 1000f;
                    continue;
                }

                switch (source.name)
                {
                    case "Village":
                        MeshObject(props, source, mats["props"], true, true);
                        colliders++;
                        break;
                    case "Windows":
                        MeshObject(props, source, mats["windows"], false, false);
                        break;
                    case "Lighthouse":
                        MeshObject(props, source, mats["props"], true, true);
                        colliders++;
                        break;
                    case "LighthouseLamp":
                        MeshObject(props, source, mats["lamp"], false, false);
                        break;
                    case "Icebergs":
                        MeshObject(props, source, mats["ice"], true, true);
                        colliders++;
                        break;
                    case "IceFloes":
                        MeshObject(props, source, mats["ice"], false, false);
                        break;
                    case "Runways":
                        // Pist yüzeyi çarpışmasız: teması LandingSensor yükseklikten anlar (adadaki pistler gibi).
                        MeshObject(props, source, mats["props"], false, false);
                        break;
                    default:
                        Debug.LogWarning($"[UcakOyunu] Fiyort FBX'inde tanınmayan nesne: {source.name}");
                        break;
                }
            }

            // Arazi LOD'ları: yakında ince ızgara, uzakta kaba ızgara. Boyut elle: 2,4 km'lik parça ~1,7 km'ye kadar LOD0.
            foreach (var pair in chunks)
            {
                if (pair.Value.Count < 2) continue;
                var holder = terrain.Find(pair.Key);
                var group = holder.gameObject.AddComponent<LODGroup>();
                var levels = pair.Value.Values.ToArray();
                var lods = new LOD[levels.Length];
                for (int i = 0; i < levels.Length; i++)
                    lods[i] = new LOD(i == levels.Length - 1 ? 0f : 0.45f / (i + 1), new Renderer[] { levels[i] });
                group.SetLODs(lods);
                group.RecalculateBounds();
                group.size = 1000f;
                group.fadeMode = LODFadeMode.None;
            }

            // Serbest Uçuş pistleri (görünüşleri FBX'te, mantıkları burada)
            var runwayRoot = Child(root.transform, "RunwaySites");
            foreach (var json in meta.runways ?? Array.Empty<RunwayJson>())
            {
                var runway = new GameObject($"Runway_{json.id}").AddComponent<Runway>();
                runway.transform.SetParent(runwayRoot, false);
                runway.Configure(json.Site);
            }

            CreateWater(root.transform, mats["water"], meta.waterLevel);
            var ground = new GameObject("GroundCollider");
            ground.transform.SetParent(root.transform, false);
            var box = ground.AddComponent<BoxCollider>();
            box.center = new Vector3(0f, meta.waterLevel - 10f, 0f);
            box.size = new Vector3(meta.extent * 2f, 20f, meta.extent * 2f);

            // Gece: fener huzmesi (kutup ışıkları gece gökyüzü gölgelendiricisinde çizilir, bkz. MapSetup)
            var night = Child(root.transform, "NightFX");
            UiKit.SetEnum(night.gameObject.AddComponent<DayNightObject>(), "visibility", (int)DayNightObject.Visibility.NightOnly);
            var beam = Child(night, "LighthouseBeam");
            beam.position = meta.lighthouseLamp.Vector;
            beam.gameObject.AddComponent<Rotator>();
            Renderer(beam, SaveMesh(BeamMesh(), ArtFolder + "/Mesh_LighthouseBeam.asset"), mats["beam"]);

            var prefab = PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
            UnityEngine.Object.DestroyImmediate(root);
            AssetDatabase.SaveAssets();
            Debug.Log($"[UcakOyunu] Buzul Fiyortu prefabı: {chunks.Count} arazi parçası, {triangles} üçgen (tüm LOD'lar), {colliders} çarpıştırıcı → {PrefabPath}");
            return prefab;
        }

        private static void ConfigureImporter()
        {
            if (!(AssetImporter.GetAtPath(FbxPath) is ModelImporter importer)) return;
            importer.globalScale = 1f;
            importer.useFileScale = true;
            importer.importBlendShapes = false;
            importer.importVisibility = false;
            importer.importCameras = false;
            importer.importLights = false;
            importer.materialImportMode = ModelImporterMaterialImportMode.None;
            importer.animationType = ModelImporterAnimationType.None;
            importer.importAnimation = false;
            importer.isReadable = false;
            importer.meshCompression = ModelImporterMeshCompression.Off;
            importer.importNormals = ModelImporterNormals.Import;
            importer.importTangents = ModelImporterTangents.None;
            importer.weldVertices = true;
            importer.optimizeMeshPolygons = true;
            importer.optimizeMeshVertices = true;
            importer.generateSecondaryUV = false;
            importer.addCollider = false;
            importer.indexFormat = ModelImporterIndexFormat.Auto;
            importer.SaveAndReimport();
        }

        /// <summary>Çarpıştırıcı örgüleri derlemede pişsin: okunamaz örgüler cihazda MeshCollider'a verilebilsin, yükleme hızlansın.</summary>
        private static void EnsureCollisionPrebake()
        {
            if (PlayerSettings.bakeCollisionMeshes) return;
            PlayerSettings.bakeCollisionMeshes = true;
            Debug.Log("[UcakOyunu] Player Settings: Prebake Collision Meshes açıldı (fiyort arazisi çarpıştırıcıları için).");
        }

        public static MapHeightField BuildHeightField(MetaJson meta)
        {
            AircraftDataSetup.EnsureFolder(MapSetup.MapFolder);
            AssetDatabase.ImportAsset(HeightBytesPath);
            var bytes = AssetDatabase.LoadAssetAtPath<TextAsset>(HeightBytesPath);
            var field = AssetDatabase.LoadAssetAtPath<MapHeightField>(HeightFieldPath);
            if (field == null)
            {
                field = ScriptableObject.CreateInstance<MapHeightField>();
                AssetDatabase.CreateAsset(field, HeightFieldPath);
            }
            field.Configure(bytes, meta.n, meta.extent, meta.heightScale, meta.heightOffset);
            EditorUtility.SetDirty(field);
            return field;
        }

        private static Transform Child(Transform parent, string name)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            return go.transform;
        }

        private static MeshRenderer MeshObject(Transform parent, Transform source, Material material, bool castShadows, bool collider)
        {
            var go = new GameObject(source.name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = source.localPosition;
            go.transform.localRotation = source.localRotation;
            go.transform.localScale = source.localScale;
            var mesh = source.GetComponent<MeshFilter>().sharedMesh;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = castShadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
            renderer.receiveShadows = true;
            renderer.lightProbeUsage = LightProbeUsage.Off;
            if (collider) go.AddComponent<MeshCollider>().sharedMesh = mesh;
            return renderer;
        }

        private static void Renderer(Transform target, Mesh mesh, Material material)
        {
            target.gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = target.gameObject.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.lightProbeUsage = LightProbeUsage.Off;
            renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
        }

        private static void CreateWater(Transform root, Material material, float level)
        {
            var water = EditorAssetUtil.VisualPrimitive(PrimitiveType.Plane, "Water", root, new Vector3(0f, level, 0f),
                new Vector3(WaterSize / 10f, 1f, WaterSize / 10f), material);
            var renderer = water.GetComponent<MeshRenderer>();
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = true;
            water.AddComponent<WaterSurface>();
        }

        private static Mesh SaveMesh(Mesh mesh, string path)
        {
            var existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (existing == null)
            {
                AssetDatabase.CreateAsset(mesh, path);
                return mesh;
            }
            EditorUtility.CopySerialized(mesh, existing);
            UnityEngine.Object.DestroyImmediate(mesh);
            EditorUtility.SetDirty(existing);
            return existing;
        }

        // ---------------- Malzemeler ve dokular ----------------

        public static Dictionary<string, Material> Materials()
        {
            AircraftDataSetup.EnsureFolder(MaterialFolder);
            var detail = DetailTexture();
            var m = new Dictionary<string, Material>
            {
                ["terrain"] = VertexMaterial("M_Fjord_Terrain", Color.white, detail, 0.42f, 14f, 190f, 1f, 0f, 1.25f),
                ["props"] = VertexMaterial("M_Fjord_Props", Color.white, detail, 0.16f, 3f, 40f, 0.6f, 0f),
                ["ice"] = VertexMaterial("M_Fjord_Ice", Color.white, detail, 0.12f, 6f, 60f, 1.3f, 0f),
                ["windows"] = VertexMaterial("M_Fjord_Windows", new Color(0.11f, 0.12f, 0.14f), detail, 0f, 3f, 40f, 1f, 0f),
                ["windowsNight"] = VertexMaterial("M_Fjord_WindowsNight", new Color(0.11f, 0.12f, 0.14f), detail, 0f, 3f, 40f, 0.4f, 2.4f),
                ["lamp"] = VertexMaterial("M_Fjord_Lamp", new Color(0.28f, 0.3f, 0.34f), detail, 0f, 3f, 40f, 1.2f, 0f),
                ["lampNight"] = VertexMaterial("M_Fjord_LampNight", new Color(0.28f, 0.3f, 0.34f), detail, 0f, 3f, 40f, 0.5f, 6f),
                ["water"] = WaterMaterial(),

                ["beam"] = GlowMaterial("M_Fjord_LighthouseBeam", new Color(1f, 0.9f, 0.62f), 0.55f, null, Vector4.zero, Vector4.zero),
            };
            AssetDatabase.SaveAssets();
            return m;
        }

        public static Material LoadMaterial(string name) => AssetDatabase.LoadAssetAtPath<Material>($"{MaterialFolder}/{name}.mat");

        private static Material GetMaterial(string name, Shader shader)
        {
            string path = $"{MaterialFolder}/{name}.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, path);
            }
            mat.shader = shader;
            return mat;
        }

        private static Material VertexMaterial(string name, Color tint, Texture2D detail, float detailStrength, float detailScale,
            float macroScale, float specular, float emission, float ambient = 1f)
        {
            var shader = Shader.Find(VertexShaderName) ?? throw new InvalidOperationException($"{VertexShaderName} gölgelendiricisi yok.");
            var mat = GetMaterial(name, shader);
            mat.SetColor("_BaseColor", tint);
            mat.SetTexture("_DetailMap", detail);
            mat.SetFloat("_DetailStrength", detailStrength);
            mat.SetFloat("_DetailScale", detailScale);
            mat.SetFloat("_MacroScale", macroScale);
            mat.SetFloat("_SmoothnessScale", 1f);
            mat.SetFloat("_Specular", specular);
            mat.SetFloat("_AmbientScale", ambient);
            mat.SetFloat("_EmissionStrength", emission);
            mat.enableInstancing = false;
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static Material GlowMaterial(string name, Color color, float intensity, Texture2D pattern, Vector4 scroll, Vector4 pulse)
        {
            var shader = Shader.Find(GlowShaderName) ?? throw new InvalidOperationException($"{GlowShaderName} gölgelendiricisi yok.");
            var mat = GetMaterial(name, shader);
            mat.SetColor("_Color", color);
            mat.SetFloat("_Intensity", intensity);
            mat.SetTexture("_NoiseTex", pattern);
            mat.SetVector("_Scroll", scroll);
            mat.SetVector("_Pulse", pulse);
            mat.renderQueue = (int)RenderQueue.Transparent;
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static Material WaterMaterial()
        {
            var mat = GetMaterial("M_Fjord_Water", EditorAssetUtil.LitShader);
            mat.SetTexture("_BaseMap", null);
            mat.SetColor("_BaseColor", new Color(0.045f, 0.155f, 0.19f));
            mat.SetFloat("_Smoothness", 0.94f);
            mat.SetFloat("_Metallic", 0f);
            CityTextures.EnsureAll(false);
            mat.SetTexture("_BumpMap", AssetDatabase.LoadAssetAtPath<Texture2D>(CityTextures.WaterNormalPath));
            mat.SetFloat("_BumpScale", 0.5f);
            mat.EnableKeyword("_NORMALMAP");
            mat.SetTextureScale("_BaseMap", new Vector2(WaterSize / 40f, WaterSize / 40f));
            mat.enableInstancing = false;
            EditorUtility.SetDirty(mat);
            return mat;
        }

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

        /// <summary>Kenarları birleşen değer gürültüsü (0..1).</summary>
        private static float TileNoise(float u, float v, int cells, int salt)
        {
            u *= cells;
            v *= cells;
            int x0 = Mathf.FloorToInt(u), y0 = Mathf.FloorToInt(v);
            float fx = u - x0, fy = v - y0;
            fx = fx * fx * (3f - 2f * fx);
            fy = fy * fy * (3f - 2f * fy);
            int W(int i) => ((i % cells) + cells) % cells;
            float a = Hash(W(x0), W(y0), salt), b = Hash(W(x0 + 1), W(y0), salt);
            float c = Hash(W(x0), W(y0 + 1), salt), d = Hash(W(x0 + 1), W(y0 + 1), salt);
            return Mathf.Lerp(Mathf.Lerp(a, b, fx), Mathf.Lerp(c, d, fx), fy);
        }

        /// <summary>Gri, döşenen ayrıntı dokusu (ortalama 0.5): kaya tanesi, kar dalgası.</summary>
        private static Texture2D DetailTexture() => GrayTexture(ArtFolder + "/T_Fjord_Detail.png", 512, 512, (u, v) =>
        {
            float n = TileNoise(u, v, 8, 1) * 0.30f + TileNoise(u, v, 16, 2) * 0.25f + TileNoise(u, v, 32, 3) * 0.2f +
                      TileNoise(u, v, 64, 4) * 0.15f + TileNoise(u, v, 128, 5) * 0.1f;
            float ridge = 1f - Mathf.Abs(TileNoise(u, v, 24, 6) * 2f - 1f);
            return Mathf.Clamp01(0.5f + (n - 0.5f) * 0.9f - Mathf.Pow(ridge, 8f) * 0.12f);
        }, true);

        /// <summary>Kutup ışığı perdesi: yatayda ışın şeritleri (u döşenir).</summary>
        public static Texture2D AuroraTexture() => GrayTexture(ArtFolder + "/T_Fjord_AuroraRays.png", 512, 64, (u, v) =>
        {
            float rays = TileNoise(u, 0.5f, 24, 11) * 0.5f + TileNoise(u, 0.5f, 64, 12) * 0.35f + TileNoise(u, 0.5f, 160, 13) * 0.15f;
            float fold = 0.6f + 0.4f * TileNoise(u, v * 0.25f, 6, 14);
            return Mathf.Clamp01(Mathf.Pow(rays, 1.6f) * 1.8f * fold);
        }, false);

        private static Texture2D GrayTexture(string path, int width, int height, Func<float, float, float> value, bool repeatV)
        {
            var existing = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            if (existing != null) return existing;
            var tex = new Texture2D(width, height, TextureFormat.RGBA32, false);
            var pixels = new Color32[width * height];
            for (int y = 0; y < height; y++)
            for (int x = 0; x < width; x++)
            {
                byte g = (byte)Mathf.RoundToInt(value((x + 0.5f) / width, (y + 0.5f) / height) * 255f);
                pixels[y * width + x] = new Color32(g, g, g, 255);
            }
            tex.SetPixels32(pixels);
            tex.Apply();
            File.WriteAllBytes(path, tex.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(path);
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.textureType = TextureImporterType.Default;
            importer.sRGBTexture = false;
            importer.alphaSource = TextureImporterAlphaSource.None;
            importer.wrapModeU = TextureWrapMode.Repeat;
            importer.wrapModeV = repeatV ? TextureWrapMode.Repeat : TextureWrapMode.Clamp;
            importer.mipmapEnabled = true;
            importer.filterMode = FilterMode.Trilinear;
            importer.anisoLevel = 4;
            importer.maxTextureSize = Mathf.Max(width, height);
            importer.SetPlatformTextureSettings(new TextureImporterPlatformSettings
            {
                name = "iPhone", overridden = true, maxTextureSize = Mathf.Max(width, height), format = TextureImporterFormat.ASTC_6x6,
            });
            importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        // ---------------- Gece nesneleri ----------------

        /// <summary>Fenerin iki karşıt ışık huzmesi (420 m, hafif aşağı eğik), uca doğru sönümlenir.</summary>
        private static Mesh BeamMesh()
        {
            var vertices = new List<Vector3>();
            var colors = new List<Color>();
            var triangles = new List<int>();
            const int sides = 12;
            foreach (float dir in new[] { 1f, -1f })
            {
                int start = vertices.Count;
                for (int i = 0; i < sides; i++)
                {
                    float a = i * Mathf.PI * 2f / sides;
                    var ring = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f);
                    vertices.Add(ring * 1.2f);
                    vertices.Add(new Vector3(ring.x * 26f, ring.y * 26f - 22f, 420f * dir));
                    colors.Add(new Color(1f, 0.95f, 0.8f, 0.55f));
                    colors.Add(new Color(1f, 0.9f, 0.7f, 0f));
                }
                for (int i = 0; i < sides; i++)
                {
                    int a0 = start + i * 2, a1 = start + ((i + 1) % sides) * 2;
                    triangles.AddRange(new[] { a0, a0 + 1, a1, a1, a0 + 1, a1 + 1 });
                }
            }
            var mesh = new Mesh { name = "LighthouseBeam" };
            mesh.SetVertices(vertices);
            mesh.SetColors(colors);
            mesh.SetUVs(0, vertices.Select(_ => new Vector2(0.5f, 0.5f)).ToList());
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateBounds();
            return mesh;
        }

        // ---------------- Bölümler ----------------

        private sealed class ArcadeSpec
        {
            public string Id, Name, Description;
            public float ThreeStarSpeed;
        }

        // Zorluk: ağız (geniş, alçak) → buzul (tırmanış) → boğaz (dar kanyon, şelale).
        private static readonly ArcadeSpec[] ArcadeSpecs =
        {
            new ArcadeSpec { Id = "fiyort_agzi", Name = "Fiyort Ağzı", Description = "Denizden fiyorta gir, geniş kıvrımları izle.", ThreeStarSpeed = 74f },
            new ArcadeSpec { Id = "buzul_dili", Name = "Buzul Dili", Description = "Buzdağlarının arasından buzulun sırtına tırman.", ThreeStarSpeed = 70f },
            new ArcadeSpec { Id = "kuzgun_bogazi", Name = "Kuzgun Boğazı", Description = "Daracık kanyon, şelale ve donmuş göl. Dikkatli uç!", ThreeStarSpeed = 80f },
        };

        private static readonly (string pilot, string aircraft, float skill)[] RaceRivals =
            { ("Ayaz", "dogan", 0.9f), ("Tipi", "kartal", 0.9f), ("Kuzgun", "simsek", 0.82f) };

        private static readonly (string aircraft, int count, float skill)[][] DogfightWaves =
        {
            new[] { ("dogan", 2, 0.45f) },
            new[] { ("dogan", 2, 0.5f), ("kartal", 1, 0.5f) },
            new[] { ("kartal", 2, 0.55f), ("simsek", 1, 0.55f) },
        };

        public sealed class Courses
        {
            public readonly List<CourseData> arcade = new List<CourseData>();
            public readonly List<RaceData> races = new List<RaceData>();
            public readonly List<DogfightData> dogfights = new List<DogfightData>();
            public readonly List<FreeFlightData> flights = new List<FreeFlightData>();
        }

        /// <summary>Fjord_Meta.json'daki rotalardan fiyort bölümlerini oluşturur/günceller.</summary>
        public static Courses CreateCourses(GameConfig config, MapData map)
        {
            var meta = LoadMeta();
            var result = new Courses();
            for (int i = 0; i < ArcadeSpecs.Length; i++)
            {
                var json = Find(meta, ArcadeSpecs[i].Id);
                if (json != null) result.arcade.Add(CreateArcade(ArcadeSpecs[i], json, 100 + i, map));
            }
            var race = Find(meta, "fiyort_turu");
            if (race != null) result.races.Add(CreateRace(race, config, map));
            var mission = Find(meta, "buzul_devriye");
            if (mission != null) result.dogfights.Add(CreateDogfight(mission, config, map));
            if (meta.runways != null && meta.pois != null) result.flights.AddRange(CreateFlights(meta, map));
            return result;
        }

        // ---------------- Serbest Uçuş ----------------

        private const float DropRadius = 90f, DropHeight = 140f, PhotoRadius = 150f;

        /// <summary>Zorluk: gezinti (süre yok) → posta (teslimat) → buzul keşfi (fotoğraf + uzak piste iniş, süreli).</summary>
        private static List<FreeFlightData> CreateFlights(MetaJson meta, MapData map)
        {
            var sites = meta.runways.ToDictionary(r => r.id, r => r.Site);
            var p = meta.pois;
            var flights = new List<FreeFlightData>
            {
                Flight("fiyort_gezinti", 0, "Fiyort Gezintisi", "Süre yok: fiyortu gez, balonları topla, istediğin piste in.", map, sites["ada"],
                    80, 0f, 60f, 90f, true,
                    new FlightTask { type = FlightTaskType.Balloon, label = "Balonları topla",
                        hint = "Adadan kalk, fiyorta gir. Balonların içinden geç; buzlu gölde de bir pist var!",
                        points = meta.balloons.Select(b => b.Vector).ToList(), radius = 36f },
                    new FlightTask { type = FlightTaskType.Land, label = "Bir piste in", hint = "Halkaları izle, FREN'e bas ve yavaşça alçal." }),
                Flight("fiyort_posta", 1, "Fiyort Postası", "Fenere, köye ve göl kampına erzak bırak, buz pistine in.", map, sites["ada"],
                    130, 0f, 150f, 205f, false,
                    Deliver("Fenere erzak bırak", "Deniz fenerinin üstünden alçaktan geç: kutu kendiliğinden bırakılır.", p.lighthouse.Vector),
                    Deliver("Köye yardım bırak", "Fiyortun batı kıyısındaki köyün üstünden alçaktan geç.", p.village.Vector),
                    Deliver("Göl kampına erzak bırak", "Boğazdan ya da vadiden donmuş göle çık; kulübelerin üstünden geç.", p.lakeCamp.Vector),
                    new FlightTask { type = FlightTaskType.Land, label = "Göl Pisti'ne in", hint = "Buz pistine vadi tarafından (kuzeybatıdan) yaklaş.", runwayId = "gol" }),
                Flight("buzul_kesfi", 2, "Buzul Keşfi", "Şelaleleri ve buzulu fotoğrafla, adaya geri dön. Süre sınırlı!", map, sites["gol"],
                    190, 420f, 175f, 240f, false,
                    new FlightTask { type = FlightTaskType.Photo, label = "Fotoğrafla",
                        hint = "Işık sütunlarının yanından geç: buzulun önü ve iki şelale. Sıra sana kalmış!",
                        points = new List<Vector3> { p.valleyFallsPhoto.Vector, p.glacierPhoto.Vector, p.gorgeFallsPhoto.Vector }, radius = PhotoRadius },
                    new FlightTask { type = FlightTaskType.Land, label = "Ada Pisti'ne in", hint = "Fiyort boyunca denize in; ada pistine iki yandan da yaklaşabilirsin.", runwayId = "ada" }),
            };
            return flights;
        }

        private static FlightTask Deliver(string label, string hint, Vector3 point) => new FlightTask
        {
            type = FlightTaskType.Deliver, label = label, hint = hint, points = new List<Vector3> { point }, radius = DropRadius, maxHeight = DropHeight
        };

        private static FreeFlightData Flight(string id, int index, string name, string description, MapData map, RunwaySite start,
            int coins, float timeLimit, float threeStar, float twoStar, bool freeRoam, params FlightTask[] tasks)
        {
            var mission = Asset<FreeFlightData>(FreeFlightSetup.MissionFolder, $"Flight_F{index + 1}_{id}");
            mission.id = id;
            mission.displayName = name;
            mission.description = description;
            mission.order = 100 + index;
            mission.map = map;
            mission.startRunwayId = start.id;
            mission.spawnPosition = start.TakeoffPoint;
            mission.spawnForward = start.Forward;
            mission.tasks = tasks.ToList();
            mission.gates = new List<GatePose>();
            mission.rewardCoins = coins;
            mission.timeLimit = timeLimit;
            mission.threeStarTime = threeStar;
            mission.twoStarTime = twoStar;
            mission.freeRoam = freeRoam;
            EditorUtility.SetDirty(mission);
            Debug.Log($"[UcakOyunu] Fiyort Serbest Uçuş {mission.displayName}: {mission.tasks.Count} adım, {mission.rewardCoins} coin, kalkış {start.displayName}");
            return mission;
        }

        private static CourseJson Find(MetaJson meta, string id)
        {
            var json = meta.courses?.FirstOrDefault(c => c.id == id);
            if (json == null) Debug.LogError($"[UcakOyunu] Fjord_Meta.json'da '{id}' rotası yok.");
            return json;
        }

        private static T Asset<T>(string folder, string fileName) where T : ScriptableObject
        {
            AircraftDataSetup.EnsureFolder(folder);
            string path = $"{folder}/{fileName}.asset";
            var asset = AssetDatabase.LoadAssetAtPath<T>(path);
            if (asset != null) return asset;
            asset = ScriptableObject.CreateInstance<T>();
            AssetDatabase.CreateAsset(asset, path);
            return asset;
        }

        private static CourseData CreateArcade(ArcadeSpec spec, CourseJson json, int order, MapData map)
        {
            var course = Asset<CourseData>(MetaSetup.CourseFolder, $"Course_F{order - 99}_{spec.Id}");
            course.id = spec.Id;
            course.displayName = spec.Name;
            course.description = spec.Description;
            course.order = order;
            course.isTutorial = false;
            course.map = map;
            course.spawnPosition = json.spawn.Vector;

            var points = json.points.Select(p => p.Vector).ToList();
            course.gates = new List<GatePose>(points.Count);
            for (int i = 0; i < points.Count; i++)
            {
                Vector3 from = i == 0 ? course.spawnPosition : points[i - 1];
                Vector3 forward = points[i] - from;
                if (i + 1 < points.Count) forward = forward.normalized + (points[i + 1] - points[i]).normalized;
                forward.y *= 0.5f;
                course.gates.Add(new GatePose(points[i], forward, json.radius));
            }
            Vector3 first = points[0] - course.spawnPosition;
            first.y = 0f;
            course.spawnForward = first.sqrMagnitude > 1f ? first.normalized : Vector3.forward;

            float flown = course.PathLength() * 1.08f;
            course.threeStarTime = Mathf.Ceil(flown / spec.ThreeStarSpeed);
            course.twoStarTime = Mathf.Ceil(flown / (spec.ThreeStarSpeed * 0.78f));
            EditorUtility.SetDirty(course);
            Debug.Log($"[UcakOyunu] Fiyort parkuru {course.displayName}: {course.GateCount} halka, {course.PathLength():0} m, 3★ {course.threeStarTime:0} sn");
            return course;
        }

        private static RaceData CreateRace(CourseJson json, GameConfig config, MapData map)
        {
            var race = Asset<RaceData>(RaceSetup.RaceFolder, "Race_F1_fiyort_turu");
            race.id = json.id;
            race.displayName = "Fiyort Turu";
            race.description = "Fiyort, vadi, donmuş göl ve boğazdan geçen uzun tur.";
            race.order = 100;
            race.map = map;
            race.laps = 1;
            var points = json.points.Select(p => p.Vector).ToList();
            var path = new RaceTrackPath(points);
            race.gates = new List<GatePose>(points.Count);
            for (int i = 0; i < points.Count; i++)
            {
                Vector3 forward = path.Tangent(path.PointDistance(i));
                forward.y *= 0.5f;
                race.gates.Add(new GatePose(points[i], forward, json.radius));
            }
            race.spawnPosition = path.Position(-race.startDistance);
            race.spawnForward = path.Tangent(-race.startDistance);
            race.rivals = new List<RaceRivalSpec>();
            foreach (var (pilot, aircraftId, skill) in RaceRivals)
            {
                var aircraft = config.FindAircraft(aircraftId);
                if (aircraft == null) Debug.LogError($"[UcakOyunu] Fiyort Turu: '{aircraftId}' uçağı yok.");
                race.rivals.Add(new RaceRivalSpec { pilotName = pilot, aircraft = aircraft, skill = skill });
            }
            EditorUtility.SetDirty(race);
            Debug.Log($"[UcakOyunu] Fiyort yarışı {race.displayName}: {race.GateCount} kontrol noktası, tur {path.Length:0} m");
            return race;
        }

        private static DogfightData CreateDogfight(CourseJson json, GameConfig config, MapData map)
        {
            var mission = Asset<DogfightData>(DogfightSetup.MissionFolder, "Dogfight_F1_buzul_devriye");
            mission.id = json.id;
            mission.displayName = "Buzul Devriyesi";
            mission.description = "Fiyort ağzında düşman avcıları. Dağların arkasına saklan!";
            mission.order = 100;
            mission.map = map;
            mission.spawnPosition = json.spawn.Vector;
            mission.arenaCenter = json.points[0].Vector;
            mission.arenaRadius = json.arenaRadius;
            mission.ceiling = json.ceiling;
            Vector3 toCenter = mission.arenaCenter - mission.spawnPosition;
            toCenter.y = 0f;
            mission.spawnForward = toCenter.sqrMagnitude > 1f ? toCenter.normalized : Vector3.forward;
            mission.enemyHealthScale = 0.6f;
            mission.enemyDamageScale = 0.55f;
            mission.maxAttackers = 2;
            mission.waves = new List<DogfightWave>();
            foreach (var waveSpec in DogfightWaves)
            {
                var wave = new DogfightWave();
                foreach (var (aircraftId, count, skill) in waveSpec)
                {
                    var aircraft = config.FindAircraft(aircraftId);
                    if (aircraft == null) Debug.LogError($"[UcakOyunu] Buzul Devriyesi: '{aircraftId}' uçağı yok.");
                    wave.enemies.Add(new DogfightEnemySpec { aircraft = aircraft, count = count, skill = skill });
                }
                mission.waves.Add(wave);
            }
            EditorUtility.SetDirty(mission);
            Debug.Log($"[UcakOyunu] Fiyort dogfight {mission.displayName}: {mission.waves.Count} dalga, {mission.EnemyCount} düşman");
            return mission;
        }
    }
}
