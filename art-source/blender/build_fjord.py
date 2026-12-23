"""
Buzul Fiyortu haritası: Blender ile kodla üretilen fiyort arazisi, köy, deniz feneri, buzdağları ve bölüm rotaları.

Çalıştırma (açık bir Blender penceresi varken de ayrı, arka plan süreci olarak çalışır):
  blender -b --factory-startup --python art-source/blender/build_fjord.py -- [--preview <png öneki>] [--no-export]

Çıktılar
  UcakOyunu/Assets/_Game/Art/Maps/BuzulFiyortu/
    BuzulFiyortu.fbx    arazi parçaları (LOD0/LOD1), ağaçlar, köy, pencereler, fener, buzdağları, buz parçaları.
                        Vertex rengi = albedo (sRGB), alfa = parlaklık; UV0 = (pişmiş güneş görünürlüğü, ortam kapanması).
    Fjord_Height.bytes  641 x 641 uint16 yükseklik: h = v / 20 - 100 (m). Satır = kuzeye (z), sütun = doğuya (x).
    Fjord_Meta.json     güneş yönü, önemli noktalar ve bölüm rotaları (halkalar, yarış turu, dogfight alanı).
  art-source/blender/fjord/BuzulFiyortu.blend  (git dışı; açık Blender'da incelemek için)

Koordinatlar: Unity'deki gibi x = doğu, z = kuzey, y = yukarı. Blender sahnesinde x = doğu, y = kuzey, z = yukarı.
Unity FBX'i (-x, z, -y) olarak okur; dışa aktarırken nesneler z etrafında 180 derece çevrilip geri alınır.
Arazi 12 x 12 km, 5 x 5 parça (2,4 km). Oynanan bölge x = -1200..3600 sütunlarıdır (en ince ızgara); batı ve doğu
sütunları ufuk dağlarıdır, daha kaba ızgarayla. Deniz seviyesi 0.
"""

import bpy
import json
import math
import os
import sys
import time

import numpy as np

T0 = time.time()
ARGS = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []


def arg(name, default=None):
    if name not in ARGS:
        return default
    i = ARGS.index(name)
    if i + 1 < len(ARGS) and not ARGS[i + 1].startswith("--"):
        return ARGS[i + 1]
    return True


def log(msg):
    print(f"[fiyort {time.time() - T0:6.1f}s] {msg}", flush=True)


ROOT = os.path.abspath(os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", ".."))
OUT = os.path.join(ROOT, "UcakOyunu", "Assets", "_Game", "Art", "Maps", "BuzulFiyortu")
BLEND = os.path.join(ROOT, "art-source", "blender", "fjord", "BuzulFiyortu.blend")
PREVIEW = arg("--preview")
EXPORT = not arg("--no-export", False)

EXT = 6000.0                 # haritanın yarı genişliği (m)
N = 641                      # ızgara: 18.75 m aralık
STEP = 2 * EXT / (N - 1)
CHUNKS = 5                   # 5 x 5 parça, her biri 2.4 km
CELLS = (N - 1) // CHUNKS    # parça başına 128 hücre


def chunk_lods(ix):
    """Sütuna göre (adım, ad) listesi: oynanan iki sütun en ince, yanları orta, en batı kaba."""
    if ix in (2, 3):
        return [(1, "L0"), (2, "L1")]
    if ix in (1, 4):
        return [(2, "L0"), (4, "L1")]
    return [(4, "L0")]
WATER = 0.0
HEIGHT_SCALE, HEIGHT_OFFSET = 20.0, 100.0
SUN_EULER = (32.0, -50.0)    # Unity güneş açısı (x = yükseklik, y = yön); gündüz önayarıyla aynı olmalı

xs = np.linspace(-EXT, EXT, N)
X, Z = np.meshgrid(xs, xs)   # [iz, ix]: satır = z (güney → kuzey), sütun = x (batı → doğu)


# ---------------------------------------------------------------- yardımcılar

def smoothstep(e0, e1, x):
    t = np.clip((x - e0) / (e1 - e0), 0.0, 1.0)
    return t * t * (3.0 - 2.0 * t)


def lerp(a, b, t):
    """Doğrusal karışım; a veya b renk (son boyut 3) ise t her piksel için renk kanallarına yayılır."""
    t = np.asarray(t, float)
    a = np.asarray(a, float)
    b = np.asarray(b, float)
    color = (a.ndim and a.shape[-1] == 3) or (b.ndim and b.shape[-1] == 3)
    if color and (t.ndim == 0 or t.shape[-1] != 3):
        t = t[..., None]
    return a + (b - a) * t


def smin(a, b, k):
    h = np.clip(0.5 + 0.5 * (b - a) / k, 0.0, 1.0)
    return b + (a - b) * h - k * h * (1.0 - h)


class Perlin:
    def __init__(self, seed):
        rng = np.random.default_rng(seed)
        p = rng.permutation(256)
        self.p = np.concatenate([p, p]).astype(np.int64)
        a = rng.random(256) * 2 * np.pi
        self.gx, self.gy = np.cos(a), np.sin(a)

    def __call__(self, x, y):
        x = np.asarray(x, float)
        y = np.asarray(y, float)
        x0, y0 = np.floor(x), np.floor(y)
        fx, fy = x - x0, y - y0
        xi, yi = x0.astype(np.int64) & 255, y0.astype(np.int64) & 255
        xi1, yi1 = (xi + 1) & 255, (yi + 1) & 255
        p = self.p

        def g(ix, iy, dx, dy):
            h = p[p[ix] + iy] & 255
            return self.gx[h] * dx + self.gy[h] * dy

        n00, n10 = g(xi, yi, fx, fy), g(xi1, yi, fx - 1, fy)
        n01, n11 = g(xi, yi1, fx, fy - 1), g(xi1, yi1, fx - 1, fy - 1)
        u = fx * fx * fx * (fx * (fx * 6 - 15) + 10)
        v = fy * fy * fy * (fy * (fy * 6 - 15) + 10)
        a = n00 + u * (n10 - n00)
        b = n01 + u * (n11 - n01)
        return (a + v * (b - a)) * 1.4


def fbm(noise, x, y, octaves, lac=2.0, gain=0.5):
    total, amp, f, norm = 0.0, 1.0, 1.0, 0.0
    for o in range(octaves):
        total = total + amp * noise(x * f + o * 17.31, y * f - o * 9.17)
        norm += amp
        amp *= gain
        f *= lac
    return total / norm


def ridged(noise, x, y, octaves, lac=2.0, gain=0.5):
    total, amp, f, norm = 0.0, 0.5, 1.0, 0.0
    weight = np.ones_like(np.asarray(x, float))
    for o in range(octaves):
        n = 1.0 - np.abs(noise(x * f + o * 31.7, y * f + o * 11.3))
        n = n * n * weight
        weight = np.clip(n * 2.0, 0.0, 1.0)
        total = total + n * amp
        norm += amp
        amp *= gain
        f *= lac
    return total / norm


def sample(grid, x, z):
    """Izgarada çift doğrusal örnek (x, z dünya metresi)."""
    fx = np.clip((np.asarray(x, float) + EXT) / STEP, 0, N - 1.0001)
    fz = np.clip((np.asarray(z, float) + EXT) / STEP, 0, N - 1.0001)
    ix, iz = fx.astype(np.int64), fz.astype(np.int64)
    tx, tz = fx - ix, fz - iz
    if grid.ndim == 3:
        tx, tz = tx[..., None], tz[..., None]
    a = grid[iz, ix] * (1 - tx) + grid[iz, ix + 1] * tx
    b = grid[iz + 1, ix] * (1 - tx) + grid[iz + 1, ix + 1] * tx
    return a * (1 - tz) + b * tz


def catmull(points, samples):
    P = np.asarray(points, float)
    P = np.vstack([2 * P[0] - P[1], P, 2 * P[-1] - P[-2]])
    out, seg, ts = [], [], []
    for i in range(1, len(P) - 2):
        p0, p1, p2, p3 = P[i - 1], P[i], P[i + 1], P[i + 2]
        for k in range(samples):
            t = k / samples
            out.append(0.5 * (2 * p1 + (-p0 + p2) * t + (2 * p0 - 5 * p1 + 4 * p2 - p3) * t * t
                              + (-p0 + 3 * p1 - 3 * p2 + p3) * t * t * t))
            seg.append(i - 1)
            ts.append(t)
    out.append(P[-2])
    seg.append(len(points) - 2)
    ts.append(1.0)
    return np.array(out), np.array(seg), np.array(ts)


class Channel:
    """Kontrol noktaları (x, z, taban yüksekliği, taban yarı genişliği, duvar dikliği) → yoğun eğri + mesafe alanı."""

    def __init__(self, name, cps, samples=16, reach=1400.0):
        self.name = name
        cps = np.asarray(cps, float)
        dense, seg, ts = catmull(cps[:, :2], samples)
        nxt = np.minimum(seg + 1, len(cps) - 1)
        self.pts = dense
        self.att = cps[seg, 2:] * (1 - ts)[:, None] + cps[nxt, 2:] * ts[:, None]
        steps = np.linalg.norm(np.diff(dense, axis=0), axis=1)
        self.arc = np.concatenate([[0.0], np.cumsum(steps)])
        self.length = self.arc[-1]

        far = 1e5
        best = np.full(X.shape, far * far)
        # Erişim dışı hücreler: profil çok yüksek kalır (oyma yok)
        self.floor = np.zeros(X.shape)
        self.w0 = np.zeros(X.shape)
        self.A = np.ones(X.shape)
        self.s = np.zeros(X.shape)
        for i in range(len(dense) - 1):
            a, b = dense[i], dense[i + 1]
            i0 = max(0, int((min(a[0], b[0]) - reach + EXT) / STEP))
            i1 = min(N, int((max(a[0], b[0]) + reach + EXT) / STEP) + 2)
            j0 = max(0, int((min(a[1], b[1]) - reach + EXT) / STEP))
            j1 = min(N, int((max(a[1], b[1]) + reach + EXT) / STEP) + 2)
            if i0 >= i1 or j0 >= j1:
                continue
            xw, zw = X[j0:j1, i0:i1], Z[j0:j1, i0:i1]
            ab = b - a
            l2 = max(float(ab @ ab), 1e-6)
            t = np.clip(((xw - a[0]) * ab[0] + (zw - a[1]) * ab[1]) / l2, 0.0, 1.0)
            d2 = (xw - a[0] - t * ab[0]) ** 2 + (zw - a[1] - t * ab[1]) ** 2
            sub = best[j0:j1, i0:i1]
            m = d2 < sub
            if not m.any():
                continue
            sub[m] = d2[m]
            tm = t[m]
            at = self.att[i] * (1 - tm)[:, None] + self.att[i + 1] * tm[:, None]
            self.floor[j0:j1, i0:i1][m] = at[:, 0]
            self.w0[j0:j1, i0:i1][m] = at[:, 1]
            self.A[j0:j1, i0:i1][m] = at[:, 2]
            self.s[j0:j1, i0:i1][m] = self.arc[i] + tm * steps[i]
        self.d = np.sqrt(best)

    def at(self, s):
        s = float(np.clip(s, 0.0, self.length))
        i = int(np.clip(np.searchsorted(self.arc, s) - 1, 0, len(self.arc) - 2))
        t = (s - self.arc[i]) / max(self.arc[i + 1] - self.arc[i], 1e-6)
        p = self.pts[i] * (1 - t) + self.pts[i + 1] * t
        a = self.att[i] * (1 - t) + self.att[i + 1] * t
        return p, a

    def nearest_s(self, x, z):
        d = np.hypot(self.pts[:, 0] - x, self.pts[:, 1] - z)
        return float(self.arc[int(np.argmin(d))])


# ---------------------------------------------------------------- arazi

def build_height():
    log("dağlar")
    nA, nW1, nW2, nBig, nDet = Perlin(1), Perlin(5), Perlin(6), Perlin(9), Perlin(13)
    s = 1.0 / 2400.0
    wx = fbm(nW1, X * s * 0.6, Z * s * 0.6, 3) * 700
    wz = fbm(nW2, X * s * 0.6 + 7.1, Z * s * 0.6 - 3.3, 3) * 700
    r = ridged(nA, (X + wx) * s, (Z + wz) * s, 7)
    lo, hi = np.percentile(r, 2), np.percentile(r, 99.7)
    r = np.clip((r - lo) / (hi - lo), 0.0, 1.0)
    big = fbm(nBig, X / 6500, Z / 6500, 2)
    hm = 210 + 870 * r ** 1.35 + 150 * big
    hm = np.where(hm > 1000, 1000 + (hm - 1000) * 0.55, hm)
    hm += 14 * fbm(nDet, X / 110, Z / 110, 3)

    log("kıyı ve adacıklar")
    nC = Perlin(17)
    zc = -4300 + 380 * fbm(nC, X / 1700, 0.37, 3)
    inland = smoothstep(zc - 400, zc + 800, Z)
    relief = 0.30 + 0.70 * smoothstep(zc + 200, zc + 3200, Z)
    h = -40 + (hm * relief + 40) * inland
    nI = Perlin(21)
    isl = fbm(nI, X / 380, Z / 380, 4)
    islets = np.clip((isl - 0.5) * 420, -60, 70) + 6 * fbm(nDet, X / 40, Z / 40, 2)
    h = np.maximum(h, np.where(inland < 0.5, islets * (1 - inland * 2), -100))
    r_lh = np.hypot(X - LIGHTHOUSE[0], Z - LIGHTHOUSE[1])
    k = smoothstep(170, 70, r_lh)
    h = np.maximum(h, 26 * k - 40 * (1 - k) + 3 * fbm(nDet, X / 25, Z / 25, 2) * (1 - smoothstep(60, 40, r_lh)))

    log("fiyort, buzul, vadi ve boğaz oyuluyor")
    nR, nR2, nWig, nWig2 = Perlin(31), Perlin(32), Perlin(37), Perlin(38)
    # Duvar çizgisi girinti-çıkıntı yapsın (koylar, burunlar), duvar yüzü kaya çıkıntılı ve katmanlı olsun
    wig = 45 * fbm(nWig, X / 600, Z / 600, 3) + 18 * fbm(nWig2, X / 140, Z / 140, 3)
    rough = 34 * fbm(nR, X / 200, Z / 200, 4) + 12 * fbm(nR2, X / 55, Z / 55, 3)
    for ch in CHANNELS.values():
        x = np.clip(ch.d + wig - ch.w0, 0.0, 6000.0)
        prof = ch.floor + ch.A * x ** 1.3
        tt = prof / 26.0
        terr = (np.floor(tt) + smoothstep(0.25, 0.75, tt - np.floor(tt))) * 26.0
        wall = np.clip(x / 45, 0, 1)
        prof = prof + (terr - prof) * 0.55 * wall + rough * wall
        ch.prof = prof
        h = smin(h, prof, 50.0)

    # Köy düzlüğü
    e = np.hypot((X - VILLAGE[0]) / VILLAGE[2], (Z - VILLAGE[1]) / VILLAGE[3])
    m = smoothstep(1.15, 0.75, e)
    h = h * (1 - m) + (VILLAGE_LEVEL + 0.6 * fbm(nDet, X / 30, Z / 30, 2)) * m

    # Donmuş göl: kasede düz buz
    lake = (np.hypot(X - LAKE[0], Z - LAKE[1]) < 560) & (h < LAKE_LEVEL + 4)
    h = np.where(lake, LAKE_LEVEL, h)

    # Ada Pisti: denizde alçak, uzun bir ada; pist ve kuzey yanındaki önlük (terminal, hangar) düz
    for rw in RUNWAYS:
        if rw["id"] != "ada":
            continue
        u, v = runway_local(rw, X, Z)
        half_l, half_w = rw["length"] / 2, rw["width"] / 2
        s = (np.abs(u) / (half_l + 150)) ** 4 + (np.abs(v + 25) / (half_w + 120)) ** 4
        k = smoothstep(1.35, 0.8, s)
        rocks = 3.5 * np.clip(fbm(nDet, X / 60, Z / 60, 2), 0, 1) * smoothstep(0.35, 0.8, s)
        h = np.maximum(h, -35 + (rw["elevation"] + rocks + 35) * k)
        apron = (np.abs(u) <= half_l + 45) & (v >= -(half_w + 80)) & (v <= half_w + 30)
        h = np.where(apron, rw["elevation"], h)
    h = np.maximum(h, -30.0)
    return h, lake, m


def shading_inputs(h):
    gx = np.gradient(h, STEP, axis=1)
    gz = np.gradient(h, STEP, axis=0)
    n = np.stack([-gx, np.ones_like(h), -gz], -1)
    n /= np.linalg.norm(n, axis=-1, keepdims=True)
    return n, np.hypot(gx, gz)


def sun_dir_unity():
    el, az = math.radians(SUN_EULER[0]), math.radians(SUN_EULER[1])
    return np.array([math.cos(el) * math.sin(az), -math.sin(el), math.cos(el) * math.cos(az)])


def sun_visibility(h):
    """Güneşe doğru yükseklik alanında ışın yürütme; uzaklıkla genişleyen yumuşak gölge (0 = gölge, 1 = güneş)."""
    to_sun = -sun_dir_unity()
    d2 = np.array([to_sun[0], to_sun[2]])
    d2 /= np.linalg.norm(d2)
    tan_el = to_sun[1] / math.hypot(to_sun[0], to_sun[2])
    vis = np.ones_like(h)
    for dist in np.arange(STEP, 2800.0, STEP * 1.5):
        hs = sample(h, X + d2[0] * dist, Z + d2[1] * dist)
        above = hs - (h + 1.5 + dist * tan_el)
        soft = dist * 0.035 + 3.0
        vis = np.minimum(vis, np.clip(0.5 - above / soft, 0.0, 1.0))
    return vis


def ambient_occlusion(h):
    occ = np.zeros_like(h)
    dirs = 12
    for k in range(dirs):
        a = 2 * np.pi * (k + 0.5) / dirs
        dx, dz = math.cos(a), math.sin(a)
        best = np.zeros_like(h)
        for dist in (18, 40, 75, 125, 200, 300, 450, 650, 900):
            best = np.maximum(best, (sample(h, X + dx * dist, Z + dz * dist) - h) / dist)
        occ += best / np.sqrt(1 + best * best)
    return np.clip(1.0 - occ / dirs, 0.0, 1.0)


def colors(h, n, slope, lake_mask, village_mask):
    log("renkler")
    nC1, nC2, nS, nV, nSn, nP, nH, nG = (Perlin(s) for s in (41, 43, 47, 53, 59, 61, 67, 71))
    rockA, rockB, rockC, rockD = (np.array(c) for c in
                                  ((0.45, 0.44, 0.44), (0.53, 0.49, 0.43), (0.39, 0.42, 0.46), (0.31, 0.31, 0.33)))
    n1 = fbm(nC1, X / 700, Z / 700, 3)
    strata = 0.5 + 0.5 * np.sin(h * 0.055 + 2.5 * fbm(nS, X / 500, Z / 500, 2))
    col = lerp(rockA, rockB, np.clip(0.5 + n1 * 0.8, 0, 1))
    col = lerp(col, rockC, np.clip(-n1, 0, 1) * 0.6)
    col = col * (0.9 + 0.14 * strata)[..., None]
    col = lerp(col, rockD, smoothstep(0.9, 2.2, slope) * 0.4)
    sm = np.full(h.shape, 0.14)

    veg_top = 300 + 70 * fbm(nV, X / 600, Z / 600, 2)
    veg = smoothstep(0.85, 0.45, slope) * smoothstep(veg_top, veg_top - 140, h) * smoothstep(1.0, 5.0, h)
    vlow = lerp((0.20, 0.27, 0.14), (0.31, 0.36, 0.18), np.clip(0.5 + 0.7 * fbm(nC2, X / 260, Z / 260, 3), 0, 1))
    vcol = lerp(vlow, (0.42, 0.37, 0.26), smoothstep(90, 300, h))
    vcol = lerp(vcol, (0.43, 0.29, 0.21), np.clip(fbm(nH, X / 340, Z / 340, 3) - 0.15, 0, 1) * 1.6 * smoothstep(60, 200, h))
    col = lerp(col, vcol, veg)
    sm = lerp(sm, 0.06, veg)

    snowline = 560 + 150 * fbm(nSn, X / 900, Z / 900, 3) - 140 * smoothstep(-3000, 4000, Z)
    snow = smoothstep(snowline - 70, snowline + 90, h) * smoothstep(1.45, 0.85, slope)
    patch = smoothstep(0.42, 0.15, slope) * smoothstep(snowline - 260, snowline - 60, h) \
        * np.clip(fbm(nP, X / 160, Z / 160, 3) * 1.5 + 0.3, 0, 1)
    snow = np.maximum(snow, patch)
    snow_col = lerp((0.93, 0.95, 0.98), (0.80, 0.86, 0.93), smoothstep(0.5, 1.2, slope))
    col = lerp(col, snow_col, snow)
    sm = lerp(sm, 0.32, snow)

    # Buzul: dil boyunca yarık şeritleri, ortada ve kenarlarda moren
    gl = CHANNELS["glacier"]
    ice = (gl.d < gl.w0 + 45) & (np.abs(h - gl.prof) < 18) & (h > 3)
    icew = ice.astype(float) * smoothstep(gl.w0 + 45, gl.w0 + 10, gl.d)
    ice_col = lerp((0.76, 0.87, 0.94), (0.88, 0.93, 0.97), np.clip(0.5 + fbm(nG, X / 120, Z / 120, 2), 0, 1))
    crev = smoothstep(0.72, 0.9, np.sin(gl.s / 17 + 4 * fbm(nG, X / 300, Z / 300, 2)))
    ice_col = lerp(ice_col, (0.40, 0.62, 0.80), crev * 0.8)
    moraine = smoothstep(14, 4, gl.d) + smoothstep(30, 8, np.abs(gl.d - gl.w0))
    ice_col = lerp(ice_col, (0.36, 0.34, 0.32), np.clip(moraine, 0, 1) * 0.85)
    front = smoothstep(1.2, 2.0, slope) * ice
    ice_col = lerp(ice_col, (0.52, 0.76, 0.90), front)
    col = lerp(col, ice_col, icew)
    sm = lerp(sm, 0.62, icew)

    # Göl buzu: çatlaklar
    cracks = smoothstep(0.92, 0.985, np.abs(np.sin(X / 37 + 3 * fbm(nG, X / 150, Z / 150, 2)) *
                                             np.sin(Z / 41 + 3 * fbm(nP, X / 150, Z / 150, 2))))
    lake_col = lerp((0.66, 0.80, 0.88), (0.86, 0.93, 0.97), cracks)
    lake_col = lerp(lake_col, (0.88, 0.93, 0.97), np.clip(fbm(nC2, X / 90, Z / 90, 2) + 0.2, 0, 1) * 0.5)
    col = np.where(lake_mask[..., None], lake_col, col)
    sm = np.where(lake_mask, 0.82, sm)

    # Boğaz ve vadi dereleri
    for key, width in (("gorge", 0.32), ("valley", 0.12)):
        ch = CHANNELS[key]
        stream = smoothstep(ch.w0 * width + 6, ch.w0 * width * 0.4, ch.d) * (h > 2) * (~lake_mask) * smoothstep(1.0, 0.6, slope)
        col = lerp(col, (0.30, 0.42, 0.48), stream * 0.85)
        sm = lerp(sm, 0.62, stream)

    # Şelaleler: dere ekseninde dik hücreler + fiyort duvarlarında üç ince şelale
    foam = np.zeros(h.shape)
    for key in ("gorge", "valley"):
        ch = CHANNELS[key]
        foam = np.maximum(foam, smoothstep(18, 6, ch.d) * smoothstep(0.75, 1.3, slope) * (h > 0.5))
    for (fx, fz, dx, dz) in FALLS:
        along = (X - fx) * dx + (Z - fz) * dz
        across = np.abs(-(X - fx) * dz + (Z - fz) * dx)
        foam = np.maximum(foam, smoothstep(10, 4, across) * (along > 0) * (along < 240) * smoothstep(0.6, 1.1, slope) * (h > 0.5))
    col = lerp(col, (0.90, 0.94, 0.97), foam)
    sm = lerp(sm, 0.55, foam)

    # Köy: çayır ve patika
    path = smoothstep(9, 3, np.abs((Z - VILLAGE[1]) * 0.25 + (X - VILLAGE[0]) * 0.97))
    vill = lerp((0.36, 0.43, 0.22), (0.50, 0.46, 0.37), path * 0.8)
    col = lerp(col, vill, village_mask * (h > 1.5))
    sm = lerp(sm, 0.08, village_mask * (h > 1.5))

    # Kıyı şeridi: ıslak kaya ve çakıl
    shore = smoothstep(4.0, 0.5, h) * (h > -6) * (~lake_mask)
    col = lerp(col, lerp((0.44, 0.42, 0.38), (0.21, 0.21, 0.22), smoothstep(2.0, 0.3, h)), shore)
    sm = lerp(sm, 0.45, shore * smoothstep(2.0, 0.0, h))
    col = np.where((h < -2)[..., None], np.array((0.16, 0.20, 0.22)), col)
    return np.clip(col, 0, 1), np.clip(sm, 0, 1), ice


# ---------------------------------------------------------------- harita tanımı

LIGHTHOUSE = (980.0, -4800.0)
VILLAGE = (-690.0, -1870.0, 200.0, 290.0)   # merkez x, z, yarıçap x, z
VILLAGE_LEVEL = 7.0
LAKE = (3100.0, 900.0)
LAKE_LEVEL = 258.0
# Fiyort duvarlarından inen ince şelaleler: üst nokta (x, z) ve fiyorta doğru yatay yön
FALLS = [(-560.0, 420.0, 0.95, -0.31), (560.0, -1500.0, -0.98, 0.2), (-500.0, 1750.0, 0.96, 0.28)]
# Serbest Uçuş pistleri. Yön: derece, kuzey = 0, doğu = 90. Pist yüzeyi araziden RUNWAY_THICKNESS yüksekte
# (Unity: IslandMap.RunwayThickness). Fiyort duvarları kıyıda pist yeri bırakmaz: biri fiyort ağzının batısında
# denizdeki alçak bir adada, öteki donmuş gölün buzunda (yaklaşma vadiden, kuzeybatıdan).
RUNWAY_THICKNESS = 0.5
RUNWAYS = [
    dict(id="ada", name="Ada Pisti", x=-1150.0, z=-5450.0, elevation=6.0, heading=90.0, length=720.0, width=40.0),
    dict(id="gol", name="Göl Pisti", x=3100.0, z=900.0, elevation=LAKE_LEVEL, heading=119.5, length=600.0, width=40.0),
]


def runway_axes(rw):
    """(ileri, sağ) birim vektörleri (x, z)."""
    hd = math.radians(rw["heading"])
    return np.array([math.sin(hd), math.cos(hd)]), np.array([math.cos(hd), -math.sin(hd)])


def runway_local(rw, x, z):
    fwd, right = runway_axes(rw)
    dx, dz = x - rw["x"], z - rw["z"]
    return dx * fwd[0] + dz * fwd[1], dx * right[0] + dz * right[1]


def runway_world(rw, u, v, y):
    fwd, right = runway_axes(rw)
    return np.array([rw["x"] + u * fwd[0] + v * right[0], y, rw["z"] + u * fwd[1] + v * right[1]])


def runway_mask(rw, pad):
    u, v = runway_local(rw, X, Z)
    return (np.abs(u) <= rw["length"] / 2 + pad) & (np.abs(v) <= rw["width"] / 2 + pad)

CHANNELS = {}


def define_channels():
    CHANNELS["main"] = Channel("main", [
        (260, -7200, -45, 800, 0.45), (300, -5600, -45, 650, 0.50), (250, -4400, -45, 430, 0.55),
        (-300, -3150, -45, 330, 0.60), (-200, -1900, -45, 300, 0.60), (300, -900, -45, 330, 0.60),
        (100, 200, -45, 290, 0.62), (-250, 1100, -45, 260, 0.62), (-100, 1950, -45, 240, 0.62),
        (300, 2450, -45, 220, 0.62)])
    CHANNELS["glacier"] = Channel("glacier", [
        (300, 2450, 25, 200, 0.55), (380, 2800, 45, 220, 0.55), (520, 3350, 120, 240, 0.52),
        (620, 3950, 230, 270, 0.50), (500, 4650, 380, 330, 0.48), (300, 5600, 620, 520, 0.45)])
    CHANNELS["gorge"] = Channel("gorge", [
        (300, -900, -45, 220, 0.60), (850, -1060, -25, 75, 0.95), (1450, -900, 35, 62, 0.95),
        (2000, -450, 95, 58, 0.95), (2450, 60, 140, 62, 0.95), (2730, 400, 168, 70, 0.95),
        (2790, 470, 175, 75, 0.90), (2815, 505, 256, 85, 0.90), (2880, 600, 254, 120, 0.80),
        (3100, 900, 250, 420, 0.50)])
    CHANNELS["valley"] = Channel("valley", [
        (-250, 1100, 110, 110, 0.50), (400, 1360, 140, 170, 0.50), (1200, 1620, 180, 210, 0.50),
        (2000, 1520, 215, 220, 0.50), (2620, 1250, 240, 230, 0.50), (3100, 900, 250, 420, 0.50)])


# ---------------------------------------------------------------- bölüm rotaları

def max_disk(H, x, z, r):
    best = sample(H, x, z)
    for k in range(8):
        a = k * np.pi / 4
        for rr in (r * 0.5, r):
            best = np.maximum(best, sample(H, x + math.cos(a) * rr, z + math.sin(a) * rr))
    return best


def segment_clearance(H, a, b, r=25.0):
    a, b = np.asarray(a, float), np.asarray(b, float)
    n = max(2, int(np.linalg.norm(b - a) / 6))
    t = np.linspace(0, 1, n)
    p = a[None, :] * (1 - t)[:, None] + b[None, :] * t[:, None]
    return float(np.min(p[:, 1] - max_disk(H, p[:, 0], p[:, 2], r)))


def arcade_course(H, cid, pieces, count, radius, alt_fn, lead=340.0):
    """pieces: [(kanal, s başı, s sonu)] uç uca; halkalar eşit aralıklı; alt_fn(k, taban) → irtifa."""
    pts, floors = [], []
    for ch, s0, s1 in pieces:
        ss = np.linspace(s0, s1, max(2, int(abs(s1 - s0) / 10)))
        for s in ss:
            p, a = ch.at(s)
            pts.append(p)
            floors.append(a[0])
    pts, floors = np.array(pts), np.array(floors)
    arc = np.concatenate([[0], np.cumsum(np.linalg.norm(np.diff(pts, axis=0), axis=1))])
    L = arc[-1]
    spacing = (L - lead) / count
    gates = []
    for k in range(count):
        s = lead + spacing * (k + 1) - spacing * 0.5
        i = int(np.clip(np.searchsorted(arc, s), 1, len(arc) - 1))
        p = pts[i]
        fl = max(floors[i], WATER)
        y = alt_fn(k, fl)
        y = max(y, float(max_disk(H, p[0], p[1], radius + 15)) + radius + 12)
        gates.append([float(p[0]), y, float(p[1])])
    p0 = pts[0]
    spawn = [float(p0[0]), gates[0][1], float(p0[1])]
    # Düz hatlar arazinin en az 25 m üstünde kalsın: aşan hattın iki ucu yükselir
    for _ in range(60):
        chain = [spawn] + gates
        worst = None
        for i in range(len(chain) - 1):
            c = segment_clearance(H, chain[i], chain[i + 1])
            if c < 25 and (worst is None or c < worst[1]):
                worst = (i, c)
        if worst is None:
            break
        i = worst[0]
        for j in (i, i + 1):
            chain[j][1] += 8.0
    log(f"  {cid}: {count} halka, {L:.0f} m, irtifa {min(g[1] for g in gates):.0f}-{max(g[1] for g in gates):.0f} m")
    return {"id": cid, "kind": "arcade", "radius": radius, "spawn": spawn, "points": gates}


def catmull_closed(points, samples=32):
    P = np.asarray(points, float)
    n = len(P)
    out = []
    for i in range(n):
        p0, p1, p2, p3 = P[(i - 1) % n], P[i], P[(i + 1) % n], P[(i + 2) % n]
        for k in range(samples):
            t = k / samples
            out.append(0.5 * (2 * p1 + (-p0 + p2) * t + (2 * p0 - 5 * p1 + 4 * p2 - p3) * t * t
                              + (-p0 + 3 * p1 - 3 * p2 + p3) * t * t * t))
    return np.array(out)


def race_course(H, cid, count, radius):
    main, valley, gorge = CHANNELS["main"], CHANNELS["valley"], CHANNELS["gorge"]
    sJ = main.nearest_s(300, -900)
    sM = main.nearest_s(-250, 1100)
    pts, floors, kinds = [], [], []

    def add(ch, s0, s1, kind):
        for s in np.linspace(s0, s1, max(2, int(abs(s1 - s0) / 10))):
            p, a = ch.at(s)
            if pts and np.hypot(*(p - pts[-1])) < 1:
                continue
            pts.append(p)
            floors.append(a[0])
            kinds.append(kind)

    add(main, sJ + 300, sM, 0)
    add(valley, 0, valley.length, 1)
    add(gorge, gorge.length, 0, 2)
    add(main, sJ, sJ + 300, 0)
    pts, floors = np.array(pts), np.array(floors)
    arc = np.concatenate([[0], np.cumsum(np.linalg.norm(np.diff(pts, axis=0), axis=1))])
    L = arc[-1]
    cps = []
    for k in range(count):
        i = int(np.clip(np.searchsorted(arc, L * k / count), 0, len(arc) - 1))
        fl = floors[i]
        if kinds[i] == 0:
            y = 90.0
        elif fl > LAKE_LEVEL - 12:
            y = LAKE_LEVEL + 60.0
        else:
            y = max(fl, WATER) + 68.0
        cps.append([float(pts[i][0]), y, float(pts[i][1])])

    for it in range(80):
        curve = catmull_closed(cps)
        ok = True
        m = len(curve)
        for j in range(m):
            p = curve[j]
            tan = curve[(j + 1) % m] - curve[j - 1]
            side = np.array([tan[2], 0.0, -tan[0]])
            side /= max(np.linalg.norm(side), 1e-6)
            c = p[1] - float(max_disk(H, p[0], p[2], 24))
            lanes = min(p[1] - float(sample(H, p[0] + side[0] * o, p[2] + side[2] * o)) for o in (-22, 22))
            if c < 22 or lanes < 20:
                seg = j // 32
                cps[seg][1] += 8.0
                cps[(seg + 1) % len(cps)][1] += 8.0
                ok = False
                break
        if ok:
            break
    log(f"  {cid}: {count} kontrol noktası, tur {np.sum(np.linalg.norm(np.diff(catmull_closed(cps), axis=0), axis=1)):.0f} m, "
        f"irtifa {min(c[1] for c in cps):.0f}-{max(c[1] for c in cps):.0f} m, {it + 1} deneme")
    return {"id": cid, "kind": "race", "radius": radius, "spawn": cps[0], "points": cps}


def build_courses(H):
    log("bölüm rotaları")
    main, gorge, glacier = CHANNELS["main"], CHANNELS["gorge"], CHANNELS["glacier"]
    sJ = main.nearest_s(300, -900)
    courses = [
        arcade_course(H, "fiyort_agzi", [(main, main.nearest_s(300, -5300), main.nearest_s(100, 200))], 12, 28.0,
                      lambda k, fl: fl + 85 + 30 * math.sin(k * 0.8)),
        arcade_course(H, "buzul_dili", [(main, main.nearest_s(80, 450), main.length),
                                        (glacier, 0, glacier.nearest_s(560, 4250))], 12, 25.0,
                      lambda k, fl: fl + 75),
        arcade_course(H, "kuzgun_bogazi", [(main, main.nearest_s(-260, -2750), sJ),
                                           (gorge, 0, gorge.nearest_s(3020, 820))], 14, 22.0,
                      lambda k, fl: fl + 55),
        race_course(H, "fiyort_turu", 16, 30.0),
    ]
    # Savaş alanı fiyort ağzının önünde açık suyun üstünde; çevresindeki kıyı tepeleri ve fiyort duvarları siper olur.
    arena = [250.0, 380.0, -4400.0]
    courses.append({"id": "buzul_devriye", "kind": "dogfight", "radius": 0, "spawn": [250.0, 320.0, -5500.0],
                    "points": [arena], "arenaRadius": 1500.0, "ceiling": 950.0})
    return courses


# ---------------------------------------------------------------- Blender nesneleri

def blender_vec(u):
    """Unity (x, y, z) → Blender doğal (x, y = kuzey, z = yukarı)."""
    u = np.asarray(u, float)
    return np.stack([u[..., 0], u[..., 2], u[..., 1]], -1)


MATS = {}


def material(name, rgba=(0.8, 0.8, 0.8, 1.0)):
    if name in MATS:
        return MATS[name]
    mat = bpy.data.materials.new(name)
    mat.diffuse_color = rgba
    try:
        mat.use_nodes = True
        nt = mat.node_tree
        bsdf = next(n for n in nt.nodes if n.type == "BSDF_PRINCIPLED")
        vc = nt.nodes.new("ShaderNodeVertexColor")
        vc.layer_name = "Col"
        nt.links.new(vc.outputs["Color"], bsdf.inputs["Base Color"])
        bsdf.inputs["Roughness"].default_value = 0.8
    except Exception as e:  # malzeme yalnız Blender'da önizleme için
        log(f"malzeme düğümü kurulamadı ({name}): {e}")
    MATS[name] = mat
    return mat


def make_object(name, verts_u, tris, rgb, smooth, uv, normals_u, mat_name, coll):
    """verts_u, normals_u Unity eksenlerinde; Blender sahnesine doğal eksenlerle yazılır."""
    tris = np.asarray(tris, np.int64)
    used = np.unique(tris.ravel())
    if len(used) < len(verts_u):   # kullanılmayan köşeleri at (su altı üçgenleri silinmişti)
        remap = -np.ones(len(verts_u), np.int64)
        remap[used] = np.arange(len(used))
        tris = remap[tris]
        verts_u, rgb, smooth, uv, normals_u = (np.asarray(a)[used] for a in (verts_u, rgb, smooth, uv, normals_u))
    verts = blender_vec(verts_u)
    me = bpy.data.meshes.new(name)
    me.from_pydata(verts.tolist(), [], tris.tolist())
    me.update()
    rgba = np.concatenate([np.asarray(rgb, np.float32), np.asarray(smooth, np.float32)[:, None]], 1)
    ca = me.color_attributes.new("Col", 'BYTE_COLOR', 'POINT')
    ca.data.foreach_set("color_srgb", np.clip(rgba, 0, 1).ravel())
    try:
        me.color_attributes.active_color = ca
    except Exception:
        pass
    uvl = me.uv_layers.new(name="Bake")
    vi = np.empty(len(me.loops), np.int64)
    me.loops.foreach_get("vertex_index", vi)
    uvl.data.foreach_set("uv", np.asarray(uv, np.float32)[vi].ravel())
    nb = blender_vec(normals_u)
    try:
        me.normals_split_custom_set_from_vertices(nb.tolist())
    except AttributeError:   # yeni API: serbest normaller
        attr = me.attributes.new("custom_normal", 'FLOAT_VECTOR', 'POINT')
        attr.data.foreach_set("vector", nb.astype(np.float32).ravel())
    if PREVIEW:   # yalnız önizleme: pişmiş ışıkla aydınlatılmış renk (dışa aktarmadan önce silinir)
        lin = np.clip(np.asarray(rgb, float), 0, 1) ** 2.2
        uvv = np.asarray(uv, float)
        ndl = np.clip(np.asarray(normals_u, float) @ (-sun_dir_unity()), 0, 1)
        light = np.array([0.42, 0.48, 0.58]) * uvv[:, 1:2] + np.array([1.25, 1.18, 1.08]) * (ndl * uvv[:, 0])[:, None]
        lit = (lin * light) / (1 + lin * light * 0.35)
        lit = np.clip(lit, 0, 1) ** (1 / 2.2)
        pa = me.color_attributes.new("Lit", 'BYTE_COLOR', 'POINT')
        pa.data.foreach_set("color_srgb", np.concatenate([lit, np.ones((len(lit), 1))], 1).astype(np.float32).ravel())
    me.materials.append(material(mat_name))
    ob = bpy.data.objects.new(name, me)
    coll.objects.link(ob)
    return ob


class MB:
    """Düz gölgeli küçük nesne kurucusu (Unity eksenleri)."""

    def __init__(self):
        self.P, self.C, self.S, self.N, self.UV = [], [], [], [], []
        self.T = []

    def face(self, pts, rgb, smooth=0.12, hint=None, uv=(1.0, 1.0)):
        pts = [np.asarray(p, float) for p in pts]
        n = np.cross(pts[1] - pts[0], pts[2] - pts[0])
        # Unity sol elli: (-x, z, -y) dönüşümünden sonra doğru yöne bakması için Blender doğal eksenlerinde hesapla
        nb = np.cross(blender_vec(pts[1]) - blender_vec(pts[0]), blender_vec(pts[2]) - blender_vec(pts[0]))
        if hint is not None and np.dot(blender_vec(np.asarray(hint, float)), nb) < 0:
            pts = pts[::-1]
            nb = -nb
        ln = np.linalg.norm(nb)
        nb = nb / ln if ln > 1e-9 else np.array([0.0, 0.0, 1.0])
        nu = np.array([nb[0], nb[2], nb[1]])
        base = len(self.P)
        for p in pts:
            self.P.append(p)
            self.C.append(rgb)
            self.S.append(smooth)
            self.N.append(nu)
            self.UV.append(uv)
        for k in range(1, len(pts) - 1):
            self.T.append((base, base + k, base + k + 1))
        return n

    def box(self, c, size, yaw, rgb, smooth=0.12, uv=(1.0, 1.0), top=True):
        c = np.asarray(c, float)
        sx, sy, sz = size
        cs, sn = math.cos(yaw), math.sin(yaw)

        def P(lx, ly, lz):
            return c + np.array([lx * cs + lz * sn, ly, -lx * sn + lz * cs])

        corners = {}
        for ix in (-1, 1):
            for iy in (0, 1):
                for iz in (-1, 1):
                    corners[(ix, iy, iz)] = P(ix * sx / 2, iy * sy, iz * sz / 2)
        center = c + np.array([0, sy / 2, 0])
        quads = [
            [(1, 0, -1), (1, 0, 1), (1, 1, 1), (1, 1, -1)], [(-1, 0, -1), (-1, 0, 1), (-1, 1, 1), (-1, 1, -1)],
            [(-1, 0, 1), (1, 0, 1), (1, 1, 1), (-1, 1, 1)], [(-1, 0, -1), (1, 0, -1), (1, 1, -1), (-1, 1, -1)],
        ]
        if top:
            quads.append([(-1, 1, -1), (1, 1, -1), (1, 1, 1), (-1, 1, 1)])
        for q in quads:
            pts = [corners[k] for k in q]
            self.face(pts, rgb, smooth, hint=np.mean(pts, 0) - center, uv=uv)

    def arrays(self):
        return (np.array(self.P), np.array(self.T), np.array(self.C), np.array(self.S), np.array(self.UV), np.array(self.N))

    def build(self, name, mat_name, coll):
        if not self.T:
            return None
        P, T, C, S, UV, Nn = self.arrays()
        return make_object(name, P, T, C, S, UV, Nn, mat_name, coll)


def terrain_chunks(H, NRM, COL, SM, VIS, AO, coll):
    log("arazi parçaları")
    tri_total = 0
    names = []
    for iz in range(CHUNKS):
        for ix in range(CHUNKS):
            for step, tag in chunk_lods(ix):
                ob = chunk_mesh(H, NRM, COL, SM, VIS, AO, ix, iz, step, f"Chunk_{ix}_{iz}_{tag}", coll)
                if ob is not None:
                    tri_total += len(ob.data.polygons)
                    names.append(ob.name)
    log(f"  {len(names)} parça nesnesi, {tri_total} üçgen")
    return names


def chunk_mesh(H, NRM, COL, SM, VIS, AO, ix, iz, step, name, coll):
    ii = np.arange(ix * CELLS, ix * CELLS + CELLS + 1, step)
    jj = np.arange(iz * CELLS, iz * CELLS + CELLS + 1, step)
    J, I = np.meshgrid(jj, ii, indexing="ij")
    nz_, nx_ = J.shape
    hh = H[J, I]
    verts = np.stack([X[J, I], hh, Z[J, I]], -1).reshape(-1, 3)
    nrm = NRM[J, I].reshape(-1, 3)
    rgb = COL[J, I].reshape(-1, 3)
    sm = SM[J, I].reshape(-1)
    uv = np.stack([VIS[J, I], AO[J, I]], -1).reshape(-1, 2)
    flat_h = hh.reshape(-1)

    r, c = np.meshgrid(np.arange(nz_ - 1), np.arange(nx_ - 1), indexing="ij")
    v00 = (r * nx_ + c).ravel()
    v10, v01 = v00 + 1, v00 + nx_
    v11 = v01 + 1
    diag = np.abs(flat_h[v00] - flat_h[v11]) < np.abs(flat_h[v10] - flat_h[v01])
    t1 = np.where(diag[:, None], np.stack([v00, v10, v11], 1), np.stack([v00, v10, v01], 1))
    t2 = np.where(diag[:, None], np.stack([v00, v11, v01], 1), np.stack([v10, v11, v01], 1))
    tris = np.concatenate([t1, t2])
    keep = flat_h[tris].max(1) > -6.0
    tris = tris[keep]
    if len(tris) == 0:
        return None

    # Etek: parça kenarlarında 25 m aşağı sarkan şerit (LOD sınırlarında çatlak görünmesin)
    edges = [
        [r_ * nx_ + 0 for r_ in range(nz_)][::-1], [r_ * nx_ + nx_ - 1 for r_ in range(nz_)],
        [0 * nx_ + c_ for c_ in range(nx_)], [(nz_ - 1) * nx_ + c_ for c_ in range(nx_)][::-1],
    ]
    extra_v, extra_t = [], []
    base = len(verts)
    for e in edges:
        e = np.array(e)
        if flat_h[e].max() <= -6.0:
            continue
        start = base + sum(len(x) for x in extra_v)
        dup = verts[e].copy()
        dup[:, 1] -= 25.0
        extra_v.append(e)
        for k in range(len(e) - 1):
            a, b = e[k], e[k + 1]
            da, db = start + k, start + k + 1
            extra_t.append((a, da, b))
            extra_t.append((b, da, db))
    if extra_v:
        idx = np.concatenate(extra_v)
        dupv = verts[idx].copy()
        dupv[:, 1] -= 25.0
        verts = np.concatenate([verts, dupv])
        nrm = np.concatenate([nrm, nrm[idx]])
        rgb = np.concatenate([rgb, rgb[idx]])
        sm = np.concatenate([sm, sm[idx]])
        uv = np.concatenate([uv, uv[idx]])
        tris = np.concatenate([tris, np.array(extra_t)])
    # Blender'da kullanılmayan köşeler kalsa da Unity içe aktarırken atar.
    return make_object(name, verts, tris, rgb, sm, uv, nrm, "Fjord_Terrain", coll)


def trees(H, SLOPE, VEG_OK, VIS, AO, coll):
    log("ağaçlar")
    rng = np.random.default_rng(77)
    nT = Perlin(83)
    cnt = 120000
    cx, cz = rng.uniform(-4300, 4300, cnt), rng.uniform(-4300, 4300, cnt)
    th, ts_, ok = sample(H, cx, cz), sample(SLOPE, cx, cz), sample(VEG_OK, cx, cz)
    dens = fbm(nT, cx / 450, cz / 450, 3)
    p = ok * smoothstep(-0.25, 0.3, dens) * smoothstep(0.7, 0.35, ts_) * smoothstep(8, 16, th) * smoothstep(340, 220, th)
    keep = rng.random(cnt) < p * 0.75
    cx, cz, th = cx[keep][:4500], cz[keep][:4500], th[keep][:4500]
    log(f"  {len(cx)} ağaç")
    groups = {}
    for k in range(len(cx)):
        key = (int((cx[k] + EXT) // (2 * EXT / CHUNKS)), int((cz[k] + EXT) // (2 * EXT / CHUNKS)))
        groups.setdefault(key, []).append(k)
    seg = 6
    ang = np.arange(seg) * 2 * np.pi / seg
    for (ix, iz), ids in groups.items():
        V, Nn, C, S, UV, T = [], [], [], [], [], []
        for k in ids:
            Ht = 9 + 11 * rng.random()
            rot = rng.random() * np.pi
            base_y = th[k] - 0.6
            green = np.array([0.10, 0.19, 0.11]) * (0.85 + 0.3 * rng.random())
            snowy = float(smoothstep(170, 320, th[k]))
            vis = float(sample(VIS, cx[k], cz[k]))
            ao = float(sample(AO, cx[k], cz[k])) * 0.9
            for (y0, rad, y1) in ((0.6, 0.30 * Ht, 0.70 * Ht), (0.42 * Ht, 0.21 * Ht, Ht)):
                b = len(V)
                for a in ang:
                    dx, dz = math.cos(a + rot), math.sin(a + rot)
                    V.append((cx[k] + dx * rad, base_y + y0, cz[k] + dz * rad))
                    n = np.array([dx, rad / (y1 - y0) * 1.2, dz])
                    Nn.append(n / np.linalg.norm(n))
                    C.append(green * 0.75)
                    S.append(0.05)
                    UV.append((vis, ao * 0.85))
                V.append((cx[k], base_y + y1, cz[k]))
                Nn.append((0.0, 1.0, 0.0))
                C.append(lerp(green * 1.25, (0.86, 0.90, 0.95), snowy * 0.75))
                S.append(0.05)
                UV.append((vis, ao))
                apex = len(V) - 1
                for i in range(seg):
                    T.append((b + i, apex, b + (i + 1) % seg))
        V = np.array(V)
        # Blender doğal eksenlerinde tepeden bakınca saat yönü tersi olsun diye sırayı kontrol et
        make_object(f"Trees_{ix}_{iz}", V, fix_winding(V, np.array(T), np.array(Nn)), np.array(C), np.array(S),
                    np.array(UV), np.array(Nn), "Fjord_Props", coll)


def fix_winding(V, T, Nn):
    """Üçgenlerin Blender doğal eksenindeki yüz normali, köşe normalleriyle aynı yöne baksın."""
    vb = blender_vec(V)
    nb = blender_vec(Nn)
    fn = np.cross(vb[T[:, 1]] - vb[T[:, 0]], vb[T[:, 2]] - vb[T[:, 0]])
    flip = np.einsum("ij,ij->i", fn, nb[T].mean(1)) < 0
    T = T.copy()
    T[flip] = T[flip][:, ::-1]
    return T


def village(H, VIS, mb, win):
    log("köy, iskele, tekneler")
    rng = np.random.default_rng(5)
    walls = [(0.55, 0.13, 0.10), (0.78, 0.58, 0.25), (0.88, 0.88, 0.84), (0.38, 0.47, 0.55), (0.55, 0.13, 0.10)]
    roofs = [(0.18, 0.18, 0.20), (0.12, 0.12, 0.13), (0.30, 0.36, 0.18)]
    vx, vz = VILLAGE[0], VILLAGE[1]
    placed = []
    attempts = 0
    while len(placed) < 15 and attempts < 400:
        attempts += 1
        x = vx + rng.uniform(-150, 110)
        z = vz + rng.uniform(-230, 230)
        e = math.hypot((x - vx) / VILLAGE[2], (z - vz) / VILLAGE[3])
        if e > 0.8 or any(math.hypot(x - px, z - pz) < 26 for px, pz, _ in placed):
            continue
        if math.hypot(x - (vx + 60), z - (vz + 10)) < 45:   # meydan / kilise yeri
            continue
        g = float(sample(H, x, z))
        if g < 3.5:
            continue
        placed.append((x, z, g))
    for i, (x, z, g) in enumerate(placed):
        L, W = rng.uniform(9, 13), rng.uniform(6, 8)
        wh, rh = rng.uniform(4.5, 6.2), rng.uniform(2.8, 3.8)
        yaw = rng.choice([0.0, np.pi / 2]) + rng.uniform(-0.12, 0.12)
        house(mb, win, (x, g - 1.0, z), L, W, wh + 1.0, rh, yaw, walls[i % len(walls)], roofs[i % len(roofs)], rng, float(sample(VIS, x, z)))
    # Kilise
    cx, cz = vx + 60, vz + 10
    cg = float(sample(H, cx, cz))
    cvis = float(sample(VIS, cx, cz))
    house(mb, win, (cx, cg - 1.0, cz), 17, 9, 8.5, 5.0, np.pi / 2, (0.92, 0.92, 0.88), (0.16, 0.16, 0.18), rng, cvis, church=True)
    tx, tz = cx, cz - 11.0
    mb.box((tx, cg - 1.0, tz), (4.5, 17, 4.5), 0.0, (0.92, 0.92, 0.88), 0.15, uv=(cvis, 1.0))
    top = cg + 16.0
    apex = (tx, top + 9.0, tz)
    sq = [(tx - 2.6, top, tz - 2.6), (tx + 2.6, top, tz - 2.6), (tx + 2.6, top, tz + 2.6), (tx - 2.6, top, tz + 2.6)]
    for k in range(4):
        mb.face([sq[k], sq[(k + 1) % 4], apex], (0.16, 0.16, 0.18), 0.2, hint=np.mean([sq[k], sq[(k + 1) % 4]], 0) - np.array([tx, top, tz]), uv=(cvis, 1.0))
    # İskele: düzlüğün doğu ucundan fiyorta
    shore_x = vx + 150
    while sample(H, shore_x, vz) > 1.0 and shore_x < vx + 400:
        shore_x += 4
    px0, pz = shore_x - 18, vz - 20
    pvis = float(sample(VIS, px0, pz))
    mb.box((px0 + 33, 1.2, pz), (66, 0.6, 4.0), 0.0, (0.36, 0.28, 0.19), 0.1, uv=(pvis, 1.0))
    for k in range(12):
        mb.box((px0 + 3 + k * 5.6, -3.0, pz - 1.7), (0.5, 4.2, 0.5), 0.0, (0.22, 0.17, 0.12), 0.1, uv=(pvis, 1.0))
        mb.box((px0 + 3 + k * 5.6, -3.0, pz + 1.7), (0.5, 4.2, 0.5), 0.0, (0.22, 0.17, 0.12), 0.1, uv=(pvis, 1.0))
    for k, (bx, bz, hull) in enumerate(((px0 + 40, pz + 8, (0.62, 0.12, 0.10)), (px0 + 58, pz - 9, (0.85, 0.85, 0.82)),
                                        (px0 + 24, pz - 10, (0.20, 0.33, 0.52)))):
        boat(mb, bx, bz, hull, k * 0.4, pvis)
    return px0, pz


def runway_props(H, VIS, rmb, vmb, win):
    """Pist yüzeyi ve çizgileri (rmb, çarpışmasız), kenar lambaları (win, gece yanar), terminal/hangar/kule ve göl kampı (vmb)."""
    log("pistler")
    camp = None
    for rw in RUNWAYS:
        fwd, right = runway_axes(rw)
        yaw = math.radians(rw["heading"])
        ice = rw["id"] == "gol"
        uv = (float(sample(VIS, rw["x"], rw["z"])), 1.0)
        L, W = rw["length"], rw["width"]
        top = rw["elevation"] + RUNWAY_THICKNESS
        rmb.box(runway_world(rw, 0, 0, top - 3.0), (W, 3.0, L), yaw, (0.80, 0.84, 0.88) if ice else (0.17, 0.18, 0.19),
                0.3 if ice else 0.15, uv=uv)
        paint = (0.95, 0.47, 0.12) if ice else (0.92, 0.92, 0.88)

        def quad(u0, u1, v0, v1):
            pts = [runway_world(rw, u0, v0, top + 0.04), runway_world(rw, u1, v0, top + 0.04),
                   runway_world(rw, u1, v1, top + 0.04), runway_world(rw, u0, v1, top + 0.04)]
            rmb.face(pts, paint, 0.2, hint=(0, 1, 0), uv=uv)

        half = L / 2
        for z0 in np.arange(-half + 70, half - 90, 40):
            quad(z0, z0 + 20, -0.7, 0.7)
        bars = int((W - 6) / 4)
        for i in range(bars):
            x0 = (i - (bars - 1) * 0.5) * 4
            for zc in (-half + 24, half - 24):
                quad(zc - 13, zc + 13, x0 - 0.9, x0 + 0.9)
        for side in (-1, 1):
            quad(-half + 8, half - 8, side * (W / 2 - 1.6) - 0.5, side * (W / 2 - 1.6) + 0.5)
        for u0 in np.linspace(-half, half, 9):
            for side in (-1, 1):
                win.box(runway_world(rw, u0, side * (W / 2 + 2.5), top), (0.9, 0.9, 0.9), yaw, (1.0, 0.82, 0.45), 0.6, uv=uv)

        if not ice:
            # Kuzey yanında hangar, terminal ve kule
            base = rw["elevation"] - 0.5
            hangar = runway_world(rw, -210, -(W / 2 + 52), base)
            vmb.box(hangar, (30, 12, 26), yaw, (0.70, 0.74, 0.78), 0.3, uv=uv)
            vmb.box(hangar + np.array([0, 12, 0]), (32, 1.5, 28), yaw, (0.25, 0.38, 0.52), 0.35, uv=uv)
            terminal = runway_world(rw, -80, -(W / 2 + 48), base)
            house(vmb, win, tuple(terminal), 28, 12, 7, 2.5, yaw + math.pi / 2, (0.90, 0.90, 0.86), (0.18, 0.18, 0.20),
                  np.random.default_rng(31), uv[0])
            tower = runway_world(rw, 10, -(W / 2 + 58), base)
            vmb.box(tower, (5, 17, 5), yaw, (0.90, 0.90, 0.86), 0.3, uv=uv)
            win.box(tower + np.array([0, 17, 0]), (8, 4, 8), yaw, (0.55, 0.70, 0.80), 0.9, uv=uv)
            vmb.box(tower + np.array([0, 21, 0]), (9, 1.2, 9), yaw, (0.62, 0.10, 0.09), 0.3, uv=uv)
        else:
            # Göl kampı: buz balıkçılarının kulübeleri, pistin güneybatısında
            rng = np.random.default_rng(41)
            for k, u0 in enumerate((-45.0, 0.0, 40.0)):
                at = runway_world(rw, u0, W / 2 + 150 + (k % 2) * 14, rw["elevation"])
                house(vmb, win, tuple(at), 5.5, 4.0, 2.8, 1.6, yaw + 0.3 * k, [(0.62, 0.12, 0.10), (0.85, 0.65, 0.15), (0.20, 0.33, 0.52)][k],
                      (0.18, 0.18, 0.20), rng, uv[0])
            camp = runway_world(rw, 0, W / 2 + 157, rw["elevation"])
    return camp


def course_balloons(H, courses):
    """Gezinti balonları: parkur halkalarının ikide biri ve yarış kontrol noktalarının üçte biri (hepsi arazinin üstünde)."""
    out = []
    for c in courses:
        if c["kind"] == "arcade":
            pts = c["points"][1::2]
        elif c["kind"] == "race":
            pts = c["points"][::3]
        else:
            continue
        for p in pts:
            if p[1] - float(max_disk(H, p[0], p[2], 40)) >= 45 and all(math.dist(p, q) > 250 for q in out):
                out.append(list(p))
    return out


def falls_photo(H, ch, s0, s1, back, lift=10.0):
    """Kanal ekseninde en dik basamak (şelale) ve önündeki fotoğraf noktası (aşağı akış yönünde `back` m, orta yükseklikte)."""
    ss = np.arange(s0, s1, 5.0)
    pts = np.array([ch.at(s)[0] for s in ss])
    hs = np.array([float(sample(H, p[0], p[1])) for p in pts])
    i = int(np.argmax(np.diff(hs)))
    lo, hi = hs[max(0, i - 8)], hs[min(len(hs) - 1, i + 8)]
    tan = pts[min(len(pts) - 1, i + 1)] - pts[i]
    tan /= max(np.linalg.norm(tan), 1e-6)
    p = pts[i] - tan * back
    return [float(p[0]), float(max(lo, 0.0) + (hi - max(lo, 0.0)) * 0.5 + lift), float(p[1])], [float(pts[i][0]), float(hs[i]), float(pts[i][1])]


def glacier_photo(H):
    gl = CHANNELS["glacier"]
    for s in np.arange(0, 800, 5.0):
        p, _ = gl.at(s)
        if sample(H, p[0], p[1]) > 25:
            t = gl.at(s + 10)[0] - p
            t /= max(np.linalg.norm(t), 1e-6)
            q = p - t * 180
            return [float(q[0]), 60.0, float(q[1])]
    p, _ = gl.at(260)
    return [float(p[0]), 60.0, float(p[1])]


def house(mb, win, base, L, W, wh, rh, yaw, wall, roof, rng, vis, church=False):
    bx, by, bz = base
    uv = (vis, 1.0)
    cs, sn = math.cos(yaw), math.sin(yaw)

    def P(lx, ly, lz):
        return np.array([bx + lx * cs + lz * sn, by + ly, bz - lx * sn + lz * cs])

    center = P(0, wh / 2, 0)
    hl, hw = L / 2, W / 2
    for q in ([(hl, 0, -hw), (hl, 0, hw), (hl, wh, hw), (hl, wh, -hw)], [(-hl, 0, -hw), (-hl, 0, hw), (-hl, wh, hw), (-hl, wh, -hw)],
              [(-hl, 0, hw), (hl, 0, hw), (hl, wh, hw), (-hl, wh, hw)], [(-hl, 0, -hw), (hl, 0, -hw), (hl, wh, -hw), (-hl, wh, -hw)]):
        pts = [P(*v) for v in q]
        mb.face(pts, wall, 0.15, hint=np.mean(pts, 0) - center, uv=uv)
    for sgn in (1, -1):   # alınlıklar (kısa kenarlarda üçgen)
        pts = [P(sgn * hl, wh, -hw), P(sgn * hl, wh, hw), P(sgn * hl, wh + rh, 0)]
        mb.face(pts, wall, 0.15, hint=P(sgn * hl * 2, wh, 0) - P(0, wh, 0), uv=uv)
    o = 0.5
    ridge_a, ridge_b = P(-hl - o, wh + rh, 0), P(hl + o, wh + rh, 0)
    for sgn in (1, -1):
        eave_a, eave_b = P(-hl - o, wh - 0.35, sgn * (hw + o)), P(hl + o, wh - 0.35, sgn * (hw + o))
        pts = [eave_a, eave_b, ridge_b, ridge_a]
        mb.face(pts, roof, 0.25, hint=P(0, wh + rh, sgn * hw) - P(0, wh, 0), uv=uv)
    # Kapı ve pencereler (gece yanan pencereler ayrı nesnede)
    door_side = 1
    pts = [P(-0.7, 0.9, door_side * (hw + 0.04)), P(0.7, 0.9, door_side * (hw + 0.04)), P(0.7, 3.0, door_side * (hw + 0.04)), P(-0.7, 3.0, door_side * (hw + 0.04))]
    mb.face(pts, (0.15, 0.10, 0.07), 0.2, hint=P(0, 2, 2 * hw) - P(0, 2, 0), uv=uv)
    rows = [(1.6, 2.9)] if not church else [(2.2, 6.4)]
    if not church and wh > 5.6:
        rows = [(1.5, 2.6), (wh - 2.1, wh - 1.0)]
    nwin = max(2, int(L / 3.2))
    for side in (1, -1):
        for k in range(nwin):
            lx = -hl + (k + 0.5) * L / nwin
            if side == door_side and abs(lx) < 1.6:
                continue
            for (y0, y1) in rows:
                lit = rng.random() < 0.62
                c = (np.array((1.0, 0.76, 0.42)) * rng.uniform(0.75, 1.0)) if lit else np.array((0.04, 0.04, 0.05))
                w = 0.55 if not church else 0.7
                pts = [P(lx - w, y0, side * (hw + 0.06)), P(lx + w, y0, side * (hw + 0.06)), P(lx + w, y1, side * (hw + 0.06)), P(lx - w, y1, side * (hw + 0.06))]
                win.face(pts, tuple(c), 0.85, hint=P(0, 2, side * 2 * hw) - P(0, 2, 0), uv=uv)
    for sgn in (1, -1):
        lit = rng.random() < 0.5
        c = np.array((1.0, 0.78, 0.45)) if lit else np.array((0.04, 0.04, 0.05))
        pts = [P(sgn * (hl + 0.06), wh - 0.2, -0.6), P(sgn * (hl + 0.06), wh - 0.2, 0.6), P(sgn * (hl + 0.06), wh + 1.0, 0.6), P(sgn * (hl + 0.06), wh + 1.0, -0.6)]
        win.face(pts, tuple(c), 0.85, hint=P(sgn * 2 * hl, 2, 0) - P(0, 2, 0), uv=uv)


def boat(mb, x, z, hull, yaw, vis):
    uv = (vis, 1.0)
    cs, sn = math.cos(yaw), math.sin(yaw)

    def P(lx, ly, lz):
        return np.array([x + lx * cs + lz * sn, ly, z - lx * sn + lz * cs])

    L, W, Hh = 9.0, 3.0, 1.5
    top = [P(-L / 2, Hh, -W / 2), P(L / 2 - 1.5, Hh, -W / 2), P(L / 2 + 0.6, Hh, 0), P(L / 2 - 1.5, Hh, W / 2), P(-L / 2, Hh, W / 2)]
    bot = [P(-L / 2 + 0.4, -0.4, -W / 2 + 0.5), P(L / 2 - 1.8, -0.4, -W / 2 + 0.5), P(L / 2 - 0.2, -0.4, 0), P(L / 2 - 1.8, -0.4, W / 2 - 0.5), P(-L / 2 + 0.4, -0.4, W / 2 - 0.5)]
    c = P(0, 0.5, 0)
    for k in range(5):
        pts = [bot[k], bot[(k + 1) % 5], top[(k + 1) % 5], top[k]]
        mb.face(pts, hull, 0.3, hint=np.mean(pts, 0) - c, uv=uv)
    mb.face(top, (0.45, 0.36, 0.25), 0.2, hint=(0, 1, 0), uv=uv)
    mb.box(P(-1.2, Hh, 0), (2.6, 2.0, 2.2), yaw, (0.90, 0.90, 0.88), 0.2, uv=uv)


def lighthouse(H, VIS, coll):
    log("deniz feneri")
    mb, lamp = MB(), MB()
    x, z = LIGHTHOUSE
    g = float(sample(H, x, z)) - 0.5
    vis = float(sample(VIS, x, z))
    uv = (vis, 1.0)
    seg = 12
    bands = [(0, 4, (0.92, 0.92, 0.90)), (4, 7, (0.70, 0.10, 0.09)), (7, 12, (0.92, 0.92, 0.90)),
             (12, 15, (0.70, 0.10, 0.09)), (15, 20, (0.92, 0.92, 0.90))]

    def ring(y, r):
        return [np.array([x + r * math.cos(2 * np.pi * k / seg), g + y, z + r * math.sin(2 * np.pi * k / seg)]) for k in range(seg)]

    for (y0, y1, c) in bands:
        r0, r1 = 3.4 - 0.04 * y0, 3.4 - 0.04 * y1
        a, b = ring(y0, r0), ring(y1, r1)
        for k in range(seg):
            pts = [a[k], a[(k + 1) % seg], b[(k + 1) % seg], b[k]]
            mb.face(pts, c, 0.25, hint=np.mean(pts, 0) - np.array([x, g + (y0 + y1) / 2, z]), uv=uv)
    gal_lo, gal_hi = ring(20.0, 3.8), ring(20.6, 3.8)
    for k in range(seg):
        pts = [gal_lo[k], gal_lo[(k + 1) % seg], gal_hi[(k + 1) % seg], gal_hi[k]]
        mb.face(pts, (0.15, 0.15, 0.16), 0.3, hint=np.mean(pts, 0) - np.array([x, g + 20.3, z]), uv=uv)
    mb.face(gal_hi, (0.18, 0.18, 0.19), 0.3, hint=(0, 1, 0), uv=uv)
    la, lb = ring(20.6, 1.8), ring(23.6, 1.8)
    for k in range(seg):
        pts = [la[k], la[(k + 1) % seg], lb[(k + 1) % seg], lb[k]]
        lamp.face(pts, (1.0, 0.93, 0.75), 0.9, hint=np.mean(pts, 0) - np.array([x, g + 22, z]), uv=uv)
    cap, apex = ring(23.6, 2.3), np.array([x, g + 26.2, z])
    for k in range(seg):
        mb.face([cap[k], cap[(k + 1) % seg], apex], (0.62, 0.10, 0.09), 0.3, hint=np.mean([cap[k], cap[(k + 1) % seg]], 0) - np.array([x, g + 23.6, z]), uv=uv)
    mb.face(cap, (0.62, 0.10, 0.09), 0.3, hint=(0, -1, 0), uv=uv)
    # Bekçi evi
    house(mb, MB(), (x - 11, g, z + 4), 7, 5, 3.8, 2.4, 0.3, (0.92, 0.92, 0.88), (0.62, 0.10, 0.09), np.random.default_rng(9), vis)
    return mb.build("Lighthouse", "Fjord_Props", coll), lamp.build("LighthouseLamp", "Fjord_Lamp", coll), (x, g + 22.1, z)


def ice(H, VIS, courses, coll):
    log("buzdağları ve buz parçaları")
    rng = np.random.default_rng(13)
    main = CHANNELS["main"]
    s_front = main.length - 60
    segs = []
    for c in courses:
        if c["kind"] in ("arcade", "race"):
            chain = ([c["spawn"]] if c["kind"] == "arcade" else []) + c["points"] + ([c["points"][0]] if c["kind"] == "race" else [])
            for a, b in zip(chain[:-1], chain[1:]):
                segs.append((np.array([a[0], a[2]]), np.array([b[0], b[2]])))

    def near_course(x, z, r):
        p = np.array([x, z])
        for a, b in segs:
            ab = b - a
            t = np.clip(np.dot(p - a, ab) / max(np.dot(ab, ab), 1e-6), 0, 1)
            if np.linalg.norm(p - (a + t * ab)) < r:
                return True
        return False

    berg, floes = MB(), MB()
    ico_v, ico_f = icosphere()
    placed = []
    tries = 0
    while len(placed) < 42 and tries < 3000:
        tries += 1
        s = s_front - rng.exponential(1300)
        if s < main.nearest_s(250, -4400):
            continue
        p, a = main.at(s)
        lateral = rng.uniform(-1, 1) * max(a[1] - 70, 30)
        k = min(len(main.pts) - 2, int(np.searchsorted(main.arc, s)))
        tan = main.pts[k + 1] - main.pts[k]
        tan /= np.linalg.norm(tan)
        x, z = p[0] - tan[1] * lateral, p[1] + tan[0] * lateral
        if sample(H, x, z) > -20 or near_course(x, z, 110) or any(math.hypot(x - qx, z - qz) < 70 for qx, qz in placed):
            continue
        placed.append((x, z))
        w = rng.uniform(14, 55) * (1.3 if s > s_front - 900 else 1.0)
        hgt = rng.uniform(6, 24)
        iceberg(berg, ico_v, ico_f, x, z, w, rng.uniform(0.6, 1.0) * w, hgt, rng, float(sample(VIS, x, z)))
    for _ in range(320):
        s = s_front - rng.exponential(500)
        p, a = main.at(s)
        lateral = rng.uniform(-1, 1) * max(a[1] - 20, 20)
        k = min(len(main.pts) - 2, int(np.searchsorted(main.arc, s)))
        tan = main.pts[k + 1] - main.pts[k]
        tan /= np.linalg.norm(tan)
        x, z = p[0] - tan[1] * lateral, p[1] + tan[0] * lateral
        if sample(H, x, z) > -3 or any(math.hypot(x - qx, z - qz) < 40 for qx, qz in placed):
            continue
        r = rng.uniform(2.5, 9.0)
        rim = [np.array([x + r * rng.uniform(0.7, 1.1) * math.cos(t), 0.12, z + r * rng.uniform(0.7, 1.1) * math.sin(t)])
               for t in np.linspace(0, 2 * np.pi, 7)[:-1] + rng.uniform(0, 1)]
        top = np.array([x, 0.35, z])
        c = (0.86, 0.92, 0.96) if rng.random() < 0.7 else (0.74, 0.86, 0.93)
        for i in range(6):
            floes.face([rim[i], rim[(i + 1) % 6], top], c, 0.5, hint=(0, 1, 0), uv=(float(sample(VIS, x, z)), 1.0))
    log(f"  {len(placed)} buzdağı")
    return berg.build("Icebergs", "Fjord_Ice", coll), floes.build("IceFloes", "Fjord_Ice", coll)


def icosphere():
    t = (1 + 5 ** 0.5) / 2
    v = [(-1, t, 0), (1, t, 0), (-1, -t, 0), (1, -t, 0), (0, -1, t), (0, 1, t), (0, -1, -t), (0, 1, -t),
         (t, 0, -1), (t, 0, 1), (-t, 0, -1), (-t, 0, 1)]
    f = [(0, 11, 5), (0, 5, 1), (0, 1, 7), (0, 7, 10), (0, 10, 11), (1, 5, 9), (5, 11, 4), (11, 10, 2), (10, 7, 6), (7, 1, 8),
         (3, 9, 4), (3, 4, 2), (3, 2, 6), (3, 6, 8), (3, 8, 9), (4, 9, 5), (2, 4, 11), (6, 2, 10), (8, 6, 7), (9, 8, 1)]
    v = [np.array(p, float) / np.linalg.norm(p) for p in v]
    cache = {}

    def mid(a, b):
        key = (min(a, b), max(a, b))
        if key not in cache:
            m = v[a] + v[b]
            v.append(m / np.linalg.norm(m))
            cache[key] = len(v) - 1
        return cache[key]

    nf = []
    for a, b, c in f:
        ab, bc, ca = mid(a, b), mid(b, c), mid(c, a)
        nf += [(a, ab, ca), (b, bc, ab), (c, ca, bc), (ab, bc, ca)]
    return np.array(v), nf


def iceberg(mb, iv, ifs, x, z, w, d, hgt, rng, vis):
    disp = rng.uniform(0.75, 1.15, len(iv))
    tabular = rng.random() < 0.35
    pts = []
    for k, p in enumerate(iv):
        q = p * disp[k]
        y = q[1]
        if tabular and y > 0.25:
            y = 0.25 + (y - 0.25) * 0.15
        pts.append(np.array([x + q[0] * w * 0.5, max(y * hgt * (1.6 if not tabular else 2.4) - hgt * 0.35, -4.0), z + q[2] * d * 0.5]))
    center = np.array([x, hgt * 0.2, z])
    for a, b, c in ifs:
        tri = [pts[a], pts[b], pts[c]]
        cy = np.mean([p[1] for p in tri])
        if cy < -3.5:
            continue
        nb = np.cross(tri[1] - tri[0], tri[2] - tri[0])
        up = abs(nb[1]) / max(np.linalg.norm(nb), 1e-9)
        col = lerp((0.45, 0.68, 0.85), (0.72, 0.86, 0.94), np.clip(cy / max(hgt, 1), 0, 1))
        col = lerp(col, (0.94, 0.97, 0.99), smoothstep(0.55, 0.85, up))
        mb.face(tri, tuple(np.asarray(col)), 0.6, hint=np.mean(tri, 0) - center, uv=(vis, 1.0))


# ---------------------------------------------------------------- önizleme ve dışa aktarma

def save_png(path, rgb):
    hgt, wid = rgb.shape[:2]
    img = bpy.data.images.new(os.path.basename(path), wid, hgt, alpha=True)
    rgba = np.concatenate([np.clip(rgb, 0, 1), np.ones((hgt, wid, 1))], -1).astype(np.float32)
    img.pixels.foreach_set(rgba.ravel())
    img.filepath_raw = path
    img.file_format = 'PNG'
    img.save()
    bpy.data.images.remove(img)


def map_preview(path, H, COL, VIS, AO, courses):
    n_ = shading_inputs(H)[0]
    L = -sun_dir_unity()
    lam = np.clip(np.einsum("ijk,k->ij", n_, L), 0, 1) * VIS
    img = COL * (0.35 * AO + 0.85 * lam)[..., None]
    water = H < 0.0
    depth = np.clip(-H / 40, 0, 1)
    img = np.where(water[..., None], lerp((0.12, 0.30, 0.34), (0.04, 0.16, 0.22), depth), img)
    img = img ** (1 / 1.15)
    colors_ = {"arcade": (1.0, 0.55, 0.1), "race": (0.2, 0.9, 1.0), "dogfight": (1.0, 0.2, 0.2)}
    for c in courses:
        col = np.array(colors_[c["kind"]])
        pts = c["points"] if c["kind"] != "dogfight" else []
        for p in pts:
            ix, iz = int((p[0] + EXT) / STEP), int((p[2] + EXT) / STEP)
            img[max(0, iz - 3):iz + 4, max(0, ix - 3):ix + 4] = col
        if c["kind"] == "dogfight":
            a = c["points"][0]
            t = np.linspace(0, 2 * np.pi, 400)
            for xx, zz in zip(a[0] + c["arenaRadius"] * np.cos(t), a[2] + c["arenaRadius"] * np.sin(t)):
                ix, iz = int((xx + EXT) / STEP), int((zz + EXT) / STEP)
                if 0 <= ix < N and 0 <= iz < N:
                    img[iz, ix] = col
    save_png(path, img)


def setup_view_and_render(prefix):
    scene = bpy.context.scene
    scene.render.engine = 'BLENDER_WORKBENCH'
    world = bpy.data.worlds.new("Gokyuzu")
    world.color = (0.55, 0.68, 0.84)
    scene.world = world
    for ob in bpy.data.objects:
        if ob.type == 'MESH' and "Lit" in ob.data.color_attributes:
            ob.data.color_attributes.active_color = ob.data.color_attributes["Lit"]
    sh = scene.display.shading
    sh.light = 'FLAT'
    for ct in ('ATTRIBUTE', 'VERTEX'):
        try:
            sh.color_type = ct
            break
        except Exception:
            pass
    sh.show_shadows = False
    sh.show_cavity = False
    sh.background_type = 'WORLD'
    sd = sun_dir_unity()
    scene.display.light_direction = (-sd[0], -sd[2], -sd[1])
    scene.render.resolution_x, scene.render.resolution_y = 1280, 720
    cam_data = bpy.data.cameras.new("PreviewCam")
    cam_data.clip_end = 20000
    cam_data.lens = 24
    cam = bpy.data.objects.new("PreviewCam", cam_data)
    scene.collection.objects.link(cam)
    scene.camera = cam
    views = {
        "agiz": ((300, -6100, 300), (-100, -2600, 120)),
        "bogaz": ((1050, -1100, 130), (1900, -560, 150)),
        "buzul": ((-150, 1250, 330), (420, 3300, 250)),
        "gol": ((1700, 1700, 520), (3100, 880, 260)),
    }
    for key, (eye, look) in views.items():
        e = np.array(eye, float)
        l = np.array(look, float)
        cam.location = (e[0], e[1], e[2])
        d = l - e
        cam.rotation_euler = (math.atan2(math.hypot(d[0], d[1]), -d[2]), 0.0, math.atan2(d[1], d[0]) - math.pi / 2)
        scene.render.filepath = f"{prefix}_{key}.png"
        bpy.ops.render.render(write_still=True)
        log(f"  önizleme {key}")


def water_plane(coll):
    """Önizleme ve .blend için deniz düzlemi (Unity kendi suyunu kurar; FBX'e girmez)."""
    me = bpy.data.meshes.new("Deniz")
    me.from_pydata([(-EXT, -EXT, 0), (EXT, -EXT, 0), (EXT, EXT, 0), (-EXT, EXT, 0)], [], [(0, 1, 2, 3)])
    for name, c in (("Col", (0.06, 0.20, 0.25, 0.9)), ("Lit", (0.07, 0.22, 0.28, 1.0))):
        ca = me.color_attributes.new(name, 'BYTE_COLOR', 'POINT')
        for d in ca.data:
            d.color_srgb = c
    me.color_attributes.active_color = me.color_attributes["Lit"]
    me.materials.append(material("Deniz"))
    ob = bpy.data.objects.new("Deniz", me)
    coll.objects.link(ob)
    return ob


def configure_viewports():
    """Kaydedilen .blend açıldığında tüm harita görünsün: uzak kırpma, vertex rengi."""
    for screen in bpy.data.screens:
        for area in screen.areas:
            if area.type != 'VIEW_3D':
                continue
            for space in area.spaces:
                if space.type != 'VIEW_3D':
                    continue
                space.clip_end = 30000
                space.clip_start = 1
                try:
                    space.shading.type = 'SOLID'
                    space.shading.color_type = 'ATTRIBUTE'
                except Exception:
                    pass
                try:
                    r3d = space.region_3d
                    r3d.view_location = (0, -1000, 0)
                    r3d.view_distance = 9000
                except Exception:
                    pass


def export_fbx(objects, path):
    # Unity FBX'i (-x, z, -y) okur: nesneyi z etrafında 180 derece çevirerek yaz, sonra geri al
    # (örgü verisine dokunmaz; özel normaller bozulmaz). Unity'de her nesnenin dönüşü (0, 180, 0) olur.
    for ob in objects:
        ob.rotation_euler = (0.0, 0.0, math.pi)
    bpy.ops.object.select_all(action='DESELECT')
    for ob in objects:
        ob.select_set(True)
    bpy.context.view_layer.objects.active = objects[0]
    bpy.ops.export_scene.fbx(
        filepath=path, use_selection=True, object_types={'MESH'},
        apply_unit_scale=True, apply_scale_options='FBX_SCALE_UNITS',
        axis_forward='-Z', axis_up='Y', bake_space_transform=True,
        mesh_smooth_type='OFF', use_mesh_modifiers=False, use_tspace=False, colors_type='SRGB',
        add_leaf_bones=False, bake_anim=False, path_mode='STRIP', embed_textures=False)
    for ob in objects:
        ob.rotation_euler = (0.0, 0.0, 0.0)


def main():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    define_channels()
    H, lake_mask, village_mask = build_height()
    NRM, SLOPE = shading_inputs(H)
    log("güneş gölgesi pişiriliyor")
    VIS = sun_visibility(H)
    log("ortam kapanması pişiriliyor")
    AO = ambient_occlusion(H)
    COL, SM, ice_mask = colors(H, NRM, SLOPE, lake_mask, village_mask)
    gl = CHANNELS["glacier"]
    veg_ok = (~lake_mask) & (~ice_mask) & (village_mask < 0.2)
    for rw in RUNWAYS:
        veg_ok &= ~runway_mask(rw, 90.0)
    veg_ok = veg_ok.astype(float)
    courses = build_courses(H)

    coll = bpy.data.collections.new("BuzulFiyortu")
    bpy.context.scene.collection.children.link(coll)
    terrain_chunks(H, NRM, COL, SM, VIS, AO, coll)
    trees(H, SLOPE, veg_ok, VIS, AO, coll)
    vmb, win, rmb = MB(), MB(), MB()
    pier = village(H, VIS, vmb, win)
    camp = runway_props(H, VIS, rmb, vmb, win)
    vmb.build("Village", "Fjord_Props", coll)
    win.build("Windows", "Fjord_Windows", coll)
    rmb.build("Runways", "Fjord_Props", coll)
    lh, lamp, lamp_pos = lighthouse(H, VIS, coll)
    bergs, floes = ice(H, VIS, courses, coll)

    front_s = CHANNELS["main"].length
    fp, _ = CHANNELS["main"].at(front_s)
    valley_photo, valley_falls = falls_photo(H, CHANNELS["valley"], 0.0, 900.0, 140.0)
    gorge = CHANNELS["gorge"]
    gorge_photo, gorge_falls = falls_photo(H, gorge, gorge.length * 0.55, gorge.length, 130.0)
    log(f"şelaleler: vadi {valley_falls}, boğaz {gorge_falls}")
    lh_ground = float(sample(H, LIGHTHOUSE[0], LIGHTHOUSE[1]))

    def v3(p):
        return {"x": float(p[0]), "y": float(p[1]), "z": float(p[2])}
    meta = {
        "extent": EXT, "n": N, "heightScale": HEIGHT_SCALE, "heightOffset": HEIGHT_OFFSET, "waterLevel": WATER,
        "sunEuler": {"x": SUN_EULER[0], "y": SUN_EULER[1], "z": 0.0},
        "village": {"x": VILLAGE[0], "y": VILLAGE_LEVEL, "z": VILLAGE[1]},
        "lighthouseLamp": {"x": lamp_pos[0], "y": lamp_pos[1], "z": lamp_pos[2]},
        "lake": {"x": LAKE[0], "y": LAKE_LEVEL, "z": LAKE[1]},
        "glacierFront": {"x": float(fp[0]), "y": 40.0, "z": float(fp[1])},
        "runways": [dict(rw) for rw in RUNWAYS],
        "pois": {
            "lighthouse": v3((LIGHTHOUSE[0], lh_ground, LIGHTHOUSE[1])),
            "village": v3((VILLAGE[0], VILLAGE_LEVEL, VILLAGE[1])),
            "lakeCamp": v3(camp),
            "glacierPhoto": v3(glacier_photo(H)),
            "valleyFallsPhoto": v3(valley_photo),
            "gorgeFallsPhoto": v3(gorge_photo),
        },
        "balloons": [v3(p) for p in course_balloons(H, courses)],
        "courses": [{
            "id": c["id"], "kind": c["kind"], "radius": c["radius"],
            "spawn": {"x": c["spawn"][0], "y": c["spawn"][1], "z": c["spawn"][2]},
            "points": [{"x": p[0], "y": p[1], "z": p[2]} for p in c["points"]],
            "arenaRadius": c.get("arenaRadius", 0.0), "ceiling": c.get("ceiling", 0.0),
        } for c in courses],
    }
    stats = {"min": float(H.min()), "max": float(H.max())}
    log(f"yükseklik {stats['min']:.0f} .. {stats['max']:.0f} m")

    if PREVIEW:
        map_preview(f"{PREVIEW}_harita.png", H, COL, VIS, AO, courses)
        log("harita önizlemesi yazıldı")
        water_plane(bpy.context.scene.collection)
        setup_view_and_render(PREVIEW)
        for ob in coll.objects:   # önizleme rengi FBX'e girmesin
            ca = ob.data.color_attributes
            if "Lit" in ca:
                ca.remove(ca["Lit"])
            if "Col" in ca:
                ca.active_color = ca["Col"]

    if EXPORT:
        os.makedirs(OUT, exist_ok=True)
        q = np.clip(np.round((H + HEIGHT_OFFSET) * HEIGHT_SCALE), 0, 65535).astype("<u2")
        with open(os.path.join(OUT, "Fjord_Height.bytes"), "wb") as f:
            f.write(q.tobytes())
        with open(os.path.join(OUT, "Fjord_Meta.json"), "w", encoding="utf-8") as f:
            json.dump(meta, f, indent=1)
        objs = [o for o in coll.objects if o.type == 'MESH']
        export_fbx(objs, os.path.join(OUT, "BuzulFiyortu.fbx"))
        log(f"FBX: {len(objs)} nesne")

    # Blender'da incelemek için: güneş, kamera, açıklama
    sun = bpy.data.lights.new("Gunes", 'SUN')
    sun.energy = 3.0
    sun_ob = bpy.data.objects.new("Gunes", sun)
    sd = blender_vec(sun_dir_unity())
    sun_ob.rotation_euler = (math.atan2(math.hypot(sd[0], sd[1]), -sd[2]), 0.0, math.atan2(sd[1], sd[0]) - math.pi / 2)
    bpy.context.scene.collection.objects.link(sun_ob)
    txt = bpy.data.texts.new("BENIOKU")
    txt.write(__doc__)
    configure_viewports()
    os.makedirs(os.path.dirname(BLEND), exist_ok=True)
    bpy.ops.wm.save_as_mainfile(filepath=BLEND, compress=True)
    log(f"bitti: {BLEND}")


main()
