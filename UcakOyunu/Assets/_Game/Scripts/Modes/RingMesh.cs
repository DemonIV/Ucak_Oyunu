using UnityEngine;

namespace UcakOyunu.Modes
{
    /// <summary>Halka kapıları için tek bir torus mesh'i üretir ve paylaştırır (yarıçap 1, XY düzleminde).</summary>
    public static class RingMesh
    {
        private static Mesh _shared;

        /// <summary>Ana yarıçap 1; boru kalınlığı tubeRatio (halka ölçeklenince kalınlık da ölçeklenir).</summary>
        public static Mesh Shared => _shared != null ? _shared : _shared = Build(1f, 0.07f, 48, 10);

        public static Mesh Build(float radius, float tube, int segments, int sides)
        {
            var vertices = new Vector3[(segments + 1) * (sides + 1)];
            var normals = new Vector3[vertices.Length];
            var uvs = new Vector2[vertices.Length];
            var triangles = new int[segments * sides * 6];

            int v = 0;
            for (int s = 0; s <= segments; s++)
            {
                float a = s * Mathf.PI * 2f / segments;
                var center = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f) * radius;
                var outward = center.normalized;
                for (int k = 0; k <= sides; k++)
                {
                    float b = k * Mathf.PI * 2f / sides;
                    var normal = outward * Mathf.Cos(b) + Vector3.forward * Mathf.Sin(b);
                    vertices[v] = center + normal * tube;
                    normals[v] = normal;
                    uvs[v] = new Vector2((float)s / segments, (float)k / sides);
                    v++;
                }
            }

            int t = 0;
            for (int s = 0; s < segments; s++)
            for (int k = 0; k < sides; k++)
            {
                int a0 = s * (sides + 1) + k;
                int b0 = (s + 1) * (sides + 1) + k;
                triangles[t++] = a0;
                triangles[t++] = b0;
                triangles[t++] = a0 + 1;
                triangles[t++] = a0 + 1;
                triangles[t++] = b0;
                triangles[t++] = b0 + 1;
            }

            var mesh = new Mesh { name = "RingMesh" };
            mesh.vertices = vertices;
            mesh.normals = normals;
            mesh.uv = uvs;
            mesh.triangles = triangles;
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}
