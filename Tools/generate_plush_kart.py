"""
PlushWorld — Plush_Kart Vehicle Generator (Blender 5.x bpy)
===========================================================
Creates a chunky, adorable Mario-Kart / Party-Animals-style playable kart ("Plush_Kart")
matching the exact visual language, bevelled toy proportions, and technical standards
of Plush_MiniBike, sized for PlushWorld's ~1.3m Active Ragdoll plushies.

Dimensions (Blender Z-up, -Y forward -> exports to Unity +Z forward, +Y up):
  - Length (Y): ~1.95m
  - Width  (X): ~1.30m
  - Height (Z): ~0.95m (at steering wheel top / rear spoiler)

Hierarchy & Exact Pivots (Scale = 1,1,1):
  Plush_Kart (Root Empty at 0, 0, 0)
    ├── Kart_Body (chassis, side pods, rubber bumpers, bucket seat, pedals, engine, spoiler, dual exhausts)
    │     ├── Anchor_Seat
    │     ├── Anchor_Foot_L
    │     ├── Anchor_Foot_R
    │     ├── Anchor_Exhaust_VFX_L
    │     └── Anchor_Exhaust_VFX_R
    ├── Kart_SteeringWheel_Pivot (tilted steering column axis)
    │     └── Kart_SteeringWheel
    │           ├── Anchor_Hand_L
    │           └── Anchor_Hand_R
    ├── Wheel_FL_Pivot -> Wheel_FL (steering Z pivot + exact wheel axle center)
    ├── Wheel_FR_Pivot -> Wheel_FR (steering Z pivot + exact wheel axle center)
    ├── Wheel_RL (exact rear-left axle center)
    └── Wheel_RR (exact rear-right axle center)

Outputs:
  - Blender/Vehicles/Plush_Kart.blend
  - Appends Plush_Kart into Blender/Kit/PlushWorld_AssetKit.blend
  - Assets/Models/Vehicles/Plush_Kart.fbx
  - Blender/Renders/PlushKart_Preview_34.png
  - Blender/Renders/PlushKart_ScaleCheck_Gira.png
"""

import math
import os
import bpy
import bmesh
from mathutils import Vector, Matrix, Euler

PROJECT_ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), ".."))
VEHICLES_BLEND_DIR = os.path.join(PROJECT_ROOT, "Blender", "Vehicles")
VEHICLES_FBX_DIR = os.path.join(PROJECT_ROOT, "Assets", "Models", "Vehicles")
RENDERS_DIR = os.path.join(PROJECT_ROOT, "Blender", "Renders")
ASSET_KIT_BLEND = os.path.join(PROJECT_ROOT, "Blender", "Kit", "PlushWorld_AssetKit.blend")
GIRA_FBX_PATH = os.path.join(PROJECT_ROOT, "Assets", "Models", "Characters", "Gira.fbx")
GIRA_TEX_PATH = os.path.join(PROJECT_ROOT, "Assets", "Models", "Characters", "Textures", "Textura.jpeg")

BLEND_OUT = os.path.join(VEHICLES_BLEND_DIR, "Plush_Kart.blend")
FBX_OUT = os.path.join(VEHICLES_FBX_DIR, "Plush_Kart.fbx")
RENDER_34_OUT = os.path.join(RENDERS_DIR, "PlushKart_Preview_34.png")
RENDER_SCALE_OUT = os.path.join(RENDERS_DIR, "PlushKart_ScaleCheck_Gira.png")

os.makedirs(VEHICLES_BLEND_DIR, exist_ok=True)
os.makedirs(VEHICLES_FBX_DIR, exist_ok=True)
os.makedirs(RENDERS_DIR, exist_ok=True)


# ==============================================================================
# MATERIALS & MESH HELPERS
# ==============================================================================

def hex_to_rgba(hex_str, alpha=1.0):
    hex_str = hex_str.lstrip("#")
    r = int(hex_str[0:2], 16) / 255.0
    g = int(hex_str[2:4], 16) / 255.0
    b = int(hex_str[4:6], 16) / 255.0
    def s2l(c):
        return c / 12.92 if c <= 0.04045 else ((c + 0.055) / 1.055) ** 2.4
    return (s2l(r), s2l(g), s2l(b), alpha)


def make_mat(name, color_hex, roughness=0.5, metallic=0.0, emission_hex=None, emission_strength=0.0):
    mat = bpy.data.materials.get(name)
    if mat is None:
        mat = bpy.data.materials.new(name)
    mat.use_nodes = True
    bsdf = mat.node_tree.nodes.get("Principled BSDF")
    bsdf.inputs["Base Color"].default_value = hex_to_rgba(color_hex, 1.0)
    bsdf.inputs["Roughness"].default_value = roughness
    bsdf.inputs["Metallic"].default_value = metallic
    if emission_hex and emission_strength > 0.0:
        bsdf.inputs["Emission Color"].default_value = hex_to_rgba(emission_hex, 1.0)
        bsdf.inputs["Emission Strength"].default_value = emission_strength
    return mat


def create_materials():
    return {
        # Separate customizable paint material for per-player color swapping in Unity!
        "paint":      make_mat("Mat_Kart_Paint",         "#2E73B5", roughness=0.34, metallic=0.08),
        "cream":      make_mat("Mat_Kart_AccentCream",   "#FAF2E1", roughness=0.45, metallic=0.0),
        "accent":     make_mat("Mat_Kart_AccentYellow",  "#F4B92E", roughness=0.36, metallic=0.06),
        "seat":       make_mat("Mat_Kart_Seat",          "#7D4A2A", roughness=0.78, metallic=0.0),
        "rubber":     make_mat("Mat_Kart_Rubber",        "#24272D", roughness=0.82, metallic=0.0),
        "metal_dark": make_mat("Mat_Kart_MetalDark",     "#3B424C", roughness=0.44, metallic=0.70),
        "chrome":     make_mat("Mat_Kart_Chrome",        "#D5DCE5", roughness=0.22, metallic=0.88),
        "rim_accent": make_mat("Mat_Kart_RimAccent",     "#E05342", roughness=0.36, metallic=0.22),
        "headlight":  make_mat("Mat_Kart_HeadlightGlow", "#FFF4C8", roughness=0.15, metallic=0.0, emission_hex="#FFE8A3", emission_strength=4.8),
        "taillight":  make_mat("Mat_Kart_TaillightGlow", "#FF3232", roughness=0.20, metallic=0.0, emission_hex="#FF2222", emission_strength=4.8),
        "dial":       make_mat("Mat_Kart_SpeedoDial",    "#F4EFE2", roughness=0.40, metallic=0.0, emission_hex="#FFF8E0", emission_strength=0.6),
    }


def reset_scene():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.context.scene.unit_settings.system = 'METRIC'
    bpy.context.scene.unit_settings.scale_length = 1.0


def set_auto_smooth(obj, angle_deg=42.0):
    mesh = obj.data
    if hasattr(mesh, "polygons"):
        mesh.polygons.foreach_set("use_smooth", [True] * len(mesh.polygons))
    if hasattr(mesh, "use_auto_smooth"):
        mesh.use_auto_smooth = True
        mesh.auto_smooth_angle = math.radians(angle_deg)
    mesh.update()


def assign_mat(obj, mat):
    obj.data.materials.clear()
    obj.data.materials.append(mat)


def add_box(col, name, size, loc, rot=(0, 0, 0), mat=None, bevel=0.025, segs=2):
    bm = bmesh.new()
    bmesh.ops.create_cube(bm, size=1.0)
    bmesh.ops.scale(bm, vec=Vector(size), verts=bm.verts)
    if bevel > 0.0:
        bmesh.ops.bevel(bm, geom=list(bm.edges), offset=bevel, segments=segs, affect='EDGES', clamp_overlap=True)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    mesh = bpy.data.meshes.new(name)
    bm.to_mesh(mesh)
    bm.free()
    obj = bpy.data.objects.new(name, mesh)
    obj.location = Vector(loc)
    obj.rotation_euler = Euler(rot, 'XYZ')
    col.objects.link(obj)
    if mat:
        assign_mat(obj, mat)
    set_auto_smooth(obj)
    return obj


def add_cyl(col, name, radius, depth, loc, rot=(0, 0, 0), segs=24, mat=None, bevel=0.012):
    bm = bmesh.new()
    bmesh.ops.create_cone(bm, cap_ends=True, cap_tris=False, segments=segs, radius1=radius, radius2=radius, depth=depth)
    if bevel > 0.0:
        cap_edges = [e for e in bm.edges if abs(e.verts[0].co.z) > depth * 0.45 and abs(e.verts[1].co.z) > depth * 0.45]
        if cap_edges:
            bmesh.ops.bevel(bm, geom=cap_edges, offset=bevel, segments=2, affect='EDGES', clamp_overlap=True)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    mesh = bpy.data.meshes.new(name)
    bm.to_mesh(mesh)
    bm.free()
    obj = bpy.data.objects.new(name, mesh)
    obj.location = Vector(loc)
    obj.rotation_euler = Euler(rot, 'XYZ')
    col.objects.link(obj)
    if mat:
        assign_mat(obj, mat)
    set_auto_smooth(obj)
    return obj


def add_tapered_cyl(col, name, r1, r2, depth, loc, rot=(0, 0, 0), segs=24, mat=None, bevel=0.01):
    bm = bmesh.new()
    bmesh.ops.create_cone(bm, cap_ends=True, cap_tris=False, segments=segs, radius1=r1, radius2=r2, depth=depth)
    if bevel > 0.0:
        cap_edges = [e for e in bm.edges if abs(e.verts[0].co.z) > depth * 0.45 and abs(e.verts[1].co.z) > depth * 0.45]
        if cap_edges:
            bmesh.ops.bevel(bm, geom=cap_edges, offset=bevel, segments=2, affect='EDGES', clamp_overlap=True)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    mesh = bpy.data.meshes.new(name)
    bm.to_mesh(mesh)
    bm.free()
    obj = bpy.data.objects.new(name, mesh)
    obj.location = Vector(loc)
    obj.rotation_euler = Euler(rot, 'XYZ')
    col.objects.link(obj)
    if mat:
        assign_mat(obj, mat)
    set_auto_smooth(obj)
    return obj


def add_torus(col, name, major_r, minor_r, loc, rot=(0, 0, 0), major_segs=32, minor_segs=14, mat=None):
    bpy.ops.mesh.primitive_torus_add(
        align='WORLD',
        location=loc,
        rotation=rot,
        major_segments=major_segs,
        minor_segments=minor_segs,
        major_radius=major_r,
        minor_radius=minor_r,
    )
    obj = bpy.context.active_object
    obj.name = name
    for c in list(obj.users_collection):
        c.objects.unlink(obj)
    col.objects.link(obj)
    if mat:
        assign_mat(obj, mat)
    set_auto_smooth(obj)
    return obj


def join_parts(parts, final_name, pivot_world):
    bpy.ops.object.select_all(action='DESELECT')
    for p in parts:
        p.select_set(True)
    bpy.context.view_layer.objects.active = parts[0]
    bpy.ops.object.join()
    obj = bpy.context.active_object
    obj.name = final_name

    # Apply transforms cleanly & place exact pivot at pivot_world
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
    pivot_vec = Vector(pivot_world)
    for v in obj.data.vertices:
        v.co -= pivot_vec
    obj.data.update()
    obj.location = pivot_vec
    obj.rotation_euler = (0.0, 0.0, 0.0)
    obj.scale = (1.0, 1.0, 1.0)

    # Consistent outward normals + auto-smooth
    bpy.ops.object.mode_set(mode='EDIT')
    bpy.ops.mesh.select_all(action='SELECT')
    bpy.ops.mesh.normals_make_consistent(inside=False)
    bpy.ops.object.mode_set(mode='OBJECT')
    set_auto_smooth(obj, 42.0)
    return obj


def make_empty(col, name, loc, rot=(0, 0, 0), parent=None, size=0.18):
    e = bpy.data.objects.new(name, None)
    e.empty_display_type = 'ARROWS'
    e.empty_display_size = size
    e.location = Vector(loc)
    e.rotation_euler = Euler(rot, 'XYZ')
    col.objects.link(e)
    if parent is not None:
        e.parent = parent
        e.matrix_parent_inverse = parent.matrix_world.inverted()
    return e


# ==============================================================================
# BUILD FAT CHUNKY KART WHEEL
# ==============================================================================

def build_kart_wheel(col, mats, name, center_world, radius, width):
    parts = []
    cx, cy, cz = center_world
    rot_x = (0.0, math.pi * 0.5, 0.0)  # Cylinder axis along X

    # Main fat rubber tire with generous rounded sidewall bevels
    tire = add_cyl(col, f"{name}_Tire", radius=radius, depth=width, loc=(cx, cy, cz), rot=rot_x, segs=28, mat=mats["rubber"], bevel=min(0.055, width * 0.24))
    parts.append(tire)

    # Deep recessed inner rim drum
    rim = add_cyl(col, f"{name}_Rim", radius=radius * 0.58, depth=width + 0.012, loc=(cx, cy, cz), rot=rot_x, segs=24, mat=mats["chrome"], bevel=0.015)
    parts.append(rim)

    # Outer colorful hubcap dome (facing outward on +X or -X)
    side_sign = 1.0 if cx >= 0 else -1.0
    hub = add_cyl(col, f"{name}_Hub", radius=radius * 0.36, depth=0.045, loc=(cx + side_sign * (width * 0.5 - 0.005), cy, cz), rot=rot_x, segs=20, mat=mats["rim_accent"], bevel=0.014)
    parts.append(hub)

    # Center chrome lug cap
    lug = add_cyl(col, f"{name}_Lug", radius=radius * 0.14, depth=0.032, loc=(cx + side_sign * (width * 0.5 + 0.014), cy, cz), rot=rot_x, segs=16, mat=mats["chrome"], bevel=0.008)
    parts.append(lug)

    # 5 cute radial rim spokes on outer face
    for k in range(5):
        ang = k * (2.0 * math.pi / 5.0)
        sy = cy + math.cos(ang) * (radius * 0.34)
        sz = cz + math.sin(ang) * (radius * 0.34)
        spoke = add_box(
            col, f"{name}_Spoke{k}",
            size=(0.03, radius * 0.42, 0.038),
            loc=(cx + side_sign * (width * 0.5 - 0.002), sy, sz),
            rot=(ang, 0.0, 0.0),
            mat=mats["chrome"], bevel=0.007, segs=1
        )
        parts.append(spoke)

    return join_parts(parts, name, center_world)


# ==============================================================================
# BUILD MAIN KART BODY
# ==============================================================================

def build_kart_body(col, mats):
    parts = []

    # 1. Low flat structural floor pan (Z: 0.14 .. 0.25)
    parts.append(add_box(col, "FloorPan", size=(0.94, 1.56, 0.11), loc=(0.0, 0.02, 0.195), mat=mats["metal_dark"], bevel=0.028, segs=2))

    # 2. Front & Rear solid axles connecting left/right wheels to chassis
    parts.append(add_cyl(col, "FrontAxle", radius=0.042, depth=1.08, loc=(0.0, -0.58, 0.24), rot=(0.0, math.pi * 0.5, 0.0), segs=16, mat=mats["metal_dark"], bevel=0.008))
    parts.append(add_cyl(col, "RearAxle", radius=0.052, depth=1.16, loc=(0.0, 0.58, 0.28), rot=(0.0, math.pi * 0.5, 0.0), segs=16, mat=mats["metal_dark"], bevel=0.008))

    # 3. Rounded front racing nose cone / hood (Mat_Kart_Paint — customizable!)
    parts.append(add_box(col, "FrontNose_Main", size=(0.74, 0.68, 0.30), loc=(0.0, -0.58, 0.36), rot=(math.radians(8.0), 0.0, 0.0), mat=mats["paint"], bevel=0.075, segs=3))
    parts.append(add_box(col, "FrontNose_Tip", size=(0.64, 0.28, 0.22), loc=(0.0, -0.84, 0.30), rot=(math.radians(14.0), 0.0, 0.0), mat=mats["paint"], bevel=0.065, segs=3))

    # Cream center racing stripe + front oval number badge
    parts.append(add_box(col, "NoseStripe", size=(0.18, 0.64, 0.03), loc=(0.0, -0.60, 0.505), rot=(math.radians(8.0), 0.0, 0.0), mat=mats["cream"], bevel=0.010, segs=2))
    parts.append(add_cyl(col, "FrontBadge", radius=0.125, depth=0.03, loc=(0.0, -0.87, 0.39), rot=(math.radians(66.0), 0.0, 0.0), segs=24, mat=mats["cream"], bevel=0.008))

    # 4. Chunky side pods (left & right between front and rear wheels — Mat_Kart_Paint!)
    for sx in (-0.50, 0.50):
        parts.append(add_box(col, f"SidePod_{sx}", size=(0.24, 0.78, 0.24), loc=(sx, 0.02, 0.32), mat=mats["paint"], bevel=0.060, segs=3))
        parts.append(add_box(col, f"SideStripe_{sx}", size=(0.03, 0.58, 0.065), loc=(sx + (0.115 if sx > 0 else -0.115), 0.02, 0.33), mat=mats["accent"], bevel=0.012, segs=2))

    # 5. Thick amusement-park rubber wrap-around bumpers (front + sides + rear)
    # Front bumper bar
    parts.append(add_box(col, "Bumper_Front", size=(1.16, 0.14, 0.14), loc=(0.0, -0.92, 0.22), mat=mats["rubber"], bevel=0.048, segs=3))
    # Rear bumper bar
    parts.append(add_box(col, "Bumper_Rear", size=(1.22, 0.14, 0.15), loc=(0.0, 0.90, 0.24), mat=mats["rubber"], bevel=0.048, segs=3))
    # Left & Right side bumper rails (spans X = ±0.65 -> 1.30m total width!)
    for sx in (-0.60, 0.60):
        parts.append(add_box(col, f"Bumper_Side_{sx}", size=(0.10, 0.86, 0.13), loc=(sx, 0.02, 0.23), mat=mats["rubber"], bevel=0.040, segs=3))
        # Chrome bumper mounts
        for sy in (-0.28, 0.28):
            parts.append(add_cyl(col, f"BumperMount_{sx}_{sy}", radius=0.028, depth=0.14, loc=(sx * 0.86, sy, 0.23), rot=(0.0, math.pi * 0.5, 0.0), segs=12, mat=mats["chrome"], bevel=0.006))

    # 6. Cute round glowing front headlights & rear taillights
    for sx in (-0.28, 0.28):
        parts.append(add_cyl(col, f"HeadlightHousing_{sx}", radius=0.088, depth=0.09, loc=(sx, -0.84, 0.42), rot=(math.pi * 0.5, 0.0, 0.0), segs=20, mat=mats["chrome"], bevel=0.018))
        parts.append(add_cyl(col, f"HeadlightLens_{sx}", radius=0.068, depth=0.03, loc=(sx, -0.885, 0.42), rot=(math.pi * 0.5, 0.0, 0.0), segs=20, mat=mats["headlight"], bevel=0.008))
        parts.append(add_box(col, f"Taillight_{sx}", size=(0.16, 0.05, 0.085), loc=(sx, 0.86, 0.48), mat=mats["taillight"], bevel=0.018, segs=2))

    # 7. Dashboard cowl & steering column base housing
    parts.append(add_box(col, "DashCowl", size=(0.52, 0.22, 0.24), loc=(0.0, -0.42, 0.54), rot=(math.radians(-18.0), 0.0, 0.0), mat=mats["paint"], bevel=0.052, segs=3))
    parts.append(add_cyl(col, "DashDial", radius=0.075, depth=0.03, loc=(0.0, -0.33, 0.62), rot=(math.radians(60.0), 0.0, 0.0), segs=20, mat=mats["dial"], bevel=0.008))
    parts.append(add_cyl(col, "SteerColumnShaft", radius=0.038, depth=0.38, loc=(0.0, -0.32, 0.64), rot=(math.radians(58.0), 0.0, 0.0), segs=16, mat=mats["metal_dark"], bevel=0.008))

    # Pedals (Gas & Brake) in footwell
    parts.append(add_box(col, "Pedal_L", size=(0.10, 0.04, 0.14), loc=(-0.18, -0.50, 0.29), rot=(math.radians(-22.0), 0.0, 0.0), mat=mats["chrome"], bevel=0.010, segs=2))
    parts.append(add_box(col, "Pedal_R", size=(0.10, 0.04, 0.14), loc=(0.18, -0.50, 0.29), rot=(math.radians(-22.0), 0.0, 0.0), mat=mats["chrome"], bevel=0.010, segs=2))

    # 8. Wide, plush bucket seat (interior clear width ~0.64m so chubby plushies never clip!)
    # Seat cushion bottom (top at Z = 0.42m)
    parts.append(add_box(col, "SeatBase", size=(0.68, 0.56, 0.14), loc=(0.0, 0.14, 0.32), mat=mats["seat"], bevel=0.048, segs=3))
    # Backrest (tilted back 14 deg)
    parts.append(add_box(col, "SeatBack", size=(0.66, 0.16, 0.56), loc=(0.0, 0.42, 0.58), rot=(math.radians(-14.0), 0.0, 0.0), mat=mats["seat"], bevel=0.055, segs=3))
    # Soft side bolsters
    for sx in (-0.33, 0.33):
        parts.append(add_box(col, f"SeatBolster_{sx}", size=(0.10, 0.44, 0.24), loc=(sx, 0.18, 0.42), mat=mats["seat"], bevel=0.036, segs=2))
    # Cute yellow headrest accent strip
    parts.append(add_box(col, "SeatHeadrestAccent", size=(0.36, 0.05, 0.10), loc=(0.0, 0.42, 0.78), rot=(math.radians(-14.0), 0.0, 0.0), mat=mats["accent"], bevel=0.016, segs=2))

    # 9. Rear engine deck & cute chunky spoiler wing
    parts.append(add_box(col, "RearEngineDeck", size=(0.82, 0.40, 0.28), loc=(0.0, 0.66, 0.40), mat=mats["paint"], bevel=0.055, segs=3))
    parts.append(add_box(col, "EngineBlock", size=(0.46, 0.26, 0.20), loc=(0.0, 0.68, 0.56), mat=mats["metal_dark"], bevel=0.025, segs=2))
    # Spoiler struts & chunky wing (top Z ≈ 0.90m)
    for sx in (-0.28, 0.28):
        parts.append(add_box(col, f"SpoilerStrut_{sx}", size=(0.06, 0.14, 0.28), loc=(sx, 0.78, 0.68), rot=(math.radians(-12.0), 0.0, 0.0), mat=mats["metal_dark"], bevel=0.012, segs=2))
    parts.append(add_box(col, "SpoilerWing", size=(1.04, 0.24, 0.08), loc=(0.0, 0.82, 0.84), rot=(math.radians(-10.0), 0.0, 0.0), mat=mats["paint"], bevel=0.028, segs=3))
    for sx in (-0.52, 0.52):
        parts.append(add_box(col, f"SpoilerEndplate_{sx}", size=(0.05, 0.30, 0.16), loc=(sx, 0.82, 0.84), mat=mats["accent"], bevel=0.014, segs=2))

    # 10. Dual stubby chrome exhaust pipes (`Kart_Exhaust_L/R`) pointing backward (+Y in Blender -> -Z in Unity)
    for sx in (-0.22, 0.22):
        parts.append(add_tapered_cyl(col, f"ExhaustPipe_{sx}", r1=0.055, r2=0.072, depth=0.34, loc=(sx, 0.82, 0.56), rot=(math.radians(78.0), 0.0, 0.0), segs=20, mat=mats["chrome"], bevel=0.010))
        parts.append(add_cyl(col, f"ExhaustHole_{sx}", radius=0.048, depth=0.03, loc=(sx, 0.985, 0.595), rot=(math.radians(78.0), 0.0, 0.0), segs=16, mat=mats["rubber"], bevel=0.004))

    return join_parts(parts, "Kart_Body", (0.0, 0.0, 0.0))


# ==============================================================================
# BUILD STEERING WHEEL (SEPARATE ROTATING OBJECT)
# ==============================================================================

def build_steering_wheel(col, mats, pivot_world):
    px, py, pz = pivot_world
    parts = []

    # Thick round steering wheel rim in XY plane of pivot (we'll tilt the pivot 58° so local Z is column spin axis!)
    rim = add_torus(col, "WheelRim", major_r=0.18, minor_r=0.034, loc=(0.0, 0.0, 0.0), rot=(0.0, 0.0, 0.0), major_segs=32, minor_segs=14, mat=mats["rubber"])
    parts.append(rim)

    # Center horn boss
    hub = add_cyl(col, "WheelHub", radius=0.068, depth=0.06, loc=(0.0, 0.0, 0.0), rot=(0.0, 0.0, 0.0), segs=20, mat=mats["accent"], bevel=0.015)
    parts.append(hub)

    # 3 sporty spokes connecting hub to rim
    for ang_deg in (0.0, 180.0, -90.0):
        rad = math.radians(ang_deg)
        sx = math.cos(rad) * 0.095
        sy = math.sin(rad) * 0.095
        spoke = add_box(col, f"WheelSpoke_{ang_deg}", size=(0.15, 0.038, 0.028), loc=(sx, sy, -0.005), rot=(0.0, 0.0, rad), mat=mats["chrome"], bevel=0.007, segs=1)
        parts.append(spoke)

    wheel_obj = join_parts(parts, "Kart_SteeringWheel", (0.0, 0.0, 0.0))
    return wheel_obj


# ==============================================================================
# MAIN ASSEMBLY, APPEND TO ASSET KIT, EXPORT FBX & RENDERS
# ==============================================================================

def build_plush_kart():
    reset_scene()
    mats = create_materials()

    col = bpy.data.collections.new("Plush_Kart")
    bpy.context.scene.collection.children.link(col)

    # Root at ground center (0, 0, 0)
    root = make_empty(col, "Plush_Kart", (0.0, 0.0, 0.0), size=0.35)

    # 1. Kart_Body
    body = build_kart_body(col, mats)
    body.parent = root

    # Body Anchors (children of Kart_Body)
    make_empty(col, "Anchor_Seat", (0.0, 0.14, 0.42), parent=body, size=0.20)
    make_empty(col, "Anchor_Foot_L", (-0.18, -0.44, 0.30), parent=body, size=0.14)
    make_empty(col, "Anchor_Foot_R", (0.18, -0.44, 0.30), parent=body, size=0.14)
    # Dual exhaust VFX anchors pointing backward (+Y in Blender -> -Z in Unity)
    make_empty(col, "Anchor_Exhaust_VFX_L", (-0.22, 1.00, 0.60), rot=(math.radians(78.0), 0.0, 0.0), parent=body, size=0.14)
    make_empty(col, "Anchor_Exhaust_VFX_R", (0.22, 1.00, 0.60), rot=(math.radians(78.0), 0.0, 0.0), parent=body, size=0.14)

    # 2. Steering Wheel Pivot (tilted 58° around X so local Z is the steering wheel spin axis!)
    wheel_pivot_pos = (0.0, -0.20, 0.77)
    steer_pivot = make_empty(col, "Kart_SteeringWheel_Pivot", wheel_pivot_pos, rot=(math.radians(58.0), 0.0, 0.0), parent=root, size=0.18)

    steer_wheel = build_steering_wheel(col, mats, wheel_pivot_pos)
    steer_wheel.parent = steer_pivot
    steer_wheel.location = (0.0, 0.0, 0.0)
    steer_wheel.rotation_euler = (0.0, 0.0, 0.0)

    # Hand grip anchors parented directly to Kart_SteeringWheel so paws turn with the wheel!
    make_empty(col, "Anchor_Hand_L", (-0.18, 0.02, 0.01), parent=steer_wheel, size=0.12)
    make_empty(col, "Anchor_Hand_R", (0.18, 0.02, 0.01), parent=steer_wheel, size=0.12)

    # 3. 4 Chunky Wheels (Front wheels under steering pivots, Rear wheels directly under root)
    # Note: In Blender -Y is forward, so +X is Left of driver? Wait: looking along -Y, Left is +X, Right is -X.
    # Match MiniBike convention: Anchor_Hand_L = -X in Unity (+X in Blender? No: FBX -Z forward, +Y up maps Blender -X -> Unity -X? Let's verify!).
    # In MiniBike: Wheel_FL at (-0.54, -0.58, 0.24) and Wheel_FR at (+0.54, -0.58, 0.24) — symmetric!
    fl_pos = (-0.54, -0.58, 0.24)
    fr_pos = (0.54, -0.58, 0.24)
    rl_pos = (-0.58, 0.58, 0.28)
    rr_pos = (0.58, 0.58, 0.28)

    fl_pivot = make_empty(col, "Wheel_FL_Pivot", fl_pos, parent=root, size=0.16)
    w_fl = build_kart_wheel(col, mats, "Wheel_FL", fl_pos, radius=0.24, width=0.20)
    w_fl.parent = fl_pivot
    w_fl.matrix_parent_inverse = fl_pivot.matrix_world.inverted()

    fr_pivot = make_empty(col, "Wheel_FR_Pivot", fr_pos, parent=root, size=0.16)
    w_fr = build_kart_wheel(col, mats, "Wheel_FR", fr_pos, radius=0.24, width=0.20)
    w_fr.parent = fr_pivot
    w_fr.matrix_parent_inverse = fr_pivot.matrix_world.inverted()

    w_rl = build_kart_wheel(col, mats, "Wheel_RL", rl_pos, radius=0.28, width=0.26)
    w_rl.parent = root
    w_rl.matrix_parent_inverse = root.matrix_world.inverted()

    w_rr = build_kart_wheel(col, mats, "Wheel_RR", rr_pos, radius=0.28, width=0.26)
    w_rr.parent = root
    w_rr.matrix_parent_inverse = root.matrix_world.inverted()

    bpy.context.view_layer.update()
    return col, root


def export_kart_fbx(kart_col):
    bpy.ops.object.select_all(action='DESELECT')
    for obj in kart_col.objects:
        obj.select_set(True)

    bpy.ops.export_scene.fbx(
        filepath=FBX_OUT,
        use_selection=True,
        apply_unit_scale=True,
        apply_scale_options='FBX_SCALE_ALL',
        axis_forward='-Z',
        axis_up='Y',
        object_types={'MESH', 'EMPTY'},
        use_mesh_modifiers=True,
        mesh_smooth_type='FACE',
        use_tspace=True,
        bake_space_transform=False,
    )
    print(f"[Plush_Kart] Exported FBX: {FBX_OUT}")


def setup_studio_and_render(out_png, cam_loc, cam_target):
    scene = bpy.context.scene
    scene.render.engine = 'BLENDER_EEVEE'
    scene.render.resolution_x = 1280
    scene.render.resolution_y = 720
    scene.render.image_settings.file_format = 'PNG'
    scene.render.filepath = out_png

    studio = bpy.data.collections.get("_Studio")
    if studio is None:
        studio = bpy.data.collections.new("_Studio")
        scene.collection.children.link(studio)

        # Studio backdrop floor
        floor_mat = make_mat("StudioFloor", "#E8E2D6", roughness=0.85, metallic=0.0)
        add_box(studio, "StudioFloor", size=(14.0, 14.0, 0.1), loc=(0.0, 0.0, -0.05), mat=floor_mat, bevel=0.0)

        # Warm key + cool fill lights
        key_data = bpy.data.lights.new("KeyLight", 'AREA')
        key_data.energy = 280.0
        key_data.size = 4.0
        key_data.color = (1.0, 0.96, 0.88)
        key_obj = bpy.data.objects.new("KeyLight", key_data)
        key_obj.location = (3.5, -3.5, 4.5)
        key_obj.rotation_euler = (Vector((0, 0, 0.5)) - key_obj.location).to_track_quat('-Z', 'Y').to_euler()
        studio.objects.link(key_obj)

        fill_data = bpy.data.lights.new("FillLight", 'AREA')
        fill_data.energy = 120.0
        fill_data.size = 5.0
        fill_data.color = (0.82, 0.90, 1.0)
        fill_obj = bpy.data.objects.new("FillLight", fill_data)
        fill_obj.location = (-4.0, -2.0, 3.0)
        fill_obj.rotation_euler = (Vector((0, 0, 0.5)) - fill_obj.location).to_track_quat('-Z', 'Y').to_euler()
        studio.objects.link(fill_obj)

        world = bpy.data.worlds.new("StudioWorld")
        scene.world = world
        world.use_nodes = True
        bg = world.node_tree.nodes.get("Background")
        if bg:
            bg.inputs["Color"].default_value = (0.72, 0.78, 0.86, 1.0)
            bg.inputs["Strength"].default_value = 0.75

    cam_obj = bpy.data.objects.get("StudioCam")
    if cam_obj is None:
        cam_data = bpy.data.cameras.new("StudioCam")
        cam_data.lens = 42.0
        cam_obj = bpy.data.objects.new("StudioCam", cam_data)
        studio.objects.link(cam_obj)
    cam_obj.location = Vector(cam_loc)
    cam_obj.rotation_euler = (Vector(cam_target) - cam_obj.location).to_track_quat('-Z', 'Y').to_euler()
    scene.camera = cam_obj

    bpy.ops.render.render(write_still=True)
    print(f"[Plush_Kart] Rendered: {out_png}")


def import_gira_for_scale_render():
    if not os.path.exists(GIRA_FBX_PATH):
        return []
    before = set(bpy.data.objects)
    bpy.ops.import_scene.fbx(filepath=GIRA_FBX_PATH)
    added = [o for o in bpy.data.objects if o not in before]
    roots = [o for o in added if o.parent is None]
    for r in roots:
        # Seat Gira right on Anchor_Seat (0, 0.14, 0.42) facing forward (-Y in Blender)
        r.location = Vector((0.0, 0.14, 0.28))
        r.rotation_euler = Euler((0.0, 0.0, math.pi), 'XYZ')
    # Apply Gira fur texture if present
    if os.path.exists(GIRA_TEX_PATH):
        img = bpy.data.images.load(GIRA_TEX_PATH, check_existing=True)
        for o in added:
            if o.type == 'MESH' and o.data.materials:
                for m in o.data.materials:
                    if m and m.use_nodes:
                        bsdf = m.node_tree.nodes.get("Principled BSDF")
                        if bsdf and not bsdf.inputs["Base Color"].is_linked:
                            tex = m.node_tree.nodes.new("ShaderNodeTexImage")
                            tex.image = img
                            m.node_tree.links.new(tex.outputs["Color"], bsdf.inputs["Base Color"])
    return added


def append_to_asset_kit(source_blend):
    if not os.path.exists(ASSET_KIT_BLEND):
        print(f"[Plush_Kart] AssetKit not found at {ASSET_KIT_BLEND}, skipping append.")
        return
    bpy.ops.wm.open_mainfile(filepath=ASSET_KIT_BLEND)
    old_col = bpy.data.collections.get("Plush_Kart")
    if old_col is not None:
        for obj in list(old_col.objects):
            bpy.data.objects.remove(obj, do_unlink=True)
        bpy.data.collections.remove(old_col)

    with bpy.data.libraries.load(source_blend, link=False) as (data_from, data_to):
        if "Plush_Kart" in data_from.collections:
            data_to.collections = ["Plush_Kart"]

    for col in data_to.collections:
        if col is not None:
            bpy.context.scene.collection.children.link(col)
    bpy.ops.wm.save_as_mainfile(filepath=ASSET_KIT_BLEND)
    print(f"[Plush_Kart] Appended Plush_Kart collection cleanly into {ASSET_KIT_BLEND}")


def main():
    print("=" * 72)
    print("PlushWorld: Generating Plush_Kart (Chunky Cartoon Racing Kart)")
    print("=" * 72)

    kart_col, root = build_plush_kart()

    # Save clean .blend (WITHOUT studio lights/Gira)
    bpy.ops.wm.save_as_mainfile(filepath=BLEND_OUT)
    print(f"[Plush_Kart] Saved Blend: {BLEND_OUT}")

    # Export clean FBX for Unity URP
    export_kart_fbx(kart_col)

    # Render 3/4 preview
    setup_studio_and_render(RENDER_34_OUT, cam_loc=(2.55, -2.55, 1.65), cam_target=(0.0, 0.0, 0.42))

    # Render Scale Check with Gira seated
    import_gira_for_scale_render()
    setup_studio_and_render(RENDER_SCALE_OUT, cam_loc=(2.75, -2.65, 1.75), cam_target=(0.0, 0.05, 0.58))

    # Append clean Plush_Kart into master PlushWorld_AssetKit.blend
    append_to_asset_kit(BLEND_OUT)

    print("=" * 72)
    print("SUCCESS: Plush_Kart.blend, Plush_Kart.fbx, and 2 renders ready!")
    print("=" * 72)


if __name__ == "__main__":
    main()
