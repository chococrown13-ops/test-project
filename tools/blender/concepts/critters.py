"""Concept mock-ups for 셋모아 쑥쑥: animal × element spirits (not final art; Gemini will draw the real ones).
blender -b --python critters.py -- OUTDIR STYLE   (STYLE: soft = chubby 3-D render, sticker = flat colours + outline)"""
import sys, math, bpy
argv = sys.argv[sys.argv.index("--") + 1:]
OUT, STYLE = argv[0], argv[1]

def hexc(h, a=1.0):
    h = h.lstrip("#"); c = [int(h[i:i + 2], 16) / 255 for i in (0, 2, 4)]
    return tuple(x ** 2.2 for x in c) + (a,)

MATS = {}
def mat(name, color, emit=0.0, rough=0.55, alpha=1.0):
    key = (name, STYLE)
    if key in MATS: return MATS[key]
    m = bpy.data.materials.new(name); m.use_nodes = True
    nt = m.node_tree; nt.nodes.clear()
    out = nt.nodes.new("ShaderNodeOutputMaterial")
    if STYLE == "sticker":
        e = nt.nodes.new("ShaderNodeEmission"); e.inputs["Color"].default_value = hexc(color); e.inputs["Strength"].default_value = 1.0
        nt.links.new(e.outputs[0], out.inputs[0])
    else:
        b = nt.nodes.new("ShaderNodeBsdfPrincipled")
        b.inputs["Base Color"].default_value = hexc(color); b.inputs["Roughness"].default_value = rough
        b.inputs["Subsurface Weight"].default_value = 0.08 if emit == 0 else 0
        if emit: b.inputs["Emission Color"].default_value = hexc(color); b.inputs["Emission Strength"].default_value = emit
        if alpha < 1: b.inputs["Transmission Weight"].default_value = 0.85; b.inputs["Roughness"].default_value = 0.05
        nt.links.new(b.outputs[0], out.inputs[0])
    MATS[key] = m
    return m

def put(o, m):
    o.data.materials.append(m)
    for p in o.data.polygons: p.use_smooth = True
    return o

def sphere(loc, scale, m, seg=40):
    bpy.ops.mesh.primitive_uv_sphere_add(segments=seg, ring_count=seg // 2, location=loc)
    o = bpy.context.active_object; o.scale = scale
    return put(o, m)

def cone(loc, r1, r2, depth, m, rot=(0, 0, 0), verts=24):
    bpy.ops.mesh.primitive_cone_add(vertices=verts, radius1=r1, radius2=r2, depth=depth, location=loc, rotation=rot)
    return put(bpy.context.active_object, m)

def face(x, eye="#2a1e1a", cheek="#ff9fb0", y=-0.7, z=1.72, spread=0.26):
    dark, white, pink = mat("eye", eye, rough=0.2), mat("shine", "#ffffff", emit=0.4, rough=0.1), mat("cheek", cheek)
    for s in (-1, 1):
        sphere((x + s * spread, y, z), (0.11, 0.06, 0.14), dark)
        sphere((x + s * spread - 0.03, y - 0.06, z + 0.05), (0.035, 0.02, 0.035), white, 16)
        sphere((x + s * 0.42, y + 0.06, z - 0.18), (0.11, 0.04, 0.07), pink, 16)
    sphere((x, y - 0.02, z - 0.12), (0.05, 0.035, 0.035), dark, 16)  # nose

def body(x, fur, belly, head_r=0.72):
    sphere((x, 0, 0.78), (0.72, 0.66, 0.74), mat("fur" + fur, fur))
    sphere((x, -0.42, 0.72), (0.46, 0.25, 0.5), mat("belly" + belly, belly))
    sphere((x, 0, 1.72), (head_r, head_r * 0.92, head_r * 0.9), mat("fur" + fur, fur))
    for s in (-1, 1): sphere((x + s * 0.34, -0.22, 0.12), (0.24, 0.3, 0.14), mat("fur" + fur, fur), 24)  # feet

def fox(x):  # 불꽃 여우 — 마법사
    fur, belly = "#f2722a", "#fff1df"
    body(x, fur, belly); face(x)
    for s in (-1, 1):
        cone((x + s * 0.42, 0.05, 2.38), 0.24, 0.02, 0.6, mat("fur" + fur, fur), rot=(0, s * -0.35, 0))
        cone((x + s * 0.48, 0.05, 2.55), 0.1, 0.0, 0.25, mat("tip", "#4a2c1e"), rot=(0, s * -0.35, 0))
    sphere((x + 0.85, 0.15, 1.0), (0.36, 0.36, 0.7), mat("fur" + fur, fur))          # tail
    sphere((x + 1.0, 0.15, 1.75), (0.34, 0.34, 0.4), mat("flame2", "#ff4a12", emit=3))  # tail ends in fire
    cone((x + 1.05, 0.15, 2.25), 0.34, 0.0, 0.85, mat("flame", "#ffb000", emit=4), rot=(0, 0.2, 0))
    cone((x - 0.02, -0.15, 2.7), 0.16, 0.0, 0.42, mat("flame", "#ffb000", emit=4))     # little flame on head

def otter(x):  # 물방울 수달 — 서포터
    fur, belly = "#7a5a44", "#f3e3d0"
    body(x, fur, belly, 0.7); face(x, z=1.7)
    for s in (-1, 1): sphere((x + s * 0.5, 0.05, 2.2), (0.15, 0.1, 0.13), mat("fur" + fur, fur), 20)
    sphere((x, -0.66, 1.56), (0.22, 0.1, 0.12), mat("muzzle", "#f3e3d0"), 24)
    sphere((x, -0.15, 2.95), (0.42, 0.42, 0.42), mat("bubble", "#4fc3ff", alpha=0.3, emit=0.4))  # water bubble
    sphere((x, -0.15, 2.95), (0.16, 0.16, 0.16), mat("drop", "#2f9be8", emit=1.5))
    for s in (-1, 1): sphere((x + s * 0.55, -0.35, 1.05), (0.15, 0.15, 0.22), mat("fur" + fur, fur), 20)  # paws up

def hedgehog(x):  # 새싹 고슴도치 — 수호자
    fur, belly = "#c79a6a", "#fff4e2"
    body(x, fur, belly); face(x)
    leaf = mat("leaf", "#4caf50"); leaf2 = mat("leaf2", "#7ccf5a")
    for i in range(11):  # leafy spines fanning round the head and back
        a = math.radians(-100 + i * 20)
        cone((x + math.sin(a) * 0.72, 0.25, 1.7 + math.cos(a) * 0.62), 0.2, 0.0, 0.7, leaf if i % 2 else leaf2,
             rot=(math.radians(-25), a, 0))
    cone((x, 0.0, 2.5), 0.04, 0.03, 0.3, mat("stem", "#3f8f3a"))                     # sprout
    for s in (-1, 1): sphere((x + s * 0.17, 0, 2.68), (0.2, 0.07, 0.1), leaf2, 20)
    sphere((x - 0.72, -0.45, 0.95), (0.14, 0.5, 0.6), mat("shield", "#5cb85c"))        # leaf shield

def squirrel(x):  # 번개 다람쥐 — 사수
    fur, belly = "#f5b80f", "#fff6d8"
    body(x, fur, belly, 0.7); face(x, z=1.7)
    for s in (-1, 1): cone((x + s * 0.36, 0.0, 2.32), 0.16, 0.03, 0.45, mat("fur" + fur, fur), rot=(0, s * -0.25, 0))
    sphere((x + 0.85, 0.25, 1.4), (0.4, 0.34, 0.95), mat("tail", "#e09a12"))           # big tail
    bolt = mat("bolt", "#ffd21a", emit=3)
    for (dx, dz, r) in ((0, 0, 0.6), (0.26, -0.45, -0.6), (0.06, -0.9, 0.6)):          # zig-zag bolt above the tail
        bpy.ops.mesh.primitive_cube_add(size=1, location=(x + 1.05 + dx, 0.0, 3.05 + dz), rotation=(0, r, 0))
        o = bpy.context.active_object; o.scale = (0.13, 0.1, 0.36); put(o, bolt)
    sphere((x - 0.62, -0.32, 1.05), (0.1, 0.1, 0.1), mat("acorn", "#7b4a26"), 20)       # acorn ammo

def scene():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    s = bpy.context.scene
    s.render.engine = "CYCLES"; s.cycles.device = "CPU"; s.cycles.samples = 48 if STYLE == "soft" else 8
    s.cycles.use_denoising = False
    s.render.resolution_x = s.render.resolution_y = 640
    s.render.film_transparent = True
    w = bpy.data.worlds.new("w"); s.world = w; w.use_nodes = True
    w.node_tree.nodes["Background"].inputs[0].default_value = (1, 1, 1, 1)
    w.node_tree.nodes["Background"].inputs[1].default_value = 0.3 if STYLE == "soft" else 0
    if STYLE == "soft":
        bpy.ops.object.light_add(type="AREA", location=(-3, -4, 5)); L = bpy.context.active_object
        L.data.energy = 1400; L.data.size = 4; L.rotation_euler = (math.radians(45), 0, math.radians(-35))
        bpy.ops.object.light_add(type="AREA", location=(4, -2, 2)); L = bpy.context.active_object
        L.data.energy = 250; L.data.size = 4; L.rotation_euler = (math.radians(70), 0, math.radians(60))
    else:
        s.render.use_freestyle = True
        fs = s.view_layers[0].freestyle_settings
        ls = fs.linesets[0] if len(fs.linesets) else fs.linesets.new("outline")
        if ls.linestyle is None: ls.linestyle = bpy.data.linestyles.new("ink")
        ls.select_by_visibility = True; ls.select_silhouette = True; ls.select_border = True; ls.select_crease = False
        ls.linestyle.thickness = 6; ls.linestyle.color = (0.1, 0.07, 0.06)
    return s

def shoot(name, build):
    MATS.clear(); s = scene(); build(0)
    bpy.ops.object.camera_add(location=(-3.3, -5.4, 2.6), rotation=(math.radians(82), 0, math.radians(-31)))
    c = bpy.context.active_object; c.data.lens = 46; s.camera = c
    s.render.filepath = f"{OUT}/{name}-{STYLE}.png"
    bpy.ops.render.render(write_still=True)

for n, f in (("fox", fox), ("otter", otter), ("hedgehog", hedgehog), ("squirrel", squirrel)):
    shoot(n, f)
