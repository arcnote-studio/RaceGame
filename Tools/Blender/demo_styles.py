"""Same ship, four looks: toon+outline, pre-rendered pixel sprites (8 dirs),
sprite-stack slices. Run: blender -b -P Tools/Blender/demo_styles.py -- --out /tmp/styles
Post-process the pixel sprites with Tools/Graphics2D/pixelize.py."""
import sys, os
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import bpy_kit as K
import build_racer_nova as SHIP

argv = sys.argv[sys.argv.index('--') + 1:] if '--' in sys.argv else []
out = argv[argv.index('--out') + 1] if '--out' in argv else '/tmp/styles'
os.makedirs(out, exist_ok=True)

# 1) toon + inverted-hull outline
SHIP.build('toon')
for o in K.mesh_objects():
    if not o.name.startswith(('Exhaust', 'Pad')):
        K.add_outline(o, 0.035)
K.studio(bg='#9fc6e8', key=3.0, toon=True)
K.eevee(res=512, samples=16)
K.render_views(os.path.join(out, 'toon'), views=('hero', 'side', 'hero_rear'), engine='BLENDER_EEVEE_NEXT')

# 2) pixel sprites: flat unlit palette, low res, 1 sample, 8 directions
SHIP.build('toon')  # toon bands give pixel art its 2-tone shading
K.studio(key=3.0, toon=True)
K.render_turntable(os.path.join(out, 'pixel_raw'), n_dirs=8, res=56, elev_deg=40)

# 3) sprite stacking slices
SHIP.build('flat')
K.voxel_slices(os.path.join(out, 'stack_slices.png'), res=40)
print('[done]', out)
