"""Code-painted power icons for Lily — batch A (powers-a).

Covers core stat and base visible powers from:
  - LilyAdvantagePower.cs      -> advantage_power
  - LilyMonsterStatPowers.cs   -> ac_power (shared), atk_power, save_power, dc_power
  - LilyPowers.cs              -> ac_power (shared), focus_power, summoned_ally_power,
                                  smell_damage_power, smell_target_power, dazed_power

Painted at 512x512 master resolution using icon_painter.py (Pillow + NumPy + OpenCV)
and exported as crisp 128x128 RGBA PNGs to lily/images/powers/.
"""
from __future__ import annotations

import math
import sys
from pathlib import Path

import cv2
import numpy as np
from PIL import Image, ImageDraw

SCRIPT_DIR = Path(__file__).resolve().parent
if str(SCRIPT_DIR) not in sys.path:
    sys.path.insert(0, str(SCRIPT_DIR))

import icon_painter as ip

SIZE = 512
CX, CY = 256.0, 256.0

ARTIFACT_SHEET = Path(
    r"C:\Users\qhd\.gemini\antigravity\brain\c13c85a7-d2e9-4574-a7a5-e5d30eced7f0\powers_a_sheet.png"
)
ZOOM_CACHE_SHEET = ip.CACHE_DIR / "powers_a_zoom.png"


# ---------------------------------------------------------------------------
# Local painterly helpers (crisp silhouettes for 32px / 48px combat legibility)
# ---------------------------------------------------------------------------

def _rot(pt: tuple[float, float], origin: tuple[float, float], deg: float) -> tuple[float, float]:
    a = math.radians(deg)
    ca, sa = math.cos(a), math.sin(a)
    dx, dy = pt[0] - origin[0], pt[1] - origin[1]
    return (origin[0] + dx * ca - dy * sa, origin[1] + dx * sa + dy * ca)


def _draw_crisp_glint(
    canvas: Image.Image,
    center: tuple[float, float],
    rx: float,
    ry: float | None = None,
    color: str | tuple[int, ...] = "#fffbe1",
    points: int = 4,
    rotation_deg: float = 0.0,
    edge: str | None = ip.INK,
    edge_width: float = 3.0,
) -> None:
    """Paint a crisp ink-edged star sparkle with NO fuzzy outer alpha bleed."""
    cx, cy = float(center[0]), float(center[1])
    ry = rx if ry is None else float(ry)
    rot = math.radians(rotation_deg)
    n = points * 2
    star = []
    for i in range(n):
        a = rot + i * math.pi / points
        scale = 1.0 if i % 2 == 0 else 0.22
        star.append((cx + math.cos(a) * rx * scale, cy + math.sin(a) * ry * scale))
    ip.draw_polygon(canvas, star, color, edge=edge, width=edge_width)


def _finish_power(canvas: Image.Image, is_buff: bool, seed: int, rim_color: str = "#fff0c8") -> Image.Image:
    """Threshold any stray wispy alpha, apply rim light/grain, then razor-clean badge rim.

    Keeping ambient haze out of the pre-outline alpha prevents muddy ink halos on
    light parchment backgrounds and keeps the emblem maximized at 32px and 48px.
    """
    arr = np.asarray(canvas).copy()
    arr[arr[..., 3] < 48] = 0
    arr[..., 3] = np.where(arr[..., 3] > 200, 255, arr[..., 3])
    clean = Image.fromarray(arr, "RGBA")

    ip.add_rim_light(clean, light_dir=(-0.62, -0.78), color=rim_color, strength=0.32, sigma=2.5)
    ip.add_grain(clean, sigma=2.2, seed=seed)
    ip.add_power_badge_rim(clean, is_buff=is_buff, ink_width=9, rim_width=5, glow_sigma=3.2)

    out_arr = np.asarray(clean).copy()
    out_arr[out_arr[..., 3] < 16] = 0
    return Image.fromarray(out_arr, "RGBA")


def _draw_lush_lily(
    canvas: Image.Image,
    center: tuple[float, float],
    scale: float,
    rotation_deg: float = 0.0,
    petal_colors: list[str] | None = None,
    back_petal_colors: list[str] | None = None,
    vein_color: str | None = ip.GOLD_DARK,
    core_colors: list[str] | None = None,
    edge_width: float = 4.2,
) -> None:
    """Paint a full, lush 6-petal Lily blossom echoing lily_in_full_bloom.png."""
    p_front = petal_colors or [ip.GOLD_LIGHT, ip.IVORY_HI, "#fff7ea", "#c9b3c4"]
    p_back = back_petal_colors or ["#f0e4d6", "#d8c4cb", "#a38fa8"]
    c_cols = core_colors or [ip.GOLD_HI, ip.GOLD, ip.AMBER]
    cx, cy = center

    # 3 back petals peeking gracefully between front petals
    for ang_deg in (-60, 60, 180):
        a = math.radians(ang_deg + rotation_deg - 90)
        b = (cx + math.cos(a) * 4 * scale, cy + math.sin(a) * 4 * scale)
        t = (cx + math.cos(a) * 86 * scale, cy + math.sin(a) * 86 * scale)
        ip.draw_petal(
            canvas, b, t, width=42 * scale, curve=0.06 if ang_deg >= 0 else -0.06,
            colors=p_back, vein_color=vein_color, edge=ip.INK, edge_width=edge_width,
        )

    # 3 broad foreground lily petals with sweeping arched curves
    for ang_deg, curve in ((0, 0.0), (-120, -0.07), (120, 0.07)):
        a = math.radians(ang_deg + rotation_deg - 90)
        b = (cx + math.cos(a) * 3 * scale, cy + math.sin(a) * 3 * scale)
        t = (cx + math.cos(a) * 94 * scale, cy + math.sin(a) * 94 * scale)
        ip.draw_petal(
            canvas, b, t, width=48 * scale, curve=curve,
            colors=p_front, vein_color=vein_color, edge=ip.INK, edge_width=edge_width,
        )

    # Warm luminous inner throat radial pool
    ip.draw_ellipse(
        canvas,
        (cx - 22 * scale, cy - 22 * scale, cx + 22 * scale, cy + 22 * scale),
        c_cols, radial_center=(cx, cy), radial_radius=24 * scale, edge=None, width=0,
    )

    # 3 prominent golden stamens radiating from center
    for deg in (-38, 0, 38):
        a = math.radians(deg + rotation_deg - 90)
        p0 = (cx + math.cos(a) * 4 * scale, cy + math.sin(a) * 4 * scale)
        p1 = (cx + math.cos(a) * 40 * scale, cy + math.sin(a) * 40 * scale)
        ip.draw_stroke(canvas, [p0, p1], ip.GOLD_DARK, max(2.2, 5.2 * scale))
        ip.draw_stroke(canvas, [p0, p1], ip.GOLD_LIGHT, max(1.4, 2.8 * scale))
        # Diamond anther tip
        u = np.array([math.cos(a), math.sin(a)], dtype=np.float32)
        v = np.array([-u[1], u[0]], dtype=np.float32)
        c_tip = np.array(p1)
        anther = [
            tuple((c_tip + u * 8.5 * scale).tolist()),
            tuple((c_tip + v * 5.8 * scale).tolist()),
            tuple((c_tip - u * 7.0 * scale).tolist()),
            tuple((c_tip - v * 5.8 * scale).tolist()),
        ]
        ip.draw_polygon(canvas, anther, [ip.GOLD_HI, ip.GOLD, ip.GOLD_DARK], edge=ip.INK, width=max(1.5, 2.4 * scale))

    # Crisp central pearl-gold clasp dot
    r = 10.5 * scale
    ip.draw_ellipse(
        canvas, (cx - r, cy - r, cx + r, cy + r),
        [ip.GOLD_HI, ip.GOLD, ip.GOLD_DARK],
        radial_center=(cx - r * 0.3, cy - r * 0.3), radial_radius=r * 1.3,
        edge=ip.INK, width=max(1.5, 2.6 * scale),
    )


def _draw_tapered_wing(
    canvas: Image.Image,
    origin: tuple[float, float],
    direction: float,
    span: float,
    height: float,
    feathers: list[str],
    vein: str = ip.GOLD_LIGHT,
    edge_width: float = 5.5,
) -> None:
    """Paint a layered 3-feather stylized wing with painted rachis veins and notches."""
    ox, oy = origin
    d = direction
    tiers = [
        (0.64, 0.38, 0.14, feathers[2:]),
        (0.84, 0.16, -0.06, feathers[1:]),
        (1.00, -0.18, -0.34, feathers),
    ]
    for idx, (s_len, y_drop, y_tip, pal) in enumerate(tiers):
        p0 = (ox, oy + height * y_drop * 0.45)
        p_top = ip.bezier_points(
            p0,
            (ox + d * span * s_len * 0.34, oy + height * (y_tip - 0.56)),
            (ox + d * span * s_len * 0.78, oy + height * (y_tip - 0.40)),
            (ox + d * span * s_len, oy + height * y_tip),
            steps=24,
        )
        p_bot = ip.bezier_points(
            (ox + d * span * s_len, oy + height * y_tip),
            (ox + d * span * s_len * 0.72, oy + height * (y_drop + 0.36)),
            (ox + d * span * s_len * 0.30, oy + height * (y_drop + 0.46)),
            (ox, oy + height * (y_drop + 0.25)),
            steps=24,
        )
        col = pal if len(pal) >= 2 else [feathers[0], feathers[-1]]
        ip.draw_polygon(
            canvas, p_top + p_bot, col,
            start=(ox, oy - height * 0.42), end=(ox + d * span * s_len, oy + height * 0.38),
            edge=ip.INK, width=edge_width,
        )
        # Central feather shaft / rachis
        rachis = ip.bezier_points(
            (ox + d * 6, oy + height * y_drop * 0.36),
            (ox + d * span * s_len * 0.46, oy + height * (y_tip - 0.14)),
            (ox + d * span * s_len * 0.89, oy + height * (y_tip - 0.02)),
            steps=20,
        )
        ip.draw_stroke(canvas, rachis, "#2a5248" if idx < 2 else ip.GOLD_DARK, 3.0, opacity=0.42)
        hi_ridge = ip.bezier_points(
            (ox + d * 10, oy + height * y_drop * 0.28),
            (ox + d * span * s_len * 0.45, oy + height * (y_tip - 0.28)),
            (ox + d * span * s_len * 0.86, oy + height * (y_tip - 0.12)),
            steps=20,
        )
        ip.draw_stroke(canvas, hi_ridge, vein, max(2.2, 4.2 * s_len), opacity=0.82)


def _draw_studded_rivet(canvas: Image.Image, center: tuple[float, float], r: float, silver: bool = False) -> None:
    x, y = center
    rim = ip.SILVER_RAMP if silver else ip.GOLD_RAMP
    ip.draw_ellipse(canvas, (x - r, y - r, x + r, y + r), rim, start=(x - r, y - r), end=(x + r, y + r), edge=ip.INK, width=3.5)
    ip.draw_ellipse(canvas, (x - r * 0.52, y - r * 0.52, x + r * 0.18, y + r * 0.18), "#ffffff", opacity=0.80)


def _subtract_mask(outer: Image.Image, inner: Image.Image) -> Image.Image:
    return Image.fromarray(
        np.maximum(0, np.asarray(outer, dtype=np.int16) - np.asarray(inner, dtype=np.int16)).astype(np.uint8)
    )


def _draw_faceted_icosa(
    canvas: Image.Image,
    center: tuple[float, float],
    radius: float,
    rotation_deg: float = -4.0,
) -> None:
    """Custom beveled royal-violet & gold d20 echoing draw_weighted_die.py."""
    cx, cy = center
    rot = math.radians(rotation_deg)
    hull = [
        (cx + math.cos(rot - math.pi / 2 + i * math.pi / 3) * radius,
         cy + math.sin(rot - math.pi / 2 + i * math.pi / 3) * radius)
        for i in range(6)
    ]
    ir = radius * 0.62
    tri = [
        (cx + math.cos(rot - math.pi / 2 + i * 2 * math.pi / 3) * ir,
         cy + math.sin(rot - math.pi / 2 + i * 2 * math.pi / 3) * ir)
        for i in range(3)
    ]
    ip.draw_polygon(canvas, hull, "#2a1838", edge=ip.INK, width=10)
    t_map = (0, 1, 1, 2, 2, 0)
    outer_pals = [
        ["#e7d9ff", "#9b87c6", "#583d82"],
        ["#b9c9e7", "#6f6096", "#3d2d5c"],
        ["#6a598a", "#3f2e5d", "#24193d"],
        ["#77629e", "#452f69", "#281c45"],
        ["#c7b8e8", "#7d69a8", "#48336e"],
        ["#f3eaff", "#a998d4", "#634c91"],
    ]
    for i in range(6):
        p = hull[i]
        q = hull[(i + 1) % 6]
        t = tri[t_map[i]]
        ip.draw_polygon(canvas, [p, q, t], outer_pals[i], start=p, end=t, edge=ip.INK, width=4.5)
        if i in (0, 4, 5):
            ip.draw_polygon(
                canvas,
                [p, (p[0] * 0.64 + q[0] * 0.36, p[1] * 0.64 + q[1] * 0.36),
                 (p[0] * 0.44 + t[0] * 0.56, p[1] * 0.44 + t[1] * 0.56)],
                ["#fff6ff99", "#dcd0ff00"], start=p, end=t,
            )
        ip.draw_stroke(canvas, [p, q], ip.GOLD_LIGHT if i in (0, 4, 5) else ip.GOLD_MID, 6.5)
        ip.draw_stroke(canvas, [p, t], ip.GOLD if i in (0, 5) else ip.GOLD_DARK, 4.8)

    ip.draw_polygon(canvas, tri, [ip.GOLD_HI, ip.GOLD, ip.GOLD_DARK], start=tri[0], end=tri[2], edge=ip.INK, width=6)
    mid = (sum(p[0] for p in tri) / 3, sum(p[1] for p in tri) / 3)
    inner_tri = [(mid[0] + 0.79 * (p[0] - mid[0]), mid[1] + 0.79 * (p[1] - mid[1])) for p in tri]
    ip.draw_polygon(
        canvas, inner_tri,
        ["#9583cc", "#553b8a", "#2e1c54", "#4f3782"],
        start=inner_tri[0], end=inner_tri[2], edge=ip.INK_SOFT, width=4.5,
    )
    p0, p1, p2 = inner_tri
    ip.draw_polygon(
        canvas,
        [p0, (p0[0] * 0.40 + p1[0] * 0.60, p0[1] * 0.40 + p1[1] * 0.60),
         (p0[0] * 0.36 + p2[0] * 0.64, p0[1] * 0.36 + p2[1] * 0.64)],
        "#fff2ff38",
    )
    _draw_crisp_glint(canvas, (mid[0] + 1, mid[1] - 2), radius * 0.36, radius * 0.44, color=ip.GOLD_HI, edge=ip.GOLD_DARK, edge_width=2.5)
    _draw_crisp_glint(canvas, (mid[0] + 1, mid[1] - 2), radius * 0.17, radius * 0.21, color="#ffffff", edge=None, edge_width=0)
    for v in tri:
        _draw_studded_rivet(canvas, v, radius * 0.088, silver=True)


# ---------------------------------------------------------------------------
# 1. advantage_power (BUFF) — Royal-violet & gold d20 + upward chevron crown
# ---------------------------------------------------------------------------

def draw_advantage_power() -> Image.Image:
    c = ip.new_power_canvas(SIZE)

    # Twin sweeping upward golden chevron wing-arcs framing upper flanks
    for side in (-1, 1):
        arc_pts = ip.bezier_points(
            (CX + side * 144, CY + 108),
            (CX + side * 204, CY + 8),
            (CX + side * 162, CY - 92),
            (CX + side * 88, CY - 144),
            steps=32,
        )
        ip.draw_ribbon(
            c, arc_pts, [10, 26, 20, 8],
            [ip.GOLD_DARK, ip.GOLD, ip.GOLD_LIGHT, ip.GOLD_HI],
            edge=ip.INK, edge_width=6,
        )
        hi_pts = ip.bezier_points(
            (CX + side * 148, CY + 92),
            (CX + side * 195, CY + 4),
            (CX + side * 155, CY - 84),
            (CX + side * 92, CY - 138),
            steps=24,
        )
        ip.draw_stroke(c, hi_pts, ip.GOLD_HI, 4.0, opacity=0.88)

    # Faceted d20 positioned slightly lower so upward chevron crown breathes cleanly
    _draw_faceted_icosa(c, (CX, CY + 42), radius=146, rotation_deg=-4.0)

    # Bold upward gold double-chevron crown cleanly above the d20 apex
    for y_top, w_half, h, thick, pal in (
        (54, 78, 48, 22, [ip.GOLD_HI, ip.GOLD_LIGHT, ip.GOLD, ip.GOLD_DARK]),
        (90, 48, 30, 14, [ip.GOLD_LIGHT, ip.GOLD, ip.GOLD_DARK]),
    ):
        chev = [
            (CX - w_half, y_top + h),
            (CX, y_top),
            (CX + w_half, y_top + h),
            (CX + w_half - thick * 0.85, y_top + h + thick * 0.62),
            (CX, y_top + thick * 1.15),
            (CX - w_half + thick * 0.85, y_top + h + thick * 0.62),
        ]
        ip.draw_polygon(c, chev, pal, start=(CX, y_top), end=(CX, y_top + h + thick), edge=ip.INK, width=6)

    # Crisp corner sparkles
    _draw_crisp_glint(c, (108, 174), 19, 25, ip.GOLD_HI, edge=ip.INK, edge_width=3.5)
    _draw_crisp_glint(c, (404, 198), 16, 21, ip.ICE_BLUE, edge=ip.INK, edge_width=3.0)
    return _finish_power(c, is_buff=True, seed=101, rim_color=ip.GOLD_LIGHT)


# ---------------------------------------------------------------------------
# 2. ac_power (BUFF) — Sculpted sapphire & silver kite shield + lush lily crest
# ---------------------------------------------------------------------------

def draw_ac_power() -> Image.Image:
    c = ip.new_power_canvas(SIZE)

    def shield_pts(s: float, oy: float = 0.0) -> list[tuple[float, float]]:
        top = [(CX - 152 * s, 96 * s + (1 - s) * CY + oy),
               (CX - 72 * s, 70 * s + (1 - s) * CY + oy),
               (CX, 56 * s + (1 - s) * CY + oy),
               (CX + 72 * s, 70 * s + (1 - s) * CY + oy),
               (CX + 152 * s, 96 * s + (1 - s) * CY + oy)]
        right = ip.bezier_points(
            top[-1],
            (CX + 166 * s, 218 * s + (1 - s) * CY + oy),
            (CX + 128 * s, 350 * s + (1 - s) * CY + oy),
            (CX, 444 * s + (1 - s) * CY + oy),
            steps=28,
        )
        left = ip.bezier_points(
            (CX, 444 * s + (1 - s) * CY + oy),
            (CX - 128 * s, 350 * s + (1 - s) * CY + oy),
            (CX - 166 * s, 218 * s + (1 - s) * CY + oy),
            top[0],
            steps=28,
        )
        return top + right[1:] + left[1:-1]

    outer = shield_pts(1.02)
    mid = shield_pts(0.86, oy=2.0)
    inner = shield_pts(0.77, oy=3.0)

    ip.draw_polygon(c, outer, [ip.GOLD_HI, ip.GOLD_LIGHT, ip.GOLD, ip.GOLD_MID, ip.GOLD_DARK], start=(108, 76), end=(394, 424), edge=ip.INK, width=9)
    ip.draw_polygon(c, mid, [ip.SILVER_HI, ip.SILVER, ip.SILVER_DARK, ip.SILVER_SHADE], start=(130, 100), end=(380, 400), edge=ip.INK, width=5)

    in_mask = ip.poly_mask((SIZE, SIZE), inner)
    ip.fill_mask_radial(
        c, in_mask,
        ["#c2e7ff", ip.DAWN_BLUE, ip.SAPPHIRE, "#213366", "#151b3d"],
        center=(CX - 42, CY - 62), radius=244,
    )
    right_clip = Image.new("L", (SIZE, SIZE), 0)
    ImageDraw.Draw(right_clip).rectangle((CX, 0, SIZE, SIZE), fill=255)
    r_mask = Image.fromarray(np.minimum(np.asarray(in_mask), np.asarray(right_clip)))
    ip.fill_mask_linear(c, r_mask, ["#19224d00", "#14113370"], (CX, CY), (CX + 132, CY + 62))

    # Diagonal bright glass sheen band across upper-left sapphire plate
    sheen_poly = [(118, 166), (282, 82), (318, 114), (132, 232)]
    s_mask = Image.fromarray(np.minimum(np.asarray(in_mask), np.asarray(ip.poly_mask((SIZE, SIZE), sheen_poly))))
    ip.fill_mask_linear(c, s_mask, ["#ffffff88", "#d7f0ff1e"], (140, 110), (290, 210))

    # Subtle heraldic spine rib behind the lily
    ip.draw_stroke(c, [(CX, 98), (CX, 402)], ip.GOLD_MID, 6.0, opacity=0.60)
    ip.draw_stroke(c, [(CX - 2, 104), (CX - 2, 398)], ip.GOLD_LIGHT, 2.5, opacity=0.65)
    ip.draw_stroke(c, inner, ip.INK, 5.5, closed=True)
    ip.draw_stroke(c, [(134, 120), (CX, 92), (378, 120)], ip.GOLD_HI, 4.5, opacity=0.88)

    # Lush sculpted ivory Lily blossom crest centered boldly inside shield
    _draw_lush_lily(
        c, (CX, CY - 4), scale=1.18,
        petal_colors=["#ffffff", "#fffdf6", "#ebe4f0", "#b8a8c9"],
        back_petal_colors=["#f0e9f5", "#d1c5e0", "#8c7da6"],
        vein_color=ip.GOLD_MID,
        core_colors=[ip.GOLD_HI, ip.GOLD, ip.GOLD_DARK],
        edge_width=4.6,
    )

    for pt in ((144, 126), (368, 126), (CX, 88), (CX, 402)):
        _draw_studded_rivet(c, pt, 11.5)

    _draw_crisp_glint(c, (152, 134), 20, 26, "#ffffff", edge=ip.INK, edge_width=3.0)
    _draw_crisp_glint(c, (348, 304), 14, 18, ip.GOLD_LIGHT, edge=ip.INK, edge_width=2.5)
    return _finish_power(c, is_buff=True, seed=102, rim_color=ip.ICE_BLUE)


# ---------------------------------------------------------------------------
# 3. atk_power (BUFF) — Platinum-silver blade slicing through crimson-gold burst
# ---------------------------------------------------------------------------

def draw_atk_power() -> Image.Image:
    c = ip.new_power_canvas(SIZE)

    # Sharp crimson-gold targeting diamond burst behind upper-right blade
    bx, by = 296.0, 206.0
    outer_star = []
    for i in range(8):
        a = i * math.pi / 4
        r = 158.0 if i % 2 == 0 else 64.0
        outer_star.append((bx + math.cos(a) * r, by + math.sin(a) * r))
    ip.draw_polygon(
        c, outer_star,
        [ip.GOLD_HI, ip.AMBER, ip.EMBER, ip.CRIMSON, "#6e1c30"],
        radial_center=(bx, by), radial_radius=162, edge=ip.INK, width=7.5,
    )
    inner_star = []
    for i in range(8):
        a = i * math.pi / 4 + math.pi / 8
        r = 98.0 if i % 2 == 0 else 44.0
        inner_star.append((bx + math.cos(a) * r, by + math.sin(a) * r))
    ip.draw_polygon(
        c, inner_star,
        ["#fffff2", ip.GOLD_LIGHT, ip.AMBER],
        radial_center=(bx, by), radial_radius=102, edge=ip.INK, width=4.5,
    )

    # Diagonal dueling blade sweeping SW -> NE (cool platinum vs steel-blue contrast against warm burst!)
    p_base = (150.0, 362.0)
    p_tip = (426.0, 82.0)
    u = np.array([p_tip[0] - p_base[0], p_tip[1] - p_base[1]], dtype=np.float32)
    length = float(np.linalg.norm(u))
    u /= length
    v = np.array([-u[1], u[0]], dtype=np.float32)

    def bpt(s: float, w: float) -> tuple[float, float]:
        p = np.array(p_base) + u * (s * length) + v * w
        return (float(p[0]), float(p[1]))

    blade_full = [bpt(0.0, -30), bpt(0.76, -26), bpt(1.0, 0), bpt(0.76, 26), bpt(0.0, 30)]
    blade_left = [bpt(0.0, -30), bpt(0.76, -26), bpt(1.0, 0), bpt(0.0, 0)]
    blade_right = [bpt(0.0, 0), bpt(1.0, 0), bpt(0.76, 26), bpt(0.0, 30)]
    ip.draw_polygon(c, blade_full, ip.SILVER_DARK, edge=ip.INK, width=10)
    ip.draw_polygon(c, blade_left, ["#ffffff", "#f0f6ff", "#c4d7f0"], start=bpt(0, -30), end=bpt(1, 0))
    ip.draw_polygon(c, blade_right, ["#b8c4e0", "#717ea3", "#3d3f66"], start=bpt(0, 0), end=bpt(0.85, 30))
    # Bold crimson fuller ridge dividing the two beveled steel planes
    ip.draw_stroke(c, [bpt(0.06, 0), bpt(0.84, 0)], ip.CRIMSON, 10.5)
    ip.draw_stroke(c, [bpt(0.08, -1.5), bpt(0.80, -1.5)], ip.GOLD_HI, 3.0)

    # Ornate champagne-gold swept crossguard
    guard = [
        bpt(0.04, -86), bpt(0.11, -56), bpt(0.08, 0), bpt(0.11, 56),
        bpt(0.04, 86), bpt(-0.04, 62), bpt(-0.01, 0), bpt(-0.04, -62),
    ]
    ip.draw_polygon(
        c, guard, [ip.GOLD_HI, ip.GOLD_LIGHT, ip.GOLD, ip.GOLD_MID, ip.GOLD_DARK],
        start=bpt(0.04, -86), end=bpt(0.04, 86), edge=ip.INK, width=7,
    )
    gc = bpt(0.03, 0)
    ip.draw_ellipse(
        c, (gc[0] - 17, gc[1] - 17, gc[0] + 17, gc[1] + 17),
        [ip.CRIMSON_HI, ip.CRIMSON, ip.BLOOD],
        radial_center=(gc[0] - 5, gc[1] - 5), radial_radius=19, edge=ip.GOLD_HI, width=4.5,
    )

    grip = [bpt(-0.02, -16), bpt(-0.26, -14), bpt(-0.26, 14), bpt(-0.02, 16)]
    ip.draw_polygon(c, grip, [ip.CRIMSON, ip.BLOOD, "#2e0f20"], start=bpt(-0.02, -16), end=bpt(-0.02, 16), edge=ip.INK, width=7)
    for gs in (-0.08, -0.14, -0.20):
        ip.draw_stroke(c, [bpt(gs - 0.015, -14), bpt(gs + 0.015, 14)], ip.GOLD_LIGHT, 4.5)

    pm = bpt(-0.30, 0)
    ip.draw_ellipse(
        c, (pm[0] - 25, pm[1] - 25, pm[0] + 25, pm[1] + 25),
        [ip.GOLD_HI, ip.GOLD, ip.GOLD_DARK],
        radial_center=(pm[0] - 8, pm[1] - 8), radial_radius=28, edge=ip.INK, width=7,
    )
    ip.draw_ellipse(
        c, (pm[0] - 11, pm[1] - 11, pm[0] + 11, pm[1] + 11),
        [ip.CRIMSON_HI, ip.CRIMSON, ip.BLOOD], edge=ip.INK, width=3,
    )

    _draw_crisp_glint(c, p_tip, 24, 34, "#fffff2", edge=ip.INK, edge_width=3.5)
    _draw_crisp_glint(c, (206, 134), 13, 17, ip.GOLD_HI, edge=ip.INK, edge_width=2.5)
    return _finish_power(c, is_buff=True, seed=103, rim_color=ip.GOLD_LIGHT)


# ---------------------------------------------------------------------------
# 4. save_power (BUFF) — Emerald-sage winged ward diamond + crisp ricochet arc
# ---------------------------------------------------------------------------

def draw_save_power() -> Image.Image:
    c = ip.new_power_canvas(SIZE)

    wing_pal = [ip.GOLD_HI, "#e8f7e6", ip.CEDAR_LIGHT, ip.CEDAR_SAGE, "#2f5f56"]
    _draw_tapered_wing(c, (CX - 54, CY + 18), -1.0, span=154, height=136, feathers=wing_pal, vein=ip.GOLD_HI, edge_width=6.0)
    _draw_tapered_wing(c, (CX + 54, CY + 18), 1.0, span=154, height=136, feathers=wing_pal, vein=ip.GOLD_HI, edge_width=6.0)

    # Central emerald-sage beveled lozenge/diamond ward
    outer_d = [(CX, CY - 166), (CX + 114, CY + 4), (CX, CY + 170), (CX - 114, CY + 4)]
    inner_d = [(CX, CY - 124), (CX + 84, CY + 4), (CX, CY + 128), (CX - 84, CY + 4)]
    ip.draw_polygon(
        c, outer_d,
        [ip.GOLD_HI, ip.GOLD_LIGHT, ip.GOLD, ip.GOLD_MID, ip.GOLD_DARK],
        start=(CX - 102, CY - 140), end=(CX + 102, CY + 144), edge=ip.INK, width=8,
    )
    ip.draw_metallic_bevel(c, outer_d, inner_ratio=0.18, edge=ip.INK, edge_width=4)

    im = ip.poly_mask((SIZE, SIZE), inner_d)
    ip.fill_mask_radial(
        c, im,
        ["#dcfff0", ip.CEDAR_LIGHT, ip.EMERALD, "#2d755d", "#183938"],
        center=(CX - 24, CY - 40), radius=160,
    )
    ip.draw_polygon(c, [(CX, CY - 124), (CX - 84, CY + 4), (CX, CY - 10)], "#ffffff42")
    ip.draw_polygon(c, [(CX, CY + 128), (CX + 84, CY + 4), (CX, CY + 18)], "#0f2d2c55")
    ip.draw_stroke(c, inner_d, ip.INK, 5.5, closed=True)

    # Crisp central champagne-gold raised chevron/shield boss
    boss = [
        (CX, CY - 60), (CX + 42, CY - 14), (CX + 26, CY + 46),
        (CX, CY + 70), (CX - 26, CY + 46), (CX - 42, CY - 14),
    ]
    ip.draw_polygon(
        c, boss, [ip.GOLD_HI, ip.GOLD, ip.GOLD_DARK],
        start=(CX - 36, CY - 55), end=(CX + 36, CY + 62), edge=ip.INK, width=6,
    )
    ip.draw_polygon(
        c, [(CX, CY - 28), (CX + 19, CY + 4), (CX, CY + 36), (CX - 19, CY + 4)],
        ["#e8fff6", ip.EMERALD, "#1c4d42"], edge=ip.INK, width=3.5,
    )

    # Clean ricochet deflection spark tucked crisply onto upper-right diamond bevel
    ric_pts = ip.bezier_points((304, 152), (344, 154), (368, 186), steps=20)
    ip.draw_ribbon(
        c, ric_pts, [6, 15, 5],
        [ip.SILVER_HI, "#ffffff", ip.GOLD_LIGHT],
        edge=ip.INK, edge_width=3.8,
    )
    _draw_crisp_glint(c, (346, 148), 26, 32, "#ffffff", edge=ip.INK, edge_width=3.5)
    _draw_crisp_glint(c, (108, 198), 14, 18, ip.GOLD_HI, edge=ip.INK, edge_width=2.5)
    return _finish_power(c, is_buff=True, seed=104, rim_color=ip.CEDAR_LIGHT)


# ---------------------------------------------------------------------------
# 5. dc_power (BUFF) — Crowned amethyst astrolabe rune-lock orb + spikes
# ---------------------------------------------------------------------------

def draw_dc_power() -> Image.Image:
    c = ip.new_power_canvas(SIZE)
    oy = CY + 28

    # 7 radiating sharp gold difficulty spikes (skip top for crown)
    for i in range(8):
        ang = math.radians(i * 45)
        is_card = (i % 2 == 0)
        if i == 6:
            continue
        r0 = 110
        r1 = 186 if is_card else 156
        hw = 27 if is_card else 18
        perp = ang + math.pi / 2
        tip = (CX + math.cos(ang) * r1, oy + math.sin(ang) * r1)
        b1 = (CX + math.cos(ang) * r0 + math.cos(perp) * hw, oy + math.sin(ang) * r0 + math.sin(perp) * hw)
        b2 = (CX + math.cos(ang) * r0 - math.cos(perp) * hw, oy + math.sin(ang) * r0 - math.sin(perp) * hw)
        ip.draw_polygon(c, [b1, tip, b2], [ip.GOLD_HI, ip.GOLD, ip.GOLD_DARK], start=b1, end=tip, edge=ip.INK, width=6)
        ip.draw_stroke(c, [(CX + math.cos(ang) * (r0 + 10), oy + math.sin(ang) * (r0 + 10)), tip], ip.GOLD_HI, 3.0, opacity=0.80)

    # Fuller regal 3-peak champagne-gold crown seated firmly atop the orb
    crown = [
        (CX - 92, 160), (CX - 106, 76), (CX - 48, 114),
        (CX, 54),
        (CX + 48, 114), (CX + 106, 76), (CX + 92, 160),
    ]
    ip.draw_polygon(
        c, crown, [ip.GOLD_HI, ip.GOLD_LIGHT, ip.GOLD, ip.GOLD_MID, ip.GOLD_DARK],
        start=(CX - 100, 56), end=(CX + 100, 160), edge=ip.INK, width=7.5,
    )
    # Pearls tipping each crown peak
    for px, py, pr in ((CX - 106, 74, 12), (CX + 106, 74, 12), (CX, 56, 14)):
        _draw_studded_rivet(c, (px, py), pr, silver=True)
    # Center amethyst jewel in crown band
    ip.draw_polygon(
        c, [(CX, 92), (CX + 16, 118), (CX, 142), (CX - 16, 118)],
        ["#f6e8ff", ip.VIOLET, ip.ABYSS], edge=ip.INK, width=3.5,
    )

    # Beveled gold astrolabe ring housing the amethyst arcane orb
    r_out = 132
    ip.draw_ellipse(
        c, (CX - r_out, oy - r_out, CX + r_out, oy + r_out),
        [ip.GOLD_HI, ip.GOLD_LIGHT, ip.GOLD, ip.GOLD_MID, ip.GOLD_DARK],
        start=(CX - r_out, oy - r_out), end=(CX + r_out, oy + r_out), edge=ip.INK, width=8,
    )
    r_in = 104
    ip.draw_ellipse(
        c, (CX - r_in, oy - r_in, CX + r_in, oy + r_in),
        ["#f4e6ff", "#b896ec", ip.VIOLET, "#3e2269", "#1d1033"],
        radial_center=(CX - 34, oy - 40), radial_radius=142, edge=ip.INK, width=6,
    )
    # Fine gold astrolabe dial ticks around inner rim
    for k in range(12):
        a = math.radians(k * 30)
        p0 = (CX + math.cos(a) * 86, oy + math.sin(a) * 86)
        p1 = (CX + math.cos(a) * 99, oy + math.sin(a) * 99)
        ip.draw_stroke(c, [p0, p1], ip.GOLD_LIGHT, 3.5 if k % 3 == 0 else 2.2, opacity=0.72)

    # Glossy crescent reflection inside orb
    ip.draw_arc_band(
        c, (CX, oy), 66, 84, 198, 258,
        ["#ffffff", ip.LAVENDER], edge=None, edge_width=0,
        grad_start=(CX - 80, oy - 75), grad_end=(CX, oy),
    )

    # Ornate occult diamond-ring keyhole sigil (more refined & luxury than a cartoon padlock)
    ring_k = [(CX, oy - 62), (CX + 34, oy - 22), (CX, oy + 14), (CX - 34, oy - 22)]
    ip.draw_polygon(c, ring_k, [ip.GOLD_HI, ip.GOLD_LIGHT, ip.GOLD], edge=ip.INK, width=5.5)
    stem_k = [(CX - 14, oy + 4), (CX + 14, oy + 4), (CX + 30, oy + 68), (CX, oy + 58), (CX - 30, oy + 68)]
    ip.draw_polygon(c, stem_k, [ip.GOLD_LIGHT, ip.GOLD, ip.GOLD_MID], edge=ip.INK, width=5.5)
    # Inner glowing amethyst-white diamond eye
    ip.draw_polygon(
        c, [(CX, oy - 40), (CX + 16, oy - 22), (CX, oy - 4), (CX - 16, oy - 22)],
        ["#ffffff", "#e5c8ff", ip.VIOLET], edge=ip.INK_SOFT, width=2.8,
    )

    _draw_crisp_glint(c, (176, oy - 58), 16, 20, "#ffffff", edge=ip.INK, edge_width=2.5)
    return _finish_power(c, is_buff=True, seed=105, rim_color=ip.LAVENDER)


# ---------------------------------------------------------------------------
# 6. focus_power (BUFF) — Luminous lotus eye in concentric gold rings
# ---------------------------------------------------------------------------

def draw_focus_power() -> Image.Image:
    c = ip.new_power_canvas(SIZE)

    # Outer engraved gold filigree concentration ring
    ip.draw_arc_band(
        c, (CX, CY), 148, 176, 0, 360,
        [ip.GOLD_HI, ip.GOLD, ip.GOLD_MID, ip.GOLD_DARK, ip.GOLD_LIGHT],
        edge=ip.INK, edge_width=6.5, grad_start=(90, 90), grad_end=(420, 420),
    )
    for ang_deg in (0, 90, 180, 270):
        a = math.radians(ang_deg)
        nx, ny = CX + math.cos(a) * 162, CY + math.sin(a) * 162
        ip.draw_polygon(
            c, [(nx, ny - 23), (nx + 23, ny), (nx, ny + 23), (nx - 23, ny)],
            [ip.GOLD_HI, ip.GOLD_LIGHT, ip.GOLD_MID], edge=ip.INK, width=5.5,
        )
        ip.draw_polygon(
            c, [(nx, ny - 10), (nx + 10, ny), (nx, ny + 10), (nx - 10, ny)],
            ["#ffffff", ip.LAVENDER], edge=ip.INK_SOFT, width=2.2,
        )

    # Serene lotus petals fanning cleanly top & bottom
    for deg, w, dist in (
        (-132, 50, 152), (-90, 62, 166), (-48, 50, 152),
        (48, 50, 152), (90, 62, 166), (132, 50, 152),
    ):
        a = math.radians(deg)
        b = (CX + math.cos(a) * 44, CY + math.sin(a) * 44)
        t = (CX + math.cos(a) * dist, CY + math.sin(a) * dist)
        ip.draw_petal(
            c, b, t, width=w, curve=0.0,
            colors=[ip.GOLD_LIGHT, "#fff4f8", ip.LAVENDER, ip.VIOLET],
            vein_color=ip.GOLD_MID, edge=ip.INK, edge_width=5.0,
        )

    ip.draw_ellipse(
        c, (CX - 118, CY - 118, CX + 118, CY + 118),
        ["#4a306b", ip.ABYSS], edge=ip.GOLD_LIGHT, width=6,
    )

    # Bold horizontal almond / lotus eye contour
    top_e = ip.bezier_points((CX - 154, CY), (CX - 76, CY - 108), (CX + 76, CY - 108), (CX + 154, CY), steps=32)
    bot_e = ip.bezier_points((CX + 154, CY), (CX + 76, CY + 108), (CX - 76, CY + 108), (CX - 154, CY), steps=32)
    eye_outer = top_e + bot_e[1:-1]
    ip.draw_polygon(
        c, eye_outer,
        [ip.GOLD_HI, ip.GOLD_LIGHT, ip.GOLD, ip.GOLD_DARK],
        start=(CX, CY - 92), end=(CX, CY + 92), edge=ip.INK, width=8,
    )

    top_s = ip.bezier_points((CX - 126, CY), (CX - 62, CY - 82), (CX + 62, CY - 82), (CX + 126, CY), steps=28)
    bot_s = ip.bezier_points((CX + 126, CY), (CX + 62, CY + 82), (CX - 62, CY + 82), (CX - 126, CY), steps=28)
    sclera = top_s + bot_s[1:-1]
    sm = ip.poly_mask((SIZE, SIZE), sclera)
    ip.fill_mask_radial(c, sm, ["#ffffff", "#fff9ee", "#e6d8f5", "#b29bc9"], center=(CX, CY - 16), radius=118)
    ip.draw_stroke(c, sclera, ip.INK, 5.0, closed=True)

    iris_m = Image.fromarray(np.minimum(np.asarray(sm), np.asarray(ip.ellipse_mask((SIZE, SIZE), (CX - 68, CY - 68, CX + 68, CY + 68)))))
    ip.fill_mask_radial(
        c, iris_m,
        ["#fffbe0", ip.GOLD, "#b089eb", ip.VIOLET, "#2d1a4f"],
        center=(CX, CY), radius=68,
    )
    ip.draw_arc_band(c, (CX, CY), 63, 69, 0, 360, ip.INK, edge=None, edge_width=0)

    ip.draw_polygon(
        c, [(CX, CY - 46), (CX + 26, CY), (CX, CY + 46), (CX - 26, CY)],
        [ip.INK_DEEP, "#2c1747", ip.INK_DEEP], edge=ip.GOLD_LIGHT, width=4.5,
    )
    ip.draw_polygon(
        c, [(CX, CY - 26), (CX + 12, CY), (CX, CY + 26), (CX - 12, CY)],
        ["#ffffff", ip.GOLD_HI, ip.GOLD],
    )
    _draw_crisp_glint(c, (CX - 28, CY - 26), 17, 21, "#ffffff", edge=None, edge_width=0)
    _draw_crisp_glint(c, (CX + 148, CY - 84), 14, 18, ip.GOLD_HI, edge=ip.INK, edge_width=2.5)
    return _finish_power(c, is_buff=True, seed=106, rim_color=ip.GOLD_LIGHT)


# ---------------------------------------------------------------------------
# 7. summoned_ally_power (BUFF) — Ethereal spirit lily tethered to gold bell
# ---------------------------------------------------------------------------

def draw_summoned_ally_power() -> Image.Image:
    c = ip.new_power_canvas(SIZE)

    # Flowing luminous golden musical tether ribbon sweeping cleanly underneath
    tether = ip.bezier_points((154, 240), (118, 412), (274, 444), (344, 304), steps=44)
    ip.draw_ribbon(
        c, tether, [14, 24, 20, 14],
        [ip.GOLD_HI, ip.GOLD, ip.GOLD_MID, ip.GOLD_DARK],
        edge=ip.INK, edge_width=6.0,
    )
    # Rising graceful spirit mist curl hugging left edge of blossom
    wisp = ip.bezier_points((108, 344), (66, 268), (88, 178), (168, 134), steps=32)
    ip.draw_ribbon(
        c, wisp, [6, 26, 28, 12],
        ["#b6d8f5", "#e8f6ff", "#ffffff", ip.LAVENDER],
        edge=ip.INK, edge_width=4.5,
    )

    # Gleaming sculpted champagne-gold requiem handbell (right focal point, slightly larger)
    bc = (336.0, 294.0)
    rot_b = 14.0
    hr = _rot((bc[0], bc[1] - 96), bc, rot_b)
    ip.draw_ellipse(c, (hr[0] - 26, hr[1] - 26, hr[0] + 26, hr[1] + 26), [ip.GOLD_HI, ip.GOLD, ip.GOLD_DARK], edge=ip.INK, width=6.5)
    ip.draw_ellipse(c, (hr[0] - 10, hr[1] - 10, hr[0] + 10, hr[1] + 10), ip.INK_SOFT)
    cl = _rot((bc[0], bc[1] + 82), bc, rot_b)
    ip.draw_ellipse(c, (cl[0] - 20, cl[1] - 20, cl[0] + 20, cl[1] + 20), [ip.GOLD_HI, ip.GOLD_MID, ip.GOLD_DARK], edge=ip.INK, width=5.5)

    dome_l = ip.bezier_points(
        _rot((bc[0] - 32, bc[1] - 72), bc, rot_b),
        _rot((bc[0] - 66, bc[1] - 26), bc, rot_b),
        _rot((bc[0] - 64, bc[1] + 28), bc, rot_b),
        _rot((bc[0] - 96, bc[1] + 64), bc, rot_b),
        steps=24,
    )
    dome_r = ip.bezier_points(
        _rot((bc[0] + 96, bc[1] + 64), bc, rot_b),
        _rot((bc[0] + 64, bc[1] + 28), bc, rot_b),
        _rot((bc[0] + 66, bc[1] - 26), bc, rot_b),
        _rot((bc[0] + 32, bc[1] - 72), bc, rot_b),
        steps=24,
    )
    ip.draw_polygon(
        c, dome_l + dome_r,
        [ip.GOLD_HI, ip.GOLD_LIGHT, ip.GOLD, ip.GOLD_MID, ip.GOLD_DARK, "#693b37"],
        start=_rot((bc[0] - 76, bc[1]), bc, rot_b),
        end=_rot((bc[0] + 84, bc[1] + 44), bc, rot_b),
        edge=ip.INK, width=7.5,
    )
    lip = [
        _rot((bc[0] - 100, bc[1] + 58), bc, rot_b),
        _rot((bc[0] + 100, bc[1] + 58), bc, rot_b),
        _rot((bc[0] + 92, bc[1] + 76), bc, rot_b),
        _rot((bc[0] - 92, bc[1] + 76), bc, rot_b),
    ]
    ip.draw_polygon(c, lip, [ip.GOLD_HI, ip.GOLD, ip.GOLD_DARK], start=lip[0], end=lip[1], edge=ip.INK, width=6.0)
    # Embossed rose-mauve heart crest on bell body
    hc = _rot((bc[0], bc[1] + 6), bc, rot_b)
    heart_l = ip.bezier_points(
        _rot((hc[0], hc[1] + 26), bc, rot_b),
        _rot((hc[0] - 28, hc[1] + 4), bc, rot_b),
        _rot((hc[0] - 30, hc[1] - 24), bc, rot_b),
        _rot((hc[0], hc[1] - 9), bc, rot_b),
        steps=18,
    )
    heart_r = ip.bezier_points(
        _rot((hc[0], hc[1] - 9), bc, rot_b),
        _rot((hc[0] + 30, hc[1] - 24), bc, rot_b),
        _rot((hc[0] + 28, hc[1] + 4), bc, rot_b),
        _rot((hc[0], hc[1] + 26), bc, rot_b),
        steps=18,
    )
    ip.draw_polygon(c, heart_l + heart_r[1:], [ip.ROSE, "#9e3e6a", ip.PLUM], edge=ip.INK, width=4.5)

    # Lush ethereal pearl-white spirit lily blossom (left-upper focal point)
    _draw_lush_lily(
        c, (176, 186), scale=1.22, rotation_deg=-16,
        petal_colors=["#ffffff", "#f2f8ff", "#d9d4fa", "#8e8fd1"],
        back_petal_colors=["#e6eeff", "#c5c3ed", "#7e7fb8"],
        vein_color=ip.DAWN_BLUE,
        core_colors=[ip.GOLD_HI, ip.CYAN_GLOW, ip.DAWN_BLUE],
        edge_width=5.0,
    )

    # Crisp musical chime glints above bell
    _draw_crisp_glint(c, (292, 128), 20, 26, ip.GOLD_HI, edge=ip.INK, edge_width=3.5)
    _draw_crisp_glint(c, (406, 200), 15, 20, ip.CYAN_GLOW, edge=ip.INK, edge_width=3.0)
    return _finish_power(c, is_buff=True, seed=107, rim_color=ip.CYAN_GLOW)


# ---------------------------------------------------------------------------
# 8. smell_damage_power (BUFF) — Perfume atomizer swirl -> sharp golden bursts
# ---------------------------------------------------------------------------

def draw_smell_damage_power() -> Image.Image:
    c = ip.new_power_canvas(SIZE)

    # Faceted perfume flacon tilted NE so its UNCORKED gold mouth aims right at the burst!
    vc = (138.0, 368.0)
    v_rot = 44.0
    mouth = _rot((vc[0], vc[1] - 74), vc, v_rot)
    u_vec = (math.sin(math.radians(v_rot)), -math.cos(math.radians(v_rot)))
    emit = (mouth[0] + u_vec[0] * 4, mouth[1] + u_vec[1] * 4)

    # Back wide billowing amber-rose mist plume genuinely emerging from the bottle mouth
    back_plume = ip.bezier_points(emit, (214, 240), (314, 260), (376, 134), steps=44)
    ip.draw_ribbon(
        c, back_plume, [16, 48, 38, 12],
        ["#9e324a", "#f07a8e", ip.AMBER, ip.GOLD_LIGHT],
        edge=ip.INK, edge_width=6.0,
    )
    # Front slender sweeping champagne-gold scent ribbon twisting across the main plume
    main_plume = ip.bezier_points(emit, (186, 178), (294, 206), (366, 132), steps=48)
    ip.draw_ribbon(
        c, main_plume, [14, 34, 30, 12],
        ["#d95f76", ip.AMBER, ip.GOLD, ip.GOLD_HI],
        edge=ip.INK, edge_width=6.5,
    )
    # Luminous swirling ivory-gold inner aroma stream
    core_pts = ip.bezier_points((emit[0] + 6, emit[1] - 6), (202, 200), (296, 208), (362, 136), steps=40)
    ip.draw_ribbon(
        c, core_pts, [5, 14, 12, 5],
        ["#fff2d6", ip.GOLD_LIGHT, "#ffffff"],
        edge=None, edge_width=0,
    )

    # Little uncorked gold neck & open flared atomizer collar aimed NE
    neck = [
        _rot((vc[0] - 19, vc[1] - 68), vc, v_rot),
        _rot((vc[0] + 19, vc[1] - 68), vc, v_rot),
        _rot((vc[0] + 19, vc[1] - 42), vc, v_rot),
        _rot((vc[0] - 19, vc[1] - 42), vc, v_rot),
    ]
    ip.draw_polygon(c, neck, [ip.GOLD_HI, ip.GOLD, ip.GOLD_DARK], start=neck[0], end=neck[1], edge=ip.INK, width=5.5)
    lip = [
        _rot((vc[0] - 28, vc[1] - 80), vc, v_rot),
        _rot((vc[0] + 28, vc[1] - 80), vc, v_rot),
        _rot((vc[0] + 24, vc[1] - 64), vc, v_rot),
        _rot((vc[0] - 24, vc[1] - 64), vc, v_rot),
    ]
    ip.draw_polygon(c, lip, [ip.GOLD_HI, ip.GOLD_LIGHT, ip.GOLD_MID], start=lip[0], end=lip[1], edge=ip.INK, width=5.5)
    # Tiny glowing open mouth rim peeking where mist pours out
    m_open = _rot((vc[0], vc[1] - 78), vc, v_rot)
    ip.draw_ellipse(
        c, (m_open[0] - 16, m_open[1] - 9, m_open[0] + 16, m_open[1] + 9),
        [ip.GOLD_HI, ip.AMBER], edge=ip.INK, width=3.5,
    )

    # Diamond-cut glass flacon body filled with warm glowing rose-amber perfume
    body = [
        _rot((vc[0], vc[1] - 48), vc, v_rot),
        _rot((vc[0] + 54, vc[1] - 8), vc, v_rot),
        _rot((vc[0] + 42, vc[1] + 52), vc, v_rot),
        _rot((vc[0], vc[1] + 64), vc, v_rot),
        _rot((vc[0] - 42, vc[1] + 52), vc, v_rot),
        _rot((vc[0] - 54, vc[1] - 8), vc, v_rot),
    ]
    ip.draw_polygon(
        c, body,
        ["#fff5d6", ip.HONEY, ip.EMBER, ip.ROSE, "#6e203e"],
        radial_center=_rot((vc[0] - 14, vc[1] - 6), vc, v_rot), radial_radius=74,
        edge=ip.INK, width=7.5,
    )
    # Specular glass facet slice on upper-left cheek
    ip.draw_polygon(
        c,
        [_rot((vc[0], vc[1] - 42), vc, v_rot),
         _rot((vc[0] - 46, vc[1] - 6), vc, v_rot),
         _rot((vc[0] - 28, vc[1] + 18), vc, v_rot),
         _rot((vc[0] - 8, vc[1] - 20), vc, v_rot)],
        ["#ffffffcc", "#fff2cc30"],
        start=_rot((vc[0] - 40, vc[1] - 20), vc, v_rot),
        end=_rot((vc[0], vc[1] + 10), vc, v_rot),
    )

    # Cluster of razor-sharp golden dagger-like sparkle bursts crowning the scent trail
    _draw_crisp_glint(c, (368, 130), 68, 92, [ip.GOLD_HI, ip.GOLD, ip.EMBER], points=4, rotation_deg=32, edge=ip.INK, edge_width=6.0)
    _draw_crisp_glint(c, (368, 130), 34, 46, "#ffffff", points=4, rotation_deg=32, edge=None, edge_width=0)
    _draw_crisp_glint(c, (268, 126), 28, 40, ip.GOLD_LIGHT, points=4, rotation_deg=12, edge=ip.INK, edge_width=4.5)
    _draw_crisp_glint(c, (396, 250), 26, 36, ip.ROSE, points=4, rotation_deg=-18, edge=ip.INK, edge_width=4.5)
    _draw_crisp_glint(c, (286, 336), 19, 25, ip.GOLD_HI, points=4, rotation_deg=8, edge=ip.INK, edge_width=3.5)
    return _finish_power(c, is_buff=True, seed=108, rim_color=ip.GOLD_LIGHT)


# ---------------------------------------------------------------------------
# 9. smell_target_power (DEBUFF) — Crimson crosshair pierced by toxic-mauve plume
# ---------------------------------------------------------------------------

def draw_smell_target_power() -> Image.Image:
    c = ip.new_power_canvas(SIZE)

    # Heavy beveled crimson-plum crosshair ring
    ip.draw_arc_band(
        c, (CX, CY + 12), 108, 148, 0, 360,
        ["#f27490", ip.CRIMSON, "#731a34", "#3b1024", "#c93e66"],
        edge=ip.INK, edge_width=8, grad_start=(110, 110), grad_end=(400, 400),
    )
    # Subtle 45° tactical reticle notches on outer rim
    for k in (45, 135, 225, 315):
        a = math.radians(k)
        p0 = (CX + math.cos(a) * 114, CY + 12 + math.sin(a) * 114)
        p1 = (CX + math.cos(a) * 142, CY + 12 + math.sin(a) * 142)
        ip.draw_stroke(c, [p0, p1], ip.GOLD_LIGHT, 5.0, opacity=0.65)
    ip.draw_arc_band(
        c, (CX, CY + 12), 66, 80, 0, 360,
        ["#ffbfd0", "#cf3466", "#59132e"], edge=ip.INK, edge_width=4,
    )

    # 4 thick sharp inward crosshair spikes
    for ang_deg in (0, 90, 180, 270):
        a = math.radians(ang_deg)
        p = a + math.pi / 2
        tip = (CX + math.cos(a) * 58, CY + 12 + math.sin(a) * 58)
        b1 = (CX + math.cos(a) * 184 + math.cos(p) * 20, CY + 12 + math.sin(a) * 184 + math.sin(p) * 20)
        b2 = (CX + math.cos(a) * 184 - math.cos(p) * 20, CY + 12 + math.sin(a) * 184 - math.sin(p) * 20)
        ip.draw_polygon(c, [b1, tip, b2], [ip.CRIMSON_HI, ip.CRIMSON, ip.BLOOD], start=b1, end=tip, edge=ip.INK, width=6)

    ip.draw_ellipse(
        c, (CX - 36, CY - 24, CX + 36, CY + 48),
        ["#ffd4f2", "#c83ea8", "#4d123d"],
        radial_center=(CX - 6, CY + 6), radial_radius=44, edge=ip.INK, width=5,
    )

    # Connected toxic-mauve mist tendrils branching cleanly off the main plume behind the ring
    tendril_l = ip.bezier_points((CX - 6, 178), (CX - 76, 146), (CX - 102, 106), (CX - 68, 72), steps=28)
    ip.draw_ribbon(
        c, tendril_l, [24, 20, 12, 5],
        ["#8d2880", "#d96df2", "#f5c4ff"],
        edge=ip.INK, edge_width=5.5,
    )
    tendril_r = ip.bezier_points((CX + 12, 152), (CX + 82, 136), (CX + 104, 96), (CX + 78, 70), steps=28)
    ip.draw_ribbon(
        c, tendril_r, [22, 18, 11, 5],
        ["#7d2173", "#cf63eb", "#f2b8ff"],
        edge=ip.INK, edge_width=5.5,
    )

    # Graceful tapered curling toxic-mauve scent plume piercing downward through the bullseye
    plume = ip.bezier_points((CX - 26, 62), (CX + 70, 116), (CX - 66, 206), (CX, 326), steps=40)
    ip.draw_ribbon(
        c, plume, [10, 42, 46, 36],
        ["#f8d4ff", "#d96df2", "#942885", "#4b1348"],
        edge=ip.INK, edge_width=7.0,
    )
    fil = ip.bezier_points((CX - 12, 82), (CX + 46, 130), (CX - 46, 210), (CX, 324), steps=36)
    ip.draw_ribbon(c, fil, [4, 15, 16, 10], ["#ffffff", "#f2b0ff", "#e88fff"], edge=None, edge_width=0)

    # Sharp beveled downward-pointing magenta-crimson arrowhead exiting bottom of reticle
    arrow = [
        (CX - 60, 316), (CX - 22, 316), (CX - 22, 294), (CX + 22, 294),
        (CX + 22, 316), (CX + 60, 316), (CX, 444),
    ]
    ip.draw_polygon(
        c, arrow,
        ["#ffbeee", "#de4d8c", "#8e1c4a", "#3c0c24"],
        start=(CX - 34, 316), end=(CX + 20, 440), edge=ip.INK, width=7.5,
    )
    ip.draw_stroke(c, [(CX - 34, 330), (CX, 424)], "#ffe8f5", 4.5, opacity=0.82)

    _draw_crisp_glint(c, (CX, CY + 12), 16, 22, "#ffeaff", edge=ip.INK, edge_width=2.5)
    _draw_crisp_glint(c, (150, 342), 13, 17, "#ff91b0", edge=ip.INK, edge_width=2.5)
    return _finish_power(c, is_buff=False, seed=109, rim_color=ip.CRIMSON_HI)


# ---------------------------------------------------------------------------
# 10. dazed_power (DEBUFF) — Tilted dizzy crescent moon + spiral rings + stars
# ---------------------------------------------------------------------------

def draw_dazed_power() -> Image.Image:
    c = ip.new_power_canvas(SIZE)

    def orbit_arc(
        deg0: float,
        deg1: float,
        rx: float,
        ry: float,
        tilt: float,
        oy: float,
        widths: list[float],
        pal: list[str],
        edge_w: float = 5.5,
    ) -> None:
        angs = np.deg2rad(np.linspace(deg0, deg1, 52))
        pts = [_rot((CX + math.cos(a) * rx, CY + oy + math.sin(a) * ry), (CX, CY + oy), tilt) for a in angs]
        ip.draw_ribbon(c, pts, widths, pal, edge=ip.INK, edge_width=edge_w)

    # Back halves of dizzy elliptical halos — uniform thickness across 0°/180° joins (no pinched notch!)
    orbit_arc(174, 366, 178, 52, -22, -4, [20, 21, 21, 20], ["#591b42", "#b83f78", "#e882a2"])
    orbit_arc(174, 366, 146, 40, 18, 48, [16, 17, 17, 16], ["#4a1638", "#9d357e", "#dc94f5"])

    # Unified sculpted matte sleepy perfume mist cloud (single union mask, NO bead circles or shiny arcs!)
    cloud_mask = Image.new("L", (SIZE, SIZE), 0)
    cd = ImageDraw.Draw(cloud_mask)
    puffs = (
        (114, 336, 214, 412),
        (166, 338, 306, 434),
        (248, 332, 376, 422),
        (318, 318, 400, 392),
        (138, 372, 356, 428),
    )
    for box in puffs:
        cd.ellipse(box, fill=255)
    # Softly smooth lobe junctions with gentle blur+threshold so cloud reads as dreamy mist
    c_arr = cv2.GaussianBlur(np.asarray(cloud_mask, dtype=np.float32), (0, 0), 5.0)
    cloud_mask = Image.fromarray(np.uint8(np.clip((c_arr - 110.0) * 14.0, 0, 255)))

    kc = 13
    cloud_ink = cv2.dilate(np.asarray(cloud_mask), cv2.getStructuringElement(cv2.MORPH_ELLIPSE, (kc, kc)))
    cl_layer = Image.new("RGBA", (SIZE, SIZE), ip.rgba(ip.INK))
    cl_layer.putalpha(Image.fromarray(cloud_ink))
    c.alpha_composite(cl_layer)

    # Matte velvety mauve-plum top-to-bottom mist gradient
    ip.fill_mask_linear(
        c, cloud_mask,
        ["#c7759c", "#8f3b68", "#571f42", "#2d1129"],
        start=(CX, 322), end=(CX, 432),
    )
    # Subtle soft matte lavender mist curl across top crest inside cloud
    mist_inner = ip.bezier_points((156, 374), (210, 344), (288, 352), (344, 372), steps=28)
    ip.draw_ribbon(c, mist_inner, [4, 16, 14, 4], ["#e8a8c6", "#c4709e", "#944070"], edge=None, edge_width=0)

    # Chunky tilted dizzy crescent moon
    mc = (242.0, 232.0)
    m_out = ip.ellipse_mask((SIZE, SIZE), (mc[0] - 150, mc[1] - 150, mc[0] + 150, mc[1] + 150))
    m_cut = ip.ellipse_mask((SIZE, SIZE), (mc[0] - 58, mc[1] - 196, mc[0] + 206, mc[1] + 68))
    moon_mask = _subtract_mask(m_out, m_cut)

    k = 17
    dil = cv2.dilate(np.asarray(moon_mask), cv2.getStructuringElement(cv2.MORPH_ELLIPSE, (k, k)))
    ink_layer = Image.new("RGBA", (SIZE, SIZE), ip.rgba(ip.INK))
    ink_layer.putalpha(Image.fromarray(dil))
    c.alpha_composite(ink_layer)

    ip.fill_mask_radial(
        c, moon_mask,
        ["#ffe4ee", "#f28aa8", "#a83878", "#54193f", "#2c0f2b"],
        center=(mc[0] - 18, mc[1] + 26), radius=210,
    )
    inner_lip = ip.bezier_points((194, 96), (170, 224), (274, 304), (376, 286), steps=28)
    ip.draw_stroke(c, inner_lip, "#ffe0ed", 6.5, opacity=0.90)

    # Sleepy closed-eye lash curve etched on crescent cheek
    lash = ip.bezier_points((134, 240), (156, 266), (186, 256), steps=16)
    ip.draw_stroke(c, lash, ip.INK_DEEP, 7.5)
    ip.draw_stroke(c, [(146, 256), (138, 268)], ip.INK_DEEP, 4.8)
    ip.draw_stroke(c, [(164, 260), (162, 274)], ip.INK_DEEP, 4.8)

    # Front halves matching exact width at both 0° & 180° joins so ribbon flows seamlessly!
    orbit_arc(-4, 184, 178, 52, -22, -4, [20, 24, 24, 20], ["#f79ab6", "#ffdee9", ip.CRIMSON, "#6b1c40"])
    orbit_arc(-4, 184, 146, 40, 18, 48, [16, 19, 19, 16], ["#f0c2ff", "#d46ef0", "#7c236e"])

    # Clean highlight stroke tracing over the right join to dissolve any seam hint
    join_pts = [_rot((CX + math.cos(a) * 178, CY - 4 + math.sin(a) * 52), (CX, CY - 4), -22) for a in np.deg2rad(np.linspace(-18, 18, 16))]
    ip.draw_stroke(c, join_pts, "#ffdae6", 6.0, opacity=0.85)

    # Crisp tilted dizzy 4-point stars (right star tucked slightly above outer join cleanly)
    for sc, rx, ry, col, tilt in (
        ((308, 166), 44, 52, "#ffe2a3", 16),
        ((398, 198), 23, 29, "#ff91b0", -18),
        ((120, 142), 26, 32, "#f0b8ff", -22),
    ):
        _draw_crisp_glint(c, sc, rx, ry, col, points=4, rotation_deg=tilt, edge=ip.INK, edge_width=5.5)
        _draw_crisp_glint(c, sc, rx * 0.44, ry * 0.44, "#ffffff", points=4, rotation_deg=tilt, edge=None, edge_width=0)

    return _finish_power(c, is_buff=False, seed=110, rim_color=ip.CRIMSON_HI)


# ---------------------------------------------------------------------------
# Build & export pipeline
# ---------------------------------------------------------------------------

BUILDERS = [
    ("advantage_power", draw_advantage_power),
    ("ac_power", draw_ac_power),
    ("atk_power", draw_atk_power),
    ("save_power", draw_save_power),
    ("dc_power", draw_dc_power),
    ("focus_power", draw_focus_power),
    ("summoned_ally_power", draw_summoned_ally_power),
    ("smell_damage_power", draw_smell_damage_power),
    ("smell_target_power", draw_smell_target_power),
    ("dazed_power", draw_dazed_power),
]


def main() -> None:
    exported_paths: list[Path] = []
    labels: list[str] = []
    for key, fn in BUILDERS:
        master = fn()
        out = ip.export_power(master, key, size=128, fill_ratio=0.89)
        exported_paths.append(out)
        labels.append(key)
        print(f"[powers-a] exported {out}")

    sheet = ip.make_contact_sheet(
        exported_paths,
        ARTIFACT_SHEET,
        labels=labels,
        bg_colors=("#1c1626", "#ebe2d2"),
        sizes=(128, 48, 32),
        cols=5,
        title="Lily Powers Batch A (10 icons: 8 Buff / 2 Debuff) — 128px / 48px / 32px",
    )
    print(f"[powers-a] contact sheet -> {sheet}")

    zoom = ip.make_contact_sheet(
        exported_paths,
        ZOOM_CACHE_SHEET,
        labels=labels,
        bg_colors=("#1c1626", "#ebe2d2"),
        sizes=(224,),
        cols=5,
        title="Lily Powers Batch A — Zoomed Inspection",
    )
    print(f"[powers-a] zoom sheet -> {zoom}")


if __name__ == "__main__":
    main()
