using UnityEngine;

namespace UcakOyunu.Flight
{
    /// <summary>
    /// Dünya uzayında çalışan, kendiliğinden yaymayan parçacık sistemlerine elle parçacık bırakma.
    /// İz efektleri (füze dumanı, egzoz, yangın) kare hızından bağımsız olsun diye yol boyunca eşit aralıkla bırakılır.
    /// </summary>
    public static class VfxEmit
    {
        /// <summary>
        /// from→to yolu boyunca her <paramref name="spacing"/> metrede bir parçacık. <paramref name="carry"/> son parçacıktan
        /// beri gidilen yoldur (çağrılar arasında saklanır). Hız: <paramref name="velocity"/> + rastgele sapma.
        /// </summary>
        public static int Along(ParticleSystem system, Vector3 from, Vector3 to, float spacing, ref float carry,
            Vector3 velocity, float spread, float size, float lifetime, Color color, int max = 48)
        {
            if (system == null || spacing <= 0f) return 0;
            Vector3 delta = to - from;
            float length = delta.magnitude;
            float d = spacing - carry;
            if (d > length)
            {
                carry += length;
                return 0;
            }

            Vector3 dir = length > 1e-5f ? delta / length : Vector3.zero;
            var p = new ParticleSystem.EmitParams { startColor = color, startLifetime = lifetime };
            int count = 0;
            for (; d <= length && count < max; d += spacing, count++)
            {
                p.position = from + dir * d;
                p.velocity = velocity + Random.insideUnitSphere * spread;
                p.startSize = size * Random.Range(0.75f, 1.25f);
                p.rotation = Random.Range(0f, 360f);
                system.Emit(p, 1);
            }
            carry = length - (d - spacing);
            return count;
        }

        /// <summary>Bir noktada, dağılan hızlarla bir anda birkaç parçacık (patlama, ateşleme).</summary>
        public static void Burst(ParticleSystem system, Vector3 position, int count, Vector3 velocity, float spread,
            float size, float lifetime, Color color, float positionJitter = 0f)
        {
            if (system == null) return;
            var p = new ParticleSystem.EmitParams { startColor = color };
            for (int i = 0; i < count; i++)
            {
                p.position = position + Random.insideUnitSphere * positionJitter;
                p.velocity = velocity + Random.insideUnitSphere * spread;
                p.startSize = size * Random.Range(0.7f, 1.3f);
                p.startLifetime = lifetime * Random.Range(0.75f, 1.25f);
                p.rotation = Random.Range(0f, 360f);
                system.Emit(p, 1);
            }
        }
    }
}
