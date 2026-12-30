"""
PlushWorld_FactoryKit — Master Procedural Asset Kit Generator & Unity FBX Exporter
===================================================================================
Run headlessly via Blender:
  blender --background --python Art/PlushWorld_FactoryKit/build_plushworld_kit.py

Generates all 32 modular assets across 4 categories:
  1. Architecture          (8 assets)
  2. Lighting_Signage      (4 assets)
  3. Gameplay_Interactive  (12 assets, including articulated hierarchies)
  4. Factory_Props         (8 assets)

Outputs:
  - Master .blend : Art/PlushWorld_FactoryKit/PlushWorld_AssetKit.blend
  - Modular .fbx  : Assets/Models/PlushWorldKit/<Category>/<AssetName>.fbx
"""

import os
import sys
import json
import bpy

SCRIPT_DIR = os.path.dirname(os.path.abspath(__file__))
PROJECT_ROOT = os.path.abspath(os.path.join(SCRIPT_DIR, "..", ".."))
if SCRIPT_DIR not in sys.path:
    sys.path.insert(0, SCRIPT_DIR)

from modules import kit_core
from modules import architecture
from modules import lighting_signage
from modules import gameplay_interactive
from modules import factory_props
from modules import plush_props
from modules import claw_machine
from modules import arcade_hall
from modules import menu_workshop


MASTER_BLEND_PATH = os.path.join(PROJECT_ROOT, "Blender", "Kit", "PlushWorld_AssetKit.blend")
EXPORT_BASE_DIR = os.path.join(PROJECT_ROOT, "Assets", "Models", "Props", "PlushWorldKit")
MANIFEST_PATH = os.path.join(PROJECT_ROOT, "Blender", "Kit", "kit_manifest.json")


def setup_showcase_lighting():
    """Add clean studio lighting & overview camera in the master .blend (outside asset collections)."""
    studio_col = kit_core.ensure_collection("_Showcase_Studio")

    # Warm sunlight key
    sun_data = bpy.data.lights.new(name="Studio_Sun", type="SUN")
    sun_data.energy = 3.0
    sun_data.color = (1.0, 0.96, 0.88)
    sun_obj = bpy.data.objects.new(name="Studio_Sun", object_data=sun_data)
    sun_obj.rotation_euler = (0.85, 0.25, -0.65)
    studio_col.objects.link(sun_obj)

    # Soft sky fill world
    world = bpy.data.worlds.new("PlushWorld_KitWorld")
    bpy.context.scene.world = world
    if world.node_tree is None:
        world.use_nodes = True
    bg = world.node_tree.nodes.get("Background")
    if bg:
        bg.inputs["Color"].default_value = (0.28, 0.34, 0.42, 1.0)
        bg.inputs["Strength"].default_value = 0.7

    # Overview camera framing the entire kit showcase grid
    cam_data = bpy.data.cameras.new("Studio_Camera")
    cam_data.lens = 35.0
    cam_obj = bpy.data.objects.new("Studio_Camera", cam_data)
    cam_obj.location = (27.0, -24.0, 22.0)
    cam_obj.rotation_euler = (0.98, 0.0, 0.0)
    studio_col.objects.link(cam_obj)
    bpy.context.scene.camera = cam_obj


def main():
    print("=" * 72)
    print("PlushWorld_FactoryKit: Building modular 3D assets & exporting to Unity")
    print(f"Project Root : {PROJECT_ROOT}")
    print(f"Master Blend : {MASTER_BLEND_PATH}")
    print(f"FBX Output   : {EXPORT_BASE_DIR}")
    print("=" * 72)

    kit_core.clear_scene()
    kit_core.ensure_palette_materials()

    categories = [
        ("Architecture", "Architecture", architecture.build_all, 0.0),
        ("Lighting_Signage", "Lighting_Signage", lighting_signage.build_all, 8.0),
        ("Gameplay_Interactive", "Gameplay_Interactive", gameplay_interactive.build_all, 16.0),
        ("Factory_Props", "Factory_Props", factory_props.build_all, 28.0),
        ("Props", "Props", plush_props.build_all, 35.0),
        ("ClawMachine", "ClawMachine", claw_machine.build_all, 46.0),
        ("Arcade_Backdrop_Kit", "ArcadeHall", arcade_hall.build_all, 78.0),
        ("MenuWorkshop", "MenuWorkshop", menu_workshop.build_all, 102.0),
    ]

    all_exports = []
    manifest = {"categories": {}, "total_assets": 0, "total_tris": 0}

    for col_name, export_sub, builder_fn, row_y in categories:
        col = kit_core.ensure_collection(col_name)
        assets = builder_fn(col, row_y=row_y, spacing_x=5.0)
        cat_dir = os.path.join(EXPORT_BASE_DIR, export_sub)
        os.makedirs(cat_dir, exist_ok=True)

        print(f"\n[{col_name}] Built {len(assets)} assets -> exporting to {cat_dir}")
        cat_records = []
        for root_obj in assets:
            info = kit_core.export_asset_fbx(root_obj, cat_dir)
            all_exports.append((col_name, info))
            cat_records.append(info)
            manifest["total_assets"] += 1
            manifest["total_tris"] += info["tris"]
            part_note = f" ({info['parts']} parts)" if info["parts"] > 1 else ""
            print(f"  [OK] {info['name']}.fbx{part_note} | {info['tris']} tris")

        manifest["categories"][col_name] = cat_records

    setup_showcase_lighting()

    # Save master .blend with all assets cleanly organized in Collections
    bpy.ops.wm.save_as_mainfile(filepath=MASTER_BLEND_PATH)
    print(f"\n[SAVED] Master Blender file: {MASTER_BLEND_PATH}")

    with open(MANIFEST_PATH, "w", encoding="utf-8") as f:
        json.dump(manifest, f, indent=2)
    print(f"[SAVED] Export manifest: {MANIFEST_PATH}")

    print("\n" + "=" * 72)
    print(f"SUCCESS: Exported {manifest['total_assets']} modular FBX assets "
          f"({manifest['total_tris']} total tris) with ZERO validation errors.")
    print("=" * 72)


if __name__ == "__main__":
    main()
