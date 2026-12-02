"""Rooftop water tank on four legs (the kind the realistic style puts on roofs): about 1.6 m wide, 2.4 m tall."""
import os, sys, bpy
sys.path.append(os.path.dirname(__file__))
from common import clear, material, give, join, export

clear()
steel = material("TankSteel", (0.62, 0.64, 0.66), 0.45)
leg = material("TankLeg", (0.25, 0.26, 0.28), 0.6)
parts = []
bpy.ops.mesh.primitive_cylinder_add(vertices=16, radius=0.8, depth=1.3, location=(0, 0, 1.55))
parts.append(give(bpy.context.active_object, steel))
bpy.ops.mesh.primitive_cone_add(vertices=16, radius1=0.84, radius2=0.12, depth=0.35, location=(0, 0, 2.38))
parts.append(give(bpy.context.active_object, steel))
for x, y in ((0.5, 0.5), (-0.5, 0.5), (0.5, -0.5), (-0.5, -0.5)):
    bpy.ops.mesh.primitive_cube_add(size=1, location=(x, y, 0.45), scale=(0.08, 0.08, 0.9))
    parts.append(give(bpy.context.active_object, leg))
bpy.ops.mesh.primitive_torus_add(major_radius=0.81, minor_radius=0.035, major_segments=16, minor_segments=4, location=(0, 0, 1.25))
parts.append(give(bpy.context.active_object, leg))
join(parts, "WaterTank")
export("WaterTank")
