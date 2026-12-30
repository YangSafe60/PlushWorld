"""
Category 5: Props — Cute Stylized Plushies & Soft Foam Cube (5 modular assets)
Exported to: Assets/Models/PlushWorldKit/Props/
- Plush_Prop_Bear
- Plush_Prop_Bunny
- Plush_Prop_Dino
- Plush_Cushion
- FoamCube_Soft
"""

import math
from .kit_core import MeshBuilder


def build_foam_cube_soft(collection, location=(0.0, 0.0, 0.0), mat="Mat_PastelBlue", name="FoamCube_Soft"):
    """
    Soft pillowy ~0.45m foam pit cube ready for Unity Rigidbody physics or
    piling inside FoamPit_Complete. Pivot: bottom-center (0,0,0).
    """
    mb = MeshBuilder(name)
    s = 0.45
    mb.add_box(size=(s, s, s), center=(0.0, 0.0, s * 0.5), mat=mat, bevel=0.075, segments=3)
    return mb.finalize(collection, location=location, auto_smooth_deg=45.0)


def build_plush_prop_bear(collection, location=(0.0, 0.0, 0.0)):
    """
    Adorable chunky low-poly teddy bear plushie (~0.62m tall) for conveyor spawning
    and factory dressing. Front faces -Y. Pivot: bottom-center (0,0,0).
    """
    mb = MeshBuilder("Plush_Prop_Bear")
    body_m = "Mat_PlushBearBrown"
    belly_m = "Mat_PlushCream"
    eye_m = "Mat_PlushButtonEye"

    # Plump sitting torso
    mb.add_sphere(radius=0.20, u_segments=20, v_segments=12, center=(0.0, 0.0, 0.21), scale=(1.05, 0.92, 1.08), mat=body_m)
    # Soft cream belly patch
    mb.add_sphere(radius=0.135, u_segments=16, v_segments=10, center=(0.0, -0.11, 0.20), scale=(1.0, 0.65, 1.05), mat=belly_m)

    # Big cute round teddy head
    mb.add_sphere(radius=0.195, u_segments=20, v_segments=14, center=(0.0, -0.01, 0.46), scale=(1.08, 0.98, 0.98), mat=body_m)
    # Round cream muzzle snout + dark button nose + 2 button eyes
    mb.add_sphere(radius=0.085, u_segments=16, v_segments=10, center=(0.0, -0.17, 0.43), scale=(1.15, 0.78, 0.85), mat=belly_m)
    mb.add_sphere(radius=0.028, u_segments=12, v_segments=8, center=(0.0, -0.23, 0.45), scale=(1.2, 0.8, 0.9), mat=eye_m)
    for sx in (-0.075, 0.075):
        mb.add_sphere(radius=0.024, u_segments=12, v_segments=8, center=(sx, -0.175, 0.495), mat=eye_m)

    # Cute round bear ears + cream inner ear dots
    for sx in (-0.155, 0.155):
        mb.add_sphere(radius=0.072, u_segments=14, v_segments=10, center=(sx, 0.01, 0.60), scale=(1.0, 0.62, 1.0), mat=body_m)
        mb.add_sphere(radius=0.042, u_segments=12, v_segments=8, center=(sx, -0.025, 0.60), scale=(1.0, 0.50, 1.0), mat=belly_m)

    # Stubby outstretched arms
    for sx in (-1.0, 1.0):
        mb.add_sphere(radius=0.078, u_segments=14, v_segments=10, center=(sx * 0.21, -0.04, 0.28), scale=(1.25, 0.85, 0.85), rot=(0.0, sx * 0.35, -sx * 0.25), mat=body_m)

    # Chunky sitting legs facing forward (-Y) with cream paw pads
    for sx in (-1.0, 1.0):
        mb.add_sphere(radius=0.088, u_segments=14, v_segments=10, center=(sx * 0.125, -0.13, 0.095), scale=(0.90, 1.35, 0.90), rot=(0.0, 0.0, sx * 0.22), mat=body_m)
        mb.add_sphere(radius=0.056, u_segments=12, v_segments=8, center=(sx * 0.145, -0.23, 0.095), scale=(0.95, 0.45, 0.95), mat=belly_m)

    # Tiny round cotton tail
    mb.add_sphere(radius=0.052, u_segments=12, v_segments=8, center=(0.0, 0.18, 0.13), mat=body_m)

    return mb.finalize(collection, location=location, auto_smooth_deg=50.0)


def build_plush_prop_bunny(collection, location=(0.0, 0.0, 0.0)):
    """
    Adorable chunky low-poly bunny plushie (~0.66m tall) with floppy droopy ears
    and puffy cotton tail. Front faces -Y. Pivot: bottom-center (0,0,0).
    """
    mb = MeshBuilder("Plush_Prop_Bunny")
    body_m = "Mat_PlushCream"
    pink_m = "Mat_PlushBunnyPink"
    eye_m = "Mat_PlushButtonEye"

    # Plump round torso + pink belly patch
    mb.add_sphere(radius=0.185, u_segments=20, v_segments=12, center=(0.0, 0.0, 0.20), scale=(1.02, 0.95, 1.12), mat=body_m)
    mb.add_sphere(radius=0.12, u_segments=14, v_segments=10, center=(0.0, -0.105, 0.19), scale=(1.0, 0.65, 1.05), mat=pink_m)

    # Big cute chubby bunny head
    mb.add_sphere(radius=0.185, u_segments=20, v_segments=14, center=(0.0, -0.01, 0.46), scale=(1.12, 0.98, 0.96), mat=body_m)
    # Pink little nose + button eyes + rosy cheek puffs
    mb.add_sphere(radius=0.025, u_segments=12, v_segments=8, center=(0.0, -0.19, 0.455), scale=(1.3, 0.8, 0.85), mat=pink_m)
    for sx in (-0.075, 0.075):
        mb.add_sphere(radius=0.023, u_segments=12, v_segments=8, center=(sx, -0.17, 0.49), mat=eye_m)
        mb.add_sphere(radius=0.036, u_segments=12, v_segments=8, center=(sx * 1.45, -0.15, 0.44), scale=(1.0, 0.55, 0.8), mat=pink_m)

    # Iconic LONG FLOPPY BUNNY EARS drooping softly down both sides!
    for sx in (-1.0, 1.0):
        # Upper ear root arching out from top of head
        mb.add_sphere(
            radius=0.068,
            u_segments=14,
            v_segments=10,
            center=(sx * 0.145, 0.0, 0.585),
            scale=(1.15, 0.70, 0.85),
            rot=(0.0, sx * 0.45, 0.0),
            mat=body_m,
        )
        # Droopy hanging ear lobe + pink inner ear
        mb.add_sphere(
            radius=0.064,
            u_segments=14,
            v_segments=10,
            center=(sx * 0.225, 0.01, 0.46),
            scale=(0.75, 0.68, 2.05),
            rot=(0.10, -sx * 0.22, 0.0),
            mat=body_m,
        )
        mb.add_sphere(
            radius=0.044,
            u_segments=12,
            v_segments=8,
            center=(sx * 0.205, -0.022, 0.45),
            scale=(0.60, 0.45, 1.65),
            rot=(0.10, -sx * 0.22, 0.0),
            mat=pink_m,
        )

    # Stubby arms & sitting bunny feet
    for sx in (-1.0, 1.0):
        mb.add_sphere(radius=0.068, u_segments=14, v_segments=10, center=(sx * 0.19, -0.04, 0.27), scale=(1.2, 0.8, 0.8), rot=(0.0, sx * 0.4, 0.0), mat=body_m)
        mb.add_sphere(radius=0.082, u_segments=14, v_segments=10, center=(sx * 0.115, -0.13, 0.088), scale=(0.88, 1.45, 0.85), rot=(0.0, 0.0, sx * 0.18), mat=body_m)

    # Big fluffy cotton bunny tail
    mb.add_sphere(radius=0.075, u_segments=14, v_segments=10, center=(0.0, 0.185, 0.14), mat=body_m)

    return mb.finalize(collection, location=location, auto_smooth_deg=50.0)


def build_plush_prop_dino(collection, location=(0.0, 0.0, 0.0)):
    """
    Adorable chunky purple toy dino/plushie monster (~0.62m tall) with cute snout,
    pastel yellow tummy & rounded back spikes. Front faces -Y. Pivot: bottom-center (0,0,0).
    """
    mb = MeshBuilder("Plush_Prop_Dino")
    body_m = "Mat_PlushDinoPurple"
    accent_m = "Mat_PastelYellow"
    eye_m = "Mat_PlushButtonEye"

    # Chubby dino body + yellow tummy
    mb.add_sphere(radius=0.195, u_segments=20, v_segments=12, center=(0.0, 0.02, 0.22), scale=(1.02, 1.05, 1.12), mat=body_m)
    mb.add_sphere(radius=0.13, u_segments=14, v_segments=10, center=(0.0, -0.10, 0.21), scale=(0.95, 0.65, 1.12), mat=accent_m)

    # Chunky dino head + rounded snout
    mb.add_sphere(radius=0.175, u_segments=20, v_segments=14, center=(0.0, -0.03, 0.46), scale=(1.02, 1.08, 0.96), mat=body_m)
    mb.add_sphere(radius=0.115, u_segments=16, v_segments=10, center=(0.0, -0.17, 0.43), scale=(1.05, 1.05, 0.82), mat=body_m)
    for sx in (-0.088, 0.088):
        mb.add_sphere(radius=0.024, u_segments=12, v_segments=8, center=(sx, -0.15, 0.50), mat=eye_m)

    # Cute thick curved dino tail extending backward (+Y)
    mb.add_sphere(radius=0.11, u_segments=14, v_segments=10, center=(0.0, 0.20, 0.16), scale=(0.85, 1.45, 0.85), rot=(-0.22, 0.0, 0.0), mat=body_m)
    mb.add_sphere(radius=0.072, u_segments=12, v_segments=8, center=(0.0, 0.31, 0.19), scale=(0.80, 1.25, 0.80), rot=(-0.35, 0.0, 0.0), mat=body_m)

    # 4 cute rounded pastel yellow back spikes along spine
    for sy, sz in ((0.06, 0.59), (0.14, 0.47), (0.19, 0.34), (0.24, 0.23)):
        mb.add_sphere(radius=0.048, u_segments=12, v_segments=8, center=(0.0, sy, sz), scale=(0.58, 1.15, 1.10), mat=accent_m)

    # Tiny T-Rex stubby arms + sturdy rounded dino feet
    for sx in (-1.0, 1.0):
        mb.add_sphere(radius=0.062, u_segments=12, v_segments=8, center=(sx * 0.18, -0.08, 0.29), scale=(0.85, 1.25, 0.78), mat=body_m)
        mb.add_sphere(radius=0.092, u_segments=14, v_segments=10, center=(sx * 0.125, -0.05, 0.092), scale=(0.95, 1.25, 0.95), mat=body_m)

    return mb.finalize(collection, location=location, auto_smooth_deg=50.0)


def build_plush_cushion(collection, location=(0.0, 0.0, 0.0)):
    """
    Soft puffy square plush throw cushion (~0.58m x 0.58m x 0.24m) with rounded
    corners, center dimple button, and warm pastel piping trim. Pivot: bottom-center (0,0,0).
    """
    mb = MeshBuilder("Plush_Cushion")

    # Plump pillow cushion body
    mb.add_box(size=(0.56, 0.56, 0.22), center=(0.0, 0.0, 0.115), mat="Mat_PastelOrange", bevel=0.095, segments=4)
    # Soft puffy top/bottom dome swell
    mb.add_sphere(radius=0.28, u_segments=20, v_segments=12, center=(0.0, 0.0, 0.12), scale=(1.0, 1.0, 0.44), mat="Mat_PastelOrange")
    # 4 cute corner tassel puffs
    for sx in (-0.26, 0.26):
        for sy in (-0.26, 0.26):
            mb.add_sphere(radius=0.048, u_segments=12, v_segments=8, center=(sx, sy, 0.115), mat="Mat_PastelYellow")
    # Cute central stitched button on top & bottom
    mb.add_cylinder(radius=0.052, depth=0.255, segments=16, center=(0.0, 0.0, 0.12), mat="Mat_PlushCream", bevel=0.015, bevel_segments=2)

    return mb.finalize(collection, location=location, auto_smooth_deg=50.0)


def build_all(collection, row_y=27.0, spacing_x=3.5):
    """Build all Props (Plushies + FoamCube_Soft) arranged along a showcase row."""
    builders = [
        build_plush_prop_bear,
        build_plush_prop_bunny,
        build_plush_prop_dino,
        build_plush_cushion,
        build_foam_cube_soft,
    ]
    assets = []
    for idx, fn in enumerate(builders):
        obj = fn(collection, location=(idx * spacing_x, row_y, 0.0))
        assets.append(obj)
    return assets
