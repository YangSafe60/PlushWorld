"""
MenuWorkshop — Warm Cozy Toy Workshop Assets for PlushWorld Menu Diorama
========================================================================
Exported individually to: Assets/Models/PlushWorldKit/MenuWorkshop/
All assets feature chunky cartoon proportions, soft bevels, Shade Auto Smooth,
consistent outward normals, zero non-manifold edges, zero floating islands,
exact Unity pivots, Scale=(1,1,1), and clean URP Principled BSDF materials.

7 Assets:
  1. Hero_Platform_Deck        (Wide warm wooden plank deck w/ riveted yellow industrial rim)
  2. Crate_Pedestal_Hazard     (Chunky wooden crate w/ X-braces & top/bottom yellow/black hazard rims)
  3. Workbench_Pallet_Table    (Chunky wooden plank table w/ X-legs & lower shelf)
  4. Toy_Chute_Machine_Yellow  (Chunky yellow toy chute machine w/ dark mouth, orange pipes & roller ramp)
  5. Bunting_Flags_String      (Curved festive string w/ 13 warm/pastel triangular pennants)
  6. Lamp_Industrial_Warm      (Blue-grey metal workshop pendant shade w/ warm glowing interior & cable)
  7. Prop_Wrench_Cartoon       (Chunky metallic cartoon wrench, grip centered at origin for Gira's hand)
"""

import math
from mathutils import Vector
from .kit_core import MeshBuilder


def _add_hazard_band(mb, length, height, depth, center, rot_z=0.0, stripe_pitch=0.22):
    """Add crisp geometric alternating yellow/black hazard stripes along a box face."""
    cx, cy, cz = center
    cos_z, sin_z = math.cos(rot_z), math.sin(rot_z)

    def to_w(lx, ly, lz):
        return (cx + lx * cos_z - ly * sin_z, cy + lx * sin_z + ly * cos_z, cz + lz)

    # Dark backing rail
    mb.add_box(size=(length, depth, height), center=center, rot=(0.0, 0.0, rot_z), mat="Mat_RubberDark", bevel=0.012, segments=1)
    num = max(3, int(length / stripe_pitch))
    step = length / num
    bar_w = step * 0.48
    for i in range(num):
        lx = -length * 0.5 + (i + 0.5) * step
        mb.add_box(
            size=(bar_w, depth + 0.014, height * 0.78),
            center=to_w(lx, 0.0, 0.0),
            rot=(0.0, math.radians(24.0), rot_z),
            mat="Mat_WorkshopMustard",
            bevel=0.006,
            segments=1,
        )


# ---------------------------------------------------------------------------
# 1. Hero_Platform_Deck (Main Menu Foreground Platform)
# ---------------------------------------------------------------------------

def build_hero_platform_deck(collection, location=(0.0, 0.0, 0.0)):
    """
    Wide warm wooden plank hero stage (4.8m W x 3.2m D x 0.34m H) framed by a
    chunky industrial yellow steel edge collar with rivets/bolts on all 4 sides.
    Pivot: bottom-center (0, 0, 0).
    """
    mb = MeshBuilder("Hero_Platform_Deck")
    w, d, h = 4.80, 3.20, 0.34

    # Heavy dark-metal under-chassis base pad (connects all planks & frame rails)
    mb.add_box(size=(w - 0.14, d - 0.14, 0.24), center=(0.0, 0.0, 0.12), mat="Mat_DarkMetal", bevel=0.025, segments=1)

    # 8 chunky beveled warm wooden deck planks running along X (top surface at Z = 0.34m)
    num_planks = 8
    plank_d = (d - 0.36) / num_planks
    wood_mats = ("Mat_WorkshopWoodWarm", "Mat_WorkshopWoodLight", "Mat_WorkshopWoodWarm", "Mat_WorkshopWoodDark")
    for i in range(num_planks):
        py = -(d - 0.36) * 0.5 + (i + 0.5) * plank_d
        mb.add_box(
            size=(w - 0.34, plank_d - 0.022, 0.12),
            center=(0.0, py, h - 0.06),
            mat=wood_mats[i % len(wood_mats)],
            bevel=0.018,
            segments=2,
        )

    # Chunky industrial yellow outer steel frame rails on all 4 sides (with slight inset height difference on X vs Y so zero coplanar edges!)
    rim_t = 0.20
    for sy in (-d * 0.5 + rim_t * 0.5, d * 0.5 - rim_t * 0.5):
        mb.add_box(size=(w, rim_t, h + 0.02), center=(0.0, sy, (h + 0.02) * 0.5), mat="Mat_WorkshopMustard", bevel=0.032, segments=2)
        # Decorative dark industrial rivets along front & back edges
        for rx in (-2.0, -1.2, -0.4, 0.4, 1.2, 2.0):
            mb.add_cylinder(
                radius=0.036,
                depth=0.05,
                segments=8,
                center=(rx, sy + (rim_t * 0.5 if sy > 0 else -rim_t * 0.5), h * 0.52),
                rot=(math.pi * 0.5, 0.0, 0.0),
                mat="Mat_DarkMetal",
                bevel=0.008,
                bevel_segments=1,
            )

    for sx in (-w * 0.5 + rim_t * 0.5, w * 0.5 - rim_t * 0.5):
        mb.add_box(size=(rim_t, d - rim_t * 1.4, h), center=(sx, 0.0, h * 0.5), mat="Mat_WorkshopMustard", bevel=0.030, segments=2)
        for ry in (-1.0, 0.0, 1.0):
            mb.add_cylinder(
                radius=0.036,
                depth=0.05,
                segments=8,
                center=(sx + (rim_t * 0.5 if sx > 0 else -rim_t * 0.5), ry, h * 0.52),
                rot=(0.0, math.pi * 0.5, 0.0),
                mat="Mat_DarkMetal",
                bevel=0.008,
                bevel_segments=1,
            )

    # 4 corner dark-metal bumper brackets
    for sx in (-1, 1):
        for sy in (-1, 1):
            mb.add_box(
                size=(0.28, 0.28, h + 0.04),
                center=(sx * (w * 0.5 - 0.11), sy * (d * 0.5 - 0.11), (h + 0.04) * 0.5),
                mat="Mat_DarkMetal",
                bevel=0.03,
                segments=2,
            )

    return mb.finalize(collection, location=location)


# ---------------------------------------------------------------------------
# 2. Crate_Pedestal_Hazard (Characters & Options Showcase Crate)
# ---------------------------------------------------------------------------

def build_crate_pedestal_hazard(collection, location=(0.0, 0.0, 0.0)):
    """
    Sturdy chunky wooden pedestal crate (1.60m x 1.60m x 1.06m) with recessed
    side panels, diagonal X wooden braces, and yellow/black hazard stripe collars
    along the top and bottom rims. Pivot: bottom-center (0, 0, 0). Top at Z=1.06m.
    """
    mb = MeshBuilder("Crate_Pedestal_Hazard")
    w = 1.60
    h = 1.06

    # Recessed core wooden crate box
    mb.add_box(size=(w - 0.14, w - 0.14, h - 0.12), center=(0.0, 0.0, h * 0.5), mat="Mat_WorkshopWoodWarm", bevel=0.025, segments=2)

    # Top walkable wooden deck planks (top surface flush at Z = 1.06m)
    for i in range(4):
        py = -0.54 + i * 0.36
        mb.add_box(
            size=(1.42, 0.33, 0.08),
            center=(0.0, py, h - 0.04),
            mat="Mat_WorkshopWoodLight" if i % 2 == 0 else "Mat_WorkshopWoodWarm",
            bevel=0.014,
            segments=2,
        )

    # 4 chunky wooden corner posts
    for sx in (-1, 1):
        for sy in (-1, 1):
            mb.add_box(
                size=(0.20, 0.20, h - 0.04),
                center=(sx * (w * 0.5 - 0.09), sy * (w * 0.5 - 0.09), h * 0.5),
                mat="Mat_WorkshopWoodDark",
                bevel=0.028,
                segments=2,
            )

    # Diagonal wooden X-braces on all 4 vertical sides
    diag_len = 1.16
    for rot_z in (0.0, math.pi * 0.5, math.pi, -math.pi * 0.5):
        cz = h * 0.5
        offset_d = w * 0.5 - 0.06
        cx = math.sin(rot_z) * offset_d
        cy = -math.cos(rot_z) * offset_d
        mb.add_box(size=(diag_len, 0.09, 0.13), center=(cx, cy, cz), rot=(0.0, math.radians(34), rot_z), mat="Mat_WorkshopWoodLight", bevel=0.018, segments=1)
        mb.add_box(size=(diag_len, 0.075, 0.13), center=(cx, cy, cz), rot=(0.0, math.radians(-34), rot_z), mat="Mat_WorkshopWoodLight", bevel=0.018, segments=1)

    # Top & Bottom Yellow/Black Diagonal Hazard Rim Collars on all 4 sides!
    for hz in (0.09, h - 0.09):
        for rot_z in (0.0, math.pi * 0.5, math.pi, -math.pi * 0.5):
            off = w * 0.5 - 0.03
            cx = math.sin(rot_z) * off
            cy = -math.cos(rot_z) * off
            _add_hazard_band(mb, length=w - 0.14, height=0.14, depth=0.09, center=(cx, cy, hz), rot_z=rot_z, stripe_pitch=0.20)

    return mb.finalize(collection, location=location)


# ---------------------------------------------------------------------------
# 3. Workbench_Pallet_Table (Mode Select Foreground Wooden Table)
# ---------------------------------------------------------------------------

def build_workbench_pallet_table(collection, location=(0.0, 0.0, 0.0)):
    """
    Chunky workshop wooden plank workbench/pallet table (2.4m W x 1.35m D x 0.86m H)
    with thick plank top, sturdy X-braced wooden legs, and lower storage plank shelf.
    Pivot: bottom-center (0, 0, 0). Top at Z=0.86m.
    """
    mb = MeshBuilder("Workbench_Pallet_Table")
    w, d, h = 2.40, 1.35, 0.86

    # Under-apron frame tying tabletop to all 4 legs
    mb.add_box(size=(w - 0.24, d - 0.22, 0.12), center=(0.0, 0.0, h - 0.14), mat="Mat_WorkshopWoodDark", bevel=0.02, segments=1)

    # 5 thick beveled wooden tabletop planks (top at Z = 0.86m)
    num_planks = 5
    plank_d = d / num_planks
    for i in range(num_planks):
        py = -d * 0.5 + (i + 0.5) * plank_d
        mb.add_box(
            size=(w, plank_d - 0.022, 0.10),
            center=(0.0, py, h - 0.05),
            mat="Mat_WorkshopWoodLight" if i % 2 == 0 else "Mat_WorkshopWoodWarm",
            bevel=0.018,
            segments=2,
        )

    # 4 chunky wooden corner legs + sturdy X-braces on left & right ends
    leg_x = w * 0.5 - 0.18
    leg_y = d * 0.5 - 0.16
    for sx in (-leg_x, leg_x):
        for sy in (-leg_y, leg_y):
            mb.add_box(size=(0.14, 0.14, h - 0.10), center=(sx, sy, (h - 0.10) * 0.5), mat="Mat_WorkshopWoodDark", bevel=0.022, segments=2)
        # Side X-braces between front & back legs
        mb.add_box(size=(0.09, 1.15, 0.10), center=(sx, 0.0, 0.42), rot=(math.radians(34), 0.0, 0.0), mat="Mat_WorkshopWoodWarm", bevel=0.015, segments=1)
        mb.add_box(size=(0.075, 1.15, 0.10), center=(sx, 0.0, 0.42), rot=(math.radians(-34), 0.0, 0.0), mat="Mat_WorkshopWoodWarm", bevel=0.015, segments=1)

    # Lower slatted pallet storage shelf (Z = 0.22m)
    mb.add_box(size=(w - 0.28, 0.12, 0.08), center=(0.0, -leg_y, 0.20), mat="Mat_WorkshopWoodDark", bevel=0.015, segments=1)
    mb.add_box(size=(w - 0.28, 0.12, 0.08), center=(0.0, leg_y, 0.20), mat="Mat_WorkshopWoodDark", bevel=0.015, segments=1)
    for i in range(4):
        py = -0.39 + i * 0.26
        mb.add_box(size=(w - 0.34, 0.22, 0.06), center=(0.0, py, 0.25), mat="Mat_WorkshopWoodWarm", bevel=0.012, segments=1)

    return mb.finalize(collection, location=location)


# ---------------------------------------------------------------------------
# 4. Toy_Chute_Machine_Yellow (Mode Select Back-Left Industrial Toy Machine)
# ---------------------------------------------------------------------------

def build_toy_chute_machine_yellow(collection, location=(0.0, 0.0, 0.0)):
    """
    Chunky cute yellow industrial workshop toy chute machine (2.4m W x 2.2m D x 2.8m H)
    with dark recessed front exit mouth, header plate, thick orange top/side intake
    pipes, pressure dial, and short front roller chute bed. Pivot: (0,0,0), faces -Y.
    """
    mb = MeshBuilder("Toy_Chute_Machine_Yellow")

    # Heavy dark-metal base skirt
    mb.add_box(size=(2.36, 1.88, 0.26), center=(0.0, 0.10, 0.13), mat="Mat_DarkMetal", bevel=0.035, segments=2)

    # Main chunky yellow machine housing (left/right walls + top hood + solid back, creating recessed dark chute mouth in front!)
    mb.add_box(size=(2.24, 1.72, 2.38), center=(0.0, 0.14, 1.40), mat="Mat_WorkshopMustard", bevel=0.08, segments=3)
    # Recessed dark chute opening portal on front (-Y)
    mb.add_box(size=(1.36, 0.22, 1.24), center=(0.0, -0.72, 0.96), mat="Mat_DarkMetal", bevel=0.04, segments=2)
    mb.add_box(size=(1.12, 0.18, 1.02), center=(0.0, -0.76, 0.94), mat="Mat_RubberDark", bevel=0.025, segments=1)
    # Hazard accent strip right above chute mouth
    _add_hazard_band(mb, length=1.34, height=0.14, depth=0.10, center=(0.0, -0.78, 1.66), rot_z=0.0, stripe_pitch=0.22)

    # Cute top sign header plaque above the chute
    mb.add_box(size=(1.42, 0.14, 0.44), center=(0.0, -0.76, 2.16), mat="Mat_WorkshopTeal", bevel=0.035, segments=2)
    mb.add_box(size=(1.22, 0.08, 0.30), center=(0.0, -0.82, 2.16), mat="Mat_SignFaceCream", bevel=0.02, segments=1)

    # Industrial status gauge dial + warning beacon light on top
    mb.add_cylinder(radius=0.18, depth=0.12, segments=18, center=(0.76, -0.74, 2.02), rot=(math.pi * 0.5, 0.0, 0.0), mat="Mat_DarkMetal", bevel=0.02, bevel_segments=1)
    mb.add_cylinder(radius=0.13, depth=0.14, segments=18, center=(0.76, -0.75, 2.02), rot=(math.pi * 0.5, 0.0, 0.0), mat="Mat_SignFaceCream", bevel=0.012, bevel_segments=1)
    mb.add_cylinder(radius=0.16, depth=0.14, segments=16, center=(-0.72, -0.20, 2.64), mat="Mat_DarkMetal", bevel=0.02, bevel_segments=1)
    mb.add_sphere(radius=0.13, u_segments=14, v_segments=10, center=(-0.72, -0.20, 2.78), mat="Mat_GlowWarm")

    # Thick chunky ORANGE intake pipe rising out of the top + flanged elbow curving to the left (-X)!
    mb.add_cylinder(radius=0.34, depth=0.18, segments=20, center=(0.15, 0.18, 2.64), mat="Mat_DarkMetal", bevel=0.025, bevel_segments=2)
    mb.add_cylinder(radius=0.26, depth=0.95, segments=20, center=(0.15, 0.18, 3.12), mat="Mat_WorkshopOrange", bevel=0.025, bevel_segments=2)
    mb.add_torus(major_radius=0.45, minor_radius=0.26, major_segments=16, minor_segments=14, arc_angle=math.pi * 0.5, start_angle=0.0, center=(-0.30, 0.18, 3.56), rot=(math.pi * 0.5, 0.0, 0.0), mat="Mat_WorkshopOrange", cap_ends=True)
    mb.add_cylinder(radius=0.34, depth=0.14, segments=20, center=(-0.32, 0.18, 4.01), rot=(0.0, math.pi * 0.5, 0.0), mat="Mat_DarkMetal", bevel=0.02, bevel_segments=1)
    # Side orange intake feeder pipe on left (-X)
    mb.add_cylinder(radius=0.22, depth=0.72, segments=18, center=(-1.36, 0.15, 1.55), rot=(0.0, math.pi * 0.5, 0.0), mat="Mat_WorkshopOrange", bevel=0.02, bevel_segments=1)
    mb.add_cylinder(radius=0.28, depth=0.12, segments=18, center=(-1.12, 0.15, 1.55), rot=(0.0, math.pi * 0.5, 0.0), mat="Mat_DarkMetal", bevel=0.018, bevel_segments=1)

    # Short front exit roller conveyor bed sticking out along -Y (Y = -0.72..-1.76, Z = 0.52m)
    mb.add_box(size=(1.34, 1.12, 0.18), center=(0.0, -1.20, 0.44), mat="Mat_DarkMetal", bevel=0.025, segments=1)
    for sx in (-0.64, 0.64):
        mb.add_box(size=(0.12, 1.16, 0.24), center=(sx, -1.20, 0.52), mat="Mat_WorkshopMustard", bevel=0.022, segments=2)
        mb.add_box(size=(0.12, 0.12, 0.42), center=(sx, -1.64, 0.21), mat="Mat_DarkMetal", bevel=0.018, segments=1)
    for i in range(5):
        ry = -0.84 - i * 0.21
        mb.add_cylinder(radius=0.055, depth=1.18, segments=12, center=(0.0, ry, 0.54), rot=(0.0, math.pi * 0.5, 0.0), mat="Mat_WrenchMetal", bevel=0.01, bevel_segments=1)

    return mb.finalize(collection, location=location)


# ---------------------------------------------------------------------------
# 5. Bunting_Flags_String (Festive Workshop Pennant Garland)
# ---------------------------------------------------------------------------

def build_bunting_flags_string(collection, location=(0.0, 0.0, 0.0)):
    """
    7.0m gently sagging curved rope garland with 13 chunky triangular bunting
    flags in warm/pastel workshop colors (red, yellow, blue, green, cream).
    Pivot: center top (0, 0, 0).
    """
    mb = MeshBuilder("Bunting_Flags_String")
    span = 7.0
    sag = 0.85
    segs = 26
    flag_mats = ("Mat_FlagRed", "Mat_FlagYellow", "Mat_FlagBlue", "Mat_FlagGreen", "Mat_FlagCream")

    pts = []
    for i in range(segs + 1):
        t = i / segs
        x = -span * 0.5 + t * span
        z = -sag * (1.0 - (2.0 * t - 1.0) ** 2)
        pts.append(Vector((x, 0.0, z)))

    # Continuous sagging rope
    for i in range(segs):
        pa, pb = pts[i], pts[i + 1]
        mid = (pa + pb) * 0.5
        diff = pb - pa
        ang_y = -math.atan2(diff.z, diff.x)
        mb.add_box(size=(diff.length + 0.03, 0.032, 0.032), center=mid, rot=(0.0, ang_y, 0.0), mat="Mat_WorkshopWoodDark", bevel=0.008, segments=1)

    # 13 chunky beveled triangular pennants attached snugly to the rope!
    tri_pts = [(-0.19, 0.01), (0.19, 0.01), (0.0, -0.44)]
    for idx, i in enumerate(range(1, segs, 2)):
        p = pts[i]
        # Tangent slope along string so each pennant aligns naturally with the curve
        prev_p = pts[max(0, i - 1)]
        next_p = pts[min(segs, i + 1)]
        slope_y = -math.atan2(next_p.z - prev_p.z, next_p.x - prev_p.x)
        mb.add_extruded_profile(
            tri_pts,
            depth=0.028,
            center=(p.x, 0.0, p.z),
            rot=(0.0, slope_y, 0.0),
            mat=flag_mats[idx % len(flag_mats)],
            bevel=0.007,
            bevel_segments=1,
            axis="Y",
        )

    return mb.finalize(collection, location=location)


# ---------------------------------------------------------------------------
# 6. Lamp_Industrial_Warm (Warm Workshop Pendant Lamp)
# ---------------------------------------------------------------------------

def build_lamp_industrial_warm(collection, location=(0.0, 0.0, 0.0)):
    """
    Cozy blue-grey metallic industrial workshop pendant lamp with ceiling mount,
    hanging cable rod, chunky dome shade, and warm glowing cream/yellow interior
    reflector & bulb. Pivot: top ceiling mount (0, 0, 0), hangs down to Z = -1.65m.
    """
    mb = MeshBuilder("Lamp_Industrial_Warm")

    # Ceiling mount canopy + vertical cable rod
    mb.add_cylinder(radius=0.14, depth=0.08, segments=18, center=(0.0, 0.0, -0.04), mat="Mat_DarkMetal", bevel=0.018, bevel_segments=2)
    mb.add_cylinder(radius=0.025, depth=1.18, segments=12, center=(0.0, 0.0, -0.62), mat="Mat_RubberDark", bevel=0.005, bevel_segments=1)

    # Upper socket housing + mustard accent ring
    mb.add_cylinder(radius=0.14, radius2=0.10, depth=0.22, segments=20, center=(0.0, 0.0, -1.24), mat="Mat_WorkshopLampBlue", bevel=0.022, bevel_segments=2)
    mb.add_torus(major_radius=0.14, minor_radius=0.024, major_segments=20, minor_segments=8, center=(0.0, 0.0, -1.32), mat="Mat_WorkshopMustard")

    # Chunky flared blue-grey metallic workshop shade
    mb.add_cylinder(radius=0.52, radius2=0.16, depth=0.34, segments=28, center=(0.0, 0.0, -1.48), mat="Mat_WorkshopLampBlue", bevel=0.024, bevel_segments=2)
    mb.add_torus(major_radius=0.51, minor_radius=0.032, major_segments=28, minor_segments=10, center=(0.0, 0.0, -1.64), mat="Mat_WorkshopLampBlue")

    # Warm emissive glowing interior reflector disc + bright cartoon bulb dome!
    mb.add_cylinder(radius=0.46, depth=0.06, segments=24, center=(0.0, 0.0, -1.61), mat="Mat_GlowWarm", bevel=0.015, bevel_segments=1)
    mb.add_sphere(radius=0.16, u_segments=18, v_segments=12, center=(0.0, 0.0, -1.65), scale=(1.0, 1.0, 0.85), mat="Mat_GlowWarm")

    return mb.finalize(collection, location=location)


# ---------------------------------------------------------------------------
# 7. Prop_Wrench_Cartoon (Chunky Metallic Wrench for Gira's Hand in Options)
# ---------------------------------------------------------------------------

def build_prop_wrench_cartoon(collection, location=(0.0, 0.0, 0.0)):
    """
    Cute chunky cartoon open-end workshop wrench (~0.54m long along +Y, grip
    centered cleanly at origin (0,0,0) so Gira's hand bone can hold it easily).
    """
    mb = MeshBuilder("Prop_Wrench_Cartoon")

    # Chunky rounded metallic handle shaft (centered at origin (0,0,0) along Y)
    mb.add_box(size=(0.078, 0.36, 0.044), center=(0.0, 0.0, 0.0), mat="Mat_WrenchMetal", bevel=0.016, segments=2)
    # Recessed dark-metal grip groove detail on both faces
    mb.add_box(size=(0.034, 0.22, 0.050), center=(0.0, 0.0, 0.0), mat="Mat_DarkMetal", bevel=0.008, segments=1)

    # Large chunky U-shaped open-end jaw at top (+Y = +0.23)
    jaw_pts = [
        (-0.055, -0.06),
        (0.055, -0.06),
        (0.115, 0.01),
        (0.110, 0.11),
        (0.055, 0.125),
        (0.045, 0.038),
        (-0.045, 0.038),
        (-0.055, 0.125),
        (-0.110, 0.11),
        (-0.115, 0.01),
    ]
    mb.add_extruded_profile(jaw_pts, depth=0.052, center=(0.0, 0.21, 0.0), rot=(0.0, 0.0, math.radians(-14)), mat="Mat_WrenchMetal", bevel=0.012, bevel_segments=2, axis="Z")

    # Smaller box-end ring head at bottom (-Y = -0.21)
    mb.add_hollow_cylinder(outer_radius=0.078, inner_radius=0.036, depth=0.048, segments=18, center=(0.0, -0.21, 0.0), mat="Mat_WrenchMetal", bevel=0.012, bevel_segments=2)

    return mb.finalize(collection, location=location)


# ---------------------------------------------------------------------------
# Category Builder
# ---------------------------------------------------------------------------

def build_all(collection, row_y=102.0, spacing_x=6.0):
    """Build all 7 MenuWorkshop modular assets arranged cleanly along a showcase row."""
    builders = [
        build_hero_platform_deck,
        build_crate_pedestal_hazard,
        build_workbench_pallet_table,
        build_toy_chute_machine_yellow,
        build_bunting_flags_string,
        build_lamp_industrial_warm,
        build_prop_wrench_cartoon,
    ]
    assets = []
    for idx, fn in enumerate(builders):
        z = 2.0 if fn in (build_bunting_flags_string, build_lamp_industrial_warm) else 0.0
        assets.append(fn(collection, location=(idx * spacing_x, row_y, z)))
    return assets
