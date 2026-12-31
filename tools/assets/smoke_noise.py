"""The billows of a cloud of smoke, as a block of 64 x 64 x 64 values that fits to itself on all sides. Computed, no source.

Usage: python smoke_noise.py
Writes src/Game/effects/smoke_billows.png: 8 x 8 slices, 1 is the middle of a billow and 0 the gap between them.
"""
import os

import numpy as np
from PIL import Image

SIZE = 64
rng = np.random.default_rng(17)
axis = (np.arange(SIZE) + 0.5) / SIZE
grid = np.stack(np.meshgrid(axis, axis, axis, indexing="ij"), -1)


def balls(cells):
    """1 at the nearest of the scattered points, falling to 0 between them."""
    points = (np.stack(np.meshgrid(*[np.arange(cells)] * 3, indexing="ij"), -1) + rng.random((cells, cells, cells, 3))) / cells
    home = np.floor(grid * cells).astype(int)
    nearest = np.full((SIZE,) * 3, 9.0)
    for step in np.ndindex(3, 3, 3):
        cell = (home + np.array(step) - 1) % cells
        way = np.abs(points[cell[..., 0], cell[..., 1], cell[..., 2]] - grid)
        way = np.minimum(way, 1 - way)
        nearest = np.minimum(nearest, (way ** 2).sum(-1))
    return np.clip(1 - np.sqrt(nearest) * cells * 1.05, 0, 1)


def waves(cells):
    """Smooth random values, so that not every billow is as thick as the next."""
    values = rng.random((cells,) * 3)
    low = np.floor(grid * cells).astype(int)
    part = grid * cells - low
    part = part * part * (3 - 2 * part)
    total = np.zeros((SIZE,) * 3)
    for step in np.ndindex(2, 2, 2):
        cell = (low + np.array(step)) % cells
        weight = np.prod(np.where(np.array(step) == 1, part, 1 - part), -1)
        total += values[cell[..., 0], cell[..., 1], cell[..., 2]] * weight
    return total


mixed = 0.46 * balls(4) + 0.24 * balls(8) + 0.12 * balls(16) + 0.3 * waves(4)
low, high = np.percentile(mixed, [0.5, 99.5])
block = (np.clip((mixed - low) / (high - low), 0, 1) * 255).round().astype(np.uint8)
picture = np.zeros((SIZE * 8, SIZE * 8), np.uint8)
for i in range(SIZE):
    y, x = divmod(i, 8)
    picture[y * SIZE:(y + 1) * SIZE, x * SIZE:(x + 1) * SIZE] = block[i]
Image.fromarray(picture, "L").save(os.path.join(os.path.dirname(__file__), "..", "..", "src", "Game", "effects", "smoke_billows.png"), optimize=True)
