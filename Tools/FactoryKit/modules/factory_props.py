"""
Category 4: Factory_Props (9 modular assets)
- Box_Cardboard_Closed
- Box_Cardboard_Open      (Audit-fixed: zero floating flaps, fused creases)
- Pallet_Wood             (Audit-fixed: reinforced plank overlaps)
- Barrel_Industrial
- Locker_Industrial       (Audit-fixed: deeply seated feet & trims)
- Shelf_PlushDisplay_Unit (Sized cleanly for 0.9x1.1x0.7 Plush_DisplayBox!)
- Plush_DisplayBox        (NEW: Windowed pastel display box + Glass + Anchor_PlushInside)
- Coin_Arcade_Giant
- Foam_Block_Soft
"""

import math
import bmesh
import bpy
from mathutils import Euler, Vector
from .kit_core import MeshBuilder


def _create_empty(name, collection, location=(0.0, 0.0, 0.0), parent=None, display_size=0.35):
    empty = bpy.data.objects.new(name, None)
    empty.empty_display_type = "PLAIN_AXES"
    empty.empty_display_size = display_size
    empty.location = location
    collection.objects.link(empty)
    if parent is not None:
        empty.parent = parent
    return empty


def build_box_cardboard_closed(collection, location=(0.0, 0.0, 0.0)):
    """
    Chunky stylized closed cardboard box (~0.80m) with bevelled corners, packing
    tape strip, and coral shipping label. Pivot: bottom-center (0,0,0).
    """
    mb = MeshBuilder("Box_Cardboard_Closed")

    w, d, h = 0.80, 0.70, 0.62
    # Main cardboard box body
    mb.add_box(size=(w, d, h), center=(0.0, 0.0, h * 0.5), mat="Mat_Cardboard", bevel=0.030, segments=2)

    # Raised closed top flaps (deeply seated into body top so zero gap)
    for sy in (-d * 0.24, d * 0.24):
        mb.add_box(size=(w - 0.02, d * 0.46, 0.036), center=(0.0, sy, h - 0.002), mat="Mat_Cardboard", bevel=0.010, segments=1)

    # Packing tape strip along top center + wrapping down left and right sides
    mb.add_box(size=(w + 0.016, 0.13, 0.024), center=(0.0, 0.0, h + 0.012), mat="Mat_WarmWall", bevel=0.004, segments=1)
    for sx in (-w * 0.5 - 0.002, w * 0.5 + 0.002):
        mb.add_box(size=(0.024, 0.13, 0.18), center=(sx, 0.0, h - 0.08), mat="Mat_WarmWall", bevel=0.004, segments=1)

    # Stylized coral shipping sticker label on front (-Y)
    mb.add_box(size=(0.22, 0.024, 0.15), center=(0.18, -d * 0.5 - 0.002, h * 0.60), mat="Mat_CoralAccent", bevel=0.005, segments=1)

    return mb.finalize(collection, location=location)


def build_box_cardboard_open(collection, location=(0.0, 0.0, 0.0)):
    """
    Audit-fixed hollow stylized open cardboard box (~0.80m) with 4 open flaps
    physically hinged/embedded directly along the exact top rim of all 4 walls
    (zero floating gap, zero corner clipping, zero non-manifold edges).
    Pivot: bottom-center (0,0,0).
    """
    mb = MeshBuilder("Box_Cardboard_Open")

    w, d, h = 0.80, 0.70, 0.60
    wall = 0.048

    # Bottom floor slab (embedded cleanly with side walls)
    mb.add_box(size=(w - 0.01, d - 0.01, wall + 0.01), center=(0.0, 0.0, (wall + 0.01) * 0.5), mat="Mat_Cardboard", bevel=0.014, segments=2)

    # 4 thick hollow walls overlapping cleanly at all 4 corners
    for sy in (-d * 0.5 + wall * 0.5, d * 0.5 - wall * 0.5):
        mb.add_box(size=(w, wall, h), center=(0.0, sy, h * 0.5), mat="Mat_Cardboard", bevel=0.014, segments=2)
    for sx in (-w * 0.5 + wall * 0.5, w * 0.5 - wall * 0.5):
        mb.add_box(size=(wall, d - wall * 1.2, h), center=(sx, 0.0, h * 0.5), mat="Mat_Cardboard", bevel=0.014, segments=2)

    # 4 open top flaps physically joined along exact wall top rim hinges!
    flap_t = 0.036
    embed = 0.022  # Deep overlap inside wall rim so hinge is 100% solid & seamless
    hinge_z = h - 0.016

    # Front (-Y) and Back (+Y) long flaps
    long_flap_len = d * 0.42
    for sy, angle_deg in ((-1.0, 32.0), (1.0, 42.0)):
        a = math.radians(angle_deg)
        hinge = Vector((0.0, sy * (d * 0.5 - wall * 0.5), hinge_z))
        # Local flap extends from -embed to +long_flap_len along sy*Y
        total_len = long_flap_len + embed
        local_center = Vector((0.0, sy * (long_flap_len - embed) * 0.5, 0.0))
        rot_x = sy * a  # sy=-1 -> -a (tips -Y up to +Z); sy=+1 -> +a (tips +Y up to +Z)
        rot_m = Euler((rot_x, 0.0, 0.0), "XYZ").to_matrix()
        world_center = hinge + (rot_m @ local_center)

        mb.add_box(
            size=(w - wall * 1.6, total_len, flap_t),
            center=world_center,
            rot=(rot_x, 0.0, 0.0),
            mat="Mat_Cardboard",
            bevel=0.010,
            segments=2,
        )
        # Soft rounded cardboard fold crease cylinder directly along the top rim
        mb.add_cylinder(
            radius=wall * 0.46,
            depth=w - wall * 1.5,
            segments=12,
            center=hinge,
            rot=(0.0, math.pi * 0.5, 0.0),
            mat="Mat_Cardboard",
            bevel=0.008,
            bevel_segments=1,
        )

    # Left (-X) and Right (+X) short flaps
    short_flap_len = w * 0.34
    for sx, angle_deg in ((-1.0, 48.0), (1.0, 36.0)):
        a = math.radians(angle_deg)
        hinge = Vector((sx * (w * 0.5 - wall * 0.5), 0.0, hinge_z))
        total_len = short_flap_len + embed
        local_center = Vector((sx * (short_flap_len - embed) * 0.5, 0.0, 0.0))
        rot_y = -sx * a  # sx=-1 -> +a (tips -X up to +Z); sx=+1 -> -a (tips +X up to +Z)
        rot_m = Euler((0.0, rot_y, 0.0), "XYZ").to_matrix()
        world_center = hinge + (rot_m @ local_center)

        mb.add_box(
            size=(total_len, d - wall * 2.2, flap_t),
            center=world_center,
            rot=(0.0, rot_y, 0.0),
            mat="Mat_Cardboard",
            bevel=0.010,
            segments=2,
        )
        mb.add_cylinder(
            radius=wall * 0.46,
            depth=d - wall * 2.0,
            segments=12,
            center=hinge,
            rot=(math.pi * 0.5, 0.0, 0.0),
            mat="Mat_Cardboard",
            bevel=0.008,
            bevel_segments=1,
        )

    # Side tape remnants solidly seated on outer walls
    for sx in (-w * 0.5 - 0.002, w * 0.5 + 0.002):
        mb.add_box(size=(0.022, 0.13, 0.16), center=(sx, 0.0, h - 0.12), mat="Mat_WarmWall", bevel=0.004, segments=1)

    return mb.finalize(collection, location=location)


def build_pallet_wood(collection, location=(0.0, 0.0, 0.0)):
    """
    Chunky clean industrial wooden pallet (1.40m x 1.20m x 0.18m) with deeply
    seated bottom runners, 9 spacer blocks, stringers, and 5 top deck planks.
    Pivot: bottom-center (0,0,0).
    """
    mb = MeshBuilder("Pallet_Wood")

    w, d = 1.40, 1.20
    # 3 bottom runner planks along X
    for sy in (-0.50, 0.0, 0.50):
        mb.add_box(size=(w, 0.16, 0.040), center=(0.0, sy, 0.020), mat="Mat_WoodPallet", bevel=0.01, segments=1)

    # 9 chunky spacer blocks (generous overlap into runners & stringers)
    for sx in (-0.60, 0.0, 0.60):
        for sy in (-0.50, 0.0, 0.50):
            mb.add_box(size=(0.18, 0.16, 0.118), center=(sx, sy, 0.088), mat="Mat_Cardboard", bevel=0.014, segments=2)

    # 3 transverse stringer boards along Y
    for sx in (-0.60, 0.0, 0.60):
        mb.add_box(size=(0.16, d, 0.038), center=(sx, 0.0, 0.142), mat="Mat_WoodPallet", bevel=0.008, segments=1)

    # 5 thick bevelled top deck slats along X
    for sy in (-0.50, -0.25, 0.0, 0.25, 0.50):
        mb.add_box(size=(w, 0.18, 0.042), center=(0.0, sy, 0.168), mat="Mat_WoodPallet", bevel=0.012, segments=2)

    return mb.finalize(collection, location=location)


def build_barrel_industrial(collection, location=(0.0, 0.0, 0.0), body_mat="Mat_BarrelBlue", name="Barrel_Industrial"):
    """
    Stylized chunky industrial metal drum with 2 bold raised rolling hoops,
    recessed top lid, and 2 bung caps. Supports Blue/Orange/Yellow color variants.
    Pivot: bottom-center (0,0,0). Diameter ~0.80m, height 1.16m.
    """
    mb = MeshBuilder(name)

    r = 0.38
    h = 1.14
    mb.add_cylinder(radius=r, depth=h, segments=28, center=(0.0, 0.0, h * 0.5), mat=body_mat, bevel=0.025, bevel_segments=2)

    # 2 prominent raised rolling hoops/ribs in matching painted metal
    for sz in (0.37, 0.77):
        mb.add_torus(
            major_radius=r + 0.010,
            minor_radius=0.032,
            major_segments=28,
            minor_segments=12,
            center=(0.0, 0.0, sz),
            mat=body_mat,
        )

    # Top and bottom heavy chime rims
    mb.add_torus(major_radius=r, minor_radius=0.032, major_segments=28, minor_segments=12, center=(0.0, 0.0, 0.032), mat="Mat_PipeGrey")
    mb.add_torus(major_radius=r, minor_radius=0.034, major_segments=28, minor_segments=12, center=(0.0, 0.0, h - 0.01), mat="Mat_PipeGrey")

    # Recessed top lid disc + 2 threaded bung caps
    mb.add_cylinder(radius=r - 0.02, depth=0.03, segments=24, center=(0.0, 0.0, h - 0.02), mat=body_mat, bevel=0.008, bevel_segments=1)
    mb.add_cylinder(radius=0.062, depth=0.055, segments=12, center=(0.16, -0.08, h + 0.005), mat="Mat_PipeGrey", bevel=0.012, bevel_segments=1)
    mb.add_cylinder(radius=0.040, depth=0.048, segments=12, center=(-0.14, 0.10, h + 0.002), mat="Mat_PipeGrey", bevel=0.01, bevel_segments=1)

    return mb.finalize(collection, location=location)


def build_locker_industrial(collection, location=(0.0, 0.0, 0.0)):
    """
    Detailed chunky factory changing-room locker with short legs, bevelled door
    with recessed relief panel, top & bottom ventilation louvers, U-handle,
    and yellow nameplate frame. Front faces -Y. Pivot: bottom-center (0,0,0).
    """
    mb = MeshBuilder("Locker_Industrial")

    w, d, h = 0.82, 0.62, 2.02
    leg_h = 0.14

    # 4 sturdy dark-metal short feet (embedded +0.03m into cabinet bottom)
    for sx in (-w * 0.5 + 0.10, w * 0.5 - 0.10):
        for sy in (-d * 0.5 + 0.10, d * 0.5 - 0.10):
            mb.add_box(size=(0.10, 0.10, leg_h + 0.03), center=(sx, sy, (leg_h + 0.03) * 0.5), mat="Mat_DarkMetal", bevel=0.018, segments=2)

    # Main chunky cabinet body
    body_z = leg_h + h * 0.5
    mb.add_box(size=(w, d, h), center=(0.0, 0.0, body_z), mat="Mat_IndustrialBlue", bevel=0.035, segments=2)
    # Top sloped/capped trim lid
    mb.add_box(size=(w + 0.04, d + 0.04, 0.07), center=(0.0, 0.0, leg_h + h + 0.02), mat="Mat_DarkMetal", bevel=0.02, segments=2)

    # Door front relief panel (protruding slightly toward -Y with clean dark frame gap)
    front_y = -d * 0.5
    mb.add_box(size=(w - 0.08, 0.03, h - 0.10), center=(0.0, front_y - 0.005, body_z), mat="Mat_DarkMetal", bevel=0.012, segments=1)
    mb.add_box(size=(w - 0.13, 0.045, h - 0.15), center=(0.0, front_y - 0.025, body_z), mat="Mat_IndustrialBlue", bevel=0.022, segments=2)

    # Ventilation louver slots: 4 top slots + 4 bottom slots
    for base_z in (leg_h + h - 0.34, leg_h + 0.26):
        for i in range(4):
            sz = base_z + (i - 1.5) * 0.055
            mb.add_box(size=(0.44, 0.032, 0.028), center=(0.0, front_y - 0.048, sz), mat="Mat_DarkMetal", bevel=0.008, segments=1)

    # Yellow nameplate holder frame at eye level
    mb.add_box(size=(0.28, 0.026, 0.11), center=(0.0, front_y - 0.052, leg_h + h - 0.56), mat="Mat_FactoryYellow", bevel=0.01, segments=1)
    mb.add_box(size=(0.22, 0.028, 0.065), center=(0.0, front_y - 0.055, leg_h + h - 0.56), mat="Mat_WarmWall", bevel=0.005, segments=1)

    # Latch backplate + chunky U-shaped metal door handle on right side (+X)
    hx = w * 0.5 - 0.16
    hz = leg_h + h * 0.52
    mb.add_box(size=(0.09, 0.028, 0.28), center=(hx, front_y - 0.050, hz), mat="Mat_DarkMetal", bevel=0.01, segments=1)
    # Handle grip bar + 2 standoffs
    mb.add_cylinder(radius=0.020, depth=0.18, segments=12, center=(hx, front_y - 0.115, hz), mat="Mat_DarkMetal", bevel=0.006, bevel_segments=1)
    for sz in (hz - 0.075, hz + 0.075):
        mb.add_cylinder(
            radius=0.018,
            depth=0.07,
            segments=10,
            center=(hx, front_y - 0.082, sz),
            rot=(math.pi * 0.5, 0.0, 0.0),
            mat="Mat_DarkMetal",
            bevel=0.005,
            bevel_segments=1,
        )

    # 2 hinge barrels on left edge (-X)
    for sz in (leg_h + 0.42, leg_h + h - 0.42):
        mb.add_cylinder(radius=0.024, depth=0.14, segments=12, center=(-w * 0.5 + 0.04, front_y - 0.025, sz), mat="Mat_DarkMetal", bevel=0.008, bevel_segments=1)

    return mb.finalize(collection, location=location)


def build_shelf_plush_display_unit(collection, location=(0.0, 0.0, 0.0)):
    """
    Modular plushie display shelf unit (1 column x 4 cozy niches, 1.40m pitch x
    0.84m deep x 5.44m tall) sized specifically to house 0.9m x 1.1m x 0.7m
    Plush_DisplayBox units cleanly with ZERO internal or side-by-side coplanar faces!
    Front faces -Y. Pivot: bottom-center (0,0,0).
    """
    mb = MeshBuilder("Shelf_PlushDisplay_Unit")

    # Inset outer width by 0.012m (6mm per side) so side-by-side modular tiling never shares coplanar faces
    w, d, h = 1.388, 0.84, 5.44
    post_w = 0.12

    # 4 vertical blue structural corner posts + dark metal bolted feet (strictly inside w)
    for sx in (-w * 0.5 + post_w * 0.5 + 0.015, w * 0.5 - post_w * 0.5 - 0.015):
        for sy in (-0.355, 0.355):
            mb.add_box(size=(post_w, post_w, h - 0.06), center=(sx, sy, 0.05 + (h - 0.06) * 0.5), mat="Mat_IndustrialBlue", bevel=0.022, segments=2)
            mb.add_box(size=(post_w + 0.03, post_w + 0.03, 0.09), center=(sx, sy, 0.045), mat="Mat_DarkMetal", bevel=0.016, segments=2)

    # Warm cream back wall panel (embeds into rear posts along Y, recessed behind rear faces -> zero coplanarity)
    mb.add_box(size=(w - 0.06, 0.065, h - 0.14), center=(0.0, 0.350, h * 0.5 + 0.02), mat="Mat_WarmWall", bevel=0.014, segments=1)

    # 5 horizontal shelves creating 4 generous niches (deck tops at Z = 0.16, 1.46, 2.76, 4.06, 5.36)
    shelf_center_zs = (0.11, 1.41, 2.71, 4.01, 5.31)
    for sz in shelf_center_zs:
        # Shelf deck (embeds 1cm into fascia & back wall, thinner in Z=0.10 vs fascia 0.13 -> connected & zero coplanarity)
        mb.add_box(size=(w - 0.12, 0.72, 0.10), center=(0.0, 0.0, sz), mat="Mat_WarmWall", bevel=0.018, segments=2)
        # Bold yellow front fascia beam (proud at Y=-0.448 ahead of blue posts Y=-0.415)
        mb.add_box(size=(w, 0.108, 0.13), center=(0.0, -0.394, sz), mat="Mat_FactoryYellow", bevel=0.024, segments=2)

    # Vertical yellow inner cubby side trims (embeds 1cm into fascia top/bottom, recessed 1.5cm behind post front)
    for sx in (-w * 0.5 + 0.155, w * 0.5 - 0.155):
        for r_idx in range(4):
            z_bot = shelf_center_zs[r_idx] + 0.052
            z_top = shelf_center_zs[r_idx + 1] - 0.052
            mb.add_box(size=(0.048, 0.076, z_top - z_bot), center=(sx, -0.362, (z_bot + z_top) * 0.5), mat="Mat_FactoryYellow", bevel=0.014, segments=1)

    # Side horizontal safety bars embedded cleanly 2cm into front & rear posts (narrower X -> zero coplanarity)
    for sx in (-w * 0.5 + post_w * 0.5 + 0.015, w * 0.5 - post_w * 0.5 - 0.015):
        for niche_z in (0.65, 1.95, 3.25, 4.55):
            mb.add_box(size=(0.055, 0.64, 0.060), center=(sx, 0.0, niche_z), mat="Mat_IndustrialBlue", bevel=0.012, segments=1)

    # Top chunky crown cap (embeds 1.5cm over top of pillars & top fascia, proud in Y -> connected & zero coplanarity)
    mb.add_box(size=(w, d + 0.08, 0.085), center=(0.0, -0.01, h - 0.022), mat="Mat_FactoryYellow", bevel=0.022, segments=2)

    bmesh.ops.remove_doubles(mb.bm, verts=mb.bm.verts, dist=0.0005)
    return mb.finalize(collection, location=location)


def build_shelf_plush_display_grid(
    collection,
    num_cols=12,
    col_w=1.40,
    location=(0.0, 0.0, 0.0),
    name="PlushShelf_Col_UnifiedGrid",
):
    """
    Single continuous, Z-fighting-free multi-column Plushie Display Shelf Grid for the Lobby!
    Replaces 12 duplicated side-by-side shelf units with:
      - 13 single vertical blue pillars (front + rear) with bolted feet (ZERO doubled pillars)
      - 5 continuous full-width yellow front fascia beams proud of pillars by 3cm
      - 5 continuous full-width cream shelf decks recessed cleanly between fascia & back wall
      - 1 continuous full-width cream back wall + 1 continuous full-width yellow crown cap
      - Per-niche recessed vertical yellow cubby trims embedded cleanly into shelves & pillars
      - Merge by Distance (remove_doubles) + outward normals + 0 floating islands guaranteed.
    Front faces -Y. Pivot: bottom-center (0, 0, 0).
    """
    mb = MeshBuilder(name)

    total_w = num_cols * col_w
    d, h = 0.84, 5.44
    post_w = 0.13
    shelf_center_zs = (0.11, 1.41, 2.71, 4.01, 5.31)

    # 1. 13 single vertical blue structural pillars (front Y=-0.355 -> front face -0.420; rear Y=+0.355)
    for p_idx in range(num_cols + 1):
        px = -total_w * 0.5 + p_idx * col_w
        for sy in (-0.355, 0.355):
            mb.add_box(
                size=(post_w, post_w, h - 0.06),
                center=(px, sy, 0.05 + (h - 0.06) * 0.5),
                mat="Mat_IndustrialBlue",
                bevel=0.022,
                segments=2,
            )
            mb.add_box(
                size=(0.175, 0.175, 0.09),
                center=(px, sy, 0.045),
                mat="Mat_DarkMetal",
                bevel=0.016,
                segments=2,
            )
        # Side horizontal safety bars embedded cleanly 2cm into front & rear pillars
        for niche_z in (0.65, 1.95, 3.25, 4.55):
            mb.add_box(
                size=(0.055, 0.64, 0.060),
                center=(px, 0.0, niche_z),
                mat="Mat_IndustrialBlue",
                bevel=0.012,
                segments=1,
            )

    # 2. Single continuous warm cream back wall panel (embeds cleanly into rear pillars, recessed inside rear face)
    mb.add_box(
        size=(total_w + 0.02, 0.065, h - 0.14),
        center=(0.0, 0.350, h * 0.5 + 0.02),
        mat="Mat_WarmWall",
        bevel=0.014,
        segments=1,
    )

    # 3. 5 continuous full-width shelf decks + 5 continuous full-width yellow front fascia beams
    for sz in shelf_center_zs:
        # Shelf deck (embeds into fascia & back wall, thinner in Z=0.10 vs fascia 0.13 -> zero coplanarity!)
        mb.add_box(
            size=(total_w - 0.10, 0.72, 0.10),
            center=(0.0, 0.0, sz),
            mat="Mat_WarmWall",
            bevel=0.018,
            segments=2,
        )
        # Continuous yellow front fascia (Y in [-0.450..-0.340], proud 3.0cm ahead of blue pillars!)
        mb.add_box(
            size=(total_w + 0.17, 0.11, 0.13),
            center=(0.0, -0.395, sz),
            mat="Mat_FactoryYellow",
            bevel=0.024,
            segments=2,
        )

    # 4. Per-niche vertical yellow inner cubby accent trims (embedded into fascia top/bottom, recessed at Y=-0.402)
    for col_idx in range(num_cols):
        cx = -total_w * 0.5 + (col_idx + 0.5) * col_w
        for side in (-1.0, 1.0):
            tx = cx + side * (col_w * 0.5 - 0.085)
            for r_idx in range(4):
                z_bot = shelf_center_zs[r_idx] + 0.052
                z_top = shelf_center_zs[r_idx + 1] - 0.052
                mb.add_box(
                    size=(0.048, 0.076, z_top - z_bot),
                    center=(tx, -0.364, (z_bot + z_top) * 0.5),
                    mat="Mat_FactoryYellow",
                    bevel=0.014,
                    segments=1,
                )

    # 5. Single continuous chunky yellow top crown cap (embeds cleanly over top of pillars & fascia, proud in X & Y)
    mb.add_box(
        size=(total_w + 0.24, d + 0.10, 0.085),
        center=(0.0, -0.01, h - 0.022),
        mat="Mat_FactoryYellow",
        bevel=0.022,
        segments=2,
    )

    bmesh.ops.remove_doubles(mb.bm, verts=mb.bm.verts, dist=0.0005)
    return mb.finalize(collection, location=location)


def build_plush_display_box(collection, location=(0.0, 0.0, 0.0), pastel_mat="Mat_PastelPink", name="Plush_DisplayBox"):
    """
    Essential toy-factory plushie retail display box (~0.90m W x 1.10m H x 0.70m D)
    with colorful pastel cutout front window frame, deep hollow interior, separate
    semi-transparent front plastic window (`DisplayBox_Glass`), and interior spawn
    Empty (`Anchor_PlushInside`) — constructed with ZERO coplanar overlaps and
    ZERO floating sub-islands!
    Front faces -Y. Pivot: bottom-center (0,0,0).
    """
    root = _create_empty(name, collection, location=location, display_size=0.4)

    w, d, h = 0.90, 0.70, 1.10
    wall = 0.055
    frame_border = 0.11

    # --- DisplayBox_Body (hollow pastel toy box + warm interior backing, ZERO coplanar faces) ---
    mb = MeshBuilder(f"{name}_Body" if name != "Plush_DisplayBox" else "DisplayBox_Body")

    # Main box body spans Y in [-0.280 .. +0.350] (depth 0.630m), embedding 7mm into the proud front bezel
    body_d = 0.630
    body_cy = 0.035

    # Bottom floor slab (Z: 0.000 .. 0.058)
    mb.add_box(size=(w, body_d, 0.058), center=(0.0, body_cy, 0.029), mat=pastel_mat, bevel=0.018, segments=2)
    # Cozy warm inner pedestal floor mat embedded 6mm into bottom slab (Z: 0.052 .. 0.078)
    mb.add_box(size=(w - wall * 2.0 - 0.006, body_d - wall - 0.012, 0.026), center=(0.0, body_cy - 0.010, 0.065), mat="Mat_WarmWall", bevel=0.006, segments=1)

    # Top roof slab (Z: h - 0.062 .. h)
    mb.add_box(size=(w, body_d, 0.062), center=(0.0, body_cy, h - 0.031), mat=pastel_mat, bevel=0.018, segments=2)
    # Cute rounded top toy-box header tab crest embedded 10mm into top header
    mb.add_box(size=(0.46, 0.052, 0.110), center=(0.0, -d * 0.5 + 0.036, h + 0.042), mat=pastel_mat, bevel=0.022, segments=2)

    # Left & Right outer walls inset 2mm on X and embedded 8mm into bottom & top slabs -> connected & zero coplanarity
    side_h = h - 0.104
    side_cz = 0.052 + side_h * 0.5
    for sx in (-(w - 0.004) * 0.5 + wall * 0.5, (w - 0.004) * 0.5 - wall * 0.5):
        mb.add_box(size=(wall, body_d - 0.004, side_h), center=(sx, body_cy, side_cz), mat=pastel_mat, bevel=0.016, segments=2)

    # Back wall embedded 8mm into side walls & top/bottom slabs, inset 2mm behind +d/2
    mb.add_box(size=(w - wall * 1.4, wall, h - 0.104), center=(0.0, d * 0.5 - wall * 0.5 - 0.002, side_cz), mat=pastel_mat, bevel=0.014, segments=2)
    # Warm cream inner backdrop embedded 6mm into back wall inner face
    mb.add_box(size=(w - wall * 2.0 - 0.012, 0.026, side_h - 0.024), center=(0.0, d * 0.5 - wall - 0.009, side_cz), mat="Mat_WarmWall", bevel=0.006, segments=1)

    # Front cutout window bezel (chunky proud lip: +14mm wider in X, Y in [-0.355 .. -0.273], ZERO coplanar overlap!)
    fy = -d * 0.5 + 0.036
    sill_h = 0.145
    head_h = 0.135
    # Bottom sill & top header bars
    mb.add_box(size=(w + 0.014, 0.082, sill_h), center=(0.0, fy, sill_h * 0.5), mat=pastel_mat, bevel=0.022, segments=2)
    mb.add_box(size=(w + 0.014, 0.082, head_h), center=(0.0, fy, h - head_h * 0.5), mat=pastel_mat, bevel=0.022, segments=2)
    # Left & right front window frame pillars embedded 10mm into sill & header, recessed 3mm in Y
    pillar_h = h - sill_h - head_h + 0.020
    pillar_cz = sill_h - 0.010 + pillar_h * 0.5
    for sx in (-(w + 0.008) * 0.5 + frame_border * 0.5, (w + 0.008) * 0.5 - frame_border * 0.5):
        mb.add_box(size=(frame_border, 0.074, pillar_h), center=(sx, fy, pillar_cz), mat=pastel_mat, bevel=0.020, segments=2)

    # Subtle yellow toy-label badge embedded 6mm into front bottom sill, proud 16mm forward
    mb.add_box(size=(0.34, 0.024, 0.072), center=(0.0, -d * 0.5 - 0.008, 0.074), mat="Mat_FactoryYellow", bevel=0.009, segments=1)

    bmesh.ops.remove_doubles(mb.bm, verts=mb.bm.verts, dist=0.0005)
    body_obj = mb.finalize(collection, location=(0.0, 0.0, 0.0))
    body_obj.parent = root

    # --- DisplayBox_Glass (separate thin semi-transparent plastic window pane strictly inside opening) ---
    mb_g = MeshBuilder(f"{name}_Glass" if name != "Plush_DisplayBox" else "DisplayBox_Glass")
    win_w = w - frame_border * 1.85
    win_h = h - sill_h - head_h - 0.016
    mb_g.add_box(
        size=(win_w, 0.010, win_h),
        center=(0.0, -d * 0.5 + 0.056, pillar_cz),
        mat="Mat_ClearPlastic",
        bevel=0.002,
        segments=1,
    )
    glass_obj = mb_g.finalize(collection, location=(0.0, 0.0, 0.0))
    glass_obj.parent = root

    # --- Anchor_PlushInside (Empty centered on interior base floor for Unity plushie spawn) ---
    _create_empty(
        "Anchor_PlushInside",
        collection,
        location=(0.0, 0.02, 0.078),
        parent=root,
        display_size=0.25,
    )

    return root


def build_coin_arcade_giant(collection, location=(0.0, 0.0, 0.0)):
    """
    Giant chunky golden arcade coin standing upright (diameter 1.10m, thickness 0.20m)
    with raised outer rim, recessed faces, and embossed 5-point star emblem on both sides.
    Pivot: bottom-center (0,0,0).
    """
    mb = MeshBuilder("Coin_Arcade_Giant")
    rot_y = (math.pi * 0.5, 0.0, 0.0)
    r = 0.55
    cz = r

    # Main coin core disc
    mb.add_cylinder(radius=r - 0.02, depth=0.14, segments=32, center=(0.0, 0.0, cz), rot=rot_y, mat="Mat_GoldCoin", bevel=0.02, bevel_segments=2)
    # Chunky raised bevelled outer rim ring
    mb.add_hollow_cylinder(outer_radius=r, inner_radius=r - 0.095, depth=0.20, segments=32, center=(0.0, 0.0, cz), rot=rot_y, mat="Mat_GoldCoin", bevel=0.026, bevel_segments=2)

    # 16 decorative edge coin notches around outer edge
    for i in range(16):
        a = 2.0 * math.pi * i / 16
        mb.add_box(
            size=(0.04, 0.13, 0.055),
            center=((r - 0.005) * math.cos(a), 0.0, cz + (r - 0.005) * math.sin(a)),
            rot=(0.0, -a, 0.0),
            mat="Mat_FactoryYellow",
            bevel=0.01,
            segments=1,
        )

    # Embossed 5-point cartoon star emblem on both front (-Y) and back (+Y) faces
    star_pts = []
    for i in range(10):
        ang = math.pi * 0.5 + i * (math.pi / 5.0)
        rad = 0.29 if i % 2 == 0 else 0.13
        star_pts.append((rad * math.cos(ang), rad * math.sin(ang)))

    for sy in (-0.082, 0.082):
        mb.add_extruded_profile(
            star_pts,
            depth=0.045,
            center=(0.0, sy, cz),
            mat="Mat_FactoryYellow",
            bevel=0.012,
            bevel_segments=2,
            axis="Y",
        )

    return mb.finalize(collection, location=location)


def build_foam_block_soft(collection, location=(0.0, 0.0, 0.0)):
    """
    Soft, heavily-rounded chunky foam pit cube (1.0m x 1.0m x 1.0m) with
    pillowed bevels and stitched contrasting side panels. Pivot: bottom-center (0,0,0).
    """
    mb = MeshBuilder("Foam_Block_Soft")

    # Main soft heavily bevelled foam block body
    mb.add_box(size=(1.00, 1.00, 1.00), center=(0.0, 0.0, 0.50), mat="Mat_CoralAccent", bevel=0.14, segments=4)

    # Soft slightly raised stitched accent cushion pads on all 6 faces
    pad_t = 0.035
    pad_s = 0.62
    for sx in (-0.50, 0.50):
        mb.add_box(size=(pad_t, pad_s, pad_s), center=(sx, 0.0, 0.50), mat="Mat_FactoryYellow", bevel=0.016, segments=2)
    for sy in (-0.50, 0.50):
        mb.add_box(size=(pad_s, pad_t, pad_s), center=(0.0, sy, 0.50), mat="Mat_FactoryYellow", bevel=0.016, segments=2)
    mb.add_box(size=(pad_s, pad_s, pad_t), center=(0.0, 0.0, 1.00), mat="Mat_FactoryYellow", bevel=0.016, segments=2)

    return mb.finalize(collection, location=location)


def build_all(collection, row_y=18.0, spacing_x=5.0):
    """Build all Factory_Props assets arranged cleanly along a showcase row."""
    builders = [
        build_box_cardboard_closed,
        build_box_cardboard_open,
        build_pallet_wood,
        build_barrel_industrial,
        build_locker_industrial,
        build_shelf_plush_display_unit,
        build_plush_display_box,
        build_coin_arcade_giant,
        build_foam_block_soft,
    ]
    assets = []
    for idx, fn in enumerate(builders):
        obj = fn(collection, location=(idx * spacing_x, row_y, 0.0))
        assets.append(obj)
    return assets
