"""Shared painterly icon toolkit for Lily's code-painted relic and power icons.

Matches Lily's luxury botanical-occult style (see tools/visuals/draw_weighted_die.py
and lily/images/relics/big/{withered_lily,perfume_blending_bottle,lead_weighted_20_sided_die}.png):
dark plum ink (#211529), champagne gold bevels, silver/pearl highlights, jewel gradients,
specular glints, rim lighting, subtle painterly grain, and strong silhouette readability.
"""
from __future__ import annotations

import math
from pathlib import Path
from typing import Iterable, Sequence

import cv2
import numpy as np
from PIL import Image, ImageColor, ImageDraw, ImageFilter, ImageFont


MOD_ROOT = Path(__file__).resolve().parents[3]
RELICS_DEST = MOD_ROOT / "lily" / "images" / "relics"
RELICS_BIG_DEST = RELICS_DEST / "big"
POWERS_DEST = MOD_ROOT / "lily" / "images" / "powers"
CACHE_DIR = MOD_ROOT.parents[1] / ".cache" / "lily_icons"

# --- Lily's cohesive color palette ---
INK = "#211529"
INK_DEEP = "#180f26"
INK_SOFT = "#2b1836"

GOLD_HI = "#fffce6"
GOLD_LIGHT = "#fff2b1"
GOLD = "#ffda80"
GOLD_MID = "#d48e42"
GOLD_DARK = "#b4693a"
GOLD_SHADE = "#6b3740"

SILVER_HI = "#faf9ff"
SILVER_LIGHT = "#d7d0ed"
SILVER = "#a7bcd7"
SILVER_MID = "#7983a6"
SILVER_DARK = "#5b517b"
SILVER_SHADE = "#2a2040"

IVORY_HI = "#fffdf5"
IVORY = "#f4ebd7"
IVORY_SHADE = "#c8b29b"
LILY_BLUSH = "#d9a9b8"

LAVENDER = "#decffa"
MAUVE = "#a496ce"
VIOLET = "#72569b"
PLUM = "#483057"
ABYSS = "#271f40"

DAWN_BLUE = "#78a9e0"
SAPPHIRE = "#3a5fa8"
CYAN_GLOW = "#9fe3f0"
ICE_BLUE = "#cfe8ff"

ROSE = "#d87d98"
CRIMSON = "#b5364c"
CRIMSON_HI = "#f28593"
BLOOD = "#5c192b"
EMBER = "#ff8552"

CEDAR_SAGE = "#6ea48e"
CEDAR_LIGHT = "#a7d4be"
CEDAR_WOOD = "#8c4a38"
EMERALD = "#5fb88a"
AMBER = "#f0a943"
HONEY = "#ffd479"

BUFF_RIM = "#f6e7bd"
DEBUFF_RIM = "#d94f68"

GOLD_RAMP = [GOLD_HI, GOLD_LIGHT, GOLD, GOLD_MID, GOLD_DARK]
SILVER_RAMP = [SILVER_HI, SILVER_LIGHT, SILVER, SILVER_MID, SILVER_DARK]
VIOLET_RAMP = [LAVENDER, MAUVE, VIOLET, PLUM, ABYSS]
SAPPHIRE_RAMP = [ICE_BLUE, DAWN_BLUE, SAPPHIRE, "#243566", ABYSS]
CRIMSON_RAMP = [CRIMSON_HI, CRIMSON, "#7e2238", BLOOD, "#2a0e1b"]
IVORY_RAMP = [IVORY_HI, IVORY, "#e3d3bc", IVORY_SHADE, "#7d6064"]


def rgba(color: str | Sequence[int], alpha: int | None = None) -> tuple[int, int, int, int]:
    """Parse hex/CSS color or RGB(A) tuple to an (R, G, B, A) uint8 tuple."""
    if isinstance(color, str):
        parsed = ImageColor.getrgb(color)
        if len(parsed) == 3:
            parsed = (*parsed, 255)
    else:
        t = tuple(int(v) for v in color)
        parsed = (*t, 255) if len(t) == 3 else t[:4]
    if alpha is not None:
        parsed = (parsed[0], parsed[1], parsed[2], int(alpha))
    return parsed


def _interp_palette(t: np.ndarray, colors: Sequence[str | Sequence[int]]) -> np.ndarray:
    parsed = np.array([rgba(c) for c in colors], dtype=np.float32)
    stops = np.linspace(0.0, 1.0, len(parsed))
    tc = np.clip(t, 0.0, 1.0)
    out = np.empty((*tc.shape, 4), dtype=np.float32)
    for ch in range(4):
        out[..., ch] = np.interp(tc, stops, parsed[:, ch])
    return np.clip(out, 0, 255).astype(np.uint8)


# --- Canvas constructors ---

def new_relic_canvas(size: int = 1024) -> Image.Image:
    return Image.new("RGBA", (size, size), (0, 0, 0, 0))


def new_power_canvas(size: int = 512) -> Image.Image:
    return Image.new("RGBA", (size, size), (0, 0, 0, 0))


# --- Gradient fills ---

def fill_mask_linear(
    canvas: Image.Image,
    mask: Image.Image,
    colors: Sequence[str | Sequence[int]],
    start: Sequence[float],
    end: Sequence[float],
    opacity: float = 1.0,
) -> Image.Image:
    """Composite a multi-stop linear gradient clipped by mask onto canvas."""
    box = mask.getbbox()
    if not box:
        return canvas
    x0, y0, x1, y1 = box
    yy, xx = np.mgrid[y0:y1, x0:x1].astype(np.float32)
    dx = float(end[0]) - float(start[0])
    dy = float(end[1]) - float(start[1])
    denom = dx * dx + dy * dy
    t = np.zeros_like(xx) if denom < 1e-6 else ((xx - start[0]) * dx + (yy - start[1]) * dy) / denom
    grad = _interp_palette(t, colors)
    m_arr = np.asarray(mask.crop(box), dtype=np.float32) / 255.0
    grad[..., 3] = np.clip(grad[..., 3].astype(np.float32) * m_arr * opacity, 0, 255).astype(np.uint8)
    patch = Image.fromarray(grad, "RGBA")
    layer = Image.new("RGBA", canvas.size, (0, 0, 0, 0))
    layer.paste(patch, (x0, y0))
    canvas.alpha_composite(layer)
    return canvas


def fill_mask_radial(
    canvas: Image.Image,
    mask: Image.Image,
    colors: Sequence[str | Sequence[int]],
    center: Sequence[float],
    radius: float,
    aspect: Sequence[float] = (1.0, 1.0),
    opacity: float = 1.0,
) -> Image.Image:
    """Composite a multi-stop radial gradient clipped by mask onto canvas."""
    box = mask.getbbox()
    if not box:
        return canvas
    x0, y0, x1, y1 = box
    yy, xx = np.mgrid[y0:y1, x0:x1].astype(np.float32)
    ax, ay = float(aspect[0]), float(aspect[1])
    r = max(float(radius), 1e-4)
    dist = np.sqrt(((xx - center[0]) / ax) ** 2 + ((yy - center[1]) / ay) ** 2) / r
    grad = _interp_palette(dist, colors)
    m_arr = np.asarray(mask.crop(box), dtype=np.float32) / 255.0
    grad[..., 3] = np.clip(grad[..., 3].astype(np.float32) * m_arr * opacity, 0, 255).astype(np.uint8)
    patch = Image.fromarray(grad, "RGBA")
    layer = Image.new("RGBA", canvas.size, (0, 0, 0, 0))
    layer.paste(patch, (x0, y0))
    canvas.alpha_composite(layer)
    return canvas


def _apply_fill(
    canvas: Image.Image,
    mask: Image.Image,
    colors: str | Sequence[str | Sequence[int]],
    start: Sequence[float] | None = None,
    end: Sequence[float] | None = None,
    radial_center: Sequence[float] | None = None,
    radial_radius: float | None = None,
    aspect: Sequence[float] = (1.0, 1.0),
    opacity: float = 1.0,
) -> None:
    if isinstance(colors, str) or (isinstance(colors, Sequence) and len(colors) > 0 and isinstance(colors[0], (int, float))):
        c = rgba(colors)  # type: ignore[arg-type]
        if opacity < 1.0:
            c = (c[0], c[1], c[2], int(round(c[3] * opacity)))
        layer = Image.new("RGBA", canvas.size, c)
        zero = Image.new("RGBA", canvas.size, (0, 0, 0, 0))
        composed = Image.composite(layer, zero, mask)
        canvas.alpha_composite(composed)
        return
    box = mask.getbbox()
    if not box:
        return
    if radial_center is not None:
        rad = radial_radius if radial_radius is not None else max(box[2] - box[0], box[3] - box[1]) * 0.6
        fill_mask_radial(canvas, mask, colors, radial_center, rad, aspect=aspect, opacity=opacity)
    else:
        s = start if start is not None else (box[0], box[1])
        e = end if end is not None else (box[2], box[3])
        fill_mask_linear(canvas, mask, colors, s, e, opacity=opacity)


# --- Curves and supersampled masks ---

def bezier_points(
    p0: Sequence[float],
    p1: Sequence[float],
    p2: Sequence[float],
    p3: Sequence[float] | None = None,
    steps: int = 48,
) -> list[tuple[float, float]]:
    """Sample a quadratic (p3=None) or cubic Bezier curve."""
    ts = np.linspace(0.0, 1.0, max(2, steps))
    a = np.asarray(p0, dtype=np.float32)
    b = np.asarray(p1, dtype=np.float32)
    c = np.asarray(p2, dtype=np.float32)
    if p3 is None:
        pts = ((1 - ts)[:, None] ** 2) * a + 2 * ((1 - ts) * ts)[:, None] * b + (ts[:, None] ** 2) * c
    else:
        d = np.asarray(p3, dtype=np.float32)
        pts = (
            ((1 - ts)[:, None] ** 3) * a
            + 3 * (((1 - ts) ** 2) * ts)[:, None] * b
            + 3 * ((1 - ts) * (ts ** 2))[:, None] * c
            + (ts[:, None] ** 3) * d
        )
    return [(float(p[0]), float(p[1])) for p in pts]


def catmull_rom_points(
    pts: Sequence[Sequence[float]],
    steps: int = 16,
    closed: bool = False,
) -> list[tuple[float, float]]:
    """Interpolate smooth Catmull-Rom spline through control points."""
    p = [np.asarray(pt, dtype=np.float32) for pt in pts]
    n = len(p)
    if n < 3:
        return [(float(x[0]), float(x[1])) for x in p]
    out: list[tuple[float, float]] = []
    segs = n if closed else n - 1
    for i in range(segs):
        p0 = p[(i - 1) % n] if closed else p[max(0, i - 1)]
        p1 = p[i % n]
        p2 = p[(i + 1) % n]
        p3 = p[(i + 2) % n] if closed else p[min(n - 1, i + 2)]
        for k in range(steps):
            t = k / steps
            t2 = t * t
            t3 = t2 * t
            val = 0.5 * (
                (2 * p1)
                + (-p0 + p2) * t
                + (2 * p0 - 5 * p1 + 4 * p2 - p3) * t2
                + (-p0 + 3 * p1 - 3 * p2 + p3) * t3
            )
            out.append((float(val[0]), float(val[1])))
    if not closed:
        out.append((float(p[-1][0]), float(p[-1][1])))
    return out


def poly_mask(size: tuple[int, int], points: Sequence[Sequence[float]], ss: int = 2) -> Image.Image:
    """Create a supersampled anti-aliased L mask for a polygon."""
    w, h = size
    hi = Image.new("L", (w * ss, h * ss), 0)
    pts = [(float(p[0]) * ss, float(p[1]) * ss) for p in points]
    ImageDraw.Draw(hi).polygon(pts, fill=255)
    return hi.resize(size, Image.Resampling.LANCZOS) if ss > 1 else hi


def stroke_mask(
    size: tuple[int, int],
    points: Sequence[Sequence[float]],
    width: float,
    closed: bool = False,
    ss: int = 2,
) -> Image.Image:
    """Create a supersampled anti-aliased stroke L mask."""
    w, h = size
    hi = Image.new("L", (w * ss, h * ss), 0)
    pts = [(float(p[0]) * ss, float(p[1]) * ss) for p in points]
    if closed and pts:
        pts.append(pts[0])
    draw = ImageDraw.Draw(hi)
    lw = max(1, int(round(width * ss)))
    draw.line(pts, fill=255, width=lw, joint="curve")
    r = lw / 2.0
    for pt in (pts if closed else (pts[0], pts[-1])):
        draw.ellipse((pt[0] - r, pt[1] - r, pt[0] + r, pt[1] + r), fill=255)
    return hi.resize(size, Image.Resampling.LANCZOS) if ss > 1 else hi


def ellipse_mask(size: tuple[int, int], bbox: Sequence[float], ss: int = 2) -> Image.Image:
    w, h = size
    hi = Image.new("L", (w * ss, h * ss), 0)
    b = tuple(float(v) * ss for v in bbox)
    ImageDraw.Draw(hi).ellipse(b, fill=255)
    return hi.resize(size, Image.Resampling.LANCZOS) if ss > 1 else hi


def rounded_rect_mask(size: tuple[int, int], bbox: Sequence[float], radius: float, ss: int = 2) -> Image.Image:
    w, h = size
    hi = Image.new("L", (w * ss, h * ss), 0)
    b = tuple(float(v) * ss for v in bbox)
    ImageDraw.Draw(hi).rounded_rectangle(b, radius=radius * ss, fill=255)
    return hi.resize(size, Image.Resampling.LANCZOS) if ss > 1 else hi


# --- Core shape painters ---

def draw_polygon(
    canvas: Image.Image,
    points: Sequence[Sequence[float]],
    colors: str | Sequence[str | Sequence[int]],
    start: Sequence[float] | None = None,
    end: Sequence[float] | None = None,
    edge: str | Sequence[int] | None = None,
    width: float = 0,
    radial_center: Sequence[float] | None = None,
    radial_radius: float | None = None,
    aspect: Sequence[float] = (1.0, 1.0),
    opacity: float = 1.0,
    ss: int = 2,
) -> Image.Image:
    if edge is not None and width > 0:
        em = stroke_mask(canvas.size, points, width, closed=True, ss=ss)
        _apply_fill(canvas, em, edge, opacity=opacity)
    m = poly_mask(canvas.size, points, ss=ss)
    _apply_fill(canvas, m, colors, start, end, radial_center, radial_radius, aspect, opacity)
    if edge is not None and width > 0:
        # Crisp half-width inner pass so seam stays razor clean on top.
        em2 = stroke_mask(canvas.size, points, max(1.0, width * 0.55), closed=True, ss=ss)
        _apply_fill(canvas, em2, edge, opacity=opacity)
    return canvas


def draw_ellipse(
    canvas: Image.Image,
    bbox: Sequence[float],
    colors: str | Sequence[str | Sequence[int]],
    start: Sequence[float] | None = None,
    end: Sequence[float] | None = None,
    edge: str | Sequence[int] | None = None,
    width: float = 0,
    radial_center: Sequence[float] | None = None,
    radial_radius: float | None = None,
    aspect: Sequence[float] = (1.0, 1.0),
    opacity: float = 1.0,
    ss: int = 2,
) -> Image.Image:
    x0, y0, x1, y1 = bbox
    if edge is not None and width > 0:
        hw = width * 0.5
        em = ellipse_mask(canvas.size, (x0 - hw, y0 - hw, x1 + hw, y1 + hw), ss=ss)
        _apply_fill(canvas, em, edge, opacity=opacity)
    m = ellipse_mask(canvas.size, bbox, ss=ss)
    _apply_fill(canvas, m, colors, start, end, radial_center, radial_radius, aspect, opacity)
    return canvas


def draw_rounded_rect(
    canvas: Image.Image,
    bbox: Sequence[float],
    radius: float,
    colors: str | Sequence[str | Sequence[int]],
    start: Sequence[float] | None = None,
    end: Sequence[float] | None = None,
    edge: str | Sequence[int] | None = None,
    width: float = 0,
    radial_center: Sequence[float] | None = None,
    radial_radius: float | None = None,
    opacity: float = 1.0,
    ss: int = 2,
) -> Image.Image:
    x0, y0, x1, y1 = bbox
    if edge is not None and width > 0:
        hw = width * 0.5
        em = rounded_rect_mask(canvas.size, (x0 - hw, y0 - hw, x1 + hw, y1 + hw), radius + hw, ss=ss)
        _apply_fill(canvas, em, edge, opacity=opacity)
    m = rounded_rect_mask(canvas.size, bbox, radius, ss=ss)
    _apply_fill(canvas, m, colors, start, end, radial_center, radial_radius, opacity=opacity)
    return canvas


def draw_stroke(
    canvas: Image.Image,
    points: Sequence[Sequence[float]],
    colors: str | Sequence[str | Sequence[int]],
    width: float,
    closed: bool = False,
    start: Sequence[float] | None = None,
    end: Sequence[float] | None = None,
    opacity: float = 1.0,
    ss: int = 2,
) -> Image.Image:
    m = stroke_mask(canvas.size, points, width, closed=closed, ss=ss)
    _apply_fill(canvas, m, colors, start, end, opacity=opacity)
    return canvas


def draw_ribbon(
    canvas: Image.Image,
    center_pts: Sequence[Sequence[float]],
    widths: float | Sequence[float],
    colors: str | Sequence[str | Sequence[int]],
    edge: str | Sequence[int] | None = INK,
    edge_width: float = 5,
    start: Sequence[float] | None = None,
    end: Sequence[float] | None = None,
    ss: int = 2,
) -> Image.Image:
    """Paint a variable-width smooth ribbon, stem, banner, or energy trail."""
    pts = [np.asarray(p, dtype=np.float32) for p in center_pts]
    n = len(pts)
    if n < 2:
        return canvas
    if isinstance(widths, (int, float)):
        ws = [float(widths)] * n
    else:
        w_src = np.asarray(widths, dtype=np.float32)
        ws = np.interp(np.linspace(0, 1, n), np.linspace(0, 1, len(w_src)), w_src).tolist()
    left: list[tuple[float, float]] = []
    right: list[tuple[float, float]] = []
    for i, p in enumerate(pts):
        tang = pts[min(n - 1, i + 1)] - pts[max(0, i - 1)]
        ln = float(np.linalg.norm(tang))
        if ln < 1e-5:
            norm = np.array([0.0, 1.0], dtype=np.float32)
        else:
            norm = np.array([-tang[1] / ln, tang[0] / ln], dtype=np.float32)
        half = ws[i] * 0.5
        left.append((float(p[0] + norm[0] * half), float(p[1] + norm[1] * half)))
        right.append((float(p[0] - norm[0] * half), float(p[1] - norm[1] * half)))
    poly = left + right[::-1]
    s = start if start is not None else tuple(pts[0])
    e = end if end is not None else tuple(pts[-1])
    return draw_polygon(canvas, poly, colors, start=s, end=e, edge=edge, width=edge_width, ss=ss)


def draw_arc_band(
    canvas: Image.Image,
    center: Sequence[float],
    r_inner: float,
    r_outer: float,
    start_deg: float,
    end_deg: float,
    colors: str | Sequence[str | Sequence[int]],
    edge: str | Sequence[int] | None = INK,
    edge_width: float = 4,
    steps: int = 72,
    grad_start: Sequence[float] | None = None,
    grad_end: Sequence[float] | None = None,
    ss: int = 2,
) -> Image.Image:
    cx, cy = float(center[0]), float(center[1])
    full_ring = abs(end_deg - start_deg) >= 359.5
    angs = np.deg2rad(np.linspace(start_deg, end_deg, max(8, steps), endpoint=not full_ring))
    outer = [(cx + math.cos(a) * r_outer, cy + math.sin(a) * r_outer) for a in angs]
    inner = [(cx + math.cos(a) * r_inner, cy + math.sin(a) * r_inner) for a in angs[::-1]]
    if full_ring:
        m_out = poly_mask(canvas.size, outer, ss=ss)
        m_in = poly_mask(canvas.size, inner, ss=ss)
        ring_mask = Image.fromarray(np.maximum(0, np.asarray(m_out, dtype=np.int16) - np.asarray(m_in, dtype=np.int16)).astype(np.uint8))
        if edge is not None and edge_width > 0:
            draw_stroke(canvas, outer, edge, edge_width, closed=True, ss=ss)
            draw_stroke(canvas, inner, edge, edge_width, closed=True, ss=ss)
        _apply_fill(canvas, ring_mask, colors, start=grad_start, end=grad_end)
        if edge is not None and edge_width > 0:
            ew2 = max(1.0, edge_width * 0.55)
            draw_stroke(canvas, outer, edge, ew2, closed=True, ss=ss)
            draw_stroke(canvas, inner, edge, ew2, closed=True, ss=ss)
        return canvas
    pts = outer + inner
    return draw_polygon(canvas, pts, colors, start=grad_start, end=grad_end, edge=edge, width=edge_width, ss=ss)


def draw_petal(
    canvas: Image.Image,
    base: Sequence[float],
    tip: Sequence[float],
    width: float,
    curve: float = 0.0,
    colors: Sequence[str | Sequence[int]] | None = None,
    vein_color: str | Sequence[int] | None = None,
    edge: str | Sequence[int] | None = INK,
    edge_width: float = 5,
    ss: int = 2,
) -> Image.Image:
    """Paint a graceful arched lily/botanical petal with optional central vein."""
    b = np.asarray(base, dtype=np.float32)
    t = np.asarray(tip, dtype=np.float32)
    axis = t - b
    length = max(1e-4, float(np.linalg.norm(axis)))
    u = axis / length
    v = np.array([-u[1], u[0]], dtype=np.float32)
    c_off = v * (curve * length)

    left = bezier_points(
        b,
        b + u * (0.28 * length) + v * (width * 0.62) + c_off * 0.45,
        b + u * (0.72 * length) + v * (width * 0.40) + c_off * 0.90,
        t,
        steps=28,
    )
    right = bezier_points(
        t,
        b + u * (0.70 * length) - v * (width * 0.34) + c_off * 0.78,
        b + u * (0.26 * length) - v * (width * 0.56) + c_off * 0.38,
        b,
        steps=28,
    )
    pal = colors if colors is not None else [GOLD_LIGHT, IVORY_HI, IVORY, LILY_BLUSH]
    draw_polygon(canvas, left + right, pal, start=b, end=t, edge=edge, width=edge_width, ss=ss)
    if vein_color is not None:
        vein = bezier_points(
            b + u * (0.06 * length),
            b + u * (0.45 * length) + c_off * 0.55,
            b + u * (0.86 * length) + c_off * 0.78,
            steps=24,
        )
        draw_stroke(canvas, vein, vein_color, max(1.8, width * 0.055), opacity=0.72, ss=ss)
    return canvas


# --- Luxury craft components ---

def draw_metallic_bevel(
    canvas: Image.Image,
    points: Sequence[Sequence[float]],
    outer_colors: Sequence[str | Sequence[int]] | None = None,
    inner_ratio: float = 0.14,
    edge: str | Sequence[int] | None = INK,
    edge_width: float = 5,
    ss: int = 2,
) -> Image.Image:
    """Paint a beveled metallic polygon border around an interior face."""
    pts = np.asarray(points, dtype=np.float32)
    mid = pts.mean(axis=0)
    light_pal = outer_colors if outer_colors is not None else [GOLD_HI, GOLD_LIGHT, GOLD, GOLD_MID, GOLD_DARK]
    shade_pal = [GOLD_SHADE, GOLD_MID, GOLD_DARK, "#472731"] if outer_colors is None else list(outer_colors)[::-1]
    n = len(pts)
    for i in range(n):
        p = pts[i]
        q = pts[(i + 1) % n]
        p_in = p + inner_ratio * (mid - p)
        q_in = q + inner_ratio * (mid - q)
        normal_hint = (p + q - 2 * mid)
        pal = light_pal if float(normal_hint @ np.array([-0.6, -0.8])) >= 0 else shade_pal
        draw_polygon(canvas, [p, q, q_in, p_in], pal, start=p, end=q, edge=edge, width=max(1.0, edge_width * 0.45), ss=ss)
    return canvas


def draw_glass_vial(
    canvas: Image.Image,
    center: Sequence[float],
    radius: float,
    liquid_colors: Sequence[str | Sequence[int]] = ("#ffefc2", AMBER, "#c96f28", "#6e311d"),
    fill_ratio: float = 0.68,
    glass_tint: str = "#eef6ff",
    edge: str | Sequence[int] = INK,
    edge_width: float = 8,
    neck_height: float | None = None,
    stopper_colors: Sequence[str | Sequence[int]] | None = None,
) -> Image.Image:
    """Paint a luminous spherical perfume flask / potion orb with liquid and specular arcs."""
    cx, cy = float(center[0]), float(center[1])
    r = float(radius)
    nh = neck_height if neck_height is not None else r * 0.34
    nw = r * 0.32

    # Neck behind rim
    neck_box = (cx - nw, cy - r - nh * 0.85, cx + nw, cy - r * 0.55)
    draw_rounded_rect(
        canvas,
        neck_box,
        nw * 0.25,
        [SILVER_LIGHT, glass_tint, SILVER_MID, SILVER_DARK],
        start=(cx - nw, cy - r),
        end=(cx + nw, cy - r),
        edge=edge,
        width=max(2, edge_width * 0.7),
    )

    # Outer glass body
    orb_box = (cx - r, cy - r, cx + r, cy + r)
    draw_ellipse(
        canvas,
        orb_box,
        [glass_tint, "#c6cde6", "#6d6087", "#36294a"],
        radial_center=(cx - r * 0.28, cy - r * 0.30),
        radial_radius=r * 1.45,
        edge=edge,
        width=edge_width,
    )

    # Liquid clipped inside inner glass wall
    inner_r = r * 0.88
    inner_mask = ellipse_mask(canvas.size, (cx - inner_r, cy - inner_r, cx + inner_r, cy + inner_r))
    surface_y = cy + inner_r - 2.0 * inner_r * max(0.08, min(0.95, fill_ratio))
    liq_rect = Image.new("L", canvas.size, 0)
    ImageDraw.Draw(liq_rect).rectangle((cx - r, surface_y, cx + r, cy + r), fill=255)
    liq_mask = Image.fromarray(np.minimum(np.asarray(inner_mask), np.asarray(liq_rect)))
    fill_mask_radial(
        canvas,
        liq_mask,
        liquid_colors,
        center=(cx - inner_r * 0.18, surface_y + inner_r * 0.38),
        radius=inner_r * 1.45,
    )
    # Glowing meniscus ellipse
    men_h = max(6.0, inner_r * 0.14)
    half_chord = math.sqrt(max(0.0, inner_r * inner_r - (surface_y - cy) ** 2))
    if half_chord > 6:
        draw_ellipse(
            canvas,
            (cx - half_chord, surface_y - men_h * 0.5, cx + half_chord, surface_y + men_h * 0.5),
            ["#fffbe6", liquid_colors[0]],
            start=(cx - half_chord, surface_y),
            end=(cx + half_chord, surface_y),
            opacity=0.68,
        )

    # Glossy crescent highlight
    draw_arc_band(
        canvas,
        (cx, cy),
        r * 0.66,
        r * 0.81,
        198,
        258,
        ["#ffffff", glass_tint],
        edge=None,
        edge_width=0,
        grad_start=(cx - r * 0.8, cy - r * 0.7),
        grad_end=(cx, cy),
    )
    # Subtle bounce rim bottom-right
    draw_arc_band(
        canvas,
        (cx, cy),
        r * 0.76,
        r * 0.85,
        20,
        80,
        [GOLD_LIGHT, "#ffffff"],
        edge=None,
        edge_width=0,
    )

    # Stopper collar
    spal = stopper_colors if stopper_colors is not None else GOLD_RAMP
    collar_box = (cx - nw * 1.18, cy - r - nh * 0.32, cx + nw * 1.18, cy - r + nh * 0.25)
    draw_rounded_rect(canvas, collar_box, nw * 0.25, spal, start=(collar_box[0], collar_box[1]), end=(collar_box[2], collar_box[1]), edge=edge, width=max(2, edge_width * 0.6))
    return canvas


def draw_wax_seal(
    canvas: Image.Image,
    center: Sequence[float],
    radius: float,
    wax_colors: Sequence[str | Sequence[int]] = CRIMSON_RAMP,
    rim_colors: Sequence[str | Sequence[int]] | None = None,
    lobes: int = 12,
    edge: str | Sequence[int] = INK,
    edge_width: float = 6,
) -> Image.Image:
    """Paint a scalloped sealing-wax medallion."""
    cx, cy = float(center[0]), float(center[1])
    pts = []
    steps = lobes * 8
    for i in range(steps):
        a = 2 * math.pi * i / steps
        rr = radius * (1.0 + 0.08 * math.sin(a * lobes))
        pts.append((cx + math.cos(a) * rr, cy + math.sin(a) * rr))
    draw_polygon(canvas, pts, wax_colors, radial_center=(cx - radius * 0.25, cy - radius * 0.30), radial_radius=radius * 1.45, edge=edge, width=edge_width)
    r_pal = rim_colors if rim_colors is not None else [wax_colors[0], wax_colors[-1]]
    draw_ellipse(
        canvas,
        (cx - radius * 0.72, cy - radius * 0.72, cx + radius * 0.72, cy + radius * 0.72),
        r_pal,
        start=(cx - radius * 0.7, cy - radius * 0.7),
        end=(cx + radius * 0.7, cy + radius * 0.7),
        edge=edge,
        width=max(1.5, edge_width * 0.45),
    )
    draw_ellipse(
        canvas,
        (cx - radius * 0.56, cy - radius * 0.56, cx + radius * 0.56, cy + radius * 0.56),
        wax_colors,
        radial_center=(cx + radius * 0.15, cy + radius * 0.2),
        radial_radius=radius * 0.9,
    )
    return canvas


def draw_d20_silhouette(
    canvas: Image.Image,
    center: Sequence[float],
    radius: float,
    palette: Sequence[str | Sequence[int]] = VIOLET_RAMP,
    frame_colors: Sequence[str | Sequence[int]] = GOLD_RAMP,
    edge: str | Sequence[int] = INK,
    edge_width: float = 6,
    label: str | None = None,
    label_colors: Sequence[str | Sequence[int]] = GOLD_RAMP,
    rotation_deg: float = -12.0,
) -> Image.Image:
    """Paint a crisp faceted d20 die matching lead_weighted_20_sided_die.png."""
    cx, cy = float(center[0]), float(center[1])
    rot = math.radians(rotation_deg)
    hull = [
        (cx + math.cos(rot - math.pi / 2 + i * math.pi / 3) * radius,
         cy + math.sin(rot - math.pi / 2 + i * math.pi / 3) * radius)
        for i in range(6)
    ]
    inner_r = radius * 0.56
    tri = [
        (cx + math.cos(rot - math.pi / 2 + i * 2 * math.pi / 3) * inner_r,
         cy + math.sin(rot - math.pi / 2 + i * 2 * math.pi / 3) * inner_r)
        for i in range(3)
    ]
    draw_polygon(canvas, hull, palette[-1], edge=edge, width=edge_width)
    # Six outer facets connecting hull to central triangle
    t_map = (0, 1, 1, 2, 2, 0)
    for i in range(6):
        p = hull[i]
        q = hull[(i + 1) % 6]
        t = tri[t_map[i]]
        if i in (0, 5):
            f_pal = [palette[0], palette[1], palette[2]]
        elif i in (1, 4):
            f_pal = [palette[1], palette[2], palette[3]]
        else:
            f_pal = [palette[2], palette[3], palette[4] if len(palette) > 4 else palette[-1]]
        draw_polygon(canvas, [p, q, t], f_pal, start=p, end=t, edge=edge, width=max(1.5, edge_width * 0.45))
        draw_stroke(canvas, [p, q], frame_colors[1 if i in (0, 5, 4) else 3], max(1.5, radius * 0.045))
    # Central triangle face
    draw_polygon(canvas, tri, palette, start=tri[0], end=tri[2], edge=frame_colors[2], width=max(2.0, radius * 0.055))
    draw_stroke(canvas, [tri[0], tri[1]], frame_colors[0], max(1.2, radius * 0.032))
    if label:
        draw_text_engraved(canvas, label, (cx, cy + radius * 0.04), int(radius * 0.56), colors=label_colors, bevel_depth=max(1, int(radius * 0.03)))
    return canvas


def draw_glint(
    canvas: Image.Image,
    center: Sequence[float],
    rx: float,
    ry: float | None = None,
    color: str | Sequence[int] = "#fffbe1",
    points: int = 4,
    rotation_deg: float = 0.0,
    glow: bool = True,
) -> Image.Image:
    """Paint a crisp multi-point sparkle star with optional subtle bloom."""
    cx, cy = float(center[0]), float(center[1])
    ry = rx if ry is None else float(ry)
    rot = math.radians(rotation_deg)
    n = points * 2
    star = []
    for i in range(n):
        a = rot + i * math.pi / points
        scale = 1.0 if i % 2 == 0 else 0.19
        star.append((cx + math.cos(a) * rx * scale, cy + math.sin(a) * ry * scale))
    if glow:
        gl = Image.new("RGBA", canvas.size, (0, 0, 0, 0))
        r_g = max(rx, ry) * 0.9
        m = ellipse_mask(canvas.size, (cx - r_g, cy - r_g, cx + r_g, cy + r_g))
        fill_mask_radial(gl, m, [rgba(color, 130), rgba(color, 0)], (cx, cy), r_g)
        canvas.alpha_composite(gl)
    draw_polygon(canvas, star, color)
    return canvas


def add_glow_circle(
    canvas: Image.Image,
    center: Sequence[float],
    radius: float,
    color: str | Sequence[int],
    intensity: float = 0.55,
    behind: bool = True,
) -> Image.Image:
    """Add a soft radial glow behind (or in front of) existing artwork."""
    cx, cy = float(center[0]), float(center[1])
    layer = Image.new("RGBA", canvas.size, (0, 0, 0, 0))
    m = ellipse_mask(canvas.size, (cx - radius, cy - radius, cx + radius, cy + radius))
    c0 = rgba(color, int(255 * intensity))
    c1 = rgba(color, 0)
    fill_mask_radial(layer, m, [c0, c1], (cx, cy), radius)
    if behind:
        layer.alpha_composite(canvas)
        canvas.paste(layer, (0, 0))
    else:
        canvas.alpha_composite(layer)
    return canvas


def add_rim_light(
    canvas: Image.Image,
    light_dir: Sequence[float] = (-0.65, -0.76),
    color: str | Sequence[int] = "#fff0c8",
    strength: float = 0.35,
    sigma: float = 3.0,
) -> Image.Image:
    """Apply directional edge rim lighting following the painted silhouette."""
    arr = np.asarray(canvas, dtype=np.float32) / 255.0
    alpha = arr[..., 3]
    blurred = cv2.GaussianBlur(alpha, (0, 0), sigma)
    dy, dx = np.gradient(blurred)
    lx, ly = float(light_dir[0]), float(light_dir[1])
    ln = max(1e-5, math.hypot(lx, ly))
    lx, ly = lx / ln, ly / ln
    rim = np.clip((dx * lx + dy * ly) * 5.2, 0.0, 1.0) * (alpha > 0.15) * strength
    c = np.array(rgba(color)[:3], dtype=np.float32) / 255.0
    arr[..., :3] = np.clip(arr[..., :3] + rim[..., None] * c, 0.0, 1.0)
    result = Image.fromarray(np.uint8(arr * 255 + 0.5), "RGBA")
    canvas.paste(result, (0, 0))
    return canvas


def add_ink_outline(
    canvas: Image.Image,
    color: str | Sequence[int] = INK,
    width: int = 6,
    behind: bool = True,
) -> Image.Image:
    """Add a clean dilated contour around the current silhouette."""
    if width <= 0:
        return canvas
    k = width * 2 + 1
    kernel = cv2.getStructuringElement(cv2.MORPH_ELLIPSE, (k, k))
    alpha = np.asarray(canvas.getchannel("A"))
    dilated = cv2.dilate(alpha, kernel)
    layer = Image.new("RGBA", canvas.size, rgba(color))
    layer.putalpha(Image.fromarray(np.uint8(np.minimum(dilated, 255))))
    if behind:
        layer.alpha_composite(canvas)
        canvas.paste(layer, (0, 0))
    else:
        canvas.alpha_composite(layer)
    return canvas


def add_drop_shadow(
    canvas: Image.Image,
    offset: Sequence[int] = (10, 14),
    blur: float = 14.0,
    color: str | Sequence[int] = "#12091c",
    opacity: float = 0.40,
) -> Image.Image:
    """Place a soft offset drop shadow behind existing artwork."""
    alpha = canvas.getchannel("A").filter(ImageFilter.GaussianBlur(blur))
    a_arr = np.asarray(alpha, dtype=np.float32) * opacity
    shadow = Image.new("RGBA", canvas.size, rgba(color))
    shadow.putalpha(Image.fromarray(np.uint8(np.clip(a_arr, 0, 255))))
    base = Image.new("RGBA", canvas.size, (0, 0, 0, 0))
    base.paste(shadow, (int(offset[0]), int(offset[1])))
    base.alpha_composite(canvas)
    canvas.paste(base, (0, 0))
    return canvas


def add_power_badge_rim(
    canvas: Image.Image,
    is_buff: bool = True,
    ink_width: int = 10,
    rim_width: int = 6,
    glow_sigma: float = 7.0,
) -> Image.Image:
    """Frame a 512px power icon with crisp dark plum ink + subtle Buff/Debuff rim.

    Guarantees instant Buff vs Debuff recognition and crisp separation over dark
    combat backgrounds at 48px and 32px.
    """
    rim_color = BUFF_RIM if is_buff else DEBUFF_RIM
    add_ink_outline(canvas, color=INK_DEEP, width=ink_width, behind=True)
    # Soft outer rim + thin luminous edge
    alpha = np.asarray(canvas.getchannel("A"))
    k_rim = rim_width * 2 + 1
    dil = cv2.dilate(alpha, cv2.getStructuringElement(cv2.MORPH_ELLIPSE, (k_rim, k_rim)))
    outer = Image.new("RGBA", canvas.size, rgba(rim_color, 215))
    outer.putalpha(Image.fromarray(np.uint8(np.clip(dil * 0.92, 0, 255))))

    glow_alpha = cv2.GaussianBlur(dil.astype(np.float32), (0, 0), glow_sigma) * (0.28 if is_buff else 0.36)
    glow = Image.new("RGBA", canvas.size, rgba(rim_color))
    glow.putalpha(Image.fromarray(np.uint8(np.clip(glow_alpha, 0, 255))))

    base = Image.new("RGBA", canvas.size, (0, 0, 0, 0))
    base.alpha_composite(glow)
    base.alpha_composite(outer)
    base.alpha_composite(canvas)
    canvas.paste(base, (0, 0))
    return canvas


def add_grain(canvas: Image.Image, sigma: float = 2.2, seed: int = 42) -> Image.Image:
    """Add subtle painterly film grain while keeping transparent pixels strictly zero."""
    data = np.asarray(canvas).copy()
    rng = np.random.default_rng(seed)
    noise = rng.normal(0.0, sigma, (data.shape[0], data.shape[1], 1))
    data[..., :3] = np.clip(data[..., :3].astype(np.float32) + noise, 0, 255).astype(np.uint8)
    data[data[..., 3] == 0] = 0
    canvas.paste(Image.fromarray(data, "RGBA"), (0, 0))
    return canvas


def _load_font(font_name: str, size: int) -> ImageFont.FreeTypeFont | ImageFont.ImageFont:
    candidates = [
        font_name,
        str(Path("C:/Windows/Fonts") / font_name),
        "C:/Windows/Fonts/palab.ttf",
        "C:/Windows/Fonts/georgiab.ttf",
        "C:/Windows/Fonts/timesbd.ttf",
        "C:/Windows/Fonts/arialbd.ttf",
    ]
    for cand in candidates:
        try:
            return ImageFont.truetype(cand, size)
        except OSError:
            continue
    return ImageFont.load_default()


def draw_text_engraved(
    canvas: Image.Image,
    text: str,
    center: Sequence[float],
    font_size: int,
    colors: Sequence[str | Sequence[int]] = GOLD_RAMP,
    font_name: str = "palab.ttf",
    bevel_depth: int = 4,
    shadow_color: str = INK_DEEP,
    stroke_width: int = 2,
) -> Image.Image:
    """Render serif engraved text with plum recess shadow and metallic bevel."""
    font = _load_font(font_name, font_size)
    stamp = Image.new("L", (canvas.width, canvas.height), 0)
    cx, cy = int(round(center[0])), int(round(center[1]))
    ImageDraw.Draw(stamp).text((cx, cy), text, fill=255, font=font, anchor="mm", stroke_width=stroke_width)
    box = stamp.getbbox()
    if not box:
        return canvas
    m_arr = np.asarray(stamp)
    rim = cv2.dilate(m_arr, cv2.getStructuringElement(cv2.MORPH_ELLIPSE, (bevel_depth * 2 + 1,) * 2))
    layer = Image.new("RGBA", canvas.size, rgba(shadow_color))
    layer.putalpha(Image.fromarray(rim))
    sh = Image.new("RGBA", canvas.size, (0, 0, 0, 0))
    sh.paste(layer, (0, max(1, bevel_depth // 2)))
    canvas.alpha_composite(sh)
    fill_mask_linear(canvas, stamp, colors, (box[0], box[1]), (box[0], box[3]))
    shine = cv2.subtract(m_arr, np.roll(m_arr, (max(1, bevel_depth // 2), max(1, bevel_depth // 3)), axis=(0, 1)))
    sh_layer = Image.new("RGBA", canvas.size, rgba(GOLD_HI, 220))
    sh_layer.putalpha(Image.fromarray(shine))
    canvas.alpha_composite(sh_layer)
    return canvas


# --- Exporters ---

def _fit_square(source: Image.Image, canvas_size: int, content_side: int, sharpen: bool = False) -> Image.Image:
    bbox = source.getbbox()
    cropped = source.crop(bbox) if bbox else source
    factor = content_side / max(cropped.size)
    dims = (max(1, round(cropped.width * factor)), max(1, round(cropped.height * factor)))
    art = cropped.resize(dims, Image.Resampling.LANCZOS)
    if sharpen:
        rgb_sharp = art.convert("RGB").filter(ImageFilter.UnsharpMask(radius=0.85, percent=48, threshold=3))
        rgb_sharp.putalpha(art.getchannel("A"))
        art = rgb_sharp
    square = Image.new("RGBA", (canvas_size, canvas_size), (0, 0, 0, 0))
    square.paste(art, ((canvas_size - art.width) // 2, (canvas_size - art.height) // 2), art)
    return square


def build_dilated_outline(small: Image.Image) -> Image.Image:
    """Match tools/visuals/prepare_relic_icons.py and LilyMonsterIconCache.BuildDilatedOutline."""
    y, x = np.ogrid[-3:4, -3:4]
    kernel = np.uint8(x * x + y * y <= 9)
    alpha = cv2.dilate(np.asarray(small.getchannel("A")), kernel)
    mask = np.uint8(np.where(alpha > 2, alpha * 0.9, 0))
    out = Image.new("RGBA", small.size, (255, 255, 255, 255))
    out.putalpha(Image.fromarray(mask))
    return out


def export_relic(img: Image.Image, asset_key: str, side: int = 114) -> dict[str, Path]:
    """Export 128px relic icon, 128px dilated white outline, and 256px big icon."""
    RELICS_DEST.mkdir(parents=True, exist_ok=True)
    RELICS_BIG_DEST.mkdir(parents=True, exist_ok=True)
    src = img.convert("RGBA")
    small = _fit_square(src, 128, side, sharpen=True)
    outline = build_dilated_outline(small)
    big = _fit_square(src, 256, side * 2, sharpen=False)
    p_small = RELICS_DEST / f"{asset_key}.png"
    p_outline = RELICS_DEST / f"{asset_key}_outline.png"
    p_big = RELICS_BIG_DEST / f"{asset_key}.png"
    small.save(p_small)
    outline.save(p_outline)
    big.save(p_big)
    return {"icon": p_small, "outline": p_outline, "big": p_big}


def export_power(img: Image.Image, asset_key: str, size: int = 128, fill_ratio: float = 0.89) -> Path:
    """Export a crisp RGBA power icon (128x128 by default, strong presence at 32-48px)."""
    POWERS_DEST.mkdir(parents=True, exist_ok=True)
    src = img.convert("RGBA")
    content = max(16, int(round(size * fill_ratio)))
    out = _fit_square(src, size, content, sharpen=True)
    p_out = POWERS_DEST / f"{asset_key}.png"
    out.save(p_out)
    return p_out


# --- QA Contact Sheets ---

def make_contact_sheet(
    paths: Sequence[str | Path],
    out_path: str | Path,
    labels: Sequence[str] | None = None,
    bg_colors: Sequence[str] = ("#1c1626", "#ebe2d2"),
    sizes: Sequence[int] = (128, 48, 32),
    cols: int = 5,
    title: str = "",
) -> Path:
    """Render a labeled contact sheet showing every icon across dark/light BGs and thumbnail sizes."""
    out = Path(out_path)
    out.parent.mkdir(parents=True, exist_ok=True)
    n = len(paths)
    if n == 0:
        raise ValueError("paths must not be empty")
    lbls = list(labels) if labels is not None else [Path(p).stem for p in paths]
    main_sz = sizes[0]
    thumbs = list(sizes[1:])
    font_title = _load_font("arialbd.ttf", 22)
    font_lbl = _load_font("arial.ttf", 14)

    cell_pad = 14
    tile_w = max(main_sz * len(bg_colors) + cell_pad * (len(bg_colors) + 1), 170)
    thumb_row_h = (max(thumbs) + 16) if thumbs else 0
    cell_h = main_sz + thumb_row_h + 44
    rows = (n + cols - 1) // cols
    header_h = 46 if title else 16
    sheet_w = cols * tile_w + 24
    sheet_h = rows * cell_h + header_h + 20

    sheet = Image.new("RGBA", (sheet_w, sheet_h), rgba("#110d17"))
    draw = ImageDraw.Draw(sheet)
    if title:
        draw.text((16, 12), title, fill=rgba("#fff2c2"), font=font_title)

    for idx, (p, lbl) in enumerate(zip(paths, lbls)):
        r = idx // cols
        c = idx % cols
        ox = 12 + c * tile_w
        oy = header_h + r * cell_h
        draw.rounded_rectangle((ox + 2, oy + 2, ox + tile_w - 2, oy + cell_h - 4), radius=8, fill=rgba("#211b2c"), outline=rgba("#3b2f4d"), width=1)
        with Image.open(p) as raw:
            icon = raw.convert("RGBA")
        # Main sizes across dark & light BGs
        bx = ox + cell_pad
        for bg in bg_colors:
            bg_box = (bx, oy + 8, bx + main_sz, oy + 8 + main_sz)
            draw.rounded_rectangle(bg_box, radius=6, fill=rgba(bg))
            resized = icon.resize((main_sz, main_sz), Image.Resampling.LANCZOS)
            sheet.alpha_composite(resized, (bx, oy + 8))
            bx += main_sz + cell_pad
        # Small thumbnails on dark + light strip
        if thumbs:
            tx = ox + cell_pad
            ty = oy + 16 + main_sz
            for tsz in thumbs:
                for bg in bg_colors:
                    draw.rectangle((tx, ty, tx + tsz, ty + tsz), fill=rgba(bg))
                    sheet.alpha_composite(icon.resize((tsz, tsz), Image.Resampling.LANCZOS), (tx, ty))
                    tx += tsz + 6
                tx += 10
        draw.text((ox + 10, oy + cell_h - 26), lbl[:34], fill=rgba("#e9dff5"), font=font_lbl)

    sheet.save(out)
    return out
