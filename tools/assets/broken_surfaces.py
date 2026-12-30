"""Makes the surfaces of broken walls out of scans from Poly Haven (CC0).

python3 tools/assets/broken_surfaces.py <folder with polyhaven-NAME-MAP.jpg> <mods/base/assets/textures>
"""
import sys

import numpy as np
from PIL import Image, ImageFilter

SOURCE, TARGET = sys.argv[1:3]


def read(name, kind, size):
    picture = Image.open(f"{SOURCE}/polyhaven-{name}-{kind}.jpg")
    if picture.mode.startswith("I"):
        picture = picture.point(lambda value: value / 257)
    return np.asarray(picture.convert("RGB").resize((size, size), Image.LANCZOS), dtype=np.float32)


def write(name, kind, pixels, quality=88):
    Image.fromarray(np.clip(pixels, 0, 255).astype(np.uint8)).save(f"{TARGET}/{name}_{kind}.jpg", quality=quality)


def grey(pixels):
    return pixels @ np.array([0.3, 0.59, 0.11], dtype=np.float32)[:, None] @ np.ones((1, 3), dtype=np.float32)


def normal_and_orm(name, source, size, height=True):
    write(name, "normal", read(source, "nor_gl", size), 92)
    write(name, "orm", read(source, "arm", size))
    if height:
        write(name, "height", read(source, "displacement", size // 2))


# Inside of concrete: the scan has red bits of brick in it, these become pebbles.
debris = read("concrete_debris", "diffuse", 2048)
red = np.clip((debris[..., :1] - debris[..., 1:2] - 18) / 14, 0, 1)
inside = debris * (1 - red) + (grey(debris) * np.array([1.03, 0.99, 0.92]) * 0.92) * red
write("broken_concrete", "albedo", grey(inside) * 0.45 + inside * 0.55)
normal_and_orm("broken_concrete", "concrete_debris", 2048)

# Grain for everything that gets its color from the piece itself, bright so that the color stays as it is.
grain = grey(read("granular_concrete", "diffuse", 1024))
# The dark and white pebbles of the scan would look like granite on a brick, burnt clay only has soft clouds and a few pores.
clouds = np.asarray(Image.fromarray(np.tile(grain[..., 0], (3, 3)).clip(0, 255).astype(np.uint8)).filter(ImageFilter.GaussianBlur(14)))[1024:2048, 1024:2048, None].astype(np.float32)
write("broken_grain", "albedo", 212 + (grain - grain.mean()) * 0.22 + (clouds - clouds.mean()) * 2.2)
normal_and_orm("broken_grain", "granular_concrete", 1024, height=False)
bumps = read("granular_concrete", "nor_gl", 1024)
write("broken_grain", "normal", (bumps - [127.5, 127.5, 255]) * [0.55, 0.55, 0.3] + [127.5, 127.5, 255], 92)

# Crumbs of brick in the dust of mortar
gravel = read("brick_gravel", "diffuse", 2048)
dust = np.clip(grey(debris) / 146, 0.6, 1.4) * np.array([142, 118, 100])
height = read("brick_gravel", "displacement", 2048)[..., :1]
low, high = np.percentile(height, [25, 75])
share = np.clip((height - low) / max(high - low, 1), 0, 1) * 0.6 + 0.12
write("brick_rubble", "albedo", (gravel * 1.35 * np.array([1.0, 0.92, 0.9])) * share + dust * (1 - share))
normal_and_orm("brick_rubble", "brick_gravel", 2048)

# Sun-dried bricks for the maps in the desert: the same bricks as brick_photo, row for row, in the color of the clay wall around them
def of_clay(pixels, goal, own):
    light = grey(pixels)[..., :1]
    clay = light / light.mean() * np.array(goal, dtype=np.float32)
    return clay * (1 - own) + pixels * own


write("mud_brick", "albedo", of_clay(read("red_brick", "diffuse", 2048), (142, 108, 74), 0.12))
write("mud_rubble", "albedo", of_clay(np.asarray(Image.open(f"{TARGET}/brick_rubble_albedo.jpg"), dtype=np.float32), (128, 98, 68), 0.1))
