"""Paint Lily's 2026-12-26 update icons: new Power icons (powers-e) and Veil Choice UI emblems.

Pure procedural painterly art using icon_painter.py to match Lily's dark plum ink,
champagne gold bevels, jewel gradients, specular glints, and 128/48/32px readability.
"""
from __future__ import annotations

import argparse
import math
import sys
from pathlib import Path

import cv2
import numpy as np
from PIL import Image

SCRIPT_DIR = Path(__file__).resolve().parent
if str(SCRIPT_DIR) not in sys.path:
    sys.path.insert(0, str(SCRIPT_DIR))

import icon_painter as ip  # noqa: E402

SIZE = 512
CX, CY = 256.0, 256.0
VEIL_UI_DEST = ip.MOD_ROOT / "lily" / "images" / "ui" / "veil"


# ---------------------------------------------------------------------------
# Local painterly geometry helpers
# ---------------------------------------------------------------------------

def _rot_pts(pts, center=(CX, CY), deg: float = 0.0):
    a = math.radians(deg)
    ca, sa = math.cos(a), math.sin(a)
    ox, oy = center
    return [(ox + (x - ox) * ca - (y - oy) * sa, oy + (x - ox) * sa + (y - oy) * ca) for x, y in pts]


def _clipped_glow(canvas: Image.Image, mask: Image.Image, center, radius: float, color, intensity: float = 0.6):
    glow = Image.new("RGBA", canvas.size, (0, 0, 0, 0))
    ip.fill_mask_radial(glow, mask, [ip.rgba(color, int(255 * intensity)), ip.rgba(color, 0)], center, radius)
    canvas.alpha_composite(glow)


def _draw_four_point_diamond(canvas: Image.Image, center, rx: float, ry: float, pal, edge=ip.INK, edge_width: float = 6, rot_deg: float = 0.0):
    cx, cy = center
    pts = _rot_pts(
        [
            (cx, cy - ry),
            (cx + rx * 0.30, cy - ry * 0.30),
            (cx + rx, cy),
            (cx + rx * 0.30, cy + ry * 0.30),
            (cx, cy + ry),
            (cx - rx * 0.30, cy + ry * 0.30),
            (cx - rx, cy),
            (cx - rx * 0.30, cy - ry * 0.30),
        ],
        center=center, deg=rot_deg,
    )
    ip.draw_polygon(
        canvas, pts, pal,
        radial_center=(cx - rx * 0.16, cy - ry * 0.22),
        radial_radius=max(rx, ry) * 1.15, edge=edge, width=edge_width,
    )
    for i in range(4):
        p = pts[i * 2]
        q = pts[(i * 2 + 1) % 8]
        r = pts[(i * 2 - 1) % 8]
        ip.draw_polygon(canvas, [center, p, q], "#ffffff60" if i in (0, 3) else "#1b0d2648")
        ip.draw_polygon(canvas, [center, r, p], "#fff8dc38" if i == 0 else "#1b0d2624")


def _draw_lily_bloom(
    canvas: Image.Image,
    center=(CX, CY),
    scale: float = 1.0,
    petal_pal=None,
    inner_pal=None,
    vein_color="#c69aa8",
    tilt_deg: float = 0.0,
):
    cx, cy = center
    outer = petal_pal or ["#fffdf5", "#f6ebda", "#e0cdd0", "#b3879c"]
    front = inner_pal or ["#ffffff", "#fbf4e6", "#ecd9c8", "#c79aaa"]
    angles = (-152, -90, -28, 34, 96, 158)
    for ang in (angles[0], angles[2], angles[4]):
        rad = math.radians(ang + tilt_deg)
        ip.draw_petal(
            canvas,
            (cx + math.cos(rad) * 12 * scale, cy + math.sin(rad) * 12 * scale),
            (cx + math.cos(rad) * 112 * scale, cy + math.sin(rad) * 112 * scale),
            width=54 * scale, curve=0.06 if ang < 0 else -0.06,
            colors=outer, vein_color=vein_color, edge=ip.INK, edge_width=5.0 * scale,
        )
    for ang in (angles[1], angles[3], angles[5]):
        rad = math.radians(ang + tilt_deg)
        ip.draw_petal(
            canvas,
            (cx + math.cos(rad) * 8 * scale, cy + math.sin(rad) * 8 * scale),
            (cx + math.cos(rad) * 122 * scale, cy + math.sin(rad) * 122 * scale),
            width=62 * scale, curve=0.05 if ang in (-90, 96) else -0.05,
            colors=front, vein_color=vein_color, edge=ip.INK, edge_width=5.5 * scale,
        )
    tr = 30 * scale
    ip.draw_ellipse(
        canvas, (cx - tr, cy - tr, cx + tr, cy + tr),
        ["#fff8cc", "#f2cb6c", "#b87a52", "#69424f"],
        radial_center=(cx, cy), radial_radius=tr * 1.15, opacity=0.90,
    )
    for deg in (-120, -60, 0, 60, 120, 180):
        rad = math.radians(deg + tilt_deg)
        p0 = (cx + math.cos(rad) * 4 * scale, cy + math.sin(rad) * 4 * scale)
        p2 = (cx + math.cos(rad) * 42 * scale, cy + math.sin(rad) * 42 * scale)
        curve = ip.bezier_points(p0, (cx + math.cos(rad + 0.14) * 26 * scale, cy + math.sin(rad + 0.14) * 26 * scale), p2, steps=12)
        ip.draw_stroke(canvas, curve, ip.INK, 6.2 * scale)
        ip.draw_stroke(canvas, curve, [ip.GOLD_LIGHT, ip.GOLD_MID], 3.0 * scale, start=p0, end=p2)
        ax, ay = p2
        ar = 6.5 * scale
        ip.draw_ellipse(canvas, (ax - ar * 1.15, ay - ar * 0.85, ax + ar * 1.15, ay + ar * 0.85), [ip.GOLD_HI, ip.GOLD, ip.GOLD_DARK], edge=ip.INK, width=2.4 * scale)


def _draw_keyhole(canvas: Image.Image, center, head_r: float, neck_w: float, body_h: float, fill, edge=ip.INK, width: float = 5):
    cx, cy = center
    top_y = cy - body_h * 0.36
    gap = math.asin(min(0.85, (neck_w * 0.45) / head_r))
    pts = [
        (cx + math.cos(a) * head_r, top_y + math.sin(a) * head_r)
        for a in np.linspace(math.pi * 0.5 + gap, math.pi * 2.5 - gap, 28)
    ]
    pts.append((cx + neck_w * 0.85, cy + body_h * 0.64))
    pts.append((cx - neck_w * 0.85, cy + body_h * 0.64))
    ip.draw_polygon(canvas, pts, fill, start=(cx, top_y - head_r), end=(cx, cy + body_h * 0.64), edge=edge, width=width)


def _draw_crescent(canvas: Image.Image, center, r_outer: float, r_inner: float, offset, pal, edge=ip.INK, width: float = 7, rot_deg: float = 0.0):
    cx, cy = center
    m_out = ip.ellipse_mask(canvas.size, (cx - r_outer, cy - r_outer, cx + r_outer, cy + r_outer), ss=2)
    ox, oy = _rot_pts([(cx + offset[0], cy + offset[1])], center, rot_deg)[0]
    m_in = ip.ellipse_mask(canvas.size, (ox - r_inner, oy - r_inner, ox + r_inner, oy + r_inner), ss=2)
    diff = np.maximum(0, np.asarray(m_out, dtype=np.int16) - np.asarray(m_in, dtype=np.int16)).astype(np.uint8)
    mask = Image.fromarray(diff)
    if width > 0 and edge is not None:
        k = int(round(width)) * 2 + 1
        dil = cv2.dilate(diff, cv2.getStructuringElement(cv2.MORPH_ELLIPSE, (k, k)))
        outline = Image.new("RGBA", canvas.size, ip.rgba(edge))
        outline.putalpha(Image.fromarray(dil))
        canvas.alpha_composite(outline)
    ip.fill_mask_linear(canvas, mask, pal, (cx - r_outer, cy - r_outer), (cx + r_outer, cy + r_outer))
    return mask


def _finish_power(canvas: Image.Image, is_buff: bool, seed: int, rim_strength: float = 0.30) -> Image.Image:
    ip.add_rim_light(canvas, color="#fff3d2" if is_buff else "#ffbac6", strength=rim_strength, sigma=3.0)
    ip.add_grain(canvas, sigma=2.1, seed=seed)
    ip.add_power_badge_rim(canvas, is_buff=is_buff, ink_width=10, rim_width=6, glow_sigma=6.5)
    return canvas


def _finish_veil_emblem(canvas: Image.Image, glow_color: str, seed: int, rim_color: str = "#fff2cb") -> Image.Image:
    """Finish a floating gothic filigree Veil UI emblem (crisp ink + warm gold halo, no heavy power-badge border)."""
    ip.add_rim_light(canvas, color=rim_color, strength=0.34, sigma=3.0)
    ip.add_grain(canvas, sigma=1.9, seed=seed)
    ip.add_ink_outline(canvas, color=ip.INK_DEEP, width=8, behind=True)
    # Soft jewel rim aura so emblems sit cleanly on dark obsidian & parchment cards
    alpha = np.asarray(canvas.getchannel("A"))
    dil = cv2.dilate(alpha, cv2.getStructuringElement(cv2.MORPH_ELLIPSE, (9, 9)))
    outer = Image.new("RGBA", canvas.size, ip.rgba(rim_color, 210))
    outer.putalpha(Image.fromarray(np.uint8(np.clip(dil * 0.85, 0, 255))))
    glow_a = cv2.GaussianBlur(dil.astype(np.float32), (0, 0), 10.5) * 0.42
    glow = Image.new("RGBA", canvas.size, ip.rgba(glow_color))
    glow.putalpha(Image.fromarray(np.uint8(np.clip(glow_a, 0, 255))))
    base = Image.new("RGBA", canvas.size, (0, 0, 0, 0))
    base.alpha_composite(glow)
    base.alpha_composite(outer)
    base.alpha_composite(canvas)
    canvas.paste(base, (0, 0))
    return canvas


def _export_veil_emblem(img: Image.Image, asset_key: str, size: int = 128, fill_ratio: float = 0.89) -> Path:
    VEIL_UI_DEST.mkdir(parents=True, exist_ok=True)
    out = ip._fit_square(img.convert("RGBA"), size, max(16, int(round(size * fill_ratio))), sharpen=True)
    p = VEIL_UI_DEST / f"{asset_key}.png"
    out.save(p)
    return p


# ---------------------------------------------------------------------------
# Veil Choice UI Emblems (5 options)
# ---------------------------------------------------------------------------

def draw_veil_ac_emblem() -> Image.Image:
    """+2 AC: Gothic kite shield draped with delicate lace ribbons, inlaid with sapphire glass & white lily."""
    c = ip.new_power_canvas(SIZE)
    # Flowing veil silk tails flaring out behind shield shoulders for unique gothic silhouette
    for sx in (-1, 1):
        veil_tail = ip.catmull_rom_points([
            (CX + sx * 102, 118), (CX + sx * 188, 174), (CX + sx * 204, 290),
            (CX + sx * 172, 342), (CX + sx * 150, 266), (CX + sx * 116, 204),
        ], steps=10, closed=True)
        ip.draw_polygon(c, veil_tail, ["#ffffff", "#e5eefc", "#a3b5d6", "#616e94"], start=(CX + sx * 104, 118), end=(CX + sx * 196, 338), edge=ip.INK, width=7)
        ip.draw_stroke(c, ip.bezier_points((CX + sx * 116, 136), (CX + sx * 174, 198), (CX + sx * 178, 294)), "#ffffff", 4.5, opacity=0.72)

    # Ornate chamfered champagne-gold heater shield frame
    outer_sh = ip.catmull_rom_points([
        (CX, 58), (388, 92), (404, 126), (390, 272), (336, 376), (CX, 456),
        (176, 376), (122, 272), (108, 126), (124, 92),
    ], steps=9, closed=True)
    ip.draw_polygon(c, outer_sh, ip.GOLD_RAMP, start=(120, 60), end=(390, 446), edge=ip.INK, width=9)

    inner_sh = ip.catmull_rom_points([
        (CX, 94), (356, 120), (368, 148), (354, 268), (308, 356), (CX, 420),
        (204, 356), (158, 268), (144, 148), (156, 120),
    ], steps=9, closed=True)
    ip.draw_polygon(c, inner_sh, ["#78a9e0", "#3a5fa8", "#1d2d63", "#111838"], radial_center=(CX - 22, 180), radial_radius=225, edge=ip.INK, width=7)
    im = ip.poly_mask(c.size, inner_sh)
    _clipped_glow(c, im, (CX, 224), 135, "#b3dcff", 0.42)
    # Glossy diagonal glass sheen
    sheen = [(164, 134), (274, 108), (168, 256), (152, 212)]
    ip.draw_polygon(c, sheen, ["#ffffff44", "#cbe8ff00"], start=(164, 134), end=(240, 240))
    # Subtle golden vertical seam spine & corner rivets
    ip.draw_stroke(c, [(CX, 98), (CX, 416)], ip.GOLD, 4.5, opacity=0.80)
    for rx, ry in ((CX, 78), (128, 114), (384, 114), (CX, 434)):
        ip.draw_ellipse(c, (rx - 10, ry - 10, rx + 10, ry + 10), [ip.GOLD_HI, ip.GOLD, ip.GOLD_DARK], edge=ip.INK, width=3.5)

    # Center sculpted white lily emblem
    _draw_lily_bloom(c, center=(CX, 240), scale=0.86, vein_color="#a98fb0")
    ip.draw_glint(c, (176, 148), 18, 24, "#ffffff", glow=False)
    ip.draw_glint(c, (340, 312), 14, 18, "#fff2be", glow=False)
    return _finish_veil_emblem(c, glow_color="#8ac2ff", seed=801)


def draw_veil_dc_emblem() -> Image.Image:
    """+2 Skill DC: Ornate gilded ritual chalice halo crowned by an amethyst resonance sigil & floating crown."""
    c = ip.new_power_canvas(SIZE)
    # Star-compass gold spikes behind medallion
    for deg in (0, 45, 90, 135, 180, 225, 270, 315):
        long_pt = deg % 90 == 0
        tip_r = 216 if long_pt else 182
        hw = 22 if long_pt else 15
        pts = _rot_pts([(CX, CY - tip_r), (CX + hw, CY - 122), (CX - hw, CY - 122)], deg=deg)
        ip.draw_polygon(c, pts, ip.GOLD_RAMP, start=pts[0], end=(CX, CY), edge=ip.INK, width=6)

    # Outer ornate brass dial ring
    ip.draw_arc_band(c, (CX, CY), 124, 166, 0, 360, ip.GOLD_RAMP, edge=ip.INK, edge_width=8, grad_start=(110, 110), grad_end=(400, 400))
    ip.draw_ellipse(c, (CX - 124, CY - 124, CX + 124, CY + 124), ["#9875d4", "#4d2f85", "#1c1038"], radial_center=(CX - 28, CY - 34), radial_radius=150, edge=ip.INK, width=7)
    # Delicate dial ticks around rim
    for deg in range(0, 360, 30):
        a = math.radians(deg)
        r0 = 96 if deg % 90 == 0 else 108
        ip.draw_stroke(c, [(CX + math.cos(a) * r0, CY + math.sin(a) * r0), (CX + math.cos(a) * 120, CY + math.sin(a) * 120)], ip.GOLD_LIGHT, 3.8 if deg % 90 == 0 else 2.4)

    # Glowing violet chalice-keyhole seal suspended at heart of dial
    _draw_keyhole(c, (CX, CY + 4), head_r=44, neck_w=28, body_h=126, fill=ip.GOLD_RAMP, edge=ip.INK, width=7)
    _draw_keyhole(c, (CX, CY + 4), head_r=28, neck_w=18, body_h=90, fill=["#ffffff", "#e5c7ff", "#7b4ac4", "#2c1459"], edge=ip.INK, width=4)

    # Delicate upper gothic tiara crest linking crown to ring
    tiara = [(186, 112), (206, 62), (CX, 88), (306, 62), (326, 112), (CX, 102)]
    ip.draw_polygon(c, tiara, ip.GOLD_RAMP, start=(190, 62), end=(320, 112), edge=ip.INK, width=6)
    ip.draw_ellipse(c, (CX - 14, 70, CX + 14, 98), ["#fff6ff", "#c78cff", "#5c2f9e"], edge=ip.INK, width=4)

    ip.draw_arc_band(c, (CX, CY), 104, 116, 200, 255, ["#ffffff", "#e4d1ff"], edge=None, edge_width=0)
    ip.draw_glint(c, (CX, CY - 24), 20, 28, "#ffffff", glow=False)
    ip.draw_glint(c, (176, 184), 14, 18, "#fff2be", glow=False)
    return _finish_veil_emblem(c, glow_color="#b884ff", seed=802)


def draw_veil_atk_emblem() -> Image.Image:
    """+2 Attack Roll: Ceremonial gilded spear-sword piercing diagonally through a radiant rose-amber starburst."""
    c = ip.new_power_canvas(SIZE)
    # Bold warm rose-amber multi-point strike burst behind blade
    burst = []
    for i in range(16):
        a = -math.pi / 2 + i * math.pi / 8
        if i % 4 == 0:
            rr = 178
        elif i % 2 == 0:
            rr = 132
        else:
            rr = 64
        burst.append((CX + math.cos(a) * rr, CY + math.sin(a) * rr))
    ip.draw_polygon(c, burst, ["#fff6d1", "#ffaa5c", "#c93f5a", "#631934"], radial_center=(CX, CY), radial_radius=178, edge=ip.INK, width=8)
    inner_burst = []
    for i in range(8):
        a = -math.pi / 2 + math.pi / 4 + i * math.pi / 4
        rr = 108 if i % 2 == 0 else 44
        inner_burst.append((CX + math.cos(a) * rr, CY + math.sin(a) * rr))
    ip.draw_polygon(c, inner_burst, ["#ffffff", "#ffe896", "#f08548"], radial_center=(CX, CY), radial_radius=110, edge=ip.INK, width=5)

    # Ceremonial longsword sweeping diagonally lower-left to upper-right
    hilt = np.array((98.0, 412.0))
    tip = np.array((422.0, 88.0))
    axis = tip - hilt
    ln = float(np.linalg.norm(axis))
    u = axis / ln
    v = np.array([-u[1], u[0]])
    guard_c = hilt + u * (ln * 0.24)
    bw = 36.0
    blade = [
        guard_c + v * (bw * 0.50),
        tip - u * 62 + v * (bw * 0.36),
        tip,
        tip - u * 62 - v * (bw * 0.36),
        guard_c - v * (bw * 0.50),
    ]
    ip.draw_polygon(c, blade, ["#ffffff", "#d8e6f7", "#8496bf", "#45426e"], start=guard_c - v * bw, end=guard_c + v * bw, edge=ip.INK, width=8)
    ip.draw_polygon(c, [guard_c, tip, blade[3], guard_c - v * (bw * 0.44)], ["#ffffff90", "#dfeaff22"], start=guard_c, end=tip)
    # Crimson fuller groove
    ip.draw_stroke(c, [guard_c + u * 16, tip - u * 54], "#d1415a", 6.0)
    ip.draw_stroke(c, [guard_c + u * 12, tip - u * 12], "#ffffff", 3.2, opacity=0.85)

    # Winged champagne-gold crossguard & ruby pommel
    gh = bw * 2.1
    guard = [
        guard_c - v * gh - u * 10,
        guard_c - v * (gh * 0.78) + u * 14,
        guard_c + u * 24,
        guard_c + v * (gh * 0.78) + u * 14,
        guard_c + v * gh - u * 10,
        guard_c + v * (gh * 0.58) - u * 18,
        guard_c - v * (gh * 0.58) - u * 18,
    ]
    ip.draw_polygon(c, guard, ip.GOLD_RAMP, start=guard_c - v * gh, end=guard_c + v * gh, edge=ip.INK, width=7)
    ip.draw_ellipse(c, (guard_c[0] - 12, guard_c[1] - 12, guard_c[0] + 12, guard_c[1] + 12), ip.CRIMSON_RAMP, edge=ip.INK, width=4)

    grip = [
        hilt + u * 12 - v * 12, guard_c - u * 12 - v * 10,
        guard_c - u * 12 + v * 10, hilt + u * 12 + v * 12,
    ]
    ip.draw_polygon(c, grip, ["#6b2238", "#3b1324"], start=hilt, end=guard_c, edge=ip.INK, width=6)
    for k in (0.30, 0.55, 0.80):
        gp = hilt + u * (ln * 0.23 * k)
        ip.draw_stroke(c, [gp - v * 10, gp + v * 10], ip.GOLD_LIGHT, 3.2)
    ip.draw_ellipse(c, (hilt[0] - 20, hilt[1] - 20, hilt[0] + 20, hilt[1] + 20), ip.GOLD_RAMP, edge=ip.INK, width=6)
    ip.draw_ellipse(c, (hilt[0] - 10, hilt[1] - 10, hilt[0] + 10, hilt[1] + 10), ip.CRIMSON_RAMP, edge=ip.INK, width=3)

    ip.draw_glint(c, (tip[0], tip[1]), 26, 32, "#ffffff", glow=False)
    ip.draw_glint(c, (176, 152), 18, 22, "#fff2be", glow=False)
    return _finish_veil_emblem(c, glow_color="#ff9966", seed=803)


def draw_veil_crit_emblem() -> Image.Image:
    """-1 Crit Threshold: Fractured crimson-gold eclipse ring splitting around a blazing crit diamond star."""
    c = ip.new_power_canvas(SIZE)
    # Four bold fractured crimson-gold ring arcs forming an unmistakable broken reticle halo
    arcs = ((18, 78), (108, 168), (198, 258), (288, 348))
    for s_deg, e_deg in arcs:
        ip.draw_arc_band(c, (CX, CY), 124, 164, s_deg, e_deg, ["#f794a4", "#bd314c", "#5e162a"], edge=ip.INK, edge_width=8, grad_start=(96, 96), grad_end=(416, 416))
        ip.draw_arc_band(c, (CX, CY), 148, 158, s_deg + 4, e_deg - 4, [ip.GOLD_HI, ip.GOLD, ip.GOLD_DARK], edge=None, edge_width=0)

    # Sharp inward cardinal gold crosshair fangs
    for deg in (0, 90, 180, 270):
        fang = _rot_pts([(CX - 16, 56), (CX + 16, 56), (CX, 146)], deg=deg)
        ip.draw_polygon(c, fang, ip.GOLD_RAMP, edge=ip.INK, width=6)

    # Cracked dark plum core disc
    ip.draw_ellipse(c, (CX - 110, CY - 110, CX + 110, CY + 110), ["#691e38", "#2d0d1f", "#140611"], radial_center=(CX, CY), radial_radius=116, edge=ip.INK, width=7)

    # Diagonal golden shatter lightning bolt slicing cleanly through the center!
    crack = [(200, 114), (274, 210), (228, 258), (312, 398)]
    ip.draw_stroke(c, crack, ip.INK, 18)
    ip.draw_stroke(c, crack, ["#fff8cc", "#ffd066", "#ff6b6b"], 8.5, start=(200, 114), end=(312, 398))
    # Blazing four-point crit diamond star right at the fracture epicenter
    _draw_four_point_diamond(
        c, (CX, CY), 92, 118,
        ["#ffffff", "#fff09c", "#ff9e3d", "#b52f4c"],
        edge=ip.INK, edge_width=8,
    )
    ip.draw_glint(c, (CX, CY), 28, 34, "#ffffff", glow=False)
    ip.draw_glint(c, (150, 344), 16, 20, "#ffd4dc", glow=False)
    ip.draw_glint(c, (368, 166), 16, 20, "#fff2bd", glow=False)
    return _finish_veil_emblem(c, glow_color="#ff6b85", seed=804, rim_color="#ffd6dc")


def draw_veil_adv_emblem() -> Image.Image:
    """+1 Base Adv (Boss Exclusive): Twin gilded seraph wings cradling a violet d20 beneath a radiant crown."""
    c = ip.new_power_canvas(SIZE)
    # Majestic twin swept ivory-gold wings opening symmetrically
    for sx in (-1, 1):
        outer_w = ip.catmull_rom_points([
            (CX + sx * 42, 232), (CX + sx * 136, 134), (CX + sx * 218, 118),
            (CX + sx * 196, 198), (CX + sx * 212, 230), (CX + sx * 164, 276),
            (CX + sx * 176, 306), (CX + sx * 116, 326), (CX + sx * 44, 304),
        ], steps=9, closed=True)
        ip.draw_polygon(c, outer_w, ["#fffef7", "#f2e6d0", "#d4b48c", "#8c614c"], start=(CX + sx * 44, 232), end=(CX + sx * 216, 124), edge=ip.INK, width=7)
        # Golden feather veins
        ip.draw_stroke(c, [(CX + sx * 76, 224), (CX + sx * 196, 136)], ip.GOLD_HI, 4.0, opacity=0.85)
        ip.draw_stroke(c, [(CX + sx * 80, 250), (CX + sx * 184, 208)], ip.GOLD_MID, 3.2, opacity=0.72)
        ip.draw_stroke(c, [(CX + sx * 76, 276), (CX + sx * 154, 268)], ip.GOLD_DARK, 3.0, opacity=0.68)

    # Radiant sun-gold crescent halo arc framing the d20
    ip.draw_arc_band(c, (CX, 286), 118, 140, 198, 342, ip.GOLD_RAMP, edge=ip.INK, edge_width=6, grad_start=(130, 160), grad_end=(380, 280))

    # Boss-exclusive pointed triple gold crown poised right above the die
    crown = [(178, 152), (166, 86), (218, 118), (CX, 54), (294, 118), (346, 86), (334, 152), (CX, 138)]
    ip.draw_polygon(c, crown, ip.GOLD_RAMP, start=(170, 56), end=(340, 152), edge=ip.INK, width=7)
    for jx, jy, jr, jc in (
        (166, 86, 13, ["#fff2fa", "#e087c4", "#702863"]),
        (CX, 54, 17, ["#f4e6ff", "#a569f0", "#3a1e78"]),
        (346, 86, 13, ["#fff2fa", "#e087c4", "#702863"]),
    ):
        ip.draw_ellipse(c, (jx - jr, jy - jr, jx + jr, jy + jr), jc, edge=ip.INK, width=4)

    # Jewel amethyst d20 glowing at heart of the wings
    ip.draw_d20_silhouette(
        c, (CX, 286), 124,
        palette=["#f0e2ff", "#9b72d4", "#55348a", "#2b1a52", "#170e33"],
        frame_colors=ip.GOLD_RAMP, edge=ip.INK, edge_width=8, rotation_deg=0.0,
    )
    _draw_four_point_diamond(c, (CX, 288), 32, 42, ["#ffffff", "#fff2a8", "#d2a8ff"], edge=ip.INK, edge_width=4)
    ip.draw_glint(c, (124, 172), 16, 20, "#fffdf0", glow=False)
    ip.draw_glint(c, (388, 172), 16, 20, "#fffdf0", glow=False)
    ip.draw_glint(c, (CX, 428), 16, 20, "#fff2be", glow=False)
    return _finish_veil_emblem(c, glow_color="#ffd670", seed=805)


# ---------------------------------------------------------------------------
# New Power Icons (2026-12-26)
# ---------------------------------------------------------------------------

def draw_hollow_point_combat_crit_power() -> Image.Image:
    """中空弹（战斗持续）(DEBUFF): Flared hollow-point bullet wound stamped into a scarred iron-crimson plate."""
    c = ip.new_power_canvas(SIZE)
    # Heavy notched chamfered octagon armor plate (distinct from round target_crit_vuln_power!)
    outer_plate = [
        (CX, 54), (362, 86), (446, 174), (446, 338),
        (362, 426), (CX, 458), (150, 426), (66, 338),
        (66, 174), (150, 86),
    ]
    ip.draw_polygon(c, outer_plate, ["#9e3046", "#541326", "#210713"], start=(100, 68), end=(412, 444), edge=ip.INK, width=10)
    inner_plate = [
        (CX, 90), (344, 118), (414, 190), (414, 322),
        (344, 394), (CX, 422), (168, 394), (98, 322),
        (98, 190), (168, 118),
    ]
    ip.draw_polygon(c, inner_plate, ["#731d32", "#3a0e1e", "#19050f"], radial_center=(CX - 28, CY - 34), radial_radius=210, edge=ip.INK, width=7)
    pm = ip.poly_mask(c.size, inner_plate)
    _clipped_glow(c, pm, (CX, CY), 158, "#ff5e4d", 0.42)

    # Diagonal jagged structural fracture cracks radiating outward (signals permanent armor break!)
    cracks = [
        [(188, 190), (146, 134), (108, 108)],
        [(324, 186), (366, 138), (402, 114)],
        [(186, 326), (138, 366), (102, 398)],
        [(326, 322), (370, 368), (408, 396)],
    ]
    for path in cracks:
        ip.draw_stroke(c, path, "#14040c", 13)
        ip.draw_stroke(c, path, ["#ffdd99", "#ff5e6c"], 4.8, start=path[0], end=path[-1])

    # Iron corner anchor rivets (emphasizing persistent combat-long lock/brand)
    for rx, ry in ((162, 128), (350, 128), (162, 384), (350, 384)):
        ip.draw_ellipse(c, (rx - 14, ry - 14, rx + 14, ry + 14), ["#e89da8", "#8f3247", "#360e1c"], edge=ip.INK, width=4.5)
        ip.draw_ellipse(c, (rx - 5, ry - 5, rx + 5, ry + 5), "#ffd6de", edge=None)

    # Flared mushrooming brass-copper hollow-point jacket (6 sculpted curled petals tying to explosive_bullet_power!)
    for i in range(6):
        ang = -90 + i * 60
        rad = math.radians(ang)
        u = np.array((math.cos(rad), math.sin(rad)))
        v = np.array((-u[1], u[0]))
        base = np.array((CX, CY)) + u * 44
        tip = np.array((CX, CY)) + u * 144
        petal = [
            base - v * 28,
            base + u * 44 - v * 46,
            tip - u * 12 - v * 30,
            tip,
            tip - u * 12 + v * 30,
            base + u * 44 + v * 46,
            base + v * 28,
        ]
        pal = (
            ["#fff2bf", "#f2ae52", "#a84438", "#4d1420"] if i in (0, 5, 4)
            else ["#f2ba6b", "#c96240", "#7a2030", "#380d19"]
        )
        ip.draw_polygon(c, petal, pal, start=base, end=tip, edge=ip.INK, width=7)
        # Inner crimson crimp rib
        ip.draw_stroke(c, [base + u * 8, tip - u * 20], "#fff2c4" if i in (0, 5) else "#d46a6a", 3.5, opacity=0.72)

    # Molten perforated hollow-point cavity core + hot crit spark
    ip.draw_ellipse(c, (CX - 76, CY - 76, CX + 76, CY + 76), ["#2e0814", "#6e1424", "#ff7740"], radial_center=(CX, CY), radial_radius=78, edge=ip.INK, width=8)
    ip.draw_ellipse(c, (CX - 48, CY - 48, CX + 48, CY + 48), ["#fff6c2", "#ff9e3d", "#b52038", "#330816"], radial_center=(CX, CY), radial_radius=50, edge=ip.INK, width=5)
    _draw_four_point_diamond(c, (CX, CY), 38, 48, ["#ffffff", "#fff2a8", "#ff684a"], edge=ip.INK, edge_width=4)

    # Bold cardinal crosshair barbs protruding past outer octagon (prickly unmistakable DEBUFF silhouette!)
    for deg in (0, 90, 180, 270):
        barb = _rot_pts([(CX - 18, 28), (CX + 18, 28), (CX + 10, 94), (CX - 10, 94)], deg=deg)
        ip.draw_polygon(c, barb, ["#ffccd4", "#c42f49", "#5c1326"], edge=ip.INK, width=6)

    ip.draw_glint(c, (CX, CY), 22, 26, "#ffffff", glow=False)
    return _finish_power(c, is_buff=False, seed=901, rim_strength=0.36)


def draw_delayed_call_power() -> Image.Image:
    """延迟的钟声 (BUFF): Antique bronze-gold cathedral bell flanked by ivory chime wings & resonating soundwaves."""
    c = ip.new_power_canvas(SIZE)
    # Soft warm-amber twilight roundel backdrop peeking tightly behind the bell arch
    ip.draw_ellipse(
        c, (88, 92, 424, 428),
        ["#5e4380", "#30204d", "#18102b"],
        radial_center=(CX, 224), radial_radius=178,
        edge=ip.INK, width=9,
    )
    bm = ip.ellipse_mask(c.size, (96, 100, 416, 420))
    _clipped_glow(c, bm, (CX, 266), 148, "#ffd479", 0.44)

    # Delicate radiating golden chime soundwaves echoing outward from bell skirt (Delayed Call resonance!)
    for sx in (-1, 1):
        for r_in, r_out, op in ((146, 162, 0.92), (178, 192, 0.72)):
            s_deg, e_deg = (-22, 34) if sx > 0 else (146, 202)
            angs = np.deg2rad(np.linspace(s_deg, e_deg, 24))
            outer = [(CX + math.cos(a) * r_out, 276 + math.sin(a) * r_out) for a in angs]
            inner = [(CX + math.cos(a) * r_in, 276 + math.sin(a) * r_in) for a in angs[::-1]]
            ip.draw_polygon(c, outer + inner, ["#fffbe0", "#ffcf66", "#d9893d"], edge=ip.INK, width=4.5, opacity=op)

    # Sculpted 3-feathered ivory-bronze cathedral dove wings sweeping gracefully along bell crown (nod to Delayed Call.jpg!)
    for sx in (-1, 1):
        wing = ip.catmull_rom_points([
            (CX + sx * 42, 134),
            (CX + sx * 108, 76),
            (CX + sx * 188, 68),
            (CX + sx * 166, 108),
            (CX + sx * 194, 120),
            (CX + sx * 158, 150),
            (CX + sx * 166, 166),
            (CX + sx * 116, 180),
            (CX + sx * 52, 174),
        ], steps=8, closed=True)
        ip.draw_polygon(c, wing, ["#fffdf5", "#f0dfca", "#cca388", "#8a5f52"], start=(CX + sx * 44, 148), end=(CX + sx * 188, 78), edge=ip.INK, width=6)
        # Distinct carved feather rib lines
        ip.draw_stroke(c, [(CX + sx * 64, 134), (CX + sx * 164, 86)], "#ffffff", 3.5, opacity=0.82)
        ip.draw_stroke(c, [(CX + sx * 72, 148), (CX + sx * 172, 122)], "#9e705c", 2.8, opacity=0.68)
        ip.draw_stroke(c, [(CX + sx * 70, 162), (CX + sx * 144, 160)], "#8a5a4a", 2.6, opacity=0.62)

    # Ornate brass bell crown finial & yoke ring
    ip.draw_arc_band(c, (CX, 84), 26, 44, 180, 360, ip.GOLD_RAMP, edge=ip.INK, edge_width=6, grad_start=(212, 44), grad_end=(300, 96))
    ip.draw_rounded_rect(c, (198, 96, 314, 136), 14, ip.GOLD_RAMP, start=(198, 96), end=(314, 136), edge=ip.INK, width=7)

    # Grand flared antique bronze-gold cathedral bell body
    bell = ip.catmull_rom_points([
        (194, 126), (318, 126), (336, 206), (368, 304), (404, 348),
        (398, 374), (CX, 384), (114, 374), (108, 348), (144, 304), (176, 206),
    ], steps=10, closed=True)
    ip.draw_polygon(
        c, bell,
        ["#fff8d6", "#ffcf70", "#d4843a", "#783a34", "#3b1b28"],
        start=(160, 132), end=(374, 374), edge=ip.INK, width=9,
    )
    # Specular vertical bronze sheen highlight along left bell curve
    sheen = ip.bezier_points((214, 152), (196, 240), (156, 336), steps=20)
    ip.draw_ribbon(c, sheen, [16, 22, 10], ["#fffef0aa", "#ffe89e55"], edge=None, edge_width=0)
    # Engraved antique gold waist rings around bell
    for y0, hw in ((198, 76), (316, 122)):
        ip.draw_stroke(c, [(CX - hw, y0), (CX, y0 + 10), (CX + hw, y0)], ip.INK, 10)
        ip.draw_stroke(c, [(CX - hw, y0), (CX, y0 + 10), (CX + hw, y0)], [ip.GOLD_HI, ip.GOLD_LIGHT, ip.GOLD_MID], 4.8)

    # Glowing dark bell mouth rim ellipse showing underside depth
    ip.draw_ellipse(c, (112, 346, 400, 396), ["#4d2030", "#210b1c"], radial_center=(CX, 370), radial_radius=130, edge=ip.INK, width=7)
    # Radiant violet-gold diamond clapper poised beneath bell mouth (charging energy!)
    _draw_four_point_diamond(c, (CX, 394), 40, 56, ["#ffffff", "#fff09c", "#d391ff", "#6e3cb3"], edge=ip.INK, edge_width=7)
    # Small architectural spire clock-tick diamond inlaid on bell chest
    _draw_four_point_diamond(c, (CX, 256), 34, 46, ["#fffef2", "#ffd670", "#d4843a"], edge=ip.INK, edge_width=5)
    ip.draw_glint(c, (CX, 256), 16, 22, "#ffffff", glow=False)
    ip.draw_glint(c, (CX, 54), 16, 20, "#fff8d6", glow=False)
    return _finish_power(c, is_buff=True, seed=902, rim_strength=0.32)


def draw_wish_blessing_power() -> Image.Image:
    """祈愿祝福 (BUFF): Luminous split 4-point Wish crystal (from 祈愿.png) over an amethyst-gold crescent shield."""
    c = ip.new_power_canvas(SIZE)
    # Subtle gothic kite-diamond protective emblem backing (hints at +5 AC)
    kite = ip.catmull_rom_points([
        (CX, 64), (402, 174), (420, 266), (350, 396), (CX, 452),
        (162, 396), (92, 266), (110, 174),
    ], steps=8, closed=True)
    ip.draw_polygon(c, kite, ip.GOLD_RAMP, start=(108, 70), end=(404, 444), edge=ip.INK, width=9)
    inner_kite = ip.catmull_rom_points([
        (CX, 98), (372, 190), (386, 266), (326, 376), (CX, 420),
        (186, 376), (126, 266), (140, 190),
    ], steps=8, closed=True)
    ip.draw_polygon(c, inner_kite, ["#8d62d9", "#4f2d96", "#23144d", "#120a2b"], radial_center=(CX, 214), radial_radius=205, edge=ip.INK, width=7)
    km = ip.poly_mask(c.size, inner_kite)
    _clipped_glow(c, km, (CX, 216), 152, "#e8b3ff", 0.58)
    _clipped_glow(c, km, (CX, 326), 100, "#7ec4ff", 0.34)

    # Twin swept crescent cradle arcs holding the Wish crystal aloft (hints at blessing & +2 Adv!)
    ip.draw_arc_band(c, (CX, 240), 108, 128, 22, 158, [ip.GOLD_HI, ip.GOLD, ip.GOLD_MID], edge=ip.INK, edge_width=5, grad_start=(136, 240), grad_end=(376, 360))
    # Delicate scalloped gold-tipped ribbon flares cradling the crest
    for sx in (-1, 1):
        plume = ip.catmull_rom_points([
            (CX + sx * 96, 294), (CX + sx * 156, 232), (CX + sx * 188, 186),
            (CX + sx * 172, 226), (CX + sx * 186, 244), (CX + sx * 140, 292), (CX + sx * 96, 316),
        ], steps=7, closed=True)
        ip.draw_polygon(c, plume, ["#fffdf5", "#f0daff", "#a982e0"], start=(CX + sx * 96, 294), end=(CX + sx * 184, 196), edge=ip.INK, width=5)

    # Iconic 4-petal SPLIT crystalline Wish star directly honoring 祈愿.png!
    # Exact symmetric cross-gap centered at (CX, 232) with crisp separated jewel diamond shards
    star_cy = 232.0
    gap = 12.0
    shard_pals = [
        ["#ffffff", "#f5d9ff", "#c484f0"],
        ["#fffef7", "#e8d6ff", "#9f78eb"],
        ["#f7e6ff", "#d4a8ff", "#7f5cd6"],
        ["#ffffff", "#ffe8fa", "#cc91f0"],
    ]
    for idx, deg in enumerate((0, 90, 180, 270)):
        tip_y = 132.0 if deg in (0, 180) else 118.0
        half_w = 34.0 if deg in (0, 180) else 30.0
        # Pure symmetric kite shard separated cleanly from center axes by `gap`
        shard_local = [
            (CX, star_cy - tip_y),
            (CX + half_w, star_cy - gap - 36.0),
            (CX + half_w * 0.42, star_cy - gap),
            (CX - half_w * 0.42, star_cy - gap),
            (CX - half_w, star_cy - gap - 36.0),
        ]
        shard = _rot_pts(shard_local, center=(CX, star_cy), deg=deg)
        ip.draw_polygon(c, shard, shard_pals[idx], start=shard[0], end=shard[2], edge=ip.INK, width=6.5)
        # Clean crystalline half-facet highlight on left beveled side
        ip.draw_polygon(c, [shard[0], shard[4], shard[3]], ["#ffffffb0", "#e6c8ff28"], start=shard[0], end=shard[3])

    # Radiant cross-shaped core light pulsing cleanly inside the split star gap
    _draw_four_point_diamond(c, (CX, star_cy), 22, 28, ["#ffffff", "#fff2aa"], edge=None, edge_width=0)
    ip.draw_glint(c, (CX, star_cy), 46, 54, "#fff8ff", glow=False)
    ip.draw_glint(c, (CX - 82, 146), 14, 18, "#fff4c2", glow=False)
    ip.draw_glint(c, (CX + 82, 146), 14, 18, "#d4ecff", glow=False)
    ip.draw_glint(c, (CX, 396), 18, 22, "#fffce6", glow=False)
    return _finish_power(c, is_buff=True, seed=903, rim_strength=0.34)


# ---------------------------------------------------------------------------
# Registries
# ---------------------------------------------------------------------------

VEIL_PAINTERS = {
    "veil_ac": draw_veil_ac_emblem,
    "veil_dc": draw_veil_dc_emblem,
    "veil_atk": draw_veil_atk_emblem,
    "veil_crit": draw_veil_crit_emblem,
    "veil_adv": draw_veil_adv_emblem,
}

POWER_PAINTERS = {
    "hollow_point_combat_crit_power": (draw_hollow_point_combat_crit_power, False),
    "delayed_call_power": (draw_delayed_call_power, True),
    "wish_blessing_power": (draw_wish_blessing_power, True),
}


def export_group(group: str, contact_sheet_path: str | None = None) -> None:
    exported: list[Path] = []
    labels: list[str] = []

    if group in ("veil", "all"):
        for key, fn in VEIL_PAINTERS.items():
            master = fn()
            out_path = _export_veil_emblem(master, key, size=128, fill_ratio=0.89)
            exported.append(out_path)
            labels.append(f"[VEIL] {key}")
            print(f"Exported Veil emblem: {out_path}")

    if group in ("powers", "all") and POWER_PAINTERS:
        for key, (fn, is_buff) in POWER_PAINTERS.items():
            master = fn()
            out_path = ip.export_power(master, key, size=128, fill_ratio=0.89)
            exported.append(out_path)
            tag = "BUF" if is_buff else "DEB"
            labels.append(f"[{tag}] {key}")
            print(f"Exported Power icon: {out_path}")

    if contact_sheet_path and exported:
        sheet = ip.make_contact_sheet(
            exported,
            contact_sheet_path,
            labels=labels,
            bg_colors=("#1b1524", "#ede3d3"),
            sizes=(128, 48, 32),
            cols=min(5, len(exported)),
            title=f"Lily 2026-12-26 ({group}) — 128 / 48 / 32px",
        )
        print(f"Contact sheet saved: {sheet}")


def main() -> None:
    parser = argparse.ArgumentParser()
    parser.add_argument("--group", choices=("veil", "powers", "all"), default="all")
    parser.add_argument("--sheet", default=None)
    args = parser.parse_args()
    export_group(args.group, args.sheet)


if __name__ == "__main__":
    main()
