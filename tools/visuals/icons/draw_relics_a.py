"""Paint Lily's first 10 relic icons (batch relics-a) at 1024x1024 master resolution.

Pure procedural painterly craft with Pillow, NumPy, and OpenCV matching Lily's
luxury botanical-occult aesthetic (dark plum ink #211529, champagne gold bevels,
pearl/silver highlights, jewel gradients, specular glints, subtle grain).

Usage:
    python draw_relics_a.py
"""
from __future__ import annotations

import json
import math
import sys
from pathlib import Path
from typing import Sequence

import cv2
import numpy as np
from PIL import Image, ImageDraw, ImageFilter

HERE = Path(__file__).resolve().parent
if str(HERE) not in sys.path:
    sys.path.insert(0, str(HERE))

import icon_painter as ip

SIZE = 1024
CACHE_DIR = ip.CACHE_DIR
ARTIFACT_SHEET = Path(
    r"C:\Users\qhd\.gemini\antigravity\brain\1c2a2356-db0b-4ca0-98ba-700e3ffef9e7\relics_a_sheet.png"
)
MANIFEST_PATH = CACHE_DIR / "manifest.json"


# ---------------------------------------------------------------------------
# Reusable craft helpers for relics-a
# ---------------------------------------------------------------------------

def _clamp_alpha(canvas: Image.Image, threshold: int = 12) -> None:
    arr = np.asarray(canvas).copy()
    arr[arr[..., 3] < threshold] = 0
    canvas.paste(Image.fromarray(arr, "RGBA"), (0, 0))


def _finalize_relic(
    canvas: Image.Image,
    seed: int = 1,
    rim_strength: float = 0.28,
    rim_color: str = "#fff2cb",
    shadow_offset: tuple[int, int] = (14, 18),
    shadow_blur: float = 12.0,
    shadow_opacity: float = 0.30,
    grain_sigma: float = 2.1,
) -> Image.Image:
    _clamp_alpha(canvas, 8)
    ip.add_rim_light(canvas, light_dir=(-0.62, -0.78), color=rim_color, strength=rim_strength, sigma=3.2)
    # Soft tight shadow matching perfumers_notes / perfume_blending_bottle without ballooning bbox.
    ip.add_drop_shadow(canvas, offset=shadow_offset, blur=shadow_blur, color="#12091c", opacity=shadow_opacity)
    _clamp_alpha(canvas, 14)
    ip.add_grain(canvas, sigma=grain_sigma, seed=seed)
    return canvas


def _rot_pt(p: Sequence[float], center: Sequence[float], deg: float) -> tuple[float, float]:
    rad = math.radians(deg)
    c, s = math.cos(rad), math.sin(rad)
    dx, dy = p[0] - center[0], p[1] - center[1]
    return (center[0] + dx * c - dy * s, center[1] + dx * s + dy * c)


def _rot_pts(pts: Sequence[Sequence[float]], center: Sequence[float], deg: float) -> list[tuple[float, float]]:
    return [_rot_pt(p, center, deg) for p in pts]


def _blend_layer(canvas: Image.Image) -> Image.Image:
    return Image.new("RGBA", canvas.size, (0, 0, 0, 0))


def _soft_highlight_blob(
    canvas: Image.Image,
    center: Sequence[float],
    rx: float,
    ry: float,
    color: str | Sequence[int],
    intensity: float = 0.55,
    angle_deg: float = 0.0,
) -> None:
    layer = _blend_layer(canvas)
    pad = int(max(rx, ry) * 2.4) + 8
    patch = Image.new("RGBA", (pad * 2, pad * 2), (0, 0, 0, 0))
    m = ip.ellipse_mask(patch.size, (pad - rx, pad - ry, pad + rx, pad + ry))
    c0 = ip.rgba(color, int(255 * intensity))
    c1 = ip.rgba(color, 0)
    ip.fill_mask_radial(patch, m, [c0, c1], (pad, pad), max(rx, ry), aspect=(rx / max(rx, ry), ry / max(rx, ry)))
    if abs(angle_deg) > 0.1:
        patch = patch.rotate(-angle_deg, resample=Image.Resampling.BICUBIC)
    layer.paste(patch, (int(center[0]) - pad, int(center[1]) - pad), patch)
    canvas.alpha_composite(layer)


def _draw_mini_lily(
    canvas: Image.Image,
    center: Sequence[float],
    radius: float,
    rotation_deg: float = 0.0,
    petal_colors: Sequence[str] | None = None,
    core_color: str = "#ffda6e",
    edge_width: float = 4.5,
) -> None:
    """Paint a plump sculpted 6-petal lily blossom with warm golden heart and stamens."""
    cx, cy = center
    outer_pal = petal_colors or ["#fffdf4", "#f7ecd9", "#dfc4c7", "#8f6579"]
    inner_pal = ["#fffef8", "#fff2d9", "#ebd0c8", "#a87989"]
    # Three back petals
    for i in range(3):
        ang = math.radians(rotation_deg + i * 120 - 30)
        tip = (cx + math.cos(ang) * radius, cy + math.sin(ang) * radius)
        base = (cx + math.cos(ang) * radius * 0.08, cy + math.sin(ang) * radius * 0.08)
        ip.draw_petal(
            canvas, base, tip, width=radius * 0.44, curve=0.06 * (1 if i % 2 == 0 else -1),
            colors=outer_pal, vein_color="#c69698", edge=ip.INK, edge_width=edge_width,
        )
    # Three front petals
    for i in range(3):
        ang = math.radians(rotation_deg + i * 120 + 30)
        tip = (cx + math.cos(ang) * radius * 0.94, cy + math.sin(ang) * radius * 0.94)
        base = (cx + math.cos(ang) * radius * 0.06, cy + math.sin(ang) * radius * 0.06)
        ip.draw_petal(
            canvas, base, tip, width=radius * 0.46, curve=-0.05 * (1 if i % 2 == 0 else -1),
            colors=inner_pal, vein_color="#dfb68c", edge=ip.INK, edge_width=edge_width,
        )
    # Warm golden throat glow
    _soft_highlight_blob(canvas, (cx, cy), radius * 0.34, radius * 0.34, core_color, intensity=0.65)
    # Delicate curved stamens with diamond anthers
    for i in range(5):
        ang = math.radians(rotation_deg + i * 72 - 18)
        sr = radius * (0.36 + 0.06 * (i % 2))
        p0 = (cx, cy)
        p1 = (cx + math.cos(ang + 0.16) * sr * 0.55, cy + math.sin(ang + 0.16) * sr * 0.55)
        p2 = (cx + math.cos(ang) * sr, cy + math.sin(ang) * sr)
        ip.draw_stroke(canvas, ip.bezier_points(p0, p1, p2, steps=16), "#e8aa46", max(1.8, radius * 0.04))
        ar = max(3.5, radius * 0.085)
        ip.draw_ellipse(
            canvas, (p2[0] - ar, p2[1] - ar * 0.75, p2[0] + ar, p2[1] + ar * 0.75),
            ["#fff7c6", "#e08d30", "#7c3f21"], edge=ip.INK, width=max(1.2, edge_width * 0.45),
        )


def _draw_beveled_leaf(
    canvas: Image.Image,
    base: Sequence[float],
    tip: Sequence[float],
    width: float,
    curve: float = 0.08,
    colors: Sequence[str] = ("#b7e0c6", "#64a487", "#356658", "#1f3538"),
    edge_width: float = 5.0,
) -> None:
    b = np.asarray(base, dtype=np.float32)
    t = np.asarray(tip, dtype=np.float32)
    axis = t - b
    L = max(1e-4, float(np.linalg.norm(axis)))
    u = axis / L
    v = np.array([-u[1], u[0]], dtype=np.float32)
    c_off = v * (curve * L)
    mid = b + u * (0.48 * L) + c_off * 0.60

    left = ip.bezier_points(b, b + u * (0.28 * L) + v * width * 0.65 + c_off * 0.4, b + u * (0.72 * L) + v * width * 0.38 + c_off * 0.9, t, steps=24)
    right = ip.bezier_points(t, b + u * (0.72 * L) - v * width * 0.38 + c_off * 0.8, b + u * (0.28 * L) - v * width * 0.62 + c_off * 0.3, b, steps=24)
    vein = ip.bezier_points(b, mid, t, steps=24)
    ip.draw_polygon(canvas, left + right, colors, start=b, end=t, edge=ip.INK, width=edge_width)
    # Lit upper half sheen
    half_lit = left + vein[::-1]
    ip.draw_polygon(canvas, half_lit, [colors[0], colors[1]], start=b, end=t, opacity=0.35)
    # Raised midrib and side veins
    ip.draw_stroke(canvas, vein, "#d9f4d7", max(2.0, width * 0.06), opacity=0.78)
    for k in (0.28, 0.48, 0.68):
        p = b + u * (k * L) + c_off * (k * 0.95)
        for side in (1, -1):
            q = p + u * (0.14 * L) + v * (side * width * 0.34 * (1.15 - k * 0.55))
            ip.draw_stroke(canvas, [p, q], "#d9f4d7", max(1.4, width * 0.03), opacity=0.45)


def _draw_gold_stud(canvas: Image.Image, center: Sequence[float], r: float, silver: bool = False) -> None:
    cx, cy = center
    rim = ip.SILVER_RAMP if silver else ip.GOLD_RAMP
    ip.draw_ellipse(canvas, (cx - r, cy - r, cx + r, cy + r), [ip.INK, "#291c30"], width=0)
    ip.draw_ellipse(canvas, (cx - r * 0.88, cy - r * 0.88, cx + r * 0.88, cy + r * 0.88), rim, start=(cx - r, cy - r), end=(cx + r, cy + r))
    ip.draw_ellipse(canvas, (cx - r * 0.56, cy - r * 0.56, cx + r * 0.56, cy + r * 0.56), ["#fffdf2", rim[1], rim[3]], radial_center=(cx - r * 0.2, cy - r * 0.22), radial_radius=r * 0.9)


def _draw_diamond_gem(
    canvas: Image.Image,
    center: Sequence[float],
    rx: float,
    ry: float,
    palette: Sequence[str],
    frame: Sequence[str] = ip.GOLD_RAMP,
    edge_width: float = 5.0,
    rot_deg: float = 0.0,
) -> None:
    cx, cy = center
    pts = _rot_pts([(cx, cy - ry), (cx + rx, cy), (cx, cy + ry), (cx - rx, cy)], center, rot_deg)
    inner = _rot_pts([(cx, cy - ry * 0.52), (cx + rx * 0.48, cy), (cx, cy + ry * 0.52), (cx - rx * 0.48, cy)], center, rot_deg)
    # Bezel rim
    outer = _rot_pts([(cx, cy - ry * 1.15), (cx + rx * 1.15, cy), (cx, cy + ry * 1.15), (cx - rx * 1.15, cy)], center, rot_deg)
    ip.draw_polygon(canvas, outer, frame, start=outer[0], end=outer[2], edge=ip.INK, width=edge_width)
    # Faceted crown triangles
    for i in range(4):
        j = (i + 1) % 4
        if i == 0:
            fp = [palette[0], palette[1], palette[2]]
        elif i == 3:
            fp = ["#ffffff", palette[0], palette[1]]
        elif i == 1:
            fp = [palette[1], palette[2], palette[-1]]
        else:
            fp = [palette[2], palette[-2] if len(palette) > 2 else palette[-1], palette[-1]]
        ip.draw_polygon(canvas, [pts[i], pts[j], inner[j], inner[i]], fp, start=pts[i], end=inner[j], edge=ip.INK_SOFT, width=max(1.5, edge_width * 0.35))
    # Table face
    ip.draw_polygon(canvas, inner, palette, start=inner[0], end=inner[2], edge=palette[0], width=max(1.5, edge_width * 0.35))
    # Specular glint on table
    ip.draw_polygon(canvas, [inner[3], inner[0], _rot_pt((cx + rx * 0.1, cy - ry * 0.1), center, rot_deg)], "#fffef2", opacity=0.45)


def _draw_swirl_mist_ribbon(
    canvas: Image.Image,
    pts: Sequence[Sequence[float]],
    widths: Sequence[float],
    colors: Sequence[str],
    glow_color: str,
    edge_color: str = ip.INK,
    edge_width: float = 3.0,
    opacity: float = 0.92,
) -> None:
    # Subtle ambient glow behind mist
    glow_l = _blend_layer(canvas)
    ip.draw_ribbon(glow_l, pts, [w * 1.55 for w in widths], glow_color, edge=None, edge_width=0)
    glow_l = glow_l.filter(ImageFilter.GaussianBlur(14))
    arr = np.asarray(glow_l).copy()
    arr[..., 3] = np.clip(arr[..., 3].astype(np.float32) * 0.42 * opacity, 0, 255).astype(np.uint8)
    canvas.alpha_composite(Image.fromarray(arr, "RGBA"))

    rib = _blend_layer(canvas)
    ip.draw_ribbon(rib, pts, widths, colors, edge=edge_color, edge_width=edge_width)
    # Bright center sheen thread
    ip.draw_stroke(rib, pts, "#fffdf0", max(2.2, float(np.mean(widths)) * 0.18), opacity=0.68)
    if opacity < 1.0:
        r_arr = np.asarray(rib).copy()
        r_arr[..., 3] = np.clip(r_arr[..., 3].astype(np.float32) * opacity, 0, 255).astype(np.uint8)
        rib = Image.fromarray(r_arr, "RGBA")
    canvas.alpha_composite(rib)


# ---------------------------------------------------------------------------
# 1. TEXTBOOK (教科书) — Open vintage cloth-bound persuasion handbook
# ---------------------------------------------------------------------------

def draw_textbook() -> Image.Image:
    c = ip.new_relic_canvas(SIZE)
    cx, cy = 510, 505

    # Hanging plum-crimson silk ribbon bookmark tail emerging bottom-left
    rib_pts = ip.catmull_rom_points([(472, 650), (446, 760), (402, 855), (374, 922)], steps=14)
    rib_left = []
    rib_right = []
    for i, (px, py) in enumerate(rib_pts):
        t = i / (len(rib_pts) - 1)
        hw = 28 + 14 * t
        rib_left.append((px - hw, py - hw * 0.12))
        rib_right.append((px + hw, py + hw * 0.12))
    # Swallow-tail notch at tip
    tip_mid = (rib_pts[-1][0] + 6, rib_pts[-1][1] - 42)
    rib_poly = rib_left + [tip_mid] + rib_right[::-1]
    ip.draw_polygon(c, rib_poly, ["#f28593", "#b83b54", "#6e2238", "#3e1425"], start=(470, 645), end=(365, 920), edge=ip.INK, width=9)
    ip.draw_stroke(c, rib_pts, "#ffdfab", 4.5, opacity=0.65)
    ip.draw_stroke(c, [(x + 8, y) for x, y in rib_pts[:len(rib_pts) - 4]], "#ffe6b8", 2.5, opacity=0.45)

    # Outer plum-violet leather cover tilted in dynamic 3/4 view
    cover_pts = [
        (78, 365), (432, 240), (484, 278), (528, 250), (885, 222),
        (955, 610), (546, 770), (482, 742), (434, 785), (122, 690),
    ]
    ip.draw_polygon(c, cover_pts, ["#7a5b94", "#49315e", "#2b1c3b", "#1e122b"], start=(90, 250), end=(940, 740), edge=ip.INK, width=14)
    # Beveled gold trim along bottom/side covers
    ip.draw_stroke(c, [(86, 378), (128, 682), (430, 774)], ip.GOLD_MID, 10)
    ip.draw_stroke(c, [(552, 760), (944, 606), (878, 238)], ip.GOLD_MID, 10)
    # Brass corner protectors
    for corner, a, b in [
        ((78, 365), (156, 336), (92, 438)),
        ((122, 690), (192, 712), (108, 618)),
        ((885, 222), (812, 228), (898, 294)),
        ((955, 610), (878, 640), (940, 535)),
    ]:
        ip.draw_polygon(c, [corner, a, ((a[0] + b[0]) * 0.52, (a[1] + b[1]) * 0.52), b], ip.GOLD_RAMP, start=corner, end=((a[0] + b[0]) / 2, (a[1] + b[1]) / 2), edge=ip.INK, width=5)

    # Thick gilded page block beneath left & right pages
    left_block = [(122, 650), (442, 742), (482, 706), (482, 738), (434, 772), (122, 680)]
    right_block = [(484, 706), (546, 732), (918, 592), (930, 614), (546, 762), (484, 736)]
    ip.draw_polygon(c, left_block, ["#fff0bc", "#d6a04b", "#8a5634"], start=(120, 650), end=(480, 760), edge=ip.INK, width=6)
    ip.draw_polygon(c, right_block, ["#ffeaad", "#c98b3f", "#73422c"], start=(484, 710), end=(920, 610), edge=ip.INK, width=6)
    # Fine horizontal page-layer rulings
    for off in (8, 16, 24):
        ip.draw_stroke(c, [(134, 654 + off), (438, 744 + off)], "#78492e", 2.0, opacity=0.65)
        ip.draw_stroke(c, [(546, 734 + off), (914, 596 + off)], "#663a26", 2.0, opacity=0.65)

    # Lower peeking cream pages (curved thick stack)
    lp_back = ip.bezier_points((108, 342), (242, 268), (390, 232), (484, 290), steps=28)
    lp_back += ip.bezier_points((484, 706), (370, 668), (222, 622), (118, 658), steps=28)
    ip.draw_polygon(c, lp_back, ["#e6d4b7", "#c9b193", "#9b7e6f"], start=(110, 320), end=(484, 700), edge=ip.INK, width=7)

    # Main arching LEFT page (illuminated parchment)
    l_top = ip.bezier_points((126, 318), (274, 224), (402, 210), (486, 286), steps=30)
    l_bot = ip.bezier_points((486, 696), (398, 622), (264, 608), (138, 636), steps=30)
    ip.draw_polygon(c, l_top + l_bot, ["#fffdf5", "#f6ebd4", "#e5d1b4", "#c5a992"], start=(150, 280), end=(486, 680), edge=ip.INK, width=8)

    # Main arching RIGHT page with charming dog-eared curled corner at top-right!
    r_top = ip.bezier_points((486, 286), (578, 198), (702, 168), (826, 198), steps=30)
    # Cut corner before dog-ear fold
    r_right = [(876, 258), (918, 578)]
    r_bot = ip.bezier_points((918, 578), (788, 616), (620, 626), (486, 696), steps=30)
    ip.draw_polygon(c, r_top + r_right + r_bot, ["#fff8e8", "#efe0c4", "#dac0a1", "#b08f7b"], start=(540, 220), end=(910, 580), edge=ip.INK, width=8)

    # Dog-ear curled flap (top-right corner turned forward)
    ear_pts = [(826, 198), (812, 266), (876, 258)]
    ip.draw_polygon(c, [(826, 198), (806, 274), (876, 258)], "#9c7c6d", opacity=0.45)
    ip.draw_polygon(c, ear_pts, ["#fffdf4", "#f2e2c6", "#c9aa8b"], start=(816, 260), end=(870, 200), edge=ip.INK, width=6)

    # Deep spine gutter AO shadow
    gutter = _blend_layer(c)
    ip.draw_ribbon(gutter, [(486, 282), (486, 490), (486, 698)], [24, 52, 34], "#4a2c44", edge=None, edge_width=0)
    gutter = gutter.filter(ImageFilter.GaussianBlur(10))
    arr = np.asarray(gutter).copy()
    arr[..., 3] = np.clip(arr[..., 3].astype(np.float32) * 0.52, 0, 255).astype(np.uint8)
    c.alpha_composite(Image.fromarray(arr, "RGBA"))

    # Illuminated drop-cap box + neat rose/plum persuasion notes on LEFT page
    cap_pts = [(192, 346), (266, 326), (274, 398), (198, 418)]
    ip.draw_polygon(c, cap_pts, ["#d87d98", "#8f3d62", "#4e2240"], start=(192, 340), end=(274, 410), edge=ip.GOLD_MID, width=5)
    ip.draw_text_engraved(c, "C", (232, 372), 48, colors=ip.GOLD_RAMP, bevel_depth=2, stroke_width=1)

    rng = np.random.default_rng(101)
    # Left text lines (ink + rose annotations)
    for row in range(9):
        y = 334 + row * 28
        x0 = 286 if row < 3 else 198
        x1 = 448 - int(rng.integers(6, 36))
        col = "#b84f70" if row in (2, 6) else "#4a3347"
        pts = [(x0, y - 0.14 * (x0 - 200)), ((x0 + x1) * 0.5, y - 0.10 * ((x0 + x1) * 0.5 - 200) + rng.uniform(-3, 3)), (x1, y - 0.04 * (x1 - 200))]
        ip.draw_stroke(c, pts, col, 4.2 if row in (2, 6) else 3.4, opacity=0.78)
    # Subtle rose margin flourish underline on left page
    ip.draw_stroke(c, [(196, 594), (320, 578), (438, 608)], "#b84f70", 3.2, opacity=0.75)
    # Small diamond wax seal dot on left page margin
    ip.draw_ellipse(c, (170, 520, 200, 550), ip.GOLD_RAMP, edge=ip.INK, width=3)

    # Right page: Delicate handwritten lines + pressed golden-ivory lily sprig!
    for row in range(5):
        y = 286 + row * 28
        x0, x1 = 528, 765 - int(rng.integers(10, 48))
        pts = [(x0, y - 0.10 * (x0 - 520)), ((x0 + x1) * 0.5, y - 0.18 * ((x0 + x1) * 0.5 - 520) + rng.uniform(-2, 2)), (x1, y - 0.12 * (x1 - 520))]
        col = "#7e466b" if row == 0 else "#4f374c"
        ip.draw_stroke(c, pts, col, 4.8 if row == 0 else 3.2, opacity=0.75)

    # Marginalia brackets/notes bottom right
    for row in range(3):
        y = 508 + row * 26
        ip.draw_stroke(c, [(532, y), (642 - row * 18, y - 18)], "#b84f70", 3.0, opacity=0.65)

    # Pressed botanical lily sprig pinned diagonally across right page with gold tape!
    stem_pts = ip.bezier_points((642, 570), (696, 496), (724, 412), (762, 336), steps=28)
    ip.draw_ribbon(c, stem_pts, [9, 8, 6.5, 5], ["#5d856f", "#3d5e4e", "#2b3e38"], edge=ip.INK, edge_width=3.5)
    _draw_beveled_leaf(c, (684, 514), (776, 476), width=42, curve=-0.10, colors=["#b7dcc0", "#6da387", "#3a6255"], edge_width=3.5)
    _draw_beveled_leaf(c, (704, 470), (620, 444), width=36, curve=0.12, colors=["#a8d1b5", "#5a9176", "#305249"], edge_width=3.5)
    _draw_mini_lily(c, (766, 344), radius=98, rotation_deg=-24, petal_colors=["#fffef8", "#f9efe0", "#e6c6d4", "#94647d"], edge_width=4.2)
    # Tiny delicate translucent gold ribbon clasp pinning the stem
    clasp = [(664, 518), (710, 502), (718, 526), (672, 542)]
    ip.draw_polygon(c, clasp, ip.GOLD_RAMP, start=clasp[0], end=clasp[2], edge=ip.INK, width=4)

    # Fine gold cover corner flourishes & gilded edge highlights
    ip.draw_stroke(c, [(134, 686), (434, 774)], ip.GOLD_LIGHT, 4.0, opacity=0.75)
    ip.draw_stroke(c, [(552, 760), (940, 608)], ip.GOLD_LIGHT, 4.0, opacity=0.72)

    # Golden ribbon center crease bookmark bead & stitched tail accents
    ip.draw_stroke(c, [(486, 276), (484, 696)], "#cf4c68", 13, opacity=0.94)
    ip.draw_stroke(c, [(484, 276), (482, 696)], "#ffdfb4", 3.8, opacity=0.75)
    ip.draw_ellipse(c, (472, 266, 498, 294), ip.GOLD_RAMP, edge=ip.INK, width=4)

    # Subtle magic glints
    ip.draw_glint(c, (828, 200), 26, 34, "#fffbe1")
    ip.draw_glint(c, (790, 296), 16, 22, "#fff5cc")
    ip.draw_glint(c, (226, 342), 14, 18, "#ffe7a8")
    return _finalize_relic(c, seed=11)


# ---------------------------------------------------------------------------
# 2. ALL IN (神射手) — Brass sniper reticle monocle + crimson diamond + poker chip
# ---------------------------------------------------------------------------

def draw_all_in() -> Image.Image:
    c = ip.new_relic_canvas(SIZE)
    cx, cy = 468, 452

    # Elegant brass-and-plum monocle handle extending down-left
    handle_pts = [(338, 636), (176, 868)]
    ip.draw_ribbon(c, handle_pts, [44, 34], ["#fff2b1", "#c9853b", "#6b3740", "#2f1a33"], edge=ip.INK, edge_width=9)
    # Turned rings along handle
    for t in (0.18, 0.56, 0.86):
        px = handle_pts[0][0] + (handle_pts[1][0] - handle_pts[0][0]) * t
        py = handle_pts[0][1] + (handle_pts[1][1] - handle_pts[0][1]) * t
        _draw_gold_stud(c, (px, py), 24 if t < 0.8 else 30)
    # Deep plum lacquer grip inlay
    ip.draw_ribbon(c, [(296, 696), (218, 808)], [24, 22], ["#8f62a3", "#4c2c5e", "#22142e"], edge=ip.INK, edge_width=4)
    # Chain clasp eyelet
    ip.draw_ellipse(c, (124, 862, 198, 936), ip.GOLD_RAMP, edge=ip.INK, width=7)
    ip.draw_ellipse(c, (144, 882, 178, 916), "#22142e", edge=ip.INK, width=4)

    # Stacked luxury poker chips tucked dynamically at bottom-right in crisp 3/4 perspective
    for idx, (ox, oy, rx, ry, thickness, pal) in enumerate([
        (692, 772, 166, 128, 34, ["#5a4182", "#301e4d", "#180f29"]),
        (724, 718, 162, 124, 34, ["#e0536d", "#94223d", "#451223"]),
    ]):
        # Chip edge thickness cylinder
        side_poly = []
        for i in range(25):
            a = math.pi * i / 24.0
            side_poly.append((ox + math.cos(a) * rx, oy + math.sin(a) * ry))
        for i in range(24, -1, -1):
            a = math.pi * i / 24.0
            side_poly.append((ox + math.cos(a) * rx, oy + thickness + math.sin(a) * ry))
        ip.draw_polygon(c, side_poly, [pal[1], pal[2], "#12091c"], start=(ox - rx, oy + ry * 0.4), end=(ox + rx, oy + ry), edge=ip.INK, width=9)
        # Ivory edge ridge notches along front cylinder
        for a_deg in (22, 56, 90, 124, 158):
            a = math.radians(a_deg)
            nx = ox + math.cos(a) * (rx - 4)
            ny = oy + math.sin(a) * (ry - 2)
            ip.draw_stroke(c, [(nx, ny + 4), (nx, ny + thickness - 4)], "#f2e2c2", 14)
        # Top elliptical chip face
        ip.draw_ellipse(c, (ox - rx, oy - ry, ox + rx, oy + ry), [pal[0], pal[1], pal[2]], radial_center=(ox - 48, oy - 48), radial_radius=rx * 1.4, edge=ip.INK, width=9)
        # Flattened ivory/gold stripes around rim
        for k in range(8):
            a0 = k * 45 + 10
            angs = np.deg2rad(np.linspace(a0, a0 + 20, 10))
            pts = [(ox + math.cos(a) * rx * 0.96, oy + math.sin(a) * ry * 0.96) for a in angs]
            pts += [(ox + math.cos(a) * rx * 0.77, oy + math.sin(a) * ry * 0.77) for a in angs[::-1]]
            ip.draw_polygon(c, pts, ["#fff9dc", "#ecc47b"], start=(ox - rx, oy - ry), end=(ox + rx, oy + ry), edge=ip.INK, width=2.5)
        # Inner gold inlay ring & diamond suit crest
        ip.draw_ellipse(c, (ox - rx * 0.66, oy - ry * 0.66, ox + rx * 0.66, oy + ry * 0.66), ip.GOLD_RAMP, edge=ip.INK, width=4)
        if idx == 1:
            ip.draw_ellipse(c, (ox - rx * 0.56, oy - ry * 0.56, ox + rx * 0.56, oy + ry * 0.56), ["#fffdf0", "#f4e5c8", "#c9a896"], radial_center=(ox - 24, oy - 22), radial_radius=rx * 0.7, edge=ip.INK, width=5)
            _draw_diamond_gem(c, (ox, oy), 36, 36, ip.CRIMSON_RAMP, frame=ip.GOLD_RAMP, edge_width=4)

    # Outer ornate sniper monocle lens housing — layered plum & beveled champagne gold
    r_out = 342
    # Decorative cardinal sight fins protruding beyond bezel
    for ang in (0, 90, 180, 270):
        rad = math.radians(ang)
        u = np.array([math.cos(rad), math.sin(rad)])
        v = np.array([-u[1], u[0]])
        base = np.array([cx, cy]) + u * (r_out - 24)
        tip = np.array([cx, cy]) + u * (r_out + 46)
        fin = [base + v * 34, tip + v * 12, tip - v * 12, base - v * 34]
        ip.draw_polygon(c, fin, ip.GOLD_RAMP, start=base, end=tip, edge=ip.INK, width=8)
        ip.draw_polygon(c, [base + v * 16, tip + v * 4, tip - v * 4, base - v * 16], ["#fff4c4", "#b4693a"], start=base, end=tip)

    # Heavy outer plum-brass frame ring
    ip.draw_arc_band(c, (cx, cy), r_out - 54, r_out, 0, 360, ["#6d4c7f", "#38244a", "#1e122c", "#583f6b"], edge=ip.INK, edge_width=10, grad_start=(cx - r_out, cy - r_out), grad_end=(cx + r_out, cy + r_out))
    # Bright gold beveled outer lip
    ip.draw_arc_band(c, (cx, cy), r_out - 42, r_out - 12, 0, 360, ["#fffce6", "#ffda80", "#c47936", "#fff0ad", "#8c4d33"], edge=ip.INK, edge_width=6, grad_start=(cx - r_out, cy - r_out), grad_end=(cx + r_out, cy + r_out))
    # Fine recessed silver tick ring
    ip.draw_arc_band(c, (cx, cy), r_out - 74, r_out - 52, 0, 360, ip.SILVER_RAMP, edge=ip.INK, edge_width=5, grad_start=(cx - r_out, cy - r_out), grad_end=(cx + r_out, cy + r_out))

    # Tinted sapphire-violet sniper glass interior
    r_glass = r_out - 72
    ip.draw_ellipse(
        c, (cx - r_glass, cy - r_glass, cx + r_glass, cy + r_glass),
        ["#8db0db", "#3d467d", "#241d42", "#140d29"],
        radial_center=(cx - 60, cy - 68), radial_radius=r_glass * 1.4,
        edge=ip.INK, width=7,
    )
    # Warm crimson-amber reticle glow radiating from center
    _soft_highlight_blob(c, (cx, cy), 175, 175, "#ff614d", intensity=0.45)
    _soft_highlight_blob(c, (cx, cy), 84, 84, "#ffe08c", intensity=0.62)

    # Graduated degree ticks around interior rim
    for deg in range(0, 360, 15):
        if deg % 90 == 0:
            continue
        rad = math.radians(deg)
        r0 = r_glass - (34 if deg % 45 == 0 else 18)
        p0 = (cx + math.cos(rad) * r0, cy + math.sin(rad) * r0)
        p1 = (cx + math.cos(rad) * (r_glass - 4), cy + math.sin(rad) * (r_glass - 4))
        ip.draw_stroke(c, [p0, p1], ip.GOLD_LIGHT if deg % 45 == 0 else "#b4c3e0", 5.0 if deg % 45 == 0 else 3.0)

    # Crisp golden rangefinder inner rings
    ip.draw_arc_band(c, (cx, cy), 156, 168, 0, 360, ip.GOLD_RAMP, edge=ip.INK, edge_width=2.5)
    ip.draw_arc_band(c, (cx, cy), 86, 94, 0, 360, ["#fff2b1", "#ff8d63"], edge=None, edge_width=0)

    # Sharp golden crosshair needles slicing inward toward crimson diamond
    for ang in (0, 90, 180, 270):
        rad = math.radians(ang)
        u = np.array([math.cos(rad), math.sin(rad)])
        v = np.array([-u[1], u[0]])
        p0 = np.array([cx, cy]) + u * r_glass
        p1 = np.array([cx, cy]) + u * 54
        needle = [p0 + v * 12, p1, p0 - v * 12]
        ip.draw_polygon(c, needle, ["#fffce6", "#ffcf73", "#c47435"], start=p0, end=p1, edge=ip.INK, width=4.5)
    # Four delicate diagonal bow-sight hairlines
    for ang in (45, 135, 225, 315):
        rad = math.radians(ang)
        p0 = (cx + math.cos(rad) * 168, cy + math.sin(rad) * 168)
        p1 = (cx + math.cos(rad) * 78, cy + math.sin(rad) * 78)
        ip.draw_stroke(c, [p0, p1], "#ffe6a8", 3.5, opacity=0.78)

    # Piercing crimson-gold crosshair diamond core
    _soft_highlight_blob(c, (cx, cy), 98, 98, "#ff6854", intensity=0.55)
    _draw_diamond_gem(c, (cx, cy), 68, 68, ["#ffebe6", "#f54962", "#a31936", "#420e1c"], frame=ip.GOLD_RAMP, edge_width=6.5)

    # Glass specular crescent reflections
    ip.draw_arc_band(c, (cx, cy), r_glass - 42, r_glass - 14, 198, 256, ["#ffffff", "#d4e8ff"], edge=None, edge_width=0, grad_start=(cx - r_glass, cy - r_glass), grad_end=(cx, cy))
    ip.draw_arc_band(c, (cx, cy), r_glass - 30, r_glass - 16, 26, 70, ["#ffe6b3", "#a8d2ff"], edge=None, edge_width=0)

    # Tiny rivet studs around frame
    for deg in (45, 135, 225, 315):
        rad = math.radians(deg)
        _draw_gold_stud(c, (cx + math.cos(rad) * (r_out - 28), cy + math.sin(rad) * (r_out - 28)), 14)

    ip.draw_glint(c, (cx - 165, cy - 165), 34, 42, "#fffce6")
    ip.draw_glint(c, (cx, cy), 28, 28, "#fff2c2", glow=False)
    ip.draw_glint(c, (728, 608), 24, 30, "#fff0bd")
    return _finalize_relic(c, seed=12)


# ---------------------------------------------------------------------------
# 3. TURN SURGE (动作如潮) — Gold hourglass + dawn-blue/amber encore ribbons
# ---------------------------------------------------------------------------

def draw_turn_surge() -> Image.Image:
    c = ip.new_relic_canvas(SIZE)
    cx, cy = 512, 512

    # Back temporal ribbon sweeping behind hourglass (smoothly tapered tails!)
    back_rib = ip.catmull_rom_points([(220, 620), (140, 420), (310, 200), (610, 148), (835, 290)], steps=18)
    _draw_swirl_mist_ribbon(
        c, back_rib, [4, 28, 52, 42, 8],
        ["#8ce0f5", "#4c89d9", "#5c4899", "#2e2059"],
        glow_color="#70b9ff", edge_width=4.5, opacity=0.92,
    )

    # Build rotated hourglass layer for crisp dynamic tilt (-12 deg)
    hg = _blend_layer(c)
    hx, hy = 512, 512

    # Vertical fluted twin gold pillars left & right with cylindrical sheen
    for side in (-1, 1):
        px = hx + side * 204
        ip.draw_ribbon(hg, [(px, 212), (px, 812)], [38, 32, 38], ["#a66031", "#ffda80", "#fffce6", "#b86b35", "#5a2e2c"], start=(px - 19, 512), end=(px + 19, 512), edge=ip.INK, edge_width=8)
        ip.draw_stroke(hg, [(px - 7, 232), (px - 7, 792)], "#fffef2", 4.5, opacity=0.75)
        for ry in (306, 512, 718):
            _draw_gold_stud(hg, (px, ry), 24)

    # Upper & lower glass bulbs (graceful pinched silhouette)
    upper_l = ip.bezier_points((352, 224), (350, 378), (438, 466), (512, 502), steps=28)
    upper_r = ip.bezier_points((512, 502), (586, 466), (674, 378), (672, 224), steps=28)
    lower_l = ip.bezier_points((512, 522), (438, 558), (350, 646), (352, 800), steps=28)
    lower_r = ip.bezier_points((672, 800), (674, 646), (586, 558), (512, 522), steps=28)
    bulb_poly = upper_l + upper_r + [(672, 224)]
    lower_poly = lower_l + [(672, 800)] + lower_r

    # Glass backs
    ip.draw_polygon(hg, bulb_poly, ["#eef7ff", "#98b5df", "#4c437a", "#261d40"], start=(370, 230), end=(655, 500), edge=ip.INK, width=10)
    ip.draw_polygon(hg, lower_poly, ["#d9ecff", "#7b93c9", "#3c3266", "#201736"], start=(370, 520), end=(655, 800), edge=ip.INK, width=10)

    # Glowing amber temporal sand in upper bulb (receding crescent)
    u_mask = ip.poly_mask(hg.size, bulb_poly)
    u_clip = Image.new("L", hg.size, 0)
    ImageDraw.Draw(u_clip).rectangle((320, 360, 700, 520), fill=255)
    u_sand_m = Image.fromarray(np.minimum(np.asarray(u_mask), np.asarray(u_clip)))
    ip.fill_mask_radial(hg, u_sand_m, ["#fffce0", "#ffd166", "#e08735", "#8f3f2a"], (495, 425), 185)
    ip.draw_ellipse(hg, (400, 344, 624, 382), ["#fffbe0", "#f2b14b"], edge="#a1592d", width=3, opacity=0.88)

    # Falling golden spark stream piercing neck
    ip.draw_ribbon(hg, [(512, 488), (512, 708)], [14, 7, 10], ["#fffce6", "#ffd76e", "#f0993e"], edge=None, edge_width=0)
    for dy, r in ((548, 5), (586, 6), (632, 4.5), (674, 7)):
        ip.draw_ellipse(hg, (512 - r, dy - r, 512 + r, dy + r), "#fffce6")

    # Piling luminous dawn-amber & gold sand mound in lower bulb
    mound_pts = ip.bezier_points((362, 796), (434, 692), (492, 660), (512, 650), steps=24)
    mound_pts += ip.bezier_points((512, 650), (532, 660), (590, 692), (662, 796), steps=24)
    ip.draw_polygon(hg, mound_pts, ["#fffbe0", "#ffd56b", "#e89238", "#9e492e"], radial_center=(504, 682), radial_radius=195, edge=ip.INK_SOFT, width=4)
    _soft_highlight_blob(hg, (512, 692), 92, 62, "#ffe68c", intensity=0.68)

    # Specular glass sheen curves
    ip.draw_stroke(hg, ip.bezier_points((386, 260), (382, 360), (442, 444), steps=24), "#ffffff", 16, opacity=0.72)
    ip.draw_stroke(hg, ip.bezier_points((390, 766), (386, 660), (446, 578), steps=24), "#eef8ff", 14, opacity=0.62)
    ip.draw_stroke(hg, ip.bezier_points((638, 266), (638, 344), (602, 408), steps=20), "#ffe9b8", 8, opacity=0.52)

    # Sculpted ornate waist ring clasp
    ip.draw_rounded_rect(hg, (458, 490, 566, 534), 16, ip.GOLD_RAMP, start=(458, 490), end=(566, 534), edge=ip.INK, width=7)
    _draw_diamond_gem(hg, (512, 512), 20, 20, ip.SAPPHIRE_RAMP, frame=ip.GOLD_RAMP, edge_width=3.5)

    # Ornate bevel-tiered top & bottom golden caps with finials
    for y_base, flip in ((204, 1), (820, -1)):
        cap_w = 248
        y0 = y_base - (34 if flip == 1 else 26)
        y1 = y_base + (26 if flip == 1 else 34)
        ip.draw_rounded_rect(hg, (hx - cap_w, y0, hx + cap_w, y1), 16, ["#fffce6", "#ffda80", "#d48e42", "#753d31"], start=(hx - cap_w, y0), end=(hx + cap_w, y1), edge=ip.INK, width=10)
        # Inner plum enamel band
        ip.draw_rounded_rect(hg, (hx - cap_w + 26, y0 + 14, hx + cap_w - 26, y1 - 14), 8, ["#6c4987", "#3a254d", "#1e132b"], start=(hx - cap_w, y0), end=(hx + cap_w, y0), edge=ip.GOLD_LIGHT, width=3)
        # Finial dome
        fy = y0 - 24 if flip == 1 else y1 + 24
        dome = [(hx - 90, y0 if flip == 1 else y1), (hx, fy - 24 * flip), (hx + 90, y0 if flip == 1 else y1)]
        ip.draw_polygon(hg, dome, ip.GOLD_RAMP, start=(hx - 70, fy), end=(hx + 70, fy), edge=ip.INK, width=8)
        _draw_gold_stud(hg, (hx, fy - 12 * flip), 18)

    hg = hg.rotate(13, resample=Image.Resampling.BICUBIC)
    c.alpha_composite(hg)

    # Foreground dynamic encore-arrow ribbons surging past in dawn-blue & honey-gold (tapered tails!)
    front_blue = ip.catmull_rom_points([(138, 668), (320, 770), (620, 725), (848, 520), (835, 320)], steps=20)
    _draw_swirl_mist_ribbon(
        c, front_blue, [4, 42, 56, 46, 22],
        ["#d9f6ff", "#6db4ed", "#3a65b8", "#233569"],
        glow_color="#84cfff", edge_width=5.5, opacity=0.95,
    )
    # Bold gilded arrowhead terminating the encore arc!
    arrow_tip = (836, 250)
    arrow_head = [arrow_tip, (764, 344), (826, 336), (892, 366)]
    ip.draw_polygon(c, arrow_head, ["#fffce6", "#ffd975", "#d17e34"], start=(780, 355), end=arrow_tip, edge=ip.INK, width=8)

    # Secondary golden comet arc wrapping left side
    gold_arc = ip.catmull_rom_points([(808, 724), (550, 868), (242, 790), (156, 560)], steps=18)
    _draw_swirl_mist_ribbon(
        c, gold_arc, [3, 24, 32, 16],
        ["#fffbe6", "#ffd875", "#e8923f", "#9e492e"],
        glow_color="#ffcf6b", edge_width=4.5, opacity=0.92,
    )
    arrow2_tip = (146, 496)
    arrow2 = [arrow2_tip, (112, 594), (162, 574), (218, 594)]
    ip.draw_polygon(c, arrow2, ["#fffce6", "#ffda80", "#c26d35"], start=(190, 588), end=arrow2_tip, edge=ip.INK, width=7)

    ip.draw_glint(c, (836, 250), 34, 42, "#fffce6")
    ip.draw_glint(c, (194, 412), 24, 30, "#c8eeff")
    ip.draw_glint(c, (538, 692), 20, 26, "#fff5c2")
    ip.draw_glint(c, (690, 724), 16, 20, "#fff2bd")
    return _finalize_relic(c, seed=13)


# ---------------------------------------------------------------------------
# 4. SCULPT PERFUME BLENDING (塑形调香) — Faceted alembic with twin silver spouts
# ---------------------------------------------------------------------------

def draw_sculpt_perfume_blending() -> Image.Image:
    c = ip.new_relic_canvas(SIZE)
    cx, cy = 512, 468

    # Parted swirling golden-lavender mist arcs fanning out cleanly AROUND the central white lily crest!
    for side in (-1, 1):
        upper_mist = ip.catmull_rom_points([
            (cx + side * 272, 344),
            (cx + side * 372, 428),
            (cx + side * 356, 616),
            (cx + side * 218, 768),
            (cx + side * 124, 838),
        ], steps=18)
        _draw_swirl_mist_ribbon(
            c, upper_mist, [18, 48, 58, 38, 14],
            ["#fff7cc", "#f0cbff", "#a48be0", "#614796"],
            glow_color="#d3b8ff", edge_width=4.5, opacity=0.88,
        )
        inner_gold = ip.catmull_rom_points([
            (cx + side * 268, 356),
            (cx + side * 320, 494),
            (cx + side * 252, 666),
            (cx + side * 158, 756),
        ], steps=14)
        _draw_swirl_mist_ribbon(
            c, inner_gold, [10, 24, 20, 8],
            ["#fffde6", "#ffda80", "#d48e42"],
            glow_color="#ffe299", edge_width=2.5, opacity=0.82,
        )

    # Graceful curved swan-neck twin silver alembic spouts left & right
    for side in (-1, 1):
        spout = ip.catmull_rom_points([
            (cx + side * 52, 232),
            (cx + side * 168, 178),
            (cx + side * 282, 224),
            (cx + side * 282, 348),
        ], steps=22)
        ip.draw_ribbon(
            c, spout, [28, 32, 24, 18],
            ["#faf9ff", "#c7d4ed", "#7f86ad", "#433863"],
            edge=ip.INK, edge_width=8,
        )
        # Highlight along upper arch of spout
        ip.draw_stroke(c, spout[:len(spout) - 4], "#ffffff", 5.5, opacity=0.85)
        # Flared gold nozzle tip
        tx, ty = cx + side * 282, 352
        ip.draw_polygon(c, [(tx - 24, ty - 16), (tx + 24, ty - 16), (tx + 14, ty + 20), (tx - 14, ty + 20)], ip.GOLD_RAMP, start=(tx - 20, ty), end=(tx + 20, ty), edge=ip.INK, width=6)
        _draw_gold_stud(c, (cx + side * 102, 206), 14)

    # Sculpted ornate alembic base cradle
    base_pts = [(cx - 122, 616), (cx + 122, 616), (cx + 162, 682), (cx - 162, 682)]
    ip.draw_polygon(c, base_pts, ip.GOLD_RAMP, start=(cx - 140, 616), end=(cx + 140, 682), edge=ip.INK, width=8)
    ip.draw_rounded_rect(c, (cx - 140, 650, cx + 140, 678), 10, ["#6d487e", "#3c264f", "#1e122b"], edge=ip.INK, width=5)

    # Faceted crystal alembic diamond-pear body
    hull = [
        (cx, 250), (cx + 138, 344), (cx + 194, 488), (cx + 114, 620),
        (cx - 114, 620), (cx - 194, 488), (cx - 138, 344),
    ]
    ip.draw_polygon(c, hull, ["#f4f8ff", "#aebde3", "#5c4d87", "#2e224a"], radial_center=(cx - 56, 360), radial_radius=290, edge=ip.INK, width=11)

    # Glowing honey-lavender layered liquid clipped inside faceted vessel
    v_mask = ip.poly_mask(c.size, hull)
    v_clip = Image.new("L", c.size, 0)
    ImageDraw.Draw(v_clip).rectangle((cx - 210, 444, cx + 210, 630), fill=255)
    liq_m = Image.fromarray(np.minimum(np.asarray(v_mask), np.asarray(v_clip)))
    ip.fill_mask_linear(c, liq_m, ["#f0d1ff", "#ffdb8a", "#e69648", "#8f435a"], (cx, 444), (cx, 624), opacity=0.94)
    # Bright curved meniscus glow
    ip.draw_ellipse(c, (cx - 166, 428, cx + 166, 464), ["#fffef0", "#f4d7ff"], opacity=0.72)

    # Sharp crystal facet lines across glass hull
    facet_core = [(cx, 308), (cx + 102, 468), (cx, 600), (cx - 102, 468)]
    ip.draw_polygon(c, [(cx, 250), (cx + 138, 344), facet_core[1], facet_core[0]], "#ffffff", opacity=0.14)
    ip.draw_polygon(c, [(cx, 250), (cx - 138, 344), facet_core[3], facet_core[0]], "#fffce6", opacity=0.28)
    for a, b in [
        ((cx, 250), facet_core[0]), (hull[1], facet_core[1]), (hull[2], facet_core[1]),
        (hull[3], facet_core[2]), (hull[4], facet_core[2]), (hull[5], facet_core[3]),
        (hull[6], facet_core[3]), (facet_core[0], facet_core[1]), (facet_core[1], facet_core[2]),
        (facet_core[2], facet_core[3]), (facet_core[3], facet_core[0]),
    ]:
        ip.draw_stroke(c, [a, b], "#fff8ef", 3.6, opacity=0.58)

    # Ornate glass neck & quatrefoil gold crown stopper (seamlessly seated)
    ip.draw_rounded_rect(c, (cx - 56, 212, cx + 56, 276), 14, ip.SILVER_RAMP, start=(cx - 56, 212), end=(cx + 56, 212), edge=ip.INK, width=7)
    ip.draw_rounded_rect(c, (cx - 72, 240, cx + 72, 276), 12, ip.GOLD_RAMP, start=(cx - 72, 240), end=(cx + 72, 240), edge=ip.INK, width=6)
    ip.draw_rounded_rect(c, (cx - 28, 190, cx + 28, 244), 8, ip.GOLD_RAMP, start=(cx - 28, 190), end=(cx + 28, 244), edge=ip.INK, width=5)
    # Quatrefoil finial matching perfume_blending_bottle!
    fin_c = (cx, 152)
    for ang in (0, 90, 180, 270):
        rad = math.radians(ang)
        tip = (fin_c[0] + math.cos(rad) * 76, fin_c[1] + math.sin(rad) * 76)
        ip.draw_petal(c, fin_c, tip, width=42, curve=0.0, colors=ip.GOLD_RAMP, edge=ip.INK, edge_width=6)
    _draw_diamond_gem(c, fin_c, 22, 22, ip.VIOLET_RAMP, frame=ip.GOLD_RAMP, edge_width=4)

    # Specular vertical glass streak & tiny luminous perfume bubbles
    ip.draw_stroke(c, [(cx - 118, 358), (cx - 154, 480), (cx - 98, 590)], "#ffffff", 16, opacity=0.68)
    for bx, by, br in ((cx - 64, 520, 8), (cx + 78, 504, 11), (cx + 42, 560, 6), (cx - 20, 486, 7)):
        ip.draw_ellipse(c, (bx - br, by - br, bx + br, by + br), "#fffbe8", opacity=0.68)

    # Central crisp white lily crest protected INSIDE the parted mist below!
    _soft_highlight_blob(c, (cx, 782), 145, 130, "#fff5db", intensity=0.52)
    _draw_mini_lily(c, (cx, 782), radius=128, rotation_deg=-8, petal_colors=["#fffef8", "#f6ede2", "#dfcad8", "#8f6f8c"], core_color="#ffd66e", edge_width=6.0)

    # Sparkle glints
    ip.draw_glint(c, (cx - 122, 356), 28, 36, "#fffce6")
    ip.draw_glint(c, (cx + 282, 382), 20, 26, "#f7e3ff")
    ip.draw_glint(c, (cx - 282, 382), 20, 26, "#fff2bd")
    ip.draw_glint(c, (cx, 782), 22, 22, "#fffef0", glow=False)
    return _finalize_relic(c, seed=14)


# ---------------------------------------------------------------------------
# 5. DREAMS FROM NETHER YEARS (过往的梦) — Teardrop amethyst stopper locket
# ---------------------------------------------------------------------------

def draw_dreams_from_nether_years() -> Image.Image:
    c = ip.new_relic_canvas(SIZE)
    cx, cy = 512, 548

    # Delicate hanging loop & tiny chain link at apex
    ip.draw_ellipse(c, (470, 96, 554, 180), ip.GOLD_RAMP, edge=ip.INK, width=9)
    ip.draw_ellipse(c, (492, 118, 532, 158), (0, 0, 0, 0), edge=ip.INK, width=0)
    # Clear inside of ring cleanly
    hole = ip.ellipse_mask(c.size, (494, 120, 530, 156))
    arr = np.asarray(c).copy()
    arr[np.asarray(hole) > 128] = 0
    c.paste(Image.fromarray(arr, "RGBA"), (0, 0))

    # Outer ornate teardrop locket gold frame (drawn BEFORE bail so bail crowns the apex!)
    def tear_pts(scale: float = 1.0, y_off: float = 0.0) -> list[tuple[float, float]]:
        pts = []
        steps = 96
        for i in range(steps):
            t = 2 * math.pi * i / steps
            rx = 308 * scale * math.sin(t) * (0.86 - 0.30 * math.cos(t))
            ry = 368 * scale * (-math.cos(t))
            if math.cos(t) > 0:
                rx *= 1.0 - 0.14 * math.cos(t)
            pts.append((cx + rx, cy + ry + y_off))
        return pts

    outer_tear = tear_pts(1.02, 0)
    mid_tear = tear_pts(0.92, 8)
    inner_tear = tear_pts(0.82, 16)

    ip.draw_polygon(c, outer_tear, ["#fffce6", "#ffda80", "#d48e42", "#753c34", "#b4693a"], start=(220, 220), end=(800, 900), edge=ip.INK, width=12)
    ip.draw_polygon(c, mid_tear, ["#9e7bb8", "#4e3369", "#28193b"], start=(260, 280), end=(760, 880), edge=ip.INK, width=7)

    # Hugged gilded filigree shoulder brackets (inked, sculptural, hugging the bezel!)
    for side in (-1, 1):
        scroll = ip.bezier_points((cx + side * 66, 252), (cx + side * 168, 304), (cx + side * 246, 404), (cx + side * 276, 514), steps=28)
        ip.draw_ribbon(c, scroll, [20, 18, 14, 10], ip.GOLD_RAMP, edge=ip.INK, edge_width=5)
        ip.draw_stroke(c, scroll[:20], ip.GOLD_HI, 3.0, opacity=0.72)
        _draw_gold_stud(c, (cx + side * 258, 456), 14)

    # Antique pearl bead accents along outer rim
    for i in range(0, len(outer_tear), 6):
        px, py = outer_tear[i]
        rx = cx + (px - cx) * 0.96
        ry = cy + (py - cy) * 0.96 + 4
        if ry > 275 and ry < 875:
            _draw_gold_stud(c, (rx, ry), 9.5, silver=True)

    # Gilded bail crown collar seating the teardrop apex beneath the hanging loop
    bail_pts = [(452, 232), (480, 168), (544, 168), (572, 232), (602, 272), (422, 272)]
    ip.draw_polygon(c, bail_pts, ip.GOLD_RAMP, start=(440, 166), end=(584, 272), edge=ip.INK, width=9)
    _draw_diamond_gem(c, (512, 224), 24, 28, ["#ffffff", "#e5c8ff", "#9b66cc", "#4b246b"], frame=ip.GOLD_RAMP, edge_width=4.5)

    # Deep twilight-amethyst crystal window inside teardrop
    ip.draw_polygon(c, inner_tear, ["#c9a6f2", "#6e479e", "#36215c", "#1b1136"], radial_center=(cx - 32, cy - 30), radial_radius=340, edge=ip.INK, width=8)
    win_mask = ip.poly_mask(c.size, inner_tear)

    # Inside the locket window: dreamy autumn dusk mist, golden crescent moon, falling maple wisps & lily silhouette
    scene = _blend_layer(c)
    _soft_highlight_blob(scene, (cx + 10, cy + 120), 210, 145, "#f09a59", intensity=0.52)
    _soft_highlight_blob(scene, (cx - 10, cy - 60), 175, 175, "#c59cff", intensity=0.45)

    # Soft misty cloud bands drifting across the bottom
    for y_c, w_c, col in [(690, 240, "#8f62a6"), (745, 220, "#d98b78"), (800, 195, "#4d2f63")]:
        _soft_highlight_blob(scene, (cx, y_c), w_c, 62, col, intensity=0.60)

    # Luminous autumn crescent moon framed nicely inside!
    moon_outer = ip.ellipse_mask(scene.size, (cx - 142, cy - 166, cx + 142, cy + 118))
    moon_cut = ip.ellipse_mask(scene.size, (cx - 76, cy - 196, cx + 178, cy + 78))
    cres_m = Image.fromarray(np.maximum(0, np.asarray(moon_outer, dtype=np.int16) - np.asarray(moon_cut, dtype=np.int16)).astype(np.uint8))
    ip.fill_mask_radial(scene, cres_m, ["#fffef2", "#ffe69e", "#f0a44d"], (cx - 64, cy - 35), 205)
    ip.draw_stroke(scene, ip.bezier_points((cx - 104, cy - 114), (cx - 150, cy + 4), (cx - 24, cy + 104), steps=28), "#fffef2", 5.5, opacity=0.68)

    # Swirling golden-autumn maple/lily petal wisps drifting inside glass
    for (px, py), ang, pal in [
        ((592, 540), -25, ["#ffe7a3", "#f08f49", "#9e3a3c"]),
        ((418, 636), 34, ["#fff0bc", "#e8a056", "#8c3742"]),
        ((570, 694), -48, ["#ffd99e", "#d66b4c", "#732838"]),
        ((476, 466), 18, ["#fff6d9", "#d9a9b8", "#8f5f77"]),
        ((622, 416), 55, ["#ffe5a3", "#f0a651", "#9e493b"]),
    ]:
        tip = _rot_pt((px, py - 46), (px, py), ang)
        ip.draw_petal(scene, (px, py), tip, width=24, curve=0.22, colors=pal, edge=ip.INK_SOFT, edge_width=2.5)

    # Tiny delicate golden sparkle stars inside window
    for sx, sy, sr in [(420, 390, 14), (618, 488, 12), (496, 616, 16), (380, 560, 10), (546, 386, 11)]:
        ip.draw_glint(scene, (sx, sy), sr, sr * 1.25, "#fff7d4")

    # Clip scene inside teardrop window!
    zero = _blend_layer(c)
    c.alpha_composite(Image.composite(scene, zero, win_mask))

    # Glossy crystal glass dome highlights ON TOP of window
    g_hi = _blend_layer(c)
    ip.draw_stroke(g_hi, ip.bezier_points((342, 466), (298, 578), (344, 712), steps=28), "#ffffff", 20, opacity=0.62)
    ip.draw_stroke(g_hi, ip.bezier_points((376, 418), (362, 456), (348, 488), steps=16), "#e8dbff", 10, opacity=0.58)
    ip.draw_stroke(g_hi, ip.bezier_points((680, 540), (702, 650), (636, 766), steps=24), "#ffdba8", 12, opacity=0.45)
    c.alpha_composite(g_hi)

    # Bottom jeweled gold drop finial
    _draw_diamond_gem(c, (cx, 916), 34, 42, ["#fff2fe", "#d89ef5", "#8a4cbd", "#3d1e61"], frame=ip.GOLD_RAMP, edge_width=6)

    ip.draw_glint(c, (346, 450), 30, 38, "#fffce6")
    ip.draw_glint(c, (674, 342), 18, 24, "#ffe6b3")
    ip.draw_glint(c, (512, 916), 16, 20, "#fff2ff", glow=False)
    return _finalize_relic(c, seed=15)


# ---------------------------------------------------------------------------
# 6. GRAPE (葡萄) — Jewel-like translucent twilight grape cluster + vine + leaf
# ---------------------------------------------------------------------------

def draw_grape() -> Image.Image:
    c = ip.new_relic_canvas(SIZE)

    # Woody curling grapevine stem emerging top-right
    stem = ip.catmull_rom_points([(628, 126), (574, 178), (528, 250), (496, 336)], steps=18)
    ip.draw_ribbon(c, stem, [26, 22, 18, 14], ["#c98d59", "#8c523b", "#4f2a29"], edge=ip.INK, edge_width=8)

    # Graceful golden curling vine tendrils
    t_left = ip.bezier_points((530, 228), (344, 148), (206, 226), (258, 304), steps=32)
    t_left += ip.bezier_points((258, 304), (294, 342), (348, 306), (318, 266), steps=20)
    ip.draw_stroke(c, t_left, ip.INK, 18)
    ip.draw_stroke(c, t_left, "#d9a24c", 10)
    ip.draw_stroke(c, t_left[:len(t_left) - 10], "#fff2b1", 3.5)

    t_right = ip.bezier_points((584, 198), (748, 194), (828, 304), (776, 378), steps=30)
    t_right += ip.bezier_points((776, 378), (742, 424), (702, 386), (734, 348), steps=18)
    ip.draw_stroke(c, t_right, ip.INK, 16)
    ip.draw_stroke(c, t_right, "#d9a24c", 9)
    ip.draw_stroke(c, t_right[:len(t_right) - 8], "#fff2b1", 3.2)

    # Back sage-emerald sculpted grape leaf (brighter luminous sunlit rim!)
    def draw_grape_leaf(origin, angle_deg, scale):
        lobes = [
            (-54, 142, 60, -0.14),
            (-26, 194, 72, -0.06),
            (0, 228, 80, 0.0),
            (26, 194, 72, 0.06),
            (54, 142, 60, 0.14),
        ]
        for da, dist, w, crv in lobes:
            ang = math.radians(angle_deg + da)
            tip = (origin[0] + math.cos(ang) * dist * scale, origin[1] + math.sin(ang) * dist * scale)
            _draw_beveled_leaf(
                c, origin, tip, width=w * scale, curve=crv,
                colors=["#dff5cc", "#84c29a", "#468068", "#24423f"], edge_width=6.0,
            )

    draw_grape_leaf((484, 294), -138, 1.08)
    draw_grape_leaf((540, 286), -24, 1.02)

    # Helper for a plump jewel-like translucent twilight grape with inner blush & bounce light
    def draw_berry(bx: float, by: float, r: float, bright: float = 1.0) -> None:
        # Contact AO shadow beneath grape
        _soft_highlight_blob(c, (bx + r * 0.12, by + r * 0.22), r * 1.05, r * 1.02, "#12091c", intensity=0.45)
        if bright > 0.9:
            pal = ["#f5c2e6", "#b86cc4", "#6c3687", "#3a1e59", "#1e1036"]
        elif bright > 0.7:
            pal = ["#dfafe3", "#9b55ad", "#552970", "#2d1647", "#180c2b"]
        else:
            pal = ["#b883c9", "#723a8c", "#3e1d57", "#200f36", "#110821"]
        ip.draw_ellipse(
            c, (bx - r, by - r, bx + r, by + r), pal,
            radial_center=(bx - r * 0.30, by - r * 0.30), radial_radius=r * 1.48,
            edge=ip.INK, width=8.5,
        )
        # Warm rosy translucent subsurface glow on bottom-right!
        _soft_highlight_blob(c, (bx + r * 0.28, by + r * 0.34), r * 0.56, r * 0.44, "#f07ca8", intensity=0.42 * bright, angle_deg=-30)
        # Soft misty bloom patch typical of real grapes
        _soft_highlight_blob(c, (bx + r * 0.08, by - r * 0.14), r * 0.45, r * 0.32, "#e8d9ff", intensity=0.22)
        # Crisp curved specular window reflection top-left
        ip.draw_arc_band(c, (bx, by), r * 0.52, r * 0.72, 198, 256, ["#ffffff", "#f5dfff"], edge=None, edge_width=0, grad_start=(bx - r, by - r), grad_end=(bx, by))
        ip.draw_ellipse(c, (bx - r * 0.46, by - r * 0.56, bx - r * 0.22, by - r * 0.34), "#ffffff", opacity=0.92)
        # Gold-lavender rim bounce bottom-right
        ip.draw_arc_band(c, (bx, by), r * 0.74, r * 0.85, 25, 80, ["#ffd9b3", "#d49eff"], edge=None, edge_width=0)

    # Diagonal graceful grape cluster — back row first, then middle, then plump front hero berries!
    back_row = [
        (336, 404, 72, 0.62), (464, 376, 76, 0.65), (602, 378, 76, 0.65), (710, 424, 68, 0.58),
        (376, 540, 74, 0.66), (656, 550, 72, 0.62),
        (424, 682, 72, 0.66), (596, 684, 70, 0.64),
    ]
    mid_row = [
        (402, 434, 78, 0.84), (538, 422, 82, 0.88), (660, 466, 76, 0.80),
        (466, 578, 80, 0.86), (596, 588, 78, 0.82),
        (514, 718, 78, 0.88),
    ]
    front_row = [
        (372, 478, 74, 0.96),
        (500, 492, 84, 1.0),
        (618, 514, 76, 0.94),
        (456, 636, 74, 0.96),
        (556, 646, 76, 0.98),
        (492, 796, 72, 1.0),
        (548, 868, 56, 0.98),
        (468, 892, 44, 0.96),
    ]
    for grp in (back_row, mid_row, front_row):
        for bx, by, br, brt in grp:
            draw_berry(bx, by, br, brt)

    # Subtle dew droplet glints on hero berries & leaf tip
    ip.draw_glint(c, (472, 456), 24, 30, "#fffce6")
    ip.draw_glint(c, (592, 480), 16, 22, "#ffe6f5")
    ip.draw_glint(c, (466, 780), 20, 26, "#fff5db")
    ip.draw_glint(c, (318, 222), 18, 24, "#e6ffdf")
    return _finalize_relic(c, seed=16)


# ---------------------------------------------------------------------------
# 7. BEWILDERMENT (困惑术) — Hypnotic double-spiral violet blossom crystal
# ---------------------------------------------------------------------------

def draw_bewilderment() -> Image.Image:
    c = ip.new_relic_canvas(SIZE)
    cx, cy = 512, 512

    # Outer dizzying mauve-rose & champagne aura glow
    ip.add_glow_circle(c, (cx, cy), 410, "#9c63db", intensity=0.38, behind=True)
    ip.add_glow_circle(c, (cx, cy), 255, "#f29ec0", intensity=0.32, behind=False)

    # Closed seamless tilted iridescent orbital ellipse (zero butt-seam breaks!)
    orb_pts = []
    for i in range(96):
        a = 2 * math.pi * i / 96
        p = (cx + math.cos(a) * 384, cy + math.sin(a) * 144)
        orb_pts.append(_rot_pt(p, (cx, cy), -24))
    orb_full = _blend_layer(c)
    ip.draw_stroke(orb_full, orb_pts, ip.INK, 26, closed=True)
    ip.draw_stroke(orb_full, orb_pts, "#9e70d6", 16, closed=True)
    ip.draw_stroke(orb_full, orb_pts, "#f2b8e4", 10, closed=True)
    ip.draw_stroke(orb_full, orb_pts, "#fffce6", 4.0, closed=True)
    # Build smooth front half-plane mask split along the ellipse's major axis so the
    # front/back overlap transitions identically pixel-for-pixel with ZERO seam!
    ax_p0 = _rot_pt((cx - 520, cy), (cx, cy), -24)
    ax_p1 = _rot_pt((cx + 520, cy), (cx, cy), -24)
    ax_p2 = _rot_pt((cx + 520, cy + 480), (cx, cy), -24)
    ax_p3 = _rot_pt((cx - 520, cy + 480), (cx, cy), -24)
    front_orb_mask = ip.poly_mask(c.size, [ax_p0, ax_p1, ax_p2, ax_p3])
    # Top half stays BEHIND the petals & crystal:
    back_orb_mask = Image.fromarray(255 - np.asarray(front_orb_mask))
    zero = _blend_layer(c)
    c.alpha_composite(Image.composite(orb_full, zero, back_orb_mask))

    # Swirling iridescent lotus crystal petals radiating behind diamond core (darker plum-violet for strong value hierarchy!)
    for k in range(8):
        ang = math.radians(k * 45 + 12)
        tip = (cx + math.cos(ang) * 320, cy + math.sin(ang) * 320)
        base = (cx + math.cos(ang) * 86, cy + math.sin(ang) * 86)
        pal = (
            ["#c98ce0", "#763ea6", "#421e66", "#22103a"] if k % 2 == 0
            else ["#d989ab", "#85386c", "#471c45", "#240e29"]
        )
        ip.draw_petal(c, base, tip, width=104, curve=0.22, colors=pal, vein_color="#e8c2ff", edge=ip.INK, edge_width=8)

    # Central dramatic double-spiral hypnotic perfume ribbons winding inward (tapered razor-sharp wispy tips!)
    for phase in (0.0, math.pi):
        pts = []
        ws = []
        for i in range(60):
            t = i / 59.0
            rad = 368 * (1.0 - t * 0.85)
            a = phase + t * math.pi * 2.55
            pts.append((cx + math.cos(a) * rad, cy + math.sin(a) * rad * 0.96))
            ws.append(1.5 + 38.0 * (math.sin(t * math.pi) ** 0.72))
        pal = (
            ["#fffce6", "#f7a8d4", "#a864db", "#4c247a"] if phase == 0.0
            else ["#fff8db", "#ffd480", "#d47db8", "#592b75"]
        )
        _draw_swirl_mist_ribbon(c, pts, ws, pal, glow_color="#e09eff", edge_width=4.0, opacity=0.94)

    # Faceted violet-diamond crystal heart at center
    _draw_diamond_gem(
        c, (cx, cy), 134, 178,
        ["#fff5ff", "#e0abff", "#9b56cf", "#51267d", "#261242"],
        frame=ip.GOLD_RAMP, edge_width=9, rot_deg=-8,
    )
    # Hypnotic concentric spiral eye etched inside the crystal table!
    eye_sp = []
    for i in range(44):
        t = i / 43.0
        r = 6 + t * 56
        a = t * math.pi * 4.2
        eye_sp.append((cx + math.cos(a) * r, cy + math.sin(a) * r * 1.15))
    ip.draw_stroke(c, eye_sp, "#fff2c2", 5.5, opacity=0.92)
    ip.draw_ellipse(c, (cx - 12, cy - 12, cx + 12, cy + 12), "#fffdf0")

    # Front half of the exact same closed seamless orbital ellipse (passes cleanly over lower petals!)
    # Draw strictly across the left-to-right arc outside the crystal center, OR cleanly over front.
    c.alpha_composite(Image.composite(orb_full, zero, front_orb_mask))

    # Dizzying star sparkle bursts orbiting around
    for sx, sy, sr in [(226, 290, 32), (806, 286, 28), (242, 742, 24), (770, 728, 34), (512, 168, 22)]:
        ip.draw_glint(c, (sx, sy), sr, sr * 1.25, "#fff7df")
    return _finalize_relic(c, seed=17, rim_color="#f7dcff")


# ---------------------------------------------------------------------------
# 8. WALL OF HEART (心之壁) — Ivory marble & gold heraldic heart bastion shield
# ---------------------------------------------------------------------------

def draw_wall_of_heart() -> Image.Image:
    c = ip.new_relic_canvas(SIZE)
    cx, cy = 512, 518

    def heart_shield(scale_x: float, scale_y: float, y_off: float = 0.0) -> list[tuple[float, float]]:
        pts = []
        left_lobe = ip.bezier_points((cx, 250 - y_off * 0.4 + (1 - scale_y) * 260), (cx - 110 * scale_x, 128 * scale_y + (1 - scale_y) * 320), (cx - 368 * scale_x, 160 * scale_y + (1 - scale_y) * 320), (cx - 356 * scale_x, 422 * scale_y + (1 - scale_y) * 220), steps=28)
        left_keel = ip.bezier_points(left_lobe[-1], (cx - 344 * scale_x, 650 * scale_y + (1 - scale_y) * 200), (cx - 140 * scale_x, 804 * scale_y + (1 - scale_y) * 140), (cx, 912 * scale_y + (1 - scale_y) * 100), steps=28)
        right_keel = ip.bezier_points((cx, 912 * scale_y + (1 - scale_y) * 100), (cx + 140 * scale_x, 804 * scale_y + (1 - scale_y) * 140), (cx + 344 * scale_x, 650 * scale_y + (1 - scale_y) * 200), (cx + 356 * scale_x, 422 * scale_y + (1 - scale_y) * 220), steps=28)
        right_lobe = ip.bezier_points(right_keel[-1], (cx + 368 * scale_x, 160 * scale_y + (1 - scale_y) * 320), (cx + 110 * scale_x, 128 * scale_y + (1 - scale_y) * 320), left_lobe[0], steps=28)
        pts.extend(left_lobe + left_keel[1:] + right_keel[1:] + right_lobe[1:])
        return pts

    # Small sculpted fortress crenellation crown perched at top cleft
    crown = [
        (cx - 88, 250), (cx - 76, 152), (cx - 34, 152), (cx - 28, 184),
        (cx - 18, 122), (cx + 18, 122), (cx + 28, 184), (cx + 34, 152),
        (cx + 76, 152), (cx + 88, 250),
    ]
    ip.draw_polygon(c, crown, ip.GOLD_RAMP, start=(cx - 80, 122), end=(cx + 80, 250), edge=ip.INK, width=9)
    # Recessed dark fortress slit embrasure & sapphire crown rivet
    ip.draw_rounded_rect(c, (cx - 8, 150, cx + 8, 194), 4, "#2d1a38", edge=ip.INK, width=2)
    _draw_diamond_gem(c, (cx, 224), 16, 18, ip.SAPPHIRE_RAMP, frame=ip.GOLD_RAMP, edge_width=3)

    # Outer heavy champagne-gold heraldic shield rim
    outer = heart_shield(1.0, 1.0)
    ip.draw_polygon(c, outer, ["#fffce6", "#ffda80", "#c98039", "#6e3830", "#b87039"], start=(180, 180), end=(840, 880), edge=ip.INK, width=14)

    # Subtle recessed plum-bronze shadow frame
    mid = [(cx + (px - cx) * 0.89, cy + (py - cy) * 0.89 + 4) for px, py in outer]
    ip.draw_polygon(c, mid, ["#664a5c", "#3a293f", "#241830"], start=(220, 220), end=(800, 860), edge=ip.INK, width=7)

    # Sculpted ivory-marble faceted heart plates (left lit bright, right cool blue-marble shaded!)
    inner = [(cx + (px - cx) * 0.83, cy + (py - cy) * 0.83 + 6) for px, py in outer]
    ip.draw_polygon(c, inner, ["#fffef8", "#f4ebdc", "#dfd2c8", "#b3a5b0"], start=(240, 220), end=(790, 820), edge=ip.INK, width=7)

    # 3D monumental split bevel — deeper warm-ivory vs cool slate-lavender planes!
    inner_m = ip.poly_mask(c.size, inner)
    right_clip = Image.new("L", c.size, 0)
    ImageDraw.Draw(right_clip).rectangle((cx, 0, SIZE, SIZE), fill=255)
    r_m = Image.fromarray(np.minimum(np.asarray(inner_m), np.asarray(right_clip)))
    ip.fill_mask_linear(c, r_m, ["#cfc7de", "#998fae", "#6b5f82"], (cx, 250), (800, 820), opacity=0.72)
    # Soft sunlit upper-left bevel sheen
    top_l = Image.new("L", c.size, 0)
    ImageDraw.Draw(top_l).polygon([(cx, 260), (220, 280), (220, 490), (cx, 490)], fill=255)
    tl_m = Image.fromarray(np.minimum(np.asarray(inner_m), np.asarray(top_l)))
    ip.fill_mask_linear(c, tl_m, ["#ffffff", "#fff6e6"], (240, 240), (cx, 490), opacity=0.35)

    # Subtle marble veins sweeping across stone plates
    for vein in [
        ip.bezier_points((286, 336), (344, 412), (382, 488), (470, 520), steps=20),
        ip.bezier_points((298, 560), (366, 616), (422, 690), (490, 760), steps=20),
        ip.bezier_points((726, 376), (664, 456), (620, 512), (558, 540), steps=20),
        ip.bezier_points((696, 588), (642, 650), (588, 708), (528, 774), steps=20),
    ]:
        ip.draw_stroke(c, vein, "#8d8299", 3.8, opacity=0.42)

    # Raised architectural gold filigree spine, crossbars & symmetrical Gothic heart ribs,
    # clipped STRICTLY to inner_m so every single rib seats flush into the outer gold bezel!
    ribs = _blend_layer(c)
    # Subtle inner rim ambient shadow bevel so marble reads deeply recessed inside the gold frame
    ip.draw_stroke(ribs, inner, "#3a2542", 26, closed=True, opacity=0.35)
    # Central vertical spine & horizontal bastion bar extending PAST bezel edge (clipped flush!)
    ip.draw_ribbon(ribs, [(cx, 220), (cx, 895)], [30, 34, 30, 24], ip.GOLD_RAMP, edge=ip.INK, edge_width=6.5)
    ip.draw_ribbon(ribs, [(180, 488), (cx, 496), (844, 488)], [24, 32, 24], ip.GOLD_RAMP, edge=ip.INK, edge_width=6.5)
    # Symmetrical sculpted Gothic heart buttress arches curving flush from top lobe rim to keel rim
    for side in (-1, 1):
        arch = ip.bezier_points((cx + side * 214, 195), (cx + side * 260, 412), (cx + side * 194, 650), (cx, 840), steps=32)
        ip.draw_stroke(ribs, arch, ip.INK, 18)
        ip.draw_stroke(ribs, arch, ip.GOLD_MID, 11)
        ip.draw_stroke(ribs, arch, ip.GOLD_HI, 3.2)
    # Cast soft drop shadow from forged gold ribs onto the marble plates below!
    rib_sh = ribs.getchannel("A").filter(ImageFilter.GaussianBlur(7))
    sh_layer = _blend_layer(c)
    sh_solid = Image.new("RGBA", c.size, ip.rgba("#2a1936", 110))
    sh_layer.paste(Image.composite(sh_solid, _blend_layer(c), rib_sh), (6, 8))
    zero = _blend_layer(c)
    c.alpha_composite(Image.composite(sh_layer, zero, inner_m))
    c.alpha_composite(Image.composite(ribs, zero, inner_m))
    # Crisp dark plum inner bezel seam framing all flush-seated ribs
    ip.draw_stroke(c, inner, ip.INK, 8, closed=True)
    # Ornamental corner clasp rivets where the horizontal crossbar meets the outer gold rim
    _draw_gold_stud(c, (226, 488), 16)
    _draw_gold_stud(c, (798, 488), 16)

    # Studded gold rivets along outer bezel
    for i in range(0, len(outer), 9):
        px, py = outer[i]
        rx = cx + (px - cx) * 0.945
        ry = cy + (py - cy) * 0.945
        _draw_gold_stud(c, (rx, ry), 13)

    # Recessed soft dawn-blue inner heart-gem core (+3 AC magic ward!)
    _soft_highlight_blob(c, (cx, 492), 148, 142, "#8fd3ff", intensity=0.52)
    core_frame = [(cx, 378), (cx + 108, 490), (cx, 616), (cx - 108, 490)]
    ip.draw_polygon(c, core_frame, ip.GOLD_RAMP, start=(cx - 108, 378), end=(cx + 108, 616), edge=ip.INK, width=8)
    _draw_diamond_gem(
        c, (cx, 494), 76, 86,
        ["#e8f8ff", "#88c2f5", "#3c68ba", "#203369", "#131c3d"],
        frame=ip.GOLD_RAMP, edge_width=6,
    )
    # Subtle stylized white lily cross inscribed in core gleam
    ip.draw_glint(c, (cx, 494), 38, 48, "#fffef8", glow=False)
    ip.draw_glint(c, (318, 300), 28, 36, "#fffce6")
    ip.draw_glint(c, (cx, 134), 22, 28, "#fff2bd")
    return _finalize_relic(c, seed=18, rim_color="#e8f5ff")


# ---------------------------------------------------------------------------
# 9. GATE OF HEART (心之门) — Gothic archway ajar + sapphire light + 3 d20 pips
# ---------------------------------------------------------------------------

def draw_gate_of_heart() -> Image.Image:
    c = ip.new_relic_canvas(SIZE)
    cx, cy = 512, 520

    # Inner pointed Gothic doorway arch shape
    def arch_poly(half_w: float, top_y: float, spring_y: float, bot_y: float) -> list[tuple[float, float]]:
        left = ip.bezier_points((cx, top_y), (cx - half_w * 0.62, top_y + (spring_y - top_y) * 0.25), (cx - half_w, spring_y - (spring_y - top_y) * 0.22), (cx - half_w, spring_y), steps=24)
        right = ip.bezier_points((cx + half_w, spring_y), (cx + half_w, spring_y - (spring_y - top_y) * 0.22), (cx + half_w * 0.62, top_y + (spring_y - top_y) * 0.25), (cx, top_y), steps=24)
        return left + [(cx - half_w, bot_y), (cx + half_w, bot_y)] + right

    # Blazing sapphire-gold destiny light glowing from INSIDE the ajar gateway
    door_inner = arch_poly(222, 200, 448, 868)
    ip.draw_polygon(c, door_inner, ["#fffdf0", "#a6e0ff", "#4979d1", "#202e63"], radial_center=(cx, 540), radial_radius=340, edge=ip.INK, width=6)
    _soft_highlight_blob(c, (cx, 560), 175, 290, "#fff2bd", intensity=0.58)

    # Radiating light beams fanning outward through doorway crack
    beams = _blend_layer(c)
    for dx0, dx1 in [(-55, -165), (0, -30), (50, 155)]:
        bpoly = [(cx + dx0 * 0.25, 420), (cx + dx1, 868), (cx + dx1 + 56, 868), (cx + dx0 * 0.25 + 24, 420)]
        ip.draw_polygon(beams, bpoly, ["#fffce6", "#9fe3f0"], start=(cx, 420), end=(cx, 868), opacity=0.35)
    zero = _blend_layer(c)
    c.alpha_composite(Image.composite(beams, zero, ip.poly_mask(c.size, door_inner)))

    # Stone & dark plum outer Gothic arch frame masonry
    outer_arch = arch_poly(302, 118, 428, 876)
    m_out = ip.poly_mask(c.size, outer_arch)
    m_in = ip.poly_mask(c.size, door_inner)
    frame_m = Image.fromarray(np.maximum(0, np.asarray(m_out, dtype=np.int16) - np.asarray(m_in, dtype=np.int16)).astype(np.uint8))
    ip.draw_stroke(c, outer_arch, ip.INK, 20, closed=True)
    ip.fill_mask_linear(c, frame_m, ["#7c6996", "#44345c", "#261b38", "#170f26"], (240, 140), (800, 860))
    # Beveled golden inner archway molding
    ip.draw_stroke(c, door_inner, ip.GOLD, 12, closed=True)
    ip.draw_stroke(c, door_inner, ip.GOLD_HI, 4, closed=True)
    # Gothic voussoir stone joints & gold studs
    for k in range(1, 7):
        t = k / 7.0
        for side in (-1, 1):
            p = door_inner[int(t * 23)] if side < 0 else door_inner[26 + int((1 - t) * 23)]
            q = outer_arch[int(t * 23)] if side < 0 else outer_arch[26 + int((1 - t) * 23)]
            ip.draw_stroke(c, [p, q], ip.INK, 4.5, opacity=0.65)
            _draw_gold_stud(c, ((p[0] + q[0]) * 0.5, (p[1] + q[1]) * 0.5), 9)

    # Tall stepped pedestal base threshold
    ip.draw_rounded_rect(c, (190, 846, 834, 898), 10, ["#8e73a3", "#4c3963", "#241838"], start=(190, 846), end=(834, 898), edge=ip.INK, width=9)
    ip.draw_rounded_rect(c, (220, 832, 804, 858), 6, ip.GOLD_RAMP, start=(220, 832), end=(804, 858), edge=ip.INK, width=5)

    # Apex Gothic spire finial crest above arch
    spire = [(cx - 46, 178), (cx, 66), (cx + 46, 178), (cx, 206)]
    ip.draw_polygon(c, spire, ip.GOLD_RAMP, start=(cx - 40, 66), end=(cx + 40, 206), edge=ip.INK, width=8)
    _draw_diamond_gem(c, (cx, 152), 18, 22, ip.SAPPHIRE_RAMP, frame=ip.GOLD_RAMP, edge_width=3.5)

    # Twin wrought-iron & gold double gate doors swung ajar!
    for side in (-1, 1):
        hinge_x = cx + side * 218
        inner_x = cx + side * 66  # ajar gap in middle!
        y_top_h = 446
        y_top_i = 294
        y_bot_h = 840
        y_bot_i = 816
        # Door panel outline
        d_pts = [(hinge_x, y_top_h), (inner_x, y_top_i + 26), (inner_x, y_bot_i), (hinge_x, y_bot_h)]
        # Semi-dark silhouette iron frame
        ip.draw_stroke(c, d_pts, ip.INK, 22, closed=True)
        ip.draw_stroke(c, d_pts, "#3a324f", 12, closed=True)
        ip.draw_stroke(c, [(hinge_x, y_top_h), (inner_x, y_top_i + 26)], ip.GOLD, 5.5)
        # Vertical iron spears
        for f in (0.28, 0.56, 0.80):
            bx = hinge_x + (inner_x - hinge_x) * f
            bt = y_top_h + (y_top_i + 26 - y_top_h) * f
            bb = y_bot_h + (y_bot_i - y_bot_h) * f
            ip.draw_stroke(c, [(bx, bt - 18), (bx, bb)], ip.INK, 14)
            ip.draw_stroke(c, [(bx, bt - 18), (bx, bb)], "#635a80", 7)
            ip.draw_polygon(c, [(bx, bt - 34), (bx + 9, bt - 8), (bx, bt + 6), (bx - 9, bt - 8)], ip.GOLD_RAMP, edge=ip.INK, width=2.5)
        # Ornate gold S-scroll heart grille across door
        sc1 = ip.bezier_points((hinge_x, 560), (hinge_x + side * -60, 480), (inner_x - side * -20, 560), (inner_x, 474), steps=22)
        sc2 = ip.bezier_points((hinge_x, 700), (hinge_x + side * -55, 620), (inner_x - side * -20, 740), (inner_x, 650), steps=22)
        for sc in (sc1, sc2):
            ip.draw_stroke(c, sc, ip.INK, 13)
            ip.draw_stroke(c, sc, ip.GOLD, 7)
            ip.draw_stroke(c, sc, ip.GOLD_HI, 2.2)
        # Horizontal crossbar
        ip.draw_stroke(c, [(hinge_x, 636), (inner_x, 616)], ip.INK, 15)
        ip.draw_stroke(c, [(hinge_x, 636), (inner_x, 616)], ip.GOLD_MID, 8)
        # Bright golden door handle ring near center gap
        ip.draw_ellipse(c, (inner_x - 16 - side * 14, 594, inner_x + 16 - side * 14, 626), ip.GOLD_RAMP, edge=ip.INK, width=4)

    # Three crisp orbiting glowing d20 diamond pips floating around the gate (marks 3 dice!)
    pips = [
        (216, 366, 76, -14, ip.VIOLET_RAMP),
        (808, 356, 74, 16, ip.SAPPHIRE_RAMP),
        (512, 650, 78, 0, ["#fff2b1", "#ffaa5c", "#c95b48", "#5e2238", "#2d112b"]),
    ]
    # Soft stardust aura linking the three dice pips without hard line clutter
    orbit = ip.catmull_rom_points([(216, 366), (344, 560), (512, 650), (684, 548), (808, 356)], steps=20)
    _draw_swirl_mist_ribbon(c, orbit, [6, 12, 16, 12, 6], ["#fffbe6", "#9be2ff", "#ffda80"], glow_color="#9be2ff", edge_width=0, opacity=0.58)
    for px, py, pr, rot, pal in pips:
        ip.add_glow_circle(c, (px, py), pr * 1.45, "#a8e6ff" if pal is ip.SAPPHIRE_RAMP else "#ffda80", intensity=0.52, behind=False)
        ip.draw_d20_silhouette(c, (px, py), pr, palette=pal, frame_colors=ip.GOLD_RAMP, edge=ip.INK, edge_width=6, rotation_deg=rot)
        ip.draw_glint(c, (px - pr * 0.35, py - pr * 0.4), pr * 0.28, pr * 0.34, "#fffce6")

    ip.draw_glint(c, (cx, 330), 34, 44, "#fffce6")
    return _finalize_relic(c, seed=19, rim_color="#d6f0ff")


# ---------------------------------------------------------------------------
# 10. GARDEN IN HEART (心中的花园) — Glass conservatory cloche + lilies & cedar
# ---------------------------------------------------------------------------

def draw_garden_in_heart() -> Image.Image:
    c = ip.new_relic_canvas(SIZE)
    cx = 512

    # Base velvet-slate mossy earth mound sitting atop the brass cloche pedestal
    mound = ip.bezier_points((218, 728), (330, 622), (694, 622), (806, 728), steps=32)
    mound += [(806, 760), (218, 760)]

    # Glass dome interior silhouette (razor-clean upper dome with no rectangular halo!)
    def cloche_pts(pad: float = 0.0) -> list[tuple[float, float]]:
        hw = 298 - pad
        top = 204 + pad
        spring = 490
        bot = 742 - pad * 0.4
        arc = []
        for i in range(49):
            a = math.pi + math.pi * i / 48.0
            arc.append((cx + math.cos(a) * hw, spring + math.sin(a) * (spring - top)))
        return arc + [(cx + hw, bot), (cx - hw, bot)]

    dome_poly = cloche_pts(0.0)
    # Dark starry sanctuary backdrop inside lower half so white lilies POP luminously!
    ip.draw_polygon(c, dome_poly, ["#7492bd", "#3a456e", "#22243f", "#18242e"], radial_center=(cx, 480), radial_radius=340, edge=ip.INK, width=10)
    dome_m = ip.poly_mask(c.size, dome_poly)

    interior = _blend_layer(c)
    _soft_highlight_blob(interior, (cx, 470), 230, 210, "#ffdff0", intensity=0.35)
    _soft_highlight_blob(interior, (cx, 600), 260, 120, "#8ee0b5", intensity=0.32)

    # Lush emerald cedar & fern fronds fanning inside glass!
    fronds = [
        ((390, 690), (264, 520), 68, -0.14),
        ((430, 690), (308, 430), 64, -0.10),
        ((620, 690), (748, 522), 68, 0.14),
        ((580, 690), (702, 424), 66, 0.10),
        ((508, 700), (470, 344), 62, -0.04),
        ((522, 700), (590, 356), 58, 0.05),
    ]
    for b, t, w, crv in fronds:
        _draw_beveled_leaf(interior, b, t, width=w, curve=crv, colors=["#b7e8c9", "#5ca883", "#2b6150", "#173030"], edge_width=4.5)

    # Mossy garden soil bed at bottom of cloche
    ip.draw_polygon(interior, mound, ["#78b087", "#3f7059", "#244038", "#162624"], start=(cx, 622), end=(cx, 756), edge=ip.INK, width=6)

    # Graceful curving dark-plum lily stems
    for spts in [
        ip.bezier_points((476, 676), (434, 588), (386, 514), steps=20),
        ip.bezier_points((512, 686), (510, 560), (512, 420), steps=20),
        ip.bezier_points((552, 680), (592, 594), (642, 524), steps=20),
    ]:
        ip.draw_ribbon(interior, spts, [12, 9, 7], ["#6e4b73", "#3d2647", "#21142b"], edge=ip.INK, edge_width=3)

    # Three blooming luminous blush-pink & pure-white lilies inside conservatory!
    _draw_mini_lily(interior, (370, 534), radius=116, rotation_deg=-26, petal_colors=["#fff7fa", "#fad4e2", "#de89a8", "#823d5e"], core_color="#ffdc7a", edge_width=4.8)
    _draw_mini_lily(interior, (654, 536), radius=114, rotation_deg=24, petal_colors=["#fff7fa", "#f8d0e0", "#d984a4", "#7e3b5c"], core_color="#ffdc7a", edge_width=4.8)
    _draw_mini_lily(interior, (512, 398), radius=146, rotation_deg=-6, petal_colors=["#fffef9", "#faf2e6", "#edd7e2", "#8f6982"], core_color="#ffe280", edge_width=5.4)

    # Warm golden pollen motes floating inside sanctuary
    for sx, sy, sr in [(370, 344, 14), (656, 356, 12), (438, 286, 10), (586, 304, 11), (512, 580, 12)]:
        ip.draw_glint(interior, (sx, sy), sr, sr * 1.25, "#fff7c9")

    zero = _blend_layer(c)
    c.alpha_composite(Image.composite(interior, zero, dome_m))

    # Curved beveled gold conservatory dome ribs pushed wide so lilies take center stage!
    for rib_x in (-214, 214):
        rib_pts = ip.bezier_points((cx, 204), (cx + rib_x * 1.18, 302), (cx + rib_x * 1.14, 504), (cx + rib_x * 1.05, 742), steps=28)
        ip.draw_stroke(c, rib_pts, ip.INK, 14, opacity=0.72)
        ip.draw_stroke(c, rib_pts, ip.GOLD_MID, 7.5, opacity=0.80)
        ip.draw_stroke(c, rib_pts, ip.GOLD_HI, 2.5, opacity=0.82)

    # Subtle glass specular reflections OVER the flowers!
    ip.draw_stroke(c, ip.bezier_points((244, 480), (244, 340), (356, 232), (464, 218), steps=28), "#ffffff", 22, opacity=0.68)
    ip.draw_stroke(c, ip.bezier_points((276, 488), (278, 366), (366, 272), steps=22), "#dff4ff", 10, opacity=0.58)
    ip.draw_stroke(c, ip.bezier_points((780, 520), (776, 384), (696, 278), steps=24), "#ffeac2", 11, opacity=0.44)
    # Outer glass ink contour
    ip.draw_stroke(c, dome_poly, ip.INK, 12, closed=True)

    # Top conservatory crown handle ring
    ip.draw_ellipse(c, (cx - 46, 108, cx + 46, 198), ip.GOLD_RAMP, edge=ip.INK, width=9)
    hole = ip.ellipse_mask(c.size, (cx - 24, 130, cx + 24, 176))
    arr = np.asarray(c).copy()
    arr[np.asarray(hole) > 128] = 0
    c.paste(Image.fromarray(arr, "RGBA"), (0, 0))
    ip.draw_rounded_rect(c, (cx - 72, 178, cx + 72, 218), 14, ip.GOLD_RAMP, start=(cx - 72, 178), end=(cx + 72, 218), edge=ip.INK, width=8)
    _draw_diamond_gem(c, (cx, 198), 18, 18, ["#e8ffef", "#5fb88a", "#26614d"], frame=ip.GOLD_RAMP, edge_width=3.5)

    # Sculpted beveled champagne-gold & plum pedestal base
    ip.draw_rounded_rect(c, (176, 730, 848, 790), 22, ["#fffce6", "#ffda80", "#c98039", "#6e3830"], start=(176, 730), end=(848, 790), edge=ip.INK, width=10)
    ip.draw_rounded_rect(c, (214, 782, 810, 842), 18, ["#5c436b", "#322042", "#1a1026"], start=(214, 782), end=(810, 842), edge=ip.INK, width=9)
    ip.draw_rounded_rect(c, (158, 834, 866, 892), 24, ["#fffce6", "#ffda80", "#b86b35", "#61302b"], start=(158, 834), end=(866, 892), edge=ip.INK, width=10)
    # Bezel rivets on pedestal
    for sx in (260, 386, 512, 638, 764):
        _draw_gold_stud(c, (sx, 812), 14)

    ip.draw_glint(c, (310, 290), 34, 42, "#fffce6")
    ip.draw_glint(c, (512, 412), 24, 24, "#fffef0", glow=False)
    ip.draw_glint(c, (720, 744), 20, 26, "#fff2bd")
    return _finalize_relic(c, seed=20, rim_color="#e8fff2")


# ---------------------------------------------------------------------------
# Registry & Batch Export
# ---------------------------------------------------------------------------

PAINTERS = {
    "textbook": draw_textbook,
    "all_in": draw_all_in,
    "turn_surge": draw_turn_surge,
    "sculpt_perfume_blending": draw_sculpt_perfume_blending,
    "dreams_from_nether_years": draw_dreams_from_nether_years,
    "grape": draw_grape,
    "bewilderment": draw_bewilderment,
    "wall_of_heart": draw_wall_of_heart,
    "gate_of_heart": draw_gate_of_heart,
    "garden_in_heart": draw_garden_in_heart,
}


def main() -> None:
    manifest = json.loads(MANIFEST_PATH.read_text(encoding="utf-8"))
    assigned = manifest["relic_assignments"]["relics-a"]
    big_paths: list[Path] = []
    labels: list[str] = []

    for entry in assigned:
        key = entry["asset_key"]
        side = int(entry.get("side", 114))
        fn = PAINTERS[key]
        print(f"[relics-a] painting {key} (side={side})...")
        master = fn()
        # Keep master cache copy for debugging if needed
        master_path = CACHE_DIR / f"master_{key}.png"
        master.save(master_path)
        exported = ip.export_relic(master, key, side=side)
        big_paths.append(exported["big"])
        labels.append(key)

    ip.make_contact_sheet(
        big_paths,
        ARTIFACT_SHEET,
        labels=labels,
        bg_colors=("#1c1626", "#ebe2d2"),
        sizes=(256, 128, 48),
        cols=2,
        title="Lily Relics Batch A — 256px / 128px / 48px (Dark Slate & Parchment)",
    )
    print(f"[relics-a] exported {len(big_paths)} relics and sheet -> {ARTIFACT_SHEET}")


if __name__ == "__main__":
    main()
