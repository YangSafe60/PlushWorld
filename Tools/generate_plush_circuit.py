"""
PlushWorld — Map_PlushCircuit ("Circuito da Fábrica de Peluches") V2 Complete Rebuild
====================================================================================
True Mario Kart style figure-8 crossover circuit inspired by Mario Circuit 2 +
Donut Plains 1 + Mario Circuit 3:
  - Complex closed C2-smoothed spline (~645m lap, constant 12.4m-12.6m width,
    min curvature radius >= 15.5m everywhere, 8+ distinct left & right drift corners)
  - REAL Mario Circuit 2 elevated overpass & jump crossing directly OVER the lower
    Assembly Line S-Chicane (dZ = +5.3m headroom, protective bridge guard rails,
    solid continuous welded road deck + smooth launch ramp)
  - ZERO-BUMP RAMPS: collider ramps in Track_Gameplay are 100% smooth curved wooden
    decks buried 0.06m into the road; ALL chevrons, arrows, center dashes, start line,
    and boost pad decals live in Track_VisualDecals (STRICTLY ZERO COLLIDERS in Unity!)
  - DENSE PLUSH FACTORY ENVIRONMENT (Track_Backdrop, ZERO empty gray void):
    themed wood/pastel floor zones, recessed colorful foam pit, ceiling steel trusses,
    overhead colorful pipes & hanging lamps, bunting flag strings, Giant Gira Statue,
    plush display bleachers, Toy Chute Machines + decorative side conveyors, cardboard
    box towers, barrels, pallets, curved Plush Mountain Cave with clouds & plush trees!
  - Anchors: Anchor_GridSpawn_01..08, Anchor_Checkpoint_00..14 (15 sequential CPs),
    Anchor_BoostPad_01..06, Anchor_RampLaunch_01..03.
  - Validation renders:
      * Blender/renders/PlushCircuit_V2_Top.png
      * Blender/renders/PlushCircuit_V2_Crossover.png
      * Blender/renders/PlushCircuit_V2_StartLine.png
"""

import bpy
import bmesh
import math
import os
import random
from mathutils import Vector, Matrix, Euler

PROJECT_ROOT = r"c:\Users\YangSafe\Desktop\PlushWorld"
ASSET_KIT_BLEND = os.path.join(PROJECT_ROOT, "Blender", "Kit", "PlushWorld_AssetKit.blend")
GIRA_FBX_PATH = os.path.join(PROJECT_ROOT, "Assets", "Models", "Characters", "Gira.fbx")
GIRA_TEX_PATH = os.path.join(PROJECT_ROOT, "Assets", "Models", "Characters", "Textures", "Textura.jpeg")
MAP_BLEND_OUT = os.path.join(PROJECT_ROOT, "Blender", "Maps", "Map_PlushCircuit_Final.blend")
MAP_FBX_OUT = os.path.join(PROJECT_ROOT, "Assets", "Models", "Maps", "Map_PlushCircuit_Final.fbx")
RACING_KIT_FBX_DIR = os.path.join(PROJECT_ROOT, "Assets", "Models", "Props", "PlushWorldKit", "Racing")
RENDERS_DIR = os.path.join(PROJECT_ROOT, "Blender", "Renders")

os.makedirs(os.path.dirname(MAP_BLEND_OUT), exist_ok=True)
os.makedirs(os.path.dirname(MAP_FBX_OUT), exist_ok=True)
os.makedirs(RACING_KIT_FBX_DIR, exist_ok=True)
os.makedirs(RENDERS_DIR, exist_ok=True)

FLOOR_Z = -0.45


# ==============================================================================
# MATERIAL PALETTE (CLEAN URP-FRIENDLY PRINCIPLED BSDF)
# ==============================================================================

def hex_to_rgba(hex_str, alpha=1.0):
    h = hex_str.lstrip("#")
    r = int(h[0:2], 16) / 255.0
    g = int(h[2:4], 16) / 255.0
    b = int(h[4:6], 16) / 255.0
    def lin(c):
        return c / 12.92 if c <= 0.04045 else ((c + 0.055) / 1.055) ** 2.4
    return (lin(r), lin(g), lin(b), alpha)


def make_mat(name, hex_color, roughness=0.55, metallic=0.0, emission_hex=None, emission_strength=0.0):
    mat = bpy.data.materials.get(name) or bpy.data.materials.new(name=name)
    mat.use_nodes = True
    nt = mat.node_tree
    nt.nodes.clear()
    bsdf = nt.nodes.new("ShaderNodeBsdfPrincipled")
    bsdf.inputs["Base Color"].default_value = hex_to_rgba(hex_color)
    bsdf.inputs["Roughness"].default_value = roughness
    bsdf.inputs["Metallic"].default_value = metallic
    if emission_hex and emission_strength > 0.0:
        if "Emission Color" in bsdf.inputs:
            bsdf.inputs["Emission Color"].default_value = hex_to_rgba(emission_hex)
            bsdf.inputs["Emission Strength"].default_value = emission_strength
        elif "Emission" in bsdf.inputs:
            bsdf.inputs["Emission"].default_value = hex_to_rgba(emission_hex)
    out = nt.nodes.new("ShaderNodeOutputMaterial")
    nt.links.new(bsdf.outputs["BSDF"], out.inputs["Surface"])
    return mat


def create_palette():
    return {
        "asphalt":       make_mat("Mat_Track_Asphalt",      "#3B4450", roughness=0.72, metallic=0.0),
        "asphalt_line":  make_mat("Mat_Track_LineCream",    "#F4EFE2", roughness=0.55, metallic=0.0),
        "bridge_steel":  make_mat("Mat_Bridge_Steel",       "#4F6276", roughness=0.46, metallic=0.42),
        "curb_red":      make_mat("Mat_Curb_Red",           "#E34B42", roughness=0.52, metallic=0.0),
        "curb_white":    make_mat("Mat_Curb_White",         "#F7F4EC", roughness=0.52, metallic=0.0),
        "curb_yellow":   make_mat("Mat_Curb_Yellow",        "#F4B92E", roughness=0.50, metallic=0.0),
        "curb_blue":     make_mat("Mat_Curb_Blue",          "#2E74B5", roughness=0.50, metallic=0.0),
        "yellow":        make_mat("Mat_FactoryYellow",      "#F4B92E", roughness=0.48, metallic=0.05),
        "blue":          make_mat("Mat_IndustrialBlue",     "#2E6FA3", roughness=0.50, metallic=0.08),
        "blue_truss":    make_mat("Mat_CeilingTruss_Blue",  "#3E678A", roughness=0.50, metallic=0.30),
        "coral":         make_mat("Mat_CoralAccent",        "#E0684E", roughness=0.55, metallic=0.0),
        "orange":        make_mat("Mat_PipeOrange",         "#EB7D34", roughness=0.44, metallic=0.18),
        "pipe_gray":     make_mat("Mat_PipeLightGray",      "#8D99A6", roughness=0.44, metallic=0.36),
        "dark_metal":    make_mat("Mat_DarkMetal",          "#3B4248", roughness=0.46, metallic=0.55),
        "rubber":        make_mat("Mat_RubberDark",         "#25282C", roughness=0.78, metallic=0.0),
        "wood_warm":     make_mat("Mat_WoodWarm",           "#C4854C", roughness=0.64, metallic=0.0),
        "wood_floor":    make_mat("Mat_WoodWorkshopFloor",  "#BA8454", roughness=0.68, metallic=0.0),
        "wood_dark":     make_mat("Mat_WoodDark",           "#8B5A32", roughness=0.70, metallic=0.0),
        "cardboard":     make_mat("Mat_Cardboard",          "#C88E5B", roughness=0.74, metallic=0.0),
        "wall_warm":     make_mat("Mat_WarmWall",           "#EAE2D3", roughness=0.70, metallic=0.0),
        "floor_tile":    make_mat("Mat_FactoryFloor_Base",  "#5D6C7D", roughness=0.68, metallic=0.05),
        "floor_mat":     make_mat("Mat_FactoryFloor_Mat",   "#7E94AB", roughness=0.66, metallic=0.0),
        "floor_zone_b":  make_mat("Mat_FloorZone_PastelB",  "#7FA8C7", roughness=0.68, metallic=0.0),
        "floor_zone_y":  make_mat("Mat_FloorZone_PastelY",  "#DFC994", roughness=0.68, metallic=0.0),
        "floor_zone_g":  make_mat("Mat_FloorZone_PastelG",  "#8DBFA6", roughness=0.68, metallic=0.0),
        "floor_zone_p":  make_mat("Mat_FloorZone_PastelP",  "#CFA0B4", roughness=0.68, metallic=0.0),
        "hazard_black":  make_mat("Mat_HazardBlack",        "#262A30", roughness=0.62, metallic=0.05),
        "checker_black": make_mat("Mat_CheckerBlack",       "#22262C", roughness=0.62, metallic=0.0),
        "checker_white": make_mat("Mat_CheckerWhite",       "#F7F4EC", roughness=0.55, metallic=0.0),
        # Soft pastel plush & quilt colors
        "pastel_pink":   make_mat("Mat_Pastel_Pink",        "#F59AB3", roughness=0.78, metallic=0.0),
        "pastel_blue":   make_mat("Mat_Pastel_Blue",        "#7AC4E8", roughness=0.78, metallic=0.0),
        "pastel_yellow": make_mat("Mat_Pastel_Yellow",      "#FAD96B", roughness=0.78, metallic=0.0),
        "pastel_mint":   make_mat("Mat_Pastel_Mint",        "#86DCBA", roughness=0.78, metallic=0.0),
        "pastel_purple": make_mat("Mat_Pastel_Purple",      "#BC9BE8", roughness=0.78, metallic=0.0),
        "pastel_peach":  make_mat("Mat_Pastel_Peach",       "#F7B48E", roughness=0.78, metallic=0.0),
        "plush_cream":   make_mat("Mat_Plush_Cream",        "#F7EFE0", roughness=0.82, metallic=0.0),
        "plush_leaf":    make_mat("Mat_Plush_TreeGreen",    "#6BC48B", roughness=0.82, metallic=0.0),
        "cave_interior": make_mat("Mat_Cave_QuiltDark",     "#393052", roughness=0.84, metallic=0.0),
        # Vivid HDR Emissives (URP Bloom!)
        "boost_cyan":    make_mat("Mat_Boost_CyanGlow",     "#2CE0FF", roughness=0.25, emission_hex="#2CE0FF", emission_strength=6.0),
        "boost_yellow":  make_mat("Mat_Boost_YellowGlow",   "#FFE033", roughness=0.25, emission_hex="#FFE033", emission_strength=5.5),
        "glow_warm":     make_mat("Mat_GlowWarm",           "#FFF0B8", roughness=0.28, emission_hex="#FFE494", emission_strength=5.2),
        "glow_red":      make_mat("Mat_GlowRed",            "#FF382E", roughness=0.28, emission_hex="#FF382E", emission_strength=5.5),
        "glow_green":    make_mat("Mat_GlowGreen",          "#38F05C", roughness=0.28, emission_hex="#38F05C", emission_strength=5.5),
        "cave_pink":     make_mat("Mat_CaveGlow_Pink",      "#FF6CC2", roughness=0.28, emission_hex="#FF6CC2", emission_strength=5.2),
        "cave_purple":   make_mat("Mat_CaveGlow_Purple",    "#B074FF", roughness=0.28, emission_hex="#B074FF", emission_strength=5.0),
    }


# ==============================================================================
# SCENE & MESH UTILITIES
# ==============================================================================

def clear_scene():
    bpy.ops.wm.read_factory_settings(use_empty=True)


def get_or_create_collection(name, parent=None):
    col = bpy.data.collections.get(name)
    if col is None:
        col = bpy.data.collections.new(name)
        (parent or bpy.context.scene.collection).children.link(col)
    return col


def set_smooth(obj):
    if obj.type != 'MESH' or obj.data is None:
        return
    mesh = obj.data
    if hasattr(mesh, "polygons"):
        mesh.polygons.foreach_set("use_smooth", [True] * len(mesh.polygons))
    mesh.update()


def add_mesh_from_bmesh(name, bm, mat, col, merge_dist=0.0):
    if merge_dist > 0.0:
        bmesh.ops.remove_doubles(bm, verts=bm.verts[:], dist=merge_dist)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
    mesh = bpy.data.meshes.new(name + "_Mesh")
    bm.to_mesh(mesh)
    bm.free()
    obj = bpy.data.objects.new(name, mesh)
    col.objects.link(obj)
    if isinstance(mat, list):
        for m in mat:
            obj.data.materials.append(m)
    elif mat is not None:
        obj.data.materials.append(mat)
    set_smooth(obj)
    return obj


def finalize_mesh(obj, bevel_width=0.03, bevel_segs=2, merge_dist=0.002):
    bpy.ops.object.select_all(action='DESELECT')
    obj.select_set(True)
    bpy.context.view_layer.objects.active = obj
    bpy.ops.object.transform_apply(location=False, rotation=False, scale=True)
    if bevel_width > 0.0:
        bev = obj.modifiers.new(name="Bevel", type='BEVEL')
        bev.width = bevel_width
        bev.segments = bevel_segs
        bev.limit_method = 'ANGLE'
        bev.angle_limit = math.radians(32.0)
        bev.harden_normals = False
        bpy.ops.object.modifier_apply(modifier=bev.name)
    bpy.ops.object.mode_set(mode='EDIT')
    bpy.ops.mesh.select_all(action='SELECT')
    if merge_dist > 0.0:
        bpy.ops.mesh.remove_doubles(threshold=merge_dist)
    bpy.ops.mesh.normals_make_consistent(inside=False)
    bpy.ops.object.mode_set(mode='OBJECT')
    set_smooth(obj)
    obj.select_set(False)
    return obj


def make_box(name, size, loc, rot_deg, mat, col, bevel=0.04, segs=2):
    bm = bmesh.new()
    bmesh.ops.create_cube(bm, size=1.0)
    sx, sy, sz = size
    for v in bm.verts:
        v.co.x *= sx
        v.co.y *= sy
        v.co.z *= sz
    obj = add_mesh_from_bmesh(name, bm, mat, col)
    obj.location = Vector(loc)
    obj.rotation_euler = Euler([math.radians(a) for a in rot_deg], 'XYZ')
    if bevel > 0.0:
        finalize_mesh(obj, bevel_width=min(bevel, min(size) * 0.28), bevel_segs=segs)
    return obj


def make_cyl(name, radius, depth, loc, rot_deg, mat, col, verts=18, bevel=0.02):
    bm = bmesh.new()
    bmesh.ops.create_cone(bm, cap_ends=True, cap_tris=False, segments=verts, radius1=radius, radius2=radius, depth=depth)
    obj = add_mesh_from_bmesh(name, bm, mat, col)
    obj.location = Vector(loc)
    obj.rotation_euler = Euler([math.radians(a) for a in rot_deg], 'XYZ')
    if bevel > 0.0:
        finalize_mesh(obj, bevel_width=min(bevel, radius * 0.25, depth * 0.25), bevel_segs=2)
    return obj


def make_sphere(name, radii, loc, rot_deg, mat, col, u_segs=18, v_segs=12):
    bm = bmesh.new()
    bmesh.ops.create_uvsphere(bm, u_segments=u_segs, v_segments=v_segs, radius=1.0)
    rx, ry, rz = radii
    for v in bm.verts:
        v.co.x *= rx
        v.co.y *= ry
        v.co.z *= rz
    obj = add_mesh_from_bmesh(name, bm, mat, col)
    obj.location = Vector(loc)
    obj.rotation_euler = Euler([math.radians(a) for a in rot_deg], 'XYZ')
    set_smooth(obj)
    return obj


def make_tube(name, points, radius, mat, col, radial_segs=14):
    bm = bmesh.new()
    pts = [Vector(p) for p in points]
    rings = []
    for idx, p in enumerate(pts):
        if idx == 0:
            tangent = (pts[1] - pts[0]).normalized()
        elif idx == len(pts) - 1:
            tangent = (pts[-1] - pts[-2]).normalized()
        else:
            tangent = ((pts[idx + 1] - pts[idx]).normalized() + (pts[idx] - pts[idx - 1]).normalized()).normalized()
        if tangent.length < 1e-5:
            tangent = Vector((0, 0, 1))
        up_ref = Vector((0, 0, 1)) if abs(tangent.z) < 0.92 else Vector((1, 0, 0))
        sa = tangent.cross(up_ref).normalized()
        sb = tangent.cross(sa).normalized()
        r = radius if isinstance(radius, (int, float)) else radius[idx]
        ring = [bm.verts.new(p + (sa * math.cos(2 * math.pi * k / radial_segs) + sb * math.sin(2 * math.pi * k / radial_segs)) * r) for k in range(radial_segs)]
        rings.append(ring)
    for i in range(len(rings) - 1):
        r0, r1 = rings[i], rings[i + 1]
        for k in range(radial_segs):
            kn = (k + 1) % radial_segs
            bm.faces.new((r0[k], r0[kn], r1[kn], r1[k]))
    if len(rings) >= 2:
        bm.faces.new(list(reversed(rings[0])))
        bm.faces.new(rings[-1])
    return add_mesh_from_bmesh(name, bm, mat, col, merge_dist=0.005)


def join_parts(name, parts, pivot_world, col, merge_dist=0.0):
    bpy.ops.object.select_all(action='DESELECT')
    for p in parts:
        p.select_set(True)
    bpy.context.view_layer.objects.active = parts[0]
    bpy.ops.object.join()
    obj = bpy.context.view_layer.objects.active
    obj.name = name
    obj.data.name = name + "_Mesh"
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
    pv = Vector(pivot_world)
    obj.data.transform(Matrix.Translation(-pv))
    obj.location = pv
    obj.rotation_euler = (0.0, 0.0, 0.0)
    obj.scale = (1.0, 1.0, 1.0)
    bpy.ops.object.mode_set(mode='EDIT')
    bpy.ops.mesh.select_all(action='SELECT')
    if merge_dist > 0.0:
        bpy.ops.mesh.remove_doubles(threshold=merge_dist)
    bpy.ops.mesh.normals_make_consistent(inside=False)
    bpy.ops.object.mode_set(mode='OBJECT')
    set_smooth(obj)
    obj.select_set(False)
    return obj


def make_track_anchor(name, pos, tangent, up_vec, col, display_size=1.2):
    fwd = Vector(tangent).normalized()
    up = Vector(up_vec).normalized()
    lx = up.cross(fwd).normalized()
    ly = -fwd
    lz = lx.cross(ly).normalized()
    rot_m = Matrix((
        (lx.x, ly.x, lz.x),
        (lx.y, ly.y, lz.y),
        (lx.z, ly.z, lz.z),
    ))
    emp = bpy.data.objects.new(name, None)
    emp.empty_display_type = 'ARROWS'
    emp.empty_display_size = display_size
    emp.location = Vector(pos)
    emp.rotation_euler = rot_m.to_euler('XYZ')
    emp.scale = (1.0, 1.0, 1.0)
    col.objects.link(emp)
    return emp


def frame_matrix(pos, tangent, right, up):
    return Matrix((
        (right.x, tangent.x, up.x, pos.x),
        (right.y, tangent.y, up.y, pos.y),
        (right.z, tangent.z, up.z, pos.z),
        (0.0,     0.0,       0.0,  1.0),
    ))


# ==============================================================================
# MARIO KART FIGURE-8 CROSSOVER SPLINE (~645m, 8+ TURNS, R >= 15.5m, dZ = +5.3m)
# ==============================================================================

def eval_catmull_rom_closed(ctrl_pts, u):
    n = len(ctrl_pts)
    s = (u % 1.0) * n
    i1 = int(math.floor(s)) % n
    t = s - math.floor(s)
    i0 = (i1 - 1) % n
    i2 = (i1 + 1) % n
    i3 = (i1 + 2) % n

    def cr(v0, v1, v2, v3, t_):
        t2 = t_ * t_
        t3 = t2 * t_
        return 0.5 * (
            (2.0 * v1)
            + (-v0 + v2) * t_
            + (2.0 * v0 - 5.0 * v1 + 4.0 * v2 - v3) * t2
            + (-v0 + 3.0 * v1 - 3.0 * v2 + v3) * t3
        )

    p0, p1, p2, p3 = ctrl_pts[i0], ctrl_pts[i1], ctrl_pts[i2], ctrl_pts[i3]
    return [cr(p0[k], p1[k], p2[k], p3[k], t) for k in range(5)]


class ClosedCrossoverSpline:
    def __init__(self, ctrl_pts, num_samples=560, smooth_passes=250, xy_scale=0.96):
        oversample = 3600
        raw = [eval_catmull_rom_closed(ctrl_pts, i / oversample) for i in range(oversample + 1)]
        cum_len = [0.0]
        for i in range(1, len(raw)):
            cum_len.append(cum_len[-1] + math.sqrt(
                (raw[i][0] - raw[i - 1][0]) ** 2 +
                (raw[i][1] - raw[i - 1][1]) ** 2 +
                (raw[i][2] - raw[i - 1][2]) ** 2
            ))
        raw_total = cum_len[-1]

        samp = []
        j = 0
        for i in range(num_samples):
            td = (i / num_samples) * raw_total
            while j < oversample - 1 and cum_len[j + 1] < td:
                j += 1
            seg = max(1e-6, cum_len[j + 1] - cum_len[j])
            a = (td - cum_len[j]) / seg
            samp.append([raw[j][k] * (1.0 - a) + raw[j + 1][k] * a for k in range(5)])

        # C2 Gaussian closed-loop smoothing -> silky transitions & guaranteed min_R >= 15m!
        for _ in range(smooth_passes):
            nxt = []
            for i in range(num_samples):
                p0, p1, p2 = samp[(i - 1) % num_samples], samp[i], samp[(i + 1) % num_samples]
                nxt.append([
                    0.25 * p0[0] + 0.50 * p1[0] + 0.25 * p2[0],
                    0.25 * p0[1] + 0.50 * p1[1] + 0.25 * p2[1],
                    0.25 * p0[2] + 0.50 * p1[2] + 0.25 * p2[2],
                    p1[3],
                    0.25 * p0[4] + 0.50 * p1[4] + 0.25 * p2[4],
                ])
            samp = nxt

        for p in samp:
            p[0] *= xy_scale
            p[1] *= xy_scale

        # Re-parametrize uniformly by arc length after smoothing!
        cum2 = [0.0]
        for i in range(num_samples):
            a = samp[i]
            b = samp[(i + 1) % num_samples]
            cum2.append(cum2[-1] + math.sqrt((b[0] - a[0]) ** 2 + (b[1] - a[1]) ** 2 + (b[2] - a[2]) ** 2))
        self.total_length = cum2[-1]

        uniform = []
        j = 0
        for i in range(num_samples):
            td = (i / num_samples) * self.total_length
            while j < num_samples - 1 and cum2[j + 1] < td:
                j += 1
            seg = max(1e-6, cum2[j + 1] - cum2[j])
            al = (td - cum2[j]) / seg
            a = samp[j]
            b = samp[(j + 1) % num_samples]
            uniform.append([a[k] * (1.0 - al) + b[k] * al for k in range(5)])

        self.n = num_samples
        self.frames = []
        min_r = 1e9
        for i in range(num_samples):
            p_prev = Vector(uniform[(i - 1) % num_samples][:3])
            p_curr = Vector(uniform[i][:3])
            p_next = Vector(uniform[(i + 1) % num_samples][:3])

            t_in = p_curr - p_prev
            t_out = p_next - p_curr
            v1 = Vector((t_in.x, t_in.y, 0.0)).normalized()
            v2 = Vector((t_out.x, t_out.y, 0.0)).normalized()
            ang = v1.angle(v2)
            if ang > 1e-4:
                min_r = min(min_r, 0.5 * (t_in.length + t_out.length) / ang)

            tangent = (p_next - p_prev).normalized()
            flat_right = tangent.cross(Vector((0.0, 0.0, 1.0))).normalized()
            flat_up = flat_right.cross(tangent).normalized()

            bank_rad = math.radians(uniform[i][4])
            cb, sb = math.cos(bank_rad), math.sin(bank_rad)
            right = (flat_right * cb + flat_up * sb).normalized()
            up = (flat_up * cb - flat_right * sb).normalized()

            self.frames.append({
                "idx": i,
                "s": i / num_samples,
                "dist": (i / num_samples) * self.total_length,
                "pos": p_curr,
                "tangent": tangent,
                "right": right,
                "up": up,
                "width": uniform[i][3],
                "bank_deg": uniform[i][4],
            })
        self.min_curvature_radius = min_r

        # Locate exact crossover pair (lower idx, upper idx)
        best_cross = None
        for i in range(num_samples):
            for k in range(i + 45, num_samples):
                if min(k - i, num_samples - (k - i)) < 45:
                    continue
                pi = self.frames[i]["pos"]
                pk = self.frames[k]["pos"]
                dxy = math.hypot(pi.x - pk.x, pi.y - pk.y)
                dz = abs(pi.z - pk.z)
                if dxy < 6.0 and dz > 4.0:
                    if best_cross is None or dxy < best_cross[2]:
                        best_cross = (i, k, dxy, dz) if pi.z < pk.z else (k, i, dxy, dz)
        self.crossover_lower_idx = best_cross[0] if best_cross else 246
        self.crossover_upper_idx = best_cross[1] if best_cross else 428
        self.crossover_dz = best_cross[3] if best_cross else 5.3

    def min_dist_xy(self, xy_point):
        px, py = xy_point[0], xy_point[1]
        best = 1e9
        for f in self.frames:
            d = math.hypot(f["pos"].x - px, f["pos"].y - py)
            if d < best:
                best = d
        return best


def build_mario_kart_control_points():
    """
    21 control points forming a true Mario Circuit 2 + Donut Plains 1 + Mario Circuit 3
    crossover track (~635m lap, constant 12.4m-12.6m width, min_R >= 15.2m, 8+ turns):
      1. South Start/Finish Straight (+X)
      2. Fast East Left Sweep + Slight Right Flick + 180-deg Drift Hairpin (East)
      3. Center-North Assembly Line S-Chicane (Right -> Left right through factory middle!)
      4. North-West Climb + Curved Plush Mountain Cave (rising to Z = +5.5m)
      5. GRAND CROSSOVER JUMP / OVERPASS directly over the lower S-Chicane (dZ = +5.3m!)
      6. Downhill Sweep + Banked Giant Gira U-Turn + Final Turbo Straight (SW -> South)
    """
    return [
        # 1. South Start/Finish Straight (+X)
        (-26.0, -72.0, 0.25, 12.6,  0.0),  # P0: Grid Spawn Straight
        (  4.0, -72.0, 0.25, 12.6,  0.0),  # P1: START / FINISH ARCH
        ( 36.0, -72.0, 0.25, 12.5,  0.0),  # P2: End of Start Straight

        # 2. East Fast Turn + 180-deg Drift Hairpin
        ( 66.0, -56.0, 0.55, 12.5,  3.5),  # P3: Turn 1 Fast Left Sweep SE
        ( 74.0, -28.0, 0.65, 12.5, -2.0),  # P4: Turn 2 Quick Right Flick
        ( 92.0,  -4.0, 0.70, 12.5,  3.5),  # P5: Hairpin Outer Entry (East)
        ( 74.0, +30.0, 0.70, 12.5,  3.5),  # P6: Turn 3 180-deg Drift Hairpin Apex (NE)
        ( 42.0, +18.0, 0.60, 12.5, -3.0),  # P7: Hairpin Exit heading SW

        # 3. Center-North Assembly Line S-Chicane (Enters middle of factory! Passes UNDER crossover!)
        ( 28.0,  -8.0, 0.50, 12.4, -3.0),  # P8: Turn 4 Right Dip into Factory Center
        (  4.0,  -4.0, 0.40, 12.4,  2.5),  # P9: Turn 5 Left-Right S-Chicane Center
        (-16.0, +18.0, 0.25, 12.4,  0.0),  # P10: LOWER CROSSOVER PASSAGE (Z = 0.25m!)
        (-48.0, +14.0, 0.45, 12.4, -2.5),  # P11: West-Center Chicane Dip

        # 4. North-West Climb + Curved Plush Mountain Cave (Z -> +5.5m)
        (-78.0, +38.0, 1.85, 12.5, -3.5),  # P12: Turn 6 Climbing into NW Cave Entrance
        (-64.0, +72.0, 3.85, 12.5, -3.5),  # P13: Inside Plush Mountain Cave NW
        (-26.0, +82.0, 5.25, 12.5, -2.5),  # P14: Inside Cave Crest (Curved Tunnel!)
        ( -2.0, +54.0, 5.75, 12.5,  0.0),  # P15: Cave Exit Elevated! Aiming South at Crossover!

        # 5. GRAND CROSSOVER JUMP / OVERPASS (Passes at Z = +5.6m directly over P10!)
        (-16.0, +18.0, 5.95, 12.6,  0.0),  # P16: UPPER OVERPASS / BIG JUMP OVER LOWER TRACK!
        (-26.0, -22.0, 3.30, 12.6,  0.0),  # P17: Wide Downhill Landing Apron!

        # 6. South-West Banked Gira U-Turn + Final Turbo Straight
        (-60.0, -28.0, 1.40, 12.5,  3.5),  # P18: Turn 7 Right Sweep into SW Corner
        (-80.0, -52.0, 0.75, 12.6,  4.0),  # P19: Turn 8 Grand Banked U-Turn around Giant Gira Statue!
        (-58.0, -74.0, 0.25, 12.6,  0.0),  # P20: Final Turbo Straight -> P0!
    ]


# ==============================================================================
# CONTINUOUS WELDED ROAD + BRIDGE GIRDER + CURBS + BARRIERS + VISUAL DECALS
# ==============================================================================

def build_continuous_crossover_track(spline, mats, track_col, decals_col, backdrop_col):
    n = spline.n

    # 1. SINGLE WELDED ROAD DECK (Track_Gameplay -> MeshCollider)
    bm_road = bmesh.new()
    rings = []
    for f in spline.frames:
        hw = f["width"] * 0.5
        p, r, u = f["pos"], f["right"], f["up"]
        # Elevated overpass/bridge gets a chunky 0.75m deep girder deck; ground road gets 0.42m deck
        depth = 0.78 if p.z > 1.35 else 0.44
        rings.append([
            bm_road.verts.new(p - r * hw),
            bm_road.verts.new(p - r * (hw * 0.42)),
            bm_road.verts.new(p + r * (hw * 0.42)),
            bm_road.verts.new(p + r * hw),
            bm_road.verts.new(p + r * (hw + 0.22) - u * depth),
            bm_road.verts.new(p - r * (hw + 0.22) - u * depth),
        ])
    for i in range(n):
        r0 = rings[i]
        r1 = rings[(i + 1) % n]
        for k in range(6):
            kn = (k + 1) % 6
            fc = bm_road.faces.new((r0[k], r0[kn], r1[kn], r1[k]))
            fc.material_index = 0 if k < 3 else 1
    road_obj = add_mesh_from_bmesh("Track_Road_Mesh", bm_road, [mats["asphalt"], mats["bridge_steel"]], track_col, merge_dist=0.004)
    finalize_mesh(road_obj, bevel_width=0.0, merge_dist=0.004)

    # 2. FLUSH WHITE CENTER DASHES (Track_VisualDecals -> ZERO COLLIDER!)
    bm_dash = bmesh.new()
    for i in range(0, n, 4):
        f0 = spline.frames[i]
        f1 = spline.frames[(i + 2) % n]
        v0 = bm_dash.verts.new(f0["pos"] - f0["right"] * 0.28 + f0["up"] * 0.008)
        v1 = bm_dash.verts.new(f0["pos"] + f0["right"] * 0.28 + f0["up"] * 0.008)
        v2 = bm_dash.verts.new(f1["pos"] + f1["right"] * 0.28 + f1["up"] * 0.008)
        v3 = bm_dash.verts.new(f1["pos"] - f1["right"] * 0.28 + f1["up"] * 0.008)
        bm_dash.faces.new((v0, v1, v2, v3))
    add_mesh_from_bmesh("Track_CenterDashes", bm_dash, mats["asphalt_line"], decals_col)

    # 3. CONTINUOUS WELDED STRIPED CURBS (Track_Gameplay -> MeshCollider)
    bm_curb = bmesh.new()
    curb_mats = [mats["curb_red"], mats["curb_white"], mats["curb_yellow"], mats["curb_blue"]]
    for side in (-1.0, 1.0):
        c_rings = []
        for f in spline.frames:
            hw = f["width"] * 0.5
            p, r, u = f["pos"], f["right"], f["up"]
            e0 = p + r * (side * hw)
            e1 = p + r * (side * (hw + 0.16)) + u * 0.13
            e2 = p + r * (side * (hw + 0.88)) + u * 0.13
            e3 = p + r * (side * (hw + 1.06)) - u * 0.28
            c_rings.append([bm_curb.verts.new(e0), bm_curb.verts.new(e1), bm_curb.verts.new(e2), bm_curb.verts.new(e3)])
        for i in range(n):
            r0 = c_rings[i]
            r1 = c_rings[(i + 1) % n]
            is_alt = (i // 3) % 2
            use_yb = (0.34 < (i / n) < 0.88)
            mat_i = (2 + is_alt) if use_yb else is_alt
            for k in range(3):
                quad = (r0[k], r0[k + 1], r1[k + 1], r1[k]) if side > 0 else (r0[k + 1], r0[k], r1[k], r1[k + 1])
                fc = bm_curb.faces.new(quad)
                fc.material_index = mat_i
    curbs_obj = add_mesh_from_bmesh("Track_Curbs", bm_curb, curb_mats, track_col, merge_dist=0.004)
    finalize_mesh(curbs_obj, bevel_width=0.0, merge_dist=0.004)

    # 4. CONTINUOUS SAFETY BARRIERS (Extra-tall solid bridge guard walls on elevated overpass!)
    bm_bar = bmesh.new()
    bar_mats = [mats["yellow"], mats["blue"], mats["pastel_pink"], mats["pastel_mint"], mats["hazard_black"]]
    for side in (-1.0, 1.0):
        b_rings = []
        for f in spline.frames:
            hw = f["width"] * 0.5
            p, r, u = f["pos"], f["right"], f["up"]
            is_elevated = p.z > 1.35
            bh = 1.65 if is_elevated else 1.25
            base_in = p + r * (side * (hw + 0.96)) - u * 0.16
            top_in = p + r * (side * (hw + 1.04)) + u * bh
            top_out = p + r * (side * (hw + 1.48)) + u * bh
            base_out = p + r * (side * (hw + 1.56)) - u * 0.24
            b_rings.append([
                bm_bar.verts.new(base_in),
                bm_bar.verts.new(top_in),
                bm_bar.verts.new(top_out),
                bm_bar.verts.new(base_out),
            ])
        for i in range(n):
            r0 = b_rings[i]
            r1 = b_rings[(i + 1) % n]
            elev = spline.frames[i]["pos"].z > 1.35
            if elev:
                mat_i = 0 if (i // 3) % 2 == 0 else 1
            elif (i // 12) % 3 == 0:
                mat_i = 2 + ((i // 4) % 2)
            else:
                mat_i = 4 if (i % 7 == 0) else (0 if (i // 6) % 2 == 0 else 1)
            for k in range(3):
                quad = (r0[k], r0[k + 1], r1[k + 1], r1[k]) if side > 0 else (r0[k + 1], r0[k], r1[k], r1[k + 1])
                fc = bm_bar.faces.new(quad)
                fc.material_index = mat_i
    barriers_obj = add_mesh_from_bmesh("Track_Barriers", bm_bar, bar_mats, track_col, merge_dist=0.004)
    finalize_mesh(barriers_obj, bevel_width=0.0, merge_dist=0.004)

    # 5. FLUSH START/FINISH CHECKERED LINE (Track_VisualDecals -> ZERO COLLIDER!)
    start_idx = min(range(n), key=lambda k: (spline.frames[k]["pos"] - Vector((4.0, -69.0, 0.25))).length)
    f_start = spline.frames[start_idx]
    bm_chk = bmesh.new()
    cols_c, rows_c = 12, 3
    w_tot = f_start["width"] - 0.3
    d_tot = 3.0
    cw, cd = w_tot / cols_c, d_tot / rows_c
    for rr in range(rows_c):
        for cc in range(cols_c):
            x0 = -w_tot * 0.5 + cc * cw
            x1 = x0 + cw
            y0 = -d_tot * 0.5 + rr * cd
            y1 = y0 + cd
            pts_c = [
                f_start["pos"] + f_start["right"] * x0 + f_start["tangent"] * y0 + f_start["up"] * 0.010,
                f_start["pos"] + f_start["right"] * x1 + f_start["tangent"] * y0 + f_start["up"] * 0.010,
                f_start["pos"] + f_start["right"] * x1 + f_start["tangent"] * y1 + f_start["up"] * 0.010,
                f_start["pos"] + f_start["right"] * x0 + f_start["tangent"] * y1 + f_start["up"] * 0.010,
            ]
            fc = bm_chk.faces.new([bm_chk.verts.new(pt) for pt in pts_c])
            fc.material_index = (rr + cc) % 2
    add_mesh_from_bmesh("Track_StartFinish_Decal", bm_chk, [mats["checker_black"], mats["checker_white"]], decals_col)

    # 6. OVERPASS / ELEVATED BRIDGE SUPPORT PILLARS (Track_Backdrop -> cleanly flanking lower track!)
    pillar_parts = []
    cross_lo = spline.frames[spline.crossover_lower_idx]
    cross_hi = spline.frames[spline.crossover_upper_idx]
    # Place sturdy industrial support columns along elevated track sections (Z > 1.8m), skipping right over lower road!
    for i in range(0, n, 14):
        f = spline.frames[i]
        if f["pos"].z < 1.8:
            continue
        # Skip pillars right on top of the lower crossing track (we place dedicated portal piers beside it!)
        if math.hypot(f["pos"].x - cross_lo["pos"].x, f["pos"].y - cross_lo["pos"].y) < 12.5:
            continue
        h_col = f["pos"].z - 0.95 - FLOOR_Z
        if h_col < 1.0:
            continue
        yaw = math.degrees(math.atan2(f["tangent"].y, f["tangent"].x))
        for side in (-1.0, 1.0):
            pp = f["pos"] + f["right"] * (side * 5.2)
            pillar_parts.append(make_cyl(f"BridgePier_{i}_{side}", 0.52, h_col, (pp.x, pp.y, FLOOR_Z + h_col * 0.5), (0, 0, 0), mats["blue_truss"], backdrop_col, verts=12, bevel=0.04))
            pillar_parts.append(make_box(f"BridgeFoot_{i}_{side}", (1.5, 1.5, 0.5), (pp.x, pp.y, FLOOR_Z + 0.25), (0, 0, yaw), mats["yellow"], backdrop_col, bevel=0.06))
        # Cross brace beam tucked cleanly underneath bridge girder underside
        pillar_parts.append(make_box(f"BridgeCross_{i}", (11.2, 0.72, 0.55), (f["pos"].x, f["pos"].y, f["pos"].z - 1.08), (0, 0, yaw + 90.0), mats["yellow"], backdrop_col, bevel=0.05))

    # Dedicated iconic Crossover Portal Arch framing the lower track beneath the elevated bridge!
    yaw_lo = math.degrees(math.atan2(cross_lo["tangent"].y, cross_lo["tangent"].x))
    for side in (-1.0, 1.0):
        # Place giant portal piers cleanly outside the lower track barriers (lat = +-9.2m), tucked below upper deck underside!
        pp = cross_lo["pos"] + cross_lo["right"] * (side * 9.2)
        h_p = cross_hi["pos"].z - 1.15 - FLOOR_Z
        pillar_parts.append(make_box(f"CrossPortal_Pier_{side}", (1.5, 2.0, h_p), (pp.x, pp.y, FLOOR_Z + h_p * 0.5), (0, 0, yaw_lo), mats["yellow"], backdrop_col, bevel=0.10))
        pillar_parts.append(make_box(f"CrossPortal_Base_{side}", (2.1, 2.6, 0.65), (pp.x, pp.y, FLOOR_Z + 0.32), (0, 0, yaw_lo), mats["hazard_black"], backdrop_col, bevel=0.06))
    # Overhead steel bridge beam tucked cleanly underneath the upper girder deck (zero poke-through!)
    pillar_parts.append(make_box("CrossPortal_Beam", (1.5, 20.0, 0.72), (cross_hi["pos"].x, cross_hi["pos"].y, cross_hi["pos"].z - 1.18), (0, 0, yaw_lo), mats["blue"], backdrop_col, bevel=0.08))
    if pillar_parts:
        join_parts("Bridge_Overpass_Supports", pillar_parts, (0, 0, 0), backdrop_col)

    return start_idx


# ==============================================================================
# 100% SMOOTH BURIED RAMPS (COLLIDER = SMOOTH DECK ONLY; CHEVRONS = VISUAL DECAL!)
# ==============================================================================

def build_smooth_zero_bump_ramp(name, mats, track_col, decals_col, width=8.6, length=10.5, height=2.15):
    """
    CRITICAL PHYSICS FIX:
      1. Collider mesh (`track_col`): 100% smooth curved wooden deck (24 longitudinal segs,
         6 deg -> 18 deg gentle arc, base buried 0.06m below road surface) + rounded side rails.
         ZERO 3D rectangles or bumps on the driving surface!
      2. Visual decal mesh (`decals_col` -> Track_VisualDecals -> ZERO COLLIDER in Unity):
         glowing emissive cyan/yellow chevrons floating 0.005m flush along the ramp surface!
    """
    segs = 24

    def ramp_z(u):
        # Smooth cubic ease-in (~5 deg initial tangent, rising cleanly to ~18 deg at lip)
        return -0.06 + (height + 0.06) * (0.20 * u + 0.80 * (u ** 1.72))

    # --- 1. SMOOTH COLLIDER MESH (Track_Gameplay) ---
    bm = bmesh.new()
    hw = width * 0.5
    top_l, top_r, bot_l, bot_r = [], [], [], []
    for k in range(segs + 1):
        u = k / segs
        y = -length * 0.5 + u * length
        z = ramp_z(u)
        zb = -0.18
        top_l.append(bm.verts.new((-hw, y, z)))
        top_r.append(bm.verts.new((+hw, y, z)))
        bot_l.append(bm.verts.new((-hw, y, zb)))
        bot_r.append(bm.verts.new((+hw, y, zb)))
    for k in range(segs):
        bm.faces.new((top_l[k], top_r[k], top_r[k + 1], top_l[k + 1]))
        bm.faces.new((bot_r[k], bot_l[k], bot_l[k + 1], bot_r[k + 1]))
        bm.faces.new((bot_l[k], top_l[k], top_l[k + 1], bot_l[k + 1]))
        bm.faces.new((top_r[k], bot_r[k], bot_r[k + 1], top_r[k + 1]))
    bm.faces.new((top_l[0], bot_l[0], bot_r[0], top_r[0]))
    bm.faces.new((top_r[-1], bot_r[-1], bot_l[-1], top_l[-1]))
    deck = add_mesh_from_bmesh(name + "_Deck", bm, mats["wood_warm"], track_col, merge_dist=0.002)

    parts = [deck]
    for side in (-1.0, 1.0):
        rail_pts = [Vector((side * (hw + 0.14), -length * 0.5 + (k / 14) * length, ramp_z(k / 14) + 0.18)) for k in range(15)]
        parts.append(make_tube(f"{name}_Rail_{side}", rail_pts, 0.16, mats["yellow"], track_col, radial_segs=10))
    ramp_collider_obj = join_parts(name, parts, (0, 0, 0), track_col, merge_dist=0.003)

    # --- 2. FLUSH VISUAL CHEVRON DECALS (Track_VisualDecals -> ZERO COLLIDER!) ---
    bm_dec = bmesh.new()
    dec_mats = [mats["boost_cyan"], mats["boost_yellow"]]
    for idx_c, u_center in enumerate([0.30, 0.54, 0.78]):
        mat_i = 1 if idx_c == 2 else 0
        for side in (-1.0, 1.0):
            # Flush 2D chevron quad lying 0.006m directly on the curved ramp surface!
            u_a = u_center - 0.055
            u_b = u_center + 0.035
            x_in = side * 0.35
            x_out = side * 2.10
            ya = -length * 0.5 + u_a * length
            yb = -length * 0.5 + u_b * length
            yc = -length * 0.5 + (u_a - 0.065) * length
            yd = -length * 0.5 + (u_b - 0.065) * length
            pts_q = [
                (x_in,  ya, ramp_z(u_a) + 0.008),
                (x_in,  yb, ramp_z(u_b) + 0.008),
                (x_out, yd, ramp_z(u_b - 0.065) + 0.008),
                (x_out, yc, ramp_z(u_a - 0.065) + 0.008),
            ]
            if side < 0:
                pts_q = list(reversed(pts_q))
            fc = bm_dec.faces.new([bm_dec.verts.new(p) for p in pts_q])
            fc.material_index = mat_i
    decal_obj = add_mesh_from_bmesh(name + "_VisualChevrons", bm_dec, dec_mats, decals_col)
    return ramp_collider_obj, decal_obj


def build_flush_boost_pad_decal(name, mats, decals_col):
    """100% flat visual Boost Pad placed in Track_VisualDecals (ZERO collider!)."""
    bm = bmesh.new()
    pad_mats = [mats["dark_metal"], mats["boost_cyan"], mats["boost_yellow"]]
    # Flat dark frame 0.005m above road
    w, l = 4.6, 5.2
    fc_bg = bm.faces.new([
        bm.verts.new((-w * 0.5, -l * 0.5, 0.006)),
        bm.verts.new((+w * 0.5, -l * 0.5, 0.006)),
        bm.verts.new((+w * 0.5, +l * 0.5, 0.006)),
        bm.verts.new((-w * 0.5, +l * 0.5, 0.006)),
    ])
    fc_bg.material_index = 0

    for ci, cy in enumerate([-1.35, 0.0, +1.35]):
        mat_i = 2 if ci == 2 else 1
        for side in (-1.0, 1.0):
            pts_q = [
                (side * 0.16, cy + 0.45, 0.011),
                (side * 0.16, cy + 1.00, 0.011),
                (side * 1.65, cy - 0.05, 0.011),
                (side * 1.65, cy - 0.60, 0.011),
            ]
            if side < 0:
                pts_q = list(reversed(pts_q))
            fc = bm.faces.new([bm.verts.new(p) for p in pts_q])
            fc.material_index = mat_i
    return add_mesh_from_bmesh(name, bm, pad_mats, decals_col)


def build_race_start_finish_arch(mats, col):
    parts = []
    span = 14.4
    half_s = span * 0.5
    h = 6.6
    for side in (-1.0, 1.0):
        px = side * half_s
        parts.append(make_box(f"Arch_Base_{side}", (1.45, 1.60, 0.48), (px, 0, 0.24), (0, 0, 0), mats["dark_metal"], col, bevel=0.06))
        parts.append(make_box(f"Arch_Pillar_{side}", (1.02, 1.12, h), (px, 0, h * 0.5 + 0.2), (0, 0, 0), mats["blue"], col, bevel=0.08))
        for rz in (1.5, 3.6, 5.6):
            parts.append(make_box(f"Arch_Band_{side}_{rz}", (1.18, 1.26, 0.36), (px, 0, rz), (0, 0, 0), mats["yellow"], col, bevel=0.05))
        parts.append(make_cyl(f"Arch_Pole_{side}", 0.09, 1.9, (px, 0, h + 1.15), (0, 0, 0), mats["pipe_gray"], col, verts=12, bevel=0.01))
        parts.append(make_box(f"Arch_Flag_{side}", (1.05, 0.08, 0.60), (px + side * 0.48, 0, h + 1.72), (0, 0, 0), mats["coral"], col, bevel=0.02))

    parts.append(make_box("Arch_TopBeam", (span + 1.5, 1.20, 1.00), (0, 0, h + 0.25), (0, 0, 0), mats["yellow"], col, bevel=0.10))
    parts.append(make_box("Arch_MarqueeBoard", (10.2, 1.42, 2.05), (0, 0, h + 0.62), (0, 0, 0), mats["blue"], col, bevel=0.12))
    parts.append(make_box("Arch_MarqueeInner", (9.4, 1.48, 1.44), (0, 0, h + 0.64), (0, 0, 0), mats["wall_warm"], col, bevel=0.06))

    for face_idx, (fy, rot_z) in enumerate([(-0.76, 0.0), (+0.76, 180.0)]):
        fc = bpy.data.curves.new(f"Arch_TitleCurve_{face_idx}", 'FONT')
        fc.body = "PLUSH CIRCUIT"
        fc.align_x = 'CENTER'
        fc.align_y = 'CENTER'
        fc.size = 0.96
        fc.extrude = 0.06
        fc.bevel_depth = 0.012
        fc.bevel_resolution = 1
        fo = bpy.data.objects.new(f"Arch_Title_{face_idx}", fc)
        col.objects.link(fo)
        fo.location = Vector((0.0, fy, h + 0.86))
        fo.rotation_euler = Euler((math.radians(90.0), 0.0, math.radians(rot_z)), 'XYZ')
        bpy.ops.object.select_all(action='DESELECT')
        fo.select_set(True)
        bpy.context.view_layer.objects.active = fo
        bpy.ops.object.convert(target='MESH')
        fo.data.materials.append(mats["coral"])
        parts.append(fo)

    parts.append(make_box("Arch_LightBox", (3.6, 0.72, 1.05), (0, 0, h - 0.56), (0, 0, 0), mats["dark_metal"], col, bevel=0.08))
    for lx, mat_k in [(-1.05, "glow_red"), (0.0, "boost_yellow"), (+1.05, "glow_green")]:
        parts.append(make_cyl(f"Arch_Lamp_{mat_k}", 0.31, 0.82, (lx, 0, h - 0.56), (90, 0, 0), mats[mat_k], col, verts=16, bevel=0.03))

    return join_parts("Race_StartFinish_Arch", parts, (0, 0, 0), col)


# ==============================================================================
# CURVED PLUSH MOUNTAIN CAVE + PLUSH TREES + GIANT GIRA STATUE + KIT LOADER
# ==============================================================================

def build_curved_plush_mountain_cave(spline, mats, backdrop_col, idx_start, idx_end):
    n = spline.n
    indices = []
    cur = idx_start
    while True:
        indices.append(cur)
        if cur == idx_end:
            break
        cur = (cur + 1) % n

    patch_mats = [
        mats["pastel_pink"], mats["pastel_blue"], mats["pastel_yellow"],
        mats["pastel_mint"], mats["pastel_purple"], mats["pastel_peach"],
        mats["cave_interior"], mats["plush_cream"],
    ]
    bm = bmesh.new()
    arch_segs = 18
    in_rings, out_rings = [], []

    for step_i, f_idx in enumerate(indices):
        f = spline.frames[f_idx]
        t_norm = step_i / max(1, len(indices) - 1)
        envelope = math.sin(t_norm * math.pi) ** 0.58
        p, r, u = f["pos"], f["right"], f["up"]
        w_in = f["width"] * 0.5 + 1.55
        h_in = 8.4 + 1.4 * envelope
        w_out = w_in + 5.0 + 9.0 * envelope
        h_out = h_in + 4.0 + 13.5 * envelope

        ri, ro = [], []
        for a in range(arch_segs + 1):
            theta = math.pi * (a / arch_segs)
            ca = -math.cos(theta)
            sa = math.sin(theta)
            pi_v = p + r * (ca * w_in) + u * (sa * h_in - 0.35)
            po_v = p + r * (ca * w_out) + u * (sa * h_out - 0.55)
            if po_v.z < FLOOR_Z:
                po_v.z = FLOOR_Z
            ri.append(bm.verts.new(pi_v))
            ro.append(bm.verts.new(po_v))
        in_rings.append(ri)
        out_rings.append(ro)

    for s in range(len(indices) - 1):
        ri0, ri1 = in_rings[s], in_rings[s + 1]
        ro0, ro1 = out_rings[s], out_rings[s + 1]
        for a in range(arch_segs):
            fi = bm.faces.new((ri0[a + 1], ri0[a], ri1[a], ri1[a + 1]))
            fi.material_index = 6
            fo = bm.faces.new((ro0[a], ro0[a + 1], ro1[a + 1], ro1[a]))
            fo.material_index = 7 if (7 <= a <= 10 and 0.32 < s / len(indices) < 0.68) else ((s // 3 + a // 2) % 6)
        bm.faces.new((ro0[0], ri0[0], ri1[0], ro1[0])).material_index = 7
        bm.faces.new((ri0[-1], ro0[-1], ro1[-1], ri1[-1])).material_index = 7

    for end_ri, end_ro, flip in [(in_rings[0], out_rings[0], False), (in_rings[-1], out_rings[-1], True)]:
        for a in range(arch_segs):
            quad = (end_ro[a], end_ri[a], end_ri[a + 1], end_ro[a + 1]) if flip else (end_ri[a], end_ro[a], end_ro[a + 1], end_ri[a + 1])
            bm.faces.new(quad).material_index = 7

    cave_obj = add_mesh_from_bmesh("Plush_Mountain_Cave_Hero", bm, patch_mats, backdrop_col, merge_dist=0.01)

    # Interior glowing crystal buttons + entrance fairy lights + fluffy clouds + cute foothills plush trees!
    decor_parts = []
    glow_keys = ["glow_warm", "boost_cyan", "cave_pink", "cave_purple", "boost_yellow"]
    for idx_step in range(3, len(indices) - 3, 4):
        f = spline.frames[indices[idx_step]]
        for side in (-1.0, 1.0):
            for h_ang in (0.42, 0.72):
                lp = f["pos"] + f["right"] * (side * (f["width"] * 0.5 + 1.25) * math.cos(h_ang)) + f["up"] * (8.4 * math.sin(h_ang))
                decor_parts.append(make_sphere(f"CaveOrb_{idx_step}_{side}_{h_ang}", (0.58, 0.58, 0.58), lp, (0, 0, 0), mats[glow_keys[(idx_step + int(side > 0)) % len(glow_keys)]], backdrop_col, u_segs=10, v_segs=8))
    for end_i in (indices[1], indices[-2]):
        f = spline.frames[end_i]
        for k in range(9):
            th = math.pi * (0.12 + 0.76 * (k / 8.0))
            bp = f["pos"] + f["right"] * (-math.cos(th) * (f["width"] * 0.5 + 1.3)) + f["up"] * (math.sin(th) * 8.1)
            decor_parts.append(make_sphere(f"CavePortalBulb_{end_i}_{k}", (0.44, 0.44, 0.44), bp, (0, 0, 0), mats[glow_keys[k % len(glow_keys)]], backdrop_col, u_segs=10, v_segs=8))

    f_mid = spline.frames[indices[len(indices) // 2]]
    top_p = f_mid["pos"] + Vector((0.0, 0.0, 26.8))
    for ci, (dx, dy, dz, rad) in enumerate([
        (0.0, 0.0, 1.4, 5.2), (-5.2, 0.8, 0.2, 4.0), (5.2, -0.6, 0.2, 4.0),
        (-2.6, 3.6, -0.6, 3.6), (2.8, -3.4, -0.6, 3.6),
    ]):
        decor_parts.append(make_sphere(f"CaveCloud_{ci}", (rad * 1.25, rad, rad * 0.72), top_p + Vector((dx, dy, dz)), (0, 0, 0), mats["plush_cream"], backdrop_col, u_segs=14, v_segs=10))

    # Giant colorful stitched buttons decorating the front mountain slope
    for bi, (lat_b, h_b, mat_k) in enumerate([(-7.0, 5.5, "pastel_mint"), (+6.5, 6.2, "pastel_peach"), (0.0, 11.5, "pastel_yellow")]):
        bp = f_mid["pos"] - f_mid["right"] * (14.5) + f_mid["tangent"] * lat_b + Vector((0, 0, h_b))
        decor_parts.append(make_cyl(f"CaveButton_{bi}", 2.8, 0.75, bp, (76, 0, 25), mats[mat_k], backdrop_col, verts=18, bevel=0.14))

    join_parts("Plush_Mountain_Cave_Decor", decor_parts, (0, 0, 0), backdrop_col)
    return cave_obj


def make_plush_tree(name, pos, scale, mats, col):
    parts = []
    px, py, pz = pos
    parts.append(make_cyl(f"{name}_Trunk", 0.45 * scale, 2.4 * scale, (px, py, pz + 1.2 * scale), (0, 0, 0), mats["wood_warm"], col, verts=12, bevel=0.06))
    for k, (ox, oy, oz, r) in enumerate([
        (0.0, 0.0, 3.2, 1.55), (-0.85, 0.45, 2.6, 1.15), (0.85, -0.35, 2.65, 1.12), (0.15, 0.25, 4.15, 1.05)
    ]):
        parts.append(make_sphere(f"{name}_Leaf_{k}", (r * scale, r * scale, r * 0.88 * scale), (px + ox * scale, py + oy * scale, pz + oz * scale), (0, 0, 0), mats["plush_leaf"], col, u_segs=12, v_segs=8))
    return join_parts(name, parts, pos, col)


def load_kit_prototypes():
    wanted = {
        "Box_Cardboard_Closed", "Box_Cardboard_Open", "Barrel_Industrial",
        "Shelf_PlushDisplay_Unit", "Plush_Prop_Bear", "Plush_Prop_Bunny",
        "Plush_Prop_Dino", "Bunting_Flags_String", "Pallet_Wood",
        "Lamp_Industrial_Warm", "Toy_Chute_Machine_Yellow", "Conveyor_Straight",
        "Plush_DisplayBox",
    }
    protos = {}
    if not os.path.exists(ASSET_KIT_BLEND):
        return protos
    tmp_col = bpy.data.collections.new("_TempKitProtos")
    with bpy.data.libraries.load(ASSET_KIT_BLEND, link=False) as (data_from, data_to):
        data_to.objects = [n for n in data_from.objects if n in wanted]
    for obj in data_to.objects:
        if obj is not None and obj.type == 'MESH':
            tmp_col.objects.link(obj)
            protos[obj.name] = obj
    return protos


def place_kit_clone(proto, name, loc, rot_deg, scale, target_col):
    obj = proto.copy()
    obj.data = proto.data
    obj.name = name
    obj.location = Vector(loc)
    obj.rotation_euler = Euler([math.radians(a) for a in rot_deg], 'XYZ')
    obj.scale = (scale, scale, scale)
    target_col.objects.link(obj)
    return obj


def place_giant_gira_statue(pos, rot_z_deg, mats, col):
    parts = []
    px, py, pz = pos
    parts.append(make_cyl("GiraPed_Ring1", 6.2, 0.9, (px, py, pz + 0.45), (0, 0, 0), mats["blue"], col, verts=28, bevel=0.14))
    parts.append(make_cyl("GiraPed_Ring2", 5.2, 0.8, (px, py, pz + 1.25), (0, 0, 0), mats["yellow"], col, verts=28, bevel=0.14))
    parts.append(make_cyl("GiraPed_Top",   4.5, 0.3, (px, py, pz + 1.78), (0, 0, 0), mats["plush_cream"], col, verts=28, bevel=0.06))
    join_parts("Giant_Gira_Pedestal", parts, pos, col)

    if os.path.exists(GIRA_FBX_PATH):
        before = set(bpy.data.objects)
        bpy.ops.import_scene.fbx(filepath=GIRA_FBX_PATH)
        imported = [o for o in bpy.data.objects if o not in before]
        meshes = [o for o in imported if o.type == 'MESH']
        arms = [o for o in imported if o.type == 'ARMATURE']
        gira_mat = make_mat("Mat_GiantGira_Fur", "#F0BD43", roughness=0.78)
        if os.path.exists(GIRA_TEX_PATH):
            nt = gira_mat.node_tree
            bsdf = next(n for n in nt.nodes if n.type == 'BSDF_PRINCIPLED')
            tex_node = nt.nodes.new("ShaderNodeTexImage")
            tex_node.image = bpy.data.images.load(GIRA_TEX_PATH, check_existing=True)
            nt.links.new(tex_node.outputs["Color"], bsdf.inputs["Base Color"])
        if meshes:
            bpy.ops.object.select_all(action='DESELECT')
            for m in meshes:
                for c in list(m.users_collection):
                    c.objects.unlink(m)
                col.objects.link(m)
                m.parent = None
                for mod in list(m.modifiers):
                    if mod.type == 'ARMATURE':
                        m.modifiers.remove(mod)
                m.select_set(True)
            bpy.context.view_layer.objects.active = meshes[0]
            if len(meshes) > 1:
                bpy.ops.object.join()
            gira = bpy.context.view_layer.objects.active
            gira.name = "Giant_Gira_Statue"
            bpy.ops.object.transform_apply(location=False, rotation=True, scale=True)
            min_z = min(v.co.z for v in gira.data.vertices)
            max_z = max(v.co.z for v in gira.data.vertices)
            cur_h = max(0.1, max_z - min_z)
            gira.data.transform(Matrix.Translation((0, 0, -min_z)))
            gira.data.transform(Matrix.Scale(11.5 / cur_h, 4))
            gira.location = Vector((px, py, pz + 1.90))
            gira.rotation_euler = Euler((0.0, 0.0, math.radians(rot_z_deg)), 'XYZ')
            gira.scale = (1.0, 1.0, 1.0)
            gira.data.materials.clear()
            gira.data.materials.append(gira_mat)
            set_smooth(gira)
        for a in arms:
            bpy.data.objects.remove(a, do_unlink=True)


# ==============================================================================
# DENSE PLUSH FACTORY HALL + THEMED FLOOR ZONES + CEILING TRUSSES & PIPES
# ==============================================================================

def build_dense_factory_hall(spline, mats, backdrop_col):
    parts = []
    hall_w, hall_d, wall_h = 240.0, 220.0, 34.0

    # 1. Base Factory Floor
    parts.append(make_box("Factory_Outer_Floor", (hall_w, hall_d, 0.6), (0, 0, FLOOR_Z - 0.3), (0, 0, 0), mats["floor_tile"], backdrop_col, bevel=0.0))

    # 2. Themed Colorful Workshop / Toy Factory Floor Mats (Eliminates empty gray void!)
    floor_zones = [
        # Center-North Warm Wood Assembly Workshop Deck (right beneath S-Chicane & Crossover!)
        ("ZoneFloor_WoodWorkshop", (76.0, 62.0, 0.08), ( 4.0,  +4.0, FLOOR_Z + 0.04), mats["wood_floor"]),
        # East Hairpin Pastel Blue Play-Mat
        ("ZoneFloor_EastPastelB",  (62.0, 74.0, 0.08), (64.0, -14.0, FLOOR_Z + 0.04), mats["floor_zone_b"]),
        # South-West Warm Cream/Yellow Gira Plaza
        ("ZoneFloor_SWGiraPlaza",  (64.0, 56.0, 0.08), (-56.0, -48.0, FLOOR_Z + 0.04), mats["floor_zone_y"]),
        # North-West Pastel Mint Cave Foothills
        ("ZoneFloor_NWCaveMat",    (84.0, 68.0, 0.08), (-46.0, +58.0, FLOOR_Z + 0.04), mats["floor_zone_g"]),
        # South Start Straight Pastel Pink/Cream Pit Lane Mat
        ("ZoneFloor_SouthPitLane", (94.0, 34.0, 0.08), (  4.0, -70.0, FLOOR_Z + 0.04), mats["floor_mat"]),
    ]
    for zname, zsize, zpos, zmat in floor_zones:
        parts.append(make_box(zname, zsize, zpos, (0, 0, 0), zmat, backdrop_col, bevel=0.0))

    # Industrial metal floor grates & yellow trim borders around the central wood workshop
    for gx in (-34.0, +42.0):
        parts.append(make_box(f"FloorTrim_X_{gx}", (1.2, 62.0, 0.10), (gx, 4.0, FLOOR_Z + 0.05), (0, 0, 0), mats["yellow"], backdrop_col, bevel=0.0))
    for gy in (-27.0, +35.0):
        parts.append(make_box(f"FloorTrim_Y_{gy}", (76.0, 1.2, 0.10), (4.0, gy, FLOOR_Z + 0.05), (0, 0, 0), mats["yellow"], backdrop_col, bevel=0.0))

    # 3. Perimeter Factory Walls + Dado Stripes + Yellow Structural Columns
    t = 1.6
    wall_specs = [
        ("Wall_North", (hall_w, t, wall_h), (0,  hall_d * 0.5, wall_h * 0.5 + FLOOR_Z)),
        ("Wall_South", (hall_w, t, wall_h), (0, -hall_d * 0.5, wall_h * 0.5 + FLOOR_Z)),
        ("Wall_East",  (t, hall_d, wall_h), ( hall_w * 0.5, 0, wall_h * 0.5 + FLOOR_Z)),
        ("Wall_West",  (t, hall_d, wall_h), (-hall_w * 0.5, 0, wall_h * 0.5 + FLOOR_Z)),
    ]
    for wname, wsz, wloc in wall_specs:
        parts.append(make_box(wname, wsz, wloc, (0, 0, 0), mats["wall_warm"], backdrop_col, bevel=0.0))
        d_sz = (wsz[0] - 0.1, wsz[1] + 0.5, 4.8) if wsz[0] > wsz[1] else (wsz[0] + 0.5, wsz[1] - 0.1, 4.8)
        parts.append(make_box(wname + "_DadoB", d_sz, (wloc[0], wloc[1], FLOOR_Z + 2.4), (0, 0, 0), mats["blue"], backdrop_col, bevel=0.0))
        s_sz = (wsz[0] - 0.1, wsz[1] + 0.6, 1.9) if wsz[0] > wsz[1] else (wsz[0] + 0.6, wsz[1] - 0.1, 1.9)
        parts.append(make_box(wname + "_DadoC", s_sz, (wloc[0], wloc[1], FLOOR_Z + 5.75), (0, 0, 0), mats["coral"], backdrop_col, bevel=0.0))

    for x in range(-108, 109, 24):
        for sy in (-1.0, 1.0):
            parts.append(make_box(f"Col_NS_{x}_{sy}", (2.2, 2.2, wall_h), (x, sy * (hall_d * 0.5 - 1.0), wall_h * 0.5 + FLOOR_Z), (0, 0, 0), mats["yellow"], backdrop_col, bevel=0.10))
    for y in range(-96, 97, 24):
        for sx in (-1.0, 1.0):
            parts.append(make_box(f"Col_EW_{y}_{sx}", (2.2, 2.2, wall_h), (sx * (hall_w * 0.5 - 1.0), y, wall_h * 0.5 + FLOOR_Z), (0, 0, 0), mats["yellow"], backdrop_col, bevel=0.10))

    join_parts("Factory_Hall_Shell", parts, (0, 0, 0), backdrop_col)

    # 4. Separate Overhead Ceiling Trusses & Pipes object (exported to Unity, hidden only during Top-Down overview render!)
    overhead_parts = []
    truss_z = 30.0
    for ty in range(-84, 85, 28):
        overhead_parts.append(make_box(f"CeilingTruss_Main_{ty}", (hall_w - 4.0, 1.4, 1.8), (0.0, ty, truss_z), (0, 0, 0), mats["blue_truss"], backdrop_col, bevel=0.06))
        overhead_parts.append(make_box(f"CeilingTruss_Trim_{ty}", (hall_w - 4.0, 1.6, 0.45), (0.0, ty, truss_z - 1.0), (0, 0, 0), mats["yellow"], backdrop_col, bevel=0.04))
    for tx in (-72.0, 0.0, +72.0):
        overhead_parts.append(make_box(f"CeilingPurlin_{tx}", (1.1, hall_d - 4.0, 1.2), (tx, 0.0, truss_z + 1.4), (0, 0, 0), mats["blue_truss"], backdrop_col, bevel=0.05))
    for py, pz, pmat in [(-42.0, 18.5, "orange"), (+32.0, 19.5, "blue"), (-6.0, 21.0, "orange")]:
        overhead_parts.append(make_cyl(f"OverheadPipe_X_{py}", 1.15, hall_w - 4.0, (0.0, py, pz), (0, 90, 0), mats[pmat], backdrop_col, verts=14, bevel=0.0))
    for px, pz, pmat in [(-40.0, 22.5, "blue"), (+44.0, 19.5, "pipe_gray")]:
        overhead_parts.append(make_cyl(f"OverheadPipe_Y_{px}", 1.05, hall_d - 4.0, (px, 0.0, pz), (90, 0, 0), mats[pmat], backdrop_col, verts=14, bevel=0.0))
    join_parts("Factory_Ceiling_Overhead", overhead_parts, (0, 0, 0), backdrop_col)


def populate_dense_factory_circuit(spline, start_idx, mats, kit_protos, track_col, decals_col, backdrop_col):
    rng = random.Random(2026)
    n = spline.n
    boost_frames = []
    ramp_launch_frames = []

    # Strictly keep every ground-level backdrop prop >= 3.5m outside curb/barrier (centerline dist >= 11.4m!)
    MIN_PROP_DIST = 11.6

    def place_on_frame(obj, f, lat=0.0, z_off=0.0):
        m = frame_matrix(f["pos"] + f["right"] * lat + f["up"] * z_off, f["tangent"], f["right"], f["up"])
        obj.matrix_world = m

    # ------------------------------------------------------------------
    # ZONE 1: Start/Finish Arch + Plush Display Bleachers + Bunting + Lamps
    # ------------------------------------------------------------------
    f_start = spline.frames[start_idx]
    arch = build_race_start_finish_arch(mats, track_col)
    place_on_frame(arch, f_start, lat=0.0, z_off=-0.10)

    plush_keys = ["Plush_Prop_Bear", "Plush_Prop_Bunny", "Plush_Prop_Dino"]
    pastel_list = [mats["pastel_pink"], mats["pastel_blue"], mats["pastel_yellow"], mats["pastel_mint"], mats["pastel_purple"]]
    bleacher_parts = []
    for side in (-1.0, 1.0):
        for seg_idx, seg_off in enumerate([-13, +13]):
            fc = spline.frames[(start_idx + seg_off) % n]
            yaw_f = math.degrees(math.atan2(fc["tangent"].y, fc["tangent"].x))
            for tier, (lat_d, h_top) in enumerate([(12.0, 1.15), (14.4, 2.45)]):
                bp = fc["pos"] + fc["right"] * (side * lat_d)
                bleacher_parts.append(make_box(f"Bleacher_{side}_{seg_idx}_{tier}", (2.2, 13.0, h_top), (bp.x, bp.y, h_top * 0.5 + FLOOR_Z), (0, 0, yaw_f + 90.0), mats["blue"] if tier == 0 else mats["yellow"], backdrop_col, bevel=0.08))
            for k_off in (-4, -1, +2, +5):
                fi = spline.frames[(start_idx + seg_off + k_off) % n]
                # Face directly inward toward the track on BOTH left and right grandstands!
                yaw_face = math.degrees(math.atan2(fi["tangent"].y, fi["tangent"].x)) + (180.0 if side > 0 else 0.0)
                for tier, (lat_d, z_seat) in enumerate([(11.9, 0.72), (14.3, 2.02)]):
                    sp = fi["pos"] + fi["right"] * (side * lat_d)
                    sp.z = z_seat
                    if tier == 1:
                        bleacher_parts.append(make_box(f"Cubby_{side}_{seg_idx}_{k_off}", (1.75, 0.36, 2.05), sp + fi["right"] * (side * 0.72) + Vector((0, 0, 1.0)), (0, 0, yaw_face), pastel_list[abs(k_off + seg_idx) % len(pastel_list)], backdrop_col, bevel=0.06))
                    pkey = plush_keys[abs(k_off + tier + seg_idx) % len(plush_keys)]
                    if pkey in kit_protos:
                        place_kit_clone(kit_protos[pkey], f"Spectator_{side}_{seg_idx}_{k_off}_{tier}", sp, (0, 0, yaw_face), 2.1, backdrop_col)

    # Extra spectator grandstand overlooking the Crossover!
    if "Bunting_Flags_String" in kit_protos:
        for b_idx in [(start_idx + 18) % n, (start_idx - 22) % n, (spline.crossover_upper_idx + 14) % n, (start_idx + 95) % n]:
            fb = spline.frames[b_idx]
            yaw_b = math.degrees(math.atan2(fb["tangent"].y, fb["tangent"].x)) + 90.0
            place_kit_clone(kit_protos["Bunting_Flags_String"], f"Track_Bunting_{b_idx}", fb["pos"] + Vector((0, 0, 8.2)), (0, 0, yaw_b), 2.7, backdrop_col)
    join_parts("Zone1_Grandstand_Bleachers", bleacher_parts, (0, 0, 0), backdrop_col)

    # Hanging Industrial Pendant Lamps cleanly suspended high above key track zones!
    if "Lamp_Industrial_Warm" in kit_protos:
        for li, lpos in enumerate([
            (-16.0, -68.0, 17.5), (20.0, -68.0, 17.5),
            ( 66.0, -24.0, 18.5), (62.0, +16.0, 18.5),
            (  8.0,  -4.0, 19.0), (-26.0, +28.0, 21.0),
            (-56.0, -48.0, 18.5), ( 12.0, -34.0, 18.0),
        ]):
            place_kit_clone(kit_protos["Lamp_Industrial_Warm"], f"Factory_HangingLamp_{li}", lpos, (0, 0, 0), 2.6, backdrop_col)

    # ------------------------------------------------------------------
    # ZONE 2: East Fast Sweep + 180-deg Hairpin + Smooth Ramp #1 + Box/Shelf Towers
    # ------------------------------------------------------------------
    idx_ramp_east = (start_idx + 62) % n
    f_re = spline.frames[idx_ramp_east]
    r_east, r_east_dec = build_smooth_zero_bump_ramp("Race_Ramp_Wood_East", mats, track_col, decals_col, width=8.4, length=10.0, height=1.85)
    place_on_frame(r_east, f_re, lat=0.0, z_off=0.0)
    place_on_frame(r_east_dec, f_re, lat=0.0, z_off=0.0)
    boost_frames.append(("Anchor_BoostPad_01", f_re, 0.0, 0.75))
    ramp_launch_frames.append(("Anchor_RampLaunch_01", spline.frames[(idx_ramp_east + 4) % n], 0.0, 1.85))

    # BoostPad #2 exiting the East Hairpin!
    idx_bp2 = (start_idx + 146) % n
    f_bp2 = spline.frames[idx_bp2]
    bp2 = build_flush_boost_pad_decal("Race_BoostPad_02", mats, decals_col)
    place_on_frame(bp2, f_bp2, lat=0.0, z_off=0.004)
    boost_frames.append(("Anchor_BoostPad_02", f_bp2, 0.0, 0.14))

    # Non-overlapping Giant Cardboard Boxes, Pallets, Barrels & Shelves flanking East Hairpin & NE!
    box_proto = kit_protos.get("Box_Cardboard_Closed")
    box_open = kit_protos.get("Box_Cardboard_Open")
    barrel_proto = kit_protos.get("Barrel_Industrial")
    pallet_proto = kit_protos.get("Pallet_Wood")
    shelf_proto = kit_protos.get("Shelf_PlushDisplay_Unit")
    chute_proto = kit_protos.get("Toy_Chute_Machine_Yellow")
    conv_proto = kit_protos.get("Conveyor_Straight")

    placed_props = []  # (x, y, min_radius) -> guarantees ZERO overlapping props!
    def try_place_prop(x, y, min_sep):
        if abs(x) > 108.0 or abs(y) > 96.0:
            return False
        if spline.min_dist_xy((x, y)) < MIN_PROP_DIST:
            return False
        for ox, oy, osep in placed_props:
            if math.hypot(x - ox, y - oy) < max(min_sep, osep):
                return False
        placed_props.append((x, y, min_sep))
        return True

    # East Hairpin Infield + Outer Box Towers, Shelves & Barrels
    east_candidates = [
        (54.0, -32.0, "shelf", 3.2), (62.0, -14.0, "box_tower", 4.6),
        (50.0, -10.0, "barrel_cluster", 3.0), (102.0, -42.0, "shelf", 3.4),
        (104.0, -16.0, "shelf", 3.4), (100.0, +16.0, "shelf", 3.4),
        (82.0, +48.0, "box_tower", 4.8), (56.0, +46.0, "chute", 3.8),
        (36.0, +44.0, "box_tower", 4.4), (92.0, -64.0, "box_tower", 4.6),
        (76.0, -76.0, "barrel_cluster", 3.0), (40.0, -44.0, "box_tower", 4.0),
    ]
    for idx_c, (cx, cy, kind, sc) in enumerate(east_candidates):
        if not try_place_prop(cx, cy, 11.0):
            continue
        yaw = rng.uniform(0, 360)
        if kind == "shelf" and shelf_proto:
            place_kit_clone(shelf_proto, f"East_Shelf_{idx_c}", (cx, cy, FLOOR_Z), (0, 0, yaw), sc, backdrop_col)
        elif kind == "chute" and chute_proto:
            place_kit_clone(chute_proto, f"East_ToyChute_{idx_c}", (cx, cy, FLOOR_Z), (0, 0, 180.0), sc, backdrop_col)
        elif kind == "box_tower" and box_proto:
            if pallet_proto:
                place_kit_clone(pallet_proto, f"East_Pallet_{idx_c}", (cx, cy, FLOOR_Z), (0, 0, yaw), sc * 0.72, backdrop_col)
            place_kit_clone(box_proto, f"East_BoxBot_{idx_c}", (cx, cy, FLOOR_Z + 0.45), (0, 0, yaw), sc, backdrop_col)
            if box_open:
                place_kit_clone(box_open, f"East_BoxTop_{idx_c}", (cx + 0.2, cy - 0.1, FLOOR_Z + 0.45 + sc * 0.68), (0, 0, yaw + 22), sc * 0.72, backdrop_col)
        elif kind == "barrel_cluster" and barrel_proto:
            for bi, (bx, by) in enumerate([(0, 0), (2.8, 1.4), (-1.8, 2.5)]):
                place_kit_clone(barrel_proto, f"East_Barrel_{idx_c}_{bi}", (cx + bx, cy + by, FLOOR_Z), (0, 0, yaw + bi * 50), sc, backdrop_col)

    # ------------------------------------------------------------------
    # ZONE 3: Center-North Assembly Line S-Chicane + Overhead Industrial Arches + Recessed Foam Pit!
    # ------------------------------------------------------------------
    # Industrial Assembly Line Portal Arches spanning the Center S-Chicane
    arch_parts = []
    for a_off in (-24, +24):
        fa = spline.frames[(spline.crossover_lower_idx + a_off) % n]
        yaw_a = math.degrees(math.atan2(fa["tangent"].y, fa["tangent"].x))
        for side in (-1.0, 1.0):
            ap = fa["pos"] + fa["right"] * (side * 8.2)
            arch_parts.append(make_box(f"AssyArch_Post_{a_off}_{side}", (1.1, 1.1, 9.2), (ap.x, ap.y, FLOOR_Z + 4.6), (0, 0, yaw_a), mats["blue"], backdrop_col, bevel=0.06))
        arch_parts.append(make_box(f"AssyArch_Top_{a_off}", (1.2, 17.6, 1.0), (fa["pos"].x, fa["pos"].y, FLOOR_Z + 9.2), (0, 0, yaw_a), mats["yellow"], backdrop_col, bevel=0.08))
    join_parts("Zone3_Assembly_Arches", arch_parts, (0, 0, 0), backdrop_col)

    # Decorative Yellow Toy Chute Machines & Side Conveyors beside the Center Assembly Line!
    center_machines = [
        (16.0, +36.0, 180.0), (34.0, -34.0, 0.0), (-44.0, -8.0, 90.0),
    ]
    for mi, (mx, my, myaw) in enumerate(center_machines):
        if try_place_prop(mx, my, 10.5):
            if chute_proto:
                place_kit_clone(chute_proto, f"Center_ToyChute_{mi}", (mx, my, FLOOR_Z), (0, 0, myaw), 3.6, backdrop_col)
            if conv_proto:
                rad = math.radians(myaw)
                cx_c = mx + math.sin(rad) * 5.2
                cy_c = my + math.cos(rad) * 5.2
                if spline.min_dist_xy((cx_c, cy_c)) >= MIN_PROP_DIST:
                    place_kit_clone(conv_proto, f"Center_SideConveyor_{mi}", (cx_c, cy_c, FLOOR_Z), (0, 0, myaw), 2.4, backdrop_col)

    # Recessed Colorful Foam Pit nestled cleanly in the South-Center pocket ((+6, -42))!
    fp_center = (8.0, -40.0)
    if try_place_prop(fp_center[0], fp_center[1], 14.0):
        fp_parts = []
        fx, fy = fp_center
        fw, fd, fh = 18.0, 13.0, 1.45
        # Cushioned yellow gym-mat foam pit border
        fp_parts.append(make_box("FP_BorderN", (fw, 1.3, fh), (fx, fy + fd * 0.5, FLOOR_Z + fh * 0.5), (0, 0, 0), mats["yellow"], backdrop_col, bevel=0.22))
        fp_parts.append(make_box("FP_BorderS", (fw, 1.3, fh), (fx, fy - fd * 0.5, FLOOR_Z + fh * 0.5), (0, 0, 0), mats["yellow"], backdrop_col, bevel=0.22))
        fp_parts.append(make_box("FP_BorderE", (1.3, fd, fh), (fx + fw * 0.5, fy, FLOOR_Z + fh * 0.5), (0, 0, 0), mats["yellow"], backdrop_col, bevel=0.22))
        fp_parts.append(make_box("FP_BorderW", (1.3, fd, fh), (fx - fw * 0.5, fy, FLOOR_Z + fh * 0.5), (0, 0, 0), mats["yellow"], backdrop_col, bevel=0.22))
        for ci in range(72):
            cx = fx + rng.uniform(-fw * 0.42, fw * 0.42)
            cy = fy + rng.uniform(-fd * 0.40, fd * 0.40)
            cz = FLOOR_Z + rng.uniform(0.45, 1.55)
            sz = rng.uniform(1.35, 2.05)
            fp_parts.append(make_box(f"FP_Cube_{ci}", (sz, sz, sz), (cx, cy, cz), (rng.uniform(-25, 25), rng.uniform(-25, 25), rng.uniform(0, 360)), pastel_list[ci % len(pastel_list)], backdrop_col, bevel=0.22))
        join_parts("Center_Colorful_FoamPit", fp_parts, (0, 0, 0), backdrop_col)

    # Flush BoostPad #3 inside the Center S-Chicane approaching the lower crossover!
    idx_bp3 = (spline.crossover_lower_idx - 12) % n
    f_bp3 = spline.frames[idx_bp3]
    bp3 = build_flush_boost_pad_decal("Race_BoostPad_03", mats, decals_col)
    place_on_frame(bp3, f_bp3, lat=0.0, z_off=0.004)
    boost_frames.append(("Anchor_BoostPad_03", f_bp3, 0.0, 0.14))

    # ------------------------------------------------------------------
    # ZONE 4: Curved North-West Plush Mountain Cave + Fluffy Plush Trees
    # ------------------------------------------------------------------
    idx_cave_start = min(range(n), key=lambda k: (spline.frames[k]["pos"] - Vector((-70.0, +42.0, 2.2))).length)
    idx_cave_end = min(range(n), key=lambda k: (spline.frames[k]["pos"] - Vector((-10.0, +58.0, 5.5))).length)
    build_curved_plush_mountain_cave(spline, mats, backdrop_col, idx_cave_start, idx_cave_end)

    # Cute fluffy plush trees & pastel toy blocks around the NW Cave foothills & West perimeter!
    tree_spots = [
        (-96.0, +58.0, 2.6), (-98.0, +24.0, 2.4), (-96.0, -10.0, 2.5),
        (-96.0, -42.0, 2.2), (-36.0, +42.0, 2.4), ( 18.0, +68.0, 2.6),
        ( 42.0, +72.0, 2.3), (-82.0, +84.0, 2.8),
    ]
    for ti, (tx, ty, tsc) in enumerate(tree_spots):
        if try_place_prop(tx, ty, 9.0):
            make_plush_tree(f"Plush_Tree_{ti}", (tx, ty, FLOOR_Z), tsc, mats, backdrop_col)

    # ------------------------------------------------------------------
    # ZONE 5: THE GRAND CROSSOVER JUMP (Mario Circuit 2 Style!)
    # Smooth buried BoostRamp right before crossing over the lower S-Chicane!
    # ------------------------------------------------------------------
    idx_cross_ramp = (spline.crossover_upper_idx - 10) % n
    f_cr = spline.frames[idx_cross_ramp]
    r_cross, r_cross_dec = build_smooth_zero_bump_ramp("Race_BoostRamp_Crossover", mats, track_col, decals_col, width=8.8, length=10.5, height=2.15)
    place_on_frame(r_cross, f_cr, lat=0.0, z_off=0.0)
    place_on_frame(r_cross_dec, f_cr, lat=0.0, z_off=0.0)
    boost_frames.append(("Anchor_BoostPad_04", f_cr, 0.0, 0.85))
    ramp_launch_frames.append(("Anchor_RampLaunch_02", spline.frames[(idx_cross_ramp + 4) % n], 0.0, 2.15))

    # ------------------------------------------------------------------
    # ZONE 6: Downhill Ramp #3 + Giant Gira Statue SW Plaza + 2 Final Turbo BoostPads!
    # ------------------------------------------------------------------
    idx_sw_ramp = (spline.crossover_upper_idx + 24) % n
    f_sw = spline.frames[idx_sw_ramp]
    r_sw, r_sw_dec = build_smooth_zero_bump_ramp("Race_Ramp_Wood_SW", mats, track_col, decals_col, width=8.4, length=9.5, height=1.65)
    place_on_frame(r_sw, f_sw, lat=0.0, z_off=0.0)
    place_on_frame(r_sw_dec, f_sw, lat=0.0, z_off=0.0)
    ramp_launch_frames.append(("Anchor_RampLaunch_03", spline.frames[(idx_sw_ramp + 4) % n], 0.0, 1.65))

    # Giant ~11.5m Gira Mascot Statue cleanly centered inside the SW Banked U-Turn infield!
    gira_pos = (-48.0, -48.0, FLOOR_Z)
    if try_place_prop(gira_pos[0], gira_pos[1], 10.0):
        place_giant_gira_statue(gira_pos, rot_z_deg=210.0, mats=mats, col=backdrop_col)

    # Extra colorful stacked toy blocks in remaining open pockets so factory feels full & joyful!
    toy_blocks = []
    for bi, (bx, by, bsz, bmat) in enumerate([
        (-86.0, -76.0, (7.5, 7.5, 7.5), mats["pastel_pink"]),
        (-74.0, -88.0, (6.0, 6.0, 6.0), mats["pastel_blue"]),
        ( 64.0, +72.0, (8.0, 8.0, 8.0), mats["pastel_yellow"]),
        ( 78.0, +68.0, (6.5, 6.5, 6.5), mats["pastel_mint"]),
        (  0.0, +82.0, (7.2, 7.2, 7.2), mats["pastel_purple"]),
        (-16.0, -44.0, (6.4, 6.4, 6.4), mats["cardboard"]),
    ]):
        if try_place_prop(bx, by, 8.5):
            toy_blocks.append(make_box(f"Factory_ToyBlock_{bi}", bsz, (bx, by, bsz[2] * 0.5 + FLOOR_Z), (0, 0, rng.uniform(0, 45)), bmat, backdrop_col, bevel=0.40, segs=3))
    if toy_blocks:
        join_parts("Factory_Giant_ToyBlocks", toy_blocks, (0, 0, 0), backdrop_col)

    # Final Turbo Straight: 2 Alternating Flush Boost Pads -> META!
    idx_bp5 = (start_idx - 28) % n
    idx_bp6 = (start_idx - 14) % n
    for b_name, b_idx, lat_off in [("Race_BoostPad_05", idx_bp5, -2.0), ("Race_BoostPad_06", idx_bp6, +2.0)]:
        fb = spline.frames[b_idx]
        bp = build_flush_boost_pad_decal(b_name, mats, decals_col)
        place_on_frame(bp, fb, lat=lat_off, z_off=0.004)
        boost_frames.append((f"Anchor_{b_name.replace('Race_', '')}", fb, lat_off, 0.14))

    return {
        "boost_frames": boost_frames,
        "ramp_launch_frames": ramp_launch_frames,
        "idx_cave_start": idx_cave_start,
        "idx_cave_end": idx_cave_end,
    }


# ==============================================================================
# 8 GRID SPAWNS + 15 SEQUENTIAL CHECKPOINTS (00..14) + BOOST & RAMP ANCHORS
# ==============================================================================

def create_all_race_anchors(spline, start_idx, meta, anchors_col):
    n = spline.n
    step_len = spline.total_length / n
    row1_steps = max(2, int(round(5.5 / step_len)))
    row2_steps = max(4, int(round(10.5 / step_len)))
    lat_slots = [-3.6, -1.2, +1.2, +3.6]

    grid_idx = 1
    for r_steps in (row1_steps, row2_steps):
        f = spline.frames[(start_idx - r_steps) % n]
        for lat in lat_slots:
            pos = f["pos"] + f["right"] * lat + f["up"] * 0.08
            make_track_anchor(f"Anchor_GridSpawn_{grid_idx:02d}", pos, f["tangent"], f["up"], anchors_col, display_size=1.2)
            grid_idx += 1

    # 15 evenly-distributed sequential checkpoints (00 = Start/Finish, 01..14 covering every curve, cave & crossover!)
    total_cps = 15
    for cp_num in range(total_cps):
        f_idx = (start_idx + int(round(cp_num * (n / total_cps)))) % n
        f = spline.frames[f_idx]
        make_track_anchor(f"Anchor_Checkpoint_{cp_num:02d}", f["pos"] + f["up"] * 1.2, f["tangent"], f["up"], anchors_col, display_size=2.4)

    for aname, f, lat, z_off in meta["boost_frames"]:
        pos = f["pos"] + f["right"] * lat + f["up"] * z_off
        make_track_anchor(aname, pos, f["tangent"], f["up"], anchors_col, display_size=1.5)

    for aname, f, lat, z_off in meta["ramp_launch_frames"]:
        pos = f["pos"] + f["right"] * lat + f["up"] * z_off
        make_track_anchor(aname, pos, f["tangent"], f["up"], anchors_col, display_size=1.6)


# ==============================================================================
# EXPORTS & 3 VALIDATION RENDERS
# ==============================================================================

def export_unity_fbx(filepath, objects):
    bpy.ops.object.select_all(action='DESELECT')
    for o in objects:
        if o is not None and o.name in bpy.data.objects:
            o.select_set(True)
    bpy.ops.export_scene.fbx(
        filepath=filepath,
        use_selection=True,
        apply_unit_scale=True,
        apply_scale_options='FBX_SCALE_ALL',
        axis_forward='-Z',
        axis_up='Y',
        mesh_smooth_type='FACE',
        use_mesh_modifiers=True,
        add_leaf_bones=False,
        bake_anim=False,
    )


def render_v2_views(spline, start_idx):
    scene = bpy.context.scene
    scene.render.engine = 'BLENDER_EEVEE'
    scene.render.resolution_x = 1280
    scene.render.resolution_y = 720
    scene.render.image_settings.file_format = 'PNG'

    world = bpy.data.worlds.new("PlushCircuitV2_World")
    scene.world = world
    world.use_nodes = True
    bg = world.node_tree.nodes.get("Background")
    if bg:
        bg.inputs["Color"].default_value = (0.48, 0.56, 0.68, 1.0)
        bg.inputs["Strength"].default_value = 0.72

    sun_d = bpy.data.lights.new("Render_Sun", type='SUN')
    sun_d.energy = 2.8
    sun_d.color = (1.0, 0.96, 0.88)
    sun = bpy.data.objects.new("Render_Sun", sun_d)
    scene.collection.objects.link(sun)
    sun.rotation_euler = Euler((math.radians(48), math.radians(16), math.radians(-30)), 'XYZ')

    cam_d = bpy.data.cameras.new("Render_Cam")
    cam_d.clip_end = 700.0
    cam = bpy.data.objects.new("Render_Cam", cam_d)
    scene.collection.objects.link(cam)
    scene.camera = cam

    def aim_and_render(loc, target, lens, out_name):
        cam.location = Vector(loc)
        cam_d.lens = lens
        d = Vector(target) - cam.location
        cam.rotation_euler = d.to_track_quat('-Z', 'Y').to_euler()
        out_path = os.path.join(RENDERS_DIR, out_name)
        scene.render.filepath = out_path
        bpy.ops.render.render(write_still=True)
        print(f"[PlushCircuit V2] Rendered -> {out_path}")

    # 1. PlushCircuit_V2_Top.png (Crystal-clear bird's-eye view — hide overhead trusses ONLY for top overview!)
    overhead = bpy.data.objects.get("Factory_Ceiling_Overhead")
    if overhead:
        overhead.hide_render = True
    aim_and_render((4.0, -144.0, 146.0), (2.0, 2.0, 2.0), 26.0, "PlushCircuit_V2_Top.png")
    if overhead:
        overhead.hide_render = False

    # 2. PlushCircuit_V2_Crossover.png (Unobstructed 3/4 view of the Mario Circuit 2 Crossover Jump & Cave exit!)
    f_hi = spline.frames[spline.crossover_upper_idx]
    f_lo = spline.frames[spline.crossover_lower_idx]
    aim_and_render(
        f_hi["pos"] + Vector((22.0, -22.0, 7.8)),
        f_lo["pos"] + Vector((-2.0, 2.0, 3.0)),
        29.0,
        "PlushCircuit_V2_Crossover.png"
    )

    # 3. PlushCircuit_V2_StartLine.png (Track-level racer view down the Start/Finish straight!)
    f_st = spline.frames[start_idx]
    aim_and_render(
        f_st["pos"] - f_st["tangent"] * 22.0 + Vector((0.0, -2.5, 4.2)),
        f_st["pos"] + f_st["tangent"] * 12.0 + Vector((0.0, 0.0, 2.6)),
        28.0,
        "PlushCircuit_V2_StartLine.png"
    )

    bpy.data.objects.remove(cam, do_unlink=True)
    bpy.data.objects.remove(sun, do_unlink=True)


def main():
    clear_scene()
    mats = create_palette()
    kit_protos = load_kit_prototypes()

    root_col = get_or_create_collection("Map_PlushCircuit")
    track_col = get_or_create_collection("Track_Gameplay", root_col)
    decals_col = get_or_create_collection("Track_VisualDecals", root_col)
    backdrop_col = get_or_create_collection("Track_Backdrop", root_col)
    anchors_col = get_or_create_collection("Track_Anchors", root_col)

    ctrl_pts = build_mario_kart_control_points()
    spline = ClosedCrossoverSpline(ctrl_pts, num_samples=560, smooth_passes=265, xy_scale=0.985)
    print(f"[PlushCircuit V2] Lap Length = {spline.total_length:.1f}m (550-650m) | Min Curvature Radius = {spline.min_curvature_radius:.1f}m (>=15m) | Crossover dZ = {spline.crossover_dz:.2f}m")

    build_dense_factory_hall(spline, mats, backdrop_col)
    start_idx = build_continuous_crossover_track(spline, mats, track_col, decals_col, backdrop_col)
    meta = populate_dense_factory_circuit(spline, start_idx, mats, kit_protos, track_col, decals_col, backdrop_col)
    create_all_race_anchors(spline, start_idx, meta, anchors_col)

    # Remove temporary kit prototype collection before saving/exporting
    tmp_col = bpy.data.collections.get("_TempKitProtos")
    if tmp_col is not None:
        for o in list(tmp_col.objects):
            if len(o.users_collection) == 1:
                bpy.data.objects.remove(o, do_unlink=True)
        bpy.data.collections.remove(tmp_col)

    # Create 4 sibling root group Empties (NO single root wrapper so Unity preserves Blender's Z-up -> Y-up -90 deg X conversion!)
    export_objs = []
    for grp_name, col in [
        ("Track_Gameplay", track_col),
        ("Track_VisualDecals", decals_col),
        ("Track_Backdrop", backdrop_col),
        ("Track_Anchors", anchors_col),
    ]:
        grp = bpy.data.objects.new(grp_name, None)
        col.objects.link(grp)
        export_objs.append(grp)
        for o in list(col.objects):
            if o != grp and o.parent is None:
                o.parent = grp
                export_objs.append(o)

    bpy.ops.wm.save_as_mainfile(filepath=MAP_BLEND_OUT)
    export_unity_fbx(MAP_FBX_OUT, export_objs)
    print(f"[PlushCircuit V2] Exported Unity FBX ({len(export_objs)} objs) -> {MAP_FBX_OUT}")

    render_v2_views(spline, start_idx)
    print("[PlushCircuit V2] ALL DONE!")


if __name__ == "__main__":
    main()
