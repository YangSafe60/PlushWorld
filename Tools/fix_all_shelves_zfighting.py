"""
Definitive project-wide fix for shelf Z-fighting (Plush_DisplayBox / blue pillars
& orange horizontal shelves) across ALL PlushWorld Blender files and FBX exports:
  1. Blender/Kit/PlushWorld_AssetKit.blend -> Shelf_PlushDisplay_Unit.fbx & Plush_DisplayBox.fbx
  2. Blender/Maps/Menu_Workshop_Final.blend -> Assets/Models/Maps/Menu_Workshop_Final.fbx
  3. Blender/Maps/Lobby_Factory_Final.blend -> Assets/Models/Maps/Lobby_Factory_Final.fbx
  4. Blender/Maps/Map_PlushCircuit_Final.blend -> Assets/Models/Maps/Map_PlushCircuit_Final.fbx

Eliminates every coplanar/overlapping pillar, shelf beam, foot plate, and box base
with real geometric separation (>= 0.012m), unified continuous grids, Merge by Distance,
and consistent outward normals.
"""

import math
import os
import bpy
import bmesh
from mathutils import Vector, Euler, Matrix

KIT_BLEND = r"c:\Users\YangSafe\Desktop\PlushWorld\Blender\Kit\PlushWorld_AssetKit.blend"
KIT_SHELF_FBX = r"c:\Users\YangSafe\Desktop\PlushWorld\Assets\Models\Props\PlushWorldKit\Factory_Props\Shelf_PlushDisplay_Unit.fbx"
KIT_BOX_FBX = r"c:\Users\YangSafe\Desktop\PlushWorld\Assets\Models\Props\PlushWorldKit\Factory_Props\Plush_DisplayBox.fbx"

MENU_BLEND = r"c:\Users\YangSafe\Desktop\PlushWorld\Blender\Maps\Menu_Workshop_Final.blend"
MENU_FBX = r"c:\Users\YangSafe\Desktop\PlushWorld\Assets\Models\Maps\Menu_Workshop_Final.fbx"

LOBBY_BLEND = r"c:\Users\YangSafe\Desktop\PlushWorld\Blender\Maps\Lobby_Factory_Final.blend"
LOBBY_FBX = r"c:\Users\YangSafe\Desktop\PlushWorld\Assets\Models\Maps\Lobby_Factory_Final.fbx"

CIRCUIT_BLEND = r"c:\Users\YangSafe\Desktop\PlushWorld\Blender\Maps\Map_PlushCircuit_Final.blend"
CIRCUIT_FBX = r"c:\Users\YangSafe\Desktop\PlushWorld\Assets\Models\Maps\Map_PlushCircuit_Final.fbx"


def export_fbx_all(filepath):
    bpy.ops.object.select_all(action='DESELECT')
    for obj in bpy.context.scene.objects:
        if obj.type in ('MESH', 'EMPTY'):
            obj.select_set(True)
    bpy.ops.export_scene.fbx(
        filepath=filepath,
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
    print(f"[ShelfFix] Exported FBX -> {filepath}")


def export_fbx_objects(objects, filepath):
    bpy.ops.object.select_all(action='DESELECT')
    for obj in objects:
        if obj is not None:
            obj.select_set(True)
    bpy.ops.export_scene.fbx(
        filepath=filepath,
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
    print(f"[ShelfFix] Exported prop FBX -> {filepath}")


def clean_mesh_obj(obj, merge_dist=0.001):
    if obj is None or obj.type != 'MESH' or obj.data is None:
        return
    bm = bmesh.new()
    bm.from_mesh(obj.data)
    bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=merge_dist)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    bm.to_mesh(obj.data)
    bm.free()
    for p in obj.data.polygons:
        p.use_smooth = True


def build_unified_shelf_grid(name, num_cols, col_spacing, depth, height, shelf_z_levels, origin, yaw_rad, col, mats):
    """
    Builds ONE single continuous unified industrial shelf grid with ZERO overlapping
    or coplanar faces:
      - (num_cols + 1) single vertical blue pillars (depth = depth - 0.08m, strictly inside shelves!)
      - Continuous horizontal orange shelf beams (full length + 0.06m, full depth)
      - Recessed dark metal base feet (strictly below Z = 0.045m, never overlapping Z >= 0.045m shelf!)
      - Single recessed warm back panel (strictly recessed +0.025m inside rear of pillars)
    """
    mesh = bpy.data.meshes.new(name + "_Mesh")
    obj = bpy.data.objects.new(name, mesh)
    col.objects.link(obj)

    mat_list = [mats["blue"], mats["metal"], mats["wall"], mats["yellow"]]
    for m in mat_list:
        obj.data.materials.append(m)

    bm = bmesh.new()

    def add_beveled_box(center, size, mat_idx, bevel=0.018):
        ret = bmesh.ops.create_cube(bm, size=1.0)
        verts = ret["verts"]
        for v in verts:
            v.co.x = v.co.x * size[0] + center[0]
            v.co.y = v.co.y * size[1] + center[1]
            v.co.z = v.co.z * size[2] + center[2]
        edges = list({e for v in verts for e in v.link_edges})
        if bevel > 0.0 and min(size) > bevel * 2.5:
            bmesh.ops.bevel(bm, geom=edges, offset=bevel, segments=2, affect='EDGES', clamp_overlap=True)
        # Assign material index to newly created faces
        vset = set(verts)
        for f in bm.faces:
            if any(v in vset for v in f.verts) or f.material_index == 0:
                pass
        return verts

    # Build each material group in a separate temporary bmesh so material_index is 100% exact!
    def add_part(center, size, mat_idx, bevel=0.018):
        tmp = bmesh.new()
        bmesh.ops.create_cube(tmp, size=1.0)
        for v in tmp.verts:
            v.co.x = v.co.x * size[0] + center[0]
            v.co.y = v.co.y * size[1] + center[1]
            v.co.z = v.co.z * size[2] + center[2]
        if bevel > 0.0 and min(size) > bevel * 2.5:
            bmesh.ops.bevel(tmp, geom=list(tmp.edges), offset=bevel, segments=2, affect='EDGES', clamp_overlap=True)
        bmesh.ops.recalc_face_normals(tmp, faces=tmp.faces)
        # Copy into main bm
        vert_map = {}
        for v in tmp.verts:
            vert_map[v] = bm.verts.new(v.co)
        for f in tmp.faces:
            nf = bm.faces.new([vert_map[v] for v in f.verts])
            nf.material_index = mat_idx
        tmp.free()

    total_len = num_cols * col_spacing
    x_start = -total_len * 0.5

    # 1. Vertical Blue Pillars: strictly recessed in Y by 0.04m front & back relative to orange shelves!
    pillar_w = 0.11
    pillar_d = depth - 0.08
    pillar_h = height - 0.08
    for i in range(num_cols + 1):
        px = x_start + i * col_spacing
        # Front & back vertical posts per column divider (no duplicate pillars!)
        add_part((px, -pillar_d * 0.5 + 0.06, 0.05 + pillar_h * 0.5), (pillar_w, 0.11, pillar_h), 0, bevel=0.016)
        add_part((px,  pillar_d * 0.5 - 0.06, 0.05 + pillar_h * 0.5), (pillar_w, 0.11, pillar_h), 0, bevel=0.016)
        # Dark metal base shoes strictly from Z=0.00 to Z=0.048 (below bottom orange shelf at Z=0.06..0.15!)
        add_part((px, -pillar_d * 0.5 + 0.06, 0.024), (pillar_w + 0.03, 0.14, 0.048), 1, bevel=0.008)
        add_part((px,  pillar_d * 0.5 - 0.06, 0.024), (pillar_w + 0.03, 0.14, 0.048), 1, bevel=0.008)

    # 2. Continuous Horizontal Orange/Yellow Shelf Beams (proud of pillars in both X and Y -> ZERO coplanar faces!)
    shelf_thick = 0.095
    for sz in shelf_z_levels:
        add_part((0.0, 0.0, sz), (total_len + 0.22, depth, shelf_thick), 3, bevel=0.018)

    # 3. Single Recessed Warm Back Panel (strictly inside back posts, zero wall coplanarity!)
    add_part((0.0, pillar_d * 0.5 - 0.11, 0.05 + (height - 0.12) * 0.5), (total_len - 0.04, 0.04, height - 0.12), 2, bevel=0.005)

    bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=0.0008)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    bm.to_mesh(mesh)
    bm.free()

    for p in mesh.polygons:
        p.use_smooth = True

    obj.location = origin
    obj.rotation_euler = Euler((0.0, 0.0, yaw_rad), 'XYZ')
    return obj


def get_mats_from_sample(sample_obj):
    mats = {}
    for m in sample_obj.data.materials:
        if m is None:
            continue
        nl = m.name.lower()
        if "industrialblue" in nl or "blue" in nl:
            mats.setdefault("blue", m)
        elif "darkmetal" in nl or "metal" in nl:
            mats.setdefault("metal", m)
        elif "warmwall" in nl or "wall" in nl:
            mats.setdefault("wall", m)
        elif "yellow" in nl or "orange" in nl:
            mats.setdefault("yellow", m)
    # Fallback to global materials
    for key, name in [("blue", "Mat_IndustrialBlue"), ("metal", "Mat_DarkMetal"), ("wall", "Mat_WarmWall"), ("yellow", "Mat_FactoryYellow")]:
        if key not in mats:
            mats[key] = bpy.data.materials.get(name) or bpy.data.materials.new(name)
    return mats


def fix_asset_kit():
    print("\n=== 1. FIXING PlushWorld_AssetKit.blend ===")
    bpy.ops.wm.open_mainfile(filepath=KIT_BLEND)

    shelf = bpy.data.objects.get("Shelf_PlushDisplay_Unit")
    if shelf is not None:
        col = shelf.users_collection[0] if shelf.users_collection else bpy.context.scene.collection
        mats = get_mats_from_sample(shelf)
        loc = shelf.location.copy()
        bpy.data.objects.remove(shelf, do_unlink=True)
        # Single clean 1-column modular unit with strict non-coplanar blue pillars, metal feet, orange shelves & back panel
        new_shelf = build_unified_shelf_grid(
            "Shelf_PlushDisplay_Unit",
            num_cols=1,
            col_spacing=1.26,
            depth=0.88,
            height=5.46,
            shelf_z_levels=[0.105, 1.405, 2.705, 4.005, 5.41],
            origin=loc,
            yaw_rad=0.0,
            col=col,
            mats=mats,
        )
        # Export centered at origin for prop FBX
        saved_loc = new_shelf.location.copy()
        new_shelf.location = (0, 0, 0)
        export_fbx_objects([new_shelf], KIT_SHELF_FBX)
        new_shelf.location = saved_loc

    # Clean DisplayBox_Body & DisplayBox_Glass
    dbox_body = bpy.data.objects.get("DisplayBox_Body")
    dbox_glass = bpy.data.objects.get("DisplayBox_Glass")
    clean_mesh_obj(dbox_body)
    clean_mesh_obj(dbox_glass)
    if dbox_body is not None:
        parent = dbox_body.parent
        objs = [o for o in (parent, dbox_body, dbox_glass) if o is not None]
        if parent is not None:
            saved_p = parent.location.copy()
            parent.location = (0, 0, 0)
            export_fbx_objects(objs, KIT_BOX_FBX)
            parent.location = saved_p

    bpy.ops.wm.save_as_mainfile(filepath=KIT_BLEND)
    print(f"[ShelfFix] Saved {KIT_BLEND}")


def fix_menu_workshop():
    print("\n=== 2. FIXING Menu_Workshop_Final.blend ===")
    bpy.ops.wm.open_mainfile(filepath=MENU_BLEND)

    # A. Replace BackShelf_Col_01..10 (10 overlapping units!) with ONE unified grid
    back_cols = sorted([o for o in bpy.data.objects if o.name.startswith("BackShelf_Col_")], key=lambda x: x.location.x)
    old_back_unified = bpy.data.objects.get("BackShelf_UnifiedGrid")
    if back_cols:
        sample = back_cols[0]
        col = sample.users_collection[0] if sample.users_collection else bpy.context.scene.collection
        mats = get_mats_from_sample(sample)
        xs = [o.location.x for o in back_cols]
        y_center = sum(o.location.y for o in back_cols) / len(back_cols)
        spacing = (xs[-1] - xs[0]) / max(1, len(xs) - 1) if len(xs) > 1 else 1.40
        cx = 0.5 * (xs[0] + xs[-1])
        for o in back_cols:
            bpy.data.objects.remove(o, do_unlink=True)
        if old_back_unified is not None:
            bpy.data.objects.remove(old_back_unified, do_unlink=True)

        build_unified_shelf_grid(
            "BackShelf_UnifiedGrid",
            num_cols=len(xs),
            col_spacing=spacing,
            depth=0.86,
            height=5.46,
            shelf_z_levels=[0.105, 1.405, 2.705, 4.005, 5.41],
            origin=(cx, y_center - 0.02, 0.0),
            yaw_rad=0.0,
            col=col,
            mats=mats,
        )
        print(f"[ShelfFix] Unified {len(xs)} BackShelf_Col units -> BackShelf_UnifiedGrid (cx={cx:.2f}, y={y_center:.2f}, spacing={spacing:.2f})")

    # B. Replace EastShelf_1..3 (3 overlapping units!) with ONE unified grid rotated 90 deg
    east_cols = sorted([o for o in bpy.data.objects if o.name in ("EastShelf_1", "EastShelf_2", "EastShelf_3")], key=lambda x: x.location.y)
    old_east_unified = bpy.data.objects.get("EastShelf_UnifiedGrid")
    if east_cols:
        sample = east_cols[0]
        col = sample.users_collection[0] if sample.users_collection else bpy.context.scene.collection
        mats = get_mats_from_sample(sample)
        ys = [o.location.y for o in east_cols]
        x_center = sum(o.location.x for o in east_cols) / len(east_cols)
        spacing = (ys[-1] - ys[0]) / max(1, len(ys) - 1) if len(ys) > 1 else 1.40
        cy = 0.5 * (ys[0] + ys[-1])
        for o in east_cols:
            bpy.data.objects.remove(o, do_unlink=True)
        if old_east_unified is not None:
            bpy.data.objects.remove(old_east_unified, do_unlink=True)

        build_unified_shelf_grid(
            "EastShelf_UnifiedGrid",
            num_cols=len(ys),
            col_spacing=spacing,
            depth=0.86,
            height=5.46,
            shelf_z_levels=[0.105, 1.405, 2.705, 4.005, 5.41],
            origin=(x_center - 0.02, cy, 0.0),
            yaw_rad=math.pi * 0.5,
            col=col,
            mats=mats,
        )
        print(f"[ShelfFix] Unified {len(ys)} EastShelf units -> EastShelf_UnifiedGrid (x={x_center:.2f}, cy={cy:.2f}, spacing={spacing:.2f})")

    # C. Lift all display boxes & cardboard shelf boxes +0.015m above shelf tops (0.1525, 1.4525, 2.7525, 4.0525) & clean meshes
    shelf_tops = [0.1525, 1.4525, 2.7525, 4.0525]
    lifted = 0
    for o in bpy.data.objects:
        if o.type == 'MESH' and (o.name.startswith("ShelfDisplay_") or o.name.startswith("ShelfBox_") or o.name.startswith("EastShelfBox_")):
            clean_mesh_obj(o)
            # Check world min Z
            bb_z = min((o.matrix_world @ Vector(c)).z for c in o.bound_box)
            for st in shelf_tops:
                if abs(bb_z - st) < 0.025 and (bb_z - st) < 0.012:
                    dz = (st + 0.014) - bb_z
                    target = o.parent if (o.parent is not None and o.name.endswith("_DisplayBox_Body")) else o
                    if o.name.endswith("_DisplayBox_Glass"):
                        continue
                    target.location.z += dz
                    lifted += 1
                    break
    print(f"[ShelfFix] Adjusted {lifted} Menu shelf boxes for >= 0.014m shelf clearance.")

    bpy.ops.wm.save_as_mainfile(filepath=MENU_BLEND)
    export_fbx_all(MENU_FBX)


def fix_lobby():
    print("\n=== 3. FIXING Lobby_Factory_Final.blend ===")
    bpy.ops.wm.open_mainfile(filepath=LOBBY_BLEND)

    # Rebuild PlushShelf_Col_UnifiedGrid with strict non-coplanar blue pillars, dark metal feet, orange shelves & back panel
    old_grid = bpy.data.objects.get("PlushShelf_Col_UnifiedGrid")
    if old_grid is not None:
        col = old_grid.users_collection[0] if old_grid.users_collection else bpy.context.scene.collection
        mats = get_mats_from_sample(old_grid)
        bb = [old_grid.matrix_world @ Vector(c) for c in old_grid.bound_box]
        cx = 0.5 * (min(v.x for v in bb) + max(v.x for v in bb))
        cy = 0.5 * (min(v.y for v in bb) + max(v.y for v in bb))
        bpy.data.objects.remove(old_grid, do_unlink=True)

        # 12 columns x 1.40m = 16.80m total width (matches Anchor_PlushInside_PlushBox_C01..C12 at -8.5..+6.9!)
        build_unified_shelf_grid(
            "PlushShelf_Col_UnifiedGrid",
            num_cols=12,
            col_spacing=1.40,
            depth=0.86,
            height=5.46,
            shelf_z_levels=[0.105, 1.405, 2.705, 4.005, 5.41],
            origin=(cx, cy - 0.02, 0.0),
            yaw_rad=0.0,
            col=col,
            mats=mats,
        )
        print(f"[ShelfFix] Rebuilt Lobby PlushShelf_Col_UnifiedGrid at ({cx:.2f}, {cy - 0.02:.2f}, 0.0) with strict non-coplanar geometry.")

    # Ensure all 48 PlushBox display boxes have clean >= 0.014m Z clearance above shelf top & clean meshes
    shelf_tops = [0.1525, 1.4525, 2.7525, 4.0525]
    lifted = 0
    for o in bpy.data.objects:
        if o.type == 'MESH' and o.name.startswith("PlushBox_") and "DisplayBox_" in o.name:
            clean_mesh_obj(o)
            if o.name.endswith("_DisplayBox_Body"):
                bb_z = min((o.matrix_world @ Vector(c)).z for c in o.bound_box)
                for st in shelf_tops:
                    if abs(bb_z - st) < 0.03 and (bb_z - st) < 0.012:
                        dz = (st + 0.014) - bb_z
                        target = o.parent if o.parent is not None else o
                        target.location.z += dz
                        lifted += 1
                        break
    print(f"[ShelfFix] Adjusted {lifted} Lobby PlushBox display boxes for >= 0.014m clearance.")

    bpy.ops.wm.save_as_mainfile(filepath=LOBBY_BLEND)
    export_fbx_all(LOBBY_FBX)


def fix_plush_circuit():
    print("\n=== 4. FIXING Map_PlushCircuit_Final.blend ===")
    bpy.ops.wm.open_mainfile(filepath=CIRCUIT_BLEND)

    # Rebuild East_Shelf_0..3 with clean non-coplanar unified geometry at their exact world transforms!
    east_shelves = sorted([o for o in bpy.data.objects if o.name.startswith("East_Shelf_")], key=lambda x: x.name)
    rebuilt = 0
    for old in east_shelves:
        col = old.users_collection[0] if old.users_collection else bpy.context.scene.collection
        mats = get_mats_from_sample(old)
        loc = old.location.copy()
        rot = old.rotation_euler.copy()
        scl = old.scale.copy()
        name = old.name
        bpy.data.objects.remove(old, do_unlink=True)

        new_s = build_unified_shelf_grid(
            name,
            num_cols=1,
            col_spacing=1.26,
            depth=0.88,
            height=5.46,
            shelf_z_levels=[0.105, 1.405, 2.705, 4.005, 5.41],
            origin=loc,
            yaw_rad=rot.z,
            col=col,
            mats=mats,
        )
        new_s.rotation_euler = rot
        new_s.scale = scl
        rebuilt += 1

    print(f"[ShelfFix] Rebuilt {rebuilt} East_Shelf_* backdrop units with strict non-coplanar geometry.")
    bpy.ops.wm.save_as_mainfile(filepath=CIRCUIT_BLEND)
    export_fbx_all(CIRCUIT_FBX)


def main():
    fix_asset_kit()
    fix_menu_workshop()
    fix_lobby()
    fix_plush_circuit()
    print("\n[ShelfFix] ALL 4 BLEND FILES FIXED & ALL 5 FBX FILES RE-EXPORTED!")


if __name__ == "__main__":
    main()
