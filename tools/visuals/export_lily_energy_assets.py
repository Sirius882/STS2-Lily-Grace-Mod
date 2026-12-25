"""
Export crisp high-resolution vector assets directly from E:/STS2_mod/artResources/Lily/能量图标.html
using Microsoft Edge headless HTML5 Canvas2D rendering:
  - 6 individual vector petal PNGs (512x512 RGBA):
      myModresources/lily/lily/images/ui/combat/lily_energy/lily_energy_petal_{0..5}.png
  - Full spliced flower energy icon for cards (148x148 RGBA) & inline text icon (40x40 RGBA):
      myModresources/lily/lily/images/ui/cards/lily_energy_icon.png
      myModresources/lily/lily/images/ui/cards/lily_energy_icon_text.png
  - Soft frosted silver-lavender circular orb backdrop for combat counter (256x256 RGBA):
      myModresources/lily/lily/images/ui/combat/lily_energy/lily_energy_orb_bg.png
"""

from __future__ import annotations

import base64
import http.server
import io
import json
import re
import subprocess
import tempfile
import threading
from pathlib import Path

import numpy as np
from PIL import Image

EDGE_EXE = Path(r"C:\Program Files (x86)\Microsoft\Edge\Application\msedge.exe")


def build_orb_backdrop(out_path: Path, size: int = 256) -> None:
    """Create a delicate frosted pearl-silver circular aura ring for the combat energy base."""
    yy, xx = np.mgrid[0:size, 0:size].astype(np.float32)
    c = (size - 1) * 0.5
    r = np.sqrt((xx - c) ** 2 + (yy - c) ** 2) / (size * 0.5)

    # Soft translucent twilight-pearl disc fading smoothly out near r = 0.92
    disc = np.clip(1.0 - (r / 0.88) ** 2.4, 0.0, 1.0)
    alpha_core = 0.52 * (disc ** 1.35)
    # Subtle outer cool silver rim ring around r = 0.80
    ring = np.exp(-((r - 0.80) / 0.032) ** 2) * 0.34
    # Subtle center dark-pearl vignette so white flower + cream counter text read crisply even at 0 energy
    center_tint = np.exp(-(r / 0.42) ** 2) * 0.22

    alpha = np.clip(alpha_core + ring, 0.0, 0.85)
    # Cool moonlit pearl-indigo tint matching Lily's monochrome/lavender UI palette
    rgb = np.zeros((size, size, 3), dtype=np.float32)
    rgb[..., 0] = 0.22 + 0.42 * ring + 0.14 * (1.0 - center_tint)
    rgb[..., 1] = 0.21 + 0.42 * ring + 0.14 * (1.0 - center_tint)
    rgb[..., 2] = 0.28 + 0.48 * ring + 0.16 * (1.0 - center_tint)

    rgba = np.concatenate([np.clip(rgb, 0.0, 1.0), alpha[..., None]], axis=2)
    img = Image.fromarray(np.uint8(np.round(rgba * 255.0)), "RGBA")
    out_path.parent.mkdir(parents=True, exist_ok=True)
    img.save(out_path, format="PNG")


def extract_animator_class(html_path: Path) -> str:
    html = html_path.read_text(encoding="utf-8")
    m = re.search(r'<script id="flowerModuleSource">(.*?)</script>', html, re.S)
    if not m:
        raise RuntimeError(f"Could not find <script id='flowerModuleSource'> in {html_path}")
    return m.group(1)


def main() -> None:
    if not EDGE_EXE.exists():
        raise FileNotFoundError(f"Edge not found: {EDGE_EXE}")

    here = Path(__file__).resolve().parent
    mod_dir = here.parents[1]
    root_dir = mod_dir.parents[1]
    html_path = root_dir / "artResources/Lily/能量图标.html"
    cards_dir = mod_dir / "lily/images/ui/cards"
    combat_dir = mod_dir / "lily/images/ui/combat/lily_energy"
    cards_dir.mkdir(parents=True, exist_ok=True)
    combat_dir.mkdir(parents=True, exist_ok=True)

    module_js = extract_animator_class(html_path)

    exporter_html = f"""<!DOCTYPE html>
<html><head><meta charset="utf-8"></head><body>
<script>
{module_js}

function renderCanvas(width, height, paddingFrac, indices, glowEnabled) {{
  const c = document.createElement('canvas');
  c.width = width;
  c.height = height;
  const ctx = c.getContext('2d');
  ctx.clearRect(0, 0, width, height);

  const availW = width * (1 - paddingFrac * 2);
  const availH = height * (1 - paddingFrac * 2);
  const aspect = 64 / 62;
  let drawW, drawH;
  if (availW / availH > aspect) {{
    drawH = availH;
    drawW = drawH * aspect;
  }} else {{
    drawW = availW;
    drawH = drawW / aspect;
  }}
  const ox = (width - drawW) / 2;
  const oy = (height - drawH) / 2;

  ctx.save();
  ctx.translate(ox, oy);
  const opts = {{
    strokeColor: 'rgba(148, 148, 154, 1)',
    strokeMidColor: 'rgba(184, 184, 190, 0.80)',
    strokeInnerColor: 'rgba(218, 218, 222, 0.28)',
    fillInner: '#ffffff',
    fillOuter: '#f7f7f7',
    veinColor: 'rgba(188, 188, 194, 0.45)',
    shadeColor: 'rgba(164, 164, 170, 0.58)',
    glowColor: 'rgba(226, 236, 255, 0.55)',
    glowEnabled: glowEnabled,
    idleEnabled: false,
  }};
  for (const idx of indices) {{
    const def = FlowerEnergyAnimator.PETAL_DEFS[idx];
    FlowerEnergyAnimator.drawSinglePetal(ctx, def, drawW, drawH, {{
      progress: 1,
      separation: 0,
      timeSec: 0,
      phase: 0,
      options: opts,
    }});
  }}
  ctx.restore();
  return c.toDataURL('image/png').split(',')[1];
}}

window.addEventListener('DOMContentLoaded', async () => {{
  const payload = {{}};
  // 6 individual petals on identical 512x512 canvas with padding 0.11
  for (let i = 0; i < 6; i++) {{
    payload['petal_' + i] = renderCanvas(512, 512, 0.11, [i], true);
  }}
  // Full 6-petal spliced flower in authentic z-order [0,2,4,5,1,3] with tight 0.06 padding for card icon
  payload['full_card'] = renderCanvas(512, 512, 0.06, FlowerEnergyAnimator.Z_ORDER, true);

  await fetch('/done', {{
    method: 'POST',
    headers: {{ 'Content-Type': 'application/json' }},
    body: JSON.stringify(payload),
  }});
  document.body.textContent = 'EXPORT_COMPLETE';
}});
</script></body></html>"""

    received: dict[str, str] = {}
    done_event = threading.Event()

    class Handler(http.server.BaseHTTPRequestHandler):
        def do_GET(self):
            body = exporter_html.encode("utf-8")
            self.send_response(200)
            self.send_header("Content-Type", "text/html; charset=utf-8")
            self.send_header("Content-Length", str(len(body)))
            self.end_headers()
            self.wfile.write(body)

        def do_POST(self):
            length = int(self.headers.get("Content-Length", "0"))
            raw = self.rfile.read(length)
            received.update(json.loads(raw.decode("utf-8")))
            resp = b"ok"
            self.send_response(200)
            self.send_header("Content-Length", str(len(resp)))
            self.end_headers()
            self.wfile.write(resp)
            done_event.set()

        def log_message(self, format, *args):
            pass

    server = http.server.HTTPServer(("127.0.0.1", 0), Handler)
    port = server.server_address[1]
    t = threading.Thread(target=server.serve_forever, daemon=True)
    t.start()

    try:
        with tempfile.TemporaryDirectory() as tmp_profile:
            proc = subprocess.run(
                [
                    str(EDGE_EXE),
                    "--headless=new",
                    "--disable-gpu-sandbox",
                    f"--user-data-dir={tmp_profile}",
                    "--dump-dom",
                    f"http://127.0.0.1:{port}/export.html",
                ],
                capture_output=True,
                text=True,
                timeout=30,
            )
            if not done_event.wait(timeout=10) or len(received) < 7:
                raise RuntimeError(f"Edge canvas export incomplete (keys={list(received.keys())}, rc={proc.returncode}, err={proc.stderr[:400]})")
    finally:
        server.shutdown()
        server.server_close()

    # Save 6 individual petals (512x512 RGBA)
    for i in range(6):
        data = base64.b64decode(received[f"petal_{i}"])
        p_out = combat_dir / f"lily_energy_petal_{i}.png"
        p_out.write_bytes(data)
        print(f"Saved {p_out} ({len(data)} bytes)")

    # Save high-res card energy icon (148x148 = 2x of 74x74 vanilla) and inline text icon (40x40)
    full_img = Image.open(io.BytesIO(base64.b64decode(received["full_card"]))).convert("RGBA")
    card_icon = full_img.resize((148, 148), Image.Resampling.LANCZOS)
    text_icon = full_img.resize((40, 40), Image.Resampling.LANCZOS)
    card_icon.save(cards_dir / "lily_energy_icon.png", format="PNG")
    text_icon.save(cards_dir / "lily_energy_icon_text.png", format="PNG")
    print(f"Saved {cards_dir / 'lily_energy_icon.png'} (148x148) & {cards_dir / 'lily_energy_icon_text.png'} (40x40)")

    # Build frosted orb backdrop behind combat flower counter
    build_orb_backdrop(combat_dir / "lily_energy_orb_bg.png", 256)
    print(f"Saved {combat_dir / 'lily_energy_orb_bg.png'} (256x256)")


if __name__ == "__main__":
    main()
