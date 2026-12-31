"""Machines and furniture of the map "U-Boot", see uboot.py. Every part gets the box it has to fill: (low, high)."""
import contextlib
import json
import math
import re

import numpy as np

import instrument_sheet
import map_kit as kit
from geometry import Mesh, quads
from map_kit import BLACK, DARK, METAL, STEEL, WHITE, around, mesh, random, shade

HULL, CHROME, SCARLET, GRAPHITE = (84, 90, 98), (206, 210, 214), (158, 36, 28), (58, 62, 68)
SEA, IVORY, BRASS, OLIVE = (92, 124, 118), (214, 208, 188), (196, 158, 84), (104, 112, 84)
TOP = 6.4
WOOD, LEATHER, LINEN, NAVY = "base:veneer", (110, 46, 38), (208, 208, 200), (58, 72, 104)


class Whole(kit.Face):
    """Side of a thing that stands free: its boxes keep their backs."""

    def box(self, a0, y0, a1, y1, out0, out1, material, tint=WHITE, bevel=0.01, step=None):
        mesh.box(self.point(a0, y0, out0), self.point(a1, y1, out1), material, tint, bevel if bevel > 0.006 else 0, step)


# Bolts, pipes and covers of machines that stand more than once. They are a model of their own, which the map lists as details.
FINE_MODEL = "assets/details/uboot_machines.glb"
fine_mesh, fine_places = Mesh(), []
# Every copy where it stands, for loose_ends.py
every = []


@contextlib.contextmanager
def fine(name, origin, yaw=0):
    """Everything built inside goes into the part "name" of the detail model instead of into the map. Only the first copy is kept.

    yaw: in degrees, the direction in which it is built this time."""
    start = len(mesh.pieces)
    yield
    made = mesh.pieces[start:]
    every.extend(made)
    del mesh.pieces[start:]
    fine_places.append({"model": FINE_MODEL, "part": name, "position": [round(float(v), 3) for v in origin], "yaw": yaw})
    if not any(piece["group"] == name for piece in fine_mesh.pieces):
        for piece in made:
            turn = np.array(((math.cos(math.radians(yaw)), 0, -math.sin(math.radians(yaw))), (0, 1, 0), (math.sin(math.radians(yaw)), 0, math.cos(math.radians(yaw)))))
            fine_mesh.pieces.append(piece | {"group": name, "positions": (piece["positions"] - np.array(origin, dtype=float)) @ turn.T, "normals": piece["normals"] @ turn.T})


def write_fine(folder, materials):
    fine_mesh.weld = True
    from map_plan import pictures
    picture = {"baseColorTexture": {"index": 2}, "metallicFactor": 0}
    materials = materials | {"dials": {"pbrMetallicRoughness": picture | {"roughnessFactor": 0.45}},
                             "screens": {"pbrMetallicRoughness": picture | {"roughnessFactor": 0.12}, "emissiveTexture": {"index": 2}, "emissiveFactor": [1, 1, 1], "extensions": {"KHR_materials_emissive_strength": {"emissiveStrength": 1.2}}}}
    fine_mesh.write(f"{folder}/{FINE_MODEL}", materials, pictures()[:2] + [(instrument_sheet.sheet(), "jpeg")])
    path = f"{folder}/maps/uboot.json"
    with open(path, encoding="utf-8") as file:
        text = file.read()
    others = [thing for thing in json.loads(text).get("details", []) if thing["model"] != FINE_MODEL]
    text = re.sub(r'^  "details": \[\n.*?^  \],\n', "", text, flags=re.MULTILINE | re.DOTALL)
    rows = ",\n".join("    " + json.dumps(thing) for thing in others + fine_places)
    text = text.replace('  "boxes": [', f'  "details": [\n{rows}\n  ],\n  "boxes": [', 1)
    json.loads(text)
    with open(path, "w", encoding="utf-8", newline="\n") as file:
        file.write(text)
    print(f"   {fine_mesh.triangle_count()} triangles in {len({piece['group'] for piece in fine_mesh.pieces})} machines, placed {len(fine_places)} times")


def front(low, high, side):
    return Whole(low, high, side)


def ring(center, axis, radius, thick, tint=CHROME, detail=None):
    """Smooth ring around an axis."""
    center, axis = np.array(center, dtype=float), np.array(axis, dtype=float)
    side = np.cross(axis, (0, 0, 1) if abs(axis[2]) < 0.9 else (1, 0, 0))
    other = np.cross(axis, side)
    n, m = detail or ((33, 7) if radius > 0.28 else (25, 6))
    a, b = np.linspace(0, 2 * math.pi, n), np.linspace(0, 2 * math.pi, m)
    out = np.cos(a)[:, None] * side + np.sin(a)[:, None] * other
    normals = (np.cos(b)[None, :, None] * out[:, None] + np.sin(b)[None, :, None] * axis).reshape(-1, 3)
    points = (center + np.repeat(out, m, 0) * radius) + normals * thick
    mesh.add(METAL, points, normals, quads(np.arange(n * m).reshape(n, m)), tint)


def wheel(center, axis, radius, tint=SCARLET, detail=None):
    ring(center, axis, radius, 0.022, tint, detail)
    center, axis = np.array(center, dtype=float), np.array(axis, dtype=float)
    side = np.cross(axis, (0, 1, 0) if abs(axis[1]) < 0.9 else (1, 0, 0))
    for d in (side, np.cross(axis, side)):
        mesh.rod(center - d * radius, center + d * radius, 0.014, METAL, tint, 6, False)
    mesh.rod(center - axis * 0.08, center + axis * 0.04, 0.04, METAL, STEEL, 10)


def drum(center, axis, profile, tint, sides=36, exact=False):
    mesh.lathe(center, axis, profile, METAL, tint, sides, exact=exact)


def bolts(center, axis, radius, count, size=0.028, tint=CHROME):
    center, axis = np.array(center, dtype=float), np.array(axis, dtype=float)
    side = np.cross(axis, (0, 0, 1) if abs(axis[2]) < 0.9 else (1, 0, 0))
    other = np.cross(axis, side)
    for a in np.linspace(0, 2 * math.pi, count, endpoint=False):
        p = center + (side * math.cos(a) + other * math.sin(a)) * radius
        mesh.lathe(p, axis, [(0, size), (size * 0.9, size), (size * 1.2, 0.0)], METAL, tint, 5, caps=False, exact=True)


def tube(plan, x, z, number, top):
    """Missile tube through all decks."""
    for half, deep in ((1.18, 0.4), (0.4, 1.18), (1.08, 0.68), (0.68, 1.08), (0.89, 0.89)):
        plan.hidden((x - half, 0, z - deep), (x + half, top, z + deep), "round")
    drum((x, 0, z), (0, 1, 0), [(0, 1.23), (0.22, 1.23), (0.27, 1.2), (top, 1.2)], SCARLET, 40, True)
    for y in (1.55, 4.85, 7.9):
        drum((x, y, z), (0, 1, 0), [(0, 1.225), (0.13, 1.225)], shade(SCARLET, 0.72), 40, True)
    drum((x, top - 0.5, z), (0, 1, 0), [(0, 1.2), (0.12, 1.34), (0.5, 1.34)], GRAPHITE, 40, True)
    side = -1 if z > 0 else 1
    # Towards the middle of the hall: hatch with a hand wheel, towards the hull the cables
    with fine("tube", (x, 0, z), 180 if side < 0 else 0):
        for y in (1.55, 4.85, 7.9):
            bolts((x, y + 0.13, z), (0, 1, 0), 1.213, 48, 0.013)
            bolts((x, y, z), (0, -1, 0), 1.213, 48, 0.013)
        for y in (0.95, 4.1):
            c = np.array((x, y, z + side * 1.16))
            drum(c, (0, 0, side), [(0, 0.36), (0.1, 0.36), (0.12, 0.3)], shade(SCARLET, 0.8), 32)
            ring(c + (0, 0, side * 0.09), (0, 0, side), 0.335, 0.018)
            bolts(c + (0, 0, side * 0.1), (0, 0, side), 0.29, 12, 0.014)
            wheel(c + (0, 0, side * 0.13), (0, 0, side), 0.17, CHROME)
    for y in (2.35, 5.55):
        for turn in (0, math.pi):
            digits(number, (x, y, z), 1.2, turn, 0.62)


def digits(number, center, radius, turn, tall):
    """Number bent around a round body."""
    text = f"{number:02d}"
    for i, sign in enumerate(text):
        a0 = turn + (0.5 - i) * tall * 0.56 / radius
        u0, v0, u1, v1 = kit.decals.window(kit.SHEETS["markings"], sign) if sign in kit.SHEETS["markings"] else kit.decals.window(kit.SHEETS["markings"], "line")
        columns = 7
        a = a0 + np.linspace(0.25, -0.25, columns) * tall * 1.0 / radius
        out = np.stack([np.cos(a), np.zeros(columns), np.sin(a)], 1)
        points, normals, uv = [], [], []
        for k in range(columns):
            for h in (0, 1):
                points.append(np.array(center) + out[k] * (radius + 0.006) + (0, (h - 0.5) * tall, 0))
                normals.append(out[k])
                uv.append((u0 + (u1 - u0) * k / (columns - 1), v1 + (v0 - v1) * h))
        mesh.add("markings", points, normals, quads(np.arange(columns * 2).reshape(columns, 2)), (236, 232, 220), np.array(uv), 0.95)


def disc(c, normal, up, r, name, material="dials"):
    """Round picture from the sheet of the instruments."""
    u0, v0, u1, v1 = instrument_sheet.window(name)
    right, angles = np.cross(up, normal), np.linspace(0, math.tau, 40, endpoint=False)
    points = np.array([c + (right * math.sin(a) + up * math.cos(a)) * r for a in angles])
    uv = np.array([((u0 + u1) / 2 + math.sin(a) * (u1 - u0) / 2, (v0 + v1) / 2 - math.cos(a) * (v1 - v0) / 2) for a in angles])
    fan = np.stack([np.zeros(38, int), np.arange(38) + 1, np.arange(38) + 2], 1)
    mesh.add(material, points, np.tile(normal, (40, 1)), fan, WHITE, uv)


def shown(corners, normal, name):
    """Picture on a screen. corners: from below left on, around it."""
    u0, v0, u1, v1 = instrument_sheet.window(name)
    mesh.add("screens", corners, np.tile(normal, (4, 1)), [[0, 1, 2], [0, 2, 3]], WHITE, np.array([(u0, v1), (u1, v1), (u1, v0), (u0, v0)]))


def torpedo_doors(x, y0=0.0):
    """Six breech doors in the wall at the bow."""
    for z in (-2.3, 2.3):
        for y in (0.94, 2.3, 3.75):
            for s in (-0.72, 0.72):
                c = np.array((x, y0 + y, z + s))
                drum(c, (1, 0, 0), [(0, 0.56), (0.06, 0.56), (0.06, 0.5), (0.1, 0.5), (0.12, 0.44)], IVORY, 40)
                ring(c + (0.065, 0, 0), (1, 0, 0), 0.535, 0.02)
                bolts(c + (0.1, 0, 0), (1, 0, 0), 0.46, 12, 0.02)
                wheel(c + (0.09, 0, 0), (1, 0, 0), 0.2, CHROME)
                mesh.box(c + (0, -0.12, 0.5), c + (0.12, 0.12, 0.62), METAL, GRAPHITE, 0.012)


def console(plan, low, high, side, kind="screens"):
    """Desk with switches and a slanted board with screens behind it. side: where the crew sits, "-x" and so on. kind "helm": large dials instead of screens."""
    plan.boxes.append((low, high, "round"))
    face = front(low, high, side)
    deep = (high - low)[face.axis]
    y0, y1 = low[1], high[1]
    top, back = y0 + 0.74, max(deep * 0.45, 0.36)
    body = shade(SEA, 0.92)
    a0, a1 = face.start, face.end
    face.box(a0, y0, a1, y0 + 0.1, -deep, -0.06, METAL, BLACK, 0)
    face.box(a0, y0 + 0.1, a1, top - 0.04, -deep, -0.02, METAL, body, 0.012, 0.95)
    face.box(a0, top - 0.04, a1, top, -deep, 0, METAL, GRAPHITE, 0.012)
    face.box(a0, top, a1, y1, -deep, -deep + back * 0.5, METAL, body, 0.02, 0.95)
    # Slanted board from the desk up to the edge
    p, q = -deep + back, -deep + back * 0.5
    normal = kit.unit(face.normal * (y1 - top) + np.array((0, 1.0, 0)) * (p - q))
    right = face.right if face.way > 0 else -face.right
    mesh.add(METAL, [face.point(a0, top, p), face.point(a1, top, p), face.point(a1, y1, q), face.point(a0, y1, q)], np.tile(normal, (4, 1)), [[0, 1, 2], [0, 2, 3]], GRAPHITE)
    for a, way in ((a0, -1), (a1, 1)):
        flat = np.zeros(3)
        flat[face.along] = way
        mesh.add(METAL, [face.point(a, top, p), face.point(a, y1, q), face.point(a, top, q)], np.tile(flat, (3, 1)), [[0, 1, 2]], body)

    def on(a, h, half_a, half_h, material, tint, out=0.006):
        c = lambda u, v: face.point(a + u * half_a, top + (y1 - top) * (h + v * half_h), p + (q - p) * (h + v * half_h)) + normal * out
        if material == "screens":
            corners = [c(-1, -1), c(1, -1), c(1, 1), c(-1, 1)]
            left = face.way < 0
            return shown([corners[k] for k in ((1, 0, 3, 2) if left else (0, 1, 2, 3))], normal, tint)
        mesh.add(material, [c(-1, -1), c(1, -1), c(1, 1), c(-1, 1)], np.tile(normal, (4, 1)), [[0, 1, 2], [0, 2, 3]], tint)

    a0, a1 = min(a0, a1), max(a0, a1)
    count = 2 if kind == "helm" else max(1, round((a1 - a0) / 0.8))
    turn = round(math.degrees(math.atan2(face.normal[0], face.normal[2])))
    up = kit.unit(np.array((0, 1.0, 0)) * (y1 - top) + face.normal * (q - p))
    for i in range(count):
        a, half = a0 + (i + 0.5) * (a1 - a0) / count, (a1 - a0) / count / 2
        look = "helm" if kind == "helm" else "round" if (i + round(a0)) % 3 == 0 else "flat"
        rng = np.random.default_rng(len(look))
        spot = lambda u, h: face.point(a + u * half, top + (y1 - top) * h, p + (q - p) * h) + normal * 0.004
        picture = ("waterfall", "graph", "pipes", "list")[(i + round(abs(a0) + abs(p) * 3)) % 4] if look == "flat" else ""
        with fine(f"desk_{look}{picture}_{half * 100:.0f}_{deep * 100:.0f}_{(y1 - top) * 100:.0f}", face.point(a, y0, 0), turn):
            tall = math.hypot(y1 - top, p - q)
            if look == "helm":
                gauge(spot(0, 0.55), normal, up, min(0.19, tall * 0.4), 20, "compass" if i else "dial1")
                for u, h, size, way in ((-0.45, 0.68, 0.075, -70), (-0.45, 0.3, 0.075, 60), (0.45, 0.68, 0.075, 30), (0.45, 0.3, 0.075, -100), (-0.75, 0.5, 0.1, 80), (0.75, 0.5, 0.1, -30)):
                    gauge(spot(u, h), normal, up, min(size, tall * 0.2), way)
            elif look == "round":
                r = min(half * 0.62, tall * 0.38)
                c = spot(0, 0.55)
                drum(c, normal, [(0, r + 0.035), (0.02, r + 0.035), (0.03, r + 0.01), (0.012, r)], CHROME, 48, True)
                disc(c + normal * 0.013, normal, up, r, "round", "screens")
                for u, h in ((-0.82, 0.8), (-0.82, 0.35), (0.82, 0.8), (0.82, 0.35)):
                    mesh.lathe(spot(u, h), normal, [(0, 0.026), (0.022, 0.022), (0.028, 0.014)], METAL, BLACK, 18)
            else:
                on(a, 0.56, half * 0.74, 0.36, METAL, CHROME, 0.004)
                on(a, 0.56, half * 0.66, 0.31, "screens", picture, 0.008)
                for u, h in ((-0.87, 0.8), (-0.87, 0.55), (0.87, 0.8), (0.87, 0.55)):
                    mesh.lathe(spot(u, h), normal, [(0, 0.022), (0.02, 0.019), (0.025, 0.012)], METAL, BLACK, 18)
            for k in range(6):
                on(a + (k - 2.5) * half * 0.25, 0.09, half * 0.07, 0.035, ("led", "lamp_red", METAL)[int(rng.integers(3))], WHITE, 0.008)
            # Keys and switches on the desk
            for r in range(3):
                for k in range(9):
                    b = a + (k - 4) * half * 0.17
                    d = -0.1 - r * 0.075
                    if d - 0.05 > p:
                        face.box(b - half * 0.06, top, b + half * 0.06, top + 0.018, d - 0.05, d, METAL, ((210, 206, 190), (60, 64, 70), (180, 60, 44), (210, 206, 190))[(k * 7 + r * 3) % 4], 0.0065)
            face.box(a - half + 0.05, y0 + 0.16, a + half - 0.05, top - 0.1, -0.03, -0.004, METAL, shade(body, 0.88), 0.008)
            face.box(a + half - 0.14, y0 + 0.36, a + half - 0.09, y0 + 0.48, -0.01, 0.012, METAL, CHROME, 0.004)
    face.tube([(a0 + 0.06, top - 0.09, -0.01), (a0 + 0.06, top - 0.09, 0.04), (a1 - 0.06, top - 0.09, 0.04), (a1 - 0.06, top - 0.09, -0.01)], 0.014, CHROME, sides=8)


def table(plan, low, high, look=WOOD, tint=(220, 180, 142), cloth=None):
    """Table on chrome legs, bolted to the deck."""
    plan.boxes.append((low, high, "canopy"))
    y = high[1]
    mesh.box((low[0], y - 0.05, low[2]), high, look, tint, 0.015, 0.95)
    mesh.box((low[0] - 0.006, y - 0.045, low[2] - 0.006), (high[0] + 0.006, y - 0.012, high[2] + 0.006), METAL, CHROME, 0.004)
    along = 0 if high[0] - low[0] > high[2] - low[2] else 2
    middle = (low + high) / 2
    for share in (0.2, 0.8):
        p = middle.copy()
        p[along] = low[along] + (high[along] - low[along]) * share
        mesh.rod((p[0], low[1], p[2]), (p[0], y - 0.05, p[2]), 0.045, METAL, CHROME, 16, False)
        drum((p[0], low[1], p[2]), (0, 1, 0), [(0, 0.2), (0.02, 0.2), (0.05, 0.06)], GRAPHITE, 24)


def mess_table(plan, low, high):
    """Long table with two benches, all in one box."""
    plan.boxes.append((low, (high[0], low[1] + 0.8, high[2]), "canopy"))
    z = (low[2] + high[2]) / 2
    y = low[1]
    mesh.box((low[0], y + 0.75, z - 0.3), (high[0], y + 0.8, z + 0.3), WOOD, (226, 186, 148), 0.015, 0.95)
    mesh.box((low[0] - 0.005, y + 0.755, z - 0.305), (high[0] + 0.005, y + 0.788, z + 0.305), METAL, CHROME, 0.004)
    for x in (low[0] + 0.4, high[0] - 0.4):
        mesh.rod((x, y, z), (x, y + 0.75, z), 0.04, METAL, CHROME, 14, False)
    for s in (-1, 1):
        c = z + s * ((high[2] - low[2]) / 2 - 0.1)
        mesh.box((low[0], y + 0.4, c - 0.1), (high[0], y + 0.47, c + 0.1), "cloth", LEATHER, 0.03)
        for x in (low[0] + 0.25, high[0] - 0.25):
            mesh.rod((x, y, c), (x, y + 0.4, c), 0.022, METAL, CHROME, 10, False)


def bunks(plan, low, high, side):
    """Three beds one above the other, each with a mattress, blanket, pillow, curtain and lamp. Open towards side."""
    plan.boxes.append((low, high, "canopy"))
    face = front(low, high, side)
    deep, y0 = (high - low)[face.axis], low[1]
    count = max(1, round((face.end - face.start) / 1.7))
    face.box(face.start, y0, face.end, high[1], -deep, -deep + 0.03, METAL, IVORY, 0, 0.95)
    face.box(face.start, high[1] - 0.05, face.end, high[1], -deep, 0, METAL, IVORY, 0.01, 0.95)
    for i in range(count + 1):
        a = min(max(face.start + i * (face.end - face.start) / count, face.start + 0.03), face.end - 0.03)
        face.box(a - 0.03, y0, a + 0.03, high[1] - 0.05, -deep, 0, METAL, IVORY, 0.01, 0.95)
    # Ends of the bunks: panels in a frame and a row of hooks
    for end in around(low, high):
        if end.axis == face.axis:
            continue
        for h0, h1 in ((0.12, 1.02), (1.1, high[1] - y0 - 0.12)):
            end.box(end.start + 0.1, y0 + h0, end.end - 0.1, y0 + h1, 0, 0.012, WOOD, (206, 170, 134), 0.004)
            for edge in (end.start + 0.08, end.end - 0.1):
                end.box(edge, y0 + h0 - 0.02, edge + 0.02, y0 + h1 + 0.02, 0, 0.018, METAL, shade(IVORY, 0.8), 0)
            for h in (h0 - 0.02, h1):
                end.box(end.start + 0.08, y0 + h, end.end - 0.08, y0 + h + 0.02, 0, 0.018, METAL, shade(IVORY, 0.8), 0)
        middle = (end.start + end.end) / 2
        end.box(middle - 0.3, y0 + 1.62, middle + 0.3, y0 + 1.68, 0.012, 0.03, METAL, CHROME, 0.004)
        for k in range(4):
            a = middle - 0.24 + k * 0.16
            end.tube([(a, y0 + 1.66, 0.03), (a, y0 + 1.64, 0.075), (a, y0 + 1.7, 0.09)], 0.007, CHROME, sides=6)
    for i in range(count):
        a0, a1 = face.start + i * (face.end - face.start) / count + 0.03, face.start + (i + 1) * (face.end - face.start) / count - 0.03
        for k, y in enumerate((0.22, 0.98, 1.7)):
            y += y0
            blanket = shade(((58, 72, 104), (96, 64, 56), (70, 84, 72))[(i + k) % 3], random.uniform(0.85, 1.1))
            face.box(a0, y, a1, y + 0.05, -deep + 0.03, -0.01, METAL, GRAPHITE, 0.008)
            face.box(a0 + 0.02, y + 0.05, a1 - 0.02, y + 0.17, -deep + 0.05, -0.05, "cloth", LINEN, 0.045)
            face.box(a0 + 0.015, y + 0.06, a1 - 0.5, y + 0.2, -deep + 0.045, -0.04, "cloth", blanket, 0.05, 0.4)
            face.box(a1 - 0.42, y + 0.15, a1 - 0.06, y + 0.27, -deep + 0.12, -0.16, "cloth", (226, 226, 220), 0.055)
            face.tube([(a0 + 0.03, y + 0.03, -0.024), (a0 + 0.03, y + 0.26, -0.024), (a1 - 0.5, y + 0.26, -0.024), (a1 - 0.5, y + 0.03, -0.024)], 0.013, CHROME, sides=8)
            face.box(a1 - 0.3, y + 0.56, a1 - 0.14, y + 0.62, -deep + 0.03, -deep + 0.12, "lamp_warm" if (i + k) % 2 else METAL, WHITE, 0.01)
            if k < 2 and (i + k) % 2 == 0:
                # Curtain pushed to one side
                for j in range(9):
                    b = a0 + 0.02 + j * 0.055
                    face.flat(b, y + 0.2, b + 0.055, y + 0.7, -0.02 - 0.018 * (j % 2), "cloth", shade(NAVY, 0.8 + 0.3 * (j % 2)))
        for y in (0.02,):
            face.box(a0, y0 + y, a1, y0 + 0.21, -deep + 0.03, -0.02, METAL, shade(IVORY, 0.9), 0.008)
            for share in (0.3, 0.7):
                b = a0 + (a1 - a0) * share
                face.box(b - 0.07, y0 + 0.1, b + 0.07, y0 + 0.125, -0.02, 0.005, METAL, CHROME, 0.004)


def periscope(plan, low, high, top):
    """Chrome column with eyepiece and fold-out handles. Goes on up to the ceiling."""
    x, z, y = (low[0] + high[0]) / 2, (low[2] + high[2]) / 2, low[1]
    for half, deep in ((0.38, 0.2), (0.2, 0.38), (0.3, 0.3)):
        plan.hidden((x - half, y, z - deep), (x + half, high[1], z + deep), "round")
    drum((x, y, z), (0, 1, 0), [(0, 0.4), (0.06, 0.4), (0.12, 0.3), (0.5, 0.26)], GRAPHITE, 36)
    drum((x, y, z), (0, 1, 0), [(0.5, 0.17), (top - y, 0.17)], CHROME, 32)
    drum((x, y + 1.12, z), (0, 1, 0), [(0, 0.2), (0.05, 0.27), (0.62, 0.27), (0.68, 0.2)], GRAPHITE, 32)
    fine_periscope(x, y, z)
    drum((x, top - 0.25, z), (0, 1, 0), [(0, 0.24), (0.25, 0.34)], CHROME, 32)


def fine_periscope(x, y, z):
    with fine("periscope", (x, y, z)):
        for h in (1.16, 1.7):
            drum((x, y + h, z), (0, 1, 0), [(0, 0.28), (0.04, 0.28)], CHROME, 40)
            bolts((x, y + h + 0.04, z), (0, 1, 0), 0.274, 12, 0.01)
        mesh.box((x - 0.36, y + 1.42, z - 0.12), (x - 0.18, y + 1.62, z + 0.12), METAL, BLACK, 0.03)
        drum((x - 0.34, y + 1.52, z), (-1, 0, 0), [(0, 0.075), (0.06, 0.09), (0.07, 0.06)], (30, 30, 32), 20)
        for s in (-1, 1):
            mesh.tube([(x, y + 1.24, z + s * 0.22), (x, y + 1.24, z + s * 0.36), (x - 0.1, y + 1.24, z + s * 0.44)], 0.024, METAL, BLACK, 12, caps=True)


def reactor(plan, low, high):
    """Pressure vessel with a bolted lid and control rods."""
    x, z, y = (low[0] + high[0]) / 2, (low[2] + high[2]) / 2, low[1]
    r, tall = min(high[0] - low[0], high[2] - low[2]) / 2, high[1] - low[1]
    for half, deep in ((0.97 * r, 0.38 * r), (0.38 * r, 0.97 * r), (0.74 * r, 0.74 * r), (0.88 * r, 0.56 * r), (0.56 * r, 0.88 * r)):
        plan.hidden((x - half, y, z - deep), (x + half, high[1], z + deep), "round")
    neck = tall - 0.55
    drum((x, y, z), (0, 1, 0), [(0, r), (0.3, r), (0.34, r * 0.94), (neck - 0.36, r * 0.94), (neck - 0.34, r), (neck - 0.04, r)], IVORY, 64)
    drum((x, y + neck - 0.04, z), (0, 1, 0), [(0, r), (0.16, r * 0.98), (0.24, r * 0.86), (0.4, r * 0.66), (0.48, r * 0.3)], SCARLET, 64)
    bolts((x, y + neck + 0.1, z), (0, 1, 0), r * 0.92, 28, 0.045)
    for h in np.arange(0.75, neck - 0.6, 0.72):
        drum((x, y + h, z), (0, 1, 0), [(0, r * 0.97), (0.1, r * 0.97)], CHROME, 64)
    for a in np.linspace(0, 2 * math.pi, 7)[:-1]:
        p = (x + math.cos(a) * r * 0.4, z + math.sin(a) * r * 0.4)
        mesh.rod((p[0], y + neck + 0.2, p[1]), (p[0], y + tall, p[1]), 0.06, METAL, CHROME, 14)
    for a in np.linspace(0, 2 * math.pi, 4, endpoint=False) + 0.4:
        d = np.array((math.cos(a), 0, math.sin(a)))
        c = np.array((x, y + min(1.5, neck * 0.55), z)) + d * r * 0.9
        drum(c, d, [(0, 0.3), (0.06, 0.3), (0.06, 0.24), (0.13, 0.24)], GRAPHITE, 32)
        bolts(c + d * 0.06, d, 0.27, 8, 0.018)
    for turn in (0.0, math.pi / 2, math.pi, -math.pi / 2):
        out = np.array((math.cos(turn), 0, math.sin(turn)))
        right = np.cross((0, 1, 0), out)
        u0, v0, u1, v1 = kit.decals.window(kit.SHEETS["decals"], "warning")
        mesh.sheet(np.array((x, y + neck - 0.95, z)) + out * (r * 0.97 + 0.012) - right * 0.19, right, (0, 1, 0), 0.38, 0.38, "decals", WHITE, uv=(u0, v0, u1, v1))


def turbine(plan, low, high):
    """Steam turbine in its casing, lying along x, on a foundation."""
    y, z = low[1], (low[2] + high[2]) / 2
    wide, tall, long = high[2] - low[2], high[1] - low[1], high[0] - low[0]
    r = min(wide / 2, (tall - 0.35) / 2) - 0.02
    base = y + tall - 2 * r - 0.03
    plan.solid(low, (high[0], base + r * 0.55, high[2]), METAL, (104, 114, 110), 0.03, 0.95)
    plan.hidden((low[0], base + r * 0.5, z - r), (high[0], base + r * 1.55, z + r), "round")
    plan.hidden((low[0], base + r * 1.5, z - r * 0.74), (high[0], high[1], z + r * 0.74), "round")
    c = np.array((low[0], base + r, z))
    parts = [(0.0, 0.5), (0.08, 0.72), (0.2, 0.72), (0.24, 0.96), (0.46, 1.0), (0.5, 0.8), (0.55, 0.8), (0.58, 0.96), (0.94, 0.96), (0.97, 0.7), (1.0, 0.4)]
    drum(c, (1, 0, 0), [(a * long, b * r) for a, b in parts], SEA, 48)
    for a in (0.12, 0.35, 0.525, 0.7, 0.83):
        size = np.interp(a, [p[0] for p in parts], [p[1] for p in parts]) * r
        drum(c + (a * long - 0.05, 0, 0), (1, 0, 0), [(0, size + 0.025), (0.1, size + 0.025)], CHROME, 48)
        bolts(c + (a * long + 0.05, 0, 0), (1, 0, 0), size + 0.005, 26, 0.016)
    with fine(f"turbine_{round(long * 10)}_{round(r * 100)}", c + (long / 2, 0, 0)):
        for x, way, rim in ((0.24, -1, 0.84), (0.94, 1, 0.84)):
            # Cover of the casing: bolts, ribs from the shaft outwards and two manholes
            face = c + (x * long, 0, 0)
            bolts(face, (way, 0, 0), r * 0.9, 36, 0.024)
            inner = 0.74
            for k in range(12):
                b = k * math.tau / 12 + 0.13
                d = np.array((0, math.sin(b), math.cos(b)))
                mesh.beam(face + (way * 0.02, 0, 0) + d * r * inner, face + (way * 0.02, 0, 0) + d * r * 0.86, 0.05, 0.05, METAL, shade(SEA, 0.85))
        for x, way in ((0.0, -1), (1.0, 1)):
            face = c + (x * long, 0, 0)
            size = r * (0.5 if way < 0 else 0.4)
            drum(face - (way * 0.02, 0, 0), (way, 0, 0), [(0, size * 0.9), (0.05, size * 0.9), (0.06, size * 0.6), (0.12, size * 0.56), (0.13, size * 0.2)], GRAPHITE, 40)
            bolts(face + (way * 0.03, 0, 0), (way, 0, 0), size * 0.76, 16, 0.022)
        # Ribs around the casing between its flanges
        for x in np.arange(0.62, 0.92, 0.055):
            drum(c + (x * long, 0, 0), (1, 0, 0), [(0, r * 0.955), (0, r * 0.985), (0.03, r * 0.985), (0.03, r * 0.955)], shade(SEA, 0.88), 48)
        for x, b in ((0.35, 0.5), (0.35, 2.6), (0.76, 1.05), (0.76, 2.1)):
            d = np.array((0, math.sin(b), math.cos(b)))
            p = c + (x * long, 0, 0) + d * r * 0.95
            drum(p, d, [(0, 0.24), (0.09, 0.24), (0.1, 0.2), (0.12, 0.08)], shade(SEA, 0.8), 32)
            bolts(p + d * 0.09, d, 0.21, 12, 0.018)
            ring(p + d * 0.15, d, 0.09, 0.012)
    for s in (-1, 1):
        mesh.box((low[0] + 0.24 * long, base + r - 0.07, z + s * r * 0.9 - 0.05), (low[0] + 0.94 * long, base + r + 0.07, z + s * r * 0.9 + 0.05), METAL, shade(SEA, 0.75), 0.012)
        for a in np.arange(0.28, 0.93, 0.06):
            mesh.lathe((low[0] + a * long, base + r + 0.07, z + s * (r * 0.9 + 0.015)), (0, 1, 0), [(0, 0.022), (0.04, 0.022)], METAL, CHROME, 6, exact=True)
    for face in around(low, np.array((high[0], base + r * 0.55, high[2]))):
        if face.axis == 2:
            for i, a in enumerate(np.arange(face.start + 0.5, face.end - 0.3, 0.9)):
                face.decal(("gauge", "louvre", "switches")[i % 3], a, y + 0.42, 0.32, 0.32, out=0.012)


def exchanger(plan, low, high, tint=(150, 160, 156)):
    """Heat exchanger: a lying vessel with bolted covers on two saddles, along the longer side."""
    size, y = high - low, low[1]
    axis = 0 if size[0] >= size[2] else 2
    way, side, c = np.eye(3)[axis], np.eye(3)[2 - axis], (low + high) / 2
    long, r = size[axis], min(size[2 - axis], size[1] - 0.35) / 2
    c[1], c[axis] = high[1] - r - 0.12, low[axis]
    for wide, up in ((1.0, 0.4), (0.74, 0.74), (0.4, 1.0)):
        a, b = low.copy(), high.copy()
        a[2 - axis], b[2 - axis] = c[2 - axis] - r * wide, c[2 - axis] + r * wide
        a[1], b[1] = c[1] - r * up, c[1] + r * up
        plan.hidden(a, b, "round")
    a, b = low.copy(), high.copy()
    a[2 - axis], b[2 - axis], b[1] = c[2 - axis] - r * 0.8, c[2 - axis] + r * 0.8, c[1]
    plan.hidden(a, b, "round")
    drum(c, way, [(0, r * 0.3), (0.05, r * 0.62), (0.22, r * 0.86), (0.3, r * 0.9), (0.3, r), (0.4, r), (0.4, r * 0.93), (long - 0.4, r * 0.93), (long - 0.4, r), (long - 0.3, r), (long - 0.3, r * 0.9), (long - 0.22, r * 0.86), (long - 0.05, r * 0.62), (long, r * 0.3)], tint, 40)
    for share in (0.2, 0.5, 0.8):
        p = c + way * long * share
        half = side * r * 0.78 + way * 0.11
        mesh.box(p - half - (0, p[1] - y, 0), p + half - (0, r * 0.5, 0), METAL, GRAPHITE, 0.02, 0.95)
    turn = 0 if axis == 0 else 90
    with fine(f"exchanger_{round(long * 10)}_{round(r * 100)}_{tint[0]}", c + way * long / 2, turn):
        for a in (0.4, long - 0.4):
            bolts(c + way * a, way * (1 if a < 1 else -1), r * 0.965, 28, 0.02)
        for share in (0.2, 0.35, 0.5, 0.65, 0.8):
            drum(c + way * (long * share - 0.03), way, [(0, r * 0.94), (0.0, r * 0.955), (0.06, r * 0.955), (0.06, r * 0.94)], STEEL, 40)
        for share, height in ((0.28, 0.0), (0.72, 0.0)):
            p = c + way * long * share + (0, r * 0.88, 0)
            drum(p, (0, 1, 0), [(0, 0.16), (0.08, 0.16), (0.08, 0.23), (0.13, 0.23), (0.13, 0.2)], CHROME, 28)
            bolts(p + (0, 0.13, 0), (0, 1, 0), 0.2, 8, 0.016)
        for s in (-1, 1):
            p = c + way * long * 0.5 + side * s * r * 0.92
            drum(p, side * s, [(0, 0.07), (0.05, 0.07), (0.05, 0.11), (0.08, 0.11)], BRASS, 20)
            dial(Whole(p - 0.01, p + 0.01, ("+" if s > 0 else "-") + "xyz"[2 - axis]), p[axis] + 0.35, p[1] + 0.0, 0.1, 40, -0.03)
            mesh.tube([p + way * 0.7, p + way * 0.7 + side * s * 0.09, np.array(((p + way * 0.7 + side * s * 0.09)[0], y, (p + way * 0.7 + side * s * 0.09)[2]))], 0.03, METAL, BRASS, 12)
            drum(np.array(((p + way * 0.7 + side * s * 0.09)[0], y, (p + way * 0.7 + side * s * 0.09)[2])), (0, 1, 0), [(0, 0.07), (0.015, 0.07), (0.015, 0.03)], BRASS, 16)


def steam(plan, points, r=0.32, tint=(190, 184, 168)):
    """Thick wrapped pipe with bends, flanges and straps. points: its corners."""
    points = [np.array(p, dtype=float) for p in points]
    # Hot pipes are wrapped in canvas
    mesh.tube(points, r, "base:lagging" if min(tint) > 160 else METAL, tint, 22, r * 1.6)
    for end, inner in ((points[0], points[1]), (points[-1], points[-2])):
        # Collar where the pipe goes into a wall, a ceiling or a machine
        way = (inner - end) / np.linalg.norm(inner - end)
        start = 0.15 if abs(way[1]) > 0.9 and end[1] > inner[1] else 0
        mesh.lathe(end + way * start, way, [(0, r), (0, r * 1.45), (0.035, r * 1.45), (0.035, r * 1.12), (0.09, r * 1.12), (0.09, r)], METAL, STEEL, 24, caps=False, exact=True)
    for p, q in zip(points, points[1:]):
        way = (q - p) / np.linalg.norm(q - p)
        long = float(np.linalg.norm(q - p))
        reach = np.abs(way) * 0 + (1 - np.abs(way)) * r * 0.8
        plan.hidden(np.minimum(p, q) - reach, np.maximum(p, q) + reach, "canopy")
        for a in np.arange(r * 2.4, long - r * 1.5, 1.5):
            mesh.lathe(p + way * a, way, [(0, r), (0, r * 1.18), (0.05, r * 1.18), (0.05, r)], METAL, STEEL, 22, caps=False, exact=True)


def battery(plan, low, high):
    """Block of accumulator cells in two layers, with copper bars on top of each."""
    plan.boxes.append((low, high, "round"))
    size, y = high - low, low[1]
    nx, nz = max(1, round(size[0] / 0.44)), max(1, round(size[2] / 0.4))
    mesh.box((low[0], y, low[2]), (high[0], y + 0.12, high[2]), METAL, GRAPHITE, 0.01)
    for k, y0 in enumerate((0.12, 1.26)):
        mesh.box((low[0], y + y0 + 0.98, low[2]), (high[0], y + y0 + 1.02, high[2]), METAL, GRAPHITE, 0) if k == 0 else None
        for i in range(nx):
            for j in range(nz):
                a = low + (size[0] * i / nx + 0.015, y0, size[2] * j / nz + 0.015)
                b = np.array((low[0] + size[0] * (i + 1) / nx - 0.015, y + y0 + 0.84, low[2] + size[2] * (j + 1) / nz - 0.015))
                edge = i in (0, nx - 1) or j in (0, nz - 1)
                if not edge and k == 0:
                    continue
                mesh.box(a, b, METAL, shade((52, 60, 66), random.uniform(0.9, 1.15)), 0, None, ("-y",))
                m = (a + b) / 2
                for s, tint in ((-0.1, SCARLET), (0.1, (50, 80, 130))):
                    mesh.rod((m[0] + s, b[1], m[2]), (m[0] + s, b[1] + 0.05, m[2]), 0.022, METAL, tint, 10)
        for j in range(nz):
            z = low[2] + size[2] * (j + 0.5) / nz
            mesh.box((low[0] + 0.1, y + y0 + 0.88, z - 0.025), (high[0] - 0.1, y + y0 + 0.9, z + 0.025), METAL, (204, 122, 74), 0)
    for x in (low[0], high[0] - 0.05):
        for z in (low[2], high[2] - 0.05):
            mesh.box((x, y, z), (x + 0.05, high[1], z + 0.05), METAL, (206, 164, 48), 0.006)
    for z in (low[2], high[2] - 0.04):
        mesh.box((low[0], high[1] - 0.05, z), (high[0], high[1], z + 0.04), METAL, (206, 164, 48), 0.006)
    for x in (low[0], high[0] - 0.04):
        mesh.box((x, high[1] - 0.05, low[2]), (x + 0.04, high[1], high[2]), METAL, (206, 164, 48), 0.006)


def pump(plan, low, high, tint=SEA):
    """Motor and pump on one shaft, lying along the longer side."""
    size, axis = high - low, 0 if high[0] - low[0] >= high[2] - low[2] else 2
    way, y = np.eye(3)[axis], low[1]
    long, deep = size[axis], size[2 - axis]
    mesh.box(low, (high[0], y + 0.24, high[2]), METAL, GRAPHITE, 0.02, 0.95)
    r = min(deep / 2 - 0.05, (size[1] - 0.3) / 2)
    c = (low + high) / 2
    c[1], c[axis] = y + 0.26 + r, low[axis]
    plan.hidden(low, (high[0], y + 0.3, high[2]), "round")
    for wide_part, up in ((0.98, 0.42), (0.74, 0.74), (0.5, 0.9)):
        a, b = low.copy(), high.copy()
        a[2 - axis], b[2 - axis] = c[2 - axis] - r * wide_part, c[2 - axis] + r * wide_part
        a[1], b[1] = max(y, c[1] - r * up), c[1] + r * up
        plan.hidden(a, b, "round")
    a, b = low.copy(), high.copy()
    a[2 - axis], b[2 - axis] = c[2 - axis] - r * 0.34, c[2 - axis] + r * 0.34
    plan.hidden(a, b, "round")
    drum(c, way, [(0.03 * long, r * 0.5), (0.05 * long, r * 0.84), (0.5 * long, r * 0.84), (0.53 * long, r * 0.6), (0.56 * long, r * 0.3), (0.6 * long, r * 0.3)], tint, 40)
    drum(c, way, [(0.6 * long, r * 0.4), (0.62 * long, r * 0.94), (0.68 * long, r), (0.82 * long, r), (0.88 * long, r * 0.8), (0.92 * long, r * 0.5), (0.99 * long, r * 0.5)], SCARLET, 40)
    top = c + way * 0.74 * long
    roof = roof_above(plan, (top[0], high[1], top[2]))
    mesh.rod(top, (top[0], roof, top[2]), r * 0.3, METAL, CHROME, 24, False)
    drum((top[0], roof, top[2]), (0, -1, 0), [(0, r * 0.46), (0.03, r * 0.46), (0.03, r * 0.3)], CHROME, 24)
    plan.hidden((top[0] - r * 0.26, high[1], top[2] - r * 0.26), (top[0] + r * 0.26, roof, top[2] + r * 0.26), "canopy")
    side, up = np.eye(3)[2 - axis], np.array((0, 1.0, 0))
    with fine(f"pump_{round(long * 20)}_{round(r * 20)}_{tint[0]}", c + way * long / 2, 0 if axis == 0 else 90):
        # Cooling ribs around the motor, open at the feet and below the box of the cables
        for a in np.linspace(0, 2 * math.pi, 44, endpoint=False):
            d = side * math.cos(a) + up * math.sin(a)
            if d[1] < -0.82 or d[1] > 0.93:
                continue
            across, p, q = np.cross(way, d) * 0.007, c + way * 0.1 * long + d * r * 0.83, c + way * 0.46 * long + d * r * 0.83
            out = d * r * 0.1
            for s in (-1, 1):
                mesh.add(METAL, [p + across * s, q + across * s, q + across * s + out, p + across * s + out], np.tile(np.cross(way, d) * s, (4, 1)), [[0, 1, 2], [0, 2, 3]], shade(tint, 0.92))
            mesh.add(METAL, [p - across + out, q - across + out, q + across + out, p + across + out], np.tile(d, (4, 1)), [[0, 1, 2], [0, 2, 3]], shade(tint, 1.08))
        for a in (0.07, 0.47):
            drum(c + way * a * long, way, [(0, r * 0.86), (0, r * 0.95), (0.035, r * 0.95), (0.035, r * 0.86)], shade(tint, 0.8), 40)
            bolts(c + way * (a * long + (0.035 if a < 0.2 else 0)), way * (1 if a < 0.2 else -1), r * 0.9, 12, 0.014)
        # Hood of the fan with its slots
        end = c + way * 0.03 * long
        drum(end - way * 0.003, way, [(0, r * 0.47), (0.003, r * 0.47)], (18, 19, 21), 32, True)
        for k in range(5):
            ring(end - way * 0.005, way, r * (0.1 + 0.09 * k), 0.006, tint, (33, 5))
        for k in range(6):
            d = side * math.cos(k * math.pi / 6) + up * math.sin(k * math.pi / 6)
            mesh.beam(end - way * 0.008 - d * r * 0.47, end - way * 0.008 + d * r * 0.47, 0.012, 0.01, METAL, shade(tint, 1.1))
        # Eye to lift it by, and the plate of its maker
        ring(c + way * 0.18 * long + up * r * 1.02, side, r * 0.09, 0.012, STEEL, (17, 6))
        plate = c + way * 0.4 * long + (side * 0.8 + up * 0.6) * r * 0.945
        mesh.beam(plate - way * 0.08, plate + way * 0.08, 0.09, 0.006, METAL, CHROME)
        # Box where the cable comes in, and the cable
        box = c + way * 0.3 * long + up * r * 0.9
        mesh.box(box - way * 0.17 - side * 0.13, box + way * 0.17 + side * 0.13 + up * 0.14, METAL, GRAPHITE, 0.015)
        bent = [c + way * 0.3 * long + (side * math.cos(t) + up * math.sin(t)) * r * 0.99 for t in np.radians((62, 40, 18, -4, -26, -44))]
        mesh.tube([box + side * 0.1 + up * 0.07, box + side * r * 0.38 + up * 0.05, *bent, np.array((bent[-1][0], y + 0.2, bent[-1][2]))], 0.02, METAL, (52, 54, 58), 9)
        drum(np.array((bent[-1][0], y + 0.24, bent[-1][2])), up, [(0, 0.05), (0.012, 0.05), (0.012, 0.034), (0.05, 0.03), (0.055, 0.02)], CHROME, 16)
        # Coupling behind a yellow guard
        drum(c + way * 0.53 * long, way, [(0, r * 0.34), (0.07 * long, r * 0.34)], (214, 172, 48), 28)
        # Housing of the pump: bolted halves, flanges, drain, manometer
        for a in (0.66, 0.83):
            drum(c + way * a * long, way, [(0, r * 0.9), (0, r * 1.02), (0.03, r * 1.02), (0.03, r * 0.9)], shade(SCARLET, 0.8), 40)
            bolts(c + way * (a * long + (0.03 if a > 0.7 else 0)), way * (1 if a > 0.7 else -1), r * 0.965, 18, 0.016)
        for a in (0.93, 0.965):
            drum(c + way * a * long, way, [(0, r * 0.48), (0, r * 0.68), (0.028, r * 0.68), (0.028, r * 0.48)], CHROME, 32)
        bolts(c + way * (0.965 * long + 0.028), way, r * 0.6, 10, 0.016)
        neck = np.array((top[0], c[1] + r * 0.98, top[2]))
        drum(neck, up, [(0, r * 0.3), (0, r * 0.44), (0.035, r * 0.44), (0.035, r * 0.3)], CHROME, 28)
        bolts(neck + up * 0.035, up, r * 0.38, 8, 0.014)
        gauge = c + way * 0.74 * long + side * r * 0.62 + up * r * 0.79
        mesh.rod(gauge, gauge + up * 0.12, 0.012, METAL, BRASS, 10)
        drum(gauge + up * 0.18 - side * 0.02, side, [(0, 0.05), (0, 0.065), (0.04, 0.065), (0.04, 0.055)], BRASS, 20)
        drum(gauge + up * 0.18 - side * 0.02, side, [(0.03, 0.056), (0.036, 0.056)], IVORY, 20)
        for a in (0.12, 0.44, 0.65, 0.84):
            for s in (-1, 1):
                foot = c + way * a * long + side * s * r * 0.55
                foot[1] = y + 0.24
                mesh.box(foot - way * 0.05 - side * 0.09, foot + way * 0.05 + side * 0.09 + up * (0.02 + r * 0.32), METAL, shade(tint, 0.7) if a < 0.5 else shade(SCARLET, 0.7), 0.01)


def tanks(plan, low, high, tint=(70, 110, 150)):
    """Upright bottles for compressed air, side by side, held by straps."""
    plan.boxes.append((low, high, "round"))
    size, y = high - low, low[1]
    r = 0.24
    nx, nz = max(1, int(size[0] / (2 * r))), max(1, int(size[2] / (2 * r)))
    mesh.box(low, (high[0], y + 0.1, high[2]), METAL, GRAPHITE, 0.01)
    for i in range(nx):
        for j in range(nz):
            if 0 < i < nx - 1 and 0 < j < nz - 1:
                continue  # nobody sees it
            x, z = low[0] + size[0] * (i + 0.5) / nx, low[2] + size[2] * (j + 0.5) / nz
            w = min(size[0] / nx, size[2] / nz) / 2 - 0.008
            drum((x, y + 0.1, z), (0, 1, 0), [(0, w * 0.9), (0.04, w), (size[1] - 0.62, w), (size[1] - 0.45, w * 0.8), (size[1] - 0.35, w * 0.35), (size[1] - 0.28, w * 0.3)], shade(tint, random.uniform(0.9, 1.08)), 20, True)
            mesh.rod((x, y + size[1] - 0.2, z), (x, y + size[1] - 0.06, z), 0.03, METAL, BRASS, 12)
    for h in (0.6, size[1] - 0.9):
        for z in (low[2], high[2] - 0.03):
            mesh.box((low[0], y + h, z), (high[0], y + h + 0.07, z + 0.03), METAL, CHROME, 0.006)
        for x in (low[0], high[0] - 0.03):
            mesh.box((x, y + h, low[2]), (x + 0.03, y + h + 0.07, high[2]), METAL, CHROME, 0.006)


def galley(plan, low, high, side):
    """Steel counter with a stove, a sink and drawers."""
    plan.boxes.append((low, high, "base:metal"))
    face = front(low, high, side)
    deep, y0, y1 = (high - low)[face.axis], low[1], high[1]
    face.box(face.start, y0, face.end, y0 + 0.1, -deep, -0.05, METAL, BLACK, 0)
    face.box(face.start, y0 + 0.1, face.end, y1 - 0.04, -deep, -0.02, METAL, (184, 188, 190), 0.01, 0.95)
    face.box(face.start, y1 - 0.04, face.end, y1, -deep, 0, METAL, CHROME, 0.01, 0.95)
    count = max(2, round((face.end - face.start) / 0.62))
    for i in range(count):
        a, half = face.start + (i + 0.5) * (face.end - face.start) / count, (face.end - face.start) / count / 2
        face.box(a - half + 0.02, y0 + 0.14, a + half - 0.02, y1 - 0.08, -0.03, -0.002, METAL, (196, 200, 202), 0.008)
        face.box(a - half * 0.6, y1 - 0.18, a + half * 0.6, y1 - 0.155, -0.01, 0.022, METAL, GRAPHITE, 0.005)
        p = face.point(a, y1, -deep / 2)
        if i < 2:
            for s in (-0.13, 0.13):
                q = face.point(a, y1, -deep / 2 + s)
                drum(q, (0, 1, 0), [(0, 0.11), (0.012, 0.11), (0.014, 0.09)], BLACK, 28)
            for k in range(3):
                drum(face.point(a + (k - 1) * 0.12, y1 - 0.12, -0.004), face.normal, [(0, 0.022), (0.03, 0.018)], BLACK, 14)
        elif i == count - 1:
            face.box(a - half * 0.7, y1 + 0.001, a + half * 0.7, y1 + 0.006, -deep + 0.1, -0.1, METAL, GRAPHITE, 0)
            mesh.tube([face.point(a, y1, -deep + 0.07), face.point(a, y1 + 0.17, -deep + 0.07), face.point(a, y1 + 0.17, -deep + 0.25), face.point(a, y1 + 0.13, -deep + 0.25)], 0.014, METAL, CHROME, 10, caps=True)


def bed(plan, low, high):
    """Bed of the captain, wood with a blanket."""
    plan.boxes.append((low, high, "canopy"))
    mesh.box(low, (high[0], low[1] + 0.34, high[2]), WOOD, (196, 150, 116), 0.02, 0.95)
    mesh.box((low[0] + 0.03, low[1] + 0.3, low[2] + 0.03), (high[0] - 0.03, high[1] - 0.06, high[2] - 0.03), "cloth", LINEN, 0.07)
    mesh.box((low[0] + 0.6, low[1] + 0.36, low[2] + 0.01), (high[0] - 0.02, high[1] - 0.015, high[2] - 0.01), "cloth", (88, 34, 36), 0.08, 0.5)
    for z in (0.3, 0.72):
        c = low[2] + (high[2] - low[2]) * z
        mesh.box((low[0] + 0.08, high[1] - 0.09, c - 0.36), (low[0] + 0.5, high[1] + 0.05, c + 0.36), "cloth", (230, 228, 220), 0.06)


def wood_cabinet(plan, low, high, side, tint=(196, 150, 116)):
    """Wardrobe or bookshelf made of dark wood with brass fittings."""
    plan.boxes.append((low, high, "base:crate"))
    mesh.box(low, high, WOOD, tint, 0.015, 0.95)
    face = front(low, high, side)
    count = max(1, round((face.end - face.start) / 0.5))
    for i in range(count):
        a0, a1 = face.start + i * (face.end - face.start) / count + 0.02, face.start + (i + 1) * (face.end - face.start) / count - 0.02
        for y0, y1 in ((0.06, 0.78), (0.82, high[1] - low[1] - 0.06)):
            face.box(a0, low[1] + y0, a1, low[1] + y1, 0, 0.022, WOOD, shade(tint, 1.12), 0.008)
            face.box(a0 + 0.07, low[1] + y0 + 0.07, a1 - 0.07, low[1] + y1 - 0.07, 0.015, 0.03, WOOD, shade(tint, 0.92), 0.008)
        h = a1 - 0.045 if i % 2 == 0 else a0 + 0.045
        face.box(h - 0.012, low[1] + 0.95, h + 0.012, low[1] + 1.1, 0.02, 0.05, METAL, BRASS, 0.005)
        face.box(h - 0.012, low[1] + 0.6, h + 0.012, low[1] + 0.7, 0.02, 0.05, METAL, BRASS, 0.005)


def workbench(plan, low, high, side):
    plan.boxes.append((low, high, "base:metal"))
    face = front(low, high, side)
    deep, y0, y1 = (high - low)[face.axis], low[1], high[1]
    back = face.normal * 0.04
    mesh.box(np.maximum(low, low - back), np.minimum(high, high - back) - (0, 0.08, 0), METAL, (60, 84, 112), 0.012, 0.95)
    face.box(face.start, y1 - 0.08, face.end, y1, -deep, 0, WOOD, (196, 158, 120), 0.012, 0.95)
    count = max(2, round((face.end - face.start) / 0.6))
    for i in range(count):
        a0, a1 = face.start + (face.end - face.start) * i / count + 0.02, face.start + (face.end - face.start) * (i + 1) / count - 0.02
        for k in range(4):
            y = y0 + 0.08 + k * (y1 - y0 - 0.2) / 4
            face.box(a0, y, a1, y + (y1 - y0 - 0.2) / 4 - 0.02, -0.05, -0.02, METAL, (74, 100, 130), 0.006)
            face.box((a0 + a1) / 2 - 0.1, y + 0.11, (a0 + a1) / 2 + 0.1, y + 0.13, -0.03, 0.004, METAL, CHROME, 0.004)


def bench_press(plan, low, high):
    """Weights on a stand above a padded bench."""
    plan.boxes.append((low, high, "canopy"))
    y, z = low[1], (low[2] + high[2]) / 2
    mesh.box((low[0] + 0.3, y + 0.42, z - 0.15), (high[0], y + 0.52, z + 0.15), "cloth", (40, 40, 44), 0.03)
    for x in (low[0] + 0.45, high[0] - 0.2):
        mesh.box((x - 0.03, y, z - 0.2), (x + 0.03, y + 0.42, z + 0.2), METAL, SCARLET, 0.008)
    for s in (-1, 1):
        mesh.box((low[0] + 0.22, y, z + s * 0.36 - 0.03), (low[0] + 0.28, y + 0.95, z + s * 0.36 + 0.03), METAL, SCARLET, 0.008)
        for k, r in enumerate((0.22, 0.2, 0.15)):
            drum((low[0] + 0.25, y + 0.88, z + s * (0.4 + k * 0.035)), (0, 0, s), [(0, r), (0.03, r)], BLACK, 32)
    mesh.rod((low[0] + 0.25, y + 0.88, low[2]), (low[0] + 0.25, y + 0.88, high[2]), 0.014, METAL, CHROME, 12)


def sauna(plan, low, high):
    """Wooden steps to sit on."""
    plan.boxes.append((low, high, "canopy"))
    y = low[1]
    count = 9
    for k in range(count):
        x0 = low[0] + (high[0] - low[0]) * k / count
        mesh.box((x0 + 0.012, y + 0.9, low[2]), (x0 + (high[0] - low[0]) / count - 0.012, high[1] - 0.15, high[2]), WOOD, (222, 184, 142), 0.008, 0.95)
    mesh.box((low[0], y, low[2] + 0.05), (high[0], y + 0.9, high[2]), WOOD, (190, 150, 112), 0.01, 0.95)


# ---------- Diesel generators ----------

ENGINE, MOTOR = (118, 140, 126), (204, 112, 46)


def diesel(plan, low, high, yaw=0, ceiling=TOP):
    """V engine with fourteen cylinders and its generator along x, up to the ceiling. low, high: the skid and the exhaust."""
    y, z, w = low[1], (low[2] + high[2]) / 2, (high[2] - low[2]) / 2
    flip = -1 if yaw else 1
    origin = np.array(((low[0] + high[0]) / 2, y, z))
    half = (high[0] - low[0]) / 2
    split = half - 2.15  # from here on to the end: the generator

    def at(a, up, out):
        return origin + (a * flip, up, out)

    def block(a0, u0, o0, a1, u1, o1, tint, bevel=0.03, material=METAL):
        p, q = at(a0, u0, o0), at(a1, u1, o1)
        mesh.box(np.minimum(p, q), np.maximum(p, q), material, tint, bevel)

    def solid(a0, u0, o0, a1, u1, o1):
        plan.hidden(at(a0, u0, o0), at(a1, u1, o1), "round")

    solid(-half, 0, -w, half, 0.36, w)
    solid(-half + 0.08, 0.3, -1.14, split, 1.22, 1.14)
    solid(-half + 0.3, 1.15, -1.3, split, 2.1, 1.3)
    solid(-half + 0.2, 2.05, -0.42, split, 2.72, 0.42)
    solid(split, 0.9, -1.13, half - 0.12, 1.82, 1.13)
    solid(split, 0.5, -0.84, half - 0.12, 2.18, 0.84)
    solid(split, 0.3, -0.5, half - 0.12, 2.5, 0.5)
    block(-half, 0, -w, half, 0.34, w, GRAPHITE, 0.02)
    block(-half + 0.25, 0.3, -1.08, split, 1.22, 1.08, ENGINE, 0.05)
    block(-half + 0.45, 1.2, -1.22, split - 0.1, 1.98, -0.44, shade(ENGINE, 0.92), 0.05)
    block(-half + 0.45, 1.2, 0.44, split - 0.1, 1.98, 1.22, shade(ENGINE, 0.92), 0.05)
    block(-half + 0.35, 1.2, -0.5, split, 1.72, 0.5, shade(ENGINE, 0.8), 0.03)
    axis = (flip, 0, 0)
    drum(at(-half + 0.75, 2.36, 0), axis, [(0, 0.12), (0.05, 0.27), (split + half - 1.0, 0.27), (split + half - 0.95, 0.12)], (176, 170, 158), 28)
    drum(at(split - 0.02, 1.36, 0), axis, [(0, 0.98), (0.05, 1.04), (0.2, 1.04), (0.22, 0.9), (0.3, 0.9), (0.34, 1.09), (0.44, 1.12), (1.8, 1.12), (1.92, 1.0), (2.02, 0.62), (2.1, 0.6)], MOTOR, 48)
    for a in (-half + 1.5, split - 0.55):
        drum(at(a, 2.3, 0), (0, 1, 0), [(0, 0.2), (0.33, 0.2), (0.34, 0.27), (0.42, 0.27), (0.43, 0.2), (ceiling - y - 2.3, 0.2)], (190, 184, 170), 24)

        plan.hidden(at(a - 0.26, 2.5, -0.26), (at(a + 0.26, 0, 0)[0], ceiling, z + 0.26), "canopy")

    with fine("diesel", origin, yaw):
        count = 7
        pitch = (split + half - 0.75) / count
        for s in (-1, 1):
            for i in range(count):
                a = -half + 0.55 + pitch * (i + 0.5)
                # Door of the crankcase with its bolts
                block(a - 0.2, 0.5, s * 1.07, a + 0.2, 1.06, s * 1.12, shade(ENGINE, 1.12), 0.035)
                for da in (-0.165, 0.165):
                    for up in (0.54, 0.78, 1.02):
                        mesh.lathe(at(a + da, up, s * 1.12), (0, 0, s), [(0, 0.018), (0.02, 0.018)], METAL, CHROME, 6, exact=True)
                drum(at(a, 0.78, s * 1.115), (0, 0, s), [(0, 0.1), (0.02, 0.1), (0.035, 0.07)], shade(ENGINE, 0.8), 20)
                # Head: cover with nuts, handles and the injector in the middle
                block(a - pitch * 0.44, 1.97, s * 0.5, a + pitch * 0.44, 2.12, s * 1.18, (150, 164, 152), 0.05)
                for da in (-0.17, 0.17):
                    mesh.lathe(at(a + da, 2.11, s * 0.84), (0, 1, 0), [(0, 0.035), (0.03, 0.035), (0.045, 0.02)], METAL, CHROME, 12)
                mesh.lathe(at(a, 2.1, s * 0.98), (0, 1, 0), [(0, 0.055), (0.05, 0.055), (0.07, 0.03), (0.11, 0.03)], METAL, BRASS, 12)
                # Side of the cylinder with the fuel pump below it
                block(a - 0.19, 1.36, s * 1.2, a + 0.19, 1.86, s * 1.26, shade(ENGINE, 0.78), 0.03)
                drum(at(a, 1.2, s * 1.2), (0, 1, 0), [(0, 0.07), (0.2, 0.07), (0.22, 0.045), (0.3, 0.045)], (170, 174, 172), 14)
                mesh.tube([at(a, 1.5, s * 1.2), at(a, 1.62, s * 1.33), at(a + 0.02, 2.0, s * 1.33), at(a + 0.02, 2.17, s * 1.2), at(a, 2.18, s * 0.98)], 0.013, METAL, CHROME, 8)
                drum(at(a, 1.545, s * 1.25), at(0, 0.68, s * 0.73) - at(0, 0, 0), [(0, 0.03), (0.03, 0.03), (0.045, 0.02)], BRASS, 12)
                # Exhaust elbow into the trunk
                mesh.tube([at(a, 1.98, s * 0.56), at(a, 2.3, s * 0.5), at(a, 2.36, s * 0.2)], 0.078, METAL, (168, 160, 146), 14)
                drum(at(a, 2.1, s * 0.545), (0, 1, 0), [(0, 0.11), (0.035, 0.11)], STEEL, 16)
            for up, out, r, tint in ((1.17, 1.3, 0.028, SCARLET), (1.27, 1.29, 0.02, BRASS), (0.42, 1.2, 0.045, (74, 110, 150)), (0.42, 1.32, 0.03, CHROME)):
                # Both ends turn into the engine
                mesh.tube([at(-half + 0.35, up, s * 1.0), at(-half + 0.35, up, s * out), at(split - 0.05, up, s * out), at(split - 0.05, up, s * 1.0)], r, METAL, tint, 14)
            # Rail one can hold on to and the step along the engine
            mesh.tube([at(-half + 0.1, 0.02, s * (w - 0.06)), at(-half + 0.1, 0.36, s * (w - 0.06)), at(half - 0.1, 0.36, s * (w - 0.06)), at(half - 0.1, 0.02, s * (w - 0.06))], 0.022, METAL, (214, 172, 48), 10)
            # Oil filters at the front
            for k in range(2):
                drum(at(-half + 0.28 + k * 0.0, 0.4 + k * 0.72, s * 1.2), (0, 1, 0), [(0, 0.06), (0.03, 0.1), (0.5, 0.1), (0.52, 0.12), (0.57, 0.12), (0.6, 0.05)], (182, 60, 44) if k else (196, 190, 172), 20)
        # Front: gear case, damper, turbocharger
        front_axis = (-flip, 0, 0)
        block(-half + 0.08, 0.5, -0.95, -half + 0.27, 1.95, 0.95, (150, 164, 152), 0.05)
        for out, up, r in ((0, 0.98, 0.34), (-0.6, 1.5, 0.2), (0.6, 1.5, 0.2)):
            c = at(-half + 0.09, up, out)
            drum(c, front_axis, [(0, r), (0.05, r), (0.055, r * 0.82), (0.1, r * 0.8), (0.11, r * 0.4), (0.13, r * 0.36)], (180, 184, 182), 32)
            bolts(c + np.array(front_axis) * 0.05, front_axis, r * 0.91, 10, 0.014)
        for s in (-1, 1):
            c = at(-half + 0.45, 2.3, s * 0.62)
            drum(c, (0, 0, s), [(-0.2, 0.2), (-0.12, 0.33), (0.08, 0.33), (0.16, 0.25), (0.18, 0.18), (0.3, 0.18), (0.31, 0.23), (0.34, 0.23), (0.35, 0.16), (0.3, 0.05)], (188, 192, 192), 32)
            bolts(c + (0, 0, s * 0.09), (0, 0, s), 0.29, 12, 0.014)
            mesh.tube([c + (0, 0.2, 0), at(-half + 0.45, 2.62, s * 0.62), at(-half + 0.75, 2.62, s * 0.3), at(-half + 0.95, 2.42, s * 0.1)], 0.1, METAL, (190, 184, 170), 18)
        for k, up in enumerate((1.72, 1.45)):
            for i in range(3):
                c = at(-half + 0.075, up, -0.24 + i * 0.24)
                drum(c, front_axis, [(0, 0.085), (0.03, 0.085)], CHROME, 24)
                drum(c, front_axis, [(0.0, 0.072), (0.034, 0.072)], IVORY, 24)
                mesh.beam(c + np.array(front_axis) * 0.036, c + np.array(front_axis) * 0.036 + (0, 0.05 * math.cos(i + k), 0.05 * math.sin(i + k)), 0.008, 0.004, METAL, SCARLET)
        # Generator: ribs, bolted flange, cooler on top and the box where the cables leave
        for k in range(9):
            drum(at(split + 0.6 + k * 0.135, 1.36, 0), axis, [(0, 1.1), (0.012, 1.14), (0.045, 1.14), (0.057, 1.1)], shade(MOTOR, 0.86), 48)
        bolts(at(split + 0.19, 1.36, 0), axis, 0.99, 24, 0.022)
        bolts(at(split + 1.92, 1.36, 0), axis, 0.88, 16, 0.022)
        end = at(split + 2.08, 1.36, 0)
        ring(end, axis, 0.44, 0.03)
        drum(end, axis, [(0, 0.3), (0.05, 0.28), (0.07, 0.1)], CHROME, 32)
        block(split + 0.7, 2.38, -0.5, split + 1.7, 2.6, 0.5, shade(MOTOR, 0.8), 0.03)
        for k in range(8):
            block(split + 0.76 + k * 0.115, 2.6, -0.42, split + 0.8 + k * 0.115, 2.625, 0.42, GRAPHITE, 0)
        for s in (-1, 1):
            block(split + 0.62, 0.3, s * 0.85, split + 1.75, 0.72, s * 1.2, shade(MOTOR, 0.7), 0.03)
            block(split + 0.85, 1.05, s * 1.05, split + 1.5, 1.62, s * 1.24, GRAPHITE, 0.03)
            for k in range(4):
                a = split + 0.95 + k * 0.15
                mesh.tube([at(a, 1.62, s * 1.17), at(a, 2.3, s * 1.2), at(a, 2.55, s * 1.12), at(a, 3.2, s * 1.12)], 0.03, METAL, BLACK, 12)


# ---------- Walls full of instruments ----------

CREAM, PALE = (204, 192, 156), (160, 174, 168)


def roof_above(plan, point):
    """Height of the ceiling above a place."""
    for h in np.arange(point[1] + 0.06, point[1] + 4, 0.05):
        for low, high, *_ in plan.boxes:
            if low[0] < point[0] < high[0] and low[2] < point[2] < high[2] and low[1] < h < high[1]:
                return float(low[1])
    return point[1] + 0.8


def panels(plan, low, high, side, tint=PALE):
    """Cabinets as high as a door side by side, their fronts full of dials, lamps and switches. side: where one looks at them from."""
    plan.boxes.append((low, high, "round"))
    face = front(low, high, side)
    deep, y, tall = (high - low)[face.axis], low[1], high[1] - low[1]
    a0, a1 = sorted((face.start, face.end))
    mesh.box(low, (high[0], y + 0.1, high[2]), METAL, BLACK, 0)
    count = max(1, round((a1 - a0) / 0.9))
    wide = (a1 - a0) / count
    turn = round(math.degrees(math.atan2(face.normal[0], face.normal[2])))
    for i in range(count):
        a = a0 + (i + 0.5) * wide
        face.box(a - wide / 2 + 0.006, y + 0.08, a + wide / 2 - 0.006, high[1], -deep, -0.035, METAL, tint, 0.014, 0.95)
        kind = (i * 2 + round(abs(a0))) % 3
        with fine(f"panel_{kind}_{tint[0]}", face.point(a, y, 0), turn):
            instruments(face, a, y, tall, 0.38, kind, tint)
    # Duct above the row that takes up the cables, with one shaft through the ceiling
    top, back = high[1] + 0.2, -min(deep, 0.42) + 0.06
    roof = roof_above(plan, face.point((a0 + a1) / 2, high[1], -0.2))
    grey = shade(tint, 0.86)
    face.box(a0 + 0.02, top, a1 - 0.02, top + 0.16, back, -0.09, METAL, grey, 0.008, 0.95)
    for i in range(count + 1):
        a = min(max(a0 + i * wide, a0 + 0.05), a1 - 0.05)
        face.box(a - 0.03, top - 0.008, a + 0.03, top + 0.168, back - 0.008, -0.082, METAL, shade(grey, 0.85), 0)
        if roof - top > 0.2:
            face.box(a - 0.012, top + 0.16, a + 0.012, roof, -0.2, -0.176, METAL, STEEL, 0)
    face.box(a1 - 0.42, top + 0.15, a1 - 0.12, roof, back + 0.02, -0.11, METAL, grey, 0.008)
    face.box(a1 - 0.46, roof - 0.03, a1 - 0.08, roof, back - 0.02, -0.07, METAL, shade(grey, 0.85), 0)
    ends = face.point(a0, top - 0.02, back - 0.02), face.point(a1, roof, -0.07)
    plan.hidden(np.minimum(*ends), np.maximum(*ends), "canopy")


def dial(face, a, y, r, turn, out=-0.02):
    gauge(face.point(a, y, out), face.normal, np.array((0, 1.0, 0)), r, turn)


def gauge(c, normal, up, r, turn, face=None):
    """Round instrument with a dark rim, a scale with numbers and a red hand. face: name of its picture, see instrument_sheet."""
    sides = 32 if r < 0.1 else 48
    drum(c, normal, [(0, r + 0.014), (0.022, r + 0.014), (0.026, r), (0.012, r)], (44, 46, 48), sides, True)
    face = face or f"dial{round(abs(turn) + r * 1000) % len(instrument_sheet.DIALS)}"
    disc(c + normal * 0.014, normal, up, r, face)
    right = np.cross(up, normal)
    b = math.radians(turn)
    d = up * math.cos(b) + right * math.sin(b)
    mesh.beam(c + normal * 0.018 - d * r * 0.2, c + normal * 0.018 + d * r * 0.8, r * 0.05, 0.002, METAL, SCARLET if face != "compass" else IVORY)
    mesh.lathe(c + normal * 0.014, normal, [(0, r * 0.13), (0.008, r * 0.13)], METAL, BLACK, 12, exact=True)


def instruments(face, a, y, tall, half, kind, tint):
    """Front of one cabinet, 2 m of dials, switches, lamps and a small screen, with the cables that leave at the top."""
    rng = np.random.default_rng(41 + kind)
    skip = shade(tint, 1.1)

    def plate(a0, y0, a1, y1, tone, out=-0.02):
        face.box(a0, y0, a1, y1, -0.045, out, METAL, tone, 0.008)
        for x in (a0 + 0.018, a1 - 0.018):
            for h in (y0 + 0.018, y1 - 0.018):
                mesh.lathe(face.point(x, h, out), face.normal, [(0, 0.007), (0.004, 0.006)], METAL, CHROME, 6, exact=True)

    def switches(y0, rows, columns):
        for r in range(rows):
            for k in range(columns):
                x, h = a + (k + 0.5 - columns / 2) * 2 * half * 0.9 / columns, y0 + r * 0.075
                pick = rng.random()
                if pick < 0.3:
                    mesh.lathe(face.point(x, h, -0.02), face.normal, [(0, 0.02), (0.02, 0.018), (0.024, 0.012)], METAL, BLACK, 14)
                    face.box(x - 0.003, h, x + 0.003, h + 0.016, 0.0, 0.006, METAL, IVORY, 0)
                elif pick < 0.62:
                    face.box(x - 0.013, h - 0.013, x + 0.013, h + 0.013, -0.02, -0.006, ("led", "lamp_red", "lamp_warm", METAL)[int(rng.integers(4))], IVORY, 0)
                else:
                    mesh.lathe(face.point(x, h, -0.02), face.normal, [(0, 0.012), (0.006, 0.012)], METAL, CHROME, 10, exact=True)
                    p = face.point(x, h, -0.014)
                    mesh.rod(p, p + face.normal * 0.026 + np.array((0, 0.014 if rng.random() < 0.6 else -0.014, 0)), 0.005, METAL, CHROME, 8)
                face.box(x - 0.018, h + 0.027, x + 0.018, h + 0.035, -0.02, -0.018, METAL, BLACK if tint[0] > 180 else IVORY, 0)

    # Lower door with a grille and a handle
    plate(a - half, y + 0.14, a + half, y + 0.84, skip)
    for k in range(7):
        face.box(a - half * 0.7, y + 0.2 + k * 0.034, a + half * 0.7, y + 0.215 + k * 0.034, -0.02, -0.008, METAL, shade(tint, 0.62), 0)
    face.tube([(a + half * 0.72, y + 0.56, -0.02), (a + half * 0.72, y + 0.57, 0.02), (a + half * 0.72, y + 0.71, 0.02), (a + half * 0.72, y + 0.72, -0.02)], 0.009, CHROME, sides=8)
    if kind == 0:
        plate(a - half, y + 0.88, a + half, y + 1.2, shade(tint, 0.9))
        switches(y + 0.94, 3, 8)
        plate(a - half, y + 1.23, a + half, y + tall - 0.05, skip)
        for r, (h, size) in enumerate(((1.42, 0.12), (1.78, 0.12))):
            for k in range(2):
                dial(face, a + (k - 0.5) * half * 1.0, y + h, size, -110 + 53 * (r * 2 + k))
        for k in range(4):
            dial(face, a + (k - 1.5) * half * 0.48, y + tall - 0.2, 0.055, -90 + 60 * k)
    elif kind == 1:
        plate(a - half, y + 0.88, a + half, y + 1.12, shade(tint, 0.9))
        switches(y + 0.94, 2, 9)
        plate(a - half, y + 1.15, a + half * 0.1, y + 1.62, GRAPHITE)
        ends = (a - half * 0.9, a)[::face.way]
        shown([face.point(x, h, -0.012) for x, h in ((ends[0], y + 1.21), (ends[1], y + 1.21), (ends[1], y + 1.57), (ends[0], y + 1.57))], face.normal, "list" if tint == CREAM else "graph")
        plate(a + half * 0.14, y + 1.15, a + half, y + 1.62, skip)
        for k in range(2):
            dial(face, a + half * 0.57, y + 1.27 + k * 0.22, 0.085, 40 - 90 * k)
        plate(a - half, y + 1.65, a + half, y + tall - 0.05, skip)
        for r in range(2):
            for k in range(4):
                dial(face, a + (k - 1.5) * half * 0.48, y + 1.78 + r * 0.2, 0.068, -120 + 37 * (k + r * 3))
    else:
        for k in range(2):
            x0, x1 = (a - half, a - 0.012) if k == 0 else (a + 0.012, a + half)
            plate(x0, y + 0.88, x1, y + 1.5, skip if k else shade(tint, 0.9))
            c = face.point((x0 + x1) / 2, y + 1.32, -0.02)
            ring(c + face.normal * 0.035, face.normal, 0.075, 0.011, BLACK if k else SCARLET)
            mesh.rod(c, c + face.normal * 0.05, 0.016, METAL, CHROME, 12)
            for d in (np.array((0, 0.075, 0)), face.right * 0.075):
                mesh.rod(c + face.normal * 0.035 - d, c + face.normal * 0.035 + d, 0.007, METAL, CHROME, 8)
        switches(y + 0.95, 3, 8)
        plate(a - half, y + 1.53, a + half, y + tall - 0.05, skip)
        dial(face, a - half * 0.45, y + 1.84, 0.17, 65)
        for r in range(3):
            for k in range(2):
                dial(face, a + half * (0.28 + 0.42 * k), y + 1.66 + r * 0.17, 0.058, -100 + 40 * (r * 2 + k))
    for k in range(4):
        x = a + (k - 1.5) * 0.09
        face.tube([(x, y + tall - 0.04, -0.17), (x + (k - 1.5) * 0.02, y + tall + 0.1, -0.18), (x + (k - 1.5) * 0.04, y + tall + 0.23, -0.2)], 0.02, (BLACK, GRAPHITE, (120, 118, 108), BLACK)[k], sides=10)
        for p, up in ((face.point(x, y + tall, -0.17), 1), (face.point(x + (k - 1.5) * 0.04, y + tall + 0.2, -0.195), -1)):
            drum(p, (0, up, 0), [(0, 0.034), (0.018, 0.034), (0.018, 0.028), (0.04, 0.026), (0.044, 0.02)], CHROME, 14)
