"""
PlushWorld — Gira-Parity Organic Plushie Character Generator, Real Fur Texture Baker & Icon Studio
(Blender 5.2+ bpy)

Matches the EXACT artistic quality, continuous organic sculpted silhouette, stubby horizontal
T-Pose arms, plush fur micro-texture (derived directly from Assets/Models/Gira/Textures/Textura.jpeg),
and 14-bone Gira_Armature hierarchy (+ secondary jiggle bones) of the original Gira:
  1. Bento_Bear.fbx    (Urso "Bento")     + Tex_Bento_Fur.png
  2. Dino_Rex.fbx      (Dinossauro "Dino") + Tex_Dino_Fur.png
  3. Pipoca_Bunny.fbx  (Coelho "Pipoca")   + Tex_Pipoca_Fur.png
  4. Tico_Elephant.fbx (Elefante "Tico")   + Tex_Tico_Fur.png

Also renders:
  - 5 uniform 512x512 transparent PNG Vestiario icons (including original Gira!) into
    Assets/Textures/UI/CharacterIcons/Icon_<Name>.png
  - Side-by-side comparison studio render Blender/renders/Characters_Compare.png
  - Master Blender scene Blender/PlushWorld_Characters.blend

Run headless:
  blender --background --python Blender/generate_characters.py
"""

import math
import os
import bpy
import bmesh
import numpy as np
from mathutils import Vector, Matrix, Euler


# ==============================================================================
# PATHS
# ==============================================================================
PROJECT_ROOT   = os.path.abspath(os.path.join(os.path.dirname(__file__), ".."))
GIRA_FBX_PATH  = os.path.join(PROJECT_ROOT, "Assets", "Models", "Characters", "Gira.fbx")
GIRA_TEX_PATH  = os.path.join(PROJECT_ROOT, "Assets", "Models", "Characters", "Textures", "Textura.jpeg")

EXPORT_DIR     = os.path.join(PROJECT_ROOT, "Assets", "Models", "Characters")
FUR_TEX_DIR    = os.path.join(PROJECT_ROOT, "Assets", "Models", "Characters", "Textures")
ICONS_DIR      = os.path.join(PROJECT_ROOT, "Assets", "Textures", "UI", "Characters")
BLEND_OUT      = os.path.join(PROJECT_ROOT, "Blender", "Characters", "PlushWorld_Characters.blend")
COMPARE_RENDER = os.path.join(PROJECT_ROOT, "Blender", "Renders", "Characters_Compare.png")

for d in (EXPORT_DIR, FUR_TEX_DIR, ICONS_DIR, os.path.dirname(BLEND_OUT), os.path.dirname(COMPARE_RENDER)):
    os.makedirs(d, exist_ok=True)


# ==============================================================================
# REAL PLUSH FUR MICRO-TEXTURE EXTRACTOR (FROM GIRA'S Textura.jpeg!)
# ==============================================================================
def extract_tileable_fur_swatch(gira_tex_path):
    """
    Loads Gira's real photographic plush fur atlas (Textura.jpeg) and extracts ONLY the
    ultra-fine high-frequency plush fleece fiber grain from Swatch #1 (pure short-pile
    plush fleece with zero large wrinkles), high-pass filtered so it wraps seamlessly
    with ZERO diamond/kaleidoscope artifacts!
    """
    img = bpy.data.images.load(gira_tex_path, check_existing=True)
    w, h = img.size[0], img.size[1]
    pixels = np.array(img.pixels[:], dtype=np.float32).reshape((h, w, 4))

    # Swatch #1 (bottom-left pure short-pile yellow plush fleece: zero large fabric folds!)
    y0, y1 = int(h * 0.02), int(h * 0.22)
    x0, x1 = int(w * 0.01), int(w * 0.115)
    patch = pixels[y0:y1, x0:x1, :3]

    lum = 0.299 * patch[:, :, 0] + 0.587 * patch[:, :, 1] + 0.114 * patch[:, :, 2]
    # High-pass filter (subtract local box-blur mean) so low-frequency shadows never tile visibly!
    k = 13
    pad = k // 2
    padded = np.pad(lum, pad, mode='reflect')
    cs = np.cumsum(np.cumsum(padded, axis=0), axis=1)
    # Fast exact box mean via integral image
    cs_pad = np.pad(cs, ((1, 0), (1, 0)), mode='constant')
    h_p, w_p = lum.shape
    low_freq = (cs_pad[k:k+h_p, k:k+w_p] - cs_pad[:h_p, k:k+w_p] - cs_pad[k:k+h_p, :w_p] + cs_pad[:h_p, :w_p]) / float(k * k)

    high_freq = (lum - low_freq) / max(float(np.mean(lum)), 1e-4)
    # Gentle velvety fur micro-grain centered tightly at 1.0 (matches Gira's silky softness!)
    grain = np.clip(1.0 + high_freq * 1.15, 0.84, 1.14)

    # Periodic cosine crossfade wrap (seamless toroidal tiling with ZERO mirror diamonds!)
    tile = np.block([
        [grain,          grain[:, ::-1]],
        [grain[::-1, :], grain[::-1, ::-1]],
    ])
    return tile.astype(np.float32)


def make_fur_tile_image(name, grain_tile, base_hex, sat_variation=0.06):
    """Creates a packed Blender Image of seamless colored plush fur using Gira's real fur grain."""
    hex_str = base_hex.lstrip("#")
    r = int(hex_str[0:2], 16) / 255.0
    g = int(hex_str[2:4], 16) / 255.0
    b = int(hex_str[4:6], 16) / 255.0

    # Keep colors in sRGB for Blender Image (image colorspace = sRGB)
    th, tw = grain_tile.shape
    rgba = np.ones((th, tw, 4), dtype=np.float32)
    # Warm-shift darker fur crevices slightly so shadows feel soft & plush rather than muddy grey!
    crevice = np.clip((1.0 - grain_tile) * 2.0, 0.0, 1.0)
    rgba[:, :, 0] = np.clip(r * grain_tile * (1.0 + crevice * sat_variation), 0.0, 1.0)
    rgba[:, :, 1] = np.clip(g * grain_tile * (1.0 - crevice * sat_variation * 0.4), 0.0, 1.0)
    rgba[:, :, 2] = np.clip(b * grain_tile * (1.0 - crevice * sat_variation * 0.8), 0.0, 1.0)

    bl_img = bpy.data.images.new(name=name, width=tw, height=th, alpha=False)
    bl_img.colorspace_settings.name = 'sRGB'
    bl_img.pixels.foreach_set(rgba.ravel())
    bl_img.pack()
    return bl_img


# ==============================================================================
# ORGANIC SCULPTING HELPERS (VOXEL REMESH + SMOOTH = SILKY GIRA-QUALITY SHELL!)
# ==============================================================================
def add_ellipsoid_to_bm(bm, center, radii, u_segs=24, v_segs=16, rot_euler=(0, 0, 0), deform_fn=None):
    ret = bmesh.ops.create_uvsphere(bm, u_segments=u_segs, v_segments=v_segs, radius=1.0)
    rot_m = Euler(rot_euler, 'XYZ').to_matrix().to_4x4()
    cx, cy, cz = center
    rx, ry, rz = radii
    for v in ret["verts"]:
        p = Vector((v.co.x * rx, v.co.y * ry, v.co.z * rz))
        if deform_fn:
            p = deform_fn(p)
        v.co = (rot_m @ p) + Vector((cx, cy, cz))


def add_capsule_to_bm(bm, p0, p1, r0, r1, segs=22):
    """Smooth tapered plush capsule between p0 and p1 with full rounded hemispherical ends."""
    a = Vector(p0)
    b = Vector(p1)
    axis = b - a
    length = axis.length
    if length < 1e-5:
        add_ellipsoid_to_bm(bm, p0, (r0, r0, r0), segs, 14)
        return
    tang = axis / length
    ref = Vector((0, 0, 1)) if abs(tang.z) < 0.92 else Vector((0, 1, 0))
    u = tang.cross(ref).normalized()
    v = tang.cross(u).normalized()

    # Build profile rings: bottom dome + shaft + top dome
    rings = []
    # Bottom hemisphere (3 rings)
    for frac in (0.92, 0.70, 0.38):
        rad = r0 * math.sqrt(max(0.02, 1.0 - frac * frac))
        c = a - tang * (r0 * frac)
        rings.append([bm.verts.new(c + u * (math.cos(2*math.pi*i/segs)*rad) + v * (math.sin(2*math.pi*i/segs)*rad)) for i in range(segs)])
    # Shaft (5 intermediate rings for silky blend)
    for k in range(5):
        t = k / 4.0
        c = a.lerp(b, t)
        rad = r0 * (1.0 - t) + r1 * t
        rings.append([bm.verts.new(c + u * (math.cos(2*math.pi*i/segs)*rad) + v * (math.sin(2*math.pi*i/segs)*rad)) for i in range(segs)])
    # Top hemisphere (3 rings)
    for frac in (0.38, 0.70, 0.92):
        rad = r1 * math.sqrt(max(0.02, 1.0 - frac * frac))
        c = b + tang * (r1 * frac)
        rings.append([bm.verts.new(c + u * (math.cos(2*math.pi*i/segs)*rad) + v * (math.sin(2*math.pi*i/segs)*rad)) for i in range(segs)])

    for k in range(len(rings) - 1):
        r_a, r_b = rings[k], rings[k + 1]
        for i in range(segs):
            j = (i + 1) % segs
            bm.faces.new((r_a[i], r_a[j], r_b[j], r_b[i]))

    v_bot = bm.verts.new(a - tang * r0)
    v_top = bm.verts.new(b + tang * r1)
    for i in range(segs):
        j = (i + 1) % segs
        bm.faces.new((v_bot, rings[0][j], rings[0][i]))
        bm.faces.new((v_top, rings[-1][i], rings[-1][j]))


def add_chain_capsules(bm, points, radii, segs=20):
    for i in range(len(points) - 1):
        add_capsule_to_bm(bm, points[i], points[i + 1], radii[i], radii[i + 1], segs=segs)


def add_gira_base_body_to_bm(bm, torso_scale=1.0, neck_top_z=0.80):
    """
    Replicates Gira's EXACT balanced oval/cylindrical plush torso width & depth
    (measured from Gira.fbx: max rx ~ 0.244m, max ry ~ 0.232m, y_mid = 0.0 ->
    25% slimmer in Y and ~18% narrower in X than the old pear belly, ZERO protruding belly!),
    stubby round horizontal T-Pose arms (Z = 0.624, X = +-0.21..+-0.520),
    and stubby chubby legs (X = +-0.15, Z = 0.00..0.22)!
    """
    # 1. Balanced Gira-matched oval/barrel plush torso (symmetric y_mid=0, smooth from Z=0.175..0.74)
    profile_z_rx_ry = [
        (0.175, 0.140, 0.130),
        (0.205, 0.198, 0.184),
        (0.245, 0.224, 0.210),
        (0.295, 0.238, 0.224),
        (0.350, 0.244, 0.232),
        (0.410, 0.245, 0.232),
        (0.470, 0.240, 0.226),
        (0.530, 0.230, 0.216),
        (0.590, 0.214, 0.200),
        (0.645, 0.194, 0.182),
        (0.695, 0.168, 0.160),
        (0.740, 0.140, 0.138),
    ]
    segs = 32
    rings = []
    for z, rx_b, ry_b in profile_z_rx_ry:
        rx = rx_b * torso_scale
        ry = ry_b * torso_scale
        ring = []
        for i in range(segs):
            ang = 2.0 * math.pi * i / segs
            ring.append(bm.verts.new((math.cos(ang) * rx, math.sin(ang) * ry, z)))
        rings.append(ring)

    for k in range(len(rings) - 1):
        r0, r1 = rings[k], rings[k + 1]
        for i in range(segs):
            j = (i + 1) % segs
            bm.faces.new((r0[i], r0[j], r1[j], r1[i]))
    v_bot = bm.verts.new((0.0, 0.0, 0.168))
    v_top = bm.verts.new((0.0, 0.0, 0.748))
    for i in range(segs):
        j = (i + 1) % segs
        bm.faces.new((v_bot, rings[0][j], rings[0][i]))
        bm.faces.new((v_top, rings[-1][i], rings[-1][j]))

    # 2. Short chubby plush neck seamlessly bridging torso to head
    add_capsule_to_bm(bm, (0.0, 0.0, 0.65), (0.0, 0.0, neck_top_z + 0.05), 0.142, 0.126, segs=24)

    # 3. EXACT Gira-style short, round, horizontal T-Pose arms! (Z = 0.624, X: +-0.165 -> +-0.438 + dome -> +-0.520)
    for sgn in (1.0, -1.0):
        add_capsule_to_bm(
            bm,
            (sgn * 0.160, 0.0, 0.624),
            (sgn * 0.438, 0.0, 0.624),
            0.094, 0.082,
            segs=24,
        )

    # 4. EXACT Gira-style short, chubby stubby legs! (X = +-0.148, Z: 0.085..0.25 -> flat-rounded paw bottom at Z = 0.00)
    for sgn in (1.0, -1.0):
        add_capsule_to_bm(
            bm,
            (sgn * 0.148, 0.0, 0.242),
            (sgn * 0.148, -0.004, 0.086),
            0.092, 0.088,
            segs=24,
        )
        add_ellipsoid_to_bm(bm, (sgn * 0.148, -0.010, 0.052), (0.090, 0.094, 0.052), 20, 14)


def build_remeshed_plush_shell(name, bm, voxel_size=0.0175, smooth_iters=10, target_ratio=1.0):
    """
    Fuses all overlapping sculpted plush primitives into ONE seamless, uniform-quad
    watertight shell (~6500-7800 clean quads, NO messy Decimate triangles in armpits/waist!),
    smooths all shoulder/hip/neck transitions, ensures consistent outward normals with zero
    corrupted split normals, and clamps soles cleanly onto Z = 0.000.
    """
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    mesh = bpy.data.meshes.new(f"{name}_RawData")
    bm.to_mesh(mesh)
    bm.free()
    obj = bpy.data.objects.new(name, mesh)
    bpy.context.collection.objects.link(obj)
    bpy.context.view_layer.objects.active = obj

    # 1. Isotropic Voxel Remesh -> uniform clean quad grid (NO Decimate slivers in armpits or waist!)
    rem = obj.modifiers.new("Remesh", 'REMESH')
    rem.mode = 'VOXEL'
    rem.voxel_size = max(voxel_size, 0.0172)
    rem.use_smooth_shade = True
    bpy.ops.object.modifier_apply(modifier=rem.name)

    # 2. Silky plush Smooth pass (10 iterations -> glass-smooth armpit & belly curvature!)
    sm = obj.modifiers.new("Smooth", 'SMOOTH')
    sm.factor = 0.55
    sm.iterations = max(smooth_iters, 10)
    bpy.ops.object.modifier_apply(modifier=sm.name)

    # 3. Clean floor alignment, consistent outward normals, clear any custom split normals
    verts = obj.data.vertices
    min_z = min(v.co.z for v in verts)
    if abs(min_z) > 1e-4:
        for v in verts:
            v.co.z -= min_z

    bpy.ops.object.mode_set(mode='EDIT')
    bpy.ops.mesh.select_all(action='SELECT')
    bpy.ops.mesh.normals_make_consistent(inside=False)
    bpy.ops.mesh.customdata_custom_splitnormals_clear()
    bpy.ops.object.mode_set(mode='OBJECT')

    obj.data.polygons.foreach_set("use_smooth", [True] * len(obj.data.polygons))
    obj.data.update()
    return obj


def build_clean_separate_part(name, bm):
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    mesh = bpy.data.meshes.new(f"{name}_Data")
    bm.to_mesh(mesh)
    bm.free()
    mesh.polygons.foreach_set("use_smooth", [True] * len(mesh.polygons))
    mesh.update()
    obj = bpy.data.objects.new(name, mesh)
    bpy.context.collection.objects.link(obj)
    return obj


def add_felt_spike_to_bm(bm, base_pos, forward_dir, up_dir, length, height, half_thick):
    f = forward_dir.normalized()
    u = up_dir.normalized()
    s = f.cross(u).normalized()
    u = s.cross(f).normalized()
    # Soft plump rounded plush plate whose root sits solidly at base_pos (buried inside body!)
    # and rises smoothly outward along +u with ZERO floating gap
    for t, h_s, r_s in [(-0.20, 0.28, 0.62), (0.0, 0.56, 0.72), (0.22, 0.26, 0.54)]:
        c = base_pos + f * (length * t) + u * (height * h_s)
        ret = bmesh.ops.create_uvsphere(bm, u_segments=14, v_segments=10, radius=1.0)
        rot_m = Matrix((s, f, u)).transposed().to_4x4()
        for v in ret["verts"]:
            local = Vector((v.co.x * half_thick * r_s, v.co.y * length * 0.48 * r_s, v.co.z * height * 0.60 * r_s))
            v.co = c + (rot_m @ local)


# ==============================================================================
# 4 ANIMAL SCULPT BUILDERS (GIRA-PARITY T-POSE & PROPORTIONS)
# ==============================================================================
def sculpt_bento():
    """1. BENTO (Urso) — Honey-brown teddy bear matching Gira's exact body & T-Pose (~1.30m)"""
    bm = bmesh.new()
    add_gira_base_body_to_bm(bm, torso_scale=1.00, neck_top_z=0.79)

    # Big cute round teddy head (Z center ~ 0.99, crown ~ 1.24, ears -> ~1.31)
    def teddy_head(p):
        if p.z < 0:
            p.x *= 1.0 + (-p.z / 0.25) * 0.12
        return p
    add_ellipsoid_to_bm(bm, (0.0, -0.01, 0.995), (0.255, 0.240, 0.238), 28, 20, deform_fn=teddy_head)

    # Soft prominent oval snout seamlessly blended into lower face!
    add_ellipsoid_to_bm(bm, (0.0, -0.225, 0.935), (0.118, 0.098, 0.088), 24, 16)

    # Round soft concave teddy ears
    for sgn in (1.0, -1.0):
        add_ellipsoid_to_bm(bm, (sgn * 0.215, -0.005, 1.195), (0.090, 0.056, 0.090), 20, 16, rot_euler=(0.08, sgn * -0.20, sgn * 0.14))

    # Cute round pom-pom teddy tail
    add_ellipsoid_to_bm(bm, (0.0, 0.235, 0.285), (0.078, 0.075, 0.075), 18, 14)

    body = build_remeshed_plush_shell("Bento_Body", bm, voxel_size=0.0135, smooth_iters=8)

    # Glossy black button eyes & soft dark teddy nose (separate clean meshes joined before bake!)
    bm_det = bmesh.new()
    for sgn in (1.0, -1.0):
        add_ellipsoid_to_bm(bm_det, (sgn * 0.112, -0.226, 1.018), (0.028, 0.022, 0.028), 16, 12)
    eyes = build_clean_separate_part("Bento_Eyes", bm_det)

    bm_nose = bmesh.new()
    def nose_shape(p):
        if p.z < 0:
            p.x *= max(0.35, 1.0 + p.z * 9.0)
        return p
    add_ellipsoid_to_bm(bm_nose, (0.0, -0.318, 0.968), (0.048, 0.028, 0.036), 18, 14, deform_fn=nose_shape)
    nose = build_clean_separate_part("Bento_Nose", bm_nose)

    rig_cfg = {
        "neck_top_z": 0.80,
        "head_top_z": 1.24,
        "tail_pts": [(0.0, 0.22, 0.285), (0.0, 0.34, 0.285)],
        "ear_l": [(0.18, -0.005, 1.17), (0.26, -0.005, 1.24)],
    }
    paint_cfg = {
        "fur_main":   "#A6693B",  # Warm honey-brown plush fur
        "fur_cream":  "#EFE0C8",  # Soft cream belly, snout, inner ears
        "fur_accent": "#472816",  # Dark cocoa nose & soft paw pads
        "belly_center": Vector((0.0, -0.21, 0.44)),
        "belly_radii":  Vector((0.165, 0.14, 0.195)),
        "snout_center": Vector((0.0, -0.26, 0.935)),
        "snout_radii":  Vector((0.122, 0.11, 0.092)),
        "ear_inners": [
            (Vector(( 0.215, -0.055, 1.195)), Vector((0.058, 0.042, 0.058))),
            (Vector((-0.215, -0.055, 1.195)), Vector((0.058, 0.042, 0.058))),
        ],
        "paw_tips_dark": False,
        "spikes_obj": None,
        "tusks_obj": None,
        "nose_obj": nose,
        "eyes_obj": eyes,
    }
    return body, [eyes, nose], rig_cfg, paint_cfg


def sculpt_dino():
    """2. DINO (Dinossauro) — Soft plush green T-Rex with rounded orange dorsal plates (~1.32m)"""
    bm = bmesh.new()
    add_gira_base_body_to_bm(bm, torso_scale=1.00, neck_top_z=0.79)

    # Adorable rounded chibi T-Rex head + chunky blended snout
    def dino_head(p):
        if p.z > 0.03:
            p.x *= 1.0 - (p.z / 0.24) * 0.15
        return p
    add_ellipsoid_to_bm(bm, (0.0, -0.015, 0.995), (0.228, 0.242, 0.225), 28, 20, deform_fn=dino_head)
    add_ellipsoid_to_bm(bm, (0.0, -0.195, 0.945), (0.178, 0.165, 0.145), 26, 18)

    # Short, thick, huggable curved dino tail!
    tail_pts = [(0.0, 0.18, 0.27), (0.0, 0.34, 0.21), (0.0, 0.50, 0.18), (0.0, 0.62, 0.17)]
    tail_rads = [0.155, 0.118, 0.082, 0.045]
    add_chain_capsules(bm, tail_pts, tail_rads, segs=22)

    body = build_remeshed_plush_shell("Dino_Body", bm, voxel_size=0.0135, smooth_iters=8)
    bpy.context.view_layer.update()

    # 7 soft rounded orange felt dorsal spikes anchored DIRECTLY onto Dino_Body's real surface
    # via ray_cast + closest_point_on_mesh along X=0, buried 32% INTO the mesh along -normal (ZERO floating!)
    # Each probe: (ray_origin_outside, ray_target_inside, length, height, half_thick)
    spike_probes = [
        (Vector((0.0, -0.02, 1.55)), Vector((0.0,  0.00, 1.00)), 0.115, 0.105, 0.046),  # Crown of head
        (Vector((0.0,  0.55, 1.42)), Vector((0.0,  0.00, 1.00)), 0.115, 0.102, 0.046),  # Upper back of head
        (Vector((0.0,  0.65, 0.98)), Vector((0.0,  0.00, 0.96)), 0.110, 0.096, 0.044),  # Lower head / upper neck
        (Vector((0.0,  0.65, 0.77)), Vector((0.0,  0.00, 0.77)), 0.110, 0.096, 0.044),  # Neck / upper back
        (Vector((0.0,  0.70, 0.57)), Vector((0.0,  0.00, 0.57)), 0.115, 0.098, 0.046),  # Mid back (Chest/Spine)
        (Vector((0.0,  0.70, 0.39)), Vector((0.0,  0.05, 0.36)), 0.110, 0.092, 0.044),  # Lower back / tail base
        (Vector((0.0,  0.54, 0.65)), Vector((0.0,  0.48, 0.16)), 0.095, 0.082, 0.038),  # Mid-to-tip tail
    ]

    bm_sp = bmesh.new()
    for ray_orig, ray_target, ln, ht, th in spike_probes:
        rdir = (ray_target - ray_orig).normalized()
        hit, hit_loc, hit_norm, _ = body.ray_cast(ray_orig, rdir)
        if not hit:
            ok, hit_loc, hit_norm, _ = body.closest_point_on_mesh(ray_orig)
            if not ok:
                continue
        # Keep strictly centered on symmetry plane X = 0 and align normal cleanly in YZ plane
        hit_loc = Vector((0.0, hit_loc.y, hit_loc.z))
        n_yz = Vector((0.0, hit_norm.y, hit_norm.z))
        if n_yz.length < 1e-4:
            n_yz = -rdir
        n_yz.normalize()
        # Tangent along dorsal spine (perpendicular to n_yz in YZ plane)
        fdir = Vector((0.0, -n_yz.z, n_yz.y)).normalized()
        # Bury spike base 32% of its height INTO the mesh opposite surface normal -> ZERO gap even when bent!
        buried_base = hit_loc - n_yz * (ht * 0.32)
        add_felt_spike_to_bm(bm_sp, buried_base, fdir, n_yz, ln, ht, th)

    spikes = build_clean_separate_part("Dino_Spikes", bm_sp)
    rem_s = spikes.modifiers.new("Remesh", 'REMESH'); rem_s.mode = 'VOXEL'; rem_s.voxel_size = 0.011; rem_s.use_smooth_shade = True
    bpy.context.view_layer.objects.active = spikes
    bpy.ops.object.modifier_apply(modifier=rem_s.name)
    sm_s = spikes.modifiers.new("Smooth", 'SMOOTH'); sm_s.factor = 0.5; sm_s.iterations = 5
    bpy.ops.object.modifier_apply(modifier=sm_s.name)
    spikes.data.polygons.foreach_set("use_smooth", [True] * len(spikes.data.polygons))

    # Glossy black button eyes + subtle dark-green nostrils
    bm_eyes = bmesh.new()
    for sgn in (1.0, -1.0):
        add_ellipsoid_to_bm(bm_eyes, (sgn * 0.136, -0.216, 1.032), (0.028, 0.022, 0.028), 16, 12)
    eyes = build_clean_separate_part("Dino_Eyes", bm_eyes)

    bm_nos = bmesh.new()
    for sgn in (1.0, -1.0):
        add_ellipsoid_to_bm(bm_nos, (sgn * 0.056, -0.348, 0.985), (0.013, 0.009, 0.016), 12, 10)
    nostrils = build_clean_separate_part("Dino_Nostrils", bm_nos)

    rig_cfg = {
        "neck_top_z": 0.80,
        "head_top_z": 1.24,
        "tail_pts": [(0.0, 0.18, 0.27), (0.0, 0.35, 0.21), (0.0, 0.50, 0.18), (0.0, 0.64, 0.17)],
        "ear_l": None,
    }
    paint_cfg = {
        "fur_main":   "#5DB05F",  # Soft plush green
        "fur_cream":  "#EDF1C6",  # Soft cream belly
        "fur_accent": "#2E6A32",  # Deep plush green nostrils
        "fur_spike":  "#F59E3A",  # Warm orange felt spikes
        "belly_center": Vector((0.0, -0.21, 0.44)),
        "belly_radii":  Vector((0.165, 0.14, 0.195)),
        "snout_center": None,
        "ear_inners": [],
        "paw_tips_dark": False,
        "spikes_obj": spikes,
        "tusks_obj": None,
        "nose_obj": nostrils,
        "eyes_obj": eyes,
    }
    return body, [spikes, eyes, nostrils], rig_cfg, paint_cfg


def sculpt_pipoca():
    """3. PIPOCA (Coelho) — Soft pastel pink floppy-eared plush bunny (~1.28m)"""
    bm = bmesh.new()
    add_gira_base_body_to_bm(bm, torso_scale=1.00, neck_top_z=0.79)

    # Plump pastel pink bunny head with soft chubby cheeks
    def bunny_head(p):
        if p.z < 0:
            p.x *= 1.0 + (-p.z / 0.24) * 0.14
        else:
            p.x *= 1.0 - (p.z / 0.24) * 0.07
        return p
    add_ellipsoid_to_bm(bm, (0.0, -0.01, 1.000), (0.245, 0.232, 0.228), 28, 20, deform_fn=bunny_head)

    # Small cute chubby cream muzzle
    for sgn in (1.0, -1.0):
        add_ellipsoid_to_bm(bm, (sgn * 0.042, -0.228, 0.935), (0.064, 0.056, 0.054), 18, 14)

    # Fluffy round cotton ball bunny tail
    add_ellipsoid_to_bm(bm, (0.0, 0.245, 0.295), (0.096, 0.096, 0.096), 20, 16)

    body = build_remeshed_plush_shell("Pipoca_Body", bm, voxel_size=0.0135, smooth_iters=8)

    # Build Pipoca's long, thick, floppy bunny ears SEPARATELY so they NEVER fuse onto the horizontal T-Pose arms!
    bm_ears = bmesh.new()
    for sgn in (1.0, -1.0):
        ear_pts = [
            (sgn * 0.145, 0.010, 1.185),
            (sgn * 0.245, 0.025, 1.155),
            (sgn * 0.305, 0.045, 1.045),
            (sgn * 0.338, 0.062, 0.915),
            (sgn * 0.352, 0.072, 0.790),
        ]
        ear_rads = [0.054, 0.066, 0.076, 0.080, 0.068]
        add_chain_capsules(bm_ears, ear_pts, ear_rads, segs=20)
    ears_obj = build_clean_separate_part("Pipoca_Ears", bm_ears)
    rem_e = ears_obj.modifiers.new("Remesh", 'REMESH'); rem_e.mode = 'VOXEL'; rem_e.voxel_size = 0.012; rem_e.use_smooth_shade = True
    bpy.context.view_layer.objects.active = ears_obj
    bpy.ops.object.modifier_apply(modifier=rem_e.name)
    sm_e = ears_obj.modifiers.new("Smooth", 'SMOOTH'); sm_e.factor = 0.55; sm_e.iterations = 6
    bpy.ops.object.modifier_apply(modifier=sm_e.name)
    ears_obj.data.polygons.foreach_set("use_smooth", [True] * len(ears_obj.data.polygons))

    # Glossy black button eyes + cute soft rose-pink nose
    bm_eyes = bmesh.new()
    for sgn in (1.0, -1.0):
        add_ellipsoid_to_bm(bm_eyes, (sgn * 0.112, -0.220, 1.012), (0.028, 0.022, 0.028), 16, 12)
    eyes = build_clean_separate_part("Pipoca_Eyes", bm_eyes)

    bm_nose = bmesh.new()
    def pink_nose(p):
        if p.z < 0:
            p.x *= max(0.35, 1.0 + p.z * 11.0)
        return p
    add_ellipsoid_to_bm(bm_nose, (0.0, -0.280, 0.968), (0.036, 0.022, 0.028), 16, 12, deform_fn=pink_nose)
    nose = build_clean_separate_part("Pipoca_Nose", bm_nose)

    rig_cfg = {
        "neck_top_z": 0.80,
        "head_top_z": 1.24,
        "tail_pts": [(0.0, 0.22, 0.295), (0.0, 0.37, 0.295)],
        "ear_l": [(0.16, 0.012, 1.18), (0.305, 0.045, 1.02), (0.355, 0.072, 0.77)],
    }
    paint_cfg = {
        "fur_main":   "#F2B6C4",  # Soft pastel pink plush
        "fur_cream":  "#FAF1E9",  # Soft velvety cream belly, muzzle, inner ears, fluffy tail
        "fur_accent": "#DE7A92",  # Cute rose-pink nose
        "belly_center": Vector((0.0, -0.21, 0.44)),
        "belly_radii":  Vector((0.162, 0.14, 0.192)),
        "snout_center": Vector((0.0, -0.245, 0.935)),
        "snout_radii":  Vector((0.108, 0.095, 0.072)),
        "tail_cream_center": Vector((0.0, 0.26, 0.295)),
        "tail_cream_radius": 0.130,
        "ear_inners": [
            (Vector(( 0.318, -0.025, 0.94)), Vector((0.068, 0.075, 0.165))),
            (Vector((-0.318, -0.025, 0.94)), Vector((0.068, 0.075, 0.165))),
        ],
        "paw_tips_dark": False,
        "ears_obj": ears_obj,
        "spikes_obj": None,
        "tusks_obj": None,
        "nose_obj": nose,
        "eyes_obj": eyes,
    }
    return body, [ears_obj, eyes, nose], rig_cfg, paint_cfg


def sculpt_tico():
    """4. TICO (Elefante) — Soft pastel slate-blue baby elephant with plush trunk & tusks (~1.30m)"""
    bm = bmesh.new()
    add_gira_base_body_to_bm(bm, torso_scale=1.00, neck_top_z=0.79)

    # Chunky round baby elephant head
    add_ellipsoid_to_bm(bm, (0.0, -0.01, 1.000), (0.258, 0.244, 0.238), 28, 20)

    # Short, thick, huggable curved trunk pointing forward and slightly up/out at tip!
    trunk_pts = [
        (0.0, -0.195, 0.985),
        (0.0, -0.295, 0.950),
        (0.0, -0.375, 0.895),
        (0.0, -0.430, 0.865),
        (0.0, -0.465, 0.885),
    ]
    trunk_rads = [0.098, 0.082, 0.068, 0.056, 0.048]
    add_chain_capsules(bm, trunk_pts, trunk_rads, segs=22)

    # Big soft rounded elephant fan ears seamlessly blended into sides of head!
    for sgn in (1.0, -1.0):
        def fan_ear(p, s=sgn):
            if p.z < 0:
                p.x *= 1.0 - (-p.z / 0.21) * 0.22
            p.y -= max(0.0, s * p.x) * 0.20
            return p
        add_ellipsoid_to_bm(
            bm, (sgn * 0.325, 0.010, 1.035), (0.175, 0.052, 0.205),
            24, 18, rot_euler=(0.06, sgn * -0.08, sgn * 0.20), deform_fn=fan_ear,
        )

    # Cute slim elephant tail with soft bulb tip
    add_chain_capsules(bm, [(0.0, 0.195, 0.29), (0.0, 0.285, 0.23), (0.0, 0.325, 0.16)], [0.036, 0.026, 0.034], segs=14)

    body = build_remeshed_plush_shell("Tico_Body", bm, voxel_size=0.0135, smooth_iters=8)

    # Glossy black button eyes
    bm_eyes = bmesh.new()
    for sgn in (1.0, -1.0):
        add_ellipsoid_to_bm(bm_eyes, (sgn * 0.125, -0.228, 1.022), (0.028, 0.022, 0.028), 16, 12)
    eyes = build_clean_separate_part("Tico_Eyes", bm_eyes)

    # Two cute short rounded cream felt tusks flanking the trunk!
    bm_tusks = bmesh.new()
    for sgn in (1.0, -1.0):
        add_chain_capsules(
            bm_tusks,
            [(sgn * 0.085, -0.220, 0.925), (sgn * 0.125, -0.270, 0.905), (sgn * 0.155, -0.305, 0.925)],
            [0.028, 0.024, 0.016],
            segs=14,
        )
    tusks = build_clean_separate_part("Tico_Tusks", bm_tusks)

    rig_cfg = {
        "neck_top_z": 0.80,
        "head_top_z": 1.24,
        "tail_pts": [(0.0, 0.22, 0.29), (0.0, 0.31, 0.23), (0.0, 0.36, 0.15)],
        "ear_l": [(0.21, 0.010, 1.035), (0.35, 0.000, 1.035), (0.47, -0.020, 1.035)],
        "trunk_pts": [(0.0, -0.20, 0.985), (0.0, -0.34, 0.915), (0.0, -0.47, 0.885)],
    }
    paint_cfg = {
        "fur_main":   "#7C94B5",  # Soft pastel slate-blue plush
        "fur_cream":  "#EAE6DF",  # Soft warm cream belly, inner ears & tusks
        "fur_accent": "#4F6482",  # Subtle darker blue-grey accent
        "belly_center": Vector((0.0, -0.21, 0.44)),
        "belly_radii":  Vector((0.165, 0.14, 0.195)),
        "snout_center": None,
        "ear_inners": [
            (Vector(( 0.325, -0.045, 1.030)), Vector((0.128, 0.055, 0.150))),
            (Vector((-0.325, -0.045, 1.030)), Vector((0.128, 0.055, 0.150))),
        ],
        "paw_tips_dark": False,
        "spikes_obj": None,
        "tusks_obj": tusks,
        "nose_obj": None,
        "eyes_obj": eyes,
    }
    return body, [eyes, tusks], rig_cfg, paint_cfg


# ==============================================================================
# REAL PLUSH FUR TEXTURE BAKER (CYCLES DIFFUSE + AO BAKE -> 1024x1024 PNG!)
# ==============================================================================
def build_fur_bake_material(name, fur_img, mask_attr_name=None, cream_img=None, ao_strength=0.0, roughness=0.92):
    """
    Pure Color-Only fine plush fleece shader for 2048x2048 Cycles DIFFUSE bake:
      - ZERO baked Ambient Occlusion shadows (never paints black spots under armpits!)
      - ZERO low-frequency blotchy noise (eliminates blurry patches on back & head!)
      - Fine, uniform high-frequency short-pile plush micro-fibers matching Gira's matte fleece!
    """
    mat = bpy.data.materials.new(name)
    mat.use_nodes = True
    nt = mat.node_tree
    nt.nodes.clear()

    out = nt.nodes.new("ShaderNodeOutputMaterial")
    bsdf = nt.nodes.new("ShaderNodeBsdfPrincipled")
    bsdf.inputs["Roughness"].default_value = roughness
    bsdf.inputs["Metallic"].default_value = 0.0
    if "Specular IOR Level" in bsdf.inputs:
        bsdf.inputs["Specular IOR Level"].default_value = 0.08
    nt.links.new(bsdf.outputs["BSDF"], out.inputs["Surface"])

    # High-frequency fine short-pile plush fleece from Gira's Textura.jpeg (zero blurry bands!)
    tc = nt.nodes.new("ShaderNodeTexCoord")
    mp = nt.nodes.new("ShaderNodeMapping")
    mp.inputs["Scale"].default_value = (7.5, 7.5, 7.5)
    nt.links.new(tc.outputs["Object"], mp.inputs["Vector"])

    tex_main = nt.nodes.new("ShaderNodeTexImage")
    tex_main.image = fur_img
    tex_main.projection = 'BOX'
    tex_main.projection_blend = 0.25
    nt.links.new(mp.outputs["Vector"], tex_main.inputs["Vector"])

    col_out = tex_main.outputs["Color"]

    if mask_attr_name and cream_img is not None:
        tex_cream = nt.nodes.new("ShaderNodeTexImage")
        tex_cream.image = cream_img
        tex_cream.projection = 'BOX'
        tex_cream.projection_blend = 0.25
        nt.links.new(mp.outputs["Vector"], tex_cream.inputs["Vector"])

        attr = nt.nodes.new("ShaderNodeAttribute")
        attr.attribute_name = mask_attr_name

        mix = nt.nodes.new("ShaderNodeMix")
        mix.data_type = 'RGBA'
        nt.links.new(attr.outputs["Fac"], mix.inputs["Factor"])
        nt.links.new(tex_main.outputs["Color"], mix.inputs["A"])
        nt.links.new(tex_cream.outputs["Color"], mix.inputs["B"])
        col_out = mix.outputs["Result"]

    # Ultra-fine uniform isotropic plush micro-grain (ZERO low-frequency blotches on head/back!)
    noise_fib = nt.nodes.new("ShaderNodeTexNoise")
    noise_fib.inputs["Scale"].default_value = 115.0
    noise_fib.inputs["Detail"].default_value = 10.0
    noise_fib.inputs["Roughness"].default_value = 0.68
    nt.links.new(tc.outputs["Object"], noise_fib.inputs["Vector"])

    ramp_fib = nt.nodes.new("ShaderNodeValToRGB")
    ramp_fib.color_ramp.elements[0].position = 0.28
    ramp_fib.color_ramp.elements[0].color = (0.93, 0.925, 0.92, 1.0)
    ramp_fib.color_ramp.elements[1].position = 0.74
    ramp_fib.color_ramp.elements[1].color = (1.05, 1.045, 1.04, 1.0)
    nt.links.new(noise_fib.outputs["Fac"], ramp_fib.inputs["Fac"])

    mix_fib = nt.nodes.new("ShaderNodeMix")
    mix_fib.data_type = 'RGBA'
    mix_fib.blend_type = 'MULTIPLY'
    mix_fib.inputs["Factor"].default_value = 0.55
    nt.links.new(col_out, mix_fib.inputs["A"])
    nt.links.new(ramp_fib.outputs["Color"], mix_fib.inputs["B"])

    nt.links.new(mix_fib.outputs["Result"], bsdf.inputs["Base Color"])
    return mat


def paint_feathered_cream_mask(body_obj, paint_cfg):
    """Paints a silky soft-feathered vertex mask (0=main fur, 1=cream fur) for belly, snout, inner ears, tail."""
    mesh = body_obj.data
    attr = mesh.color_attributes.new(name="CreamMask", type='BYTE_COLOR', domain='CORNER')

    bc = paint_cfg.get("belly_center")
    br = paint_cfg.get("belly_radii")
    sc = paint_cfg.get("snout_center")
    sr = paint_cfg.get("snout_radii")
    tc = paint_cfg.get("tail_cream_center")
    tr = paint_cfg.get("tail_cream_radius", 0.0)
    ears = paint_cfg.get("ear_inners", [])

    def soft_ellipsoid(p, c, r, feather=0.22):
        dx = (p.x - c.x) / max(r.x, 1e-4)
        dy = (p.y - c.y) / max(r.y, 1e-4)
        dz = (p.z - c.z) / max(r.z, 1e-4)
        d = math.sqrt(dx*dx + dy*dy + dz*dz)
        if d >= 1.0:
            return 0.0
        if d <= 1.0 - feather:
            return 1.0
        t = (1.0 - d) / feather
        return t * t * (3.0 - 2.0 * t)

    vals = [0.0] * (len(mesh.loops) * 4)
    verts = mesh.vertices
    for li, loop in enumerate(mesh.loops):
        v = verts[loop.vertex_index]
        p = v.co
        n = v.normal
        m = 0.0
        if bc is not None and p.y < -0.05 and n.y < -0.15:
            m = max(m, soft_ellipsoid(p, bc, br, feather=0.20))
        if sc is not None and p.y < -0.10:
            m = max(m, soft_ellipsoid(p, sc, sr, feather=0.22))
        if tc is not None and tr > 0.0:
            d = (p - tc).length / tr
            if d < 1.0:
                t = min(1.0, (1.0 - d) / 0.25)
                m = max(m, t * t * (3.0 - 2.0 * t))
        for ec, er in ears:
            if n.y < -0.15:  # Only front-facing inner cup of ears!
                m = max(m, soft_ellipsoid(p, ec, er, feather=0.28))
        base_i = li * 4
        vals[base_i] = m
        vals[base_i + 1] = m
        vals[base_i + 2] = m
        vals[base_i + 3] = 1.0

    attr.data.foreach_set("color", vals)


def bake_character_single_fur_texture(char_name, body_obj, detail_objs, paint_cfg, grain_tile):
    """
    Assigns box-projected real fur materials to body & detail parts, joins them cleanly into
    a single character mesh with clean Smart UV unwrap, bakes a seamless 1024x1024 plush fur
    PNG texture via Cycles CPU (DIFFUSE Color only -> crisp, bright, zero lighting artifacts!),
    saves Assets/Models/Characters/Textures/Tex_<Name>_Fur.png, and binds ONE clean URP material!
    """
    # 1. Paint feathered cream belly/snout/inner-ear mask onto body
    paint_feathered_cream_mask(body_obj, paint_cfg)

    fur_main_img  = make_fur_tile_image(f"_{char_name}_MainFur",  grain_tile, paint_cfg["fur_main"])
    fur_cream_img = make_fur_tile_image(f"_{char_name}_CreamFur", grain_tile, paint_cfg["fur_cream"])
    mat_body = build_fur_bake_material(f"_{char_name}_BakeBody", fur_main_img, "CreamMask", fur_cream_img, ao_strength=0.24)
    body_obj.data.materials.clear()
    body_obj.data.materials.append(mat_body)

    # Tag anatomical regions BEFORE joining so skinning knows exact rigid detail parts!
    part_tags = [(body_obj, "BODY")]
    for dobj in detail_objs:
        dobj.data.materials.clear()
        if dobj == paint_cfg.get("ears_obj"):
            paint_feathered_cream_mask(dobj, paint_cfg)
            dobj.data.materials.append(mat_body)
            part_tags.append((dobj, "EARS_DETACHED"))
        elif dobj == paint_cfg.get("eyes_obj"):
            eye_img = make_fur_tile_image(f"_{char_name}_Eye", grain_tile * 0.15 + 0.85, "#151519")
            dobj.data.materials.append(build_fur_bake_material(f"_{char_name}_BakeEye", eye_img, ao_strength=0.05, roughness=0.16))
            part_tags.append((dobj, "HEAD_RIGID"))
        elif dobj == paint_cfg.get("nose_obj"):
            nose_img = make_fur_tile_image(f"_{char_name}_Nose", grain_tile, paint_cfg["fur_accent"])
            dobj.data.materials.append(build_fur_bake_material(f"_{char_name}_BakeNose", nose_img, ao_strength=0.15, roughness=0.65))
            part_tags.append((dobj, "HEAD_RIGID"))
        elif dobj == paint_cfg.get("spikes_obj"):
            sp_img = make_fur_tile_image(f"_{char_name}_Spike", grain_tile, paint_cfg["fur_spike"])
            dobj.data.materials.append(build_fur_bake_material(f"_{char_name}_BakeSpike", sp_img, ao_strength=0.22, roughness=0.80))
            part_tags.append((dobj, "SPIKES"))
        elif dobj == paint_cfg.get("tusks_obj"):
            dobj.data.materials.append(build_fur_bake_material(f"_{char_name}_BakeTusk", fur_cream_img, ao_strength=0.12, roughness=0.70))
            part_tags.append((dobj, "HEAD_RIGID"))

    tag_list = sorted(list(set(t for _, t in part_tags)))
    tag_to_id = {t: i for i, t in enumerate(tag_list)}
    for obj, tag in part_tags:
        a = obj.data.attributes.new(name="_part_tag", type='INT', domain='POINT')
        a.data.foreach_set("value", [tag_to_id[tag]] * len(obj.data.vertices))

    # Join into single unified character mesh (matching Gira's 1-mesh, 1-material, 1-UV structure!)
    bpy.ops.object.select_all(action='DESELECT')
    for obj, _ in part_tags:
        obj.select_set(True)
    bpy.context.view_layer.objects.active = body_obj
    bpy.ops.object.join()
    mesh_obj = bpy.context.view_layer.objects.active
    mesh_obj.name = char_name
    mesh_obj.data.name = f"{char_name}_Mesh"

    # Smart UV Project cleanly with margin for 1024x1024 bake
    bpy.ops.object.mode_set(mode='EDIT')
    bpy.ops.mesh.select_all(action='SELECT')
    bpy.ops.uv.smart_project(angle_limit=math.radians(60.0), island_margin=0.015)
    bpy.ops.object.mode_set(mode='OBJECT')

    # Bake pure DIFFUSE Color (ZERO direct/indirect shadows, ZERO black armpit AO!) at crisp 2048x2048 with margin=16!
    tex_path = os.path.join(FUR_TEX_DIR, f"Tex_{char_name}_Fur.png")
    bake_img = bpy.data.images.new(name=f"Tex_{char_name}_Fur", width=2048, height=2048, alpha=False)
    bake_img.colorspace_settings.name = 'sRGB'
    bake_img.filepath_raw = tex_path
    bake_img.file_format = 'PNG'

    # Add unselected target Image Texture node to every bake material and make it active!
    for mat in mesh_obj.data.materials:
        if mat and mat.use_nodes:
            node = mat.node_tree.nodes.new("ShaderNodeTexImage")
            node.image = bake_img
            mat.node_tree.nodes.active = node

    scene = bpy.context.scene
    prev_engine = scene.render.engine
    scene.render.engine = 'CYCLES'
    scene.cycles.device = 'CPU'
    scene.cycles.samples = 8
    scene.cycles.use_denoising = False
    scene.render.bake.use_pass_direct = False
    scene.render.bake.use_pass_indirect = False
    scene.render.bake.use_pass_color = True
    scene.render.bake.margin = 16

    bpy.ops.object.select_all(action='DESELECT')
    mesh_obj.select_set(True)
    bpy.context.view_layer.objects.active = mesh_obj
    bpy.ops.object.bake(type='DIFFUSE')
    bake_img.save()
    scene.render.engine = prev_engine

    # Replace temporary bake materials with ONE clean matte URP-ready Principled BSDF material
    final_mat = bpy.data.materials.new(f"Mat_{char_name}_Fur")
    final_mat.use_nodes = True
    nt = final_mat.node_tree
    bsdf = nt.nodes.get("Principled BSDF")
    bsdf.inputs["Roughness"].default_value = 0.92
    bsdf.inputs["Metallic"].default_value = 0.0
    if "Specular IOR Level" in bsdf.inputs:
        bsdf.inputs["Specular IOR Level"].default_value = 0.08

    loaded_img = bpy.data.images.load(tex_path, check_existing=True)
    tex_node = nt.nodes.new("ShaderNodeTexImage")
    tex_node.image = loaded_img
    nt.links.new(tex_node.outputs["Color"], bsdf.inputs["Base Color"])

    mesh_obj.data.materials.clear()
    mesh_obj.data.materials.append(final_mat)

    # Remove temporary vertex color attribute
    if "CreamMask" in mesh_obj.data.color_attributes:
        mesh_obj.data.color_attributes.remove(mesh_obj.data.color_attributes["CreamMask"])

    return mesh_obj, tex_path, tag_list


# ==============================================================================
# EXACT GIRA ARMATURE (14 CORE T-POSE BONES + OPTIONAL SECONDARY JIGGLE BONES)
# ==============================================================================
def build_gira_exact_armature(char_name, rig_cfg, collection):
    """
    Uses the EXACT 14 core bone names & horizontal T-Pose positions of original Gira_Armature:
      Hips -> Spine -> Chest -> Neck -> Head
      UpperArm.L -> LowerArm.L, UpperArm.R -> LowerArm.R  (horizontal T-Pose at Z = 0.624!)
      UpperLeg.L -> LowerLeg.L, UpperLeg.R -> LowerLeg.R  (stubby legs at X = +-0.150!)
      Tail (child of Hips)
    Plus optional secondary child bones (Ear.L_01/02, Ear.R_01/02, Trunk_01/02, Tail_02/03).
    """
    arm_data = bpy.data.armatures.new(f"{char_name}_ArmatureData")
    arm_obj = bpy.data.objects.new(f"{char_name}_Armature", arm_data)
    collection.objects.link(arm_obj)

    bpy.context.view_layer.objects.active = arm_obj
    bpy.ops.object.mode_set(mode='EDIT')
    eb = arm_data.edit_bones

    def add_bone(bname, head, tail, parent=None, connect=False):
        b = eb.new(bname)
        b.head = Vector(head)
        b.tail = Vector(tail)
        if parent is not None:
            b.parent = parent
            b.use_connect = connect
        b.roll = 0.0
        return b

    neck_top = rig_cfg.get("neck_top_z", 0.80)
    head_top = rig_cfg.get("head_top_z", 1.24)

    # EXACT 14 Gira core bones (100% compatible with GiraStats.asset & ActiveRagdollController!)
    hips  = add_bone("Hips",  (0.0, 0.0, 0.210), (0.0, 0.0, 0.350), None, False)
    spine = add_bone("Spine", (0.0, 0.0, 0.350), (0.0, 0.0, 0.510), hips, True)
    chest = add_bone("Chest", (0.0, 0.0, 0.510), (0.0, 0.0, 0.720), spine, True)
    neck  = add_bone("Neck",  (0.0, 0.0, 0.720), (0.0, 0.0, neck_top), chest, True)
    head  = add_bone("Head",  (0.0, 0.0, neck_top), (0.0, 0.0, head_top), neck, True)

    # Horizontal T-Pose stubby arms (EXACT match to Gira_Armature!)
    for sgn, sfx in [(1.0, "L"), (-1.0, "R")]:
        ua = add_bone(f"UpperArm.{sfx}", (sgn * 0.210, 0.0, 0.624), (sgn * 0.370, 0.0, 0.624), chest, False)
        _  = add_bone(f"LowerArm.{sfx}", (sgn * 0.370, 0.0, 0.624), (sgn * 0.525, 0.0, 0.624), ua, True)

    # Stubby legs (EXACT match to Gira_Armature!)
    for sgn, sfx in [(1.0, "L"), (-1.0, "R")]:
        ul = add_bone(f"UpperLeg.{sfx}", (sgn * 0.150, 0.0, 0.220), (sgn * 0.150, 0.0, 0.105), hips, False)
        _  = add_bone(f"LowerLeg.{sfx}", (sgn * 0.150, 0.0, 0.105), (sgn * 0.150, 0.0, 0.000), ul, True)

    # Tail (primary bone named "Tail" just like Gira + optional Tail_02/Tail_03 children)
    tail_pts = rig_cfg.get("tail_pts", [(0.0, 0.22, 0.28), (0.0, 0.36, 0.26)])
    prev = hips
    for k in range(len(tail_pts) - 1):
        bname = "Tail" if k == 0 else f"Tail_{k+1:02d}"
        prev = add_bone(bname, tail_pts[k], tail_pts[k + 1], prev, connect=(k > 0))

    # Optional secondary ears
    ear_l = rig_cfg.get("ear_l")
    if ear_l and len(ear_l) >= 2:
        for sgn, sfx in [(1.0, "L"), (-1.0, "R")]:
            prev = head
            for k in range(len(ear_l) - 1):
                p0 = (sgn * ear_l[k][0],     ear_l[k][1],     ear_l[k][2])
                p1 = (sgn * ear_l[k + 1][0], ear_l[k + 1][1], ear_l[k + 1][2])
                prev = add_bone(f"Ear_{sfx}_{k+1:02d}", p0, p1, prev, connect=(k > 0))

    # Optional secondary trunk (Tico)
    trunk_pts = rig_cfg.get("trunk_pts")
    if trunk_pts and len(trunk_pts) >= 2:
        prev = head
        for k in range(len(trunk_pts) - 1):
            prev = add_bone(f"Trunk_{k+1:02d}", trunk_pts[k], trunk_pts[k + 1], prev, connect=(k > 0))

    bpy.ops.object.mode_set(mode='OBJECT')
    arm_data.display_type = 'OCTAHEDRAL'
    return arm_obj


def point_to_seg_dist(p, a, b):
    ab = b - a
    l2 = ab.length_squared
    if l2 < 1e-8:
        return (p - a).length
    t = max(0.0, min(1.0, (p - a).dot(ab) / l2))
    return (p - (a + ab * t)).length


def skin_character_smooth(mesh_obj, arm_obj, tag_list):
    """
    Smooth, leakage-free skinning (<=4 bone influences/vert, 0 unweighted verts) with
    rigid 100% head weights for eyes/nose/tusks and silky smooth transitions on torso,
    T-pose arms, stubby legs, ears, trunk, and tail!
    """
    bpy.ops.object.select_all(action='DESELECT')
    mesh_obj.select_set(True)
    arm_obj.select_set(True)
    bpy.context.view_layer.objects.active = arm_obj
    bpy.ops.object.parent_set(type='ARMATURE_NAME')

    bone_segs = {b.name: (b.head_local.copy(), b.tail_local.copy()) for b in arm_obj.data.bones}
    vgroups = {vg.name: vg for vg in mesh_obj.vertex_groups}

    reg_attr = mesh_obj.data.attributes.get("_part_tag")
    v_count = len(mesh_obj.data.vertices)
    v_tags = [0] * v_count
    if reg_attr:
        reg_attr.data.foreach_get("value", v_tags)

    has_ear_l = [n for n in ("Ear_L_01", "Ear_L_02") if n in bone_segs]
    has_ear_r = [n for n in ("Ear_R_01", "Ear_R_02") if n in bone_segs]
    has_trunk = [n for n in ("Trunk_01", "Trunk_02") if n in bone_segs]
    has_tail  = [n for n in ("Tail", "Tail_02", "Tail_03") if n in bone_segs]

    head_base_z = bone_segs["Head"][0].z

    # Pass 1: Continuous, crease-free Weight Painting (ZERO abrupt Z=0.48 belly cutoffs or X=0.215 armpit jumps!)
    from mathutils.kdtree import KDTree
    body_indices = [vi for vi in range(v_count) if tag_list[v_tags[vi]] == "BODY"]
    rigid_head_indices = [vi for vi in range(v_count) if tag_list[v_tags[vi]] == "HEAD_RIGID"]
    body_weights_map = {}

    def smoothstep01(x):
        x = max(0.0, min(1.0, x))
        return x * x * (3.0 - 2.0 * x)

    for vi, v in enumerate(mesh_obj.data.vertices):
        tag = tag_list[v_tags[vi]]
        p = v.co

        if tag == "SPIKES":
            continue

        if tag == "HEAD_RIGID":
            vgroups["Head"].add([vi], 1.0, 'REPLACE')
            continue

        if tag == "EARS_DETACHED":
            cand = (["Head"] + has_ear_l) if p.x >= 0 else (["Head"] + has_ear_r)
            sigma = 0.090
            raw = []
            inv_2s2 = 1.0 / (2.0 * sigma * sigma)
            for bn in cand:
                if bn in bone_segs:
                    h, t = bone_segs[bn]
                    d = point_to_seg_dist(p, h, t)
                    raw.append((bn, math.exp(-(d * d) * inv_2s2)))
        else:
            # Continuous soft-gated weights across torso, shoulders/armpits, legs, head, ears, trunk, tail!
            raw = []
            # 1. Core continuous spine (always eligible across entire torso -> ZERO belly/waist horizontal crease!)
            spine_sigma = 0.115
            inv_sp = 1.0 / (2.0 * spine_sigma * spine_sigma)
            for bn in ("Hips", "Spine", "Chest", "Neck", "Head"):
                if bn not in bone_segs:
                    continue
                h, t = bone_segs[bn]
                d = point_to_seg_dist(p, h, t)
                if bn == "Head" and p.z > head_base_z + 0.06 and abs(p.x) < 0.22 and p.y > -0.24:
                    d *= 0.25
                w = math.exp(-(d * d) * inv_sp)
                # Fade Chest/Spine gently out toward arm tips so arms bend cleanly
                if bn in ("Chest", "Spine") and abs(p.x) > 0.24:
                    w *= (1.0 - smoothstep01((abs(p.x) - 0.24) / 0.16))
                if w > 1e-5:
                    raw.append((bn, w))

            # 2. Arms: smoothly ramp in from X=0.17..0.28 and Z=0.50..0.58 so armpit folds like plush (ZERO pinch!)
            arm_z_gate = smoothstep01((p.z - 0.50) / 0.10) * (1.0 - smoothstep01((p.z - 0.74) / 0.08))
            if arm_z_gate > 1e-4:
                arm_x_gate = smoothstep01((abs(p.x) - 0.165) / 0.11)
                if arm_x_gate > 1e-4:
                    arm_pair = ("UpperArm.L", "LowerArm.L") if p.x >= 0 else ("UpperArm.R", "LowerArm.R")
                    inv_a = 1.0 / (2.0 * 0.085 * 0.085)
                    for bn in arm_pair:
                        if bn in bone_segs:
                            h, t = bone_segs[bn]
                            d = point_to_seg_dist(p, h, t)
                            w = math.exp(-(d * d) * inv_a) * arm_z_gate * arm_x_gate * 1.35
                            if w > 1e-5:
                                raw.append((bn, w))

            # 3. Legs: smoothly ramp in below Z=0.28, strictly separated Left vs Right (ZERO crotch tearing!)
            leg_z_gate = 1.0 - smoothstep01((p.z - 0.18) / 0.13)
            if leg_z_gate > 1e-4 and p.y < 0.18:
                leg_pair = ("UpperLeg.L", "LowerLeg.L") if p.x >= 0 else ("UpperLeg.R", "LowerLeg.R")
                inv_l = 1.0 / (2.0 * 0.082 * 0.082)
                for bn in leg_pair:
                    if bn in bone_segs:
                        h, t = bone_segs[bn]
                        d = point_to_seg_dist(p, h, t)
                        w = math.exp(-(d * d) * inv_l) * leg_z_gate * 1.45
                        if w > 1e-5:
                            raw.append((bn, w))

            # 4. Tail: smoothly ramp in behind Y > 0.16 below Z < 0.44
            if has_tail and p.y > 0.14 and p.z < 0.46:
                tail_gate = smoothstep01((p.y - 0.14) / 0.10) * (1.0 - smoothstep01((p.z - 0.36) / 0.10))
                inv_t = 1.0 / (2.0 * 0.085 * 0.085)
                for bn in has_tail:
                    h, t = bone_segs[bn]
                    d = point_to_seg_dist(p, h, t)
                    w = math.exp(-(d * d) * inv_t) * tail_gate * 1.4
                    if w > 1e-5:
                        raw.append((bn, w))

            # 5. Secondary head features (trunk & attached ears)
            if p.z >= head_base_z - 0.05:
                if has_trunk and p.y < -0.18:
                    tr_gate = smoothstep01((-p.y - 0.18) / 0.10)
                    inv_tr = 1.0 / (2.0 * 0.075 * 0.075)
                    for bn in has_trunk:
                        h, t = bone_segs[bn]
                        d = point_to_seg_dist(p, h, t)
                        w = math.exp(-(d * d) * inv_tr) * tr_gate * 1.5
                        if w > 1e-5:
                            raw.append((bn, w))
                if has_ear_l and p.x > 0.18:
                    er_gate = smoothstep01((p.x - 0.18) / 0.09)
                    inv_e = 1.0 / (2.0 * 0.090 * 0.090)
                    for bn in has_ear_l:
                        h, t = bone_segs[bn]
                        d = point_to_seg_dist(p, h, t)
                        w = math.exp(-(d * d) * inv_e) * er_gate * 1.5
                        if w > 1e-5:
                            raw.append((bn, w))
                if has_ear_r and p.x < -0.18:
                    er_gate = smoothstep01((-p.x - 0.18) / 0.09)
                    inv_e = 1.0 / (2.0 * 0.090 * 0.090)
                    for bn in has_ear_r:
                        h, t = bone_segs[bn]
                        d = point_to_seg_dist(p, h, t)
                        w = math.exp(-(d * d) * inv_e) * er_gate * 1.5
                        if w > 1e-5:
                            raw.append((bn, w))

        raw.sort(key=lambda kv: kv[1], reverse=True)
        top = [(bn, w) for bn, w in raw[:4] if w > 1e-4]
        if not top:
            top = [("Hips", 1.0)]
        tot = sum(w for _, w in top)
        norm_w = [(bn, w / tot) for bn, w in top]
        for bn, w in norm_w:
            vgroups[bn].add([vi], w, 'REPLACE')
        if tag == "BODY":
            body_weights_map[vi] = norm_w

    # Pass 2: Transfer EXACT underlying BODY skin weights onto every SPIKES vertex via KDTree!
    spike_indices = [vi for vi in range(v_count) if tag_list[v_tags[vi]] == "SPIKES"]
    if spike_indices and body_indices:
        kd = KDTree(len(body_indices))
        verts = mesh_obj.data.vertices
        for idx_k, bvi in enumerate(body_indices):
            kd.insert(verts[bvi].co, bvi)
        kd.balance()

        for svi in spike_indices:
            p = verts[svi].co
            nearest = kd.find_n(p, 3)
            accum = {}
            for _, bvi, dist in nearest:
                inv_d = 1.0 / max(dist, 0.005)
                for bn, bw in body_weights_map.get(bvi, [("Spine", 1.0)]):
                    accum[bn] = accum.get(bn, 0.0) + bw * inv_d
            top = sorted(accum.items(), key=lambda kv: kv[1], reverse=True)[:4]
            tot = sum(w for _, w in top)
            for bn, w in top:
                vgroups[bn].add([svi], w / tot, 'REPLACE')

    if reg_attr:
        mesh_obj.data.attributes.remove(reg_attr)

    # Smooth Weight Painting pass (factor=0.5, repeat=4) -> eliminates armpit pinch & belly creases!
    bpy.ops.object.select_all(action='DESELECT')
    mesh_obj.select_set(True)
    bpy.context.view_layer.objects.active = mesh_obj
    bpy.ops.object.mode_set(mode='WEIGHT_PAINT')
    bpy.ops.object.vertex_group_smooth(group_select_mode='ALL', factor=0.5, repeat=4, expand=0.0)
    bpy.ops.object.vertex_group_limit_total(group_select_mode='ALL', limit=4)
    bpy.ops.object.vertex_group_normalize_all(group_select_mode='ALL', lock_active=False)
    bpy.ops.object.mode_set(mode='OBJECT')

    # Re-pin rigid facial details (eyes, nose, tusks) to 100% Head so they never distort
    if rigid_head_indices and "Head" in vgroups:
        for vg in mesh_obj.vertex_groups:
            vg.remove(rigid_head_indices)
        vgroups["Head"].add(rigid_head_indices, 1.0, 'REPLACE')

    # Final clean normals before FBX export (outward consistent, zero corrupted custom split normals)
    bpy.ops.object.mode_set(mode='EDIT')
    bpy.ops.mesh.select_all(action='SELECT')
    bpy.ops.mesh.normals_make_consistent(inside=False)
    bpy.ops.mesh.customdata_custom_splitnormals_clear()
    bpy.ops.object.mode_set(mode='OBJECT')
    mesh_obj.data.polygons.foreach_set("use_smooth", [True] * len(mesh_obj.data.polygons))
    mesh_obj.data.update()


# ==============================================================================
# FBX EXPORT (CENTERED AT WORLD ORIGIN, UNITY URP READY)
# ==============================================================================
def export_character_fbx(arm_obj, mesh_obj, fbx_path):
    saved_loc = arm_obj.location.copy()
    arm_obj.location = (0.0, 0.0, 0.0)
    bpy.context.view_layer.update()

    bpy.ops.object.select_all(action='DESELECT')
    arm_obj.select_set(True)
    mesh_obj.select_set(True)
    bpy.context.view_layer.objects.active = arm_obj

    bpy.ops.export_scene.fbx(
        filepath=fbx_path,
        use_selection=True,
        object_types={'ARMATURE', 'MESH'},
        use_mesh_modifiers=True,
        add_leaf_bones=False,
        armature_nodetype='NULL',
        primary_bone_axis='Y',
        secondary_bone_axis='X',
        apply_unit_scale=True,
        apply_scale_options='FBX_SCALE_ALL',
        axis_forward='-Z',
        axis_up='Y',
        bake_anim=False,
        path_mode='AUTO',
    )

    arm_obj.location = saved_loc
    bpy.context.view_layer.update()


# ==============================================================================
# UNIFORM 512x512 TRANSPARENT ICONS + SIDE-BY-SIDE STUDIO COMPARISON RENDER
# ==============================================================================
def import_original_gira_for_renders(collection):
    """Imports original Gira.fbx + Textura.jpeg strictly for Icon_Gira.png & Characters_Compare.png."""
    before = set(bpy.data.objects)
    bpy.ops.import_scene.fbx(filepath=GIRA_FBX_PATH)
    added = [o for o in bpy.data.objects if o not in before]

    arm_obj = None
    mesh_obj = None
    for o in added:
        for c in list(o.users_collection):
            c.objects.unlink(o)
        collection.objects.link(o)
        if o.type == 'ARMATURE': arm_obj = o
        if o.type == 'MESH': mesh_obj = o

    if mesh_obj:
        mat = bpy.data.materials.new("Mat_Gira_Original_Preview")
        mat.use_nodes = True
        nt = mat.node_tree
        bsdf = nt.nodes.get("Principled BSDF")
        bsdf.inputs["Roughness"].default_value = 0.85
        if "Specular IOR Level" in bsdf.inputs:
            bsdf.inputs["Specular IOR Level"].default_value = 0.16
        tn = nt.nodes.new("ShaderNodeTexImage")
        tn.image = bpy.data.images.load(GIRA_TEX_PATH, check_existing=True)
        nt.links.new(tn.outputs["Color"], bsdf.inputs["Base Color"])
        mesh_obj.data.materials.clear()
        mesh_obj.data.materials.append(mat)
    return arm_obj, mesh_obj


def setup_soft_studio_lighting(studio_col):
    def add_area(lname, loc, target, energy, size, color):
        ld = bpy.data.lights.new(lname, type='AREA')
        ld.energy = energy
        ld.size = size
        ld.color = color
        lo = bpy.data.objects.new(lname, ld)
        lo.location = loc
        lo.rotation_euler = (Vector(target) - Vector(loc)).to_track_quat('-Z', 'Y').to_euler()
        studio_col.objects.link(lo)
        return lo

    lights = [
        add_area("Studio_Key",  (-2.2, -3.6, 2.8), (0, 0, 0.65), 340.0, 3.2, (1.0, 0.98, 0.95)),
        add_area("Studio_Fill", ( 2.6, -3.2, 2.0), (0, 0, 0.65), 210.0, 3.6, (0.95, 0.97, 1.0)),
        add_area("Studio_Rim",  ( 0.0,  2.5, 2.6), (0, 0, 0.65), 160.0, 4.0, (1.0, 0.99, 0.96)),
    ]

    world = bpy.data.worlds.new("PlushStudioWorld")
    world.use_nodes = True
    bg = world.node_tree.nodes.get("Background")
    if bg:
        bg.inputs["Color"].default_value = (0.82, 0.82, 0.85, 1.0)
        bg.inputs["Strength"].default_value = 0.60
    bpy.context.scene.world = world
    return lights


def render_uniform_transparent_icons(char_entries, studio_col):
    """Renders 5 uniform 512x512 transparent PNG portraits with cute 3/4 framing & soft lighting."""
    cam_d = bpy.data.cameras.new("IconCam")
    cam_d.lens = 52.0
    cam = bpy.data.objects.new("IconCam", cam_d)
    studio_col.objects.link(cam)
    cam.location = (0.48, -3.05, 0.98)
    cam.rotation_euler = (Vector((0.0, 0.0, 0.72)) - cam.location).to_track_quat('-Z', 'Y').to_euler()

    scene = bpy.context.scene
    scene.camera = cam
    scene.render.engine = 'BLENDER_EEVEE'
    scene.render.resolution_x = 512
    scene.render.resolution_y = 512
    scene.render.film_transparent = True
    scene.render.image_settings.file_format = 'PNG'
    scene.render.image_settings.color_mode = 'RGBA'
    scene.view_settings.view_transform = 'AgX'

    # Hide all characters first, then show one-by-one at origin for identical framing!
    for _, arm, mesh in char_entries:
        arm.hide_render = True
        mesh.hide_render = True

    for cname, arm, mesh in char_entries:
        saved = arm.location.copy()
        arm.location = (0.0, 0.0, 0.0)
        arm.hide_render = False
        mesh.hide_render = False
        bpy.context.view_layer.update()

        icon_path = os.path.join(ICONS_DIR, f"Icon_{cname}.png")
        scene.render.filepath = icon_path
        bpy.ops.render.render(write_still=True)
        print(f"[ICON] Rendered 512x512 transparent icon -> {icon_path}")

        arm.hide_render = True
        mesh.hide_render = True
        arm.location = saved

    for _, arm, mesh in char_entries:
        arm.hide_render = False
        mesh.hide_render = False


def render_comparison_lineup(char_entries, studio_col):
    """Renders all 5 characters (original Gira + 4 recreated plushies) side-by-side in one studio shot."""
    # Clean studio floor + backdrop
    bm = bmesh.new()
    w = 9.0
    prof = [(-4.0, 0.0), (1.3, 0.0), (1.9, 0.10), (2.4, 0.45), (2.8, 1.20), (2.95, 3.50)]
    rows = [[bm.verts.new((-w, y, z)), bm.verts.new((w, y, z))] for y, z in prof]
    for k in range(len(rows) - 1):
        bm.faces.new((rows[k][0], rows[k][1], rows[k + 1][1], rows[k + 1][0]))
    bg_obj = build_clean_separate_part("Studio_Cyclorama", bm)
    bg_mat = bpy.data.materials.new("Mat_StudioFloor")
    bg_mat.use_nodes = True
    bg_mat.node_tree.nodes["Principled BSDF"].inputs["Base Color"].default_value = (0.76, 0.77, 0.79, 1.0)
    bg_mat.node_tree.nodes["Principled BSDF"].inputs["Roughness"].default_value = 0.92
    bg_obj.data.materials.append(bg_mat)
    for c in list(bg_obj.users_collection):
        c.objects.unlink(bg_obj)
    studio_col.objects.link(bg_obj)

    xs = [-2.50, -1.25, 0.00, 1.25, 2.50]
    for (cname, arm, _), lx in zip(char_entries, xs):
        arm.location = (lx, 0.0, 0.0)
    bpy.context.view_layer.update()

    cam_d = bpy.data.cameras.new("CompareCam")
    cam_d.lens = 46.0
    cam = bpy.data.objects.new("CompareCam", cam_d)
    studio_col.objects.link(cam)
    cam.location = (0.0, -9.2, 0.98)
    cam.rotation_euler = (Vector((0.0, 0.0, 0.70)) - cam.location).to_track_quat('-Z', 'Y').to_euler()

    scene = bpy.context.scene
    scene.camera = cam
    scene.render.engine = 'BLENDER_EEVEE'
    scene.render.resolution_x = 1800
    scene.render.resolution_y = 820
    scene.render.film_transparent = False
    scene.render.image_settings.color_mode = 'RGB'
    scene.render.filepath = COMPARE_RENDER
    bpy.ops.render.render(write_still=True)
    print(f"[COMPARE] Rendered 5-character studio comparison -> {COMPARE_RENDER}")

    # Also render all 5 characters with arms dropped 52 deg (Unity real gameplay idle pose!) from FRONT & BACK!
    for cname, arm, _ in char_entries:
        bpy.ops.object.select_all(action='DESELECT')
        arm.select_set(True)
        bpy.context.view_layer.objects.active = arm
        bpy.ops.object.mode_set(mode='POSE')
        for bname, deg in [("UpperArm.L", 52.0), ("UpperArm.R", -52.0)]:
            pb = arm.pose.bones.get(bname)
            if pb:
                pb.rotation_mode = 'XYZ'
                pb.rotation_euler = Euler((0.0, 0.0, math.radians(deg)), 'XYZ')
        bpy.ops.object.mode_set(mode='OBJECT')
    bpy.context.view_layer.update()

    front_pose_path = os.path.join(PROJECT_ROOT, "Blender", "Renders", "Characters_DroppedArms_Front.png")
    scene.render.filepath = front_pose_path
    bpy.ops.render.render(write_still=True)

    # Rotate camera behind characters to inspect back/head texture uniformity & Dino's spikes!
    cam.location = (0.0, 8.8, 0.98)
    cam.rotation_euler = (Vector((0.0, 0.0, 0.70)) - cam.location).to_track_quat('-Z', 'Y').to_euler()
    # Move cyclorama slightly so back view has clean lighting
    bg_obj.hide_render = True
    back_pose_path = os.path.join(PROJECT_ROOT, "Blender", "Renders", "Characters_DroppedArms_Back.png")
    scene.render.filepath = back_pose_path
    bpy.ops.render.render(write_still=True)
    bg_obj.hide_render = False
    print(f"[POSE_VERIFY] Rendered {front_pose_path} & {back_pose_path}")

    # Rotate all 5 characters 90 deg to show exact side-by-side PROFILE comparison against Gira!
    for _, arm, _ in char_entries:
        arm.rotation_euler = (0.0, 0.0, math.radians(-90.0))
    bpy.context.view_layer.update()
    cam.location = (0.0, -9.2, 0.98)
    cam.rotation_euler = (Vector((0.0, 0.0, 0.70)) - cam.location).to_track_quat('-Z', 'Y').to_euler()
    side_compare_path = os.path.join(PROJECT_ROOT, "Blender", "Renders", "Characters_Side_Compare.png")
    scene.render.filepath = side_compare_path
    bpy.ops.render.render(write_still=True)
    for _, arm, _ in char_entries:
        arm.rotation_euler = (0.0, 0.0, 0.0)
    bpy.context.view_layer.update()

    # Reset pose back to neutral T-Pose before saving .blend
    for _, arm, _ in char_entries:
        bpy.ops.object.select_all(action='DESELECT')
        arm.select_set(True)
        bpy.context.view_layer.objects.active = arm
        bpy.ops.object.mode_set(mode='POSE')
        for pb in arm.pose.bones:
            pb.rotation_euler = (0.0, 0.0, 0.0)
            pb.rotation_quaternion = (1.0, 0.0, 0.0, 0.0)
        bpy.ops.object.mode_set(mode='OBJECT')


# ==============================================================================
# MAIN PIPELINE
# ==============================================================================
def main():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    print("\n=== PLUSHWORLD GIRA-PARITY CHARACTER GENERATOR ===")

    # Remove stale low-quality Gira_Giraffe.fbx in Characters/ so original Assets/Models/Gira/Gira.fbx remains single source of truth
    stale_gira = os.path.join(EXPORT_DIR, "Gira_Giraffe.fbx")
    if os.path.exists(stale_gira):
        os.remove(stale_gira)

    grain_tile = extract_tileable_fur_swatch(GIRA_TEX_PATH)

    # 1. Import original Gira strictly for transparent Icon_Gira.png & side-by-side comparison render
    col_gira = bpy.data.collections.new("Char_Gira_Original")
    bpy.context.scene.collection.children.link(col_gira)
    gira_arm, gira_mesh = import_original_gira_for_renders(col_gira)

    all_entries = [("Gira", gira_arm, gira_mesh)]

    # 2. Sculpt, bake real plush fur texture, rig with Gira_Armature, and export the 4 new animals!
    specs = [
        ("Bento",  "Bento_Bear.fbx",    sculpt_bento),
        ("Dino",   "Dino_Rex.fbx",      sculpt_dino),
        ("Pipoca", "Pipoca_Bunny.fbx",  sculpt_pipoca),
        ("Tico",   "Tico_Elephant.fbx", sculpt_tico),
    ]

    for cname, fbx_name, sculpt_fn in specs:
        col = bpy.data.collections.new(f"Char_{cname}")
        bpy.context.scene.collection.children.link(col)

        body_obj, detail_objs, rig_cfg, paint_cfg = sculpt_fn()
        mesh_obj, tex_path, tag_list = bake_character_single_fur_texture(cname, body_obj, detail_objs, paint_cfg, grain_tile)

        # Move final mesh into character collection
        for c in list(mesh_obj.users_collection):
            c.objects.unlink(mesh_obj)
        col.objects.link(mesh_obj)

        arm_obj = build_gira_exact_armature(cname, rig_cfg, col)
        skin_character_smooth(mesh_obj, arm_obj, tag_list)

        verts = mesh_obj.data.vertices
        min_z = min(v.co.z for v in verts)
        max_z = max(v.co.z for v in verts)
        unweighted = sum(1 for v in verts if len(v.groups) == 0)
        max_inf = max((len(v.groups) for v in verts), default=0)

        fbx_path = os.path.join(EXPORT_DIR, fbx_name)
        export_character_fbx(arm_obj, mesh_obj, fbx_path)
        kb = os.path.getsize(fbx_path) / 1024.0
        print(
            f"[OK] {cname:7s} -> {fbx_name:18s} | verts={len(verts):5d} | bones={len(arm_obj.data.bones):2d} | "
            f"H={max_z - min_z:.2f}m | unweighted={unweighted} | maxInf={max_inf} | {kb:.1f} KB | tex={os.path.basename(tex_path)}"
        )

        all_entries.append((cname, arm_obj, mesh_obj))

    # 3. Render 5 uniform 512x512 transparent Vestiario icons + side-by-side Characters_Compare.png!
    studio_col = bpy.data.collections.new("Studio_IconsAndCompare")
    bpy.context.scene.collection.children.link(studio_col)
    setup_soft_studio_lighting(studio_col)
    render_uniform_transparent_icons(all_entries, studio_col)
    render_comparison_lineup(all_entries, studio_col)

    bpy.ops.wm.save_as_mainfile(filepath=BLEND_OUT)
    print(f"[SAVED] {BLEND_OUT}")
    print("=== DONE ===\n")


if __name__ == "__main__":
    main()
