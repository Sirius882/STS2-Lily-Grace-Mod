"""Paint Lily's Wave 3 & Wave 4 visible power icons (batch C, 16 icons) — v2 polished.

Pure procedural painting with Pillow, NumPy, and OpenCV on 512x512 masters,
using the shared style toolkit in icon_painter.py.
Outputs ONLY the 16 asset keys assigned to powers-c in manifest.json.
"""
from __future__ import annotations

import math
import sys
from pathlib import Path

import cv2
import numpy as np
from PIL import Image, ImageFilter

SCRIPT_DIR = Path(__file__).resolve().parent
if str(SCRIPT_DIR) not in sys.path:
    sys.path.insert(0, str(SCRIPT_DIR))

import icon_painter as ip

S = 512
CX, CY = 256.0, 256.0
ARTIFACT_SHEET = Path(
    r"C:\Users\qhd\.gemini\antigravity\brain\fa2e8034-eaca-49a3-a07c-073fa8df61b4\powers_c_sheet.png"
)


# ---------------------------------------------------------------------------
# Local painting helpers for luxury micro-craft (bevels, sheen, masks, rays)
# ---------------------------------------------------------------------------

def _rot(pt: tuple[float, float], angle_deg: float, origin: tuple[float, float] = (CX, CY)) -> tuple[float, float]:
    a = math.radians(angle_deg)
    ca, sa = math.cos(a), math.sin(a)
    dx, dy = pt[0] - origin[0], pt[1] - origin[1]
    return (origin[0] + dx * ca - dy * sa, origin[1] + dx * sa + dy * ca)


def _rot_pts(pts: list[tuple[float, float]], angle_deg: float, origin: tuple[float, float] = (CX, CY)) -> list[tuple[float, float]]:
    return [_rot(p, angle_deg, origin) for p in pts]


def _ellipse_pts(
    cx: float,
    cy: float,
    rx: float,
    ry: float,
    angle_deg: float = 0.0,
    start_deg: float = 0.0,
    end_deg: float = 360.0,
    steps: int = 64,
) -> list[tuple[float, float]]:
    angs = np.deg2rad(np.linspace(start_deg, end_deg, max(4, steps), endpoint=abs(end_deg - start_deg) < 359.5))
    return [_rot((cx + math.cos(a) * rx, cy + math.sin(a) * ry), angle_deg, (cx, cy)) for a in angs]


def _radial_burst_pts(
    cx: float,
    cy: float,
    r_outer: float,
    r_inner: float,
    spikes: int,
    phase_deg: float = -90.0,
    alt_scale: float = 1.0,
) -> list[tuple[float, float]]:
    pts: list[tuple[float, float]] = []
    for i in range(spikes * 2):
        ang = math.radians(phase_deg + i * 180.0 / spikes)
        if i % 2 == 0:
            rr = r_outer * (1.0 if (i // 2) % 2 == 0 else alt_scale)
        else:
            rr = r_inner
        pts.append((cx + math.cos(ang) * rr, cy + math.sin(ang) * rr))
    return pts


def _intersect_masks(m1: Image.Image, m2: Image.Image) -> Image.Image:
    return Image.fromarray(np.minimum(np.asarray(m1), np.asarray(m2)))


def _subtract_masks(m1: Image.Image, m2: Image.Image) -> Image.Image:
    return Image.fromarray(np.maximum(0, np.asarray(m1, dtype=np.int16) - np.asarray(m2, dtype=np.int16)).astype(np.uint8))


def _crescent_mask(
    size: tuple[int, int],
    cx: float,
    cy: float,
    r_outer: float,
    dx_cut: float,
    dy_cut: float,
    r_cut: float,
) -> Image.Image:
    outer = ip.ellipse_mask(size, (cx - r_outer, cy - r_outer, cx + r_outer, cy + r_outer))
    cut = ip.ellipse_mask(size, (cx + dx_cut - r_cut, cy + dy_cut - r_cut, cx + dx_cut + r_cut, cy + dy_cut + r_cut))
    return _subtract_masks(outer, cut)


def _draw_mask_with_outline(
    canvas: Image.Image,
    mask: Image.Image,
    colors: str | list[str],
    edge: str = ip.INK,
    edge_width: int = 8,
    start: tuple[float, float] | None = None,
    end: tuple[float, float] | None = None,
    radial_center: tuple[float, float] | None = None,
    radial_radius: float | None = None,
    opacity: float = 1.0,
) -> None:
    if edge_width > 0:
        arr = np.asarray(mask)
        k = edge_width * 2 + 1
        dil = cv2.dilate(arr, cv2.getStructuringElement(cv2.MORPH_ELLIPSE, (k, k)))
        ip._apply_fill(canvas, Image.fromarray(dil), edge, opacity=opacity)
    ip._apply_fill(
        canvas,
        mask,
        colors,
        start=start,
        end=end,
        radial_center=radial_center,
        radial_radius=radial_radius,
        opacity=opacity,
    )


def _draw_gem_diamond(
    canvas: Image.Image,
    cx: float,
    cy: float,
    rx: float,
    ry: float,
    pal: list[str],
    frame_pal: list[str] | None = None,
    edge_w: float = 6.0,
    tilt_deg: float = 0.0,
) -> None:
    """Faceted jewel diamond with specular upper-left plane and gold setting."""
    outer = _rot_pts([(cx, cy - ry), (cx + rx, cy), (cx, cy + ry), (cx - rx, cy)], tilt_deg, (cx, cy))
    inner = _rot_pts(
        [(cx, cy - ry * 0.72), (cx + rx * 0.68, cy), (cx, cy + ry * 0.72), (cx - rx * 0.68, cy)],
        tilt_deg,
        (cx, cy),
    )
    if frame_pal is not None:
        ip.draw_polygon(canvas, outer, frame_pal, start=outer[3], end=outer[1], edge=ip.INK, width=edge_w)
        mid = _rot_pts(
            [(cx, cy - ry * 0.80), (cx + rx * 0.78, cy), (cx, cy + ry * 0.80), (cx - rx * 0.78, cy)],
            tilt_deg,
            (cx, cy),
        )
        ip.draw_metallic_bevel(canvas, outer, frame_pal, inner_ratio=0.18, edge=ip.INK, edge_width=max(2.0, edge_w * 0.5))
        gem_pts = mid
    else:
        gem_pts = outer
    n, e, s, w = gem_pts
    c = (cx, cy)
    p0, p1, p2, p3, p4 = (pal[min(i, len(pal) - 1)] for i in range(5))
    ip.draw_polygon(canvas, [n, w, c], [p0, p1], start=n, end=c, edge=ip.INK, width=max(2.0, edge_w * 0.4))
    ip.draw_polygon(canvas, [n, e, c], [p1, p2], start=n, end=e, edge=ip.INK, width=max(2.0, edge_w * 0.4))
    ip.draw_polygon(canvas, [w, s, c], [p2, p3], start=w, end=s, edge=ip.INK, width=max(2.0, edge_w * 0.4))
    ip.draw_polygon(canvas, [e, s, c], [p3, p4], start=c, end=s, edge=ip.INK, width=max(2.0, edge_w * 0.4))
    t_n, t_e, t_s, t_w = inner
    ip.draw_polygon(canvas, [t_n, t_e, t_s, t_w], [p0, p1, p2], start=t_n, end=t_s, edge=p0, width=1.8)
    ip.draw_polygon(
        canvas,
        [t_n, (t_n[0] * 0.4 + t_w[0] * 0.6, t_n[1] * 0.4 + t_w[1] * 0.6), c, (t_n[0] * 0.55 + t_e[0] * 0.45, t_n[1] * 0.55 + t_e[1] * 0.45)],
        "#ffffff68",
    )


def _draw_lily_bloom(
    canvas: Image.Image,
    cx: float,
    cy: float,
    scale: float,
    petal_pal: list[str],
    vein_col: str,
    core_col: str = ip.GOLD_LIGHT,
    rot_deg: float = 0.0,
    petals: int = 5,
    edge_w: float = 5.0,
    stamen_col: str = ip.GOLD,
    petal_width: float = 56.0,
) -> None:
    """Painterly sculpted lily blossom matching lily_in_full_bloom.png craft."""
    for i in range(petals):
        ang = rot_deg - 90.0 + i * (360.0 / petals)
        rad = math.radians(ang)
        tip = (cx + math.cos(rad) * 110 * scale, cy + math.sin(rad) * 110 * scale)
        base = (cx + math.cos(rad) * 8 * scale, cy + math.sin(rad) * 8 * scale)
        curve = 0.14 if i % 2 == 0 else -0.14
        ip.draw_petal(
            canvas,
            base,
            tip,
            width=petal_width * scale,
            curve=curve,
            colors=petal_pal,
            vein_color=vein_col,
            edge=ip.INK,
            edge_width=edge_w,
        )
    r_core = 36 * scale
    ip.draw_ellipse(
        canvas,
        (cx - r_core, cy - r_core, cx + r_core, cy + r_core),
        [ip.GOLD_HI, core_col, ip.rgba(core_col, 0)],
        radial_center=(cx, cy),
        radial_radius=r_core,
    )
    for j in range(5):
        a = math.radians(rot_deg - 90.0 + j * 72.0 + 26.0)
        sx, sy = cx + math.cos(a) * 40 * scale, cy + math.sin(a) * 40 * scale
        ip.draw_stroke(canvas, [(cx, cy), (sx, sy)], ip.INK, max(2.2, 5.5 * scale))
        ip.draw_stroke(canvas, [(cx, cy), (sx, sy)], stamen_col, max(1.4, 3.0 * scale))
        anther = 8.5 * scale
        ip.draw_polygon(
            canvas,
            [
                (sx + math.cos(a) * anther * 1.4, sy + math.sin(a) * anther * 1.4),
                (sx - math.sin(a) * anther * 0.75, sy + math.cos(a) * anther * 0.75),
                (sx - math.cos(a) * anther * 1.1, sy - math.sin(a) * anther * 1.1),
                (sx + math.sin(a) * anther * 0.75, sy - math.cos(a) * anther * 0.75),
            ],
            [ip.GOLD_HI, ip.GOLD, ip.GOLD_DARK],
            start=(sx - anther, sy - anther),
            end=(sx + anther, sy + anther),
            edge=ip.INK,
            width=max(1.2, 2.2 * scale),
        )


def _draw_lily_medallion_bg(
    canvas: Image.Image,
    cx: float,
    cy: float,
    r: float,
    inner_pal: list[str],
    rim_pal: list[str] = ip.GOLD_RAMP,
    edge_w: float = 7.0,
) -> None:
    ip.draw_ellipse(
        canvas,
        (cx - r, cy - r, cx + r, cy + r),
        rim_pal,
        start=(cx - r * 0.7, cy - r * 0.8),
        end=(cx + r * 0.7, cy + r * 0.8),
        edge=ip.INK,
        width=edge_w,
    )
    ir = r * 0.86
    ip.draw_ellipse(
        canvas,
        (cx - ir, cy - ir, cx + ir, cy + ir),
        inner_pal,
        radial_center=(cx - ir * 0.25, cy - ir * 0.3),
        radial_radius=ir * 1.35,
        edge=ip.INK,
        width=max(3.0, edge_w * 0.55),
    )


def _draw_sheen_streak(canvas: Image.Image, p0: tuple[float, float], p1: tuple[float, float], width: float, alpha: int = 110) -> None:
    ip.draw_stroke(canvas, [p0, p1], (255, 252, 240, alpha), width=width)


def _finalize_power(canvas: Image.Image, is_buff: bool, seed: int) -> Image.Image:
    """Add rim light, crisp Buff/Debuff badge contour, trim faint glow tail, add subtle grain."""
    ip.add_rim_light(canvas, light_dir=(-0.65, -0.76), color="#fff4d6" if is_buff else "#ff99aa", strength=0.34, sigma=3.0)
    ip.add_power_badge_rim(canvas, is_buff=is_buff, ink_width=10, rim_width=6, glow_sigma=5.0)
    arr = np.asarray(canvas).copy()
    arr[arr[..., 3] < 24] = 0
    canvas = Image.fromarray(arr, "RGBA")
    ip.add_grain(canvas, sigma=2.1, seed=seed)
    return canvas


# ---------------------------------------------------------------------------
# 1. ready_power — 坠于幻梦摇篮 (Into the Dream Cradle) | Buff | Skills DC+
# ---------------------------------------------------------------------------
def draw_ready_power() -> Image.Image:
    c = ip.new_power_canvas()
    # Starry twilight velvet disc behind crescent
    ip.draw_ellipse(
        c, (96, 94, 416, 414),
        ["#5c438a", "#322256", "#1d1336", "#140c26"],
        radial_center=(230, 200), radial_radius=190,
        edge=ip.INK, width=7,
    )
    # Delicate gold constellation arc inside upper twilight sky
    ip.draw_arc_band(c, (256, 254), 130, 138, 212, 350, [ip.GOLD_LIGHT, ip.GOLD, ip.GOLD_DARK], edge=None, edge_width=0)
    for px, py, pr in ((165, 165, 6), (225, 132, 5), (324, 150, 6), (370, 216, 5)):
        ip.draw_ellipse(c, (px - pr, py - pr, px + pr, py + pr), [ip.GOLD_HI, ip.GOLD])

    # Pillowy twilight dream clouds nestled in the bottom hollow of the moon (no owl-eye dots!)
    for ccx, ccy, crx, cry, pal in (
        (194, 336, 52, 32, ["#e9dcfa", "#a890d4", "#6b529c"]),
        (316, 338, 48, 30, ["#dfd0f5", "#9b84c9", "#5c448a"]),
        (254, 344, 66, 34, ["#fff7f0", "#d9c8f0", "#8b72ba"]),
    ):
        ip.draw_ellipse(c, (ccx - crx, ccy - cry, ccx + crx, ccy + cry), pal, start=(ccx, ccy - cry), end=(ccx, ccy + cry), edge=ip.INK, width=5)

    # Sweeping ivory-and-champagne crescent cradle moon
    cr_mask = _crescent_mask((S, S), 250, 268, 178, 36, -58, 146)
    _draw_mask_with_outline(
        c, cr_mask,
        [ip.IVORY_HI, ip.GOLD_LIGHT, ip.GOLD, ip.GOLD_MID, ip.GOLD_DARK],
        edge=ip.INK, edge_width=9,
        start=(110, 140), end=(380, 410),
    )
    inner_cr = _crescent_mask((S, S), 250, 268, 158, 32, -54, 134)
    ip.fill_mask_linear(c, inner_cr, [ip.GOLD_HI, ip.IVORY, "#d9b583"], (105, 220), (350, 390), opacity=0.42)

    # Hanging fine chain & pearl star tassel on right crescent horn
    ip.draw_stroke(c, [(396, 178), (396, 232)], ip.INK, 7)
    ip.draw_stroke(c, [(396, 178), (396, 232)], ip.GOLD_LIGHT, 3)
    ip.draw_glint(c, (396, 242), 23, 25, color=ip.GOLD_LIGHT, points=4, glow=True)

    # Larger luminous amethyst DC+ rune crystal cradling center
    ip.add_glow_circle(c, (268, 224), 104, "#c59aff", intensity=0.62, behind=False)
    halo = ip.new_power_canvas()
    ip.draw_arc_band(halo, (268, 224), 76, 86, 0, 360, [ip.GOLD_HI, ip.GOLD, ip.GOLD_DARK], edge=ip.INK, edge_width=3)
    halo = halo.resize((S, 230), Image.Resampling.LANCZOS)
    halo_pad = ip.new_power_canvas()
    halo_pad.paste(halo, (0, 109))
    c.alpha_composite(halo_pad.rotate(-18, resample=Image.Resampling.BICUBIC, center=(268, 224)))

    _draw_gem_diamond(
        c, 268, 222, 68, 92,
        pal=["#f8ecff", "#cb9df7", "#844ec4", "#46236e", "#281340"],
        frame_pal=ip.GOLD_RAMP,
        edge_w=6.5,
    )
    # Crisp luminous '+' rune (DC+)
    ip.draw_stroke(c, [(268, 196), (268, 248)], ip.INK_DEEP, 18)
    ip.draw_stroke(c, [(244, 222), (292, 222)], ip.INK_DEEP, 18)
    ip.draw_stroke(c, [(268, 198), (268, 246)], ip.GOLD_HI, 10)
    ip.draw_stroke(c, [(246, 222), (290, 222)], ip.GOLD_HI, 10)

    ip.draw_glint(c, (162, 168), 24, 30, color=ip.GOLD_HI, glow=True)
    ip.draw_glint(c, (346, 130), 18, 22, color=ip.LAVENDER, glow=True)
    return _finalize_power(c, is_buff=True, seed=301)


# ---------------------------------------------------------------------------
# 2. no_hurt_to_you_power — 你也不要受伤哦 (You Stay Safe, Too) | Buff | AC Shield
# ---------------------------------------------------------------------------
def draw_no_hurt_to_you_power() -> Image.Image:
    c = ip.new_power_canvas()
    r_out = 166.0
    ip.draw_ellipse(
        c, (CX - r_out, CY - r_out - 6, CX + r_out, CY + r_out - 6),
        ip.GOLD_RAMP, start=(120, 100), end=(390, 390), edge=ip.INK, width=9,
    )
    # Top fleur/pearl shield crown notch
    ip.draw_polygon(c, [(CX, 66), (CX + 26, 98), (CX, 118), (CX - 26, 98)], [ip.GOLD_HI, ip.GOLD, ip.GOLD_DARK], start=(CX - 20, 68), end=(CX + 20, 118), edge=ip.INK, width=6)
    for ang in (-135, -45, 45, 135):
        rx = CX + math.cos(math.radians(ang)) * 144
        ry = CY - 6 + math.sin(math.radians(ang)) * 144
        ip.draw_ellipse(c, (rx - 12, ry - 12, rx + 12, ry + 12), [ip.GOLD_HI, ip.GOLD, ip.GOLD_DARK], edge=ip.INK, width=3)

    r_in = 128.0
    ip.draw_ellipse(
        c, (CX - r_in, CY - r_in - 6, CX + r_in, CY + r_in - 6),
        ["#dceeff", "#78a9e0", "#3a5fa8", "#243566", "#1a2042"],
        radial_center=(212, 188), radial_radius=190,
        edge=ip.INK, width=6,
    )
    ip.draw_arc_band(c, (CX, CY - 6), 92, 114, 198, 265, ["#ffffffcc", "#dceeff20"], edge=None, edge_width=0)
    boss_pts = [(CX, 162), (CX + 38, 196), (CX, 240), (CX - 38, 196)]
    ip.draw_polygon(c, boss_pts, [ip.GOLD_HI, ip.GOLD_LIGHT, ip.GOLD_MID], start=(220, 160), end=(290, 240), edge=ip.INK, width=5)

    # Flowing plush blush-rose & ivory silk scarf tails with soft shading
    back_tail_l = ip.bezier_points((126, 286), (110, 344), (106, 392), (144, 422), 28)
    back_tail_r = ip.bezier_points((380, 286), (396, 344), (402, 392), (366, 420), 28)
    ip.draw_ribbon(c, back_tail_l, [58, 48, 54, 34], ["#d97897", "#a84a6b", "#6e2a45"], edge=ip.INK, edge_width=7)
    ip.draw_ribbon(c, back_tail_r, [56, 48, 54, 34], ["#f2adc0", "#c96688", "#8d3a58"], edge=ip.INK, edge_width=7)
    # Soft gold hem trim along scarf tails
    ip.draw_stroke(c, back_tail_l, ip.GOLD_LIGHT, 4, opacity=0.75)
    ip.draw_stroke(c, back_tail_r, ip.GOLD_LIGHT, 4, opacity=0.75)

    # Billowing front silk wrap with warm plush highlight fold
    wrap_pts = ip.bezier_points((88, 246), (185, 342), (330, 338), (424, 242), 36)
    ip.draw_ribbon(
        c, wrap_pts, [50, 78, 82, 54],
        [ip.IVORY_HI, "#fcdde6", "#e89ab2", "#b85576"],
        edge=ip.INK, edge_width=8, start=(256, 246), end=(256, 366),
    )
    fold_mid = ip.bezier_points((102, 260), (192, 338), (324, 334), (412, 254), 36)
    ip.draw_stroke(c, fold_mid, "#9e3f6055", 10)
    trim_pts = ip.bezier_points((98, 252), (192, 334), (324, 330), (414, 246), 36)
    ip.draw_stroke(c, trim_pts, ip.GOLD_LIGHT, 5.5, opacity=0.92)
    hi_pts = ip.bezier_points((108, 234), (195, 302), (318, 300), (404, 228), 36)
    ip.draw_stroke(c, hi_pts, "#fff9f5dd", 9)

    # Pearl lily brooch pinning center of scarf
    _draw_lily_bloom(
        c, 256, 304, 0.58,
        petal_pal=[ip.IVORY_HI, ip.IVORY, "#f2c4d4"],
        vein_col=ip.GOLD_MID, core_col=ip.GOLD_LIGHT, rot_deg=18, edge_w=4.5,
    )
    ip.draw_glint(c, (176, 152), 20, 26, color="#ffffff", glow=True)
    ip.draw_glint(c, (340, 212), 15, 20, color=ip.GOLD_HI, glow=True)
    return _finalize_power(c, is_buff=True, seed=302)


# ---------------------------------------------------------------------------
# 3. quietly_approach_power — 做好准备了吗？ (Ready?) | Buff | Bonus Atk Dice
# ---------------------------------------------------------------------------
def draw_quietly_approach_power() -> Image.Image:
    c = ip.new_power_canvas()
    # Sculpted twilight halo medallion framing target reticle (nudged up slightly for open gun silhouette)
    ip.draw_ellipse(
        c, (124, 72, 412, 360),
        ["#4c3a75", "#2b1e4a", "#170e2b"],
        radial_center=(272, 184), radial_radius=162,
        edge=ip.INK, width=7,
    )
    # Bright crisp golden sight ring & crosshair spikes around die
    rcx, rcy = 278.0, 178.0
    ip.draw_arc_band(c, (rcx, rcy), 98, 110, 0, 360, [ip.GOLD_HI, ip.GOLD, ip.GOLD_DARK], edge=ip.INK, edge_width=3)
    for dx, dy in ((0, -1), (1, 0), (0, 1), (-1, 0)):
        p0 = (rcx + dx * 76, rcy + dy * 76)
        p1 = (rcx + dx * 124, rcy + dy * 124)
        ip.draw_stroke(c, [p0, p1], ip.INK, 14)
        ip.draw_stroke(c, [p0, p1], ip.GOLD_HI, 6)

    # Radiant sapphire-gold crosshair d20 hovering crisply above the revolver barrel!
    ip.add_glow_circle(c, (rcx, rcy), 84, ip.CYAN_GLOW, intensity=0.58, behind=False)
    ip.draw_d20_silhouette(
        c, (rcx, rcy), 78,
        palette=[ip.ICE_BLUE, ip.DAWN_BLUE, ip.SAPPHIRE, "#243566", ip.ABYSS],
        frame_colors=ip.GOLD_RAMP,
        edge=ip.INK, edge_width=6.5,
        rotation_deg=12,
    )
    ip.draw_glint(c, (rcx, rcy), 42, 42, color=ip.GOLD_HI, points=4, glow=True)

    # Unmistakable classic Requiem-style revolver spanning boldly across the lower half!
    # 1. Trigger guard loop tucked beneath the receiver
    guard = ip.bezier_points((182, 344), (192, 390), (242, 390), (254, 348), 22)
    ip.draw_stroke(c, guard, ip.INK, 18)
    ip.draw_stroke(c, guard, ip.SILVER_LIGHT, 8)
    # Curved tiny gold trigger inside guard
    trig = ip.bezier_points((214, 344), (218, 360), (210, 370), (206, 372), 12)
    ip.draw_stroke(c, trig, ip.GOLD_HI, 6)

    # 2. Angled ergonomic grip sweeping down-left (ivory/plum inlay!)
    grip_pts = ip.bezier_points((128, 326), (112, 360), (96, 396), (92, 420), 16)
    grip_pts += [(146, 430), (168, 392), (186, 356), (178, 322)]
    ip.draw_polygon(c, grip_pts, [ip.PLUM, "#482a59", "#2a1738", "#1a0e26"], start=(110, 324), end=(156, 430), edge=ip.INK, width=8)
    # Warm ivory-pearl side grip panel (classic Requiem handle signature!)
    inlay = [(134, 342), (108, 412), (138, 418), (166, 354)]
    ip.draw_polygon(c, inlay, [ip.IVORY_HI, "#e8d8ee", "#b59cc9"], start=(130, 342), end=(138, 418), edge=ip.GOLD_LIGHT, width=3.5)
    # Gold butt cap
    ip.draw_stroke(c, [(94, 420), (146, 430)], ip.GOLD, 9)

    # 3. Compact angled cocked hammer spur sticking crisply back-left (NOT a tall thumb!)
    spur_pts = [(154, 304), (130, 282), (112, 266), (122, 256), (144, 270), (168, 290), (182, 304)]
    ip.draw_polygon(c, spur_pts, [ip.GOLD_HI, ip.SILVER_HI, ip.SILVER, ip.SILVER_DARK], start=(118, 256), end=(176, 304), edge=ip.INK, width=7)

    # 4. Crisp horizontal-angled revolver receiver frame
    frame_pts = [(146, 314), (168, 292), (288, 288), (294, 344), (242, 352), (168, 352)]
    ip.draw_polygon(c, frame_pts, [ip.SILVER_HI, "#dcd2f0", ip.SILVER_MID, ip.SILVER_DARK], start=(160, 288), end=(280, 352), edge=ip.INK, width=8)

    # 5. Long unmistakable tapered barrel stretching right from x=280 to x=430!
    # Lower violet underlug / shroud (echoes requiem.png!)
    underlug = [(284, 314), (414, 308), (410, 330), (284, 338)]
    ip.draw_polygon(c, underlug, ["#c79bf0", ip.VIOLET, ip.PLUM, ip.ABYSS], start=(284, 310), end=(410, 338), edge=ip.INK, width=7)
    # Upper gleaming pearl-silver barrel rib
    barrel_top = [(276, 288), (424, 284), (428, 312), (280, 318)]
    ip.draw_polygon(c, barrel_top, [ip.SILVER_HI, "#f5efff", ip.SILVER_LIGHT, ip.SILVER_MID], start=(280, 284), end=(426, 316), edge=ip.INK, width=8)
    # Sharp gold front sight blade on muzzle
    ip.draw_polygon(c, [(398, 284), (414, 266), (422, 284)], [ip.GOLD_HI, ip.GOLD, ip.GOLD_DARK], edge=ip.INK, width=5)
    # Crisp vertical muzzle lip highlight + barrel sheen
    ip.draw_stroke(c, [(288, 296), (416, 292)], "#ffffffe6", 5.5)
    ip.draw_stroke(c, [(426, 286), (429, 310)], ip.INK_DEEP, 7)
    # Tiny glowing purple-gold muzzle spark hint
    ip.draw_glint(c, (434, 298), 16, 20, color=ip.GOLD_HI, points=4, glow=True)

    # 6. Fluted silver revolving cylinder inset cleanly in the frame!
    ip.draw_rounded_rect(c, (194, 294, 268, 344), 10, [ip.SILVER_HI, "#ede6f7", ip.SILVER_MID, ip.SILVER_DARK], start=(230, 294), end=(230, 344), edge=ip.INK, width=6.5)
    for fx in (212, 231, 250):
        ip.draw_stroke(c, [(fx, 304), (fx, 334)], ip.PLUM, 6)
        ip.draw_stroke(c, [(fx - 2, 305), (fx - 2, 333)], ip.SILVER_HI, 2)
    # Tiny gold crest dot on cylinder center
    ip.draw_ellipse(c, (226, 314, 236, 324), [ip.GOLD_HI, ip.GOLD])

    ip.draw_glint(c, (118, 254), 18, 22, color=ip.GOLD_LIGHT, points=4, glow=True)
    return _finalize_power(c, is_buff=True, seed=303)


# ---------------------------------------------------------------------------
# 4. woven_phantasm_power — 编织的梦之魇影 (Woven Phantasm) | Buff (Offense Twin)
# ---------------------------------------------------------------------------
def draw_woven_phantasm_power() -> Image.Image:
    c = ip.new_power_canvas()
    _draw_lily_medallion_bg(
        c, CX, CY, 172,
        inner_pal=["#692752", "#3a1638", "#1d0d29"],
        rim_pal=[ip.GOLD_LIGHT, ip.CRIMSON, ip.GOLD_DARK, "#581b30"],
        edge_w=8,
    )
    # Bold diagonal amber-gold spearhead thrusting upper-right
    spear = [(134, 378), (222, 232), (382, 114), (274, 286)]
    ip.draw_polygon(c, spear, [ip.GOLD_HI, ip.GOLD, ip.GOLD_MID, ip.GOLD_DARK], start=(140, 370), end=(382, 114), edge=ip.INK, width=8)
    ip.draw_polygon(c, [(134, 378), (382, 114), (222, 232)], [ip.GOLD_HI, "#fff1c0", ip.AMBER], start=(200, 220), end=(370, 126), edge=ip.INK, width=3)
    ip.draw_polygon(c, [(134, 378), (274, 286), (382, 114)], ["#c56f32", "#7e372e", "#4b1929"], start=(180, 350), end=(360, 140), edge=ip.INK, width=3)

    # Woven crimson-gold thread loom arcs framing LEFT & BOTTOM half (smooth taper + weave ticks!)
    arc1 = ip.bezier_points((172, 102), (62, 240), (124, 412), (344, 398), 44)
    ip.draw_ribbon(c, arc1, [8, 28, 30, 24, 8], [ip.CRIMSON_HI, ip.CRIMSON, "#8f203d", "#5e1529"], edge=ip.INK, edge_width=5.5)
    # Diagonal golden loom stitch weave crossing the crimson ribbon!
    for i in range(5, len(arc1) - 5, 5):
        p = arc1[i]
        q = arc1[min(len(arc1) - 1, i + 2)]
        ip.draw_stroke(c, [(p[0] - 8, p[1] - 4), (q[0] + 8, q[1] + 4)], ip.GOLD_LIGHT, 4.5, opacity=0.88)
    arc2 = ip.bezier_points((182, 118), (82, 248), (144, 392), (328, 382), 40)
    ip.draw_ribbon(c, arc2, [4, 12, 12, 4], [ip.GOLD_HI, ip.GOLD, ip.GOLD_DARK], edge=ip.INK, edge_width=3.5)

    for tx, ty, bx, by in ((110, 184, 68, 158), (96, 266, 54, 268), (134, 346, 94, 378)):
        ip.draw_polygon(c, [(tx, ty - 12), (bx, by), (tx, ty + 12)], [ip.CRIMSON_HI, ip.CRIMSON, ip.BLOOD], edge=ip.INK, width=4.5)

    # Larger, fuller thorny plum-violet lily blooming boldly across the spear center!
    _draw_lily_bloom(
        c, 242, 260, 1.04,
        petal_pal=["#f0a4e8", "#a84cb5", "#5a216b", "#2d1138"],
        vein_col=ip.GOLD_LIGHT, core_col=ip.EMBER,
        rot_deg=-20, edge_w=5.5, stamen_col=ip.GOLD_HI, petal_width=64.0,
    )
    ip.draw_glint(c, (382, 118), 34, 40, color=ip.GOLD_HI, glow=True)
    ip.draw_glint(c, (176, 206), 18, 22, color="#ffb8dc", glow=True)
    return _finalize_power(c, is_buff=True, seed=304)


# ---------------------------------------------------------------------------
# 5. woven_fairytale_power — 编织的梦之童话 (Woven Fairytale) | Buff (Defense Twin)
# ---------------------------------------------------------------------------
def draw_woven_fairytale_power() -> Image.Image:
    c = ip.new_power_canvas()
    _draw_lily_medallion_bg(
        c, CX, CY, 172,
        inner_pal=["#638fd1", "#345294", "#1b2752"],
        rim_pal=[ip.GOLD_HI, ip.GOLD_LIGHT, ip.DAWN_BLUE, ip.GOLD_DARK],
        edge_w=8,
    )
    # Protective crescent pearl glow neatly tucked inside left half of medallion
    cr = _crescent_mask((S, S), 252, 256, 130, 44, -8, 110)
    _draw_mask_with_outline(c, cr, [ip.IVORY_HI, ip.ICE_BLUE, ip.DAWN_BLUE], edge=ip.INK, edge_width=6, start=(132, 142), end=(256, 386))

    # Woven dawn-blue & gold ribbon halo framing RIGHT & TOP half (mirror twin of Phantasm!)
    arc1 = ip.bezier_points((172, 110), (384, 98), (446, 272), (344, 404), 44)
    ip.draw_ribbon(c, arc1, [8, 28, 30, 24, 8], [ip.ICE_BLUE, ip.DAWN_BLUE, ip.SAPPHIRE, "#243566"], edge=ip.INK, edge_width=5.5)
    for i in range(5, len(arc1) - 5, 5):
        p = arc1[i]
        q = arc1[min(len(arc1) - 1, i + 2)]
        ip.draw_stroke(c, [(p[0] - 8, p[1] - 4), (q[0] + 8, q[1] + 4)], ip.GOLD_HI, 4.5, opacity=0.90)
    arc2 = ip.bezier_points((182, 128), (366, 118), (426, 270), (330, 386), 40)
    ip.draw_ribbon(c, arc2, [4, 12, 12, 4], [ip.GOLD_HI, ip.GOLD_LIGHT, ip.GOLD_MID], edge=ip.INK, edge_width=3.5)

    for px, py in ((306, 108), (388, 174), (402, 266), (364, 354)):
        ip.draw_ellipse(c, (px - 11, py - 11, px + 11, py + 11), [ip.IVORY_HI, ip.GOLD_LIGHT, ip.DAWN_BLUE], edge=ip.INK, width=3.5)

    # Larger luminous ivory-pearl lily blooming inside protective halo
    _draw_lily_bloom(
        c, 250, 260, 1.04,
        petal_pal=[ip.IVORY_HI, "#fff7ed", "#f0e5d8", "#cdd8ee"],
        vein_col=ip.GOLD, core_col=ip.GOLD_HI,
        rot_deg=16, edge_w=5.5, stamen_col=ip.GOLD, petal_width=64.0,
    )
    ip.draw_glint(c, (168, 146), 26, 32, color=ip.GOLD_HI, glow=True)
    ip.draw_glint(c, (342, 336), 18, 22, color=ip.ICE_BLUE, glow=True)
    return _finalize_power(c, is_buff=True, seed=305)


# ---------------------------------------------------------------------------
# 6. express_bullet_power — 梦之童话的落幕 (Fairytale's Finale) | Buff | Crit Mult+
# ---------------------------------------------------------------------------
def draw_express_bullet_power() -> Image.Image:
    c = ip.new_power_canvas()
    # Tighter, bolder golden finale starburst centered around impact zone (308, 200)
    burst_pts = _radial_burst_pts(308, 200, 162, 68, 9, phase_deg=-15, alt_scale=0.78)
    ip.draw_polygon(c, burst_pts, [ip.GOLD_HI, ip.GOLD, ip.AMBER, ip.CRIMSON], radial_center=(308, 200), radial_radius=164, edge=ip.INK, width=8)

    shard_specs = [
        [(324, 96), (366, 70), (360, 130), (328, 134)],
        [(382, 174), (432, 152), (416, 208), (378, 200)],
        [(360, 272), (404, 314), (356, 318), (336, 278)],
        [(234, 102), (208, 66), (260, 76), (258, 118)],
    ]
    for pts in shard_specs:
        ip.draw_polygon(c, pts, [ip.GOLD_HI, ip.GOLD_LIGHT, ip.GOLD_MID], start=pts[0], end=pts[2], edge=ip.INK, width=5.5)

    # Rich violet-amber Requiem trail (clearly legible on BOTH dark and light BGs!)
    trail_bg = ip.bezier_points((66, 422), (132, 368), (190, 314), (244, 266), 24)
    ip.draw_ribbon(c, trail_bg, [18, 52, 82, 92], ["#5b2b9400", "#7d40c7cc", "#d3a1ffdd", "#fff5dc"], edge=None, edge_width=0)
    trail_core = ip.bezier_points((92, 434), (156, 382), (212, 330), (258, 286), 24)
    ip.draw_ribbon(c, trail_core, [10, 28, 40, 44], ["#ffaa4400", "#ffda80cc", "#fffce6"], edge=None, edge_width=0)

    # Bolder gilded-silver bullet spanning heroically through center
    ang = -45.0
    bcx, bcy = 244.0, 268.0
    casing = _rot_pts([(bcx - 148, bcy - 40), (bcx + 14, bcy - 40), (bcx + 14, bcy + 40), (bcx - 148, bcy + 40)], ang, (bcx, bcy))
    ip.draw_polygon(c, casing, [ip.GOLD_HI, ip.GOLD_LIGHT, ip.GOLD_MID, ip.GOLD_SHADE], start=_rot((bcx - 40, bcy - 40), ang, (bcx, bcy)), end=_rot((bcx - 40, bcy + 40), ang, (bcx, bcy)), edge=ip.INK, width=9)
    rim_band = _rot_pts([(bcx - 134, bcy - 44), (bcx - 114, bcy - 44), (bcx - 114, bcy + 44), (bcx - 134, bcy + 44)], ang, (bcx, bcy))
    ip.draw_polygon(c, rim_band, [ip.GOLD_HI, ip.GOLD, ip.GOLD_DARK], start=_rot((bcx - 124, bcy - 44), ang, (bcx, bcy)), end=_rot((bcx - 124, bcy + 44), ang, (bcx, bcy)), edge=ip.INK, width=5.5)

    nose_top = ip.bezier_points((bcx + 14, bcy - 38), (bcx + 92, bcy - 34), (bcx + 144, bcy - 14), (bcx + 174, bcy), 24)
    nose_bot = ip.bezier_points((bcx + 174, bcy), (bcx + 144, bcy + 14), (bcx + 92, bcy + 34), (bcx + 14, bcy + 38), 24)
    nose = _rot_pts(nose_top + nose_bot, ang, (bcx, bcy))
    ip.draw_polygon(c, nose, [ip.SILVER_HI, "#e8ddff", ip.VIOLET, ip.PLUM], start=_rot((bcx + 68, bcy - 38), ang, (bcx, bcy)), end=_rot((bcx + 68, bcy + 38), ang, (bcx, bcy)), edge=ip.INK, width=9)
    _draw_sheen_streak(c, _rot((bcx - 102, bcy - 18), ang, (bcx, bcy)), _rot((bcx + 124, bcy - 15), ang, (bcx, bcy)), 12, 225)
    band = _rot_pts([(bcx + 6, bcy - 42), (bcx + 26, bcy - 42), (bcx + 26, bcy + 42), (bcx + 6, bcy + 42)], ang, (bcx, bcy))
    ip.draw_polygon(c, band, [ip.GOLD_HI, ip.GOLD, ip.GOLD_DARK], start=_rot((bcx + 16, bcy - 42), ang, (bcx, bcy)), end=_rot((bcx + 16, bcy + 42), ang, (bcx, bcy)), edge=ip.INK, width=6)

    ip.draw_glint(c, _rot((bcx + 176, bcy), ang, (bcx, bcy)), 58, 66, color=ip.GOLD_HI, points=4, glow=True)
    return _finalize_power(c, is_buff=True, seed=306)


# ---------------------------------------------------------------------------
# 7. explosive_bullet_power — 中空弹 (Hollow Point) | Buff | True Oblique Cylinder
# ---------------------------------------------------------------------------
def draw_explosive_bullet_power() -> Image.Image:
    c = ip.new_power_canvas()
    # Exact mathematically aligned oblique cylinder axis from rear base to flared hollow nose!
    r_cx, r_cy = 186.0, 324.0
    f_cx, f_cy = 296.0, 206.0
    rx, ry = 114.0, 88.0
    ang = 43.0  # normal aligns cleanly with (f - r) = (110, -118)!

    # Tangent connecting outer arcs cleanly: rear back-arc (0..180) + front top-arc (180..360)
    rear_arc = _ellipse_pts(r_cx, r_cy, rx, ry, angle_deg=ang, start_deg=0, end_deg=180, steps=40)
    front_arc = _ellipse_pts(f_cx, f_cy, rx * 1.04, ry * 1.04, angle_deg=ang, start_deg=180, end_deg=360, steps=40)
    body_pts = rear_arc + front_arc
    ip.draw_polygon(
        c, body_pts,
        ["#ffdf9e", "#da8c43", "#a2522d", "#5e2726", "#331420"],
        start=(110, 210), end=(346, 404), edge=ip.INK, width=9,
    )
    # Crisp copper crimp collar band mid-barrel
    m_cx, m_cy = r_cx * 0.48 + f_cx * 0.52, r_cy * 0.48 + f_cy * 0.52
    collar_pts = _ellipse_pts(m_cx, m_cy, rx * 1.02, ry * 1.02, angle_deg=ang, start_deg=0, end_deg=180, steps=36)
    ip.draw_stroke(c, collar_pts, ip.INK, 14)
    ip.draw_stroke(c, collar_pts, ip.GOLD_LIGHT, 6)

    # Parallel rifled grooves aligned along exact cylinder vector (f - r)!
    for deg in (25, 62, 98, 134, 162):
        p0 = _rot((r_cx + math.cos(math.radians(deg)) * rx * 0.96, r_cy + math.sin(math.radians(deg)) * ry * 0.96), ang, (r_cx, r_cy))
        p1 = _rot((f_cx + math.cos(math.radians(deg)) * rx * 0.96, f_cy + math.sin(math.radians(deg)) * ry * 0.96), ang, (f_cx, f_cy))
        ip.draw_stroke(c, [p0, p1], ip.INK, 7, opacity=0.45)
        ip.draw_stroke(c, [(p0[0] - 3, p0[1] - 3), (p1[0] - 3, p1[1] - 3)], "#ffe6a8", 3, opacity=0.55)

    # Specular golden sheen band along upper-left side of cylinder
    s0 = _rot((r_cx - rx * 0.85, r_cy - ry * 0.15), ang, (r_cx, r_cy))
    s1 = _rot((f_cx - rx * 0.85, f_cy - ry * 0.15), ang, (f_cx, f_cy))
    ip.draw_stroke(c, [s0, s1], "#fff5d288", 16)

    # Front 6-petal serrated hollow-point brass crown facing upper-right!
    rim_pts = []
    steps = 72
    for i in range(steps):
        a = 2 * math.pi * i / steps
        notch = 1.0 + 0.085 * math.cos(a * 6)
        lx = math.cos(a) * rx * 1.12 * notch
        ly = math.sin(a) * ry * 1.12 * notch
        rim_pts.append(_rot((f_cx + lx, f_cy + ly), ang, (f_cx, f_cy)))
    ip.draw_polygon(
        c, rim_pts,
        [ip.GOLD_HI, ip.GOLD_LIGHT, ip.GOLD, ip.GOLD_MID, ip.GOLD_DARK],
        start=(f_cx - 100, f_cy - 90), end=(f_cx + 100, f_cy + 90), edge=ip.INK, width=9,
    )
    # 6 deep petal split notches framing the hollow mouth
    for k in range(6):
        a = k * (math.pi / 3.0) + 0.26
        p_in = _rot((f_cx + math.cos(a) * rx * 0.56, f_cy + math.sin(a) * ry * 0.56), ang, (f_cx, f_cy))
        p_out = _rot((f_cx + math.cos(a) * rx * 1.14, f_cy + math.sin(a) * ry * 1.14), ang, (f_cx, f_cy))
        ip.draw_stroke(c, [p_in, p_out], ip.INK, 10)
        ip.draw_stroke(c, [p_in, p_out], "#ffe8a8", 3.5)

    # Deep concave hollow cavity glowing fiercely molten amber inside!
    cav_pts = _ellipse_pts(f_cx, f_cy, rx * 0.64, ry * 0.64, angle_deg=ang, steps=48)
    ip.draw_polygon(
        c, cav_pts,
        ["#fff8d6", "#ffbe44", "#dc5e22", "#5a141e", "#1e0814"],
        radial_center=(f_cx - 8, f_cy - 6), radial_radius=78,
        edge=ip.INK, width=8,
    )
    star_in = _radial_burst_pts(f_cx, f_cy, 48, 19, 6, phase_deg=15)
    ip.draw_polygon(c, star_in, ["#ffffff", ip.GOLD_HI, ip.AMBER, ip.EMBER], radial_center=(f_cx, f_cy), radial_radius=50, edge=None, width=0)

    ip.draw_glint(c, (f_cx - 72, f_cy - 64), 24, 30, color=ip.GOLD_HI, points=4, glow=True)
    ip.draw_glint(c, (f_cx, f_cy), 30, 34, color="#fffbe8", points=4, glow=True)
    return _finalize_power(c, is_buff=True, seed=307)


# ---------------------------------------------------------------------------
# 8. target_crit_vuln_power — 重击破绽 (Critical Opening) | DEBUFF!
# ---------------------------------------------------------------------------
def draw_target_crit_vuln_power() -> Image.Image:
    c = ip.new_power_canvas()
    ip.draw_ellipse(
        c, (96, 96, 416, 416),
        ["#6a1830", "#3a1024", "#1b0916"],
        radial_center=(256, 256), radial_radius=166,
        edge=ip.INK, width=8,
    )
    for s_deg, e_deg in ((-72, -16), (18, 72), (108, 162), (198, 252)):
        ip.draw_arc_band(
            c, (CX, CY), 126, 152, s_deg, e_deg,
            [ip.CRIMSON_HI, ip.CRIMSON, ip.BLOOD],
            edge=ip.INK, edge_width=5,
        )
    for ang_deg in (-90, 0, 90, 180):
        spike = _rot_pts([(CX - 18, 70), (CX + 18, 70), (CX + 6, 158), (CX, 178), (CX - 6, 158)], ang_deg + 90, (CX, CY))
        ip.draw_polygon(c, spike, [ip.CRIMSON_HI, ip.CRIMSON, "#6f1a2f"], start=spike[0], end=spike[3], edge=ip.INK, width=6)

    ip.add_glow_circle(c, (CX, CY), 96, "#ff5566", intensity=0.60, behind=False)
    left_half = [(CX - 4, 154), (CX - 18, 212), (CX + 10, 258), (CX - 18, 308), (CX - 6, 358), (CX - 94, 256)]
    right_half = [(CX + 14, 154), (CX + 98, 256), (CX + 12, 358), (CX - 2, 308), (CX + 26, 258), (CX + 0, 212)]
    ip.draw_polygon(c, left_half, ["#ff9595", ip.CRIMSON, "#7b1830", "#3a0e1d"], start=(170, 180), end=(250, 340), edge=ip.INK, width=7)
    ip.draw_polygon(c, right_half, ["#ffd0b0", "#e34a5d", "#8d1d34", "#3d0f1e"], start=(256, 165), end=(348, 340), edge=ip.INK, width=7)

    # Extra-bright blazing lightning fissure so it shines crisply even at 32px
    crack = [(260, 146), (244, 210), (274, 258), (244, 308), (258, 368)]
    ip.draw_stroke(c, crack, ip.GOLD_MID, 22)
    ip.draw_stroke(c, crack, ip.GOLD_HI, 13)
    ip.draw_stroke(c, [(256, 160), (248, 212), (270, 258), (248, 306), (256, 354)], "#ffffff", 7)

    for branch in ([(274, 258), (320, 236)], [(244, 210), (204, 198)], [(244, 308), (204, 326)]):
        ip.draw_stroke(c, branch, ip.INK_DEEP, 9)
        ip.draw_stroke(c, branch, ip.GOLD_HI, 4.5)

    for spts in ([(142, 136), (168, 122), (162, 158)], [(354, 342), (382, 356), (348, 376)]):
        ip.draw_polygon(c, spts, [ip.CRIMSON_HI, ip.CRIMSON], edge=ip.INK, width=4)

    ip.draw_glint(c, (262, 258), 32, 36, color="#fffbe8", points=4, glow=True)
    return _finalize_power(c, is_buff=False, seed=308)


# ---------------------------------------------------------------------------
# 9. piercing_bullet_power — 高爆弹 (Explosive Round) | Buff | Rings BEHIND blast!
# ---------------------------------------------------------------------------
def draw_piercing_bullet_power() -> Image.Image:
    c = ip.new_power_canvas()
    # Concentric shockwave rings cleanly BEHIND the sharp starburst blast petals!
    ip.draw_arc_band(c, (CX, CY), 156, 174, 0, 360, [ip.GOLD_LIGHT, ip.AMBER, ip.VIOLET, ip.GOLD_MID], edge=ip.INK, edge_width=5)
    ip.draw_arc_band(c, (CX, CY), 124, 138, 0, 360, ["#f5c9ff", ip.GOLD_HI, ip.EMBER], edge=ip.INK, edge_width=3.5)

    # Sharp 8-point amber-magenta-violet AoE explosion petals layered ON TOP
    blast_outer = _radial_burst_pts(CX, CY, 198, 86, 8, phase_deg=-90, alt_scale=0.86)
    ip.draw_polygon(
        c, blast_outer,
        [ip.GOLD_HI, ip.AMBER, "#e85499", ip.VIOLET, "#3e1d63"],
        radial_center=(CX, CY), radial_radius=200, edge=ip.INK, width=8,
    )
    blast_inner = _radial_burst_pts(CX, CY, 134, 58, 8, phase_deg=-67.5, alt_scale=0.88)
    ip.draw_polygon(
        c, blast_inner,
        ["#ffffff", ip.GOLD_HI, ip.GOLD, ip.EMBER],
        radial_center=(CX, CY), radial_radius=138, edge=ip.INK, width=6,
    )
    shell_r = 68.0
    shell_pts = [
        (CX + math.cos(math.radians(22.5 + i * 45)) * shell_r, CY + math.sin(math.radians(22.5 + i * 45)) * shell_r)
        for i in range(8)
    ]
    ip.draw_polygon(
        c, shell_pts,
        [ip.SILVER_HI, ip.SILVER_MID, ip.PLUM, ip.ABYSS],
        radial_center=(236, 232), radial_radius=80, edge=ip.INK, width=7,
    )
    ip.draw_ellipse(
        c, (CX - 36, CY - 36, CX + 36, CY + 36),
        ["#ffffff", ip.GOLD_HI, ip.EMBER, "#a62b4d"],
        radial_center=(246, 244), radial_radius=38, edge=ip.GOLD_LIGHT, width=4.5,
    )
    return _finalize_power(c, is_buff=True, seed=309)


# ---------------------------------------------------------------------------
# 10. persistent_advantage_power — 梦境优势 (Dream Advantage) | Buff | Taller silhouette!
# ---------------------------------------------------------------------------
def draw_persistent_advantage_power() -> Image.Image:
    c = ip.new_power_canvas()
    # Back half of tilted golden stardust orbit ring
    orbit_back = ip.new_power_canvas()
    ip.draw_arc_band(orbit_back, (CX, CY + 6), 146, 166, 180, 360, [ip.GOLD_DARK, ip.GOLD, ip.GOLD_LIGHT], edge=ip.INK, edge_width=5)
    ob = orbit_back.resize((S, 236), Image.Resampling.LANCZOS)
    ob_pad = ip.new_power_canvas()
    ob_pad.paste(ob, (0, 144))
    c.alpha_composite(ob_pad.rotate(-14, resample=Image.Resampling.BICUBIC, center=(CX, CY + 6)))

    # Swept-UPWARD sculpted angelic feather wings (balanced compact aspect so d20 renders BIG at 32px!)
    for side in (-1, 1):
        for wy_off, wx_tip, wy_tip, ww, pal in (
            (-36, 174, -142, 62, [ip.IVORY_HI, ip.LAVENDER, ip.MAUVE, ip.VIOLET]),
            (10, 152, -72, 50, [ip.GOLD_HI, ip.IVORY, ip.LAVENDER, ip.SILVER_MID]),
            (54, 120, -4, 38, [ip.IVORY_HI, ip.MAUVE, ip.PLUM]),
        ):
            base = (CX + side * 48, CY + 36 + wy_off * 0.45)
            tip = (CX + side * wx_tip, CY + wy_tip)
            ip.draw_petal(c, base, tip, width=ww, curve=side * -0.20, colors=pal, vein_color=ip.GOLD_LIGHT, edge=ip.INK, edge_width=6.5)

    # Larger luminous lavender-and-gold d20 centerpiece!
    ip.add_glow_circle(c, (CX, CY + 4), 124, "#e2c8ff", intensity=0.58, behind=False)
    ip.draw_d20_silhouette(
        c, (CX, CY + 4), 112,
        palette=[ip.LAVENDER, "#bc94ed", ip.VIOLET, ip.PLUM, ip.ABYSS],
        frame_colors=ip.GOLD_RAMP,
        edge=ip.INK, edge_width=7.5,
        rotation_deg=0,
    )
    ip.draw_glint(c, (CX, CY + 4), 44, 50, color=ip.GOLD_HI, points=4, glow=True)

    # Front half of tilted golden stardust orbit ring crossing gracefully below d20
    orbit_front = ip.new_power_canvas()
    ip.draw_arc_band(orbit_front, (CX, CY + 6), 146, 166, 0, 180, [ip.GOLD_MID, ip.GOLD_HI, ip.GOLD_LIGHT, ip.GOLD_DARK], edge=ip.INK, edge_width=5)
    of = orbit_front.resize((S, 236), Image.Resampling.LANCZOS)
    of_pad = ip.new_power_canvas()
    of_pad.paste(of, (0, 144))
    c.alpha_composite(of_pad.rotate(-14, resample=Image.Resampling.BICUBIC, center=(CX, CY + 6)))

    for sx, sy in ((132, 336), (256, 366), (376, 266)):
        ip.draw_glint(c, (sx, sy), 18, 22, color=ip.GOLD_HI, points=4, glow=True)
    return _finalize_power(c, is_buff=True, seed=310)


# ---------------------------------------------------------------------------
# 11. free_next_card_power — 小白 (Ivory Gatekeeper) | FIXED Upward Cathedral Arch!
# ---------------------------------------------------------------------------
def draw_free_next_card_power() -> Image.Image:
    c = ip.new_power_canvas()
    # Screen Y goes DOWN, so upward cathedral arch uses angle 180 -> 360 (sin <= 0)!
    arch_outer = [(122, 412), (122, 220)]
    arch_outer += [(CX + math.cos(math.radians(a)) * 134, 220 + math.sin(math.radians(a)) * 124) for a in range(180, 361, 6)]
    arch_outer += [(390, 412)]
    ip.draw_polygon(c, arch_outer, [ip.IVORY_HI, ip.IVORY, "#e7d8be", ip.IVORY_SHADE], start=(140, 100), end=(380, 412), edge=ip.INK, width=9)

    arch_mid = [(142, 392), (142, 222)]
    arch_mid += [(CX + math.cos(math.radians(a)) * 114, 222 + math.sin(math.radians(a)) * 106) for a in range(180, 361, 6)]
    arch_mid += [(370, 392)]
    ip.draw_polygon(c, arch_mid, ip.GOLD_RAMP, start=(142, 114), end=(370, 392), edge=ip.INK, width=6)

    arch_in = [(160, 374), (160, 226)]
    arch_in += [(CX + math.cos(math.radians(a)) * 96, 226 + math.sin(math.radians(a)) * 88) for a in range(180, 361, 6)]
    arch_in += [(352, 374)]
    ip.draw_polygon(c, arch_in, ["#4c62a0", "#2f356c", "#1b1c3d"], radial_center=(256, 212), radial_radius=180, edge=ip.INK, width=5)

    # Crown diamond finial perched atop the upward arch apex
    _draw_gem_diamond(c, CX, 94, 26, 36, pal=[ip.IVORY_HI, ip.ICE_BLUE, ip.DAWN_BLUE, ip.SAPPHIRE], frame_pal=ip.GOLD_RAMP, edge_w=5.0)

    # Bold luminous pearl-gold '0' dominating upper gate arch!
    ip.draw_ellipse(c, (CX - 78, 152, CX + 78, 298), ["#ffffff55", "#ffda8000"], radial_center=(CX, 224), radial_radius=78)
    ip.draw_text_engraved(
        c, "0", (CX, 222), 184,
        colors=[ip.IVORY_HI, ip.GOLD_LIGHT, ip.GOLD, ip.GOLD_MID],
        font_name="palab.ttf", bevel_depth=6, shadow_color=ip.INK_DEEP, stroke_width=3,
    )

    # Delicate luminous ivory keyhole resting below the '0'
    ip.draw_ellipse(c, (CX - 22, 296, CX + 22, 340), [ip.IVORY_HI, ip.GOLD_LIGHT, ip.GOLD_MID], edge=ip.INK, width=5)
    ip.draw_polygon(c, [(CX - 11, 326), (CX + 11, 326), (CX + 19, 368), (CX - 19, 368)], [ip.GOLD_LIGHT, ip.IVORY, ip.GOLD_DARK], start=(CX, 324), end=(CX, 368), edge=ip.INK, width=5)

    for bx in (148, 364):
        ip.draw_ellipse(c, (bx - 12, 380, bx + 12, 404), [ip.GOLD_HI, ip.GOLD, ip.GOLD_DARK], edge=ip.INK, width=3.5)
    ip.draw_glint(c, (176, 150), 20, 26, color=ip.IVORY_HI, glow=True)
    ip.draw_glint(c, (336, 190), 16, 20, color=ip.GOLD_HI, glow=True)
    return _finalize_power(c, is_buff=True, seed=311)


# ---------------------------------------------------------------------------
# 12. mend_and_cleanse_power — 梦铃的祷声 (Dreambell Chime) | Buff | Bell + waves
# ---------------------------------------------------------------------------
def draw_mend_and_cleanse_power() -> Image.Image:
    c = ip.new_power_canvas()
    ip.add_glow_circle(c, (238, 240), 150, ip.CYAN_GLOW, intensity=0.35, behind=False)

    # Crisp luminous cyan-ivory soundwave arcs radiating cleanly down-right
    for r_in, r_out, col in (
        (120, 136, [ip.IVORY_HI, ip.CYAN_GLOW, ip.DAWN_BLUE]),
        (160, 174, [ip.GOLD_LIGHT, ip.CYAN_GLOW, "#6ba5df"]),
    ):
        ip.draw_arc_band(c, (242, 260), r_in, r_out, -12, 74, col, edge=ip.INK, edge_width=4)

    ang = -22.0
    bcx, bcy = 216.0, 242.0
    handle = _rot_pts([(bcx - 16, bcy - 178), (bcx + 16, bcy - 178), (bcx + 12, bcy - 102), (bcx - 12, bcy - 102)], ang, (bcx, bcy))
    ip.draw_polygon(c, handle, [ip.GOLD_HI, ip.GOLD, ip.GOLD_MID, ip.GOLD_DARK], start=_rot((bcx - 16, bcy - 150), ang, (bcx, bcy)), end=_rot((bcx + 16, bcy - 150), ang, (bcx, bcy)), edge=ip.INK, width=7)
    fin = _rot((bcx, bcy - 182), ang, (bcx, bcy))
    ip.draw_ellipse(c, (fin[0] - 24, fin[1] - 24, fin[0] + 24, fin[1] + 24), [ip.GOLD_HI, ip.GOLD_LIGHT, ip.GOLD_DARK], edge=ip.INK, width=6)

    collar = _rot_pts([(bcx - 40, bcy - 110), (bcx + 40, bcy - 110), (bcx + 44, bcy - 86), (bcx - 44, bcy - 86)], ang, (bcx, bcy))
    ip.draw_polygon(c, collar, [ip.SILVER_HI, ip.GOLD_LIGHT, ip.GOLD_DARK], edge=ip.INK, width=6)

    # Interior bell mouth ellipse drawn slightly wider so deep shadow reads clearly from below!
    mouth_pts = _ellipse_pts(bcx, bcy + 86, 130, 38, angle_deg=0, steps=48)
    mouth_pts = _rot_pts(mouth_pts, ang, (bcx, bcy))
    ip.draw_polygon(c, mouth_pts, ["#6b3932", "#321824", "#180b16"], edge=ip.INK, width=8)

    # Prominent pearl-cyan swinging clapper hanging boldly out past the bell lip!
    clap = _rot((bcx + 36, bcy + 124), ang, (bcx, bcy))
    ip.draw_ellipse(c, (clap[0] - 28, clap[1] - 28, clap[0] + 28, clap[1] + 28), [ip.IVORY_HI, ip.CYAN_GLOW, ip.DAWN_BLUE], edge=ip.INK, width=6.5)

    # Flared sculpted champagne-gold bell dome arched gently so the dark mouth & clapper show cleanly!
    left_side = ip.bezier_points((bcx - 38, bcy - 92), (bcx - 86, bcy - 68), (bcx - 90, bcy + 14), (bcx - 130, bcy + 78), 28)
    right_side = ip.bezier_points((bcx + 130, bcy + 78), (bcx + 90, bcy + 14), (bcx + 86, bcy - 68), (bcx + 38, bcy - 92), 28)
    upper_lip = ip.bezier_points((bcx - 130, bcy + 78), (bcx - 44, bcy + 62), (bcx + 44, bcy + 62), (bcx + 130, bcy + 78), 24)
    bell_poly = _rot_pts(left_side + upper_lip[1:-1] + right_side, ang, (bcx, bcy))
    ip.draw_polygon(
        c, bell_poly,
        [ip.GOLD_HI, ip.GOLD_LIGHT, ip.GOLD, ip.GOLD_MID, ip.GOLD_SHADE],
        start=_rot((bcx - 100, bcy - 40), ang, (bcx, bcy)),
        end=_rot((bcx + 118, bcy + 40), ang, (bcx, bcy)),
        edge=ip.INK, width=9,
    )
    band_l = ip.bezier_points((bcx - 108, bcy + 42), (bcx - 36, bcy + 28), (bcx + 36, bcy + 28), (bcx + 108, bcy + 42), 24)
    ip.draw_stroke(c, _rot_pts(band_l, ang, (bcx, bcy)), ip.SILVER_HI, 7, opacity=0.88)
    sheen = ip.bezier_points((bcx - 36, bcy - 76), (bcx - 64, bcy - 32), (bcx - 70, bcy + 16), (bcx - 98, bcy + 50), 20)
    ip.draw_stroke(c, _rot_pts(sheen, ang, (bcx, bcy)), "#fffce8d0", 12)

    # Honey-amber perfume droplet neatly nestled bottom-right (clean clearance from cyan waves!)
    dx, dy = 398.0, 344.0
    drop_pts = ip.bezier_points((dx, dy - 52), (dx + 38, dy - 10), (dx + 34, dy + 34), (dx, dy + 42), 20)
    drop_pts += ip.bezier_points((dx, dy + 42), (dx - 34, dy + 34), (dx - 38, dy - 10), (dx, dy - 52), 20)
    ip.draw_polygon(c, drop_pts, [ip.GOLD_HI, ip.HONEY, ip.AMBER, "#a84c20"], radial_center=(dx - 9, dy + 4), radial_radius=48, edge=ip.INK, width=6.5)
    ip.draw_ellipse(c, (dx - 17, dy - 12, dx - 6, dy + 6), "#ffffffd8")

    ip.draw_glint(c, (142, 134), 18, 22, color=ip.GOLD_HI, glow=True)
    ip.draw_glint(c, (356, 200), 20, 24, color=ip.CYAN_GLOW, glow=True)
    return _finalize_power(c, is_buff=True, seed=312)


# ---------------------------------------------------------------------------
# 13. dream_blend_power — 幻梦调和 (Dream Blend) | FIXED Elliptical Rim Sheen!
# ---------------------------------------------------------------------------
def draw_dream_blend_power() -> Image.Image:
    c = ip.new_power_canvas()
    foot_pts = [(172, 412), (218, 378), (294, 378), (340, 412), (322, 424), (190, 424)]
    ip.draw_polygon(c, foot_pts, [ip.GOLD_HI, ip.GOLD, ip.GOLD_MID, ip.GOLD_SHADE], start=(190, 380), end=(320, 424), edge=ip.INK, width=8)
    ip.draw_rounded_rect(c, (236, 306, 276, 392), 10, [ip.GOLD_HI, ip.GOLD, ip.GOLD_DARK], start=(236, 350), end=(276, 350), edge=ip.INK, width=7)
    _draw_gem_diamond(c, CX, 344, 28, 22, pal=[ip.LAVENDER, ip.VIOLET, ip.PLUM, ip.ABYSS], frame_pal=ip.GOLD_RAMP, edge_w=4.5)

    bowl_l = ip.bezier_points((106, 174), (112, 272), (170, 316), (256, 318), 28)
    bowl_r = ip.bezier_points((256, 318), (342, 316), (400, 272), (406, 174), 28)
    bowl_pts = bowl_l + bowl_r
    ip.draw_polygon(c, bowl_pts, ["#f4f2ff", "#c4b6e6", "#74609c", "#3a2957"], start=(130, 180), end=(370, 316), edge=ip.INK, width=9)

    ip.draw_ribbon(c, ip.bezier_points((126, 240), (168, 310), (222, 326), (256, 322), 20), [14, 20, 18, 12], ip.GOLD_RAMP, edge=ip.INK, edge_width=4)
    ip.draw_ribbon(c, ip.bezier_points((386, 240), (344, 310), (290, 326), (256, 322), 20), [14, 20, 18, 12], ip.GOLD_RAMP, edge=ip.INK, edge_width=4)

    # True elliptical goblet opening showing swirling twin-layer amethyst & honey-gold elixir!
    rim_box = (106, 134, 406, 228)
    ip.draw_ellipse(c, rim_box, [ip.GOLD_HI, ip.GOLD_LIGHT, ip.GOLD, ip.GOLD_DARK], start=(106, 160), end=(406, 200), edge=ip.INK, width=8)
    liq_box = (118, 144, 394, 218)
    liq_mask = ip.ellipse_mask((S, S), liq_box)
    ip.fill_mask_linear(c, liq_mask, ["#4e2578", "#9e5fd8", "#d79cff", "#ffd479", "#d97a28"], (130, 210), (380, 150))

    sw_l = ip.bezier_points((120, 184), (190, 142), (242, 208), (296, 178), 24)
    sw_l += ip.bezier_points((296, 178), (342, 152), (376, 180), (394, 176), 16)
    sw_poly = sw_l + [(394, 226), (120, 226)]
    m_sw = _intersect_masks(liq_mask, ip.poly_mask((S, S), sw_poly))
    ip.fill_mask_radial(c, m_sw, [ip.GOLD_HI, ip.HONEY, ip.AMBER, "#b65a24"], (298, 198), 165)
    ip.draw_stroke(c, sw_l, "#fffbe8ee", 8)

    # True elliptical specular arc hugging the INNER top-left lip (no stray arc in sky!)
    rim_spec = _ellipse_pts(CX, 181, 128, 32, start_deg=192, end_deg=260, steps=28)
    ip.draw_stroke(c, rim_spec, "#ffffffd8", 6)

    # Delicate glossy curve hugging the LEFT glass bowl cheek
    cheek_spec = ip.bezier_points((132, 212), (144, 258), (174, 286), (206, 298), 20)
    ip.draw_stroke(c, cheek_spec, "#ffffffa8", 9)

    # Floating luminous dream droplets above the chalice
    for bx, by, br, col in (
        (194, 112, 18, [ip.LAVENDER, "#b97eff", ip.VIOLET]),
        (312, 100, 22, [ip.GOLD_HI, ip.HONEY, ip.AMBER]),
        (252, 74, 15, [ip.IVORY_HI, "#e8c4ff", ip.MAUVE]),
    ):
        ip.draw_ellipse(c, (bx - br, by - br, bx + br, by + br), col, radial_center=(bx - br * 0.3, by - br * 0.3), radial_radius=br * 1.4, edge=ip.INK, width=4.5)
        ip.draw_ellipse(c, (bx - br * 0.5, by - br * 0.55, bx - br * 0.1, by - br * 0.15), "#ffffffd8")

    ip.draw_glint(c, (256, 126), 24, 28, color=ip.GOLD_HI, glow=True)
    return _finalize_power(c, is_buff=True, seed=313)


# ---------------------------------------------------------------------------
# 14. dreambell_chime_power — 终焉的百合花 (Ender Lilies) | Gothic Arch Sanctuary!
# ---------------------------------------------------------------------------
def draw_dreambell_chime_power() -> Image.Image:
    c = ip.new_power_canvas()
    # Graceful gothic arched sanctuary alcove behind lily (replaces boxy flat rectangle!)
    alcove = [(118, 378), (118, 178)]
    alcove += [(CX + math.cos(math.radians(a)) * 138, 178 + math.sin(math.radians(a)) * 102) for a in range(180, 361, 8)]
    alcove += [(394, 378)]
    ip.draw_polygon(c, alcove, ["#5970aa", "#313e70", "#1b2244"], radial_center=(CX, 206), radial_radius=190, edge=ip.INK, width=8)
    # Subtle beveled masonry seams inside sanctuary wall
    for y_row in (224, 276, 326):
        ip.draw_stroke(c, [(138, y_row), (374, y_row)], "#141a3370", 4)
    ip.add_glow_circle(c, (CX, 212), 124, "#fff2cf", intensity=0.55, behind=False)

    # Twin sturdy gilded silver-and-slate shield pillars
    for px in (122, 390):
        p_w = 38
        ip.draw_rounded_rect(
            c, (px - p_w, 148, px + p_w, 372), 10,
            [ip.SILVER_HI, ip.SILVER, ip.SILVER_MID, ip.SILVER_DARK],
            start=(px - p_w, 250), end=(px + p_w, 250), edge=ip.INK, width=8,
        )
        ip.draw_stroke(c, [(px, 168), (px, 348)], ip.INK, 5, opacity=0.35)
        ip.draw_stroke(c, [(px - 10, 168), (px - 10, 348)], ip.GOLD_HI, 4, opacity=0.72)
        ip.draw_rounded_rect(c, (px - p_w - 8, 130, px + p_w + 8, 160), 8, ip.GOLD_RAMP, start=(px - p_w, 130), end=(px + p_w, 160), edge=ip.INK, width=7)
        ip.draw_rounded_rect(c, (px - p_w - 8, 352, px + p_w + 8, 382), 8, ip.GOLD_RAMP, start=(px - p_w, 352), end=(px + p_w, 382), edge=ip.INK, width=7)

    # Heroic beveled golden AC floor threshold bar
    ip.draw_rounded_rect(c, (70, 374, 442, 424), 12, [ip.GOLD_HI, ip.GOLD_LIGHT, ip.GOLD, ip.GOLD_MID, ip.GOLD_DARK], start=(70, 374), end=(70, 424), edge=ip.INK, width=9)
    ip.draw_stroke(c, [(94, 390), (418, 390)], ip.IVORY_HI, 5, opacity=0.88)

    stem = ip.bezier_points((CX, 376), (CX - 10, 326), (CX + 8, 282), (CX, 224), 20)
    ip.draw_ribbon(c, stem, [22, 18, 14, 12], ["#5b786c", "#423454", "#2e2040"], edge=ip.INK, edge_width=6)
    ip.draw_petal(c, (CX - 2, 350), (178, 302), 40, curve=-0.22, colors=[ip.CEDAR_LIGHT, ip.CEDAR_SAGE, "#335449"], vein_color=ip.GOLD_LIGHT, edge_width=5)
    ip.draw_petal(c, (CX + 2, 350), (334, 302), 40, curve=0.22, colors=[ip.CEDAR_LIGHT, ip.CEDAR_SAGE, "#335449"], vein_color=ip.GOLD_LIGHT, edge_width=5)

    # Richer ivory-to-blush-plum petal gradient so lily reads sculpted on BOTH dark & cream BGs
    _draw_lily_bloom(
        c, CX, 206, 1.12,
        petal_pal=[ip.IVORY_HI, "#fdf2e4", "#dec4ce", "#b08fa6"],
        vein_col=ip.GOLD, core_col=ip.GOLD_HI,
        rot_deg=0, petals=5, edge_w=6.0, stamen_col=ip.GOLD, petal_width=60.0,
    )
    ip.draw_glint(c, (CX, 102), 24, 30, color=ip.GOLD_HI, glow=True)
    ip.draw_glint(c, (122, 144), 15, 19, color=ip.GOLD_HI, glow=False)
    ip.draw_glint(c, (390, 144), 15, 19, color=ip.GOLD_HI, glow=False)
    return _finalize_power(c, is_buff=True, seed=314)


# ---------------------------------------------------------------------------
# 15. night_train_power — 银河铁道之夜 (Night Train to the Stars) | Bolder Train!
# ---------------------------------------------------------------------------
def draw_night_train_power() -> Image.Image:
    c = ip.new_power_canvas()
    r_orb = 170.0
    ip.draw_ellipse(
        c, (CX - r_orb, CY - r_orb, CX + r_orb, CY + r_orb),
        ip.GOLD_RAMP, start=(110, 96), end=(402, 412), edge=ip.INK, width=9,
    )
    ir = 144.0
    sky_mask = ip.ellipse_mask((S, S), (CX - ir, CY - ir, CX + ir, CY + ir))
    ip.fill_mask_radial(
        c, sky_mask,
        ["#6076d4", "#2f3d85", "#1c2050", "#110f2c"],
        center=(205, 195), radius=190,
    )
    neb = ip.new_power_canvas()
    neb_pts = ip.bezier_points((108, 302), (206, 208), (312, 178), (402, 148), 28)
    ip.draw_ribbon(neb, neb_pts, [72, 98, 86, 56], ["#8d6ee600", "#8d6ee670", "#78a9e085", "#ffe8b068"], edge=None, edge_width=0)
    neb = neb.filter(ImageFilter.GaussianBlur(14))
    n_arr = np.asarray(neb).copy()
    n_arr[..., 3] = np.minimum(n_arr[..., 3], np.asarray(sky_mask))
    c.alpha_composite(Image.fromarray(n_arr, "RGBA"))

    for sx, sy, sr in ((174, 174, 5.5), (218, 148, 6.5), (294, 150, 4.5), (346, 218, 5.5), (154, 256, 4.5), (274, 338, 6.5), (324, 298, 5.5)):
        ip.draw_ellipse(c, (sx - sr, sy - sr, sx + sr, sy + sr), [ip.IVORY_HI, ip.GOLD_LIGHT])

    # Bolder golden arched railway track climbing across the starry orb
    track_pts = ip.bezier_points((82, 360), (190, 298), (300, 214), (402, 126), 36)
    track_lo = ip.bezier_points((94, 384), (208, 320), (316, 236), (414, 148), 36)
    for i in range(2, len(track_pts) - 2, 3):
        ip.draw_stroke(c, [track_pts[i], track_lo[i]], ip.INK, 12)
        ip.draw_stroke(c, [track_pts[i], track_lo[i]], ip.GOLD_MID, 6)
    ip.draw_stroke(c, track_pts, ip.INK, 14)
    ip.draw_stroke(c, track_pts, ip.GOLD_HI, 7)
    ip.draw_stroke(c, track_lo, ip.INK, 13)
    ip.draw_stroke(c, track_lo, ip.GOLD, 6)

    # Billowing glowing stardust steam plume trailing back behind locomotive
    plume = ip.bezier_points((296, 176), (252, 158), (208, 166), (170, 188), 20)
    ip.draw_ribbon(c, plume, [14, 30, 34, 18], ["#fff8dcbb", "#d9c2ffaa", "#8b9ee066", "#78a9e000"], edge=None, edge_width=0)

    # Bigger, bolder gilded-navy passenger car + celestial locomotive readable at 32px!
    car_specs = [
        (0.32, 60, 36, -30),
        (0.60, 74, 42, -36),
    ]
    for idx, (t, cw, ch, cang) in enumerate(car_specs):
        p = track_pts[int(t * (len(track_pts) - 1))]
        cx0, cy0 = p[0] - 12, p[1] - 24
        rect = _rot_pts([(cx0 - cw * 0.5, cy0 - ch * 0.5), (cx0 + cw * 0.5, cy0 - ch * 0.5), (cx0 + cw * 0.5, cy0 + ch * 0.5), (cx0 - cw * 0.5, cy0 + ch * 0.5)], cang, (cx0, cy0))
        ip.draw_polygon(c, rect, ["#4458a3", "#253166", "#141638"], edge=ip.GOLD_LIGHT, width=4.5)
        if idx == 0:
            for wx in (-15, 0, 15):
                wp = _rot((cx0 + wx, cy0), cang, (cx0, cy0))
                ip.draw_ellipse(c, (wp[0] - 6.5, wp[1] - 6.5, wp[0] + 6.5, wp[1] + 6.5), ip.GOLD_HI)
        else:
            # Bright locomotive cab window + front lamp + golden smokestack
            wp = _rot((cx0 - 12, cy0 - 2), cang, (cx0, cy0))
            ip.draw_ellipse(c, (wp[0] - 9, wp[1] - 9, wp[0] + 9, wp[1] + 9), ip.GOLD_HI)
            st_pts = _rot_pts([(cx0 + 12, cy0 - ch * 0.5), (cx0 + 26, cy0 - ch * 0.5), (cx0 + 30, cy0 - ch * 0.5 - 22), (cx0 + 8, cy0 - ch * 0.5 - 22)], cang, (cx0, cy0))
            ip.draw_polygon(c, st_pts, ip.GOLD_RAMP, edge=ip.INK, width=4)

    ip.draw_glint(c, (366, 146), 64, 70, color=ip.GOLD_HI, points=4, glow=True)
    ip.draw_ellipse(c, (350, 130, 382, 162), ["#ffffff", ip.GOLD_LIGHT], radial_center=(366, 146), radial_radius=18)
    ip.draw_glint(c, (176, 198), 22, 26, color=ip.ICE_BLUE, points=4, glow=True)
    return _finalize_power(c, is_buff=True, seed=315)


# ---------------------------------------------------------------------------
# 16. phantasm_end_power — 脱下蓝色军装的黎明 (Dawn Sheds Its Blue) | Crisp Clasp!
# ---------------------------------------------------------------------------
def draw_phantasm_end_power() -> Image.Image:
    c = ip.new_power_canvas()
    ip.draw_ellipse(
        c, (96, 86, 416, 406),
        ["#fff8db", "#ffd78a", "#f5a57e", "#c9708c"],
        radial_center=(CX, 240), radial_radius=178,
        edge=ip.INK, width=8,
    )
    dawn_mask = ip.ellipse_mask((S, S), (108, 98, 404, 394))
    rays_layer = ip.new_power_canvas()
    for a_deg in range(-165, -14, 24):
        a0 = math.radians(a_deg - 6)
        a1 = math.radians(a_deg + 6)
        r_pts = [(CX, 260), (CX + math.cos(a0) * 185, 260 + math.sin(a0) * 185), (CX + math.cos(a1) * 185, 260 + math.sin(a1) * 185)]
        ip.draw_polygon(rays_layer, r_pts, "#fffce6a8")
    r_arr = np.asarray(rays_layer).copy()
    r_arr[..., 3] = np.minimum(r_arr[..., 3], np.asarray(dawn_mask))
    c.alpha_composite(Image.fromarray(r_arr, "RGBA"))

    ip.draw_ellipse(
        c, (CX - 78, 150, CX + 78, 306),
        ["#ffffff", ip.GOLD_HI, ip.GOLD, "#f5a552"],
        radial_center=(CX, 210), radial_radius=84, edge=ip.INK, width=5,
    )

    left_sh = [(78, 344), (126, 250), (206, 224), (242, 340), (192, 408), (104, 398)]
    right_sh = [(434, 344), (386, 250), (306, 224), (270, 340), (320, 408), (408, 398)]
    ip.draw_polygon(c, left_sh, ["#6c93d4", "#3d5fa0", "#223363", "#182042"], start=(130, 230), end=(190, 408), edge=ip.INK, width=9)
    ip.draw_polygon(c, right_sh, ["#5e86c9", "#345494", "#1d2c59", "#151c3a"], start=(370, 230), end=(310, 408), edge=ip.INK, width=9)

    v_open = [(202, 226), (256, 358), (310, 226), (288, 384), (224, 384)]
    ip.draw_polygon(c, v_open, [ip.GOLD_HI, ip.IVORY_HI, "#f7e0b8"], start=(256, 230), end=(256, 380), edge=ip.INK, width=5)

    l_lapel = [(200, 222), (160, 266), (220, 358), (248, 340)]
    r_lapel = [(312, 222), (352, 266), (292, 358), (264, 340)]
    ip.draw_polygon(c, l_lapel, ["#7fa6e6", "#4669ad", "#283c73"], edge=ip.INK, width=7)
    ip.draw_polygon(c, r_lapel, ["#759cde", "#3e60a3", "#233569"], edge=ip.INK, width=7)
    ip.draw_stroke(c, [(164, 266), (220, 354)], ip.GOLD_LIGHT, 5.5)
    ip.draw_stroke(c, [(348, 266), (292, 354)], ip.GOLD_LIGHT, 5.5)
    ip.draw_stroke(c, [(102, 286), (176, 238)], ip.GOLD_HI, 10)
    ip.draw_stroke(c, [(410, 286), (336, 238)], ip.GOLD_HI, 10)

    for bx, by in ((182, 348), (330, 348)):
        ip.draw_ellipse(c, (bx - 13, by - 13, bx + 13, by + 13), [ip.GOLD_HI, ip.GOLD, ip.GOLD_DARK], edge=ip.INK, width=4)

    # Larger, high-contrast ivory-gold Defend buckler clasp popping crisply against blue coat!
    clasp = [(CX, 318), (CX + 46, 342), (CX + 34, 398), (CX, 424), (CX - 34, 398), (CX - 46, 342)]
    ip.draw_polygon(c, clasp, [ip.GOLD_HI, ip.GOLD_LIGHT, ip.GOLD, ip.GOLD_DARK], start=(CX - 40, 320), end=(CX + 40, 420), edge=ip.INK, width=8)
    c_in = [(CX, 334), (CX + 28, 350), (CX + 21, 388), (CX, 406), (CX - 21, 388), (CX - 28, 350)]
    ip.draw_polygon(c, c_in, [ip.IVORY_HI, ip.ICE_BLUE, ip.DAWN_BLUE], start=(CX - 24, 336), end=(CX + 24, 404), edge=ip.INK, width=4.5)

    ip.draw_glint(c, (CX, 148), 26, 32, color="#ffffff", glow=True)
    ip.draw_glint(c, (176, 178), 16, 20, color=ip.GOLD_HI, glow=False)
    return _finalize_power(c, is_buff=True, seed=316)


# ---------------------------------------------------------------------------
# Registry & runner
# ---------------------------------------------------------------------------

PAINTERS: list[tuple[str, bool, str, object]] = [
    ("ready_power", True, "ready (DC+)", draw_ready_power),
    ("no_hurt_to_you_power", True, "no_hurt (AC)", draw_no_hurt_to_you_power),
    ("quietly_approach_power", True, "quietly (atk die)", draw_quietly_approach_power),
    ("woven_phantasm_power", True, "woven_phantasm", draw_woven_phantasm_power),
    ("woven_fairytale_power", True, "woven_fairytale", draw_woven_fairytale_power),
    ("express_bullet_power", True, "express_bullet", draw_express_bullet_power),
    ("explosive_bullet_power", True, "explosive_bullet", draw_explosive_bullet_power),
    ("target_crit_vuln_power", False, "target_crit_vuln [DEB]", draw_target_crit_vuln_power),
    ("piercing_bullet_power", True, "piercing_bullet", draw_piercing_bullet_power),
    ("persistent_advantage_power", True, "persistent_adv", draw_persistent_advantage_power),
    ("free_next_card_power", True, "free_next_card (0)", draw_free_next_card_power),
    ("mend_and_cleanse_power", True, "mend_cleanse (bell)", draw_mend_and_cleanse_power),
    ("dream_blend_power", True, "dream_blend (DC+)", draw_dream_blend_power),
    ("dreambell_chime_power", True, "ender_lilies (AC flr)", draw_dreambell_chime_power),
    ("night_train_power", True, "night_train", draw_night_train_power),
    ("phantasm_end_power", True, "dawn_blue (+Def)", draw_phantasm_end_power),
]


def main() -> None:
    out_paths: list[Path] = []
    labels: list[str] = []
    for key, _is_buff, label, fn in PAINTERS:
        img = fn()
        out = ip.export_power(img, key, size=128, fill_ratio=0.89)
        out_paths.append(out)
        labels.append(label)
        print(f"Exported {key} -> {out} ({out.stat().st_size} bytes)")

    sheet = ip.make_contact_sheet(
        out_paths,
        ARTIFACT_SHEET,
        labels=labels,
        bg_colors=("#1b1526", "#ece3d3"),
        sizes=(128, 48, 32),
        cols=4,
        title="powers-c v2 (Wave 3 & Wave 4) — 16 Lily Power Icons (128 / 48 / 32px)",
    )
    print(f"Saved contact sheet -> {sheet}")


if __name__ == "__main__":
    main()
