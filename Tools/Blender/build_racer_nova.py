"""Sample asset: low-poly hover racer (NOVA type). Forward = +Y, Z up, metres.
Run:  blender -b -P Tools/Blender/build_racer_nova.py -- --out /tmp/nova
"""
import sys, os
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import bpy_kit as K

argv = sys.argv[sys.argv.index('--') + 1:] if '--' in sys.argv else []
out = argv[argv.index('--out') + 1] if '--out' in argv else '/tmp/nova'
os.makedirs(out, exist_ok=True)

K.reset()
body = K.mat('Body', '#e8ecf2', metal=0.3, rough=0.35)
team = K.mat('Team', '#1fb8ff', metal=0.2, rough=0.4)
dark = K.mat('Dark', '#23262d', metal=0.6, rough=0.5)
glass = K.mat('Glass', '#0b1a2a', metal=0.0, rough=0.05)
glow = K.mat('Glow', '#7ff6ff', emit='#5ee8ff', emit_strength=8)

# --- fuselage: cross sections from tail (y=-2.2) to nose (y=+2.6)
# ring = 8 points (x, z), CCW seen from +Y
def ring(w, h, zc=0.0, flat=0.6):
    return [( w, zc), ( w*0.7, zc+h*0.7), (0, zc+h), (-w*0.7, zc+h*0.7),
            (-w, zc), (-w*0.8, zc-h*flat), (0, zc-h*flat*1.1), ( w*0.8, zc-h*flat)]

hull = K.loft('Hull', [
    (-2.2, ring(0.55, 0.30, 0.05)),
    (-1.4, ring(0.70, 0.42, 0.05)),
    (-0.2, ring(0.68, 0.45, 0.02)),
    ( 1.0, ring(0.50, 0.32, -0.02)),
    ( 2.0, ring(0.26, 0.16, -0.06)),
    ( 2.6, ring(0.06, 0.04, -0.08)),
], m=body)
K.add_bevel(hull, 0.03, 1)

# canopy
can = K.sphere('Canopy', 0.5, loc=(0, 0.35, 0.36), scale=(0.62, 1.5, 0.5), m=glass, seg=12, rings=6)

# engine pods (left, mirrored to right)
pod = K.loft('Pod', [
    (-2.4, ring(0.30, 0.26, 0.0)),
    (-2.1, ring(0.34, 0.30, 0.0)),
    ( 0.4, ring(0.30, 0.26, 0.0)),
    ( 1.2, ring(0.12, 0.10, -0.02)),
], m=team)
pod.location = (1.15, 0, -0.08)
K.apply_tf(pod)
K.mirror_x(pod)

# pod connectors (short wings)
w = K.box('Wing', (1.1, 1.3, 0.08), loc=(0.6, -0.6, -0.02), rot=(0, -6, 0), m=dark, bevel=0.02)
K.mirror_x(w)

# exhaust glow discs
ex = K.cyl('Exhaust', 0.22, 0.06, loc=(1.15, -2.42, -0.08), rot=(90, 0, 0), m=glow, verts=12)
K.mirror_x(ex)
cx = K.cyl('ExhaustCore', 0.18, 0.06, loc=(0, -2.22, 0.05), rot=(90, 0, 0), m=glow, verts=12)

# tail fin + stripe
fin = K.loft('Fin', [
    (-2.1, [(0.04, 0.3), (0, 0.3), (-0.04, 0.3), (-0.04, 0.95), (0, 0.98), (0.04, 0.95)]),
    (-1.2, [(0.04, 0.4), (0, 0.4), (-0.04, 0.4), (-0.04, 0.45), (0, 0.46), (0.04, 0.45)]),
], m=team)
stripe = K.box('Stripe', (0.16, 2.4, 0.05), loc=(0, 1.0, 0.27), rot=(-7, 0, 0), m=team)

# hover pads under the body (glow)
for y in (-1.3, 1.1):
    K.box(f'Pad{y}', (0.7, 0.35, 0.05), loc=(0, y, -0.32), m=glow)

for o in K.mesh_objects():
    K.shade(o, smooth=False)

K.report()
K.studio()
K.render_views(os.path.join(out, 'review'))
K.save_blend(os.path.join(out, 'racer_nova.blend'))
K.export_fbx_unity(os.path.join(out, 'racer_nova.fbx'))
print('[done]', out)
