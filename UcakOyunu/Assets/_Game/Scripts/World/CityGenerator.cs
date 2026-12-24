using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace UcakOyunu.World
{
    /// <summary>
    /// <see cref="CityLayout"/>'u çizer: şehir sahne açılırken üretilir (sahne dosyası ve uygulama boyutu küçük kalır),
    /// bölge bölge tek mesh'te birleşir ve binalar kutu çarpıştırıcı alır. Bütün dokular tek doku dizisinde olduğu için
    /// her bölge tek malzemeyle, tek çizim çağrısıyla çizilir (dilim ve metaliklik köşe verisinde, UV1). Uzaktaki bölgeler
    /// sade örgüye geçer (LOD): ağaç, çatı kutusu, direk ve halat düşer, yuvarlak kuleler daha az kenarlı.
    /// Editörde de görünür; orada üretilen nesneler gizlidir ve sahneye kaydedilmez.
    /// </summary>
    [ExecuteAlways]
    [DisallowMultipleComponent]
    public sealed class CityGenerator : MonoBehaviour
    {
        [Tooltip("City Atlas Lit: 9 doku tek dizide (dilim = CityLayout malzeme sırası: 6 cephe, çatı, zemin, palet)")]
        [SerializeField] private Material material;
        [SerializeField] private int seed = 1903;
        [Tooltip("Parkur ve başlangıç hatları: altlarındaki binalar alçak kalır")]
        [SerializeField] private List<CityHeightCap> heightCaps = new List<CityHeightCap>();
        [SerializeField] private bool colliders = true;
        [Tooltip("Büyük bölge = az çizim çağrısı (telefonda asıl maliyet), küçük bölge = daha iyi görüş alanı kırpması")]
        [Min(200f)] [SerializeField] private float chunkSize = 1100f;
        [Tooltip("Bölge ekranda bu orandan küçük kalınca sade örgüye geçilir (1,1 km'lik bölgede ~2 km)")]
        [Range(0.05f, 1f)] [SerializeField] private float detailScreenHeight = 0.45f;

        private const float RoofTile = 30f;
        private const float QuayTile = 8f;

        private GameObject _root;
        private readonly List<Mesh> _meshes = new List<Mesh>();

        public CityLayout Layout { get; private set; }
        /// <summary>Ayrıntılı (yakın) örgülerin toplam üçgeni.</summary>
        public int TriangleCount { get; private set; }
        /// <summary>Sade (uzak) örgülerin toplam üçgeni.</summary>
        public int FarTriangleCount { get; private set; }
        public int ChunkCount { get; private set; }
        public GameObject Root => _root;
        public IReadOnlyList<CityHeightCap> HeightCaps => heightCaps;

        private sealed class Chunk
        {
            public readonly List<Vector3> vertices = new List<Vector3>();
            public readonly List<Vector3> normals = new List<Vector3>();
            public readonly List<Vector2> uvs = new List<Vector2>();
            /// <summary>x = doku dizisi dilimi (malzeme sırası), y = metaliklik.</summary>
            public readonly List<Vector2> atlas = new List<Vector2>();
            public readonly List<int> triangles = new List<int>();
            public readonly List<Bounds> solids = new List<Bounds>();
        }

        private readonly Dictionary<Vector2Int, Chunk> _chunks = new Dictionary<Vector2Int, Chunk>();
        private readonly Dictionary<Vector2Int, Chunk> _farChunks = new Dictionary<Vector2Int, Chunk>();
        private Dictionary<Vector2Int, Chunk> _target;
        private bool _far;

        private void OnEnable() => Build();
        private void OnDisable() => Clear();

        public void Build()
        {
            Clear();
            Layout = CityLayout.Generate(seed, heightCaps);
            _chunks.Clear();
            _farChunks.Clear();

            // İki geçiş: ayrıntılı (yakın) ve sade (uzak) örgüler. Sade geçişte küçük parçalar atlanır.
            foreach (bool far in new[] { false, true })
            {
                _far = far;
                _target = far ? _farChunks : _chunks;
                foreach (var block in Layout.landBlocks) AddGround(block);
                foreach (var (a, b) in Layout.quays) AddQuay(a, b);
                foreach (var building in Layout.buildings) AddBuilding(building);
                foreach (var p in Layout.primitives)
                    if (!far || VisibleFromAfar(p)) AddPrimitive(p);
            }
            _far = false;
            _target = _chunks;
            foreach (var s in Layout.solids) ChunkAt(s.center.x, s.center.z).solids.Add(s);

            _root = new GameObject("City (üretilen)");
            Hide(_root);
            if (Application.isPlaying) _root.transform.SetParent(transform, false);
            TriangleCount = 0;
            FarTriangleCount = 0;
            ChunkCount = 0;
            foreach (var pair in _chunks)
                CreateChunk(pair.Key, pair.Value, _farChunks.TryGetValue(pair.Key, out var farChunk) ? farChunk : null);
            _chunks.Clear();
            _farChunks.Clear();
        }

        /// <summary>
        /// Uzaktan seçilen parçalar sade örgüde kalır: köprüler, seyir kulesi, iskeleler, park çimleri, büyük tekneler.
        /// Ağaç, çatı kutusu, su deposu, ince direk ve halat düşer (2 km'den piksel bile değiller, üçgenin çoğu onlarda).
        /// </summary>
        public static bool VisibleFromAfar(in CityPrimitive p)
        {
            switch (p.solid)
            {
                case CitySolid.Beam:
                    return p.size.x >= 2f;
                case CitySolid.Hull:
                    return p.size.x >= 30f;
                case CitySolid.Prism:
                {
                    float width = 2f * Mathf.Max(p.size.x, p.size.z);
                    return width >= 15f || (p.size.y >= 40f && width >= 4f);
                }
                default:
                    return Mathf.Max(p.size.x, p.size.z) >= 15f || (p.size.y >= 40f && Mathf.Min(p.size.x, p.size.z) >= 2f);
            }
        }

        /// <summary>Cam cepheler (ilk üç) hafif metalik: gökyüzünü yansıtır.</summary>
        private static float Metallic(int material) => material <= 2 ? 0.12f : 0f;

        public void Clear()
        {
            if (_root != null) Release(_root);
            foreach (var mesh in _meshes)
                if (mesh != null) Release(mesh);
            _meshes.Clear();
            _root = null;
        }

        private static void Release(Object o)
        {
            if (Application.isPlaying) Destroy(o);
            else DestroyImmediate(o);
        }

        /// <summary>Editörde üretilen nesneler sahneye yazılmaz, hiyerarşide görünmez.</summary>
        private static void Hide(Object o)
        {
            if (!Application.isPlaying) o.hideFlags = HideFlags.HideAndDontSave;
        }

        private Chunk ChunkAt(float x, float z)
        {
            var key = new Vector2Int(Mathf.FloorToInt(x / chunkSize), Mathf.FloorToInt(z / chunkSize));
            if (!_target.TryGetValue(key, out var chunk)) _target[key] = chunk = new Chunk();
            return chunk;
        }

        private void CreateChunk(Vector2Int key, Chunk chunk, Chunk farChunk)
        {
            var go = new GameObject($"Chunk_{key.x}_{key.y}");
            Hide(go);
            go.transform.SetParent(_root.transform, false);

            var near = CreateLevel(go.transform, "Detail", chunk);
            var far = farChunk != null ? CreateLevel(go.transform, "Far", farChunk) : null;
            if (near != null)
            {
                TriangleCount += chunk.triangles.Count / 3;
                ChunkCount++;
            }
            if (near != null && far != null)
            {
                FarTriangleCount += farChunk.triangles.Count / 3;
                var lod = go.AddComponent<LODGroup>();
                lod.SetLODs(new[] { new LOD(detailScreenHeight, new Renderer[] { near }), new LOD(0f, new Renderer[] { far }) });
                lod.RecalculateBounds();
                lod.fadeMode = LODFadeMode.None;
            }

            if (!colliders) return;
            foreach (var s in chunk.solids)
            {
                var box = go.AddComponent<BoxCollider>();
                box.center = s.center;
                box.size = s.size;
            }
        }

        /// <summary>Bölgenin bir LOD seviyesi: tek alt örgü, tek malzeme.</summary>
        private MeshRenderer CreateLevel(Transform parent, string name, Chunk chunk)
        {
            if (chunk.triangles.Count == 0) return null;
            var go = new GameObject(name);
            Hide(go);
            go.transform.SetParent(parent, false);

            var mesh = new Mesh { name = $"{parent.name}_{name}" };
            Hide(mesh);
            if (chunk.vertices.Count > ushort.MaxValue) mesh.indexFormat = IndexFormat.UInt32;
            mesh.SetVertices(chunk.vertices);
            mesh.SetNormals(chunk.normals);
            mesh.SetUVs(0, chunk.uvs);
            mesh.SetUVs(1, chunk.atlas);
            mesh.SetTriangles(chunk.triangles, 0, false);
            mesh.RecalculateBounds();
            mesh.UploadMeshData(true);
            _meshes.Add(mesh);

            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            // Gölge mesafesi kısa (50 m): bina gölgesi neredeyse görünmez ama bütün bölgeyi gölge haritasına çizdirir.
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = true;
            renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
            renderer.lightProbeUsage = LightProbeUsage.Off;
            return renderer;
        }

        // ---------------- Zemin ve rıhtım ----------------

        private void AddGround(Vector2Int block)
        {
            Rect r = CityLayout.BlockRect(block.x, block.y);
            var chunk = ChunkAt(r.center.x, r.center.y);
            float b = CityLayout.Block;
            Quad(chunk, CityLayout.GroundMaterial,
                new Vector3(r.xMin, 0f, r.yMin), new Vector3(r.xMax, 0f, r.yMin), new Vector3(r.xMax, 0f, r.yMax), new Vector3(r.xMin, 0f, r.yMax),
                Vector3.up, new Vector2(r.xMin / b, r.yMin / b), new Vector2(r.xMax / b, r.yMin / b), new Vector2(r.xMax / b, r.yMax / b),
                new Vector2(r.xMin / b, r.yMax / b));
        }

        private void AddQuay(Vector2 a, Vector2 b)
        {
            var mid = (a + b) * 0.5f;
            var chunk = ChunkAt(mid.x, mid.y);
            float bottom = CityLayout.WaterLevel - 2f;
            float length = Vector2.Distance(a, b);
            Wall(chunk, CityLayout.PropMaterial, new Vector3(a.x, bottom, a.y), new Vector3(b.x, bottom, b.y), -bottom,
                0f, length / QuayTile, bottom / QuayTile, 0f, CityLayout.Concrete);
        }

        // ---------------- Binalar ----------------

        private void AddBuilding(CityBuilding building)
        {
            var center = building.Center;
            var chunk = ChunkAt(center.x, center.y);
            float tileHeight = CityLayout.TileFloors * building.floorHeight;
            float uOffset = (building.uvSeed % 8) / 8f;
            float vOffset = (building.uvSeed / 8 % 8) / 8f;
            int roof = RoofQuadrant(building);

            foreach (var tier in building.tiers)
            {
                Rect f = tier.footprint;
                float v0 = tier.bottom / tileHeight + vOffset, v1 = tier.top / tileHeight + vOffset;
                if (tier.shape == CityShape.Round)
                {
                    RoundTier(chunk, building.facade, f, tier.bottom, tier.top, uOffset, v0, v1, roof);
                    continue;
                }

                var corners = new[]
                {
                    new Vector3(f.xMin, tier.bottom, f.yMin), new Vector3(f.xMax, tier.bottom, f.yMin),
                    new Vector3(f.xMax, tier.bottom, f.yMax), new Vector3(f.xMin, tier.bottom, f.yMax),
                };
                for (int i = 0; i < 4; i++)
                {
                    Vector3 a = corners[i], b = corners[(i + 1) % 4];
                    float length = Vector3.Distance(a, b);
                    float bays = Mathf.Max(1f, Mathf.Round(length / CityLayout.BayWidth));
                    Wall(chunk, building.facade, a, b, tier.top - tier.bottom, uOffset, uOffset + bays / CityLayout.TileBays, v0, v1);
                }
                RoofQuad(chunk, f, tier.top, roof);
            }
        }

        private void RoundTier(Chunk chunk, int facade, Rect f, float bottom, float top, float uOffset, float v0, float v1, int roof)
        {
            int sides = _far ? 8 : 20;
            float radius = f.width * 0.5f;
            Vector2 c = f.center;
            float perimeter = 2f * Mathf.PI * radius;
            float bays = Mathf.Max(4f, Mathf.Round(perimeter / CityLayout.BayWidth));
            for (int i = 0; i < sides; i++)
            {
                float a0 = i * Mathf.PI * 2f / sides, a1 = (i + 1) * Mathf.PI * 2f / sides;
                var n0 = new Vector3(Mathf.Cos(a0), 0f, Mathf.Sin(a0));
                var n1 = new Vector3(Mathf.Cos(a1), 0f, Mathf.Sin(a1));
                var p0 = new Vector3(c.x, bottom, c.y) + n0 * radius;
                var p1 = new Vector3(c.x, bottom, c.y) + n1 * radius;
                float u0 = uOffset + bays / CityLayout.TileBays * i / sides;
                float u1 = uOffset + bays / CityLayout.TileBays * (i + 1) / sides;
                Quad(chunk, facade, p0, p1, p1 + Vector3.up * (top - bottom), p0 + Vector3.up * (top - bottom),
                    (n0 + n1).normalized, new Vector2(u0, v0), new Vector2(u1, v0), new Vector2(u1, v1), new Vector2(u0, v1), n0, n1);
            }
            var center = new Vector3(c.x, top, c.y);
            for (int i = 0; i < sides; i++)
            {
                float a0 = i * Mathf.PI * 2f / sides, a1 = (i + 1) * Mathf.PI * 2f / sides;
                var p0 = center + new Vector3(Mathf.Cos(a0), 0f, Mathf.Sin(a0)) * radius;
                var p1 = center + new Vector3(Mathf.Cos(a1), 0f, Mathf.Sin(a1)) * radius;
                Triangle(chunk, CityLayout.RoofMaterial, center, p0, p1, Vector3.up, RoofUv(f, center, roof), RoofUv(f, p0, roof), RoofUv(f, p1, roof));
            }
        }

        /// <summary>Çatı atlasında binanın çeyreği (bina türüne göre: tuğla binada zift/koyu, kulede açık/beyaz ağırlıklı).</summary>
        private static int RoofQuadrant(CityBuilding b)
        {
            int r = b.uvSeed % 8;
            return b.facade == 4 ? (r < 4 ? 2 : r < 6 ? 1 : 0) : b.facade <= 2 ? (r < 3 ? 0 : r < 5 ? 3 : 1) : r % 4;
        }

        /// <summary>Çatıyı kendi çeyreğine sığdırır (kenar korkuluk şeridine denk gelir).</summary>
        private static Vector2 RoofUv(Rect f, Vector3 p, int quadrant)
        {
            float u = Mathf.InverseLerp(f.xMin, f.xMax, p.x), v = Mathf.InverseLerp(f.yMin, f.yMax, p.z);
            return new Vector2((quadrant % 2) * 0.5f + 0.004f + u * 0.492f, (quadrant / 2) * 0.5f + 0.004f + v * 0.492f);
        }

        private void RoofQuad(Chunk chunk, Rect f, float y, int roof) =>
            Quad(chunk, CityLayout.RoofMaterial,
                new Vector3(f.xMin, y, f.yMin), new Vector3(f.xMax, y, f.yMin), new Vector3(f.xMax, y, f.yMax), new Vector3(f.xMin, y, f.yMax),
                Vector3.up, RoofUv(f, new Vector3(f.xMin, y, f.yMin), roof), RoofUv(f, new Vector3(f.xMax, y, f.yMin), roof),
                RoofUv(f, new Vector3(f.xMax, y, f.yMax), roof), RoofUv(f, new Vector3(f.xMin, y, f.yMax), roof));

        private static Vector2 WorldUv(float x, float z) => new Vector2(x / RoofTile, z / RoofTile);

        private static Vector2 PaletteUv(int color) => new Vector2((color + 0.5f) / CityLayout.PaletteSize, 0.5f);

        // ---------------- Parçalar ----------------

        private void AddPrimitive(in CityPrimitive p)
        {
            Vector3 anchor = p.solid == CitySolid.Beam ? (p.center + p.end) * 0.5f : p.center;
            var chunk = ChunkAt(anchor.x, anchor.z);
            int color = p.material == CityLayout.PropMaterial ? p.color : -1;
            switch (p.solid)
            {
                case CitySolid.Box: Box(chunk, p, color); break;
                case CitySolid.Prism: Prism(chunk, p, color); break;
                case CitySolid.Beam: Beam(chunk, p, color); break;
                case CitySolid.Hull: Hull(chunk, p); break;
            }
        }

        private void Box(Chunk chunk, in CityPrimitive p, int color)
        {
            var rotation = Quaternion.Euler(0f, p.yaw, 0f);
            float hx = p.size.x * 0.5f, hz = p.size.z * 0.5f;
            var corners = new[]
            {
                p.center + rotation * new Vector3(-hx, 0f, -hz), p.center + rotation * new Vector3(hx, 0f, -hz),
                p.center + rotation * new Vector3(hx, 0f, hz), p.center + rotation * new Vector3(-hx, 0f, hz),
            };
            for (int i = 0; i < 4; i++)
            {
                Vector3 a = corners[i], b = corners[(i + 1) % 4];
                float length = Vector3.Distance(a, b);
                Wall(chunk, p.material, a, b, p.size.y, 0f, length / QuayTile, p.center.y / QuayTile, (p.center.y + p.size.y) / QuayTile, color);
            }
            Vector3 up = Vector3.up * p.size.y;
            Quad(chunk, p.material, corners[0] + up, corners[1] + up, corners[2] + up, corners[3] + up, Vector3.up,
                Uv(corners[0], color), Uv(corners[1], color), Uv(corners[2], color), Uv(corners[3], color));
        }

        private static Vector2 Uv(Vector3 world, int color) => color >= 0 ? PaletteUv(color) : WorldUv(world.x, world.z);

        private void Prism(Chunk chunk, in CityPrimitive p, int color)
        {
            int sides = Mathf.Max(3, _far ? Mathf.Min(p.sides, 8) : p.sides);
            float r0 = p.size.x, r1 = p.size.z, h = p.size.y;
            bool smooth = sides >= 7;
            for (int i = 0; i < sides; i++)
            {
                float a0 = i * Mathf.PI * 2f / sides, a1 = (i + 1) * Mathf.PI * 2f / sides;
                var d0 = new Vector3(Mathf.Cos(a0), 0f, Mathf.Sin(a0));
                var d1 = new Vector3(Mathf.Cos(a1), 0f, Mathf.Sin(a1));
                Vector3 n0 = (d0 * h + Vector3.up * (r0 - r1)).normalized;
                Vector3 n1 = (d1 * h + Vector3.up * (r0 - r1)).normalized;
                Vector3 flat = ((d0 + d1) * 0.5f * h + Vector3.up * (r0 - r1)).normalized;
                var b0 = p.center + d0 * r0;
                var b1 = p.center + d1 * r0;
                var t0 = p.center + d0 * r1 + Vector3.up * h;
                var t1 = p.center + d1 * r1 + Vector3.up * h;
                Vector2 uv0 = Uv(b0, color), uv1 = Uv(b1, color);
                if (color < 0)
                {
                    float u0 = a0 * r0 / QuayTile, u1 = a1 * r0 / QuayTile;
                    uv0 = new Vector2(u0, p.center.y / QuayTile);
                    uv1 = new Vector2(u1, p.center.y / QuayTile);
                }
                Vector2 uv2 = color >= 0 ? uv1 : new Vector2(uv1.x, (p.center.y + h) / QuayTile);
                Vector2 uv3 = color >= 0 ? uv0 : new Vector2(uv0.x, (p.center.y + h) / QuayTile);
                if (r1 <= 0.001f)
                {
                    Triangle(chunk, p.material, b0, b1, t0, flat, uv0, uv1, uv2);
                    continue;
                }
                if (smooth) Quad(chunk, p.material, b0, b1, t1, t0, flat, uv0, uv1, uv2, uv3, n0, n1);
                else Quad(chunk, p.material, b0, b1, t1, t0, flat, uv0, uv1, uv2, uv3);
            }
            if (!p.openTop && r1 > 0.001f) Disc(chunk, p.material, p.center + Vector3.up * h, r1, sides, true, color);
            if (p.bottomCap && r0 > 0.001f) Disc(chunk, p.material, p.center, r0, sides, false, color);
        }

        private void Beam(Chunk chunk, in CityPrimitive p, int color)
        {
            Vector3 a = p.center, b = p.end;
            Vector3 dir = (b - a).normalized;
            Vector3 side = Vector3.Cross(dir, Mathf.Abs(dir.y) > 0.95f ? Vector3.forward : Vector3.up).normalized;
            Vector3 up = Vector3.Cross(side, dir).normalized;
            float t = p.size.x * 0.5f;
            var offsets = new[] { (side + up) * t, (side - up) * t, (-side - up) * t, (-side + up) * t };
            Vector2 uv = PaletteUv(Mathf.Max(0, color));
            for (int i = 0; i < 4; i++)
            {
                Vector3 o0 = offsets[i], o1 = offsets[(i + 1) % 4];
                Vector3 normal = (o0 + o1).normalized;
                Quad(chunk, p.material, a + o0, b + o0, b + o1, a + o1, normal, uv, uv, uv, uv);
            }
        }

        /// <summary>Sivri burunlu tekne: güverte beşgeni, omurgaya doğru daralan yanlar, açık renkli güverte.</summary>
        private void Hull(Chunk chunk, in CityPrimitive p)
        {
            var rotation = Quaternion.Euler(0f, p.yaw, 0f);
            float l = p.size.x * 0.5f, w = p.size.z * 0.5f, h = p.size.y;
            var deck = new[] { new Vector3(-w, 0f, -l), new Vector3(w, 0f, -l), new Vector3(w, 0f, l * 0.35f), new Vector3(0f, 0f, l), new Vector3(-w, 0f, l * 0.35f) };
            var top = new Vector3[5];
            var bottom = new Vector3[5];
            for (int i = 0; i < 5; i++)
            {
                top[i] = p.center + rotation * (deck[i] + Vector3.up * h);
                bottom[i] = p.center + rotation * new Vector3(deck[i].x * 0.6f, 0f, deck[i].z * 0.9f);
            }
            Vector2 hull = PaletteUv(p.color), deckUv = PaletteUv(CityLayout.Deck);
            // Güverte çevresi saat yönünün tersine (üstten): 0 → 1 → 2 → 3 → 4.
            for (int i = 0; i < 5; i++)
            {
                int j = (i + 1) % 5;
                Vector3 outward = Vector3.Cross(Vector3.up, top[j] - top[i]).normalized;
                Quad(chunk, p.material, bottom[i], bottom[j], top[j], top[i], outward, hull, hull, hull, hull);
            }
            Vector3 c = (top[0] + top[1] + top[2] + top[3] + top[4]) / 5f;
            for (int i = 0; i < 5; i++)
                Triangle(chunk, p.material, c, top[(i + 1) % 5], top[i], Vector3.up, deckUv, deckUv, deckUv);
        }

        // ---------------- Temel çizim ----------------

        /// <summary>Taban kenarı a→b olan dikey duvar; dış yüz up x (b - a) yönünde.</summary>
        private void Wall(Chunk chunk, int material, Vector3 a, Vector3 b, float height, float u0, float u1, float v0, float v1,
            int color = -1)
        {
            Vector3 normal = Vector3.Cross(Vector3.up, b - a).normalized;
            Vector3 up = Vector3.up * height;
            if (color >= 0)
            {
                Vector2 uv = PaletteUv(color);
                Quad(chunk, material, a, b, b + up, a + up, normal, uv, uv, uv, uv);
                return;
            }
            Quad(chunk, material, a, b, b + up, a + up, normal, new Vector2(u0, v0), new Vector2(u1, v0), new Vector2(u1, v1), new Vector2(u0, v1));
        }

        private void Disc(Chunk chunk, int material, Vector3 center, float radius, int sides, bool facingUp, int color)
        {
            Vector3 normal = facingUp ? Vector3.up : Vector3.down;
            for (int i = 0; i < sides; i++)
            {
                float a0 = i * Mathf.PI * 2f / sides, a1 = (i + 1) * Mathf.PI * 2f / sides;
                var p0 = center + new Vector3(Mathf.Cos(a0), 0f, Mathf.Sin(a0)) * radius;
                var p1 = center + new Vector3(Mathf.Cos(a1), 0f, Mathf.Sin(a1)) * radius;
                Triangle(chunk, material, center, p0, p1, normal, Uv(center, color), Uv(p0, color), Uv(p1, color));
            }
        }

        /// <summary>Dörtgen: sarım yönü <paramref name="normal"/>'a göre kendiliğinden düzeltilir.</summary>
        private static void Quad(Chunk chunk, int material, Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3, Vector3 normal,
            Vector2 uv0, Vector2 uv1, Vector2 uv2, Vector2 uv3, Vector3? n0 = null, Vector3? n1 = null)
        {
            int start = chunk.vertices.Count;
            chunk.vertices.Add(p0);
            chunk.vertices.Add(p1);
            chunk.vertices.Add(p2);
            chunk.vertices.Add(p3);
            // Yumuşak gölgeleme: n0 sol kenar (p0, p3), n1 sağ kenar (p1, p2).
            chunk.normals.Add(n0 ?? normal);
            chunk.normals.Add(n1 ?? normal);
            chunk.normals.Add(n1 ?? normal);
            chunk.normals.Add(n0 ?? normal);
            chunk.uvs.Add(uv0);
            chunk.uvs.Add(uv1);
            chunk.uvs.Add(uv2);
            chunk.uvs.Add(uv3);
            var atlas = new Vector2(material, Metallic(material));
            for (int i = 0; i < 4; i++) chunk.atlas.Add(atlas);

            var tris = chunk.triangles;
            // Unity'de ön yüz, Cross(b - a, c - a)'nın baktığı taraftan görünür.
            if (Vector3.Dot(Vector3.Cross(p1 - p0, p2 - p0), normal) > 0f)
            {
                tris.Add(start); tris.Add(start + 1); tris.Add(start + 2);
                tris.Add(start); tris.Add(start + 2); tris.Add(start + 3);
            }
            else
            {
                tris.Add(start); tris.Add(start + 2); tris.Add(start + 1);
                tris.Add(start); tris.Add(start + 3); tris.Add(start + 2);
            }
        }

        private static void Triangle(Chunk chunk, int material, Vector3 p0, Vector3 p1, Vector3 p2, Vector3 normal,
            Vector2 uv0, Vector2 uv1, Vector2 uv2)
        {
            int start = chunk.vertices.Count;
            chunk.vertices.Add(p0);
            chunk.vertices.Add(p1);
            chunk.vertices.Add(p2);
            chunk.normals.Add(normal);
            chunk.normals.Add(normal);
            chunk.normals.Add(normal);
            chunk.uvs.Add(uv0);
            chunk.uvs.Add(uv1);
            chunk.uvs.Add(uv2);
            var atlas = new Vector2(material, Metallic(material));
            for (int i = 0; i < 3; i++) chunk.atlas.Add(atlas);
            var tris = chunk.triangles;
            if (Vector3.Dot(Vector3.Cross(p1 - p0, p2 - p0), normal) > 0f)
            {
                tris.Add(start); tris.Add(start + 1); tris.Add(start + 2);
            }
            else
            {
                tris.Add(start); tris.Add(start + 2); tris.Add(start + 1);
            }
        }
    }
}
