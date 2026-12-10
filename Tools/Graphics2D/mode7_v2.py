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

W, H = 640, 360
HZ = 112
FOV = 72
F = (W / 2) / math.tan(math.radians(FOV / 2))
CAM_H, CAM_BACK = 5.2, 12.5
MPP = 0.2
TEX = 3200
TRACK_W = 28.0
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
    for k, side in ((150, -1), (360, 1), (600, -1), (760, 1)):
        p, t, nr = fr(k)
        c = p + nr * side * TRACK_W * 0.22
        d.polygon([tuple((c + v) * S2) for v in (-nr * 4.2 - t * 1, nr * 4.2 - t * 1, nr * 4.2 + t * 9, -nr * 4.2 + t * 9)],
                  fill=(60, 50, 10, 255))
        for m in range(4):
            o = c + t * m * 2.2
            pts = [o - nr * 3.4, o + t * 1.6, o + nr * 3.4, o + nr * 3.4 + t * 0.9, o + t * 2.5, o - nr * 3.4 + t * 0.9]
            d.polygon([tuple(v * S2) for v in pts], fill=(255, 225, 70, 255))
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
    sky = np.zeros((HZ + 1, width, 3))
    v = np.linspace(0, 1, HZ + 1)[:, None]
    stops = [(0, (0.03, 0.03, 0.12)), (0.55, (0.16, 0.08, 0.30)), (0.85, (0.55, 0.22, 0.42)), (1.0, (0.95, 0.55, 0.45))]
    col = np.zeros((HZ + 1, 3))
    for k in range(3):
        col[:, k] = np.interp(v[:, 0], [s for s, _ in stops], [c[k] for _, c in stops])
    sky[:] = col[:, None, :]
    rng = np.random.default_rng(3)
    for _ in range(260):
        x, y = rng.integers(0, width), rng.integers(0, int(HZ * 0.6))
        sky[y, x] = np.array([1, 1, 1]) * rng.uniform(0.4, 1)
    # moon
    mx, my, mr = int(width * 0.31), int(HZ * 0.3), 14
    yy, xx = np.mgrid[0:HZ + 1, 0:width]
    dd = np.hypot(xx - mx, yy - my)
    sky += np.clip(1 - dd / (mr * 5), 0, 1)[..., None] ** 2 * np.array([0.25, 0.2, 0.35])
    sky[dd < mr] = np.array([1.0, 0.93, 0.85])
    # far mountains + skyline with windows
    n = proc.value_noise(width, 10, np.random.default_rng(7))[0]
    hm = (10 + 22 * n).astype(int)
    for x in range(width):
        sky[HZ - hm[x]:HZ + 1, x] = sky[HZ - hm[x]:HZ + 1, x] * 0.35 + np.array([0.12, 0.07, 0.2]) * 0.65
    x = 0
    while x < width:
        bw, bh = rng.integers(4, 14), rng.integers(6, 34)
        sky[HZ - bh:HZ + 1, x:x + bw] = np.array([0.07, 0.05, 0.13])
        for wy in range(HZ - bh + 2, HZ - 1, 3):
            for wx in range(x + 1, min(width, x + bw - 1), 2):
                if rng.random() < 0.3:
                    sky[wy, wx] = rng.choice([[1, 0.75, 0.45], [0.5, 0.9, 1.0], [1, 0.45, 0.8]])
        x += bw + rng.integers(0, 4)
    sky[HZ - 1:HZ + 1] = sky[HZ - 1:HZ + 1] * 0.4 + np.array([1.0, 0.55, 0.6]) * 0.6
    return (np.clip(sky, 0, 1) * 255).astype(np.uint8)


def vignette():
    yy, xx = np.mgrid[0:H, 0:W]
    r = np.hypot((xx - W / 2) / (W / 2), (yy - H / 2) / (H / 2))
    return np.clip(1.08 - 0.28 * r ** 2, 0.6, 1)[..., None]


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument('vol_dir'); ap.add_argument('out')
    ap.add_argument('--seconds', type=float, default=10); ap.add_argument('--fps', type=int, default=24)
    ap.add_argument('--player', default='NOVA-A')
    ap.add_argument('--stills', default='')
    a = ap.parse_args()
    os.makedirs(a.out, exist_ok=True)
    tex, path, s_arr, Ltot, tang, towers, pylons = build_world()
    Image.fromarray(tex).resize((900, 900)).save(os.path.join(a.out, 'track_map_v2.png'))
    sky_w = int(W * 360 / FOV)
    sky = build_sky(sky_w)
    vig = vignette()
    names = [os.path.basename(p)[:-4] for p in sorted(glob.glob(os.path.join(a.vol_dir, '*.npz')))]
    vols = {n: R.Volume.load(os.path.join(a.vol_dir, n + '.npz')) for n in names}
    tvols = [tower_volume(s) for s in range(6)]
    glow = Image.fromarray((np.clip(proc.glow(48, '#ffd0a0'), 0, 1) * 255).astype(np.uint8), 'RGBA')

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
    frames = int(a.seconds * a.fps)
    dt = 1 / a.fps
    SS = 2
    ys = (np.arange((HZ + 1) * SS, H * SS) + 0.5) / SS
    zrow = CAM_H * F / (ys - HZ)
    xs = (np.arange(W * SS) + 0.5) / SS - W / 2
    tmp = os.path.join(a.out, 'frames'); os.makedirs(tmp, exist_ok=True)
    stills = [int(x) for x in a.stills.split(',') if x]
    for fi in range(frames):
        T = fi * dt
        for r in racers:
            r['d'] += r['v'] * dt
            r['lane'] = 6.0 * math.sin(T * 0.8) if r['name'] == a.player else r['amp'] * math.sin(T * 0.55 + r['ph'])
        P = racers[0]
        ppos, phead = pose(P['d'], P['lane'])
        diff = (phead - cam_head + math.pi) % (2 * math.pi) - math.pi
        cam_head += diff * min(1, dt * 2.6)
        fwd = np.array([math.cos(cam_head), math.sin(cam_head)])
        rgt = np.array([fwd[1], -fwd[0]])
        cam = ppos - fwd * CAM_BACK
        sun_cam = (float(SUN[:2] @ rgt), float(SUN[:2] @ fwd), float(SUN[2]))
        # floor (2x2 supersampled)
        wx = cam[0] + fwd[0] * zrow[:, None] + rgt[0] * (xs[None, :] * zrow[:, None] / F)
        wy = cam[1] + fwd[1] * zrow[:, None] + rgt[1] * (xs[None, :] * zrow[:, None] / F)
        # bilinear texture sampling: no staircase on lines close to the camera
        fx = np.clip(wx / MPP - 0.5, 0, TEX - 2); fy = np.clip(wy / MPP - 0.5, 0, TEX - 2)
        x0 = fx.astype(int); y0 = fy.astype(int)
        ax_ = (fx - x0)[..., None]; ay_ = (fy - y0)[..., None]
        floor = ((tex[y0, x0] * (1 - ax_) + tex[y0, x0 + 1] * ax_) * (1 - ay_)
                 + (tex[y0 + 1, x0] * (1 - ax_) + tex[y0 + 1, x0 + 1] * ax_) * ay_).astype(np.float32)
        fog = np.clip((zrow - 40) / 300, 0, 1)[:, None, None] ** 0.8
        floor = floor * (1 - fog) + FOG * fog
        floor = floor.reshape(H - HZ - 1, SS, W, SS, 3).mean((1, 3))
        frame = np.zeros((H, W, 3), np.float32)
        frame[HZ + 1:] = floor
        off = int((-cam_head % (2 * math.pi)) / (2 * math.pi) * sky_w)
        frame[:HZ + 1] = sky[:, (np.arange(W) + off) % sky_w]
        canvas = Image.fromarray(frame.astype(np.uint8)).convert('RGBA')
        dr = ImageDraw.Draw(canvas)
        items = []
        def proj(pos):
            rel = pos - cam
            return rel @ fwd, rel @ rgt
        for (pos, side) in pylons:
            z, x = proj(pos)
            if 2 < z < 260:
                items.append((z, 'pylon', x, side))
        for (pos, kind, yaw) in towers:
            z, x = proj(pos)
            if 8 < z < 320 and abs(x) < z * 1.1 + 30:
                items.append((z, 'tower', x, (kind, yaw)))
        for r in racers:
            pos, head = pose(r['d'], r['lane'])
            z, x = proj(pos)
            if 3 < z < 260:
                dvec = np.array([math.cos(head), math.sin(head)])
                rel = math.atan2(-(dvec @ rgt), dvec @ fwd)
                items.append((z, 'ship', x, (r['name'], rel)))
        for z, kind, x, extra in sorted(items, key=lambda t: -t[0]):
            sx = W / 2 + x * F / z
            sy = HZ + CAM_H * F / z
            ppm = F / z
            squash = CAM_H / math.hypot(z, CAM_H)
            if kind == 'pylon':
                hgt = 9 * ppm
                wdt = max(1, int(0.35 * ppm))
                dr.rectangle([sx - wdt / 2, sy - hgt, sx + wdt / 2, sy], fill=(24, 26, 38))
                rr = max(1, 0.6 * ppm)
                col = (120, 240, 255) if extra > 0 else (255, 90, 210)
                dr.ellipse([sx - rr, sy - hgt - rr, sx + rr, sy - hgt + rr], fill=col)
                continue
            if kind == 'tower':
                kind_i, yaw = extra
                if sx < -400 or sx > W + 400:
                    continue
                img, shd, (cx, cy) = R.render_object(tvols[kind_i], yaw - cam_head, ppm, squash, outline=None, sun=sun_cam)
            else:
                n, rel = extra
                if sx < -120 or sx > W + 120:
                    continue
                img, shd, (cx, cy) = R.render_object(vols[n], rel, ppm, squash, sun=sun_cam)
                hover = 0.5 * ppm
                gs = max(6, int(3.2 * ppm))
                canvas.alpha_composite(shd, (int(sx - cx), int(sy - cy)))
                g = glow.resize((gs, gs))
                canvas.alpha_composite(g, (int(sx - gs / 2), int(sy - hover - gs / 2)))
                canvas.alpha_composite(img, (int(sx - cx), int(sy - cy - hover)))
                continue
            canvas.alpha_composite(shd, (int(sx - cx), int(sy - cy)))
            canvas.alpha_composite(img, (int(sx - cx), int(sy - cy)))
        out = R.bloom(canvas, thresh=240, radius=4, strength=0.6)
        arr = np.asarray(out).astype(np.float32) * vig
        out = Image.fromarray(np.clip(arr, 0, 255).astype(np.uint8)).resize((W * 2, H * 2), Image.NEAREST)
        out.save(os.path.join(tmp, f'f{fi:04d}.png'))
        if fi in stills:
            out.save(os.path.join(a.out, f'still_{fi:04d}.png'))
        if fi % 24 == 0:
            print('frame', fi, '/', frames, flush=True)
    subprocess.run(['ffmpeg', '-y', '-loglevel', 'error', '-framerate', str(a.fps), '-i', os.path.join(tmp, 'f%04d.png'),
                    '-c:v', 'libx264', '-pix_fmt', 'yuv420p', '-crf', '18', os.path.join(a.out, 'demo_v2.mp4')], check=True)
    subprocess.run(['ffmpeg', '-y', '-loglevel', 'error', '-t', '5', '-i', os.path.join(a.out, 'demo_v2.mp4'),
                    '-vf', 'fps=15,scale=640:-1:flags=lanczos,split[a][b];[a]palettegen=max_colors=200[p];[b][p]paletteuse=dither=bayer',
                    os.path.join(a.out, 'demo_v2.gif')], check=True)
    print('[mode7_v2] done', a.out)


if __name__ == '__main__':
    main()
