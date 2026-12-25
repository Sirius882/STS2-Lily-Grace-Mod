"""Stage only lily.png from an MCP --tiles export, keeping the existing Spine layout."""
import argparse
from io import BytesIO
import json
from pathlib import Path
import sys
from zipfile import ZipFile

import numpy as np
from PIL import Image

ROOT = Path(__file__).resolve().parents[2]
ENGINE = ROOT.parents[2] / 'lily/animations/lily'
LIDS = {f'lid_{i}' for i in range(1, 9)}
sys.path.insert(0, str(ROOT.parent))
from export_lily_openbone import read_atlas


def check_pixels(png, regions, images):
    changed = []
    with Image.open(ENGINE / 'lily.png') as old, Image.open(BytesIO(png)) as new:
        if old.size != new.size or old.mode != 'RGBA' or new.mode != 'RGBA':
            raise ValueError('Expected two matching RGBA pages')
        for r in regions:
            name = images[r['image']]['name']
            x, y, w, h = (r[k] for k in ('x', 'y', 'width', 'height'))
            if not (0 <= x < x + w <= new.width and 0 <= y < y + h <= new.height):
                raise ValueError(f'Out-of-bounds region {name}')
            box = x, y, x + w, y + h
            tile = new.crop(box)
            # Compare all four channels, including bleed RGB under zero alpha.
            if old.crop(box).tobytes() != tile.tobytes():
                if name not in LIDS:
                    raise ValueError(f'Unexpected pixel changes in {name}')
                changed.append(name)
            if name in LIDS:
                with Image.open(ROOT / 'textures/atelier' / f'{name}.png') as source:
                    if tile.size != (392, 156) or tile.size != source.size:
                        raise ValueError(f'Unexpected lid dimensions in {name}')
                    a = np.asarray(source.convert('RGBA'))
                b = np.asarray(tile)
                # OpenBone bleeds color into transparent areas. Check alpha everywhere
                # and RGB on opaque pixels, as in verify_atlas.py.
                opaque = a[:, :, 3] == 255
                if not np.array_equal(a[:, :, 3], b[:, :, 3]) or not np.array_equal(a[opaque], b[opaque]):
                    raise ValueError(f'Atlas does not match the lid artwork in {name}')
    return sorted(changed)


def stage(archive, output):
    dest = output / 'lily.png'
    if output.resolve() == ENGINE.resolve() or (dest.exists() and dest.samefile(ENGINE / 'lily.png')):
        raise ValueError('Use a separate staging directory')
    with ZipFile(archive) as bundle:
        (metadata,) = [n for n in bundle.namelist() if n.endswith('.json')]
        packed = json.loads(bundle.read(metadata))
    if packed.get('animations') or packed.get('stateMachines'):
        raise ValueError('Expected a small --tiles archive without animation tracks')
    images = {im['id']: im for im in packed['images']}
    names = {im['name'] for im in images.values()}
    regions = packed['atlas']['regions']
    if not (len(regions) == len(packed['images']) == len(names) == len(images) == 97
            and LIDS <= names and {r['image'] for r in regions} == set(images)):
        raise ValueError('Expected 97 unique regions, including eight lids')
    layout, pages = read_atlas(archive, images)
    if set(pages) != {'lily.png'} or layout.encode('utf-8') != (ENGINE / 'lily.atlas').read_bytes():
        raise ValueError('Atlas layout changed relative to the current Spine project')
    changed = check_pixels(pages['lily.png'], regions, images)
    output.mkdir(parents=True, exist_ok=True)
    dest.write_bytes(pages['lily.png'])
    print('Atlas identical, 89 non-lid regions byte-identical, 8 lids verified.')
    print('Changed regions:', ', '.join(changed) or 'none')
    print('Staged', dest)


if __name__ == '__main__':
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('archive', type=Path)
    parser.add_argument('output', type=Path)
    args = parser.parse_args()
    stage(args.archive, args.output)
