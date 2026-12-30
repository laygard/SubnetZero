"""Builds a chick and a feather that flies when a chicken had a fright. The hens of the game come from photo_hen.py.

Usage: python props_animals.py <mods/base/assets/props> [--hens]
With --hens it also builds the older, drawn hens and overwrites those of photo_hen.py.
The parts have the names that the game moves by itself (see docs/MODS.md): body, head, wing_l, wing_r, leg_l and leg_r.
All coordinates are those of the game: meters, y up, the beak points to -z. The origin lies in the middle.
"""
import math
import os
import sys

import numpy as np
from PIL import Image, ImageDraw

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from geometry import Mesh, linear, quads, unit  # noqa: E402

SIZE = 512
random = np.random.default_rng(61)

# Color of a feather at its root, at its edge, and the tint of the tail, the neck and the legs
KINDS = {
    "chicken_white": {"root": (246, 238, 220), "edge": (255, 253, 246), "neck": (250, 246, 234), "tail": (236, 230, 216), "leg": (222, 168, 62), "spots": 0.0},
    "chicken_brown": {"root": (112, 58, 28), "edge": (178, 102, 50), "neck": (206, 126, 58), "tail": (62, 38, 26), "leg": (212, 164, 74), "spots": 0.0},
    "chicken_black": {"root": (28, 28, 32), "edge": (62, 62, 66), "neck": (214, 210, 200), "tail": (34, 36, 42), "leg": (150, 142, 122), "spots": 0.55},
}
HIGH, HIGH_CHICK = 0.44, 0.13


def noise(shape, step, seed):
    """Soft noise from -1 to 1 that fits together at its edges."""
    grid = np.random.default_rng(seed).uniform(-1, 1, (shape[0] // step, shape[1] // step))
    image = Image.fromarray(np.tile(grid, (3, 3)).astype(np.float32)).resize((shape[1] * 3, shape[0] * 3), Image.BICUBIC)
    return np.asarray(image)[shape[0]:2 * shape[0], shape[1]:2 * shape[1]]


def plumage(kind, columns, rows, long, seed):
    """Overlapping feathers whose tips point down in the picture: color and height."""
    y, x = np.mgrid[0:SIZE, 0:SIZE] / SIZE
    color, height, done = np.zeros((SIZE, SIZE, 3)), np.zeros((SIZE, SIZE)), np.zeros((SIZE, SIZE), dtype=bool)
    root, edge = np.array(kind["root"], dtype=float), np.array(kind["edge"], dtype=float)
    wobble = 0.05 * noise((SIZE, SIZE), 32, seed)
    # The row that lies on top comes first. A feather is as long as several rows.
    for back in range(-1, math.ceil(long) + 1):
        row = np.floor(y * rows) - back
        shift = 0.5 * (row % 2)
        column = np.floor(x * columns + shift)
        u = (x * columns + shift) % 1 * 2 - 1 + wobble
        v = (y * rows - row) / long
        number = (column % columns) * 37 + (row % rows) * 101 + seed
        luck = np.modf(np.abs(np.sin(number * 12.9898) * 43758.5453))[0]
        wide = 1.18 * np.sqrt(np.clip(1 - np.clip((v - 0.45) / (0.53 + 0.06 * luck), 0, 1) ** 2.2, 0, 1))
        here = (np.abs(u) < wide) & (v >= 0) & (v < 1) & ~done
        if back < 0:
            continue
        rim = np.clip(np.maximum(np.abs(u) / np.maximum(wide, 1e-3), v ** 1.4), 0, 1)
        # Fine rays leave the shaft at an angle.
        rays = 0.5 + 0.5 * np.sin((v * 34 + np.abs(u) * 16) * math.pi * 0.7 + luck * 9)
        shaft = np.exp(-(u / 0.05) ** 2) * (v < 0.9)
        tone = root + (edge - root) * (np.clip((rim - 0.35) / 0.6, 0, 1) ** 1.4)[..., None]
        tone = tone * (0.86 + 0.2 * luck + 0.07 * rays - 0.1 * shaft)[..., None]
        if kind["spots"]:
            # Pale bars across the feathers, as speckled hens have them
            bars = (np.sin(v * 21 + luck * 2) > 0.25) & (luck > 0.15)
            tone = np.where(bars[..., None], tone * (1 - kind["spots"]) + np.array((196, 192, 182)) * kind["spots"], tone)
        shade = 0.62 + 0.38 * np.clip(v * 2.1, 0, 1)
        color[here] = (tone * shade[..., None])[here]
        height[here] = (0.35 + 0.5 * v - 0.28 * np.abs(u) ** 2 + 0.05 * rays + 0.06 * shaft)[here]
        done |= here
    color[~done] = root * 0.6
    return np.clip(color, 0, 255), height


def bumps(height, strength):
    dx, dy = np.roll(height, -1, 1) - np.roll(height, 1, 1), np.roll(height, -1, 0) - np.roll(height, 1, 0)
    normal = np.dstack([-dx * strength, dy * strength, np.ones_like(dx)])
    normal /= np.linalg.norm(normal, axis=2, keepdims=True)
    return Image.fromarray(((normal * 0.5 + 0.5) * 255).astype(np.uint8))


def coat(kind, seed):
    """Left half of the picture: small feathers of the body. Right half: long ones of the wings."""
    small, high = plumage(kind, 11, 15, 2.4, seed)
    wide, wide_high = plumage(kind, 5, 6, 3.0, seed + 3)
    half = SIZE // 2

    def beside(a, b):
        return np.concatenate([np.asarray(Image.fromarray(np.uint8(part)).resize((half, SIZE), Image.LANCZOS)) for part in (a, b)], 1)
    normal = [np.asarray(bumps(part, 5.0)) for part in (high, wide_high)]
    return Image.fromarray(beside(small, wide)), Image.fromarray(beside(*normal))


def quill():
    """One feather, cut out by its transparency: shaft, vane with splits, and down at the root. Almost white."""
    wide, long = 128, 256
    image = Image.new("RGBA", (wide * 2, long * 2), (225, 222, 214, 0))
    draw = ImageDraw.Draw(image)
    middle = wide
    for i in range(260):
        t = i / 259
        y = long * 2 * (0.97 - 0.94 * t)
        reach = wide * 0.88 * math.sin(math.pi * min(1, 0.1 + 0.9 * t) ** 0.72) ** 0.7
        for side in (-1, 1):
            split = random.random() < 0.035
            tone = int(random.uniform(206, 250) - 30 * (1 - t))
            length = reach * random.uniform(0.94, 1.0) * (0.45 if split else 1)
            draw.line([(middle, y), (middle + side * length, y - length * 0.62)], fill=(tone, tone - 2, tone - 8, 255), width=5)
    for i in range(46):
        a, y = random.uniform(-1, 1), long * 2 * random.uniform(0.86, 0.96)
        draw.line([(middle, y), (middle + a * wide * 0.4, y - 26 * random.uniform(0.2, 1))], fill=(236, 234, 228, 200), width=2)
    draw.line([(middle, long * 2 * 0.99), (middle, long * 2 * 0.06)], fill=(196, 184, 160, 255), width=6)
    return image.resize((wide, long), Image.LANCZOS)


class Bird:
    """Collects the parts of one model."""

    def __init__(self):
        self.mesh = Mesh()

    def part(self, name):
        self.mesh.group = name

    def add(self, material, points, normals, faces, tints, uv):
        self.mesh.add(material, points, normals, faces, uv=uv)
        self.mesh.pieces[-1]["tint"] = linear(np.clip(tints, 0, 255))

    def loft(self, rings, material, tint, sides=18, region=(0.0, 0.5), repeat=(1, 1), sag=0.0, tones=None, rough=0.0):
        """Skin over ellipses. rings: (x, y, z, half width, half height), from the front to the back. region: part of the picture in its width."""
        rings = np.array(rings, dtype=float)
        centers = rings[:, :3]
        way = np.gradient(centers, axis=0)
        turn = np.linspace(0, 2 * math.pi, sides + 1)
        points = []
        for center, along, (wide, high) in zip(centers, way, rings[:, 3:5]):
            along = unit(along)
            side = unit(np.cross((0, 1, 0) if abs(along[1]) < 0.92 else (0, 0, 1 if along[1] < 0 else -1), along))
            up = np.cross(along, side)
            below = np.where(np.cos(turn) > 0, 1 + sag, 1)
            points.append(center + np.outer(np.sin(turn) * wide, side) + np.outer(-np.cos(turn) * high * below, up))
        points = np.array(points)
        if rough:
            points[1:-1, :-1] += random.normal(0, rough, points[1:-1, :-1].shape)
            points[:, -1] = points[:, 0]
        du, dv = np.gradient(points, axis=1), np.gradient(points, axis=0)
        du[:, 0] = du[:, -1] = points[:, 1] - points[:, -2]
        normal = np.cross(du, dv)
        out = points - centers[:, None]
        normal *= np.where((normal * out).sum(2, keepdims=True) < 0, -1, 1)
        normal = normal / np.maximum(np.linalg.norm(normal, axis=2, keepdims=True), 1e-9)
        length = np.concatenate([[0], np.cumsum(np.linalg.norm(np.diff(centers, axis=0), axis=1))])
        u = region[0] + (region[1] - region[0]) * (np.abs(turn / math.pi - 1) * repeat[0] % 1.0001)
        v = length / length[-1] * repeat[1]
        uv = np.stack(np.broadcast_arrays(u[None], v[:, None]), -1)
        # Darker below, as less light gets there
        light = 0.72 + 0.28 * np.clip(0.75 + normal[..., 1] * 0.8, 0, 1)
        tone = np.array(tint, dtype=float)[None, None] if tones is None else np.array(tones, dtype=float)[:, None]
        index = np.arange(points.shape[0] * points.shape[1]).reshape(points.shape[:2])
        self.add(material, points.reshape(-1, 3), normal.reshape(-1, 3), quads(index), (tone * light[..., None]).reshape(-1, 3), uv.reshape(-1, 2))

    def feather(self, root, way, face, long, wide, tint, bend=0.15, parts=3):
        """Picture of a single feather, slightly bent. face: direction its flat side looks to."""
        way = unit(way)
        side = unit(np.cross(way, face))
        face = np.cross(side, way)
        points, normals, uv = [], [], []
        for k in range(parts + 1):
            t = k / parts
            middle = np.array(root) + way * long * t - face * bend * long * t * t
            for s in (-1, 1):
                points.append(middle + side * s * wide / 2)
                normals.append(unit(face + side * s * 0.35 + way * bend * t))
                uv.append(((s + 1) / 2, 1 - t))
        index = np.arange(2 * (parts + 1)).reshape(-1, 2)
        shade = np.linspace(0.72, 1.05, parts + 1).repeat(2)[:, None]
        self.add("quill", points, normals, quads(index), np.array(tint) * shade * random.uniform(0.9, 1.06), uv)

    def write(self, path, high, joints, pictures):
        """Moves the origin into the middle and saves the model."""
        middle = np.array((0, high / 2, 0))
        for piece in self.mesh.pieces:
            piece["positions"] = piece["positions"] - middle
        joints = {name: (np.array(place) - middle, parent) for name, (place, parent) in joints.items()}

        def surface(rough, **more):
            return {"pbrMetallicRoughness": {"metallicFactor": 0, "roughnessFactor": rough, **more}}
        materials = {
            "plumage": {**surface(0.85, baseColorTexture={"index": 0}), "normalTexture": {"index": 1}},
            "quill": {**surface(0.85, baseColorTexture={"index": 2}), "alphaMode": "MASK", "alphaCutoff": 0.4, "doubleSided": True},
            "skin": surface(0.55), "eye": surface(0.12),
        }
        self.mesh.write(path, materials, pictures, joints)
        print(os.path.basename(path), self.mesh.triangle_count(), "triangles,", round(os.path.getsize(path) / 1000), "kB", flush=True)


def tube(bird, points, radii, tint, sides=6):
    bird.loft([(*p, r, r) for p, r in zip(points, radii)], "skin", tint, sides)


def comb(bird):
    """Red comb with five points, thicker at its foot."""
    outline = [(-0.196, 0.406), (-0.192, 0.424), (-0.184, 0.42), (-0.177, 0.441), (-0.169, 0.426), (-0.160, 0.449), (-0.152, 0.428), (-0.143, 0.444), (-0.137, 0.424), (-0.126, 0.431), (-0.128, 0.408)]
    foot = [(-0.19, 0.404), (-0.182, 0.408), (-0.174, 0.411), (-0.166, 0.413), (-0.158, 0.414), (-0.150, 0.414), (-0.143, 0.412), (-0.137, 0.409), (-0.132, 0.405), (-0.129, 0.402), (-0.128, 0.4)]
    dark, bright, count = (186, 36, 30), (214, 52, 42), len(outline)
    for side in (-1, 1):
        points = [(side * 0.007, y, z) for z, y in foot] + [(side * 0.0022, y, z) for z, y in outline]
        faces = [f for i in range(count - 1) for f in ((i, i + 1, count + i + 1), (i, count + i + 1, count + i))]
        bird.add("skin", points, [(side, 0.15, 0)] * len(points), faces, np.array([dark] * count + [bright] * count), np.zeros((len(points), 2)))
    rim = [(s * 0.0022, y, z) for z, y in outline for s in (-1, 1)]
    normals = [(s * 0.3, 1, 0) for _ in outline for s in (-1, 1)]
    bird.add("skin", rim, normals, quads(np.arange(count * 2).reshape(count, 2)), np.tile(bright, (count * 2, 1)), np.zeros((count * 2, 2)))


def ball(bird, center, radii, tint, material="skin", sides=8, rings=6):
    bird.loft([(center[0], center[1], center[2] - math.cos(t) * radii[2], max(math.sin(t), 0.01) * radii[0], max(math.sin(t), 0.01) * radii[1]) for t in np.linspace(0, math.pi, rings)], material, tint, sides)


def legs(bird, tint, thigh, claw=(70, 60, 50)):
    """Shanks with scales, three toes in front and one behind, and the feathered thighs."""
    for name, side in (("leg_l", -1), ("leg_r", 1)):
        bird.part(name)
        x = side * 0.043
        bird.loft([(x * 0.95, 0.215, 0.012, 0.026, 0.045), (x, 0.18, 0.008, 0.034, 0.042), (x, 0.145, 0.004, 0.025, 0.03), (x, 0.118, 0.006, 0.013, 0.015), (x, 0.108, 0.007, 0.007, 0.007)], "plumage", thigh, 12, repeat=(0.6, 0.5))
        tube(bird, [(x, 0.13, 0.008), (x, 0.1, 0.012), (x, 0.06, 0.008), (x, 0.022, 0.002), (x, 0.010, 0.0)], [0.0072, 0.0085, 0.0066, 0.0074, 0.0085], tint, 8)
        for k in range(6):
            # Scales as thin rings
            y = 0.03 + k * 0.012
            tube(bird, [(x, y, 0.0035 + k * 0.0011), (x, y + 0.0045, 0.0042 + k * 0.0011)], [0.0087, 0.0072], np.array(tint) * (0.86 + 0.06 * (k % 2)), 8)
        for turn, long in ((-0.52, 0.052), (0.0, 0.062), (0.52, 0.052), (math.pi + 0.35 * side, 0.03)):
            way = np.array((math.sin(turn), 0, -math.cos(turn)))
            toe = [np.array((x, 0.011 + h, 0.0)) + way * long * t for t, h in ((0.05, 0.0), (0.35, 0.0015), (0.7, -0.003), (1.0, -0.005))]
            tube(bird, toe, [0.0072, 0.006, 0.005, 0.0038], tint, 6)
            tube(bird, [toe[-1], toe[-1] + way * 0.008 + (0, -0.001, 0), toe[-1] + way * 0.015 + (0, -0.0045, 0)], [0.0034, 0.0024, 0.0004], claw, 5)


def torso(bird, kind):
    """Body with fluff, tail, saddle and the long feathers that hang from the neck over the shoulders."""
    neck, tail = np.array(kind["neck"], dtype=float), np.array(kind["tail"], dtype=float)
    bird.part("body")
    bird.loft([(0, 0.272, -0.135, 0.018, 0.022), (0, 0.262, -0.125, 0.046, 0.052), (0, 0.246, -0.105, 0.066, 0.075), (0, 0.232, -0.075, 0.083, 0.091), (0, 0.224, -0.035, 0.093, 0.099), (0, 0.222, 0.01, 0.096, 0.099),
               (0, 0.228, 0.05, 0.09, 0.09), (0, 0.24, 0.09, 0.076, 0.074), (0, 0.256, 0.125, 0.056, 0.055), (0, 0.272, 0.155, 0.034, 0.036), (0, 0.284, 0.175, 0.014, 0.016)], "plumage", (255, 255, 255), 24, sag=0.08)
    for _ in range(30):
        t, z = random.uniform(-1.5, 1.5), random.uniform(0.06, 0.135)
        root = np.array((math.sin(t) * 0.055, 0.225 - math.cos(t) * 0.05 + (z - 0.06) * 0.4, z))
        bird.feather(root, (math.sin(t) * 0.35, -0.25, 1), (math.sin(t), -math.cos(t), 0.2), random.uniform(0.05, 0.075), 0.034, np.array(kind["edge"]) * 0.95, 0.25, 2)
    # The tail: three fans on each side
    for layer, (count, long, lift) in enumerate(((7, 0.17, 1.05), (6, 0.15, 0.8), (5, 0.115, 0.55))):
        for i in range(count):
            for side in (-1, 1):
                share = i / (count - 1)
                way = np.array((side * (0.06 + 0.3 * share), lift + 0.35 - 0.75 * share, 0.8))
                bird.feather((side * (0.006 + 0.022 * share), 0.285 - 0.022 * share, 0.135 + 0.01 * layer), way, (side, 0.15, -0.1), long * (1 - 0.22 * share) * random.uniform(0.94, 1.05), 0.042, tail, 0.2 + 0.12 * share, 4)
    for i in range(26):
        side, share = (-1, 1)[i % 2], random.uniform(0, 1)
        root = np.array((side * (0.012 + 0.052 * share), 0.318 - 0.045 * share, random.uniform(0.045, 0.11)))
        bird.feather(root, (side * 0.45, -0.25 - 0.4 * share, 1), (side * (0.3 + share), 1, 0.1), random.uniform(0.06, 0.09), 0.024, neck * 0.92, 0.3, 2)
    for row in range(3):
        for i in range(17):
            t = 2 * math.pi * (i + 0.5 * (row % 2)) / 17
            root = np.array((math.sin(t) * (0.036 + 0.012 * row), 0.312 - 0.022 * row, -0.112 - math.cos(t) * (0.03 + 0.012 * row)))
            bird.feather(root, (math.sin(t) * 0.55, -1, 0.42 - math.cos(t) * 0.45), (math.sin(t), 0.35 + 0.2 * math.cos(t), -math.cos(t) * 0.6), random.uniform(0.06, 0.082), 0.024, neck, 0.12, 2)


def face(bird, kind):
    """Neck and head with comb, wattles, eyes and beak."""
    neck, red, horn = np.array(kind["neck"], dtype=float), (190, 40, 34), np.array((214, 176, 104))
    bird.part("head")
    line = [(0, 0.262, -0.098, 0.054, 0.05), (0, 0.292, -0.112, 0.043, 0.041), (0, 0.322, -0.124, 0.033, 0.033), (0, 0.35, -0.133, 0.0265, 0.028), (0, 0.374, -0.141, 0.0245, 0.027),
            (0, 0.394, -0.151, 0.0245, 0.026), (0, 0.405, -0.166, 0.021, 0.021), (0, 0.405, -0.182, 0.014, 0.014), (0, 0.403, -0.19, 0.006, 0.007)]
    ratio = neck / np.maximum((np.array(kind["root"]) + kind["edge"]) / 2, 1)
    bird.loft(line, "plumage", None, 18, repeat=(0.6, 0.8), tones=[np.minimum(ratio * 235, 255)] * len(line))
    for row in range(7):
        count, y, wide = 15 - row, 0.322 + 0.0135 * row, 0.031 - 0.0018 * row
        for i in range(count):
            t = 2 * math.pi * (i + 0.5 * (row % 2)) / count
            root = np.array((math.sin(t) * wide, y, -0.124 - (y - 0.322) * 0.33 - math.cos(t) * wide))
            # Shorter towards the head
            bird.feather(root, (math.sin(t) * 0.42, -1, 0.3 - math.cos(t) * 0.42), (math.sin(t), 0.3, -math.cos(t)), random.uniform(0.042, 0.056) * (1 - 0.09 * max(0, row - 2)), 0.0165 - 0.0012 * max(0, row - 3), neck, 0.04 if row > 4 else 0.1, 2)
    comb(bird)
    for side in (-1, 1):
        # Bare red face, eye with a colored ring, ear, wattle
        ball(bird, (side * 0.0165, 0.4, -0.169), (0.0075, 0.0135, 0.0155), red)
        ball(bird, (side * 0.0225, 0.4045, -0.1705), (0.0032, 0.006, 0.006), (226, 140, 40))
        ball(bird, (side * 0.0246, 0.4045, -0.171), (0.0022, 0.0037, 0.0037), (14, 12, 12), "eye")
        ball(bird, (side * 0.022, 0.389, -0.155), (0.004, 0.008, 0.0065), (226, 214, 204), sides=6)
        bird.loft([(side * 0.008, 0.396, -0.181, 0.003, 0.004), (side * 0.0105, 0.385, -0.183, 0.004, 0.0075), (side * 0.0115, 0.371, -0.182, 0.0045, 0.0095), (side * 0.0115, 0.36, -0.18, 0.0035, 0.0065), (side * 0.0115, 0.356, -0.179, 0.001, 0.002)], "skin", (204, 46, 38), 8)
    bird.loft([(0, 0.4035, -0.184, 0.0085, 0.0062), (0, 0.4035, -0.196, 0.0064, 0.0052), (0, 0.401, -0.206, 0.0034, 0.0034), (0, 0.396, -0.2125, 0.0006, 0.0008)], "skin", horn, 8)
    bird.loft([(0, 0.395, -0.183, 0.007, 0.0032), (0, 0.3945, -0.195, 0.0048, 0.0026), (0, 0.394, -0.2045, 0.001, 0.001)], "skin", horn * 0.88, 8)


def wings(bird, kind):
    """Wings that lie folded against the body."""
    tint = np.array(kind["edge"]) * 0.8 + np.array(kind["tail"]) * 0.2
    for name, side in (("wing_l", -1), ("wing_r", 1)):
        bird.part(name)
        x = side * 0.09
        bird.loft([(x * 0.86, 0.268, -0.085, 0.008, 0.012), (x * 0.98, 0.262, -0.07, 0.015, 0.032), (x * 1.06, 0.253, -0.035, 0.0175, 0.05), (x * 1.08, 0.245, 0.01, 0.0165, 0.056),
                   (x * 1.02, 0.243, 0.05, 0.013, 0.048), (x * 0.9, 0.247, 0.085, 0.008, 0.033), (x * 0.78, 0.253, 0.108, 0.003, 0.014)], "plumage", (246, 246, 246), 14, (0.5, 1.0))
        for layer, (count, long) in enumerate(((7, 0.12), (6, 0.085))):
            for i in range(count):
                share = i / (count - 1)
                root = np.array((x * (1.12 - 0.02 * layer), 0.215 + 0.055 * share, -0.012 + 0.045 * share + 0.012 * layer))
                bird.feather(root, (-side * 0.16, 0.05 - 0.22 * (1 - share), 1), (side, 0.12, 0.05), long * random.uniform(0.95, 1.05), 0.034, tint * (0.9 if layer == 0 else 1.0), 0.08, 3)


def chicken(name, kind, folder, seed):
    global random
    random = np.random.default_rng(seed)
    bird = Bird()
    torso(bird, kind)
    face(bird, kind)
    wings(bird, kind)
    legs(bird, kind["leg"], (238, 238, 238))
    joints = {"body": ((0, 0.19, 0.01), None), "head": ((0, 0.285, -0.095), "body"), "wing_l": ((-0.083, 0.283, -0.03), "body"), "wing_r": ((0.083, 0.283, -0.03), "body"),
              "leg_l": ((-0.043, 0.185, 0.01), None), "leg_r": ((0.043, 0.185, 0.01), None)}
    color, normal = coat(kind, seed)
    bird.write(os.path.join(folder, f"{name}.glb"), HIGH, joints, [(color, "jpeg"), (normal, "jpeg"), (quill(), "png")])


def down(seed):
    """Fluff of a chick: short, soft hairs without single feathers."""
    fine, soft = noise((SIZE, SIZE), 4, seed), noise((SIZE, SIZE), 64, seed + 1)
    streak = np.asarray(Image.fromarray(fine.astype(np.float32)).resize((SIZE, SIZE // 6), Image.BOX).resize((SIZE, SIZE), Image.BICUBIC))
    color = np.array((238, 196, 92))[None, None] * (1 + 0.16 * streak + 0.07 * soft)[..., None]
    small = SIZE // 2
    return Image.fromarray(np.uint8(np.clip(color, 0, 255))).resize((small, small), Image.LANCZOS), bumps(streak * 0.4, 3.0).resize((small, small), Image.LANCZOS)


def chick(folder):
    """Chick: a round body, a large head and tiny wings."""
    global random
    random = np.random.default_rng(77)
    bird, white = Bird(), (255, 255, 255)
    bird.part("body")
    bird.loft([(0, 0.066, -0.036, 0.006, 0.007), (0, 0.063, -0.03, 0.02, 0.021), (0, 0.058, -0.016, 0.03, 0.031), (0, 0.056, 0.004, 0.033, 0.033), (0, 0.059, 0.022, 0.026, 0.026), (0, 0.064, 0.036, 0.014, 0.015), (0, 0.068, 0.045, 0.003, 0.004)], "plumage", white, 16, (0.0, 1.0), rough=0.0007)
    # Three tiny feathers are the tail.
    for side in (-1, 0, 1):
        bird.feather((side * 0.003, 0.067, 0.039), (side * 0.3, 0.35, 1), (0, 1, -0.3), 0.014, 0.007, (255, 230, 136), 0.02, 1)
    bird.part("head")
    bird.loft([(0, 0.076, -0.017, 0.014, 0.014), (0, 0.086, -0.021, 0.019, 0.019), (0, 0.1, -0.025, 0.0215, 0.022), (0, 0.114, -0.027, 0.0165, 0.0175), (0, 0.1205, -0.028, 0.006, 0.006), (0, 0.122, -0.028, 0.0004, 0.0004)], "plumage", white, 14, (0.0, 1.0), rough=0.0005)
    for side in (-1, 1):
        ball(bird, (side * 0.0185, 0.104, -0.0345), (0.0022, 0.003, 0.003), (12, 10, 10), "eye", 8)
    bird.loft([(0, 0.0985, -0.043, 0.0046, 0.0038), (0, 0.098, -0.05, 0.003, 0.0026), (0, 0.0965, -0.0565, 0.0004, 0.0005)], "skin", (222, 142, 70), 7)
    for name, side in (("wing_l", -1), ("wing_r", 1)):
        bird.part(name)
        bird.loft([(side * 0.03, 0.068, -0.014, 0.002, 0.004), (side * 0.034, 0.063, -0.004, 0.0035, 0.0105), (side * 0.034, 0.06, 0.009, 0.003, 0.0095), (side * 0.03, 0.06, 0.021, 0.001, 0.003)], "plumage", (250, 238, 214), 9, (0.0, 1.0))
    for name, side in (("leg_l", -1), ("leg_r", 1)):
        bird.part(name)
        x, tint = side * 0.013, (222, 152, 84)
        tube(bird, [(x, 0.036, 0.004), (x, 0.02, 0.005), (x, 0.003, 0.001)], [0.0028, 0.0024, 0.0026], tint, 6)
        for turn, long in ((-0.5, 0.013), (0, 0.016), (0.5, 0.013), (math.pi, 0.007)):
            tube(bird, [(x, 0.0028, 0.001), (x + math.sin(turn) * long, 0.0012, 0.001 - math.cos(turn) * long)], [0.0022, 0.001], tint, 5)
    joints = {"body": ((0, 0.045, 0.004), None), "head": ((0, 0.077, -0.016), "body"), "wing_l": ((-0.03, 0.07, -0.004), "body"), "wing_r": ((0.03, 0.07, -0.004), "body"),
              "leg_l": ((-0.013, 0.04, 0.004), None), "leg_r": ((0.013, 0.04, 0.004), None)}
    color, normal = down(5)
    bird.write(os.path.join(folder, "chick.glb"), HIGH_CHICK, joints, [(color, "jpeg"), (normal, "jpeg"), (quill(), "png")])


def feather(folder):
    """Single feather that sinks to the ground."""
    global random
    random = np.random.default_rng(78)
    bird = Bird()
    bird.part("feather")
    bird.feather((0, 0, 0.045), (0, 0, -1), (0, 1, 0), 0.09, 0.034, (244, 238, 226), 0.22, 5)
    bird.write(os.path.join(folder, "feather.glb"), 0, {}, [(Image.new("RGB", (4, 4)), "jpeg"), (Image.new("RGB", (4, 4), (128, 128, 255)), "jpeg"), (quill(), "png")])


def main():
    folder = sys.argv[1]
    if "--hens" in sys.argv:
        for i, (name, kind) in enumerate(KINDS.items()):
            chicken(name, kind, folder, 80 + i)

    chick(folder)
    feather(folder)


if __name__ == "__main__":
    main()
