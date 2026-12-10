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
def studio(bg='#20242c', key=3.0):
    """Neutral 3-point light + gradient-free background. Same every time so
    renders are comparable between iterations."""
    s = bpy.context.scene
    w = bpy.data.worlds.new('World')
    s.world = w
    w.use_nodes = True
    w.node_tree.nodes['Background'].inputs['Color'].default_value = hexcol(bg)
    w.node_tree.nodes['Background'].inputs['Strength'].default_value = 0.6
    lo, hi = bounds()
    r = max((hi - lo).length, 1.0)
    for nm, d, e in (('Key', (1, -1, 1.2), key), ('Fill', (-1.2, -0.6, 0.5), key * 0.4),
                     ('Rim', (0, 1.3, 0.9), key * 0.8)):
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
                 res=512, engine='CYCLES', samples=24, ortho_views=('front', 'side', 'top', 'back')):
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
    s.view_settings.view_transform = 'AgX' if 'AgX' in [i.identifier for i in s.view_settings.bl_rna.properties['view_transform'].enum_items] else 'Filmic'
    lo, hi = bounds()
    c = (lo + hi) / 2
    rad = (hi - lo).length / 2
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
