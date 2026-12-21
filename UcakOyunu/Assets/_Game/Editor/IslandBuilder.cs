using UcakOyunu.World;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace UcakOyunu.EditorTools
{
    /// <summary>Serbest Uçuş adalarını kurar: arazi, deniz, pistler, orman ve işaret noktaları (yerler <see cref="IslandMap"/>'ten).</summary>
    public static class IslandBuilder
    {
        // Arazi verisi ikili dosyadır; .gitattributes bu klasörü Git LFS'e yollar.
        private const string TerrainFolder = "Assets/_Game/Art/Terrain";
        private const int HeightResolution = 513;
        private const int SplatResolution = 256;
        private const float TerrainHeight = 800f;

        private static readonly Color Wood = new Color(0.45f, 0.32f, 0.22f);
        private static readonly Color Stone = new Color(0.62f, 0.6f, 0.56f);

        public static Runway[] Build()
        {
            RenderSettings.skybox = Sky();
            var world = new GameObject("World").transform;
            CreateTerrain(world);
            CreateSea(world);

            var runways = new Runway[IslandMap.Runways.Length];
            for (int i = 0; i < runways.Length; i++) runways[i] = CreateRunway(world, IslandMap.Runways[i]);
            CreateAirport(runways[0].transform);
            CreateVillage(world);
            CreateLighthouse(world);
            CreateRuins(world);
            CreateShipwreck(world);
            CreateForest(world);

            foreach (var renderer in world.GetComponentsInChildren<MeshRenderer>())
                GameObjectUtility.SetStaticEditorFlags(renderer.gameObject, StaticEditorFlags.BatchingStatic);
            return runways;
        }

        // ---------------- Arazi ve deniz ----------------

        private static void CreateTerrain(Transform world)
        {
            AircraftDataSetup.EnsureFolder(TerrainFolder);
            string path = $"{TerrainFolder}/IslandTerrain.asset";
            var data = AssetDatabase.LoadAssetAtPath<TerrainData>(path);
            if (data == null)
            {
                data = new TerrainData();
                AssetDatabase.CreateAsset(data, path);
            }

            data.heightmapResolution = HeightResolution;
            data.baseMapResolution = 512;
            data.alphamapResolution = SplatResolution;
            data.size = new Vector3(IslandMap.HalfSize * 2f, TerrainHeight, IslandMap.HalfSize * 2f);
            data.SetHeights(0, 0, Heights());
            data.terrainLayers = new[]
            {
                Layer("Sand", new Color(0.82f, 0.74f, 0.54f), new Color(0.75f, 0.67f, 0.48f), 24f),
                Layer("Grass", new Color(0.33f, 0.5f, 0.22f), new Color(0.25f, 0.42f, 0.18f), 40f),
                Layer("Rock", new Color(0.47f, 0.44f, 0.4f), new Color(0.36f, 0.34f, 0.32f), 60f),
                Layer("Snow", new Color(0.95f, 0.96f, 1f), new Color(0.86f, 0.89f, 0.95f), 60f),
            };
            data.SetAlphamaps(0, 0, Splat());
            EditorUtility.SetDirty(data);

            var go = Terrain.CreateTerrainGameObject(data);
            go.name = "Terrain";
            go.transform.SetParent(world, false);
            go.transform.position = new Vector3(-IslandMap.HalfSize, IslandMap.SeaBed, -IslandMap.HalfSize);

            // Mobil: kaba örgü, örneklenmiş çizim, gölge düşürmez.
            var terrain = go.GetComponent<Terrain>();
            terrain.materialTemplate = GraphicsSettings.currentRenderPipeline.defaultTerrainMaterial;
            terrain.drawInstanced = true;
            terrain.heightmapPixelError = 8f;
            terrain.basemapDistance = 900f;
            terrain.shadowCastingMode = ShadowCastingMode.Off;
            terrain.reflectionProbeUsage = ReflectionProbeUsage.Off;
        }

        /// <summary>Alt yarısı sis renginde gökyüzü: denizin bittiği yerde ufuk çizgisi belli olmaz.</summary>
        internal static Material Sky()
        {
            AircraftDataSetup.EnsureFolder(EditorAssetUtil.MaterialFolder);
            const string path = EditorAssetUtil.MaterialFolder + "/M_IslandSky.mat";
            var sky = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (sky == null)
            {
                Shader shader = Shader.Find("Skybox/Procedural");
                if (shader == null) throw new System.InvalidOperationException("Skybox/Procedural shader bulunamadı.");
                sky = new Material(shader);
                AssetDatabase.CreateAsset(sky, path);
            }
            sky.SetColor("_GroundColor", new Color(0.62f, 0.72f, 0.84f));
            sky.SetColor("_SkyTint", new Color(0.46f, 0.5f, 0.55f));
            sky.SetFloat("_AtmosphereThickness", 0.85f);
            sky.SetFloat("_Exposure", 1.25f);
            EditorUtility.SetDirty(sky);
            return sky;
        }

        private static float[,] Heights()
        {
            var heights = new float[HeightResolution, HeightResolution];
            for (int row = 0; row < HeightResolution; row++)
            for (int column = 0; column < HeightResolution; column++)
                heights[row, column] = Mathf.Clamp01(
                    (IslandMap.Height(Coordinate(column, HeightResolution - 1), Coordinate(row, HeightResolution - 1)) - IslandMap.SeaBed) / TerrainHeight);
            return heights;
        }

        /// <summary>Kıyıda kum, düzde çimen, dikte kaya, zirvede kar.</summary>
        private static float[,,] Splat()
        {
            const float step = 10f;
            var splat = new float[SplatResolution, SplatResolution, 4];
            for (int row = 0; row < SplatResolution; row++)
            for (int column = 0; column < SplatResolution; column++)
            {
                float x = Coordinate(column + 0.5f, SplatResolution), z = Coordinate(row + 0.5f, SplatResolution);
                float height = IslandMap.Height(x, z);
                float slope = new Vector2(IslandMap.Height(x + step, z) - height, IslandMap.Height(x, z + step) - height).magnitude / step;

                float sand = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(3f, 9f, height));
                float rock = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.55f, 0.95f, slope)) * (1f - sand);
                float snow = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(330f, 430f, height)) * (1f - rock * 0.7f);
                rock = Mathf.Max(rock, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(210f, 300f, height)) * (1f - snow));
                float grass = Mathf.Max(0f, 1f - sand - rock - snow);

                float total = sand + grass + rock + snow;
                splat[row, column, 0] = sand / total;
                splat[row, column, 1] = grass / total;
                splat[row, column, 2] = rock / total;
                splat[row, column, 3] = snow / total;
            }
            return splat;
        }

        private static float Coordinate(float index, int count) => Mathf.Lerp(-IslandMap.HalfSize, IslandMap.HalfSize, index / count);

        private static TerrainLayer Layer(string name, Color a, Color b, float tile)
        {
            string path = $"{TerrainFolder}/{name}.terrainlayer";
            var layer = AssetDatabase.LoadAssetAtPath<TerrainLayer>(path);
            if (layer == null)
            {
                layer = new TerrainLayer();
                AssetDatabase.CreateAsset(layer, path);
            }
            layer.diffuseTexture = EditorAssetUtil.NoiseTexture($"T_Terrain{name}", a, b);
            layer.tileSize = new Vector2(tile, tile);
            layer.metallic = 0f;
            layer.smoothness = 0f;
            layer.smoothnessSource = TerrainLayerSmoothnessSource.Constant; // dokunun alfası parlaklık sayılmasın
            EditorUtility.SetDirty(layer);
            return layer;
        }

        private static void CreateSea(Transform world)
        {
            var sea = EditorAssetUtil.VisualPrimitive(PrimitiveType.Plane, "Sea", world, Vector3.zero, new Vector3(1400f, 1f, 1400f),
                EditorAssetUtil.LitMaterial("M_Sea", new Color(0.05f, 0.27f, 0.42f), 0.82f));
            sea.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
            // Kalın kutu: hızlı uçak ince düzlemin içinden geçmesin.
            var box = sea.AddComponent<BoxCollider>();
            box.center = new Vector3(0f, -5f, 0f);
            box.size = new Vector3(10f, 10f, 10f);
        }

        private static void CreateForest(Transform world)
        {
            var go = new GameObject("Forest");
            go.transform.SetParent(world, false);
            var material = EditorAssetUtil.LitMaterial("M_Trees", Color.white, 0.05f);
            material.SetTexture("_BaseMap", EditorAssetUtil.PaletteTexture("T_TreePalette",
                new Color(0.16f, 0.34f, 0.15f), new Color(0.2f, 0.4f, 0.17f), new Color(0.13f, 0.29f, 0.17f), new Color(0.33f, 0.23f, 0.15f)));
            EditorUtility.SetDirty(material);
            UiKit.Set(go.AddComponent<IslandForest>(), "material", material);
        }

        // ---------------- Pistler ----------------

        private static Runway CreateRunway(Transform world, RunwaySite site)
        {
            var go = new GameObject($"Runway_{site.id}");
            go.transform.SetParent(world, false);
            var runway = go.AddComponent<Runway>();
            runway.Configure(site);
            EditorUtility.SetDirty(runway);

            var asphalt = EditorAssetUtil.LitMaterial("M_Runway", new Color(0.16f, 0.17f, 0.18f), 0.15f);
            var paint = EditorAssetUtil.LitMaterial("M_RunwayPaint", new Color(0.92f, 0.92f, 0.88f), 0.15f);
            var lamp = EditorAssetUtil.LitMaterial("M_RunwayLamp", new Color(1f, 0.85f, 0.4f), 0.4f, 0f, new Color(1f, 0.75f, 0.25f) * 3f);

            Part(go.transform, "Asphalt", new Vector3(0f, -1.5f, 0f), new Vector3(site.width, 3f, site.length), asphalt);

            float half = site.length * 0.5f;
            for (float z = -half + 70f; z <= half - 70f; z += 40f)
                Part(go.transform, "Dash", new Vector3(0f, 0.02f, z), new Vector3(1.4f, 0.1f, 20f), paint);

            int bars = Mathf.FloorToInt((site.width - 6f) / 4f);
            for (int i = 0; i < bars; i++)
            {
                float x = (i - (bars - 1) * 0.5f) * 4f;
                Part(go.transform, "Threshold", new Vector3(x, 0.02f, -half + 24f), new Vector3(1.8f, 0.1f, 26f), paint);
                Part(go.transform, "Threshold", new Vector3(x, 0.02f, half - 24f), new Vector3(1.8f, 0.1f, 26f), paint);
            }

            for (float z = -half; z <= half + 1f; z += site.length / 8f)
            for (int side = -1; side <= 1; side += 2)
                Part(go.transform, "Lamp", new Vector3(side * (site.width * 0.5f + 2f), 0.5f, z), new Vector3(1.2f, 1.2f, 1.2f), lamp);
            return runway;
        }

        private static void CreateAirport(Transform runway)
        {
            var wall = EditorAssetUtil.LitMaterial("M_AirportWall", new Color(0.78f, 0.8f, 0.83f), 0.3f);
            var roof = EditorAssetUtil.LitMaterial("M_AirportRoof", new Color(0.25f, 0.38f, 0.52f), 0.35f);
            var glass = EditorAssetUtil.LitMaterial("M_AirportGlass", new Color(0.1f, 0.2f, 0.28f), 0.9f);
            for (int i = 0; i < 3; i++)
            {
                var at = new Vector3(-110f, 9f, -70f + i * 62f);
                Solid(runway, PrimitiveType.Cube, "Hangar", at, new Vector3(46f, 20f, 50f), wall);
                Part(runway, "HangarRoof", at + new Vector3(0f, 11f, 0f), new Vector3(49f, 2.5f, 53f), roof);
            }
            Solid(runway, PrimitiveType.Cylinder, "Tower", new Vector3(-100f, 17f, 150f), new Vector3(9f, 18f, 9f), wall);
            Part(runway, "TowerCab", new Vector3(-100f, 38f, 150f), new Vector3(15f, 8f, 15f), glass);
            Part(runway, "TowerRoof", new Vector3(-100f, 43f, 150f), new Vector3(17f, 2f, 17f), roof);
        }

        // ---------------- İşaret noktaları ----------------

        private static void CreateVillage(Transform world)
        {
            var root = Group(world, "Village", new Vector3(IslandMap.Village.x, IslandMap.VillageElevation, IslandMap.Village.y));
            var walls = new[]
            {
                EditorAssetUtil.LitMaterial("M_HouseA", new Color(0.9f, 0.86f, 0.76f), 0.1f),
                EditorAssetUtil.LitMaterial("M_HouseB", new Color(0.82f, 0.72f, 0.6f), 0.1f),
            };
            var roof = EditorAssetUtil.LitMaterial("M_HouseRoof", new Color(0.62f, 0.25f, 0.17f), 0.1f);
            var random = new System.Random(99);
            for (int i = 0; i < 18; i++)
            {
                float angle = i * 137.5f, distance = 45f + i * 6f;
                var house = Group(root, $"House_{i + 1}", Quaternion.Euler(0f, angle, 0f) * Vector3.forward * distance);
                house.localRotation = Quaternion.Euler(0f, random.Next(4) * 90f + random.Next(-12, 12), 0f);
                float width = 11f + (float)random.NextDouble() * 4f;
                Solid(house, PrimitiveType.Cube, "Walls", new Vector3(0f, 3.5f, 0f), new Vector3(width, 9f, 14f), walls[i % walls.Length]);
                var top = Part(house, "Roof", new Vector3(0f, 8f, 0f), new Vector3(width * 0.74f, width * 0.74f, 15f), roof);
                top.transform.localRotation = Quaternion.Euler(0f, 0f, 45f);
            }
        }

        private static void CreateLighthouse(Transform world)
        {
            var root = Group(world, "Lighthouse", new Vector3(IslandMap.Lighthouse.x, IslandMap.LighthouseElevation, IslandMap.Lighthouse.y));
            var white = EditorAssetUtil.LitMaterial("M_LighthouseWhite", new Color(0.93f, 0.93f, 0.9f), 0.25f);
            var red = EditorAssetUtil.LitMaterial("M_LighthouseRed", new Color(0.75f, 0.14f, 0.12f), 0.25f);
            var lamp = EditorAssetUtil.LitMaterial("M_RunwayLamp", new Color(1f, 0.85f, 0.4f), 0.4f, 0f, new Color(1f, 0.75f, 0.25f) * 3f);
            for (int i = 0; i < 4; i++)
                Solid(root, PrimitiveType.Cylinder, "Tower", new Vector3(0f, 5f + i * 10f, 0f), new Vector3(13f - i * 1.4f, 5f, 13f - i * 1.4f), i % 2 == 0 ? white : red);
            EditorAssetUtil.VisualPrimitive(PrimitiveType.Sphere, "Lamp", root, new Vector3(0f, 43f, 0f), Vector3.one * 8f, lamp);
            Solid(root, PrimitiveType.Cube, "Keeper", new Vector3(18f, 4f, 6f), new Vector3(14f, 9f, 12f), white);
        }

        private static void CreateRuins(Transform world)
        {
            var root = Group(world, "Ruins", IslandMap.Above(IslandMap.Ruins, 0f));
            var stone = EditorAssetUtil.LitMaterial("M_Ruins", Stone, 0.05f);
            var random = new System.Random(5);
            for (int i = 0; i < 12; i++)
            {
                Vector3 offset = Quaternion.Euler(0f, i * 30f, 0f) * Vector3.forward * 48f;
                Vector3 world3 = root.position + offset;
                float height = 12f + (float)random.NextDouble() * 20f;
                offset.y = IslandMap.Surface(world3.x, world3.z) - root.position.y + height * 0.5f - 2f;
                Solid(root, PrimitiveType.Cylinder, "Column", offset, new Vector3(6f, height * 0.5f, 6f), stone);
            }
        }

        private static void CreateShipwreck(Transform world)
        {
            var root = Group(world, "Shipwreck", new Vector3(IslandMap.Shipwreck.x, 0f, IslandMap.Shipwreck.y));
            root.rotation = Quaternion.Euler(-9f, 35f, 16f);
            var hull = EditorAssetUtil.LitMaterial("M_ShipHull", new Color(0.42f, 0.17f, 0.12f), 0.2f);
            var deck = EditorAssetUtil.LitMaterial("M_ShipDeck", Wood, 0.1f);
            var cabin = EditorAssetUtil.LitMaterial("M_HouseA", new Color(0.9f, 0.86f, 0.76f), 0.1f);
            Solid(root, PrimitiveType.Cube, "Hull", new Vector3(0f, 2f, 0f), new Vector3(20f, 16f, 90f), hull);
            var bow = Solid(root, PrimitiveType.Cube, "Bow", new Vector3(0f, 2f, 45f), new Vector3(14.1f, 16f, 14.1f), hull);
            bow.transform.localRotation = Quaternion.Euler(0f, 45f, 0f);
            Part(root, "Deck", new Vector3(0f, 10.2f, 0f), new Vector3(18f, 0.6f, 86f), deck);
            Solid(root, PrimitiveType.Cube, "Cabin", new Vector3(0f, 16f, -28f), new Vector3(15f, 12f, 18f), cabin);
            Solid(root, PrimitiveType.Cylinder, "Funnel", new Vector3(0f, 25f, -30f), new Vector3(5f, 7f, 5f), hull);
        }

        // ---------------- Yardımcılar ----------------

        private static Transform Group(Transform parent, string name, Vector3 localPosition)
        {
            var group = new GameObject(name).transform;
            group.SetParent(parent, false);
            group.localPosition = localPosition;
            return group;
        }

        /// <summary>Yalnızca görsel küp.</summary>
        private static GameObject Part(Transform parent, string name, Vector3 position, Vector3 scale, Material material) =>
            EditorAssetUtil.VisualPrimitive(PrimitiveType.Cube, name, parent, position, scale, material);

        /// <summary>Çarpılınca kaza sayılan parça.</summary>
        private static GameObject Solid(Transform parent, PrimitiveType type, string name, Vector3 position, Vector3 scale, Material material)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = position;
            go.transform.localScale = scale;
            go.GetComponent<MeshRenderer>().sharedMaterial = material;
            return go;
        }
    }
}
