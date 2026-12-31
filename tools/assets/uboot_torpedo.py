"""Torpedoes of the map "U-Boot" and the racks they lie in, see uboot.py."""
import math

import numpy as np

import map_kit as kit
from geometry import quads
from map_kit import METAL, mesh, shade
from uboot_parts import SCARLET, fine

BRIGHT = "base:bright"
BRONZE, STEEL, FRAME = (166, 142, 98), (198, 202, 204), (186, 190, 180)
NOSE, TAIL = 0.36, 1.5  # length of the round nose and of the slim end
# (nose, head, middle, back): paint of the sections, None is bare metal
PAINTS = [((30, 28, 28), (44, 40, 38), (58, 92, 54), (58, 92, 54)), ((196, 74, 34), (52, 84, 62), None, (52, 84, 62)), ((34, 34, 36), (112, 118, 116), (66, 74, 80), (66, 74, 80))]


def nose(x, r):
    return r * (1 - (1 - min(x / NOSE, 1)) ** 2.3) ** (1 / 2.1)


def tail(x, long, r):
    """Radius near the end, where the body gets slim in one soft curve."""
    t = np.clip((x - (long - TAIL)) / (TAIL - 0.34), 0, 1)
    return r * (1 - 0.74 * t ** 2.1)


def outline(long, r, x0, x1, steps):
    return [(x, nose(x, r) if x < NOSE else tail(x, long, r)) for x in np.linspace(x0, x1, steps)]


def on(c, x, angle, out):
    """Point on the body: angle 0 is towards +z, a quarter is up."""
    return c + np.array((x, math.sin(angle) * out, math.cos(angle) * out))


def arc(c, x0, x1, r0, r1, a0, a1, tint, material=METAL, steps=12):
    """Bent bar around the body, from the radius r0 to r1."""
    angles = np.linspace(a0, a1, steps)
    way = np.stack([np.zeros(steps), np.sin(angles), np.cos(angles)], 1)
    for radius, side in ((r1, 1), (r0, -1)):
        points = np.concatenate([c + (x, 0, 0) + way * radius for x in (x0, x1)])
        mesh.add(material, points, np.tile(way * side, (2, 1)), quads(np.arange(2 * steps).reshape(2, steps)), tint)
    for x, side in ((x0, -1), (x1, 1)):
        points = np.concatenate([c + (x, 0, 0) + way * radius for radius in (r0, r1)])
        mesh.add(material, points, np.tile((side, 0, 0), (2 * steps, 1)), quads(np.arange(2 * steps).reshape(2, steps)), tint)
    for k, side in ((0, -1), (-1, 1)):
        along = np.cross((1, 0, 0), way[k])
        along = along if along @ (way[-1] - way[0]) * side > 0 else -along
        mesh.add(material, [c + (x, 0, 0) + way[k] * radius for x, radius in ((x0, r0), (x1, r0), (x1, r1), (x0, r1))], np.tile(along, (4, 1)), [[0, 1, 2], [0, 2, 3]], tint)


def foil(middle, thick, tint, material=METAL):
    """Curved blade: grid of points in its middle and how thick it is there. Both faces meet at the edge."""
    a, b = np.gradient(middle, axis=0), np.gradient(middle, axis=1)
    normals = np.cross(a, b)
    normals /= np.linalg.norm(normals, axis=2, keepdims=True)
    index = np.arange(middle.shape[0] * middle.shape[1]).reshape(middle.shape[:2])
    for side in (-1, 1):
        mesh.add(material, (middle + side * normals * thick[..., None] / 2).reshape(-1, 3), (side * normals).reshape(-1, 3), quads(index), tint)


def screw(c, x, r, blades, way, turn):
    """Ship's screw with broad blades that are twisted and swept back."""
    mesh.lathe(c + (x, 0, 0), (1, 0, 0), [(-0.06, r * 0.27), (0.05, r * 0.24)], BRIGHT, BRONZE, 24, exact=True)
    # Close together at the tip, so that it is round
    span, chord = np.sin(np.linspace(0, math.pi / 2, 14)), np.sin(np.linspace(-1, 1, 9) * math.pi / 2)
    for k in range(blades):
        points, thick = np.zeros((14, 9, 3)), np.zeros((14, 9))
        for i, s in enumerate(span):
            out = r * (0.2 + 0.63 * s)
            pitch = math.atan2(r * 0.42, out * 1.25)
            wide = r * 0.33 * (0.62 + 0.75 * s) * max(1 - s ** 4, 0.0004) ** 0.5
            for j, u in enumerate(chord):
                angle = turn + k * math.tau / blades + way * (0.42 * s * s + u * wide * math.cos(pitch) / out)
                points[i, j] = on(c, x + u * wide * math.sin(pitch), angle, out)
                thick[i, j] = r * 0.055 * (1 - 0.75 * s) * (1 - u * u) + 0.0008
        foil(points, thick, BRONZE, BRIGHT)


def fin(c, long, r, angle, tint):
    """Fin with a rudder behind it, as wide as the body."""
    for x0, x1, tone in ((long - 1.0, long - 0.56, tint), (long - 0.545, long - 0.4, shade(tint, 0.8))):
        span, chord = np.linspace(0, 1, 4), np.linspace(0, 1, 6)
        points, thick = np.zeros((4, 6, 3)), np.zeros((4, 6))
        for i, s in enumerate(span):
            for j, u in enumerate(chord):
                start = x0 + (0.2 * s ** 1.3 if x0 < long - 0.6 else 0)
                x = start + (x1 - start) * u
                root = tail(x, long, r) - 0.008
                points[i, j] = on(c, x, angle, root + (r * 0.99 - root) * s)
                front = x0 < long - 0.6
                thick[i, j] = (0.026 - 0.01 * s) * ((min(u * 2.6, 1) ** 0.5 if front else 1 - 0.85 * u)) + 0.002
        foil(points, thick, tone)
        # Outer edge
        edge = np.concatenate([on(np.zeros(3), 0, angle + math.pi / 2, 1)[None] * side * thick[-1][:, None] / 2 + points[-1] for side in (-1, 1)])
        mesh.add(METAL, edge, np.tile(on(np.zeros(3), 0, angle, 1), (12, 1)), quads(np.arange(12).reshape(2, 6)), tone)


def cover(c, x0, x1, a0, a1, r, tint):
    """Lid in the body with a screw in every corner."""
    arc(c, x0, x1, r - 0.004, r + 0.003, a0, a1, tint, steps=7)
    for x in (x0 + 0.02, x1 - 0.02):
        for a in (a0 + 0.06, a1 - 0.06):
            way = on(np.zeros(3), 0, a, 1)
            mesh.lathe(c + (x, 0, 0) + way * (r + 0.002), way, [(0, 0.008), (0.003, 0.007)], BRIGHT, STEEL, 8, exact=True)


def number(c, x, r, text, side, tall=0.15):
    """White number painted along the body, upright on both sides."""
    for i, sign in enumerate(text):
        u0, v0, u1, v1 = kit.decals.window(kit.SHEETS["markings"], sign)
        middle = x + side * (i - (len(text) - 1) / 2) * tall * 0.62
        points, normals, uv = [], [], []
        for k in range(5):
            a = (0.5 - k / 4) * tall / r
            way = np.array((0, math.sin(a), side * math.cos(a)))
            for j in (0, 1):
                points.append(c + (middle + side * (j - 0.5) * tall, 0, 0) + way * (r + 0.0025))
                normals.append(way)
                uv.append((u0 + (u1 - u0) * j, v0 + (v1 - v0) * k / 4))
        mesh.add("markings", points, normals, quads(np.arange(10).reshape(5, 2)), (226, 224, 212), np.array(uv), 0.9)


def torpedo(center, long, r, paint, stands):
    """Its smooth body for the map, everything else as a detail. center: the tip of the nose, towards -x."""
    c = np.array(center, dtype=float)
    first, head, middle, back = PAINTS[paint]
    rough = outline(long, r, 0.03, NOSE, 4) + outline(long, r, long - TAIL, long - 0.36, 5)
    mesh.lathe(c, (1, 0, 0), [(x, 0.965 * out - 0.002) for x, out in rough], METAL, middle or STEEL, 14, exact=True)
    with fine(f"torpedo_{round(long * 100)}_{paint}", c):
        joints = (NOSE, 1.55, long * 0.56, long - TAIL)
        parts = [(0.004, NOSE, first, 9), (NOSE, joints[1], head, 2), (joints[1], joints[2], middle, 2), (joints[2], joints[3], back, 2), (joints[3], long - 0.34, back, 12)]
        for x0, x1, tint, steps in parts:
            mesh.lathe(c, (1, 0, 0), outline(long, r, x0, x1, steps), BRIGHT if tint is None else METAL, tint or STEEL, 40, x0 < 0.1, exact=True)
        for x in joints:
            mesh.lathe(c + (x, 0, 0), (1, 0, 0), [(-0.006, r + 0.0015), (0.006, r + 0.0015)], METAL, (24, 24, 26), 40, False, exact=True)
            for a in np.linspace(0, math.tau, 16, endpoint=False):
                way = on(np.zeros(3), 0, a + 0.1, 1)
                mesh.lathe(c + (x + 0.035, 0, 0) + way * (r - 0.001), way, [(0, 0.0095), (0.002, 0.008)], METAL, (30, 30, 32), 7, exact=True)
        mesh.lathe(c + (joints[1] + 0.12, 0, 0), (1, 0, 0), [(0, r + 0.003), (0.05, r + 0.003)], METAL, (206, 176, 60) if paint != 1 else SCARLET, 40, exact=True)
        for x, a in ((joints[1] - 0.5, 0.5), (joints[1] - 0.5, math.pi - 0.5), (joints[2] + 0.4, 0.35), (joints[2] + 0.4, math.pi - 0.35), (joints[2] - 0.7, 0.3), (joints[2] - 0.7, math.pi - 0.3)):
            cover(c, x, x + 0.24, a - 0.2, a + 0.2, r, shade(back if x > joints[2] else (middle or STEEL) if x > joints[1] else head, 0.86))
        for side in (-1, 1):
            number(c, long - TAIL - 0.34, r, f"{53 + paint * 12}", side)
            number(c, joints[1] - 0.95 + 0.3, r, f"{4 + paint}", side, 0.12)
        # Guide on top, which runs in the slot of the tube
        mesh.box(c + (long * 0.48, r - 0.01, -0.02), c + (long * 0.48 + 0.16, r + 0.022, 0.02), BRIGHT, STEEL, 0.006)
        for k in range(4):
            fin(c, long, r, k * math.pi / 2, shade(back, 0.8))
        screw(c, long - 0.27, r, 5, 1, 0.3)
        screw(c, long - 0.12, r, 4, -1, 0.0)
        mesh.lathe(c + (long - 0.07, 0, 0), (1, 0, 0), [(0, r * 0.22), (0.03, r * 0.2), (0.06, r * 0.13), (0.075, r * 0.03)], BRIGHT, BRONZE, 20, exact=True)
        # Saddle below and a steel band with a clamp above, at every stand of the rack
        for x in stands:
            arc(c, x - 0.06, x + 0.06, r + 0.012, r + 0.05, math.radians(218), math.radians(322), FRAME)
            arc(c, x - 0.05, x + 0.05, r + 0.001, r + 0.013, math.radians(214), math.radians(326), (30, 30, 32))
            arc(c, x - 0.03, x + 0.03, r + 0.001, r + 0.007, math.radians(-30), math.radians(210), STEEL, BRIGHT, 20)
            for a in (math.radians(52), math.radians(128)):
                way, along = on(np.zeros(3), 0, a, 1), on(np.zeros(3), 0, a + math.pi / 2, 1)
                p = c + (x, 0, 0) + way * (r + 0.02)
                mesh.lathe(p - along * 0.045, along, [(0, 0.009), (0.09, 0.009)], BRIGHT, STEEL, 8, exact=True)
                for d in (-0.03, 0.018):
                    mesh.lathe(p + along * d, along, [(0, 0.017), (0.012, 0.017)], METAL, SCARLET, 6, exact=True)


def beam(x, low, high, axis):
    """Double-T beam of the rack: upright at x (axis 1) or across (axis 2)."""
    low, high = np.array(low, dtype=float), np.array(high, dtype=float)
    other = 3 - axis
    for near in (True, False):
        a, b = low.copy(), high.copy()
        if near:
            b[other] = a[other] + 0.012
        else:
            a[other] = b[other] - 0.012
        mesh.box(a + (x - 0.05, 0, 0), b + (x + 0.05, 0, 0), METAL, FRAME, 0.003)
    a, b = low + (x - 0.007, 0, 0), high + (x + 0.007, 0, 0)
    a[other] += 0.012
    b[other] -= 0.012
    mesh.box(a, b, METAL, FRAME, 0)


def rack(plan, low, high):
    """Torpedoes side by side and above each other in their saddles, their noses towards the bow."""
    y, deep, tall, long = low[1], high[2] - low[2], high[1] - low[1], high[0] - low[0]
    count, layers = max(1, round(deep / 0.72)), max(1, round((tall - 0.3) / 0.8))
    wide = (deep - 0.12) / count
    r = min(wide / 2 - 0.03, 0.31)
    rise = (tall - 0.16) / layers
    # The collision follows the bodies: nobody gets through between them, but shots hit what one sees
    edge = 0.06 + wide / 2 - r
    plan.hidden((low[0] + 0.12, y, low[2] + edge + 0.3 * r), (high[0] - 0.75, high[1], high[2] - edge - 0.3 * r), "round")
    plan.hidden((low[0] + 0.3, y, low[2]), (high[0] - 0.9, y + 0.2, high[2]), "round")
    for layer in range(layers):
        h = y + 0.16 + (layer + 0.5) * rise
        for x0, x1, tall_part, wide_part in ((0.3, TAIL + 0.1, 0.42, 0.93), (0.05, 0.1, 0.35, 0.45)):
            plan.hidden((low[0] + x0, h - r * tall_part, low[2] + 0.06 + wide / 2 - r * wide_part), (high[0] - x1, h + r * tall_part, high[2] - 0.06 - wide / 2 + r * wide_part), "round")
    stands = np.linspace(0.85, long - TAIL - 0.55, 3)
    for z in (low[2] + 0.05, high[2] - 0.05):
        mesh.box((low[0] + 0.3, y, z - 0.05), (high[0] - 0.9, y + 0.1, z + 0.05), METAL, shade(FRAME, 0.7), 0.01)
    for x in stands:
        for z in (low[2], high[2] - 0.1):
            plan.hidden((low[0] + x - 0.05, y, z), (low[0] + x + 0.05, high[1], z + 0.1), "round")
            beam(low[0] + x, (0, y + 0.1, z), (0, high[1], z + 0.1), 1)
            mesh.box((low[0] + x - 0.1, y + 0.1, z - 0.0), (low[0] + x + 0.1, y + 0.116, z + 0.1), METAL, FRAME, 0.004)
        for layer in range(layers):
            h = y + 0.16 + (layer + 0.5) * rise - r - 0.045
            beam(low[0] + x, (0, h - 0.075, low[2] + 0.1), (0, h, high[2] - 0.1), 2)
        beam(low[0] + x, (0, high[1] - 0.08, low[2] + 0.1), (0, high[1], high[2] - 0.1), 2)
    for layer in range(layers):
        h = y + 0.16 + (layer + 0.5) * rise
        for i in range(count):
            torpedo((low[0], h, low[2] + 0.06 + wide * (i + 0.5)), long, r, (i + layer * 2) % 3, stands)
    # Runners with rollers along the outside, over which the crew pulls the chains
    for layer in range(1, layers):
        h = y + 0.16 + layer * rise
        for z, side in ((low[2], -1), (high[2], 1)):
            plan.hidden((low[0] + stands[0] - 0.12, h - 0.03, z - side * 0.05 - 0.05), (low[0] + stands[-1] + 0.12, h + 0.03, z - side * 0.05 + 0.05), "round")
            mesh.tube([(low[0] + stands[0] - 0.12, h, z - side * 0.05), (low[0] + stands[-1] + 0.12, h, z - side * 0.05)], 0.02, METAL, (214, 172, 52), 10, caps=True)
