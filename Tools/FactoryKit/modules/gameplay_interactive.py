"""
Category 3: Gameplay_Interactive (14 modular assets)
- Trampoline_Round
- Conveyor_Straight_2m
- Conveyor_Curve_90
- Conveyor_Tunnel         (With bold yellow/black hazard stripes)
- Button_Start_Giant      (Hierarchy: Button_Base + Button_Cap; audit-fixed bolts)
- Fan_Industrial_Giant    (Hierarchy: Fan_Housing + Fan_Blades)
- Claw_Grabber_3Prong     (Hierarchy: Claw_Trolley -> Claw_Head -> Claw_Prong_1/2/3)
- Platform_Modular_2x2
- Ramp_Wide
- Railing_Yellow_2m
- Railing_Corner
- Floor_Pad_Numbered
- MapSelector_Station     (NEW: Wall screen + caption bar + BtnLeft & BtnRight)
- Vestiario_Station       (NEW: 3 detailed lockers + sign + floor zone + Anchor_VestiarioTrigger)
"""

import math
import bpy
from mathutils import Vector
from .kit_core import MeshBuilder


def _create_empty_root(name, collection, location=(0.0, 0.0, 0.0)):
    empty = bpy.data.objects.new(name, None)
    empty.empty_display_type = "PLAIN_AXES"
    empty.empty_display_size = 0.5
    empty.location = location
    collection.objects.link(empty)
    return empty


def build_trampoline_round(collection, location=(0.0, 0.0, 0.0)):
    """
    Chunky cartoon round trampoline: thick coral padded outer rim with yellow accent
    stitch tabs, 6 short rubber-tipped legs, and dark central bounce mat.
    Pivot: bottom-center (0,0,0). Outer diameter ~2.46m, height ~0.46m.
    """
    mb = MeshBuilder("Trampoline_Round")

    # Thick padded cartoon outer torus cushion
    mb.add_torus(
        major_radius=1.04,
        minor_radius=0.19,
        major_segments=36,
        minor_segments=16,
        center=(0.0, 0.0, 0.34),
        scale=(1.0, 1.0, 0.72),
        mat="Mat_CoralAccent",
    )

    # 8 chunky yellow accent bumper straps spaced around the cushion rim
    for i in range(8):
        a = 2.0 * math.pi * i / 8
        mb.add_box(
            size=(0.14, 0.38, 0.24),
            center=(1.04 * math.cos(a), 1.04 * math.sin(a), 0.35),
            rot=(0.0, 0.0, a + math.pi * 0.5),
            mat="Mat_FactoryYellow",
            bevel=0.03,
            segments=2,
        )

    # Dark metal frame skirt underneath the rim
    mb.add_hollow_cylinder(
        outer_radius=1.10,
        inner_radius=0.92,
        depth=0.12,
        segments=32,
        center=(0.0, 0.0, 0.22),
        mat="Mat_DarkMetal",
        bevel=0.018,
        bevel_segments=2,
    )

    # Taut central dark rubber bounce mat with subtle target ring
    mb.add_cylinder(
        radius=0.94,
        depth=0.06,
        segments=32,
        center=(0.0, 0.0, 0.33),
        mat="Mat_RubberDark",
        bevel=0.015,
        bevel_segments=2,
    )
    # Subtle yellow center target circle on bounce mat
    mb.add_torus(
        major_radius=0.38,
        minor_radius=0.022,
        major_segments=28,
        minor_segments=10,
        center=(0.0, 0.0, 0.362),
        scale=(1.0, 1.0, 0.45),
        mat="Mat_FactoryYellow",
    )

    # 6 short chunky angled legs with dark rubber feet
    for i in range(6):
        a = 2.0 * math.pi * i / 6
        ca, sa = math.cos(a), math.sin(a)
        mb.add_cylinder(
            radius=0.062,
            depth=0.22,
            segments=14,
            center=(1.00 * ca, 1.00 * sa, 0.12),
            mat="Mat_DarkMetal",
            bevel=0.014,
            bevel_segments=1,
        )
        mb.add_cylinder(
            radius=0.082,
            depth=0.06,
            segments=16,
            center=(1.00 * ca, 1.00 * sa, 0.03),
            mat="Mat_RubberDark",
            bevel=0.015,
            bevel_segments=2,
        )

    return mb.finalize(collection, location=location)


def build_conveyor_straight_2m(collection, location=(0.0, 0.0, 0.0)):
    """
    2m modular straight conveyor belt along Y [-1, +1] with chunky yellow side rails,
    dark rubber ribbed belt (top at Z=0.56), end rollers, and sturdy legs.
    Pivot: bottom-center (0,0,0).
    """
    mb = MeshBuilder("Conveyor_Straight_2m")

    # Dark metal under-chassis bed
    mb.add_box(size=(1.46, 1.96, 0.22), center=(0.0, 0.0, 0.42), mat="Mat_DarkMetal", bevel=0.025, segments=2)

    # Chunky yellow side guide rails (left/right at X = +/-0.76)
    for sx in (-0.76, 0.76):
        mb.add_box(size=(0.16, 2.00, 0.30), center=(sx, 0.0, 0.51), mat="Mat_FactoryYellow", bevel=0.03, segments=2)
        # Side dark bumper bolts
        for sy in (-0.65, 0.0, 0.65):
            mb.add_cylinder(
                radius=0.026,
                depth=0.04,
                segments=6,
                center=(sx + (0.085 if sx > 0 else -0.085), sy, 0.51),
                rot=(0.0, math.pi * 0.5, 0.0),
                mat="Mat_DarkMetal",
                bevel=0.006,
                bevel_segments=1,
            )

    # Main dark rubber conveyor belt slab (top at Z=0.56)
    mb.add_box(size=(1.36, 1.98, 0.08), center=(0.0, 0.0, 0.52), mat="Mat_RubberDark", bevel=0.016, segments=2)

    # Raised transverse rubber traction ribs + subtle yellow direction chevron bar
    for i in range(6):
        ry = -0.82 + i * (1.64 / 5.0)
        mb.add_box(size=(1.28, 0.06, 0.025), center=(0.0, ry, 0.565), mat="Mat_RubberDark", bevel=0.008, segments=1)

    # Chunky visible end drive rollers at Y = +/-0.96
    for sy in (-0.96, 0.96):
        mb.add_cylinder(
            radius=0.085,
            depth=1.42,
            segments=18,
            center=(0.0, sy, 0.47),
            rot=(0.0, math.pi * 0.5, 0.0),
            mat="Mat_DarkMetal",
            bevel=0.012,
            bevel_segments=1,
        )

    # 4 sturdy support legs with wide feet
    for sx in (-0.68, 0.68):
        for sy in (-0.72, 0.72):
            mb.add_box(size=(0.14, 0.14, 0.36), center=(sx, sy, 0.18), mat="Mat_DarkMetal", bevel=0.02, segments=2)
            mb.add_box(size=(0.20, 0.20, 0.06), center=(sx, sy, 0.03), mat="Mat_RubberDark", bevel=0.015, segments=2)
    # Cross brace between leg pairs
    for sy in (-0.72, 0.72):
        mb.add_box(size=(1.30, 0.09, 0.09), center=(0.0, sy, 0.18), mat="Mat_DarkMetal", bevel=0.016, segments=2)

    return mb.finalize(collection, location=location)


def build_conveyor_curve_90(collection, location=(0.0, 0.0, 0.0)):
    """
    90-degree curved modular conveyor matching Conveyor_Straight_2m width (1.68m)
    and belt height (Z=0.56). Curve center at (+1.5, -1.5, 0), R_center=1.5m:
    - Entry at (0, -1.5) tangent +Y (snaps to Straight at (0, -2.5))
    - Exit  at (+1.5, 0) tangent +X (snaps to Straight rot -90 at (+2.5, 0))
    Pivot: bottom-center (0,0,0).
    """
    mb = MeshBuilder("Conveyor_Curve_90")

    cx, cy = 1.5, -1.5
    r_mid = 1.5
    start_a = math.pi * 0.5
    arc_a = math.pi * 0.5
    segs = 20

    # Helper to create bevelled rectangular profile [(r, z), ...]
    def rect_prof(r_in, r_out, z_bot, z_top, c=0.02):
        return [
            (r_in + c, z_bot),
            (r_out - c, z_bot),
            (r_out, z_bot + c),
            (r_out, z_top - c),
            (r_out - c, z_top),
            (r_in + c, z_top),
            (r_in, z_top - c),
            (r_in, z_bot + c),
        ]

    # Dark metal chassis bed
    mb.add_swept_profile_arc(
        rect_prof(r_mid - 0.73, r_mid + 0.73, 0.31, 0.52, c=0.02),
        arc_angle=arc_a,
        start_angle=start_a,
        segments=segs,
        center=(cx, cy, 0.0),
        mat="Mat_DarkMetal",
    )

    # Dark rubber belt surface (top at Z=0.56)
    mb.add_swept_profile_arc(
        rect_prof(r_mid - 0.68, r_mid + 0.68, 0.48, 0.56, c=0.014),
        arc_angle=arc_a,
        start_angle=start_a,
        segments=segs,
        center=(cx, cy, 0.0),
        mat="Mat_RubberDark",
    )

    # Inner & outer chunky yellow guide rails
    mb.add_swept_profile_arc(
        rect_prof(r_mid - 0.84, r_mid - 0.68, 0.36, 0.66, c=0.025),
        arc_angle=arc_a,
        start_angle=start_a,
        segments=segs,
        center=(cx, cy, 0.0),
        mat="Mat_FactoryYellow",
    )
    mb.add_swept_profile_arc(
        rect_prof(r_mid + 0.68, r_mid + 0.84, 0.36, 0.66, c=0.025),
        arc_angle=arc_a,
        start_angle=start_a,
        segments=segs,
        center=(cx, cy, 0.0),
        mat="Mat_FactoryYellow",
    )

    # Radial rubber traction slats along the curve
    for i in range(7):
        t = (i + 0.5) / 7.0
        a = start_a + t * arc_a
        rx = cx + r_mid * math.cos(a)
        ry = cy + r_mid * math.sin(a)
        mb.add_box(
            size=(1.28, 0.06, 0.024),
            center=(rx, ry, 0.565),
            rot=(0.0, 0.0, a),
            mat="Mat_RubberDark",
            bevel=0.008,
            segments=1,
        )

    # 6 sturdy support legs along inner & outer curves
    for t in (0.15, 0.5, 0.85):
        a = start_a + t * arc_a
        for r_leg in (r_mid - 0.68, r_mid + 0.68):
            lx = cx + r_leg * math.cos(a)
            ly = cy + r_leg * math.sin(a)
            mb.add_box(size=(0.14, 0.14, 0.36), center=(lx, ly, 0.18), rot=(0.0, 0.0, a), mat="Mat_DarkMetal", bevel=0.02, segments=2)
            mb.add_box(size=(0.20, 0.20, 0.06), center=(lx, ly, 0.03), rot=(0.0, 0.0, a), mat="Mat_RubberDark", bevel=0.015, segments=2)

    return mb.finalize(collection, location=location)


def build_conveyor_tunnel(collection, location=(0.0, 0.0, 0.0)):
    """
    Chunky factory conveyor entrance tunnel arch with blue housing, yellow warning
    arch trim, top glowing status lamp, and hanging dark rubber strip curtains.
    Straddles Conveyor_Straight_2m cleanly. Pivot: bottom-center (0,0,0).
    """
    mb = MeshBuilder("Conveyor_Tunnel")

    # Side walls (inner span X: -0.88..+0.88, outer X: -1.14..+1.14, depth Y: 1.44)
    for sx in (-1.01, 1.01):
        mb.add_box(size=(0.26, 1.44, 1.42), center=(sx, 0.0, 0.71), mat="Mat_IndustrialBlue", bevel=0.035, segments=2)
        # Dark metal bolted base plinth
        mb.add_box(size=(0.34, 1.54, 0.16), center=(sx, 0.0, 0.08), mat="Mat_DarkMetal", bevel=0.025, segments=2)

    # Chunky arched/bevelled roof hood (spanning top from Z=1.35 to 2.18)
    roof_pts = [
        (-1.14, 1.32),
        (-0.88, 1.32),
        (-0.88, 1.66),
        (-0.62, 1.88),
        (0.62, 1.88),
        (0.88, 1.66),
        (0.88, 1.32),
        (1.14, 1.32),
        (1.14, 1.76),
        (0.76, 2.16),
        (-0.76, 2.16),
        (-1.14, 1.76),
    ]
    mb.add_extruded_profile(
        roof_pts,
        depth=1.44,
        center=(0.0, 0.0, 0.0),
        mat="Mat_IndustrialBlue",
        bevel=0.035,
        bevel_segments=2,
        axis="Y",
    )

    # Bold yellow warning frame collars + black hazard stripes on front (-Y) and back (+Y) openings
    for sy in (-0.71, 0.71):
        for sx in (-1.02, 1.02):
            mb.add_box(size=(0.30, 0.12, 1.48), center=(sx, sy, 0.74), mat="Mat_FactoryYellow", bevel=0.025, segments=2)
            # Alternating dark hazard caution bands on the side pillars
            for hz in (0.34, 0.74, 1.14):
                mb.add_box(
                    size=(0.315, 0.135, 0.14),
                    center=(sx, sy, hz),
                    mat="Mat_RubberDark",
                    bevel=0.012,
                    segments=1,
                )
        mb.add_box(size=(2.28, 0.12, 0.24), center=(0.0, sy, 1.98), mat="Mat_FactoryYellow", bevel=0.03, segments=2)
        # Alternating dark hazard caution stripes across top arch header
        for hx in (-0.72, -0.24, 0.24, 0.72):
            mb.add_box(
                size=(0.20, 0.138, 0.25),
                center=(hx, sy, 1.98),
                rot=(0.0, math.radians(18.0), 0.0),
                mat="Mat_RubberDark",
                bevel=0.012,
                segments=1,
            )

    # Top glowing factory beacon dome
    mb.add_cylinder(radius=0.18, depth=0.10, segments=20, center=(0.0, 0.0, 2.20), mat="Mat_DarkMetal", bevel=0.02, bevel_segments=2)
    mb.add_sphere(radius=0.14, u_segments=20, v_segments=12, center=(0.0, 0.0, 2.27), scale=(1.0, 1.0, 0.9), mat="Mat_GlowWarm")

    # Hanging dark rubber curtain strips at entrance (Y = -0.62, hanging Z = 0.62..1.86)
    mb.add_box(size=(1.74, 0.10, 0.10), center=(0.0, -0.62, 1.86), mat="Mat_DarkMetal", bevel=0.018, segments=2)
    num_strips = 7
    strip_w = 0.21
    gap = 0.028
    total_w = num_strips * strip_w + (num_strips - 1) * gap
    for i in range(num_strips):
        x = -total_w * 0.5 + strip_w * 0.5 + i * (strip_w + gap)
        # Slight alternating swing angle for charming lively cartoon look
        tilt = 0.04 if i % 2 == 0 else -0.02
        mb.add_box(
            size=(strip_w, 0.035, 1.22),
            center=(x, -0.62, 1.23),
            rot=(tilt, 0.0, 0.0),
            mat="Mat_RubberDark",
            bevel=0.01,
            segments=1,
        )

    return mb.finalize(collection, location=location)


def build_button_start_giant(collection, location=(0.0, 0.0, 0.0)):
    """
    Giant interactive START button with clean movable hierarchy:
      Button_Start_Giant (root at 0,0,0)
        ├── Button_Base  (origin 0,0,0: chunky octagonal/round yellow base)
        └── Button_Cap   (origin 0,0,0.34: giant red/coral mushroom dome to press down)
    """
    root = _create_empty_root("Button_Start_Giant", collection, location=location)

    # --- Button_Base ---
    mb_base = MeshBuilder("Button_Base")
    # Heavy octagonal dark-metal floor skirt
    mb_base.add_cylinder(radius=0.88, radius2=0.82, depth=0.14, segments=8, center=(0.0, 0.0, 0.07), mat="Mat_DarkMetal", bevel=0.028, bevel_segments=2)
    # Chunky octagonal yellow main body
    mb_base.add_cylinder(radius=0.78, radius2=0.70, depth=0.26, segments=8, center=(0.0, 0.0, 0.25), mat="Mat_FactoryYellow", bevel=0.035, bevel_segments=3)
    # 8 industrial corner bolts deeply seated on the octagonal skirt (radius 0.73)
    mb_base.add_bolt_ring(radius=0.73, count=8, bolt_radius=0.032, bolt_depth=0.06, center=(0.0, 0.0, 0.135), mat="Mat_DarkMetal", start_angle=0.0)
    # Recessed dark rubber collar socket where cap plunges
    mb_base.add_hollow_cylinder(outer_radius=0.62, inner_radius=0.52, depth=0.10, segments=28, center=(0.0, 0.0, 0.39), mat="Mat_RubberDark", bevel=0.018, bevel_segments=2)
    mb_base.add_cylinder(radius=0.53, depth=0.06, segments=24, center=(0.0, 0.0, 0.34), mat="Mat_DarkMetal", bevel=0.01, bevel_segments=1)

    base_obj = mb_base.finalize(collection, location=(0.0, 0.0, 0.0))
    base_obj.parent = root

    # --- Button_Start_Cap (child with local origin at press center Z=0.34) ---
    mb_cap = MeshBuilder("Button_Start_Cap")
    # Inner plunger stem (extends down inside base socket so it never floats when pressed)
    mb_cap.add_cylinder(radius=0.47, depth=0.22, segments=28, center=(0.0, 0.0, 0.06), mat="Mat_CoralAccent", bevel=0.02, bevel_segments=2)
    # Glowing ring trim under the mushroom lip
    mb_cap.add_torus(major_radius=0.50, minor_radius=0.032, major_segments=28, minor_segments=10, center=(0.0, 0.0, 0.14), mat="Mat_GlowWarm")
    # Giant chunky rounded mushroom dome cap
    mb_cap.add_cylinder(radius=0.58, radius2=0.54, depth=0.14, segments=32, center=(0.0, 0.0, 0.21), mat="Mat_CoralAccent", bevel=0.04, bevel_segments=3)
    mb_cap.add_sphere(radius=0.56, u_segments=32, v_segments=16, center=(0.0, 0.0, 0.22), scale=(1.0, 1.0, 0.36), mat="Mat_CoralAccent")

    cap_obj = mb_cap.finalize(collection, location=(0.0, 0.0, 0.34))
    cap_obj.parent = root

    return root


def build_fan_industrial_giant(collection, location=(0.0, 0.0, 0.0)):
    """
    Giant wall/wind-tunnel industrial fan with separate spinning blades:
      Fan_Industrial_Giant (root at center 0,0,0; blows along -Y / Unity +Z)
        ├── Fan_Housing  (origin 0,0,0: chunky shroud, front grille, mounts)
        └── Fan_Blades   (origin 0,0,0: central spinner + 5 pitched yellow blades)
    """
    root = _create_empty_root("Fan_Industrial_Giant", collection, location=location)
    rot_y = (math.pi * 0.5, 0.0, 0.0)

    # --- Fan_Housing ---
    mb_h = MeshBuilder("Fan_Housing")
    # Chunky cylindrical industrial shroud (diameter 2.4m, depth 0.64m)
    mb_h.add_hollow_cylinder(
        outer_radius=1.22,
        inner_radius=1.06,
        depth=0.64,
        segments=36,
        center=(0.0, 0.0, 0.0),
        rot=rot_y,
        mat="Mat_IndustrialBlue",
        bevel=0.032,
        bevel_segments=2,
    )
    # Front and rear heavy dark-metal flange rings
    for sy in (-0.31, 0.31):
        mb_h.add_hollow_cylinder(
            outer_radius=1.30,
            inner_radius=1.06,
            depth=0.09,
            segments=36,
            center=(0.0, sy, 0.0),
            rot=rot_y,
            mat="Mat_DarkMetal",
            bevel=0.02,
            bevel_segments=2,
        )
        mb_h.add_bolt_ring(
            radius=1.20,
            count=12,
            bolt_radius=0.028,
            bolt_depth=0.11,
            center=(0.0, sy, 0.0),
            rot=rot_y,
            mat="Mat_DarkMetal",
        )

    # 4 outer mounting feet/tabs (at 45 deg corners so it mounts to wall or floor frame)
    for i in range(4):
        a = math.pi * 0.25 + i * math.pi * 0.5
        mb_h.add_box(
            size=(0.30, 0.34, 0.22),
            center=(1.28 * math.cos(a), 0.0, 1.28 * math.sin(a)),
            rot=(0.0, -a, 0.0),
            mat="Mat_FactoryYellow",
            bevel=0.025,
            segments=2,
        )

    # Rear motor stator housing + 4 rear support struts
    mb_h.add_cylinder(radius=0.30, depth=0.26, segments=24, center=(0.0, 0.22, 0.0), rot=rot_y, mat="Mat_DarkMetal", bevel=0.025, bevel_segments=2)
    for i in range(4):
        a = i * math.pi * 0.5
        mb_h.add_box(
            size=(0.08, 0.07, 1.06),
            center=(0.56 * math.cos(a), 0.24, 0.56 * math.sin(a)),
            rot=(0.0, math.pi * 0.5 - a, 0.0),
            mat="Mat_DarkMetal",
            bevel=0.012,
            segments=1,
        )

    # Protective front grille (3 concentric dark metal rings + 4 crossbars at Y = -0.32)
    for r_ring in (0.38, 0.68, 0.96):
        mb_h.add_torus(
            major_radius=r_ring,
            minor_radius=0.022,
            major_segments=32,
            minor_segments=8,
            center=(0.0, -0.32, 0.0),
            rot=rot_y,
            mat="Mat_DarkMetal",
        )
    for i in range(4):
        a = i * math.pi * 0.25
        mb_h.add_cylinder(
            radius=0.022,
            depth=2.16,
            segments=10,
            center=(0.0, -0.32, 0.0),
            rot=(0.0, a, 0.0),
            mat="Mat_DarkMetal",
            bevel=0.004,
            bevel_segments=1,
        )

    housing_obj = mb_h.finalize(collection, location=(0.0, 0.0, 0.0))
    housing_obj.parent = root

    # --- Fan_Blades (origin at exact center (0,0,0) for spinning around Y/Unity Z) ---
    mb_b = MeshBuilder("Fan_Blades")
    # Central chunky hub + rounded nose cone facing -Y
    mb_b.add_cylinder(radius=0.24, depth=0.22, segments=24, center=(0.0, -0.02, 0.0), rot=rot_y, mat="Mat_DarkMetal", bevel=0.025, bevel_segments=2)
    mb_b.add_sphere(radius=0.22, u_segments=24, v_segments=12, center=(0.0, -0.11, 0.0), scale=(1.0, 0.65, 1.0), mat="Mat_CoralAccent")

    # 5 wide chunky pitched yellow cartoon blades
    num_blades = 5
    blade_pts = [
        (0.18, -0.09),
        (0.55, -0.22),
        (0.92, -0.24),
        (1.00, -0.14),
        (1.00, 0.14),
        (0.92, 0.24),
        (0.55, 0.20),
        (0.18, 0.09),
    ]
    pitch = math.radians(28.0)
    for i in range(num_blades):
        a = 2.0 * math.pi * i / num_blades
        # Extrude flat blade along Z, then pitch around local X (radial) and place around Y axis
        # Using a clean pitched bevelled box/paddle per blade in XZ plane
        # Build with add_extruded_profile oriented cleanly
        # First create blade in XY (X=radial, Y=chord, Z=thickness), pitch around X, then rotate around Y!
        before = set(mb_b.bm.faces)
        mb_b.add_extruded_profile(
            blade_pts,
            depth=0.055,
            center=(0.0, 0.0, 0.0),
            rot=(0.0, 0.0, 0.0),
            mat="Mat_FactoryYellow",
            bevel=0.018,
            bevel_segments=2,
            axis="Z",
        )
        new_faces = [f for f in mb_b.bm.faces if f not in before]
        verts = list({v for f in new_faces for v in f.verts})
        # Map blade XY -> XZ plane, pitch around radial axis, then spin by angle `a` around Y
        import bmesh
        from mathutils import Euler, Matrix
        xf = (
            Euler((0.0, a, 0.0), "XYZ").to_matrix().to_4x4()
            @ Euler((math.pi * 0.5 + pitch, 0.0, 0.0), "XYZ").to_matrix().to_4x4()
        )
        bmesh.ops.transform(mb_b.bm, matrix=xf, verts=verts)

    blades_obj = mb_b.finalize(collection, location=(0.0, 0.0, 0.0))
    blades_obj.parent = root

    return root


def build_claw_grabber_3prong(collection, location=(0.0, 0.0, 0.0)):
    """
    Toy Story style 3-prong arcade claw grabber with clean articulated hierarchy:
      Claw_Grabber_3Prong (root at rail mount 0,0,0)
        └── Claw_Trolley  (origin 0,0,0: overhead rail carriage + wheels)
              └── Claw_Head (origin 0,0,-0.88: cable + chunky dome head)
                    ├── Claw_Prong_1 (origin at hinge pin 0 deg)
                    ├── Claw_Prong_2 (origin at hinge pin 120 deg)
                    └── Claw_Prong_3 (origin at hinge pin 240 deg)
    """
    root = _create_empty_root("Claw_Grabber_3Prong", collection, location=location)

    # --- Claw_Trolley (origin at top rail contact 0,0,0) ---
    mb_t = MeshBuilder("Claw_Trolley")
    # Main yellow overhead carriage body
    mb_t.add_box(size=(0.92, 0.72, 0.34), center=(0.0, 0.0, -0.17), mat="Mat_FactoryYellow", bevel=0.04, segments=2)
    mb_t.add_box(size=(0.76, 0.78, 0.14), center=(0.0, 0.0, -0.17), mat="Mat_DarkMetal", bevel=0.025, segments=2)
    # 4 chunky side rail guide wheels
    for sx in (-0.34, 0.34):
        for sy in (-0.40, 0.40):
            mb_t.add_cylinder(
                radius=0.14,
                depth=0.09,
                segments=20,
                center=(sx, sy, -0.06),
                rot=(math.pi * 0.5, 0.0, 0.0),
                mat="Mat_RubberDark",
                bevel=0.02,
                bevel_segments=2,
            )
            mb_t.add_cylinder(
                radius=0.06,
                depth=0.11,
                segments=12,
                center=(sx, sy, -0.06),
                rot=(math.pi * 0.5, 0.0, 0.0),
                mat="Mat_DarkMetal",
                bevel=0.01,
                bevel_segments=1,
            )
    # Bottom winch nozzle collar
    mb_t.add_cylinder(radius=0.18, depth=0.14, segments=20, center=(0.0, 0.0, -0.38), mat="Mat_DarkMetal", bevel=0.02, bevel_segments=2)

    trolley_obj = mb_t.finalize(collection, location=(0.0, 0.0, 0.0))
    trolley_obj.parent = root

    # --- Claw_Head (child of Claw_Trolley, origin at Z = -0.92) ---
    mb_head = MeshBuilder("Claw_Head")
    # Cable rod connecting trolley down to head
    mb_head.add_cylinder(radius=0.045, depth=0.58, segments=14, center=(0.0, 0.0, 0.42), mat="Mat_DarkMetal", bevel=0.008, bevel_segments=1)
    # Chunky dome/cylinder head housing
    mb_head.add_cylinder(radius=0.30, radius2=0.24, depth=0.28, segments=24, center=(0.0, 0.0, 0.04), mat="Mat_FactoryYellow", bevel=0.035, bevel_segments=2)
    mb_head.add_cylinder(radius=0.32, depth=0.10, segments=24, center=(0.0, 0.0, -0.06), mat="Mat_IndustrialBlue", bevel=0.02, bevel_segments=2)
    # Bottom glowing core lens + hub
    mb_head.add_cylinder(radius=0.22, depth=0.12, segments=20, center=(0.0, 0.0, -0.15), mat="Mat_DarkMetal", bevel=0.02, bevel_segments=2)
    mb_head.add_sphere(radius=0.11, u_segments=18, v_segments=10, center=(0.0, 0.0, -0.22), scale=(1.0, 1.0, 0.65), mat="Mat_GlowWarm")

    hinge_r = 0.25
    hinge_z = -0.15
    # 3 hinge clevis brackets around head
    for i in range(3):
        a = -math.pi * 0.5 + i * (2.0 * math.pi / 3.0)
        ca, sa = math.cos(a), math.sin(a)
        mb_head.add_box(
            size=(0.14, 0.14, 0.14),
            center=(hinge_r * ca, hinge_r * sa, hinge_z),
            rot=(0.0, 0.0, a),
            mat="Mat_DarkMetal",
            bevel=0.02,
            segments=2,
        )

    head_obj = mb_head.finalize(collection, location=(0.0, 0.0, -0.92))
    head_obj.parent = trolley_obj

    # --- Claw_Prong_1 / 2 / 3 (each child of Claw_Head, origin on exact hinge pin!) ---
    for i in range(3):
        a = -math.pi * 0.5 + i * (2.0 * math.pi / 3.0)
        ca, sa = math.cos(a), math.sin(a)
        hinge_pos = (hinge_r * ca, hinge_r * sa, hinge_z)

        mb_p = MeshBuilder(f"Claw_Prong_{i + 1}")

        # Build prong geometry in local radial plane (X = radial outward, Z = down),
        # then rotate by `a` around Z so Rotation=(0,0,0) is cleanly baked!
        # Hinge pin cylinder at local (0,0,0)
        mb_p.add_cylinder(
            radius=0.055,
            depth=0.16,
            segments=16,
            center=(0.0, 0.0, 0.0),
            rot=(math.pi * 0.5, 0.0, a),
            mat="Mat_FactoryYellow",
            bevel=0.012,
            bevel_segments=1,
        )

        # Upper arm: flares outward from (0,0) to elbow (0.34, -0.36)
        p0 = Vector((0.0, 0.0))
        p1 = Vector((0.34, -0.36))
        p2 = Vector((0.08, -0.82))

        def add_arm_seg(pa, pb, thick_r, thick_t, mat):
            mid = (pa + pb) * 0.5
            diff = pb - pa
            length = diff.length + 0.04
            pitch_ang = math.atan2(diff.x, -diff.y)
            # In radial plane: x -> radial*cos(a), y -> radial*sin(a)
            cx = mid.x * ca
            cy = mid.x * sa
            cz = mid.y
            # Rotate box so its Z aligns along (diff.x*ca, diff.x*sa, diff.y)
            mb_p.add_box(
                size=(thick_r, thick_t, length),
                center=(cx, cy, cz),
                rot=(0.0, -pitch_ang, a),
                mat=mat,
                bevel=0.024,
                segments=2,
            )

        add_arm_seg(p0, p1, 0.095, 0.115, "Mat_DarkMetal")
        # Chunky elbow knuckle joint at p1
        mb_p.add_cylinder(
            radius=0.072,
            depth=0.14,
            segments=16,
            center=(p1.x * ca, p1.x * sa, p1.y),
            rot=(math.pi * 0.5, 0.0, a),
            mat="Mat_FactoryYellow",
            bevel=0.016,
            bevel_segments=2,
        )
        # Lower grabbing arm: curves inward from elbow p1 to tip p2
        add_arm_seg(p1, p2, 0.085, 0.105, "Mat_DarkMetal")

        # Soft chunky coral + rubber gripper pad at tip p2
        mb_p.add_sphere(
            radius=0.078,
            u_segments=16,
            v_segments=10,
            center=(p2.x * ca, p2.x * sa, p2.y),
            scale=(1.0, 1.0, 1.0),
            mat="Mat_CoralAccent",
        )
        mb_p.add_box(
            size=(0.07, 0.12, 0.16),
            center=((p2.x - 0.025) * ca, (p2.x - 0.025) * sa, p2.y + 0.05),
            rot=(0.0, math.radians(24.0), a),
            mat="Mat_RubberDark",
            bevel=0.02,
            segments=2,
        )

        prong_obj = mb_p.finalize(collection, location=hinge_pos)
        prong_obj.parent = head_obj

    return root


def build_platform_modular_2x2(collection, location=(0.0, 0.0, 0.0)):
    """
    2m x 2m elevated modular industrial platform (top height = 1.0m to snap with Ramp_Wide).
    Chunky blue non-slip deck, yellow safety edge frame, 4 corner steel legs & cross braces.
    Pivot: bottom-center (0,0,0).
    """
    mb = MeshBuilder("Platform_Modular_2x2")

    # Main platform deck slab (top at Z=1.0)
    mb.add_box(size=(1.88, 1.88, 0.22), center=(0.0, 0.0, 0.89), mat="Mat_IndustrialBlue", bevel=0.025, segments=2)

    # Chunky yellow perimeter safety edge frame (2.0 x 2.0 exact grid snap)
    for sy in (-0.93, 0.93):
        mb.add_box(size=(2.00, 0.14, 0.26), center=(0.0, sy, 0.87), mat="Mat_FactoryYellow", bevel=0.028, segments=2)
    for sx in (-0.93, 0.93):
        mb.add_box(size=(0.14, 1.76, 0.26), center=(sx, 0.0, 0.87), mat="Mat_FactoryYellow", bevel=0.028, segments=2)

    # Subtle stylized non-slip deck plate tiles (2x2)
    for sx in (-0.42, 0.42):
        for sy in (-0.42, 0.42):
            mb.add_box(size=(0.74, 0.74, 0.025), center=(sx, sy, 1.005), mat="Mat_DarkMetal", bevel=0.008, segments=1)

    # 4 corner steel support legs (Z = 0.0..0.78) + feet + horizontal braces
    for sx in (-0.82, 0.82):
        for sy in (-0.82, 0.82):
            mb.add_box(size=(0.18, 0.18, 0.78), center=(sx, sy, 0.39), mat="Mat_DarkMetal", bevel=0.024, segments=2)
            mb.add_box(size=(0.26, 0.26, 0.08), center=(sx, sy, 0.04), mat="Mat_DarkMetal", bevel=0.018, segments=2)

    # Perimeter lower cross beams
    for sy in (-0.82, 0.82):
        mb.add_box(size=(1.54, 0.10, 0.10), center=(0.0, sy, 0.28), mat="Mat_DarkMetal", bevel=0.016, segments=2)
    for sx in (-0.82, 0.82):
        mb.add_box(size=(0.10, 1.54, 0.10), center=(sx, 0.0, 0.28), mat="Mat_DarkMetal", bevel=0.016, segments=2)

    return mb.finalize(collection, location=location)


def build_ramp_wide(collection, location=(0.0, 0.0, 0.0)):
    """
    2.0m wide x 2.4m deep wide industrial ramp rising smoothly from Z=0 at Y=-1.2
    to Z=1.0m at Y=+1.2 (matches Platform_Modular_2x2!).
    Includes yellow side curbs and anti-slip dark rubber tread ribs.
    Pivot: bottom-center (0,0,0).
    """
    mb = MeshBuilder("Ramp_Wide")

    # Extruded wedge body along X (width 1.80m)
    # Profile in (Y, Z): (-1.2, 0.0) -> (+1.2, 0.0) -> (+1.2, 1.0) -> (-1.2, 0.08)
    wedge_pts = [
        (-1.20, 0.0),
        (1.20, 0.0),
        (1.20, 1.00),
        (-1.20, 0.08),
    ]
    mb.add_extruded_profile(
        wedge_pts,
        depth=1.76,
        center=(0.0, 0.0, 0.0),
        rot=(0.0, 0.0, math.pi * 0.5),
        mat="Mat_IndustrialBlue",
        bevel=0.025,
        bevel_segments=2,
        axis="Y",
    )

    # Chunky yellow raised side curbs along left & right edges (X = +/-0.93)
    curb_pts = [
        (-1.20, 0.0),
        (1.20, 0.0),
        (1.20, 1.08),
        (-1.20, 0.16),
    ]
    for sx in (-0.93, 0.93):
        mb.add_extruded_profile(
            curb_pts,
            depth=0.14,
            center=(sx, 0.0, 0.0),
            rot=(0.0, 0.0, math.pi * 0.5),
            mat="Mat_FactoryYellow",
            bevel=0.022,
            bevel_segments=2,
            axis="Y",
        )

    # Anti-slip dark rubber tread strips along the ramp slope
    slope_ang = math.atan2(1.00 - 0.08, 2.40)
    num_treads = 7
    for i in range(num_treads):
        t = (i + 0.5) / num_treads
        ty = -1.10 + t * 2.20
        tz = 0.08 + ((ty + 1.20) / 2.40) * 0.92 + 0.015
        mb.add_box(
            size=(1.62, 0.08, 0.03),
            center=(0.0, ty, tz),
            rot=(slope_ang, 0.0, 0.0),
            mat="Mat_RubberDark",
            bevel=0.01,
            segments=1,
        )

    # Rear dark metal bumper plate
    mb.add_box(size=(1.88, 0.08, 0.92), center=(0.0, 1.18, 0.46), mat="Mat_DarkMetal", bevel=0.018, segments=2)

    return mb.finalize(collection, location=location)


def build_railing_yellow_2m(collection, location=(0.0, 0.0, 0.0)):
    """
    2m modular chunky yellow industrial safety railing along X [-1, +1], height 1.05m.
    Pivot: bottom-center (0,0,0).
    """
    mb = MeshBuilder("Railing_Yellow_2m")
    rot_x = (0.0, math.pi * 0.5, 0.0)

    # 3 sturdy vertical posts + dark-metal bolted base flanges
    for px in (-0.94, 0.0, 0.94):
        mb.add_cylinder(radius=0.048, depth=0.98, segments=16, center=(px, 0.0, 0.51), mat="Mat_FactoryYellow", bevel=0.012, bevel_segments=1)
        mb.add_box(size=(0.18, 0.18, 0.06), center=(px, 0.0, 0.03), mat="Mat_DarkMetal", bevel=0.015, segments=2)
        # Rounded top elbow/cap sphere
        mb.add_sphere(radius=0.056, u_segments=16, v_segments=10, center=(px, 0.0, 1.00), mat="Mat_FactoryYellow")

    # Top handrail (Z=1.00) and mid safety rail (Z=0.55)
    mb.add_cylinder(radius=0.052, depth=2.00, segments=16, center=(0.0, 0.0, 1.00), rot=rot_x, mat="Mat_FactoryYellow", bevel=0.012, bevel_segments=1)
    mb.add_cylinder(radius=0.038, depth=1.96, segments=14, center=(0.0, 0.0, 0.55), rot=rot_x, mat="Mat_FactoryYellow", bevel=0.01, bevel_segments=1)

    # Lower dark-metal kickplate board
    mb.add_box(size=(1.96, 0.04, 0.14), center=(0.0, 0.0, 0.12), mat="Mat_DarkMetal", bevel=0.01, segments=1)

    return mb.finalize(collection, location=location)


def build_railing_corner(collection, location=(0.0, 0.0, 0.0)):
    """
    90-degree L-shaped chunky yellow safety railing extending +1.0m along +X
    and +1.0m along +Y, height 1.05m. Pivot: bottom corner (0,0,0).
    """
    mb = MeshBuilder("Railing_Corner")
    rot_x = (0.0, math.pi * 0.5, 0.0)
    rot_y = (math.pi * 0.5, 0.0, 0.0)

    # Corner post + two end posts
    for px, py in ((0.0, 0.0), (0.94, 0.0), (0.0, 0.94)):
        mb.add_cylinder(radius=0.048, depth=0.98, segments=16, center=(px, py, 0.51), mat="Mat_FactoryYellow", bevel=0.012, bevel_segments=1)
        mb.add_box(size=(0.18, 0.18, 0.06), center=(px, py, 0.03), mat="Mat_DarkMetal", bevel=0.015, segments=2)
        mb.add_sphere(radius=0.056, u_segments=16, v_segments=10, center=(px, py, 1.00), mat="Mat_FactoryYellow")

    # Mid corner ball joint
    mb.add_sphere(radius=0.048, u_segments=14, v_segments=10, center=(0.0, 0.0, 0.55), mat="Mat_FactoryYellow")

    # +X arm rails & kickplate
    mb.add_cylinder(radius=0.052, depth=1.00, segments=16, center=(0.50, 0.0, 1.00), rot=rot_x, mat="Mat_FactoryYellow", bevel=0.012, bevel_segments=1)
    mb.add_cylinder(radius=0.038, depth=0.98, segments=14, center=(0.49, 0.0, 0.55), rot=rot_x, mat="Mat_FactoryYellow", bevel=0.01, bevel_segments=1)
    mb.add_box(size=(0.98, 0.04, 0.14), center=(0.49, 0.0, 0.12), mat="Mat_DarkMetal", bevel=0.01, segments=1)

    # +Y arm rails & kickplate
    mb.add_cylinder(radius=0.052, depth=1.00, segments=16, center=(0.0, 0.50, 1.00), rot=rot_y, mat="Mat_FactoryYellow", bevel=0.012, bevel_segments=1)
    mb.add_cylinder(radius=0.038, depth=0.98, segments=14, center=(0.0, 0.49, 0.55), rot=rot_y, mat="Mat_FactoryYellow", bevel=0.01, bevel_segments=1)
    mb.add_box(size=(0.04, 0.98, 0.14), center=(0.0, 0.49, 0.12), mat="Mat_DarkMetal", bevel=0.01, segments=1)

    return mb.finalize(collection, location=location)


def build_floor_pad_numbered(collection, location=(0.0, 0.0, 0.0), pad_mat="Mat_PastelYellow", name="Floor_Pad_Numbered"):
    """
    Reference-faithful circular floor activation/slot pad (slots 1-8):
    light-grey outer rim (`Mat_PipeGrey`), pastel colored circular center disc,
    and a small colored square label tab attached to the outer side (-Y).
    Pivot: bottom-center (0,0,0). Diameter ~1.64m, height ~0.075m.
    """
    mb = MeshBuilder(name)

    # Outer chunky bevelled light-grey metal rim
    mb.add_cylinder(radius=0.82, radius2=0.77, depth=0.068, segments=32, center=(0.0, 0.0, 0.034), mat="Mat_PipeGrey", bevel=0.018, bevel_segments=2)

    # Clean pastel colored circular center disc (ready for Unity slot number / light-up!)
    mb.add_cylinder(radius=0.66, depth=0.032, segments=32, center=(0.0, 0.0, 0.056), mat=pad_mat, bevel=0.012, bevel_segments=2)

    # Small colored square label tag attached neatly to the outer edge (-Y) matching reference
    mb.add_box(size=(0.36, 0.30, 0.044), center=(0.0, -0.84, 0.022), mat="Mat_PipeGrey", bevel=0.010, segments=1)
    mb.add_box(size=(0.28, 0.22, 0.026), center=(0.0, -0.85, 0.036), mat=pad_mat, bevel=0.008, segments=1)

    return mb.finalize(collection, location=location)


def build_start_platform_complete(collection, location=(0.0, 0.0, 0.0)):
    """
    Reference-faithful wide East Host START Platform:
      - Main stage: 7.6m long (Y: -3.8..+3.8) x 3.4m wide (X: -1.7..+1.7) x 1.4m tall
      - Orange/yellow industrial scaffold beams & prominent diagonal cross-braces underneath
      - Anti-slip light-grey deck with chunky yellow trim & painted yellow circle around button
      - Long 4.2m wide ramp descending southward (-Y: -3.8..-8.0) with SLOPED yellow
        handrails on both sides joining upper deck railings (100% open passage at ramp top!)
      - Giant START Button (`Button_Base` + separate movable `Button_Start_Cap`)!
    Pivot: bottom-center of main stage (0,0,0).
    """
    root = _create_empty_root("StartPlatform_Complete", collection, location=location)

    mb = MeshBuilder("StartPlatform_Structure")
    deck_w, deck_l, deck_h = 3.40, 7.60, 1.40
    deck_t = 0.22

    # --- 1. Main Anti-Slip Grey Deck + Yellow Perimeter Safety Curb ---
    mb.add_box(size=(deck_w - 0.16, deck_l - 0.16, deck_t), center=(0.0, 0.0, deck_h - deck_t * 0.5), mat="Mat_FloorConcreteBlueGrey", bevel=0.02, segments=2)
    # Chunky yellow perimeter edge beams (4 sides, cleanly stepped so zero coincident corner edges)
    for sx in (-deck_w * 0.5 + 0.09, deck_w * 0.5 - 0.09):
        mb.add_box(size=(0.18, deck_l, deck_t + 0.06), center=(sx, 0.0, deck_h - deck_t * 0.5), mat="Mat_FactoryYellow", bevel=0.028, segments=2)
    for sy in (-deck_l * 0.5 + 0.09, deck_l * 0.5 - 0.09):
        mb.add_box(size=(deck_w - 0.24, 0.18, deck_t + 0.05), center=(0.0, sy, deck_h - deck_t * 0.5), mat="Mat_FactoryYellow", bevel=0.028, segments=2)

    # Painted thin yellow circle around the START button position (centered at X=0.25, Y=0.35)
    btn_x, btn_y = 0.25, 0.35
    mb.add_hollow_cylinder(
        outer_radius=1.22,
        inner_radius=1.10,
        depth=0.016,
        segments=36,
        center=(btn_x, btn_y, deck_h + 0.006),
        mat="Mat_FactoryYellow",
        bevel=0.004,
        bevel_segments=1,
    )

    # --- 2. Orange/Yellow Industrial Scaffold Legs + Diagonal Under-Braces ---
    leg_ys = (-3.55, -1.20, 1.20, 3.55)
    leg_xs = (-1.50, 1.50)
    leg_h = deck_h - deck_t + 0.04
    for sx in leg_xs:
        for sy in leg_ys:
            mb.add_box(size=(0.22, 0.22, leg_h), center=(sx, sy, leg_h * 0.5), mat="Mat_ScaffoldOrange", bevel=0.024, segments=2)
            mb.add_box(size=(0.34, 0.34, 0.10), center=(sx, sy, 0.05), mat="Mat_TrussBlueGrey", bevel=0.018, segments=2)
    # Horizontal lower orange tie rails along front-facing (-X) and rear (+X) sides
    for sx in leg_xs:
        mb.add_box(size=(0.14, deck_l - 0.30, 0.14), center=(sx, 0.0, 0.26), mat="Mat_ScaffoldOrange", bevel=0.018, segments=2)
    # Prominent diagonal orange/yellow scaffold braces across all 3 bays on the visible -X face!
    for i in range(len(leg_ys) - 1):
        y0, y1 = leg_ys[i], leg_ys[i + 1]
        bay_len = y1 - y0
        mid_y = (y0 + y1) * 0.5
        diag_h = leg_h - 0.26
        d_len = math.hypot(bay_len, diag_h)
        d_ang = math.atan2(diag_h, bay_len)
        for sign in (-1.0, 1.0):
            mb.add_box(
                size=(0.12, d_len, 0.12),
                center=(-1.50, mid_y, 0.26 + diag_h * 0.5),
                rot=(sign * d_ang, 0.0, 0.0),
                mat="Mat_ScaffoldOrange",
                bevel=0.016,
                segments=2,
            )

    # --- 3. Long Wide Ramp (4.2m run, 2.2m wide) descending southward (-Y: -3.8 -> -8.0) ---
    ramp_w = 2.20
    ramp_run = 4.20
    ramp_cx = -0.35  # Aligned toward the arena side of the stage
    ramp_y_top = -deck_l * 0.5  # -3.80
    ramp_y_bot = ramp_y_top - ramp_run  # -8.00
    ramp_cy = (ramp_y_top + ramp_y_bot) * 0.5

    # Extruded ramp wedge (exact slope from -ramp_run/2 to +ramp_run/2, plus flat overlap tongue into stage)
    wedge_pts = [
        (-ramp_run * 0.5, 0.0),
        (ramp_run * 0.5 + 0.14, 0.0),
        (ramp_run * 0.5 + 0.14, deck_h),
        (ramp_run * 0.5, deck_h),
        (-ramp_run * 0.5, 0.08),
    ]
    mb.add_extruded_profile(
        wedge_pts,
        depth=ramp_w - 0.24,
        center=(ramp_cx, ramp_cy, 0.0),
        rot=(0.0, 0.0, math.pi * 0.5),
        mat="Mat_FloorConcreteBlueGrey",
        bevel=0.022,
        bevel_segments=2,
        axis="Y",
    )
    # Chunky orange/yellow side ramp curbs
    curb_pts = [
        (-ramp_run * 0.5, 0.0),
        (ramp_run * 0.5 + 0.14, 0.0),
        (ramp_run * 0.5 + 0.14, deck_h + 0.08),
        (ramp_run * 0.5, deck_h + 0.08),
        (-ramp_run * 0.5, 0.16),
    ]
    for sx in (ramp_cx - ramp_w * 0.5 + 0.08, ramp_cx + ramp_w * 0.5 - 0.08):
        mb.add_extruded_profile(
            curb_pts,
            depth=0.16,
            center=(sx, ramp_cy, 0.0),
            rot=(0.0, 0.0, math.pi * 0.5),
            mat="Mat_ScaffoldOrange",
            bevel=0.020,
            bevel_segments=2,
            axis="Y",
        )

    # Anti-slip subtle grey tread bars deeply seated into ramp slope (zero float!)
    slope_ang = math.atan2(deck_h - 0.08, ramp_run)
    for i in range(9):
        t = (i + 0.5) / 9.0
        ty = ramp_y_bot + t * ramp_run
        tz = 0.08 + t * (deck_h - 0.08) + 0.002
        mb.add_box(size=(ramp_w - 0.34, 0.075, 0.036), center=(ramp_cx, ty, tz), rot=(slope_ang, 0.0, 0.0), mat="Mat_TrussBlueGrey", bevel=0.008, segments=1)

    # --- 4. Sloped Yellow Handrails on BOTH Sides of the Ramp + Upper Deck Railings ---
    rail_h = 1.02
    rot_x = (0.0, math.pi * 0.5, 0.0)
    rot_y = (math.pi * 0.5, 0.0, 0.0)

    def _add_post(px, py, z_base):
        mb.add_cylinder(radius=0.048, depth=rail_h, segments=14, center=(px, py, z_base + rail_h * 0.5), mat="Mat_FactoryYellow", bevel=0.010, bevel_segments=1)
        mb.add_sphere(radius=0.056, u_segments=14, v_segments=8, center=(px, py, z_base + rail_h), mat="Mat_FactoryYellow")

    # Ramp sloped handrails (left & right curbs of ramp)
    slope_len = math.hypot(ramp_run, deck_h - 0.08)
    for rx in (ramp_cx - ramp_w * 0.5 + 0.08, ramp_cx + ramp_w * 0.5 - 0.08):
        for t in (0.04, 0.36, 0.68, 0.98):
            py = ramp_y_bot + t * ramp_run
            pz = 0.08 + t * (deck_h - 0.08)
            _add_post(rx, py, pz)
        # Top & mid sloped tubular handrails following exact ramp angle (parallel to ramp slope!)
        mid_z = 0.08 + (deck_h - 0.08) * 0.5
        for h_off, rad in ((rail_h, 0.052), (rail_h * 0.52, 0.038)):
            mb.add_cylinder(
                radius=rad,
                depth=slope_len,
                segments=14,
                center=(rx, ramp_cy, mid_z + h_off),
                rot=(math.pi * 0.5 + slope_ang, 0.0, 0.0),
                mat="Mat_FactoryYellow",
                bevel=0.010,
                bevel_segments=1,
            )

    # Upper deck yellow railings:
    # - West long edge (X = -1.61, Y = -3.72..+3.72) facing central arena
    west_rx = -deck_w * 0.5 + 0.09
    for py in (-3.72, -1.86, 0.0, 1.86, 3.72):
        _add_post(west_rx, py, deck_h)
    mb.add_cylinder(radius=0.052, depth=deck_l - 0.14, segments=14, center=(west_rx, 0.0, deck_h + rail_h), rot=rot_y, mat="Mat_FactoryYellow", bevel=0.010, bevel_segments=1)
    mb.add_cylinder(radius=0.038, depth=deck_l - 0.14, segments=12, center=(west_rx, 0.0, deck_h + rail_h * 0.52), rot=rot_y, mat="Mat_FactoryYellow", bevel=0.010, bevel_segments=1)

    # - North short edge (Y = +3.72, X = -1.61..+1.61)
    north_ry = deck_l * 0.5 - 0.09
    for px in (-0.54, 0.54, deck_w * 0.5 - 0.09):
        _add_post(px, north_ry, deck_h)
    mb.add_cylinder(radius=0.052, depth=deck_w - 0.16, segments=14, center=(0.0, north_ry, deck_h + rail_h), rot=rot_x, mat="Mat_FactoryYellow", bevel=0.010, bevel_segments=1)
    mb.add_cylinder(radius=0.038, depth=deck_w - 0.16, segments=12, center=(0.0, north_ry, deck_h + rail_h * 0.52), rot=rot_x, mat="Mat_FactoryYellow", bevel=0.010, bevel_segments=1)

    # - South short edge: 100% OPEN over ramp [ramp_cx - ramp_w/2 .. ramp_cx + ramp_w/2] = [-1.45 .. +0.75];
    #   closed stub railing ONLY from +0.75 to +1.61 (East of ramp opening)!
    south_ry = -deck_l * 0.5 + 0.09
    east_edge_x = deck_w * 0.5 - 0.09
    ramp_east_x = ramp_cx + ramp_w * 0.5 - 0.08
    _add_post(east_edge_x, south_ry, deck_h)
    stub_w = east_edge_x - ramp_east_x
    stub_cx = (east_edge_x + ramp_east_x) * 0.5
    mb.add_cylinder(radius=0.052, depth=stub_w + 0.06, segments=14, center=(stub_cx, south_ry, deck_h + rail_h), rot=rot_x, mat="Mat_FactoryYellow", bevel=0.010, bevel_segments=1)
    mb.add_cylinder(radius=0.038, depth=stub_w + 0.06, segments=12, center=(stub_cx, south_ry, deck_h + rail_h * 0.52), rot=rot_x, mat="Mat_FactoryYellow", bevel=0.010, bevel_segments=1)

    struct_obj = mb.finalize(collection, location=(0.0, 0.0, 0.0))
    struct_obj.parent = root

    # --- 5. Giant START Button mounted on deck (Button_Base + separate Button_Start_Cap) ---
    btn_root = build_button_start_giant(collection, location=(btn_x, btn_y, deck_h))
    btn_root.name = "StartPlatform_Button"
    btn_root.parent = root

    return root


def build_foam_pit_complete(collection, location=(0.0, 0.0, 0.0)):
    """
    Reference-faithful Giant Soft Foam Cube Pit (8.0m x 5.2m x 0.92m):
      - Thick padded warm-yellow gym-mat cushions forming all 4 walls
      - Soft beige/cream padded entrance slide/ramp integrated on the +Y (center-facing) wall
      - Filled organically with ~112 pastel FoamCube_Soft (~0.45m) cubes in 5 pastel colors!
    Pivot: bottom-center (0,0,0). Slide faces +Y (toward arena center when placed in SE corner).
    """
    import random

    root = _create_empty_root("FoamPit_Complete", collection, location=location)

    # --- 1. FoamPit_Frame (padded gym-mat walls + floor + beige slide) ---
    mb = MeshBuilder("FoamPit_Frame")
    pit_w, pit_d, pit_h = 8.0, 5.2, 0.92
    wall_t = 0.62

    # Soft padded interior floor mat
    mb.add_box(size=(pit_w - 0.20, pit_d - 0.20, 0.14), center=(0.0, 0.0, 0.07), mat="Mat_ArenaPaintBlue", bevel=0.03, segments=2)

    # Thick segmented warm-yellow padded gym-mat perimeter cushions (generous rounded bevels!)
    # South wall (-Y): 3 thick pillowy cushion segments
    for i in range(3):
        seg_w = (pit_w - 0.08) / 3.0
        sx = -pit_w * 0.5 + 0.04 + (i + 0.5) * seg_w
        mb.add_box(size=(seg_w + 0.06, wall_t, pit_h), center=(sx, -pit_d * 0.5 + wall_t * 0.5, pit_h * 0.5), mat="Mat_FactoryYellow", bevel=0.14, segments=3)

    # North wall (+Y): 2 outer padded segments leaving a clean 2.2m gap in center for the beige padded slide!
    for sx in (-2.55, 2.55):
        mb.add_box(size=(2.90, wall_t, pit_h), center=(sx, pit_d * 0.5 - wall_t * 0.5, pit_h * 0.5), mat="Mat_FactoryYellow", bevel=0.14, segments=3)

    # West (-X) and East (+X) padded side cushion walls (2 cushion segments each)
    for sx in (-pit_w * 0.5 + wall_t * 0.5, pit_w * 0.5 - wall_t * 0.5):
        for sy in (-1.15, 1.15):
            mb.add_box(size=(wall_t, 2.40, pit_h), center=(sx, sy, pit_h * 0.5), mat="Mat_FactoryYellow", bevel=0.14, segments=3)

    # Beige/Cream Padded Slide / Ramp draped over the North (+Y) center entry!
    slide_w = 2.05
    # Outer approach ramp rising from outside (+Y = +3.55 -> +2.35) up to wall top (Z=0.92)
    outer_pts = [
        (-0.85, 0.0),
        (0.85, 0.0),
        (-0.70, pit_h + 0.06),
        (-0.85, pit_h + 0.06),
    ]
    # Simpler super-clean bevelled cushion slide built from exact angled slabs + rounded crest!
    crest_y = pit_d * 0.5 - wall_t * 0.5  # +2.29
    # Rounded top crest bolster
    mb.add_cylinder(
        radius=0.34,
        depth=slide_w,
        segments=20,
        center=(0.0, crest_y, pit_h - 0.16),
        rot=(0.0, math.pi * 0.5, 0.0),
        mat="Mat_WarmWall",
        bevel=0.06,
        bevel_segments=2,
    )
    # Outer sloped padded slide facing arena (+Y)
    mb.add_box(
        size=(slide_w, 1.55, 0.34),
        center=(0.0, crest_y + 0.68, pit_h * 0.50),
        rot=(math.radians(-34.0), 0.0, 0.0),
        mat="Mat_WarmWall",
        bevel=0.08,
        segments=3,
    )
    # Inner sloped padded slide dropping down into the foam cubes (-Y)
    mb.add_box(
        size=(slide_w, 1.55, 0.34),
        center=(0.0, crest_y - 0.68, pit_h * 0.50),
        rot=(math.radians(34.0), 0.0, 0.0),
        mat="Mat_WarmWall",
        bevel=0.08,
        segments=3,
    )
    # Coral/orange padded side cheeks flanking the beige slide (matching reference!)
    for sx in (-slide_w * 0.5 - 0.10, slide_w * 0.5 + 0.10):
        mb.add_box(size=(0.24, 1.95, pit_h + 0.04), center=(sx, crest_y, pit_h * 0.5), mat="Mat_ScaffoldOrange", bevel=0.08, segments=2)

    frame_obj = mb.finalize(collection, location=(0.0, 0.0, 0.0))
    frame_obj.parent = root

    # --- 2. FoamPit_Cubes (112 soft pastel ~0.45m foam cubes piled organically inside!) ---
    mb_cubes = MeshBuilder("FoamPit_Cubes")
    pastel_mats = [
        "Mat_PastelPink",
        "Mat_PastelBlue",
        "Mat_PastelYellow",
        "Mat_PastelGreen",
        "Mat_PastelPurple",
    ]
    rng = random.Random(42)

    # Bottom dense layer + upper organic tumbled layer so cubes fill the pit lushly with zero floating!
    inner_x = pit_w * 0.5 - wall_t - 0.24
    inner_y = pit_d * 0.5 - wall_t - 0.24
    cube_s = 0.45

    # Layer 1 (base layer resting on pit floor Z = 0.12..0.57)
    nx1, ny1 = 11, 6
    for ix in range(nx1):
        for iy in range(ny1):
            cx = -inner_x + (ix + 0.5) * (2.0 * inner_x / nx1) + rng.uniform(-0.04, 0.04)
            cy = -inner_y + (iy + 0.5) * (2.0 * inner_y / ny1) + rng.uniform(-0.04, 0.04)
            # Keep clear of the inner slide ramp
            if abs(cx) < 1.15 and cy > 0.85:
                continue
            mat = pastel_mats[(ix * 3 + iy * 2 + rng.randint(0, 4)) % len(pastel_mats)]
            mb_cubes.add_box(
                size=(cube_s, cube_s, cube_s),
                center=(cx, cy, 0.34),
                rot=(rng.uniform(-0.12, 0.12), rng.uniform(-0.12, 0.12), rng.uniform(-0.6, 0.6)),
                mat=mat,
                bevel=0.072,
                segments=2,
            )

    # Layer 2 (upper cozy tumbled layer seated cleanly on layer 1, Z = 0.68..0.82)
    nx2, ny2 = 10, 5
    for ix in range(nx2):
        for iy in range(ny2):
            cx = -inner_x + 0.18 + (ix + 0.5) * (2.0 * (inner_x - 0.18) / nx2) + rng.uniform(-0.08, 0.08)
            cy = -inner_y + 0.15 + (iy + 0.5) * (2.0 * (inner_y - 0.15) / ny2) + rng.uniform(-0.08, 0.08)
            if abs(cx) < 1.25 and cy > 0.55:
                continue
            mat = pastel_mats[(ix + iy * 3 + rng.randint(0, 4)) % len(pastel_mats)]
            mb_cubes.add_box(
                size=(cube_s, cube_s, cube_s),
                center=(cx, cy, rng.uniform(0.62, 0.76)),
                rot=(rng.uniform(-0.35, 0.35), rng.uniform(-0.35, 0.35), rng.uniform(-1.5, 1.5)),
                mat=mat,
                bevel=0.072,
                segments=2,
            )

    # Loose tumbled cubes sit on FoamPit_Frame; tag so connectivity validator permits loose cubes
    cubes_obj = mb_cubes.finalize(collection, location=(0.0, 0.0, 0.0), auto_smooth_deg=45.0)
    cubes_obj["allow_loose_islands"] = True
    cubes_obj.parent = root

    return root


def build_map_selector_station(collection, location=(0.0, 0.0, 0.0)):
    """
    Complete interactive Map Selector wall station:
      MapSelector_Station (root at bottom-center 0,0,0; front faces -Y)
        ├── MapSelector_Frame    (3.6m x 2.4m chunky industrial screen bezel + caption bar + pillars)
        ├── MapSelector_Screen   (separate flat UV-mapped screen plane for map preview RenderTexture)
        ├── MapSelector_BtnLeft  (integrated left button pedestal with flat front face for '<')
        └── MapSelector_BtnRight (integrated right button pedestal with flat front face for '>')
    """
    root = _create_empty_root("MapSelector_Station", collection, location=location)

    # --- MapSelector_Frame ---
    mb = MeshBuilder("MapSelector_Frame")
    scr_w, scr_h = 3.60, 2.40
    scr_z = 2.42  # Screen frame spans Z = 1.22..3.62
    rim = 0.20

    # Two heavy dark-metal vertical floor-to-frame mounting columns + feet
    for sx in (-1.45, 1.45):
        mb.add_box(size=(0.24, 0.26, 1.35), center=(sx, 0.06, 0.675), mat="Mat_DarkMetal", bevel=0.025, segments=2)
        mb.add_box(size=(0.38, 0.40, 0.10), center=(sx, 0.06, 0.05), mat="Mat_DarkMetal", bevel=0.02, segments=2)

    # Main rear dark-metal housing chassis behind screen
    mb.add_box(size=(scr_w, 0.22, scr_h), center=(0.0, 0.08, scr_z), mat="Mat_DarkMetal", bevel=0.04, segments=2)

    # Chunky yellow outer bezel rails framing the preview screen
    mb.add_box(size=(scr_w + 0.06, 0.20, rim), center=(0.0, -0.06, scr_z + scr_h * 0.5 - rim * 0.42), mat="Mat_FactoryYellow", bevel=0.032, segments=2)
    mb.add_box(size=(scr_w + 0.06, 0.20, rim), center=(0.0, -0.06, scr_z - scr_h * 0.5 + rim * 0.42), mat="Mat_FactoryYellow", bevel=0.032, segments=2)
    mb.add_box(size=(rim, 0.20, scr_h - rim * 1.2), center=(-scr_w * 0.5 + rim * 0.42, -0.06, scr_z), mat="Mat_FactoryYellow", bevel=0.032, segments=2)
    mb.add_box(size=(rim, 0.20, scr_h - rim * 1.2), center=(scr_w * 0.5 - rim * 0.42, -0.06, scr_z), mat="Mat_FactoryYellow", bevel=0.032, segments=2)

    # 4 corner industrial bolts on bezel
    for sx in (-scr_w * 0.5 + 0.10, scr_w * 0.5 - 0.10):
        for sz in (scr_z - scr_h * 0.5 + 0.10, scr_z + scr_h * 0.5 - 0.10):
            mb.add_cylinder(radius=0.040, depth=0.06, segments=6, center=(sx, -0.155, sz), rot=(math.pi * 0.5, 0.0, 0.0), mat="Mat_DarkMetal", bevel=0.008, bevel_segments=1)

    # Top glowing status accent strip + housing
    mb.add_box(size=(1.40, 0.18, 0.14), center=(0.0, 0.0, scr_z + scr_h * 0.5 + 0.08), mat="Mat_DarkMetal", bevel=0.025, segments=2)
    mb.add_box(size=(1.10, 0.08, 0.07), center=(0.0, -0.07, scr_z + scr_h * 0.5 + 0.08), mat="Mat_GlowWarm", bevel=0.015, segments=1)

    # Integrated lower caption/title plaque bar (Z = 0.72..1.16) ready for map name text
    mb.add_box(size=(3.24, 0.20, 0.46), center=(0.0, 0.0, 0.94), mat="Mat_IndustrialBlue", bevel=0.030, segments=2)
    mb.add_box(size=(3.02, 0.04, 0.32), center=(0.0, -0.095, 0.94), mat="Mat_WarmWall", bevel=0.010, segments=1)

    # Side conduit bridges connecting main frame cleanly to the left & right button pedestals
    for sx in (-1.92, 1.92):
        mb.add_box(size=(0.88, 0.14, 0.14), center=(sx, 0.0, 0.42), mat="Mat_DarkMetal", bevel=0.02, segments=2)

    frame_obj = mb.finalize(collection, location=(0.0, 0.0, 0.0))
    frame_obj.parent = root

    # --- MapSelector_Screen (separate clean flat plane for Unity map preview RenderTexture) ---
    mb_scr = MeshBuilder("MapSelector_Screen")
    mb_scr.add_box(
        size=(scr_w - rim * 1.9, 0.04, scr_h - rim * 1.9),
        center=(0.0, -0.045, scr_z),
        mat="Mat_ScreenDark",
        bevel=0.006,
        segments=1,
    )
    scr_obj = mb_scr.finalize(collection, location=(0.0, 0.0, 0.0))
    scr_obj.parent = root

    # --- Integrated Side Button Pedestals (MapSelector_BtnLeft & MapSelector_BtnRight) ---
    for btn_name, bx in (("MapSelector_BtnLeft", -2.36), ("MapSelector_BtnRight", 2.36)):
        mb_btn = MeshBuilder(btn_name)
        # Heavy dark-metal pedestal base + chunky yellow column
        mb_btn.add_box(size=(0.76, 0.68, 0.12), center=(0.0, 0.0, 0.06), mat="Mat_DarkMetal", bevel=0.025, segments=2)
        mb_btn.add_box(size=(0.56, 0.48, 1.05), center=(0.0, 0.0, 0.60), mat="Mat_FactoryYellow", bevel=0.035, segments=2)
        # Upper dark-metal button housing hood (Z = 1.08..1.84)
        mb_btn.add_box(size=(0.72, 0.56, 0.76), center=(0.0, -0.02, 1.46), mat="Mat_DarkMetal", bevel=0.035, segments=2)
        # Salient chunky bevelled clickable button pad with CLEAN FLAT front face (-Y) for '<' / '>'
        mb_btn.add_box(size=(0.54, 0.16, 0.54), center=(0.0, -0.34, 1.46), mat="Mat_CoralAccent", bevel=0.035, segments=2)
        mb_btn.add_box(size=(0.44, 0.03, 0.44), center=(0.0, -0.415, 1.46), mat="Mat_WarmWall", bevel=0.008, segments=1)

        btn_obj = mb_btn.finalize(collection, location=(bx, -0.18, 0.0))
        btn_obj.parent = root

    return root


def build_vestiario_station(collection, location=(0.0, 0.0, 0.0)):
    """
    Complete industrial changing-room station:
      Vestiario_Station (root at bottom-center 0,0,0; front faces -Y)
        ├── Vestiario_Locker_1 / 2 / 3 (3 detailed industrial lockers side-by-side)
        ├── Vestiario_Sign_Frame       (overhead wall sign frame for 'VESTIÁRIO')
        ├── Vestiario_FloorZone        (marked rectangular floor zone in front)
        └── Anchor_VestiarioTrigger    (Empty centered on floor zone for Unity trigger)
    """
    from .factory_props import build_locker_industrial

    root = _create_empty_root("Vestiario_Station", collection, location=location)

    # 3 detailed industrial lockers side-by-side facing -Y
    for idx, lx in enumerate((-0.86, 0.0, 0.86)):
        locker = build_locker_industrial(collection, location=(lx, 0.0, 0.0))
        locker.name = f"Vestiario_Locker_{idx + 1}"
        locker.parent = root

    # Overhead "VESTIÁRIO" wall sign frame centered above the 3 lockers (Z = 2.74)
    mb_sign = MeshBuilder("Vestiario_Sign_Frame")
    sw, sh, sd = 2.66, 0.70, 0.18
    rim = 0.095
    mb_sign.add_box(size=(sw, sd * 0.65, sh), center=(0.0, 0.04, 0.0), mat="Mat_DarkMetal", bevel=0.03, segments=2)
    mb_sign.add_box(size=(sw + 0.04, sd * 0.65, rim), center=(0.0, -0.04, sh * 0.5 - rim * 0.45), mat="Mat_FactoryYellow", bevel=0.025, segments=2)
    mb_sign.add_box(size=(sw + 0.04, sd * 0.65, rim), center=(0.0, -0.04, -sh * 0.5 + rim * 0.45), mat="Mat_FactoryYellow", bevel=0.025, segments=2)
    mb_sign.add_box(size=(rim, sd * 0.65, sh - rim * 1.4), center=(-sw * 0.5 + rim * 0.45, -0.04, 0.0), mat="Mat_FactoryYellow", bevel=0.025, segments=2)
    mb_sign.add_box(size=(rim, sd * 0.65, sh - rim * 1.4), center=(sw * 0.5 - rim * 0.45, -0.04, 0.0), mat="Mat_FactoryYellow", bevel=0.025, segments=2)
    # Clean flat sign face ready for Unity TextMeshPro "VESTIÁRIO"
    mb_sign.add_box(size=(sw - rim * 1.85, 0.04, sh - rim * 1.85), center=(0.0, -0.045, 0.0), mat="Mat_IndustrialBlue", bevel=0.008, segments=1)
    # Two vertical mounting brackets connecting sign cleanly down to locker top
    for sx in (-0.86, 0.86):
        mb_sign.add_box(size=(0.12, 0.10, 0.28), center=(sx, 0.04, -sh * 0.5 - 0.12), mat="Mat_DarkMetal", bevel=0.016, segments=2)

    sign_obj = mb_sign.finalize(collection, location=(0.0, 0.18, 2.72))
    sign_obj.parent = root

    # Marked rectangular floor mat/trigger zone in front of lockers (Y = -1.35)
    mb_zone = MeshBuilder("Vestiario_FloorZone")
    zw, zd = 3.00, 1.75
    mb_zone.add_box(size=(zw, zd, 0.030), center=(0.0, 0.0, 0.015), mat="Mat_FactoryYellow", bevel=0.014, segments=2)
    mb_zone.add_box(size=(zw - 0.30, zd - 0.30, 0.032), center=(0.0, 0.0, 0.024), mat="Mat_CoralAccent", bevel=0.012, segments=2)
    mb_zone.add_box(size=(zw - 0.54, zd - 0.54, 0.028), center=(0.0, 0.0, 0.032), mat="Mat_IndustrialBlue", bevel=0.010, segments=2)

    zone_obj = mb_zone.finalize(collection, location=(0.0, -1.35, 0.0))
    zone_obj.parent = root

    # Trigger Empty centered on the floor zone for Unity customization interaction
    anchor = _create_empty_root("Anchor_VestiarioTrigger", collection, location=(0.0, -1.35, 0.0))
    anchor.empty_display_size = 0.45
    anchor.parent = root

    return root


def build_all(collection, row_y=12.0, spacing_x=5.0):
    """Build all Gameplay_Interactive assets arranged cleanly along a showcase row."""
    specs = [
        (build_trampoline_round, 0.0, 5.0),
        (build_conveyor_straight_2m, 0.0, 5.0),
        (build_conveyor_curve_90, 0.0, 5.0),
        (build_conveyor_tunnel, 0.0, 5.0),
        (build_button_start_giant, 0.0, 5.0),
        (build_fan_industrial_giant, 1.5, 5.0),
        (build_claw_grabber_3prong, 2.5, 5.0),
        (build_platform_modular_2x2, 0.0, 5.0),
        (build_ramp_wide, 0.0, 5.0),
        (build_railing_yellow_2m, 0.0, 5.0),
        (build_railing_corner, 0.0, 5.0),
        (build_floor_pad_numbered, 0.0, 5.5),
        (build_map_selector_station, 0.0, 7.5),
        (build_vestiario_station, 0.0, 7.5),
        (build_start_platform_complete, 0.0, 9.5),
        (build_foam_pit_complete, 0.0, 10.5),
    ]
    assets = []
    cur_x = 0.0
    for fn, z_off, step in specs:
        obj = fn(collection, location=(cur_x, row_y, z_off))
        assets.append(obj)
        cur_x += step
    return assets
