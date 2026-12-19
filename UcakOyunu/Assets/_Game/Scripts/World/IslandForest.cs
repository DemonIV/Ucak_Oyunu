using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace UcakOyunu.World
{
    /// <summary>
    /// Adadaki ağaçlar. Sahne açılırken üretilir (sahne dosyası küçük kalır) ve bölge bölge tek mesh'te birleşir:
    /// telefonda bölge başına bir çizim. Çarpıştırıcısı yoktur; ağaç tepesine sürtünmek kaza sayılmaz.
    /// </summary>
    public sealed class IslandForest : MonoBehaviour
    {
        [Tooltip("Dört renkli paleti olan malzeme: 3 yaprak tonu + gövde")]
        [SerializeField] private Material material;
        [Min(0)] [SerializeField] private int treeCount = 1400;
        [Min(100f)] [SerializeField] private float chunkSize = 480f;
        [SerializeField] private int seed = 4711;

        private const int Sides = 6;
        private const float MinHeight = 7f;
        private const float MaxHeight = 210f;
        private const float MaxSlope = 0.7f;

        private sealed class Chunk
        {
            public readonly List<Vector3> vertices = new List<Vector3>();
            public readonly List<Vector3> normals = new List<Vector3>();
            public readonly List<Vector2> uvs = new List<Vector2>();
            public readonly List<int> triangles = new List<int>();
        }

        private void Awake()
        {
            var chunks = new Dictionary<Vector2Int, Chunk>();
            var random = new System.Random(seed);
            int placed = 0;
            for (int attempt = 0; attempt < treeCount * 12 && placed < treeCount; attempt++)
            {
                float x = ((float)random.NextDouble() * 2f - 1f) * IslandMap.HalfSize;
                float z = ((float)random.NextDouble() * 2f - 1f) * IslandMap.HalfSize;
                // Ormanlar küme küme dursun.
                if (Mathf.PerlinNoise((x + 8000f) * 0.0045f, (z + 8000f) * 0.0045f) < 0.48f) continue;
                if (!CanGrow(x, z, out float ground)) continue;

                var key = new Vector2Int(Mathf.FloorToInt(x / chunkSize), Mathf.FloorToInt(z / chunkSize));
                if (!chunks.TryGetValue(key, out var chunk)) chunks[key] = chunk = new Chunk();
                AddTree(chunk, new Vector3(x, ground - 0.5f, z), 9f + (float)random.NextDouble() * 8f, random.Next(3));
                placed++;
            }

            foreach (var pair in chunks) CreateChunk(pair.Key, pair.Value);
        }

        private static bool CanGrow(float x, float z, out float ground)
        {
            ground = IslandMap.Height(x, z);
            if (ground < MinHeight || ground > MaxHeight || IslandMap.IsReserved(x, z)) return false;
            float slopeX = Mathf.Abs(IslandMap.Height(x + 8f, z) - ground) / 8f;
            float slopeZ = Mathf.Abs(IslandMap.Height(x, z + 8f) - ground) / 8f;
            return slopeX + slopeZ <= MaxSlope;
        }

        private void CreateChunk(Vector2Int key, Chunk chunk)
        {
            var mesh = new Mesh { name = $"Trees_{key.x}_{key.y}" };
            if (chunk.vertices.Count > ushort.MaxValue) mesh.indexFormat = IndexFormat.UInt32;
            mesh.SetVertices(chunk.vertices);
            mesh.SetNormals(chunk.normals);
            mesh.SetUVs(0, chunk.uvs);
            mesh.SetTriangles(chunk.triangles, 0);
            mesh.RecalculateBounds();
            mesh.UploadMeshData(true);

            var go = new GameObject(mesh.name);
            go.transform.SetParent(transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
        }

        private static void AddTree(Chunk chunk, Vector3 root, float height, int shade)
        {
            AddCone(chunk, root, height * 0.06f, height * 0.06f, height * 0.3f, 3);
            AddCone(chunk, root + Vector3.up * (height * 0.2f), height * 0.3f, 0f, height * 0.5f, shade);
            AddCone(chunk, root + Vector3.up * (height * 0.5f), height * 0.22f, 0f, height * 0.5f, shade);
        }

        /// <summary>Altı köşeli koni / silindir (tabansız).</summary>
        private static void AddCone(Chunk chunk, Vector3 baseCenter, float bottomRadius, float topRadius, float height, int color)
        {
            int start = chunk.vertices.Count;
            var uv = new Vector2((color + 0.5f) / 4f, 0.5f);
            float tilt = (bottomRadius - topRadius) / height;
            for (int i = 0; i < Sides; i++)
            {
                float angle = i * Mathf.PI * 2f / Sides;
                var side = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
                Vector3 normal = (side + Vector3.up * tilt).normalized;
                chunk.vertices.Add(baseCenter + side * bottomRadius);
                chunk.vertices.Add(baseCenter + side * topRadius + Vector3.up * height);
                chunk.normals.Add(normal);
                chunk.normals.Add(normal);
                chunk.uvs.Add(uv);
                chunk.uvs.Add(uv);

                int a = start + i * 2, b = start + (i + 1) % Sides * 2;
                chunk.triangles.Add(a);
                chunk.triangles.Add(a + 1);
                chunk.triangles.Add(b);
                if (topRadius <= 0f) continue;
                chunk.triangles.Add(b);
                chunk.triangles.Add(a + 1);
                chunk.triangles.Add(b + 1);
            }
        }
    }
}
