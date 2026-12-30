"""
PlushWorld — Plush_MiniBike Vehicle Generator (Blender 5.x bpy)
================================================================
Creates a chunky, adorable Party-Animals-style playable mini-bike ("Plush_MiniBike")
engineered to the exact scale of PlushWorld's ~1.3m Active Ragdoll characters
(Gira, Bento, Dino, Pipoca, Tico).

Dimensions (Blender Z-up, -Y forward -> exports to Unity +Z forward, +Y up):
  - Length (Y): ~1.76m
  - Width  (X): ~0.85m (across handlebar grips)
  - Height (Z): ~1.05m (at handlebars), seat top at Z = 0.54m

Hierarchy & Exact Pivots (Scale = 1,1,1 on all objects):
  Plush_MiniBike (Root Empty at ground center 0, 0, 0)
    ├── Bike_Body (main cowling, seat, headlight, visor, taillight, engine, frame, swingarm, exhaust, footpegs)
    │     ├── Anchor_Seat         (0.00, +0.16, 0.54)
    │     ├── Anchor_Foot_L       (+0.30, +0.06, 0.37)
    │     ├── Anchor_Foot_R       (-0.30, +0.06, 0.37)
    │     └── Anchor_Exhaust_VFX  (-0.24, +0.78, 0.38)  (points backward along +Y -> Unity -Z)
    ├── Bike_Steering_Pivot (Empty at 0.00, -0.36, 0.72 tilted 20° rake around X)
    │     └── Bike_Handlebar_Fork (fork legs, clamps, front fender, handlebar, grips, levers, speedo)
    │           ├── Anchor_Hand_L  (left grip center)
    │           ├── Anchor_Hand_R  (right grip center)
    │           └── Wheel_Front    (pivot EXACTLY at front wheel axle center 0.00, -0.58, 0.28)
    └── Wheel_Rear (pivot EXACTLY at rear wheel axle center 0.00, +0.58, 0.28)

Outputs:
  - Blender/Vehicles/Plush_MiniBike.blend
  - Assets/Models/Vehicles/Plush_MiniBike.fbx (Unity URP ready)
  - Appends Plush_MiniBike collection into Art/PlushWorld_FactoryKit/PlushWorld_AssetKit.blend
  - Blender/renders/MiniBike_Preview_34.png
  - Blender/renders/MiniBike_ScaleCheck_Gira.png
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
BENTO_FBX_PATH = os.path.join(PROJECT_ROOT, "Assets", "Models", "Characters", "Bento_Bear.fbx")
BENTO_TEX_PATH = os.path.join(PROJECT_ROOT, "Assets", "Models", "Characters", "Textures", "Tex_Bento_Fur.png")

BLEND_OUT = os.path.join(VEHICLES_BLEND_DIR, "Plush_MiniBike.blend")
FBX_OUT = os.path.join(VEHICLES_FBX_DIR, "Plush_MiniBike.fbx")
RENDER_34_OUT = os.path.join(RENDERS_DIR, "MiniBike_Preview_34.png")
RENDER_SCALE_OUT = os.path.join(RENDERS_DIR, "MiniBike_ScaleCheck_Gira.png")

os.makedirs(VEHICLES_BLEND_DIR, exist_ok=True)
os.makedirs(VEHICLES_FBX_DIR, exist_ok=True)
os.makedirs(RENDERS_DIR, exist_ok=True)


# ==============================================================================
# HELPERS: SCENE, MATERIALS, SMOOTHING, BEVELS
# ==============================================================================

def hex_to_rgba(hex_str, alpha=1.0):
    hex_str = hex_str.lstrip("#")
    r = int(hex_str[0:2], 16) / 255.0
    g = int(hex_str[2:4], 16) / 255.0
    b = int(hex_str[4:6], 16) / 255.0
    # sRGB to linear for Blender Principled BSDF
    def s2l(c):
        return c / 12.92 if c <= 0.04045 else ((c + 0.055) / 1.055) ** 2.4
    return (s2l(r), s2l(g), s2l(b), alpha)


def make_mat(name, color_hex, roughness=0.5, metallic=0.0, emission_hex=None, emission_strength=0.0, alpha=1.0):
    mat = bpy.data.materials.get(name)
    if mat is None:
        mat = bpy.data.materials.new(name)
    mat.use_nodes = True
    nt = mat.node_tree
    bsdf = nt.nodes.get("Principled BSDF")
    bsdf.inputs["Base Color"].default_value = hex_to_rgba(color_hex, 1.0)
    bsdf.inputs["Roughness"].default_value = roughness
    bsdf.inputs["Metallic"].default_value = metallic
    if alpha < 1.0:
        bsdf.inputs["Alpha"].default_value = alpha
        if hasattr(mat, "blend_method"):
            mat.blend_method = 'BLEND'
    if emission_hex and emission_strength > 0.0:
        bsdf.inputs["Emission Color"].default_value = hex_to_rgba(emission_hex, 1.0)
        bsdf.inputs["Emission Strength"].default_value = emission_strength
    return mat


def create_materials():
    return {
        # Separate customizable paint material for per-player color swapping in Unity!
        "paint":      make_mat("Mat_Bike_Paint",          "#F2B538", roughness=0.32, metallic=0.08),
        "cream":      make_mat("Mat_Bike_AccentCream",    "#FAF2E1", roughness=0.45, metallic=0.0),
        "seat":       make_mat("Mat_Bike_Seat",           "#7D4A2A", roughness=0.78, metallic=0.0),
        "rubber":     make_mat("Mat_Bike_Rubber",         "#24272D", roughness=0.80, metallic=0.0),
        "metal_dark": make_mat("Mat_Bike_MetalDark",      "#3B424C", roughness=0.44, metallic=0.70),
        "chrome":     make_mat("Mat_Bike_Chrome",         "#D5DCE5", roughness=0.22, metallic=0.88),
        "rim_accent": make_mat("Mat_Bike_RimAccent",      "#E05342", roughness=0.36, metallic=0.22),
        "headlight":  make_mat("Mat_Bike_HeadlightGlow",  "#FFF4C8", roughness=0.15, metallic=0.0, emission_hex="#FFE8A3", emission_strength=4.8),
        "blinker":    make_mat("Mat_Bike_BlinkerAmber",   "#FFB02E", roughness=0.22, metallic=0.0, emission_hex="#FF9E1B", emission_strength=2.6),
        "taillight":  make_mat("Mat_Bike_TaillightGlow",  "#FF3232", roughness=0.20, metallic=0.0, emission_hex="#FF2222", emission_strength=4.8),
        "visor":      make_mat("Mat_Bike_Windshield",     "#9FD8F5", roughness=0.12, metallic=0.05, alpha=0.42),
        "spring":     make_mat("Mat_Bike_SpringCoral",    "#E8684A", roughness=0.38, metallic=0.18),
        "dial":       make_mat("Mat_Bike_SpeedoDial",     "#F4EFE2", roughness=0.40, metallic=0.0, emission_hex="#FFF8E0", emission_strength=0.6),
    }


def reset_scene():
    bpy.ops.wm.read_factory_settings(use_empty=True)


def set_auto_smooth(obj, angle_deg=42.0):
    mesh = obj.data
    if hasattr(mesh, "polygons"):
        mesh.polygons.foreach_set("use_smooth", [True] * len(mesh.polygons))
    if hasattr(mesh, "use_auto_smooth"):
        mesh.use_auto_smooth = True
        mesh.auto_smooth_angle = math.radians(angle_deg)
    mesh.update()


def finalize_mesh(obj, bevel_width=0.0, bevel_segs=2, subsurf=0, recalc_normals=True):
    bpy.context.view_layer.objects.active = obj
    obj.select_set(True)
    if bevel_width > 0.0:
        mod = obj.modifiers.new("Bevel", 'BEVEL')
        mod.width = bevel_width
        mod.segments = bevel_segs
        mod.limit_method = 'ANGLE'
        mod.angle_limit = math.radians(32.0)
        mod.harden_normals = False
        bpy.ops.object.modifier_apply(modifier=mod.name)
    if subsurf > 0:
        mod = obj.modifiers.new("Subsurf", 'SUBSURF')
        mod.levels = subsurf
        mod.render_levels = subsurf
        bpy.ops.object.modifier_apply(modifier=mod.name)
    if recalc_normals:
        bpy.ops.object.mode_set(mode='EDIT')
        bpy.ops.mesh.select_all(action='SELECT')
        bpy.ops.mesh.normals_make_consistent(inside=False)
        bpy.ops.object.mode_set(mode='OBJECT')
    set_auto_smooth(obj)
    obj.select_set(False)
    return obj


def assign_mat(obj, mat):
    obj.data.materials.clear()
    obj.data.materials.append(mat)
    return obj


def add_mesh_from_bmesh(name, bm, mat, col):
    mesh = bpy.data.meshes.new(name)
    bm.to_mesh(mesh)
    bm.free()
    obj = bpy.data.objects.new(name, mesh)
    col.objects.link(obj)
    assign_mat(obj, mat)
    return obj


def make_box(name, size, loc, rot_deg, mat, col, bevel=0.015, segs=3, subsurf=0):
    bm = bmesh.new()
    bmesh.ops.create_cube(bm, size=1.0)
    bmesh.ops.scale(bm, vec=Vector(size), verts=bm.verts)
    obj = add_mesh_from_bmesh(name, bm, mat, col)
    obj.location = Vector(loc)
    obj.rotation_euler = Euler([math.radians(a) for a in rot_deg], 'XYZ')
    bpy.context.view_layer.update()
    finalize_mesh(obj, bevel_width=bevel, bevel_segs=segs, subsurf=subsurf)
    return obj


def make_cyl(name, radius, depth, loc, rot_deg, mat, col, verts=28, bevel=0.008, segs=2, radius2=None):
    bm = bmesh.new()
    r2 = radius if radius2 is None else radius2
    bmesh.ops.create_cone(
        bm,
        cap_ends=True,
        cap_tris=False,
        segments=verts,
        radius1=radius,
        radius2=r2,
        depth=depth,
    )
    obj = add_mesh_from_bmesh(name, bm, mat, col)
    obj.location = Vector(loc)
    obj.rotation_euler = Euler([math.radians(a) for a in rot_deg], 'XYZ')
    bpy.context.view_layer.update()
    finalize_mesh(obj, bevel_width=bevel, bevel_segs=segs)
    return obj


def make_sphere(name, scale, loc, rot_deg, mat, col, u_segs=28, v_segs=18):
    bm = bmesh.new()
    bmesh.ops.create_uvsphere(bm, u_segments=u_segs, v_segments=v_segs, radius=1.0)
    bmesh.ops.scale(bm, vec=Vector(scale), verts=bm.verts)
    obj = add_mesh_from_bmesh(name, bm, mat, col)
    obj.location = Vector(loc)
    obj.rotation_euler = Euler([math.radians(a) for a in rot_deg], 'XYZ')
    bpy.context.view_layer.update()
    finalize_mesh(obj, bevel_width=0.0)
    return obj


def make_tube_along_points(name, points, radius, mat, col, radial_segs=18, cap=True):
    """Creates a smooth rounded chunky pipe/tube following a 3D polyline with mitered rings."""
    pts = [Vector(p) for p in points]
    bm = bmesh.new()
    rings = []
    for idx, p in enumerate(pts):
        if idx == 0:
            tangent = (pts[1] - pts[0]).normalized()
        elif idx == len(pts) - 1:
            tangent = (pts[-1] - pts[-2]).normalized()
        else:
            t1 = (pts[idx] - pts[idx - 1]).normalized()
            t2 = (pts[idx + 1] - pts[idx]).normalized()
            tangent = (t1 + t2).normalized()
            if tangent.length < 1e-4:
                tangent = t1

        up_ref = Vector((0, 0, 1)) if abs(tangent.z) < 0.92 else Vector((1, 0, 0))
        side_a = tangent.cross(up_ref).normalized()
        side_b = tangent.cross(side_a).normalized()

        r_local = radius if isinstance(radius, (int, float)) else radius[idx]
        ring = []
        for s in range(radial_segs):
            ang = (2.0 * math.pi * s) / radial_segs
            vpos = p + (side_a * math.cos(ang) + side_b * math.sin(ang)) * r_local
            ring.append(bm.verts.new(vpos))
        rings.append(ring)

    for i in range(len(rings) - 1):
        r0, r1 = rings[i], rings[i + 1]
        for s in range(radial_segs):
            sn = (s + 1) % radial_segs
            bm.faces.new((r0[s], r0[sn], r1[sn], r1[s]))

    if cap and len(rings) >= 2:
        bm.faces.new(list(reversed(rings[0])))
        bm.faces.new(rings[-1])

    obj = add_mesh_from_bmesh(name, bm, mat, col)
    finalize_mesh(obj, bevel_width=0.0)
    return obj


def make_curved_fender(name, wheel_center, radius, width, thickness, start_deg, end_deg, mat, col, segs=22):
    """Builds a chunky curved mudguard hugging a wheel in the YZ plane (centered on X=0)."""
    bm = bmesh.new()
    cx, cy, cz = wheel_center
    r_in = radius
    r_out = radius + thickness
    half_w = width * 0.5
    rings = []

    for i in range(segs + 1):
        t = i / segs
        ang = math.radians(start_deg + (end_deg - start_deg) * t)
        # 0 deg = straight up (+Z), +90 deg = forward (-Y), -90 deg = back (+Y)
        ny = -math.sin(ang)
        nz = math.cos(ang)
        # Gently taper ends for cute cartoon look
        w_scale = 0.86 + 0.14 * math.sin(t * math.pi)
        hw = half_w * w_scale

        # Rounded 6-point cross section (inner-L, inner-R, outer-R-low, outer-R-top, outer-L-top, outer-L-low)
        ring = [
            bm.verts.new((cx - hw,       cy + ny * r_in,            cz + nz * r_in)),
            bm.verts.new((cx + hw,       cy + ny * r_in,            cz + nz * r_in)),
            bm.verts.new((cx + hw,       cy + ny * (r_in + thickness * 0.65), cz + nz * (r_in + thickness * 0.65))),
            bm.verts.new((cx + hw * 0.72, cy + ny * r_out,          cz + nz * r_out)),
            bm.verts.new((cx - hw * 0.72, cy + ny * r_out,          cz + nz * r_out)),
            bm.verts.new((cx - hw,       cy + ny * (r_in + thickness * 0.65), cz + nz * (r_in + thickness * 0.65))),
        ]
        rings.append(ring)

    n = len(rings[0])
    for i in range(segs):
        r0, r1 = rings[i], rings[i + 1]
        for k in range(n):
            kn = (k + 1) % n
            bm.faces.new((r0[k], r0[kn], r1[kn], r1[k]))
    bm.faces.new(list(reversed(rings[0])))
    bm.faces.new(rings[-1])

    obj = add_mesh_from_bmesh(name, bm, mat, col)
    finalize_mesh(obj, bevel_width=0.008, bevel_segs=2)
    return obj


def join_parts_with_pivot(name, parts, pivot_world, col):
    """Joins a list of mesh objects into one single clean mesh with origin at pivot_world, Scale=(1,1,1), Rot=(0,0,0)."""
    bpy.ops.object.select_all(action='DESELECT')
    for p in parts:
        p.select_set(True)
    bpy.context.view_layer.objects.active = parts[0]
    bpy.ops.object.join()
    obj = bpy.context.view_layer.objects.active
    obj.name = name
    obj.data.name = f"{name}_Mesh"

    # Apply transforms first to world origin, then move origin cleanly to pivot_world
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
    pv = Vector(pivot_world)
    obj.data.transform(Matrix.Translation(-pv))
    obj.location = pv
    obj.rotation_euler = (0.0, 0.0, 0.0)
    obj.scale = (1.0, 1.0, 1.0)

    # Consistent outward normals + Smart UV unwrap for clean Unity lighting/baking
    bpy.ops.object.mode_set(mode='EDIT')
    bpy.ops.mesh.select_all(action='SELECT')
    bpy.ops.mesh.normals_make_consistent(inside=False)
    bpy.ops.uv.smart_project(angle_limit=math.radians(66.0), island_margin=0.015)
    bpy.ops.object.mode_set(mode='OBJECT')
    set_auto_smooth(obj)
    obj.select_set(False)
    return obj


def make_empty(name, loc, rot_deg, col, display_size=0.14):
    emp = bpy.data.objects.new(name, None)
    emp.empty_display_type = 'ARROWS'
    emp.empty_display_size = display_size
    emp.location = Vector(loc)
    emp.rotation_euler = Euler([math.radians(a) for a in rot_deg], 'XYZ')
    emp.scale = (1.0, 1.0, 1.0)
    col.objects.link(emp)
    return emp


def parent_keep_world(child, parent):
    bpy.context.view_layer.update()
    world_mtx = child.matrix_world.copy()
    parent_inv = parent.matrix_world.inverted()
    child.parent = parent
    child.matrix_parent_inverse = Matrix.Identity(4)
    child.matrix_basis = parent_inv @ world_mtx
    bpy.context.view_layer.update()


# ==============================================================================
# PART BUILDERS: FAT CHUNKY WHEELS, STEERING FORK, RETRO TOY BODY
# ==============================================================================

def build_chunky_wheel(name, center_world, outer_radius, width, mats, col, add_sprocket=False):
    """
    Builds a fat, super-chunky Party-Animals-style scooter/racer wheel centered at center_world
    with its pivot EXACTLY at center_world so rotating around local X spins cleanly!
    """
    cx, cy, cz = center_world
    parts = []

    # 1. Fat rounded tire built as a smooth revolved cross-section around X axis
    bm = bmesh.new()
    rim_r = outer_radius * 0.56
    half_w = width * 0.5
    # Chunky rounded tire profile (u = axial X, r = radial distance from axle)
    profile = [
        (-half_w * 0.80, rim_r),
        (-half_w * 0.96, rim_r + (outer_radius - rim_r) * 0.30),
        (-half_w * 1.00, rim_r + (outer_radius - rim_r) * 0.62),
        (-half_w * 0.88, rim_r + (outer_radius - rim_r) * 0.90),
        (-half_w * 0.54, outer_radius * 0.992),
        ( 0.0,           outer_radius),
        ( half_w * 0.54, outer_radius * 0.992),
        ( half_w * 0.88, rim_r + (outer_radius - rim_r) * 0.90),
        ( half_w * 1.00, rim_r + (outer_radius - rim_r) * 0.62),
        ( half_w * 0.96, rim_r + (outer_radius - rim_r) * 0.30),
        ( half_w * 0.80, rim_r),
    ]
    segs = 36
    rings = []
    for i in range(segs):
        ang = (2.0 * math.pi * i) / segs
        ca, sa = math.cos(ang), math.sin(ang)
        ring = [bm.verts.new((cx + px, cy + ca * pr, cz + sa * pr)) for (px, pr) in profile]
        rings.append(ring)

    n_p = len(profile)
    for i in range(segs):
        r0, r1 = rings[i], rings[(i + 1) % segs]
        for k in range(n_p - 1):
            bm.faces.new((r0[k], r0[k + 1], r1[k + 1], r1[k]))
    tire = add_mesh_from_bmesh(f"{name}_Tire", bm, mats["rubber"], col)
    finalize_mesh(tire)
    parts.append(tire)

    # 2. Cute chunky stylized rubber tread lugs around the tire circumference (16 lugs)
    for i in range(16):
        ang_deg = i * (360.0 / 16.0)
        ang = math.radians(ang_deg)
        r_lug = outer_radius - 0.011
        ly = cy + math.cos(ang) * r_lug
        lz = cz + math.sin(ang) * r_lug
        lug = make_box(
            f"{name}_Lug_{i}",
            (width * 0.54, 0.020, 0.044),
            (cx, ly, lz),
            (ang_deg, 0, 0),
            mats["rubber"], col, bevel=0.005, segs=2
        )
        parts.append(lug)

    # 3. Sporty coral/red outer rim lip rings on both sides
    for side in (-1.0, 1.0):
        lip = make_cyl(
            f"{name}_RimLip_{side}",
            rim_r * 1.06, 0.028,
            (cx + side * (half_w * 0.72), cy, cz),
            (0, 90, 0), mats["rim_accent"], col, verts=32, bevel=0.008
        )
        parts.append(lip)

    # 4. Inner metallic rim drum + hub core
    drum = make_cyl(
        f"{name}_RimDrum",
        rim_r * 0.94, width * 0.78,
        (cx, cy, cz), (0, 90, 0),
        mats["metal_dark"], col, verts=28, bevel=0.006
    )
    parts.append(drum)

    # 5. 5 Chunky chrome spokes on both sides
    for k in range(5):
        ang_deg = k * 72.0
        ang = math.radians(ang_deg)
        spoke_r = rim_r * 0.48
        sy = cy + math.cos(ang) * spoke_r
        sz = cz + math.sin(ang) * spoke_r
        spoke = make_box(
            f"{name}_Spoke_{k}",
            (width * 0.80, rim_r * 0.78, 0.042),
            (cx, sy, sz),
            (ang_deg, 0, 0),
            mats["chrome"], col, bevel=0.010, segs=2
        )
        parts.append(spoke)

    # 6. Central chunky chrome hub + axle nuts protruding slightly into fork/swingarm
    hub = make_cyl(
        f"{name}_Hub",
        0.058, width + 0.06,
        (cx, cy, cz), (0, 90, 0),
        mats["chrome"], col, verts=24, bevel=0.012
    )
    parts.append(hub)

    # 7. Brake rotor (left side) + optional rear drive sprocket (left side)
    rotor = make_cyl(
        f"{name}_BrakeRotor",
        rim_r * 0.78, 0.014,
        (cx + half_w * 0.88, cy, cz), (0, 90, 0),
        mats["chrome"], col, verts=24, bevel=0.003
    )
    parts.append(rotor)

    if add_sprocket:
        sprocket = make_cyl(
            f"{name}_Sprocket",
            rim_r * 0.82, 0.016,
            (cx - half_w * 0.88, cy, cz), (0, 90, 0),
            mats["metal_dark"], col, verts=24, bevel=0.003
        )
        parts.append(sprocket)

    return join_parts_with_pivot(name, parts, center_world, col)


def build_steering_fork_and_handlebars(steering_pivot_world, front_wheel_center, mats, col):
    """
    Builds Bike_Handlebar_Fork (fork legs, upper/lower triple clamps, front fender + struts,
    swept-back chunky chrome handlebars, rubber grips, brake levers, round retro speedometer).
    Returns (fork_obj, hand_l_world, hand_r_world).
    """
    px, py, pz = steering_pivot_world
    fx, fy, fz = front_wheel_center
    rake_rad = math.radians(20.0)
    # Unit direction along steering column (down-forward and up-back)
    axis_up = Vector((0.0, math.sin(rake_rad), math.cos(rake_rad)))
    axis_fwd = Vector((0.0, -math.cos(rake_rad), math.sin(rake_rad)))

    parts = []

    # 1. Steering stem tube connecting lower and upper clamps (tilted -20 deg X = real rake, top back / bottom forward!)
    stem = make_cyl(
        "Fork_Stem", 0.040, 0.28,
        (px, py, pz), (-20.0, 0, 0),
        mats["metal_dark"], col, verts=20, bevel=0.008
    )
    parts.append(stem)

    # 2. Upper & Lower chunky triple clamps aligned perpendicular to steering rake (-20 deg X)
    lower_clamp_pos = Vector(steering_pivot_world) - axis_up * 0.10 + axis_fwd * 0.04
    upper_clamp_pos = Vector(steering_pivot_world) + axis_up * 0.12 + axis_fwd * 0.04
    for tag, cpos in [("Lower", lower_clamp_pos), ("Upper", upper_clamp_pos)]:
        clamp = make_box(
            f"Fork_Clamp_{tag}",
            (0.40, 0.11, 0.046),
            cpos, (-20.0, 0, 0),
            mats["metal_dark"], col, bevel=0.014, segs=3
        )
        parts.append(clamp)

    # 3. Twin chunky fork legs running cleanly from upper clamp straight into Wheel_Front axle!
    fork_x = 0.165
    for side in (-1.0, 1.0):
        top_pt = upper_clamp_pos + Vector((side * fork_x, 0, 0)) + axis_up * 0.03
        mid_pt = lower_clamp_pos + Vector((side * fork_x, 0, 0)) - axis_up * 0.12
        bot_pt = Vector((side * fork_x, fy, fz))
        # Upper shiny chrome stanchion
        upper_leg = make_tube_along_points(f"Fork_Upper_{side}", [top_pt, mid_pt], 0.030, mats["chrome"], col, radial_segs=18)
        parts.append(upper_leg)
        # Chunky lower fork slider painted in dark metal + axle cap
        lower_leg = make_tube_along_points(f"Fork_Lower_{side}", [mid_pt, bot_pt], 0.040, mats["metal_dark"], col, radial_segs=18)
        parts.append(lower_leg)
        axle_cap = make_cyl(
            f"Fork_AxleCap_{side}", 0.044, 0.046,
            (side * fork_x, fy, fz), (0, 90, 0),
            mats["chrome"], col, verts=20, bevel=0.010
        )
        parts.append(axle_cap)

    # 4. Short chunky painted front fender hugging Wheel_Front + twin mounting struts
    fender = make_curved_fender(
        "Front_Fender", front_wheel_center,
        radius=0.305, width=0.27, thickness=0.034,
        start_deg=-26.0, end_deg=56.0,
        mat=mats["paint"], col=col, segs=20
    )
    parts.append(fender)
    # Cream racing center stripe on front fender
    fender_stripe = make_curved_fender(
        "Front_Fender_Stripe", front_wheel_center,
        radius=0.336, width=0.075, thickness=0.008,
        start_deg=-22.0, end_deg=52.0,
        mat=mats["cream"], col=col, segs=18
    )
    parts.append(fender_stripe)
    for side in (-1.0, 1.0):
        strut = make_tube_along_points(
            f"Fender_Strut_{side}",
            [(side * 0.16, fy, fz), (side * 0.135, fy - 0.06, fz + 0.30)],
            0.014, mats["metal_dark"], col, radial_segs=12
        )
        parts.append(strut)

    # 5. Handlebar risers + wide swept-back chunky chrome handlebar
    riser_base = upper_clamp_pos + axis_up * 0.04
    hbar_center = riser_base + Vector((0.0, 0.02, 0.085))
    for side in (-1.0, 1.0):
        riser = make_cyl(
            f"HBar_Riser_{side}", 0.024, 0.095,
            riser_base + Vector((side * 0.065, 0.01, 0.042)), (15.0, 0, 0),
            mats["chrome"], col, verts=16, bevel=0.006
        )
        parts.append(riser)

    # Wide ergonomic grips swept back at X = +-0.33m, Y = -0.13m, Z = 0.96m (perfect reach for 1.3m plushies!)
    hand_l_world = Vector((+0.33, -0.13, 0.96))
    hand_r_world = Vector((-0.33, -0.13, 0.96))

    bar_pts = [
        Vector((-0.41, -0.105, 0.96)),
        Vector((-0.25, -0.160, 0.96)),
        Vector((-0.14, -0.235, 0.93)),
        hbar_center,
        Vector((+0.14, -0.235, 0.93)),
        Vector((+0.25, -0.160, 0.96)),
        Vector((+0.41, -0.105, 0.96)),
    ]
    hbar = make_tube_along_points("Handlebar_Tube", bar_pts, 0.022, mats["chrome"], col, radial_segs=18)
    parts.append(hbar)

    # 6. Fat ribbed rubber grips + chrome bar-end caps + cute brake levers
    for side, sfx in [(+1.0, "L"), (-1.0, "R")]:
        grip_p0 = Vector((side * 0.26, -0.156, 0.96))
        grip_p1 = Vector((side * 0.40, -0.108, 0.96))
        grip = make_tube_along_points(f"Grip_{sfx}", [grip_p0, grip_p1], 0.036, mats["rubber"], col, radial_segs=20)
        parts.append(grip)
        # Cute grip flange ring on inner side
        flange_pos = grip_p0 + (grip_p1 - grip_p0).normalized() * 0.012
        flange = make_tube_along_points(
            f"Grip_Flange_{sfx}",
            [flange_pos - (grip_p1 - grip_p0).normalized() * 0.010, flange_pos + (grip_p1 - grip_p0).normalized() * 0.010],
            0.045, mats["rubber"], col, radial_segs=20
        )
        parts.append(flange)
        # Rounded chrome bar-end cap
        cap = make_sphere(f"Grip_Cap_{sfx}", (0.034, 0.034, 0.034), grip_p1 + Vector((side * 0.014, 0.005, 0)), (0, 0, 0), mats["chrome"], col, u_segs=18, v_segs=12)
        parts.append(cap)
        # Chunky brake lever forward of grip
        lever = make_tube_along_points(
            f"Brake_Lever_{sfx}",
            [grip_p0 + Vector((0, -0.045, -0.008)), grip_p0 + Vector((side * 0.11, -0.052, -0.014))],
            0.010, mats["chrome"], col, radial_segs=12
        )
        parts.append(lever)

    # 7. Cute chunky round Speedometer dial centered on the handlebar clamp!
    speedo_pos = hbar_center + Vector((0.0, -0.055, 0.055))
    speedo_case = make_cyl("Speedo_Case", 0.068, 0.052, speedo_pos, (38.0, 0, 0), mats["chrome"], col, verts=24, bevel=0.010)
    parts.append(speedo_case)
    speedo_face = make_cyl("Speedo_Face", 0.056, 0.010, speedo_pos + Vector((0.0, 0.018, 0.022)), (38.0, 0, 0), mats["dial"], col, verts=24, bevel=0.002)
    parts.append(speedo_face)
    # Little red speedometer needle
    needle = make_box("Speedo_Needle", (0.009, 0.036, 0.006), speedo_pos + Vector((0.010, 0.024, 0.026)), (38.0, 0, -35.0), mats["rim_accent"], col, bevel=0.002)
    parts.append(needle)

    # 8. Big cute round retro Headlight + curved short transparent Windscreen mounted on the front fork!
    hl_pos = Vector((0.0, -0.52, 0.78))
    hl_bucket = make_sphere("Headlight_Bucket", (0.145, 0.135, 0.145), hl_pos + Vector((0, 0.03, 0)), (0, 0, 0), mats["paint"], col)
    parts.append(hl_bucket)
    hl_bezel = make_cyl("Headlight_Bezel", 0.145, 0.055, hl_pos + Vector((0, -0.045, 0)), (90.0, 0, 0), mats["chrome"], col, verts=30, bevel=0.014)
    parts.append(hl_bezel)
    hl_lens = make_sphere("Headlight_Lens", (0.125, 0.045, 0.125), hl_pos + Vector((0, -0.068, 0)), (0, 0, 0), mats["headlight"], col)
    parts.append(hl_lens)

    # Cute twin amber turn signal nubs flanking the headlight
    for side in (-1.0, 1.0):
        stalk = make_cyl(f"TurnStalk_{side}", 0.014, 0.075, (side * 0.17, -0.49, 0.77), (0, 90, 0), mats["metal_dark"], col, verts=12, bevel=0.003)
        parts.append(stalk)
        blinker = make_sphere(f"TurnLens_{side}", (0.034, 0.042, 0.034), (side * 0.21, -0.50, 0.77), (0, 0, 0), mats["blinker"], col, u_segs=16, v_segs=12)
        parts.append(blinker)

    # Short curved transparent mini-windscreen above headlight
    visor_bm = bmesh.new()
    v_rings = []
    for i in range(13):
        t = i / 12.0
        ang = math.radians(-58.0 + 116.0 * t)
        vx = math.sin(ang) * 0.21
        vy_base = -0.49 + (1.0 - math.cos(ang)) * 0.12
        # 2 vertical rows (bottom near headlight, top curved back slightly)
        v_bot_out = visor_bm.verts.new((vx, vy_base - 0.012, 0.89))
        v_bot_in  = visor_bm.verts.new((vx, vy_base + 0.008, 0.89))
        top_z = 1.06 - 0.032 * (abs(ang) / math.radians(58.0)) ** 2
        v_top_out = visor_bm.verts.new((vx * 0.90, vy_base + 0.080, top_z))
        v_top_in  = visor_bm.verts.new((vx * 0.90, vy_base + 0.100, top_z))
        v_rings.append((v_bot_out, v_bot_in, v_top_in, v_top_out))

    for i in range(len(v_rings) - 1):
        a, b = v_rings[i], v_rings[i + 1]
        for k in range(4):
            kn = (k + 1) % 4
            visor_bm.faces.new((a[k], a[kn], b[kn], b[k]))
    visor_bm.faces.new(list(reversed(v_rings[0])))
    visor_bm.faces.new(v_rings[-1])
    visor = add_mesh_from_bmesh("Mini_Windscreen", visor_bm, mats["visor"], col)
    finalize_mesh(visor, bevel_width=0.004, bevel_segs=2)
    parts.append(visor)

    # Small dark mounting brackets joining windscreen cleanly to fork clamps
    for side in (-1.0, 1.0):
        vb = make_tube_along_points(
            f"Visor_Mount_{side}",
            [(side * 0.11, -0.36, 0.84), (side * 0.12, -0.45, 0.92)],
            0.013, mats["metal_dark"], col, radial_segs=10
        )
        parts.append(vb)

    fork_obj = join_parts_with_pivot("Bike_Handlebar_Fork", parts, steering_pivot_world, col)
    return fork_obj, hand_l_world, hand_r_world


def build_bike_body(rear_wheel_center, steering_pivot_world, mats, col):
    """
    Builds Bike_Body (sculpted rounded cowling/tank in Mat_Bike_Paint, cream stripes,
    wide comfy matte saddle at Z=0.54m, chunky engine + cooling fins, tubular chassis,
    swingarm, twin rear coil shocks, side chunky metallic exhaust, wide footpegs,
    rear fender, grab bar, and emissive red taillight).
    Returns (body_obj, anchors_dict).
    """
    parts = []
    rx, ry, rz = rear_wheel_center

    # 1. Sculpted Retro-Arcade Main Body Cowling & Fuel Tank (Mat_Bike_Paint!)
    # Sleek chunky teardrop fuel tank in front of the seat (Z = 0.56..0.77, Y = -0.34..+0.06)
    tank = make_sphere("Body_FuelTank", (0.215, 0.265, 0.140), (0.0, -0.15, 0.65), (-10.0, 0, 0), mats["paint"], col, u_segs=32, v_segs=20)
    parts.append(tank)

    # Clean dark-metal steering head tube tucked cleanly between the upper and lower triple clamps (-20 deg rake)
    head_tube = make_cyl("Frame_HeadTube", 0.054, 0.17, (0.0, -0.36, 0.72), (-20.0, 0, 0), mats["metal_dark"], col, verts=22, bevel=0.010)
    parts.append(head_tube)

    # Chunky chrome fuel cap on top of tank
    fuel_cap = make_cyl("Fuel_Cap", 0.048, 0.026, (0.0, -0.15, 0.785), (-10.0, 0, 0), mats["chrome"], col, verts=22, bevel=0.008)
    parts.append(fuel_cap)

    # Rounded retro side fairing cheeks & under-seat body shell (classic chunky Vespa/Monkey-bike vibe!)
    main_shell = make_box("Body_MainShell", (0.44, 0.78, 0.24), (0.0, 0.15, 0.48), (0, 0, 0), mats["paint"], col, bevel=0.095, segs=4)
    parts.append(main_shell)

    # Chunky rounded rear tail cowl curving cleanly above Wheel_Rear
    tail_cowl = make_sphere("Body_TailCowl", (0.235, 0.34, 0.155), (0.0, 0.48, 0.51), (10.0, 0, 0), mats["paint"], col, u_segs=30, v_segs=18)
    parts.append(tail_cowl)

    # Cream retro racing stripe wrapping tank & side panels
    tank_stripe = make_sphere("Body_TankStripe", (0.068, 0.270, 0.144), (0.0, -0.15, 0.654), (-10.0, 0, 0), mats["cream"], col, u_segs=24, v_segs=16)
    parts.append(tank_stripe)
    for side in (-1.0, 1.0):
        side_panel = make_box(
            f"Body_SideAccent_{side}",
            (0.036, 0.42, 0.105),
            (side * 0.215, 0.18, 0.485),
            (0, 0, 0),
            mats["cream"], col, bevel=0.016, segs=3
        )
        parts.append(side_panel)

    # 2. Wide, Low, Plush-Friendly Saddle Seat (top surface right at Z = 0.55m!)
    seat_base = make_box("Seat_MainCushion", (0.42, 0.54, 0.13), (0.0, 0.18, 0.545), (-3.0, 0, 0), mats["seat"], col, bevel=0.056, segs=4)
    parts.append(seat_base)
    # Slightly raised comfy rear lip on saddle so chubby plushies stay snug!
    seat_back = make_sphere("Seat_RearBolster", (0.20, 0.14, 0.08), (0.0, 0.40, 0.585), (0, 0, 0), mats["seat"], col, u_segs=24, v_segs=14)
    parts.append(seat_back)
    # Decorative padded tuck-and-roll ribs across the seat
    for idx, ry_off in enumerate([-0.02, 0.08, 0.18, 0.28]):
        rib = make_cyl(f"Seat_Rib_{idx}", 0.024, 0.34, (0.0, ry_off, 0.602), (0, 90, 0), mats["seat"], col, verts=16, bevel=0.008)
        parts.append(rib)

    # Cute chrome passenger grab bar looping behind the seat
    grab_pts = [
        (-0.16, 0.44, 0.56),
        (-0.17, 0.56, 0.59),
        (-0.10, 0.64, 0.61),
        ( 0.00, 0.66, 0.615),
        (+0.10, 0.64, 0.61),
        (+0.17, 0.56, 0.59),
        (+0.16, 0.44, 0.56),
    ]
    grab_bar = make_tube_along_points("Rear_GrabBar", grab_pts, 0.019, mats["chrome"], col, radial_segs=16)
    parts.append(grab_bar)

    # 3. Chunky Toy Engine Block + Cooling Fins + Steel Cradle Frame
    engine_core = make_box("Engine_Block", (0.30, 0.36, 0.25), (0.0, -0.06, 0.31), (0, 0, 0), mats["metal_dark"], col, bevel=0.036, segs=3)
    parts.append(engine_core)
    # Slanted front cylinder head with cute horizontal chrome cooling fins
    cyl_head = make_box("Engine_Cylinder", (0.20, 0.19, 0.19), (0.0, -0.22, 0.40), (-32.0, 0, 0), mats["metal_dark"], col, bevel=0.024, segs=3)
    parts.append(cyl_head)
    for k in range(4):
        fin_pos = Vector((0.0, -0.22, 0.36)) + Vector((0.0, -math.sin(math.radians(32)) * k * 0.034, math.cos(math.radians(32)) * k * 0.034))
        fin = make_box(f"Engine_Fin_{k}", (0.24, 0.22, 0.014), fin_pos, (-32.0, 0, 0), mats["chrome"], col, bevel=0.004, segs=2)
        parts.append(fin)
    # Round chrome engine crankcase covers on both sides
    for side in (-1.0, 1.0):
        cover = make_cyl(f"Engine_Cover_{side}", 0.105, 0.055, (side * 0.155, -0.04, 0.29), (0, 90, 0), mats["chrome"], col, verts=22, bevel=0.014)
        parts.append(cover)

    # Tubular steel double-cradle frame connecting head tube -> engine -> rear swingarm
    for side in (-1.0, 1.0):
        cradle = make_tube_along_points(
            f"Frame_Cradle_{side}",
            [
                (side * 0.09, -0.34, 0.62),
                (side * 0.14, -0.26, 0.36),
                (side * 0.15, -0.14, 0.22),
                (side * 0.16, +0.16, 0.23),
                (side * 0.17, +0.26, 0.34),
            ],
            0.024, mats["metal_dark"], col, radial_segs=14
        )
        parts.append(cradle)

    # 4. Sturdy Rear Swingarm connecting frame into Wheel_Rear axle + Twin Coil Shocks!
    for side in (-1.0, 1.0):
        arm = make_tube_along_points(
            f"Swingarm_{side}",
            [
                (side * 0.16, 0.18, 0.28),
                (side * 0.18, 0.38, 0.28),
                (side * 0.18, ry,   rz),
            ],
            0.032, mats["metal_dark"], col, radial_segs=16
        )
        parts.append(arm)
        rear_cap = make_cyl(f"Rear_AxleCap_{side}", 0.044, 0.046, (side * 0.18, ry, rz), (0, 90, 0), mats["chrome"], col, verts=20, bevel=0.010)
        parts.append(rear_cap)

        # Twin chunky rear shock absorbers tucked cleanly inside the exhaust line (zero clipping!)
        sh_bot = Vector((side * 0.165, ry - 0.05, rz + 0.02))
        sh_top = Vector((side * 0.165, 0.37, 0.48))
        shock_rod = make_tube_along_points(f"Shock_Rod_{side}", [sh_bot, sh_top], 0.015, mats["chrome"], col, radial_segs=12)
        parts.append(shock_rod)
        for s_idx in range(5):
            st = 0.20 + s_idx * 0.14
            sp_pos = sh_bot.lerp(sh_top, st)
            ring = make_cyl(f"Shock_Spring_{side}_{s_idx}", 0.028, 0.018, sp_pos, (-42.0, 0, 0), mats["spring"], col, verts=16, bevel=0.005)
            parts.append(ring)

    # 5. Short Rear Fender + Glowing Red Retro Taillight
    rear_fender = make_curved_fender(
        "Rear_Fender", rear_wheel_center,
        radius=0.305, width=0.29, thickness=0.032,
        start_deg=-64.0, end_deg=18.0,
        mat=mats["paint"], col=col, segs=18
    )
    parts.append(rear_fender)

    tl_pos = Vector((0.0, 0.78, 0.54))
    tl_bezel = make_cyl("Taillight_Bezel", 0.088, 0.055, tl_pos, (82.0, 0, 0), mats["chrome"], col, verts=26, bevel=0.014)
    parts.append(tl_bezel)
    tl_lens = make_sphere("Taillight_Lens", (0.074, 0.042, 0.074), tl_pos + Vector((0, 0.032, 0.004)), (0, 0, 0), mats["taillight"], col, u_segs=20, v_segs=14)
    parts.append(tl_lens)

    # 6. Chunky Side-Mounted Metallic Exhaust Pipe (`Bike_Exhaust` on right side -X, ready for boost VFX!)
    header_pts = [
        (-0.10, -0.22, 0.34),
        (-0.21, -0.24, 0.24),
        (-0.25, -0.02, 0.21),
        (-0.26, +0.26, 0.25),
        (-0.26, +0.42, 0.31),
    ]
    ex_header = make_tube_along_points("Exhaust_Header", header_pts, 0.030, mats["chrome"], col, radial_segs=18)
    parts.append(ex_header)

    # Fat retro megaphone muffler canister pointing back & slightly up (+Y, +Z)
    muffler_p0 = Vector((-0.26, 0.42, 0.31))
    muffler_p1 = Vector((-0.26, 0.74, 0.39))
    ex_canister = make_tube_along_points(
        "Exhaust_Canister",
        [muffler_p0, muffler_p0.lerp(muffler_p1, 0.18), muffler_p0.lerp(muffler_p1, 0.85), muffler_p1],
        [0.034, 0.072, 0.082, 0.074],
        mats["chrome"], col, radial_segs=22
    )
    parts.append(ex_canister)
    # Dark inner exhaust bore nozzle at the rear tip
    ex_nozzle = make_cyl("Exhaust_Nozzle", 0.052, 0.032, muffler_p1 + Vector((0, 0.012, 0.003)), (76.0, 0, 0), mats["metal_dark"], col, verts=20, bevel=0.006)
    parts.append(ex_nozzle)
    # Cute dark heat shield band around canister
    ex_shield = make_box("Exhaust_HeatShield", (0.024, 0.20, 0.075), (-0.332, 0.56, 0.35), (14.0, 0, 0), mats["metal_dark"], col, bevel=0.010, segs=2)
    parts.append(ex_shield)
    # Support bracket physically connecting exhaust canister to rear frame
    ex_bracket = make_tube_along_points("Exhaust_Bracket", [(-0.26, 0.56, 0.39), (-0.19, 0.48, 0.48)], 0.014, mats["metal_dark"], col, radial_segs=10)
    parts.append(ex_bracket)

    # 7. Wide Chunky Side Footpegs (`Anchor_Foot_L` / `Anchor_Foot_R`)
    foot_l_pos = Vector((+0.30, 0.06, 0.35))
    foot_r_pos = Vector((-0.30, 0.06, 0.35))
    for side, sfx in [(+1.0, "L"), (-1.0, "R")]:
        # Steel mounting arm from frame to footpeg
        peg_arm = make_tube_along_points(
            f"Footpeg_Mount_{sfx}",
            [(side * 0.16, 0.06, 0.29), (side * 0.23, 0.06, 0.33), (side * 0.36, 0.06, 0.33)],
            0.020, mats["metal_dark"], col, radial_segs=14
        )
        parts.append(peg_arm)
        # Wide flat rubber-topped footpad
        peg_pad = make_box(
            f"Footpeg_Pad_{sfx}",
            (0.15, 0.11, 0.032),
            (side * 0.30, 0.06, 0.335),
            (0, 0, 0),
            mats["rubber"], col, bevel=0.012, segs=3
        )
        parts.append(peg_pad)

    body_obj = join_parts_with_pivot("Bike_Body", parts, (0.0, 0.0, 0.0), col)

    anchors = {
        "Anchor_Seat":        (Vector((0.0, 0.16, 0.56)), (0.0, 0.0, 0.0)),
        "Anchor_Foot_L":      (foot_l_pos + Vector((0.0, 0.0, 0.01)), (0.0, 0.0, 0.0)),
        "Anchor_Foot_R":      (foot_r_pos + Vector((0.0, 0.0, 0.01)), (0.0, 0.0, 0.0)),
        # Exhaust VFX points backward (+Y in Blender -> -Z backward in Unity!)
        "Anchor_Exhaust_VFX": (muffler_p1 + Vector((0.0, 0.03, 0.008)), (14.0, 0.0, 180.0)),
    }
    return body_obj, anchors


# ==============================================================================
# ASSEMBLE FULL HIERARCHY, SAVE BLEND, EXPORT FBX, UPDATE ASSET KIT
# ==============================================================================

def build_plush_minibike(col):
    mats = create_materials()

    front_wheel_center = (0.0, -0.58, 0.28)
    rear_wheel_center = (0.0, +0.58, 0.28)
    steering_pivot_pos = (0.0, -0.36, 0.72)

    # 1. Root Empty at ground center (0, 0, 0)
    root = make_empty("Plush_MiniBike", (0.0, 0.0, 0.0), (0.0, 0.0, 0.0), col, display_size=0.35)

    # 2. Bike_Body + body anchors
    body_obj, body_anchors = build_bike_body(rear_wheel_center, steering_pivot_pos, mats, col)
    parent_keep_world(body_obj, root)
    for aname, (apos, arot) in body_anchors.items():
        emp = make_empty(aname, apos, arot, col, display_size=0.14)
        parent_keep_world(emp, body_obj)

    # 3. Bike_Steering_Pivot (tilted -20° rake around X -> local +Z points UP-BACK along steering column!)
    steer_pivot = make_empty("Bike_Steering_Pivot", steering_pivot_pos, (-20.0, 0.0, 0.0), col, display_size=0.20)
    parent_keep_world(steer_pivot, root)

    # 4. Bike_Handlebar_Fork (child of Bike_Steering_Pivot) + Hand Anchors
    fork_obj, hand_l_pos, hand_r_pos = build_steering_fork_and_handlebars(steering_pivot_pos, front_wheel_center, mats, col)
    parent_keep_world(fork_obj, steer_pivot)

    hand_l_emp = make_empty("Anchor_Hand_L", hand_l_pos, (0.0, 0.0, 0.0), col, display_size=0.10)
    hand_r_emp = make_empty("Anchor_Hand_R", hand_r_pos, (0.0, 0.0, 0.0), col, display_size=0.10)
    parent_keep_world(hand_l_emp, fork_obj)
    parent_keep_world(hand_r_emp, fork_obj)

    # 5. Wheel_Front (child of Bike_Handlebar_Fork, pivot EXACTLY at front axle center!)
    wheel_front = build_chunky_wheel("Wheel_Front", front_wheel_center, outer_radius=0.28, width=0.24, mats=mats, col=col, add_sprocket=False)
    parent_keep_world(wheel_front, fork_obj)

    # 6. Wheel_Rear (child of Plush_MiniBike, pivot EXACTLY at rear axle center!)
    wheel_rear = build_chunky_wheel("Wheel_Rear", rear_wheel_center, outer_radius=0.28, width=0.26, mats=mats, col=col, add_sprocket=True)
    parent_keep_world(wheel_rear, root)

    return root, {
        "body": body_obj,
        "steer_pivot": steer_pivot,
        "fork": fork_obj,
        "wheel_front": wheel_front,
        "wheel_rear": wheel_rear,
        "hand_l": hand_l_emp,
        "hand_r": hand_r_emp,
    }


def export_fbx_unity(root_obj, fbx_path):
    bpy.ops.object.select_all(action='DESELECT')
    def select_hierarchy(o):
        o.select_set(True)
        for c in o.children:
            select_hierarchy(c)
    select_hierarchy(root_obj)
    bpy.context.view_layer.objects.active = root_obj

    bpy.ops.export_scene.fbx(
        filepath=fbx_path,
        use_selection=True,
        object_types={'MESH', 'EMPTY'},
        apply_unit_scale=True,
        apply_scale_options='FBX_SCALE_ALL',
        use_space_transform=True,
        bake_space_transform=False,
        axis_forward='-Z',
        axis_up='Y',
        mesh_smooth_type='FACE',
        path_mode='AUTO',
    )


def append_to_asset_kit(source_blend_path):
    if not os.path.exists(ASSET_KIT_BLEND):
        print(f"[MiniBike] AssetKit not found at {ASSET_KIT_BLEND}, skipping append.")
        return
    bpy.ops.wm.open_mainfile(filepath=ASSET_KIT_BLEND)

    # Remove any previous Vehicles / Plush_MiniBike collection cleanly for idempotency
    old_col = bpy.data.collections.get("Vehicles")
    if old_col is not None:
        for obj in list(old_col.objects):
            bpy.data.objects.remove(obj, do_unlink=True)
        bpy.data.collections.remove(old_col)

    with bpy.data.libraries.load(source_blend_path, link=False) as (data_from, data_to):
        if "Vehicles" in data_from.collections:
            data_to.collections = ["Vehicles"]

    for c in data_to.collections:
        if c is not None:
            bpy.context.scene.collection.children.link(c)

    bpy.ops.wm.save_mainfile()
    print(f"[MiniBike] Appended Vehicles/Plush_MiniBike cleanly into {ASSET_KIT_BLEND}")


# ==============================================================================
# STUDIO VALIDATION RENDERS (3/4 PREVIEW + SCALE CHECK WITH GIRA/BENTO!)
# ==============================================================================

def setup_studio_render(scene, col):
    scene.render.engine = 'CYCLES'
    scene.cycles.device = 'CPU'
    scene.cycles.samples = 48
    scene.cycles.use_denoising = True
    scene.render.resolution_x = 1280
    scene.render.resolution_y = 720
    scene.render.image_settings.file_format = 'PNG'
    scene.view_settings.view_transform = 'AgX'
    if hasattr(scene.view_settings, "look"):
        try:
            scene.view_settings.look = 'AgX - Punchy'
        except Exception:
            pass

    # Warm soft neutral studio world
    world = bpy.data.worlds.new("StudioWorld")
    scene.world = world
    world.use_nodes = True
    bg = world.node_tree.nodes.get("Background")
    if bg:
        bg.inputs["Color"].default_value = (0.78, 0.80, 0.84, 1.0)
        bg.inputs["Strength"].default_value = 0.72

    # Clean studio floor cyclorama
    mat_floor = make_mat("Mat_StudioFloor", "#E5E7EC", roughness=0.72, metallic=0.0)
    floor = make_box("Studio_Floor", (18.0, 18.0, 0.10), (0.0, 0.0, -0.05), (0, 0, 0), mat_floor, col, bevel=0.0)

    # 3-point warm softbox lighting
    def add_area(name, loc, target, energy, size, color):
        ld = bpy.data.lights.new(name, type='AREA')
        ld.energy = energy
        ld.size = size
        ld.color = color
        lo = bpy.data.objects.new(name, ld)
        col.objects.link(lo)
        lo.location = Vector(loc)
        direction = Vector(target) - lo.location
        lo.rotation_euler = direction.to_track_quat('-Z', 'Y').to_euler()
        return lo

    add_area("KeyLight",  (-2.8, -3.2, 3.2), (0, 0, 0.55), 260, 2.4, (1.0, 0.96, 0.90))
    add_area("FillLight", (+3.2, -2.0, 2.0), (0, 0, 0.55), 110, 3.0, (0.88, 0.94, 1.0))
    add_area("RimLight",  (+1.8, +3.4, 2.6), (0, 0, 0.65), 170, 2.2, (1.0, 0.94, 0.84))

    # Camera
    cam_data = bpy.data.cameras.new("PreviewCam")
    cam_data.lens = 50.0
    cam_obj = bpy.data.objects.new("PreviewCam", cam_data)
    col.objects.link(cam_obj)
    scene.camera = cam_obj
    return cam_obj


def aim_camera(cam_obj, loc, target):
    cam_obj.location = Vector(loc)
    direction = Vector(target) - cam_obj.location
    cam_obj.rotation_euler = direction.to_track_quat('-Z', 'Y').to_euler()


def pose_character_on_bike(col, hand_l_target, hand_r_target):
    """
    Imports Gira.fbx (or Bento_Bear.fbx fallback) into a temporary render collection
    and poses them seated on Anchor_Seat with paws aimed directly at Anchor_Hand_L/R
    and feet splayed cleanly toward Anchor_Foot_L/R to visually validate proportions!
    """
    char_path = GIRA_FBX_PATH if os.path.exists(GIRA_FBX_PATH) else BENTO_FBX_PATH
    if not os.path.exists(char_path):
        print("[MiniBike] No character FBX found for scale check.")
        return []

    before = set(bpy.data.objects)
    bpy.ops.import_scene.fbx(filepath=char_path)
    imported = [o for o in bpy.data.objects if o not in before]

    arm = next((o for o in imported if o.type == 'ARMATURE'), None)
    if arm is None:
        return imported

    # Position plushie pelvis right onto Anchor_Seat (0.0, +0.16, 0.56) facing forward (-Y)
    arm.location = Vector((0.0, 0.14, 0.44))
    arm.rotation_euler = Euler((0.0, 0.0, 0.0), 'XYZ')
    bpy.context.view_layer.update()

    bpy.context.view_layer.objects.active = arm
    bpy.ops.object.mode_set(mode='POSE')
    pb = arm.pose.bones

    def aim_bone_world(bname, target_world):
        b = pb.get(bname)
        if b is None:
            return
        bpy.context.view_layer.update()
        # Current bone head & Y-axis (head->tail) in world space
        head_w = arm.matrix_world @ b.head
        tail_w = arm.matrix_world @ b.tail
        cur_dir = (tail_w - head_w).normalized()
        des_dir = (Vector(target_world) - head_w).normalized()
        rot_world = cur_dir.rotation_difference(des_dir).to_matrix().to_4x4()
        # Apply delta rotation in world space around bone head
        m_world = arm.matrix_world @ b.matrix
        m_new_world = Matrix.Translation(head_w) @ rot_world @ Matrix.Translation(-head_w) @ m_world
        b.matrix = arm.matrix_world.inverted() @ m_new_world
        bpy.context.view_layer.update()

    # Slight sporty forward lean on Spine/Chest + head looking level ahead
    for bname, target_offset in [("Spine", Vector((0, -0.07, 0.16))), ("Chest", Vector((0, -0.09, 0.20)))]:
        b = pb.get(bname)
        if b:
            aim_bone_world(bname, (arm.matrix_world @ b.head) + target_offset)
    b_head = pb.get("Head")
    if b_head:
        aim_bone_world("Head", (arm.matrix_world @ b_head.head) + Vector((0, 0.01, 0.22)))

    # Aim stubby arms directly onto Anchor_Hand_L and Anchor_Hand_R!
    aim_bone_world("UpperArm.L", hand_l_target)
    aim_bone_world("LowerArm.L", hand_l_target)
    aim_bone_world("UpperArm.R", hand_r_target)
    aim_bone_world("LowerArm.R", hand_r_target)

    # Splay stubby legs cleanly outward & forward toward Anchor_Foot_L / Anchor_Foot_R!
    aim_bone_world("UpperLeg.L", Vector((+0.30, 0.06, 0.36)))
    aim_bone_world("UpperLeg.R", Vector((-0.30, 0.06, 0.36)))

    bpy.ops.object.mode_set(mode='OBJECT')
    bpy.context.view_layer.update()
    return imported


def main():
    reset_scene()
    scene = bpy.context.scene

    veh_col = bpy.data.collections.new("Vehicles")
    scene.collection.children.link(veh_col)

    root, refs = build_plush_minibike(veh_col)

    # Print exact bounding box & hierarchy audit
    all_meshes = [o for o in veh_col.objects if o.type == 'MESH']
    min_v = Vector((1e9, 1e9, 1e9))
    max_v = Vector((-1e9, -1e9, -1e9))
    for m in all_meshes:
        for corner in m.bound_box:
            wc = m.matrix_world @ Vector(corner)
            min_v.x = min(min_v.x, wc.x); max_v.x = max(max_v.x, wc.x)
            min_v.y = min(min_v.y, wc.y); max_v.y = max(max_v.y, wc.y)
            min_v.z = min(min_v.z, wc.z); max_v.z = max(max_v.z, wc.z)
    dims = max_v - min_v
    print(f"[MiniBike] Total Dimensions (X, Y, Z) = ({dims.x:.3f}m, {dims.y:.3f}m, {dims.z:.3f}m)")
    print(f"[MiniBike] Min Z = {min_v.z:.4f}m (tires touching ground Z=0)")

    # 1. Save clean source .blend BEFORE adding studio lights/camera/scale-check character
    bpy.ops.wm.save_as_mainfile(filepath=BLEND_OUT)
    print(f"[MiniBike] Saved source blend -> {BLEND_OUT}")

    # 2. Export clean Unity-ready FBX
    export_fbx_unity(root, FBX_OUT)
    print(f"[MiniBike] Exported Unity FBX -> {FBX_OUT}")

    # 3. Render 2 studio validation views
    render_col = bpy.data.collections.new("_StudioRender")
    scene.collection.children.link(render_col)
    cam = setup_studio_render(scene, render_col)

    # Render A: 3/4 Front Hero Preview (slight sporty 12° handlebar turn around LOCAL Z steering axis!)
    refs["steer_pivot"].rotation_euler = (Matrix.Rotation(math.radians(-20.0), 3, 'X') @ Matrix.Rotation(math.radians(-12.0), 3, 'Z')).to_euler('XYZ')
    bpy.context.view_layer.update()
    aim_camera(cam, (-2.95, -2.65, 1.48), (0.0, 0.04, 0.48))
    scene.render.filepath = RENDER_34_OUT
    bpy.ops.render.render(write_still=True)
    print(f"[MiniBike] Rendered 3/4 preview -> {RENDER_34_OUT}")

    # Render B: Scale Check with Gira seated on the mini-bike!
    refs["steer_pivot"].rotation_euler = Euler((math.radians(-20.0), 0.0, 0.0), 'XYZ')
    bpy.context.view_layer.update()
    hand_l_w = refs["hand_l"].matrix_world.translation.copy()
    hand_r_w = refs["hand_r"].matrix_world.translation.copy()
    pose_character_on_bike(render_col, hand_l_w, hand_r_w)
    aim_camera(cam, (-3.95, -3.05, 1.80), (0.0, 0.08, 0.88))
    scene.render.filepath = RENDER_SCALE_OUT
    bpy.ops.render.render(write_still=True)
    print(f"[MiniBike] Rendered scale check -> {RENDER_SCALE_OUT}")

    # 4. Append clean Vehicles/Plush_MiniBike collection into PlushWorld_AssetKit.blend
    append_to_asset_kit(BLEND_OUT)


if __name__ == "__main__":
    main()
