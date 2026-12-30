"""
PlushWorld_FactoryKit — Lobby Preview Scene Assembler
======================================================
Run headlessly via Blender:
  blender --background --python Art/PlushWorld_FactoryKit/assemble_lobby_scene.py

Creates `Art/PlushWorld_FactoryKit/PlushWorld_Lobby_Preview.blend` by instancing
the modular assets from `PlushWorld_AssetKit.blend` into a stylized toy-factory
Lobby layout (walls, pillars, connected pipes, plushie display shelves, conveyor
belt with curve & tunnel, giant wall fan, elevated platform with ramp & railings,
START button, trampoline, 8 numbered floor pads, hanging claw, and factory props)
for rapid visual validation.
"""

import math
import os
import bpy
from mathutils import Vector

SCRIPT_DIR = os.path.dirname(os.path.abspath(__file__))
KIT_BLEND_PATH = os.path.join(SCRIPT_DIR, "PlushWorld_AssetKit.blend")
LOBBY_BLEND_PATH = os.path.join(SCRIPT_DIR, "PlushWorld_Lobby_Preview.blend")

# Optional preview PNG output paths (written to Art/PlushWorld_FactoryKit/renders/)
RENDER_DIR = os.path.join(SCRIPT_DIR, "renders")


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
    """
    Append all asset objects and materials from PlushWorld_AssetKit.blend into
    a hidden prototype library so we can cleanly instance them throughout the Lobby.
    """
    if not os.path.exists(KIT_BLEND_PATH):
        raise FileNotFoundError(
            f"Master kit not found: {KIT_BLEND_PATH}. Run build_plushworld_kit.py first."
        )

    asset_collections = [
        "Architecture",
        "Lighting_Signage",
        "Gameplay_Interactive",
        "Factory_Props",
    ]
    with bpy.data.libraries.load(KIT_BLEND_PATH, link=False) as (data_from, data_to):
        data_to.collections = [c for c in asset_collections if c in data_from.collections]

    proto_map = {}
    for col in data_to.collections:
        if col is None:
            continue
        for obj in col.objects:
            if obj.parent is None:
                proto_map[obj.name] = obj
    return proto_map


def place_asset(proto_map, asset_name, target_col, location=(0.0, 0.0, 0.0), rot_deg=(0.0, 0.0, 0.0), scale=(1.0, 1.0, 1.0), label=None):
    """
    Instantiate a prototype asset (single mesh or multi-part hierarchy) into
    `target_col`, sharing mesh data blocks (true instancing) at the specified transform.
    """
    proto_root = proto_map.get(asset_name)
    if proto_root is None:
        raise KeyError(f"Asset prototype '{asset_name}' not found in master kit!")

    def _clone_tree(src, parent_new=None, is_root=False):
        dup = src.copy()
        # Share mesh data block (linked instance) for fast memory-friendly assembly
        if src.data is not None:
            dup.data = src.data
        if is_root and label:
            dup.name = label
        else:
            dup.name = f"{label}_{src.name}" if label else f"{src.name}_inst"

        target_col.objects.link(dup)
        if parent_new is not None:
            dup.parent = parent_new
            dup.matrix_parent_inverse = src.matrix_parent_inverse.copy()
            dup.location = src.location.copy()
            dup.rotation_euler = src.rotation_euler.copy()
            dup.scale = src.scale.copy()
        else:
            dup.location = Vector(location)
            dup.rotation_euler = tuple(math.radians(a) for a in rot_deg)
            dup.scale = Vector(scale)

        for child in src.children:
            _clone_tree(child, parent_new=dup, is_root=False)
        return dup

    return _clone_tree(proto_root, parent_new=None, is_root=True)


def build_lobby_floor_and_mat(env_col):
    """Add a clean factory floor slab and central play mat for visual context."""
    import bmesh

    def _make_slab(name, size, loc, mat_name):
        bm = bmesh.new()
        bmesh.ops.create_cube(bm, size=1.0)
        for v in bm.verts:
            v.co.x *= size[0]
            v.co.y *= size[1]
            v.co.z *= size[2]
        mesh = bpy.data.meshes.new(name)
        bm.to_mesh(mesh)
        bm.free()
        mat = bpy.data.materials.get(mat_name)
        if mat:
            mesh.materials.append(mat)
        obj = bpy.data.objects.new(name, mesh)
        obj.location = loc
        env_col.objects.link(obj)
        return obj

    # Warm concrete/cream factory floor (20m x 18m)
    _make_slab("Lobby_Floor_Base", (20.4, 18.4, 0.20), (0.0, 0.0, -0.10), "Mat_WarmWall")
    # Central play zone soft blue rubber mat (7.5m x 6.0m)
    _make_slab("Lobby_Center_Mat", (7.6, 5.8, 0.04), (0.0, -0.6, 0.02), "Mat_IndustrialBlue")
    # Yellow border trim around central mat
    _make_slab("Lobby_Center_Mat_Border", (8.0, 6.2, 0.025), (0.0, -0.6, 0.0125), "Mat_FactoryYellow")


def assemble_lobby(proto_map):
    col_env = ensure_collection("Lobby_Architecture")
    col_light = ensure_collection("Lobby_Lighting_Signage")
    col_game = ensure_collection("Lobby_Gameplay")
    col_props = ensure_collection("Lobby_Props")

    build_lobby_floor_and_mat(col_env)

    # ------------------------------------------------------------------
    # 1. Perimeter Walls (Back Y=+8, Left X=-10, Right X=+10, Height 4m)
    # ------------------------------------------------------------------
    # Back wall: 5 modules of 4m spanning X in [-10, +10]
    for i in range(5):
        x = -8.0 + i * 4.0
        place_asset(proto_map, "Wall_Modular_4m", col_env, (x, 8.0, 0.0), (0, 0, 0), label=f"Wall_Back_{i+1}")

    # Left wall (X=-10, Y in [-8, +8]): 4 modules
    for i in range(4):
        y = -6.0 + i * 4.0
        place_asset(proto_map, "Wall_Modular_4m", col_env, (-10.0, y, 0.0), (0, 0, 90), label=f"Wall_Left_{i+1}")

    # Right wall (X=+10, Y in [-8, +8]): 4 modules
    for i in range(4):
        y = -6.0 + i * 4.0
        place_asset(proto_map, "Wall_Modular_4m", col_env, (10.0, y, 0.0), (0, 0, -90), label=f"Wall_Right_{i+1}")

    # Industrial yellow structural pillars at wall junctions
    pillar_coords = [
        (-9.6, 7.6), (-4.0, 7.6), (4.0, 7.6), (9.6, 7.6),
        (-9.6, 0.0), (9.6, 0.0),
        (-9.6, -7.6), (9.6, -7.6),
    ]
    for idx, (px, py) in enumerate(pillar_coords):
        place_asset(proto_map, "Pillar_Industrial_Yellow", col_env, (px, py, 0.0), label=f"Pillar_{idx+1}")

    # Wall sconces mounted on inner front faces of pillars
    for idx, (px, py, rz) in enumerate([
        (-4.0, 7.30, 0), (4.0, 7.30, 0),
        (-9.30, 0.0, -90), (9.30, 0.0, 90),
    ]):
        place_asset(proto_map, "Lamp_Wall_Sconce", col_light, (px, py, 2.55), (0, 0, rz), label=f"Sconce_{idx+1}")

    # ------------------------------------------------------------------
    # 2. Connected Overhead Industrial Pipes along Back & Left Walls
    # ------------------------------------------------------------------
    pipe_z = 3.25
    # Back wall horizontal run at Y=7.48 from X=-8 to +8
    for idx, px in enumerate((-7.0, -5.0, -3.0, -1.0, 1.0, 3.0, 5.0, 7.0)):
        if idx == 3:
            place_asset(proto_map, "Pipe_TJunction", col_env, (px, 7.48, pipe_z), (0, 0, 180), label="Pipe_Back_T")
        else:
            place_asset(proto_map, "Pipe_Straight_2m", col_env, (px, 7.48, pipe_z), (0, 0, 0), label=f"Pipe_Back_{idx+1}")
    # Pipe brackets holding back wall pipe
    for idx, px in enumerate((-6.0, -2.0, 2.0, 6.0)):
        place_asset(proto_map, "Pipe_Bracket", col_env, (px, 7.82, pipe_z), (0, 0, 180), label=f"Pipe_Bracket_{idx+1}")

    # 90-deg corner elbow turning down left wall at (-8, 6.48) -> (-9.0, 6.48)
    place_asset(proto_map, "Pipe_Corner_90", col_env, (-9.0, 6.48, pipe_z), (0, 0, -90), label="Pipe_Corner_NW")
    for idx, py in enumerate((4.48, 2.48, 0.48)):
        place_asset(proto_map, "Pipe_Straight_2m", col_env, (-9.0, py, pipe_z), (0, 0, 90), label=f"Pipe_Left_{idx+1}")

    # ------------------------------------------------------------------
    # 3. Ceiling Trusses, Skylight & Pendant Lamps
    # ------------------------------------------------------------------
    for row_idx, ty in enumerate((-6.5, 4.8)):
        for span_idx, tx in enumerate((-6.0, -2.0, 2.0, 6.0)):
            place_asset(proto_map, "Ceiling_Truss_4m", col_env, (tx, ty, 4.45), label=f"Truss_{row_idx+1}_{span_idx+1}")

    place_asset(proto_map, "Skylight_Frame", col_env, (0.0, 5.0, 4.80), label="Lobby_Skylight")

    for idx, (lx, ly) in enumerate([(-5.2, 4.8), (0.0, 4.8), (5.2, 4.8)]):
        place_asset(proto_map, "Lamp_Industrial_Hanging", col_light, (lx, ly, 4.40), label=f"HangingLamp_{idx+1}")

    # Signage frames: Large central Lobby banner on back wall + 2 small signs
    place_asset(proto_map, "Sign_Frame_Large", col_light, (0.0, 7.72, 2.75), (0, 0, 0), label="Sign_Lobby_Header")
    place_asset(proto_map, "Sign_Frame_Small", col_light, (-6.2, 7.72, 3.15), (0, 0, 0), label="Sign_PlushZone")
    place_asset(proto_map, "Sign_Frame_Small", col_light, (6.2, 7.72, 3.15), (0, 0, 0), label="Sign_PlayZone")

    # ------------------------------------------------------------------
    # 4. Plushie Display Shelf Wall (4 units tiled seamlessly along back-left)
    # ------------------------------------------------------------------
    for i in range(4):
        sx = -7.8 + i * 1.40
        place_asset(proto_map, "Shelf_PlushDisplay_Unit", col_props, (sx, 7.30, 0.0), (0, 0, 0), label=f"PlushShelf_{i+1}")

    # ------------------------------------------------------------------
    # 5. Conveyor Belt Line + Curve + Entrance Tunnel (Right Side)
    # ------------------------------------------------------------------
    # Tunnel straddling straight conveyor near back-right wall
    place_asset(proto_map, "Conveyor_Tunnel", col_game, (6.2, 6.4, 0.0), (0, 0, 0), label="Lobby_Conveyor_Tunnel")
    place_asset(proto_map, "Conveyor_Straight_2m", col_game, (6.2, 6.0, 0.0), (0, 0, 0), label="Conveyor_Seg_1")
    place_asset(proto_map, "Conveyor_Straight_2m", col_game, (6.2, 4.0, 0.0), (0, 0, 0), label="Conveyor_Seg_2")
    place_asset(proto_map, "Conveyor_Curve_90", col_game, (6.2, 1.5, 0.0), (0, 0, 180), label="Conveyor_Bend_90")
    place_asset(proto_map, "Conveyor_Straight_2m", col_game, (3.7, 1.5, 0.0), (0, 0, 90), label="Conveyor_Seg_3")

    # Cardboard boxes riding the conveyor
    place_asset(proto_map, "Box_Cardboard_Closed", col_props, (6.2, 4.2, 0.56), (0, 0, 14), label="Conveyor_Box_1")
    place_asset(proto_map, "Box_Cardboard_Open", col_props, (4.0, 1.5, 0.56), (0, 0, -22), label="Conveyor_Box_2")

    # ------------------------------------------------------------------
    # 6. Giant Wall Fan (Left Wall) & Overhead 3-Prong Claw Grabber
    # ------------------------------------------------------------------
    place_asset(proto_map, "Fan_Industrial_Giant", col_game, (-9.42, 2.4, 1.65), (0, 0, -90), label="Lobby_Wall_Fan")
    place_asset(proto_map, "Claw_Grabber_3Prong", col_game, (0.0, 2.8, 4.10), (0, 0, 0), label="Lobby_Overhead_Claw")

    # ------------------------------------------------------------------
    # 7. Elevated Platform Deck + Wide Ramp + Yellow Safety Railings (Left-Front)
    # ------------------------------------------------------------------
    # 2x2 platform deck (4m x 2m total elevated deck at X=-6.5/-4.5, Y=-3.5)
    place_asset(proto_map, "Platform_Modular_2x2", col_game, (-6.5, -3.5, 0.0), label="Platform_Deck_A")
    place_asset(proto_map, "Platform_Modular_2x2", col_game, (-4.5, -3.5, 0.0), label="Platform_Deck_B")
    # Wide ramp leading up from right side onto Platform_Deck_B (rises -Y -> +Y, rot +90 rises +X -> -X)
    place_asset(proto_map, "Ramp_Wide", col_game, (-2.3, -3.5, 0.0), (0, 0, 90), label="Platform_Ramp")

    # Yellow safety railings along the elevated deck back & left edges
    place_asset(proto_map, "Railing_Yellow_2m", col_game, (-6.45, -2.55, 1.0), (0, 0, 0), label="Rail_Back_1")
    place_asset(proto_map, "Railing_Yellow_2m", col_game, (-4.45, -2.55, 1.0), (0, 0, 0), label="Rail_Back_2")
    place_asset(proto_map, "Railing_Corner", col_game, (-7.45, -4.45, 1.0), (0, 0, 0), label="Rail_Corner_SW")

    # Giant START button proudly placed on the elevated platform!
    place_asset(proto_map, "Button_Start_Giant", col_game, (-6.15, -3.5, 1.0), label="Lobby_Start_Button")

    # ------------------------------------------------------------------
    # 8. Central Play Zone: 8 Numbered Floor Pads + Round Trampoline
    # ------------------------------------------------------------------
    # 8 player spawn/slot floor pads arranged in two clean arcs around central play mat
    for i in range(4):
        px = -2.7 + i * 1.8
        place_asset(proto_map, "Floor_Pad_Numbered", col_game, (px, -1.7, 0.03), label=f"Floor_Pad_{i+1}")
        place_asset(proto_map, "Floor_Pad_Numbered", col_game, (px, 0.5, 0.03), label=f"Floor_Pad_{i+5}")

    # Bouncy trampoline on the front-right play zone
    place_asset(proto_map, "Trampoline_Round", col_game, (5.5, -3.6, 0.0), label="Lobby_Trampoline")

    # ------------------------------------------------------------------
    # 9. Factory Props Dressing (Lockers, Pallets, Barrels, Boxes, Coins, Foam)
    # ------------------------------------------------------------------
    # Row of 3 industrial lockers along left wall
    for i in range(3):
        place_asset(proto_map, "Locker_Industrial", col_props, (-9.45, -3.2 - i * 0.90, 0.0), (0, 0, -90), label=f"Locker_{i+1}")

    # Pallet stacked with boxes & barrels in back-center-right corner
    place_asset(proto_map, "Pallet_Wood", col_props, (8.4, 4.8, 0.0), (0, 0, 8), label="Pallet_1")
    place_asset(proto_map, "Box_Cardboard_Closed", col_props, (8.3, 4.8, 0.18), (0, 0, 12), label="Box_Stack_1")
    place_asset(proto_map, "Box_Cardboard_Open", col_props, (8.3, 4.8, 0.86), (0, 0, -18), label="Box_Stack_2")

    place_asset(proto_map, "Barrel_Industrial", col_props, (8.6, 2.6, 0.0), label="Barrel_1")
    place_asset(proto_map, "Barrel_Industrial", col_props, (8.9, 1.6, 0.0), (0, 0, 40), label="Barrel_2")

    # Giant arcade coin & soft foam blocks near the central showcase
    place_asset(proto_map, "Coin_Arcade_Giant", col_props, (2.2, 4.4, 0.0), (0, 0, -25), label="Arcade_Coin_1")
    place_asset(proto_map, "Foam_Block_Soft", col_props, (7.8, -4.2, 0.0), (0, 0, 15), label="Foam_Block_1")
    place_asset(proto_map, "Foam_Block_Soft", col_props, (8.6, -3.3, 0.0), (0, 0, -12), label="Foam_Block_2")
    place_asset(proto_map, "Foam_Block_Soft", col_props, (8.2, -3.8, 1.0), (0, 0, 28), label="Foam_Block_3")


def setup_preview_lighting_and_camera():
    col_cam = ensure_collection("_Preview_Studio")

    # Warm factory key sun + cool rim fill
    sun_data = bpy.data.lights.new("Lobby_Sun", type="SUN")
    sun_data.energy = 2.6
    sun_data.color = (1.0, 0.94, 0.84)
    sun = bpy.data.objects.new("Lobby_Sun", sun_data)
    sun.rotation_euler = (math.radians(52), math.radians(15), math.radians(-35))
    col_cam.objects.link(sun)

    # Interior warm fill area light under skylight
    area_data = bpy.data.lights.new("Skylight_Fill", type="AREA")
    area_data.energy = 450.0
    area_data.shape = "RECTANGLE"
    area_data.size = 4.0
    area_data.size_y = 2.6
    area_data.color = (1.0, 0.96, 0.88)
    area = bpy.data.objects.new("Skylight_Fill", area_data)
    area.location = (0.0, 0.0, 4.2)
    col_cam.objects.link(area)

    # Clean ambient world
    world = bpy.data.worlds.new("Lobby_World")
    bpy.context.scene.world = world
    if world.node_tree is None:
        world.use_nodes = True
    bg = world.node_tree.nodes.get("Background")
    if bg:
        bg.inputs["Color"].default_value = (0.38, 0.44, 0.52, 1.0)
        bg.inputs["Strength"].default_value = 0.65

    # 3/4 Elevated isometric-ish hero preview camera looking cleanly inside the Lobby
    cam_data = bpy.data.cameras.new("Lobby_Hero_Camera")
    cam_data.lens = 26.0
    cam = bpy.data.objects.new("Lobby_Hero_Camera", cam_data)
    cam.location = (0.3, -13.2, 7.6)
    # Aim camera toward center of lobby (0.0, 2.0, 1.3)
    direction = Vector((0.0, 2.0, 1.3)) - cam.location
    cam.rotation_euler = direction.to_track_quat("-Z", "Y").to_euler()
    col_cam.objects.link(cam)
    bpy.context.scene.camera = cam


def render_preview(filepath):
    os.makedirs(os.path.dirname(filepath), exist_ok=True)
    scene = bpy.context.scene
    scene.render.engine = "BLENDER_EEVEE"
    scene.render.resolution_x = 1280
    scene.render.resolution_y = 720
    scene.render.image_settings.file_format = "PNG"
    scene.render.filepath = filepath
    bpy.ops.render.render(write_still=True)


def main():
    print("=" * 72)
    print("PlushWorld_FactoryKit: Assembling PlushWorld_Lobby_Preview.blend")
    print("=" * 72)

    clear_scene()
    proto_map = append_kit_prototypes()
    print(f"Loaded {len(proto_map)} modular prototypes from {KIT_BLEND_PATH}")

    assemble_lobby(proto_map)
    setup_preview_lighting_and_camera()

    bpy.ops.wm.save_as_mainfile(filepath=LOBBY_BLEND_PATH)
    print(f"[SAVED] Lobby preview scene: {LOBBY_BLEND_PATH}")

    if os.environ.get("PLUSHWORLD_RENDER_PREVIEW", "0") == "1":
        out_png = os.path.join(RENDER_DIR, "lobby_preview.png")
        print(f"Rendering Lobby preview -> {out_png} ...")
        render_preview(out_png)
        print(f"[RENDERED] {out_png}")

    print("SUCCESS: Lobby preview assembled cleanly.")


if __name__ == "__main__":
    main()
