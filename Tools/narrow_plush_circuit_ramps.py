"""
Narrows all 3 jump ramps in Map_PlushCircuit_Final.blend to ~48% of the 12.6m road width
(~6.0m wide) and shifts each ramp cleanly to one side (+2.75m laterally), leaving a wide
>= 5.5m flat asphalt bypass lane so Karts & MiniBikes only jump if they want to!
Preserves:
  - *_VisualRails in Track_VisualDecals (ZERO colliders)
  - Entry edge sunk -0.025m below asphalt (zero micro-step)
  - Saves Map_PlushCircuit_Final.blend and exports Map_PlushCircuit_Final.fbx.
"""

import bpy
import bmesh
from mathutils import Vector

BLEND_PATH = r"c:\Users\YangSafe\Desktop\PlushWorld\Blender\Maps\Map_PlushCircuit_Final.blend"
FBX_OUT = r"c:\Users\YangSafe\Desktop\PlushWorld\Assets\Models\Maps\Map_PlushCircuit_Final.fbx"
RAMP_NAMES = ("Race_BoostRamp_Crossover", "Race_Ramp_Wood_East", "Race_Ramp_Wood_SW")

TARGET_HALF_WIDTH = 3.00   # 6.0m wide (~48% of 12.6m road)
LATERAL_SHIFT = 2.65       # Shifts ramp toward one side -> leaves ~5.8m wide flat bypass lane!


def narrow_ramp_group(ramp_name):
    ramp = bpy.data.objects.get(ramp_name)
    if ramp is None or ramp.type != 'MESH' or ramp.data is None:
        return

    rails = bpy.data.objects.get(ramp_name + "_VisualRails")
    chevs = bpy.data.objects.get(ramp_name + "_VisualChevrons")

    bm = bmesh.new()
    bm.from_mesh(ramp.data)
    if len(bm.verts) == 0:
        bm.free()
        return

    zs = [v.co.z for v in bm.verts]
    z_min, z_max = min(zs), max(zs)
    z_span = max(0.05, z_max - z_min)
    cx = sum(v.co.x for v in bm.verts) / len(bm.verts)
    cy = sum(v.co.y for v in bm.verts) / len(bm.verts)

    low_pts = [v.co for v in bm.verts if v.co.z <= z_min + z_span * 0.25]
    hi_pts = [v.co for v in bm.verts if v.co.z >= z_max - z_span * 0.25]
    low_c = sum(low_pts, Vector((0, 0, 0))) / max(1, len(low_pts))
    hi_c = sum(hi_pts, Vector((0, 0, 0))) / max(1, len(hi_pts))

    fwd = Vector((hi_c.x - low_c.x, hi_c.y - low_c.y, 0.0))
    if fwd.length < 0.01:
        bm.free()
        return
    fwd.normalize()
    lat = Vector((-fwd.y, fwd.x, 0.0))

    lat_proj = [abs((v.co - Vector((cx, cy, v.co.z))).dot(lat)) for v in bm.verts]
    cur_half_w = max(lat_proj) if lat_proj else 5.8
    scale_ratio = TARGET_HALF_WIDTH / max(0.5, cur_half_w)

    def transform_mesh_obj(obj, ratio, shift):
        if obj is None or obj.type != 'MESH' or obj.data is None:
            return
        b = bmesh.new()
        b.from_mesh(obj.data)
        for v in b.verts:
            rel = v.co - Vector((cx, cy, v.co.z))
            d_lat = rel.dot(lat)
            delta_lat = d_lat * (ratio - 1.0) + shift
            v.co.x += lat.x * delta_lat
            v.co.y += lat.y * delta_lat
        bmesh.ops.recalc_face_normals(b, faces=b.faces)
        b.to_mesh(obj.data)
        b.free()
        for p in obj.data.polygons:
            p.use_smooth = True

    bm.free()
    transform_mesh_obj(ramp, scale_ratio, LATERAL_SHIFT)
    transform_mesh_obj(rails, scale_ratio, LATERAL_SHIFT)
    transform_mesh_obj(chevs, min(1.0, scale_ratio * 1.15), LATERAL_SHIFT)
    print(f"[NarrowRamps] {ramp_name}: width {cur_half_w*2:.2f}m -> {TARGET_HALF_WIDTH*2:.2f}m (ratio={scale_ratio:.2f}), shifted +{LATERAL_SHIFT:.2f}m (bypass >= 5.5m)")


def main():
    bpy.ops.wm.open_mainfile(filepath=BLEND_PATH)
    for rname in RAMP_NAMES:
        narrow_ramp_group(rname)

    bpy.context.view_layer.update()
    bpy.ops.wm.save_as_mainfile(filepath=BLEND_PATH)
    print(f"[NarrowRamps] Saved {BLEND_PATH}")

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
    print(f"[NarrowRamps] Exported FBX -> {FBX_OUT}")


if __name__ == "__main__":
    main()
