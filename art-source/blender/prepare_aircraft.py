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
#   "white" / "dark": renkli zemindeki beyaz / zeminden koyu pikselleri doldurur (atlas hücreleri)
#   "flat"  : beyaz pikselleri kutunun ortanca rengine boyar (düz boyalı yüzeydeki beyaz nişan)
#   "rect"  : kutuyu verilen (x, y) noktasının rengine boyar (blok kamuflajın bloklarını keskin kenarla onarır)
#   "stroke": kutuya değil, iki nokta arasına (x0, y0, kalınlık0, x1, y1, kalınlık1, örnek x, örnek y) şerit çizer
#   "ink"   : saf siyah yazıyı (UV boşluğuyla aynı renk) çevreden doldurur; kutu tümüyle boyalı alanda olmalı
# Su-57 gövde yanlarındaki bort numarası: mavi zemin, alttaki iki blok sırası yerinde kalır.
SU57_NUMBER = [((610, 116, 708, 140), "rect", (600, 110)),
               ((638, 140, 656, 144), "rect", (646, 148)), ((677, 140, 708, 144), "rect", (690, 147))]


def cells(folder, palettes, paints, pal_size=(2048, 64), blocks=32):
    """mgg8 modellerinin atlas hücreleri. paints: (malzeme, base, normal, (x, y, w, h), normal ölçeği, (metal, pürüz), silinecekler);
    palettes: (malzeme regex, base) — 4x4 piksellik düz renk blokları, verilen köşeye büyütülerek konur."""
    tex = folder + "/textures/"
    out = [dict(mat="^%s$" % m, base=tex + b, normal=tex + n, box=(x, y, x + w, y + h), normal_scale=ns, mr=mr, erase=er)
           for m, b, n, (x, y, w, h), ns, mr, er in paints]
    for mat, base, (x, y) in palettes:
        out.append(dict(mat=mat, base=tex + base, metal=tex + "PaletteMaterial001_metallicRoughness.png", blocks=blocks,
                        box=(x, y, x + pal_size[0], y + pal_size[1])))
    return out


SPECS = {
    # Serçe (pervaneli eğitim uçağı) ← "Pilatus PC-21 — A-102" — mgg8, CC0
    "serce": dict(
        name="Serce", source="pc21/scene.gltf", rotate_z=0.0, length=10.5, join_first=True, part_weld=0.0004,
        drop_objects=set(), drop_materials=[], glass_materials=[r"^PaletteMaterial001$"],
        symmetric_delete=True,
        delete_boxes=[
            (0.50, 1.40, -1.45, -0.60, -1.80, -0.82),    # ana iniş takımı + kapak
            (-0.20, 0.20, -3.45, -1.95, -1.80, -0.79),   # burun takımı + kapaklar
            (-0.34, 0.34, -2.10, 0.40, -0.95, 0.50),     # kokpit içi (cam opak)
            (0.28, 0.42, 1.28, 1.72, -0.56, -0.35),      # gövde numarası
            (0.26, 0.30, -4.40, -4.27, -0.43, -0.32),    # küçük etiketler
            (-0.01, 0.01, 0.80, 1.60, -1.00, 0.65),      # tel antenler
            (3.30, 3.80, -0.06, 0.10, -0.70, -0.60),     # kanatçık statik fitilleri
            (-0.06, 0.01, 2.70, 4.50, -0.60, -0.28),     # kuyruk altı tek yanlı kutu
        ],
        surfaces=[
            dict(name="Aileron_N", box=(-3.93, -2.57, -0.38, 0.02, -0.76, -0.54), vertical=False, hinge=0.0),
            dict(name="Aileron_P", box=(2.57, 3.93, -0.38, 0.02, -0.76, -0.54), vertical=False, hinge=0.0),
            dict(name="Elevator_N", box=(-1.69, -0.13, 4.56, 4.95, -0.19, -0.09), vertical=False, hinge=0.0),
            dict(name="Elevator_P", box=(0.13, 1.69, 4.56, 4.95, -0.19, -0.09), vertical=False, hinge=0.0),
            dict(name="Rudder", box=(-0.06, 0.06, 3.87, 4.61, 0.10, 1.70), vertical=True, hinge=0.0),
        ],
        props=[dict(name="Prop_0", blades=(-1.25, 1.25, -4.68, -4.48, -1.50, 0.80), hub=(-0.27, 0.27, -5.27, -4.48, -0.61, -0.06))],
        origin=(0.0, 0.0, -0.30), body_tris=36000, lod1_tris=9000, surface_tris=700, prop_tris=2500, glass_tris=1500,
        closeups={"nose": ((0.0, -3.6, -0.3), (0.8, -0.9, 0.35), 6.0), "tail": ((0.0, 4.2, 0.3), (-0.8, 0.9, 0.5), 6.0)},
        atlas=dict(size=(4096, 2048), cells=cells("pc21", [
            (r"^PaletteMaterial00[25]$", "PaletteMaterial002_baseColor.png", (2080, 560)),
            (r"^PaletteMaterial00[346]$", "PaletteMaterial001_baseColor.png", (2080, 680)),
        ], [
            ("st_wing_paint_top", "st_wing_paint_top_baseColor.jpeg", "st_wing_paint_top_normal.jpeg", (0, 0, 2048, 1024), 0.5, (0.0, 0.42), [
                # Kanat üstü haçları; altlarından geçen beyaz şerit yeniden çizilir.
                ((154, 766, 238, 820), "flat", 0.22), ((150, 764, 242, 820), "stroke", (150, 772.0, 4.0, 241, 792.2, 6.4, 262, 797)),
                ((1810, 766, 1894, 820), "flat", 0.22), ((1806, 764, 1898, 820), "stroke", (1897, 772.0, 4.0, 1806, 792.2, 6.4, 1785, 797)),
            ]),
            ("st_wing_paint_bottom", "st_wing_paint_bottom_baseColor.jpeg", "st_wing_paint_bottom_normal.jpeg", (0, 1024, 2048, 1024), 0.5, (0.0, 0.42), []),
            ("st_paint_side", "st_paint_side_baseColor.jpeg", "st_paint_side_normal.jpeg", (2048, 0, 2048, 512), 0.5, (0.0, 0.42), [
                ((1726, 48, 1824, 112), "flat", 0.22), ((1394, 270, 1466, 297), "rect", (1440, 310)),
            ]),
        ])),
    ),
    # Doğan (çevik pervaneli avcı) ← "Supermarine Spitfire LF Mk IXc — MH434 (ZD-B)" — mgg8, CC0
    "dogan": dict(
        name="Dogan", source="spitfire/scene.gltf", rotate_z=0.0, pitch=10.2, length=10.0, join_first=True, part_weld=0.0004,
        drop_objects=set(), drop_materials=[], glass_materials=[r"^PaletteMaterial003$"],
        symmetric_delete=True,
        delete_boxes=[
            (0.55, 1.05, -2.80, -1.90, -1.95, -0.42),    # ana iniş takımı
            (-0.08, 0.08, 3.95, 4.40, -0.72, -0.19),     # kuyruk tekerleği
            (2.77, 4.30, -2.35, -0.82, -0.215, 0.115),   # kanat nişanları (ayrı diskler)
            (0.19, 0.47, -0.03, 2.17, -0.42, 0.57),      # gövde nişanı + filo harfleri
            (0.20, 0.295, 2.30, 3.26, -0.18, 0.18),      # seri numarası
            (0.02, 0.07, 3.69, 4.37, 0.52, 1.27),        # kuyruk flaması
            (0.27, 0.46, -0.69, -0.20, 0.04, 0.39),      # kokpit kapısı etiketi
            (-0.32, 0.32, -1.26, -0.11, -0.40, 0.80),    # kokpit içi (cam opak)
            (-0.01, 0.01, 1.36, 1.57, -0.87, -0.57),     # alt tel anten
        ],
        surfaces=[
            dict(name="Aileron_N", box=(-5.60, -3.15, -1.61, -0.37, -0.23, 0.17), vertical=False, hinge=0.0),
            dict(name="Aileron_P", box=(3.15, 5.60, -1.61, -0.37, -0.23, 0.17), vertical=False, hinge=0.0),
            dict(name="Elevator_N", box=(-1.60, -0.15, 4.12, 4.69, 0.27, 0.41), vertical=False, hinge=0.0),
            dict(name="Elevator_P", box=(0.15, 1.60, 4.12, 4.69, 0.27, 0.41), vertical=False, hinge=0.0),
            dict(name="Rudder", box=(-0.21, 0.21, 4.30, 5.02, -0.23, 1.39), vertical=True, hinge=0.0),
        ],
        props=[dict(name="Prop_0", blades=(-1.80, 1.80, -4.63, -4.40, -1.65, 1.95), hub=(-0.34, 0.34, -5.05, -4.355, -0.18, 0.49))],
        flatten=[((-0.21, 0.21, 4.30, 5.02, -0.23, 1.39), 0.046)],    # dümenin altındaki buruşuk etek
        body_tris=36000, lod1_tris=9000, surface_tris=900, prop_tris=2400, glass_tris=1500,
        closeups={"nose": ((0.0, -3.2, 0.1), (0.8, -0.9, 0.35), 7.0), "cockpit": ((0.0, -0.4, 0.5), (0.7, 0.5, 0.5), 4.0),
                   "tail": ((0.0, 4.3, 0.2), (-0.8, 0.7, 0.2), 4.0)},
        atlas=dict(size=(4096, 2048), cells=cells("spitfire", [
            (r"^PaletteMaterial00[12]$", "PaletteMaterial001_baseColor.png", (2080, 560)),
            (r"^PaletteMaterial00[456]$", "PaletteMaterial003_baseColor.png", (2080, 680)),
        ], [
            ("spitfire_paint_top", "spitfire_paint_top_baseColor.png", "spitfire_paint_top_normal.png", (0, 0, 2048, 1024), 0.7, (0.0, 0.62), []),
            ("spitfire_paint_bottom", "spitfire_paint_bottom_baseColor.png", "spitfire_paint_bottom_normal.png", (0, 1024, 2048, 1024), 0.7, (0.0, 0.62), [
                # Boyayla çizilmiş açık tekerlek yuvaları: uçuşta kapalı.
                ((640, 630, 950, 750), "diff", 0.05), ((1098, 630, 1408, 750), "diff", 0.05),
            ]),
            ("spitfire_paint_side", "spitfire_paint_side_baseColor.png", "spitfire_paint_side_normal.png", (2048, 0, 2048, 512), 0.7, (0.0, 0.62), []),
        ])),
    ),
    # Kartal (ağır, dört pervaneli) ← "Lockheed C-130 Hercules" — mgg8, CC0
    "kartal": dict(
        name="Kartal", source="hercules/scene.gltf", rotate_z=0.0, length=12.6, join_first=True, part_weld=0.0002,
        drop_objects=set(), drop_materials=[], glass_materials=[],
        symmetric_delete=True,
        delete_boxes=[
            (0.55, 0.95, -1.20, 0.05, -2.15, -1.50),     # ana iniş takımı + kapaklar
            (-0.20, 0.20, -5.35, -4.65, -2.15, -1.65),   # burun takımı + kapaklar
            (-0.30, -0.15, -6.35, -3.80, -0.60, -0.30),  # yakıt alma borusu
            (-0.02, 0.02, -1.20, 4.50, -0.45, 1.10),     # gergi teli + antenler
            (-0.02, 0.02, -4.00, -3.40, -2.00, -0.30),   # antenler
            (0.69, 0.79, 2.25, 2.53, -1.00, -0.72),      # gövde nişanı
            (0.09, 0.12, 4.80, 5.02, 0.10, 0.40),        # kuyruk flaması + numara
            (0.66, 0.72, -4.62, -4.38, -0.85, -0.79),    # seri numarası
            (0.48, 0.53, -5.58, -5.45, -1.36, -1.26),    # burun yazısı
        ],
        surfaces=[
            dict(name="Aileron_N", box=(-7.20, -5.09, -0.37, 0.22, -0.45, -0.25), vertical=False, hinge=0.0),
            dict(name="Aileron_P", box=(5.09, 7.20, -0.37, 0.22, -0.45, -0.25), vertical=False, hinge=0.0),
            dict(name="Elevator_N", box=(-2.83, -0.35, 5.08, 5.84, -0.59, -0.40), vertical=False, hinge=0.0),
            dict(name="Elevator_P", box=(0.35, 2.83, 5.08, 5.84, -0.59, -0.40), vertical=False, hinge=0.0),
            dict(name="Rudder", box=(-0.08, 0.08, 5.34, 5.99, -0.34, 2.03), vertical=True, hinge=0.0),
        ],
        props=[
            dict(name="Prop_0", blades=(-4.50, -2.95, -2.06, -1.91, -1.35, 0.15), hub=(-3.95, -3.50, -2.25, -1.845, -0.745, -0.40)),
            dict(name="Prop_1", blades=(-2.65, -1.00, -2.14, -1.98, -1.40, 0.15), hub=(-2.05, -1.60, -2.32, -1.922, -0.815, -0.48)),
            dict(name="Prop_2", blades=(1.00, 2.65, -2.14, -1.98, -1.40, 0.15), hub=(1.60, 2.05, -2.32, -1.922, -0.815, -0.48)),
            dict(name="Prop_3", blades=(2.95, 4.50, -2.06, -1.91, -1.35, 0.15), hub=(3.50, 3.95, -2.25, -1.845, -0.745, -0.40)),
        ],
        lift=[((0.74, 0.80, -3.30, 1.00, -1.50, -0.98), 0.010), ((-0.80, -0.74, -3.30, 1.00, -1.50, -0.98), 0.010),
              ((-0.60, 0.60, -5.80, -5.10, -1.25, -0.60), 0.006)],
        origin=(0.0, 0.0, -0.80), body_tris=40000, lod1_tris=10000, surface_tris=600, prop_tris=2200,
        closeups={"nose": ((0.0, -5.0, -1.0), (0.8, -0.9, 0.35), 6.0), "engine": ((1.8, -1.4, -0.6), (0.6, -0.9, 0.35), 5.0)},
        atlas=dict(size=(4096, 4096), cells=cells("hercules", [
            (r"^PaletteMaterial001$", "PaletteMaterial001_baseColor.png", (2048, 3328)),
            (r"^PaletteMaterial00[23]$", "PaletteMaterial002_baseColor.png", (2048, 3456)),
        ], [
            ("herc_wing_paint_top", "herc_wing_paint_top_baseColor.png", "herc_wing_paint_top_normal.png", (0, 0, 2048, 1024), 0.5, (0.0, 0.62), []),
            ("herc_wing_paint_bottom", "herc_wing_paint_bottom_baseColor.png", "herc_wing_paint_top_normal.png", (0, 1024, 2048, 1024), 0.5, (0.0, 0.62), []),
            ("herc_fin_paint_side", "herc_fin_paint_side_baseColor.png", "herc_fin_paint_side_normal.png", (2048, 0, 2048, 1024), 0.5, (0.0, 0.62), []),
            ("herc_nac_paint_top", "herc_nac_paint_top_baseColor.png", "herc_nac_paint_top_normal.png", (2048, 1024, 2048, 512), 0.5, (0.05, 0.55), []),
            ("herc_nac_paint_bottom", "herc_nac_paint_bottom_baseColor.png", "herc_nac_paint_top_normal.png", (2048, 1536, 2048, 512), 0.5, (0.05, 0.55), []),
            ("herc_nac_paint_side", "herc_nac_paint_side_baseColor.png", "herc_nac_paint_side_normal.png", (2048, 2048, 2048, 512), 0.5, (0.05, 0.55), [
                # Gri motor kaplaması aynı dokuyu kullanan kanat altı tankının tepesine taşıyor.
                ((0, 316, 646, 354), "rect", (320, 372)),
            ]),
            ("herc_fus_paint_side", "herc_fus_paint_side_baseColor.png", "herc_fus_paint_side_normal.png", (2048, 2560, 2048, 256), 0.45, (0.0, 0.62), []),
            ("herc_fus_paint_top", "herc_fus_paint_top_baseColor.png", "herc_fus_paint_top_normal.png", (0, 2048, 256, 2048), 0.45, (0.0, 0.62), []),
            ("herc_fus_paint_bottom", "herc_fus_paint_bottom_baseColor.png", "herc_fus_paint_top_normal.png", (256, 2048, 256, 2048), 0.45, (0.0, 0.62), []),
        ])),
    ),
    # Hayalet (siyah yeni nesil jet) ← "Eurofighter Typhoon DA2 — ZH588" — mgg8, CC0
    "hayalet": dict(
        name="Hayalet", source="typhoon_da2/scene.gltf", rotate_z=0.0, length=13.0, join_first=True, part_weld=0.0003,
        drop_objects=set(), drop_materials=[], glass_materials=[r"^PaletteMaterial00[34]$"],
        symmetric_delete=True,
        delete_boxes=[
            (0.76, 1.60, 0.40, 2.00, -2.10, -0.96),      # ana iniş takımı + kapaklar
            (-0.16, 0.16, -2.20, -1.30, -2.10, -1.33),   # burun takımı + kapaklar
            (0.00, 0.25, -6.55, -5.10, -0.60, -0.35),    # burun ölçüm sondası
            (3.38, 3.52, 2.50, 3.80, -1.30, -0.88),      # kanat altı rayları
            (-0.12, 0.12, 5.05, 5.86, -0.52, -0.06),     # lüleler arasındaki deneme paraşütü kutusu
            (-0.34, 0.34, -3.25, -1.02, -0.56, 0.42),    # kokpit içi (cam opak)
            (-0.02, 0.02, -0.35, 3.40, -1.48, 0.30),     # tel antenler
            (2.84, 3.60, 3.00, 3.70, -0.88, -0.84),      # kanat nişanları
            (0.64, 0.78, -0.60, 0.14, -0.63, -0.27),     # gövde nişanları
            (0.04, 0.06, 4.00, 4.55, 0.36, 0.52),        # seri numarası
            (0.015, 0.06, 4.35, 5.50, 0.60, 1.50),       # kuyruk amblemi + flama
            (0.70, 0.76, -1.28, -0.88, -0.90, -0.73),    # hava alığı şeritleri
            (0.30, 0.58, -0.82, 5.25, -0.33, 0.07),      # küçük uyarı yazıları
            (0.70, 0.73, -1.68, -1.50, -1.04, -0.99),
            (1.36, 1.55, 1.15, 1.19, -0.80, -0.78),
            (0.89, 1.03, -3.02, -2.98, -0.67, -0.62),
        ],
        surfaces=[
            dict(name="Elevon_N", box=(-3.89, -0.96, 3.58, 4.37, -0.94, -0.85), vertical=False, hinge=0.0),
            dict(name="Elevon_P", box=(0.96, 3.89, 3.58, 4.37, -0.94, -0.85), vertical=False, hinge=0.0),
            dict(name="Canard_N", box=(-1.50, -0.40, -3.90, -2.34, -0.82, -0.48), vertical=False, hinge=0.5),
            dict(name="Canard_P", box=(0.40, 1.50, -3.90, -2.34, -0.82, -0.48), vertical=False, hinge=0.5),
            dict(name="Rudder", box=(-0.04, 0.04, 4.89, 6.36, -0.03, 1.67), vertical=True, hinge=0.0),
        ],
        nozzles=[(-0.02, 0.72, 5.05, 5.70, -1.06, -0.33), (-0.72, 0.02, 5.05, 5.70, -1.06, -0.33)],
        origin=(0.0, 0.0, -0.60), body_tris=40000, lod1_tris=10000, surface_tris=900, glass_tris=1500,
        closeups={"nose": ((0.0, -3.0, -0.3), (0.8, -0.9, 0.35), 7.0), "tail": ((0.0, 5.0, -0.2), (-0.8, 0.9, 0.5), 6.0)},
        atlas=dict(size=(4096, 4096), lift_black=0.13, cells=cells("typhoon_da2", [
            (r"^PaletteMaterial00[15]$", "PaletteMaterial001_baseColor.png", (0, 2624)),
            (r"^PaletteMaterial00[26]$", "PaletteMaterial002_baseColor.png", (0, 2752)),
        ], [
            ("typhoon_paint_top", "typhoon_paint_top_baseColor.png", "typhoon_paint_top_normal.png", (0, 0, 1024, 2048), 0.5, (0.0, 0.52), []),
            ("typhoon_paint_bottom", "typhoon_paint_bottom_baseColor.png", "typhoon_paint_bottom_normal.png", (1024, 0, 1024, 2048), 0.5, (0.0, 0.52), []),
            ("typhoon_wing_paint_top", "typhoon_wing_paint_top_baseColor.png", "typhoon_wing_paint_top_normal.png", (2048, 0, 1024, 2048), 0.45, (0.0, 0.52), []),
            ("typhoon_wing_paint_bottom", "typhoon_wing_paint_bottom_baseColor.png", "typhoon_wing_paint_top_normal.png", (3072, 0, 1024, 2048), 0.45, (0.0, 0.52), []),
            ("typhoon_paint_side", "typhoon_paint_side_baseColor.png", "typhoon_paint_side_normal.png", (0, 2048, 2048, 512), 0.5, (0.0, 0.52), [
                ((600, 268, 655, 318), "bright"), ((695, 368, 770, 418), "bright"), ((1772, 66, 1910, 280), "diff", 0.05),
            ]),
        ], pal_size=(4096, 64), blocks=64)),
    ),
    # Anka (geleceğin savaş uçağı) ← "Sukhoi Su-57 — 054" — mgg8, CC0
    "anka": dict(
        name="Anka", source="su57/scene.gltf", rotate_z=0.0, length=14.0, join_first=True, part_weld=0.0003,
        drop_objects=set(), drop_materials=[], glass_materials=[r"^PaletteMaterial002$"],
        symmetric_delete=True,
        delete_boxes=[
            (1.50, 1.96, 0.70, 2.60, -1.60, -0.20),      # ana iniş takımı + kapaklar
            (-0.20, 0.20, -3.20, -1.55, -1.60, -0.51),   # burun takımı + kapaklar
            (-0.32, 0.32, -4.60, -3.40, -0.21, 0.69),    # kokpit içi (cam opak)
            (0.58, 0.80, -1.70, -1.50, -0.56, -0.36),    # küçük etiketler
            (-0.02, 0.02, -0.25, 0.05, 0.28, 0.45),      # tel anten
        ],
        surfaces=[
            dict(name="Aileron_N", box=(-4.51, -3.48, 3.65, 4.38, -0.14, -0.04), vertical=False, hinge=0.0),
            dict(name="Aileron_P", box=(3.48, 4.51, 3.65, 4.38, -0.14, -0.04), vertical=False, hinge=0.0),
            dict(name="Elevon_N", box=(-3.58, -1.62, 3.26, 6.49, -0.15, 0.03), vertical=False, hinge=0.45),
            dict(name="Elevon_P", box=(1.62, 3.58, 3.26, 6.49, -0.15, 0.03), vertical=False, hinge=0.45),
            dict(name="Rudder_N", box=(-2.38, -1.70, 3.22, 5.44, 0.17, 1.58), vertical=True, hinge=0.5),
            dict(name="Rudder_P", box=(1.70, 2.38, 3.22, 5.44, 0.17, 1.58), vertical=True, hinge=0.5),
        ],
        nozzles=[(0.56, 1.42, 5.00, 6.06, -0.53, 0.33), (-1.42, -0.56, 5.00, 6.06, -0.53, 0.33)],
        origin=(0.0, 0.0, -0.10), body_tris=40000, lod1_tris=10000, surface_tris=900, glass_tris=1500,
        closeups={"nose": ((0.0, -4.2, 0.2), (0.8, -0.9, 0.35), 7.0), "tail": ((0.0, 5.0, 0.2), (-0.8, 0.9, 0.5), 8.0)},
        atlas=dict(size=(4096, 2048), cells=cells("su57", [
            (r"^PaletteMaterial00[13]$", "PaletteMaterial001_baseColor.png", (2048, 1120)),
            (r"^PaletteMaterial00[45]$", "PaletteMaterial002_baseColor.png", (2048, 1248)),
        ], [
            ("su57_main_port_paint_top", "su57_main_port_paint_top_baseColor.jpeg", "su57_main_port_paint_top_normal.jpeg", (0, 0, 1024, 2048), 0.5, (0.05, 0.52), [
                # Kanat üstü yıldızları; altındaki blok kamuflaj yeniden kurulur.
                ((96, 546, 139, 623), "rect", (90, 590)), ((139, 546, 152, 616), "rect", (165, 560)),
                ((885, 546, 928, 623), "rect", (932, 590)), ((870, 546, 885, 597), "rect", (850, 560)),
            ]),
            ("su57_main_port_paint_bottom", "su57_main_port_paint_bottom_baseColor.jpeg", "su57_main_port_paint_bottom_normal.jpeg", (1024, 0, 1024, 2048), 0.5, (0.05, 0.52), [
                ((78, 511, 125, 590), "rect", (70, 540)), ((125, 537, 138, 577), "rect", (131, 571)),
                ((886, 511, 946, 590), "rect", (955, 540)),
            ]),
            ("su57_main_port_paint_side", "su57_main_port_paint_side_baseColor.jpeg", "su57_main_port_paint_side_normal.jpeg", (2048, 0, 2048, 256), 0.5, (0.05, 0.52), SU57_NUMBER),
            ("su57_main_stbd_paint_side", "su57_main_stbd_paint_side_baseColor.jpeg", "su57_main_port_paint_side_normal.jpeg", (2048, 256, 2048, 256), 0.5, (0.05, 0.52), SU57_NUMBER),
            ("su57_fin_out_paint_side", "su57_fin_out_paint_side_baseColor.jpeg", "su57_fin_out_paint_side_normal.jpeg", (2048, 512, 1024, 512), 0.4, (0.05, 0.52), [
                ((563, 172, 692, 306), "rect", (620, 322)), ((526, 194, 563, 306), "rect", (545, 322)),
            ]),
            ("su57_fin_in_paint_side", "su57_fin_in_paint_side_baseColor.jpeg", "su57_fin_out_paint_side_normal.jpeg", (3072, 512, 1024, 512), 0.4, (0.05, 0.52), []),
        ])),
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
    # Şimşek (ilk jet) ← "Low-Poly Fighter Jet" — reizergideon, CC BY 4.0. 596 üçgen, 256 px piksel doku.
    "simsek": dict(
        name="Simsek", source="lowpoly-jet/scene.gltf", rotate_z=180.0, length=12.0,
        drop_objects=set(), drop_materials=[r"light_texture"], glass_materials=[],   # seyir ışıkları atılır
        # Kanat, dikey kuyruklar tek parça; yatay stabilizeler ayrı: tümü hareketli (veterin %30'undan döner).
        surfaces=[
            dict(name="Elevon_N", box=(-2.90, -0.75, 3.40, 6.05, -0.90, -0.70), vertical=False, hinge=0.3),
            dict(name="Elevon_P", box=(0.75, 2.90, 3.40, 6.05, -0.90, -0.70), vertical=False, hinge=0.3),
            # İkiz dikey kuyruk tek parça: tümü hareketli dümen (kökten, veterin ortasından döner).
            dict(name="Rudder_N", box=(-0.95, -0.75, 3.15, 5.30, -0.75, 1.32), vertical=True, hinge=0.5),
            dict(name="Rudder_P", box=(0.75, 0.95, 3.15, 5.30, -0.75, 1.32), vertical=True, hinge=0.5),
        ],
        nozzles=[(-0.35, 5.03, -0.85, 0.21), (0.35, 5.03, -0.85, 0.21)],   # çıkış halkası (x, y, z, alev yarıçapı)
        body_tris=None,
        # Yeni boya: kaynağın 256 px piksel dokusu yalnız panel çizgisi ayrıntısı olarak kullanılır (bkz. livery_simsek).
        livery="simsek", livery_size=2048,
        textures=dict(base=("lowpoly-jet/textures/f15_texture.png_baseColor.png", 2048, [])),
    ),
    # Atmaca (hafif süpersonik avcı) ← "MIG-21 Fishbed - cold war era fighter - free" — NETRUNNER_pl, CC BY 4.0.
    # Dosyada üç uçak var (yerde duran + iki uçuş boyası): çöl boyalı ikinci uçuş sürümünün gövdesi, burun konisi,
    # lülesi, kanopisi ve küçük parçaları alınır; pilot, füzeler, depolar, kokpit içi ve iz şeritleri atılır.
    "atmaca": dict(
        name="Atmaca", source="mig21/scene.gltf", rotate_z=90.0, roll=-30.0, length=12.6, part_weld=0.0,   # uçuş sürümü 30° yatık
        keep_objects={"Object_43", "Object_44", "Object_45", "Object_46", "Object_47", "Object_55", "Object_56",
                      "Object_58", "Object_60", "Object_61"},
        drop_objects=set(), drop_materials=[], glass_materials=[r"^glass\.001$"],
        # Kontrol yüzeyleri kaynakta gövdeyle tek kabuk: menteşe hattından kesilir (cut). Stabilizeler tümü hareketli.
        surfaces=[
            dict(name="Aileron_N", box=(-2.80, -1.80, 2.10, 2.60, -0.95, -0.55), vertical=False, hinge=0.0, cut=True),
            dict(name="Aileron_P", box=(1.80, 2.80, 2.10, 2.60, -0.95, -0.55), vertical=False, hinge=0.0, cut=True),
            dict(name="Elevon_N", box=(-1.70, -0.50, 3.00, 6.10, -0.80, -0.52), vertical=False, hinge=0.3, cut=True),
            dict(name="Elevon_P", box=(0.50, 1.70, 3.00, 6.10, -0.80, -0.52), vertical=False, hinge=0.3, cut=True),
            dict(name="Rudder", box=(-0.10, 0.10, 5.55, 6.35, 0.35, 1.32), vertical=True, hinge=0.0, cut=True),
        ],
        nozzles=[(0.0, 5.40, -0.45, 0.28)],   # lüle ağzı (iç yarıçap ~0,38 m)
        body_tris=None,
        closeups={"nose": ((0.0, -3.5, 0.2), (0.8, -0.9, 0.35), 6.0), "tail": ((0.0, 4.2, 0.2), (-0.8, 0.9, 0.5), 6.0)},
        atlas=dict(size=(2048, 2048), cells=[
            dict(mat=r"^mig21_2$", base="mig21/textures/mig21_2_baseColor.png", box=(0, 0, 2048, 2048), mr=(0.0, 0.5), erase=[
                # Bort numarası "350": gövdenin iki yanı ve dikey kuyruğun iki yüzü (saf siyah yazı).
                ((148, 164, 230, 352), "ink"), ((384, 1356, 470, 1544), "ink"),
                ((1572, 146, 1608, 250), "ink"), ((1330, 426, 1366, 540), "ink"),
            ]),
            # Dokusuz malzemeler: dokunun boş sağ alt köşesine (UV kullanmıyor, siyah) 128 px düz renk hücreleri.
            dict(mat=r"^dziob$", color=(0.17, 0.25, 0.03), box=(1280, 1664, 1408, 1792), mr=(0.0, 0.5)),       # burun konisi
            dict(mat=r"^Black_matte$", color=(0.11, 0.11, 0.11), box=(1408, 1664, 1536, 1792), mr=(0.0, 0.8)),
            dict(mat=r"^steel$", color=(0.60, 0.64, 0.68), box=(1536, 1664, 1664, 1792), mr=(0.9, 0.35)),
            dict(mat=r"^metal$", color=(0.82, 0.84, 0.89), box=(1664, 1664, 1792, 1792), mr=(0.8, 0.3)),
            dict(mat=r"^glow$", color=(0.12, 0.09, 0.07), box=(1792, 1664, 1920, 1792), mr=(0.3, 0.6)),        # lüle içi
        ]),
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
    if mesh.has_custom_normals:
        fix_winding(obj)
    bpy.ops.object.mode_set(mode='EDIT')
    bpy.ops.mesh.select_all(action='SELECT')
    bpy.ops.mesh.remove_doubles(threshold=0.0001)
    bpy.ops.object.mode_set(mode='OBJECT')
    if mesh.has_custom_normals:
        bpy.ops.mesh.customdata_custom_splitnormals_clear()


def fix_winding(obj):
    """Çift yüzlü kaynak malzemelerde aynalanmış parçaların yüzleri ters sarılı gelebilir (Unity arka yüzü çizmez):
    sarımı, dosyadaki köşe normallerinin gösterdiği yöne çevirir."""
    mesh = obj.data
    n = len(mesh.loops)
    corner = np.empty(n * 3, np.float32)
    mesh.corner_normals.foreach_get("vector", corner)
    corner = corner.reshape(-1, 3)
    flip = {p.index for p in mesh.polygons
            if float(np.dot(corner[p.loop_start:p.loop_start + p.loop_total].sum(axis=0), p.normal)) < 0}
    if not flip:
        return
    bm = bmesh.new()
    bm.from_mesh(mesh)
    bm.faces.ensure_lookup_table()
    bmesh.ops.reverse_faces(bm, faces=[bm.faces[i] for i in flip])
    bm.to_mesh(mesh)
    bm.free()
    log("ters sarılmış yüz düzeltildi: %s %d/%d" % (obj.name, len(flip), len(mesh.polygons)))


def decimate(obj, target, hold=True):
    tris = tri_count(obj)
    if not target or tris <= target:
        return
    mod = obj.modifiers.new("Decimate", 'DECIMATE')
    mod.decimate_type = 'COLLAPSE'
    mod.ratio = target / tris
    mod.use_collapse_triangulate = True
    if hold and "free" in obj.vertex_groups:
        mod.vertex_group = "free"
    select_only([obj])
    bpy.ops.object.modifier_apply(modifier=mod.name)
    reproject(obj)
    log("decimate %s: %d -> %d tris" % (obj.name, tris, tri_count(obj)))


# ---------------------------------------------------------------- boya izdüşümü

PROJECTIONS = []    # "proj" yüz özniteliğinin gösterdiği kayıtlar: 4x2 izdüşüm matrisi ya da palet hücresi


def fit_projections(obj, spec):
    """Kaynakta boya düz izdüşümle (yan/üst/alt) giydirilmiş: UV = konumun doğrusal fonksiyonu. Her (parça, hücre) için bu
    fonksiyonu bulup saklar; sadeleştirmeden sonra reproject() UV'leri yeniden hesaplar, çizgiler kaymaz.
    Palet parçalarında UV tek bir renk bloğudur. Renk/hücre sınırındaki köşeler sadeleştirmede korunur ("free" = 0)."""
    w, h = spec["atlas"]["size"]
    bm = bmesh.new()
    bm.from_mesh(obj.data)
    uv = bm.loops.layers.uv.active
    cell_layer = bm.faces.layers.int["cell"]
    proj = bm.faces.layers.int.new("proj")
    key = {}
    exact = total = 0
    for comp, _, _ in loose_parts(bm):
        groups = {}
        for f in comp:
            groups.setdefault(f[cell_layer], []).append(f)
        for cell_id, faces in groups.items():
            cell = spec["atlas"]["cells"][cell_id]
            record = None
            if cell.get("metal"):
                x0, y0, x1, y1 = cell["box"]
                record = ("palette", (x0 / w, (x1 - x0) / w / cell["blocks"], cell["blocks"], 1.0 - (y0 + y1) / 2 / h))
            else:
                loops = [l for f in faces for l in f.loops]
                p = np.array([l.vert.co[:] + (1.0,) for l in loops])
                q = np.array([l[uv].uv[:] for l in loops])
                m = np.linalg.lstsq(p, q, rcond=1e-5)[0]
                err = np.percentile(np.abs(p @ m - q) * (w, h), 99)
                total += len(faces)
                if err < 2.0:
                    record = ("plane", m)
                    exact += len(faces)
            PROJECTIONS.append(record)
            for f in faces:
                f[proj] = len(PROJECTIONS)
                key[f.index] = (len(PROJECTIONS), block_of(record, f.loops[0][uv].uv[0]))
    group = obj.vertex_groups.get("free") or obj.vertex_groups.new(name="free")
    deform = bm.verts.layers.deform.verify()
    held = 0
    for v in bm.verts:
        border = len({key[f.index] for f in v.link_faces}) > 1
        held += border
        v[deform][group.index] = 0.0 if border else 1.0
    bm.to_mesh(obj.data)
    bm.free()
    obj.data.update()
    log("boya izdüşümü: %d/%d yüz düz izdüşüm, korunan sınır köşesi %d" % (exact, total, held))


def block_of(record, u):
    if not record or record[0] != "palette":
        return 0
    x0, step, count, _ = record[1]
    return int(min(max((u - x0) / step, 0), count - 1))


def reproject(obj):
    """Sadeleşen yüzlerin UV'lerini saklanan izdüşümden yeniden hesaplar; palet yüzlerini tek renk bloğuna oturtur."""
    attr = obj.data.attributes.get("proj")
    if attr is None or not PROJECTIONS:
        return
    bm = bmesh.new()
    bm.from_mesh(obj.data)
    uv = bm.loops.layers.uv.active
    proj = bm.faces.layers.int["proj"]
    for f in bm.faces:
        record = PROJECTIONS[f[proj] - 1] if f[proj] > 0 else None
        if not record:
            continue
        if record[0] == "plane":
            for l in f.loops:
                p = l.vert.co + obj.location
                l[uv].uv = tuple(np.array((p.x, p.y, p.z, 1.0)) @ record[1])
        else:
            x0, step, count, v = record[1]
            pos = [(l[uv].uv[0] - x0) / step for l in f.loops]
            best = min(pos, key=lambda b: abs(b % 1.0 - 0.5))   # ara değer almamış köşe blok ortasındadır
            u = x0 + (min(max(int(best), 0), count - 1) + 0.5) * step
            for l in f.loops:
                l[uv].uv = (u, v)
    bm.to_mesh(obj.data)
    bm.free()
    obj.data.update()


def lift_parts(obj, boxes):
    """Gövdeye yapışık ince parçaları (pencere, kapı çizgisi) dışarı kaldırır: sadeleşen gövdenin içine gömülmesinler."""
    bm = bmesh.new()
    bm.from_mesh(obj.data)
    count = 0
    for box, dist in boxes:
        for comp, _, _ in parts_in(bm, [box]):
            n = Vector()
            for f in comp:
                n += f.normal * f.calc_area()
            if n.length > 1e-9:
                n.normalize()
                for v in {v for f in comp for v in f.verts}:
                    v.co += n * dist
                count += 1
    bm.to_mesh(obj.data)
    bm.free()
    obj.data.update()
    log("kaldırılan ince parça: %d" % count)


def flatten_parts(obj, boxes):
    """Kaynaktaki sapma köşeleri düzeltir: kutudaki parçaların köşeleri |x| <= sınır olacak şekilde içeri çekilir."""
    bm = bmesh.new()
    bm.from_mesh(obj.data)
    count = 0
    for box, limit in boxes:
        for comp, _, _ in parts_in(bm, [box]):
            for v in {v for f in comp for v in f.verts if abs(v.co.x) > limit}:
                v.co.x = math.copysign(limit, v.co.x)
                count += 1
    bm.to_mesh(obj.data)
    bm.free()
    obj.data.update()
    log("düzleştirilen sapma köşe: %d" % count)


def orient_parts(obj):
    """Kapalı parçaların yüzleri dışa baksın: işaretli hacmi eksi olan (içi dışına dönmüş) parçayı çevirir."""
    bm = bmesh.new()
    bm.from_mesh(obj.data)
    turned = []
    for comp, mn, mx in loose_parts(bm):
        if any(e.is_boundary for f in comp for e in f.edges):
            continue
        c = Vector((mn + mx) / 2)
        vol = 0.0
        for f in comp:
            v = [p.co - c for p in f.verts]
            for i in range(1, len(v) - 1):
                vol += v[0].dot(v[i].cross(v[i + 1])) / 6.0
        if vol < 0:
            bmesh.ops.reverse_faces(bm, faces=comp)
            turned.append("%d yüz (%.2f %.2f %.2f)" % (len(comp), c.x, c.y, c.z))
    bm.to_mesh(obj.data)
    bm.free()
    obj.data.update()
    log("içi dışına dönmüş parça: %d %s" % (len(turned), "; ".join(turned[:12])))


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


def cut_parts(obj, box):
    """Gövdeye kaynaşık yüzeyi kutu sınırlarından keser: kutuya değen yüzler kutunun altı düzlemiyle bölünür, ağırlık
    merkezi kutu içinde kalan yüzler yeni objeye ayrılır (kaynakta ayrı modellenmemiş kanatçık / dümen). Yoksa None."""
    x0, x1, y0, y1, z0, z1 = box
    bm = bmesh.new()
    bm.from_mesh(obj.data)

    def touching():
        out = []
        for f in bm.faces:
            co = [v.co for v in f.verts]
            if (min(c.x for c in co) <= x1 and max(c.x for c in co) >= x0 and min(c.y for c in co) <= y1 and
                    max(c.y for c in co) >= y0 and min(c.z for c in co) <= z1 and max(c.z for c in co) >= z0):
                out.append(f)
        return out

    for co, no in (((x0, 0, 0), (1, 0, 0)), ((x1, 0, 0), (1, 0, 0)), ((0, y0, 0), (0, 1, 0)),
                   ((0, y1, 0), (0, 1, 0)), ((0, 0, z0), (0, 0, 1)), ((0, 0, z1), (0, 0, 1))):
        faces = touching()
        geom = list({e for f in faces for e in f.edges}) + faces + list({v for f in faces for v in f.verts})
        bmesh.ops.bisect_plane(bm, geom=geom, plane_co=co, plane_no=no, dist=1e-5)
    bm.faces.index_update()  # to_mesh yüzleri bu sırayla yazar
    ids = {f.index for f in bm.faces if inside(f.calc_center_median(), f.calc_center_median(), box)}
    bm.to_mesh(obj.data)
    bm.free()
    obj.data.update()
    if not ids:
        return None
    select_only([obj])
    bpy.ops.object.mode_set(mode='EDIT')
    bpy.ops.mesh.select_mode(type='FACE')
    bpy.ops.mesh.select_all(action='DESELECT')
    ebm = bmesh.from_edit_mesh(obj.data)
    ebm.faces.ensure_lookup_table()
    for f in ebm.faces:
        f.select_set(f.index in ids)
    ebm.select_flush_mode()
    bmesh.update_edit_mesh(obj.data)
    before = set(bpy.data.objects)
    bpy.ops.mesh.separate(type='SELECTED')
    new = next(o for o in bpy.data.objects if o not in before)
    bpy.ops.object.mode_set(mode='OBJECT')
    return new


def extract_surface(body_objs, surface):
    """Kontrol yüzeyini ayrı objeye ayırır: kök menteşede, '<ad>_Axis' boşluğu menteşe yönünde 1 m ötede.
    cut=True: yüzey gövdeyle tek parça modellenmiş, kutu sınırlarından kesilir (bkz. cut_parts)."""
    if surface.get("cut"):
        pieces = [p for p in (cut_parts(o, surface["box"]) for o in body_objs) if p]
    else:
        pieces = [p for p in (extract_parts(o, [surface["box"]]) for o in body_objs) if p]
    if not pieces:
        raise RuntimeError("Kontrol yüzeyi bulunamadı: %s (kutuyu kontrol et)" % surface["name"])
    obj = join(pieces, "Ctrl_" + surface["name"])
    mn, mx = world_bounds([obj])
    grown = tuple(v + (1e-3 if i % 2 else -1e-3) for i, v in enumerate(surface["box"]))  # kesik kenar tam sınırda
    if not inside(mn, mx, grown):
        raise RuntimeError("%s kutu dışına taştı: %s %s" % (obj.name, tuple(mn), tuple(mx)))

    a, b = hinge_line(obj, surface["vertical"], surface["hinge"])
    if surface["hinge"] > 0 and surface["vertical"]:
        # Tümü hareketli dikey stabilize: kökten, yüzeyin eğimi boyunca (geriye yatmadan) döner.
        pivot, axis = a, Vector((b.x - a.x, 0.0, b.z - a.z)).normalized()
    elif surface["hinge"] > 0:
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


def extract_prop(body_objs, prop, blade_tris=None):
    """Pervaneyi gövdeden ayırır: '<ad>_Hub' (göbek, hep görünür) ve '<ad>_Blades' (palalar; Unity'de yüksek devirde
    yerlerini dönme diski alır). İkisinin de kökü göbeğin merkezinde, dönme ekseni Y (Unity Z)."""
    hub = []
    for o in body_objs:
        bm = bmesh.new()
        bm.from_mesh(o.data)
        hub += [(mn, mx) for _, mn, mx in parts_in(bm, [prop["hub"]])]
        bm.free()
    if not hub:
        raise RuntimeError("Pervane göbeği bulunamadı: " + prop["name"])
    mn = np.min([h[0] for h in hub], axis=0)
    mx = np.max([h[1] for h in hub], axis=0)
    # Göbek ayrı: palalarla birlikte sadeleşirse küçük olduğu için ezilir.
    hubs = [p for p in (extract_parts(o, [prop["hub"]]) for o in body_objs) if p]
    blades = [p for p in (extract_parts(o, [prop["blades"]]) for o in body_objs) if p]
    if not blades:
        raise RuntimeError("Pervane palası bulunamadı: " + prop["name"])
    blade = join(blades, prop["name"] + "_Blades")
    if blade_tris:
        decimate(blade, blade_tris)
    pivot = Vector(((mn[0] + mx[0]) / 2, (mn[1] + mx[1]) / 2, (mn[2] + mx[2]) / 2))
    out = [join(hubs, prop["name"] + "_Hub"), blade]
    for obj in out:
        obj.data.transform(Matrix.Translation(-pivot))
        obj.location = pivot
    r = np.array([v.co[:] for v in blade.data.vertices])
    log("%s: %d tris, göbek (%.3f, %.3f, %.3f), yarıçap %.2f" % (
        prop["name"], sum(tri_count(o) for o in out), pivot.x, pivot.y, pivot.z, np.hypot(r[:, 0], r[:, 2]).max()))
    return out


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
    if mode == "rect":
        sx, sy = extra
        sub[:] = np.median(arr[sy - 2:sy + 3, sx - 2:sx + 3, :3].reshape(-1, 3), axis=0)
        return
    if mode == "flat":
        mask = sub.min(axis=2) > extra
        fill = np.median(sub[~mask], axis=0)
        sub[_dilate(_dilate(mask)) & (sub.min(axis=2) > fill.min() + 0.02)] = fill
        return
    if mode == "stroke":
        ax, ay, aw, bx, by, bw, sx, sy = extra
        col = np.median(arr[sy - 1:sy + 2, sx - 1:sx + 2, :3].reshape(-1, 3), axis=0)
        ys, xs = np.mgrid[y0:y1, x0:x1].astype(np.float32)
        t = (xs - ax) / (bx - ax)
        cover = np.clip((aw + t * (bw - aw)) / 2 - np.abs(ys - (ay + t * (by - ay))) + 0.5, 0.0, 1.0)
        cover[(t < 0) | (t > 1)] = 0.0
        sub[:] = sub * (1 - cover[..., None]) + col * cover[..., None]
        return
    if mode == "ink":
        bg = np.zeros_like(bg)
    if (~bg).sum() < 16:
        return
    ref = np.median(sub[~bg], axis=0)
    if mode == "bright":
        sat = sub.max(axis=2) - sub.min(axis=2)
        mask = ((sat > 0.15) | (lum > 0.5)) & ~bg
    elif mode == "ink":
        mask = lum < (extra if extra is not None else 0.12)
        ref = np.median(sub[~mask], axis=0)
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


def upscale(arr, size):
    """En yakın komşu büyütme: palet dokularındaki (renk başına 4x4 piksel) blokları mip/sıkıştırmaya dayanıklı yapar."""
    h, w = arr.shape[:2]
    ys = (np.arange(size[1]) * h // size[1]).astype(int)
    xs = (np.arange(size[0]) * w // size[0]).astype(int)
    return arr[ys][:, xs]


def compose_atlas(spec, out_dir):
    """Kaynağın parça parça dokularını tek base / normal / metal atlasına dizer. Hücre kenarları komşuya 16 px uzatılır
    (uzak mip seviyelerinde renk sızmasın). Metal haritası çeyrek çözünürlükte: yalnız düz değerler taşır."""
    name = spec["name"]
    w, h = spec["atlas"]["size"]
    out = {"Base": np.zeros((h, w, 4), np.float32), "MetalSmooth": np.zeros((h // 4, w // 4, 4), np.float32)}
    out["Base"][:] = (0.5, 0.5, 0.5, 1.0)
    if any(cell.get("normal") for cell in spec["atlas"]["cells"]):
        out["Normal"] = np.zeros((h, w, 4), np.float32)
        out["Normal"][:] = (0.5, 0.5, 1.0, 1.0)
    else:
        # Normal haritası yok: düz bir harita yazmak bellek harcar; eskisi kalmışsa sil (Unity onu kullanırdı).
        stale = os.path.join(out_dir, "T_%s_Normal.png" % name)
        for p in (stale, stale + ".meta"):
            if os.path.exists(p):
                os.remove(p)
    layers = []
    for cell in spec["atlas"]["cells"]:
        x0, y0, x1, y1 = cell["box"]
        size = (x1 - x0, y1 - y0)
        if cell.get("color"):
            # Dokusuz (düz renkli) kaynak malzeme: hücre tek renk, UV'ler hücre ortasında (bkz. remap_uvs).
            base = np.empty((size[1], size[0], 4), np.float32)
            base[:] = tuple(cell["color"]) + (1.0,)
        else:
            base = load_pixels(os.path.join(DOWNLOADS, cell["base"]))
        for item in cell.get("erase", []):
            erase(base, item[0], item[1], item[2] if len(item) > 2 else None)
        base[..., 3] = 1.0
        if spec["atlas"].get("lift_black"):
            # Neredeyse saf siyah boya ekranda şekilsiz bir leke olur: koyu tonları antrasite kaldır, açıklara dokunma.
            lum = base[..., :3] @ np.array([0.299, 0.587, 0.114], np.float32)
            base[..., :3] += (spec["atlas"]["lift_black"] * (1.0 - np.clip((lum - 0.10) / 0.20, 0.0, 1.0)))[..., None]
        if (base.shape[1], base.shape[0]) != size:
            base = upscale(base, size)
        layers.append(("Base", base, cell["box"]))
        if cell.get("normal"):
            nrm = load_pixels(os.path.join(DOWNLOADS, cell["normal"]))
            nrm[..., :2] = (nrm[..., :2] - 0.5) * cell.get("normal_scale", 1.0) + 0.5  # glTF normalTexture.scale
            nrm[..., 3] = 1.0
            if (nrm.shape[1], nrm.shape[0]) != size:
                raise RuntimeError("Normal boyutu hücreyle uyuşmuyor: " + cell["normal"])
            layers.append(("Normal", nrm, cell["box"]))
        small = (size[0] // 4, size[1] // 4)
        if cell.get("metal"):
            ms = upscale(metal_smooth(load_pixels(os.path.join(DOWNLOADS, cell["metal"]))), small)
        else:
            m, r = cell["mr"]
            ms = np.empty((small[1], small[0], 4), np.float32)
            ms[:] = (m, m, m, 1.0 - r)
        layers.append(("MetalSmooth", ms, tuple(v // 4 for v in cell["box"])))
    for pad in (16, 0):
        for kind, img, (x0, y0, x1, y1) in layers:
            dst = out[kind]
            p = pad if kind != "MetalSmooth" else pad // 4
            ax0, ay0, ax1, ay1 = max(0, x0 - p), max(0, y0 - p), min(dst.shape[1], x1 + p), min(dst.shape[0], y1 + p)
            ys = np.clip(np.arange(ay0, ay1) - y0, 0, img.shape[0] - 1)
            xs = np.clip(np.arange(ax0, ax1) - x0, 0, img.shape[1] - 1)
            dst[ay0:ay1, ax0:ax1] = img[ys][:, xs]
    written = {}
    for kind, arr in out.items():
        path = os.path.join(out_dir, "T_%s_%s.png" % (name, kind))
        save_pixels(arr, path, None)
        written[{"Base": "base", "Normal": "normal", "MetalSmooth": "metal"}[kind]] = path
    return written


def process_textures(spec, out_dir):
    if "atlas" in spec:
        return compose_atlas(spec, out_dir)
    name = spec["name"]
    written = {}
    for kind, (rel, size, erase_list) in spec["textures"].items():
        arr = load_pixels(os.path.join(DOWNLOADS, rel))
        if kind == "base":
            for item in erase_list or []:
                erase(arr, item[0], item[1], item[2] if len(item) > 2 else None)
            arr[..., 3] = 1.0
            suffix = "Base"
            if spec.get("pixel_art") and size and size != arr.shape[1]:
                # Piksel boyalı doku: en yakın komşuyla büyüt (bilinear büyütme pikselleri bulanıklaştırır).
                arr = upscale(arr, (size, size))
                size = None
        elif kind == "normal":
            suffix = "Normal"
        else:
            arr = metal_smooth(arr)
            suffix = "MetalSmooth"
        path = os.path.join(out_dir, "T_%s_%s.png" % (name, suffix))
        save_pixels(arr, path, size)
        written[kind] = path
    return written


# ---------------------------------------------------------------- yeni boya (livery)

def _smooth(e0, e1, x):
    t = np.clip((x - e0) / (e1 - e0), 0.0, 1.0)
    return t * t * (3.0 - 2.0 * t)


def _in_polygon(px, py, poly):
    """Çift-tek kuralıyla nokta-çokgen testi (numpy, vektörel)."""
    inside_ = np.zeros(px.shape, bool)
    n = len(poly)
    for i in range(n):
        (x0, y0), (x1, y1) = poly[i], poly[(i + 1) % n]
        cross = ((y0 > py) != (y1 > py)) & (px < (x1 - x0) * (py - y0) / (y1 - y0 + 1e-12) + x0)
        inside_ ^= cross
    return inside_


def livery_simsek(pos, nrm, src, hp):
    """Şimşek: modern iki tonlu gri (üst koyu, alt açık) + üstte köşeli splinter kamuflaj, koyu radom, altın tonlu koyu
    kanopi, titanyum lüleler; ad gereği amber şimşek: dikey kuyruklarda şimşek, kanat uçlarında şerit. Gerçek nişan yok."""
    x, y, z = pos[..., 0], pos[..., 1], pos[..., 2]
    ax, nz = np.abs(x), nrm[..., 2]
    light = np.array((0.60, 0.63, 0.67), np.float32)
    mid = np.array((0.35, 0.38, 0.42), np.float32)
    dark = np.array((0.25, 0.28, 0.32), np.float32)
    # Splinter: planformda (|x|, y) sabit tohumlu Voronoi hücreleri; köşeli, simetrik lekeler.
    rng = np.random.default_rng(11)
    seeds = np.column_stack((rng.uniform(0.0, 4.3, 16), rng.uniform(-6.2, 6.2, 16)))
    tones = rng.random(16) < 0.45
    d = (ax[..., None] - seeds[:, 0]) ** 2 + ((y[..., None] - seeds[:, 1]) * 0.8) ** 2
    darkcell = tones[np.argmin(d, axis=-1)]
    top = np.where(darkcell[..., None], dark, mid)
    upper = _smooth(-0.32, -0.18, nz)[..., None]           # alt yüzey açık gri, kenar keskin
    col = light * (1.0 - upper) + top * upper
    metal = np.full(y.shape, 0.08, np.float32)
    smooth = np.full(y.shape, 0.42, np.float32)            # saten boya

    radome = _smooth(-4.55, -4.75, y)[..., None]           # burun ucu koyu kompozit
    col = col * (1.0 - radome) + np.array((0.17, 0.18, 0.20), np.float32) * radome

    src_lum = src[..., :3] @ np.array((0.299, 0.587, 0.114), np.float32)
    canopy = (src_lum > 0.62) & (y > -4.4) & (y < -0.7) & (z > -0.45) & (nz > -0.2) & (ax < 0.5)
    col[canopy] = (0.12, 0.10, 0.06)
    metal[canopy], smooth[canopy] = 0.35, 0.92

    nozzle = (y > 4.45) & (np.hypot(ax - 0.35, z + 0.85) < 0.33)
    col[nozzle] = (0.22, 0.22, 0.25)
    metal[nozzle], smooth[nozzle] = 0.85, 0.55

    amber = np.array((1.0, 0.68, 0.08), np.float32)
    # Dikey kuyruk: (y, z) düzleminde ok başlı şimşek (kuyruğun okuna uyacak şekilde geriye eğik).
    fin = (ax > 0.74) & (ax < 0.96) & (z > -0.35) & (np.abs(nrm[..., 0]) > 0.6)
    bolt = [(4.15, 1.12), (3.95, 0.62), (4.20, 0.66), (3.92, 0.02), (4.62, 0.78), (4.36, 0.74), (4.68, 1.12)]
    fin_bolt = fin & _in_polygon(y, z, bolt)
    col[fin_bolt] = amber
    metal[fin_bolt], smooth[fin_bolt] = 0.0, 0.5
    # Kanat ucu: üstte ve altta 0,35 m amber şerit, iç kenarda ince koyu çizgi.
    wing = (np.abs(nz) > 0.5) & (z > -0.75) & (z < -0.35)
    tip = wing & (ax > 3.72)
    edge = wing & (ax > 3.64) & (ax <= 3.72)
    col[tip] = amber
    col[edge] = (0.12, 0.12, 0.13)

    detail = np.clip(1.0 + 1.3 * hp, 0.78, 1.22)[..., None]  # eski dokudaki panel çizgileri ince ayrıntı olarak kalır
    keep_flat = canopy | fin_bolt | tip
    col = np.where(keep_flat[..., None], col, col * detail)
    return np.clip(col, 0.0, 1.0), metal, smooth


LIVERIES = {"simsek": livery_simsek}


def bake_livery(spec, objs, out_dir):
    """Modele çakışmasız yeni UV açar (Smart UV) ve boyayı 3B konuma göre yeni dokuya pişirir: her doku pikseli için
    dünya konumu, yüzey normali ve eski UV'den örneklenen kaynak renk hesaplanır; boya fonksiyonu rengi verir.
    Kaynak dokudaki panel çizgileri yüksek geçiren süzgeçle ayrıntı olarak taşınır."""
    name = spec["name"]
    size = spec["livery_size"]
    for o in objs:
        o.data.uv_layers.new(name="src", do_init=True)
        o.data.uv_layers.active = o.data.uv_layers[0]
    select_only(objs)
    bpy.ops.object.mode_set(mode='EDIT')
    bpy.ops.mesh.select_all(action='SELECT')
    bpy.ops.uv.smart_project(angle_limit=math.radians(60), island_margin=0.006, area_weight=0.0, correct_aspect=True)
    bpy.ops.object.mode_set(mode='OBJECT')

    pos = np.zeros((size, size, 3), np.float32)
    nrm = np.zeros((size, size, 3), np.float32)
    suv = np.zeros((size, size, 2), np.float32)
    owner = np.full((size, size), -1, np.int32)
    for oi, o in enumerate(objs):
        mesh = o.data
        mesh.calc_loop_triangles()
        mw = o.matrix_world
        rot = mw.to_3x3()
        new_uv, old_uv = mesh.uv_layers[0].data, mesh.uv_layers["src"].data
        for tri in mesh.loop_triangles:
            P = np.array([(mw @ mesh.vertices[v].co)[:] for v in tri.vertices], np.float32)
            N = np.array((rot @ tri.normal).normalized()[:], np.float32)
            T = np.array([new_uv[l].uv[:] for l in tri.loops], np.float32) * size
            T[:, 1] = size - T[:, 1]
            S = np.array([old_uv[l].uv[:] for l in tri.loops], np.float32)
            x0, y0 = np.floor(T.min(axis=0)).astype(int) - 1
            x1, y1 = np.ceil(T.max(axis=0)).astype(int) + 1
            x0, y0, x1, y1 = max(x0, 0), max(y0, 0), min(x1, size), min(y1, size)
            if x1 <= x0 or y1 <= y0:
                continue
            gx, gy = np.meshgrid(np.arange(x0, x1) + 0.5, np.arange(y0, y1) + 0.5)
            (ax_, ay), (bx, by), (cx, cy) = T
            den = (by - cy) * (ax_ - cx) + (cx - bx) * (ay - cy)
            if abs(den) < 1e-9:
                continue
            w0 = ((by - cy) * (gx - cx) + (cx - bx) * (gy - cy)) / den
            w1 = ((cy - ay) * (gx - cx) + (ax_ - cx) * (gy - cy)) / den
            w2 = 1.0 - w0 - w1
            m = (w0 >= -0.02) & (w1 >= -0.02) & (w2 >= -0.02)
            if not m.any():
                continue
            W = np.stack((w0, w1, w2), -1)[m]
            sl = (slice(y0, y1), slice(x0, x1))
            pos[sl][m] = W @ P
            nrm[sl][m] = N
            suv[sl][m] = W @ S
            owner[sl][m] = oi
    covered = owner >= 0
    log("boya pişirme: %%%.1f doku pikseli kullanılıyor" % (covered.mean() * 100))
    # Ada kenarlarını 8 px taşır: uzak mip seviyelerinde boşluk rengi sızmasın.
    for _ in range(8):
        grow = ~covered
        for dy, dx in ((1, 0), (-1, 0), (0, 1), (0, -1)):
            src_c = np.roll(covered, (dy, dx), (0, 1))
            take = grow & src_c
            if take.any():
                for arr in (pos, nrm, suv):
                    arr[take] = np.roll(arr, (dy, dx), (0, 1))[take]
                owner[take] = np.roll(owner, (dy, dx), (0, 1))[take]
                covered = covered | take
                grow = ~covered

    src = load_pixels(os.path.join(DOWNLOADS, spec["textures"]["base"][0]))
    lum = src[..., :3] @ np.array((0.299, 0.587, 0.114), np.float32)
    k = 2
    pad = np.pad(lum, k, mode='edge')
    blur = sum(pad[k + dy:k + dy + lum.shape[0], k + dx:k + dx + lum.shape[1]] for dy in range(-k, k + 1) for dx in range(-k, k + 1))
    blur /= (2 * k + 1) ** 2
    hp_src = lum - blur
    h, w = lum.shape
    cols = np.clip((suv[..., 0] * w).astype(int), 0, w - 1)
    rows = np.clip(((1.0 - suv[..., 1]) * h).astype(int), 0, h - 1)
    src_px = src[rows, cols]
    hp = hp_src[rows, cols]

    col, metal, smooth = LIVERIES[spec["livery"]](pos, nrm, src_px, hp)
    base = np.ones((size, size, 4), np.float32)
    base[..., :3] = col
    base[~covered, :3] = 0.3
    ms = np.ones((size, size, 4), np.float32)
    ms[..., 0] = ms[..., 1] = ms[..., 2] = metal
    ms[..., 3] = smooth
    for o in objs:
        o.data.uv_layers.remove(o.data.uv_layers["src"])
    written = {}
    path = os.path.join(out_dir, "T_%s_Base.png" % name)
    save_pixels(base, path, None)
    written["base"] = path
    path = os.path.join(out_dir, "T_%s_MetalSmooth.png" % name)
    save_pixels(ms[::4, ::4].copy(), path, None)   # metal/pürüzsüzlük düz bölgeler: çeyrek çözünürlük yeter
    written["metal"] = path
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

def remap_uvs(obj, spec):
    """Çok dokulu modeli tek dokuya indirir: 'atlas' hücresi olan malzemenin UV'leri o hücreye sıkıştırılır."""
    mats = [m.name for m in obj.data.materials if m]
    layer = obj.data.uv_layers[0] if obj.data.uv_layers else obj.data.uv_layers.new(name="UVMap")
    uv = np.empty(len(layer.data) * 2, dtype=np.float32)
    layer.data.foreach_get("uv", uv)
    uv = uv.reshape(-1, 2)
    if "atlas" not in spec:
        return
    w, h = spec["atlas"]["size"]
    for cell in spec["atlas"]["cells"]:
        x0, y0, x1, y1 = cell["box"]
        if any(re.search(cell["mat"], m) for m in mats) and cell.get("color"):
            # Düz renk: bütün UV'ler hücrenin ortasına (kenardaki komşu renk uzak mip'lerde sızmasın).
            uv[:, 0] = (x0 + x1) / 2 / w
            uv[:, 1] = 1.0 - (y0 + y1) / 2 / h
            layer.data.foreach_set("uv", uv.ravel())
            attr = obj.data.attributes.new("cell", 'INT', 'FACE')
            attr.data.foreach_set("value", np.full(len(obj.data.polygons), spec["atlas"]["cells"].index(cell), np.int32))
            return
        if any(re.search(cell["mat"], m) for m in mats):
            out = ((uv < -0.01) | (uv > 1.01)).any(axis=1).mean()
            if out > 0:
                log("uyarı: %s UV'lerinin %%%.1f'i 0-1 dışında, kenara kırpılıyor" % (obj.name, out * 100))
            uv = np.clip(uv, 0.0, 1.0)
            uv[:, 0] = (x0 + uv[:, 0] * (x1 - x0)) / w
            uv[:, 1] = 1.0 - (y0 + (1.0 - uv[:, 1]) * (y1 - y0)) / h
            layer.data.foreach_set("uv", uv.ravel())
            attr = obj.data.attributes.new("cell", 'INT', 'FACE')
            attr.data.foreach_set("value", np.full(len(obj.data.polygons), spec["atlas"]["cells"].index(cell), np.int32))
            return
    raise RuntimeError("Atlas hücresi yok: %s (%s)" % (obj.name, mats))


def load_model(spec):
    """Kaynağı açar, gereksizleri atar, oyun çerçevesine getirir. (gövde objeleri, cam objeleri, min, max) döndürür."""
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.gltf(filepath=os.path.join(DOWNLOADS, spec["source"]))
    meshes = [o for o in bpy.context.scene.objects if o.type == 'MESH']
    log("içe aktarıldı: %d mesh, %d tris" % (len(meshes), sum(tri_count(o) for o in meshes)))

    body, glass, dropped = [], [], 0
    keep = spec.get("keep_objects")  # dosyada birden çok uçak/sürüm varsa: yalnız bunlar kalır
    for o in meshes:
        mats = [m.name for m in o.data.materials if m]
        if (keep and o.name not in keep) or o.name in spec["drop_objects"] or any(matches(m, spec["drop_materials"]) for m in mats):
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
    # pitch: yerde kuyruk tekerleği üstünde duran modelin burnunu uçuş duruşuna indirir (derece).
    # roll: uçuş pozunda yatırılmış kaynağı düzeltir (derece, burun ekseni etrafında).
    rot = (Matrix.Rotation(math.radians(spec.get("roll", 0.0)), 4, 'Y') @
           Matrix.Rotation(math.radians(spec.get("pitch", 0.0)), 4, 'X') @ Matrix.Rotation(math.radians(spec["rotate_z"]), 4, 'Z'))
    for o in body:
        remap_uvs(o, spec)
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
    if spec.get("join_first"):
        # Dışa aktarıcı gövdeyi rastgele 65k köşelik dilimlere bölmüş: parçalar ancak birleşince bütün olur.
        body = [join(body, "Body")]
    return body, glass, mn, mx


def build(aircraft_id, preview_prefix=None):
    spec = SPECS[aircraft_id]
    name = spec["name"]
    out_dir = os.path.join(UNITY_ART, name)
    os.makedirs(out_dir, exist_ok=True)
    body, glass, mn, mx = load_model(spec)
    size = mx - mn

    # Parça işleri birleştirmeden önce, obje obje: kaynak modelin ayrı parçaları (kapak, bölme, stabilize)
    # komşu kabuğa kaynamadan seçilebilsin.
    for o in body:
        weld(o, spec.get("part_weld", 0.002), quiet=True)
    if spec.get("delete_boxes"):
        boxes = spec["delete_boxes"]
        if spec.get("symmetric_delete"):
            boxes = boxes + [(-b[1], -b[0]) + tuple(b[2:]) for b in boxes]
        tris = sum(remove_parts(o, boxes) for o in body)
        log("kapak/bölme silindi: %d tris" % tris)
    if spec.get("flatten"):
        for o in body:
            flatten_parts(o, spec["flatten"])
    if spec.get("lift"):
        for o in body:
            lift_parts(o, spec["lift"])
    if "atlas" in spec:
        for o in body:
            orient_parts(o)
            fit_projections(o, spec)
    surfaces = [extract_surface(body, s) for s in spec.get("surfaces", [])]
    props = [o for p in spec.get("props", []) for o in extract_prop(body, p, spec.get("prop_tris"))]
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
    for o in surfaces:
        weld(o, spec.get("weld", 0.001), quiet=True)
        decimate(o, spec.get("surface_tris"))
    for o in parts[1:]:
        decimate(o, spec.get("glass_tris"))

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
        decimate(lod1, spec["lod1_tris"], hold=False)    # uzakta boya sınırı seçilmez: köşe kilidi gerekmez
        parts.append(lod1)
    parts += surfaces + props
    # Yuvarlanma/yunuslama ekseni: yüksek kuyruk yüzünden sınır kutusunun ortası gövdenin üstünde kalabilir.
    if spec.get("origin"):
        shift = -Vector(spec["origin"])
        for o in parts:
            if o in surfaces or o in props:
                o.location += shift
            else:
                o.data.transform(Matrix.Translation(shift))
        for o in bpy.context.scene.objects:
            if o.type == 'EMPTY' and o.parent is None:
                o.location += shift
        bpy.context.view_layer.update()
    for o in parts:
        select_only([o])
        bpy.ops.object.shade_smooth_by_angle(angle=math.radians(40))
        log("%s: %d tris, %d vert" % (o.name, tri_count(o), len(o.data.vertices)))

    if spec.get("livery"):
        textures = bake_livery(spec, [o for o in parts if o.name != "Glass" and not o.name.endswith("_LOD1")], out_dir)
    else:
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
