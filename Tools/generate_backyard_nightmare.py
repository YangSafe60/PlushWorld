"""
PlushWorld — Map_BackyardNightmare ("O Pesadelo do Quintal") Generator (Blender 5.x bpy)
=========================================================================================
Generates:
  1. Full Arena Map:
     - Blender/Maps/Map_BackyardNightmare_Final.blend
     - Assets/Models/Maps/Map_BackyardNightmare_Final.fbx
  2. Articulated Giant Dog Assets (separate FBX for Unity animation):
     - Assets/Models/Props/Backyard_DogHead.fbx
       (Dog_Head, Dog_Eye_L, Dog_Eye_R, Dog_Jaw_Pivot -> Dog_Jaw, Anchor_DogMouth)
     - Assets/Models/Props/Backyard_DogPaw.fbx
       (Dog_Paw with pads + long forearm, pivot at Z = 0)
  3. 5 Interactive Physics Props (separate FBX, Scale=(1,1,1), pivot at center of mass):
     - Assets/Models/Props/Prop_TupperwareLid.fbx (~1.1m)
     - Assets/Models/Props/Prop_RubberBone.fbx    (~2.2m)
     - Assets/Models/Props/Prop_Kibble.fbx        (~0.35m)
     - Assets/Models/Props/Prop_KetchupBottle.fbx (~1.8m)
     - Assets/Models/Props/Prop_PlasticCup.fbx    (~1.3m)
  4. 3 Preview Renders in Blender/Renders/:
     - Backyard_Overview_34.png
     - Backyard_DogScaleCheck.png
     - Backyard_PropsLineup.png
"""

import math
import os
import random
import bpy
import bmesh
from mathutils import Vector, Matrix, Euler

PROJECT_ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), ".."))
MAPS_BLEND_DIR = os.path.join(PROJECT_ROOT, "Blender", "Maps")
MAPS_FBX_DIR = os.path.join(PROJECT_ROOT, "Assets", "Models", "Maps")
PROPS_FBX_DIR = os.path.join(PROJECT_ROOT, "Assets", "Models", "Props")
PROPS_TEX_DIR = os.path.join(PROJECT_ROOT, "Assets", "Textures", "Props")
RENDERS_DIR = os.path.join(PROJECT_ROOT, "Blender", "Renders")
GIRA_FBX_PATH = os.path.join(PROJECT_ROOT, "Assets", "Models", "Characters", "Gira.fbx")
GIRA_TEX_PATH = os.path.join(PROJECT_ROOT, "Assets", "Models", "Characters", "Textures", "Textura.jpeg")

MAP_BLEND_OUT = os.path.join(MAPS_BLEND_DIR, "Map_BackyardNightmare_Final.blend")
MAP_FBX_OUT = os.path.join(MAPS_FBX_DIR, "Map_BackyardNightmare_Final.fbx")
GINGHAM_TEX_OUT = os.path.join(PROPS_TEX_DIR, "Tex_PicnicGingham.png")

RENDER_OVERVIEW_OUT = os.path.join(RENDERS_DIR, "Backyard_Overview_34.png")
RENDER_DOG_SCALE_OUT = os.path.join(RENDERS_DIR, "Backyard_DogScaleCheck.png")
RENDER_PROPS_OUT = os.path.join(RENDERS_DIR, "Backyard_PropsLineup.png")

for d in (MAPS_BLEND_DIR, MAPS_FBX_DIR, PROPS_FBX_DIR, PROPS_TEX_DIR, RENDERS_DIR):
    os.makedirs(d, exist_ok=True)


# ==============================================================================
# MATERIALS & GEOMETRY HELPERS (BLENDER 5.x SAFE)
# ==============================================================================

def hex_to_rgba(hex_str, alpha=1.0):
    hex_str = hex_str.lstrip("#")
    r = int(hex_str[0:2], 16) / 255.0
    g = int(hex_str[2:4], 16) / 255.0
    b = int(hex_str[4:6], 16) / 255.0
    def s2l(c):
        return c / 12.92 if c <= 0.04045 else ((c + 0.055) / 1.055) ** 2.4
    return (s2l(r), s2l(g), s2l(b), alpha)


def make_mat(name, color_hex, roughness=0.55, metallic=0.0, alpha=1.0, emission_hex=None, emission_strength=0.0):
    mat = bpy.data.materials.get(name)
    if mat is None:
        mat = bpy.data.materials.new(name)
    mat.use_nodes = True
    bsdf = mat.node_tree.nodes.get("Principled BSDF")
    bsdf.inputs["Base Color"].default_value = hex_to_rgba(color_hex, 1.0)
    bsdf.inputs["Roughness"].default_value = roughness
    bsdf.inputs["Metallic"].default_value = metallic
    if "Alpha" in bsdf.inputs:
        bsdf.inputs["Alpha"].default_value = alpha
    if alpha < 0.99:
        if hasattr(mat, "blend_method"):
            mat.blend_method = 'BLEND'
    if emission_hex and emission_strength > 0.0:
        bsdf.inputs["Emission Color"].default_value = hex_to_rgba(emission_hex, 1.0)
        bsdf.inputs["Emission Strength"].default_value = emission_strength
    return mat


def create_gingham_texture_file(filepath, size=512, tiles=8):
    """Generates a crisp red-and-white picnic gingham PNG texture for Blender + Unity URP."""
    img = bpy.data.images.new("Tex_PicnicGingham", width=size, height=size, alpha=False)
    pixels = [0.0] * (size * size * 4)
    cell = size // tiles
    # Warm cream-white, soft coral-pink overlap, vibrant picnic red
    c_white = (0.98, 0.96, 0.92)
    c_pink  = (0.94, 0.56, 0.54)
    c_red   = (0.84, 0.17, 0.17)
    for y in range(size):
        row_stripe = (y // cell) % 2 == 1
        for x in range(size):
            col_stripe = (x // cell) % 2 == 1
            if row_stripe and col_stripe:
                r, g, b = c_red
            elif row_stripe or col_stripe:
                r, g, b = c_pink
            else:
                r, g, b = c_white
            idx = (y * size + x) * 4
            pixels[idx] = r
            pixels[idx + 1] = g
            pixels[idx + 2] = b
            pixels[idx + 3] = 1.0
    img.pixels = pixels
    img.filepath_raw = filepath
    img.file_format = 'PNG'
    img.save()
    return img


def make_gingham_mat(name="Mat_Picnic_Tablecloth"):
    mat = bpy.data.materials.get(name)
    if mat is None:
        mat = bpy.data.materials.new(name)
    mat.use_nodes = True
    nt = mat.node_tree
    bsdf = nt.nodes.get("Principled BSDF")
    bsdf.inputs["Roughness"].default_value = 0.78
    bsdf.inputs["Metallic"].default_value = 0.0

    img = create_gingham_texture_file(GINGHAM_TEX_OUT, size=512, tiles=8)
    tex_node = nt.nodes.new("ShaderNodeTexImage")
    tex_node.image = img
    tex_node.extension = 'REPEAT'

    coord = nt.nodes.new("ShaderNodeTexCoord")
    mapping = nt.nodes.new("ShaderNodeMapping")
    mapping.inputs["Scale"].default_value = (3.5, 3.5, 1.0)
    nt.links.new(coord.outputs["UV"], mapping.inputs["Vector"])
    nt.links.new(mapping.outputs["Vector"], tex_node.inputs["Vector"])
    nt.links.new(tex_node.outputs["Color"], bsdf.inputs["Base Color"])
    return mat


def create_palette():
    return {
        # Picnic Table & Wood
        "wood_plank":     make_mat("Mat_Backyard_WoodPlank",     "#B8743E", roughness=0.68),
        "wood_plank_alt": make_mat("Mat_Backyard_WoodPlankAlt",  "#A66432", roughness=0.70),
        "wood_frame":     make_mat("Mat_Backyard_WoodFrame",     "#8C5128", roughness=0.72),
        "wood_fence":     make_mat("Mat_Backyard_FenceWood",     "#C99660", roughness=0.74),
        "wood_fence_dk":  make_mat("Mat_Backyard_FencePost",     "#A37040", roughness=0.76),
        "bolt_metal":     make_mat("Mat_Backyard_BoltMetal",     "#5C6670", roughness=0.40, metallic=0.75),
        "tablecloth":     make_gingham_mat("Mat_Picnic_Tablecloth"),

        # Dog Bowl & Water
        "bowl_outer":     make_mat("Mat_DogBowl_RedEnamel",      "#D93B3B", roughness=0.32, metallic=0.20),
        "bowl_steel":     make_mat("Mat_DogBowl_Steel",          "#C8D2DC", roughness=0.28, metallic=0.82),
        "bowl_badge":     make_mat("Mat_DogBowl_Badge",          "#FAF2E1", roughness=0.45),
        "water":          make_mat("Mat_DogBowl_Water",          "#38BDF8", roughness=0.12, metallic=0.05, alpha=0.72),

        # Picnic Basket
        "wicker_main":    make_mat("Mat_Basket_Wicker",          "#D49B54", roughness=0.74),
        "wicker_band":    make_mat("Mat_Basket_WickerDark",      "#B57938", roughness=0.76),
        "basket_liner":   make_mat("Mat_Basket_LinerCream",      "#FAF0DC", roughness=0.80),
        "basket_leather": make_mat("Mat_Basket_Leather",         "#6B3B1E", roughness=0.58),
        "basket_buckle":  make_mat("Mat_Basket_Brass",           "#E6B645", roughness=0.30, metallic=0.80),

        # Backyard Backdrop
        "grass":          make_mat("Mat_Backyard_Grass",         "#5DB84B", roughness=0.82),
        "grass_tuft":     make_mat("Mat_Backyard_GrassTuft",     "#4CA33E", roughness=0.78),
        "grass_bright":   make_mat("Mat_Backyard_GrassBright",   "#73C95B", roughness=0.78),
        "mud":            make_mat("Mat_Backyard_MudPuddle",     "#6B4426", roughness=0.28, metallic=0.04),
        "mud_rim":        make_mat("Mat_Backyard_MudRim",        "#7D5230", roughness=0.76),
        "doghouse_wall":  make_mat("Mat_Doghouse_Wall",          "#F2DCAC", roughness=0.70),
        "doghouse_roof":  make_mat("Mat_Doghouse_RoofRed",       "#D94436", roughness=0.58),
        "doghouse_dark":  make_mat("Mat_Doghouse_Interior",      "#2B1C12", roughness=0.90),
        "hose_green":     make_mat("Mat_GardenHose_Green",       "#2CA86B", roughness=0.42),
        "flower_pink":    make_mat("Mat_Flower_Pink",            "#F472B6", roughness=0.58),
        "flower_yellow":  make_mat("Mat_Flower_Yellow",          "#FACC15", roughness=0.55),
        "flower_white":   make_mat("Mat_Flower_White",           "#FAF8F2", roughness=0.58),

        # Giant Dog
        "dog_fur":        make_mat("Mat_Dog_FurGolden",          "#DFA354", roughness=0.76),
        "dog_fur_light":  make_mat("Mat_Dog_FurCream",           "#F6DFB8", roughness=0.78),
        "dog_ear":        make_mat("Mat_Dog_FurBrown",           "#9E5E2E", roughness=0.76),
        "dog_nose":       make_mat("Mat_Dog_Nose",               "#221C1A", roughness=0.26),
        "dog_eye_white":  make_mat("Mat_Dog_EyeWhite",           "#FCFAF5", roughness=0.20),
        "dog_eye_pupil":  make_mat("Mat_Dog_EyePupil",           "#171414", roughness=0.14),
        "dog_tongue":     make_mat("Mat_Dog_TonguePink",         "#F07188", roughness=0.46),
        "dog_mouth_in":   make_mat("Mat_Dog_MouthDark",          "#5E2228", roughness=0.65),
        "dog_teeth":      make_mat("Mat_Dog_Teeth",              "#FAF6EE", roughness=0.35),
        "dog_collar":     make_mat("Mat_Dog_CollarRed",          "#D63031", roughness=0.45),
        "dog_tag":        make_mat("Mat_Dog_TagGold",            "#F4C430", roughness=0.25, metallic=0.82),
        "dog_pad":        make_mat("Mat_Dog_PawPad",             "#4A352C", roughness=0.72),

        # 5 Interactive Props
        "prop_lid":       make_mat("Mat_Prop_TupperwareCyan",    "#22B8CF", roughness=0.32),
        "prop_lid_rim":   make_mat("Mat_Prop_TupperwareBlue",    "#1098AD", roughness=0.35),
        "prop_bone":      make_mat("Mat_Prop_RubberBoneRed",     "#F04E4E", roughness=0.52),
        "prop_bone_acc":  make_mat("Mat_Prop_RubberBoneDark",    "#C93636", roughness=0.55),
        "prop_kibble":    make_mat("Mat_Prop_KibbleBrown",       "#7A4924", roughness=0.78),
        "prop_ketchup":   make_mat("Mat_Prop_KetchupRed",        "#D92626", roughness=0.30),
        "prop_label":     make_mat("Mat_Prop_KetchupLabel",      "#FAF2DC", roughness=0.55),
        "prop_cap":       make_mat("Mat_Prop_KetchupCapYellow",  "#F4C430", roughness=0.38),
        "prop_cup_red":   make_mat("Mat_Prop_PlasticCupRed",     "#E63946", roughness=0.34),
        "prop_cup_white": make_mat("Mat_Prop_PlasticCupWhite",   "#F8F9FA", roughness=0.38),
    }


def reset_scene():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.context.scene.unit_settings.system = 'METRIC'
    bpy.context.scene.unit_settings.scale_length = 1.0


def make_col(name, parent=None):
    col = bpy.data.collections.new(name)
    if parent is None:
        bpy.context.scene.collection.children.link(col)
    else:
        parent.children.link(col)
    return col


def set_auto_smooth(obj):
    mesh = obj.data
    if hasattr(mesh, "polygons"):
        mesh.polygons.foreach_set("use_smooth", [True] * len(mesh.polygons))
    if hasattr(mesh, "use_auto_smooth"):
        mesh.use_auto_smooth = True
        mesh.auto_smooth_angle = math.radians(42.0)


def fix_normals_and_bevel(obj, bevel_width=0.025, segments=2):
    bm = bmesh.new()
    bm.from_mesh(obj.data)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    if bevel_width > 0.0 and len(bm.edges) > 0:
        bmesh.ops.bevel(
            bm,
            geom=list(bm.edges),
            offset=bevel_width,
            segments=segments,
            profile=0.5,
            affect='EDGES',
            clamp_overlap=True,
        )
        bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    bm.to_mesh(obj.data)
    bm.free()
    obj.data.update()
    set_auto_smooth(obj)


def add_box(col, name, size, loc=(0, 0, 0), rot=(0, 0, 0), mat=None, bevel=0.03, segs=2):
    bm = bmesh.new()
    bmesh.ops.create_cube(bm, size=1.0)
    bmesh.ops.scale(bm, vec=Vector(size), verts=bm.verts)
    mesh = bpy.data.meshes.new(name)
    bm.to_mesh(mesh)
    bm.free()
    obj = bpy.data.objects.new(name, mesh)
    obj.location = Vector(loc)
    obj.rotation_euler = Euler(rot, 'XYZ')
    if mat:
        obj.data.materials.append(mat)
    col.objects.link(obj)
    fix_normals_and_bevel(obj, bevel_width=bevel, segments=segs)
    return obj


def add_cyl(col, name, radius, depth, segs=24, loc=(0, 0, 0), rot=(0, 0, 0), mat=None, bevel=0.02, bsegs=2, r2=None):
    bm = bmesh.new()
    rad2 = radius if r2 is None else r2
    bmesh.ops.create_cone(
        bm,
        cap_ends=True,
        cap_tris=False,
        segments=segs,
        radius1=radius,
        radius2=rad2,
        depth=depth,
    )
    mesh = bpy.data.meshes.new(name)
    bm.to_mesh(mesh)
    bm.free()
    obj = bpy.data.objects.new(name, mesh)
    obj.location = Vector(loc)
    obj.rotation_euler = Euler(rot, 'XYZ')
    if mat:
        obj.data.materials.append(mat)
    col.objects.link(obj)
    fix_normals_and_bevel(obj, bevel_width=bevel, segments=bsegs)
    return obj


def add_sphere(col, name, radius, loc=(0, 0, 0), scale=(1, 1, 1), rot=(0, 0, 0), u_segs=20, v_segs=14, mat=None):
    bm = bmesh.new()
    bmesh.ops.create_uvsphere(bm, u_segments=u_segs, v_segments=v_segs, radius=radius)
    bmesh.ops.scale(bm, vec=Vector(scale), verts=bm.verts)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    mesh = bpy.data.meshes.new(name)
    bm.to_mesh(mesh)
    bm.free()
    obj = bpy.data.objects.new(name, mesh)
    obj.location = Vector(loc)
    obj.rotation_euler = Euler(rot, 'XYZ')
    if mat:
        obj.data.materials.append(mat)
    col.objects.link(obj)
    set_auto_smooth(obj)
    return obj


def add_empty(col, name, loc=(0, 0, 0), rot=(0, 0, 0), parent=None, size=0.45):
    emp = bpy.data.objects.new(name, None)
    emp.empty_display_type = 'ARROWS'
    emp.empty_display_size = size
    emp.location = Vector(loc)
    emp.rotation_euler = Euler(rot, 'XYZ')
    col.objects.link(emp)
    if parent is not None:
        emp.parent = parent
    return emp


def join_objects(objs, final_name, pivot_world=(0.0, 0.0, 0.0)):
    """Joins mesh objects into one clean mesh with Scale=(1,1,1), Rot=(0,0,0), origin at pivot_world."""
    valid = [o for o in objs if o is not None and o.type == 'MESH']
    if not valid:
        return None
    bpy.ops.object.select_all(action='DESELECT')
    for o in valid:
        o.select_set(True)
    bpy.context.view_layer.objects.active = valid[0]
    bpy.ops.object.join()
    merged = bpy.context.view_layer.objects.active
    merged.name = final_name

    # Apply transforms so all vertices are in world space
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)

    # Shift vertices so origin sits cleanly at pivot_world
    px, py, pz = pivot_world
    if abs(px) > 1e-6 or abs(py) > 1e-6 or abs(pz) > 1e-6:
        for v in merged.data.vertices:
            v.co.x -= px
            v.co.y -= py
            v.co.z -= pz
        merged.location = Vector(pivot_world)
        merged.data.update()

    # Ensure outward consistent normals
    bm = bmesh.new()
    bm.from_mesh(merged.data)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    bm.to_mesh(merged.data)
    bm.free()
    merged.data.update()
    set_auto_smooth(merged)
    return merged


def export_collection_fbx(objs_to_export, filepath):
    bpy.ops.object.select_all(action='DESELECT')
    for o in objs_to_export:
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
    print(f"[BackyardNightmare] Exported FBX -> {filepath}")


# ==============================================================================
# 1. PICNIC TABLE ARENA, DOG BOWL, PICNIC BASKET, TABLECLOTH & BACKYARD
# ==============================================================================

def build_picnic_table(arena_col, decals_col, mats):
    """
    Giant Spacious Picnic Table Arena (for 8 Active Ragdoll players):
      - Tabletop: 24.0m (X) x 12.0m (Y), top surface at Z = 3.0m
      - 2 Lateral Benches ("Second Chance"): 23.0m (X) x 2.4m (Y), top at Z = 1.9m,
        gap 0.6m from tabletop edge (+/-6.0m -> bench inner edge +/-6.6m -> bench center +/-7.8m)
      - Center Gingham Tablecloth: 14.0m (X) x 12.06m (Y) at Z = 3.005m (zero Z-fighting)
    """
    top_parts = []
    # 8 chunky longitudinal wood planks across Y = [-6.0 .. +6.0]
    n_planks = 8
    plank_w = 12.0 / n_planks  # 1.50m each
    plank_h = 0.26
    for i in range(n_planks):
        yc = -6.0 + (i + 0.5) * plank_w
        m = mats["wood_plank"] if i % 2 == 0 else mats["wood_plank_alt"]
        top_parts.append(add_box(
            arena_col, f"TopPlank_{i}",
            size=(24.0, plank_w - 0.035, plank_h),
            loc=(0.0, yc, 3.0 - plank_h * 0.5),
            mat=m, bevel=0.035, segs=2
        ))

    # Underneath longitudinal aprons + cross cleats
    for xc in (-8.2, 0.0, 8.2):
        top_parts.append(add_box(
            arena_col, f"UnderCleat_{xc}",
            size=(0.45, 11.4, 0.30),
            loc=(xc, 0.0, 2.74 - 0.15),
            mat=mats["wood_frame"], bevel=0.03
        ))
    top_parts.append(add_box(
        arena_col, "CenterSpine",
        size=(21.6, 0.42, 0.34),
        loc=(0.0, 0.0, 2.48),
        mat=mats["wood_frame"], bevel=0.03
    ))

    # 3 Heavy A-Frame leg assemblies + diagonal braces + big metal carriage bolts
    for idx, xc in enumerate((-8.2, 0.0, 8.2)):
        for side in (-1, 1):
            p_top = Vector((xc, side * 3.4, 2.68))
            p_bot = Vector((xc, side * 6.8, 0.0))
            mid = (p_top + p_bot) * 0.5
            vec = p_top - p_bot
            length = vec.length
            angle_x = math.atan2(vec.y, vec.z)
            top_parts.append(add_box(
                arena_col, f"Leg_{idx}_{side}",
                size=(0.42, 0.48, length + 0.18),
                loc=(mid.x, mid.y, mid.z),
                rot=(-angle_x, 0.0, 0.0),
                mat=mats["wood_frame"], bevel=0.04
            ))
            top_parts.append(add_cyl(
                arena_col, f"BoltTop_{idx}_{side}",
                radius=0.09, depth=0.52, segs=12,
                loc=(xc, side * 3.7, 2.42),
                rot=(0.0, math.pi * 0.5, 0.0),
                mat=mats["bolt_metal"], bevel=0.015
            ))
            top_parts.append(add_cyl(
                arena_col, f"BoltBench_{idx}_{side}",
                radius=0.09, depth=0.52, segs=12,
                loc=(xc, side * 5.8, 1.56),
                rot=(0.0, math.pi * 0.5, 0.0),
                mat=mats["bolt_metal"], bevel=0.015
            ))

        # Horizontal bench crossbeam spanning South bench outer edge to North bench outer edge at Z = 1.56m
        top_parts.append(add_box(
            arena_col, f"BenchBeam_{idx}",
            size=(0.40, 17.6, 0.34),
            loc=(xc, 0.0, 1.56),
            mat=mats["wood_frame"], bevel=0.035
        ))

    # Diagonal X-braces from center spine down to bench beams
    for side in (-1, 1):
        top_parts.append(add_box(
            arena_col, f"DiagBrace_{side}",
            size=(0.28, 0.28, 4.2),
            loc=(side * 4.0, 0.0, 2.02),
            rot=(0.0, side * math.radians(64.0), 0.0),
            mat=mats["wood_frame"], bevel=0.025
        ))

    table_obj = join_objects(top_parts, "PicnicTable_Main", pivot_world=(0.0, 0.0, 0.0))

    # 2 Lateral Benches ("Segunda Oportunidade"): 23.0m x 2.4m, top at Z = 1.90m, Y = +/-7.80m
    # (Gap from tabletop edge +/-6.0m to bench inner edge +/-6.6m = 0.60m!)
    benches = []
    for side, bname in ((1, "PicnicTable_Bench_North"), (-1, "PicnicTable_Bench_South")):
        b_parts = []
        yc = side * 7.80
        # 2 wide planks per bench (1.18m each -> total 2.40m)
        for p_i, dy in enumerate((-0.61, 0.61)):
            m = mats["wood_plank"] if p_i == 0 else mats["wood_plank_alt"]
            b_parts.append(add_box(
                arena_col, f"{bname}_Plank_{p_i}",
                size=(23.0, 1.16, 0.22),
                loc=(0.0, yc + dy, 1.90 - 0.11),
                mat=m, bevel=0.03
            ))
        benches.append(join_objects(b_parts, bname, pivot_world=(0.0, yc, 1.90)))

    # Center Red-and-White Gingham Tablecloth (~14m x 9m..12.06m drape at Z = 3.005m, zero Z-fighting!)
    bm = bmesh.new()
    uv_layer = bm.loops.layers.uv.new("UVMap")
    cloth_w = 14.0   # X: -7.0 .. +7.0
    cloth_d = 12.06  # Y: -6.03 .. +6.03 (clean 3cm overhang past 12m tabletop)
    drop_h = 0.46    # cute scalloped flap draping over front/back edges
    z_top = 3.005

    # Subdivided top sheet + front/back hanging flaps with subtle wave
    nx, ny = 12, 12
    grid_verts = []
    for iy in range(ny + 1):
        row = []
        v_t = iy / ny
        y = -cloth_d * 0.5 + v_t * cloth_d
        for ix in range(nx + 1):
            u_t = ix / nx
            x = -cloth_w * 0.5 + u_t * cloth_w
            v = bm.verts.new((x, y, z_top))
            row.append((v, u_t, v_t))
        grid_verts.append(row)

    for iy in range(ny):
        for ix in range(nx):
            v00, u00, w00 = grid_verts[iy][ix]
            v10, u10, w10 = grid_verts[iy][ix + 1]
            v11, u11, w11 = grid_verts[iy + 1][ix + 1]
            v01, u01, w01 = grid_verts[iy + 1][ix]
            f = bm.faces.new((v00, v10, v11, v01))
            for loop, (uu, vv) in zip(f.loops, ((u00, w00), (u10, w10), (u11, w11), (u01, w01))):
                loop[uv_layer].uv = (uu, vv)

    # Front & Back draped flaps with gentle scalloped wave
    for side in (-1, 1):
        y_edge = side * cloth_d * 0.5
        edge_row = grid_verts[0] if side == -1 else grid_verts[ny]
        bot_row = []
        for ix in range(nx + 1):
            u_t = ix / nx
            x = -cloth_w * 0.5 + u_t * cloth_w
            wave = math.sin(u_t * math.pi * 6.0) * 0.04
            v_bot = bm.verts.new((x, y_edge + side * (0.04 + abs(wave)), z_top - drop_h + wave))
            bot_row.append((v_bot, u_t, 1.08 if side == 1 else -0.08))
        for ix in range(nx):
            vt0, u0, w0 = edge_row[ix]
            vt1, u1, w1 = edge_row[ix + 1]
            vb1, _, wb1 = bot_row[ix + 1]
            vb0, _, wb0 = bot_row[ix]
            verts_f = (vt0, vb0, vb1, vt1) if side == -1 else (vt0, vt1, vb1, vb0)
            uvs_f = ((u0, w0), (u0, wb0), (u1, wb1), (u1, w1)) if side == -1 else ((u0, w0), (u1, w1), (u1, wb1), (u0, wb0))
            f = bm.faces.new(verts_f)
            for loop, uv_co in zip(f.loops, uvs_f):
                loop[uv_layer].uv = uv_co

    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    cloth_mesh = bpy.data.meshes.new("PicnicTable_Tablecloth")
    bm.to_mesh(cloth_mesh)
    bm.free()
    cloth_obj = bpy.data.objects.new("PicnicTable_Tablecloth", cloth_mesh)
    cloth_obj.data.materials.append(mats["tablecloth"])
    decals_col.objects.link(cloth_obj)
    set_auto_smooth(cloth_obj)

    return table_obj, benches, cloth_obj


def build_dog_bowl(arena_col, decals_col, mats, center=(-9.65, 0.0, 3.0)):
    """
    Giant metallic/red-enamel Dog Bowl on the left end of the picnic table:
      - Height ~1.2m (low cover wall), outer base radius ~1.65m, rim radius ~1.35m
      - Hollow interior with rolled steel lip + paw badge
      - Separate Bowl_Water_Surface disc in Track_VisualDecals (trigger in Unity)
    """
    cx, cy, cz = center
    bm = bmesh.new()
    segs = 32
    # Cross-section profile (r, z_rel) of hollow tapered bowl with rolled lip
    profile = [
        (0.01, 0.00),
        (1.65, 0.00),  # outer rubber base
        (1.68, 0.08),
        (1.58, 0.20),
        (1.38, 1.12),  # tapered outer wall
        (1.42, 1.18),  # rolled top rim outer
        (1.34, 1.22),  # rim top
        (1.24, 1.18),  # rim inner
        (1.20, 1.08),
        (1.16, 0.16),  # inner floor edge
        (0.01, 0.16),  # inner center
    ]
    rings = []
    for r, zr in profile:
        ring = []
        for s in range(segs):
            ang = (s / segs) * math.tau
            v = bm.verts.new((cx + math.cos(ang) * r, cy + math.sin(ang) * r, cz + zr))
            ring.append(v)
        rings.append(ring)

    # Material slots: 0 = red enamel outer, 1 = brushed steel inner/rim
    for p in range(len(rings) - 1):
        mat_idx = 0 if p in (1, 2, 3) else 1
        for s in range(segs):
            sn = (s + 1) % segs
            f = bm.faces.new((rings[p][s], rings[p][sn], rings[p + 1][sn], rings[p + 1][s]))
            f.material_index = mat_idx

    bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=0.002)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    mesh = bpy.data.meshes.new("Prop_DogBowl")
    bm.to_mesh(mesh)
    bm.free()

    bowl_obj = bpy.data.objects.new("Prop_DogBowl", mesh)
    bowl_obj.data.materials.append(mats["bowl_outer"])
    bowl_obj.data.materials.append(mats["bowl_steel"])
    arena_col.objects.link(bowl_obj)

    # Cute cream bone emblem on the front (+X facing arena center) of the bowl
    badge_parts = [bowl_obj]
    bx = cx + 1.50
    badge_parts.append(add_box(arena_col, "BowlBadge_Bar", size=(0.12, 0.52, 0.16), loc=(bx, cy, cz + 0.58), rot=(0.0, math.radians(-10.0), 0.0), mat=mats["bowl_badge"], bevel=0.03))
    for sy in (-0.26, 0.26):
        for sz in (-0.08, 0.08):
            badge_parts.append(add_sphere(arena_col, f"BowlBadge_K_{sy}_{sz}", radius=0.10, loc=(bx, cy + sy, cz + 0.58 + sz), mat=mats["bowl_badge"]))

    bowl_final = join_objects(badge_parts, "Prop_DogBowl", pivot_world=(cx, cy, cz))

    # Separate translucent water surface inside the bowl (NO solid collider -> trigger in Unity!)
    water_obj = add_cyl(
        decals_col, "Bowl_Water_Surface",
        radius=1.20, depth=0.04, segs=32,
        loc=(cx, cy, cz + 0.94),
        mat=mats["water"], bevel=0.01
    )
    return bowl_final, water_obj


def build_picnic_basket(arena_col, mats, center=(9.65, 0.25, 3.0)):
    """
    Giant stylized wicker Picnic Basket on the right end of the table:
      - Base ~2.6m (Y) x 2.1m (X) x 1.50m (Z)
      - Half-open lid angled ~45° propped open toward the arena center (+X hinge, opening faces -X!)
      - Overhead cover against the Dog Paw while forming a risky corner alcove.
    """
    cx, cy, cz = center
    parts = []

    # Tapered wicker body (slightly wider at top)
    bm = bmesh.new()
    w_bot_x, w_bot_y = 0.92, 1.22
    w_top_x, w_top_y = 1.08, 1.38
    h = 1.48
    v_b = [
        bm.verts.new((cx - w_bot_x, cy - w_bot_y, cz)),
        bm.verts.new((cx + w_bot_x, cy - w_bot_y, cz)),
        bm.verts.new((cx + w_bot_x, cy + w_bot_y, cz)),
        bm.verts.new((cx - w_bot_x, cy + w_bot_y, cz)),
    ]
    v_t = [
        bm.verts.new((cx - w_top_x, cy - w_top_y, cz + h)),
        bm.verts.new((cx + w_top_x, cy - w_top_y, cz + h)),
        bm.verts.new((cx + w_top_x, cy + w_top_y, cz + h)),
        bm.verts.new((cx - w_top_x, cy + w_top_y, cz + h)),
    ]
    bm.faces.new((v_b[3], v_b[2], v_b[1], v_b[0]))
    bm.faces.new((v_t[0], v_t[1], v_t[2], v_t[3]))
    for i in range(4):
        ni = (i + 1) % 4
        bm.faces.new((v_b[i], v_b[ni], v_t[ni], v_t[i]))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    mesh = bpy.data.meshes.new("BasketBody_Raw")
    bm.to_mesh(mesh)
    bm.free()
    body = bpy.data.objects.new("BasketBody_Raw", mesh)
    body.data.materials.append(mats["wicker_main"])
    arena_col.objects.link(body)
    fix_normals_and_bevel(body, bevel_width=0.07, segments=2)
    parts.append(body)

    # Chunky horizontal wicker weave ribs
    for zi in range(5):
        frac = (zi + 0.5) / 5.0
        rz = cz + 0.18 + frac * (h - 0.30)
        rx = (w_bot_x + (w_top_x - w_bot_x) * frac) * 2.0 + 0.08
        ry = (w_bot_y + (w_top_y - w_bot_y) * frac) * 2.0 + 0.08
        parts.append(add_box(arena_col, f"WickerRib_{zi}", size=(rx, ry, 0.11), loc=(cx, cy, rz), mat=mats["wicker_band"], bevel=0.035))

    # Rim collar & cream cloth liner peeking out at top
    parts.append(add_box(arena_col, "BasketRim", size=(w_top_x * 2.0 + 0.18, w_top_y * 2.0 + 0.18, 0.16), loc=(cx, cy, cz + h + 0.02), mat=mats["wicker_band"], bevel=0.04))
    parts.append(add_box(arena_col, "BasketLiner", size=(w_top_x * 2.0 + 0.04, w_top_y * 2.0 + 0.04, 0.10), loc=(cx, cy, cz + h + 0.08), mat=mats["basket_liner"], bevel=0.03))

    # Leather straps + brass buckles on front (-X) face
    for sy in (-0.65, 0.65):
        parts.append(add_box(arena_col, f"Strap_{sy}", size=(0.10, 0.18, 0.65), loc=(cx - w_top_x - 0.02, cy + sy, cz + h - 0.28), mat=mats["basket_leather"], bevel=0.02))
        parts.append(add_box(arena_col, f"Buckle_{sy}", size=(0.14, 0.24, 0.20), loc=(cx - w_top_x - 0.04, cy + sy, cz + h - 0.36), mat=mats["basket_buckle"], bevel=0.02))

    # Smooth continuous arched wicker carrying handle folded cleanly to the +X outer side (never clips the open lid!)
    bm_h = bmesh.new()
    h_rings = []
    h_steps = 20
    tube_segs = 10
    tube_r = 0.085
    for i in range(h_steps + 1):
        t = i / h_steps
        ang = t * math.pi
        center_pt = Vector((
            cx + w_top_x + 0.14 + math.sin(ang) * 0.42,
            cy + math.cos(ang) * (w_top_y + 0.06),
            cz + h - 0.10 + math.sin(ang) * 0.35
        ))
        tangent = Vector((
            math.cos(ang) * 0.42,
            -math.sin(ang) * (w_top_y + 0.06),
            math.cos(ang) * 0.35
        )).normalized()
        up_ref = Vector((0, 0, 1)) if abs(tangent.z) < 0.9 else Vector((1, 0, 0))
        n1 = tangent.cross(up_ref).normalized()
        n2 = tangent.cross(n1).normalized()
        ring = []
        for s in range(tube_segs):
            sa = (s / tube_segs) * math.tau
            p = center_pt + (n1 * math.cos(sa) + n2 * math.sin(sa)) * tube_r
            ring.append(bm_h.verts.new(p))
        h_rings.append(ring)
    for i in range(h_steps):
        for s in range(tube_segs):
            sn = (s + 1) % tube_segs
            bm_h.faces.new((h_rings[i][s], h_rings[i][sn], h_rings[i + 1][sn], h_rings[i + 1][s]))
    bmesh.ops.recalc_face_normals(bm_h, faces=bm_h.faces)
    h_mesh = bpy.data.meshes.new("BasketHandle_Smooth")
    bm_h.to_mesh(h_mesh)
    bm_h.free()
    h_obj = bpy.data.objects.new("BasketHandle_Smooth", h_mesh)
    h_obj.data.materials.append(mats["wicker_band"])
    arena_col.objects.link(h_obj)
    set_auto_smooth(h_obj)
    parts.append(h_obj)

    # Half-open Lid hinged at the outer +X rim, tilted ~45° upward so it forms an inviting shelter roof!
    hinge = Vector((cx + w_top_x + 0.02, cy, cz + h + 0.12))
    lid_w_x = w_top_x * 2.0 + 0.24
    lid_w_y = w_top_y * 2.0 + 0.24
    tilt = math.radians(44.0)  # opens up toward -X (center of table)
    # Lid center offset from hinge along (-cos(tilt), 0, +sin(tilt))
    lid_center = hinge + Vector((-math.cos(tilt) * (lid_w_x * 0.5), 0.0, math.sin(tilt) * (lid_w_x * 0.5)))
    parts.append(add_box(
        arena_col, "BasketLid",
        size=(lid_w_x, lid_w_y, 0.18),
        loc=lid_center,
        rot=(0.0, tilt, 0.0),
        mat=mats["wicker_main"], bevel=0.05
    ))
    parts.append(add_box(
        arena_col, "BasketLidTrim",
        size=(lid_w_x + 0.08, lid_w_y + 0.08, 0.08),
        loc=lid_center + Vector((0.0, 0.0, 0.05)),
        rot=(0.0, tilt, 0.0),
        mat=mats["wicker_band"], bevel=0.03
    ))

    return join_objects(parts, "Prop_PicnicBasket", pivot_world=(cx, cy, cz))


def build_backyard_backdrop(backdrop_col, mats):
    """
    Lush cartoon backyard backdrop (ZERO solid colliders in Unity, except mud kill-zone trigger):
      - Warm green grass lawn (68m x 68m)
      - Giant glossy mud puddle directly under the picnic table (Backyard_MudPuddle)
      - Giant wooden picket fence perimeter
      - Giant cozy cartoon Doghouse in the background
      - Coiled green garden hose + brass nozzle
      - Chunky grass tufts, bushes & flowers
    """
    rng = random.Random(42)

    # 1. Stylized grass lawn ground (expanded for 24x12m picnic table)
    add_box(backdrop_col, "Backyard_GrassGround", size=(108.0, 108.0, 0.4), loc=(0.0, 0.0, -0.2), mat=mats["grass"], bevel=0.0)

    # 2. Giant Organic Mud Puddle directly underneath the 24x12m picnic table
    bm = bmesh.new()
    segs = 48
    center_v = bm.verts.new((0.0, 0.0, 0.025))
    inner_ring = []
    outer_ring = []
    for s in range(segs):
        ang = (s / segs) * math.tau
        wobble = 1.0 + 0.10 * math.sin(ang * 3.0) + 0.05 * math.cos(ang * 5.0 + 0.8) + 0.03 * math.sin(ang * 7.0)
        rx_in = 16.5 * wobble
        ry_in = 11.2 * wobble
        rx_out = 18.2 * wobble
        ry_out = 12.5 * wobble
        inner_ring.append(bm.verts.new((math.cos(ang) * rx_in, math.sin(ang) * ry_in, 0.025)))
        outer_ring.append(bm.verts.new((math.cos(ang) * rx_out, math.sin(ang) * ry_out, 0.012)))
    for s in range(segs):
        sn = (s + 1) % segs
        f_in = bm.faces.new((center_v, inner_ring[s], inner_ring[sn]))
        f_in.material_index = 0
        f_rim = bm.faces.new((inner_ring[s], outer_ring[s], outer_ring[sn], inner_ring[sn]))
        f_rim.material_index = 1
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    mud_mesh = bpy.data.meshes.new("Backyard_MudPuddle")
    bm.to_mesh(mud_mesh)
    bm.free()
    mud_obj = bpy.data.objects.new("Backyard_MudPuddle", mud_mesh)
    mud_obj.data.materials.append(mats["mud"])
    mud_obj.data.materials.append(mats["mud_rim"])
    backdrop_col.objects.link(mud_obj)
    set_auto_smooth(mud_obj)

    # 3. Giant Wooden Backyard Fence (pushed comfortably back for 24x12m table)
    fence_parts = []
    fence_h = 9.2
    for fy in (32.0, -28.0):
        for px in range(-38, 39, 2):
            h_var = fence_h + rng.uniform(-0.25, 0.25)
            fence_parts.append(add_box(
                backdrop_col, f"Picket_Y_{fy}_{px}",
                size=(1.75, 0.38, h_var),
                loc=(px, fy, h_var * 0.5),
                mat=mats["wood_fence"], bevel=0.06
            ))
        for rz in (2.4, 6.8):
            fence_parts.append(add_box(
                backdrop_col, f"FenceRail_Y_{fy}_{rz}",
                size=(78.0, 0.48, 0.60),
                loc=(0.0, fy - (0.34 if fy > 0 else -0.34), rz),
                mat=mats["wood_fence_dk"], bevel=0.04
            ))
        for post_x in (-38, -19, 0, 19, 38):
            fence_parts.append(add_box(
                backdrop_col, f"FencePost_Y_{fy}_{post_x}",
                size=(0.95, 0.95, fence_h + 0.8),
                loc=(post_x, fy, (fence_h + 0.8) * 0.5),
                mat=mats["wood_fence_dk"], bevel=0.06
            ))

    for fx in (-38.0, 38.0):
        for py in range(-26, 31, 2):
            h_var = fence_h + rng.uniform(-0.25, 0.25)
            fence_parts.append(add_box(
                backdrop_col, f"Picket_X_{fx}_{py}",
                size=(0.38, 1.75, h_var),
                loc=(fx, py, h_var * 0.5),
                mat=mats["wood_fence"], bevel=0.06
            ))
        for rz in (2.4, 6.8):
            fence_parts.append(add_box(
                backdrop_col, f"FenceRail_X_{fx}_{rz}",
                size=(0.48, 60.0, 0.60),
                loc=(fx - (0.34 if fx > 0 else -0.34), 2.0, rz),
                mat=mats["wood_fence_dk"], bevel=0.04
            ))

    join_objects(fence_parts, "Backyard_Fence", pivot_world=(0.0, 0.0, 0.0))

    # 4. Giant Cozy Cartoon Doghouse in the background (North-West lawn)
    dh_parts = []
    dx, dy = -22.5, 22.5
    dh_rot = math.radians(-28.0)
    dh_parts.append(add_box(backdrop_col, "DH_Base", size=(7.2, 8.2, 0.45), loc=(0, 0, 0.22), mat=mats["wood_frame"], bevel=0.06))
    dh_parts.append(add_box(backdrop_col, "DH_Walls", size=(6.4, 7.2, 5.2), loc=(0, 0, 2.8), mat=mats["doghouse_wall"], bevel=0.08))
    # Dark arched doorway on front (-Y)
    dh_parts.append(add_box(backdrop_col, "DH_DoorBox", size=(2.6, 0.35, 3.0), loc=(0, -3.55, 1.75), mat=mats["doghouse_dark"], bevel=0.04))
    dh_parts.append(add_cyl(backdrop_col, "DH_DoorArch", radius=1.30, depth=0.36, segs=20, loc=(0, -3.55, 3.25), rot=(math.pi * 0.5, 0, 0), mat=mats["doghouse_dark"], bevel=0.03))
    # Pitched red roof slabs
    dh_parts.append(add_box(backdrop_col, "DH_RoofL", size=(5.2, 8.6, 0.48), loc=(-1.95, 0, 6.75), rot=(0, math.radians(-38.0), 0), mat=mats["doghouse_roof"], bevel=0.08))
    dh_parts.append(add_box(backdrop_col, "DH_RoofR", size=(5.2, 8.6, 0.48), loc=(1.95, 0, 6.75), rot=(0, math.radians(38.0), 0), mat=mats["doghouse_roof"], bevel=0.08))
    dh_parts.append(add_box(backdrop_col, "DH_Ridge", size=(0.70, 8.7, 0.55), loc=(0, 0, 8.35), mat=mats["doghouse_roof"], bevel=0.08))
    # Cute bone nameplate above doorway
    dh_parts.append(add_box(backdrop_col, "DH_Sign", size=(2.2, 0.22, 0.55), loc=(0, -3.65, 5.15), mat=mats["bowl_badge"], bevel=0.05))
    dh_obj = join_objects(dh_parts, "Backyard_Doghouse", pivot_world=(0.0, 0.0, 0.0))
    dh_obj.location = Vector((dx, dy, 0.0))
    dh_obj.rotation_euler = Euler((0.0, 0.0, dh_rot), 'XYZ')
    bpy.ops.object.select_all(action='DESELECT')
    dh_obj.select_set(True)
    bpy.context.view_layer.objects.active = dh_obj
    bpy.ops.object.transform_apply(location=False, rotation=True, scale=True)

    # 5. Coiled Green Garden Hose + Brass Nozzle (East-South lawn)
    hose_parts = []
    hx, hy = 23.0, -16.5
    coil_segs = 36
    for layer in range(3):
        r_coil = 2.2 + layer * 0.44
        z_coil = 0.22 + (layer % 2) * 0.16
        for s in range(coil_segs):
            ang = (s / coil_segs) * math.tau
            px = hx + math.cos(ang) * r_coil
            py = hy + math.sin(ang) * r_coil
            hose_parts.append(add_sphere(backdrop_col, f"Hose_{layer}_{s}", radius=0.22, loc=(px, py, z_coil), scale=(1.15, 1.15, 0.95), mat=mats["hose_green"]))
    hose_parts.append(add_cyl(backdrop_col, "HoseNozzle", radius=0.20, depth=0.95, segs=14, loc=(hx - 2.6, hy + 2.0, 0.28), rot=(math.radians(82.0), 0.0, math.radians(40.0)), mat=mats["basket_buckle"], bevel=0.03, r2=0.12))
    join_objects(hose_parts, "Backyard_GardenHose", pivot_world=(hx, hy, 0.0))

    # 6. Chunky Cartoon Bushes, Grass Tufts & Flowers pushed back around the expanded yard
    foliage_parts = []
    bush_spots = [
        (-31, 24, 3.0), (-33, 8, 2.7), (-32, -12, 3.0), (-26, -23, 2.8),
        (29, 25, 3.2), (33, 12, 2.8), (32, -8, 2.7), (29, -22, 3.0),
        (10, 28, 2.8), (-10, 28, 2.6), (20, 27, 3.0),
    ]
    for bi, (bx, by, br) in enumerate(bush_spots):
        for sub in range(4):
            ox = rng.uniform(-br * 0.55, br * 0.55)
            oy = rng.uniform(-br * 0.55, br * 0.55)
            oz = br * 0.52 + rng.uniform(-0.2, 0.35)
            m = mats["grass_bright"] if sub % 2 == 0 else mats["grass_tuft"]
            foliage_parts.append(add_sphere(backdrop_col, f"Bush_{bi}_{sub}", radius=br * rng.uniform(0.55, 0.85), loc=(bx + ox, by + oy, oz), scale=(1.1, 1.1, 0.88), mat=m))

    for ti in range(46):
        ang = rng.uniform(0, math.tau)
        dist = rng.uniform(19.0, 33.0)
        gx = math.cos(ang) * dist
        gy = math.sin(ang) * dist * 0.80
        if abs(gx) > 35.5 or gy > 29.5 or gy < -25.5:
            continue
        for blade in range(3):
            ba = blade * (math.tau / 3.0) + rng.uniform(-0.3, 0.3)
            h_b = rng.uniform(0.85, 1.55)
            foliage_parts.append(add_cyl(
                backdrop_col, f"Tuft_{ti}_{blade}",
                radius=0.17, r2=0.03, depth=h_b, segs=6,
                loc=(gx + math.cos(ba) * 0.18, gy + math.sin(ba) * 0.18, h_b * 0.46),
                rot=(math.sin(ba) * 0.28, -math.cos(ba) * 0.28, 0.0),
                mat=mats["grass_tuft"], bevel=0.01
            ))

    flower_mats = [mats["flower_pink"], mats["flower_white"], mats["flower_yellow"]]
    for fi in range(22):
        ang = rng.uniform(0, math.tau)
        dist = rng.uniform(19.5, 31.5)
        fx = math.cos(ang) * dist
        fy = math.sin(ang) * dist * 0.78
        if abs(fx) > 35.0 or fy > 28.5 or fy < -25.0:
            continue
        fmat = flower_mats[fi % len(flower_mats)]
        foliage_parts.append(add_cyl(backdrop_col, f"FStem_{fi}", radius=0.06, depth=0.65, segs=8, loc=(fx, fy, 0.32), mat=mats["grass_tuft"], bevel=0.0))
        foliage_parts.append(add_sphere(backdrop_col, f"FCenter_{fi}", radius=0.18, loc=(fx, fy, 0.72), scale=(1.0, 1.0, 0.55), mat=mats["flower_yellow"]))
        for p in range(5):
            pa = (p / 5.0) * math.tau
            foliage_parts.append(add_sphere(backdrop_col, f"FPetal_{fi}_{p}", radius=0.16, loc=(fx + math.cos(pa) * 0.24, fy + math.sin(pa) * 0.24, 0.70), scale=(1.1, 1.1, 0.45), mat=fmat))

    join_objects(foliage_parts, "Backyard_FoliageAndFlowers", pivot_world=(0.0, 0.0, 0.0))


# ==============================================================================
# 2. ARTICULATED GIANT DOG HEAD & DOG PAW (SEPARATE FBX ASSETS)
# ==============================================================================

def build_dog_head_asset(col, mats):
    """
    Giant expressive cartoon Dog Upper Body + Head (~4.5m head width, grounded down to Z = 0!),
    facing -Y in Blender (+Z in Unity):
      DogHead_Root (Empty at 0, 0, 0 — sits cleanly on backyard grass Z = 0 behind table!)
        ├── Dog_Torso (broad golden shoulders, fluffy cream chest, grounded front legs, thick neck + red collar + gold tag)
        └── Dog_Head_Pivot (Empty at neck top (0, -0.35, 4.45) for pitching/extending head over the tabletop!)
              ├── Dog_Head (skull, cheeks, muzzle, glossy nose, floppy ears, high cute eyebrows, upper teeth)
              ├── Dog_Eye_L (well-centered pupil looking forward & slightly down at table, never hidden under brows!)
              ├── Dog_Eye_R
              ├── Dog_Jaw_Pivot -> Dog_Jaw (lower chin, lower teeth, pink panting tongue)
              └── Anchor_DogMouth (Empty inside mouth cavity for grabbing players)
    """
    root = add_empty(col, "DogHead_Root", loc=(0, 0, 0), size=1.0)

    # ------------------------------------------------------------------
    # 1. GROUNDED CARTOON TORSO, CHEST, SHOULDERS & FRONT LEGS (Z = 0 .. 4.5m)
    # ------------------------------------------------------------------
    torso_parts = [
        # Main broad seated ribcage/barrel torso grounded firmly to Z = 0
        add_sphere(col, "DT_ChestCore", radius=2.65, loc=(0.0, 1.35, 2.25), scale=(1.12, 1.05, 1.02), u_segs=26, v_segs=20, mat=mats["dog_fur"]),
        # Lower haunch/belly base resting directly on the grass (Z = 0)
        add_cyl(col, "DT_LowerBase", radius=2.75, r2=2.55, depth=2.10, segs=26, loc=(0.0, 1.45, 1.05), mat=mats["dog_fur"], bevel=0.14),
        # Fluffy warm cream chest fur bib facing the table (-Y)
        add_sphere(col, "DT_CreamChest", radius=2.05, loc=(0.0, -0.18, 2.45), scale=(0.98, 0.72, 1.08), u_segs=24, v_segs=18, mat=mats["dog_fur_light"]),
        # Thick sturdy furry neck rising from chest to head pivot (Z = 3.2..4.6m)
        add_cyl(col, "DT_Neck", radius=1.78, r2=1.54, depth=1.65, segs=24, loc=(0.0, 0.20, 3.85), rot=(math.radians(16.0), 0, 0), mat=mats["dog_fur"], bevel=0.08),
        # Bold Red Leather Collar wrapped cleanly around the neck + Gold Bone Tag!
        add_cyl(col, "DT_Collar", radius=1.84, r2=1.78, depth=0.56, segs=28, loc=(0.0, 0.14, 3.72), rot=(math.radians(16.0), 0, 0), mat=mats["dog_collar"], bevel=0.09),
        add_cyl(col, "DT_Tag", radius=0.46, depth=0.14, segs=20, loc=(0.0, -1.55, 3.12), rot=(math.radians(80.0), 0, 0), mat=mats["dog_tag"], bevel=0.03),
    ]
    # Broad rounded shoulders & chunky front legs planted down to Z = 0 on both sides
    for sx in (-1, 1):
        torso_parts.append(add_sphere(col, f"DT_Shoulder_{sx}", radius=1.42, loc=(sx * 2.25, 0.45, 2.75), scale=(0.92, 1.02, 1.05), mat=mats["dog_fur"]))
        torso_parts.append(add_cyl(col, f"DT_FrontLeg_{sx}", radius=0.92, r2=1.08, depth=2.75, segs=20, loc=(sx * 2.35, -0.05, 1.38), rot=(math.radians(-6.0), 0, 0), mat=mats["dog_fur"], bevel=0.08))
        # Cute front paws resting on the grass (Z = 0)
        torso_parts.append(add_sphere(col, f"DT_RestPaw_{sx}", radius=0.96, loc=(sx * 2.35, -0.75, 0.42), scale=(0.96, 1.18, 0.48), mat=mats["dog_fur_light"]))

    torso_obj = join_objects(torso_parts, "Dog_Torso", pivot_world=(0.0, 0.0, 0.0))
    torso_obj.parent = root

    # ------------------------------------------------------------------
    # 2. ARTICULATED HEAD PIVOT AT NECK TOP (Z = 4.65m -> clears Z = 3.0m tabletop!)
    # ------------------------------------------------------------------
    head_pivot_pos = (0.0, -0.35, 4.65)
    head_pivot = add_empty(col, "Dog_Head_Pivot", loc=head_pivot_pos, parent=root, size=0.8)

    hx, hy, hz = head_pivot_pos
    head_parts = []
    # Main rounded cranium (~3.6m wide)
    head_parts.append(add_sphere(col, "DH_Cranium", radius=1.75, loc=(hx, hy + 0.10, hz + 0.45), scale=(1.08, 0.96, 0.92), u_segs=28, v_segs=20, mat=mats["dog_fur"]))
    # Fluffy cheek puffs
    for sx in (-1, 1):
        head_parts.append(add_sphere(col, f"DH_Cheek_{sx}", radius=1.05, loc=(hx + sx * 1.22, hy - 0.55, hz - 0.18), scale=(0.95, 0.92, 0.80), mat=mats["dog_fur_light"]))

    # Big chunky upper muzzle extending toward -Y
    head_parts.append(add_sphere(col, "DH_UpperMuzzle", radius=1.18, loc=(hx, hy - 1.45, hz - 0.05), scale=(1.12, 1.05, 0.72), u_segs=24, v_segs=18, mat=mats["dog_fur_light"]))
    for sx in (-1, 1):
        head_parts.append(add_sphere(col, f"DH_Jowl_{sx}", radius=0.68, loc=(hx + sx * 0.56, hy - 1.92, hz - 0.28), scale=(1.05, 1.0, 0.75), mat=mats["dog_fur_light"]))

    # Giant glossy black cartoon nose!
    head_parts.append(add_sphere(col, "DH_Nose", radius=0.58, loc=(hx, hy - 2.52, hz + 0.18), scale=(1.28, 0.86, 0.82), u_segs=22, v_segs=16, mat=mats["dog_nose"]))
    for sx in (-1, 1):
        head_parts.append(add_sphere(col, f"DH_Nostril_{sx}", radius=0.14, loc=(hx + sx * 0.28, hy - 2.92, hz + 0.10), mat=mats["dog_eye_pupil"]))

    # Dark roof of upper mouth + 4 chunky cartoon upper teeth
    head_parts.append(add_sphere(col, "DH_UpperMouth", radius=0.90, loc=(hx, hy - 1.42, hz - 0.45), scale=(1.02, 0.95, 0.35), mat=mats["dog_mouth_in"]))
    for sx in (-1, 1):
        head_parts.append(add_cyl(col, f"DH_Canine_{sx}", radius=0.16, r2=0.04, depth=0.38, segs=12, loc=(hx + sx * 0.62, hy - 2.02, hz - 0.58), rot=(math.pi, 0, 0), mat=mats["dog_teeth"], bevel=0.01))
        head_parts.append(add_box(col, f"DH_Incisor_{sx}", size=(0.24, 0.16, 0.20), loc=(hx + sx * 0.22, hy - 2.18, hz - 0.52), mat=mats["dog_teeth"], bevel=0.03))

    # Expressive furry eyebrows lifted comfortably ABOVE the eyes (never hiding the pupils!)
    for sx in (-1, 1):
        head_parts.append(add_sphere(col, f"DH_Brow_{sx}", radius=0.32, loc=(hx + sx * 0.72, hy - 1.32, hz + 1.34), scale=(1.32, 0.55, 0.46), rot=(0.0, sx * math.radians(-10.0), sx * math.radians(12.0)), mat=mats["dog_ear"]))

    # Big floppy velvety brown cartoon ears on left & right (~4.5m span!)
    for sx in (-1, 1):
        head_parts.append(add_sphere(col, f"DH_EarTop_{sx}", radius=0.72, loc=(hx + sx * 1.82, hy + 0.12, hz + 1.05), scale=(0.55, 0.95, 1.15), rot=(0.0, sx * math.radians(-22.0), 0.0), mat=mats["dog_ear"]))
        head_parts.append(add_sphere(col, f"DH_EarFlop_{sx}", radius=0.88, loc=(hx + sx * 2.15, hy + 0.02, hz - 0.25), scale=(0.45, 0.98, 1.55), rot=(math.radians(8.0), sx * math.radians(-12.0), 0.0), mat=mats["dog_ear"]))

    head_obj = join_objects(head_parts, "Dog_Head", pivot_world=head_pivot_pos)
    head_obj.parent = head_pivot
    head_obj.location = Vector((0.0, 0.0, 0.0))

    # Separate Expressive Eyes: well-centered pupils looking forward & slightly down toward the tabletop!
    eye_objs = []
    for sx, ename in ((-1, "Dog_Eye_L"), (1, "Dog_Eye_R")):
        ec = (hx + sx * 0.68, hy - 1.36, hz + 0.76)
        e_parts = [
            add_sphere(col, f"{ename}_Sclera", radius=0.40, loc=ec, u_segs=20, v_segs=16, mat=mats["dog_eye_white"]),
            add_sphere(col, f"{ename}_Pupil", radius=0.22, loc=(ec[0], ec[1] - 0.26, ec[2] - 0.06), scale=(1.0, 0.72, 1.0), u_segs=16, v_segs=12, mat=mats["dog_eye_pupil"]),
            add_sphere(col, f"{ename}_Highlight", radius=0.075, loc=(ec[0] + 0.08, ec[1] - 0.39, ec[2] + 0.06), mat=mats["dog_eye_white"]),
        ]
        eye_obj = join_objects(e_parts, ename, pivot_world=ec)
        eye_obj.parent = head_pivot
        eye_obj.location = Vector((ec[0] - hx, ec[1] - hy, ec[2] - hz))
        eye_objs.append(eye_obj)

    # Articulated Lower Jaw (Dog_Jaw_Pivot under Dog_Head_Pivot at exact jaw hinge!)
    jaw_hinge_world = (hx, hy - 0.42, hz - 0.58)
    jaw_pivot = add_empty(col, "Dog_Jaw_Pivot", loc=(0.0, -0.42, -0.58), parent=head_pivot, size=0.6)

    jaw_parts = [
        add_sphere(col, "DJ_Chin", radius=0.95, loc=(hx, hy - 1.42, hz - 0.92), scale=(1.02, 1.15, 0.48), mat=mats["dog_fur_light"]),
        add_sphere(col, "DJ_MouthFloor", radius=0.82, loc=(hx, hy - 1.45, hz - 0.72), scale=(0.94, 1.02, 0.24), mat=mats["dog_mouth_in"]),
        add_sphere(col, "DJ_TongueBase", radius=0.56, loc=(hx, hy - 1.62, hz - 0.62), scale=(0.96, 1.25, 0.26), mat=mats["dog_tongue"]),
        add_sphere(col, "DJ_TongueTip", radius=0.44, loc=(hx, hy - 2.30, hz - 0.72), scale=(0.95, 1.05, 0.22), rot=(math.radians(24.0), 0, 0), mat=mats["dog_tongue"]),
    ]
    for sx in (-1, 1):
        jaw_parts.append(add_cyl(col, f"DJ_Canine_{sx}", radius=0.14, r2=0.04, depth=0.30, segs=12, loc=(hx + sx * 0.56, hy - 2.02, hz - 0.62), mat=mats["dog_teeth"], bevel=0.01))
        jaw_parts.append(add_box(col, f"DJ_Incisor_{sx}", size=(0.20, 0.14, 0.16), loc=(hx + sx * 0.20, hy - 2.14, hz - 0.64), mat=mats["dog_teeth"], bevel=0.025))

    jaw_obj = join_objects(jaw_parts, "Dog_Jaw", pivot_world=jaw_hinge_world)
    jaw_obj.parent = jaw_pivot
    jaw_obj.location = Vector((0.0, 0.0, 0.0))

    # Empty inside mouth cavity for grabbing players in Unity
    mouth_anchor = add_empty(col, "Anchor_DogMouth", loc=(0.0, -1.68, -0.58), parent=head_pivot, size=0.55)

    return root, [root, torso_obj, head_pivot, head_obj, eye_objs[0], eye_objs[1], jaw_pivot, jaw_obj, mouth_anchor]


def build_dog_paw_asset(col, mats):
    """
    Giant cartoon Dog Front Paw (~3.2m wide) + long forearm for sweeping onto the table.
    Pivot strictly at base of paw (0, 0, 0), facing -Y in Blender (+Z in Unity).
    """
    root = add_empty(col, "DogPaw_Root", loc=(0, 0, 0), size=0.8)
    parts = []

    # Main chunky paw cushion (width ~3.1m, base resting at Z = 0)
    parts.append(add_sphere(col, "DP_Palm", radius=1.35, loc=(0.0, 0.05, 0.68), scale=(1.12, 1.05, 0.50), u_segs=24, v_segs=18, mat=mats["dog_fur"]))

    # 4 plump adorable toes fanning out toward -Y (total width ~3.2m)
    toe_specs = [
        (-1.12, -0.82, 0.56, -0.26),
        (-0.40, -1.16, 0.62, -0.08),
        ( 0.40, -1.16, 0.62,  0.08),
        ( 1.12, -0.82, 0.56,  0.26),
    ]
    for idx, (tx, ty, tr, tz_rot) in enumerate(toe_specs):
        parts.append(add_sphere(col, f"DP_Toe_{idx}", radius=tr, loc=(tx, ty, 0.46), scale=(0.88, 1.25, 0.78), rot=(0, 0, tz_rot), mat=mats["dog_fur_light"]))
        # Soft dark toe pad underneath at Z ~ 0.05m
        parts.append(add_sphere(col, f"DP_ToePad_{idx}", radius=tr * 0.62, loc=(tx, ty - 0.04, 0.09), scale=(0.86, 1.10, 0.30), rot=(0, 0, tz_rot), mat=mats["dog_pad"]))
        # Cute rounded toy claw at front tip
        parts.append(add_sphere(col, f"DP_Claw_{idx}", radius=0.16, loc=(tx, ty - tr * 1.12, 0.24), scale=(0.75, 1.35, 0.75), rot=(0, 0, tz_rot), mat=mats["dog_pad"]))

    # Big heart-like central metacarpal pad underneath paw at Z ~ 0.06m
    parts.append(add_sphere(col, "DP_MainPad", radius=0.88, loc=(0.0, 0.14, 0.10), scale=(1.15, 0.96, 0.26), mat=mats["dog_pad"]))

    # Wrist + Long muscular cartoon forearm extending up/back (+Z, +Y) so it enters cleanly from off-screen
    parts.append(add_cyl(col, "DP_Wrist", radius=1.08, r2=1.18, depth=1.60, segs=22, loc=(0.0, 0.62, 1.38), rot=(math.radians(-18.0), 0, 0), mat=mats["dog_fur"], bevel=0.08))
    parts.append(add_cyl(col, "DP_Forearm", radius=1.18, r2=1.42, depth=5.80, segs=24, loc=(0.0, 1.85, 4.75), rot=(math.radians(-22.0), 0, 0), mat=mats["dog_fur"], bevel=0.10))

    paw_obj = join_objects(parts, "Dog_Paw", pivot_world=(0.0, 0.0, 0.0))
    paw_obj.parent = root
    return root, [root, paw_obj]


# ==============================================================================
# 3. 5 INTERACTIVE PHYSICS PROPS (CENTER OF MASS PIVOT, SCALE 1,1,1)
# ==============================================================================

def build_prop_tupperware_lid(col, mats):
    """Lightweight colorful plastic Tupperware lid (~1.1m x 0.85m x 0.12m), pivot at center of mass."""
    parts = [
        add_box(col, "TL_Main", size=(1.06, 0.82, 0.05), loc=(0, 0, 0.02), mat=mats["prop_lid"], bevel=0.02),
        # Raised snap-seal rim border
        add_box(col, "TL_RimN", size=(1.10, 0.07, 0.11), loc=(0,  0.40, 0.0), mat=mats["prop_lid_rim"], bevel=0.02),
        add_box(col, "TL_RimS", size=(1.10, 0.07, 0.11), loc=(0, -0.40, 0.0), mat=mats["prop_lid_rim"], bevel=0.02),
        add_box(col, "TL_RimE", size=(0.07, 0.86, 0.11), loc=( 0.52, 0, 0.0), mat=mats["prop_lid_rim"], bevel=0.02),
        add_box(col, "TL_RimW", size=(0.07, 0.86, 0.11), loc=(-0.52, 0, 0.0), mat=mats["prop_lid_rim"], bevel=0.02),
        # Corner pull-tab
        add_box(col, "TL_Tab",  size=(0.20, 0.18, 0.05), loc=(0.56, 0.42, 0.02), rot=(0, 0, math.radians(35.0)), mat=mats["prop_lid_rim"], bevel=0.02),
    ]
    return join_objects(parts, "Prop_TupperwareLid", pivot_world=(0.0, 0.0, 0.0))


def build_prop_rubber_bone(col, mats):
    """Heavy giant cartoon rubber dog bone (~2.2m long), pivot at center of mass."""
    parts = [
        add_cyl(col, "RB_Shaft", radius=0.23, depth=1.50, segs=20, loc=(0, 0, 0), rot=(0, math.pi * 0.5, 0), mat=mats["prop_bone"], bevel=0.03),
        # Center grip collar rings
        add_cyl(col, "RB_RingL", radius=0.27, depth=0.14, segs=20, loc=(-0.22, 0, 0), rot=(0, math.pi * 0.5, 0), mat=mats["prop_bone_acc"], bevel=0.03),
        add_cyl(col, "RB_RingR", radius=0.27, depth=0.14, segs=20, loc=( 0.22, 0, 0), rot=(0, math.pi * 0.5, 0), mat=mats["prop_bone_acc"], bevel=0.03),
    ]
    # 4 chunky rounded bone end-knobs (total length ~2.2m!)
    for sx in (-0.82, 0.82):
        for sy in (-0.23, 0.23):
            parts.append(add_sphere(col, f"RB_Knob_{sx}_{sy}", radius=0.32, loc=(sx, sy, 0.0), scale=(1.05, 1.0, 0.88), u_segs=18, v_segs=14, mat=mats["prop_bone"]))
    return join_objects(parts, "Prop_RubberBone", pivot_world=(0.0, 0.0, 0.0))


def build_prop_kibble(col, mats):
    """Chunky rounded kibble nugget (~0.35m diameter), pivot at center of mass."""
    parts = [
        add_cyl(col, "KB_Core", radius=0.175, depth=0.18, segs=16, loc=(0, 0, 0), mat=mats["prop_kibble"], bevel=0.05, bsegs=3),
    ]
    # Subtle crunchy pebble bumps
    for i in range(4):
        ang = (i / 4.0) * math.tau + 0.4
        parts.append(add_sphere(col, f"KB_Bump_{i}", radius=0.085, loc=(math.cos(ang) * 0.11, math.sin(ang) * 0.11, 0.0), scale=(1.0, 1.0, 0.85), mat=mats["prop_kibble"]))
    return join_objects(parts, "Prop_Kibble", pivot_world=(0.0, 0.0, 0.0))


def build_prop_ketchup_bottle(col, mats):
    """Tall squeezable cartoon Ketchup bottle (~1.8m tall), pivot at center of mass (Z = 0)."""
    # Build centered vertically around Z = 0 (spans Z = -0.90 to +0.90 -> 1.80m!)
    parts = [
        # Main squeezable body
        add_cyl(col, "KT_Body", radius=0.31, r2=0.29, depth=1.16, segs=24, loc=(0, 0, -0.32), mat=mats["prop_ketchup"], bevel=0.06, bsegs=3),
        # Tapered shoulder
        add_cyl(col, "KT_Shoulder", radius=0.28, r2=0.14, depth=0.30, segs=24, loc=(0, 0, 0.36), mat=mats["prop_ketchup"], bevel=0.03),
        # Neck
        add_cyl(col, "KT_Neck", radius=0.14, depth=0.16, segs=20, loc=(0, 0, 0.56), mat=mats["prop_ketchup"], bevel=0.015),
        # Yellow flip-top cap & squeeze nozzle
        add_cyl(col, "KT_CapBase", radius=0.17, depth=0.14, segs=20, loc=(0, 0, 0.68), mat=mats["prop_cap"], bevel=0.02),
        add_cyl(col, "KT_Nozzle", radius=0.08, r2=0.04, depth=0.18, segs=16, loc=(0, 0, 0.81), mat=mats["prop_cap"], bevel=0.01),
        # Cream front & back label plaques
        add_box(col, "KT_LabelF", size=(0.38, 0.04, 0.58), loc=(0, -0.30, -0.26), mat=mats["prop_label"], bevel=0.015),
        add_box(col, "KT_LabelB", size=(0.38, 0.04, 0.58), loc=(0,  0.30, -0.26), mat=mats["prop_label"], bevel=0.015),
        # Tiny red tomato emblem on front label
        add_sphere(col, "KT_Tomato", radius=0.11, loc=(0, -0.33, -0.26), scale=(1.0, 0.45, 0.92), mat=mats["prop_ketchup"]),
    ]
    return join_objects(parts, "Prop_KetchupBottle", pivot_world=(0.0, 0.0, 0.0))


def build_prop_plastic_cup(col, mats):
    """Tall cartoon red party plastic cup (~1.3m tall), pivot at center of mass (Z = 0)."""
    bm = bmesh.new()
    segs = 28
    # Hollow tapered party cup profile (r, z_rel centered at 0, spans -0.65 .. +0.65 = 1.30m)
    profile = [
        (0.01, -0.65),
        (0.24, -0.65),  # outer base
        (0.28, -0.32),  # grip rib 1
        (0.30, -0.26),
        (0.29, -0.20),
        (0.33,  0.12),  # grip rib 2
        (0.35,  0.18),
        (0.34,  0.24),
        (0.38,  0.60),  # upper outer wall
        (0.41,  0.64),  # rolled white lip outer
        (0.38,  0.66),  # rolled lip top
        (0.34,  0.62),  # inner rim
        (0.21, -0.58),  # inner floor edge
        (0.01, -0.58),  # inner center
    ]
    rings = []
    for r, zr in profile:
        ring = []
        for s in range(segs):
            ang = (s / segs) * math.tau
            ring.append(bm.verts.new((math.cos(ang) * r, math.sin(ang) * r, zr)))
        rings.append(ring)

    for p in range(len(rings) - 1):
        # 0 = red exterior, 1 = white lip & interior
        mat_idx = 0 if p < 8 else 1
        for s in range(segs):
            sn = (s + 1) % segs
            f = bm.faces.new((rings[p][s], rings[p][sn], rings[p + 1][sn], rings[p + 1][s]))
            f.material_index = mat_idx

    bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=0.002)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    mesh = bpy.data.meshes.new("Prop_PlasticCup")
    bm.to_mesh(mesh)
    bm.free()
    obj = bpy.data.objects.new("Prop_PlasticCup", mesh)
    obj.data.materials.append(mats["prop_cup_red"])
    obj.data.materials.append(mats["prop_cup_white"])
    col.objects.link(obj)
    set_auto_smooth(obj)
    return obj


# ==============================================================================
# 4. ANCHORS & STUDIO / RENDER HELPERS
# ==============================================================================

def create_map_anchors(anchors_col):
    # 8 Player Spawns generously spaced across the 24m x 12m tabletop (Z = 3.2m), clear of bowl (-9.65) & basket (+9.65)
    spawns = [
        (-5.5,  3.4, 3.2),
        (-1.8,  3.6, 3.2),
        ( 1.8,  3.6, 3.2),
        ( 5.5,  3.4, 3.2),
        (-5.5, -3.4, 3.2),
        (-1.8, -3.6, 3.2),
        ( 1.8, -3.6, 3.2),
        ( 5.5, -3.4, 3.2),
    ]
    for i, pos in enumerate(spawns, start=1):
        yaw = math.pi if pos[1] > 0 else 0.0
        add_empty(anchors_col, f"Anchor_PlayerSpawn_{i:02d}", loc=pos, rot=(0, 0, yaw), size=0.55)

    # Dog Watch & Lunge positions grounded at Z = 0.0 behind the North bench (+Y > 9.2m)
    add_empty(anchors_col, "Anchor_DogWatchPos",      loc=( 0.0, 12.6, 0.0), rot=(0, 0, 0), size=1.0)
    add_empty(anchors_col, "Anchor_DogLunge_Left",    loc=(-5.6,  9.8, 0.0), rot=(0, 0, 0), size=0.8)
    add_empty(anchors_col, "Anchor_DogLunge_Center",  loc=( 0.0,  9.8, 0.0), rot=(0, 0, 0), size=0.8)
    add_empty(anchors_col, "Anchor_DogLunge_Right",   loc=( 5.6,  9.8, 0.0), rot=(0, 0, 0), size=0.8)

    # Initial Prop Spawns generously spread across the 24m x 12m tabletop
    prop_spawns = [
        ("Anchor_PropSpawn_Bone_01",    (-3.2,  0.4, 3.35)),
        ("Anchor_PropSpawn_Lid_01",     ( 1.2, -2.2, 3.12)),
        ("Anchor_PropSpawn_Lid_02",     ( 4.6,  2.4, 3.12)),
        ("Anchor_PropSpawn_Ketchup_01", ( 4.4, -2.8, 3.92)),
        ("Anchor_PropSpawn_Cup_01",     (-1.5,  2.6, 3.68)),
        ("Anchor_PropSpawn_Cup_02",     ( 5.8,  0.3, 3.68)),
        ("Anchor_PropSpawn_Kibble_01",  (-6.8,  1.4, 3.12)),
        ("Anchor_PropSpawn_Kibble_02",  (-7.2, -0.9, 3.12)),
        ("Anchor_PropSpawn_Kibble_03",  (-7.5,  2.3, 3.12)),
        ("Anchor_PropSpawn_Kibble_04",  (-6.4, -2.1, 3.12)),
        ("Anchor_PropSpawn_Kibble_05",  (-7.6, -2.4, 3.12)),
    ]
    for pname, pos in prop_spawns:
        add_empty(anchors_col, pname, loc=pos, size=0.40)

    # Mud Kill Zone directly under the picnic table
    add_empty(anchors_col, "Anchor_MudKillZone", loc=(0.0, 0.0, 0.15), size=1.2)


def configure_render_engine(scene, width=1280, height=720):
    for eng in ('BLENDER_EEVEE_NEXT', 'BLENDER_EEVEE', 'CYCLES'):
        try:
            scene.render.engine = eng
            break
        except Exception:
            continue
    scene.render.resolution_x = width
    scene.render.resolution_y = height
    scene.render.resolution_percentage = 100
    scene.render.image_settings.file_format = 'PNG'
    scene.view_settings.view_transform = 'AgX' if 'AgX' in [i.identifier for i in scene.view_settings.bl_rna.properties['view_transform'].enum_items] else 'Filmic'


def setup_sunny_lighting(col):
    # Warm sunny afternoon sun light
    sun_data = bpy.data.lights.new("BackyardSun", 'SUN')
    sun_data.energy = 3.8
    sun_data.color = (1.0, 0.96, 0.86)
    sun_obj = bpy.data.objects.new("BackyardSun", sun_data)
    sun_obj.location = (12.0, -14.0, 22.0)
    sun_obj.rotation_euler = (Vector((0, 0, 2.0)) - sun_obj.location).to_track_quat('-Z', 'Y').to_euler()
    col.objects.link(sun_obj)

    # Soft sky fill
    fill_data = bpy.data.lights.new("SkyFill", 'AREA')
    fill_data.energy = 450.0
    fill_data.size = 18.0
    fill_data.color = (0.76, 0.88, 1.0)
    fill_obj = bpy.data.objects.new("SkyFill", fill_data)
    fill_obj.location = (-14.0, -10.0, 14.0)
    fill_obj.rotation_euler = (Vector((0, 0, 2.5)) - fill_obj.location).to_track_quat('-Z', 'Y').to_euler()
    col.objects.link(fill_obj)

    world = bpy.data.worlds.new("BackyardSky")
    bpy.context.scene.world = world
    world.use_nodes = True
    bg = world.node_tree.nodes.get("Background")
    if bg:
        bg.inputs["Color"].default_value = (0.48, 0.76, 0.98, 1.0)
        bg.inputs["Strength"].default_value = 0.85


def render_from(col, out_png, cam_loc, cam_target, lens=36.0):
    scene = bpy.context.scene
    cam_obj = bpy.data.objects.get("RenderCam")
    if cam_obj is None:
        cam_data = bpy.data.cameras.new("RenderCam")
        cam_obj = bpy.data.objects.new("RenderCam", cam_data)
        col.objects.link(cam_obj)
    cam_obj.data.lens = lens
    cam_obj.data.clip_end = 250.0
    cam_obj.location = Vector(cam_loc)
    cam_obj.rotation_euler = (Vector(cam_target) - cam_obj.location).to_track_quat('-Z', 'Y').to_euler()
    scene.camera = cam_obj
    scene.render.filepath = out_png
    bpy.ops.render.render(write_still=True)
    print(f"[BackyardNightmare] Rendered -> {out_png}")


def import_gira_at(pos, rot_z=0.0):
    if not os.path.exists(GIRA_FBX_PATH):
        return []
    before = set(bpy.data.objects)
    bpy.ops.import_scene.fbx(filepath=GIRA_FBX_PATH)
    added = [o for o in bpy.data.objects if o not in before]
    roots = [o for o in added if o.parent is None]
    for r in roots:
        r.location = Vector(pos)
        r.rotation_euler = Euler((0.0, 0.0, rot_z), 'XYZ')
    if os.path.exists(GIRA_TEX_PATH):
        img = bpy.data.images.load(GIRA_TEX_PATH, check_existing=True)
        for o in added:
            if o.type == 'MESH' and o.data.materials:
                for m in o.data.materials:
                    if m and m.use_nodes:
                        bsdf = m.node_tree.nodes.get("Principled BSDF")
                        if bsdf and not bsdf.inputs["Base Color"].is_linked:
                            tex = m.node_tree.nodes.new("ShaderNodeTexImage")
                            tex.image = img
                            m.node_tree.links.new(tex.outputs["Color"], bsdf.inputs["Base Color"])
    return added


# ==============================================================================
# MAIN PIPELINE
# ==============================================================================

def main():
    print("=" * 72)
    print("PlushWorld: Generating Map_BackyardNightmare + Dog + 5 Physics Props")
    print("=" * 72)

    # ------------------------------------------------------------------
    # PHASE A: EXPORT SEPARATE DOG ASSETS & 5 PROPS (CLEAN ISOLATED FBX)
    # ------------------------------------------------------------------
    # 1. Backyard_DogHead.fbx
    reset_scene()
    mats = create_palette()
    dog_col = make_col("Backyard_DogHead")
    _, head_objs = build_dog_head_asset(dog_col, mats)
    export_collection_fbx(head_objs, os.path.join(PROPS_FBX_DIR, "Backyard_DogHead.fbx"))

    # 2. Backyard_DogPaw.fbx
    reset_scene()
    mats = create_palette()
    paw_col = make_col("Backyard_DogPaw")
    _, paw_objs = build_dog_paw_asset(paw_col, mats)
    export_collection_fbx(paw_objs, os.path.join(PROPS_FBX_DIR, "Backyard_DogPaw.fbx"))

    # 3. 5 Interactive Physics Props (each exported individually at origin with Scale=1,1,1)
    prop_builders = [
        ("Prop_TupperwareLid", build_prop_tupperware_lid),
        ("Prop_RubberBone",    build_prop_rubber_bone),
        ("Prop_Kibble",        build_prop_kibble),
        ("Prop_KetchupBottle", build_prop_ketchup_bottle),
        ("Prop_PlasticCup",    build_prop_plastic_cup),
    ]
    for pname, builder in prop_builders:
        reset_scene()
        mats = create_palette()
        pcol = make_col(pname)
        pobj = builder(pcol, mats)
        export_collection_fbx([pobj], os.path.join(PROPS_FBX_DIR, f"{pname}.fbx"))

    # ------------------------------------------------------------------
    # PHASE B: RENDER 3 — PROPS LINEUP (ALL 5 PROPS SIDE BY SIDE)
    # ------------------------------------------------------------------
    reset_scene()
    mats = create_palette()
    configure_render_engine(bpy.context.scene, 1280, 720)
    studio_col = make_col("PropsStudio")
    floor_mat = make_mat("PropsFloor", "#EDE7DC", roughness=0.84)
    add_box(studio_col, "StudioFloor", size=(24.0, 16.0, 0.2), loc=(0.0, 0.0, -0.1), mat=floor_mat, bevel=0.0)
    setup_sunny_lighting(studio_col)

    lid = build_prop_tupperware_lid(studio_col, mats)
    lid.location = Vector((-3.5, 0.0, 0.06))

    bone = build_prop_rubber_bone(studio_col, mats)
    bone.location = Vector((-1.35, 0.0, 0.28))

    kibble = build_prop_kibble(studio_col, mats)
    kibble.location = Vector((0.45, -0.25, 0.09))
    kibble2 = build_prop_kibble(studio_col, mats)
    kibble2.location = Vector((0.82, 0.15, 0.09))

    ketchup = build_prop_ketchup_bottle(studio_col, mats)
    ketchup.location = Vector((1.95, 0.0, 0.90))

    cup = build_prop_plastic_cup(studio_col, mats)
    cup.location = Vector((3.25, 0.0, 0.65))

    render_from(studio_col, RENDER_PROPS_OUT, cam_loc=(0.0, -9.8, 3.0), cam_target=(0.0, 0.0, 0.62), lens=38.0)

    # ------------------------------------------------------------------
    # PHASE C: BUILD MAIN MAP (Map_BackyardNightmare_Final.blend & .fbx)
    # ------------------------------------------------------------------
    reset_scene()
    mats = create_palette()
    arena_col = make_col("Arena_Gameplay")
    decals_col = make_col("Track_VisualDecals")
    backdrop_col = make_col("Backyard_Backdrop")
    anchors_col = make_col("Anchors")

    build_picnic_table(arena_col, decals_col, mats)
    build_dog_bowl(arena_col, decals_col, mats)
    build_picnic_basket(arena_col, mats)
    build_backyard_backdrop(backdrop_col, mats)
    create_map_anchors(anchors_col)

    # Save clean .blend (no studio lights / no temporary dog / no Gira)
    bpy.ops.wm.save_as_mainfile(filepath=MAP_BLEND_OUT)
    print(f"[BackyardNightmare] Saved Blend -> {MAP_BLEND_OUT}")

    # Export clean Map FBX for Unity URP
    all_map_objs = list(bpy.data.objects)
    export_collection_fbx(all_map_objs, MAP_FBX_OUT)

    # ------------------------------------------------------------------
    # PHASE D: RENDER 1 (OVERVIEW 3/4) & RENDER 2 (DOG + GIRA SCALE CHECK)
    # ------------------------------------------------------------------
    configure_render_engine(bpy.context.scene, 1280, 720)
    render_col = make_col("RenderSetup")
    setup_sunny_lighting(render_col)

    # Render 1: Backyard_Overview_34.png (full 3/4 shot of 24x12m table, benches, bowl, basket & yard)
    render_from(render_col, RENDER_OVERVIEW_OUT, cam_loc=(21.5, -25.5, 16.5), cam_target=(0.0, 0.8, 2.6), lens=32.0)

    # Render 2: Backyard_DogScaleCheck.png (Grounded Dog Torso+Head + DogPaw + Gira on the 24x12m tabletop!)
    dog_preview_col = make_col("DogScalePreview")
    head_root, _ = build_dog_head_asset(dog_preview_col, mats)
    head_root.location = Vector((-1.8, 9.6, 0.0))
    head_root.rotation_euler = Euler((0.0, 0.0, math.radians(-12.0)), 'XYZ')
    head_piv = bpy.data.objects.get("Dog_Head_Pivot")
    if head_piv:
        head_piv.rotation_euler = Euler((math.radians(-10.0), 0.0, 0.0), 'XYZ')
    jaw_piv = bpy.data.objects.get("Dog_Jaw_Pivot")
    if jaw_piv:
        jaw_piv.rotation_euler = Euler((math.radians(20.0), 0.0, 0.0), 'XYZ')

    paw_root, _ = build_dog_paw_asset(dog_preview_col, mats)
    paw_root.location = Vector((3.4, 0.8, 3.05))
    paw_root.rotation_euler = Euler((0.0, 0.0, math.radians(16.0)), 'XYZ')

    import_gira_at(pos=(-0.6, -1.2, 3.01), rot_z=0.0)

    render_from(render_col, RENDER_DOG_SCALE_OUT, cam_loc=(3.2, -13.5, 7.6), cam_target=(0.2, 2.8, 4.0), lens=34.0)

    print("[BackyardNightmare] ALL ASSETS & RENDERS COMPLETED SUCCESSFULLY!")


if __name__ == "__main__":
    main()
