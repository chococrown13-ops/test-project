"""One 3-D gecko (찰싹이) rendered in every 3-D style Blender can give us: soft 3-D toy, toon (cel + outline),
low-poly (flat facets), voxel (cubes), clay. The body is metaballs (smooth joints), colours are painted by position,
so every style shares the same model and colours.
blender -b --python gecko3d.py -- OUTDIR [STYLE ...]   (styles: soft toon lowpoly voxel clay)"""
import sys, math, bpy, bmesh
from mathutils import Vector, Matrix
from mathutils.bvhtree import BVHTree

argv = sys.argv[sys.argv.index("--") + 1:]
OUT = argv[0]
STYLES = argv[1:] or ["soft", "toon", "lowpoly", "voxel", "clay"]

def lin(h):
    h = h.lstrip("#"); return tuple((int(h[i:i + 2], 16) / 255) ** 2.2 for i in (0, 2, 4))
SKIN, SHADE, BELLY, SPOT, PINK, GOLD, INK, WHITE = map(lin, ["#8AD99A", "#5DBB78", "#F3FFE2", "#3F9E78", "#FF9FB0", "#F0A820", "#1A0A04", "#FFFFFF"])

def smoothstep(x, a, b):
    t = max(0.0, min(1.0, (x - a) / (b - a))); return t * t * (3 - 2 * t)
def mix(a, b, t): return tuple(a[i] + (b[i] - a[i]) * t for i in range(3))

# ------------------------------------------------------------------ the model (colour rules by part)
SPOTS = [Vector(p) for p in [(-0.32, -0.3, 0.95), (0.36, -0.2, 0.62), (-0.42, 0.1, 0.5), (0.2, 0.35, 0.9), (-0.15, -0.2, 1.72),
                              (0.22, -0.35, 1.62), (0.0, 0.05, 1.78), (0.95, 0.55, 0.55), (1.05, 0.5, 1.0), (0.85, 0.5, 1.35)]]
def body_col(co):
    c = SKIN
    if co.y < -0.18 and (co.x / 0.3) ** 2 + ((co.z - 0.62) / 0.42) ** 2 < 1: return BELLY
    for s in SPOTS:
        if (co - s).length < 0.1: return SPOT
    if co.z < 0.1 and co.y < -0.3: return mix(SKIN, WHITE, 0.45)        # sticky toe pads
    return c
def head_col(co):
    if co.y < -0.2 and co.z < 1.5 + HZ and abs(co.x) < 0.55: c = BELLY        # light chin
    else: c = SKIN
    for s in SPOTS:
        if (co - s).length < 0.09: return SPOT
    for sx in (-0.52, 0.52):
        d = Vector((co.x - sx, 0, co.z - 1.5 - HZ)).length
        if co.y < -0.3 and d < 0.13: return PINK
    return c

BODY = [("ELLIPSOID", (0, 0, 0.66), 0.62, (0.88, 0.8, 1.0)),
        ("BALL", (-0.2, -0.32, 0.12), 0.2, None), ("BALL", (0.2, -0.32, 0.12), 0.2, None),       # feet
        ("BALL", (-0.33, -0.12, 0.2), 0.24, None), ("BALL", (0.33, -0.12, 0.2), 0.24, None)]
for sd in (-1, 1):                                                                                # arms out, hands up
    for i in range(6):
        t = i / 5
        BODY.append(("BALL", (sd * (0.32 + 0.38 * t), -0.18 - 0.12 * t, 0.98 - 0.05 * t + 0.12 * t * t), 0.14 - 0.02 * t, None))
    for k in (-1, 0, 1):
        BODY.append(("BALL", (sd * 0.78 + k * 0.05, -0.36, 1.05 + k * 0.08), 0.06, None))         # finger pads
for sd in (-1, 1):
    for k in (-1, 0, 1):
        BODY.append(("BALL", (sd * 0.2 + k * 0.1, -0.5, 0.05), 0.065, None))                      # toe pads
for i in range(16):                                                                               # tail curling up behind
    t = i / 15; a = t * 3.4
    BODY.append(("BALL", (0.45 + 0.75 * t + 0.18 * math.sin(a), 0.25 - 0.1 * t, 0.25 + 0.85 * t * t + 0.12 * math.cos(a) * t), 0.2 - 0.12 * t, None))
HZ = -0.3   # the head sits this much lower than first drawn, right on the shoulders
HEAD = [("ELLIPSOID", (0, -0.05, 1.62 + HZ), 0.72, (1.12, 0.92, 0.7)),
        ("ELLIPSOID", (0, -0.38, 1.5 + HZ), 0.36, (1.3, 0.8, 0.6)),
        ("BALL", (-0.36, -0.2, 1.98 + HZ), 0.3, None), ("BALL", (0.36, -0.2, 1.98 + HZ), 0.3, None)]       # eye bulges

GROW = 1.32
def meta(name, elems, res=0.02):
    mb = bpy.data.metaballs.new(name); mb.resolution = mb.render_resolution = res; mb.threshold = 0.6
    o = bpy.data.objects.new(name, mb); bpy.context.scene.collection.objects.link(o)
    for kind, co, r, size in elems:
        e = mb.elements.new(type=kind); e.co = co; e.radius = r * GROW
        if size: e.size_x, e.size_y, e.size_z = size
    bpy.context.view_layer.update()
    me = bpy.data.meshes.new_from_object(o.evaluated_get(bpy.context.evaluated_depsgraph_get()))
    bpy.data.objects.remove(o); bpy.data.metaballs.remove(mb)
    m = bpy.data.objects.new(name, me); bpy.context.scene.collection.objects.link(m)
    return m

def eyes():
    """Golden gecko eyes with slit pupils and a glint, set on the front of the bulges. Returns [(object, colour)]."""
    out = []
    for sd in (-1, 1):
        c = Vector((sd * 0.36, -0.2, 1.98 + HZ)); d = Vector((sd * 0.25, -1, 0.18)).normalized()
        rot = d.to_track_quat("-Y", "Z").to_matrix().to_4x4()
        for (r, sc, off, col) in [(0.27, (1, 0.45, 1), 0.2, GOLD), (0.1, (0.32, 0.3, 1.25), 0.33, INK), (0.07, (1, 0.5, 1), 0.39, WHITE)]:
            bpy.ops.mesh.primitive_uv_sphere_add(segments=32, ring_count=16, radius=r)
            o = bpy.context.active_object
            p = c + d * off
            if col == WHITE: p = p + Vector((-0.07, 0, 0.09))
            o.matrix_world = Matrix.Translation(p) @ rot @ Matrix.Diagonal((*sc, 1))
            bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
            out.append((o, col))
    return out

def mouth(head):
    """A wide smile drawn on the face: a tube along points cast onto the head."""
    tree = BVHTree.FromObject(head, bpy.context.evaluated_depsgraph_get())
    pts = []
    for i in range(13):
        x = -0.34 + 0.68 * i / 12
        z = 1.42 + HZ - 0.07 * math.cos((x / 0.34) * math.pi / 2)
        hit = tree.ray_cast(Vector((x, -3, z)), Vector((0, 1, 0)))
        if hit[0]: pts.append(hit[0] + hit[1] * 0.012)
    cu = bpy.data.curves.new("mouth", "CURVE"); cu.dimensions = "3D"; cu.bevel_depth = 0.022; cu.bevel_resolution = 3
    sp = cu.splines.new("POLY"); sp.points.add(len(pts) - 1)
    for p, v in zip(sp.points, pts): p.co = (*v, 1)
    o = bpy.data.objects.new("mouth", cu); bpy.context.scene.collection.objects.link(o)
    bpy.context.view_layer.objects.active = o; o.select_set(True)
    bpy.ops.object.convert(target="MESH"); o.select_set(False)
    return o

def paint(o, fn, per_face=False):
    me = o.data
    for a in list(me.color_attributes): me.color_attributes.remove(a)
    if per_face:
        ca = me.color_attributes.new("Col", "FLOAT_COLOR", "CORNER")
        for poly in me.polygons:
            c = fn(o.matrix_world @ poly.center)
            for li in poly.loop_indices: ca.data[li].color = (*c, 1)
    else:
        ca = me.color_attributes.new("Col", "FLOAT_COLOR", "POINT")
        for v in me.vertices: ca.data[v.index].color = (*fn(o.matrix_world @ v.co), 1)

# ------------------------------------------------------------------ materials per style
def node(nt, kind, **kw):
    n = nt.nodes.new(kind)
    for k, v in kw.items(): setattr(n, k, v)
    return n

def principled(name, rough=0.5, sss=0.0, sheen=0.0, coat=0.0, bump=0.0):
    m = bpy.data.materials.new(name); m.use_nodes = True; nt = m.node_tree
    b = nt.nodes["Principled BSDF"]
    attr = node(nt, "ShaderNodeAttribute", attribute_name="Col"); nt.links.new(attr.outputs["Color"], b.inputs["Base Color"])
    b.inputs["Roughness"].default_value = rough; b.inputs["Subsurface Weight"].default_value = sss
    b.inputs["Sheen Weight"].default_value = sheen; b.inputs["Coat Weight"].default_value = coat
    if sss: b.inputs["Subsurface Radius"].default_value = (0.3, 0.2, 0.1)
    if bump:   # thumb-pressed clay: fine noise bump
        n = node(nt, "ShaderNodeTexNoise"); n.inputs["Scale"].default_value = 18; n.inputs["Detail"].default_value = 6
        bp = node(nt, "ShaderNodeBump"); bp.inputs["Strength"].default_value = bump
        nt.links.new(n.outputs["Fac"], bp.inputs["Height"]); nt.links.new(bp.outputs["Normal"], b.inputs["Normal"])
    return m

LIGHT = Vector((-0.55, -0.65, 0.75)).normalized()
def toon(name):
    """Emission-only cel shading (two tones, a soft rim), the look of toon-shaded game characters."""
    m = bpy.data.materials.new(name); m.use_nodes = True; nt = m.node_tree; nt.nodes.clear()
    out = node(nt, "ShaderNodeOutputMaterial")
    col = node(nt, "ShaderNodeAttribute", attribute_name="Col").outputs["Color"]
    geo = node(nt, "ShaderNodeNewGeometry")
    dot = node(nt, "ShaderNodeVectorMath", operation="DOT_PRODUCT"); nt.links.new(geo.outputs["Normal"], dot.inputs[0]); dot.inputs[1].default_value = LIGHT
    ramp = node(nt, "ShaderNodeValToRGB"); nt.links.new(dot.outputs["Value"], ramp.inputs[0])
    e = ramp.color_ramp.elements; e[0].position, e[1].position = 0.0, 0.08
    def mixc(a, b, fac_socket=None, fac=1.0, blend="MIX"):
        mm = node(nt, "ShaderNodeMix", data_type="RGBA", blend_type=blend, clamp_result=True)
        mm.inputs[0].default_value = fac
        if fac_socket is not None: nt.links.new(fac_socket, mm.inputs[0])
        for sock, v in ((6, a), (7, b)):
            if isinstance(v, tuple): mm.inputs[sock].default_value = v
            else: nt.links.new(v, mm.inputs[sock])
        return mm.outputs[2]
    shadow = mixc(col, (0.72, 0.6, 0.72, 1), blend="MULTIPLY")
    lit = mixc(shadow, col, ramp.outputs["Color"])
    lw = node(nt, "ShaderNodeLayerWeight"); lw.inputs[0].default_value = 0.3
    rim = node(nt, "ShaderNodeValToRGB"); nt.links.new(lw.outputs["Facing"], rim.inputs[0])
    r = rim.color_ramp.elements; r[0].position, r[1].position = 0.8, 0.86
    k = node(nt, "ShaderNodeMath", operation="MULTIPLY"); k.inputs[1].default_value = 0.35; nt.links.new(rim.outputs["Color"], k.inputs[0])
    fin = mixc(lit, (1, 0.95, 0.85, 1), k.outputs[0], blend="SCREEN")
    em = node(nt, "ShaderNodeEmission"); nt.links.new(fin, em.inputs[0]); nt.links.new(em.outputs[0], out.inputs[0])
    return m

def outline_mat():
    m = bpy.data.materials.new("outline"); m.use_nodes = True; nt = m.node_tree; nt.nodes.clear()
    out = node(nt, "ShaderNodeOutputMaterial"); em = node(nt, "ShaderNodeEmission"); em.inputs[0].default_value = (*lin("#2A160C"), 1)
    tr = node(nt, "ShaderNodeBsdfTransparent"); geo = node(nt, "ShaderNodeNewGeometry"); mx = node(nt, "ShaderNodeMixShader")
    nt.links.new(geo.outputs["Backfacing"], mx.inputs[0]); nt.links.new(em.outputs[0], mx.inputs[1]); nt.links.new(tr.outputs[0], mx.inputs[2])
    nt.links.new(mx.outputs[0], out.inputs[0]); return m

# ------------------------------------------------------------------ voxels
def voxelize(parts, size=0.075):
    """Fills a grid with the parts (inside test by nearest surface normal), keeps only visible cubes, one mesh."""
    trees = [(BVHTree.FromObject(o, bpy.context.evaluated_depsgraph_get()), fn) for o, fn in parts]
    lo = Vector((-1.4, -1.2, -0.05)); hi = Vector((1.6, 1.2, 2.5))
    nx, ny, nz = (int((hi[i] - lo[i]) / size) + 1 for i in range(3))
    grid = {}
    for k in range(nz):
        for j in range(ny):
            for i in range(nx):
                p = lo + Vector((i + 0.5, j + 0.5, k + 0.5)) * size
                for tree, fn in reversed(trees):     # later parts (eyes, mouth) win
                    loc, nrm, _, dist = tree.find_nearest(p)
                    if loc is not None and (dist < size * 0.5 or (p - loc).dot(nrm) < 0):
                        grid[(i, j, k)] = fn(loc if dist < size else p); break
    # drop stray single cubes (thin parts such as the mouth tube can mark a lone cell outside)
    grid = {c: v for c, v in grid.items() if sum((c[0] + d[0], c[1] + d[1], c[2] + d[2]) in grid for d in ((1,0,0),(-1,0,0),(0,1,0),(0,-1,0),(0,0,1),(0,0,-1))) >= 2}
    bm = bmesh.new(); colors = []
    faces = [((1, 0, 0), [(1, 0, 0), (1, 1, 0), (1, 1, 1), (1, 0, 1)]), ((-1, 0, 0), [(0, 0, 0), (0, 0, 1), (0, 1, 1), (0, 1, 0)]),
             ((0, 1, 0), [(0, 1, 0), (0, 1, 1), (1, 1, 1), (1, 1, 0)]), ((0, -1, 0), [(0, 0, 0), (1, 0, 0), (1, 0, 1), (0, 0, 1)]),
             ((0, 0, 1), [(0, 0, 1), (1, 0, 1), (1, 1, 1), (0, 1, 1)]), ((0, 0, -1), [(0, 0, 0), (0, 1, 0), (1, 1, 0), (1, 0, 0)])]
    for (i, j, k), c in grid.items():
        for (d, quad) in faces:
            if (i + d[0], j + d[1], k + d[2]) in grid: continue
            vs = [bm.verts.new(lo + Vector((i + q[0], j + q[1], k + q[2])) * size) for q in quad]
            bm.faces.new(vs); colors.append(c)
    me = bpy.data.meshes.new("vox"); bm.to_mesh(me); bm.free()
    ca = me.color_attributes.new("Col", "FLOAT_COLOR", "CORNER")
    for poly, c in zip(me.polygons, colors):
        for li in poly.loop_indices: ca.data[li].color = (*c, 1)
    o = bpy.data.objects.new("vox", me); bpy.context.scene.collection.objects.link(o)
    return o, len(grid)

# ------------------------------------------------------------------ one render per style
def build():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    body = meta("Body", BODY); head = meta("Head", HEAD)
    paint(body, body_col); paint(head, head_col)
    ey = eyes(); mo = mouth(head)
    for o, c in ey: paint(o, lambda co, c=c: c)
    paint(mo, lambda co: INK)
    return body, head, ey, mo

def stage(style):
    S = bpy.context.scene
    bpy.ops.mesh.primitive_plane_add(size=30, location=(0, 0, 0)); g = bpy.context.active_object; g.is_shadow_catcher = True
    cam = bpy.data.objects.new("cam", bpy.data.cameras.new("cam")); S.collection.objects.link(cam); S.camera = cam
    cam.location = (-3.6, -6.8, 2.6); t = Vector((0.2, 0, 0.95)); cam.rotation_euler = (t - cam.location).to_track_quat("-Z", "Y").to_euler(); cam.data.lens = 62
    w = bpy.data.worlds.new("w"); S.world = w; w.use_nodes = True
    w.node_tree.nodes["Background"].inputs[0].default_value = (*lin("#FFF6E8"), 1); w.node_tree.nodes["Background"].inputs[1].default_value = 0.0 if style == "toon" else 0.45
    if style != "toon":
        bpy.ops.object.light_add(type="AREA", location=(-3, -4, 5)); L = bpy.context.active_object; L.data.energy = 650; L.data.size = 4
        L.rotation_euler = (math.radians(45), 0, math.radians(-35))
        bpy.ops.object.light_add(type="AREA", location=(4, 2, 3)); L = bpy.context.active_object; L.data.energy = 300; L.data.size = 3; L.data.color = (0.85, 0.9, 1)
        L.rotation_euler = (math.radians(70), 0, math.radians(110))
    else: g.hide_render = True
    S.render.engine = "CYCLES"; S.cycles.device = "CPU"; S.cycles.samples = 24 if style == "toon" else 64; S.cycles.use_denoising = style != "toon"
    S.render.resolution_x = S.render.resolution_y = 720; S.render.film_transparent = True
    S.view_settings.view_transform = "Standard"
    S.render.filepath = f"{OUT}/gecko-{style}.png"
    bpy.ops.render.render(write_still=True)

for style in STYLES:
    body, head, ey, mo = build()
    objs = [body, head] + [o for o, _ in ey] + [mo]
    if style == "soft":
        m = principled("soft", rough=0.42, sss=0.12, sheen=0.3, coat=0.25)
        for o in objs: o.data.materials.append(m); [setattr(p, "use_smooth", True) for p in o.data.polygons]
    elif style == "clay":
        m = principled("clay", rough=0.85, sss=0.05, bump=0.25)
        for o in objs: o.data.materials.append(m); [setattr(p, "use_smooth", True) for p in o.data.polygons]
    elif style == "toon":
        m, ol = toon("toon"), outline_mat()
        for o in objs:
            o.data.materials.append(m); [setattr(p, "use_smooth", True) for p in o.data.polygons]
            if o in (body, head):
                o.data.materials.append(ol); sm = o.modifiers.new("hull", "SOLIDIFY"); sm.thickness = 0.022; sm.offset = 1
                sm.use_flip_normals = True; sm.material_offset = 1; sm.use_rim = False
    elif style == "lowpoly":
        m = principled("low", rough=0.75)
        for o, fn in [(body, body_col), (head, head_col)]:
            d = o.modifiers.new("dec", "DECIMATE"); d.ratio = 0.035
            bpy.context.view_layer.objects.active = o; bpy.ops.object.modifier_apply(modifier="dec")
            paint(o, fn, per_face=True)
        for o, c in ey:
            d = o.modifiers.new("dec", "DECIMATE"); d.ratio = 0.2; bpy.context.view_layer.objects.active = o; bpy.ops.object.modifier_apply(modifier="dec")
            paint(o, lambda co, c=c: c, per_face=True)
        for o in objs: o.data.materials.append(m); [setattr(p, "use_smooth", False) for p in o.data.polygons]
    elif style == "voxel":
        parts = [(body, body_col), (head, head_col)] + [(o, (lambda co, c=c: c)) for o, c in ey] + [(mo, lambda co: INK)]
        vox, n = voxelize(parts)
        for o in objs: o.hide_render = True
        vox.data.materials.append(principled("vox", rough=0.6)); print("voxels", n)
    stage(style)
