"""Pictures for muzzle flashes, explosions, smoke and burning ground, from sources that are all CC0.

Usage: python effect_pictures.py <folder with the flipbooks of Unity> <folder with the particle pack of Kenney>
Writes src/Game/effects. Sources and links are in ASSETS.md.

explosion.png  5 x 5 moments of one explosion, in color
smoke.png      8 x 8 moments of rolling smoke, light and thickness
flames.png     8 x 4 moments of a flame on the ground, in color
fireball.png   4 x 4 moments of burning gas, in color
muzzle.png     4 x 2 grey pictures, the brightness is the heat: tongues that point to the right, and what is seen from the front
"""
import os
import sys

import numpy as np
from PIL import Image

unity, kenney = sys.argv[1:3]
target = os.path.join(os.path.dirname(__file__), "..", "..", "src", "Game", "effects")
os.makedirs(target, exist_ok=True)


def frames(name, columns, rows):
    picture = Image.open(os.path.join(unity, name)).convert("RGBA")
    width, height = picture.width / columns, picture.height / rows
    return [picture.crop((round(c * width), round(r * height), round((c + 1) * width), round((r + 1) * height))) for r in range(rows) for c in range(columns)]


def grown(picture):
    """Colors reach past the edge, otherwise a dark line appears there when the picture gets small."""
    data = np.asarray(picture).astype(float) / 255
    color, alpha = data[..., :3] * data[..., 3:], data[..., 3:]
    result, weight = color.copy(), alpha.copy()
    for _ in range(5):
        for axis in (0, 1):
            result = result + np.roll(result, 1, axis) + np.roll(result, -1, axis)
            weight = weight + np.roll(weight, 1, axis) + np.roll(weight, -1, axis)
        result, weight = result / 9, weight / 9
    filled = np.where(alpha > 0.02, data[..., :3], result / np.maximum(weight, 1e-6))
    return Image.fromarray((np.clip(np.dstack([filled, alpha]), 0, 1) * 255).round().astype(np.uint8), "RGBA")


def sheet(pictures, columns, size, name, mode="RGBA"):
    rows = len(pictures) // columns
    whole = Image.new(mode, (columns * size[0], rows * size[1]))
    for i, picture in enumerate(pictures):
        whole.paste(picture.resize(size, Image.LANCZOS), (i % columns * size[0], i // columns * size[1]))
    whole.save(os.path.join(target, name), optimize=True)


def edge(width, height, border):
    """1 inside, 0 at the border of a cell, so that no neighbour shines through."""
    x, y = np.minimum(np.arange(width), np.arange(width)[::-1]) / width, np.minimum(np.arange(height), np.arange(height)[::-1]) / height
    return np.clip(np.minimum.outer(y, x) / border, 0, 1)


sheet([grown(picture) for picture in frames("Explosion02HD_5x5.png", 5, 5)], 5, (384, 384), "explosion.png")
sheet([grown(picture) for picture in frames("WispySmoke01_8x8.png", 8, 8)], 8, (128, 128), "smoke.png")
sheet([grown(picture) for picture in frames("Flame02_16x4.png", 16, 4)[::2]], 8, (128, 256), "flames.png")


def burning(picture):
    """These have a black ground instead of transparency."""
    data = np.asarray(picture.convert("RGB")).astype(float) / 255
    alpha = np.clip(data.max(axis=2) * 1.25, 0, 1) * edge(picture.width, picture.height, 0.04)
    return Image.fromarray((np.dstack([np.clip(data / np.maximum(alpha, 0.05)[..., None], 0, 1), alpha]) * 255).astype(np.uint8), "RGBA")


sheet([burning(picture) for picture in frames("FireBall01_8x8.png", 8, 8)[::4]], 4, (128, 128), "fireball.png")

SIZE = 256
gas = [np.asarray(picture.convert("L").resize((SIZE, SIZE), Image.LANCZOS)).astype(float) / 255 for picture in frames("FireBall04_8x8.png", 8, 8)[::7]]
body = [np.asarray(picture.convert("L").resize((SIZE, SIZE), Image.LANCZOS)).astype(float) / 255 for picture in frames("FireBall01_8x8.png", 8, 8)[::7]]
y, x = (np.mgrid[0:SIZE, 0:SIZE] + 0.5) / SIZE


def tongue(number, which):
    """The gas is hottest right in front of the barrel and tears apart further away."""
    shape = Image.open(os.path.join(kenney, f"muzzle_0{number}.png")).convert("RGBA").getchannel("A").rotate(-90)
    shape = shape.crop(shape.point(lambda value: 255 if value > 6 else 0).getbbox()).resize((SIZE - 8, SIZE - 24), Image.LANCZOS)
    alpha = np.zeros((SIZE, SIZE))
    alpha[12:SIZE - 12, 4:SIZE - 4] = np.asarray(shape).astype(float) / 255
    torn = 0.35 + 1.1 * np.roll(gas[which], which * 31, axis=1)
    heat = alpha ** 1.3 * (np.clip(1.25 - x * 1.15, 0.1, 1) * (1 - x * 0.45) + torn * x * 0.75)
    return np.clip(heat, 0, 1) * edge(SIZE, SIZE, 0.03)


def front(petals, which, turn, length):
    """Seen from the front: a ball of gas, torn at its edge, with arms where the slots of the muzzle are."""
    push, lift = gas[which] - 0.4, np.roll(gas[(which + 4) % len(gas)], 60, axis=1) - 0.4
    dx, dy = x - 0.5 + push * 0.13, y - 0.5 + lift * 0.13
    far, angle = np.hypot(dx, dy) * 2, np.arctan2(dy, dx) + turn
    uneven = 0.6 + 0.4 * np.sin(angle * 2 + which) + 0.25 * np.sin(angle * 5 + which * 3)
    reach = 0.36 + length * (0.5 + 0.5 * np.cos(angle * petals)) ** 4 * uneven
    ball = np.clip(1 - far / np.maximum(reach, 0.05), 0, 1)
    flames = body[which] * np.clip(1.15 - far, 0, 1)
    heat = ball ** 0.8 * (0.35 + 0.9 * gas[which]) + flames * 0.55 * ball ** 0.3 + 0.9 * np.exp(-(np.hypot(x - 0.5, y - 0.5) / 0.09) ** 2)
    return np.clip(heat, 0, 1) * edge(SIZE, SIZE, 0.05)


cells = [tongue(1, 1), tongue(3, 3), tongue(4, 5), tongue(5, 7), front(5, 2, 0.4, 0.3), front(3, 4, 1.2, 0.5), front(4, 6, 0.2, 0.42), front(2, 8, 0.1, 0.5)]
sheet([Image.fromarray((cell * 255).round().astype(np.uint8), "L") for cell in cells], 4, (SIZE, SIZE), "muzzle.png", "L")
