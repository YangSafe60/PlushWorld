"""
PlushWorld — Clean Subdivision-Surface Seated Giant Dog V3 (Blender 5.x bpy)
=============================================================================
Rebuilds Assets/Models/Props/Backyard_DogHead.fbx using clean quad-based
Subdivision Surface meshes (ZERO Voxel Remesh zigzag color boundaries, ZERO
holes in mouth/tongue, ZERO duplicate eyelids, FULL seated body with rounded
back, folded hind haunches, planted front legs, and fluffy tail!).

Hierarchy & Pivots (100% compatible with BackyardDogController.cs, Scale = 1,1,1):
  DogHead_Root (0, 0, 0 — seated firmly on backyard grass Z = 0)
    ├── Dog_Torso (full seated Golden Retriever body: rounded back, folded hind haunches + hind paws,
    │              planted front legs + paws, fluffy cream chest bib, fluffy curved tail,
    │              snug red leather collar + gold buckle + gold bone ID tag)
    └── Dog_Head_Pivot (0, -0.35, 4.55 — ONLY rotated <= ±25° in Unity, never detached!)
          ├── Dog_Head (smooth golden cranium + crown tuft, clean cream muzzle/jowls, sealed dark mouth interior,
          │             rounded black nose w/ nostrils, 1 clean pair of cute brows, silky floppy ears w/ inner fold)
          ├── Dog_Eye_L (round glossy eye: white sclera + warm brown iris + black pupil + catchlight)
          ├── Dog_Eye_R
          ├── Dog_Jaw_Pivot -> Dog_Jaw (clean rounded cream chin, sealed gums, cute teeth, smooth curved pink tongue)
          └── Anchor_DogMouth

Outputs:
  - Assets/Models/Props/Backyard_DogHead.fbx
  - Blender/Renders/Backyard_DogV3_Check.png (Front 3/4 + Side Profile together!)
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
RENDER_V3_OUT = os.path.join(RENDERS_DIR, "Backyard_DogV3_Check.png")

os.makedirs(PROPS_FBX_DIR, exist_ok=True)
os.makedirs(RENDERS_DIR, exist_ok=True)


# ==============================================================================
# MATERIALS (SOFT PLUSHWORLD CARTOON PALETTE — MATCHES GIRA / BENTO)
# ==============================================================================

def hex_to_rgba(hex_str, alpha=1.0):
    hex_str = hex_str.lstrip("#")
    r = int(hex_str[0:2], 16) / 255.0
    g = int(hex_str[2:4], 16) / 255.0
    b = int(hex_str[4:6], 16) / 255.0
    def s2l(c):
        return c / 12.92 if c <= 0.04045 else ((c + 0.055) / 1.055) ** 2.4
    return (s2l(r), s2l(g), s2l(b), alpha)


def make_mat(name, color_hex, roughness=0.78, metallic=0.0, sheen=0.0):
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
    return mat


def create_dog_materials():
    return {
        "fur_gold":  make_mat("Mat_Dog_FurGolden",   "#DC9B4A", roughness=0.80, sheen=0.42),
        "fur_cream": make_mat("Mat_Dog_FurCream",    "#F8E6C4", roughness=0.82, sheen=0.45),
        "fur_brown": make_mat("Mat_Dog_FurBrown",    "#874D24", roughness=0.78, sheen=0.35),
        "ear_inner": make_mat("Mat_Dog_EarInner",    "#D49482", roughness=0.76, sheen=0.20),
        "nose":      make_mat("Mat_Dog_Nose",        "#1F1A18", roughness=0.24),
        "nostril":   make_mat("Mat_Dog_NostrilDark", "#0D0A0A", roughness=0.48),
        "eye_white": make_mat("Mat_Dog_EyeWhite",    "#FCFBF7", roughness=0.16),
        "eye_iris":  make_mat("Mat_Dog_EyeIris",     "#7A4116", roughness=0.14),
        "eye_pupil": make_mat("Mat_Dog_EyePupil",    "#100E0E", roughness=0.10),
        "tongue":    make_mat("Mat_Dog_TonguePink",  "#F2728C", roughness=0.44),
        "gums":      make_mat("Mat_Dog_GumsPink",    "#D65D72", roughness=0.52),
        "mouth_in":  make_mat("Mat_Dog_MouthDark",   "#541E26", roughness=0.72),
        "teeth":     make_mat("Mat_Dog_Teeth",       "#FAF6EC", roughness=0.28),
        "collar":    make_mat("Mat_Dog_CollarRed",   "#D62E2E", roughness=0.42),
        "gold":      make_mat("Mat_Dog_TagGold",     "#F4C430", roughness=0.24, metallic=0.84),
        "pad":       make_mat("Mat_Dog_PawPad",      "#48332C", roughness=0.72),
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


def make_subsurf_obj(col, name, bm, mat, subsurf_levels=2):
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    mesh = bpy.data.meshes.new(name)
    bm.to_mesh(mesh)
    bm.free()
    obj = bpy.data.objects.new(name, mesh)
    if mat:
        obj.data.materials.append(mat)
    col.objects.link(obj)
    if subsurf_levels > 0:
        mod = obj.modifiers.new("Subsurf", 'SUBSURF')
        mod.levels = subsurf_levels
        mod.render_levels = subsurf_levels
        bpy.ops.object.select_all(action='DESELECT')
        obj.select_set(True)
        bpy.context.view_layer.objects.active = obj
        bpy.ops.object.modifier_apply(modifier=mod.name)
    set_smooth(obj)
    return obj


def add_lofted_tube(col, name, sections, mat, ring_segs=18, cap_start=True, cap_end=True, subsurf=2):
    """
    Creates a silky-smooth quad-based Subdivision Surface organic tube/limb/body/tail/ear
    from a list of (center_vec3, rx, ry, rot_euler_xyz) cross-sections!
    Zero Voxel Remesh, 100% clean quad edge loops!
    """
    bm = bmesh.new()
    rings = []
    for pos, rx, ry, rot in sections:
        c = Vector(pos)
        rmat = Euler(rot, 'XYZ').to_matrix()
        ring = []
        for j in range(ring_segs):
            a = (j / ring_segs) * math.tau
            p_loc = Vector((math.cos(a) * rx, math.sin(a) * ry, 0.0))
            ring.append(bm.verts.new(c + rmat @ p_loc))
        rings.append(ring)

    for i in range(len(rings) - 1):
        for j in range(ring_segs):
            jn = (j + 1) % ring_segs
            bm.faces.new((rings[i][j], rings[i][jn], rings[i + 1][jn], rings[i + 1][j]))

    if cap_start:
        bm.faces.new(list(reversed(rings[0])))
    if cap_end:
        bm.faces.new(rings[-1])

    return make_subsurf_obj(col, name, bm, mat, subsurf_levels=subsurf)


def add_smooth_blob(col, name, loc, radii, rot=(0, 0, 0), mat=None, u=22, v=16):
    bm = bmesh.new()
    m = Matrix.Translation(Vector(loc)) @ Euler(rot, 'XYZ').to_matrix().to_4x4() @ Matrix.Diagonal((radii[0], radii[1], radii[2], 1.0))
    bmesh.ops.create_uvsphere(bm, u_segments=u, v_segments=v, radius=1.0, matrix=m)
    return make_subsurf_obj(col, name, bm, mat, subsurf_levels=0)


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
# BUILD CLEAN SUBDIVISION-SURFACE SEATED DOG V3
# ==============================================================================

def build_dog_v3(col, mats):
    root = add_empty(col, "DogHead_Root", loc=(0, 0, 0), size=0.9)

    # ------------------------------------------------------------------
    # 1. FULL SEATED DOG BODY (Rounded Back, Folded Hind Haunches, Front Legs, Fluffy Tail!)
    #    ZERO flat cut-off back — complete 360° adorable seated Golden Retriever!
    # ------------------------------------------------------------------
    torso_parts = []

    # Main Seated Torso & Neck lofted smoothly from grounded rump (Y=+2.4, Z=0.1) up to neck top (Y=-0.1, Z=4.6)!
    body_sections = [
        ((0.0,  2.35, 0.25), 1.95, 1.55, (math.radians(-12.0), 0, 0)),  # seated rump on grass
        ((0.0,  2.05, 1.15), 2.55, 2.35, (math.radians(-22.0), 0, 0)),  # wide rounded lower back & hips
        ((0.0,  1.35, 2.25), 2.48, 2.15, (math.radians(-26.0), 0, 0)),  # mid ribcage sloping forward
        ((0.0,  0.55, 3.15), 2.15, 1.85, (math.radians(-18.0), 0, 0)),  # broad upper chest & shoulders
        ((0.0,  0.05, 3.85), 1.55, 1.48, (math.radians( -8.0), 0, 0)),  # sturdy collar neck
        ((0.0, -0.20, 4.55), 1.32, 1.25, (math.radians(  0.0), 0, 0)),  # neck top inside head pivot
    ]
    torso_parts.append(add_lofted_tube(col, "Dog_BodySpine", body_sections, mats["fur_gold"], ring_segs=22, subsurf=2))

    # Clean, smooth Cream Chest Bib nestled softly onto the front of the chest (ZERO zigzag edges!)
    chest_sections = [
        ((0.0, -0.35, 0.70), 0.75, 0.45, (math.radians(24.0), 0, 0)),
        ((0.0, -0.82, 1.45), 1.38, 0.72, (math.radians(16.0), 0, 0)),
        ((0.0, -1.02, 2.35), 1.52, 0.80, (math.radians( 6.0), 0, 0)),
        ((0.0, -0.88, 3.10), 1.22, 0.65, (math.radians(-10.0), 0, 0)),
        ((0.0, -0.58, 3.48), 0.72, 0.40, (math.radians(-22.0), 0, 0)),
    ]
    torso_parts.append(add_lofted_tube(col, "Dog_CreamChest", chest_sections, mats["fur_cream"], ring_segs=18, subsurf=2))

    # Front Legs & Planted Front Paws (resting cleanly on grass Z = 0)
    for sx in (-1, 1):
        leg_secs = [
            ((sx * 1.92,  0.10, 2.95), 0.92, 0.98, (math.radians( 8.0), sx * math.radians( 6.0), 0)),  # shoulder
            ((sx * 1.88, -0.35, 1.85), 0.72, 0.78, (math.radians( 4.0), sx * math.radians( 2.0), 0)),  # upper foreleg
            ((sx * 1.80, -0.62, 0.75), 0.64, 0.68, (math.radians( 0.0), 0, 0)),                        # wrist
            ((sx * 1.78, -0.68, 0.28), 0.68, 0.74, (math.radians( 0.0), 0, 0)),                        # ankle
        ]
        torso_parts.append(add_lofted_tube(col, f"Dog_FrontLeg_{sx}", leg_secs, mats["fur_gold"], ring_segs=16, subsurf=2))
        # Cute plump cream front paw resting on grass (Z = 0..0.68m)
        torso_parts.append(add_smooth_blob(col, f"Dog_FrontPaw_{sx}", (sx * 1.78, -1.18, 0.36), (0.76, 0.98, 0.38), mat=mats["fur_cream"]))
        # 3 subtle cute toes on each resting paw
        for tx in (-0.34, 0.0, 0.34):
            torso_parts.append(add_smooth_blob(col, f"Dog_FToe_{sx}_{tx}", (sx * 1.78 + tx, -1.86, 0.24), (0.24, 0.32, 0.24), mat=mats["fur_cream"]))

    # Folded Hind Haunches & Tucked Hind Paws (classic seated dog silhouette from side & back!)
    for sx in (-1, 1):
        # Plump folded thigh resting on grass at sides of rump
        torso_parts.append(add_smooth_blob(
            col, f"Dog_HindHaunch_{sx}",
            (sx * 2.15, 2.05, 1.12), (1.18, 1.65, 1.12),
            rot=(math.radians(18.0), 0, sx * math.radians(-14.0)),
            mat=mats["fur_gold"]
        ))
        # Tucked hind paw peeking forward on the grass beside the haunch
        torso_parts.append(add_smooth_blob(
            col, f"Dog_HindPaw_{sx}",
            (sx * 2.52, 0.62, 0.34), (0.64, 0.96, 0.35),
            rot=(0, 0, sx * math.radians(-18.0)),
            mat=mats["fur_cream"]
        ))

    # Fluffy Curved Cartoon Tail wagging up behind the seated rump!
    tail_secs = [
        ((0.0, 3.65, 0.72), 0.42, 0.42, (math.radians(-68.0), 0, 0)),
        ((0.0, 4.45, 1.15), 0.56, 0.52, (math.radians(-48.0), 0, 0)),
        ((0.0, 5.05, 1.92), 0.64, 0.58, (math.radians(-22.0), 0, 0)),
        ((0.0, 5.22, 2.85), 0.52, 0.48, (math.radians(  4.0), 0, 0)),
        ((0.0, 5.02, 3.55), 0.28, 0.26, (math.radians( 22.0), 0, 0)),
        ((0.0, 4.82, 3.88), 0.08, 0.08, (math.radians( 30.0), 0, 0)),
    ]
    torso_parts.append(add_lofted_tube(col, "Dog_Tail", tail_secs, mats["fur_gold"], ring_segs=16, subsurf=2))
    # Cute cream tip tuft on tail
    torso_parts.append(add_smooth_blob(col, "Dog_TailTip", (0.0, 4.92, 3.65), (0.34, 0.32, 0.42), rot=(math.radians(24.0), 0, 0), mat=mats["fur_cream"]))

    # Snug Red Leather Collar around neck (sits cleanly at Z = 3.78m — NEVER clips the chest!)
    bm_c = bmesh.new()
    c_segs = 32
    r_maj = 1.48
    r_min = 0.24
    c_center = Vector((0.0, 0.08, 3.74))
    c_tilt = Euler((math.radians(-10.0), 0, 0), 'XYZ').to_matrix()
    c_rings = []
    for i in range(c_segs):
        a = (i / c_segs) * math.tau
        rad = Vector((math.cos(a), math.sin(a), 0.0))
        ring = []
        for j in range(12):
            b = (j / 12.0) * math.tau
            p_loc = rad * (r_maj + math.cos(b) * r_min) + Vector((0, 0, math.sin(b) * r_min * 1.15))
            ring.append(bm_c.verts.new(c_center + c_tilt @ p_loc))
        c_rings.append(ring)
    for i in range(c_segs):
        inext = (i + 1) % c_segs
        for j in range(12):
            jn = (j + 1) % 12
            bm_c.faces.new((c_rings[i][j], c_rings[inext][j], c_rings[inext][jn], c_rings[i][jn]))
    torso_parts.append(make_subsurf_obj(col, "Dog_Collar", bm_c, mats["collar"], subsurf_levels=1))

    # Gold Buckle (right side of collar) + Gold Bone ID Tag hanging cleanly in front of chest!
    bm_g = bmesh.new()
    m_bk = Matrix.Translation((1.68, -0.25, 3.74)) @ Euler((math.radians(-10.0), 0, math.radians(-12.0)), 'XYZ').to_matrix().to_4x4() @ Matrix.Diagonal((0.20, 0.54, 0.60, 1.0))
    bmesh.ops.create_cube(bm_g, size=1.0, matrix=m_bk)
    # Tag loop & bone plate cleanly in front of cream chest (Y = -1.78, Z = 3.24)
    m_ring = Matrix.Translation((0.0, -1.72, 3.50)) @ Matrix.Diagonal((0.12, 0.12, 0.16, 1.0))
    bmesh.ops.create_uvsphere(bm_g, u_segments=12, v_segments=8, radius=1.0, matrix=m_ring)
    m_bar = Matrix.Translation((0.0, -1.76, 3.16)) @ Matrix.Diagonal((0.76, 0.12, 0.26, 1.0))
    bmesh.ops.create_cube(bm_g, size=1.0, matrix=m_bar)
    for sx in (-0.38, 0.38):
        for sz in (-0.11, 0.11):
            m_k = Matrix.Translation((sx, -1.76, 3.16 + sz)) @ Matrix.Diagonal((0.16, 0.08, 0.15, 1.0))
            bmesh.ops.create_uvsphere(bm_g, u_segments=12, v_segments=8, radius=1.0, matrix=m_k)
    torso_parts.append(make_subsurf_obj(col, "Dog_CollarGold", bm_g, mats["gold"], subsurf_levels=1))

    torso_final = join_and_set_pivot(torso_parts, "Dog_Torso", pivot_world=(0.0, 0.0, 0.0))
    torso_final.parent = root

    # ------------------------------------------------------------------
    # 2. CLEAN SUBSURF HEAD UNDER Dog_Head_Pivot (0, -0.35, 4.55)
    #    ZERO zigzag color edges, ZERO double eyelids, SEALED mouth interior!
    # ------------------------------------------------------------------
    hp = Vector((0.0, -0.35, 4.55))
    head_pivot = add_empty(col, "Dog_Head_Pivot", loc=hp, parent=root, size=0.8)

    head_parts = []
    # Main soft rounded Golden Retriever cranium (clean Subdivision Surface)
    head_parts.append(add_smooth_blob(col, "DH_Cranium", hp + Vector((0.0, 0.18, 0.56)), (1.72, 1.62, 1.52), mat=mats["fur_gold"], u=28, v=22))
    # Soft warm golden cheek transitions
    for sx in (-1, 1):
        head_parts.append(add_smooth_blob(col, f"DH_CheekG_{sx}", hp + Vector((sx * 1.12, -0.28, -0.08)), (0.98, 0.98, 0.84), mat=mats["fur_gold"]))
    # Cute crown hair tuft (3 soft golden locks on top of head)
    for tx, ty, tz, rx, rz in [(0.0, -0.10, 2.08, 22.0, 0.0), (-0.28, 0.0, 1.98, 18.0, -18.0), (0.28, 0.0, 1.98, 18.0, 18.0)]:
        tuft_s = [
            (hp + Vector((tx, ty, tz - 0.18)), 0.28, 0.26, (math.radians(rx), math.radians(rz), 0)),
            (hp + Vector((tx, ty - 0.08, tz + 0.16)), 0.18, 0.16, (math.radians(rx + 10), math.radians(rz), 0)),
            (hp + Vector((tx, ty - 0.16, tz + 0.42)), 0.04, 0.04, (math.radians(rx + 18), math.radians(rz), 0)),
        ]
        head_parts.append(add_lofted_tube(col, f"DH_Tuft_{tx}", tuft_s, mats["fur_gold"], ring_segs=12, subsurf=1))

    # Clean, smooth Cream Muzzle & Soft Rounded Jowls (separate smooth subsurf -> ZERO jagged borders!)
    muzzle_secs = [
        (hp + Vector((0.0, -0.78,  0.14)), 1.24, 0.84, (math.radians(92.0), 0, 0)),
        (hp + Vector((0.0, -1.55,  0.06)), 1.14, 0.72, (math.radians(90.0), 0, 0)),
        (hp + Vector((0.0, -2.28, -0.02)), 0.86, 0.56, (math.radians(88.0), 0, 0)),
        (hp + Vector((0.0, -2.56, -0.04)), 0.44, 0.30, (math.radians(88.0), 0, 0)),
    ]
    head_parts.append(add_lofted_tube(col, "DH_MuzzleCream", muzzle_secs, mats["fur_cream"], ring_segs=22, subsurf=2))
    # Soft plump upper lips / jowls on left & right of muzzle
    for sx in (-1, 1):
        head_parts.append(add_smooth_blob(col, f"DH_Jowl_{sx}", hp + Vector((sx * 0.56, -1.86, -0.24)), (0.68, 0.76, 0.48), mat=mats["fur_cream"]))

    # Completely SEALED solid dark mouth roof inside muzzle (ZERO holes!)
    head_parts.append(add_smooth_blob(col, "DH_SealedMouthBack", hp + Vector((0.0, -1.05, -0.45)), (1.06, 0.92, 0.56), mat=mats["mouth_in"]))
    head_parts.append(add_smooth_blob(col, "DH_UpperPalate", hp + Vector((0.0, -1.58, -0.48)), (0.86, 0.78, 0.28), mat=mats["mouth_in"]))

    # Upper cute rounded cartoon teeth
    for sx in (-1, 1):
        head_parts.append(add_smooth_blob(col, f"DH_Canine_{sx}", hp + Vector((sx * 0.54, -1.96, -0.58)), (0.12, 0.11, 0.20), mat=mats["teeth"], u=14, v=10))
        head_parts.append(add_smooth_blob(col, f"DH_Incisor_{sx}", hp + Vector((sx * 0.19, -2.14, -0.52)), (0.13, 0.09, 0.11), mat=mats["teeth"], u=12, v=10))

    # Cute rounded heart-like black Dog Nose (clean Subdivision Surface) + 2 subtle dark nostrils
    nose_c = hp + Vector((0.0, -2.52, 0.26))
    nose_secs = [
        (nose_c + Vector((0.0,  0.18,  0.02)), 0.48, 0.34, (math.radians(90.0), 0, 0)),
        (nose_c + Vector((0.0, -0.06,  0.04)), 0.58, 0.38, (math.radians(90.0), 0, 0)),
        (nose_c + Vector((0.0, -0.24, -0.02)), 0.44, 0.30, (math.radians(90.0), 0, 0)),
        (nose_c + Vector((0.0, -0.34, -0.06)), 0.20, 0.15, (math.radians(90.0), 0, 0)),
    ]
    head_parts.append(add_lofted_tube(col, "DH_Nose", nose_secs, mats["nose"], ring_segs=20, subsurf=2))
    for sx in (-1, 1):
        head_parts.append(add_smooth_blob(col, f"DH_Nostril_{sx}", nose_c + Vector((sx * 0.22, -0.28, -0.03)), (0.10, 0.08, 0.08), mat=mats["nostril"], u=12, v=10))

    # STRICTLY ONE PAIR of simple, clean, expressive cartoon eyebrows (NO duplicate brown eyelids!)
    for sx in (-1, 1):
        head_parts.append(add_smooth_blob(
            col, f"DH_Brow_{sx}",
            hp + Vector((sx * 0.64, -1.26, 1.32)), (0.40, 0.18, 0.14),
            rot=(math.radians(6.0), sx * math.radians(-10.0), sx * math.radians(14.0)),
            mat=mats["fur_brown"], u=16, v=12
        ))

    # Silky-smooth Subdivision Surface Floppy Ears with soft pink inner fold!
    for sx in (-1, 1):
        ear_secs = [
            (hp + Vector((sx * 1.48,  0.16,  1.10)), 0.16, 0.52, (0, sx * math.radians(-20.0), 0)),
            (hp + Vector((sx * 1.88,  0.10,  0.72)), 0.20, 0.78, (0, sx * math.radians(-12.0), 0)),
            (hp + Vector((sx * 2.14,  0.02,  0.12)), 0.22, 0.94, (0, sx * math.radians( -4.0), 0)),
            (hp + Vector((sx * 2.22, -0.05, -0.56)), 0.20, 0.92, (0, sx * math.radians(  4.0), 0)),
            (hp + Vector((sx * 2.16, -0.10, -1.22)), 0.16, 0.78, (0, sx * math.radians( 10.0), 0)),
            (hp + Vector((sx * 2.02, -0.14, -1.78)), 0.12, 0.50, (0, sx * math.radians( 14.0), 0)),
            (hp + Vector((sx * 1.88, -0.15, -2.08)), 0.05, 0.18, (0, sx * math.radians( 16.0), 0)),
        ]
        head_parts.append(add_lofted_tube(col, f"DH_EarOuter_{sx}", ear_secs, mats["fur_brown"], ring_segs=18, subsurf=2))
        # Clean inner ear pink pad tucked smoothly on the inside face of the floppy ear
        head_parts.append(add_smooth_blob(
            col, f"DH_EarInner_{sx}",
            hp + Vector((sx * 1.98, -0.04, -0.55)), (0.09, 0.58, 1.05),
            rot=(0, sx * math.radians(4.0), 0),
            mat=mats["ear_inner"], u=16, v=12
        ))

    head_final = join_and_set_pivot(head_parts, "Dog_Head", pivot_world=hp)
    head_final.parent = head_pivot
    head_final.location = Vector((0.0, 0.0, 0.0))

    # ------------------------------------------------------------------
    # 3. CLEAN, ROUND, EXPRESSIVE CARTOON EYES (Dog_Eye_L, Dog_Eye_R)
    # ------------------------------------------------------------------
    eye_objs = []
    for sx, ename in ((-1, "Dog_Eye_L"), (1, "Dog_Eye_R")):
        ec = hp + Vector((sx * 0.62, -1.28, 0.76))
        e_parts = [
            add_smooth_blob(col, f"{ename}_Sclera",     ec,                                (0.37, 0.35, 0.39), mat=mats["eye_white"], u=22, v=16),
            add_smooth_blob(col, f"{ename}_Iris",       ec + Vector((0.0, -0.22, -0.04)),  (0.24, 0.18, 0.25), mat=mats["eye_iris"],  u=18, v=14),
            add_smooth_blob(col, f"{ename}_Pupil",      ec + Vector((0.0, -0.30, -0.05)),  (0.15, 0.12, 0.16), mat=mats["eye_pupil"], u=16, v=12),
            add_smooth_blob(col, f"{ename}_Catchlight", ec + Vector((0.08, -0.39, 0.06)),  (0.065, 0.04, 0.065), mat=mats["eye_white"], u=12, v=10),
        ]
        eye_obj = join_and_set_pivot(e_parts, ename, pivot_world=ec)
        eye_obj.parent = head_pivot
        eye_obj.location = ec - hp
        eye_objs.append(eye_obj)

    # ------------------------------------------------------------------
    # 4. ARTICULATED LOWER JAW + SMOOTH SOLID TONGUE (ZERO HOLES!)
    # ------------------------------------------------------------------
    jaw_hinge_world = hp + Vector((0.0, -0.42, -0.56))
    jaw_pivot = add_empty(col, "Dog_Jaw_Pivot", loc=(0.0, -0.42, -0.56), parent=head_pivot, size=0.6)

    jaw_parts = [
        # Clean rounded cream lower jaw / chin
        add_smooth_blob(col, "DJ_Chin", hp + Vector((0.0, -1.48, -0.88)), (0.94, 1.12, 0.38), mat=mats["fur_cream"], u=22, v=16),
        # Solid pink gums sealing the lower mouth floor cleanly
        add_smooth_blob(col, "DJ_Gums", hp + Vector((0.0, -1.52, -0.70)), (0.80, 0.90, 0.22), mat=mats["gums"], u=20, v=14),
    ]
    # Cute lower cartoon teeth
    for sx in (-1, 1):
        jaw_parts.append(add_smooth_blob(col, f"DJ_Canine_{sx}", hp + Vector((sx * 0.50, -1.96, -0.60)), (0.11, 0.10, 0.17), mat=mats["teeth"], u=12, v=10))
        jaw_parts.append(add_smooth_blob(col, f"DJ_Incisor_{sx}", hp + Vector((sx * 0.17, -2.08, -0.60)), (0.11, 0.08, 0.10), mat=mats["teeth"], u=12, v=10))

    # Smooth, solid, cute curved pink tongue slightly sticking out (clean Subdivision Surface — ZERO holes!)
    tongue_secs = [
        (hp + Vector((0.0, -1.15, -0.52)), 0.46, 0.14, (math.radians(88.0), 0, 0)),
        (hp + Vector((0.0, -1.68, -0.50)), 0.48, 0.14, (math.radians(84.0), 0, 0)),
        (hp + Vector((0.0, -2.14, -0.56)), 0.44, 0.13, (math.radians(66.0), 0, 0)),
        (hp + Vector((0.0, -2.44, -0.72)), 0.36, 0.11, (math.radians(46.0), 0, 0)),
        (hp + Vector((0.0, -2.58, -0.88)), 0.18, 0.07, (math.radians(34.0), 0, 0)),
    ]
    jaw_parts.append(add_lofted_tube(col, "DJ_Tongue", tongue_secs, mats["tongue"], ring_segs=18, subsurf=2))

    jaw_final = join_and_set_pivot(jaw_parts, "Dog_Jaw", pivot_world=jaw_hinge_world)
    jaw_final.parent = jaw_pivot
    jaw_final.location = Vector((0.0, 0.0, 0.0))

    mouth_anchor = add_empty(col, "Anchor_DogMouth", loc=(0.0, -1.70, -0.56), parent=head_pivot, size=0.55)

    return root, [root, torso_final, head_pivot, head_final, eye_objs[0], eye_objs[1], jaw_pivot, jaw_final, mouth_anchor]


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
    print(f"[DogV3] Exported FBX -> {filepath}")


def render_front_and_side_check(out_png, mats):
    """Renders TWO copies of Dog V3 side-by-side: Front 3/4 on Left + Full Seated Side Profile on Right!"""
    scene = bpy.context.scene
    for eng in ('BLENDER_EEVEE_NEXT', 'BLENDER_EEVEE', 'CYCLES'):
        try:
            scene.render.engine = eng
            break
        except Exception:
            continue
    scene.render.resolution_x = 1440
    scene.render.resolution_y = 720
    scene.render.image_settings.file_format = 'PNG'
    scene.render.filepath = out_png

    # Place original Dog on the left (Front 3/4) and build a second copy on the right (Side profile showing back + hind legs + tail!)
    left_root = bpy.data.objects.get("DogHead_Root")
    if left_root:
        left_root.location = Vector((-3.8, 0.0, 0.0))
        left_root.rotation_euler = Euler((0.0, 0.0, math.radians(-26.0)), 'XYZ')
    jaw_l = bpy.data.objects.get("Dog_Jaw_Pivot")
    if jaw_l:
        jaw_l.rotation_euler = Euler((math.radians(14.0), 0, 0), 'XYZ')

    side_col = bpy.data.collections.new("SidePreviewCopy")
    scene.collection.children.link(side_col)
    side_root, _ = build_dog_v3(side_col, mats)
    side_root.location = Vector((3.8, 0.8, 0.0))
    side_root.rotation_euler = Euler((0.0, 0.0, math.radians(82.0)), 'XYZ')

    studio = bpy.data.collections.new("Studio")
    scene.collection.children.link(studio)

    # Soft studio floor
    floor_mat = make_mat("StudioFloor", "#E9E3D8", roughness=0.86)
    bm_f = bmesh.new()
    bmesh.ops.create_cube(bm_f, size=1.0, matrix=Matrix.Translation((0, 0, -0.15)) @ Matrix.Diagonal((36, 26, 0.3, 1)))
    make_subsurf_obj(studio, "StudioFloor", bm_f, floor_mat, subsurf_levels=0)

    for name, energy, size, col_rgb, loc in [
        ("Key",  2200.0, 10.0, (1.0, 0.96, 0.88), ( 7.0, -13.0, 12.0)),
        ("Fill",  950.0, 12.0, (0.80, 0.90, 1.0), (-9.0,  -8.0,  8.0)),
        ("Rim",   750.0,  8.0, (1.0, 0.92, 0.78), ( 0.0,  11.0, 10.0)),
    ]:
        ld = bpy.data.lights.new(name, 'AREA')
        ld.energy = energy
        ld.size = size
        ld.color = col_rgb
        lo = bpy.data.objects.new(name, ld)
        lo.location = Vector(loc)
        lo.rotation_euler = (Vector((0, 0, 3.0)) - lo.location).to_track_quat('-Z', 'Y').to_euler()
        studio.objects.link(lo)

    world = bpy.data.worlds.new("StudioWorld")
    scene.world = world
    world.use_nodes = True
    bg = world.node_tree.nodes.get("Background")
    if bg:
        bg.inputs["Color"].default_value = (0.76, 0.84, 0.92, 1.0)
        bg.inputs["Strength"].default_value = 0.72

    cd = bpy.data.cameras.new("Cam")
    cd.lens = 38.0
    co = bpy.data.objects.new("Cam", cd)
    co.location = Vector((0.2, -16.8, 5.4))
    co.rotation_euler = (Vector((0.2, 0.4, 3.1)) - co.location).to_track_quat('-Z', 'Y').to_euler()
    studio.objects.link(co)
    scene.camera = co

    bpy.ops.render.render(write_still=True)
    print(f"[DogV3] Rendered Front + Side Check -> {out_png}")


def main():
    print("=" * 72)
    print("PlushWorld: Building Clean Subdivision-Surface Seated Dog V3")
    print("=" * 72)

    reset_scene()
    mats = create_dog_materials()
    dcol = bpy.data.collections.new("Backyard_DogHead")
    bpy.context.scene.collection.children.link(dcol)
    _, dog_objs = build_dog_v3(dcol, mats)

    for o in dog_objs:
        if o.type == 'MESH':
            tris = sum(max(1, len(p.vertices) - 2) for p in o.data.polygons)
            print(f"  Mesh {o.name:<18}: {tris} tris")

    export_fbx(dog_objs, DOG_HEAD_FBX)
    render_front_and_side_check(RENDER_V3_OUT, mats)
    print("[DogV3] DONE!")


if __name__ == "__main__":
    main()
