"""Export Lily relic art to Godot. Run draw_weighted_die.py to repaint the d20."""
from pathlib import Path

import cv2
import numpy as np
from PIL import Image, ImageFilter


MOD = Path(__file__).resolve().parents[2]
ART = MOD.parents[1] / "artResources/Lily/relics"
DEST = MOD / "lily/images/relics"
# Master filename and longest visible side in a 128 px icon.
RELICS = {
    "withered_lily": ("凋零的百合", 114),
    "lily_in_full_bloom": ("盛放的百合", 116),
    "perfume_blending_bottle": ("调香瓶", 116),
    "requiem": ("Requiem", 118),
    "atlas_cedar": ("大西洋雪松", 116),
    "lead_weighted_20_sided_die": ("灌铅二十面骰", 108),
    "perfumers_notes": ("调香手记", 116),
    "white_veil": ("白色头纱", 118),
    "black_veil": ("黑色头纱", 118),
}


def light_cedar(image):
    # Point the heart upward and away from the inventory counter. Retain the
    # original wood grain and let the small needles catch light against a dark UI.
    image = image.rotate(-20, resample=Image.Resampling.BICUBIC, expand=True)
    data = np.asarray(image, dtype=np.float32) / 255
    rgb, alpha = data[:, :, :3], data[:, :, 3]
    color = rgb ** .78 * 1.19
    gray = (color @ np.float32([.299, .587, .114]))[:, :, None]
    color = gray + (color - gray) * 1.42
    color += np.float32([0, .045, .075]) * (rgb[:, :, 1:2] > rgb[:, :, 0:1])
    dy, dx = np.gradient(cv2.GaussianBlur(alpha, (0, 0), 1.75))
    rim = np.clip((.8 * dx + dy) * 5, 0, 1)
    color += rim[:, :, None] * np.float32([.82, .74, .5])
    rgba = np.dstack((color, alpha ** .73))
    return Image.fromarray(np.uint8(np.clip(rgba, 0, 1) * 255 + .5))


def icon(source, side, scale):
    size = 128 * scale
    factor = side * scale / max(source.size)
    dims = tuple(round(v * factor) for v in source.size)
    art = source.resize(dims, Image.Resampling.LANCZOS)
    if scale == 1:
        # Preserve the antialiased edge when sharpening interior details.
        sharp = art.convert("RGB").filter(ImageFilter.UnsharpMask(.9, 50, 3))
        sharp.putalpha(art.getchannel("A"))
        art = sharp
    square = Image.new("RGBA", (size, size))
    square.paste(art, ((size-art.width)//2, (size-art.height)//2))
    return square


def outline(small):
    # Match LilyMonsterIconCache.BuildDilatedOutline, used by captured enemies.
    y, x = np.ogrid[-3:4, -3:4]
    kernel = np.uint8(x*x + y*y <= 9)
    alpha = cv2.dilate(np.asarray(small.getchannel("A")), kernel)
    mask = np.uint8(np.where(alpha > 2, alpha * .9, 0))
    rgba = Image.new("RGBA", small.size, "white")
    rgba.putalpha(Image.fromarray(mask))
    return rgba


def main():
    (DEST / "big").mkdir(exist_ok=True, parents=True)
    for key, (name, side) in RELICS.items():
        with Image.open(ART / f"{name}.png") as file:
            source = file.convert("RGBA")
        if key == "atlas_cedar":
            source = light_cedar(source)
        source = source.crop(source.getbbox())
        small = icon(source, side, 1)
        small.save(DEST / f"{key}.png")
        outline(small).save(DEST / f"{key}_outline.png")
        icon(source, side, 2).save(DEST / "big" / f"{key}.png")


if __name__ == "__main__":
    main()
