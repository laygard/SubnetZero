"""Hangs radiators, pipes, cables, boxes and signs on the bare walls of the maps, inside and outside.

Usage: python fittings.py [map ...]
Comes last, after details.py, furnish.py and settle.py. Everything it has hung up before is taken down first, the rest stays. The same
map always gets the same places. The parts come from assets/rooms/fittings.glb and wall_things.glb, see wall_models.py and photo_wall.py.

They are only seen and stop nobody, so they are flat or hang high. The model of the map decides where there is room: the wall has to be
even behind the whole part, so nothing covers a window, a door or a painted letter. Nothing hangs on walls that can be blown up, on
things that can be moved, or where nobody can look.
"""
import json
import math
import os
import random
import re
import struct
import sys

import numpy as np

from check_backs import eyes
from room_furniture import ROOMS

BASE = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..", "mods", "base")
MODEL = "assets/rooms/fittings.glb"
THINGS = "assets/rooms/wall_things.glb"
MOST_DETAILS = 600
WALLS = ("base:stucco", "base:brick", "base:concrete", "base:plaster", "base:cladding", "base:tiles", "base:wall", "base:building", "base:sandstone")
# What the threads for movable things and for vehicles take away from its place
LOOSE = ("base:crate", "base:cover", "base:container", "base:glass")
HEIGHTS = (2.4, 2.8, 3.4, 4.4, 5.4)

# What a kind of place gets: (part, how many, height above the ground or None for the ground, what it is near to)
# "{}" stands for the height of the room. Near: "door" beside an opening, "window" below one, "end" at the end of a wall.
HOME = [("switch_{}", 1, None, "door"), ("socket", 2, 0.28, ""), ("radiator_small", 1, None, "window"), ("heating_{}", 1, None, "end"), ("vent_old", 1, 2.1, "")]
WORK = [("switch_{}", 1, None, "door"), ("socket", 2, 0.28, ""), ("radiator_large", 1, None, "window"), ("radiator_flat", 1, None, "window"), ("pipes_{}", 1, None, "end"),
        ("fuses_{}", 1, None, ""), ("breakers", 1, 1.2, ""), ("aid_box", 1, 1.45, ""), ("board", 1, 1.15, ""), ("darts", 1, 1.5, ""), ("sign_smoking", 1, 1.7, "door"), ("vent", 1, 2.15, ""), ("pipe_run_5", 1, 2.35, ""), ("pipe_run_3", 1, 2.35, "")]
HALL = [("pipes_{}", 2, None, "end"), ("fuses_{}", 2, None, ""), ("breakers", 2, 1.15, ""), ("aid_box", 1, 1.45, ""), ("tools", 1, 1.05, ""), ("board", 1, 1.15, ""), ("sign_helmet", 1, 1.65, "door"), ("sign_smoking", 1, 1.65, ""), ("sign_voltage", 1, 1.7, ""),
        ("camera", 1, 3.0, "end"), ("bell", 1, 2.4, ""), ("pipe_run_8", 2, 3.0, ""), ("pipe_run_5", 2, 2.8, ""), ("pipe_run_3", 1, 2.9, ""), ("vent", 2, 2.6, ""), ("radiator_large", 2, None, "window"), ("socket", 2, 0.9, "")]
KITCHEN = [*HOME, ("sconce", 3, 1.75, ""), ("mirror", 1, 1.15, ""), ("strings", 2, 1.35, ""), ("plates", 1, 1.6, "")]
DESERT = [("switch_{}", 1, None, "door"), ("socket", 1, 0.3, ""), ("strings", 1, 1.3, ""), ("plates", 1, 1.6, ""), ("cables_1", 1, 2.2, ""), ("vent_old", 1, 2.1, "")]
CELLAR = [("switch_{}", 1, None, "door"), ("pipe_run_2", 1, 1.95, ""), ("vent_old", 1, 1.8, ""), ("cables_1", 1, 1.9, "")]
CHURCH = [("switch_{}", 1, None, "door"), ("socket", 1, 0.28, ""), ("radiator_small", 1, None, "window")]
KINDS = {"tavern": KITCHEN, "bakery": KITCHEN, "church": CHURCH, "parlour": KITCHEN, "wine cellar": CELLAR, "cellar": CELLAR, "teahouse": DESERT, "boat shed": CELLAR,
         "turbine hall": HALL, "boiler house": HALL, "packing hall": HALL, "store hall": HALL, "pump house": HALL, "stable": [("vent_old", 1, 1.9, "")]}
INSIDE = {"borgo": HOME, "fischerdorf": HOME, "karawanserei": DESERT, "wadi": DESERT}

# What runs along the walls: (part, height above the ground, 0 and less from the ceiling, None at the ground)
WOODEN, STONY, OFFICE = [("skirting_wood", None), ("cornice", 0)], [("skirting_stone", None), ("cornice", 0)], [("skirting_paint", None), ("duct", -0.3)]
STRIPS = {"borgo": WOODEN, "fischerdorf": WOODEN, "church": STONY, "wine cellar": (), "cellar": (), "boat shed": (), "yard office": OFFICE, "control building": OFFICE, "signal box": OFFICE, "pegelturm": OFFICE,
          "teahouse": [("skirting_stone", None)], "dyer": [("skirting_stone", None)], "turbine hall": [("duct", 3.4)], "boiler house": [("duct", 3.4)], "pump house": [("duct", -0.35)]}
# Outside below a roof, such as arcades and loggias
ROOFED = {"borgo": STONY}

VILLAGE = [("lantern", 9, 2.6, ""), ("aircon", 6, 2.9, ""), ("hose", 3, 0.75, ""), ("downpipe_copper_{}", 16, None, "end"), ("meter", 9, None, ""), ("mailbox", 9, 1.05, "door"), ("cables_1", 8, 2.9, ""), ("cables_2", 10, 3.0, ""), ("cables_3", 4, 3.1, ""), ("vent_old", 14, 0.35, ""),
           ("vent_old", 8, 2.6, ""), ("tap", 4, 0.45, ""), ("dish", 7, 4.6, "")]
SANDY = [("aircon", 6, 2.7, ""), ("shutter", 2, 0.9, ""), ("meter", 8, None, ""), ("cables_1", 12, 2.8, ""), ("cables_2", 14, 3.0, ""), ("cables_3", 5, 3.1, ""), ("vent_old", 12, 2.4, ""), ("mailbox", 4, 1.05, "door"), ("tap", 5, 0.45, ""), ("dish", 8, 4.0, ""),
         ("strings", 5, 1.5, "door")]
FACTORY = [("shutter", 3, 0.95, ""), ("shutter_painted", 2, 0.95, ""), ("aircon", 7, 2.7, ""), ("camera", 6, 3.0, "end"), ("breakers", 2, 1.15, ""), ("hose", 2, 0.75, ""), ("downpipe_{}", 14, None, "end"), ("meter", 8, None, ""), ("vent", 14, 2.7, ""), ("vent", 5, 0.4, ""), ("cables_2", 9, 3.2, ""), ("pipe_run_8", 5, 3.3, ""), ("pipe_run_5", 5, 3.0, ""), ("pipe_run_3", 4, 2.5, ""), ("sign_voltage", 6, 1.7, ""),
           ("sign_helmet", 6, 1.7, "door"), ("sign_smoking", 5, 1.7, "door"), ("sign_fire", 3, 1.8, ""), ("bell", 6, 2.7, "door"), ("tap", 2, 0.45, ""), ("mailbox", 2, 1.05, "door")]
POOL = [("aircon", 2, 2.4, ""), ("hose", 4, 0.75, ""), ("aid_box", 1, 1.45, ""), ("camera", 2, 2.4, "end"), ("downpipe_{}", 6, None, "end"), ("meter", 3, None, ""), ("vent", 10, 2.1, ""), ("cables_1", 6, 2.3, ""), ("pipe_run_2", 6, 2.2, ""), ("sign_aid", 2, 1.7, ""), ("sign_smoking", 3, 1.7, ""), ("bell", 2, 2.2, ""),
        ("tap", 4, 0.45, ""), ("board", 1, 1.15, ""), ("socket", 4, 1.0, "")]
TOWER = [("camera", 8, 2.9, "end"), ("breakers", 5, 1.15, ""), ("pipes_{}", 8, None, "end"), ("fuses_{}", 8, None, ""), ("pipe_run_8", 6, 3.0, ""), ("pipe_run_5", 6, 2.8, ""), ("pipe_run_3", 6, 2.7, ""), ("vent", 10, 2.4, ""), ("sign_voltage", 6, 1.7, ""), ("sign_helmet", 6, 1.7, "door"), ("bell", 5, 2.4, ""), ("cables_2", 8, 3.0, "")]
OUTSIDE = {"borgo": VILLAGE, "fischerdorf": VILLAGE, "karawanserei": SANDY, "wadi": SANDY, "power_plant": FACTORY, "freight_yard": FACTORY, "arena": FACTORY, "freibad": POOL, "pegelturm": TOWER}
# Where the satellites are
SKY = {"borgo": (1, 0), "fischerdorf": (0, 1), "karawanserei": (0, 1), "wadi": (0, 1)}


def read_model(path):
    """All triangles of a map model as (material, corners), also those that are partly transparent."""
    with open(path, "rb") as file:
        data = file.read()
    length = struct.unpack("<I", data[12:16])[0]
    root, body = json.loads(data[20:20 + length]), 28 + length

    def read(number):
        accessor = root["accessors"][number]
        view = root["bufferViews"][accessor["bufferView"]]
        kind = np.dtype({5121: "u1", 5122: "<i2", 5123: "<u2", 5125: "<u4", 5126: "<f4"}[accessor["componentType"]])
        wide = {"SCALAR": 1, "VEC3": 3}[accessor["type"]]
        start, stride = body + view.get("byteOffset", 0) + accessor.get("byteOffset", 0), view.get("byteStride", 0) or wide * kind.itemsize
        return np.ndarray((accessor["count"], wide), kind, data, start, (stride, kind.itemsize)).astype(float if wide == 3 else np.int64)

    names, corners = [], []
    for node in root["nodes"]:
        for part in root["meshes"][node["mesh"]]["primitives"] if "mesh" in node else []:
            points = read(part["attributes"]["POSITION"]) * node.get("scale", (1, 1, 1)) + node.get("translation", (0, 0, 0))
            triangles = points[read(part["indices"]).reshape(-1, 3)]
            corners.append(triangles)
            names += [root["materials"][part["material"]]["name"]] * len(triangles)
    # Dirt is painted on the wall, it does not keep anything from hanging there.
    names, corners = np.array(names), np.concatenate(corners)
    return names[names != "wear"], corners[names != "wear"]


def sizes(path):
    """Bounds of every part of a model."""
    with open(path, "rb") as file:
        data = file.read()
    root = json.loads(data[20:20 + struct.unpack("<I", data[12:16])[0]])
    result = {}
    for node in root["nodes"]:
        if "mesh" in node:
            spots = [root["accessors"][part["attributes"]["POSITION"]] for part in root["meshes"][node["mesh"]]["primitives"]]
            shift = np.array(node.get("translation", (0, 0, 0)))
            result[node["name"]] = np.min([s["min"] for s in spots], 0) + shift, np.max([s["max"] for s in spots], 0) + shift
    return result


def rays(corners, axis, points, sign):
    """First hit of rays that go along an axis. Returns distance and number of the triangle, inf and -1 without one."""
    one, two = [a for a in range(3) if a != axis]
    low, high = points.min(0), points.max(0)
    near = np.flatnonzero((corners[:, :, one].min(1) <= high[one]) & (corners[:, :, one].max(1) >= low[one]) & (corners[:, :, two].min(1) <= high[two]) & (corners[:, :, two].max(1) >= low[two]))
    if not len(near):
        return np.full(len(points), np.inf), np.full(len(points), -1)
    a, b, c = (corners[near, i] for i in range(3))
    whole = (b[:, one] - a[:, one]) * (c[:, two] - a[:, two]) - (c[:, one] - a[:, one]) * (b[:, two] - a[:, two])
    whole = np.where(abs(whole) < 1e-10, np.nan, whole)
    p, q = points[:, None, one], points[:, None, two]
    with np.errstate(invalid="ignore"):
        v = ((p - a[:, one]) * (c[:, two] - a[:, two]) - (c[:, one] - a[:, one]) * (q - a[:, two])) / whole
        w = ((b[:, one] - a[:, one]) * (q - a[:, two]) - (p - a[:, one]) * (b[:, two] - a[:, two])) / whole
        far = (a[:, axis] + v * (b[:, axis] - a[:, axis]) + w * (c[:, axis] - a[:, axis]) - points[:, None, axis]) * sign
        far = np.where((v >= -1e-6) & (w >= -1e-6) & (v + w <= 1 + 1e-6) & (far > 1e-4), far, np.inf)
    first = far.argmin(1)
    distance = far[np.arange(len(points)), first]
    return distance, np.where(np.isfinite(distance), near[first], -1)


class Map:
    def __init__(self, name, data):
        self.name, self.data = name, data
        self.names, self.corners = read_model(os.path.join(BASE, data["model"]))
        self.low, self.high = self.corners.min(1), self.corners.max(1)
        self.boxes = [(np.array(b["center"]) - np.array(b["size"]) / 2, np.array(b["center"]) + np.array(b["size"]) / 2) for b in data["boxes"]]
        self.lows, self.highs = np.array([b[0] for b in self.boxes]), np.array([b[1] for b in self.boxes])
        self.looks = [b["material"] for b in data["boxes"]]
        self.eyes = np.array(sorted({tuple(eye) for eye in np.asarray([e[:3] for e in eyes(data)], float).round(2).tolist()}))
        self.walls = [self.breach(b) for b in data.get("breaches", [])]
        self.taken = list(self.walls)
        # The pieces of wall themselves: a skirting on one is a piece of its own, the game takes it away together with the wall.
        self.pieces = [(np.array(b["center"], float) - np.array(b["size"], float) / 2, np.array(b["center"], float) + np.array(b["size"], float) / 2) for b in data.get("breaches", [])]
        # Crates and other large things that an explosion throws away carry nothing.
        self.things = [(np.array(t["center"], float) - np.array(t["size"], float) / 2 - 0.05, np.array(t["center"], float) + np.array(t["size"], float) / 2 + 0.05) for t in data.get("things", [])]
        self.taken += self.things
        self.rooms = [(room.name, np.array(room.area[0], float), np.array(room.area[1], float)) for room in ROOMS.get(name, [])]
        self.models, self.trims, self.ends = {}, {}, {}
        # Somebody who stands is seen at 0.5 m and at 1.65 m.
        heights = {round(float(y), 2) for y in self.eyes[:, 1]}
        self.grounds = {round(y - 0.5, 2): round(y + 1.15, 2) in heights for y in heights}

    @staticmethod
    def breach(breach):
        """Room in front of and behind a wall that can be blown up, as furnish.py leaves it."""
        size, middle = np.array(breach["size"], float), np.array(breach["center"], float)
        reach = np.full(3, 0.4)
        reach[size.argmin()] = 1.4
        return middle - size / 2 - reach, middle + size / 2 + reach

    def take_things(self, kinds, details):
        """What stands and hangs there already."""
        for thing in self.data["decor"]:
            kind = kinds[thing["type"]]
            wide, high, deep = kind["size"]
            turn = math.radians(thing.get("yaw", 0))
            x = abs(math.cos(turn)) * wide + abs(math.sin(turn)) * deep
            z = abs(math.sin(turn)) * wide + abs(math.cos(turn)) * deep
            at = np.array(thing["position"], float)
            self.taken.append((at - (x / 2, 0, z / 2), at + (x / 2, high, z / 2)))
        for thing in details:
            path = thing["model"]
            if "weed" in path or "/plants/" in path:
                continue
            if path not in self.models:
                self.models[path] = sizes(os.path.join(BASE, path))
            bounds = self.models[path]
            chosen = [bounds[thing["part"]]] if thing.get("part") in bounds else list(bounds.values())
            low, high = np.min([b[0] for b in chosen], 0), np.max([b[1] for b in chosen], 0)
            self.taken.append(placed(low, high, thing["position"], thing.get("yaw", 0), thing.get("scale", 1)))

    def triangles(self, low, high):
        pick = ((self.low <= high) & (self.high >= low)).all(1)
        return self.corners[pick], self.names[pick]

    def free(self, low, high, owner):
        """Whether nothing else is there. The box of the wall itself does not count."""
        shrunk, grown = low + 0.03, high - 0.03
        hit = ((self.lows < grown) & (self.highs > shrunk)).all(1)
        hit[owner] = False
        return not hit.any() and all((a >= high + 0.04).any() or (b <= low - 0.04).any() for a, b in self.taken)

    def cuts(self, wall, y, a, b):
        """Where pieces of wall that can be blown up begin and end between two places along a wall."""
        ends = []
        for low, high in self.pieces:
            if low[1] - 0.05 < y < high[1] + 0.05 and low[wall.axis] - 0.3 < wall.plane < high[wall.axis] + 0.3:
                ends += [c for c in (low[wall.along], high[wall.along]) if a + 0.15 < c < b - 0.15]
        ends = sorted(ends)
        return [c for i, c in enumerate(ends) if i == 0 or c - ends[i - 1] > 0.15]

    def goes_on(self, end, ahead, normal):
        """Whether the bare wall continues behind the end of a strip, so that the strip would stop for no reason."""
        axis, along = int(abs(normal).argmax()), int(abs(ahead).argmax())
        start = end + normal * 0.07
        a, b = np.minimum(start, end + ahead * 0.3) - 0.1, np.maximum(start, end + ahead * 0.3) + 0.1
        corners, names = self.triangles(a, b)
        if not len(corners) or rays(corners, along, (start - ahead * 0.05)[None], np.sign(ahead[along]))[0][0] < 0.3:
            return False
        far, which = rays(corners, axis, (start + ahead * 0.16)[None], -normal[axis])
        return bool(far[0] < 0.11 and names[which[0]] in WALLS)

    def seen(self, spot, normal):
        """Whether somebody can stand in front of it with nothing between."""
        way = self.eyes - spot
        front = way @ normal
        far = np.linalg.norm(way, axis=1)
        close = self.eyes[(front > 0.5) & (far < 14) & (front > far * 0.35)]
        if not len(close):
            return False
        close = close[np.argsort(np.linalg.norm(close - spot, axis=1))[:14]]
        start = spot + normal * 0.12
        for eye in close:
            way = eye - start
            with np.errstate(divide="ignore", invalid="ignore"):
                a, b = (self.lows - start) / way, (self.highs - start) / way
            enter, leave = np.nanmax(np.minimum(a, b), 1), np.nanmin(np.maximum(a, b), 1)
            if not ((enter < leave) & (enter < 1) & (leave > 0)).any():
                return True
        return False

    def room_of(self, spot):
        return next((name for name, low, high in self.rooms if (spot >= low).all() and (spot <= high).all()), None)


def placed(low, high, position, yaw, scale):
    turn = math.radians(yaw)
    corners = np.array([(x, y, z) for x in (low[0], high[0]) for y in (low[1], high[1]) for z in (low[2], high[2])]) * scale
    turned = np.stack([corners[:, 0] * math.cos(turn) + corners[:, 2] * math.sin(turn), corners[:, 1], -corners[:, 0] * math.sin(turn) + corners[:, 2] * math.cos(turn)], 1) + position
    return turned.min(0), turned.max(0)


class Wall:
    """One upright side of a box."""

    def __init__(self, world, owner, axis, sign):
        low, high = world.boxes[owner]
        self.world, self.owner, self.axis, self.sign, self.along = world, owner, axis, sign, 2 - axis
        self.plane = high[axis] if sign > 0 else low[axis]
        self.start, self.end, self.bottom, self.top = low[self.along], high[self.along], low[1], high[1]
        self.normal = np.zeros(3)
        self.normal[axis] = sign
        self.yaw = math.degrees(math.atan2(-self.normal[0], -self.normal[2])) % 360
        a, b = low.copy(), high.copy()
        a[axis], b[axis] = self.plane - 0.35, self.plane + 0.35
        a[1] -= 0.3
        b[1] += 3
        self.corners, self.names = world.triangles(a, b)

    def point(self, along, y, out=0.0):
        result = np.zeros(3)
        result[self.axis], result[1], result[self.along] = self.plane + out * self.sign, y, along
        return result

    def surface(self, a0, a1, y0, y1, step=0.09):
        """How far the wall stands out, and what it is, at evenly spread places."""
        along, up = np.meshgrid(np.linspace(a0, a1, max(3, math.ceil((a1 - a0) / step) + 1)), np.linspace(y0, y1, max(3, math.ceil((y1 - y0) / step) + 1)))
        points = np.zeros((along.size, 3))
        points[:, self.axis], points[:, 1], points[:, self.along] = self.plane + 0.34 * self.sign, up.ravel(), along.ravel()
        far, which = rays(self.corners, self.axis, points, -self.sign)
        return 0.34 - far, np.where(which >= 0, self.names[which], "")

    def even(self, a0, a1, y0, y1, bottom=None):
        """Distance of an even wall from the box behind a part, or None. Pipes pass a plinth that is up to 1 m above the bottom."""
        out, names = self.surface(a0, a1, max(y0, bottom + 1), y1) if bottom is not None else self.surface(a0, a1, y0, y1)
        if not np.isfinite(out).all() or np.ptp(out) > 0.03 or np.isin(names, WALLS).mean() < 0.97:
            return None
        if bottom is not None and y0 < bottom + 1:
            low, names = self.surface(a0, a1, y0, bottom + 1)
            if not np.isfinite(low).all() or low.max() - out.min() > 0.055 or low.min() - out.min() < -0.03 or np.isin(names, (*WALLS, "base:rubble")).mean() < 0.97:
                return None
        return float(np.quantile(out, 0.8))

    def opening(self, along, y0, y1):
        """Whether there is a hole or a door instead of a wall."""
        out, names = self.surface(along - 0.1, along + 0.1, y0, y1, 0.15)
        return (~np.isfinite(out) | (out < -0.05) | ~np.isin(names, WALLS)).mean() > 0.7


def ground_below(world, spot, normal):
    """Height of the ground in front of a wall."""
    start = spot + normal * 0.15
    near = np.flatnonzero((world.low[:, 0] <= start[0]) & (world.high[:, 0] >= start[0]) & (world.low[:, 2] <= start[2]) & (world.high[:, 2] >= start[2]) & (world.low[:, 1] < start[1]))
    far, _ = rays(world.corners[near], 1, start[None], -1)
    return start[1] - far[0] if np.isfinite(far[0]) else None


def ceiling_above(world, spot, normal, out=0.08):
    start = spot + normal * out
    near = np.flatnonzero((world.low[:, 0] <= start[0]) & (world.high[:, 0] >= start[0]) & (world.low[:, 2] <= start[2]) & (world.high[:, 2] >= start[2]) & (world.high[:, 1] > start[1]))
    far, _ = rays(world.corners[near], 1, start[None], 1)
    return start[1] + far[0]


def walls_of(world):
    result = []
    for owner, (low, high) in enumerate(world.boxes):
        middle = (low + high) / 2
        if world.looks[owner] in LOOSE or high[1] - low[1] < 1.9 or any((middle > a).all() and (middle < b).all() for a, b in world.things):
            continue
        for axis in (0, 2):
            if high[2 - axis] - low[2 - axis] >= 0.8:
                result += [Wall(world, owner, axis, sign) for sign in (-1, 1)]
    return [wall for wall in result if len(wall.corners)]


def trim(world, walls, recipe, room):
    """Skirtings, cornices and cable ducts: along every even piece of wall, from edge to edge."""
    part, height = recipe
    for wall in walls:
        for floor in floors(world, wall):
            middle = wall.point((wall.start + wall.end) / 2, floor + 1.2)
            y = floor
            if height is not None and height <= 0:
                top = ceiling_above(world, middle, wall.normal, 0.3)
                if not np.isfinite(top) or top - floor > 6.5:
                    continue
                y = top + height
            elif height:
                y = floor + height
            low, high = (y - 0.14, y - 0.03) if part == "cornice" else (y + 0.02, y + 0.08)
            if low < wall.bottom or high > wall.top:
                continue
            along = np.arange(wall.start + 0.015, wall.end - 0.01, 0.03)
            points = np.zeros((2 * len(along), 3))
            points[:, wall.axis], points[:, 1], points[:, wall.along] = wall.plane + 0.34 * wall.sign, np.repeat((low, high), len(along)), np.tile(along, 2)
            far, which = rays(wall.corners, wall.axis, points, -wall.sign)
            out = (0.34 - far).reshape(2, -1)
            good = (np.isin(np.where(which >= 0, wall.names[which], ""), WALLS).reshape(2, -1) & np.isfinite(out)).all(0) & (np.ptp(np.nan_to_num(out, neginf=9), axis=0) < 0.012)
            start = 0
            for i in range(1, len(along) + 1):
                if i < len(along) and good[i] and good[i - 1] and abs(out[0, i] - out[0, i - 1]) < 0.008:
                    continue
                a, b, first = along[start] - 0.015, along[i - 1] + 0.015, start
                start = i
                if not good[first] or b - a < (0.35 if height is None else 1.3):
                    continue
                spot = wall.point((a + b) / 2, floor + 1, float(out[0, first]))
                if world.room_of(spot + wall.normal * 0.4) != room:
                    continue
                if room is None:
                    # Outside only where a roof keeps the rain away
                    top = ceiling_above(world, spot, wall.normal, 0.5)
                    if not np.isfinite(top) or top - floor > 4.2:
                        continue
                if any((ground := ground_below(world, wall.point(c, floor + 0.6), wall.normal)) is None or abs(ground - floor) > 0.05 for c in (a + 0.1, (a + b) / 2, b - 0.1)):
                    continue
                if not world.seen(wall.point((a + b) / 2, floor + 1, float(out[0, first])), wall.normal):
                    continue
                # The walls of old houses are not straight, every piece follows its part of the wall.
                bent = np.ptp(out[0, first:i]) > 0.008
                borders = [a, *world.cuts(wall, y + 0.05, a, b), b]
                spans = []
                for s0, s1 in zip(borders, borders[1:]):
                    count = max(1, math.ceil((s1 - s0) / (2.1 if bent else 5.2)))
                    spans += [(s0 + (s1 - s0) * n / count, s0 + (s1 - s0) * (n + 1) / count) for n in range(count)]
                for c0, c1 in spans:
                    piece = min((1, 2, 4), key=lambda n: abs(math.log((c1 - c0) / n)))
                    o0, o1 = np.interp((c0, c1), along[first:i], out[0, first:i])
                    inner = (along > c0) & (along < c1)
                    above = max(0.0, float(np.max(out[0, inner] - np.interp(along[inner], (c0, c1), (o0, o1)), initial=0)))
                    ends = [wall.point(c0, y, o0), wall.point(c1, y, o1)]
                    way = ends[1] - ends[0]
                    turn = math.radians(wall.yaw)
                    if way[0] * math.cos(turn) - way[2] * math.sin(turn) < 0:
                        way = -way
                    low, high = np.minimum(*ends) - 0.06, np.maximum(*ends) + 0.06
                    # Neighbors touch each other along the wall.
                    slim = np.full(3, 0.02)
                    slim[wall.along] = 0.16
                    if any((low + slim < h).all() and (high - slim > l).all() for l, h in world.trims.get(part, [])):
                        continue
                    world.trims.setdefault(part, []).append((low, high))
                    if part == "duct":
                        world.taken.append((low + 0.05, high - (0.05, 0, 0.05)))
                    middle = (ends[0] + ends[1]) / 2 + wall.normal * above * 0.6
                    world.ends[tuple(round(float(p), 3) for p in middle)] = (*ends, wall.normal)
                    yield {"model": MODEL, "part": f"{part}_{piece}", "position": [round(float(p), 3) for p in middle], "yaw": round(math.degrees(math.atan2(-way[2], way[0])) % 360, 2), "scale": 1,
                           "stretch": round(float(np.linalg.norm(way)) / piece, 3)}


def whole_ducts(world, made):
    """Without those ducts that end in the middle of a wall, where no cable would come out."""
    while True:
        ducts = [thing for thing in made if thing["part"].startswith("duct")]
        loose = []
        for thing in ducts:
            a, b, normal = world.ends[tuple(thing["position"])]
            for end, other in ((a, b), (b, a)):
                ahead = (end - other) / np.linalg.norm(end - other)
                joined = any(np.linalg.norm(end - far) < 0.15 for rest in ducts if rest is not thing for far in world.ends[tuple(rest["position"])][:2])
                if not joined and world.goes_on(end, np.round(ahead), normal):
                    loose.append(thing)
                    break
        if not loose:
            return made
        made = [thing for thing in made if not any(thing is bad for bad in loose)]


def floors(world, wall):
    """Heights of the ground on which somebody can stand in front of a wall."""
    way = world.eyes - wall.point(0, 0)
    front = way[:, wall.axis] * wall.sign
    near = (front > 0.2) & (front < 1.4) & (world.eyes[:, wall.along] > wall.start - 0.3) & (world.eyes[:, wall.along] < wall.end + 0.3)
    made = []
    for y in sorted({round(float(y) - 0.5, 2) for y in world.eyes[near, 1]}):
        if wall.bottom - 0.4 < y < wall.top - 1 and world.grounds.get(y) and not any(abs(y - other) < 0.05 for other in made):
            made.append(y)
    return made


def hang(world, rng, walls, parts, recipe, room):
    """Looks for places for everything in a recipe. room: name of the room, or None for everything outside of the furnished rooms."""
    part, count, height, near = recipe
    if room:
        # Large rooms get more, but one clock, one board and one bell are enough.
        low, high = next((low, high) for name, low, high in world.rooms if name == room)
        count = round(count * max(1, min(3, (high - low)[[0, 2]].sum() / 13))) if part not in ("bell", "tools", "plates", "darts", "mirror", "aid_box") else count
    made = 0
    weights = [wall.end - wall.start for wall in walls]
    tries = (420 if near else 260) if room else 160 * count
    second = []
    for number in range(tries):
        if made == count:
            break
        wall = rng.choices(walls, weights)[0]
        along = rng.uniform(wall.start, wall.end)
        if near == "end":
            along = rng.choice((wall.start + rng.uniform(0.18, 0.45), wall.end - rng.uniform(0.18, 0.45)))
        if part == "dish" and tuple(wall.normal[[0, 2]].astype(int)) != SKY[world.name]:
            continue
        spot = wall.point(along, min(wall.bottom + 1.6, wall.top - 0.2), 0.0)
        # A box can reach over several floors, so the height comes from somebody who stands there.
        way = world.eyes - spot
        front = way[:, wall.axis] * wall.sign
        stand = world.eyes[(front > 0.2) & (front < 3) & (abs(way[:, wall.along]) < 1.2) & (world.eyes[:, 1] > wall.bottom) & (world.eyes[:, 1] < wall.top + 0.5)]
        if not len(stand):
            continue
        spot[1] = stand[rng.randrange(len(stand))][1]
        inside = world.room_of(spot + wall.normal * 0.4)
        if inside != room:
            continue
        ground = ground_below(world, spot, wall.normal)
        if ground is None or spot[1] - ground > 2.2:
            continue
        name, scale = part, 1.0
        if "{}" in part:
            if part.startswith("downpipe"):
                high = wall.top - 0.25 - ground
                fit = [h for h in (3.0, 4.2, 5.4) if h <= high]
                if not fit:
                    continue
                name = part.format(round(fit[-1] * 10))
                scale = min(1.12, high / fit[-1])
            else:
                high = ceiling_above(world, spot, wall.normal) - ground
                fit = [(abs(high / h - 1), h) for h in HEIGHTS]
                if min(fit)[0] > 0.1:
                    continue
                name, scale = part.format(round(min(fit)[1] * 10)), high / min(fit)[1]
        low, top = parts[name]
        y = ground + (height or 0) * (rng.uniform(0.96, 1.04) if height and height > 1.9 else 1)
        position = wall.point(along, y)
        a, b = placed(low, top, position, wall.yaw, scale)
        a0, a1 = a[wall.along] - 0.05, b[wall.along] + 0.05
        if a0 < wall.start or a1 > wall.end or b[1] > wall.top - 0.04:
            continue
        # The lowest centimetres can have a plinth.
        out = wall.even(a0, a1, max(a[1] - 0.03, ground + 0.06), b[1] - (0.12 if "{}" in part else -0.03), ground if part.startswith(("downpipe", "meter")) else None)
        if out is None or not wall.world.free(a + 0.02, b, wall.owner):
            continue
        if near == "door" and not any(wall.opening(side, ground + 0.4, ground + 1.7) for side in (a0 - 0.12, a0 - 0.3, a0 - 0.5, a1 + 0.12, a1 + 0.3, a1 + 0.5)):
            second.append((wall, along, y, out, name, scale))
            continue
        if near == "window" and not wall.opening(along, ground + 1.3, ground + 1.7):
            second.append((wall, along, y, out, name, scale))
            continue
        if not world.seen(wall.point(along, (a[1] + b[1]) / 2, out), wall.normal):
            continue
        made += 1
        yield put(world, wall, along, y, out, name, scale, parts)
    # No door or window: anywhere is better than nowhere, but only inside
    for wall, along, y, out, name, scale in second if room else []:
        if made == count:
            break
        a, b = placed(*parts[name], wall.point(along, y, out), wall.yaw, scale)
        if world.free(a + 0.02, b, wall.owner) and world.seen(wall.point(along, (a[1] + b[1]) / 2, out), wall.normal):
            made += 1
            yield put(world, wall, along, y, out, name, scale, parts)


def put(world, wall, along, y, out, name, scale, parts):
    position = wall.point(along, y, out)
    low, high = placed(*parts[name], position, wall.yaw, scale)
    # The same kind of thing does not hang right beside itself.
    wide = np.zeros(3)
    wide[wall.along] = 0.12
    world.taken.append((low - wide, high + wide))
    return {"model": MODEL, "part": name, "position": [round(float(p), 3) for p in position], "yaw": round(wall.yaw), "scale": round(scale, 3)}


def fittings(name, data, kinds):
    details = [thing for thing in data.get("details", []) if thing["model"] not in (MODEL, THINGS)]
    world = Map(name, data)
    world.take_things(kinds, details)
    things = sizes(os.path.join(BASE, THINGS))
    parts = {**sizes(os.path.join(BASE, MODEL)), **things}
    walls = walls_of(world)
    made = []
    for room, low, high in world.rooms:
        rng = random.Random(f"{name} {room}")
        near = [w for w in walls if (w.point(w.start, w.top)[[0, 2]] <= high[[0, 2]] + 0.4).all() and (w.point(w.end, w.top)[[0, 2]] >= low[[0, 2]] - 0.4).all() and w.bottom < high[1] and w.top > low[1] + 1.5]
        for strip in STRIPS.get(room, STRIPS.get(name, ())):
            made += whole_ducts(world, list(trim(world, near, strip, room)))
        for recipe in KINDS.get(room, INSIDE.get(name, WORK)) if near else []:
            made += hang(world, rng, near, parts, recipe, room)
    rooms = len(made)
    for strip in ROOFED.get(name, ()):
        made += trim(world, walls, strip, None)
    for recipe in OUTSIDE[name]:
        made += hang(world, random.Random(f"{name} {recipe}"), walls, parts, recipe, None)
    if len(details) + len(made) > MOST_DETAILS:
        raise SystemExit(f"{name}: {len(details) + len(made)} details")
    counts = {}
    for thing in made:
        counts[thing["part"]] = counts.get(thing["part"], 0) + 1
    print(f"{name}: {rooms} in rooms, {len(made) - rooms} outside, {len(details) + len(made)} details: {counts}", flush=True)
    for thing in made:
        if thing["part"] in things:
            thing["model"] = THINGS
    return details + made


def main():
    kinds = {}
    for name in sorted(os.listdir(os.path.join(BASE, "decor"))):
        with open(os.path.join(BASE, "decor", name), encoding="utf-8") as file:
            kind = json.load(file)
            kinds[kind["id"]] = kind
    for name in sys.argv[1:] or OUTSIDE:
        path = os.path.join(BASE, "maps", f"{name}.json")
        with open(path, encoding="utf-8") as file:
            old = file.read()
        made = fittings(name, json.loads(old), kinds)
        lines = ",\n".join("    " + json.dumps(thing) for thing in made)
        text = re.sub(r'^  "details": \[\n.*?^  \],\n', "", old, flags=re.MULTILINE | re.DOTALL)
        text = text.replace('  "boxes": [', f'  "details": [\n{lines}\n  ],\n  "boxes": [', 1)
        json.loads(text)
        with open(path, "w", encoding="utf-8", newline="\n") as file:
            file.write(text)


if __name__ == "__main__":
    main()
