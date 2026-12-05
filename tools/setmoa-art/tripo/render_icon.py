# Renders a Tripo model (GLB or FBX) as a game UI icon: transparent background, three-quarter view,
# soft studio light. Usage:
#   blender -b -P render_icon.py -- in.glb out.png [size] [yaw_degrees]
import bpy, sys, math
from mathutils import Vector

argv = sys.argv[sys.argv.index("--") + 1:]
src, out = argv[0], argv[1]
size = int(argv[2]) if len(argv) > 2 else 512
yaw = float(argv[3]) if len(argv) > 3 else 25.0
elev = float(argv[4]) if len(argv) > 4 else 18.8   # camera height angle, degrees

bpy.ops.wm.read_factory_settings(use_empty=True)
if src.lower().endswith(".fbx"):
    bpy.ops.import_scene.fbx(filepath=src)
else:
    bpy.ops.import_scene.gltf(filepath=src)

bpy.context.view_layer.update()
meshes = [o for o in bpy.context.scene.objects if o.type == "MESH"]
lo = Vector((1e9, 1e9, 1e9)); hi = Vector((-1e9, -1e9, -1e9))
for o in meshes:
    for c in o.bound_box:
        w = o.matrix_world @ Vector(c)
        lo = Vector(map(min, lo, w)); hi = Vector(map(max, hi, w))
center = (lo + hi) / 2
radius = max((hi - lo).length / 2, 1e-4)

root = bpy.data.objects.new("root", None); bpy.context.scene.collection.objects.link(root)
for o in bpy.context.scene.objects:
    if o.parent is None and o is not root: o.parent = root
root.location = -center / radius
root.scale = (1 / radius,) * 3
root.rotation_euler = (0, 0, math.radians(yaw))
# Recentre after the scale so the model sits in the middle of the frame.
bpy.context.view_layer.update()
lo = Vector((1e9, 1e9, 1e9)); hi = Vector((-1e9, -1e9, -1e9))
for o in meshes:
    for c in o.bound_box:
        w = o.matrix_world @ Vector(c)
        lo = Vector(map(min, lo, w)); hi = Vector(map(max, hi, w))
root.location -= (lo + hi) / 2

scene = bpy.context.scene
scene.render.engine = "CYCLES"
scene.cycles.device = "CPU"
scene.cycles.samples = 96
scene.cycles.use_denoising = True
scene.render.film_transparent = True
scene.render.resolution_x = scene.render.resolution_y = size * 2
scene.view_settings.view_transform = "Standard"
scene.view_settings.look = "None"

world = bpy.data.worlds.new("w"); scene.world = world
world.use_nodes = True
world.node_tree.nodes["Background"].inputs[0].default_value = (1.0, 0.97, 0.92, 1)
world.node_tree.nodes["Background"].inputs[1].default_value = 0.35

def light(name, loc, energy, size_, color=(1, 1, 1)):
    d = bpy.data.lights.new(name, "AREA"); d.energy = energy; d.size = size_; d.color = color
    o = bpy.data.objects.new(name, d); o.location = loc
    scene.collection.objects.link(o)
    o.rotation_euler = (Vector((0, 0, 0)) - Vector(loc)).to_track_quat("-Z", "Y").to_euler()

light("key", (2.5, -3.0, 3.5), 420, 3.0, (1.0, 0.95, 0.88))
light("fill", (-3.5, -2.0, 1.5), 160, 4.0, (0.85, 0.9, 1.0))
light("rim", (0.0, 3.5, 2.5), 320, 2.0)

cam_d = bpy.data.cameras.new("cam"); cam_d.lens = 85
cam = bpy.data.objects.new("cam", cam_d); scene.collection.objects.link(cam)
cam.location = (0, -5.9 * math.cos(math.radians(elev)), 5.9 * math.sin(math.radians(elev)))
cam.rotation_euler = (Vector((0, 0, 0)) - cam.location).to_track_quat("-Z", "Y").to_euler()
scene.camera = cam   # 85 mm at ~6.7 units frames the unit-radius model with a little margin

scene.render.filepath = out
bpy.ops.render.render(write_still=True)

# Crop to the model (with a small margin) and scale to the final square size.
import numpy as np
img = bpy.data.images.load(out)
W, H = img.size
px = np.array(img.pixels[:], dtype=np.float32).reshape(H, W, 4)
ys, xs = np.nonzero(px[:, :, 3] > 0.02)
if len(xs):
    cx, cy = (xs.min() + xs.max()) / 2, (ys.min() + ys.max()) / 2
    half = max(xs.max() - xs.min(), ys.max() - ys.min()) / 2 * 1.08 + 2
    x0, y0 = int(round(cx - half)), int(round(cy - half)); n = int(round(half * 2))
    canvas = np.zeros((n, n, 4), dtype=np.float32)
    sx0, sy0 = max(0, x0), max(0, y0); sx1, sy1 = min(W, x0 + n), min(H, y0 + n)
    canvas[sy0 - y0:sy1 - y0, sx0 - x0:sx1 - x0] = px[sy0:sy1, sx0:sx1]
    # box-filter down to the target size
    idx = (np.arange(size + 1) * n / size).astype(int)
    out_px = np.zeros((size, size, 4), dtype=np.float32)
    for j in range(size):
        rows = canvas[idx[j]:max(idx[j] + 1, idx[j + 1])]
        for i in range(size):
            out_px[j, i] = rows[:, idx[i]:max(idx[i] + 1, idx[i + 1])].reshape(-1, 4).mean(0)
    res = bpy.data.images.new("icon", size, size, alpha=True)
    res.pixels = out_px.ravel()
    res.filepath_raw = out; res.file_format = "PNG"; res.save()
