"""마왕 — 방법 B: Blender 3D 모델 → 작게 렌더 → 픽셀로 바꿈.
blender -b -P blender_model.py -- <outdir>
렌더를 두 번 한다: (1) 재질 색만(빛 없음) (2) 하얀 재질에 빛만. 합치기는 pixelize.py가 한다."""
import bpy, sys, math
from mathutils import Vector, Euler

out = sys.argv[sys.argv.index('--') + 1]
bpy.ops.wm.read_factory_settings(use_empty=True)
sc = bpy.context.scene
W, H = 44, 52

MID = {  # 재질의 가운데 색 (pixelize.py의 램프와 같은 이름)
    'hair': (0xc9, 0xc6, 0xdc), 'skin': (0xf2, 0xc4, 0xae), 'cloak': (0x2a, 0x24, 0x36), 'lining': (0xa8, 0x23, 0x37),
    'horn': (0x3a, 0x31, 0x42), 'boot': (0x3d, 0x2c, 0x27), 'gold': (0xe0, 0xa9, 0x3a), 'staff': (0x6a, 0x45, 0x27),
    'gem': (0x9b, 0x55, 0xe0), 'eye': (0xe0, 0x32, 0x3f),
}
def lin(c): return tuple(((v / 255) ** 2.2) for v in c) + (1,)

mats_flat, mats_lit = {}, {}
for k, c in MID.items():
    m = bpy.data.materials.new('flat_' + k); m.use_nodes = True
    nt = m.node_tree; nt.nodes.clear()
    em = nt.nodes.new('ShaderNodeEmission'); em.inputs[0].default_value = lin(c)
    o = nt.nodes.new('ShaderNodeOutputMaterial'); nt.links.new(em.outputs[0], o.inputs[0])
    mats_flat[k] = m
lit = bpy.data.materials.new('lit'); lit.use_nodes = True
lit.node_tree.nodes['Principled BSDF'].inputs['Base Color'].default_value = (0.8, 0.8, 0.8, 1)
lit.node_tree.nodes['Principled BSDF'].inputs['Roughness'].default_value = 1.0

parts = []   # (object, material key)
root = bpy.data.objects.new('root', None); sc.collection.objects.link(root)

def add(obj, key):
    obj.parent = root
    obj.data.materials.append(mats_flat[key]); parts.append((obj, key))
    bpy.ops.object.shade_smooth()
    return obj

def sphere(loc, r, key, scale=(1, 1, 1)):
    bpy.ops.mesh.primitive_uv_sphere_add(radius=r, location=loc, segments=24, ring_count=16)
    o = bpy.context.object; o.scale = scale; return add(o, key)

def cone(loc, r1, r2, depth, key, rot=(0, 0, 0), verts=24):
    bpy.ops.mesh.primitive_cone_add(radius1=r1, radius2=r2, depth=depth, location=loc, rotation=rot, vertices=verts)
    return add(bpy.context.object, key)

def cyl(loc, r, depth, key, rot=(0, 0, 0)):
    bpy.ops.mesh.primitive_cylinder_add(radius=r, depth=depth, location=loc, rotation=rot, vertices=12)
    return add(bpy.context.object, key)

# 몸: 망토(넓어지는 원뿔), 앞섶 안감, 깃
cloak = cone((0, 0, 0.78), 0.78, 0.34, 1.12, 'cloak')
lining = cone((0, 0, 0.78), 0.8, 0.35, 1.1, 'lining'); lining.scale = (0.3, 1.04, 1)   # 앞으로 살짝 튀어나온 좁은 띠
for s in (-1, 1):
    c = cone((0.3 * s, -0.05, 1.42), 0.16, 0.02, 0.42, 'lining', rot=(0, math.radians(-25 * s), 0)); c.scale = (1, 0.4, 1)
clasp = sphere((0, -0.36, 1.33), 0.07, 'gold', (1.4, 0.6, 0.8))
# 다리
legs = [cyl((0.16 * s, 0, 0.17), 0.1, 0.34, 'boot') for s in (-1, 1)]
# 머리: 뒷머리, 얼굴, 앞머리 갈래, 옆머리
hair = sphere((0, 0.05, 1.86), 0.62, 'hair', (1.05, 1, 0.95))
face = sphere((0, -0.16, 1.74), 0.5, 'skin', (1, 0.9, 0.9))
for i, x in enumerate((-0.36, -0.12, 0.12, 0.36)):
    cone((x, -0.5, 1.95), 0.16, 0.0, 0.42, 'hair', rot=(math.radians(-160), 0, 0))
for s in (-1, 1):
    cone((0.52 * s, -0.25, 1.65), 0.14, 0.0, 0.55, 'hair', rot=(math.radians(180), math.radians(-12 * s), 0))
# 눈과 볼
for s in (-1, 1):
    sphere((0.17 * s, -0.6, 1.7), 0.1, 'eye', (0.9, 0.45, 1.5))
# 뿔: 옆으로 뻗고 위로 말림 (원뿔 둘을 이어 붙임)
for s in (-1, 1):
    cone((0.52 * s, 0, 2.3), 0.09, 0.06, 0.32, 'horn', rot=(0, math.radians(70 * s), 0))
    cone((0.7 * s, 0, 2.5), 0.07, 0.0, 0.3, 'horn', rot=(0, math.radians(-15 * s), 0))
# 손, 지팡이, 보석
hand = sphere((0.62, -0.32, 0.95), 0.08, 'skin')
staff = cyl((0.7, -0.3, 0.75), 0.035, 1.5, 'staff')
gem = sphere((0.7, -0.3, 1.58), 0.12, 'gem')

root.rotation_euler = (0, 0, math.radians(35))    # 오른쪽(적 쪽)을 보는 3/4

cam_d = bpy.data.cameras.new('cam'); cam_d.type = 'ORTHO'; cam_d.ortho_scale = 2.95
cam = bpy.data.objects.new('cam', cam_d); sc.collection.objects.link(cam); sc.camera = cam
cam.location = (0, -10, 1.32 + 10 * math.tan(math.radians(8))); cam.rotation_euler = (math.radians(82), 0, 0)
sun_d = bpy.data.lights.new('sun', 'SUN'); sun_d.energy = 4; sun_d.angle = 0.02
sun = bpy.data.objects.new('sun', sun_d); sc.collection.objects.link(sun)
sun.rotation_euler = Euler((math.radians(50), math.radians(-35), math.radians(-30)))

sc.render.engine = 'CYCLES'; sc.cycles.device = 'CPU'; sc.cycles.samples = 16
sc.render.resolution_x, sc.render.resolution_y = W * 4, H * 4      # 4배로 렌더, 줄일 때 가운데 값을 씀
sc.render.film_transparent = True; sc.render.filter_size = 0.01
sc.view_settings.view_transform = 'Standard'
world = bpy.data.worlds.new('w'); sc.world = world; world.use_nodes = True
world.node_tree.nodes['Background'].inputs[1].default_value = 0.35   # 어두운 곳이 완전히 검지 않게

POSES = {  # 이름: (몸 위아래, 걸음(다리 앞뒤), 망토 흔들림)
    'idle0': (0, 0, 0), 'idle1': (-0.03, 0, 0),
    'walk0': (0, 1, 1), 'walk1': (-0.04, 0, 0), 'walk2': (0, -1, -1), 'walk3': (-0.04, 0, 0),
}
base = {o.name: o.location.copy() for o, _ in parts}
for name, (bob, step, sway) in POSES.items():
    for o, k in parts:
        o.location = base[o.name].copy()
        if o not in legs: o.location.z += bob
    legs[0].location.y = base[legs[0].name].y - 0.12 * step; legs[1].location.y = base[legs[1].name].y + 0.12 * step
    cloak.rotation_euler = (math.radians(4 * sway), 0, 0)
    for mode in ('albedo', 'light'):
        for o, k in parts:
            o.data.materials[0] = mats_flat[k] if mode == 'albedo' else lit
        sc.render.filepath = f'{out}/b_{name}_{mode}.png'
        bpy.ops.render.render(write_still=True)
