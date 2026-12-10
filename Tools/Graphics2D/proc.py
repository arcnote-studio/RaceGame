"""proc: procedural textures and VFX sprites with numpy (no GPU, no paid tools).
Run with `python3 -I Tools/Graphics2D/proc.py <cmd> <out_dir>`.

Commands:
  textures <dir>   seamless 512px textures: metal_panels, asphalt, hex_energy (+ _normal maps)
  vfx <dir>        flipbooks: explosion (4x4), muzzle flash (4x1); single: glow, spark
All textures tile: check with `tilecheck` (2x2 repeat image) before using.
"""
import sys, os, math
import numpy as np
from PIL import Image


# ------------------------------------------------------------- tileable noise
def value_noise(size, cells, rng):
    """Smooth value noise that wraps at the edges (tileable). cells = grid count."""
    g = rng.random((cells, cells))
    t = np.arange(size) * cells / size
    i0 = np.floor(t).astype(int)
    f = t - i0
    f = f * f * f * (f * (f * 6 - 15) + 10)  # quintic fade
    i1 = (i0 + 1) % cells
    a = g[np.ix_(i0, i0)]; b = g[np.ix_(i0, i1)]
    c = g[np.ix_(i1, i0)]; d = g[np.ix_(i1, i1)]
    fy, fx = f[:, None], f[None, :]
    return (a * (1 - fx) + b * fx) * (1 - fy) + (c * (1 - fx) + d * fx) * fy


def fbm(size, base=4, octaves=5, gain=0.5, seed=0):
    rng = np.random.default_rng(seed)
    out = np.zeros((size, size)); amp = 1.0; tot = 0
    for o in range(octaves):
        cells = base * 2 ** o
        if cells > size:
            break
        out += value_noise(size, cells, rng) * amp
        tot += amp; amp *= gain
    return out / tot


def ramp(x, stops):
    """Colour ramp. stops = [(pos, '#rrggbb' or (r,g,b[,a]))...] -> float RGBA 0..1."""
    pos = np.array([p for p, _ in stops])
    cols = []
    for _, c in stops:
        if isinstance(c, str):
            c = c.lstrip('#'); c = tuple(int(c[i:i + 2], 16) / 255 for i in (0, 2, 4)) + (1.0,)
        elif len(c) == 3:
            c = tuple(c) + (1.0,)
        cols.append(c)
    cols = np.array(cols)
    x = np.clip(x, pos[0], pos[-1])
    out = np.stack([np.interp(x, pos, cols[:, k]) for k in range(4)], -1)
    return out


def normal_from_height(h, strength=4.0):
    """Tangent-space normal map (OpenGL / Unity convention: green up)."""
    dx = (np.roll(h, -1, 1) - np.roll(h, 1, 1)) * strength
    dy = (np.roll(h, -1, 0) - np.roll(h, 1, 0)) * strength
    n = np.dstack([-dx, dy, np.ones_like(h)])
    n /= np.linalg.norm(n, axis=2, keepdims=True)
    return n * 0.5 + 0.5


def save(arr, path):
    a = np.clip(arr, 0, 1)
    mode = 'RGBA' if a.ndim == 3 and a.shape[2] == 4 else ('RGB' if a.ndim == 3 else 'L')
    Image.fromarray((a * 255 + 0.5).astype(np.uint8), mode).save(path)
    return path


def tilecheck(path):
    im = Image.open(path)
    w, h = im.size
    t = Image.new(im.mode, (w * 2, h * 2))
    for x in (0, w):
        for y in (0, h):
            t.paste(im, (x, y))
    out = path.replace('.png', '_tile2x2.png')
    t.save(out)
    return out


# ------------------------------------------------------------- textures
def metal_panels(S=512, seed=1, panels=4):
    n = fbm(S, 8, 5, seed=seed)
    y, x = np.mgrid[0:S, 0:S] / S * panels
    fx, fy = x % 1, y % 1
    seam = np.minimum(np.minimum(fx, 1 - fx), np.minimum(fy, 1 - fy))
    groove = np.clip(seam / 0.012, 0, 1)
    # rivets in each panel corner
    rv = np.zeros_like(seam)
    for cx in (0.06, 0.94):
        for cy in (0.06, 0.94):
            d = np.hypot(fx - cx, fy - cy)
            rv = np.maximum(rv, np.clip(1 - d / 0.018, 0, 1))
    # per-panel tint variation
    pid = (np.floor(x) + np.floor(y) * panels).astype(int)
    tint = np.random.default_rng(seed).random(panels * panels)[pid] * 0.08
    scratches = fbm(S, 32, 3, seed=seed + 7)
    h = groove * 0.8 + rv * 0.5 + n * 0.1
    base = 0.42 + n * 0.12 + tint - (scratches > 0.72) * 0.05
    col = ramp(base, [(0.3, '#3a4250'), (0.5, '#7a8594'), (0.6, '#a9b3c0')])
    col[..., :3] *= (0.35 + 0.65 * groove)[..., None]
    col[..., :3] += rv[..., None] * 0.15
    return col[..., :3], h


def asphalt(S=512, seed=2):
    n = fbm(S, 16, 6, gain=0.6, seed=seed)
    grit = np.random.default_rng(seed).random((S, S))
    stains = fbm(S, 3, 3, seed=seed + 3)
    v = 0.22 + n * 0.12 + (grit > 0.93) * 0.08 - (grit < 0.04) * 0.06 - np.clip(stains - 0.6, 0, 1) * 0.3
    col = ramp(v, [(0.05, '#121418'), (0.25, '#33373e'), (0.45, '#5a5f68')])
    return col[..., :3], n * 0.6 + grit * 0.4


def worley_f2f1(S, pts):
    """Tileable cell edges: F2-F1 distance to a point set on the unit torus."""
    y, x = np.mgrid[0:S, 0:S] / S
    f1 = np.full((S, S), 9.0); f2 = np.full((S, S), 9.0)
    for px, py in pts:
        dx = np.abs(x - px); dx = np.minimum(dx, 1 - dx)
        dy = np.abs(y - py); dy = np.minimum(dy, 1 - dy)
        d = np.hypot(dx, dy)
        f2 = np.where(d < f1, f1, np.minimum(f2, d)); f1 = np.minimum(f1, d)
    return f2 - f1


def hex_energy(S=512, seed=3, nx=6, ny=4):
    """Sci-fi hex grid with glowing edges; use as emission map (black = no glow).
    nx/ny ~ 3:2 keeps hexes close to regular while still tiling exactly."""
    pts = [((i + 0.5 * (j % 2)) / nx, (j + 0.5) / (ny * 2)) for j in range(ny * 2) for i in range(nx)]
    e = worley_f2f1(S, pts)
    line = np.clip(1 - e / 0.012, 0, 1)
    halo = np.clip(1 - e / 0.06, 0, 1) ** 2 * 0.35
    pulse = fbm(S, 4, 3, seed=seed)
    glow = np.clip((line + halo) * (0.55 + 0.7 * pulse), 0, 1)
    col = ramp(glow, [(0, '#000000'), (0.3, '#0a3a7a'), (0.7, '#1fb8ff'), (1.0, '#d8f8ff')])
    return col[..., :3], line


# ------------------------------------------------------------- VFX sprites
def radial(S):
    y, x = np.mgrid[0:S, 0:S]
    c = (S - 1) / 2
    return np.hypot(x - c, y - c) / c, np.arctan2(y - c, x - c)


def explosion_flipbook(S=128, frames=16, seed=4):
    """Fireball that grows, cools from white to orange to dark smoke, then fades."""
    r, ang = radial(S)
    out = []
    n = fbm(S, 4, 5, seed=seed)
    n2 = fbm(S, 8, 4, seed=seed + 1)
    for i in range(frames):
        t = i / (frames - 1)
        radius = 0.3 + 0.62 * (1 - (1 - t) ** 3)
        edge = radius * (0.7 + 0.5 * n)
        body = np.clip(1 - r / edge, 0, 1)
        mask = np.clip(body * 6, 0, 1)                      # soft but bounded silhouette
        heat = np.clip((body * 1.3 + (n2 - 0.5) * 0.6) * (1.25 - 1.3 * t), 0, 1) * mask
        col = ramp(heat, [(0, (0.10, 0.09, 0.10)), (0.15, (0.25, 0.20, 0.19)), (0.35, '#a8360e'),
                          (0.55, '#ff6a1a'), (0.8, '#ffc23a'), (1.0, '#fffbe8')])
        smoke_a = mask * (0.55 + 0.45 * n2) * (1 - t) ** 1.2
        col[..., 3] = np.clip(np.maximum(heat * 1.6, smoke_a), 0, 1)
        out.append(col)
    return out


def muzzle_flash(S=64, frames=4, seed=5):
    r, ang = radial(S)
    rng = np.random.default_rng(seed)
    out = []
    for i in range(frames):
        k = rng.integers(5, 8)
        spikes = (np.cos(ang * k + rng.random() * 6.28) * 0.5 + 0.5) ** 6
        shape = np.clip(1 - r / (0.25 + 0.7 * spikes), 0, 1) ** 1.5
        core = np.clip(1 - r / 0.3, 0, 1)
        v = np.clip(shape + core, 0, 1) * (1 - i / frames * 0.5)
        col = ramp(v, [(0, '#ff5a00'), (0.5, '#ffd040'), (1, '#ffffff')])
        col[..., 3] = v
        out.append(col)
    return out


def glow(S=128, color='#5ee8ff'):
    r, _ = radial(S)
    v = np.clip(1 - r, 0, 1) ** 2.5 + np.clip(1 - r / 0.15, 0, 1)
    v = np.clip(v, 0, 1)
    col = ramp(v, [(0, color), (0.7, color), (1, '#ffffff')])
    col[..., 3] = v
    return col


def spark(S=64):
    y, x = np.mgrid[0:S, 0:S] / (S - 1) * 2 - 1
    v = np.clip(1 - np.abs(y) / 0.12, 0, 1) * np.clip(1 - np.abs(x), 0, 1) ** 0.6
    v = np.maximum(v, np.clip(1 - np.hypot(x, y) / 0.3, 0, 1) ** 2)
    col = ramp(v, [(0, '#ffb030'), (1, '#ffffff')])
    col[..., 3] = v
    return col


def sheet(frames, cols):
    S = frames[0].shape[0]
    rows = math.ceil(len(frames) / cols)
    out = np.zeros((S * rows, S * cols, 4))
    for i, f in enumerate(frames):
        out[(i // cols) * S:(i // cols + 1) * S, (i % cols) * S:(i % cols + 1) * S] = f
    return out


def main():
    cmd, d = sys.argv[1], sys.argv[2]
    os.makedirs(d, exist_ok=True)
    if cmd == 'textures':
        for name, fn in (('metal_panels', metal_panels), ('asphalt', asphalt), ('hex_energy', hex_energy)):
            col, h = fn()
            p = save(col, os.path.join(d, f'{name}.png'))
            save(normal_from_height(h), os.path.join(d, f'{name}_normal.png'))
            tilecheck(p)
            print('[tex]', p)
    elif cmd == 'vfx':
        save(sheet(explosion_flipbook(), 4), os.path.join(d, 'explosion_4x4.png'))
        save(sheet(muzzle_flash(), 4), os.path.join(d, 'muzzle_4x1.png'))
        save(glow(), os.path.join(d, 'glow.png'))
        save(spark(), os.path.join(d, 'spark.png'))
        print('[vfx]', d)


if __name__ == '__main__':
    main()
