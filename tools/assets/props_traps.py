"""Builds the surprises of the rule "traps". They are seen from above, so what they do has to be clear at the first look.

Usage: python props_traps.py <output folder> [--preview folder] [object ...]
Unlike the decoration they have their origin in the middle.
"""
import math
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from modeling import *  # noqa: E402,F403
from props import main, moved, surfaces, turned  # noqa: E402
from props_more import bend, rod  # noqa: E402


def trap_surfaces():
    return surfaces() | {
        "gold": surface("ribbon", (0.72, 0.42, 0.06), 0.3, 0.4, 0.2, (0.85, 0.6, 0.2)),
        "gift": surface("gift", (0.5, 0.02, 0.04), 0.35, 0.0, 0.2, (0.6, 0.1, 0.1)),
        "cheese": surface("cheese", (0.85, 0.52, 0.07), 0.6, 0.0, 0.2, (0.9, 0.65, 0.2)),
        "yellow": surface("yellow", (0.75, 0.47, 0.02), 0.5, 0.0, 0.5, (0.45, 0.32, 0.1)),
        "lens": surface("lens", (0.8, 0.86, 0.9), 0.08, 0.0),
        "signal": surface("signal", (0.75, 0.02, 0.01), 0.12, 0.0),
    }


def down(height, items):
    return moved(items, Matrix.Translation((0, 0, -height / 2)))


def trap_mine(m):
    parts = [turned([(0, 0.235), (0.012, 0.25), (0.05, 0.25), (0.068, 0.225), (0.07, 0.0)], m["green"], bevel=0.003),
             turned([(0.065, 0.12), (0.09, 0.12), (0.1, 0.108), (0.1, 0.0)], m["metal"], bevel=0.002),
             turned([(0.095, 0.05), (0.116, 0.05), (0.12, 0.044), (0.12, 0.0)], m["signal"], bevel=0.002)]
    for i in range(8):
        parts += moved(box((0, 0.178, 0.071), (0.05, 0.085, 0.01), m["metal"], 0.003), Matrix.Rotation(math.radians(45 * i), 4, "Z"))
    for i in range(6):
        parts += moved(box((0, 0.249, 0.03), (0.07, 0.012, 0.022), m["yellow"], 0.002), Matrix.Rotation(math.radians(60 * i), 4, "Z"))
    return down(0.12, parts)


def trap_spring(m):
    parts = [turned([(0, 0.4), (0.02, 0.4), (0.03, 0.385), (0.03, 0.0)], m["metal"], bevel=0.003),
             turned([(0.17, 0.0), (0.17, 0.37), (0.18, 0.385), (0.205, 0.385), (0.215, 0.37), (0.215, 0.0)], m["blue"], bevel=0.003)]
    points = [(math.cos(t) * 0.24, math.sin(t) * 0.24, 0.035 + 0.132 * t / (6 * math.pi)) for t in [i * 6 * math.pi / 72 for i in range(73)]]
    parts.append(bend(points, 0.014, m["steel"], 8))
    # Four arrows that point outwards, seen from above, and a ring
    parts.append(turned([(0.21, 0.33), (0.219, 0.33), (0.219, 0.29), (0.21, 0.29)], m["white"], bevel=0.0))
    for turn in range(4):
        for side in (-1, 1):
            parts += moved(moved(box((0, 0, 0.2155 + side * 0.0004), (0.04, 0.12, 0.006), m["yellow"], 0.001), Matrix.Translation((side * 0.036, 0.19, 0)) @ Matrix.Rotation(math.radians(side * 45), 4, "Z")), Matrix.Rotation(math.radians(90 * turn), 4, "Z"))
    return down(0.22, parts)


def trap_mouse(m):
    parts = [box((0, 0, 0.02), (0.5, 0.9, 0.04), m["wood"], 0.006)]
    # The bow lies open at the back, the spring in the middle, the bait in front.
    parts.append(bend([(-0.2, 0.0, 0.06), (-0.2, -0.36, 0.06), (-0.17, -0.39, 0.06), (0.17, -0.39, 0.06), (0.2, -0.36, 0.06), (0.2, 0.0, 0.06)], 0.012, m["steel"], 8))
    parts.append(rod((-0.23, 0, 0.06), (0.23, 0, 0.06), 0.01, m["steel"]))
    for side in (-1, 1):
        points = [(side * (0.07 + 0.09 * t / (10 * math.pi)), math.cos(t) * 0.032, 0.062 + math.sin(t) * 0.032) for t in [i * 10 * math.pi / 90 for i in range(91)]]
        parts.append(bend(points, 0.007, m["steel"], 6))
        parts.append(box((side * 0.225, 0, 0.05), (0.02, 0.06, 0.03), m["metal"], 0.003))
    parts.append(box((0, 0.24, 0.047), (0.16, 0.2, 0.012), m["metal"], 0.003))
    parts.append(rod((0.03, -0.38, 0.08), (0.03, 0.2, 0.07), 0.006, m["steel"]))
    cheese = [box((0, 0.25, 0.092), (0.12, 0.15, 0.08), m["cheese"], 0.008)]
    for x, y in ((-0.03, 0.22), (0.035, 0.27), (-0.01, 0.3)):
        cheese.append(peg((x, y, 0.131), 0.014, 0.004, m["gold"], axis="Z", sides=16))
    return down(0.14, parts + cheese)


def trap_flash(m):
    parts = [box((0, 0, 0.09), (0.3, 0.26, 0.18), m["metal"], 0.02), box((0, 0, 0.012), (0.36, 0.32, 0.024), m["rubber"], 0.006),
             turned([(0.17, 0.09), (0.2, 0.125), (0.24, 0.15), (0.25, 0.15), (0.25, 0.14), (0.21, 0.1), (0.2, 0.0)], m["steel"], bevel=0.0),
             turned([(0.2, 0.05), (0.22, 0.062), (0.25, 0.06), (0.28, 0.038), (0.292, 0.0)], m["lens"], sides=32)]
    for i in range(12):
        parts += moved(box((0, 0.122, 0.228), (0.012, 0.05, 0.005), m["white"], 0.001), Matrix.Rotation(math.radians(30 * i), 4, "Z"))
    for side in (-1, 1):
        parts.append(box((0, side * 0.131, 0.1), (0.2, 0.006, 0.07), m["yellow"], 0.002))
    return down(0.3, parts)


def trap_alarm(m):
    parts = [turned([(0, 0.2), (0.03, 0.2), (0.045, 0.185), (0.1, 0.16), (0.12, 0.15), (0.12, 0.0)], m["metal"], bevel=0.003),
             turned([(0.12, 0.125), (0.24, 0.12), (0.31, 0.095), (0.355, 0.05), (0.37, 0.0)], m["signal"], sides=40),
             turned([(0.115, 0.142), (0.135, 0.142), (0.135, 0.125)], m["yellow"], bevel=0.0)]
    for i in range(3):
        parts += moved(bend([(0, 0.15, 0.12), (0, 0.15, 0.3), (0, 0.1, 0.38), (0, 0.0, 0.41)], 0.008, m["steel"], 6), Matrix.Rotation(math.radians(120 * i), 4, "Z"))
    return down(0.42, parts)


def trap_gift(m):
    parts = [box((0, 0, 0.17), (0.44, 0.44, 0.34), m["gift"], 0.006), box((0, 0, 0.365), (0.48, 0.48, 0.07), m["gift"], 0.006)]
    for turn in (0, 90):
        parts += moved([box((0, 0, 0.17), (0.07, 0.452, 0.34), m["gold"], 0.003), box((0, 0, 0.365), (0.07, 0.492, 0.078), m["gold"], 0.003)], Matrix.Rotation(math.radians(turn), 4, "Z"))
    for turn in (20, 110, 200, 290):
        loop = [(0, 0, 0.41), (0, 0.06, 0.47), (0, 0.13, 0.48), (0, 0.16, 0.44), (0, 0.11, 0.415), (0, 0.02, 0.408)]
        for shift in (-0.016, 0, 0.016):
            parts += moved(bend([(x + shift, y, z) for x, y, z in loop], 0.011, m["gold"], 6), Matrix.Rotation(math.radians(turn), 4, "Z"))
    return down(0.5, parts)


if __name__ == "__main__":
    main([trap_mine, trap_spring, trap_mouse, trap_flash, trap_alarm, trap_gift], trap_surfaces)
