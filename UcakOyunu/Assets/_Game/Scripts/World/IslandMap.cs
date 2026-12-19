using UnityEngine;

namespace UcakOyunu.World
{
    /// <summary>Haritadaki bir pistin yeri ve ölçüleri.</summary>
    public readonly struct RunwaySite
    {
        public readonly string id;
        public readonly string displayName;
        public readonly Vector2 center;
        public readonly float elevation;
        /// <summary>Pist yönü (derece, kuzey = 0, doğu = 90).</summary>
        public readonly float heading;
        public readonly float length;
        public readonly float width;
        /// <summary>Pistin iki yanında düz bırakılan alan (m).</summary>
        public readonly float sideMargin;

        public RunwaySite(string id, string displayName, Vector2 center, float elevation, float heading, float length,
            float width, float sideMargin)
        {
            this.id = id;
            this.displayName = displayName;
            this.center = center;
            this.elevation = elevation;
            this.heading = heading;
            this.length = length;
            this.width = width;
            this.sideMargin = sideMargin;
        }

        public Quaternion Rotation => Quaternion.Euler(0f, heading, 0f);
        public Vector3 Forward => Rotation * Vector3.forward;
        /// <summary>Pist yüzeyinin merkezi.</summary>
        public Vector3 Center => new Vector3(center.x, elevation + IslandMap.RunwayThickness, center.y);
        /// <summary>Kalkış noktası: pistin başı, tekerlekler yerde.</summary>
        public Vector3 TakeoffPoint => Center - Forward * (length * 0.5f - 40f) + Vector3.up * Runway.GearHeight;
    }

    /// <summary>
    /// Serbest Uçuş adalarının haritası. Yükseklik sabit bir fonksiyondan gelir: sahne kurucu araziyi bundan üretir,
    /// görevler hedefleri buna göre yerleştirir, oyun da uçağı yeniden havaya koyarken buna bakar.
    /// </summary>
    public static class IslandMap
    {
        /// <summary>Arazi ±bu kadar (m); ötesi açık deniz.</summary>
        public const float HalfSize = 2400f;
        public const float SeaBed = -30f;
        /// <summary>Pist yüzeyinin araziden yüksekliği (m).</summary>
        public const float RunwayThickness = 0.5f;

        public const string MainRunway = "merkez";
        public const string IsletRunway = "adacik";
        public const string PeakRunway = "yayla";

        public static readonly RunwaySite[] Runways =
        {
            new RunwaySite(MainRunway, "Merkez Havaalanı", new Vector2(-150f, -700f), 18f, 90f, 760f, 40f, 130f),
            new RunwaySite(IsletRunway, "Adacık Pisti", new Vector2(1700f, -1650f), 14f, 45f, 560f, 34f, 45f),
            new RunwaySite(PeakRunway, "Kartal Yuvası", new Vector2(660f, 900f), 235f, 130f, 440f, 30f, 40f),
        };

        public static readonly Vector2 Village = new Vector2(-900f, -150f);
        public static readonly Vector2 Lighthouse = new Vector2(-1950f, -1450f);
        public static readonly Vector2 Ruins = new Vector2(-1750f, 1650f);
        public static readonly Vector2 Peak = new Vector2(430f, 640f);
        public static readonly Vector2 Shipwreck = new Vector2(1900f, 150f);

        public const float VillageElevation = 20f;
        public const float LighthouseElevation = 22f;
        private const float VillageRadius = 170f;
        private const float LighthouseRadius = 55f;
        /// <summary>Pistin iki ucundan sonra düz kalan alan: geç değen uçak da duracak yer bulur (m).</summary>
        private const float Overrun = 120f;

        private readonly struct Island
        {
            public readonly Vector2 center, radii;
            public readonly float height;

            public Island(float x, float z, float radiusX, float radiusZ, float height)
            {
                center = new Vector2(x, z);
                radii = new Vector2(radiusX, radiusZ);
                this.height = height;
            }
        }

        private static readonly Island[] Islands =
        {
            new Island(0f, 0f, 1400f, 1330f, 16f),        // ana ada
            new Island(1700f, -1650f, 620f, 560f, 12f),   // adacık
            new Island(-1950f, -1450f, 260f, 240f, 14f),  // fener adası
            new Island(-1750f, 1650f, 430f, 400f, 14f),   // harabe adası
            new Island(1950f, 1250f, 190f, 160f, 12f),    // kayalık
        };

        public static bool TryGetRunway(string id, out RunwaySite site)
        {
            foreach (var r in Runways)
            {
                if (r.id != id) continue;
                site = r;
                return true;
            }
            site = default;
            return false;
        }

        /// <summary>Arazi yüksekliği (m); deniz altında negatif.</summary>
        public static float Height(float x, float z)
        {
            float height = SeaBed;
            float inland = -1f;
            foreach (var island in Islands)
            {
                float e = Inland(island, x, z);
                inland = Mathf.Max(inland, e);
                float ground = e < 0f ? Mathf.Max(SeaBed, e * 150f) : island.height * Smooth(0f, 0.16f, e);
                height = Mathf.Max(height, ground);
            }

            if (inland > 0f)
            {
                float fade = Smooth(0.04f, 0.3f, inland);
                height += fade * (Noise(x, z, 0.0035f, 5f) * 26f + Noise(x, z, 0.011f, 71f) * 8f - 8f);
                height += fade * Mountains(x, z);
            }
            return Flatten(x, z, height);
        }

        /// <summary>Uçağın üstünden uçtuğu yüzey: kara ya da deniz.</summary>
        public static float Surface(float x, float z) => Mathf.Max(0f, Height(x, z));

        /// <summary>Yüzeyin <paramref name="above"/> m üstündeki nokta.</summary>
        public static Vector3 Above(float x, float z, float above) => new Vector3(x, Surface(x, z) + above, z);
        public static Vector3 Above(Vector2 place, float above) => Above(place.x, place.y, above);

        /// <summary>Ana adadaki kanyonun orta çizgisi (z'ye göre x).</summary>
        public static float CanyonX(float z) => -60f + 110f * Mathf.Sin((z - 100f) / 190f);

        /// <summary>Pist, köy gibi düzlenmiş yer mi (ağaç konmaz).</summary>
        public static bool IsReserved(float x, float z)
        {
            foreach (var site in Runways)
                if (RunwayWeight(site, x, z) > 0.05f) return true;
            return CircleWeight(Village, VillageRadius, 150f, x, z) > 0.5f ||
                   CircleWeight(Lighthouse, LighthouseRadius, 60f, x, z) > 0.5f;
        }

        // ---------------- Yükseklik parçaları ----------------

        /// <summary>Kıyıda 0, adanın içine doğru artar; denizde negatif.</summary>
        private static float Inland(in Island island, float x, float z)
        {
            float dx = (x - island.center.x) / island.radii.x;
            float dz = (z - island.center.y) / island.radii.y;
            float wobble = (Noise(x, z, 0.0021f, 11f) - 0.5f) * 0.3f + (Noise(x, z, 0.006f, 37f) - 0.5f) * 0.1f;
            return 1f - Mathf.Sqrt(dx * dx + dz * dz) + wobble;
        }

        private static float Mountains(float x, float z)
        {
            float m = Mathf.Max(Cone(x, z, Peak, 640f, 560f), Cone(x, z, new Vector2(-560f, 640f), 520f, 360f));
            m = Mathf.Max(m, Cone(x, z, Ruins, 300f, 90f));
            m = Mathf.Max(m, Cone(x, z, new Vector2(1950f, 1250f), 150f, 120f));

            // Kanyonun içinden geçtiği yüksek plato.
            float px = (x + 60f) / 430f, pz = (z - 680f) / 560f;
            float plateau = 190f * Smooth(0f, 0.55f, 1f - Mathf.Sqrt(px * px + pz * pz));
            m = Mathf.Max(m, plateau);

            float ridge = 1f - Mathf.Abs(Noise(x, z, 0.0045f, 91f) * 2f - 1f);
            m *= 0.75f + 0.35f * ridge;

            float carve = (1f - Smooth(70f, 180f, Mathf.Abs(x - CanyonX(z)))) * Smooth(40f, 180f, z);
            return m * (1f - 0.97f * carve);
        }

        private static float Flatten(float x, float z, float height)
        {
            foreach (var site in Runways) height = Mathf.Lerp(height, site.elevation, RunwayWeight(site, x, z));
            height = Mathf.Lerp(height, VillageElevation, CircleWeight(Village, VillageRadius, 150f, x, z));
            return Mathf.Lerp(height, LighthouseElevation, CircleWeight(Lighthouse, LighthouseRadius, 60f, x, z));
        }

        private static float RunwayWeight(in RunwaySite site, float x, float z)
        {
            float r = site.heading * Mathf.Deg2Rad;
            float dx = x - site.center.x, dz = z - site.center.y;
            float along = dx * Mathf.Sin(r) + dz * Mathf.Cos(r);
            float across = dx * Mathf.Cos(r) - dz * Mathf.Sin(r);
            float outAlong = Mathf.Max(0f, Mathf.Abs(along) - site.length * 0.5f - Overrun);
            float outAcross = Mathf.Max(0f, Mathf.Abs(across) - site.width * 0.5f - site.sideMargin);
            return 1f - Smooth(0f, 130f, Mathf.Sqrt(outAlong * outAlong + outAcross * outAcross));
        }

        private static float CircleWeight(Vector2 center, float radius, float blend, float x, float z) =>
            1f - Smooth(radius, radius + blend, Vector2.Distance(center, new Vector2(x, z)));

        private static float Cone(float x, float z, Vector2 center, float radius, float height)
        {
            float t = Mathf.Clamp01(1f - Vector2.Distance(center, new Vector2(x, z)) / radius);
            return height * Mathf.Pow(t, 1.4f);
        }

        // Negatif koordinatta Perlin simetrik olduğu için kaydırılır.
        private static float Noise(float x, float z, float frequency, float seed) =>
            Mathf.Clamp01(Mathf.PerlinNoise((x + 8000f) * frequency + seed, (z + 8000f) * frequency + seed * 1.7f));

        private static float Smooth(float from, float to, float value)
        {
            float t = Mathf.InverseLerp(from, to, value);
            return t * t * (3f - 2f * t);
        }
    }
}
