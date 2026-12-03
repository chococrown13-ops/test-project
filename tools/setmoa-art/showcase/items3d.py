"""Game item props in Blender (things 3-D does well): a treasure chest, a potion, a crystal cluster.
blender -b --python items3d.py -- OUT.png"""
import sys, math, bpy
from mathutils import Vector
OUT = sys.argv[sys.argv.index("--") + 1]
bpy.ops.wm.read_factory_settings(use_empty=True)
S = bpy.context.scene

def lin(h): h = h.lstrip("#"); return tuple((int(h[i:i + 2], 16) / 255) ** 2.2 for i in (0, 2, 4)) + (1,)
def mat(name, color, rough=0.45, metal=0.0, emit=0.0, trans=0.0, coat=0.3):
    m = bpy.data.materials.new(name); m.use_nodes = True; b = m.node_tree.nodes["Principled BSDF"]
    b.inputs["Base Color"].default_value = lin(color); b.inputs["Roughness"].default_value = rough; b.inputs["Metallic"].default_value = metal
    b.inputs["Coat Weight"].default_value = coat
    if emit: b.inputs["Emission Color"].default_value = lin(color); b.inputs["Emission Strength"].default_value = emit
    if trans: b.inputs["Transmission Weight"].default_value = trans; b.inputs["IOR"].default_value = 1.45
    return m
def smooth(o, bevel=0.0, sub=0):
    for p in o.data.polygons: p.use_smooth = True
    if bevel: m = o.modifiers.new("b", "BEVEL"); m.width = bevel; m.segments = 4; m.limit_method = "ANGLE"
    if sub: m = o.modifiers.new("s", "SUBSURF"); m.levels = m.render_levels = sub
    return o
def cube(loc, size, m, bevel=0.04):
    bpy.ops.mesh.primitive_cube_add(location=loc); o = bpy.context.active_object; o.scale = size; bpy.ops.object.transform_apply(scale=True)
    o.data.materials.append(m); return smooth(o, bevel)

wood, wood2, gold = mat("wood", "#9A5A25", 0.6), mat("wood2", "#B8732E", 0.55), mat("gold", "#F5C542", 0.25, 1.0)
# ---- chest
X = -2.4
cube((X, 0, 0.45), (0.9, 0.6, 0.45), wood)
bpy.ops.mesh.primitive_cylinder_add(vertices=48, radius=0.6, depth=1.8, location=(X, 0, 0.9), rotation=(0, math.pi / 2, 0))
lid = bpy.context.active_object; lid.scale = (1, 1, 1); lid.data.materials.append(wood2); smooth(lid, 0.03)
bpy.ops.mesh.primitive_cube_add(location=(X, 0, 0.6)); cut = bpy.context.active_object; cut.scale = (1.2, 0.8, 0.3)
bo = lid.modifiers.new("cut", "BOOLEAN"); bo.object = cut; bo.operation = "DIFFERENCE"; cut.hide_render = True; cut.hide_viewport = True
for dx in (-0.55, 0.55):
    cube((X + dx, 0, 0.45), (0.09, 0.62, 0.47), gold, 0.02)
    bpy.ops.mesh.primitive_torus_add(major_radius=0.61, minor_radius=0.05, location=(X + dx, 0, 0.9), rotation=(0, math.pi / 2, 0))
    t = bpy.context.active_object; t.data.materials.append(gold); smooth(t)
cube((X, -0.62, 0.82), (0.16, 0.06, 0.2), gold, 0.03)
# coins spilling
for i, (dx, dy) in enumerate([(-0.3, -0.9), (0.1, -1.0), (0.45, -0.85), (-0.05, -1.25)]):
    bpy.ops.mesh.primitive_cylinder_add(vertices=32, radius=0.16, depth=0.05, location=(X + dx, dy, 0.03 + 0.03 * (i % 2)), rotation=(0.15 * i, 0.2, 0))
    c = bpy.context.active_object; c.data.materials.append(gold); smooth(c, 0.01)

# ---- potion
X = 0.0
glass = mat("glass", "#E8F6FF", 0.05, trans=1.0, coat=0.0)
bpy.ops.mesh.primitive_uv_sphere_add(segments=48, ring_count=24, radius=0.75, location=(X, 0, 0.75)); bot = bpy.context.active_object; bot.data.materials.append(glass); smooth(bot)
bpy.ops.mesh.primitive_cylinder_add(vertices=40, radius=0.25, depth=0.6, location=(X, 0, 1.6)); neck = bpy.context.active_object; neck.data.materials.append(glass); smooth(neck)
liquid = mat("liquid", "#FF3F8A", 0.1, emit=1.2, trans=0.4)
bpy.ops.mesh.primitive_uv_sphere_add(segments=48, ring_count=24, radius=0.66, location=(X, 0, 0.72)); lq = bpy.context.active_object; lq.data.materials.append(liquid); smooth(lq)
bpy.ops.mesh.primitive_cube_add(location=(X, 0, 1.25)); cut2 = bpy.context.active_object; cut2.scale = (1, 1, 0.45); cut2.hide_render = True; cut2.hide_viewport = True
b2 = lq.modifiers.new("cut", "BOOLEAN"); b2.object = cut2; b2.operation = "DIFFERENCE"
cork = mat("cork", "#C89A62", 0.8)
bpy.ops.mesh.primitive_cylinder_add(vertices=32, radius=0.28, depth=0.28, location=(X, 0, 2.0)); ck = bpy.context.active_object; ck.data.materials.append(cork); smooth(ck, 0.05)
for i in range(5):
    bpy.ops.mesh.primitive_uv_sphere_add(radius=0.05 + 0.02 * (i % 2), location=(X - 0.2 + 0.1 * i, -0.3, 0.5 + 0.15 * i)); bb = bpy.context.active_object; bb.data.materials.append(mat("bub", "#FFD0E4", 0.1, emit=2)); smooth(bb)

# ---- crystals
X = 2.4
cry = mat("cry", "#9C6BFF", 0.05, emit=0.6, trans=0.6)
for (dx, dy, h, rx, ry) in [(0, 0, 2.0, 0, 0), (-0.45, 0.1, 1.3, 0, -0.45), (0.45, 0.0, 1.5, 0.1, 0.4), (0.1, -0.4, 1.0, 0.4, 0.1), (-0.2, 0.45, 1.1, -0.4, -0.2)]:
    bpy.ops.mesh.primitive_cylinder_add(vertices=6, radius=0.28, depth=h, location=(X + dx, dy, h / 2), rotation=(rx, ry, 0))
    o = bpy.context.active_object
    bpy.ops.object.mode_set(mode="EDIT"); bpy.ops.mesh.select_all(action="DESELECT"); bpy.ops.object.mode_set(mode="OBJECT")
    for v in o.data.vertices:
        if v.co.z > 0: v.co.x *= 0.15; v.co.y *= 0.15; v.co.z += 0.2
    o.data.materials.append(cry)
rock = mat("rock", "#6E6A80", 0.8)
bpy.ops.mesh.primitive_ico_sphere_add(subdivisions=2, radius=0.75, location=(X, 0, 0.0)); r = bpy.context.active_object; r.scale = (1.2, 1, 0.45); r.data.materials.append(rock)

# ---- ground, lights, camera
bpy.ops.mesh.primitive_plane_add(size=40, location=(0, 0, 0)); g = bpy.context.active_object; g.data.materials.append(mat("ground", "#F2E6CF", 0.9))
g.is_shadow_catcher = True
w = bpy.data.worlds.new("w"); S.world = w; w.use_nodes = True; w.node_tree.nodes["Background"].inputs[0].default_value = lin("#FFF4E0"); w.node_tree.nodes["Background"].inputs[1].default_value = 0.6
bpy.ops.object.light_add(type="AREA", location=(-3, -5, 6)); L = bpy.context.active_object; L.data.energy = 1500; L.data.size = 5; L.rotation_euler = (math.radians(40), 0, math.radians(-30))
bpy.ops.object.light_add(type="AREA", location=(5, 2, 3)); L = bpy.context.active_object; L.data.energy = 600; L.data.size = 3; L.data.color = (0.8, 0.85, 1); L.rotation_euler = (math.radians(70), 0, math.radians(110))
cam = bpy.data.objects.new("cam", bpy.data.cameras.new("cam")); S.collection.objects.link(cam); S.camera = cam
cam.location = (0, -9.5, 4.2); t = Vector((0, 0, 0.9)); cam.rotation_euler = (t - cam.location).to_track_quat("-Z", "Y").to_euler(); cam.data.lens = 50
S.render.engine = "CYCLES"; S.cycles.device = "CPU"; S.cycles.samples = 96; S.cycles.use_denoising = True
S.render.resolution_x, S.render.resolution_y = 1200, 600; S.render.film_transparent = True
S.view_settings.view_transform = "AgX"; S.view_settings.look = "AgX - Punchy"
S.render.filepath = OUT; bpy.ops.render.render(write_still=True)
