"""Paint Lily's 2026-12-30 update Power/Buff/Debuff icons (powers-f).

Pure procedural painterly art using icon_painter.py to match Lily's dark plum ink,
champagne gold bevels, jewel gradients, specular glints, and 128/48/32px readability.
"""
from __future__ import annotations

import argparse
import math
import sys
from pathlib import Path

import numpy as np
from PIL import Image

SCRIPT_DIR = Path(__file__).resolve().parent
if str(SCRIPT_DIR) not in sys.path:
    sys.path.insert(0, str(SCRIPT_DIR))

import icon_painter as ip  # noqa: E402
import draw_powers_e as pe  # noqa: E402

SIZE = 512
CX, CY = 256.0, 256.0


def _draw_mini_lily(canvas: Image.Image, center, scale: float = 0.55, petal_pal=None, vein_color="#b898c8", tilt_deg: float = 0.0):
    pe._draw_lily_bloom(
        canvas,
        center=center,
        scale=scale,
        petal_pal=petal_pal,
        inner_pal=petal_pal,
        vein_color=vein_color,
        tilt_deg=tilt_deg,
    )


def _draw_sword_pts(hilt, tip, bw: float = 28.0):
    h = np.array(hilt, dtype=np.float32)
    t = np.array(tip, dtype=np.float32)
    axis = t - h
    ln = float(np.linalg.norm(axis))
    u = axis / ln
    v = np.array([-u[1], u[0]])
    guard_c = h + u * (ln * 0.28)
    blade = [
        guard_c + v * (bw * 0.46),
        t - u * (ln * 0.16) + v * (bw * 0.36),
        t,
        t - u * (ln * 0.16) - v * (bw * 0.36),
        guard_c - v * (bw * 0.46),
    ]
    gh = bw * 1.95
    guard = [
        guard_c - v * gh - u * 8,
        guard_c - v * (gh * 0.72) + u * 12,
        guard_c + u * 20,
        guard_c + v * (gh * 0.72) + u * 12,
        guard_c + v * gh - u * 8,
        guard_c + v * (gh * 0.50) - u * 16,
        guard_c - v * (gh * 0.50) - u * 16,
    ]
    grip = [
        h + u * 10 - v * (bw * 0.36),
        guard_c - u * 10 - v * (bw * 0.30),
        guard_c - u * 10 + v * (bw * 0.30),
        h + u * 10 + v * (bw * 0.36),
    ]
    return blade, guard, grip, guard_c, u, v, ln


def draw_ebony_gatekeeper_power() -> Image.Image:
    """小黑 (BUFF): Sleek obsidian cat-ear gothic medallion cradling a silver-violet d20."""
    c = ip.new_power_canvas(SIZE)
    # Twin pointed ebony cat ears rising behind the ring (instant silhouette!)
    for sx in (-1, 1):
        ear = ip.catmull_rom_points([
            (CX + sx * 64, 154),
            (CX + sx * 126, 60),
            (CX + sx * 166, 86),
            (CX + sx * 164, 186),
            (CX + sx * 104, 214),
        ], steps=8, closed=True)
        ip.draw_polygon(c, ear, ["#564173", "#2b1c40", "#140c24"], start=(CX + sx * 126, 64), end=(CX + sx * 104, 208), edge=ip.INK, width=8)
        inner_ear = [
            (CX + sx * 92, 156),
            (CX + sx * 128, 96),
            (CX + sx * 144, 162),
        ]
        ip.draw_polygon(c, inner_ear, ["#d8bce8", "#8d5eb3", "#3e2259"], start=(CX + sx * 128, 96), end=(CX + sx * 120, 164), edge=ip.INK, width=4)

    # Ornate silver-gold obsidian gate frame ring
    ip.draw_ellipse(c, (88, 120, 424, 456), ip.SILVER_RAMP, start=(116, 134), end=(396, 444), edge=ip.INK, width=10)
    ip.draw_ellipse(c, (118, 150, 394, 426), ["#3e2959", "#1d1230", "#0f081d"], radial_center=(CX, 286), radial_radius=152, edge=ip.INK, width=7)
    ring_m = ip.ellipse_mask(c.size, (124, 156, 388, 420))
    pe._clipped_glow(c, ring_m, (CX, 290), 124, "#b890ff", 0.50)

    # Delicate gold crescent cradle beneath the die
    ip.draw_arc_band(c, (CX, 292), 110, 128, 16, 164, ip.GOLD_RAMP, edge=ip.INK, edge_width=5, grad_start=(140, 290), grad_end=(372, 390))

    # Gleaming violet-silver d20 floating inside the ebony frame
    ip.draw_d20_silhouette(
        c, (CX, 288), 108,
        palette=["#f7edff", "#a582db", "#55368a", "#261647", "#140b29"],
        frame_colors=ip.GOLD_RAMP, edge=ip.INK, edge_width=7, rotation_deg=0.0,
    )
    pe._draw_four_point_diamond(c, (CX, 290), 26, 34, ["#ffffff", "#fff2b0", "#cca2ff"], edge=ip.INK, edge_width=4)
    ip.draw_glint(c, (152, 200), 15, 19, "#ffffff", glow=False)
    ip.draw_glint(c, (366, 358), 13, 17, "#e8d2ff", glow=False)
    return pe._finish_power(c, is_buff=True, seed=1001, rim_strength=0.34)


def draw_ac_reduction_power() -> Image.Image:
    """护甲削减 / 被剥夺的未来 (DEBUFF): Fractured sapphire shield cleaved by a crimson-plum crack."""
    c = ip.new_power_canvas(SIZE)
    # Left half shifted slightly left & tilted slightly outward
    left_sh = pe._rot_pts([
        (244, 68), (114, 108), (104, 146), (118, 282), (170, 384), (242, 444),
        (220, 326), (254, 246), (218, 174),
    ], center=(190, 260), deg=-6)
    right_sh = pe._rot_pts([
        (268, 68), (398, 108), (408, 146), (394, 282), (342, 384), (270, 444),
        (246, 328), (282, 246), (246, 174),
    ], center=(320, 260), deg=7)

    # Dark crimson glow behind crack
    ip.draw_ellipse(c, (140, 120, 372, 396), ["#ff556666", "#5c132a00"], radial_center=(CX, CY), radial_radius=130)

    for poly, side in ((left_sh, -1), (right_sh, 1)):
        ip.draw_polygon(c, poly, ["#a8c8f0", "#4f72a8", "#232e5c", "#141830"], start=(130, 86), end=(382, 434), edge=ip.INK, width=9)
        # Inner crimson bruised steel bevel
        cx_s = CX + side * 48
        ip.draw_stroke(c, [poly[0], poly[-1], poly[-2], poly[-3], poly[5]], ["#ffccd4", "#c93b56", "#661428"], 5.5)

    # Jagged crimson-gold fracture bolt cutting through center
    bolt = [(256, 62), (222, 174), (276, 248), (218, 336), (262, 456)]
    ip.draw_stroke(c, bolt, ip.INK, 17)
    ip.draw_stroke(c, bolt, ["#fff4c2", "#ff7766", "#b82342"], 7.5, start=(256, 62), end=(262, 456))

    # Falling fractured shards below
    for pts in (
        [(188, 412), (212, 424), (194, 462)],
        [(300, 408), (326, 432), (296, 458)],
    ):
        ip.draw_polygon(c, pts, ["#9ec2f0", "#3a548a"], edge=ip.INK, width=5)

    # Bold downward crimson chevron indicator at upper right? Keep clean at bottom-center!
    ip.draw_glint(c, (158, 160), 15, 19, "#ffffff", glow=False)
    ip.draw_glint(c, (CX, 246), 18, 22, "#ffd9a8", glow=False)
    return pe._finish_power(c, is_buff=False, seed=1002, rim_strength=0.34)


def draw_sadness_for_meaningless_power() -> Image.Image:
    """源于虚无的悲伤 (BUFF): Violet mourning veil draped over a teardrop pearl & silver blade."""
    c = ip.new_power_canvas(SIZE)
    # Soft arched twilight halo disc
    ip.draw_ellipse(c, (86, 86, 426, 426), ["#5e4380", "#2f1e4a", "#140d24"], radial_center=(CX, 232), radial_radius=176, edge=ip.INK, width=9)
    dm = ip.ellipse_mask(c.size, (96, 96, 416, 416))
    pe._clipped_glow(c, dm, (CX, 210), 150, "#d6a6ff", 0.42)

    # Draped obsidian-violet lace veil cascading symmetrically (honoring Sadness for Meaningless.png!)
    veil = ip.catmull_rom_points([
        (CX, 74), (366, 128), (424, 246), (402, 378), (344, 344),
        (330, 226), (CX, 168), (182, 226), (168, 344), (110, 378), (88, 246), (146, 128),
    ], steps=9, closed=True)
    ip.draw_polygon(c, veil, ["#d5b0f5", "#6a4396", "#2c1845", "#140b24"], start=(CX, 78), end=(CX, 374), edge=ip.INK, width=8)
    # Translucent lace ribbon highlight lines along veil curve
    for sx in (-1, 1):
        ip.draw_stroke(c, ip.bezier_points((CX, 96), (CX + sx * 126, 154), (CX + sx * 144, 326)), "#f0ddff", 4.0, opacity=0.70)
        ip.draw_glint(c, (CX + sx * 116, 198), 11, 15, "#f7eaff", glow=False)

    # Gleaming gold veil tiara clasp at crown
    ip.draw_polygon(c, [(216, 114), (CX, 66), (296, 114), (CX, 134)], ip.GOLD_RAMP, edge=ip.INK, width=6)

    # Tall luminous silver teardrop gem suspended below veil arch (melancholy + clarity)
    drop = ip.catmull_rom_points([
        (CX, 186), (308, 276), (318, 344), (CX, 404), (194, 344), (204, 276),
    ], steps=10, closed=True)
    ip.draw_polygon(c, drop, ["#ffffff", "#d8ecff", "#888ce0", "#452e7d"], radial_center=(CX - 18, 294), radial_radius=128, edge=ip.INK, width=8)
    ip.draw_polygon(c, [(CX, 206), (222, 316), (242, 368), (210, 324)], ["#ffffffc0", "#e6f2ff10"], start=(CX, 206), end=(228, 358))

    # Twin delicate white lily florets tucked near left brow
    _draw_mini_lily(c, (162, 162), scale=0.34, vein_color="#a38cb8", tilt_deg=-22)
    _draw_mini_lily(c, (350, 162), scale=0.34, vein_color="#a38cb8", tilt_deg=22)
    ip.draw_glint(c, (CX - 18, 286), 18, 24, "#ffffff", glow=False)
    ip.draw_glint(c, (CX, 68), 14, 18, "#fff2bd", glow=False)
    return pe._finish_power(c, is_buff=True, seed=1003, rim_strength=0.32)


def draw_turn_attack_bonus_power() -> Image.Image:
    """本回合攻击加值 (BUFF): Blazing ember-gold sword surging upward through a flame crescent."""
    c = ip.new_power_canvas(SIZE)
    # Glowing amber crescent surge behind blade
    ip.draw_arc_band(c, (CX, 274), 118, 160, 130, 410, ["#fff2b0", "#ff9e42", "#c93f56", "#611834"], edge=ip.INK, edge_width=8, grad_start=(130, 120), grad_end=(380, 420))
    # Flame wisps licking upward
    for sx, ox, oy, h in ((-1, 140, 260, 110), (1, 372, 260, 110)):
        wisp = ip.catmull_rom_points([
            (ox, oy + 46), (ox + sx * 30, oy - 12), (ox + sx * 4, oy - h),
            (ox - sx * 24, oy - 36), (ox - sx * 12, oy + 20),
        ], steps=8, closed=True)
        ip.draw_polygon(c, wisp, ["#fff6cc", "#ffb04d", "#d94f4a"], start=(ox, oy + 46), end=(ox, oy - h), edge=ip.INK, width=6)

    # Vertical soaring ceremonial sword
    blade, guard, grip, guard_c, u, v, _ = _draw_sword_pts((CX, 444), (CX, 58), bw=34.0)
    ip.draw_polygon(c, blade, ["#ffffff", "#ffefc4", "#f2b866", "#b85c42"], start=guard_c - v * 28, end=guard_c + v * 28, edge=ip.INK, width=8)
    ip.draw_stroke(c, [guard_c + u * 18, (CX, 124)], "#d93d4f", 6.0)
    ip.draw_stroke(c, [guard_c + u * 12, (CX, 74)], "#ffffff", 3.4, opacity=0.9)
    ip.draw_polygon(c, guard, ip.GOLD_RAMP, start=guard_c - v * 68, end=guard_c + v * 68, edge=ip.INK, width=7)
    ip.draw_polygon(c, grip, ["#6b2238", "#3b1324"], edge=ip.INK, width=6)
    ip.draw_ellipse(c, (CX - 18, 426, CX + 18, 462), ip.GOLD_RAMP, edge=ip.INK, width=6)
    ip.draw_ellipse(c, (guard_c[0] - 12, guard_c[1] - 12, guard_c[0] + 12, guard_c[1] + 12), ["#fff6c2", "#ff7740", "#9c1e34"], edge=ip.INK, width=4)

    ip.draw_glint(c, (CX, 66), 24, 30, "#ffffff", glow=False)
    ip.draw_glint(c, (172, 164), 14, 18, "#fff2bd", glow=False)
    return pe._finish_power(c, is_buff=True, seed=1004, rim_strength=0.35)


def draw_blossoming_lily_power() -> Image.Image:
    """旧梦盛放的百合 (持续 AC BUFF): Translucent spectral indigo-white lily blooming on a midnight shield."""
    c = ip.new_power_canvas(SIZE)
    outer_sh = ip.catmull_rom_points([
        (CX, 56), (392, 96), (408, 134), (392, 276), (336, 382), (CX, 456),
        (176, 382), (120, 276), (104, 134), (120, 96),
    ], steps=9, closed=True)
    ip.draw_polygon(c, outer_sh, ip.SILVER_RAMP, start=(120, 60), end=(392, 446), edge=ip.INK, width=9)

    inner_sh = ip.catmull_rom_points([
        (CX, 90), (362, 122), (376, 152), (360, 270), (312, 360), (CX, 422),
        (200, 360), (152, 270), (136, 152), (150, 122),
    ], steps=9, closed=True)
    ip.draw_polygon(c, inner_sh, ["#5551a8", "#272363", "#121036", "#09081e"], radial_center=(CX, 224), radial_radius=212, edge=ip.INK, width=7)
    sm = ip.poly_mask(c.size, inner_sh)
    pe._clipped_glow(c, sm, (CX, 234), 160, "#cbb8ff", 0.58)
    pe._clipped_glow(c, sm, (CX, 160), 100, "#9be0ff", 0.34)

    # Translucent glowing spectral lily directly honoring 旧梦盛放的百合.png!
    _draw_mini_lily(
        c, (CX, 240), scale=1.08,
        petal_pal=["#ffffff", "#e8e3ff", "#a7b4f5", "#5a5ba8"],
        vein_color="#d9d4ff",
    )
    # Floating dream motes around bloom
    for px, py, r in ((166, 154, 7), (350, 162, 6), (178, 336, 5), (344, 326, 6)):
        ip.draw_ellipse(c, (px - r, py - r, px + r, py + r), ["#ffffff", "#c4d8ff"], edge=None)
    ip.draw_glint(c, (CX, 240), 26, 32, "#ffffff", glow=False)
    ip.draw_glint(c, (176, 142), 14, 18, "#e6eeff", glow=False)
    return pe._finish_power(c, is_buff=True, seed=1005, rim_strength=0.34)


def draw_blossoming_lily_turn_ac_power() -> Image.Image:
    """旧梦盛放的百合 (回合 AC BUFF): Luminous pearl lily blossom framed by a cyan-gold barrier ring."""
    c = ip.new_power_canvas(SIZE)
    ip.draw_arc_band(c, (CX, CY), 142, 182, 0, 360, ["#d4f4ff", "#66a9de", "#37519c"], edge=ip.INK, edge_width=9, grad_start=(92, 92), grad_end=(420, 420))
    ip.draw_arc_band(c, (CX, CY), 156, 168, 200, 340, [ip.GOLD_HI, ip.GOLD, ip.GOLD_DARK], edge=None, edge_width=0)
    ip.draw_ellipse(c, (116, 116, 396, 396), ["#4c4e9c", "#212159", "#0f0f2e"], radial_center=(CX, 232), radial_radius=152, edge=ip.INK, width=7)
    im = ip.ellipse_mask(c.size, (120, 120, 392, 392))
    pe._clipped_glow(c, im, (CX, CY), 124, "#b2dcff", 0.56)

    _draw_mini_lily(
        c, (CX, CY), scale=0.88,
        petal_pal=["#ffffff", "#ebf5ff", "#b5d2f7", "#6f86c9"],
        vein_color="#cde4ff", tilt_deg=18,
    )
    for deg in (0, 90, 180, 270):
        a = math.radians(deg)
        rx, ry = CX + math.cos(a) * 162, CY + math.sin(a) * 162
        ip.draw_ellipse(c, (rx - 10, ry - 10, rx + 10, ry + 10), ip.GOLD_RAMP, edge=ip.INK, width=4)
    ip.draw_glint(c, (148, 168), 16, 20, "#ffffff", glow=False)
    return pe._finish_power(c, is_buff=True, seed=1006, rim_strength=0.34)


def draw_harmonica_of_time_power() -> Image.Image:
    """时之口琴 (BUFF): Engraved antique brass harmonica beside a luminous ivory lily petal."""
    c = ip.new_power_canvas(SIZE)
    # Soft warm-ivory focus clock-halo backdrop
    ip.draw_ellipse(c, (88, 88, 424, 424), ["#75628a", "#3d2f54", "#1b142e"], radial_center=(CX, 236), radial_radius=176, edge=ip.INK, width=9)
    hm = ip.ellipse_mask(c.size, (96, 96, 416, 416))
    pe._clipped_glow(c, hm, (CX, 240), 148, "#fff0bd", 0.44)
    for deg in range(0, 360, 30):
        a = math.radians(deg)
        r0 = 132 if deg % 90 == 0 else 146
        ip.draw_stroke(c, [(CX + math.cos(a) * r0, CY + math.sin(a) * r0), (CX + math.cos(a) * 158, CY + math.sin(a) * 158)], ip.GOLD_LIGHT, 3.8 if deg % 90 == 0 else 2.2, opacity=0.75)

    # Diagonal antique brass-gold harmonica (honoring Harmonica of Time.jpg!)
    ang_deg = 24
    comb_pts = pe._rot_pts([(96, 232), (416, 232), (416, 306), (96, 306)], center=(CX, 256), deg=ang_deg)
    ip.draw_polygon(c, comb_pts, ["#4f2b20", "#261210"], start=(100, 232), end=(412, 306), edge=ip.INK, width=8)
    # Reed holes gleaming dark amber along front lip
    for i in range(8):
        hx = 122 + i * 38
        hole = pe._rot_pts([(hx, 260), (hx + 22, 260), (hx + 22, 294), (hx, 294)], center=(CX, 256), deg=ang_deg)
        ip.draw_polygon(c, hole, ["#1a0b0e", "#3d1e18"], edge=ip.GOLD_DARK, width=2.5)

    # Top engraved brushed brass coverplate
    plate = pe._rot_pts([(104, 184), (408, 184), (408, 258), (104, 258)], center=(CX, 256), deg=ang_deg)
    ip.draw_polygon(c, plate, ["#fff8d6", "#e8c87d", "#b58447", "#6e472b"], start=(120, 184), end=(390, 260), edge=ip.INK, width=8)
    # Delicate filigree wave scroll engravings
    scroll1 = pe._rot_pts(ip.bezier_points((134, 224), (210, 194), (286, 226), (374, 206), steps=24), center=(CX, 256), deg=ang_deg)
    ip.draw_stroke(c, scroll1, "#70492b", 4.5, opacity=0.72)
    scroll2 = pe._rot_pts(ip.bezier_points((144, 238), (228, 252), (308, 214), (366, 240), steps=24), center=(CX, 256), deg=ang_deg)
    ip.draw_stroke(c, scroll2, "#fffce6", 3.2, opacity=0.80)
    # Corner screws
    for sx_p in (122, 390):
        pt = pe._rot_pts([(sx_p, 206)], center=(CX, 256), deg=ang_deg)[0]
        ip.draw_ellipse(c, (pt[0] - 8, pt[1] - 8, pt[0] + 8, pt[1] + 8), ip.GOLD_RAMP, edge=ip.INK, width=3)

    # Glowing ivory lily petal resting gently at lower left (matching Harmonica of Time.jpg!)
    ip.draw_petal(
        c, (166, 336), (76, 404), width=56, curve=-0.16,
        colors=["#ffffff", "#fff9e8", "#e8dbc5", "#c4b099"],
        vein_color="#d6c6ad", edge=ip.INK, edge_width=6,
    )
    ip.draw_glint(c, (348, 174), 16, 22, "#ffffff", glow=False)
    ip.draw_glint(c, (150, 356), 14, 18, "#fff8d6", glow=False)
    return pe._finish_power(c, is_buff=True, seed=1007, rim_strength=0.33)


def draw_attack_bonus_reduction_power() -> Image.Image:
    """攻击加值削减 / 豪耄战斗减益 (DEBUFF): Snapped crimson-steel blade pointing down behind a plum cross-bar."""
    c = ip.new_power_canvas(SIZE)
    ip.draw_ellipse(c, (90, 90, 422, 422), ["#6e1e36", "#380d20", "#170511"], radial_center=(CX, CY), radial_radius=170, edge=ip.INK, width=9)
    # Downward fractured blade
    blade_top = [(222, 128), (290, 128), (282, 232), (248, 250), (228, 218)]
    blade_bot = [(226, 266), (258, 286), (284, 260), (286, 344), (CX, 422), (226, 344)]
    ip.draw_polygon(c, blade_top, ["#e0d6e8", "#8f84a8", "#483a63"], start=(222, 128), end=(290, 240), edge=ip.INK, width=8)
    ip.draw_polygon(c, blade_bot, ["#c9b8d4", "#705d85", "#38284a"], start=(226, 266), end=(286, 422), edge=ip.INK, width=8)
    # Guard & pommel at top
    ip.draw_rounded_rect(c, (166, 98, 346, 134), 14, ["#d98f98", "#8a2c40", "#3d0f1d"], edge=ip.INK, width=7)
    ip.draw_rounded_rect(c, (236, 42, 276, 102), 10, ["#52182b", "#260914"], edge=ip.INK, width=6)

    # Diagonal crimson strike-out slash across the break!
    ip.draw_stroke(c, [(126, 316), (386, 198)], ip.INK, 26)
    ip.draw_stroke(c, [(126, 316), (386, 198)], ["#ffd6dc", "#f24b67", "#9e1c36"], 12)
    # Downward crimson chevron arrow beside lower blade
    for ox in (148, 364):
        chev = [(ox - 24, 326), (ox, 358), (ox + 24, 326), (ox + 24, 350), (ox, 382), (ox - 24, 350)]
        ip.draw_polygon(c, chev, ["#ffbbc6", "#c92c47", "#611326"], edge=ip.INK, width=5)

    ip.draw_glint(c, (CX, 258), 18, 22, "#ffd9a8", glow=False)
    return pe._finish_power(c, is_buff=False, seed=1008, rim_strength=0.35)


def draw_turn_attack_bonus_reduction_power() -> Image.Image:
    """豪耄回合减益 (DEBUFF): Iconic glowing heterochromatic cat eyes (amber-gold & galaxy-violet) suppressing foe."""
    c = ip.new_power_canvas(SIZE)
    # Subtle silver-white cat ears tucked behind upper brow (reads unmistakably as CAT at 32px!)
    for sx in (-1, 1):
        ear = ip.catmull_rom_points([
            (CX + sx * 76, 134),
            (CX + sx * 142, 46),
            (CX + sx * 176, 78),
            (CX + sx * 170, 178),
            (CX + sx * 116, 188),
        ], steps=8, closed=True)
        ip.draw_polygon(c, ear, ["#f7f2ff", "#bdb0d4", "#6b5a8c"], start=(CX + sx * 142, 50), end=(CX + sx * 116, 184), edge=ip.INK, width=8)
        inner_ear = [(CX + sx * 102, 136), (CX + sx * 138, 82), (CX + sx * 150, 146)]
        ip.draw_polygon(c, inner_ear, ["#ffd6e4", "#d97aa0", "#7d365c"], start=(CX + sx * 138, 82), end=(CX + sx * 126, 146), edge=ip.INK, width=4)

    # Fluffed silver-white feline forehead silhouette shield framing the blazing eyes (honoring Nice Cat.jpg!)
    face = ip.catmull_rom_points([
        (CX, 98), (376, 114), (434, 198), (444, 276), (398, 354),
        (CX, 408), (114, 354), (68, 276), (78, 198), (136, 114),
    ], steps=9, closed=True)
    ip.draw_polygon(c, face, ["#f7f2ff", "#ccc2de", "#8677a6", "#423363"], radial_center=(CX, 212), radial_radius=216, edge=ip.INK, width=10)

    # Signature rainbow-gold forehead flame mark directly from Nice Cat.jpg!
    mark = ip.catmull_rom_points([(CX, 104), (282, 148), (CX, 200), (230, 148)], steps=8, closed=True)
    ip.draw_polygon(c, mark, ["#fff8a6", "#ffaa33", "#4080ff", "#a442ff"], start=(CX, 104), end=(CX, 200), edge=ip.INK, width=5)
    for sx in (-1, 1):
        flank = [(CX + sx * 36, 128), (CX + sx * 56, 152), (CX + sx * 38, 184), (CX + sx * 26, 158)]
        ip.draw_polygon(c, flank, ["#ffe680", "#f263b0", "#4588ff"], start=(CX + sx * 36, 128), end=(CX + sx * 38, 184), edge=ip.INK, width=4)

    # Twin hypnotic almond eyes: LEFT = radiant amber-orange-blue, RIGHT = cosmic galaxy-violet-cyan!
    eye_specs = (
        (-90, ["#fff8c2", "#ffaa38", "#ff4d6d", "#55288a"], "#ff789e"),
        (90, ["#ffffff", "#d98cff", "#5a42ff", "#1e1259"], "#85c8ff"),
    )
    for ox, iris_pal, rim_c in eye_specs:
        ex, ey = CX + ox, 256.0
        eye_poly = ip.catmull_rom_points([
            (ex - 64, ey + (10 if ox < 0 else -4)),
            (ex - 16, ey - 46),
            (ex + 44, ey - 24),
            (ex + 64, ey + (2 if ox < 0 else 10)),
            (ex + 18, ey + 44),
            (ex - 42, ey + 36),
        ], steps=8, closed=True)
        # Magenta/pink eyeliner glow
        ip.draw_polygon(c, eye_poly, rim_c, edge=ip.INK, width=13)
        ip.draw_polygon(c, eye_poly, ["#1d0e2e", "#120821"], edge=ip.INK, width=7)
        # Luminous iris disc
        ip.draw_ellipse(c, (ex - 42, ey - 40, ex + 42, ey + 40), iris_pal, radial_center=(ex, ey), radial_radius=44, edge=ip.INK, width=4)
        # Crisp bright white star flare inside each pupil (signature Nice Cat look!)
        pe._draw_four_point_diamond(c, (ex, ey), 26, 36, ["#ffffff", "#fff8d6"], edge=None, edge_width=0)
        ip.draw_glint(c, (ex, ey), 44, 52, "#ffffff", glow=False)

    # Cute pink triangular nose anchored cleanly below the gaze
    nose = ip.catmull_rom_points([(232, 326), (280, 326), (CX, 358)], steps=7, closed=True)
    ip.draw_polygon(c, nose, ["#ffd4e0", "#d96a8c", "#802b4f"], edge=ip.INK, width=5)

    # Crimson suppression cross-bar chevrons at lower edge to read unmistakably as DEBUFF
    ip.draw_stroke(c, [(212, 384), (CX, 412), (300, 384)], ip.INK, 14)
    ip.draw_stroke(c, [(212, 384), (CX, 412), (300, 384)], ["#ffc2cc", "#e03a58"], 6.5)
    return pe._finish_power(c, is_buff=False, seed=1009, rim_strength=0.35)


def draw_low_tide_power() -> Image.Image:
    """滞留于你身畔的退潮 (BUFF): Golden sunset horizon, receding sapphire tide & gilded boat prow."""
    c = ip.new_power_canvas(SIZE)
    # Grand roundel compass sea-mirror medallion
    ip.draw_ellipse(c, (72, 72, 440, 440), ip.GOLD_RAMP, start=(100, 80), end=(412, 432), edge=ip.INK, width=10)
    inner_box = (102, 102, 410, 410)
    disc_m = ip.ellipse_mask(c.size, inner_box)

    # Golden amber sunset sky filling upper half (directly honoring Low Tide Lingering Where You Are.jpg!)
    ip.fill_mask_linear(c, disc_m, ["#fffae0", "#ffd97d", "#f0a254", "#9e5c6b"], (CX, 102), (CX, 286))
    pe._clipped_glow(c, disc_m, (186, 232), 140, "#fff8d6", 0.72)

    # Receding calm twilight-blue ocean filling lower half
    wave_pts = ip.catmull_rom_points([
        (80, 272), (168, 260), (256, 278), (344, 262), (432, 274),
        (432, 424), (80, 424),
    ], steps=9, closed=True)
    wave_m = np.minimum(np.asarray(disc_m), np.asarray(ip.poly_mask(c.size, wave_pts)))
    wave_mask = Image.fromarray(wave_m)
    ip.fill_mask_linear(c, wave_mask, ["#ffd89e", "#6f8fd4", "#2a3c78", "#121a40"], (CX, 260), (CX, 410))
    # Shimmering sunset reflection bands on water
    for wy, hw, col in ((284, 72, "#fff3b8"), (308, 52, "#ffd980"), (332, 34, "#ffe9a8")):
        ip.draw_stroke(c, [(196 - hw, wy), (196 + hw, wy)], col, 5.0, opacity=0.80)

    # Iconic gilded dark-blue gondola/boat prow curving gracefully from left (honoring the card art!)
    prow = ip.catmull_rom_points([
        (86, 304), (176, 306), (250, 284), (272, 224), (264, 174),
        (292, 212), (294, 282), (256, 346), (176, 378), (86, 378),
    ], steps=9, closed=True)
    prow_m = np.minimum(np.asarray(disc_m), np.asarray(ip.poly_mask(c.size, prow)))
    prow_mask = Image.fromarray(prow_m)
    ip.fill_mask_linear(c, prow_mask, ["#5c72ab", "#263261", "#101633"], (100, 220), (292, 378))
    # Gilded ornate prow edge trim
    trim = ip.catmull_rom_points([(264, 174), (292, 212), (294, 282), (256, 346)], steps=9)
    ip.draw_stroke(c, trim, ip.INK, 14)
    ip.draw_stroke(c, trim, [ip.GOLD_HI, ip.GOLD, ip.GOLD_MID], 7.0)
    ip.draw_stroke(c, prow[:5], ip.INK, 6)

    # Inner compass ring redraw for razor-sharp edge
    ip.draw_arc_band(c, (CX, CY), 152, 162, 0, 360, ip.INK, edge=None, edge_width=0)
    # Floating violet-white star sparkles above the quiet tide (echoing Lily's blessing & crit growth)
    pe._draw_four_point_diamond(c, (344, 178), 26, 34, ["#ffffff", "#fff2a8", "#d4a8ff"], edge=ip.INK, edge_width=4)
    pe._draw_four_point_diamond(c, (176, 162), 18, 24, ["#ffffff", "#fff8cc"], edge=ip.INK, edge_width=3)
    ip.draw_glint(c, (268, 174), 18, 22, "#fffce0", glow=False)
    return pe._finish_power(c, is_buff=True, seed=1010, rim_strength=0.33)


POWER_PAINTERS = {
    "ebony_gatekeeper_power": (draw_ebony_gatekeeper_power, True),
    "ac_reduction_power": (draw_ac_reduction_power, False),
    "sadness_for_meaningless_power": (draw_sadness_for_meaningless_power, True),
    "turn_attack_bonus_power": (draw_turn_attack_bonus_power, True),
    "blossoming_lily_power": (draw_blossoming_lily_power, True),
    "blossoming_lily_turn_ac_power": (draw_blossoming_lily_turn_ac_power, True),
    "harmonica_of_time_power": (draw_harmonica_of_time_power, True),
    "attack_bonus_reduction_power": (draw_attack_bonus_reduction_power, False),
    "turn_attack_bonus_reduction_power": (draw_turn_attack_bonus_reduction_power, False),
    "low_tide_power": (draw_low_tide_power, True),
}


def main() -> None:
    parser = argparse.ArgumentParser()
    parser.add_argument("--sheet", default=None)
    args = parser.parse_args()

    exported: list[Path] = []
    labels: list[str] = []
    for key, (fn, is_buff) in POWER_PAINTERS.items():
        master = fn()
        out_path = ip.export_power(master, key, size=128, fill_ratio=0.89)
        exported.append(out_path)
        tag = "BUF" if is_buff else "DEB"
        labels.append(f"[{tag}] {key}")
        print(f"Exported Power icon: {out_path}")

    if args.sheet and exported:
        sheet = ip.make_contact_sheet(
            exported,
            args.sheet,
            labels=labels,
            bg_colors=("#1b1524", "#ede3d3"),
            sizes=(128, 48, 32),
            cols=5,
            title="Lily 2026-12-30 Powers — 128 / 48 / 32px",
        )
        print(f"Contact sheet saved: {sheet}")


if __name__ == "__main__":
    main()
