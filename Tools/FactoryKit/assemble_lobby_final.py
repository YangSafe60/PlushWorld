"""
PlushWorld_FactoryKit — Reference-Faithful Final Lobby Map (32m x 28m x 8.5m)
==============================================================================
Run headlessly via Blender:
  blender --background --python Art/PlushWorld_FactoryKit/assemble_lobby_final.py

Builds the full 32m (X) x 28m (Y) x 8.5m (Z) closed PlushWorld Toy Factory Lobby:
  - 100% Closed Industrial Roof around skylights (zero skybox holes in Unity).
  - Light blue-grey 2m x 2m industrial floor (#7A8B99) + flush painted light-blue
    central arena (#4E89B8) with thin yellow ring + 8 distinct pastel FloorPads
    (FloorPad_01..08) in a wide circle with colored square outer tags.
  - ZERO trampolines (completely removed).
  - North Wall (+Y): 12x4 Giant Plushie Shelf filled with 48 pastel Plush_DisplayBox
    units (with DisplayBox_Glass & Anchor_PlushInside) + high yellow Overhead_Crane_Yellow
    + 2 Toy Story 3-prong claws physically on its rails.
  - West Wall (-X): Giant Wall Fan above Tunnel 1 -> closed U-shaped conveyor loop
    entering Tunnel 2 (ZERO loose ends!) carrying adorable Plush_Prop_* toys &
    corrected cardboard boxes + Blue/Orange/Yellow varied barrels.
  - East Wall (+X): Wide 7.6m x 3.4m x 1.4m StartPlatform_Complete with orange
    diagonal under-braces, 4.2m ramp with sloped yellow railings, Button_Base +
    separate Button_Start_Cap, Sign_Ready, Sign_Start & pillar sconces.
  - Southeast Foreground: FoamPit_Complete (8m x 5.2m) with padded yellow gym-mat
    walls, beige padded slide facing central arena & ~112 pastel foam cubes.
  - South Wall (-Y, in Collection `Lobby_SouthWall`): MapSelector_Station
    (center-left) & Vestiario_Station (Southwest, 3 lockers + sign + floor zone +
    Anchor_VestiarioTrigger).

Outputs:
  - Blender/PlushWorld_Lobby_Final.blend
  - Assets/Models/Maps/Lobby_Factory_Final.fbx
  - Blender/renders/Lobby_Preview_Main.png
  - Blender/renders/Lobby_Preview_South.png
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
from modules import factory_props

KIT_BLEND_PATH = os.path.join(PROJECT_ROOT, "Blender", "Kit", "PlushWorld_AssetKit.blend")
BLENDER_OUT_DIR = os.path.join(PROJECT_ROOT, "Blender", "Maps")
LOBBY_BLEND_PATH = os.path.join(BLENDER_OUT_DIR, "Lobby_Factory_Final.blend")
LOBBY_FBX_PATH = os.path.join(PROJECT_ROOT, "Assets", "Models", "Maps", "Lobby_Factory_Final.fbx")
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


def append_kit_prototypes():
    """Load all kit prototypes from PlushWorld_AssetKit.blend & ensure full URP palette."""
    if not os.path.exists(KIT_BLEND_PATH):
        raise FileNotFoundError(f"Master kit not found: {KIT_BLEND_PATH}")

    asset_collections = [
        "Architecture",
        "Lighting_Signage",
        "Gameplay_Interactive",
        "Factory_Props",
        "Props",
    ]
    with bpy.data.libraries.load(KIT_BLEND_PATH, link=False) as (data_from, data_to):
        data_to.collections = [c for c in asset_collections if c in data_from.collections]

    kit_core.ensure_palette_materials()

    proto_map = {}
    for col in data_to.collections:
        if col is None:
            continue
        for obj in col.objects:
            if obj.parent is None:
                proto_map[obj.name] = obj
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
    """Instantiate a kit prototype (preserving hierarchy, Scale=(1,1,1), pivots, and Anchor_* Empties)."""
    proto_root = proto_map.get(asset_name)
    if proto_root is None:
        raise KeyError(f"Prototype '{asset_name}' not found in PlushWorld_AssetKit.blend")

    def _clone_tree(src, parent_new=None, is_root=False):
        dup = src.copy()
        if src.data is not None:
            if mesh_override_map and src.name in mesh_override_map:
                dup.data = mesh_override_map[src.name]
            else:
                dup.data = src.data

        if is_root and label:
            dup.name = label
        elif src.name.startswith("Anchor_"):
            dup.name = f"{src.name}_{label}" if (label and src.name == "Anchor_PlushInside") else src.name
        elif src.name in (
            "Button_Base", "Button_Start_Cap",
            "Fan_Housing", "Fan_Blades",
            "Claw_Trolley", "Claw_Head", "Claw_Prong_1", "Claw_Prong_2", "Claw_Prong_3",
            "DisplayBox_Glass",
            "MapSelector_Frame", "MapSelector_Screen", "MapSelector_BtnLeft", "MapSelector_BtnRight",
            "Vestiario_Locker_1", "Vestiario_Locker_2", "Vestiario_Locker_3",
            "Vestiario_Sign_Frame", "Vestiario_FloorZone",
            "StartPlatform_Structure", "StartPlatform_Button",
            "FoamPit_Frame", "FoamPit_Cubes",
        ):
            if src.name.startswith("Claw_") or src.name == "DisplayBox_Glass":
                dup.name = f"{label}_{src.name}" if label else src.name
            else:
                dup.name = src.name
        else:
            dup.name = f"{label}_{src.name}" if label else f"{src.name}_inst"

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


def assemble_lobby_final(proto_map):
    col_floor = ensure_collection("Lobby_Floor_Center")
    col_north = ensure_collection("Lobby_NorthWall")
    col_south = ensure_collection("Lobby_SouthWall")  # Separate collection for easy preview toggle!
    col_sides = ensure_collection("Lobby_EastWestWalls")
    col_roof = ensure_collection("Lobby_Roof_Closed")
    col_ceil = ensure_collection("Lobby_Ceiling_Pipes")
    col_east = ensure_collection("Lobby_East_StartPlatform")
    col_west = ensure_collection("Lobby_West_ConveyorFan")
    col_foam = ensure_collection("Lobby_SE_FoamPit")
    col_props = ensure_collection("Lobby_Props")

    # ------------------------------------------------------------------
    # 0. LIGHT BLUE-GREY INDUSTRIAL FLOOR (32m x 28m = 8x7 tiles of 4m)
    # ------------------------------------------------------------------
    floor_xs = (-14.0, -10.0, -6.0, -2.0, 2.0, 6.0, 10.0, 14.0)
    floor_ys = (-12.0, -8.0, -4.0, 0.0, 4.0, 8.0, 12.0)
    for ix, fx in enumerate(floor_xs):
        for iy, fy in enumerate(floor_ys):
            place_asset(proto_map, "Floor_FactoryTiles", col_floor, (fx, fy, 0.0), label=f"FloorTile_{ix}_{iy}")

    # ------------------------------------------------------------------
    # 1. FOUR CLOSED WALLS (32m x 28m, Height 8.5m: Lower 4.0m + Upper 4.5m)
    # ------------------------------------------------------------------
    # North Wall (Y = +14.0, 8 modules)
    for i, wx in enumerate(floor_xs):
        place_asset(proto_map, "Wall_Modular_4m", col_north, (wx, 14.0, 0.0), (0, 0, 0), label=f"Wall_North_Low_{i+1}")
        place_asset(proto_map, "Wall_Upper_4m", col_north, (wx, 14.0, 4.0), (0, 0, 0), label=f"Wall_North_High_{i+1}")

    # South Wall (Y = -14.0, 8 modules -> separate Collection `Lobby_SouthWall`)
    for i, wx in enumerate(floor_xs):
        place_asset(proto_map, "Wall_Modular_4m", col_south, (wx, -14.0, 0.0), (0, 0, 180), label=f"Wall_South_Low_{i+1}")
        place_asset(proto_map, "Wall_Upper_4m", col_south, (wx, -14.0, 4.0), (0, 0, 180), label=f"Wall_South_High_{i+1}")

    # West Wall (X = -16.0) & East Wall (X = +16.0, 7 modules each)
    for i, wy in enumerate(floor_ys):
        place_asset(proto_map, "Wall_Modular_4m", col_sides, (-16.0, wy, 0.0), (0, 0, 90), label=f"Wall_West_Low_{i+1}")
        place_asset(proto_map, "Wall_Upper_4m", col_sides, (-16.0, wy, 4.0), (0, 0, 90), label=f"Wall_West_High_{i+1}")
        place_asset(proto_map, "Wall_Modular_4m", col_sides, (16.0, wy, 0.0), (0, 0, -90), label=f"Wall_East_Low_{i+1}")
        place_asset(proto_map, "Wall_Upper_4m", col_sides, (16.0, wy, 4.0), (0, 0, -90), label=f"Wall_East_High_{i+1}")

    # Tall Yellow Structural Pillars (Z = 0..8.5m using unscaled stacked pillars at Z=0, 3.0, 4.5 -> Scale=1,1,1)
    pillar_specs = [
        ("Pillar_NW", col_north, -15.55, 13.55),
        ("Pillar_NE", col_north, 15.55, 13.55),
        ("Pillar_N_Left", col_north, -10.40, 13.55),
        ("Pillar_N_Right", col_north, 8.80, 13.55),
        ("Pillar_SW", col_south, -15.55, -13.55),
        ("Pillar_SE", col_south, 15.55, -13.55),
        ("Pillar_S_Left", col_south, -6.50, -13.55),
        ("Pillar_S_Right", col_south, 2.50, -13.55),
        ("Pillar_W_North", col_sides, -15.55, 7.60),
        ("Pillar_W_Mid", col_sides, -15.55, -1.20),
        ("Pillar_W_South", col_sides, -15.55, -9.80),
        ("Pillar_E_North", col_sides, 15.55, 8.20),
        ("Pillar_E_Mid", col_sides, 15.55, -0.40),
        ("Pillar_E_South", col_sides, 15.55, -9.20),
    ]
    for pname, pcol, px, py in pillar_specs:
        place_asset(proto_map, "Pillar_Industrial_Yellow", pcol, (px, py, 0.0), label=f"{pname}_Bot")
        place_asset(proto_map, "Pillar_Industrial_Yellow", pcol, (px, py, 3.2), label=f"{pname}_Mid")
        place_asset(proto_map, "Pillar_Industrial_Yellow", pcol, (px, py, 4.5), label=f"{pname}_Top")

    # ------------------------------------------------------------------
    # 2. NORTH WALL (+Y) — 12x4 GIANT PLUSHIE SHELF + 48 PASTEL BOXES + CRANE + 2 CLAWS
    # ------------------------------------------------------------------
    proto_box = proto_map["Plush_DisplayBox"]
    body_proto = next(c for c in proto_box.children if "Body" in c.name)
    pastel_box_mats = ["Mat_PastelPink", "Mat_PastelBlue", "Mat_PastelYellow", "Mat_PastelGreen", "Mat_PastelPurple"]
    pastel_box_variants = create_material_variants(body_proto.data, "DisplayBox_Body", "Mat_Pastel", pastel_box_mats)

    shelf_deck_zs = (0.16, 1.46, 2.76, 4.06)
    num_cols = 12
    shelf_center_x = -0.80  # Centered cleanly between Pillar_N_Left (-10.4) & Pillar_N_Right (+8.8)
    start_x = shelf_center_x - (num_cols - 1) * 1.40 * 0.5

    # Build a SINGLE unified Z-fighting-free 12x4 continuous shelf grid (13 single blue pillars + continuous beams)
    # Named starting with "PlushShelf_Col_" so Unity LobbySetupModule shelf-bounds detection matches automatically!
    kit_core.ensure_palette_materials()
    factory_props.build_shelf_plush_display_grid(
        col_north,
        num_cols=num_cols,
        col_w=1.40,
        location=(shelf_center_x, 13.40, 0.0),
        name="PlushShelf_Col_UnifiedGrid",
    )

    for col_idx in range(num_cols):
        sx = start_x + col_idx * 1.40
        for row_idx, dz in enumerate(shelf_deck_zs):
            color_key = pastel_box_mats[(col_idx * 2 + row_idx) % len(pastel_box_mats)]
            yaw = ((col_idx * 7 + row_idx * 13) % 7 - 3) * 1.1
            box_label = f"PlushBox_C{col_idx + 1:02d}_R{row_idx + 1}"
            place_asset(
                proto_map,
                "Plush_DisplayBox",
                col_north,
                (sx, 13.36, dz + 0.006),  # +6mm clean seating clearance above shelf deck (zero bottom Z-fighting)
                (0, 0, yaw),
                label=box_label,
                mesh_override_map={"DisplayBox_Body": pastel_box_variants[color_key]},
            )

    # High clean yellow overhead crane rail right in front of the North plushie shelf
    crane_y = 11.75
    crane_z = 6.95
    place_asset(proto_map, "Overhead_Crane_Yellow", col_north, (shelf_center_x, crane_y, crane_z), (0, 0, 0), label="Lobby_Overhead_Crane")

    # 2 Toy Story 3-prong Claws physically seated on the yellow crane rails!
    place_asset(proto_map, "Claw_Grabber_3Prong", col_north, (shelf_center_x - 4.40, crane_y, crane_z + 0.12), (0, 0, 0), label="Claw_Left")
    place_asset(proto_map, "Claw_Grabber_3Prong", col_north, (shelf_center_x + 4.20, crane_y, crane_z + 0.12), (0, 0, 0), label="Claw_Right")

    # ------------------------------------------------------------------
    # 3. EAST WALL (+X, RIGHT) — WIDE START PLATFORM + RAMP WITH RAILINGS + SIGNS
    # ------------------------------------------------------------------
    # Main stage spans Y in [0.0..7.6], X in [12.4..15.8], H=1.4m; ramp descends to Y = -4.2!
    place_asset(
        proto_map,
        "StartPlatform_Complete",
        col_east,
        (14.10, 3.80, 0.0),
        (0, 0, 0),
        label="StartPlatform_Complete",
    )

    # East Wall Signage directly behind the Host START Platform:
    # - Sign_Ready ("READY: 8 / 8"): dark screen with thick yellow bezel
    # - Sign_Start ("START"): smaller rounded square warm beige/yellow plaque underneath
    place_asset(proto_map, "Sign_Frame_Large", col_east, (15.72, 4.00, 5.15), (0, 0, -90), label="Sign_Ready")
    place_asset(proto_map, "Sign_Frame_Small", col_east, (15.72, 4.00, 3.45), (0, 0, -90), label="Sign_Start")

    # Warm glowing wall sconces mounted on the flanking East yellow pillars
    place_asset(proto_map, "Lamp_Wall_Sconce", col_east, (15.22, 8.20, 3.55), (0, 0, -90), label="Sconce_East_North")
    place_asset(proto_map, "Lamp_Wall_Sconce", col_east, (15.22, -0.40, 3.55), (0, 0, -90), label="Sconce_East_South")

    # Tidy small cardboard boxes arranged beside the foot of the START ramp (keeping ramp clear!)
    place_asset(proto_map, "Box_Cardboard_Closed", col_props, (11.55, -1.80, 0.0), (0, 0, 12), label="East_Ramp_Box1")
    place_asset(proto_map, "Box_Cardboard_Closed", col_props, (11.35, -2.75, 0.0), (0, 0, -18), label="East_Ramp_Box2")
    place_asset(proto_map, "Box_Cardboard_Open", col_props, (11.55, -1.80, 0.62), (0, 0, -8), label="East_Ramp_Box3")

    # ------------------------------------------------------------------
    # 4. SOUTHEAST FOREGROUND — GIANT PADDED FOAM PIT (`FoamPit_Complete`)
    # ------------------------------------------------------------------
    # Placed cleanly in SE foreground corner (center X=+10.4, Y=-10.3; Y_max=-7.7 -> 3.5m clear aisle to START ramp!)
    # Slide faces North (+Y) / North-West toward the central blue arena!
    place_asset(
        proto_map,
        "FoamPit_Complete",
        col_foam,
        (10.40, -10.30, 0.0),
        (0, 0, 12),
        label="FoamPit_Complete",
    )

    # ------------------------------------------------------------------
    # 5. WEST WALL (-X, LEFT) — CLOSED U-SHAPED CONVEYOR LOOP + GIANT FAN + PLUSHIES + BARRELS
    # ------------------------------------------------------------------
    # Tunnel 1 (under Giant Wall Fan) at Y = +4.5
    place_asset(proto_map, "Conveyor_Tunnel", col_west, (-14.95, 4.50, 0.0), (0, 0, -90), label="West_Conveyor_Tunnel_In")
    place_asset(proto_map, "Conveyor_Straight_2m", col_west, (-14.50, 4.50, 0.0), (0, 0, -90), label="West_Conveyor_Out")
    place_asset(proto_map, "Conveyor_Curve_90", col_west, (-12.00, 4.50, 0.0), (0, 0, -90), label="West_Conveyor_Curve_Top")

    # Straight corridor run along X = -12.0 from Y = +3.0 down to Y = -5.0
    for idx, cy in enumerate((2.0, 0.0, -2.0, -4.0)):
        place_asset(proto_map, "Conveyor_Straight_2m", col_west, (-12.00, cy, 0.0), (0, 0, 180), label=f"West_Conveyor_Run_{idx+1}")

    # Curve 2 turning cleanly back into Tunnel 2 on West wall at Y = -6.5 (ZERO loose ends!)
    place_asset(proto_map, "Conveyor_Curve_90", col_west, (-12.00, -6.50, 0.0), (0, 0, 180), label="West_Conveyor_Curve_Bot")
    place_asset(proto_map, "Conveyor_Straight_2m", col_west, (-14.50, -6.50, 0.0), (0, 0, 90), label="West_Conveyor_In")
    place_asset(proto_map, "Conveyor_Tunnel", col_west, (-14.95, -6.50, 0.0), (0, 0, -90), label="West_Conveyor_Tunnel_Out")

    # Giant Industrial Wall Fan mounted directly above Tunnel 1 on West wall!
    place_asset(proto_map, "Fan_Industrial_Giant", col_west, (-15.42, 4.50, 4.25), (0, 0, -90), label="West_Wall_Fan")

    # Cute Plushie Props & Cardboard Boxes riding on the conveyor belt (Z = 0.56)!
    place_asset(proto_map, "Plush_Prop_Dino", col_props, (-13.60, 4.50, 0.56), (0, 0, -55), label="Conveyor_Plush_Dino")
    place_asset(proto_map, "Plush_Prop_Bear", col_props, (-12.00, 2.10, 0.56), (0, 0, -35), label="Conveyor_Plush_Bear")
    place_asset(proto_map, "Box_Cardboard_Closed", col_props, (-12.00, 0.35, 0.56), (0, 0, 12), label="Conveyor_Box_1")
    place_asset(proto_map, "Plush_Cushion", col_props, (-12.00, -1.25, 0.56), (0, 0, 28), label="Conveyor_Plush_Cushion")
    place_asset(proto_map, "Plush_Prop_Bunny", col_props, (-12.00, -2.85, 0.56), (0, 0, -20), label="Conveyor_Plush_Bunny")
    place_asset(proto_map, "Box_Cardboard_Open", col_props, (-12.00, -4.35, 0.56), (0, 0, -14), label="Conveyor_Box_2")

    # Varied-color Industrial Barrels (Blue, Orange, Yellow!) + small boxes grouped cleanly beside West wall
    barrel_proto = proto_map["Barrel_Industrial"]
    barrel_variants = create_material_variants(
        barrel_proto.data,
        "Barrel_Var",
        "Mat_Barrel",
        ["Mat_BarrelBlue", "Mat_BarrelOrange", "Mat_BarrelYellow"],
    )
    place_asset(proto_map, "Barrel_Industrial", col_props, (-14.70, 1.50, 0.0), (0, 0, 10), label="West_Barrel_Blue", mesh_override_map={"Barrel_Industrial": barrel_variants["Mat_BarrelBlue"]})
    place_asset(proto_map, "Barrel_Industrial", col_props, (-14.80, 0.45, 0.0), (0, 0, 45), label="West_Barrel_Orange", mesh_override_map={"Barrel_Industrial": barrel_variants["Mat_BarrelOrange"]})
    place_asset(proto_map, "Barrel_Industrial", col_props, (-14.55, -0.55, 0.0), (0, 0, -30), label="West_Barrel_Yellow", mesh_override_map={"Barrel_Industrial": barrel_variants["Mat_BarrelYellow"]})

    place_asset(proto_map, "Box_Cardboard_Closed", col_props, (-14.60, -2.30, 0.0), (0, 0, 14), label="West_Floor_Box1")
    place_asset(proto_map, "Box_Cardboard_Open", col_props, (-14.50, -3.35, 0.0), (0, 0, -10), label="West_Floor_Box2")
    place_asset(proto_map, "Box_Cardboard_Closed", col_props, (-14.60, -2.30, 0.62), (0, 0, -22), label="West_Floor_Box3")
    place_asset(proto_map, "Plush_Prop_Bear", col_props, (-10.20, 4.90, 0.0), (0, 0, -40), label="Floor_Plush_Bear_NW")
    place_asset(proto_map, "Plush_Cushion", col_props, (-10.10, -2.20, 0.0), (0, 0, 18), label="Floor_Plush_Cushion_W")

    # West pillar sconces
    place_asset(proto_map, "Lamp_Wall_Sconce", col_west, (-15.22, 7.60, 3.55), (0, 0, 90), label="Sconce_West_North")
    place_asset(proto_map, "Lamp_Wall_Sconce", col_west, (-15.22, -1.20, 3.55), (0, 0, 90), label="Sconce_West_Mid")

    # ------------------------------------------------------------------
    # 6. CENTER ARENA — FLUSH BLUE PAINTED ZONE + 8 PASTEL CIRCULAR PADS (ZERO TRAMPOLINES!)
    # ------------------------------------------------------------------
    arena_cx, arena_cy = -0.80, 0.80
    place_asset(proto_map, "Mat_CentralArena_Circular", col_floor, (arena_cx, arena_cy, 0.0), label="Lobby_CentralArena_Paint")

    # 8 Separate Pastel Floor Pads (FloorPad_01 .. FloorPad_08) arranged in a wide circle (R = 4.30m)
    pad_proto = proto_map["Floor_Pad_Numbered"]
    pad_colors = [
        "Mat_PastelYellow",  # FloorPad_01
        "Mat_PastelCoral",   # FloorPad_02
        "Mat_PastelGreen",   # FloorPad_03
        "Mat_PastelOrange",  # FloorPad_04
        "Mat_BarrelOrange",  # FloorPad_05
        "Mat_BarrelBlue",    # FloorPad_06
        "Mat_PastelSky",     # FloorPad_07
        "Mat_PastelPurple",  # FloorPad_08
    ]
    pad_variants = create_material_variants(pad_proto.data, "FloorPad_Mesh", "Mat_Pastel", pad_colors)

    ring_r = 4.30
    for i in range(8):
        # Place clockwise starting top-left matching reference layout
        ang = math.radians(112.5 - i * 45.0)
        fx = arena_cx + ring_r * math.cos(ang)
        fy = arena_cy + ring_r * math.sin(ang)
        # Rotate pad so its outer colored square tab (-Y local) points cleanly radially outward!
        tab_yaw = math.degrees(ang) + 90.0
        col_mat = pad_colors[i]
        place_asset(
            proto_map,
            "Floor_Pad_Numbered",
            col_floor,
            (fx, fy, 0.012),
            (0, 0, tab_yaw),
            label=f"FloorPad_{i + 1:02d}",
            mesh_override_map={"Floor_Pad_Numbered": pad_variants[col_mat]},
        )

    # ------------------------------------------------------------------
    # 7. SOUTH WALL (-Y, FRONT — in `Lobby_SouthWall`!)
    #    MapSelector_Station (Center-Left) + Vestiario_Station (Southwest)
    # ------------------------------------------------------------------
    place_asset(
        proto_map,
        "MapSelector_Station",
        col_south,
        (-2.00, -13.48, 0.0),
        (0, 0, 180),
        label="MapSelector_Station",
    )
    place_asset(
        proto_map,
        "Vestiario_Station",
        col_south,
        (-10.80, -13.35, 0.0),
        (0, 0, 180),
        label="Vestiario_Station",
    )
    place_asset(proto_map, "Lamp_Wall_Sconce", col_south, (-6.50, -13.22, 3.55), (0, 0, 180), label="Sconce_South_Left")
    place_asset(proto_map, "Lamp_Wall_Sconce", col_south, (2.50, -13.22, 3.55), (0, 0, 180), label="Sconce_South_Right")

    # ------------------------------------------------------------------
    # 8. 100% CLOSED ROOF (Z=8.45m), MEDIUM BLUE-GREY TRUSSES, LIGHT-GREY PIPES & LAMPS
    # ------------------------------------------------------------------
    # 8x7 grid of 4m x 4m solid closed roof panels; leave exact 2 bays for glowing Skylight_Frames!
    skylight_bays = {(-6.0, 0.0), (6.0, 0.0), (-6.0, 8.0), (6.0, 8.0)}
    for ix, rx in enumerate(floor_xs):
        for iy, ry in enumerate(floor_ys):
            if (rx, ry) in skylight_bays:
                place_asset(proto_map, "Skylight_Frame", col_roof, (rx, ry, 8.40), label=f"Lobby_Skylight_{ix}_{iy}")
            else:
                place_asset(proto_map, "Roof_Panel_4x4", col_roof, (rx, ry, 8.38), label=f"RoofPanel_{ix}_{iy}")

    # Medium blue-grey ceiling trusses high at Z = 7.98m (4 clean rows across 32m span)
    for r_idx, ty in enumerate((-9.5, -3.0, 3.5, 10.5)):
        t_col = col_south if ty < -8.0 else col_ceil
        for s_idx, tx in enumerate(floor_xs):
            place_asset(proto_map, "Ceiling_Truss_4m", t_col, (tx, ty, 7.98), label=f"CeilingTruss_R{r_idx+1}_S{s_idx+1}")

    # Hanging industrial pendant lamps from high ceiling trusses (Z = 7.68m -> shade bottom 6.50m)
    for idx, (lx, ly) in enumerate([
        (-8.0, 3.5), (0.0, 3.5), (8.0, 3.5),
        (-8.0, -3.0), (0.0, -3.0), (8.0, -3.0),
    ]):
        place_asset(proto_map, "Lamp_Industrial_Hanging", col_ceil, (lx, ly, 7.68), label=f"HangingLamp_{idx+1}")

    # Continuous BRIGHT LIGHT-GREY Perimeter Pipes around all 4 walls at Z = 7.10m!
    pipe_z = 7.10
    # North & South horizontal runs (X in [-14.45 .. +14.45], meets corner elbows at +/-14.45)
    ns_pipe_xs = (-13.45, -11.45, -9.45, -7.45, -5.45, -3.45, -1.45, 0.0, 1.45, 3.45, 5.45, 7.45, 9.45, 11.45, 13.45)
    for i, px in enumerate(ns_pipe_xs):
        place_asset(proto_map, "Pipe_Straight_2m", col_north, (px, 13.45, pipe_z), (0, 0, 0), label=f"Pipe_North_{i+1}")
        place_asset(proto_map, "Pipe_Straight_2m", col_south, (px, -13.45, pipe_z), (0, 0, 0), label=f"Pipe_South_{i+1}")
    for i, px in enumerate((-12.0, -6.0, 0.0, 6.0, 12.0)):
        place_asset(proto_map, "Pipe_Bracket", col_north, (px, 13.79, pipe_z), (0, 0, 180), label=f"PipeBracket_North_{i+1}")
        place_asset(proto_map, "Pipe_Bracket", col_south, (px, -13.79, pipe_z), (0, 0, 0), label=f"PipeBracket_South_{i+1}")

    # West & East horizontal runs (Y in [-12.45 .. +12.45])
    ew_pipe_ys = (-11.45, -9.45, -7.45, -5.45, -3.45, -1.45, 0.0, 1.45, 3.45, 5.45, 7.45, 9.45, 11.45)
    for i, py in enumerate(ew_pipe_ys):
        place_asset(proto_map, "Pipe_Straight_2m", col_sides, (-15.45, py, pipe_z), (0, 0, 90), label=f"Pipe_West_{i+1}")
        place_asset(proto_map, "Pipe_Straight_2m", col_sides, (15.45, py, pipe_z), (0, 0, 90), label=f"Pipe_East_{i+1}")
    for i, py in enumerate((-10.0, -4.0, 2.0, 8.0)):
        place_asset(proto_map, "Pipe_Bracket", col_sides, (-15.79, py, pipe_z), (0, 0, -90), label=f"PipeBracket_West_{i+1}")
        place_asset(proto_map, "Pipe_Bracket", col_sides, (15.79, py, pipe_z), (0, 0, 90), label=f"PipeBracket_East_{i+1}")

    # 4 Seamless Corner 90-deg Pipe Elbows
    place_asset(proto_map, "Pipe_Corner_90", col_north, (-15.45, 13.45, pipe_z), (0, 0, 180), label="Pipe_Corner_NW")
    place_asset(proto_map, "Pipe_Corner_90", col_north, (15.45, 13.45, pipe_z), (0, 0, 90), label="Pipe_Corner_NE")
    place_asset(proto_map, "Pipe_Corner_90", col_south, (-15.45, -13.45, pipe_z), (0, 0, -90), label="Pipe_Corner_SW")
    place_asset(proto_map, "Pipe_Corner_90", col_south, (15.45, -13.45, pipe_z), (0, 0, 0), label="Pipe_Corner_SE")

    return {
        "north": col_north,
        "south": col_south,
        "roof": col_roof,
        "ceil": col_ceil,
    }


def setup_lighting_and_cameras():
    col_studio = ensure_collection("_Preview_Studio")

    # Bright, warm, playful toy-factory indoor lighting matching reference
    for name, loc, size_x, size_y, energy, color in [
        ("Skylight_Main_W", (-6.0, 2.0, 7.6), 8.0, 10.0, 2200.0, (1.0, 0.96, 0.89)),
        ("Skylight_Main_E", (6.0, 2.0, 7.6), 8.0, 10.0, 2200.0, (1.0, 0.96, 0.89)),
        ("Fill_NorthShelf", (-0.8, 9.0, 5.2), 14.0, 3.0, 1100.0, (1.0, 0.97, 0.92)),
        ("Fill_SouthWall", (-4.0, -7.5, 5.2), 14.0, 3.0, 1200.0, (0.96, 0.98, 1.0)),
        ("Fill_FoamPit", (9.5, -7.5, 5.5), 7.0, 6.0, 900.0, (1.0, 0.95, 0.88)),
    ]:
        ad = bpy.data.lights.new(name, type="AREA")
        ad.energy = energy
        ad.shape = "RECTANGLE"
        ad.size = size_x
        ad.size_y = size_y
        ad.color = color
        ao = bpy.data.objects.new(name, ad)
        ao.location = loc
        col_studio.objects.link(ao)

    # Gentle warm key sun for soft directional shadows (active in cutaway previews)
    sun_d = bpy.data.lights.new("Lobby_WarmSun", type="SUN")
    sun_d.energy = 1.6
    sun_d.color = (1.0, 0.95, 0.86)
    sun = bpy.data.objects.new("Lobby_WarmSun", sun_d)
    sun.rotation_euler = (math.radians(46), math.radians(20), math.radians(-32))
    col_studio.objects.link(sun)

    world = bpy.data.worlds.new("Lobby_Final_World")
    bpy.context.scene.world = world
    if world.node_tree is None:
        world.use_nodes = True
    bg = world.node_tree.nodes.get("Background")
    if bg:
        bg.inputs["Color"].default_value = (0.58, 0.64, 0.72, 1.0)
        bg.inputs["Strength"].default_value = 0.65

    def _make_cam(name, loc, target, lens=24.0):
        cd = bpy.data.cameras.new(name)
        cd.lens = lens
        cd.clip_end = 200.0
        co = bpy.data.objects.new(name, cd)
        co.location = Vector(loc)
        direction = Vector(target) - co.location
        co.rotation_euler = direction.to_track_quat("-Z", "Y").to_euler()
        col_studio.objects.link(co)
        return co

    # Camera 1: Main Hero Elevated Isometric Angle matching reference image!
    # Frames the entire 12x4 Shelf + 2 Claws, Giant Wall Fan + Barrels + Conveyor + Plushies,
    # Central Painted Circular Arena + 8 Pastel Pads, East START Platform + Ramp, AND Foreground SE Foam Pit!
    cam_main = _make_cam("Camera_Preview_Main", (-2.4, -21.8, 10.8), (0.6, -0.4, 1.2), lens=21.5)

    # Camera 2: South Wall View showing MapSelector_Station (Center-Left) and Vestiario_Station (Southwest)
    cam_south = _make_cam("Camera_Preview_South", (-3.5, 7.5, 5.4), (-5.0, -12.0, 1.9), lens=24.0)

    bpy.context.scene.camera = cam_main
    return cam_main, cam_south, col_studio


def export_lobby_fbx(studio_col):
    """
    Export the entire 4-wall + closed-roof Lobby (ALL meshes + ALL Anchor_* Empties,
    excluding preview lights/cameras) to Unity FBX with Scale=(1,1,1), -Z forward, +Y up.
    """
    os.makedirs(os.path.dirname(LOBBY_FBX_PATH), exist_ok=True)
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
        filepath=LOBBY_FBX_PATH,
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
    print(f"[EXPORTED FBX] {LOBBY_FBX_PATH} ({exported_meshes} meshes, {exported_anchors} Anchor_* empties)")


def render_view(camera_obj, out_png, hide_collections=()):
    os.makedirs(os.path.dirname(out_png), exist_ok=True)
    scene = bpy.context.scene
    scene.camera = camera_obj
    scene.render.engine = "BLENDER_EEVEE"
    scene.render.resolution_x = 1600
    scene.render.resolution_y = 900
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
    print("=" * 76)
    print("PlushWorld_FactoryKit: Assembling Final Reference Lobby (32m x 28m x 8.5m)")
    print("=" * 76)

    clear_scene()
    proto_map = append_kit_prototypes()
    print(f"Loaded {len(proto_map)} modular prototypes from {KIT_BLEND_PATH}")

    cols = assemble_lobby_final(proto_map)
    cam_main, cam_south, col_studio = setup_lighting_and_cameras()

    # Save master Lobby .blend with ALL 4 walls + closed roof visible
    os.makedirs(BLENDER_OUT_DIR, exist_ok=True)
    bpy.ops.wm.save_as_mainfile(filepath=LOBBY_BLEND_PATH)
    print(f"[SAVED BLEND] {LOBBY_BLEND_PATH}")

    # Export complete 4-wall + closed-roof Unity FBX (all movable parts & Anchor_* preserved)
    export_lobby_fbx(col_studio)

    # Render 2 clean validation previews (hiding only the near cutaway wall/roof for Main camera)
    main_png = os.path.join(RENDER_DIR, "Lobby_Preview_Main.png")
    south_png = os.path.join(RENDER_DIR, "Lobby_Preview_South.png")

    render_view(cam_main, main_png, hide_collections=(cols["south"], cols["roof"]))
    render_view(cam_south, south_png, hide_collections=(cols["north"],))

    print("=" * 76)
    print("SUCCESS: Lobby_Final.blend, Lobby_Factory_Final.fbx, and Main/South renders ready!")
    print("=" * 76)


if __name__ == "__main__":
    main()
