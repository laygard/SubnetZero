"""Parts of the control room of the map "U-Boot": helm, seats, periscope stand, ballast valves and all the boxes and cables below its ceiling. See uboot.py."""
import math

import numpy as np

import uboot_parts as parts
from map_kit import BLACK, METAL, STEEL, WHITE, mesh, shade
from uboot_parts import BRASS, CHROME, CREAM, GRAPHITE, IVORY, LEATHER, SCARLET, drum, fine, front, ring, wheel

GREEN, BOX, AMBER = (132, 158, 136), (176, 186, 176), "lamp_warm"


def turn_of(face):
    return round(math.degrees(math.atan2(face.normal[0], face.normal[2])))


def seat(plan, x, z, floor, side):
    """Seat of a helmsman on one leg, bolted to the deck. side: where the person looks."""
    way = np.array((x - 0.29, floor, z - 0.29)), np.array((x + 0.29, floor + 0.5, z + 0.29))
    plan.boxes.append((*way, "round"))
    face = front(*way, side)
    a = face.start + (face.end - face.start) / 2
    drum((x, floor, z), (0, 1, 0), [(0, 0.2), (0.03, 0.2), (0.06, 0.08), (0.38, 0.07)], GRAPHITE, 20)
    face.box(a - 0.27, floor + 0.37, a + 0.27, floor + 0.5, -0.56, -0.02, "cloth", LEATHER, 0.04)
    face.box(a - 0.25, floor + 0.5, a + 0.25, floor + 1.06, -0.58, -0.46, "cloth", LEATHER, 0.04)
    face.box(a - 0.17, floor + 1.12, a + 0.17, floor + 1.3, -0.57, -0.45, "cloth", LEATHER, 0.04)
    ends = face.point(a - 0.27, floor + 0.5, -0.58), face.point(a + 0.27, floor + 1.3, -0.44)
    plan.hidden(np.minimum(*ends), np.maximum(*ends), "round")
    with fine("seat", (x, floor, z), turn_of(face)):
        for s in (-1, 1):
            b = a + s * 0.3
            face.box(b - 0.035, floor + 0.68, b + 0.035, floor + 0.74, -0.5, -0.08, "cloth", LEATHER, 0.02)
            face.tube([(b, floor + 0.42, -0.42), (b, floor + 0.68, -0.42)], 0.014, CHROME, sides=10, caps=True)
            face.tube([(b, floor + 0.42, -0.16), (b, floor + 0.68, -0.16)], 0.014, CHROME, sides=10, caps=True)
            face.tube([(a + s * 0.09, floor + 1.02, -0.52), (a + s * 0.09, floor + 1.16, -0.52)], 0.012, CHROME, sides=10)
        for k in range(8):  # seams of the leather
            b = a + (k - 3.5) * 0.062
            face.tube([(b, floor + 0.56, -0.455), (b, floor + 1.02, -0.455)], 0.02, shade(LEATHER, 0.92), sides=8)
            face.tube([(b, floor + 0.497, -0.42), (b, floor + 0.497, -0.07)], 0.018, shade(LEATHER, 0.92), sides=8)
        parts.bolts(np.array((x, floor + 0.03, z)), (0, 1, 0), 0.16, 6, 0.014)


def stool(plan, x, z, floor):
    plan.boxes.append((np.array((x - 0.17, floor, z - 0.17)), np.array((x + 0.17, floor + 0.5, z + 0.17)), "round"))
    drum((x, floor, z), (0, 1, 0), [(0, 0.17), (0.025, 0.17), (0.05, 0.045), (0.42, 0.045)], CHROME, 20)
    mesh.lathe((x, floor, z), (0, 1, 0), [(0.41, 0.15), (0.43, 0.18), (0.48, 0.18), (0.505, 0.15), (0.51, 0.0)], "cloth", (40, 42, 46), 24)


def helm(plan, low, high, side):
    """Desk of the two planesmen with a wheel, pedals and large round dials for each."""
    parts.console(plan, low, high, side, kind="helm")
    face = front(low, high, side)
    y = low[1]
    a0, a1 = sorted((face.start, face.end))
    for share in (0.25, 0.75):
        a = a0 + (a1 - a0) * share
        with fine("helm_wheel", face.point(a, y, 0), turn_of(face)):
            face.box(a - 0.09, y + 0.5, a + 0.09, y + 0.7, -0.02, 0.06, METAL, GRAPHITE, 0.02)
            face.tube([(a, y + 0.6, 0.0), (a, y + 0.66, 0.14), (a, y + 0.9, 0.2)], 0.028, CHROME, sides=14)
            face.box(a - 0.07, y + 0.87, a + 0.07, y + 0.95, 0.16, 0.24, METAL, BLACK, 0.02)
            face.tube([(a - 0.12, y + 1.05, 0.22), (a - 0.17, y + 0.98, 0.21), (a - 0.14, y + 0.89, 0.2), (a, y + 0.9, 0.2), (a + 0.14, y + 0.89, 0.2), (a + 0.17, y + 0.98, 0.21), (a + 0.12, y + 1.05, 0.22)], 0.017, BLACK, sides=12, caps=True)
            for s in (-1, 1):
                face.box(a + s * 0.14 - 0.06, y + 0.08, a + s * 0.14 + 0.06, y + 0.3, 0.0, 0.05, METAL, STEEL, 0.012)


def periscope_stand(plan, x0, z0, x1, z1, floor, scopes, ceiling):
    """Low platform with a yellow edge around the periscopes, a rail at its end and the drive of the masts below the ceiling."""
    high = floor + 0.16
    plan.boxes.append((np.array((x0, floor, z0)), np.array((x1, high, z1)), "base:tread"))
    mesh.box((x0 + 0.03, floor, z0 + 0.03), (x1 - 0.03, high - 0.012, z1 - 0.03), METAL, GRAPHITE, 0.01, 0.95)
    mesh.box((x0 + 0.08, high - 0.03, z0 + 0.08), (x1 - 0.08, high, z1 - 0.08), "base:tread", (92, 98, 106), 0, 0.95)
    for a, b in (((x0, z0), (x1, z0 + 0.08)), ((x0, z1 - 0.08), (x1, z1)), ((x0, z0 + 0.08), (x0 + 0.08, z1 - 0.08)), ((x1 - 0.08, z0 + 0.08), (x1, z1 - 0.08))):
        mesh.box((a[0], high - 0.05, a[1]), (b[0], high + 0.004, b[1]), METAL, (206, 164, 48), 0.008)
    for x, z in scopes:
        with fine("mast_drive", (x, ceiling, z)):
            drum((x, ceiling - 0.62, z), (0, 1, 0), [(0, 0.24), (0.03, 0.36), (0.62, 0.36)], GREEN, 48)
            for h in (0.52, 0.16):
                ring((x, ceiling - h, z), (0, 1, 0), 0.365, 0.014, shade(GREEN, 0.8))
                parts.bolts((x, ceiling - h - 0.05, z), (0, 1, 0), 0.372, 14, 0.012)
            for angle, tall in ((20, 0.4), (140, 0.5), (250, 0.36)):
                d = np.array((math.cos(math.radians(angle)), 0, math.sin(math.radians(angle))))
                p = np.array((x, ceiling, z)) + d * 0.43
                drum(p - (0, tall, 0), (0, 1, 0), [(0, 0.05), (0.02, 0.075), (tall, 0.075)], shade(GREEN, 0.9), 20)
                mesh.rod(p - (0, tall + 0.12, 0), p - (0, tall, 0), 0.028, METAL, CHROME, 14)
            for s in (-1, 1):
                mesh.box((x + s * 0.32 - 0.07, ceiling - 0.44, z - 0.12), (x + s * 0.32 + 0.07, ceiling - 0.22, z + 0.12), METAL, shade(GREEN, 0.95), 0.02)
                mesh.tube([(x + s * 0.4, ceiling - 0.3, z + 0.05), (x + s * 0.52, ceiling - 0.3, z + 0.08), (x + s * 0.54, ceiling, z + 0.1)], 0.018, METAL, BLACK, 10)


def ballast_valves(plan, low, high, side):
    """Pipes of the ballast tanks with a row of hand wheels in front of a plate."""
    plan.boxes.append((low, high, "round"))
    face = front(low, high, side)
    a0, a1 = sorted((face.start, face.end))
    y, deep = low[1], (high - low)[face.axis]
    face.box(a0, y, a1, high[1], -deep, -0.12, METAL, shade(GREEN, 0.85), 0.012, 0.95)
    face.box(a0, y, a1, y + 0.12, -0.13, -0.01, METAL, BLACK, 0)
    count = max(2, round((a1 - a0) / 0.32))
    for i in range(count):
        a = a0 + (i + 0.5) * (a1 - a0) / count
        with fine(f"ballast_{i % 2}", face.point(a, y, 0), turn_of(face)):
            white, tone = (212, 212, 202), ((44, 104, 66), SCARLET)[i % 2]
            face.tube([(a, y + 0.12, -0.05), (a, y + 2.2, -0.05)], 0.05, white, sides=20)
            for h in (0.5, 0.95, 1.7):
                drum(face.point(a, y + h, -0.05), (0, 1, 0), [(0, 0.05), (0, 0.082), (0.03, 0.082), (0.03, 0.05)], white, 20)
                drum(face.point(a, y + h + 0.036, -0.05), (0, 1, 0), [(0, 0.05), (0, 0.082), (0.03, 0.082), (0.03, 0.05)], white, 20)
            for h, r in ((1.25 + 0.16 * (i % 2), 0.12), (0.72, 0.085)):
                c = face.point(a, y + h, -0.05)
                drum(c - np.array((0, 0.08, 0)), (0, 1, 0), [(0, 0.05), (0.03, 0.085), (0.13, 0.085), (0.16, 0.05)], white, 20)
                drum(c, face.normal, [(0, 0.05), (0.09, 0.045), (0.11, 0.02), (0.15, 0.016)], BRASS, 16)
                wheel(c + face.normal * 0.14, face.normal, r, tone)
            parts.dial(face, a, y + 2.0, 0.07, -80 + 90 * (i % 2), 0.0)
            face.box(a - 0.06, y + 1.56, a + 0.06, y + 1.61, 0.0, 0.004, METAL, BLACK, 0)
    # They all come out of one thick pipe, which goes up through the ceiling at both ends
    roof = parts.roof_above(plan, face.point((a0 + a1) / 2, high[1], -0.05))
    points = [(a0 + 0.12, roof, -0.05), (a0 + 0.12, y + 2.24, -0.05), (a1 - 0.12, y + 2.24, -0.05), (a1 - 0.12, roof, -0.05)]
    face.tube(points, 0.075, (212, 212, 202), sides=18)
    for p in (points[0], points[-1]):
        drum(face.point(*p), (0, -1, 0), [(0, 0.13), (0.02, 0.13), (0.02, 0.075)], (212, 212, 202), 20)
    ends = face.point(a0, y + 2.17, -0.12), face.point(a1, roof, 0.02)
    plan.hidden(np.minimum(*ends), np.maximum(*ends), "canopy")


def crowded_ceiling(places, top):
    """What hangs below the ceiling: boxes, cable trays, loudspeakers, valves and round lamps. places: (x, z, kind, turned by 90 degrees)."""
    for x, z, kind, turned in places:
        turn = 90 if turned else 0

        def at(a, down, c):
            return np.array((x + c, top - down, z - a) if turned else (x + a, top - down, z + c), dtype=float)

        def box(a0, d0, c0, a1, d1, c1, tint, bevel=0.012, material=METAL):
            p, q = at(a0, d0, c0), at(a1, d1, c1)
            mesh.box(np.minimum(p, q), np.maximum(p, q), material, tint, bevel)

        def line(points, r, tint, sides=10):
            mesh.tube([at(*p) for p in points], r, METAL, tint, sides)

        with fine(f"ceiling_{kind}", (x, top, z), turn):
            CEILING[kind](at, box, line)


def screws(at, box, a0, c0, a1, c1, down):
    for a in (a0 + 0.03, a1 - 0.03):
        for c in (c0 + 0.03, c1 - 0.03):
            mesh.lathe(at(a, down, c), (0, -1, 0), [(0, 0.011), (0.007, 0.009)], METAL, CHROME, 8, exact=True)


def cables(at, box, line):
    """Tray with a bundle of cables, 2 m."""
    rng = np.random.default_rng(7)
    for a in np.arange(-0.9, 1.0, 0.45):
        box(a - 0.015, 0.0, -0.24, a + 0.015, 0.2, -0.22, STEEL, 0)
        box(a - 0.015, 0.0, 0.22, a + 0.015, 0.2, 0.24, STEEL, 0)
        box(a - 0.02, 0.19, -0.24, a + 0.02, 0.205, 0.24, STEEL, 0)
    for a in (-1.02, 1.02):  # blocks that hold back a fire, the cables go into them
        box(a - 0.03, 0.0, -0.25, a + 0.03, 0.215, 0.25, (150, 74, 52), 0.006)
    tones = (BLACK, (150, 146, 132), GRAPHITE, (178, 172, 154), (44, 46, 50), (120, 116, 104))
    for layer in range(3):
        for k in range(9 - layer):
            r = 0.013 + 0.006 * rng.random()
            c = (k - (8 - layer) / 2) * 0.047
            sag = lambda: float(rng.uniform(-0.012, 0.012))
            line([(a, 0.172 - layer * 0.034 + sag() * 0.5, c + sag()) for a in np.linspace(-1.02, 1.02, 4)], r, tones[int(rng.integers(6))], 6)
    line([(-0.4, 0.17, 0.2), (-0.3, 0.26, 0.25), (0.1, 0.27, 0.26), (0.3, 0.16, 0.2)], 0.012, BLACK, 8)


def boxes(at, box, line):
    """Two switch boxes, a loudspeaker and the cables between them."""
    box(-0.8, 0.0, -0.26, -0.18, 0.26, 0.2, BOX, 0.025)
    box(-0.77, 0.25, -0.23, -0.21, 0.275, 0.17, shade(BOX, 1.08), 0.008)
    screws(at, box, -0.77, -0.23, -0.21, 0.17, 0.275)
    for k in range(4):
        mesh.lathe(at(-0.66 + k * 0.11, 0.275, -0.12), (0, -1, 0), [(0, 0.026), (0.02, 0.022), (0.026, 0.014)], METAL, BLACK, 18)
    for k in range(5):
        box(-0.68 + k * 0.09, 0.274, 0.02, -0.65 + k * 0.09, 0.284, 0.05, WHITE, 0, ("led", "lamp_red", AMBER)[k % 3])
    drum(at(0.12, 0.0, -0.05), (0, -1, 0), [(0, 0.05), (0.08, 0.05), (0.12, 0.12), (0.22, 0.17), (0.24, 0.17), (0.22, 0.14)], (188, 194, 196), 32)
    for r in (0.04, 0.08, 0.12):
        ring(at(0.12, 0.215, -0.05), (0, 1, 0), r, 0.006, GRAPHITE)
    box(0.42, 0.0, -0.2, 0.82, 0.18, 0.16, SCARLET, 0.02)
    box(0.44, 0.17, -0.18, 0.8, 0.19, 0.14, shade(SCARLET, 1.15), 0.006)
    screws(at, box, 0.44, -0.18, 0.8, 0.14, 0.19)
    for k in range(4):
        c, d = -0.16 + k * 0.08, -0.12 + k * 0.06
        for a, side, across in ((-0.182, 1, c), (0.422, -1, d)):
            drum(at(a, 0.1, across), at(side, 0, 0) - at(0, 0, 0), [(0, 0.026), (0.018, 0.026), (0.02, 0.021), (0.036, 0.019), (0.04, 0.013)], CHROME, 14)
        line([(-0.19, 0.1, c), (-0.12, 0.1, c), (0.0, 0.08, -0.2 + k * 0.1), (0.28, 0.07, -0.22 + k * 0.1), (0.36, 0.1, d), (0.43, 0.1, d)], 0.013, (BLACK, GRAPHITE, (150, 146, 132), BLACK)[k], 10)


def air(at, box, line):
    """Air duct with an outlet, a pipe with two valves and a lamp in a cage."""
    box(-0.9, 0.02, -0.26, 0.25, 0.24, 0.02, (186, 188, 178), 0.02)
    for a in (-0.88, -0.32, 0.22):
        box(a - 0.02, 0.0, -0.275, a + 0.02, 0.255, 0.035, shade((186, 188, 178), 0.82), 0.004)
    for k in range(7):
        box(-0.76 + k * 0.05, 0.235, -0.22, -0.735 + k * 0.05, 0.25, -0.03, GRAPHITE, 0)
    line([(-0.95, 0.0, 0.15), (-0.95, 0.1, 0.15), (0.45, 0.1, 0.15), (0.62, 0.1, 0.1), (0.95, 0.1, 0.1), (0.95, 0.0, 0.1)], 0.045, (74, 110, 150), 18)
    for a, c in ((-0.95, 0.15), (0.95, 0.1)):
        drum(at(a, 0, c), (0, -1, 0), [(0, 0.08), (0.014, 0.08), (0.014, 0.045)], (74, 110, 150), 20)
    for a, tone in ((-0.4, SCARLET), (0.1, (44, 104, 66))):
        drum(at(a - 0.08, 0.1, 0.15), at(1, 0, 0) - at(0, 0, 0), [(0, 0.045), (0.02, 0.075), (0.14, 0.075), (0.16, 0.045)], BRASS, 20)
        mesh.rod(at(a, 0.1, 0.15), at(a, 0.24, 0.15), 0.014, METAL, CHROME, 12)
        wheel(at(a, 0.25, 0.15), (0, -1, 0), 0.085, tone)
    drum(at(0.62, 0.0, -0.14), (0, -1, 0), [(0, 0.13), (0.06, 0.13), (0.09, 0.115)], (150, 140, 96), 32)
    mesh.lathe(at(0.62, 0.09, -0.14), (0, -1, 0), [(0, 0.1), (0.06, 0.098), (0.11, 0.07), (0.13, 0.0)], AMBER, WHITE, 28)
    for angle in range(0, 180, 45):
        d = np.array((math.cos(math.radians(angle)), 0, math.sin(math.radians(angle)))) * 0.115
        c = at(0.62, 0, -0.14)
        mesh.tube([c + d - (0, 0.08, 0), c + d - (0, 0.18, 0), c - (0, 0.235, 0), c - d - (0, 0.18, 0), c - d - (0, 0.08, 0)], 0.006, METAL, CHROME, 8)
    ring(at(0.62, 0.15, -0.14), (0, 1, 0), 0.112, 0.006, CHROME)


CEILING = {"cables": cables, "boxes": boxes, "air": air}


def plot_table(plan, x, z, floor, r=0.52, tall=0.95):
    """Round table with a lit glass, on which the course is drawn."""
    for a, b in ((1.0, 0.42), (0.42, 1.0), (0.76, 0.76)):
        plan.boxes.append((np.array((x - r * a, floor, z - r * b)), np.array((x + r * a, floor + tall, z + r * b)), "round"))
    drum((x, floor, z), (0, 1, 0), [(0, r * 0.9), (0.08, r * 0.9), (0.1, r * 0.82), (0.72, r * 0.82), (0.8, r), (tall - 0.02, r), (tall, r - 0.03), (tall - 0.012, r - 0.05)], CREAM, 48)
    with fine("plot_table", (x, floor, z)):
        up = np.array((0, 1.0, 0))
        parts.disc(np.array((x, floor + tall - 0.008, z)), up, np.array((0, 0, -1.0)), r - 0.045, "round", "screens")
        ring((x, floor + tall, z), up, r - 0.04, 0.012, CHROME, (49, 8))
        ring((x, floor + 0.86, z), up, r + 0.05, 0.013, CHROME, (49, 8))
        for k in range(6):
            d = np.array((math.cos(k * math.pi / 3 + 0.3), 0, math.sin(k * math.pi / 3 + 0.3)))
            mesh.rod((x, floor + 0.86, z) + d * (r - 0.01), (x, floor + 0.86, z) + d * (r + 0.05), 0.009, METAL, CHROME, 8)
        for k in range(12):
            d = np.array((math.cos(k * math.pi / 6), 0, math.sin(k * math.pi / 6)))
            mesh.beam((x, floor + tall - 0.007, z) + d * 0.06, (x, floor + tall - 0.007, z) + d * (r - 0.06), 0.0025, 0.001, METAL, (20, 46, 34))
        for p, q in (((-0.3, 0.1), (-0.05, 0.0)), ((-0.05, 0.0), (0.2, -0.22))):
            mesh.beam((x + p[0], floor + tall - 0.005, z + p[1]), (x + q[0], floor + tall - 0.005, z + q[1]), 0.006, 0.001, METAL, SCARLET)
        mesh.beam((x - 0.1, floor + tall + 0.004, z + 0.22), (x + 0.26, floor + tall + 0.004, z + 0.12), 0.05, 0.006, METAL, IVORY)
