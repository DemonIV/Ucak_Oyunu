using System;
using UnityEngine;

namespace UcakOyunu.World
{
    /// <summary>
    /// Haritanın yükseklik alanı (Blender'dan gelen uint16 ızgara, little-endian, satır = kuzeye z, sütun = doğuya x).
    /// Yapay zekâ taban irtifası, güvenli yeniden doğma ve testler (rota arazinin üstünde mi) bunu kullanır.
    /// </summary>
    [CreateAssetMenu(fileName = "Height_", menuName = "UcakOyunu/Map Height Field", order = 7)]
    public sealed class MapHeightField : ScriptableObject
    {
        [SerializeField] private TextAsset data;
        [SerializeField, Min(2)] private int resolution = 641;
        [Tooltip("Izgaranın yarı genişliği (m): x ve z, -extent..+extent")]
        [SerializeField, Min(1f)] private float extent = 6000f;
        [Tooltip("h = değer / ölçek - kaydırma")]
        [SerializeField] private float heightScale = 20f;
        [SerializeField] private float heightOffset = 100f;

        [NonSerialized] private float[] _heights;

        public int Resolution => resolution;
        public float Extent => extent;
        public float Spacing => 2f * extent / (resolution - 1);
        public bool IsValid => data != null && data.bytes.Length >= resolution * resolution * 2;

        public void Configure(TextAsset source, int size, float halfExtent, float scale, float offset)
        {
            data = source;
            resolution = size;
            extent = halfExtent;
            heightScale = scale;
            heightOffset = offset;
            _heights = null;
        }

        private void OnEnable() => _heights = null;

        private float[] Heights
        {
            get
            {
                if (_heights == null) Decode();
                return _heights;
            }
        }

        private void Decode()
        {
            int count = resolution * resolution;
            _heights = new float[count];
            if (data == null) return;
            byte[] bytes = data.bytes;
            if (bytes.Length < count * 2)
            {
                Debug.LogError($"[MapHeightField] {name}: veri {bytes.Length} bayt, {count * 2} bekleniyordu.", this);
                return;
            }
            for (int i = 0; i < count; i++)
                _heights[i] = (bytes[2 * i] | (bytes[2 * i + 1] << 8)) / heightScale - heightOffset;
        }

        /// <summary>Çift doğrusal yükseklik (m). Izgara dışında en yakın kenar değeri.</summary>
        public float Sample(float x, float z)
        {
            float[] h = Heights;
            float step = Spacing;
            float fx = Mathf.Clamp((x + extent) / step, 0f, resolution - 1.001f);
            float fz = Mathf.Clamp((z + extent) / step, 0f, resolution - 1.001f);
            int ix = (int)fx, iz = (int)fz;
            float tx = fx - ix, tz = fz - iz;
            int i = iz * resolution + ix;
            float a = h[i] + (h[i + 1] - h[i]) * tx;
            float b = h[i + resolution] + (h[i + resolution + 1] - h[i + resolution]) * tx;
            return a + (b - a) * tz;
        }

        /// <summary>Daire içindeki en yüksek nokta (merkez + iki halkada 8'er örnek).</summary>
        public float MaxInDisk(float x, float z, float radius)
        {
            float best = Sample(x, z);
            for (int k = 0; k < 8; k++)
            {
                float a = k * Mathf.PI * 0.25f;
                float cx = Mathf.Cos(a), cz = Mathf.Sin(a);
                best = Mathf.Max(best, Sample(x + cx * radius * 0.5f, z + cz * radius * 0.5f));
                best = Mathf.Max(best, Sample(x + cx * radius, z + cz * radius));
            }
            return best;
        }
    }
}
