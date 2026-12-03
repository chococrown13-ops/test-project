"""셋모아 쑥쑥: 화르미 ★1 as a toon-shaded 3-D model (smooth metaball body, painted colour regions,
inverted-hull outline, texture eyes). Cycles with emission-only toon shading, so it renders headless on CPU.
blender -b --python fox3d.py -- OUT.png [YAW_DEG] [SAMPLES]"""
import sys, math, bpy, bmesh
from mathutils import Vector, Quaternion, Matrix

argv = sys.argv[sys.argv.index("--") + 1:]
OUT = argv[0]
YAW = float(argv[1]) if len(argv) > 1 else -28
SAMPLES = int(argv[2]) if len(argv) > 2 else 48
HERE = __file__.rsplit("/", 1)[0]

def lin(h):
    h = h.lstrip("#"); return tuple((int(h[i:i + 2], 16) / 255) ** 2.2 for i in (0, 2, 4))

ORANGE, ORANGE_D, CREAM, BROWN, PINK = lin("#F57F2C"), lin("#E86A22"), lin("#FFF1DD"), lin("#5E2E20"), lin("#FF8FA0")
LINE = lin("#3A1A10")
LIGHT = Vector((-0.55, -0.65, 0.75)).normalized()

bpy.ops.wm.read_factory_settings(use_empty=True)
S = bpy.context.scene

# ---------- materials ----------
def node(nt, kind, **kw):
    n = nt.nodes.new(kind)
    for k, v in kw.items(): setattr(n, k, v)
    return n

def mix(nt, a, b, fac=1.0, blend="MIX"):
    m = node(nt, "ShaderNodeMix", data_type="RGBA", blend_type=blend, clamp_result=True)
    m.inputs[0].default_value = fac
    for sock, v in ((6, a), (7, b)):
        if isinstance(v, tuple): m.inputs[sock].default_value = v + (1,) if len(v) == 3 else v
        else: nt.links.new(v, m.inputs[sock])
    return m

def toon_mat(name):
    m = bpy.data.materials.new(name); m.use_nodes = True; nt = m.node_tree; nt.nodes.clear()
    out = node(nt, "ShaderNodeOutputMaterial")
    col = node(nt, "ShaderNodeAttribute", attribute_name="Col").outputs["Color"]
    geo = node(nt, "ShaderNodeNewGeometry")
    dot = node(nt, "ShaderNodeVectorMath", operation="DOT_PRODUCT")
    nt.links.new(geo.outputs["Normal"], dot.inputs[0]); dot.inputs[1].default_value = LIGHT
    ramp = node(nt, "ShaderNodeValToRGB"); nt.links.new(dot.outputs["Value"], ramp.inputs[0])
    e = ramp.color_ramp.elements; e[0].position, e[1].position = 0.40, 0.50   # dot -> (dot+1)/2 below
    mr = node(nt, "ShaderNodeMapRange"); mr.inputs[1].default_value, mr.inputs[2].default_value = -1, 1
    nt.links.new(dot.outputs["Value"], mr.inputs[0]); nt.links.new(mr.outputs[0], ramp.inputs[0])
    shadow = mix(nt, col, (0.70, 0.55, 0.66), blend="MULTIPLY")
    lit = mix(nt, shadow.outputs[2], col); nt.links.new(ramp.outputs["Color"], lit.inputs[0])
    # soft top-light gradient inside the lit side
    soft = node(nt, "ShaderNodeMapRange"); soft.inputs[1].default_value, soft.inputs[2].default_value = 0.5, 1.0
    soft.inputs[3].default_value, soft.inputs[4].default_value = 0.0, 0.18
    nt.links.new(mr.outputs[0], soft.inputs[0])
    lit2 = mix(nt, lit.outputs[2], (1, 0.93, 0.8)); nt.links.new(soft.outputs[0], lit2.inputs[0])
    ao = node(nt, "ShaderNodeAmbientOcclusion", samples=12); ao.inputs["Distance"].default_value = 0.22
    aor = node(nt, "ShaderNodeMapRange"); aor.inputs[3].default_value = 0.86
    nt.links.new(ao.outputs["AO"], aor.inputs[0])
    aom = mix(nt, lit2.outputs[2], (1, 1, 1), blend="MULTIPLY")
    comb = node(nt, "ShaderNodeCombineColor"); [nt.links.new(aor.outputs[0], comb.inputs[i]) for i in range(3)]
    nt.links.new(comb.outputs[0], aom.inputs[7])
    lw = node(nt, "ShaderNodeLayerWeight"); lw.inputs[0].default_value = 0.35
    rim = node(nt, "ShaderNodeValToRGB"); nt.links.new(lw.outputs["Facing"], rim.inputs[0])
    r = rim.color_ramp.elements; r[0].position, r[1].position = 0.78, 0.86
    rimc = mix(nt, aom.outputs[2], (1.0, 0.86, 0.62), blend="SCREEN"); nt.links.new(rim.outputs["Color"], rimc.inputs[0])
    rimc.inputs[0].default_value = 0
    sc = node(nt, "ShaderNodeMath", operation="MULTIPLY"); sc.inputs[1].default_value = 0.45
    nt.links.new(rim.outputs["Color"], sc.inputs[0]); nt.links.new(sc.outputs[0], rimc.inputs[0])
    em = node(nt, "ShaderNodeEmission"); nt.links.new(rimc.outputs[2], em.inputs[0])
    nt.links.new(em.outputs[0], out.inputs[0])
    return m

def outline_mat():
    m = bpy.data.materials.new("outline"); m.use_nodes = True; nt = m.node_tree; nt.nodes.clear()
    out = node(nt, "ShaderNodeOutputMaterial")
    em = node(nt, "ShaderNodeEmission"); em.inputs[0].default_value = LINE + (1,)
    tr = node(nt, "ShaderNodeBsdfTransparent")
    geo = node(nt, "ShaderNodeNewGeometry")
    mx = node(nt, "ShaderNodeMixShader")
    nt.links.new(geo.outputs["Backfacing"], mx.inputs[0])
    nt.links.new(em.outputs[0], mx.inputs[1]); nt.links.new(tr.outputs[0], mx.inputs[2])
    nt.links.new(mx.outputs[0], out.inputs[0])
    return m

def emit_mat(name, strength):
    m = bpy.data.materials.new(name); m.use_nodes = True; nt = m.node_tree; nt.nodes.clear()
    out = node(nt, "ShaderNodeOutputMaterial")
    col = node(nt, "ShaderNodeAttribute", attribute_name="Col")
    em = node(nt, "ShaderNodeEmission"); em.inputs[1].default_value = strength
    nt.links.new(col.outputs["Color"], em.inputs[0]); nt.links.new(em.outputs[0], out.inputs[0])
    return m

def eye_mat():
    m = bpy.data.materials.new("eye"); m.use_nodes = True; nt = m.node_tree; nt.nodes.clear()
    out = node(nt, "ShaderNodeOutputMaterial")
    tc = node(nt, "ShaderNodeTexCoord")
    mp = node(nt, "ShaderNodeMapping"); mp.inputs["Location"].default_value = (0.5, 0.5, 0.5)
    mp.inputs["Scale"].default_value = (0.5, 0.5, 0.5)
    nt.links.new(tc.outputs["Object"], mp.inputs[0])
    sep = node(nt, "ShaderNodeSeparateXYZ"); nt.links.new(mp.outputs[0], sep.inputs[0])
    uv = node(nt, "ShaderNodeCombineXYZ"); nt.links.new(sep.outputs[0], uv.inputs[0]); nt.links.new(sep.outputs[2], uv.inputs[1])
    tex = node(nt, "ShaderNodeTexImage"); tex.image = bpy.data.images.load(f"{HERE}/fox_eye.png"); tex.extension = "EXTEND"
    nt.links.new(uv.outputs[0], tex.inputs[0])
    em = node(nt, "ShaderNodeEmission"); nt.links.new(tex.outputs[0], em.inputs[0])
    nt.links.new(em.outputs[0], out.inputs[0])
    return m

TOON, OUTLINE, FLAME, EYE = toon_mat("toon"), outline_mat(), emit_mat("flame", 1.25), eye_mat()

# ---------- helpers ----------
def paint(o, fn):
    me = o.data
    ca = me.color_attributes.new("Col", "FLOAT_COLOR", "POINT")
    for v in me.vertices:
        c = fn(v.co, v.normal); ca.data[v.index].color = (*c, 1)

def finish(o, outline=0.02, mat=None):
    o.data.materials.append(mat or TOON)
    for p in o.data.polygons: p.use_smooth = True
    if outline:
        o.data.materials.append(OUTLINE)
        sm = o.modifiers.new("hull", "SOLIDIFY"); sm.thickness = outline; sm.offset = 1
        sm.use_flip_normals = True; sm.material_offset = 1; sm.use_rim = False
    return o

GROW = 1.32
def meta(name, elems, res=0.025):
    mb = bpy.data.metaballs.new(name); mb.resolution = mb.render_resolution = res; mb.threshold = 0.6
    o = bpy.data.objects.new(name, mb); S.collection.objects.link(o)
    for kind, co, r, size, rot in elems:
        e = mb.elements.new(type=kind); e.co = co; e.radius = r * GROW
        if size: e.size_x, e.size_y, e.size_z = size
        if rot: e.rotation = rot
    bpy.context.view_layer.update()
    dg = bpy.context.evaluated_depsgraph_get()
    me = bpy.data.meshes.new_from_object(o.evaluated_get(dg))
    bpy.data.objects.remove(o); bpy.data.metaballs.remove(mb)
    m = bpy.data.objects.new(name, me); S.collection.objects.link(m)
    return m

def ball(co, r): return ("BALL", co, r, None, None)
def ell(co, r, size): return ("ELLIPSOID", co, r, size, None)

def smooth(x, a, b):
    t = max(0.0, min(1.0, (x - a) / (b - a))); return t * t * (3 - 2 * t)

def lerp(a, b, t): return tuple(a[i] + (b[i] - a[i]) * t for i in range(3))

def surface(o, origin, direction):
    ok, loc, n, _ = o.ray_cast(Vector(origin), Vector(direction).normalized())
    return (loc, n) if ok else (None, None)

def chain(name, pts, radii, res=0.025):
    return meta(name, [ball(p, r) for p, r in zip(pts, radii)], res)

def bez(p0, p1, p2, p3, n):
    out = []
    for i in range(n):
        t = i / (n - 1); u = 1 - t
        out.append(tuple(u ** 3 * p0[k] + 3 * u * u * t * p1[k] + 3 * u * t * t * p2[k] + t ** 3 * p3[k] for k in range(3)))
    return out

parts = []

# ---------- body ----------
body = meta("Body", [
    ell((0, 0.06, 0.70), 0.62, (0.82, 0.78, 1.0)),
    ball((0, -0.20, 0.88), 0.36),
    ell((-0.34, 0.16, 0.36), 0.42, (0.78, 1.0, 0.72)), ell((0.34, 0.16, 0.36), 0.42, (0.78, 1.0, 0.72)),
    ("CAPSULE", (-0.19, -0.27, 0.34), 0.15, (0.22, 1, 1), Quaternion((0, 1, 0), math.radians(90))),
    ("CAPSULE", (0.19, -0.27, 0.34), 0.15, (0.22, 1, 1), Quaternion((0, 1, 0), math.radians(90))),
    ell((-0.19, -0.36, 0.09), 0.17, (1.0, 1.25, 0.62)), ell((0.19, -0.36, 0.09), 0.17, (1.0, 1.25, 0.62)),
    ell((-0.44, -0.08, 0.08), 0.17, (0.9, 1.5, 0.55)), ell((0.44, -0.08, 0.08), 0.17, (0.9, 1.5, 0.55)),
])
def body_col(co, n):
    if co.z < 0.2 and co.y < -0.12: return BROWN                         # front socks
    if co.z < 0.13: return BROWN                                          # back feet
    if co.y < -0.05 and (co.x / 0.27) ** 2 + ((co.z - 0.78) / 0.36) ** 2 < 1: return CREAM
    return ORANGE
paint(body, body_col); parts.append(finish(body))

# ---------- head ----------
HC = Vector((0, -0.06, 1.62))
head = meta("Head", [
    ell(tuple(HC), 0.66, (1.06, 0.94, 0.88)),
    ell((0, -0.50, 1.40), 0.22, (1.15, 1.0, 0.72)),
    ell((-0.40, -0.22, 1.42), 0.30, (1.0, 0.85, 0.75)), ell((0.40, -0.22, 1.42), 0.30, (1.0, 0.85, 0.75)),
] + [ball((s * (0.50 + 0.07 * i * math.cos(a)), -0.20, 1.40 + 0.07 * i * math.sin(a)), 0.11 * (1 - i / 5) + 0.02)
     for s in (-1, 1) for a in (math.radians(-10), math.radians(-40), math.radians(18)) for i in range(5)])
CHEEKS = [Vector((-0.38, -0.5, 1.40)), Vector((0.38, -0.5, 1.40))]
def head_col(co, n):
    c = ORANGE
    edge = 1.33 + 0.30 * smooth(abs(co.x), 0.06, 0.46)
    if co.y < 0.12 and co.z < edge: c = CREAM
    for ch in CHEEKS:
        d = (Vector((co.x, min(co.y, -0.3), co.z)) - ch).length
        if co.y < -0.1: c = lerp(c, PINK, 0.75 * (1 - smooth(d, 0.05, 0.13)))
    return c
paint(head, head_col); parts.append(finish(head))

# ---------- tuft cones (cheek fluff, chest fluff) ----------
def tuft(base, direction, length, radius, color):
    bm = bmesh.new()
    bmesh.ops.create_cone(bm, cap_ends=True, segments=10, radius1=radius, radius2=0.0, depth=length)
    me = bpy.data.meshes.new("tuft"); bm.to_mesh(me); bm.free()
    o = bpy.data.objects.new("tuft", me); S.collection.objects.link(o)
    d = Vector(direction).normalized()
    o.matrix_world = Matrix.Translation(Vector(base) + d * length * 0.5) @ d.to_track_quat("Z", "Y").to_matrix().to_4x4()
    sub = o.modifiers.new("s", "SUBSURF"); sub.levels = 1
    paint(o, lambda co, n: color)
    return finish(o, 0.012)

# ---------- ears ----------
def ear(side):
    bm = bmesh.new()
    rings = [(0.0, 0.24, 0.10), (0.22, 0.20, 0.085), (0.42, 0.12, 0.06), (0.58, 0.04, 0.03)]
    vs = []
    for (z, rx, ry) in rings:
        vs.append([bm.verts.new((rx * math.cos(a), ry * math.sin(a) + 0.04 * (z / 0.6) ** 2, z))
                   for a in (i * 2 * math.pi / 16 for i in range(16))])
    tip = bm.verts.new((0, 0.03, 0.70))
    for r0, r1 in zip(vs, vs[1:]):
        for i in range(16): bm.faces.new((r0[i], r0[(i + 1) % 16], r1[(i + 1) % 16], r1[i]))
    for i in range(16): bm.faces.new((vs[-1][i], vs[-1][(i + 1) % 16], tip))
    bm.faces.new(list(reversed(vs[0])))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    me = bpy.data.meshes.new("ear"); bm.to_mesh(me); bm.free()
    o = bpy.data.objects.new("ear", me); S.collection.objects.link(o)
    def col(co, n):
        if co.z > 0.47: return BROWN
        inner = co.y < -0.02 and abs(co.x) < 0.17 * (1 - co.z / 0.62) and 0.04 < co.z
        return CREAM if inner else ORANGE
    sub = o.modifiers.new("s", "SUBSURF"); sub.levels = 2
    bpy.context.view_layer.update()
    o.data = bpy.data.meshes.new_from_object(o.evaluated_get(bpy.context.evaluated_depsgraph_get())); o.modifiers.clear()
    paint(o, col)
    o.matrix_world = (Matrix.Translation((side * 0.36, 0.04, 1.90)) @ Matrix.Rotation(math.radians(side * -24), 4, "Y")
                      @ Matrix.Rotation(math.radians(-6), 4, "X"))
    return finish(o, 0.014)
for s in (-1, 1): parts.append(ear(s))

# ---------- tail ----------
tp = bez((0.30, 0.42, 0.30), (0.95, 0.75, 0.40), (1.05, 0.70, 1.15), (0.78, 0.55, 1.62), 14)
tr = [0.16 + 0.27 * math.sin(math.pi * min(1, 0.15 + i / 13 * 0.95)) ** 0.8 for i in range(14)]
tail = chain("Tail", tp, tr)
paint(tail, lambda co, n: CREAM if co.z > 1.42 else ORANGE)
parts.append(finish(tail))

# ---------- flames ----------
FL = [(0.0, lin("#FFE680")), (0.22, lin("#FFC21E")), (0.62, lin("#FF8A1E")), (1.0, lin("#E8401C"))]
def flame(base, height, lean=(0, 0, 0)):
    elems = []
    for (ox, h, k) in ((0.0, 1.0, 1.0), (-0.09, 0.55, 0.7), (0.1, 0.62, 0.7)):
        for i in range(14):
            t = i / 13 * 0.9
            r = height * 0.2 * k * (1 - t) ** 0.75 + 0.012
            curve = math.sin(t * math.pi * 1.2) * 0.06 * height
            elems.append(ball((base[0] + ox * height * (1 + t) + lean[0] * t * height + curve,
                               base[1] + lean[1] * t * height,
                               base[2] + t * h * height), r))
    o = meta("Flame", elems, 0.012)
    def col(co, n):
        t = max(0, min(1, (co.z - base[2]) / height))
        for (a, ca), (b, cb) in zip(FL, FL[1:]):
            if t <= b: return lerp(ca, cb, (t - a) / (b - a))
        return FL[-1][1]
    paint(o, col)
    return finish(o, 0.0, FLAME)
parts.append(flame((0.76, 0.52, 1.64), 0.72, (0.12, 0, 0)))
parts.append(flame((0.0, -0.30, 2.08), 0.40, (-0.05, 0, 0)))

# ---------- face: eyes, nose, mouth ----------
EYE_SIZE = (0.125, 0.05, 0.158)
def eye(side):
    d = Vector((side * 0.30, -1.0, -0.06)).normalized()
    loc, n = surface(head, HC + d * 2, -d)
    bpy.ops.mesh.primitive_uv_sphere_add(segments=40, ring_count=24)
    o = bpy.context.active_object; o.name = "eye"
    o.matrix_world = Matrix.Translation(loc - n * 0.018) @ n.to_track_quat("-Y", "Z").to_matrix().to_4x4() @ Matrix.Diagonal((*EYE_SIZE, 1))
    return finish(o, 0.0, EYE)
for s in (-1, 1): parts.append(eye(s))

loc, n = surface(head, (0, -2, 1.42), (0, 1, 0))
bpy.ops.mesh.primitive_uv_sphere_add(segments=24, ring_count=12, location=loc + n * 0.01)
nose = bpy.context.active_object; nose.scale = (0.062, 0.04, 0.042); bpy.ops.object.transform_apply(scale=True)
paint(nose, lambda co, nn: lin("#2A120C")); parts.append(finish(nose, 0.0))

def stroke(points2d, z0, width=0.0085):
    pts = []
    for (x, dz) in points2d:
        l, nn = surface(head, (x, -2, z0 + dz), (0, 1, 0))
        pts.append(l + nn * 0.006)
    cu = bpy.data.curves.new("mouth", "CURVE"); cu.dimensions = "3D"; cu.bevel_depth = width; cu.bevel_resolution = 3
    sp = cu.splines.new("POLY"); sp.points.add(len(pts) - 1)
    for p, v in zip(sp.points, pts): p.co = (*v, 1)
    sp.use_endpoint_u = True
    o = bpy.data.objects.new("mouth", cu); S.collection.objects.link(o)
    m = bpy.data.materials.new("ink"); m.use_nodes = True; nt = m.node_tree; nt.nodes.clear()
    em = node(nt, "ShaderNodeEmission"); em.inputs[0].default_value = LINE + (1,)
    nt.links.new(em.outputs[0], node(nt, "ShaderNodeOutputMaterial").inputs[0]); cu.materials.append(m)
    return o
parts.append(stroke([(0, -0.035), (0, -0.065)], 1.42))
parts.append(stroke([(-0.085, -0.055), (-0.06, -0.078), (-0.03, -0.082), (0, -0.065), (0.03, -0.082), (0.06, -0.078), (0.085, -0.055)], 1.42))

# ---------- pose, camera, light, render ----------
root = bpy.data.objects.new("root", None); S.collection.objects.link(root)
for p in parts: p.parent = root
root.rotation_euler = (0, 0, math.radians(YAW))

cam = bpy.data.objects.new("cam", bpy.data.cameras.new("cam")); S.collection.objects.link(cam)
cam.data.lens = 85; S.camera = cam
target = Vector((0.08, 0, 1.12))
cam.location = Vector((0.0, -9.2, 2.9))
cam.rotation_euler = (target - cam.location).to_track_quat("-Z", "Y").to_euler()

S.render.engine = "CYCLES"; S.cycles.device = "CPU"; S.cycles.samples = SAMPLES; S.cycles.use_denoising = False
S.render.resolution_x = S.render.resolution_y = 1000
S.render.film_transparent = True
S.view_settings.view_transform = "Standard"
w = bpy.data.worlds.new("w"); S.world = w; w.use_nodes = True
w.node_tree.nodes["Background"].inputs[1].default_value = 0.0

S.use_nodes = True; nt = S.node_tree; nt.nodes.clear()
rl = nt.nodes.new("CompositorNodeRLayers"); comp = nt.nodes.new("CompositorNodeComposite")
gl = nt.nodes.new("CompositorNodeGlare"); gl.glare_type = "FOG_GLOW"
for attr, v in (("threshold", 1.0), ("size", 8), ("quality", "HIGH")):
    try: setattr(gl, attr, v)
    except Exception: pass
try: gl.inputs["Threshold"].default_value = 1.0
except Exception: pass
nt.links.new(rl.outputs["Image"], gl.inputs[0]); nt.links.new(gl.outputs[0], comp.inputs[0])

S.render.filepath = OUT
bpy.ops.render.render(write_still=True)
