"""Export the supplied skinned character, retaining the original finger chains."""
import bpy
import json
import struct
from pathlib import Path

here = Path(__file__).resolve().parent
source = here / "a_basic_man_character.glb"
dest = here.parents[1] / "REVORA/Assets/Driver"
(dest / "Textures").mkdir(parents=True, exist_ok=True)
data = source.read_bytes()
length = struct.unpack_from("<I", data, 12)[0]
doc = json.loads(data[20:20+length])
for i, image in enumerate(doc["images"]):
    view = doc["bufferViews"][image["bufferView"]]
    start = 28 + length + view.get("byteOffset", 0)
    ext = "jpg" if image["mimeType"] == "image/jpeg" else "png"
    (dest / f"Textures/Driver_{i}.{ext}").write_bytes(data[start:start+view["byteLength"]])

bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.gltf(filepath=str(source))
scene = bpy.context.scene
rig = next(o for o in scene.objects if o.type == "ARMATURE")
rig.name = "DriverSkeleton"
bpy.ops.object.select_all(action="DESELECT")
rig.select_set(True)
for o in scene.objects:
    if o.type == "MESH" and o.find_armature() == rig:
        o.name = o.active_material.name
        o.select_set(True)
        o.active_material.use_nodes = False
for bone in rig.data.bones:
    bone.name = bone.name.split("_")[0] or "Root"
print("Driver:", len(rig.data.bones), "bones", [o.name for o in bpy.context.selected_objects])
assert len(bpy.context.selected_objects) == 12
bpy.ops.export_scene.fbx(filepath=str(dest / "Driver.fbx"), object_types={"ARMATURE","MESH"},
                         axis_forward="-Z", axis_up="Y", bake_anim=False, use_selection=True,
                         add_leaf_bones=False, apply_scale_options="FBX_SCALE_UNITS")
