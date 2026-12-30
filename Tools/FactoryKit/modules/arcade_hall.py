"""
Arcade_Backdrop_Kit — Low-Poly Stylized 90s Retro Arcade Hall Backdrop Assets
=============================================================================
Puramente visual (Backdrop otimizado para Unity URP — sem Colliders/Rigidbodies).
Todos os assets têm Bevel suave, Shade Auto Smooth, normais para fora, UVs limpos,
Scale=(1,1,1) e materiais Principled BSDF com Emissive pronto para URP Bloom.

Exportados para: Assets/Models/PlushWorldKit/ArcadeHall/
"""

import math
import os
import random
import bpy
import numpy as np
from mathutils import Vector
from .kit_core import MeshBuilder, get_material


# ---------------------------------------------------------------------------
# Procedural Tileable 90s Retro Arcade Carpet Texture (1024x1024 PNG)
# ---------------------------------------------------------------------------

def ensure_arcade_carpet_texture(project_root: str):
    """
    Generate a crisp tileable 1024x1024 90s arcade carpet texture PNG
    (dark indigo #231E38 base + colorful stars, hollow triangles, zig-zags,
    and confetti dots in cyan, yellow, pink, and mint green) and bind it to
    Mat_ArcadeCarpet90s for both Blender EEVEE and Unity URP.
    """
    tex_dir = os.path.join(project_root, "Assets", "Textures", "ArcadeHall")
    os.makedirs(tex_dir, exist_ok=True)
    tex_path = os.path.join(tex_dir, "Arcade_Carpet_90s.png")

    size = 1024
    rng = random.Random(1994)

    # Dark indigo-purple base (#231E38) with subtle fabric grain
    buf = np.zeros((size, size, 4), dtype=np.float32)
    base_rgb = np.array([0x23 / 255.0, 0x1E / 255.0, 0x38 / 255.0], dtype=np.float32)
    np_rng = np.random.default_rng(1994)
    grain = np_rng.uniform(-0.018, 0.018, size=(size, size, 1)).astype(np.float32)
    buf[:, :, :3] = np.clip(base_rgb + grain, 0.0, 1.0)
    buf[:, :, 3] = 1.0

    palette = [
        (0.24, 0.88, 1.00),  # Cyan
        (1.00, 0.86, 0.24),  # Yellow
        (1.00, 0.36, 0.68),  # Hot Pink
        (0.32, 0.94, 0.56),  # Mint Green
        (0.72, 0.44, 1.00),  # Neon Purple
        (1.00, 0.56, 0.28),  # Warm Orange
    ]

    def paint_disk(cx, cy, r, col):
        ir = int(math.ceil(r))
        ys = np.arange(-ir, ir + 1)
        xs = np.arange(-ir, ir + 1)
        gx, gy = np.meshgrid(xs, ys)
        mask = (gx * gx + gy * gy) <= (r * r)
        py = (int(cy) + gy[mask]) % size
        px = (int(cx) + gx[mask]) % size
        buf[py, px, 0] = col[0]
        buf[py, px, 1] = col[1]
        buf[py, px, 2] = col[2]

    def paint_segment(x0, y0, x1, y1, thick, col):
        steps = max(4, int(math.hypot(x1 - x0, y1 - y0) * 1.4))
        for s in range(steps + 1):
            t = s / steps
            paint_disk(x0 + (x1 - x0) * t, y0 + (y1 - y0) * t, thick, col)

    def paint_star(cx, cy, r_out, r_in, rot, col):
        pts = []
        for i in range(10):
            a = rot + i * (math.pi / 5.0)
            r = r_out if i % 2 == 0 else r_in
            pts.append((cx + r * math.cos(a), cy + r * math.sin(a)))
        # Fill star using bounding box point-in-polygon
        ir = int(math.ceil(r_out)) + 1
        xs = np.arange(-ir, ir + 1)
        ys = np.arange(-ir, ir + 1)
        gx, gy = np.meshgrid(xs, ys)
        px_f = cx + gx
        py_f = cy + gy
        inside = np.zeros(gx.shape, dtype=bool)
        n = len(pts)
        for i in range(n):
            x1, y1 = pts[i]
            x2, y2 = pts[(i + 1) % n]
            cond = ((y1 > py_f) != (y2 > py_f)) & (
                px_f < (x2 - x1) * (py_f - y1) / ((y2 - y1) + 1e-9) + x1
            )
            inside ^= cond
        py = (int(cy) + gy[inside]) % size
        px = (int(cx) + gx[inside]) % size
        buf[py, px, 0] = col[0]
        buf[py, px, 1] = col[1]
        buf[py, px, 2] = col[2]

    # Distribute 90s retro motifs across a jittered 6x6 grid (zero clumping, seamless wrap)
    grid_n = 6
    cell = size / grid_n
    for gy_i in range(grid_n):
        for gx_i in range(grid_n):
            cx = (gx_i + rng.uniform(0.22, 0.78)) * cell
            cy = (gy_i + rng.uniform(0.22, 0.78)) * cell
            col = palette[(gx_i * 3 + gy_i * 5 + rng.randint(0, 2)) % len(palette)]
            kind = (gx_i + gy_i) % 3
            rot = rng.uniform(0.0, math.tau)

            if kind == 0:
                # 5-point retro arcade star
                paint_star(cx, cy, rng.uniform(24, 34), rng.uniform(11, 16), rot, col)
            elif kind == 1:
                # Hollow neon triangle
                r = rng.uniform(26, 36)
                tri = [(cx + r * math.cos(rot + k * math.tau / 3), cy + r * math.sin(rot + k * math.tau / 3)) for k in range(3)]
                for k in range(3):
                    paint_segment(tri[k][0], tri[k][1], tri[(k + 1) % 3][0], tri[(k + 1) % 3][1], 4.5, col)
            else:
                # 90s zig-zag lightning squiggle
                zpts = []
                ca, sa = math.cos(rot), math.sin(rot)
                for k in range(5):
                    lx = (k - 2.0) * 16.0
                    ly = 11.0 if k % 2 == 0 else -11.0
                    zpts.append((cx + lx * ca - ly * sa, cy + lx * sa + ly * ca))
                for k in range(4):
                    paint_segment(zpts[k][0], zpts[k][1], zpts[k + 1][0], zpts[k + 1][1], 4.2, col)

    # Extra scattered small confetti dots & mini diamonds
    for _ in range(95):
        dx = rng.uniform(0, size)
        dy = rng.uniform(0, size)
        col = rng.choice(palette)
        paint_disk(dx, dy, rng.uniform(4.0, 8.5), col)

    # Write PNG via Blender image API so zero external libraries (PIL) needed!
    img = bpy.data.images.get("Arcade_Carpet_90s.png")
    if img is None:
        img = bpy.data.images.new("Arcade_Carpet_90s.png", width=size, height=size, alpha=True)
    else:
        img.scale(size, size)
    img.pixels.foreach_set(buf.ravel())
    img.filepath_raw = tex_path
    img.file_format = "PNG"
    img.save()
    try:
        img.pack()
    except Exception:
        pass

    # Bind image texture to Mat_ArcadeCarpet90s Principled BSDF
    mat = get_material("Mat_ArcadeCarpet90s")
    if mat.node_tree is None:
        mat.use_nodes = True
    nodes = mat.node_tree.nodes
    links = mat.node_tree.links
    bsdf = nodes.get("Principled BSDF")
    if bsdf is not None:
        tex_node = nodes.get("Carpet_Tex")
        if tex_node is None:
            tex_node = nodes.new(type="ShaderNodeTexImage")
            tex_node.name = "Carpet_Tex"
            tex_node.location = (-320, 300)
        tex_node.image = img
        links.new(tex_node.outputs["Color"], bsdf.inputs["Base Color"])
        bsdf.inputs["Roughness"].default_value = 0.86
        bsdf.inputs["Metallic"].default_value = 0.0

    return tex_path


# ---------------------------------------------------------------------------
# 1. Room Structure Assets
# ---------------------------------------------------------------------------

def build_arcade_carpet_floor(collection, location=(0.0, 0.0, 0.0)):
    """8m x 8m seamless tiled 90s retro arcade carpet floor slab. Pivot: top-center (0,0,0)."""
    mb = MeshBuilder("Arcade_Carpet_Floor")
    mb.add_box(size=(8.0, 8.0, 0.24), center=(0.0, 0.0, -0.12), mat="Mat_ArcadeCarpet90s", bevel=0.01, segments=1)
    obj = mb.finalize(collection, location=location)
    # Scale UVs so each 1024px pattern repeats cleanly every ~3.2m (matches 90s arcade scale!)
    uv_layer = obj.data.uv_layers.active
    if uv_layer:
        for loop in uv_layer.data:
            loop.uv = (loop.uv[0] * 0.32, loop.uv[1] * 0.32)
    return obj


def build_arcade_wall_panel(collection, location=(0.0, 0.0, 0.0)):
    """
    8m W x 14m H deep purple arcade wall (#3B254D) with dark skirting board and
    3 luminous pastel horizontal stripes (pink, white, coral) at mid-height (Z=4.2..5.5m).
    Pivot: bottom-center (0,0,0), faces -Y.
    """
    mb = MeshBuilder("Arcade_Wall_Panel")
    w, h = 8.0, 14.0
    # Main deep purple wall slab
    mb.add_box(size=(w, 0.50, h), center=(0.0, 0.25, h * 0.5), mat="Mat_ArcadeHallWall", bevel=0.02, segments=1)
    # Dark lower baseboard trim
    mb.add_box(size=(w, 0.14, 0.45), center=(0.0, -0.04, 0.225), mat="Mat_SignFaceDark", bevel=0.02, segments=1)
    # 3 crisp luminous horizontal pastel stripes across mid-height (Z = 4.35, 4.75, 5.15)
    for sz, smat in ((4.35, "Mat_ArcadeStripeCoral"), (4.75, "Mat_ArcadeStripeWhite"), (5.15, "Mat_ArcadeStripePink")):
        mb.add_box(size=(w, 0.08, 0.24), center=(0.0, -0.02, sz), mat="Mat_ArcadeHallWall", bevel=0.01, segments=1)
        mb.add_box(size=(w, 0.06, 0.18), center=(0.0, -0.05, sz), mat=smat, bevel=0.015, segments=1)
    # Upper dark soffit trim rail
    mb.add_box(size=(w, 0.24, 0.42), center=(0.0, -0.08, h - 0.22), mat="Mat_ArcadeCeilingDark", bevel=0.025, segments=1)
    return mb.finalize(collection, location=location)


def build_arcade_pillar_blue(collection, location=(0.0, 0.0, 0.0)):
    """
    Tall industrial blue structural column (#2B6A94, 14m tall) with bolted base,
    top capital collar, and cute hanging pink swallowtail arcade pennant banner!
    Pivot: bottom-center (0,0,0).
    """
    mb = MeshBuilder("Arcade_Pillar_Blue")
    h = 14.0
    # Main blue column shaft
    mb.add_box(size=(0.76, 0.76, h), center=(0.0, 0.0, h * 0.5), mat="Mat_ArcadePillarBlue", bevel=0.05, segments=2)
    # Heavy bolted base plinth
    mb.add_box(size=(1.04, 1.04, 0.42), center=(0.0, 0.0, 0.21), mat="Mat_DarkMetal", bevel=0.04, segments=2)
    mb.add_box(size=(0.92, 0.92, 0.65), center=(0.0, 0.0, 0.68), mat="Mat_ArcadePillarBlue", bevel=0.04, segments=2)
    # Upper truss mounting capital collar (at Z = 10.6..11.6m)
    mb.add_box(size=(1.02, 1.02, 0.85), center=(0.0, 0.0, 11.10), mat="Mat_ArcadePillarBlue", bevel=0.04, segments=2)

    # Hanging pink swallowtail pennant banner on the -Y side (Z = 6.8..9.6m)
    mb.add_cylinder(radius=0.04, depth=1.15, segments=10, center=(0.0, -0.52, 9.65), rot=(0.0, math.pi * 0.5, 0.0), mat="Mat_DarkMetal", bevel=0.008, bevel_segments=1)
    mb.add_box(size=(0.12, 0.24, 0.12), center=(0.0, -0.44, 9.65), mat="Mat_DarkMetal", bevel=0.015, segments=1)
    banner_pts = [
        (-0.46, 1.25),
        (0.46, 1.25),
        (0.46, -1.15),
        (0.00, -0.78),
        (-0.46, -1.15),
    ]
    mb.add_extruded_profile(banner_pts, depth=0.05, center=(0.0, -0.52, 8.40), mat="Mat_ArcadeBannerPink", bevel=0.012, bevel_segments=1, axis="Y")
    # Small yellow emblem badge on front of banner
    mb.add_cylinder(radius=0.20, depth=0.07, segments=16, center=(0.0, -0.53, 8.65), rot=(math.pi * 0.5, 0.0, 0.0), mat="Mat_ClawYellow", bevel=0.014, bevel_segments=1)

    return mb.finalize(collection, location=location)


def build_arcade_truss_blue_yellow(collection, location=(0.0, 0.0, 0.0)):
    """
    8m industrial criss-cross ceiling truss in blue (#2B6A94) and yellow (#F2B538)
    spanning X in [-4, +4]. Pivot: center (0,0,0).
    """
    mb = MeshBuilder("Arcade_Truss_BlueYellow")
    span = 8.0
    th = 1.15
    # Top & bottom horizontal yellow chords
    for sz in (-th * 0.5, th * 0.5):
        mb.add_box(size=(span, 0.42, 0.16), center=(0.0, 0.0, sz), mat="Mat_ClawYellow", bevel=0.025, segments=1)
    # Blue vertical end plates & mid posts
    num_bays = 6
    bay_w = span / num_bays
    for i in range(num_bays + 1):
        px = -span * 0.5 + i * bay_w
        mb.add_box(size=(0.14, 0.36, th), center=(px, 0.0, 0.0), mat="Mat_ArcadePillarBlue", bevel=0.02, segments=1)
    # Criss-cross X-braces inside each bay (alternating blue & yellow accents)
    diag_len = math.hypot(bay_w * 0.92, th * 0.88)
    diag_ang = math.atan2(th * 0.88, bay_w * 0.92)
    for i in range(num_bays):
        cx = -span * 0.5 + (i + 0.5) * bay_w
        mb.add_box(size=(diag_len, 0.12, 0.10), center=(cx, -0.06, 0.0), rot=(0.0, diag_ang, 0.0), mat="Mat_ArcadePillarBlue", bevel=0.015, segments=1)
        mb.add_box(size=(diag_len, 0.12, 0.10), center=(cx, 0.06, 0.0), rot=(0.0, -diag_ang, 0.0), mat="Mat_ClawYellow", bevel=0.015, segments=1)
    return mb.finalize(collection, location=location)


def build_string_lights(collection, location=(0.0, 0.0, 0.0)):
    """
    8m festive hanging arcade string lights with curved dark cable and 9 glowing
    multi-color bulbs (cyan, pink, yellow, green, orange). Pivot: center (0,0,0).
    """
    mb = MeshBuilder("String_Lights")
    span = 8.0
    sag = 0.72
    segs = 16
    bulb_mats = ("Mat_NeonPink", "Mat_NeonCyan", "Mat_NeonYellow", "Mat_NeonGreen", "Mat_NeonOrange")

    # Segmented drooping cable spanning X in [-4, +4]
    pts = []
    for i in range(segs + 1):
        t = i / segs
        x = -span * 0.5 + t * span
        z = -sag * (1.0 - (2.0 * t - 1.0) ** 2)
        pts.append(Vector((x, 0.0, z)))

    for i in range(segs):
        pa, pb = pts[i], pts[i + 1]
        mid = (pa + pb) * 0.5
        diff = pb - pa
        ang_y = -math.atan2(diff.z, diff.x)
        mb.add_box(size=(diff.length + 0.04, 0.045, 0.045), center=mid, rot=(0.0, ang_y, 0.0), mat="Mat_RubberDark", bevel=0.008, segments=1)

    # 9 glowing colorful arcade bulbs hanging from the cable
    for idx, i in enumerate(range(1, segs, 2)):
        p = pts[i]
        mb.add_cylinder(radius=0.045, depth=0.08, segments=10, center=(p.x, 0.0, p.z - 0.05), mat="Mat_DarkMetal", bevel=0.008, bevel_segments=1)
        mb.add_sphere(radius=0.125, u_segments=12, v_segments=8, center=(p.x, 0.0, p.z - 0.16), mat=bulb_mats[idx % len(bulb_mats)])

    return mb.finalize(collection, location=location)


# ---------------------------------------------------------------------------
# 2. Arcade Machines & Furniture (Low-Poly Cartoon)
# ---------------------------------------------------------------------------

def build_arcade_cabinet_upright(collection, location=(0.0, 0.0, 0.0)):
    """
    Classic upright retro arcade cabinet (base color Mat_ArcadeCabRed -> swaps cleanly
    into Red, Blue, Yellow, Purple variants) with glowing marquee, emissive CRT screen,
    joystick & buttons, and coin door. Pivot: bottom-center (0,0,0), faces -Y.
    """
    mb = MeshBuilder("Arcade_Cabinet_Upright")
    # Main body
    mb.add_box(size=(1.12, 1.04, 1.18), center=(0.0, 0.0, 0.59), mat="Mat_ArcadeCabRed", bevel=0.045, segments=2)
    mb.add_box(size=(1.12, 0.88, 1.44), center=(0.0, 0.08, 1.84), mat="Mat_ArcadeCabRed", bevel=0.045, segments=2)
    # Dark side trim strips
    for sx in (-0.56, 0.56):
        mb.add_box(size=(0.05, 0.94, 1.06), center=(sx, -0.02, 0.59), mat="Mat_DarkMetal", bevel=0.012, segments=1)
    # Control deck + 2 joysticks + 4 buttons
    mb.add_box(size=(1.16, 0.48, 0.18), center=(0.0, -0.44, 1.14), rot=(math.radians(10), 0.0, 0.0), mat="Mat_DarkMetal", bevel=0.03, segments=2)
    for jx, bmat in ((-0.30, "Mat_NeonYellow"), (0.14, "Mat_NeonCyan")):
        mb.add_cylinder(radius=0.022, depth=0.14, segments=8, center=(jx, -0.48, 1.25), mat="Mat_ChuteMetal", bevel=0.005, bevel_segments=1)
        mb.add_sphere(radius=0.052, u_segments=10, v_segments=8, center=(jx, -0.48, 1.33), mat=bmat)
    for bx, bmat in ((-0.12, "Mat_NeonPink"), (0.0, "Mat_NeonGreen"), (0.30, "Mat_NeonYellow"), (0.40, "Mat_NeonCyan")):
        mb.add_cylinder(radius=0.036, depth=0.04, segments=10, center=(bx, -0.46, 1.22), mat=bmat, bevel=0.006, bevel_segments=1)
    # Angled bezel + bright emissive CRT screen
    mb.add_box(size=(0.96, 0.16, 0.84), center=(0.0, -0.34, 1.68), rot=(math.radians(-16), 0.0, 0.0), mat="Mat_RubberDark", bevel=0.028, segments=1)
    mb.add_box(size=(0.82, 0.08, 0.68), center=(0.0, -0.39, 1.68), rot=(math.radians(-16), 0.0, 0.0), mat="Mat_ArcadeScreenGlow", bevel=0.018, segments=1)
    # Top glowing marquee header
    mb.add_box(size=(1.16, 0.40, 0.38), center=(0.0, -0.24, 2.38), mat="Mat_DarkMetal", bevel=0.03, segments=1)
    mb.add_box(size=(0.98, 0.08, 0.24), center=(0.0, -0.42, 2.38), mat="Mat_ArcadeScreenWarm", bevel=0.016, segments=1)
    # Coin door
    mb.add_box(size=(0.54, 0.08, 0.54), center=(0.0, -0.52, 0.56), mat="Mat_DarkMetal", bevel=0.018, segments=1)
    return mb.finalize(collection, location=location)


def build_arcade_pinball(collection, location=(0.0, 0.0, 0.0)):
    """
    Sloped retro pinball table on 4 sturdy legs with glowing colorful playfield,
    bumpers, and tall emissive backglass head. Pivot: bottom-center (0,0,0), faces -Y.
    """
    mb = MeshBuilder("Arcade_Pinball")
    # 4 sturdy metal legs (tall enough to seat solidly inside sloped cabinet)
    for sx in (-0.48, 0.48):
        for sy, lh in ((-0.92, 1.08), (0.82, 1.16)):
            mb.add_box(size=(0.10, 0.10, lh), center=(sx, sy, lh * 0.5), mat="Mat_ChuteMetal", bevel=0.018, segments=1)
    # Sloped purple pinball cabinet body
    tilt = math.radians(-7.0)
    mb.add_box(size=(1.16, 2.05, 0.42), center=(0.0, -0.05, 1.06), rot=(tilt, 0.0, 0.0), mat="Mat_ArcadeCabPurple", bevel=0.04, segments=2)
    # Glowing colorful playfield bed + bumpers + yellow side trim
    mb.add_box(size=(0.98, 1.86, 0.08), center=(0.0, -0.05, 1.27), rot=(tilt, 0.0, 0.0), mat="Mat_ArcadeScreenPink", bevel=0.016, segments=1)
    for bx, by, bmat in ((-0.22, 0.25, "Mat_NeonYellow"), (0.22, 0.20, "Mat_NeonCyan"), (0.0, -0.10, "Mat_NeonGreen")):
        mb.add_cylinder(radius=0.11, depth=0.10, segments=12, center=(bx, by, 1.32), rot=(tilt, 0.0, 0.0), mat=bmat, bevel=0.018, bevel_segments=1)
    # Tall upright glowing backglass scoreboard
    mb.add_box(size=(1.24, 0.36, 1.12), center=(0.0, 0.92, 1.76), mat="Mat_ArcadeCabPurple", bevel=0.04, segments=2)
    mb.add_box(size=(1.04, 0.08, 0.88), center=(0.0, 0.74, 1.78), mat="Mat_ArcadeScreenWarm", bevel=0.018, segments=1)
    return mb.finalize(collection, location=location)


def build_arcade_dance_machine(collection, location=(0.0, 0.0, 0.0)):
    """
    Dance arcade machine: glowing 4-arrow metal dance stage pad + red rear safety
    bars + tall dual-speaker monitor cabinet. Pivot: bottom-center (0,0,0), faces -Y.
    """
    mb = MeshBuilder("Arcade_DanceMachine")
    # Tall front/back monitor & speaker tower at Y = +1.05
    mb.add_box(size=(1.88, 0.88, 2.55), center=(0.0, 1.05, 1.275), mat="Mat_SignFaceDark", bevel=0.05, segments=2)
    # Glowing marquee arch & main screen
    mb.add_box(size=(1.68, 0.14, 0.36), center=(0.0, 0.62, 2.40), mat="Mat_NeonPink", bevel=0.025, segments=1)
    mb.add_box(size=(1.36, 0.10, 0.94), center=(0.0, 0.60, 1.62), mat="Mat_ArcadeScreenGlow", bevel=0.02, segments=1)
    # Dual lower glowing subwoofer rings
    for sx in (-0.48, 0.48):
        mb.add_cylinder(radius=0.28, depth=0.12, segments=16, center=(sx, 0.60, 0.56), rot=(math.pi * 0.5, 0.0, 0.0), mat="Mat_DarkMetal", bevel=0.02, bevel_segments=1)
        mb.add_torus(major_radius=0.22, minor_radius=0.032, major_segments=16, minor_segments=8, center=(sx, 0.54, 0.56), rot=(math.pi * 0.5, 0.0, 0.0), mat="Mat_NeonPink")

    # Wide low metallic dance pad extending forward (Y = -1.25 .. +0.65)
    mb.add_box(size=(1.92, 1.95, 0.18), center=(0.0, -0.32, 0.09), mat="Mat_ChuteMetal", bevel=0.03, segments=2)
    mb.add_box(size=(1.96, 1.98, 0.06), center=(0.0, -0.32, 0.05), mat="Mat_NeonCyan", bevel=0.015, segments=1)
    # 4 glowing dance arrow panels (2 pads side by side -> 4 bright arrows each!)
    for px in (-0.48, 0.48):
        for ox, oy, amat in ((0.0, 0.42, "Mat_NeonCyan"), (0.0, -0.42, "Mat_NeonPink"), (-0.34, 0.0, "Mat_NeonGreen"), (0.34, 0.0, "Mat_NeonYellow")):
            mb.add_box(size=(0.30, 0.30, 0.05), center=(px + ox, -0.32 + oy, 0.19), mat=amat, bevel=0.012, segments=1)
    # Rear red tubular safety grip bars (at Y = -1.18)
    for sx in (-0.82, -0.14, 0.14, 0.82):
        mb.add_cylinder(radius=0.036, depth=1.12, segments=10, center=(sx, -1.18, 0.68), mat="Mat_ArcadeCabRed", bevel=0.008, bevel_segments=1)
    for cx in (-0.48, 0.48):
        mb.add_cylinder(radius=0.038, depth=0.74, segments=10, center=(cx, -1.18, 1.22), rot=(0.0, math.pi * 0.5, 0.0), mat="Mat_ArcadeCabRed", bevel=0.008, bevel_segments=1)

    return mb.finalize(collection, location=location)


def build_arcade_moto_racer(collection, location=(0.0, 0.0, 0.0)):
    """
    Arcade motorcycle racing simulator: low-poly chunky red sportbike on base deck
    facing an angled glowing racing monitor. Pivot: bottom-center (0,0,0), faces -Y.
    """
    mb = MeshBuilder("Arcade_MotoRacer")
    # Shared base platform connecting bike & monitor cabinet
    mb.add_box(size=(1.28, 2.55, 0.16), center=(0.0, 0.0, 0.08), mat="Mat_DarkMetal", bevel=0.03, segments=1)
    # Front racing screen cabinet (at Y = +0.86)
    mb.add_box(size=(1.22, 0.78, 2.25), center=(0.0, 0.86, 1.24), mat="Mat_ArcadeCabBlue", bevel=0.045, segments=2)
    mb.add_box(size=(1.02, 0.10, 0.78), center=(0.0, 0.46, 1.56), mat="Mat_ArcadeScreenGlow", bevel=0.018, segments=1)
    mb.add_box(size=(1.06, 0.10, 0.28), center=(0.0, 0.46, 2.18), mat="Mat_NeonYellow", bevel=0.018, segments=1)

    # Low-poly chunky sportbike (base color Mat_ArcadeCabRed -> swappable to Blue!)
    # Front & rear chunky rubber wheels
    for wy in (-0.95, 0.10):
        mb.add_cylinder(radius=0.34, depth=0.22, segments=16, center=(0.0, wy, 0.46), rot=(0.0, math.pi * 0.5, 0.0), mat="Mat_RubberDark", bevel=0.04, bevel_segments=2)
        mb.add_cylinder(radius=0.16, depth=0.25, segments=12, center=(0.0, wy, 0.46), rot=(0.0, math.pi * 0.5, 0.0), mat="Mat_ChuteMetal", bevel=0.015, bevel_segments=1)
    # Bike chassis, fairing, fuel tank, seat & windshield
    mb.add_box(size=(0.44, 1.28, 0.42), center=(0.0, -0.44, 0.68), mat="Mat_ArcadeCabRed", bevel=0.08, segments=2)
    mb.add_box(size=(0.48, 0.62, 0.52), center=(0.0, 0.02, 0.96), rot=(math.radians(22), 0.0, 0.0), mat="Mat_ArcadeCabRed", bevel=0.08, segments=2)
    mb.add_box(size=(0.38, 0.56, 0.16), center=(0.0, -0.68, 0.92), mat="Mat_RubberDark", bevel=0.04, segments=2)
    mb.add_box(size=(0.38, 0.26, 0.28), center=(0.0, 0.16, 1.26), rot=(math.radians(32), 0.0, 0.0), mat="Mat_ClawGlass", bevel=0.02, segments=1)
    # Handlebars
    mb.add_cylinder(radius=0.032, depth=0.72, segments=10, center=(0.0, 0.04, 1.18), rot=(0.0, math.pi * 0.5, 0.0), mat="Mat_DarkMetal", bevel=0.008, bevel_segments=1)

    return mb.finalize(collection, location=location)


def build_arcade_mini_claw(collection, location=(0.0, 0.0, 0.0)):
    """
    Decorative mini claw machine (base color Mat_ArcadeCabYellow -> swaps to Blue!)
    with transparent upper showcase, glowing header, mini claw, and pastel plush pile!
    Pivot: bottom-center (0,0,0), faces -Y.
    """
    mb = MeshBuilder("Arcade_MiniClaw")
    # Lower cabinet body + prize chute slot + joystick panel
    mb.add_box(size=(1.32, 1.24, 1.12), center=(0.0, 0.0, 0.56), mat="Mat_ArcadeCabYellow", bevel=0.05, segments=2)
    mb.add_box(size=(0.46, 0.12, 0.46), center=(-0.28, -0.60, 0.44), mat="Mat_DarkMetal", bevel=0.02, segments=1)
    mb.add_box(size=(0.36, 0.16, 0.14), center=(0.28, -0.64, 0.94), mat="Mat_DarkMetal", bevel=0.02, segments=1)
    # 4 chunky upper corner posts + glowing top canopy
    for sx in (-0.58, 0.58):
        for sy in (-0.54, 0.54):
            mb.add_box(size=(0.16, 0.16, 1.56), center=(sx, sy, 1.86), mat="Mat_ArcadeCabYellow", bevel=0.025, segments=1)
    mb.add_box(size=(1.36, 1.28, 0.34), center=(0.0, 0.0, 2.74), mat="Mat_ArcadeCabYellow", bevel=0.05, segments=2)
    mb.add_box(size=(1.12, 0.08, 0.22), center=(0.0, -0.62, 2.74), mat="Mat_GlowYellowStrip", bevel=0.018, segments=1)
    # Glass showcase walls
    mb.add_box(size=(1.08, 0.04, 1.46), center=(0.0, -0.58, 1.84), mat="Mat_ClawGlass", bevel=0.005, segments=1)
    mb.add_box(size=(0.04, 1.00, 1.46), center=(-0.62, 0.0, 1.84), mat="Mat_ClawGlass", bevel=0.005, segments=1)
    mb.add_box(size=(0.04, 1.00, 1.46), center=(0.62, 0.0, 1.84), mat="Mat_ClawGlass", bevel=0.005, segments=1)
    # Mini hanging claw inside + colorful plush spheres mound on interior bed!
    mb.add_cylinder(radius=0.028, depth=0.52, segments=8, center=(0.0, 0.0, 2.34), mat="Mat_ChuteMetal", bevel=0.005, bevel_segments=1)
    mb.add_sphere(radius=0.14, u_segments=10, v_segments=8, center=(0.0, 0.0, 2.04), mat="Mat_ChuteMetal")
    plush_mats = ("Mat_PastelPink", "Mat_PastelBlue", "Mat_PastelYellow", "Mat_PastelGreen", "Mat_PastelPurple", "Mat_PastelCoral")
    for i, (px, py, pz) in enumerate((
        (-0.34, -0.20, 1.24), (0.0, -0.22, 1.26), (0.34, -0.18, 1.24),
        (-0.24, 0.16, 1.26), (0.18, 0.18, 1.25), (0.0, -0.02, 1.42),
    )):
        mb.add_sphere(radius=0.17, u_segments=10, v_segments=8, center=(px, py, pz), mat=plush_mats[i % len(plush_mats)])

    return mb.finalize(collection, location=location)


def build_arcade_skeeball_lane(collection, location=(0.0, 0.0, 0.0)):
    """
    Inclined arcade Skee-Ball lane with wooden alley, chunky side bumpers, and
    arched back target cage with glowing concentric score rings. Pivot: (0,0,0), faces -Y.
    """
    mb = MeshBuilder("Arcade_SkeeBall_Lane")
    # Base plinth & wooden alley deck (length 3.6m along Y)
    mb.add_box(size=(1.12, 3.60, 0.72), center=(0.0, 0.0, 0.36), mat="Mat_DarkMetal", bevel=0.035, segments=1)
    mb.add_box(size=(0.94, 3.30, 0.14), center=(0.0, -0.08, 0.78), rot=(math.radians(-4), 0.0, 0.0), mat="Mat_ArcadeWoodLane", bevel=0.02, segments=1)
    # Chunky yellow side bumper rails
    for sx in (-0.52, 0.52):
        mb.add_box(size=(0.14, 3.55, 0.28), center=(sx, 0.0, 0.86), mat="Mat_ClawYellow", bevel=0.025, segments=1)
    # Rear upright arched target board (at Y = +1.48) with glowing concentric score rings!
    mb.add_box(size=(1.16, 0.68, 2.55), center=(0.0, 1.48, 1.32), mat="Mat_ArcadeCabRed", bevel=0.045, segments=2)
    mb.add_box(size=(0.94, 0.14, 1.36), center=(0.0, 1.12, 1.62), rot=(math.radians(-18), 0.0, 0.0), mat="Mat_SignFaceDark", bevel=0.025, segments=1)
    for r_ring, rmat in ((0.38, "Mat_NeonOrange"), (0.25, "Mat_NeonYellow"), (0.12, "Mat_NeonCyan")):
        mb.add_torus(major_radius=r_ring, minor_radius=0.032, major_segments=20, minor_segments=8, center=(0.0, 1.08, 1.66), rot=(math.pi * 0.5 - math.radians(18), 0.0, 0.0), mat=rmat)
    # Top glowing score header
    mb.add_box(size=(0.96, 0.12, 0.26), center=(0.0, 1.12, 2.40), mat="Mat_NeonYellow", bevel=0.018, segments=1)
    return mb.finalize(collection, location=location)


def build_arcade_prize_wheel(collection, location=(0.0, 0.0, 0.0)):
    """
    Giant vertical arcade Prize Wheel on chunky stand with 12 vibrant colored
    slices, golden hub, and glowing top header. Pivot: bottom-center (0,0,0), faces -Y.
    """
    mb = MeshBuilder("Arcade_PrizeWheel")
    # Heavy stand pedestal & rear vertical pillar
    mb.add_box(size=(1.35, 0.92, 0.26), center=(0.0, 0.0, 0.13), mat="Mat_DarkMetal", bevel=0.035, segments=1)
    mb.add_box(size=(0.48, 0.42, 2.75), center=(0.0, 0.22, 1.50), mat="Mat_ArcadePillarBlue", bevel=0.04, segments=2)
    # Glowing marquee topper at Z = 2.95
    mb.add_box(size=(1.36, 0.26, 0.42), center=(0.0, 0.04, 2.98), mat="Mat_ClawYellow", bevel=0.04, segments=2)
    mb.add_box(size=(1.12, 0.10, 0.24), center=(0.0, -0.08, 2.98), mat="Mat_NeonYellow", bevel=0.016, segments=1)

    # Giant colorful 12-slice prize wheel centered at (0, -0.06, 1.72)
    wcz = 1.72
    wy = -0.06
    rot_y = (math.pi * 0.5, 0.0, 0.0)
    mb.add_cylinder(radius=0.96, depth=0.14, segments=24, center=(0.0, wy + 0.04, wcz), rot=rot_y, mat="Mat_DarkMetal", bevel=0.025, bevel_segments=1)
    mb.add_torus(major_radius=0.96, minor_radius=0.065, major_segments=28, minor_segments=10, center=(0.0, wy - 0.02, wcz), rot=rot_y, mat="Mat_ClawYellow")

    slice_mats = ("Mat_ArcadeCabRed", "Mat_ClawYellow", "Mat_NeonCyan", "Mat_ArcadeBannerPink", "Mat_NeonGreen", "Mat_ArcadeCabPurple")
    for i in range(12):
        a0 = i * (math.tau / 12) + 0.028
        a1 = (i + 1) * (math.tau / 12) - 0.028
        am = (a0 + a1) * 0.5
        r_in = 0.14
        r_out = 0.88
        pts = [
            (r_in * math.cos(a0), r_in * math.sin(a0)),
            (r_out * math.cos(a0), r_out * math.sin(a0)),
            (r_out * math.cos(am), r_out * math.sin(am)),
            (r_out * math.cos(a1), r_out * math.sin(a1)),
            (r_in * math.cos(a1), r_in * math.sin(a1)),
        ]
        mb.add_extruded_profile(pts, depth=0.08, center=(0.0, wy - 0.03, wcz), mat=slice_mats[i % len(slice_mats)], bevel=0.008, bevel_segments=1, axis="Y")

    # Central golden wheel hub + top red pointer flipper
    mb.add_cylinder(radius=0.18, depth=0.18, segments=16, center=(0.0, wy - 0.06, wcz), rot=rot_y, mat="Mat_GoldCoin", bevel=0.03, bevel_segments=2)
    mb.add_box(size=(0.12, 0.14, 0.28), center=(0.0, wy - 0.06, wcz + 0.94), mat="Mat_ArcadeCabRed", bevel=0.02, segments=1)
    return mb.finalize(collection, location=location)


def build_arcade_ticket_kiosk(collection, location=(0.0, 0.0, 0.0)):
    """Compact retro arcade ticket/token dispenser kiosk. Pivot: (0,0,0), faces -Y."""
    mb = MeshBuilder("Arcade_TicketKiosk")
    mb.add_box(size=(0.92, 0.72, 1.92), center=(0.0, 0.0, 0.96), mat="Mat_ArcadeCabBlue", bevel=0.045, segments=2)
    mb.add_box(size=(0.74, 0.08, 0.46), center=(0.0, -0.35, 1.38), mat="Mat_ArcadeScreenGlow", bevel=0.018, segments=1)
    mb.add_box(size=(0.76, 0.10, 0.20), center=(0.0, -0.36, 1.76), mat="Mat_NeonYellow", bevel=0.016, segments=1)
    mb.add_box(size=(0.56, 0.10, 0.24), center=(0.0, -0.35, 0.92), mat="Mat_DarkMetal", bevel=0.016, segments=1)
    mb.add_box(size=(0.36, 0.08, 0.30), center=(0.0, -0.35, 0.48), mat="Mat_RubberDark", bevel=0.016, segments=1)
    return mb.finalize(collection, location=location)


def build_arcade_air_hockey(collection, location=(0.0, 0.0, 0.0)):
    """Chunky blue & white Air Hockey table with glowing cyan rink trim & score arch. Pivot: (0,0,0)."""
    mb = MeshBuilder("Arcade_AirHockey")
    # 4 sturdy blue legs
    for sx in (-0.56, 0.56):
        for sy in (-1.08, 1.08):
            mb.add_box(size=(0.16, 0.16, 0.84), center=(sx, sy, 0.42), mat="Mat_ArcadePillarBlue", bevel=0.025, segments=1)
    # Table chassis + crisp white icy playfield
    mb.add_box(size=(1.42, 2.52, 0.26), center=(0.0, 0.0, 0.92), mat="Mat_ArcadeCabBlue", bevel=0.04, segments=2)
    mb.add_box(size=(1.22, 2.30, 0.06), center=(0.0, 0.0, 1.04), mat="Mat_ArcadeStripeWhite", bevel=0.012, segments=1)
    # Center red line + glowing cyan side rails + red puck & 2 mallets
    mb.add_box(size=(1.20, 0.06, 0.02), center=(0.0, 0.0, 1.075), mat="Mat_ArcadeCabRed", bevel=0.005, segments=1)
    for sx in (-0.68, 0.68):
        mb.add_box(size=(0.08, 2.42, 0.08), center=(sx, 0.0, 1.07), mat="Mat_NeonCyan", bevel=0.018, segments=1)
    for my, mmat in ((-0.78, "Mat_ArcadeCabRed"), (0.78, "Mat_ClawYellow")):
        mb.add_cylinder(radius=0.09, depth=0.07, segments=14, center=(0.08, my, 1.08), mat=mmat, bevel=0.015, bevel_segments=1)
    # Overhead digital score arch spanning the middle
    for sx in (-0.70, 0.70):
        mb.add_box(size=(0.10, 0.12, 0.95), center=(sx, 0.0, 1.48), mat="Mat_DarkMetal", bevel=0.018, segments=1)
    mb.add_box(size=(1.50, 0.24, 0.34), center=(0.0, 0.0, 1.98), mat="Mat_DarkMetal", bevel=0.03, segments=1)
    mb.add_box(size=(1.24, 0.28, 0.18), center=(0.0, 0.0, 1.98), mat="Mat_NeonPink", bevel=0.016, segments=1)
    return mb.finalize(collection, location=location)


def build_arcade_prize_counter_complete(collection, location=(0.0, 0.0, 0.0)):
    """
    Hero curved pink & white striped arcade Prize Counter with front glass showcase,
    2 stools, stocked rear plushie shelves, AND 2 festive colorful balloon bunches
    tied to both ends! Pivot: bottom-center (0,0,0), faces -Y.
    """
    mb = MeshBuilder("Arcade_PrizeCounter_Complete")

    # Shared low floor plinth tying stools, curved counter & rear shelf into one solid mesh
    mb.add_box(size=(8.20, 4.40, 0.06), center=(0.0, 0.0, 0.03), mat="Mat_ArcadeFloorDark", bevel=0.02, segments=1)

    # Curved/3-segment pink & white horizontally striped counter desk (front Y = -0.75)
    # Center straight section + 2 angled wing sections!
    counter_segs = [
        (0.0, -0.82, 0.0, 4.20),
        (-2.72, -0.36, math.radians(-26), 1.85),
        (2.72, -0.36, math.radians(26), 1.85),
    ]
    for cx, cy, rz, cw in counter_segs:
        # Alternating pink & white horizontal stripes (slightly varied depth so zero coplanar welded edges!)
        for sz, sd, sh, smat in (
            (0.20, 1.02, 0.30, "Mat_ArcadeCounterPink"),
            (0.46, 1.05, 0.26, "Mat_ArcadeStripeWhite"),
            (0.72, 1.02, 0.28, "Mat_ArcadeCounterPink"),
            (0.98, 1.05, 0.26, "Mat_ArcadeStripeWhite"),
        ):
            mb.add_box(size=(cw, sd, sh), center=(cx, cy, sz), rot=(0.0, 0.0, rz), mat=smat, bevel=0.03, segments=1)
        # Countertop cream surface
        mb.add_box(size=(cw + 0.14, 1.14, 0.10), center=(cx, cy, 1.15), rot=(0.0, 0.0, rz), mat="Mat_ArcadeCounterCream", bevel=0.03, segments=2)

    # Front glass display showcase in center of counter + colorful mini prizes inside
    mb.add_box(size=(3.20, 0.86, 0.48), center=(0.0, -0.84, 1.44), mat="Mat_ClawGlass", bevel=0.025, segments=1)
    mb.add_box(size=(3.24, 0.90, 0.06), center=(0.0, -0.84, 1.69), mat="Mat_NeonPink", bevel=0.015, segments=1)
    prize_mats = ("Mat_PastelPink", "Mat_PastelBlue", "Mat_PastelYellow", "Mat_PastelGreen", "Mat_PastelPurple", "Mat_PastelOrange", "Mat_PlushBearBrown")
    for i in range(7):
        px = -1.28 + i * 0.42
        mb.add_sphere(radius=0.12, u_segments=10, v_segments=8, center=(px, -0.84, 1.32), mat=prize_mats[i % len(prize_mats)])

    # 2 cute round retro counter stools in front
    for sx in (-1.05, 1.05):
        mb.add_cylinder(radius=0.22, depth=0.06, segments=14, center=(sx, -1.66, 0.08), mat="Mat_ChuteMetal", bevel=0.012, bevel_segments=1)
        mb.add_cylinder(radius=0.055, depth=0.68, segments=10, center=(sx, -1.66, 0.42), mat="Mat_ChuteMetal", bevel=0.01, bevel_segments=1)
        mb.add_cylinder(radius=0.28, depth=0.14, segments=16, center=(sx, -1.66, 0.78), mat="Mat_ArcadeCounterPink", bevel=0.035, bevel_segments=2)

    # Tall rear prize display shelves (Y = +1.45, Z = 0..4.2m) packed with colorful plushies!
    mb.add_box(size=(6.60, 0.62, 4.15), center=(0.0, 1.50, 2.10), mat="Mat_ArcadeHallWall", bevel=0.05, segments=2)
    for sx in (-3.22, 0.0, 3.22):
        mb.add_box(size=(0.20, 0.70, 4.20), center=(sx, 1.46, 2.12), mat="Mat_ClawYellow", bevel=0.03, segments=1)
    for r_i, sz in enumerate((1.05, 1.95, 2.85, 3.70)):
        mb.add_box(size=(6.40, 0.66, 0.12), center=(0.0, 1.44, sz), mat="Mat_ArcadeWoodLane", bevel=0.02, segments=1)
        for c in range(11):
            px = -2.75 + c * 0.55
            if abs(px) < 0.25:
                continue
            pm = prize_mats[(c + r_i * 3) % len(prize_mats)]
            mb.add_sphere(radius=0.18, u_segments=10, v_segments=8, center=(px, 1.36, sz + 0.22), scale=(1.0, 0.9, 1.15), mat=pm)
            mb.add_sphere(radius=0.14, u_segments=10, v_segments=8, center=(px, 1.36, sz + 0.46), mat=pm)

    # 2 Festive Bunches of Floating Balloons tied to left & right counter ends!
    balloon_specs = [
        (-0.34, 0.08, 3.10, "Mat_ArcadeCabRed"),
        (0.00, -0.10, 3.42, "Mat_ClawYellow"),
        (0.32, 0.06, 3.16, "Mat_NeonCyan"),
        (-0.18, -0.18, 2.74, "Mat_ArcadeBannerPink"),
        (0.22, -0.14, 2.78, "Mat_NeonGreen"),
    ]
    for side_x in (-3.35, 3.35):
        anchor = Vector((side_x, -0.05, 1.18))
        for bx, by, bz, bmat in balloon_specs:
            bpos = Vector((side_x + bx, -0.05 + by, bz))
            # Thin balloon string from counter anchor up into balloon bottom
            diff = bpos - anchor
            mid = (anchor + bpos) * 0.5
            # Compute pitch & roll to aim string cylinder along diff
            len_s = diff.length
            rot_x = math.atan2(diff.y, diff.z)
            rot_y = -math.atan2(diff.x, math.hypot(diff.y, diff.z))
            mb.add_cylinder(radius=0.018, depth=len_s, segments=6, center=mid, rot=(-rot_x, -rot_y, 0.0), mat="Mat_ArcadeStripeWhite", bevel=0.0, bevel_segments=1)
            # Chunky cartoon oval balloon
            mb.add_sphere(radius=0.28, u_segments=14, v_segments=10, center=bpos, scale=(0.92, 0.92, 1.18), mat=bmat)

    return mb.finalize(collection, location=location)


def build_arcade_entrance_doors(collection, location=(0.0, 0.0, 0.0)):
    """
    Wide double glass arcade entrance doors with metallic frame, side glass
    transoms, push handles & glowing green ENTRADA header bar. Pivot: (0,0,0), faces -Y.
    """
    mb = MeshBuilder("Arcade_Entrance_Doors")
    w, h = 6.20, 4.10
    # Outer metallic perimeter frame
    mb.add_box(size=(w, 0.34, 0.24), center=(0.0, 0.0, h - 0.12), mat="Mat_ChuteMetal", bevel=0.025, segments=1)
    mb.add_box(size=(w, 0.34, 0.12), center=(0.0, 0.0, 0.06), mat="Mat_DarkMetal", bevel=0.015, segments=1)
    for sx in (-w * 0.5 + 0.12, -1.55, 0.0, 1.55, w * 0.5 - 0.12):
        mb.add_box(size=(0.18, 0.28, h), center=(sx, 0.0, h * 0.5), mat="Mat_ChuteMetal", bevel=0.02, segments=1)
    # Horizontal mid transom bar (Z = 3.15)
    mb.add_box(size=(w - 0.16, 0.26, 0.18), center=(0.0, 0.0, 3.15), mat="Mat_ChuteMetal", bevel=0.02, segments=1)
    # Translucent glass panes
    mb.add_box(size=(w - 0.36, 0.05, h - 0.36), center=(0.0, 0.0, h * 0.5), mat="Mat_ClawGlass", bevel=0.005, segments=1)
    # Double door push bars & vertical chrome handles
    for sx in (-0.78, 0.78):
        mb.add_box(size=(1.22, 0.10, 0.10), center=(sx, -0.16, 1.38), mat="Mat_ChuteMetal", bevel=0.018, segments=1)
    for sx in (-0.18, 0.18):
        mb.add_cylinder(radius=0.032, depth=0.65, segments=10, center=(sx, -0.18, 1.48), mat="Mat_ChuteMetal", bevel=0.008, bevel_segments=1)
    # Glowing green ENTRADA transom sign bar centered above doors
    mb.add_box(size=(2.60, 0.14, 0.34), center=(0.0, -0.16, 3.58), mat="Mat_SignFaceDark", bevel=0.025, segments=1)
    mb.add_box(size=(2.36, 0.08, 0.18), center=(0.0, -0.22, 3.58), mat="Mat_NeonGreen", bevel=0.018, segments=1)
    return mb.finalize(collection, location=location)


# ---------------------------------------------------------------------------
# 3. Neon Signs (Neon_Sign_*) — Ready for Unity URP Bloom + TMP Text
# ---------------------------------------------------------------------------

def build_neon_sign_rect(collection, location=(0.0, 0.0, 0.0)):
    """
    Clean rounded rectangular neon sign frame (3.6m x 1.35m) with glowing outer
    neon tube (Mat_NeonYellow -> swappable to Purple/Green/Blue/Pink/Cyan/Orange!)
    and flat dark interior surface ready for Unity TextMeshPro. Pivot: back-center, faces -Y.
    """
    mb = MeshBuilder("Neon_Sign_Rect")
    w, h, d = 3.60, 1.35, 0.16
    mb.add_box(size=(w, d, h), center=(0.0, -d * 0.5, 0.0), mat="Mat_SignFaceDark", bevel=0.06, segments=2)
    t = 0.075
    ny = -d - 0.015
    mb.add_box(size=(w - 0.12, t, t), center=(0.0, ny, h * 0.5 - 0.06), mat="Mat_NeonYellow", bevel=0.024, segments=2)
    mb.add_box(size=(w - 0.12, t, t), center=(0.0, ny, -h * 0.5 + 0.06), mat="Mat_NeonYellow", bevel=0.024, segments=2)
    mb.add_box(size=(t, t, h - 0.12), center=(-w * 0.5 + 0.06, ny, 0.0), mat="Mat_NeonYellow", bevel=0.024, segments=2)
    mb.add_box(size=(t, t, h - 0.12), center=(w * 0.5 - 0.06, ny, 0.0), mat="Mat_NeonYellow", bevel=0.024, segments=2)
    # Subtle glowing inner text-placeholder accent bar
    mb.add_box(size=(w * 0.58, 0.04, 0.18), center=(0.0, ny + 0.01, 0.0), mat="Mat_NeonYellow", bevel=0.015, segments=1)
    return mb.finalize(collection, location=location)


def build_neon_sign_welcome(collection, location=(0.0, 0.0, 0.0)):
    """
    Large wide rounded neon sign (5.4m x 2.0m) with bright cyan outer tube and
    glowing orange inner accent for "WELCOME TO THE ARCADE". Pivot: back-center, faces -Y.
    """
    mb = MeshBuilder("Neon_Sign_Welcome")
    w, h, d = 5.40, 2.00, 0.20
    mb.add_box(size=(w, d, h), center=(0.0, -d * 0.5, 0.0), mat="Mat_SignFaceDark", bevel=0.09, segments=2)
    t = 0.09
    ny = -d - 0.018
    mb.add_box(size=(w - 0.16, t, t), center=(0.0, ny, h * 0.5 - 0.07), mat="Mat_NeonCyan", bevel=0.028, segments=2)
    mb.add_box(size=(w - 0.16, t, t), center=(0.0, ny, -h * 0.5 + 0.07), mat="Mat_NeonCyan", bevel=0.028, segments=2)
    mb.add_box(size=(t, t, h - 0.16), center=(-w * 0.5 + 0.07, ny, 0.0), mat="Mat_NeonCyan", bevel=0.028, segments=2)
    mb.add_box(size=(t, t, h - 0.16), center=(w * 0.5 - 0.07, ny, 0.0), mat="Mat_NeonCyan", bevel=0.028, segments=2)
    # 2-line stylized glowing welcome/arcade bars
    mb.add_box(size=(w * 0.62, 0.045, 0.20), center=(0.0, ny + 0.01, 0.42), mat="Mat_NeonYellow", bevel=0.018, segments=1)
    mb.add_box(size=(w * 0.74, 0.055, 0.42), center=(0.0, ny + 0.01, -0.22), mat="Mat_NeonOrange", bevel=0.022, segments=1)
    return mb.finalize(collection, location=location)


def build_neon_sign_ticket(collection, location=(0.0, 0.0, 0.0)):
    """
    Playful tilted ticket-shaped golden yellow neon plaque (3.8m x 1.5m) with
    notched ticket ends & glowing border for "TICKETS". Pivot: back-center, faces -Y.
    """
    mb = MeshBuilder("Neon_Sign_Ticket")
    w, h = 3.80, 1.48
    tilt = math.radians(7.0)
    # Notched ticket silhouette polygon in XZ
    hw, hh = w * 0.5, h * 0.5
    notch = 0.24
    pts = [
        (-hw, hh), (hw, hh),
        (hw, notch), (hw - notch, 0.0), (hw, -notch),
        (hw, -hh), (-hw, -hh),
        (-hw, -notch), (-hw + notch, 0.0), (-hw, notch),
    ]
    mb.add_extruded_profile(pts, depth=0.18, center=(0.0, -0.09, 0.0), rot=(0.0, tilt, 0.0), mat="Mat_NeonYellow", bevel=0.04, bevel_segments=2, axis="Y")
    # Recessed dark-gold ticket inner panel
    pts_in = [(x * 0.86, z * 0.80) for (x, z) in pts]
    mb.add_extruded_profile(pts_in, depth=0.08, center=(0.0, -0.17, 0.0), rot=(0.0, tilt, 0.0), mat="Mat_ClawYellow", bevel=0.02, bevel_segments=1, axis="Y")
    return mb.finalize(collection, location=location)


def build_neon_sign_winstar(collection, location=(0.0, 0.0, 0.0)):
    """
    Chunky cartoon comic starburst explosion neon sign (3.2m x 2.1m) with glowing
    electric-blue outer spikes and golden-yellow inner burst for "WIN!". Pivot: back-center, faces -Y.
    """
    mb = MeshBuilder("Neon_Sign_WinStar")
    pts_out = []
    pts_in = []
    spikes = 14
    for i in range(spikes * 2):
        ang = i * (math.pi / spikes)
        rx = 1.65 if i % 2 == 0 else 1.15
        rz = 1.08 if i % 2 == 0 else 0.74
        pts_out.append((rx * math.cos(ang), rz * math.sin(ang)))
        pts_in.append((rx * 0.72 * math.cos(ang), rz * 0.72 * math.sin(ang)))

    mb.add_extruded_profile(pts_out, depth=0.16, center=(0.0, -0.08, 0.0), mat="Mat_NeonBlue", bevel=0.028, bevel_segments=1, axis="Y")
    mb.add_extruded_profile(pts_in, depth=0.10, center=(0.0, -0.15, 0.0), mat="Mat_NeonYellow", bevel=0.02, bevel_segments=1, axis="Y")
    return mb.finalize(collection, location=location)


# ---------------------------------------------------------------------------
# Category Builder
# ---------------------------------------------------------------------------

def build_all(collection, row_y=78.0, spacing_x=5.0, project_root=None):
    """Build all Arcade_Backdrop_Kit modular assets arranged cleanly in a showcase grid."""
    if project_root is None:
        project_root = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", "..", ".."))
    ensure_arcade_carpet_texture(project_root)

    row1 = [
        build_arcade_carpet_floor,
        build_arcade_wall_panel,
        build_arcade_pillar_blue,
        build_arcade_truss_blue_yellow,
        build_string_lights,
        build_arcade_entrance_doors,
        build_arcade_prize_counter_complete,
    ]
    row2 = [
        build_arcade_cabinet_upright,
        build_arcade_pinball,
        build_arcade_dance_machine,
        build_arcade_moto_racer,
        build_arcade_mini_claw,
        build_arcade_skeeball_lane,
        build_arcade_prize_wheel,
        build_arcade_ticket_kiosk,
        build_arcade_air_hockey,
        build_neon_sign_rect,
        build_neon_sign_welcome,
        build_neon_sign_ticket,
        build_neon_sign_winstar,
    ]

    assets = []
    for idx, fn in enumerate(row1):
        assets.append(fn(collection, location=(idx * 10.0, row_y, 0.0)))
    for idx, fn in enumerate(row2):
        assets.append(fn(collection, location=(idx * 4.5, row_y + 12.0, 0.0)))
    return assets
