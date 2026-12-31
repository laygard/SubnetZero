"""Pipes, valves, boxes and ladders on the missile tubes and in the machine rooms of the map "U-Boot", see uboot.py."""
import math

import numpy as np

import uboot_parts as parts
from map_kit import BLACK, METAL, STEEL, mesh, shade
from uboot_parts import BRASS, CHROME, GRAPHITE, IVORY, SCARLET, bolts, drum, fine, ring, wheel

UP = np.array((0, 1.0, 0))
GREY, BLUE, YELLOW = (152, 158, 156), (70, 100, 132), (206, 164, 48)


def valve(c, axis, out, r, tint, hand=SCARLET):
    """Gate valve in a pipe: flanges, body, bonnet and the wheel on its spindle."""
    c, axis, out = (np.array(v, dtype=float) for v in (c, axis, out))
    for s in (-1, 1):
        drum(c + axis * s * r * 2.1, axis * s, [(-0.016, r * 1.75), (0.0, r * 1.75)], shade(tint, 0.85), 20, True)
        drum(c + axis * s * r * 2.1, axis * s, [(0.004, r * 1.75), (0.018, r * 1.75)], shade(tint, 0.85), 20, True)
        bolts(c + axis * s * (r * 2.1 + 0.018), axis * s, r * 1.45, 8, 0.009)
    drum(c, axis, [(-r * 2.1, r), (-r * 1.2, r * 1.25), (0, r * 1.5), (r * 1.2, r * 1.25), (r * 2.1, r)], tint, 20, True)
    drum(c, out, [(0, r * 0.95), (r * 1.9, r * 0.85), (r * 1.9, r * 1.2), (r * 2.2, r * 1.2), (r * 2.4, r * 0.6), (r * 3.0, r * 0.4)], tint, 18, True)
    mesh.rod(c + out * r * 3.0, c + out * r * 4.4, r * 0.16, METAL, CHROME, 8)
    wheel(c + out * r * 4.2, out, max(r * 1.7, 0.07), hand, (25, 6))


def manometer(c, out, r=0.05):
    drum(c, out, [(-0.03, r * 0.9), (0, r + 0.008), (0.012, r + 0.008), (0.014, r)], BRASS, 24, True)
    parts.disc(np.array(c, dtype=float) + np.array(out) * 0.0142, np.array(out, dtype=float), UP, r, "dial0")
    mesh.beam(np.array(c) + np.array(out) * 0.0165 - UP * r * 0.2, np.array(c) + np.array(out) * 0.0165 + np.array((0.4 * out[2], 0.7, -0.4 * out[0])) * r, 0.004, 0.001, METAL, BLACK)


def tube_lines(x, z, side, levels):
    """What hangs on a missile tube at every deck. side: +1 when the aisle lies towards +z. levels: heights of the decks."""
    turn = 0 if side > 0 else 180

    def at(angle, y, out):
        """angle from the aisle, in degrees, clockwise from above."""
        a = math.radians(angle)
        return np.array((x + side * math.sin(a) * out, y, z + side * math.cos(a) * out))

    def way(angle):
        return at(angle, 0, 1) - at(angle, 0, 0)

    for level, (y, tall) in enumerate(levels):
        with fine(f"tube_lines_{level}", (x, 0, z), turn):
            # Bundle of pipes with clamps on a rail, valves at the height of a hand
            for k in range(6):
                a, r = 27 + k * 7, (0.03, 0.03, 0.045, 0.022, 0.022, 0.045)[k]
                tint = (GREY, BLUE, IVORY, BRASS, BRASS, (150, 60, 44))[k]
                p = at(a, y, 1.245 + r)
                low, high = p.copy(), p.copy()
                high[1] = y + tall
                mesh.rod(low, high, r, METAL, tint, 12, False)
                if k in (0, 2, 5):
                    valve(at(a, y + 1.05 + 0.22 * (k % 3), 1.245 + r), UP, way(a), r, shade(tint, 0.9), (SCARLET, YELLOW, SCARLET)[k % 3])
            for h in np.arange(0.35, tall - 0.1, 0.95):
                steps = [at(a, y + h, 1.225) for a in np.linspace(24, 66, 6)]
                for a, b in zip(steps, steps[1:]):
                    mesh.beam(a, b, 0.04, 0.05, METAL, GRAPHITE)
                for k in range(6):
                    b = 27 + k * 7
                    ring(at(b, y + h, 1.245 + 0.034), UP, 0.05 if k in (2, 5) else 0.036, 0.007, CHROME, (13, 4))
            # Boxes with their cables on the other side
            for a, h, wide, high in ((-38, 1.15, 0.42, 0.62), (-62, 1.5, 0.3, 0.36), (-60, 0.95, 0.26, 0.3)):
                out, along = way(a), np.cross(UP, way(a))
                c = at(a, y + h, 1.2)
                box = lambda u0, v0, u1, v1, w0, w1, tint: plank(c, along, out, u0, v0, u1, v1, w0, w1, tint)
                box(-wide / 2 - 0.03, -0.05, wide / 2 + 0.03, high + 0.05, -0.03, 0.03, GRAPHITE)
                box(-wide / 2, 0, wide / 2, high, 0.03, 0.17, (164, 170, 164) if a != -62 else (112, 132, 122))
                box(-wide / 2 + 0.02, 0.02, wide / 2 - 0.02, high - 0.02, 0.17, 0.182, (176, 182, 176) if a != -62 else (122, 142, 132))
                for u in (-wide / 2 + 0.04, wide / 2 - 0.04):
                    for v in (0.04, high - 0.04):
                        mesh.lathe(c + along * u + UP * v + out * 0.182, out, [(0, 0.011), (0.005, 0.009)], METAL, CHROME, 8, exact=True)
                if a == -38:
                    for k in range(6):
                        p = c + along * (-0.12 + 0.12 * (k % 3)) + UP * (high - 0.14 - 0.1 * (k // 3)) + out * 0.182
                        mesh.lathe(p, out, [(0, 0.022), (0.008, 0.02), (0.02, 0.012)], ("led", "lamp_red", "lamp_warm", "led", METAL, METAL)[k], (30, 30, 32), 14, exact=True)
                    mesh.lathe(c + UP * 0.17 + out * 0.182, out, [(0, 0.045), (0.02, 0.04)], METAL, BLACK, 18, exact=True)
                    mesh.beam(c + UP * 0.13 + out * 0.206, c + UP * 0.21 + out * 0.206, 0.018, 0.02, METAL, YELLOW)
                for k in range(3):
                    u = (k - 1) * wide * 0.28
                    mesh.lathe(c + along * u + out * 0.1, -UP, [(0, 0.018), (0.035, 0.018)], METAL, CHROME, 10, exact=True)
                    mesh.tube([c + along * u - UP * 0.02 + out * 0.1, c + along * u - UP * 0.16 + out * 0.1, c + along * u * 0.7 - UP * 0.26 + out * 0.045, c + along * u * 0.7 - UP * (h if level == 0 else h + 1.42) + out * 0.045], 0.011, METAL, BLACK, 7)
            for k in range(3):
                a = -24 + 4.6 * k
                mesh.rod(at(a, y + 1.72, 1.2), at(a, y + 1.72, 1.27), 0.01, METAL, BRASS, 8)
                manometer(at(a, y + 1.72, 1.29), way(a), 0.042)
            # Rungs up to the lid
            for h in np.arange(0.3, tall - 0.05, 0.3):
                a = 138
                along, out = np.cross(UP, way(a)), way(a)
                p = at(a, y + h, 1.2)
                mesh.tube([p - along * 0.19, p - along * 0.19 + out * 0.13, p + along * 0.19 + out * 0.13, p + along * 0.19], 0.012, METAL, YELLOW, 7, 0.03)


def plank(c, along, out, u0, v0, u1, v1, w0, w1, tint):
    """Box that stands turned: along to the side, out away from the wall."""
    corner = lambda u, v, w: c + along * u + UP * v + out * w
    for normal, points in ((out, ((u0, v0, w1), (u1, v0, w1), (u1, v1, w1), (u0, v1, w1))), (UP, ((u0, v1, w0), (u1, v1, w0), (u1, v1, w1), (u0, v1, w1))), (-UP, ((u0, v0, w0), (u1, v0, w0), (u1, v0, w1), (u0, v0, w1))),
                           (along, ((u1, v0, w0), (u1, v1, w0), (u1, v1, w1), (u1, v0, w1))), (-along, ((u0, v0, w0), (u0, v1, w0), (u0, v1, w1), (u0, v0, w1)))):
        mesh.add(METAL, [corner(*p) for p in points], np.tile(normal, (4, 1)), [[0, 1, 2], [0, 2, 3]], tint)


def valve_wall(plan, low, high):
    """Board full of pipes, valves and manometers between two thick headers, in a steel frame. Both sides look alike."""
    size = high - low
    axis = 0 if size[0] > size[2] else 2
    way, out = np.eye(3)[axis], np.eye(3)[2 - axis]
    # Close enough to the sheet that a shot between the pipes hits it
    plan.boxes.append((low + out * 0.08, high - out * 0.08, "round"))
    middle, half, thin = (low + high) / 2, size[axis] / 2, size[2 - axis] / 2
    base = np.array((middle[0], low[1], middle[2]))
    mesh.box(base - way * half - out * thin, base + way * half + out * thin + UP * 0.14, METAL, GRAPHITE, 0.012, 0.95)
    # A sheet behind it, so nobody looks or shoots through
    mesh.box(base - way * (half - 0.04) - out * 0.02 + UP * 0.1, base + way * (half - 0.04) + out * 0.02 + UP * (size[1] - 0.04), METAL, (176, 182, 176), 0, 0.95)
    for s in (-1, 1):
        p = base + way * s * (half - 0.05)
        mesh.box(p - way * 0.05 - out * thin * 0.7, p + way * 0.05 + out * thin * 0.7 + UP * size[1], METAL, GREY, 0.01, 0.95)
    levels = [(0.14, min(size[1], 2.9))] if size[1] < 3.4 else [(0.14, 2.5), (2.5, size[1])]
    for y0, y1 in levels:
        for s in (-1, 1):
            face = out * s
            for y, r, tint in ((y0 + 0.24, 0.085, BLUE), (y1 - 0.2, 0.085, (150, 60, 44))):
                p = base + UP * y + face * 0.115
                mesh.rod(p - way * (half - 0.03), p + way * (half - 0.03), r, METAL, tint, 20)
                for a in np.arange(-half + 0.5, half - 0.3, 1.1):
                    drum(p + way * a, way, [(-0.03, r + 0.028), (0.03, r + 0.028)], shade(tint, 0.8), 24, True)
            count = max(2, round((size[axis] - 0.3) / 0.3))
            with fine(f"valve_wall_{round(size[axis] * 10)}_{round((y1 - y0) * 10)}", base + UP * y0, (0 if s > 0 else 180) if axis == 0 else (90 if s > 0 else 270)):
                rng = np.random.default_rng(3)
                for i in range(count):
                    p = base + way * ((i + 0.5) / count - 0.5) * (size[axis] - 0.3) * (s if axis == 0 else -s) + face * 0.1
                    r = (0.034, 0.026, 0.042)[i % 3]
                    tint = (GREY, IVORY, GREY, BLUE, GREY, (138, 70, 52), GREY)[i % 7]
                    mesh.rod(p + UP * (y0 + 0.24), p + UP * (y1 - 0.2), r, METAL, tint, 14, False)
                    h = y0 + 0.72 + 0.34 * (i % 3) + 0.05 * rng.random()
                    valve(p + UP * h, UP, face, r, shade(tint, 0.9), (SCARLET, SCARLET, (40, 40, 42))[i % 3])
                    for d in (y0 + 0.36, y1 - 0.34):
                        drum(p + UP * d, UP, [(-0.014, r * 1.8), (0.014, r * 1.8)], shade(tint, 0.8), 18, True)
                    if i % 2:
                        c = p + UP * (y1 - 0.62) + face * (r + 0.07)
                        mesh.rod(p + UP * (y1 - 0.62), c, 0.009, METAL, BRASS, 8)
                        manometer(c, face, 0.055)
                    else:
                        c = p + UP * (h - 0.24) + face * (r + 0.004)
                        mesh.box(c - way * 0.045 - UP * 0.02 - face * 0.003, c + way * 0.045 + UP * 0.02 + face * 0.003, METAL, (222, 222, 214), 0)
                for h in (y0 + 0.5, (y0 + y1) / 2 + 0.25, y1 - 0.48):
                    p = base + UP * h + face * 0.05
                    mesh.box(p - way * (half - 0.12) - UP * 0.02 - face * 0.02, p + way * (half - 0.12) + UP * 0.02 + face * 0.02, METAL, STEEL, 0.003)
