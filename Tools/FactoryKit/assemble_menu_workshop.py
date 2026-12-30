"""
PlushWorld_FactoryKit — Cozy Toy Workshop Menu Diorama (`Menu_Workshop_Final`)
==============================================================================
Run headlessly via Blender:
  blender --background --python Art/PlushWorld_FactoryKit/assemble_menu_workshop.py

Assembles a warm, inviting 24m x 18m x 8m toy workshop diorama reusing assets from
`PlushWorld_AssetKit.blend` (pipes, trusses, conveyor, cardboard boxes, foam cubes,
plushie shelves, display boxes, plush props) plus the 7 new `MenuWorkshop` assets:
  - Hero_Platform_Deck, Crate_Pedestal_Hazard, Workbench_Pallet_Table,
    Toy_Chute_Machine_Yellow, Bunting_Flags_String, Lamp_Industrial_Warm,
    Prop_Wrench_Cartoon.

Organized cleanly by Collections with exact Empties (`Anchor_*`) for Unity cameras
and hero characters across all 3 menu zones:
  - Zone A (Main Menu):       Anchor_Cam_MainMenu, Anchor_MenuHero_Gira, Anchor_MenuHero_Bear
  - Zone B (Mode & Lobbies):  Anchor_Cam_ModeSelect, Anchor_Cam_Lobbies, Anchor_ModeSelect_Gira
  - Zone C (Chars & Options): Anchor_Cam_Characters, Anchor_Cam_Options, Anchor_CharacterShowcase

Outputs:
  - Blender/Menu_Workshop_Final.blend
  - Assets/Models/Maps/Menu_Workshop_Final.fbx
  - Blender/renders/MenuPreview_Main.png
  - Blender/renders/MenuPreview_ModeSelect.png
  - Blender/renders/MenuPreview_CharacterCrate.png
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

KIT_BLEND_PATH = os.path.join(PROJECT_ROOT, "Blender", "Kit", "PlushWorld_AssetKit.blend")
BLENDER_OUT_DIR = os.path.join(PROJECT_ROOT, "Blender", "Maps")
WORKSHOP_BLEND_PATH = os.path.join(BLENDER_OUT_DIR, "Menu_Workshop_Final.blend")
WORKSHOP_FBX_PATH = os.path.join(PROJECT_ROOT, "Assets", "Models", "Maps", "Menu_Workshop_Final.fbx")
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


def create_empty(name, collection, location=(0.0, 0.0, 0.0), rot_euler=(0.0, 0.0, 0.0), display_size=0.45):
    e = bpy.data.objects.new(name, None)
    e.empty_display_type = "ARROWS"
    e.empty_display_size = display_size
    e.location = Vector(location)
    e.rotation_euler = rot_euler
    collection.objects.link(e)
    return e


def create_camera_anchor(name, collection, loc, target):
    """Create a camera Anchor_* Empty whose -Z forward points directly at `target` (+Y up)."""
    loc_v = Vector(loc)
    direction = Vector(target) - loc_v
    rot = direction.to_track_quat("-Z", "Y").to_euler()
    return create_empty(name, collection, location=loc_v, rot_euler=rot, display_size=0.65)


def append_kit_prototypes():
    """Load all prototypes from PlushWorld_AssetKit.blend & ensure URP palette."""
    if not os.path.exists(KIT_BLEND_PATH):
        raise FileNotFoundError(f"Master kit not found: {KIT_BLEND_PATH}")

    asset_collections = [
        "Architecture",
        "Lighting_Signage",
        "Gameplay_Interactive",
        "Factory_Props",
        "Props",
        "MenuWorkshop",
    ]
    with bpy.data.libraries.load(KIT_BLEND_PATH, link=False) as (data_from, data_to):
        data_to.collections = [c for c in asset_collections if c in data_from.collections]

    kit_core.ensure_palette_materials()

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


def place_asset(
    proto_map,
    asset_name,
    target_col,
    location=(0.0, 0.0, 0.0),
    rot_deg=(0.0, 0.0, 0.0),
    label=None,
    mesh_override_map=None,
):
    """Instantiate a kit prototype cleanly with Scale=(1,1,1)."""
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
        elif orig_src_name == "DisplayBox_Glass":
            dup.name = f"{label}_Glass" if label else orig_src_name
        elif orig_src_name.startswith("Anchor_"):
            # Skip internal DisplayBox Anchor_PlushInside empties so Menu_Workshop only exposes menu Anchors!
            return None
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

        for child in src.children:
            _clone_tree(child, parent_new=dup, is_root=False)
        return dup

    return _clone_tree(proto_root, parent_new=None, is_root=True)


# ---------------------------------------------------------------------------
# Cozy Workshop Architecture Shell (24m x 18m x 8m)
# ---------------------------------------------------------------------------

def build_workshop_room_shell(col_arch):
    """
    Build the cozy warm wooden plank floor, cream/wood-wainscoted enclosed walls
    (24m X x 18m Y x 8m Z), teal-blue wall rails & baseboards, and closed ceiling.
    """
    mb = kit_core.MeshBuilder("Workshop_Room_Shell")
    w, d, h = 24.0, 18.0, 8.0
    hw, hd = w * 0.5, d * 0.5

    # Warm wooden workshop plank floor (Z = -0.24..0.0)
    mb.add_box(size=(w + 1.0, d + 1.0, 0.20), center=(0.0, 0.0, -0.18), mat="Mat_WorkshopWoodDark", bevel=0.02, segments=1)
    num_planks = 24
    plank_d = d / num_planks
    wood_cycle = ("Mat_WorkshopWoodWarm", "Mat_WorkshopWoodLight", "Mat_WorkshopWoodWarm", "Mat_WorkshopWoodDark")
    for i in range(num_planks):
        py = -hd + (i + 0.5) * plank_d
        mb.add_box(size=(w + 0.2, plank_d - 0.018, 0.08), center=(0.0, py, -0.04), mat=wood_cycle[i % len(wood_cycle)], bevel=0.012, segments=1)

    # 4 Enclosed Workshop Walls (cream upper plaster + warm wood wainscoting Z=0..2.2m + teal horizontal molding)
    wall_specs = [
        ("Y", +hd + 0.25, w + 0.8, -1),  # North
        ("Y", -hd - 0.25, w + 0.8, +1),  # South
        ("X", -hw - 0.25, d + 0.8, +1),  # West
        ("X", +hw + 0.25, d + 0.8, -1),  # East
    ]
    for axis, coord, span, inward in wall_specs:
        if axis == "Y":
            mb.add_box(size=(span, 0.50, h + 0.4), center=(0.0, coord, h * 0.5), mat="Mat_WorkshopWallCream", bevel=0.02, segments=1)
            # Lower wood wainscoting panels (Z = 0..2.2m)
            mb.add_box(size=(span - 0.4, 0.14, 2.20), center=(0.0, coord + inward * 0.26, 1.10), mat="Mat_WorkshopWoodWarm", bevel=0.02, segments=1)
            # Dark wooden skirting baseboard
            mb.add_box(size=(span - 0.4, 0.20, 0.28), center=(0.0, coord + inward * 0.28, 0.14), mat="Mat_WorkshopWoodDark", bevel=0.018, segments=1)
            # Teal-blue mid-wall dado rail & upper accent stripe
            mb.add_box(size=(span - 0.4, 0.22, 0.18), center=(0.0, coord + inward * 0.28, 2.24), mat="Mat_WorkshopTeal", bevel=0.022, segments=1)
            mb.add_box(size=(span - 0.4, 0.16, 0.24), center=(0.0, coord + inward * 0.26, 5.20), mat="Mat_WorkshopOrange", bevel=0.02, segments=1)
        else:
            mb.add_box(size=(0.50, span, h + 0.4), center=(coord, 0.0, h * 0.5), mat="Mat_WorkshopWallCream", bevel=0.02, segments=1)
            mb.add_box(size=(0.14, span - 0.4, 2.20), center=(coord + inward * 0.26, 0.0, 1.10), mat="Mat_WorkshopWoodWarm", bevel=0.02, segments=1)
            mb.add_box(size=(0.20, span - 0.4, 0.28), center=(coord + inward * 0.28, 0.0, 0.14), mat="Mat_WorkshopWoodDark", bevel=0.018, segments=1)
            mb.add_box(size=(0.22, span - 0.4, 0.18), center=(coord + inward * 0.28, 0.0, 2.24), mat="Mat_WorkshopTeal", bevel=0.022, segments=1)
            mb.add_box(size=(0.16, span - 0.4, 0.24), center=(coord + inward * 0.26, 0.0, 5.20), mat="Mat_WorkshopOrange", bevel=0.02, segments=1)

    # Cozy industrial clerestory wall windows high on North wall (warm cream glowing backlit workshop skylights!)
    for wx in (-7.5, -2.5, 2.5, 7.5):
        mb.add_box(size=(3.20, 0.18, 1.55), center=(wx, hd - 0.04, 6.25), mat="Mat_WorkshopTeal", bevel=0.03, segments=1)
        mb.add_box(size=(2.85, 0.10, 1.24), center=(wx, hd - 0.10, 6.25), mat="Mat_GlowWarm", bevel=0.015, segments=1)

    # Closed warm-dark wooden ceiling roof slab (Z = 7.95..8.35m)
    mb.add_box(size=(w + 1.2, d + 1.2, 0.40), center=(0.0, 0.0, h + 0.15), mat="Mat_WorkshopLampBlue", bevel=0.03, segments=1)

    return mb.finalize(col_arch, location=(0.0, 0.0, 0.0))


def build_spilled_toy_crate(col_zone, location):
    """Open wooden crate overflowing with colorful pastel toy balls & foam cubes beside Toy_Chute_Machine_Yellow."""
    mb = kit_core.MeshBuilder("ModeSelect_ToyBallCrate")
    # Chunky open wooden crate walls
    mb.add_box(size=(1.18, 1.18, 0.10), center=(0.0, 0.0, 0.05), mat="Mat_WorkshopWoodDark", bevel=0.018, segments=1)
    for sy in (-0.54, 0.54):
        mb.add_box(size=(1.18, 0.10, 0.62), center=(0.0, sy, 0.36), mat="Mat_WorkshopWoodWarm", bevel=0.02, segments=1)
    for sx in (-0.54, 0.54):
        mb.add_box(size=(0.10, 0.98, 0.60), center=(sx, 0.0, 0.36), mat="Mat_WorkshopWoodLight", bevel=0.02, segments=1)
    # Colorful soft toy balls brimming out of the crate
    ball_mats = ("Mat_PastelPink", "Mat_PastelBlue", "Mat_PastelYellow", "Mat_PastelGreen", "Mat_PastelCoral", "Mat_PastelPurple")
    ball_coords = [
        (-0.26, -0.22, 0.28), (0.22, -0.24, 0.28), (-0.22, 0.24, 0.28), (0.26, 0.22, 0.28),
        (0.0, 0.0, 0.32), (-0.18, 0.02, 0.52), (0.18, -0.06, 0.54), (0.02, 0.22, 0.50),
        (0.0, -0.02, 0.68),
    ]
    for i, pos in enumerate(ball_coords):
        mb.add_sphere(radius=0.18, u_segments=14, v_segments=10, center=pos, mat=ball_mats[i % len(ball_mats)])
    return mb.finalize(col_zone, location=location)


# ---------------------------------------------------------------------------
# Full Workshop Diorama Assembly (3 Composed Menu Zones)
# ---------------------------------------------------------------------------

def assemble_menu_workshop(proto_map):
    col_arch = ensure_collection("Workshop_Architecture")
    col_ceil = ensure_collection("Workshop_Ceiling_Pipes_Lamps")
    col_bg = ensure_collection("Workshop_Shelves_Conveyor")
    col_zone_a = ensure_collection("ZoneA_MainMenu")
    col_zone_b = ensure_collection("ZoneB_ModeSelect_Lobbies")
    col_zone_c = ensure_collection("ZoneC_Characters_Options")
    col_anchors = ensure_collection("Workshop_Anchors")

    # Material variants for teal beams/pillars, orange/teal pipes, pastel cubes & boxes
    pillar_teal = create_material_variants(proto_map["Pillar_Industrial_Yellow"].data, "PillarTeal", "Mat_FactoryYellow", ["Mat_WorkshopTeal"])
    truss_teal = create_material_variants(proto_map["Ceiling_Truss_4m"].data, "TrussTeal", "Mat_Truss", ["Mat_WorkshopTeal"])
    pipe_s_vars = create_material_variants(proto_map["Pipe_Straight_2m"].data, "PipeS", "Mat_Pipe", ["Mat_WorkshopOrange", "Mat_WorkshopTeal"])
    pipe_c_vars = create_material_variants(proto_map["Pipe_Corner_90"].data, "PipeC", "Mat_Pipe", ["Mat_WorkshopOrange", "Mat_WorkshopTeal"])
    box_h = proto_map["Box_Cardboard_Closed"].dimensions.z  # exact height so stacked boxes/plushies never float!
    pastel_mats = ["Mat_PastelPink", "Mat_PastelBlue", "Mat_PastelYellow", "Mat_PastelGreen", "Mat_PastelPurple", "Mat_PastelOrange", "Mat_PastelCoral", "Mat_PastelSky"]
    cube_vars = create_material_variants(proto_map["FoamCube_Soft"].data, "MenuCube", "Mat_Pastel", pastel_mats)

    proto_dbox = proto_map["Plush_DisplayBox"]
    dbox_body = next(c for c in proto_dbox.children if "Body" in c.get("_orig_name", c.name))
    dbox_vars = create_material_variants(dbox_body.data, "MenuDBox", "Mat_Pastel", pastel_mats[:5])

    # ------------------------------------------------------------------
    # 1. WORKSHOP SHELL, TEAL PILLARS, BLUE CEILING TRUSSES, PIPES, LAMPS & BUNTING
    # ------------------------------------------------------------------
    build_workshop_room_shell(col_arch)

    # Tall teal-blue structural columns around perimeter walls
    for idx, (px, py) in enumerate((
        (-11.55, 8.55), (-5.8, 8.55), (0.0, 8.55), (5.8, 8.55), (11.55, 8.55),
        (-11.55, -8.55), (0.0, -8.55), (11.55, -8.55),
        (-11.55, 2.2), (-11.55, -3.5), (11.55, 2.2), (11.55, -3.5),
    )):
        place_asset(proto_map, "Pillar_Industrial_Yellow", col_arch, (px, py, 0.0), label=f"WorkshopPillar_{idx+1:02d}_Bot", mesh_override_map={"Pillar_Industrial_Yellow": pillar_teal["Mat_WorkshopTeal"]})
        place_asset(proto_map, "Pillar_Industrial_Yellow", col_arch, (px, py, 3.8), label=f"WorkshopPillar_{idx+1:02d}_Top", mesh_override_map={"Pillar_Industrial_Yellow": pillar_teal["Mat_WorkshopTeal"]})

    # Overhead teal-blue ceiling trusses spanning X across the workshop (Z = 6.90m)
    for ty in (-3.2, 1.8, 6.4):
        for tx in (-10.0, -6.0, -2.0, 2.0, 6.0, 10.0):
            place_asset(proto_map, "Ceiling_Truss_4m", col_ceil, (tx, ty, 6.90), (0, 0, 0), label=f"CeilingTruss_{int(tx)}_{int(ty)}", mesh_override_map={"Ceiling_Truss_4m": truss_teal["Mat_WorkshopTeal"]})

    # Thick ORANGE & TEAL overhead workshop pipe runs along North, West & East walls!
    for i, px in enumerate((-10.0, -8.0, -6.0, -4.0, -2.0, 0.0, 2.0, 4.0, 6.0, 8.0, 10.0)):
        # Upper Teal pipe along North wall (Z = 5.65m)
        place_asset(proto_map, "Pipe_Straight_2m", col_ceil, (px, 8.45, 5.65), (0, 0, 0), label=f"PipeTeal_N_{i+1}", mesh_override_map={"Pipe_Straight_2m": pipe_s_vars["Mat_WorkshopTeal"]})
        # Lower vibrant Orange pipe along North wall (Z = 4.95m)
        place_asset(proto_map, "Pipe_Straight_2m", col_ceil, (px, 8.38, 4.95), (0, 0, 0), label=f"PipeOrange_N_{i+1}", mesh_override_map={"Pipe_Straight_2m": pipe_s_vars["Mat_WorkshopOrange"]})
    for i, py in enumerate((-6.0, -4.0, -2.0, 0.0, 2.0, 4.0, 6.0)):
        place_asset(proto_map, "Pipe_Straight_2m", col_ceil, (-11.40, py, 4.95), (0, 0, 90), label=f"PipeOrange_W_{i+1}", mesh_override_map={"Pipe_Straight_2m": pipe_s_vars["Mat_WorkshopOrange"]})
        place_asset(proto_map, "Pipe_Straight_2m", col_ceil, (11.40, py, 5.65), (0, 0, 90), label=f"PipeTeal_E_{i+1}", mesh_override_map={"Pipe_Straight_2m": pipe_s_vars["Mat_WorkshopTeal"]})
    # Corner elbows connecting North & West/East pipes
    place_asset(proto_map, "Pipe_Corner_90", col_ceil, (-11.0, 8.0, 4.95), (0, 0, -90), label="PipeCorner_NW_Orange", mesh_override_map={"Pipe_Corner_90": pipe_c_vars["Mat_WorkshopOrange"]})
    place_asset(proto_map, "Pipe_Corner_90", col_ceil, (11.0, 8.0, 5.65), (0, 0, 180), label="PipeCorner_NE_Teal", mesh_override_map={"Pipe_Corner_90": pipe_c_vars["Mat_WorkshopTeal"]})

    # Hanging Warm Industrial Pendant Lamps (`Lamp_Industrial_Warm`)
    for idx, (lx, ly, lz) in enumerate((
        (-2.2, 2.0, 6.95),    # Main Menu left warm fill
        (2.4, -1.6, 6.60),    # Main Menu hero platform overhead
        (-6.8, 3.2, 6.65),    # Mode Select Toy Chute overhead
        (-2.6, 0.4, 6.50),    # Mode Select Workbench overhead
        (7.6, 1.8, 6.10),     # Zone C Hero Spotlight Lamp directly over Crate_Pedestal_Hazard!
        (3.8, 4.8, 6.90),     # Mid-back conveyor lamp
        (-5.5, 6.2, 6.90),    # North-west shelf lamp
    )):
        place_asset(proto_map, "Lamp_Industrial_Warm", col_ceil, (lx, ly, lz), (0, 0, 0), label=f"WorkshopLamp_{idx+1:02d}")

    # Festive Colorful Bunting Flags Strings (`Bunting_Flags_String`) draped across upper corners & back!
    place_asset(proto_map, "Bunting_Flags_String", col_ceil, (-3.6, 3.4, 5.45), (0, 0, -24), label="Bunting_MainLeft")
    place_asset(proto_map, "Bunting_Flags_String", col_ceil, (-8.8, 2.2, 5.20), (0, 0, 32), label="Bunting_ModeLeft")
    place_asset(proto_map, "Bunting_Flags_String", col_ceil, (3.2, 5.6, 5.55), (0, 0, 16), label="Bunting_BackCenter")
    place_asset(proto_map, "Bunting_Flags_String", col_ceil, (9.4, 5.2, 5.10), (0, 0, -36), label="Bunting_CharCorner")

    # ------------------------------------------------------------------
    # 2. BACKGROUND INDUSTRIAL SHELVES & MID-BACK CONVEYOR BELT
    # ------------------------------------------------------------------
    # 10 Shelf units along North wall (Y = 8.25) filled with pastel Plush_DisplayBox & Cardboard Boxes!
    shelf_deck_zs = (0.16, 1.46, 2.76, 4.06)
    for col_i, sx in enumerate((-4.4, -3.0, -1.6, -0.2, 1.2, 2.6, 4.0, 5.4, 6.8, 8.2)):
        place_asset(proto_map, "Shelf_PlushDisplay_Unit", col_bg, (sx, 8.25, 0.0), (0, 0, 0), label=f"BackShelf_Col_{col_i+1:02d}")
        for row_i, dz in enumerate(shelf_deck_zs):
            if (col_i + row_i) % 3 == 0:
                place_asset(proto_map, "Box_Cardboard_Closed", col_bg, (sx, 8.15, dz), (0, 0, (col_i * 7) % 15 - 7), label=f"ShelfBox_C{col_i+1}_R{row_i+1}")
            else:
                ckey = pastel_mats[(col_i * 2 + row_i) % 5]
                place_asset(
                    proto_map, "Plush_DisplayBox", col_bg,
                    (sx, 8.18, dz), (0, 0, ((col_i + row_i) % 5 - 2) * 2.5),
                    label=f"ShelfDisplay_C{col_i+1}_R{row_i+1}",
                    mesh_override_map={"DisplayBox_Body": dbox_vars[ckey]},
                )

    # Extra side storage shelf on East wall behind Character Crate zone (X = 11.1, Y = 4.6..7.4)
    for idx, sy in enumerate((4.6, 6.0, 7.4)):
        place_asset(proto_map, "Shelf_PlushDisplay_Unit", col_bg, (11.15, sy, 0.0), (0, 0, -90), label=f"EastShelf_{idx+1}")
        for row_i, dz in enumerate(shelf_deck_zs[:3]):
            place_asset(proto_map, "Box_Cardboard_Closed", col_bg, (11.05, sy, dz), (0, 0, 90 + row_i * 5), label=f"EastShelfBox_{idx+1}_{row_i+1}")

    # Mid-Back Conveyor Belt running East-West along Y = 4.65 with cardboard boxes & plushies on top!
    for idx, cx in enumerate((-3.8, -1.8, 0.2, 2.2, 4.2, 6.2)):
        place_asset(proto_map, "Conveyor_Straight_2m", col_bg, (cx, 4.65, 0.0), (0, 0, 90), label=f"WorkshopConveyor_{idx+1}")

    # Boxes & props riding on the mid-back conveyor (belt top Z = 0.56)
    place_asset(proto_map, "Box_Cardboard_Closed", col_bg, (-3.1, 4.68, 0.565), (0, 0, 8), label="ConvBox_1")
    place_asset(proto_map, "Box_Cardboard_Open", col_bg, (-0.7, 4.60, 0.565), (0, 0, -12), label="ConvBox_2")
    place_asset(proto_map, "Plush_Prop_Dino", col_bg, (1.4, 4.65, 0.565), (0, 0, 20), label="ConvPlush_Dino")
    place_asset(proto_map, "Box_Cardboard_Closed", col_bg, (3.4, 4.62, 0.565), (0, 0, -5), label="ConvBox_3")
    place_asset(proto_map, "FoamCube_Soft", col_bg, (5.2, 4.70, 0.565), (0, 0, 18), label="ConvCube_1", mesh_override_map={"FoamCube_Soft": cube_vars["Mat_PastelPink"]})

    # Cozy wooden pallet & cardboard stacks tucked near background walls
    place_asset(proto_map, "Pallet_Wood", col_bg, (-4.2, 6.6, 0.0), (0, 0, 6), label="BackPallet_1")
    place_asset(proto_map, "Box_Cardboard_Closed", col_bg, (-4.3, 6.5, 0.16), (0, 0, 12), label="BackPalletBox_1")
    place_asset(proto_map, "Box_Cardboard_Closed", col_bg, (-3.4, 6.7, 0.16), (0, 0, -8), label="BackPalletBox_2")
    place_asset(proto_map, "Box_Cardboard_Open", col_bg, (-3.9, 6.6, 0.16 + box_h), (0, 0, 22), label="BackPalletBox_3")

    # ------------------------------------------------------------------
    # 3. ZONE A — MAIN MENU (`Hero_Platform_Deck` + Boxes/Cubes + Hero Anchors)
    # ------------------------------------------------------------------
    deck_pos = (1.85, -1.75, 0.0)
    deck_yaw = -14.0
    place_asset(proto_map, "Hero_Platform_Deck", col_zone_a, deck_pos, (0, 0, deck_yaw), label="Hero_Platform_Deck")

    # Cardboard boxes & 4 colorful pastel FoamCube_Soft stacked on LEFT corner of Hero_Platform_Deck (deck top Z=0.34)
    place_asset(proto_map, "Box_Cardboard_Closed", col_zone_a, (0.15, -1.20, 0.34), (0, 0, -8), label="MainMenu_DeckBox_1")
    place_asset(proto_map, "Box_Cardboard_Open", col_zone_a, (0.55, -0.55, 0.34), (0, 0, 16), label="MainMenu_DeckBox_2")
    deck_cubes = [
        (0.05, -2.05, 0.34, 14, "Mat_PastelYellow"),
        (0.58, -1.92, 0.34, -18, "Mat_PastelSky"),
        (0.28, -2.00, 0.79, 26, "Mat_PastelPink"),
        (-0.42, -1.68, 0.34, 8, "Mat_PastelGreen"),
    ]
    for idx, (cx, cy, cz, yaw, mkey) in enumerate(deck_cubes):
        place_asset(
            proto_map, "FoamCube_Soft", col_zone_a,
            (cx, cy, cz), (0, 0, yaw),
            label=f"MainMenu_FoamCube_{idx+1}",
            mesh_override_map={"FoamCube_Soft": cube_vars[mkey]},
        )

    # Extra warm props on floor left of deck for depth
    place_asset(proto_map, "Box_Cardboard_Closed", col_zone_a, (-2.6, 1.8, 0.0), (0, 0, 14), label="MainMenu_MidBox_1")
    place_asset(proto_map, "Plush_Prop_Bunny", col_zone_a, (-2.55, 1.8, box_h), (0, 0, -25), label="MainMenu_MidBunny")

    # Empties for Main Menu Hero Characters (on top of Hero_Platform_Deck Z=0.34)
    create_empty("Anchor_MenuHero_Gira", col_anchors, location=(2.75, -2.15, 0.34), rot_euler=(0.0, 0.0, math.radians(-22)))
    create_empty("Anchor_MenuHero_Bear", col_anchors, location=(1.45, -1.15, 0.34), rot_euler=(0.0, 0.0, math.radians(-10)))

    # Camera Anchor A: Main Menu (right foreground = full Hero Platform w/ yellow rim; left half = airy workshop depth!)
    cam_main_anchor = create_camera_anchor("Anchor_Cam_MainMenu", col_anchors, loc=(-1.45, -7.85, 2.55), target=(0.55, 0.25, 1.55))

    # ------------------------------------------------------------------
    # 4. ZONE B — MODE SELECT (`Toy_Chute_Machine_Yellow` + `Workbench_Pallet_Table`) & LOBBYS
    # ------------------------------------------------------------------
    # Back-Left: Yellow Industrial Toy Chute Machine connected to West orange pipes!
    place_asset(proto_map, "Toy_Chute_Machine_Yellow", col_zone_b, (-8.45, 4.45, 0.0), (0, 0, -24), label="Toy_Chute_Machine_Yellow")
    # Open crate overflowing with colorful pastel balls + spilled foam cubes right beneath the chute!
    build_spilled_toy_crate(col_zone_b, location=(-7.65, 2.05, 0.0))
    for idx, (cx, cy, yaw, mkey) in enumerate((
        (-6.60, 2.35, 18, "Mat_PastelCoral"),
        (-6.85, 1.55, -22, "Mat_PastelYellow"),
        (-8.65, 1.65, 32, "Mat_PastelSky"),
    )):
        place_asset(proto_map, "FoamCube_Soft", col_zone_b, (cx, cy, 0.0), (0, 0, yaw), label=f"ModeSelect_SpillCube_{idx+1}", mesh_override_map={"FoamCube_Soft": cube_vars[mkey]})
    place_asset(proto_map, "Box_Cardboard_Closed", col_zone_b, (-10.2, 2.8, 0.0), (0, 0, 15), label="ModeSelect_LeftBox_1")
    place_asset(proto_map, "Box_Cardboard_Open", col_zone_b, (-10.1, 2.8, box_h), (0, 0, -10), label="ModeSelect_LeftBox_2")

    # Front-Right: Chunky Wooden Workbench / Pallet Table (top Z = 0.86m) + Plush_Prop_Bear + Anchor_ModeSelect_Gira!
    place_asset(proto_map, "Workbench_Pallet_Table", col_zone_b, (-3.35, 0.15, 0.0), (0, 0, 24), label="Workbench_Pallet_Table")
    place_asset(proto_map, "Plush_Prop_Bear", col_zone_b, (-2.65, 0.48, 0.86), (0, 0, -32), label="ModeSelect_TableBear")
    create_empty("Anchor_ModeSelect_Gira", col_anchors, location=(-3.65, -0.05, 0.86), rot_euler=(0.0, 0.0, math.radians(-18)))

    # Camera Anchor B1: Mode Select (Machine back-left, Workbench front-right, open center for 3 Mode cards!)
    cam_mode_anchor = create_camera_anchor("Anchor_Cam_ModeSelect", col_anchors, loc=(-5.85, -5.85, 2.30), target=(-6.05, 2.40, 1.55))

    # Camera Anchor B2: Lobbies (wide cozy workshop + trusses/lamps/bunting backdrop for soft DoF behind table)
    create_camera_anchor("Anchor_Cam_Lobbies", col_anchors, loc=(-8.40, -7.60, 4.55), target=(1.40, 2.60, 2.35))

    # ------------------------------------------------------------------
    # 5. ZONE C — CHARACTERS & OPTIONS (`Crate_Pedestal_Hazard` + Warm Spotlight Lamp)
    # ------------------------------------------------------------------
    crate_pos = (7.60, 1.80, 0.0)
    crate_yaw = 18.0
    place_asset(proto_map, "Crate_Pedestal_Hazard", col_zone_c, crate_pos, (0, 0, crate_yaw), label="Crate_Pedestal_Hazard")

    # Exact top center showcase Empty (Z = 1.06m) for Unity to spawn/spin the selected character (or Gira + wrench!)
    create_empty("Anchor_CharacterShowcase", col_anchors, location=(7.60, 1.80, 1.06), rot_euler=(0.0, 0.0, math.radians(18)))

    # Supporting cozy workshop details around pedestal (cardboard box + cartoon wrench seated cleanly on top!)
    place_asset(proto_map, "Box_Cardboard_Closed", col_zone_c, (9.45, 2.45, 0.0), (0, 0, -14), label="CharZone_SideBox_1")
    place_asset(proto_map, "Prop_Wrench_Cartoon", col_zone_c, (9.40, 2.35, box_h + 0.025), (0, 0, 38), label="CharZone_DecorWrench")
    place_asset(proto_map, "FoamCube_Soft", col_zone_c, (9.20, 1.20, 0.0), (0, 0, 22), label="CharZone_SideCube_1", mesh_override_map={"FoamCube_Soft": cube_vars["Mat_PastelOrange"]})
    place_asset(proto_map, "Pallet_Wood", col_zone_c, (7.40, 5.80, 0.0), (0, 0, -6), label="CharZone_BackPallet")
    place_asset(proto_map, "Box_Cardboard_Closed", col_zone_c, (7.30, 5.75, 0.16), (0, 0, 12), label="CharZone_BackBox_1")

    # Camera Anchor C1: Characters (Pedestal + hanging lamp in RIGHT third w/ headroom for Gira; LEFT 2/3 open for UI!)
    cam_chars_anchor = create_camera_anchor("Anchor_Cam_Characters", col_anchors, loc=(4.85, -3.95, 2.40), target=(6.10, 2.10, 2.25))

    # Camera Anchor C2: Options (cozy tighter framing of pedestal on right third for Gira + wrench)
    create_camera_anchor("Anchor_Cam_Options", col_anchors, loc=(5.30, -3.25, 2.45), target=(6.55, 1.95, 2.20))

    return {
        "cam_main_anchor": cam_main_anchor,
        "cam_mode_anchor": cam_mode_anchor,
        "cam_chars_anchor": cam_chars_anchor,
    }


def setup_workshop_lighting_and_cameras(anchors):
    """Warm Pixar-style cozy workshop studio lighting + 3 render cameras synced 1:1 to Anchor_Cam_*."""
    col_studio = ensure_collection("_Preview_Studio")

    # Warm overhead workshop area fill lights (preview only, excluded from Unity FBX)
    for name, loc, energy, sx, sy, color, shadow in [
        ("Workshop_KeyWarm_Center", (0.0, 0.0, 6.8), 2600.0, 12.0, 10.0, (1.0, 0.90, 0.74), True),
        ("Workshop_Fill_MainHero", (2.2, -2.2, 5.2), 1400.0, 4.0, 4.0, (1.0, 0.92, 0.76), False),
        ("Workshop_Fill_ModeSelect", (-5.8, 1.8, 5.4), 1600.0, 6.0, 5.0, (1.0, 0.90, 0.74), False),
        ("Workshop_Fill_BackShelves", (1.5, 6.5, 5.8), 1400.0, 12.0, 3.0, (1.0, 0.88, 0.72), False),
    ]:
        ad = bpy.data.lights.new(name, type="AREA")
        ad.energy = energy
        ad.shape = "RECTANGLE"
        ad.size = sx
        ad.size_y = sy
        ad.color = color
        ad.use_shadow = shadow
        ao = bpy.data.objects.new(name, ad)
        ao.location = loc
        col_studio.objects.link(ao)

    # Dedicated warm golden hero spotlight directly under Zone C Lamp_Industrial_Warm onto Crate_Pedestal_Hazard!
    spot_d = bpy.data.lights.new("Workshop_CharCrate_Spot", type="SPOT")
    spot_d.energy = 3200.0
    spot_d.color = (1.0, 0.92, 0.74)
    spot_d.spot_size = math.radians(52.0)
    spot_d.spot_blend = 0.45
    spot_d.use_shadow = True
    spot_o = bpy.data.objects.new("Workshop_CharCrate_Spot", spot_d)
    spot_o.location = (7.60, 1.80, 4.35)
    col_studio.objects.link(spot_o)

    # Cozy warm ambient world
    world = bpy.data.worlds.new("MenuWorkshop_World")
    bpy.context.scene.world = world
    if world.node_tree is None:
        world.use_nodes = True
    bg = world.node_tree.nodes.get("Background")
    if bg:
        bg.inputs["Color"].default_value = (0.36, 0.28, 0.22, 1.0)
        bg.inputs["Strength"].default_value = 0.55

    def _cam_from_anchor(name, anchor_obj, lens):
        cd = bpy.data.cameras.new(name)
        cd.lens = lens
        cd.clip_end = 150.0
        co = bpy.data.objects.new(name, cd)
        co.location = anchor_obj.location.copy()
        co.rotation_euler = anchor_obj.rotation_euler.copy()
        col_studio.objects.link(co)
        return co

    cam_main = _cam_from_anchor("Camera_MenuPreview_Main", anchors["cam_main_anchor"], lens=27.0)
    cam_mode = _cam_from_anchor("Camera_MenuPreview_ModeSelect", anchors["cam_mode_anchor"], lens=28.0)
    cam_chars = _cam_from_anchor("Camera_MenuPreview_CharacterCrate", anchors["cam_chars_anchor"], lens=28.0)
    bpy.context.scene.camera = cam_main

    return cam_main, cam_mode, cam_chars, col_studio


def export_workshop_fbx(studio_col):
    """Export Menu_Workshop_Final.fbx to Unity with Scale=(1,1,1), -Z forward, +Y up, keeping all Anchor_*."""
    os.makedirs(os.path.dirname(WORKSHOP_FBX_PATH), exist_ok=True)
    studio_objs = set(studio_col.objects)

    bpy.ops.object.select_all(action="DESELECT")
    meshes = 0
    anchors = 0
    for obj in bpy.context.scene.objects:
        if obj in studio_objs:
            continue
        if obj.type in ("MESH", "EMPTY"):
            obj.select_set(True)
            if obj.type == "MESH":
                meshes += 1
            elif obj.name.startswith("Anchor_"):
                anchors += 1

    bpy.ops.export_scene.fbx(
        filepath=WORKSHOP_FBX_PATH,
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
    print(f"[EXPORTED FBX] {WORKSHOP_FBX_PATH} ({meshes} meshes, {anchors} Anchor_* empties)")


def render_view(camera_obj, out_png, res=(1600, 900)):
    os.makedirs(os.path.dirname(out_png), exist_ok=True)
    scene = bpy.context.scene
    scene.camera = camera_obj
    scene.render.engine = "BLENDER_EEVEE"
    scene.render.resolution_x = res[0]
    scene.render.resolution_y = res[1]
    scene.render.image_settings.file_format = "PNG"
    scene.render.filepath = out_png
    bpy.ops.render.render(write_still=True)
    print(f"[RENDERED] {out_png}")


def main():
    print("=" * 78)
    print("PlushWorld_FactoryKit: Assembling Menu_Workshop_Final Diorama (24m x 18m x 8m)")
    print("=" * 78)

    clear_scene()
    proto_map = append_kit_prototypes()
    print(f"Loaded {len(proto_map)} modular prototypes from {KIT_BLEND_PATH}")

    anchors = assemble_menu_workshop(proto_map)
    cam_main, cam_mode, cam_chars, col_studio = setup_workshop_lighting_and_cameras(anchors)

    os.makedirs(BLENDER_OUT_DIR, exist_ok=True)
    bpy.ops.wm.save_as_mainfile(filepath=WORKSHOP_BLEND_PATH)
    print(f"[SAVED BLEND] {WORKSHOP_BLEND_PATH}")

    export_workshop_fbx(col_studio)

    render_view(cam_main, os.path.join(RENDER_DIR, "MenuPreview_Main.png"))
    render_view(cam_mode, os.path.join(RENDER_DIR, "MenuPreview_ModeSelect.png"))
    render_view(cam_chars, os.path.join(RENDER_DIR, "MenuPreview_CharacterCrate.png"))

    print("=" * 78)
    print("SUCCESS: Menu_Workshop_Final.blend, Menu_Workshop_Final.fbx, & 3 renders ready!")
    print("=" * 78)


if __name__ == "__main__":
    main()
