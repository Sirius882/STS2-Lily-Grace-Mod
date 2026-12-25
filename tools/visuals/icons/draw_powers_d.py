"""Paint Lily's Wave 5, Wave 6, and Wave 7 visible power icons (batch powers-d).

Pure procedural art with Pillow + NumPy + OpenCV via icon_painter.py.
Every icon is painted on a 512x512 master canvas, framed with Lily's dark plum ink
and Buff/Debuff rim, and exported as crisp 128x128 RGBA PNGs to lily/images/powers/.
"""
from __future__ import annotations

import json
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

MANIFEST_PATH = Path(r"e:\STS2_mod\.cache\lily_icons\manifest.json")
SIZE = 512
CX, CY = 256.0, 256.0


# ---------------------------------------------------------------------------
# Local painterly helpers (cohesive with Lily's jewel-crafted style)
# ---------------------------------------------------------------------------

def _rot_pts(pts, center=(CX, CY), deg=0.0):
    a = math.radians(deg)
    ca, sa = math.cos(a), math.sin(a)
    ox, oy = center
    return [(ox + (x - ox) * ca - (y - oy) * sa, oy + (x - ox) * sa + (y - oy) * ca) for x, y in pts]


def _clipped_glow(canvas: Image.Image, mask: Image.Image, center, radius: float, color, intensity: float = 0.6):
    glow = Image.new("RGBA", canvas.size, (0, 0, 0, 0))
    ip.fill_mask_radial(glow, mask, [ip.rgba(color, int(255 * intensity)), ip.rgba(color, 0)], center, radius)
    canvas.alpha_composite(glow)


def _draw_lily_bloom(
    canvas: Image.Image,
    center=(CX, CY),
    scale: float = 1.0,
    petal_pal=None,
    inner_pal=None,
    vein_color="#c69aa8",
    tilt_deg: float = 0.0,
    stamen: bool = True,
):
    """Sculpted 6-petal pearl-ivory Lily bloom with warm golden stamens."""
    cx, cy = center
    outer = petal_pal or ["#fffdf5", "#f8eedd", "#e4d2c4", "#b98e9f"]
    front = inner_pal or ["#ffffff", "#fbf4e6", "#eddac7", "#c79aaa"]
    back_angles = (-152, -90, -28, 34, 96, 158)
    for ang in (back_angles[0], back_angles[2], back_angles[4]):
        rad = math.radians(ang + tilt_deg)
        base = (cx + math.cos(rad) * 14 * scale, cy + math.sin(rad) * 14 * scale)
        tip = (cx + math.cos(rad) * 116 * scale, cy + math.sin(rad) * 116 * scale)
        ip.draw_petal(
            canvas, base, tip, width=58 * scale,
            curve=0.07 if ang < 0 else -0.07,
            colors=outer, vein_color=vein_color,
            edge=ip.INK, edge_width=5.5 * scale,
        )
    for ang in (back_angles[1], back_angles[3], back_angles[5]):
        rad = math.radians(ang + tilt_deg)
        base = (cx + math.cos(rad) * 10 * scale, cy + math.sin(rad) * 10 * scale)
        tip = (cx + math.cos(rad) * 124 * scale, cy + math.sin(rad) * 124 * scale)
        ip.draw_petal(
            canvas, base, tip, width=66 * scale,
            curve=0.05 if ang in (-90, 96) else -0.06,
            colors=front, vein_color=vein_color,
            edge=ip.INK, edge_width=6 * scale,
        )
    throat_r = 34 * scale
    ip.draw_ellipse(
        canvas, (cx - throat_r, cy - throat_r, cx + throat_r, cy + throat_r),
        ["#fff8cc", "#f2cb6c", "#b87a52", "#69424f"],
        radial_center=(cx, cy), radial_radius=throat_r * 1.15, opacity=0.88,
    )
    if stamen:
        for deg in (-125, -75, -20, 40, 105, 165):
            rad = math.radians(deg + tilt_deg)
            p0 = (cx + math.cos(rad) * 4 * scale, cy + math.sin(rad) * 4 * scale)
            p1 = (cx + math.cos(rad + 0.14) * 28 * scale, cy + math.sin(rad + 0.14) * 28 * scale)
            p2 = (cx + math.cos(rad) * 46 * scale, cy + math.sin(rad) * 46 * scale)
            curve = ip.bezier_points(p0, p1, p2, steps=16)
            ip.draw_stroke(canvas, curve, ip.INK, 7 * scale)
            ip.draw_stroke(canvas, curve, [ip.GOLD_LIGHT, ip.GOLD_MID], 3.2 * scale, start=p0, end=p2)
            ax, ay = p2
            ar = 7.5 * scale
            ip.draw_ellipse(
                canvas, (ax - ar * 1.2, ay - ar * 0.85, ax + ar * 1.2, ay + ar * 0.85),
                [ip.GOLD_HI, ip.GOLD, ip.GOLD_DARK],
                start=(ax - ar, ay - ar), end=(ax + ar, ay + ar),
                edge=ip.INK, width=2.8 * scale,
            )


def _draw_four_point_diamond(canvas, center, rx, ry, pal, edge=ip.INK, edge_width=6, rot_deg=0.0):
    cx, cy = center
    pts = _rot_pts(
        [
            (cx, cy - ry),
            (cx + rx * 0.34, cy - ry * 0.34),
            (cx + rx, cy),
            (cx + rx * 0.34, cy + ry * 0.34),
            (cx, cy + ry),
            (cx - rx * 0.34, cy + ry * 0.34),
            (cx - rx, cy),
            (cx - rx * 0.34, cy - ry * 0.34),
        ],
        center=center, deg=rot_deg,
    )
    ip.draw_polygon(
        canvas, pts, pal,
        radial_center=(cx - rx * 0.15, cy - ry * 0.2),
        radial_radius=max(rx, ry) * 1.1, edge=edge, width=edge_width,
    )
    for i in range(4):
        p = pts[i * 2]
        q = pts[(i * 2 + 1) % 8]
        r = pts[(i * 2 - 1) % 8]
        shade = "#ffffff58" if i in (0, 3) else "#1c0e2845"
        ip.draw_polygon(canvas, [center, p, q], shade)
        ip.draw_polygon(canvas, [center, r, p], "#fff8dc35" if i == 0 else "#1c0e2820")


def _draw_keyhole(canvas, center, head_r, neck_w, body_h, fill, edge=ip.INK, width=5):
    cx, cy = center
    top_y = cy - body_h * 0.36
    pts = []
    gap = math.asin(min(0.85, (neck_w * 0.45) / head_r))
    start_a = math.pi * 0.5 + gap
    end_a = math.pi * 2.5 - gap
    for i in range(28):
        a = start_a + (end_a - start_a) * i / 27
        pts.append((cx + math.cos(a) * head_r, top_y + math.sin(a) * head_r))
    pts.append((cx + neck_w * 0.85, cy + body_h * 0.64))
    pts.append((cx - neck_w * 0.85, cy + body_h * 0.64))
    ip.draw_polygon(canvas, pts, fill, start=(cx, top_y - head_r), end=(cx, cy + body_h * 0.64), edge=edge, width=width)


def _draw_sword(canvas, hilt, tip, blade_w=24, blade_pal=None, guard_pal=None, pommel_pal=None, grip_pal=None, tapered=False):
    h = np.array(hilt, dtype=np.float32)
    t = np.array(tip, dtype=np.float32)
    axis = t - h
    ln = float(np.linalg.norm(axis))
    u = axis / max(1e-4, ln)
    v = np.array([-u[1], u[0]], dtype=np.float32)
    bpal = blade_pal or ["#faf9ff", "#d4dced", "#7d88ad", "#3d3359"]
    gpal = guard_pal or ip.GOLD_RAMP
    ppal = pommel_pal or ip.GOLD_RAMP
    grpal = grip_pal or ["#6b3740", "#422036", "#231227"]

    guard_c = h + u * (ln * 0.23)
    if tapered:
        blade = [
            guard_c + v * blade_w * 0.46,
            guard_c + u * (ln * 0.24) + v * blade_w * 0.30,
            t,
            guard_c + u * (ln * 0.24) - v * blade_w * 0.30,
            guard_c - v * blade_w * 0.46,
        ]
    else:
        blade = [
            guard_c + v * blade_w * 0.5,
            t - u * (blade_w * 1.4) + v * blade_w * 0.42,
            t,
            t - u * (blade_w * 1.4) - v * blade_w * 0.42,
            guard_c - v * blade_w * 0.5,
        ]
    ip.draw_polygon(canvas, blade, bpal, start=guard_c - v * blade_w, end=guard_c + v * blade_w, edge=ip.INK, width=7)
    ridge_left = [guard_c, t, blade[3], guard_c - v * blade_w * 0.44]
    ip.draw_polygon(canvas, ridge_left, ["#ffffff85", "#dce6ff22"], start=guard_c, end=t)
    ip.draw_stroke(canvas, [guard_c + u * 8, t - u * (blade_w * 0.7)], "#fffdf5", 3.2, opacity=0.85)

    g_half = blade_w * 1.95
    guard_poly = [
        guard_c - v * g_half - u * 7,
        guard_c - v * (g_half * 0.85) + u * 11,
        guard_c + u * 16,
        guard_c + v * (g_half * 0.85) + u * 11,
        guard_c + v * g_half - u * 7,
        guard_c + v * (g_half * 0.65) - u * 14,
        guard_c - v * (g_half * 0.65) - u * 14,
    ]
    ip.draw_polygon(canvas, guard_poly, gpal, start=guard_c - v * g_half, end=guard_c + v * g_half, edge=ip.INK, width=6)

    grip_p = [
        h + u * 10 - v * (blade_w * 0.34),
        guard_c - u * 10 - v * (blade_w * 0.28),
        guard_c - u * 10 + v * (blade_w * 0.28),
        h + u * 10 + v * (blade_w * 0.34),
    ]
    ip.draw_polygon(canvas, grip_p, grpal, start=h, end=guard_c, edge=ip.INK, width=6)
    for k in (0.28, 0.52, 0.76):
        gp = h + u * (ln * 0.22 * k)
        ip.draw_stroke(canvas, [gp - v * blade_w * 0.30, gp + v * blade_w * 0.30], ip.GOLD, 3.0)

    pr = blade_w * 0.54
    ip.draw_ellipse(
        canvas, (h[0] - pr, h[1] - pr, h[0] + pr, h[1] + pr),
        ppal, radial_center=(h[0] - pr * 0.3, h[1] - pr * 0.3),
        radial_radius=pr * 1.4, edge=ip.INK, width=6,
    )


def _draw_crescent(canvas, center, r_outer, r_inner, offset, pal, edge=ip.INK, width=7, rot_deg=0.0):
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


def _draw_ribbon_segment_closed_safe(canvas, pts, widths, colors, edge=ip.INK, edge_width=7):
    ip.draw_ribbon(canvas, pts, widths, colors, edge=edge, edge_width=edge_width)


def _finish(canvas: Image.Image, is_buff: bool, seed: int, rim_strength: float = 0.28):
    ip.add_rim_light(canvas, color="#fff2d0" if is_buff else "#ffbcc8", strength=rim_strength, sigma=3.0)
    ip.add_grain(canvas, sigma=2.1, seed=seed)
    ip.add_power_badge_rim(canvas, is_buff=is_buff, ink_width=10, rim_width=6, glow_sigma=6.5)
    return canvas


def _medallion_base(canvas, center=(CX, CY), radius=186, inner_pal=None, frame_pal=None, edge=ip.INK, rim_w=22):
    cx, cy = center
    r = radius
    fpal = frame_pal or ip.GOLD_RAMP
    ipal = inner_pal or ["#5c4384", "#382452", "#1e1230"]
    ip.draw_ellipse(
        canvas, (cx - r, cy - r, cx + r, cy + r),
        fpal, start=(cx - r * 0.7, cy - r * 0.9), end=(cx + r * 0.7, cy + r * 0.9),
        edge=edge, width=10,
    )
    ir = r - rim_w
    ip.draw_ellipse(
        canvas, (cx - ir, cy - ir, cx + ir, cy + ir),
        ipal, radial_center=(cx - ir * 0.25, cy - ir * 0.30), radial_radius=ir * 1.45,
        edge=edge, width=8,
    )
    ip.draw_arc_band(canvas, (cx, cy), ir - 10, ir - 4, 200, 330, ["#fff9de", "#ffffff55"], edge=None, edge_width=0)
    ip.draw_arc_band(canvas, (cx, cy), r - rim_w * 0.52, r - rim_w * 0.22, 195, 295, [ip.GOLD_HI, ip.GOLD_LIGHT], edge=None, edge_width=0)
    return ir


def _draw_ornate_frame_arc(canvas, center=(CX, CY), r=184, pal=None):
    """Subtle notched filigree corners breaking the circular silhouette for heirloom polish."""
    p = pal or ip.GOLD_RAMP
    for deg in (0, 90, 180, 270):
        pts = _rot_pts([
            (CX, CY - r - 18), (CX + 16, CY - r + 4), (CX, CY - r + 14), (CX - 16, CY - r + 4),
        ], center=center, deg=deg)
        ip.draw_polygon(canvas, pts, p, edge=ip.INK, width=5)


def _draw_interlocking_arc_overpass(canvas, center, r_in, r_out, start_deg, end_deg, pal, edge=ip.INK, edge_width=7):
    """Paint a clean seamless overpass band whose end caps stay cleanly hidden inside ink lips."""
    cx, cy = center
    angs = np.deg2rad(np.linspace(start_deg, end_deg, 48))
    outer = [(cx + math.cos(a) * r_out, cy + math.sin(a) * r_out) for a in angs]
    inner = [(cx + math.cos(a) * r_in, cy + math.sin(a) * r_in) for a in angs[::-1]]
    poly = outer + inner
    m = ip.poly_mask(canvas.size, poly, ss=2)
    ip.fill_mask_linear(canvas, m, pal, (cx - r_out, cy - r_out), (cx + r_out, cy + r_out))
    # Only stroke outer and inner concentric edges so NO butt-seam appears across the ring band
    ip.draw_stroke(canvas, outer, edge, edge_width)
    ip.draw_stroke(canvas, inner, edge, edge_width)


# ---------------------------------------------------------------------------
# Wave 5 Powers
# ---------------------------------------------------------------------------

def draw_reverie_never_end_power() -> Image.Image:
    """愿我的美梦永不落幕: Endless golden infinity-knot wreath + radiant violet-amber energy spark."""
    c = ip.new_power_canvas(SIZE)
    # Sculpted plum jewel backing panel tucked snugly inside figure-eight silhouette
    ip.draw_ellipse(
        c, (72, 98, 440, 414),
        ["#7052a3", "#3e265c", "#1d1030"],
        radial_center=(CX, CY - 28), radial_radius=205,
        edge=ip.INK, width=10,
    )
    bg_m = ip.ellipse_mask(c.size, (82, 108, 430, 404))
    _clipped_glow(c, bg_m, (CX, CY), 165, "#cf9eff", 0.55)
    _clipped_glow(c, bg_m, (164, CY), 75, "#ffd97d", 0.36)
    _clipped_glow(c, bg_m, (348, CY), 75, "#ffd97d", 0.36)

    # Full seamless closed lemniscate base (zero seam gap!)
    ts = np.linspace(0, 2 * math.pi, 240, endpoint=False)
    a = 174.0
    pts = [
        (float(CX + a * math.cos(t) / (1.0 + math.sin(t) ** 2)),
         float(CY + 1.24 * a * math.sin(t) * math.cos(t) / (1.0 + math.sin(t) ** 2)))
        for t in ts
    ]
    # Thick outer ink silhouette
    ip.draw_stroke(c, pts, ip.INK, 62, closed=True)
    # Continuous rich gold metallic band fill
    ip.draw_stroke(c, pts, [ip.GOLD_DARK, ip.GOLD_MID, ip.GOLD, ip.GOLD_LIGHT, ip.GOLD_MID], 48, closed=True, start=(82, 180), end=(430, 340))
    # Inner bevel recessed core groove giving jewel dimensionality
    ip.draw_stroke(c, pts, ["#fff8cc", "#d48e42", "#fff2b1"], 18, closed=True, start=(100, 170), end=(410, 340), opacity=0.72)
    ip.draw_stroke(c, pts, "#fffef0", 6.5, closed=True, opacity=0.68)

    # Sculpted botanical lily petals & cedar leaves framing both loops
    for sx in (-1, 1):
        ip.draw_petal(
            c, (CX + sx * 124, CY - 58), (CX + sx * 196, CY - 126),
            width=36, curve=sx * 0.14,
            colors=[ip.GOLD_HI, "#f9eedd", "#dbb2cb"],
            vein_color="#fffaf0", edge=ip.INK, edge_width=5,
        )
        ip.draw_petal(
            c, (CX + sx * 116, CY + 62), (CX + sx * 182, CY + 122),
            width=32, curve=-sx * 0.12,
            colors=[ip.CEDAR_LIGHT, ip.CEDAR_SAGE, "#385b52"],
            vein_color="#dcf7e8", edge=ip.INK, edge_width=5,
        )

    # Central glowing violet-amber energy diamond spark cleanly covering the crossing
    _draw_four_point_diamond(
        c, (CX, CY), 74, 102,
        ["#ffffff", "#ffdd78", "#d68df7", "#6736ad"],
        edge=ip.INK, edge_width=8,
    )
    ip.draw_ellipse(
        c, (CX - 22, CY - 22, CX + 22, CY + 22),
        ["#ffffff", "#fff09e", "#c999ff"],
        radial_center=(CX - 6, CY - 6), radial_radius=24, edge=ip.INK, width=4,
    )
    ip.draw_glint(c, (158, CY), 18, 22, "#fffce6", glow=False)
    ip.draw_glint(c, (354, CY), 18, 22, "#fffce6", glow=False)
    ip.draw_glint(c, (CX, 88), 22, 28, "#fff6be", glow=False)
    return _finish(c, is_buff=True, seed=501)


def draw_phantom_comrade_power() -> Image.Image:
    """旧友幻影: Noble spectral hooded officer silhouette with sharp visor eyes, gold epaulette & spirit saber."""
    c = ip.new_power_canvas(SIZE)
    # Tall diamond-crested twilight sapphire badge
    badge = ip.catmull_rom_points([
        (CX, 56), (400, 128), (434, 266), (376, 404), (CX, 452),
        (136, 404), (78, 266), (112, 128),
    ], steps=10, closed=True)
    ip.draw_polygon(c, badge, ["#4a6db0", "#26386b", "#141838"], radial_center=(230, 196), radial_radius=215, edge=ip.INK, width=10)
    bm = ip.poly_mask(c.size, badge)
    _clipped_glow(c, bm, (350, 210), 125, "#9ee6ff", 0.45)

    # Grand glowing dawn-blue spirit saber angled beside the knight
    _draw_sword(
        c, hilt=(354, 396), tip=(374, 72), blade_w=30,
        blade_pal=["#ffffff", "#c4ecff", "#6aa8ed", "#35589c"],
        guard_pal=ip.GOLD_RAMP, pommel_pal=[ip.ICE_BLUE, ip.DAWN_BLUE, ip.SAPPHIRE],
        tapered=True,
    )

    # Angular heroic cloaked knight/officer torso & shoulders (NO round ghost shape!)
    cloak = [
        (106, 408), (112, 286), (144, 224), (206, 206),
        (274, 212), (314, 250), (318, 356), (294, 422),
        (246, 396), (204, 434), (156, 398),
    ]
    ip.draw_polygon(
        c, cloak,
        ["#e6f4ff", "#98bfeb", "#4c6eb0", "#263566"],
        start=(160, 208), end=(268, 430), edge=ip.INK, width=9,
    )
    # High dramatic armored mantle collar & pauldrons
    left_pauldron = ip.catmull_rom_points([
        (124, 250), (148, 214), (200, 206), (190, 260), (134, 276),
    ], steps=8, closed=True)
    right_pauldron = ip.catmull_rom_points([
        (248, 206), (300, 218), (318, 258), (272, 278), (242, 254),
    ], steps=8, closed=True)
    ip.draw_polygon(c, left_pauldron, ["#c9e2ff", "#6f95d1", "#314980"], edge=ip.INK, width=7)
    ip.draw_polygon(c, right_pauldron, ["#edf6ff", "#8eb3e6", "#3d5894"], edge=ip.INK, width=7)
    # Gold braided epaulette fringe
    ip.draw_stroke(c, [(134, 258), (186, 246)], ip.GOLD_LIGHT, 6.0)
    ip.draw_stroke(c, [(254, 248), (308, 256)], ip.GOLD_LIGHT, 6.0)

    # Sharp angular cowl/hood peak (evoking fallen warrior, NOT cartoon ghost!)
    hood = [
        (162, 224), (168, 138), (222, 82), (278, 132), (288, 220),
        (248, 240), (196, 240),
    ]
    ip.draw_polygon(
        c, hood,
        ["#f2f9ff", "#a3c6ed", "#4f72b0", "#27386b"],
        start=(180, 84), end=(270, 240), edge=ip.INK, width=9,
    )
    # Deep angular recessed visor cavity
    visor = [(186, 152), (222, 114), (264, 150), (254, 220), (194, 220)]
    ip.draw_polygon(c, visor, ["#161533", "#252957", "#0d0c21"], start=(222, 114), end=(222, 220), edge=ip.INK, width=6)
    # Fierce narrow glowing cyan visor-eye slits (angled inward heroically)
    ip.draw_polygon(c, [(194, 168), (218, 178), (214, 186), (194, 178)], ["#ffffff", "#8ef0ff"], edge=None)
    ip.draw_polygon(c, [(254, 168), (230, 178), (234, 186), (254, 178)], ["#ffffff", "#8ef0ff"], edge=None)
    # Luminous vertical cloak drapery folds
    for x0, x1 in ((170, 154), (224, 214), (264, 276)):
        ip.draw_ribbon(c, ip.bezier_points((x0, 270), (x0 - 4, 326), (x1, 386)), [12, 18, 6], ["#e8f6ff70", "#7ba6e018"], edge=None, edge_width=0)

    # Golden focus tether cord from shoulder pin to sword hilt
    tether = ip.bezier_points((248, 256), (294, 294), (328, 314), (354, 302))
    ip.draw_stroke(c, tether, ip.INK, 9)
    ip.draw_stroke(c, tether, [ip.GOLD_HI, ip.GOLD, ip.GOLD_MID], 4.5)
    # Gold lily-diamond brooch clasp on chest
    _draw_four_point_diamond(c, (226, 260), 28, 34, ip.GOLD_RAMP, edge=ip.INK, edge_width=5)
    ip.draw_ellipse(c, (217, 251, 235, 269), ["#ffffff", ip.CYAN_GLOW], edge=ip.INK, width=3)
    ip.draw_glint(c, (374, 90), 24, 30, "#fffdf0", glow=False)
    return _finish(c, is_buff=True, seed=502)


def draw_blue_night_power() -> Image.Image:
    """蓝色的夜晚: Midnight-sapphire crescent moon shielding a glowing energy droplet from a deflected slash."""
    c = ip.new_power_canvas(SIZE)
    # Night sky shield roundel with subtle golden compass points breaking frame
    ip.draw_ellipse(
        c, (72, 72, 440, 440),
        ["#3e62ad", "#1d2d63", "#0f1530"],
        radial_center=(226, 206), radial_radius=210,
        edge=ip.INK, width=10,
    )
    bm = ip.ellipse_mask(c.size, (82, 82, 430, 430))
    _clipped_glow(c, bm, (286, 292), 145, "#6ba8ff", 0.38)
    _clipped_glow(c, bm, (168, 178), 115, "#a3d4ff", 0.30)

    # Crisp silver-steel deflected sword slash glancing dynamically OFF outer moon rim
    slash = ip.bezier_points((444, 102), (382, 134), (336, 176), (318, 202), steps=28)
    ip.draw_ribbon(c, slash, [22, 16, 4], ["#ffffff", "#d8ecff", "#78a9e0"], edge=ip.INK, edge_width=6)
    rebound = ip.bezier_points((326, 186), (376, 198), (418, 224), (440, 248), steps=20)
    ip.draw_ribbon(c, rebound, [14, 10, 2], ["#fff2c4", "#ffd97d", "#8cc4ff"], edge=ip.INK, edge_width=4)
    # Ricochet sparkle right at deflection point
    _draw_four_point_diamond(c, (336, 182), 38, 38, ["#ffffff", "#ffdf80", "#9ee6ff"], edge=ip.INK, edge_width=5, rot_deg=24)

    # Beveled midnight-sapphire & silver crescent moon
    moon_mask = _draw_crescent(
        c, center=(246, 258), r_outer=168, r_inner=130, offset=(68, -42),
        pal=["#edf6ff", "#88b5ec", "#3a62b0", "#1c2d63"],
        edge=ip.INK, width=8, rot_deg=-8,
    )
    ip.draw_arc_band(
        c, (246, 258), 151, 166, 98, 256,
        [ip.GOLD_HI, ip.GOLD, "#8cb7ec"],
        edge=None, edge_width=0, grad_start=(130, 120), grad_end=(260, 410),
    )
    _clipped_glow(c, moon_mask, (170, 204), 105, "#eef8ff", 0.44)

    # Luminous golden-cyan energy droplet cradled snugly inside crescent
    drop_pts = ip.catmull_rom_points([
        (288, 178), (332, 250), (346, 308), (324, 358), (288, 372),
        (252, 358), (230, 308), (244, 250),
    ], steps=12, closed=True)
    ip.draw_polygon(
        c, drop_pts,
        ["#fffef5", "#ffe185", "#d99a40", "#92e4f5"],
        radial_center=(272, 288), radial_radius=105, edge=ip.INK, width=8,
    )
    ip.draw_ellipse(c, (258, 266, 284, 314), ["#ffffffcc", "#fff7d000"], start=(258, 266), end=(284, 314))
    _draw_four_point_diamond(c, (288, 302), 26, 36, ["#ffffff", "#fff2aa"], edge=None, edge_width=0)
    ip.draw_glint(c, (206, 150), 18, 22, "#fffce6", glow=False)
    ip.draw_glint(c, (388, 318), 14, 18, "#cbe8ff", glow=False)
    return _finish(c, is_buff=True, seed=503)


# ---------------------------------------------------------------------------
# Wave 6 Powers
# ---------------------------------------------------------------------------

def draw_science_in_peace_power() -> Image.Image:
    """和平的科学 (AC shield family): Teal-sapphire hexagonal prism shield + brass compass/flask."""
    c = ip.new_power_canvas(SIZE)
    outer_hex = [(CX, 54), (428, 152), (428, 352), (CX, 458), (84, 352), (84, 152)]
    inner_hex = [(CX, 92), (394, 174), (394, 334), (CX, 418), (118, 334), (118, 174)]
    ip.draw_polygon(c, outer_hex, ip.GOLD_RAMP, start=(90, 80), end=(420, 430), edge=ip.INK, width=10)
    ip.draw_metallic_bevel(c, outer_hex, outer_colors=[ip.GOLD_HI, ip.GOLD_LIGHT, ip.GOLD, ip.GOLD_DARK], inner_ratio=0.19, edge=ip.INK, edge_width=6)
    ip.draw_polygon(c, inner_hex, ["#285b78", "#1d415c", "#142742"], start=(130, 100), end=(380, 410), edge=ip.INK, width=8)
    for i in range(6):
        p, q = inner_hex[i], inner_hex[(i + 1) % 6]
        facet_pal = (
            ["#c8f7fa", "#6bc0d4", "#2c6d8e"] if i in (5, 0)
            else ["#8ed8e6", "#458fb0", "#225373"] if i in (1, 4)
            else ["#3c7c9e", "#224d6e", "#152a48"]
        )
        ip.draw_polygon(c, [(CX, CY), p, q], facet_pal, start=p, end=(CX, CY), edge="#9decf566", width=2.5)

    ip.draw_arc_band(c, (CX, CY), 88, 108, 0, 360, ip.GOLD_RAMP, edge=ip.INK, edge_width=5, grad_start=(150, 150), grad_end=(360, 360))
    for deg in (0, 90, 180, 270):
        pts = _rot_pts([(CX, CY - 134), (CX + 18, CY - 84), (CX - 18, CY - 84)], deg=deg)
        ip.draw_polygon(c, pts, [ip.GOLD_HI, ip.GOLD, ip.GOLD_DARK], edge=ip.INK, width=5)

    flask = [
        (CX - 20, 170), (CX + 20, 170), (CX + 20, 226),
        (CX + 72, 318), (CX + 66, 334), (CX - 66, 334), (CX - 72, 318),
        (CX - 20, 226),
    ]
    ip.draw_polygon(c, flask, ["#f2fdff", "#9fc4d9", "#4f6d8c"], start=(CX - 50, 180), end=(CX + 60, 320), edge=ip.INK, width=7)
    liq = [(CX - 46, 276), (CX + 46, 276), (CX + 62, 316), (CX + 58, 326), (CX - 58, 326), (CX - 62, 316)]
    ip.draw_polygon(c, liq, ["#d6ffee", "#5ad4ab", "#268273"], start=(CX, 272), end=(CX, 326), edge=ip.INK, width=4)
    ip.draw_rounded_rect(c, (CX - 29, 158, CX + 29, 176), 6, ip.GOLD_RAMP, edge=ip.INK, width=5)
    # Floating alchemy bubbles
    ip.draw_ellipse(c, (CX - 24, 286, CX - 6, 304), ["#ffffff", "#8cf5d2"], edge=None)
    ip.draw_ellipse(c, (CX + 10, 248, CX + 22, 260), ["#ffffff", "#b8f7e6"], edge=None)
    ip.draw_ellipse(c, (CX - 8, 128, CX + 8, 144), ["#ffffff", "#a8f7e6"], edge=ip.INK, width=3)
    ip.draw_glint(c, (CX - 28, 226), 16, 22, "#ffffff", glow=False)
    for px, py in outer_hex:
        ip.draw_ellipse(c, (px - 11, py - 11, px + 11, py + 11), ip.GOLD_RAMP, edge=ip.INK, width=3.5)
    return _finish(c, is_buff=True, seed=601)


def draw_last_call_power() -> Image.Image:
    """最后通话: Bold vintage ivory-brass telephone handset tilted diagonally across a smaller moonlit doorway."""
    c = ip.new_power_canvas(SIZE)
    # Slightly narrower moonlit Somnoire doorway shifted slightly left so diagonal handset projects clearly past BOTH sides!
    door_pts = ip.catmull_rom_points([
        (136, 408), (136, 198), (170, 114), (242, 78), (314, 114), (348, 198), (348, 408),
    ], steps=10, closed=True)
    ip.draw_polygon(c, door_pts, ip.GOLD_RAMP, start=(136, 80), end=(348, 408), edge=ip.INK, width=9)
    inner_door = ip.catmull_rom_points([
        (158, 392), (158, 206), (186, 134), (242, 104), (298, 134), (326, 206), (326, 392),
    ], steps=10, closed=True)
    ip.draw_polygon(c, inner_door, ["#86c0ff", "#4460b8", "#202252", "#100d26"], start=(242, 106), end=(242, 392), edge=ip.INK, width=7)
    # Soft moonlit glow disc high inside arch
    ip.draw_ellipse(c, (192, 130, 292, 230), ["#fffde8", "#d4ebff", "#7fa8eb"], radial_center=(234, 170), radial_radius=58, edge=None)

    # Short coiled spring telephone cord curling cleanly from bottom-left mouthpiece straight to the tiny 20 die!
    coil_pts = []
    p_start = np.array((128.0, 324.0))
    p_end = np.array((326.0, 386.0))
    axis = p_end - p_start
    ln = float(np.linalg.norm(axis))
    u = axis / ln
    v = np.array([-u[1], u[0]])
    for i in range(65):
        t = i / 64.0
        amp = 20.0 * math.sin(t * math.pi)
        wave = math.sin(t * math.pi * 7.5) * amp
        sag = 36.0 * math.sin(t * math.pi)
        pt = p_start + axis * t + v * (wave + sag * 0.65)
        coil_pts.append((float(pt[0]), float(pt[1])))
    ip.draw_stroke(c, coil_pts, ip.INK, 15)
    ip.draw_stroke(c, coil_pts, [ip.CYAN_GLOW, ip.GOLD_LIGHT, ip.DAWN_BLUE], 7.0, start=(128, 324), end=(326, 386))

    # Iconic vintage rotary handset built in clean local coords then rotated -24° as one rigid unit!
    hc = (256.0, 212.0)
    h_rot = -24.0
    def _lh(pts):
        return _rot_pts([(hc[0] + x, hc[1] + y) for (x, y) in pts], center=hc, deg=h_rot)

    # Thick classic arched C-handle connecting directly into both brass collars
    bar_local = ip.bezier_points((-150, 12), (-86, -68), (86, -68), (150, 12), steps=36)
    ip.draw_ribbon(c, _lh(bar_local), [40, 26, 26, 40], "#14091f", edge=None, edge_width=0)
    ip.draw_ribbon(c, _lh(bar_local), [36, 24, 24, 36], ["#fffef7", "#f5e8cc", "#cca982", "#855948"], edge=ip.INK, edge_width=8)
    ip.draw_stroke(c, _lh(ip.bezier_points((-136, -2), (-80, -70), (80, -70), (136, -2), steps=28)), "#ffffff", 5.5, opacity=0.80)

    # Exact symmetric earpiece & mouthpiece bells dropping straight from handle tips (perfectly joined!)
    for sx in (-1, 1):
        bx = sx * 150.0
        # Brass neck collar wrapping handle end
        collar_l = [(bx - 24, -8), (bx + 24, -8), (bx + 28, 16), (bx - 28, 16)]
        ip.draw_polygon(c, _lh(collar_l), [ip.GOLD_HI, ip.GOLD_MID], edge=ip.INK, width=6)
        # Flared vintage brass bell cup widening downward
        bell_l = [(bx - 26, 12), (bx + 26, 12), (bx + 54, 62), (bx - 54, 62)]
        ip.draw_polygon(c, _lh(bell_l), ip.GOLD_RAMP, start=_lh([(bx - 42, 12)])[0], end=_lh([(bx + 42, 62)])[0], edge=ip.INK, width=8)
        # Deep dark plum acoustic cap disc
        cap_l = [(bx + math.cos(t) * 52, 62 + math.sin(t) * 16) for t in np.linspace(0, 2 * math.pi, 24)]
        ip.draw_polygon(c, _lh(cap_l), ["#5c2f4f", "#1c0d24"], edge=ip.INK, width=6)
        # Subtle brass highlight stripe on outer bell flare
        ip.draw_stroke(c, _lh([(bx - 16, 18), (bx - 36, 54)]), "#fffbe0", 4.0, opacity=0.70)

    # Crisp violet-gold d20 charm nestled bottom-right connected directly to coiled cord
    ip.draw_d20_silhouette(c, (356, 372), 62, palette=ip.VIOLET_RAMP, frame_colors=ip.GOLD_RAMP, edge=ip.INK, edge_width=6, label="20", rotation_deg=-8)
    ip.draw_glint(c, (238, 128), 18, 24, "#fffbe8", glow=False)
    ip.draw_glint(c, (176, 174), 13, 16, "#d8f2ff", glow=False)
    return _finish(c, is_buff=True, seed=602)


def draw_somnoire_hidden_power() -> Image.Image:
    """隐于心之集域: Ornate silver-gilded dreamland archway parting gossamer lavender silk around a starry keyhole."""
    c = ip.new_power_canvas(SIZE)
    # Ornate pointed Gothic mirror-arch frame (distinct from oval shield!)
    outer_arch = [
        (CX, 48), (382, 134), (426, 266), (402, 418),
        (CX, 456), (110, 418), (86, 266), (130, 134),
    ]
    ip.draw_polygon(c, outer_arch, ip.SILVER_RAMP, start=(100, 60), end=(412, 450), edge=ip.INK, width=10)
    # Deep starry indigo Somnoire sanctuary inside
    inner_arch = [
        (CX, 82), (358, 152), (394, 268), (374, 396),
        (CX, 426), (138, 396), (118, 268), (154, 152),
    ]
    ip.draw_polygon(c, inner_arch, ["#3955a3", "#1d2259", "#0f0d26"], radial_center=(CX, 222), radial_radius=185, edge=ip.INK, width=8)
    im = ip.poly_mask(c.size, inner_arch)
    _clipped_glow(c, im, (CX, 250), 155, "#8ab8ff", 0.56)

    # Parting translucent lavender-pearl silk curtains (elegant symmetrical theater drapes, NOT ghost!)
    for side in (-1, 1):
        drape = ip.catmull_rom_points([
            (CX + side * 6, 86),
            (CX + side * 116, 158),
            (CX + side * 138, 286),
            (CX + side * 118, 404),
            (CX + side * 68, 386),
            (CX + side * 78, 274),
            (CX + side * 38, 174),
        ], steps=10, closed=True)
        ip.draw_polygon(
            c, drape,
            ["#ffffff", "#e0d4ff", "#9b93d6", "#4b4b8c"],
            start=(CX + side * 110, 90), end=(CX + side * 70, 400),
            edge=ip.INK, width=7, opacity=0.92,
        )
        # Silk fold highlight line
        fold = ip.bezier_points((CX + side * 42, 130), (CX + side * 98, 232), (CX + side * 102, 344))
        ip.draw_stroke(c, fold, "#ffffff", 4.5, opacity=0.65)
        # Golden curtain tie-back clasp
        ip.draw_ellipse(c, (CX + side * 88 - 14, 260, CX + side * 88 + 14, 288), ip.GOLD_RAMP, edge=ip.INK, width=4)

    # Glowing dark-sapphire keyhole doorway suspended centrally between parted silk veils
    _draw_keyhole(c, (CX, 268), head_r=50, neck_w=32, body_h=142, fill=ip.GOLD_RAMP, edge=ip.INK, width=8)
    _draw_keyhole(c, (CX, 268), head_r=38, neck_w=24, body_h=118, fill=["#e8fbff", "#64b2ff", "#202e78", "#0c0a24"], edge=ip.INK, width=5)

    # Subtle silver top finial & dream stars inside keyhole void
    _draw_four_point_diamond(c, (CX, 54), 20, 26, ip.GOLD_RAMP, edge=ip.INK, edge_width=4)
    ip.draw_glint(c, (CX, 240), 22, 30, "#ffffff", glow=False)
    ip.draw_glint(c, (CX - 14, 306), 11, 14, "#b8ecff", glow=False)
    ip.draw_glint(c, (CX + 18, 264), 10, 12, "#fff4c2", glow=False)
    return _finish(c, is_buff=True, seed=603)


def draw_meta_somnoire_charisma_power() -> Image.Image:
    """“心之集域”主人梅塔: Ornate antique gold master-key crown framing hypnotic amethyst mirror-eye."""
    c = ip.new_power_canvas(SIZE)
    _medallion_base(c, center=(CX, 274), radius=166, inner_pal=["#c470a6", "#6b317d", "#241138"], frame_pal=ip.GOLD_RAMP, rim_w=22)

    # Ornate antique gold crown crest rising dramatically above medallion
    crown = [
        (120, 212), (88, 114), (174, 158), (CX, 58),
        (338, 158), (424, 114), (392, 212),
        (320, 194), (CX, 208), (192, 194),
    ]
    ip.draw_polygon(c, crown, ip.GOLD_RAMP, start=(116, 58), end=(396, 212), edge=ip.INK, width=8)
    for jx, jy, jr, jc in (
        (88, 112, 17, ["#ffd6e6", "#d85d8e", "#6b1f45"]),
        (CX, 58, 24, ["#f7e0ff", "#9b5ee0", "#3a1d69"]),
        (424, 112, 17, ["#ffd6e6", "#d85d8e", "#6b1f45"]),
    ):
        ip.draw_ellipse(c, (jx - jr, jy - jr, jx + jr, jy + jr), jc, radial_center=(jx - 5, jy - 5), radial_radius=jr * 1.4, edge=ip.INK, width=5)

    # Sculpted gilded eyelid frame with delicate winged corner curls
    eye_outer = (
        ip.bezier_points((116, 286), (186, 190), (326, 190), (396, 286), steps=30)
        + ip.bezier_points((396, 286), (326, 378), (186, 378), (116, 286), steps=30)
    )
    ip.draw_polygon(c, eye_outer, ip.GOLD_RAMP, edge=ip.INK, width=9)
    # Hypnotic velvet eyeliner shadow + glossy pearl sclera
    inner_eye = (
        ip.bezier_points((142, 286), (196, 216), (316, 216), (370, 286), steps=24)
        + ip.bezier_points((370, 286), (316, 354), (196, 354), (142, 286), steps=24)
    )
    ip.draw_polygon(c, inner_eye, ["#fff5fb", "#e6c4ff", "#a464cf", "#451e75"], radial_center=(CX, 280), radial_radius=122, edge=ip.INK, width=6)
    # Upper eyelid cast shadow arc for genuine painted depth
    lash = ip.bezier_points((140, 284), (196, 212), (316, 212), (372, 284), steps=24)
    ip.draw_stroke(c, lash, "#260f3d", 10)
    # Rich jewel iris + glowing keyhole pupil
    ip.draw_ellipse(c, (CX - 49, 237, CX + 49, 335), ["#ffcae6", "#b24aa3", "#3f1457"], radial_center=(CX - 15, 266), radial_radius=62, edge=ip.INK, width=6)
    _draw_keyhole(c, (CX, 290), head_r=18, neck_w=12, body_h=48, fill=ip.GOLD_RAMP, edge=ip.INK, width=4)

    # Bottom master-key shaft + ornate twin teeth
    ip.draw_polygon(c, [(CX - 18, 404), (CX + 18, 404), (CX + 18, 466), (CX - 18, 466)], ip.GOLD_RAMP, edge=ip.INK, width=7)
    for tx, ty in ((CX + 16, 424), (CX + 16, 446)):
        ip.draw_rounded_rect(c, (tx, ty, tx + 28, ty + 14), 3, ip.GOLD_RAMP, edge=ip.INK, width=5)

    ip.draw_glint(c, (226, 256), 18, 22, "#ffffff", glow=False)
    ip.draw_glint(c, (382, 208), 18, 22, "#ffe6f2", glow=False)
    ip.draw_glint(c, (128, 210), 16, 20, "#fff4c2", glow=False)
    return _finish(c, is_buff=True, seed=604)


def draw_encirclement_power() -> Image.Image:
    """合围 (DEBUFF): Three fierce crimson-obsidian daggers spiking inward around a cracked trapped diamond."""
    c = ip.new_power_canvas(SIZE)
    # Thinner jagged dark-crimson tension snare ring (lets dagger hilts spike boldly outside!)
    ip.draw_arc_band(
        c, (CX, CY), 128, 162, 0, 360,
        ["#8f2238", "#4d1224", "#240a17"],
        edge=ip.INK, edge_width=7, grad_start=(90, 90), grad_end=(420, 420),
    )
    ip.draw_arc_band(
        c, (CX, CY), 140, 150, 0, 360,
        ["#ff96a8", "#b5364c", "#5c192b"],
        edge=None, edge_width=0, grad_start=(90, 90), grad_end=(420, 420),
    )
    # Inner shadowy trap void
    ip.draw_ellipse(c, (132, 132, 380, 380), ["#47162e", "#1a0714"], radial_center=(CX, CY), radial_radius=126, edge=ip.INK, width=6)

    # Larger cracked trapped pale-violet diamond core
    dia = [(CX, 174), (328, CY), (CX, 338), (184, CY)]
    ip.draw_polygon(c, dia, ["#f0ddff", "#a46fd1", "#471e66"], start=(186, 174), end=(328, 338), edge=ip.INK, width=8)
    crack = [(222, 212), (254, 246), (238, 268), (284, 304)]
    ip.draw_stroke(c, crack, "#1c081a", 9)
    ip.draw_stroke(c, crack, "#ff99aa", 3.2)

    # Three fierce sharp inward-pointing crimson-obsidian daggers extending well past the ring
    for deg in (0, 120, 240):
        # Pommel/grip spike outside ring for unmistakable prickly DEBUFF silhouette
        grip = _rot_pts([(CX - 14, 30), (CX + 14, 30), (CX + 18, 86), (CX - 18, 86)], center=(CX, CY), deg=deg)
        ip.draw_polygon(c, grip, ["#4a2538", "#240d1d"], edge=ip.INK, width=6)
        # Sharp wide blade converging aggressively straight toward the core
        blade = _rot_pts([
            (CX - 34, 86), (CX + 34, 86), (CX + 26, 144), (CX, 218), (CX - 26, 144),
        ], center=(CX, CY), deg=deg)
        ip.draw_polygon(
            c, blade,
            ["#ffc4cc", "#d13250", "#611329", "#240816"],
            start=blade[0], end=blade[3], edge=ip.INK, width=8,
        )
        # Crisp bright specular edge half-bevel
        ip.draw_polygon(c, [blade[0], blade[3], blade[4]], ["#ffe8ecaa", "#8c1e3430"], start=blade[0], end=blade[3])
        # Spiked crossguard flaring outward past ring
        guard = _rot_pts([
            (CX - 66, 74), (CX + 66, 74), (CX + 46, 102), (CX - 46, 102),
        ], center=(CX, CY), deg=deg)
        ip.draw_polygon(c, guard, ["#785468", "#3a1e30", "#180a16"], edge=ip.INK, width=6)
        ip.draw_glint(c, blade[3], 15, 15, "#ffdbe0", glow=False)

    return _finish(c, is_buff=False, seed=605, rim_strength=0.35)


def draw_no_reason_we_war_power() -> Image.Image:
    """师出无名的战争 (DEBUFF): Cleanly snapped broadsword under tattered crimson war banner + down chevron."""
    c = ip.new_power_canvas(SIZE)
    # Dark ash-stained backing circle (sits tightly behind banner)
    ip.draw_ellipse(
        c, (78, 86, 434, 432),
        ["#591e30", "#2b0f1e", "#160711"],
        radial_center=(CX, 224), radial_radius=190, edge=ip.INK, width=10,
    )
    # Rich folded tattered dark-crimson war banner hanging from iron crossbar
    banner = ip.catmull_rom_points([
        (114, 122), (378, 104), (362, 222), (392, 294), (332, 286),
        (314, 356), (256, 298), (206, 344), (168, 280), (130, 310), (138, 212),
    ], steps=8, closed=True)
    ip.draw_polygon(
        c, banner,
        ["#e85a72", "#a6243d", "#541022", "#260812"],
        start=(140, 114), end=(340, 350), edge=ip.INK, width=8,
    )
    # Subtle cloth fold creases & gold tattered hem line
    for fx in (192, 254, 312):
        ip.draw_stroke(c, [(fx, 126), (fx - 12, 268)], "#ff8da038", 12)
        ip.draw_stroke(c, [(fx + 14, 126), (fx + 4, 272)], "#2a071248", 10)
    ip.draw_ribbon(c, [(94, 124), (402, 104)], 22, ["#9e8596", "#4f374a", "#1f1220"], edge=ip.INK, edge_width=6)

    # Lower half of broadsword ending in a clean jagged steel fracture (no hinge block!)
    hilt = np.array((114, 392), dtype=np.float32)
    guard_c = hilt + np.array((56.0, -56.0), dtype=np.float32)
    u = np.array((0.7071, -0.7071), dtype=np.float32)
    v = np.array((0.7071, 0.7071), dtype=np.float32)
    bw = 34.0
    # Lower jagged snapped blade section
    low_end = guard_c + u * 124.0
    low_blade = [
        guard_c + v * (bw * 0.5),
        low_end + u * 10 - v * (-bw * 0.46),
        low_end - u * 4 + v * (bw * 0.14),
        low_end + u * 16 - v * (bw * 0.10),
        low_end - u * 8 - v * (bw * 0.46),
        guard_c - v * (bw * 0.5),
    ]
    ip.draw_polygon(c, low_blade, ["#f5eef7", "#b5a6bf", "#635070", "#2f223b"], start=guard_c - v * bw, end=guard_c + v * bw, edge=ip.INK, width=7)
    ip.draw_polygon(c, [guard_c, low_end + u * 16 - v * (bw * 0.10), low_end - u * 8 - v * (bw * 0.46), guard_c - v * (bw * 0.46)], ["#ffffff80", "#dcd2ed20"], start=guard_c, end=low_end)
    # Crossguard, grip & pommel
    g_half = bw * 1.9
    guard_poly = [
        guard_c - v * g_half - u * 7, guard_c - v * (g_half * 0.85) + u * 11,
        guard_c + u * 16, guard_c + v * (g_half * 0.85) + u * 11,
        guard_c + v * g_half - u * 7, guard_c + v * (g_half * 0.65) - u * 14,
        guard_c - v * (g_half * 0.65) - u * 14,
    ]
    ip.draw_polygon(c, guard_poly, ["#ebaa78", "#9e534d", "#451e29"], start=guard_c - v * g_half, end=guard_c + v * g_half, edge=ip.INK, width=6)
    grip_p = [
        hilt + u * 8 - v * (bw * 0.34), guard_c - u * 8 - v * (bw * 0.28),
        guard_c - u * 8 + v * (bw * 0.28), hilt + u * 8 + v * (bw * 0.34),
    ]
    ip.draw_polygon(c, grip_p, ["#4f1f30", "#290d1a"], start=hilt, end=guard_c, edge=ip.INK, width=6)
    for k in (0.30, 0.60):
        gp = hilt + u * (78 * k)
        ip.draw_stroke(c, [gp - v * bw * 0.30, gp + v * bw * 0.30], ip.GOLD, 3.0)
    pr = bw * 0.52
    ip.draw_ellipse(c, (hilt[0] - pr, hilt[1] - pr, hilt[0] + pr, hilt[1] + pr), ["#c96370", "#541a2b"], radial_center=(hilt[0] - pr * 0.3, hilt[1] - pr * 0.3), radial_radius=pr * 1.4, edge=ip.INK, width=6)

    # Matching upper snapped half tilted downward across a CLEAR air gap!
    snap_pivot = (302.0, 210.0)
    snap_upper = _rot_pts([
        (292, 198), (308, 212), (296, 224), (314, 232),
        (398, 206), (434, 178), (384, 166),
    ], center=snap_pivot, deg=14)
    ip.draw_polygon(
        c, snap_upper,
        ["#faf5fc", "#bfb1cc", "#645073", "#2b1e38"],
        start=snap_upper[0], end=snap_upper[5], edge=ip.INK, width=8,
    )
    ip.draw_polygon(c, [snap_upper[0], snap_upper[6], snap_upper[5], snap_upper[2]], ["#ffffff80", "#dcd2ed20"], start=snap_upper[0], end=snap_upper[5])

    # Crisp amber-red spark burst right inside the clean fracture gap
    _draw_four_point_diamond(c, (286, 224), 19, 24, ["#fff7cc", "#ff8d4d", "#c92e46"], edge=ip.INK, edge_width=3, rot_deg=18)
    for ex, ey, r in ((214, 190, 11), (318, 156, 9), (168, 256, 8)):
        _draw_four_point_diamond(c, (ex, ey), r, r * 1.35, ["#ffdda0", "#ff6d52"], edge=None, edge_width=0)

    # Crisp crimson downward attack-penalty chevron arrow tucked cleanly with breathing room
    down_arr = [
        (338, 298), (378, 298), (378, 344), (406, 344),
        (358, 412), (310, 344), (338, 344),
    ]
    ip.draw_polygon(c, down_arr, ["#ffb0ba", "#db304d", "#6b1125"], start=(358, 298), end=(358, 412), edge=ip.INK, width=7)
    return _finish(c, is_buff=False, seed=606, rim_strength=0.35)


def _grand_piano_profile(n: int = 44) -> list[tuple[float, float]]:
    """Normalized concert grand piano horizontal plan (x=0 straight bass spine, y=0 front)."""
    pts: list[tuple[float, float]] = [
        (0.00, 0.00),
        (0.00, 1.08),
    ]
    # Rounded tail end (x: 0 -> 0.40, peak y ~ 1.32)
    tail = ip.bezier_points((0.00, 1.08), (0.04, 1.34), (0.42, 1.36), (0.50, 1.12), steps=14)
    pts.extend(tail[1:])
    # Iconic concave S-curve treble bight sweeping smoothly into treble cheek
    bight = ip.bezier_points((0.50, 1.12), (0.58, 0.80), (0.94, 0.66), (1.00, 0.34), steps=18)
    pts.extend(bight[1:])
    pts.append((1.00, 0.00))
    return pts


def draw_cherish_instrument_power() -> Image.Image:
    """珍惜你的乐器: Luxury 3/4 concert grand piano — soaring open lid, golden harp, bold ivory/ebony keys."""
    c = ip.new_power_canvas(SIZE)

    # Slightly left-shifted front-right 3/4 projection with generous vertical room for the soaring lid!
    yaw = math.radians(22.0)
    cy_a, sy_a = math.cos(yaw), math.sin(yaw)
    pitch_y = 0.34
    scale_x = 296.0
    scale_z = 216.0
    ox, oy = 68.0, 422.0

    def proj(x: float, y: float, z: float) -> tuple[float, float]:
        rx = x * cy_a + y * sy_a
        ry = -x * sy_a + y * cy_a
        return (ox + rx * scale_x, oy - ry * scale_x * pitch_y - z * scale_z)

    def proj_list(pts_3d) -> list[tuple[float, float]]:
        return [proj(x, y, z) for (x, y, z) in pts_3d]

    def lid_pt(x: float, y: float, z_base: float = 0.56, theta_deg: float = 64.0) -> tuple[float, float, float]:
        th = math.radians(theta_deg)
        return (x * math.cos(th), y, z_base + x * math.sin(th))

    z_floor = 0.02
    z_bot = 0.31
    z_key_bot = 0.34
    z_key_top = 0.435
    z_rim = 0.56
    y_key_back = 0.275
    lid_theta = 64.0
    profile = _grand_piano_profile()

    # 0. Graceful champagne-gold musical ribbon sweeping behind piano (creates ONE unified connected silhouette!)
    melody_arc = ip.bezier_points((96, 304), (118, 128), (308, 66), (424, 152), steps=40)
    ip.draw_ribbon(c, melody_arc, [10, 22, 18, 9], [ip.GOLD_DARK, ip.GOLD_LIGHT, ip.GOLD_HI, ip.GOLD], edge=ip.INK, edge_width=6)
    # Soft faint pearl treble swirl inside ribbon loop
    ip.draw_stroke(c, ip.bezier_points((112, 260), (144, 134), (304, 78), (408, 150), steps=30), "#fffef2", 3.5, opacity=0.65)

    # 1. Three sturdy tapered dark-plum piano legs + brass ferrules (solidly grounded, readable at 32px)
    leg_positions = [
        (0.11, 0.14, 0.062, z_bot + 0.06),
        (0.89, 0.14, 0.064, z_bot + 0.06),
        (0.30, 1.10, 0.056, z_bot + 0.06),
    ]
    for lx, ly, hw, lz_top in leg_positions:
        top_l = proj(lx - hw, ly, lz_top)
        top_r = proj(lx + hw, ly, lz_top)
        bot_l = proj(lx - hw * 0.58, ly, z_floor + 0.045)
        bot_r = proj(lx + hw * 0.58, ly, z_floor + 0.045)
        ip.draw_polygon(
            c, [top_l, top_r, bot_r, bot_l],
            ["#7a4166", "#3d1d36", "#1a0b1f"],
            start=top_l, end=bot_r, edge=ip.INK, width=7,
        )
        # Beveled highlight along left edge of leg
        ip.draw_stroke(c, [top_l, bot_l], "#c98cb2", 3.0, opacity=0.45)
        fl = proj(lx - hw * 0.68, ly, z_floor + 0.065)
        fr = proj(lx + hw * 0.68, ly, z_floor + 0.065)
        bl = proj(lx - hw * 0.46, ly, z_floor - 0.015)
        br = proj(lx + hw * 0.46, ly, z_floor - 0.015)
        ip.draw_polygon(c, [fl, fr, br, bl], ip.GOLD_RAMP, start=fl, end=br, edge=ip.INK, width=5)

    # Compact authentic pedal lyre (dark plum double-pillar frame + 3 brass pedals)
    lyre_pts = proj_list([
        (0.39, 0.16, z_bot + 0.04), (0.55, 0.16, z_bot + 0.04),
        (0.57, 0.16, z_floor + 0.075), (0.37, 0.16, z_floor + 0.075),
    ])
    ip.draw_polygon(c, lyre_pts, ["#5c2d4d", "#240e24"], edge=ip.INK, width=6)
    ip.draw_rounded_rect(c, (lyre_pts[3][0] - 4, lyre_pts[3][1] - 4, lyre_pts[2][0] + 4, lyre_pts[2][1] + 8), 4, ip.GOLD_RAMP, edge=ip.INK, width=4)
    for px_off in (-0.055, 0.0, 0.055):
        pr0 = proj(0.47 + px_off, 0.15, z_floor + 0.07)
        pr1 = proj(0.47 + px_off, 0.05, z_floor + 0.052)
        ip.draw_stroke(c, [pr0, pr1], ip.INK, 10)
        ip.draw_stroke(c, [pr0, pr1], ip.GOLD_HI, 4.5)

    # 2. Soaring propped open grand piano lid (high 64° sail exposing lacquer underside clearly!)
    lid_3d = [lid_pt(x, y, z_base=z_rim + 0.015, theta_deg=lid_theta) for (x, y) in profile]
    lid_2d = proj_list(lid_3d)
    # Thick outer chamfered gold-beveled lid thickness rim
    lid_outer_3d = [(x - 0.022, y + 0.008, z + 0.036) for (x, y, z) in lid_3d]
    lid_outer_2d = proj_list(lid_outer_3d)
    ip.draw_polygon(
        c, lid_outer_2d,
        [ip.GOLD_HI, ip.GOLD_MID, "#78405e", "#2b122b"],
        start=lid_outer_2d[1], end=lid_outer_2d[-1], edge=ip.INK, width=8,
    )
    # Rich royal burgundy-plum glossy lacquer underside catching warm amber harp glow
    ip.draw_polygon(
        c, lid_2d,
        ["#8a4770", "#522449", "#2c1130", "#17091e"],
        start=proj(*lid_pt(0.85, 0.12, z_rim + 0.015, lid_theta)),
        end=proj(*lid_pt(0.05, 1.15, z_rim + 0.015, lid_theta)),
        edge=ip.INK, width=8,
    )
    # Luminous diagonal mirror reflection band sweeping across lid underside
    lm = ip.poly_mask(c.size, lid_2d)
    refl = ip.poly_mask(c.size, proj_list([
        lid_pt(0.22, 0.06, z_rim + 0.015, lid_theta),
        lid_pt(0.82, 0.06, z_rim + 0.015, lid_theta),
        lid_pt(0.50, 1.05, z_rim + 0.015, lid_theta),
        lid_pt(0.10, 0.90, z_rim + 0.015, lid_theta),
    ]))
    ip.fill_mask_linear(
        c, Image.fromarray(np.minimum(np.asarray(lm), np.asarray(refl))),
        ["#ffebb366", "#f0a94326", "#b4693a00"],
        proj(*lid_pt(0.55, 0.10, z_rim + 0.015, lid_theta)),
        proj(*lid_pt(0.32, 1.02, z_rim + 0.015, lid_theta)),
    )
    # Crisp champagne-gold pinstripe tracing the sweeping curved lid rim
    lid_trim = proj_list([lid_pt(x, y, z_base=z_rim + 0.017, theta_deg=lid_theta) for (x, y) in profile[2:]])
    ip.draw_stroke(c, lid_trim, ip.GOLD_LIGHT, 4.5, opacity=0.92)

    # 3. Piano soundbox outer rim wall (rich glossy burgundy-mahogany lacquer)
    rim_top_2d = proj_list([(x, y, z_rim) for (x, y) in profile])
    rim_bot_2d = proj_list([(x, y, z_bot) for (x, y) in profile])
    wall_pts = rim_top_2d[1:] + rim_bot_2d[1:][::-1]
    ip.draw_polygon(
        c, wall_pts,
        ["#8f4c73", "#522446", "#261026", "#16081a"],
        start=proj(0.0, 0.0, z_rim), end=proj(1.0, 0.4, z_bot),
        edge=ip.INK, width=9,
    )
    bight_hi = proj_list([(x, y, z_rim * 0.56 + z_bot * 0.44) for (x, y) in profile[14:-2]])
    ip.draw_stroke(c, bight_hi, "#f5c4de", 4.5, opacity=0.45)

    # 4. Warm gleaming champagne-gold soundboard & radiating harp strings
    ip.draw_polygon(
        c, rim_top_2d,
        ["#572a4b", "#2a1129"],
        start=proj(0.0, 1.1, z_rim), end=proj(1.0, 0.0, z_rim),
        edge=ip.INK, width=8,
    )
    inner_profile = [(0.06 + (x - 0.50) * 0.86 + 0.44, 0.26 + (y - 0.26) * 0.90) for (x, y) in profile if y >= 0.26]
    inner_profile = [(0.065, y_key_back)] + [(max(0.065, min(0.935, x)), max(y_key_back, y)) for (x, y) in inner_profile] + [(0.935, y_key_back)]
    harp_2d = proj_list([(x, y, z_rim - 0.012) for (x, y) in inner_profile])
    ip.draw_polygon(
        c, harp_2d,
        ["#fffbe0", "#ffd472", "#d98d3a", "#8a4b2b"],
        radial_center=proj(0.30, 0.56, z_rim),
        radial_radius=190,
        edge=ip.INK, width=6,
    )
    # Gleaming diagonal piano strings
    for i in range(9):
        t = i / 8.0
        sx0 = 0.11 + t * 0.74
        sy0 = y_key_back + 0.025
        sx1 = 0.09 + t * 0.42
        sy1 = 1.18 - t * 0.52
        ip.draw_stroke(c, [proj(sx0, sy0, z_rim - 0.008), proj(sx1, sy1, z_rim - 0.008)], "#6b3822", 4.5, opacity=0.60)
        ip.draw_stroke(c, [proj(sx0, sy0, z_rim - 0.004), proj(sx1, sy1, z_rim - 0.004)], "#fffdf0", 2.2, opacity=0.92)
    # Sculpted curved bronze bridge strut across harp strings (organic S-curve, no harsh white stripe!)
    bridge_curve = ip.bezier_points((0.16, 0.52), (0.34, 0.58), (0.48, 0.72), (0.64, 0.64), steps=20)
    ip.draw_stroke(c, proj_list([(x, y, z_rim - 0.002) for (x, y) in bridge_curve]), "#5c2e24", 10)
    ip.draw_stroke(c, proj_list([(x, y, z_rim) for (x, y) in bridge_curve]), [ip.GOLD_HI, ip.GOLD_MID], 4.8)
    ip.draw_stroke(c, rim_top_2d[1:], ip.GOLD_LIGHT, 4.2, opacity=0.88)

    # 5. Gleaming brass prop stick seated cleanly from treble rim edge straight into underside of lid
    prop_base = proj(0.86, 0.36, z_rim)
    prop_top = proj(*lid_pt(0.82, 0.36, z_base=z_rim + 0.015, theta_deg=lid_theta))
    ip.draw_stroke(c, [prop_base, prop_top], ip.INK, 12)
    ip.draw_stroke(c, [prop_base, prop_top], [ip.GOLD_HI, ip.GOLD, ip.GOLD_DARK], 5.5, start=prop_top, end=prop_base)
    ip.draw_ellipse(c, (prop_base[0] - 6, prop_base[1] - 6, prop_base[0] + 6, prop_base[1] + 6), ip.GOLD_HI, edge=ip.INK, width=2.5)

    # 6. Upright music fallboard with tiny champagne-gold emblem crest
    fb_quad = proj_list([
        (0.04, y_key_back, z_key_top),
        (0.96, y_key_back, z_key_top),
        (0.96, y_key_back + 0.04, z_rim + 0.012),
        (0.04, y_key_back + 0.04, z_rim + 0.012),
    ])
    ip.draw_polygon(c, fb_quad, ["#783d62", "#401d38", "#210e24"], start=fb_quad[2], end=fb_quad[0], edge=ip.INK, width=7)
    ip.draw_stroke(c, [fb_quad[2], fb_quad[3]], ip.GOLD_LIGHT, 3.8, opacity=0.92)
    # Tiny golden lily-diamond clasp on center of fallboard
    fc = proj(0.50, y_key_back + 0.015, (z_key_top + z_rim) * 0.5)
    _draw_four_point_diamond(c, fc, 14, 10, [ip.GOLD_HI, ip.GOLD], edge=ip.INK, edge_width=2.5)

    # 7. Front-and-center HERO keyboard (extra bold high-contrast ivory & ebony keys!)
    kx0, kx1 = 0.045, 0.945
    ky0, ky1 = -0.055, y_key_back
    for cx0, cx1 in ((-0.018, kx0), (kx1, 1.018)):
        ip.draw_polygon(
            c, proj_list([(cx0, ky0, z_key_top + 0.016), (cx1, ky0, z_key_top + 0.016), (cx1, ky1, z_rim - 0.008), (cx0, ky1, z_rim - 0.008)]),
            ["#99597e", "#522546"], edge=ip.INK, width=6,
        )
        ip.draw_polygon(
            c, proj_list([(cx0, ky0, z_key_top + 0.016), (cx1, ky0, z_key_top + 0.016), (cx1, ky0, z_key_bot - 0.024), (cx0, ky0, z_key_bot - 0.024)]),
            ["#5e2b4d", "#241026"], edge=ip.INK, width=6,
        )
    ip.draw_polygon(
        c, proj_list([(kx0 - 0.045, ky0 - 0.01, z_key_bot), (kx1 + 0.045, ky0 - 0.01, z_key_bot), (kx1 + 0.045, ky0 - 0.01, z_key_bot - 0.042), (kx0 - 0.045, ky0 - 0.01, z_key_bot - 0.042)]),
        [ip.GOLD_DARK, "#3d1e33", "#1b0b1f"], edge=ip.INK, width=6,
    )
    ip.draw_stroke(c, [proj(kx0 - 0.03, ky0 - 0.01, z_key_bot - 0.032), proj(kx1 + 0.03, ky0 - 0.01, z_key_bot - 0.032)], ip.GOLD_LIGHT, 3.2)

    # 8 chunky crisp cream-ivory white keys
    n_white = 8
    w_step = (kx1 - kx0) / n_white
    for i in range(n_white):
        x_a = kx0 + i * w_step
        x_b = x_a + w_step
        front_poly = proj_list([(x_a, ky0, z_key_top), (x_b, ky0, z_key_top), (x_b, ky0, z_key_bot), (x_a, ky0, z_key_bot)])
        ip.draw_polygon(c, front_poly, ["#ebe0cc", "#c2b19d"], start=front_poly[0], end=front_poly[3], edge=ip.INK, width=4.5)
        top_poly = proj_list([(x_a, ky0, z_key_top), (x_b, ky0, z_key_top), (x_b, ky1, z_key_top), (x_a, ky1, z_key_top)])
        ip.draw_polygon(c, top_poly, ["#ffffff", "#fff9ee", "#eee3cf"], start=top_poly[2], end=top_poly[0], edge=ip.INK, width=4.5)

    # 5 bold ebony black keys (classic 2 + 3 pattern)
    bk_w = w_step * 0.60
    bk_y0 = ky0 + (ky1 - ky0) * 0.36
    bk_z_top = z_key_top + 0.044
    for gap_idx in (0, 1, 3, 4, 5):
        xc = kx0 + (gap_idx + 1) * w_step
        ba, bb = xc - bk_w * 0.5, xc + bk_w * 0.5
        ip.draw_polygon(
            c, proj_list([(ba, bk_y0, bk_z_top), (bb, bk_y0, bk_z_top), (bb, bk_y0, z_key_top), (ba, bk_y0, z_key_top)]),
            ["#442b52", "#170b21"], edge=ip.INK, width=4.0,
        )
        ip.draw_polygon(
            c, proj_list([(bb, bk_y0, bk_z_top), (bb, ky1, bk_z_top), (bb, ky1, z_key_top), (bb, bk_y0, z_key_top)]),
            ["#1e1029", "#0f0717"], edge=ip.INK, width=3.5,
        )
        b_top = proj_list([(ba, bk_y0, bk_z_top), (bb, bk_y0, bk_z_top), (bb, ky1, bk_z_top), (ba, ky1, bk_z_top)])
        ip.draw_polygon(c, b_top, ["#624275", "#291636", "#14091d"], start=b_top[0], end=b_top[3], edge=ip.INK, width=4.0)
        ip.draw_stroke(c, [proj(ba + 0.012, bk_y0 + 0.014, bk_z_top), proj(bb - 0.012, bk_y0 + 0.014, bk_z_top)], "#d4bfeb", 2.6, opacity=0.78)

    # 8. One bold golden eighth-note resting right ON the melody ribbon upper-right (unified single silhouette!)
    nx, ny = 406.0, 148.0
    ip.draw_ellipse(c, (nx - 22, ny - 15, nx + 18, ny + 15), ip.GOLD_RAMP, edge=ip.INK, width=6)
    ip.draw_stroke(c, [(nx + 14, ny - 2), (nx + 14, ny - 62)], ip.INK, 12)
    ip.draw_stroke(c, [(nx + 14, ny - 2), (nx + 14, ny - 62)], ip.GOLD_LIGHT, 5.5)
    flag_pts = ip.bezier_points((nx + 14, ny - 60), (nx + 44, ny - 50), (nx + 50, ny - 26), steps=14)
    ip.draw_ribbon(c, flag_pts, [13, 9, 4], [ip.GOLD_HI, ip.GOLD, ip.GOLD_DARK], edge=ip.INK, edge_width=4)

    # Subtle smaller note tucked onto left side of ribbon
    nx2, ny2 = 128.0, 178.0
    ip.draw_ellipse(c, (nx2 - 15, ny2 - 11, nx2 + 13, ny2 + 11), ip.GOLD_RAMP, edge=ip.INK, width=5)
    ip.draw_stroke(c, [(nx2 + 10, ny2 - 1), (nx2 + 10, ny2 - 44), (nx2 + 30, ny2 - 34)], ip.INK, 10)
    ip.draw_stroke(c, [(nx2 + 10, ny2 - 1), (nx2 + 10, ny2 - 44), (nx2 + 30, ny2 - 34)], ip.GOLD_LIGHT, 4.5)

    ip.draw_glint(c, (292, 92), 22, 28, "#fffce6", glow=False)
    ip.draw_glint(c, (238, 224), 16, 20, "#fffdf0", glow=False)

    # Clean tight alpha trim before Buff rim so light parchment contact sheets have zero gray fog
    ip.add_rim_light(c, color="#fff2d0", strength=0.28, sigma=3.0)
    ip.add_grain(c, sigma=2.1, seed=607)
    arr = np.asarray(c).copy()
    arr[..., 3] = np.where(arr[..., 3] < 95, 0, arr[..., 3])
    c.paste(Image.fromarray(arr, "RGBA"), (0, 0))
    ip.add_power_badge_rim(c, is_buff=True, ink_width=10, rim_width=6, glow_sigma=2.0)
    return c


def draw_all_delivered_power() -> Image.Image:
    """尽数往生: Silky ascending pearl-and-amber spirit flame wisp rising from an ornate golden ferry lantern."""
    c = ip.new_power_canvas(SIZE)
    # Twilight lantern halo panel
    ip.draw_ellipse(
        c, (82, 92, 430, 444),
        ["#574391", "#2b1d52", "#140e2b"],
        radial_center=(CX, 206), radial_radius=190, edge=ip.INK, width=10,
    )
    bm = ip.ellipse_mask(c.size, (92, 102, 420, 434))
    _clipped_glow(c, bm, (CX, 286), 155, "#ffcf73", 0.45)

    # Ornate curved brass bail handle arch framing behind flame
    ip.draw_arc_band(c, (CX, 232), 86, 102, 198, 342, ip.GOLD_RAMP, edge=ip.INK, edge_width=6, grad_start=(160, 140), grad_end=(352, 232))

    # Golden ferry lantern base & scrolled roof
    ip.draw_polygon(c, [(168, 412), (344, 412), (318, 448), (194, 448)], ip.GOLD_RAMP, start=(168, 412), end=(344, 448), edge=ip.INK, width=8)
    glass = [(190, 276), (322, 276), (338, 412), (174, 412)]
    ip.draw_polygon(c, glass, ["#fffbe0", "#ffbf66", "#a85c9e", "#3a2566"], radial_center=(CX, 344), radial_radius=98, edge=ip.INK, width=8)
    roof = ip.catmull_rom_points([(138, 284), (186, 250), (CX, 224), (326, 250), (374, 284), (318, 278), (194, 278)], steps=8, closed=True)
    ip.draw_polygon(c, roof, ip.GOLD_RAMP, start=(146, 224), end=(366, 284), edge=ip.INK, width=8)
    for rx_top, rx_bot in ((218, 206), (294, 306)):
        ip.draw_stroke(c, [(rx_top, 276), (rx_bot, 412)], ip.INK, 12)
        ip.draw_stroke(c, [(rx_top, 276), (rx_bot, 412)], ip.GOLD_MID, 5.5)
    ip.draw_ellipse(c, (226, 310, 286, 386), ["#ffffff", "#fff2a6", "#ff9e42"], radial_center=(CX, 346), radial_radius=44)

    # Silky S-curve ascending spirit flame wisp (graceful tapering ribbon rather than stiff arrowhead!)
    wisp = ip.catmull_rom_points([
        (CX, 318), (212, 260), (204, 188), (242, 134), (248, 86), (272, 52),
        (288, 108), (316, 178), (300, 254),
    ], steps=12, closed=True)
    ip.draw_polygon(
        c, wisp,
        ["#ffffff", "#ffeaad", "#ffc26e", "#9cecff"],
        radial_center=(CX, 208), radial_radius=134, edge=ip.INK, width=8,
    )
    inner_wisp = ip.catmull_rom_points([
        (CX, 290), (232, 238), (230, 184), (256, 126), (268, 92), (282, 174), (278, 240),
    ], steps=10, closed=True)
    ip.draw_polygon(c, inner_wisp, ["#ffffff", "#fff7d0", "#ffd278"], start=(CX, 92), end=(CX, 290))

    # Ascending soul ember sparks flanking lantern
    for (mx, my), rot_m in (((144, 188), -22), ((366, 168), 26)):
        _draw_four_point_diamond(c, (mx, my), 24, 34, ["#fffef2", "#ffe086", "#9be8ff"], edge=ip.INK, edge_width=4, rot_deg=rot_m)
    ip.draw_glint(c, (CX, 152), 20, 26, "#ffffff", glow=False)
    ip.draw_glint(c, (176, 118), 14, 17, "#d8f4ff", glow=False)
    return _finish(c, is_buff=True, seed=608)


# ---------------------------------------------------------------------------
# Wave 7 Powers
# ---------------------------------------------------------------------------

def draw_war_caster_power() -> Image.Image:
    """战地施法者: Truly interlocking gold-and-sapphire Focus rings over bright crossed steel swords."""
    c = ip.new_power_canvas(SIZE)
    ip.draw_ellipse(
        c, (72, 86, 440, 426),
        ["#4c4d94", "#272459", "#151233"],
        radial_center=(CX, CY), radial_radius=200, edge=ip.INK, width=10,
    )
    # Brighter gleaming steel crossed swords behind dual rings
    _draw_sword(c, hilt=(108, 408), tip=(398, 86), blade_w=28, blade_pal=["#ffffff", "#d8e6f7", "#7d93bf", "#3d4673"], guard_pal=ip.GOLD_RAMP)
    _draw_sword(c, hilt=(404, 408), tip=(114, 86), blade_w=28, blade_pal=["#ffffff", "#d8e6f7", "#7d93bf", "#3d4673"], guard_pal=ip.GOLD_RAMP)

    left_c = (196, CY)
    right_c = (316, CY)
    # Draw full gold ring first, then full sapphire ring over it
    ip.draw_arc_band(c, left_c, 84, 114, 0, 360, ip.GOLD_RAMP, edge=ip.INK, edge_width=7, grad_start=(96, 150), grad_end=(296, 360))
    ip.draw_arc_band(c, right_c, 84, 114, 0, 360, [ip.ICE_BLUE, ip.DAWN_BLUE, ip.SAPPHIRE, "#20366e"], edge=ip.INK, edge_width=7, grad_start=(216, 150), grad_end=(416, 360))
    # Seamless gold overpass ONLY on upper intersection (zero butt-seam lines!)
    _draw_interlocking_arc_overpass(c, left_c, 84, 114, -76, 18, [ip.GOLD_HI, ip.GOLD_LIGHT, ip.GOLD], edge=ip.INK, edge_width=7)

    # Twin luminous lotus crystal eyes inside each focus ring
    for (ox, oy), pal in ((left_c, ["#ffffff", "#ffe282", "#d48535"]), (right_c, ["#ffffff", "#b0f0ff", "#3b76d4"])):
        # Subtle 4-petal lotus star behind diamond
        for pdeg in (45, 135, 225, 315):
            rad = math.radians(pdeg)
            ip.draw_petal(c, (ox, oy), (ox + math.cos(rad) * 56, oy + math.sin(rad) * 56), width=22, colors=[pal[0], pal[1]], edge=ip.INK, edge_width=3.5)
        _draw_four_point_diamond(c, (ox, oy), 42, 52, pal, edge=ip.INK, edge_width=6)
        ip.draw_ellipse(c, (ox - 14, oy - 14, ox + 14, oy + 14), ["#ffffff", pal[1]], edge=ip.INK, width=3)

    ip.draw_glint(c, (CX, 166), 22, 28, "#fffce6", glow=False)
    ip.draw_glint(c, (CX, 346), 18, 22, "#c6ecff", glow=False)
    return _finish(c, is_buff=True, seed=701)


def draw_white_bloom_turn_ac_power() -> Image.Image:
    """废墟中的白花（AC） (AC shield family): Cool brushed slate-silver kite shield + ivory lily blossom."""
    c = ip.new_power_canvas(SIZE)
    shield = [
        (114, 102), (CX, 62), (398, 102),
        (414, 240), (392, 256), (404, 272), (358, 376), (CX, 456),
        (154, 376), (104, 260),
    ]
    ip.draw_polygon(c, shield, ip.SILVER_RAMP, start=(110, 70), end=(400, 440), edge=ip.INK, width=10)
    inner = [
        (142, 128), (CX, 98), (370, 128),
        (382, 248), (336, 354), (CX, 422),
        (176, 354), (130, 248),
    ]
    ip.draw_polygon(c, inner, ["#78829c", "#484e66", "#25263d"], start=(140, 100), end=(370, 420), edge=ip.INK, width=7)
    # Brushed diagonal sheen across slate face
    sm = ip.poly_mask(c.size, inner)
    sheen = ip.poly_mask(c.size, [(130, 250), (290, 98), (344, 98), (156, 314)])
    ip.fill_mask_linear(c, Image.fromarray(np.minimum(np.asarray(sm), np.asarray(sheen))), ["#ffffff48", "#ffffff06"], (150, 110), (320, 290))
    ip.draw_stroke(c, [(174, 146), (206, 200), (190, 232)], "#1a1829", 6)
    ip.draw_stroke(c, [(338, 174), (312, 236), (344, 286)], "#1a1829", 6)
    ip.draw_stroke(c, [(178, 148), (209, 200)], "#c2cfe8", 2.4, opacity=0.65)
    # Gold crest crown rivet on shield peak
    for sx, sy in ((142, 128), (370, 128)):
        ip.draw_ellipse(c, (sx - 11, sy - 11, sx + 11, sy + 11), ip.GOLD_RAMP, edge=ip.INK, width=4)
    _draw_four_point_diamond(c, (CX, 98), 22, 24, ip.GOLD_RAMP, edge=ip.INK, edge_width=4)
    _draw_lily_bloom(
        c, center=(CX, 258), scale=0.98,
        petal_pal=["#fafaff", "#ebeef7", "#cdd2e6", "#9a9eb8"],
        inner_pal=["#ffffff", "#f5f6fc", "#dce0f0", "#aeb2cc"],
        vein_color="#a3a8c4", tilt_deg=-8,
    )
    ip.draw_glint(c, (176, 174), 16, 20, "#fffdf0", glow=False)
    return _finish(c, is_buff=True, seed=702)


def draw_defend_turn_ac_power() -> Image.Image:
    """防御 (AC shield family): Classic silver-steel and dawn-blue rounded buckler with bold gold cross."""
    c = ip.new_power_canvas(SIZE)
    ip.draw_ellipse(c, (62, 62, 450, 450), ip.GOLD_RAMP, start=(80, 66), end=(434, 444), edge=ip.INK, width=10)
    ip.draw_ellipse(c, (100, 100, 412, 412), ["#96c4f0", "#3f6eb3", "#20386b"], radial_center=(208, 186), radial_radius=210, edge=ip.INK, width=8)
    m_inner = ip.ellipse_mask(c.size, (104, 104, 408, 408))
    q_tr = ip.poly_mask(c.size, [(CX, 100), (412, 100), (412, CY), (CX, CY)])
    q_bl = ip.poly_mask(c.size, [(100, CY), (CX, CY), (CX, 412), (100, 412)])
    for qm in (q_tr, q_bl):
        inter = Image.fromarray(np.minimum(np.asarray(m_inner), np.asarray(qm)))
        ip.fill_mask_linear(c, inter, ["#f4f8ff", "#abbed9", "#58688c"], (100, 100), (412, 412))

    # Crisp diagonal metallic sheen across entire face
    diag = ip.poly_mask(c.size, [(100, 290), (290, 100), (344, 100), (100, 344)])
    ip.fill_mask_linear(c, Image.fromarray(np.minimum(np.asarray(m_inner), np.asarray(diag))), ["#ffffff52", "#ffffff00"], (120, 120), (320, 320))

    ip.draw_rounded_rect(c, (CX - 22, 100, CX + 22, 412), 10, ip.GOLD_RAMP, start=(CX - 22, 100), end=(CX + 22, 100), edge=ip.INK, width=7)
    ip.draw_rounded_rect(c, (100, CY - 22, 412, CY + 22), 10, ip.GOLD_RAMP, start=(100, CY - 22), end=(100, CY + 22), edge=ip.INK, width=7)
    # Bevel inner lines on gold cross
    ip.draw_stroke(c, [(CX - 10, 114), (CX - 10, 398)], "#fffce6", 3.5, opacity=0.72)
    ip.draw_stroke(c, [(114, CY - 10), (398, CY - 10)], "#fffce6", 3.5, opacity=0.72)
    for deg in range(22, 360, 45):
        rad = math.radians(deg)
        rx, ry = CX + math.cos(rad) * 175, CY + math.sin(rad) * 175
        ip.draw_ellipse(c, (rx - 10, ry - 10, rx + 10, ry + 10), ip.SILVER_RAMP, edge=ip.INK, width=3.5)

    ip.draw_ellipse(c, (CX - 54, CY - 54, CX + 54, CY + 54), ip.GOLD_RAMP, radial_center=(CX - 16, CY - 18), radial_radius=68, edge=ip.INK, width=8)
    ip.draw_ellipse(c, (CX - 26, CY - 26, CX + 26, CY + 26), ["#ffffff", "#bfe6ff", "#4979bd"], radial_center=(CX - 8, CY - 8), radial_radius=32, edge=ip.INK, width=5)
    ip.draw_arc_band(c, (CX, CY), 130, 146, 198, 256, ["#ffffffcc", "#ffffff20"], edge=None, edge_width=0)
    ip.draw_glint(c, (194, 186), 20, 26, "#ffffff", glow=False)
    return _finish(c, is_buff=True, seed=703)


def draw_meta_somnoire_turn_ac_power() -> Image.Image:
    """梅塔（AC） (AC shield family): Amethyst mirror-oval shield with ornate clockwork lugs & tick ring."""
    c = ip.new_power_canvas(SIZE)
    ip.draw_ellipse(c, (96, 62, 416, 450), ip.GOLD_RAMP, start=(110, 70), end=(402, 440), edge=ip.INK, width=10)
    # Larger ornate clockwork corner lugs for instant readability at 32px
    for deg in (40, 140, 220, 320):
        rad = math.radians(deg)
        lx, ly = CX + math.cos(rad) * 168, CY + math.sin(rad) * 188
        lug = _rot_pts([(lx - 32, ly - 16), (lx + 32, ly - 16), (lx + 22, ly + 22), (lx - 22, ly + 22)], center=(lx, ly), deg=deg + 90)
        ip.draw_polygon(c, lug, ip.GOLD_RAMP, edge=ip.INK, width=7)
    ip.draw_ellipse(
        c, (132, 98, 380, 414),
        ["#ebcfff", "#9e66cc", "#50287a", "#261242"],
        radial_center=(224, 210), radial_radius=190, edge=ip.INK, width=8,
    )
    mm = ip.ellipse_mask(c.size, (136, 102, 376, 410))
    sheen1 = ip.poly_mask(c.size, [(150, 290), (310, 104), (354, 104), (190, 326)])
    ip.fill_mask_linear(c, Image.fromarray(np.minimum(np.asarray(mm), np.asarray(sheen1))), ["#ffffff85", "#ffffff08"], (170, 110), (330, 310))
    sheen2 = ip.poly_mask(c.size, [(220, 380), (360, 210), (374, 232), (242, 396)])
    ip.fill_mask_linear(c, Image.fromarray(np.minimum(np.asarray(mm), np.asarray(sheen2))), ["#ffe6ff60", "#ffffff08"], (220, 220), (370, 390))

    # Gilded clockwork tick notches around inner mirror ring
    ip.draw_arc_band(c, (CX, CY), 104, 113, 0, 360, [ip.GOLD_LIGHT, ip.GOLD_MID], edge=None, edge_width=0)
    for deg in range(0, 360, 30):
        rad = math.radians(deg)
        p0 = (CX + math.cos(rad) * 96, CY + math.sin(rad) * 110)
        p1 = (CX + math.cos(rad) * 112, CY + math.sin(rad) * 128)
        ip.draw_stroke(c, [p0, p1], ip.GOLD_HI, 4.0)

    _draw_keyhole(c, (CX, 260), head_r=40, neck_w=25, body_h=116, fill=["#fffef2", "#ffda78", "#ba743c"], edge=ip.INK, width=7)
    ip.draw_ellipse(c, (CX - 15, 226, CX + 15, 256), ["#ffffff", "#c4a0ff", "#5c2d96"], edge=ip.INK, width=3.5)
    ip.draw_ellipse(c, (CX - 22, 46, CX + 22, 90), ["#f5d8ff", "#9b56cf", "#3f1c66"], edge=ip.INK, width=6)
    ip.draw_glint(c, (206, 174), 18, 24, "#fffbe8", glow=False)
    return _finish(c, is_buff=True, seed=704)


def draw_white_bloom_in_ruins_power() -> Image.Image:
    """废墟中的白花: Pure-white lily breaking boldly upward through cracked gothic ruin masonry."""
    c = ip.new_power_canvas(SIZE)
    # Sculpted twilight-violet sky glow arch (warmer, less tombstone-grey!)
    arch_bg = [
        (92, 412), (102, 248), (154, 146), (CX, 98), (358, 146), (410, 248), (420, 412),
    ]
    ip.draw_polygon(c, arch_bg, ["#725c9e", "#3c2e5e", "#1c1430"], start=(CX, 98), end=(CX, 412), edge=ip.INK, width=10)
    bg_m = ip.poly_mask(c.size, arch_bg)
    _clipped_glow(c, bg_m, (CX, 196), 160, "#ffeaad", 0.65)
    # Faint broken stone arch ring molding along top edge
    ip.draw_arc_band(c, (CX, 244), 146, 166, 188, 352, ["#9ea4bd", "#5c5d78", "#2d2a42"], edge=ip.INK, edge_width=6, grad_start=(100, 110), grad_end=(410, 244))

    stem = ip.bezier_points((CX, 386), (242, 314), (264, 254), (CX, 208), steps=20)
    ip.draw_ribbon(c, stem, [22, 18, 16], [ip.CEDAR_LIGHT, ip.CEDAR_SAGE, "#2e544a"], edge=ip.INK, edge_width=6)
    ip.draw_petal(c, (248, 336), (126, 262), width=42, curve=0.18, colors=[ip.CEDAR_LIGHT, ip.CEDAR_SAGE, "#2f524a"], vein_color="#e0f7eb", edge=ip.INK, edge_width=6)
    ip.draw_petal(c, (262, 332), (386, 258), width=40, curve=-0.16, colors=[ip.CEDAR_LIGHT, ip.CEDAR_SAGE, "#2f524a"], vein_color="#e0f7eb", edge=ip.INK, edge_width=6)

    _draw_lily_bloom(c, center=(CX, 196), scale=1.18, vein_color="#d4bfcf", tilt_deg=4)

    # Faceted cracked marble ruin masonry blocks with warm golden sunlit top bevels
    left_block = [(68, 360), (206, 344), (232, 380), (214, 444), (78, 444)]
    right_block = [(306, 344), (444, 358), (434, 444), (298, 444), (282, 380)]
    mid_shard = [(198, 412), (CX, 386), (314, 412), (304, 446), (208, 446)]
    ip.draw_polygon(c, left_block, ["#a4abc4", "#5c5e78", "#2d2a42"], start=(90, 344), end=(210, 444), edge=ip.INK, width=8)
    ip.draw_polygon(c, right_block, ["#8e95b0", "#51526b", "#262338"], start=(300, 344), end=(430, 444), edge=ip.INK, width=8)
    ip.draw_polygon(c, mid_shard, ["#b0b7d1", "#656782", "#312e45"], start=(CX, 386), end=(CX, 446), edge=ip.INK, width=7)
    # Warm golden rim light along cracked block tops + tiny moss tufts
    ip.draw_stroke(c, [(74, 364), (204, 348)], "#fff0be", 5.0, opacity=0.88)
    ip.draw_stroke(c, [(308, 348), (438, 362)], "#ffe8b0", 5.0, opacity=0.82)
    ip.draw_ellipse(c, (176, 340, 212, 362), [ip.CEDAR_LIGHT, ip.CEDAR_SAGE], edge=ip.INK, width=3)
    ip.draw_ellipse(c, (296, 340, 330, 360), [ip.CEDAR_LIGHT, ip.CEDAR_SAGE], edge=ip.INK, width=3)
    ip.draw_glint(c, (150, 124), 16, 20, "#fff4b8", glow=False)
    ip.draw_glint(c, (368, 130), 15, 19, "#fffbe1", glow=False)
    ip.draw_glint(c, (CX, 72), 14, 18, "#fff2ad", glow=False)
    return _finish(c, is_buff=True, seed=705)


def draw_creep_closer_power() -> Image.Image:
    """悄悄地靠近它: Sleek stealth stiletto dagger gliding toward a refined golden keyhole target + d20."""
    c = ip.new_power_canvas(SIZE)
    ip.draw_ellipse(
        c, (72, 72, 440, 440),
        ["#52357d", "#281845", "#130a24"],
        radial_center=(322, 188), radial_radius=205, edge=ip.INK, width=10,
    )
    bm = ip.ellipse_mask(c.size, (82, 82, 430, 430))
    _clipped_glow(c, bm, (334, 188), 115, "#ffcf70", 0.45)

    # Refined double-ring golden target lock (NOT Pac-Man crescent!) around glowing keyhole
    ip.draw_arc_band(c, (332, 188), 64, 78, 0, 360, ip.GOLD_RAMP, edge=ip.INK, edge_width=6, grad_start=(260, 120), grad_end=(400, 260))
    ip.draw_ellipse(c, (272, 128, 392, 248), ["#3a1e4d", "#180a26"], radial_center=(332, 188), radial_radius=62, edge=ip.INK, width=5)
    _draw_keyhole(c, (332, 192), head_r=22, neck_w=14, body_h=60, fill=["#fffef2", "#ffd06b", "#b85c32"], edge=ip.INK, width=5)
    # Four delicate crosshair tick spikes
    for deg in (0, 90, 180, 270):
        p0, p1 = _rot_pts([(332, 98), (332, 124)], center=(332, 188), deg=deg)
        ip.draw_stroke(c, [p0, p1], ip.GOLD_LIGHT, 5.5)

    # Razor-sleek tapered stiletto dagger gliding smoothly straight into the keyhole center
    _draw_sword(
        c, hilt=(102, 398), tip=(318, 198), blade_w=28,
        blade_pal=["#ffffff", "#d0bcff", "#6f4ea6", "#2b194d"],
        guard_pal=ip.GOLD_RAMP, pommel_pal=ip.GOLD_RAMP, tapered=True,
    )
    trail = ip.bezier_points((80, 336), (144, 266), (192, 218), (242, 196))
    ip.draw_ribbon(c, trail, [16, 9, 2], ["#ebd6ff99", "#ffea9920"], edge=None, edge_width=0)

    # Crisp violet-gold d20 corner badge referencing Pre-Rolled Dice queue trigger
    ip.draw_d20_silhouette(c, (356, 366), 60, palette=ip.VIOLET_RAMP, frame_colors=ip.GOLD_RAMP, edge=ip.INK, edge_width=6, label="20", rotation_deg=-10)
    ip.draw_glint(c, (320, 196), 24, 28, "#fffbe8", glow=False)
    ip.draw_glint(c, (164, 146), 14, 18, "#e6d8ff", glow=False)
    return _finish(c, is_buff=True, seed=706)


def draw_creep_closer_temp_crit_power() -> Image.Image:
    """潜近蓄锐: Taut silver recurve bow filled with coiled violet-amber charge + blazing crit diamond."""
    c = ip.new_power_canvas(SIZE)
    ip.draw_ellipse(
        c, (72, 72, 440, 440),
        ["#663773", "#2e1840", "#160a24"],
        radial_center=(290, CY), radial_radius=198, edge=ip.INK, width=10,
    )
    bm = ip.ellipse_mask(c.size, (82, 82, 430, 430))
    _clipped_glow(c, bm, (366, CY), 130, "#ffbe5c", 0.56)
    _clipped_glow(c, bm, (186, CY), 120, "#c89eff", 0.34)
    # Curved coiled energy wind-arcs filling tension cavity behind the arrow!
    for rr, op in ((108, 0.58), (146, 0.42)):
        ip.draw_arc_band(c, (326, CY), rr, rr + 8, 128, 232, ["#ffe8a6", "#d8a8ff"], edge=None, edge_width=0, grad_start=(180, 140), grad_end=(320, 370))

    # Taut golden-white bowstring pulled deeply backward
    ip.draw_stroke(c, [(244, 78), (108, CY), (244, 434)], ip.INK, 14)
    ip.draw_stroke(c, [(244, 78), (108, CY), (244, 434)], [ip.GOLD_LIGHT, "#ffffff", ip.GOLD_LIGHT], 6)

    # Sculpted silver recurve bow limbs
    bow_pts = ip.catmull_rom_points([
        (232, 66), (264, 96), (338, 152), (366, CY), (338, 360), (264, 416), (232, 446),
    ], steps=12)
    ip.draw_ribbon(c, bow_pts, [16, 28, 36, 42, 36, 28, 16], [ip.SILVER_HI, ip.SILVER_LIGHT, ip.SILVER_MID, ip.SILVER_DARK], edge=ip.INK, edge_width=8)
    for bx, by in ((236, 70), (236, 442)):
        ip.draw_ellipse(c, (bx - 18, by - 18, bx + 18, by + 18), ip.GOLD_RAMP, edge=ip.INK, width=5)
    ip.draw_rounded_rect(c, (340, CY - 36, 380, CY + 36), 9, ip.GOLD_RAMP, edge=ip.INK, width=6)

    # Crisp ivory arrow fletching feathers at pulled nock
    for sy in (-1, 1):
        fletch = [(116, CY), (144, CY + sy * 28), (176, CY + sy * 22), (148, CY)]
        ip.draw_polygon(c, fletch, ["#fffdf5", "#f0c8de", "#c78cb8"], edge=ip.INK, width=4)
    ip.draw_ribbon(c, [(108, CY), (386, CY)], [16, 16], [ip.GOLD_HI, ip.GOLD, ip.GOLD_DARK], edge=ip.INK, edge_width=6)

    # Blazing fiery amber-crimson four-point crit diamond arrowhead
    _draw_four_point_diamond(
        c, (382, CY), 78, 98,
        ["#ffffff", "#fff2a0", "#ff9e3d", "#b5364c"],
        edge=ip.INK, edge_width=8,
    )
    head = [(338, CY - 30), (452, CY), (338, CY + 30), (358, CY)]
    ip.draw_polygon(c, head, ["#ffffff", "#ffea8a", "#eb7536"], start=(338, CY - 26), end=(452, CY), edge=ip.INK, width=7)
    _draw_four_point_diamond(c, (118, CY), 26, 34, ["#fffdf0", "#ffda78"], edge=ip.INK, edge_width=4)
    return _finish(c, is_buff=True, seed=707)


def draw_delayed_perfume_refill_power() -> Image.Image:
    """延迟调香: Open-silhouette winged gold hourglass seated on a brass cradle over a glass perfume flask."""
    c = ip.new_power_canvas(SIZE)
    # NO shield backing — pure open heirloom silhouette: winged hourglass + brass cradle + perfume flask!
    # Swept golden feather wings sprouting seamlessly directly out of the brass waist collar
    for sx in (-1, 1):
        wing = ip.catmull_rom_points([
            (CX + sx * 44, 240), (CX + sx * 124, 174), (CX + sx * 204, 152),
            (CX + sx * 176, 206), (CX + sx * 188, 226), (CX + sx * 144, 254), (CX + sx * 44, 256),
        ], steps=8, closed=True)
        ip.draw_polygon(c, wing, [ip.GOLD_HI, ip.GOLD_LIGHT, ip.GOLD, ip.GOLD_DARK], start=(CX + sx * 44, 246), end=(CX + sx * 204, 160), edge=ip.INK, width=7)
        ip.draw_stroke(c, [(CX + sx * 76, 238), (CX + sx * 168, 182)], ip.GOLD_HI, 3.5, opacity=0.80)
        ip.draw_stroke(c, [(CX + sx * 78, 248), (CX + sx * 150, 222)], "#b4693a", 3.0, opacity=0.65)

    # Full brass cradle frame linking top cap → curved side columns → bottom crossbar seated directly on flask collar!
    for sx in (-1, 1):
        px = CX + sx * 96
        arm = ip.bezier_points((px, 84), (px + sx * 8, 176), (CX + sx * 82, 268), (CX + sx * 36, 304), steps=24)
        ip.draw_ribbon(c, arm, [18, 16, 15, 16], [ip.GOLD_HI, ip.GOLD, ip.GOLD_MID, ip.GOLD_DARK], edge=ip.INK, edge_width=6)

    # Upper hourglass crystal bulb holding rich glowing amber perfume
    top_bulb = ip.catmull_rom_points([
        (174, 88), (338, 88), (328, 164), (274, 228), (CX, 242), (238, 228), (184, 164),
    ], steps=10, closed=True)
    ip.draw_polygon(c, top_bulb, ["#f4fbff", "#c5cbe6", "#6b5f87"], start=(180, 88), end=(332, 238), edge=ip.INK, width=8)
    liq_top = ip.catmull_rom_points([
        (192, 136), (320, 136), (314, 162), (270, 220), (CX, 234), (242, 220), (198, 162),
    ], steps=8, closed=True)
    ip.draw_polygon(c, liq_top, ["#fff6cc", "#ffbe52", "#c96f28"], radial_center=(238, 166), radial_radius=100, edge=None)
    ip.draw_ellipse(c, (192, 126, 320, 146), ["#fffde8", "#ffd479"], opacity=0.88)
    ip.draw_stroke(c, ip.bezier_points((194, 106), (198, 150), (216, 190)), "#ffffff", 7.0, opacity=0.78)

    # Ornate gold top cap & sculpted waist collar
    ip.draw_rounded_rect(c, (140, 62, 372, 96), 14, ip.GOLD_RAMP, start=(140, 62), end=(372, 96), edge=ip.INK, width=8)
    ip.draw_rounded_rect(c, (212, 228, 300, 256), 10, ip.GOLD_RAMP, start=(212, 228), end=(300, 256), edge=ip.INK, width=7)

    # Luminous falling honey-amber droplet clearly visible in the cradle window between waist and flask neck!
    drop = ip.catmull_rom_points([(CX, 258), (271, 282), (CX, 302), (241, 282)], steps=8, closed=True)
    ip.draw_polygon(c, drop, ["#fffef0", "#ffd66b", "#d97a26"], edge=ip.INK, width=5)

    # Lower brass crossbar collar joining hourglass cradle straight onto the perfume flask neck!
    ip.draw_glass_vial(
        c, center=(CX, 386), radius=76,
        liquid_colors=["#fff5cc", "#ffb84d", "#cc6b24", "#6e2e1d"],
        fill_ratio=0.60, glass_tint="#eef6ff", edge=ip.INK, edge_width=8,
        neck_height=22, stopper_colors=ip.GOLD_RAMP,
    )
    # Securely joined cradle collar clasp hugging the flask shoulders
    ip.draw_rounded_rect(c, (212, 294, 300, 316), 8, ip.GOLD_RAMP, start=(212, 294), end=(300, 316), edge=ip.INK, width=7)
    ip.draw_arc_band(c, (CX, 386), 68, 82, 20, 160, ip.GOLD_RAMP, edge=ip.INK, edge_width=6, grad_start=(182, 392), grad_end=(330, 456))
    _draw_four_point_diamond(c, (CX, 392), 20, 26, ["#fffdf5", "#ffda80"], edge=ip.INK, edge_width=4)
    ip.draw_glint(c, (348, 120), 16, 20, "#fff4c2", glow=False)
    ip.draw_glint(c, (158, 358), 14, 18, "#fffbe8", glow=False)
    return _finish(c, is_buff=True, seed=708)


# ---------------------------------------------------------------------------
# Registry & batch export
# ---------------------------------------------------------------------------

PAINTERS = {
    "reverie_never_end_power": draw_reverie_never_end_power,
    "phantom_comrade_power": draw_phantom_comrade_power,
    "blue_night_power": draw_blue_night_power,
    "science_in_peace_power": draw_science_in_peace_power,
    "last_call_power": draw_last_call_power,
    "somnoire_hidden_power": draw_somnoire_hidden_power,
    "meta_somnoire_charisma_power": draw_meta_somnoire_charisma_power,
    "encirclement_power": draw_encirclement_power,
    "no_reason_we_war_power": draw_no_reason_we_war_power,
    "cherish_instrument_power": draw_cherish_instrument_power,
    "all_delivered_power": draw_all_delivered_power,
    "war_caster_power": draw_war_caster_power,
    "white_bloom_turn_ac_power": draw_white_bloom_turn_ac_power,
    "defend_turn_ac_power": draw_defend_turn_ac_power,
    "meta_somnoire_turn_ac_power": draw_meta_somnoire_turn_ac_power,
    "white_bloom_in_ruins_power": draw_white_bloom_in_ruins_power,
    "creep_closer_power": draw_creep_closer_power,
    "creep_closer_temp_crit_power": draw_creep_closer_temp_crit_power,
    "delayed_perfume_refill_power": draw_delayed_perfume_refill_power,
}


def main(contact_sheet_path: str | None = None, only_key: str | None = None) -> None:
    manifest = json.loads(MANIFEST_PATH.read_text(encoding="utf-8"))
    entries = manifest["power_assignments"]["powers-d"]
    if only_key:
        entries = [e for e in entries if e["asset_key"] == only_key]
        if not entries:
            raise KeyError(f"Key not found in powers-d manifest: {only_key}")
    exported_paths: list[Path] = []
    labels: list[str] = []

    for entry in entries:
        key = entry["asset_key"]
        if key not in PAINTERS:
            raise KeyError(f"Missing painter for manifest key: {key}")
        master = PAINTERS[key]()
        out_path = ip.export_power(master, key, size=128, fill_ratio=0.89)
        exported_paths.append(out_path)
        tag = "BUF" if entry["is_buff"] else "DEB"
        labels.append(f"[{tag}] {key}")
        print(f"Exported {out_path.name} ({master.size[0]}px -> 128px)")

    if contact_sheet_path:
        sheet = ip.make_contact_sheet(
            exported_paths,
            contact_sheet_path,
            labels=labels,
            bg_colors=("#1b1524", "#ede3d3"),
            sizes=(128, 48, 32),
            cols=1 if len(exported_paths) == 1 else 5,
            title=f"Piano rev — 128/48/32" if only_key else "Lily powers-d (Wave 5-7, 19 icons) rev 2 — 128 / 48 / 32px",
        )
        print(f"Contact sheet saved: {sheet}")


if __name__ == "__main__":
    import argparse
    parser = argparse.ArgumentParser()
    parser.add_argument("contact_sheet", nargs="?", default=None)
    parser.add_argument("--only", default=None)
    args = parser.parse_args()
    main(args.contact_sheet, only_key=args.only)
