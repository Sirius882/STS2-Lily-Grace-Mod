"""Pack the standalone Lily Atlas HTML into myModresources/lily/lily_atlas.html.

Refreshes 策划/莉莉/莉莉体系交互图谱.html via its build script when available,
strips dev-only relative workspace links from excerpts so every view works
cleanly from any player's mod folder, verifies zero external runtime dependencies,
and writes myModresources/lily/lily_atlas.html.
"""
import argparse
import json
import os
import re
import subprocess
import sys
import tempfile
from pathlib import Path


LILY_ROOT = Path(__file__).resolve().parents[1]
WORKSPACE = LILY_ROOT.parents[1]
ATLAS_DIR = WORKSPACE / "策划" / "莉莉"
ATLAS_BUILD = ATLAS_DIR / "莉莉体系交互图谱工程" / "build.py"
ATLAS_SOURCE_HTML = ATLAS_DIR / "莉莉体系交互图谱.html"
OUTPUT_HTML = LILY_ROOT / "lily_atlas.html"

DATA_PATTERN = re.compile(
    r'(<script\s+type="application/json"\s+id="atlas-data">)(.*?)(</script>)',
    re.DOTALL,
)


def strip_workspace_hrefs(html: str) -> str:
    match = DATA_PATTERN.search(html)
    if not match:
        raise ValueError("Could not locate <script id=\"atlas-data\"> in Atlas HTML")

    model = json.loads(match.group(2))
    excerpts = model.get("excerpts")
    if isinstance(excerpts, dict):
        for entry in excerpts.values():
            if isinstance(entry, dict):
                entry.pop("href", None)

    encoded = json.dumps(model, ensure_ascii=False, separators=(",", ":"))
    encoded = (
        encoded.replace("<", "\\u003c")
        .replace("\u2028", "\\u2028")
        .replace("\u2029", "\\u2029")
    )
    return html[: match.start(2)] + encoded + html[match.end(2) :]


def verify_standalone(html: str) -> None:
    non_data_refs = []
    for attr in ("src", "href"):
        for val in re.findall(rf'{attr}=["\']([^"\']+)["\']', html):
            if not val.startswith(("data:", "#")):
                non_data_refs.append((attr, val))
    for val in re.findall(r"url\(([^)]+)\)", html):
        cleaned = val.strip().strip("\"'")
        if not cleaned.startswith(("data:", "#")):
            non_data_refs.append(("css-url", cleaned))
    if non_data_refs:
        raise ValueError(f"Atlas HTML still contains external references: {non_data_refs[:5]}")

    if re.search(r"\bfetch\s*\(", html) or "XMLHttpRequest" in html:
        raise ValueError("Atlas HTML contains network fetch/XHR calls")

    if 'id="atlas-data"' not in html:
        raise ValueError("Atlas HTML is missing #atlas-data payload")


def write_if_changed(target: Path, payload: bytes) -> bool:
    if target.is_file() and target.read_bytes() == payload:
        return False

    scratch = WORKSPACE / ".cache"
    scratch.mkdir(parents=True, exist_ok=True)
    pending = None
    try:
        with tempfile.NamedTemporaryFile(
            dir=scratch, prefix="lily-atlas-mod-", suffix=".html", delete=False
        ) as handle:
            pending = Path(handle.name)
            handle.write(payload)
        os.replace(pending, target)
    finally:
        if pending is not None:
            pending.unlink(missing_ok=True)
    return True


def main() -> int:
    parser = argparse.ArgumentParser()
    parser.add_argument(
        "--if-source-present",
        action="store_true",
        help="Do not fail when design source HTML is absent if output already exists.",
    )
    args = parser.parse_args()

    if ATLAS_BUILD.is_file():
        subprocess.run([sys.executable, str(ATLAS_BUILD)], check=True)
    elif not ATLAS_SOURCE_HTML.is_file():
        if args.if_source_present and OUTPUT_HTML.is_file():
            print(f"Using existing standalone Atlas HTML: {OUTPUT_HTML}")
            return 0
        raise FileNotFoundError(f"Atlas HTML source not found: {ATLAS_SOURCE_HTML}")

    raw_html = ATLAS_SOURCE_HTML.read_text(encoding="utf-8")
    standalone_html = strip_workspace_hrefs(raw_html)
    verify_standalone(standalone_html)

    payload = standalone_html.encode("utf-8")
    changed = write_if_changed(OUTPUT_HTML, payload)
    status = "Updated" if changed else "Up to date"
    print(f"{status}: {OUTPUT_HTML} ({len(payload):,} bytes)")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
