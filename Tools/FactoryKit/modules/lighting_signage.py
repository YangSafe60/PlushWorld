"""
Category 2: Lighting_Signage (4 modular assets)
- Lamp_Industrial_Hanging
- Lamp_Wall_Sconce
- Sign_Frame_Large
- Sign_Frame_Small
"""

import math
from .kit_core import MeshBuilder


def build_lamp_industrial_hanging(collection, location=(0.0, 0.0, 0.0)):
    """
    Pendant factory ceiling lamp with chunky dome shade, dark-metal rim,
    and warm emissive bulb. Pivot: ceiling mount center (0,0,0); hangs along -Z.
    """
    mb = MeshBuilder("Lamp_Industrial_Hanging")

    # Ceiling mount canopy rose + bolt ring
    mb.add_cylinder(radius=0.20, depth=0.08, segments=24, center=(0.0, 0.0, -0.04), mat="Mat_DarkMetal", bevel=0.02, bevel_segments=2)
    mb.add_bolt_ring(radius=0.145, count=4, bolt_radius=0.018, bolt_depth=0.03, center=(0.0, 0.0, -0.08), mat="Mat_DarkMetal")

    # Chunky suspension rod / conduit
    mb.add_cylinder(radius=0.042, depth=0.62, segments=16, center=(0.0, 0.0, -0.37), mat="Mat_DarkMetal", bevel=0.008, bevel_segments=1)

    # Top ballast / heat-sink collar above dome
    mb.add_cylinder(radius=0.17, depth=0.20, segments=24, center=(0.0, 0.0, -0.74), mat="Mat_DarkMetal", bevel=0.025, bevel_segments=2)
    mb.add_cylinder(radius=0.21, depth=0.06, segments=24, center=(0.0, 0.0, -0.74), mat="Mat_FactoryYellow", bevel=0.014, bevel_segments=2)

    # Chunky cartoon wide industrial bell/dome shade (stepped frustum + rounded rim)
    mb.add_cylinder(
        radius=0.54,
        radius2=0.22,
        depth=0.34,
        segments=28,
        center=(0.0, 0.0, -0.99),
        mat="Mat_FactoryYellow",
        bevel=0.025,
        bevel_segments=2,
    )
    # Thick protective rim torus around bottom of shade
    mb.add_torus(
        major_radius=0.535,
        minor_radius=0.042,
        major_segments=28,
        minor_segments=12,
        center=(0.0, 0.0, -1.16),
        mat="Mat_DarkMetal",
    )

    # Inner dark recess cap + big warm glowing cartoon bulb
    mb.add_cylinder(radius=0.48, depth=0.04, segments=24, center=(0.0, 0.0, -1.10), mat="Mat_DarkMetal", bevel=0.008, bevel_segments=1)
    mb.add_sphere(
        radius=0.20,
        u_segments=24,
        v_segments=14,
        center=(0.0, 0.0, -1.18),
        scale=(1.0, 1.0, 0.85),
        mat="Mat_GlowWarm",
    )

    return mb.finalize(collection, location=location)


def build_lamp_wall_sconce(collection, location=(0.0, 0.0, 0.0)):
    """
    Chunky cylindrical industrial wall/pillar sconce with protective metal cage
    and warm emissive glass core. Pivot: wall mount backplate center (0,0,0);
    mounts against Y=0 and projects forward along -Y.
    """
    mb = MeshBuilder("Lamp_Wall_Sconce")

    # Rounded chunky wall mount backplate (against Y=0, protruding to -Y)
    mb.add_box(size=(0.24, 0.06, 0.34), center=(0.0, -0.03, 0.0), mat="Mat_DarkMetal", bevel=0.02, segments=2)
    for sx in (-0.075, 0.075):
        for sz in (-0.115, 0.115):
            mb.add_cylinder(
                radius=0.018,
                depth=0.035,
                segments=6,
                center=(sx, -0.062, sz),
                rot=(math.pi * 0.5, 0.0, 0.0),
                mat="Mat_FactoryYellow",
                bevel=0.004,
                bevel_segments=1,
            )

    # Short horizontal bracket arm extending toward -Y
    mb.add_cylinder(
        radius=0.042,
        depth=0.22,
        segments=16,
        center=(0.0, -0.15, 0.0),
        rot=(math.pi * 0.5, 0.0, 0.0),
        mat="Mat_DarkMetal",
        bevel=0.01,
        bevel_segments=1,
    )

    lamp_y = -0.27
    # Top and bottom chunky cylindrical bulkhead caps
    mb.add_cylinder(radius=0.135, depth=0.10, segments=24, center=(0.0, lamp_y, 0.20), mat="Mat_DarkMetal", bevel=0.02, bevel_segments=2)
    mb.add_cylinder(radius=0.135, depth=0.10, segments=24, center=(0.0, lamp_y, -0.20), mat="Mat_DarkMetal", bevel=0.02, bevel_segments=2)
    # Yellow accent collar rings
    mb.add_cylinder(radius=0.145, depth=0.04, segments=24, center=(0.0, lamp_y, 0.145), mat="Mat_FactoryYellow", bevel=0.01, bevel_segments=2)
    mb.add_cylinder(radius=0.145, depth=0.04, segments=24, center=(0.0, lamp_y, -0.145), mat="Mat_FactoryYellow", bevel=0.01, bevel_segments=2)

    # Warm glowing cylindrical glass diffuser core
    mb.add_cylinder(radius=0.105, depth=0.28, segments=24, center=(0.0, lamp_y, 0.0), mat="Mat_GlowWarm", bevel=0.015, bevel_segments=2)

    # Protective industrial cage: 4 vertical ribs + middle ring
    mb.add_torus(major_radius=0.13, minor_radius=0.014, major_segments=24, minor_segments=8, center=(0.0, lamp_y, 0.0), mat="Mat_DarkMetal")
    for i in range(4):
        a = math.pi * 0.25 + i * math.pi * 0.5
        rx = 0.128 * math.cos(a)
        ry = lamp_y + 0.128 * math.sin(a)
        mb.add_cylinder(radius=0.014, depth=0.34, segments=10, center=(rx, ry, 0.0), mat="Mat_DarkMetal", bevel=0.004, bevel_segments=1)

    return mb.finalize(collection, location=location)


def _build_sign_frame(name, width, height, depth, outer_mat, screen_mat, collection, location):
    """Shared chunky rounded industrial signage frame builder. Front faces -Y."""
    mb = MeshBuilder(name)

    rim_t = max(0.11, min(width, height) * 0.11)
    # Outer chunky bevelled frame (4 sturdy rails + back chassis)
    mb.add_box(size=(width, depth * 0.65, height), center=(0.0, depth * 0.18, 0.0), mat="Mat_DarkMetal", bevel=0.04, segments=3)

    # Raised bevelled front outer border bars
    mb.add_box(size=(width + 0.04, depth * 0.65, rim_t), center=(0.0, -depth * 0.18, height * 0.5 - rim_t * 0.45), mat=outer_mat, bevel=0.032, segments=3)
    mb.add_box(size=(width + 0.04, depth * 0.65, rim_t), center=(0.0, -depth * 0.18, -height * 0.5 + rim_t * 0.45), mat=outer_mat, bevel=0.032, segments=3)
    mb.add_box(size=(rim_t, depth * 0.65, height - rim_t * 1.4), center=(-width * 0.5 + rim_t * 0.45, -depth * 0.18, 0.0), mat=outer_mat, bevel=0.032, segments=3)
    mb.add_box(size=(rim_t, depth * 0.65, height - rim_t * 1.4), center=(width * 0.5 - rim_t * 0.45, -depth * 0.18, 0.0), mat=outer_mat, bevel=0.032, segments=3)

    # Clean flat recessed display screen panel (ready for Unity TextMeshPro / Canvas)
    inner_w = width - rim_t * 1.85
    inner_h = height - rim_t * 1.85
    mb.add_box(size=(inner_w, 0.04, inner_h), center=(0.0, -depth * 0.22, 0.0), mat=screen_mat, bevel=0.01, segments=1)

    # 4 corner industrial bolt bosses
    bx = width * 0.5 - rim_t * 0.45
    bz = height * 0.5 - rim_t * 0.45
    for sx in (-bx, bx):
        for sz in (-bz, bz):
            mb.add_cylinder(
                radius=0.032,
                depth=0.05,
                segments=6,
                center=(sx, -depth * 0.50, sz),
                rot=(math.pi * 0.5, 0.0, 0.0),
                mat="Mat_DarkMetal",
                bevel=0.008,
                bevel_segments=1,
            )

    # 2 top mounting hanger brackets
    for sx in (-width * 0.30, width * 0.30):
        mb.add_box(size=(0.14, 0.10, 0.14), center=(sx, 0.04, height * 0.5 + 0.05), mat="Mat_DarkMetal", bevel=0.02, segments=2)

    return mb.finalize(collection, location=location)


def build_sign_frame_large(collection, location=(0.0, 0.0, 0.0)):
    """Large rounded industrial sign/screen frame (3.4m x 1.25m, dark LED backing + thick yellow bezel). Pivot: center (0,0,0)."""
    return _build_sign_frame(
        name="Sign_Frame_Large",
        width=3.4,
        height=1.25,
        depth=0.24,
        outer_mat="Mat_FactoryYellow",
        screen_mat="Mat_ScreenDark",
        collection=collection,
        location=location,
    )


def build_sign_frame_small(collection, location=(0.0, 0.0, 0.0)):
    """Compact rounded square warm industrial sign plaque (1.35m x 1.20m) for START / zone labels. Pivot: center (0,0,0)."""
    return _build_sign_frame(
        name="Sign_Frame_Small",
        width=1.35,
        height=1.20,
        depth=0.16,
        outer_mat="Mat_FactoryYellow",
        screen_mat="Mat_WarmWall",
        collection=collection,
        location=location,
    )


def build_all(collection, row_y=6.0, spacing_x=5.0):
    """Build all Lighting_Signage assets arranged cleanly along a showcase row."""
    builders = [
        (build_lamp_industrial_hanging, 2.5),
        (build_lamp_wall_sconce, 1.8),
        (build_sign_frame_large, 1.8),
        (build_sign_frame_small, 1.8),
    ]
    assets = []
    for idx, (fn, z_off) in enumerate(builders):
        obj = fn(collection, location=(idx * spacing_x, row_y, z_off))
        assets.append(obj)
    return assets
