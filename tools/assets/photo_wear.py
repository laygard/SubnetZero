"""Makes the sheet with traces of time (see wear_sheet() in decals.py) again from photographs, in twice the size and with relief.

Usage: python photo_wear.py <folder with the pictures of photo_textures.py> <output folder> <unpacked AsphaltDamageSet001> [preview.png]
The places on the sheet stay the same, so every map can use it with "looks": { "wear": "base:wear_photo" } without a new model.
All tones stay light and grey, because the maps give them the color of their stone.
"""
import os
import sys
import tempfile

import numpy as np
from PIL import Image

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import decals  # noqa: E402
import textures  # noqa: E402
from photo_textures import blur, encode, read, to_linear, to_srgb  # noqa: E402

CELL = 256


def stretch(name):
    column, row, columns, rows = decals.WEAR[name]
    return slice(row * CELL, (row + rows) * CELL), slice(column * CELL, (column + columns) * CELL)


class Photo:
    """A cut out of a photographed surface in grey."""

    def __init__(self, folder, name, meters, tone, contrast=1.0):
        path = os.path.join(folder, f"polyhaven-{name}-")
        grey = to_linear(read(path + "diffuse.jpg")) @ (0.2126, 0.7152, 0.0722)
        grey = (grey / grey.mean()) ** contrast
        goal = to_linear(np.array(tone / 255.0))
        self.tone = to_srgb(grey / grey.mean() * goal)
        self.normal = read(path + "nor_gl.jpg") * 2 - 1
        self.rough = read(path + "arm.jpg")[..., 1]
        self.meters = meters

    def cut(self, shape, meters, left=0.1, top=0.1):
        """Part of the photo, meters is its height on the wall."""
        size = self.tone.shape[0]
        step = meters / self.meters * size / shape[0]
        y = (top * size + np.arange(shape[0]) * step).astype(int) % size
        x = (left * size + np.arange(shape[1]) * step).astype(int) % size
        # Averages instead of single points, if the photo is much finer
        wide = max(1, int(step))
        parts = [(y[:, None] + i, x[None, :] + k) for i in range(wide) for k in range(wide)]
        def mean(image):
            return sum(image[a % size, b % size] for a, b in parts) / len(parts)
        return mean(self.tone), mean(self.normal), mean(self.rough)


def field(seed, exponent, low, high=None):
    return textures.noise(seed, exponent, low, high)


def hollow(shape, seed, reach=0.62, uneven=0.6):
    """An irregular hole with a jagged edge: 1 inside, 0 outside, and how deep it is towards its middle."""
    v, u = np.mgrid[0:shape[0], 0:shape[1]].astype(float)
    u, v = (u + 0.5) / shape[1] - 0.5, (v + 0.5) / shape[0] - 0.5
    large, middle, fine = (field(seed + i, e, low)[: shape[0], : shape[1]] for i, (e, low) in enumerate(((1.7, 3), (1.1, 12), (0.6, 60))))
    distance = np.hypot(u, v) * 2 + uneven * large + 0.16 * middle + 0.05 * fine
    border = textures.smoothstep(0.84, 0.97, np.maximum(np.abs(u), np.abs(v)) * 2)
    inside = (1 - textures.smoothstep(reach - 0.02, reach + 0.02, distance)) * (1 - border)
    return inside, np.clip((reach - distance) / 0.3, 0, 1)


def main():
    source, target = sys.argv[1:3]
    pictures = decals.wear_sheet()
    old, old_orm = (np.asarray(Image.open(picture) if not isinstance(picture, Image.Image) else picture) for picture in pictures[:2])
    size = CELL * 8
    def grow(image, mode):
        return np.asarray(Image.fromarray(image).convert(mode).resize((size, size), Image.LANCZOS), dtype=float) / 255
    sheet, orm = grow(old, "RGBA").copy(), grow(old_orm, "RGB").copy()
    normal = np.zeros((size, size, 3))
    normal[..., 2] = 1
    brick, mixed = Photo(source, "red_brick", 1.4, 158, 0.9), Photo(source, "mixed_brick_wall", 1.7, 158, 0.9)
    gravel, stones = Photo(source, "granular_concrete", 2.4, 176, 1.2), Photo(source, "square_cobblestone", 2.0, 128, 1.0)

    def put(name, photo, meters, inside, depth, left=0.1, top=0.1, relief=6.0):
        rows, columns = stretch(name)
        shape = (rows.stop - rows.start, columns.stop - columns.start)
        tone, bumps, rough = photo.cut(shape, meters, left, top)
        # The upper edge throws a shadow into the hole, the lower one catches light.
        soft = np.asarray(Image.fromarray((inside * 255).astype(np.uint8)).resize(shape[::-1]), dtype=float) / 255
        for _ in range(3):
            soft = (soft + np.roll(soft, 1, 0) + np.roll(soft, -1, 0) + np.roll(soft, 1, 1) + np.roll(soft, -1, 1)) / 5
        above = np.roll(soft, 7, 0)
        shade = 1 - 0.5 * np.clip(inside - above, 0, 1) - 0.22 * (1 - depth)
        rim = np.clip(np.roll(inside, -3, 0) - inside, 0, 1)
        tone = np.clip(tone * shade, 0, 1)
        sheet[rows, columns, :3] = (tone[..., None] * (1, 0.975, 0.94)) * (1 - rim[..., None]) + rim[..., None] * 0.82
        sheet[rows, columns, 3] = np.clip(inside, 0, 1)
        dx, dy = (np.roll(soft, -1, 1) - np.roll(soft, 1, 1)) * relief, (np.roll(soft, -1, 0) - np.roll(soft, 1, 0)) * relief
        merged = np.dstack([bumps[..., 0] + dx * 0.5, bumps[..., 1] - dy * 0.5, np.maximum(bumps[..., 2], 0.2)])
        normal[rows, columns] = merged / np.linalg.norm(merged, axis=2, keepdims=True)
        orm[rows, columns, 0] = np.clip(0.55 + 0.45 * depth, 0, 1)
        orm[rows, columns, 1] = rough
        orm[rows, columns, 2] = 0

    def shape_of(name):
        rows, columns = stretch(name)
        return rows.stop - rows.start, columns.stop - columns.start

    put("loss_1", brick, 1.0, *hollow(shape_of("loss_1"), 1201), left=0.12, top=0.3)
    put("loss_2", mixed, 1.0, *hollow(shape_of("loss_2"), 1211, 0.66), left=0.5, top=0.1)
    put("loss_3", gravel, 0.9, *hollow(shape_of("loss_3"), 1224, 0.5, 0.75), left=0.3, top=0.6)
    rows, columns = stretch("repair")
    put("repair", stones, 1.6, sheet[rows, columns, 3].copy(), np.ones(shape_of("repair")), left=0.05, top=0.02, relief=2.0)
    for name, left in (("edge_1", 0.2), ("edge_2", 0.7)):
        rows, columns = stretch(name)
        put(name, gravel, 1.2, np.clip(sheet[rows, columns, 3] / 0.97, 0, 1), np.ones(shape_of(name)), left=left, relief=5.0)
    # Cracks from a photographed road, twice and turned
    def damage(kind, mode):
        picture = Image.open(os.path.join(sys.argv[3], f"AsphaltDamageSet001_2K-JPG_{kind}.jpg")).convert(mode).crop((1169, 1096, 1841, 1448))
        return np.asarray(picture.resize((500, 262), Image.LANCZOS), dtype=float) / 255
    rows, columns = stretch("crackle")
    cracks = np.zeros(shape_of("crackle"))
    cracks[4:266, 6:506] = damage("Opacity", "L")
    cracks[246:508, 6:506] = np.maximum(cracks[246:508, 6:506], damage("Opacity", "L")[::-1, ::-1])
    sheet[rows, columns, :3] = (0.2, 0.18, 0.16)
    sheet[rows, columns, 3] = cracks * 0.7
    os.makedirs(target, exist_ok=True)
    with tempfile.TemporaryDirectory() as folder:
        encode(sheet, os.path.join(target, "wear_photo_albedo.ktx2"), True, folder)
        encode(normal * 0.5 + 0.5, os.path.join(target, "wear_photo_normal.ktx2"), False, folder)
        encode(orm, os.path.join(target, "wear_photo_orm.ktx2"), False, folder)
    if len(sys.argv) > 4:
        back = np.array((0.36, 0.44, 0.36))
        Image.fromarray(((sheet[..., :3] * sheet[..., 3:] + back * (1 - sheet[..., 3:])).clip(0, 1) * 255).astype(np.uint8)).save(sys.argv[4])


if __name__ == "__main__":
    main()
