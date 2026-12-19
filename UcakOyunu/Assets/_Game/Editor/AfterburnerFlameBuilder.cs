using System.Collections.Generic;
using UcakOyunu.Flight;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace UcakOyunu.EditorTools
{
    /// <summary>
    /// Afterburner alevi: iç içe üç koni (çekirdek / orta / dış) + lüle diski. Birim yarıçap, lüleden -Z'ye birim boy;
    /// uv.y lüleden uca 0→1, vertex alfası katman yoğunluğu. Mesh ve malzeme asset olarak saklanır, prefablar paylaşır.
    /// </summary>
    public static class AfterburnerFlameBuilder
    {
        public const string Folder = "Assets/_Game/Art/VFX";
        public const string ShaderName = "UcakOyunu/AfterburnerFlame";
        private const int Around = 20;
        private const int Along = 14;

        // (taban yarıçapı, sivrilik üssü, şişkinlik, katman alfası)
        private static readonly (float radius, float taper, float bulge, float alpha)[] Layers =
        {
            (0.95f, 0.55f, 0.18f, 0.30f),
            (0.72f, 0.75f, 0.10f, 0.50f),
            (0.42f, 1.10f, 0.00f, 1.00f),
        };

        public static Mesh FlameMesh()
        {
            AircraftDataSetup.EnsureFolder(Folder);
            string path = $"{Folder}/AfterburnerFlameMesh.asset";
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (mesh == null)
            {
                mesh = new Mesh { name = "AfterburnerFlame" };
                AssetDatabase.CreateAsset(mesh, path);
            }
            Fill(mesh);
            EditorUtility.SetDirty(mesh);
            return mesh;
        }

        public static Material FlameMaterial()
        {
            AircraftDataSetup.EnsureFolder(Folder);
            string path = $"{Folder}/M_AfterburnerFlame.mat";
            var shader = Shader.Find(ShaderName);
            if (shader == null) throw new System.InvalidOperationException($"{ShaderName} shader'ı bulunamadı.");
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, path);
            }
            mat.shader = shader;
            mat.enableInstancing = false;
            EditorUtility.SetDirty(mat);
            return mat;
        }

        /// <summary>Lüle çıkışına (prefab kökünün uzayında) alev ekler; alev kökün -Z'sine (uçağın arkasına) uzanır.</summary>
        public static AfterburnerFlame Add(Transform root, string name, Vector3 exitLocal, float radius)
        {
            var go = new GameObject(name);
            go.transform.SetParent(root, false);
            go.transform.localPosition = exitLocal;
            go.transform.localRotation = Quaternion.identity;
            go.transform.localScale = new Vector3(radius, radius, radius * 1.2f);
            go.AddComponent<MeshFilter>().sharedMesh = FlameMesh();
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = FlameMaterial();
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            r.lightProbeUsage = LightProbeUsage.Off;
            r.reflectionProbeUsage = ReflectionProbeUsage.Off;
            r.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;
            r.enabled = false;
            return go.AddComponent<AfterburnerFlame>();
        }

        private static void Fill(Mesh mesh)
        {
            var verts = new List<Vector3>();
            var normals = new List<Vector3>();
            var uvs = new List<Vector2>();
            var colors = new List<Color>();
            var tris = new List<int>();

            foreach (var layer in Layers)
            {
                int start = verts.Count;
                for (int j = 0; j <= Along; j++)
                {
                    float t = j / (float)Along;
                    float r = Radius(layer, t);
                    float dr = (Radius(layer, Mathf.Min(1f, t + 0.01f)) - Radius(layer, Mathf.Max(0f, t - 0.01f))) /
                               (Mathf.Min(1f, t + 0.01f) - Mathf.Max(0f, t - 0.01f));
                    for (int i = 0; i <= Around; i++)
                    {
                        float a = i / (float)Around * Mathf.PI * 2f;
                        var radial = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f);
                        verts.Add(radial * r + new Vector3(0f, 0f, -t));
                        // Yüzey z boyunca -t yönünde ilerler: dr/dt < 0 iken normal geriye (-Z) eğilir.
                        normals.Add((radial + new Vector3(0f, 0f, dr)).normalized);
                        uvs.Add(new Vector2(i / (float)Around, t));
                        colors.Add(new Color(1f, 1f, 1f, layer.alpha));
                    }
                }
                for (int j = 0; j < Along; j++)
                for (int i = 0; i < Around; i++)
                {
                    int a = start + j * (Around + 1) + i;
                    int b = a + Around + 1;
                    tris.AddRange(new[] { a, b, a + 1, a + 1, b, b + 1 });
                }
            }

            // Lüle diski: arkadan bakınca sıcak çekirdek.
            int center = verts.Count;
            verts.Add(new Vector3(0f, 0f, -0.01f));
            normals.Add(Vector3.back);
            uvs.Add(new Vector2(0.5f, 0f));
            colors.Add(new Color(1f, 1f, 1f, 0.8f));
            for (int i = 0; i <= Around; i++)
            {
                float a = i / (float)Around * Mathf.PI * 2f;
                verts.Add(new Vector3(Mathf.Cos(a) * 0.85f, Mathf.Sin(a) * 0.85f, -0.01f));
                normals.Add(Vector3.back);
                uvs.Add(new Vector2(i / (float)Around, 0.12f));
                colors.Add(new Color(1f, 1f, 1f, 0.25f));
            }
            for (int i = 0; i < Around; i++)
                tris.AddRange(new[] { center, center + 1 + i, center + 2 + i });

            mesh.Clear();
            mesh.SetVertices(verts);
            mesh.SetNormals(normals);
            mesh.SetUVs(0, uvs);
            mesh.SetColors(colors);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateBounds();
        }

        private static float Radius((float radius, float taper, float bulge, float alpha) layer, float t) =>
            layer.radius * (1f + layer.bulge * Mathf.Sin(Mathf.PI * Mathf.Min(1f, t * 1.4f))) * Mathf.Pow(1f - t, layer.taper);
    }
}
