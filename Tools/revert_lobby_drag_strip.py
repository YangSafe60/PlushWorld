"""
Reverts Lobby_Factory_Final.blend to its original enclosed factory layout:
  - Removes Lobby_DragStrip, DragStrip_VisualDecals, DragStrip_Backdrop, and Wall_West_PortalSplit_*
  - Restores Pillar_W_North_* and Sconce_West_North to Y = 7.60
  - Restores Wall_West_Low_6/7 and Wall_West_High_6/7 by duplicating Wall_West_Low_4 & Wall_West_High_4
    (preserving exact baseboard, trim, bevels, and materials!)
  - Preserves the Z-fighting-free PlushShelf_Col_UnifiedGrid
  - Saves Blender/Maps/Lobby_Factory_Final.blend and exports Assets/Models/Maps/Lobby_Factory_Final.fbx
"""

import bpy

BLEND_PATH = r"c:\Users\YangSafe\Desktop\PlushWorld\Blender\Maps\Lobby_Factory_Final.blend"
FBX_OUT = r"c:\Users\YangSafe\Desktop\PlushWorld\Assets\Models\Maps\Lobby_Factory_Final.fbx"


def remove_collection_and_objects(col_name):
    if col_name not in bpy.data.collections:
        return 0
    col = bpy.data.collections[col_name]
    removed = 0
    for obj in list(col.objects):
        bpy.data.objects.remove(obj, do_unlink=True)
        removed += 1
    bpy.data.collections.remove(col)
    return removed


def duplicate_wall_panel(template, new_name, target_y, col):
    if template is None:
        raise RuntimeError(f"Template wall not found for {new_name}!")
    old = bpy.data.objects.get(new_name)
    if old is not None:
        bpy.data.objects.remove(old, do_unlink=True)
    dup = template.copy()
    dup.data = template.data.copy()
    dup.name = new_name
    dup.location = template.location.copy()
    dup.location.y = target_y
    col.objects.link(dup)
    return dup


def main():
    bpy.ops.wm.open_mainfile(filepath=BLEND_PATH)

    # 1. Remove Drag Strip collections & objects
    r1 = remove_collection_and_objects("Lobby_DragStrip")
    r2 = remove_collection_and_objects("DragStrip_VisualDecals")
    r3 = remove_collection_and_objects("DragStrip_Backdrop")

    # Remove any portal split wall stubs or stray DragStrip/DragPortal objects
    r_extra = 0
    for obj in list(bpy.data.objects):
        if any(obj.name.startswith(p) for p in ("Wall_West_PortalSplit_", "DragStrip_", "DragPortal_", "Anchor_Drag", "Anchor_BikePark", "Anchor_KartPark")):
            bpy.data.objects.remove(obj, do_unlink=True)
            r_extra += 1

    print(f"[RevertLobby] Removed DragStrip objects: arch={r1}, decals={r2}, backdrop={r3}, extra={r_extra}")

    # 2. Restore Pillar_W_North_* and Sconce_West_North back to Y = 7.60
    for suffix in ("Bot", "Mid", "Top"):
        p = bpy.data.objects.get(f"Pillar_W_North_{suffix}")
        if p is not None:
            p.location.y = 7.60
    sconce = bpy.data.objects.get("Sconce_West_North")
    if sconce is not None:
        sconce.location.y = 7.60

    # 3. Restore exact original Wall_West_Low_6/7 and Wall_West_High_6/7 by duplicating Wall_West_Low_4 & Wall_West_High_4
    # Wall_West_Low_4 spans Y = [-2..+2] (center Y = 0.0); Low_6 is center Y = 8.0, Low_7 is center Y = 12.0!
    wall_col = bpy.data.collections.get("Lobby_EastWestWalls") or bpy.context.scene.collection
    tmpl_low = bpy.data.objects.get("Wall_West_Low_4")
    tmpl_high = bpy.data.objects.get("Wall_West_High_4")

    duplicate_wall_panel(tmpl_low, "Wall_West_Low_6", 8.0, wall_col)
    duplicate_wall_panel(tmpl_low, "Wall_West_Low_7", 12.0, wall_col)
    duplicate_wall_panel(tmpl_high, "Wall_West_High_6", 8.0, wall_col)
    duplicate_wall_panel(tmpl_high, "Wall_West_High_7", 12.0, wall_col)
    print("[RevertLobby] Restored Wall_West_Low_6/7 and Wall_West_High_6/7 + Pillar_W_North at Y=7.60.")

    bpy.context.view_layer.update()
    bpy.ops.wm.save_as_mainfile(filepath=BLEND_PATH)
    print(f"[RevertLobby] Saved {BLEND_PATH}")

    # Export clean FBX (Scale=1,1,1, axis_forward='-Z', axis_up='Y')
    bpy.ops.object.select_all(action='DESELECT')
    for obj in bpy.context.scene.objects:
        if obj.type in ('MESH', 'EMPTY'):
            obj.select_set(True)

    bpy.ops.export_scene.fbx(
        filepath=FBX_OUT,
        use_selection=True,
        global_scale=1.0,
        apply_unit_scale=True,
        apply_scale_options='FBX_SCALE_ALL',
        axis_forward='-Z',
        axis_up='Y',
        object_types={'EMPTY', 'MESH'},
        use_mesh_modifiers=True,
        mesh_smooth_type='FACE',
        bake_space_transform=False,
        path_mode='AUTO',
    )
    print(f"[RevertLobby] Exported FBX -> {FBX_OUT}")


if __name__ == "__main__":
    main()
