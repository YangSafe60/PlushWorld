"""
PlushWorld_FactoryKit — Map 1: "A Máquina de Garra" + Full "PlushWorld_ArcadeHall"
==================================================================================
Run headlessly via Blender:
  blender --background --python Art/PlushWorld_FactoryKit/assemble_claw_machine.py

Assembles the full stylized 20m (X) x 18m (Y) x 9m (Z) playable Claw Machine arena
centered inside the complete 56m x 48m x 14m 90s Retro Arcade Hall backdrop
(`ArcadeHall_Backdrop` — purely visual, separate Collection & root Empty so Unity
can disable/omit colliders cleanly):
  - 90s retro patterned arcade carpet floor (Arcade_Carpet_90s.png)
  - 4 deep purple striped walls (#3B254D + pink/white/coral luminous stripes)
  - Blue structural pillars (#2B6A94) w/ pink pennant banners, blue/yellow ceiling
    trusses, hanging lamps & colorful festive String_Lights along all 4 walls
  - EAST (Prizes Zone): Arcade_PrizeCounter_Complete w/ balloons + PRIZES / PRÉMIOS,
    TICKETS, PLAY, TOKENS, WIN!, cabinets, mini claws, DanceMachine & 2x Pinball
  - NORTH (Action & Claws): HIGH SCORE, PLAY, SPEED, SHOOT, 2x MotoRacer (red/blue),
    colorful upright cabinets & 3x MiniClaw (yellow/blue)
  - SOUTH (Main Entrance): Arcade_Entrance_Doors + WELCOME TO THE ARCADE, SNACKS,
    PINBALL ALLEY, EXIT / SAÍDA & symmetrical colorful cabinet rows
  - WEST (Games & Tickets): HOOPS, tilted TICKETS, SKEE-BALL, 2x AirHockey,
    PrizeWheel, 3x TicketKiosk & 3x SkeeBall_Lane

Outputs:
  - Blender/PlushWorld_ClawMachine_Final.blend
  - Assets/Models/Maps/Map_TheClawMachine_Final.fbx
  - Blender/renders/ClawMachine_WithArcade_Inside.png
  - Blender/renders/ArcadeHall_Overview.png
"""

import math
import os
import sys
import bpy
from mathutils import Vector

SCRIPT_DIR = os.path.dirname(os.path.abspath(__file__))
PROJECT_ROOT = os.path.abspath(os.path.join(SCRIPT_DIR, "..", ".."))
if SCRIPT_DIR not in sys.path:
    sys.path.insert(0, SCRIPT_DIR)

from modules import kit_core
from modules import arcade_hall
from modules.claw_machine import (
    HOLE_CX,
    HOLE_CY,
    HOLE_Y1,
)

KIT_BLEND_PATH = os.path.join(PROJECT_ROOT, "Blender", "Kit", "PlushWorld_AssetKit.blend")
BLENDER_OUT_DIR = os.path.join(PROJECT_ROOT, "Blender", "Maps")
MAP_BLEND_PATH = os.path.join(BLENDER_OUT_DIR, "PlushWorld_ClawMachine_Final.blend")
MAP_FBX_PATH = os.path.join(PROJECT_ROOT, "Assets", "Models", "Maps", "Map_TheClawMachine_Final.fbx")
RENDER_DIR = os.path.join(PROJECT_ROOT, "Blender", "Renders")


def clear_scene():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    scene = bpy.context.scene
    scene.unit_settings.system = "METRIC"
    scene.unit_settings.scale_length = 1.0


def ensure_collection(name, parent=None):
    col = bpy.data.collections.get(name)
    if col is None:
        col = bpy.data.collections.new(name)
        if parent is None:
            bpy.context.scene.collection.children.link(col)
        else:
            parent.children.link(col)
    return col


def create_empty(name, collection, location=(0.0, 0.0, 0.0), rot_deg=(0.0, 0.0, 0.0), parent=None, display_size=0.45):
    e = bpy.data.objects.new(name, None)
    e.empty_display_type = "ARROWS"
    e.empty_display_size = display_size
    e.location = Vector(location)
    e.rotation_euler = tuple(math.radians(a) for a in rot_deg)
    collection.objects.link(e)
    if parent is not None:
        e.parent = parent
    return e


def append_kit_prototypes():
    """Load all kit prototypes from PlushWorld_AssetKit.blend & ensure URP palette + carpet texture."""
    if not os.path.exists(KIT_BLEND_PATH):
        raise FileNotFoundError(f"Master kit not found: {KIT_BLEND_PATH}")

    asset_collections = [
        "Architecture",
        "Lighting_Signage",
        "Gameplay_Interactive",
        "Factory_Props",
        "Props",
        "ClawMachine",
        "Arcade_Backdrop_Kit",
    ]
    with bpy.data.libraries.load(KIT_BLEND_PATH, link=False) as (data_from, data_to):
        data_to.collections = [c for c in asset_collections if c in data_from.collections]

    kit_core.ensure_palette_materials()
    arcade_hall.ensure_arcade_carpet_texture(PROJECT_ROOT)

    proto_map = {}
    for col in data_to.collections:
        if col is None:
            continue
        for obj in col.objects:
            orig_name = obj.name
            obj["_orig_name"] = orig_name
            obj.name = f"__proto__{orig_name}"
            if obj.parent is None:
                proto_map[orig_name] = obj
    return proto_map


def create_material_variants(mesh_data, prefix, source_mat_prefix, mat_names):
    """Clone mesh datablock per color variant so Unity FBX preserves every color cleanly."""
    variants = {}
    for mat_name in mat_names:
        mat = bpy.data.materials.get(mat_name)
        assert mat is not None, f"Material '{mat_name}' missing!"
        mcopy = mesh_data.copy()
        mcopy.name = f"{prefix}_{mat_name.replace('Mat_', '')}"
        for idx, m in enumerate(mcopy.materials):
            if m and m.name.startswith(source_mat_prefix):
                mcopy.materials[idx] = mat
        variants[mat_name] = mcopy
    return variants


PRESERVE_CHILD_NAMES = {
    "ClawMachine_Floor",
    "Prize_Drop_Chute",
    "ClawMachine_Frame_Main",
    "ClawMachine_Glass",
    "ClawMachine_SouthWall",
    "ClawMachine_SouthGlass",
    "Gantry_Bridge_Y",
    "Gantry_Trolley_X",
    "Claw_Cable",
    "Claw_Head_Giant",
    "Claw_Prong_1",
    "Claw_Prong_2",
    "Claw_Prong_3",
}


def place_asset(
    proto_map,
    asset_name,
    target_col,
    location=(0.0, 0.0, 0.0),
    rot_deg=(0.0, 0.0, 0.0),
    label=None,
    mesh_override_map=None,
    parent=None,
):
    """Instantiate a kit prototype preserving exact hierarchy, pivots, Scale=(1,1,1), & Anchor_*."""
    proto_root = proto_map.get(asset_name)
    if proto_root is None:
        raise KeyError(f"Prototype '{asset_name}' not found in PlushWorld_AssetKit.blend")

    def _clone_tree(src, parent_new=None, is_root=False):
        orig_src_name = src.get("_orig_name", src.name)
        dup = src.copy()
        if "_orig_name" in dup:
            del dup["_orig_name"]
        if src.data is not None:
            if mesh_override_map and orig_src_name in mesh_override_map:
                dup.data = mesh_override_map[orig_src_name]
            else:
                dup.data = src.data

        if is_root and label:
            dup.name = label
        elif orig_src_name.startswith("Anchor_") or orig_src_name in PRESERVE_CHILD_NAMES:
            dup.name = orig_src_name
        else:
            dup.name = f"{label}_{orig_src_name}" if label else f"{orig_src_name}_inst"

        target_col.objects.link(dup)
        if parent_new is not None:
            dup.parent = parent_new
            dup.matrix_parent_inverse = src.matrix_parent_inverse.copy()
            dup.location = src.location.copy()
            dup.rotation_euler = src.rotation_euler.copy()
            dup.scale = Vector((1.0, 1.0, 1.0))
        else:
            dup.location = Vector(location)
            dup.rotation_euler = tuple(math.radians(a) for a in rot_deg)
            dup.scale = Vector((1.0, 1.0, 1.0))
            if parent is not None:
                dup.parent = parent

        for child in src.children:
            _clone_tree(child, parent_new=dup, is_root=False)
        return dup

    return _clone_tree(proto_root, parent_new=None, is_root=True)


def build_chute_barrier_hoop(name, collection, location):
    """Low chunky yellow tubular barrier hoop (1.22m x 0.78m) along North edge of Prize_Drop_Chute."""
    mb = kit_core.MeshBuilder(name)
    w, h = 1.22, 0.78
    rot_x = (0.0, math.pi * 0.5, 0.0)
    for sx in (-w * 0.5, w * 0.5):
        mb.add_cylinder(radius=0.052, depth=h - 0.06, segments=16, center=(sx, 0.0, (h - 0.06) * 0.5 + 0.04), mat="Mat_ClawYellow", bevel=0.012, bevel_segments=1)
        mb.add_box(size=(0.18, 0.18, 0.06), center=(sx, 0.0, 0.03), mat="Mat_DarkMetal", bevel=0.015, segments=2)
        mb.add_sphere(radius=0.062, u_segments=14, v_segments=10, center=(sx, 0.0, h), mat="Mat_ClawYellow")
    mb.add_cylinder(radius=0.055, depth=w, segments=16, center=(0.0, 0.0, h), rot=rot_x, mat="Mat_ClawYellow", bevel=0.012, bevel_segments=1)
    mb.add_cylinder(radius=0.038, depth=w - 0.04, segments=14, center=(0.0, 0.0, h * 0.50), rot=rot_x, mat="Mat_ClawYellow", bevel=0.01, bevel_segments=1)
    return mb.finalize(collection, location=location)


# ---------------------------------------------------------------------------
# Phase 2: Full 4-Sided PlushWorld_ArcadeHall Backdrop (56m x 48m x 14m)
# ---------------------------------------------------------------------------

def assemble_arcade_hall_backdrop(proto_map, col_backdrop, col_ceil_cut):
    """
    Surrounds Map_TheClawMachine (20m x 18m x 9m) on all 4 glass sides with the
    complete 56m (X: -28..+28) x 48m (Y: -24..+24) x 14m (Z: -1.4..+12.6)
    90s Retro Arcade Hall. Everything is parented under Empty `ArcadeHall_Backdrop`
    for 1-click collider exclusion in Unity!
    """
    backdrop_root = create_empty("ArcadeHall_Backdrop", col_backdrop, location=(0.0, 0.0, 0.0), display_size=1.2)
    z0 = -1.40  # Hall carpet floor elevation (matches bottom of Claw Machine plinth!)

    # --- Material Variants for colorful cabinets, mini claws, moto racers & neon signs ---
    cab_mats = ["Mat_ArcadeCabRed", "Mat_ArcadeCabBlue", "Mat_ArcadeCabYellow", "Mat_ArcadeCabPurple"]
    cab_variants = create_material_variants(proto_map["Arcade_Cabinet_Upright"].data, "CabUp", "Mat_ArcadeCabRed", cab_mats)

    claw_variants = create_material_variants(
        proto_map["Arcade_MiniClaw"].data, "MiniClaw", "Mat_ArcadeCabYellow", ["Mat_ArcadeCabYellow", "Mat_ArcadeCabBlue"]
    )
    moto_variants = create_material_variants(
        proto_map["Arcade_MotoRacer"].data, "Moto", "Mat_ArcadeCabRed", ["Mat_ArcadeCabRed", "Mat_ArcadeCabBlue"]
    )
    kiosk_variants = create_material_variants(
        proto_map["Arcade_TicketKiosk"].data, "Kiosk", "Mat_ArcadeCabBlue", ["Mat_ChuteMetal", "Mat_ArcadeCabTeal", "Mat_NeonOrange"]
    )
    neon_colors = [
        "Mat_NeonYellow", "Mat_NeonPurple", "Mat_NeonGreen", "Mat_NeonBlue",
        "Mat_NeonPink", "Mat_NeonCyan", "Mat_NeonOrange",
    ]
    neon_variants = create_material_variants(proto_map["Neon_Sign_Rect"].data, "NeonRect", "Mat_NeonYellow", neon_colors)

    def place_bg(asset_name, loc, rot=(0, 0, 0), label=None, override=None, col=col_backdrop):
        return place_asset(proto_map, asset_name, col, loc, rot, label=label, mesh_override_map=override, parent=backdrop_root)

    # ------------------------------------------------------------------
    # 1. 90s RETRO ARCADE CARPET FLOOR (7 x 6 tiles of 8m = 56m x 48m)
    # ------------------------------------------------------------------
    xs_floor = (-24.0, -16.0, -8.0, 0.0, 8.0, 16.0, 24.0)
    ys_floor = (-20.0, -12.0, -4.0, 4.0, 12.0, 20.0)
    for ix, fx in enumerate(xs_floor):
        for iy, fy in enumerate(ys_floor):
            place_bg("Arcade_Carpet_Floor", (fx, fy, z0), label=f"ArcadeCarpet_{ix}_{iy}")

    # ------------------------------------------------------------------
    # 2. 4 DEEP PURPLE STRIPED WALLS (56m x 48m, H = 14m)
    # ------------------------------------------------------------------
    # North (+24.0) & South (-24.0): 7 panels each
    for i, wx in enumerate(xs_floor):
        place_bg("Arcade_Wall_Panel", (wx, 24.0, z0), (0, 0, 0), label=f"ArcadeWall_North_{i+1}")
        # South wall leaves center panel (X=0) for Entrance Doors backdrop framing
        place_bg("Arcade_Wall_Panel", (wx, -24.0, z0), (0, 0, 180), label=f"ArcadeWall_South_{i+1}")
    # East (+28.0) & West (-28.0): 6 panels each
    for i, wy in enumerate(ys_floor):
        place_bg("Arcade_Wall_Panel", (28.0, wy, z0), (0, 0, -90), label=f"ArcadeWall_East_{i+1}")
        place_bg("Arcade_Wall_Panel", (-28.0, wy, z0), (0, 0, 90), label=f"ArcadeWall_West_{i+1}")

    # Dark closed ceiling roof deck (in `ArcadeHall_CeilingCutaway` for Overview render)
    mb_roof = kit_core.MeshBuilder("ArcadeHall_CeilingDeck")
    mb_roof.add_box(size=(57.0, 49.0, 0.40), center=(0.0, 0.0, z0 + 14.15), mat="Mat_ArcadeCeilingDark", bevel=0.04, segments=1)
    roof_obj = mb_roof.finalize(col_ceil_cut, location=(0.0, 0.0, 0.0))
    roof_obj.parent = backdrop_root

    # ------------------------------------------------------------------
    # 3. BLUE PILLARS (W/ PINK BANNERS), BLUE/YELLOW TRUSSES, LAMPS & STRING LIGHTS
    # ------------------------------------------------------------------
    # Structural grid of blue pillars along walkways (never overlapping Claw Machine!)
    pillar_coords = [
        # Perimeter wall pilasters
        (-27.2, 16.0, 90), (-27.2, 6.0, 90), (-27.2, -6.0, 90), (-27.2, -16.0, 90),
        (27.2, 16.0, -90), (27.2, 6.0, -90), (27.2, -6.0, -90), (27.2, -16.0, -90),
        (-16.0, 23.2, 0), (-6.0, 23.2, 0), (6.0, 23.2, 0), (16.0, 23.2, 0),
        (-16.0, -23.2, 180), (-6.0, -23.2, 180), (6.0, -23.2, 180), (16.0, -23.2, 180),
        # Free-standing aisle columns framing the arcade bays (exact reference look!)
        (-18.0, 14.0, 0), (-18.0, -14.0, 180),
        (18.0, 14.0, 0), (18.0, -14.0, 180),
        (18.0, 5.5, -90), (18.0, -5.5, -90),
        (-18.0, 5.5, 90), (-18.0, -5.5, 90),
    ]
    for idx, (px, py, yaw) in enumerate(pillar_coords):
        place_bg("Arcade_Pillar_Blue", (px, py, z0), (0, 0, yaw), label=f"ArcadePillar_{idx+1:02d}")

    # Overhead Blue & Yellow Ceiling Trusses (at Z = 10.6m)
    truss_z = z0 + 11.40  # Z = 10.0m (above the 9m Claw Machine!)
    for ty in (-14.0, -5.5, 5.5, 14.0):
        for tx in (-24.0, -16.0, -8.0, 0.0, 8.0, 16.0, 24.0):
            # Keep trusses over outer arcade walkways clean for top-down overview, or full grid in col_ceil_cut
            tcol = col_ceil_cut if (-11.0 < tx < 11.0 and -10.0 < ty < 10.0) else col_backdrop
            place_bg("Arcade_Truss_BlueYellow", (tx, ty, truss_z), (0, 0, 0), label=f"Truss_X_{int(tx)}_{int(ty)}", col=tcol)
    for tx in (-18.0, 18.0):
        for ty in (-20.0, -12.0, -4.0, 4.0, 12.0, 20.0):
            place_bg("Arcade_Truss_BlueYellow", (tx, ty, truss_z), (0, 0, 90), label=f"Truss_Y_{int(tx)}_{int(ty)}")

    # Hanging Industrial Pendant Lamps suspended from outer arcade trusses
    lamp_z = truss_z - 0.65
    for lx, ly in (
        (21.5, 0.0), (21.5, 10.5), (21.5, -10.5),
        (-21.5, 0.0), (-21.5, 10.5), (-21.5, -10.5),
        (0.0, 18.5), (-12.0, 18.5), (12.0, 18.5),
        (0.0, -18.5), (-12.0, -18.5), (12.0, -18.5),
    ):
        place_bg("Lamp_Industrial_Hanging", (lx, ly, lamp_z), (0, 0, 0), label=f"ArcadeLamp_{int(lx)}_{int(ly)}")

    # Festive Colorful String_Lights draped along all 4 upper purple walls (Z = 6.2m)
    sl_z = z0 + 7.60
    for sx in (-20.0, -12.0, -4.0, 4.0, 12.0, 20.0):
        place_bg("String_Lights", (sx, 23.4, sl_z), (0, 0, 0), label=f"StringLights_N_{int(sx)}")
        place_bg("String_Lights", (sx, -23.4, sl_z), (0, 0, 180), label=f"StringLights_S_{int(sx)}")
    for sy in (-16.0, -8.0, 0.0, 8.0, 16.0):
        place_bg("String_Lights", (27.4, sy, sl_z), (0, 0, -90), label=f"StringLights_E_{int(sy)}")
        place_bg("String_Lights", (-27.4, sy, sl_z), (0, 0, 90), label=f"StringLights_W_{int(sy)}")

    # ------------------------------------------------------------------
    # 4. LADO ESTE (DIREITA, X = +27.5) — ZONA DE PRÉMIOS (Ref Image 1)
    # ------------------------------------------------------------------
    # Hero Curved Pink/White Striped Prize Counter w/ Balloons + PRIZES / PRÉMIOS neon
    place_bg("Arcade_PrizeCounter_Complete", (25.2, 0.0, z0), (0, 0, -90), label="East_PrizeCounter_Complete")
    place_bg("Neon_Sign_Rect", (27.45, 0.0, z0 + 5.20), (0, 0, -90), label="Neon_Sign_PRIZES_PREMIOS", override={"Neon_Sign_Rect": neon_variants["Mat_NeonYellow"]})

    # Side Neon Signs: TICKETS (tilted), PLAY (purple), TOKENS (green), WIN! (starburst)
    place_bg("Neon_Sign_Ticket", (27.45, -18.0, z0 + 4.75), (0, 0, -90), label="Neon_Sign_TICKETS_East")
    place_bg("Neon_Sign_Rect", (27.45, -10.5, z0 + 4.75), (0, 0, -90), label="Neon_Sign_PLAY_East", override={"Neon_Sign_Rect": neon_variants["Mat_NeonPurple"]})
    place_bg("Neon_Sign_Rect", (27.45, 10.5, z0 + 4.75), (0, 0, -90), label="Neon_Sign_TOKENS", override={"Neon_Sign_Rect": neon_variants["Mat_NeonGreen"]})
    place_bg("Neon_Sign_WinStar", (27.45, 18.0, z0 + 4.75), (0, 0, -90), label="Neon_Sign_WIN")

    # South-East wall: Row of colorful Arcade_Cabinet_Upright + DanceMachine in foreground
    for i, (cy, cm) in enumerate((
        (-19.5, "Mat_ArcadeCabBlue"),
        (-17.8, "Mat_ArcadeCabPurple"),
        (-12.2, "Mat_ArcadeCabYellow"),
        (-10.5, "Mat_ArcadeCabRed"),
        (-8.8, "Mat_ArcadeCabBlue"),
    )):
        place_bg("Arcade_Cabinet_Upright", (26.6, cy, z0), (0, 0, -90), label=f"East_Cab_{i+1}", override={"Arcade_Cabinet_Upright": cab_variants[cm]})
    place_bg("Arcade_DanceMachine", (19.6, -9.8, z0), (0, 0, -68), label="East_DanceMachine")

    # North-East wall: Row of MiniClaw machines + 2x Pinball tables angled in foreground
    for i, (cy, cm) in enumerate((
        (9.2, "Mat_ArcadeCabYellow"),
        (11.1, "Mat_ArcadeCabBlue"),
        (13.0, "Mat_ArcadeCabYellow"),
        (17.8, "Mat_ArcadeCabBlue"),
    )):
        place_bg("Arcade_MiniClaw", (26.4, cy, z0), (0, 0, -90), label=f"East_MiniClaw_{i+1}", override={"Arcade_MiniClaw": claw_variants[cm]})
    place_bg("Arcade_Pinball", (20.2, 8.6, z0), (0, 0, -108), label="East_Pinball_1")
    place_bg("Arcade_Pinball", (20.2, 11.2, z0), (0, 0, -108), label="East_Pinball_2")
    place_bg("Arcade_Cabinet_Upright", (19.8, 14.0, z0), (0, 0, -110), label="East_Cab_SideYellow", override={"Arcade_Cabinet_Upright": cab_variants["Mat_ArcadeCabYellow"]})

    # ------------------------------------------------------------------
    # 5. LADO NORTE (FUNDO, Y = +23.5) — ZONA DE AÇÃO E GARRAS (Ref Image 2)
    # ------------------------------------------------------------------
    place_bg("Neon_Sign_Rect", (-18.5, 23.45, z0 + 4.75), (0, 0, 0), label="Neon_Sign_HIGH_SCORE", override={"Neon_Sign_Rect": neon_variants["Mat_NeonCyan"]})
    place_bg("Neon_Sign_Rect", (-3.2, 23.45, z0 + 4.75), (0, 0, 0), label="Neon_Sign_PLAY_North", override={"Neon_Sign_Rect": neon_variants["Mat_NeonPurple"]})
    place_bg("Neon_Sign_Rect", (3.2, 23.45, z0 + 4.75), (0, 0, 0), label="Neon_Sign_SPEED", override={"Neon_Sign_Rect": neon_variants["Mat_NeonOrange"]})
    place_bg("Neon_Sign_Rect", (13.5, 23.45, z0 + 4.75), (0, 0, 0), label="Neon_Sign_SHOOT", override={"Neon_Sign_Rect": neon_variants["Mat_NeonBlue"]})

    # North-West: 2x Arcade_MotoRacer (red & blue!) + cabinets behind
    place_bg("Arcade_MotoRacer", (-15.2, 18.6, z0), (0, 0, -18), label="North_MotoRacer_Red", override={"Arcade_MotoRacer": moto_variants["Mat_ArcadeCabRed"]})
    place_bg("Arcade_MotoRacer", (-12.4, 18.6, z0), (0, 0, -18), label="North_MotoRacer_Blue", override={"Arcade_MotoRacer": moto_variants["Mat_ArcadeCabBlue"]})
    for i, (cx, cm) in enumerate(((-20.5, "Mat_ArcadeCabYellow"), (-18.8, "Mat_ArcadeCabRed"), (-17.1, "Mat_ArcadeCabPurple"))):
        place_bg("Arcade_Cabinet_Upright", (cx, 22.6, z0), (0, 0, 0), label=f"North_CabLeft_{i+1}", override={"Arcade_Cabinet_Upright": cab_variants[cm]})

    # North-Center: Row of colorful Arcade_Cabinet_Upright
    for i, (cx, cm) in enumerate((
        (-4.5, "Mat_ArcadeCabRed"),
        (-2.8, "Mat_ArcadeCabBlue"),
        (-1.1, "Mat_ArcadeCabPurple"),
        (0.6, "Mat_ArcadeCabYellow"),
        (2.3, "Mat_ArcadeCabRed"),
        (4.0, "Mat_ArcadeCabBlue"),
    )):
        place_bg("Arcade_Cabinet_Upright", (cx, 22.6, z0), (0, 0, 0), label=f"North_CabMid_{i+1}", override={"Arcade_Cabinet_Upright": cab_variants[cm]})

    # North-East: 3x Arcade_MiniClaw (yellow & blue!) prominently visible through North glass
    for i, (cx, cm) in enumerate((
        (11.0, "Mat_ArcadeCabYellow"),
        (13.2, "Mat_ArcadeCabBlue"),
        (15.4, "Mat_ArcadeCabYellow"),
    )):
        place_bg("Arcade_MiniClaw", (cx, 19.8, z0), (0, 0, 0), label=f"North_MiniClaw_{i+1}", override={"Arcade_MiniClaw": claw_variants[cm]})

    # ------------------------------------------------------------------
    # 6. LADO SUL (ENTRADA PRINCIPAL, Y = -23.5) — (Ref Image 3)
    # ------------------------------------------------------------------
    place_bg("Arcade_Entrance_Doors", (0.0, -23.4, z0), (0, 0, 180), label="South_Entrance_Doors")
    place_bg("Neon_Sign_Welcome", (0.0, -23.35, z0 + 5.20), (0, 0, 180), label="Neon_Sign_WELCOME_TO_THE_ARCADE")
    place_bg("Neon_Sign_Rect", (-18.5, -23.45, z0 + 4.75), (0, 0, 180), label="Neon_Sign_SNACKS", override={"Neon_Sign_Rect": neon_variants["Mat_NeonPink"]})
    place_bg("Neon_Sign_Rect", (-10.5, -23.45, z0 + 4.75), (0, 0, 180), label="Neon_Sign_PINBALL_ALLEY", override={"Neon_Sign_Rect": neon_variants["Mat_NeonPurple"]})
    place_bg("Neon_Sign_Rect", (11.5, -23.45, z0 + 4.75), (0, 0, 180), label="Neon_Sign_EXIT_SAIDA", override={"Neon_Sign_Rect": neon_variants["Mat_NeonGreen"]})

    # Symmetrical colorful upright cabinet rows flanking the main entrance doors
    for i, (cx, cm) in enumerate((
        (-19.8, "Mat_ArcadeCabYellow"),
        (-18.1, "Mat_ArcadeCabRed"),
        (-12.2, "Mat_ArcadeCabPurple"),
        (-10.5, "Mat_ArcadeCabBlue"),
        (-8.8, "Mat_ArcadeCabYellow"),
        (8.8, "Mat_ArcadeCabRed"),
        (10.5, "Mat_ArcadeCabPurple"),
        (12.2, "Mat_ArcadeCabYellow"),
        (18.1, "Mat_ArcadeCabBlue"),
        (19.8, "Mat_ArcadeCabRed"),
    )):
        place_bg("Arcade_Cabinet_Upright", (cx, -22.6, z0), (0, 0, 180), label=f"South_Cab_{i+1:02d}", override={"Arcade_Cabinet_Upright": cab_variants[cm]})

    # ------------------------------------------------------------------
    # 7. LADO OESTE (ESQUERDA, X = -27.5) — JOGOS E BILHETES (Ref Image 4)
    # ------------------------------------------------------------------
    place_bg("Neon_Sign_Rect", (-27.45, -12.0, z0 + 4.75), (0, 0, 90), label="Neon_Sign_HOOPS", override={"Neon_Sign_Rect": neon_variants["Mat_NeonGreen"]})
    place_bg("Neon_Sign_Ticket", (-27.45, 0.0, z0 + 4.75), (0, 0, 90), label="Neon_Sign_TICKETS_West")
    place_bg("Neon_Sign_Rect", (-27.45, 12.0, z0 + 4.75), (0, 0, 90), label="Neon_Sign_SKEE_BALL", override={"Neon_Sign_Rect": neon_variants["Mat_NeonBlue"]})

    # South-West: 2x AirHockey tables + colorful cabinets
    place_bg("Arcade_AirHockey", (-20.4, -10.8, z0), (0, 0, 90), label="West_AirHockey_1")
    place_bg("Arcade_AirHockey", (-20.4, -14.2, z0), (0, 0, 90), label="West_AirHockey_2")
    for i, (cy, cm) in enumerate(((-14.2, "Mat_ArcadeCabPurple"), (-12.5, "Mat_ArcadeCabRed"), (-10.8, "Mat_ArcadeCabYellow"), (-9.1, "Mat_ArcadeCabBlue"))):
        place_bg("Arcade_Cabinet_Upright", (-26.6, cy, z0), (0, 0, 90), label=f"West_Cab_{i+1}", override={"Arcade_Cabinet_Upright": cab_variants[cm]})

    # Center-West: Giant PrizeWheel + 3x TicketKiosk + Yellow MiniClaw
    place_bg("Arcade_PrizeWheel", (-26.2, -3.5, z0), (0, 0, 90), label="West_PrizeWheel")
    for i, (ky, km) in enumerate(((-1.0, "Mat_ChuteMetal"), (0.5, "Mat_ArcadeCabTeal"), (2.0, "Mat_NeonOrange"))):
        place_bg("Arcade_TicketKiosk", (-26.6, ky, z0), (0, 0, 90), label=f"West_TicketKiosk_{i+1}", override={"Arcade_TicketKiosk": kiosk_variants[km]})
    place_bg("Arcade_MiniClaw", (-26.3, 4.1, z0), (0, 0, 90), label="West_MiniClaw_Yellow", override={"Arcade_MiniClaw": claw_variants["Mat_ArcadeCabYellow"]})

    # North-West: 3x Skee-Ball Lanes + 2x Pinball in foreground
    for i, sy in enumerate((9.8, 11.8, 13.8)):
        place_bg("Arcade_SkeeBall_Lane", (-25.2, sy, z0), (0, 0, 90), label=f"West_SkeeBall_Lane_{i+1}")
    place_bg("Arcade_Pinball", (-20.0, 10.2, z0), (0, 0, 78), label="West_Pinball_1")
    place_bg("Arcade_Pinball", (-20.0, 12.6, z0), (0, 0, 78), label="West_Pinball_2")

    return backdrop_root


# ---------------------------------------------------------------------------
# Playable Claw Machine Interior Assembly (Unchanged Gameplay Geometry!)
# ---------------------------------------------------------------------------

def assemble_claw_machine_map(proto_map):
    col_arena = ensure_collection("ClawMachine_Arena")
    col_south = ensure_collection("ClawMachine_SouthWall")
    col_gantry = ensure_collection("ClawMachine_Gantry")
    col_conv = ensure_collection("ClawMachine_Conveyor")
    col_mound = ensure_collection("ClawMachine_WestPlushMound")
    col_coins = ensure_collection("ClawMachine_CoinPlatforms")
    col_anchors = ensure_collection("ClawMachine_Anchors")

    # Separate top-level Collection `ArcadeHall_Backdrop` for zero-collider Unity backdrop!
    col_backdrop = ensure_collection("ArcadeHall_Backdrop")
    col_ceil_cut = ensure_collection("ArcadeHall_CeilingCutaway", parent=col_backdrop)

    # 1. Giant Claw Machine Frame, Pastel Checkerboard Floor, Glass & Prize Drop Chute
    frame_root = place_asset(proto_map, "ClawMachine_Frame_And_Glass", col_arena, (0.0, 0.0, 0.0), label="ClawMachine_Frame_And_Glass")
    for child in list(frame_root.children):
        if child.name == "ClawMachine_SouthWall":
            for obj in kit_core.get_hierarchy(child):
                kit_core.link_to_collection(obj, col_south)

    rail_y = HOLE_Y1 + 0.42
    for idx, rx in enumerate((HOLE_CX - 1.42, HOLE_CX, HOLE_CX + 1.42)):
        build_chute_barrier_hoop(f"Railing_Yellow_Chute_{idx + 1}", col_arena, location=(rx, rail_y, 0.0))

    place_asset(proto_map, "Sign_PrizeDrop_Neon", col_arena, (9.92, HOLE_CY, 1.42), (0.0, 0.0, -90.0), label="Sign_PrizeDrop_Neon")
    place_asset(proto_map, "Sign_ClawHeader", col_arena, (0.0, 8.92, 8.60), (0.0, 0.0, 0.0), label="Sign_ClawHeader")

    # 2. 2-Axis Overhead Gantry + Giant 3-Prong Claw
    gantry_root = place_asset(proto_map, "Claw_Gantry_XY_Giant", col_gantry, (0.0, 0.0, 7.36), label="Claw_Gantry_XY_Giant")
    bridge = next(c for c in gantry_root.children if c.name == "Gantry_Bridge_Y")
    bridge.location.y = 0.85
    trolley = next(c for c in bridge.children if c.name == "Gantry_Trolley_X")
    trolley.location.x = -1.65

    # 3. North-Right Conveyor Belt + Tunnel + Foam Cubes + Spawner Anchor
    conv_y = 6.10
    place_asset(proto_map, "Conveyor_Tunnel", col_conv, (9.22, conv_y, 0.0), (0, 0, -90), label="Conveyor_Tunnel_East")
    for idx, cx in enumerate((8.05, 6.05, 4.05)):
        place_asset(proto_map, "Conveyor_Straight_2m", col_conv, (cx, conv_y, 0.0), (0, 0, 90), label=f"Conveyor_Straight_{idx + 1}")
    create_empty("Anchor_ConveyorSpawner", col_anchors, location=(8.75, conv_y, 0.92), rot_deg=(0, 0, -90), display_size=0.55)

    pastel_mats = [
        "Mat_PastelPink", "Mat_PastelBlue", "Mat_PastelYellow", "Mat_PastelGreen",
        "Mat_PastelPurple", "Mat_PastelOrange", "Mat_PastelCoral", "Mat_PastelSky",
    ]
    cube_variants = create_material_variants(proto_map["FoamCube_Soft"].data, "ClawCube", "Mat_Pastel", pastel_mats)
    block_variants = create_material_variants(proto_map["Foam_Block_Soft"].data, "ClawBlock", "Mat_Coral", pastel_mats)
    cushion_variants = create_material_variants(proto_map["Plush_Cushion"].data, "ClawCushion", "Mat_Pastel", pastel_mats)

    for idx, (bx, by, bz, yaw, mkey) in enumerate((
        (7.70, conv_y + 0.04, 0.565, 12, "Mat_PastelYellow"),
        (6.45, conv_y - 0.08, 0.565, -8, "Mat_PastelCoral"),
        (5.20, conv_y + 0.06, 0.565, 18, "Mat_PastelSky"),
        (4.15, conv_y - 0.04, 0.565, -14, "Mat_PastelGreen"),
    )):
        place_asset(proto_map, "FoamCube_Soft", col_conv, (bx, by, bz), (0, 0, yaw), label=f"Conveyor_FoamCube_{idx + 1}", mesh_override_map={"FoamCube_Soft": cube_variants[mkey]})

    place_asset(proto_map, "Foam_Block_Soft", col_conv, (8.35, 4.10, 0.0), (0, 0, 14), label="Conveyor_EndBlock_1", mesh_override_map={"Foam_Block_Soft": block_variants["Mat_PastelCoral"]})
    place_asset(proto_map, "FoamCube_Soft", col_conv, (2.75, 5.85, 0.0), (0, 0, 22), label="Conveyor_EndCube_1", mesh_override_map={"FoamCube_Soft": cube_variants["Mat_PastelYellow"]})

    # 4. West Wall Organic Plushie & Colorful Foam Block Mound
    west_blocks = [
        (-9.10, 6.20, 0.0, 6, "Mat_PastelGreen"), (-8.00, 6.45, 0.0, -10, "Mat_PastelPink"),
        (-9.15, 4.95, 0.0, 14, "Mat_PastelSky"), (-8.05, 5.10, 0.0, -6, "Mat_PastelYellow"),
        (-6.90, 5.30, 0.0, 18, "Mat_PastelOrange"), (-9.10, 3.70, 0.0, -8, "Mat_PastelPurple"),
        (-7.95, 3.85, 0.0, 12, "Mat_PastelCoral"), (-6.80, 4.00, 0.0, -16, "Mat_PastelYellow"),
        (-9.15, 2.45, 0.0, 5, "Mat_PastelGreen"), (-8.05, 2.55, 0.0, -14, "Mat_PastelOrange"),
        (-6.95, 2.65, 0.0, 22, "Mat_PastelSky"), (-9.10, 1.15, 0.0, -12, "Mat_PastelPink"),
        (-7.95, 1.30, 0.0, 8, "Mat_PastelBlue"), (-9.10, -0.25, 0.0, 10, "Mat_PastelYellow"),
        (-8.95, -5.80, 0.0, 16, "Mat_PastelYellow"), (-7.85, -6.20, 0.0, -12, "Mat_PastelSky"),
        (-9.05, -7.05, 0.0, 8, "Mat_PastelPink"),
        (-9.00, 5.55, 0.98, -14, "Mat_PastelYellow"), (-8.05, 4.45, 0.98, 20, "Mat_PastelPink"),
        (-9.00, 3.10, 0.98, 11, "Mat_PastelSky"), (-7.65, 3.25, 0.98, -18, "Mat_PastelYellow"),
        (-8.95, 1.80, 0.98, -6, "Mat_PastelOrange"),
    ]
    for idx, (bx, by, bz, yaw, mkey) in enumerate(west_blocks):
        place_asset(proto_map, "Foam_Block_Soft", col_mound, (bx, by, bz), (0, 0, yaw), label=f"WestMound_Block_{idx + 1:02d}", mesh_override_map={"Foam_Block_Soft": block_variants[mkey]})

    for idx, (cx, cy, cz, yaw, mkey) in enumerate((
        (-6.20, 4.65, 0.0, 28, "Mat_PastelPink"), (-6.50, 1.55, 0.0, -22, "Mat_PastelGreen"),
        (-8.30, -4.85, 0.0, 15, "Mat_PastelCoral"), (-6.90, -7.25, 0.0, -30, "Mat_PastelPurple"),
    )):
        place_asset(proto_map, "Plush_Cushion", col_mound, (cx, cy, cz), (0, 0, yaw), label=f"WestMound_Cushion_{idx + 1:02d}", mesh_override_map={"Plush_Cushion": cushion_variants[mkey]})

    for idx, (ptype, loc, rot) in enumerate((
        ("Plush_Prop_Bear", (-8.85, 6.20, 1.00), (0, 0, -55)), ("Plush_Prop_Bunny", (-7.95, 6.45, 1.00), (0, 0, -42)),
        ("Plush_Prop_Dino", (-8.95, 5.55, 1.98), (0, 0, -68)), ("Plush_Prop_Bear", (-6.90, 5.30, 1.00), (0, 0, -35)),
        ("Plush_Prop_Bunny", (-8.05, 4.45, 1.98), (0, 0, -50)), ("Plush_Prop_Bear", (-6.75, 4.00, 1.00), (0, 0, -60)),
        ("Plush_Prop_Dino", (-9.00, 3.10, 1.98), (0, 0, -75)), ("Plush_Prop_Bear", (-7.65, 3.25, 1.98), (0, 0, -40)),
        ("Plush_Prop_Bunny", (-6.95, 2.65, 1.00), (0, 0, -52)), ("Plush_Prop_Bear", (-8.95, 1.80, 1.98), (0, 0, -65)),
        ("Plush_Prop_Bunny", (-7.95, 1.30, 1.00), (0, 0, -45)), ("Plush_Prop_Dino", (-9.05, -0.25, 1.00), (0, 0, -82)),
        ("Plush_Prop_Bear", (-8.30, -4.85, 0.28), (0, 0, -58)), ("Plush_Prop_Bunny", (-8.95, -5.80, 1.00), (0, 0, -48)),
        ("Plush_Prop_Bear", (-7.85, -6.20, 1.00), (0, 0, -30)), ("Plush_Prop_Dino", (-6.90, -7.25, 0.28), (0, 0, -24)),
    )):
        place_asset(proto_map, ptype, col_mound, loc, rot, label=f"WestMound_Plush_{idx + 1:02d}")

    # 5. Center-Right: 3x Coin_Platform_Raised + Golden Coin Stacks + Boxes + Small Cubes
    for pname, ploc, pyaw in (
        ("Coin_Platform_Raised_01", (1.65, 2.35, 0.0), 12),
        ("Coin_Platform_Raised_02", (5.15, 2.75, 0.0), -25),
        ("Coin_Platform_Raised_03", (4.95, -1.10, 0.0), 38),
    ):
        place_asset(proto_map, "Coin_Platform_Raised", col_coins, ploc, (0, 0, pyaw), label=pname)

    coin_idx = 0
    for sx, sy, count, yaw_base in (
        (2.45, -0.35, 3, 15), (1.60, -1.10, 2, -20), (3.25, -1.35, 1, 40),
        (2.75, -2.25, 2, 5), (7.55, 1.95, 3, -12), (6.70, 1.20, 2, 28),
    ):
        for k in range(count):
            coin_idx += 1
            place_asset(
                proto_map, "Coin_Arcade_Giant", col_coins,
                (sx + (k % 2) * 0.06, sy + ((k + 1) % 2) * 0.05, 0.10 + k * 0.19),
                (90.0, 0.0, yaw_base + k * 23.0),
                label=f"CoinStack_Coin_{coin_idx:02d}",
            )

    place_asset(proto_map, "Box_Cardboard_Closed", col_coins, (8.45, -1.65, 0.0), (0, 0, -14), label="Arena_CardboardBox_1")
    place_asset(proto_map, "Box_Cardboard_Closed", col_coins, (8.55, 3.05, 0.0), (0, 0, 18), label="Arena_CardboardBox_2")

    for idx, (cx, cy, cz, yaw, mkey) in enumerate((
        (3.45, 1.05, 0.0, 12, "Mat_PastelSky"), (3.92, 0.92, 0.0, -8, "Mat_PastelCoral"),
        (3.68, 1.02, 0.45, 24, "Mat_PastelYellow"), (0.25, -0.35, 0.0, 16, "Mat_PastelOrange"),
        (0.45, -1.25, 0.0, -22, "Mat_PastelYellow"), (0.95, -2.55, 0.0, 10, "Mat_PastelSky"),
    )):
        place_asset(proto_map, "FoamCube_Soft", col_coins, (cx, cy, cz), (0, 0, yaw), label=f"Arena_FoamCube_{idx + 1:02d}", mesh_override_map={"FoamCube_Soft": cube_variants[mkey]})

    # 6. Center-Left Safe Player Spawn Circle (Anchor_PlayerSpawn_01..08)
    spawn_cx, spawn_cy, spawn_r = -1.70, -1.20, 3.25
    for i in range(8):
        ang = math.tau * i / 8.0
        px = spawn_cx + spawn_r * math.cos(ang)
        py = spawn_cy + spawn_r * math.sin(ang)
        yaw_deg = math.degrees(math.atan2(spawn_cy - py, spawn_cx - px)) - 90.0
        create_empty(f"Anchor_PlayerSpawn_{i + 1:02d}", col_anchors, location=(px, py, 0.05), rot_deg=(0.0, 0.0, yaw_deg), display_size=0.55)

    # 7. Complete 4-Sided PlushWorld_ArcadeHall Backdrop (56m x 48m x 14m)
    assemble_arcade_hall_backdrop(proto_map, col_backdrop, col_ceil_cut)

    return {
        "arena": col_arena,
        "south": col_south,
        "backdrop": col_backdrop,
        "ceil_cut": col_ceil_cut,
    }


def setup_lighting_and_cameras():
    """
    Bright warm interior claw-machine light contrasting against moody purple/neon
    exterior arcade hall lighting (preview-only, excluded from Unity FBX).
    """
    col_studio = ensure_collection("_Preview_Studio")

    for name, loc, energy, sx, sy, color, cast_shadow in [
        # Bright warm interior of the Claw Machine (hero focal point!)
        ("Claw_KeyLight_Center", (-0.5, 0.5, 10.2), 4500.0, 12.0, 10.0, (1.0, 0.96, 0.88), True),
        ("Claw_FillLight_Left", (-6.5, 1.5, 8.0), 1600.0, 6.0, 8.0, (1.0, 0.94, 0.90), False),
        # Moody retro purple/pink/cyan exterior arcade hall lighting (darker than interior for depth!)
        ("Arcade_East_PrizesGlow", (20.5, 0.0, 8.5), 3200.0, 8.0, 26.0, (1.0, 0.72, 0.92), False),
        ("Arcade_North_ActionGlow", (0.0, 18.0, 8.5), 2800.0, 28.0, 8.0, (0.76, 0.68, 1.0), False),
        ("Arcade_West_GamesGlow", (-20.5, 0.0, 8.5), 2800.0, 8.0, 26.0, (0.68, 0.86, 1.0), False),
        ("Arcade_South_EntryGlow", (0.0, -18.0, 8.5), 2800.0, 28.0, 8.0, (0.85, 0.72, 1.0), False),
    ]:
        ad = bpy.data.lights.new(name, type="AREA")
        ad.energy = energy
        ad.shape = "RECTANGLE"
        ad.size = sx
        ad.size_y = sy
        ad.color = color
        ad.use_shadow = cast_shadow
        ao = bpy.data.objects.new(name, ad)
        ao.location = loc
        col_studio.objects.link(ao)

    # Preview-only red claw target spot directly beneath Claw_Head_Giant
    spot_d = bpy.data.lights.new("Preview_ClawLaserSpot", type="SPOT")
    spot_d.energy = 6000.0
    spot_d.color = (1.0, 0.14, 0.20)
    spot_d.spot_size = math.radians(45.0)
    spot_d.spot_blend = 0.20
    spot_d.use_shadow = False
    spot_obj = bpy.data.objects.new("Preview_ClawLaserSpot", spot_d)
    spot_obj.location = (-1.65, 0.85, 4.95)
    col_studio.objects.link(spot_obj)

    world = bpy.data.worlds.new("ArcadeHall_World")
    bpy.context.scene.world = world
    if world.node_tree is None:
        world.use_nodes = True
    bg = world.node_tree.nodes.get("Background")
    if bg:
        bg.inputs["Color"].default_value = (0.14, 0.10, 0.24, 1.0)
        bg.inputs["Strength"].default_value = 0.65

    def _make_cam(name, loc, target, lens=22.0):
        cd = bpy.data.cameras.new(name)
        cd.lens = lens
        cd.clip_end = 300.0
        co = bpy.data.objects.new(name, cd)
        co.location = Vector(loc)
        direction = Vector(target) - co.location
        co.rotation_euler = direction.to_track_quat("-Z", "Y").to_euler()
        col_studio.objects.link(co)
        return co

    # Camera 1: Inside the Claw Machine looking out through the East & North panoramic glass
    # straight onto the striped Prize Counter w/ balloons, PRIZES neon, DanceMachine, Pinball & MiniClaws!
    cam_inside = _make_cam("Camera_WithArcade_Inside", (-6.2, -5.2, 4.2), (18.5, 1.8, 2.2), lens=21.0)

    # Camera 2: High Exterior Panoramic Overview showing ALL 4 complete themed arcade walls,
    # 90s retro carpet, blue/yellow trusses, and the giant Claw Machine in the center!
    cam_overview = _make_cam("Camera_ArcadeHall_Overview", (-21.0, -34.0, 29.0), (0.0, 1.0, 1.0), lens=21.0)

    bpy.context.scene.camera = cam_inside
    return cam_inside, cam_overview, col_studio


def export_map_fbx(studio_col):
    """Export complete Map_TheClawMachine + ArcadeHall_Backdrop to Unity FBX."""
    os.makedirs(os.path.dirname(MAP_FBX_PATH), exist_ok=True)
    studio_objs = set(studio_col.objects)

    bpy.ops.object.select_all(action="DESELECT")
    exported_meshes = 0
    exported_anchors = 0
    for obj in bpy.context.scene.objects:
        if obj in studio_objs:
            continue
        if obj.type in ("MESH", "EMPTY"):
            obj.select_set(True)
            if obj.type == "MESH":
                exported_meshes += 1
            elif obj.name.startswith("Anchor_"):
                exported_anchors += 1

    bpy.ops.export_scene.fbx(
        filepath=MAP_FBX_PATH,
        use_selection=True,
        apply_unit_scale=True,
        apply_scale_options="FBX_SCALE_ALL",
        axis_forward="-Z",
        axis_up="Y",
        object_types={"MESH", "EMPTY"},
        use_mesh_modifiers=True,
        mesh_smooth_type="FACE",
        use_tspace=True,
        bake_space_transform=False,
    )
    print(f"[EXPORTED FBX] {MAP_FBX_PATH} ({exported_meshes} meshes, {exported_anchors} Anchor_* empties)")


def render_view(camera_obj, out_png, hide_collections=(), res=(1600, 900)):
    os.makedirs(os.path.dirname(out_png), exist_ok=True)
    scene = bpy.context.scene
    scene.camera = camera_obj
    scene.render.engine = "BLENDER_EEVEE"
    scene.render.resolution_x = res[0]
    scene.render.resolution_y = res[1]
    scene.render.image_settings.file_format = "PNG"
    scene.render.filepath = out_png

    prev_states = []
    for col in hide_collections:
        prev_states.append((col, col.hide_render, col.hide_viewport))
        col.hide_render = True
        col.hide_viewport = True

    bpy.ops.render.render(write_still=True)

    for col, hr, hv in prev_states:
        col.hide_render = hr
        col.hide_viewport = hv

    print(f"[RENDERED] {out_png}")


def main():
    print("=" * 78)
    print("PlushWorld_FactoryKit: Assembling Map_TheClawMachine + PlushWorld_ArcadeHall")
    print("=" * 78)

    clear_scene()
    proto_map = append_kit_prototypes()
    print(f"Loaded {len(proto_map)} modular prototypes from {KIT_BLEND_PATH}")

    cols = assemble_claw_machine_map(proto_map)
    cam_inside, cam_overview, col_studio = setup_lighting_and_cameras()

    # Save master .blend with ALL 4 walls + complete ArcadeHall_Backdrop intact
    os.makedirs(BLENDER_OUT_DIR, exist_ok=True)
    bpy.ops.wm.save_as_mainfile(filepath=MAP_BLEND_PATH)
    print(f"[SAVED BLEND] {MAP_BLEND_PATH}")

    # Export complete Unity FBX (Arena + articulated Gantry + Anchor_* + ArcadeHall_Backdrop)
    export_map_fbx(col_studio)

    # Render the 2 requested validation previews!
    inside_png = os.path.join(RENDER_DIR, "ClawMachine_WithArcade_Inside.png")
    overview_png = os.path.join(RENDER_DIR, "ArcadeHall_Overview.png")

    # Inside view: keep ALL 4 walls & ceiling visible (true in-game perspective through glass!)
    render_view(cam_inside, inside_png, hide_collections=(), res=(1600, 900))
    # Overview: hide ONLY the top ceiling deck so all 4 complete arcade sides & center Claw Machine are visible!
    render_view(cam_overview, overview_png, hide_collections=(cols["ceil_cut"],), res=(1600, 960))

    print("=" * 78)
    print("SUCCESS: PlushWorld_ClawMachine_Final.blend, Map_TheClawMachine_Final.fbx, & 2 renders ready!")
    print("=" * 78)


if __name__ == "__main__":
    main()
