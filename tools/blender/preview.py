"""Renders a quick look at one exported model: blender -b --python preview.py -- model.fbx out.png"""
import sys, math, bpy
a = sys.argv[sys.argv.index("--") + 1:]
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.fbx(filepath=a[0])
s = bpy.context.scene
s.render.engine = "CYCLES"  # CPU path tracer: works on a machine with no GPU
s.cycles.device = "CPU"; s.cycles.samples = 24; s.cycles.use_denoising = False
bpy.ops.object.light_add(type="SUN", rotation=(math.radians(40), math.radians(15), math.radians(30)))
bpy.context.active_object.data.energy = 2.2
bpy.ops.mesh.primitive_plane_add(size=12)
s.render.resolution_x = s.render.resolution_y = 640
w = bpy.data.worlds.new("w"); s.world = w; w.use_nodes = True; w.node_tree.nodes["Background"].inputs[0].default_value = (0.35, 0.4, 0.45, 1)
bpy.ops.object.camera_add(location=(4.2, -4.2, 3.6), rotation=(math.radians(62), 0, math.radians(45)))
s.camera = bpy.context.active_object
s.render.filepath = a[1]
bpy.ops.render.render(write_still=True)
