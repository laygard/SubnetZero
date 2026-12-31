"""Parts of the map "Borgo": houses of a hill town in warm plaster and field stone, columns, parapets, a church with its bell tower,
wine barrels, stalls and troughs with flowers."""
import math

import numpy as np

import map_kit as kit
import stones
import wadi
import wadi_parts as parts
from geometry import quads as kit_quads
from houses import PICTURES, glass_window
from map_kit import CONCRETE, METAL, WOOD, around, mesh, random, shade
from map_scenery import ROOF, RUBBLE, STUCCO, arch, gabled, hedge, leaf_cards
from plants import own_numbers
from wadi_parts import arch_ring, lay_face, opening, panel

OCHRE, HONEY, CREAM, PALE = (238, 188, 116), (242, 208, 146), (248, 230, 194), (246, 236, 214)
ROSE, TERRACOTTA, STONE = (236, 180, 148), (222, 146, 106), (240, 226, 202)
GREEN, BROWN, OLIVE = (74, 104, 82), (124, 84, 56), (116, 122, 84)
BEAM, IRON, SERPENTINE = (206, 168, 128), (50, 48, 48), (104, 122, 104)
WARES = (((206, 62, 40), (226, 150, 52), (122, 150, 60), (240, 208, 92)), ((96, 52, 96), (150, 170, 76), (214, 74, 52)), ((226, 150, 52), (240, 208, 92), (190, 66, 60), (110, 140, 60)))
STRIPES = (((168, 60, 46), (242, 232, 210)), ((88, 116, 82), (242, 232, 210)), ((214, 152, 70), (242, 232, 210)))


def pitched(x0, z0, x1, z1, y, tint, wall, rise=0.36, over=0.32):
    """Low roof of clay tiles. Only its lowest row and the ridge are single tiles, which is all that one sees from the streets."""
    along = "x" if x1 - x0 >= z1 - z0 else "z"
    half = min(x1 - x0, z1 - z0) / 2
    gabled(x0, z0, x1, z1, y - 0.02, y, y + half * rise, STUCCO, wall, roof_tint=tint, along=along, overhang=over, windows=False, step=3.0)
    middle, start, end = ((z0 + z1) / 2, x0, x1) if along == "x" else ((x0 + x1) / 2, z0, z1)

    def at(place, height, out):
        return np.array((place, height, middle + out) if along == "x" else (middle + out, height, place), dtype=float)

    across, up = at(1, 0, -middle) - at(0, 0, -middle), kit.unit(np.array((0, 1.0, 0)))
    turns = np.linspace(0, math.pi, 4)
    count = round((end - start + 2 * over) / 0.45)
    for side in (-1, 1):
        for i in range(count):
            if random.random() < 0.04:
                continue
            edge, long = half + over - 0.34, random.uniform(0.37, 0.44)
            place = start - over + (i + 0.5) * (end - start + 2 * over) / count
            foot = at(place, y + (half - edge) * rise + 0.12 + random.uniform(-0.012, 0.02), side * edge)
            way = kit.unit(at(0, -rise, side * 1.0) - at(0, 0, 0))
            ring = [across * math.cos(t) + up * math.sin(t) for t in turns]
            tone = shade(tint, random.uniform(0.72, 1.0))
            points = [foot + n * 0.185 for n in ring] + [foot + way * long + n * 0.2 for n in ring]
            mesh.add(ROOF, points, ring * 2, kit_quads(np.arange(8).reshape(2, 4)), tone)
            mesh.add(ROOF, points[4:], [way] * 4, [[0, 1, 2], [0, 2, 3]], shade(tone, 0.55))
            # Closed below, because it reaches over the edge of the roof
            mesh.add(ROOF, [points[0], points[3], points[7], points[4]], [-up] * 4, [[0, 1, 2], [0, 2, 3]], shade(tone, 0.6))
    count = round((end - start + 2 * over) / 0.62)
    for i in range(count):
        a, b = (at(start - over + i * 0.62 + d, y + half * rise + 0.1 + random.uniform(-0.01, 0.02), 0) for d in (0, 0.65))
        mesh.lathe(a, b - a, [(0, 0.12), (np.linalg.norm(b - a), 0.135)], ROOF, shade(tint, random.uniform(0.75, 1.0)), 7, i in (0, count - 1), exact=True)
    if half > 1.8 and random.random() < 0.6:
        place = at(random.uniform(start + 1, end - 1), 0, random.uniform(-0.8, 0.8))
        top = y + half * rise + 0.8
        for low, high, size, stuff, tone in ((y, top, (0.3, 0.24), STUCCO, wall), (top, top + 0.09, (0.36, 0.3), CONCRETE, STONE), (top + 0.34, top + 0.4, (0.36, 0.3), ROOF, tint)):
            mesh.box((place[0] - size[0], low, place[2] - size[1]), (place[0] + size[0], high, place[2] + size[1]), stuff, tone, 0)
        for s in (-0.15, 0.15):
            mesh.box((place[0] + s - 0.05, top + 0.09, place[2] - 0.22), (place[0] + s + 0.05, top + 0.34, place[2] + 0.22), ROOF, tint, 0)


def thin(first, share, grow=1.0):
    """Keeps only a part of the twigs that were added since a number, and makes the rest a little larger."""
    for piece in mesh.pieces[first:]:
        if piece["material"] != "leaves":
            continue
        cards = len(piece["positions"]) // 4
        kept = np.sort(random.permutation(cards)[:max(1, round(cards * share))])
        rows = (kept[:, None] * 4 + np.arange(4)).ravel()
        for key in ("positions", "normals", "tint", "uv", "alpha"):
            if piece[key] is not None:
                piece[key] = piece[key][rows]
        corners = piece["positions"].reshape(-1, 4, 3)
        middle = corners.mean(1, keepdims=True)
        piece["positions"] = (middle + (corners - middle) * grow).reshape(-1, 3)
        start = np.arange(len(kept)) * 4
        piece["faces"] = np.concatenate([np.stack([start, start + 1, start + 2], 1), np.stack([start, start + 2, start + 3], 1)])


def far_home(x, z, w, d, y, h, tint, shutters, rng, foot=3.0, street=False):
    """House of the surroundings with as few triangles as possible. street: with a door, a plinth and a pipe for the rain."""
    # Where bullets reach the windows, their glass has to break.
    along, close = "x" if w > d else "z", math.hypot(x + w / 2, z + d / 2) < 52
    gabled(x, z, x + w, z + d, y - foot, y + h, y + h + min(w, d) * 0.2, STUCCO, tint, along=along, windows=False, step=4.0)
    for face in around(np.array((x, y, z)), np.array((x + w, y + h, z + d))):
        middle = face.point((face.start + face.end) / 2, 0)
        if middle @ face.normal > 0:
            continue  # looks away from the town
        count = max(1, round((face.end - face.start) / 2.8))
        entry = int(rng.integers(0, count))
        if street:
            face.flat(face.start, y, face.end, y + 0.5, 0.02, CONCRETE, shade(STONE, 0.66), 5)
            face.dirt(face.start, face.end, y + 0.5, 0.8, 0.8, 0.007)
            face.box(face.end - 0.22, y, face.end - 0.13, y + h, 0.01, 0.1, METAL, (150, 146, 138), 0)
            for _ in range(2):
                face.decal(str(rng.choice(["leak_1", "leak_2"])), rng.uniform(face.start + 1, face.end - 1), y + h - 0.95, rng.uniform(1.0, 2.0), 1.9, alpha=rng.uniform(0.35, 0.7), out=0.005)
        for level in np.arange(y + 1.0, y + h - 1.5, 2.8):
            for i in range(count):
                a = face.start + (i + 0.5) * (face.end - face.start) / count
                if street and i == entry and level < y + 2:
                    face.picture(str(rng.choice(("door", "door_glass"))), a, y + 0.1, 1.24, 2.35, shade(shutters, rng.uniform(0.9, 1.7)), 0.035)
                    face.box(a - 0.75, y - 0.02, a + 0.75, y + 0.12, 0, 0.45, CONCRETE, shade(STONE, 0.8), 0)
                    continue
                if rng.random() < 0.12:
                    continue
                if close:
                    glass_window(face, a, level, 0.9, 1.35, rng, False, shutters=shutters)
                    continue
                if rng.random() < 0.25:
                    face.picture("closed", a, level, 0.9, 1.35, shade(shutters, rng.uniform(0.85, 1.1)))
                    continue
                look, flip = str(rng.choice(PICTURES if not street else ("clear", "clear", "blind", "lace", "ajar"))), rng.random() < 0.5
                face.picture(look, a, level, 0.9, 1.35, shade(STONE, rng.uniform(1.05, 1.3)), 0.03, flip)
                if street:
                    face.picture_glass(look, a, level, 0.9, 1.35, (40, 46, 50), flip=flip)
                for s in (-1, 1):
                    face.picture("shutter", a + s * 0.79, level, 0.46, 1.35, shade(shutters, rng.uniform(0.85, 1.1)), 0.04, s * face.way < 0)


class Town:
    """Builds the parts and remembers all houses, so that doors and windows can be put where a wall is free in the end."""

    def __init__(self, plan):
        self.plan, self.houses, self.portals = plan, [], []

    def solid(self, x0, y0, z0, x1, y1, z1, material=STUCCO, tint=CREAM):
        return self.plan.solid((x0, y0, z0), (x1, y1, z1), material, tint, 0, 1.0)

    def house(self, x0, z0, x1, z1, base, top, tint, shutters, material=STUCCO):
        """top: height of the eaves above zero."""
        low, high = self.plan.solid((x0, base - 0.05, z0), (x1, top, z1), material, tint, 0.02, 2.4, skip=("-y",))
        self.houses.append((low, high, shutters, material, tint))
        pitched(x0, z0, x1, z1, top, shade((255, 244, 232), random.uniform(0.86, 1.0)), tint if material == STUCCO else shade(STONE, 0.96), rise=0.36)

    def lamp(self, x, y, z):
        parts.ceiling_lamp(x, y, z)
        self.plan.hidden((x - 0.14, y - 0.14, z - 0.14), (x + 0.14, y + 0.02, z + 0.14), "round")

    def portal(self, axis, a0, a1, base, top, d0, d1, tint):
        self.portals.append(((a0, base, d0 - 0.1), (a1, top, d1 + 0.1)) if axis == 0 else ((d0 - 0.1, base, a0), (d1 + 0.1, top, a1)))
        opening(self.plan, axis, a0, a1, base, top, d0, d1, tint, shade(STONE, 0.98), min(0.8, 1.0 / ((a1 - a0) / 2)))

    def coping(self, x0, z0, x1, z1, y):
        """Two rows of tiles with a ridge on top of a wall."""
        along = 0 if x1 - x0 > z1 - z0 else 2
        a0, a1, b0, b1 = (x0, x1, z0, z1) if along == 0 else (z0, z1, x0, x1)
        middle, half = (b0 + b1) / 2, (b1 - b0) / 2 + 0.12
        mesh.extrude([(middle - half, y - 0.03), (middle + half, y - 0.03), (middle + half, y + 0.03), (middle, y + half * 0.42), (middle - half, y + 0.03)], a0, a1, 2 - along, ROOF, (255, 244, 232))
        for i in range(round((a1 - a0) / 0.4)):
            p = a0 + i * 0.4
            place = np.array((p, y + half * 0.4, middle) if along == 0 else (middle, y + half * 0.4, p))
            way = np.array((1.0, 0.03, 0) if along == 0 else (0, 0.03, 1.0))
            mesh.lathe(place, way, [(0, 0.1), (0.42, 0.115)], ROOF, shade((255, 244, 232), random.uniform(0.72, 1.0)), 10, exact=True)

    def balustrade(self, x0, z0, x1, z1, y, high=0.95):
        """Parapet of plaster with posts and a coping of stone. It is closed, because it also stops shots."""
        self.plan.hidden((x0, y, z0), (x1, y + high, z1), RUBBLE)
        along, deep = (0, 2) if x1 - x0 > z1 - z0 else (2, 0)
        low, up = np.array((x0, y, z0), dtype=float), np.array((x1, y + high, z1), dtype=float)
        inner_low, inner_up = low.copy(), up - (0, 0.09, 0)
        inner_low[deep], inner_up[deep] = low[deep] + 0.012, up[deep] - 0.012
        inner_low[along], inner_up[along] = low[along] + 0.05, up[along] - 0.05
        mesh.box(inner_low, inner_up, STUCCO, CREAM, 0, 1.0, ("-y",))
        mesh.box((x0 - 0.02, y + high - 0.1, z0 - 0.02), (x1 + 0.02, y + high, z1 + 0.02), STUCCO, STONE, 0.02, 1.0)
        # Foot and posts go through the whole thickness, so that no thin edges stand at the open ends.
        mesh.box(low, (x1, y + 0.12, z1), STUCCO, shade(STONE, 0.94), 0, 1.0, ("-y",))
        length = up[along] - low[along]
        count = max(1, round(length / 1.7))
        for i in range(count + 1):
            a = low[along] + 0.1 + (length - 0.2) * i / count
            post_low, post_up = low + (0, 0.12, 0), up - (0, 0.1, 0)
            post_low[along], post_up[along] = a - 0.1, a + 0.1
            mesh.box(post_low, post_up, STUCCO, shade(STONE, random.uniform(0.9, 1.0)), 0, None, ("-y", "+y"))

    def arcade(self, axis, a0, a1, slab, d0, d1):
        """Flat arch between two columns, below the beam of the floor above."""
        arch(self.plan, axis, a0, a1, slab - 0.5, slab, d0, d1, STUCCO, shade(CREAM, 0.98))

    def crate(self, x0, z0, x1, z1, y, high):
        low, up = np.array((x0, y, z0), dtype=float), np.array((x1, y + high, z1), dtype=float)
        self.plan.hidden(low, up, WOOD)
        rng = own_numbers(x0, z0, 21)
        if high > 1.6:
            # Tall piles: large crates below, smaller goods on top
            cut = y + high * 0.55
            mesh.box((x0 + 0.09, y, z0 + 0.09), (x1 - 0.09, y + high - 0.09, z1 - 0.09), WOOD, (60, 48, 38), 0, None, ("-y",))
            parts.box_of_boards(low, np.array((x1, cut, z1)), (232, 206, 172), rng)
            parts.box_of_boards(np.array((x0 + 0.05, cut, z0 + 0.04)), np.array((x1 - 0.04, y + high, z1 - 0.06)), (214, 190, 160), rng)
        else:
            parts.goods(low, up, rng)

    def stall(self, x0, z0, x1, z1, y, number):
        """Market stall of the map Wadi, on any height. The fruit on it comes from details.py."""
        pieces, boxes = len(mesh.pieces), len(self.plan.boxes)
        wadi.stall(x0, z0, x1, z1, WARES[number % 3], STRIPES[number % 3], 2.5, 4, filled=False)
        for piece in mesh.pieces[pieces:]:
            piece["positions"] = piece["positions"] + (0, y, 0)
        for low, high, _ in self.plan.boxes[boxes:]:
            low[1] += y
            high[1] += y

    # ---------- Church ----------

    def church(self, x0, z0, x1, z1, base):
        """Front of a church in light stone with dark bands: a high nave between two aisles, three doors and a round window."""
        plan, middle = self.plan, (z0 + z1) / 2
        nave, side, high = 3.5, base + 6.6, base + 10.2
        pale = PALE
        plan.solid((x0, base - 0.05, z0), (x1, side, z1), STUCCO, pale, 0.02, 1.0, skip=("-y",))
        plan.solid((x0, side, middle - nave), (x1, high, middle + nave), STUCCO, pale, 0, 1.0, skip=("-y",))
        front = lay_face((x0, base, z0), (x1, side, z1), "+x")
        upper = lay_face((x0, side, middle - nave), (x1, high, middle + nave), "+x")
        # The nave goes on to the west, behind the border.
        mesh.box((x0 - 16, base, z0 + 0.3), (x0, side - 0.2, z1 - 0.3), STUCCO, pale, 0, 3, ("-y",))
        mesh.box((x0 - 16, side - 0.2, middle - nave + 0.2), (x0, high - 0.1, middle + nave - 0.2), STUCCO, pale, 0, 3, ("-y",))
        ridge = high + nave * 0.42
        mesh.extrude([(middle - nave - 0.1, high), (middle + nave + 0.1, high), (middle, ridge + 0.25)], x1 - 0.7, x1, 0, STUCCO, pale)
        for s in (-1, 1):
            # Aisles: a slope that leans against the nave
            wall = z1 if s > 0 else z0
            mesh.extrude([(wall, side), (middle + s * nave, side), (middle + s * nave, side + 1.5), (wall, side + 0.25)], x1 - 0.7, x1, 0, STUCCO, pale)
            for (z_a, y_a), (z_b, y_b), back in (((wall + s * 0.25, side + 0.1), (middle + s * nave, side + 1.42), x0 - 16), ((middle + s * (nave + 0.35), high - 0.1), (middle, ridge + 0.06), x0 - 16)):
                points = np.array([(back, y_a, z_a), (x1 - 0.6, y_a, z_a), (x1 - 0.6, y_b, z_b), (back, y_b, z_b)])
                normal = kit.unit(np.array((0, abs(z_a - z_b), s * (y_b - y_a))))
                mesh.add(ROOF, points, [normal] * 4, [[0, 1, 2], [0, 2, 3]], (250, 240, 230))
            # Cornices along the slopes
            for p, q in (((x1 - 0.02, side + 0.28, wall + s * 0.06), (x1 - 0.02, side + 1.55, middle + s * nave)), ((x1 - 0.02, high + 0.05, middle + s * (nave + 0.2)), (x1 - 0.02, ridge + 0.32, middle))):
                mesh.beam(p, q, 0.42, 0.2, STUCCO, STONE)
        # Dark bands of serpentine, thin as inlays
        for k in range(8):
            y = base + 0.95 + k * 0.72
            front.flat(z0 + 0.02, y, z1 - 0.02, y + 0.16, 0.004, STUCCO, shade(SERPENTINE, random.uniform(0.92, 1.06)), 1.2)
        for k in range(4):
            y = side + 0.7 + k * 0.78
            upper.flat(middle - nave + 0.02, y, middle + nave - 0.02, y + 0.16, 0.004, STUCCO, shade(SERPENTINE, random.uniform(0.92, 1.06)), 1.2)
        for z in (z0 + 0.35, middle - nave, middle + nave, z1 - 0.35):
            front.box(z - 0.3, base, z + 0.3, side - 0.2, -0.02, 0.12, STUCCO, shade(PALE, 0.98), 0.02, 1.2)
            front.box(z - 0.38, side - 0.5, z + 0.38, side - 0.2, -0.02, 0.2, STUCCO, STONE, 0.02)
            front.box(z - 0.36, base, z + 0.36, base + 0.35, -0.02, 0.14, STUCCO, STONE, 0.02)
        for z in (middle - nave + 0.3, middle + nave - 0.3):
            upper.box(z - 0.28, side, z + 0.28, high, -0.02, 0.12, STUCCO, shade(PALE, 0.98), 0.02, 1.2)
        front.box(z0 - 0.05, side - 0.2, z1 + 0.05, side + 0.12, -0.02, 0.26, STUCCO, STONE, 0.03, 1.4)
        upper.box(middle - nave - 0.1, high - 0.12, middle + nave + 0.1, high + 0.12, -0.02, 0.24, STUCCO, STONE, 0.03, 1.4)
        self.church_door(front, middle, base, 1.9, 3.3)
        for z in (middle - 5.0, middle + 5.0):
            self.church_door(front, z, base, 1.15, 2.5)
            front.box(z - 0.32, base + 3.9, z + 0.32, base + 5.2, -0.02, 0.03, STUCCO, STONE, 0)
            front.flat(z - 0.2, base + 4.0, z + 0.2, base + 5.1, 0.034, "window", (74, 84, 96))
        # Row of blind arches above the large door
        for i in range(6):
            z = middle - 2.5 + i * 1.0
            for s in (-1, 1):
                mesh.lathe(front.point(z + s * 0.44, base + 4.75, 0.08), (0, 1, 0), [(0, 0.075), (0.08, 0.055), (0.86, 0.05), (0.95, 0.08)], STUCCO, STONE, 10, exact=True)
            arch_ring(front, z, base + 5.7, 0.36, 0.13, -0.02, 0.1, STUCCO, STONE, 7)
        # Round window with twelve spokes
        center = upper.point(middle, side + 1.95, 0)
        mesh.lathe(center, (1, 0, 0), [(0, 1.5), (0.1, 1.5), (0.16, 1.38), (0.16, 1.24), (0.05, 1.16)], STUCCO, STONE, 48, False)
        mesh.lathe(center + (0.012, 0, 0), (1, 0, 0), [(0, 1.2), (0.01, 1.2)], "window", (84, 92, 128), 48)
        for i in range(12):
            t = i * math.pi / 6
            way = np.array((0, math.sin(t), math.cos(t)))
            mesh.rod(center + (0.05, 0, 0) + way * 0.26, center + (0.05, 0, 0) + way * 1.0, 0.035, STUCCO, STONE, 8, False)
            ring = [center + (0.05, 0, 0) + way * 0.98 + (np.array((0, math.sin(a), math.cos(a)))) * 0.24 for a in np.linspace(0, 2 * math.pi, 9)]
            mesh.tube(ring, 0.024, STUCCO, STONE, 5)
        mesh.lathe(center, (1, 0, 0), [(0, 0.3), (0.09, 0.3), (0.09, 0.18), (0.03, 0.15)], STUCCO, STONE, 28, False)
        front.dirt(z0, z1, base, 0.6, 0.6)
        mesh.rod((x1 - 0.35, ridge + 0.2, middle), (x1 - 0.35, ridge + 1.5, middle), 0.035, METAL, IRON, 8)
        mesh.rod((x1 - 0.35, ridge + 1.1, middle - 0.32), (x1 - 0.35, ridge + 1.1, middle + 0.32), 0.03, METAL, IRON, 8)

    def church_door(self, face, a, base, width, height):
        """Two wings of coffered wood below a round arch with a mosaic."""
        half = width / 2
        for s in (-1, 1):
            for i in range(3):
                face.box(a + s * (half + 0.13 + i * 0.13) - 0.065, base, a + s * (half + 0.13 + i * 0.13) + 0.065, base + height, -0.02, 0.05 + i * 0.03, STUCCO, shade(STONE, 0.94 + 0.03 * i), 0.012)
            p, q = sorted((a, a + s * half))
            face.box(p + 0.008, base + 0.03, q - 0.008, base + height - 0.12, 0.0, 0.04, WOOD, (150, 106, 72), 0)
            rows = 4
            for k in range(rows):
                y0, y1 = base + 0.12 + k * (height - 0.3) / rows, base + 0.02 + (k + 1) * (height - 0.3) / rows
                face.box(p + 0.12, y0, q - 0.12, y1, 0.035, 0.065, WOOD, (176, 128, 90), 0.012)
        face.box(a - half - 0.5, base + height - 0.12, a + half + 0.5, base + height + 0.08, -0.02, 0.13, STUCCO, STONE, 0.012)
        turns = np.linspace(0, math.pi, 17)
        panel(face, [(a - math.cos(t) * half, base + height + 0.08 + math.sin(t) * half) for t in turns], 0, 0.02, STUCCO, (92, 116, 140))
        for i in range(2):
            arch_ring(face, a, base + height + 0.08, half + i * 0.2, 0.19, -0.02, 0.06 + i * 0.05, STUCCO, (STONE, SERPENTINE)[i], 13)

    def bell_tower(self, x0, z0, x1, z1, base):
        """Square tower of field stone with double openings for the bells."""
        plan = self.plan
        top = base + 13.4
        low, high = plan.solid((x0, base - 0.05, z0), (x1, top, z1), RUBBLE, shade(STONE, 1.0), 0.03, 1.0, skip=("-y",))
        cx, cz = (x0 + x1) / 2, (z0 + z1) / 2
        for face in around(low, high):
            m = (face.start + face.end) / 2
            for s in (face.start + 0.32, face.end - 0.32):
                rows = 34
                for i in range(rows):
                    wide = 0.3 if i % 2 else 0.42
                    p, q = (face.start - 0.02, face.start + wide) if s < m else (face.end - wide, face.end + 0.02)
                    face.box(p, base + i * (top - base) / rows + 0.006, q, base + (i + 1) * (top - base) / rows - 0.006, -0.05, 0.035, STUCCO, shade(STONE, random.uniform(0.86, 1.02)), 0)
            for h in (4.4, 8.8, 13.1):
                face.box(face.start - 0.1, base + h, face.end + 0.1, base + h + 0.25, -0.05, 0.14, STUCCO, STONE, 0.02)
            for h in (5.8, 10.2):
                face.box(m - 0.3, base + h, m + 0.3, base + h + 1.6, -0.05, 0.03, STUCCO, STONE, 0)
                face.box(m - 0.17, base + h + 0.12, m + 0.17, base + h + 1.48, 0.0, 0.036, "cloth", (30, 28, 28), 0)
        # Belfry: four corners, a slim column in every opening, arches above
        for sx in (-1, 1):
            for sz in (-1, 1):
                x, z = cx + sx * ((x1 - x0) / 2 - 0.55), cz + sz * ((z1 - z0) / 2 - 0.55)
                mesh.box((x - 0.55, top, z - 0.55), (x + 0.55, top + 3.4, z + 0.55), RUBBLE, STONE, 0.02)
        for face in around(np.array((x0, top, z0)), np.array((x1, top + 3.4, z1))):
            m, a, b = (face.start + face.end) / 2, face.start + 1.1, face.end - 1.1
            mesh.lathe(face.point(m, top, -0.3), (0, 1, 0), [(0, 0.2), (0.15, 0.14), (1.9, 0.12), (2.1, 0.22)], STUCCO, STONE, 14)
            quarter = (b - a) / 4
            for p in (a + quarter, b - quarter):
                turns = np.linspace(0, math.pi, 9)
                for t0, t1 in zip(turns, turns[1:]):
                    panel(face, [(p - math.cos(t0) * quarter, top + 2.1 + math.sin(t0) * quarter), (p - math.cos(t1) * quarter, top + 2.1 + math.sin(t1) * quarter), (p - math.cos(t1) * quarter, top + 3.4), (p - math.cos(t0) * quarter, top + 3.4)], -0.5, -0.02, RUBBLE, STONE)
            face.box(face.start - 0.16, top + 3.4, face.end + 0.16, top + 3.75, -0.6, 0.2, STUCCO, STONE, 0.03)
        mesh.box((x0, top + 3.42, z0), (x1, top + 3.7, z1), STUCCO, STONE, 0)
        tip = np.array((cx, top + 6.4, cz))
        ring = [np.array((x, top + 3.75, z)) for x, z in ((x0 - 0.25, z0 - 0.25), (x1 + 0.25, z0 - 0.25), (x1 + 0.25, z1 + 0.25), (x0 - 0.25, z1 + 0.25))]
        for p, q in zip(ring, ring[1:] + ring[:1]):
            normal = kit.unit(np.cross(q - p, tip - p))
            normal = normal if normal[1] > 0 else -normal
            mesh.add(ROOF, [p, q, tip], [normal] * 3, [[0, 1, 2]], (250, 238, 226))
        mesh.rod(tip - (0, 0.1, 0), tip + (0, 1.3, 0), 0.04, METAL, IRON, 8)
        mesh.rod(tip + (-0.3, 0.9, 0), tip + (0.3, 0.9, 0), 0.032, METAL, IRON, 8)
        bell = stones.moulded([(0, 0.06), (0.1, 0.24), (0.35, 0.34), (0.75, 0.42), (0.95, 0.56), (1.02, 0.58)], 3)
        mesh.rod((x0 + 0.5, top + 2.5, cz), (x1 - 0.5, top + 2.5, cz), 0.09, WOOD, BEAM, 8)
        mesh.lathe((cx, top + 2.42, cz), (0, -1, 0), bell, METAL, (150, 122, 74), 28, False)
        clock = lay_face((x0, base, z0), (x1, top, z1), "+x")
        place = clock.point(cz, base + 7.6, 0)
        mesh.lathe(place, (1, 0, 0), [(0, 0.86), (0.07, 0.86), (0.09, 0.78), (0.05, 0.76)], STUCCO, STONE, 40, False)
        mesh.lathe(place, (1, 0, 0), [(0.04, 0.77), (0.05, 0.77)], STUCCO, (248, 242, 226), 40)
        for i in range(12):
            t = i * math.pi / 6
            way = np.array((0, math.cos(t), math.sin(t)))
            mesh.beam(place + (0.055, 0, 0) + way * 0.6, place + (0.055, 0, 0) + way * 0.71, 0.03, 0.03, METAL, IRON)
        for turn, length in ((0.5, 0.58), (2.5, 0.4)):
            mesh.beam(place + (0.07, 0, 0), place + (0.07, math.cos(turn) * length, math.sin(turn) * length), 0.05, 0.02, METAL, IRON)


def column(plan, x, z, y0, y1, radius):
    """Turned column of stone. Its box is a little slimmer than the round body."""
    plan.hidden((x - radius * 0.97, y0, z - radius * 0.97), (x + radius * 0.97, y1, z + radius * 0.97), "round")
    r, high = radius, y1 - y0
    base = stones.moulded([(0.1, r * 1.32), (0.15, r * 1.36), (0.2, r * 1.26), (0.24, r * 1.14), (0.29, r * 1.2), (0.33, r * 1.02)], 1)
    shaft = [(0.33 + (high - 0.75) * t, r * (1 - 0.14 * t ** 1.6)) for t in np.linspace(0, 1, 5)]
    head = stones.moulded([(high - 0.42, r * 0.86), (high - 0.38, r * 0.98), (high - 0.35, r * 0.88), (high - 0.24, r * 0.98), (high - 0.13, r * 1.28)], 1)
    mesh.lathe((x, y0, z), (0, 1, 0), base + shaft[1:] + head, STUCCO, STONE, 20, False, exact=True)
    for low, up, size in ((y0, y0 + 0.1, 1.34), (y1 - 0.13, y1, 1.36)):
        mesh.box((x - r * size, low, z - r * size), (x + r * size, up, z + r * size), STUCCO, shade(STONE, 0.97), 0)


def barrels(plan, x0, z0, x1, z1, y, high=2.45):
    """Two layers of large wine barrels on beams along a wall."""
    along = 0 if x1 - x0 > z1 - z0 else 2
    a0, a1, b0, b1 = (x0, x1, z0, z1) if along == 0 else (z0, z1, x0, x1)
    count = max(2, round((a1 - a0) / 1.22))
    radius = min((a1 - a0) / count / 2, (high - 0.2) / 3.75)

    def at(a, h, b):
        return np.array((a, h, b) if along == 0 else (b, h, a), dtype=float)

    # The upper layer lies in the hollows of the lower one, so it is shorter.
    plan.hidden(at(a0, y, b0), at(a1, y + 0.14 + radius * 1.6, b1), "round")
    plan.hidden(at(a0 + radius * 0.8, y + 0.14 + radius * 1.6, b0), at(a1 - radius * 0.8, y + 0.14 + radius * 3.7, b1), "round")
    way = at(0, 0, 1)
    for b in (b0 + 0.22, b1 - 0.36):
        mesh.box(at(a0, y, b), at(a1, y + 0.16, b + 0.14), WOOD, shade(BEAM, 0.7), 0.01)
    # A dark core, so that nobody looks through between the barrels
    mesh.box(at(a0 + radius, y, b0 + 0.2), at(a1 - radius, y + radius * 2.9, b1 - 0.3), WOOD, (52, 40, 32), 0, None, ("-y",))
    for row in range(2):
        for i in range(count - row):
            a = a0 + (a1 - a0) * (i + 0.5 + row * 0.5) / count
            center = at(a, y + 0.14 + radius + row * radius * 1.76, b0)
            long = b1 - b0
            tint = shade((198, 150, 106), random.uniform(0.78, 1.05))
            profile = [(long * t, radius * (0.83 + 0.17 * math.sin(math.pi * t) ** 0.8)) for t in np.linspace(0, 1, 7)]
            mesh.lathe(center, way, profile, WOOD, tint, 20, False, exact=True)
            for t in (0.03, 0.24, 0.76, 0.97):
                r = radius * (0.83 + 0.17 * math.sin(math.pi * t) ** 0.8) + 0.006
                mesh.lathe(center + way * (long * t - 0.025), way, [(0, r), (0.05, r)], METAL, (92, 84, 78), 20, False, exact=True)
            for end, sign in ((0.03, -1), (long - 0.03, 1)):
                mesh.lathe(center + way * end, way * sign, [(0, radius * 0.82), (0.004, radius * 0.82)], WOOD, shade(tint, 0.9), 24, exact=True)
                mesh.lathe(center + way * end + (0, -radius * 0.45, 0), way * sign, [(0, 0.05), (0.03, 0.045)], WOOD, (120, 84, 58), 10, exact=True)
                mesh.beam(center + way * (end + sign * 0.012) - at(radius * 0.72, 0, 0), center + way * (end + sign * 0.012) + at(radius * 0.72, 0, 0), 0.03, 0.12, WOOD, shade(tint, 0.78))


def trough(plan, x0, z0, x1, z1, y):
    """Trough of stone with herbs and red flowers, high enough to hide behind."""
    stone = 0.78
    low, high = plan.hidden((x0, y, z0), (x1, y + stone, z1), RUBBLE)
    mesh.box((x0 + 0.03, y, z0 + 0.03), (x1 - 0.03, y + stone - 0.1, z1 - 0.03), RUBBLE, shade(STONE, 0.98), 0.02, 0.6, ("-y",))
    for a, b, c, d in ((x0, z0, x1, z0 + 0.2), (x0, z1 - 0.2, x1, z1), (x0, z0 + 0.2, x0 + 0.2, z1 - 0.2), (x1 - 0.2, z0 + 0.2, x1, z1 - 0.2)):
        mesh.box((a, y + stone - 0.12, b), (c, y + stone, d), CONCRETE, STONE, 0.015)
    inner = (x0 + 0.12, z0 + 0.12, x1 - 0.12, z1 - 0.12)
    first = len(mesh.pieces)
    hedge(plan, *inner, 0.46, y + stone - 0.06, (112, 142, 84), 0.4)
    thin(first, 0.4)
    count = round((x1 - x0) * (z1 - z0) * 26)
    places = np.stack([random.uniform(inner[0], inner[2], count), np.full(count, y + stone + 0.41), random.uniform(inner[1], inner[3], count)], 1)
    tints = ((214, 58, 52), (226, 96, 120))[int(own_numbers(x0, z0, 3).integers(0, 2))]
    leaf_cards(places, np.tile((0, 1.5, 0), (count, 1)), 0.17, tints, random.uniform(0.85, 1.15, count), 0.8)
    spots = mesh.pieces[-1]["positions"]
    np.clip(spots, low - 0.05, (high[0] + 0.05, y + stone + 0.52, high[2] + 0.05), out=spots)
    for face in around(low, high):
        face.dirt(face.start, face.end, y, 0.35, 0.6)


def clear_view(plan, x, z):
    """Direction with the longest view from a starting point, among those that lead towards the middle of the map."""
    y = float(plan.height(np.array(x), np.array(z))) + 1.6
    boxes = [(low, high) for low, high, kind in plan.boxes if kind != "border" and low[1] < y < high[1]]
    lows, highs = np.array([b[0] for b in boxes])[:, [0, 2]], np.array([b[1] for b in boxes])[:, [0, 2]]
    best, chosen = 0.0, 0
    for yaw in range(0, 360, 15):
        way = np.array((-math.sin(math.radians(yaw)), -math.cos(math.radians(yaw))))
        if way @ (-x, -z) < 0.1 * math.hypot(x, z):
            continue
        points = np.array((x, z)) + way * np.arange(0.3, 40, 0.2)[:, None]
        hit = ((points[:, None] > lows) & (points[:, None] < highs)).all(2).any(1)
        far = float(np.argmax(hit)) if hit.any() else 200.0
        if far > best:
            best, chosen = far, yaw
    return chosen
