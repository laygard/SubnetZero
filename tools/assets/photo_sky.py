"""Turns a photographed sky (equirectangular .hdr) into a picture for the game.

Usage: python photo_sky.py <sky.hdr> <picture.ktx2> [brightness]
Needs opencv-python and the program ktx, see photo_textures.py. Prints the height of the sun: "sunHeight" of a map with this sky has to
be close to it. Used: "Kloofendal 48d Partly Cloudy (Pure Sky)" from Poly Haven (CC0) in 4k for sky_clouds.ktx2.
"""
import sys
import tempfile

import cv2
import numpy as np

from photo_textures import encode, to_srgb

# Rows below the horizon that are kept, for 2048 rows of a whole picture. PhotoSky.cs knows the share.
BELOW = 32


def main():
    source, target = sys.argv[1:3]
    gain = float(sys.argv[3]) if len(sys.argv) > 3 else 1.5
    sky = cv2.imread(source, cv2.IMREAD_UNCHANGED)[..., ::-1].astype(float)
    rows, columns = sky.shape[:2]
    grey = cv2.GaussianBlur(sky @ np.array((0.2126, 0.7152, 0.0722)), (0, 0), columns / 1000)
    y, x = np.unravel_index(grey.argmax(), grey.shape)
    print("sun height", round(90 - 180 * (y + 0.5) / rows, 1))
    sky = np.roll(sky, columns // 2 - x, 1)[: rows // 2 + BELOW * rows // 2048] * gain
    # The game has a sun of its own. 24 is enough for a bright spot.
    sky = np.minimum(sky, 24)
    with tempfile.TemporaryDirectory() as folder:
        encode(to_srgb(sky / (1 + sky)), target, True, folder)


if __name__ == "__main__":
    main()
