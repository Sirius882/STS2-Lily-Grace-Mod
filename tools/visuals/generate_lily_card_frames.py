"""
Generate 3 high-resolution (1196x1688 RGBA) Lily card frames (Attack, Skill, Power)
faithful to E:/STS2_mod/artResources/Lily/卡框原画设定.png:
  1. Exact irregular hand-drawn outer scalloped contour extracted from 卡框原画设定.png
     and rebuilt cleanly with sharp crisp outlines at 2392x3376 -> 1196x1688.
  2. Exact bottom-right lily cluster, floating petals, and corner rounded stars extracted from
     卡框原画设定.png with crisp edge-preserving ink sharpening (upper-left corner left clean
     for the custom Energy Cost icon).
  3. Exact "Lily story" lettering style & upper-right placement matching 卡框原画设定.png.
  4. Exact vanilla STS2 Attack / Skill / Power inner portrait cutout & divider shapes from
     GameBeta/images/packed/common_ui/card/card_frame_{attack,skill,power}_s.png (2x).
"""

from __future__ import annotations

import argparse
import io
import math
import os
import time
from pathlib import Path

import cv2
import numpy as np
from PIL import Image, ImageDraw, ImageFont

OUT_W = 1196
OUT_H = 1688
SS = 2  # Render at 2392x3376 and downsample via LANCZOS to 1196x1688
W = OUT_W * SS
H = OUT_H * SS

# Frame rectangle inside 1196x1688 (in 1x coords, multiplied by SS)
FRAME_X0 = 42.0 * SS
FRAME_X1 = 1154.0 * SS
FRAME_Y0 = 56.0 * SS
FRAME_Y1 = 1632.0 * SS

# Reference frame box in 卡框原画设定.png (323x432)
DESIGN_X0 = 25.0
DESIGN_X1 = 288.0
DESIGN_Y0 = 39.0
DESIGN_Y1 = 384.0


def smoothstep(edge0: float, edge1: float, x: np.ndarray) -> np.ndarray:
    t = np.clip((x - edge0) / (edge1 - edge0), 0.0, 1.0)
    return t * t * (3.0 - 2.0 * t)


def save_png_bytes(img: Image.Image, path: Path) -> None:
    path.parent.mkdir(parents=True, exist_ok=True)
    buf = io.BytesIO()
    img.save(buf, format="PNG", optimize=True)
    data = buf.getvalue()
    tmp = path.with_name(f".{path.stem}.tmp_{os.getpid()}.png")
    tmp.write_bytes(data)
    for attempt in range(5):
        try:
            os.replace(tmp, path)
            return
        except OSError:
            time.sleep(0.15 * (attempt + 1))
    if tmp.exists():
        os.replace(tmp, path)


def alpha_composite_rgba(dst: np.ndarray, src: np.ndarray) -> np.ndarray:
    sa = src[..., 3:4]
    da = dst[..., 3:4]
    out_a = sa + da * (1.0 - sa)
    num = src[..., :3] * sa + dst[..., :3] * da * (1.0 - sa)
    out_rgb = np.zeros_like(num)
    np.divide(num, out_a, out=out_rgb, where=out_a > 1e-5)
    return np.concatenate([np.clip(out_rgb, 0.0, 1.0), np.clip(out_a, 0.0, 1.0)], axis=2)


def rounded_rect_sdf(xx: np.ndarray, yy: np.ndarray, x0: float, y0: float, x1: float, y1: float, r: float) -> np.ndarray:
    cx = (x0 + x1) * 0.5
    cy = (y0 + y1) * 0.5
    hx = (x1 - x0) * 0.5 - r
    hy = (y1 - y0) * 0.5 - r
    qx = np.abs(xx - cx) - hx
    qy = np.abs(yy - cy) - hy
    out_d = np.sqrt(np.maximum(qx, 0.0) ** 2 + np.maximum(qy, 0.0) ** 2)
    in_d = np.minimum(np.maximum(qx, qy), 0.0)
    return out_d + in_d - r


def extract_vanilla_hole_sdf(vanilla_path: Path) -> np.ndarray:
    """
    Build signed distance relative to vanilla portrait cutout hole at 2392x3376:
    > 0 inside transparent portrait window, < 0 inside opaque card frame / lower box.
    Preserves exact vanilla Attack (V-chevron), Skill (flat), and Power (45-deg chamfer) shapes.
    """
    v_img = Image.open(vanilla_path).convert("RGBA").resize((W, H), Image.Resampling.BILINEAR)
    alpha = np.array(v_img, dtype=np.float32)[..., 3] / 255.0

    yy, xx = np.mgrid[0:H, 0:W]
    in_interior = (xx >= 88 * SS) & (xx <= 1104 * SS) & (yy >= 164 * SS) & (yy <= 1592 * SS)
    hole_mask = ((alpha < 0.5) & in_interior).astype(np.uint8)

    hole_float = cv2.GaussianBlur(hole_mask.astype(np.float32), (0, 0), sigmaX=1.4 * SS)
    hole_bin = (hole_float >= 0.5).astype(np.uint8)

    d_in_hole = cv2.distanceTransform(hole_bin, cv2.DIST_L2, 5).astype(np.float32)
    d_out_hole = cv2.distanceTransform(1 - hole_bin, cv2.DIST_L2, 5).astype(np.float32)
    return d_in_hole - d_out_hole


def sample_design_edge_displacement(design_rgba: np.ndarray) -> tuple[np.ndarray, np.ndarray, np.ndarray, np.ndarray]:
    """
    Measure the actual irregular outer edge curves directly from 卡框原画设定.png along
    top, bottom, left, right spans and smooth cleanly into continuous curves.
    """
    a = design_rgba[..., 3]
    lum = design_rgba[..., :3].mean(axis=2)
    solid = a >= 195

    top_x = np.arange(72, 248)
    top_y = np.full(len(top_x), 39.0, dtype=np.float32)
    for i, x in enumerate(top_x):
        ys = np.where(solid[30:52, x])[0]
        if len(ys):
            y_sol = 30.0 + float(ys[0])
            band_lum = np.where(solid[36:48, x], lum[36:48, x], 255.0)
            y_dk = 36.0 + float(np.argmin(band_lum))
            top_y[i] = max(y_sol, y_dk - 0.5) if band_lum.min() < 232 else y_sol

    bot_x = np.arange(62, 217)
    bot_y = np.full(len(bot_x), 384.0, dtype=np.float32)
    for i, x in enumerate(bot_x):
        ys = np.where(solid[372:392, x])[0]
        if len(ys):
            y_sol = 372.0 + float(ys[-1])
            band_lum = np.where(solid[376:388, x], lum[376:388, x], 255.0)
            y_dk = 376.0 + float(np.argmin(band_lum))
            bot_y[i] = min(y_sol, y_dk + 0.5) if band_lum.min() < 232 else y_sol

    left_y = np.arange(78, 348)
    left_x = np.full(len(left_y), 25.0, dtype=np.float32)
    for i, y in enumerate(left_y):
        xs = np.where(solid[y, 21:35])[0]
        if len(xs):
            x_sol = 21.0 + float(xs[0])
            band_lum = np.where(solid[y, 23:31], lum[y, 23:31], 255.0)
            x_dk = 23.0 + float(np.argmin(band_lum))
            left_x[i] = max(x_sol, x_dk - 0.5) if band_lum.min() < 232 else x_sol

    right_y = np.arange(75, 340)
    right_x = np.full(len(right_y), 287.0, dtype=np.float32)
    for i, y in enumerate(right_y):
        xs = np.where(solid[y, 276:293])[0]
        if len(xs):
            x_sol = 276.0 + float(xs[-1])
            band_lum = np.where(solid[y, 281:290], lum[y, 281:290], 255.0)
            x_dk = 281.0 + float(np.argmin(band_lum))
            right_x[i] = min(x_sol, x_dk + 0.5) if band_lum.min() < 232 else x_sol

    def smooth_profile(coords: np.ndarray, vals: np.ndarray, c0: float, c1: float, nominal: float, sign: float) -> np.ndarray:
        grid = np.linspace(c0, c1, 512, dtype=np.float32)
        raw = np.interp(grid, coords.astype(np.float32), (vals - nominal) * sign)
        sm = cv2.GaussianBlur(raw.reshape(1, -1), (1, 23), sigmaX=0, sigmaY=3.8).ravel()
        return sm.astype(np.float32)

    top_disp = smooth_profile(top_x, top_y, DESIGN_X0, DESIGN_X1, 39.0, +1.0)
    bot_disp = smooth_profile(bot_x, bot_y, DESIGN_X0, DESIGN_X1, 384.0, -1.0)
    left_disp = smooth_profile(left_y, left_x, DESIGN_Y0, DESIGN_Y1, 25.0, +1.0)
    right_disp = smooth_profile(right_y, right_x, DESIGN_Y0, DESIGN_Y1, 287.0, -1.0)
    return top_disp, bot_disp, left_disp, right_disp


def build_irregular_design_sdf(design_rgba: np.ndarray) -> np.ndarray:
    """
    Continuous float32 SDF (> 0 inside frame, < 0 outside) at 2392x3376 matching
    the irregular scalloped border silhouette of 卡框原画设定.png cleanly.
    """
    yy, xx = np.mgrid[0:H, 0:W].astype(np.float32)
    corner_r = 66.0 * SS
    sd = rounded_rect_sdf(xx, yy, FRAME_X0, FRAME_Y0, FRAME_X1, FRAME_Y1, corner_r)

    top_disp, bot_disp, left_disp, right_disp = sample_design_edge_displacement(design_rgba)
    scale_y = (FRAME_Y1 - FRAME_Y0) / (DESIGN_Y1 - DESIGN_Y0) * 0.72
    scale_x = (FRAME_X1 - FRAME_X0) / (DESIGN_X1 - DESIGN_X0) * 0.72

    u = np.clip((xx - FRAME_X0) / (FRAME_X1 - FRAME_X0), 0.0, 1.0)
    v = np.clip((yy - FRAME_Y0) / (FRAME_Y1 - FRAME_Y0), 0.0, 1.0)
    idx_u = np.clip(u * (len(top_disp) - 1), 0, len(top_disp) - 1)
    idx_v = np.clip(v * (len(left_disp) - 1), 0, len(left_disp) - 1)

    u0 = np.floor(idx_u).astype(np.int32)
    u1 = np.minimum(u0 + 1, len(top_disp) - 1)
    uf = idx_u - u0
    v0 = np.floor(idx_v).astype(np.int32)
    v1 = np.minimum(v0 + 1, len(left_disp) - 1)
    vf = idx_v - v0

    dt = (top_disp[u0] * (1.0 - uf) + top_disp[u1] * uf) * scale_y
    db = (bot_disp[u0] * (1.0 - uf) + bot_disp[u1] * uf) * scale_y
    dl = (left_disp[v0] * (1.0 - vf) + left_disp[v1] * vf) * scale_x
    dr = (right_disp[v0] * (1.0 - vf) + right_disp[v1] * vf) * scale_x

    w_top = np.exp(-((yy - FRAME_Y0) / (65.0 * SS)) ** 2) * smoothstep(0.05, 0.14, u) * smoothstep(0.95, 0.86, u)
    w_bot = np.exp(-((yy - FRAME_Y1) / (65.0 * SS)) ** 2) * smoothstep(0.05, 0.14, u) * smoothstep(0.95, 0.86, u)
    w_left = np.exp(-((xx - FRAME_X0) / (65.0 * SS)) ** 2) * smoothstep(0.04, 0.11, v) * smoothstep(0.96, 0.89, v)
    w_right = np.exp(-((xx - FRAME_X1) / (65.0 * SS)) ** 2) * smoothstep(0.04, 0.11, v) * smoothstep(0.96, 0.89, v)

    sd_irreg = sd + (dt * w_top + db * w_bot + dl * w_left + dr * w_right)

    gy, gx = np.gradient(sd_irreg)
    gnorm = np.clip(np.sqrt(gx * gx + gy * gy), 0.72, 1.38)
    return (-sd_irreg / gnorm).astype(np.float32)


def paint_base_frame(kind: str, vanilla_path: Path, design_rgba: np.ndarray) -> np.ndarray:
    """Paint crisp, razor-sharp pearl-white & cool silver-grey monochrome frame matching 卡框原画设定.png."""
    yy, xx = np.mgrid[0:H, 0:W].astype(np.float32)
    nx = xx / float(W - 1)
    ny = yy / float(H - 1)

    sdf_outer = build_irregular_design_sdf(design_rgba)
    sdf_hole = extract_vanilla_hole_sdf(vanilla_path)

    panel_sd = rounded_rect_sdf(xx, yy, 96.0 * SS, 122.0 * SS, 1096.0 * SS, 1584.0 * SS, 14.0 * SS)
    in_panel_factor = smoothstep(1.5 * SS, -1.5 * SS, panel_sd)

    # Crisp luminous pearl whites with sharp, clear cool slate-grey contours
    rim_bright = np.array([0.978, 0.978, 0.980])
    rim_mid = np.array([0.956, 0.956, 0.959])
    rim_shade = np.array([0.895, 0.897, 0.908])
    outline_col = np.array([0.460, 0.464, 0.488])     # crisp slate-grey contour (#75767C)
    inner_line_col = np.array([0.740, 0.742, 0.762])  # crisp subtle inner rim stroke (#BDBEC2)

    panel_top = np.array([0.982, 0.982, 0.985])
    panel_bot = np.array([0.930, 0.932, 0.942])
    divider_face = np.array([0.968, 0.968, 0.972])
    divider_line = np.array([0.500, 0.504, 0.530])    # crisp portrait cutout edge (#808087)

    d_rim = np.clip(sdf_outer / (62.0 * SS), 0.0, 1.0)
    pillow = np.maximum(0.0, np.sin(d_rim * math.pi)) ** 0.72
    light_dir = 0.5 + 0.5 * ((1.0 - nx) * 0.5 + (1.0 - ny) * 0.5)

    rim_rgb = (
        rim_shade * (1.0 - pillow[..., None]) * 0.36
        + rim_mid * (0.64 + 0.36 * pillow[..., None])
        + (rim_bright - rim_mid) * (light_dir[..., None] * pillow[..., None] * 0.60)
    )

    # Tight, sharp outer contour stroke
    outer_line = 1.0 - smoothstep(1.0 * SS, 3.1 * SS, sdf_outer)
    rim_rgb = rim_rgb * (1.0 - outer_line[..., None] * 0.95) + outline_col * (outer_line[..., None] * 0.95)

    inner_border_line = np.exp(-(panel_sd / (1.35 * SS)) ** 2)
    rim_rgb = rim_rgb * (1.0 - inner_border_line[..., None] * 0.85) + inner_line_col * (inner_border_line[..., None] * 0.85)

    panel_t = np.clip((ny - 0.45) / 0.52, 0.0, 1.0)[..., None]
    panel_rgb = panel_top * (1.0 - panel_t) + panel_bot * panel_t
    rx = (nx - 0.5) * 1.9
    ry = (ny - 0.73) * 2.3
    glow = np.clip(1.03 - 0.05 * (rx ** 2 + ry ** 2), 0.95, 1.03)[..., None]
    panel_rgb = np.clip(panel_rgb * glow, 0.0, 1.0)

    body_rgb = rim_rgb * (1.0 - in_panel_factor[..., None]) + panel_rgb * in_panel_factor[..., None]
    body_rgb = body_rgb * (1.0 - inner_border_line[..., None] * 0.82) + inner_line_col * (inner_border_line[..., None] * 0.82)

    # Sharp crisp portrait hole lip & divider stroke
    hole_lip = np.exp(-((-sdf_hole - 4.8 * SS) / (3.4 * SS)) ** 2) * (sdf_hole <= 0.0)
    hole_edge_ink = np.exp(-((-sdf_hole - 1.0 * SS) / (1.05 * SS)) ** 2) * (sdf_hole <= 0.0)
    hole_inner_hairline = np.exp(-((-sdf_hole - 9.0 * SS) / (1.25 * SS)) ** 2) * (sdf_hole <= 0.0)

    body_rgb = body_rgb * (1.0 - hole_lip[..., None] * 0.75) + divider_face * (hole_lip[..., None] * 0.75)
    body_rgb = body_rgb * (1.0 - hole_inner_hairline[..., None] * 0.55) + inner_line_col * (hole_inner_hairline[..., None] * 0.55)
    body_rgb = body_rgb * (1.0 - hole_edge_ink[..., None] * 0.94) + divider_line * (hole_edge_ink[..., None] * 0.94)

    alpha_outer = smoothstep(-1.0 * SS, 1.0 * SS, sdf_outer)
    alpha_hole_keep = 1.0 - smoothstep(-1.0 * SS, 1.0 * SS, sdf_hole)
    alpha = np.clip(alpha_outer * alpha_hole_keep, 0.0, 1.0)

    return np.concatenate([np.clip(body_rgb, 0.0, 1.0), alpha[..., None]], axis=2).astype(np.float32)


def extract_sharp_ornament(
    design_rgba: np.ndarray,
    crop_box: tuple[int, int, int, int],
    keep_polys_design: list[list[tuple[float, float]]],
    erase_polys_design: list[list[tuple[float, float]]] | None,
    scale_factor: float,
    anchor_design: tuple[float, float],
    anchor_target_1x: tuple[float, float],
    unsharp_amt: float = 1.35,
    ink_gain: float = 1.75,
    ink_thresh: float = 0.895,
    alpha_cut: float = 0.55,
    trim_white_halo: bool = True,
    erase_center_ellipse: tuple[float, float, float, float] | None = None,
) -> tuple[np.ndarray, tuple[int, int]]:
    """
    Extract exact hand-drawn lilies, petals, and stars from 卡框原画设定.png at 8x resolution
    with light edge-preserving denoising + multi-scale botanical ink sharpening so lines & edges
    are crystal-clear and sharp. Optionally clears center stamens/patterns cleanly.
    """
    x0, y0, x1, y1 = crop_box
    cw, ch = x1 - x0, y1 - y0
    crop = design_rgba[y0:y1, x0:x1].astype(np.float32) / 255.0

    S = 6
    tw_b, th_b = cw * S, ch * S
    a = crop[..., 3]
    rgb_w = crop[..., :3] * a[..., None] + (1.0 - a[..., None]) * 1.0
    lum = rgb_w.mean(axis=2)

    lum_up = cv2.resize(lum, (tw_b, th_b), interpolation=cv2.INTER_LANCZOS4)
    a_up = cv2.resize(a, (tw_b, th_b), interpolation=cv2.INTER_CUBIC)

    # Gentle 2-pass bilateral removes 323x432 pixel stair steps while keeping fine curls sharp
    lum_sm = cv2.bilateralFilter(lum_up, d=7, sigmaColor=0.06, sigmaSpace=1.6)
    lum_sm = cv2.bilateralFilter(lum_sm, d=7, sigmaColor=0.05, sigmaSpace=1.4)

    mask_poly = Image.new("L", (tw_b, th_b), 0)
    md = ImageDraw.Draw(mask_poly)
    for poly in keep_polys_design:
        md.polygon([((px - x0) * S, (py - y0) * S) for px, py in poly], fill=255)
    if erase_polys_design:
        for poly in erase_polys_design:
            md.polygon([((px - x0) * S, (py - y0) * S) for px, py in poly], fill=0)
    keep_m = np.array(mask_poly) > 127

    a_thresh = cv2.GaussianBlur(a_up, (0, 0), sigmaX=1.3)
    bin_raw = (a_thresh >= alpha_cut) & keep_m
    if trim_white_halo:
        d_raw = cv2.distanceTransform(bin_raw.astype(np.uint8), cv2.DIST_L2, 5).astype(np.float32)
        trim = (d_raw < 2.6) & (lum_sm > 0.90)
        bin_raw = bin_raw & (~trim)

    contours, _ = cv2.findContours(bin_raw.astype(np.uint8), cv2.RETR_EXTERNAL, cv2.CHAIN_APPROX_NONE)
    clean_mask = np.zeros((th_b, tw_b), dtype=np.uint8)
    for cnt in contours:
        if cv2.contourArea(cnt) < 120.0:
            continue
        pts = cnt[:, 0, :].astype(np.float32)
        k = 7
        pad = k * 2
        if len(pts) <= k:
            continue
        pts_p = np.vstack([pts[-pad:], pts, pts[:pad]])
        pts_px = cv2.GaussianBlur(pts_p[:, 0:1], (1, k), sigmaX=0, sigmaY=1.7)[:, 0]
        pts_py = cv2.GaussianBlur(pts_p[:, 1:2], (1, k), sigmaX=0, sigmaY=1.7)[:, 0]
        pts_s = np.stack([pts_px[pad:-pad], pts_py[pad:-pad]], axis=1)
        cv2.drawContours(clean_mask, [np.round(pts_s).astype(np.int32).reshape(-1, 1, 2)], -1, 255, -1, cv2.LINE_AA)

    alpha_b = cv2.GaussianBlur(clean_mask.astype(np.float32) / 255.0, (0, 0), sigmaX=0.50)

    # Two-scale unsharp + ink-clarity enhancement
    b1 = cv2.GaussianBlur(lum_sm, (0, 0), sigmaX=1.25)
    b2 = cv2.GaussianBlur(lum_sm, (0, 0), sigmaX=2.50)
    lum_sharp = lum_sm + unsharp_amt * (lum_sm - b1) + 0.45 * (b1 - b2)
    lum_sharp = np.clip(lum_sharp, 0.16, 1.0)
    lum_sharp = np.where(
        lum_sharp < ink_thresh,
        np.clip(ink_thresh - (ink_thresh - lum_sharp) * ink_gain, 0.24, ink_thresh),
        np.clip(lum_sharp * 0.985 + 0.015, 0.0, 0.992),
    )

    # Optionally erase center stamens & interior dark lines for clean upper-left Energy Cost readability
    if erase_center_ellipse is not None:
        ecx, ecy, erx, ery = erase_center_ellipse
        yy_c, xx_c = np.mgrid[0:th_b, 0:tw_b].astype(np.float32)
        dist_e = np.sqrt(
            ((xx_c - (ecx - x0) * S) / (erx * S)) ** 2
            + ((yy_c - (ecy - y0) * S) / (ery * S)) ** 2
        )
        clean_blend = np.clip((1.08 - dist_e) / (1.08 - 0.72), 0.0, 1.0)
        clean_blend = clean_blend * clean_blend * (3.0 - 2.0 * clean_blend)
        lum_sharp = lum_sharp * (1.0 - clean_blend) + 0.978 * clean_blend

    target_w = max(8, int(round(cw * scale_factor * SS)))
    target_h = max(8, int(round(ch * scale_factor * SS)))
    lum_t = cv2.resize(lum_sharp, (target_w, target_h), interpolation=cv2.INTER_AREA)
    alpha_t = cv2.resize(alpha_b, (target_w, target_h), interpolation=cv2.INTER_AREA)
    rgb_t = np.repeat(lum_t[..., None], 3, axis=2)
    patch = np.concatenate([np.clip(rgb_t, 0.0, 1.0), np.clip(alpha_t[..., None], 0.0, 1.0)], axis=2).astype(np.float32)

    ax_rel = (anchor_design[0] - x0) * scale_factor * SS
    ay_rel = (anchor_design[1] - y0) * scale_factor * SS
    dest_x = int(round(anchor_target_1x[0] * SS - ax_rel))
    dest_y = int(round(anchor_target_1x[1] * SS - ay_rel))
    return patch, (dest_x, dest_y)


def paste_layer(canvas: np.ndarray, patch: np.ndarray, pos: tuple[int, int]) -> np.ndarray:
    px, py = pos
    ph, pw, _ = patch.shape
    dx0 = max(0, px)
    dy0 = max(0, py)
    dx1 = min(W, px + pw)
    dy1 = min(H, py + ph)
    if dx1 <= dx0 or dy1 <= dy0:
        return canvas
    sx0 = dx0 - px
    sy0 = dy0 - py
    sx1 = sx0 + (dx1 - dx0)
    sy1 = sy0 + (dy1 - dy0)
    out = canvas.copy()
    out[dy0:dy1, dx0:dx1] = alpha_composite_rgba(out[dy0:dy1, dx0:dx1], patch[sy0:sy1, sx0:sx1])
    return out


def add_lily_story_text(canvas: np.ndarray) -> np.ndarray:
    """
    Draw crisp "Lily story" lettering using Comic Sans MS cleanly positioned at the
    upper-right inner rim location matching 卡框原画设定.png.
    """
    text_layer = Image.new("RGBA", (W, H), (0, 0, 0, 0))
    draw = ImageDraw.Draw(text_layer)

    font_px = int(round(45.0 * SS))
    font = None
    for fpath, fidx in (
        (r"C:\Windows\Fonts\comic.ttf", 0),
        (r"C:\Windows\Fonts\GOTHIC.TTF", 0),
        (r"C:\Windows\Fonts\msyh.ttc", 0),
    ):
        if Path(fpath).exists():
            font = ImageFont.truetype(fpath, size=font_px, index=fidx)
            break
    if font is None:
        font = ImageFont.load_default()

    # Right-align shifted slightly rightward into the upper-right corner curve (x ~ 1104*SS)
    bbox = draw.textbbox((0, 0), "Lily story", font=font)
    text_w = bbox[2] - bbox[0]
    tx = 1104.0 * SS - text_w - bbox[0]
    ty = 70.0 * SS

    draw.text((tx, ty), "Lily story", fill=(94, 94, 100, 242), font=font)

    text_arr = np.array(text_layer, dtype=np.float32) / 255.0
    return alpha_composite_rgba(canvas, text_arr)


def add_design_ornaments(canvas: np.ndarray, design_rgba: np.ndarray) -> np.ndarray:
    """
    Place bottom-left stars, top-right stars, bottom-right sharp twin lilies + petals,
    and "Lily story" upper-right lettering. Upper-left corner stays clean for the Energy icon.
    """
    S_ORN = 3.15

    # 1. Bottom-left 3 sharp rounded stars
    bl_s1 = [(10, 369), (20, 362), (24, 352), (32, 358), (43, 358), (39, 369), (44, 378), (32, 379), (26, 388), (19, 378)]
    bl_s2 = [(2, 387), (32, 387), (32, 418), (2, 418)]
    bl_s3 = [(34, 386), (62, 386), (62, 416), (34, 416)]
    bl_patch, bl_pos = extract_sharp_ornament(
        design_rgba,
        crop_box=(0, 348, 64, 420),
        keep_polys_design=[bl_s1, bl_s2, bl_s3],
        erase_polys_design=None,
        scale_factor=2.95,
        anchor_design=(27.0, 372.0),
        anchor_target_1x=(80.0, 1554.0),
        unsharp_amt=0.85,
        ink_gain=1.55,
        ink_thresh=0.895,
        alpha_cut=0.50,
    )
    canvas = paste_layer(canvas, bl_patch, bl_pos)

    # 2. Top-right 2 rounded stars
    tr_r_src, _ = extract_sharp_ornament(
        design_rgba,
        crop_box=(34, 386, 62, 416),
        keep_polys_design=[bl_s3],
        erase_polys_design=None,
        scale_factor=2.75,
        anchor_design=(47.0, 400.0),
        anchor_target_1x=(1140.0, 154.0),
        unsharp_amt=0.75,
        ink_gain=1.55,
        ink_thresh=0.90,
        alpha_cut=0.46,
    )
    tr_r_pil = Image.fromarray(np.uint8(np.round(tr_r_src * 255)), "RGBA").rotate(8.0, resample=Image.Resampling.BICUBIC, expand=True)
    tr_r_arr = np.array(tr_r_pil, dtype=np.float32) / 255.0
    canvas = paste_layer(canvas, tr_r_arr, (int(round(1140 * SS - tr_r_arr.shape[1] * 0.5)), int(round(154 * SS - tr_r_arr.shape[0] * 0.5))))

    tr_top_src, _ = extract_sharp_ornament(
        design_rgba,
        crop_box=(34, 386, 62, 416),
        keep_polys_design=[bl_s3],
        erase_polys_design=None,
        scale_factor=2.60,
        anchor_design=(47.0, 400.0),
        anchor_target_1x=(1062.0, 54.0),
        unsharp_amt=0.75,
        ink_gain=1.55,
        ink_thresh=0.90,
        alpha_cut=0.46,
    )
    tr_top_pil = Image.fromarray(np.uint8(np.round(tr_top_src * 255)), "RGBA").rotate(-12.0, resample=Image.Resampling.BICUBIC, expand=True)
    tr_top_arr = np.array(tr_top_pil, dtype=np.float32) / 255.0
    canvas = paste_layer(canvas, tr_top_arr, (int(round(1062 * SS - tr_top_arr.shape[1] * 0.5)), int(round(54 * SS - tr_top_arr.shape[0] * 0.5))))

    # 3. Bottom-right twin sharp lilies + 3 floating petals
    br_lilies = [
        (216, 386), (232, 370), (247, 372), (249, 360), (261, 358), (268, 354), (271, 342),
        (286, 342), (294, 352), (308, 355), (320, 360), (320, 395), (308, 412), (288, 415),
        (271, 400), (258, 406), (251, 424), (240, 424), (225, 412), (216, 398),
    ]
    br_p1 = [(297, 338), (315, 338), (313, 357), (297, 357)]
    br_p2 = [(206, 396), (225, 394), (226, 410), (206, 410)]
    br_p3 = [(268, 405), (283, 405), (283, 419), (268, 419)]
    br_patch, br_pos = extract_sharp_ornament(
        design_rgba,
        crop_box=(204, 336, 321, 425),
        keep_polys_design=[br_lilies, br_p1, br_p2, br_p3],
        erase_polys_design=None,
        scale_factor=S_ORN,
        anchor_design=(280.0, 376.0),
        anchor_target_1x=(1072.0, 1538.0),
        unsharp_amt=1.40,
        ink_gain=1.80,
        ink_thresh=0.895,
    )
    canvas = paste_layer(canvas, br_patch, br_pos)

    # 4. Exact-style "Lily story" upper-right lettering
    canvas = add_lily_story_text(canvas)
    return canvas


def main() -> None:
    parser = argparse.ArgumentParser()
    parser.add_argument("--deploy-assets", action="store_true", help="Also copy frames to myModresources/lily/lily/images/ui/cards")
    args = parser.parse_args()

    here = Path(__file__).resolve().parent
    mod_dir = here.parents[1]
    root_dir = mod_dir.parents[1]
    vanilla_dir = root_dir / "GameBeta/images/packed/common_ui/card"
    art_out = root_dir / "artResources/Lily"
    mod_out = mod_dir / "lily/images/ui/cards"

    design_rgba = np.array(Image.open(art_out / "卡框原画设定.png").convert("RGBA"))

    for kind in ("attack", "skill", "power"):
        vanilla_path = vanilla_dir / f"card_frame_{kind}_s.png"
        canvas = paint_base_frame(kind, vanilla_path, design_rgba)
        canvas = add_design_ornaments(canvas, design_rgba)
        rgba_ss = np.uint8(np.round(np.clip(canvas, 0.0, 1.0) * 255.0))
        hi_res = Image.fromarray(rgba_ss, mode="RGBA").resize((OUT_W, OUT_H), Image.Resampling.LANCZOS)

        out_name = f"lily_card_frame_{kind}.png"
        save_png_bytes(hi_res, art_out / out_name)
        if args.deploy_assets:
            save_png_bytes(hi_res, mod_out / out_name)
            print(f"Generated {out_name} ({OUT_W}x{OUT_H}) -> {art_out / out_name} & {mod_out / out_name}")
        else:
            print(f"Generated {out_name} ({OUT_W}x{OUT_H}) -> {art_out / out_name}")


if __name__ == "__main__":
    main()
