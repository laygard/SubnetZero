"""Machines of a waterworks: flanged pipes, slide valves, pumps, and pressure filters, with the bolts, gauges and plates of real ones.

They are only what one sees. What stops players and bullets is up to the script of the map. Nothing here draws from the random
numbers of the map, so everything else on it stays where it is.
"""
import math

import numpy as np

from geometry import quads, unit
from map_kit import BLACK, DARK, GALVANIZED, METAL, RED, STEEL, WHITE, Face, mesh, shade

BRASS, GLASS, PLATE = (176, 146, 84), (150, 176, 172), (206, 206, 198)
UP = np.array((0.0, 1.0, 0.0))


def _sides(axis):
    side = unit(np.cross(axis, (0, 0, 1) if abs(axis[2]) < 0.9 else (1, 0, 0)))
    return side, np.cross(axis, side)


def bolts(center, axis, radius, count, size=0.02, tint=STEEL, turn=0.5):
    """Heads of bolts in a circle, in one piece: large ones with six sides, small ones with four. The center is on the surface that they lie on."""
    center, axis = np.array(center, dtype=float), unit(np.array(axis, dtype=float))
    side, other = _sides(axis)
    corners = 6 if size > 0.018 else 4
    corner = np.linspace(0, 2 * math.pi, corners + 1)
    positions, normals, faces, first = [], [], [], 0
    for a in (np.arange(count) + turn) * 2 * math.pi / count:
        middle = center + (side * math.cos(a) + other * math.sin(a)) * radius
        ring = np.cos(corner)[:, None] * side + np.sin(corner)[:, None] * other
        positions += [middle + ring * size, middle + ring * size + axis * size * 0.9, middle + ring[:-1] * size + axis * size * 0.9]
        normals += [ring, ring, np.tile(axis, (corners, 1))]
        faces += [quads(np.arange(2 * corners + 2).reshape(2, -1)) + first, np.array([(0, i, i + 1) for i in range(1, corners - 1)]) + first + 2 * corners + 2]
        first += 3 * corners + 2
    mesh.add(METAL, np.concatenate(positions), np.concatenate(normals), np.concatenate(faces), tint)


def flange(center, axis, radius, tint, both=True):
    """Two discs with a seal between them and bolts on both sides, or only on the one that the axis points to."""
    center, axis = np.array(center, dtype=float), unit(np.array(axis, dtype=float))
    ring = max(radius * 0.17, 0.045)
    thick, size = min(0.05, ring * 0.5), min(ring * 0.24, 0.026)
    outer = radius + ring
    sides, count = 36 if radius > 0.5 else 28 if radius > 0.3 else 20, max(8, 4 * round(radius * 5.6))
    for sign in (-1, 1):
        mesh.lathe(center + axis * 0.006 * sign, axis * sign, [(0, outer), (thick, outer), (thick, radius * 0.99)], METAL, tint, sides, False, exact=True)
        if both or sign > 0:
            bolts(center + axis * (0.006 + thick) * sign, axis * sign, radius + ring * 0.55, count, size)
    if radius > 0.22:
        mesh.lathe(center - axis * 0.007, axis, [(0, outer - 0.012), (0.014, outer - 0.012)], METAL, BLACK, sides, False, exact=True)


def pipe(center, axis, reach, radius, tint, flanges=(), seams=()):
    """Straight main. flanges and seams of welding are distances from its middle."""
    center, axis = np.array(center, dtype=float), unit(np.array(axis, dtype=float))
    mesh.lathe(center - axis * reach, axis, [(0, radius), (2 * reach, radius)], METAL, tint, 24)
    for place in flanges:
        flange(center + axis * place, axis * (1 if place > 0 else -1), radius, shade(tint, 0.86), abs(place) > reach * 0.6)
    for place in seams:
        mesh.lathe(center + axis * (place - 0.012), axis, [(0, radius), (0.012, radius + 0.008), (0.024, radius)], METAL, shade(tint, 0.9), 40, False, exact=True)


def hand_wheel(center, axis, radius, tint=RED, spokes=5):
    """Wheel with a round rim, spokes that bend down to the hub, and a nut on the stem."""
    center, axis = np.array(center, dtype=float), unit(np.array(axis, dtype=float))
    side, other = _sides(axis)
    thick = max(0.014, radius * 0.06)
    points, normals = [], []
    around_, thickness = (29, 7) if radius > 0.3 else (19, 6) if radius > 0.12 else (13, 5)
    for a in np.linspace(0, 2 * math.pi, around_):
        out = side * math.cos(a) + other * math.sin(a)
        for b in np.linspace(0, 2 * math.pi, thickness):
            normals.append(out * math.cos(b) + axis * math.sin(b))
            points.append(center + out * radius + normals[-1] * thick)
    mesh.add(METAL, points, normals, quads(np.arange(around_ * thickness).reshape(around_, thickness)), tint)
    for a in np.arange(spokes) * 2 * math.pi / spokes:
        out = side * math.cos(a) + other * math.sin(a)
        way = [center - axis * radius * 0.14 + out * thick * 2, center - axis * radius * 0.1 + out * radius * 0.55, center + out * radius]
        for a_, b_ in zip(way, way[1:]) if radius > 0.3 else ((way[0], way[2]),):
            mesh.lathe(a_, b_ - a_, [(0, thick * 0.72), (np.linalg.norm(b_ - a_), thick * 0.72)], METAL, tint, 5, False, exact=True)
    mesh.lathe(center - axis * radius * 0.24, axis, [(0, thick * 2.6), (radius * 0.2, thick * 2.6), (radius * 0.24, thick * 2.1)], METAL, tint, 12, exact=True)
    mesh.lathe(center - axis * radius * 0.02, axis, [(0, thick * 1.5), (thick * 1.6, thick * 1.5)], METAL, STEEL, 6, exact=True)


def _face(center, normal):
    """Upright face through a point, for pictures on machines."""
    axis = int(np.argmax(np.abs(normal)))
    return Face(np.array(center, dtype=float), np.array(center, dtype=float), ("+" if normal[axis] > 0 else "-") + "xyz"[axis])


def gauge(center, normal, radius=0.075, stem=0.12):
    """Round dial on a small brass pipe. normal is along x or z."""
    center, normal = np.array(center, dtype=float), np.array(normal, dtype=float)
    mesh.lathe(center - normal * 0.035, normal, [(0, radius), (0.043, radius), (0.046, radius * 0.86)], METAL, BLACK, 16, False, exact=True)
    mesh.lathe(center - normal * 0.035, normal, [(0.0355, radius * 0.92), (0.036, radius * 0.92)], METAL, (236, 234, 224), 16, exact=True)
    face = _face(center + normal * 0.004, normal)
    face.decal("gauge", center[face.along], center[1], radius * 1.7, radius * 1.7, out=0.0)
    if stem:
        mesh.rod(center - normal * 0.015 - UP * (radius + stem), center - normal * 0.015 - UP * radius * 0.9, 0.012, METAL, BRASS, 6)
        mesh.lathe(center - normal * 0.015 - UP * (radius + 0.045), UP, [(0, 0.02), (0.03, 0.02)], METAL, BRASS, 6, exact=True)


def plate(center, normal, width=0.2, height=0.13):
    """Riveted name plate with lines of writing."""
    center, normal = np.array(center, dtype=float), np.array(normal, dtype=float)
    face = _face(center, normal)
    a, y = center[face.along], center[1]
    # Its back reaches into round housings.
    face.box(a - width / 2, y - height / 2, a + width / 2, y + height / 2, -0.03, 0.005, METAL, PLATE, 0)
    for i, share in enumerate((0.72, 0.5, 0.62, 0.4)):
        level = y + height * (0.3 - i * 0.2)
        face.flat(a - width * 0.4, level - height * 0.035, a - width * 0.4 + width * 0.8 * share, level + height * 0.035, 0.0065, METAL, (58, 60, 62) if i else (150, 40, 34))


def cock(center, out, tint=BRASS):
    """Small tap that lets water out, with a lever."""
    center, out = np.array(center, dtype=float), np.array(out, dtype=float)
    mesh.lathe(center, out, [(0, 0.016), (0.1, 0.016)], METAL, tint, 7, exact=True)
    mesh.lathe(center + out * 0.045 - UP * 0.03, UP, [(0, 0.022), (0.056, 0.02)], METAL, tint, 7, exact=True)
    mesh.lathe(center + out * 0.09 - UP * 0.06, UP, [(0, 0.013), (0.066, 0.014)], METAL, tint, 7, exact=True)
    mesh.beam(center + out * 0.045 + UP * 0.036, center + out * 0.045 + UP * 0.036 + np.cross(out, UP) * 0.085, 0.016, 0.006, METAL, RED)


def _shell(center, across, along, rows, tint, sides=20):
    """Flattened casting: rows are (height, half depth across the main, half length along it). Its outline is an oval with blunt ends."""
    angle = np.linspace(0, 2 * math.pi, sides + 1)
    c, s = np.cos(angle), np.sin(angle)
    round_ = lambda v: np.sign(v) * np.abs(v) ** 0.55
    points = np.array([[np.array(center) + UP * h + across * a * w + along * b * d for a, b in zip(round_(c), round_(s))] for h, w, d in rows])
    du, dv = np.gradient(points, axis=1), np.gradient(points, axis=0)
    du[:, 0] = du[:, -1] = points[:, 1] - points[:, -2]
    normals = np.cross(du, dv)
    normals /= np.maximum(np.linalg.norm(normals, axis=2, keepdims=True), 1e-9)
    if np.sum(normals[:, 0] * across) < 0:
        normals = -normals
    mesh.add(METAL, points.reshape(-1, 3), normals.reshape(-1, 3), quads(np.arange(points.shape[0] * (sides + 1)).reshape(points.shape[0], -1)), tint)
    for row, way in ((0, -1), (-1, 1)):
        fan = np.array([(0, i, i + 1) for i in range(1, sides - 1)])
        mesh.add(METAL, points[row, :-1], np.tile(UP * way, (sides, 1)), fan, tint)


def _oval(center, across, along, wide, deep, count):
    """Places on the outline of such a casting, about as far from each other."""
    angle = np.linspace(0, 2 * math.pi, 400, endpoint=False)
    bend = lambda v: np.sign(v) * np.abs(v) ** 0.55
    line = np.array(center) + np.outer(bend(np.cos(angle)) * wide, across) + np.outer(bend(np.sin(angle)) * deep, along)
    far = np.concatenate([[0], np.cumsum(np.linalg.norm(np.diff(line, axis=0), axis=1))])
    return [line[np.searchsorted(far, far[-1] * (i + 0.5) / count)] for i in range(count)]


def slide_valve(center, along, reach, radius, foot, top, deep, tint, main):
    """Large slide valve in a main. center: middle of the main, foot and top: heights of the plinth and of the wheel, deep: half its depth."""
    center, along = np.array(center, dtype=float), np.array(along, dtype=float)
    across = np.array((along[2], 0, along[0]))
    pipe(center, along, reach, radius, main, (-reach + 0.056, -0.44, 0.44, reach - 0.056), (-(reach + 0.44) / 2, (reach + 0.44) / 2))
    base = np.array((center[0], 0, center[2]))
    lid = foot + (top - foot) * 0.66
    # Casting around the gate, the lid with its bolts, and the housing above it
    _shell(base, across, along, [(foot, deep * 0.74, 0.3), (foot + 0.1, deep * 0.8, 0.33), (center[1] - radius * 0.3, deep, 0.37), (center[1] + radius * 0.45, deep, 0.37), (lid - 0.12, deep * 0.92, 0.33), (lid - 0.05, deep * 0.92, 0.33)], tint)
    for h, dark in ((lid - 0.055, 0.86), (lid + 0.006, 0.92)):
        _shell(base, across, along, [(h, deep, 0.4), (h + 0.05, deep, 0.4)], shade(tint, dark))
    for place in _oval(base + UP * (lid + 0.056), across, along, deep - 0.05, 0.35, 20):
        bolts(place, UP, 0, 1, 0.023)
    neck = top - 0.2
    _shell(base, across, along, [(lid + 0.05, deep * 0.8, 0.29), (lid + 0.1, deep * 0.74, 0.26), (neck - 0.2, deep * 0.62, 0.23), (neck, 0.3, 0.17)], tint)
    for sign in (-1, 1):
        # Ribs that hold the housing
        for step in (-0.45, 0, 0.45):
            low = base + across * step * deep + along * sign * 0.36 + UP * (center[1] + radius * 0.5)
            mesh.beam(low, base + across * step * deep + along * sign * 0.3 + UP * (lid - 0.05), 0.03, 0.06, METAL, tint)
        mesh.rod(base + across * sign * 0.17 + UP * (neck - 0.02), base + across * sign * 0.17 + UP * (top - 0.06), 0.022, METAL, STEEL, 8)
    mesh.lathe(base + UP * neck, UP, [(0, 0.12), (0.035, 0.12), (0.035, 0.07), (0.09, 0.06)], METAL, DARK, 16)
    bolts(base + UP * (neck + 0.035), UP, 0.095, 6, 0.014)
    mesh.rod(base + UP * neck, base + UP * (top + 0.05), 0.026, METAL, GALVANIZED, 10)
    mesh.box(base + UP * (top - 0.08) - across * 0.21 - along * 0.05, base + UP * (top - 0.035) + across * 0.21 + along * 0.05, METAL, shade(tint, 0.85), 0.008)
    hand_wheel(base + UP * top, UP, 0.42)
    for sign in (-1, 1):
        front = base + across * sign * deep
        plate(front + across * sign * 0.022 + UP * (center[1] + radius * 0.2), across * sign, 0.24, 0.15)
        gauge(front + across * sign * 0.03 + UP * (lid + 0.26) + along * 0.22, across * sign, 0.085, 0.14)
        cock(base + across * sign * deep * 0.78 + UP * (foot + 0.2), across * sign)


def volute_pump(x, z, y, top, tint, motor, main, reach):
    """Upright pump with a spiral housing, an open lantern with the coupling, and a motor with ribs. y: top of its plinth."""
    foot = np.array((x, y, z), dtype=float)
    # Foot with anchors in the concrete
    mesh.lathe(foot, UP, [(0, 1.2), (0.045, 1.2), (0.055, 1.19), (0.055, 0.86), (0.2, 0.74), (0.3, 0.8)], METAL, shade(tint, 0.8), 36, False)
    bolts(foot + UP * 0.055, UP, 1.09, 12, 0.034)
    for a in np.arange(12) * math.pi / 6 + 0.13:
        d = np.array((math.cos(a), 0, math.sin(a)))
        mesh.beam(foot + d * 0.8 + UP * 0.2, foot + d * 1.13 + UP * 0.06, 0.025, 0.05, METAL, shade(tint, 0.85))
    # The spiral grows on its way round and leaves as the main.
    level, count, sides = 0.47, 49, 17
    turn = np.linspace(0, 2 * math.pi, count)
    size = 0.25 + 0.15 * turn / turn[-1]
    around_ = np.linspace(0, 2 * math.pi, sides)
    points, normals = [], []
    for a, r in zip(turn, size):
        d = np.array((math.cos(a), 0, math.sin(a)))
        ring = np.cos(around_)[:, None] * d + np.sin(around_)[:, None] * UP
        points.append(foot + UP * level + d * (1.3 - r) + ring * r)
        normals.append(ring)
    mesh.add(METAL, np.concatenate(points), np.concatenate(normals), quads(np.arange(count * sides).reshape(count, sides)), tint)
    mesh.lathe(foot + UP * 0.2, UP, [(0, 0.95), (0.5, 0.95)], METAL, tint, 32)
    # Lid with bolts and ribs
    lid = level + 0.3
    mesh.lathe(foot + UP * (lid - 0.14), UP, [(0, 0.86), (0.14, 0.86), (0.15, 0.85), (0.15, 0.5), (0.24, 0.42)], METAL, shade(tint, 0.9), 36, False)
    bolts(foot + UP * (lid + 0.01), UP, 0.79, 20, 0.026)
    for a in np.arange(8) * math.pi / 4 + 0.2:
        d = np.array((math.cos(a), 0, math.sin(a)))
        mesh.beam(foot + d * 0.44 + UP * (lid + 0.09), foot + d * 0.7 + UP * (lid + 0.012), 0.024, 0.07, METAL, tint)
    # Lantern: four posts around the coupling
    stand = 1.2
    mesh.lathe(foot + UP * (lid + 0.08), UP, [(0, 0.42), (0.05, 0.42), (0.05, 0.2), (0.14, 0.15)], METAL, tint, 24)
    mesh.lathe(foot + UP * (lid + 0.12), UP, [(0, 0.07), (0.1, 0.07), (0.1, 0.17), (0.17, 0.17), (0.17, 0.155), (0.19, 0.155), (0.19, 0.17), (0.26, 0.17), (0.26, 0.07), (0.4, 0.07)], METAL, GALVANIZED, 20)
    for a in (0.4, 1.97, 3.54, 5.11):
        d = np.array((math.cos(a), 0, math.sin(a)))
        mesh.beam(foot + d * 0.4 + UP * (lid + 0.06), foot + d * 0.52 + UP * stand, 0.17, 0.07, METAL, tint)
    # Motor
    height = top - y
    mesh.lathe(foot + UP * (stand - 0.03), UP, [(0, 0.66), (0.05, 0.66), (0.055, 0.655), (0.055, 0.56)], METAL, shade(motor, 0.85), 32)
    bolts(foot + UP * (stand + 0.025), UP, 0.61, 12, 0.024)
    body, cowl = stand + 0.02, height - 0.34
    mesh.lathe(foot + UP * body, UP, [(0, 0.54), (cowl - body, 0.54)], METAL, motor, 32, False)
    for a in np.linspace(0, 2 * math.pi, 40, endpoint=False):
        if abs(math.sin(a)) < 0.3 and math.cos(a) > 0:
            continue
        d = np.array((math.cos(a), 0, math.sin(a)))
        mesh.beam(foot + d * 0.585 + UP * (body + 0.07), foot + d * 0.585 + UP * (cowl - 0.03), 0.014, 0.1, METAL, shade(motor, 0.94))
    mesh.lathe(foot + UP * (cowl - 0.02), UP, [(0, 0.6), (0.0, 0.67), (0.22, 0.67), (0.29, 0.62), (0.32, 0.5), (0.32, 0.1)], METAL, shade(motor, 0.9), 32)
    for r in (0.16, 0.24, 0.32, 0.4, 0.48):
        # Slots of the fan
        mesh.lathe(foot + UP * (cowl + 0.3), UP, [(0, r - 0.022), (0.002, r - 0.022), (0.002, r + 0.022), (0, r + 0.022)], METAL, BLACK, 24, False)
    for sign in (-1, 1):
        # Eyes to lift it
        ring = foot + UP * (cowl + 0.32) + np.array((0, 0, 0.4 * sign))
        mesh.tube([ring + (-0.05, -0.02, 0), ring + (-0.05, 0.07, 0), ring + (0.05, 0.07, 0), ring + (0.05, -0.02, 0)], 0.014, METAL, STEEL, 8, bend=0.05)
    # Terminal box with the cable that goes into the plinth
    box = foot + UP * (stand + 0.38)
    mesh.box(box + (0.5, -0.17, -0.19), box + (0.76, 0.17, 0.19), METAL, shade(motor, 0.92), 0.012)
    mesh.box(box + (0.76, -0.15, -0.17), box + (0.782, 0.15, 0.17), METAL, motor, 0.008)
    for dy in (-0.125, 0.125):
        for dz in (-0.145, 0.145):
            bolts(box + (0.782, dy, dz), (1, 0, 0), 0, 1, 0.012)
    mesh.rod(box + (0.66, -0.21, 0), box + (0.66, -0.16, 0), 0.034, METAL, BLACK, 10)
    mesh.tube([box + (0.66, -0.18, 0), box + (0.66, -0.55, 0), box + (0.8, -0.75, -0.55), foot + (0.8, 0.0, -1.0)], 0.022, METAL, BLACK, 8)
    plate(foot + (0, stand + 0.42, 0.645), (0, 0, 1), 0.26, 0.17)
    plate(foot + (0, stand + 0.42, -0.645), (0, 0, -1), 0.26, 0.17)
    # Mains to both sides
    for sign in (-1, 1):
        middle, half = (reach + 0.95) / 2, (reach - 0.95) / 2
        way = np.array((sign, 0.0, 0.0))
        pipe(foot + UP * level + way * middle, way, half, 0.38, main, (half - 0.056,))
        gauge(foot + UP * (level + 0.62) + way * (reach - 0.34) + (0, 0, 0.0), (0, 0, 1), 0.085, 0.18)
        cock(foot + UP * level + way * (reach - 0.36) + (0, 0, 0.37), (0, 0, 1))


def pressure_filter(x, z, y, height, tint, main, away):
    """Round filter with domed ends, manholes, windows and its own pipes. away: +1 or -1, where the main at the top leads along x."""
    foot = np.array((x, y, z), dtype=float)
    radius = 1.96
    low, high = 0.38, height - 0.62
    dome = [(high + 0.58 * math.sin(a), radius * math.cos(a)) for a in np.linspace(0, math.pi / 2 * 0.97, 9)]
    mesh.lathe(foot, UP, [(0, 2.02), (0.03, 2.02), (0.03, 1.9), (low - 0.05, 1.9), (low, radius)], METAL, shade(tint, 0.78), 48, False, exact=True)
    bolts(foot + UP * 0.03, UP, 1.93, 24, 0.028)
    mesh.lathe(foot, UP, [(low, radius), *dome], METAL, tint, 48, exact=True)
    for h in (low + 0.02, (low + high) / 2, high):
        # Seams of welding
        mesh.lathe(foot + UP * (h - 0.014), UP, [(0, radius), (0.014, radius + 0.012), (0.028, radius)], METAL, shade(tint, 0.88), 48, False, exact=True)
    for i, a in enumerate((0.25, 1.3, 2.3, 3.4, 4.4, 5.5)):
        d = np.array((math.cos(a), 0, math.sin(a)))
        side = np.cross(d, UP)
        if i % 2 == 0:
            # Manhole on a hinge
            hole = foot + UP * 1.02 + d * (radius - 0.06)
            mesh.lathe(hole, d, [(0, 0.34), (0.08, 0.34), (0.08, 0.42), (0.14, 0.42), (0.14, 0.3), (0.155, 0.16)], METAL, main, 32, exact=True)
            mesh.lathe(hole, d, [(0.104, 0.423), (0.111, 0.423)], METAL, BLACK, 32, False, exact=True)
            bolts(hole + d * 0.14, d, 0.375, 16, 0.02)
            mesh.tube([hole + d * 0.15 + side * 0.09, hole + d * 0.19 + side * 0.09, hole + d * 0.19 - side * 0.09, hole + d * 0.15 - side * 0.09], 0.011, METAL, STEEL, 6, bend=0.02)
            hinge = hole + d * 0.1 + side * 0.47
            mesh.rod(hinge - UP * 0.16, hinge + UP * 0.16, 0.024, METAL, STEEL, 8)
            for h in (-0.1, 0.1):
                mesh.beam(hinge + UP * h, hinge + UP * h - side * 0.15, 0.03, 0.035, METAL, shade(main, 0.9))
        else:
            # Window to look at the sand, and taps below each other
            hole = foot + UP * 1.55 + d * (radius - 0.05)
            mesh.lathe(hole, d, [(0, 0.16), (0.07, 0.16), (0.09, 0.15), (0.09, 0.1)], METAL, BRASS, 20, False)
            mesh.lathe(hole, d, [(0, 0.1), (0.076, 0.1)], METAL, (34, 46, 46), 20)
            bolts(hole + d * 0.088, d, 0.128, 8, 0.013)
            for h in (0.62, 0.92):
                cock(foot + UP * h + d * (radius - 0.01), d)
    # Its valves: main along the wall of the tank with two wheels
    for a in (0.78, 3.92):
        d = np.array((math.cos(a), 0, math.sin(a)))
        stand = foot + d * (radius + 0.04)
        mesh.tube([stand - d * 0.3 + UP * 0.5, stand + UP * 0.5, stand + UP * 2.1, stand - d * 0.3 + UP * 2.1], 0.055, METAL, main, 10, bend=0.1)
        for h in (0.86, 1.72):
            mesh.lathe(stand + UP * (h - 0.09), UP, [(0, 0.082), (0.02, 0.082), (0.02, 0.066), (0.16, 0.066), (0.16, 0.082), (0.18, 0.082)], METAL, shade(main, 0.85), 14, exact=True)
        hand_wheel(stand + UP * 1.72 + d * 0.1, d, 0.1)
        hand_wheel(stand + UP * 0.86 + d * 0.1, d, 0.1)
    for normal in ((1, 0, 0), (-1, 0, 0), (0, 0, 1), (0, 0, -1)):
        spot = foot + np.array(normal) * (radius + 0.012) + UP * 2.05
        plate(spot, normal, 0.3, 0.2)
    # Main on top
    middle = foot + UP * height
    flange(middle + UP * 0.04, UP, 0.2, shade(main, 0.86))
    mesh.tube([middle - UP * 0.2, foot + UP * 4.0, foot + UP * 4.0 + np.array((5.4 * away, 0, 0))], 0.18, METAL, main, 18)
    for far in (0.9, 2.5, 4.1):
        flange(foot + UP * 4.0 + np.array((far * away, 0, 0)), (away, 0, 0), 0.18, shade(main, 0.86))
