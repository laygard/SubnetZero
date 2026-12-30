"""Stones of all sizes: rubble, boulders with layers, and blocks whose edges the weather has rounded. None of them has flat facets."""
import math

import numpy as np

import map_kit as kit
from geometry import linear, quads, unit
from map_kit import CONCRETE, mesh


SAVING = False  # small pieces with fewer sides, for maps that are close to their limit


def lump(place, size, material=CONCRETE, tint=(214, 208, 196), rng=None, square=3.0, turn=None, tip=0.3, uneven=0.13):
    """Broken piece with worn edges. place: its middle, square: 2 for a pebble, 6 for a brick."""
    rng, size = rng or kit.random, np.broadcast_to(np.asarray(size, dtype=float), 3)
    large = size.max()
    sides, rows = (6, 4) if large < 0.11 else (8, 5) if large < 0.2 else (11, 7) if large < 0.4 else (16, 10) if large < 0.9 else (24, 14)
    if SAVING and large < 0.4:
        sides, rows = (5, 4) if large < 0.11 else (6, 4) if large < 0.2 else (8, 6)
    a, b = np.meshgrid(np.linspace(0, 2 * math.pi, sides + 1), np.linspace(-math.pi / 2, math.pi / 2, rows), indexing="ij")
    way = np.stack([np.cos(b) * np.cos(a), np.sin(b), np.cos(b) * np.sin(a)], -1)
    bulge = (np.abs(way) ** square).sum(-1) ** (-1 / square)
    phase, waves = rng.uniform(0, 6.28, 3), rng.normal(0, 1, (3, 3)) * 2.0
    rough = np.sin(way @ waves + phase).mean(-1)
    points = way * (bulge * (1 + uneven * rough))[..., None] * size / 2
    # Edges are round, faces nearly flat: the normal of the smooth body, bent a little by the bumps.
    normal = np.sign(way) * np.abs(way * bulge[..., None]) ** (square - 1) / np.maximum(size, 1e-4)
    normal = normal / np.linalg.norm(normal, axis=-1, keepdims=True) + 0.22 * np.cos(way @ waves + phase) * (rough[..., None] + 0.4)
    turn, tip = rng.uniform(0, 6.28) if turn is None else turn, rng.uniform(-tip, tip)
    spin = np.array(((math.cos(turn), 0, math.sin(turn)), (0, 1, 0), (-math.sin(turn), 0, math.cos(turn)))) @ np.array(((math.cos(tip), -math.sin(tip), 0), (math.sin(tip), math.cos(tip), 0), (0, 0, 1)))
    points, normal = points.reshape(-1, 3) @ spin.T, normal.reshape(-1, 3) @ spin.T
    normal /= np.maximum(np.linalg.norm(normal, axis=1, keepdims=True), 1e-9)
    mesh.add(material, points + place, normal, quads(np.arange(a.size).reshape(a.shape)))
    tone = np.array(tint, dtype=float) * rng.uniform(0.78, 1.04)
    mesh.pieces[-1]["tint"] = linear(np.clip(tone * (0.9 + 0.12 * rough.reshape(-1, 1) + 0.1 * normal[:, 1:2]), 0, 255))


def boulder(x, z, w, d, h, y, rng, material, light, dark, dust, sides=76, rows=40):
    """Weathered rock that nearly fills its box: worn body, a few broken faces, ledges between hard and soft layers, dust on top."""
    seed = rng.uniform(0, 50)
    turn, up = np.meshgrid(np.linspace(0, 2 * math.pi, sides + 1), np.linspace(0, 1, rows), indexing="ij")
    # Every rock has its own proportions: how square it is, how much narrower at its top, and where the top lies
    square, taper, shoulder = rng.uniform(2.6, 4.2), rng.uniform(0.02, 0.2), rng.uniform(0.38, 0.6)
    angle = np.clip((up - shoulder) / (1 - shoulder), 0, 1) * math.pi / 2
    side = 2.1 * rng.uniform(0.62, 0.8)
    high = np.where(up < shoulder, -1.08 + side * up / shoulder, -1.08 + side + (2.1 - side) * np.sin(angle) ** 1.15)
    wide = np.where(up < shoulder, 1.0, np.cos(angle) ** 0.5) * (1.03 - taper * (high + 1) / 2)
    flat = (np.abs(np.cos(turn)) ** square + np.abs(np.sin(turn)) ** square) ** (1 / square)
    body = np.stack([np.cos(turn) / flat * wide, high + rng.uniform(-0.09, 0.03) * np.clip(high, 0, 1) * np.cos(turn - seed) * wide, np.sin(turn) / flat * wide], -1)

    def split(count, depth, soft):
        """Takes pieces away along planes. soft: how round the edges have become."""
        nonlocal body
        for _ in range(count):
            way = unit(np.array((rng.normal(), rng.uniform(-0.25, 0.75), rng.normal())))
            over = body @ way - ((body @ way).max() - rng.uniform(*depth))
            body = body - (0.5 * (over + np.sqrt(over ** 2 + soft)))[..., None] * way

    split(4, (0.1, 0.24), 0.01)
    spots = body.reshape(-1, 3) * 1.1 + seed

    def noise(size, number):
        return kit.soft_noise(spots, size, number).reshape(turn.shape)

    large, middle, small, fine = noise(0.8, 91), noise(0.36, 92), noise(0.17, 93), noise(0.085, 98)
    body = body * (1 + 0.055 * large + 0.03 * middle + 0.016 * small + 0.007 * fine)[..., None]
    split(5, (0.07, 0.17), 0.0006)
    # Two or three soft layers have been washed out, not equally deep all around.
    level, ring, groove = body[..., 1] + 0.12 * body[..., 0] - 0.07 * body[..., 2] + 0.1 * large + 0.05 * middle, np.stack([body[..., 0], np.zeros_like(turn), body[..., 2]], -1), np.zeros_like(turn)
    for at in rng.uniform(-0.75, 0.7, int(rng.integers(2, 4))):
        far = (level - at) / rng.uniform(0.05, 0.1)
        # Steep below the hard layer, flat on the other side
        cut = np.where(far > 0, np.clip(1 - far * 2.2, 0, 1), np.clip(1 + far * 0.55, 0, 1))
        groove = np.maximum(groove, cut * np.clip(0.55 + 1.3 * noise(0.9, 99 + int(at * 10)), 0, 1))
    body = body - ring * (0.075 * groove)[..., None]
    body[:, -1] = body[:, -1].mean(0)
    body[-1] = body[0]
    # Nothing leaves the box by more than a hand.
    body = np.clip(body, -1.1, 1.08)
    places = body * (w / 2, h / 2, d / 2) + (x, y + h / 2, z)
    across = np.roll(places[:-1], -1, 0) - np.roll(places[:-1], 1, 0)
    normal = np.cross(np.concatenate([across, across[:1]]), np.gradient(places, axis=1))
    normal[:, -1] = (0, 1, 0)
    normal /= np.maximum(np.linalg.norm(normal, axis=2, keepdims=True), 1e-9)
    normal *= np.where((normal * body).sum(-1, keepdims=True) < 0, -1, 1)
    share = np.clip(0.5 + 0.9 * middle + 0.5 * large + 0.25 * np.sin(level * 9 + seed), 0, 1)[..., None]
    tone = np.array(dark) * (1 - share) + np.array(light) * share
    tone = tone * (1 - 0.32 * groove + 0.1 * small + 0.12 * fine)[..., None] * (0.66 + 0.34 * np.clip(up * 4, 0, 1))[..., None]
    tone = tone + (np.array(dust) - tone) * np.clip((normal[..., 1:2] - 0.5) * 1.2, 0, 0.7)
    mesh.add(material, places.reshape(-1, 3), normal.reshape(-1, 3), quads(np.arange(turn.size).reshape(turn.shape)))
    mesh.pieces[-1]["tint"] = linear(np.clip(tone.reshape(-1, 3), 0, 255))


def block(low, high, material, tint, radius=0.07, step=0.32, uneven=0.014, skip=("-y",)):
    """Hewn stone with round worn edges and an uneven surface."""
    low, high = np.asarray(low, dtype=float), np.asarray(high, dtype=float)
    radius = min(radius, (high - low).min() * 0.45)

    def cuts(p, q):
        inside = np.linspace(p + radius, q - radius, max(1, round((q - p - 2 * radius) / step)) + 1)
        return np.concatenate([[p, p + radius * 0.3, p + radius * 0.64], inside, [q - radius * 0.64, q - radius * 0.3, q]])

    def bumps(points):
        return kit.soft_noise(points, 0.42, 94) * 0.65 + kit.soft_noise(points, 0.15, 95) * 0.35

    for axis in range(3):
        for sign in (-1, 1):
            if ("+" if sign > 0 else "-") + "xyz"[axis] in skip:
                continue
            a, b = (axis + 1) % 3, (axis + 2) % 3
            u, v = np.meshgrid(cuts(low[a], high[a]), cuts(low[b], high[b]), indexing="ij")
            points = np.empty((*u.shape, 3))
            points[..., axis], points[..., a], points[..., b] = (high if sign > 0 else low)[axis], u, v
            flat = points.reshape(-1, 3)
            inner = np.clip(flat, low + radius, high - radius)
            normal = flat - inner
            normal /= np.maximum(np.linalg.norm(normal, axis=1, keepdims=True), 1e-9)
            round_ = inner + normal * radius
            here = bumps(round_)
            slope = np.stack([bumps(round_ + np.eye(3)[i] * 0.03) - here for i in range(3)], 1) / 0.03 * uneven
            slope -= normal * (slope * normal).sum(1, keepdims=True)
            bent = normal - slope
            mesh.add(material, round_ + normal * (here * uneven)[:, None], bent / np.linalg.norm(bent, axis=1, keepdims=True), quads(np.arange(u.size).reshape(u.shape)))
            # Worn edges are lighter, hollows darker.
            edge = np.clip((np.abs(normal).max(1) < 0.97) * 1.0, 0, 1)
            mesh.pieces[-1]["tint"] = linear(np.clip(np.array(tint)[None] * (0.95 + 0.12 * here + 0.07 * edge)[:, None], 0, 255))


def moulded(points, parts=5):
    """Profile for a turned part: a soft line through (height, radius) instead of corners."""
    points = np.asarray(points, dtype=float)
    ends = np.concatenate([[2 * points[0] - points[1]], points, [2 * points[-1] - points[-2]]])
    result = [points[0]]
    for i in range(1, len(ends) - 2):
        p, q, r, s = ends[i - 1:i + 3]
        for t in np.linspace(0, 1, parts + 1)[1:]:
            result.append(0.5 * (2 * q + (r - p) * t + (2 * p - 5 * q + 4 * r - s) * t * t + (3 * q - p - 3 * r + s) * t ** 3))
    result = np.array(result)
    result[:, 1] = np.maximum(result[:, 1], 0.001)
    return [tuple(p) for p in result]


def weather(first, dark, below, tint=(92, 104, 74)):
    """Algae and dark water marks on the parts added since a number: strongest at the height below, uneven upwards."""
    for piece in mesh.pieces[first:]:
        p = piece["positions"]
        wet = np.clip((below - p[:, 1]) / dark + 0.5 * kit.soft_noise(p, 0.35, 96) + 0.3, 0, 1)[:, None] * 0.55
        piece["tint"] = piece["tint"] * (1 - wet) + linear(tint) * wet * 1.0
        piece["tint"] = piece["tint"] * (0.93 + 0.12 * kit.soft_noise(p, 0.6, 97))[:, None]
