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
        public const string PrefabPath = "Assets/_Game/Art/Aircraft/_Placeholder/PlaceholderPlane.prefab";

        [MenuItem("Tools/UcakOyunu/2. Yer Tutucu Uçak Prefabı")]
        public static GameObject Build()
        {
            AircraftDataSetup.EnsureFolder("Assets/_Game/Art/Aircraft/_Placeholder");

            var body = EditorAssetUtil.LitMaterial("M_Placeholder_Body", new Color(0.95f, 0.62f, 0.12f), 0.55f, 0.1f);
            var accent = EditorAssetUtil.LitMaterial("M_Placeholder_Accent", new Color(0.12f, 0.16f, 0.22f), 0.45f, 0.2f);
            var glass = EditorAssetUtil.LitMaterial("M_Placeholder_Glass", new Color(0.15f, 0.3f, 0.45f), 0.95f, 0.6f);
            var prop = EditorAssetUtil.LitMaterial("M_Placeholder_Prop", new Color(0.08f, 0.08f, 0.09f), 0.3f, 0.3f);
            var trailMat = EditorAssetUtil.TrailMaterial();

            var root = new GameObject("PlaceholderPlane");
            var t = root.transform;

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

            // Görsel bileşen ve bağlantılar
            var visuals = root.AddComponent<AircraftVisuals>();
            var so = new SerializedObject(visuals);
            var props = so.FindProperty("propellers");
            props.arraySize = 1;
            props.GetArrayElementAtIndex(0).objectReferenceValue = propeller;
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
            so.ApplyModifiedPropertiesWithoutUndo();

            var prefab = PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
            Object.DestroyImmediate(root);
            Debug.Log($"[UcakOyunu] Yer tutucu uçak: {PrefabPath}");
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

        private static TrailRenderer Trail(Transform parent, string name, Vector3 pos, Material mat)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            var trail = go.AddComponent<TrailRenderer>();
            trail.sharedMaterial = mat;
            trail.time = 0.45f;
            trail.minVertexDistance = 0.5f;
            trail.widthCurve = new AnimationCurve(new Keyframe(0f, 0.35f), new Keyframe(1f, 0f));
            var gradient = new Gradient();
            gradient.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0.65f, 0f), new GradientAlphaKey(0f, 1f) });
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
