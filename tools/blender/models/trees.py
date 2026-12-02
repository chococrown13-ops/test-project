"""Trees for the open land (GroundView): a broadleaf and a pine, in the default and the realistic style. Leaves are
greys (the game tints them with the season's colour), trunks keep their brown. Budgets match the old code-built trees."""
import os, sys, math, random, bpy, bmesh
sys.path.append(os.path.dirname(__file__))
from common import clear, paint, join, export_bank

TRUNK = (0.148, 0.067, 0.033)  # #6b4a33, linear

def taper(x, y, z, r0, r1, h, n, rgb, tilt=(0, 0, 0)):
    bpy.ops.mesh.primitive_cone_add(vertices=n, radius1=r0, radius2=r1, depth=h, location=(0, 0, h / 2))
    o = bpy.context.active_object
    bpy.ops.object.transform_apply(location=True)
    o.rotation_euler = tilt; o.location = (x, y, z)
    bpy.ops.object.transform_apply(location=True, rotation=True)
    return paint(o, rgb)

def lump(x, y, z, r, sub, seed, squash=0.85, jitter=0.16):
    """A crown lump: a low icosphere with its points pushed about, so no two look machine-made."""
    bpy.ops.mesh.primitive_ico_sphere_add(subdivisions=sub, radius=r, location=(x, y, z))
    o = bpy.context.active_object
    rnd = random.Random(seed)
    for v in o.data.vertices:
        k = 1 + (rnd.random() - 0.5) * 2 * jitter
        v.co = (v.co.x * k, v.co.y * k, v.co.z * k * squash)
    return paint(o, (1, 1, 1))

def leaf_light(cx, cy, top, lo=0.62):
    """Baked light for crowns: darker low and deep inside, bright on top and at the rim. Trunks are left alone."""
    def f(v, n):
        h = min(1, max(0, v.z / top))
        rim = min(1, math.hypot(v.x - cx, v.y - cy) / 2.4)
        up = 0.08 if n.z > 0.3 else 0
        return min(1.08, lo + (1 - lo) * (0.55 * h + 0.45 * rim) + up)
    return f

# ---- default style: faceted, few triangles (old: 80 broadleaf, 44 pine)
clear()
p = [taper(0, 0, 0, 0.34, 0.24, 2.7, 5, TRUNK)]
for (x, y, z, r, s) in ((0, 0, 3.9, 2.2, 1), (1.05, 0.45, 4.95, 1.55, 2), (-0.95, -0.6, 4.75, 1.45, 3)):
    p.append(lump(x, y, z, r, 1, s, 0.9, 0.12))  # subdivisions=1 is the plain 20-face icosahedron
o = join(p, "tree_round")
export_bank("tree_round", o, leaf_light(0, 0, 6.4, 0.7))

clear()
p = [taper(0, 0, 0, 0.3, 0.22, 2.0, 5, TRUNK)]
for (z, r, h) in ((1.5, 2.2, 2.4), (3.0, 1.7, 2.2), (4.4, 1.15, 2.0)):
    p.append(taper(0, 0, z, r, 0.05, h, 6, (1, 1, 1)))
o = join(p, "tree_pine")
export_bank("tree_pine", o, leaf_light(0, 0, 6.4, 0.72))

# ---- realistic: a branching trunk and a fuller crown (old: 968 broadleaf, 304 pine)
clear()
p = [taper(0, 0, 0, 0.36, 0.2, 3.6, 7, TRUNK)]
for b in range(4):
    a = b * math.pi / 2 + 0.4
    p.append(taper(0.1 * math.cos(a), 0.1 * math.sin(a), 2.5, 0.15, 0.06, 2.0, 5, TRUNK, (math.radians(38) * math.sin(a), -math.radians(38) * math.cos(a), 0)))
rnd = random.Random(5)
for i in range(7):
    a = i * 2.4 * 10 / 7; rad = 0 if i == 0 else 1.35 + 0.6 * rnd.random()
    z = 5.2 if i == 0 else 4.1 + rnd.random() * 2.2
    p.append(lump(rad * math.cos(a), rad * math.sin(a), z, 2.2 if i == 0 else 1.25 + 0.45 * rnd.random(), 2, 20 + i, 0.86, 0.2))
o = join(p, "tree_round_real")
export_bank("tree_round_real", o, leaf_light(0, 0, 8.2, 0.55))

clear()
p = [taper(0, 0, 0, 0.3, 0.12, 6.8, 6, TRUNK)]
for i in range(7):
    z = 1.3 + i * 0.78; r = 2.3 - i * 0.29
    bpy.ops.mesh.primitive_cone_add(vertices=14, radius1=r, radius2=0.2, depth=1.25, location=(0, 0, z + 0.62))
    t = bpy.context.active_object
    for v in t.data.vertices:  # a ragged, drooping skirt: every other point of the rim pulled in and down
        if v.co.z < 0 and math.hypot(v.co.x, v.co.y) > 0.3:
            ang = math.atan2(v.co.y, v.co.x); k = int(round((ang + math.pi) / (2 * math.pi / 14))) % 2
            if k: v.co.x *= 0.78; v.co.y *= 0.78; v.co.z += 0.18
            else: v.co.z -= 0.12
    p.append(paint(t, (1, 1, 1)))
p.append(taper(0, 0, 6.6, 0.45, 0.0, 0.9, 7, (1, 1, 1)))
o = join(p, "tree_pine_real")
export_bank("tree_pine_real", o, leaf_light(0, 0, 7.5, 0.58))
