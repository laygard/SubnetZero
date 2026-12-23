"""Builds the targets of the shooting range.

Usage: python props_range.py <output folder> [--preview folder] [object ...]
The origin is on the ground in the middle. In Blender the front looks towards +Y.
"""
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from modeling import *  # noqa: E402,F403
from props import main, moved, turned  # noqa: E402
from props_more import more_surfaces, rod  # noqa: E402


def disc(m, name, x, z, radius, y, thick=0.004):
    return moved([turned([(-thick / 2, radius), (thick / 2, radius)], m[name], sides=40)], Matrix.Translation((x, y, z)) @ Matrix.Rotation(math.radians(90), 4, "X"))


def outline(scale, middle):
    """Half of a person made of cardboard: shoulders and head."""
    right = [(0.21, 0.42), (0.235, 0.95), (0.255, 1.28), (0.235, 1.4), (0.15, 1.455), (0.075, 1.48), (0.07, 1.53), (0.1, 1.6), (0.1, 1.68), (0.06, 1.745)]
    points = right + [(-x, z) for x, z in reversed(right)]
    return [(x * scale, middle + (z - middle) * scale) for x, z in points]


def front(points, y, thick, material):
    """A flat shape that looks to the shooter."""
    return moved([plate(points, thick, material, 0.0015, 1)], Matrix.Translation((0, y, 0)) @ Matrix.Rotation(math.radians(90), 4, "Z"))


def target_person(m):
    parts = front(outline(1, 1.1), 0, 0.012, m["board"]) + front(outline(0.93, 1.1), 0.0075, 0.003, m["paper"]) + front(outline(0.86, 1.1), 0.0095, 0.003, m["black"])
    for radius, name in ((0.13, "paper"), (0.122, "black"), (0.085, "paper"), (0.077, "black"), (0.04, "red")):
        parts += disc(m, name, 0, 1.18, radius, 0.0125 + (0.13 - radius) * 0.02)
    parts += disc(m, "red", 0, 1.645, 0.028, 0.0135)
    for x in (-0.16, 0.16):
        parts += [box((x, -0.022, 0.68), (0.045, 0.03, 1.3), m["pine"], 0.003)]
        parts += [box((x, 0, 0.022), (0.06, 0.5, 0.044), m["pine"], 0.004)]
        parts += rod((x, -0.22, 0.04), (x, -0.03, 0.42), 0.014, m["pine"], 8)
    parts.append(box((0, -0.045, 0.3), (0.42, 0.02, 0.07), m["pine"], 0.003))
    return parts


def target_steel(m):
    parts = disc(m, "yellow", 0, 1.35, 0.2, 0.02, 0.016) + disc(m, "red", 0, 1.35, 0.075, 0.0295, 0.002)
    parts += [rod((0, -0.01, 0.03), (0, -0.01, 1.3), 0.022, m["dark"] if "dark" in m else m["steel"], 14)[0]]
    parts += [box((0, 0, 0.012), (0.42, 0.36, 0.024), m["steel"], 0.004), box((0, 0.002, 1.22), (0.09, 0.03, 0.12), m["steel"], 0.004)]
    return parts


BUILDERS = [target_person, target_steel]


if __name__ == "__main__":
    main(BUILDERS, more_surfaces)
