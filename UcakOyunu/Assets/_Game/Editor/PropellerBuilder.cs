using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace UcakOyunu.EditorTools
{
    /// <summary>
    /// Pervaneler: Blender'ın ayırdığı 'Prop_&lt;n&gt;_Hub' + 'Prop_&lt;n&gt;_Blades' parçaları, göbeğe oturan dönüşsüz bir
    /// 'Propeller_&lt;n&gt;' kökünün altına alınır (AircraftVisuals bu kökü +Z çevresinde döndürür). Uçuş devrinde palaların yerini
    /// alan yarı saydam dönme diski de burada üretilir: pala izleri ve uç şeritleri köşe renkleriyle boyanır, doku gerekmez.
    /// </summary>
    public static class PropellerBuilder
    {
        private const int Around = 60;
        private const float SmearAlpha = 0.10f;  // diskin her yerindeki ince tül
        private const float BladeAlpha = 0.34f;  // pala izlerinin ortası

        public sealed class Result
        {
            public readonly List<Transform> Roots = new List<Transform>();
            public readonly List<Renderer> Blades = new List<Renderer>();
            public readonly List<Renderer> Discs = new List<Renderer>();
        }

        /// <param name="bladeCount">Pervane başına pala sayısı (diskteki iz sayısı)</param>
        /// <param name="bands">Pala renkleri: (başlangıç yarıçapı 0..1, renk), içten dışa sıralı</param>
        public static Result Build(Transform root, Transform model, string meshPath, int bladeCount, (float from, Color color)[] bands)
        {
            var result = new Result();
            foreach (var blades in model.GetComponentsInChildren<MeshFilter>()
                         .Where(m => m.name.StartsWith("Prop_") && m.name.EndsWith("_Blades")).OrderBy(m => m.name).ToArray())
            {
                string id = blades.name.Substring("Prop_".Length, blades.name.Length - "Prop_".Length - "_Blades".Length);
                var hub = model.GetComponentsInChildren<MeshFilter>().Single(m => m.name == $"Prop_{id}_Hub");

                var spinner = new GameObject("Propeller_" + id).transform;
                spinner.SetParent(model, false);
                spinner.SetPositionAndRotation(blades.transform.position, root.rotation);
                blades.transform.SetParent(spinner, true);
                hub.transform.SetParent(spinner, true);

                Measure(spinner, hub, out float hubRadius, out _);
                Measure(spinner, blades, out float radius, out float plane);
                var mesh = DiscMesh(meshPath, hubRadius / radius * 0.8f, bladeCount, bands);

                var disc = new GameObject("PropDisc_" + id);
                disc.transform.SetParent(model, false);
                disc.transform.SetPositionAndRotation(spinner.TransformPoint(new Vector3(0f, 0f, plane)), root.rotation);
                disc.transform.localScale = Vector3.one * radius;
                disc.AddComponent<MeshFilter>().sharedMesh = mesh;
                var r = disc.AddComponent<MeshRenderer>();
                r.sharedMaterial = EditorAssetUtil.TrailMaterial(); // köşe renkli, iki yüzlü, saydam
                r.shadowCastingMode = ShadowCastingMode.Off;
                r.receiveShadows = false;
                r.lightProbeUsage = LightProbeUsage.Off;
                r.reflectionProbeUsage = ReflectionProbeUsage.Off;
                r.enabled = false;

                result.Roots.Add(spinner);
                result.Blades.Add(blades.GetComponent<MeshRenderer>());
                result.Discs.Add(r);
            }
            return result;
        }

        /// <summary>Parçanın dönme eksenine (+Z) göre yarıçapı ve eksen boyunca ortası.</summary>
        private static void Measure(Transform spinner, MeshFilter mf, out float radius, out float plane)
        {
            using var data = Mesh.AcquireReadOnlyMeshData(mf.sharedMesh);
            using var verts = new Unity.Collections.NativeArray<Vector3>(data[0].vertexCount, Unity.Collections.Allocator.Temp);
            data[0].GetVertices(verts);
            radius = 0f;
            float lo = float.MaxValue, hi = float.MinValue;
            foreach (var v in verts)
            {
                Vector3 p = spinner.InverseTransformPoint(mf.transform.TransformPoint(v));
                radius = Mathf.Max(radius, new Vector2(p.x, p.y).magnitude);
                lo = Mathf.Min(lo, p.z);
                hi = Mathf.Max(hi, p.z);
            }
            plane = (lo + hi) * 0.5f;
        }

        private static Mesh DiscMesh(string path, float inner, int bladeCount, (float from, Color color)[] bands)
        {
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (mesh == null)
            {
                mesh = new Mesh { name = System.IO.Path.GetFileNameWithoutExtension(path) };
                AssetDatabase.CreateAsset(mesh, path);
            }

            // Halkalar: renk bantlarının iki yanında çift halka (keskin şerit), aralarda düzenli bölme.
            var rings = new List<(float r, Color c)>();
            for (int b = 0; b < bands.Length; b++)
            {
                float from = Mathf.Max(inner, b == 0 ? inner : bands[b].from);
                float to = b + 1 < bands.Length ? bands[b + 1].from : 1f;
                if (to <= from) continue;
                int steps = Mathf.Max(1, Mathf.CeilToInt((to - from) / 0.25f));
                for (int s = 0; s <= steps; s++) rings.Add((Mathf.Lerp(from, to, s / (float)steps), bands[b].color));
            }

            var verts = new List<Vector3>();
            var colors = new List<Color>();
            var tris = new List<int>();
            for (int j = 0; j < rings.Count; j++)
            {
                (float r, Color c) = rings[j];
                float edge = Mathf.SmoothStep(1f, 0.55f, Mathf.InverseLerp(0.93f, 1f, r)); // dış kenar hafif erir
                for (int i = 0; i <= Around; i++)
                {
                    float a = i / (float)Around * Mathf.PI * 2f;
                    float lobe = Mathf.Pow(0.5f + 0.5f * Mathf.Cos(a * bladeCount), 2f);
                    verts.Add(new Vector3(Mathf.Cos(a) * r, Mathf.Sin(a) * r, 0f));
                    colors.Add(new Color(c.r, c.g, c.b, Mathf.Lerp(SmearAlpha, BladeAlpha, lobe) * Mathf.Lerp(1.15f, 0.85f, r) * edge));
                }
            }
            for (int j = 0; j + 1 < rings.Count; j++)
            {
                if (Mathf.Approximately(rings[j].r, rings[j + 1].r)) continue;
                for (int i = 0; i < Around; i++)
                {
                    int a = j * (Around + 1) + i, b = a + Around + 1;
                    tris.AddRange(new[] { a, b, a + 1, a + 1, b, b + 1 });
                }
            }

            mesh.Clear();
            mesh.SetVertices(verts);
            mesh.SetUVs(0, verts.Select(v => new Vector2(v.x, v.y) * 0.5f + Vector2.one * 0.5f).ToList());
            mesh.SetColors(colors);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateBounds();
            EditorUtility.SetDirty(mesh);
            return mesh;
        }
    }
}