"""Solar Wanderer cockpit refinement.

Run with Blender 5.x in background mode. Imports the preserved original FBX,
adds non-interactive hard-surface/upholstery detail, and exports a separate FBX.
The script intentionally does not overwrite the original model or .blend files.
"""
import bpy
import math
import os
import sys
from mathutils import Vector

ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
SOURCE = os.path.join(ROOT, "Assets/SolarWanderer/Resources/Models/Cockpit.fbx")
OUT_FBX = os.path.join(ROOT, "Assets/SolarWanderer/Resources/Models/Cockpit_Refined.fbx")
OUT_BLEND = os.path.join(ROOT, "ArtSource/Cockpit/Cockpit_Refined.blend")
TEX_DIR = os.path.join(ROOT, "Assets/SolarWanderer/Textures/Cockpit")

# Unity uses the FBX's centimetre conversion: original coordinates are metres
# after import. All Blender geometry here is authored in those same units.
bpy.ops.object.select_all(action="SELECT")
bpy.ops.object.delete(use_global=False)
for datablocks in (bpy.data.meshes, bpy.data.curves, bpy.data.materials, bpy.data.images):
    for block in list(datablocks):
        if block.users == 0:
            datablocks.remove(block)
bpy.ops.import_scene.fbx(filepath=SOURCE)
bpy.context.scene.unit_settings.system = 'METRIC'
bpy.context.scene.unit_settings.scale_length = 1.0

collection = bpy.data.collections.new("Refinement_Details")
bpy.context.scene.collection.children.link(collection)


def move_to_collection(obj):
    for coll in list(obj.users_collection):
        coll.objects.unlink(obj)
    collection.objects.link(obj)


def principled(mat):
    mat.use_nodes = True
    nodes = mat.node_tree.nodes
    nodes.clear()
    out = nodes.new("ShaderNodeOutputMaterial")
    bsdf = nodes.new("ShaderNodeBsdfPrincipled")
    mat.node_tree.links.new(bsdf.outputs["BSDF"], out.inputs["Surface"])
    return mat, nodes, mat.node_tree.links, bsdf


def make_material(name, color, metallic, roughness, emission=None, strength=0.0,
                   micro=None):
    mat, nodes, links, bsdf = principled(mat=bpy.data.materials.new(name))
    bsdf.inputs["Base Color"].default_value = (*color, 1)
    bsdf.inputs["Metallic"].default_value = metallic
    bsdf.inputs["Roughness"].default_value = roughness
    if emission is not None:
        if "Emission Color" in bsdf.inputs:
            bsdf.inputs["Emission Color"].default_value = (*emission, 1)
        elif "Emission" in bsdf.inputs:
            bsdf.inputs["Emission"].default_value = (*emission, 1)
        bsdf.inputs["Emission Strength"].default_value = strength
    if micro:
        scale, normal_strength, rough_amp = micro
        tex = nodes.new("ShaderNodeTexCoord")
        mapping = nodes.new("ShaderNodeMapping")
        noise = nodes.new("ShaderNodeTexNoise")
        noise.inputs["Scale"].default_value = scale
        noise.inputs["Detail"].default_value = 2.0
        noise.inputs["Roughness"].default_value = 0.62
        bump = nodes.new("ShaderNodeBump")
        bump.inputs["Strength"].default_value = normal_strength
        bump.inputs["Distance"].default_value = 0.0012
        ramp = nodes.new("ShaderNodeMapRange")
        ramp.inputs["From Min"].default_value = 0.0
        ramp.inputs["From Max"].default_value = 1.0
        ramp.inputs["To Min"].default_value = max(0.03, roughness - rough_amp)
        ramp.inputs["To Max"].default_value = min(0.95, roughness + rough_amp)
        links.new(tex.outputs["Generated"], mapping.inputs["Vector"])
        links.new(mapping.outputs["Vector"], noise.inputs["Vector"])
        links.new(noise.outputs["Fac"], bump.inputs["Height"])
        links.new(bump.outputs["Normal"], bsdf.inputs["Normal"])
        links.new(noise.outputs["Fac"], ramp.inputs["Value"])
        links.new(ramp.outputs["Result"], bsdf.inputs["Roughness"])
    mat.diffuse_color = (*color, 1)
    return mat


MAT = {
    "metal": make_material("Cockpit Metal", (0.105, 0.135, 0.17), 0.82, 0.31,
                           micro=(155, 0.11, 0.055)),
    "dark": make_material("Cockpit Dark", (0.026, 0.036, 0.05), 0.30, 0.46,
                          micro=(190, 0.08, 0.045)),
    "fabric": make_material("Cockpit Fabric", (0.065, 0.078, 0.095), 0.0, 0.82,
                            micro=(230, 0.28, 0.06)),
    "trim": make_material("Cockpit Trim", (0.22, 0.27, 0.32), 0.88, 0.25,
                          micro=(210, 0.09, 0.04)),
    "cyan": make_material("Cockpit Emissive Cyan", (0.025, 0.10, 0.13), 0.15, 0.28,
                          (0.16, 0.78, 1.0), 3.2),
    "gold": make_material("Cockpit Emissive Gold", (0.12, 0.075, 0.025), 0.15, 0.3,
                          (1.0, 0.58, 0.18), 2.5),
    "screen": make_material("Cockpit Screen", (0.006, 0.016, 0.028), 0.1, 0.16,
                            (0.035, 0.17, 0.30), 0.65),
    "rubber": make_material("Cockpit Rubber", (0.012, 0.017, 0.023), 0.0, 0.68,
                            micro=(170, 0.12, 0.035)),
    "panel": make_material("Cockpit Panel", (0.075, 0.095, 0.115), 0.62, 0.38,
                           micro=(180, 0.10, 0.05)),
    "seat": make_material("Cockpit Seat Insert", (0.095, 0.115, 0.135), 0.0, 0.88,
                          micro=(260, 0.34, 0.05)),
    "stitch": make_material("Cockpit Stitch", (0.20, 0.27, 0.31), 0.0, 0.75),
    "mark": make_material("Cockpit Markings", (0.38, 0.48, 0.53), 0.25, 0.48),
}

# Map every imported object by its original material. No texture maps are lost:
# this project's original FBX only contains seven solid materials.
for obj in bpy.context.scene.objects:
    if obj.type != 'MESH':
        continue
    for i, slot in enumerate(obj.material_slots):
        old = slot.material
        key = "metal"
        if old:
            n = old.name.lower()
            if "screen" in n:
                key = "screen"
            elif "cyan" in n or "glow" in n:
                key = "cyan"
            elif "gold" in n or "amber" in n:
                key = "gold"
            elif "fabric" in n:
                key = "fabric"
            elif "trim" in n or "chrome" in n:
                key = "trim"
            elif "dark" in n or "floor" in n:
                key = "dark"
        slot.material = MAT[key]


def assign(obj, material):
    obj.data.materials.clear()
    obj.data.materials.append(material)


def bevel(obj, width=0.008, segments=3, weighted=True):
    if width <= 0:
        return
    mod = obj.modifiers.new("Edge highlights", 'BEVEL')
    mod.width = width
    mod.segments = segments
    mod.limit_method = 'ANGLE'
    mod.angle_limit = math.radians(28)
    if weighted:
        normal = obj.modifiers.new("Weighted normals", 'WEIGHTED_NORMAL')
        normal.keep_sharp = True
        normal.weight = 40


def box(name, loc, dims, material, rot=(0, 0, 0), radius=0.006):
    bpy.ops.mesh.primitive_cube_add(size=1, location=loc)
    obj = bpy.context.object
    obj.name = name
    obj.dimensions = dims
    bpy.ops.object.transform_apply(location=False, rotation=False, scale=True)
    obj.rotation_euler = rot
    assign(obj, material)
    bevel(obj, min(radius, min(dims) * 0.42), 3)
    move_to_collection(obj)
    return obj


def cylinder(name, loc, radius, depth, material, rot=(0, 0, 0), vertices=24,
             edge=0.002):
    bpy.ops.mesh.primitive_cylinder_add(vertices=vertices, radius=radius, depth=depth,
                                      location=loc, rotation=rot)
    obj = bpy.context.object
    obj.name = name
    assign(obj, material)
    for p in obj.data.polygons:
        p.use_smooth = len(p.vertices) == 4
    bevel(obj, edge, 2)
    move_to_collection(obj)
    return obj


def uv_sphere(name, loc, scale, material):
    bpy.ops.mesh.primitive_uv_sphere_add(segments=24, ring_count=12, radius=1,
                                        location=loc)
    obj = bpy.context.object
    obj.name = name
    obj.scale = scale
    bpy.ops.object.transform_apply(location=False, rotation=False, scale=True)
    assign(obj, material)
    for p in obj.data.polygons:
        p.use_smooth = True
    move_to_collection(obj)
    return obj


def tube(name, points, radius, material, cyclic=False):
    curve = bpy.data.curves.new(name, 'CURVE')
    curve.dimensions = '3D'
    curve.resolution_u = 2
    curve.bevel_depth = radius
    curve.bevel_resolution = 2
    spline = curve.splines.new('POLY')
    spline.points.add(len(points) - 1)
    for p, co in zip(spline.points, points):
        p.co = (*co, 1)
    spline.use_cyclic_u = cyclic
    obj = bpy.data.objects.new(name, curve)
    collection.objects.link(obj)
    obj.data.materials.append(material)
    return obj


def rounded_rect_points(cx, cy, z, width, height, r, segments=5):
    pts = []
    for sx, sy, start in ((1, 1, 0), (-1, 1, 90), (-1, -1, 180), (1, -1, 270)):
        ccx = cx + sx * (width / 2 - r)
        ccy = cy + sy * (height / 2 - r)
        for j in range(segments + 1):
            a = math.radians(start + j * 90 / segments)
            pts.append((ccx + math.cos(a) * r, ccy + math.sin(a) * r, z))
    return pts


def text_label(name, body, loc, size, material, rot=(math.pi / 2, 0, 0),
               align='CENTER'):
    curve = bpy.data.curves.new(name, 'FONT')
    curve.body = body
    curve.align_x = align
    curve.align_y = 'CENTER'
    curve.size = size
    curve.extrude = 0.00015
    curve.bevel_depth = 0.00005
    obj = bpy.data.objects.new(name, curve)
    collection.objects.link(obj)
    obj.location = loc
    obj.rotation_euler = rot
    obj.data.materials.append(material)
    return obj


# ---------------------------------------------------------------------------
# 1. Primary console: layered shell, recessed service panels and fasteners.
# Existing UI screens are Unity world-space canvases at z≈1.15 and remain clear.
# ---------------------------------------------------------------------------
for i, x in enumerate((-0.656, -0.351, 0.0, 0.351, 0.656)):
    # Original wedge centre and top slope, approximated as individual panels.
    y = -0.70 if abs(x) > 0.5 else (-0.88 if abs(x) < 0.1 else -0.80)
    angle = math.radians(-12)
    box("Console_UpperInset_%d" % i, (x, y + 0.015, 0.925),
        (0.405, 0.30, 0.018), MAT["panel"], (angle, 0, 0), 0.009)
    box("Console_FrontSeam_%d" % i, (x, y + 0.17, 0.862),
        (0.39, 0.012, 0.018), MAT["rubber"], (angle, 0, 0), 0.003)
    for sx in (-1, 1):
        cylinder("Console_Torx_%d_%d" % (i, sx),
                 (x + sx * 0.175, y - 0.105, 0.944), 0.009, 0.005,
                 MAT["trim"], (0, 0, 0), 12, 0.001)

# Mechanical keyboard area: replace bright candy-like keys with dark keycaps,
# retaining only two function indicators.
for row in range(3):
    for col in range(9):
        x = (col - 4) * 0.071
        y = -0.995 + row * 0.073
        z = 0.953 + row * 0.009
        is_status = (row == 0 and col == 4) or (row == 2 and col in (2, 6))
        mat = MAT["cyan"] if is_status and col == 4 else MAT["gold"] if is_status else MAT["dark"]
        box("Keycap_%d_%d" % (row, col), (x, y, z), (0.052, 0.047, 0.018),
            mat, (math.radians(-10), 0, 0), 0.005)
        if not is_status:
            box("KeyLegend_%d_%d" % (row, col), (x, y - 0.005, z + 0.010),
                (0.020 if col % 3 else 0.028, 0.003, 0.0012),
                MAT["mark"], (0, 0, 0), 0.0004)

# Rear lip and a continuous dark light channel, broken into machined sections.
for side in (-1, 1):
    x = side * 0.53
    box("Console_LightChannel_%d" % side, (x, -1.005, 0.973),
        (0.58, 0.028, 0.022), MAT["rubber"], (math.radians(-10), 0, side * math.radians(8)), 0.006)
    box("Console_StatusBar_%d" % side, (x, -1.018, 0.985),
        (0.44, 0.008, 0.006), MAT["cyan"], (math.radians(-10), 0, side * math.radians(8)), 0.002)

# Joystick and rotary controls with machined bases, rubber gaiters and collars.
for side in (-1, 1):
    x = side * 0.64
    y = -0.79
    cylinder("Control_Recess_%d" % side, (x, y, 0.967), 0.087, 0.014,
             MAT["rubber"], vertices=32, edge=0.003)
    cylinder("Control_Collar_%d" % side, (x, y, 0.979), 0.066, 0.018,
             MAT["trim"], vertices=32, edge=0.003)
    if side < 0:
        cylinder("Joystick_Stem", (x, y, 1.055), 0.018, 0.14,
                 MAT["dark"], (0, math.radians(-8), 0), 20, 0.002)
        uv_sphere("Joystick_Grip", (x - 0.01, y, 1.13), (0.043, 0.052, 0.047), MAT["rubber"])
        for j in range(3):
            cylinder("Joystick_GripRing_%d" % j, (x - 0.006, y, 1.105 + j * 0.015),
                     0.041, 0.004, MAT["panel"], vertices=24, edge=0.0008)
    else:
        cylinder("Rotary_Knob", (x, y, 1.015), 0.048, 0.055,
                 MAT["dark"], vertices=32, edge=0.004)
        for j in range(16):
            a = j * math.tau / 16
            box("Knob_Grip_%02d" % j,
                (x + math.cos(a) * 0.047, y + math.sin(a) * 0.047, 1.016),
                (0.006, 0.009, 0.036), MAT["trim"], (0, 0, a), 0.0015)
        box("Knob_Index", (x, y - 0.034, 1.046), (0.006, 0.018, 0.002),
            MAT["mark"], radius=0.0006)

# ---------------------------------------------------------------------------
# 2. Side consoles: inset panels, cooling slots, guarded status indicators.
# ---------------------------------------------------------------------------
for side in (-1, 1):
    x = side * 1.035
    box("SideConsole_Inset_%d" % side, (x, -0.34, 1.002),
        (0.225, 0.565, 0.014), MAT["panel"], (0, 0, 0), 0.012)
    # Remove the visual rhythm of sixteen glowing keys: dark caps + 3 status LEDs.
    for row in range(4):
        y = -0.535 + row * 0.115
        for col in range(2):
            kx = x + (-0.048 if col == 0 else 0.048)
            box("SideKey_%d_%d_%d" % (side, row, col), (kx, y, 1.016),
                (0.064, 0.065, 0.018), MAT["dark"], radius=0.006)
            box("SideKeyMark_%d_%d_%d" % (side, row, col), (kx, y - 0.019, 1.026),
                (0.030, 0.004, 0.001), MAT["mark"], radius=0.0004)
    for j in range(5):
        box("SideVent_%d_%d" % (side, j), (x, -0.095 + j * 0.024, 1.017),
            (0.15, 0.009, 0.008), MAT["rubber"], radius=0.002)
    # Armrest cushion and stitch line sit above the original hard rail.
    box("ArmRest_Cushion_%d" % side, (side * 0.52, 0.64, 0.765),
        (0.135, 0.49, 0.055), MAT["fabric"], radius=0.024)
    tube("ArmRest_Stitch_%d" % side,
         [(side * 0.52 + sx * 0.052, 0.43, 0.796) for sx in (-1, 1)] +
         [(side * 0.52 + 0.052, 0.85, 0.796),
          (side * 0.52 - 0.052, 0.85, 0.796)], 0.0015, MAT["stitch"], True)

# ---------------------------------------------------------------------------
# 3. Seat: layered upholstery, bolsters, stitching, harness rails and buckles.
# ---------------------------------------------------------------------------
# The original seat faces -Y; these details occupy its visible front/top surfaces.
box("SeatCushion_Center", (0, 0.70, 0.615), (0.50, 0.53, 0.075),
    MAT["seat"], radius=0.035)
for side in (-1, 1):
    box("SeatCushion_Bolster_%d" % side, (side * 0.285, 0.70, 0.635),
        (0.105, 0.56, 0.095), MAT["fabric"], radius=0.04)
    # Back cushion front faces toward -Y and follows the original recline.
    back = box("SeatBack_Comfort_%d" % side, (side * 0.145, 0.872, 1.015),
               (0.245, 0.065, 0.61), MAT["seat"],
               (math.radians(-8), 0, 0), 0.035)
    bolster = box("SeatBack_Bolster_%d" % side, (side * 0.305, 0.862, 1.02),
                  (0.105, 0.135, 0.72), MAT["fabric"],
                  (math.radians(-8), 0, side * math.radians(-2)), 0.045)
    # Vertical double stitching on the visible face.
    for dx in (-0.075, 0.075):
        x = side * 0.145 + dx
        tube("Seat_Stitch_%d_%s" % (side, str(dx)),
             [(x, 0.833, 0.745), (x, 0.875, 1.29)], 0.0014, MAT["stitch"])
    box("Harness_Guide_%d" % side, (side * 0.225, 0.855, 1.315),
        (0.075, 0.025, 0.055), MAT["trim"], (math.radians(-8), 0, 0), 0.008)

box("Headrest_Cushion", (0, 0.905, 1.48), (0.35, 0.13, 0.19),
    MAT["seat"], (math.radians(-8), 0, 0), 0.045)
for side in (-1, 1):
    cylinder("Headrest_Post_%d" % side, (side * 0.115, 0.94, 1.385),
             0.012, 0.15, MAT["trim"], vertices=16, edge=0.0015)
box("Seat_Buckle", (0.0, 0.48, 0.665), (0.075, 0.085, 0.025),
    MAT["trim"], (0, 0, 0), 0.008)
box("Seat_BuckleRelease", (0.0, 0.465, 0.681), (0.043, 0.035, 0.008),
    MAT["gold"], radius=0.003)
for side in (-1, 1):
    box("Seat_SlideRail_%d" % side, (side * 0.24, 0.73, 0.35),
        (0.055, 0.78, 0.055), MAT["trim"], radius=0.008)

# ---------------------------------------------------------------------------
# 4. Cabin architecture: panel breaks, conduits, fasteners and ceiling service.
# Keep the windscreen central aperture clear and do not add decorative screens.
# ---------------------------------------------------------------------------
for side in (-1, 1):
    x = side * 1.265
    # Side wall lower service panel, clear of the side UI canvas at y=0.72,z=1.6.
    box("SideWall_LowerTrim_%d" % side, (x, -0.30, 1.175),
        (0.026, 0.76, 0.12), MAT["trim"], radius=0.008)
    box("SideWall_Recess_%d" % side, (x - side * 0.018, -0.30, 1.175),
        (0.012, 0.63, 0.055), MAT["rubber"], radius=0.005)
    tube("Cabin_Conduit_%d" % side,
         [(x - side * 0.015, -1.02, 0.62),
          (x - side * 0.015, -0.98, 1.18),
          (x - side * 0.015, -0.72, 1.34),
          (x - side * 0.015, 0.18, 1.34)], 0.012, MAT["dark"])
    for y in (-0.62, -0.05):
        box("Wall_Clamp_%d_%s" % (side, y), (x - side * 0.025, y, 1.34),
            (0.035, 0.045, 0.052), MAT["trim"], radius=0.004)

# Header panel and integrated reading-light housings, outside forward sightline.
box("Header_ServicePanel", (0, -0.34, 2.385), (0.82, 0.44, 0.045),
    MAT["panel"], radius=0.018)
for side in (-1, 1):
    cylinder("Header_Light_%d" % side, (side * 0.24, -0.40, 2.355),
             0.048, 0.018, MAT["rubber"], (0, 0, 0), 24, 0.003)
    cylinder("Header_LightLens_%d" % side, (side * 0.24, -0.40, 2.343),
             0.032, 0.006, MAT["gold"], (0, 0, 0), 24, 0.001)

# Floor panels and bolted rails are visible only when looking down.
for side in (-1, 1):
    box("Floor_Walkway_%d" % side, (side * 0.48, 0.05, 0.012),
        (0.58, 1.65, 0.018), MAT["panel"], radius=0.008)
    for j in range(7):
        y = -0.60 + j * 0.22
        box("Floor_Tread_%d_%d" % (side, j), (side * 0.48, y, 0.025),
            (0.44, 0.018, 0.006), MAT["trim"], radius=0.002)

# Small restrained identification markings on the lower console, not UI.
text_label("Console_ID", "SV-01  /  FLIGHT DECK", (0, -1.105, 0.862),
           0.022, MAT["mark"], (math.radians(78), 0, 0))

# Apply all bevel/weighted-normal modifiers before export for predictable Unity
# results and to avoid runtime dependency on Blender modifiers.
bpy.ops.object.select_all(action='DESELECT')
for obj in list(collection.objects):
    if obj.type == 'MESH':
        bpy.context.view_layer.objects.active = obj
        obj.select_set(True)
        for mod in list(obj.modifiers):
            try:
                bpy.ops.object.modifier_apply(modifier=mod.name)
            except RuntimeError:
                pass
        obj.select_set(False)

# Ensure every mesh has UVs; generated micro-surface shaders need no external UV,
# but Unity lightmapping and future baking should still receive a valid UV set.
for obj in bpy.context.scene.objects:
    if obj.type == 'MESH' and not obj.data.uv_layers:
        obj.data.uv_layers.new(name="UVMap")

# Export at original scale. Unity's FBX importer converts to metres as before.
bpy.ops.object.select_all(action='SELECT')
bpy.ops.export_scene.fbx(
    filepath=OUT_FBX,
    use_selection=False,
    apply_unit_scale=True,
    apply_scale_options='FBX_SCALE_NONE',
    bake_space_transform=False,
    object_types={'MESH', 'EMPTY'},
    use_mesh_modifiers=True,
    mesh_smooth_type='FACE',
    use_tspace=True,
    add_leaf_bones=False,
    bake_anim=False,
    path_mode='AUTO',
    embed_textures=False,
)
bpy.ops.wm.save_as_mainfile(filepath=OUT_BLEND)

mesh_objs = [o for o in bpy.context.scene.objects if o.type == 'MESH']
tris = sum(sum(max(0, len(p.vertices) - 2) for p in o.data.polygons) for o in mesh_objs)
print("COCKPIT_REFINED_OK objects=%d tris=%d materials=%d" %
      (len(mesh_objs), tris, len(MAT)))
print("EXPORT", OUT_FBX)
print("BLEND", OUT_BLEND)
