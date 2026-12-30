"""Cuts photographed road damage into single pictures that a map lays on its ground with "overlays".

Usage: python photo_overlays.py <unpacked folder of AsphaltDamageSet001_2K-JPG from ambientCG (CC0)> <output folder>
"""
import os
import sys
import tempfile

import numpy as np
from PIL import Image

from photo_textures import encode, to_linear, to_srgb

# Left, top, right, bottom in the picture
PARTS = {
    "road_hole_1": (0, 0, 2048, 512), "road_hole_2": (40, 1030, 1960, 1494), "road_hole_3": (0, 1532, 1024, 2048),
    "road_hole_4": (1032, 1536, 2032, 2036), "road_crack_1": (1384, 524, 2048, 992),
}
# Darker and a little warmer, like the ground of the maps
TONE = (0.5, 0.47, 0.43)


def main():
    source, target = sys.argv[1:3]
    def load(kind, mode="RGB"):
        return np.asarray(Image.open(os.path.join(source, f"AsphaltDamageSet001_2K-JPG_{kind}.jpg")).convert(mode), dtype=float) / 255
    color, normal, rough, clear, height = load("Color"), load("NormalGL"), load("Roughness", "L"), load("Opacity", "L"), load("Displacement", "L")
    color = to_srgb(to_linear(color) * TONE)
    middle = height[clear > 0.5].mean()
    shade = np.clip(1 + (height - middle) * 1.5, 0.45, 1)
    with tempfile.TemporaryDirectory() as folder:
        for name, (left, top, right, bottom) in PARTS.items():
            part = np.s_[top:bottom, left:right]
            alpha = clear[part].copy()
            # No hard end where the picture was cut off
            y, x = np.mgrid[0:alpha.shape[0], 0:alpha.shape[1]]
            alpha *= np.clip(np.minimum.reduce([x, alpha.shape[1] - 1 - x, y, alpha.shape[0] - 1 - y]) / 14, 0, 1)
            encode(np.dstack([color[part], alpha]), os.path.join(target, f"{name}_albedo.ktx2"), True, folder)
            # The alpha of the color counts for the other two as well.
            encode(normal[part], os.path.join(target, f"{name}_normal.ktx2"), False, folder)
            encode(np.dstack([shade[part], rough[part], np.zeros_like(alpha)]), os.path.join(target, f"{name}_orm.ktx2"), False, folder)
            print(name, alpha.shape)


if __name__ == "__main__":
    main()
