"""Paint Lily's 23 power icons from src/Powers/LilyNewPowers.cs (batch powers-b).

Pure procedural painting via Pillow + NumPy + OpenCV using the shared toolkit
tools/visuals/icons/icon_painter.py. Every power is painted on a 512x512 master
canvas, finished with rim lighting, subtle grain, and a crisp Buff/Debuff badge
rim, then exported to lily/images/powers/{asset_key}.png (128x128 RGBA).
"""
from __future__ import annotations

import json
import math
import sys
from pathlib import Path
from typing import Callable, Sequence

import numpy as np
from PIL import Image

SCRIPT_DIR = Path(__file__).resolve().parent
if str(SCRIPT_DIR) not in sys.path:
    sys.path.insert(0, str(SCRIPT_DIR))

import icon_painter as ip  # noqa: E402

MANIFEST_PATH = ip.CACHE_DIR / "manifest.json"
DEFAULT_SHEET_PATH = Path(
    r"C:\Users\qhd\.gemini\antigravity\brain\ecb6f750-9156-451f-a542-63b122355c95\powers_b_sheet.png"
)
S = 512
CX, CY = 256.0, 256.0


# --- Small geometry & painterly helpers ---

def rot_pts(
    pts: Sequence[Sequence[float]],
    deg: float,
    pivot: Sequence[float] = (CX, CY),
) -> list[tuple[float, float]]:
    a = math.radians(deg)
    ca, sa = math.cos(a), math.sin(a)
    px, py = float(pivot[0]), float(pivot[1])
    return [
        (px + (float(x) - px) * ca - (float(y) - py) * sa,
         py + (float(x) - px) * sa + (float(y) - py) * ca)
        for x, y in pts
    ]


def star_pts(
    center: Sequence[float],
    rx: float,
    ry: float | None = None,
    points: int = 4,
    inner: float = 0.28,
    deg: float = -90.0,
) -> list[tuple[float, float]]:
    ry = rx if ry is None else ry
    cx, cy = float(center[0]), float(center[1])
    rot = math.radians(deg)
    out = []
    for i in range(points * 2):
        a = rot + i * math.pi / points
        sc = 1.0 if i % 2 == 0 else inner
        out.append((cx + math.cos(a) * rx * sc, cy + math.sin(a) * ry * sc))
    return out


def regular_poly(
    center: Sequence[float],
    radius: float,
    sides: int,
    deg: float = -90.0,
) -> list[tuple[float, float]]:
    cx, cy = float(center[0]), float(center[1])
    rot = math.radians(deg)
    return [
        (cx + math.cos(rot + 2 * math.pi * i / sides) * radius,
         cy + math.sin(rot + 2 * math.pi * i / sides) * radius)
        for i in range(sides)
    ]


def shield_pts(
    center: Sequence[float],
    w: float,
    h: float,
    top_dip: float = 0.06,
    shoulder_y: float = 0.42,
) -> list[tuple[float, float]]:
    """Classic beveled heater/kite shield contour."""
    cx, cy = float(center[0]), float(center[1])
    hw, hh = w * 0.5, h * 0.5
    top = cy - hh
    bot = cy + hh
    sh = top + h * shoulder_y
    pts = [
        (cx, top + h * top_dip),
        (cx + hw * 0.48, top - h * 0.01),
        (cx + hw, top + h * 0.08),
    ]
    pts += ip.bezier_points(
        (cx + hw, top + h * 0.08),
        (cx + hw * 1.02, sh),
        (cx + hw * 0.62, bot - h * 0.22),
        (cx, bot),
        steps=20,
    )[1:]
    pts += ip.bezier_points(
        (cx, bot),
        (cx - hw * 0.62, bot - h * 0.22),
        (cx - hw * 1.02, sh),
        (cx - hw, top + h * 0.08),
        steps=20,
    )[1:]
    pts.append((cx - hw * 0.48, top - h * 0.01))
    return pts


def draw_beveled_shield(
    canvas: Image.Image,
    center: Sequence[float],
    w: float,
    h: float,
    outer_pal: Sequence[str],
    inner_pal: Sequence[str],
    rim_width: float = 0.14,
    edge_width: float = 8.0,
    top_dip: float = 0.06,
) -> list[tuple[float, float]]:
    cx, cy = float(center[0]), float(center[1])
    outer = shield_pts(center, w, h, top_dip=top_dip)
    ip.draw_polygon(
        canvas, outer, outer_pal,
        start=(cx - w * 0.5, cy - h * 0.5),
        end=(cx + w * 0.5, cy + h * 0.5),
        edge=ip.INK, width=edge_width,
    )
    inner = shield_pts((cx, cy + h * 0.01), w * (1 - rim_width * 1.8), h * (1 - rim_width * 1.55), top_dip=top_dip)
    ip.draw_polygon(
        canvas, inner, inner_pal,
        radial_center=(cx - w * 0.16, cy - h * 0.20),
        radial_radius=max(w, h) * 0.72,
        edge=ip.INK, width=max(3.0, edge_width * 0.55),
    )
    ridge = shield_pts((cx, cy + h * 0.01), w * (1 - rim_width * 2.05), h * (1 - rim_width * 1.75), top_dip=top_dip)
    top_left = [p for p in ridge if p[0] <= cx + 6 and p[1] <= cy + h * 0.08]
    if len(top_left) > 3:
        ip.draw_stroke(canvas, top_left, ip.GOLD_HI, 3.2, opacity=0.78)
    return inner


def draw_lily_blossom(
    canvas: Image.Image,
    center: Sequence[float],
    radius: float,
    petal_pal: Sequence[str] = (ip.GOLD_LIGHT, ip.IVORY_HI, ip.IVORY, ip.LILY_BLUSH),
    vein_color: str = ip.GOLD_MID,
    rotation_deg: float = -90.0,
    petals: int = 6,
    core_pal: Sequence[str] = (ip.GOLD_HI, ip.GOLD, ip.GOLD_DARK),
    edge_width: float = 5.0,
    petal_width_ratio: float = 0.48,
) -> None:
    cx, cy = float(center[0]), float(center[1])
    for pass_idx in (0, 1):
        for i in range(petals):
            if i % 2 != pass_idx:
                continue
            ang = math.radians(rotation_deg + i * (360.0 / petals))
            len_sc = 1.0 if pass_idx == 1 else 0.90
            bx = cx + math.cos(ang) * radius * 0.09
            by = cy + math.sin(ang) * radius * 0.09
            tx = cx + math.cos(ang) * radius * len_sc
            ty = cy + math.sin(ang) * radius * len_sc
            ip.draw_petal(
                canvas, (bx, by), (tx, ty),
                width=radius * (petal_width_ratio if pass_idx == 1 else petal_width_ratio * 0.88),
                curve=0.05 if i % 2 == 0 else -0.05,
                colors=petal_pal,
                vein_color=vein_color,
                edge=ip.INK,
                edge_width=edge_width,
            )
    for i in range(6):
        ang = math.radians(rotation_deg + 30 + i * 60)
        sx = cx + math.cos(ang) * radius * 0.27
        sy = cy + math.sin(ang) * radius * 0.27
        ip.draw_stroke(canvas, [(cx, cy), (sx, sy)], ip.GOLD_DARK, 3.2)
        ip.draw_ellipse(canvas, (sx - 5.5, sy - 5.5, sx + 5.5, sy + 5.5), [ip.GOLD_HI, ip.GOLD_MID], edge=ip.INK, width=2.0)
    r_core = radius * 0.16
    ip.draw_ellipse(
        canvas, (cx - r_core, cy - r_core, cx + r_core, cy + r_core),
        core_pal, radial_center=(cx - r_core * 0.3, cy - r_core * 0.3), radial_radius=r_core * 1.4,
        edge=ip.INK, width=3.0,
    )


def draw_wing(
    canvas: Image.Image,
    root: Sequence[float],
    span: float,
    side: int = 1,
    angle_deg: float = -12.0,
    colors: Sequence[str] = (ip.IVORY_HI, ip.IVORY, ip.SILVER_LIGHT, ip.MAUVE),
    edge_width: float = 5.0,
    feathers: int = 4,
) -> None:
    rx, ry = float(root[0]), float(root[1])
    for f in range(feathers - 1, -1, -1):
        frac = f / max(1, feathers - 1)
        flen = span * (1.0 - 0.22 * frac)
        drop = (frac - 0.16) * span * 0.52
        tip = (rx + side * flen * math.cos(math.radians(angle_deg + frac * 14)),
               ry + flen * math.sin(math.radians(angle_deg + frac * 14)) + drop)
        ip.draw_petal(
            canvas,
            (rx + side * 6, ry + frac * span * 0.15),
            tip,
            width=span * (0.29 - 0.04 * frac),
            curve=side * (-0.18 + 0.06 * frac),
            colors=colors,
            vein_color=ip.GOLD_LIGHT if f == 0 else ip.SILVER_MID,
            edge=ip.INK,
            edge_width=edge_width,
        )


def draw_blade(
    canvas: Image.Image,
    base: Sequence[float],
    tip: Sequence[float],
    width: float,
    blade_pal: Sequence[str] = (ip.SILVER_HI, ip.ICE_BLUE, ip.SILVER_MID, ip.SILVER_DARK),
    guard_pal: Sequence[str] = ip.GOLD_RAMP,
    grip_pal: Sequence[str] = (ip.PLUM, ip.VIOLET, ip.INK),
    with_hilt: bool = True,
    edge_width: float = 6.0,
) -> None:
    b = np.asarray(base, dtype=np.float32)
    t = np.asarray(tip, dtype=np.float32)
    ax = t - b
    length = max(1e-4, float(np.linalg.norm(ax)))
    u = ax / length
    v = np.array([-u[1], u[0]], dtype=np.float32)
    hw = width * 0.5
    b_start = b + u * (length * (0.22 if with_hilt else 0.0))
    shoulder = t - u * (length * 0.20)
    poly_left = [b_start, b_start + v * hw, shoulder + v * hw * 0.72, t]
    poly_right = [b_start, t, shoulder - v * hw * 0.72, b_start - v * hw]
    ip.draw_polygon(
        canvas,
        [b_start + v * hw, shoulder + v * hw * 0.72, t, shoulder - v * hw * 0.72, b_start - v * hw],
        blade_pal, start=b_start, end=t, edge=ip.INK, width=edge_width,
    )
    ip.draw_polygon(canvas, poly_left, [blade_pal[0], blade_pal[1]], start=b_start, end=t, opacity=0.72)
    ip.draw_polygon(canvas, poly_right, [blade_pal[-1], blade_pal[-2]], start=b_start, end=t, opacity=0.52)
    ip.draw_stroke(canvas, [b_start + u * 8, t - u * 10], ip.GOLD_HI, max(2.2, width * 0.13), opacity=0.86)
    if with_hilt:
        g_l = b_start + v * width * 1.48 - u * 4
        g_r = b_start - v * width * 1.48 - u * 4
        guard = [g_l + u * 11, g_l - u * 11, b_start - u * 16, g_r - u * 11, g_r + u * 11, b_start + u * 8]
        ip.draw_polygon(canvas, guard, guard_pal, start=g_l, end=g_r, edge=ip.INK, width=max(3.5, edge_width * 0.78))
        grip_end = b + u * 10
        ip.draw_ribbon(canvas, [grip_end, b_start - u * 8], [width * 0.56, width * 0.44], grip_pal, edge=ip.INK, edge_width=max(3.0, edge_width * 0.7))
        ip.draw_ellipse(
            canvas, (b[0] - width * 0.48, b[1] - width * 0.48, b[0] + width * 0.48, b[1] + width * 0.48),
            guard_pal, radial_center=(b[0] - 4, b[1] - 4), radial_radius=width * 0.65, edge=ip.INK, width=max(3.0, edge_width * 0.65),
        )


def draw_d4_gem(
    canvas: Image.Image,
    center: Sequence[float],
    radius: float,
    pal: Sequence[str] = (ip.GOLD_HI, ip.IVORY_HI, ip.LAVENDER, ip.VIOLET),
    frame_pal: Sequence[str] = ip.GOLD_RAMP,
    label: str = "4",
    deg: float = -90.0,
) -> None:
    tri = regular_poly(center, radius, 3, deg=deg)
    cx, cy = float(center[0]), float(center[1])
    mid = (cx, cy + radius * 0.14)
    ip.draw_polygon(canvas, tri, pal[-1], edge=ip.INK, width=8)
    ip.draw_polygon(canvas, [tri[0], tri[1], mid], [pal[1], pal[2], pal[3]], start=tri[0], end=tri[1], edge=frame_pal[2], width=4)
    ip.draw_polygon(canvas, [tri[2], tri[0], mid], [pal[0], pal[1], pal[2]], start=tri[0], end=tri[2], edge=frame_pal[1], width=4)
    ip.draw_polygon(canvas, [tri[1], tri[2], mid], [pal[2], pal[3], ip.PLUM], start=mid, end=tri[1], edge=frame_pal[3], width=4)
    if label:
        ip.draw_text_engraved(
            canvas, label, (cx, cy + radius * 0.10), int(radius * 0.88),
            colors=[ip.GOLD_HI, ip.GOLD_LIGHT, ip.GOLD, ip.GOLD_MID],
            bevel_depth=3, stroke_width=3, shadow_color=ip.INK_DEEP,
        )


def finish(
    canvas: Image.Image,
    is_buff: bool,
    seed: int,
    glow_color: str | None = None,
    glow_center: Sequence[float] = (CX, CY),
    glow_radius: float = 195.0,
    glow_intensity: float = 0.45,
    rim_color: str = "#fff2cb",
    rim_strength: float = 0.36,
) -> Image.Image:
    # Keep silhouette edges razor-clean before badge rim so parchment tiles stay smudge-free
    # (no wide soft behind-silhouette fog halo that inflates low-alpha fringe pixels).
    ip.add_rim_light(canvas, light_dir=(-0.62, -0.78), color=rim_color, strength=rim_strength, sigma=2.8)
    ip.add_grain(canvas, sigma=2.1, seed=seed)
    arr = np.asarray(canvas).copy()
    # Cleanly remove wide stray glow tails (e.g. lantern/headlamp blooms spilling past silhouette)
    a = arr[..., 3].astype(np.float32)
    clean_a = np.where(a < 95.0, 0.0, np.clip((a - 95.0) * (255.0 / 160.0), 0.0, 255.0))
    arr[..., 3] = clean_a.astype(np.uint8)
    arr[arr[..., 3] == 0] = 0
    canvas.paste(Image.fromarray(arr, "RGBA"), (0, 0))
    ip.add_power_badge_rim(canvas, is_buff=is_buff, ink_width=10, rim_width=6, glow_sigma=2.0)
    return canvas


def soft_puff(canvas: Image.Image, center: Sequence[float], rx: float, ry: float, colors: Sequence[str], opacity: float = 0.78) -> None:
    m = ip.ellipse_mask(canvas.size, (center[0] - rx, center[1] - ry, center[0] + rx, center[1] + ry))
    ip.fill_mask_radial(canvas, m, colors, center, max(rx, ry), aspect=(rx / max(ry, 1), 1.0), opacity=opacity)


def add_disc_backdrop(
    canvas: Image.Image,
    radius: float = 186.0,
    inner_pal: Sequence[str] = ("#463360", "#2c1e42", "#1a1128"),
    bevel_pal: Sequence[str] = ip.GOLD_RAMP,
    ring_w: float = 14.0,
    center: Sequence[float] = (CX, CY),
) -> None:
    cx, cy = float(center[0]), float(center[1])
    ip.draw_ellipse(
        canvas, (cx - radius, cy - radius, cx + radius, cy + radius),
        inner_pal, radial_center=(cx - radius * 0.22, cy - radius * 0.25),
        radial_radius=radius * 1.25, edge=ip.INK, width=7,
    )
    ip.draw_arc_band(
        canvas, (cx, cy), radius - ring_w, radius, 0, 360, bevel_pal,
        edge=ip.INK, edge_width=4,
        grad_start=(cx - radius, cy - radius), grad_end=(cx + radius, cy + radius),
    )
    ip.draw_arc_band(
        canvas, (cx, cy), radius - ring_w * 0.65, radius - ring_w * 0.35, 195, 290,
        ["#ffffff", ip.GOLD_HI], edge=None, edge_width=0,
    )


# --- 23 Power Painters ---

def paint_dream_perfume_power() -> Image.Image:
    """绮梦香息 / Dream Perfume (Buff): Lavender atomizer puffing a rising starlit gold-tipped crown arc."""
    c = ip.new_power_canvas(S)
    # Fluffy layered lavender-gold perfume mist arc
    mist = ip.bezier_points((184, 214), (206, 128), (308, 108), (384, 174), steps=40)
    ip.draw_ribbon(c, mist, [18, 48, 58, 28], ["#f6efff", ip.LAVENDER, ip.MAUVE, ip.GOLD_LIGHT], edge=ip.INK, edge_width=5)
    for px, py, r in ((216, 156, 30), (272, 126, 38), (332, 138, 30), (374, 172, 22)):
        soft_puff(c, (px, py), r, r * 0.9, [ip.GOLD_HI, ip.LAVENDER, (164, 150, 206, 0)], opacity=0.82)
    # Delicate tapering gold tiara crown rising above mist with pearl apexes
    crown = [
        (220, 152), (228, 102), (254, 130), (278, 76), (302, 130), (334, 100), (344, 152),
        (314, 146), (278, 150), (244, 146),
    ]
    ip.draw_polygon(c, crown, ip.GOLD_RAMP, start=(220, 76), end=(344, 152), edge=ip.INK, width=6)
    for bx, by, r in ((228, 98, 9), (278, 72, 11), (334, 96, 9)):
        ip.draw_ellipse(c, (bx - r, by - r, bx + r, by + r), [ip.IVORY_HI, ip.GOLD_HI, ip.GOLD_MID], edge=ip.INK, width=3.5)

    # Braided gold hose & pleated plum-rose squeeze bulb
    hose = ip.bezier_points((244, 232), (326, 224), (372, 266), (348, 326), steps=28)
    ip.draw_ribbon(c, hose, [14, 12, 12, 16], ip.GOLD_RAMP, edge=ip.INK, edge_width=5)
    ip.draw_ellipse(c, (318, 298, 412, 396), ["#f7a8c2", ip.ROSE, "#8a3a60", ip.PLUM], radial_center=(348, 328), radial_radius=66, edge=ip.INK, width=7)
    ip.draw_stroke(c, [(330, 320), (402, 340)], ip.GOLD_LIGHT, 3.0, opacity=0.55)
    ip.draw_stroke(c, [(322, 344), (408, 366)], ip.GOLD_LIGHT, 3.0, opacity=0.50)
    ip.draw_stroke(c, [(330, 370), (398, 386)], ip.GOLD_DARK, 2.5, opacity=0.45)
    ip.draw_arc_band(c, (365, 347), 32, 40, 198, 252, ["#ffeef4", "#ffffff"], edge=None, edge_width=0)

    # Faceted lavender glass atomizer bottle
    bottle_body = [(118, 286), (178, 248), (242, 286), (258, 362), (222, 424), (138, 424), (102, 362)]
    ip.draw_polygon(c, bottle_body, [ip.LAVENDER, ip.MAUVE, ip.VIOLET, ip.PLUM, ip.ABYSS],
                    start=(120, 260), end=(245, 424), edge=ip.INK, width=8)
    ip.draw_polygon(c, [(134, 294), (178, 266), (222, 294), (234, 358), (206, 404), (154, 404), (126, 358)],
                    ["#f6efff", ip.LAVENDER, ip.VIOLET, "#563a7c"], start=(130, 280), end=(230, 410), opacity=0.88)
    ip.draw_polygon(c, [(134, 294), (178, 266), (178, 404), (126, 358)], ["#ffffff", ip.LAVENDER], start=(126, 270), end=(178, 390), opacity=0.30)
    ip.draw_metallic_bevel(c, [(138, 424), (222, 424), (234, 402), (126, 402)], inner_ratio=0.18, edge_width=4)
    ip.draw_rounded_rect(c, (150, 224, 210, 262), 10, ip.GOLD_RAMP, start=(150, 224), end=(210, 262), edge=ip.INK, width=6)
    ip.draw_rounded_rect(c, (162, 194, 198, 230), 8, ip.GOLD_RAMP, start=(162, 194), end=(198, 230), edge=ip.INK, width=5)
    ip.draw_polygon(c, [(172, 198), (186, 174), (218, 190), (204, 210)], ip.SILVER_RAMP, edge=ip.INK, width=4)
    ip.draw_ribbon(c, [(138, 300), (132, 358), (148, 394)], [8, 11, 5], ["#ffffff", ip.LAVENDER], edge=None, edge_width=0)
    ip.draw_glint(c, (278, 72), 16, 22)
    ip.draw_glint(c, (396, 156), 14, 18, color=ip.GOLD_LIGHT)
    ip.draw_glint(c, (152, 326), 12, 15)
    return finish(c, is_buff=True, seed=101, glow_color=ip.MAUVE, glow_center=(256, 232), glow_radius=200)


def paint_blade_ward_power() -> Image.Image:
    """剑刃防护 / Blade Ward (Buff): Crossed ghostly silver-blue shields deflecting a shattered sword."""
    c = ip.new_power_canvas(S)
    # Clean twin crossed silver-blue beveled shields (no cluttered outer octagon)
    for deg, side, pal in (
        (-19, -1, [ip.ICE_BLUE, ip.DAWN_BLUE, ip.SAPPHIRE, "#21325a"]),
        (19, 1, [ip.SILVER_HI, ip.SILVER_LIGHT, ip.SILVER_MID, ip.SILVER_DARK]),
    ):
        sh = ip.new_power_canvas(S)
        draw_beveled_shield(sh, (CX + side * 44, CY + 26), 198, 266, ip.GOLD_RAMP, pal, rim_width=0.14, edge_width=8)
        sh = sh.rotate(-deg, center=(CX + side * 44, CY + 26), resample=Image.Resampling.BICUBIC)
        c.alpha_composite(sh)

    # Crisp uniting central gold chevron diamond guard
    dia = [(CX, 166), (318, 266), (CX, 376), (194, 266)]
    ip.draw_polygon(c, dia, ip.GOLD_RAMP, start=(194, 166), end=(318, 376), edge=ip.INK, width=7)
    ip.draw_polygon(c, [(CX, 192), (294, 266), (CX, 348), (218, 266)], [ip.ICE_BLUE, ip.DAWN_BLUE, ip.SAPPHIRE],
                    radial_center=(242, 240), radial_radius=100, edge=ip.INK, width=4)

    # Unmistakable sword (with ornate crossguard hilt!) deflecting off the top-right shield face
    draw_blade(
        c, (426, 86), (274, 232), width=28,
        blade_pal=[ip.SILVER_HI, ip.ICE_BLUE, ip.SILVER_MID, ip.SILVER_DARK],
        guard_pal=ip.GOLD_RAMP, grip_pal=[ip.PLUM, ip.CRIMSON, ip.INK],
        with_hilt=True, edge_width=6,
    )
    # Bright deflection spark & crisp flying steel shards
    for pts in (
        [(266, 212), (222, 174), (258, 168)],
        [(246, 250), (200, 234), (228, 216)],
        [(292, 194), (316, 146), (336, 166)],
    ):
        ip.draw_polygon(c, pts, [ip.GOLD_HI, ip.SILVER_HI, ip.SILVER], edge=ip.INK, width=4)
    ip.draw_glint(c, (268, 232), 48, 52, color=ip.GOLD_HI)
    ip.draw_glint(c, (170, 200), 18, 22, color=ip.ICE_BLUE)
    return finish(c, is_buff=True, seed=102, glow_color=ip.DAWN_BLUE, glow_radius=205)


def paint_bless_power() -> Image.Image:
    """莉莉的庇佑 / Lily's Blessing (Buff): Golden-ivory blooming lily halo crowned by pearl d4 shimmer."""
    c = ip.new_power_canvas(S)
    cy_lily = 294.0
    # Warm golden sunburst halo centered behind lily
    for i in range(12):
        ang = math.radians(i * 30)
        r1 = 158 if i % 2 == 0 else 132
        p0 = (CX + math.cos(ang) * 98, cy_lily + math.sin(ang) * 98)
        p1 = (CX + math.cos(ang) * r1, cy_lily + math.sin(ang) * r1)
        p_l = (CX + math.cos(ang - 0.11) * 98, cy_lily + math.sin(ang - 0.11) * 98)
        p_r = (CX + math.cos(ang + 0.11) * 98, cy_lily + math.sin(ang + 0.11) * 98)
        ip.draw_polygon(c, [p_l, p1, p_r], [ip.GOLD_HI, ip.GOLD, ip.GOLD_DARK], start=p0, end=p1, edge=ip.INK, width=3, opacity=0.92)
    ip.draw_arc_band(c, (CX, cy_lily), 108, 126, 0, 360, ip.GOLD_RAMP, edge=ip.INK, edge_width=5, grad_start=(126, 170), grad_end=(386, 420))

    # Fuller sculpted blooming ivory-gold lily
    draw_lily_blossom(
        c, (CX, cy_lily), radius=118,
        petal_pal=[ip.GOLD_HI, ip.IVORY_HI, ip.IVORY, ip.LILY_BLUSH],
        vein_color=ip.GOLD_MID, rotation_deg=-90, petals=6,
        core_pal=[ip.GOLD_HI, ip.GOLD, ip.AMBER], edge_width=5.5,
        petal_width_ratio=0.52,
    )
    # Crisp, distinct floating pearl-and-lavender d4 die crowning the blossom
    ip.add_glow_circle(c, (CX, 128), 86, ip.GOLD_LIGHT, intensity=0.68, behind=False)
    draw_d4_gem(c, (CX, 128), radius=76, pal=[ip.GOLD_HI, ip.LAVENDER, ip.MAUVE, ip.VIOLET], label="4")
    ip.draw_glint(c, (162, 118), 18, 24)
    ip.draw_glint(c, (350, 126), 16, 22, color=ip.GOLD_LIGHT)
    ip.draw_glint(c, (CX, 56), 12, 18)
    return finish(c, is_buff=True, seed=103, glow_color=ip.GOLD, glow_center=(CX, 246), glow_radius=205, glow_intensity=0.52)


def paint_living_the_unlived_power() -> Image.Image:
    """梦愈净瑕 / Mend and Cleanse (Buff): Emerald-ivory droplet cradling white lily bud & flared gold cross-pattee."""
    c = ip.new_power_canvas(S)
    # Graceful flared botanical/cross-pattee arms (luxury jewelry silhouette, not chunky plus-sign)
    for deg in (0, 90, 180, 270):
        arm = rot_pts([
            (CX - 22, CY + 6), (CX + 22, CY + 6),
            (CX + 50, CY - 150), (CX, CY - 170), (CX - 50, CY - 150),
        ], deg, (CX, CY + 6))
        ip.draw_polygon(c, arm, ip.GOLD_RAMP, start=arm[0], end=arm[3], edge=ip.INK, width=7)
        inner_arm = rot_pts([
            (CX - 10, CY - 14), (CX + 10, CY - 14),
            (CX + 28, CY - 134), (CX, CY - 148), (CX - 28, CY - 134),
        ], deg, (CX, CY + 6))
        ip.draw_polygon(c, inner_arm, ["#fffdf2", ip.GOLD_HI, ip.GOLD_LIGHT], start=inner_arm[0], end=inner_arm[3], opacity=0.72)

    # Luminous emerald-ivory faceted healing teardrop
    drop = ip.bezier_points((CX, 98), (358, 214), (378, 304), (CX, 408), steps=28)
    drop += ip.bezier_points((CX, 408), (134, 304), (154, 214), (CX, 98), steps=28)[1:]
    ip.draw_polygon(c, drop, [ip.GOLD_HI, "#d6ffeb", ip.CEDAR_LIGHT, ip.EMERALD, "#235c47"],
                    radial_center=(222, 240), radial_radius=200, edge=ip.INK, width=9)
    inner_drop = ip.bezier_points((CX, 128), (334, 224), (350, 298), (CX, 384), steps=24)
    inner_drop += ip.bezier_points((CX, 384), (162, 298), (178, 224), (CX, 128), steps=24)[1:]
    ip.draw_polygon(c, inner_drop, ["#f6fff9", "#bcecd5", ip.CEDAR_SAGE, "#276b51"],
                    radial_center=(228, 248), radial_radius=170, edge=ip.GOLD_LIGHT, width=4)
    ip.draw_arc_band(c, (242, 286), 54, 72, 165, 228, ["#ffffff", "#e0fff2"], edge=None, edge_width=0)

    # Pristine white lily bud cradled inside
    stem = ip.bezier_points((CX, 358), (CX - 10, 326), (CX, 284), steps=14)
    ip.draw_ribbon(c, stem, [11, 9, 7], [ip.CEDAR_SAGE, "#2f6b53"], edge=ip.INK, edge_width=3)
    ip.draw_petal(c, (CX, 318), (210, 228), width=44, curve=-0.24, colors=[ip.IVORY_HI, ip.IVORY, ip.LILY_BLUSH], vein_color=ip.CEDAR_SAGE, edge=ip.INK, edge_width=4.5)
    ip.draw_petal(c, (CX, 318), (302, 228), width=44, curve=0.24, colors=[ip.IVORY_HI, ip.IVORY, ip.LILY_BLUSH], vein_color=ip.CEDAR_SAGE, edge=ip.INK, edge_width=4.5)
    ip.draw_petal(c, (CX, 320), (CX, 194), width=54, curve=0.0, colors=[ip.GOLD_HI, ip.IVORY_HI, ip.IVORY, "#e8d2db"], vein_color=ip.GOLD_MID, edge=ip.INK, edge_width=5)
    ip.draw_glint(c, (CX, 118), 20, 24)
    ip.draw_glint(c, (176, 198), 16, 20, color="#e6fff4")
    ip.draw_glint(c, (340, 204), 16, 20, color=ip.GOLD_LIGHT)
    return finish(c, is_buff=True, seed=104, glow_color=ip.EMERALD, glow_radius=198)


def paint_strong_will_power() -> Image.Image:
    """坚韧意志 / Strong Will (Buff): Faceted royal-sapphire heart-gem flanked by upright twin laurel spears."""
    c = ip.new_power_canvas(S)
    # Curved golden laurel ribbon cradle uniting the spears gracefully
    rib = ip.bezier_points((128, 366), (CX, 412), (384, 366), steps=28)
    ip.draw_ribbon(c, rib, [24, 32, 24], ip.GOLD_RAMP, edge=ip.INK, edge_width=6)

    for side in (-1, 1):
        bx = CX + side * 130
        draw_blade(c, (bx, 398), (bx, 90), width=26, blade_pal=ip.GOLD_RAMP, with_hilt=False, edge_width=5)
        for j in range(4):
            ly = 330 - j * 48
            ip.draw_petal(c, (bx, ly), (bx + side * 44, ly - 34), width=25, curve=side * 0.14,
                          colors=[ip.GOLD_HI, ip.GOLD, ip.GOLD_DARK], vein_color=ip.GOLD_HI, edge=ip.INK, edge_width=4)

    # Larger faceted sapphire-and-gold heart-gem
    heart_outer = ip.bezier_points((CX, 186), (314, 108), (412, 184), (CX, 386), steps=30)
    heart_outer += ip.bezier_points((CX, 386), (100, 184), (198, 108), (CX, 186), steps=30)[1:]
    ip.draw_polygon(c, heart_outer, ip.GOLD_RAMP, start=(126, 128), end=(386, 386), edge=ip.INK, width=9)

    heart_in = ip.bezier_points((CX, 206), (304, 140), (378, 202), (CX, 352), steps=28)
    heart_in += ip.bezier_points((CX, 352), (134, 202), (208, 140), (CX, 206), steps=28)[1:]
    ip.draw_polygon(c, heart_in, [ip.ICE_BLUE, ip.DAWN_BLUE, ip.SAPPHIRE, "#1c2c57"],
                    radial_center=(224, 224), radial_radius=154, edge=ip.INK, width=6)
    core = (CX, 248)
    for p, q, col in (
        ((CX, 206), (186, 174), ["#e8f6ff", ip.DAWN_BLUE]),
        ((186, 174), (160, 240), ["#ffffff", ip.DAWN_BLUE]),
        ((160, 240), (CX, 352), [ip.SAPPHIRE, "#1b284d"]),
        ((CX, 206), (326, 174), [ip.DAWN_BLUE, ip.SAPPHIRE]),
        ((326, 174), (352, 240), [ip.ICE_BLUE, ip.SAPPHIRE]),
        ((352, 240), (CX, 352), [ip.SAPPHIRE, "#141d3c"]),
    ):
        ip.draw_polygon(c, [core, p, q], col, start=p, end=q, edge="#86b7ea", width=2.2, opacity=0.76)
    ip.draw_polygon(c, [(CX, 204), (298, 246), (CX, 298), (214, 246)], [ip.GOLD_HI, ip.ICE_BLUE, ip.DAWN_BLUE],
                    start=(214, 204), end=(298, 298), edge=ip.GOLD_LIGHT, width=3.5)
    ip.draw_glint(c, (200, 198), 24, 28, color="#ffffff")
    ip.draw_glint(c, (CX, 92), 16, 22, color=ip.GOLD_LIGHT)
    return finish(c, is_buff=True, seed=105, glow_color=ip.DAWN_BLUE, glow_radius=205)


def paint_braver_this_time_power() -> Image.Image:
    """初遇 / First Meet (Buff): Layered blush-rose & champagne sparkles beside wax-sealed letter."""
    c = ip.new_power_canvas(S)
    # Flowing notched satin ribbon fluttering beneath the envelope
    rib_l = ip.bezier_points((248, 304), (222, 368), (262, 392), (318, 384), steps=24)
    ip.draw_ribbon(c, rib_l, [18, 22, 18, 12], ip.GOLD_RAMP, edge=ip.INK, edge_width=4.5)
    # Angled ivory parchment envelope
    env = rot_pts([(148, 160), (408, 160), (408, 336), (148, 336)], -14, (278, 248))
    ip.draw_polygon(c, env, [ip.IVORY_HI, ip.IVORY, "#dfccb0", ip.IVORY_SHADE],
                    start=env[0], end=env[2], edge=ip.INK, width=8)
    flap_tip = rot_pts([(278, 266)], -14, (278, 248))[0]
    ip.draw_polygon(c, [env[0], env[1], flap_tip], [ip.GOLD_HI, ip.IVORY_HI, "#e7d5bc"], start=env[0], end=flap_tip, edge=ip.GOLD_DARK, width=4.5)
    ip.draw_stroke(c, [env[3], flap_tip, env[2]], ip.GOLD_DARK, 3.0, opacity=0.72)
    ip.draw_wax_seal(c, (292, 262), 40, wax_colors=[ip.CRIMSON_HI, ip.ROSE, ip.CRIMSON, ip.BLOOD], rim_colors=[ip.GOLD_LIGHT, ip.ROSE], lobes=10, edge_width=5)

    # Rich double-layered blush-rose blossom in front-left
    draw_lily_blossom(
        c, (170, 300), radius=102,
        petal_pal=["#fff2f6", "#f7bfd0", ip.ROSE, "#8e3a5b"],
        vein_color=ip.GOLD_LIGHT, rotation_deg=-42, petals=5,
        core_pal=[ip.GOLD_HI, ip.GOLD, ip.AMBER], edge_width=5.5,
        petal_width_ratio=0.58,
    )
    draw_lily_blossom(
        c, (170, 300), radius=54,
        petal_pal=["#ffffff", "#ffe0eb", ip.ROSE],
        vein_color=ip.GOLD_HI, rotation_deg=-6, petals=5,
        core_pal=[ip.GOLD_HI, ip.GOLD, ip.AMBER], edge_width=3.5,
        petal_width_ratio=0.60,
    )
    for gx, gy, rx, ry, col in (
        (366, 128, 24, 30, ip.GOLD_HI),
        (178, 134, 18, 24, "#ffe6ef"),
        (404, 210, 14, 18, ip.GOLD_LIGHT),
        (108, 224, 12, 16, ip.GOLD_HI),
    ):
        ip.draw_glint(c, (gx, gy), rx, ry, color=col)
    return finish(c, is_buff=True, seed=106, glow_color=ip.ROSE, glow_radius=198, glow_intensity=0.48)


def paint_death_ward_power() -> Image.Image:
    """防死病房 / Death Ward (Buff): Angel-winged gothic gold lantern shielding warm ember heart from plum wisps."""
    c = ip.new_power_canvas(S)
    # Soft curling dark plum wisps beneath lantern (no flat oval saucer!)
    for pts, w in (
        (ip.bezier_points((142, 386), (186, 424), (240, 388), (274, 412), steps=24), 22),
        (ip.bezier_points((370, 384), (326, 426), (272, 390), (236, 418), steps=24), 20),
    ):
        ip.draw_ribbon(c, pts, [4, w, w * 0.7, 4], [ip.VIOLET, ip.PLUM, ip.ABYSS], edge=ip.INK, edge_width=3.5)

    draw_wing(c, (206, 228), span=142, side=-1, angle_deg=-26, colors=[ip.GOLD_HI, ip.IVORY_HI, ip.IVORY, ip.SILVER_LIGHT], edge_width=5, feathers=4)
    draw_wing(c, (306, 228), span=142, side=1, angle_deg=-26, colors=[ip.GOLD_HI, ip.IVORY_HI, ip.IVORY, ip.SILVER_LIGHT], edge_width=5, feathers=4)

    # Tapered gothic golden ward lantern
    ip.draw_ellipse(c, (236, 94, 276, 134), ip.GOLD_RAMP, edge=ip.INK, width=6)
    ip.draw_polygon(c, [(212, 152), (CX, 114), (300, 152), (322, 178), (190, 178)], ip.GOLD_RAMP, start=(190, 114), end=(322, 178), edge=ip.INK, width=7)
    glass_body = [(194, 178), (318, 178), (306, 354), (206, 354)]
    ip.draw_polygon(c, glass_body, ["#fff5da", "#825573", "#402648", "#23142c"],
                    radial_center=(CX, 270), radial_radius=116, edge=ip.GOLD, width=8)
    ip.draw_rounded_rect(c, (190, 350, 322, 382), 10, ip.GOLD_RAMP, start=(190, 350), end=(322, 382), edge=ip.INK, width=7)
    ip.draw_polygon(c, [(224, 382), (288, 382), (CX, 412)], ip.GOLD_RAMP, edge=ip.INK, width=6)

    ip.add_glow_circle(c, (CX, 270), 86, ip.EMBER, intensity=0.72, behind=False)
    heart = ip.bezier_points((CX, 236), (290, 192), (320, 246), (CX, 326), steps=20)
    heart += ip.bezier_points((CX, 326), (192, 246), (222, 192), (CX, 236), steps=20)[1:]
    ip.draw_polygon(c, heart, [ip.GOLD_HI, ip.HONEY, ip.EMBER, ip.CRIMSON], radial_center=(246, 250), radial_radius=58, edge=ip.INK, width=4.5)
    ip.draw_stroke(c, [(196, 186), (206, 346)], ip.GOLD_HI, 6)
    ip.draw_stroke(c, [(316, 186), (306, 346)], ip.GOLD_DARK, 6)
    ip.draw_glint(c, (CX, 248), 22, 28, color=ip.GOLD_HI)
    ip.draw_glint(c, (CX, 94), 14, 18)
    return finish(c, is_buff=True, seed=107, glow_color=ip.GOLD_LIGHT, glow_radius=205, glow_intensity=0.52)


def paint_enchanted_power() -> Image.Image:
    """沉沦失神 / Enchanted (DEBUFF): High-contrast glowing crimson-rose drooping eye & thorny rose spirals."""
    c = ip.new_power_canvas(S)
    # Bright luminous sclera-to-plum backdrop glow (no dark muddy rim!)
    ip.draw_ellipse(c, (88, 128, 424, 384), ["#6e2144", "#3d122d", "#1d0919"], radial_center=(CX, 256), radial_radius=170, edge=ip.CRIMSON_HI, width=5)

    # Thorny rose spirals sweeping boldly around the eye
    for start_deg, col, w in ((12, ip.CRIMSON_HI, 11), (138, ip.CRIMSON, 10), (255, ip.ROSE, 8)):
        pts = []
        for i in range(44):
            t = i / 43.0
            a = math.radians(start_deg + t * 235)
            rr = 178 - t * 62
            pts.append((CX + math.cos(a) * rr, CY + math.sin(a) * rr * 0.90))
        ip.draw_stroke(c, pts, ip.INK, w + 6, opacity=0.92)
        ip.draw_stroke(c, pts, col, w, opacity=0.96)
        for j in (8, 18, 28):
            px, py = pts[j]
            ang = math.atan2(py - CY, px - CX)
            ip.draw_polygon(c, [(px, py), (px + math.cos(ang + 0.55) * 24, py + math.sin(ang + 0.55) * 24),
                                (px + math.cos(ang - 0.12) * 10, py + math.sin(ang - 0.12) * 10)], ip.CRIMSON_HI, edge=ip.INK, width=3.5)

    # Brighter high-contrast drooping eye
    eye_top = ip.bezier_points((100, 252), (188, 158), (324, 168), (412, 256), steps=28)
    eye_bot = ip.bezier_points((412, 256), (326, 344), (186, 346), (100, 252), steps=28)
    ip.draw_polygon(c, eye_top + eye_bot, ["#fff0f5", "#f8bfd4", "#bc5e86", "#5e2144"],
                    radial_center=(CX, 260), radial_radius=146, edge=ip.INK, width=9)
    ip.draw_ellipse(c, (186, 190, 326, 328), ["#ff9eb8", ip.CRIMSON_HI, ip.CRIMSON, "#5b1534"], radial_center=(CX, 260), radial_radius=74, edge=ip.INK, width=6)
    ip.draw_arc_band(c, (CX, 260), 38, 50, 0, 360, ["#ffd2e0", ip.BLOOD], edge=None, edge_width=0)
    ip.draw_ellipse(c, (238, 212, 274, 304), [ip.INK_DEEP, "#2c0d1f"], edge=ip.GOLD_LIGHT, width=2.5)
    # Heavy drooping upper eyelid shadow giving trance expression
    lid = eye_top + [(392, 232), (CX, 240), (120, 236)]
    ip.draw_polygon(c, lid, ["#5c1d3e", "#2b0d24"], start=(CX, 168), end=(CX, 244), edge=ip.INK, width=7, opacity=0.92)
    ip.draw_stroke(c, eye_top, "#ffaac2", 5.0, opacity=0.88)
    for x, y, l in ((140, 290, 28), (192, 320, 34), (318, 318, 34), (370, 292, 28)):
        ip.draw_stroke(c, [(x, y), (x + (x - CX) * 0.08, y + l)], ip.INK, 6.5)
    ip.draw_glint(c, (234, 246), 16, 18, color="#ffffff")
    return finish(c, is_buff=False, seed=108, glow_color=ip.CRIMSON_HI, glow_radius=198, glow_intensity=0.52, rim_color=ip.CRIMSON_HI, rim_strength=0.45)


def paint_perfume_shield_ac_power() -> Image.Image:
    """防护香药 AC / Perfume Shield (AC) (Buff): Glass-dome buckler topped with perfume bottle neck & vapor swirls."""
    c = ip.new_power_canvas(S)
    # Top perfume bottle neck, filigree tabs & gold stopper
    ip.draw_rounded_rect(c, (226, 76, 286, 134), 10, [ip.SILVER_HI, ip.ICE_BLUE, ip.SILVER_MID, ip.SILVER_DARK], start=(226, 76), end=(286, 134), edge=ip.INK, width=7)
    ip.draw_polygon(c, [(194, 136), (222, 118), (290, 118), (318, 136), (296, 158), (216, 158)], ip.GOLD_RAMP, start=(194, 118), end=(318, 158), edge=ip.INK, width=7)
    ip.draw_ellipse(c, (234, 52, 278, 92), ip.GOLD_RAMP, radial_center=(246, 66), radial_radius=28, edge=ip.INK, width=6)

    # Round glass-dome AC buckler
    ip.draw_ellipse(c, (96, 128, 416, 434), ip.GOLD_RAMP, start=(96, 128), end=(416, 434), edge=ip.INK, width=9)
    ip.draw_ellipse(c, (124, 156, 388, 406), [ip.ICE_BLUE, ip.DAWN_BLUE, ip.SAPPHIRE, "#1c2c57"],
                    radial_center=(224, 232), radial_radius=162, edge=ip.INK, width=6)
    # Organic swirling golden-amber perfume vapor wisps clipped cleanly inside glass dome
    m_inner = ip.ellipse_mask((S, S), (128, 160, 384, 402))
    vap_layer = ip.new_power_canvas(S)
    for pts, w, cols in (
        (ip.bezier_points((126, 336), (186, 260), (292, 378), (384, 278), steps=30), 66, [ip.GOLD_HI, ip.HONEY, ip.AMBER]),
        (ip.bezier_points((142, 374), (218, 304), (318, 366), (380, 326), steps=28), 52, [ip.GOLD_LIGHT, ip.AMBER, "#8e4e2a"]),
        (ip.bezier_points((172, 294), (232, 236), (316, 250), (350, 206), steps=28), 22, ["#fff9dc", ip.CYAN_GLOW]),
    ):
        ip.draw_ribbon(vap_layer, pts, [w * 0.4, w, w * 0.85, w * 0.4], cols, edge=None, edge_width=0)
    # Mask vapor to dome interior
    v_arr = np.asarray(vap_layer).copy()
    v_arr[..., 3] = (v_arr[..., 3].astype(np.float32) * (np.asarray(m_inner, dtype=np.float32) / 255.0) * 0.88).astype(np.uint8)
    c.alpha_composite(Image.fromarray(v_arr, "RGBA"))
    # Subtle vapor droplets/sparkles inside
    for sx, sy, r in ((198, 296, 8), (316, 260, 9), (266, 344, 7), (214, 224, 6)):
        ip.draw_ellipse(c, (sx - r, sy - r, sx + r, sy + r), [ip.GOLD_HI, ip.HONEY], opacity=0.90)

    ip.draw_arc_band(c, (CX, 281), 96, 114, 196, 258, ["#ffffff", ip.ICE_BLUE], edge=None, edge_width=0)
    # Central silver-gold AC boss diamond
    boss = [(CX, 226), (298, 281), (CX, 336), (214, 281)]
    ip.draw_polygon(c, boss, ip.GOLD_RAMP, start=(214, 226), end=(298, 336), edge=ip.INK, width=6)
    ip.draw_polygon(c, [(CX, 246), (280, 281), (CX, 316), (232, 281)], [ip.ICE_BLUE, ip.DAWN_BLUE, ip.SAPPHIRE], start=(232, 246), end=(280, 316), edge=ip.GOLD_HI, width=3)
    ip.draw_glint(c, (194, 212), 20, 26, color="#ffffff")
    ip.draw_glint(c, (292, 92), 14, 18, color=ip.GOLD_HI)
    return finish(c, is_buff=True, seed=109, glow_color=ip.DAWN_BLUE, glow_center=(CX, 272), glow_radius=200)


def paint_focus_auto_success_power() -> Image.Image:
    """稳固专注 / Steadfast Focus (Buff): Gold concentration ring gripping almond cyan-gold eye & checkmark."""
    c = ip.new_power_canvas(S)
    ip.draw_arc_band(c, (CX, CY), 136, 168, 0, 360, ip.GOLD_RAMP, edge=ip.INK, edge_width=6, grad_start=(96, 96), grad_end=(416, 416))
    for deg in (0, 90, 180, 270):
        pts = rot_pts([(CX - 18, 68), (CX + 18, 68), (CX + 14, 128), (CX - 14, 128)], deg)
        ip.draw_polygon(c, pts, ip.GOLD_RAMP, start=pts[0], end=pts[2], edge=ip.INK, width=5)
    ip.draw_ellipse(c, (124, 124, 388, 388), ["#3a2b56", "#1d1532"], radial_center=(CX, CY), radial_radius=136, edge=ip.INK, width=5)
    ip.draw_arc_band(c, (CX, CY), 108, 118, 0, 360, [ip.CYAN_GLOW, ip.DAWN_BLUE, ip.GOLD_LIGHT], edge=None, edge_width=0)

    # Distinct almond focus-eye contour (not a square!)
    eye_t = ip.bezier_points((118, CY), (206, 152), (306, 152), (394, CY), steps=28)
    eye_b = ip.bezier_points((394, CY), (306, 360), (206, 360), (118, CY), steps=28)
    ip.draw_polygon(c, eye_t + eye_b, ["#f6ffff", ip.CYAN_GLOW, ip.DAWN_BLUE, ip.SAPPHIRE],
                    radial_center=(CX, CY), radial_radius=140, edge=ip.INK, width=8)
    ip.draw_ellipse(c, (192, 192, 320, 320), ["#e6fbff", ip.CYAN_GLOW, "#2b6f93", "#1b3957"],
                    radial_center=(CX, 236), radial_radius=70, edge=ip.GOLD_LIGHT, width=4)

    check = [(184, 260), (218, 226), (244, 266), (320, 174), (350, 204), (242, 328)]
    ip.draw_polygon(c, check, [ip.GOLD_HI, ip.GOLD_LIGHT, ip.GOLD], start=(184, 174), end=(350, 328), edge=ip.INK, width=7)
    ip.draw_glint(c, (338, 174), 24, 28, color="#ffffff")
    ip.draw_glint(c, (CX, 98), 14, 18, color=ip.CYAN_GLOW)
    return finish(c, is_buff=True, seed=110, glow_color=ip.CYAN_GLOW, glow_radius=198, glow_intensity=0.52)


def _draw_faceted_flacon(
    canvas: Image.Image,
    center: Sequence[float],
    w: float,
    h: float,
    liquid_pal: Sequence[str],
    glass_tint: str,
    collar_pal: Sequence[str],
    tilt_deg: float,
) -> None:
    """Paint a luxury emerald-cut/octagonal perfume flacon tilted at tilt_deg."""
    layer = ip.new_power_canvas(S)
    cx, cy = float(center[0]), float(center[1])
    hw, hh = w * 0.5, h * 0.5
    ch = min(w, h) * 0.24
    # Octagonal crystal bottle body
    body = [
        (cx - hw + ch, cy - hh), (cx + hw - ch, cy - hh),
        (cx + hw, cy - hh + ch), (cx + hw, cy + hh - ch),
        (cx + hw - ch, cy + hh), (cx - hw + ch, cy + hh),
        (cx - hw, cy + hh - ch), (cx - hw, cy - hh + ch),
    ]
    # Glass outer shell
    ip.draw_polygon(layer, body, [glass_tint, "#cad4eb", "#6a5f85", "#352847"],
                    start=(cx - hw, cy - hh), end=(cx + hw, cy + hh), edge=ip.INK, width=8)
    # Liquid fill clipped in the SPOUT half (after ±118° rotation, local -y points downward toward bowl!)
    liq = [
        (cx - hw + ch, cy - hh + 10), (cx + hw - ch, cy - hh + 10),
        (cx + hw - 10, cy - hh + ch), (cx + hw - 10, cy + hh * 0.24),
        (cx - hw + 10, cy + hh * 0.24), (cx - hw + 10, cy - hh + ch),
    ]
    ip.draw_polygon(layer, liq, liquid_pal, radial_center=(cx - hw * 0.2, cy - hh * 0.35), radial_radius=max(w, h) * 0.90, edge=None, width=0)
    # Crisp luminous meniscus line near the bottle's rear level
    ip.draw_stroke(layer, [(cx - hw + 12, cy + hh * 0.24), (cx + hw - 12, cy + hh * 0.24)], "#fffdf5", 5, opacity=0.84)
    # Faceted inner highlight bevel along side wall
    ip.draw_polygon(layer, [
        (cx - hw + 14, cy - hh + ch + 4), (cx - hw + ch + 10, cy - hh + 14),
        (cx - hw + ch + 4, cy + hh - 18), (cx - hw + 14, cy + hh - ch - 4),
    ], ["#ffffff", glass_tint], start=(cx - hw, cy - hh), end=(cx - hw + ch, cy + hh), opacity=0.45)
    # Gold neck & open collar spout
    nw = w * 0.24
    ip.draw_rounded_rect(layer, (cx - nw, cy - hh - 30, cx + nw, cy - hh + 8), 8, collar_pal,
                         start=(cx - nw, cy - hh - 30), end=(cx + nw, cy - hh + 8), edge=ip.INK, width=6)
    ip.draw_ellipse(layer, (cx - nw * 1.15, cy - hh - 38, cx + nw * 1.15, cy - hh - 20), collar_pal, edge=ip.INK, width=5)
    ip.draw_ellipse(layer, (cx - nw * 0.62, cy - hh - 34, cx + nw * 0.62, cy - hh - 24), liquid_pal[1], edge=None, width=0)
    layer = layer.rotate(tilt_deg, center=(cx, cy), resample=Image.Resampling.BICUBIC)
    canvas.alpha_composite(layer)


def paint_twin_blend_power() -> Image.Image:
    """双重调剂 / Twin Blend (Buff): Staggered faceted amber & lavender flacons pouring into a wide crystal mixing chalice."""
    c = ip.new_power_canvas(S)
    # Wide shallow luxury crystal mixing chalice resting across the lower half
    # Pedestal foot (compact, refined base)
    ip.draw_polygon(c, [(210, 412), (302, 412), (274, 386), (238, 386)], ip.GOLD_RAMP, start=(210, 386), end=(302, 412), edge=ip.INK, width=6)
    ip.draw_rounded_rect(c, (194, 408, 318, 428), 9, ip.GOLD_RAMP, start=(194, 408), end=(318, 428), edge=ip.INK, width=6)
    # Shallow wide crystal chalice bowl filled richly with swirling twin-tone elixir
    bowl = ip.bezier_points((108, 304), (118, 400), (394, 400), (404, 304), steps=36)
    bowl_top = ip.bezier_points((404, 304), (320, 286), (192, 286), (108, 304), steps=24)[1:]
    ip.draw_polygon(c, bowl + bowl_top, ["#f4f8ff", "#c5d2eb", "#5b4f7d", "#2c2142"],
                    radial_center=(212, 336), radial_radius=178, edge=ip.INK, width=8)
    # Fill lower bowl volume with warm glowing blended amber-to-lavender elixir
    inner_bowl = ip.bezier_points((120, 310), (132, 386), (380, 386), (392, 310), steps=30)
    inner_bowl += [(392, 308), (120, 308)]
    m_bowl = ip.poly_mask((S, S), inner_bowl)
    ip.fill_mask_linear(c, m_bowl, [ip.AMBER, "#d99252", ip.MAUVE, ip.VIOLET], (120, 345), (392, 345), opacity=0.92)
    # Bright curved top liquid surface meniscus ellipse
    pool_m = ip.ellipse_mask((S, S), (120, 284, 392, 336))
    ip.fill_mask_linear(c, pool_m, [ip.GOLD_HI, ip.HONEY, "#f2c6a6", ip.LAVENDER, "#f8f2ff"], (120, 310), (392, 310))
    ip.draw_ellipse(c, (120, 284, 392, 336), [ip.GOLD_HI, (255, 255, 255, 0)], opacity=0.30, edge=ip.GOLD_RAMP[1], width=4.5)
    # Swirling S-ripple across liquid surface showing blend fusion
    swirl = ip.bezier_points((154, 312), (224, 290), (288, 332), (358, 308), steps=28)
    ip.draw_stroke(c, swirl, "#ffffff", 5.5, opacity=0.88)
    # Compact curved specular glint tucked safely inside bowl curvature
    ip.draw_stroke(c, ip.bezier_points((142, 338), (168, 360), (206, 368), steps=16), "#fffdf5", 4.5, opacity=0.62)
    cradle = ip.bezier_points((122, 346), (176, 404), (336, 404), (390, 346), steps=30)
    ip.draw_ribbon(c, cradle, [10, 18, 18, 10], ip.GOLD_RAMP, edge=ip.INK, edge_width=4.5)

    # Staggered faceted octagonal perfume flacons drawn FIRST behind stream emergence
    _draw_faceted_flacon(
        c, (152, 150), w=116, h=140,
        liquid_pal=[ip.GOLD_HI, ip.HONEY, ip.AMBER, "#8a421e"],
        glass_tint="#fff6e2", collar_pal=ip.GOLD_RAMP, tilt_deg=-118,
    )
    _draw_faceted_flacon(
        c, (370, 188), w=102, h=126,
        liquid_pal=["#f8efff", ip.LAVENDER, ip.MAUVE, ip.VIOLET],
        glass_tint="#f2ecff", collar_pal=ip.SILVER_RAMP, tilt_deg=118,
    )

    # Graceful pouring streams emerging cleanly from inside each open flacon mouth into the swirling bowl!
    amb_stream = ip.bezier_points((239, 196), (242, 234), (228, 274), (228, 312), steps=28)
    lav_stream = ip.bezier_points((289, 231), (284, 258), (286, 286), (286, 312), steps=28)
    w_amb = np.interp(np.linspace(0, 1, len(amb_stream)), [0.0, 0.5, 1.0], [15.0, 18.0, 26.0]).tolist()
    w_lav = np.interp(np.linspace(0, 1, len(lav_stream)), [0.0, 0.5, 1.0], [14.0, 17.0, 24.0]).tolist()
    ip.draw_ribbon(c, amb_stream, w_amb, [ip.GOLD_HI, ip.HONEY, ip.AMBER], edge=ip.INK, edge_width=4.0)
    ip.draw_ribbon(c, lav_stream, w_lav, ["#ffffff", ip.LAVENDER, ip.MAUVE, ip.VIOLET], edge=ip.INK, edge_width=4.0)
    # Soft surface ripple ellipses where streams meet the chalice elixir (hides hard square ribbon ends!)
    ip.draw_ellipse(c, (206, 304, 250, 322), [ip.GOLD_HI, ip.HONEY, ip.AMBER], edge=None, width=0, opacity=0.92)
    ip.draw_ellipse(c, (266, 304, 306, 322), ["#ffffff", ip.LAVENDER, ip.MAUVE], edge=None, width=0, opacity=0.92)

    # Clean golden splash sparkles rising over the chalice surface
    ip.draw_glint(c, (CX, 308), 22, 28, color="#ffffff")
    ip.draw_glint(c, (204, 284), 13, 17, color=ip.GOLD_HI)
    ip.draw_glint(c, (308, 288), 13, 17, color=ip.LAVENDER)
    ip.draw_glint(c, (122, 112), 14, 18, color="#ffffff")
    ip.draw_glint(c, (400, 148), 12, 16, color="#ffffff")
    return finish(c, is_buff=True, seed=111)


def paint_miasma_cloud_power() -> Image.Image:
    """毒药云 / Miasma Cloud (Buff, AoE focus aura): Swirling asymmetric emerald-chartreuse & plum toxin cloud."""
    c = ip.new_power_canvas(S)
    # Deep plum billowing under-shadow silhouette (asymmetric fume cloud)
    back_puffs = [
        (134, 294, 72), (178, 222, 84), (262, 166, 94), (350, 212, 84),
        (386, 286, 72), (324, 344, 86), (218, 352, 88),
    ]
    for px, py, r in back_puffs:
        ip.draw_ellipse(c, (px - r, py - r, px + r, py + r), ["#5f3c7a", ip.PLUM, ip.ABYSS],
                        radial_center=(px - r * 0.28, py - r * 0.34), radial_radius=r * 1.45, edge=ip.INK, width=7)
    # Lush glowing toxic emerald-chartreuse cloud core (proper multi-stop width interpolation!)
    for px, py, r in ((176, 240, 62), (256, 192, 68), (332, 232, 62), (344, 300, 56), (264, 332, 66), (188, 316, 58)):
        ip.draw_ellipse(c, (px - r, py - r, px + r, py + r), ["#d9ff99", "#74d464", "#328454", "#1f473d"],
                        radial_center=(px - r * 0.22, py - r * 0.26), radial_radius=r * 1.38)
    for pts, ws, cols in (
        (ip.catmull_rom_points([(118, 280), (174, 198), (288, 178), (366, 240), (356, 326), (262, 356)], 14), [24, 58, 66, 52, 38, 18], ["#efffb8", "#80dc66", "#2d7a4f"]),
        (ip.catmull_rom_points([(382, 274), (320, 350), (206, 354), (150, 292), (186, 222)], 14), [20, 48, 56, 40, 22], ["#d4ff9c", "#51bc66", "#204a3f"]),
    ):
        w_interp = np.interp(np.linspace(0, 1, len(pts)), np.linspace(0, 1, len(ws)), ws).tolist()
        ip.draw_ribbon(c, pts, w_interp, cols, edge=ip.INK, edge_width=4.0)
    for px, py, r in ((214, 198, 44), (308, 206, 40), (178, 276, 38), (328, 294, 36)):
        soft_puff(c, (px, py), r, r * 0.86, ["#f2ffbe", "#8ae670", (138, 230, 112, 0)], opacity=0.72)

    # Bright sparkling amber-gold perfume diamond core
    ip.add_glow_circle(c, (CX, 266), 88, ip.HONEY, intensity=0.78, behind=False)
    ip.draw_polygon(c, star_pts((CX, 266), 74, 74, points=4, inner=0.28, deg=0),
                    [ip.GOLD_HI, ip.HONEY, ip.AMBER], radial_center=(CX, 266), radial_radius=74, edge=ip.INK, width=5.5)
    ip.draw_ellipse(c, (238, 248, 274, 284), [ip.GOLD_HI, ip.AMBER], edge=ip.INK, width=3)
    for dx, dy, r in ((124, 166, 15), (380, 146, 17), (404, 362, 13), (120, 386, 11)):
        ip.draw_ellipse(c, (dx - r, dy - r, dx + r, dy + r), ["#efffb8", "#5bc470"], edge=ip.INK, width=3.5)
    ip.draw_glint(c, (CX, 266), 26, 32, color="#ffffff")
    ip.draw_glint(c, (348, 160), 14, 18, color="#e6ff9e")
    return finish(c, is_buff=True, seed=112, glow_color="#89db6f", glow_radius=198, glow_intensity=0.48)


def paint_feint_power() -> Image.Image:
    """恐吓 / Intimidate (Buff): Gilded Venetian masquerade half-mask, plume feather, & ornate stiletto dagger."""
    c = ip.new_power_canvas(S)
    # Sweeping gilded plum feather plume arcing off left side of mask
    plume = ip.bezier_points((148, 184), (118, 92), (186, 68), (236, 108), steps=26)
    ip.draw_ribbon(c, plume, [12, 34, 42, 16], [ip.GOLD_HI, ip.ROSE, ip.VIOLET], edge=ip.INK, edge_width=5)
    ip.draw_stroke(c, plume, ip.GOLD_HI, 3.5, opacity=0.72)

    # Ornate stiletto dagger slashing dramatically behind right side of mask
    draw_blade(
        c, (132, 412), (414, 98), width=36,
        blade_pal=[ip.GOLD_HI, ip.HONEY, ip.CRIMSON_HI, ip.CRIMSON],
        guard_pal=ip.GOLD_RAMP, grip_pal=[ip.PLUM, ip.CRIMSON, ip.INK],
        with_hilt=True, edge_width=7,
    )

    # Ornate gilded masquerade half-mask
    mask_layer = ip.new_power_canvas(S)
    m_pts = ip.bezier_points((96, 214), (168, 134), (CX, 200), (CX, 200), steps=20)
    m_pts += ip.bezier_points((CX, 200), (344, 134), (416, 214), (416, 214), steps=20)[1:]
    m_pts += ip.bezier_points((416, 214), (404, 314), (324, 336), (CX, 286), steps=22)[1:]
    m_pts += ip.bezier_points((CX, 286), (188, 336), (108, 314), (96, 214), steps=22)[1:]
    ip.draw_polygon(mask_layer, m_pts, ip.GOLD_RAMP, start=(96, 160), end=(416, 330), edge=ip.INK, width=9)
    in_pts = ip.bezier_points((118, 218), (180, 158), (CX, 214), (CX, 214), steps=18)
    in_pts += ip.bezier_points((CX, 214), (332, 158), (394, 218), (394, 218), steps=18)[1:]
    in_pts += ip.bezier_points((394, 218), (382, 294), (316, 312), (CX, 268), steps=18)[1:]
    in_pts += ip.bezier_points((CX, 268), (196, 312), (130, 294), (118, 218), steps=18)[1:]
    ip.draw_polygon(mask_layer, in_pts, [ip.IVORY_HI, ip.IVORY, ip.MAUVE, ip.PLUM],
                    start=(120, 180), end=(390, 310), edge=ip.INK, width=4)
    for side in (-1, 1):
        ex = CX + side * 66
        slit = [(ex - side * 44, 240), (ex + side * 44, 210), (ex + side * 26, 256), (ex - side * 26, 264)]
        ip.draw_polygon(mask_layer, slit, [ip.EMBER, ip.CRIMSON, ip.INK_DEEP], edge=ip.INK, width=5)
        ip.draw_ellipse(mask_layer, (ex - 8, 230, ex + 8, 246), [ip.GOLD_HI, ip.HONEY], opacity=0.92)
    ip.draw_polygon(mask_layer, [(CX, 166), (274, 210), (CX, 248), (238, 210)], ip.GOLD_RAMP, edge=ip.INK, width=4)
    mask_layer = mask_layer.rotate(8, center=(CX, 240), resample=Image.Resampling.BICUBIC)
    c.alpha_composite(mask_layer)

    ip.draw_glint(c, (408, 102), 30, 34, color=ip.GOLD_HI)
    ip.draw_glint(c, (132, 198), 16, 20, color=ip.GOLD_LIGHT)
    return finish(c, is_buff=True, seed=113, glow_color=ip.EMBER, glow_radius=196, glow_intensity=0.44)


def paint_crit_threshold_power() -> Image.Image:
    """悄悄地靠近它 / Creep Closer (Buff): Silver-gold feathered arrow piercing jeweled violet-gold crit ring."""
    c = ip.new_power_canvas(S)
    # Beveled metallic violet outer target ring + gleaming gold inner ring
    ip.draw_arc_band(c, (CX, CY), 146, 176, 0, 360, [ip.LAVENDER, ip.VIOLET, ip.PLUM, ip.MAUVE], edge=ip.INK, edge_width=6, grad_start=(96, 96), grad_end=(416, 416))
    ip.draw_arc_band(c, (CX, CY), 156, 168, 195, 290, ["#ffffff", ip.LAVENDER], edge=None, edge_width=0)
    ip.draw_arc_band(c, (CX, CY), 104, 130, 0, 360, ip.GOLD_RAMP, edge=ip.INK, edge_width=5, grad_start=(130, 130), grad_end=(382, 382))
    ip.draw_ellipse(c, (186, 186, 326, 326), [ip.GOLD_HI, ip.LAVENDER, ip.VIOLET, ip.ABYSS], radial_center=(CX, CY), radial_radius=74, edge=ip.INK, width=5)
    for deg in (0, 90, 180, 270):
        pts = rot_pts([(CX - 7, 68), (CX + 7, 68), (CX + 5, 130), (CX - 5, 130)], deg)
        ip.draw_polygon(c, pts, ip.GOLD_RAMP, edge=ip.INK, width=3.5)
    ip.draw_polygon(c, star_pts((CX, CY), 62, 62, points=4, inner=0.28, deg=0),
                    [ip.GOLD_HI, ip.HONEY, ip.AMBER], edge=ip.INK, width=4.5)

    # Thicker fletched arrow piercing cleanly through center
    f1 = [(96, 416), (104, 352), (160, 352), (144, 372)]
    f2 = [(96, 416), (160, 408), (160, 352), (140, 368)]
    ip.draw_polygon(c, f1, [ip.GOLD_HI, ip.GOLD, ip.GOLD_DARK], edge=ip.INK, width=4.5)
    ip.draw_polygon(c, f2, [ip.LAVENDER, ip.MAUVE, ip.VIOLET], edge=ip.INK, width=4.5)
    ip.draw_stroke(c, [(96, 416), (370, 142)], ip.INK, 24)
    ip.draw_stroke(c, [(96, 416), (370, 142)], ip.GOLD_LIGHT, 13)
    ip.draw_stroke(c, [(96, 416), (370, 142)], ip.GOLD_HI, 5)
    head = [(408, 104), (322, 138), (344, 168), (374, 190)]
    ip.draw_polygon(c, head, [ip.SILVER_HI, ip.ICE_BLUE, ip.SILVER_MID, ip.SILVER_DARK], start=(322, 190), end=(408, 104), edge=ip.INK, width=6)
    ip.draw_glint(c, (CX, CY), 40, 44, color="#ffffff")
    ip.draw_glint(c, (404, 108), 22, 26, color=ip.GOLD_HI)
    return finish(c, is_buff=True, seed=114, glow_color=ip.MAUVE, glow_radius=200)


def paint_first_meeting_power() -> Image.Image:
    """这次，勇敢一点 / Braver This Time (Buff): Sunrise-gold shield with graceful dawn halo & ivory-rose sabre."""
    c = ip.new_power_canvas(S)
    # Graceful smooth luminous sunrise halo arch behind shield (no spiky hair!)
    ip.draw_arc_band(c, (CX, 224), 130, 174, 185, 355, [ip.GOLD_HI, ip.HONEY, ip.ROSE], edge=ip.INK, edge_width=5, grad_start=(96, 224), grad_end=(416, 224))
    ip.draw_arc_band(c, (CX, 224), 152, 166, 200, 340, ["#ffffff", ip.GOLD_HI], edge=None, edge_width=0)

    draw_beveled_shield(
        c, (CX, 282), 240, 264,
        outer_pal=ip.GOLD_RAMP,
        inner_pal=[ip.GOLD_HI, ip.HONEY, ip.ROSE, "#9e3e61"],
        rim_width=0.13, edge_width=8,
    )
    # Crisp slender ivory-silver sword soaring diagonally upward out of shield
    draw_blade(
        c, (158, 392), (356, 112), width=32,
        blade_pal=[ip.IVORY_HI, "#fff6f9", ip.SILVER_LIGHT, ip.GOLD_LIGHT],
        guard_pal=ip.GOLD_RAMP, grip_pal=[ip.ROSE, ip.CRIMSON, ip.INK],
        with_hilt=True, edge_width=6.5,
    )
    # Flowing rose-gold ribbon curling around blade
    rib = ip.bezier_points((182, 326), (144, 240), (242, 212), (314, 174), steps=28)
    ip.draw_ribbon(c, rib, [16, 24, 22, 10], ["#ffe8f0", ip.ROSE, ip.GOLD_LIGHT], edge=ip.INK, edge_width=4.5)
    ip.draw_glint(c, (356, 112), 28, 34, color=ip.GOLD_HI)
    ip.draw_glint(c, (CX, 264), 18, 22, color="#ffffff")
    return finish(c, is_buff=True, seed=115, glow_color=ip.HONEY, glow_radius=205, glow_intensity=0.52)


def paint_first_meeting_charge_power() -> Image.Image:
    """勇气蓄势 / Gathered Courage (Buff): Sweeping honey-gold comet spiral around blazing diamond lance."""
    c = ip.new_power_canvas(S)
    # Sweeping kinetic charge spiral arcs
    ip.draw_arc_band(c, (236, 276), 124, 156, 36, 250, [ip.GOLD_HI, ip.HONEY, ip.EMBER], edge=ip.INK, edge_width=5.5, grad_start=(96, 120), grad_end=(390, 410))
    ip.draw_arc_band(c, (254, 258), 90, 114, 104, 306, [ip.IVORY_HI, ip.GOLD_LIGHT, ip.GOLD_MID], edge=ip.INK, edge_width=4)
    # Bold blazing diamond starburst
    ip.draw_polygon(c, star_pts((294, 216), 126, 126, points=8, inner=0.38, deg=18),
                    [ip.GOLD_HI, ip.HONEY, ip.EMBER], edge=ip.INK, width=4.5, opacity=0.90)
    # Deep faceted jewel lance pointing diagonally upward
    lance = rot_pts([(CX, 62), (328, 248), (CX, 386), (184, 248)], 40, (256, 236))
    ip.draw_polygon(c, lance, [ip.GOLD_HI, ip.GOLD_LIGHT, ip.AMBER, ip.CRIMSON_HI], start=(166, 364), end=(386, 108), edge=ip.INK, width=8)
    inner_l = rot_pts([(CX, 108), (296, 248), (CX, 344), (216, 248)], 40, (256, 236))
    ip.draw_polygon(c, inner_l, ["#ffffff", ip.GOLD_HI, ip.HONEY], start=(200, 320), end=(344, 146), edge=ip.GOLD_DARK, width=3)
    ip.draw_glint(c, (358, 124), 34, 40, color="#ffffff")
    ip.draw_glint(c, (216, 294), 20, 24, color=ip.GOLD_HI)
    return finish(c, is_buff=True, seed=116, glow_color=ip.HONEY, glow_radius=205, glow_intensity=0.58)


def paint_timeline_power() -> Image.Image:
    """穿透 / Pierced (DEBUFF): Beveled split crimson-plum shield pierced by thick gleaming needle-bolt."""
    c = ip.new_power_canvas(S)
    left_sh = [(CX - 10, 108), (184, 96), (122, 134), (128, 272), (182, 360), (CX - 18, 414), (CX - 4, 290), (CX - 34, 246), (CX - 6, 198)]
    right_sh = [(CX + 14, 112), (328, 98), (390, 136), (384, 274), (328, 362), (CX + 12, 416), (CX + 26, 296), (CX - 2, 248), (CX + 26, 200)]
    ip.draw_polygon(c, left_sh, [ip.CRIMSON_HI, ip.CRIMSON, "#661b34", ip.ABYSS], start=(122, 96), end=(256, 414), edge=ip.INK, width=8)
    ip.draw_stroke(c, left_sh[:5], ip.SILVER_LIGHT, 4.5, opacity=0.80)
    ip.draw_polygon(c, right_sh, [ip.CRIMSON, "#86223f", "#451328", ip.INK_DEEP], start=(256, 98), end=(390, 416), edge=ip.INK, width=8)
    ip.draw_stroke(c, right_sh[:5], ip.CRIMSON_HI, 4.0, opacity=0.78)
    # Hot glowing rose-white fracture crack
    crack = [(CX - 4, 114), (CX + 22, 198), (CX - 26, 248), (CX + 20, 294), (CX - 6, 404)]
    ip.draw_stroke(c, crack, ip.CRIMSON_HI, 13, opacity=0.92)
    ip.draw_stroke(c, crack, "#fff0f4", 5.5)

    # Thicker gleaming silver-crimson needle-bolt piercing straight through
    ip.draw_stroke(c, [(86, 126), (422, 380)], ip.INK, 30)
    ip.draw_stroke(c, [(86, 126), (422, 380)], [ip.SILVER_HI, ip.ICE_BLUE, ip.CRIMSON_HI], 18, start=(86, 126), end=(422, 380))
    ip.draw_stroke(c, [(86, 126), (422, 380)], "#ffffff", 6)
    head = [(438, 392), (370, 318), (366, 356), (334, 376)]
    ip.draw_polygon(c, head, [ip.SILVER_HI, ip.CRIMSON_HI, ip.CRIMSON], edge=ip.INK, width=6)
    for pts in (
        [(336, 246), (374, 222), (356, 270)],
        [(178, 276), (140, 298), (166, 256)],
        [(312, 314), (338, 348), (294, 338)],
    ):
        ip.draw_polygon(c, pts, [ip.CRIMSON_HI, ip.CRIMSON, ip.BLOOD], edge=ip.INK, width=3.5)
    ip.draw_glint(c, (CX, 256), 38, 42, color="#fff0f4")
    ip.draw_glint(c, (424, 380), 18, 22, color=ip.GOLD_HI)
    return finish(c, is_buff=False, seed=117, glow_color=ip.CRIMSON_HI, glow_radius=196, rim_color=ip.CRIMSON_HI, rim_strength=0.42)


def paint_save_penalty_power() -> Image.Image:
    """破绽 / Exposed (DEBUFF): Split-open crimson armor jaws revealing white-rose fissure & faceted down arrow."""
    c = ip.new_power_canvas(S)
    left_p = [(232, 92), (94, 252), (232, 412), (196, 326), (224, 252), (196, 176)]
    right_p = [(280, 92), (418, 252), (280, 412), (316, 326), (288, 252), (316, 176)]
    ip.draw_polygon(c, left_p, [ip.CRIMSON_HI, ip.CRIMSON, "#661830", "#2f0e21"], start=(94, 92), end=(232, 412), edge=ip.INK, width=8)
    ip.draw_polygon(c, right_p, [ip.CRIMSON, "#7b1d36", "#441226", ip.INK_DEEP], start=(280, 92), end=(418, 412), edge=ip.INK, width=8)
    # Bright fractured inner rim bevels framing the split opening
    ip.draw_stroke(c, [left_p[0], left_p[5], left_p[4], left_p[3], left_p[2]], "#ffc4d2", 5)
    ip.draw_stroke(c, [right_p[0], right_p[5], right_p[4], right_p[3], right_p[2]], "#ff9fb5", 5)
    for rx, ry in ((144, 252), (182, 178), (182, 326), (368, 252), (330, 178), (330, 326)):
        ip.draw_ellipse(c, (rx - 8.5, ry - 8.5, rx + 8.5, ry + 8.5), [ip.GOLD_LIGHT, ip.CRIMSON_HI, ip.BLOOD], edge=ip.INK, width=2.5)

    # Wider glowing white-rose exposed fissure
    fiss = [(CX, 96), (296, 182), (272, 252), (296, 324), (CX, 414), (216, 324), (240, 252), (216, 182)]
    ip.draw_polygon(c, fiss, ["#ffffff", "#ffd2df", ip.ROSE, ip.CRIMSON_HI],
                    radial_center=(CX, 252), radial_radius=138, edge=ip.CRIMSON_HI, width=4)
    # Sculpted two-tone beveled downward scarlet arrow
    arrow_l = [(CX, 134), (232, 134), (232, 266), (182, 266), (CX, 390)]
    arrow_r = [(CX, 134), (280, 134), (280, 266), (330, 266), (CX, 390)]
    ip.draw_polygon(c, arrow_l, ["#fff2f5", ip.CRIMSON_HI, ip.CRIMSON], start=(182, 134), end=(CX, 390), edge=ip.INK, width=7)
    ip.draw_polygon(c, arrow_r, [ip.CRIMSON_HI, ip.CRIMSON, ip.BLOOD], start=(CX, 134), end=(330, 390), edge=ip.INK, width=7)
    ip.draw_stroke(c, [(CX, 140), (CX, 380)], "#ffe6ec", 3.5, opacity=0.80)
    ip.draw_glint(c, (CX, 250), 22, 26, color="#ffffff")
    ip.draw_glint(c, (CX, 370), 14, 18, color=ip.CRIMSON_HI)
    return finish(c, is_buff=False, seed=118, glow_color=ip.CRIMSON_HI, glow_radius=194, rim_color=ip.CRIMSON_HI, rim_strength=0.44)


def paint_train_disadvantage_power() -> Image.Image:
    """列车驶过 / Passing Train (DEBUFF): High-contrast silver-crimson locomotive with blazing scarlet headlight."""
    c = ip.new_power_canvas(S)
    # Billowing slate-violet & rose-lit warning smoke bars sweeping overhead
    for y, h, cols in (
        (92, 34, ["#9c5070", "#4d2342"]),
        (130, 28, ["#c44b6d", "#5e223d"]),
        (164, 22, ["#783b5f", ip.ABYSS]),
    ):
        pts = [(102, y + 18), (260, y - 6), (410, y + 12), (410, y + h), (102, y + h + 16)]
        ip.draw_polygon(c, pts, cols, start=(102, y), end=(410, y + h), edge=ip.INK, width=4.5, opacity=0.92)

    # Bright pewter-silver steel rails rushing toward viewer
    ip.draw_polygon(c, [(172, 344), (98, 424), (138, 424), (196, 344)], [ip.SILVER_HI, ip.SILVER_MID, ip.CRIMSON], edge=ip.INK, width=4.5)
    ip.draw_polygon(c, [(340, 344), (414, 424), (374, 424), (316, 344)], [ip.SILVER_HI, ip.SILVER_MID, ip.CRIMSON], edge=ip.INK, width=4.5)
    for ty, w in ((362, 178), (384, 232), (408, 286)):
        ip.draw_rounded_rect(c, (CX - w * 0.5, ty - 6, CX + w * 0.5, ty + 6), 4, ["#8f495f", "#3e1a2b"], edge=ip.INK, width=3)

    # High-contrast pewter-crimson locomotive front (stands out crisply on dark BGs!)
    ip.draw_rounded_rect(c, (168, 148, 344, 320), 28, [ip.SILVER_LIGHT, ip.CRIMSON, "#4f1830"], start=(168, 148), end=(344, 320), edge=ip.INK, width=8)
    ip.draw_polygon(c, [(230, 154), (220, 106), (292, 106), (282, 154)], [ip.SILVER_HI, ip.CRIMSON_HI, "#4d1a2f"], edge=ip.INK, width=6)
    ip.draw_rounded_rect(c, (212, 96, 300, 120), 6, [ip.GOLD_LIGHT, ip.CRIMSON_HI, ip.BLOOD], edge=ip.INK, width=5)
    # Bright beveled silver boiler face ring
    ip.draw_ellipse(c, (184, 168, 328, 312), [ip.SILVER_HI, ip.CRIMSON_HI, "#5e1a36", ip.INK_DEEP], radial_center=(CX, 226), radial_radius=78, edge=ip.INK, width=6)
    ip.draw_ellipse(c, (198, 182, 314, 298), ["#8f2445", "#43122a", ip.INK_DEEP], radial_center=(CX, 226), radial_radius=62, edge=ip.SILVER_LIGHT, width=3.5)

    # Cowcatcher grille with bright rose-gold/silver bars
    catcher = [(164, 316), (348, 316), (382, 380), (130, 380)]
    ip.draw_polygon(c, catcher, ["#b34663", "#421329", ip.INK_DEEP], edge=ip.INK, width=7)
    for ox in (-74, -37, 0, 37, 74):
        ip.draw_stroke(c, [(CX + ox * 0.78, 318), (CX + ox * 1.18, 376)], ip.SILVER_HI, 6)

    # Blazing scarlet headlamp & diagonal warning cross-beams
    ip.add_glow_circle(c, (CX, 212), 88, "#ff4d6d", intensity=0.78, behind=False)
    ip.draw_polygon(c, [(232, 224), (280, 224), (390, 336), (122, 336)], ["#ffc4d0", (255, 77, 109, 0)], start=(CX, 220), end=(CX, 336), opacity=0.45)
    ip.draw_ellipse(c, (224, 180, 288, 244), ["#ffffff", "#ff8fa3", ip.CRIMSON], radial_center=(CX, 212), radial_radius=34, edge=ip.GOLD_HI, width=4.5)
    ip.draw_glint(c, (CX, 212), 34, 36, color="#ffffff", points=4)
    return finish(c, is_buff=False, seed=119, glow_color=ip.CRIMSON_HI, glow_radius=202, glow_intensity=0.48, rim_color="#ffadc0", rim_strength=0.45)


def paint_quick_perfume_power() -> Image.Image:
    """快速调香 / Quick Perfume (Buff): Kinetic tilted winged golden spritzer jetting swift cyan mist streaks."""
    c = ip.new_power_canvas(S)
    # Dynamic horizontal speed/mist streaks trailing behind to the left (kinetic flight!)
    for y_s, x0, x1, w in (
        (146, 86, 260, 20),
        (206, 76, 232, 26),
        (278, 92, 224, 16),
    ):
        pts = ip.bezier_points((x0, y_s + 22), ((x0 + x1) * 0.5, y_s - 10), (x1, y_s), steps=24)
        ip.draw_ribbon(c, pts, [3, w, w * 0.65], [ip.CYAN_GLOW, "#e6fdff", ip.GOLD_HI], edge=ip.INK, edge_width=3.5)

    # Tilted winged perfume spritzer jetting swiftly forward-right
    orb = ip.new_power_canvas(S)
    draw_wing(orb, (224, 246), span=136, side=-1, angle_deg=-22, colors=["#ffffff", ip.ICE_BLUE, ip.SILVER_LIGHT, ip.MAUVE], edge_width=5, feathers=3)
    draw_wing(orb, (320, 246), span=116, side=1, angle_deg=-42, colors=["#ffffff", ip.ICE_BLUE, ip.SILVER_LIGHT, ip.MAUVE], edge_width=5, feathers=3)
    ip.draw_glass_vial(
        orb, (274, 286), radius=92,
        liquid_colors=[ip.GOLD_HI, ip.HONEY, ip.CYAN_GLOW, ip.DAWN_BLUE],
        fill_ratio=0.72, glass_tint="#f5fbff", edge_width=8, stopper_colors=ip.GOLD_RAMP,
    )
    ip.draw_polygon(orb, star_pts((274, 146), 36, 42, points=4, inner=0.34, deg=0), ip.GOLD_RAMP, edge=ip.INK, width=5)
    ip.draw_ellipse(orb, (260, 132, 288, 160), [ip.CYAN_GLOW, ip.DAWN_BLUE], edge=ip.INK, width=3)
    orb = orb.rotate(-16, center=(274, 268), resample=Image.Resampling.BICUBIC)
    c.alpha_composite(orb)

    ip.draw_glint(c, (312, 134), 20, 24, color="#ffffff")
    ip.draw_glint(c, (108, 198), 16, 20, color=ip.CYAN_GLOW)
    ip.draw_glint(c, (396, 178), 14, 18, color=ip.GOLD_HI)
    return finish(c, is_buff=True, seed=120, glow_color=ip.CYAN_GLOW, glow_radius=200)


def paint_evil_sentence_focus_power() -> Image.Image:
    """有罪判决 / Guilty Verdict (Buff, focus channel): Gold courtroom scales haloed by luminous hourglass."""
    c = ip.new_power_canvas(S)
    # Fuller luminous violet-crimson hourglass behind scales
    hg_top = [(178, 114), (334, 114), (274, 250), (238, 250)]
    hg_bot = [(238, 262), (274, 262), (334, 398), (178, 398)]
    ip.draw_polygon(c, hg_top, ["#f0d8ff", ip.MAUVE, ip.CRIMSON, ip.BLOOD], start=(178, 114), end=(334, 250), edge=ip.INK, width=7)
    ip.draw_polygon(c, hg_bot, ["#ff9cb5", ip.VIOLET, ip.PLUM, ip.ABYSS], start=(178, 262), end=(334, 398), edge=ip.INK, width=7)
    ip.draw_rounded_rect(c, (162, 98, 350, 124), 8, ip.GOLD_RAMP, start=(162, 98), end=(350, 124), edge=ip.INK, width=6)
    ip.draw_rounded_rect(c, (162, 388, 350, 414), 8, ip.GOLD_RAMP, start=(162, 388), end=(350, 414), edge=ip.INK, width=6)
    ip.draw_stroke(c, [(CX, 224), (CX, 344)], ip.GOLD_HI, 5.5, opacity=0.95)
    ip.draw_polygon(c, [(204, 386), (CX, 322), (308, 386)], [ip.GOLD_HI, ip.HONEY, ip.CRIMSON], edge=ip.INK, width=3.5)

    # Ornate gold balance beam with pointed crown finial
    ip.draw_polygon(c, [(CX, 66), (276, 108), (CX, 166), (236, 108)], ip.GOLD_RAMP, edge=ip.INK, width=5)
    ip.draw_stroke(c, [(116, 174), (396, 174)], ip.INK, 22)
    ip.draw_stroke(c, [(116, 174), (396, 174)], ip.GOLD_RAMP, 12, start=(116, 174), end=(396, 174))
    ip.draw_ellipse(c, (238, 156, 274, 192), ip.GOLD_RAMP, edge=ip.INK, width=5)

    for sx, py, col in ((132, 282, [ip.IVORY_HI, ip.GOLD_LIGHT, ip.GOLD_MID]),
                        (380, 298, [ip.CRIMSON_HI, ip.GOLD_LIGHT, ip.GOLD_DARK])):
        ip.draw_stroke(c, [(sx, 174), (sx - 40, py)], ip.GOLD_HI, 4.5)
        ip.draw_stroke(c, [(sx, 174), (sx + 40, py)], ip.GOLD_HI, 4.5)
        ip.draw_polygon(c, [(sx - 50, py), (sx + 50, py), (sx + 34, py + 34), (sx - 34, py + 34)], col, start=(sx - 50, py), end=(sx + 50, py + 34), edge=ip.INK, width=6)
        ip.draw_ellipse(c, (sx - 50, py - 9, sx + 50, py + 9), [ip.GOLD_HI, ip.GOLD_DARK], edge=ip.INK, width=4)
    ip.draw_glint(c, (CX, 174), 20, 24, color=ip.GOLD_HI)
    ip.draw_glint(c, (380, 268), 16, 20, color=ip.CRIMSON_HI)
    return finish(c, is_buff=True, seed=121, glow_color=ip.VIOLET, glow_radius=200)


def paint_sentence_daze_power() -> Image.Image:
    """判罪昏沉 / Sentenced Daze (DEBUFF): High-contrast silver-iron & crimson judicial gavel cracking wax seal."""
    c = ip.new_power_canvas(S)
    # Sounding block / wax seal impacted at bottom
    ip.draw_wax_seal(c, (CX, 356), 86, wax_colors=[ip.CRIMSON_HI, ip.CRIMSON, ip.BLOOD, "#260b19"], rim_colors=[ip.GOLD_LIGHT, ip.BLOOD], lobes=10, edge_width=8)
    for pts in ([(208, 324), (CX, 344), (308, 314)], [(CX, 344), (234, 394)], [(CX, 344), (290, 396)]):
        ip.draw_stroke(c, pts, "#fff0f4", 5)

    # High-contrast silver-steel & crimson judicial gavel head popping crisply against dark BG!
    gav = ip.new_power_canvas(S)
    ip.draw_rounded_rect(gav, (238, 224, 274, 386), 10, ["#9b425c", "#521d32", ip.INK_DEEP], edge=ip.INK, width=7)
    ip.draw_rounded_rect(gav, (232, 352, 280, 376), 6, [ip.GOLD_LIGHT, ip.CRIMSON_HI, ip.BLOOD], edge=ip.INK, width=5)
    ip.draw_rounded_rect(gav, (148, 126, 364, 232), 20, [ip.SILVER_HI, ip.SILVER_LIGHT, "#5e5070", "#2d2138"], start=(148, 126), end=(364, 232), edge=ip.INK, width=9)
    for x0 in (166, 312):
        ip.draw_rounded_rect(gav, (x0, 122, x0 + 34, 236), 8, [ip.GOLD_LIGHT, ip.CRIMSON_HI, ip.CRIMSON, ip.BLOOD], edge=ip.INK, width=6)
    ip.draw_stroke(gav, [(164, 144), (348, 144)], "#ffffff", 5.5, opacity=0.82)
    gav = gav.rotate(-34, center=(CX, 224), resample=Image.Resampling.BICUBIC)
    c.alpha_composite(gav)

    # Bright impact shockwave star right at strike contact
    ip.draw_glint(c, (206, 294), 34, 38, color="#fff6fa")
    # Crisp magenta-gold stun stars orbiting high overhead
    ip.draw_arc_band(c, (CX, 166), 120, 134, 195, 345, [ip.GOLD_HI, ip.CRIMSON_HI, ip.LAVENDER], edge=None, edge_width=0)
    for sx, sy, r, col in (
        (124, 214, 30, ip.GOLD_HI),
        (386, 206, 32, ip.CRIMSON_HI),
        (CX, 90, 26, ip.GOLD_LIGHT),
        (158, 122, 20, "#ffd8e8"),
        (354, 126, 20, ip.GOLD_HI),
    ):
        ip.draw_polygon(c, star_pts((sx, sy), r, r, points=4, inner=0.28, deg=12), col, edge=ip.INK, width=4)
    return finish(c, is_buff=False, seed=122, glow_color=ip.CRIMSON_HI, glow_radius=200, rim_color="#ffadc0", rim_strength=0.45)


def paint_bottled_portent_power() -> Image.Image:
    """瓶中预言 / Bottled Portent (Buff): Crystal sphere housing TWO bright faceted violet/sapphire d20 dice."""
    c = ip.new_power_canvas(S)
    ip.draw_rounded_rect(c, (220, 98, 292, 152), 12, [ip.SILVER_HI, ip.ICE_BLUE, ip.SILVER_MID, ip.SILVER_DARK], edge=ip.INK, width=7)
    ip.draw_rounded_rect(c, (204, 128, 308, 160), 10, ip.GOLD_RAMP, start=(204, 128), end=(308, 160), edge=ip.INK, width=7)
    # Taller ornate quatrefoil gold finial stopper
    ip.draw_polygon(c, star_pts((CX, 74), 36, 44, points=4, inner=0.32, deg=0), ip.GOLD_RAMP, edge=ip.INK, width=5)

    R = 148.0
    oy = 290.0
    ip.draw_ellipse(c, (CX - R, oy - R, CX + R, oy + R),
                    ["#f6fbff", "#c4d6f0", "#554c7c", "#261c3d"],
                    radial_center=(CX - 42, oy - 48), radial_radius=R * 1.45, edge=ip.INK, width=9)
    inner_r = R * 0.89
    ip.draw_ellipse(c, (CX - inner_r, oy - inner_r, CX + inner_r, oy + inner_r),
                    ["#8c78d1", "#473782", "#201a42", "#141028"],
                    radial_center=(CX - 18, oy - 24), radial_radius=inner_r * 1.25, edge=ip.GOLD_LIGHT, width=3.5)

    for sx, sy, rx, col in ((170, 224, 9, ip.GOLD_HI), (348, 242, 10, ip.CYAN_GLOW), (CX, 392, 10, ip.GOLD_LIGHT), (188, 366, 7, "#ffffff"), (326, 368, 8, ip.LAVENDER)):
        ip.draw_glint(c, (sx, sy), rx, rx * 1.2, color=col, glow=False)

    # TWO larger brighter faceted d20 dice clearly popping inside at 32px!
    ip.draw_d20_silhouette(c, (200, 286), radius=74, palette=["#f2e6ff", ip.LAVENDER, ip.MAUVE, ip.VIOLET, ip.PLUM], frame_colors=ip.GOLD_RAMP, edge=ip.INK, edge_width=5, label=None, rotation_deg=-18)
    ip.draw_d20_silhouette(c, (316, 304), radius=68, palette=["#e8f6ff", ip.ICE_BLUE, ip.DAWN_BLUE, ip.SAPPHIRE, "#1e2e5c"], frame_colors=ip.GOLD_RAMP, edge=ip.INK, edge_width=5, label=None, rotation_deg=22)

    # Tiny gleaming gold star pip on primary front die + glass specular crescents
    ip.draw_glint(c, (200, 286), 14, 18, color=ip.GOLD_HI, glow=False)
    ip.draw_arc_band(c, (CX, oy), R * 0.72, R * 0.85, 198, 254, ["#ffffff", ip.ICE_BLUE], edge=None, edge_width=0)
    ip.draw_arc_band(c, (CX, oy), R * 0.82, R * 0.90, 26, 78, [ip.GOLD_LIGHT, "#ffffff"], edge=None, edge_width=0)
    ip.draw_arc_band(c, (CX, oy), R * 0.88, R * 1.03, 38, 142, ip.GOLD_RAMP, edge=ip.INK, edge_width=5, grad_start=(128, 340), grad_end=(384, 420))
    ip.draw_glint(c, (176, 212), 20, 24, color="#ffffff")
    ip.draw_glint(c, (CX, 74), 14, 18, color=ip.GOLD_HI)
    return finish(c, is_buff=True, seed=123, glow_color=ip.MAUVE, glow_center=(CX, 282), glow_radius=205)


# --- Registry ---

PAINTERS: dict[str, tuple[Callable[[], Image.Image], bool]] = {
    "dream_perfume_power": (paint_dream_perfume_power, True),
    "blade_ward_power": (paint_blade_ward_power, True),
    "bless_power": (paint_bless_power, True),
    "living_the_unlived_power": (paint_living_the_unlived_power, True),
    "strong_will_power": (paint_strong_will_power, True),
    "braver_this_time_power": (paint_braver_this_time_power, True),
    "death_ward_power": (paint_death_ward_power, True),
    "enchanted_power": (paint_enchanted_power, False),
    "perfume_shield_ac_power": (paint_perfume_shield_ac_power, True),
    "focus_auto_success_power": (paint_focus_auto_success_power, True),
    "twin_blend_power": (paint_twin_blend_power, True),
    "miasma_cloud_power": (paint_miasma_cloud_power, True),
    "feint_power": (paint_feint_power, True),
    "crit_threshold_power": (paint_crit_threshold_power, True),
    "first_meeting_power": (paint_first_meeting_power, True),
    "first_meeting_charge_power": (paint_first_meeting_charge_power, True),
    "timeline_power": (paint_timeline_power, False),
    "save_penalty_power": (paint_save_penalty_power, False),
    "train_disadvantage_power": (paint_train_disadvantage_power, False),
    "quick_perfume_power": (paint_quick_perfume_power, True),
    "evil_sentence_focus_power": (paint_evil_sentence_focus_power, True),
    "sentence_daze_power": (paint_sentence_daze_power, False),
    "bottled_portent_power": (paint_bottled_portent_power, True),
}


def main(argv: Sequence[str] | None = None) -> int:
    args = list(argv if argv is not None else sys.argv[1:])
    sheet_path = DEFAULT_SHEET_PATH
    targets = set(args) if args else set(PAINTERS.keys())

    with MANIFEST_PATH.open("r", encoding="utf-8") as f:
        manifest = json.load(f)
    entries = manifest["power_assignments"]["powers-b"]
    manifest_keys = [e["asset_key"] for e in entries]
    if set(manifest_keys) != set(PAINTERS.keys()):
        missing = set(manifest_keys) - set(PAINTERS.keys())
        extra = set(PAINTERS.keys()) - set(manifest_keys)
        raise RuntimeError(f"Manifest mismatch! missing={missing} extra={extra}")

    paths: list[Path] = []
    labels: list[str] = []
    for entry in entries:
        key = entry["asset_key"]
        out_path = ip.POWERS_DEST / f"{key}.png"
        if key in targets:
            fn, is_buff = PAINTERS[key]
            assert is_buff == entry["is_buff"], f"is_buff mismatch for {key}"
            img = fn()
            out_path = ip.export_power(img, key, size=128, fill_ratio=0.89)
            print(f"exported {key} -> {out_path}")
        paths.append(out_path)
        tag = "B" if entry["is_buff"] else "D"
        labels.append(f"[{tag}] {key}")

    ip.make_contact_sheet(
        paths,
        sheet_path,
        labels=labels,
        bg_colors=("#1c1626", "#ebe2d2"),
        sizes=(128, 48, 32),
        cols=5,
        title="powers-b v3 (LilyNewPowers.cs — 23 icons: 18 Buff / 5 Debuff)",
    )
    print(f"contact sheet -> {sheet_path}")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
