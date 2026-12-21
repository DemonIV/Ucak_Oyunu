using System;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UcakOyunu.Flight;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace UcakOyunu.EditorTools
{
    /// <summary>
    /// Kokpit içi: jet (HUD camı, iki çok işlevli ekran, kanopi yayı, aynalar) ve pervaneli (altılı gösterge paneli,
    /// ön cam dikmeleri). Geometri ve dokular kodla üretilir; uçak prefablarına göz noktasında, kapalı olarak eklenir.
    /// Ölçüler metre, orijin pilotun gözü, +Z ileri.
    /// </summary>
    public static class CockpitBuilder
    {
        public const string Folder = "Assets/_Game/Art/Cockpit";
        public enum Kind { Jet, Prop }

        public static string PrefabPath(Kind kind) => $"{Folder}/Cockpit_{kind}.prefab";
        public const string LayerName = "Cockpit";

        /// <summary>"Cockpit" katmanını (ilk boş kullanıcı katmanı) açar, numarasını döndürür.</summary>
        public static int EnsureLayer()
        {
            int existing = LayerMask.NameToLayer(LayerName);
            if (existing >= 0) return existing;
            var tagManager = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TagManager.asset")[0]);
            var layers = tagManager.FindProperty("layers");
            for (int i = 8; i < layers.arraySize; i++)
            {
                var layer = layers.GetArrayElementAtIndex(i);
                if (!string.IsNullOrEmpty(layer.stringValue)) continue;
                layer.stringValue = LayerName;
                tagManager.ApplyModifiedPropertiesWithoutUndo();
                return i;
            }
            throw new InvalidOperationException("Boş katman kalmadı: Cockpit katmanı açılamadı.");
        }

        private static void SetLayer(GameObject go, int layer)
        {
            foreach (var t in go.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = layer;
        }

        /// <summary>Kamera burnun biraz altına bakar: panel daha çok görünür, ufuk yine üst yarıda kalır.</summary>
        private const float EyePitch = 3f;

        private sealed class Layout
        {
            public float HalfWidth, PanelZ, WingZ, CenterHalf, PanelTop, PanelBottom;
            public float Width => HalfWidth * 2f;
            public float Height => PanelTop - PanelBottom;
        }

        private static readonly Layout JetLayout = new Layout { HalfWidth = 0.46f, PanelZ = 0.68f, WingZ = 0.47f, CenterHalf = 0.28f, PanelTop = -0.15f, PanelBottom = -0.61f };
        private static readonly Layout PropLayout = new Layout { HalfWidth = 0.44f, PanelZ = 0.72f, WingZ = 0.55f, CenterHalf = 0.34f, PanelTop = -0.16f, PanelBottom = -0.60f };

        private readonly struct GaugeSpec
        {
            public readonly GaugeKind Kind;
            public readonly Vector2 Center;
            public readonly float Radius, Min, Max, MinAngle, MaxAngle, NeedleLength;

            public GaugeSpec(GaugeKind kind, float x, float y, float radius, float min = 0f, float max = 1f, float minAngle = 0f,
                float maxAngle = 300f, float needle = 0.85f)
            {
                Kind = kind; Center = new Vector2(x, y); Radius = radius; Min = min; Max = max;
                MinAngle = minAngle; MaxAngle = maxAngle; NeedleLength = needle;
            }
        }

        private static readonly GaugeSpec[] JetGauges =
        {
            new GaugeSpec(GaugeKind.Attitude, 0f, -0.29f, 0.031f),
            new GaugeSpec(GaugeKind.Airspeed, -0.046f, -0.362f, 0.026f, 0f, 1400f, 0f, 320f),
            new GaugeSpec(GaugeKind.Altitude, 0.046f, -0.362f, 0.026f, 0f, 1000f),
            new GaugeSpec(GaugeKind.AltitudeThousands, 0.046f, -0.362f, 0.026f, 0f, 10000f, 0f, 0f, 0.55f),
        };

        private static readonly GaugeSpec[] PropGauges =
        {
            new GaugeSpec(GaugeKind.Airspeed, -0.095f, -0.225f, 0.036f, 0f, 700f, 0f, 320f),
            new GaugeSpec(GaugeKind.Attitude, 0f, -0.225f, 0.033f),
            new GaugeSpec(GaugeKind.Altitude, 0.095f, -0.225f, 0.036f, 0f, 1000f),
            new GaugeSpec(GaugeKind.AltitudeThousands, 0.095f, -0.225f, 0.036f, 0f, 10000f, 0f, 0f, 0.55f),
            new GaugeSpec(GaugeKind.Throttle, -0.095f, -0.315f, 0.036f, 0f, 1f, -40f, 220f),
            new GaugeSpec(GaugeKind.Heading, 0f, -0.315f, 0.033f),
            new GaugeSpec(GaugeKind.VerticalSpeed, 0.095f, -0.315f, 0.036f, -40f, 40f, -170f, -10f),
        };

        // ---------------- Uçağa ekleme ----------------

        /// <summary>Kanopi camının köşelerinden göz noktası: tepenin biraz altı, ön camın biraz gerisi.</summary>
        public static Vector3 EyeFromCanopy(Transform root, IEnumerable<Renderer> canopy, Vector3 offset)
        {
            var points = new List<Vector3>();
            foreach (var r in canopy)
            {
                var mf = r.GetComponent<MeshFilter>();
                if (mf == null || mf.sharedMesh == null) continue;
                foreach (var v in mf.sharedMesh.vertices) points.Add(root.InverseTransformPoint(r.transform.TransformPoint(v)));
            }
            if (points.Count == 0) return offset;
            var b = new Bounds(points[0], Vector3.zero);
            foreach (var p in points) b.Encapsulate(p);
            float y = b.max.y - Mathf.Clamp(b.size.y * 0.35f, 0.17f, 0.34f);
            float z = b.max.z - Mathf.Clamp(b.size.z * 0.42f, 0.45f, 1.4f);
            return new Vector3(0f, y, z) + offset;
        }

        /// <summary>Kokpiti (prefab örneği) uçağa göz noktasında, kapalı olarak ekler.</summary>
        public static (GameObject cockpit, Transform eye) Attach(Transform aircraftRoot, Kind kind, Vector3 eyePosition)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath(kind));
            if (prefab == null) prefab = Build(kind);
            var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab, aircraftRoot);
            instance.name = "Cockpit";
            instance.transform.localPosition = eyePosition;
            instance.transform.localRotation = Quaternion.identity;
            instance.transform.localScale = Vector3.one;
            instance.SetActive(false);
            return (instance, instance.transform.Find("Eye"));
        }

        [MenuItem("Tools/UcakOyunu/Kokpit/Kokpitleri Yeniden Üret")]
        public static void BuildAll()
        {
            Build(Kind.Jet);
            Build(Kind.Prop);
            AssetDatabase.SaveAssets();
        }

        // ---------------- Prefab ----------------

        public static GameObject Build(Kind kind)
        {
            AircraftDataSetup.EnsureFolder(Folder);
            bool jet = kind == Kind.Jet;
            var layout = jet ? JetLayout : PropLayout;
            var gauges = jet ? JetGauges : PropGauges;

            var panelTex = PanelTexture(kind, layout, gauges);
            var paint = Lit($"M_Cockpit_{kind}Paint", jet ? new Color(0.16f, 0.17f, 0.18f) : new Color(0.15f, 0.15f, 0.14f), 0.22f);
            var frame = jet
                ? Lit("M_Cockpit_Frame", new Color(0.46f, 0.51f, 0.53f), 0.45f, 0.3f)
                : Lit("M_Cockpit_PropFrame", new Color(0.15f, 0.15f, 0.14f), 0.3f, 0.2f);
            var panel = Lit($"M_Cockpit_{kind}Panel", Color.white, 0.3f, 0f, panelTex, 0.22f);
            var mirror = Lit("M_Cockpit_Mirror", new Color(0.1f, 0.12f, 0.14f), 0.96f, 0.85f);
            var leather = Lit("M_Cockpit_Leather", new Color(0.2f, 0.14f, 0.1f), 0.18f);
            var needle = Lit("M_Cockpit_Needle", new Color(0.95f, 0.95f, 0.9f), 0.4f, 0f, null, 0.6f);
            var symbol = Lit("M_Cockpit_Symbol", new Color(1f, 0.6f, 0.1f), 0.4f, 0f, null, 0.8f);
            var attitude = Lit("M_Cockpit_Attitude", Color.white, 0.5f, 0f, AttitudeTexture(), 0.35f);
            var compass = Lit("M_Cockpit_Compass", Color.white, 0.4f, 0f, CompassTexture(), 0.35f);

            var root = new GameObject($"Cockpit_{kind}");
            var eye = new GameObject("Eye").transform;
            eye.SetParent(root.transform, false);
            eye.localRotation = Quaternion.Euler(EyePitch, 0f, 0f);

            var kit = new MeshKit();
            Shell(kit, layout, jet);
            kit.Reserve(5);
            var shell = new GameObject("Shell");
            shell.transform.SetParent(root.transform, false);
            shell.AddComponent<MeshFilter>().sharedMesh = SaveMesh(kit.ToMesh($"Cockpit_{kind}_Shell"));
            var shellRenderer = shell.AddComponent<MeshRenderer>();
            shellRenderer.sharedMaterials = new[] { paint, frame, panel, mirror, leather };
            shellRenderer.shadowCastingMode = ShadowCastingMode.Off;

            CreateInstruments(root.transform, layout, gauges, needle, symbol, attitude, compass);
            if (jet) CreateHud(root.transform);
            SetLayer(root, EnsureLayer());

            string path = PrefabPath(kind);
            var prefab = PrefabUtility.SaveAsPrefabAsset(root, path);
            Object.DestroyImmediate(root);
            return prefab;
        }

        // ---------------- Kabuk geometrisi ----------------

        private const int SubPaint = 0, SubFrame = 1, SubPanel = 2, SubMirror = 3, SubLeather = 4;

        private static void Shell(MeshKit kit, Layout l, bool jet)
        {
            Vector3 eye = Vector3.zero;
            float W = l.HalfWidth;

            // Panel: düz orta parça + pilota doğru kıvrılan iki kanat. UV = panel metresi (doku düzgün ölçekli).
            Vector2 Uv(float x, float y) => new Vector2((x + W) / l.Width, (y - l.PanelBottom) / l.Height);
            var columns = new[] { -W, -l.CenterHalf, l.CenterHalf, W };
            float ZAt(float x) => Mathf.Abs(x) <= l.CenterHalf ? l.PanelZ : Mathf.Lerp(l.PanelZ, l.WingZ, (Mathf.Abs(x) - l.CenterHalf) / (W - l.CenterHalf));
            for (int i = 0; i < 3; i++)
            {
                float x0 = columns[i], x1 = columns[i + 1];
                kit.QuadToward(SubPanel, eye,
                    new Vector3(x0, l.PanelBottom, ZAt(x0)), new Vector3(x1, l.PanelBottom, ZAt(x1)),
                    new Vector3(x1, l.PanelTop, ZAt(x1)), new Vector3(x0, l.PanelTop, ZAt(x0)),
                    Uv(x0, l.PanelBottom), Uv(x1, l.PanelBottom), Uv(x1, l.PanelTop), Uv(x0, l.PanelTop));
            }

            // Siperlik: panelin üstünden pilota doğru uzanan kavisli başlık + ön dudak.
            const int segments = 16;
            float lipDepth = jet ? 0.13f : 0.1f;
            Vector3 Lip(float x)
            {
                float s = x / W;
                return new Vector3(x, l.PanelTop + 0.038f - 0.035f * s * s, ZAt(x) - lipDepth * (1f - s * s));
            }
            for (int i = 0; i < segments; i++)
            {
                float x0 = Mathf.Lerp(-W, W, i / (float)segments), x1 = Mathf.Lerp(-W, W, (i + 1) / (float)segments);
                Vector3 b0 = new Vector3(x0, l.PanelTop, ZAt(x0)), b1 = new Vector3(x1, l.PanelTop, ZAt(x1));
                Vector3 f0 = Lip(x0), f1 = Lip(x1);
                kit.Quad(SubPaint, f0, f1, b1, b0, Vector3.up + Vector3.back * 0.3f);
                Vector3 d0 = f0 + Vector3.down * 0.022f, d1 = f1 + Vector3.down * 0.022f;
                kit.QuadToward(jet ? SubPaint : SubLeather, eye, d0, d1, f1, f0);
                // Dudağın altı → panel üstü (kapanış).
                kit.QuadToward(SubPaint, eye, new Vector3(x0, l.PanelTop - 0.002f, ZAt(x0)), new Vector3(x1, l.PanelTop - 0.002f, ZAt(x1)), d1, d0);
            }

            // Yan duvarlar (içe bakar) ve kanopi rayları.
            foreach (float side in new[] { -1f, 1f })
            {
                float x = side * W;
                kit.QuadToward(SubPaint, eye,
                    new Vector3(x, -0.8f, -0.4f), new Vector3(x, -0.8f, l.WingZ),
                    new Vector3(x, -0.13f, l.WingZ), new Vector3(x, -0.13f, -0.4f));
                kit.Box(SubFrame, new Vector3(x + side * 0.02f, -0.118f, (l.WingZ - 0.45f) * 0.5f), new Vector3(0.045f, 0.026f, l.WingZ + 0.45f), Quaternion.identity);
            }

            if (jet) JetFrame(kit, l);
            else PropFrame(kit, l);
        }

        /// <summary>Kanopi yayı (perçinli çerçeve), iki ayna, HUD gövdesi ve dikmeleri.</summary>
        private static void JetFrame(MeshKit kit, Layout l)
        {
            const int steps = 28;
            const float radius = 0.445f, height = 0.55f, baseY = -0.13f, baseZ = 0.47f, lean = 0.08f;
            Vector3 Arch(float t) => new Vector3(radius * Mathf.Cos(t), baseY + height * Mathf.Sin(t), baseZ - lean * Mathf.Sin(t));
            for (int i = 0; i < steps; i++)
            {
                float t0 = Mathf.PI * i / steps, t1 = Mathf.PI * (i + 1) / steps;
                kit.Beam(SubFrame, Arch(t0), Arch(t1), 0.038f, 0.034f, Vector3.forward);
            }

            // HUD: siperlik üstünde projektör gövdesi, iki dikme, üst kiriş.
            kit.Box(SubFrame, new Vector3(0f, l.PanelTop + 0.045f, 0.6f), new Vector3(0.17f, 0.03f, 0.12f), Quaternion.identity);
            foreach (float s in new[] { -1f, 1f })
                kit.Box(SubFrame, new Vector3(s * 0.079f, -0.03f, 0.586f), new Vector3(0.008f, 0.15f, 0.012f), Quaternion.identity);
            kit.Box(SubFrame, new Vector3(0f, 0.047f, 0.588f), new Vector3(0.166f, 0.008f, 0.014f), Quaternion.identity);
        }

        /// <summary>Üç parçalı ön cam: iki dikme, üst kiriş, yan dikmeler; panel üstünde deri kenar.</summary>
        private static void PropFrame(MeshKit kit, Layout l)
        {
            foreach (float s in new[] { -1f, 1f })
            {
                kit.Beam(SubFrame, new Vector3(s * 0.165f, l.PanelTop + 0.02f, 0.64f), new Vector3(s * 0.145f, 0.24f, 0.55f), 0.028f, 0.03f, Vector3.forward);
                kit.Beam(SubFrame, new Vector3(s * 0.42f, -0.13f, 0.5f), new Vector3(s * 0.29f, 0.31f, 0.39f), 0.018f, 0.02f, Vector3.forward);
                kit.Beam(SubFrame, new Vector3(s * 0.145f, 0.24f, 0.55f), new Vector3(s * 0.29f, 0.31f, 0.39f), 0.018f, 0.02f, Vector3.forward);
            }
            kit.Beam(SubFrame, new Vector3(-0.15f, 0.24f, 0.55f), new Vector3(0.15f, 0.24f, 0.55f), 0.03f, 0.028f, Vector3.forward);
        }

        // ---------------- Göstergeler ----------------

        private static void CreateInstruments(Transform root, Layout l, GaugeSpec[] specs, Material needle, Material symbol,
            Material attitude, Material compass)
        {
            var go = new GameObject("Instruments");
            go.transform.SetParent(root, false);
            var needleMesh = SaveMesh(NeedleMesh());
            var attitudeDisc = SaveMesh(DiscMesh("Cockpit_AttitudeDisc", 0.0833f));
            var fullDisc = SaveMesh(DiscMesh("Cockpit_CompassDisc", 0.5f));
            var symbolMesh = SaveMesh(SymbolMesh());

            var gauges = new List<Gauge>();
            foreach (var spec in specs)
            {
                var pivot = new GameObject(spec.Kind.ToString()).transform;
                pivot.SetParent(go.transform, false);
                Mesh mesh;
                Material material;
                float depth;
                Vector3 scale;
                if (spec.Kind == GaugeKind.Attitude || spec.Kind == GaugeKind.Heading)
                {
                    mesh = spec.Kind == GaugeKind.Attitude ? attitudeDisc : fullDisc;
                    material = spec.Kind == GaugeKind.Attitude ? attitude : compass;
                    depth = 0.0015f;
                    scale = new Vector3(spec.Radius, spec.Radius, 1f);

                    // Sabit uçak sembolü (turuncu), diskin önünde.
                    var reference = new GameObject("Reference");
                    reference.transform.SetParent(go.transform, false);
                    reference.transform.localPosition = new Vector3(spec.Center.x, spec.Center.y, l.PanelZ - 0.004f);
                    reference.transform.localScale = new Vector3(spec.Radius, spec.Radius, 1f);
                    reference.AddComponent<MeshFilter>().sharedMesh = spec.Kind == GaugeKind.Attitude ? symbolMesh : needleMesh;
                    AddRenderer(reference, symbol);
                    if (spec.Kind == GaugeKind.Heading) reference.transform.localScale = new Vector3(spec.Radius * 0.35f, spec.Radius * 1.1f, 1f);
                }
                else
                {
                    mesh = needleMesh;
                    material = needle;
                    depth = spec.Kind == GaugeKind.AltitudeThousands ? 0.0035f : 0.003f;
                    float length = spec.Radius * spec.NeedleLength;
                    scale = new Vector3(length, length, 1f);
                }
                pivot.localPosition = new Vector3(spec.Center.x, spec.Center.y, l.PanelZ - depth);
                pivot.localScale = scale;
                pivot.gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
                AddRenderer(pivot.gameObject, material);
                gauges.Add(new Gauge
                {
                    needle = pivot, kind = spec.Kind, min = spec.Min, max = spec.Max, minAngle = spec.MinAngle, maxAngle = spec.MaxAngle,
                });
            }

            var instruments = go.AddComponent<CockpitInstruments>();
            var so = new SerializedObject(instruments);
            var p = so.FindProperty("gauges");
            p.arraySize = gauges.Count;
            for (int i = 0; i < gauges.Count; i++)
            {
                var e = p.GetArrayElementAtIndex(i);
                e.FindPropertyRelative("needle").objectReferenceValue = gauges[i].needle;
                e.FindPropertyRelative("kind").enumValueIndex = (int)gauges[i].kind;
                e.FindPropertyRelative("min").floatValue = gauges[i].min;
                e.FindPropertyRelative("max").floatValue = gauges[i].max;
                e.FindPropertyRelative("minAngle").floatValue = gauges[i].minAngle;
                e.FindPropertyRelative("maxAngle").floatValue = gauges[i].maxAngle;
            }
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void AddRenderer(GameObject go, Material material)
        {
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = material;
            r.shadowCastingMode = ShadowCastingMode.Off;
        }

        // ---------------- HUD ----------------

        private static readonly Color HudGreen = new Color(0.4f, 1f, 0.55f, 0.95f);
        private const float HudDistance = 0.62f;

        private static void CreateHud(Transform root)
        {
            // Birleştirici cam (çok hafif yeşil) — çizgiler camın hemen arkasındaki düzlemde.
            var glass = new GameObject("HudGlass");
            glass.transform.SetParent(root, false);
            var kit = new MeshKit();
            kit.QuadToward(0, Vector3.zero, new Vector3(-0.074f, -0.105f, 0.586f), new Vector3(0.074f, -0.105f, 0.586f),
                new Vector3(0.074f, 0.042f, 0.586f), new Vector3(-0.074f, 0.042f, 0.586f));
            glass.AddComponent<MeshFilter>().sharedMesh = SaveMesh(kit.ToMesh("Cockpit_HudGlass"));
            AddRenderer(glass, EditorAssetUtil.GlowMaterial("M_Cockpit_HudGlass", new Color(0.55f, 0.95f, 0.7f, 0.08f)));

            var canvasGo = new GameObject("HudCanvas", typeof(RectTransform));
            canvasGo.transform.SetParent(root, false);
            var canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            var rect = (RectTransform)canvasGo.transform;
            // 1 birim = 1 mm; pivot = burun doğrultusu (kanvasın içinde, üst kısma yakın).
            rect.sizeDelta = new Vector2(146f, 144f);
            rect.pivot = new Vector2(0.5f, 102f / 144f);
            rect.localPosition = new Vector3(0f, 0f, HudDistance);
            rect.localScale = Vector3.one * 0.001f;
            canvasGo.AddComponent<RectMask2D>();

            // Uçuş yolu işareti: halka + kanatlar + kuyruk.
            Hud(rect, "FpmRing", Vector2.zero, new Vector2(8f, 8f), EditorAssetUtil.RingSprite());
            Hud(rect, "FpmWingL", new Vector2(-8f, 0f), new Vector2(8f, 0.7f));
            Hud(rect, "FpmWingR", new Vector2(8f, 0f), new Vector2(8f, 0.7f));
            Hud(rect, "FpmFin", new Vector2(0f, 6f), new Vector2(0.7f, 4f));

            // Yunuslama merdiveni (yatışla döner).
            var ladder = new GameObject("Ladder", typeof(RectTransform)).GetComponent<RectTransform>();
            ladder.SetParent(rect, false);
            ladder.sizeDelta = Vector2.zero;
            var rungs = new List<RectTransform>();
            var angles = new List<float>();
            for (int a = -30; a <= 30; a += 5)
            {
                var rung = new GameObject(a == 0 ? "Horizon" : $"Rung{a:+0;-0}", typeof(RectTransform)).GetComponent<RectTransform>();
                rung.SetParent(ladder, false);
                rung.sizeDelta = Vector2.zero;
                if (a == 0)
                {
                    Hud(rung, "L", new Vector2(-46f, 0f), new Vector2(76f, 0.8f));
                    Hud(rung, "R", new Vector2(46f, 0f), new Vector2(76f, 0.8f));
                }
                else
                {
                    float tick = a > 0 ? -2.5f : 2.5f; // uçlar ufka doğru
                    foreach (float s in new[] { -1f, 1f })
                    {
                        if (a > 0) Hud(rung, "Bar", new Vector2(s * 22f, 0f), new Vector2(24f, 0.7f));
                        else
                        {
                            Hud(rung, "Dash1", new Vector2(s * 14f, 0f), new Vector2(8f, 0.7f));
                            Hud(rung, "Dash2", new Vector2(s * 29f, 0f), new Vector2(8f, 0.7f));
                        }
                        Hud(rung, "Tick", new Vector2(s * 33.6f, tick * 0.5f), new Vector2(0.7f, 2.5f));
                        if (a % 10 == 0) HudText(rung, "Num", Mathf.Abs(a).ToString(), new Vector2(s * 41f, tick * 0.3f), 5f);
                    }
                }
                rungs.Add(rung);
                angles.Add(a);
            }

            // Hız (sol), irtifa (sağ), yön (üst).
            var speed = Box(rect, "Speed", new Vector2(-50f, -18f));
            var altitude = Box(rect, "Altitude", new Vector2(50f, -18f));
            var heading = Box(rect, "Heading", new Vector2(0f, 33f));

            var hud = canvasGo.AddComponent<CockpitHud>();
            var so = new SerializedObject(hud);
            so.FindProperty("ladder").objectReferenceValue = ladder;
            var r = so.FindProperty("rungs");
            r.arraySize = rungs.Count;
            for (int i = 0; i < rungs.Count; i++) r.GetArrayElementAtIndex(i).objectReferenceValue = rungs[i];
            var ang = so.FindProperty("rungAngles");
            ang.arraySize = angles.Count;
            for (int i = 0; i < angles.Count; i++) ang.GetArrayElementAtIndex(i).floatValue = angles[i];
            so.FindProperty("speedText").objectReferenceValue = speed;
            so.FindProperty("altitudeText").objectReferenceValue = altitude;
            so.FindProperty("headingText").objectReferenceValue = heading;
            so.FindProperty("distance").floatValue = HudDistance * 1000f;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static Image Hud(Transform parent, string name, Vector2 position, Vector2 size, Sprite sprite = null)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var image = go.AddComponent<Image>();
            image.sprite = sprite != null ? sprite : EditorAssetUtil.WhiteSprite();
            image.color = HudGreen;
            image.raycastTarget = false;
            var rt = image.rectTransform;
            rt.anchoredPosition = position;
            rt.sizeDelta = size;
            return image;
        }

        private static TMP_Text HudText(Transform parent, string name, string text, Vector2 position, float size)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var t = go.AddComponent<TextMeshProUGUI>();
            t.text = text;
            t.fontSize = size;
            t.color = HudGreen;
            t.alignment = TextAlignmentOptions.Center;
            t.textWrappingMode = TextWrappingModes.NoWrap;
            t.raycastTarget = false;
            t.rectTransform.anchoredPosition = position;
            t.rectTransform.sizeDelta = new Vector2(30f, 8f);
            return t;
        }

        /// <summary>İnce çerçeveli değer kutusu.</summary>
        private static TMP_Text Box(Transform parent, string name, Vector2 position)
        {
            var box = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            box.SetParent(parent, false);
            box.anchoredPosition = position;
            box.sizeDelta = new Vector2(26f, 10f);
            Hud(box, "Top", new Vector2(0f, 5f), new Vector2(26f, 0.6f));
            Hud(box, "Bottom", new Vector2(0f, -5f), new Vector2(26f, 0.6f));
            Hud(box, "Left", new Vector2(-13f, 0f), new Vector2(0.6f, 10f));
            Hud(box, "Right", new Vector2(13f, 0f), new Vector2(0.6f, 10f));
            return HudText(box, "Value", "000", Vector2.zero, 6.5f);
        }

        // ---------------- Küçük mesh'ler ----------------

        /// <summary>Yukarı bakan ince ibre: pivot tabanda, boy 1.</summary>
        private static Mesh NeedleMesh()
        {
            var kit = new MeshKit();
            kit.QuadToward(0, new Vector3(0f, 0f, -1f), new Vector3(-0.045f, -0.18f, 0f), new Vector3(0.045f, -0.18f, 0f),
                new Vector3(0.012f, 1f, 0f), new Vector3(-0.012f, 1f, 0f));
            return kit.ToMesh("Cockpit_Needle");
        }

        /// <summary>Yapay ufuktaki sabit uçak sembolü: iki kol ve orta nokta.</summary>
        private static Mesh SymbolMesh()
        {
            var kit = new MeshKit();
            var eye = new Vector3(0f, 0f, -1f);
            kit.QuadToward(0, eye, new Vector3(-0.75f, -0.03f, 0f), new Vector3(-0.22f, -0.03f, 0f), new Vector3(-0.22f, 0.03f, 0f), new Vector3(-0.75f, 0.03f, 0f));
            kit.QuadToward(0, eye, new Vector3(0.22f, -0.03f, 0f), new Vector3(0.75f, -0.03f, 0f), new Vector3(0.75f, 0.03f, 0f), new Vector3(0.22f, 0.03f, 0f));
            kit.QuadToward(0, eye, new Vector3(-0.05f, -0.05f, 0f), new Vector3(0.05f, -0.05f, 0f), new Vector3(0.05f, 0.05f, 0f), new Vector3(-0.05f, 0.05f, 0f));
            return kit.ToMesh("Cockpit_Symbol");
        }

        /// <summary>Birim disk; v ekseni <paramref name="vHalfRange"/> kadar dokuyu kaplar (yapay ufukta ±30°).</summary>
        private static Mesh DiscMesh(string name, float vHalfRange)
        {
            const int sides = 40;
            var kit = new MeshKit();
            var eye = new Vector3(0f, 0f, -1f);
            for (int i = 0; i < sides; i++)
            {
                float a0 = Mathf.PI * 2f * i / sides, a1 = Mathf.PI * 2f * (i + 1) / sides;
                var p0 = new Vector3(Mathf.Cos(a0), Mathf.Sin(a0), 0f);
                var p1 = new Vector3(Mathf.Cos(a1), Mathf.Sin(a1), 0f);
                Vector2 Uv(Vector3 p) => new Vector2(0.5f + 0.5f * p.x, 0.5f + vHalfRange * p.y);
                kit.TriangleToward(0, eye, Vector3.zero, p0, p1, Uv(Vector3.zero), Uv(p0), Uv(p1));
            }
            return kit.ToMesh(name);
        }

        private static Mesh SaveMesh(Mesh mesh)
        {
            string path = $"{Folder}/{mesh.name}.asset";
            var existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (existing == null)
            {
                AssetDatabase.CreateAsset(mesh, path);
                return mesh;
            }
            EditorUtility.CopySerialized(mesh, existing);
            Object.DestroyImmediate(mesh);
            EditorUtility.SetDirty(existing);
            return existing;
        }

        // ---------------- Malzemeler ----------------

        private static Material Lit(string name, Color color, float smoothness, float metallic = 0f, Texture2D texture = null, float glow = 0f)
        {
            AircraftDataSetup.EnsureFolder(Folder);
            string path = $"{Folder}/{name}.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(EditorAssetUtil.LitShader);
                AssetDatabase.CreateAsset(mat, path);
            }
            mat.shader = EditorAssetUtil.LitShader;
            mat.SetColor("_BaseColor", color);
            mat.SetTexture("_BaseMap", texture);
            mat.SetFloat("_Smoothness", smoothness);
            mat.SetFloat("_Metallic", metallic);
            // Hafif öz ışık: göstergeler gölgede de okunur.
            if (glow > 0f)
            {
                mat.EnableKeyword("_EMISSION");
                mat.SetTexture("_EmissionMap", texture);
                mat.SetColor("_EmissionColor", (texture != null ? Color.white : color) * glow);
                mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            }
            else
            {
                mat.DisableKeyword("_EMISSION");
                mat.SetColor("_EmissionColor", Color.black);
            }
            EditorUtility.SetDirty(mat);
            return mat;
        }

        // ---------------- Dokular ----------------

        private static Texture2D PanelTexture(Kind kind, Layout l, GaugeSpec[] gauges)
        {
            bool jet = kind == Kind.Jet;
            var r = new Raster(1024, 512, l.Width / 1024f, -l.HalfWidth, l.PanelBottom,
                jet ? new Color(0.15f, 0.16f, 0.17f) : new Color(0.1f, 0.1f, 0.095f));
            r.Grain(0.018f, 11);
            if (jet) JetPanel(r, l);
            else PropPanel(r, l);
            foreach (var g in gauges) GaugeFace(r, g, jet);
            return r.Save($"{Folder}/T_Cockpit_{kind}Panel.png");
        }

        private static void JetPanel(Raster r, Layout l)
        {
            var seam = new Color(0.09f, 0.095f, 0.1f);
            // Alt panel bölmeleri ve vidalar.
            foreach (float x in new[] { -0.28f, -0.075f, 0.075f, 0.28f }) r.Line(x, l.PanelBottom, x, l.PanelTop, 0.0025f, seam);
            r.Line(-l.HalfWidth, -0.43f, l.HalfWidth, -0.43f, 0.0025f, seam);
            foreach (float x in new[] { -0.27f, -0.085f, 0.085f, 0.27f })
            foreach (float y in new[] { -0.165f, -0.42f })
                r.Circle(x, y, 0.003f, new Color(0.3f, 0.31f, 0.32f));

            // Ön kontrol paneli (tuş takımı, yeşil ekran şeridi).
            r.RoundRect(-0.066f, -0.248f, 0.066f, -0.163f, 0.004f, new Color(0.08f, 0.085f, 0.09f));
            r.RoundRect(-0.056f, -0.19f, 0.056f, -0.17f, 0.002f, new Color(0.02f, 0.06f, 0.03f));
            for (int i = 0; i < 6; i++) r.Rect(-0.05f + i * 0.0175f, -0.184f, -0.04f + i * 0.0175f, -0.176f, new Color(0.25f, 0.85f, 0.4f));
            for (int row = 0; row < 3; row++)
            for (int col = 0; col < 4; col++)
            {
                float x = -0.045f + col * 0.03f, y = -0.208f - row * 0.014f;
                r.RoundRect(x - 0.009f, y - 0.005f, x + 0.009f, y + 0.005f, 0.0015f, new Color(0.62f, 0.63f, 0.6f));
            }

            Mfd(r, -0.268f, -0.4f, -0.088f, -0.205f, true);
            Mfd(r, 0.088f, -0.4f, 0.268f, -0.205f, false);

            // Yan paneller: anahtar sıraları, ikaz lambaları, etiket şeritleri.
            foreach (float s in new[] { -1f, 1f })
            {
                for (int row = 0; row < 4; row++)
                for (int col = 0; col < 4; col++)
                {
                    float x = s * (0.31f + col * 0.035f), y = -0.2f - row * 0.05f;
                    r.Circle(x, y, 0.006f, new Color(0.06f, 0.06f, 0.065f));
                    r.Line(x, y, x + 0.002f, y + 0.012f, 0.0028f, new Color(0.75f, 0.76f, 0.74f));
                    r.Rect(x - 0.011f, y - 0.016f, x + 0.011f, y - 0.013f, new Color(0.78f, 0.78f, 0.74f));
                }
                for (int i = 0; i < 3; i++)
                {
                    float x = s * (0.31f + i * 0.045f);
                    var lamp = i == 0 ? new Color(0.85f, 0.55f, 0.1f) : i == 1 ? new Color(0.2f, 0.7f, 0.3f) : new Color(0.55f, 0.12f, 0.1f);
                    r.RoundRect(x - 0.014f, -0.4f, x + 0.014f, -0.385f, 0.002f, lamp * 0.8f);
                }
            }
        }

        /// <summary>Çok işlevli ekran: çerçeve, yan tuşlar; solda radar, sağda harita.</summary>
        private static void Mfd(Raster r, float x0, float y0, float x1, float y1, bool radar)
        {
            r.RoundRect(x0, y0, x1, y1, 0.006f, new Color(0.2f, 0.21f, 0.22f));
            for (int i = 0; i < 5; i++)
            {
                float y = Mathf.Lerp(y0 + 0.03f, y1 - 0.03f, i / 4f);
                r.RoundRect(x0 + 0.004f, y - 0.007f, x0 + 0.014f, y + 0.007f, 0.0015f, new Color(0.55f, 0.56f, 0.55f));
                r.RoundRect(x1 - 0.014f, y - 0.007f, x1 - 0.004f, y + 0.007f, 0.0015f, new Color(0.55f, 0.56f, 0.55f));
            }
            float sx0 = x0 + 0.02f, sx1 = x1 - 0.02f, sy0 = y0 + 0.012f, sy1 = y1 - 0.012f;
            r.Rect(sx0, sy0, sx1, sy1, new Color(0.01f, 0.025f, 0.015f));
            var green = new Color(0.25f, 0.9f, 0.4f);
            var dim = new Color(0.12f, 0.42f, 0.2f);
            float cx = (sx0 + sx1) * 0.5f;
            if (radar)
            {
                float cy = sy0 + 0.008f;
                foreach (float rad in new[] { 0.045f, 0.09f, 0.135f }) r.Arc(cx, cy, rad, -60f, 60f, 0.0012f, dim, sx0, sy0, sx1, sy1);
                foreach (float a in new[] { -60f, -30f, 0f, 30f, 60f })
                {
                    float rad = a * Mathf.Deg2Rad;
                    r.Line(cx, cy, cx + Mathf.Sin(rad) * 0.17f, cy + Mathf.Cos(rad) * 0.17f, 0.001f, dim, sx0, sy0, sx1, sy1);
                }
                foreach (var (dx, dy) in new[] { (-0.03f, 0.11f), (0.04f, 0.07f), (0.015f, 0.15f) })
                    r.Rect(cx + dx - 0.003f, cy + dy - 0.003f, cx + dx + 0.003f, cy + dy + 0.003f, green);
            }
            else
            {
                float cy = (sy0 + sy1) * 0.5f - 0.01f;
                r.Arc(cx, cy, 0.06f, 0f, 360f, 0.0012f, dim, sx0, sy0, sx1, sy1);
                for (int i = 0; i < 36; i++)
                {
                    float a = i * 10f * Mathf.Deg2Rad, len = i % 3 == 0 ? 0.01f : 0.005f;
                    r.Line(cx + Mathf.Sin(a) * 0.06f, cy + Mathf.Cos(a) * 0.06f, cx + Mathf.Sin(a) * (0.06f - len), cy + Mathf.Cos(a) * (0.06f - len), 0.001f, dim);
                }
                r.Line(cx - 0.04f, cy - 0.03f, cx + 0.01f, cy + 0.02f, 0.0012f, new Color(0.3f, 0.75f, 0.95f));
                r.Line(cx + 0.01f, cy + 0.02f, cx + 0.05f, cy + 0.05f, 0.0012f, new Color(0.3f, 0.75f, 0.95f));
                r.Line(cx, cy - 0.008f, cx, cy + 0.008f, 0.0016f, green);
                r.Line(cx - 0.008f, cy, cx + 0.008f, cy, 0.0016f, green);
            }
            // Üst satırda "yazı" şeritleri.
            for (int i = 0; i < 4; i++) r.Rect(sx0 + 0.008f + i * 0.04f, sy1 - 0.012f, sx0 + 0.03f + i * 0.04f, sy1 - 0.007f, dim);
        }

        private static void PropPanel(Raster r, Layout l)
        {
            // Ek motor göstergeleri (sabit ibreli), anahtarlar, etiketler.
            foreach (float s in new[] { -1f, 1f })
            {
                foreach (float y in new[] { -0.225f, -0.315f })
                {
                    float x = s * 0.205f;
                    r.Circle(x, y, 0.029f, new Color(0.18f, 0.18f, 0.17f));
                    r.Circle(x, y, 0.025f, new Color(0.03f, 0.03f, 0.03f));
                    r.Ticks(x, y, 0.023f, 0.005f, 0.0012f, 9, -120f, 120f, new Color(0.9f, 0.9f, 0.86f));
                    r.Arc(x, y, 0.021f, 20f, 70f, 0.002f, new Color(0.2f, 0.7f, 0.25f));
                    float a = (y > -0.25f ? 35f : -20f) * Mathf.Deg2Rad * s;
                    r.Line(x, y, x + Mathf.Sin(a) * 0.019f, y + Mathf.Cos(a) * 0.019f, 0.0016f, new Color(0.95f, 0.95f, 0.9f));
                    r.Circle(x, y, 0.003f, new Color(0.2f, 0.2f, 0.2f));
                }
                for (int i = 0; i < 4; i++)
                {
                    float x = s * (0.15f + i * 0.04f), y = -0.39f;
                    r.Circle(x, y, 0.006f, new Color(0.15f, 0.15f, 0.15f));
                    r.Line(x, y, x, y + 0.013f, 0.0028f, new Color(0.7f, 0.7f, 0.68f));
                    r.Rect(x - 0.012f, y - 0.018f, x + 0.012f, y - 0.014f, new Color(0.8f, 0.78f, 0.7f));
                }
            }
            r.RoundRect(-0.05f, -0.4f, 0.05f, -0.37f, 0.003f, new Color(0.72f, 0.68f, 0.58f)); // pusula sapma kartı
        }

        /// <summary>Gösterge yüzü: çerçeve, siyah kadran, beyaz çentikler, renkli aralıklar.</summary>
        private static void GaugeFace(Raster r, GaugeSpec g, bool jet)
        {
            float x = g.Center.x, y = g.Center.y, rad = g.Radius;
            r.Circle(x, y, rad * 1.16f, jet ? new Color(0.08f, 0.085f, 0.09f) : new Color(0.2f, 0.2f, 0.19f));
            r.Circle(x, y, rad * 1.02f, new Color(0.025f, 0.025f, 0.025f));
            var white = new Color(0.92f, 0.92f, 0.88f);
            switch (g.Kind)
            {
                case GaugeKind.Airspeed:
                    r.Ticks(x, y, rad * 0.95f, rad * 0.22f, rad * 0.05f, 15, g.MinAngle, g.MaxAngle, white);
                    r.Ticks(x, y, rad * 0.95f, rad * 0.12f, rad * 0.035f, 29, g.MinAngle, g.MaxAngle, white);
                    r.Arc(x, y, rad * 0.8f, Mathf.Lerp(g.MinAngle, g.MaxAngle, 0.2f), Mathf.Lerp(g.MinAngle, g.MaxAngle, 0.7f), rad * 0.06f, new Color(0.2f, 0.7f, 0.25f));
                    r.Arc(x, y, rad * 0.8f, Mathf.Lerp(g.MinAngle, g.MaxAngle, 0.7f), Mathf.Lerp(g.MinAngle, g.MaxAngle, 0.88f), rad * 0.06f, new Color(0.85f, 0.75f, 0.15f));
                    r.Ticks(x, y, rad * 0.95f, rad * 0.3f, rad * 0.07f, 1, Mathf.Lerp(g.MinAngle, g.MaxAngle, 0.88f), Mathf.Lerp(g.MinAngle, g.MaxAngle, 0.88f), new Color(0.85f, 0.1f, 0.1f));
                    break;
                case GaugeKind.Altitude:
                    r.Ticks(x, y, rad * 0.95f, rad * 0.22f, rad * 0.05f, 10, 0f, 324f, white);
                    r.Ticks(x, y, rad * 0.95f, rad * 0.1f, rad * 0.03f, 50, 0f, 352.8f, white);
                    r.Rect(x - rad * 0.32f, y - rad * 0.52f, x + rad * 0.32f, y - rad * 0.34f, new Color(0.12f, 0.12f, 0.12f));
                    break;
                case GaugeKind.VerticalSpeed:
                    r.Ticks(x, y, rad * 0.95f, rad * 0.22f, rad * 0.05f, 9, g.MinAngle, g.MaxAngle, white);
                    r.Ticks(x, y, rad * 0.95f, rad * 0.32f, rad * 0.07f, 1, -90f, -90f, white);
                    break;
                case GaugeKind.Throttle:
                    r.Ticks(x, y, rad * 0.95f, rad * 0.22f, rad * 0.05f, 11, g.MinAngle, g.MaxAngle, white);
                    r.Arc(x, y, rad * 0.8f, Mathf.Lerp(g.MinAngle, g.MaxAngle, 0.5f), Mathf.Lerp(g.MinAngle, g.MaxAngle, 0.9f), rad * 0.06f, new Color(0.2f, 0.7f, 0.25f));
                    r.Ticks(x, y, rad * 0.95f, rad * 0.3f, rad * 0.07f, 1, g.MaxAngle, g.MaxAngle, new Color(0.85f, 0.1f, 0.1f));
                    break;
            }
            if (g.Kind != GaugeKind.Attitude && g.Kind != GaugeKind.Heading) r.Circle(x, y, rad * 0.1f, new Color(0.15f, 0.15f, 0.15f));
        }

        /// <summary>Yapay ufuk: üstte gök, altta toprak, beyaz ufuk ve 10°'lik çizgiler (v'de 1° = 0.25/90).</summary>
        private static Texture2D AttitudeTexture()
        {
            var r = new Raster(256, 1024, 1f, 0f, 0f, Color.black);
            float perDegree = 1024f * 0.25f / 90f;
            for (int y = 0; y < 1024; y++)
            {
                bool sky = y >= 512;
                float t = Mathf.Abs(y - 512f) / 512f;
                var c = sky ? Color.Lerp(new Color(0.22f, 0.5f, 0.82f), new Color(0.1f, 0.25f, 0.55f), t) : Color.Lerp(new Color(0.5f, 0.33f, 0.16f), new Color(0.28f, 0.18f, 0.08f), t);
                r.Rect(0f, y, 256f, y + 1f, c);
            }
            r.Rect(0f, 510f, 256f, 514f, Color.white);
            for (int a = -80; a <= 80; a += 10)
            {
                if (a == 0) continue;
                float y = 512f + a * perDegree;
                float half = a % 20 == 0 ? 46f : 26f;
                r.Rect(128f - half, y - 1.2f, 128f + half, y + 1.2f, Color.white);
            }
            return r.Save($"{Folder}/T_Cockpit_Attitude.png");
        }

        /// <summary>Pusula kartı: saat yönünde 5°'lik çentikler, kuzey kırmızı üçgen.</summary>
        private static Texture2D CompassTexture()
        {
            var r = new Raster(256, 256, 1f, 0f, 0f, new Color(0.06f, 0.06f, 0.06f));
            r.Ticks(128f, 128f, 124f, 18f, 3.2f, 36, 0f, 350f, new Color(0.92f, 0.92f, 0.88f));
            r.Ticks(128f, 128f, 124f, 9f, 2f, 72, 0f, 355f, new Color(0.92f, 0.92f, 0.88f));
            r.Triangle(new Vector2(128f, 230f), new Vector2(115f, 202f), new Vector2(141f, 202f), new Color(0.9f, 0.15f, 0.1f), 128f, 128f, 0f);
            foreach (float a in new[] { 90f, 180f, 270f })
                r.Triangle(new Vector2(128f, 230f), new Vector2(120f, 212f), new Vector2(136f, 212f), new Color(0.92f, 0.92f, 0.88f), 128f, 128f, a);
            return r.Save($"{Folder}/T_Cockpit_Compass.png");
        }

        // ---------------- Basit çizim tuvali ----------------

        /// <summary>Kenar yumuşatmalı küçük çizim tuvali; koordinatlar dünya birimi (metre ya da piksel).</summary>
        private sealed class Raster
        {
            private readonly int _w, _h;
            private readonly Color[] _p;
            private readonly float _unit, _x0, _y0;

            /// <param name="unit">Bir pikselin birim karşılığı.</param>
            public Raster(int w, int h, float unit, float x0, float y0, Color background)
            {
                _w = w; _h = h; _unit = unit; _x0 = x0; _y0 = y0;
                _p = Enumerable.Repeat(background, w * h).ToArray();
            }

            private float Px(float x) => (x - _x0) / _unit;
            private float Py(float y) => (y - _y0) / _unit;

            private void Blend(int x, int y, Color c, float a)
            {
                if (x < 0 || y < 0 || x >= _w || y >= _h || a <= 0f) return;
                int i = y * _w + x;
                _p[i] = Color.Lerp(_p[i], new Color(c.r, c.g, c.b, 1f), Mathf.Clamp01(a) * c.a);
            }

            /// <summary>İşaretli uzaklık fonksiyonuyla (birim cinsinden, içi negatif) şekil boyar.</summary>
            private void Shape(float minX, float minY, float maxX, float maxY, Func<Vector2, float> distance, Color c,
                float clipX0 = float.MinValue, float clipY0 = float.MinValue, float clipX1 = float.MaxValue, float clipY1 = float.MaxValue)
            {
                int x0 = Mathf.Max(0, Mathf.FloorToInt(Px(Mathf.Max(minX, clipX0))) - 1), x1 = Mathf.Min(_w - 1, Mathf.CeilToInt(Px(Mathf.Min(maxX, clipX1))) + 1);
                int y0 = Mathf.Max(0, Mathf.FloorToInt(Py(Mathf.Max(minY, clipY0))) - 1), y1 = Mathf.Min(_h - 1, Mathf.CeilToInt(Py(Mathf.Min(maxY, clipY1))) + 1);
                for (int y = y0; y <= y1; y++)
                for (int x = x0; x <= x1; x++)
                {
                    var p = new Vector2(_x0 + (x + 0.5f) * _unit, _y0 + (y + 0.5f) * _unit);
                    if (p.x < clipX0 || p.x > clipX1 || p.y < clipY0 || p.y > clipY1) continue;
                    Blend(x, y, c, 0.5f - distance(p) / _unit);
                }
            }

            public void Rect(float x0, float y0, float x1, float y1, Color c) => RoundRect(x0, y0, x1, y1, 0f, c);

            public void RoundRect(float x0, float y0, float x1, float y1, float radius, Color c)
            {
                var center = new Vector2((x0 + x1) * 0.5f, (y0 + y1) * 0.5f);
                var half = new Vector2((x1 - x0) * 0.5f - radius, (y1 - y0) * 0.5f - radius);
                Shape(x0, y0, x1, y1, p =>
                {
                    var d = new Vector2(Mathf.Abs(p.x - center.x) - half.x, Mathf.Abs(p.y - center.y) - half.y);
                    return Vector2.Max(d, Vector2.zero).magnitude + Mathf.Min(Mathf.Max(d.x, d.y), 0f) - radius;
                }, c);
            }

            public void Circle(float cx, float cy, float radius, Color c) =>
                Shape(cx - radius, cy - radius, cx + radius, cy + radius, p => Vector2.Distance(p, new Vector2(cx, cy)) - radius, c);

            public void Line(float ax, float ay, float bx, float by, float width, Color c,
                float clipX0 = float.MinValue, float clipY0 = float.MinValue, float clipX1 = float.MaxValue, float clipY1 = float.MaxValue)
            {
                var a = new Vector2(ax, ay);
                var b = new Vector2(bx, by);
                float hw = width * 0.5f;
                Shape(Mathf.Min(ax, bx) - hw, Mathf.Min(ay, by) - hw, Mathf.Max(ax, bx) + hw, Mathf.Max(ay, by) + hw, p =>
                {
                    Vector2 ab = b - a;
                    float t = ab.sqrMagnitude > 0f ? Mathf.Clamp01(Vector2.Dot(p - a, ab) / ab.sqrMagnitude) : 0f;
                    return Vector2.Distance(p, a + ab * t) - hw;
                }, c, clipX0, clipY0, clipX1, clipY1);
            }

            /// <summary>Yay: açılar saat yönünde, 0 = yukarı.</summary>
            public void Arc(float cx, float cy, float radius, float fromDeg, float toDeg, float width, Color c,
                float clipX0 = float.MinValue, float clipY0 = float.MinValue, float clipX1 = float.MaxValue, float clipY1 = float.MaxValue)
            {
                float hw = width * 0.5f;
                float from = Mathf.Min(fromDeg, toDeg), to = Mathf.Max(fromDeg, toDeg);
                Shape(cx - radius - hw, cy - radius - hw, cx + radius + hw, cy + radius + hw, p =>
                {
                    float angle = Mathf.Atan2(p.x - cx, p.y - cy) * Mathf.Rad2Deg;
                    if (to - from < 360f)
                    {
                        float rel = Mathf.Repeat(angle - from, 360f);
                        if (rel > to - from) return 1e6f;
                    }
                    return Mathf.Abs(Vector2.Distance(p, new Vector2(cx, cy)) - radius) - hw;
                }, c, clipX0, clipY0, clipX1, clipY1);
            }

            /// <summary>Kadran çentikleri: dış yarıçaptan içe <paramref name="length"/> boyunda, açılar saat yönünde (0 = yukarı).</summary>
            public void Ticks(float cx, float cy, float outer, float length, float width, int count, float fromDeg, float toDeg, Color c)
            {
                for (int i = 0; i < count; i++)
                {
                    float a = (count == 1 ? fromDeg : Mathf.Lerp(fromDeg, toDeg, i / (float)(count - 1))) * Mathf.Deg2Rad;
                    var dir = new Vector2(Mathf.Sin(a), Mathf.Cos(a));
                    Line(cx + dir.x * outer, cy + dir.y * outer, cx + dir.x * (outer - length), cy + dir.y * (outer - length), width, c);
                }
            }

            /// <summary>Üçgen; (cx, cy) çevresinde saat yönünde <paramref name="rotateDeg"/> kadar döndürülür.</summary>
            public void Triangle(Vector2 a, Vector2 b, Vector2 c, Color color, float cx, float cy, float rotateDeg)
            {
                var center = new Vector2(cx, cy);
                float rad = -rotateDeg * Mathf.Deg2Rad;
                Vector2 Rot(Vector2 v)
                {
                    v -= center;
                    return center + new Vector2(v.x * Mathf.Cos(rad) - v.y * Mathf.Sin(rad), v.x * Mathf.Sin(rad) + v.y * Mathf.Cos(rad));
                }
                a = Rot(a); b = Rot(b); c = Rot(c);
                Vector2 ab = b - a, ac = c - a;
                if (ab.x * ac.y - ab.y * ac.x < 0f) (b, c) = (c, b); // saat yönünün tersine: içi her kenarın solunda
                float minX = Mathf.Min(a.x, Mathf.Min(b.x, c.x)), maxX = Mathf.Max(a.x, Mathf.Max(b.x, c.x));
                float minY = Mathf.Min(a.y, Mathf.Min(b.y, c.y)), maxY = Mathf.Max(a.y, Mathf.Max(b.y, c.y));
                Shape(minX, minY, maxX, maxY, p =>
                {
                    float Edge(Vector2 e0, Vector2 e1)
                    {
                        Vector2 e = e1 - e0;
                        Vector2 n = new Vector2(e.y, -e.x).normalized;
                        return Vector2.Dot(p - e0, n);
                    }
                    return Mathf.Max(Edge(a, b), Mathf.Max(Edge(b, c), Edge(c, a)));
                }, color);
            }

            public void Grain(float amount, int seed)
            {
                var random = new System.Random(seed);
                for (int i = 0; i < _p.Length; i++)
                {
                    float d = ((float)random.NextDouble() - 0.5f) * amount;
                    _p[i] = new Color(_p[i].r + d, _p[i].g + d, _p[i].b + d, 1f);
                }
            }

            public Texture2D Save(string path)
            {
                var tex = new Texture2D(_w, _h, TextureFormat.RGBA32, false);
                tex.SetPixels(_p);
                tex.Apply();
                System.IO.File.WriteAllBytes(path, tex.EncodeToPNG());
                Object.DestroyImmediate(tex);
                AssetDatabase.ImportAsset(path);
                var importer = (TextureImporter)AssetImporter.GetAtPath(path);
                importer.wrapMode = TextureWrapMode.Clamp;
                importer.mipmapEnabled = true;
                importer.filterMode = FilterMode.Trilinear;
                importer.anisoLevel = 4;
                importer.alphaSource = TextureImporterAlphaSource.None;
                importer.SetPlatformTextureSettings(new TextureImporterPlatformSettings
                {
                    name = "iPhone", overridden = true, maxTextureSize = 1024, format = TextureImporterFormat.ASTC_4x4,
                });
                importer.SaveAndReimport();
                return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            }
        }
    }

    /// <summary>Küçük mesh kurucu: alt mesh'ler, sarım yönü bakan tarafa göre kendiliğinden.</summary>
    internal sealed class MeshKit
    {
        private readonly List<Vector3> _v = new List<Vector3>();
        private readonly List<Vector3> _n = new List<Vector3>();
        private readonly List<Vector2> _uv = new List<Vector2>();
        private readonly List<List<int>> _tris = new List<List<int>>();

        /// <summary>Kullanılmasa da en az bu kadar alt mesh (malzeme dizisiyle eşleşsin).</summary>
        public void Reserve(int count)
        {
            while (_tris.Count < count) _tris.Add(new List<int>());
        }

        private List<int> Sub(int index)
        {
            while (_tris.Count <= index) _tris.Add(new List<int>());
            return _tris[index];
        }

        /// <summary>Normal = <paramref name="facing"/>; dörtgen o tarafa bakacak şekilde sarılır.</summary>
        public void Quad(int sub, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 facing,
            Vector2? ua = null, Vector2? ub = null, Vector2? uc = null, Vector2? ud = null)
        {
            Vector3 normal = facing.normalized;
            int s = _v.Count;
            _v.Add(a); _v.Add(b); _v.Add(c); _v.Add(d);
            for (int i = 0; i < 4; i++) _n.Add(normal);
            _uv.Add(ua ?? new Vector2(0f, 0f)); _uv.Add(ub ?? new Vector2(1f, 0f)); _uv.Add(uc ?? new Vector2(1f, 1f)); _uv.Add(ud ?? new Vector2(0f, 1f));
            var t = Sub(sub);
            if (Vector3.Dot(Vector3.Cross(b - a, c - a), normal) > 0f)
            {
                t.Add(s); t.Add(s + 1); t.Add(s + 2); t.Add(s); t.Add(s + 2); t.Add(s + 3);
            }
            else
            {
                t.Add(s); t.Add(s + 2); t.Add(s + 1); t.Add(s); t.Add(s + 3); t.Add(s + 2);
            }
        }

        /// <summary>Dörtgen, <paramref name="viewer"/> noktasından görünecek yüzü dışa alır.</summary>
        public void QuadToward(int sub, Vector3 viewer, Vector3 a, Vector3 b, Vector3 c, Vector3 d,
            Vector2? ua = null, Vector2? ub = null, Vector2? uc = null, Vector2? ud = null)
        {
            Vector3 n = Vector3.Cross(b - a, d - a).normalized;
            Vector3 center = (a + b + c + d) * 0.25f;
            if (Vector3.Dot(n, viewer - center) < 0f) n = -n;
            Quad(sub, a, b, c, d, n, ua, ub, uc, ud);
        }

        public void TriangleToward(int sub, Vector3 viewer, Vector3 a, Vector3 b, Vector3 c, Vector2 ua, Vector2 ub, Vector2 uc)
        {
            Vector3 n = Vector3.Cross(b - a, c - a).normalized;
            if (Vector3.Dot(n, viewer - (a + b + c) / 3f) < 0f) n = -n;
            int s = _v.Count;
            _v.Add(a); _v.Add(b); _v.Add(c);
            _n.Add(n); _n.Add(n); _n.Add(n);
            _uv.Add(ua); _uv.Add(ub); _uv.Add(uc);
            var t = Sub(sub);
            if (Vector3.Dot(Vector3.Cross(b - a, c - a), n) > 0f) { t.Add(s); t.Add(s + 1); t.Add(s + 2); }
            else { t.Add(s); t.Add(s + 2); t.Add(s + 1); }
        }

        /// <summary>Döndürülmüş kutu (altı yüz, dışa bakar).</summary>
        public void Box(int sub, Vector3 center, Vector3 size, Quaternion rotation)
        {
            Vector3 h = size * 0.5f;
            Vector3 P(float x, float y, float z) => center + rotation * new Vector3(x * h.x, y * h.y, z * h.z);
            var faces = new[]
            {
                (Vector3.right, P(1, -1, -1), P(1, -1, 1), P(1, 1, 1), P(1, 1, -1)),
                (Vector3.left, P(-1, -1, 1), P(-1, -1, -1), P(-1, 1, -1), P(-1, 1, 1)),
                (Vector3.up, P(-1, 1, -1), P(1, 1, -1), P(1, 1, 1), P(-1, 1, 1)),
                (Vector3.down, P(-1, -1, 1), P(1, -1, 1), P(1, -1, -1), P(-1, -1, -1)),
                (Vector3.forward, P(1, -1, 1), P(-1, -1, 1), P(-1, 1, 1), P(1, 1, 1)),
                (Vector3.back, P(-1, -1, -1), P(1, -1, -1), P(1, 1, -1), P(-1, 1, -1)),
            };
            foreach (var (n, a, b, c, d) in faces) Quad(sub, a, b, c, d, rotation * n);
        }

        /// <summary>a'dan b'ye dikdörtgen kesitli kiriş; <paramref name="depthAxis"/> kesitin derinlik yönü.</summary>
        public void Beam(int sub, Vector3 a, Vector3 b, float width, float depth, Vector3 depthAxis)
        {
            Vector3 dir = (b - a).normalized;
            Vector3 d = Vector3.ProjectOnPlane(depthAxis, dir).normalized;
            if (d.sqrMagnitude < 1e-6f) d = Vector3.ProjectOnPlane(Vector3.up, dir).normalized;
            Vector3 w = Vector3.Cross(dir, d).normalized;
            Vector3 hw = w * (width * 0.5f), hd = d * (depth * 0.5f);
            var corners = new[] { hw + hd, hw - hd, -hw - hd, -hw + hd };
            for (int i = 0; i < 4; i++)
            {
                Vector3 o0 = corners[i], o1 = corners[(i + 1) % 4];
                Quad(sub, a + o0, b + o0, b + o1, a + o1, (o0 + o1).normalized);
            }
        }

        public Mesh ToMesh(string name)
        {
            var mesh = new Mesh { name = name };
            mesh.SetVertices(_v);
            mesh.SetNormals(_n);
            mesh.SetUVs(0, _uv);
            mesh.subMeshCount = Mathf.Max(1, _tris.Count);
            for (int i = 0; i < _tris.Count; i++) mesh.SetTriangles(_tris[i], i);
            mesh.RecalculateBounds();
            mesh.RecalculateTangents();
            return mesh;
        }
    }
}
