"""bpy_kit: small helper library for building game assets in headless Blender.

Usage inside a build script run with:
    blender -b -P build_xxx.py -- --out /path/to/outdir
then in the script:
    import sys, os; sys.path.insert(0, os.path.dirname(__file__)); import bpy_kit as K

Conventions (keep them, the review/export steps rely on them):
  * 1 Blender unit = 1 m. Model faces -Y? No: model the asset facing +Y (forward),
    Z up. export_fbx_unity() converts to Unity (forward +Z, up +Y).
  * Every material is created with K.mat(name, color, ...) so names stay stable.
  * Parts are separate objects while building; K.join_all() merges them at the end
    when one mesh is wanted.
"""
import bpy, bmesh, math, os
from mathutils import Vector


# ---------------------------------------------------------------- scene
def reset():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    _MATS.clear()
    s = bpy.context.scene
    s.unit_settings.system = 'METRIC'
    s.unit_settings.scale_length = 1.0
    return s


def hexcol(h, a=1.0):
    h = h.lstrip('#')
    r, g, b = (int(h[i:i + 2], 16) / 255 for i in (0, 2, 4))
    # sRGB -> linear
    f = lambda c: c / 12.92 if c <= 0.04045 else ((c + 0.055) / 1.055) ** 2.4
    return (f(r), f(g), f(b), a)


_MATS = {}


def mat(name, color='#cccccc', metal=0.0, rough=0.5, emit=None, emit_strength=0.0):
    """Principled material. color/emit are '#rrggbb'. Reused by name."""
    if name in _MATS:
        return _MATS[name]
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    b = m.node_tree.nodes['Principled BSDF']
    b.inputs['Base Color'].default_value = hexcol(color)
    b.inputs['Metallic'].default_value = metal
    b.inputs['Roughness'].default_value = rough
    if emit:
        b.inputs['Emission Color'].default_value = hexcol(emit)
        b.inputs['Emission Strength'].default_value = emit_strength
    m.diffuse_color = hexcol(color)  # used by workbench preview
    _MATS[name] = m
    return m


def assign(obj, m):
    obj.data.materials.clear()
    obj.data.materials.append(m)
    return obj


# ---------------------------------------------------------------- shapes
def _link(obj, name):
    obj.name = name
    obj.data.name = name
    return obj


def box(name, size, loc=(0, 0, 0), rot=(0, 0, 0), m=None, bevel=0.0, seg=2):
    """size = full (x, y, z) in metres. rot in degrees."""
    bpy.ops.mesh.primitive_cube_add(size=1, location=loc, rotation=[math.radians(a) for a in rot])
    o = _link(bpy.context.active_object, name)
    o.scale = size
    apply_tf(o)
    if bevel > 0:
        add_bevel(o, bevel, seg)
    if m:
        assign(o, m)
    return o


def cyl(name, r, depth, loc=(0, 0, 0), rot=(0, 0, 0), m=None, verts=16, r2=None):
    """Cylinder along local Z (or cone when r2 given)."""
    rr = [math.radians(a) for a in rot]
    if r2 is None:
        bpy.ops.mesh.primitive_cylinder_add(vertices=verts, radius=r, depth=depth, location=loc, rotation=rr)
    else:
        bpy.ops.mesh.primitive_cone_add(vertices=verts, radius1=r, radius2=r2, depth=depth, location=loc, rotation=rr)
    o = _link(bpy.context.active_object, name)
    if m:
        assign(o, m)
    return o


def sphere(name, r, loc=(0, 0, 0), scale=(1, 1, 1), m=None, seg=16, rings=8):
    bpy.ops.mesh.primitive_uv_sphere_add(segments=seg, ring_count=rings, radius=r, location=loc)
    o = _link(bpy.context.active_object, name)
    o.scale = scale
    apply_tf(o)
    if m:
        assign(o, m)
    return o


def loft(name, sections, m=None, cap=True):
    """Build a hull from cross-sections.
    sections: list of (y, [(x, z), ...]) — every ring has the same vertex count,
    listed counter-clockwise when seen from +Y. Great for fuselages / car bodies:
    describe the silhouette numerically instead of pushing primitives around."""
    me = bpy.data.meshes.new(name)
    bm = bmesh.new()
    rings = []
    for y, pts in sections:
        rings.append([bm.verts.new((x, y, z)) for x, z in pts])
    n = len(rings[0])
    for a, b in zip(rings, rings[1:]):
        for i in range(n):
            j = (i + 1) % n
            bm.faces.new((a[i], a[j], b[j], b[i]))
    if cap:
        bm.faces.new(list(reversed(rings[0])))
        bm.faces.new(rings[-1])
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    bm.to_mesh(me)
    bm.free()
    o = bpy.data.objects.new(name, me)
    bpy.context.scene.collection.objects.link(o)
    if m:
        assign(o, m)
    return o


def mirror_x(o):
    """Duplicate an object mirrored across X=0 (for wings, pods...)."""
    c = o.copy()
    c.data = o.data.copy()
    c.name = o.name + '.R'
    bpy.context.scene.collection.objects.link(c)
    apply_tf(c, location=True)  # bake position so the flip is about world X=0
    c.scale.x = -1
    apply_tf(c)
    bpy.context.view_layer.objects.active = c
    c.select_set(True)
    bpy.ops.object.mode_set(mode='EDIT')
    bpy.ops.mesh.select_all(action='SELECT')
    bpy.ops.mesh.normals_make_consistent(inside=False)
    bpy.ops.object.mode_set(mode='OBJECT')
    return c


def add_bevel(o, width, seg=2):
    md = o.modifiers.new('Bevel', 'BEVEL')
    md.width = width
    md.segments = seg
    md.limit_method = 'ANGLE'
    return md


def shade(o, smooth=True, angle=35):
    o.data.polygons.foreach_set('use_smooth', [smooth] * len(o.data.polygons))
    if smooth:
        try:  # Blender 4.1+: auto smooth is a modifier
            bpy.context.view_layer.objects.active = o
            bpy.ops.object.shade_auto_smooth(angle=math.radians(angle))
        except Exception:
            pass


def apply_tf(o, location=False):
    for x in bpy.context.selected_objects:
        x.select_set(False)
    o.select_set(True)
    bpy.context.view_layer.objects.active = o
    bpy.ops.object.transform_apply(location=location, rotation=True, scale=True)


def apply_modifiers(o):
    bpy.context.view_layer.objects.active = o
    for md in list(o.modifiers):
        bpy.ops.object.modifier_apply(modifier=md.name)


def mesh_objects():
    return [o for o in bpy.context.scene.objects if o.type == 'MESH']


def join_all(name):
    objs = mesh_objects()
    for o in objs:
        apply_modifiers(o)
    for o in bpy.context.selected_objects:
        o.select_set(False)
    for o in objs:
        o.select_set(True)
    bpy.context.view_layer.objects.active = objs[0]
    bpy.ops.object.join()
    j = bpy.context.active_object
    j.name = name
    j.data.name = name
    return j


# ---------------------------------------------------------------- checks
def bounds(objs=None):
    objs = objs or mesh_objects()
    pts = [o.matrix_world @ Vector(c) for o in objs for c in o.bound_box]
    lo = Vector((min(p.x for p in pts), min(p.y for p in pts), min(p.z for p in pts)))
    hi = Vector((max(p.x for p in pts), max(p.y for p in pts), max(p.z for p in pts)))
    return lo, hi


def report():
    """Print triangle count, size and materials: read this after every build."""
    dg = bpy.context.evaluated_depsgraph_get()
    tris = 0
    for o in mesh_objects():
        e = o.evaluated_get(dg)
        me = e.to_mesh()
        me.calc_loop_triangles()
        tris += len(me.loop_triangles)
        e.to_mesh_clear()
    lo, hi = bounds()
    size = hi - lo
    mats = sorted({s.material.name for o in mesh_objects() for s in o.material_slots if s.material})
    print(f"[report] objects={len(mesh_objects())} tris={tris} "
          f"size(m) x={size.x:.2f} y={size.y:.2f} z={size.z:.2f} materials={mats}")
    return tris, size


# ---------------------------------------------------------------- review renders
def studio(bg='#20242c', key=3.0, toon=False):
    """Neutral 3-point light. Same every time so renders are comparable.
    toon=True: one key sun + background that is seen by the camera but gives no
    ambient light, so cel bands stay clean."""
    s = bpy.context.scene
    w = bpy.data.worlds.new('World')
    s.world = w
    w.use_nodes = True
    nt = w.node_tree
    bgn = nt.nodes['Background']
    bgn.inputs['Color'].default_value = hexcol(bg)
    bgn.inputs['Strength'].default_value = 1.0 if toon else 0.6
    if toon:
        lp = nt.nodes.new('ShaderNodeLightPath')
        dark = nt.nodes.new('ShaderNodeBackground')
        dark.inputs['Color'].default_value = (0.08, 0.08, 0.1, 1)
        mix = nt.nodes.new('ShaderNodeMixShader')
        nt.links.new(lp.outputs['Is Camera Ray'], mix.inputs[0])
        nt.links.new(dark.outputs[0], mix.inputs[1])
        nt.links.new(bgn.outputs[0], mix.inputs[2])
        nt.links.new(mix.outputs[0], nt.nodes['World Output'].inputs[0])
    lo, hi = bounds()
    r = max((hi - lo).length, 1.0)
    rig = (('Key', (1, -1, 1.2), key),) if toon else (
        ('Key', (1, -1, 1.2), key), ('Fill', (-1.2, -0.6, 0.5), key * 0.4),
        ('Rim', (0, 1.3, 0.9), key * 0.8))
    for nm, d, e in rig:
        ld = bpy.data.lights.new(nm, 'SUN')
        ld.energy = e
        lo_ = bpy.data.objects.new(nm, ld)
        s.collection.objects.link(lo_)
        lo_.rotation_euler = (Vector(d) * -1).to_track_quat('-Z', 'Y').to_euler()
    return r


VIEWS = {  # name: direction from object centre towards the camera (Z up, +Y forward)
    'front': (0, 1, 0.12), 'back': (0, -1, 0.12), 'side': (1, 0, 0.05),
    'top': (0, 0, 1), 'hero': (0.9, 0.9, 0.55), 'hero_rear': (-0.8, -1, 0.45),
}


def render_views(outdir, views=('hero', 'front', 'side', 'top', 'back', 'hero_rear'),
                 res=512, engine='CYCLES', samples=24, ortho_views=('front', 'side', 'top', 'back'),
                 radius=None):
    """radius: fixed framing radius in metres (same scale across a lineup); None = fit."""
    """Render each view to outdir/view_<name>.png and a contact sheet sheet.png.
    LOOK AT sheet.png after every build (Read tool) — that is the feedback loop."""
    os.makedirs(outdir, exist_ok=True)
    s = bpy.context.scene
    s.render.engine = engine
    if engine == 'CYCLES':
        s.cycles.device = 'CPU'
        s.cycles.samples = samples
        s.cycles.use_denoising = True
    s.render.resolution_x = s.render.resolution_y = res
    s.render.film_transparent = False
    if engine == 'CYCLES':
        s.view_settings.view_transform = 'AgX' if 'AgX' in [i.identifier for i in s.view_settings.bl_rna.properties['view_transform'].enum_items] else 'Filmic'
    lo, hi = bounds()
    c = (lo + hi) / 2
    rad = radius or (hi - lo).length / 2
    cam_d = bpy.data.cameras.new('ReviewCam')
    cam = bpy.data.objects.new('ReviewCam', cam_d)
    s.collection.objects.link(cam)
    s.camera = cam
    paths = []
    for v in views:
        d = Vector(VIEWS[v]).normalized()
        if v in ortho_views:
            cam_d.type = 'ORTHO'
            ext = hi - lo  # visible extent = the two axes perpendicular to the view
            ax = [i for i in range(3) if abs(d[i]) < 0.5]
            cam_d.ortho_scale = max(ext[i] for i in ax) * 1.12
            dist = rad * 4
        else:
            cam_d.type = 'PERSP'
            cam_d.lens = 50
            dist = rad / math.tan(math.atan(18 / 50)) * 1.05
        cam.location = c + d * dist
        q = (c - cam.location).to_track_quat('-Z', 'Y')
        if v == 'top':  # nose (+Y) pointing up in the image
            q = Vector((0, 0, -1)).to_track_quat('-Z', 'Y')
        cam.rotation_euler = q.to_euler()
        cam_d.clip_end = dist * 4
        p = os.path.join(outdir, f'view_{v}.png')
        s.render.filepath = p
        bpy.ops.render.render(write_still=True)
        paths.append(p)
    bpy.data.objects.remove(cam)
    _contact_sheet(paths, os.path.join(outdir, 'sheet.png'), res)
    return paths


def _contact_sheet(paths, out, res, cols=3):
    rows = (len(paths) + cols - 1) // cols
    W, H = cols * res, rows * res
    sheet = bpy.data.images.new('sheet', W, H, alpha=True)
    px = [0.0] * (W * H * 4)
    for i, p in enumerate(paths):
        im = bpy.data.images.load(p)
        src = list(im.pixels)
        ox, oy = (i % cols) * res, (rows - 1 - i // cols) * res
        for y in range(res):
            row = src[y * res * 4:(y + 1) * res * 4]
            st = ((oy + y) * W + ox) * 4
            px[st:st + res * 4] = row
        bpy.data.images.remove(im)
    sheet.pixels = px
    sheet.filepath_raw = out
    sheet.file_format = 'PNG'
    sheet.save()


# ---------------------------------------------------------------- export
def export_fbx_unity(path, objs=None):
    """FBX that lands in Unity with scale 1, rotation 0, forward = +Z."""
    objs = objs or mesh_objects()
    for o in bpy.context.selected_objects:
        o.select_set(False)
    for o in objs:
        o.select_set(True)
    bpy.ops.export_scene.fbx(filepath=path, use_selection=True, apply_unit_scale=True,
                             apply_scale_options='FBX_SCALE_UNITS', axis_forward='Z', axis_up='Y',
                             bake_space_transform=True, use_mesh_modifiers=True,
                             mesh_smooth_type='FACE', add_leaf_bones=False, path_mode='COPY',
                             embed_textures=False)


def export_glb(path):
    bpy.ops.export_scene.gltf(filepath=path, export_format='GLB', export_apply=True, export_yup=True)


def save_blend(path):
    bpy.ops.wm.save_as_mainfile(filepath=path)


# ================================================================ stylized looks
def toon_mat(name, color, shade='#000000', steps=2, shade_mix=0.45, rim=None):
    """Cel-shaded material (EEVEE only: uses Shader to RGB).
    Light is cut into `steps` flat bands; shadow = color darkened toward `shade`."""
    if name in _MATS:
        return _MATS[name]
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    nt = m.node_tree
    nt.nodes.clear()
    N = nt.nodes.new
    out = N('ShaderNodeOutputMaterial')
    dif = N('ShaderNodeBsdfDiffuse')
    s2r = N('ShaderNodeShaderToRGB')
    ramp = N('ShaderNodeValToRGB')
    ramp.color_ramp.interpolation = 'CONSTANT'
    els = ramp.color_ramp.elements
    lit, dark = hexcol(color), hexcol(shade)
    dk = tuple(lit[i] * (1 - shade_mix) + dark[i] * shade_mix for i in range(3)) + (1,)
    els[0].position, els[0].color = 0.0, dk
    els[1].position, els[1].color = 0.22 if steps == 2 else 0.35, lit  # tuned for a key sun of ~3
    if steps >= 3:
        mid = tuple((lit[i] + dk[i]) / 2 for i in range(3)) + (1,)
        e = els.new(0.1)
        e.color = mid
    emi = N('ShaderNodeEmission')
    nt.links.new(dif.outputs[0], s2r.inputs[0])
    nt.links.new(s2r.outputs['Color'], ramp.inputs['Fac'])
    nt.links.new(ramp.outputs['Color'], emi.inputs['Color'])
    nt.links.new(emi.outputs[0], out.inputs[0])
    m.diffuse_color = lit
    _MATS[name] = m
    return m


def flat_mat(name, color):
    """Unlit flat color (for pixel art / sprite renders: exact palette colors)."""
    if name in _MATS:
        return _MATS[name]
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    nt = m.node_tree
    nt.nodes.clear()
    e = nt.nodes.new('ShaderNodeEmission')
    e.inputs['Color'].default_value = hexcol(color)
    o = nt.nodes.new('ShaderNodeOutputMaterial')
    nt.links.new(e.outputs[0], o.inputs[0])
    m.diffuse_color = hexcol(color)
    _MATS[name] = m
    return m


def add_outline(o, thickness=0.03, color='#101018'):
    """Inverted-hull outline: same trick Unity toon shaders use (works in any engine
    because it is real geometry). Costs 2x tris of the object."""
    if 'OutlineMat' not in _MATS:
        m = bpy.data.materials.new('OutlineMat')
        m.use_nodes = True
        nt = m.node_tree
        nt.nodes.clear()
        e = nt.nodes.new('ShaderNodeEmission')
        e.inputs['Color'].default_value = hexcol(color)
        out = nt.nodes.new('ShaderNodeOutputMaterial')
        # the shell must not cast shadows onto the object it wraps
        lp = nt.nodes.new('ShaderNodeLightPath')
        tr = nt.nodes.new('ShaderNodeBsdfTransparent')
        mix = nt.nodes.new('ShaderNodeMixShader')
        nt.links.new(lp.outputs['Is Shadow Ray'], mix.inputs[0])
        nt.links.new(e.outputs[0], mix.inputs[1])
        nt.links.new(tr.outputs[0], mix.inputs[2])
        nt.links.new(mix.outputs[0], out.inputs[0])
        m.use_backface_culling = True
        try:
            m.use_transparent_shadow = True
        except Exception:
            pass
        _MATS['OutlineMat'] = m
    m = _MATS['OutlineMat']
    o.data.materials.append(m)
    sol = o.modifiers.new('Outline', 'SOLIDIFY')
    sol.thickness = -thickness
    sol.use_flip_normals = True
    sol.material_offset = len(o.data.materials) - 1
    sol.use_rim = False
    for s in o.material_slots:
        if s.material and s.material is not m:
            s.material.use_backface_culling = True
    return sol


def eevee(res=512, samples=16, transparent=False, pixel=False):
    """EEVEE settings. pixel=True: 1 sample, no filtering, Standard view -> crisp pixels."""
    s = bpy.context.scene
    s.render.engine = 'BLENDER_EEVEE_NEXT'
    s.eevee.taa_render_samples = 1 if pixel else samples
    s.render.filter_size = 0.0 if pixel else 1.5
    s.view_settings.view_transform = 'Standard'
    s.render.film_transparent = transparent
    s.render.resolution_x = s.render.resolution_y = res


# ================================================================ 3D -> 2D sprites
def render_turntable(outdir, n_dirs=8, res=64, elev_deg=35, pixel=True, ortho=True, prefix='dir', radius=None):
    """Rotate every mesh around Z and render n_dirs images with a transparent
    background. Use for 8-direction sprites or pre-rendered pixel art."""
    os.makedirs(outdir, exist_ok=True)
    s = bpy.context.scene
    eevee(res=res, transparent=True, pixel=pixel)
    lo, hi = bounds()
    c = (lo + hi) / 2
    rad = radius or (hi - lo).length / 2
    piv = bpy.data.objects.new('Pivot', None)
    s.collection.objects.link(piv)
    piv.location = c
    for o in mesh_objects():
        o.parent = piv
        o.matrix_parent_inverse = piv.matrix_world.inverted()
    cam_d = bpy.data.cameras.new('SpriteCam')
    cam = bpy.data.objects.new('SpriteCam', cam_d)
    s.collection.objects.link(cam)
    s.camera = cam
    cam_d.type = 'ORTHO' if ortho else 'PERSP'
    cam_d.ortho_scale = rad * 2.05
    e = math.radians(elev_deg)
    d = Vector((0, -math.cos(e), math.sin(e)))
    cam.location = c + d * rad * 4
    cam.rotation_euler = (-d).to_track_quat('-Z', 'Y').to_euler()
    cam_d.clip_end = rad * 10
    paths = []
    for i in range(n_dirs):
        piv.rotation_euler = (0, 0, -2 * math.pi * i / n_dirs)
        p = os.path.join(outdir, f'{prefix}_{i:02d}.png')
        s.render.filepath = p
        bpy.ops.render.render(write_still=True)
        paths.append(p)
    return paths


def voxel_slices(path, res=48, layers=None, light=(0.4, -0.5, 0.75), step=None):
    """Solid voxelization -> horizontal strip PNG of top-down slices (bottom layer
    first) for sprite stacking. Colour = material colour of the surface above the
    voxel, lit by a fixed light. res = pixels across the longest XY side."""
    import numpy as np
    from mathutils.bvhtree import BVHTree
    dg = bpy.context.evaluated_depsgraph_get()
    verts, polys, cols = [], [], []
    for o in mesh_objects():
        e = o.evaluated_get(dg)
        me = e.to_mesh()
        base = len(verts)
        verts += [o.matrix_world @ v.co for v in me.vertices]
        for p in me.polygons:
            if p.material_index < len(o.material_slots) and o.material_slots[p.material_index].material:
                mt = o.material_slots[p.material_index].material
                if mt.name == 'OutlineMat':
                    continue
                c = mt.diffuse_color
            else:
                c = (0.8, 0.8, 0.8, 1)
            polys.append([base + i for i in p.vertices])
            cols.append(tuple(c[:3]))
        e.to_mesh_clear()
    bvh = BVHTree.FromPolygons(verts, polys)
    lo, hi = bounds()
    size = hi - lo
    step = step or max(size.x, size.y) / res
    W = int(math.ceil(size.x / step)) + 2
    H = int(math.ceil(size.y / step)) + 2
    L = layers or max(1, int(math.ceil(size.z / step)))
    zstep = size.z / L
    vol = np.zeros((L, H, W, 4), dtype=np.float32)
    Ld = Vector(light).normalized()
    to_srgb = lambda c: c * 12.92 if c <= 0.0031308 else 1.055 * c ** (1 / 2.4) - 0.055
    for j in range(H):
        for i in range(W):
            x = lo.x + (i - 1 + 0.5) * step
            y = lo.y + (H - 2 - j + 0.5) * step  # image row 0 = +Y (forward = up)
            org = Vector((x, y, lo.z - 1))
            hits = []
            z0 = org
            for _ in range(64):
                loc, nrm, idx, dist = bvh.ray_cast(z0, Vector((0, 0, 1)))
                if loc is None:
                    break
                hits.append((loc.z, nrm, idx))
                z0 = loc + Vector((0, 0, 1e-4))
            if len(hits) < 2:
                continue
            for k in range(0, len(hits) - 1, 2):
                zb, zt = hits[k][0], hits[k + 1][0]
                top_n, top_i = hits[k + 1][1], hits[k + 1][2]
                c = cols[top_i]
                shade = 0.55 + 0.45 * max(0.0, top_n.dot(Ld))
                for l in range(L):
                    zc = lo.z + (l + 0.5) * zstep
                    if zb <= zc <= zt:
                        side = 0.8 if zc < zt - zstep else 1.0  # walls a bit darker than tops
                        vol[l, j, i, :3] = [to_srgb(min(1, ch * shade * side)) for ch in c]
                        vol[l, j, i, 3] = 1
    strip = np.concatenate(list(vol), axis=1)
    img = bpy.data.images.new('slices', strip.shape[1], strip.shape[0], alpha=True)
    img.pixels = np.flipud(strip).ravel()
    img.filepath_raw = path
    img.file_format = 'PNG'
    img.save()
    import json
    json.dump({'layers': L, 'w': W, 'h': H, 'step_m': step, 'layer_m': zstep, 'z0_m': lo.z},
              open(path.replace('.png', '.json'), 'w'))
    print(f'[voxel_slices] {path} layers={L} size={W}x{H}')
    return L, W, H


# ================================================================ more shapes
def plate(name, pts, thick, at=0.0, plane='XY', m=None, taper=1.0):
    """Extruded flat polygon: wings (plane 'XY', at = z), fins (plane 'YZ', at = x),
    pts = outline [(u, v), ...] in order. taper < 1 shrinks the top face toward
    its centroid (gives wings a sloped edge)."""
    me = bpy.data.meshes.new(name)
    bm = bmesh.new()
    cu = sum(p[0] for p in pts) / len(pts)
    cv = sum(p[1] for p in pts) / len(pts)
    def P(u, v, w):
        if plane == 'XY':
            return (u, v, at + w)
        return (at + w, u, v)  # YZ: u=y, v=z, extrude along x
    lo = [bm.verts.new(P(u, v, -thick / 2)) for u, v in pts]
    hi = [bm.verts.new(P(cu + (u - cu) * taper, cv + (v - cv) * taper, thick / 2)) for u, v in pts]
    n = len(pts)
    bm.faces.new(list(reversed(lo)))
    bm.faces.new(hi)
    for i in range(n):
        j = (i + 1) % n
        bm.faces.new((lo[i], lo[j], hi[j], hi[i]))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    bm.to_mesh(me)
    bm.free()
    o = bpy.data.objects.new(name, me)
    bpy.context.scene.collection.objects.link(o)
    if m:
        assign(o, m)
    return o


RING_SUBDIV = 1   # set to 3-4 for smooth (round) hulls, e.g. for sprite-stack voxel export


def ring(w, h, zc=0.0, flat=0.6, top=0.7):
    """Rounded cross-section (for loft). w = half width, h = height above zc.
    8 control points; with RING_SUBDIV > 1 a closed Catmull-Rom curve through them
    gives 8*RING_SUBDIV points (round pods/nozzles instead of octagons)."""
    pts = [(w, zc), (w * top, zc + h * 0.7), (0, zc + h), (-w * top, zc + h * 0.7),
           (-w, zc), (-w * 0.8, zc - h * flat), (0, zc - h * flat * 1.1), (w * 0.8, zc - h * flat)]
    if RING_SUBDIV <= 1:
        return pts
    out = []
    n = len(pts)
    for i in range(n):
        p0, p1, p2, p3 = pts[i - 1], pts[i], pts[(i + 1) % n], pts[(i + 2) % n]
        for k in range(RING_SUBDIV):
            t = k / RING_SUBDIV
            t2, t3 = t * t, t * t * t
            out.append(tuple(0.5 * (2 * p1[c] + (-p0[c] + p2[c]) * t + (2 * p0[c] - 5 * p1[c] + 4 * p2[c] - p3[c]) * t2
                                    + (-p0[c] + 3 * p1[c] - 3 * p2[c] + p3[c]) * t3) for c in (0, 1)))
    return out


def ring_box(w, h, zc=0.0, ch=0.25, below=0.5):
    """8-point chamfered box cross-section (armoured / blocky hulls)."""
    c = min(w, h) * ch
    t, b = zc + h, zc - h * below
    return [(w, b + c), (w, t - c), (w - c, t), (-w + c, t), (-w, t - c), (-w, b + c), (-w + c, b), (w - c, b)]


def barrel(name, r, length, y0, x=0.0, z=0.0, m=None, verts=10):
    """Gun barrel along +Y starting at y0."""
    return cyl(name, r, length, loc=(x, y0 + length / 2, z), rot=(-90, 0, 0), m=m, verts=verts)


def voxel_volume(path, step=0.05, pad=2):
    """High quality voxelization for sprite stacking -> .npz with
       occ   (L,H,W) bool   solid voxels (bottom layer first, row 0 = +Y/forward)
       color (L,H,W,3) uint8 sRGB base colour of the NEAREST surface (unlit)
       emit  (L,H,W) bool   voxels from materials named Glow* (unlit, bloom)
       step  voxel size in metres (same in x, y, z).
    Lighting is NOT baked: the renderer lights voxels at draw time so light stays
    fixed in the world while the ship turns."""
    import numpy as np
    from mathutils.bvhtree import BVHTree
    dg = bpy.context.evaluated_depsgraph_get()
    verts, polys, cols, emis = [], [], [], []
    to_srgb = lambda c: c * 12.92 if c <= 0.0031308 else 1.055 * c ** (1 / 2.4) - 0.055
    for o in mesh_objects():
        e = o.evaluated_get(dg)
        me = e.to_mesh()
        base = len(verts)
        verts += [o.matrix_world @ v.co for v in me.vertices]
        for p in me.polygons:
            mt = o.material_slots[p.material_index].material if p.material_index < len(o.material_slots) else None
            if mt and mt.name == 'OutlineMat':
                continue
            c = mt.diffuse_color if mt else (0.8, 0.8, 0.8, 1)
            polys.append([base + i for i in p.vertices])
            cols.append([int(255 * min(1, to_srgb(ch))) for ch in c[:3]])
            emis.append(bool(mt and mt.name.startswith('Glow')))
        e.to_mesh_clear()
    bvh = BVHTree.FromPolygons(verts, polys)
    lo, hi = bounds()
    W = int(math.ceil((hi.x - lo.x) / step)) + 2 * pad
    H = int(math.ceil((hi.y - lo.y) / step)) + 2 * pad
    L = int(math.ceil((hi.z - lo.z) / step)) + 1
    ox, oy, oz = lo.x - pad * step, lo.y - pad * step, lo.z
    occ = np.zeros((L, H, W), bool)
    up = Vector((0, 0, 1))
    # Inside test PER OBJECT (parts overlap, so parity over the whole union would
    # punch holes where two parts intersect), with a tiny jitter so rays never
    # run exactly through shared edges/vertices; occupancy = union of objects.
    for o in mesh_objects():
        e = o.evaluated_get(dg)
        me = e.to_mesh()
        ov = [o.matrix_world @ v.co for v in me.vertices]
        op = [list(p.vertices) for p in me.polygons]
        e.to_mesh_clear()
        if not op:
            continue
        ob = BVHTree.FromPolygons(ov, op)
        olo = Vector((min(v.x for v in ov), min(v.y for v in ov), min(v.z for v in ov)))
        ohi = Vector((max(v.x for v in ov), max(v.y for v in ov), max(v.z for v in ov)))
        i0, i1 = max(0, int((olo.x - ox) / step) - 1), min(W, int((ohi.x - ox) / step) + 2)
        jy0, jy1 = int((olo.y - oy) / step) - 1, int((ohi.y - oy) / step) + 2
        for jy in range(max(0, jy0), min(H, jy1)):
            j = H - 1 - jy
            y = oy + (jy + 0.5) * step + 1.3e-5
            for i in range(i0, i1):
                x = ox + (i + 0.5) * step + 0.7e-5
                z0 = Vector((x, y, olo.z - 1))
                hits = []
                for _ in range(64):
                    loc, nrm, idx, dist = ob.ray_cast(z0, up)
                    if loc is None:
                        break
                    hits.append(loc.z)
                    z0 = loc + Vector((0, 0, 1e-5))
                for k in range(0, len(hits) - 1, 2):
                    a_ = max(0, int(math.floor((hits[k] - oz) / step + 0.5)))
                    b_ = min(L, int(math.floor((hits[k + 1] - oz) / step + 0.5)))
                    occ[a_:b_, j, i] = True
    # surface voxels: solid with at least one empty 6-neighbour
    padv = np.pad(occ, 1)
    nb = np.zeros_like(occ)
    for ax in range(3):
        for s in (1, -1):
            nb |= ~np.roll(padv, s, axis=ax)[1:-1, 1:-1, 1:-1]
    surf = occ & nb
    color = np.zeros((L, H, W, 3), np.uint8)
    emit = np.zeros((L, H, W), bool)
    normal = np.zeros((L, H, W, 3), np.float32)   # true mesh normals (x right, y fwd, z up)
    # Colour from the OUTSIDE: cast a ray from just outside the voxel back toward it,
    # so faces buried inside other overlapping parts (e.g. a strut inside a pod) can
    # never colour the surface. Outward direction = gradient of a blurred occupancy.
    f = np.pad(occ.astype(np.float32), 3)
    for ax in range(3):
        acc = np.zeros_like(f)
        for sft in range(-2, 3):
            acc += np.roll(f, sft, axis=ax)
        f = acc / 5
    gl, gj, gi = np.gradient(f)
    gl, gj, gi = gl[3:-3, 3:-3, 3:-3], gj[3:-3, 3:-3, 3:-3], gi[3:-3, 3:-3, 3:-3]
    for l, j, i in zip(*np.nonzero(surf)):
        p = Vector((ox + (i + 0.5) * step, oy + (H - 1 - j + 0.5) * step, oz + (l + 0.5) * step))
        n = Vector((-gi[l, j, i], gj[l, j, i], -gl[l, j, i]))   # outward, world axes
        idx = None
        if n.length > 1e-6:
            n.normalize()
            for back in (2.0, 1.5, 1.0, 0.75):   # start in EMPTY space just outside the voxel
                start = p + n * (back * step)
                si = int((start.x - ox) / step); sj = H - 1 - int((start.y - oy) / step); sl = int((start.z - oz) / step)
                inside = 0 <= sl < L and 0 <= sj < H and 0 <= si < W and occ[sl, sj, si]
                if not inside:
                    break
            loc, nrm, idx, dist = bvh.ray_cast(start, -n, (back + 1.0) * step)
        if idx is None:
            loc, nrm, idx, dist = bvh.find_nearest(p)
        if idx is not None:
            color[l, j, i] = cols[idx]
            emit[l, j, i] = emis[idx]
            normal[l, j, i] = (nrm.x, nrm.y, nrm.z)   # mesh normals are outward (recalculated)
    interior = occ & ~surf
    color[interior] = (40, 40, 48)
    np.savez_compressed(path, occ=occ, color=color, emit=emit, normal=normal, step=step)
    print(f'[voxel_volume] {path} L={L} H={H} W={W} solid={int(occ.sum())} surface={int(surf.sum())}')
    return occ.shape
