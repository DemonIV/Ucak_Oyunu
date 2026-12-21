using UcakOyunu.Flight;
using UnityEditor;
using UnityEngine;

namespace UcakOyunu.EditorTools
{
    /// <summary>
    /// Gerçek modeller gelene kadar kullanılacak, primitiflerden yapılmış yer tutucu uçak.
    /// Pervane, kanatçıklar, irtifa ve istikamet dümeni ayrı parçalardır → AircraftVisuals hattını test eder.
    /// Burun +Z yönünde, 1 birim = 1 m (gerçek modeller için de aynı kural).
    /// </summary>
    public static class PlaceholderPlaneBuilder
    {
        public const string Folder = "Assets/_Game/Art/Aircraft/_Placeholder";
        public const string PrefabPath = Folder + "/PlaceholderPlane.prefab";

        private readonly struct Variant
        {
            public readonly string Id;
            public readonly Color Body, Accent;
            public readonly bool Jet;
            public readonly float Length;

            public Variant(string id, Color body, Color accent, bool jet, float length = 1f)
            {
                Id = id; Body = body; Accent = accent; Jet = jet; Length = length;
            }
        }

        // Gerçek modeller gelene kadar her uçağı ayırt etmek için renk + pervane/jet farkı.
        private static readonly Variant[] Variants =
        {
            new Variant("serce", new Color(0.95f, 0.62f, 0.12f), new Color(0.12f, 0.16f, 0.22f), false),
            new Variant("dogan", new Color(0.42f, 0.5f, 0.25f), new Color(0.85f, 0.8f, 0.6f), false),
            new Variant("kartal", new Color(0.18f, 0.28f, 0.48f), new Color(0.9f, 0.9f, 0.92f), false, 1.1f),
            new Variant("simsek", new Color(0.75f, 0.77f, 0.8f), new Color(0.75f, 0.12f, 0.12f), true, 1.1f),
            new Variant("atmaca", new Color(0.78f, 0.66f, 0.45f), new Color(0.35f, 0.3f, 0.22f), true, 1.15f),
            new Variant("yildirim", new Color(0.45f, 0.52f, 0.6f), new Color(0.15f, 0.18f, 0.22f), true, 1.2f),
            new Variant("hayalet", new Color(0.16f, 0.17f, 0.19f), new Color(0.55f, 0.3f, 0.85f), true, 1.25f),
            new Variant("anka", new Color(0.93f, 0.93f, 0.95f), new Color(0.85f, 0.65f, 0.2f), true, 1.3f),
        };

        [MenuItem("Tools/UcakOyunu/2. Yer Tutucu Uçak Prefabı")]
        public static GameObject Build()
        {
            var prefab = BuildVariant(Variants[0], "PlaceholderPlane", "M_Placeholder");
            BuildAllVariants();
            return prefab;
        }

        /// <summary>Her uçak için renkli yer tutucu üretir ve model prefabı boş (ya da yer tutucu) olan uçaklara atar.</summary>
        public static void BuildAllVariants()
        {
            var aircraft = AircraftDataSetup.LoadAllAircraft();
            foreach (var variant in Variants)
            {
                var prefab = BuildVariant(variant, $"Placeholder_{variant.Id}", $"M_Placeholder_{variant.Id}");
                foreach (var data in aircraft)
                {
                    if (data.id != variant.Id) continue;
                    string current = data.modelPrefab != null ? AssetDatabase.GetAssetPath(data.modelPrefab) : null;
                    if (current != null && !current.StartsWith(Folder)) continue; // gerçek model atanmış: dokunma
                    data.modelPrefab = prefab;
                    EditorUtility.SetDirty(data);
                }
            }
            AssetDatabase.SaveAssets();
        }

        private static GameObject BuildVariant(Variant v, string prefabName, string materialPrefix)
        {
            AircraftDataSetup.EnsureFolder(Folder);

            var body = EditorAssetUtil.LitMaterial($"{materialPrefix}_Body", v.Body, 0.55f, 0.1f);
            var accent = EditorAssetUtil.LitMaterial($"{materialPrefix}_Accent", v.Accent, 0.45f, 0.2f);
            var glass = EditorAssetUtil.LitMaterial("M_Placeholder_Glass", new Color(0.15f, 0.3f, 0.45f), 0.95f, 0.6f);
            var prop = EditorAssetUtil.LitMaterial("M_Placeholder_Prop", new Color(0.08f, 0.08f, 0.09f), 0.3f, 0.3f);
            var nozzle = EditorAssetUtil.LitMaterial("M_Placeholder_Nozzle", new Color(0.1f, 0.1f, 0.11f), 0.4f, 0.6f,
                new Color(1f, 0.45f, 0.1f) * 0.6f);
            var trailMat = EditorAssetUtil.TrailMaterial();

            var root = new GameObject(prefabName);
            var t = root.transform;
            if (v.Jet) return BuildJet(root, v, body, accent, glass, nozzle, trailMat);

            // Gövde (kapsül Y ekseninde; Z'ye yatır)
            EditorAssetUtil.VisualPrimitive(PrimitiveType.Capsule, "Fuselage", t, new Vector3(0f, 0f, 0f),
                new Vector3(1.4f, 4.2f, 1.4f), body, new Vector3(90f, 0f, 0f));
            EditorAssetUtil.VisualPrimitive(PrimitiveType.Sphere, "Canopy", t, new Vector3(0f, 0.6f, 1.0f),
                new Vector3(0.9f, 0.75f, 1.9f), glass);
            EditorAssetUtil.VisualPrimitive(PrimitiveType.Cylinder, "NoseRing", t, new Vector3(0f, 0f, 3.6f),
                new Vector3(1.25f, 0.18f, 1.25f), accent, new Vector3(90f, 0f, 0f));

            // Kanatlar + şerit
            EditorAssetUtil.VisualPrimitive(PrimitiveType.Cube, "Wing", t, new Vector3(0f, -0.2f, 0.4f),
                new Vector3(9.5f, 0.16f, 1.7f), body);
            EditorAssetUtil.VisualPrimitive(PrimitiveType.Cube, "WingStripe_L", t, new Vector3(-3.9f, -0.11f, 0.4f),
                new Vector3(0.6f, 0.17f, 1.72f), accent);
            EditorAssetUtil.VisualPrimitive(PrimitiveType.Cube, "WingStripe_R", t, new Vector3(3.9f, -0.11f, 0.4f),
                new Vector3(0.6f, 0.17f, 1.72f), accent);

            var aileronL = Hinge(t, "Aileron_L", new Vector3(-3.2f, -0.2f, -0.45f), new Vector3(2.4f, 0.12f, 0.5f), accent);
            var aileronR = Hinge(t, "Aileron_R", new Vector3(3.2f, -0.2f, -0.45f), new Vector3(2.4f, 0.12f, 0.5f), accent);

            // Kuyruk
            EditorAssetUtil.VisualPrimitive(PrimitiveType.Cube, "Stabilizer", t, new Vector3(0f, 0.15f, -3.6f),
                new Vector3(3.8f, 0.12f, 1.0f), body);
            var elevator = Hinge(t, "Elevator", new Vector3(0f, 0.15f, -4.1f), new Vector3(3.6f, 0.1f, 0.5f), accent);
            EditorAssetUtil.VisualPrimitive(PrimitiveType.Cube, "Fin", t, new Vector3(0f, 0.95f, -3.6f),
                new Vector3(0.14f, 1.6f, 1.1f), body);
            var rudder = Hinge(t, "Rudder", new Vector3(0f, 0.95f, -4.15f), new Vector3(0.12f, 1.45f, 0.5f), accent);

            // Pervane
            EditorAssetUtil.VisualPrimitive(PrimitiveType.Sphere, "Spinner", t, new Vector3(0f, 0f, 4.05f),
                new Vector3(0.55f, 0.55f, 0.8f), accent);
            var propeller = new GameObject("Propeller").transform;
            propeller.SetParent(t, false);
            propeller.localPosition = new Vector3(0f, 0f, 4.25f);
            EditorAssetUtil.VisualPrimitive(PrimitiveType.Cube, "Blade_A", propeller, Vector3.zero,
                new Vector3(0.22f, 3.0f, 0.06f), prop, new Vector3(0f, 0f, 0f));
            EditorAssetUtil.VisualPrimitive(PrimitiveType.Cube, "Blade_B", propeller, Vector3.zero,
                new Vector3(0.22f, 3.0f, 0.06f), prop, new Vector3(0f, 0f, 90f));

            // Kanat ucu izleri
            var trailL = Trail(t, "Trail_L", new Vector3(-4.75f, -0.2f, 0.2f), trailMat);
            var trailR = Trail(t, "Trail_R", new Vector3(4.75f, -0.2f, 0.2f), trailMat);

            return Finish(root, new[] { propeller }, aileronL, aileronR, elevator, rudder, trailL, trailR,
                System.Array.Empty<AfterburnerFlame>());
        }

        /// <summary>Jet: pervane yok, ok kanat, egzoz lülesi, daha uzun gövde.</summary>
        private static GameObject BuildJet(GameObject root, Variant v, Material body, Material accent, Material glass,
            Material nozzleMat, Material trailMat)
        {
            var t = root.transform;
            float l = v.Length;

            EditorAssetUtil.VisualPrimitive(PrimitiveType.Capsule, "Fuselage", t, new Vector3(0f, 0f, 0f),
                new Vector3(1.3f, 4.6f * l, 1.3f), body, new Vector3(90f, 0f, 0f));
            EditorAssetUtil.VisualPrimitive(PrimitiveType.Sphere, "Canopy", t, new Vector3(0f, 0.55f, 2.2f * l),
                new Vector3(0.8f, 0.7f, 2.2f), glass);
            EditorAssetUtil.VisualPrimitive(PrimitiveType.Sphere, "Nose", t, new Vector3(0f, -0.05f, 4.3f * l),
                new Vector3(0.7f, 0.7f, 1.8f), accent);

            // Ok kanatlar: iki yarım kanat geriye açılı
            EditorAssetUtil.VisualPrimitive(PrimitiveType.Cube, "Wing_L", t, new Vector3(-2.3f, -0.2f, -0.6f),
                new Vector3(4.2f, 0.14f, 2.2f), body, new Vector3(0f, -28f, 0f));
            EditorAssetUtil.VisualPrimitive(PrimitiveType.Cube, "Wing_R", t, new Vector3(2.3f, -0.2f, -0.6f),
                new Vector3(4.2f, 0.14f, 2.2f), body, new Vector3(0f, 28f, 0f));
            EditorAssetUtil.VisualPrimitive(PrimitiveType.Cube, "WingTip_L", t, new Vector3(-4.15f, -0.18f, -1.75f),
                new Vector3(0.5f, 0.16f, 1.2f), accent);
            EditorAssetUtil.VisualPrimitive(PrimitiveType.Cube, "WingTip_R", t, new Vector3(4.15f, -0.18f, -1.75f),
                new Vector3(0.5f, 0.16f, 1.2f), accent);

            var aileronL = Hinge(t, "Aileron_L", new Vector3(-3.1f, -0.2f, -1.95f), new Vector3(1.8f, 0.1f, 0.45f), accent);
            var aileronR = Hinge(t, "Aileron_R", new Vector3(3.1f, -0.2f, -1.95f), new Vector3(1.8f, 0.1f, 0.45f), accent);

            // Kuyruk
            EditorAssetUtil.VisualPrimitive(PrimitiveType.Cube, "Stabilizer", t, new Vector3(0f, 0.05f, -4.0f * l),
                new Vector3(3.6f, 0.1f, 1.2f), body, new Vector3(0f, 0f, 0f));
            var elevator = Hinge(t, "Elevator", new Vector3(0f, 0.05f, -4.6f * l), new Vector3(3.4f, 0.08f, 0.5f), accent);
            EditorAssetUtil.VisualPrimitive(PrimitiveType.Cube, "Fin", t, new Vector3(0f, 1.1f, -3.7f * l),
                new Vector3(0.14f, 2.0f, 1.6f), body, new Vector3(-20f, 0f, 0f));
            var rudder = Hinge(t, "Rudder", new Vector3(0f, 1.15f, -4.45f * l), new Vector3(0.12f, 1.6f, 0.5f), accent);

            // Egzoz
            EditorAssetUtil.VisualPrimitive(PrimitiveType.Cylinder, "Nozzle", t, new Vector3(0f, 0f, -4.75f * l),
                new Vector3(0.95f, 0.35f, 0.95f), nozzleMat, new Vector3(90f, 0f, 0f));

            // Lüle silindiri 0.7 m boyunda, çapı 0.95: alev çıkış ağzından başlar.
            var flame = AfterburnerFlameBuilder.Add(t, "Flame_0", new Vector3(0f, 0f, -4.75f * l - 0.36f), 0.36f);

            var trailL = Trail(t, "Trail_L", new Vector3(-4.3f, -0.18f, -2.2f), trailMat);
            var trailR = Trail(t, "Trail_R", new Vector3(4.3f, -0.18f, -2.2f), trailMat);

            return Finish(root, System.Array.Empty<Transform>(), aileronL, aileronR, elevator, rudder, trailL, trailR, new[] { flame });
        }

        private static GameObject Finish(GameObject root, Transform[] propellers, Transform aileronL, Transform aileronR,
            Transform elevator, Transform rudder, TrailRenderer trailL, TrailRenderer trailR, AfterburnerFlame[] flames)
        {
            var visuals = root.AddComponent<AircraftVisuals>();
            var so = new SerializedObject(visuals);
            var props = so.FindProperty("propellers");
            props.arraySize = propellers.Length;
            for (int i = 0; i < propellers.Length; i++) props.GetArrayElementAtIndex(i).objectReferenceValue = propellers[i];
            so.FindProperty("propellerLocalAxis").vector3Value = Vector3.forward;

            var surfaces = so.FindProperty("surfaces");
            surfaces.arraySize = 4;
            SetSurface(surfaces.GetArrayElementAtIndex(0), aileronL, ControlSurfaceType.AileronLeft, Vector3.right, 22f);
            SetSurface(surfaces.GetArrayElementAtIndex(1), aileronR, ControlSurfaceType.AileronRight, Vector3.right, 22f);
            SetSurface(surfaces.GetArrayElementAtIndex(2), elevator, ControlSurfaceType.Elevator, Vector3.right, 25f);
            SetSurface(surfaces.GetArrayElementAtIndex(3), rudder, ControlSurfaceType.Rudder, Vector3.up, 25f);

            var trails = so.FindProperty("wingtipTrails");
            trails.arraySize = 2;
            trails.GetArrayElementAtIndex(0).objectReferenceValue = trailL;
            trails.GetArrayElementAtIndex(1).objectReferenceValue = trailR;
            var flameProp = so.FindProperty("flames");
            flameProp.arraySize = flames.Length;
            for (int i = 0; i < flames.Length; i++) flameProp.GetArrayElementAtIndex(i).objectReferenceValue = flames[i];

            VfxBuilder.AddEngineEffects(root.transform, System.Array.ConvertAll(flames, f => f.transform), propellers,
                new[] { trailL.transform, trailR.transform });

            var canopy = root.transform.Find("Canopy").GetComponent<Renderer>();
            var kind = propellers.Length > 0 ? CockpitBuilder.Kind.Prop : CockpitBuilder.Kind.Jet;
            var (cockpit, eye) = CockpitBuilder.Attach(root.transform, kind,
                CockpitBuilder.EyeFromCanopy(root.transform, new[] { canopy }, new Vector3(0f, 0.12f, 0f))); // gövde kapsülünün üstünden bak
            so.FindProperty("cockpitEye").objectReferenceValue = eye;
            so.FindProperty("cockpit").objectReferenceValue = cockpit;
            var hide = so.FindProperty("hideInCockpit");
            hide.arraySize = 1;
            hide.GetArrayElementAtIndex(0).objectReferenceValue = canopy;
            so.ApplyModifiedPropertiesWithoutUndo();

            string path = $"{Folder}/{root.name}.prefab";
            var prefab = PrefabUtility.SaveAsPrefabAsset(root, path);
            Object.DestroyImmediate(root);
            return prefab;
        }

        /// <summary>Menteşe noktasında pivot; parça pivotun arkasına uzanır.</summary>
        private static Transform Hinge(Transform parent, string name, Vector3 hingePos, Vector3 size, Material mat)
        {
            var pivot = new GameObject(name).transform;
            pivot.SetParent(parent, false);
            pivot.localPosition = hingePos;
            EditorAssetUtil.VisualPrimitive(PrimitiveType.Cube, name + "_Mesh", pivot,
                new Vector3(0f, 0f, -size.z * 0.5f), size, mat);
            return pivot;
        }

        internal static TrailRenderer Trail(Transform parent, string name, Vector3 pos, Material mat)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            var trail = go.AddComponent<TrailRenderer>();
            trail.sharedMaterial = mat;
            trail.time = 0.45f;
            trail.minVertexDistance = 0.5f;
            trail.widthCurve = new AnimationCurve(new Keyframe(0f, 0.16f), new Keyframe(1f, 0f));
            var gradient = new Gradient();
            gradient.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0.45f, 0f), new GradientAlphaKey(0f, 1f) });
            trail.colorGradient = gradient;
            trail.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            trail.receiveShadows = false;
            trail.emitting = false;
            return trail;
        }

        private static void SetSurface(SerializedProperty element, Transform transform, ControlSurfaceType type,
            Vector3 axis, float maxAngle)
        {
            element.FindPropertyRelative("transform").objectReferenceValue = transform;
            element.FindPropertyRelative("type").enumValueIndex = (int)type;
            element.FindPropertyRelative("localAxis").vector3Value = axis;
            element.FindPropertyRelative("maxAngle").floatValue = maxAngle;
        }
    }
}
