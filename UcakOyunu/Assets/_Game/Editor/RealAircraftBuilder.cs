using System.Collections.Generic;
using System.Linq;
using UcakOyunu.Data;
using UcakOyunu.Flight;
using UnityEditor;
using UnityEngine;

namespace UcakOyunu.EditorTools
{
    /// <summary>
    /// Gerçek uçak modelleri: art-source/blender/prepare_aircraft.py'nin ürettiği FBX + dokulardan oyun prefabı kurar
    /// (malzemeler, iOS doku sıkıştırması, LOD, hareketli kontrol yüzeyleri, pervane ya da afterburner alevleri, kanat ucu
    /// izleri, AircraftVisuals) ve AircraftData'ya bağlar.
    /// FBX yoksa o uçak yer tutucuyla kalır; listeden çıkarılan uçak yer tutucusuna geri döner. Yeni model: Blender betiğine + aşağıdaki listeye bir satır.
    /// </summary>
    public static class RealAircraftBuilder
    {
        public const string Root = "Assets/_Game/Art/Aircraft";

        public sealed class Spec
        {
            public string Id;                 // AircraftData.id
            public string Folder;             // Art/Aircraft/<Folder>/<Folder>.fbx
            public float Metallic = 0.3f;     // metal haritası yoksa
            public float Smoothness = 0.45f;  // metal haritası yoksa (varsa haritanın alfası × 1)
            public Color Glass = new Color(0.04f, 0.07f, 0.11f);
            public string Credit;             // CC BY: eser, yazar, link, lisans, değişiklik
            public int Blades;                // pervane başına pala (dönme diskindeki iz sayısı)
            public (float from, Color color)[] BladeBands = { (0f, new Color(0.05f, 0.05f, 0.055f)) }; // içten dışa pala renkleri
            public Vector3 EyeOffset;         // kanopiden hesaplanan göz noktasına düzeltme (m)
            public Vector3? Eye;              // camı ayrı parça olmayan model: göz noktası doğrudan (m)
        }

        // CC0 kredi zorunlu kılmaz; yine de yazarı anıyoruz. Gerçek uçak adı oyunda geçmez (tam kayıt: ThirdParty/LICENSES.md).
        private static string Cc0(string sketchfabId) =>
            $"3B model: mgg8 (sketchfab.com/mgg8, airmuseums.co.uk) · sketchfab.com/3d-models/{sketchfabId} · " +
            "CC0 1.0 (creativecommons.org/publicdomain/zero/1.0/) · Değiştirildi: işaretler ve iniş takımı silindi, " +
            "hareketli parçalar ayrıldı, poligon azaltıldı, dokular birleştirildi.";

        public static readonly Spec[] Specs =
        {
            new Spec
            {
                Id = "serce", Folder = "Serce", Credit = Cc0("b004b67d481a460ca86ad13132e8b22f"), Blades = 5,
                EyeOffset = new Vector3(0f, 0.12f, -0.1f), // ön koltuk yüksek: ön cam çerçevesi siperliğin altında kalsın
            },
            new Spec
            {
                Id = "dogan", Folder = "Dogan", Credit = Cc0("c6ff47dfb3b245c69edf68850a95133d"), Blades = 4,
                BladeBands = new[] { (0f, new Color(0.04f, 0.04f, 0.045f)), (0.92f, new Color(0.85f, 0.6f, 0.06f)) },
            },
            new Spec
            {
                Id = "kartal", Folder = "Kartal", Credit = Cc0("d2f92fa0bc004cbba8d4733b29014588"), Blades = 4,
                Eye = new Vector3(0f, 0.3f, 4.75f), // pencereler dokuda: uçuş güvertesi, burnun 1,5 m gerisi
                BladeBands = new[]
                {
                    (0f, new Color(0.16f, 0.17f, 0.2f)), (0.52f, new Color(0.62f, 0.63f, 0.62f)), (0.85f, new Color(0.7f, 0.08f, 0.05f)),
                    (0.9f, new Color(0.75f, 0.75f, 0.74f)), (0.95f, new Color(0.7f, 0.08f, 0.05f)),
                },
            },
            new Spec
            {
                Id = "yildirim", Folder = "Yildirim",
                Credit = "\"F 16 C\" — Uxman (sketchfab.com/Usman1684) · sketchfab.com/3d-models/f-16-c-1a4a3013741e4fa5a70f5548958c21f0 · " +
                         "CC BY 4.0 (creativecommons.org/licenses/by/4.0) · Değiştirildi: ölçek ve yön ayarlandı, kontrol yüzeyleri ayrıldı, dokular dönüştürüldü.",
            },
            new Spec
            {
                Id = "simsek", Folder = "Simsek", Smoothness = 0.35f,
                Eye = new Vector3(0f, -0.05f, 2.65f), // kanopi dokuda boyalı (ayrı cam yok): kanopi tepesinin 0,18 m altı
                Credit = "\"Low-Poly Fighter Jet\" — reizergideon (sketchfab.com/reizergideon) · sketchfab.com/3d-models/low-poly-fighter-jet-95f90eff9a6542bda178f3fca0be6950 · " +
                         "CC BY 4.0 (creativecommons.org/licenses/by/4.0) · Değiştirildi: ölçek ve yön ayarlandı, seyir ışıkları çıkarıldı, stabilizeler ve dikey kuyruklar hareketli parça olarak ayrıldı, yeni UV ile yeniden boyandı.",
            },
            new Spec
            {
                Id = "atmaca", Folder = "Atmaca", Metallic = 0.2f, Smoothness = 0.45f,
                Credit = "\"MIG-21 Fishbed - cold war era fighter - free\" — NETRUNNER_pl (sketchfab.com/NETRUNNER_pl) · sketchfab.com/3d-models/mig-21-fishbed-cold-war-era-fighter-free-18927e007c3b47ed9e676f88b4adb578 · " +
                         "CC BY 4.0 (creativecommons.org/licenses/by/4.0) · Değiştirildi: tek uçak ve boya seçildi, pilot, silahlar ve bort numaraları çıkarıldı, yatış düzeltildi, kontrol yüzeyleri ayrıldı, dokular birleştirildi.",
            },
            new Spec { Id = "hayalet", Folder = "Hayalet", Credit = Cc0("5650572af6c14dc09e1fd77d98724a1a") },
            new Spec { Id = "anka", Folder = "Anka", Credit = Cc0("3b5c6ecdbc54480384411551457217a6") },
        };

        private enum TexKind { Color, Normal, Data }

        [MenuItem("Tools/UcakOyunu/3. Gerçek Uçak Modelleri")]
        public static void BuildAll()
        {
            var aircraft = AircraftDataSetup.LoadAllAircraft();
            foreach (var data in aircraft)
            {
                if (Specs.Any(s => s.Id == data.id) || string.IsNullOrEmpty(data.modelCredit)) continue;
                data.modelPrefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{PlaceholderPlaneBuilder.Folder}/Placeholder_{data.id}.prefab");
                data.modelCredit = "";
                EditorUtility.SetDirty(data);
                Debug.Log($"[UcakOyunu] {data.id}: gerçek model listeden çıkarılmış, yer tutucuya dönüldü.");
            }
            foreach (var spec in Specs)
            {
                string fbx = $"{Root}/{spec.Folder}/{spec.Folder}.fbx";
                var data = aircraft.FirstOrDefault(a => a.id == spec.Id);
                if (AssetDatabase.LoadAssetAtPath<GameObject>(fbx) == null || data == null)
                {
                    Debug.LogWarning($"[UcakOyunu] {spec.Folder}: FBX ya da '{spec.Id}' verisi yok, yer tutucu kalıyor ({fbx}).");
                    continue;
                }

                data.modelPrefab = Build(spec, fbx);
                data.modelCredit = spec.Credit;
                EditorUtility.SetDirty(data);
            }
            AssetDatabase.SaveAssets();
        }

        private static GameObject Build(Spec spec, string fbxPath)
        {
            string dir = $"{Root}/{spec.Folder}";
            ConfigureModel(fbxPath);
            var baseMap = ImportTexture($"{dir}/T_{spec.Folder}_Base.png", TexKind.Color);
            var normalMap = ImportTexture($"{dir}/T_{spec.Folder}_Normal.png", TexKind.Normal);
            var metalMap = ImportTexture($"{dir}/T_{spec.Folder}_MetalSmooth.png", TexKind.Data);

            var body = GetOrCreateMaterial($"{dir}/M_{spec.Folder}_Body.mat");
            body.SetTexture("_BaseMap", baseMap);
            body.SetColor("_BaseColor", Color.white);
            SetMap(body, "_BumpMap", normalMap, "_NORMALMAP");
            SetMap(body, "_MetallicGlossMap", metalMap, "_METALLICSPECGLOSSMAP");
            body.SetFloat("_Metallic", spec.Metallic);
            body.SetFloat("_Smoothness", metalMap != null ? 1f : spec.Smoothness);
            EditorUtility.SetDirty(body);

            // Kokpit içi silindi: koyu, yansıtıcı, opak cam (mobilde saydamlık maliyeti yok).
            var glass = GetOrCreateMaterial($"{dir}/M_{spec.Folder}_Glass.mat");
            glass.SetTexture("_BaseMap", null);
            glass.SetColor("_BaseColor", spec.Glass);
            glass.SetFloat("_Metallic", 0.55f);
            glass.SetFloat("_Smoothness", 0.93f);
            EditorUtility.SetDirty(glass);

            var root = new GameObject(spec.Folder);
            var model = (GameObject)Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(fbxPath), root.transform);
            model.name = "Model";
            model.transform.localPosition = Vector3.zero;
            model.transform.localRotation = Quaternion.identity;
            model.transform.localScale = Vector3.one;
            foreach (var mf in model.GetComponentsInChildren<MeshFilter>())
                mf.GetComponent<MeshRenderer>().sharedMaterial = mf.name.StartsWith("Glass") ? glass : body;

            var points = BodyPoints(root.transform, model);
            var bounds = ComputeBounds(points);
            Vector3 left = points.OrderBy(p => p.x).First();
            Vector3 right = points.OrderBy(p => -p.x).First();
            var withTail = BodyPoints(root.transform, model, withSurfaces: true); // stabilizeler gövdeden ayrı parça
            if (EndWidth(withTail, ComputeBounds(withTail), +1) > EndWidth(withTail, ComputeBounds(withTail), -1))
                Debug.LogWarning($"[UcakOyunu] {spec.Folder}: burun -Z'de görünüyor, Blender'daki rotate_z'yi kontrol et.");

            var surfaces = ControlSurfaces(root.transform, model.transform, spec.Folder);
            var flames = Flames(root.transform, model.transform, spec.Folder);
            var props = PropellerBuilder.Build(root.transform, model.transform, $"{dir}/PropDisc_{spec.Folder}.asset", spec.Blades, spec.BladeBands);
            int tris0 = SetupLods(model);

            var trailMat = EditorAssetUtil.TrailMaterial();
            var trailL = PlaceholderPlaneBuilder.Trail(root.transform, "Trail_L", left, trailMat);
            var trailR = PlaceholderPlaneBuilder.Trail(root.transform, "Trail_R", right, trailMat);
            VfxBuilder.AddEngineEffects(root.transform, flames.Select(f => f.transform).ToList(), props.Roots,
                new[] { trailL.transform, trailR.transform });

            var visuals = root.AddComponent<AircraftVisuals>();
            var so = new SerializedObject(visuals);
            var trails = so.FindProperty("wingtipTrails");
            trails.arraySize = 2;
            trails.GetArrayElementAtIndex(0).objectReferenceValue = trailL;
            trails.GetArrayElementAtIndex(1).objectReferenceValue = trailR;
            var surfaceProp = so.FindProperty("surfaces");
            surfaceProp.arraySize = surfaces.Count;
            for (int i = 0; i < surfaces.Count; i++)
            {
                var e = surfaceProp.GetArrayElementAtIndex(i);
                e.FindPropertyRelative("transform").objectReferenceValue = surfaces[i].transform;
                e.FindPropertyRelative("type").enumValueIndex = (int)surfaces[i].type;
                e.FindPropertyRelative("localAxis").vector3Value = surfaces[i].localAxis;
                e.FindPropertyRelative("maxAngle").floatValue = surfaces[i].maxAngle;
            }
            SetReferences(so, "flames", flames);
            SetReferences(so, "propellers", props.Roots);
            SetReferences(so, "propellerBlades", props.Blades);
            SetReferences(so, "propellerDiscs", props.Discs);
            so.FindProperty("propellerLocalAxis").vector3Value = Vector3.forward;

            // Kokpit: göz noktası kanopi camından; pervaneliye analog panel, jete HUD. Kokpitten bakınca cam gizlenir.
            var canopy = root.GetComponentsInChildren<MeshRenderer>(true).Where(r => r.sharedMaterials.Contains(glass)).Cast<Renderer>().ToList();
            var kind = props.Roots.Count > 0 ? CockpitBuilder.Kind.Prop : CockpitBuilder.Kind.Jet;
            var eyePoint = spec.Eye ?? CockpitBuilder.EyeFromCanopy(root.transform, canopy, spec.EyeOffset);
            var (cockpit, eye) = CockpitBuilder.Attach(root.transform, kind, eyePoint);
            so.FindProperty("cockpitEye").objectReferenceValue = eye;
            so.FindProperty("cockpit").objectReferenceValue = cockpit;
            SetReferences(so, "hideInCockpit", canopy);
            so.ApplyModifiedPropertiesWithoutUndo();

            var prefab = PrefabUtility.SaveAsPrefabAsset(root, $"{dir}/{spec.Folder}.prefab");
            Object.DestroyImmediate(root);
            Debug.Log($"[UcakOyunu] {spec.Folder}: LOD0 {tris0} üçgen, boyut {bounds.size.x:0.0} x {bounds.size.y:0.0} x {bounds.size.z:0.0} m, " +
                      $"kanat uçları {left.x:0.0}/{right.x:0.0} (z {left.z:0.0}), {surfaces.Count} kontrol yüzeyi, {flames.Count} alev, {props.Roots.Count} pervane, " +
                      $"{kind} kokpit, göz {eyePoint.x:0.00}/{eyePoint.y:0.00}/{eyePoint.z:0.00} ({canopy.Count} cam)");
            return prefab;
        }

        private static void SetReferences<T>(SerializedObject so, string property, List<T> items) where T : Object
        {
            var p = so.FindProperty(property);
            p.arraySize = items.Count;
            for (int i = 0; i < items.Count; i++) p.GetArrayElementAtIndex(i).objectReferenceValue = items[i];
        }

        /// <summary>
        /// Blender'ın ayırdığı 'Ctrl_&lt;Tür&gt;_&lt;N|P&gt;' parçaları: pivot menteşede, '&lt;ad&gt;_Axis' çocuğu menteşe yönünü gösterir.
        /// Eksen AircraftVisuals kuralına göre işaretlenir: yatay yüzeyde +açı arka kenarı kaldırır, dikeyde sola çevirir.
        /// </summary>
        private static List<ControlSurface> ControlSurfaces(Transform root, Transform model, string label)
        {
            var list = new List<ControlSurface>();
            var ctrls = model.GetComponentsInChildren<Transform>()
                .Where(t => t.name.StartsWith("Ctrl_") && !t.name.EndsWith("_Axis") && t.GetComponent<MeshFilter>() != null).ToArray();
            foreach (var ctrl in ctrls)
            {
                var axisChild = ctrl.Cast<Transform>().FirstOrDefault(c => c.name.EndsWith("_Axis"));
                if (axisChild == null)
                {
                    Debug.LogWarning($"[UcakOyunu] {label}/{ctrl.name}: menteşe ekseni yok, yüzey sabit kalıyor.");
                    continue;
                }

                string kind = ctrl.name.Substring("Ctrl_".Length);
                bool vertical = kind.StartsWith("Rudder");
                bool leftSide = root.InverseTransformPoint(ctrl.position).x < 0f;
                Vector3 rootAxis = root.InverseTransformDirection(axisChild.position - ctrl.position).normalized;
                if (vertical ? rootAxis.y < 0f : rootAxis.x < 0f) rootAxis = -rootAxis;
                Vector3 localAxis = ctrl.InverseTransformDirection(root.TransformDirection(rootAxis)).normalized;
                Object.DestroyImmediate(axisChild.gameObject);

                ControlSurfaceType type;
                float maxAngle;
                if (vertical) { type = ControlSurfaceType.Rudder; maxAngle = 22f; }
                else if (kind.StartsWith("Aileron")) { type = leftSide ? ControlSurfaceType.AileronLeft : ControlSurfaceType.AileronRight; maxAngle = 20f; }
                else if (kind.StartsWith("Elevon")) { type = leftSide ? ControlSurfaceType.ElevonLeft : ControlSurfaceType.ElevonRight; maxAngle = 18f; }
                else if (kind.StartsWith("Canard")) { type = ControlSurfaceType.Canard; maxAngle = 14f; }
                else { type = ControlSurfaceType.Elevator; maxAngle = 20f; }

                list.Add(new ControlSurface { transform = ctrl, type = type, localAxis = localAxis, maxAngle = maxAngle });
            }
            return list;
        }

        /// <summary>'Nozzle_&lt;n&gt;' boşlukları: lüle çıkış merkezi, ölçeği alev yarıçapı. Yerlerine AfterburnerFlame konur.</summary>
        private static List<AfterburnerFlame> Flames(Transform root, Transform model, string label)
        {
            var list = new List<AfterburnerFlame>();
            foreach (var nozzle in model.GetComponentsInChildren<Transform>().Where(t => t.name.StartsWith("Nozzle_")).OrderBy(t => t.name).ToArray())
            {
                float radius = root.InverseTransformVector(nozzle.TransformVector(Vector3.right)).magnitude;
                if (radius < 0.08f || radius > 1.2f)
                    Debug.LogWarning($"[UcakOyunu] {label}/{nozzle.name}: alev yarıçapı {radius:0.00} m olağan dışı.");
                list.Add(AfterburnerFlameBuilder.Add(root, "Flame_" + list.Count, root.InverseTransformPoint(nozzle.position), radius));
                Object.DestroyImmediate(nozzle.gameObject);
            }
            return list;
        }

        /// <summary>
        /// Body_LOD0/Body_LOD1 varsa LODGroup: yakında tam ayrıntı, uzakta sade gövde. Cam ve kontrol yüzeyleri iki seviyede de
        /// çizilir. Son seviye hiç kesilmez (uzaktaki düşman nokta kadar da olsa görünmeli). LOD0 üçgen sayısını döndürür.
        /// </summary>
        private static int SetupLods(GameObject model)
        {
            var renderers = model.GetComponentsInChildren<MeshRenderer>();
            var lod0 = renderers.FirstOrDefault(r => r.name == "Body_LOD0");
            var lod1 = renderers.FirstOrDefault(r => r.name == "Body_LOD1");
            var shared = renderers.Where(r => !r.name.StartsWith("Body")).ToArray();
            int Tris(IEnumerable<MeshRenderer> rs) =>
                rs.Sum(r => (int)(r.GetComponent<MeshFilter>().sharedMesh.GetIndexCount(0) / 3));
            if (lod0 == null || lod1 == null)
                return Tris(renderers);

            // FBX içe aktarıcı _LODn adlarından kendi grubunu kurar (yalnız gövdeyle): seviyeleri burada baştan veriyoruz.
            var group = model.GetComponent<LODGroup>();
            if (group == null) group = model.AddComponent<LODGroup>();
            group.fadeMode = LODFadeMode.None;
            group.SetLODs(new[]
            {
                new LOD(0.08f, shared.Prepend(lod0).Cast<Renderer>().ToArray()),
                new LOD(0f, shared.Prepend(lod1).Cast<Renderer>().ToArray()),
            });
            group.RecalculateBounds();
            return Tris(shared.Prepend(lod0));
        }

        /// <summary>Gövde mesh'inin köşeleri (cam, kontrol yüzeyleri ve uzak LOD hariç), prefab kökünün uzayında.</summary>
        private static List<Vector3> BodyPoints(Transform root, GameObject model, bool withSurfaces = false)
        {
            var points = new List<Vector3>();
            foreach (var mf in model.GetComponentsInChildren<MeshFilter>())
            {
                bool wanted = mf.name.StartsWith("Body") && mf.name != "Body_LOD1" || withSurfaces && mf.name.StartsWith("Ctrl_");
                if (!wanted) continue;
                using var data = Mesh.AcquireReadOnlyMeshData(mf.sharedMesh);
                var verts = new Unity.Collections.NativeArray<Vector3>(data[0].vertexCount, Unity.Collections.Allocator.Temp);
                data[0].GetVertices(verts);
                foreach (var v in verts) points.Add(root.InverseTransformPoint(mf.transform.TransformPoint(v)));
                verts.Dispose();
            }
            return points;
        }

        private static Bounds ComputeBounds(List<Vector3> points)
        {
            var b = new Bounds(points[0], Vector3.zero);
            foreach (var p in points) b.Encapsulate(p);
            return b;
        }

        /// <summary>Uçtaki %12'lik dilimin ortalama yarı açıklığı (tek tük çıkıntı, ör. namlu, yanıltmaz). Burun dar, kuyruk geniş.</summary>
        private static float EndWidth(List<Vector3> points, Bounds b, int sign)
        {
            float edge = sign > 0 ? b.max.z : b.min.z;
            float band = b.size.z * 0.12f;
            float sum = 0f;
            int count = 0;
            foreach (var p in points)
            {
                if (Mathf.Abs(p.z - edge) >= band) continue;
                sum += Mathf.Abs(p.x);
                count++;
            }
            return count > 0 ? sum / count : 0f;
        }

        private static void ConfigureModel(string path)
        {
            var mi = (ModelImporter)AssetImporter.GetAtPath(path);
            mi.materialImportMode = ModelImporterMaterialImportMode.None;
            mi.animationType = ModelImporterAnimationType.None;
            mi.importAnimation = false;
            mi.importCameras = false;
            mi.importLights = false;
            mi.importBlendShapes = false;
            mi.importVisibility = false;
            mi.isReadable = false;
            mi.meshCompression = ModelImporterMeshCompression.Off;
            mi.importNormals = ModelImporterNormals.Import;
            mi.importTangents = ModelImporterTangents.CalculateMikk;
            mi.useFileScale = true;
            mi.globalScale = 1f;
            mi.addCollider = false;
            mi.SaveAndReimport();
        }

        /// <summary>
        /// Keskinlik: kaynak çözünürlük korunur (en çok 4096), renk/normalde 8x anizotropi ve Kaiser mip süzgeci (uzakta
        /// bulanıklaşmaz). iOS ASTC blok boyu çözünürlüğe göre: 4096 renk 6x6 (bellek), 2048 ve altı 4x4 (en net).
        /// </summary>
        private static Texture2D ImportTexture(string path, TexKind kind)
        {
            if (!(AssetImporter.GetAtPath(path) is TextureImporter importer)) return null;
            importer.GetSourceTextureWidthAndHeight(out int w, out int h);
            int maxSize = Mathf.Clamp(Mathf.NextPowerOfTwo(Mathf.Max(w, h)), 256, 4096);
            TextureImporterFormat format = kind switch
            {
                TexKind.Color => maxSize >= 4096 ? TextureImporterFormat.ASTC_6x6 : TextureImporterFormat.ASTC_4x4,
                TexKind.Normal => maxSize >= 4096 ? TextureImporterFormat.ASTC_6x6 : TextureImporterFormat.ASTC_5x5,
                _ => TextureImporterFormat.ASTC_6x6,
            };
            importer.textureType = kind == TexKind.Normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
            importer.sRGBTexture = kind == TexKind.Color;
            importer.alphaSource = kind == TexKind.Data ? TextureImporterAlphaSource.FromInput : TextureImporterAlphaSource.None;
            importer.alphaIsTransparency = false;
            importer.mipmapEnabled = true;
            importer.anisoLevel = kind == TexKind.Data ? 2 : 8;
            importer.mipmapFilter = kind == TexKind.Color ? TextureImporterMipFilter.KaiserFilter : TextureImporterMipFilter.BoxFilter;
            importer.filterMode = FilterMode.Trilinear;
            importer.maxTextureSize = maxSize;
            importer.textureCompression = TextureImporterCompression.Compressed;
            importer.SetPlatformTextureSettings(new TextureImporterPlatformSettings
            {
                name = "iPhone",
                overridden = true,
                maxTextureSize = maxSize,
                format = format,
                compressionQuality = 100,
            });
            importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        private static Material GetOrCreateMaterial(string path)
        {
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(EditorAssetUtil.LitShader);
                AssetDatabase.CreateAsset(mat, path);
            }
            mat.shader = EditorAssetUtil.LitShader;
            return mat;
        }

        private static void SetMap(Material mat, string property, Texture texture, string keyword)
        {
            mat.SetTexture(property, texture);
            if (texture != null) mat.EnableKeyword(keyword);
            else mat.DisableKeyword(keyword);
        }
    }
}
