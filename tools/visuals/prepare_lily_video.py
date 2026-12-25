"""Prepare transparent .lbv combat videos, character-select background/icon, and small avatar assets for Lily."""
from __future__ import annotations

import argparse
from concurrent.futures import ThreadPoolExecutor
from dataclasses import dataclass
import io
from pathlib import Path
import shutil
import struct
import subprocess
import tempfile
import cv2
import numpy as np
from PIL import Image

MAGIC_LBV2 = b"LBV2"
REFERENCE_HEIGHT = 720


@dataclass(frozen=True)
class BattleClipSpec:
    name: str
    source_name: str
    output_name: str
    anchor_x: float
    anchor_y: float
    body_source_height: float
    loop_blend_seconds: float
    include_audio: bool
    is_death: bool = False
    preview_png: str | None = None


BATTLE_CLIPS: tuple[BattleClipSpec, ...] = (
    BattleClipSpec(
        name="idle",
        source_name="Lily_Idle_Video.mp4",
        output_name="lily_idle.lbv",
        anchor_x=400.0,
        anchor_y=1232.0,
        body_source_height=1172.0,
        loop_blend_seconds=0.45,
        include_audio=False,
        preview_png="lily/images/creature_visuals/lily_idle_frame0.png",
    ),
    BattleClipSpec(
        name="attack",
        source_name="Lily_Attack_Video.mkv",
        output_name="lily_attack.lbv",
        anchor_x=392.0,
        anchor_y=1232.0,
        body_source_height=1065.0,
        loop_blend_seconds=0.0,
        include_audio=True,
    ),
    BattleClipSpec(
        name="skill_and_power",
        source_name="Lily_Skilland Power_Video.mkv",
        output_name="lily_skill_and_power.lbv",
        anchor_x=400.0,
        anchor_y=1232.0,
        body_source_height=1172.0,
        loop_blend_seconds=0.0,
        include_audio=True,
    ),
    BattleClipSpec(
        name="rpg",
        source_name="Lily_RPG_Video.mkv",
        output_name="lily_rpg.lbv",
        anchor_x=400.0,
        anchor_y=1232.0,
        body_source_height=1172.0,
        loop_blend_seconds=0.0,
        include_audio=True,
    ),
    BattleClipSpec(
        name="death",
        source_name="Lily_Death_Video.mkv",
        output_name="lily_death.lbv",
        anchor_x=400.0,
        anchor_y=1232.0,
        body_source_height=1172.0,
        loop_blend_seconds=0.0,
        include_audio=True,
        is_death=True,
    ),
)


def estimate_clip_bg(frames: list[np.ndarray]) -> np.ndarray:
    indices = np.linspace(0, len(frames) - 1, min(8, len(frames)), dtype=int)
    samples = []
    for idx in indices:
        rgb = cv2.cvtColor(frames[int(idx)], cv2.COLOR_BGR2RGB).astype(np.float32)
        samples.append(rgb[:20, :20].reshape(-1, 3))
        samples.append(rgb[-20:, :20].reshape(-1, 3))
        samples.append(rgb[-20:, -20:].reshape(-1, 3))
    return np.median(np.concatenate(samples, axis=0), axis=0)


def compute_color_alpha(f: np.ndarray, bg: np.ndarray) -> np.ndarray:
    pos = np.maximum(0.0, f - bg) / np.maximum(255.0 - bg, 1.0)
    neg = np.maximum(0.0, bg - f) / np.maximum(bg, 1.0)
    return np.clip(np.maximum(pos.max(axis=2), neg.max(axis=2)), 0.0, 1.0)


def fill_holes_outside_bg(mask_bool: np.ndarray, bg_region: np.ndarray, max_area: int = 40000) -> np.ndarray:
    inv = (~mask_bool).astype(np.uint8)
    n, labels, stats, _ = cv2.connectedComponentsWithStats(inv, connectivity=8)
    out_m = mask_bool.copy()
    border_labels = (
        set(np.unique(labels[0, :]))
        | set(np.unique(labels[-1, :]))
        | set(np.unique(labels[:, 0]))
        | set(np.unique(labels[:, -1]))
    )
    for lbl in range(1, n):
        if lbl in border_labels or stats[lbl, cv2.CC_STAT_AREA] > max_area:
            continue
        comp = labels == lbl
        if np.mean(bg_region[comp]) < 0.4:
            out_m[comp] = True
    return out_m


def key_frame(bgr: np.ndarray, bg: np.ndarray, is_death: bool = False) -> np.ndarray:
    """Remove solid background while preserving ground shadow, crisp body, and soft VFX glow/smoke."""
    rgb = cv2.cvtColor(bgr, cv2.COLOR_BGR2RGB)
    h, w, _ = rgb.shape
    f = rgb.astype(np.float32)

    diff = f - bg
    dist = np.linalg.norm(diff, axis=2)

    bg_norm = float(np.linalg.norm(bg))
    bg_unit = bg / bg_norm
    proj = np.sum(f * bg_unit, axis=2)
    perp = np.linalg.norm(f - proj[..., None] * bg_unit, axis=2)
    k = proj / bg_norm

    bg_passable = (dist <= 11.5) & (perp <= 5.5)
    pure_bg = dist <= 5.0
    num_l, labels, stats, _ = cv2.connectedComponentsWithStats(pure_bg.astype(np.uint8), connectivity=8)
    seeds = np.zeros((h, w), dtype=bool)
    for lbl in range(1, num_l):
        if stats[lbl, cv2.CC_STAT_AREA] >= 10:
            seeds |= labels == lbl
    seeds[0, :] |= bg_passable[0, :]
    seeds[-1, :] |= bg_passable[-1, :]
    seeds[:, 0] |= bg_passable[:, 0]
    seeds[:, -1] |= bg_passable[:, -1]

    _, p_labels = cv2.connectedComponents(bg_passable.astype(np.uint8), connectivity=8)
    hit_labels = np.unique(p_labels[seeds])
    hit_labels = hit_labels[hit_labels != 0]
    bg_region = np.isin(p_labels, hit_labels)

    yy, xx = np.mgrid[0:h, 0:w]
    in_shadow_band = (yy >= 1140) & (yy <= 1265) & (xx >= 90) & (xx <= 690)
    shadow_like = in_shadow_band & (~bg_region) & (perp < 4.5) & (k >= 0.52) & (k <= 0.995)

    a_col = compute_color_alpha(f, bg)
    noise_gate = np.clip((dist - 4.0) / 6.0, 0.0, 1.0)
    a_soft = a_col * noise_gate

    gray = cv2.cvtColor(bgr, cv2.COLOR_BGR2GRAY).astype(np.float32)
    gx = cv2.Sobel(gray, cv2.CV_32F, 1, 0, ksize=3)
    gy = cv2.Sobel(gray, cv2.CV_32F, 0, 1, ksize=3)
    grad = np.hypot(gx, gy)
    min_chan_diff = np.min(diff, axis=2)

    if is_death:
        dark_solid = (k < 0.85) & (~shadow_like) & (dist > 12.0) & (grad > 20.0)
        bright_solid = a_col >= 0.50
        edge_solid = (grad > 45.0) & (a_col >= 0.25) & (~shadow_like)
        k_close = np.ones((3, 3), np.uint8)
        min_cc = 6
    else:
        dark_solid = ((k < 0.95) | (min_chan_diff < -3.5)) & (~shadow_like) & (~bg_region) & (dist > 8.5)
        bright_solid = (a_col >= 0.40) & (~bg_region)
        edge_solid = (grad > 36.0) & (a_col >= 0.20) & (~shadow_like) & (~bg_region)
        k_close = np.ones((5, 5), np.uint8)
        min_cc = 12

    solid_seed = dark_solid | bright_solid | edge_solid
    solid_closed = cv2.morphologyEx(solid_seed.astype(np.uint8), cv2.MORPH_CLOSE, k_close) > 0
    solid_filled = fill_holes_outside_bg(solid_closed, bg_region, max_area=40000) & (~bg_region) & (~shadow_like)

    num_b, b_labels, b_stats, _ = cv2.connectedComponentsWithStats(solid_filled.astype(np.uint8), connectivity=8)
    solid_mask = np.zeros((h, w), dtype=bool)
    for lbl in range(1, num_b):
        if b_stats[lbl, cv2.CC_STAT_AREA] >= min_cc:
            solid_mask |= b_labels == lbl

    k3 = np.ones((3, 3), np.uint8)
    solid_eroded = cv2.erode(solid_mask.astype(np.uint8), k3, iterations=1) > 0
    alpha = np.where(solid_eroded, 1.0, a_soft).astype(np.float32)

    rim = solid_mask & (~solid_eroded)
    alpha[rim] = np.maximum(alpha[rim], np.clip((dist[rim] - 4.0) / 8.0, 0.0, 1.0))

    shadow_raw = shadow_like & (~solid_mask)
    num_s, s_labels, s_stats, _ = cv2.connectedComponentsWithStats(shadow_raw.astype(np.uint8), connectivity=8)
    shadow_mask = np.zeros((h, w), dtype=bool)
    for lbl in range(1, num_s):
        if s_stats[lbl, cv2.CC_STAT_AREA] >= 40:
            shadow_mask |= s_labels == lbl

    shadow_dil = cv2.dilate(shadow_mask.astype(np.uint8), k3, iterations=1) > 0
    shadow_outer = shadow_dil & (~shadow_mask) & (~solid_mask) & in_shadow_band

    out_rgb = f.copy()
    decontam = (alpha > 0.015) & (alpha < 0.995) & (~shadow_mask) & (~shadow_outer)
    out_rgb[decontam] = np.clip((f[decontam] - (1.0 - alpha[decontam, None]) * bg) / alpha[decontam, None], 0, 255)

    s_alpha = np.clip(1.0 - k, 0.0, 0.65)
    out_rgb[shadow_mask] = 0.0
    alpha[shadow_mask] = s_alpha[shadow_mask]

    s_outer_alpha = np.clip(1.0 - k, 0.0, 0.45) * np.clip((dist - 3.5) / 6.0, 0.0, 1.0)
    out_rgb[shadow_outer] = 0.0
    alpha[shadow_outer] = np.maximum(alpha[shadow_outer], s_outer_alpha[shadow_outer])

    alpha[bg_region & (~shadow_outer)] = 0.0
    alpha[(alpha < 0.02) & (~shadow_mask) & (~shadow_outer)] = 0.0

    premul = np.empty((h, w, 4), dtype=np.float32)
    premul[:, :, :3] = out_rgb * alpha[..., None]
    premul[:, :, 3] = alpha * 255.0
    return premul


def warp_and_crop(premul: np.ndarray, scale: float, anchor_x: float, anchor_y: float) -> tuple[int, int, np.ndarray]:
    alpha = premul[:, :, 3]
    bounds = cv2.boundingRect(np.uint8(alpha >= 3.0))
    x, y, w, h = bounds
    if not w or not h:
        return 0, 0, np.zeros((64, 64, 4), dtype=np.float32)

    x0 = int(np.floor((x - anchor_x) * scale)) - 2
    y0 = int(np.floor((y - anchor_y) * scale)) - 2
    x1 = int(np.ceil((x + w - anchor_x) * scale)) + 2
    y1 = int(np.ceil((y + h - anchor_y) * scale)) + 2
    width = ((x1 - x0 + 15) // 16) * 16
    height = ((y1 - y0 + 15) // 16) * 16

    left = max(0, x - 3)
    top = max(0, y - 3)
    right = min(premul.shape[1], x + w + 3)
    bottom = min(premul.shape[0], y + h + 3)
    sub = premul[top:bottom, left:right]

    matrix = np.array([
        [scale, 0.0, (left - anchor_x) * scale - x0],
        [0.0, scale, (top - anchor_y) * scale - y0],
    ], dtype=np.float32)
    warped = cv2.warpAffine(sub, matrix, (width, height), flags=cv2.INTER_AREA)
    return x0, y0, warped


def mix_frames(first: tuple[int, int, np.ndarray], second: tuple[int, int, np.ndarray], weight: float) -> tuple[int, int, np.ndarray]:
    x = min(first[0], second[0])
    y = min(first[1], second[1])
    right = max(a + img.shape[1] for a, _, img in (first, second))
    bottom = max(b + img.shape[0] for _, b, img in (first, second))
    width = ((right - x + 15) // 16) * 16
    height = ((bottom - y + 15) // 16) * 16
    result = np.zeros((height, width, 4), dtype=np.float32)
    for (ax, ay, img), opacity in ((first, 1.0 - weight), (second, weight)):
        result[ay - y : ay - y + img.shape[0], ax - x : ax - x + img.shape[1]] += opacity * img
    return x, y, result


def unpremultiply_u8(premul: np.ndarray) -> np.ndarray:
    rgba = premul.copy()
    alpha = rgba[:, :, 3:4] / 255.0
    np.divide(rgba[:, :, :3], alpha, out=rgba[:, :, :3], where=alpha > 0.01)
    rgba[:, :, :3][alpha[:, :, 0] <= 0.01] = 0.0
    return np.uint8(np.round(np.clip(rgba, 0, 255)))


def encode_webp(frame: tuple[int, int, np.ndarray]) -> tuple[int, int, bytes]:
    x, y, premul = frame
    rgba = unpremultiply_u8(premul)
    stream = io.BytesIO()
    Image.fromarray(rgba, mode="RGBA").save(stream, format="WEBP", quality=92, method=4)
    return x, y, stream.getvalue()


def encode_audio_ogg(src_path: Path, duration: float, is_loop: bool) -> bytes:
    fade = 0.08 if is_loop else 0.012
    filters = [
        "aresample=48000:first_pts=0",
        "apad",
        f"atrim=duration={duration:.9f}",
        f"afade=d={fade}",
        f"afade=t=out:st={max(0.0, duration - fade):.9f}:d={fade}",
    ]
    return subprocess.check_output(
        [
            "ffmpeg",
            "-v",
            "error",
            "-i",
            str(src_path),
            "-map",
            "0:a:0",
            "-vn",
            "-af",
            ",".join(filters),
            "-c:a",
            "libvorbis",
            "-q:a",
            "5",
            "-f",
            "ogg",
            "-",
        ]
    )


def build_battle_clip(spec: BattleClipSpec, art_dir: Path, mod_dir: Path) -> None:
    src = art_dir / spec.source_name
    out_lbv = mod_dir / "lily/videos" / spec.output_name
    cap = cv2.VideoCapture(str(src))
    if not cap.isOpened():
        raise RuntimeError(f"Could not open video: {src}")

    fps = cap.get(cv2.CAP_PROP_FPS) or 24.0
    raw_frames: list[np.ndarray] = []
    while True:
        ret, bgr = cap.read()
        if not ret:
            break
        raw_frames.append(bgr)
    cap.release()

    count = len(raw_frames)
    if count == 0:
        raise RuntimeError(f"Video had 0 frames: {src}")

    bg = estimate_clip_bg(raw_frames)
    scale = REFERENCE_HEIGHT / spec.body_source_height
    duration = count / fps

    def process_one(bgr: np.ndarray) -> tuple[int, int, np.ndarray]:
        return warp_and_crop(key_frame(bgr, bg, is_death=spec.is_death), scale, spec.anchor_x, spec.anchor_y)

    with ThreadPoolExecutor() as pool:
        warped_frames = list(pool.map(process_one, raw_frames))

    first = warped_frames[0]
    blended_frames: list[tuple[int, int, np.ndarray]] = []
    for idx, frame in enumerate(warped_frames):
        t = idx / fps
        if spec.loop_blend_seconds > 0 and t > duration - spec.loop_blend_seconds:
            w = (t - (duration - spec.loop_blend_seconds)) / spec.loop_blend_seconds
            w = w * w * (3.0 - 2.0 * w)
            blended_frames.append(mix_frames(frame, first, w))
        else:
            blended_frames.append(frame)

    with ThreadPoolExecutor() as pool:
        encoded = list(pool.map(encode_webp, blended_frames))

    audio_bytes = encode_audio_ogg(src, duration, spec.loop_blend_seconds > 0) if spec.include_audio else b""

    out_lbv.parent.mkdir(parents=True, exist_ok=True)
    tmp = out_lbv.with_suffix(".tmp")
    duration_us = round(duration * 1_000_000)
    header_size = 24 + 24 * count
    with tmp.open("wb") as stream:
        stream.write(struct.pack("<4sIIIII", MAGIC_LBV2, count, duration_us, REFERENCE_HEIGHT, len(audio_bytes), 0))
        stream.write(bytes(24 * count))
        table = []
        for idx, (fx, fy, payload) in enumerate(encoded):
            offset = stream.tell()
            stream.write(payload)
            time_us = round((idx / fps) * 1_000_000)
            table.append((time_us, fx, fy, len(payload), offset))
        if audio_bytes:
            stream.write(audio_bytes)
        stream.seek(24)
        for row in table:
            stream.write(struct.pack("<IiiIQ", *row))
        assert stream.tell() == header_size
    tmp.replace(out_lbv)

    if spec.preview_png:
        preview_path = mod_dir / spec.preview_png
        preview_path.parent.mkdir(parents=True, exist_ok=True)
        rgba0 = unpremultiply_u8(first[2])
        Image.fromarray(rgba0, mode="RGBA").save(preview_path, format="PNG")

    size_mb = out_lbv.stat().st_size / (1024 * 1024)
    print(f"[battle] {spec.name}: {out_lbv.name} ({count} frames, {duration:.3f}s, audio={len(audio_bytes)}B, {size_mb:.2f} MB)")


def build_avatars(art_dir: Path, mod_dir: Path) -> None:
    # 1. 选人界面头像 -> 88:130 aspect crop (264x390) matching NCharacterSelectButton mask
    sel_src = art_dir / "选人界面头像.png"
    sel_out = mod_dir / "lily/images/char_select/lily_icon.png"
    sel_out.parent.mkdir(parents=True, exist_ok=True)
    sel_img = Image.open(sel_src).convert("RGBA")
    sw, sh = sel_img.size
    crop_h = min(sh, int(round(sw * 130.0 / 88.0)))
    sel_cropped = sel_img.crop((0, 0, sw, crop_h)).resize((264, 390), Image.Resampling.LANCZOS)
    sel_cropped.save(sel_out, format="PNG")
    print(f"[avatar] char_select: {sel_out.name} {sel_cropped.size}")

    # 2. 小头像 -> remove solid background + center in 88x88 + white outline + 48x48 map marker
    small_src = art_dir / "小头像.png"
    small_rgb = np.array(Image.open(small_src).convert("RGB")).astype(np.float32)
    sbg = np.median(small_rgb[:12, :12].reshape(-1, 3), axis=0)
    sdist = np.linalg.norm(small_rgb - sbg, axis=2)

    spass = sdist <= 8.0
    _, slabels = cv2.connectedComponents(spass.astype(np.uint8), connectivity=8)
    sseeds = (
        set(np.unique(slabels[0, :]))
        | set(np.unique(slabels[-1, :]))
        | set(np.unique(slabels[:, 0]))
        | set(np.unique(slabels[:, -1]))
    )
    sseeds.discard(0)
    sbg_mask = np.isin(slabels, list(sseeds))

    fg_mask = ~sbg_mask
    k3 = np.ones((3, 3), np.uint8)
    fg_eroded = cv2.erode(fg_mask.astype(np.uint8), k3, iterations=1) > 0
    s_alpha = np.where(fg_eroded, 1.0, np.where(fg_mask, np.clip((sdist - 4.0) / 16.0, 0.35, 1.0), 0.0)).astype(np.float32)
    s_rgb = small_rgb.copy()
    rim = fg_mask & (~fg_eroded) & (s_alpha > 0.05) & (s_alpha < 0.99)
    s_rgb[rim] = np.clip((small_rgb[rim] - (1.0 - s_alpha[rim, None]) * sbg) / s_alpha[rim, None], 0, 255)
    s_rgba = np.dstack([np.uint8(np.round(s_rgb)), np.uint8(np.round(s_alpha * 255))])

    sy, sx = np.where(s_alpha > 0.1)
    crop = s_rgba[sy.min() : sy.max() + 1, sx.min() : sx.max() + 1]
    ch, cw = crop.shape[:2]

    # Top panel / run history / multiplayer icon (88x88)
    scale_88 = 80.0 / max(ch, cw)
    nw, nh = int(round(cw * scale_88)), int(round(ch * scale_88))
    resized_88 = np.array(Image.fromarray(crop).resize((nw, nh), Image.Resampling.LANCZOS))
    canvas_88 = np.zeros((88, 88, 4), dtype=np.uint8)
    ox, oy = (88 - nw) // 2, (88 - nh) // 2
    canvas_88[oy : oy + nh, ox : ox + nw] = resized_88

    icon_out = mod_dir / "lily/images/ui/top_panel/lily_icon.png"
    icon_out.parent.mkdir(parents=True, exist_ok=True)
    Image.fromarray(canvas_88, mode="RGBA").save(icon_out, format="PNG")

    # White dilated silhouette outline (88x88)
    outline_alpha = cv2.dilate(canvas_88[:, :, 3], np.ones((5, 5), np.uint8), iterations=1)
    outline_88 = np.zeros((88, 88, 4), dtype=np.uint8)
    outline_88[:, :, :3] = 255
    outline_88[:, :, 3] = outline_alpha
    outline_out = mod_dir / "lily/images/ui/top_panel/lily_icon_outline.png"
    Image.fromarray(outline_88, mode="RGBA").save(outline_out, format="PNG")

    # Map marker (48x48 with crisp dark-outline halo so it reads clearly on parchment map)
    scale_48 = 42.0 / max(ch, cw)
    mw, mh = int(round(cw * scale_48)), int(round(ch * scale_48))
    resized_48 = np.array(Image.fromarray(crop).resize((mw, mh), Image.Resampling.LANCZOS))
    canvas_48 = np.zeros((48, 48, 4), dtype=np.uint8)
    mx, my = (48 - mw) // 2, (48 - mh) // 2
    canvas_48[my : my + mh, mx : mx + mw] = resized_48

    halo_a = cv2.dilate(canvas_48[:, :, 3], np.ones((5, 5), np.uint8), iterations=1)
    marker = np.zeros((48, 48, 4), dtype=np.uint8)
    marker[:, :, :3] = 48
    marker[:, :, 3] = halo_a
    fg_a = canvas_48[:, :, 3:4].astype(np.float32) / 255.0
    marker[:, :, :3] = np.uint8(np.round(canvas_48[:, :, :3] * fg_a + marker[:, :, :3] * (1.0 - fg_a)))
    marker[:, :, 3] = np.maximum(marker[:, :, 3], canvas_48[:, :, 3])
    marker_out = mod_dir / "lily/images/map/lily_map_marker.png"
    marker_out.parent.mkdir(parents=True, exist_ok=True)
    Image.fromarray(marker, mode="RGBA").save(marker_out, format="PNG")
    print(f"[avatar] small: {icon_out.name} (88x88), {outline_out.name} (88x88), {marker_out.name} (48x48)")


def build_char_select_bg(art_dir: Path, root_dir: Path, mod_dir: Path) -> None:
    src_mp4 = art_dir / "选人界面背景.mp4"
    dst_mp4 = mod_dir / "lily/videos/lily_character_select_bg.mp4"
    dst_ogv = mod_dir / "lily/videos/lily_character_select_bg.ogv"
    dst_poster = mod_dir / "lily/images/char_select/lily_bg_poster.jpg"
    dst_native = mod_dir / "lily/native/lily_video.bin"
    src_native = root_dir / "myModresources/denia/native/denia_video.bin"

    dst_mp4.parent.mkdir(parents=True, exist_ok=True)
    dst_poster.parent.mkdir(parents=True, exist_ok=True)
    dst_native.parent.mkdir(parents=True, exist_ok=True)

    shutil.copyfile(src_mp4, dst_mp4)
    if src_native.is_file():
        shutil.copyfile(src_native, dst_native)

    cache_dir = root_dir / ".cache"
    cache_dir.mkdir(parents=True, exist_ok=True)
    with tempfile.TemporaryDirectory(prefix="lily-select-bg-", dir=cache_dir) as work:
        tmp_poster = Path(work) / "poster.jpg"
        tmp_ogv = Path(work) / "bg.ogv"
        subprocess.run(
            ["ffmpeg", "-hide_banner", "-loglevel", "error", "-y", "-i", str(src_mp4), "-frames:v", "1", "-q:v", "2", str(tmp_poster)],
            check=True,
        )
        subprocess.run(
            [
                "ffmpeg",
                "-hide_banner",
                "-loglevel",
                "error",
                "-y",
                "-i",
                str(src_mp4),
                "-map",
                "0:v:0",
                "-an",
                "-vf",
                "scale=1936:1080,fps=30",
                "-c:v",
                "libtheora",
                "-q:v",
                "8",
                "-pix_fmt",
                "yuv420p",
                str(tmp_ogv),
            ],
            check=True,
        )
        shutil.copyfile(tmp_poster, dst_poster)
        shutil.copyfile(tmp_ogv, dst_ogv)
    print(
        f"[select_bg] mp4={dst_mp4.stat().st_size / (1024*1024):.2f}MB, "
        f"ogv={dst_ogv.stat().st_size / (1024*1024):.2f}MB, "
        f"poster={dst_poster.stat().st_size / 1024:.1f}KB"
    )


def main() -> None:
    here = Path(__file__).resolve().parent
    mod_dir = here.parents[1]
    root_dir = mod_dir.parents[1]
    art_dir = root_dir / "artResources/Lily"

    parser = argparse.ArgumentParser(description="Build Lily video and avatar assets.")
    parser.add_argument("--clips", nargs="*", help="Subset of battle clips to build (default: all).")
    parser.add_argument("--skip-battles", action="store_true")
    parser.add_argument("--skip-avatars", action="store_true")
    parser.add_argument("--skip-select-bg", action="store_true")
    args = parser.parse_args()

    if not args.skip_battles:
        selected = set(args.clips) if args.clips else {c.name for c in BATTLE_CLIPS}
        for spec in BATTLE_CLIPS:
            if spec.name in selected:
                build_battle_clip(spec, art_dir, mod_dir)

    if not args.skip_avatars:
        build_avatars(art_dir, mod_dir)

    if not args.skip_select_bg:
        build_char_select_bg(art_dir, root_dir, mod_dir)


if __name__ == "__main__":
    main()
