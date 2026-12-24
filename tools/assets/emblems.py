"""Draws the patches on the clothes. Both signs are invented for this game and stand for nothing else. There is no writing on them."""
import math

import bpy
import numpy as np
from PIL import Image, ImageDraw

SIZE = 256


def _threads(picture, seed):
    """Embroidery: short slanted stitches and a thick border."""
    y, x = np.mgrid[0:SIZE, 0:SIZE]
    data = np.asarray(picture, float)
    lines = 0.86 + 0.16 * np.sin((x + y * (1 if seed else -1)) * 1.15) + np.random.default_rng(seed).normal(0, 0.03, (SIZE, SIZE))
    rim = np.minimum.reduce([x, y, SIZE - 1 - x, SIZE - 1 - y])
    edge = (rim < 13)[..., None]
    border = np.asarray(((92, 82, 62), (70, 78, 88))[seed], float) * (0.8 + 0.3 * (np.sin((x + y) * 1.4) > 0))[..., None]
    return np.where(edge, border, data * lines[..., None])


def fox():
    """Raiders: the head of a fox made of a few flat pieces, between two broken lines."""
    image = Image.new("RGB", (SIZE * 2, SIZE * 2), (52, 47, 38))
    draw = ImageDraw.Draw(image)

    def shape(points, tone):
        draw.polygon([(256 + x * 256, 266 + y * 256) for x, y in points], fill=tone)

    for side in (-1, 1):
        shape([(0, -0.18), (side * 0.52, -0.66), (side * 0.6, -0.02), (0, 0.62)], (168, 84, 42) if side < 0 else (142, 68, 34))
        shape([(side * 0.27, -0.33), (side * 0.47, -0.53), (side * 0.5, -0.17)], (58, 44, 36))
        shape([(side * 0.6, -0.02), (side * 0.16, 0.14), (0, 0.62)], (206, 192, 160))
        shape([(side * 0.36, -0.02), (side * 0.13, 0.07), (side * 0.3, 0.1)], (30, 26, 24))
        for i in range(3):
            draw.line([(256 + side * 215, 330 + i * 34), (256 + side * (150 - i * 26), 372 + i * 34)], fill=(168, 150, 108), width=11)
    shape([(-0.07, 0.5), (0.07, 0.5), (0, 0.63)], (26, 24, 24))
    return _threads(image.resize((SIZE, SIZE), Image.LANCZOS), 0)


def tower():
    """Unit: a tower between waves on a shield."""
    image = Image.new("RGB", (SIZE * 2, SIZE * 2), (26, 30, 37))
    draw = ImageDraw.Draw(image)
    draw.polygon([(96, 66), (416, 66), (416, 280), (256, 456), (96, 280)], fill=(126, 136, 148))
    draw.polygon([(112, 82), (400, 82), (400, 274), (256, 434), (112, 274)], fill=(40, 52, 70))
    draw.polygon([(214, 320), (228, 176), (284, 176), (298, 320)], fill=(172, 180, 188))
    for i in range(3):
        draw.rectangle((208 + i * 38, 128, 228 + i * 38, 160), fill=(172, 180, 188))
    draw.rectangle((208, 154, 304, 180), fill=(172, 180, 188))
    draw.rectangle((246, 214, 266, 252), fill=(30, 38, 50))
    for row in range(3):
        points = [(118 + t * 276, 300 + row * 32 + 9 * math.sin(t * 19 + row * 2)) for t in np.linspace(0.05 + row * 0.13, 0.95 - row * 0.13, 40)]
        draw.line(points, fill=(104, 134, 160), width=11)
    return _threads(image.resize((SIZE, SIZE), Image.LANCZOS), 1)


def as_image(name, data):
    """The picture for Blender, first row below."""
    data = np.clip(data, 0, 255) / 255
    image = bpy.data.images.new(name, SIZE, SIZE)
    image.pixels.foreach_set(np.dstack([data, np.ones((SIZE, SIZE))])[::-1].astype(np.float32).ravel())
    image.pack()
    return image
