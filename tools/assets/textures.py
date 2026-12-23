"""Calculates the surface textures of the base game. All patterns are generated, nothing is taken from elsewhere.

Usage: python textures.py <output folder>
Writes <name>_albedo.jpg, <name>_normal.jpg and <name>_orm.jpg (occlusion, roughness, metal), all seamless.
"""
import os
import sys

import numpy as np
from PIL import Image

SIZE = 1024


def noise(seed, exponent=1.0, low=1, high=None, stretch=(1, 1)):
    """Seamless noise from random waves, scaled to -1..1. A higher exponent makes it softer."""
    random = np.random.default_rng(seed)
    y = np.fft.fftfreq(SIZE)[:, None] * SIZE * stretch[1]
    x = np.fft.rfftfreq(SIZE)[None, :] * SIZE * stretch[0]
    distance = np.hypot(x, y)
    strength = np.where((distance >= low) & (distance <= (high or SIZE)), np.maximum(distance, 1) ** -exponent, 0)
    waves = strength * np.exp(2j * np.pi * random.random(strength.shape))
    result = np.fft.irfft2(waves, (SIZE, SIZE))
    return result / (3 * result.std())


def smoothstep(low, high, value):
    t = np.clip((value - low) / (high - low), 0, 1)
    return t * t * (3 - 2 * t)


def blur(image, radius):
    """Seamless Gaussian blur."""
    y = np.fft.fftfreq(SIZE)[:, None]
    x = np.fft.rfftfreq(SIZE)[None, :]
    return np.fft.irfft2(np.fft.rfft2(image) * np.exp(-2 * (np.pi * radius) ** 2 * (x * x + y * y)), (SIZE, SIZE))


def mix(a, b, amount):
    return a + (b - a) * amount


def color(value):
    return np.array(value, dtype=float)[None, None, :] / 255


def grid():
    y, x = np.mgrid[0:SIZE, 0:SIZE]
    return (x + 0.5) / SIZE, (y + 0.5) / SIZE


def save(folder, name, albedo, height, roughness, metallic=0.0, depth=0.01, meters=2.0):
    """height is in 0..1, depth is its real size in meters."""
    pixels_per_meter = SIZE / meters
    slope = depth * pixels_per_meter
    dx = (np.roll(height, -1, 1) - np.roll(height, 1, 1)) * 0.5 * slope
    dy = (np.roll(height, -1, 0) - np.roll(height, 1, 0)) * 0.5 * slope
    normal = np.dstack([-dx, dy, np.ones_like(dx)])
    normal /= np.linalg.norm(normal, axis=2, keepdims=True)
    # Places lower than their surroundings get less light.
    cavity = np.clip((blur(height, 14) - height) * 2.2, 0, 0.75) + np.clip((blur(height, 4) - height) * 1.2, 0, 0.3)
    orm = np.dstack([1 - np.clip(cavity, 0, 0.85), np.broadcast_to(roughness, height.shape), np.broadcast_to(metallic, height.shape)])
    for suffix, image, quality in (("albedo", albedo, 90), ("normal", normal * 0.5 + 0.5, 93), ("orm", orm, 88)):
        data = (np.clip(image, 0, 1) * 255 + 0.5).astype(np.uint8)
        Image.fromarray(data).save(os.path.join(folder, f"{name}_{suffix}.jpg"), quality=quality, subsampling=0)


def concrete(folder):
    x, y = grid()
    fine, soft, spots = noise(1, 0.6, 20), noise(2, 1.7), noise(3, 1.1, 4)
    pores = smoothstep(0.62, 0.8, noise(4, 0.2, 60, 220)) * smoothstep(-0.1, 0.5, noise(5, 1.2, 2, 30))
    joint = np.minimum.reduce([x, 1 - x, y, 1 - y]) * 2
    groove = 1 - smoothstep(0.004, 0.009, joint)
    holes = np.zeros_like(x)
    for cx, cy in ((0.2, 0.2), (0.8, 0.2), (0.2, 0.8), (0.8, 0.8)):
        holes = np.maximum(holes, 1 - smoothstep(0.011, 0.0135, np.hypot(x - cx, y - cy)))
    streaks = smoothstep(0.1, 0.9, noise(6, 1.2, 3, 300, (0.9, 12)))
    base = mix(color((140, 137, 130)), color((112, 110, 106)), (0.5 + 0.5 * soft)[..., None])
    base = base * (1 + 0.07 * fine + 0.05 * spots)[..., None]
    base = mix(base, color((88, 84, 77)), (0.3 * streaks)[..., None])
    base = base * (1 - 0.45 * pores - 0.5 * groove - 0.6 * holes)[..., None]
    height = 0.6 + 0.05 * soft + 0.035 * fine - 0.25 * pores - 0.55 * groove - 0.6 * holes
    save(folder, "concrete", base, height, 0.82 + 0.08 * fine + 0.1 * groove, depth=0.012)


def floor(folder):
    x, y = grid()
    fine, soft = noise(11, 0.45, 30), noise(12, 1.8)
    grain = noise(13, 0.0, 120, 420)
    stains = smoothstep(0.15, 0.75, noise(14, 1.6, 2))
    wear = smoothstep(0.0, 0.7, noise(15, 1.3, 3))
    crack_field = np.abs(noise(16, 1.35, 2, 200))
    cracks = (1 - smoothstep(0.004, 0.014, crack_field)) * smoothstep(0.25, 0.55, noise(17, 1.8))
    joint = np.minimum.reduce([x, 1 - x, y, 1 - y]) * 2
    groove = 1 - smoothstep(0.006, 0.011, joint)
    base = mix(color((104, 103, 100)), color((82, 81, 79)), (0.5 + 0.5 * soft)[..., None])
    base = base * (1 + 0.07 * fine + 0.09 * grain)[..., None]
    base = mix(base, color((56, 53, 49)), (0.45 * stains)[..., None])
    base = mix(base, color((126, 124, 119)), (0.22 * wear)[..., None])
    base = base * (1 - 0.6 * cracks - 0.6 * groove)[..., None]
    height = 0.7 + 0.03 * soft + 0.05 * grain + 0.03 * fine - 0.35 * cracks - 0.6 * groove
    save(folder, "floor", base, height, 0.86 - 0.22 * stains + 0.05 * grain, depth=0.009)


def brick(folder):
    x, y = grid()
    columns, rows = 8, 26
    warp = noise(21, 1.4, 6, 120) * 0.0022
    row = np.floor((y + warp) * rows)
    across = ((x + warp) * columns + 0.5 * (row % 2)) % columns
    column = np.floor(across)
    fx, fy = (across - column) * (2 / columns), (((y + warp) * rows) % 1) * (2 / rows)
    edge = np.minimum.reduce([fx, 2 / columns - fx, fy, 2 / rows - fy])
    ragged = edge + 0.0022 * noise(22, 0.7, 20)
    body = smoothstep(0.0045, 0.0095, ragged)
    random = np.random.default_rng(23)
    tone, hue, lift = (random.random((rows, columns))[row.astype(int) % rows, column.astype(int) % columns] for _ in range(3))
    fine, soft, pits = noise(24, 0.5, 30), noise(25, 1.7), smoothstep(0.45, 0.8, noise(26, 0.3, 40, 200))
    red = mix(color((134, 74, 55)), color((104, 60, 49)), tone[..., None])
    red = mix(red, color((151, 98, 70)), (0.55 * hue ** 2)[..., None])
    red = red * (1 + 0.1 * fine - 0.25 * pits)[..., None]
    mortar = color((139, 132, 121)) * (1 + 0.12 * fine)[..., None]
    base = mix(mortar, red, body[..., None])
    dirt = smoothstep(-0.2, 0.9, soft)
    base = mix(base, color((70, 62, 55)), (0.32 * dirt)[..., None])
    height = 0.28 + 0.03 * fine + body * (0.5 + 0.12 * (lift - 0.5) + 0.05 * fine - 0.12 * pits)
    save(folder, "brick", base, height, 0.9 - 0.06 * body, depth=0.016)


def plaster(folder):
    fine, soft, lumps = noise(31, 0.5, 40), noise(32, 1.8), noise(33, 0.9, 12, 160)
    patches = smoothstep(0.38, 0.46, noise(34, 1.5, 2) + 0.06 * noise(35, 0.6, 30))
    edge = np.clip(patches * (1 - patches) * 4, 0, 1)
    drops = smoothstep(0.2, 0.9, noise(36, 1.2, 3, 300, (0.8, 14)))
    paint = mix(color((178, 170, 151)), color((157, 149, 131)), (0.5 + 0.5 * soft)[..., None])
    paint = paint * (1 + 0.035 * fine + 0.04 * lumps)[..., None]
    paint = mix(paint, color((108, 99, 84)), (0.3 * drops)[..., None])
    below = color((126, 121, 112)) * (1 + 0.14 * fine)[..., None]
    base = mix(paint, below, patches[..., None]) * (1 - 0.25 * edge)[..., None]
    height = 0.6 + 0.09 * lumps + 0.05 * fine - patches * (0.3 - 0.06 * fine)
    save(folder, "plaster", base, height, 0.85 + 0.08 * patches, depth=0.008)


def wood(folder):
    x, y = grid()
    planks = 8
    plank = np.floor(y * planks).astype(int)
    fy = (y * planks) % 1
    random = np.random.default_rng(41)
    tone = random.random(planks)[plank]
    shift = random.integers(0, SIZE, planks)
    rings = np.zeros((SIZE, SIZE))
    grain_source, wave = noise(42, 1.15, 2, 500, (14, 1)), noise(43, 1.7, 1, 40, (4, 1))
    for i in range(planks):
        rows = plank[:, 0] == i
        rings[rows] = np.roll(grain_source, shift[i], 1)[rows] + 0.5 * np.sin(38 * np.roll(wave, shift[i], 1)[rows] + 30 * fy[rows])
    fibres = noise(44, 0.35, 40, 500, (18, 1))
    edge = np.minimum(fy, 1 - fy) * (2 / planks)
    gap = 1 - smoothstep(0.002, 0.007, edge + 0.0012 * noise(45, 0.8, 10))
    base = mix(color((149, 112, 70)), color((110, 78, 46)), np.clip(0.5 + 0.42 * rings, 0, 1)[..., None])
    base = base * (0.84 + 0.28 * tone + 0.09 * fibres)[..., None]
    grey = smoothstep(-0.1, 0.8, noise(46, 1.5, 2))
    base = mix(base, color((116, 104, 88)), (0.35 * grey)[..., None])
    base = base * (1 - 0.8 * gap)[..., None]
    height = 0.75 + 0.06 * rings + 0.07 * fibres - 0.7 * gap + 0.05 * (tone - 0.5)
    save(folder, "wood", base, height, 0.72 + 0.12 * grey + 0.05 * fibres, depth=0.010, meters=1.6)


def asphalt(folder):
    fine, soft = noise(51, 0.3, 60), noise(52, 1.6, 3)
    stones = smoothstep(0.1, 0.55, noise(53, 0.0, 90, 260))
    light = smoothstep(0.35, 0.8, noise(54, 0.0, 70, 200)) * stones
    worn = smoothstep(-0.1, 0.8, noise(55, 1.3, 4))
    base = mix(color((74, 73, 71)), color((97, 95, 91)), (0.6 * stones)[..., None])
    base = mix(base, color((140, 136, 128)), (0.6 * light)[..., None])
    base = mix(base, color((108, 105, 99)), (0.45 * worn)[..., None]) * (1 + 0.08 * fine + 0.07 * soft)[..., None]
    height = 0.45 + 0.32 * stones + 0.05 * fine
    save(folder, "asphalt", base, height, 0.92 - 0.12 * worn * stones, depth=0.006, meters=2.5)


def cladding(folder):
    """Trapezoidal steel sheets in a light paint. The parts of the map bring the color."""
    x, y = grid()
    ribs = 8
    fx = np.abs((x * ribs) % 1 - 0.5) * 2
    shape = smoothstep(0.38, 0.62, fx)
    fine, soft = noise(56, 0.5, 40), noise(57, 1.7)
    streaks = smoothstep(0.0, 0.9, noise(58, 1.0, 3, 300, (0.8, 16)))
    seam = 1 - smoothstep(0.002, 0.004, np.minimum(y, 1 - y))
    screws = 1 - smoothstep(0.0035, 0.0045, np.hypot((((x * ribs / 2) % 1) - 0.5) * 2 / ribs, ((y * 2) % 1 - 0.5) / 2))
    base = mix(color((214, 214, 210)), color((196, 196, 191)), (0.5 + 0.5 * soft)[..., None]) * (1 + 0.025 * fine)[..., None]
    base = mix(base, color((138, 130, 118)), (0.42 * streaks * (0.5 + 0.5 * (1 - shape)))[..., None])
    base = mix(base, color((120, 74, 48)), (0.7 * np.clip(blur(screws, 3) * 2 - screws, 0, 1))[..., None])
    base = base * (1 - 0.55 * seam - 0.45 * screws)[..., None]
    height = 0.15 + 0.7 * shape + 0.01 * soft - 0.1 * seam + 0.12 * screws
    save(folder, "cladding", base, height, 0.48 + 0.2 * streaks + 0.05 * soft, 0.1, depth=0.035)


def metal(folder, name, paint, dark, seed, first_chip=0.62):
    fine, soft = noise(seed, 0.5, 40), noise(seed + 1, 1.7)
    chips = smoothstep(first_chip, first_chip + 0.08, noise(seed + 2, 1.15, 5) + 0.12 * noise(seed + 3, 0.4, 60))
    halo = np.clip(blur(chips, 7) * 1.7 - chips, 0, 1)
    scratches = np.zeros((SIZE, SIZE))
    for i, stretch in enumerate(((40, 1), (1, 40), (30, 2))):
        scratches = np.maximum(scratches, smoothstep(0.86, 1.0, noise(seed + 5 + i, 0.4, 20, 900, stretch)))
    base = mix(color(paint), color(dark), (0.5 + 0.4 * soft)[..., None]) * (1 + 0.03 * fine)[..., None]
    base = mix(base, color((168, 166, 160)), (0.35 * scratches)[..., None])
    rust = mix(color((94, 56, 34)), color((62, 45, 36)), (0.5 + 0.5 * fine)[..., None])
    base = mix(mix(base, rust, (0.55 * halo)[..., None]), rust, chips[..., None])
    height = 0.6 + 0.02 * soft + 0.012 * fine - chips * (0.2 - 0.1 * fine) - 0.08 * scratches
    save(folder, name, base, height, 0.5 + 0.06 * soft + 0.38 * chips + 0.15 * halo, 0.15 * (1 - chips), depth=0.004)


if __name__ == "__main__":
    target = sys.argv[1]
    os.makedirs(target, exist_ok=True)
    concrete(target)
    floor(target)
    brick(target)
    plaster(target)
    wood(target)
    metal(target, "metal_green", (74, 92, 78), (58, 74, 64), 60)
    metal(target, "metal_blue", (62, 84, 108), (48, 66, 88), 80)
    metal(target, "metal_light", (218, 218, 214), (196, 196, 191), 100, 0.98)
    asphalt(target)
    cladding(target)
