"""Renders game models (.bytes from models/*.py) side by side, with their baked colours:
blender -b --python preview_bank.py -- out.png name1 [name2 ...]   (tint with name:#rrggbb)"""
import sys, os, math, struct, bpy
a = sys.argv[sys.argv.index("--") + 1:]
out, names = a[0], a[1:]
bank = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..", "unity", "NaeDosi", "Assets", "Resources", "Models")
bpy.ops.wm.read_factory_settings(use_empty=True)
s = bpy.context.scene
x = 0.0
for spec in names:
    name, _, tint = spec.partition(":")
    t = (1, 1, 1) if not tint else tuple((int(tint[i:i + 2], 16) / 255) ** 2.2 for i in (1, 3, 5))
    raw = open(os.path.join(bank, name + ".bytes"), "rb").read()
    n = struct.unpack_from("<i", raw, 4)[0]
    verts, cols = [], []
    for i in range(n):
        f = struct.unpack_from("<9f", raw, 8 + i * 36)
        verts.append((f[0], -f[2], f[1])); cols.append((f[6] * t[0], f[7] * t[1], f[8] * t[2], 1))
    me = bpy.data.meshes.new(name)
    me.from_pydata(verts, [], [(i, i + 1, i + 2) for i in range(0, n, 3)])
    ca = me.color_attributes.new("Col", "FLOAT_COLOR", "CORNER")
    for li, l in enumerate(me.loops): ca.data[li].color = cols[l.vertex_index]
    ob = bpy.data.objects.new(name, me); s.collection.objects.link(ob)
    w = max(v[0] for v in verts) - min(v[0] for v in verts)
    ob.location.x = x + w / 2; x += w + 1.0
    m = bpy.data.materials.new(name); m.use_nodes = True
    nt = m.node_tree; at = nt.nodes.new("ShaderNodeVertexColor"); at.layer_name = "Col"
    nt.links.new(at.outputs["Color"], nt.nodes["Principled BSDF"].inputs["Base Color"])
    nt.nodes["Principled BSDF"].inputs["Roughness"].default_value = 0.8
    me.materials.append(m)
s.render.engine = "CYCLES"; s.cycles.device = "CPU"; s.cycles.samples = 32
s.render.resolution_x, s.render.resolution_y = 1280, 640
w = bpy.data.worlds.new("w"); s.world = w; w.use_nodes = True; w.node_tree.nodes["Background"].inputs[0].default_value = (0.55, 0.62, 0.7, 1)
bpy.ops.object.light_add(type="SUN", rotation=(math.radians(45), math.radians(10), math.radians(35))); bpy.context.active_object.data.energy = 3
bpy.ops.mesh.primitive_plane_add(size=200)
g = bpy.data.materials.new("g"); g.use_nodes = True; g.node_tree.nodes["Principled BSDF"].inputs["Base Color"].default_value = (0.3, 0.45, 0.2, 1)
bpy.context.active_object.data.materials.append(g)
mid = (x - 1) / 2
bpy.ops.object.camera_add(location=(mid, -x * 1.2, x * 0.55), rotation=(math.radians(66), 0, 0))
s.camera = bpy.context.active_object
s.camera.data.type = "ORTHO"; s.camera.data.ortho_scale = x * 1.05  # everything in frame, side by side
s.render.filepath = out
bpy.ops.render.render(write_still=True)
