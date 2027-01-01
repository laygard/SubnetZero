"""Plans a map: collision boxes, walls with openings, stairs and ground on several levels, together with what they look like.

A script describes a map once. From that come the map file and its model, so the two always fit together.
The walk check at the end calculates ways like the bots of the game do (src/Core/NavGrid.cs).
"""
import heapq
import json
import math
import os
import re

import numpy as np

import decals
import leaf_sheet
import map_kit as kit
import plants
import scenery
from map_kit import mesh

CELL, HALF, TALL = 0.5, 0.4, 1.8
RUN = 5.5  # meters per second
# Rows of the pictures of far trees: first those with leaves, then those with needles
LEAFY, CONIFERS, CYPRESS = 2, 2, 4
OLIVE = 0.78


def forest(trees):
    """Trees far away as rows of numbers: x, y, z, size, kind, yaw, number of the tint. Kinds are the rows of the sheet of photo_far_trees.py."""
    chosen, rows = [], []
    for x, y, z, size, conifer, tint in trees:
        own = plants.own_numbers(x, z, 10)
        # Pines are slender and grow far above the trees with leaves.
        size *= 1.6 if conifer is True else 1
        kind = CYPRESS if conifer == "cypress" else LEAFY + int(own.integers(0, CONIFERS)) if conifer else int(own.integers(0, LEAFY))
        # Olives have silver leaves. As bright as the others they would be as pale as the hill behind them.
        tint = tuple(round(v * (OLIVE if kind == 1 else 1)) for v in tint)
        chosen.append(tint)
        rows.append([round(float(x), 1), round(float(y), 1), round(float(z), 1), round(float(size), 1), kind, int(own.integers(0, 360))])
    tints = sorted(set(chosen))
    rows = [json.dumps([*row, tints.index(tint)]) for row, tint in zip(rows, chosen)]
    lines = ",\n".join("    " + ", ".join(rows[i:i + 6]) for i in range(0, len(rows), 6))
    names = json.dumps(["#%02x%02x%02x" % tint for tint in tints])
    return f'  "forest": {{"look": "base:far_trees", "tints": {names}, "trees": [\n{lines}\n  ]}}'


def put_forest(path):
    """For maps whose file is written by hand: puts the trees into it, in place of the old ones."""
    with open(path, encoding="utf-8") as file:
        text = file.read()
    text = re.sub(r'^  "forest": \{.*?^  \]\},\n', "", text, flags=re.MULTILINE | re.DOTALL)
    text = text.replace('  "boxes": [', forest(plants.FOREST) + ',\n  "boxes": [', 1)
    json.loads(text)
    with open(path, "w", encoding="utf-8", newline="\n") as file:
        file.write(text)


class Plan:
    def __init__(self, name, half_x, half_z, top):
        """The area goes from -half to +half. top: height of the invisible border, out of reach from every roof."""
        self.name, self.size, self.top = name, (half_x, half_z), top
        self.boxes, self.zones, self.spawns, self.labels, self.places = [], [], [], [], []
        self.levels, self.bodies = [], []
        self.openings = []
        # Pictures and materials that only this map needs, see scars.py
        self.pictures, self.materials = [], {}
        # Heights of the storeys, for a radar that shows one at a time
        self.floors = None
        self.crawlways = False
        # Middle of every button for the red alarm
        self.alarm_buttons = []
        # Rising water, see docs/MODS.md
        self.water = None

    # ---------- Collision with a body ----------

    def hidden(self, low, high, kind="base:wall"):
        """Only collision. The body has to come from somewhere else."""
        low, high = np.minimum(low, high).astype(float), np.maximum(low, high).astype(float)
        self.boxes.append((low, high, kind))
        return low, high

    def solid(self, low, high, material, tint=(255, 255, 255), bevel=0.012, step=0.95, kind=None, skip=()):
        low, high = self.hidden(low, high, kind or material)
        mesh.box(low, high, material, tint, bevel, step, skip)
        self.bodies.append((low, high, material, tint))
        return low, high

    def joints(self, inset=0.1):
        """Closes the joints between bodies that touch. Their rounded edges leave a groove there, and the uneven surfaces that
        map_finish.py makes can turn it into a slit to the sky. A small box deep inside reaches from one body into the other."""
        count = 0
        for i, (low, high, material, tint) in enumerate(self.bodies):
            for other_low, other_high, _, _ in self.bodies[i + 1:]:
                a, b = np.maximum(low, other_low), np.minimum(high, other_high)
                touching = np.flatnonzero(np.abs(b - a) < 0.02)
                if len(touching) != 1:
                    continue
                axis = touching[0]
                a, b = a + inset, b - inset
                a[axis], b[axis] = a[axis] - 2 * inset, b[axis] + 2 * inset
                if (b - a > 0.02).all():
                    mesh.box(a, b, material, tint, 0, None, (f"-{'xyz'[axis]}", f"+{'xyz'[axis]}"))
                    kit.keep(hidden=True)
                    count += 1
        print(f"   {count} joints between bodies closed")

    def border(self):
        """Invisible walls around everything, up to the top."""
        (x, z), deep = self.size, 3.0
        for low, high in (((-x - 1, -deep, -z - 1), (-x, self.top, z + 1)), ((x, -deep, -z - 1), (x + 1, self.top, z + 1)),
                          ((-x, -deep, -z - 1), (x, self.top, -z)), ((-x, -deep, z), (x, self.top, z + 1))):
            self.boxes.append((np.array(low, dtype=float), np.array(high, dtype=float), "border"))

    def ground(self, regions, thick=1.0, step=0.95, grid=0.0):
        """Ground on different levels: (x0, z0, x1, z1, y, material, tint). Later regions replace earlier ones.

        Upright sides between two levels get the material given as eighth value of the higher region.
        """
        self.levels = regions
        xs = sorted({v for r in regions for v in (r[0], r[2])})
        zs = sorted({v for r in regions for v in (r[1], r[3])})
        owner = {}
        for i in range(len(xs) - 1):
            for j in range(len(zs) - 1):
                x, z = (xs[i] + xs[i + 1]) / 2, (zs[j] + zs[j + 1]) / 2
                for number, r in enumerate(regions):
                    if r[0] < x < r[2] and r[1] < z < r[3]:
                        owner[i, j] = number
        # The same region may be cut into pieces. Every piece grows to a rectangle that is as large as possible.
        free = dict(owner)
        while free:
            i, j = min(free, key=lambda key: (key[1], key[0]))
            number, i1, j1 = free[i, j], i, j
            while free.get((i1 + 1, j)) == number:
                i1 += 1
            while all(free.get((k, j1 + 1)) == number for k in range(i, i1 + 1)):
                j1 += 1
            for a in range(i, i1 + 1):
                for b in range(j, j1 + 1):
                    del free[a, b]
            x0, x1, z0, z1 = xs[i], xs[i1 + 1], zs[j], zs[j1 + 1]
            y = regions[number][4]
            lowest = min(r[4] for r in regions)
            self.boxes.append((np.array((x0, lowest - thick, z0)), np.array((x1, y, z1)), "ground"))
            # Seen through the hairlines between the pieces above it, where the sky would shine through otherwise.
            mesh.sheet((x0, y - 0.04, z1), (1, 0, 0), (0, 0, -1), x1 - x0, z1 - z0, regions[number][5], regions[number][6])
            kit.keep(hidden=True)
        for (i, j), number in owner.items():
            r = regions[number]
            x0, x1, z0, z1, y = xs[i], xs[i + 1], zs[j], zs[j + 1], r[4]
            mesh.sheet((x0, y, z1), (1, 0, 0), (0, 0, -1), x1 - x0, z1 - z0, r[5], r[6], step)
            side = r[7] if len(r) > 7 else (kit.CONCRETE, (232, 228, 220))
            for di, dj, start, right in ((1, 0, (x1, z1), (0, 0, -1)), (-1, 0, (x0, z0), (0, 0, 1)), (0, 1, (x0, z1), (1, 0, 0)), (0, -1, (x1, z0), (-1, 0, 0))):
                other = owner.get((i + di, j + dj))
                below = regions[other][4] if other is not None else y
                if below < y - 0.001:
                    mesh.sheet((start[0], below, start[1]), right, (0, 1, 0), z1 - z0 if di else x1 - x0, y - below, side[0], side[1], step)

    def height(self, x, z):
        result = np.full(np.shape(x), min(r[4] for r in self.levels), dtype=float)
        for r in self.levels:
            result = np.where((x >= r[0]) & (x <= r[2]) & (z >= r[1]) & (z <= r[3]), r[4], result)
        return result

    def wall(self, x0, z0, x1, z1, y0, y1, material, tint=(255, 255, 255), openings=(), bevel=0.012, step=0.95):
        """Wall between two corners of its footprint. openings: (from, to, bottom, top) along its longer side, heights from y0.
        They may stand above each other, such as a window above a door."""
        axis = 0 if x1 - x0 > z1 - z0 else 2
        a0, a1 = (x0, x1) if axis == 0 else (z0, z1)
        # Cut edges would show as grooves between the parts.
        bevel = 0 if openings else bevel

        def part(p, q, low, high):
            if q - p < 0.01 or high - low < 0.01:
                return
            corners = ((p, low, z0), (q, high, z1)) if axis == 0 else ((x0, low, p), (x1, high, q))
            if not openings:
                self.solid(*corners, material, tint, bevel, step)
                return
            self.bodies.append((*self.hidden(*corners, material), material, tint))

        # Cut at the sides of all openings, so that above and below each piece there is the same everywhere.
        cuts = sorted({a0, a1, *(min(max(v, a0), a1) for o in openings for v in o[:2])})
        place = a0
        for start, end in zip(cuts, cuts[1:]):
            free = sorted((bottom, top) for p, q, bottom, top in openings if p < end - 1e-6 and q > start + 1e-6)
            if not free:
                continue
            part(place, start, y0, y1)
            level = y0
            for bottom, top in free:
                part(start, end, level, y0 + bottom)
                level = max(level, y0 + top)
            part(start, end, level, y1)
            place = end
        part(place, a1, y0, y1)
        if openings:
            self.wall_body(axis, cuts, (z0, z1) if axis == 0 else (x0, x1), y0, y1, material, tint, openings, step)
        for start, end, bottom, top in openings:
            low, high = (y0 + bottom, y0 + top)
            self.openings.append((((start, low, z0), (end, high, z1)) if axis == 0 else ((x0, low, start), (x1, high, end))))

    def wall_body(self, axis, cuts, across, y0, y1, material, tint, openings, step):
        """What one sees of a wall with openings. It is cut at the height of every opening from one end to the other, so that neighbours
        share all their corners. Otherwise warp() moves them apart and a thin dark line runs over the wall."""
        rows = sorted({y0, y1, *(min(max(y0 + v, y0), y1) for o in openings for v in o[2:4])})
        cuts, rows = [v for i, v in enumerate(cuts) if i == 0 or v - cuts[i - 1] > 1e-6], [v for i, v in enumerate(rows) if i == 0 or v - rows[i - 1] > 1e-6]

        def full(i, k):
            if not (0 <= i < len(cuts) - 1 and 0 <= k < len(rows) - 1):
                return False
            a, y = (cuts[i] + cuts[i + 1]) / 2, (rows[k] + rows[k + 1]) / 2 - y0
            return not any(p < a < q and bottom < y < top for p, q, bottom, top in openings)

        name = "xyz"[axis]
        for i in range(len(cuts) - 1):
            for k in range(len(rows) - 1):
                if full(i, k):
                    skip = [side for side, there in ((f"-{name}", full(i - 1, k)), (f"+{name}", full(i + 1, k)), ("-y", full(i, k - 1)), ("+y", full(i, k + 1))) if there]
                    low, high = ((cuts[i], rows[k], across[0]), (cuts[i + 1], rows[k + 1], across[1])) if axis == 0 else ((across[0], rows[k], cuts[i]), (across[1], rows[k + 1], cuts[i + 1]))
                    mesh.box(low, high, material, tint, 0, step, skip)
                    mesh.pieces[-1]["fine"] = True

    def check_openings(self):
        """Stops the build if a wall stands in a doorway."""
        for low, high in self.openings:
            low, high = np.array(low, dtype=float), np.array(high, dtype=float)
            along = 0 if high[0] - low[0] > high[2] - low[2] else 2
            if high[1] - low[1] < 1.8 or high[along] - low[along] < 0.7:
                continue
            low[along], high[along] = low[along] + 0.25, high[along] - 0.25
            low[1], high[1] = low[1] + 0.75, low[1] + 1.6
            for box_low, box_high, kind in self.boxes:
                tall = box_high[1] - box_low[1] > 1.5 and kind not in ("border", "ground", "stairs", "canopy")
                if tall and (box_low < high - 0.02).all() and (box_high > low + 0.02).all():
                    raise ValueError(f"{self.name}: {kind} from {box_low.round(2)} to {box_high.round(2)} stands in the doorway at {low.round(2)}")

    def stairs(self, x0, z0, x1, z1, bottom, top, towards, material, tint=(255, 255, 255), nose=None, rise=0.2):
        """Flight of steps that goes up towards "+x", "-x", "+z" or "-z". The last step is level with the top."""
        count = max(1, math.ceil((top - bottom) / rise - 0.001))
        axis, sign = {"x": 0, "z": 2}[towards[1]], 1 if towards[0] == "+" else -1
        a0, a1 = (x0, x1) if axis == 0 else (z0, z1)
        run = (a1 - a0) / count
        for i in range(count):
            y = bottom + (top - bottom) * (i + 1) / count
            # Every step reaches to the end, so there is nothing hollow below.
            p, q = (a0 + run * i, a1) if sign > 0 else (a0, a1 - run * i)
            low, high = ((p, bottom - 0.05, z0), (q, y, z1)) if axis == 0 else ((x0, bottom - 0.05, p), (x1, y, q))
            self.boxes.append((np.array(low, dtype=float), np.array(high, dtype=float), "stairs"))
            # Only the visible part of the step
            p, q = (a0 + run * i, a0 + run * (i + 1)) if sign > 0 else (a1 - run * (i + 1), a1 - run * i)
            low, high = ((p, bottom, z0), (q, y, z1)) if axis == 0 else ((x0, bottom, p), (x1, y, q))
            mesh.box(low, high, material, kit.shade(tint, kit.random.uniform(0.94, 1.0)), 0.015, 0.95, ("-y",))
            if nose:
                edge = p if sign > 0 else q
                low, high = ((edge, y - 0.04, z0 + 0.02), (edge + sign * 0.06, y + 0.004, z1 - 0.02)) if axis == 0 else ((x0 + 0.02, y - 0.04, edge), (x1 - 0.02, y + 0.004, edge + sign * 0.06))
                mesh.box(np.minimum(low, high), np.maximum(low, high), kit.METAL, nose, 0)

    # ---------- Marks for the game ----------

    def zone(self, name, center, size):
        self.zones.append({"name": name, "center": list(center), "size": list(size)})

    def spawn(self, x, z, yaw, group=None, y=None):
        y = float(self.height(np.array(x), np.array(z))) if y is None else y
        self.spawns.append({"position": [round(x, 2), round(y, 2), round(z, 2)], "yaw": yaw, **({"group": group} if group else {})})

    def decor(self, x, y, z, yaw, *kinds):
        """Good place for something loose, against a wall if yaw looks away from one."""
        self.places.append({"position": [round(x, 2), round(y, 2), round(z, 2)], "yaw": yaw, "fits": list(kinds)})

    def is_free(self, place):
        """Whether something small stands on solid ground there, not in a wall and not on a starting point."""
        x, y, z = place["position"]
        room = 0.2 if {"bottle", "mug"} & set(place["fits"]) else 0.25
        stands = any(low[0] <= x <= high[0] and low[2] <= z <= high[2] and abs(high[1] - y) < 0.09 for low, high, _ in self.boxes)
        blocked = any(low[0] < x + room and high[0] > x - room and low[2] < z + room and high[2] > z - room and low[1] < y + 0.3 and high[1] > y + 0.06 for low, high, _ in self.boxes)
        start = any(math.hypot(x - s["position"][0], z - s["position"][2]) < 0.8 and abs(y - s["position"][1]) < 1 for s in self.spawns)
        return stands and not blocked and not start

    # ---------- Files ----------

    def text(self):
        def number(value):
            return f"{round(float(value), 3):g}"

        def vector(values):
            return "[" + ", ".join(number(v) for v in values) + "]"

        known = {"border": "base:wall", "ground": "base:concrete", "stairs": "base:concrete", "bench": "base:crate", "canopy": "base:cover", "round": "base:metal", "rim": "base:concrete"}
        boxes = [f'    {{"center": {vector((low + high) / 2)}, "size": {vector(high - low)}, "material": "{known.get(kind, kind)}", "visible": false}}' for low, high, kind in self.boxes]
        spawns = [f'    {{"position": {vector(s["position"])}, "yaw": {s["yaw"]}' + (f', "group": "{s["group"]}"' if "group" in s else "") + "}" for s in self.spawns]
        zones = [f'    {{"name": "{z["name"]}", "center": {vector(z["center"])}, "size": {vector(z["size"])}}}' for z in self.zones]
        parts = [f'  "id": "base:{self.name}"', f'  "nameKey": "map.{self.name}"', f'  "model": "assets/maps/{self.name}.glb"']
        if self.floors:
            parts.append(f'  "floors": {json.dumps(self.floors)}')
        if self.crawlways:
            parts.append('  "crawlways": true')
        if self.alarm_buttons:
            parts.append(f'  "alarmButtons": {json.dumps(self.alarm_buttons)}')
        if self.water:
            parts.append(f'  "water": {json.dumps(self.water)}')
        for key, rows in (("boxes", boxes), ("spawns", spawns), ("zones", zones)):
            parts.append(f'  "{key}": [\n' + ",\n".join(rows) + "\n  ]" if rows else f'  "{key}": []')
        return "{\n" + ",\n".join(parts) + "\n}\n"

    def save(self, path):
        """Writes the map file. The light, the looks, the breakable walls and the decoration belong to others and stay as they are."""
        kept = {}
        if os.path.exists(path):
            with open(path, encoding="utf-8") as file:
                old = file.read()
            light = re.search(r'^  "light": \{.*?\},?$', old, re.MULTILINE | re.DOTALL)
            looks = re.search(r'^  "looks": \{.*?\},?$', old, re.MULTILINE | re.DOTALL)
            overlays = re.search(r'^  "overlays": \[\n.*?^  \]', old, re.MULTILINE | re.DOTALL)
            details = re.search(r'^  "details": \[\n.*?^  \]', old, re.MULTILINE | re.DOTALL)
            pools = re.search(r'^  "pools": \[\n.*?^  \]', old, re.MULTILINE | re.DOTALL)
            decor = re.search(r'^  "decor": \[\n.*?^  \]', old, re.MULTILINE | re.DOTALL)
            breaches = re.search(r'^  "breaches": \[\n.*?^  \],?$', old, re.MULTILINE | re.DOTALL)
            scene = re.search(r'^  "scenery": \[\n.*?^  \],$', old, re.MULTILINE | re.DOTALL)
            kept = {"scenery": scene and scene.group(0), "breaches": breaches and breaches.group(0).rstrip(","), "light": light and light.group(0).rstrip(","), "looks": looks and looks.group(0).rstrip(","), "overlays": overlays and overlays.group(0), "details": details and details.group(0), "pools": pools and pools.group(0), "decor": decor and decor.group(0)}
            # Written anew by things.py. Until then those from before are better than none.
            woods = re.search(r'^  "forest": \{.*?^  \]\}', old, re.MULTILINE | re.DOTALL)
            things = re.search(r'^  "things": \[\n.*?^  \],?$', old, re.MULTILINE | re.DOTALL)
            kept |= {"forest": woods and woods.group(0), "things": things and things.group(0).rstrip(",")}
        text = self.text()
        if plants.FOREST or kept.get("forest"):
            text = text.replace('  "boxes": [', (forest(plants.FOREST) if plants.FOREST else kept["forest"]) + ',\n  "boxes": [', 1)
        if plants.FOREST and kept.get("forest"):
            print("   the woods on the hills are gone, run wild_woods.py")
        # The one that is put in last stands first.
        if kept.get("details"):
            text = text.replace('  "boxes": [', kept["details"] + ',\n  "boxes": [', 1)
        if kept.get("overlays"):
            text = text.replace('  "boxes": [', kept["overlays"] + ',\n  "boxes": [', 1)
        if kept.get("looks"):
            text = text.replace(f'"assets/maps/{self.name}.glb",\n', f'"assets/maps/{self.name}.glb",\n{kept["looks"]},\n')
        if kept.get("light"):
            text = text.replace(f'"assets/maps/{self.name}.glb",\n', f'"assets/maps/{self.name}.glb",\n{kept["light"]},\n')
        if kept.get("things"):
            text = text.replace('\n  "spawns": [', f'\n{kept["things"]},\n  "spawns": [', 1)
        if kept.get("breaches"):
            text = text.replace('\n  "spawns": [', f'\n{kept["breaches"]},\n  "spawns": [', 1)
        if kept.get("scenery"):
            text = text.replace('\n  "spawns": [', f'\n{kept["scenery"]}\n  "spawns": [', 1)
        if kept.get("pools"):
            text = text.removesuffix("\n}\n") + ",\n" + kept["pools"] + "\n}\n"
        if kept.get("decor"):
            text = text.removesuffix("\n}\n") + ",\n" + kept["decor"] + "\n}\n"
        json.loads(text)
        with open(path, "w", encoding="utf-8", newline="\n") as file:
            file.write(text)

    def finish(self, folder, samples=0, glb=True, **options):
        """folder: mods/base. Writes the map, checks the ways and builds the model. options: see map_finish.complete."""
        here = os.path.dirname(os.path.abspath(__file__))
        path = os.path.join(folder, "maps", f"{self.name}.json")
        self.check_openings()
        self.save(path)
        walk = Walk(self)
        walk.report()
        if self.places:
            before = len(self.places)
            self.places = [p for p in self.places if self.is_free(p)]
            print(f"   {len(self.places)} places for decoration, {before - len(self.places)} left out because something stands there")
            os.makedirs(os.path.join(here, "decor_places"), exist_ok=True)
            with open(os.path.join(here, "decor_places", f"{self.name}.json"), "w", encoding="utf-8") as file:
                file.write('{\n  "map": "base:' + self.name + '",\n  "places": [\n' + ",\n".join("    " + json.dumps(p) for p in self.places) + "\n  ]\n}\n")
        if not glb:
            return
        scenery.save(path)
        import bpy  # noqa: F401
        solid = [box for box in self.boxes if box[2] not in ("border", "ground", "stairs")]
        lowest = [box for box in self.boxes if box[2] in ("ground", "stairs")]
        check_body(solid, lowest, self)
        import map_finish
        with open(path, encoding="utf-8") as file:
            things = json.load(file).get("things", [])
        map_finish.complete(self.boxes, samples, things=things, **options)
        kit.split_groups(self.size)
        target = os.path.join(folder, "assets", "maps", f"{self.name}.glb")
        mesh.write(target, {**kit.materials(), **self.materials}, pictures() + self.pictures)
        import rounder
        rounder.finish_map(target)
        print(target, mesh.triangle_count(), "triangles,", round(os.path.getsize(target) / 1e6, 1), "MB,", len({p["material"] for p in mesh.pieces}), "materials,", len(self.boxes), "boxes")


def pictures():
    """All sheets of the maps, in the order in which the materials of map_kit count them."""
    return [*zip(decals.sheets(), ("png", "jpeg", "png", "jpeg")), (leaf_sheet.leaves(), "png"), *zip(decals.wear_sheet(), ("png", "jpeg"))]


def check_body(solid, ground, plan):
    """Compares the model with the collision, see kit.check."""
    kit.check(solid + ground, plan.size, plan.height)


class Walk:
    """Where somebody can stand and walk, on the same grid as the bots."""

    def __init__(self, plan):
        self.plan = plan
        lows, highs = np.array([b[0] for b in plan.boxes]), np.array([b[1] for b in plan.boxes])
        (hx, hz) = plan.size
        xs, zs = np.arange(math.ceil(-hx / CELL), math.floor(hx / CELL) + 1), np.arange(math.ceil(-hz / CELL), math.floor(hz / CELL) + 1)
        self.cells, self.nodes = {}, []
        self.lows, self.highs = lows, highs
        for x in xs:
            for z in zs:
                px, pz = x * CELL, z * CELL
                near = (lows[:, 0] < px + HALF) & (highs[:, 0] > px - HALF) & (lows[:, 2] < pz + HALF) & (highs[:, 2] > pz - HALF)
                tops = sorted(set(np.round(highs[near][:, 1], 4)))
                for y in tops:
                    if not (near & (lows[:, 1] < y + 0.01 + TALL) & (highs[:, 1] > y + 0.01)).any():
                        self.cells.setdefault((x, z), []).append(len(self.nodes))
                        self.nodes.append((px, y, pz))
        self.links = [self._links(i) for i in range(len(self.nodes))]

    def _links(self, node):
        x, y, z = self.nodes[node]
        i, j = round(x / CELL), round(z / CELL)

        def level(a, b):
            return any(abs(self.nodes[n][1] - y) < 0.55 for n in self.cells.get((a, b), ()))

        around = [(1, 0), (-1, 0), (0, 1), (0, -1), (1, 1), (1, -1), (-1, 1), (-1, -1)]
        narrow = 0.6 if sum(level(i + a, j + b) for a, b in around) < 8 else 0
        result = []
        for a, b in around:
            diagonal = a and b
            if diagonal and not (level(i + a, j) and level(i, j + b)):
                continue
            for n in self.cells.get((i + a, j + b), ()):
                climb = self.nodes[n][1] - y
                if climb > 0.95 or climb < -3 or (diagonal and abs(climb) > 0.3):
                    continue
                if abs(climb) > 0.55:
                    # The ceiling of the storey below may lie in between.
                    px, low, pz = self.nodes[n] if climb < 0 else self.nodes[node]
                    top = max(y, self.nodes[n][1]) + 1.2
                    if ((self.lows < (px + HALF, top, pz + HALF)) & (self.highs > (px - HALF, low + 0.01, pz - HALF))).all(1).any():
                        continue
                length = CELL * (1.4142 if diagonal else 1)
                result.append((n, length * (1 + narrow) + (3 if climb > 0.55 else abs(climb)), length, climb))
        return result

    def nearest(self, x, y, z):
        return min(range(len(self.nodes)), key=lambda n: (self.nodes[n][0] - x) ** 2 + (self.nodes[n][2] - z) ** 2 + 9 * (self.nodes[n][1] - y) ** 2)

    def flood(self, start, walk_only=False):
        """Shortest way in meters to every place."""
        best, queue = {start: 0.0}, [(0.0, start)]
        while queue:
            far, node = heapq.heappop(queue)
            if far > best[node]:
                continue
            for n, _, length, climb in self.links[node]:
                if walk_only and climb > 0.55:
                    continue
                if far + length < best.get(n, 1e9) - 1e-6:
                    best[n] = far + length
                    heapq.heappush(queue, (best[n], n))
        return best

    def report(self):
        plan = self.plan
        starts = [self.nearest(*s["position"]) for s in plan.spawns]
        reached = self.flood(starts[0], True)
        problems = [f"spawn {plan.spawns[i]['position']} cannot walk to the others" for i, n in enumerate(starts) if n not in reached]
        for i, n in enumerate(starts):
            if math.dist(self.nodes[n], plan.spawns[i]["position"]) > 0.6:
                problems.append(f"spawn {plan.spawns[i]['position']} is not free")
        lonely = {}
        for i in range(0, len(self.nodes)):
            if i in reached and starts[0] not in lonely.get(i, {starts[0]}):
                problems.append("one way")
        # Everything one can get to must have a way back.
        back = {}
        for i, links in enumerate(self.links):
            for n, *_ in links:
                back.setdefault(n, []).append(i)
        returns, stack = {starts[0]}, [starts[0]]
        while stack:
            for n in back.get(stack.pop(), ()):
                if n not in returns:
                    returns.add(n)
                    stack.append(n)
        everywhere = self.flood(starts[0])
        trapped = [self.nodes[n] for n in everywhere if n not in returns]
        if trapped:
            problems.append(f"{len(trapped)} places without a way back, such as {trapped[0]}, {trapped[-1]}")
        highest = max(self.nodes[n][1] for n in everywhere)
        if highest + 1.2 > plan.top:
            problems.append(f"the border is too low: somebody can stand at {highest}")
        print(f"{plan.name}: {len(plan.boxes)} boxes, {len(reached)} places to walk, {len(everywhere)} with jumps, highest {highest:.1f} m")
        groups = {}
        for s, n in zip(plan.spawns, starts):
            groups.setdefault(s.get("group", ""), []).append(n)
        for zone in plan.zones:
            if zone["name"].startswith("site_"):
                goal = self.nearest(zone["center"][0], zone["center"][1] - zone["size"][1] / 2, zone["center"][2])
                times = {g: np.median([self.flood(n, True).get(goal, 1e9) for n in ns[::4]]) / RUN for g, ns in groups.items() if g}
                print("  ", zone["name"], {g: f"{t:.1f} s" for g, t in times.items()})
        if problems:
            print("\n".join(problems))

    def picture(self, path, scale=12):
        """Plan of all places that can be walked to, colored by height."""
        from PIL import Image, ImageDraw
        hx, hz = self.plan.size
        image = Image.new("RGB", (round(2 * hx * scale), round(2 * hz * scale)), (30, 30, 34))
        draw = ImageDraw.Draw(image)
        starts = [self.nearest(*s["position"]) for s in self.plan.spawns]
        walk, jump = self.flood(starts[0], True), self.flood(starts[0])
        for n in sorted(jump, key=lambda n: self.nodes[n][1]):
            x, y, z = self.nodes[n]
            h = min(max((y + 1.5) / 7, 0), 1)
            color = (int(60 + 190 * h), int(120 + 60 * h), int(200 - 150 * h)) if n in walk else (120, 60, 110)
            px, pz = (x + hx) * scale, (z + hz) * scale
            draw.rectangle((px - scale * 0.24, pz - scale * 0.24, px + scale * 0.24, pz + scale * 0.24), fill=color)
        for low, high, kind in self.plan.boxes:
            if kind not in ("border", "ground", "stairs"):
                draw.rectangle([(low[0] + hx) * scale, (low[2] + hz) * scale, (high[0] + hx) * scale, (high[2] + hz) * scale], outline=(225, 225, 225))
        for s in self.plan.spawns:
            x, _, z = s["position"]
            c = {"attack": (255, 70, 60), "defend": (80, 160, 255)}.get(s.get("group"), (255, 255, 90))
            draw.ellipse([(x + hx) * scale - 4, (z + hz) * scale - 4, (x + hx) * scale + 4, (z + hz) * scale + 4], fill=c)
        for z in self.plan.zones:
            (x, _, y), (w, _, d) = z["center"], z["size"]
            draw.rectangle([(x - w / 2 + hx) * scale, (y - d / 2 + hz) * scale, (x + w / 2 + hx) * scale, (y + d / 2 + hz) * scale], outline=(255, 220, 40))
        for v in range(-int(hx) // 10 * 10, int(hx) + 1, 10):
            draw.text(((v + hx) * scale, 2), str(v), fill=(255, 255, 255))
        for v in range(-int(hz) // 10 * 10, int(hz) + 1, 10):
            draw.text((2, (v + hz) * scale), str(v), fill=(255, 255, 255))
        image.save(path)
