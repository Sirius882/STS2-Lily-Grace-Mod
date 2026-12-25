"""Convert Lily's OpenBone project and MCP atlas ZIP to the game's Spine 4.2 resources.

Create the ZIP with OpenBone export_file (atlas, binary off, scale 1, PNG,
rotation, trimming, and polygons off). Pass that ZIP as the first argument.
"""

import argparse
import json
from pathlib import Path
from zipfile import ZipFile


BONE_DEFAULTS = {
    'x': 0, 'y': 0, 'rotation': 0, 'scaleX': 1, 'scaleY': 1,
    'shearX': 0, 'shearY': 0, 'length': 0, 'inherit': 'normal',
}
BONE_TIMELINES = {
    'x': 'translatex', 'y': 'translatey', 'rotation': 'rotate',
    'scaleX': 'scalex', 'scaleY': 'scaley', 'shearX': 'shearx', 'shearY': 'sheary',
}
REGION_DEFAULTS = {'x': 0, 'y': 0, 'rotation': 0, 'scaleX': 1, 'scaleY': 1}
EVENT_VALUE_FIELDS = ('int', 'float', 'string')
PNG_SIGNATURE = b'\x89PNG\r\n\x1a\n'


def nondefault(source, defaults):
    return {key: source[key] for key, default in defaults.items()
            if key in source and source[key] != default}


def color(value):
    """Use the same hex interpretation as OpenBone's parseHex."""
    channels = value.removeprefix('#')
    if len(channels) in (3, 4):
        channels = ''.join(channel * 2 for channel in channels)
    if len(channels) == 6:
        channels += 'ff'
    if len(channels) != 8:
        raise ValueError(f'Invalid OpenBone color {value!r}')
    int(channels, 16)
    return channels.lower()


def rgba_values(hex_color):
    return tuple(int(hex_color[index:index + 2], 16) / 255 for index in range(0, 8, 2))


def timed_keys(source_keys, encode, channels=None):
    """Spine curve handles are absolute seconds and absolute timeline values."""
    keys = [{'time': key['time'], **encode(key['value'])} for key in source_keys]
    if keys[0]['time'] > 0:
        # OpenBone holds its first key before that key's time.
        keys.insert(0, {**keys[0], 'time': 0})
    if channels is None:
        return keys
    keyed = keys[-len(source_keys):]
    for source, left, right in zip(source_keys, keyed, keyed[1:]):
        curve = source.get('curve', 'linear')
        if curve == 'linear':
            continue
        if curve == 'stepped':
            left['curve'] = 'stepped'
            continue
        if not isinstance(curve, list) or len(curve) != 4:
            raise ValueError(f'Unsupported curve {curve!r}')
        cx1, cy1, cx2, cy2 = curve
        span = right['time'] - left['time']
        t1 = left['time'] + span * cx1
        t2 = left['time'] + span * cx2
        handles = []
        for start, end in zip(channels(left), channels(right), strict=True):
            handles.extend((t1, start + (end - start) * cy1,
                            t2, start + (end - start) * cy2))
        left['curve'] = handles
    return keys


def event_values(event):
    return {name: event[name] for name in EVENT_VALUE_FIELDS if name in event}


def convert_animation(animation, bones_by_id, slots_by_id, events_by_id):
    if animation.get('audio'):
        raise ValueError(f"{animation['name']}: audio tracks need explicit conversion")
    result = {}
    timelines = []
    for timeline in animation['timelines']:
        if not timeline['keys']:
            continue
        target, target_id, prop = (timeline[name] for name in ('target', 'id', 'property'))
        source_keys = timeline['keys']
        if target == 'bone' and prop in BONE_TIMELINES:
            bone = bones_by_id[target_id]
            setup = bone.get(prop, BONE_DEFAULTS[prop])
            if prop.startswith('scale'):
                if setup == 0:
                    raise ValueError(f"{bone['name']}.{prop}: a zero setup scale has no relative ratio")
                encode = lambda value: {'value': value / setup}
            else:
                encode = lambda value: {'value': value - setup}
            keys = timed_keys(source_keys, encode, lambda key: (key['value'],))
            group, owner, name = 'bones', bone['name'], BONE_TIMELINES[prop]
        elif target == 'slot' and prop == 'attachment':
            # An absent name is the 4.2 encoding of a null attachment.
            keys = timed_keys(source_keys, lambda value: {'name': value} if value is not None else {})
            group, owner, name = 'slots', slots_by_id[target_id]['name'], 'attachment'
        elif target == 'slot' and prop == 'color':
            keys = timed_keys(source_keys, lambda value: {'color': color(value)},
                              lambda key: rgba_values(key['color']))
            group, owner, name = 'slots', slots_by_id[target_id]['name'], 'rgba'
        else:
            raise ValueError(f"{animation['name']}: unsupported timeline {target}.{prop}")
        result.setdefault(group, {}).setdefault(owner, {})[name] = keys
        timelines.append(keys)

    # Spine derives the clip length from its last key. Hold the latest value
    # through OpenBone's explicit duration when the authored keys finish earlier.
    event_keys = sorted(animation.get('events', []), key=lambda event: event['time'])
    if event_keys:
        result['events'] = [
            {'time': event['time'], 'name': events_by_id[event['event']]['name'], **event_values(event)}
            for event in event_keys
        ]
    duration = animation.get('duration', 0)
    last_timeline = max(timelines, key=lambda keys: keys[-1]['time'], default=[])
    last_time = max(last_timeline[-1]['time'] if last_timeline else 0,
                    event_keys[-1]['time'] if event_keys else 0)
    if duration and duration < last_time:
        raise ValueError(f"{animation['name']}: keys extend beyond its explicit duration")
    if duration > last_time and last_timeline:
        last_timeline.append({**last_timeline[-1], 'time': duration})
    elif duration > last_time:
        first_bone = next(iter(bones_by_id.values()))['name']
        result['bones'] = {first_bone: {'translatex': [{'time': duration, 'value': 0}]}}
    return result


def convert_attachment(attachment, image, bone_indices):
    result = {'path': image['name']}
    tint = color(attachment.get('color', '#fff'))
    if tint != 'ffffffff':
        result['color'] = tint
    kind = attachment['type']
    if kind == 'region':
        if attachment.get('skewX') or attachment.get('skewY'):
            raise ValueError(f"{attachment['name']}: skewed region cannot be represented in Spine")
        result.update(nondefault(attachment, REGION_DEFAULTS))
        result.update(width=attachment['width'], height=attachment['height'])
    elif kind == 'mesh':
        weights = attachment.get('weights')
        vertices = attachment['vertices']
        if weights:
            vertices = []
            if len(weights) * 2 != len(attachment['uvs']):
                raise ValueError(f"{attachment['name']}: vertex weights and UVs have different counts")
            for influences in weights:
                if not influences:
                    raise ValueError(f"{attachment['name']}: mesh vertex has no bone weights")
                vertices.append(len(influences))
                for influence in influences:
                    vertices.extend((bone_indices[influence['bone']], influence['x'],
                                     influence['y'], influence['weight']))
        # The two engines use the same y-up vertices and y-down image UVs.
        result.update(type='mesh', vertices=vertices, uvs=attachment['uvs'],
                      triangles=attachment['triangles'], hull=attachment['hull'],
                      width=image['width'], height=image['height'])
    else:
        raise ValueError(f"{attachment['name']}: unsupported attachment type {kind}")
    return result


def convert_skeleton(document, height):
    if document.get('format') != 'openbone' or document.get('version') != 1:
        raise ValueError('Expected an OpenBone v1 JSON project')
    rig = document['skeleton']
    for constraint in ('ik', 'transform', 'path', 'physics', 'sliders'):
        if rig.get(constraint):
            raise ValueError(f'Unsupported OpenBone {constraint} constraints')
    bones_by_id = {bone['id']: bone for bone in rig['bones']}
    bone_indices = {bone_id: index for index, bone_id in enumerate(bones_by_id)}
    slots_by_id = {slot['id']: slot for slot in rig['slots']}
    events_by_id = {event['id']: event for event in document.get('events', [])}
    if any(event.get('audio') for event in events_by_id.values()):
        raise ValueError('OpenBone event sound assets need explicit conversion')
    images_by_id = {image['id']: image for image in document['images']}
    bones = []
    for bone in rig['bones']:
        if bone.get('inherit') == 'noRotation':
            raise ValueError(f"{bone['name']}: OpenBone's noRotation inheritance needs baking")
        result = {'name': bone['name'], **nondefault(bone, BONE_DEFAULTS)}
        parent = bone.get('parent')
        if parent is not None:
            if bone_indices[parent] >= bone_indices[bone['id']]:
                raise ValueError(f"{bone['name']}: parent must precede its child")
            result['parent'] = bones_by_id[parent]['name']
        bones.append(result)

    slots = []
    for slot in rig['slots']:
        result = {'name': slot['name'], 'bone': bones_by_id[slot['bone']]['name']}
        if slot.get('attachment') is not None:
            result['attachment'] = slot['attachment']
        tint = color(slot.get('color', '#fff'))
        if tint != 'ffffffff':
            result['color'] = tint
        if slot.get('dark'):
            result['dark'] = color(slot['dark'])[:6]
        blend = slot.get('blend', 'normal')
        if blend != 'normal':
            result['blend'] = {'add': 'additive'}.get(blend, blend)
        slots.append(result)

    skins = []
    used_images = set()
    for skin in rig['skins']:
        skin_attachments = {}
        for slot_id, attachments in skin['attachments'].items():
            slot_attachments = {}
            for name, attachment in attachments.items():
                if attachment['type'] == 'clipping':
                    vertices = attachment['vertices']
                    if len(vertices) < 6 or len(vertices) % 2:
                        raise ValueError(f'{name}: clipping attachment needs at least three points')
                    clipping = {'type': 'clipping', 'vertexCount': len(vertices) // 2, 'vertices': vertices}
                    if attachment.get('end'):
                        clipping['end'] = slots_by_id[attachment['end']]['name']
                    slot_attachments[name] = clipping
                    continue
                if attachment['type'] not in ('mesh', 'region'):
                    raise ValueError(f"{name}: unsupported attachment type {attachment['type']}")
                image_id = attachment['image']
                used_images.add(image_id)
                slot_attachments[name] = convert_attachment(attachment, images_by_id[image_id], bone_indices)
            skin_attachments[slots_by_id[slot_id]['name']] = slot_attachments
        skins.append({'name': skin['name'], 'attachments': skin_attachments})

    if len({images_by_id[image_id]['name'] for image_id in used_images}) != len(used_images):
        raise ValueError('OpenBone image names must be unique for the Spine atlas')
    result = {
        'skeleton': {'spine': '4.2.00', 'width': document['width'], 'height': height,
                     'fps': document['fps']},
        'bones': bones, 'slots': slots, 'skins': skins,
        'animations': {animation['name']: convert_animation(animation, bones_by_id, slots_by_id, events_by_id)
                       for animation in document['animations'] if animation.get('export', True)},
    }
    if events_by_id:
        result['events'] = {event['name']: event_values(event) for event in events_by_id.values()}
    return result, {image_id: images_by_id[image_id] for image_id in used_images}


def read_atlas(zip_path, images):
    with ZipFile(zip_path) as bundle:
        json_names = [name for name in bundle.namelist() if name.endswith('.json')]
        if len(json_names) != 1:
            raise ValueError('Expected one JSON atlas variant. Export the MCP atlas with binary and scales disabled.')
        metadata_path = Path(json_names[0])
        metadata = json.loads(bundle.read(json_names[0]))
        atlas = metadata['atlas']
        if atlas.get('scale', 1) != 1 or atlas.get('polygons'):
            raise ValueError('Export the MCP atlas with scale 1 and polygons disabled')
        if (atlas.get('filterMin', 'linear'), atlas.get('filterMag', 'linear')) != ('linear', 'linear'):
            raise ValueError('Export the MCP atlas with linear minification and magnification')
        if (atlas.get('wrapX', 'clamp'), atlas.get('wrapY', 'clamp')) != ('clamp', 'clamp'):
            raise ValueError('Export the MCP atlas with clamp wrapping')

        packed_regions = {region['image']: region for region in atlas['regions']}
        page_names = {page['id']: index for index, page in enumerate(atlas['pages'])}
        regions_by_page = [[] for _ in atlas['pages']]
        for image_id, image in images.items():
            region = packed_regions[image_id]
            width, height = image['width'], image['height']
            actual_size = (region['width'], region['height'])
            original_size = (region['originalWidth'], region['originalHeight'])
            if (region.get('rotated') or region.get('empty') or region.get('offsetX')
                    or region.get('offsetY') or actual_size != original_size or actual_size != (width, height)):
                raise ValueError(f"{image['name']}: use an unrotated, untrimmed visible atlas region")
            if '\n' in image['name'] or ':' in image['name']:
                raise ValueError(f"Invalid Spine atlas region name {image['name']!r}")
            regions_by_page[page_names[region['page']]].append((image['name'], region))

        pages = {}
        page_sections = []
        for index, page in enumerate(atlas['pages']):
            filename = 'lily.png' if index == 0 else f'lily_{index + 1}.png'
            pixels = bundle.read((metadata_path.parent / page['src']).as_posix())
            if not pixels.startswith(PNG_SIGNATURE):
                raise ValueError(f"{page['src']}: expected an atlas PNG page")
            actual_size = (int.from_bytes(pixels[16:20], 'big'), int.from_bytes(pixels[20:24], 'big'))
            if actual_size != (page['width'], page['height']):
                raise ValueError(f"{page['src']}: packed page dimensions do not match metadata")
            pages[filename] = pixels
            entries = [filename, f"size:{page['width']},{page['height']}",
                       'format:RGBA8888', 'filter:Linear,Linear', 'repeat:none',
                       f"pma:{str(bool(atlas.get('premultipliedAlpha'))).lower()}"]
            for name, region in sorted(regions_by_page[index]):
                bounds = ','.join(str(region[key]) for key in ('x', 'y', 'width', 'height'))
                entries.extend((name, f'bounds:{bounds}'))
            page_sections.append('\n'.join(entries))
    return '\n\n'.join(page_sections) + '\n', pages


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    script_directory = Path(__file__).resolve().parent
    parser.add_argument('atlas_zip', type=Path, help='OpenBone MCP atlas ZIP')
    parser.add_argument('--project', type=Path, default=script_directory / 'lily_openbone/lily.obone')
    parser.add_argument('--output-dir', type=Path, default=script_directory.parents[1] / 'lily/animations/lily')
    parser.add_argument('--height', type=float, default=655)
    args = parser.parse_args()

    document = json.loads(args.project.read_text(encoding='utf-8'))
    skeleton, images = convert_skeleton(document, args.height)
    atlas, pages = read_atlas(args.atlas_zip, images)
    args.output_dir.mkdir(parents=True, exist_ok=True)
    for name, pixels in pages.items():
        (args.output_dir / name).write_bytes(pixels)
    (args.output_dir / 'lily.atlas').write_text(atlas, encoding='utf-8', newline='\n')
    (args.output_dir / 'lily.spine-json').write_text(
        json.dumps(skeleton, ensure_ascii=False, allow_nan=False, separators=(',', ':')) + '\n',
        encoding='utf-8', newline='\n')
    print(f"Exported {len(skeleton['animations'])} animations and {len(pages)} atlas pages to {args.output_dir}")


if __name__ == '__main__':
    main()
