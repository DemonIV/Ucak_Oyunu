"""
Sketchfab'den indirilen glTF uçak modelini oyuna hazır hale getirir (GDD §2.3 temizlik hattı).

  - gereksiz parçaları siler (iniş takımı, kokpit içi, pilotlar, silahlar)
  - gövdeyi tek obje + tek malzemeye indirir, burnu Blender -Y'ye (Unity +Z), üstü +Z'ye (Unity +Y) çevirir,
    ortalar, gerçek boya ölçekler, köşeleri kaynaklar
  - açık iniş takımı kapaklarını ve bölme içlerini siler, gövdedeki açıklığı kapatır
  - kontrol yüzeylerini (stabilize, kanatçık, dümen) ayrı objelere ayırır: pivot menteşede,
    "<ad>_Axis" alt boşluğu menteşe yönünü gösterir (Unity'de AircraftVisuals bunları oynatır)
  - egzoz lülelerine "Nozzle_<n>" boşlukları koyar (ölçek = alev yarıçapı; Unity'de afterburner)
  - LOD0 tam detay, LOD1 uzak görünüm için azaltılmış kopya
  - dokudaki gerçek nişan / numara / isimleri siler
  - FBX + PNG dokuları doğrudan Unity klasörüne yazar

Koordinatlar ("oyun çerçevesi"): Blender ekseni, metre; burun -Y, kuyruk +Y, üst +Z. Kutular (x0, x1, y0, y1, z0, z1).
Bir kutu, kopuk parçanın sınır kutusu tamamen içindeyse o parçayı seçer.

Kullanım (repo kökünden):
  blender -b --factory-startup --python art-source/blender/prepare_aircraft.py -- <uçak_id> [--preview <png_öneki>]

Kaynaklar art-source/_downloads/ altında durur (git'e girmez). Lisans: UcakOyunu/Assets/ThirdParty/LICENSES.md
"""
import math
import os
import re
import sys

import bmesh
import bpy
import numpy as np
from mathutils import Matrix, Vector

REPO = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
DOWNLOADS = os.path.join(REPO, "art-source", "_downloads")
UNITY_ART = os.path.join(REPO, "UcakOyunu", "Assets", "_Game", "Art", "Aircraft")

# Doku temizliği: (x0, y0, x1, y1) piksel kutusu (sol üst köken, kaynak doku çözünürlüğünde) + yöntem.
#   "diff"  : kutunun baskın renginden ayrışan pikselleri (yazı, nişan) çevreden doldurur
#   "solid" : arka plan olmayan her pikseli verilen renge boyar
#   "bright": yalnızca doygun (renkli) ya da parlak pikselleri doldurur; zemindeki renk geçişi korunur
F14_ERASE = [
    # Kanat üstü / altı: ABD yıldızı + "103"
    ((1508, 192, 1616, 266), "diff"), ((436, 696, 538, 764), "diff"),
    ((1312, 546, 1416, 620), "diff"), ((636, 544, 734, 606), "diff"),
    # Gövde yanları: "103", yıldız, sarı-siyah filo şeridi, burun arması
    ((294, 3906, 396, 3966), "diff"), ((1654, 3904, 1760, 3966), "diff"),
    ((732, 3868, 844, 3942), "diff"), ((1204, 3870, 1310, 3946), "diff"),
    ((560, 3856, 910, 4026), "diff", 0.12), ((1140, 3856, 1510, 4026), "diff", 0.12),
    ((1756, 3856, 1850, 3950), "diff"),
    # Kanopi rayı: gerçek pilot isimleri
    ((516, 3712, 914, 3770), "diff"), ((1190, 3710, 1500, 3774), "diff"),
    # Dikey stabilizeler: "AW" logosu, "VF-103", kafatası amblemi, "03"
    ((2318, 2544, 2436, 2630), "diff"), ((2718, 2648, 2830, 2698), "diff"),
    ((2730, 2802, 2926, 2962), "diff"), ((2968, 2980, 3026, 3024), "diff"),
    ((2688, 3258, 2802, 3340), "diff"), ((2296, 3624, 2402, 3670), "diff"),
    ((2624, 3524, 2822, 3682), "diff"), ((2545, 3700, 2600, 3742), "diff"),
    # Yakıt tankları: "NAVY" + kırmızı rozetler
    ((2092, 2896, 2258, 2970), "diff"), ((2536, 3936, 2710, 4008), "diff"),
    ((2498, 2890, 2572, 2966), "solid", (0.62, 0.66, 0.70)), ((2222, 3932, 2298, 4008), "solid", (0.62, 0.66, 0.70)),
    # Yakıt tankı şeritleri: filoya özgü sarı çapraz bant + beyaz oklar
    ((2255, 700, 2430, 785), "bright"), ((2170, 780, 2350, 866), "bright"),
    ((2255, 858, 2430, 945), "bright"), ((2170, 938, 2350, 1024), "bright"),
    # İniş takımı kapağı: "03"
    ((2176, 502, 2244, 552), "diff"),
    # Pilot yüzü dokusu (pilot mesh'i silindi; dokuda da kalmasın)
    ((3920, 3090, 4096, 3300), "solid", (0.35, 0.35, 0.35)),
]

SPECS = {
    # Atmaca (3. nesil jet) ← "Grumman F-14 Tomcat Fighter Jet" — Muhamad Mirza Arrafi, CC BY 4.0
    "atmaca": dict(
        name="Atmaca",
        source="f14/scene.gltf",
        rotate_z=90.0,                    # burun -X → -Y
        length=12.5,
        drop_objects={"Object_51"},       # pilotlar + koltuklar (f14.2 malzemesini kullanıyor)
        drop_materials=[r"^f_gear", r"^cockpit", r"^extra1\.", r"^misc_b", r"^lights", r"^canopy", r"^glass\.002"],
        glass_materials=[r"^glass"],
        # İniş takımı yukarıda: açık kapaklar + bölme içleri silinir, gövdedeki açıklık kapatılır.
        delete_boxes=[
            (-0.32, 0.32, -4.12, -2.90, -1.10, -0.74),   # burun takımı kapakları (sarkık)
            (-0.26, 0.26, -4.12, -1.90, -0.92, -0.38),   # burun takımı bölmesi
            (1.00, 2.25, -0.25, 2.00, -0.80, -0.05),     # ana takım bölmesi + kapağı (sağ / sol)
            (-2.25, -1.00, -0.25, 2.00, -0.80, -0.05),
        ],
        fill_boxes=[
            (-0.36, 0.36, -4.20, -1.85, -1.00, -0.30),
            (0.95, 2.30, -0.30, 2.05, -0.85, 0.00),
            (-2.30, -0.95, -0.30, 2.05, -0.85, 0.00),
        ],
        # F-14'te kanatçık yok: yatırma da pitch de hareketli stabilizelerle (elevon), dümen iki kuyrukta.
        surfaces=[
            dict(name="Elevon_N", box=(-3.40, -1.28, 3.30, 6.40, -0.70, -0.35), vertical=False, hinge=0.30),
            dict(name="Elevon_P", box=(1.28, 3.40, 3.30, 6.40, -0.70, -0.35), vertical=False, hinge=0.30),
            dict(name="Rudder_N", box=(-1.10, -0.85, 4.90, 6.05, -0.20, 1.32), vertical=True, hinge=0.0),
            dict(name="Rudder_P", box=(0.80, 1.07, 4.90, 6.05, -0.20, 1.32), vertical=True, hinge=0.0),
        ],
        nozzles=[(0.50, 1.36, 5.30, 5.92, -0.96, -0.14), (-1.36, -0.50, 5.30, 5.92, -0.96, -0.14)],
        body_tris=None,                   # LOD0: tam detay (keskin siluet)
        lod1_tris=14000,                  # uzak görünüm
        textures=dict(
            base=("f14/textures/f14.2_baseColor.png", 4096, F14_ERASE),
        ),
        closeups={
            "nose_gear": ((0.0, -3.2, -0.8), (0.7, -0.3, -0.7), 4.0),
            "main_gear": ((1.7, 1.0, -0.6), (0.35, -0.25, -1.0), 5.0),
            "tail": ((0.0, 5.0, 0.2), (-0.8, 0.9, 0.5), 8.0),
        },
    ),
    # Yıldırım (modern jet) ← "F 16 C" — Uxman, CC BY 4.0
    "yildirim": dict(
        name="Yildirim",
        source="f16/scene.gltf",
        rotate_z=0.0,                     # burun zaten -Y
        length=11.0,
        drop_objects=set(),
        drop_materials=[],
        glass_materials=[r"^Glass"],
        # Kontrol yüzeyleri modelde ayrı ince plakalar: flaperonlar (kanatçık), hareketli stabilizeler, dümen.
        surfaces=[
            dict(name="Aileron_N", box=(-2.72, -0.75, 1.80, 2.55, -0.75, -0.60), vertical=False, hinge=0.0),
            dict(name="Aileron_P", box=(0.75, 2.72, 1.80, 2.55, -0.75, -0.60), vertical=False, hinge=0.0),
            dict(name="Elevon_N", box=(-2.15, -0.75, 3.30, 5.25, -0.95, -0.60), vertical=False, hinge=0.25),
            dict(name="Elevon_P", box=(0.75, 2.15, 3.30, 5.25, -0.95, -0.60), vertical=False, hinge=0.25),
            dict(name="Rudder", box=(-0.08, 0.08, 4.15, 5.50, 0.10, 1.65), vertical=True, hinge=0.0),
        ],
        nozzles=[(0.0, 5.23, -0.70, 0.30)],  # lüle gövdeye kaynaklı: açık konum (x, çıkış y, z, alev yarıçapı)
        body_tris=None,                   # 2.6k üçgen: zaten mobil bütçede, LOD gerekmez
        textures=dict(
            base=("f16/textures/F_16_baseColor.jpeg", 2048, []),
            normal=("f16/textures/F_16_normal.jpeg", 2048, None),
            metal=("f16/textures/F_16_metallicRoughness.png", 2048, None),
        ),
        closeups={
            "tail": ((0.0, 4.4, 0.0), (-0.8, 0.9, 0.5), 7.0),
        },
    ),
}


def log(msg):
    print("[prepare] " + msg, flush=True)


def matches(name, patterns):
    return any(re.search(p, name) for p in patterns)


def tri_count(obj):
    return sum(len(p.vertices) - 2 for p in obj.data.polygons)


def select_only(objs, active=None):
    bpy.ops.object.select_all(action='DESELECT')
    for o in objs:
        o.select_set(True)
    bpy.context.view_layer.objects.active = active or objs[0]


def join(objs, name):
    select_only(objs)
    if len(objs) > 1:
        bpy.ops.object.join()
    obj = bpy.context.view_layer.objects.active
    obj.name = obj.data.name = name
    return obj


def clean_mesh(obj, material_name):
    """Tek UV, tek malzeme, özel normaller temiz."""
    mesh = obj.data
    while len(mesh.uv_layers) > 1:
        mesh.uv_layers.remove(mesh.uv_layers[-1])
    mesh.materials.clear()
    mesh.materials.append(bpy.data.materials.get(material_name) or bpy.data.materials.new(material_name))
    for p in mesh.polygons:
        p.material_index = 0
    select_only([obj])
    bpy.ops.object.mode_set(mode='EDIT')
    bpy.ops.mesh.select_all(action='SELECT')
    bpy.ops.mesh.remove_doubles(threshold=0.0001)
    bpy.ops.object.mode_set(mode='OBJECT')
    if mesh.has_custom_normals:
        bpy.ops.mesh.customdata_custom_splitnormals_clear()


def decimate(obj, target):
    tris = tri_count(obj)
    if not target or tris <= target:
        return
    mod = obj.modifiers.new("Decimate", 'DECIMATE')
    mod.decimate_type = 'COLLAPSE'
    mod.ratio = target / tris
    mod.use_collapse_triangulate = True
    select_only([obj])
    bpy.ops.object.modifier_apply(modifier=mod.name)
    log("decimate %s: %d -> %d tris" % (obj.name, tris, tri_count(obj)))


def world_bounds(objs):
    mn = Vector((1e9, 1e9, 1e9))
    mx = Vector((-1e9, -1e9, -1e9))
    for o in objs:
        for v in o.data.vertices:
            w = o.matrix_world @ v.co
            mn = Vector(map(min, mn, w))
            mx = Vector(map(max, mx, w))
    return mn, mx


# ---------------------------------------------------------------- parçalar

def weld(obj, dist, quiet=False):
    """glTF yüzleri UV/normal dikişlerinde kopuk gelir: aynı noktadaki köşeleri birleştir (UV'ler köşe başına korunur)."""
    bm = bmesh.new()
    bm.from_mesh(obj.data)
    before = len(bm.verts)
    bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=dist)
    after = len(bm.verts)
    bm.to_mesh(obj.data)
    bm.free()
    obj.data.update()
    if not quiet:
        log("kaynak %s: %d -> %d köşe" % (obj.name, before, after))


def loose_parts(bm):
    """[(yüzler, min, max)]: birbirine kenarla bağlı yüz grupları ve sınır kutuları."""
    bm.faces.index_update()
    bm.faces.ensure_lookup_table()
    seen = set()
    parts = []
    for f in bm.faces:
        if f.index in seen:
            continue
        seen.add(f.index)
        stack, comp = [f], []
        while stack:
            g = stack.pop()
            comp.append(g)
            for e in g.edges:
                for h in e.link_faces:
                    if h.index not in seen:
                        seen.add(h.index)
                        stack.append(h)
        co = np.array([v.co[:] for g in comp for v in g.verts])
        parts.append((comp, co.min(axis=0), co.max(axis=0)))
    return parts


def inside(mn, mx, box):
    return all(box[2 * i] <= mn[i] and mx[i] <= box[2 * i + 1] for i in range(3))


def parts_in(bm, boxes):
    return [p for p in loose_parts(bm) if any(inside(p[1], p[2], b) for b in boxes)]


def remove_parts(obj, boxes):
    bm = bmesh.new()
    bm.from_mesh(obj.data)
    found = parts_in(bm, boxes)
    for comp, mn, mx in found:
        if len(comp) > 300:
            log("  siliniyor: %d yüz x[%.2f %.2f] y[%.2f %.2f] z[%.2f %.2f]" % (
                len(comp), mn[0], mx[0], mn[1], mx[1], mn[2], mx[2]))
    doomed = [f for comp, _, _ in found for f in comp]
    tris = sum(len(f.verts) - 2 for f in doomed)
    bmesh.ops.delete(bm, geom=doomed, context='FACES')
    bm.to_mesh(obj.data)
    bm.free()
    obj.data.update()
    return tris


def boundary_loops(bm):
    """Açık kenarların (tek yüze bağlı) bağlı grupları."""
    edges = {e for e in bm.edges if e.is_boundary}
    loops = []
    while edges:
        e = edges.pop()
        stack, group = [e], [e]
        while stack:
            g = stack.pop()
            for v in g.verts:
                for h in v.link_edges:
                    if h in edges:
                        edges.discard(h)
                        stack.append(h)
                        group.append(h)
        loops.append(group)
    return loops


def sample(tex, uvs):
    """Dokudan (u, v) noktalarında renk (üst satır ilk dizi)."""
    h, w = tex.shape[:2]
    uvs = np.asarray(uvs)
    x = np.clip((uvs[:, 0] % 1.0) * w, 0, w - 1).astype(int)
    y = np.clip((1.0 - uvs[:, 1] % 1.0) * h, 0, h - 1).astype(int)
    return tex[y, x, :3]


def fill_holes(obj, boxes, tex):
    """Kutulardaki açık kenar halkalarını (silinen bölmelerin bıraktığı delikler) kapak gibi bir yamayla kapatır.
    Yama iç kenarları bölünüp sınır sabit tutularak gevşetilir (köşesiz, kabuğa uyan yüzey). Bölmenin altı dokuda
    boyanmamış (siyah) olduğundan yama, çevre kabuğun tek bir sade noktasının rengini alır: siyah ya da kopya desen yok."""
    bm = bmesh.new()
    bm.from_mesh(obj.data)
    uv = bm.loops.layers.uv.active
    h, w = tex.shape[:2]
    filled = 0
    for group in boundary_loops(bm):
        verts = list({v for e in group for v in e.verts})
        co = np.array([v.co[:] for v in verts])
        if len(verts) < 4 or not any(inside(co.min(axis=0), co.max(axis=0), b) for b in boxes):
            continue
        ring_uv = np.array([l[uv].uv[:] for v in verts for l in v.link_loops])
        ring_col = sample(tex, ring_uv)
        # Hedef renk: çevrenin parlak bandı (bölme kenarındaki koyu çizgiler / gölge pikselleri karışmasın).
        lum = ring_col @ np.array([0.299, 0.587, 0.114])
        lo, hi = np.percentile(lum, 55), np.percentile(lum, 85)
        band = ring_col[(lum >= lo) & (lum <= hi)]
        med = band.mean(axis=0) if len(band) else np.median(ring_col, axis=0)
        best_uv, best_cost = ring_uv[0], 1e9
        for i in np.argsort(np.abs(ring_col - med).max(axis=1))[:24]:
            x = int(np.clip((ring_uv[i][0] % 1.0) * w, 4, w - 5))
            y = int(np.clip((1.0 - ring_uv[i][1] % 1.0) * h, 4, h - 5))
            win = tex[y - 4:y + 5, x - 4:x + 5, :3]
            cost = win.std(axis=(0, 1)).max() + np.abs(win.mean(axis=(0, 1)) - med).max()
            if cost < best_cost:
                best_uv, best_cost = ring_uv[i], cost

        neighbor_n = Vector((0.0, 0.0, 0.0))
        for v in verts:
            for f in v.link_faces:
                neighbor_n += f.normal
        before = set(bm.faces)
        res = bmesh.ops.holes_fill(bm, edges=group, sides=0)
        if not res["faces"]:
            continue
        bmesh.ops.triangulate(bm, faces=res["faces"], quad_method='BEAUTY', ngon_method='BEAUTY')
        faces = [f for f in bm.faces if f not in before]  # triangulate yalnız böldüklerini döndürür
        fixed = set(verts)
        inner = [e for e in {e for f in faces for e in f.edges} if not any(v in fixed for v in e.verts) or
                 all(lf in faces for lf in e.link_faces) and len(e.link_faces) == 2]
        if inner and len(group) >= 12:
            bmesh.ops.subdivide_edges(bm, edges=inner, cuts=2, use_grid_fill=True)
            patch = [f for f in bm.faces if f not in before]
            bmesh.ops.triangulate(bm, faces=patch, quad_method='BEAUTY', ngon_method='BEAUTY')
            faces = [f for f in bm.faces if f not in before]
            free = {v for f in faces for v in f.verts if v not in fixed}
            for _ in range(40):
                target = {v: sum((e.other_vert(v).co for e in v.link_edges), Vector()) / len(v.link_edges) for v in free}
                for v, p in target.items():
                    v.co = v.co.lerp(p, 0.6)
        faces = [f for f in faces if f.is_valid]
        for f in faces:
            for l in f.loops:
                l[uv].uv = tuple(best_uv)
        for f in faces:
            f.normal_update()
            if f.normal.dot(neighbor_n) < 0:
                f.normal_flip()
        filled += 1
        if len(group) >= 12:
            log("  delik kapatıldı: %d kenar, %d yüz, merkez (%.2f, %.2f, %.2f), renk (%.2f, %.2f, %.2f)" % (
                len(group), len(faces), co.mean(axis=0)[0], co.mean(axis=0)[1], co.mean(axis=0)[2], *med))
    bm.to_mesh(obj.data)
    bm.free()
    obj.data.update()
    log("kapatılan delik: %d" % filled)

def hinge_line(obj, vertical, frac):
    """Menteşe hattının iki ucu. Açıklık ekseni yatay yüzeyde |x|, dikeyde z. Uçlarda hücum kenarı (en küçük y)
    bulunur; frac > 0 ise veter boyunca o oranda geriye kayar (hareketli stabilize ekseni)."""
    co = np.array([v.co[:] for v in obj.data.vertices])
    span = co[:, 2] if vertical else np.abs(co[:, 0])
    lo, hi = span.min(), span.max()
    band = (hi - lo) * 0.08

    def end(mask):
        pts = co[mask]
        p = pts[pts[:, 1].argmin()].copy()
        p[1] += frac * (pts[:, 1].max() - p[1])
        if vertical:
            p[0] = (pts[:, 0].min() + pts[:, 0].max()) / 2
        else:
            p[2] = (pts[:, 2].min() + pts[:, 2].max()) / 2
        return Vector(p)

    return end(span <= lo + band), end(span >= hi - band)


def extract_parts(obj, boxes):
    """Kutulardaki kopuk parçaları obj'den yeni objeye ayırır; yoksa None."""
    select_only([obj])
    bpy.ops.object.mode_set(mode='EDIT')
    bpy.ops.mesh.select_mode(type='FACE')
    bpy.ops.mesh.select_all(action='DESELECT')
    bm = bmesh.from_edit_mesh(obj.data)
    chosen = parts_in(bm, boxes)
    for comp, _, _ in chosen:
        for f in comp:
            f.select_set(True)
    bm.select_flush_mode()
    bmesh.update_edit_mesh(obj.data)
    new = None
    if chosen:
        before = set(bpy.data.objects)
        bpy.ops.mesh.separate(type='SELECTED')
        new = next(o for o in bpy.data.objects if o not in before)
    bpy.ops.object.mode_set(mode='OBJECT')
    return new


def extract_surface(body_objs, surface):
    """Kontrol yüzeyini ayrı objeye ayırır: kök menteşede, '<ad>_Axis' boşluğu menteşe yönünde 1 m ötede."""
    pieces = [p for p in (extract_parts(o, [surface["box"]]) for o in body_objs) if p]
    if not pieces:
        raise RuntimeError("Kontrol yüzeyi bulunamadı: %s (kutuyu kontrol et)" % surface["name"])
    obj = join(pieces, "Ctrl_" + surface["name"])
    mn, mx = world_bounds([obj])
    if not inside(mn, mx, surface["box"]):
        raise RuntimeError("%s kutu dışına taştı: %s %s" % (obj.name, tuple(mn), tuple(mx)))

    a, b = hinge_line(obj, surface["vertical"], surface["hinge"])
    if surface["hinge"] > 0:
        # Hareketli yüzey (stabilize): kökteki eksen noktasından tam yanal döner.
        pivot, axis = a, Vector((1.0, 0.0, 0.0))
    else:
        pivot, axis = (a + b) / 2, (b - a).normalized()
    obj.data.transform(Matrix.Translation(-pivot))
    obj.location = pivot
    marker = bpy.data.objects.new(obj.name + "_Axis", None)
    bpy.context.scene.collection.objects.link(marker)
    marker.parent = obj
    marker.location = axis
    log("%s: %d tris, menteşe (%.2f, %.2f, %.2f) yön (%.2f, %.2f, %.2f)" % (
        obj.name, tri_count(obj), pivot.x, pivot.y, pivot.z, axis.x, axis.y, axis.z))
    return obj


def add_nozzles(body_objs, boxes, radius_factor=0.75):
    """Her lüle çıkış merkezine 'Nozzle_<n>' boşluğu; ölçeği alev yarıçapı. Lüle ya kutu (içindeki parçalardan
    ölçülür) ya da açık konum (x, çıkış y, z, yarıçap) olarak verilir."""
    markers = []
    for i, box in enumerate(boxes):
        if len(box) == 4:
            e = bpy.data.objects.new("Nozzle_%d" % i, None)
            bpy.context.scene.collection.objects.link(e)
            e.location = box[:3]
            e.scale = (box[3],) * 3
            markers.append(e)
            log("Nozzle_%d: (%.2f, %.2f, %.2f) r %.2f" % (i, box[0], box[1], box[2], box[3]))
            continue
        found = []
        for o in body_objs:
            bm = bmesh.new()
            bm.from_mesh(o.data)
            found += [(mn, mx) for _, mn, mx in parts_in(bm, [box])]
            bm.free()
        if not found:
            raise RuntimeError("Lüle bulunamadı: kutu %d" % i)
        mn = np.min([p[0] for p in found], axis=0)
        mx = np.max([p[1] for p in found], axis=0)
        r = min(mx[0] - mn[0], mx[2] - mn[2]) / 2 * radius_factor
        e = bpy.data.objects.new("Nozzle_%d" % i, None)
        bpy.context.scene.collection.objects.link(e)
        e.location = ((mn[0] + mx[0]) / 2, mx[1], (mn[2] + mx[2]) / 2)
        e.scale = (r, r, r)
        markers.append(e)
        log("Nozzle_%d: (%.2f, %.2f, %.2f) r %.2f" % (i, e.location.x, e.location.y, e.location.z, r))
    return markers


# ---------------------------------------------------------------- dokular

def load_pixels(path):
    img = bpy.data.images.load(path, check_existing=False)
    w, h = img.size
    px = np.empty(w * h * 4, dtype=np.float32)
    img.pixels.foreach_get(px)
    bpy.data.images.remove(img)
    return px.reshape(h, w, 4)[::-1].copy()  # üst satır ilk


def save_pixels(arr, path, size):
    h, w = arr.shape[:2]
    img = bpy.data.images.new(os.path.basename(path), w, h, alpha=True)
    img.pixels.foreach_set(np.ascontiguousarray(arr[::-1]).ravel())
    if size and size != w:
        img.scale(size, size)
    img.filepath_raw = path
    img.file_format = 'PNG'
    img.save()
    bpy.data.images.remove(img)
    log("doku -> %s (%d px)" % (os.path.relpath(path, REPO), size or w))


def _dilate(mask):
    m = mask.copy()
    m[1:] |= mask[:-1]; m[:-1] |= mask[1:]
    m[:, 1:] |= mask[:, :-1]; m[:, :-1] |= mask[:, 1:]
    return m


def erase(arr, box, mode, extra=None):
    x0, y0, x1, y1 = box
    sub = arr[y0:y1, x0:x1, :3]
    lum = sub @ np.array([0.299, 0.587, 0.114], dtype=np.float32)
    bg = lum < 0.03                     # UV adaları arasındaki siyah boşluk
    if mode == "solid":
        sub[~bg] = np.array(extra, dtype=np.float32)
        return
    if (~bg).sum() < 16:
        return
    ref = np.median(sub[~bg], axis=0)
    if mode == "bright":
        sat = sub.max(axis=2) - sub.min(axis=2)
        mask = ((sat > 0.15) | (lum > 0.5)) & ~bg
    else:
        threshold = extra if extra is not None else 0.10
        mask = (np.abs(sub - ref).max(axis=2) > threshold) & ~bg
    mask = _dilate(_dilate(mask)) & ~bg
    if not mask.any():
        return
    keep = ~mask & ~bg
    noise_std = sub[keep].std(axis=0) * 0.6 if keep.sum() > 16 else np.zeros(3, np.float32)
    val = sub.copy()
    val[mask] = ref
    weight = (~bg).astype(np.float32)
    for _ in range(500):  # Jacobi difüzyonu: çevreden içe doğru doldur
        p = np.pad(val * weight[..., None], ((1, 1), (1, 1), (0, 0)), mode='edge')
        pw = np.pad(weight, 1, mode='edge')
        s = p[:-2, 1:-1] + p[2:, 1:-1] + p[1:-1, :-2] + p[1:-1, 2:]
        n = pw[:-2, 1:-1] + pw[2:, 1:-1] + pw[1:-1, :-2] + pw[1:-1, 2:]
        avg = s / np.maximum(n, 1e-6)[..., None]
        val[mask] = avg[mask]
    rng = np.random.default_rng(x0 * 7919 + y0)
    grain = rng.normal(0.0, 1.0, val.shape).astype(np.float32)
    grain = (grain + np.roll(grain, 1, 0) + np.roll(grain, 1, 1)) / 3.0  # yüzey kirine benzesin
    val[mask] += grain[mask] * noise_std
    sub[mask] = np.clip(val[mask], 0.0, 1.0)


def metal_smooth(arr):
    """glTF metallicRoughness (G=pürüzlülük, B=metal) → Unity URP (R=metal, A=pürüzsüzlük)."""
    out = np.zeros_like(arr)
    out[..., 0] = arr[..., 2]
    out[..., 1] = arr[..., 2]
    out[..., 2] = arr[..., 2]
    out[..., 3] = 1.0 - arr[..., 1]
    return out


def process_textures(spec, out_dir):
    name = spec["name"]
    written = {}
    for kind, (rel, size, erase_list) in spec["textures"].items():
        arr = load_pixels(os.path.join(DOWNLOADS, rel))
        if kind == "base":
            for item in erase_list or []:
                erase(arr, item[0], item[1], item[2] if len(item) > 2 else None)
            arr[..., 3] = 1.0
            suffix = "Base"
        elif kind == "normal":
            suffix = "Normal"
        else:
            arr = metal_smooth(arr)
            suffix = "MetalSmooth"
        path = os.path.join(out_dir, "T_%s_%s.png" % (name, suffix))
        save_pixels(arr, path, size)
        written[kind] = path
    return written


# ---------------------------------------------------------------- önizleme

def preview(objs, textures, prefix, closeups=None):
    scene = bpy.context.scene
    body = objs[0]
    for o in objs:
        if o.name.endswith("_LOD1"):
            o.hide_render = True
    mat = body.data.materials[0]
    mat.use_nodes = True
    nodes = mat.node_tree.nodes
    tex = nodes.new("ShaderNodeTexImage")
    tex.image = bpy.data.images.load(textures["base"], check_existing=False)
    bsdf = nodes.get("Principled BSDF")
    mat.node_tree.links.new(tex.outputs["Color"], bsdf.inputs["Base Color"])
    nodes.active = tex
    glass = next((o for o in objs if o.name == "Glass"), None)
    if glass:
        glass.data.materials[0].diffuse_color = (0.05, 0.08, 0.12, 1.0)

    scene.render.engine = 'BLENDER_WORKBENCH'
    scene.display.shading.light = 'STUDIO'
    scene.display.shading.color_type = 'TEXTURE'
    scene.display.shading.show_cavity = True
    scene.render.resolution_x, scene.render.resolution_y = 1200, 800
    scene.world = bpy.data.worlds.new("w")
    cam = bpy.data.objects.new("cam", bpy.data.cameras.new("cam"))
    scene.collection.objects.link(cam)
    scene.camera = cam
    mn, mx = world_bounds([o for o in objs if not o.name.endswith("_LOD1")])
    size = mx - mn
    center = (mn + mx) / 2
    r = size.length
    views = {"top": (Vector((0, 0, 1)), center, None), "side": (Vector((1, 0, 0)), center, None),
             "persp": (Vector((0.8, -0.9, 0.55)), center, r * 1.2), "rear": (Vector((-0.7, 0.9, 0.5)), center, r * 1.2),
             "under": (Vector((0.5, -0.6, -0.7)), center, r * 1.2)}
    for name, (target, d, dist) in (closeups or {}).items():
        views[name] = (Vector(d), Vector(target), dist)
    for view, (d, target, dist) in views.items():
        d = d.normalized()
        cam.rotation_euler = (-d).to_track_quat('-Z', 'Y').to_euler()
        if dist is None:
            cam.data.type = 'ORTHO'
            cam.data.ortho_scale = max(size) * 1.08
            cam.location = target + d * r * 2.0
        else:
            cam.data.type = 'PERSP'
            cam.data.lens = 50
            cam.location = target + d * dist
        cam.data.clip_end = r * 10
        scene.render.filepath = "%s_%s.png" % (prefix, view)
        bpy.ops.render.render(write_still=True)
        if view in (closeups or {}):
            # Dokusuz + arka yüz kesimi: ters dönmüş yüzler delik gibi görünür (Unity de arka yüzü çizmez).
            scene.display.shading.color_type = 'SINGLE'
            scene.display.shading.show_backface_culling = True
            scene.render.filepath = "%s_%s_geo.png" % (prefix, view)
            bpy.ops.render.render(write_still=True)
            scene.display.shading.color_type = 'TEXTURE'
            scene.display.shading.show_backface_culling = False
    log("önizleme -> %s_*.png" % prefix)


# ---------------------------------------------------------------- ana akış

def build(aircraft_id, preview_prefix=None):
    spec = SPECS[aircraft_id]
    name = spec["name"]
    out_dir = os.path.join(UNITY_ART, name)
    os.makedirs(out_dir, exist_ok=True)

    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.gltf(filepath=os.path.join(DOWNLOADS, spec["source"]))
    meshes = [o for o in bpy.context.scene.objects if o.type == 'MESH']
    log("içe aktarıldı: %d mesh, %d tris" % (len(meshes), sum(tri_count(o) for o in meshes)))

    body, glass, dropped = [], [], 0
    for o in meshes:
        mats = [m.name for m in o.data.materials if m]
        if o.name in spec["drop_objects"] or any(matches(m, spec["drop_materials"]) for m in mats):
            dropped += tri_count(o)
            bpy.data.objects.remove(o, do_unlink=True)
        elif any(matches(m, spec["glass_materials"]) for m in mats):
            glass.append(o)
        else:
            body.append(o)
    log("silinen: %d tris" % dropped)

    # Ebeveynleri (Sketchfab_model eksen düzeltmeleri) dönüşümleri koruyarak çöz, dönüşümleri uygula.
    for o in body + glass:
        mw = o.matrix_world.copy()
        o.parent = None
        o.matrix_world = mw
    for o in [o for o in bpy.context.scene.objects if o.type != 'MESH']:
        bpy.data.objects.remove(o, do_unlink=True)
    select_only(body + glass)
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)

    # Temizlik + yön + ortalama + ölçek, obje obje: burun -Y, merkez kökende, boy = spec["length"] metre.
    rot = Matrix.Rotation(math.radians(spec["rotate_z"]), 4, 'Z')
    for o in body + glass:
        clean_mesh(o, "M_Glass" if o in glass else "M_Body")
        o.data.transform(rot)
    mn, mx = world_bounds(body + glass)
    center = (mn + mx) / 2
    scale = spec["length"] / (mx.y - mn.y)
    xf = Matrix.Scale(scale, 4) @ Matrix.Translation(-center)
    for o in body + glass:
        o.data.transform(xf)
        o.data.update()
    mn, mx = world_bounds(body + glass)
    size = mx - mn
    log("boyut (m): kanat açıklığı %.2f, boy %.2f, yükseklik %.2f" % (size.x, size.y, size.z))

    # Parça işleri birleştirmeden önce, obje obje: kaynak modelin ayrı parçaları (kapak, bölme, stabilize)
    # komşu kabuğa kaynamadan seçilebilsin.
    for o in body:
        weld(o, 0.002, quiet=True)
    if spec.get("delete_boxes"):
        tris = sum(remove_parts(o, spec["delete_boxes"]) for o in body)
        log("kapak/bölme silindi: %d tris" % tris)
    surfaces = [extract_surface(body, s) for s in spec.get("surfaces", [])]
    add_nozzles(body, spec.get("nozzles", []))

    parts = [join(body, "Body")]
    if glass:
        parts.append(join(glass, "Glass"))
    for o in parts:
        weld(o, spec.get("weld", 0.001))
    body_obj = parts[0]

    # Burun gerçekten -Y'de mi? Burun ucu dar, kuyruk ucu (yatay stabilizeler) geniştir.
    def end_width(sign):
        edge = mn.y if sign < 0 else mx.y
        xs = [abs((o.matrix_world @ v.co).x) for o in [body_obj] + surfaces for v in o.data.vertices
              if abs((o.matrix_world @ v.co).y - edge) < size.y * 0.12]
        return max(xs) if xs else 0.0
    nose_w, tail_w = end_width(-1), end_width(+1)
    log("uç genişlikleri: burun %.2f m, kuyruk %.2f m" % (nose_w, tail_w))
    if nose_w >= tail_w:
        raise RuntimeError("Burun -Y'de değil: rotate_z yanlış")

    if spec.get("fill_boxes"):
        fill_holes(body_obj, spec["fill_boxes"], load_pixels(os.path.join(DOWNLOADS, spec["textures"]["base"][0])))

    # LOD: LOD0 tam detay (ya da body_tris), LOD1 uzak görünüm. Unity _LOD0/_LOD1 adlarından LODGroup kurar.
    decimate(body_obj, spec.get("body_tris"))
    if spec.get("lod1_tris"):
        lod1 = body_obj.copy()
        lod1.data = body_obj.data.copy()
        bpy.context.scene.collection.objects.link(lod1)
        body_obj.name = body_obj.data.name = "Body_LOD0"
        lod1.name = lod1.data.name = "Body_LOD1"
        decimate(lod1, spec["lod1_tris"])
        parts.append(lod1)
    parts += surfaces
    for o in parts:
        select_only([o])
        bpy.ops.object.shade_smooth_by_angle(angle=math.radians(40))
        log("%s: %d tris, %d vert" % (o.name, tri_count(o), len(o.data.vertices)))

    textures = process_textures(spec, out_dir)

    fbx = os.path.join(out_dir, name + ".fbx")
    markers = [o for o in bpy.context.scene.objects if o.type == 'EMPTY']
    select_only(parts + markers, active=parts[0])
    bpy.ops.export_scene.fbx(
        filepath=fbx, use_selection=True, object_types={'MESH', 'EMPTY'},
        apply_unit_scale=True, apply_scale_options='FBX_SCALE_UNITS',
        axis_forward='-Z', axis_up='Y', bake_space_transform=True,
        mesh_smooth_type='OFF', use_mesh_modifiers=True, use_tspace=False,
        add_leaf_bones=False, bake_anim=False, path_mode='STRIP', embed_textures=False)
    log("FBX -> %s (%d mesh, %d işaretçi)" % (os.path.relpath(fbx, REPO), len(parts), len(markers)))

    if preview_prefix:
        preview(parts, textures, preview_prefix, spec.get("closeups"))


if __name__ == "__main__":
    argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    if not argv or argv[0] not in SPECS:
        raise SystemExit("Kullanım: ... -- <%s> [--preview önek]" % "|".join(SPECS))
    prefix = argv[argv.index("--preview") + 1] if "--preview" in argv else None
    build(argv[0], prefix)
    log("TAMAM")
