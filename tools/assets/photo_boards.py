"""Weathered boards with the rest of white paint, for fences: photographed wood of Poly Haven (CC0) with its grain upright.

Usage: python photo_boards.py <folder with the pictures> <output folder> [preview.png]
The model brings the color: white for painted boards, brown and grey for bare ones. Needs the program ktx, as photo_textures.py.
"""
import os
import sys
import tempfile

import numpy as np
from PIL import Image

from photo_textures import blur, encode, to_linear, to_srgb

SIZE = 1024


def read(folder, kind):
    # The boards of the photograph lie, those of a fence stand.
    image = Image.open(os.path.join(folder, f"polyhaven-brown_planks_09-{kind}.jpg")).convert("RGB").resize((SIZE, SIZE), Image.BOX)
    return np.asarray(image.transpose(Image.ROTATE_90), dtype=float) / 255


def main():
    source, target = sys.argv[1:3]
    wood = to_linear(read(source, "diffuse"))
    grey = wood @ (0.2126, 0.7152, 0.0722)
    fine = grey / np.maximum(blur(grey, 14), 1e-3)
    even = wood * (blur(grey, 90) / grey.mean())[..., None] ** -0.6
    # Paint comes off in long flakes along the grain, first where the wood is rough.
    random = np.random.default_rng(3)
    noise = lambda across, along: (lambda n: n / n.std())(np.fft.irfft2(np.fft.rfft2(random.normal(size=(SIZE, SIZE))) * np.exp(-2 * np.pi ** 2 * ((np.fft.fftfreq(SIZE)[:, None] * along) ** 2 + (np.fft.rfftfreq(SIZE)[None] * across) ** 2)), (SIZE, SIZE)))
    gone = 0.9 * noise(22, 70) + 0.55 * noise(3.5, 22) + 0.3 * noise(1.2, 5) - 2.2 * (fine - 1)
    paint = np.clip((0.95 - gone) / 0.22, 0, 1)
    rim = np.clip(1 - np.abs(gone - 1.0) / 0.2, 0, 1)
    dirt = 1 - 0.13 * np.clip(noise(30, 120), -1, 1) - 0.07 * noise(4, 60)
    white = np.array((0.80, 0.78, 0.72)) * (np.clip(fine, 0.3, 1.25) ** 0.8 * dirt)[..., None]
    bare = even / even.mean((0, 1)) * (0.36, 0.31, 0.25)
    color = (bare * (1 - paint[..., None]) + white * paint[..., None]) * (1 - 0.3 * rim * (1 - paint))[..., None]
    normal = read(source, "nor_gl") * 2 - 1
    # The picture was turned by a quarter, so were its slopes.
    normal[..., 0], normal[..., 1] = -normal[..., 1].copy(), normal[..., 0].copy()
    step = blur(paint, 1.2)
    normal[..., 0] -= (np.roll(step, -1, 1) - np.roll(step, 1, 1)) * 0.6
    normal[..., 1] += (np.roll(step, -1, 0) - np.roll(step, 1, 0)) * 0.6
    normal /= np.linalg.norm(normal, axis=-1, keepdims=True)
    orm = read(source, "arm")
    orm[..., 1] = orm[..., 1] * (1 - paint) + (0.62 + 0.1 * (1 - fine)) * paint
    orm[..., 2] = 0
    print("average", color.mean((0, 1)).round(3), "painted", paint.mean().round(2))
    if len(sys.argv) > 3:
        Image.fromarray((to_srgb(color) * 255).astype(np.uint8)).save(sys.argv[3])
    with tempfile.TemporaryDirectory() as folder:
        encode(to_srgb(color), os.path.join(target, "boards_albedo.ktx2"), True, folder)
        encode(normal / 2 + 0.5, os.path.join(target, "boards_normal.ktx2"), False, folder)
        encode(orm[::2, ::2], os.path.join(target, "boards_orm.ktx2"), False, folder)


if __name__ == "__main__":
    main()
