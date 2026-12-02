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
