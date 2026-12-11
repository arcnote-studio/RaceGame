"""Eight production-candidate hover racers (4 families x A/B).
Family = handling character (shared silhouette language), A/B = weapon + body variant.
  NOVA  balance  : dart hull + engine pods          A rapid twin guns   / B spine cannon, joined pods
  BOLT  speed    : long needle, one big rear engine  A split-fork lasers / B long rail barrel
  WISP  handling : wide flying wing                  A spread barrels    / B twin-boom, belly cannon
  TITAN heavy    : armoured block, many engines      A twin gatling      / B big back cannon, wedge nose
Forward = +Y, up = +Z, metres. build(name, style) -> builds into an empty scene.
Run alone: blender -b -P Tools/Blender/ships8.py -- --out /tmp/ships  (review sheets for all 8)
"""
import sys, os, math
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import bpy_kit as K
from bpy_kit import ring, ring_box

CYL = 12  # cylinder segments; build(..., smooth=True) raises it for round sprite-stack exports

PAL = {  # body, accent(team), dark, glass, glow
    'NOVA-A':  ('#eef2f6', '#1fc8ff', '#262a33', '#0d2236', '#8ff8ff'),
    'NOVA-B':  ('#dfe6f0', '#2f6bff', '#1d2230', '#0b1630', '#8fc0ff'),
    'BOLT-A':  ('#ffd21f', '#16161c', '#2c2c34', '#2a1a05', '#fff2a0'),
    'BOLT-B':  ('#ff8a1a', '#f4f0ea', '#2a2622', '#2a1205', '#ffd28a'),
    'WISP-A':  ('#f2f7f0', '#38f070', '#203026', '#0a2618', '#b0ffc8'),
    'WISP-B':  ('#a6f03a', '#2c3a2a', '#1e2420', '#14240a', '#e4ff9a'),
    'TITAN-A': ('#d8333f', '#e8e4dc', '#2a2a30', '#2a0a10', '#ffb08a'),
    'TITAN-B': ('#8a3cff', '#d8d2e8', '#24202e', '#160a2a', '#e0a8ff'),
}
NAMES = list(PAL)


def mats(name, style):
    b, a, d, g, gl = PAL[name]
    if style == 'toon':
        T = lambda n, c: K.toon_mat(n, c, shade='#1a1c3a')
        return dict(body=T('Body', b), acc=T('Accent', a), dark=T('Dark', d), glass=T('Glass', g),
                    glow=K.flat_mat('Glow', gl))
    if style == 'flat':
        F = K.flat_mat
        return dict(body=F('Body', b), acc=F('Accent', a), dark=F('Dark', d), glass=F('Glass', g), glow=F('Glow', gl), style='flat')
    return dict(body=K.mat('Body', b, metal=0.25, rough=0.35), acc=K.mat('Accent', a, metal=0.2, rough=0.4),
                dark=K.mat('Dark', d, metal=0.7, rough=0.45), glass=K.mat('Glass', g, rough=0.05),
                glow=K.mat('Glow', gl, emit=gl, emit_strength=10))


def pads(M, ys, w=0.7, z=-0.36):
    if M.get('style') == 'flat':
        return  # glow pads under the hull read as specks in sprite stacks
    for i, y in enumerate(ys):
        K.box(f'Pad{i}', (w, 0.32, 0.1), loc=(0, y, z), m=M['glow'])


def nozzle(name, r, y, x, z, M, depth=0.25):
    K.cyl(name + 'Shell', r, depth, loc=(x, y, z), rot=(90, 0, 0), m=M['dark'], verts=CYL)
    K.cyl(name + 'Glow', r * 0.78, 0.12, loc=(x, y - depth / 2 + 0.02, z), rot=(90, 0, 0), m=M['glow'], verts=CYL)


# ------------------------------------------------------------------ NOVA
def nova(M, variant):
    K.loft('Hull', [(-2.1, ring(0.50, 0.30, 0.05)), (-1.3, ring(0.66, 0.42, 0.05)), (-0.1, ring(0.64, 0.44, 0.02)),
                    (1.0, ring(0.46, 0.30, -0.02)), (2.0, ring(0.22, 0.15, -0.06)), (2.6, ring(0.05, 0.04, -0.08))], m=M['body'])
    K.sphere('Canopy', 0.5, loc=(0, 0.45, 0.36), scale=(0.55, 1.4, 0.45), m=M['glass'], seg=24, rings=12)
    pod = K.loft('Pod', [(-2.2, ring(0.30, 0.26)), (-1.9, ring(0.34, 0.30)), (0.5, ring(0.30, 0.26)),
                         (1.3, ring(0.12, 0.10, -0.02))], m=M['acc'])
    pod.location = (1.2, 0, -0.06); K.apply_tf(pod, True); K.mirror_x(pod)
    w = K.plate('Strut', [(0.4, -1.4), (1.0, -1.5), (1.0, 0.2), (0.4, 0.4)], 0.09, at=-0.02, m=M['dark'])
    K.mirror_x(w)
    for x in (1.2, -1.2):
        nozzle(f'N{x}', 0.26, -2.3, x, -0.06, M)
    nozzle('Nc', 0.2, -2.15, 0, 0.06, M)
    K.loft('NoseTip', [(1.85, ring(0.27, 0.18, -0.055)), (2.0, ring(0.235, 0.165, -0.06)),
                       (2.62, ring(0.06, 0.05, -0.08))], m=M['acc'])  # colour split on a clean cross-section
    K.box('StripeR', (0.16, 1.2, 0.12), loc=(0, -1.0, 0.36), rot=(-2, 0, 0), m=M['acc'])
    if variant == 'A':  # twin rapid guns on the pod noses
        for x in (1.2, -1.2):
            K.barrel(f'Gun{x}', 0.07, 0.9, 1.1, x=x, z=-0.06, m=M['dark'])
        fin = K.plate('Fin', [(-2.1, 0.3), (-1.2, 0.35), (-1.7, 0.95), (-2.15, 0.95)], 0.1, at=0, plane='YZ', m=M['acc'])
    else:  # joined pods + spine cannon
        K.loft('Bridge', [(0.9, ring_box(1.35, 0.10, -0.06)), (1.4, ring_box(1.25, 0.08, -0.08))], m=M['acc'])
        K.loft('CannonHousing', [(-1.0, ring(0.2, 0.18, 0.42)), (0.6, ring(0.18, 0.16, 0.42))], m=M['dark'])
        K.barrel('Cannon', 0.09, 1.9, 0.5, z=0.5, m=M['dark'])
        K.cyl('Muzzle', 0.13, 0.18, loc=(0, 2.45, 0.5), rot=(-90, 0, 0), m=M['dark'], verts=CYL)
        for x in (0.35, -0.35):
            K.plate(f'Fin{x}', [(-2.1, 0.25), (-1.3, 0.3), (-1.8, 0.8), (-2.15, 0.8)], 0.1, at=x, plane='YZ', m=M['acc'])
    pads(M, (-1.2, 1.0))


# ------------------------------------------------------------------ BOLT
def bolt(M, variant):
    K.loft('Hull', [(-2.6, ring(0.42, 0.34, 0.05)), (-1.8, ring(0.48, 0.38, 0.05)), (-0.4, ring(0.40, 0.32, 0.0)),
                    (1.2, ring(0.26, 0.20, -0.04)), (2.6, ring(0.10, 0.08, -0.06)), (3.3, ring(0.03, 0.02, -0.07))], m=M['body'])
    K.sphere('Canopy', 0.4, loc=(0, -0.2, 0.33), scale=(0.5, 1.6, 0.42), m=M['glass'], seg=24, rings=12)
    # big single engine ring
    K.loft('Engine', [(-3.1, ring(0.62, 0.55, 0.05, flat=0.9, top=0.85)), (-2.6, ring(0.66, 0.58, 0.05, flat=0.9, top=0.85)),
                      (-1.7, ring(0.50, 0.42, 0.05))], m=M['acc'])
    K.cyl('EngGlow', 0.48, 0.12, loc=(0, -3.09, 0.07), rot=(90, 0, 0), m=M['glow'], verts=CYL)
    w = K.plate('Wing', [(0.3, -2.4), (1.25, -2.9), (1.25, -2.5), (0.3, -1.2)], 0.1, at=-0.02, m=M['dark'])
    K.mirror_x(w)
    # (no painted stripes: thin decals on a curved hull break up at sprite-stack resolution)
    if variant == 'A':  # split fork lasers
        for x in (0.5, -0.5):  # forks stand clear of the hull (no dark patches on the body)
            K.loft(f'Fork{x}', [(0.2, ring(0.09, 0.08)), (2.6, ring(0.07, 0.06)), (3.0, ring(0.03, 0.03))], m=M['dark']).location = (x, 0, -0.05)
            K.sphere(f'Lens{x}', 0.08, loc=(x, 2.6, 0.0), m=M['glow'], seg=8, rings=4)
        m = K.plate('ForkMount', [(0.0, 0.1), (0.55, 0.15), (0.55, 0.9), (0.0, 1.0)], 0.1, at=-0.05, m=M['dark'])
        K.mirror_x(m)
        K.plate('Fin', [(-2.9, 0.5), (-2.2, 0.55), (-2.8, 1.25), (-3.1, 1.25)], 0.1, at=0, plane='YZ', m=M['acc'])
    else:  # long dorsal rail barrel, twin fins, canards
        K.loft('Rail', [(-1.4, ring_box(0.12, 0.12, 0.38)), (3.4, ring_box(0.08, 0.08, 0.38))], m=M['dark'])
        K.box('RailGlow', (0.1, 4.4, 0.08), loc=(0, 1.0, 0.46), m=M['glow'])
        for x in (0.5, -0.5):
            K.plate(f'Fin{x}', [(-2.9, 0.45), (-2.2, 0.5), (-2.7, 1.05), (-3.05, 1.05)], 0.1, at=x, plane='YZ', m=M['acc'])
        c = K.plate('Canard', [(0.2, 1.0), (0.75, 0.75), (0.75, 0.95), (0.2, 1.5)], 0.1, at=-0.02, m=M['dark'])
        K.mirror_x(c)
    pads(M, (-1.8, 1.2), w=0.5)


# ------------------------------------------------------------------ WISP
def wisp(M, variant):
    if variant == 'A':  # manta flying wing
        K.loft('Hull', [(-1.6, ring(0.45, 0.32, 0.05)), (-0.6, ring(0.55, 0.40, 0.05)), (0.8, ring(0.42, 0.32, 0.0)),
                        (1.9, ring(0.16, 0.12, -0.04)), (2.3, ring(0.04, 0.03, -0.05))], m=M['body'])
        w = K.plate('Wing', [(0.3, 1.2), (2.3, -1.3), (2.2, -1.7), (1.4, -1.5), (0.3, -1.7)], 0.12, at=-0.02, m=M['body'], taper=0.97)
        K.mirror_x(w)
        e = K.plate('WingEdge', [(0.45, 1.05), (2.25, -1.25), (2.1, -1.25), (0.45, 0.8)], 0.13, at=-0.02, m=M['acc'])
        K.mirror_x(e)
        tip = K.plate('TipFin', [(-1.6, -0.4), (-1.15, -0.4), (-1.55, 0.25), (-1.75, 0.25)], 0.1, at=2.2, plane='YZ', m=M['acc'])
        K.mirror_x(tip)
        for i, x in enumerate((0.75, 1.0, 1.25)):  # spread barrels poking out of the leading edge
            edge_y = 1.2 - 1.25 * (x - 0.3)
            b = K.barrel(f'Spread{i}', 0.06, 0.7, edge_y - 0.15, x=x, z=-0.02, m=M['dark'])
            K.mirror_x(b)
        for x in (0.45, -0.45):
            nozzle(f'N{x}', 0.2, -1.75, x, 0.05, M)
    else:  # twin-boom, forward-swept wing, belly cannon
        K.loft('Hull', [(-1.2, ring(0.40, 0.30, 0.05)), (0.0, ring(0.50, 0.40, 0.05)), (1.2, ring(0.36, 0.28, 0.0)),
                        (2.2, ring(0.12, 0.10, -0.04)), (2.6, ring(0.03, 0.03, -0.05))], m=M['body'])
        w = K.plate('Wing', [(0.3, 0.0), (2.0, 0.6), (2.1, 0.25), (0.3, -0.7)], 0.1, at=0.0, m=M['body'])
        K.mirror_x(w)
        boom = K.loft('Boom', [(-2.6, ring(0.16, 0.14)), (-2.4, ring(0.2, 0.18)), (0.9, ring(0.16, 0.14)), (1.3, ring(0.05, 0.05))], m=M['acc'])
        boom.location = (1.0, 0, 0.02); K.apply_tf(boom, True); K.mirror_x(boom)
        K.plate('TailBar', [(-2.6, 0.35), (-2.25, 0.35), (-2.25, 0.45), (-2.6, 0.45)], 2.0, at=0, plane='YZ', m=M['acc'])
        for x in (1.0, -1.0):
            K.plate(f'Fin{x}', [(-2.6, 0.1), (-2.2, 0.1), (-2.45, 0.75), (-2.7, 0.75)], 0.1, at=x, plane='YZ', m=M['dark'])
            nozzle(f'N{x}', 0.17, -2.7, x, 0.02, M, depth=0.2)
        nozzle('Nc', 0.22, -1.3, 0, 0.05, M)
        K.loft('Belly', [(-0.6, ring(0.16, 0.14, -0.38)), (1.0, ring(0.14, 0.12, -0.36))], m=M['dark'])
        K.barrel('Cannon', 0.08, 1.6, 0.9, z=-0.33, m=M['dark'])
    K.sphere('Canopy', 0.42, loc=(0, 0.5, 0.33), scale=(0.6, 1.3, 0.5), m=M['glass'], seg=24, rings=12)
    pads(M, (-0.9, 1.0))


# ------------------------------------------------------------------ TITAN
def titan(M, variant):
    if variant == 'A':
        K.loft('Hull', [(-2.2, ring_box(0.95, 0.55, 0.0)), (-0.5, ring_box(1.0, 0.62, 0.0)), (1.2, ring_box(0.9, 0.5, -0.05)),
                        (2.2, ring_box(0.6, 0.22, -0.12)), (2.5, ring_box(0.45, 0.1, -0.15))], m=M['body'])
        K.loft('Cockpit', [(0.0, ring_box(0.45, 0.25, 0.55)), (1.0, ring_box(0.35, 0.12, 0.5))], m=M['glass'])
        for x in (0.55, -0.55):  # twin gatling on a roof turret
            K.cyl(f'Turret{x}', 0.22, 0.5, loc=(x, -0.6, 0.78), rot=(-90, 0, 0), m=M['dark'], verts=CYL)
            for k in range(4):
                a = k * math.pi / 2 + 0.4
                K.barrel(f'Gat{x}{k}', 0.055, 1.3, -0.35, x=x + math.cos(a) * 0.1, z=0.78 + math.sin(a) * 0.1, m=M['dark'], verts=6)
        for x in (0.55, -0.55):
            for z in (0.25, -0.2):
                nozzle(f'N{x}{z}', 0.24, -2.35, x, z, M)
    else:  # wedge / bulldozer nose, big back cannon
        K.loft('Hull', [(-2.3, ring_box(0.9, 0.6, 0.0)), (-0.4, ring_box(1.05, 0.7, 0.0)), (1.0, ring_box(1.05, 0.45, -0.1)),
                        (2.3, ring_box(1.1, 0.08, -0.32, below=1.0))], m=M['body'])
        K.loft('Cockpit', [(-0.2, ring_box(0.4, 0.22, 0.62)), (0.7, ring_box(0.3, 0.08, 0.55))], m=M['glass'])
        K.loft('CannonBase', [(-2.0, ring_box(0.4, 0.3, 0.75)), (-0.6, ring_box(0.35, 0.26, 0.75))], m=M['dark'])
        K.barrel('Cannon', 0.15, 2.8, -0.8, z=0.92, m=M['dark'], verts=CYL)
        K.cyl('Muzzle', 0.21, 0.3, loc=(0, 2.1, 0.92), rot=(-90, 0, 0), m=M['dark'], verts=CYL)
        for x in (0.6, 0, -0.6):
            nozzle(f'N{x}', 0.26, -2.45, x, 0.1, M)
    skirt = K.box('Skirt', (0.18, 3.6, 0.5), loc=(1.08, -0.2, -0.2), m=M['acc'], bevel=0.04)
    K.mirror_x(skirt)
    pads(M, (-1.4, 0.2, 1.6), w=1.4, z=-0.5)


FAM = {'NOVA': nova, 'BOLT': bolt, 'WISP': wisp, 'TITAN': titan}


def build(name, style='pbr', smooth=False):
    """smooth=True: round cross-sections + 32-segment cylinders (sprite-stack export)."""
    global CYL
    CYL = 32 if smooth else 12
    K.RING_SUBDIV = 4 if smooth else 1
    K.reset()
    M = mats(name, style)
    fam, var = name.split('-')
    FAM[fam](M, var)
    for o in K.mesh_objects():
        K.shade(o, smooth=False)
    return M


if __name__ == '__main__':
    argv = sys.argv[sys.argv.index('--') + 1:] if '--' in sys.argv else []
    out = argv[argv.index('--out') + 1] if '--out' in argv else '/tmp/ships'
    only = argv[argv.index('--only') + 1].split(',') if '--only' in argv else NAMES
    for n in only:
        build(n)
        K.report()
        K.studio()
        K.render_views(os.path.join(out, n), views=('hero', 'side', 'top'), res=384, samples=16)
    print('[done]')
