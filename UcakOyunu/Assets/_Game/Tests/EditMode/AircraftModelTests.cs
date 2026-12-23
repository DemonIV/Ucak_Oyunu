using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UcakOyunu.Data;
using UcakOyunu.Flight;
using UcakOyunu.Meta;
using UcakOyunu.UI;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace UcakOyunu.Tests
{
    /// <summary>Gerçek (üçüncü taraf) uçak modelleri: lisans kredisi, oyun ölçeği, görsel kurulum.</summary>
    public sealed class AircraftModelTests
    {
        private static readonly string[] RealModelIds = { "serce", "dogan", "kartal", "simsek", "atmaca", "yildirim", "hayalet", "anka" };
        private readonly List<Object> _created = new List<Object>();

        [TearDown]
        public void TearDown()
        {
            foreach (var o in _created) Object.DestroyImmediate(o);
            _created.Clear();
        }

        private static GameConfig Config => Resources.Load<GameConfig>(GameConfig.ResourcePath);

        private static bool IsPlaceholder(AircraftData data) =>
            data.modelPrefab == null || AssetDatabase.GetAssetPath(data.modelPrefab).Contains("/_Placeholder/");

        private static IEnumerable<AircraftData> RealModelAircraft() => Config.aircraft.Where(a => !IsPlaceholder(a));

        /// <summary>Alev ve pervane diski: gövde malzemesi kullanmayan saydam efektler.</summary>
        private static bool IsEffect(Component c) => c.GetComponent<AfterburnerFlame>() != null || c.name.StartsWith("PropDisc_");

        [Test]
        public void RealModels_AreAssigned()
        {
            foreach (var id in RealModelIds)
            {
                var data = Config.aircraft.Single(a => a.id == id);
                Assert.IsFalse(IsPlaceholder(data), $"{id} gerçek modeli kullanmalı");
            }
        }

        [Test]
        public void RealModels_CarryLicenseCredit()
        {
            foreach (var data in RealModelAircraft())
            {
                Assert.IsFalse(string.IsNullOrWhiteSpace(data.modelCredit), $"{data.id}: model kredisi boş");
                Assert.That(data.modelCredit, Does.Contain("CC BY 4.0").Or.Contain("CC0 1.0"), $"{data.id}: lisans adı yok");
                StringAssert.Contains("sketchfab.com/3d-models/", data.modelCredit, $"{data.id}: kaynak linki yok");
                StringAssert.Contains("Değiştirildi", data.modelCredit, $"{data.id}: değişiklik notu yok (CC BY ister)");
            }
        }

        [Test]
        public void Placeholders_CarryNoCredit_AndShipNoThirdPartyFiles()
        {
            foreach (var data in Config.aircraft.Where(IsPlaceholder))
            {
                Assert.IsNotNull(data.modelPrefab, $"{data.id}: yer tutucu bağlı değil");
                Assert.IsTrue(string.IsNullOrWhiteSpace(data.modelCredit), $"{data.id}: yer tutucuda üçüncü taraf kredisi kalmış");
            }
            // Her model klasörü kullanılan ve lisans kaydı olan bir uçağa ait olmalı (çıkarılan model projede kalmasın).
            var used = RealModelAircraft().Select(a => System.IO.Path.GetDirectoryName(AssetDatabase.GetAssetPath(a.modelPrefab)).Replace('\\', '/')).ToArray();
            foreach (var folder in AssetDatabase.GetSubFolders("Assets/_Game/Art/Aircraft").Where(f => !f.EndsWith("/_Placeholder")))
                CollectionAssert.Contains(used, folder, $"{folder}: hiçbir uçak kullanmıyor");
        }

        [Test]
        public void RealModels_AreGameSized_AndCentered()
        {
            foreach (var data in RealModelAircraft())
            {
                var root = data.modelPrefab.transform;
                Bounds? total = null;
                foreach (var mf in data.modelPrefab.GetComponentsInChildren<MeshFilter>())
                {
                    if (IsEffect(mf)) continue;
                    var m = root.worldToLocalMatrix * mf.transform.localToWorldMatrix;
                    var b = mf.sharedMesh.bounds;
                    foreach (var corner in Corners(b))
                    {
                        var p = m.MultiplyPoint3x4(corner);
                        if (total == null) total = new Bounds(p, Vector3.zero);
                        else { var t = total.Value; t.Encapsulate(p); total = t; }
                    }
                }

                Assert.IsNotNull(total, $"{data.id}: mesh yok");
                var size = total.Value.size;
                Assert.That(size.z, Is.InRange(9f, 15f), $"{data.id}: boy {size.z:0.0} m (çarpıştırıcı ve halkalar ~10-12 m uçağa göre)");
                Assert.That(size.x, Is.InRange(6f, 15f), $"{data.id}: kanat açıklığı {size.x:0.0} m");
                Assert.Less(size.y, size.z, $"{data.id}: yükseklik boydan büyük — yön yanlış");
                Assert.Less(total.Value.center.magnitude, 1.5f, $"{data.id}: model kökte ortalanmamış");
            }
        }

        [Test]
        public void RealModels_HaveVisuals_TrailsAtWingtips_AndMaterials()
        {
            foreach (var data in RealModelAircraft())
            {
                Assert.IsNotNull(data.modelPrefab.GetComponent<AircraftVisuals>(), $"{data.id}: AircraftVisuals yok");
                var trails = data.modelPrefab.GetComponentsInChildren<TrailRenderer>(true);
                Assert.AreEqual(2, trails.Length, $"{data.id}: iki kanat ucu izi olmalı");
                var xs = trails.Select(t => t.transform.localPosition.x).OrderBy(x => x).ToArray();
                Assert.Less(xs[0], -2.5f, $"{data.id}: sol iz kanat ucunda değil");
                Assert.Greater(xs[1], 2.5f, $"{data.id}: sağ iz kanat ucunda değil");
                Assert.Less(Mathf.Abs(xs[0] + xs[1]), 0.5f, $"{data.id}: izler simetrik değil");

                foreach (var r in data.modelPrefab.GetComponentsInChildren<MeshRenderer>())
                {
                    if (IsEffect(r)) continue;
                    Assert.IsNotNull(r.sharedMaterial, $"{data.id}/{r.name}: malzeme yok");
                    Assert.AreEqual(1, r.sharedMaterials.Length, $"{data.id}/{r.name}: tek malzeme beklenir");
                    if (!r.name.StartsWith("Glass"))
                        Assert.IsNotNull(r.sharedMaterial.GetTexture("_BaseMap"), $"{data.id}/{r.name}: gövde dokusu yok");
                }
            }
        }

        [Test]
        public void SurfaceCommand_FollowsStickAndMixesElevonsForRoll()
        {
            var right = new Vector2(1f, 0f);
            var up = new Vector2(0f, 1f);
            const float mix = 0.5f;
            Assert.AreEqual(1f, AircraftVisuals.SurfaceCommand(ControlSurfaceType.AileronRight, right, 0f, mix), "sağa yatış: sağ kanatçık kalkar");
            Assert.AreEqual(-1f, AircraftVisuals.SurfaceCommand(ControlSurfaceType.AileronLeft, right, 0f, mix), "sağa yatış: sol kanatçık iner");
            Assert.AreEqual(1f, AircraftVisuals.SurfaceCommand(ControlSurfaceType.Elevator, up, 0f, mix), "çekiş: arka kenar kalkar");
            Assert.AreEqual(-1f, AircraftVisuals.SurfaceCommand(ControlSurfaceType.Rudder, Vector2.zero, 1f, mix), "sağa sapma: dümen sağa");

            Assert.AreEqual(0.5f, AircraftVisuals.SurfaceCommand(ControlSurfaceType.ElevonRight, right, 0f, mix), 1e-5f);
            Assert.AreEqual(-0.5f, AircraftVisuals.SurfaceCommand(ControlSurfaceType.ElevonLeft, right, 0f, mix), 1e-5f);
            Assert.AreEqual(1f, AircraftVisuals.SurfaceCommand(ControlSurfaceType.ElevonLeft, up, 0f, mix), "çekişte iki elevon birlikte");
            Assert.AreEqual(1f, AircraftVisuals.SurfaceCommand(ControlSurfaceType.ElevonRight, Vector2.one, 0f, mix), "sınırda kırpılır");
            Assert.AreEqual(0.5f, AircraftVisuals.SurfaceCommand(ControlSurfaceType.ElevonLeft, Vector2.one, 0f, mix), 1e-5f);

            Assert.AreEqual(-1f, AircraftVisuals.SurfaceCommand(ControlSurfaceType.Canard, up, 0f, mix), "çekiş: canard arka kenarı iner");
            Assert.AreEqual(0f, AircraftVisuals.SurfaceCommand(ControlSurfaceType.Canard, right, 0f, mix), "canard yatışa karışmaz");
        }

        [Test]
        public void RealModels_ControlSurfaces_MoveTrailingEdgeTheRightWay()
        {
            foreach (var data in RealModelAircraft())
            {
                var go = (GameObject)Object.Instantiate(data.modelPrefab);
                _created.Add(go);
                var root = go.transform;
                var list = new SerializedObject(go.GetComponent<AircraftVisuals>()).FindProperty("surfaces");
                var types = new HashSet<ControlSurfaceType>();
                Assert.Greater(list.arraySize, 0, $"{data.id}: kontrol yüzeyi yok");

                for (int i = 0; i < list.arraySize; i++)
                {
                    var e = list.GetArrayElementAtIndex(i);
                    var t = (Transform)e.FindPropertyRelative("transform").objectReferenceValue;
                    var type = (ControlSurfaceType)e.FindPropertyRelative("type").enumValueIndex;
                    var axis = e.FindPropertyRelative("localAxis").vector3Value;
                    Assert.IsNotNull(t, $"{data.id}: yüzey {i} boş");
                    Assert.That(e.FindPropertyRelative("maxAngle").floatValue, Is.InRange(10f, 30f), $"{data.id}/{t.name}: sapma açısı");
                    types.Add(type);

                    float side = root.InverseTransformPoint(t.position).x;
                    if (type == ControlSurfaceType.AileronLeft || type == ControlSurfaceType.ElevonLeft)
                        Assert.Less(side, 0f, $"{data.id}/{t.name}: sol yüzey sağda");
                    if (type == ControlSurfaceType.AileronRight || type == ControlSurfaceType.ElevonRight)
                        Assert.Greater(side, 0f, $"{data.id}/{t.name}: sağ yüzey solda");

                    // Arka kenar: kök uzayında en arkadaki köşe. +10° ile yatay yüzeyde kalkmalı, dümende sola dönmeli.
                    Vector3 trailing = AftMostVertex(t);
                    Vector3 before = root.InverseTransformPoint(t.TransformPoint(trailing));
                    var rest = t.localRotation;
                    t.localRotation = rest * Quaternion.AngleAxis(10f, axis);
                    Vector3 after = root.InverseTransformPoint(t.TransformPoint(trailing));
                    t.localRotation = rest;
                    if (type == ControlSurfaceType.Rudder)
                        Assert.Less(after.x, before.x - 0.01f, $"{data.id}/{t.name}: +açı dümeni sola çevirmeli");
                    else
                        Assert.Greater(after.y, before.y + 0.01f, $"{data.id}/{t.name}: +açı arka kenarı kaldırmalı");
                }

                bool roll = types.Contains(ControlSurfaceType.AileronLeft) && types.Contains(ControlSurfaceType.AileronRight) ||
                            types.Contains(ControlSurfaceType.ElevonLeft) && types.Contains(ControlSurfaceType.ElevonRight);
                bool pitch = types.Contains(ControlSurfaceType.Elevator) ||
                             types.Contains(ControlSurfaceType.ElevonLeft) && types.Contains(ControlSurfaceType.ElevonRight);
                Assert.IsTrue(roll, $"{data.id}: iki yanda yatış yüzeyi yok");
                Assert.IsTrue(pitch, $"{data.id}: yunuslama yüzeyi yok");
                Assert.IsTrue(types.Contains(ControlSurfaceType.Rudder), $"{data.id}: dümen yok");
            }
        }

        [Test]
        public void RealJets_HaveAfterburnerFlames_AtTheTail()
        {
            foreach (var data in RealModelAircraft().Where(a => a.era != AircraftEra.Propeller))
            {
                var flames = data.modelPrefab.GetComponentsInChildren<AfterburnerFlame>(true);
                Assert.Greater(flames.Length, 0, $"{data.id}: afterburner alevi yok");
                var listed = new SerializedObject(data.modelPrefab.GetComponent<AircraftVisuals>()).FindProperty("flames");
                Assert.AreEqual(flames.Length, listed.arraySize, $"{data.id}: alevler AircraftVisuals'a bağlı değil");
                foreach (var f in flames)
                {
                    var local = data.modelPrefab.transform.InverseTransformPoint(f.transform.position);
                    Assert.Less(local.z, -3f, $"{data.id}/{f.name}: alev kuyrukta değil");
                    Assert.Less(Mathf.Abs(local.x), 1.6f, $"{data.id}/{f.name}: alev gövdeden uzak");
                    Assert.That(f.transform.localScale.x, Is.InRange(0.1f, 0.8f), $"{data.id}/{f.name}: alev yarıçapı");
                    var r = f.GetComponent<MeshRenderer>();
                    Assert.AreEqual("UcakOyunu/AfterburnerFlame", r.sharedMaterial.shader.name);
                    Assert.AreEqual(UnityEngine.Rendering.ShadowCastingMode.Off, r.shadowCastingMode, "alev gölge düşürmez");
                    Assert.IsNotNull(f.GetComponent<MeshFilter>().sharedMesh, "alev mesh'i yok");
                }
            }
        }

        [Test]
        public void RealPropellerPlanes_SpinAroundTheHub_AndSwapBladesForDiscs()
        {
            foreach (var data in RealModelAircraft())
            {
                var go = (GameObject)Object.Instantiate(data.modelPrefab);
                _created.Add(go);
                var root = go.transform;
                var visuals = go.GetComponent<AircraftVisuals>();
                var so = new SerializedObject(visuals);
                var props = References<Transform>(so, "propellers");
                var blades = References<Renderer>(so, "propellerBlades");
                var discs = References<Renderer>(so, "propellerDiscs");
                if (data.era != AircraftEra.Propeller)
                {
                    Assert.IsEmpty(props, $"{data.id}: jette pervane olmaz");
                    continue;
                }

                Assert.AreEqual(data.id == "kartal" ? 4 : 1, props.Length, $"{data.id}: pervane sayısı");
                Assert.AreEqual(props.Length, blades.Length, $"{data.id}: pala çizicileri");
                Assert.AreEqual(props.Length, discs.Length, $"{data.id}: dönme diskleri");
                Assert.IsEmpty(go.GetComponentsInChildren<AfterburnerFlame>(true), $"{data.id}: pervanelide alev olmaz");
                Assert.AreEqual(Vector3.forward, so.FindProperty("propellerLocalAxis").vector3Value);

                for (int i = 0; i < props.Length; i++)
                {
                    Assert.Less(Vector3.Angle(props[i].forward, root.forward), 0.1f, $"{data.id}/{props[i].name}: dönme ekseni uçuş yönü değil");
                    Assert.IsTrue(blades[i].transform.IsChildOf(props[i]), $"{data.id}: pala pervane kökünde değil");
                    // Göbek palaların tam ortasında: yoksa pervane yalpalar.
                    Vector3 center = props[i].InverseTransformPoint(blades[i].bounds.center);
                    float radius = BladeRadius(props[i], blades[i]);
                    Assert.Less(new Vector2(center.x, center.y).magnitude, radius * 0.15f, $"{data.id}/{props[i].name}: göbek kaçık");
                    Assert.Greater(radius, 0.5f, $"{data.id}/{props[i].name}: pala çok küçük");
                    Assert.That(discs[i].transform.lossyScale.x, Is.InRange(radius * 0.98f, radius * 1.02f), $"{data.id}: disk yarıçapı palaya uymuyor");
                }

                Quaternion rest = props[0].localRotation;
                visuals.SpinPropellers(0.02f, 180f);
                Assert.Greater(Quaternion.Angle(rest, props[0].localRotation), 5f, $"{data.id}: pervane dönmüyor");
                Assert.IsTrue(blades.All(b => b.enabled) && discs.All(d => !d.enabled), $"{data.id}: düşük devirde palalar görünmeli");
                visuals.SpinPropellers(0.02f, 2400f);
                Assert.IsTrue(blades.All(b => !b.enabled) && discs.All(d => d.enabled), $"{data.id}: uçuş devrinde disk görünmeli");
                visuals.SpinPropellers(0.02f, 180f);
                Assert.IsTrue(blades.All(b => b.enabled) && discs.All(d => !d.enabled), $"{data.id}: yavaşlayınca palalar dönmeli");
            }
        }

        private static float BladeRadius(Transform hub, Renderer blades)
        {
            using var data = Mesh.AcquireReadOnlyMeshData(blades.GetComponent<MeshFilter>().sharedMesh);
            using var verts = new Unity.Collections.NativeArray<Vector3>(data[0].vertexCount, Unity.Collections.Allocator.Temp);
            data[0].GetVertices(verts);
            return verts.Max(v => ((Vector2)hub.InverseTransformPoint(blades.transform.TransformPoint(v))).magnitude);
        }

        private static T[] References<T>(SerializedObject so, string property) where T : Object
        {
            var p = so.FindProperty(property);
            return Enumerable.Range(0, p.arraySize).Select(i => (T)p.GetArrayElementAtIndex(i).objectReferenceValue).ToArray();
        }

        [Test]
        public void AfterburnerFlame_GlowsWithThrottle_FlaresOnBoost_AndDiesWithPlane()
        {
            var go = new GameObject("Flame", typeof(MeshFilter), typeof(MeshRenderer));
            _created.Add(go);
            go.transform.localScale = new Vector3(0.3f, 0.3f, 0.36f);
            var flame = go.AddComponent<AfterburnerFlame>();
            var r = go.GetComponent<MeshRenderer>();

            for (int i = 0; i < 80; i++) flame.Tick(0.05f, 1f, false, true);
            Assert.IsTrue(r.enabled, "tam gazda egzoz parıltısı görünür");
            Assert.AreEqual(0.3f, go.transform.localScale.x, 1e-4f, "yarıçap sabit");
            float cruiseLength = go.transform.localScale.z;
            float cruiseIntensity = flame.Intensity;

            for (int i = 0; i < 80; i++) flame.Tick(0.05f, 1f, true, true);
            Assert.Greater(flame.BoostLevel, 0.95f);
            Assert.Greater(go.transform.localScale.z, cruiseLength * 2f, "boost'ta alev uzar");
            Assert.Greater(flame.Intensity, cruiseIntensity, "boost'ta alev parlar");

            for (int i = 0; i < 80; i++) flame.Tick(0.05f, 1f, true, false);
            Assert.IsFalse(r.enabled, "düşen uçakta alev söner");
        }

        [Test]
        public void RealModels_UseLods_AndNeverCullTheFarLevel()
        {
            foreach (var data in RealModelAircraft())
            {
                var renderers = data.modelPrefab.GetComponentsInChildren<MeshRenderer>()
                    .Where(r => !IsEffect(r)).ToArray();
                var group = data.modelPrefab.GetComponentInChildren<LODGroup>();
                if (group == null)
                {
                    Assert.Less(Tris(renderers), 20000, $"{data.id}: 20k üçgeni geçen model LOD ister");
                    continue;
                }

                var lods = group.GetLODs();
                Assert.AreEqual(2, lods.Length, $"{data.id}: iki LOD seviyesi beklenir");
                Assert.AreEqual(0f, lods[1].screenRelativeTransitionHeight, $"{data.id}: uzaktaki uçak kesilmemeli");
                int near = Tris(lods[0].renderers), far = Tris(lods[1].renderers);
                Assert.Less(far, near * 0.6f, $"{data.id}: uzak LOD belirgin şekilde sade olmalı ({far} / {near})");
                var inGroup = new HashSet<Renderer>(lods.SelectMany(l => l.renderers));
                foreach (var r in renderers)
                    Assert.IsTrue(inGroup.Contains(r), $"{data.id}/{r.name}: LOD grubunda değil");
            }
        }

        [Test]
        public void RealModels_Textures_ImportSharpForIos()
        {
            foreach (var data in RealModelAircraft())
            {
                var body = data.modelPrefab.GetComponentsInChildren<MeshRenderer>()
                    .First(r => r.name.StartsWith("Body")).sharedMaterial;
                var path = AssetDatabase.GetAssetPath(body.GetTexture("_BaseMap"));
                var importer = (TextureImporter)AssetImporter.GetAtPath(path);
                Assert.GreaterOrEqual(importer.anisoLevel, 8, $"{data.id}: anizotropi düşük (eğik bakışta bulanık)");
                Assert.AreEqual(TextureImporterMipFilter.KaiserFilter, importer.mipmapFilter, $"{data.id}: mip süzgeci");
                var ios = importer.GetPlatformTextureSettings("iPhone");
                Assert.IsTrue(ios.overridden, $"{data.id}: iOS doku ayarı yok");
                Assert.GreaterOrEqual(ios.maxTextureSize, 2048, $"{data.id}: iOS doku boyutu küçük");
                importer.GetSourceTextureWidthAndHeight(out int w, out int h);
                Assert.GreaterOrEqual(ios.maxTextureSize, Mathf.Min(4096, Mathf.Max(w, h)), $"{data.id}: kaynak çözünürlük kırpılmış");
                Assert.That(ios.format, Is.EqualTo(TextureImporterFormat.ASTC_4x4).Or.EqualTo(TextureImporterFormat.ASTC_6x6),
                    $"{data.id}: renk dokusu ASTC 4x4/6x6 olmalı");
            }
        }

        [Test]
        public void MobileRendering_IsFullResolution_WithMsaa()
        {
            var asset = AssetDatabase.LoadAssetAtPath<ScriptableObject>("Assets/Settings/Mobile_RPAsset.asset");
            Assert.IsNotNull(asset, "Mobile_RPAsset yok");
            var so = new SerializedObject(asset);
            Assert.AreEqual(1f, so.FindProperty("m_RenderScale").floatValue, 1e-4f, "render scale 1 olmalı (keskinlik)");
            Assert.AreEqual(4, so.FindProperty("m_MSAA").intValue, "4x MSAA (kenar tırtığı)");
            Assert.GreaterOrEqual(so.FindProperty("m_MainLightShadowmapResolution").intValue, 2048, "gölge haritası");
        }

        private static int Tris(IEnumerable<Renderer> renderers) =>
            renderers.Sum(r => (int)(r.GetComponent<MeshFilter>().sharedMesh.GetIndexCount(0) / 3));

        private static Vector3 AftMostVertex(Transform t)
        {
            var mesh = t.GetComponent<MeshFilter>().sharedMesh;
            Assert.IsNotNull(mesh, $"{t.name}: mesh yok");
            using var data = Mesh.AcquireReadOnlyMeshData(mesh);
            var verts = new Unity.Collections.NativeArray<Vector3>(data[0].vertexCount, Unity.Collections.Allocator.Temp);
            data[0].GetVertices(verts);
            var root = t.root;
            Vector3 best = verts[0];
            float bestZ = float.MaxValue;
            foreach (var v in verts)
            {
                float z = root.InverseTransformPoint(t.TransformPoint(v)).z;
                if (z < bestZ) { bestZ = z; best = v; }
            }
            verts.Dispose();
            return best;
        }

        [Test]
        public void Credits_ListCreditedAircraftInOrder_AndFont()
        {
            var b = Make("b", "Bravo", 2, "B kredisi CC BY 4.0");
            var a = Make("a", "Alfa", 1, "A kredisi CC BY 4.0");
            var none = Make("c", "Charlie", 3, "  ");

            string text = CreditsText.Build(new[] { b, null, none, a });

            StringAssert.Contains("Alfa:</b> A kredisi", text);
            StringAssert.Contains("Bravo:</b> B kredisi", text);
            StringAssert.DoesNotContain("Charlie", text);
            Assert.Less(text.IndexOf("Alfa"), text.IndexOf("Bravo"), "sıralama sortOrder'a göre");
            StringAssert.Contains(CreditsText.FontCredit, text);
            StringAssert.Contains(CreditsText.FontCredit, CreditsText.Build(null));
        }

        [Test]
        public void Credits_ShowEveryRealModel()
        {
            string text = CreditsText.Build(Config.aircraft);
            foreach (var data in RealModelAircraft())
                StringAssert.Contains(data.modelCredit.Trim(), text);
        }

        private AircraftData Make(string id, string name, int order, string credit)
        {
            var d = ScriptableObject.CreateInstance<AircraftData>();
            d.id = id;
            d.displayName = name;
            d.sortOrder = order;
            d.modelCredit = credit;
            _created.Add(d);
            return d;
        }

        private static IEnumerable<Vector3> Corners(Bounds b)
        {
            for (int i = 0; i < 8; i++)
                yield return b.center + Vector3.Scale(b.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
        }
    }
}
