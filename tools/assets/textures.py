"""Calculates the surface textures of the base game. All patterns are generated, nothing is taken from elsewhere.

Usage: python textures.py <output folder>
Writes <name>_albedo.jpg, <name>_normal.jpg and <name>_orm.jpg (occlusion, roughness, metal), all seamless.
"""
import math
import os
import sys

import numpy as np
from PIL import Image
from scipy.spatial import cKDTree

SIZE = 1024


def noise(seed, exponent=1.0, low=1, high=None, stretch=(1, 1), turn=0.0):
    """Seamless noise from random waves, scaled to -1..1. A higher exponent makes it softer. turn: angle of a stretched pattern."""
    random = np.random.default_rng(seed)
    y = np.fft.fftfreq(SIZE)[:, None] * SIZE
    x = np.fft.rfftfreq(SIZE)[None, :] * SIZE
    x, y = (x * np.cos(turn) + y * np.sin(turn)) * stretch[0], (y * np.cos(turn) - x * np.sin(turn)) * stretch[1]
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


RELIEF = ("setts", "paving", "rubble", "slabs", "brick", "roof_tiles", "ballast")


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
    if name in RELIEF:
        low, high = np.percentile(height, (0.5, 99.8))
        flat = np.clip((height - low) / (high - low), 0, 1)
        Image.fromarray((flat * 255 + 0.5).astype(np.uint8)).save(os.path.join(folder, f"{name}_height.jpg"), quality=90)
        print(name, "depth", round(float(depth * (high - low)), 4))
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


def epoxy(folder):
    """The painted floor of a hall: smooth, light grey, with tracks of tyres and scratches."""
    soft, fine, orange = noise(311, 1.9), noise(312, 0.5, 30), noise(313, 0.3, 90, 260)
    dull = smoothstep(0.0, 0.8, noise(314, 1.4, 2, 120))
    tracks = smoothstep(0.35, 0.95, noise(315, 1.2, 2, 200, (9, 0.7), 0.4)) + smoothstep(0.4, 0.95, noise(316, 1.2, 2, 200, (0.7, 9), 0.3))
    scratch = smoothstep(0.62, 0.85, noise(317, 0.4, 20, 400, (0.4, 14), 0.9)) + smoothstep(0.62, 0.85, noise(318, 0.4, 20, 400, (0.4, 14), 2.3))
    chips = smoothstep(0.78, 0.84, noise(319, 0.9, 12, 300)) * smoothstep(0.1, 0.5, noise(320, 1.6))
    base = mix(color((168, 171, 170)), color((152, 155, 154)), (0.5 + 0.5 * soft)[..., None]) * (1 + 0.025 * fine)[..., None]
    base = mix(base, color((112, 111, 107)), np.clip(0.18 * dull + 0.3 * tracks, 0, 0.6)[..., None])
    base = mix(base, color((190, 191, 188)), np.clip(0.3 * scratch, 0, 0.4)[..., None])
    base = mix(base, color((118, 114, 106)), chips[..., None])
    height = 0.7 + 0.05 * soft + 0.03 * orange - 0.08 * np.clip(scratch, 0, 1) - 0.4 * chips
    save(folder, "epoxy", base, height, np.clip(0.3 + 0.16 * dull + 0.14 * tracks + 0.16 * scratch + 0.4 * chips, 0.26, 0.9), depth=0.002, meters=4.0)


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


def stucco(folder):
    """Lime plaster in an almost white tone, for painted houses and for mud brick. The parts of the map bring the color.

    Four meters in one picture: traces of the trowel, places that were mended, washed out grain and fine cracks.
    The color stays calm, the differences are in the relief.
    """
    fine, soft, lumps = noise(61, 0.35, 90), noise(62, 1.8), noise(63, 1.1, 8, 90)
    # The hand moved in another direction in every patch.
    strokes, best = np.zeros((SIZE, SIZE)), np.full((SIZE, SIZE), -9.0)
    for i, turn in enumerate((0.3, 0.95, 1.7, 2.4, 2.9)):
        patch = noise(640 + i, 1.7, 3, 40)
        part = noise(650 + i, 1.0, 14, 260, (1, 6), turn)
        strokes, best = mix(strokes, part, smoothstep(-0.05, 0.05, patch - best)), np.maximum(best, patch)
    arcs = np.sin(46 * noise(66, 2.0, 1, 14)) * smoothstep(0.0, 0.5, noise(67, 1.6, 2))
    washed = smoothstep(0.1, 0.6, noise(68, 1.2, 4))
    grains = smoothstep(0.35, 0.75, noise(69, 0.1, 150, 450)) * (0.35 + 0.65 * washed)
    mended = smoothstep(0.52, 0.535, noise(70, 1.75, 2) + 0.03 * lumps)
    rim = np.clip(mended * (1 - mended) * 4, 0, 1)
    field = np.abs(noise(660, 1.45, 4, 260))
    cracks = (1 - smoothstep(0.001, 0.0055, field)) * smoothstep(0.2, 0.5, noise(661, 1.8, 2))
    chips = smoothstep(0.94, 1.0, noise(662, 1.0, 8, 90))
    base = mix(color((221, 217, 209)), color((212, 207, 198)), (0.5 + 0.5 * soft)[..., None])
    base = mix(base, color((214, 212, 207)), (0.6 * mended)[..., None])
    base = base * (1 + 0.03 * fine + 0.012 * lumps + 0.014 * strokes - 0.08 * grains - 0.42 * cracks - 0.07 * rim - 0.13 * chips)[..., None]
    height = 0.55 + 0.07 * lumps + 0.13 * strokes * (1 - 0.6 * washed) + 0.035 * arcs + 0.04 * fine + 0.1 * grains + 0.05 * mended - 0.3 * cracks - 0.22 * chips
    save(folder, "stucco", base, height, 0.9 + 0.05 * fine - 0.1 * mended + 0.04 * washed, depth=0.024, meters=4.0)


def sand(folder):
    """Five meters of trodden sand: ripples, old footprints, small stones and firm places."""
    x, y = grid()
    random = np.random.default_rng(70)
    fine, soft = noise(71, 0.25, 90), noise(72, 1.7)
    bend = noise(73, 1.9, 1, 10)
    ripples = np.sin(2 * np.pi * (26 * y + 2.4 * bend)) * smoothstep(-0.1, 0.6, noise(74, 1.6, 2))
    firm = smoothstep(0.1, 0.7, noise(78, 1.4, 3))
    stones = smoothstep(0.74, 0.85, noise(75, 0.35, 40, 150))
    pebbles = smoothstep(0.78, 0.86, noise(76, 0.8, 10, 60))
    steps = np.zeros((SIZE, SIZE))
    for _ in range(26):
        cx, cy, turn = random.random(), random.random(), random.uniform(0, 6.28)
        dx, dy = (x - cx + 0.5) % 1 - 0.5, (y - cy + 0.5) % 1 - 0.5
        u, v = dx * np.cos(turn) + dy * np.sin(turn), -dx * np.sin(turn) + dy * np.cos(turn)
        steps = np.maximum(steps, np.exp(-((u / 0.026) ** 4 + (v / 0.0105) ** 4)))
    base = mix(color((206, 178, 136)), color((180, 149, 108)), (0.5 + 0.5 * soft)[..., None])
    base = mix(base, color((168, 142, 108)), (0.35 * firm)[..., None])
    base = base * (1 + 0.07 * fine + 0.04 * ripples - 0.035 * steps)[..., None]
    base = mix(base, color((146, 130, 110)), (0.7 * np.maximum(stones, pebbles))[..., None])
    height = 0.45 + 0.07 * ripples * (1 - firm) + 0.045 * fine + 0.12 * soft + 0.2 * stones + 0.32 * pebbles - 0.2 * steps
    save(folder, "sand", base, height, 0.95 - 0.08 * firm, depth=0.026, meters=5.0)


def stones(points, wave=0.0, stretch=1.0):
    """Seamless cells around points in 0..1. Returns the number of the cell, the distance to its border and the place inside it.

    stretch > 1 makes the cells wider than high. wave bends the borders.
    """
    x, y = grid()
    px, py = x + wave, y + np.roll(wave, SIZE // 3, 0) if np.ndim(wave) else y
    scale = np.array((1.0, stretch))
    copies = np.concatenate([points + (i, j) for i in (-1, 0, 1) for j in (-1, 0, 1)]) * scale
    here = np.stack([px.ravel(), py.ravel()], 1) * scale
    _, near = cKDTree(copies).query(here, 7, workers=2)
    first = copies[near[:, 0]]
    border = np.full(len(here), 9.0)
    for k in range(1, 7):
        other = copies[near[:, k]]
        way = other - first
        border = np.minimum(border, np.einsum("ij,ij->i", (first + other) / 2 - here, way) / np.linalg.norm(way, axis=1))
    inside = (here - first) / scale
    return (near[:, 0] % len(points)).reshape(x.shape), border.reshape(x.shape), inside[:, 0].reshape(x.shape), inside[:, 1].reshape(x.shape)


def courses(random, rows, columns, wave, spread=0.3, corner=(0.1, 0.3), tall=0.12):
    """Stones in rows: number of the stone, distance to its edge with round corners, place inside it from -0.5 to 0.5.

    columns: from, to. corner: radius as a part of the height of a row.
    """
    x, y = grid()
    px, py = (x + wave) % 1, (y + np.roll(wave, SIZE // 3, 1)) % 1
    edges = np.concatenate([[0], np.cumsum(random.uniform(1 - tall, 1 + tall, rows))])
    edges /= edges[-1]
    row = np.clip(np.searchsorted(edges, py, side="right") - 1, 0, rows - 1)
    cell, gap, u, v = np.zeros((SIZE, SIZE), dtype=int), np.zeros((SIZE, SIZE)), np.zeros((SIZE, SIZE)), np.zeros((SIZE, SIZE))
    first = 0
    for i in range(rows):
        count = int(random.integers(columns[0], columns[1] + 1))
        cuts = np.concatenate([[0], np.cumsum(random.uniform(1 - spread, 1 + spread, count))])
        cuts /= cuts[-1]
        here = row == i
        along = (px[here] + random.random()) % 1
        number = np.clip(np.searchsorted(cuts, along, side="right") - 1, 0, count - 1)
        wide, high = (cuts[number + 1] - cuts[number]) / 2, (edges[i + 1] - edges[i]) / 2
        a, b = along - cuts[number] - wide, py[here] - edges[i] - high
        # Every stone is turned and shaped a little differently.
        a, b = a + b * random.uniform(-0.1, 0.1, count)[number], b + a * random.uniform(-0.07, 0.07, count)[number]
        radius = random.uniform(*corner, count)[number] / rows
        p, q = np.abs(a) - wide + radius, np.abs(b) - high + radius
        gap[here] = radius - np.hypot(np.maximum(p, 0), np.maximum(q, 0)) - np.minimum(np.maximum(p, q), 0)
        cell[here], u[here], v[here] = first + number, a / (2 * wide), b / (2 * high)
        first += count
    return cell, gap, u, v, first


def paving(folder):
    """Three meters of worn flagstones without rows. Sand lies in the joints and covers parts of the stones."""
    random = np.random.default_rng(81)
    points = random.random((70, 2))
    for _ in range(3):
        # Evens out the sizes a little, but not completely
        copies = np.concatenate([points + (i, j) for i in (-1, 0, 1) for j in (-1, 0, 1)])
        _, near = cKDTree(copies).query(points, 5)
        push = (points[:, None] - copies[near[:, 1:]]) / np.maximum(np.linalg.norm(points[:, None] - copies[near[:, 1:]], axis=2, keepdims=True), 1e-6) ** 2
        points = (points + 0.0014 * push.sum(1)) % 1
    cell, gap, u, v = stones(points, noise(82, 1.35, 5, 120) * 0.008)
    tone, warm, lift = (random.random(len(points))[cell] for _ in range(3))
    slope = random.uniform(-1, 1, (2, len(points)))
    fine, soft, hollow = noise(83, 0.4, 60), noise(84, 1.6, 3), noise(87, 1.2, 8, 90)
    pits = smoothstep(0.5, 0.8, noise(85, 0.35, 50, 240))
    cracks = (1 - smoothstep(0.003, 0.011, np.abs(noise(88, 1.4, 5, 200)))) * (random.random(len(points)) < 0.16)[cell]
    ragged = gap + 0.0016 * noise(86, 1.0, 16, 160)
    stone = smoothstep(0.0006, 0.0036, ragged)
    round_edge = smoothstep(0.0, 0.022, ragged)
    base = mix(color((190, 172, 146)), color((162, 146, 124)), tone[..., None])
    base = mix(base, color((178, 158, 132)), (0.7 * warm ** 2)[..., None])
    base = base * (1 + 0.05 * fine + 0.04 * soft + 0.05 * hollow - 0.16 * pits - 0.4 * cracks)[..., None]
    loose = color((184, 161, 129)) * (1 + 0.08 * fine)[..., None]
    height = 0.3 + stone * (0.12 + 0.2 * round_edge + 0.09 * (lift - 0.5) + 0.5 * (slope[0][cell] * u + slope[1][cell] * v) + 0.07 * hollow + 0.02 * fine - 0.08 * pits - 0.15 * cracks)
    # Sand fills everything below its own soft surface.
    level = 0.45 + 0.2 * noise(89, 1.6, 2, 40) + 0.03 * fine
    covered = smoothstep(-0.02, 0.05, level - height)
    base = mix(base, loose, (0.88 * covered)[..., None])
    base = base * (1 - 0.13 * (1 - stone))[..., None]
    height = np.maximum(height, level * covered + height * (1 - covered))
    save(folder, "paving", base, height, 0.93 - 0.2 * (1 - covered) * smoothstep(-0.2, 0.7, hollow), depth=0.034, meters=3.0)


def slabs(folder):
    """Three meters of concrete slabs, 50 cm each, with thin joints. Single slabs are newer, stained, cracked or sunk a little."""
    x, y = grid()
    count = 6
    random = np.random.default_rng(181)
    wave = noise(182, 1.4, 10, 160) * 0.0004
    px, py = (x + wave) * count, (y - wave) * count
    row, column = np.floor(py).astype(int) % count, np.floor(px).astype(int) % count
    fx, fy = px % 1, py % 1
    tone, warm, lift = (random.random((count, count))[row, column] for _ in range(3))
    lean = random.uniform(-1, 1, (2, count, count))[:, row, column]
    edge = np.minimum.reduce([fx, 1 - fx, fy, 1 - fy]) * 0.5
    side, high = np.minimum(fx, 1 - fx) * 0.5, np.minimum(fy, 1 - fy) * 0.5
    # A few corners are broken off.
    corner = (random.random((count * 2, count * 2)) < 0.07)[(np.floor(py * 2).astype(int)) % (count * 2), (np.floor(px * 2).astype(int)) % (count * 2)]
    lost = corner * (1 - smoothstep(0.028, 0.033, side + high + 0.006 * noise(183, 0.8, 20)))
    slab = smoothstep(0.0025, 0.0062, edge + 0.0008 * noise(184, 0.6, 40))
    fine, soft, grit = noise(185, 0.3, 80), noise(186, 1.6, 3), smoothstep(0.35, 0.75, noise(187, 0.0, 140, 420))
    stains = smoothstep(0.25, 0.8, noise(188, 1.4, 3))
    cracks = (1 - smoothstep(0.002, 0.008, np.abs(noise(189, 1.5, 3, 200)))) * (random.random((count, count)) < 0.11)[row, column]
    moss = smoothstep(0.35, 0.75, noise(190, 1.3, 3)) * (1 - slab)
    base = mix(color((178, 175, 168)), color((157, 154, 147)), tone[..., None])
    base = mix(base, color((178, 168, 152)), (0.45 * warm ** 2)[..., None])
    base = base * (1 + 0.05 * fine + 0.04 * soft - 0.1 * grit - 0.1 * stains - 0.4 * cracks - 0.16 * lost)[..., None]
    joint = mix(color((144, 139, 129)), color((112, 118, 86)), (0.7 * moss)[..., None]) * (1 + 0.12 * fine)[..., None]
    base = mix(joint, base, slab[..., None])
    height = 0.3 + slab * (0.42 + 0.1 * (lift - 0.5) + 0.07 * (lean[0] * (fx - 0.5) + lean[1] * (fy - 0.5)) + 0.03 * fine + 0.05 * grit - 0.2 * cracks - 0.3 * lost)
    save(folder, "slabs", base, height, 0.88 - 0.12 * stains + 0.04 * fine, depth=0.014, meters=3.0)


def setts(folder):
    """Two meters of small granite setts, about 10 cm, laid by hand in rows that swing a little."""
    random = np.random.default_rng(191)
    cell, gap, u, v, count = courses(random, 20, (17, 21), noise(192, 1.7, 2, 9) * 0.004 + noise(1920, 1.3, 12, 90) * 0.0011)
    tone, warm, lift = (random.random(count)[cell] for _ in range(3))
    fine, soft, speckle = noise(193, 0.4, 60), noise(194, 1.6, 2), noise(195, 0.0, 150, 460)
    ragged = gap + 0.0007 * noise(196, 1.0, 20, 200)
    stone = smoothstep(0.0008, 0.0034, ragged)
    head = 1 - (1 - np.clip(ragged / 0.02, 0, 1)) ** 2.4
    moss = smoothstep(0.2, 0.7, noise(197, 1.4, 2))
    base = mix(color((158, 153, 145)), color((118, 116, 113)), tone[..., None])
    base = mix(base, color((160, 140, 120)), (0.55 * warm ** 3)[..., None])
    base = base * (1 + 0.05 * fine + 0.04 * soft + 0.1 * speckle)[..., None]
    joint = mix(color((124, 117, 105)), color((104, 108, 80)), (0.6 * moss)[..., None]) * (1 + 0.16 * fine)[..., None]
    base = mix(joint, base * (0.88 + 0.12 * head)[..., None], stone[..., None])
    height = 0.3 + stone * (0.12 + 0.42 * head + 0.16 * (lift - 0.5) + 0.03 * fine + 0.02 * speckle)
    save(folder, "setts", base, height, 0.9 - 0.26 * stone * smoothstep(0.5, 1.0, head), depth=0.02, meters=2.0)


def ballast(folder):
    """Two meters of crushed stone between the tracks of a railway: angular pieces of three to seven centimeters that lie on each other."""
    random = np.random.default_rng(221)
    height, owner = np.full((SIZE, SIZE), -1.0), np.zeros((SIZE, SIZE), int)
    facet = np.zeros((SIZE, SIZE))
    count, scale = 5600, SIZE / 2.0
    for i in range(count):
        radius = random.uniform(0.016, 0.036) * (1.15 if i % 5 == 0 else 1)
        reach = int(radius * 1.5 * scale) + 2
        cx, cy = random.integers(0, SIZE, 2)
        offsets = np.arange(-reach, reach + 1)
        px, py = np.meshgrid(offsets / scale, offsets / scale)
        # The stone is what lies below all of its faces: a few steep ones around it and three on top.
        turns = np.sort(random.uniform(0, 2 * np.pi, 7))
        planes = [((radius * random.uniform(0.72, 1.05) - px * np.cos(t) - py * np.sin(t)) * random.uniform(1.6, 3.0)) for t in turns]
        planes += [radius * random.uniform(0.5, 0.75) + px * random.normal(0, 0.3) + py * random.normal(0, 0.3) for _ in range(3)]
        planes = np.array(planes)
        body = planes.min(0)
        top = body + random.uniform(0.0, 0.03)
        rows, columns = (cy + offsets) % SIZE, (cx + offsets) % SIZE
        patch = np.ix_(rows, columns)
        higher = (body > 0) & (top > height[patch])
        height[patch] = np.where(higher, top, height[patch])
        owner[patch] = np.where(higher, i + 1, owner[patch])
        facet[patch] = np.where(higher, planes.argmin(0) % 5, facet[patch])
    height = np.clip(height, 0, None) / 0.06
    tone, warm, rust = (random.random(count + 1)[owner] for _ in range(3))
    fine, soft, speckle = noise(222, 0.5, 60), noise(223, 1.6, 2), noise(224, 0.1, 140, 460)
    base = mix(color((150, 146, 140)), color((92, 90, 90)), tone[..., None])
    base = mix(base, color((150, 128, 108)), (0.7 * warm ** 2)[..., None])
    base = mix(base, color((118, 78, 56)), (0.55 * smoothstep(0.78, 1.0, rust))[..., None])
    base = base * (1 + 0.06 * fine + 0.09 * speckle + 0.05 * soft + 0.03 * (facet - 2))[..., None]
    base = base * (0.36 + 0.64 * smoothstep(0.05, 0.62, height))[..., None]
    save(folder, "ballast", base, height + 0.012 * fine, 0.93 - 0.05 * tone, depth=0.055, meters=2.0)


def tread(folder):
    """Steel plate with raised grains in both directions, as on the decks of ships."""
    meters, count = 1.2, 40
    x, y = np.meshgrid((np.arange(SIZE) + 0.5) / SIZE * count, (np.arange(SIZE) + 0.5) / SIZE * count)
    column, row = np.floor(x), np.floor(y)
    # Every other grain is turned by a quarter.
    turn = np.where((column + row) % 2 == 0, 1, -1) * math.pi / 4
    dx, dy = x - column - 0.5, y - row - 0.5
    along, across = dx * np.cos(turn) + dy * np.sin(turn), -dx * np.sin(turn) + dy * np.cos(turn)
    grain = smoothstep(1.0, 0.45, np.sqrt((along / 0.47) ** 2 + (across / 0.17) ** 2))
    soft, fine = noise(911, 1.4, 1, 24), noise(912, 0.6, 20)
    worn = smoothstep(0.35, 0.8, soft)
    base = np.array((0.62, 0.63, 0.64)) * (0.86 + 0.1 * soft + 0.05 * fine)[..., None]
    base = mix(base, np.array((0.84, 0.85, 0.86)) * np.ones_like(base), (grain * (0.35 + 0.12 * worn))[..., None])
    base = mix(base, np.array((0.42, 0.41, 0.4)) * np.ones_like(base), ((1 - grain) * (0.3 - 0.1 * worn))[..., None])
    save(folder, "tread", base, grain * 0.9 + 0.1 * soft, 0.5 - 0.06 * grain + 0.06 * (1 - worn), 0.3, depth=0.0022, meters=meters)


def rubble(folder):
    """Masonry of field stones in rough layers with light, partly washed out mortar. Two and a half meters."""
    random = np.random.default_rng(201)
    cell, gap, u, v, count = courses(random, 14, (7, 11), noise(202, 1.5, 3, 60) * 0.006, 0.5, (0.18, 0.5), 0.35)
    tone, warm, lift = (random.random(count)[cell] for _ in range(3))
    lean = random.uniform(-1, 1, (2, count))
    fine, soft, hollow = noise(203, 0.45, 50), noise(204, 1.6, 2), noise(205, 1.1, 12, 140)
    pits = smoothstep(0.5, 0.8, noise(206, 0.35, 50, 260))
    ragged = gap + 0.0028 * noise(207, 1.1, 10, 160)
    stone = smoothstep(0.0012, 0.0066, ragged)
    head = smoothstep(0.0, 0.034, ragged)
    base = mix(color((186, 174, 152)), color((146, 138, 124)), tone[..., None])
    base = mix(base, color((184, 152, 118)), (0.5 * warm ** 2)[..., None])
    base = base * (1 + 0.06 * fine + 0.04 * soft + 0.07 * hollow - 0.17 * pits)[..., None]
    mortar = color((168, 159, 142)) * (1 + 0.09 * fine + 0.05 * soft)[..., None]
    washed = smoothstep(0.0, 0.7, noise(208, 1.4, 3))
    base = mix(mortar * (1 - 0.22 * washed)[..., None], base, stone[..., None])
    height = 0.42 - 0.14 * washed + 0.03 * fine + stone * (0.1 + 0.14 * washed + 0.14 * head + 0.12 * (lift - 0.5) + 0.09 * (lean[0][cell] * u + lean[1][cell] * v) + 0.1 * hollow - 0.08 * pits)
    save(folder, "rubble", base, height, 0.93 - 0.05 * stone, depth=0.045, meters=2.5)


def tiles(folder):
    """Square tiles of a swimming pool, almost white. The parts of the map bring the color."""
    x, y = grid()
    count = 8
    random = np.random.default_rng(91)
    tone = random.random((count, count))[(y * count).astype(int), (x * count).astype(int)]
    fx, fy = (x * count) % 1, (y * count) % 1
    edge = np.minimum.reduce([fx, 1 - fx, fy, 1 - fy])
    tile = smoothstep(0.022, 0.045, edge)
    fine, soft = noise(92, 0.6, 30), noise(93, 1.6)
    dirt = smoothstep(0.1, 0.9, noise(94, 1.3, 3))
    base = mix(color((232, 234, 232)), color((214, 218, 217)), tone[..., None]) * (1 + 0.012 * fine)[..., None]
    joint = mix(color((168, 168, 162)), color((122, 120, 112)), dirt[..., None])
    base = mix(joint, base, tile[..., None])
    save(folder, "tiles", base, 0.4 + 0.4 * tile + 0.02 * soft, 0.75 - 0.55 * tile + 0.12 * dirt * tile, depth=0.004, meters=1.2)


def grass(folder):
    """Four meters of lawn: blades in all directions, clover, dry and worn places."""
    fine, soft = noise(95, 0.15, 120), noise(96, 1.5, 3)
    blades = noise(97, 0.3, 60, 500, (1, 5)) * 0.45 + noise(98, 0.3, 60, 500, (4, 1)) * 0.35 + noise(980, 0.3, 60, 500) * 0.35
    dry, clover = smoothstep(0.05, 0.9, noise(99, 1.35, 3)), smoothstep(0.42, 0.62, noise(990, 0.9, 6, 60))
    bare = smoothstep(0.6, 0.8, noise(991, 1.3, 4))
    base = mix(color((60, 82, 34)), color((112, 130, 60)), np.clip(0.5 + 0.6 * blades, 0, 1)[..., None])
    base = mix(base, color((156, 144, 90)), (0.5 * dry * np.clip(0.55 + 0.5 * blades, 0, 1))[..., None])
    base = mix(base, color((70, 104, 48)), (0.4 * clover)[..., None])
    base = mix(base, color((118, 98, 70)), (0.6 * bare)[..., None]) * (1 + 0.14 * fine + 0.09 * soft)[..., None]
    save(folder, "grass", base, 0.5 + 0.26 * blades + 0.08 * fine + 0.1 * clover - 0.15 * bare, 0.94, depth=0.03, meters=4.0)


def roof_tiles(folder):
    """Rows of clay tiles, upright on walls and seen from above on roofs."""
    x, y = grid()
    columns, rows = 10, 7
    random = np.random.default_rng(101)
    row = np.floor(y * rows).astype(int)
    column = np.floor(x * columns).astype(int)
    tone, hue = (random.random((rows, columns))[row, column] for _ in range(2))
    fx, fy = (x * columns) % 1, (y * rows) % 1
    round_top = np.sqrt(np.clip(1 - ((fx - 0.5) * 2) ** 2, 0, 1))
    lip = smoothstep(0.0, 0.05, fy) * (1 - smoothstep(0.97, 1.0, fy))
    fine, soft, moss = noise(102, 0.5, 30), noise(103, 1.6), smoothstep(0.35, 0.9, noise(104, 1.2, 4))
    base = mix(color((178, 98, 62)), color((142, 76, 52)), tone[..., None])
    base = mix(base, color((200, 142, 98)), (0.5 * hue ** 2)[..., None])
    base = base * ((0.5 + 0.5 * round_top) * (0.6 + 0.4 * lip) * (1 + 0.08 * fine + 0.06 * soft))[..., None]
    base = mix(base, color((92, 88, 62)), (0.35 * moss)[..., None])
    save(folder, "roof_tiles", base, 0.1 + 0.55 * round_top + 0.22 * fy * lip + 0.02 * fine, 0.9, depth=0.05)


def plastic(folder):
    """Molded plastic, almost white: a fine grain and a few scratches. The parts of the map bring the color."""
    fine, soft = noise(121, 0.35, 60), noise(122, 1.7)
    worn = smoothstep(0.35, 1.0, noise(123, 1.4, 3))
    scratch = smoothstep(2.3, 3.0, noise(124, 0.5, 8, stretch=(14, 1), turn=0.5)) + smoothstep(2.4, 3.1, noise(125, 0.5, 8, stretch=(14, 1), turn=-0.8))
    base = color((234, 236, 235)) * (1 + 0.012 * fine + 0.012 * soft - 0.05 * worn - 0.05 * np.clip(scratch, 0, 1))[..., None]
    save(folder, "plastic", base, 0.5 + 0.05 * fine - 0.1 * np.clip(scratch, 0, 1), 0.46 + 0.05 * soft + 0.12 * worn, depth=0.002, meters=1.6)


def circuit(folder):
    """Printed circuit board: green-blue varnish over copper tracks in bundles, with plated holes."""
    from PIL import Image, ImageDraw
    random = np.random.default_rng(111)
    fine = 2
    size = SIZE * fine
    tracks, rings, holes = (Image.new("L", (size, size)) for _ in range(3))
    draw, draw_ring, draw_hole = (ImageDraw.Draw(image) for image in (tracks, rings, holes))
    step = size // 64

    def everywhere(paint):
        # Whatever leaves the picture on one side comes back on the other.
        for dx in (-size, 0, size):
            for dy in (-size, 0, size):
                paint(dx, dy)

    taken, placed = np.zeros((128, 128), dtype=bool), 0
    for _ in range(900):
        x, y = random.integers(0, 64, 2) * step
        count, first, second, side = int(random.integers(2, 7)), int(random.integers(8, 22)) * step, int(random.integers(8, 24)) * step, int(random.choice((-1, 1)))
        slope, upright = int(random.integers(3, 9)) * step, random.random() < 0.5
        bundle = []
        for i in range(count):
            o = i * step * 1.5
            points = [(x + o, y), (x + o, y + first - side * o * 0.41), (x + o + side * slope, y + first - side * o * 0.41 + slope), (x + o + side * slope, y + first + slope + second)]
            points = [(b, a) for a, b in points] if upright else points
            bundle.append(points)
        # Tracks of one layer never cross. A small picture shows what is taken already.
        trial = Image.new("L", (128, 128))
        pen = ImageDraw.Draw(trial)
        share = 128 / size
        for points in bundle:
            everywhere(lambda dx, dy: pen.line([((a + dx) * share, (b + dy) * share) for a, b in points], fill=255, width=6))
        trial = np.asarray(trial) > 0
        if (trial & taken).any():
            continue
        taken |= trial
        placed += 1
        for points in bundle:
            everywhere(lambda dx, dy: draw.line([(a + dx, b + dy) for a, b in points], fill=255, width=round(step * 0.5), joint="curve"))
            for a, b in (points[0], points[-1]):
                everywhere(lambda dx, dy: draw_ring.ellipse((a + dx - step * 0.55, b + dy - step * 0.55, a + dx + step * 0.55, b + dy + step * 0.55), fill=255))
                everywhere(lambda dx, dy: draw_hole.ellipse((a + dx - step * 0.25, b + dy - step * 0.25, a + dx + step * 0.25, b + dy + step * 0.25), fill=255))
        if placed == 22:
            break
    track, ring, hole = (np.asarray(image.resize((SIZE, SIZE), Image.LANCZOS), dtype=float) / 255 for image in (tracks, rings, holes))
    small, soft, dust = noise(112, 0.6, 30), noise(113, 1.6), smoothstep(0.3, 1.0, noise(114, 1.4, 3))
    base = mix(color((26, 78, 88)), color((58, 124, 132)), track[..., None]) * (1 + 0.02 * small + 0.05 * soft)[..., None]
    base = mix(base, color((206, 168, 84)), ring[..., None])
    base = mix(base, color((14, 22, 24)), hole[..., None])
    base = mix(base, color((150, 156, 150)), (0.14 * dust * (1 - ring))[..., None])
    save(folder, "circuit", base, 0.4 + 0.25 * np.maximum(track, ring) - 0.4 * hole + 0.01 * small, 0.42 + 0.22 * dust - 0.1 * ring, ring * (1 - hole), depth=0.006, meters=5.0)


if __name__ == "__main__":
    target = sys.argv[1]
    os.makedirs(target, exist_ok=True)
    concrete(target)
    floor(target)
    epoxy(target)
    brick(target)
    plaster(target)
    wood(target)
    metal(target, "metal_green", (74, 92, 78), (58, 74, 64), 60)
    metal(target, "metal_blue", (62, 84, 108), (48, 66, 88), 80)
    metal(target, "metal_light", (218, 218, 214), (196, 196, 191), 100, 0.98)
    asphalt(target)
    cladding(target)
    stucco(target)
    sand(target)
    paving(target)
    slabs(target)
    setts(target)
    ballast(target)
    rubble(target)
    tread(target)
    tiles(target)
    grass(target)
    roof_tiles(target)
    circuit(target)
    plastic(target)
