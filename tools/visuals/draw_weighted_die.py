"""Paint Lily's lead-weighted d20 master with Pillow, NumPy and OpenCV."""
from pathlib import Path
import math

import cv2
import numpy as np
from PIL import Image, ImageColor, ImageDraw, ImageFont


ART = Path(__file__).resolve().parents[4] / "artResources/Lily/relics"
SIZE = 1024
INK = "#211529"
# Visible vertices of a projected icosahedron in clockwise order, then the 20 face.
N, NE, SE, S, SW, NW = np.float32([
    (459, 57), (903, 182), (946, 656), (605, 967), (175, 777), (78, 308)])
A, B, C = np.float32([(480, 122), (262, 678), (856, 585)])


def rgb(color):
    return ImageColor.getrgb(color)


def tint(canvas, mask, colors, start, end):
    """Draw a multi-stop gradient across a masked part of the painting."""
    box = mask.getbbox()
    if not box:
        return
    x, y, w, h = box
    yy, xx = np.ogrid[y:h, x:w]
    dx, dy = np.subtract(end, start)
    t = ((xx - start[0]) * dx + (yy - start[1]) * dy) / (dx * dx + dy * dy)
    stops = np.linspace(0, 1, len(colors))
    gradient = np.stack([np.interp(t, stops, ch) for ch in zip(*map(rgb, colors))], axis=2)
    canvas.paste(Image.fromarray(gradient.astype("uint8")), box, mask.crop(box))


def polygon(canvas, points, colors, start=None, end=None, edge=None, width=1):
    vertices = [tuple(map(float, p)) for p in points]
    if isinstance(colors, str):
        ImageDraw.Draw(canvas).polygon(vertices, colors)
    else:
        mask = Image.new("L", canvas.size)
        ImageDraw.Draw(mask).polygon(vertices, 255)
        tint(canvas, mask, colors, start, end)
    if edge:
        ImageDraw.Draw(canvas).line(vertices + vertices[:1], edge, width, joint="curve")


def face(canvas, tip, left, right, palette, light):
    tri = np.array([tip, left, right])
    mid = tri.mean(axis=0)
    # Each bevel has a bright lip and a shaded inner wall.
    polygon(canvas, tri, ["#fff6ce", "#c3915e", "#ffedb2", "#704449"],
            left, right, INK, 9)
    for i, j in ((0, 1), (1, 2), (2, 0)):
        p, q = tri[i], tri[j]
        bevel = ["#82524a", "#ffe3a3", "#fffce6", "#a26b4c", "#ffdfa0"]
        if (p + q - 2 * mid) @ [-.6, -.8] < 0:
            bevel = ["#8c5953", "#ffdc96", "#b4774e", "#5b3946"]
        polygon(canvas, [p, q, q + .13*(mid-q), p + .13*(mid-p)], bevel, p, q)
    inner = mid + .90 * (tri - mid)
    polygon(canvas, inner, palette, light, right*.35 + left*.65, "#2b1836", 7)
    # A broken band of reflected light and a narrow glint along the edge.
    p, q, r = inner
    sheen = Image.new("RGBA", canvas.size)
    polygon(sheen, [p, p*.55+q*.45, p*.38+q*.17+r*.45, p*.44+r*.56], "#ffe6ff24")
    polygon(sheen, [p*.46+q*.54, p*.40+q*.60, p*.34+r*.66, p*.40+r*.60], "#dce9ff19")
    canvas.alpha_composite(sheen)
    polygon(canvas, [p, p*.6+q*.37+r*.03, q], "#fff0d9")
    polygon(canvas, [q, q*.58+r*.40+p*.02, r], "#c693ab")


def engraving(canvas, text, center, horizontal, vertical, primary=False):
    """Project an engraved numeral onto the face, including the bevel and recess."""
    font = ImageFont.truetype("palab.ttf", 430)
    stamp = Image.new("L", (900, 640))
    ImageDraw.Draw(stamp).text((450, 320), text, 255, font=font, anchor="mm", stroke_width=4)
    stamp = stamp.crop(stamp.getbbox())
    x = np.array(horizontal)
    y = np.array(vertical)
    xy = np.float32([center - x/2 - y/2, center + x/2 - y/2, center - x/2 + y/2])
    transform = cv2.getAffineTransform(np.float32([(0, 0), (stamp.width, 0), (0, stamp.height)]), xy)
    mask = cv2.warpAffine(np.asarray(stamp), transform, canvas.size, flags=cv2.INTER_CUBIC)
    depth = 9 if primary else 5
    rim = cv2.dilate(mask, cv2.getStructuringElement(cv2.MORPH_ELLIPSE, (depth*2+1,)*2))
    canvas.paste("#180f26", (0, depth//2), Image.fromarray(rim))
    canvas.paste("#aa633b", (0, depth//2), Image.fromarray(mask))
    gold = ["#ffda80", "#ffffed", "#fff2b1", "#e89a45", "#fff0a3"]
    tint(canvas, Image.fromarray(mask), gold, center - y/2, center + y/2)
    shine = cv2.subtract(mask, np.roll(mask, (depth//2, depth//3), axis=(0, 1)))
    canvas.paste("#fffde1", (0, 0), Image.fromarray(shine))


def plug(canvas, center, radius):
    # Lead poured into a gold ferrule at one end of the die.
    x, y = center
    for scale, colors in (
        (1, [INK, "#291c30"]),
        (.90, ["#fffdcf", "#d48e42", "#6b3740", "#fcc76a", "#fff4c9"]),
        (.72, ["#322239", "#0d0e27"]),
        (.60, ["#faf9ff", "#bfcee6", "#657091", "#2b2342", "#a4c3da"]),
    ):
        mask = Image.new("L", canvas.size)
        r = radius * scale
        ImageDraw.Draw(mask).ellipse((x-r, y-r, x+r, y+r), 255)
        tint(canvas, mask, colors, (x-r*.45, y-r*.81), (x+r*.45, y+r*.81))
    ImageDraw.Draw(canvas).arc((x-r, y-r, x+r, y+r), 181, 297, "#ffffef", 3)


def glint(canvas, center, rx, ry):
    p = np.float32(center)
    star = [p + np.array([math.cos(a*math.pi/4)*rx, math.sin(a*math.pi/4)*ry])
            * (.18 if a % 2 else 1) for a in range(8)]
    polygon(canvas, star, "#fffbe1")


def draw():
    canvas = Image.new("RGBA", (SIZE, SIZE))
    hull = [N, NE, SE, S, SW, NW]
    polygon(canvas, hull, "#2e1a36", edge=INK, width=22)
    # The six foreshortened planes are exposed pewter with reflected violet light.
    for i, (p, q, r) in enumerate(zip(hull, hull[1:] + hull[:1], (A, C, C, B, B, A))):
        metal = (["#f7eeff", "#8992b4", "#e7daec", "#655776", "#44365b"] if i in (0, 4, 5)
                 else ["#ab9bb5", "#5b517b", "#2a2040", "#54497a", "#a7bcd7"])
        polygon(canvas, [p, q, r], metal, p, q, INK, 8)
        polygon(canvas, [p, q, q*.72 + .20*p + .08*r], "#fff2cd")
        polygon(canvas, [r, .33*q+.67*r, .34*q+.61*r+.05*p], "#ffdb92")
        polygon(canvas, [.79*p+.21*q, .73*p+.27*q, .49*p+.51*r, .61*p+.39*r],
                ["#fbf2ff", "#acacca", "#65567c"], p, r)
        polygon(canvas, [.69*p+.31*q, .68*p+.32*q, .36*p+.64*r], "#d7d0ed")
    face(canvas, NW, B, A, ["#decffa", "#a496ce", "#72569b", "#483057", "#271f40"], NW)
    face(canvas, NE, A, C, ["#b9c9e7", "#746997", "#514373", "#36284d", "#281934"], NE)
    face(canvas, S, C, B, ["#61557d", "#382851", "#211e3c", "#442d5e", "#896aaa"], S)
    face(canvas, A, B, C, ["#9286c1", "#5c458e", "#342456", "#291d45", "#57438d"], A)
    engraving(canvas, "2", np.array([265, 370]), (51, -127), (93, 45))
    engraving(canvas, "8", np.array([754, 307]), (87, 103), (-93, 72))
    engraving(canvas, "14", np.array([568, 727]), (-188, 28), (-13, -104))
    engraving(canvas, "20", np.array([542, 501]), (303, -48), (26, 173), True)
    # Gold spear-shaped leaf above the numeral, matching the clasps on the lilies.
    p = np.array([502, 280])
    u, v = np.array([.988, -.155]), np.array([.155, .988])
    for side in (1, -1):
        polygon(canvas, [p+u*side*10+v*33, p+u*side*42-v*5, p+u*side*40+v*17,
                         p+u*side*16+v*40], ["#fff5b3", "#b4693a"], p, p+v*42)
        polygon(canvas, [p-v*62, p+u*side*20, p+v*34],
                "#ffecab" if side < 0 else "#ce853c")
    for pos, r in ((B, 23), (A, 19), (C, 23), ((596, 855), 46)):
        plug(canvas, pos, r)
    for center, x, y in (((159, 263), 52, 69), ((482, 118), 24, 35),
                         ((779, 539), 24, 39), ((301, 679), 16, 26), ((577, 838), 21, 25)):
        glint(canvas, center, x, y)
    # Subtle grain breaks up long smooth gradients at compendium size.
    data = np.asarray(canvas).copy()
    noise = np.random.default_rng(20).normal(0, 2.3, (SIZE, SIZE, 1))
    data[:, :, :3] = np.clip(data[:, :, :3] + noise, 0, 255)
    data[data[:, :, 3] == 0] = 0
    return Image.fromarray(data)


if __name__ == "__main__":
    draw().save(ART / "灌铅二十面骰.png")
