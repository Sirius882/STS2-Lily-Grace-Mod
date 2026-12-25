"""Pack Lily's exported Spine 4.2 JSON into a native .skel for the game.

Usage: python -B pack_spine_binary.py lily.spine-json lily.skel

Keep the JSON for authoring and verification. This writer targets the features
emitted by export_lily_openbone.py. It never resamples or simplifies timelines.
"""

import argparse
import json
from pathlib import Path
from struct import pack


BONE_TRACKS = {'rotate': 0, 'translatex': 2, 'translatey': 3,
               'scalex': 5, 'scaley': 6, 'shearx': 8, 'sheary': 9}
SLOT_TRACKS = {'attachment': 0, 'rgba': 1}
BLENDS = ('normal', 'additive', 'multiply', 'screen')
INHERIT = ('normal', 'onlyTranslation', 'noRotationOrReflection', 'noScale', 'noScaleOrReflection')


def check_fields(obj, allowed):
    extra = obj.keys() - allowed.split()
    if extra:
        raise ValueError(f'Unsupported Spine fields: {sorted(extra)}')


def indices(items):
    names = {item['name']: index for index, item in enumerate(items)}
    if len(names) != len(items):
        raise ValueError('Duplicate names in skeleton')
    return names


class Writer:
    def __init__(self):
        self.data = bytearray()
        self.strings = {}

    def uint(self, value):
        if not isinstance(value, int) or not 0 <= value <= 0xffffffff:
            raise ValueError(f'Invalid unsigned integer: {value}')
        while value >= 128:
            self.data.append((value & 127) | 128)
            value >>= 7
        self.data.append(value)

    def text(self, value):
        if value is None:
            self.uint(0)
        else:
            raw = value.encode('utf-8')
            self.uint(len(raw) + 1)
            self.data.extend(raw)

    def ref(self, value):
        if value == '':
            raise ValueError('Empty name in Spine string table')
        self.uint(0 if value is None else self.strings.setdefault(value, len(self.strings) + 1))

    def floats(self, *values):
        self.data.extend(pack(f'>{len(values)}f', *values))

    def rgba(self, color):
        pixel = bytes.fromhex(color)
        if len(pixel) != 4:
            raise ValueError(f'Expected RGBA8888, got {color!r}')
        self.data.extend(pixel)

    def skeleton(self, doc):
        check_fields(doc, 'skeleton bones slots skins events animations')
        meta = doc['skeleton']
        check_fields(meta, 'spine x y width height referenceScale fps images audio')
        if not meta['spine'].startswith('4.2.'):
            raise ValueError('Expected a Spine 4.2 skeleton')
        if [s['name'] for s in doc['skins']] != ['default']:
            raise ValueError('Lily requires one default skin')
        self.bones = indices(doc['bones'])
        self.slots = indices(doc['slots'])
        self.events = doc.get('events', {})
        self.event_ids = {name: i for i, name in enumerate(self.events)}
        self.setup(doc)
        self.uint(len(self.events))
        for name, event in self.events.items():
            check_fields(event, 'int float string')
            self.text(name)
            self.event_values(event, {})
            self.text(None)  # No embedded event audio.
        self.uint(len(doc['animations']))
        for name, clip in doc['animations'].items():
            self.text(name)
            self.animation(clip)

        # References are assigned on first use. Prefix the completed string
        # table now, avoiding another pass through millions of keyframes.
        body = self.data
        self.data = bytearray(8)  # No editor export hash.
        self.text(meta['spine'])
        self.floats(meta.get('x', 0), meta.get('y', 0), meta['width'], meta['height'],
                    meta.get('referenceScale', 100))
        self.data.append(1)  # Include nonessential fields for FPS and mesh dimensions.
        self.floats(meta['fps'])
        self.text(meta.get('images'))
        self.text(meta.get('audio'))
        self.uint(len(self.strings))
        for name in self.strings:
            self.text(name)
        self.data.extend(body)
        return self.data

    def setup(self, doc):
        self.uint(len(self.bones))
        for i, b in enumerate(doc['bones']):
            check_fields(b, 'name parent rotation x y scaleX scaleY shearX shearY length inherit skin color')
            self.text(b['name'])
            if i:
                parent = self.bones[b['parent']]
                if parent >= i:
                    raise ValueError('Parent must precede its child')
                self.uint(parent)
            elif b.get('parent') is not None:
                raise ValueError('Root bone must have no parent')
            self.floats(b.get('rotation', 0), b.get('x', 0), b.get('y', 0),
                        b.get('scaleX', 1), b.get('scaleY', 1),
                        b.get('shearX', 0), b.get('shearY', 0), b.get('length', 0))
            self.data.append(INHERIT.index(b.get('inherit', 'normal')))
            self.data.append(b.get('skin', False))
            self.rgba(b.get('color', '00000000'))
            self.text(None)  # Editor icon.
            self.data.append(0)  # Match the JSON reader's editor bone visibility.
        self.uint(len(self.slots))
        for s in doc['slots']:
            check_fields(s, 'name bone color dark attachment blend visible')
            self.text(s['name'])
            self.uint(self.bones[s['bone']])
            self.rgba(s.get('color', 'ffffffff'))
            self.rgba('00' + s['dark'] if 'dark' in s else 'ffffffff')
            self.ref(s.get('attachment'))
            self.uint(BLENDS.index(s.get('blend', 'normal')))
            self.data.append(s.get('visible', True))
        self.data.extend(bytes(4))  # No IK, transform, path, or physics constraints.
        skin = doc['skins'][0]
        check_fields(skin, 'name attachments')
        self.uint(len(skin['attachments']))
        for slot, entries in skin['attachments'].items():
            self.uint(self.slots[slot])
            self.uint(len(entries))
            for name, entry in entries.items():
                self.ref(name)
                self.attachment(name, entry)
        self.uint(0)  # Additional skins.

    def attachment(self, name, a):
        kind = a.get('type', 'region')
        if kind == 'clipping':
            check_fields(a, 'type end vertexCount vertices color')
            if len(a['vertices']) != 2 * a['vertexCount']:
                raise ValueError('Expected unweighted clipping vertices')
            self.data.append(6)
            self.uint(self.slots[a['end']])
            self.uint(a['vertexCount'])
            self.floats(*a['vertices'])
            self.rgba(a.get('color', '3a3aceff'))
            return

        common = 'type path color width height '
        # Bit 7 marks rotation on regions and bone weights on meshes.
        if kind == 'region':
            check_fields(a, common + 'x y scaleX scaleY rotation')
            flags = 128 if 'rotation' in a else 0
        elif kind == 'mesh':
            check_fields(a, common + 'hull uvs vertices triangles edges')
            flags = 2 | (128 if len(a['vertices']) != len(a['uvs']) else 0)
        else:
            raise ValueError(f'Unsupported attachment: {kind}')
        flags |= (16 if 'path' in a else 0) | (32 if 'color' in a else 0)
        self.data.append(flags)
        if 'path' in a:
            self.ref(a['path'])
        if 'color' in a:
            self.rgba(a['color'])
        if kind == 'region':
            if 'rotation' in a:
                self.floats(a['rotation'])
            self.floats(a.get('x', 0), a.get('y', 0), a.get('scaleX', 1), a.get('scaleY', 1))
        else:
            # Spine 4.2 derives the triangle count from the hull and vertex count.
            uvs = a['uvs']
            if len(uvs) % 2 or len(a['triangles']) != 3 * (len(uvs) - a['hull'] - 2):
                raise ValueError(f'Invalid mesh topology for {name}')
            self.uint(a['hull'])
            count = len(uvs) // 2
            self.uint(count)
            if flags & 128:
                values = iter(a['vertices'])
                for _ in range(count):
                    influences = next(values)
                    self.uint(influences)
                    for _ in range(influences):
                        bone = next(values)
                        if bone >= len(self.bones):
                            raise ValueError(f'Unknown bone in mesh {name}')
                        self.uint(bone)
                        self.floats(next(values), next(values), next(values))
                if next(values, None) is not None:
                    raise ValueError(f'Extra vertex data in mesh {name}')
            else:
                self.floats(*a['vertices'])
            self.floats(*uvs)
            for index in a['triangles']:
                if index >= count:
                    raise ValueError(f'Invalid triangle in mesh {name}')
                self.uint(index)
            edges = a.get('edges', [])
            self.uint(len(edges))
            for edge in edges:
                self.uint(edge)
        self.floats(a['width'], a['height'])

    def event_values(self, event, defaults):
        value = event.get('int', defaults.get('int', 0))
        self.uint((value << 1) ^ (value >> 31))
        self.floats(event.get('float', defaults.get('float', 0)))
        self.text(event.get('string', defaults.get('string', '')))

    def animation(self, clip):
        check_fields(clip, 'slots bones events')
        groups = [(clip.get('slots', {}), self.slots, SLOT_TRACKS),
                  (clip.get('bones', {}), self.bones, BONE_TRACKS)]
        events = clip.get('events', [])
        self.uint(sum(len(tracks) for owners, _, _ in groups for tracks in owners.values()) + bool(events))
        for owners, lookup, kinds in groups:
            self.uint(len(owners))
            for owner, tracks in owners.items():
                self.uint(lookup[owner])
                self.uint(len(tracks))
                for prop, keys in tracks.items():
                    if not keys:
                        raise ValueError(f'Empty {owner}.{prop} timeline')
                    self.data.append(kinds[prop])
                    self.uint(len(keys))
                    if prop == 'attachment':
                        for key in keys:
                            check_fields(key, 'time name')
                            self.floats(key['time'])
                            self.ref(key.get('name'))
                    else:
                        self.curved_track(keys, prop == 'rgba')
        self.data.extend(bytes(6))  # Four constraint groups, deform, draw order.
        self.uint(len(events))
        for event in events:
            check_fields(event, 'time name int float string')
            self.floats(event['time'])
            self.uint(self.event_ids[event['name']])
            self.event_values(event, self.events[event['name']])

    def curved_track(self, keys, rgba):
        channels = 4 if rgba else 1
        self.uint(channels * sum(isinstance(k.get('curve'), list) for k in keys))
        # A curve lives on the left key in JSON, after the right key in binary.
        for i, key in enumerate(keys):
            if rgba:
                self.floats(key['time'])
                self.rgba(key['color'])
            else:
                self.data.extend(pack('>ff', key['time'], key['value']))
            if i:
                curve = keys[i - 1].get('curve', 'linear')
                if curve == 'linear':
                    self.data.append(0)
                elif curve == 'stepped':
                    self.data.append(1)
                elif isinstance(curve, list) and len(curve) == 4 * channels:
                    self.data.append(2)
                    self.floats(*curve)
                else:
                    raise ValueError(f'Invalid Spine curve: {curve!r}')
        if 'curve' in keys[-1]:
            raise ValueError('Unexpected curve after the final keyframe')


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('source', type=Path)
    parser.add_argument('output', type=Path)
    args = parser.parse_args()
    if args.output.suffix != '.skel' or args.source.resolve() == args.output.resolve():
        parser.error('Specify a separate .skel output path')
    with args.source.open(encoding='utf-8') as stream:
        doc = json.load(stream)
    data = Writer().skeleton(doc)
    args.output.parent.mkdir(parents=True, exist_ok=True)
    args.output.write_bytes(data)
    print(f"Packed {len(doc['animations'])} animations into {args.output} ({len(data):,} bytes)")


if __name__ == '__main__':
    main()
