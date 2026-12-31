"""Water thrown up by an explosion as a moving picture, computed from many drops: src/Game/effects/fountain.png.

python tools/assets/fountain_pictures.py
"""
import os

import numpy as np
from PIL import Image

COLUMNS, ROWS, SIZE, FINE = 8, 4, 256, 2
FRAMES = COLUMNS * ROWS
SECONDS = 1.45
METERS = 5.0
GRAVITY = 9.81
OUT = os.path.join(os.path.dirname(__file__), "..", "..", "src", "Game", "effects", "fountain.png")
rng = np.random.default_rng(7)

# Water leaves in thick strands that tear apart, not as an even mist.
strands = 34
angle = rng.normal(0, 0.12, strands) * rng.choice([0.6, 1, 2.1], strands)
speed = rng.uniform(4.2, 9.3, strands) * (1 - np.abs(angle) * 0.9)
which = rng.integers(0, strands, 11000)
share = rng.random(which.size) ** 0.7
start = rng.gamma(1.6, 0.045, which.size)
way = angle[which] + rng.normal(0, 0.011, which.size) * (1 + 3 * (1 - share))
fast = speed[which] * (0.35 + 0.65 * share) * (1 - start * 0.8)
vx, vy = np.sin(way) * fast, np.cos(way) * fast
px = rng.normal(0, 0.15, strands)[which] + rng.normal(0, 0.025, which.size)
weight = rng.gamma(1.2, 0.5, which.size)
# Low crown to both sides
low = rng.random(which.size) < 0.16
vx[low], vy[low] = rng.normal(0, 2.0, low.sum()), rng.uniform(1, 3.4, low.sum())

side = SIZE * FINE
waves = np.fft.fftfreq(side)
squares = waves[:, None] ** 2 + waves[None, :] ** 2


def blurred(picture, width):
    return np.clip(np.fft.ifft2(np.fft.fft2(picture) * np.exp(-2 * np.pi ** 2 * width ** 2 * squares)).real, 0, None)


# Nothing may run over from the opposite edge.
rim = np.clip(np.minimum(np.arange(side) / side - 0.03, 0.985 - np.arange(side) / side) / 0.03, 0, 1)[:, None]
cells = []
for frame in range(FRAMES):
    time = (frame + 0.6) / FRAMES * SECONDS
    picture = np.zeros((side, side))
    # Several moments shortly after each other: drops become streaks.
    for step in range(9):
        age = time + step * 0.0028 - start
        x = (px + vx * age * (1 - 0.12 * age)) / METERS + 0.5
        y = 1 - 0.03 - (vy * age - GRAVITY / 2 * age ** 2) / METERS
        seen = (age > 0) & (y < 0.97) & (y > 0.01) & (x > 0.02) & (x < 0.98)
        np.add.at(picture, ((y[seen] * side).astype(int), (x[seen] * side).astype(int)), weight[seen] / 9)
    sharp, near, wide = (blurred(picture, width) for width in (0.9, 3.2, 11))
    mist = 1 + time * 0.9
    thick = sharp * 0.9 + near * 3.4 + wide * 2.6 * mist
    alpha = 1 - np.exp(-thick * 1.25)
    # Light comes from above and through thin water, thick water is a little darker and bluer.
    light = np.clip(0.66 + 0.5 * (sharp * 0.9 + near * 3.4) / (thick + 0.05) * near / (near + wide * 0.8 + 0.02), 0, 1)
    fade = np.clip((1 - (frame / (FRAMES - 1)) ** 5), 0, 1)
    colors = np.dstack([light ** 1.25, light ** 1.08, light ** 0.96, alpha * fade * rim])
    cells.append(Image.fromarray((colors * 255).round().astype(np.uint8), "RGBA").resize((SIZE, SIZE), Image.BOX))

sheet = Image.new("RGBA", (COLUMNS * SIZE, ROWS * SIZE))
for number, cell in enumerate(cells):
    sheet.paste(cell, (number % COLUMNS * SIZE, number // COLUMNS * SIZE))
sheet.save(OUT, optimize=True)
