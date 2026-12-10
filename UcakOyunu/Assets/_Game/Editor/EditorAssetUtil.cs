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
