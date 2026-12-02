"""Rooftop props for the realistic style (BuildingView.WithRoofKit). Each is fitted to the unit footprint; the game scales
it to the size it places and tints it with the part's colour, so greys here are shading (1 = the part's own colour)."""
import os, sys, math, bpy
sys.path.append(os.path.dirname(__file__))
from common import clear, paint, join, export_bank

def box(x, y, z, sx, sy, sz, g):
    bpy.ops.mesh.primitive_cube_add(size=1, location=(x, y, z + sz / 2), scale=(sx, sy, sz))
    return paint(bpy.context.active_object, (g, g, g))

def cyl(x, y, z, r, h, g, n=12, r2=None):
    if r2 is None: bpy.ops.mesh.primitive_cylinder_add(vertices=n, radius=r, depth=h, location=(x, y, z + h / 2))
    else: bpy.ops.mesh.primitive_cone_add(vertices=n, radius1=r, radius2=r2, depth=h, location=(x, y, z + h / 2))
    return paint(bpy.context.active_object, (g, g, g))

def floor_ao(lo=0.72):
    """Darker near the roof it stands on, full colour at the top."""
    def f(v, n):
        up = 1.0 if n.z > 0.5 else 0.92
        return up * (lo + (1 - lo) * min(1, max(0, v.z / 1.2)))
    return f

def done(name, parts, shade=None):
    o = join(parts, name)
    import bmesh  # faces that look straight down are never seen on a roof: drop them
    bm = bmesh.new(); bm.from_mesh(o.data)
    bmesh.ops.delete(bm, geom=[f for f in bm.faces if f.normal.z < -0.9], context="FACES")
    bm.to_mesh(o.data); bm.free()
    export_bank(name, o, shade or floor_ao(), unit=True)

# Panel water tank (the blue FRP kind on Korean roofs): 1.8 m cube of 0.6 m panels on a steel frame, with a ladder.
clear()
p = [box(0, 0, 0.25, 1.8, 1.8, 1.45, 1.0)]
for i in (-0.3, 0.3):  # raised seams between the panels
    for s in (-1, 1):
        p.append(box(i, s * 0.905, 0.25, 0.05, 0.03, 1.45, 0.86)); p.append(box(s * 0.905, i, 0.25, 0.03, 0.05, 1.45, 0.86))
for s in (-1, 1):
    p.append(box(0, s * 0.905, 0.97, 1.8, 0.03, 0.05, 0.86)); p.append(box(s * 0.905, 0, 0.97, 0.03, 1.8, 0.05, 0.86))
p.append(box(0, 0, 1.7, 1.86, 1.86, 0.06, 1.06))           # lid
p.append(box(0.3, 0.3, 1.76, 0.5, 0.5, 0.08, 0.9))           # manhole
for x in (-0.8, 0.8):
    p.append(box(x, 0, 0, 0.12, 1.9, 0.25, 0.42))            # base frame (steel, dark)
for y in (-0.8, 0.8):
    p.append(box(0, y, 0.13, 1.9, 0.1, 0.1, 0.42))
for x in (-0.25, 0.25):
    p.append(box(x, -0.98, 0, 0.04, 0.04, 1.9, 0.5))         # ladder rails
for z in (0.45, 0.95, 1.45):
    p.append(box(0, -0.98, z, 0.5, 0.04, 0.04, 0.5))
done("roof_tank", p)

# Round tank: a white plastic drum with ribs, a domed lid and a short stand.
clear()
p = [cyl(0, 0, 0.3, 0.8, 1.3, 1.0, 12), cyl(0, 0, 1.6, 0.8, 0.3, 1.04, 12, 0.25), cyl(0, 0, 1.9, 0.25, 0.1, 0.9, 8)]
for z in (0.75, 1.25):
    p.append(cyl(0, 0, z, 0.83, 0.06, 0.86, 12))
for a in range(4):
    x, y = 0.55 * math.cos(a * math.pi / 2 + 0.78), 0.55 * math.sin(a * math.pi / 2 + 0.78)
    p.append(box(x, y, 0, 0.1, 0.1, 0.32, 0.45))
p.append(box(0, 0, 0.26, 1.3, 0.1, 0.06, 0.45)); p.append(box(0, 0, 0.26, 0.1, 1.3, 0.06, 0.45))
done("roof_drum", p)

# Air-conditioner outdoor unit: a cabinet with a round fan grille, side fins and feet.
clear()
p = [box(0, 0, 0.08, 1.0, 0.75, 0.62, 1.0), box(0, 0, 0.7, 1.02, 0.77, 0.03, 1.05)]
bpy.ops.mesh.primitive_cylinder_add(vertices=10, radius=0.24, depth=0.04, location=(-0.16, -0.38, 0.39), rotation=(math.pi / 2, 0, 0))
p.append(paint(bpy.context.active_object, (0.3, 0.3, 0.3)))
for a in (0, math.pi / 2):  # grille bars
    bpy.ops.mesh.primitive_cube_add(size=1, location=(-0.16, -0.405, 0.39), scale=(0.5, 0.02, 0.025), rotation=(0, a, 0))
    p.append(paint(bpy.context.active_object, (0.8, 0.8, 0.8)))
for z in (0.22, 0.38, 0.54):  # side fins
    p.append(box(0.31, -0.38, z, 0.28, 0.02, 0.025, 0.7))
for x in (-0.4, 0.4):
    p.append(box(x, 0, 0, 0.08, 0.7, 0.08, 0.45))
done("roof_ac", p)

# Stair hut: the box over the roof stairs, with a door, an overhanging lid and a vent.
clear()
p = [box(0, 0, 0, 2.2, 2.0, 2.35, 1.0), box(0, -0.05, 2.35, 2.45, 2.25, 0.12, 1.08),
     box(0.35, -1.01, 0, 0.9, 0.04, 2.0, 0.42), box(0.35, -1.03, 2.0, 1.1, 0.06, 0.08, 0.8),   # door and lintel
     box(-0.6, -1.01, 1.55, 0.45, 0.03, 0.3, 0.55),                                              # vent
     box(0.35, -1.25, 0, 1.2, 0.5, 0.12, 0.9)]                                                   # step
done("roof_hut", p, floor_ao(0.8))

# Antenna mast: a pole with cross arms and a small dish, for tall towers.
clear()
p = [cyl(0, 0, 0, 0.18, 0.15, 0.5, 8), cyl(0, 0, 0, 0.05, 3.0, 0.6, 6)]
for z, w in ((1.6, 0.9), (2.2, 0.7), (2.7, 0.5)):
    p.append(box(0, 0, z, w, 0.04, 0.04, 0.6))
bpy.ops.mesh.primitive_uv_sphere_add(segments=10, ring_count=5, radius=0.35, location=(0.1, -0.2, 1.1), scale=(1, 0.35, 1))
p.append(paint(bpy.context.active_object, (1.25, 1.25, 1.25)))
p.append(box(0, 0, 0, 0.9, 0.06, 0.04, 0.5)); p.append(box(0, 0, 0, 0.06, 0.9, 0.04, 0.5))
done("roof_antenna", p, floor_ao(0.85))
