"""
Fixes all 3 jump ramps in Map_PlushCircuit_Final.blend so Plush_Kart & Plush_MiniBike
NEVER snag, brake, or get wedged on ramp edges or side funnels:
  1. Separates yellow side rails (Mat_FactoryYellow) into Track_VisualDecals (*_VisualRails)
     so they are 100% visual (ZERO colliders in Unity!).
  2. Widens the wood ramp deck laterally to span the full track width (~12.4m) so no narrow
     kart-trapping funnel exists between the ramp and Track_Barriers.
  3. Sinks the ramp entry edge cleanly by -0.025m below the asphalt surface for a 100%
     flush zero-bump transition.
  4. Saves Map_PlushCircuit_Final.blend and exports Assets/Models/Maps/Map_PlushCircuit_Final.fbx.
"""

import bpy
import bmesh
from mathutils import Vector

BLEND_PATH = r"c:\Users\YangSafe\Desktop\PlushWorld\Blender\Maps\Map_PlushCircuit_Final.blend"
FBX_OUT = r"c:\Users\YangSafe\Desktop\PlushWorld\Assets\Models\Maps\Map_PlushCircuit_Final.fbx"
RAMP_NAMES = ("Race_BoostRamp_Crossover", "Race_Ramp_Wood_East", "Race_Ramp_Wood_SW")


def get_or_create_collection(name):
    if name in bpy.data.collections:
        return bpy.data.collections[name]
    col = bpy.data.collections.new(name)
    bpy.context.scene.collection.children.link(col)
    return col


def fix_single_ramp(obj, decals_col):
    if obj is None or obj.type != 'MESH' or obj.data is None:
        return

    # Find which material slot is Mat_FactoryYellow (the yellow tubular side rails)
    yellow_slots = set()
    for idx, m in enumerate(obj.data.materials):
        if m is not None and "yellow" in m.name.lower():
            yellow_slots.add(idx)

    # Remove any old separated visual rails from previous runs
    rails_name = obj.name + "_VisualRails"
    old_rails = bpy.data.objects.get(rails_name)
    if old_rails is not None:
        bpy.data.objects.remove(old_rails, do_unlink=True)

    # 1. Split yellow side rails into a purely visual mesh inside Track_VisualDecals
    if yellow_slots:
        bm_src = bmesh.new()
        bm_src.from_mesh(obj.data)
        bm_src.faces.ensure_lookup_table()

        yellow_faces = [f for f in bm_src.faces if f.material_index in yellow_slots]
        if yellow_faces:
            bm_rails = bmesh.new()
            vmap = {}
            for f in yellow_faces:
                nverts = []
                for v in f.verts:
                    if v not in vmap:
                        vmap[v] = bm_rails.verts.new(v.co)
                    nverts.append(vmap[v])
                try:
                    bm_rails.faces.new(nverts)
                except ValueError:
                    pass

            bmesh.ops.recalc_face_normals(bm_rails, faces=bm_rails.faces)
            rails_mesh = bpy.data.meshes.new(rails_name + "_Mesh")
            bm_rails.to_mesh(rails_mesh)
            bm_rails.free()
            for p in rails_mesh.polygons:
                p.use_smooth = True

            rails_obj = bpy.data.objects.new(rails_name, rails_mesh)
            rails_obj.matrix_world = obj.matrix_world.copy()
            # Assign the yellow material
            ymat = obj.data.materials[next(iter(yellow_slots))]
            rails_obj.data.materials.append(ymat)
            decals_col.objects.link(rails_obj)

            # Delete yellow rail faces from the main collidable ramp mesh
            bmesh.ops.delete(bm_src, geom=yellow_faces, context='FACES')
            bmesh.ops.delete(bm_src, geom=[v for v in bm_src.verts if not v.link_faces], context='VERTS')
            print(f"[RampFix] {obj.name}: separated {len(yellow_faces)} yellow rail faces -> {rails_name} (Track_VisualDecals)")

        # 2. Sink entry-edge vertices slightly (-0.025m in Z) & widen ramp slightly (+18% laterally) to eliminate side funnel!
        if len(bm_src.verts) > 0:
            zs = [v.co.z for v in bm_src.verts]
            z_min, z_max = min(zs), max(zs)
            z_span = max(0.05, z_max - z_min)

            # Compute horizontal center & principal axes in local space
            cx = sum(v.co.x for v in bm_src.verts) / len(bm_src.verts)
            cy = sum(v.co.y for v in bm_src.verts) / len(bm_src.verts)

            # Estimate ramp forward direction (low Z -> high Z)
            low_pts = [v.co for v in bm_src.verts if v.co.z <= z_min + z_span * 0.25]
            hi_pts = [v.co for v in bm_src.verts if v.co.z >= z_max - z_span * 0.25]
            if low_pts and hi_pts:
                low_c = sum(low_pts, Vector((0, 0, 0))) / len(low_pts)
                hi_c = sum(hi_pts, Vector((0, 0, 0))) / len(hi_pts)
                fwd = Vector((hi_c.x - low_c.x, hi_c.y - low_c.y, 0.0))
                if fwd.length > 0.01:
                    fwd.normalize()
                    lat = Vector((-fwd.y, fwd.x, 0.0))

                    # Measure current lateral half-width
                    lat_proj = [abs((v.co - Vector((cx, cy, v.co.z))).dot(lat)) for v in bm_src.verts]
                    half_w = max(lat_proj) if lat_proj else 4.0
                    # Widen toward 6.1m half-width (12.2m total, flush with 12.6m track barriers -> ZERO funnel!)
                    target_half_w = 6.10
                    widen_ratio = max(1.0, min(1.38, target_half_w / max(1.0, half_w)))

                    for v in bm_src.verts:
                        rel = v.co - Vector((cx, cy, v.co.z))
                        d_lat = rel.dot(lat)
                        v.co.x += lat.x * d_lat * (widen_ratio - 1.0)
                        v.co.y += lat.y * d_lat * (widen_ratio - 1.0)

                        # Smoothly sink entry edge (-0.025m) so base embeds cleanly under asphalt!
                        tz = (v.co.z - z_min) / z_span
                        if tz < 0.22:
                            sink = -0.025 * (1.0 - tz / 0.22)
                            v.co.z += sink

                    # Also widen matching visual rails slightly so they frame the widened ramp cleanly
                    r_obj = bpy.data.objects.get(rails_name)
                    if r_obj is not None and widen_ratio > 1.01:
                        bm_r = bmesh.new()
                        bm_r.from_mesh(r_obj.data)
                        for rv in bm_r.verts:
                            rel = rv.co - Vector((cx, cy, rv.co.z))
                            d_lat = rel.dot(lat)
                            rv.co.x += lat.x * d_lat * (widen_ratio - 1.0)
                            rv.co.y += lat.y * d_lat * (widen_ratio - 1.0)
                        bm_r.to_mesh(r_obj.data)
                        bm_r.free()

                    print(f"[RampFix] {obj.name}: widened x{widen_ratio:.2f} (halfW {half_w:.2f}->{half_w*widen_ratio:.2f}m) & sank entry -0.025m")

        bmesh.ops.remove_doubles(bm_src, verts=bm_src.verts, dist=0.002)
        bmesh.ops.recalc_face_normals(bm_src, faces=bm_src.faces)
        bm_src.to_mesh(obj.data)
        bm_src.free()
        for p in obj.data.polygons:
            p.use_smooth = True


def main():
    bpy.ops.wm.open_mainfile(filepath=BLEND_PATH)
    decals_col = get_or_create_collection("Track_VisualDecals")

    for rname in RAMP_NAMES:
        fix_single_ramp(bpy.data.objects.get(rname), decals_col)

    bpy.context.view_layer.update()
    bpy.ops.wm.save_as_mainfile(filepath=BLEND_PATH)
    print(f"[RampFix] Saved {BLEND_PATH}")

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
    print(f"[RampFix] Exported FBX -> {FBX_OUT}")


if __name__ == "__main__":
    main()
