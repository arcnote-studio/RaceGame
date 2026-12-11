"""stackr: high-quality sprite-stack renderer (software, numpy + Pillow).

What makes stacks look good (learned from good examples, see skill notes):
  * fine voxels (many thin layers) instead of a few thick ones
  * lighting at draw time with per-voxel normals -> light stays fixed in the
    world while the object turns (baked light rotates with the object = cheap look)
  * ambient occlusion + sides darker toward the ground
  * ONE outline around the finished object (never per slice)
  * soft contact shadow on the ground, emissive parts + bloom
  * integer screen positions, one affine warp per layer (no double resampling)
"""
import math
import numpy as np
from PIL import Image, ImageFilter


def _blur3(a, r=1):
    """Box blur of a 3D array along all axes (edge-padded)."""
    out = a.astype(np.float32)
    for ax in range(3):
        acc = np.zeros_like(out)
        for s in range(-r, r + 1):
            acc += np.roll(out, s, axis=ax)
        out = acc / (2 * r + 1)
    return out


class Volume:
    """occ (L,H,W) bool, color (L,H,W,3) uint8, emit (L,H,W) bool; row 0 = forward (+Y)."""

    def __init__(self, occ, color, emit=None, step=0.05, mesh_normal=None):
        self.occ = occ
        color = color.copy()
        # interior voxels peek through between layers when the stack turns:
        # give them the colour of the surface above instead of a dark fill
        padv = np.pad(occ, 1)
        surf = np.zeros_like(occ)
        for ax in range(3):
            for sh in (1, -1):
                surf |= ~np.roll(padv, sh, axis=ax)[1:-1, 1:-1, 1:-1]
        surf &= occ
        carry = np.zeros(color.shape[1:], color.dtype)
        for l in range(occ.shape[0] - 1, -1, -1):
            carry = np.where(surf[l][..., None], color[l], carry)
            inner = occ[l] & ~surf[l]
            color[l][inner] = carry[inner]
        self.color = color.astype(np.float32) / 255
        self.emit = emit if emit is not None else np.zeros_like(occ)
        self.step = float(step)
        L, H, W = occ.shape
        pad = np.pad(occ, 4).astype(np.float32)
        b = _blur3(_blur3(pad, 2), 1)[4:-4, 4:-4, 4:-4]   # smooth field -> no layer banding
        gz, gy, gx = np.gradient(b)              # axes: layer(z up), row(-y), col(x)
        n = np.stack([-gx, gy, -gz], -1)         # outward normal in ship space (x right, y fwd, z up)
        ln = np.linalg.norm(n, axis=-1, keepdims=True)
        self.normal = np.where(ln > 1e-6, n / np.maximum(ln, 1e-6), np.array([0, 0, 1.0]))
        if mesh_normal is not None:
            # exact normals from the mesh where available (thin parts, sharp edges),
            # lightly blended with the field normal to soften voxel steps
            mn = mesh_normal.astype(np.float32)
            have = np.linalg.norm(mn, axis=-1, keepdims=True) > 0.5
            # smooth across neighbouring surface voxels (removes facet speckle)
            sm = np.stack([_blur3(mn[..., k], 1) for k in range(3)], -1)
            mn = np.where(have, sm, mn)
            mn /= np.maximum(np.linalg.norm(mn, axis=-1, keepdims=True), 1e-6)
            mix = mn * 0.8 + self.normal * 0.2
            mix /= np.maximum(np.linalg.norm(mix, axis=-1, keepdims=True), 1e-6)
            self.normal = np.where(have, mix, self.normal)
        self.ao = np.clip(1.25 - _blur3(pad, 2)[4:-4, 4:-4, 4:-4] * 0.5, 0.78, 1.0)
        hfrac = (np.arange(L, dtype=np.float32) / max(1, L - 1))[:, None, None]
        side = 1 - np.abs(self.normal[..., 2])
        self.ground_dark = 1 - side * (1 - hfrac) * 0.35
        self.foot = occ.any(0)                   # footprint for the shadow

    @staticmethod
    def load(path):
        d = np.load(path)
        return Volume(d['occ'], d['color'], d['emit'], float(d['step']),
                      d['normal'] if 'normal' in d.files else None)

    def lit_slices(self, rel_rad, sun=(-0.45, 0.35, 0.82), sky=(0.62, 0.66, 0.8), ground=(0.32, 0.27, 0.3),
                   sun_col=(1.0, 0.92, 0.85), rim_col=(0.6, 0.85, 1.0), rim=0.25):
        """Light all voxels. rel_rad = object yaw relative to the camera (0 = facing away
        from camera, i.e. forward = screen up). sun is given in CAMERA space
        (x right, y away from camera, z up), so lighting is stable on screen."""
        c, s = math.cos(-rel_rad), math.sin(-rel_rad)
        L = np.array(sun, np.float32)
        L = np.array([c * L[0] - s * L[1], s * L[0] + c * L[1], L[2]]); L /= np.linalg.norm(L)
        n = self.normal
        ndl = np.clip(n @ L, 0, 1)[..., None]
        up = n[..., 2:3]
        hemi = np.array(sky) * (0.5 + 0.5 * up) + np.array(ground) * (0.5 - 0.5 * up)
        # rim: light grazing from behind the object relative to the camera
        vy = np.array([-s, c, 0.0])              # camera forward expressed in object space
        rimf = np.clip(1 - np.abs(n @ vy), 0, 1) ** 3
        col = self.color * (hemi * 0.55 + ndl * np.array(sun_col) * 0.75) * (self.ao * self.ground_dark)[..., None]
        col += rimf[..., None] * np.array(rim_col) * rim * self.color.mean(-1, keepdims=True)
        col = np.clip(col, 0, 0.86)  # keep lit (non-emissive) colours under the bloom threshold
        col = np.where(self.emit[..., None], np.clip(self.color * 1.25 + 0.1, 0, 1), col)
        rgba = np.concatenate([col, self.occ[..., None].astype(np.float32)], -1)
        return (rgba * 255).astype(np.uint8)


def render_object(vol, rel_rad, px_per_m, squash, layer_px=None, outline=(12, 12, 20), sun=None, ss='auto'):
    """Supersampled render: draw at ss x scale, then average down (premultiplied
    alpha) -> clean colour borders instead of nearest-neighbour staircase noise.
    The outline is added after downsampling so it stays exactly 1 px."""
    if ss == 'auto' or ss is None:
        # small on screen -> more supersampling, so sub-pixel details (windows, thin
        # parts) average out instead of popping on and off between frames (flicker)
        vpx = vol.step * px_per_m
        ss = int(min(4, max(2, math.ceil(2.5 / max(vpx, 1e-3)))))
    if ss <= 1:
        return _render_object(vol, rel_rad, px_per_m, squash, layer_px, outline, sun)
    img, shadow, (cx, cy) = _render_object(vol, rel_rad, px_per_m * ss, squash,
                                           None if layer_px is None else layer_px * ss, None, sun)
    w, h = img.width // ss, img.height // ss
    a = np.asarray(img.crop((0, 0, w * ss, h * ss))).astype(np.float32) / 255
    a = a.reshape(h, ss, w, ss, 4)
    al = a[..., 3:4]
    rgb = (a[..., :3] * al).sum((1, 3))
    alpha = al.sum((1, 3))
    rgb = np.where(alpha > 1e-4, rgb / np.maximum(alpha, 1e-4), 0)
    alpha = alpha / (ss * ss)
    alpha = np.where(alpha >= 0.5, 1.0, np.where(alpha < 0.2, 0.0, alpha))  # crisp silhouette, soft only on thin bits
    out = Image.fromarray((np.concatenate([rgb, alpha], -1) * 255 + 0.5).astype(np.uint8))
    if outline:
        al2 = np.asarray(out)[..., 3] > 127
        g = al2.copy()
        for dy, dx in ((0, 1), (0, -1), (1, 0), (-1, 0)):
            g |= np.roll(np.roll(al2, dy, 0), dx, 1)
        arr = np.asarray(out).copy()
        arr[g & ~al2] = (*outline, 255)
        out = Image.fromarray(arr)
    shadow = shadow.resize((w, h), Image.BILINEAR)
    return out, shadow, (cx / ss, cy / ss)


def _render_object(vol, rel_rad, px_per_m, squash, layer_px=None, outline=(12, 12, 20), sun=None):
    """Render one sprite stack into its own RGBA image.
    px_per_m: screen scale; squash: vertical squash of the ground plane (camera pitch,
    1 = top-down); layer_px: vertical pixels per layer (defaults to step*px_per_m*cos)."""
    lit = vol.lit_slices(rel_rad, **({'sun': sun} if sun else {}))
    Lc, H, W, _ = lit.shape
    s = vol.step * px_per_m
    lp = layer_px if layer_px is not None else s * math.sqrt(max(0.0, 1 - squash ** 2))
    diag = math.hypot(W, H) * s
    cw = int(diag + 6)
    chg = int(diag * squash + 6)
    ch = int(chg + Lc * lp + 6)
    out = Image.new('RGBA', (cw, ch), (0, 0, 0, 0))
    # inverse affine: canvas (x,y) -> slice (u,v)
    cr, sr = math.cos(rel_rad), math.sin(rel_rad)
    cx, cy = cw / 2, ch - chg / 2 - 3
    # forward map (slice centred): x' = s*(cr*u' + sr*v'), y' = s*squash*(-sr*u' + cr*v')
    # where u' = u - W/2, v' = v - H/2 (v down = backward); rotation turns object by rel_rad CW on screen
    inv = np.linalg.inv(np.array([[s * cr, s * sr], [-s * squash * sr, s * squash * cr]]))
    fill = max(1, int(math.ceil(lp)))
    a, b = inv[0]
    d, e = inv[1]
    hc = chg / 2
    c0 = W / 2 - (a * cx + b * hc)
    f0 = H / 2 - (d * cx + e * hc)
    # Within one layer there is no depth order: when the ground plane is squashed
    # (low camera), several slice rows land on the same screen row and NEAREST
    # picks one arbitrarily -> stripes on faces that look at the camera.
    # So: rotate the layer unsquashed, then squash it with "nearest row wins"
    # (rows lower on screen are closer to the camera).
    Hs = int(diag + 6)
    invr = np.linalg.inv(np.array([[s * cr, s * sr], [-s * sr, s * cr]]))
    ra, rb = invr[0]; rd, re_ = invr[1]
    rc0 = W / 2 - (ra * cx + rb * Hs / 2)
    rf0 = H / 2 - (rd * cx + re_ * Hs / 2)
    rows = np.floor((np.arange(Hs) + 0.5 - Hs / 2) * squash + hc).astype(int)
    keep = (rows >= 0) & (rows < int(chg))
    src_rows = np.nonzero(keep)[0]
    grp = rows[keep]
    starts = np.r_[0, np.nonzero(np.diff(grp))[0] + 1]
    out_rows = grp[starts]
    for i in range(Lc):
        if not vol.occ[i].any():
            continue
        # warp each layer ONCE into a small ground-plane image, then stamp it
        # `fill` times at rising heights (closes the gaps between layers)
        rot = np.asarray(Image.fromarray(lit[i]).transform((cw, Hs), Image.AFFINE, (ra, rb, rc0, rd, re_, rf0),
                                                           resample=Image.NEAREST))[src_rows]
        key = np.where(rot[..., 3] > 0, np.arange(len(src_rows))[:, None], -1)
        best = np.maximum.reduceat(key, starts, axis=0)
        sq = np.zeros((int(chg), cw, 4), np.uint8)
        ok = best >= 0
        rr_, cc_ = np.nonzero(ok)
        sq[out_rows[rr_], cc_] = rot[best[rr_, cc_], cc_]
        warped = Image.fromarray(sq)
        for k in range(fill):
            oy = cy - (i + k / fill) * lp
            out.alpha_composite(warped, (0, int(round(oy - hc))))
    if outline:
        al = np.asarray(out)[..., 3] > 0
        g = al.copy()
        for dy, dx in ((0, 1), (0, -1), (1, 0), (-1, 0)):
            g |= np.roll(np.roll(al, dy, 0), dx, 1)
        arr = np.asarray(out).copy()
        arr[g & ~al] = (*outline, 255)
        out = Image.fromarray(arr)
    # contact shadow (footprint flattened on the ground)
    foot = Image.fromarray((vol.foot * 255).astype(np.uint8))
    a, b = inv[0]; d, e = inv[1]
    c0 = W / 2 - (a * cx + b * cy); f0 = H / 2 - (d * cx + e * cy)
    sh = foot.transform((cw, ch), Image.AFFINE, (a, b, c0, d, e, f0), resample=Image.BILINEAR)
    sh = sh.filter(ImageFilter.GaussianBlur(float(min(6.0, max(1.0, s * 2)))))
    shadow = Image.new('RGBA', (cw, ch), (5, 5, 15, 0))
    shadow.putalpha(sh.point(lambda v: int(v * 0.55)))
    return out, shadow, (cx, cy)


def bloom(img, thresh=235, radius=6, strength=0.7):
    a = np.asarray(img.convert('RGB')).astype(np.float32)
    m = a.max(-1, keepdims=True)
    bright = np.where(m >= thresh, a, 0).astype(np.uint8)
    bl = np.asarray(Image.fromarray(bright).filter(ImageFilter.GaussianBlur(radius))).astype(np.float32)
    bl2 = np.asarray(Image.fromarray(bright).filter(ImageFilter.GaussianBlur(radius * 3))).astype(np.float32)
    out = a + bl * strength + bl2 * strength * 0.6
    return Image.fromarray(np.clip(out, 0, 255).astype(np.uint8))
