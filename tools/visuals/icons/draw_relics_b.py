"""Paint batch B of Lily's relic icons (11 relics) at 1024x1024 master resolution.

Matches Lily's luxury botanical-occult painterly craft (dark plum ink #211529,
champagne gold bevels, silver/pearl accents, jewel gradients, crisp glints,
subtle film grain) as established by withered_lily, perfume_blending_bottle,
perfumers_notes, requiem, and lead_weighted_20_sided_die.

Usage:
    python draw_relics_b.py [--sheet <path>] [--only key1,key2]
"""
from __future__ import annotations

import argparse
import json
import math
import sys
from pathlib import Path

import cv2
import numpy as np
from PIL import Image, ImageDraw, ImageFilter, ImageFont

SCRIPT_DIR = Path(__file__).resolve().parent
if str(SCRIPT_DIR) not in sys.path:
    sys.path.insert(0, str(SCRIPT_DIR))

import icon_painter as ip  # noqa: E402

MANIFEST_PATH = Path(r"e:\STS2_mod\.cache\lily_icons\manifest.json")
DEFAULT_SHEET_PATH = Path(
    r"C:\Users\qhd\.gemini\antigravity\brain\d179ec89-2816-4127-ae1f-bea120faac32\relics_b_sheet.png"
)
SIZE = 1024
INK = ip.INK
INK_DEEP = ip.INK_DEEP


# ---------------------------------------------------------------------------
# Shared luxury painting helpers
# ---------------------------------------------------------------------------

def _rot_pt(pt: tuple[float, float], center: tuple[float, float], deg: float) -> tuple[float, float]:
    a = math.radians(deg)
    ca, sa = math.cos(a), math.sin(a)
    dx, dy = pt[0] - center[0], pt[1] - center[1]
    return (center[0] + dx * ca - dy * sa, center[1] + dx * sa + dy * ca)


def _ellipse_poly(
    cx: float, cy: float, rx: float, ry: float, steps: int = 96, rot_deg: float = 0.0
) -> list[tuple[float, float]]:
    a = math.radians(rot_deg)
    ca, sa = math.cos(a), math.sin(a)
    pts = []
    for i in range(steps):
        t = 2.0 * math.pi * i / steps
        x = math.cos(t) * rx
        y = math.sin(t) * ry
        pts.append((cx + x * ca - y * sa, cy + x * sa + y * ca))
    return pts


def _clip_to_mask(canvas: Image.Image, layer: Image.Image, mask: Image.Image) -> None:
    """Alpha-composite layer onto canvas clipped cleanly by an L mask."""
    l_arr = np.asarray(layer, dtype=np.float32)
    m_arr = np.asarray(mask, dtype=np.float32) / 255.0
    out = l_arr.copy()
    out[..., 3] = np.clip(l_arr[..., 3] * m_arr, 0, 255)
    canvas.alpha_composite(Image.fromarray(out.astype(np.uint8), "RGBA"))


def _draw_pearl(canvas: Image.Image, cx: float, cy: float, r: float, tint: str = "#f5dceb") -> None:
    """Paint a glowing pearl bead with plum recess, iridescent bounce, and sharp catchlight."""
    ip.draw_ellipse(
        canvas,
        (cx - r, cy - r, cx + r, cy + r),
        ["#ffffff", ip.IVORY_HI, tint, "#9a829c", "#4b3854"],
        radial_center=(cx - r * 0.28, cy - r * 0.30),
        radial_radius=r * 1.45,
        edge=INK,
        width=max(2.5, r * 0.16),
    )
    # Warm lower-right bounce sheen
    ip.draw_ellipse(
        canvas,
        (cx - r * 0.15, cy + r * 0.20, cx + r * 0.62, cy + r * 0.72),
        [ip.rgba(ip.GOLD_LIGHT, 150), ip.rgba(ip.GOLD_LIGHT, 0)],
        radial_center=(cx + r * 0.28, cy + r * 0.45),
        radial_radius=r * 0.45,
    )
    # Crisp upper-left highlight dot
    ip.draw_ellipse(
        canvas,
        (cx - r * 0.50, cy - r * 0.52, cx - r * 0.08, cy - r * 0.14),
        "#ffffff",
        opacity=0.95,
    )


def _draw_gold_scroll(
    canvas: Image.Image,
    pts: list[tuple[float, float]],
    widths: list[float],
    edge_w: float = 5.0,
    silver: bool = False,
) -> None:
    ramp = ip.SILVER_RAMP if silver else ip.GOLD_RAMP
    ip.draw_ribbon(canvas, pts, widths, ramp, edge=INK, edge_width=edge_w)
    # Thin bright ridge highlight down center
    hi_color = ip.SILVER_HI if silver else ip.GOLD_HI
    ip.draw_stroke(canvas, pts[:-2], hi_color, max(1.6, min(widths) * 0.32), opacity=0.80)


def _finalize_relic(canvas: Image.Image, seed: int, shadow_op: float = 0.28) -> Image.Image:
    """Apply subtle rim light, clean tight alpha clip, restrained shadow, and painterly grain."""
    ip.add_rim_light(canvas, light_dir=(-0.62, -0.78), color="#fff1cc", strength=0.22, sigma=2.8)
    # Clean faint stray alpha specks before shadow/outline
    arr = np.asarray(canvas).copy()
    arr[arr[..., 3] < 10] = 0
    canvas = Image.fromarray(arr, "RGBA")
    if shadow_op > 0:
        ip.add_drop_shadow(canvas, offset=(9, 12), blur=9.0, color="#160c22", opacity=shadow_op)
        # Keep dilated outline crisp: discard ultra-faint halo tail (< 20 alpha)
        arr2 = np.asarray(canvas).copy()
        arr2[arr2[..., 3] < 20] = 0
        canvas = Image.fromarray(arr2, "RGBA")
    ip.add_grain(canvas, sigma=2.1, seed=seed)
    return canvas


def _draw_engraved_face_text(
    canvas: Image.Image,
    text: str,
    center: np.ndarray,
    horizontal: tuple[float, float],
    vertical: tuple[float, float],
    primary: bool = False,
) -> None:
    """Affine-projected engraved gold numeral matching draw_weighted_die.py."""
    try:
        font = ImageFont.truetype("C:/Windows/Fonts/palab.ttf", 400)
    except OSError:
        font = ImageFont.load_default()
    stamp = Image.new("L", (900, 620), 0)
    ImageDraw.Draw(stamp).text((450, 310), text, 255, font=font, anchor="mm", stroke_width=4)
    box = stamp.getbbox()
    if not box:
        return
    stamp = stamp.crop(box)
    x = np.array(horizontal, dtype=np.float32)
    y = np.array(vertical, dtype=np.float32)
    c = np.asarray(center, dtype=np.float32)
    xy = np.float32([c - x / 2 - y / 2, c + x / 2 - y / 2, c - x / 2 + y / 2])
    tfm = cv2.getAffineTransform(
        np.float32([(0, 0), (stamp.width, 0), (0, stamp.height)]), xy
    )
    mask = cv2.warpAffine(np.asarray(stamp), tfm, canvas.size, flags=cv2.INTER_CUBIC)
    depth = 7 if primary else 4
    rim = cv2.dilate(mask, cv2.getStructuringElement(cv2.MORPH_ELLIPSE, (depth * 2 + 1,) * 2))
    sh = Image.new("RGBA", canvas.size, ip.rgba(INK_DEEP))
    sh.putalpha(Image.fromarray(rim))
    sh_off = Image.new("RGBA", canvas.size, (0, 0, 0, 0))
    sh_off.paste(sh, (0, max(1, depth // 2)))
    canvas.alpha_composite(sh_off)
    ip.fill_mask_linear(
        canvas,
        Image.fromarray(mask),
        ["#ffda80", "#ffffed", "#fff2b1", "#e89a45", "#fff0a3"],
        tuple(c - y / 2),
        tuple(c + y / 2),
    )
    shine = cv2.subtract(mask, np.roll(mask, (max(1, depth // 2), max(1, depth // 3)), axis=(0, 1)))
    hl = Image.new("RGBA", canvas.size, ip.rgba("#fffde1", 230))
    hl.putalpha(Image.fromarray(shine))
    canvas.alpha_composite(hl)


# ---------------------------------------------------------------------------
# HEIRLOOM TRIO shared ornate gold-filigree oval cameo brooch base
#   Une vie à rêver  |  Une vie à peindre  |  Une vie à aimer
# ---------------------------------------------------------------------------

def _cameo_center_and_radii() -> tuple[tuple[float, float], float, float, float]:
    return (512.0, 502.0), 278.0, 344.0, -5.0


def _draw_heirloom_cameo_base(
    enamel_colors: list[str],
    enamel_center_offset: tuple[float, float],
    pearl_tint: str,
    crown_gem_colors: list[str],
    back_ribbon_colors: list[str] | None = None,
) -> tuple[Image.Image, Image.Image, tuple[float, float], float, float, float]:
    """Paint the ornate heirloom gold cameo frame and return (canvas, interior_mask, ...)."""
    canvas = ip.new_relic_canvas(SIZE)
    (cx, cy), rx, ry, rot = _cameo_center_and_radii()

    # Optional subtle rear brooch pin bar tip peeking subtly
    pin_l = _rot_pt((cx - rx - 58, cy + 8), (cx, cy), rot)
    pin_r = _rot_pt((cx + rx + 58, cy + 8), (cx, cy), rot)
    ip.draw_ribbon(canvas, [pin_l, pin_r], [10, 10], ip.GOLD_RAMP, edge=INK, edge_width=4)

    # Optional flowing curved silk bow-tails (flared gracefully sideways, notched ends)
    if back_ribbon_colors is not None:
        for side in (-1, 1):
            tail_pts = ip.bezier_points(
                _rot_pt((cx + side * 66, cy + ry - 26), (cx, cy), rot),
                _rot_pt((cx + side * 165, cy + ry + 34), (cx, cy), rot),
                _rot_pt((cx + side * 244, cy + ry + 78), (cx, cy), rot),
                _rot_pt((cx + side * 316, cy + ry + 26), (cx, cy), rot),
                steps=32,
            )
            ip.draw_ribbon(canvas, tail_pts, [48, 62, 56, 22], back_ribbon_colors if side < 0 else back_ribbon_colors[::-1], edge=INK, edge_width=6)
            ip.draw_stroke(canvas, tail_pts[2:-4], "#fff7d6", 4.5, opacity=0.65)
            # Soft shadow tail folding below
            tail2 = ip.bezier_points(
                _rot_pt((cx + side * 44, cy + ry - 4), (cx, cy), rot),
                _rot_pt((cx + side * 112, cy + ry + 68), (cx, cy), rot),
                _rot_pt((cx + side * 188, cy + ry + 114), (cx, cy), rot),
                _rot_pt((cx + side * 252, cy + ry + 96), (cx, cy), rot),
                steps=28,
            )
            ip.draw_ribbon(canvas, tail2, [34, 42, 34, 14], back_ribbon_colors[1:] + ["#522230"], edge=INK, edge_width=5)

    # Top bail loop (lifted cleanly above fleur-de-lis crown tip)
    bail_c = _rot_pt((cx, cy - ry - 118), (cx, cy), rot)
    ip.draw_arc_band(
        canvas, bail_c, 22, 40, 0, 360, ip.GOLD_RAMP,
        edge=INK, edge_width=5,
        grad_start=(bail_c[0] - 34, bail_c[1] - 34),
        grad_end=(bail_c[0] + 34, bail_c[1] + 34),
    )

    # Scalloped outer filigree gold petals & curls (symmetrical around cameo)
    for side in (-1, 1):
        # Upper shoulder scroll
        s1 = ip.bezier_points(
            _rot_pt((cx + side * 42, cy - ry - 12), (cx, cy), rot),
            _rot_pt((cx + side * 128, cy - ry - 98), (cx, cy), rot),
            _rot_pt((cx + side * 218, cy - ry + 6), (cx, cy), rot),
            _rot_pt((cx + side * 172, cy - ry + 68), (cx, cy), rot),
            steps=36,
        )
        _draw_gold_scroll(canvas, s1, [28, 36, 28, 16], edge_w=6)

        # Mid flank acanthus scroll
        s2 = ip.bezier_points(
            _rot_pt((cx + side * (rx + 4), cy - 190), (cx, cy), rot),
            _rot_pt((cx + side * (rx + 96), cy - 122), (cx, cy), rot),
            _rot_pt((cx + side * (rx + 92), cy + 54), (cx, cy), rot),
            _rot_pt((cx + side * (rx + 18), cy + 122), (cx, cy), rot),
            steps=38,
        )
        _draw_gold_scroll(canvas, s2, [18, 36, 30, 14], edge_w=6)

        # Lower scroll curl
        s3 = ip.bezier_points(
            _rot_pt((cx + side * (rx - 22), cy + 168), (cx, cy), rot),
            _rot_pt((cx + side * (rx + 66), cy + 228), (cx, cy), rot),
            _rot_pt((cx + side * 145, cy + ry + 56), (cx, cy), rot),
            _rot_pt((cx + side * 52, cy + ry + 26), (cx, cy), rot),
            steps=36,
        )
        _draw_gold_scroll(canvas, s3, [20, 32, 24, 12], edge_w=6)

        # Tiny sculpted gold side leaf accents
        leaf_b = _rot_pt((cx + side * (rx + 16), cy - 8), (cx, cy), rot)
        leaf_t = _rot_pt((cx + side * (rx + 84), cy - 58), (cx, cy), rot)
        ip.draw_petal(canvas, leaf_b, leaf_t, 36, curve=side * 0.22,
                      colors=[ip.GOLD_HI, ip.GOLD_LIGHT, ip.GOLD_MID, ip.GOLD_DARK], edge_width=5)

    # Top fleur-de-lis / crown crest
    crown_base = _rot_pt((cx, cy - ry + 6), (cx, cy), rot)
    crown_tip = _rot_pt((cx, cy - ry - 102), (cx, cy), rot)
    ip.draw_petal(canvas, crown_base, crown_tip, 68, curve=0.0,
                  colors=[ip.GOLD_HI, ip.GOLD_LIGHT, ip.GOLD, ip.GOLD_MID, ip.GOLD_DARK],
                  vein_color=ip.GOLD_HI, edge_width=6)
    for side in (-1, 1):
        p_t = _rot_pt((cx + side * 78, cy - ry - 52), (cx, cy), rot)
        ip.draw_petal(canvas, crown_base, p_t, 44, curve=side * 0.28,
                      colors=[ip.GOLD_LIGHT, ip.GOLD, ip.GOLD_DARK], edge_width=5)
    # Small jewel cabochon on the crown
    cg = _rot_pt((cx, cy - ry - 30), (cx, cy), rot)
    gem_pts = [
        _rot_pt((cx, cy - ry - 60), (cx, cy), rot),
        _rot_pt((cx + 22, cy - ry - 30), (cx, cy), rot),
        _rot_pt((cx, cy - ry + 2), (cx, cy), rot),
        _rot_pt((cx - 22, cy - ry - 30), (cx, cy), rot),
    ]
    ip.draw_polygon(canvas, gem_pts, crown_gem_colors,
                    radial_center=(cg[0] - 5, cg[1] - 10), radial_radius=34, edge=INK, width=5)
    ip.draw_glint(canvas, (cg[0] - 6, cg[1] - 12), 10, 13, "#fffde8", glow=False)

    # Hanging teardrop pearl charm at bottom
    drop_top = _rot_pt((cx, cy + ry + 18), (cx, cy), rot)
    drop_bot = _rot_pt((cx, cy + ry + 128), (cx, cy), rot)
    ip.draw_petal(canvas, drop_bot, drop_top, 60, curve=0.0,
                  colors=["#ffffff", ip.IVORY_HI, pearl_tint, "#8d748f", "#45334f"],
                  edge=INK, edge_width=6)
    # Pearly drop specular arc
    sp = _rot_pt((cx - 11, cy + ry + 84), (cx, cy), rot)
    ip.draw_ellipse(canvas, (sp[0] - 9, sp[1] - 16, sp[0] + 7, sp[1] + 10), "#ffffff", opacity=0.88)
    # Gold cap holding the teardrop
    cap_c = _rot_pt((cx, cy + ry + 34), (cx, cy), rot)
    ip.draw_ellipse(canvas, (cap_c[0] - 26, cap_c[1] - 18, cap_c[0] + 26, cap_c[1] + 18),
                    ip.GOLD_RAMP, start=(cap_c[0] - 24, cap_c[1]), end=(cap_c[0] + 24, cap_c[1]),
                    edge=INK, width=5)

    # Outer beveled gold oval frame
    outer_pts = _ellipse_poly(cx, cy, rx + 26, ry + 26, steps=110, rot_deg=rot)
    mid_pts = _ellipse_poly(cx, cy, rx - 4, ry - 4, steps=110, rot_deg=rot)
    inner_pts = _ellipse_poly(cx, cy, rx - 24, ry - 24, steps=110, rot_deg=rot)

    ip.draw_polygon(canvas, outer_pts, [ip.GOLD_HI, ip.GOLD_LIGHT, ip.GOLD_MID, ip.GOLD_DARK, ip.GOLD_SHADE],
                    start=(cx - rx, cy - ry), end=(cx + rx, cy + ry), edge=INK, width=10)
    # Dark engraved groove inside gold rim
    ip.draw_polygon(canvas, mid_pts, [ip.GOLD_DARK, ip.GOLD_HI, ip.GOLD, ip.GOLD_SHADE, ip.GOLD_LIGHT],
                    start=(cx + rx, cy - ry), end=(cx - rx, cy + ry), edge=INK_DEEP, width=6)
    # Highlight arc top-left of bezel
    ip.draw_arc_band(canvas, (cx, cy), rx + 2, rx + 18, 185, 290, [ip.GOLD_HI, ip.GOLD_LIGHT],
                     edge=None, edge_width=0)

    # Enamel interior cabochon
    interior_mask = ip.poly_mask(canvas.size, inner_pts, ss=2)
    ip.draw_polygon(canvas, inner_pts, enamel_colors[-1], edge=INK_DEEP, width=7)
    off_x, off_y = enamel_center_offset
    ip.fill_mask_radial(
        canvas, interior_mask, enamel_colors,
        center=(cx + off_x, cy + off_y),
        radius=max(rx, ry) * 1.18,
        aspect=(0.88, 1.08),
    )

    # Subtle diagonal gold beading around frame
    for deg in range(0, 360, 20):
        t = math.radians(deg)
        px = cx + math.cos(t) * (rx + 11)
        py = cy + math.sin(t) * (ry + 11)
        p = _rot_pt((px, py), (cx, cy), rot)
        if deg in (0, 90, 180, 270):
            continue
        ip.draw_ellipse(canvas, (p[0] - 8, p[1] - 8, p[0] + 8, p[1] + 8),
                        [ip.GOLD_HI, ip.GOLD, ip.GOLD_DARK],
                        radial_center=(p[0] - 3, p[1] - 3), radial_radius=12, edge=INK_DEEP, width=2.5)

    # Four cardinal pearls anchoring the heirloom identity
    for deg in (0, 90, 180, 270):
        t = math.radians(deg)
        p = _rot_pt((cx + math.cos(t) * (rx + 12), cy + math.sin(t) * (ry + 12)), (cx, cy), rot)
        _draw_pearl(canvas, p[0], p[1], 24 if deg in (90, 270) else 20, tint=pearl_tint)

    return canvas, interior_mask, (cx, cy), rx - 24, ry - 24, rot


def _finish_cameo_glass_sheen(
    canvas: Image.Image,
    interior_mask: Image.Image,
    center: tuple[float, float],
    irx: float,
    iry: float,
    rot: float,
) -> None:
    """Glossy curved enamel specular reflection clipped strictly inside the oval."""
    cx, cy = center
    sheen = Image.new("RGBA", canvas.size, (0, 0, 0, 0))
    pts1 = ip.bezier_points(
        _rot_pt((cx - irx * 0.72, cy - iry * 0.22), center, rot),
        _rot_pt((cx - irx * 0.62, cy - iry * 0.80), center, rot),
        _rot_pt((cx - irx * 0.08, cy - iry * 0.86), center, rot),
        _rot_pt((cx + irx * 0.22, cy - iry * 0.74), center, rot),
        steps=28,
    )
    pts2 = ip.bezier_points(
        _rot_pt((cx + irx * 0.14, cy - iry * 0.64), center, rot),
        _rot_pt((cx - irx * 0.14, cy - iry * 0.72), center, rot),
        _rot_pt((cx - irx * 0.50, cy - iry * 0.60), center, rot),
        _rot_pt((cx - irx * 0.58, cy - iry * 0.18), center, rot),
        steps=28,
    )
    ip.draw_polygon(sheen, pts1 + pts2, "#fff8ff", opacity=0.22)
    _clip_to_mask(canvas, sheen, interior_mask)
    # Recessed inner plum rim shadow
    rim_pts = _ellipse_poly(cx, cy, irx, iry, steps=96, rot_deg=rot)
    ip.draw_stroke(canvas, rim_pts, INK_DEEP, 10, closed=True, opacity=0.55)


def draw_une_vie_a_rever() -> Image.Image:
    """Heirloom Trio #1 (Dream): violet starry cameo with crescent moon & sleepy pearl lily."""
    canvas, mask, (cx, cy), irx, iry, rot = _draw_heirloom_cameo_base(
        enamel_colors=["#9b89dc", "#654ea3", "#3a2763", "#20153d", "#120c28"],
        enamel_center_offset=(-35, -70),
        pearl_tint="#dcd1f7",
        crown_gem_colors=["#efe6ff", "#a48be0", "#4d337d", "#241740"],
    )

    art = Image.new("RGBA", canvas.size, (0, 0, 0, 0))
    # Swirling misty lavender dream-clouds at base
    for bx, by, brx, bry, col in (
        (cx - 115, cy + 165, 165, 86, "#5a4991"),
        (cx + 100, cy + 185, 175, 92, "#4a3b7d"),
        (cx - 18, cy + 225, 220, 102, "#7d6cb5"),
        (cx + 68, cy + 245, 160, 74, "#b2a3e0"),
        (cx - 72, cy + 258, 150, 66, "#c9bef0"),
    ):
        ip.draw_ellipse(art, (bx - brx, by - bry, bx + brx, by + bry),
                        [ip.rgba(col, 210), ip.rgba(col, 0)],
                        radial_center=(bx, by - bry * 0.25), radial_radius=brx * 0.95)

    # Tiny starry dust & constellation inside the oval
    stars = [
        (cx - 135, cy - 175, 14), (cx + 128, cy - 150, 18), (cx + 165, cy - 45, 11),
        (cx - 168, cy - 42, 10), (cx + 35, cy - 225, 15), (cx + 95, cy - 75, 9),
        (cx - 70, cy - 125, 8), (cx + 135, cy + 68, 12),
    ]
    for sx, sy, sr in stars:
        ip.draw_glint(art, (sx, sy), sr, sr * 1.15, "#fff8d9", glow=True)
    # Fine constellation thread
    ip.draw_stroke(art, [(cx + 35, cy - 225), (cx + 128, cy - 150), (cx + 95, cy - 75), (cx + 165, cy - 45)],
                   "#e9d9ff", 2.2, opacity=0.45)

    # Soft golden halo behind the crescent moon
    ip.add_glow_circle(art, (cx - 12, cy - 28), 210, "#ffd88a", intensity=0.42, behind=False)

    # Bold sculpted ivory-gold crescent moon (unmistakable at 48px!)
    moon_outer = _ellipse_poly(cx - 10, cy - 30, 152, 158, steps=96)
    moon_cut = _ellipse_poly(cx + 54, cy - 60, 134, 142, steps=96)
    mo_m = ip.poly_mask(art.size, moon_outer, ss=2)
    mc_m = ip.poly_mask(art.size, moon_cut, ss=2)
    moon_mask = Image.fromarray(
        np.maximum(0, np.asarray(mo_m, dtype=np.int16) - np.asarray(mc_m, dtype=np.int16)).astype(np.uint8)
    )
    # Ink border slightly dilated behind crescent
    m_dil = cv2.dilate(np.asarray(moon_mask), cv2.getStructuringElement(cv2.MORPH_ELLIPSE, (15, 15)))
    m_ink = Image.new("RGBA", art.size, ip.rgba(INK_DEEP))
    m_ink.putalpha(Image.fromarray(m_dil))
    art.alpha_composite(m_ink)
    ip.fill_mask_linear(
        art, moon_mask,
        ["#fffff6", "#fff4c2", "#f7cc6b", "#cb8552", "#8e5150"],
        (cx - 155, cy - 155), (cx + 65, cy + 130),
    )
    # Soft inner pearlescent bevel rim along the sunlit crescent spine
    cr_sheen = ip.bezier_points((cx - 122, cy - 104), (cx - 154, cy - 18), (cx - 122, cy + 72), (cx - 46, cy + 118), steps=28)
    ip.draw_stroke(art, cr_sheen, "#ffffff", 9, opacity=0.68)
    # Delicate gold dust flecks drifting across the violet enamel
    for dx, dy, dr in ((-148, -110, 4), (-118, -210, 5), (156, -112, 4), (48, -148, 4), (168, 22, 5), (-150, 96, 4)):
        ip.draw_ellipse(art, (cx + dx - dr, cy + dy - dr, cx + dx + dr, cy + dy + dr), "#fff2c2", opacity=0.75)

    # Graceful enlarged sleepy pearl lily resting across lower curve of crescent
    stem = ip.bezier_points((cx + 120, cy + 196), (cx + 48, cy + 128), (cx - 12, cy + 108), (cx - 56, cy + 72))
    ip.draw_ribbon(art, stem, [15, 12, 10, 8], ["#6c4f82", "#3a2549"], edge=INK, edge_width=4)
    lb = (cx - 32, cy + 80)
    petals = [
        ((cx - 142, cy + 112), 62, -0.24, ["#f8f2ff", "#efe7ff", "#cbbfe8", "#876fa6"]),
        ((cx - 64, cy + 206), 60, 0.22, ["#ffffff", "#f2e9df", "#d4bccf", "#8a6d93"]),
        ((cx + 66, cy + 188), 58, -0.26, ["#fffcf5", "#e7dce8", "#c2a8c9", "#785d87"]),
        ((cx + 108, cy + 92), 60, 0.18, ["#fffdf5", "#f0e3f2", "#c8b3d8", "#7c6594"]),
        ((cx - 28, cy + 162), 68, 0.08, ["#ffffff", "#fff8ea", "#e2d4e8", "#a88eb8"]),
    ]
    for tip, w, curv, cols in petals:
        ip.draw_petal(art, lb, tip, w, curve=curv, colors=cols, vein_color="#ffffff", edge=INK, edge_width=5)
    # Golden stamens peeking from sleepy lily
    for dx, dy in ((-16, 46), (4, 52), (22, 42)):
        ip.draw_stroke(art, [lb, (lb[0] + dx, lb[1] + dy)], ip.GOLD_LIGHT, 4.5)
        ip.draw_ellipse(art, (lb[0] + dx - 7, lb[1] + dy - 7, lb[0] + dx + 7, lb[1] + dy + 7),
                        [ip.GOLD_HI, ip.GOLD_MID], edge=INK, width=2.5)

    _clip_to_mask(canvas, art, mask)
    _finish_cameo_glass_sheen(canvas, mask, (cx, cy), irx, iry, rot)

    # Exterior jewel sparkles
    ip.draw_glint(canvas, (cx - 196, cy - 238), 34, 44, "#fffbe1")
    ip.draw_glint(canvas, (cx + 232, cy + 148), 24, 32, "#fff5cc")
    ip.draw_glint(canvas, (cx - 38, cy - 418), 18, 22, "#fffce6")
    return _finalize_relic(canvas, seed=101)


def draw_une_vie_a_peindre() -> Image.Image:
    """Heirloom Trio #2 (Paint): matching gold cameo with lush watercolor washes & gilded brush."""
    canvas, mask, (cx, cy), irx, iry, rot = _draw_heirloom_cameo_base(
        enamel_colors=["#fffcf4", "#f5e8de", "#e0d0e0", "#9d8ab8", "#53406e"],
        enamel_center_offset=(-55, -75),
        pearl_tint="#f5dce6",
        crown_gem_colors=["#e6f6ff", "#78a9e0", "#3a5fa8", "#1f2e58"],
    )

    art = Image.new("RGBA", canvas.size, (0, 0, 0, 0))
    # Lush softly blended watercolor pigment washes (no hard clipart arcs or pool-balls!)
    wash = Image.new("RGBA", canvas.size, (0, 0, 0, 0))
    blooms = [
        (cx - 108, cy - 68, 178, 134, "#f497b6", 155),
        (cx + 88, cy - 118, 168, 128, "#ffcb6b", 135),
        (cx + 96, cy + 72, 188, 148, "#6da6e6", 165),
        (cx - 86, cy + 122, 172, 132, "#9a6bc4", 160),
        (cx + 12, cy + 12, 138, 108, "#fff2cf", 145),
        (cx - 32, cy - 156, 132, 92, "#b58ce0", 125),
        (cx + 142, cy - 12, 118, 108, "#d66891", 120),
        (cx - 148, cy + 28, 116, 110, "#7ab8ed", 118),
    ]
    for bx, by, brx, bry, col, al in blooms:
        ip.draw_ellipse(wash, (bx - brx, by - bry, bx + brx, by + bry),
                        [ip.rgba(col, al), ip.rgba(col, int(al * 0.45)), ip.rgba(col, 0)],
                        radial_center=(bx, by), radial_radius=max(brx, bry))
    # Expressive translucent watercolor brushstroke sweeps softly blurred together
    for pts, ws, col, al in (
        (ip.bezier_points((cx - 210, cy + 92), (cx - 60, cy - 75), (cx + 75, cy + 145), (cx + 210, cy - 30), 40),
         [18, 62, 54, 16], "#df5f8f", 125),
        (ip.bezier_points((cx - 175, cy + 188), (cx - 25, cy + 245), (cx + 152, cy + 125), (cx + 178, cy - 120), 40),
         [14, 48, 42, 12], "#4c88d6", 120),
        (ip.bezier_points((cx - 155, cy - 70), (cx - 32, cy - 205), (cx + 128, cy - 142), (cx + 142, cy + 8), 40),
         [12, 40, 34, 10], "#f5b84e", 115),
    ):
        ip.draw_ribbon(wash, pts, ws, ip.rgba(col, al), edge=None, edge_width=0)
    wash = wash.filter(ImageFilter.GaussianBlur(15))
    art.alpha_composite(wash)

    # Subtle painterly wet-on-wet bloom edges & delicate ghosted ivory lily wash inside cameo
    lily_wash = Image.new("RGBA", canvas.size, (0, 0, 0, 0))
    lb = (cx - 28, cy + 54)
    for tip, w, curv in (
        ((cx - 118, cy - 34), 48, -0.22),
        ((cx - 42, cy - 118), 48, 0.14),
        ((cx + 72, cy - 22), 46, 0.20),
        ((cx + 42, cy + 102), 44, -0.18),
    ):
        ip.draw_petal(lily_wash, lb, tip, w, curve=curv,
                      colors=[ip.rgba("#fffdf5", 130), ip.rgba("#f5dfe8", 65), ip.rgba("#d9c2e8", 0)],
                      edge=None, edge_width=0)
    art.alpha_composite(lily_wash.filter(ImageFilter.GaussianBlur(3.5)))

    # Delicate champagne gold-leaf flecks scattered organically across the enamel wash
    rng = np.random.default_rng(202)
    for _ in range(28):
        fx = float(rng.uniform(cx - 175, cx + 175))
        fy = float(rng.uniform(cy - 220, cy + 220))
        fr = float(rng.uniform(3.5, 9.5))
        ang = float(rng.uniform(0, 180))
        fleck = [_rot_pt((fx + dx, fy + dy), (fx, fy), ang)
                 for dx, dy in ((-fr, -fr * 0.4), (fr * 0.8, -fr * 0.6), (fr, fr * 0.5), (-fr * 0.6, fr * 0.7))]
        ip.draw_polygon(art, fleck, ["#fffce6", "#ffd97d", "#c98442"],
                        start=fleck[0], end=fleck[2], opacity=float(rng.uniform(0.55, 0.92)))

    # Soft translucent pearlescent pigment flecks along the wet brush sweep
    for dx, dy, dr, col in (
        (-132, -112, 12, "#f08fb0"), (-76, -168, 8, "#ffe296"),
        (106, 128, 13, "#78b4eb"), (144, 52, 8, "#e685aa"),
        (-112, 178, 10, "#ffd880"), (22, 198, 9, "#a67cd1"),
    ):
        ip.draw_ellipse(art, (cx + dx - dr, cy + dy - dr, cx + dx + dr, cy + dy + dr),
                        [ip.rgba(col, 135), ip.rgba(col, 0)],
                        radial_center=(cx + dx, cy + dy), radial_radius=dr)

    _clip_to_mask(canvas, art, mask)
    _finish_cameo_glass_sheen(canvas, mask, (cx, cy), irx, iry, rot)

    # Feathered pastel watercolor ribbon tail curling gently off the sable brush tip!
    tip_trail = Image.new("RGBA", canvas.size, (0, 0, 0, 0))
    tt_pts = ip.bezier_points((244, 762), (186, 804), (170, 742), (218, 698), steps=28)
    ip.draw_ribbon(tip_trail, tt_pts, [24, 18, 10, 2],
                   [ip.rgba("#e86f96", 170), ip.rgba("#a975d6", 120), ip.rgba("#78b4f0", 0)], edge=None)
    canvas.alpha_composite(tip_trail.filter(ImageFilter.GaussianBlur(2.5)))

    # Hero diagonal gilded sable paintbrush breaking BOLDLY past the cameo frame!
    # Handle runs from top-right (805, 155) through center to bottom-left bristle tip (235, 765)
    p_tail = (824.0, 142.0)
    p_ferr_top = (444.0, 540.0)
    p_ferr_bot = (368.0, 620.0)

    # Shadow under brush onto cameo
    sh = Image.new("RGBA", canvas.size, (0, 0, 0, 0))
    ip.draw_stroke(sh, [(p_tail[0] + 10, p_tail[1] + 16), (p_ferr_bot[0] + 10, p_ferr_bot[1] + 16)],
                   "#1a0d26", 36, opacity=0.38)
    _clip_to_mask(canvas, sh.filter(ImageFilter.GaussianBlur(8)), mask)

    # Tapered rosewood/plum-lacquered handle with gold bands
    handle_pts = ip.bezier_points(p_tail, (670, 300), (560, 418), p_ferr_top, steps=32)
    ip.draw_ribbon(canvas, handle_pts, [16, 28, 34, 30],
                   ["#8f5766", "#582c42", "#2b162a", "#4d2c48"], edge=INK, edge_width=8)
    # Specular varnish streak down handle
    ip.draw_stroke(canvas, handle_pts[2:-2], "#f4c8d0", 6, opacity=0.65)
    # Gold end-cap finial
    ip.draw_ellipse(canvas, (p_tail[0] - 18, p_tail[1] - 18, p_tail[0] + 18, p_tail[1] + 18),
                    ip.GOLD_RAMP, radial_center=(p_tail[0] - 6, p_tail[1] - 6), radial_radius=24, edge=INK, width=5)

    # Gold beveled ferrule collar
    ferr_pts = [
        (p_ferr_top[0] - 18, p_ferr_top[1] - 18),
        (p_ferr_top[0] + 18, p_ferr_top[1] + 18),
        (p_ferr_bot[0] + 22, p_ferr_bot[1] + 22),
        (p_ferr_bot[0] - 22, p_ferr_bot[1] - 22),
    ]
    ip.draw_polygon(canvas, ferr_pts, [ip.GOLD_HI, ip.GOLD_LIGHT, ip.GOLD_MID, ip.GOLD_DARK, ip.GOLD_SHADE],
                    start=(p_ferr_top[0] - 20, p_ferr_top[1] - 20),
                    end=(p_ferr_bot[0] + 20, p_ferr_bot[1] + 20), edge=INK, width=7)
    # Decorative rings on ferrule
    for frac in (0.28, 0.72):
        mx = p_ferr_top[0] + (p_ferr_bot[0] - p_ferr_top[0]) * frac
        my = p_ferr_top[1] + (p_ferr_bot[1] - p_ferr_top[1]) * frac
        ip.draw_stroke(canvas, [(mx - 19, my - 19), (mx + 19, my + 19)], ip.INK_DEEP, 4, opacity=0.7)

    # Full sable bristle tuft dipped in glowing rose-lavender-gold paint!
    tip_pt = (232.0, 772.0)
    bristle_l = ip.bezier_points((p_ferr_bot[0] - 20, p_ferr_bot[1] - 20), (312, 628), (264, 712), tip_pt, steps=24)
    bristle_r = ip.bezier_points(tip_pt, (318, 722), (374, 678), (p_ferr_bot[0] + 20, p_ferr_bot[1] + 20), steps=24)
    ip.draw_polygon(canvas, bristle_l + bristle_r,
                    ["#36213b", "#6f3c68", "#d87d98", "#ffbf80", "#fff4c9"],
                    start=p_ferr_bot, end=tip_pt, edge=INK, width=8)
    # Luminous hanging paint drop off brush tip
    drop_pts = ip.bezier_points((228, 780), (200, 822), (204, 858), (232, 858), steps=18)
    drop_pts += ip.bezier_points((232, 858), (260, 858), (264, 822), (228, 780), steps=18)
    ip.draw_polygon(canvas, drop_pts, ["#fff2f5", "#e8789a", "#72569b"],
                    radial_center=(222, 818), radial_radius=46, edge=INK, width=5)
    ip.draw_ellipse(canvas, (216, 814, 228, 830), "#ffffff", opacity=0.92)

    # Exterior jewel sparkles
    ip.draw_glint(canvas, (838, 134), 30, 38, "#fffbe1")
    ip.draw_glint(canvas, (212, 748), 28, 36, "#ffd6e6")
    ip.draw_glint(canvas, (268, 226), 20, 26, "#fff5cc")
    return _finalize_relic(canvas, seed=102)


def draw_une_vie_a_aimer() -> Image.Image:
    """Heirloom Trio #3 (Love): matching gold cameo cradling crimson-rose heart-lily & ribbon."""
    canvas, mask, (cx, cy), irx, iry, rot = _draw_heirloom_cameo_base(
        enamel_colors=["#d45a78", "#9e2948", "#61192e", "#361022", "#1e0916"],
        enamel_center_offset=(-15, -35),
        pearl_tint="#f9d2dc",
        crown_gem_colors=["#ffe6ea", "#e05a74", "#8a203b", "#3a0e1d"],
        back_ribbon_colors=["#fff5cc", "#e8b96a", "#b56f3d", "#6e3838"],
    )

    art = Image.new("RGBA", canvas.size, (0, 0, 0, 0))
    # Warm golden-rose inner radiance behind heart-lily
    ip.add_glow_circle(art, (cx, cy - 12), 235, "#ffae8a", intensity=0.48, behind=False)
    ip.add_glow_circle(art, (cx, cy - 30), 140, "#fff0bd", intensity=0.35, behind=False)

    # Sculpted crimson-rose heart emblem formed larger to command the cameo
    hc = (cx, cy - 18)
    hl = ip.bezier_points((hc[0], hc[1] - 78), (hc[0] - 118, hc[1] - 242),
                          (hc[0] - 260, hc[1] - 50), (hc[0], hc[1] + 206), steps=44)
    hr = ip.bezier_points((hc[0], hc[1] + 206), (hc[0] + 260, hc[1] - 50),
                          (hc[0] + 118, hc[1] - 242), (hc[0], hc[1] - 78), steps=44)
    ip.draw_polygon(art, hl + hr,
                    ["#ffe6ec", "#f47896", "#c92b52", "#781935", "#360c1d"],
                    radial_center=(hc[0] - 58, hc[1] - 66), radial_radius=290,
                    edge=INK, width=9)
    # Glossy crescent highlight hugging upper-left heart lobe
    hl_arc = ip.bezier_points((hc[0] - 164, hc[1] - 54), (hc[0] - 144, hc[1] - 134),
                              (hc[0] - 72, hc[1] - 138), (hc[0] - 32, hc[1] - 96), steps=24)
    ip.draw_stroke(art, hl_arc, "#ffdce4", 12, opacity=0.60)

    # Larger luminous blooming pearl-and-rose lily petals emerging boldly from the heart
    lbase = (cx, cy + 72)
    lily_petals = [
        ((cx - 168, cy - 38), 78, -0.22, ["#fff9f5", "#f9d6df", "#d45478", "#7a1b39"]),
        ((cx + 168, cy - 38), 78, 0.22, ["#fff5f0", "#f4cad5", "#bf4166", "#691532"]),
        ((cx - 88, cy - 168), 80, -0.10, ["#ffffff", "#ffecf0", "#ea7c98", "#9e2549"]),
        ((cx + 88, cy - 168), 80, 0.10, ["#fffdf5", "#fde4ea", "#de6888", "#891f3e"]),
        ((cx, cy - 186), 88, 0.0, ["#ffffff", "#fff8ea", "#f7bfd0", "#c94266"]),
    ]
    for tip, w, curv, cols in lily_petals:
        ip.draw_petal(art, lbase, tip, w, curve=curv, colors=cols, vein_color="#fffde8", edge=INK, edge_width=6)

    # Glowing golden stamens & pearl heart center
    for dx, dy in ((-36, -104), (-14, -128), (16, -126), (38, -98)):
        ip.draw_stroke(art, [lbase, (lbase[0] + dx, lbase[1] + dy)], ip.GOLD_LIGHT, 6)
        ip.draw_ellipse(art, (lbase[0] + dx - 10, lbase[1] + dy - 10, lbase[0] + dx + 10, lbase[1] + dy + 10),
                        [ip.GOLD_HI, ip.GOLD, ip.GOLD_DARK], edge=INK, width=2.5)
    # Soft floating ember petals inside cameo
    for px, py, pr in ((cx - 110, cy + 120, 10), (cx + 122, cy + 92, 9), (cx - 142, cy - 120, 8), (cx + 140, cy - 110, 9)):
        ip.draw_ellipse(art, (px - pr, py - pr * 0.7, px + pr, py + pr * 0.7), "#ffe0a8", opacity=0.85)

    _clip_to_mask(canvas, art, mask)
    _finish_cameo_glass_sheen(canvas, mask, (cx, cy), irx, iry, rot)

    # Flowing champagne-gold silk ribbon wrapping across lower front of the cameo frame
    wrap_r = ip.bezier_points((cx - 310, cy + 130), (cx - 120, cy + 285), (cx + 145, cy + 275), (cx + 318, cy + 80), steps=44)
    ip.draw_ribbon(canvas, wrap_r, [24, 48, 44, 18],
                   ["#fffce6", "#ffe7a3", "#d9924c", "#8f4e3d"], edge=INK, edge_width=6)
    ip.draw_stroke(canvas, wrap_r[4:-4], "#fffbe8", 5, opacity=0.78)

    # Exterior warm sparkles
    ip.draw_glint(canvas, (cx + 218, cy - 242), 32, 42, "#fff5cc")
    ip.draw_glint(canvas, (cx - 210, cy + 178), 26, 32, "#ffe0e8")
    ip.draw_glint(canvas, (cx, cy - 28), 22, 26, "#fffbe8")
    return _finalize_relic(canvas, seed=103)


# ---------------------------------------------------------------------------
# 4. PAIN (痛苦) — thorny silver-obsidian stiletto rose stem piercing cracked ruby heart
# ---------------------------------------------------------------------------

def _draw_tapered_fissure(
    canvas: Image.Image,
    pts: list[tuple[float, float]],
    widths: list[float],
    bevel_color: str = "#ffd2b8",
) -> None:
    """Paint a razor-sharp tapered crystal fracture fissure with crisp lit glass bevel edge."""
    arr_pts = [np.asarray(p, dtype=np.float32) for p in pts]
    n = len(arr_pts)
    ws = np.interp(np.linspace(0, 1, n), np.linspace(0, 1, len(widths)), widths).tolist()
    left, right = [], []
    bevel_edge = []
    for i, p in enumerate(arr_pts):
        tang = arr_pts[min(n - 1, i + 1)] - arr_pts[max(0, i - 1)]
        ln = max(1e-4, float(np.linalg.norm(tang)))
        norm = np.array([-tang[1] / ln, tang[0] / ln], dtype=np.float32)
        h = ws[i] * 0.5
        left.append((float(p[0] + norm[0] * h), float(p[1] + norm[1] * h)))
        right.append((float(p[0] - norm[0] * h), float(p[1] - norm[1] * h)))
        bevel_edge.append((float(p[0] + norm[0] * (h + 2.5)), float(p[1] + norm[1] * (h + 2.5))))
    # Warm golden-rose inner refraction glow tightly behind fissure
    glow_l = Image.new("RGBA", canvas.size, (0, 0, 0, 0))
    ip.draw_polygon(glow_l, left + right[::-1], ip.rgba("#ffcf99", 155))
    canvas.alpha_composite(glow_l.filter(ImageFilter.GaussianBlur(5)))
    # Dark sharp tapered chasm
    ip.draw_polygon(canvas, left + right[::-1], INK_DEEP)
    # Razor-thin bright fractured glass rim glint along one lip
    ip.draw_stroke(canvas, bevel_edge, bevel_color, 3.0, opacity=0.92)


def draw_pain() -> Image.Image:
    canvas = ip.new_relic_canvas(SIZE)

    # ONE exact collinear piercing axis passing straight through heart center (500, 506) at 43°!
    center = np.array([500.0, 506.0], dtype=np.float32)
    ang = math.radians(43.0)
    u = np.array([math.cos(ang), -math.sin(ang)], dtype=np.float32)   # up-right along stem
    v = np.array([-u[1], u[0]], dtype=np.float32)                       # perpendicular

    def ax(s: float, t: float = 0.0) -> tuple[float, float]:
        p = center + u * s + v * t
        return (float(p[0]), float(p[1]))

    # Rear segment of thorny rose-stem emerging strictly collinearly top-right
    stem_back = [ax(160, 0), ax(250, 0), ax(345, 0), ax(430, 0)]
    ip.draw_ribbon(canvas, stem_back, [28, 25, 21, 17],
                   ["#e6e8f2", "#8b86a8", "#3e2f4a", "#1f1529"], edge=INK, edge_width=7)
    # Sharp metallic thorns branching cleanly off collinear stem
    for s_pos, side, len_t in ((248, -1, 68), (314, 1, 74), (372, -1, 62)):
        pts = [ax(s_pos - 16, 0), ax(s_pos + 18, 0), ax(s_pos + 36, side * len_t)]
        ip.draw_polygon(canvas, pts, [ip.SILVER_HI, ip.SILVER_MID, "#2c1e38"],
                        start=pts[2], end=pts[0], edge=INK, width=5)

    # Lush layered crimson-and-silver metallic rose bud crowning the stem tip
    bud_b = ax(408, 0)
    ip.draw_petal(canvas, bud_b, ax(530, -14), 76, curve=-0.22,
                  colors=["#ffc2d2", "#ba2d4e", "#521226"], edge=INK, edge_width=6)
    ip.draw_petal(canvas, bud_b, ax(518, 52), 70, curve=0.20,
                  colors=["#ffe6ec", "#d84466", "#661730"], edge=INK, edge_width=6)
    ip.draw_petal(canvas, bud_b, ax(552, 18), 66, curve=-0.06,
                  colors=["#fff0f4", "#e35b7c", "#7a1b39"], edge=INK, edge_width=5)
    ip.draw_petal(canvas, bud_b, ax(482, -52), 54, curve=0.26,
                  colors=["#dfe2f0", "#766c91", "#2c1f3b"], edge=INK, edge_width=5)
    bud_c = ax(476, 12)
    ip.draw_ellipse(canvas, (bud_c[0] - 24, bud_c[1] - 24, bud_c[0] + 24, bud_c[1] + 24),
                    ["#ffeef2", "#d84466", "#5e142a"],
                    radial_center=(bud_c[0] - 6, bud_c[1] - 8), radial_radius=32, edge=INK, width=4)

    # Hero cracked crimson-ruby faceted crystal heart drop
    left_lobe = ip.bezier_points((500, 355), (345, 165), (155, 345), (500, 815), steps=44)
    right_lobe = ip.bezier_points((500, 815), (845, 345), (655, 165), (500, 355), steps=44)
    heart_poly = left_lobe + right_lobe
    heart_mask = ip.poly_mask((SIZE, SIZE), heart_poly, ss=2)

    ip.draw_polygon(canvas, heart_poly, "#3a0e1d", edge=INK, width=16)
    # Jewel-faceted heart interior planes
    facets = [
        ([(500, 355), (360, 270), (242, 365), (420, 480)], ["#ffd4df", "#e65b78", "#9e2444"]),
        ([(360, 270), (500, 355), (420, 480), (490, 550)], ["#ff8fa8", "#c93858", "#751a36"]),
        ([(242, 365), (275, 540), (500, 815), (420, 480)], ["#e04d6c", "#961e3e", "#4a1024"]),
        ([(500, 355), (645, 275), (755, 370), (585, 490)], ["#ff7a96", "#b82d4d", "#5e152c"]),
        ([(755, 370), (725, 540), (500, 815), (585, 490)], ["#a82444", "#5c1428", "#2d0a1a"]),
        ([(420, 480), (500, 355), (585, 490), (500, 695)], ["#ff9ab2", "#d13b5c", "#781c38"]),
    ]
    gem_layer = Image.new("RGBA", (SIZE, SIZE), (0, 0, 0, 0))
    for f_pts, f_cols in facets:
        ip.draw_polygon(gem_layer, f_pts, f_cols,
                        start=f_pts[0], end=f_pts[2], edge=ip.rgba("#3a0e1c", 145), width=4)
    # Crisp facet ridge glints
    ip.draw_stroke(gem_layer, [(360, 270), (420, 480), (500, 695)], "#ffc8d6", 4.5, opacity=0.72)
    ip.draw_stroke(gem_layer, [(275, 405), (332, 308), (425, 295)], "#ffffff", 9, opacity=0.68)

    # Razor-sharp tapered crystal fracture fissures radiating organically from the piercing wound!
    wound = ax(-132, 0)
    _draw_tapered_fissure(gem_layer, [wound, (446, 540), (492, 500), (464, 412), (428, 342)], [14, 11, 7, 3.5, 0], "#ffefd6")
    _draw_tapered_fissure(gem_layer, [(492, 500), (558, 536), (620, 520), (684, 560)], [10, 7.5, 3.5, 0], "#ffd8c4")
    _draw_tapered_fissure(gem_layer, [(492, 500), (512, 594), (496, 672), (512, 740)], [9, 6, 3, 0], "#ffe0c8")
    _draw_tapered_fissure(gem_layer, [(446, 540), (382, 520), (324, 468)], [8, 4.5, 0], "#ffd0dc")
    _draw_tapered_fissure(gem_layer, [(558, 536), (590, 460), (642, 412)], [6.5, 3.5, 0], "#ffe6cc")
    # Faint bright piercing axis sheen inside translucent ruby crystal
    ip.draw_stroke(gem_layer, [ax(-150, 0), ax(215, 0)], "#ffcbd6", 5, opacity=0.35)
    _clip_to_mask(canvas, gem_layer, heart_mask)

    # Sharp faceted silver-and-obsidian stiletto blade emerging strictly collinearly bottom-left!
    b_entry = ax(-132, 0)
    b_tip = ax(-522, 0)
    blade_top = [b_tip, ax(-132, -32), b_entry]
    blade_bot = [b_tip, b_entry, ax(-132, 32)]
    ip.draw_polygon(canvas, blade_top, ["#ffffff", "#dce4f7", "#8790b2", "#473c61"],
                    start=b_tip, end=b_entry, edge=INK, width=7)
    ip.draw_polygon(canvas, blade_bot, ["#9ea8c9", "#4f4469", "#241933"],
                    start=b_entry, end=b_tip, edge=INK, width=7)
    ip.draw_stroke(canvas, [b_tip, b_entry], "#ffffff", 5, opacity=0.92)

    # Two tightly seated beveled gold/silver collars wrapping perpendicular to axis at entry & exit!
    for s_ring, w_ring in ((-134, 44), (192, 36)):
        ring = [
            ax(s_ring - 16, -w_ring), ax(s_ring + 14, -w_ring * 0.85),
            ax(s_ring + 14, w_ring * 0.85), ax(s_ring - 16, w_ring),
        ]
        ip.draw_polygon(canvas, ring, ip.GOLD_RAMP, start=ring[0], end=ring[2], edge=INK, width=5)
        ip.draw_stroke(canvas, [ax(s_ring - 2, -w_ring * 0.72), ax(s_ring - 2, w_ring * 0.72)], ip.GOLD_HI, 3.5, opacity=0.75)

    # One delicate glossy ruby teardrop clinging cleanly right beneath the piercing wound
    drop_p = [ax(-168, 34), ax(-196, 62), ax(-204, 86), ax(-174, 86), ax(-160, 62)]
    ip.draw_polygon(canvas, drop_p, ["#ffd4df", "#d13256", "#591228"],
                    radial_center=ax(-178, 56), radial_radius=34, edge=INK, width=4)
    dc = ax(-182, 54)
    ip.draw_ellipse(canvas, (dc[0] - 4, dc[1] - 4, dc[0] + 4, dc[1] + 4), "#ffffff", opacity=0.9)

    ip.draw_glint(canvas, ax(-482, 0), 30, 38, "#fffef0")
    ip.draw_glint(canvas, (356, 308), 32, 40, "#fff5df")
    ip.draw_glint(canvas, (492, 500), 22, 28, "#ffe8b8")
    return _finalize_relic(canvas, seed=104)


# ---------------------------------------------------------------------------
# 5. NAMEPLATE (名牌) — open antique sage-brass tin case brimming with steel dog tags
#    (Echoes artResources/Lily/relics/名牌.png in Lily's dark plum ink & jewel style)
# ---------------------------------------------------------------------------

def _draw_dog_tag(
    canvas: Image.Image,
    cx: float, cy: float,
    w: float, h: float,
    angle_deg: float,
    tint_shift: float = 0.0,
    etched: bool = True,
) -> None:
    """Paint one brushed-steel engraved dog-tag/nameplate with punched hole and rim."""
    r = h * 0.48
    hw = w * 0.5
    pts = []
    # Left semicircle
    for i in range(18):
        a = math.pi * 0.5 + math.pi * i / 17
        pts.append(_rot_pt((cx - hw + r + math.cos(a) * r, cy + math.sin(a) * r), (cx, cy), angle_deg))
    # Right semicircle
    for i in range(18):
        a = -math.pi * 0.5 + math.pi * i / 17
        pts.append(_rot_pt((cx + hw - r + math.cos(a) * r, cy + math.sin(a) * r), (cx, cy), angle_deg))

    # Brushed steel tone shifted slightly for depth layering
    hi = "#f6f5ff" if tint_shift >= 0 else "#d3d6e8"
    mid = "#aeb4c9" if tint_shift >= 0 else "#81869e"
    lo = "#5a5e78" if tint_shift >= 0 else "#423e57"
    ip.draw_polygon(canvas, pts, [hi, mid, "#d7d8e6", lo],
                    start=_rot_pt((cx - hw, cy - r), (cx, cy), angle_deg),
                    end=_rot_pt((cx + hw, cy + r), (cx, cy), angle_deg),
                    edge=INK, width=5.5)
    # Embossed bright inner rim highlight
    inner_pts = [
        _rot_pt((cx - hw + r * 0.9, cy - r * 0.72), (cx, cy), angle_deg),
        _rot_pt((cx + hw - r * 0.9, cy - r * 0.72), (cx, cy), angle_deg),
    ]
    ip.draw_stroke(canvas, inner_pts, "#ffffff", 3.0, opacity=0.68)

    # Punched eyelet hole at left end
    hole = _rot_pt((cx - hw + r * 0.95, cy), (cx, cy), angle_deg)
    hr = r * 0.25
    ip.draw_ellipse(canvas, (hole[0] - hr, hole[1] - hr, hole[0] + hr, hole[1] + hr),
                    [INK_DEEP, "#3a324a"], edge="#d9dce8", width=2.5)

    # Engraved pseudo-script nameplate lines
    if etched:
        for row_y, x0, x1 in ((-r * 0.30, -hw * 0.35, hw * 0.62), (r * 0.05, -hw * 0.28, hw * 0.45), (r * 0.35, -hw * 0.32, hw * 0.56)):
            p0 = _rot_pt((cx + x0, cy + row_y), (cx, cy), angle_deg)
            p1 = _rot_pt((cx + x1, cy + row_y), (cx, cy), angle_deg)
            ip.draw_stroke(canvas, [p0, p1], "#352e45", 2.8, opacity=0.72)


def draw_nameplate() -> Image.Image:
    canvas = ip.new_relic_canvas(SIZE)

    # Isometric 3/4 box geometry (flush hinge strictly along back-right edge BR -> FR!)
    BL = (122.0, 488.0)
    BR = (446.0, 342.0)
    FR = (882.0, 536.0)
    FL = (558.0, 696.0)
    box_h = 208.0
    BL_b = (BL[0] + 4, BL[1] + box_h)
    FL_b = (FL[0] + 2, FL[1] + box_h + 10)
    FR_b = (FR[0] - 6, FR[1] + box_h)

    # Raised hinged lid pivoting strictly along the BR -> FR back-right edge!
    # Lift vector tilts upward and slightly right for crisp open-tin perspective
    lid_dx, lid_dy = 48.0, -212.0
    L_BR = (BR[0] + lid_dx, BR[1] + lid_dy)
    L_FR = (FR[0] + lid_dx, FR[1] + lid_dy)
    # Lid depth thickness pointing forward-right in perspective
    tdx, tdy = -42.0, -28.0
    L_outer_br = (L_BR[0] + tdx, L_BR[1] + tdy)
    L_outer_fr = (L_FR[0] + tdx, L_FR[1] + tdy)
    L_hinge_bl = (BR[0] + tdx * 0.55, BR[1] + tdy * 0.55)

    # Top beveled rim of open lid
    ip.draw_polygon(canvas, [L_outer_br, L_outer_fr, L_FR, L_BR],
                    ["#bad4a9", "#8eab84", "#5c7a5f"], start=L_outer_br, end=L_FR, edge=INK, width=8)
    # Inner face of lid facing viewer (with deep sage shadow & rim border)
    ip.draw_polygon(canvas, [BR, FR, L_FR, L_BR],
                    ["#7f9e79", "#5c7a5e", "#405845", "#293832"],
                    start=L_BR, end=FR, edge=INK, width=9)
    # Outer left-edge thickness of lid connecting to BR hinge
    ip.draw_polygon(canvas, [L_hinge_bl, BR, L_BR, L_outer_br],
                    ["#9ab58d", "#627f62", "#3a4f40"], start=L_outer_br, end=BR, edge=INK, width=8)
    # Recessed embossed inner panel on open lid
    ip.draw_polygon(canvas, [
        (BR[0] + 24, BR[1] - 18), (FR[0] - 22, FR[1] - 32),
        (L_FR[0] - 26, L_FR[1] + 28), (L_BR[0] + 22, L_BR[1] + 32),
    ], ["#5b785d", "#3d5342"], start=L_BR, end=FR, edge="#a7c499", width=4)
    # Bright specular edge along top lip of open lid
    ip.draw_stroke(canvas, [L_BR, L_FR], "#eef5db", 7, opacity=0.78)
    # Brass clasp lip notch centered on front of lid
    mid_x = (L_BR[0] + L_FR[0]) * 0.5
    mid_y = (L_BR[1] + L_FR[1]) * 0.5
    ip.draw_polygon(canvas, [
        (mid_x - 36, mid_y - 12), (mid_x + 42, mid_y + 22),
        (mid_x + 36, mid_y + 44), (mid_x - 42, mid_y + 10),
    ], ip.GOLD_RAMP, start=(mid_x - 36, mid_y - 12), end=(mid_x + 36, mid_y + 44), edge=INK, width=4)

    # Deep plum-velvet interior cavity behind tags (grounded depth, no flat black hole!)
    ip.draw_polygon(canvas, [BL, BR, FR, FL], ["#543d63", "#31203d", "#1d1229"],
                    start=BR, end=FL, edge=INK, width=8)

    # Overflowing layered pile of brushed-steel engraved dog-tags / nameplates!
    tags_spec = [
        (320, 488, 184, 80, -24, -1, True),
        (456, 434, 192, 84, 9, -1, True),
        (594, 466, 190, 82, 18, -1, True),
        (728, 506, 186, 80, -10, -1, True),
        (268, 526, 178, 78, 32, 0, True),
        (404, 514, 196, 86, -8, 1, True),
        (542, 512, 196, 86, 12, -1, True),
        (680, 540, 190, 82, -22, 0, True),
        (364, 574, 192, 84, 6, 1, True),
        (496, 582, 202, 90, -14, 1, True),
        (634, 594, 196, 86, 20, 1, True),
        (466, 468, 206, 92, -3, 1, True),
        (612, 542, 208, 92, 32, 1, True),
    ]
    for cx_t, cy_t, wt, ht, ang, tsh, etch in tags_spec:
        _draw_dog_tag(canvas, cx_t, cy_t, wt, ht, ang, tint_shift=tsh, etched=etch)

    # Front & left walls of the antique sage-brass tin case
    ip.draw_polygon(canvas, [BL, FL, FL_b, BL_b],
                    ["#8ca986", "#5e7d5f", "#405745", "#293731"],
                    start=BL, end=FL_b, edge=INK, width=9)
    ip.draw_polygon(canvas, [FL, FR, FR_b, FL_b],
                    ["#698768", "#48614e", "#2d3d35", "#1f2a27"],
                    start=FL, end=FR_b, edge=INK, width=9)

    # Antique champagne-brass rim lip & vertical seam highlight
    ip.draw_stroke(canvas, [BL, FL, FR], ip.GOLD_LIGHT, 10, opacity=0.90)
    ip.draw_stroke(canvas, [BL, FL, FR], INK_DEEP, 3, opacity=0.55)
    ip.draw_stroke(canvas, [FL, FL_b], "#a5c299", 5, opacity=0.55)
    # Recessed lower decorative molding groove
    ip.draw_stroke(canvas, [(BL[0] + 6, BL[1] + 58), (FL[0], FL[1] + 58), (FR[0] - 4, FR[1] + 58)],
                   "#233029", 9, opacity=0.68)
    ip.draw_stroke(canvas, [(BL[0] + 6, BL[1] + 64), (FL[0], FL[1] + 64), (FR[0] - 4, FR[1] + 64)],
                   "#b9d1aa", 4, opacity=0.45)

    # Delicate gold bead chain draped playfully over the front lip onto the sage box!
    chain_pts = ip.bezier_points((412, 576), (484, 650), (508, 760), (568, 742), steps=30)
    chain_pts2 = ip.bezier_points((568, 742), (618, 728), (642, 668), (664, 594), steps=26)
    for px, py in (chain_pts[::2] + chain_pts2[1::2]):
        ip.draw_ellipse(canvas, (px - 7.5, py - 7.5, px + 7.5, py + 7.5),
                        [ip.GOLD_HI, ip.GOLD, ip.GOLD_DARK], edge=INK_DEEP, width=2.2)

    # Subtle brushed steel corner scuffs strictly clipped INSIDE box faces (no floating tabs!)
    wall_mask = ip.poly_mask((SIZE, SIZE), [BL, FL, FR, FR_b, FL_b, BL_b], ss=2)
    scuffs = Image.new("RGBA", (SIZE, SIZE), (0, 0, 0, 0))
    for ch in (
        [(180, 560), (222, 582), (208, 602), (174, 582)],
        [(486, 858), (546, 886), (540, 902), (476, 874)],
        [(774, 650), (814, 632), (824, 650), (784, 668)],
    ):
        ip.draw_polygon(scuffs, ch, ["#cfd3e2", "#7e8296"], start=ch[0], end=ch[2],
                        edge=ip.rgba("#28302b", 180), width=2.5)
    _clip_to_mask(canvas, scuffs, wall_mask)

    # Flush small brass corner/clasp plates along front/side seam
    clasp = [(608, 706), (702, 658), (702, 718), (608, 766)]
    ip.draw_polygon(canvas, clasp, ip.GOLD_RAMP, start=(608, 706), end=(702, 766), edge=INK, width=5)
    ip.draw_ellipse(canvas, (648, 704, 662, 718), [ip.GOLD_HI, ip.GOLD_DARK], edge=INK_DEEP, width=2)

    # Sharp specular sparkle glints on hero silver tags & brass clasp
    ip.draw_glint(canvas, (466, 446), 28, 34, "#ffffff")
    ip.draw_glint(canvas, (628, 562), 24, 30, "#fff5cc")
    ip.draw_glint(canvas, (654, 716), 16, 20, "#fffbe1")
    return _finalize_relic(canvas, seed=105)


# ---------------------------------------------------------------------------
# 6. TRAIN FROM THE PAST (来自过往的列车) — sapphire & gold celestial steam locomotive
# ---------------------------------------------------------------------------

def draw_train_from_the_past() -> Image.Image:
    canvas = ip.new_relic_canvas(SIZE)

    # Softly billowing organic cloud plume rising from smokestack (no hard feather blades!)
    cloud_blobs = [
        (428, 224, 58, 50), (478, 178, 76, 64), (558, 148, 94, 78),
        (658, 134, 108, 86), (758, 156, 98, 76), (842, 198, 76, 62),
        (788, 232, 74, 56), (688, 214, 78, 58), (576, 206, 68, 52),
    ]
    cloud_mask = Image.new("L", (SIZE, SIZE), 0)
    for bx, by, rx_c, ry_c in cloud_blobs:
        ImageDraw.Draw(cloud_mask).ellipse((bx - rx_c, by - ry_c, bx + rx_c, by + ry_c), fill=255)
    cloud_mask = cloud_mask.filter(ImageFilter.GaussianBlur(2.0)).point(lambda p: 255 if p > 110 else 0)
    cloud_mask = cloud_mask.filter(ImageFilter.GaussianBlur(1.2))
    # Outer plum contour strictly wrapping the unified cloud silhouette (no inner seams!)
    c_dil = cv2.dilate(np.asarray(cloud_mask), cv2.getStructuringElement(cv2.MORPH_ELLIPSE, (15, 15)))
    c_ink = Image.new("RGBA", (SIZE, SIZE), ip.rgba(INK))
    c_ink.putalpha(Image.fromarray(c_dil))
    canvas.alpha_composite(c_ink)
    # Luminous cream-to-lavender volumetric cloud shading
    cloud_layer = Image.new("RGBA", (SIZE, SIZE), (0, 0, 0, 0))
    ip.fill_mask_linear(
        cloud_layer, cloud_mask,
        ["#fffdf5", "#f2e7ff", "#c7b2e6", "#8370ad", "#4f3e78"],
        (460, 72), (820, 260),
    )
    # Soft backlit cream puff domes on upper edge
    puffs_hi = Image.new("RGBA", (SIZE, SIZE), (0, 0, 0, 0))
    for bx, by, br in ((486, 166, 56), (574, 134, 72), (674, 122, 82), (768, 146, 66)):
        ip.draw_ellipse(puffs_hi, (bx - br, by - br * 0.72, bx + br, by + br * 0.72),
                        [ip.rgba("#fff8e6", 170), ip.rgba("#fff8e6", 0)],
                        radial_center=(bx - 12, by - 16), radial_radius=br)
    _clip_to_mask(cloud_layer, puffs_hi, cloud_mask)
    canvas.alpha_composite(cloud_layer)

    # Perspective railway track receding cleanly beneath the locomotive along (-1, +0.57) axis
    track_poly = [(68, 922), (558, 642), (664, 704), (218, 962)]
    ip.draw_polygon(canvas, track_poly, ["#2e2240", "#171026"], start=(68, 922), end=(664, 704), edge=INK, width=6)
    # Wooden sleepers perpendicular to rails
    for k in range(7):
        t = k / 6.0
        l_p = (96 + (540 - 96) * t, 916 + (656 - 916) * t)
        r_p = (224 + (646 - 224) * t, 954 + (712 - 954) * t)
        ip.draw_stroke(canvas, [l_p, r_p], "#5b4263", 10 - t * 3, opacity=0.72)
    # Aligned gleaming golden steel rails
    ip.draw_stroke(canvas, [(84, 926), (566, 650)], ip.GOLD_LIGHT, 10)
    ip.draw_stroke(canvas, [(206, 958), (654, 702)], ip.GOLD, 10)

    # Rear cab box & glowing warm amber arched window (right-rear 3/4 view)
    cab = [(580, 290), (802, 240), (866, 286), (866, 616), (620, 742), (574, 650)]
    ip.draw_polygon(canvas, cab, ["#4e6a9c", "#2d3f6e", "#1d274a", "#141a33"],
                    start=(580, 290), end=(866, 616), edge=INK, width=9)
    # Roof eave
    ip.draw_polygon(canvas, [(546, 284), (806, 224), (886, 286), (618, 344)],
                    [ip.GOLD_LIGHT, ip.GOLD, ip.GOLD_DARK, "#5c3336"],
                    start=(546, 284), end=(886, 286), edge=INK, width=8)
    # Warm glowing cab window
    win = [(712, 366), (812, 342), (812, 468), (712, 496)]
    ip.draw_polygon(canvas, win, ["#fffce6", "#ffd97d", "#e0873c", "#8c3c2a"],
                    radial_center=(754, 412), radial_radius=88, edge=ip.GOLD_DARK, width=6)
    ip.draw_stroke(canvas, [(762, 354), (762, 482)], INK_DEEP, 4)

    # Large brass-rimmed rear driving wheels with crisp visible spokes
    for wx, wy, wr in ((768, 636, 86), (632, 718, 72)):
        ip.draw_ellipse(canvas, (wx - wr * 0.72, wy - wr, wx + wr * 0.72, wy + wr),
                        ["#5e5575", "#261d36"], edge=INK, width=7)
        ip.draw_ellipse(canvas, (wx - wr * 0.56, wy - wr * 0.80, wx + wr * 0.56, wy + wr * 0.80),
                        ip.GOLD_RAMP, start=(wx - 20, wy - wr), end=(wx + 20, wy + wr), edge=INK, width=4)
        ip.draw_ellipse(canvas, (wx - wr * 0.42, wy - wr * 0.62, wx + wr * 0.42, wy + wr * 0.62),
                        "#1a1428", edge=INK_DEEP, width=2)
        for sp_i in range(8):
            sa = sp_i * math.pi / 4.0
            ip.draw_stroke(canvas, [(wx, wy), (wx + math.cos(sa) * wr * 0.40, wy + math.sin(sa) * wr * 0.58)],
                           ip.GOLD_LIGHT if sp_i % 2 == 0 else ip.GOLD_MID, 4.5)
        ip.draw_ellipse(canvas, (wx - 11, wy - 14, wx + 11, wy + 14), ip.GOLD_HI, edge=INK, width=2.5)

    # Main cylindrical midnight-sapphire boiler surging toward lower-left
    boiler = [
        (338, 386), (634, 294), (694, 422), (664, 594), (402, 742), (242, 622), (248, 466),
    ]
    ip.draw_polygon(canvas, boiler,
                    ["#9bc3f0", "#557ec2", "#2f4785", "#1c2650", "#141833"],
                    start=(380, 350), end=(620, 680), edge=INK, width=10)
    # Specular sheen strip along upper sapphire boiler cylinder
    ip.draw_stroke(canvas, [(386, 408), (618, 336)], "#cfe8ff", 14, opacity=0.45)
    # Curved golden boiler bands wrapping over cylinder with brass rivets
    for t in (0.28, 0.56, 0.82):
        bx = 340 + (620 - 340) * t
        by = 385 + (298 - 385) * t
        pts = ip.bezier_points((bx, by), (bx + 90, by + 62), (bx + 104, by + 168), (bx + 42, by + 258), steps=28)
        ip.draw_ribbon(canvas, pts, [14, 18, 16, 12], ip.GOLD_RAMP, edge=INK, edge_width=4)
    # Small ornate brass steam dome crowning boiler mid-section
    ip.draw_ellipse(canvas, (478, 286, 566, 366), ip.GOLD_RAMP,
                    radial_center=(506, 306), radial_radius=60, edge=INK, width=6)
    ip.draw_ellipse(canvas, (496, 296, 530, 320), "#fffce6", opacity=0.65)

    # Fluted antique brass smokestack crowning the boiler
    stack_pts = [(368, 252), (476, 240), (452, 306), (456, 404), (382, 408), (386, 308)]
    ip.draw_polygon(canvas, stack_pts, ip.GOLD_RAMP,
                    start=(368, 252), end=(476, 404), edge=INK, width=8)
    ip.draw_ellipse(canvas, (366, 232, 478, 268), ["#241833", "#4e3e63", "#120b1f"],
                    edge=ip.GOLD_LIGHT, width=5)

    # Round boiler smokebox face facing lower-left
    fx, fy, fr = 336.0, 580.0, 146.0
    ip.draw_ellipse(canvas, (fx - fr * 0.94, fy - fr, fx + fr * 0.94, fy + fr),
                    ["#485c91", "#232e58", "#161b38", "#0f1126"],
                    radial_center=(fx - 38, fy - 42), radial_radius=fr * 1.4,
                    edge=INK, width=10)
    # Beveled gold smokebox ring + center door rivets
    ip.draw_arc_band(canvas, (fx, fy), fr * 0.80, fr * 0.96, 0, 360, ip.GOLD_RAMP,
                     edge=INK, edge_width=5, grad_start=(fx - fr, fy - fr), grad_end=(fx + fr, fy + fr))
    ip.draw_ellipse(canvas, (fx - fr * 0.62, fy - fr * 0.66, fx + fr * 0.62, fy + fr * 0.66),
                    ["#6985bd", "#354a80", "#1b2447"],
                    radial_center=(fx - 26, fy - 28), radial_radius=fr * 0.9, edge=INK, width=5)

    # True 3D triangular wedge cowcatcher tucked squarely beneath smokebox & aligned onto rails!
    beam_l, beam_r = (254, 712), (416, 756)
    wedge_tip = (206, 868)
    rail_l = (162, 846)
    rail_r = (318, 910)
    # Recessed dark cowcatcher wedge sides
    ip.draw_polygon(canvas, [beam_l, beam_r, rail_r, wedge_tip, rail_l],
                    ["#3d2e52", "#1c142b"], edge=INK, width=8)
    # Sloped gold pilot ribs fanning cleanly from horizontal top beam down onto the rail apron!
    for k in range(6):
        t = k / 5.0
        p0 = (beam_l[0] + (beam_r[0] - beam_l[0]) * t, beam_l[1] + (beam_r[1] - beam_l[1]) * t)
        if t <= 0.5:
            u2 = t * 2.0
            p1 = (rail_l[0] + (wedge_tip[0] - rail_l[0]) * u2, rail_l[1] + (wedge_tip[1] - rail_l[1]) * u2)
        else:
            u2 = (t - 0.5) * 2.0
            p1 = (wedge_tip[0] + (rail_r[0] - wedge_tip[0]) * u2, wedge_tip[1] + (rail_r[1] - wedge_tip[1]) * u2)
        ip.draw_stroke(canvas, [p0, p1], ip.GOLD_LIGHT if k % 2 == 0 else ip.GOLD_MID, 9.5)
        ip.draw_stroke(canvas, [p0, p1], INK_DEEP, 2.5, opacity=0.45)
    # Sturdy brass buffer beam right under smokebox rim + bottom wedge rim
    ip.draw_ribbon(canvas, [beam_l, beam_r], [24, 24], ip.GOLD_RAMP, edge=INK, edge_width=5)
    ip.draw_stroke(canvas, [rail_l, wedge_tip, rail_r], ip.GOLD_LIGHT, 9)

    # Iconic glowing golden headlamp starburst right on top/front of smokebox!
    hx, hy = 304.0, 444.0
    ip.add_glow_circle(canvas, (hx - 46, hy + 18), 210, "#ffdd88", intensity=0.58, behind=False)
    ip.draw_ellipse(canvas, (hx - 54, hy - 58, hx + 54, hy + 58), ip.GOLD_RAMP,
                    start=(hx - 50, hy - 50), end=(hx + 50, hy + 50), edge=INK, width=7)
    ip.draw_ellipse(canvas, (hx - 36, hy - 40, hx + 36, hy + 40),
                    ["#ffffff", "#fff9d1", "#ffd266", "#e0873c"],
                    radial_center=(hx - 8, hy - 8), radial_radius=44, edge=INK_DEEP, width=3)
    # Sweeping starlight rays from headlamp
    ray_layer = Image.new("RGBA", canvas.size, (0, 0, 0, 0))
    ip.draw_polygon(ray_layer, [(hx - 14, hy - 18), (68, 338), (94, 578), (hx - 10, hy + 26)],
                    [ip.rgba("#fff7cc", 145), ip.rgba("#fff7cc", 0)],
                    start=(hx, hy), end=(80, 460))
    canvas.alpha_composite(ray_layer)
    ip.draw_glint(canvas, (hx, hy), 66, 82, "#fffef0")
    ip.draw_glint(canvas, (226, 610), 22, 28, "#dbeaff")
    ip.draw_glint(canvas, (766, 398), 20, 26, "#ffe9a8")
    return _finalize_relic(canvas, seed=106)


# ---------------------------------------------------------------------------
# 7. CRITICAL VAIL (重击面纱) — twilight-plum lace veil bisected by critical gold slash
# ---------------------------------------------------------------------------

def draw_critical_vail() -> Image.Image:
    canvas = ip.new_relic_canvas(SIZE)

    # Flowing scalloped gossamer twilight-plum veil draped from top-center gold tiara clasp
    top_l, top_r = (368, 178), (656, 178)
    left_edge = ip.bezier_points(top_l, (228, 360), (156, 560), (186, 788), steps=36)
    right_edge = ip.bezier_points((838, 788), (868, 560), (796, 360), top_r, steps=36)
    # Ornate scalloped bottom hem
    hem = []
    for i in range(49):
        t = i / 48.0
        hx = 186 + (838 - 186) * t
        scallop = abs(math.sin(t * math.pi * 6.0)) * 46.0
        arch = -math.sin(t * math.pi) * 32.0
        hem.append((hx, 788 + scallop + arch))
    veil_poly = left_edge + hem + right_edge
    veil_mask = ip.poly_mask((SIZE, SIZE), veil_poly, ss=2)

    # Base twilight-plum sheer silk gradient
    ip.draw_polygon(canvas, veil_poly, "#2b1c40", edge=INK, width=10)
    ip.fill_mask_linear(
        canvas, veil_mask,
        ["#8d75b5", "#5a427f", "#34224f", "#1e1333", "#4c3670"],
        (260, 180), (800, 820), opacity=0.92,
    )

    # Volumetric draped pleated satin folds (deep shadow troughs + luminous sheen ridges)
    folds = Image.new("RGBA", (SIZE, SIZE), (0, 0, 0, 0))
    for fx0, fx1, alpha, col in (
        (396, 240, 145, "#190f2b"), (436, 326, 165, "#baa4e8"),
        (482, 428, 155, "#160d26"), (512, 512, 175, "#ccb8f2"),
        (556, 616, 155, "#160d26"), (606, 722, 155, "#a790d6"),
        (638, 792, 140, "#190f2b"),
    ):
        pts = ip.bezier_points((fx0, 186), (fx0 * 0.55 + fx1 * 0.45, 480), (fx1, 660), (fx1, 860), steps=30)
        ip.draw_ribbon(folds, pts, [18, 66, 90, 104], [ip.rgba(col, alpha), ip.rgba(col, alpha // 2)], edge=None)

    # Subtle translucent filigree lace eyelets along lower third only (avoids stiff grid!)
    for idx in range(3, 46, 6):
        hx, hy = hem[idx]
        ip.draw_ellipse(folds, (hx - 20, hy - 74, hx + 20, hy - 34), "#cbb8ed", opacity=0.22, edge="#e4d6ff", width=2.2)
        ip.draw_ellipse(folds, (hx - 7, hy - 61, hx + 7, hy - 47), "#fff2c2", opacity=0.42)
    # Embroidered champagne-gold scalloped trim along hem
    ip.draw_stroke(folds, [(x, y - 22) for (x, y) in hem], ip.GOLD_LIGHT, 7, opacity=0.84)
    ip.draw_stroke(folds, hem, ip.GOLD, 12, opacity=0.94)
    for idx in range(4, 48, 8):
        hx, hy = hem[idx]
        ip.draw_ellipse(folds, (hx - 9, hy - 30, hx + 9, hy - 12), [ip.GOLD_HI, ip.GOLD_MID], edge=INK_DEEP, width=2)
    _clip_to_mask(canvas, folds, veil_mask)

    # Ornate top gold-and-pearl tiara/clasp gathering the veil
    tiara = [
        (356, 198), (382, 148), (434, 168), (512, 92), (590, 168), (642, 148), (668, 198), (512, 224),
    ]
    ip.draw_polygon(canvas, tiara, ip.GOLD_RAMP, start=(356, 100), end=(668, 224), edge=INK, width=8)
    _draw_pearl(canvas, 512, 162, 26, tint="#e8dcff")
    _draw_pearl(canvas, 424, 184, 17, tint="#dcd1f7")
    _draw_pearl(canvas, 600, 184, 17, tint="#dcd1f7")

    # Hero RAZOR-BRIGHT diagonal champagne-gold critical slash bisecting the veil!
    slash_pts = ip.bezier_points((132, 742), (390, 560), (636, 404), (904, 244), steps=44)
    # Soft outer golden-rose energy bloom behind slash
    bloom = Image.new("RGBA", (SIZE, SIZE), (0, 0, 0, 0))
    ip.draw_ribbon(bloom, slash_pts, [8, 56, 68, 10],
                   [ip.rgba("#ffda80", 0), ip.rgba("#ff9bb2", 140), ip.rgba("#fff4c2", 180), ip.rgba("#ffda80", 0)],
                   edge=None)
    canvas.alpha_composite(bloom.filter(ImageFilter.GaussianBlur(14)))
    # Dark separation split line inside veil
    ip.draw_ribbon(canvas, slash_pts, [2, 20, 22, 2], INK_DEEP, edge=None)
    # Blazing metallic gold-to-pure-white crescent blade flash
    ip.draw_ribbon(canvas, slash_pts, [4, 28, 32, 4],
                   ["#ffda80", "#ffffff", "#fff9d6", "#ffda80"], edge=None)
    ip.draw_stroke(canvas, slash_pts, "#ffffff", 7, opacity=0.98)

    # Glittering fractured shard sparks flying off the slash center
    for pts in (
        [(460, 446), (484, 412), (496, 448)],
        [(568, 526), (604, 514), (590, 550)],
        [(372, 578), (350, 616), (390, 608)],
        [(652, 348), (688, 322), (674, 366)],
    ):
        ip.draw_polygon(canvas, pts, ["#ffffff", "#fff0b8", "#d87d98"],
                        start=pts[0], end=pts[2], edge=INK_DEEP, width=2)

    ip.draw_glint(canvas, (526, 480), 92, 118, "#fffef5", rotation_deg=-22)
    ip.draw_glint(canvas, (776, 322), 34, 42, "#fff5cc")
    ip.draw_glint(canvas, (238, 672), 26, 34, "#ffe6f0")
    return _finalize_relic(canvas, seed=107)


# ---------------------------------------------------------------------------
# 8. BLUE SHIRT (蓝色衣装) — tailored dawn-sapphire officer's dress tunic & gold piping
# ---------------------------------------------------------------------------

def draw_blue_shirt() -> Image.Image:
    canvas = ip.new_relic_canvas(SIZE)

    # Sculpted shoulders & folded sleeves of a tailored dawn-sapphire dress tunic
    tunic_poly = [
        (392, 198), (512, 232), (632, 198),       # neck opening
        (802, 294), (898, 434), (776, 540),       # right shoulder & folded sleeve
        (728, 476), (748, 822), (512, 876),       # right waist/hem
        (276, 822), (296, 476), (248, 540),       # left waist/hem & sleeve
        (126, 434), (222, 294),                   # left shoulder
    ]
    tunic_mask = ip.poly_mask((SIZE, SIZE), tunic_poly, ss=2)
    ip.draw_polygon(canvas, tunic_poly, "#1d2c57", edge=INK, width=12)
    ip.fill_mask_linear(
        canvas, tunic_mask,
        ["#8ec2f5", "#4c80cc", "#2d4c91", "#1d2b57", "#2b3e7a"],
        (220, 220), (820, 820),
    )

    # Rich tailoring folds, shadow creases & silk sheen clipped inside tunic
    folds = Image.new("RGBA", (SIZE, SIZE), (0, 0, 0, 0))
    # Chest specular dome highlights
    ip.draw_ellipse(folds, (268, 300, 492, 560),
                    [ip.rgba("#b5dcff", 110), ip.rgba("#b5dcff", 0)],
                    radial_center=(375, 412), radial_radius=170)
    ip.draw_ellipse(folds, (532, 310, 756, 560),
                    [ip.rgba("#89b8f0", 75), ip.rgba("#89b8f0", 0)],
                    radial_center=(630, 420), radial_radius=170)
    # Armhole seam shadows
    ip.draw_stroke(folds, [(296, 476), (274, 386), (308, 306)], "#121a3b", 12, opacity=0.65)
    ip.draw_stroke(folds, [(728, 476), (750, 386), (716, 306)], "#121a3b", 12, opacity=0.65)
    # Richer painterly drapery shadows near waist & hem
    ip.draw_stroke(folds, [(332, 824), (376, 560)], "#121b3d", 26, opacity=0.38)
    ip.draw_stroke(folds, [(692, 824), (648, 560)], "#121b3d", 26, opacity=0.38)
    ip.draw_stroke(folds, [(358, 824), (394, 594)], "#5f98de", 8, opacity=0.28)
    ip.draw_stroke(folds, [(666, 824), (630, 594)], "#5f98de", 8, opacity=0.28)
    # Soft dark waist shadow under placket hem
    ip.draw_stroke(folds, [(274, 780), (512, 834), (750, 780)], "#131c3d", 22, opacity=0.35)
    # Crisp gold cuff bands at folded sleeves
    ip.draw_stroke(folds, [(154, 418), (270, 520)], ip.GOLD_LIGHT, 16)
    ip.draw_stroke(folds, [(144, 434), (258, 536)], ip.GOLD_MID, 6)
    ip.draw_stroke(folds, [(870, 418), (754, 520)], ip.GOLD_LIGHT, 16)
    ip.draw_stroke(folds, [(880, 434), (766, 536)], ip.GOLD_MID, 6)
    # Gold waist belt hem trim
    ip.draw_stroke(folds, [(276, 804), (512, 858), (748, 804)], ip.GOLD, 12)
    _clip_to_mask(canvas, folds, tunic_mask)

    # Diagonal double-breasted buttoned placket trimmed with gold bullion braid!
    placket = [(468, 342), (556, 342), (556, 868), (468, 868)]
    ip.draw_polygon(canvas, placket, ["#3c6ab3", "#253e78", "#1a2852"],
                    start=(468, 342), end=(556, 868), edge=INK, width=6)
    ip.draw_stroke(canvas, [(468, 346), (468, 864)], ip.GOLD_LIGHT, 7)
    ip.draw_stroke(canvas, [(556, 346), (556, 864)], ip.GOLD_LIGHT, 7)

    # Luminous pearl buttons down the front placket + gold braid frogs
    for by in (436, 526, 616, 706, 796):
        ip.draw_stroke(canvas, [(426, by), (598, by)], ip.GOLD, 7, opacity=0.88)
        _draw_pearl(canvas, 512, by, 17, tint="#d6e8ff")

    # Crisp shoulder epaulettes with champagne-gold bullion fringe
    for side in (-1, 1):
        ep_in = (512 + side * 124, 212)
        ep_out = (512 + side * 276, 294)
        ep_pts = [
            (ep_in[0] - side * 8, ep_in[1] - 12),
            (ep_out[0] + side * 12, ep_out[1] - 20),
            (ep_out[0] - side * 4, ep_out[1] + 28),
            (ep_in[0] - side * 16, ep_in[1] + 34),
        ]
        ip.draw_polygon(canvas, ep_pts, ["#223569", "#182447"], edge=ip.GOLD_LIGHT, width=8)
        # Gold fringe studs along outer epaulette shoulder
        for k in range(5):
            t = k / 4.0
            fx = ep_out[0] - side * 6 + side * 16 * t
            fy = ep_out[1] - 14 + 36 * t
            ip.draw_ellipse(canvas, (fx - 8, fy - 12, fx + 8, fy + 12), ip.GOLD_RAMP, edge=INK, width=2.5)
        ip.draw_ellipse(canvas, (ep_in[0] - 11, ep_in[1] - 1, ep_in[0] + 11, ep_in[1] + 21),
                        ip.GOLD_RAMP, edge=INK, width=3)

    # Crisp ivory-white under-shirt V and navy-gold cravat ribbon at throat
    ip.draw_polygon(canvas, [(410, 176), (614, 176), (512, 366)],
                    ["#fffdf5", "#e8e4f0", "#bcb8cf"], start=(410, 176), end=(512, 366), edge=INK, width=6)
    # Officer's bow/cravat knot & tails
    ip.draw_polygon(canvas, [(482, 266), (542, 266), (534, 336), (490, 336)],
                    ["#364980", "#1b2447"], edge=INK, width=5)
    ip.draw_polygon(canvas, [(490, 314), (456, 378), (498, 412), (512, 334)],
                    ["#486bb0", "#223466"], edge=INK, width=4)
    ip.draw_polygon(canvas, [(534, 314), (568, 378), (526, 412), (512, 334)],
                    ["#486bb0", "#223466"], edge=INK, width=4)
    # Tiny golden diamond brooch clamping the cravat
    ip.draw_polygon(canvas, [(512, 270), (530, 294), (512, 322), (494, 294)],
                    ip.GOLD_RAMP, start=(494, 270), end=(530, 322), edge=INK, width=3)

    # Structured popped-up officer's folded collar with gold piping
    ip.draw_polygon(canvas, [(380, 166), (434, 134), (512, 250), (422, 304), (358, 224)],
                    ["#88bef2", "#4c7ec7", "#2c498c"], start=(380, 140), end=(512, 290), edge=INK, width=7)
    ip.draw_polygon(canvas, [(644, 166), (590, 134), (512, 250), (602, 304), (666, 224)],
                    ["#699ee0", "#3a62ab", "#223870"], start=(644, 140), end=(512, 290), edge=INK, width=7)
    ip.draw_stroke(canvas, [(376, 174), (424, 292), (506, 252)], ip.GOLD_LIGHT, 6)
    ip.draw_stroke(canvas, [(648, 174), (600, 292), (518, 252)], ip.GOLD_LIGHT, 6)

    # Larger luminous ivory-and-gold lily lapel pin on wearer's left breast (readable at 48px!)
    lpx, lpy = 642.0, 466.0
    ip.draw_stroke(canvas, [(lpx - 14, lpy + 62), (lpx, lpy)], ip.GOLD_LIGHT, 8)
    for tip, curv in (((lpx - 48, lpy - 36), -0.20), ((lpx + 48, lpy - 34), 0.20), ((lpx, lpy - 68), 0.0), ((lpx - 32, lpy + 12), 0.16), ((lpx + 32, lpy + 12), -0.16)):
        ip.draw_petal(canvas, (lpx, lpy + 8), tip, 38, curve=curv,
                      colors=["#ffffff", "#fff5d9", "#d4c3b0"], edge=INK, edge_width=4.5)
    ip.draw_ellipse(canvas, (lpx - 12, lpy - 12, lpx + 12, lpy + 12), [ip.GOLD_HI, ip.GOLD_MID], edge=INK, width=2.5)

    ip.draw_glint(canvas, (512, 292), 20, 26, "#fffbe1")
    ip.draw_glint(canvas, (636, 424), 24, 30, "#fff5cc")
    ip.draw_glint(canvas, (286, 360), 22, 26, "#dff2ff")
    return _finalize_relic(canvas, seed=108)


# ---------------------------------------------------------------------------
# 9. DREAM WEAVING (绮梦织香) — ornate gold embroidery shuttle weaving silk ribbons
# ---------------------------------------------------------------------------

def draw_dream_weaving() -> Image.Image:
    canvas = ip.new_relic_canvas(SIZE)

    # Soft fragrance star-bloom glowing cleanly behind spindle (ZERO muddy grey disc!)
    for deg in (0, 60, 120, 180, 240, 300):
        a = math.radians(deg - 15)
        tip = (512 + math.cos(a) * 282, 512 + math.sin(a) * 282)
        pal = (["#f7e6ff", "#be9ef0", "#694ea3"] if deg % 120 == 0
               else ["#e6f5ff", "#7eb5eb", "#3b5ca6"])
        ip.draw_petal(canvas, (512, 512), tip, 106, curve=0.26, colors=pal,
                      vein_color=None, edge=INK, edge_width=5)

    # Seamless continuous figure-8 satin ribbon loop shaded with a smooth diagonal iridescent gradient!
    # (Using canvas-spanning start/end avoids any per-endpoint stripe seam.)
    ts = np.linspace(0.0, 2.0 * math.pi, 200, endpoint=False)
    loop_rot = [
        _rot_pt((512.0 + 362.0 * math.cos(t), 512.0 + 256.0 * math.sin(2.0 * t)), (512.0, 512.0), -18.0)
        for t in ts
    ]
    # Build closed polygon ribbon cleanly (outer + inner contour, zero end-cap seam!)
    half_w = 29.0
    n_lp = len(loop_rot)
    outer_l, inner_l = [], []
    for i in range(n_lp):
        p_prev = np.asarray(loop_rot[(i - 1) % n_lp], dtype=np.float32)
        p_curr = np.asarray(loop_rot[i], dtype=np.float32)
        p_next = np.asarray(loop_rot[(i + 1) % n_lp], dtype=np.float32)
        tang = p_next - p_prev
        ln = max(1e-4, float(np.linalg.norm(tang)))
        nrm = np.array([-tang[1] / ln, tang[0] / ln], dtype=np.float32)
        outer_l.append((float(p_curr[0] + nrm[0] * half_w), float(p_curr[1] + nrm[1] * half_w)))
        inner_l.append((float(p_curr[0] - nrm[0] * half_w), float(p_curr[1] - nrm[1] * half_w)))
    # Build mathematically smooth closed ribbon mask via overlapping AA disks (zero Pillow miter barbs!)
    def _smooth_closed_loop_mask(pts: list[tuple[float, float]], width: float, ss: int = 2) -> Image.Image:
        hi = Image.new("L", (SIZE * ss, SIZE * ss), 0)
        d = ImageDraw.Draw(hi)
        r = width * 0.5 * ss
        for px, py in pts:
            d.ellipse((px * ss - r, py * ss - r, px * ss + r, py * ss + r), fill=255)
        return hi.resize((SIZE, SIZE), Image.Resampling.LANCZOS)

    loop_mask = _smooth_closed_loop_mask(loop_rot, half_w * 2.0, ss=2)
    ink_mask = _smooth_closed_loop_mask(loop_rot, half_w * 2.0 + 13.0, ss=2)
    ink_l = Image.new("RGBA", (SIZE, SIZE), ip.rgba(INK))
    ink_l.putalpha(ink_mask)
    canvas.alpha_composite(ink_l)
    ip.fill_mask_linear(
        canvas, loop_mask,
        ["#e6ccff", "#b090eb", "#708fe0", "#7fc6f5", "#4c6eb8", "#7d5eb3"],
        (160, 220), (860, 800),
    )
    # Glossy central satin sheen running continuously around the entire closed loop
    ip.draw_stroke(canvas, loop_rot + loop_rot[:1], "#fffef5", 7.5, closed=True, opacity=0.62)

    # Hero enlarged ornate gold embroidery shuttle / spindle angled dynamically (-34°)
    cx, cy, ang = 512.0, 512.0, -34.0
    shuttle_top = ip.bezier_points((-372, 0), (-218, -158), (218, -158), (372, 0), steps=48)
    shuttle_bot = ip.bezier_points((372, 0), (218, 158), (-218, 158), (-372, 0), steps=48)
    body = [_rot_pt((cx + x, cy + y), (cx, cy), ang) for x, y in (shuttle_top + shuttle_bot)]
    ip.draw_polygon(canvas, body,
                    [ip.GOLD_HI, ip.GOLD_LIGHT, ip.GOLD, ip.GOLD_MID, ip.GOLD_DARK, "#5c303a"],
                    start=_rot_pt((cx - 136, cy - 142), (cx, cy), ang),
                    end=_rot_pt((cx + 136, cy + 142), (cx, cy), ang),
                    edge=INK, width=11)
    # Beveled inner dark-rosewood inlay
    in_t = ip.bezier_points((-282, 0), (-166, -104), (166, -104), (282, 0), steps=36)
    in_b = ip.bezier_points((282, 0), (166, 104), (-166, 104), (-282, 0), steps=36)
    inlay = [_rot_pt((cx + x, cy + y), (cx, cy), ang) for x, y in (in_t + in_b)]
    ip.draw_polygon(canvas, inlay, ["#8f525d", "#52283d", "#291426"],
                    start=_rot_pt((cx, cy - 96), (cx, cy), ang),
                    end=_rot_pt((cx, cy + 96), (cx, cy), ang), edge=INK_DEEP, width=6)

    # Gleaming pointed silver-gold nose tips on both ends of the shuttle
    for side in (-1, 1):
        tip_poly = [
            _rot_pt((cx + side * 268, cy - 66), (cx, cy), ang),
            _rot_pt((cx + side * 412, cy), (cx, cy), ang),
            _rot_pt((cx + side * 268, cy + 66), (cx, cy), ang),
            _rot_pt((cx + side * 304, cy), (cx, cy), ang),
        ]
        ip.draw_polygon(canvas, tip_poly, [ip.SILVER_HI, ip.SILVER_LIGHT, ip.SILVER_MID, ip.SILVER_DARK],
                        start=tip_poly[0], end=tip_poly[2], edge=INK, width=7)

    # Softly wound layered silk fragrance bobbin (smooth matte sheen threads, no rigid pills!)
    slot = [_rot_pt((cx + x, cy + y), (cx, cy), ang) for x, y in ((-178, -56), (178, -56), (178, 56), (-178, 56))]
    slot_mask = ip.poly_mask((SIZE, SIZE), slot, ss=2)
    ip.draw_polygon(canvas, slot, ["#1d1229", "#362247"], edge=ip.GOLD_LIGHT, width=6)
    threads = Image.new("RGBA", (SIZE, SIZE), (0, 0, 0, 0))
    # Soft curved silk skein base wrapped horizontally across recessed cavity
    skein_bands = [
        (-182, -58, ["#ffd470", "#d98d3c", "#8f4e2e"]),
        (-58, 58, ["#dcc6ff", "#9370cc", "#4c3278"]),
        (58, 182, ["#b8e4ff", "#5c94d6", "#2a4a8a"]),
    ]
    for x0, x1, bcols in skein_bands:
        band_p = [_rot_pt((cx + x, cy + y), (cx, cy), ang)
                  for x, y in ((x0, -56), (x1, -56), (x1, 56), (x0, 56))]
        ip.draw_polygon(threads, band_p, bcols,
                        start=_rot_pt((cx + (x0 + x1) * 0.5, cy - 56), (cx, cy), ang),
                        end=_rot_pt((cx + (x0 + x1) * 0.5, cy + 56), (cx, cy), ang))
    # Fine diagonal wrapped silk strand lines + subtle vertical cylinder highlight
    for i in range(44):
        sx = -172 + i * 7.8
        p0 = _rot_pt((cx + sx - 9, cy - 56), (cx, cy), ang)
        p1 = _rot_pt((cx + sx + 9, cy + 56), (cx, cy), ang)
        col = "#fff7e0" if i % 3 == 0 else "#2a1938"
        al = 0.42 if i % 3 == 0 else 0.34
        ip.draw_stroke(threads, [p0, p1], col, 2.2, opacity=al)
    # Soft cylindrical sheen across upper middle of wound silk bobbin
    sheen_p = [_rot_pt((cx + x, cy + y), (cx, cy), ang) for x, y in ((-178, -28), (178, -28), (178, -6), (-178, -6))]
    ip.draw_polygon(threads, sheen_p, "#fffdf5", opacity=0.32)
    _clip_to_mask(canvas, threads, slot_mask)

    for side in (-1, 1):
        rp = _rot_pt((cx + side * 224, cy), (cx, cy), ang)
        _draw_pearl(canvas, rp[0], rp[1], 22, tint="#f5e2fa")

    # Graceful tapered champagne-gold silk fragrance ribbon weaving over the bobbin (pointed silky ends, zero flat caps!)
    fg_pts = ip.bezier_points((218, 224), (446, 316), (578, 708), (806, 800), steps=52)
    fg_ws = [4.0 + 54.0 * (math.sin(math.pi * i / (len(fg_pts) - 1)) ** 0.72) for i in range(len(fg_pts))]
    # Soft drop shadow grounding crossover cleanly over the bobbin & frame
    ip.draw_stroke(canvas, [(x + 6, y + 9) for x, y in fg_pts[6:-6]], INK_DEEP, 44, opacity=0.30)
    ip.draw_ribbon(canvas, fg_pts, fg_ws,
                   ["#fffce6", "#ffdf85", "#e09a4a", "#fff2c2", "#b86b3e"],
                   start=(218, 224), end=(806, 800), edge=INK, edge_width=6.0)
    ip.draw_stroke(canvas, fg_pts[6:-6], "#fffef5", 6.5, opacity=0.82)
    ip.draw_glint(canvas, (206, 704), 34, 42, "#fff5cc")
    ip.draw_glint(canvas, (812, 312), 34, 44, "#fffbe8")
    ip.draw_glint(canvas, (512, 512), 28, 36, "#fffef5")
    return _finalize_relic(canvas, seed=109)


# ---------------------------------------------------------------------------
# 10. WATCH FORWARD (带上他们的眼睛) — gilded silver compass-eye locket with amber/sapphire iris
# ---------------------------------------------------------------------------

def draw_watch_forward() -> Image.Image:
    canvas = ip.new_relic_canvas(SIZE)
    cx, cy = 512.0, 536.0
    r = 324.0

    # Top pendant bail ring & crown neck
    ip.draw_arc_band(canvas, (cx, 128), 34, 58, 0, 360, ip.GOLD_RAMP,
                     edge=INK, edge_width=6, grad_start=(cx - 50, 78), grad_end=(cx + 50, 178))
    ip.draw_rounded_rect(canvas, (cx - 46, 174, cx + 46, 224), 14, ip.GOLD_RAMP,
                         start=(cx - 46, 174), end=(cx + 46, 224), edge=INK, width=6)

    # Four ornate compass-rose needle finials protruding at N / E / S / W
    for deg in (0, 90, 180, 270):
        a = math.radians(deg)
        ux, uy = math.cos(a), math.sin(a)
        vx, vy = -uy, ux
        tip = (cx + ux * (r + 84), cy + uy * (r + 84))
        b_l = (cx + ux * (r - 12) + vx * 36, cy + uy * (r - 12) + vy * 36)
        b_m = (cx + ux * (r - 4), cy + uy * (r - 4))
        b_r = (cx + ux * (r - 12) - vx * 36, cy + uy * (r - 12) - vy * 36)
        ip.draw_polygon(canvas, [tip, b_l, b_m], [ip.GOLD_HI, ip.GOLD_LIGHT, ip.GOLD_MID],
                        start=tip, end=b_l, edge=INK, width=5)
        ip.draw_polygon(canvas, [tip, b_m, b_r], [ip.GOLD_MID, ip.GOLD_DARK, ip.GOLD_SHADE],
                        start=tip, end=b_r, edge=INK, width=5)

    # Outer beveled silver-pewter & gold compass bezel
    ip.draw_ellipse(canvas, (cx - r - 18, cy - r - 18, cx + r + 18, cy + r + 18),
                    [ip.SILVER_HI, ip.SILVER_LIGHT, ip.SILVER_MID, ip.SILVER_DARK, ip.SILVER_SHADE],
                    start=(cx - r, cy - r), end=(cx + r, cy + r), edge=INK, width=12)
    ip.draw_arc_band(canvas, (cx, cy), r - 38, r - 6, 0, 360, ip.GOLD_RAMP,
                     edge=INK_DEEP, edge_width=5, grad_start=(cx - r, cy - r), grad_end=(cx + r, cy + r))

    # Compass degree tick marks engraved around the silver outer ring
    for deg in range(0, 360, 15):
        a = math.radians(deg)
        r0 = r - 4 if deg % 45 == 0 else r + 2
        r1 = r + 12
        ip.draw_stroke(canvas, [(cx + math.cos(a) * r0, cy + math.sin(a) * r0),
                                (cx + math.cos(a) * r1, cy + math.sin(a) * r1)],
                       INK_DEEP, 3.5 if deg % 45 == 0 else 2.2)

    # Eight luminous tear-pearl studs nestled around the compass ring (honoring those remembered)
    for deg in (22.5, 67.5, 112.5, 157.5, 202.5, 247.5, 292.5, 337.5):
        a = math.radians(deg)
        px = cx + math.cos(a) * (r - 22)
        py = cy + math.sin(a) * (r - 22)
        _draw_pearl(canvas, px, py, 20, tint="#e2ebff" if deg > 180 else "#fff0d6")

    # Dark recessed interior housing the crystalline memory-eye
    ir = r - 48
    ip.draw_ellipse(canvas, (cx - ir, cy - ir, cx + ir, cy + ir),
                    ["#2e2242", "#161026", "#0b0717"], radial_center=(cx, cy), radial_radius=ir,
                    edge=INK_DEEP, width=8)

    # Graceful almond sclera curved gently inside the round compass window
    eye_top = ip.bezier_points((cx - 246, cy), (cx - 122, cy - 178), (cx + 122, cy - 178), (cx + 246, cy), steps=40)
    eye_bot = ip.bezier_points((cx + 246, cy), (cx + 122, cy + 178), (cx - 122, cy + 178), (cx - 246, cy), steps=40)
    eye_poly = eye_top + eye_bot
    eye_mask = ip.poly_mask((SIZE, SIZE), eye_poly, ss=2)
    ip.draw_polygon(canvas, eye_poly, "#e8e3f5", edge=ip.GOLD_LIGHT, width=8)

    # Softly shaded pearl-lavender sclera
    sclera = Image.new("RGBA", (SIZE, SIZE), (0, 0, 0, 0))
    ip.fill_mask_radial(sclera, eye_mask, ["#ffffff", "#eae2f7", "#b5a6cc", "#645382"],
                        center=(cx, cy + 18), radius=250, aspect=(1.15, 0.85))
    # Dual-toned radial iris: luminous DAWN SAPPHIRE top & warm AMBER-GOLD bottom!
    iris_r = 148.0
    iris_m = ip.ellipse_mask((SIZE, SIZE), (cx - iris_r, cy - iris_r, cx + iris_r, cy + iris_r), ss=2)
    ip.draw_ellipse(sclera, (cx - iris_r, cy - iris_r, cx + iris_r, cy + iris_r), "#1b1c3d", edge=INK_DEEP, width=9)
    ip.fill_mask_linear(
        sclera, iris_m,
        ["#8ce2ff", "#498ee0", "#515fa8", "#d98b43", "#ffd470", "#fff4c2"],
        (cx, cy - iris_r), (cx, cy + iris_r),
    )
    # Fine crystalline radial iris fibers
    for i in range(44):
        a = 2.0 * math.pi * i / 44
        col = "#e6faff" if math.sin(a) < 0 else "#fff2b5"
        r_a = iris_r * (0.46 + 0.08 * math.sin(i * 3.1))
        r_b = iris_r * (0.88 + 0.06 * math.cos(i * 2.3))
        ip.draw_stroke(sclera, [(cx + math.cos(a) * r_a, cy + math.sin(a) * r_a),
                                (cx + math.cos(a) * r_b, cy + math.sin(a) * r_b)],
                       col, 3.0, opacity=0.42)
    # Outer iris limbal ring
    ip.draw_stroke(sclera, _ellipse_poly(cx, cy, iris_r - 3, iris_r - 3, steps=80), "#191533", 12, closed=True)
    # Deep starry obsidian pupil
    pr = 64.0
    ip.draw_ellipse(sclera, (cx - pr, cy - pr, cx + pr, cy + pr), ["#261c42", "#090612"],
                    radial_center=(cx - 10, cy - 10), radial_radius=pr)
    # Tiny distant starlight specks reflected inside pupil
    ip.draw_ellipse(sclera, (cx + 12, cy + 16, cx + 22, cy + 26), "#ffe8b0", opacity=0.85)
    ip.draw_ellipse(sclera, (cx - 26, cy + 24, cx - 18, cy + 32), "#b8e6ff", opacity=0.80)
    # Twin glassy specular catchlights!
    ip.draw_ellipse(sclera, (cx - 76, cy - 82, cx - 16, cy - 28), "#ffffff", opacity=0.96)
    ip.draw_ellipse(sclera, (cx + 38, cy - 42, cx + 62, cy - 20), "#e8f8ff", opacity=0.85)
    # Subtle luminous amber caustic crescent inside lower iris + upper eyelid filigree frame
    ip.draw_arc_band(sclera, (cx, cy), iris_r * 0.56, iris_r * 0.78, 35, 145,
                     ["#fffbe0", "#ffd166"], edge=None, edge_width=0)
    # Crisp upper eyelid bezel line & delicate gold lash points
    ip.draw_stroke(sclera, eye_top, INK_DEEP, 20, opacity=0.52)
    _clip_to_mask(canvas, sclera, eye_mask)
    # Antique gold filigree eyelid framing curves accentuating the reliquary eye
    ip.draw_stroke(canvas, eye_top, ip.GOLD_LIGHT, 7, opacity=0.92)
    ip.draw_stroke(canvas, eye_bot, ip.GOLD_MID, 5, opacity=0.82)
    for lx, ly, tx, ty in (
        (cx - 196, cy - 52, cx - 224, cy - 78),
        (cx - 134, cy - 110, cx - 152, cy - 144),
        (cx + 134, cy - 110, cx + 152, cy - 144),
        (cx + 196, cy - 52, cx + 224, cy - 78),
    ):
        ip.draw_stroke(canvas, [(lx, ly), (tx, ty)], ip.GOLD_LIGHT, 5.5)

    # Tapered soft glass dome glare over the compass lens (rounded ends, no flat stubs!)
    dome = Image.new("RGBA", (SIZE, SIZE), (0, 0, 0, 0))
    glare_pts = [
        (cx + math.cos(math.radians(d)) * ir * 0.81, cy + math.sin(math.radians(d)) * ir * 0.81)
        for d in np.linspace(198, 260, 28)
    ]
    gl_ws = [38.0 * math.sin(math.pi * i / (len(glare_pts) - 1)) for i in range(len(glare_pts))]
    ip.draw_ribbon(dome, glare_pts, gl_ws, [ip.rgba("#ffffff", 165), ip.rgba("#dff2ff", 110)], edge=None)
    canvas.alpha_composite(dome.filter(ImageFilter.GaussianBlur(1.5)))

    ip.draw_glint(canvas, (cx - 156, cy - 178), 32, 42, "#fffef0")
    ip.draw_glint(canvas, (cx + 178, cy + 166), 24, 30, "#ffe8b0")
    ip.draw_glint(canvas, (cx, 128), 18, 22, "#fff5cc")
    return _finalize_relic(canvas, seed=110)


# ---------------------------------------------------------------------------
# 11. PRE-ROLLED DICE CONTROLLER (预掷骰队列) — 3 cascading violet-gold d20 dice on ribbon track
# ---------------------------------------------------------------------------

def _draw_detailed_mini_d20(
    canvas: Image.Image,
    center: tuple[float, float],
    radius: float,
    numeral: str,
    rot_deg: float = -12.0,
    hero: bool = False,
) -> None:
    """Paint a rich jewel-faceted violet & gold d20 echoing lead_weighted_20_sided_die.png."""
    cx, cy = center
    rot = math.radians(rot_deg)
    hull = [
        (cx + math.cos(rot - math.pi / 2 + i * math.pi / 3) * radius,
         cy + math.sin(rot - math.pi / 2 + i * math.pi / 3) * radius)
        for i in range(6)
    ]
    ir = radius * 0.58
    tri = [
        (cx + math.cos(rot - math.pi / 2 + i * 2 * math.pi / 3) * ir,
         cy + math.sin(rot - math.pi / 2 + i * 2 * math.pi / 3) * ir)
        for i in range(3)
    ]
    ip.draw_polygon(canvas, hull, "#2b1936", edge=INK, width=max(5, radius * 0.055))
    t_map = (0, 1, 1, 2, 2, 0)
    for i in range(6):
        p = hull[i]
        q = hull[(i + 1) % 6]
        t = tri[t_map[i]]
        f_pal = (["#f7eeff", "#8992b4", "#e7daec", "#655776", "#44365b"] if i in (0, 4, 5)
                 else ["#ab9bb5", "#5b517b", "#2a2040", "#54497a", "#a7bcd7"])
        ip.draw_polygon(canvas, [p, q, t], f_pal, start=p, end=q, edge=INK, width=max(2.5, radius * 0.025))
        # Gold edge bevel accent
        ip.draw_stroke(canvas, [p, q], ip.GOLD_LIGHT if i in (0, 4, 5) else ip.GOLD_DARK,
                       max(2.0, radius * 0.032))
    # Central face with gold bevel frame & rich violet jewel interior
    ip.draw_polygon(canvas, tri, ["#fff6ce", "#c3915e", "#ffedb2", "#704449"],
                    start=tri[1], end=tri[2], edge=INK, width=max(3, radius * 0.03))
    mid = np.mean(tri, axis=0)
    inner = [tuple(mid + 0.86 * (np.asarray(p) - mid)) for p in tri]
    ip.draw_polygon(canvas, inner,
                    ["#b5a3ea", "#6c52a3", "#362456", "#251a40", "#5e4691"],
                    start=inner[0], end=inner[2], edge="#2b1836", width=max(2.5, radius * 0.025))
    # Gloss sheen sliver on face
    p0, p1, p2 = [np.asarray(pt) for pt in inner]
    ip.draw_polygon(canvas, [p0, p0 * 0.55 + p1 * 0.45, p0 * 0.4 + p1 * 0.2 + p2 * 0.4, p0 * 0.45 + p2 * 0.55],
                    "#ffe6ff", opacity=0.16)
    # Gold bezel rivet pins on inner corners
    if hero:
        for pt in inner:
            ip.draw_ellipse(canvas, (pt[0] - 9, pt[1] - 9, pt[0] + 9, pt[1] + 9),
                            [ip.GOLD_HI, ip.GOLD_MID, ip.GOLD_SHADE], edge=INK, width=2)
    # Projected engraved numeral dead-centered on the front triangle centroid
    ca, sa = math.cos(rot), math.sin(rot)
    h_vec = (radius * 0.56 * ca, radius * 0.56 * sa)
    v_vec = (-radius * 0.38 * sa, radius * 0.38 * ca)
    tri_center = np.mean(tri, axis=0)
    _draw_engraved_face_text(canvas, numeral, tri_center, h_vec, v_vec, primary=hero)


def draw_pre_rolled_dice_controller() -> Image.Image:
    canvas = ip.new_relic_canvas(SIZE)

    # Broad clearly-visible ivory-parchment & champagne-gold S-scroll queue ribbon!
    ribbon_pts = ip.bezier_points((96, 420), (318, 92), (696, 944), (928, 496), steps=56)
    ip.draw_ribbon(canvas, [(x, y + 20) for x, y in ribbon_pts], [74, 134, 146, 78],
                   "#2a1a3a", edge=INK, edge_width=8)
    ip.draw_ribbon(canvas, ribbon_pts, [72, 130, 142, 76],
                   ["#e8d5b3", "#fff8e6", "#f0d39a", "#bd7e4a"], edge=INK, edge_width=8)
    # Parallel top & bottom gold track rails clearly framing the queue
    ip.draw_stroke(canvas, ribbon_pts[2:-2], ip.GOLD_HI, 10, opacity=0.88)
    # Crisp directional chevron arrow ticks along visible scroll flanks
    for idx in (4, 12, 44, 51):
        px, py = ribbon_pts[idx]
        tx = ribbon_pts[idx + 2][0] - ribbon_pts[idx - 2][0]
        ty = ribbon_pts[idx + 2][1] - ribbon_pts[idx - 2][1]
        ln = max(1e-4, math.hypot(tx, ty))
        ux, uy = tx / ln, ty / ln
        vx, vy = -uy, ux
        ip.draw_stroke(canvas, [(px - ux * 20 - vx * 20, py - uy * 20 - vy * 20),
                                (px + ux * 12, py + uy * 12),
                                (px - ux * 20 + vx * 20, py - uy * 20 + vy * 20)],
                       "#9e6338", 7, opacity=0.80)

    # Soft cast shadows grounding each cascading die onto the parchment ribbon
    for dx, dy, dr in ((238.0, 326.0, 126.0), (458.0, 444.0, 166.0), (694.0, 608.0, 214.0)):
        ip.draw_ellipse(canvas, (dx - dr * 0.82, dy - dr * 0.72, dx + dr * 0.82, dy + dr * 0.88),
                        [ip.rgba("#180d26", 130), ip.rgba("#180d26", 0)],
                        radial_center=(dx, dy + dr * 0.1), radial_radius=dr * 0.88)

    # Cascading three faceted d20 dice matching lead_weighted_20_sided_die.png
    _draw_detailed_mini_d20(canvas, (238.0, 312.0), 126.0, "14", rot_deg=-22.0, hero=False)
    _draw_detailed_mini_d20(canvas, (458.0, 428.0), 166.0, "18", rot_deg=14.0, hero=False)
    ip.add_glow_circle(canvas, (694, 594), 255, "#ffd88a", intensity=0.34, behind=False)
    _draw_detailed_mini_d20(canvas, (694.0, 590.0), 214.0, "20", rot_deg=-9.0, hero=True)

    # Glittering dust & sparkles along the queue cascade
    ip.draw_glint(canvas, (158, 224), 22, 28, "#fff5cc")
    ip.draw_glint(canvas, (406, 266), 28, 36, "#fffbe8")
    ip.draw_glint(canvas, (836, 408), 44, 56, "#fffef0")
    ip.draw_glint(canvas, (526, 756), 26, 32, "#ffe0f0")
    return _finalize_relic(canvas, seed=111)


# ---------------------------------------------------------------------------
# Registry, export & contact sheet
# ---------------------------------------------------------------------------

PAINTERS = {
    "une_vie_a_rever": draw_une_vie_a_rever,
    "une_vie_a_peindre": draw_une_vie_a_peindre,
    "une_vie_a_aimer": draw_une_vie_a_aimer,
    "pain": draw_pain,
    "nameplate": draw_nameplate,
    "train_from_the_past": draw_train_from_the_past,
    "critical_vail": draw_critical_vail,
    "blue_shirt": draw_blue_shirt,
    "dream_weaving": draw_dream_weaving,
    "watch_forward": draw_watch_forward,
    "pre_rolled_dice_controller": draw_pre_rolled_dice_controller,
}


def make_relics_b_sheet(entries: list[dict], out_path: Path) -> Path:
    """Build a crisp contact sheet showing 256px, 128px, and 48px on dark slate & parchment."""
    out_path.parent.mkdir(parents=True, exist_ok=True)
    bgs = [("#1c1626", "Dark Slate"), ("#ebe2d2", "Parchment")]
    cols = 3
    rows = (len(entries) + cols - 1) // cols
    cell_w = 576
    cell_h = 374
    header_h = 54
    sheet_w = cols * cell_w + 28
    sheet_h = rows * cell_h + header_h + 24

    sheet = Image.new("RGBA", (sheet_w, sheet_h), ip.rgba("#110d17"))
    draw = ImageDraw.Draw(sheet)
    f_title = ip._load_font("arialbd.ttf", 24)
    f_lbl = ip._load_font("arialbd.ttf", 16)
    f_sub = ip._load_font("arial.ttf", 13)
    draw.text(
        (20, 14),
        "Lily Relics Batch B (11 icons)  |  256px  /  128px  /  48px  on Dark Slate & Parchment",
        fill=ip.rgba("#fff2c2"),
        font=f_title,
    )

    for idx, entry in enumerate(entries):
        key = entry["asset_key"]
        r, c = divmod(idx, cols)
        ox = 14 + c * cell_w
        oy = header_h + r * cell_h
        draw.rounded_rectangle(
            (ox + 4, oy + 4, ox + cell_w - 4, oy + cell_h - 6),
            radius=10,
            fill=ip.rgba("#211b2c"),
            outline=ip.rgba("#433558"),
            width=2,
        )
        big_p = ip.RELICS_BIG_DEST / f"{key}.png"
        sm_p = ip.RELICS_DEST / f"{key}.png"
        out_p = ip.RELICS_DEST / f"{key}_outline.png"
        with Image.open(big_p) as im_b, Image.open(sm_p) as im_s, Image.open(out_p) as im_o:
            big = im_b.convert("RGBA")
            sm = im_s.convert("RGBA")
            outline = im_o.convert("RGBA")

        # Two 256px previews (Dark Slate, Parchment)
        for bi, (bg_hex, _) in enumerate(bgs):
            bx = ox + 16 + bi * 268
            by = oy + 14
            draw.rounded_rectangle((bx, by, bx + 256, by + 256), radius=8, fill=ip.rgba(bg_hex))
            sheet.alpha_composite(big, (bx, by))

        # Bottom strip: 128px? No — compact 64? Wait, show actual 128px? To keep readable height use 256 above + 128/48 row!
        # Let's draw a neat bottom row with 48px dark/parchment, outline preview, and label.
        # Plus let's put an extra 128px column inside the card? Better: increase cell_w slightly? No,
        # 576 fits: [72px pad?]; let's place 48px dark + 48px light + 48px outline + text!
        ty = oy + 282
        tx = ox + 16
        for bg_hex, _ in bgs:
            draw.rounded_rectangle((tx, ty, tx + 64, ty + 64), radius=6, fill=ip.rgba(bg_hex))
            sheet.alpha_composite(sm.resize((48, 48), Image.Resampling.LANCZOS), (tx + 8, ty + 8))
            tx += 72
        # Outline + icon preview at 48px
        draw.rounded_rectangle((tx, ty, tx + 64, ty + 64), radius=6, fill=ip.rgba("#1c1626"))
        sheet.alpha_composite(outline.resize((48, 48), Image.Resampling.LANCZOS), (tx + 8, ty + 8))
        sheet.alpha_composite(sm.resize((48, 48), Image.Resampling.LANCZOS), (tx + 8, ty + 8))
        tx += 78

        draw.text((tx, ty + 4), key, fill=ip.rgba("#fff2c2"), font=f_lbl)
        draw.text((tx, ty + 28), f"{entry.get('title_eng', '')}  (side={entry['side']})", fill=ip.rgba("#d9cceb"), font=f_sub)
        draw.text((tx, ty + 46), "48px dark / light / white-outline", fill=ip.rgba("#9f8eb8"), font=f_sub)

    # Also build a companion 128px native strip at exact 1:1 pixel resolution in .cache
    native_path = ip.CACHE_DIR / "relics_b_128px_native.png"
    ip.make_contact_sheet(
        [ip.RELICS_DEST / f"{e['asset_key']}.png" for e in entries],
        native_path,
        labels=[e["asset_key"] for e in entries],
        bg_colors=("#1c1626", "#ebe2d2"),
        sizes=(128, 48),
        cols=4,
        title="Lily Relics Batch B — 128px native & 48px",
    )
    sheet.save(out_path)
    return out_path


def main() -> None:
    parser = argparse.ArgumentParser(description="Paint and export Lily relics batch B.")
    parser.add_argument("--sheet", type=Path, default=DEFAULT_SHEET_PATH)
    parser.add_argument("--only", type=str, default="")
    args = parser.parse_args()

    manifest = json.loads(MANIFEST_PATH.read_text(encoding="utf-8"))
    entries = manifest["relic_assignments"]["relics-b"]
    wanted = {s.strip() for s in args.only.split(",") if s.strip()}

    for entry in entries:
        key = entry["asset_key"]
        if wanted and key not in wanted:
            continue
        if key not in PAINTERS:
            raise KeyError(f"No painter implemented for assigned relic key: {key}")
        print(f"[relics-b] painting {key} (side={entry['side']}) ...", flush=True)
        img = PAINTERS[key]()
        out = ip.export_relic(img, key, side=int(entry["side"]))
        print(f"  -> {out['icon'].name}, {out['outline'].name}, big/{out['big'].name}", flush=True)

    sheet = make_relics_b_sheet(entries, args.sheet)
    print(f"[relics-b] contact sheet saved: {sheet}", flush=True)


if __name__ == "__main__":
    main()
