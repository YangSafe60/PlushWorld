"""
Shared utilities, URP-ready material palette, stylized chunky bmesh builders,
mesh validation (normals, n-gons, UVs, auto-smooth), and Unity FBX exporter
for PlushWorld_FactoryKit (Blender 4.2 / 5.x compatible).
"""

import math
import os
import bpy
import bmesh
from mathutils import Matrix, Vector, Euler

# ---------------------------------------------------------------------------
# Color & Material Palette (Unity URP Principled BSDF compatible)
# ---------------------------------------------------------------------------

PALETTE_SPECS = {
    "Mat_FactoryYellow": {
        "hex": "#F4B92E",
        "roughness": 0.48,
        "metallic": 0.05,
    },
    "Mat_IndustrialBlue": {
        "hex": "#2E6FA3",
        "roughness": 0.52,
        "metallic": 0.08,
    },
    "Mat_WarmWall": {
        "hex": "#E3DAC9",
        "roughness": 0.72,
        "metallic": 0.0,
    },
    "Mat_CoralAccent": {
        "hex": "#D96B52",
        "roughness": 0.50,
        "metallic": 0.0,
    },
    "Mat_DarkMetal": {
        "hex": "#5C6B7A",
        "roughness": 0.48,
        "metallic": 0.45,
    },
    # Light industrial grey for pipes, conduits, and pad rims (brighter reference tone)
    "Mat_PipeGrey": {
        "hex": "#8D99A6",
        "roughness": 0.45,
        "metallic": 0.35,
    },
    # Medium blue-grey for ceiling trusses & roof structure (never heavy black)
    "Mat_TrussBlueGrey": {
        "hex": "#5C6B7A",
        "roughness": 0.50,
        "metallic": 0.40,
    },
    "Mat_RoofPanel": {
        "hex": "#7D8B99",
        "roughness": 0.62,
        "metallic": 0.15,
    },
    # Barrel & Start Platform vibrant accents
    "Mat_BarrelBlue": {
        "hex": "#2E73B5",
        "roughness": 0.48,
        "metallic": 0.20,
    },
    "Mat_BarrelOrange": {
        "hex": "#E06D3B",
        "roughness": 0.48,
        "metallic": 0.15,
    },
    "Mat_BarrelYellow": {
        "hex": "#F2B830",
        "roughness": 0.48,
        "metallic": 0.15,
    },
    "Mat_ScaffoldOrange": {
        "hex": "#E67E3A",
        "roughness": 0.50,
        "metallic": 0.12,
    },
    "Mat_Cardboard": {
        "hex": "#C68B59",
        "roughness": 0.74,
        "metallic": 0.0,
    },
    "Mat_RubberDark": {
        "hex": "#333A42",
        "roughness": 0.66,
        "metallic": 0.0,
    },
    "Mat_GlowWarm": {
        "hex": "#FFF4CE",
        "roughness": 0.45,
        "metallic": 0.0,
        "emission_hex": "#FFE7A6",
        "emission_strength": 3.5,
    },
    # Companion clean Principled BSDF materials
    "Mat_WoodPallet": {
        "hex": "#B9834E",
        "roughness": 0.72,
        "metallic": 0.0,
    },
    "Mat_GoldCoin": {
        "hex": "#F6C431",
        "roughness": 0.45,
        "metallic": 0.85,
    },
    # Light blue-grey industrial tiled floor (2m x 2m subtle tiles) & painted arena zone
    "Mat_FloorConcreteBlueGrey": {
        "hex": "#7A8B99",
        "roughness": 0.60,
        "metallic": 0.05,
    },
    "Mat_FloorGrout": {
        "hex": "#667684",
        "roughness": 0.68,
        "metallic": 0.05,
    },
    "Mat_ArenaPaintBlue": {
        "hex": "#4E89B8",
        "roughness": 0.56,
        "metallic": 0.0,
    },
    "Mat_ScreenDark": {
        "hex": "#1B2735",
        "roughness": 0.35,
        "metallic": 0.10,
    },
    # Pastel palette for Plush_DisplayBox, FoamCube_Soft & 8 FloorPads
    "Mat_PastelPink": {
        "hex": "#F294BC",
        "roughness": 0.54,
        "metallic": 0.0,
    },
    "Mat_PastelBlue": {
        "hex": "#6FC2EA",
        "roughness": 0.54,
        "metallic": 0.0,
    },
    "Mat_PastelYellow": {
        "hex": "#F8DF68",
        "roughness": 0.54,
        "metallic": 0.0,
    },
    "Mat_PastelGreen": {
        "hex": "#7FD699",
        "roughness": 0.54,
        "metallic": 0.0,
    },
    "Mat_PastelPurple": {
        "hex": "#B292E6",
        "roughness": 0.54,
        "metallic": 0.0,
    },
    "Mat_PastelOrange": {
        "hex": "#F5A15B",
        "roughness": 0.54,
        "metallic": 0.0,
    },
    "Mat_PastelCoral": {
        "hex": "#EC7063",
        "roughness": 0.54,
        "metallic": 0.0,
    },
    "Mat_PastelSky": {
        "hex": "#5DADE2",
        "roughness": 0.54,
        "metallic": 0.0,
    },
    # Cute plushie fabric materials (soft matte plush look)
    "Mat_PlushBearBrown": {
        "hex": "#C4844C",
        "roughness": 0.74,
        "metallic": 0.0,
    },
    "Mat_PlushCream": {
        "hex": "#F2E5D0",
        "roughness": 0.74,
        "metallic": 0.0,
    },
    "Mat_PlushBunnyPink": {
        "hex": "#EFA6BD",
        "roughness": 0.74,
        "metallic": 0.0,
    },
    "Mat_PlushDinoPurple": {
        "hex": "#9B7BD4",
        "roughness": 0.74,
        "metallic": 0.0,
    },
    "Mat_PlushButtonEye": {
        "hex": "#22252A",
        "roughness": 0.45,
        "metallic": 0.0,
    },
    # Semi-transparent front plastic window for Plush_DisplayBox
    "Mat_ClearPlastic": {
        "hex": "#E6F6FF",
        "roughness": 0.15,
        "metallic": 0.0,
        "alpha": 0.22,
    },
    # --- Map_TheClawMachine Palette (URP-clean Principled BSDF) ---
    "Mat_ClawYellow": {
        "hex": "#F2B538",
        "roughness": 0.48,
        "metallic": 0.05,
    },
    "Mat_ClawBlue": {
        "hex": "#3574A8",
        "roughness": 0.50,
        "metallic": 0.05,
    },
    "Mat_ClawTileBlue": {
        "hex": "#5E92BD",
        "roughness": 0.58,
        "metallic": 0.0,
    },
    "Mat_ClawTilePink": {
        "hex": "#E08C9E",
        "roughness": 0.58,
        "metallic": 0.0,
    },
    "Mat_ClawTileCream": {
        "hex": "#E6D5A9",
        "roughness": 0.58,
        "metallic": 0.0,
    },
    "Mat_ClawGlass": {
        "hex": "#B8E6FF",
        "roughness": 0.04,
        "metallic": 0.05,
        "alpha": 0.09,
    },
    "Mat_ChuteDark": {
        "hex": "#232830",
        "roughness": 0.62,
        "metallic": 0.25,
    },
    "Mat_ChuteMetal": {
        "hex": "#6E7985",
        "roughness": 0.42,
        "metallic": 0.55,
    },
    "Mat_GlowYellowStrip": {
        "hex": "#FFE26A",
        "roughness": 0.25,
        "metallic": 0.0,
        "emission_hex": "#FFD644",
        "emission_strength": 3.8,
    },
    "Mat_ClawLaserRed": {
        "hex": "#FF3B4E",
        "roughness": 0.20,
        "metallic": 0.0,
        "emission_hex": "#FF2A3E",
        "emission_strength": 5.0,
    },
    "Mat_NeonCyan": {
        "hex": "#52E8FF",
        "roughness": 0.22,
        "metallic": 0.0,
        "emission_hex": "#38DFFF",
        "emission_strength": 4.2,
    },
    "Mat_NeonPurple": {
        "hex": "#B45CFF",
        "roughness": 0.22,
        "metallic": 0.0,
        "emission_hex": "#A64DFF",
        "emission_strength": 3.8,
    },
    "Mat_NeonPink": {
        "hex": "#FF5EB8",
        "roughness": 0.22,
        "metallic": 0.0,
        "emission_hex": "#FF47AD",
        "emission_strength": 4.2,
    },
    "Mat_SignFaceDark": {
        "hex": "#1B1E32",
        "roughness": 0.48,
        "metallic": 0.08,
    },
    "Mat_SignFaceCream": {
        "hex": "#FAF3DF",
        "roughness": 0.52,
        "metallic": 0.0,
    },
    "Mat_ArcadeWallDark": {
        "hex": "#2A2444",
        "roughness": 0.72,
        "metallic": 0.0,
    },
    "Mat_ArcadeFloorDark": {
        "hex": "#221E36",
        "roughness": 0.65,
        "metallic": 0.0,
    },
    "Mat_ArcadeCabPurple": {
        "hex": "#5E469C",
        "roughness": 0.48,
        "metallic": 0.05,
    },
    "Mat_ArcadeCabTeal": {
        "hex": "#2E8A99",
        "roughness": 0.48,
        "metallic": 0.05,
    },
    "Mat_ArcadeCabCoral": {
        "hex": "#D95D6E",
        "roughness": 0.48,
        "metallic": 0.05,
    },
    "Mat_ArcadeScreenGlow": {
        "hex": "#7AD4FF",
        "roughness": 0.22,
        "metallic": 0.0,
        "emission_hex": "#66C8FF",
        "emission_strength": 2.4,
    },
    "Mat_ArcadeCounterCream": {
        "hex": "#D8D2DF",
        "roughness": 0.46,
        "metallic": 0.05,
    },
    # --- PlushWorld_ArcadeHall Backdrop Palette (URP Bloom Emissives + Low-Poly Retro) ---
    "Mat_ArcadeHallWall": {
        "hex": "#3B254D",
        "roughness": 0.72,
        "metallic": 0.0,
    },
    "Mat_ArcadeCeilingDark": {
        "hex": "#221E2D",
        "roughness": 0.78,
        "metallic": 0.0,
    },
    "Mat_ArcadePillarBlue": {
        "hex": "#2B6A94",
        "roughness": 0.50,
        "metallic": 0.15,
    },
    "Mat_ArcadeBannerPink": {
        "hex": "#E87BA8",
        "roughness": 0.62,
        "metallic": 0.0,
    },
    "Mat_ArcadeStripePink": {
        "hex": "#F08EC4",
        "roughness": 0.42,
        "metallic": 0.0,
        "emission_hex": "#E870B5",
        "emission_strength": 0.55,
    },
    "Mat_ArcadeStripeWhite": {
        "hex": "#F7F2FA",
        "roughness": 0.40,
        "metallic": 0.0,
        "emission_hex": "#FFFFFF",
        "emission_strength": 0.45,
    },
    "Mat_ArcadeStripeCoral": {
        "hex": "#F28A72",
        "roughness": 0.42,
        "metallic": 0.0,
        "emission_hex": "#EB7258",
        "emission_strength": 0.55,
    },
    "Mat_ArcadeCabRed": {
        "hex": "#D94444",
        "roughness": 0.46,
        "metallic": 0.05,
    },
    "Mat_ArcadeCabBlue": {
        "hex": "#2D78BD",
        "roughness": 0.46,
        "metallic": 0.05,
    },
    "Mat_ArcadeCabYellow": {
        "hex": "#F2BD38",
        "roughness": 0.46,
        "metallic": 0.05,
    },
    "Mat_NeonGreen": {
        "hex": "#4AF588",
        "roughness": 0.22,
        "metallic": 0.0,
        "emission_hex": "#34EB74",
        "emission_strength": 4.5,
    },
    "Mat_NeonYellow": {
        "hex": "#FFE24A",
        "roughness": 0.22,
        "metallic": 0.0,
        "emission_hex": "#FFD426",
        "emission_strength": 4.5,
    },
    "Mat_NeonOrange": {
        "hex": "#FF8838",
        "roughness": 0.22,
        "metallic": 0.0,
        "emission_hex": "#FF6E1E",
        "emission_strength": 4.5,
    },
    "Mat_NeonBlue": {
        "hex": "#4CA8FF",
        "roughness": 0.22,
        "metallic": 0.0,
        "emission_hex": "#3394FF",
        "emission_strength": 4.5,
    },
    "Mat_ArcadeScreenWarm": {
        "hex": "#FFD678",
        "roughness": 0.22,
        "metallic": 0.0,
        "emission_hex": "#FFC247",
        "emission_strength": 2.6,
    },
    "Mat_ArcadeScreenPink": {
        "hex": "#FF8AD6",
        "roughness": 0.22,
        "metallic": 0.0,
        "emission_hex": "#FF66C8",
        "emission_strength": 2.6,
    },
    "Mat_ArcadeScreenGreen": {
        "hex": "#72FFB2",
        "roughness": 0.22,
        "metallic": 0.0,
        "emission_hex": "#4CF59A",
        "emission_strength": 2.6,
    },
    "Mat_ArcadeWoodLane": {
        "hex": "#D8A464",
        "roughness": 0.54,
        "metallic": 0.0,
    },
    "Mat_ArcadeCounterPink": {
        "hex": "#D65A8E",
        "roughness": 0.48,
        "metallic": 0.05,
    },
    "Mat_ArcadeCarpet90s": {
        "hex": "#231E38",
        "roughness": 0.84,
        "metallic": 0.0,
    },
    # --- Menu_Workshop Diorama Palette (Warm Cozy Wood, Mustard, Teal-Blue, Orange) ---
    "Mat_WorkshopWoodWarm": {
        "hex": "#B87D4B",
        "roughness": 0.66,
        "metallic": 0.0,
    },
    "Mat_WorkshopWoodLight": {
        "hex": "#D4A16A",
        "roughness": 0.64,
        "metallic": 0.0,
    },
    "Mat_WorkshopWoodDark": {
        "hex": "#7A4E2D",
        "roughness": 0.68,
        "metallic": 0.0,
    },
    "Mat_WorkshopWallCream": {
        "hex": "#E8DCC8",
        "roughness": 0.72,
        "metallic": 0.0,
    },
    "Mat_WorkshopTeal": {
        "hex": "#2D6F8E",
        "roughness": 0.50,
        "metallic": 0.20,
    },
    "Mat_WorkshopOrange": {
        "hex": "#E66E2E",
        "roughness": 0.46,
        "metallic": 0.15,
    },
    "Mat_WorkshopMustard": {
        "hex": "#E8AF30",
        "roughness": 0.48,
        "metallic": 0.08,
    },
    "Mat_WorkshopLampBlue": {
        "hex": "#334454",
        "roughness": 0.44,
        "metallic": 0.45,
    },
    "Mat_WrenchMetal": {
        "hex": "#A8B4BF",
        "roughness": 0.34,
        "metallic": 0.78,
    },
    "Mat_FlagRed": {
        "hex": "#E05252",
        "roughness": 0.62,
        "metallic": 0.0,
    },
    "Mat_FlagYellow": {
        "hex": "#F5C842",
        "roughness": 0.62,
        "metallic": 0.0,
    },
    "Mat_FlagBlue": {
        "hex": "#4A90C8",
        "roughness": 0.62,
        "metallic": 0.0,
    },
    "Mat_FlagGreen": {
        "hex": "#58B878",
        "roughness": 0.62,
        "metallic": 0.0,
    },
    "Mat_FlagCream": {
        "hex": "#F5EBDA",
        "roughness": 0.62,
        "metallic": 0.0,
    },
}


def srgb_channel_to_linear(c: float) -> float:
    if c <= 0.04045:
        return c / 12.92
    return ((c + 0.055) / 1.055) ** 2.4


def hex_to_rgba(hex_color: str, alpha: float = 1.0):
    hex_str = hex_color.lstrip("#")
    r = srgb_channel_to_linear(int(hex_str[0:2], 16) / 255.0)
    g = srgb_channel_to_linear(int(hex_str[2:4], 16) / 255.0)
    b = srgb_channel_to_linear(int(hex_str[4:6], 16) / 255.0)
    return (r, g, b, alpha)


def ensure_palette_materials():
    """Create or update all shared URP-compatible Principled BSDF materials."""
    mats = {}
    for name, spec in PALETTE_SPECS.items():
        mat = bpy.data.materials.get(name)
        if mat is None:
            mat = bpy.data.materials.new(name=name)

        if mat.node_tree is None:
            mat.use_nodes = True

        nodes = mat.node_tree.nodes
        links = mat.node_tree.links
        bsdf = nodes.get("Principled BSDF")
        if bsdf is None:
            nodes.clear()
            bsdf = nodes.new(type="ShaderNodeBsdfPrincipled")
            out = nodes.new(type="ShaderNodeOutputMaterial")
            links.new(bsdf.outputs["BSDF"], out.inputs["Surface"])

        rgba = hex_to_rgba(spec["hex"])
        bsdf.inputs["Base Color"].default_value = rgba
        bsdf.inputs["Roughness"].default_value = spec["roughness"]
        bsdf.inputs["Metallic"].default_value = spec["metallic"]

        if "emission_hex" in spec:
            em_rgba = hex_to_rgba(spec["emission_hex"])
            if "Emission Color" in bsdf.inputs:
                bsdf.inputs["Emission Color"].default_value = em_rgba
            if "Emission Strength" in bsdf.inputs:
                bsdf.inputs["Emission Strength"].default_value = spec.get(
                    "emission_strength", 2.5
                )

        alpha = spec.get("alpha", 1.0)
        if "Alpha" in bsdf.inputs:
            bsdf.inputs["Alpha"].default_value = alpha
        if alpha < 0.99:
            if hasattr(mat, "blend_method"):
                mat.blend_method = "BLEND"
            if hasattr(mat, "surface_render_method"):
                mat.surface_render_method = "BLENDED"

        # Viewport display color matches sRGB appearance cleanly
        mat.diffuse_color = (rgba[0], rgba[1], rgba[2], alpha)
        mat.roughness = spec["roughness"]
        mat.metallic = spec["metallic"]
        mats[name] = mat
    return mats


def get_material(name: str):
    mat = bpy.data.materials.get(name)
    if mat is None:
        mats = ensure_palette_materials()
        mat = mats[name]
    return mat


# ---------------------------------------------------------------------------
# Scene & Collection Helpers
# ---------------------------------------------------------------------------

def clear_scene():
    """Reset the Blender scene completely."""
    bpy.ops.wm.read_factory_settings(use_empty=True)
    scene = bpy.context.scene
    scene.unit_settings.system = "METRIC"
    scene.unit_settings.scale_length = 1.0


def ensure_collection(name: str, parent=None):
    col = bpy.data.collections.get(name)
    if col is None:
        col = bpy.data.collections.new(name)
        if parent is None:
            bpy.context.scene.collection.children.link(col)
        else:
            parent.children.link(col)
    return col


def link_to_collection(obj, collection):
    for col in list(obj.users_collection):
        col.objects.unlink(obj)
    collection.objects.link(obj)


# ---------------------------------------------------------------------------
# Stylized Chunky BMesh Builder
# ---------------------------------------------------------------------------

class MeshBuilder:
    """
    Constructs clean, multi-material, bevelled stylized cartoon meshes via bmesh.
    All parts get automatic soft bevels, consistent outward normals, clean UVs,
    and zero n-gons on finalize.
    """

    def __init__(self, name: str):
        self.name = name
        self.bm = bmesh.new()
        self.materials = []
        self._mat_index_map = {}

    def mat_idx(self, mat_name: str) -> int:
        if mat_name not in self._mat_index_map:
            self._mat_index_map[mat_name] = len(self.materials)
            self.materials.append(get_material(mat_name))
        return self._mat_index_map[mat_name]

    def _assign_mat(self, faces, mat_name: str):
        idx = self.mat_idx(mat_name)
        for f in faces:
            if f.is_valid:
                f.material_index = idx

    def _bevel_geom(self, edges, width: float, segments: int = 2):
        valid_edges = [e for e in edges if e.is_valid and not e.is_boundary]
        if not valid_edges or width <= 1e-5:
            return
        bmesh.ops.bevel(
            self.bm,
            geom=valid_edges,
            offset=width,
            offset_type="OFFSET",
            segments=segments,
            profile=0.5,
            affect="EDGES",
            clamp_overlap=True,
        )

    def _collect_new_faces(self, before_faces):
        return [f for f in self.bm.faces if f not in before_faces]

    def add_box(
        self,
        size=(1.0, 1.0, 1.0),
        center=(0.0, 0.0, 0.0),
        rot=(0.0, 0.0, 0.0),
        mat="Mat_WarmWall",
        bevel=0.025,
        segments=2,
    ):
        """Add a bevelled box (never a raw sharp cube)."""
        sx, sy, sz = size
        min_dim = min(abs(sx), abs(sy), abs(sz))
        bevel_w = min(bevel, min_dim * 0.35) if bevel > 0 else 0.0

        before = set(self.bm.faces)
        ret = bmesh.ops.create_cube(self.bm, size=1.0)
        verts = ret["verts"]
        scale_m = Matrix.Diagonal((sx, sy, sz, 1.0))
        bmesh.ops.transform(self.bm, matrix=scale_m, verts=verts)

        if bevel_w > 1e-5:
            vert_set = set(verts)
            box_edges = [
                e for e in self.bm.edges if e.verts[0] in vert_set and e.verts[1] in vert_set
            ]
            self._bevel_geom(box_edges, bevel_w, segments=segments)

        new_faces = self._collect_new_faces(before)
        all_verts = list({v for f in new_faces for v in f.verts})
        xf = Matrix.Translation(center) @ Euler(rot, "XYZ").to_matrix().to_4x4()
        bmesh.ops.transform(self.bm, matrix=xf, verts=all_verts)
        self._assign_mat(new_faces, mat)
        return new_faces

    def add_cylinder(
        self,
        radius=0.25,
        depth=1.0,
        segments=24,
        center=(0.0, 0.0, 0.0),
        rot=(0.0, 0.0, 0.0),
        mat="Mat_DarkMetal",
        bevel=0.018,
        bevel_segments=2,
        cap_ends=True,
        radius2=None,
    ):
        """Add a cylinder or cone with bevelled end rims."""
        r1 = radius
        r2 = radius if radius2 is None else radius2
        min_dim = min(max(r1, r2), abs(depth))
        bevel_w = min(bevel, min_dim * 0.30) if (bevel > 0 and cap_ends) else 0.0

        before = set(self.bm.faces)
        ret = bmesh.ops.create_cone(
            self.bm,
            cap_ends=cap_ends,
            cap_tris=False,
            segments=segments,
            radius1=r1,
            radius2=r2,
            depth=depth,
        )
        verts = ret["verts"]

        if bevel_w > 1e-5 and cap_ends:
            vert_set = set(verts)
            # Bevel top/bottom circular rim edges (edges shared by a cap face and side face)
            rim_edges = []
            for e in self.bm.edges:
                if e.verts[0] in vert_set and e.verts[1] in vert_set and len(e.link_faces) == 2:
                    f0, f1 = e.link_faces
                    if abs(f0.normal.z) > 0.7 or abs(f1.normal.z) > 0.7:
                        rim_edges.append(e)
            self._bevel_geom(rim_edges, bevel_w, segments=bevel_segments)

        new_faces = self._collect_new_faces(before)
        all_verts = list({v for f in new_faces for v in f.verts})
        xf = Matrix.Translation(center) @ Euler(rot, "XYZ").to_matrix().to_4x4()
        bmesh.ops.transform(self.bm, matrix=xf, verts=all_verts)
        self._assign_mat(new_faces, mat)
        return new_faces

    def add_sphere(
        self,
        radius=0.5,
        u_segments=24,
        v_segments=14,
        center=(0.0, 0.0, 0.0),
        scale=(1.0, 1.0, 1.0),
        rot=(0.0, 0.0, 0.0),
        mat="Mat_GlowWarm",
    ):
        """Add a smooth UV sphere (or squashed dome/ellipsoid via scale)."""
        before = set(self.bm.faces)
        ret = bmesh.ops.create_uvsphere(
            self.bm,
            u_segments=u_segments,
            v_segments=v_segments,
            radius=radius,
        )
        verts = ret["verts"]
        xf = (
            Matrix.Translation(center)
            @ Euler(rot, "XYZ").to_matrix().to_4x4()
            @ Matrix.Diagonal((scale[0], scale[1], scale[2], 1.0))
        )
        bmesh.ops.transform(self.bm, matrix=xf, verts=verts)
        new_faces = self._collect_new_faces(before)
        self._assign_mat(new_faces, mat)
        return new_faces

    def add_torus(
        self,
        major_radius=1.0,
        minor_radius=0.15,
        major_segments=32,
        minor_segments=14,
        arc_angle=2.0 * math.pi,
        start_angle=0.0,
        center=(0.0, 0.0, 0.0),
        rot=(0.0, 0.0, 0.0),
        scale=(1.0, 1.0, 1.0),
        mat="Mat_CoralAccent",
        cap_ends=False,
    ):
        """Add a full torus or swept circular arc tube (e.g. trampoline rim, pipe elbow)."""
        before = set(self.bm.faces)
        full_circle = abs(arc_angle - 2.0 * math.pi) < 1e-4
        rings = []
        steps = major_segments if full_circle else major_segments + 1

        for i in range(steps):
            t = i / major_segments
            theta = start_angle + t * arc_angle
            ct, st = math.cos(theta), math.sin(theta)
            ring = []
            for j in range(minor_segments):
                phi = 2.0 * math.pi * j / minor_segments
                cp, sp = math.cos(phi), math.sin(phi)
                r = major_radius + minor_radius * cp
                x = r * ct
                y = r * st
                z = minor_radius * sp
                ring.append(self.bm.verts.new((x, y, z)))
            rings.append(ring)

        num_rings = len(rings)
        ring_pairs = num_rings if full_circle else num_rings - 1
        for i in range(ring_pairs):
            r0 = rings[i]
            r1 = rings[(i + 1) % num_rings]
            for j in range(minor_segments):
                jn = (j + 1) % minor_segments
                self.bm.faces.new((r0[j], r1[j], r1[jn], r0[jn]))

        if cap_ends and not full_circle:
            self.bm.faces.new(list(reversed(rings[0])))
            self.bm.faces.new(rings[-1])

        new_faces = self._collect_new_faces(before)
        all_verts = list({v for f in new_faces for v in f.verts})
        xf = (
            Matrix.Translation(center)
            @ Euler(rot, "XYZ").to_matrix().to_4x4()
            @ Matrix.Diagonal((scale[0], scale[1], scale[2], 1.0))
        )
        bmesh.ops.transform(self.bm, matrix=xf, verts=all_verts)
        self._assign_mat(new_faces, mat)
        return new_faces

    def add_hollow_cylinder(
        self,
        outer_radius=1.0,
        inner_radius=0.85,
        depth=0.4,
        segments=32,
        center=(0.0, 0.0, 0.0),
        rot=(0.0, 0.0, 0.0),
        mat="Mat_IndustrialBlue",
        bevel=0.02,
        bevel_segments=2,
    ):
        """Add a thick-walled hollow ring/shroud with bevelled outer and inner rims."""
        before = set(self.bm.faces)
        half = depth * 0.5
        rings_out_bot, rings_out_top = [], []
        rings_in_bot, rings_in_top = [], []

        for i in range(segments):
            a = 2.0 * math.pi * i / segments
            ca, sa = math.cos(a), math.sin(a)
            rings_out_bot.append(self.bm.verts.new((outer_radius * ca, outer_radius * sa, -half)))
            rings_out_top.append(self.bm.verts.new((outer_radius * ca, outer_radius * sa, half)))
            rings_in_bot.append(self.bm.verts.new((inner_radius * ca, inner_radius * sa, -half)))
            rings_in_top.append(self.bm.verts.new((inner_radius * ca, inner_radius * sa, half)))

        rim_edges = []
        for i in range(segments):
            inext = (i + 1) % segments
            # Outer wall
            self.bm.faces.new((rings_out_bot[i], rings_out_bot[inext], rings_out_top[inext], rings_out_top[i]))
            # Inner wall
            self.bm.faces.new((rings_in_top[i], rings_in_top[inext], rings_in_bot[inext], rings_in_bot[i]))
            # Top ring
            self.bm.faces.new((rings_out_top[i], rings_out_top[inext], rings_in_top[inext], rings_in_top[i]))
            # Bottom ring
            self.bm.faces.new((rings_in_bot[i], rings_in_bot[inext], rings_out_bot[inext], rings_out_bot[i]))

        self.bm.edges.ensure_lookup_table()
        wall_t = outer_radius - inner_radius
        bevel_w = min(bevel, wall_t * 0.30, depth * 0.25)
        if bevel_w > 1e-5:
            new_faces_pre = self._collect_new_faces(before)
            new_verts_pre = {v for f in new_faces_pre for v in f.verts}
            for e in self.bm.edges:
                if e.verts[0] in new_verts_pre and e.verts[1] in new_verts_pre:
                    if abs(e.verts[0].co.z - e.verts[1].co.z) < 1e-4:
                        rim_edges.append(e)
            self._bevel_geom(rim_edges, bevel_w, segments=bevel_segments)

        new_faces = self._collect_new_faces(before)
        all_verts = list({v for f in new_faces for v in f.verts})
        xf = Matrix.Translation(center) @ Euler(rot, "XYZ").to_matrix().to_4x4()
        bmesh.ops.transform(self.bm, matrix=xf, verts=all_verts)
        self._assign_mat(new_faces, mat)
        return new_faces

    def add_extruded_profile(
        self,
        points_2d,
        depth=1.0,
        center=(0.0, 0.0, 0.0),
        rot=(0.0, 0.0, 0.0),
        mat="Mat_FactoryYellow",
        bevel=0.018,
        bevel_segments=2,
        axis="Z",
    ):
        """
        Extrude a 2D polygon (counter-clockwise in XY) by `depth` along Z,
        apply soft bevel, then transform.
        """
        before = set(self.bm.faces)
        half = depth * 0.5
        bot_verts = [self.bm.verts.new((p[0], p[1], -half)) for p in points_2d]
        top_verts = [self.bm.verts.new((p[0], p[1], half)) for p in points_2d]

        n = len(points_2d)
        self.bm.faces.new(list(reversed(bot_verts)))
        self.bm.faces.new(top_verts)
        for i in range(n):
            inext = (i + 1) % n
            self.bm.faces.new((bot_verts[i], bot_verts[inext], top_verts[inext], top_verts[i]))

        bmesh.ops.recalc_face_normals(self.bm, faces=self._collect_new_faces(before))

        if bevel > 1e-5:
            new_faces_pre = self._collect_new_faces(before)
            new_edges = list({e for f in new_faces_pre for e in f.edges})
            self._bevel_geom(new_edges, bevel, segments=bevel_segments)

        new_faces = self._collect_new_faces(before)
        all_verts = list({v for f in new_faces for v in f.verts})

        axis_rot = Matrix.Identity(4)
        if axis == "X":
            axis_rot = Euler((0.0, math.pi * 0.5, 0.0), "XYZ").to_matrix().to_4x4()
        elif axis == "Y":
            axis_rot = Euler((math.pi * 0.5, 0.0, 0.0), "XYZ").to_matrix().to_4x4()

        xf = Matrix.Translation(center) @ Euler(rot, "XYZ").to_matrix().to_4x4() @ axis_rot
        bmesh.ops.transform(self.bm, matrix=xf, verts=all_verts)
        self._assign_mat(new_faces, mat)
        return new_faces

    def add_swept_profile_arc(
        self,
        profile_rz,
        arc_angle=math.pi * 0.5,
        start_angle=0.0,
        segments=20,
        center=(0.0, 0.0, 0.0),
        rot=(0.0, 0.0, 0.0),
        mat="Mat_FactoryYellow",
        cap_ends=True,
    ):
        """
        Sweep a closed 2D cross-section [(r, z), ...] around the Z axis
        from `start_angle` by `arc_angle`. Great for curved conveyors and rails.
        """
        before = set(self.bm.faces)
        rings = []
        n_prof = len(profile_rz)
        for i in range(segments + 1):
            theta = start_angle + arc_angle * (i / segments)
            ct, st = math.cos(theta), math.sin(theta)
            ring = [self.bm.verts.new((r * ct, r * st, z)) for (r, z) in profile_rz]
            rings.append(ring)

        for i in range(segments):
            r0 = rings[i]
            r1 = rings[i + 1]
            for j in range(n_prof):
                jn = (j + 1) % n_prof
                self.bm.faces.new((r0[j], r1[j], r1[jn], r0[jn]))

        if cap_ends:
            self.bm.faces.new(list(reversed(rings[0])))
            self.bm.faces.new(rings[-1])

        new_faces = self._collect_new_faces(before)
        bmesh.ops.recalc_face_normals(self.bm, faces=new_faces)
        all_verts = list({v for f in new_faces for v in f.verts})
        xf = Matrix.Translation(center) @ Euler(rot, "XYZ").to_matrix().to_4x4()
        bmesh.ops.transform(self.bm, matrix=xf, verts=all_verts)
        self._assign_mat(new_faces, mat)
        return new_faces

    def add_bolt_ring(
        self,
        radius=0.22,
        count=6,
        bolt_radius=0.022,
        bolt_depth=0.03,
        center=(0.0, 0.0, 0.0),
        rot=(0.0, 0.0, 0.0),
        mat="Mat_DarkMetal",
        start_angle=0.0,
    ):
        """Add a ring of chunky hex bolts (6-sided cylinders)."""
        xf_parent = Matrix.Translation(center) @ Euler(rot, "XYZ").to_matrix().to_4x4()
        for i in range(count):
            a = start_angle + 2.0 * math.pi * i / count
            local_pos = Vector((radius * math.cos(a), radius * math.sin(a), 0.0))
            world_pos = xf_parent @ local_pos
            self.add_cylinder(
                radius=bolt_radius,
                depth=bolt_depth,
                segments=6,
                center=world_pos,
                rot=rot,
                mat=mat,
                bevel=bolt_radius * 0.22,
                bevel_segments=1,
            )

    def _box_project_uvs(self, scale=1.0):
        """Deterministic tri-planar box UV projection (zero context issues, uniform texel density)."""
        uv_layer = self.bm.loops.layers.uv.verify()
        for f in self.bm.faces:
            n = f.normal
            ax, ay, az = abs(n.x), abs(n.y), abs(n.z)
            for loop in f.loops:
                co = loop.vert.co
                if az >= ax and az >= ay:
                    u, v = co.x * scale, co.y * scale
                elif ax >= ay and ax >= az:
                    u, v = co.y * scale, co.z * scale
                else:
                    u, v = co.x * scale, co.z * scale
                loop[uv_layer].uv = (u, v)

    def finalize(self, collection, location=(0.0, 0.0, 0.0), auto_smooth_deg=38.0):
        """
        Clean geometry (weld micro-doubles, recalc outward normals, triangulate
        any >4-gon faces so 0 n-gons exist, generate UVs), create Blender Mesh Object,
        assign materials, and apply Shade Auto Smooth.
        """
        bmesh.ops.remove_doubles(self.bm, verts=self.bm.verts, dist=0.0002)
        bmesh.ops.recalc_face_normals(self.bm, faces=self.bm.faces)

        # Eliminate all n-gons (>4 verts) while preserving quads & bevel loops
        ngons = [f for f in self.bm.faces if len(f.verts) > 4]
        if ngons:
            bmesh.ops.triangulate(
                self.bm,
                faces=ngons,
                quad_method="BEAUTY",
                ngon_method="BEAUTY",
            )
            bmesh.ops.recalc_face_normals(self.bm, faces=self.bm.faces)

        self._box_project_uvs(scale=1.0)

        mesh = bpy.data.meshes.new(self.name)
        self.bm.to_mesh(mesh)
        self.bm.free()

        for mat in self.materials:
            mesh.materials.append(mat)

        mesh.update()

        obj = bpy.data.objects.new(self.name, mesh)
        obj.location = location
        collection.objects.link(obj)

        ensure_outward_normals(obj)
        apply_auto_smooth(obj, angle_deg=auto_smooth_deg)
        return obj


# ---------------------------------------------------------------------------
# Shading, Transform & Validation Helpers
# ---------------------------------------------------------------------------

def ensure_outward_normals(obj):
    """Force all face normals strictly outward (Blender Edit Mode normals_make_consistent)."""
    if obj.type != "MESH":
        return
    bpy.ops.object.select_all(action="DESELECT")
    obj.select_set(True)
    bpy.context.view_layer.objects.active = obj
    bpy.ops.object.mode_set(mode="EDIT")
    bpy.ops.mesh.select_all(action="SELECT")
    bpy.ops.mesh.normals_make_consistent(inside=False)
    bpy.ops.object.mode_set(mode="OBJECT")


def audit_floating_islands(obj, max_gap: float = 0.002):
    """
    Detect any disconnected sub-mesh island floating > `max_gap` away from all
    other islands in the same mesh object using BVHTree proximity checks.
    """
    from mathutils.bvhtree import BVHTree

    if obj.type != "MESH":
        return []
    bm = bmesh.new()
    bm.from_mesh(obj.data)
    bm.verts.ensure_lookup_table()
    bm.faces.ensure_lookup_table()

    visited = set()
    islands = []
    for v in bm.verts:
        if v.index in visited:
            continue
        stack = [v]
        comp = set()
        while stack:
            cur = stack.pop()
            if cur.index in visited:
                continue
            visited.add(cur.index)
            comp.add(cur.index)
            for e in cur.link_edges:
                ov = e.other_vert(cur)
                if ov.index not in visited:
                    stack.append(ov)
        islands.append(comp)

    floating = []
    if len(islands) > 1:
        island_data = []
        for comp in islands:
            verts_l = []
            vmap = {}
            for vi in comp:
                vmap[vi] = len(verts_l)
                verts_l.append(bm.verts[vi].co.copy())
            polys_l = [
                tuple(vmap[v.index] for v in f.verts)
                for f in bm.faces
                if f.verts[0].index in comp
            ]
            bvh = BVHTree.FromPolygons(verts_l, polys_l) if polys_l else None
            island_data.append((verts_l, bvh))

        for i, (verts_i, bvh_i) in enumerate(island_data):
            if bvh_i is None:
                continue
            min_d = 999.0
            for j, (_, bvh_j) in enumerate(island_data):
                if i == j or bvh_j is None:
                    continue
                if bvh_i.overlap(bvh_j):
                    min_d = 0.0
                    break
                step = max(1, len(verts_i) // 32)
                for co in verts_i[::step]:
                    _, _, _, d = bvh_j.find_nearest(co)
                    if d is not None and d < min_d:
                        min_d = d
            if min_d > max_gap:
                floating.append((i, len(verts_i), round(min_d, 4)))

    non_manifold = sum(1 for e in bm.edges if not e.is_manifold)
    bm.free()
    return floating, non_manifold

def apply_auto_smooth(obj, angle_deg: float = 38.0):
    """Apply Shade Auto Smooth cleanly (Blender 4.2 / 5.2 compatible)."""
    if obj.type != "MESH":
        return
    bpy.ops.object.select_all(action="DESELECT")
    obj.select_set(True)
    bpy.context.view_layer.objects.active = obj
    if hasattr(bpy.ops.object, "shade_auto_smooth"):
        bpy.ops.object.shade_auto_smooth(
            use_auto_smooth=True,
            angle=math.radians(angle_deg),
        )
    else:
        bpy.ops.object.shade_smooth()


def get_hierarchy(root_obj):
    """Return [root_obj, ...all descendants] in breadth-first order."""
    result = [root_obj]
    queue = [root_obj]
    while queue:
        cur = queue.pop(0)
        for child in cur.children:
            result.append(child)
            queue.append(child)
    return result


def validate_mesh_object(obj):
    """Validate that mesh has valid geometry, zero n-gons, UVs, and normalized transforms."""
    issues = []
    if obj.type != "MESH":
        return issues

    mesh = obj.data
    if len(mesh.polygons) == 0:
        issues.append(f"{obj.name}: empty mesh")

    ngon_count = sum(1 for p in mesh.polygons if len(p.vertices) > 4)
    if ngon_count > 0:
        issues.append(f"{obj.name}: {ngon_count} n-gons found")

    if len(mesh.uv_layers) == 0:
        issues.append(f"{obj.name}: missing UV layer")

    if any(abs(s - 1.0) > 1e-4 for s in obj.scale):
        issues.append(f"{obj.name}: unapplied scale {tuple(obj.scale)}")

    if any(abs(r) > 1e-4 for r in obj.rotation_euler):
        issues.append(f"{obj.name}: unapplied rotation {tuple(obj.rotation_euler)}")

    floating, non_manifold = audit_floating_islands(obj)
    if floating and not obj.get("allow_loose_islands", False):
        issues.append(f"{obj.name}: {len(floating)} floating sub-islands {floating}")
    if non_manifold > 0:
        issues.append(f"{obj.name}: {non_manifold} non-manifold edges")

    return issues


def apply_rot_scale_hierarchy(root_obj):
    """Apply Scale=(1,1,1) and Rotation=(0,0,0) on root and all child meshes without moving pivots."""
    objs = get_hierarchy(root_obj)
    for obj in objs:
        if obj.type != "MESH":
            continue
        bpy.ops.object.select_all(action="DESELECT")
        obj.select_set(True)
        bpy.context.view_layer.objects.active = obj
        bpy.ops.object.transform_apply(location=False, rotation=True, scale=True)


# ---------------------------------------------------------------------------
# Modular Unity FBX Exporter
# ---------------------------------------------------------------------------

def export_asset_fbx(root_obj, export_dir: str, filename: str = None):
    """
    Temporarily center `root_obj` at world origin (0,0,0), ensure Scale/Rotation
    are applied on the entire hierarchy, validate geometry, export to Unity-ready
    FBX, and restore `root_obj`'s showcase position in the master .blend.
    """
    os.makedirs(export_dir, exist_ok=True)
    fbx_name = filename if filename else f"{root_obj.name}.fbx"
    filepath = os.path.join(export_dir, fbx_name)

    orig_loc = root_obj.location.copy()
    root_obj.location = Vector((0.0, 0.0, 0.0))
    bpy.context.view_layer.update()

    apply_rot_scale_hierarchy(root_obj)

    objs = get_hierarchy(root_obj)
    all_issues = []
    total_tris = 0
    for obj in objs:
        all_issues.extend(validate_mesh_object(obj))
        if obj.type == "MESH":
            total_tris += sum(max(1, len(p.vertices) - 2) for p in obj.data.polygons)

    if all_issues:
        root_obj.location = orig_loc
        raise ValueError("Validation failed:\n  " + "\n  ".join(all_issues))

    bpy.ops.object.select_all(action="DESELECT")
    for obj in objs:
        obj.select_set(True)
    bpy.context.view_layer.objects.active = root_obj

    bpy.ops.export_scene.fbx(
        filepath=filepath,
        use_selection=True,
        apply_unit_scale=True,
        apply_scale_options="FBX_SCALE_ALL",
        axis_forward="-Z",
        axis_up="Y",
        object_types={"MESH", "EMPTY"},
        use_mesh_modifiers=True,
        mesh_smooth_type="FACE",
        use_tspace=True,
        bake_space_transform=False,
    )

    # Restore showcase layout location in master .blend
    root_obj.location = orig_loc
    bpy.context.view_layer.update()

    return {
        "name": root_obj.name,
        "filepath": filepath,
        "parts": len(objs),
        "tris": total_tris,
    }
