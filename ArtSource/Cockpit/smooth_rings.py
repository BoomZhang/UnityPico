"""Smooth the large circular cabin frames without changing their dimensions."""
import bpy
import os

ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
blend = os.path.join(ROOT, "ArtSource/Cockpit/Cockpit_Refined.blend")
bpy.ops.wm.open_mainfile(filepath=blend)

names = {"WindowFrame", "WindowFrameOuter", "WindowFrameInner", "FloorRim", "FloorRing"}
changed = []
for name in names:
    obj = bpy.data.objects.get(name)
    if obj is None or obj.type != 'MESH':
        continue
    for polygon in obj.data.polygons:
        polygon.use_smooth = True
    # Keep the broad annular faces flat while smoothing only the curved side walls.
    for polygon in obj.data.polygons:
        polygon.use_smooth = abs(polygon.normal.z) < 0.92 if name.startswith("Floor") else abs(polygon.normal.y) < 0.92
    obj.data.update()
    if not any(m.type == 'WEIGHTED_NORMAL' for m in obj.modifiers):
        mod = obj.modifiers.new("Weighted frame normals", 'WEIGHTED_NORMAL')
        mod.keep_sharp = True
        mod.weight = 50
    changed.append(name)

# Apply the normal modifiers so the FBX contains predictable normals in Unity.
bpy.ops.object.select_all(action='DESELECT')
for name in changed:
    obj = bpy.data.objects[name]
    obj.select_set(True)
    bpy.context.view_layer.objects.active = obj
    for mod in list(obj.modifiers):
        try:
            bpy.ops.object.modifier_apply(modifier=mod.name)
        except RuntimeError:
            pass
    obj.select_set(False)

bpy.ops.export_scene.fbx(
    filepath=os.path.join(ROOT, "Assets/SolarWanderer/Resources/Models/Cockpit_Refined.fbx"),
    use_selection=False, apply_unit_scale=True, apply_scale_options='FBX_SCALE_NONE',
    bake_space_transform=False, object_types={'MESH', 'EMPTY'}, use_mesh_modifiers=True,
    mesh_smooth_type='FACE', use_tspace=True, add_leaf_bones=False, bake_anim=False,
    path_mode='AUTO', embed_textures=False,
)
bpy.ops.wm.save_as_mainfile(filepath=blend)
print("RING_SMOOTH_OK", ", ".join(changed))
