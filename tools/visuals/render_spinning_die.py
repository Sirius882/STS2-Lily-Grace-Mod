"""Render a seamless infinite-loop tumbling d20 sprite sheet from Bottled Portent.blend.

Physics model:
  Coupled Gyroscopic Precession + Torque-Free Asymmetric Rigid Body (Euler/Poinsot
  equations near the Dzhanibekov intermediate-axis separatrix).

  1. In the co-precessing frame, the rigid body evolves freely under Euler's equations
     for an asymmetric inertia tensor I = diag(I1, I2, I3) with I1 < I2 < I3:
         I1 * dw1/dt = (I2 - I3) * w2 * w3
         I2 * dw2/dt = (I3 - I1) * w3 * w1
         I3 * dw3/dt = (I1 - I2) * w1 * w2
         dq/dt       = 0.5 * q * (0, w)
     Both kinetic energy E and angular momentum magnitude ||L|| are conserved exactly
     (to ~1e-14 via sub-stepped RK4).

  2. The initial separatrix parameter eta is solved by bisection so that over one
     polhode period T_w (where w_body returns identically to w_body(0)), the spatial
     Poinsot precession angle about L_hat equals exactly 540 deg (3 * pi).
     Therefore over TWO polhode periods (T = 2 * T_w):
         R_euler(T) = R_euler(0)   (exact SO(3) identity, 1080 deg = 3 * 360 deg)
         w_euler(T) = w_euler(0)

  3. We then apply a constant gyroscopic precession of angular momentum L about a
     tilted world axis e_p at angular velocity Omega_p = 2 * pi * k_prec / T
     (k_prec = 1, tilt = 75 deg from e_p):
         L_world(t) = exp(Omega_p * t * e_p) * L0      (dL/dt = Omega_p x L)
         R(t)       = exp(Omega_p * t * e_p) * R_align * R_euler(t) * R_base
         w_world(t) = Omega_p * e_p + R_p(t) * R_align * R_euler(t) * w_body(t)
     Because exp(2 * pi * e_p) = I, both orientation R(T) = R(0) and world angular
     velocity w_world(T) = w_world(0) close identically (C^infinity periodic loop),
     while the apparent spin axis sweeps smoothly across ~163 deg of 3D space!

Usage (from repo root):
  "C:\\Program Files\\Blender Foundation\\Blender 5.2\\blender.exe" \\
      --background --factory-startup \\
      --python myModresources/lily/tools/visuals/render_spinning_die.py
Optional args after `--`:
  --frames 48 --cols 8 --cell 192 --fps 28 --samples 28 --cpu
"""

from __future__ import annotations

import argparse
import json
import math
import shutil
import subprocess
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parents[4]
BLEND_PATH = ROOT / "artResources" / "Lily" / "DieModel" / "Bottled Portent.blend"
OUT_DIR = ROOT / "myModresources" / "lily" / "lily" / "images" / "ui" / "combat" / "portent"
SHEET_PATH = OUT_DIR / "d20_spin_sheet.png"
META_PATH = OUT_DIR / "d20_spin_meta.json"
CACHE_DIR = ROOT / ".cache"
FRAMES_DIR = CACHE_DIR / "d20_spin_frames"
TRAJ_PATH = CACHE_DIR / "d20_spin_trajectory.json"
PREVIEW_GIF = CACHE_DIR / "d20_spin_preview.gif"
PREVIEW_PNG = CACHE_DIR / "d20_spin_preview.png"


# ---------------------------------------------------------------------------
# Pure-scalar quaternion & vector algebra (exact, fast, zero extra deps)
# ---------------------------------------------------------------------------

def q_mul(a: tuple[float, float, float, float], b: tuple[float, float, float, float]):
    aw, ax, ay, az = a
    bw, bx, by, bz = b
    return (
        aw * bw - ax * bx - ay * by - az * bz,
        aw * bx + ax * bw + ay * bz - az * by,
        aw * by - ax * bz + ay * bw + az * bx,
        aw * bz + ax * by - ay * bx + az * bw,
    )


def q_conj(a: tuple[float, float, float, float]):
    return (a[0], -a[1], -a[2], -a[3])


def q_norm(a: tuple[float, float, float, float]):
    n = math.sqrt(a[0] * a[0] + a[1] * a[1] + a[2] * a[2] + a[3] * a[3])
    return (a[0] / n, a[1] / n, a[2] / n, a[3] / n)


def q_rot(q, v):
    r = q_mul(q_mul(q, (0.0, v[0], v[1], v[2])), q_conj(q))
    return (r[1], r[2], r[3])


def q_axis_angle(axis, angle: float):
    ha = 0.5 * angle
    s = math.sin(ha)
    return (math.cos(ha), axis[0] * s, axis[1] * s, axis[2] * s)


def q_angle_between(a, b) -> float:
    d = q_mul(q_conj(a), b)
    return 2.0 * math.acos(min(1.0, max(0.0, abs(d[0]))))


def v_dot(a, b) -> float:
    return a[0] * b[0] + a[1] * b[1] + a[2] * b[2]


def v_cross(a, b):
    return (
        a[1] * b[2] - a[2] * b[1],
        a[2] * b[0] - a[0] * b[2],
        a[0] * b[1] - a[1] * b[0],
    )


def v_norm(v) -> float:
    return math.sqrt(v[0] * v[0] + v[1] * v[1] + v[2] * v[2])


def v_unit(v):
    n = v_norm(v)
    return (v[0] / n, v[1] / n, v[2] / n)


def rk4_step(q, w, inertia, dt: float):
    I1, I2, I3 = inertia

    def rhs(qq, ww):
        w1, w2, w3 = ww
        dw1 = ((I2 - I3) * w2 * w3) / I1
        dw2 = ((I3 - I1) * w3 * w1) / I2
        dw3 = ((I1 - I2) * w1 * w2) / I3
        qw, qx, qy, qz = qq
        dq = (
            0.5 * (-qx * w1 - qy * w2 - qz * w3),
            0.5 * (qw * w1 + qy * w3 - qz * w2),
            0.5 * (qw * w2 + qz * w1 - qx * w3),
            0.5 * (qw * w3 + qx * w2 - qy * w1),
        )
        return dq, (dw1, dw2, dw3)

    dq1, dw1 = rhs(q, w)
    dq2, dw2 = rhs(
        tuple(q[i] + 0.5 * dt * dq1[i] for i in range(4)),
        tuple(w[i] + 0.5 * dt * dw1[i] for i in range(3)),
    )
    dq3, dw3 = rhs(
        tuple(q[i] + 0.5 * dt * dq2[i] for i in range(4)),
        tuple(w[i] + 0.5 * dt * dw2[i] for i in range(3)),
    )
    dq4, dw4 = rhs(
        tuple(q[i] + dt * dq3[i] for i in range(4)),
        tuple(w[i] + dt * dw3[i] for i in range(3)),
    )
    s = dt / 6.0
    qn = q_norm(tuple(q[i] + s * (dq1[i] + 2.0 * dq2[i] + 2.0 * dq3[i] + dq4[i]) for i in range(4)))
    wn = tuple(w[i] + s * (dw1[i] + 2.0 * dw2[i] + 2.0 * dw3[i] + dw4[i]) for i in range(3))
    return qn, wn


def solve_polhode_period(inertia, eta: float, dt: float = 0.001):
    """Integrate one full high-energy polhode enclosing axis 1 (crossing w3=0 upward)."""
    I1, I2, I3 = inertia
    L = 1.0
    w2 = eta * L / I2
    w1 = math.sqrt(L * L - (I2 * w2) ** 2) / I1
    w3 = 0.0
    q = (1.0, 0.0, 0.0, 0.0)
    w = (w1, w2, w3)
    L_hat = v_unit(q_rot(q, (I1 * w1, I2 * w2, I3 * w3)))
    t = 0.0
    psi_unwrapped = 0.0
    prev_w3 = w[2]
    while t < 40.0:
        qn, wn = rk4_step(q, w, inertia, dt)
        psi_unwrapped += v_dot(q_rot(qn, wn), L_hat) * dt
        if t > 0.5 and prev_w3 <= 0.0 and wn[2] > 0.0:
            frac = -prev_w3 / (wn[2] - prev_w3)
            qc, _ = rk4_step(q, w, inertia, frac * dt)
            ang = 2.0 * math.atan2(v_dot(qc[1:], L_hat), qc[0])
            k = round((psi_unwrapped - ang) / (2.0 * math.pi))
            return t + frac * dt, ang + 2.0 * math.pi * k, L_hat, (w1, w2, w3)
        q, w, prev_w3 = qn, wn, wn[2]
        t += dt
    raise RuntimeError("Failed to detect polhode period crossing")


def build_trajectory(num_frames: int, base_quat=(1.0, 0.0, 0.0, 0.0)):
    """Build exact closed coupled Gyroscopic-Precession + Euler-Dzhanibekov trajectory."""
    inertia = (1.0, 1.8, 3.0)
    target_dpsi_deg = 540.0  # 2 polhodes => 1080 deg = 3 * 360 deg exact SO(3) closure
    n_polhodes = 2
    k_prec = 1
    tilt_deg = 75.0
    prec_axis = v_unit((0.28, 0.16, 0.946))

    # Bisection for exact Poinsot precession closure
    lo, hi = 0.955, 0.962
    for step_idx in range(24):
        mid = 0.5 * (lo + hi)
        dt_probe = 0.0005 if step_idx > 14 else 0.002
        _, dpsi, _, _ = solve_polhode_period(inertia, mid, dt=dt_probe)
        if math.degrees(dpsi) < target_dpsi_deg:
            lo = mid
        else:
            hi = mid
    eta = 0.5 * (lo + hi)
    T1, dpsi1, L_hat, w0 = solve_polhode_period(inertia, eta, dt=0.00025)
    T_tot = n_polhodes * T1

    # Align angular momentum L0 tilted 75 deg from precession axis e_p
    perp = v_unit(v_cross(prec_axis, (0.0, 1.0, 0.0)))
    th = math.radians(tilt_deg)
    L_target = tuple(math.cos(th) * prec_axis[i] + math.sin(th) * perp[i] for i in range(3))
    align_axis = v_unit(v_cross(L_hat, L_target))
    align_ang = math.acos(min(1.0, max(-1.0, v_dot(L_hat, L_target))))
    q_align = q_axis_angle(align_axis, align_ang)
    omega_p = (2.0 * math.pi * k_prec) / T_tot

    q_base = q_norm(tuple(base_quat))

    # High-accuracy RK4 integration over num_frames intervals
    q = (1.0, 0.0, 0.0, 0.0)
    w = w0
    substeps = 320
    dt_sub = (T_tot / num_frames) / substeps

    E0 = 0.5 * sum(inertia[k] * w0[k] ** 2 for k in range(3))
    L0_mag = math.sqrt(sum((inertia[k] * w0[k]) ** 2 for k in range(3)))

    quats = []
    w_worlds = []
    for i in range(num_frames + 1):
        t = (i / num_frames) * T_tot
        q_prec = q_axis_angle(prec_axis, omega_p * t)
        q_euler_world = q_mul(q_prec, q_mul(q_align, q))
        q_tot = q_norm(q_mul(q_euler_world, q_base))
        w_tfe = q_rot(q_euler_world, w)
        w_tot = tuple(w_tfe[k] + omega_p * prec_axis[k] for k in range(3))
        quats.append(q_tot)
        w_worlds.append(w_tot)
        if i < num_frames:
            for _ in range(substeps):
                q, w = rk4_step(q, w, inertia, dt_sub)

    E1 = 0.5 * sum(inertia[k] * w[k] ** 2 for k in range(3))
    L1_mag = math.sqrt(sum((inertia[k] * w[k]) ** 2 for k in range(3)))

    # Diagnostics
    step_degs = [math.degrees(q_angle_between(quats[i], quats[i + 1])) for i in range(num_frames)]
    q_closure_deg = math.degrees(q_angle_between(quats[0], quats[-1]))
    w_closure_err = v_norm(tuple(w_worlds[0][k] - w_worlds[-1][k] for k in range(3)))
    w_dirs = [v_unit(v) for v in w_worlds[:-1]]
    max_dir_sweep = max(
        math.degrees(math.acos(min(1.0, max(-1.0, v_dot(w_dirs[i], w_dirs[j])))))
        for i in range(num_frames)
        for j in range(i + 1, num_frames)
    )
    dir_changes = [
        math.degrees(math.acos(min(1.0, max(-1.0, v_dot(w_dirs[i], w_dirs[(i + 1) % num_frames])))))
        for i in range(num_frames)
    ]

    # Exact closure sanity check
    assert q_closure_deg < 1e-3, f"Orientation closure too large: {q_closure_deg} deg"
    assert w_closure_err < 1e-6, f"Angular velocity closure too large: {w_closure_err}"

    info = {
        "name": "Coupled Gyroscopic Precession + Torque-Free Asymmetric Rigid Body (Euler/Poinsot Dzhanibekov)",
        "inertia": list(inertia),
        "eta_separatrix": eta,
        "polhode_period": T1,
        "polhodes_per_loop": n_polhodes,
        "dpsi_per_polhode_deg": math.degrees(dpsi1),
        "total_period": T_tot,
        "precession_revs_per_loop": k_prec,
        "precession_tilt_deg": tilt_deg,
        "precession_axis": list(prec_axis),
        "energy_rel_drift": abs(E1 - E0) / E0,
        "ang_mom_rel_drift": abs(L1_mag - L0_mag) / L0_mag,
        "orientation_closure_deg": q_closure_deg,
        "angular_velocity_closure_err": w_closure_err,
        "step_deg_min": min(step_degs),
        "step_deg_max": max(step_degs),
        "step_deg_mean": sum(step_degs) / num_frames,
        "wrap_step_deg": math.degrees(q_angle_between(quats[num_frames - 1], quats[0])),
        "max_spin_axis_sweep_deg": max_dir_sweep,
        "spin_axis_change_deg_min": min(dir_changes),
        "spin_axis_change_deg_max": max(dir_changes),
    }
    return quats[:num_frames], w_worlds[:num_frames], info


# ---------------------------------------------------------------------------
# Sprite-sheet packer & seam verifier (runs outside Blender using Pillow/NumPy)
# ---------------------------------------------------------------------------

def pack_and_verify(args_dict: dict):
    import numpy as np
    from PIL import Image, ImageDraw

    frames_dir = Path(args_dict["frames_dir"])
    sheet_path = Path(args_dict["sheet_path"])
    meta_path = Path(args_dict["meta_path"])
    preview_gif = Path(args_dict["preview_gif"])
    preview_png = Path(args_dict["preview_png"])
    n = args_dict["frames"]
    cols = args_dict["cols"]
    rows = math.ceil(n / cols)
    cell = args_dict["cell"]
    fps = args_dict["fps"]
    physics = args_dict["physics"]

    imgs = []
    arrs = []
    clip_warnings = 0
    for i in range(n):
        p = frames_dir / f"spin_{i:02d}.png"
        im = Image.open(p).convert("RGBA")
        if im.size != (cell, cell):
            im = im.resize((cell, cell), Image.Resampling.LANCZOS)
        a = np.asarray(im, dtype=np.float32) / 255.0
        # Check border clipping (alpha > 0.05 on outer 1px border)
        edge_max = max(a[0, :, 3].max(), a[-1, :, 3].max(), a[:, 0, 3].max(), a[:, -1, 3].max())
        if edge_max > 0.05:
            clip_warnings += 1
            print(f"[WARN] frame {i:02d} touches edge (alpha={edge_max:.3f})")
        imgs.append(im)
        arrs.append(a)

    # Pixel-space continuity & wrap seam metrics (premultiplied RGBA RMSE)
    def frame_diff(a, b):
        pa = np.concatenate([a[:, :, :3] * a[:, :, 3:4], a[:, :, 3:4]], axis=-1)
        pb = np.concatenate([b[:, :, :3] * b[:, :, 3:4], b[:, :, 3:4]], axis=-1)
        return float(np.sqrt(np.mean((pa - pb) ** 2)))

    adj_diffs = [frame_diff(arrs[i], arrs[i + 1]) for i in range(n - 1)]
    wrap_diff = frame_diff(arrs[n - 1], arrs[0])
    adj_mean = float(np.mean(adj_diffs))
    adj_min = float(np.min(adj_diffs))
    adj_max = float(np.max(adj_diffs))
    seam_ratio = wrap_diff / adj_mean if adj_mean > 0 else 1.0

    # Bounding box stats
    fills = []
    margins = []
    for a in arrs:
        mask = a[:, :, 3] > 0.05
        ys, xs = np.where(mask)
        fills.append(float(mask.mean()))
        margins.append(int(min(xs.min(), ys.min(), cell - 1 - xs.max(), cell - 1 - ys.max())))

    # Save sprite sheet
    sheet = Image.new("RGBA", (cols * cell, rows * cell), (0, 0, 0, 0))
    for i, im in enumerate(imgs):
        cx = (i % cols) * cell
        cy = (i // cols) * cell
        sheet.paste(im, (cx, cy))
    sheet_path.parent.mkdir(parents=True, exist_ok=True)
    sheet.save(sheet_path, optimize=True)

    # Save metadata JSON (lightweight, easy for Godot C# to parse)
    meta = {
        "sheet": "d20_spin_sheet.png",
        "frame_count": n,
        "cols": cols,
        "rows": rows,
        "cell_width": cell,
        "cell_height": cell,
        "sheet_width": cols * cell,
        "sheet_height": rows * cell,
        "fps": fps,
        "duration_s": round(n / fps, 4),
        "loop": True,
        "physics_model": physics["name"],
        "seam_metrics": {
            "orientation_closure_deg": round(physics["orientation_closure_deg"], 6),
            "angular_velocity_closure_err": physics["angular_velocity_closure_err"],
            "energy_rel_drift": physics["energy_rel_drift"],
            "wrap_step_deg": round(physics["wrap_step_deg"], 3),
            "step_deg_range": [round(physics["step_deg_min"], 3), round(physics["step_deg_max"], 3)],
            "step_deg_mean": round(physics["step_deg_mean"], 3),
            "max_spin_axis_sweep_deg": round(physics["max_spin_axis_sweep_deg"], 2),
            "rgba_rmse_adjacent_mean": round(adj_mean, 5),
            "rgba_rmse_adjacent_range": [round(adj_min, 5), round(adj_max, 5)],
            "rgba_rmse_wrap": round(wrap_diff, 5),
            "rgba_rmse_wrap_to_mean_ratio": round(seam_ratio, 4),
            "min_border_margin_px": min(margins),
            "clip_warnings": clip_warnings,
        },
    }
    meta_path.write_text(json.dumps(meta, indent=2), encoding="utf-8")

    # Build dark-background animated GIF preview (easy to inspect cleanly in any viewer)
    bg_color = (22, 18, 34, 255)
    gif_frames = []
    for im in imgs:
        canvas = Image.new("RGBA", (cell, cell), bg_color)
        canvas.alpha_composite(im)
        gif_frames.append(canvas.convert("P", palette=Image.Palette.ADAPTIVE, colors=255))
    duration_ms = max(20, int(round(1000.0 / fps)))
    preview_gif.parent.mkdir(parents=True, exist_ok=True)
    gif_frames[0].save(
        preview_gif,
        save_all=True,
        append_images=gif_frames[1:],
        duration=duration_ms,
        loop=0,
        optimize=False,
    )

    # Build contact sheet preview with subtle dark backdrop & frame numbers + wrap pair
    pad = 4
    hdr_h = 44
    wrap_h = cell + 40
    cw = cols * (cell + pad) + pad
    ch = hdr_h + rows * (cell + pad) + pad + wrap_h
    contact = Image.new("RGBA", (cw, ch), (18, 15, 28, 255))
    draw = ImageDraw.Draw(contact)
    draw.text(
        (10, 8),
        f"d20_spin_sheet ({n}f, {cols}x{rows}, {cell}px, {fps}fps, {n/fps:.2f}s)  |  "
        f"q_err={physics['orientation_closure_deg']:.5f} deg  w_err={physics['angular_velocity_closure_err']:.1e}  "
        f"sweep={physics['max_spin_axis_sweep_deg']:.1f} deg",
        fill=(235, 224, 255, 255),
    )
    draw.text(
        (10, 24),
        f"step_deg={physics['step_deg_min']:.1f}..{physics['step_deg_max']:.1f} (wrap {physics['wrap_step_deg']:.1f})  |  "
        f"RMSE adj={adj_mean:.4f} [{adj_min:.4f}..{adj_max:.4f}]  wrap={wrap_diff:.4f} (ratio {seam_ratio:.3f})  |  "
        f"min_margin={min(margins)}px  clips={clip_warnings}",
        fill=(186, 232, 210, 255),
    )
    for i, im in enumerate(imgs):
        cx = pad + (i % cols) * (cell + pad)
        cy = hdr_h + pad + (i // cols) * (cell + pad)
        tile = Image.new("RGBA", (cell, cell), (32, 26, 48, 255))
        tile.alpha_composite(im)
        contact.alpha_composite(tile, (cx, cy))
        draw.text((cx + 5, cy + 4), f"{i:02d}", fill=(255, 240, 200, 220))

    # Bottom strip: wrap seam comparison (46 -> 47 -> 00 -> 01) + 52px game-scale strip
    wy = hdr_h + rows * (cell + pad) + pad + 18
    draw.text((10, wy - 16), "WRAP SEAM CLOSE-UP (last 2 -> first 2)        GAME SCALE (~52px) SAMPLES", fill=(255, 216, 150, 255))
    for k, idx in enumerate([n - 2, n - 1, 0, 1]):
        cx = pad + k * (cell + pad)
        tile = Image.new("RGBA", (cell, cell), (32, 26, 48, 255))
        tile.alpha_composite(imgs[idx])
        contact.alpha_composite(tile, (cx, wy))
        draw.rectangle([cx, wy, cx + cell - 1, wy + cell - 1], outline=(255, 190, 90, 255) if idx in (n - 1, 0) else (90, 80, 120, 255), width=2)
        draw.text((cx + 5, wy + 4), f"F{idx:02d}", fill=(255, 240, 200, 255))

    # 52px game-scale preview on right side of bottom strip
    gx0 = pad + 4 * (cell + pad) + 24
    gy0 = wy + 68
    for k, idx in enumerate(range(0, n, max(1, n // 10))[:10]):
        s_im = imgs[idx].resize((52, 52), Image.Resampling.LANCZOS)
        tile = Image.new("RGBA", (52, 52), (32, 26, 48, 255))
        tile.alpha_composite(s_im)
        contact.alpha_composite(tile, (gx0 + k * 56, gy0))

    contact.convert("RGB").save(preview_png)

    print("=== PACK & VERIFY SUMMARY ===")
    print(json.dumps(meta, indent=2))
    print(f"SHEET: {sheet_path} ({sheet_path.stat().st_size} bytes)")
    print(f"META:  {meta_path} ({meta_path.stat().st_size} bytes)")
    print(f"GIF:   {preview_gif} ({preview_gif.stat().st_size} bytes)")
    print(f"SHEET PREVIEW: {preview_png}")


# ---------------------------------------------------------------------------
# Blender headless render entry point
# ---------------------------------------------------------------------------

def render_with_blender(args):
    import bpy

    if not BLEND_PATH.exists():
        raise FileNotFoundError(f"Missing blend file: {BLEND_PATH}")

    bpy.ops.wm.open_mainfile(filepath=str(BLEND_PATH))
    scene = bpy.context.scene

    die = next(o for o in bpy.data.objects if o.type == "EMPTY" and o.parent is None and o.name.startswith("D20"))
    cam = scene.camera
    if cam is None:
        raise RuntimeError("No active camera found in blend file")

    # Sample frame 20 orientation as iconic starting pose (read-only from blend)
    scene.frame_set(20)
    base_q_blender = die.rotation_quaternion.copy()
    base_quat = (float(base_q_blender.w), float(base_q_blender.x), float(base_q_blender.y), float(base_q_blender.z))

    # Clear existing animation ONLY in memory so keyframes don't override our physics pose
    if die.animation_data:
        die.animation_data_clear()
    die.rotation_mode = "QUATERNION"

    # Center camera vertically & step back slightly so circumscribed sphere (R=1.9914) never clips at any angle
    cam.data.shift_x = 0.0
    cam.data.shift_y = 0.0
    cam.location = (0.0, 0.0, args.cam_dist)

    # Preserve exact Cycles look/materials/AgX lighting from Bottled Portent.blend
    scene.render.engine = "CYCLES"
    scene.render.film_transparent = True
    scene.render.resolution_percentage = 100
    scene.render.resolution_x = args.cell
    scene.render.resolution_y = args.cell
    scene.render.image_settings.file_format = "PNG"
    scene.render.image_settings.color_mode = "RGBA"
    scene.render.image_settings.compression = 15
    scene.render.use_file_extension = True
    scene.render.use_persistent_data = True
    scene.view_settings.view_transform = "AgX"
    scene.view_settings.look = "AgX - Medium High Contrast"

    scene.cycles.samples = args.samples
    scene.cycles.max_bounces = 4
    scene.cycles.use_denoising = True
    scene.cycles.use_adaptive_sampling = True
    scene.cycles.adaptive_threshold = 0.025

    # Prefer AMD HIP GPU (matching die.py); gracefully fall back to CPU
    used_device = "CPU"
    if not args.cpu:
        try:
            prefs = bpy.context.preferences.addons["cycles"].preferences
            devices = prefs.get_devices_for_type("HIP")
            gpu = [d for d in devices if d.type == "HIP" and "9070" in d.name]
            if not gpu:
                gpu = [d for d in devices if d.type == "HIP" and "RX" in d.name]
            if gpu:
                prefs.compute_device_type = "HIP"
                for d in devices:
                    d.use = d in gpu
                scene.cycles.device = "GPU"
                used_device = f"HIP:{gpu[0].name}"
        except Exception as exc:
            print(f"[INFO] Falling back to CPU Cycles ({exc})")

    print(f"[INFO] Rendering {args.frames} frames at {args.cell}x{args.cell}, {args.samples} spp on {used_device}", flush=True)

    # Compute exact closed physics trajectory
    quats, w_worlds, physics_info = build_trajectory(args.frames, base_quat=base_quat)
    print(f"[INFO] Physics solved: q_err={physics_info['orientation_closure_deg']:.6f} deg, "
          f"w_err={physics_info['angular_velocity_closure_err']:.2e}, "
          f"dE/E={physics_info['energy_rel_drift']:.2e}, "
          f"sweep={physics_info['max_spin_axis_sweep_deg']:.1f} deg, "
          f"step={physics_info['step_deg_min']:.1f}..{physics_info['step_deg_max']:.1f} deg/frame",
          flush=True)

    if FRAMES_DIR.exists():
        shutil.rmtree(FRAMES_DIR)
    FRAMES_DIR.mkdir(parents=True, exist_ok=True)
    TRAJ_PATH.write_text(json.dumps({"physics": physics_info, "quats": quats, "w_worlds": w_worlds}, indent=2), encoding="utf-8")

    # Render frames (NEVER save the .blend file!)
    for i, q in enumerate(quats):
        die.rotation_quaternion = q
        bpy.context.view_layer.update()
        out_file = FRAMES_DIR / f"spin_{i:02d}.png"
        scene.render.filepath = str(out_file)
        bpy.ops.render.render(write_still=True)
        if (i + 1) % 8 == 0 or i == 0 or i == args.frames - 1:
            print(f"[INFO] Rendered frame {i + 1}/{args.frames}: {out_file.name}", flush=True)

    # Pack & verify using current Python if PIL+numpy available, else invoke system python
    pack_payload = {
        "frames_dir": str(FRAMES_DIR),
        "sheet_path": str(SHEET_PATH),
        "meta_path": str(META_PATH),
        "preview_gif": str(PREVIEW_GIF),
        "preview_png": str(PREVIEW_PNG),
        "frames": args.frames,
        "cols": args.cols,
        "cell": args.cell,
        "fps": args.fps,
        "physics": physics_info,
    }
    payload_path = CACHE_DIR / "d20_spin_pack_args.json"
    payload_path.write_text(json.dumps(pack_payload, indent=2), encoding="utf-8")

    try:
        import numpy  # noqa: F401
        import PIL  # noqa: F401
        pack_and_verify(pack_payload)
    except ImportError:
        py_exe = shutil.which("python") or shutil.which("python3")
        if not py_exe:
            raise RuntimeError("Neither Blender Python nor system Python has PIL + numpy for packing.")
        subprocess.run([py_exe, str(Path(__file__).resolve()), "--pack-only", str(payload_path)], check=True)


def parse_args():
    argv = sys.argv
    if "--" in argv:
        argv = argv[argv.index("--") + 1 :]
    else:
        argv = argv[1:]
    p = argparse.ArgumentParser()
    p.add_argument("--frames", type=int, default=48)
    p.add_argument("--cols", type=int, default=8)
    p.add_argument("--cell", type=int, default=192)
    p.add_argument("--fps", type=int, default=28)
    p.add_argument("--samples", type=int, default=28)
    p.add_argument("--cam-dist", type=float, default=5.40)
    p.add_argument("--cpu", action="store_true")
    p.add_argument("--pack-only", type=str, default="")
    return p.parse_args(argv)


def main():
    args = parse_args()
    if args.pack_only:
        payload = json.loads(Path(args.pack_only).read_text(encoding="utf-8"))
        pack_and_verify(payload)
        return
    render_with_blender(args)


if __name__ == "__main__":
    main()
