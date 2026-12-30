"""Makes the surfaces of broken walls out of scans from Poly Haven (CC0).

python3 tools/assets/broken_surfaces.py <folder with polyhaven-NAME-MAP.jpg> <mods/base/assets/textures>
"""
import sys

import numpy as np
from PIL import Image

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
write("broken_grain", "albedo", grain * (212 / grain.mean()))
normal_and_orm("broken_grain", "granular_concrete", 1024, height=False)

# Crumbs of brick in the dust of mortar
gravel = read("brick_gravel", "diffuse", 2048)
dust = np.clip(grey(debris) / 146, 0.6, 1.4) * np.array([142, 118, 100])
height = read("brick_gravel", "displacement", 2048)[..., :1]
low, high = np.percentile(height, [25, 75])
share = np.clip((height - low) / max(high - low, 1), 0, 1) * 0.6 + 0.12
write("brick_rubble", "albedo", (gravel * 1.35 * np.array([1.0, 0.92, 0.9])) * share + dust * (1 - share))
normal_and_orm("brick_rubble", "brick_gravel", 2048)
