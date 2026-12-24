using System;
using UcakOyunu.World;
using UnityEditor;
using UnityEngine;

namespace UcakOyunu.EditorTools
{
    /// <summary>
    /// Şehir dokuları kodla üretilir (lisans derdi yok, keskin): 6 cephe (8 kat x 8 pencere, alfa = parlaklık), çatı çakılı,
    /// tek blokluk sokak dokusu (asfalt, şerit, yaya geçidi, kaldırım), deniz dalgası normali ve düz renk paleti.
    /// Oyunda bunlar tek tek değil, doku dizisi olarak kullanılır (<see cref="EnsureArray"/>): şehir bölge başına tek çizim çağrısı.
    /// </summary>
    public static class CityTextures
    {
        public const string Folder = "Assets/_Game/Art/City";
        private const int FacadeSize = 1024;
        private const int Cell = FacadeSize / CityLayout.TileBays;

        public static string FacadePath(int i) => $"{Folder}/T_City_{CityLayout.FacadeNames[i]}.png";
        public const string RoofPath = Folder + "/T_City_Roof.png";
        public const string GroundPath = Folder + "/T_City_Street.png";
        public const string WaterNormalPath = Folder + "/T_City_WaterNormal.png";
        public const string PalettePath = Folder + "/T_City_Palette.png";

        [MenuItem("Tools/UcakOyunu/Şehir/Dokuları Yeniden Üret")]
        public static void RegenerateAll() => EnsureAll(true);

        public static void EnsureAll(bool force)
        {
            AircraftDataSetup.EnsureFolder(Folder);
            for (int i = 0; i < CityLayout.FacadeCount; i++)
            {
                int style = i;
                Save(FacadePath(i), FacadeSize, FacadeSize, force, (x, y) => Facade(style, x, y), Kind.Color, 1024);
            }
            Save(RoofPath, 1024, 1024, force, Roof, Kind.Color, 1024);
            Save(GroundPath, 1024, 1024, force, Street, Kind.Color, 1024);
            Save(WaterNormalPath, 512, 512, force, WaterNormal, Kind.Normal, 512);
            Save(PalettePath, CityLayout.PaletteSize * 8, 8, force, (x, _) => CityLayout.Palette[x / 8], Kind.Palette, 256);
        }

        private enum Kind { Color, Normal, Palette }

        private static void Save(string path, int width, int height, bool force, Func<int, int, Color> pixel, Kind kind, int maxSize)
        {
            if (!force && AssetDatabase.LoadAssetAtPath<Texture2D>(path) != null) return;

            var pixels = new Color32[width * height];
            for (int y = 0; y < height; y++)
            for (int x = 0; x < width; x++)
                pixels[y * width + x] = pixel(x, y);
            var tex = new Texture2D(width, height, TextureFormat.RGBA32, false);
            tex.SetPixels32(pixels);
            tex.Apply();
            System.IO.File.WriteAllBytes(path, tex.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(path);

            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.textureType = kind == Kind.Normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
            importer.sRGBTexture = kind != Kind.Normal;
            importer.alphaSource = kind == Kind.Color ? TextureImporterAlphaSource.FromInput : TextureImporterAlphaSource.None;
            importer.wrapMode = kind == Kind.Palette ? TextureWrapMode.Clamp : TextureWrapMode.Repeat;
            importer.mipmapEnabled = kind != Kind.Palette;
            importer.filterMode = kind == Kind.Palette ? FilterMode.Point : FilterMode.Trilinear;
            importer.anisoLevel = kind == Kind.Palette ? 0 : 8;
            importer.maxTextureSize = maxSize;
            // Cepheler eğik açıdan görülür: iOS'ta daha keskin sıkıştırma.
            importer.SetPlatformTextureSettings(new TextureImporterPlatformSettings
            {
                name = "iPhone", overridden = true, maxTextureSize = maxSize,
                format = kind == Kind.Palette ? TextureImporterFormat.RGBA32 : TextureImporterFormat.ASTC_4x4,
            });
            importer.SaveAndReimport();
        }

        // ---------------- Yardımcılar ----------------

        private static float Hash(int x, int y, int salt)
        {
            unchecked
            {
                uint h = (uint)(x * 374761393) ^ (uint)(y * 668265263) ^ (uint)(salt * 2147483647);
                h = (h ^ (h >> 13)) * 1274126177u;
                h ^= h >> 16;
                return (h & 0xFFFFFF) / (float)0x1000000;
            }
        }

        /// <summary>Kenarları birleşen değer gürültüsü (0..1); cells, dokunun bir kenarındaki hücre sayısı.</summary>
        private static float TileNoise(float x, float y, int size, int cells, int salt)
        {
            float u = x / size * cells, v = y / size * cells;
            int x0 = Mathf.FloorToInt(u), y0 = Mathf.FloorToInt(v);
            float fx = u - x0, fy = v - y0;
            fx = fx * fx * (3f - 2f * fx);
            fy = fy * fy * (3f - 2f * fy);
            int Wrap(int i) => ((i % cells) + cells) % cells;
            float a = Hash(Wrap(x0), Wrap(y0), salt), b = Hash(Wrap(x0 + 1), Wrap(y0), salt);
            float c = Hash(Wrap(x0), Wrap(y0 + 1), salt), d = Hash(Wrap(x0 + 1), Wrap(y0 + 1), salt);
            return Mathf.Lerp(Mathf.Lerp(a, b, fx), Mathf.Lerp(c, d, fx), fy);
        }

        private static Color WithSmoothness(Color c, float smoothness) => new Color(c.r, c.g, c.b, smoothness);

        private static Color Shade(Color c, float delta) => new Color(c.r + delta, c.g + delta, c.b + delta, c.a);

        // ---------------- Cepheler ----------------

        private static Color Facade(int style, int x, int y)
        {
            int bay = x / Cell, floor = y / Cell;
            int lx = x % Cell, ly = y % Cell;
            float pane = Hash(bay, floor, style * 31 + 7) - 0.5f;          // camdan cama parlaklık farkı
            float sky = Mathf.Sin((x + y) * Mathf.PI * 2f / FacadeSize) * 0.035f; // geniş yansıma bandı (döşenir)
            float grain = (TileNoise(x, y, FacadeSize, 64, style) - 0.5f) * 0.03f;
            switch (style)
            {
                case 0: return CurtainWall(lx, ly, pane, sky, grain,
                    new Color(0.2f, 0.35f, 0.49f), new Color(0.33f, 0.5f, 0.63f), new Color(0.15f, 0.21f, 0.29f), new Color(0.6f, 0.64f, 0.68f), 20, 5);
                case 1: return Ribbon(lx, ly, pane, sky, grain);
                case 2: return CurtainWall(lx, ly, pane, sky, grain,
                    new Color(0.48f, 0.35f, 0.16f), new Color(0.7f, 0.55f, 0.3f), new Color(0.24f, 0.17f, 0.1f), new Color(0.36f, 0.27f, 0.15f), 18, 5);
                case 3: return Punched(x, y, lx, ly, pane, grain);
                case 4: return Brick(x, y, lx, ly, pane);
                default: return WhiteBands(x, y, lx, ly, pane, sky);
            }
        }

        /// <summary>Giydirme cephe: dikey/yatay kayıtlar, kat döşemesi hizasında koyu bant, camlarda kat kat yansıma.</summary>
        private static Color CurtainWall(int lx, int ly, float pane, float sky, float grain, Color glassLow, Color glassHigh,
            Color spandrel, Color frame, int spandrelHeight, int mullion)
        {
            bool vertical = lx < mullion || lx >= Cell - mullion + 1 || Mathf.Abs(lx - Cell / 2) < 1;
            if (vertical) return WithSmoothness(Shade(frame, grain), 0.55f);
            if (ly < spandrelHeight) return WithSmoothness(Shade(spandrel, grain + pane * 0.04f), 0.8f);
            if (ly < spandrelHeight + 3) return WithSmoothness(frame, 0.55f);
            float t = (ly - spandrelHeight) / (float)(Cell - spandrelHeight);
            Color glass = Color.Lerp(glassLow, glassHigh, t * 0.8f);
            glass = Shade(glass, pane * 0.07f + sky + grain); // uzaktan dama tahtası gibi görünmesin
            if (pane > 0.38f && t < 0.45f) glass = Color.Lerp(glass, new Color(0.62f, 0.64f, 0.66f), 0.55f); // perde
            return WithSmoothness(glass, 0.93f);
        }

        /// <summary>Şerit pencere: kalın açık panel bantları arasında koyu yeşil cam.</summary>
        private static Color Ribbon(int lx, int ly, float pane, float sky, float grain)
        {
            if (ly < 36) return WithSmoothness(Shade(new Color(0.56f, 0.6f, 0.58f), grain + (ly < 3 ? -0.08f : 0f)), 0.4f);
            if (lx < 3 || Mathf.Abs(lx - Cell / 2) < 1) return WithSmoothness(new Color(0.17f, 0.2f, 0.2f), 0.5f);
            float t = (ly - 36) / (float)(Cell - 36);
            Color glass = Color.Lerp(new Color(0.1f, 0.25f, 0.27f), new Color(0.2f, 0.37f, 0.37f), t);
            return WithSmoothness(Shade(glass, pane * 0.1f + sky + grain), 0.92f);
        }

        /// <summary>Beton cephe: delik pencereler, açık çerçeve, denizlik, kat hizasında derz.</summary>
        private static Color Punched(int x, int y, int lx, int ly, float pane, float grain)
        {
            var wall = new Color(0.7f, 0.67f, 0.6f);
            float streak = (TileNoise(x, y * 0.08f, FacadeSize, 32, 91) - 0.5f) * 0.05f;
            bool window = lx >= 24 && lx < Cell - 24 && ly >= 32 && ly < 108;
            bool frame = lx >= 20 && lx < Cell - 20 && ly >= 28 && ly < 112;
            if (window)
            {
                float t = (ly - 32) / 76f;
                Color glass = Color.Lerp(new Color(0.09f, 0.12f, 0.16f), new Color(0.2f, 0.26f, 0.32f), t);
                if (ly > 100) glass = Shade(glass, -0.05f);
                if (Mathf.Abs(lx - Cell / 2) < 2) return WithSmoothness(new Color(0.8f, 0.8f, 0.78f), 0.3f);
                return WithSmoothness(Shade(glass, pane * 0.1f), 0.85f);
            }
            if (frame) return WithSmoothness(new Color(0.82f, 0.81f, 0.78f), 0.3f);
            if (ly >= 22 && ly < 28 && lx >= 16 && lx < Cell - 16) return WithSmoothness(new Color(0.8f, 0.78f, 0.72f), 0.2f);
            if (ly < 4) wall = Shade(wall, -0.07f);
            return WithSmoothness(Shade(wall, grain + streak), 0.12f);
        }

        /// <summary>Tuğla: şaşırtmalı tuğla dizisi, beyaz çerçeveli pencere, taş lento ve denizlik.</summary>
        private static Color Brick(int x, int y, int lx, int ly, float pane)
        {
            bool window = lx >= 36 && lx < Cell - 36 && ly >= 26 && ly < 102;
            bool frame = lx >= 32 && lx < Cell - 32 && ly >= 22 && ly < 106;
            if (window)
            {
                if (Mathf.Abs(lx - Cell / 2) < 2 || Mathf.Abs(ly - 64) < 2) return WithSmoothness(new Color(0.86f, 0.86f, 0.83f), 0.3f);
                float t = (ly - 26) / 76f;
                return WithSmoothness(Shade(Color.Lerp(new Color(0.07f, 0.09f, 0.11f), new Color(0.17f, 0.21f, 0.25f), t), pane * 0.1f), 0.8f);
            }
            if (frame) return WithSmoothness(new Color(0.86f, 0.86f, 0.83f), 0.3f);
            if (ly >= 106 && ly < 114 && lx >= 28 && lx < Cell - 28) return WithSmoothness(new Color(0.72f, 0.66f, 0.56f), 0.1f);
            if (ly >= 16 && ly < 22 && lx >= 28 && lx < Cell - 28) return WithSmoothness(new Color(0.72f, 0.66f, 0.56f), 0.1f);

            int row = y / 7;
            int shifted = x + (row % 2) * 8;
            bool mortar = y % 7 == 0 || shifted % 16 == 0;
            if (mortar) return WithSmoothness(new Color(0.6f, 0.56f, 0.5f), 0.05f);
            float brick = Hash(shifted / 16, row, 5) - 0.5f;
            return WithSmoothness(Shade(new Color(0.5f, 0.24f, 0.17f), brick * 0.1f), 0.05f);
        }

        /// <summary>Beyaz modern bina: panel derzleri, kat boyu şerit cam.</summary>
        private static Color WhiteBands(int x, int y, int lx, int ly, float pane, float sky)
        {
            bool glass = ly >= 42 && ly < 104;
            if (glass)
            {
                if (lx < 2 || Mathf.Abs(lx - Cell / 2) < 1) return WithSmoothness(new Color(0.75f, 0.76f, 0.76f), 0.5f);
                float t = (ly - 42) / 62f;
                return WithSmoothness(Shade(Color.Lerp(new Color(0.13f, 0.19f, 0.25f), new Color(0.26f, 0.33f, 0.4f), t), pane * 0.1f + sky), 0.9f);
            }
            var panel = new Color(0.86f, 0.86f, 0.83f);
            if (x % 64 == 0 || ly == 0 || ly == 104) panel = Shade(panel, -0.12f);
            return WithSmoothness(Shade(panel, (TileNoise(x, y, FacadeSize, 32, 13) - 0.5f) * 0.03f), 0.35f);
        }

        // ---------------- Çatı, sokak, deniz ----------------

        /// <summary>
        /// Dört çeyrekli çatı atlası (her çatı bir çeyreğe sığdırılır): açık çakıl, koyu membran, kiremit rengi zift, beyaz membran.
        /// Çeyreğin kenarındaki açık şerit çatı korkuluğu gibi görünür (yukarıdan binalar birbirinden ayrılır).
        /// </summary>
        private static readonly Color[] RoofColors =
        {
            new Color(0.5f, 0.5f, 0.48f), new Color(0.24f, 0.25f, 0.26f), new Color(0.47f, 0.33f, 0.27f), new Color(0.78f, 0.78f, 0.75f),
        };

        private static Color Roof(int x, int y)
        {
            const int half = 512;
            int q = (y / half) * 2 + x / half;
            int lx = x % half, ly = y % half;
            float coarse = TileNoise(x, y, 1024, 16, 21) - 0.5f;
            float fine = Hash(x, y, 3) - 0.5f;
            Color c = Shade(RoofColors[q], coarse * 0.07f + fine * 0.05f);
            int edge = Mathf.Min(Mathf.Min(lx, half - 1 - lx), Mathf.Min(ly, half - 1 - ly));
            if (edge < 10) return WithSmoothness(Shade(RoofColors[q], q == 3 ? -0.12f : 0.14f), 0.1f); // korkuluk
            if (edge < 14) return WithSmoothness(Shade(c, -0.1f), 0.05f);                                  // korkuluk gölgesi
            if (q == 1 || q == 3) { if (lx % 96 < 2 || ly % 128 < 2) c = Shade(c, q == 1 ? 0.05f : -0.06f); } // membran ekleri
            return WithSmoothness(c, q == 3 ? 0.25f : 0.06f);
        }

        /// <summary>Tek blok (120 m): kenarlarda yarım yol, köşede kavşak, yaya geçitleri, kaldırım, iç avlu.</summary>
        private static Color Street(int x, int y)
        {
            const float metersPerPixel = CityLayout.Block / 1024f;
            float mx = (x + 0.5f) * metersPerPixel, mz = (y + 0.5f) * metersPerPixel;
            float dx = Mathf.Min(mx, CityLayout.Block - mx), dz = Mathf.Min(mz, CityLayout.Block - mz);
            const float half = CityLayout.Road * 0.5f;
            float noise = (TileNoise(x, y, 1024, 64, 33) - 0.5f) * 0.03f + (Hash(x, y, 9) - 0.5f) * 0.02f;

            bool roadX = dz < half; // x boyunca uzanan yol (blok kenarı z'de)
            bool roadZ = dx < half;
            if (roadX || roadZ)
            {
                var asphalt = new Color(0.19f, 0.19f, 0.2f);
                Color c = Shade(asphalt, noise + (TileNoise(x, y, 1024, 8, 44) - 0.5f) * 0.03f);
                if (roadX && roadZ) return WithSmoothness(c, 0.12f); // kavşak
                float along = roadX ? mx : mz;   // yol boyunca (blok içinde)
                float across = roadX ? dz : dx;  // yol ortasından uzaklık
                float fromCorner = roadX ? dx : dz; // kavşağa uzaklık (kavşak kenarı = half)

                if (fromCorner < half + 3.2f && fromCorner > half + 0.4f && across < half - 0.6f && across % 1.2f < 0.6f)
                    return WithSmoothness(new Color(0.85f, 0.85f, 0.82f), 0.2f); // yaya geçidi
                if (fromCorner >= half + 3.6f && fromCorner < half + 4f && across < half - 0.6f)
                    return WithSmoothness(new Color(0.83f, 0.83f, 0.8f), 0.2f); // dur çizgisi
                if (fromCorner > half + 4f)
                {
                    if (across < 0.12f && along % 6f < 3f) return WithSmoothness(new Color(0.86f, 0.78f, 0.35f), 0.2f); // orta şerit
                    if (Mathf.Abs(across - 3.5f) < 0.07f && along % 9f < 3f) return WithSmoothness(new Color(0.83f, 0.83f, 0.8f), 0.2f);
                }
                return WithSmoothness(c, 0.12f);
            }

            float edge = Mathf.Min(dx, dz);
            if (edge < half + 0.3f) return WithSmoothness(new Color(0.7f, 0.7f, 0.68f), 0.1f); // bordür
            if (edge < half + CityLayout.Sidewalk)
            {
                var walk = new Color(0.6f, 0.59f, 0.56f);
                if (mx % 2f < 0.08f || mz % 2f < 0.08f) walk = Shade(walk, -0.06f);
                return WithSmoothness(Shade(walk, noise), 0.08f);
            }
            return WithSmoothness(Shade(new Color(0.45f, 0.45f, 0.43f), noise), 0.08f);
        }

        private static readonly (int kx, int ky, float amplitude, float phase)[] Waves =
        {
            (3, 1, 1f, 0.3f), (1, 4, 0.8f, 1.7f), (-2, 3, 0.7f, 2.9f), (5, -2, 0.5f, 0.8f),
            (7, 5, 0.35f, 4.1f), (-6, 9, 0.3f, 5.3f), (11, -4, 0.22f, 2.2f), (13, 12, 0.15f, 3.6f), (-17, 7, 0.12f, 1.1f),
        };

        private static Color WaterNormal(int x, int y)
        {
            float gx = 0f, gy = 0f;
            foreach (var (kx, ky, amplitude, phase) in Waves)
            {
                float k = Mathf.PI * 2f / 512f;
                float arg = k * (kx * x + ky * y) + phase;
                float c = Mathf.Cos(arg) * amplitude;
                gx += c * kx;
                gy += c * ky;
            }
            var n = new Vector3(-gx * 0.06f, -gy * 0.06f, 1f).normalized;
            return new Color(n.x * 0.5f + 0.5f, n.y * 0.5f + 0.5f, n.z * 0.5f + 0.5f, 1f);
        }

        // ---------------- Doku dizileri (tek malzemeyle çizim) ----------------

        public const string ArrayPath = Folder + "/T_City_Array.png";
        public const string NightArrayPath = Folder + "/T_City_ArrayNight.png";
        /// <summary>Dizi görseli 3x3 hücre (soldan sağa, yukarıdan aşağıya): dilim = CityLayout malzeme sırası.</summary>
        public const int ArrayColumns = 3, ArrayRows = 3;
        private const int NightSliceSize = 512;

        /// <summary>
        /// Şehrin 9 dokusu (6 cephe, çatı, sokak, palet) tek doku dizisinde: her bölge tek malzemeyle, tek çizim çağrısıyla çizilir.
        /// Dilimler kendi içinde döşenir (atlas kenar taşması yok); alfa = parlaklık, palet diliminde 0.2.
        /// </summary>
        [MenuItem("Tools/UcakOyunu/Şehir/Doku Dizilerini Yeniden Üret")]
        public static void RegenerateArrays()
        {
            EnsureArray(true);
            EnsureNightArray(true);
        }

        public static Texture2DArray EnsureArray(bool force)
        {
            EnsureAll(false);
            var existing = AssetDatabase.LoadAssetAtPath<Texture2DArray>(ArrayPath);
            if (!force && existing != null) return existing;

            var slices = new Color32[CityLayout.MaterialCount][];
            for (int i = 0; i < CityLayout.FacadeCount; i++) slices[i] = ReadPixels(FacadePath(i), FacadeSize);
            slices[CityLayout.RoofMaterial] = ReadPixels(RoofPath, FacadeSize);
            slices[CityLayout.GroundMaterial] = ReadPixels(GroundPath, FacadeSize);
            slices[CityLayout.PropMaterial] = PaletteSlice(FacadeSize);
            WriteFlipbook(ArrayPath, slices, FacadeSize);
            // Cepheler eğik açıdan görülür: iOS'ta keskin sıkıştırma (tek tek dokulardaki gibi ASTC 4x4).
            return ImportArray(ArrayPath, true, TextureImporterFormat.ASTC_4x4, 8);
        }

        /// <summary>Gece: camların bir kısmı sıcak sarı/beyaz yanar (cephe alfasından); çatı, sokak ve palet dilimleri karanlık.</summary>
        public static Texture2DArray EnsureNightArray(bool force)
        {
            var existing = AssetDatabase.LoadAssetAtPath<Texture2DArray>(NightArrayPath);
            if (!force && existing != null) return existing;
            EnsureAll(false);

            var slices = new Color32[CityLayout.MaterialCount][];
            for (int i = 0; i < CityLayout.MaterialCount; i++)
                slices[i] = i < CityLayout.FacadeCount
                    ? Downsample(WindowLights(ReadPixels(FacadePath(i), FacadeSize), i), FacadeSize)
                    : new Color32[NightSliceSize * NightSliceSize];
            for (int i = CityLayout.FacadeCount; i < slices.Length; i++)
                for (int p = 0; p < slices[i].Length; p++) slices[i][p] = new Color32(0, 0, 0, 255);
            WriteFlipbook(NightArrayPath, slices, NightSliceSize);
            return ImportArray(NightArrayPath, false, TextureImporterFormat.ASTC_6x6, 4);
        }

        private static Color32[] ReadPixels(string path, int size)
        {
            var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            tex.LoadImage(System.IO.File.ReadAllBytes(path));
            if (tex.width != size || tex.height != size)
                throw new InvalidOperationException($"{path}: {tex.width}x{tex.height}, {size}x{size} bekleniyordu.");
            var pixels = tex.GetPixels32();
            UnityEngine.Object.DestroyImmediate(tex);
            return pixels;
        }

        /// <summary>Palet renkleri dilimde dikey şeritler (UV = (renk + 0.5) / PaletteSize); alfa 0.2 = eski malzemenin parlaklığı.</summary>
        private static Color32[] PaletteSlice(int size)
        {
            var pixels = new Color32[size * size];
            for (int x = 0; x < size; x++)
            {
                Color c = CityLayout.Palette[Mathf.Min(CityLayout.PaletteSize - 1, x * CityLayout.PaletteSize / size)];
                var c32 = (Color32)new Color(c.r, c.g, c.b, 0.2f);
                for (int y = 0; y < size; y++) pixels[y * size + x] = c32;
            }
            return pixels;
        }

        private static Color32[] WindowLights(Color32[] facade, int style)
        {
            var pixels = new Color32[facade.Length];
            for (int y = 0; y < FacadeSize; y++)
            for (int x = 0; x < FacadeSize; x++)
            {
                int i = y * FacadeSize + x;
                pixels[i] = new Color32(0, 0, 0, 255);
                if (facade[i].a < 214) continue; // yalnız cam (parlaklık ≥ 0.84)
                int bay = x / Cell, floor = y / Cell;
                if (Hash(bay, floor, style * 17 + 3) > 0.6f) continue;
                var c = Hash(bay, floor, style * 17 + 9) < 0.75f ? new Color(1f, 0.78f, 0.46f) : new Color(0.82f, 0.9f, 1f);
                c *= 0.55f + 0.45f * Hash(bay, floor, style * 17 + 5);
                c.a = 1f;
                pixels[i] = c;
            }
            return pixels;
        }

        private static Color32[] Downsample(Color32[] source, int size)
        {
            int half = size / 2;
            var pixels = new Color32[half * half];
            for (int y = 0; y < half; y++)
            for (int x = 0; x < half; x++)
            {
                int r = 0, g = 0, b = 0;
                for (int dy = 0; dy < 2; dy++)
                for (int dx = 0; dx < 2; dx++)
                {
                    var p = source[(y * 2 + dy) * size + x * 2 + dx];
                    r += p.r; g += p.g; b += p.b;
                }
                pixels[y * half + x] = new Color32((byte)(r / 4), (byte)(g / 4), (byte)(b / 4), 255);
            }
            return pixels;
        }

        private static void WriteFlipbook(string path, Color32[][] slices, int size)
        {
            int width = ArrayColumns * size, height = ArrayRows * size;
            var pixels = new Color32[width * height];
            for (int s = 0; s < slices.Length; s++)
            {
                int x0 = (s % ArrayColumns) * size;
                int y0 = (ArrayRows - 1 - s / ArrayColumns) * size; // ilk satır görselin üstünde
                for (int y = 0; y < size; y++)
                    Array.Copy(slices[s], y * size, pixels, (y0 + y) * width + x0, size);
            }
            var tex = new Texture2D(width, height, TextureFormat.RGBA32, false);
            tex.SetPixels32(pixels);
            tex.Apply();
            System.IO.File.WriteAllBytes(path, tex.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(tex);
        }

        private static Texture2DArray ImportArray(string path, bool alpha, TextureImporterFormat iosFormat, int aniso)
        {
            AssetDatabase.ImportAsset(path);
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            var settings = new TextureImporterSettings();
            importer.ReadTextureSettings(settings);
            settings.textureType = TextureImporterType.Default;
            settings.textureShape = TextureImporterShape.Texture2DArray;
            settings.flipbookColumns = ArrayColumns;
            settings.flipbookRows = ArrayRows;
            settings.sRGBTexture = true;
            settings.alphaSource = alpha ? TextureImporterAlphaSource.FromInput : TextureImporterAlphaSource.None;
            settings.mipmapEnabled = true;
            settings.wrapMode = TextureWrapMode.Repeat;
            settings.filterMode = FilterMode.Trilinear;
            settings.aniso = aniso;
            settings.npotScale = TextureImporterNPOTScale.None;
            importer.SetTextureSettings(settings);
            importer.maxTextureSize = 4096;
            importer.SetPlatformTextureSettings(new TextureImporterPlatformSettings
            {
                name = "iPhone", overridden = true, maxTextureSize = 4096, format = iosFormat,
            });
            importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2DArray>(path);
        }
    }
}
