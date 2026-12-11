"""Pseudo-3D race demo v2: Mode-7 floor + high-quality lit sprite stacks.
Improvements over mode7_demo.py (v1):
  ships: 5 cm voxels (v1: 17 cm), light computed per frame from a fixed world sun,
         per-voxel normals + AO, one outline per ship, contact shadow, glowing engines
  scene: detailed track (panels, neon edges, light barriers), city ground,
         sprite-stacked towers with lit windows, light pylons, skyline, haze, bloom,
         2x2 supersampled floor (less shimmer), 640x360 internal resolution
python3 -I Tools/Graphics2D/mode7_v2.py <vol_dir(*.npz)> <out_dir> [--seconds 10] [--fps 24]
"""
import sys, os, math, glob, argparse, subprocess
import numpy as np
from PIL import Image, ImageDraw, ImageFilter

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import proc
import stackr as R

W, H = 640, 360       # overridden by --res
HZ = 112
FOV = 72
F = (W / 2) / math.tan(math.radians(FOV / 2))
CAM_H, CAM_BACK = 5.2, 12.5
MPP = 0.2
TEX = 3200
TRACK_W = 28.0
NEAR_PAD = 60.0   # metres: closer than this, boost pads are drawn as exact shapes
PADS = []         # [(polygon world xy (n,2), rgb)] in draw order
SUN = np.array([-0.55, 0.45, 0.70])  # world (x east, y north, z up)
FOG = np.array([86, 60, 110])


def catmull(points, n_per=80):
    P = np.array(points, float)
    out = []
    for i in range(len(P)):
        p0, p1, p2, p3 = P[i - 1], P[i], P[(i + 1) % len(P)], P[(i + 2) % len(P)]
        for t in np.linspace(0, 1, n_per, endpoint=False):
            t2, t3 = t * t, t * t * t
            out.append(0.5 * ((2 * p1) + (-p0 + p2) * t + (2 * p0 - 5 * p1 + 4 * p2 - p3) * t2 + (-p0 + 3 * p1 - 3 * p2 + p3) * t3))
    return np.array(out)


def up(a, n):
    return np.array(Image.fromarray((np.clip(a, 0, 1) * 255).astype(np.uint8)).resize((n, n), Image.BILINEAR)) / 255


def build_world():
    S = TEX * MPP
    ctrl = [(0.18, 0.20), (0.55, 0.12), (0.84, 0.22), (0.88, 0.48), (0.70, 0.58), (0.78, 0.82),
            (0.50, 0.90), (0.26, 0.80), (0.34, 0.56), (0.14, 0.44)]
    path = catmull([(x * S, y * S) for x, y in ctrl], 90)
    seg = np.linalg.norm(np.roll(path, -1, 0) - path, axis=1)
    s_arr = np.concatenate([[0], np.cumsum(seg)])[:-1]
    # ---------------- ground: night city blocks
    yy, xx = np.mgrid[0:TEX, 0:TEX]
    n = up(proc.fbm(512, 4, 5, seed=11), TEX)
    block = 60 / MPP / 1  # 60 m city blocks
    street = ((xx % int(block)) < 8 / MPP) | ((yy % int(block)) < 8 / MPP)
    base = proc.ramp(n, [(0.2, '#0b0f1c'), (0.6, '#131a2c'), (0.9, '#1b2440')])[..., :3]
    base[street] = np.array([0.10, 0.12, 0.20])
    rng = np.random.default_rng(4)
    lights = (rng.random((TEX, TEX)) > 0.9985) & ~street
    base[lights] = np.array([1.0, 0.8, 0.45])
    sl = street & (((xx + yy) % 40) < 2)
    base[sl] = np.array([1.0, 0.6, 0.25])
    ground = Image.fromarray((np.clip(base, 0, 1) * 255).astype(np.uint8))
    # Everything with edges is drawn at 2x and box-reduced -> antialiased lines
    # (aliased lines in the texture become big staircases close to the camera).
    A = 2
    px = [(x / MPP * A, y / MPP * A) for x, y in path] + [(path[0][0] / MPP * A, path[0][1] / MPP * A)]
    wpx = TRACK_W / MPP * A

    def stroke(dr, pts, width, fill):
        r = width / 2
        for i in range(len(pts) - 1):
            c = fill(i) if callable(fill) else fill
            dr.line([pts[i], pts[i + 1]], fill=c, width=int(width))
            x, y = pts[i]
            dr.ellipse([x - r, y - r, x + r, y + r], fill=c)
    big = Image.new('RGBA', (TEX * A, TEX * A), (0, 0, 0, 0))
    d = ImageDraw.Draw(big)
    stroke(d, px, wpx + 30 * A, (26, 28, 40, 255))
    stroke(d, px, wpx + 22 * A, lambda i: (255, 240, 250, 255) if i % 9 < 2 else (58, 62, 84, 255))
    stroke(d, px, wpx + 14 * A, (16, 18, 28, 255))
    stroke(d, px, wpx, (44, 49, 62, 255))
    mask_big = Image.new('L', big.size, 0)
    stroke(ImageDraw.Draw(mask_big), px, wpx, 255)
    img = ground.convert('RGBA')
    img.alpha_composite(big.reduce(A))
    del big
    road = np.asarray(mask_big.reduce(A)) > 250
    del mask_big
    a = np.asarray(img.convert('RGB')).astype(float)
    grit = up(proc.fbm(512, 48, 3, seed=5), TEX)
    stain = up(proc.fbm(256, 6, 4, seed=9), TEX)
    a[road] = np.array([44, 49, 62]) + (grit[road, None] - 0.5) * 18 - np.clip(stain[road, None] - 0.55, 0, 1) * 40
    img = Image.fromarray(np.clip(a, 0, 255).astype(np.uint8)).convert('RGBA')
    # markings overlay at 2x
    ov = Image.new('RGBA', (TEX * A, TEX * A), (0, 0, 0, 0))
    d = ImageDraw.Draw(ov)
    S2 = A / MPP
    tang = np.roll(path, -1, 0) - path
    tang /= np.linalg.norm(tang, axis=1, keepdims=True)
    nrm = np.stack([-tang[:, 1], tang[:, 0]], 1)
    acc = 0.0
    for k in range(len(path)):
        acc += seg[k]
        if acc >= 6:
            acc = 0
            p0 = (path[k] + nrm[k] * TRACK_W / 2) * S2
            p1 = (path[k] - nrm[k] * TRACK_W / 2) * S2
            d.line([tuple(p0), tuple(p1)], fill=(30, 34, 46, 255), width=2 * A)
    for side, col in ((1, (90, 240, 255, 255)), (-1, (255, 70, 200, 255))):
        e = [tuple((path[k] + nrm[k] * side * (TRACK_W / 2 - 0.8)) * S2) for k in range(len(path))]
        e.append(e[0])
        stroke(d, e, 5 * A, col)
    for lane in (-1 / 6, 1 / 6):
        for k in range(0, len(path), 10):
            q0 = (path[k] + nrm[k] * lane * TRACK_W) * S2
            q1 = (path[(k + 4) % len(path)] + nrm[(k + 4) % len(path)] * lane * TRACK_W) * S2
            d.line([tuple(q0), tuple(q1)], fill=(120, 130, 150, 255), width=3 * A)

    def fr(k):
        return path[k % len(path)], tang[k % len(path)], nrm[k % len(path)]
    p, t, nr = fr(0)
    cells = 14
    for i in range(cells):
        for j in range(3):
            c = (235, 235, 240, 255) if (i + j) % 2 == 0 else (18, 18, 22, 255)
            cs = TRACK_W / cells
            o = p + nr * (-TRACK_W / 2 + i * cs) + t * (j * cs)
            q = [o, o + nr * cs, o + nr * cs + t * cs, o + t * cs]
            d.polygon([(x * S2, y * S2) for x, y in q], fill=c)
    img.alpha_composite(ov.reduce(A))
    tex_nopad = np.asarray(img.convert('RGB'))
    ov = Image.new('RGBA', (TEX * A, TEX * A), (0, 0, 0, 0))
    d = ImageDraw.Draw(ov)
    for k, side in ((150, -1), (360, 1), (600, -1), (760, 1)):
        # one large arrow with a soft glow instead of a row of thin chevrons:
        # thin stripes repeating along the direction of travel strobe/flicker at speed
        p, t, nr = fr(k)
        c = p + nr * side * TRACK_W * 0.22
        base_q = [c - nr * 4.4 - t * 1.0, c + nr * 4.4 - t * 1.0, c + nr * 4.4 + t * 9.5, c - nr * 4.4 + t * 9.5]
        d.polygon([tuple(v * S2) for v in base_q], fill=(70, 56, 12, 255))
        PADS.append((np.array(base_q), (70, 56, 12)))
        for grow, col in ((0.9, (150, 120, 20, 255)), (0.0, (255, 226, 80, 255))):
            o = c + t * 1.2
            arrow = [o - nr * (3.4 + grow) - t * grow, o + t * (4.2 + grow), o + nr * (3.4 + grow) - t * grow,
                     o + nr * (3.4 + grow) + t * (2.6 - grow), o + t * (7.6 + grow * 0.5), o - nr * (3.4 + grow) + t * (2.6 - grow)]
            d.polygon([tuple(v * S2) for v in arrow], fill=col)
            PADS.append((np.array(arrow), col[:3]))
    img.alpha_composite(ov.reduce(A))
    del ov
    img = img.convert('RGB')
    tex = np.asarray(img)
    # ---------------- scenery placement
    dist_road = None
    towers, pylons = [], []
    acc = 0.0
    for k in range(len(path)):
        acc += seg[k]
        if acc > 26:
            acc = 0
            for side in (1, -1):
                pylons.append((path[k] + nrm[k] * side * (TRACK_W / 2 + 6), side))
    pts = path[::4]
    for _ in range(4000):
        if len(towers) >= 70:
            break
        q = rng.random(2) * S
        dmin = np.min(np.linalg.norm(pts - q, axis=1))
        if 26 < dmin < 110 and all(np.linalg.norm(q - t_[0]) > 26 for t_ in towers):
            towers.append((q, rng.integers(0, 6), rng.random() * math.pi))
    G['tex_nopad'] = tex_nopad.astype(np.float32)
    return tex, path, s_arr, seg.sum(), tang, towers, pylons


def tower_volume(seed):
    """Procedural sprite-stack building: footprint WxD m, height Hm, 1 m voxels, lit windows."""
    rng = np.random.default_rng(seed)
    w, dpt, h = int(rng.integers(10, 18)), int(rng.integers(10, 18)), int(rng.integers(24, 60))
    pad = 1
    occ = np.zeros((h, dpt + 2 * pad, w + 2 * pad), bool)
    occ[:, pad:-pad, pad:-pad] = True
    if rng.random() < 0.6:  # setback top
        k = int(h * rng.uniform(0.6, 0.8))
        occ[k:, :, :] = False
        occ[k:, pad + 2:-pad - 2, pad + 2:-pad - 2] = True
    body = np.array(rng.choice([[38, 44, 66], [46, 40, 62], [32, 48, 60]]), np.uint8)
    color = np.zeros(occ.shape + (3,), np.uint8)
    color[:] = body
    emit = np.zeros_like(occ)
    win = np.array(rng.choice([[255, 200, 120], [120, 230, 255], [255, 120, 210]]), np.uint8)
    L, Hh, Ww = occ.shape
    for l in range(1, L - 1, 2):
        for j in range(Hh):
            for i in range(Ww):
                if occ[l, j, i] and (not occ[l, max(0, j - 1), i] or not occ[l, min(Hh - 1, j + 1), i]
                                     or not occ[l, j, max(0, i - 1)] or not occ[l, j, min(Ww - 1, i + 1)]):
                    if (i + j) % 2 == 0 and rng.random() < 0.55:
                        color[l, j, i] = win
                        emit[l, j, i] = True
    top = np.argmax(occ[::-1].any((1, 2)))
    lt = L - 1 - top
    edge = occ[lt] & ~np.roll(occ[lt], 1, 0) | occ[lt] & ~np.roll(occ[lt], -1, 0) | occ[lt] & ~np.roll(occ[lt], 1, 1) | occ[lt] & ~np.roll(occ[lt], -1, 1)
    color[lt][edge] = win
    emit[lt][edge] = True
    return R.Volume(occ, color, emit, 1.0)


def build_sky(width):
    K = H / 360
    sky = np.zeros((HZ + 1, width, 3))
    v = np.linspace(0, 1, HZ + 1)[:, None]
    stops = [(0, (0.03, 0.03, 0.12)), (0.55, (0.16, 0.08, 0.30)), (0.85, (0.55, 0.22, 0.42)), (1.0, (0.95, 0.55, 0.45))]
    col = np.zeros((HZ + 1, 3))
    for k in range(3):
        col[:, k] = np.interp(v[:, 0], [s for s, _ in stops], [c[k] for _, c in stops])
    sky[:] = col[:, None, :]
    rng = np.random.default_rng(3)
    for _ in range(int(260 * K)):
        x, y = rng.integers(0, width), rng.integers(0, int(HZ * 0.6))
        sky[y, x] = np.array([1, 1, 1]) * rng.uniform(0.4, 1)
    mx, my, mr = int(width * 0.31), int(HZ * 0.3), 14 * K
    yy, xx = np.mgrid[0:HZ + 1, 0:width]
    dd = np.hypot(xx - mx, yy - my)
    sky += np.clip(1 - dd / (mr * 5), 0, 1)[..., None] ** 2 * np.array([0.25, 0.2, 0.35])
    edge = np.clip(mr + 0.5 - dd, 0, 1)[..., None]          # antialiased moon edge
    sky = sky * (1 - edge) + np.array([1.0, 0.93, 0.85]) * edge
    n = proc.value_noise(width, 10, np.random.default_rng(7))[0]
    hm = ((10 + 22 * n) * K).astype(int)
    for x in range(width):
        sky[HZ - hm[x]:HZ + 1, x] = sky[HZ - hm[x]:HZ + 1, x] * 0.35 + np.array([0.12, 0.07, 0.2]) * 0.65
    x = 0
    ws = max(1, int(round(K)))                               # window size in px
    while x < width:
        bw, bh = int(rng.integers(4, 14) * K), int(rng.integers(6, 34) * K)
        sky[HZ - bh:HZ + 1, x:x + bw] = np.array([0.07, 0.05, 0.13])
        for wy in range(HZ - bh + 2 * ws, HZ - ws, 3 * ws):
            for wx in range(x + ws, min(width, x + bw - ws), 2 * ws):
                if rng.random() < 0.3:
                    sky[wy:wy + ws, wx:wx + ws] = rng.choice([[1, 0.75, 0.45], [0.5, 0.9, 1.0], [1, 0.45, 0.8]])
        x += bw + int(rng.integers(0, 4) * K)
    sky[HZ - 1:HZ + 1] = sky[HZ - 1:HZ + 1] * 0.4 + np.array([1.0, 0.55, 0.6]) * 0.6
    return (np.clip(sky, 0, 1) * 255).astype(np.uint8)


def vignette():
    yy, xx = np.mgrid[0:H, 0:W]
    r = np.hypot((xx - W / 2) / (W / 2), (yy - H / 2) / (H / 2))
    return np.clip(1.08 - 0.28 * r ** 2, 0.6, 1)[..., None]


def mip_chain(tex, levels=7):
    """Pre-filtered texture pyramid (mipmaps). Sampling the level that matches the
    on-screen texel size removes the sparkle of far-away lines and lights."""
    out = [tex.astype(np.float32)]
    for _ in range(levels - 1):
        t = out[-1]
        h, w = t.shape[0] // 2 * 2, t.shape[1] // 2 * 2
        out.append(t[:h, :w].reshape(h // 2, 2, w // 2, 2, 3).mean((1, 3)))
    return out


def inside_poly(poly, X, Y):
    """Even-odd point-in-polygon for arrays of world points."""
    m = np.zeros(X.shape, bool)
    n = len(poly)
    for i in range(n):
        (x1, y1), (x2, y2) = poly[i], poly[(i + 1) % n]
        if y1 == y2:
            continue
        c = ((y1 > Y) != (y2 > Y)) & (X < (x2 - x1) * (Y - y1) / (y2 - y1) + x1)
        m ^= c
    return m


def sample_bilinear(t, fx, fy, sharp=None):
    """Bilinear sample. sharp (>=1, per row) steepens the blend when a texel is
    much bigger than a pixel (close to the camera), so edges stay crisp instead
    of smearing over many pixels ("sharp bilinear")."""
    n = t.shape[0]
    fx = np.clip(fx - 0.5, 0, n - 2); fy = np.clip(fy - 0.5, 0, n - 2)
    x0 = fx.astype(int); y0 = fy.astype(int)
    ax_ = (fx - x0)[..., None]; ay_ = (fy - y0)[..., None]
    if sharp is not None:
        k = np.asarray(sharp, np.float32).reshape(-1, 1, 1)
        ax_ = np.clip((ax_ - 0.5) * k + 0.5, 0, 1); ay_ = np.clip((ay_ - 0.5) * k + 0.5, 0, 1)
    return ((t[y0, x0] * (1 - ax_) + t[y0, x0 + 1] * ax_) * (1 - ay_)
            + (t[y0 + 1, x0] * (1 - ax_) + t[y0 + 1, x0 + 1] * ax_) * ay_)


G = {}  # world + per-frame states, shared with worker processes (fork)


def simulate(a, names):
    path, s_arr, Ltot = G['path'], G['s_arr'], G['Ltot']

    def pose(dist, lane):
        dist %= Ltot
        k = max(0, np.searchsorted(s_arr, dist) - 1)
        p, q = path[k], path[(k + 1) % len(path)]
        t = (q - p) / np.linalg.norm(q - p)
        nr = np.array([-t[1], t[0]])
        f = (dist - s_arr[k]) / max(1e-6, np.linalg.norm(q - p))
        return p + (q - p) * f + nr * lane, math.atan2(t[1], t[0])
    rng = np.random.default_rng(1)
    racers = [{'name': a.player, 'd': 0.0, 'v': 66.0, 'lane': 0.0}]
    for i, n in enumerate([n for n in names if n != a.player]):
        racers.append({'name': n, 'd': 16.0 + i * 12.0, 'v': 58 + rng.random() * 9, 'ph': rng.random() * 6.28,
                       'amp': 4 + rng.random() * 7, 'lane': 0.0})
    cam_head = pose(0, 0)[1]
    dt = 1 / a.fps
    states = []
    for fi in range(int(a.seconds * a.fps)):
        T = fi * dt
        for r in racers:
            r['d'] += r['v'] * dt
            r['lane'] = 6.0 * math.sin(T * 0.8) if r['name'] == a.player else r['amp'] * math.sin(T * 0.55 + r['ph'])
        ppos, phead = pose(racers[0]['d'], racers[0]['lane'])
        diff = (phead - cam_head + math.pi) % (2 * math.pi) - math.pi
        cam_head += diff * min(1, dt * 2.6)
        states.append((cam_head, ppos.copy(), [(r['name'],) + tuple(pose(r['d'], r['lane'])) for r in racers]))
    return states


def render_frame(fi):
    cam_head, ppos, rposes = G['states'][fi]
    tex_mips, sky, sky_w, vig = G['mips'], G['sky'], G['sky_w'], G['vig']
    vols, tvols, glow = G['vols'], G['tvols'], G['glow']
    zrow, xs, SS = G['zrow'], G['xs'], G['SS']
    fwd = np.array([math.cos(cam_head), math.sin(cam_head)])
    rgt = np.array([fwd[1], -fwd[0]])
    cam = ppos - fwd * CAM_BACK
    sun_cam = (float(SUN[:2] @ rgt), float(SUN[:2] @ fwd), float(SUN[2]))
    wx = cam[0] + fwd[0] * zrow[:, None] + rgt[0] * (xs[None, :] * zrow[:, None] / F)
    wy = cam[1] + fwd[1] * zrow[:, None] + rgt[1] * (xs[None, :] * zrow[:, None] / F)
    # texel footprint per (supersampled) pixel along the row -> mip level per row
    foot = zrow / F / SS / MPP
    foot = np.maximum(foot, zrow * zrow / (CAM_H * F) / SS / MPP * 0.5)   # foreshortening on far rows
    lvl = np.clip(np.log2(np.maximum(foot, 1e-6)), 0, len(tex_mips) - 1)
    # boost pads close to the camera are drawn as exact polygons (per supersampled
    # pixel) instead of from the 20 cm texture, which smears when magnified
    near_pads = [pp for pp in G['pads'] if np.linalg.norm(pp[0].mean(0) - cam) < NEAR_PAD + 15]
    near_n = int(np.sum(zrow < NEAR_PAD)) if near_pads else 0
    lvl[zrow < NEAR_PAD] = np.minimum(lvl[zrow < NEAR_PAD], 0.999) if near_n else lvl[zrow < NEAR_PAD]
    floor = np.zeros(wx.shape + (3,), np.float32)
    l0 = np.floor(lvl).astype(int)
    for L in np.unique(l0):
        rows = np.nonzero(l0 == L)[0]
        fr_ = (lvl[rows] - L)[:, None, None]
        tA = tex_mips[L]; sA = 2 ** L
        cA = sample_bilinear(tA, wx[rows] / MPP / sA, wy[rows] / MPP / sA)
        if L == 0 and near_n:
            sel = zrow[rows] < NEAR_PAD
            nr_ = rows[sel]
            cA_n = sample_bilinear(G['tex_nopad'], wx[nr_] / MPP, wy[nr_] / MPP)
            for poly, col in near_pads:
                cA_n[inside_poly(poly, wx[nr_], wy[nr_])] = col
            cA[sel] = cA_n
        if L + 1 < len(tex_mips):
            tB = tex_mips[L + 1]; sB = 2 ** (L + 1)
            cB = sample_bilinear(tB, wx[rows] / MPP / sB, wy[rows] / MPP / sB)
            floor[rows] = cA * (1 - fr_) + cB * fr_
        else:
            floor[rows] = cA
    fog = np.clip((zrow - 40) / 300, 0, 1)[:, None, None] ** 0.8
    floor = floor * (1 - fog) + FOG * fog
    floor = floor.reshape(H - HZ - 1, SS, W, SS, 3).mean((1, 3))
    frame = np.zeros((H, W, 3), np.float32)
    frame[HZ + 1:] = floor
    off = int((-cam_head % (2 * math.pi)) / (2 * math.pi) * sky_w)
    frame[:HZ + 1] = sky[:, (np.arange(W) + off) % sky_w]
    canvas = Image.fromarray(frame.astype(np.uint8)).convert('RGBA')
    items = []

    def proj(pos):
        rel = pos - cam
        return rel @ fwd, rel @ rgt
    for (pos, side) in G['pylons']:
        z, x = proj(pos)
        if 2 < z < 260:
            items.append((z, 'pylon', x, side))
    for (pos, kind, yaw) in G['towers']:
        z, x = proj(pos)
        if 8 < z < 320 and abs(x) < z * 1.1 + 30:
            items.append((z, 'tower', x, (kind, yaw)))
    for (n, pos, head) in rposes:
        z, x = proj(pos)
        if 3 < z < 260:
            dvec = np.array([math.cos(head), math.sin(head)])
            items.append((z, 'ship', x, (n, math.atan2(-(dvec @ rgt), dvec @ fwd))))
    # pylons are drawn antialiased on a 4x layer
    for z, kind, x, extra in sorted(items, key=lambda t: -t[0]):
        sx = W / 2 + x * F / z
        sy = HZ + CAM_H * F / z
        ppm = F / z
        squash = CAM_H / math.hypot(z, CAM_H)
        if kind == 'pylon':
            hgt, wdt, rr = 9 * ppm, max(1.0, 0.35 * ppm), max(1.2, 0.6 * ppm)
            pad = int(rr * 2 + 4)
            Q = 4
            bw_, bh_ = int(2 * pad), int(hgt + 2 * pad)
            if sx < -pad or sx > W + pad:
                continue
            lay = Image.new('RGBA', (bw_ * Q, bh_ * Q), (0, 0, 0, 0))
            dl = ImageDraw.Draw(lay)
            cx_, base = pad * Q, (bh_ - pad) * Q
            dl.rectangle([cx_ - wdt / 2 * Q, base - hgt * Q, cx_ + wdt / 2 * Q, base], fill=(24, 26, 38, 255))
            col = (120, 240, 255, 255) if extra > 0 else (255, 90, 210, 255)
            dl.ellipse([cx_ - rr * Q, base - hgt * Q - rr * Q, cx_ + rr * Q, base - hgt * Q + rr * Q], fill=col)
            lay = lay.resize((bw_, bh_), Image.BOX)
            canvas.alpha_composite(lay, (int(round(sx - pad)), int(round(sy - (bh_ - pad)))))
            continue
        if kind == 'tower':
            kind_i, yaw = extra
            if sx < -400 or sx > W + 400:
                continue
            img, shd, (cx, cy) = R.render_object(tvols[kind_i], yaw - cam_head, ppm, squash, outline=None, sun=sun_cam)
            canvas.alpha_composite(shd, (int(round(sx - cx)), int(round(sy - cy))))
            canvas.alpha_composite(img, (int(round(sx - cx)), int(round(sy - cy))))
            continue
        n, rel = extra
        if sx < -200 or sx > W + 200:
            continue
        img, shd, (cx, cy) = R.render_object(vols[n], rel, ppm, squash, sun=sun_cam)
        hover = 0.5 * ppm
        gs = max(6, int(3.2 * ppm))
        canvas.alpha_composite(shd, (int(round(sx - cx)), int(round(sy - cy))))
        g = glow.resize((gs, gs), Image.BILINEAR)
        canvas.alpha_composite(g, (int(round(sx - gs / 2)), int(round(sy - hover - gs / 2))))
        canvas.alpha_composite(img, (int(round(sx - cx)), int(round(sy - cy - hover))))
    out = R.bloom(canvas, thresh=240, radius=4 * W / 640, strength=0.6)
    arr = np.asarray(out).astype(np.float32) * vig
    out = Image.fromarray(np.clip(arr, 0, 255).astype(np.uint8))
    if G['upscale'] > 1:
        out = out.resize((W * G['upscale'], H * G['upscale']), Image.NEAREST)
    out.save(os.path.join(G['tmp'], f'f{fi:04d}.png'))
    if fi in G['stills']:
        out.save(os.path.join(G['out'], f'still_{fi:04d}.png'))
    return fi


def main():
    global W, H, HZ, F
    ap = argparse.ArgumentParser()
    ap.add_argument('vol_dir'); ap.add_argument('out')
    ap.add_argument('--seconds', type=float, default=10); ap.add_argument('--fps', type=int, default=60)
    ap.add_argument('--res', type=int, default=1280, help='internal width (16:9). 640 = old pixel look x2')
    ap.add_argument('--player', default='NOVA-A')
    ap.add_argument('--stills', default='')
    ap.add_argument('--only', default='', help='comma list of frame numbers: render just those (quick check, no video)')
    ap.add_argument('--workers', type=int, default=os.cpu_count() or 1)
    a = ap.parse_args()
    W, H = a.res, a.res * 9 // 16
    HZ = int(H * 112 / 360)
    F = (W / 2) / math.tan(math.radians(FOV / 2))
    os.makedirs(a.out, exist_ok=True)
    tex, path, s_arr, Ltot, tang, towers, pylons = build_world()
    Image.fromarray(tex).resize((900, 900)).save(os.path.join(a.out, 'track_map_v2.png'))
    names = [os.path.basename(p)[:-4] for p in sorted(glob.glob(os.path.join(a.vol_dir, '*.npz')))]
    SS = 2
    ys = (np.arange((HZ + 1) * SS, H * SS) + 0.5) / SS
    G.update(pads=PADS, path=path, s_arr=s_arr, Ltot=Ltot, towers=towers, pylons=pylons,
             mips=mip_chain(tex), sky_w=int(W * 360 / FOV), vig=vignette(),
             vols={n: R.Volume.load(os.path.join(a.vol_dir, n + '.npz')) for n in names},
             tvols=[tower_volume(s) for s in range(6)],
             glow=Image.fromarray((np.clip(proc.glow(48, '#ffd0a0'), 0, 1) * 255).astype(np.uint8), 'RGBA'),
             zrow=CAM_H * F / (ys - HZ), xs=(np.arange(W * SS) + 0.5) / SS - W / 2, SS=SS,
             upscale=max(1, 1280 // W), out=a.out, stills={int(x) for x in a.stills.split(',') if x})
    G['sky'] = build_sky(G['sky_w'])
    G['states'] = simulate(a, names)
    G['tmp'] = os.path.join(a.out, 'frames'); os.makedirs(G['tmp'], exist_ok=True)
    if a.only:
        for fi in (int(x) for x in a.only.split(',')):
            render_frame(fi)
        print('[mode7_v2] frames written to', G['tmp'])
        return
    for f_ in glob.glob(os.path.join(G['tmp'], '*.png')):
        os.remove(f_)
    n = len(G['states'])
    import multiprocessing as mp
    with mp.get_context('fork').Pool(a.workers) as pool:
        for k, _ in enumerate(pool.imap_unordered(render_frame, range(n), chunksize=4)):
            if k % 60 == 0:
                print('frames', k, '/', n, flush=True)
    subprocess.run(['ffmpeg', '-y', '-loglevel', 'error', '-framerate', str(a.fps), '-i', os.path.join(G['tmp'], 'f%04d.png'),
                    '-c:v', 'libx264', '-pix_fmt', 'yuv444p', '-crf', '14', '-preset', 'slow',
                    os.path.join(a.out, 'demo.mp4')], check=True)
    subprocess.run(['ffmpeg', '-y', '-loglevel', 'error', '-framerate', str(a.fps), '-i', os.path.join(G['tmp'], 'f%04d.png'),
                    '-c:v', 'libx264', '-pix_fmt', 'yuv420p', '-crf', '16', '-profile:v', 'high',
                    os.path.join(a.out, 'demo_compat.mp4')], check=True)
    print('[mode7_v2] done', a.out)


if __name__ == '__main__':
    main()
