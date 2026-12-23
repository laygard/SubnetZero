"""Places the loose decoration on the maps of the base game and writes it into their files.

Usage: python decor.py <folder mods/base>
Scenes such as a desk or a storage corner are described once and set up at a wall. Every piece is checked: it has to
stand on something and must not touch walls, other pieces, starting points or the middle of a target area.
The result is the same every time.
"""
import json
import math
import os
import random
import re
import sys

NORTH, WEST, SOUTH, EAST = 0, 90, 180, -90
ROUND = {"barrel", "gas_bottle", "plant", "plant_tall", "tires", "bucket", "table_small", "waste_bin", "bottle", "mug", "cactus", "stool"}
GAP = 0.2  # walls have pillars and pipes


# A scene is a list of (type, along the wall, away from the wall, height, turn). Turn 0 looks away from the wall.
def desk_at_wall(rng):
    side = rng.choice((-1, 1))
    return [("desk", 0, 0.4, 0, 180), ("monitor", 0.02 * side, 0.3, 0.74, 6 * side), ("desk_lamp", 0.52 * side, 0.25, 0.74, -20 * side), ("mug", 0.32 * side, 0.55, 0.74, 60),
            (rng.choice(("binders", "cactus")), -0.5 * side, 0.27, 0.74, 0), ("office_chair", -0.05, 1.2, 0, 180 + rng.randint(-40, 40)), ("waste_bin", 1.0 * side, 0.3, 0, 0)]


def desk_free(rng):
    """Somebody sits with the back to the wall."""
    return [("desk", 0, 1.45, 0, 0), ("monitor", 0.1, 1.5, 0.74, 172), ("binders", -0.48, 1.5, 0.74, 180), ("mug", 0.45, 1.35, 0.74, 200), ("office_chair", 0.05, 0.55, 0, rng.randint(-25, 25)), ("waste_bin", -0.95, 1.2, 0, 0)]


def lockers(count):
    def build(rng):
        parts = [("locker", (i - (count - 1) / 2) * 0.43, 0.26, 0, 0) for i in range(count)]
        parts.append(("carton", (rng.randrange(count) - (count - 1) / 2) * 0.43, 0.25, 1.8, 90))
        parts.append(("stool", (count / 2) * 0.43 + 0.3, 0.6, 0, 0))
        return parts
    return build


def storage(rng):
    side = rng.choice((-1, 1))
    return [("pallet", 0, 0.45, 0, 0), ("carton_stack", -0.27 * side, 0.42, 0.15, 180), ("crate_small", 0.3 * side, 0.45, 0.15, 5), ("carton", 0.95 * side, 0.35, 0, 12), ("carton", 0.95 * side, 0.34, 0.34, -7), ("bottle", 0.8 * side, 0.75, 0, 0)]


def empties(rng):
    return [("pallet", 0, 0.45, i * 0.15, 3 * (i % 2)) for i in range(rng.randint(3, 4))] + [("bucket", 0.85, 0.35, 0, 0), ("canister", -0.85, 0.3, 0, 20)]


def barrels(rng):
    return [("barrel", -0.33, 0.33, 0, rng.randrange(360)), ("barrel", 0.33, 0.35, 0, rng.randrange(360)), ("oil_can", -0.3, 0.33, 0.9, 70), ("barrel", 0.05, 0.98, 0, rng.randrange(360)), ("bucket", 0.85, 0.35, 0, 0)]


def gas(rng):
    return [("gas_bottle", -0.2, 0.2, 0, 0), ("gas_bottle", 0.18, 0.2, 0, 40), ("extinguisher", 0.65, 0.18, 0, 0), ("sign_stand", -0.1, 0.8, 0, rng.randint(-20, 20))]


def workshop(rng):
    side = rng.choice((-1, 1))
    return [("trolley", 0, 0.3, 0, 0), ("toolbox", -0.05, 0.3, 0.87, 8), ("stool", 0.75 * side, 0.55, 0, 0), ("oil_can", 0.78 * side, 0.55, 0.6, 130), ("tires", -0.95 * side, 0.4, 0, 0), ("canister", 1.25 * side, 0.2, 0, 15)]


def cables(rng):
    return [("cable_drum", 0, 0.45, 0, rng.choice((0, 12))), ("cable_drum", 0.72, 0.45, 0, -8), ("toolbox", -0.7, 0.35, 0, 70), ("cone", 1.2, 0.35, 0, 0)]


def rest(rng):
    side = rng.choice((-1, 1))
    return [("table_small", 0, 0.7, 0, 0), ("mug", 0.12, 0.62, 0.55, 30), ("bottle", -0.1, 0.8, 0.55, 0), ("chair", -0.72, 0.62, 0, -80), ("chair", 0.72, 0.7, 0, 100), ("water_cooler", 1.3 * side, 0.2, 0, 0), ("plant_tall", -1.55 * side, 0.4, 0, rng.randrange(360))]


def green(rng):
    return [("plant_tall", -0.3, 0.42, 0, rng.randrange(360)), ("plant", 0.42, 0.32, 0, rng.randrange(360)), ("bucket", 0.95, 0.25, 0, 0)]


def rubbish(rng):
    return [("trash_bin", -0.33, 0.38, 0, 0), ("trash_bin", 0.33, 0.38, 0, 4), ("carton", 0.98, 0.3, 0, -20), ("bottle", 0.75, 0.75, 0, 0), ("bottle", -0.85, 0.3, 0, 0)]


def works(rng):
    return [("cone", -0.6, 0.35, 0, 0), ("sign_stand", 0, 0.45, 0, 6), ("cone", 0.6, 0.38, 0, 20), ("toolbox", 0.15, 0.95, 0, -30)]


def pair(first, second, turn=0):
    return lambda rng: [(first, -0.35, 0.4, 0, turn), (second, 0.4, 0.35, 0, rng.randint(-15, 15))]


def on_top(rng):
    """For the crates of the map."""
    return rng.choice(([("toolbox", 0, 0, 0, 15), ("bottle", 0.32, 0.12, 0, 0)], [("carton", 0, 0, 0, 20), ("mug", -0.33, 0.1, 0, 0)], [("canister", -0.15, 0, 0, 40), ("oil_can", 0.22, 0.05, 0, 100)],
                       [("bucket", -0.1, 0, 0, 0), ("bottle", 0.2, 0.15, 0, 0), ("bottle", 0.28, 0, 0, 0)], [("crate_small", 0, 0, 0, 12)]))


# Scene, point at the wall as (x, z), and the direction away from the wall.
ARENA_QUARTER = [
    (desk_at_wall, -8.5, -24, SOUTH), (storage, -17, -24, SOUTH), (gas, 9.2, -24, SOUTH), (rest, 17.2, -24, SOUTH), (workshop, -12, -13.25, NORTH),
]
POWER_PLANT = [
    # Attackers' yard in the south
    (storage, -35, 32, NORTH), (barrels, -30, 32, NORTH), (workshop, -24.5, 32, NORTH), (lockers(4), -18.5, 32, NORTH), (rest, -6.8, 32, NORTH), (desk_at_wall, 0, 32, NORTH), (green, 7, 32, NORTH), (empties, 24.5, 32, NORTH), (rubbish, 30, 32, NORTH),
    # Along the outer walls
    (works, -38, 24, EAST), (rubbish, -38, 16, EAST), (cables, -38, 6.6, EAST), (barrels, -38, -4, EAST), (storage, -38, -18, EAST), (green, -38, -29.5, EAST),
    (storage, 38, 25, WEST), (lockers(3), 38, 17.5, WEST), (barrels, 38, 6.5, WEST), (rest, 38, -3.5, WEST), (empties, 38, -20, WEST), (cables, 38, -28.5, WEST),
    # Defenders' yard in the north
    (rest, -31.5, -32, SOUTH), (desk_at_wall, -26, -32, SOUTH), (lockers(3), -20.8, -32, SOUTH), (desk_at_wall, -7, -32, SOUTH), (storage, 0, -32, SOUTH), (rubbish, 21, -32, SOUTH), (workshop, 26, -32, SOUTH), (gas, 31, -32, SOUTH),
    # At the buildings
    (rest, -26, 16, SOUTH), (desk_free, -19, 16, SOUTH), (gas, -28, 2, NORTH), (workshop, -21, 2, NORTH), (green, -16, 2, NORTH), (rubbish, -14, 11.5, EAST),
    (storage, 18, 16, SOUTH), (lockers(3), 25.5, 16, SOUTH), (works, 14, 9, WEST),
    (cables, 2, 8, SOUTH), (green, -2.6, 8, SOUTH), (gas, 2.5, -3, NORTH),
    (rubbish, -15, -16.5, WEST), (barrels, -9, -18.5, EAST), (empties, 9, -18.5, WEST),
]
TEST_HALL = [(storage, -16.8, -15, SOUTH), (barrels, 16.8, 15, NORTH), (lockers(2), 16.8, -15, SOUTH), (green, -16.8, 15, NORTH), (works, 0, -15, SOUTH), (works, 0, 15, NORTH)]


class Placer:
    def __init__(self, data, kinds, seed):
        self.kinds, self.rng, self.pieces, self.problems = kinds, random.Random(seed), [], []
        self.boxes = [([c - s / 2 for c, s in zip(b["center"], b["size"])], [c + s / 2 for c, s in zip(b["center"], b["size"])], b["material"]) for b in data["boxes"]]
        self.spawns = [spawn["position"] for spawn in data["spawns"]]
        self.sites = [zone for zone in data.get("zones", []) if zone["name"].startswith("site_")]

    def bounds(self, kind, position, turn, extra=0.0):
        wide, high, deep = self.kinds[f"base:{kind}"]["size"]
        s, c = (0, 1) if kind in ROUND else (abs(math.sin(math.radians(turn))), abs(math.cos(math.radians(turn))))
        half = ((c * wide + s * deep) / 2 + extra, (s * wide + c * deep) / 2 + extra)
        return [position[0] - half[0], position[1] + 0.004, position[2] - half[1]], [position[0] + half[0], position[1] + high - 0.004, position[2] + half[1]]

    def problem(self, kind, position, turn):
        low, high = self.bounds(kind, position, turn)

        def touches(a, b):
            return all(low[i] < b[i] and high[i] > a[i] for i in range(3))

        if any(touches(a, b) for a, b, _ in self.boxes):
            return "inside of a wall"
        for other, place, other_turn in self.pieces:
            if touches(*self.bounds(other, place, other_turn, -0.02)):
                return f"touches {other}"
        if any(abs(position[0] - s[0]) < 0.75 + (high[0] - low[0]) / 2 and abs(position[2] - s[2]) < 0.75 + (high[2] - low[2]) / 2 and position[1] < s[1] + 1.8 for s in self.spawns):
            return "too close to a starting point"
        for zone in self.sites:
            if all(abs(position[i] - zone["center"][i]) < zone["size"][i] * 0.33 for i in (0, 2)):
                return "in the way of the charge"
        if position[1] < 0.01 and self.room(position, low, high) < 1.7:
            return "in a narrow way"
        return None

    def room(self, position, low, high):
        """Free way beside a piece: from the nearest wall over the piece to the next wall on the other side."""
        best = None
        for axis, other in ((0, 2), (2, 0)):
            before, after = 60.0, 60.0
            for a, b, _ in self.boxes:
                if a[1] < 1 < b[1] + 0.2 and a[other] < high[other] and b[other] > low[other]:
                    if b[axis] <= position[axis]:
                        before = min(before, low[axis] - b[axis])
                    elif a[axis] >= position[axis]:
                        after = min(after, a[axis] - high[axis])
            if best is None or min(before, after) < best[0]:
                best = min(before, after), max(before, after)
        return best[1]

    def scene(self, build, x, z, facing, height=0.0, gap=GAP):
        turn = math.radians(facing)
        for kind, along, out, up, own in build(self.rng):
            if up == 0 and kind != "locker":
                own += self.rng.randint(-3, 3)
                along += self.rng.uniform(-0.03, 0.03)
            out += gap
            position = (round(x + along * math.cos(turn) - out * math.sin(turn), 2), round(height + up, 3), round(z - along * math.sin(turn) - out * math.cos(turn), 2))
            own = (facing + own + 180) % 360 - 180
            reason = self.problem(kind, position, own)
            if reason is None and up > 0 and not any(abs(p[1] + self.kinds[f"base:{k}"]["size"][1] - position[1]) < 0.03 and self.covers(k, p, t, position) for k, p, t in self.pieces):
                reason = "nothing below"
            if reason:
                self.problems.append(f"{build.__name__} at {x}, {z}: {kind} {position} {reason}")
            else:
                self.pieces.append((kind, position, own))

    def covers(self, kind, place, turn, point):
        wide, _, deep = self.kinds[f"base:{kind}"]["size"]
        x, z = point[0] - place[0], point[2] - place[2]
        s, c = math.sin(math.radians(turn)), math.cos(math.radians(turn))
        return abs(x * c - z * s) < wide / 2 and abs(x * s + z * c) < deep / 2

    def crates(self, share):
        """Small things on the crates of the map."""
        for low, high, material in self.boxes:
            free = not any(a[1] < high[1] + 0.05 < b[1] and a[0] < high[0] and b[0] > low[0] and a[2] < high[2] and b[2] > low[2] for a, b, _ in self.boxes)
            if material == "base:crate" and high[1] <= 2.25 and free and self.rng.random() < share:
                self.scene(on_top, (low[0] + high[0]) / 2, (low[2] + high[2]) / 2, self.rng.choice((NORTH, WEST, SOUTH, EAST)), high[1], 0)


def write(path, pieces):
    with open(path, encoding="utf-8") as file:
        text = file.read()
    text = re.sub(r',\n  "decor": \[.*?\n  \]', "", text, flags=re.DOTALL)
    lines = ",\n".join(f'    {{"type": "base:{kind}", "position": {json.dumps(list(position))}, "yaw": {turn}}}' for kind, position, turn in pieces)
    text = text.rstrip().removesuffix("}").rstrip() + ',\n  "decor": [\n' + lines + "\n  ]\n}\n"
    json.loads(text)
    with open(path, "w", encoding="utf-8", newline="\n") as file:
        file.write(text)


def main():
    folder = sys.argv[1]
    kinds = {}
    for name in sorted(os.listdir(os.path.join(folder, "decor"))):
        with open(os.path.join(folder, "decor", name), encoding="utf-8") as file:
            kind = json.load(file)
            kinds[kind["id"]] = kind
    plans = {
        # The arena looks the same from all four sides.
        "arena": ([(build, *turned, facing + 90 * quarter) for quarter in range(4) for build, x, z, facing in ARENA_QUARTER for turned in [[(x, z), (z, -x), (-x, -z), (-z, x)][quarter]]], 0.35),
        "power_plant": (POWER_PLANT, 0.45),
        "testhall": (TEST_HALL, 0),
    }
    for name, (scenes, share) in plans.items():
        path = os.path.join(folder, "maps", f"{name}.json")
        with open(path, encoding="utf-8") as file:
            placer = Placer(json.load(file), kinds, name)
        for scene in scenes:
            placer.scene(*scene)
        placer.crates(share)
        write(path, placer.pieces)
        print(f"{name}: {len(placer.pieces)} pieces of {len({kind for kind, _, _ in placer.pieces})} kinds")
        for problem in placer.problems:
            print("  left out:", problem)


if __name__ == "__main__":
    main()
