"""
Builds the Industrial Garage Portal on the Lobby West Wall (between the two
orange pillars to the right of the giant fan) and the enclosed Lobby_DragStrip
extension (~70m straight 2-lane drag strip + wide cushioned turnaround zone),
then saves Blender/Maps/Lobby_Factory_Final.blend and exports
Assets/Models/Maps/Lobby_Factory_Final.fbx.

Idempotent: safe to re-run multiple times without duplicating geometry.
"""

import math
import bpy
import bmesh
from mathutils import Vector, Euler, Matrix

BLEND_PATH = r"c:\Users\YangSafe\Desktop\PlushWorld\Blender\Maps\Lobby_Factory_Final.blend"
FBX_OUT = r"c:\Users\YangSafe\Desktop\PlushWorld\Assets\Models\Maps\Lobby_Factory_Final.fbx"

# Portal & Drag Strip layout constants (Blender coordinates: X=East/West, Y=North/South, Z=Up)
# West wall is at X = -16.0 (thickness [-16.23 .. -15.77]), floor at Z = 0.0, roof at Z = 8.5
PORTAL_X = -16.0
PORTAL_Y_MIN = 6.65
PORTAL_Y_MAX = 13.15
PORTAL_Y_CENTER = 0.5 * (PORTAL_Y_MIN + PORTAL_Y_MAX)  # 9.90
PORTAL_Z_MAX = 5.00

HALL_X_START = -16.0
HALL_X_END = -86.0       # 70m straight drag strip
TURN_X_END = -105.0      # +19m deep turnaround zone (total 89m)
HALL_Y_MIN = 3.40
HALL_Y_MAX = 16.40       # 13.0m wide hall
TURN_Y_MIN = 0.40
TURN_Y_MAX = 19.40       # 19.0m wide turnaround
HALL_Z_MAX = 8.50

LANE1_Y = PORTAL_Y_CENTER - 2.50  # 7.40
LANE2_Y = PORTAL_Y_CENTER + 2.50  # 12.40


def ensure_collection(name):
    if name in bpy.data.collections:
        return bpy.data.collections[name]
    col = bpy.data.collections.new(name)
    bpy.context.scene.collection.children.link(col)
    return col


def clear_collection(name):
    if name not in bpy.data.collections:
        return
    col = bpy.data.collections[name]
    for obj in list(col.objects):
        bpy.data.objects.remove(obj, do_unlink=True)


def get_or_create_mat(name, color, roughness=0.55, metallic=0.0, emission=None, emission_strength=0.0):
    if name in bpy.data.materials:
        mat = bpy.data.materials[name]
    else:
        mat = bpy.data.materials.new(name=name)
        mat.use_nodes = True
    nt = mat.node_tree
    bsdf = nt.nodes.get("Principled BSDF")
    if bsdf is None:
        bsdf = nt.nodes.new("ShaderNodeBsdfPrincipled")
    bsdf.inputs["Base Color"].default_value = (color[0], color[1], color[2], 1.0)
    bsdf.inputs["Roughness"].default_value = roughness
    bsdf.inputs["Metallic"].default_value = metallic
    if emission is not None and emission_strength > 0.0:
        if "Emission Color" in bsdf.inputs:
            bsdf.inputs["Emission Color"].default_value = (emission[0], emission[1], emission[2], 1.0)
        if "Emission Strength" in bsdf.inputs:
            bsdf.inputs["Emission Strength"].default_value = emission_strength
    return mat


def make_box(name, center, size, col, mat, bevel=0.04, rot=(0, 0, 0)):
    mesh = bpy.data.meshes.new(name + "_Mesh")
    obj = bpy.data.objects.new(name, mesh)
    col.objects.link(obj)
    bm = bmesh.new()
    bmesh.ops.create_cube(bm, size=1.0)
    for v in bm.verts:
        v.co.x *= size[0]
        v.co.y *= size[1]
        v.co.z *= size[2]
    if bevel > 0.0 and min(size) > bevel * 2.5:
        bmesh.ops.bevel(bm, geom=list(bm.edges), offset=bevel, segments=2, affect='EDGES', clamp_overlap=True)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    bm.to_mesh(mesh)
    bm.free()
    for p in mesh.polygons:
        p.use_smooth = True
    obj.location = center
    obj.rotation_euler = Euler(rot, 'XYZ')
    if mat is not None:
        obj.data.materials.append(mat)
    return obj


def make_cylinder(name, center, radius, depth, segments, col, mat, rot=(0, 0, 0), bevel=0.03):
    mesh = bpy.data.meshes.new(name + "_Mesh")
    obj = bpy.data.objects.new(name, mesh)
    col.objects.link(obj)
    bm = bmesh.new()
    bmesh.ops.create_cone(bm, cap_ends=True, cap_tris=False, segments=segments, radius1=radius, radius2=radius, depth=depth)
    if bevel > 0.0 and min(radius, depth * 0.5) > bevel * 2.2:
        cap_edges = [e for e in bm.edges if abs(e.verts[0].co.z) > depth * 0.45 and abs(e.verts[1].co.z) > depth * 0.45]
        if cap_edges:
            bmesh.ops.bevel(bm, geom=cap_edges, offset=bevel, segments=2, affect='EDGES', clamp_overlap=True)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    bm.to_mesh(mesh)
    bm.free()
    for p in mesh.polygons:
        p.use_smooth = True
    obj.location = center
    obj.rotation_euler = Euler(rot, 'XYZ')
    if mat is not None:
        obj.data.materials.append(mat)
    return obj


def make_cone(name, center, r1, r2, depth, segments, col, mat, rot=(0, 0, 0)):
    mesh = bpy.data.meshes.new(name + "_Mesh")
    obj = bpy.data.objects.new(name, mesh)
    col.objects.link(obj)
    bm = bmesh.new()
    bmesh.ops.create_cone(bm, cap_ends=True, cap_tris=False, segments=segments, radius1=r1, radius2=r2, depth=depth)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    bm.to_mesh(mesh)
    bm.free()
    for p in mesh.polygons:
        p.use_smooth = True
    obj.location = center
    obj.rotation_euler = Euler(rot, 'XYZ')
    if mat is not None:
        obj.data.materials.append(mat)
    return obj


def make_upward_quad(name, x0, x1, y0, y1, z, col, mat):
    """Creates a flat horizontal quad with strict +Z upward normal (zero backface culling in Unity)."""
    mesh = bpy.data.meshes.new(name + "_Mesh")
    obj = bpy.data.objects.new(name, mesh)
    col.objects.link(obj)
    bm = bmesh.new()
    v0 = bm.verts.new((x0, y0, z))
    v1 = bm.verts.new((x1, y0, z))
    v2 = bm.verts.new((x1, y1, z))
    v3 = bm.verts.new((x0, y1, z))
    f = bm.faces.new((v0, v1, v2, v3))
    f.normal_update()
    if f.normal.z < 0:
        f.normal_flip()
    bm.to_mesh(mesh)
    bm.free()
    if mat is not None:
        obj.data.materials.append(mat)
    return obj


def make_empty(name, location, col, rot=(0, 0, 0)):
    obj = bpy.data.objects.new(name, None)
    obj.empty_display_type = 'PLAIN_AXES'
    obj.empty_display_size = 0.8
    obj.location = location
    obj.rotation_euler = Euler(rot, 'XYZ')
    col.objects.link(obj)
    return obj


def adjust_existing_west_wall(col_arch, mats):
    """
    Moves Pillar_W_North slightly southward (Y=6.25, cleanly clear of Fan at 5.80)
    so the bay between Pillar_W_North (6.25) and Pillar_NW (13.55) has a wide 6.5m opening.
    Replaces Wall_West_Low_6/7 and Wall_West_High_6/7 with exact split wall panels
    leaving Y in [6.65..13.15], Z in [0.0..5.0] 100% open.
    """
    # Move Pillar_W_North_* to Y = 6.25 if still near 7.60
    for suffix in ("Bot", "Mid", "Top"):
        p = bpy.data.objects.get(f"Pillar_W_North_{suffix}")
        if p is not None and p.location.y > 6.5:
            dy = 6.25 - p.location.y
            p.location.y += dy

    # Move Sconce_West_North onto Pillar_W_North so it doesn't float in the portal
    sconce = bpy.data.objects.get("Sconce_West_North")
    if sconce is not None and sconce.location.y > 6.5:
        sconce.location.y = 6.25

    # Remove the 4 West Wall panels that previously blocked Y in [6.0..14.0]
    for wname in ("Wall_West_Low_6", "Wall_West_Low_7", "Wall_West_High_6", "Wall_West_High_7"):
        old = bpy.data.objects.get(wname)
        if old is not None:
            bpy.data.objects.remove(old, do_unlink=True)

    # Also remove any previous split wall panels if re-running
    for old in list(bpy.data.objects):
        if old.name.startswith("Wall_West_PortalSplit_"):
            bpy.data.objects.remove(old, do_unlink=True)

    wall_col = bpy.data.collections.get("Lobby_EastWestWalls") or col_arch
    wall_t = 0.46

    # Left stub: Y in [6.0 .. PORTAL_Y_MIN]
    lw = PORTAL_Y_MIN - 6.0
    if lw > 0.05:
        make_box("Wall_West_PortalSplit_LeftLow", (PORTAL_X, 6.0 + lw * 0.5, 2.0), (wall_t, lw, 4.0), wall_col, mats["wall_low"], bevel=0.02)
        make_box("Wall_West_PortalSplit_LeftHigh", (PORTAL_X, 6.0 + lw * 0.5, 6.25), (wall_t, lw, 4.5), wall_col, mats["wall_high"], bevel=0.02)

    # Right stub: Y in [PORTAL_Y_MAX .. 14.0]
    rw = 14.0 - PORTAL_Y_MAX
    if rw > 0.05:
        make_box("Wall_West_PortalSplit_RightLow", (PORTAL_X, PORTAL_Y_MAX + rw * 0.5, 2.0), (wall_t, rw, 4.0), wall_col, mats["wall_low"], bevel=0.02)
        make_box("Wall_West_PortalSplit_RightHigh", (PORTAL_X, PORTAL_Y_MAX + rw * 0.5, 6.25), (wall_t, rw, 4.5), wall_col, mats["wall_high"], bevel=0.02)

    # Upper lintel above portal: Y in [PORTAL_Y_MIN .. PORTAL_Y_MAX], Z in [PORTAL_Z_MAX .. 8.5]
    pw = PORTAL_Y_MAX - PORTAL_Y_MIN
    lh = HALL_Z_MAX - PORTAL_Z_MAX
    make_box("Wall_West_PortalSplit_Lintel", (PORTAL_X, PORTAL_Y_CENTER, PORTAL_Z_MAX + lh * 0.5), (wall_t, pw, lh), wall_col, mats["wall_high"], bevel=0.02)


def build_portal_frame(col_arch, col_decals, mats):
    """Yellow/black hazard-striped industrial portal frame, rolled shutter, and glowing TEST TRACK sign."""
    pw = PORTAL_Y_MAX - PORTAL_Y_MIN
    post_w = 0.28
    post_d = 0.68

    # Left & right vertical steel jambs
    make_box("DragPortal_Post_L", (PORTAL_X, PORTAL_Y_MIN + post_w * 0.5, PORTAL_Z_MAX * 0.5), (post_d, post_w, PORTAL_Z_MAX), col_arch, mats["hazard_yellow"], bevel=0.04)
    make_box("DragPortal_Post_R", (PORTAL_X, PORTAL_Y_MAX - post_w * 0.5, PORTAL_Z_MAX * 0.5), (post_d, post_w, PORTAL_Z_MAX), col_arch, mats["hazard_yellow"], bevel=0.04)
    # Top header beam
    make_box("DragPortal_Header", (PORTAL_X, PORTAL_Y_CENTER, PORTAL_Z_MAX + 0.18), (post_d + 0.08, pw + 0.20, 0.36), col_arch, mats["hazard_yellow"], bevel=0.04)

    # Alternating black hazard stripes along posts & header (slightly proud of frame, zero Z-fighting)
    for side_y in (PORTAL_Y_MIN + post_w * 0.5, PORTAL_Y_MAX - post_w * 0.5):
        for i in range(6):
            z = 0.45 + i * 0.80
            make_box(f"DragPortal_Stripe_{side_y:.1f}_{i}", (PORTAL_X, side_y, z), (post_d + 0.03, post_w + 0.02, 0.28), col_arch, mats["dark_metal"], bevel=0.01)

    for i in range(7):
        y = PORTAL_Y_MIN + 0.55 + i * 0.90
        make_box(f"DragPortal_HeaderStripe_{i}", (PORTAL_X, y, PORTAL_Z_MAX + 0.18), (post_d + 0.11, 0.34, 0.38), col_arch, mats["dark_metal"], bevel=0.01)

    # Rolled-up garage shutter drum & slats tucked neatly at Z = 4.72..5.05
    make_cylinder("DragPortal_ShutterRoll", (PORTAL_X - 0.12, PORTAL_Y_CENTER, PORTAL_Z_MAX - 0.06), 0.24, pw - 0.56, 16, col_arch, mats["steel_light"], rot=(math.pi * 0.5, 0, 0), bevel=0.02)
    make_box("DragPortal_ShutterLip", (PORTAL_X, PORTAL_Y_CENTER, PORTAL_Z_MAX - 0.22), (0.14, pw - 0.56, 0.18), col_arch, mats["steel_light"], bevel=0.02)

    # Glowing workshop sign box facing +X into the Lobby ("TEST TRACK • DRAG STRIP")
    sign_z = PORTAL_Z_MAX + 0.95
    make_box("DragStrip_Sign_Frame", (PORTAL_X + 0.36, PORTAL_Y_CENTER, sign_z), (0.24, 4.60, 0.92), col_arch, mats["dark_metal"], bevel=0.04)
    make_box("DragStrip_Sign_Face", (PORTAL_X + 0.49, PORTAL_Y_CENTER, sign_z), (0.04, 4.30, 0.68), col_arch, mats["sign_glow"], bevel=0.01)

    # Side warning beacons on header
    for idx, sy in enumerate((PORTAL_Y_MIN + 0.35, PORTAL_Y_MAX - 0.35)):
        make_cylinder(f"DragPortal_Beacon_{idx}", (PORTAL_X + 0.38, sy, PORTAL_Z_MAX + 0.52), 0.16, 0.24, 14, col_arch, mats["beacon_orange"], bevel=0.03)


def build_drag_strip_hall(col_arch, mats):
    """Enclosed 70m straight factory drag strip + 19m wide cushioned turnaround zone."""
    # 1. Single continuous 100% flush asphalt floor (Z top = 0.000m, overlaps 0.25m into Lobby threshold)
    floor_x0 = HALL_X_START + 0.25
    floor_x1 = TURN_X_END - 0.50
    floor_len = floor_x0 - floor_x1
    floor_cx = 0.5 * (floor_x0 + floor_x1)
    floor_w = TURN_Y_MAX - TURN_Y_MIN + 1.0
    floor_cy = PORTAL_Y_CENTER
    make_box("DragStrip_Floor_Asphalt", (floor_cx, floor_cy, -0.25), (floor_len, floor_w, 0.50), col_arch, mats["asphalt"], bevel=0.0)

    # 2. Straight hall side walls (X from HALL_X_START to HALL_X_END)
    straight_len = HALL_X_START - HALL_X_END  # 70m
    straight_cx = 0.5 * (HALL_X_START + HALL_X_END)  # -51.0
    wt = 0.50

    for side_name, wy in (("South", HALL_Y_MIN - wt * 0.5), ("North", HALL_Y_MAX + wt * 0.5)):
        make_box(f"DragStrip_Wall_{side_name}_Low", (straight_cx, wy, 2.0), (straight_len, wt, 4.0), col_arch, mats["wall_low"], bevel=0.02)
        make_box(f"DragStrip_Wall_{side_name}_High", (straight_cx, wy, 6.25), (straight_len, wt, 4.5), col_arch, mats["wall_high"], bevel=0.02)
        # Orange industrial trim stripe at Z = 4.0
        make_box(f"DragStrip_Wall_{side_name}_Trim", (straight_cx, wy + (0.28 if side_name == "South" else -0.28), 4.0), (straight_len, 0.12, 0.26), col_arch, mats["pillar_orange"], bevel=0.02)

    # Bulkhead walls closing the transition between Lobby West wall (X=-16) and DragStrip side walls (Y=3.4..6.65 and Y=13.15..16.4)
    # South bulkhead at X=-16.0: Y in [3.4..6.65] (note: Lobby West wall already covers Y in [3.4..6.65]!)
    # North bulkhead at X=-16.0: Y in [14.0..16.4] (beyond Lobby North Wall at Y=14.0!)
    nb_w = HALL_Y_MAX - 13.8
    make_box("DragStrip_Bulkhead_North_Low", (HALL_X_START, 13.8 + nb_w * 0.5, 2.0), (wt, nb_w, 4.0), col_arch, mats["wall_low"], bevel=0.02)
    make_box("DragStrip_Bulkhead_North_High", (HALL_X_START, 13.8 + nb_w * 0.5, 6.25), (wt, nb_w, 4.5), col_arch, mats["wall_high"], bevel=0.02)

    # 3. Turnaround Zone Walls (X from HALL_X_END=-86 to TURN_X_END=-105, Y from 0.4 to 19.4)
    turn_len = HALL_X_END - TURN_X_END  # 19m
    turn_cx = 0.5 * (HALL_X_END + TURN_X_END)  # -95.5
    turn_w = TURN_Y_MAX - TURN_Y_MIN  # 19m

    # Widening wing walls at X = HALL_X_END
    wing_w = HALL_Y_MIN - TURN_Y_MIN  # 3.0m
    make_box("DragStrip_TurnWing_South", (HALL_X_END, TURN_Y_MIN + wing_w * 0.5, HALL_Z_MAX * 0.5), (wt, wing_w + 0.5, HALL_Z_MAX), col_arch, mats["wall_low"], bevel=0.02)
    make_box("DragStrip_TurnWing_North", (HALL_X_END, HALL_Y_MAX + wing_w * 0.5, HALL_Z_MAX * 0.5), (wt, wing_w + 0.5, HALL_Z_MAX), col_arch, mats["wall_low"], bevel=0.02)

    # Turnaround South, North, and Far West End walls
    make_box("DragStrip_TurnWall_South", (turn_cx, TURN_Y_MIN - wt * 0.5, HALL_Z_MAX * 0.5), (turn_len + 0.5, wt, HALL_Z_MAX), col_arch, mats["wall_low"], bevel=0.02)
    make_box("DragStrip_TurnWall_North", (turn_cx, TURN_Y_MAX + wt * 0.5, HALL_Z_MAX * 0.5), (turn_len + 0.5, wt, HALL_Z_MAX), col_arch, mats["wall_low"], bevel=0.02)
    make_box("DragStrip_TurnWall_FarEnd", (TURN_X_END - wt * 0.5, PORTAL_Y_CENTER, HALL_Z_MAX * 0.5), (wt, turn_w + 1.0, HALL_Z_MAX), col_arch, mats["wall_low"], bevel=0.02)

    # 4. Closed Roof over straight hall + turnaround
    make_box("DragStrip_Roof_Straight", (straight_cx, PORTAL_Y_CENTER, HALL_Z_MAX + 0.20), (straight_len + 0.5, (HALL_Y_MAX - HALL_Y_MIN) + 1.0, 0.40), col_arch, mats["roof_blue"], bevel=0.0)
    make_box("DragStrip_Roof_Turnaround", (turn_cx, PORTAL_Y_CENTER, HALL_Z_MAX + 0.20), (turn_len + 1.0, turn_w + 1.2, 0.40), col_arch, mats["roof_blue"], bevel=0.0)

    # 5. Structural Pillars & Ceiling Trusses every 10m
    for idx, px in enumerate(range(-24, -85, -10)):
        make_box(f"DragStrip_Pillar_S_{idx}", (px, HALL_Y_MIN + 0.32, HALL_Z_MAX * 0.5), (0.64, 0.64, HALL_Z_MAX), col_arch, mats["pillar_orange"], bevel=0.04)
        make_box(f"DragStrip_Pillar_N_{idx}", (px, HALL_Y_MAX - 0.32, HALL_Z_MAX * 0.5), (0.64, 0.64, HALL_Z_MAX), col_arch, mats["pillar_orange"], bevel=0.04)
        make_box(f"DragStrip_Truss_{idx}", (px, PORTAL_Y_CENTER, HALL_Z_MAX - 0.45), (0.38, (HALL_Y_MAX - HALL_Y_MIN) - 0.2, 0.55), col_arch, mats["truss_blue"], bevel=0.03)

    # 6. Central Cushioned Turnaround Island (roundabout divider at X=-95.5, Y=9.9, radius 2.2m)
    make_cylinder("DragStrip_TurnIsland_Base", (-95.5, PORTAL_Y_CENTER, 0.55), 2.15, 1.10, 24, col_arch, mats["hazard_yellow"], bevel=0.08)
    make_cylinder("DragStrip_TurnIsland_Pad", (-95.5, PORTAL_Y_CENTER, 0.60), 2.28, 0.72, 24, col_arch, mats["curb_red"], bevel=0.08)

    # 7. Cushioned Soft Bumper Walls around Turnaround perimeter (absorbs impacts visually + cleanly collared)
    foam_colors = [mats["foam_cyan"], mats["foam_pink"], mats["foam_yellow"], mats["foam_green"]]
    for i in range(9):
        by = TURN_Y_MIN + 1.1 + i * 2.10
        make_box(f"DragStrip_EndBumper_{i}", (TURN_X_END + 0.55, by, 0.60), (0.90, 1.90, 1.20), col_arch, foam_colors[i % 4], bevel=0.12)

    # 8. Red & White Curbs along both sides of the straight track (low beveled strips, 0.10m tall)
    curb_seg = 2.50
    num_curbs = int(straight_len / curb_seg)
    for i in range(num_curbs):
        cx = HALL_X_START - 1.25 - i * curb_seg
        cmat = mats["curb_red"] if i % 2 == 0 else mats["white_paint"]
        make_box(f"DragStrip_Curb_S_{i}", (cx, HALL_Y_MIN + 0.60, 0.045), (curb_seg - 0.04, 0.55, 0.09), col_arch, cmat, bevel=0.02)
        make_box(f"DragStrip_Curb_N_{i}", (cx, HALL_Y_MAX - 0.60, 0.045), (curb_seg - 0.04, 0.55, 0.09), col_arch, cmat, bevel=0.02)

    # 9. Optional Smooth Low Wooden Jump Ramp on Lane 2 near the far end (X=-68..-76, Y=12.4, gentle 8° entry!)
    build_smooth_jump_ramp("DragStrip_JumpRamp", -71.5, LANE2_Y, 3.4, 7.6, 0.85, col_arch, mats["wood_ramp"])


def build_smooth_jump_ramp(name, cx, cy, width_y, length_x, peak_z, col, mat):
    """Creates a smooth curved-entry jump ramp oriented along -X (driving from Lobby toward turnaround)."""
    mesh = bpy.data.meshes.new(name + "_Mesh")
    obj = bpy.data.objects.new(name, mesh)
    col.objects.link(obj)
    bm = bmesh.new()

    steps = 12
    x_start = cx + length_x * 0.5   # entry edge (toward Lobby, +X)
    x_end = cx - length_x * 0.5     # launch lip (toward turnaround, -X)
    y0 = cy - width_y * 0.5
    y1 = cy + width_y * 0.5

    top_l, top_r, bot_l, bot_r = [], [], [], []
    for i in range(steps + 1):
        t = i / steps
        x = x_start + (x_end - x_start) * t
        # Smooth ease-in curve: 0° tangent at base so vehicles NEVER snag!
        z = peak_z * (t ** 1.75)
        top_l.append(bm.verts.new((x, y0, max(0.0, z))))
        top_r.append(bm.verts.new((x, y1, max(0.0, z))))
        bot_l.append(bm.verts.new((x, y0, -0.02)))
        bot_r.append(bm.verts.new((x, y1, -0.02)))

    for i in range(steps):
        bm.faces.new((top_l[i], top_r[i], top_r[i + 1], top_l[i + 1]))
        bm.faces.new((bot_l[i], top_l[i], top_l[i + 1], bot_l[i + 1]))
        bm.faces.new((top_r[i], bot_r[i], bot_r[i + 1], top_r[i + 1]))
        bm.faces.new((bot_r[i], bot_l[i], bot_l[i + 1], bot_r[i + 1]))

    # Back face at launch lip
    bm.faces.new((top_l[-1], top_r[-1], bot_r[-1], bot_l[-1]))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    bm.to_mesh(mesh)
    bm.free()
    for p in mesh.polygons:
        p.use_smooth = True
    obj.data.materials.append(mat)
    return obj


def build_drag_strip_decals(col_decals, mats):
    """
    All flat road markings at Z = +0.025m..+0.032m with strict +Z upward normals
    and ZERO colliders in Unity.
    """
    z_line = 0.025
    z_boost = 0.032

    # 1. White dashed center lane divider along Y = PORTAL_Y_CENTER (from X=-22 to -80)
    for idx, dx in enumerate(range(-23, -81, -4)):
        make_upward_quad(f"Decal_CenterDash_{idx}", dx - 2.1, dx, PORTAL_Y_CENTER - 0.14, PORTAL_Y_CENTER + 0.14, z_line, col_decals, mats["white_paint"])

    # 2. Checkered Start Line (X = -21.0) and Finish Line (X = -82.0)
    for tag, line_x in (("Start", -21.0), ("Finish", -82.0)):
        cols_y = 14
        sq_y = (HALL_Y_MAX - HALL_Y_MIN - 2.2) / cols_y
        y_start = HALL_Y_MIN + 1.1
        for r in range(2):
            x0 = line_x - 0.70 + r * 0.70
            x1 = x0 + 0.70
            for c in range(cols_y):
                y0 = y_start + c * sq_y
                y1 = y0 + sq_y
                m = mats["white_paint"] if (r + c) % 2 == 0 else mats["dark_metal"]
                make_upward_quad(f"Decal_{tag}Check_{r}_{c}", x0, x1, y0, y1, z_line, col_decals, m)

    # 3. 2 F1-style Start Grid Boxes (just behind start line, at X = -19.0, facing -X)
    for idx, ly in enumerate((LANE1_Y, LANE2_Y)):
        gx_front = -20.2
        gx_back = -18.2
        hw = 1.05
        t = 0.16
        # Front bar + two side brackets
        make_upward_quad(f"Decal_F1Grid_{idx}_Front", gx_front, gx_front + t, ly - hw, ly + hw, z_line, col_decals, mats["white_paint"])
        make_upward_quad(f"Decal_F1Grid_{idx}_SideL", gx_front, gx_back, ly - hw, ly - hw + t, z_line, col_decals, mats["white_paint"])
        make_upward_quad(f"Decal_F1Grid_{idx}_SideR", gx_front, gx_back, ly + hw - t, ly + hw, z_line, col_decals, mats["white_paint"])

    # 4. 2 Glowing Race_BoostPads (1 per lane at X = -42.0, pointing -X toward turnaround)
    for idx, ly in enumerate((LANE1_Y, LANE2_Y)):
        bx = -42.0
        # Dark glowing pad backing
        make_upward_quad(f"Decal_BoostPad_{idx + 1}_Base", bx - 2.4, bx + 2.4, ly - 1.35, ly + 1.35, z_line, col_decals, mats["dark_metal"])
        # 3 glowing cyan/yellow chevrons pointing -X
        for c in range(3):
            cx = bx + 1.2 - c * 1.2
            cm = mats["boost_cyan"] if c != 1 else mats["boost_yellow"]
            mesh = bpy.data.meshes.new(f"Decal_BoostPad_{idx + 1}_Chev_{c}_Mesh")
            obj = bpy.data.objects.new(f"Decal_BoostPad_{idx + 1}_Chev_{c}", mesh)
            col_decals.objects.link(obj)
            bm = bmesh.new()
            # Left wing & right wing of chevron pointing -X
            pts_l = [(cx - 0.55, ly, z_boost), (cx + 0.15, ly - 1.05, z_boost), (cx + 0.55, ly - 1.05, z_boost), (cx - 0.15, ly, z_boost)]
            pts_r = [(cx - 0.55, ly, z_boost), (cx - 0.15, ly, z_boost), (cx + 0.55, ly + 1.05, z_boost), (cx + 0.15, ly + 1.05, z_boost)]
            for pts in (pts_l, pts_r):
                vs = [bm.verts.new(p) for p in pts]
                f = bm.faces.new(vs)
                f.normal_update()
                if f.normal.z < 0:
                    f.normal_flip()
            bm.to_mesh(mesh)
            bm.free()
            obj.data.materials.append(cm)


def build_drag_strip_backdrop(col_backdrop, mats):
    """Purely visual Track_Backdrop decor (ZERO colliders in Unity)."""
    # 1. Pair of Drag Racing Christmas Trees beside the Start Line (X = -21.0, Y = 4.25 and Y = 15.55)
    for idx, ty in enumerate((HALL_Y_MIN + 0.85, HALL_Y_MAX - 0.85)):
        make_box(f"Backdrop_XmasTree_{idx}_Base", (-21.0, ty, 0.25), (0.85, 0.85, 0.50), col_backdrop, mats["dark_metal"], bevel=0.04)
        make_cylinder(f"Backdrop_XmasTree_{idx}_Pole", (-21.0, ty, 1.95), 0.11, 3.20, 12, col_backdrop, mats["steel_light"], bevel=0.02)
        make_box(f"Backdrop_XmasTree_{idx}_Board", (-21.0, ty, 2.35), (0.34, 0.52, 2.10), col_backdrop, mats["dark_metal"], bevel=0.04)
        light_specs = [
            (3.05, mats["xmas_red"]),
            (2.60, mats["xmas_amber"]),
            (2.20, mats["xmas_amber"]),
            (1.80, mats["xmas_amber"]),
            (1.40, mats["xmas_green"]),
        ]
        for li, (lz, lmat) in enumerate(light_specs):
            make_cylinder(f"Backdrop_XmasTree_{idx}_Bulb_{li}", (-20.80, ty, lz), 0.13, 0.10, 12, col_backdrop, lmat, rot=(0, math.pi * 0.5, 0), bevel=0.02)

    # 2. Cartoon Tire Stacks & Orange Safety Cones along track edges
    tire_positions = [
        (-28.0, HALL_Y_MIN + 1.05), (-28.0, HALL_Y_MAX - 1.05),
        (-52.0, HALL_Y_MIN + 1.05), (-52.0, HALL_Y_MAX - 1.05),
        (-76.0, HALL_Y_MIN + 1.05), (-76.0, HALL_Y_MAX - 1.05),
        (-89.0, TURN_Y_MIN + 1.20), (-89.0, TURN_Y_MAX - 1.20),
        (-102.0, TURN_Y_MIN + 1.40), (-102.0, TURN_Y_MAX - 1.40),
    ]
    for idx, (tx, ty) in enumerate(tire_positions):
        for stack in range(3):
            make_cylinder(f"Backdrop_Tire_{idx}_{stack}", (tx, ty, 0.22 + stack * 0.42), 0.48, 0.38, 16, col_backdrop, mats["tire_black"], bevel=0.06)

    cone_positions = [
        (-24.5, HALL_Y_MIN + 1.10), (-36.0, HALL_Y_MIN + 1.10), (-60.0, HALL_Y_MIN + 1.10),
        (-24.5, HALL_Y_MAX - 1.10), (-36.0, HALL_Y_MAX - 1.10), (-60.0, HALL_Y_MAX - 1.10),
    ]
    for idx, (cx, cy) in enumerate(cone_positions):
        make_box(f"Backdrop_ConeBase_{idx}", (cx, cy, 0.05), (0.48, 0.48, 0.10), col_backdrop, mats["beacon_orange"], bevel=0.02)
        make_cone(f"Backdrop_ConeTop_{idx}", (cx, cy, 0.42), 0.20, 0.05, 0.68, 12, col_backdrop, mats["beacon_orange"])

    # 3. Giant Cardboard Boxes & Small Spectator Stands with Cute Low-Poly Plushies
    box_spots = [
        (-31.5, HALL_Y_MIN + 1.15, 0.55, 1.1),
        (-32.8, HALL_Y_MIN + 1.10, 0.45, 0.9),
        (-63.5, HALL_Y_MAX - 1.15, 0.60, 1.2),
        (-64.8, HALL_Y_MAX - 1.10, 0.50, 1.0),
    ]
    for idx, (bx, by, bz, bs) in enumerate(box_spots):
        make_box(f"Backdrop_Cardboard_{idx}", (bx, by, bz), (bs, bs, bs), col_backdrop, mats["cardboard"], bevel=0.04, rot=(0, 0, idx * 0.25))

    # Small wooden bleachers on South & North wall mid-track (X = -46) with plushie spectators
    plush_mats = [mats["foam_yellow"], mats["foam_pink"], mats["foam_green"], mats["foam_cyan"]]
    for side_idx, (sy, facing_sign) in enumerate(((HALL_Y_MIN + 1.05, 1.0), (HALL_Y_MAX - 1.05, -1.0))):
        make_box(f"Backdrop_Stand_{side_idx}_Tier1", (-46.0, sy, 0.35), (6.5, 1.1, 0.70), col_backdrop, mats["wood_ramp"], bevel=0.03)
        make_box(f"Backdrop_Stand_{side_idx}_Tier2", (-46.0, sy - facing_sign * 0.35, 0.85), (6.5, 0.65, 0.60), col_backdrop, mats["wood_ramp"], bevel=0.03)
        for p in range(5):
            px = -48.2 + p * 1.1
            pm = plush_mats[(p + side_idx) % 4]
            make_cylinder(f"Backdrop_PlushSpec_{side_idx}_{p}_Body", (px, sy - facing_sign * 0.25, 1.48), 0.24, 0.52, 12, col_backdrop, pm, bevel=0.08)
            make_cylinder(f"Backdrop_PlushSpec_{side_idx}_{p}_Head", (px, sy - facing_sign * 0.25, 1.92), 0.22, 0.36, 12, col_backdrop, pm, bevel=0.08)

    # 4. Ceiling Bunting Flags & Industrial Hanging Lamps (6 stations)
    flag_mats = [mats["curb_red"], mats["hazard_yellow"], mats["foam_cyan"], mats["foam_pink"], mats["foam_green"]]
    for row_idx, rx in enumerate(range(-24, -85, -12)):
        for f in range(9):
            fy = HALL_Y_MIN + 1.5 + f * 1.25
            sag = -0.55 * math.sin(math.pi * (f / 8.0))
            make_box(f"Backdrop_Flag_{row_idx}_{f}", (rx, fy, 6.8 + sag), (0.04, 0.48, 0.52), col_backdrop, flag_mats[(f + row_idx) % 5], bevel=0.01)

    for idx, lx in enumerate(range(-22, -97, -14)):
        make_cylinder(f"Backdrop_LampCord_{idx}", (lx, PORTAL_Y_CENTER, 7.65), 0.04, 1.40, 8, col_backdrop, mats["dark_metal"], bevel=0.0)
        make_cone(f"Backdrop_LampShade_{idx}", (lx, PORTAL_Y_CENTER, 6.80), 0.65, 0.22, 0.42, 14, col_backdrop, mats["pillar_orange"])
        make_cylinder(f"Backdrop_LampBulb_{idx}", (lx, PORTAL_Y_CENTER, 6.56), 0.28, 0.14, 12, col_backdrop, mats["sign_glow"], bevel=0.03)


def build_anchors(col_arch):
    """Creates clean Empties for Unity automatic wiring."""
    make_empty("Anchor_DragPortal", (PORTAL_X, PORTAL_Y_CENTER, 0.0), col_arch)
    make_empty("Anchor_DragStripSign", (PORTAL_X + 0.54, PORTAL_Y_CENTER, PORTAL_Z_MAX + 0.95), col_arch)
    make_empty("Anchor_DragBoostPad_01", (-42.0, LANE1_Y, 0.05), col_arch)
    make_empty("Anchor_DragBoostPad_02", (-42.0, LANE2_Y, 0.05), col_arch)
    make_empty("Anchor_BikePark", (-12.2, LANE1_Y + 1.0, 0.0), col_arch)
    make_empty("Anchor_KartPark", (-12.2, LANE2_Y - 1.0, 0.0), col_arch)
    for idx, lx in enumerate(range(-22, -97, -14)):
        make_empty(f"Anchor_DragLamp_{idx + 1:02d}", (lx, PORTAL_Y_CENTER, 6.10), col_arch)


def verify_decal_normals(col_decals):
    down_faces = 0
    total_faces = 0
    for obj in col_decals.objects:
        if obj.type != 'MESH':
            continue
        mw = obj.matrix_world.to_3x3()
        for p in obj.data.polygons:
            total_faces += 1
            wn = (mw @ p.normal).normalized()
            if wn.z < 0.9:
                down_faces += 1
    print(f"[DragStrip] Decal normal audit: total_faces={total_faces}, non_upward_faces={down_faces}")
    if down_faces > 0:
        raise RuntimeError(f"Found {down_faces} non-upward decal faces!")


def main():
    bpy.ops.wm.open_mainfile(filepath=BLEND_PATH)

    col_arch = ensure_collection("Lobby_DragStrip")
    col_decals = ensure_collection("DragStrip_VisualDecals")
    col_backdrop = ensure_collection("DragStrip_Backdrop")

    clear_collection("Lobby_DragStrip")
    clear_collection("DragStrip_VisualDecals")
    clear_collection("DragStrip_Backdrop")

    mats = {
        "wall_low": get_or_create_mat("Mat_Drag_WallLow", (0.56, 0.62, 0.69), roughness=0.65),
        "wall_high": get_or_create_mat("Mat_Drag_WallHigh", (0.92, 0.88, 0.78), roughness=0.72),
        "roof_blue": get_or_create_mat("Mat_Drag_RoofBlue", (0.36, 0.42, 0.48), roughness=0.58, metallic=0.20),
        "truss_blue": get_or_create_mat("Mat_Drag_TrussBlue", (0.28, 0.37, 0.46), roughness=0.48, metallic=0.35),
        "pillar_orange": get_or_create_mat("Mat_Drag_PillarOrange", (0.94, 0.56, 0.16), roughness=0.45),
        "hazard_yellow": get_or_create_mat("Mat_Drag_HazardYellow", (0.96, 0.76, 0.14), roughness=0.42),
        "dark_metal": get_or_create_mat("Mat_Drag_DarkMetal", (0.14, 0.16, 0.19), roughness=0.45, metallic=0.30),
        "steel_light": get_or_create_mat("Mat_Drag_SteelLight", (0.64, 0.69, 0.75), roughness=0.40, metallic=0.45),
        "asphalt": get_or_create_mat("Mat_Drag_Asphalt", (0.18, 0.20, 0.24), roughness=0.78),
        "white_paint": get_or_create_mat("Mat_Drag_WhitePaint", (0.95, 0.95, 0.94), roughness=0.55),
        "curb_red": get_or_create_mat("Mat_Drag_CurbRed", (0.86, 0.20, 0.18), roughness=0.52),
        "wood_ramp": get_or_create_mat("Mat_Drag_WoodRamp", (0.76, 0.52, 0.28), roughness=0.68),
        "cardboard": get_or_create_mat("Mat_Drag_Cardboard", (0.72, 0.54, 0.34), roughness=0.82),
        "tire_black": get_or_create_mat("Mat_Drag_TireBlack", (0.11, 0.12, 0.14), roughness=0.75),
        "beacon_orange": get_or_create_mat("Mat_Drag_BeaconOrange", (1.0, 0.42, 0.08), roughness=0.30, emission=(1.0, 0.45, 0.08), emission_strength=2.2),
        "sign_glow": get_or_create_mat("Mat_Drag_SignGlowWarm", (1.0, 0.94, 0.72), roughness=0.25, emission=(1.0, 0.90, 0.55), emission_strength=2.6),
        "boost_cyan": get_or_create_mat("Mat_Drag_BoostCyan", (0.12, 0.90, 1.0), roughness=0.25, emission=(0.12, 0.90, 1.0), emission_strength=3.0),
        "boost_yellow": get_or_create_mat("Mat_Drag_BoostYellow", (1.0, 0.86, 0.16), roughness=0.25, emission=(1.0, 0.86, 0.16), emission_strength=3.0),
        "xmas_red": get_or_create_mat("Mat_Drag_XmasRed", (0.95, 0.14, 0.14), roughness=0.25, emission=(0.95, 0.14, 0.14), emission_strength=2.5),
        "xmas_amber": get_or_create_mat("Mat_Drag_XmasAmber", (1.0, 0.68, 0.10), roughness=0.25, emission=(1.0, 0.68, 0.10), emission_strength=2.5),
        "xmas_green": get_or_create_mat("Mat_Drag_XmasGreen", (0.16, 0.95, 0.34), roughness=0.25, emission=(0.16, 0.95, 0.34), emission_strength=3.2),
        "foam_cyan": get_or_create_mat("Mat_Drag_FoamCyan", (0.28, 0.78, 0.88), roughness=0.78),
        "foam_pink": get_or_create_mat("Mat_Drag_FoamPink", (0.92, 0.44, 0.64), roughness=0.78),
        "foam_yellow": get_or_create_mat("Mat_Drag_FoamYellow", (0.96, 0.82, 0.24), roughness=0.78),
        "foam_green": get_or_create_mat("Mat_Drag_FoamGreen", (0.42, 0.82, 0.44), roughness=0.78),
    }

    adjust_existing_west_wall(col_arch, mats)
    build_portal_frame(col_arch, col_decals, mats)
    build_drag_strip_hall(col_arch, mats)
    build_drag_strip_decals(col_decals, mats)
    build_drag_strip_backdrop(col_backdrop, mats)
    build_anchors(col_arch)

    bpy.context.view_layer.update()
    verify_decal_normals(col_decals)

    # Save updated .blend
    bpy.ops.wm.save_as_mainfile(filepath=BLEND_PATH)
    print(f"[DragStrip] Saved updated blend -> {BLEND_PATH}")

    # Export clean FBX (Scale=1,1,1, axis_forward='-Z', axis_up='Y')
    bpy.ops.object.select_all(action='DESELECT')
    for obj in bpy.context.scene.objects:
        if obj.type in ('MESH', 'EMPTY'):
            obj.select_set(True)

    bpy.ops.export_scene.fbx(
        filepath=FBX_OUT,
        use_selection=True,
        global_scale=1.0,
        apply_unit_scale=True,
        apply_scale_options='FBX_SCALE_ALL',
        axis_forward='-Z',
        axis_up='Y',
        object_types={'EMPTY', 'MESH'},
        use_mesh_modifiers=True,
        mesh_smooth_type='FACE',
        bake_space_transform=False,
        path_mode='AUTO',
    )
    print(f"[DragStrip] Exported FBX -> {FBX_OUT}")


if __name__ == "__main__":
    main()
