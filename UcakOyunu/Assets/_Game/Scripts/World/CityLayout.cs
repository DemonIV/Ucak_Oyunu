using System;
using System.Collections.Generic;
using UnityEngine;

namespace UcakOyunu.World
{
    /// <summary>
    /// Bir uçuş hattının üstü: yatay yarıçap içindeki binalar hattın <see cref="clearance"/> metre altında kalır
    /// (parkur halkalarına, başlangıç koridoruna bina dikilmesin).
    /// </summary>
    [Serializable]
    public struct CityHeightCap
    {
        public Vector3 from;
        public Vector3 to;
        [Tooltip("Yatay yarıçap (m)")] public float radius;
        [Tooltip("Hattın altında boş bırakılan yükseklik (m)")] public float clearance;

        public CityHeightCap(Vector3 from, Vector3 to, float radius, float clearance)
        {
            this.from = from;
            this.to = to;
            this.radius = radius;
            this.clearance = clearance;
        }

        /// <summary>Dikdörtgen alana dikilebilecek en yüksek tepe; hat uzaktaysa +sonsuz.</summary>
        public float MaxTop(Rect area)
        {
            var a = new Vector2(from.x, from.z);
            var b = new Vector2(to.x, to.z);
            if (CityLayout.SegmentRectDistance(a, b, area) >= radius) return float.PositiveInfinity;
            return Mathf.Min(from.y, to.y) - clearance; // hattın en alçak ucu: temkinli
        }
    }

    public enum CitySolid : byte
    {
        /// <summary>Y ekseninde döndürülebilen kutu; center = taban ortası.</summary>
        Box,
        /// <summary>Düzgün çokgen prizma / kesik koni; size.x = alt yarıçap, size.z = üst yarıçap, size.y = boy.</summary>
        Prism,
        /// <summary>center'dan end'e kare kesitli kiriş (köprü halatı, askı).</summary>
        Beam,
        /// <summary>Sivri burunlu tekne gövdesi; size = boy x yükseklik x en, yaw yönü.</summary>
        Hull,
    }

    /// <summary>Şehirdeki düz renkli/düz dokulu parça: çatı üstü ünite, ağaç, köprü, kule, tekne.</summary>
    public struct CityPrimitive
    {
        public CitySolid solid;
        public Vector3 center;
        public Vector3 size;
        public Vector3 end;
        public float yaw;
        public int sides;
        public int material;
        public int color;
        public bool bottomCap;
        /// <summary>Üst kapak yok (üstüne başka parça oturuyor).</summary>
        public bool openTop;
    }

    public enum CityShape : byte { Box, Round }

    public struct CityTier
    {
        /// <summary>x = batı, y = güney kenarı (dünya z), width/height = x/z ölçüsü.</summary>
        public Rect footprint;
        public float bottom, top;
        public CityShape shape;
    }

    public sealed class CityBuilding
    {
        public readonly List<CityTier> tiers = new List<CityTier>(3);
        public int facade;
        public float floorHeight;
        public int uvSeed;
        public float Top => tiers[tiers.Count - 1].top;
        public Vector2 Center => tiers[0].footprint.center;
    }

    /// <summary>
    /// Kıyı şehri: ızgara sokaklar, iki nehir, körfez, merkezde gökdelenler, dışa doğru alçalan mahalleler, parklar,
    /// köprüler, bir seyir kulesi ve tekneler. Tohumdan her seferinde aynı şehir çıkar; çizim işi <see cref="CityGenerator"/>'da.
    /// Bloklar eksen hizalı: bina çarpıştırıcıları döndürülmemiş kutulardır.
    /// </summary>
    public sealed class CityLayout
    {
        // ---------------- Ölçüler ----------------
        /// <summary>Blok aralığı (yol ortasından yol ortasına, m).</summary>
        public const float Block = 120f;
        public const float Road = 20f;
        public const float Sidewalk = 4f;
        public const int HalfBlocks = 24;
        /// <summary>Kara zemini y = 0; su yüzeyi bu kadar aşağıda (rıhtım duvarları).</summary>
        public const float WaterLevel = -5f;
        public const float MinBuilding = 7f;

        // ---------------- Malzeme yuvaları (CityGenerator.materials sırası) ----------------
        public const int FacadeCount = 6;
        public const int RoofMaterial = 6;
        public const int GroundMaterial = 7;
        public const int PropMaterial = 8;
        public const int MaterialCount = 9;

        public static readonly string[] FacadeNames = { "GlassBlue", "GlassTeal", "GlassGold", "Concrete", "Brick", "White" };
        /// <summary>Cephe dokusunda 8 kat x 8 pencere var; kat yüksekliği cephe türüne göre.</summary>
        public static readonly float[] FloorHeights = { 4f, 4f, 4f, 3.6f, 3.3f, 3.5f };
        public const int TileFloors = 8;
        public const int TileBays = 8;
        public const float BayWidth = 3.4f;

        // ---------------- Palet (PropMaterial dokusundaki renkler) ----------------
        public const int White = 0, Concrete = 1, Steel = 2, HullRed = 3, LeafA = 4, LeafB = 5, Trunk = 6, Grass = 7,
            Wood = 8, BridgeRed = 9, DarkGlass = 10, Pond = 11, HullNavy = 12, Deck = 13;
        public const int PaletteSize = 14;
        public static readonly Color[] Palette =
        {
            new Color(0.88f, 0.88f, 0.86f), new Color(0.68f, 0.67f, 0.63f), new Color(0.26f, 0.28f, 0.31f), new Color(0.52f, 0.13f, 0.1f),
            new Color(0.19f, 0.36f, 0.15f), new Color(0.27f, 0.44f, 0.19f), new Color(0.33f, 0.24f, 0.16f), new Color(0.31f, 0.48f, 0.23f),
            new Color(0.43f, 0.31f, 0.2f), new Color(0.66f, 0.21f, 0.12f), new Color(0.1f, 0.16f, 0.22f), new Color(0.13f, 0.31f, 0.37f),
            new Color(0.12f, 0.16f, 0.27f), new Color(0.56f, 0.5f, 0.42f),
        };

        // ---------------- Çıktı ----------------
        public readonly List<CityBuilding> buildings = new List<CityBuilding>();
        public readonly List<CityPrimitive> primitives = new List<CityPrimitive>();
        /// <summary>Kara blokları (zemin dörtgeni: blok + yarım yollar).</summary>
        public readonly List<Vector2Int> landBlocks = new List<Vector2Int>();
        /// <summary>Rıhtım duvarları: kara bloğunun suya bakan kenarı (a→b, normal suya doğru).</summary>
        public readonly List<(Vector2 a, Vector2 b)> quays = new List<(Vector2, Vector2)>();
        /// <summary>Çarpışma kutuları (binalar, köprü, kule).</summary>
        public readonly List<Bounds> solids = new List<Bounds>();
        public Vector2 landmark = new Vector2(float.NaN, float.NaN);

        public int ParkBlocks { get; private set; }

        private readonly System.Random _random;
        private readonly IReadOnlyList<CityHeightCap> _caps;

        private CityLayout(int seed, IReadOnlyList<CityHeightCap> caps)
        {
            _random = new System.Random(seed);
            _caps = caps ?? Array.Empty<CityHeightCap>();
        }

        public static CityLayout Generate(int seed, IReadOnlyList<CityHeightCap> caps)
        {
            var layout = new CityLayout(seed, caps);
            layout.Build();
            return layout;
        }

        // ---------------- Harita ----------------

        /// <summary>Blok su mu: batıda nehir, doğuda L biçimli kanal, güneyde körfez, çevresi deniz.</summary>
        public static bool IsWater(int bx, int bz)
        {
            if (bx < -HalfBlocks || bx >= HalfBlocks || bz < -HalfBlocks || bz >= HalfBlocks) return true;
            if (bx <= -22 || bx >= 20 || bz >= 20) return true;                    // batı, doğu, kuzey kıyısı
            if (Mathf.Abs(bx + 0.5f) + Mathf.Abs(bz + 0.5f) > 37f) return true;    // köşeler yuvarlansın
            if (bx == -13 || bx == -12) return true;                                // batı nehri
            if ((bx == 10 || bx == 11) && bz <= 9) return true;                     // doğu kanalı (kuzey-güney)
            if ((bz == 8 || bz == 9) && bx >= 10) return true;                      // doğu kanalı (doğu kolu)
            bool island = (bx == -3 || bx == -2) && (bz == -18 || bz == -17);       // körfezdeki park adası
            if (bz <= -15 && bx >= -11 && bx <= 9) return !island;                  // körfez: merkez yarımadanın güneyi
            if (bz <= -19 && bx < -11) return true;                                 // batı yakasının güney kıyısı
            if (bz <= -17 && bx > 11) return true;                                  // doğu yakasının güney kıyısı
            return false;
        }

        public static Rect BlockRect(int bx, int bz) => new Rect(bx * Block, bz * Block, Block, Block);

        /// <summary>Kaldırımların içi: bina dikilebilen alan.</summary>
        public static Rect Buildable(int bx, int bz)
        {
            float inset = Road * 0.5f + Sidewalk;
            return new Rect(bx * Block + inset, bz * Block + inset, Block - inset * 2f, Block - inset * 2f);
        }

        /// <summary>0: alçak mahalle, 1: gökdelen merkezi.</summary>
        public static float Towerness(float x, float z)
        {
            float t = Gauss(x, z, 150f, -1150f, 620f);
            t = Mathf.Max(t, 0.85f * Gauss(x, z, -150f, 250f, 480f));
            t = Mathf.Max(t, 0.5f * Gauss(x, z, -1950f, -650f, 430f));
            t = Mathf.Max(t, 0.55f * Gauss(x, z, 1850f, 350f, 460f));
            t += (Mathf.PerlinNoise((x + 9000f) * 0.004f, (z + 9000f) * 0.004f) - 0.5f) * 0.12f;
            return Mathf.Clamp01(t);
        }

        private static float Gauss(float x, float z, float cx, float cz, float radius)
        {
            float dx = (x - cx) / radius, dz = (z - cz) / radius;
            return Mathf.Exp(-(dx * dx + dz * dz));
        }

        private static bool IsCentralPark(int bx, int bz) => bx >= -5 && bx <= -2 && bz >= 3 && bz <= 8;

        // ---------------- Kurulum ----------------

        private void Build()
        {
            var landmarkBlock = ChooseLandmark();
            for (int bz = -HalfBlocks; bz < HalfBlocks; bz++)
            for (int bx = -HalfBlocks; bx < HalfBlocks; bx++)
            {
                if (IsWater(bx, bz)) continue;
                landBlocks.Add(new Vector2Int(bx, bz));
                AddQuays(bx, bz);

                if (landmarkBlock.HasValue && landmarkBlock.Value == new Vector2Int(bx, bz))
                {
                    AddLandmark(bx, bz);
                    continue;
                }
                if (IsPark(bx, bz))
                {
                    AddPark(bx, bz, IsCentralPark(bx, bz) && bx == -4 && bz == 5);
                    continue;
                }
                AddBlock(bx, bz);
            }
            AddBridges();
            AddBoats();
        }

        private bool IsPark(int bx, int bz)
        {
            if (IsCentralPark(bx, bz)) return true;
            if ((bx == -3 || bx == -2) && (bz == -18 || bz == -17)) return true; // ada
            float t = Towerness((bx + 0.5f) * Block, (bz + 0.5f) * Block);
            float h = Hash(bx, bz, 17);
            bool waterfront = IsWater(bx - 1, bz) || IsWater(bx + 1, bz) || IsWater(bx, bz - 1) || IsWater(bx, bz + 1);
            if (waterfront && h < 0.16f) return true;
            return t < 0.55f && h < 0.045f;
        }

        /// <summary>Bloğa göre sabit, tohumdan bağımsız rastgele sayı (harita özellikleri her sahnede aynı kalsın).</summary>
        private static float Hash(int x, int z, int salt)
        {
            unchecked
            {
                uint h = (uint)(x * 73856093) ^ (uint)(z * 19349663) ^ (uint)(salt * 83492791);
                h ^= h >> 13;
                h *= 0x5bd1e995;
                h ^= h >> 15;
                return (h & 0xFFFFFF) / (float)0x1000000;
            }
        }

        private float Range(float min, float max) => min + (float)_random.NextDouble() * (max - min);
        private bool Chance(float p) => _random.NextDouble() < p;

        private float CapTop(Rect area)
        {
            float top = float.PositiveInfinity;
            foreach (var cap in _caps) top = Mathf.Min(top, cap.MaxTop(area));
            return top;
        }

        // ---------------- Bloklar ----------------

        private void AddBlock(int bx, int bz)
        {
            Rect area = Buildable(bx, bz);
            float t = Towerness(area.center.x, area.center.y);

            int nx, nz;
            float gap;
            if (t > 0.42f)
            {
                float r = (float)_random.NextDouble();
                (nx, nz) = r < 0.25f ? (1, 1) : r < 0.45f ? (2, 1) : r < 0.65f ? (1, 2) : (2, 2);
                gap = 7f;
            }
            else if (t > 0.14f)
            {
                float r = (float)_random.NextDouble();
                (nx, nz) = r < 0.5f ? (2, 2) : r < 0.75f ? (3, 2) : (2, 3);
                gap = 3f;
            }
            else
            {
                float r = (float)_random.NextDouble();
                (nx, nz) = r < 0.3f ? (3, 3) : r < 0.6f ? (2, 2) : r < 0.8f ? (3, 2) : (2, 3);
                gap = 3f;
            }

            float w = (area.width - gap * (nx - 1)) / nx;
            float d = (area.height - gap * (nz - 1)) / nz;
            for (int iz = 0; iz < nz; iz++)
            for (int ix = 0; ix < nx; ix++)
            {
                var lot = new Rect(area.x + ix * (w + gap), area.y + iz * (d + gap), w, d);
                float cap = CapTop(lot);
                if (cap < MinBuilding) continue; // uçuş hattının altı: boş meydan
                if (t > 0.42f) AddTower(lot, t, cap);
                else if (t > 0.14f) AddMidRise(lot, t, cap);
                else if (!Chance(0.08f)) AddLowRise(lot, t, cap); // arada bir boş arsa / otopark
            }
        }

        private int PickFacade(params (int facade, float weight)[] options)
        {
            float total = 0f;
            foreach (var o in options) total += o.weight;
            float r = Range(0f, total);
            foreach (var o in options)
            {
                r -= o.weight;
                if (r <= 0f) return o.facade;
            }
            return options[options.Length - 1].facade;
        }

        private CityBuilding NewBuilding(int facade)
        {
            var b = new CityBuilding { facade = facade, floorHeight = FloorHeights[facade], uvSeed = _random.Next(64) };
            buildings.Add(b);
            return b;
        }

        /// <summary>Yüksekliği tam kata yuvarlar (+ korkuluk payı).</summary>
        private static float Floors(float height, float floor) => Mathf.Max(2, Mathf.Round(height / floor)) * floor + 0.8f;

        private void AddTier(CityBuilding b, Rect footprint, float bottom, float top, CityShape shape)
        {
            b.tiers.Add(new CityTier { footprint = footprint, bottom = bottom, top = top, shape = shape });
            solids.Add(new Bounds(new Vector3(footprint.center.x, (bottom + top) * 0.5f, footprint.center.y),
                new Vector3(footprint.width, top - bottom, footprint.height)));
        }

        private static Rect Inset(Rect r, float x, float z) => new Rect(r.x + x, r.y + z, r.width - 2f * x, r.height - 2f * z);

        private void AddTower(Rect lot, float t, float cap)
        {
            int facade = PickFacade((0, 0.4f), (1, 0.25f), (2, 0.2f), (5, 0.15f));
            float floor = FloorHeights[facade];
            float height = Mathf.Lerp(60f, 270f, Mathf.SmoothStep(0f, 1f, (t - 0.42f) / 0.58f)) * Range(0.7f, 1.25f);
            height = Mathf.Min(height, 320f, cap);
            float top = Mathf.Min(Floors(height, floor), cap);
            if (top < MinBuilding) return;

            float bottom = 0f;
            Rect body = Inset(lot, Range(2f, 6f), Range(2f, 6f));
            if (Chance(0.35f) && lot.width > 38f && lot.height > 38f && top > 70f)
            {
                // Geniş kaide + üstünde ince kule.
                float podium = Floors(Range(10f, 22f), FloorHeights[3]);
                var pb = NewBuilding(Chance(0.5f) ? 3 : 5);
                AddTier(pb, Inset(lot, 1f, 1f), 0f, podium, CityShape.Box);
                AddRoofUnits(Inset(lot, 1f, 1f), podium, 2);
                bottom = podium;
                body = Inset(lot, Range(7f, 12f), Range(7f, 12f));
            }
            if (top - bottom < floor * 2f) return;

            var b = NewBuilding(facade);
            if (Chance(0.12f) && Mathf.Abs(body.width - body.height) < 12f)
            {
                // Yuvarlak kule.
                float side = Mathf.Min(body.width, body.height);
                var square = new Rect(body.center.x - side * 0.5f, body.center.y - side * 0.5f, side, side);
                AddTier(b, square, bottom, top, CityShape.Round);
                AddTowerTop(square, top, true);
                return;
            }

            int tiers = Chance(0.45f) ? 1 : Chance(0.65f) ? 2 : 3;
            float y = bottom;
            Rect footprint = body;
            for (int i = 0; i < tiers; i++)
            {
                bool last = i == tiers - 1;
                float tierTop = last ? top : Mathf.Min(top, Floors(Mathf.Lerp(y, top, Range(0.55f, 0.75f)), floor));
                if (tierTop <= y + floor * 2f || top - tierTop < floor * 2f) tierTop = top;
                AddTier(b, footprint, y, tierTop, CityShape.Box);
                if (tierTop >= top) break;

                // Kademe: üst kat geri çekilir, terasa ünite.
                AddRoofUnits(footprint, tierTop, 1);
                y = tierTop;
                float sx = Range(2.5f, 6f), sz = Range(2.5f, 6f);
                if (footprint.width - 2f * sx < 14f || footprint.height - 2f * sz < 14f) sx = sz = 0f;
                footprint = Inset(footprint, sx, sz);
                if (i == tiers - 2) // son kademe tepeye kadar
                {
                    AddTier(b, footprint, y, top, CityShape.Box);
                    break;
                }
            }
            AddTowerTop(footprint, b.Top, false);
        }

        private void AddTowerTop(Rect roof, float top, bool round)
        {
            float span = Mathf.Min(roof.width, roof.height);
            if (top > 150f && span > 22f && Chance(0.3f))
            {
                // Helikopter pisti: koyu sekizgen plaka.
                primitives.Add(new CityPrimitive
                {
                    solid = CitySolid.Prism, center = new Vector3(roof.center.x, top, roof.center.y),
                    size = new Vector3(span * 0.4f, 0.6f, span * 0.4f), sides = 8, material = PropMaterial, color = Steel,
                });
                return;
            }
            if (top > 170f && Chance(0.25f))
            {
                float mast = Range(18f, 55f);
                primitives.Add(new CityPrimitive
                {
                    solid = CitySolid.Prism, center = new Vector3(roof.center.x, top, roof.center.y),
                    size = new Vector3(1.4f, mast, 0.35f), sides = 4, material = PropMaterial, color = Steel,
                });
                solids.Add(new Bounds(new Vector3(roof.center.x, top + mast * 0.5f, roof.center.y), new Vector3(2f, mast, 2f)));
            }
            if (!round) AddRoofUnits(roof, top, _random.Next(1, 4));
        }

        private void AddMidRise(Rect lot, float t, float cap)
        {
            int facade = PickFacade((3, 0.35f), (5, 0.25f), (4, 0.15f), (0, 0.15f), (1, 0.1f));
            float floor = FloorHeights[facade];
            float height = Mathf.Lerp(16f, 95f, (t - 0.14f) / 0.28f) * Range(0.6f, 1.3f);
            float top = Mathf.Min(Floors(Mathf.Min(height, cap), floor), cap);
            if (top < MinBuilding) return;

            var b = NewBuilding(facade);
            Rect body = Inset(lot, 1f, 1f);
            float lower = Floors(top * Range(0.6f, 0.8f), floor);
            if (Chance(0.3f) && top > 30f && lower < top - floor * 2f)
            {
                AddTier(b, body, 0f, lower, CityShape.Box);
                AddRoofUnits(body, lower, 1);
                body = Inset(body, Range(3f, 6f), Range(3f, 6f));
                AddTier(b, body, lower, top, CityShape.Box);
            }
            else
            {
                AddTier(b, body, 0f, top, CityShape.Box);
            }
            if (Chance(0.12f)) AddWaterTower(body, b.Top);
            else AddRoofUnits(body, b.Top, _random.Next(1, 3));
        }

        private void AddLowRise(Rect lot, float t, float cap)
        {
            int facade = PickFacade((4, 0.45f), (3, 0.3f), (5, 0.25f));
            float floor = FloorHeights[facade];
            float height = Range(8f, 24f) + t * 40f;
            float top = Mathf.Min(Floors(Mathf.Min(height, cap), floor), cap);
            if (top < MinBuilding) return;

            var b = NewBuilding(facade);
            Rect body = Inset(lot, 1f, 1f);
            AddTier(b, body, 0f, top, CityShape.Box);
            if (top > 12f && Chance(0.1f)) AddWaterTower(body, top);
            else if (Chance(0.4f)) AddRoofUnits(body, top, 1);
        }

        private void AddRoofUnits(Rect roof, float top, int count)
        {
            for (int i = 0; i < count; i++)
            {
                float w = Range(2.5f, 5f), d = Range(2.5f, 6f), h = Range(1.5f, 3.2f);
                if (roof.width < w + 4f || roof.height < d + 4f) return;
                float x = Range(roof.xMin + w * 0.5f + 1.5f, roof.xMax - w * 0.5f - 1.5f);
                float z = Range(roof.yMin + d * 0.5f + 1.5f, roof.yMax - d * 0.5f - 1.5f);
                primitives.Add(new CityPrimitive
                {
                    solid = CitySolid.Box, center = new Vector3(x, top, z), size = new Vector3(w, h, d), material = PropMaterial, color = i % 2 == 0 ? Concrete : White,
                });
            }
        }

        /// <summary>Ahşap su deposu: dört ayak üstünde silindir, konik kapak.</summary>
        private void AddWaterTower(Rect roof, float top)
        {
            if (roof.width < 10f || roof.height < 10f) return;
            float x = Range(roof.xMin + 5f, roof.xMax - 5f), z = Range(roof.yMin + 5f, roof.yMax - 5f);
            float legs = Range(3f, 5f), r = Range(2.2f, 3f), h = Range(4f, 5.5f);
            for (int i = 0; i < 4; i++)
            {
                float a = i * Mathf.PI * 0.5f + Mathf.PI * 0.25f;
                primitives.Add(new CityPrimitive
                {
                    solid = CitySolid.Box, center = new Vector3(x + Mathf.Cos(a) * r * 0.75f, top, z + Mathf.Sin(a) * r * 0.75f),
                    size = new Vector3(0.35f, legs, 0.35f), material = PropMaterial, color = Steel,
                });
            }
            primitives.Add(new CityPrimitive
            {
                solid = CitySolid.Prism, center = new Vector3(x, top + legs, z), size = new Vector3(r, h, r), sides = 10,
                material = PropMaterial, color = Wood, bottomCap = true,
            });
            primitives.Add(new CityPrimitive
            {
                solid = CitySolid.Prism, center = new Vector3(x, top + legs + h, z), size = new Vector3(r * 1.05f, r * 0.6f, 0f), sides = 10,
                material = PropMaterial, color = Steel,
            });
        }

        // ---------------- Parklar ----------------

        private void AddPark(int bx, int bz, bool pond)
        {
            ParkBlocks++;
            float inset = Road * 0.5f;
            var lawn = new Rect(bx * Block + inset, bz * Block + inset, Block - inset * 2f, Block - inset * 2f);
            primitives.Add(new CityPrimitive
            {
                solid = CitySolid.Box, center = new Vector3(lawn.center.x, 0f, lawn.center.y), size = new Vector3(lawn.width, 0.12f, lawn.height),
                material = PropMaterial, color = Grass,
            });
            if (pond)
            {
                primitives.Add(new CityPrimitive
                {
                    solid = CitySolid.Prism, center = new Vector3(lawn.center.x, 0.12f, lawn.center.y), size = new Vector3(34f, 0.05f, 34f),
                    sides = 18, material = PropMaterial, color = Pond,
                });
            }

            int trees = _random.Next(10, 17);
            for (int i = 0; i < trees; i++)
            {
                float x = Range(lawn.xMin + 5f, lawn.xMax - 5f), z = Range(lawn.yMin + 5f, lawn.yMax - 5f);
                if (pond && Vector2.Distance(new Vector2(x, z), lawn.center) < 42f) continue;
                AddTree(new Vector3(x, 0.12f, z), Range(8f, 15f));
            }
        }

        private void AddTree(Vector3 root, float height)
        {
            float r = height * Range(0.28f, 0.38f);
            primitives.Add(new CityPrimitive
            {
                solid = CitySolid.Prism, center = root, size = new Vector3(height * 0.05f, height * 0.4f, height * 0.04f), sides = 5,
                material = PropMaterial, color = Trunk, openTop = true,
            });
            int leaf = Chance(0.5f) ? LeafA : LeafB;
            float mid = height * 0.62f;
            primitives.Add(new CityPrimitive
            {
                solid = CitySolid.Prism, center = root + Vector3.up * (height * 0.3f), size = new Vector3(r * 0.35f, mid - height * 0.3f, r),
                sides = 7, material = PropMaterial, color = leaf, openTop = true, bottomCap = true,
            });
            primitives.Add(new CityPrimitive
            {
                solid = CitySolid.Prism, center = root + Vector3.up * mid, size = new Vector3(r, height - mid, r * 0.15f), sides = 7,
                material = PropMaterial, color = leaf,
            });
        }

        // ---------------- Kıyı ----------------

        private void AddQuays(int bx, int bz)
        {
            float x0 = bx * Block, x1 = x0 + Block, z0 = bz * Block, z1 = z0 + Block;
            // a→b: suya bakan yüzün sol alt → sağ alt köşesi (normal = up x (b - a)).
            if (IsWater(bx, bz - 1)) quays.Add((new Vector2(x0, z0), new Vector2(x1, z0)));
            if (IsWater(bx + 1, bz)) quays.Add((new Vector2(x1, z0), new Vector2(x1, z1)));
            if (IsWater(bx, bz + 1)) quays.Add((new Vector2(x1, z1), new Vector2(x0, z1)));
            if (IsWater(bx - 1, bz)) quays.Add((new Vector2(x0, z1), new Vector2(x0, z0)));
        }

        // ---------------- Seyir kulesi ----------------

        private static readonly Vector2Int[] LandmarkCandidates = { new Vector2Int(-11, -6), new Vector2Int(-10, -10), new Vector2Int(6, -4), new Vector2Int(-14, 2) };
        private const float LandmarkHeight = 445f;

        private Vector2Int? ChooseLandmark()
        {
            foreach (var c in LandmarkCandidates)
            {
                if (IsWater(c.x, c.y) || IsPark(c.x, c.y)) continue;
                if (CapTop(Buildable(c.x, c.y)) >= LandmarkHeight) return c;
            }
            return null;
        }

        private void AddLandmark(int bx, int bz)
        {
            Rect area = Buildable(bx, bz);
            Vector2 c = area.center;
            landmark = c;
            var p = new Vector3(c.x, 0f, c.y);

            // Alçak, sekizgen giriş binası.
            primitives.Add(new CityPrimitive { solid = CitySolid.Prism, center = p, size = new Vector3(34f, 9f, 30f), sides = 8, material = PropMaterial, color = Concrete });
            primitives.Add(new CityPrimitive { solid = CitySolid.Prism, center = p + Vector3.up * 9f, size = new Vector3(30f, 0.6f, 30f), sides = 8, material = PropMaterial, color = Steel });
            solids.Add(new Bounds(p + Vector3.up * 4.5f, new Vector3(64f, 9f, 64f)));

            // Gövde, seyir terası, anten.
            primitives.Add(new CityPrimitive { solid = CitySolid.Prism, center = p, size = new Vector3(10f, 300f, 6.5f), sides = 12, material = PropMaterial, color = Concrete });
            primitives.Add(new CityPrimitive { solid = CitySolid.Prism, center = p + Vector3.up * 286f, size = new Vector3(9f, 8f, 21f), sides = 16, material = PropMaterial, color = Concrete, bottomCap = true });
            primitives.Add(new CityPrimitive { solid = CitySolid.Prism, center = p + Vector3.up * 294f, size = new Vector3(21f, 9f, 21f), sides = 16, material = PropMaterial, color = DarkGlass });
            primitives.Add(new CityPrimitive { solid = CitySolid.Prism, center = p + Vector3.up * 303f, size = new Vector3(21f, 5f, 14f), sides = 16, material = PropMaterial, color = White });
            primitives.Add(new CityPrimitive { solid = CitySolid.Prism, center = p + Vector3.up * 300f, size = new Vector3(6.5f, 40f, 4.5f), sides = 12, material = PropMaterial, color = Concrete });
            primitives.Add(new CityPrimitive { solid = CitySolid.Prism, center = p + Vector3.up * 330f, size = new Vector3(8f, 6f, 8f), sides = 12, material = PropMaterial, color = DarkGlass, bottomCap = true });
            primitives.Add(new CityPrimitive { solid = CitySolid.Prism, center = p + Vector3.up * 336f, size = new Vector3(2.2f, LandmarkHeight - 336f, 0.5f), sides = 8, material = PropMaterial, color = White });
            solids.Add(new Bounds(p + Vector3.up * 168f, new Vector3(18f, 336f, 18f)));
            solids.Add(new Bounds(p + Vector3.up * 297f, new Vector3(40f, 22f, 40f)));
            solids.Add(new Bounds(p + Vector3.up * ((LandmarkHeight + 336f) * 0.5f), new Vector3(4f, LandmarkHeight - 336f, 4f)));
        }

        // ---------------- Köprüler ----------------

        private void AddBridges()
        {
            // Batı nehri (x: -1560..-1320): asma köprüler; yol çizgileri z = k * Block.
            foreach (int k in new[] { -11, -4, 3, 10 })
                if (!IsWater(-14, k) && !IsWater(-11, k) && !IsWater(-14, k - 1) && !IsWater(-11, k - 1))
                    AddSuspensionBridge(k * Block, -13 * Block, -11 * Block);

            // Doğu kanalı: kirişli köprüler.
            foreach (int k in new[] { -12, -5, 2 })
                if (!IsWater(9, k) && !IsWater(12, k) && !IsWater(9, k - 1) && !IsWater(12, k - 1))
                    AddGirderBridge(new Vector2(10 * Block - 12f, k * Block), new Vector2(12 * Block + 12f, k * Block));
            foreach (int k in new[] { 14, 17 })
                if (!IsWater(k, 7) && !IsWater(k, 10) && !IsWater(k - 1, 7) && !IsWater(k - 1, 10))
                    AddGirderBridge(new Vector2(k * Block, 8 * Block - 12f), new Vector2(k * Block, 10 * Block + 12f));
        }

        private void AddDeck(Vector2 a, Vector2 b, float width)
        {
            Vector2 mid = (a + b) * 0.5f;
            Vector2 dir = b - a;
            float length = dir.magnitude;
            bool alongX = Mathf.Abs(dir.x) > Mathf.Abs(dir.y);
            var size = alongX ? new Vector3(length, 2.5f, width) : new Vector3(width, 2.5f, length);
            primitives.Add(new CityPrimitive { solid = CitySolid.Box, center = new Vector3(mid.x, -2.5f, mid.y), size = size, material = PropMaterial, color = Steel });
            solids.Add(new Bounds(new Vector3(mid.x, -1.25f, mid.y), size));
            // Korkuluklar.
            Vector2 side = alongX ? new Vector2(0f, width * 0.5f - 0.3f) : new Vector2(width * 0.5f - 0.3f, 0f);
            foreach (float s in new[] { -1f, 1f })
            {
                Vector2 o = mid + side * s;
                var railSize = alongX ? new Vector3(length, 1.1f, 0.4f) : new Vector3(0.4f, 1.1f, length);
                primitives.Add(new CityPrimitive { solid = CitySolid.Box, center = new Vector3(o.x, 0f, o.y), size = railSize, material = PropMaterial, color = Steel });
            }
        }

        private void AddSuspensionBridge(float z, float x0, float x1)
        {
            const float width = 22f, towerHeight = 62f;
            var a = new Vector2(x0 - 12f, z);
            var b = new Vector2(x1 + 12f, z);
            AddDeck(a, b, width);

            float span = x1 - x0;
            float t0 = x0 + span * 0.22f, t1 = x1 - span * 0.22f;
            foreach (float tx in new[] { t0, t1 })
            {
                foreach (float s in new[] { -1f, 1f })
                {
                    var leg = new Vector3(tx, WaterLevel - 1f, z + s * (width * 0.5f + 1.6f));
                    primitives.Add(new CityPrimitive { solid = CitySolid.Box, center = leg, size = new Vector3(3.6f, towerHeight - WaterLevel + 1f, 3.2f), material = PropMaterial, color = BridgeRed });
                    solids.Add(new Bounds(leg + Vector3.up * ((towerHeight - leg.y) * 0.5f), new Vector3(3.6f, towerHeight - leg.y, 3.2f)));
                }
                foreach (float y in new[] { towerHeight - 4f, towerHeight * 0.5f })
                    primitives.Add(new CityPrimitive { solid = CitySolid.Box, center = new Vector3(tx, y, z), size = new Vector3(2.6f, 3f, width + 6.4f), material = PropMaterial, color = BridgeRed });
            }

            // Ana halatlar: kıyıdan kule tepesine, kuleler arasında sarkarak, sonra öbür kıyıya.
            foreach (float s in new[] { -1f, 1f })
            {
                float cz = z + s * (width * 0.5f + 1.6f);
                var points = new List<Vector3> { new Vector3(a.x, 1.5f, cz) };
                points.Add(new Vector3(t0, towerHeight, cz));
                const int segments = 10;
                for (int i = 1; i < segments; i++)
                {
                    float u = i / (float)segments;
                    float y = Mathf.Lerp(towerHeight, 7f, 1f - Mathf.Pow(2f * u - 1f, 2f));
                    points.Add(new Vector3(Mathf.Lerp(t0, t1, u), y, cz));
                }
                points.Add(new Vector3(t1, towerHeight, cz));
                points.Add(new Vector3(b.x, 1.5f, cz));
                for (int i = 0; i + 1 < points.Count; i++)
                    primitives.Add(new CityPrimitive { solid = CitySolid.Beam, center = points[i], end = points[i + 1], size = new Vector3(0.7f, 0f, 0f), material = PropMaterial, color = BridgeRed });

                // Askılar.
                for (int i = 2; i < points.Count - 2; i++)
                {
                    var top = points[i];
                    primitives.Add(new CityPrimitive { solid = CitySolid.Beam, center = new Vector3(top.x, 0.5f, top.z), end = top, size = new Vector3(0.25f, 0f, 0f), material = PropMaterial, color = Steel });
                }
            }
        }

        private void AddGirderBridge(Vector2 a, Vector2 b)
        {
            const float width = 20f;
            AddDeck(a, b, width);
            Vector2 dir = (b - a).normalized;
            float length = Vector2.Distance(a, b);
            foreach (float u in new[] { 0.33f, 0.67f })
            {
                Vector2 p = a + dir * (length * u);
                bool alongX = Mathf.Abs(dir.x) > Mathf.Abs(dir.y);
                // Ayak su altından tabliyenin altına kadar (üst yüzü tabliyeyle çakışmasın).
                float pier = -2.5f - (WaterLevel - 2f);
                var size = alongX ? new Vector3(5f, pier, width - 4f) : new Vector3(width - 4f, pier, 5f);
                primitives.Add(new CityPrimitive { solid = CitySolid.Box, center = new Vector3(p.x, WaterLevel - 2f, p.y), size = size, material = PropMaterial, color = Concrete });
            }
        }

        // ---------------- Tekneler ----------------

        private void AddBoats()
        {
            int placed = 0;
            for (int attempt = 0; attempt < 400 && placed < 22; attempt++)
            {
                int bx = _random.Next(-20, 20), bz = _random.Next(-21, 19);
                if (!IsWater(bx, bz)) continue;
                // Yalnız nehir/körfez: çevresinde kara olan su blokları (açık deniz boş kalsın).
                bool nearLand = !IsWater(bx - 2, bz) || !IsWater(bx + 2, bz) || !IsWater(bx, bz - 2) || !IsWater(bx, bz + 2);
                if (!nearLand) continue;

                Rect r = BlockRect(bx, bz);
                var p = new Vector2(Range(r.xMin + 40f, r.xMax - 40f), Range(r.yMin + 40f, r.yMax - 40f)); // köprülerden uzak
                bool river = bx == -13 || bx == -12 || ((bx == 10 || bx == 11) && bz <= 7);
                float yaw = river ? (Chance(0.5f) ? 0f : 180f) + Range(-8f, 8f) : Range(0f, 360f);
                float length = Chance(0.25f) ? Range(45f, 70f) : Range(14f, 30f);
                AddBoat(new Vector3(p.x, WaterLevel, p.y), yaw, length);
                placed++;
            }
        }

        private void AddBoat(Vector3 waterline, float yaw, float length)
        {
            bool big = length > 40f;
            float width = length * (big ? 0.17f : 0.3f);
            int hull = big ? (Chance(0.5f) ? HullRed : HullNavy) : White;
            primitives.Add(new CityPrimitive
            {
                solid = CitySolid.Hull, center = waterline + Vector3.down * 1.2f, size = new Vector3(length, big ? 4.2f : 2.4f, width),
                yaw = yaw, material = PropMaterial, color = hull,
            });
            Vector3 forward = Quaternion.Euler(0f, yaw, 0f) * Vector3.forward;
            float deck = waterline.y + (big ? 3f : 1.2f);
            if (big)
            {
                primitives.Add(new CityPrimitive
                {
                    solid = CitySolid.Box, center = new Vector3(waterline.x, deck, waterline.z) - forward * (length * 0.32f),
                    size = new Vector3(width * 0.8f, 7f, length * 0.16f), yaw = yaw, material = PropMaterial, color = White,
                });
                for (int i = 0; i < 3; i++)
                {
                    primitives.Add(new CityPrimitive
                    {
                        solid = CitySolid.Box, center = new Vector3(waterline.x, deck, waterline.z) + forward * (length * (0.25f - i * 0.17f)),
                        size = new Vector3(width * 0.75f, 2.6f, length * 0.14f), yaw = yaw, material = PropMaterial,
                        color = i % 2 == 0 ? BridgeRed : Steel,
                    });
                }
            }
            else
            {
                primitives.Add(new CityPrimitive
                {
                    solid = CitySolid.Box, center = new Vector3(waterline.x, deck, waterline.z) - forward * (length * 0.08f),
                    size = new Vector3(width * 0.6f, 1.8f, length * 0.35f), yaw = yaw, material = PropMaterial, color = DarkGlass,
                });
            }
        }

        // ---------------- Geometri yardımcıları ----------------

        internal static float SegmentRectDistance(Vector2 a, Vector2 b, Rect r)
        {
            if (r.Contains(a) || r.Contains(b) || SegmentsCross(a, b, new Vector2(r.xMin, r.yMin), new Vector2(r.xMax, r.yMax))
                || SegmentsCross(a, b, new Vector2(r.xMin, r.yMax), new Vector2(r.xMax, r.yMin)))
                return 0f;
            float d = Mathf.Min(PointRectDistance(a, r), PointRectDistance(b, r));
            d = Mathf.Min(d, PointSegmentDistance(new Vector2(r.xMin, r.yMin), a, b));
            d = Mathf.Min(d, PointSegmentDistance(new Vector2(r.xMax, r.yMin), a, b));
            d = Mathf.Min(d, PointSegmentDistance(new Vector2(r.xMin, r.yMax), a, b));
            return Mathf.Min(d, PointSegmentDistance(new Vector2(r.xMax, r.yMax), a, b));
        }

        private static float PointRectDistance(Vector2 p, Rect r)
        {
            float dx = Mathf.Max(r.xMin - p.x, 0f, p.x - r.xMax);
            float dz = Mathf.Max(r.yMin - p.y, 0f, p.y - r.yMax);
            return Mathf.Sqrt(dx * dx + dz * dz);
        }

        private static float PointSegmentDistance(Vector2 p, Vector2 a, Vector2 b)
        {
            Vector2 ab = b - a;
            float t = ab.sqrMagnitude > 0f ? Mathf.Clamp01(Vector2.Dot(p - a, ab) / ab.sqrMagnitude) : 0f;
            return Vector2.Distance(p, a + ab * t);
        }

        /// <summary>İki doğru parçası kesişiyor mu (dikdörtgenin köşegenleriyle: parça dikdörtgenin içinden geçiyor mu).</summary>
        private static bool SegmentsCross(Vector2 a, Vector2 b, Vector2 c, Vector2 d)
        {
            float Cross(Vector2 o, Vector2 p, Vector2 q) => (p.x - o.x) * (q.y - o.y) - (p.y - o.y) * (q.x - o.x);
            float d1 = Cross(c, d, a), d2 = Cross(c, d, b), d3 = Cross(a, b, c), d4 = Cross(a, b, d);
            return ((d1 > 0f && d2 < 0f) || (d1 < 0f && d2 > 0f)) && ((d3 > 0f && d4 < 0f) || (d3 < 0f && d4 > 0f));
        }
    }
}
