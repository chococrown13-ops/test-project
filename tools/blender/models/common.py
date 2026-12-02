"""Shared helpers for model scripts: clean scene, flat-colour materials, FBX export sized for Unity (1 unit = 1 m)."""
import sys, bpy

def out_dir():
    return sys.argv[sys.argv.index("--") + 1]

def clear():
    bpy.ops.wm.read_factory_settings(use_empty=True)

def material(name, rgb, rough=0.8):
    m = bpy.data.materials.get(name) or bpy.data.materials.new(name)
    m.use_nodes = True
    b = m.node_tree.nodes["Principled BSDF"]
    b.inputs["Base Color"].default_value = (*rgb, 1)
    b.inputs["Roughness"].default_value = rough
    return m

def give(obj, mat):
    obj.data.materials.clear()
    obj.data.materials.append(mat)
    return obj

def join(objs, name):
    bpy.ops.object.select_all(action="DESELECT")
    for o in objs: o.select_set(True)
    bpy.context.view_layer.objects.active = objs[0]
    bpy.ops.object.join()
    o = bpy.context.active_object
    o.name = name
    bpy.ops.object.transform_apply(location=False, rotation=True, scale=True)
    return o

def export(name):
    path = f"{out_dir()}/{name}.fbx"
    bpy.ops.export_scene.fbx(filepath=path, apply_unit_scale=True, apply_scale_options="FBX_SCALE_UNITS",
                             axis_forward="-Z", axis_up="Y", bake_space_transform=True, mesh_smooth_type="FACE")
    o = [x for x in bpy.data.objects if x.type == "MESH"]
    print(f"MODEL {name}: {sum(len(x.data.polygons) for x in o)} faces -> {path}")


# ---------------------------------------------------------------- game models (.bytes)
# The city draws its buildings and trees from triangle lists with a colour per corner (MeshKit / BuildingView.Geo), not
# from FBX files. These helpers write that directly: Assets/Resources/Models/<name>.bytes, read by Render/ModelBank.cs.
# Layout: "NDM1", int corner count, then per corner 9 floats: position (web/three.js space: x right, y up, z towards the
# viewer, metres), normal, colour (linear RGB). Triangles wind counter-clockwise seen from outside.
import struct, os

def paint(obj, rgb):
    """Gives every corner of obj one colour (linear RGB); later shading multiplies into it."""
    me = obj.data
    a = me.color_attributes.get("Col") or me.color_attributes.new("Col", "FLOAT_COLOR", "CORNER")
    for d in a.data: d.color = (*rgb, 1)
    return obj

def bank_dir():
    return os.path.join(os.path.dirname(out_dir()), "..", "Resources", "Models")

def export_bank(name, obj, shade=None, unit=False):
    """Writes obj (already joined, transforms applied) as a game model. shade(pos, normal) -> multiplier, for baked light.
    unit=True fits it to the unit footprint the building shapes use: x and z in -0.5..0.5, y in 0..1."""
    import bmesh
    me = obj.data
    bm = bmesh.new(); bm.from_mesh(me); bmesh.ops.triangulate(bm, faces=bm.faces); bm.to_mesh(me); bm.free()
    me.calc_loop_triangles()
    col = me.color_attributes.get("Col")
    lo = [min(v.co[i] for v in me.vertices) for i in range(3)]
    hi = [max(v.co[i] for v in me.vertices) for i in range(3)]
    def web(p):  # Blender (z up) -> web (y up, z towards viewer)
        x, y, z = p
        if unit:
            x = (x - (lo[0] + hi[0]) / 2) / (hi[0] - lo[0]); y = (y - (lo[1] + hi[1]) / 2) / (hi[1] - lo[1]); z = (z - lo[2]) / (hi[2] - lo[2])
        return (x, z, -y)
    out = bytearray(b"NDM1"); n = 0; body = bytearray()
    for t in me.loop_triangles:
        nb = t.normal
        for li in t.loops:
            l = me.loops[li]; v = me.vertices[l.vertex_index].co
            c = col.data[li].color if col else (1, 1, 1, 1)
            k = shade(v, nb) if shade else 1.0
            nw = (nb.x, nb.z, -nb.y)
            body += struct.pack("<9f", *web(v), *nw, c[0] * k, c[1] * k, c[2] * k)
            n += 1
    out += struct.pack("<i", n) + body
    os.makedirs(bank_dir(), exist_ok=True)
    path = os.path.join(bank_dir(), name + ".bytes")
    with open(path, "wb") as f: f.write(out)
    print(f"MODEL {name}: {n // 3} tris, {(hi[0]-lo[0]):.2f} x {(hi[1]-lo[1]):.2f} x {(hi[2]-lo[2]):.2f} m -> {os.path.normpath(path)}")
