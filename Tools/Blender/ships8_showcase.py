"""Showcase renders for the 8 ships: toon hero shots, pixel 8-dir raw renders,
sprite-stack slices. blender -b -P Tools/Blender/ships8_showcase.py -- --out /tmp/show"""
import sys, os
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import bpy_kit as K
import ships8 as S

argv = sys.argv[sys.argv.index('--') + 1:] if '--' in sys.argv else []
out = argv[argv.index('--out') + 1] if '--out' in argv else '/tmp/show'
only = argv[argv.index('--only') + 1].split(',') if '--only' in argv else S.NAMES
for n in only:
    S.build(n, 'pbr')
    K.studio()
    K.render_views(os.path.join(out, 'pbr', n), views=('hero',), res=512, samples=32, radius=3.6)
    S.build(n, 'toon')
    for o in K.mesh_objects():
        if 'Glow' not in o.name and not o.name.startswith('Pad'):
            K.add_outline(o, 0.03)
    K.studio(bg='#b8d4ec', key=3.0, toon=True)
    K.eevee(res=512, samples=16)
    K.render_views(os.path.join(out, 'toon', n), views=('hero',), engine='BLENDER_EEVEE_NEXT', radius=3.6)
    S.build(n, 'toon')
    K.studio(key=3.0, toon=True)
    K.render_turntable(os.path.join(out, 'pixraw', n), n_dirs=8, res=64, elev_deg=40, radius=3.4)
    S.build(n, 'flat')
    K.voxel_slices(os.path.join(out, 'stack', n + '.png'), step=0.11)
    K.export_fbx_unity(os.path.join(out, 'fbx', n + '.fbx')) if os.makedirs(os.path.join(out, 'fbx'), exist_ok=True) is None else None
print('[done]')
