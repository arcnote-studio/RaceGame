"""Pseudo-3D racing demo: Mode-7 style perspective floor + sprite-stacked ships.
Everything is drawn in software with numpy/Pillow (no engine), to show what the
technique looks like before building it in Unity.

python3 -I Tools/Graphics2D/mode7_demo.py <stack_dir> <out_dir> [--seconds 10]
  stack_dir: *.png + *.json from bpy_kit.voxel_slices (one per ship)
  out: demo.mp4 (ffmpeg), demo.gif (short), frame_*.png (stills)
"""
import sys, os, math, json, glob, argparse, subprocess
import numpy as np
from PIL import Image, ImageDraw, ImageFilter

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import proc  # noise helpers

W, H = 480, 270          # internal resolution (scaled x2 for output)
HZ = 84                  # horizon row
FOV = 78
F = (W / 2) / math.tan(math.radians(FOV / 2))
CAM_H, CAM_BACK = 4.6, 11.5
MPP = 0.25               # track texture metres per pixel
TEX = 2400
TRACK_W = 26.0           # road width (m)


# ------------------------------------------------------------- track
def catmull(points, n_per=60):
    P = np.array(points, float)
    out = []
    for i in range(len(P)):
        p0, p1, p2, p3 = P[i - 1], P[i], P[(i + 1) % len(P)], P[(i + 2) % len(P)]
        for t in np.linspace(0, 1, n_per, endpoint=False):
            t2, t3 = t * t, t * t * t
            out.append(0.5 * ((2 * p1) + (-p0 + p2) * t + (2 * p0 - 5 * p1 + 4 * p2 - p3) * t2 + (-p0 + 3 * p1 - 3 * p2 + p3) * t3))
    return np.array(out)


def build_track():
    S = TEX * MPP  # world size (m)
    ctrl = [(0.18, 0.20), (0.55, 0.12), (0.84, 0.22), (0.88, 0.48), (0.70, 0.58), (0.78, 0.82),
            (0.50, 0.90), (0.26, 0.80), (0.34, 0.56), (0.14, 0.44)]
    path = catmull([(x * S, y * S) for x, y in ctrl], 80)
    seg = np.linalg.norm(np.roll(path, -1, 0) - path, axis=1)
    s = np.concatenate([[0], np.cumsum(seg)])[:-1]
    length = seg.sum()
    # ---- ground: dark teal plates with a faint grid + noise
    n = proc.fbm(512, 4, 5, seed=11)
    n = np.array(Image.fromarray((n * 255).astype(np.uint8)).resize((TEX, TEX), Image.BILINEAR)) / 255
    yy, xx = np.mgrid[0:TEX, 0:TEX]
    grid = ((xx % 64 < 2) | (yy % 64 < 2)).astype(float)
    g = proc.ramp(n, [(0.3, '#0c1a26'), (0.6, '#123247'), (0.8, '#1a4660')])[..., :3]
    g = g * (1 - grid[..., None] * 0.35) + grid[..., None] * np.array([0.05, 0.25, 0.32]) * 0.4
    img = Image.fromarray((np.clip(g, 0, 1) * 255).astype(np.uint8)).convert('RGB')
    d = ImageDraw.Draw(img)
    px = [(x / MPP, y / MPP) for x, y in path] + [(path[0][0] / MPP, path[0][1] / MPP)]
    wpx = TRACK_W / MPP
    def stroke(dr, pts, width, fill):
        """Thick polyline without gaps: segments + round caps at every vertex."""
        r = width / 2
        for i in range(len(pts) - 1):
            c = fill(i) if callable(fill) else fill
            dr.line([pts[i], pts[i + 1]], fill=c, width=int(width))
            x, y = pts[i]
            dr.ellipse([x - r, y - r, x + r, y + r], fill=c)
    stroke(d, px, wpx + 14, lambda i: (255, 60, 170) if (i // 6) % 2 == 0 else (240, 240, 255))
    stroke(d, px, wpx + 6, (20, 22, 30))
    mask = Image.new('L', img.size, 0)
    stroke(ImageDraw.Draw(mask), px, wpx, 255)
    road = np.asarray(mask) > 0
    a = np.asarray(img).astype(float)
    grit = proc.fbm(512, 32, 3, seed=5)
    grit = np.array(Image.fromarray((grit * 255).astype(np.uint8)).resize((TEX, TEX))) / 255
    a[road] = np.array([52, 56, 66]) + (grit[road, None] - 0.5) * 26
    img = Image.fromarray(np.clip(a, 0, 255).astype(np.uint8))
    d = ImageDraw.Draw(img)
    for i in range(0, len(px) - 1, 8):  # lane dashes
        d.line([px[i], px[min(i + 3, len(px) - 1)]], fill=(150, 160, 175), width=3)
    # start line (checker) and boost pads (chevrons)
    def frame_at(k):
        p = path[k % len(path)]; q = path[(k + 1) % len(path)]
        t = (q - p) / np.linalg.norm(q - p); nrm = np.array([-t[1], t[0]])
        return p, t, nrm
    p, t, nr = frame_at(0)
    cells = 10
    for i in range(cells):
        for j in range(2):
            c = (240, 240, 240) if (i + j) % 2 == 0 else (20, 20, 24)
            o = p + nr * (-TRACK_W / 2 + i * TRACK_W / cells) + t * (j * TRACK_W / cells)
            quad = [o, o + nr * TRACK_W / cells, o + nr * TRACK_W / cells + t * TRACK_W / cells, o + t * TRACK_W / cells]
            d.polygon([(x / MPP, y / MPP) for x, y in quad], fill=c)
    for k, side in ((140, -1), (330, 1), (560, -1), (690, 1)):
        p, t, nr = frame_at(k)
        c = p + nr * side * TRACK_W * 0.22
        for m in range(3):
            o = c + t * m * 2.6
            pts = [o - nr * 3 + t * 0, o + t * 1.8, o + nr * 3, o + nr * 3 + t * 1.0, o + t * 2.8, o - nr * 3 + t * 1.0]
            d.polygon([(x / MPP, y / MPP) for x, y in pts], fill=(255, 210, 40))
    return img, path, s, length


# ------------------------------------------------------------- sky
def build_sky(width):
    sky = np.zeros((HZ + 1, width, 3))
    v = np.linspace(0, 1, HZ + 1)[:, None]
    top, bot = np.array([0.06, 0.05, 0.20]), np.array([0.95, 0.45, 0.45])
    sky[:] = (top * (1 - v ** 1.6) + bot * v ** 1.6)[:, None, :]
    rng = np.random.default_rng(3)
    for _ in range(140):  # stars
        x, y = rng.integers(0, width), rng.integers(0, HZ // 2)
        sky[y, x] = [1, 1, 1]
    # two mountain layers from 1D noise (wraps horizontally)
    for layer, (col, amp, base) in enumerate((((0.32, 0.16, 0.36), 26, 18), ((0.14, 0.08, 0.22), 18, 6))):
        n = proc.value_noise(width, 12 + layer * 10, np.random.default_rng(7 + layer))[0]
        n2 = proc.value_noise(width, 48, np.random.default_rng(9 + layer))[0]
        h = (base + amp * (n * 0.8 + n2 * 0.2)).astype(int)
        for x in range(width):
            sky[HZ - h[x]:HZ + 1, x] = col
    # city glow line at the horizon
    sky[HZ - 2:HZ + 1] = sky[HZ - 2:HZ + 1] * 0.5 + np.array([1.0, 0.5, 0.7]) * 0.5
    return (np.clip(sky, 0, 1) * 255).astype(np.uint8)


# ------------------------------------------------------------- ships
class Stack:
    def __init__(self, png, meta):
        m = json.load(open(meta))
        im = Image.open(png).convert('RGBA')
        w = m['w']
        self.slices = [im.crop((i * w, 0, (i + 1) * w, m['h'])) for i in range(m['layers'])]
        self.step, self.layer_m = m['step_m'], m['layer_m']


def draw_stack(canvas, st, sx, sy, z, rel_deg):
    """sx, sy = screen position of the ship's ground point; z = forward distance."""
    s = F / z * st.step                      # screen px per voxel
    squash = max(0.18, CAM_H / math.hypot(z, CAM_H))
    lay_px = st.layer_m * F / z              # vertical px between layers
    fill = max(1, int(math.ceil(lay_px)))
    hover = 0.45 * F / z
    for i, sl in enumerate(st.slices):
        r = sl.rotate(rel_deg, resample=Image.NEAREST, expand=True)
        w2, h2 = max(1, int(r.width * s)), max(1, int(r.height * s * squash))
        r = r.resize((w2, h2), Image.NEAREST)
        for k in range(fill):
            y = sy - hover - (i + k / fill) * lay_px
            canvas.alpha_composite(r, (int(sx - w2 / 2), int(y - h2 / 2)))


# ------------------------------------------------------------- main loop
def main():
    ap = argparse.ArgumentParser()
    ap.add_argument('stack_dir'); ap.add_argument('out')
    ap.add_argument('--seconds', type=float, default=10); ap.add_argument('--fps', type=int, default=30)
    ap.add_argument('--player', default='NOVA-A')
    a = ap.parse_args()
    os.makedirs(a.out, exist_ok=True)
    tex_img, path, s_arr, L = build_track()
    tex_img.resize((800, 800)).save(os.path.join(a.out, 'track_map.png'))
    tex = np.asarray(tex_img)
    sky_w = int(W * 360 / FOV)
    sky = build_sky(sky_w)
    names = [os.path.basename(p)[:-4] for p in sorted(glob.glob(os.path.join(a.stack_dir, '*.png')))]
    stacks = {n: Stack(os.path.join(a.stack_dir, n + '.png'), os.path.join(a.stack_dir, n + '.json')) for n in names}
    glow = Image.fromarray((np.clip(proc.glow(32, '#ffb060'), 0, 1) * 255).astype(np.uint8), 'RGBA')

    def pose(dist, lane):
        dist %= L
        k = np.searchsorted(s_arr, dist) - 1
        k = max(0, k)
        p, q = path[k], path[(k + 1) % len(path)]
        t = (q - p) / np.linalg.norm(q - p)
        nr = np.array([-t[1], t[0]])
        f = (dist - s_arr[k]) / max(1e-6, np.linalg.norm(q - p))
        pos = p + (q - p) * f + nr * lane
        return pos, math.atan2(t[1], t[0])

    rng = np.random.default_rng(1)
    rivals = [n for n in names if n != a.player]
    racers = [{'name': a.player, 'd': 0.0, 'v': 64.0, 'lane': 0.0, 'ph': 0}]
    for i, n in enumerate(rivals):
        racers.append({'name': n, 'd': 14.0 + i * 11.0, 'v': 58 + rng.random() * 8, 'lane': 0.0,
                       'ph': rng.random() * 6.28, 'amp': 4 + rng.random() * 6})
    cam_head = pose(0, 0)[1]
    frames = int(a.seconds * a.fps)
    dt = 1 / a.fps
    ys = np.arange(HZ + 1, H)
    zrow = CAM_H * F / (ys - HZ)                     # distance per row
    xs = np.arange(W) - W / 2
    tmp = os.path.join(a.out, 'frames'); os.makedirs(tmp, exist_ok=True)
    for fi in range(frames):
        T = fi * dt
        for r in racers:
            r['d'] += r['v'] * dt
            if r['name'] == a.player:
                r['lane'] = 5.5 * math.sin(T * 0.9)          # weave to overtake
            else:
                r['lane'] = r['amp'] * math.sin(T * 0.6 + r['ph'])
        P = racers[0]
        ppos, phead = pose(P['d'], P['lane'])
        # camera lags behind the player's heading -> the player ship visibly turns
        diff = (phead - cam_head + math.pi) % (2 * math.pi) - math.pi
        cam_head += diff * min(1, dt * 3.0)
        fwd = np.array([math.cos(cam_head), math.sin(cam_head)])
        rgt = np.array([fwd[1], -fwd[0]])
        cam = ppos - fwd * CAM_BACK
        # ---- floor
        wx = cam[0] + fwd[0] * zrow[:, None] + rgt[0] * (xs[None, :] * zrow[:, None] / F)
        wy = cam[1] + fwd[1] * zrow[:, None] + rgt[1] * (xs[None, :] * zrow[:, None] / F)
        tx = np.clip((wx / MPP).astype(int), 0, TEX - 1)
        ty = np.clip((wy / MPP).astype(int), 0, TEX - 1)
        floor = tex[ty, tx].astype(float)
        fog = np.clip((zrow - 60) / 260, 0, 1)[:, None, None]
        floor = floor * (1 - fog) + np.array([200, 110, 130]) * fog
        frame = np.zeros((H, W, 3), np.uint8)
        frame[HZ + 1:] = floor.astype(np.uint8)
        # ---- sky (scrolls with heading)
        off = int((-cam_head % (2 * math.pi)) / (2 * math.pi) * sky_w)
        cols = (np.arange(W) + off) % sky_w
        frame[:HZ + 1] = sky[:, cols]
        canvas = Image.fromarray(frame).convert('RGBA')
        # ---- ships, far to near
        draw = []
        for r in racers:
            pos, head = pose(r['d'], r['lane'])
            rel = pos - cam
            z, x = rel @ fwd, rel @ rgt
            if z < 3 or z > 220:
                continue
            sx = W / 2 + x * F / z
            sy = HZ + CAM_H * F / z
            if -80 < sx < W + 80:
                d = np.array([math.cos(head), math.sin(head)])
                lx, ly = d @ rgt, d @ fwd
                rel_deg = math.degrees(math.atan2(-lx, ly))
                # small bank-like jitter for life
                draw.append((z, r['name'], sx, sy, rel_deg))
        for z, n, sx, sy, rd in sorted(draw, reverse=True):
            gs = max(4, int(40 * 6 / z))
            g = glow.resize((gs, gs))
            canvas.alpha_composite(g, (int(sx - gs / 2), int(sy - gs * 0.3)))
            draw_stack(canvas, stacks[n], sx, sy, z, rd)
        canvas = canvas.convert('RGB').resize((W * 2, H * 2), Image.NEAREST)
        canvas.save(os.path.join(tmp, f'f{fi:04d}.png'))
        if fi % 30 == 0:
            print('frame', fi, '/', frames, flush=True)
    subprocess.run(['ffmpeg', '-y', '-loglevel', 'error', '-framerate', str(a.fps), '-i', os.path.join(tmp, 'f%04d.png'),
                    '-c:v', 'libx264', '-pix_fmt', 'yuv420p', '-crf', '20', os.path.join(a.out, 'demo.mp4')], check=True)
    subprocess.run(['ffmpeg', '-y', '-loglevel', 'error', '-t', '5', '-i', os.path.join(a.out, 'demo.mp4'),
                    '-vf', 'fps=15,scale=480:-1:flags=neighbor,split[a][b];[a]palettegen=max_colors=128[p];[b][p]paletteuse=dither=none',
                    os.path.join(a.out, 'demo.gif')], check=True)
    for k in (60, int(frames * 0.5), frames - 1):
        Image.open(os.path.join(tmp, f'f{k:04d}.png')).save(os.path.join(a.out, f'still_{k:04d}.png'))
    print('[mode7] done', a.out)


if __name__ == '__main__':
    main()
