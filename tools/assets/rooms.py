"""Rooms inside of buildings that were solid before: collision boxes, openings cut into finished walls, and what one sees inside.

A building is described once as a Room. boxes() gives its collision for the map file. The outside is built by the script of the
map as if the building was still closed. Then carve() cuts the openings through everything that was put on its walls, and
frames(), lining() and stairs() add what belongs to the inside.
"""
import json
import math
import re

import numpy as np

import map_kit as kit
from map_kit import CONCRETE, METAL, Face, mesh, shade

ROOF = 0.2  # thickness of the roof
DOOR, WINDOW = "door", "window"


class Room:
    """low, high: the whole building. openings: (side, from, to, bottom, top, kind), heights above the ground of the map."""

    def __init__(self, low, high, openings, thick=0.3, material="base:building"):
        self.low, self.high = np.array(low, dtype=float), np.array(high, dtype=float)
        self.openings, self.thick, self.material = openings, thick, material
        self.inside = []  # (low, high, material)
        self.flights = []  # (x0, z0, x1, z1, bottom, top, towards)
        self.skylights = []  # (x0, z0, x1, z1), only seen, the roof stays solid

    @property
    def inner(self):
        """Free space inside: (x0, z0, x1, z1, ceiling)."""
        t = self.thick
        return self.low[0] + t, self.low[2] + t, self.high[0] - t, self.high[2] - t, self.high[1] - ROOF

    def add(self, low, high, material):
        low, high = np.array(low, dtype=float), np.array(high, dtype=float)
        self.inside.append((low, high, material))
        return low, high

    def wall(self, side):
        """Outer face of a wall."""
        return Face(self.low, self.high, side)

    def lining_face(self, side):
        """The same wall seen from inside. Distances count into the room."""
        x0, z0, x1, z1, top = self.inner
        turned = ("-" if side[0] == "+" else "+") + side[1]
        low, high = np.array((x0, self.low[1], z0)), np.array((x1, top, z1))
        axis = {"x": 0, "z": 2}[side[1]]
        low[axis] = high[axis] = high[axis] if side[0] == "+" else low[axis]
        return Face(low, high, turned)

    def steps(self, flight):
        """(what a player feels, what one sees) of every step. Each of them reaches to the end, so nothing below is hollow."""
        x0, z0, x1, z1, bottom, top, towards = flight
        count = math.ceil((top - bottom) / 0.2 - 0.001)
        axis, sign = {"x": 0, "z": 2}[towards[1]], 1 if towards[0] == "+" else -1
        a0, a1 = (x0, x1) if axis == 0 else (z0, z1)
        run = (a1 - a0) / count
        for i in range(count):
            y = bottom + (top - bottom) * (i + 1) / count
            whole = (a0 + run * i, a1) if sign > 0 else (a0, a1 - run * i)
            seen = (a0 + run * i, a0 + run * (i + 1)) if sign > 0 else (a1 - run * (i + 1), a1 - run * i)
            yield [(np.array((p, bottom, z0) if axis == 0 else (x0, bottom, p)), np.array((q, y, z1) if axis == 0 else (x1, y, q))) for p, q in (whole, seen)]

    def boxes(self):
        """Collision: walls with openings, roof, everything inside."""
        (x0, y0, z0), (x1, y1, z1), t, top = self.low, self.high, self.thick, self.high[1] - ROOF
        walls = {"-z": ((x0, y0, z0), (x1, top, z0 + t)), "+z": ((x0, y0, z1 - t), (x1, top, z1)), "-x": ((x0, y0, z0 + t), (x0 + t, top, z1 - t)), "+x": ((x1 - t, y0, z0 + t), (x1, top, z1 - t))}
        result = []
        for side, (low, high) in walls.items():
            along = 0 if side[1] == "z" else 2
            cuts = sorted({low[along], high[along], *(v for o in self.openings if o[0] == side for v in o[1:3])})
            columns = []
            for a, b in zip(cuts, cuts[1:]):
                free = sorted((o[3], o[4]) for o in self.openings if o[0] == side and o[1] < (a + b) / 2 < o[2])
                pieces, place = [], y0
                for bottom, up in free:
                    pieces.append((place, bottom))
                    place = up
                pieces.append((place, top))
                columns.append((a, b, [p for p in pieces if p[1] - p[0] > 0.01]))
            for a, b, pieces in columns:
                for bottom, up in pieces:
                    p, q = np.array((low[0], bottom, low[2]), dtype=float), np.array((high[0], up, high[2]), dtype=float)
                    p[along], q[along] = a, b
                    result.append((p, q, self.material))
        result.append((np.array((x0, top, z0)), np.array((x1, y1, z1)), self.material))
        result += self.inside
        for flight in self.flights:
            result += [(whole[0], whole[1], "base:concrete") for whole, _ in self.steps(flight)]
        return result

    def holds(self, low, high):
        return bool((np.asarray(low) > self.low - 0.02).all() and (np.asarray(high) < self.high + 0.02).all())


def write_boxes(path, rooms):
    """Puts the rooms into the map file, in place of the closed building or of an older state of the room."""
    with open(path, encoding="utf-8") as file:
        text = file.read()

    def vector(values):
        return "[" + ", ".join(f"{round(float(v), 3):g}" for v in values) + "]"

    start, end = re.search(r'^  "boxes": \[\n', text, re.MULTILINE).end(), None
    end = text.index("\n  ]", start)
    lines = [line.rstrip(",") for line in text[start:end].split("\n")]
    for room in rooms:
        rows = [f'    {{"center": {vector((low + high) / 2)}, "size": {vector(high - low)}, "material": "{kind}", "visible": false}}' for low, high, kind in room.boxes()]
        places = []
        for i, line in enumerate(lines):
            box = json.loads(line)
            center, half = np.array(box["center"], dtype=float), np.array(box["size"], dtype=float) / 2
            if room.holds(center - half, center + half):
                places.append(i)
        lines = [line for i, line in enumerate(lines) if i not in places]
        lines[places[0]:places[0]] = rows
    text = text[:start] + ",\n".join(lines) + text[end:]
    json.loads(text)
    with open(path, "w", encoding="utf-8", newline="\n") as file:
        file.write(text)


# ---------- Openings in finished walls ----------

def carve(low, high, first=0, last=None, keep=()):
    """Takes everything out of a box that lies in it. Triangles that reach into it are cut at its sides."""
    low, high = np.array(low, dtype=float), np.array(high, dtype=float)
    chosen = mesh.pieces[first:last]
    fresh = []
    for piece in chosen:
        corners = piece["positions"][piece["faces"]]
        near = ((corners.min(1) < high - 1e-6) & (corners.max(1) > low + 1e-6)).all(1)
        if piece["group"] != "map" or piece["material"] in keep or not near.any():
            fresh.append(piece)
            continue
        keys = [k for k in ("positions", "normals", "tint", "uv", "alpha") if piece[k] is not None]
        widths = [1 if piece[k].ndim == 1 else piece[k].shape[1] for k in keys]
        rows = np.concatenate([piece[k].reshape(len(piece[k]), -1) for k in keys], 1)
        faces, extra, count = [*piece["faces"][~near]], [], len(rows)
        for face in piece["faces"][near]:
            polygon = [rows[i] for i in face]
            for axis in range(3):
                for limit, sign in ((low[axis], -1), (high[axis], 1)):
                    outside, inside = [], []
                    for p, q in zip(polygon, polygon[1:] + polygon[:1]):
                        a, b = (p[axis] - limit) * sign, (q[axis] - limit) * sign
                        (outside if a > 0 else inside).append(p)
                        if a * b < 0 and min(abs(a), abs(b)) > 1e-9:
                            middle = p + (q - p) * (a / (a - b))
                            outside.append(middle)
                            inside.append(middle)
                    if len(outside) >= 3:
                        start = count + len(extra)
                        extra += outside
                        faces += [np.array((start, start + k, start + k + 1)) for k in range(1, len(outside) - 1)]
                    polygon = inside
                    if len(polygon) < 3:
                        break
                if len(polygon) < 3:
                    break
        if not faces:
            continue
        rows = np.concatenate([rows, np.array(extra)]) if extra else rows
        used, index = np.unique(np.array(faces), return_inverse=True)
        rows, place = rows[used], 0
        for key, width in zip(keys, widths):
            piece[key] = rows[:, place] if piece[key].ndim == 1 else rows[:, place:place + width]
            place += width
        piece["faces"] = index.reshape(-1, 3)
        fresh.append(piece)
    mesh.pieces[first:last] = fresh


def cut_openings(room, first=0, last=None, out=0.2):
    """Cuts all doors, windows and skylights of a room. Of the closed building nothing may be left inside either."""
    if first == 0:
        x0, z0, x1, z1, top = room.inner
        carve((x0, room.low[1] + 0.012, z0), (x1, top, z1), first, last)
    for side, a, b, bottom, top, _ in room.openings:
        face = room.wall(side)
        p, q = face.point(a, max(bottom, room.low[1] + 0.012), out), face.point(b, top, -room.thick - out)
        carve(np.minimum(p, q), np.maximum(p, q), first, last)
    for x0, z0, x1, z1 in room.skylights:
        carve((x0, room.high[1] - ROOF - 0.05, z0), (x1, room.high[1] + 1.6, z1), first, last)


# ---------- What one sees ----------

def frames(room, tint=(70, 74, 78), sill=CONCRETE, sill_tint=(225, 222, 215), material=METAL, glass=True):
    """Frames through the whole wall. Windows get a pane, which the game can break."""
    for side, a, b, bottom, top, kind in room.openings:
        face, back = room.wall(side), -room.thick - 0.03
        wide = 0.07
        for p, q, r, s in ((a - wide, bottom, a, top + wide), (b, bottom, b + wide, top + wide), (a, top, b, top + wide)):
            mesh.box(face.point(p, q, back), face.point(r, s, 0.05), material, tint, 0.006, 1.2)
        if kind == WINDOW:
            mesh.box(face.point(a - wide - 0.04, bottom - 0.07, back - 0.05), face.point(b + wide + 0.04, bottom, 0.07), sill, sill_tint, 0.01)
            if glass:
                face.flat(a, bottom, b, top, -room.thick / 2, "pane")
        else:
            # Worn threshold
            mesh.box(face.point(a, room.low[1] if bottom < room.low[1] + 0.05 else bottom - 0.05, back), face.point(b, bottom + 0.012, 0.03), METAL, kit.STEEL, 0.004)


def open_leaf(room, side, along, bottom, width, height, tint, hinge=1, material=METAL):
    """Door that stands open, flat against the wall inside. along: edge of the opening, hinge: to which side of it."""
    face = room.lining_face(side)
    a, b = sorted((along + hinge * 0.09, along + hinge * (0.09 + width)))
    mesh.box(face.point(a, bottom + 0.02, 0.03), face.point(b, bottom + height, 0.085), material, tint, 0.006, 1.0)
    for y0, y1 in ((0.12, 0.42), (0.55, 0.95), (1.3, height - 0.15)):
        face.box(a + 0.1, bottom + y0, b - 0.1, bottom + y1, 0.08, 0.093, material, shade(tint, 0.86), 0.004)
    handle = b - 0.12 if hinge > 0 else a + 0.12
    face.box(handle - 0.06, bottom + 1.06, handle + 0.06, bottom + 1.09, 0.085, 0.125, METAL, kit.GALVANIZED, 0.004)


def lining(room, material, tint, band=None, band_material=None, high=1.25, ceiling=CONCRETE, ceiling_tint=(200, 196, 188), step=0.95):
    """Walls and ceiling from inside, with a painted band below."""
    first = len(mesh.pieces)
    x0, z0, x1, z1, top = room.inner
    for side in ("-x", "+x", "-z", "+z"):
        face = room.lining_face(side)
        start = room.low[1]
        if band:
            face.flat(face.start, start, face.end, start + high, 0, band_material or material, band, step)
            face.box(face.start, start + high - 0.03, face.end, start + high + 0.03, -0.01, 0.012, band_material or material, shade(band, 0.8), 0, 2.5)
            start += high
        face.flat(face.start, start, face.end, top, 0, material, tint, step)
    mesh.sheet((x0, top, z0), (1, 0, 0), (0, 0, 1), x1 - x0, z1 - z0, ceiling, ceiling_tint, 1.3)
    return first


def used_walls(room, rng, holes=3):
    """Damp, dirt, cracks and old shots on the walls inside."""
    for side in ("-x", "+x", "-z", "+z"):
        face = room.lining_face(side)
        length, top = face.end - face.start, room.high[1] - ROOF
        face.dirt(face.start, face.end, room.low[1], 0.6, 0.8, 0.005)
        for _ in range(round(length / 2.4)):
            face.decal(str(rng.choice(["leak_1", "leak_2"])), rng.uniform(face.start + 0.6, face.end - 0.6), top - 0.9, rng.uniform(0.6, 1.3), 1.7, alpha=rng.uniform(0.35, 0.75), out=0.005)
        for _ in range(max(1, round(length / 6))):
            face.decal("crack", rng.uniform(face.start + 1, face.end - 1), room.low[1] + rng.uniform(1.4, 2.6), 1.7, 1.7, alpha=0.8, out=0.006)


def stairs(room, material=CONCRETE, tint=(214, 210, 202), nose=kit.YELLOW):
    for flight in room.flights:
        axis, sign = {"x": 0, "z": 2}[flight[6][1]], 1 if flight[6][0] == "+" else -1
        for _, (low, high) in room.steps(flight):
            mesh.box(low, high, material, shade(tint, kit.random.uniform(0.94, 1.0)), 0.012, 0.95, ("-y",))
            p, q = low.copy(), high.copy()
            edge = low[axis] if sign > 0 else high[axis]
            p[axis], q[axis] = min(edge, edge + sign * 0.05) - 0.003, max(edge, edge + sign * 0.05) + 0.003
            p[1] = high[1] - 0.035
            q[1] = high[1] + 0.004
            other = 2 - axis
            p[other] += 0.02
            q[other] -= 0.02
            mesh.box(p, q, METAL, nose, 0)


def strip_light(x, y, z, length, along="x", hang=0.0):
    """Lamp with two tubes below a ceiling."""
    half = np.array((length / 2, 0, 0.09)) if along == "x" else np.array((0.09, 0, length / 2))
    place = np.array((x, y - hang, z), dtype=float)
    mesh.box(place - half - (0, 0.07, 0), place + half, METAL, (206, 206, 200), 0.01)
    mesh.box(place - half * 0.92 - (0, 0.085, 0), place + half * 0.92 - (0, 0.068, 0), "lamp", (255, 255, 255), 0)
    if hang:
        for s in (-0.8, 0.8):
            end = place + half * (s, 0, s)
            end[2 if along == "x" else 0] = place[2 if along == "x" else 0]
            mesh.rod(end, end + (0, hang, 0), 0.008, METAL, kit.DARK, 4, False)
