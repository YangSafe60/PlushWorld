"""
ClawMachine — Modular assets for "A Máquina de Garra" (Map_TheClawMachine).
All assets feature chunky cartoon proportions, soft bevels, Shade Auto Smooth,
consistent outward normals, exact Unity pivots, Scale=(1,1,1), and clean URP
Principled BSDF materials.

Assets generated (exported to Assets/Models/PlushWorldKit/ClawMachine/):
  1. ClawMachine_Frame_And_Glass
       - ClawMachine_Floor        (20m x 18m pastel checkerboard w/ real SE cutout)
       - Prize_Drop_Chute         (4m deep dark well + metallic rim + yellow neon + hazard stripes + Anchor_PrizeDropKillZone)
       - ClawMachine_Frame_Main   (North/West/East yellow & blue chunky frame, rails, sconces, plinth)
       - ClawMachine_Glass        (Separate semi-transparent panoramic glass panes)
       - ClawMachine_SouthWall    (South yellow & blue chunky frame for cutaway preview toggle)
       - ClawMachine_SouthGlass   (South panoramic glass panes)
  2. Claw_Gantry_XY_Giant
       - Gantry_Bridge_Y          (Double yellow beam sliding Y + festoon cables + rack)
         └── Gantry_Trolley_X     (Geared carriage sliding X + winch collar)
               ├── Claw_Cable     (Vertical cable, pivot at TOP for Y-stretch in Unity)
               └── Claw_Head_Giant (Heavy head + hazard band + red laser lens + Anchor_ClawLaserOrigin)
                     ├── Claw_Prong_1 (Curved prong, pivot on upper hinge)
                     ├── Claw_Prong_2
                     └── Claw_Prong_3
  3. Coin_Platform_Raised         (2.24m golden coin platform on 4 short metallic legs)
  4. Sign_PrizeDrop_Neon          (Dark rounded frame w/ cyan & purple neon border)
  5. Sign_ClawHeader              (2-tier cream & yellow rounded header plaque)
  6. Arcade_Cabinet_Simple        (Visual-only exterior retro arcade cabinet)
  7. Arcade_PrizeCounter          (Visual-only curved prize counter w/ pink neon, stools & shelf)
  8. Neon_Sign_Wall               (Visual-only glowing pink & cyan arcade wall neon)
"""

import math
import bpy
from mathutils import Vector
from .kit_core import MeshBuilder


# Shared arena constants (exact 20m X x 18m Y x 9m Z interior)
ARENA_W = 20.0
ARENA_D = 18.0
ARENA_H = 9.0

TILE_COLS = 14
TILE_ROWS = 12
TILE_W = ARENA_W / TILE_COLS   # 1.4286m
TILE_D = ARENA_D / TILE_ROWS   # 1.5000m

# Real open cutout hole in Southeast corner aligned to exact tile boundaries:
# ix in {10, 11, 12} -> X in [4.2857, 8.5714] (width = 4.286m)
# iy in {1, 2}       -> Y in [-7.50, -4.50]   (depth = 3.00m)
HOLE_IX = (10, 11, 12)
HOLE_IY = (1, 2)
HOLE_X0 = -ARENA_W * 0.5 + HOLE_IX[0] * TILE_W
HOLE_X1 = -ARENA_W * 0.5 + (HOLE_IX[-1] + 1) * TILE_W
HOLE_Y0 = -ARENA_D * 0.5 + HOLE_IY[0] * TILE_D
HOLE_Y1 = -ARENA_D * 0.5 + (HOLE_IY[-1] + 1) * TILE_D
HOLE_CX = (HOLE_X0 + HOLE_X1) * 0.5
HOLE_CY = (HOLE_Y0 + HOLE_Y1) * 0.5
HOLE_W = HOLE_X1 - HOLE_X0
HOLE_D = HOLE_Y1 - HOLE_Y0


def _create_empty(name, collection, location=(0.0, 0.0, 0.0), parent=None, display_size=0.4):
    empty = bpy.data.objects.new(name, None)
    empty.empty_display_type = "ARROWS"
    empty.empty_display_size = display_size
    empty.location = location
    collection.objects.link(empty)
    if parent is not None:
        empty.parent = parent
    return empty


def _add_hazard_stripe_strip(mb, length, width, thickness, center, rot_z=0.0, stripe_pitch=0.34):
    """Build a crisp geometric yellow/black diagonal hazard strip (zero texture dependency)."""
    cx, cy, cz = center
    cos_z, sin_z = math.cos(rot_z), math.sin(rot_z)

    def to_world(lx, ly, lz):
        return (cx + lx * cos_z - ly * sin_z, cy + lx * sin_z + ly * cos_z, cz + lz)

    # Dark base backing tray
    mb.add_box(
        size=(length, width, thickness),
        center=center,
        rot=(0.0, 0.0, rot_z),
        mat="Mat_RubberDark",
        bevel=min(0.012, thickness * 0.3),
        segments=1,
    )
    # Diagonal yellow bars embedded on top face
    num = max(2, int(length / stripe_pitch))
    step = length / num
    bar_w = step * 0.48
    bar_len = width * 0.86
    for i in range(num):
        lx = -length * 0.5 + (i + 0.5) * step
        mb.add_box(
            size=(bar_w, bar_len, thickness * 0.55),
            center=to_world(lx, 0.0, thickness * 0.36),
            rot=(0.0, 0.0, rot_z + math.radians(28.0)),
            mat="Mat_ClawYellow",
            bevel=0.006,
            segments=1,
        )


def _add_wall_sconce(mb, pos, facing_rot_z=0.0):
    """Compact industrial yellow/glowing wall lamp mounted on interior window mullions."""
    px, py, pz = pos
    cos_z, sin_z = math.cos(facing_rot_z), math.sin(facing_rot_z)

    def off(lx, ly, lz):
        return (px + lx * cos_z - ly * sin_z, py + lx * sin_z + ly * cos_z, pz + lz)

    mb.add_box(
        size=(0.24, 0.14, 0.48),
        center=off(0.0, 0.04, 0.0),
        rot=(0.0, 0.0, facing_rot_z),
        mat="Mat_DarkMetal",
        bevel=0.025,
        segments=2,
    )
    mb.add_cylinder(
        radius=0.10,
        depth=0.34,
        segments=18,
        center=off(0.0, 0.12, 0.0),
        mat="Mat_GlowWarm",
        bevel=0.025,
        bevel_segments=2,
    )
    for sz in (-0.18, 0.18):
        mb.add_cylinder(
            radius=0.125,
            depth=0.06,
            segments=18,
            center=off(0.0, 0.12, sz),
            mat="Mat_ClawYellow",
            bevel=0.014,
            bevel_segments=2,
        )


# ---------------------------------------------------------------------------
# 1. ClawMachine_Frame_And_Glass (20m x 18m x 9m)
# ---------------------------------------------------------------------------

def build_claw_machine_frame_and_glass(collection, location=(0.0, 0.0, 0.0)):
    """
    Complete Giant Claw Machine Arena Structure (20m X x 18m Y x 9m Z):
      - Pastel checkerboard floor (soft blue, pastel pink, warm cream) with a REAL
        open Southeast cutout (4.29m x 3.00m) for Prize_Drop_Chute.
      - Prize_Drop_Chute: 4m deep dark pit, thick rounded metallic collar, glowing
        yellow emissive strips, diagonal hazard bands, & Anchor_PrizeDropKillZone.
      - Chunky warm-yellow (#F2B538) + industrial-blue (#3574A8) structural frame
        with 4 panoramic windows (North/West/East + separate SouthWall for preview).
      - Separate semi-transparent ClawMachine_Glass panes.
    Pivot: floor center (0, 0, 0).
    """
    root = _create_empty("ClawMachine_Frame_And_Glass", collection, location=location, display_size=0.8)

    hw = ARENA_W * 0.5   # 10.0
    hd = ARENA_D * 0.5   # 9.0

    # --- 1A. ClawMachine_Floor (pastel checkerboard + solid subfloor WITH REAL HOLE) ---
    mb_fl = MeshBuilder("ClawMachine_Floor")

    # 4 interlocking solid subfloor slabs strictly around the SE cutout (Z = -0.42..-0.10)
    # West of hole: X in [-10.5, HOLE_X0]
    w_west = HOLE_X0 - (-hw - 0.5)
    mb_fl.add_box(
        size=(w_west, ARENA_D + 1.0, 0.32),
        center=(-hw - 0.5 + w_west * 0.5, 0.0, -0.26),
        mat="Mat_DarkMetal",
        bevel=0.02,
        segments=1,
    )
    # East of hole: X in [HOLE_X1, +10.5]
    w_east = (hw + 0.5) - HOLE_X1
    mb_fl.add_box(
        size=(w_east, ARENA_D + 1.0, 0.32),
        center=(HOLE_X1 + w_east * 0.5, 0.0, -0.26),
        mat="Mat_DarkMetal",
        bevel=0.02,
        segments=1,
    )
    # North of hole: X in [HOLE_X0 - 0.08, HOLE_X1 + 0.08], Y in [HOLE_Y1, +9.5]
    # Slightly inset in Z (0.28 vs 0.32) so overlapping slabs share zero coplanar edges!
    d_north = (hd + 0.5) - HOLE_Y1
    mb_fl.add_box(
        size=(HOLE_W + 0.16, d_north, 0.28),
        center=(HOLE_CX, HOLE_Y1 + d_north * 0.5, -0.26),
        mat="Mat_DarkMetal",
        bevel=0.02,
        segments=1,
    )
    # South of hole: X in [HOLE_X0 - 0.08, HOLE_X1 + 0.08], Y in [-9.5, HOLE_Y0]
    d_south = HOLE_Y0 - (-hd - 0.5)
    mb_fl.add_box(
        size=(HOLE_W + 0.16, d_south, 0.28),
        center=(HOLE_CX, -hd - 0.5 + d_south * 0.5, -0.26),
        mat="Mat_DarkMetal",
        bevel=0.02,
        segments=1,
    )

    # Pastel checkerboard tiles (skipping hole tiles!)
    for ix in range(TILE_COLS):
        for iy in range(TILE_ROWS):
            if ix in HOLE_IX and iy in HOLE_IY:
                continue
            tx = -hw + (ix + 0.5) * TILE_W
            ty = -hd + (iy + 0.5) * TILE_D
            if (ix + iy) % 2 == 0:
                tile_mat = "Mat_ClawTileBlue"
            elif ((ix - iy) % 4 + 4) % 4 == 1:
                tile_mat = "Mat_ClawTilePink"
            else:
                tile_mat = "Mat_ClawTileCream"

            mb_fl.add_box(
                size=(TILE_W - 0.028, TILE_D - 0.028, 0.14),
                center=(tx, ty, -0.07),
                mat=tile_mat,
                bevel=0.018,
                segments=2,
            )

    # Subtle decorative white/cream safety zone outlines on West/South floor (matching reference)
    for box_y in (-3.0, 0.2):
        for sy in (-1.15, 1.15):
            mb_fl.add_box(size=(2.6, 0.07, 0.024), center=(-6.8, box_y + sy, -0.002), mat="Mat_SignFaceCream", bevel=0.006, segments=1)
        for sx in (-1.3, 1.3):
            mb_fl.add_box(size=(0.07, 2.20, 0.020), center=(-6.8 + sx, box_y, -0.002), mat="Mat_SignFaceCream", bevel=0.005, segments=1)

    floor_obj = mb_fl.finalize(collection, location=(0.0, 0.0, 0.0))
    floor_obj.parent = root

    # --- 1B. Prize_Drop_Chute (centered at HOLE_CX, HOLE_CY, 0.0) ---
    mb_ch = MeshBuilder("Prize_Drop_Chute")
    well_depth = 4.0
    wall_t = 0.28

    # 4 deep dark-steel interior chute walls (Z = -4.05 .. +0.02)
    mb_ch.add_box(size=(HOLE_W + wall_t * 2, wall_t, well_depth + 0.10), center=(0.0, HOLE_D * 0.5 + wall_t * 0.45, -well_depth * 0.5), mat="Mat_ChuteDark", bevel=0.02, segments=1)
    mb_ch.add_box(size=(HOLE_W + wall_t * 2, wall_t, well_depth + 0.10), center=(0.0, -HOLE_D * 0.5 - wall_t * 0.45, -well_depth * 0.5), mat="Mat_ChuteDark", bevel=0.02, segments=1)
    mb_ch.add_box(size=(wall_t, HOLE_D + 0.04, well_depth + 0.10), center=(-HOLE_W * 0.5 - wall_t * 0.45, 0.0, -well_depth * 0.5), mat="Mat_ChuteDark", bevel=0.02, segments=1)
    mb_ch.add_box(size=(wall_t, HOLE_D + 0.04, well_depth + 0.10), center=(HOLE_W * 0.5 + wall_t * 0.45, 0.0, -well_depth * 0.5), mat="Mat_ChuteDark", bevel=0.02, segments=1)
    # Bottom floor slab of the pit (Z = -4.05)
    mb_ch.add_box(size=(HOLE_W + wall_t * 2, HOLE_D + wall_t * 2, 0.24), center=(0.0, 0.0, -well_depth - 0.06), mat="Mat_RubberDark", bevel=0.02, segments=1)

    # Interior horizontal structural ribs along the dark pit walls
    for rz in (-1.2, -2.5):
        for sy in (-HOLE_D * 0.5 + 0.02, HOLE_D * 0.5 - 0.02):
            mb_ch.add_box(size=(HOLE_W - 0.08, 0.10, 0.12), center=(0.0, sy, rz), mat="Mat_DarkMetal", bevel=0.018, segments=1)
        for sx in (-HOLE_W * 0.5 + 0.02, HOLE_W * 0.5 - 0.02):
            mb_ch.add_box(size=(0.10, HOLE_D - 0.08, 0.12), center=(sx, 0.0, rz), mat="Mat_DarkMetal", bevel=0.018, segments=1)

    # Yellow/Black hazard inner wall collar right below rim (Z = -0.34 .. -0.02)
    num_nx = 12
    for i in range(num_nx):
        lx = -HOLE_W * 0.5 + (i + 0.5) * (HOLE_W / num_nx)
        mat_s = "Mat_ClawYellow" if i % 2 == 0 else "Mat_RubberDark"
        for sy in (-HOLE_D * 0.5 + 0.01, HOLE_D * 0.5 - 0.01):
            mb_ch.add_box(size=(HOLE_W / num_nx - 0.01, 0.08, 0.34), center=(lx, sy, -0.18), mat=mat_s, bevel=0.01, segments=1)
    num_ny = 9
    for i in range(num_ny):
        ly = -HOLE_D * 0.5 + (i + 0.5) * (HOLE_D / num_ny)
        mat_s = "Mat_ClawYellow" if i % 2 == 0 else "Mat_RubberDark"
        for sx in (-HOLE_W * 0.5 + 0.01, HOLE_W * 0.5 - 0.01):
            mb_ch.add_box(size=(0.08, HOLE_D / num_ny - 0.01, 0.34), center=(sx, ly, -0.18), mat=mat_s, bevel=0.01, segments=1)

    # Thick chunky rounded metallic top rim/collar framing the cutout (Z = -0.02 .. +0.16)
    rim_w = 0.32
    rim_h = 0.18
    mb_ch.add_box(size=(HOLE_W + rim_w * 2, rim_w, rim_h), center=(0.0, HOLE_D * 0.5 + rim_w * 0.42, rim_h * 0.42), mat="Mat_ChuteMetal", bevel=0.045, segments=3)
    mb_ch.add_box(size=(HOLE_W + rim_w * 2, rim_w, rim_h), center=(0.0, -HOLE_D * 0.5 - rim_w * 0.42, rim_h * 0.42), mat="Mat_ChuteMetal", bevel=0.045, segments=3)
    mb_ch.add_box(size=(rim_w, HOLE_D + rim_w * 1.6, rim_h), center=(-HOLE_W * 0.5 - rim_w * 0.42, 0.0, rim_h * 0.42), mat="Mat_ChuteMetal", bevel=0.045, segments=3)
    mb_ch.add_box(size=(rim_w, HOLE_D + rim_w * 1.6, rim_h), center=(HOLE_W * 0.5 + rim_w * 0.42, 0.0, rim_h * 0.42), mat="Mat_ChuteMetal", bevel=0.045, segments=3)

    # Rounded corner collar rivets + bumper caps
    for sx in (-1, 1):
        for sy in (-1, 1):
            cx_r = sx * (HOLE_W * 0.5 + rim_w * 0.42)
            cy_r = sy * (HOLE_D * 0.5 + rim_w * 0.42)
            mb_ch.add_cylinder(radius=0.22, depth=rim_h + 0.015, segments=16, center=(cx_r, cy_r, rim_h * 0.42), mat="Mat_ChuteMetal", bevel=0.04, bevel_segments=2)
            mb_ch.add_cylinder(radius=0.045, depth=0.06, segments=8, center=(cx_r, cy_r, rim_h - 0.005), mat="Mat_DarkMetal", bevel=0.01, bevel_segments=1)

    # Glowing yellow emissive corner/edge light strips along top of metallic collar!
    strip_z = rim_h - 0.01
    for sy in (-1, 1):
        mb_ch.add_box(size=(HOLE_W * 0.68, 0.085, 0.045), center=(0.0, sy * (HOLE_D * 0.5 + rim_w * 0.42), strip_z), mat="Mat_GlowYellowStrip", bevel=0.014, segments=2)
    for sx in (-1, 1):
        mb_ch.add_box(size=(0.085, HOLE_D * 0.62, 0.045), center=(sx * (HOLE_W * 0.5 + rim_w * 0.42), 0.0, strip_z), mat="Mat_GlowYellowStrip", bevel=0.014, segments=2)

    # Flat bevelled yellow/black diagonal hazard strips on floor outside West & North rim edges!
    _add_hazard_stripe_strip(
        mb_ch,
        length=HOLE_D + 0.55,
        width=0.46,
        thickness=0.045,
        center=(-HOLE_W * 0.5 - rim_w - 0.24, 0.0, 0.015),
        rot_z=math.pi * 0.5,
    )
    _add_hazard_stripe_strip(
        mb_ch,
        length=HOLE_W + 0.55,
        width=0.46,
        thickness=0.045,
        center=(0.0, HOLE_D * 0.5 + rim_w + 0.24, 0.015),
        rot_z=0.0,
    )

    chute_obj = mb_ch.finalize(collection, location=(HOLE_CX, HOLE_CY, 0.0))
    chute_obj.parent = root

    # Empty Anchor_PrizeDropKillZone inside the pit at Z = -3.0
    _create_empty("Anchor_PrizeDropKillZone", collection, location=(0.0, 0.0, -3.0), parent=chute_obj, display_size=0.9)

    # --- 1C. ClawMachine_Frame_Main (North, West, East chunky yellow/blue frame + plinth + rails) ---
    mb_fr = MeshBuilder("ClawMachine_Frame_Main")

    wall_x = hw + 0.32   # 10.32
    wall_y = hd + 0.32   # 9.32
    sill_h = 1.15
    top_z0 = 8.10
    top_h = 1.10

    # Lower exterior base plinth skirt (Z = -1.40 .. 0.0) under North/West/East/South perimeter
    plinth_h = 1.45
    mb_fr.add_box(size=(ARENA_W + 1.40, 0.90, plinth_h), center=(0.0, wall_y, -plinth_h * 0.5 + 0.02), mat="Mat_ClawBlue", bevel=0.05, segments=2)
    mb_fr.add_box(size=(ARENA_W + 1.40, 0.90, plinth_h), center=(0.0, -wall_y, -plinth_h * 0.5 + 0.02), mat="Mat_ClawBlue", bevel=0.05, segments=2)
    mb_fr.add_box(size=(0.90, ARENA_D + 0.60, plinth_h), center=(-wall_x, 0.0, -plinth_h * 0.5 + 0.02), mat="Mat_ClawBlue", bevel=0.05, segments=2)
    mb_fr.add_box(size=(0.90, ARENA_D + 0.60, plinth_h), center=(wall_x, 0.0, -plinth_h * 0.5 + 0.02), mat="Mat_ClawBlue", bevel=0.05, segments=2)

    # 4 Giant Corner Structural Pillars (yellow with blue lower corner boots & top corner caps)
    for sx in (-1, 1):
        for sy in (-1, 1):
            px, py = sx * wall_x, sy * wall_y
            mb_fr.add_box(size=(1.04, 1.04, ARENA_H + 0.35), center=(px, py, (ARENA_H + 0.35) * 0.5 - 0.05), mat="Mat_ClawYellow", bevel=0.08, segments=3)
            mb_fr.add_box(size=(1.14, 1.14, 1.24), center=(px, py, 0.58), mat="Mat_ClawBlue", bevel=0.06, segments=2)
            mb_fr.add_box(size=(1.16, 1.16, 0.32), center=(px, py, ARENA_H + 0.16), mat="Mat_ClawYellow", bevel=0.05, segments=2)

    # Helper for one full panoramic wall (2 giant window bays + central mullion + sill + top beam)
    def add_wall_frame(mb, axis, coord, span, inward_sign):
        # Lower blue baseboard (overlaps solidly into yellow sill) + thick yellow window sill
        if axis == "Y":
            mb.add_box(size=(span + 0.6, 0.72, 0.86), center=(0.0, coord, 0.41), mat="Mat_ClawBlue", bevel=0.045, segments=2)
            mb.add_box(size=(span + 0.6, 0.84, 0.40), center=(0.0, coord, 0.96), mat="Mat_ClawYellow", bevel=0.055, segments=3)
            # Top yellow header beam + blue inner accent strip
            mb.add_box(size=(span + 0.6, 0.86, top_h), center=(0.0, coord, top_z0 + top_h * 0.5), mat="Mat_ClawYellow", bevel=0.065, segments=3)
            mb.add_box(size=(span - 0.4, 0.24, 0.24), center=(0.0, coord + inward_sign * 0.34, top_z0 + 0.12), mat="Mat_ClawBlue", bevel=0.03, segments=2)
            # Central chunky vertical yellow mullion pillar + blue foot/cap + sconce
            mb.add_box(size=(0.74, 0.78, top_z0 - sill_h + 0.30), center=(0.0, coord, (top_z0 + sill_h) * 0.5), mat="Mat_ClawYellow", bevel=0.06, segments=3)
            mb.add_box(size=(0.86, 0.88, 0.46), center=(0.0, coord, sill_h + 0.16), mat="Mat_ClawBlue", bevel=0.04, segments=2)
            mb.add_box(size=(0.86, 0.88, 0.34), center=(0.0, coord, top_z0 - 0.10), mat="Mat_ClawBlue", bevel=0.04, segments=2)
            rot_z = math.pi if inward_sign < 0 else 0.0
            _add_wall_sconce(mb, (0.0, coord + inward_sign * 0.40, 2.05), facing_rot_z=rot_z)
            # Inner thin dark window gasket frames around the 2 window openings
            for bx in (-span * 0.25, span * 0.25):
                mb.add_box(size=(span * 0.44, 0.14, 0.14), center=(bx, coord, sill_h + 0.02), mat="Mat_DarkMetal", bevel=0.015, segments=1)
                mb.add_box(size=(span * 0.44, 0.14, 0.14), center=(bx, coord, top_z0 - 0.02), mat="Mat_DarkMetal", bevel=0.015, segments=1)
        else:
            mb.add_box(size=(0.72, span + 0.6, 0.86), center=(coord, 0.0, 0.41), mat="Mat_ClawBlue", bevel=0.045, segments=2)
            mb.add_box(size=(0.84, span + 0.6, 0.40), center=(coord, 0.0, 0.96), mat="Mat_ClawYellow", bevel=0.055, segments=3)
            mb.add_box(size=(0.86, span + 0.6, top_h), center=(coord, 0.0, top_z0 + top_h * 0.5), mat="Mat_ClawYellow", bevel=0.065, segments=3)
            mb.add_box(size=(0.24, span - 0.4, 0.24), center=(coord + inward_sign * 0.34, 0.0, top_z0 + 0.12), mat="Mat_ClawBlue", bevel=0.03, segments=2)
            mb.add_box(size=(0.78, 0.74, top_z0 - sill_h + 0.30), center=(coord, 0.0, (top_z0 + sill_h) * 0.5), mat="Mat_ClawYellow", bevel=0.06, segments=3)
            mb.add_box(size=(0.88, 0.86, 0.46), center=(coord, 0.0, sill_h + 0.16), mat="Mat_ClawBlue", bevel=0.04, segments=2)
            mb.add_box(size=(0.88, 0.86, 0.34), center=(coord, 0.0, top_z0 - 0.10), mat="Mat_ClawBlue", bevel=0.04, segments=2)
            rot_z = -math.pi * 0.5 if inward_sign > 0 else math.pi * 0.5
            _add_wall_sconce(mb, (coord + inward_sign * 0.40, 0.0, 2.05), facing_rot_z=rot_z)
            for by in (-span * 0.25, span * 0.25):
                mb.add_box(size=(0.14, span * 0.44, 0.14), center=(coord, by, sill_h + 0.02), mat="Mat_DarkMetal", bevel=0.015, segments=1)
                mb.add_box(size=(0.14, span * 0.44, 0.14), center=(coord, by, top_z0 - 0.02), mat="Mat_DarkMetal", bevel=0.015, segments=1)

    # North (+Y), West (-X), East (+X) walls
    add_wall_frame(mb_fr, "Y", +wall_y, ARENA_W, inward_sign=-1)
    add_wall_frame(mb_fr, "X", -wall_x, ARENA_D, inward_sign=+1)
    add_wall_frame(mb_fr, "X", +wall_x, ARENA_D, inward_sign=-1)

    # Interior Gantry Side Rails running along West & East walls at Z = 7.20m
    rail_z = 7.20
    for sx in (-1, 1):
        rx = sx * (hw - 0.10)
        mb_fr.add_box(size=(0.44, ARENA_D - 0.2, 0.34), center=(rx, 0.0, rail_z), mat="Mat_ClawYellow", bevel=0.04, segments=2)
        mb_fr.add_box(size=(0.24, ARENA_D - 0.4, 0.10), center=(rx - sx * 0.05, 0.0, rail_z + 0.20), mat="Mat_DarkMetal", bevel=0.016, segments=1)
        # Mounting brackets tying rail into wall frame
        for by in (-6.5, 0.0, 6.5):
            mb_fr.add_box(size=(0.46, 0.36, 0.44), center=(sx * (hw + 0.06), by, rail_z - 0.12), mat="Mat_DarkMetal", bevel=0.025, segments=2)

    frame_main_obj = mb_fr.finalize(collection, location=(0.0, 0.0, 0.0))
    frame_main_obj.parent = root

    # --- 1D. ClawMachine_Glass (North, West, East panoramic glass panes) ---
    mb_gl = MeshBuilder("ClawMachine_Glass")
    win_h = top_z0 - sill_h - 0.08
    win_cz = (top_z0 + sill_h) * 0.5
    # North 2 panes
    for bx in (-ARENA_W * 0.25, ARENA_W * 0.25):
        mb_gl.add_box(size=(ARENA_W * 0.445, 0.036, win_h), center=(bx, +wall_y, win_cz), mat="Mat_ClawGlass", bevel=0.006, segments=1)
    # West & East 2 panes each
    for sx in (-1, 1):
        for by in (-ARENA_D * 0.25, ARENA_D * 0.25):
            mb_gl.add_box(size=(0.036, ARENA_D * 0.445, win_h), center=(sx * wall_x, by, win_cz), mat="Mat_ClawGlass", bevel=0.006, segments=1)

    glass_obj = mb_gl.finalize(collection, location=(0.0, 0.0, 0.0))
    glass_obj["allow_loose_islands"] = True
    glass_obj.parent = root

    # --- 1E. ClawMachine_SouthWall & ClawMachine_SouthGlass (separate for easy cutaway preview) ---
    mb_sw = MeshBuilder("ClawMachine_SouthWall")
    add_wall_frame(mb_sw, "Y", -wall_y, ARENA_W, inward_sign=+1)
    south_wall_obj = mb_sw.finalize(collection, location=(0.0, 0.0, 0.0))
    south_wall_obj.parent = root

    mb_sg = MeshBuilder("ClawMachine_SouthGlass")
    for bx in (-ARENA_W * 0.25, ARENA_W * 0.25):
        mb_sg.add_box(size=(ARENA_W * 0.445, 0.036, win_h), center=(bx, -wall_y, win_cz), mat="Mat_ClawGlass", bevel=0.006, segments=1)
    south_glass_obj = mb_sg.finalize(collection, location=(0.0, 0.0, 0.0))
    south_glass_obj["allow_loose_islands"] = True
    south_glass_obj.parent = south_wall_obj

    return root


# ---------------------------------------------------------------------------
# 2. Claw_Gantry_XY_Giant (2-Axis Gantry + Giant Articulated 3-Prong Claw)
# ---------------------------------------------------------------------------

def build_claw_gantry_xy_giant(collection, location=(0.0, 0.0, 0.0)):
    """
    Giant 2-axis Claw Machine Gantry + Articulated 3-Prong Claw:
      Claw_Gantry_XY_Giant (root at rail center height 0,0,0)
        └── Gantry_Bridge_Y    (slides Y along side rails; double yellow beams + festoon cables)
              └── Gantry_Trolley_X (slides X along bridge; geared carriage + rollers + winch)
                    ├── Claw_Cable      (pivot at EXACT TOP (0,0,-0.48) to scale down in Unity!)
                    └── Claw_Head_Giant (heavy head + yellow/black hazard ring + red laser lens)
                          ├── Anchor_ClawLaserOrigin (Empty at bottom laser tip)
                          ├── Claw_Prong_1 (pivot at exact upper hinge pin, 0 deg)
                          ├── Claw_Prong_2 (120 deg)
                          └── Claw_Prong_3 (240 deg)
    """
    root = _create_empty("Claw_Gantry_XY_Giant", collection, location=location, display_size=0.6)

    # --- 2A. Gantry_Bridge_Y (spans full 19.6m width along X) ---
    mb_br = MeshBuilder("Gantry_Bridge_Y")
    span = ARENA_W - 0.36  # 19.64m

    # Double chunky yellow horizontal beams (at Y = -0.34, +0.34)
    for sy in (-0.34, 0.34):
        mb_br.add_box(size=(span, 0.26, 0.54), center=(0.0, sy, 0.24), mat="Mat_ClawYellow", bevel=0.045, segments=2)
        # Upper & lower dark flange trim strips
        mb_br.add_box(size=(span - 0.4, 0.30, 0.07), center=(0.0, sy, 0.50), mat="Mat_DarkMetal", bevel=0.015, segments=1)
        mb_br.add_box(size=(span - 0.4, 0.30, 0.07), center=(0.0, sy, -0.02), mat="Mat_DarkMetal", bevel=0.015, segments=1)

    # Central toothed steel drive rack bar between the two yellow beams
    mb_br.add_box(size=(span - 0.5, 0.38, 0.14), center=(0.0, 0.0, 0.22), mat="Mat_DarkMetal", bevel=0.02, segments=1)
    for i in range(44):
        tx = -span * 0.46 + i * ((span * 0.92) / 43.0)
        mb_br.add_box(size=(0.12, 0.42, 0.08), center=(tx, 0.0, 0.32), mat="Mat_ChuteMetal", bevel=0.012, segments=1)

    # End truck bogies riding on East & West wall rails (X = +/-9.65)
    for sx in (-1, 1):
        ex = sx * (span * 0.5 - 0.15)
        mb_br.add_box(size=(0.72, 1.48, 0.72), center=(ex, 0.0, 0.24), mat="Mat_ClawYellow", bevel=0.06, segments=2)
        mb_br.add_box(size=(0.56, 1.56, 0.26), center=(ex, 0.0, 0.02), mat="Mat_DarkMetal", bevel=0.03, segments=2)
        # 2 bogie wheels per end truck
        for wy in (-0.48, 0.48):
            mb_br.add_cylinder(
                radius=0.16,
                depth=0.22,
                segments=18,
                center=(ex, wy, -0.04),
                rot=(0.0, math.pi * 0.5, 0.0),
                mat="Mat_RubberDark",
                bevel=0.025,
                bevel_segments=2,
            )

    # 3 graceful curved black festoon power cables drooping below the bridge
    for cx_arc, rad_arc in ((-6.6, 2.35), (3.4, 2.15), (7.4, 1.85)):
        # Swept bottom semicircle arc in XZ plane at Y = -0.36
        mb_br.add_torus(
            major_radius=rad_arc,
            minor_radius=0.042,
            major_segments=22,
            minor_segments=10,
            arc_angle=math.pi * 0.72,
            start_angle=-math.pi * 0.86,
            center=(cx_arc, -0.34, 0.62),
            rot=(math.pi * 0.5, 0.0, 0.0),
            scale=(1.0, 0.42, 1.0),
            mat="Mat_RubberDark",
            cap_ends=True,
        )
        # Cable tie clamps at arc ends
        for side in (-1, 1):
            mb_br.add_box(size=(0.18, 0.34, 0.18), center=(cx_arc + side * rad_arc * 0.90, -0.34, 0.02), mat="Mat_DarkMetal", bevel=0.02, segments=1)

    bridge_obj = mb_br.finalize(collection, location=(0.0, 0.0, 0.0))
    bridge_obj.parent = root

    # --- 2B. Gantry_Trolley_X (child of Gantry_Bridge_Y, slides along X) ---
    mb_tr = MeshBuilder("Gantry_Trolley_X")

    # Heavy dark-metal lower & upper chassis straddling the double beam
    mb_tr.add_box(size=(1.78, 1.18, 0.52), center=(0.0, 0.0, 0.12), mat="Mat_DarkMetal", bevel=0.055, segments=2)
    mb_tr.add_box(size=(1.42, 1.24, 0.28), center=(0.0, 0.0, -0.18), mat="Mat_ChuteMetal", bevel=0.04, segments=2)

    # Chunky yellow side bumper cheek plates (matching reference's iconic orange-yellow side bars!)
    for sx in (-0.64, 0.64):
        for sy in (-0.58, 0.58):
            mb_tr.add_box(size=(0.28, 0.22, 1.02), center=(sx, sy, 0.24), mat="Mat_ClawYellow", bevel=0.045, segments=2)
            mb_tr.add_cylinder(
                radius=0.06,
                depth=0.28,
                segments=12,
                center=(sx, sy, -0.10),
                rot=(math.pi * 0.5, 0.0, 0.0),
                mat="Mat_DarkMetal",
                bevel=0.012,
                bevel_segments=1,
            )

    # 2 Giant Top Roller Drums (X = +/-0.62) straddling the beams
    for sx in (-0.62, 0.62):
        mb_tr.add_cylinder(
            radius=0.26,
            depth=1.34,
            segments=24,
            center=(sx, 0.0, 0.72),
            rot=(math.pi * 0.5, 0.0, 0.0),
            mat="Mat_DarkMetal",
            bevel=0.035,
            bevel_segments=2,
        )
        mb_tr.add_cylinder(
            radius=0.17,
            depth=1.42,
            segments=20,
            center=(sx, 0.0, 0.72),
            rot=(math.pi * 0.5, 0.0, 0.0),
            mat="Mat_ClawYellow",
            bevel=0.025,
            bevel_segments=2,
        )
        mb_tr.add_cylinder(
            radius=0.08,
            depth=1.48,
            segments=16,
            center=(sx, 0.0, 0.72),
            rot=(math.pi * 0.5, 0.0, 0.0),
            mat="Mat_ChuteMetal",
            bevel=0.014,
            bevel_segments=1,
        )

    # Central large toothed mechanical drive gear between the two rollers!
    mb_tr.add_cylinder(
        radius=0.34,
        depth=0.28,
        segments=24,
        center=(0.0, 0.0, 0.68),
        rot=(math.pi * 0.5, 0.0, 0.0),
        mat="Mat_ChuteMetal",
        bevel=0.025,
        bevel_segments=2,
    )
    for i in range(12):
        ang = 2.0 * math.pi * i / 12
        mb_tr.add_box(
            size=(0.10, 0.24, 0.14),
            center=(0.35 * math.cos(ang), 0.0, 0.68 + 0.35 * math.sin(ang)),
            rot=(0.0, -ang, 0.0),
            mat="Mat_DarkMetal",
            bevel=0.016,
            segments=1,
        )

    # Bottom cylindrical winch collar where Claw_Cable emerges (down to Z = -0.52)
    mb_tr.add_cylinder(radius=0.28, depth=0.26, segments=24, center=(0.0, 0.0, -0.38), mat="Mat_DarkMetal", bevel=0.03, bevel_segments=2)
    mb_tr.add_cylinder(radius=0.18, depth=0.14, segments=20, center=(0.0, 0.0, -0.50), mat="Mat_ChuteMetal", bevel=0.02, bevel_segments=2)

    trolley_obj = mb_tr.finalize(collection, location=(0.0, 0.0, 0.0))
    trolley_obj.parent = bridge_obj

    # --- 2C. Claw_Cable (child of Gantry_Trolley_X, PIVOT AT TOP Z = -0.48) ---
    cable_len = 1.25
    mb_cb = MeshBuilder("Claw_Cable")
    mb_cb.add_cylinder(
        radius=0.062,
        depth=cable_len,
        segments=18,
        center=(0.0, 0.0, -cable_len * 0.5),
        mat="Mat_ChuteMetal",
        bevel=0.012,
        bevel_segments=1,
    )
    # Upper collar & lower shackle rings inside the cable length
    mb_cb.add_cylinder(radius=0.095, depth=0.10, segments=18, center=(0.0, 0.0, -0.06), mat="Mat_DarkMetal", bevel=0.015, bevel_segments=1)
    mb_cb.add_cylinder(radius=0.095, depth=0.10, segments=18, center=(0.0, 0.0, -cable_len + 0.06), mat="Mat_DarkMetal", bevel=0.015, bevel_segments=1)

    cable_obj = mb_cb.finalize(collection, location=(0.0, 0.0, -0.48))
    cable_obj.parent = trolley_obj

    # --- 2D. Claw_Head_Giant (child of Gantry_Trolley_X so cable scale never stretches head!) ---
    mb_hd = MeshBuilder("Claw_Head_Giant")
    # Upper piston sleeve & collar (overlaps cable bottom smoothly)
    mb_hd.add_cylinder(radius=0.18, depth=0.34, segments=22, center=(0.0, 0.0, 0.14), mat="Mat_ChuteMetal", bevel=0.025, bevel_segments=2)
    mb_hd.add_cylinder(radius=0.28, depth=0.14, segments=24, center=(0.0, 0.0, -0.02), mat="Mat_DarkMetal", bevel=0.025, bevel_segments=2)

    # Heavy chunky central actuator cylinder
    mb_hd.add_cylinder(radius=0.38, radius2=0.32, depth=0.46, segments=28, center=(0.0, 0.0, -0.26), mat="Mat_ChuteMetal", bevel=0.035, bevel_segments=2)
    mb_hd.add_bolt_ring(radius=0.26, count=6, bolt_radius=0.03, bolt_depth=0.08, center=(0.0, 0.0, -0.03), mat="Mat_ClawYellow")

    # Yellow/Black hazard stripe collar band around waist (Z = -0.34 .. -0.14)
    for i in range(12):
        ang = 2.0 * math.pi * i / 12
        mat_hz = "Mat_ClawYellow" if i % 2 == 0 else "Mat_RubberDark"
        mb_hd.add_box(
            size=(0.08, 0.17, 0.22),
            center=(0.355 * math.cos(ang), 0.355 * math.sin(ang), -0.25),
            rot=(0.0, 0.0, ang),
            mat=mat_hz,
            bevel=0.014,
            segments=1,
        )

    # Lower heavy hinge hub housing + 3 clevis mounts at 120 deg
    hinge_r = 0.38
    hinge_z = -0.58
    mb_hd.add_cylinder(radius=0.42, radius2=0.36, depth=0.28, segments=24, center=(0.0, 0.0, -0.56), mat="Mat_DarkMetal", bevel=0.035, bevel_segments=2)
    for i in range(3):
        a = -math.pi * 0.5 + i * (2.0 * math.pi / 3.0)
        ca, sa = math.cos(a), math.sin(a)
        mb_hd.add_box(
            size=(0.24, 0.22, 0.22),
            center=(hinge_r * ca, hinge_r * sa, hinge_z),
            rot=(0.0, 0.0, a),
            mat="Mat_DarkMetal",
            bevel=0.03,
            segments=2,
        )

    # Center bottom glowing RED laser emitter bezel & dome lens!
    mb_hd.add_cylinder(radius=0.22, depth=0.14, segments=24, center=(0.0, 0.0, -0.71), mat="Mat_RubberDark", bevel=0.022, bevel_segments=2)
    mb_hd.add_sphere(radius=0.15, u_segments=20, v_segments=12, center=(0.0, 0.0, -0.76), scale=(1.0, 1.0, 0.65), mat="Mat_ClawLaserRed")

    head_obj = mb_hd.finalize(collection, location=(0.0, 0.0, -0.48 - cable_len))
    head_obj.parent = trolley_obj

    # Empty Anchor_ClawLaserOrigin right below the glowing red lens
    _create_empty("Anchor_ClawLaserOrigin", collection, location=(0.0, 0.0, -0.84), parent=head_obj, display_size=0.45)

    # --- 2E. Claw_Prong_1 / 2 / 3 (each child of Claw_Head_Giant, exact hinge pivot!) ---
    for i in range(3):
        a = -math.pi * 0.5 + i * (2.0 * math.pi / 3.0)
        ca, sa = math.cos(a), math.sin(a)
        hinge_pos = (hinge_r * ca, hinge_r * sa, hinge_z)

        mb_p = MeshBuilder(f"Claw_Prong_{i + 1}")

        # Chunky yellow hinge pin at exact local origin (0,0,0)
        mb_p.add_cylinder(
            radius=0.085,
            depth=0.28,
            segments=18,
            center=(0.0, 0.0, 0.0),
            rot=(math.pi * 0.5, 0.0, a),
            mat="Mat_ClawYellow",
            bevel=0.018,
            bevel_segments=2,
        )

        # Sweeping 3-segment curved metallic claw silhouette (iconic chunky arcade claw!)
        # Points in local radial plane (radial_out, z_down)
        pts = [
            Vector((0.00, 0.00)),
            Vector((0.52, -0.26)),
            Vector((0.82, -0.82)),
            Vector((0.52, -1.42)),
            Vector((0.18, -1.72)),
        ]
        widths = [(0.15, 0.17), (0.14, 0.16), (0.12, 0.14), (0.095, 0.12)]

        for seg_idx in range(len(pts) - 1):
            pa, pb = pts[seg_idx], pts[seg_idx + 1]
            mid = (pa + pb) * 0.5
            diff = pb - pa
            seg_len = diff.length + 0.09
            pitch_ang = math.atan2(diff.x, -diff.y)
            tr, tt = widths[seg_idx]
            mb_p.add_box(
                size=(tr, tt, seg_len),
                center=(mid.x * ca, mid.x * sa, mid.y),
                rot=(0.0, -pitch_ang, a),
                mat="Mat_ChuteMetal",
                bevel=0.032,
                segments=2,
            )
            # Dark structural outer spine accent on upper two segments
            if seg_idx < 2:
                mb_p.add_box(
                    size=(tr * 0.55, tt * 0.60, seg_len * 0.82),
                    center=((mid.x + 0.04) * ca, (mid.x + 0.04) * sa, mid.y),
                    rot=(0.0, -pitch_ang, a),
                    mat="Mat_DarkMetal",
                    bevel=0.018,
                    segments=1,
                )

        # Chunky knuckle joint pins at the main curve bends
        for kn in (pts[1], pts[2]):
            mb_p.add_cylinder(
                radius=0.092,
                depth=0.22,
                segments=16,
                center=(kn.x * ca, kn.x * sa, kn.y),
                rot=(math.pi * 0.5, 0.0, a),
                mat="Mat_DarkMetal",
                bevel=0.018,
                bevel_segments=2,
            )
            mb_p.add_cylinder(
                radius=0.052,
                depth=0.25,
                segments=12,
                center=(kn.x * ca, kn.x * sa, kn.y),
                rot=(math.pi * 0.5, 0.0, a),
                mat="Mat_ClawYellow",
                bevel=0.012,
                bevel_segments=1,
            )

        # Soft dark rubber inner gripper pad & rounded claw tip
        tip = pts[-1]
        mb_p.add_sphere(
            radius=0.088,
            u_segments=16,
            v_segments=10,
            center=(tip.x * ca, tip.x * sa, tip.y),
            mat="Mat_RubberDark",
        )
        mb_p.add_box(
            size=(0.09, 0.14, 0.24),
            center=((tip.x + 0.05) * ca, (tip.x + 0.05) * sa, tip.y + 0.12),
            rot=(0.0, math.radians(32.0), a),
            mat="Mat_RubberDark",
            bevel=0.025,
            segments=2,
        )

        prong_obj = mb_p.finalize(collection, location=hinge_pos)
        prong_obj.parent = head_obj

    return root


# ---------------------------------------------------------------------------
# 3. Coin_Platform_Raised (Giant Golden Coin on 4 Short Metal Legs)
# ---------------------------------------------------------------------------

def build_coin_platform_raised(collection, location=(0.0, 0.0, 0.0)):
    """
    Jumpable raised giant golden coin platform (~2.24m diameter, top at Z=0.58m)
    resting on 4 short chunky dark-metal legs (0.45m tall).
    Pivot: bottom-center (0, 0, 0).
    """
    mb = MeshBuilder("Coin_Platform_Raised")

    r = 1.12
    coin_z = 0.45

    # Main golden coin core disc
    mb.add_cylinder(
        radius=r - 0.03,
        depth=0.20,
        segments=36,
        center=(0.0, 0.0, coin_z),
        mat="Mat_ClawYellow",
        bevel=0.028,
        bevel_segments=2,
    )
    # Chunky raised bevelled golden outer rim ring (top at Z = 0.58m)
    mb.add_hollow_cylinder(
        outer_radius=r,
        inner_radius=r - 0.17,
        depth=0.26,
        segments=36,
        center=(0.0, 0.0, coin_z),
        mat="Mat_GoldCoin",
        bevel=0.038,
        bevel_segments=3,
    )
    # Embossed chunky rectangular coin-slot emblem in the center of top face (matches reference!)
    mb.add_box(
        size=(0.56, 0.24, 0.06),
        center=(0.0, 0.0, coin_z + 0.11),
        mat="Mat_GoldCoin",
        bevel=0.022,
        segments=2,
    )
    # Inner subtle golden accent ring
    mb.add_torus(
        major_radius=r - 0.34,
        minor_radius=0.028,
        major_segments=32,
        minor_segments=10,
        center=(0.0, 0.0, coin_z + 0.105),
        scale=(1.0, 1.0, 0.45),
        mat="Mat_GoldCoin",
    )

    # Under-coin dark metal mounting frame ring
    mb.add_hollow_cylinder(
        outer_radius=0.84,
        inner_radius=0.68,
        depth=0.10,
        segments=24,
        center=(0.0, 0.0, coin_z - 0.12),
        mat="Mat_DarkMetal",
        bevel=0.018,
        bevel_segments=1,
    )

    # 4 short chunky metallic legs (Z = 0.0 .. 0.38) with wide rubberized feet
    for i in range(4):
        ang = math.pi * 0.25 + i * math.pi * 0.5
        lx = 0.76 * math.cos(ang)
        ly = 0.76 * math.sin(ang)
        mb.add_cylinder(
            radius=0.095,
            depth=0.38,
            segments=16,
            center=(lx, ly, 0.19),
            mat="Mat_DarkMetal",
            bevel=0.02,
            bevel_segments=2,
        )
        mb.add_cylinder(
            radius=0.135,
            depth=0.07,
            segments=16,
            center=(lx, ly, 0.035),
            mat="Mat_RubberDark",
            bevel=0.018,
            bevel_segments=2,
        )

    return mb.finalize(collection, location=location)


# ---------------------------------------------------------------------------
# 4. Sign_PrizeDrop_Neon & Sign_ClawHeader
# ---------------------------------------------------------------------------

def build_sign_prizedrop_neon(collection, location=(0.0, 0.0, 0.0)):
    """
    Dark rounded neon sign frame (~3.0m x 1.15m) with glowing cyan/blue outer neon
    border and purple inner accent halo, ready for Unity TMP "PRIZE DROP / SAÍDA".
    Pivot: back-center wall mount (0, 0, 0), faces -Y.
    """
    mb = MeshBuilder("Sign_PrizeDrop_Neon")
    w, h, d = 3.00, 1.16, 0.16

    # Chunky bevelled dark navy main plaque housing
    mb.add_box(size=(w, d, h), center=(0.0, -d * 0.5, 0.0), mat="Mat_SignFaceDark", bevel=0.055, segments=3)
    # Rear dark mounting bracket rail
    mb.add_box(size=(w * 0.72, 0.08, h * 0.55), center=(0.0, -0.02, 0.0), mat="Mat_DarkMetal", bevel=0.018, segments=1)

    # Outer bright cyan neon tube border (front face at Y = -d)
    tube = 0.048
    ny = -d - 0.012
    mb.add_box(size=(w - 0.10, tube, tube), center=(0.0, ny, h * 0.5 - 0.06), mat="Mat_NeonCyan", bevel=0.018, segments=2)
    mb.add_box(size=(w - 0.10, tube, tube), center=(0.0, ny, -h * 0.5 + 0.06), mat="Mat_NeonCyan", bevel=0.018, segments=2)
    mb.add_box(size=(tube, tube, h - 0.10), center=(-w * 0.5 + 0.06, ny, 0.0), mat="Mat_NeonCyan", bevel=0.018, segments=2)
    mb.add_box(size=(tube, tube, h - 0.10), center=(w * 0.5 - 0.06, ny, 0.0), mat="Mat_NeonCyan", bevel=0.018, segments=2)

    # Inner purple neon secondary border halo
    pt = 0.032
    mb.add_box(size=(w - 0.24, pt, pt), center=(0.0, ny + 0.008, h * 0.5 - 0.14), mat="Mat_NeonPurple", bevel=0.012, segments=2)
    mb.add_box(size=(w - 0.24, pt, pt), center=(0.0, ny + 0.008, -h * 0.5 + 0.14), mat="Mat_NeonPurple", bevel=0.012, segments=2)
    mb.add_box(size=(pt, pt, h - 0.24), center=(-w * 0.5 + 0.14, ny + 0.008, 0.0), mat="Mat_NeonPurple", bevel=0.012, segments=2)
    mb.add_box(size=(pt, pt, h - 0.24), center=(w * 0.5 - 0.14, ny + 0.008, 0.0), mat="Mat_NeonPurple", bevel=0.012, segments=2)

    return mb.finalize(collection, location=location)


def build_sign_claw_header(collection, location=(0.0, 0.0, 0.0)):
    """
    2-tier rounded warm cream header plaque with chunky golden-yellow frame,
    ready for Unity TMP "PLUSH WORLD / A MÁQUINA DE GARRA" on the North top beam.
    Pivot: back-center mount (0, 0, 0), faces -Y.
    """
    mb = MeshBuilder("Sign_ClawHeader")

    # Main upper plaque (5.2m x 1.18m)
    w1, h1, d1 = 5.20, 1.18, 0.22
    mb.add_box(size=(w1, d1, h1), center=(0.0, -d1 * 0.5, 0.22), mat="Mat_ClawYellow", bevel=0.08, segments=3)
    mb.add_box(size=(w1 - 0.28, 0.08, h1 - 0.26), center=(0.0, -d1 + 0.01, 0.22), mat="Mat_SignFaceCream", bevel=0.032, segments=2)

    # Lower integrated subtitle tab (3.5m x 0.52m)
    w2, h2, d2 = 3.55, 0.52, 0.18
    mb.add_box(size=(w2, d2, h2), center=(0.0, -d2 * 0.5, -0.52), mat="Mat_ClawYellow", bevel=0.06, segments=3)
    mb.add_box(size=(w2 - 0.22, 0.07, h2 - 0.16), center=(0.0, -d2 + 0.01, -0.52), mat="Mat_SignFaceCream", bevel=0.022, segments=2)

    # Blue decorative corner rivets on main frame
    for sx in (-1, 1):
        for sz in (-1, 1):
            mb.add_cylinder(
                radius=0.06,
                depth=0.06,
                segments=14,
                center=(sx * (w1 * 0.5 - 0.14), -d1 - 0.005, 0.22 + sz * (h1 * 0.5 - 0.14)),
                rot=(math.pi * 0.5, 0.0, 0.0),
                mat="Mat_ClawBlue",
                bevel=0.015,
                bevel_segments=1,
            )

    return mb.finalize(collection, location=location)


# ---------------------------------------------------------------------------
# 5. Arcade_Backdrop_Kit (Visual-Only Exterior Props outside Glass)
# ---------------------------------------------------------------------------

def build_arcade_cabinet_simple(collection, location=(0.0, 0.0, 0.0)):
    """
    Low-poly chunky stylized retro arcade cabinet with glowing CRT screen,
    backlit neon marquee, joystick deck & coin door. Visual-only backdrop prop.
    Pivot: bottom-center (0, 0, 0), faces -Y.
    """
    mb = MeshBuilder("Arcade_Cabinet_Simple")

    # Main cabinet lower & upper body
    mb.add_box(size=(1.12, 1.04, 1.15), center=(0.0, 0.0, 0.575), mat="Mat_ArcadeCabPurple", bevel=0.045, segments=2)
    mb.add_box(size=(1.12, 0.88, 1.42), center=(0.0, 0.08, 1.82), mat="Mat_ArcadeCabPurple", bevel=0.045, segments=2)

    # Side trim accent strips (glowing cyan edges)
    for sx in (-0.56, 0.56):
        mb.add_box(size=(0.05, 0.96, 1.06), center=(sx, -0.02, 0.58), mat="Mat_ClawBlue", bevel=0.015, segments=1)
        mb.add_box(size=(0.05, 0.82, 1.32), center=(sx, 0.08, 1.82), mat="Mat_ClawBlue", bevel=0.015, segments=1)

    # Sloped control deck jutting forward at Z = 1.14
    mb.add_box(size=(1.16, 0.46, 0.18), center=(0.0, -0.44, 1.12), rot=(math.radians(10), 0.0, 0.0), mat="Mat_DarkMetal", bevel=0.035, segments=2)
    # 2 chunky arcade joysticks + 4 colorful buttons
    for jx, bmat in ((-0.30, "Mat_CoralAccent"), (0.14, "Mat_ClawYellow")):
        mb.add_cylinder(radius=0.022, depth=0.14, segments=10, center=(jx, -0.48, 1.24), mat="Mat_ChuteMetal", bevel=0.005, bevel_segments=1)
        mb.add_sphere(radius=0.052, u_segments=12, v_segments=8, center=(jx, -0.48, 1.32), mat=bmat)
    for bx, bmat in ((-0.12, "Mat_NeonCyan"), (-0.02, "Mat_NeonPink"), (0.30, "Mat_ClawYellow"), (0.40, "Mat_CoralAccent")):
        mb.add_cylinder(radius=0.036, depth=0.04, segments=12, center=(bx, -0.46, 1.21), mat=bmat, bevel=0.008, bevel_segments=1)

    # Angled dark monitor bezel + bright glowing CRT screen
    mb.add_box(size=(0.94, 0.16, 0.84), center=(0.0, -0.34, 1.66), rot=(math.radians(-16), 0.0, 0.0), mat="Mat_RubberDark", bevel=0.03, segments=2)
    mb.add_box(size=(0.80, 0.08, 0.68), center=(0.0, -0.39, 1.66), rot=(math.radians(-16), 0.0, 0.0), mat="Mat_ArcadeScreenGlow", bevel=0.02, segments=2)

    # Top glowing marquee overhang header
    mb.add_box(size=(1.16, 0.40, 0.38), center=(0.0, -0.24, 2.34), mat="Mat_DarkMetal", bevel=0.035, segments=2)
    mb.add_box(size=(0.98, 0.08, 0.24), center=(0.0, -0.42, 2.34), mat="Mat_NeonPink", bevel=0.018, segments=1)

    # Front coin door panel
    mb.add_box(size=(0.56, 0.08, 0.56), center=(0.0, -0.52, 0.56), mat="Mat_DarkMetal", bevel=0.02, segments=1)
    for sx in (-0.12, 0.12):
        mb.add_box(size=(0.10, 0.05, 0.14), center=(sx, -0.55, 0.62), mat="Mat_CoralAccent", bevel=0.01, segments=1)

    return mb.finalize(collection, location=location)


def build_arcade_prize_counter(collection, location=(0.0, 0.0, 0.0)):
    """
    Stylized arcade prize redemption counter with curved/bevelled cream counter,
    glowing hot-pink neon strips, glass display top, 2 arcade stools, and stocked
    rear prize shelf wall. Visual-only exterior backdrop prop.
    Pivot: bottom-center (0, 0, 0), faces -Y.
    """
    mb = MeshBuilder("Arcade_PrizeCounter")

    # Subtle low floor runner plinth connecting stools, counter, and rear shelf (0 floating islands!)
    mb.add_box(size=(5.80, 3.60, 0.06), center=(0.0, 0.0, 0.03), mat="Mat_ArcadeFloorDark", bevel=0.02, segments=1)

    # Front counter body (at Y = -0.55)
    mb.add_box(size=(4.80, 1.00, 1.06), center=(0.0, -0.55, 0.56), mat="Mat_ArcadeCounterCream", bevel=0.08, segments=3)
    mb.add_box(size=(4.92, 1.08, 0.16), center=(0.0, -0.55, 0.12), mat="Mat_ClawBlue", bevel=0.035, segments=2)
    # Glowing hot-pink neon horizontal trim strips on front face (top & bottom!)
    mb.add_box(size=(4.66, 0.09, 0.075), center=(0.0, -1.04, 0.28), mat="Mat_NeonPink", bevel=0.02, segments=2)
    mb.add_box(size=(4.66, 0.09, 0.075), center=(0.0, -1.04, 0.96), mat="Mat_NeonPink", bevel=0.02, segments=2)
    # Countertop glass display case + colorful mini prize balls inside
    mb.add_box(size=(4.50, 0.88, 0.34), center=(0.0, -0.55, 1.24), mat="Mat_ClawGlass", bevel=0.03, segments=2)
    prize_mats = ("Mat_PastelPink", "Mat_PastelBlue", "Mat_PastelYellow", "Mat_PastelGreen", "Mat_PastelPurple", "Mat_PastelOrange")
    for i in range(9):
        px = -1.85 + i * 0.46
        mb.add_sphere(radius=0.11, u_segments=12, v_segments=8, center=(px, -0.55, 1.18), mat=prize_mats[i % len(prize_mats)])
    # Small cash register / POS terminal on counter left
    mb.add_box(size=(0.48, 0.42, 0.36), center=(-1.65, -0.45, 1.52), mat="Mat_DarkMetal", bevel=0.03, segments=2)
    mb.add_box(size=(0.38, 0.06, 0.24), center=(-1.65, -0.64, 1.56), mat="Mat_ArcadeScreenGlow", bevel=0.01, segments=1)

    # 3 cute retro round stools along front (Y = -1.35)
    for sx in (-1.45, 0.0, 1.45):
        mb.add_cylinder(radius=0.22, depth=0.06, segments=16, center=(sx, -1.35, 0.08), mat="Mat_ChuteMetal", bevel=0.015, bevel_segments=1)
        mb.add_cylinder(radius=0.055, depth=0.66, segments=12, center=(sx, -1.35, 0.42), mat="Mat_ChuteMetal", bevel=0.01, bevel_segments=1)
        mb.add_cylinder(radius=0.28, depth=0.14, segments=20, center=(sx, -1.35, 0.78), mat="Mat_CoralAccent", bevel=0.04, bevel_segments=2)

    # Tall rear prize display shelving unit (at Y = +1.35, Z = 0..3.6m)
    mb.add_box(size=(5.40, 0.56, 3.55), center=(0.0, 1.38, 1.80), mat="Mat_ArcadeWallDark", bevel=0.05, segments=2)
    # Side vertical yellow frame posts
    for sx in (-2.62, 0.0, 2.62):
        mb.add_box(size=(0.18, 0.64, 3.60), center=(sx, 1.34, 1.82), mat="Mat_ClawYellow", bevel=0.03, segments=2)
    # 4 horizontal prize shelves stocked with cute pastel plush shapes!
    for row_idx, sz in enumerate((0.85, 1.60, 2.35, 3.05)):
        mb.add_box(size=(5.24, 0.60, 0.10), center=(0.0, 1.32, sz), mat="Mat_Cardboard", bevel=0.02, segments=1)
        for c in range(10):
            px = -2.25 + c * 0.50
            if abs(px) < 0.20:
                continue
            pm = prize_mats[(c + row_idx * 2) % len(prize_mats)]
            mb.add_sphere(radius=0.16, u_segments=12, v_segments=8, center=(px, 1.24, sz + 0.19), scale=(1.0, 0.9, 1.15), mat=pm)
            mb.add_sphere(radius=0.13, u_segments=12, v_segments=8, center=(px, 1.24, sz + 0.40), mat=pm)
    # Glowing pink neon accent bar across top of prize shelf
    mb.add_box(size=(5.10, 0.10, 0.10), center=(0.0, 1.04, 3.50), mat="Mat_NeonPink", bevel=0.025, segments=2)

    return mb.finalize(collection, location=location)


def build_neon_sign_wall(collection, location=(0.0, 0.0, 0.0)):
    """
    Glowing pink & cyan arcade decorative neon wall sign (3.8m x 1.25m).
    Visual-only exterior backdrop prop. Pivot: back-center (0, 0, 0), faces -Y.
    """
    mb = MeshBuilder("Neon_Sign_Wall")

    # Dark slim mounting backing board
    mb.add_box(size=(3.80, 0.10, 1.24), center=(0.0, -0.05, 0.0), mat="Mat_SignFaceDark", bevel=0.04, segments=2)

    # Top & bottom horizontal glowing neon racing tubes
    mb.add_box(size=(3.56, 0.06, 0.075), center=(0.0, -0.12, 0.48), mat="Mat_NeonPink", bevel=0.022, segments=2)
    mb.add_box(size=(3.56, 0.06, 0.075), center=(0.0, -0.12, -0.48), mat="Mat_NeonCyan", bevel=0.022, segments=2)

    # Stylized 5-point neon star emblem on the left
    star_pts = []
    for i in range(10):
        ang = math.pi * 0.5 + i * (math.pi / 5.0)
        rad = 0.36 if i % 2 == 0 else 0.16
        star_pts.append((rad * math.cos(ang), rad * math.sin(ang)))
    mb.add_extruded_profile(
        star_pts,
        depth=0.07,
        center=(-1.12, -0.13, 0.0),
        mat="Mat_NeonCyan",
        bevel=0.016,
        bevel_segments=2,
        axis="Y",
    )

    # Stylized glowing pink & purple arcade zig-zag / accent bars in center-right
    mb.add_box(size=(1.75, 0.065, 0.14), center=(0.45, -0.13, 0.16), mat="Mat_NeonPink", bevel=0.024, segments=2)
    mb.add_box(size=(1.35, 0.065, 0.12), center=(0.25, -0.13, -0.16), mat="Mat_NeonPurple", bevel=0.022, segments=2)
    mb.add_cylinder(
        radius=0.14,
        depth=0.07,
        segments=18,
        center=(1.35, -0.13, -0.16),
        rot=(math.pi * 0.5, 0.0, 0.0),
        mat="Mat_GlowYellowStrip",
        bevel=0.02,
        bevel_segments=2,
    )

    return mb.finalize(collection, location=location)


# ---------------------------------------------------------------------------
# Category Builder
# ---------------------------------------------------------------------------

def build_all(collection, row_y=48.0, spacing_x=7.0):
    """Build all ClawMachine modular assets arranged cleanly along a showcase row."""
    # Place the giant 20m frame and gantry cleanly with extra spacing so nothing overlaps in the master kit!
    specs = [
        (build_claw_machine_frame_and_glass, (0.0, row_y + 14.0, 0.0)),
        (build_claw_gantry_xy_giant, (24.0, row_y + 14.0, 3.0)),
        (build_coin_platform_raised, (0.0, row_y, 0.0)),
        (build_sign_prizedrop_neon, (6.0, row_y, 1.5)),
        (build_sign_claw_header, (13.0, row_y, 1.5)),
        (build_arcade_cabinet_simple, (20.0, row_y, 0.0)),
        (build_arcade_prize_counter, (27.0, row_y, 0.0)),
        (build_neon_sign_wall, (34.0, row_y, 1.5)),
    ]
    assets = []
    for fn, loc in specs:
        obj = fn(collection, location=loc)
        assets.append(obj)
    return assets
