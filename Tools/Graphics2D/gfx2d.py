"""gfx2d: 2D game-graphics helpers (Pillow + numpy). Run with `python3 -I`.

Subcommands:
  pixelize  <in.png|dir> <out_sheet.png> [--colors 16] [--outline #101018] [--preview 4]
      Pre-rendered 3D -> clean pixel art: hard alpha, palette quantize, 1px outline,
      packed into a horizontal sprite sheet (+ x4 preview for checking).
  textpix   <in.txt> <out.png> [--preview 8]
      Hand-written pixel art: a text grid + palette (see samples/item_box.txt).
  stack     <slices.png> <layers> <out.gif> [--scale 4]
      Preview a sprite-stack strip as a rotating GIF (what the game will show).
  sheet     <dir> <out.png> [--cols 8]
      Pack every PNG in a folder into a grid sheet (flipbooks, directions).
Functions are importable too.
"""
import sys, os, math, glob, argparse
import numpy as np
from PIL import Image


def hexrgb(h):
    h = h.lstrip('#')
    return tuple(int(h[i:i + 2], 16) for i in (0, 2, 4))


# ------------------------------------------------------------- pixel art cleanup
def hard_alpha(im, thr=128):
    a = np.array(im.convert('RGBA'))
    a[..., 3] = np.where(a[..., 3] >= thr, 255, 0)
    return Image.fromarray(a)


def quantize(im, colors=16, palette=None):
    """Reduce to N colours (or to an explicit list of '#rrggbb'). Alpha preserved."""
    im = hard_alpha(im)
    a = np.array(im)
    alpha = a[..., 3].copy()
    rgb = Image.fromarray(a[..., :3])
    if palette:
        pal_img = Image.new('P', (1, 1))
        flat = [c for h in palette for c in hexrgb(h)]
        pal_img.putpalette(flat + flat[:3] * (256 - len(palette)))
        q = rgb.quantize(palette=pal_img, dither=Image.Dither.NONE)
    else:
        q = rgb.quantize(colors=colors, method=Image.Quantize.MEDIANCUT, dither=Image.Dither.NONE)
    out = np.array(q.convert('RGB'))
    return Image.fromarray(np.dstack([out, alpha]))


def outline(im, color='#101018', diagonal=False):
    """1px outline around opaque pixels (classic sprite readability trick)."""
    a = np.array(im.convert('RGBA'))
    m = a[..., 3] > 0
    grow = np.zeros_like(m)
    shifts = [(0, 1), (0, -1), (1, 0), (-1, 0)] + ([(1, 1), (1, -1), (-1, 1), (-1, -1)] if diagonal else [])
    for dy, dx in shifts:
        grow |= np.roll(np.roll(m, dy, 0), dx, 1)
    edge = grow & ~m
    a[edge] = (*hexrgb(color), 255)
    return Image.fromarray(a)


def pad(im, p=1):
    out = Image.new('RGBA', (im.width + 2 * p, im.height + 2 * p), (0, 0, 0, 0))
    out.paste(im, (p, p))
    return out


def shared_quantize(frames, colors=16, palette=None):
    """Quantize several frames with ONE palette so colours match across frames."""
    w, h = frames[0].size
    strip = Image.new('RGBA', (w * len(frames), h))
    for i, f in enumerate(frames):
        strip.paste(f, (i * w, 0))
    q = quantize(strip, colors, palette)
    return [q.crop((i * w, 0, (i + 1) * w, h)) for i in range(len(frames))]


def pack(frames, cols=None, bg=(0, 0, 0, 0)):
    cols = cols or len(frames)
    w, h = frames[0].size
    rows = math.ceil(len(frames) / cols)
    sh = Image.new('RGBA', (w * cols, h * rows), bg)
    for i, f in enumerate(frames):
        sh.alpha_composite(f.convert('RGBA'), ((i % cols) * w, (i // cols) * h))
    return sh


def preview(im, scale=4, bg='#2a2e38'):
    """Upscaled copy on a solid background, for looking at the result."""
    b = Image.new('RGBA', im.size, (*hexrgb(bg), 255))
    b.alpha_composite(im.convert('RGBA'))
    return b.resize((im.width * scale, im.height * scale), Image.NEAREST)


def autocrop_union(frames, margin=1):
    boxes = [f.getbbox() for f in frames if f.getbbox()]
    x0 = max(0, min(b[0] for b in boxes) - margin); y0 = max(0, min(b[1] for b in boxes) - margin)
    x1 = max(b[2] for b in boxes) + margin; y1 = max(b[3] for b in boxes) + margin
    return [f.crop((x0, y0, x1, y1)) for f in frames]


# ------------------------------------------------------------- text pixel art
def textpix(text):
    """Format:
        palette:
        . = transparent
        k = #101018
        ...
        ---
        ..kkkk..
        .kyyyyk.
    One character per pixel. Keep sprites <= 32x32; draw silhouette first."""
    head, grid = text.split('---', 1)
    pal = {'.': None}
    for line in head.splitlines():
        if '=' in line:
            k, v = line.split('=', 1)
            k, v = k.strip(), v.strip()
            pal[k] = None if v == 'transparent' else hexrgb(v)
    rows = [r for r in grid.strip('\n').splitlines() if r.strip()]
    w = max(len(r) for r in rows)
    im = Image.new('RGBA', (w, len(rows)), (0, 0, 0, 0))
    for y, r in enumerate(rows):
        for x, ch in enumerate(r):
            c = pal.get(ch)
            if c:
                im.putpixel((x, y), (*c, 255))
    return im


# ------------------------------------------------------------- sprite stacking
def stack_frame(slices, angle_deg, spacing=1.0, scale=1):
    """Draw a sprite stack: bottom slice first, each slice rotated by the same
    angle and shifted up by `spacing` px. This is all the game has to do."""
    w, h = slices[0].size
    big = [s.resize((w * scale, h * scale), Image.NEAREST) for s in slices]
    diag = int(math.hypot(w, h) * scale) + 2
    H = diag + int(len(slices) * spacing * scale) + 2
    out = Image.new('RGBA', (diag, H), (0, 0, 0, 0))
    for i, s in enumerate(big):
        r = s.rotate(angle_deg, resample=Image.NEAREST, expand=True)
        x = (diag - r.width) // 2
        y = H - diag + (diag - r.height) // 2 - int(i * spacing * scale)
        for k in range(max(1, scale)):  # fill gaps between layers
            out.alpha_composite(r, (x, y - k * int(spacing)))
    return out


def split_strip(path, layers):
    im = Image.open(path).convert('RGBA')
    w = im.width // layers
    return [im.crop((i * w, 0, (i + 1) * w, im.height)) for i in range(layers)]


# ------------------------------------------------------------- CLI
def main():
    ap = argparse.ArgumentParser()
    sub = ap.add_subparsers(dest='cmd')
    p = sub.add_parser('pixelize'); p.add_argument('inp'); p.add_argument('out')
    p.add_argument('--colors', type=int, default=16); p.add_argument('--palette', nargs='*')
    p.add_argument('--outline', default='#101018'); p.add_argument('--preview', type=int, default=4)
    t = sub.add_parser('textpix'); t.add_argument('inp'); t.add_argument('out'); t.add_argument('--preview', type=int, default=8)
    s = sub.add_parser('stack'); s.add_argument('inp'); s.add_argument('layers', type=int); s.add_argument('out')
    s.add_argument('--scale', type=int, default=4); s.add_argument('--spacing', type=float, default=1.0)
    g = sub.add_parser('sheet'); g.add_argument('dir'); g.add_argument('out'); g.add_argument('--cols', type=int, default=8)
    a = ap.parse_args()
    if a.cmd == 'pixelize':
        files = sorted(glob.glob(os.path.join(a.inp, '*.png'))) if os.path.isdir(a.inp) else [a.inp]
        frames = autocrop_union([hard_alpha(Image.open(f)) for f in files])
        frames = shared_quantize(frames, a.colors, a.palette)
        if a.outline and a.outline != 'none':
            frames = [outline(pad(f), a.outline) for f in frames]
        sh = pack(frames)
        sh.save(a.out)
        if a.preview:
            preview(sh, a.preview).save(a.out.replace('.png', '_preview.png'))
        print(f'[pixelize] {a.out} frames={len(frames)} frame={frames[0].size}')
    elif a.cmd == 'textpix':
        im = textpix(open(a.inp).read())
        im.save(a.out)
        preview(im, a.preview).save(a.out.replace('.png', '_preview.png'))
        print(f'[textpix] {a.out} {im.size}')
    elif a.cmd == 'stack':
        sl = split_strip(a.inp, a.layers)
        frames = [stack_frame(sl, ang, a.spacing, a.scale) for ang in range(0, 360, 10)]
        bgf = [preview(f, 1) for f in frames]
        bgf[0].save(a.out, save_all=True, append_images=bgf[1:], duration=60, loop=0)
        pack(bgf[::9]).save(a.out.replace('.gif', '_frames.png'))
        print(f'[stack] {a.out}')
    elif a.cmd == 'sheet':
        files = sorted(glob.glob(os.path.join(a.dir, '*.png')))
        pack([Image.open(f).convert('RGBA') for f in files], a.cols).save(a.out)
        print(f'[sheet] {a.out} n={len(files)}')
    else:
        ap.print_help()


if __name__ == '__main__':
    main()
