"""
PlushWorld — Organic Sculpted Giant Dog V2 Generator (Blender 5.x bpy)
======================================================================
Replaces primitive sphere assemblies with continuous, organic, Pixar / Party-Animals-style
sculpted meshes using Voxel Remesh + Smooth + Decimate:

  1. Assets/Models/Props/Backyard_DogHead.fbx (Scale = 1,1,1, grounded at Z = 0):
     DogHead_Root (0, 0, 0)
       ├── Dog_Torso (seamless Voxel-Remeshed chest, broad shoulders, front legs, thick neck + leather collar, gold buckle & bone ID tag)
       └── Dog_Head_Pivot (neck hinge at (0, -0.30, 4.60) — ONLY rotated in Unity, never detached!)
             ├── Dog_Head (seamless Voxel-Remeshed cranium, brow arch, cheeks, wide muzzle, drooping jowls, philtrum, recessed eye sockets, eyelids, crown/cheek fur tufts, heart-shaped nose w/ nostrils, curved floppy ears w/ inner fold, expressive brows)
             ├── Dog_Eye_L (sclera + amber-brown iris + centered black pupil + catchlight)
             ├── Dog_Eye_R
             ├── Dog_Jaw_Pivot -> Dog_Jaw (seamless lower jaw, pink gums, rounded cartoon teeth, curved organic tongue w/ groove)
             └── Anchor_DogMouth

  2. Assets/Models/Props/Backyard_DogPaw.fbx (Scale = 1,1,1, pivot at Z = 0):
     DogPaw_Root (0, 0, 0)
       └── Dog_Paw (seamless Voxel-Remeshed forearm + wrist + palm + 4 defined toes w/ valleys, rounded claws & soft heart+toe paw pads)

  3. Validation Renders in Blender/Renders/:
     - Backyard_DogV2_Front34.png
     - Backyard_DogV2_Paw.png
"""

import math
import os
import bpy
import bmesh
from mathutils import Vector, Matrix, Euler

PROJECT_ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), ".."))
PROPS_FBX_DIR = os.path.join(PROJECT_ROOT, "Assets", "Models", "Props")
RENDERS_DIR = os.path.join(PROJECT_ROOT, "Blender", "Renders")

DOG_HEAD_FBX = os.path.join(PROPS_FBX_DIR, "Backyard_DogHead.fbx")
DOG_PAW_FBX = os.path.join(PROPS_FBX_DIR, "Backyard_DogPaw.fbx")
RENDER_HEAD_OUT = os.path.join(RENDERS_DIR, "Backyard_DogV2_Front34.png")
RENDER_PAW_OUT = os.path.join(RENDERS_DIR, "Backyard_DogV2_Paw.png")

os.makedirs(PROPS_FBX_DIR, exist_ok=True)
os.makedirs(RENDERS_DIR, exist_ok=True)


# ==============================================================================
# MATERIALS (SOFT FUR PRINCIPLED BSDF WITH SHEEN FOR UNITY URP + BLENDER)
# ==============================================================================

def hex_to_rgba(hex_str, alpha=1.0):
    hex_str = hex_str.lstrip("#")
    r = int(hex_str[0:2], 16) / 255.0
    g = int(hex_str[2:4], 16) / 255.0
    b = int(hex_str[4:6], 16) / 255.0
    def s2l(c):
        return c / 12.92 if c <= 0.04045 else ((c + 0.055) / 1.055) ** 2.4
    return (s2l(r), s2l(g), s2l(b), alpha)


def make_mat(name, color_hex, roughness=0.80, metallic=0.0, sheen=0.0):
    mat = bpy.data.materials.get(name)
    if mat is None:
        mat = bpy.data.materials.new(name)
    mat.use_nodes = True
    bsdf = mat.node_tree.nodes.get("Principled BSDF")
    bsdf.inputs["Base Color"].default_value = hex_to_rgba(color_hex, 1.0)
    bsdf.inputs["Roughness"].default_value = roughness
    bsdf.inputs["Metallic"].default_value = metallic
    if sheen > 0.0 and "Sheen Weight" in bsdf.inputs:
        bsdf.inputs["Sheen Weight"].default_value = sheen
        if "Sheen Roughness" in bsdf.inputs:
            bsdf.inputs["Sheen Roughness"].default_value = 0.65
    return mat


def create_dog_materials():
    return {
        "fur_gold":    make_mat("Mat_Dog_FurGolden",    "#D89444", roughness=0.82, sheen=0.45),
        "fur_cream":   make_mat("Mat_Dog_FurCream",     "#F7E3BE", roughness=0.84, sheen=0.48),
        "fur_brown":   make_mat("Mat_Dog_FurBrown",     "#7E4420", roughness=0.80, sheen=0.38),
        "ear_inner":   make_mat("Mat_Dog_EarInner",     "#C98878", roughness=0.78, sheen=0.25),
        "nose":        make_mat("Mat_Dog_Nose",         "#1E1918", roughness=0.24),
        "nostril":     make_mat("Mat_Dog_NostrilDark",  "#0E0B0B", roughness=0.45),
        "eye_white":   make_mat("Mat_Dog_EyeWhite",     "#FCFBF7", roughness=0.16),
        "eye_iris":    make_mat("Mat_Dog_EyeIris",      "#8B4C1A", roughness=0.14),
        "eye_pupil":   make_mat("Mat_Dog_EyePupil",     "#100E0E", roughness=0.10),
        "eyelid":      make_mat("Mat_Dog_EyelidDark",   "#6A391B", roughness=0.72, sheen=0.25),
        "tongue":      make_mat("Mat_Dog_TonguePink",   "#EE6B86", roughness=0.42),
        "gums":        make_mat("Mat_Dog_GumsPink",     "#D45B6E", roughness=0.50),
        "mouth_in":    make_mat("Mat_Dog_MouthDark",    "#4C1B22", roughness=0.70),
        "teeth":       make_mat("Mat_Dog_Teeth",        "#FAF6EC", roughness=0.30),
        "collar":      make_mat("Mat_Dog_CollarRed",    "#CF2A2A", roughness=0.44),
        "gold":        make_mat("Mat_Dog_TagGold",      "#F2C030", roughness=0.24, metallic=0.85),
        "pad":         make_mat("Mat_Dog_PawPad",       "#45312A", roughness=0.74),
        "claw":        make_mat("Mat_Dog_ClawDark",     "#302420", roughness=0.45),
    }


def reset_scene():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.context.scene.unit_settings.system = 'METRIC'
    bpy.context.scene.unit_settings.scale_length = 1.0


def set_smooth(obj):
    if obj.type != 'MESH':
        return
    mesh = obj.data
    if hasattr(mesh, "polygons"):
        mesh.polygons.foreach_set("use_smooth", [True] * len(mesh.polygons))
    if hasattr(mesh, "use_auto_smooth"):
        mesh.use_auto_smooth = True
        mesh.auto_smooth_angle = math.radians(45.0)


def add_empty(col, name, loc=(0, 0, 0), rot=(0, 0, 0), parent=None, size=0.6):
    emp = bpy.data.objects.new(name, None)
    emp.empty_display_type = 'ARROWS'
    emp.empty_display_size = size
    emp.location = Vector(loc)
    emp.rotation_euler = Euler(rot, 'XYZ')
    col.objects.link(emp)
    if parent is not None:
        emp.parent = parent
    return emp


def bm_add_ellipsoid(bm, center, radii, rot=(0, 0, 0), u=22, v=16):
    mat = Matrix.Translation(Vector(center)) @ Euler(rot, 'XYZ').to_matrix().to_4x4() @ Matrix.Diagonal((radii[0], radii[1], radii[2], 1.0))
    bmesh.ops.create_uvsphere(bm, u_segments=u, v_segments=v, radius=1.0, matrix=mat)


def bm_add_capsule_cyl(bm, center, r1, r2, depth, rot=(0, 0, 0), segs=22):
    mat = Matrix.Translation(Vector(center)) @ Euler(rot, 'XYZ').to_matrix().to_4x4()
    bmesh.ops.create_cone(bm, cap_ends=True, cap_tris=False, segments=segs, radius1=r1, radius2=r2, depth=depth, matrix=mat)


def bm_add_box(bm, center, size, rot=(0, 0, 0)):
    mat = Matrix.Translation(Vector(center)) @ Euler(rot, 'XYZ').to_matrix().to_4x4() @ Matrix.Diagonal((size[0], size[1], size[2], 1.0))
    bmesh.ops.create_cube(bm, size=1.0, matrix=mat)


def create_mesh_obj(col, name, bm, mat=None):
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    mesh = bpy.data.meshes.new(name)
    bm.to_mesh(mesh)
    bm.free()
    obj = bpy.data.objects.new(name, mesh)
    if mat:
        obj.data.materials.append(mat)
    col.objects.link(obj)
    set_smooth(obj)
    return obj


def voxel_remesh_smooth_decimate(obj, voxel_size=0.045, smooth_iters=10, smooth_factor=0.52, target_tris=7500, cutters=None):
    """
    Core anti-'glued spheres' pipeline:
      1. Optional Boolean Difference cutters (eye sockets, philtrum, mouth cavity, nostrils)
      2. Voxel Remesh -> fuses every overlapping volume into ONE continuous organic manifold!
      3. Smooth modifier -> melts hard creases into Pixar/Party Animals organic contours
      4. Decimate -> clean game-ready triangle budget (~5k-9k tris per major part)
    """
    bpy.ops.object.select_all(action='DESELECT')
    obj.select_set(True)
    bpy.context.view_layer.objects.active = obj

    # First Voxel Remesh so all intersecting primitives fuse cleanly BEFORE boolean sockets!
    rem1 = obj.modifiers.new("Remesh_Fuse", 'REMESH')
    rem1.mode = 'VOXEL'
    rem1.voxel_size = voxel_size
    rem1.use_smooth_shade = True
    bpy.ops.object.modifier_apply(modifier=rem1.name)

    # Apply optional smooth boolean carve cutters (eye sockets, philtrum, mouth cavity)
    if cutters:
        for c_obj in cutters:
            bmod = obj.modifiers.new(f"Carve_{c_obj.name}", 'BOOLEAN')
            bmod.operation = 'DIFFERENCE'
            bmod.solver = 'FLOAT' if 'FLOAT' in [i.identifier for i in bmod.bl_rna.properties['solver'].enum_items] else 'EXACT'
            bmod.object = c_obj
            bpy.ops.object.modifier_apply(modifier=bmod.name)
            bpy.data.objects.remove(c_obj, do_unlink=True)

        # Second fast Voxel Remesh to seal boolean boundaries smoothly
        rem2 = obj.modifiers.new("Remesh_Seal", 'REMESH')
        rem2.mode = 'VOXEL'
        rem2.voxel_size = voxel_size * 0.92
        rem2.use_smooth_shade = True
        bpy.ops.object.modifier_apply(modifier=rem2.name)

    # Organic Smooth pass
    sm = obj.modifiers.new("OrganicSmooth", 'SMOOTH')
    sm.factor = smooth_factor
    sm.iterations = smooth_iters
    bpy.ops.object.modifier_apply(modifier=sm.name)

    # Decimate to crisp game-ready tri budget
    cur_tris = sum(max(1, len(p.vertices) - 2) for p in obj.data.polygons)
    if cur_tris > target_tris:
        dec = obj.modifiers.new("GameDecimate", 'DECIMATE')
        dec.decimate_type = 'COLLAPSE'
        dec.ratio = max(0.08, min(1.0, target_tris / float(cur_tris)))
        bpy.ops.object.modifier_apply(modifier=dec.name)

    # Clean outward normals + smooth shading
    bm = bmesh.new()
    bm.from_mesh(obj.data)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    bm.to_mesh(obj.data)
    bm.free()
    obj.data.update()
    set_smooth(obj)


def join_and_set_pivot(objs, final_name, pivot_world=(0.0, 0.0, 0.0)):
    valid = [o for o in objs if o is not None and o.type == 'MESH']
    bpy.ops.object.select_all(action='DESELECT')
    for o in valid:
        o.select_set(True)
    bpy.context.view_layer.objects.active = valid[0]
    bpy.ops.object.join()
    merged = bpy.context.view_layer.objects.active
    merged.name = final_name
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)

    px, py, pz = pivot_world
    if abs(px) > 1e-6 or abs(py) > 1e-6 or abs(pz) > 1e-6:
        for v in merged.data.vertices:
            v.co.x -= px
            v.co.y -= py
            v.co.z -= pz
        merged.location = Vector(pivot_world)
        merged.data.update()

    bm = bmesh.new()
    bm.from_mesh(merged.data)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    bm.to_mesh(merged.data)
    bm.free()
    merged.data.update()
    set_smooth(merged)
    return merged


# ==============================================================================
# 1. ORGANIC SCULPTED DOG HEAD + TORSO (Backyard_DogHead.fbx)
# ==============================================================================

def build_organic_dog_head_and_torso(col, mats):
    root = add_empty(col, "DogHead_Root", loc=(0, 0, 0), size=0.9)

    # ------------------------------------------------------------------
    # A. SEAMLESS VOXEL-REMESHED TORSO + SHOULDERS + LEGS + NECK (Z = 0..4.8m)
    # ------------------------------------------------------------------
    bm_t = bmesh.new()
    # Grounded seated barrel torso (Z = 0.0 .. 4.1m)
    bm_add_capsule_cyl(bm_t, (0.0, 1.55, 1.45), 2.75, 2.50, 2.90)
    bm_add_ellipsoid(bm_t, (0.0, 1.15, 2.55), (2.75, 2.45, 2.15))
    # Fluffy protruding cream chest bib + 3 sculpted chest fur tufts
    bm_add_ellipsoid(bm_t, (0.0, -0.35, 2.40), (1.95, 1.45, 1.85))
    for i, (tx, tz, sc) in enumerate([(-0.55, 2.85, 0.55), (0.0, 2.55, 0.65), (0.55, 2.85, 0.55)]):
        bm_add_capsule_cyl(bm_t, (tx, -1.55, tz - 0.25), 0.36 * sc, 0.08, 0.95, rot=(math.radians(38.0), 0, 0))
    # Thick muscular neck flowing up into Dog_Head_Pivot (0, -0.30, 4.60)
    bm_add_capsule_cyl(bm_t, (0.0, 0.25, 3.85), 1.85, 1.48, 2.15, rot=(math.radians(18.0), 0, 0))
    # Broad organic shoulders + front legs planted on the grass (Z = 0)
    for sx in (-1, 1):
        bm_add_ellipsoid(bm_t, (sx * 2.15, 0.55, 2.70), (1.35, 1.45, 1.45))
        bm_add_capsule_cyl(bm_t, (sx * 2.28, -0.05, 1.40), 0.98, 1.18, 2.80, rot=(math.radians(-8.0), 0, 0))
        bm_add_ellipsoid(bm_t, (sx * 2.28, -0.78, 0.42), (0.98, 1.25, 0.48))

    torso_mesh = create_mesh_obj(col, "Dog_Torso_Sculpt", bm_t, mats["fur_gold"])
    voxel_remesh_smooth_decimate(torso_mesh, voxel_size=0.065, smooth_iters=10, smooth_factor=0.52, target_tris=4600)

    # Assign fluffy cream material cleanly to front chest & front paw tips
    torso_mesh.data.materials.append(mats["fur_cream"])
    for p in torso_mesh.data.polygons:
        c = p.center
        # Front chest bib mask
        if c.y < -0.55 and abs(c.x) < 1.55 and 0.95 < c.z < 3.45:
            p.material_index = 1
        elif c.y < -0.85 and c.z < 0.72:
            p.material_index = 1

    # Red Leather Collar + Gold Metallic Buckle + Gold Bone ID Tag!
    collar_parts = [torso_mesh]
    bm_c = bmesh.new()
    segs = 32
    r_maj = 1.72
    r_min = 0.24
    c_center = Vector((0.0, 0.14, 3.68))
    c_tilt = Euler((math.radians(18.0), 0, 0), 'XYZ').to_matrix()
    rings = []
    for i in range(segs):
        a = (i / segs) * math.tau
        ring = []
        radial = Vector((math.cos(a), math.sin(a), 0.0))
        for j in range(12):
            b = (j / 12.0) * math.tau
            p_loc = radial * (r_maj + math.cos(b) * r_min) + Vector((0, 0, math.sin(b) * r_min * 1.15))
            ring.append(bm_c.verts.new(c_center + c_tilt @ p_loc))
        rings.append(ring)
    for i in range(segs):
        inext = (i + 1) % segs
        for j in range(12):
            jnext = (j + 1) % 12
            bm_c.faces.new((rings[i][j], rings[inext][j], rings[inext][jnext], rings[i][jnext]))
    collar_obj = create_mesh_obj(col, "Dog_Collar", bm_c, mats["collar"])
    collar_parts.append(collar_obj)

    # Gold Buckle on side + Gold Bone-Shaped ID Tag hanging in front!
    bm_g = bmesh.new()
    bm_add_box(bm_g, (1.72, -0.35, 3.60), (0.22, 0.56, 0.62), rot=(math.radians(18.0), 0, math.radians(-16.0)))
    # Gold tag ring + bone-shaped tag plate at front of collar
    bm_add_capsule_cyl(bm_g, (0.0, -1.62, 3.12), 0.12, 0.12, 0.16, rot=(math.pi * 0.5, 0, 0))
    bm_add_box(bm_g, (0.0, -1.66, 2.74), (0.76, 0.14, 0.28))
    for sx in (-0.38, 0.38):
        for sz in (-0.12, 0.12):
            bm_add_ellipsoid(bm_g, (sx, -1.66, 2.74 + sz), (0.17, 0.08, 0.16), u=14, v=10)
    gold_obj = create_mesh_obj(col, "Dog_CollarGold", bm_g, mats["gold"])
    collar_parts.append(gold_obj)

    torso_final = join_and_set_pivot(collar_parts, "Dog_Torso", pivot_world=(0.0, 0.0, 0.0))
    torso_final.parent = root

    # ------------------------------------------------------------------
    # B. SEAMLESS VOXEL-REMESHED HEAD UNDER Dog_Head_Pivot (0, -0.30, 4.60)
    # ------------------------------------------------------------------
    hp = Vector((0.0, -0.30, 4.60))
    head_pivot = add_empty(col, "Dog_Head_Pivot", loc=hp, parent=root, size=0.8)

    bm_h = bmesh.new()
    # Sculpted cranium + forehead dome + brow arch
    bm_add_ellipsoid(bm_h, hp + Vector((0.0, 0.20, 0.52)), (1.76, 1.68, 1.56))
    bm_add_ellipsoid(bm_h, hp + Vector((0.0, -0.58, 1.05)), (1.32, 0.85, 0.68))  # brow ridge
    # Crown hair tuft (3 sculpted stylized locks on top of head!)
    bm_add_capsule_cyl(bm_h, hp + Vector((0.0, -0.15, 2.08)), 0.34, 0.06, 0.72, rot=(math.radians(32.0), 0, 0))
    bm_add_capsule_cyl(bm_h, hp + Vector((-0.28, -0.05, 1.98)), 0.26, 0.05, 0.58, rot=(math.radians(26.0), math.radians(-22.0), 0))
    bm_add_capsule_cyl(bm_h, hp + Vector((0.28, -0.05, 1.98)), 0.26, 0.05, 0.58, rot=(math.radians(26.0), math.radians(22.0), 0))
    # Fluffy sculpted cheeks + side cheek fur tufts
    for sx in (-1, 1):
        bm_add_ellipsoid(bm_h, hp + Vector((sx * 1.24, -0.42, -0.14)), (1.02, 1.05, 0.86))
        bm_add_capsule_cyl(bm_h, hp + Vector((sx * 2.05, -0.25, -0.28)), 0.28, 0.06, 0.65, rot=(0, sx * math.radians(68.0), 0))
    # Wide organic muzzle bridge + plump drooping upper jowls (lips)
    bm_add_ellipsoid(bm_h, hp + Vector((0.0, -1.42, 0.06)), (1.15, 1.28, 0.78))
    for sx in (-1, 1):
        bm_add_ellipsoid(bm_h, hp + Vector((sx * 0.62, -1.96, -0.30)), (0.76, 0.82, 0.58))
        bm_add_ellipsoid(bm_h, hp + Vector((sx * 0.92, -1.45, -0.36)), (0.62, 0.78, 0.52))
    # Smooth neck transition under skull so head never shows a gap when tilting ±25°!
    bm_add_ellipsoid(bm_h, hp + Vector((0.0, 0.45, -0.65)), (1.42, 1.25, 1.05))

    head_sculpt = create_mesh_obj(col, "Dog_Head_Sculpt", bm_h, mats["fur_gold"])

    # Boolean Cutters: recessed eye sockets + central philtrum groove + upper mouth cavity!
    cutters = []
    for sx in (-1, 1):
        bm_cut = bmesh.new()
        bm_add_ellipsoid(bm_cut, hp + Vector((sx * 0.66, -1.36, 0.78)), (0.46, 0.48, 0.46))
        cutters.append(create_mesh_obj(col, f"EyeSocketCut_{sx}", bm_cut))
    # Central philtrum groove below nose
    bm_ph = bmesh.new()
    bm_add_capsule_cyl(bm_ph, hp + Vector((0.0, -2.55, -0.25)), 0.14, 0.10, 0.85, rot=(math.radians(12.0), 0, 0))
    cutters.append(create_mesh_obj(col, "PhiltrumCut", bm_ph))
    # Recessed upper mouth roof cavity
    bm_mc = bmesh.new()
    bm_add_ellipsoid(bm_mc, hp + Vector((0.0, -1.55, -0.68)), (0.98, 1.08, 0.48))
    cutters.append(create_mesh_obj(col, "MouthRoofCut", bm_mc))

    voxel_remesh_smooth_decimate(head_sculpt, voxel_size=0.048, smooth_iters=11, smooth_factor=0.52, target_tris=7200, cutters=cutters)

    # Paint cream fur cleanly onto muzzle/jowls/lower cheeks + deep inner roof of mouth only!
    head_sculpt.data.materials.append(mats["fur_cream"])  # index 1
    head_sculpt.data.materials.append(mats["mouth_in"])   # index 2
    for p in head_sculpt.data.polygons:
        c = p.center - hp
        if c.z < -0.48 and (-2.05 < c.y < -0.75) and abs(c.x) < 0.72 and p.normal.z < -0.55:
            p.material_index = 2  # deep inner roof of mouth only (keeps outer jowls 100% clean cream!)
        elif c.y < -0.82 and c.z < 0.42:
            p.material_index = 1  # cream muzzle & jowls
        elif c.y < -0.20 and c.z < -0.18 and abs(c.x) < 1.85:
            p.material_index = 1  # cream lower cheeks

    head_extras = [head_sculpt]

    # 1. Sculpted Heart/Trapezoid Cartoon Dog Nose (NOT an oval ball!) with 2 recessed nostrils
    bm_n = bmesh.new()
    nose_c = hp + Vector((0.0, -2.56, 0.24))
    bm_add_ellipsoid(bm_n, nose_c + Vector((0.0, 0.0, 0.14)), (0.62, 0.40, 0.30))   # wide flat upper bridge
    bm_add_ellipsoid(bm_n, nose_c + Vector((-0.26, -0.04, 0.08)), (0.34, 0.36, 0.28))
    bm_add_ellipsoid(bm_n, nose_c + Vector(( 0.26, -0.04, 0.08)), (0.34, 0.36, 0.28))
    bm_add_ellipsoid(bm_n, nose_c + Vector((0.0, -0.02, -0.14)), (0.32, 0.34, 0.26))  # tapered heart bottom tip
    nose_obj = create_mesh_obj(col, "Dog_Nose", bm_n, mats["nose"])
    nose_cutters = []
    for sx in (-1, 1):
        bm_nc = bmesh.new()
        bm_add_ellipsoid(bm_nc, nose_c + Vector((sx * 0.28, -0.34, -0.02)), (0.14, 0.18, 0.12), rot=(0, 0, sx * math.radians(22.0)))
        nose_cutters.append(create_mesh_obj(col, f"NostrilCut_{sx}", bm_nc))
    voxel_remesh_smooth_decimate(nose_obj, voxel_size=0.028, smooth_iters=6, smooth_factor=0.5, target_tris=900, cutters=nose_cutters)
    head_extras.append(nose_obj)

    # 2. Sculpted Upper & Lower Eyelids framing the recessed eye sockets + Expressive Eyebrows
    bm_lid = bmesh.new()
    for sx in (-1, 1):
        ec = hp + Vector((sx * 0.66, -1.36, 0.78))
        # Upper curved eyelid arch
        bm_add_ellipsoid(bm_lid, ec + Vector((0.0, -0.08, 0.24)), (0.42, 0.36, 0.16), rot=(math.radians(14.0), sx * math.radians(-10.0), 0))
        # Subtle lower eyelid rim
        bm_add_ellipsoid(bm_lid, ec + Vector((0.0, -0.10, -0.26)), (0.38, 0.32, 0.10), rot=(math.radians(-10.0), 0, 0))
    head_extras.append(create_mesh_obj(col, "Dog_Eyelids", bm_lid, mats["eyelid"]))

    bm_br = bmesh.new()
    for sx in (-1, 1):
        bc = hp + Vector((sx * 0.72, -1.30, 1.38))
        bm_add_ellipsoid(bm_br, bc, (0.44, 0.20, 0.16), rot=(math.radians(8.0), sx * math.radians(-12.0), sx * math.radians(14.0)))
        bm_add_ellipsoid(bm_br, bc + Vector((sx * 0.22, 0.08, -0.05)), (0.28, 0.18, 0.14), rot=(0, sx * math.radians(-22.0), 0))
    brow_obj = create_mesh_obj(col, "Dog_Eyebrows", bm_br, mats["fur_brown"])
    voxel_remesh_smooth_decimate(brow_obj, voxel_size=0.03, smooth_iters=5, smooth_factor=0.5, target_tris=600)
    head_extras.append(brow_obj)

    # 3. Silky-Smooth Lofted Floppy Ears with Tapered Tips & Inner Ear Fold (zero bumpy spheres!)
    for sx in (-1, 1):
        bm_ear = bmesh.new()
        ear_steps = [
            (1.52,  0.18,  1.15, 0.16, 0.56),
            (1.92,  0.12,  0.80, 0.20, 0.80),
            (2.18,  0.04,  0.18, 0.22, 0.98),
            (2.26, -0.04, -0.52, 0.21, 0.96),
            (2.20, -0.10, -1.22, 0.18, 0.82),
            (2.04, -0.14, -1.80, 0.13, 0.54),
            (1.90, -0.15, -2.14, 0.06, 0.20),
        ]
        ring_segs = 18
        rings = []
        for ex, ey, ez, rx, ry in ear_steps:
            ring = []
            for j in range(ring_segs):
                a = (j / ring_segs) * math.tau
                vx = sx * (ex + math.cos(a) * rx)
                vy = ey + math.sin(a) * ry
                vz = ez
                ring.append(bm_ear.verts.new(hp + Vector((vx, vy, vz))))
            rings.append(ring)
        for i in range(len(rings) - 1):
            for j in range(ring_segs):
                jn = (j + 1) % ring_segs
                f_verts = (rings[i][j], rings[i][jn], rings[i + 1][jn], rings[i + 1][j]) if sx > 0 else (rings[i][jn], rings[i][j], rings[i + 1][j], rings[i + 1][jn])
                bm_ear.faces.new(f_verts)
        # Cap root & tapered tip smoothly
        bm_ear.faces.new(rings[0] if sx < 0 else list(reversed(rings[0])))
        bm_ear.faces.new(rings[-1] if sx > 0 else list(reversed(rings[-1])))
        ear_obj = create_mesh_obj(col, f"Dog_Ear_{sx}", bm_ear, mats["fur_brown"])
        sub = ear_obj.modifiers.new("EarSubsurf", 'SUBSURF')
        sub.levels = 2
        sub.render_levels = 2
        bpy.ops.object.select_all(action='DESELECT')
        ear_obj.select_set(True)
        bpy.context.view_layer.objects.active = ear_obj
        bpy.ops.object.modifier_apply(modifier=sub.name)
        set_smooth(ear_obj)
        # Inner ear fold tinted warmer pinkish-tan
        ear_obj.data.materials.append(mats["ear_inner"])
        for p in ear_obj.data.polygons:
            c = p.center - hp
            if (sx * p.normal.x < -0.40) and (-1.75 < c.z < 0.55) and abs(c.y) < 0.65:
                p.material_index = 1
        head_extras.append(ear_obj)

    # 4. Upper Cartoon Teeth & Gums
    bm_ut = bmesh.new()
    for sx in (-1, 1):
        bm_add_capsule_cyl(bm_ut, hp + Vector((sx * 0.62, -2.02, -0.58)), 0.14, 0.05, 0.34, rot=(math.pi, 0, 0), segs=14)
        bm_add_ellipsoid(bm_ut, hp + Vector((sx * 0.22, -2.18, -0.52)), (0.14, 0.10, 0.12), u=12, v=10)
    head_extras.append(create_mesh_obj(col, "Dog_UpperTeeth", bm_ut, mats["teeth"]))

    head_final = join_and_set_pivot(head_extras, "Dog_Head", pivot_world=hp)
    head_final.parent = head_pivot
    head_final.location = Vector((0.0, 0.0, 0.0))

    # ------------------------------------------------------------------
    # C. EXPRESSIVE MULTI-MATERIAL EYES (Sclera + Amber Iris + Black Pupil + Catchlight)
    # ------------------------------------------------------------------
    eye_objs = []
    for sx, ename in ((-1, "Dog_Eye_L"), (1, "Dog_Eye_R")):
        ec = hp + Vector((sx * 0.66, -1.36, 0.78))
        e_parts = []
        bm_sc = bmesh.new()
        bm_add_ellipsoid(bm_sc, ec, (0.39, 0.39, 0.39), u=22, v=18)
        e_parts.append(create_mesh_obj(col, f"{ename}_Sclera", bm_sc, mats["eye_white"]))

        bm_ir = bmesh.new()
        bm_add_ellipsoid(bm_ir, ec + Vector((0.0, -0.24, -0.05)), (0.25, 0.19, 0.25), u=18, v=14)
        e_parts.append(create_mesh_obj(col, f"{ename}_Iris", bm_ir, mats["eye_iris"]))

        bm_pu = bmesh.new()
        bm_add_ellipsoid(bm_pu, ec + Vector((0.0, -0.32, -0.06)), (0.16, 0.13, 0.16), u=16, v=12)
        e_parts.append(create_mesh_obj(col, f"{ename}_Pupil", bm_pu, mats["eye_pupil"]))

        bm_hl = bmesh.new()
        bm_add_ellipsoid(bm_hl, ec + Vector((0.09, -0.41, 0.06)), (0.065, 0.04, 0.065), u=12, v=10)
        e_parts.append(create_mesh_obj(col, f"{ename}_Catchlight", bm_hl, mats["eye_white"]))

        eye_obj = join_and_set_pivot(e_parts, ename, pivot_world=ec)
        eye_obj.parent = head_pivot
        eye_obj.location = ec - hp
        eye_objs.append(eye_obj)

    # ------------------------------------------------------------------
    # D. ARTICULATED LOWER JAW + ORGANIC CURVED TONGUE (Dog_Jaw_Pivot)
    # ------------------------------------------------------------------
    jaw_hinge_world = hp + Vector((0.0, -0.42, -0.58))
    jaw_pivot = add_empty(col, "Dog_Jaw_Pivot", loc=(0.0, -0.42, -0.58), parent=head_pivot, size=0.6)

    bm_j = bmesh.new()
    bm_add_ellipsoid(bm_j, hp + Vector((0.0, -1.45, -0.95)), (0.98, 1.15, 0.44))
    bm_add_ellipsoid(bm_j, hp + Vector((0.0, -2.02, -0.88)), (0.76, 0.65, 0.34))
    jaw_sculpt = create_mesh_obj(col, "Dog_Jaw_Sculpt", bm_j, mats["fur_cream"])
    voxel_remesh_smooth_decimate(jaw_sculpt, voxel_size=0.040, smooth_iters=8, smooth_factor=0.5, target_tris=1800)

    # Pink Gums + Lower Teeth
    jaw_parts = [jaw_sculpt]
    bm_gm = bmesh.new()
    bm_add_ellipsoid(bm_gm, hp + Vector((0.0, -1.52, -0.74)), (0.82, 0.92, 0.22))
    jaw_parts.append(create_mesh_obj(col, "Dog_LowerGums", bm_gm, mats["gums"]))

    bm_lt = bmesh.new()
    for sx in (-1, 1):
        bm_add_capsule_cyl(bm_lt, hp + Vector((sx * 0.56, -2.02, -0.64)), 0.13, 0.04, 0.28, segs=14)
        bm_add_ellipsoid(bm_lt, hp + Vector((sx * 0.20, -2.14, -0.64)), (0.12, 0.09, 0.11), u=12, v=10)
    jaw_parts.append(create_mesh_obj(col, "Dog_LowerTeeth", bm_lt, mats["teeth"]))

    # Curved organic pink panting tongue with center groove!
    bm_tg = bmesh.new()
    tongue_pts = [
        (0.0, -1.25, -0.60, 0.52, 0.24, 0.0),
        (0.0, -1.68, -0.58, 0.55, 0.22, 0.08),
        (0.0, -2.12, -0.64, 0.50, 0.19, 0.28),
        (0.0, -2.48, -0.82, 0.42, 0.16, 0.52),
        (0.0, -2.68, -1.02, 0.30, 0.12, 0.72),
    ]
    for tx, ty, tz, rx, rz, pitch in tongue_pts:
        bm_add_ellipsoid(bm_tg, hp + Vector((tx, ty, tz)), (rx, 0.34, rz), rot=(pitch, 0, 0))
    tongue_obj = create_mesh_obj(col, "Dog_Tongue", bm_tg, mats["tongue"])
    bm_tcut = bmesh.new()
    bm_add_capsule_cyl(bm_tcut, hp + Vector((0.0, -1.95, -0.44)), 0.12, 0.08, 1.45, rot=(math.radians(78.0), 0, 0))
    tcut_obj = create_mesh_obj(col, "TongueGrooveCut", bm_tcut)
    voxel_remesh_smooth_decimate(tongue_obj, voxel_size=0.032, smooth_iters=7, smooth_factor=0.5, target_tris=1200, cutters=[tcut_obj])
    jaw_parts.append(tongue_obj)

    jaw_final = join_and_set_pivot(jaw_parts, "Dog_Jaw", pivot_world=jaw_hinge_world)
    jaw_final.parent = jaw_pivot
    jaw_final.location = Vector((0.0, 0.0, 0.0))

    mouth_anchor = add_empty(col, "Anchor_DogMouth", loc=(0.0, -1.72, -0.58), parent=head_pivot, size=0.55)

    return root, [root, torso_final, head_pivot, head_final, eye_objs[0], eye_objs[1], jaw_pivot, jaw_final, mouth_anchor]


# ==============================================================================
# 2. ORGANIC SCULPTED DOG PAW (Backyard_DogPaw.fbx — CONTINUOUS MESH!)
# ==============================================================================

def build_organic_dog_paw(col, mats):
    """
    Seamless Voxel-Remeshed Giant Cartoon Dog Paw (~3.2m wide) + Forearm, pivot at Z = 0.0.
    """
    root = add_empty(col, "DogPaw_Root", loc=(0, 0, 0), size=0.8)

    bm_p = bmesh.new()
    # Broad rounded palm cushion resting cleanly at Z = 0.05..1.25m
    bm_add_ellipsoid(bm_p, (0.0, 0.10, 0.68), (1.42, 1.38, 0.64))
    # Tapered organic wrist & muscular forearm flowing up & slightly back (+Z, +Y)
    bm_add_capsule_cyl(bm_p, (0.0, 0.62, 1.48), 1.12, 1.18, 1.75, rot=(math.radians(-16.0), 0, 0))
    bm_add_capsule_cyl(bm_p, (0.0, 1.78, 4.70), 1.18, 1.46, 5.75, rot=(math.radians(-20.0), 0, 0))
    # 4 distinct plump toes fanning forward toward -Y with clear inter-toe valleys!
    toe_specs = [
        (-1.12, -0.82, 0.50, 0.72, -0.24),
        (-0.39, -1.16, 0.54, 0.78, -0.07),
        ( 0.39, -1.16, 0.54, 0.78,  0.07),
        ( 1.12, -0.82, 0.50, 0.72,  0.24),
    ]
    for tx, ty, rx, ry, rz_ang in toe_specs:
        bm_add_ellipsoid(bm_p, (tx, ty, 0.44), (rx, ry, 0.44), rot=(0, 0, rz_ang))

    paw_sculpt = create_mesh_obj(col, "Dog_Paw_Sculpt", bm_p, mats["fur_gold"])
    voxel_remesh_smooth_decimate(paw_sculpt, voxel_size=0.048, smooth_iters=9, smooth_factor=0.52, target_tris=5400)

    # Soft cream fur on the front toes
    paw_sculpt.data.materials.append(mats["fur_cream"])
    for p in paw_sculpt.data.polygons:
        if p.center.y < -0.58 and p.center.z < 0.92:
            p.material_index = 1

    paw_parts = [paw_sculpt]

    # Soft dark-brown Paw Pads (heart-shaped central metacarpal pad + 4 toe pads underneath at Z ~ 0.03m!)
    bm_pad = bmesh.new()
    # Heart-shaped main pad
    bm_add_ellipsoid(bm_pad, (0.0, 0.20, 0.10), (0.96, 0.80, 0.22))
    bm_add_ellipsoid(bm_pad, (-0.42, 0.56, 0.10), (0.52, 0.52, 0.20))
    bm_add_ellipsoid(bm_pad, ( 0.42, 0.56, 0.10), (0.52, 0.52, 0.20))
    for tx, ty, rx, ry, rz_ang in toe_specs:
        bm_add_ellipsoid(bm_pad, (tx, ty - 0.04, 0.08), (rx * 0.62, ry * 0.58, 0.16), rot=(0, 0, rz_ang))
    paw_parts.append(create_mesh_obj(col, "Dog_PawPads", bm_pad, mats["pad"]))

    # 4 short rounded cartoon claws at the tips of the toes
    bm_cl = bmesh.new()
    for tx, ty, rx, ry, rz_ang in toe_specs:
        bm_add_ellipsoid(bm_cl, (tx, ty - ry * 0.95, 0.22), (0.14, 0.24, 0.14), rot=(math.radians(12.0), 0, rz_ang))
    paw_parts.append(create_mesh_obj(col, "Dog_PawClaws", bm_cl, mats["claw"]))

    paw_final = join_and_set_pivot(paw_parts, "Dog_Paw", pivot_world=(0.0, 0.0, 0.0))
    paw_final.parent = root
    return root, [root, paw_final]


# ==============================================================================
# EXPORT & STUDIO RENDERS
# ==============================================================================

def export_fbx(objs, filepath):
    bpy.ops.object.select_all(action='DESELECT')
    for o in objs:
        if o is not None and o.name in bpy.data.objects:
            o.select_set(True)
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
    print(f"[DogV2] Exported FBX -> {filepath}")


def render_studio(out_png, cam_loc, cam_target, lens=42.0):
    scene = bpy.context.scene
    for eng in ('BLENDER_EEVEE_NEXT', 'BLENDER_EEVEE', 'CYCLES'):
        try:
            scene.render.engine = eng
            break
        except Exception:
            continue
    scene.render.resolution_x = 1280
    scene.render.resolution_y = 720
    scene.render.image_settings.file_format = 'PNG'
    scene.render.filepath = out_png

    studio = bpy.data.collections.new("Studio")
    scene.collection.children.link(studio)

    # Warm key + cool rim + soft fill
    for name, energy, size, col_rgb, loc in [
        ("Key",  1200.0, 8.0, (1.0, 0.95, 0.86), ( 6.5, -8.5, 9.5)),
        ("Fill",  520.0, 9.0, (0.78, 0.88, 1.0), (-7.5, -5.0, 6.0)),
        ("Rim",   420.0, 6.0, (1.0, 0.90, 0.72), ( 0.0,  7.5, 8.5)),
    ]:
        ld = bpy.data.lights.new(name, 'AREA')
        ld.energy = energy
        ld.size = size
        ld.color = col_rgb
        lo = bpy.data.objects.new(name, ld)
        lo.location = Vector(loc)
        lo.rotation_euler = (Vector(cam_target) - lo.location).to_track_quat('-Z', 'Y').to_euler()
        studio.objects.link(lo)

    world = bpy.data.worlds.new("StudioWorld")
    scene.world = world
    world.use_nodes = True
    bg = world.node_tree.nodes.get("Background")
    if bg:
        bg.inputs["Color"].default_value = (0.76, 0.84, 0.92, 1.0)
        bg.inputs["Strength"].default_value = 0.70

    cd = bpy.data.cameras.new("Cam")
    cd.lens = lens
    co = bpy.data.objects.new("Cam", cd)
    co.location = Vector(cam_loc)
    co.rotation_euler = (Vector(cam_target) - co.location).to_track_quat('-Z', 'Y').to_euler()
    studio.objects.link(co)
    scene.camera = co

    bpy.ops.render.render(write_still=True)
    print(f"[DogV2] Rendered -> {out_png}")


def main():
    print("=" * 72)
    print("PlushWorld: Sculpting Organic Dog V2 (Voxel Remesh + Smooth + Decimate)")
    print("=" * 72)

    # 1. Build, Export & Render Backyard_DogHead.fbx
    reset_scene()
    mats = create_dog_materials()
    hcol = bpy.data.collections.new("Backyard_DogHead")
    bpy.context.scene.collection.children.link(hcol)
    _, head_objs = build_organic_dog_head_and_torso(hcol, mats)

    # Report triangle counts
    for o in head_objs:
        if o.type == 'MESH':
            tris = sum(max(1, len(p.vertices) - 2) for p in o.data.polygons)
            print(f"  Mesh {o.name:<18}: {tris} tris")

    export_fbx(head_objs, DOG_HEAD_FBX)

    # Slightly open jaw for expressive 3/4 preview render!
    jaw_piv = bpy.data.objects.get("Dog_Jaw_Pivot")
    if jaw_piv:
        jaw_piv.rotation_euler = Euler((math.radians(16.0), 0, 0), 'XYZ')
    render_studio(RENDER_HEAD_OUT, cam_loc=(6.8, -10.5, 6.2), cam_target=(0.0, -0.2, 3.8), lens=40.0)

    # 2. Build, Export & Render Backyard_DogPaw.fbx
    reset_scene()
    mats = create_dog_materials()
    pcol = bpy.data.collections.new("Backyard_DogPaw")
    bpy.context.scene.collection.children.link(pcol)
    paw_root, paw_objs = build_organic_dog_paw(pcol, mats)
    for o in paw_objs:
        if o.type == 'MESH':
            tris = sum(max(1, len(p.vertices) - 2) for p in o.data.polygons)
            print(f"  Mesh {o.name:<18}: {tris} tris")

    export_fbx(paw_objs, DOG_PAW_FBX)

    # Tilt paw slightly upward for the preview render so BOTH the 4 toes AND soft paw pads underneath are clearly visible!
    paw_root.rotation_euler = Euler((math.radians(-48.0), 0.0, math.radians(-18.0)), 'XYZ')
    paw_root.location = Vector((0.0, 0.0, 1.35))
    render_studio(RENDER_PAW_OUT, cam_loc=(4.2, -7.2, 2.2), cam_target=(0.0, 0.2, 1.8), lens=40.0)

    print("[DogV2] DONE!")


if __name__ == "__main__":
    main()
