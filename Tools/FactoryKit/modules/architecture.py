"""
Category 1: Architecture (11 modular assets)
- Wall_Modular_4m
- Wall_Upper_4m
- Pillar_Industrial_Yellow
- Pipe_Straight_2m
- Pipe_Corner_90
- Pipe_TJunction
- Pipe_Bracket
- Ceiling_Truss_4m
- Skylight_Frame
- Floor_FactoryTiles
- Mat_CentralArena_Circular
- Overhead_Crane_Yellow
"""

import math
from .kit_core import MeshBuilder


def build_wall_modular_4m(collection, location=(0.0, 0.0, 0.0)):
    """
    4m wide x 4m tall stylized factory wall with chunky baseboard,
    horizontal coral accent stripe, recessed upper architectural panels,
    and bevelled cornice cap. Pivot: bottom-center (0,0,0).
    """
    mb = MeshBuilder("Wall_Modular_4m")

    # Main wall slab (X: 4.0, Y: 0.34, Z: 4.0)
    mb.add_box(size=(4.0, 0.34, 4.0), center=(0.0, 0.0, 2.0), mat="Mat_WarmWall", bevel=0.02, segments=2)

    # Chunky dark-metal industrial baseboard (rodape) on both sides
    mb.add_box(size=(4.0, 0.44, 0.36), center=(0.0, 0.0, 0.18), mat="Mat_DarkMetal", bevel=0.025, segments=2)
    # Subtle blue wainscot lower band above baseboard
    mb.add_box(size=(4.0, 0.39, 0.62), center=(0.0, 0.0, 0.67), mat="Mat_IndustrialBlue", bevel=0.02, segments=2)

    # Signature horizontal coral accent stripe + dark metal framing trim strips
    mb.add_box(size=(4.0, 0.43, 0.34), center=(0.0, 0.0, 1.18), mat="Mat_CoralAccent", bevel=0.025, segments=2)
    mb.add_box(size=(4.0, 0.45, 0.06), center=(0.0, 0.0, 1.00), mat="Mat_DarkMetal", bevel=0.012, segments=2)
    mb.add_box(size=(4.0, 0.45, 0.06), center=(0.0, 0.0, 1.36), mat="Mat_DarkMetal", bevel=0.012, segments=2)

    # Upper stylized wall pilasters / vertical panel ribs for toy-factory rhythm
    for x in (-1.92, 0.0, 1.92):
        mb.add_box(size=(0.16, 0.40, 2.24), center=(x, 0.0, 2.54), mat="Mat_WarmWall", bevel=0.02, segments=2)

    # Subtle inset decorative panel plaques on front (-Y) and back (+Y)
    for y_sign in (-1.0, 1.0):
        for x in (-0.96, 0.96):
            mb.add_box(
                size=(1.56, 0.05, 1.72),
                center=(x, y_sign * 0.18, 2.58),
                mat="Mat_WarmWall",
                bevel=0.018,
                segments=2,
            )

    # Top chunky cornice cap
    mb.add_box(size=(4.0, 0.46, 0.24), center=(0.0, 0.0, 3.88), mat="Mat_DarkMetal", bevel=0.025, segments=2)
    mb.add_box(size=(4.0, 0.42, 0.10), center=(0.0, 0.0, 3.70), mat="Mat_FactoryYellow", bevel=0.015, segments=2)

    return mb.finalize(collection, location=location)


def build_wall_upper_4m(collection, location=(0.0, 0.0, 0.0)):
    """
    4m wide x 4.5m tall upper industrial factory wall course designed to stack
    cleanly on top of Wall_Modular_4m (total room height 8.5m, Scale = 1,1,1).
    Pivot: bottom-center (0,0,0).
    """
    mb = MeshBuilder("Wall_Upper_4m")

    # Main upper wall slab (X: 4.0, Y: 0.34, Z: 4.50)
    mb.add_box(size=(4.0, 0.34, 4.50), center=(0.0, 0.0, 2.25), mat="Mat_WarmWall", bevel=0.02, segments=2)

    # Recessed stylized industrial panels + vertical ribs
    for x in (-1.92, 0.0, 1.92):
        mb.add_box(size=(0.16, 0.40, 4.10), center=(x, 0.0, 2.20), mat="Mat_WarmWall", bevel=0.02, segments=2)
    for y_sign in (-1.0, 1.0):
        for x in (-0.96, 0.96):
            mb.add_box(
                size=(1.54, 0.05, 3.10),
                center=(x, y_sign * 0.18, 2.10),
                mat="Mat_WarmWall",
                bevel=0.018,
                segments=2,
            )

    # Top chunky ceiling-line cornice band (Z = 4.20..4.50) in bright medium blue-grey
    mb.add_box(size=(4.0, 0.46, 0.30), center=(0.0, 0.0, 4.35), mat="Mat_TrussBlueGrey", bevel=0.025, segments=2)
    mb.add_box(size=(4.0, 0.42, 0.10), center=(0.0, 0.0, 4.14), mat="Mat_FactoryYellow", bevel=0.016, segments=2)

    return mb.finalize(collection, location=location)


def build_pillar_industrial_yellow(collection, location=(0.0, 0.0, 0.0)):
    """
    4m tall chunky yellow I-beam structural pillar with heavy bolted steel baseplate,
    gussets, mid-collar band, and top mounting capital. Pivot: bottom-center (0,0,0).
    """
    mb = MeshBuilder("Pillar_Industrial_Yellow")

    # Heavy bolted baseplate
    mb.add_box(size=(0.82, 0.82, 0.12), center=(0.0, 0.0, 0.06), mat="Mat_DarkMetal", bevel=0.025, segments=2)
    mb.add_box(size=(0.68, 0.68, 0.10), center=(0.0, 0.0, 0.17), mat="Mat_DarkMetal", bevel=0.02, segments=2)

    # 4 corner hex anchor bolts on baseplate
    for sx in (-0.31, 0.31):
        for sy in (-0.31, 0.31):
            mb.add_cylinder(
                radius=0.042,
                depth=0.07,
                segments=6,
                center=(sx, sy, 0.145),
                mat="Mat_DarkMetal",
                bevel=0.01,
                bevel_segments=1,
            )

    # Chunky I-beam column (height 0.18 -> 3.86)
    col_h = 3.68
    col_z = 0.18 + col_h * 0.5
    # Central web
    mb.add_box(size=(0.18, 0.42, col_h), center=(0.0, 0.0, col_z), mat="Mat_FactoryYellow", bevel=0.022, segments=2)
    # Front and back wide flanges
    for sy in (-0.23, 0.23):
        mb.add_box(size=(0.56, 0.14, col_h), center=(0.0, sy, col_z), mat="Mat_FactoryYellow", bevel=0.025, segments=2)

    # Chunky gusset fins at base
    for sx in (-0.24, 0.24):
        mb.add_box(
            size=(0.08, 0.26, 0.28),
            center=(sx, 0.0, 0.32),
            mat="Mat_FactoryYellow",
            bevel=0.015,
            segments=2,
        )

    # Mid-height dark-metal reinforcement collar with rivets
    mb.add_box(size=(0.64, 0.66, 0.20), center=(0.0, 0.0, 1.35), mat="Mat_DarkMetal", bevel=0.025, segments=2)
    for sy in (-0.335, 0.335):
        for sx in (-0.20, 0.20):
            mb.add_cylinder(
                radius=0.026,
                depth=0.03,
                segments=6,
                center=(sx, sy, 1.35),
                rot=(math.pi * 0.5, 0.0, 0.0),
                mat="Mat_FactoryYellow",
                bevel=0.006,
                bevel_segments=1,
            )

    # Top capital plate
    mb.add_box(size=(0.74, 0.74, 0.14), center=(0.0, 0.0, 3.93), mat="Mat_DarkMetal", bevel=0.025, segments=2)

    return mb.finalize(collection, location=location)


def _add_pipe_flange(mb: MeshBuilder, center, rot, pipe_r=0.18):
    """Helper to add a chunky light industrial grey bolted flange collar."""
    mb.add_cylinder(
        radius=pipe_r + 0.085,
        depth=0.095,
        segments=24,
        center=center,
        rot=rot,
        mat="Mat_PipeGrey",
        bevel=0.018,
        bevel_segments=2,
    )
    # 6 chunky hex bolts around flange face
    mb.add_bolt_ring(
        radius=pipe_r + 0.045,
        count=6,
        bolt_radius=0.020,
        bolt_depth=0.115,
        center=center,
        rot=rot,
        mat="Mat_TrussBlueGrey",
    )


def build_pipe_straight_2m(collection, location=(0.0, 0.0, 0.0)):
    """
    2m chunky light-grey industrial pipe along X [-1, +1] with end bolted flanges
    and center weld collar. Pivot: center (0,0,0).
    """
    mb = MeshBuilder("Pipe_Straight_2m")
    rot_x = (0.0, math.pi * 0.5, 0.0)

    # Main pipe barrel in bright industrial light-grey (#8D99A6)
    mb.add_cylinder(
        radius=0.18,
        depth=1.96,
        segments=24,
        center=(0.0, 0.0, 0.0),
        rot=rot_x,
        mat="Mat_PipeGrey",
        bevel=0.012,
        bevel_segments=1,
    )
    # Center reinforcement ring
    mb.add_cylinder(
        radius=0.215,
        depth=0.12,
        segments=24,
        center=(0.0, 0.0, 0.0),
        rot=rot_x,
        mat="Mat_PipeGrey",
        bevel=0.018,
        bevel_segments=2,
    )
    # Two end flanges snapping at X = +/-1.0
    _add_pipe_flange(mb, (-0.952, 0.0, 0.0), rot_x)
    _add_pipe_flange(mb, (0.952, 0.0, 0.0), rot_x)

    return mb.finalize(collection, location=location)


def build_pipe_corner_90(collection, location=(0.0, 0.0, 0.0)):
    """
    90-degree chunky light-grey pipe elbow connecting (-1, 0, 0) [tangent +X]
    to (0, +1, 0) [tangent +Y] with bolted flanges. Pivot: center (0,0,0).
    """
    mb = MeshBuilder("Pipe_Corner_90")

    mb.add_torus(
        major_radius=1.0,
        minor_radius=0.18,
        major_segments=20,
        minor_segments=20,
        arc_angle=math.pi * 0.5,
        start_angle=-math.pi * 0.5,
        center=(-1.0, 1.0, 0.0),
        mat="Mat_PipeGrey",
        cap_ends=True,
    )

    mid_a = -math.pi * 0.25
    mid_pos = (-1.0 + math.cos(mid_a), 1.0 + math.sin(mid_a), 0.0)
    mb.add_cylinder(
        radius=0.215,
        depth=0.11,
        segments=24,
        center=mid_pos,
        rot=(0.0, math.pi * 0.5, math.pi * 0.25),
        mat="Mat_PipeGrey",
        bevel=0.018,
        bevel_segments=2,
    )

    _add_pipe_flange(mb, (-0.952, 0.0, 0.0), (0.0, math.pi * 0.5, 0.0))
    _add_pipe_flange(mb, (0.0, 0.952, 0.0), (math.pi * 0.5, 0.0, 0.0))

    return mb.finalize(collection, location=location)


def build_pipe_tjunction(collection, location=(0.0, 0.0, 0.0)):
    """
    Chunky light-grey T-junction pipe: main run X [-1, +1] + branch Y [0, +1]
    with reinforced hub and 3 bolted flanges. Pivot: center (0,0,0).
    """
    mb = MeshBuilder("Pipe_TJunction")
    rot_x = (0.0, math.pi * 0.5, 0.0)
    rot_y = (math.pi * 0.5, 0.0, 0.0)

    mb.add_cylinder(radius=0.18, depth=1.96, segments=24, center=(0.0, 0.0, 0.0), rot=rot_x, mat="Mat_PipeGrey", bevel=0.012, bevel_segments=1)
    mb.add_cylinder(radius=0.18, depth=0.98, segments=24, center=(0.0, 0.49, 0.0), rot=rot_y, mat="Mat_PipeGrey", bevel=0.012, bevel_segments=1)

    mb.add_sphere(radius=0.245, u_segments=24, v_segments=14, center=(0.0, 0.0, 0.0), mat="Mat_PipeGrey")
    mb.add_cylinder(radius=0.225, depth=0.38, segments=24, center=(0.0, 0.0, 0.0), rot=rot_x, mat="Mat_PipeGrey", bevel=0.02, bevel_segments=2)
    mb.add_cylinder(radius=0.225, depth=0.24, segments=24, center=(0.0, 0.16, 0.0), rot=rot_y, mat="Mat_PipeGrey", bevel=0.02, bevel_segments=2)

    _add_pipe_flange(mb, (-0.952, 0.0, 0.0), rot_x)
    _add_pipe_flange(mb, (0.952, 0.0, 0.0), rot_x)
    _add_pipe_flange(mb, (0.0, 0.952, 0.0), rot_y)

    return mb.finalize(collection, location=location)


def build_pipe_bracket(collection, location=(0.0, 0.0, 0.0)):
    """
    Wall/pillar mounting clamp bracket for 0.18m-radius light-grey pipes.
    Origin (0,0,0) at backplate mount contact (against Y=0); holds pipe centered at (0, 0.34, 0).
    """
    mb = MeshBuilder("Pipe_Bracket")
    rot_x = (0.0, math.pi * 0.5, 0.0)

    mb.add_box(size=(0.24, 0.06, 0.54), center=(0.0, 0.03, 0.0), mat="Mat_TrussBlueGrey", bevel=0.018, segments=2)
    for sx in (-0.075, 0.075):
        for sz in (-0.19, 0.19):
            mb.add_cylinder(
                radius=0.022,
                depth=0.04,
                segments=6,
                center=(sx, 0.065, sz),
                rot=(math.pi * 0.5, 0.0, 0.0),
                mat="Mat_PipeGrey",
                bevel=0.005,
                bevel_segments=1,
            )

    mb.add_box(size=(0.14, 0.18, 0.16), center=(0.0, 0.13, 0.0), mat="Mat_TrussBlueGrey", bevel=0.02, segments=2)

    mb.add_hollow_cylinder(
        outer_radius=0.24,
        inner_radius=0.175,
        depth=0.14,
        segments=24,
        center=(0.0, 0.34, 0.0),
        rot=rot_x,
        mat="Mat_TrussBlueGrey",
        bevel=0.016,
        bevel_segments=2,
    )
    for sz in (-0.25, 0.25):
        mb.add_box(size=(0.12, 0.10, 0.08), center=(0.0, 0.34, sz), mat="Mat_PipeGrey", bevel=0.014, segments=2)
        mb.add_cylinder(
            radius=0.020,
            depth=0.15,
            segments=6,
            center=(0.0, 0.34, sz),
            rot=(math.pi * 0.5, 0.0, 0.0),
            mat="Mat_TrussBlueGrey",
            bevel=0.004,
            bevel_segments=1,
        )

    return mb.finalize(collection, location=location)


def build_ceiling_truss_4m(collection, location=(0.0, 0.0, 0.0)):
    """
    4m wide medium blue-grey (#5C6B7A) warehouse ceiling truss beam along X [-2, +2].
    Lighter than black so the factory ceiling stays bright and clean! Pivot: center (0,0,0).
    """
    mb = MeshBuilder("Ceiling_Truss_4m")

    for sz in (-0.28, 0.28):
        for sy in (-0.13, 0.13):
            mb.add_box(size=(3.96, 0.085, 0.10), center=(0.0, sy, sz), mat="Mat_TrussBlueGrey", bevel=0.016, segments=2)
        for x in (-1.5, -0.5, 0.5, 1.5):
            mb.add_box(size=(0.14, 0.34, 0.06), center=(x, 0.0, sz), mat="Mat_TrussBlueGrey", bevel=0.012, segments=2)

    for sx in (-1.96, 1.96):
        mb.add_box(size=(0.08, 0.38, 0.68), center=(sx, 0.0, 0.0), mat="Mat_TrussBlueGrey", bevel=0.018, segments=2)
        mb.add_box(size=(0.10, 0.22, 0.44), center=(sx, 0.0, 0.0), mat="Mat_FactoryYellow", bevel=0.015, segments=2)

    for x in (-1.0, 0.0, 1.0):
        mb.add_box(size=(0.085, 0.30, 0.52), center=(x, 0.0, 0.0), mat="Mat_TrussBlueGrey", bevel=0.015, segments=2)

    bay_centers = (-1.5, -0.5, 0.5, 1.5)
    diag_len = math.hypot(0.92, 0.50)
    diag_angle = math.atan2(0.50, 0.92)
    for i, bx in enumerate(bay_centers):
        sign = 1.0 if i % 2 == 0 else -1.0
        for sy in (-0.11, 0.11):
            mb.add_box(
                size=(diag_len, 0.065, 0.075),
                center=(bx, sy, 0.0),
                rot=(0.0, sign * diag_angle, 0.0),
                mat="Mat_TrussBlueGrey",
                bevel=0.012,
                segments=2,
            )

    return mb.finalize(collection, location=location)


def build_skylight_frame(collection, location=(0.0, 0.0, 0.0)):
    """
    4.0m x 4.0m industrial pitched skylight lantern frame (matches 4x4 roof panel grid!)
    with medium blue-grey structure and warm emissive skylight panes.
    Pivot: center of roof opening base (0,0,0).
    """
    mb = MeshBuilder("Skylight_Frame")

    w, d = 4.0, 4.0
    curb_h = 0.24
    frame_t = 0.18
    ridge_z = 1.08

    mb.add_box(size=(w, frame_t, curb_h), center=(0.0, -d * 0.5 + frame_t * 0.5, curb_h * 0.5), mat="Mat_TrussBlueGrey", bevel=0.025, segments=2)
    mb.add_box(size=(w, frame_t, curb_h), center=(0.0, d * 0.5 - frame_t * 0.5, curb_h * 0.5), mat="Mat_TrussBlueGrey", bevel=0.025, segments=2)
    mb.add_box(size=(frame_t, d - frame_t * 1.4, curb_h - 0.01), center=(-w * 0.5 + frame_t * 0.5, 0.0, curb_h * 0.5), mat="Mat_TrussBlueGrey", bevel=0.025, segments=2)
    mb.add_box(size=(frame_t, d - frame_t * 1.4, curb_h - 0.01), center=(w * 0.5 - frame_t * 0.5, 0.0, curb_h * 0.5), mat="Mat_TrussBlueGrey", bevel=0.025, segments=2)

    mb.add_box(size=(w - 0.04, 0.16, 0.16), center=(0.0, 0.0, ridge_z), mat="Mat_TrussBlueGrey", bevel=0.022, segments=2)
    mb.add_box(size=(w - 0.12, 0.11, 0.06), center=(0.0, 0.0, ridge_z + 0.08), mat="Mat_FactoryYellow", bevel=0.015, segments=2)

    half_span_y = d * 0.5 - 0.08
    rise_z = ridge_z - curb_h
    rafter_len = math.hypot(half_span_y, rise_z)
    slope_angle = math.atan2(rise_z, half_span_y)

    for x in (-1.91, -0.955, 0.0, 0.955, 1.91):
        rafter_w = 0.16 if abs(x) > 1.8 else 0.10
        for sy in (-1.0, 1.0):
            mb.add_box(
                size=(rafter_w, rafter_len, 0.11),
                center=(x, sy * half_span_y * 0.5, curb_h + rise_z * 0.5),
                rot=(-sy * slope_angle, 0.0, 0.0),
                mat="Mat_TrussBlueGrey",
                bevel=0.016,
                segments=2,
            )

    for sy in (-1.0, 1.0):
        mb.add_box(
            size=(w - 0.24, rafter_len - 0.08, 0.04),
            center=(0.0, sy * half_span_y * 0.5, curb_h + rise_z * 0.5 - 0.02),
            rot=(-sy * slope_angle, 0.0, 0.0),
            mat="Mat_GlowWarm",
            bevel=0.008,
            segments=1,
        )

    gable_pts = [(-half_span_y + 0.04, curb_h), (half_span_y - 0.04, curb_h), (0.08, ridge_z), (-0.08, ridge_z)]
    for sx in (-1.91, 1.91):
        mb.add_extruded_profile(
            gable_pts,
            depth=0.10,
            center=(sx, 0.0, 0.0),
            rot=(0.0, 0.0, math.pi * 0.5),
            mat="Mat_TrussBlueGrey",
            bevel=0.010,
            bevel_segments=1,
            axis="Y",
        )

    return mb.finalize(collection, location=location)


def build_roof_panel_4x4(collection, location=(0.0, 0.0, 0.0)):
    """
    4m x 4m solid closed industrial roof deck panel with subtle structural ribs
    so the factory ceiling is 100% enclosed around skylights (zero skybox leaks in Unity).
    Pivot: bottom-center (0,0,0).
    """
    mb = MeshBuilder("Roof_Panel_4x4")
    # Solid closed roof deck slab
    mb.add_box(size=(4.04, 4.04, 0.18), center=(0.0, 0.0, 0.15), mat="Mat_RoofPanel", bevel=0.015, segments=1)
    # 3 subtle corrugated acoustic/structural ribs underneath
    for sy in (-1.30, 0.0, 1.30):
        mb.add_box(size=(4.0, 0.18, 0.10), center=(0.0, sy, 0.05), mat="Mat_TrussBlueGrey", bevel=0.014, segments=1)
    return mb.finalize(collection, location=location)


def build_floor_factory_tiles(collection, location=(0.0, 0.0, 0.0)):
    """
    4m x 4m modular light blue-grey (#7A8B99) industrial floor panel divided into
    large 2m x 2m tiles with ultra-subtle smooth seams (faithful to reference).
    Walkable top surface at Z=0.0. Pivot: top-center (0,0,0).
    """
    mb = MeshBuilder("Floor_FactoryTiles")

    # Continuous subtle grout sub-slab (Z = -0.14 .. -0.008)
    mb.add_box(size=(4.0, 4.0, 0.132), center=(0.0, 0.0, -0.074), mat="Mat_FloorGrout", bevel=0.006, segments=1)

    # 2x2 grid of large 1.98m x 1.98m light blue-grey industrial floor tiles (ultra-subtle joints!)
    for ix in (-1.0, 1.0):
        for iy in (-1.0, 1.0):
            mb.add_box(
                size=(1.975, 1.975, 0.022),
                center=(ix, iy, -0.011),
                mat="Mat_FloorConcreteBlueGrey",
                bevel=0.006,
                segments=1,
            )

    return mb.finalize(collection, location=location)


def build_mat_central_arena_circular(collection, location=(0.0, 0.0, 0.0)):
    """
    Flush painted light-blue (#4E89B8) central arena pavement zone (15.0m x 12.0m,
    no high step!) with thin yellow rounded outline, short diagonal yellow/grey
    hazard stripe bands on the edges, ONE thin yellow center ring (R=2.0m), and
    ONE thin yellow circular track (R=4.3m) for the 8 FloorPads — NO thick spokes
    and NO red center dot (100% faithful to reference!).
    Pivot: bottom-center (0,0,0).
    """
    mb = MeshBuilder("Mat_CentralArena_Circular")

    w, d = 15.0, 12.0
    # Ultra-thin flush painted blue floor zone (top at Z=0.010m, seamless on floor!)
    mb.add_box(size=(w, d, 0.010), center=(0.0, 0.0, 0.005), mat="Mat_ArenaPaintBlue", bevel=0.004, segments=1)

    # Thin yellow painted border outline inset cleanly inside the blue painted zone
    ow, od = w - 1.10, d - 1.10
    line_w = 0.14
    z_paint = 0.011
    mb.add_box(size=(ow, line_w, 0.008), center=(0.0, od * 0.5, z_paint), mat="Mat_FactoryYellow", bevel=0.003, segments=1)
    mb.add_box(size=(ow, line_w, 0.008), center=(0.0, -od * 0.5, z_paint), mat="Mat_FactoryYellow", bevel=0.003, segments=1)
    mb.add_box(size=(line_w, od, 0.008), center=(-ow * 0.5, 0.0, z_paint), mat="Mat_FactoryYellow", bevel=0.003, segments=1)
    mb.add_box(size=(line_w, od, 0.008), center=(ow * 0.5, 0.0, z_paint), mat="Mat_FactoryYellow", bevel=0.003, segments=1)

    # Short diagonal yellow/grey hazard stripe bands along left, right, and front borders (matching reference!)
    # Left & Right vertical short hazard bands
    for sx in (-ow * 0.5 + 0.02, ow * 0.5 - 0.02):
        mb.add_box(size=(0.68, 3.20, 0.008), center=(sx, 0.0, z_paint + 0.001), mat="Mat_TrussBlueGrey", bevel=0.003, segments=1)
        for i in range(7):
            sy = -1.35 + i * 0.45
            mb.add_box(
                size=(0.56, 0.20, 0.008),
                center=(sx, sy, z_paint + 0.003),
                rot=(0.0, 0.0, math.radians(26.0)),
                mat="Mat_FactoryYellow",
                bevel=0.003,
                segments=1,
            )

    # Front (-Y) short horizontal hazard band (just like bottom-center of reference!)
    mb.add_box(size=(3.60, 0.64, 0.008), center=(2.2, -od * 0.5 + 0.02, z_paint + 0.001), mat="Mat_TrussBlueGrey", bevel=0.003, segments=1)
    for i in range(8):
        hx = 0.65 + i * 0.44
        mb.add_box(
            size=(0.20, 0.52, 0.008),
            center=(hx, -od * 0.5 + 0.02, z_paint + 0.003),
            rot=(0.0, 0.0, math.radians(-26.0)),
            mat="Mat_FactoryYellow",
            bevel=0.003,
            segments=1,
        )

    # CENTER: ONE thin yellow inner circle (R = 2.0m) + ONE thin yellow circular path (R = 4.3m)
    # (NO thick radial spokes and NO red dot in the center!)
    mb.add_hollow_cylinder(
        outer_radius=2.08,
        inner_radius=1.92,
        depth=0.008,
        segments=48,
        center=(0.0, 0.0, z_paint + 0.002),
        mat="Mat_FactoryYellow",
        bevel=0.003,
        bevel_segments=1,
    )
    mb.add_hollow_cylinder(
        outer_radius=4.37,
        inner_radius=4.23,
        depth=0.008,
        segments=56,
        center=(0.0, 0.0, z_paint + 0.002),
        mat="Mat_FactoryYellow",
        bevel=0.003,
        bevel_segments=1,
    )

    return mb.finalize(collection, location=location)


def build_overhead_crane_yellow(collection, location=(0.0, 0.0, 0.0)):
    """
    Sleek high-ceiling yellow industrial overhead bridge crane rail (18.4m span along X)
    with twin yellow I-beam girders spaced 0.78m apart so Claw_Grabber_3Prong trolleys
    ride physically on its rails. Mounted high near ceiling with zero mid-room clutter.
    Pivot: center (0,0,0) right at rail trolley contact elevation.
    """
    mb = MeshBuilder("Overhead_Crane_Yellow")

    span = 18.4
    rail_y = 0.40

    for sy in (-rail_y, rail_y):
        mb.add_box(size=(span, 0.10, 0.36), center=(0.0, sy, 0.28), mat="Mat_FactoryYellow", bevel=0.018, segments=2)
        mb.add_box(size=(span, 0.24, 0.10), center=(0.0, sy, 0.48), mat="Mat_FactoryYellow", bevel=0.02, segments=2)
        mb.add_box(size=(span, 0.22, 0.09), center=(0.0, sy, 0.08), mat="Mat_FactoryYellow", bevel=0.02, segments=2)
        mb.add_box(size=(span - 0.40, 0.08, 0.05), center=(0.0, sy, 0.01), mat="Mat_PipeGrey", bevel=0.01, segments=1)

    for tx in (-8.4, -5.6, -2.8, 0.0, 2.8, 5.6, 8.4):
        mb.add_box(size=(0.24, rail_y * 2.0 + 0.18, 0.16), center=(tx, 0.0, 0.48), mat="Mat_TrussBlueGrey", bevel=0.02, segments=2)

    for sx in (-span * 0.5 + 0.14, span * 0.5 - 0.14):
        mb.add_box(size=(0.34, 1.36, 0.56), center=(sx, 0.0, 0.28), mat="Mat_TrussBlueGrey", bevel=0.028, segments=2)
        mb.add_box(size=(0.38, 0.92, 0.22), center=(sx, 0.0, 0.28), mat="Mat_FactoryYellow", bevel=0.02, segments=2)
        inward = -1.0 if sx > 0 else 1.0
        for sy in (-rail_y, rail_y):
            mb.add_cylinder(
                radius=0.08,
                depth=0.14,
                segments=14,
                center=(sx + inward * 0.22, sy, 0.14),
                rot=(0.0, math.pi * 0.5, 0.0),
                mat="Mat_RubberDark",
                bevel=0.018,
                bevel_segments=1,
            )

    for tx in (-7.2, -2.4, 2.4, 7.2):
        for sy in (-rail_y, rail_y):
            mb.add_box(size=(0.14, 0.14, 0.88), center=(tx, sy, 0.92), mat="Mat_TrussBlueGrey", bevel=0.018, segments=2)

    return mb.finalize(collection, location=location)


def build_all(collection, row_y=0.0, spacing_x=5.5):
    """Build all Architecture assets arranged cleanly along a showcase row."""
    builders = [
        (build_wall_modular_4m, 0.0),
        (build_wall_upper_4m, 0.0),
        (build_pillar_industrial_yellow, 0.0),
        (build_pipe_straight_2m, 1.5),
        (build_pipe_corner_90, 1.5),
        (build_pipe_tjunction, 1.5),
        (build_pipe_bracket, 1.5),
        (build_ceiling_truss_4m, 1.8),
        (build_skylight_frame, 1.8),
        (build_roof_panel_4x4, 1.8),
        (build_floor_factory_tiles, 0.15),
        (build_mat_central_arena_circular, 0.0),
        (build_overhead_crane_yellow, 2.5),
    ]
    assets = []
    cur_x = 0.0
    for fn, z_off in builders:
        step = 16.5 if fn in (build_mat_central_arena_circular, build_overhead_crane_yellow) else spacing_x
        if fn in (build_mat_central_arena_circular, build_overhead_crane_yellow):
            cur_x += 6.0
        obj = fn(collection, location=(cur_x, row_y, z_off))
        assets.append(obj)
        cur_x += step
    return assets
