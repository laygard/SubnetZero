"""Measures how the hands lie on all weapons, in the view of the player and on the figure: at rest, aimed and while reloading.

First let the game write down where it really puts the hands (needs a display, for example xvfb-run):
    godot --path src/Game -- --hands /tmp/hands [--no-pictures] [--weapons rifle_allround,pistol_standard] [--character 1]
Then measure:
    python3.13 tools/assets/check_hands.py /tmp/hands [--all] [--limit 3] [--gloves raider_arms.glb]

deep: how far the skin of the glove is inside the weapon at the worst place, in millimetres. A glove gives way for about 2 mm.
touch: how many of the five fingers and the palm touch the weapon (gap below 3 mm). gap: distance of the closest point.
A hand further away than 15 mm is on its way to something and only its depth counts.
Ends with an error if a hand is deeper than the limit or a resting hand touches with less than four parts."""
import argparse
import json
import os
import sys

import numpy as np
from scipy.spatial import cKDTree

import grips
import hands

TO_BUILDER = np.array([[1, 0, 0], [0, 0, -1], [0, 1, 0]], float)
NEAR, AWAY = 0.003, 0.015


def matrix(turn):
    x, y, z, w = turn
    return np.array([[1 - 2 * (y * y + z * z), 2 * (x * y - z * w), 2 * (x * z + y * w)], [2 * (x * y + z * w), 1 - 2 * (x * x + z * z), 2 * (y * z - x * w)],
                     [2 * (x * z - y * w), 2 * (y * z + x * w), 1 - 2 * (x * x + y * y)]])


def skin_of(hand, seen):
    """Skin of a hand in the space of the weapon, with the turns of the bones the game reported."""
    turns = [TO_BUILDER @ matrix(turn) @ TO_BUILDER.T if turn else np.eye(3) for turn in seen["turns"]]
    wrist = TO_BUILDER @ np.array(seen["at"])
    places = hand.places(turns)
    moves = np.empty((len(turns), 3, 4))
    for i, (turned, place) in enumerate(zip(turns, places)):
        moves[i, :, :3], moves[i, :, 3] = turned, wrist + place - turned @ hand.starts[i]
    return np.einsum("vij,vj->vi", (hand.weights @ moves.reshape(len(turns), 12)).reshape(-1, 3, 4), hand.homogeneous)


def measure(entry, gloves):
    skins = {side: skin_of(gloves["_r" if side == "right" else "_l"], seen) for side, seen in entry["hands"].items()}
    path = os.path.join(grips.folder_of(os.path.splitext(os.path.basename(entry["model"]))[0]), os.path.basename(entry["model"]))
    shapes, _ = hands.read_model(path)
    names = [part["name"] for part in entry["parts"] if part["name"] in shapes]
    body = hands.solid(path, without=tuple(names))
    result = {}
    for side, seen in entry["hands"].items():
        hand = gloves["_r" if side == "right" else "_l"]
        skin = skins[side]
        deep, where = body(skin), np.zeros(len(skin), int)
        for number, part in enumerate(entry["parts"], 1):
            if part["name"] not in shapes or not part["shown"]:
                continue
            away, turned = TO_BUILDER @ np.array(part["at"]), TO_BUILDER @ matrix(part["turn"]) @ TO_BUILDER.T
            other = hands.solid(path, part["name"])((skin - away) @ turned)
            where, deep = np.where(other < deep, number, where), np.minimum(deep, other)
        groups = [[row for name, rows in hand.pads.items() if name.startswith(finger + "_") and name != "index_tip" for row in rows] for finger in ("thumb", "index", "middle", "ring", "pinky", "palm")]
        # The second hand at a pistol lies on the fingers of the first one.
        others = [cKDTree(points).query(skin)[0] - 0.002 for name, points in skins.items() if name != side]
        near = np.minimum.reduce([deep, *others])
        worst = deep.argmin()
        result[side] = dict(
            deep=max(0.0, -deep[worst]) * 1000, gap=max(0.0, deep[worst]) * 1000, bone=hand.names[hand.owner[worst]].replace("hand_", ""),
            part=["body", *[part["name"] for part in entry["parts"]]][where[worst]], touch=sum(np.sort(near[rows])[:3].mean() < NEAR for rows in groups), away=deep[worst] > AWAY)
    return result


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("folder")
    parser.add_argument("--all", action="store_true", help="every moment and not only the bad ones")
    parser.add_argument("--limit", type=float, default=3)
    parser.add_argument("--gloves", default="raider_arms.glb")
    options = parser.parse_args()
    path = os.path.join(grips.BASE, "..", "characters", options.gloves)
    gloves = {tail: hands.Hand(tail, hands.gloves(path, tail)[:3]) for tail in ("_r", "_l")}
    bad, count, deepest = 0, 0, {}
    print(f"{'weapon':22}{'who':8}{'moment':8}{'hand':7}{'deep':>5}{'touch':>6}  at")
    for entry in json.load(open(os.path.join(options.folder, "hands.json"))):
        for side, found in measure(entry, gloves).items():
            if side == "left" and "support" not in grips.WEAPONS[os.path.splitext(os.path.basename(entry["model"]))[0]]:
                # Blades and grenades need one hand, the other one of a figure is free.
                continue
            count += 1
            loose = entry["share"] < 0 and found["touch"] < 4
            wrong = found["deep"] > options.limit or loose
            bad += wrong
            deepest.setdefault(entry["weapon"], []).append(found["deep"])
            if options.all or wrong:
                note = "away" if found["away"] else f"{found['bone']} on {found['part']}" + (f", gap {found['gap']:.0f}" if found["gap"] else "")
                print(f"{entry['weapon']:22}{entry['who']:8}{entry['moment']:8}{side:7}{found['deep']:5.1f}{found['touch']:4}/6  {note}{'  <--' if wrong and options.all else ''}")
    worst = sorted(((max(values), name) for name, values in deepest.items()), reverse=True)[:10]
    print(f"{count} hands, {bad} not good. Deepest: " + ", ".join(f"{name} {value:.1f}" for value, name in worst))
    return 1 if bad else 0


if __name__ == "__main__":
    sys.exit(main())
