using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace UcakOyunu.EditorTools
{
    /// <summary>URP uyumlu malzeme ve doku oluşturma yardımcıları.</summary>
    public static class EditorAssetUtil
    {
        public const string MaterialFolder = "Assets/_Game/Art/Materials";
        public const string TextureFolder = "Assets/_Game/Art/Textures";

        public static Shader LitShader
        {
            get
            {
                var pipeline = GraphicsSettings.currentRenderPipeline;
                Shader shader = pipeline != null && pipeline.defaultMaterial != null
                    ? pipeline.defaultMaterial.shader
                    : Shader.Find("Universal Render Pipeline/Lit");
                if (shader == null) throw new System.InvalidOperationException("URP Lit shader bulunamadı.");
                return shader;
            }
        }

        /// <summary>Opak URP Lit malzemesi oluşturur veya günceller.</summary>
        public static Material LitMaterial(string name, Color color, float smoothness = 0.4f, float metallic = 0f,
            Color? emission = null)
        {
            AircraftDataSetup.EnsureFolder(MaterialFolder);
            string path = $"{MaterialFolder}/{name}.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(LitShader);
                AssetDatabase.CreateAsset(mat, path);
            }

            mat.shader = LitShader;
            mat.SetColor("_BaseColor", color);
            mat.SetFloat("_Smoothness", smoothness);
            mat.SetFloat("_Metallic", metallic);
            if (emission.HasValue)
            {
                mat.EnableKeyword("_EMISSION");
                mat.SetColor("_EmissionColor", emission.Value);
                mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            }
            else
            {
                mat.DisableKeyword("_EMISSION");
            }
            EditorUtility.SetDirty(mat);
            return mat;
        }

        /// <summary>İzler (TrailRenderer) için şeffaf, vertex renkli malzeme.</summary>
        public static Material TrailMaterial()
        {
            AircraftDataSetup.EnsureFolder(MaterialFolder);
            string path = $"{MaterialFolder}/M_Trail.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat != null) return mat;

            Shader shader = Shader.Find("Sprites/Default");
            if (shader == null) throw new System.InvalidOperationException("Sprites/Default shader bulunamadı.");
            mat = new Material(shader);
            AssetDatabase.CreateAsset(mat, path);
            return mat;
        }

        /// <summary>Hız hissi için zemin ızgara dokusu üretir (PNG olarak kaydeder).</summary>
        public static Texture2D GridTexture()
        {
            AircraftDataSetup.EnsureFolder(TextureFolder);
            string path = $"{TextureFolder}/T_GroundGrid.png";
            var existing = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            if (existing != null) return existing;

            const int size = 512;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            var baseA = new Color(0.36f, 0.52f, 0.33f);
            var baseB = new Color(0.33f, 0.49f, 0.31f);
            var line = new Color(0.78f, 0.84f, 0.72f);
            var pixels = new Color[size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                bool checker = ((x / 128) + (y / 128)) % 2 == 0;
                Color c = checker ? baseA : baseB;
                bool major = x % 256 < 4 || y % 256 < 4;
                bool minor = x % 64 < 2 || y % 64 < 2;
                if (major) c = line;
                else if (minor) c = Color.Lerp(c, line, 0.35f);
                pixels[y * size + x] = c;
            }
            tex.SetPixels(pixels);
            tex.Apply();
            System.IO.File.WriteAllBytes(path, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(path);

            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.wrapMode = TextureWrapMode.Repeat;
            importer.mipmapEnabled = true;
            importer.anisoLevel = 8;
            importer.filterMode = FilterMode.Trilinear;
            importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        /// <summary>İki renk arasında benekli, kenarları birleşen doku (arazi katmanları).</summary>
        public static Texture2D NoiseTexture(string name, Color a, Color b)
        {
            const int size = 128;
            var random = new System.Random(name.Length * 31 + name[name.Length - 1]);
            var grid = new float[4][];
            for (int octave = 0; octave < grid.Length; octave++)
            {
                int cells = 4 << octave;
                grid[octave] = new float[cells * cells];
                for (int i = 0; i < grid[octave].Length; i++) grid[octave][i] = (float)random.NextDouble();
            }

            return SavedTexture(name, size, size, true, (x, y) =>
            {
                float value = 0f, weight = 0f;
                for (int octave = 0; octave < grid.Length; octave++)
                {
                    int cells = 4 << octave;
                    float u = (float)x / size * cells, v = (float)y / size * cells;
                    int x0 = (int)u, y0 = (int)v, x1 = (x0 + 1) % cells, y1 = (y0 + 1) % cells;
                    float fx = Mathf.SmoothStep(0f, 1f, u - x0), fy = Mathf.SmoothStep(0f, 1f, v - y0);
                    var g = grid[octave];
                    float w = 1f / (octave + 1);
                    value += w * Mathf.Lerp(Mathf.Lerp(g[y0 * cells + x0], g[y0 * cells + x1], fx),
                        Mathf.Lerp(g[y1 * cells + x0], g[y1 * cells + x1], fx), fy);
                    weight += w;
                }
                return Color.Lerp(a, b, Mathf.InverseLerp(0.25f, 0.75f, value / weight));
            });
        }

        /// <summary>Yan yana düz renkler (mesh UV'si rengi seçer).</summary>
        public static Texture2D PaletteTexture(string name, params Color[] colors) =>
            SavedTexture(name, colors.Length * 8, 8, false, (x, _) => colors[x / 8]);

        /// <summary>Opak dokuyu PNG olarak bir kez üretir.</summary>
        private static Texture2D SavedTexture(string name, int width, int height, bool repeat, System.Func<int, int, Color> pixel)
        {
            AircraftDataSetup.EnsureFolder(TextureFolder);
            string path = $"{TextureFolder}/{name}.png";
            var existing = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            if (existing != null) return existing;

            var tex = new Texture2D(width, height, TextureFormat.RGB24, false);
            for (int y = 0; y < height; y++)
            for (int x = 0; x < width; x++) tex.SetPixel(x, y, pixel(x, y));
            tex.Apply();
            System.IO.File.WriteAllBytes(path, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(path);

            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.wrapMode = repeat ? TextureWrapMode.Repeat : TextureWrapMode.Clamp;
            importer.mipmapEnabled = repeat;
            importer.filterMode = repeat ? FilterMode.Trilinear : FilterMode.Point;
            importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        /// <summary>Işıktan etkilenmeyen yarı saydam malzeme (görev ışık sütunları).</summary>
        public static Material GlowMaterial(string name, Color color)
        {
            AircraftDataSetup.EnsureFolder(MaterialFolder);
            string path = $"{MaterialFolder}/{name}.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                Shader shader = Shader.Find("Sprites/Default");
                if (shader == null) throw new System.InvalidOperationException("Sprites/Default shader bulunamadı.");
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, path);
            }
            mat.color = color;
            EditorUtility.SetDirty(mat);
            return mat;
        }

        /// <summary>Halka mesh'ini asset olarak kaydeder (sahneye kaydedilen objeler için; çalışma anında RingMesh.Shared kullanılır).</summary>
        public static Mesh RingMeshAsset()
        {
            const string folder = "Assets/_Game/Art/Meshes";
            AircraftDataSetup.EnsureFolder(folder);
            string path = $"{folder}/RingMesh.asset";
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (mesh != null) return mesh;
            mesh = Modes.RingMesh.Build(1f, 0.07f, 48, 10);
            AssetDatabase.CreateAsset(mesh, path);
            return mesh;
        }

        /// <summary>Beş köşeli yıldız sprite'ı (yumuşatılmış kenarlı) üretir.</summary>
        public static Sprite StarSprite()
        {
            var polygon = new Vector2[10];
            for (int i = 0; i < 10; i++)
            {
                float angle = Mathf.PI * 0.5f + i * Mathf.PI / 5f;
                float radius = i % 2 == 0 ? 0.96f : 0.42f;
                polygon[i] = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle) - 0.06f) * radius;
            }
            return ShapeSprite("T_Star.png", polygon);
        }

        /// <summary>Yukarıyı gösteren üçgen ok sprite'ı.</summary>
        public static Sprite ArrowSprite() => ShapeSprite("T_Arrow.png",
            new[] { new Vector2(0f, 0.95f), new Vector2(0.8f, -0.7f), new Vector2(0f, -0.35f), new Vector2(-0.8f, -0.7f) });

        /// <summary>Düz beyaz (dolan çubuklar; köşeli yuvarlak sprite dolarken bozuluyor).</summary>
        public static Sprite WhiteSprite() => AlphaSprite("T_White.png", _ => 1f);

        /// <summary>Boş halka (kilitlenme göstergesi, nişan noktası).</summary>
        public static Sprite RingSprite() => AlphaSprite("T_Ring.png", p => Band(p.magnitude, 0.88f, 0.07f));

        /// <summary>Hedef çerçevesi: dört köşe ayraç.</summary>
        public static Sprite BracketSprite() => AlphaSprite("T_Bracket.png", p =>
        {
            float x = Mathf.Abs(p.x), y = Mathf.Abs(p.y);
            bool corner = x > 0.5f && y > 0.5f;
            return corner ? Band(Mathf.Max(x, y), 0.88f, 0.07f) : 0f;
        });

        /// <summary>Nişangâh: dört kısa çizgi ve orta nokta.</summary>
        public static Sprite CrosshairSprite() => AlphaSprite("T_Crosshair.png", p =>
        {
            float x = Mathf.Abs(p.x), y = Mathf.Abs(p.y);
            float along = Mathf.Max(x, y), across = Mathf.Min(x, y);
            return p.magnitude < 0.07f || (across < 0.035f && along > 0.45f && along < 0.92f) ? 1f : 0f;
        });

        /// <summary>Kamera simgesi: gövde, vizör çıkıntısı, mercek halkası (görünüm değiştirme düğmesi).</summary>
        public static Sprite CameraSprite() => AlphaSprite("T_CameraIcon.png", p =>
        {
            bool body = Mathf.Abs(p.x) < 0.82f && p.y > -0.55f && p.y < 0.45f;
            bool bump = Mathf.Abs(p.x + 0.35f) < 0.22f && p.y >= 0.45f && p.y < 0.65f;
            float lens = p.magnitude;
            bool hole = lens < 0.36f && lens > 0.22f || lens < 0.12f;
            return (body || bump) && !hole ? 1f : 0f;
        });

        /// <summary>Güneş simgesi: dolu daire + 8 ışın (harita gündüz düğmesi).</summary>
        public static Sprite SunSprite() => AlphaSprite("T_SunIcon.png", p =>
        {
            float r = p.magnitude;
            if (r < 0.42f) return 1f;
            float ray = Mathf.Abs(Mathf.Sin(Mathf.Atan2(p.y, p.x) * 4f));
            return r > 0.58f && r < 0.93f && ray < 0.24f ? 1f : 0f;
        });

        /// <summary>Hilal simgesi (harita gece düğmesi).</summary>
        public static Sprite MoonSprite() => AlphaSprite("T_MoonIcon.png", p =>
            p.magnitude < 0.82f && (p - new Vector2(0.36f, 0.26f)).magnitude > 0.66f ? 1f : 0f);

        /// <summary>Yumuşak nokta (parçacıklar).</summary>
        public static Sprite SoftCircleSprite() => AlphaSprite("T_SoftCircle.png", p =>
        {
            float t = Mathf.Clamp01(1f - p.magnitude);
            return t * t * (3f - 2f * t);
        });

        /// <summary>Kenarları dolu, ortası boş (hasar kızarması).</summary>
        public static Sprite VignetteSprite() => AlphaSprite("T_Vignette.png", p =>
        {
            float t = Mathf.InverseLerp(0.55f, 1.25f, p.magnitude);
            return t * t * (3f - 2f * t);
        });

        private static float Band(float value, float center, float halfWidth) => Mathf.Abs(value - center) <= halfWidth ? 1f : 0f;

        /// <summary>Parçacıklar için yumuşak, vertex renkli şeffaf malzeme.</summary>
        public static Material ParticleMaterial()
        {
            AircraftDataSetup.EnsureFolder(MaterialFolder);
            string path = $"{MaterialFolder}/M_Particle.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat != null) return mat;

            Shader shader = Shader.Find("Sprites/Default");
            if (shader == null) throw new System.InvalidOperationException("Sprites/Default shader bulunamadı.");
            mat = new Material(shader) { mainTexture = SoftCircleSprite().texture };
            AssetDatabase.CreateAsset(mat, path);
            return mat;
        }

        private static bool InsidePolygon(Vector2[] polygon, Vector2 p)
        {
            bool inside = false;
            for (int i = 0, j = polygon.Length - 1; i < polygon.Length; j = i++)
            {
                Vector2 a = polygon[i], b = polygon[j];
                if ((a.y > p.y) != (b.y > p.y) && p.x < (b.x - a.x) * (p.y - a.y) / (b.y - a.y) + a.x)
                    inside = !inside;
            }
            return inside;
        }

        private static Sprite ShapeSprite(string fileName, Vector2[] polygon) =>
            AlphaSprite(fileName, p => InsidePolygon(polygon, p) ? 1f : 0f);

        /// <summary>-1..1 alanındaki saydamlık fonksiyonundan 4x4 örneklemeyle yumuşatılmış beyaz sprite üretir.</summary>
        private static Sprite AlphaSprite(string fileName, System.Func<Vector2, float> alpha)
        {
            AircraftDataSetup.EnsureFolder(TextureFolder);
            string path = $"{TextureFolder}/{fileName}";
            var existing = AssetDatabase.LoadAssetAtPath<Sprite>(path);
            if (existing != null) return existing;

            const int size = 128;
            const int samples = 4;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            var pixels = new Color[size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float sum = 0f;
                for (int sy = 0; sy < samples; sy++)
                for (int sx = 0; sx < samples; sx++)
                {
                    float u = (x + (sx + 0.5f) / samples) / size * 2f - 1f;
                    float v = (y + (sy + 0.5f) / samples) / size * 2f - 1f;
                    sum += alpha(new Vector2(u, v));
                }
                pixels[y * size + x] = new Color(1f, 1f, 1f, sum / (samples * samples));
            }
            tex.SetPixels(pixels);
            tex.Apply();
            System.IO.File.WriteAllBytes(path, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(path);

            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.alphaIsTransparency = true;
            importer.mipmapEnabled = false;
            importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }

        /// <summary>Primitif oluşturur ve çarpıştırıcısını kaldırır (görsel parça).</summary>
        public static GameObject VisualPrimitive(PrimitiveType type, string name, Transform parent, Vector3 localPos,
            Vector3 localScale, Material material, Vector3? localEuler = null)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            Object.DestroyImmediate(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = Quaternion.Euler(localEuler ?? Vector3.zero);
            go.transform.localScale = localScale;
            var renderer = go.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            return go;
        }
    }
}
