"""Create queue Confirm (ON/OFF) and Reset (Microsoft Word Repeat) icons derived directly
from STS2's vanilla peek_button.png stone hexagon style.

Outputs 256x256 RGBA PNG textures to:
    lily/images/ui/combat/portent/queue_confirm_on.png
    lily/images/ui/combat/portent/queue_confirm_off.png
    lily/images/ui/combat/portent/queue_reset.png

And a side-by-side comparison preview in .cache/queue_buttons_preview.png.
"""
from __future__ import annotations

import math
import sys
from pathlib import Path

import cv2
import numpy as np
from PIL import Image, ImageDraw, ImageFilter

MOD_ROOT = Path(__file__).resolve().parents[3]
WORKSPACE_ROOT = MOD_ROOT.parents[1]
PEEK_SRC = WORKSPACE_ROOT / "GameBeta" / "images" / "packed" / "common_ui" / "peek_button.png"
OUT_DIR = MOD_ROOT / "lily" / "images" / "ui" / "combat" / "portent"
PREVIEW_PATH = WORKSPACE_ROOT / ".cache" / "queue_buttons_preview.png"

SIZE = 256
MASTER = 512  # work at 2x then downsample with Lanczos for razor-sharp carved glyphs


def _hex_rgb(h: str) -> np.ndarray:
    h = h.lstrip("#")
    return np.array([int(h[i : i + 2], 16) for i in (0, 2, 4)], dtype=np.float32)


def _rounded_cap_stroke_mask(
    size: tuple[int, int],
    pts: list[tuple[float, float]],
    width: float,
    ss: int = 2,
) -> Image.Image:
    w, h = size[0] * ss, size[1] * ss
    m = Image.new("L", (w, h), 0)
    d = ImageDraw.Draw(m)
    spts = [(x * ss, y * ss) for x, y in pts]
    sw = max(1, int(round(width * ss)))
    if len(spts) >= 2:
        d.line(spts, fill=255, width=sw, joint="curve")
    r = width * ss * 0.5
    for x, y in (spts[0], spts[-1]):
        d.ellipse((x - r, y - r, x + r, y + r), fill=255)
    return m.resize(size, Image.Resampling.LANCZOS)


def _build_clean_stone_base() -> tuple[np.ndarray, np.ndarray, np.ndarray]:
    """Load vanilla peek_button.png, upscale cleanly, and inpaint out the center eye motif
    so we keep the exact stone hexagon silhouette, notches, cracks, speckles, and edge glow.

    Returns:
      base_lum:  (MASTER, MASTER) float32 luminance of the stone texture in [0, 1]
      rim_mask:  (MASTER, MASTER) float32 [0, 1] weight where original bright cyan rim glow sits
      alpha:     (MASTER, MASTER) float32 [0, 1] alpha mask
    """
    src = Image.open(PEEK_SRC).convert("RGBA")
    src = src.resize((MASTER, MASTER), Image.Resampling.BICUBIC)
    arr = np.asarray(src, dtype=np.float32)
    rgb = arr[..., :3]
    alpha = arr[..., 3] / 255.0

    # Measure original cyan glow strength: blue+green excess over red, strongest near border.
    r, g, b = rgb[..., 0], rgb[..., 1], rgb[..., 2]
    sat = (np.maximum(g, b) - r) / 255.0
    lum = (0.299 * r + 0.587 * g + 0.114 * b) / 255.0

    # Build elliptical mask covering the central eye motif so inpainting removes it cleanly
    # while keeping outer cracks, notches, speckles, and rim highlights untouched.
    yy, xx = np.mgrid[0:MASTER, 0:MASTER].astype(np.float32)
    cx, cy = MASTER * 0.5, MASTER * 0.495
    eye_dist = ((xx - cx) / (MASTER * 0.305)) ** 2 + ((yy - cy) / (MASTER * 0.205)) ** 2
    eye_inpaint = (eye_dist <= 1.0).astype(np.uint8) * 255

    # Inpaint luminance on 8-bit image to seamlessly bridge the stone grain across center.
    lum_u8 = np.clip(lum * 255.0, 0, 255).astype(np.uint8)
    cleaned_u8 = cv2.inpaint(lum_u8, eye_inpaint, inpaintRadius=18, flags=cv2.INPAINT_TELEA)
    cleaned_lum = cleaned_u8.astype(np.float32) / 255.0

    # Add subtle organic stone mottling strictly inside the inpainted center to match surrounding speckles.
    rng = np.random.default_rng(77)
    noise_lo = cv2.GaussianBlur(rng.normal(0.0, 1.0, (MASTER, MASTER)).astype(np.float32), (0, 0), 9.0)
    noise_hi = cv2.GaussianBlur(rng.normal(0.0, 1.0, (MASTER, MASTER)).astype(np.float32), (0, 0), 2.5)
    soft_eye = cv2.GaussianBlur((eye_dist <= 0.92).astype(np.float32), (0, 0), 14.0)
    cleaned_lum = np.clip(cleaned_lum + soft_eye * (noise_lo * 0.032 + noise_hi * 0.015), 0.0, 1.0)

    # Also detect a few tiny dark stone pits in the center matching peek_button's speckles.
    pits = np.zeros((MASTER, MASTER), dtype=np.float32)
    for _ in range(18):
        px = cx + rng.uniform(-MASTER * 0.22, MASTER * 0.22)
        py = cy + rng.uniform(-MASTER * 0.14, MASTER * 0.14)
        pr = rng.uniform(3.0, 8.0)
        d = ((xx - px) ** 2 + (yy - py) ** 2) <= pr ** 2
        pits[d] = np.maximum(pits[d], rng.uniform(0.018, 0.042))
    pits = cv2.GaussianBlur(pits, (0, 0), 1.6)
    cleaned_lum = np.clip(cleaned_lum - pits * soft_eye, 0.0, 1.0)

    # Compute rim glow mask from original edge band & saturation.
    alpha_u8 = (alpha > 0.25).astype(np.uint8)
    dist_in = cv2.distanceTransform(alpha_u8, cv2.DIST_L2, 5)
    border_band = np.clip(1.0 - dist_in / (MASTER * 0.075), 0.0, 1.0) ** 1.35
    rim_mask = np.clip(border_band * np.clip((sat - 0.06) / 0.30, 0.0, 1.0) * 1.25 + border_band * 0.32, 0.0, 1.0)
    rim_mask = np.clip(cv2.GaussianBlur(rim_mask, (0, 0), 1.2), 0.0, 1.0) * (alpha > 0.02)

    return cleaned_lum, rim_mask, alpha


def _colorize_stone(
    base_lum: np.ndarray,
    rim_mask: np.ndarray,
    alpha: np.ndarray,
    dark_hex: str,
    mid_hex: str,
    hi_hex: str,
    rim_hex: str,
    rim_strength: float,
    contrast_gamma: float = 1.0,
) -> Image.Image:
    """Map cleaned stone luminance + rim glow mask to RGBA using a three-stop color ramp."""
    dark = _hex_rgb(dark_hex)
    mid = _hex_rgb(mid_hex)
    hi = _hex_rgb(hi_hex)
    rim = _hex_rgb(rim_hex)

    # Normalize stone interior luminance into [0, 1] for crisp consistent contrast
    valid = alpha > 0.5
    p_lo = float(np.percentile(base_lum[valid], 4))
    p_hi = float(np.percentile(base_lum[valid], 96))
    t = np.clip((base_lum - p_lo) / max(0.05, p_hi - p_lo), 0.0, 1.0) ** contrast_gamma

    # 3-stop ramp: dark -> mid -> hi
    rgb = np.zeros((*base_lum.shape, 3), dtype=np.float32)
    low_m = t < 0.55
    tl = np.clip(t / 0.55, 0.0, 1.0)[..., None]
    th = np.clip((t - 0.55) / 0.45, 0.0, 1.0)[..., None]
    rgb = np.where(low_m[..., None], dark * (1.0 - tl) + mid * tl, mid * (1.0 - th) + hi * th)

    # Blend glowing rim border like vanilla peek_button.png
    rm = (rim_mask * rim_strength)[..., None]
    rgb = rgb * (1.0 - rm) + rim * rm

    # Subtle outer darkening on alpha fringe for clean edge antialiasing
    rgba = np.zeros((*base_lum.shape, 4), dtype=np.uint8)
    rgba[..., :3] = np.clip(rgb, 0, 255).astype(np.uint8)
    rgba[..., 3] = np.clip(alpha * 255.0, 0, 255).astype(np.uint8)
    return Image.fromarray(rgba, "RGBA")


def _carve_glyph(
    canvas: Image.Image,
    glyph_mask: Image.Image,
    groove_hex: str,
    fill_hex: str,
    highlight_hex: str,
    groove_spread: float,
    lit: bool,
    outer_glow_hex: str | None = None,
) -> None:
    """Emboss/carve a glyph into the stone face matching peek_button's carved eye aesthetic."""
    gm = np.asarray(glyph_mask, dtype=np.float32) / 255.0

    # Optional subtle outer halo behind lit glyph
    if lit and outer_glow_hex is not None:
        glow_m = cv2.GaussianBlur(gm, (0, 0), 14.0)
        glow_layer = Image.new("RGBA", canvas.size, (0, 0, 0, 0))
        gc = _hex_rgb(outer_glow_hex)
        arr_g = np.zeros((canvas.height, canvas.width, 4), dtype=np.uint8)
        arr_g[..., :3] = gc.astype(np.uint8)
        arr_g[..., 3] = np.clip(glow_m * 160.0, 0, 255).astype(np.uint8)
        glow_layer = Image.fromarray(arr_g, "RGBA")
        canvas.alpha_composite(glow_layer)

    # Recessed dark carved groove surrounding the glyph (just like the dark eye socket in peek_button!)
    k = max(3, int(groove_spread) * 2 + 1)
    kernel = cv2.getStructuringElement(cv2.MORPH_ELLIPSE, (k, k))
    groove = cv2.dilate(gm, kernel)
    groove = cv2.GaussianBlur(groove, (0, 0), 2.4)
    groove_arr = np.zeros((canvas.height, canvas.width, 4), dtype=np.uint8)
    groove_arr[..., :3] = _hex_rgb(groove_hex).astype(np.uint8)
    groove_arr[..., 3] = np.clip(groove * (225.0 if lit else 210.0), 0, 255).astype(np.uint8)
    canvas.alpha_composite(Image.fromarray(groove_arr, "RGBA"))

    # Slight downward carved bevel shadow inside the groove
    groove_hi = np.clip(np.roll(groove, -3, axis=0) - groove * 0.85, 0.0, 1.0)
    bevel_arr = np.zeros((canvas.height, canvas.width, 4), dtype=np.uint8)
    bevel_arr[..., :3] = _hex_rgb(highlight_hex).astype(np.uint8)
    bevel_arr[..., 3] = np.clip(groove_hi * (95.0 if lit else 40.0), 0, 255).astype(np.uint8)
    canvas.alpha_composite(Image.fromarray(bevel_arr, "RGBA"))

    # Main raised carved glyph fill with subtle top-to-bottom shading
    yy = np.linspace(0.0, 1.0, canvas.height, dtype=np.float32)[:, None]
    fc = _hex_rgb(fill_hex)
    hc = _hex_rgb(highlight_hex)
    shade = np.clip((yy - 0.30) / 0.45, 0.0, 1.0)[..., None]
    fg_rgb = hc * (1.0 - shade * (0.55 if lit else 0.70)) + fc * (shade * (0.55 if lit else 0.70))
    fg_arr = np.zeros((canvas.height, canvas.width, 4), dtype=np.uint8)
    fg_arr[..., :3] = np.clip(fg_rgb, 0, 255).astype(np.uint8)
    fg_arr[..., 3] = np.clip(gm * 255.0, 0, 255).astype(np.uint8)
    canvas.alpha_composite(Image.fromarray(fg_arr, "RGBA"))


def _checkmark_mask() -> Image.Image:
    cx, cy = MASTER * 0.5, MASTER * 0.49
    pts = [
        (cx - 88, cy + 4),
        (cx - 22, cy + 72),
        (cx + 96, cy - 66),
    ]
    return _rounded_cap_stroke_mask((MASTER, MASTER), pts, width=42.0)


def _word_repeat_mask() -> Image.Image:
    """Exact Microsoft Word Repeat (Ctrl+Y) clockwise open-circle arrow verified from screenshot,
    rendered with an analytical SDF for silky-smooth anti-aliased edges with zero polyline artifacts."""
    cx, cy = MASTER * 0.5, MASTER * 0.515
    r = 76.0
    half_sw = 12.0  # total stroke width = 24px at 512 master

    yy, xx = np.mgrid[0:MASTER, 0:MASTER].astype(np.float32)
    dx = xx - cx
    dy = yy - cy
    dist_r = np.hypot(dx, dy)

    # Clockwise arc from start_deg (-36°, upper-right ~1:45) around bottom/left to end_deg (270° = -90°, 12 o'clock)
    # Use continuous angle in [-90, 270] where 270 == -90
    ang_deg = np.degrees(np.arctan2(dy, dx))
    ang_cw = np.where(ang_deg < -90.0, ang_deg + 360.0, ang_deg)  # range [-90, 270)
    in_arc_span = ang_cw >= -36.0
    d_arc = np.where(in_arc_span, np.abs(dist_r - r), 1e6)

    # Round cap at the tail end (-36 deg)
    tail_rad = math.radians(-36.0)
    tx = cx + math.cos(tail_rad) * r
    ty = cy + math.sin(tail_rad) * r
    d_tail = np.hypot(xx - tx, yy - ty)

    # Arrowhead at 12 o'clock (top center): crisp L-shaped corner (horizontal arm left, vertical arm down)
    tip_x, tip_y = cx, cy - r
    arm_h = 54.0
    arm_v = 52.0
    # Signed distance to horizontal segment [(tip_x - arm_h, tip_y), (tip_x, tip_y)]
    hx = np.clip(xx, tip_x - arm_h, tip_x)
    d_h = np.hypot(xx - hx, yy - tip_y)
    # Signed distance to vertical segment [(tip_x, tip_y), (tip_x, tip_y + arm_v)]
    vy = np.clip(yy, tip_y, tip_y + arm_v)
    d_v = np.hypot(xx - tip_x, yy - vy)

    # Sharp square outer corner at (tip_x + half_sw, tip_y - half_sw) matching Word's crisp arrowhead
    corner_box = np.maximum(
        np.maximum(tip_x - half_sw - xx, xx - (tip_x + half_sw)),
        np.maximum(tip_y - half_sw - yy, yy - (tip_y + half_sw)),
    )

    d_all = np.minimum(np.minimum(d_arc, d_tail), np.minimum(d_h, d_v))
    sdf = np.minimum(d_all - half_sw, corner_box)
    alpha = np.clip(0.5 - sdf, 0.0, 1.0)
    return Image.fromarray((alpha * 255.0).astype(np.uint8), "L")


def main() -> None:
    OUT_DIR.mkdir(parents=True, exist_ok=True)
    PREVIEW_PATH.parent.mkdir(parents=True, exist_ok=True)

    base_lum, rim_mask, alpha = _build_clean_stone_base()
    check_m = _checkmark_mask()
    repeat_m = _word_repeat_mask()

    # 1. Confirm ON — radiant emerald-jade stone + bright warm gold-mint glowing rim + luminous ivory-gold checkmark
    confirm_on = _colorize_stone(
        base_lum, rim_mask, alpha,
        dark_hex="#18473c",
        mid_hex="#2d7a64",
        hi_hex="#47a688",
        rim_hex="#7df7be",
        rim_strength=0.92,
        contrast_gamma=0.95,
    )
    _carve_glyph(
        confirm_on, check_m,
        groove_hex="#0c2821",
        fill_hex="#f7d97a",
        highlight_hex="#fffbe6",
        groove_spread=11.0,
        lit=True,
        outer_glow_hex="#a6ffd6",
    )

    # 2. Confirm OFF — muted cool ash-slate stone + unlit dull rim + dark recessed flat checkmark
    confirm_off = _colorize_stone(
        base_lum, rim_mask, alpha,
        dark_hex="#25242c",
        mid_hex="#3a3943",
        hi_hex="#4c4b57",
        rim_hex="#5a5866",
        rim_strength=0.40,
        contrast_gamma=1.08,
    )
    _carve_glyph(
        confirm_off, check_m,
        groove_hex="#19181f",
        fill_hex="#5d5b69",
        highlight_hex="#747280",
        groove_spread=9.0,
        lit=False,
    )

    # 3. Reset (Microsoft Word Repeat Ctrl+Y) — muted amethyst-violet stone + lavender glowing rim + crisp cream-lavender arrow
    reset_btn = _colorize_stone(
        base_lum, rim_mask, alpha,
        dark_hex="#292140",
        mid_hex="#493b6b",
        hi_hex="#63518c",
        rim_hex="#c39eff",
        rim_strength=0.86,
        contrast_gamma=0.98,
    )
    _carve_glyph(
        reset_btn, repeat_m,
        groove_hex="#181228",
        fill_hex="#e6dafc",
        highlight_hex="#fff9ff",
        groove_spread=9.0,
        lit=True,
        outer_glow_hex="#c39eff",
    )

    for name, img in [
        ("queue_confirm_on.png", confirm_on),
        ("queue_confirm_off.png", confirm_off),
        ("queue_reset.png", reset_btn),
    ]:
        out = img.resize((SIZE, SIZE), Image.Resampling.LANCZOS)
        out.save(OUT_DIR / name)
        print(f"Saved {OUT_DIR / name} ({out.size})")

    # Visual comparison sheet: vanilla peek_button.png + our 3 icons at large & in-game tray scale
    sheet = Image.new("RGBA", (1120, 420), (14, 10, 22, 255))
    d = ImageDraw.Draw(sheet)
    orig = Image.open(PEEK_SRC).convert("RGBA").resize((200, 200), Image.Resampling.BICUBIC)
    items = [
        ("Vanilla Peek", orig),
        ("Confirm ON", confirm_on.resize((200, 200), Image.Resampling.LANCZOS)),
        ("Confirm OFF", confirm_off.resize((200, 200), Image.Resampling.LANCZOS)),
        ("Reset (Repeat)", reset_btn.resize((200, 200), Image.Resampling.LANCZOS)),
    ]
    for i, (label, thumb) in enumerate(items):
        x = 50 + i * 265
        sheet.alpha_composite(thumb, (x, 26))
        d.text((x + 62, 234), label, fill=(255, 246, 226, 255))

    # Row 2: simulated next to Lily's frame.png tray at real in-game scale (72px)
    frame_path = OUT_DIR / "frame.png"
    if frame_path.exists():
        fr = Image.open(frame_path).convert("RGBA").resize((642, 108), Image.Resampling.LANCZOS)
        sheet.alpha_composite(fr, (50, 286))
        sheet.alpha_composite(confirm_on.resize((76, 76), Image.Resampling.LANCZOS), (708, 302))
        sheet.alpha_composite(reset_btn.resize((72, 72), Image.Resampling.LANCZOS), (794, 304))
        sheet.alpha_composite(confirm_off.resize((76, 76), Image.Resampling.LANCZOS), (910, 302))
        sheet.alpha_composite(reset_btn.resize((72, 72), Image.Resampling.LANCZOS), (996, 304))

    sheet.save(PREVIEW_PATH)
    print(f"Preview saved to {PREVIEW_PATH}")


if __name__ == "__main__":
    main()
