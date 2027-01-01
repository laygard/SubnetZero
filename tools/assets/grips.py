"""Finds how both hands hold every weapon, and writes it next to the models as <weapon>.grips.json.

Usage: python3.13 grips.py [weapon ...]
For every grip the wrist and all finger joints are moved until the skin lies on the surface without going into it. What a hand should do,
for example "from below the guard, 26 cm in front of the grip", stands in SPECS. The game reads the files in HandPoses.cs.
"""
import json
import math
import multiprocessing
import os
import sys

# One weapon runs on each core, more threads inside of numpy only get in the way of each other.
os.environ.setdefault("OPENBLAS_NUM_THREADS", "1")
import numpy as np  # noqa: E402
from scipy.optimize import least_squares, minimize
from scipy.stats import qmc
from scipy.spatial import cKDTree

import hands
from motion import turn, unit

HERE = os.path.dirname(os.path.abspath(__file__))
BASE = os.path.join(HERE, "..", "..", "mods", "base", "assets", "weapons")
FUN = os.path.join(HERE, "..", "..", "mods", "fun", "assets")

# Fingers: (knuckle, to the side, second, last) for index to pinky, then the thumb.
AROUND_GRIP = [40, 0, 62, 40] * 4 + [15, 0, 20, 20]
# The thumb goes behind the grip to the other side.
ACROSS = [-42, -15, 15, 15]
HOOK = [30, 0, 52, 32] * 4 + [0, 0, 15, 15]
FIST = [58, 0, 76, 40] * 4 + [25, 0, 30, 30]
CLOSED = [70, 0, 84, 46] * 4 + [30, 10, 30, 25]
FLAT = [16, 0, 26, 16] * 4 + [0, 0, 10, 10]
PINCH = [52, 0, 40, 22] * 2 + [58, 0, 50, 30] * 2 + [30, 0, 22, 18]
PADS = {name: 1.0 for name in ("index_2", "index_3", "middle_2", "middle_3", "ring_2", "ring_3", "pinky_2", "pinky_3", "thumb_3")}
FIRST = {"middle_1": 0.4, "ring_1": 0.4, "pinky_1": 0.4}
PALM = {"palm_front": 0.8, "palm_thumb": 0.8, "palm_heel": 0.6}


def grab(point, along, palm, fingers, pads, elbow, **more):
    """One grip: the point in the middle of the hand, the direction of the hand and of the palm, first idea for the fingers and which parts should touch."""
    return dict(point=point, along=along, palm=palm, fingers=fingers, pads=pads, elbow=elbow, **more)


RIGHT_ELBOW, LEFT_ELBOW = (0.15, -0.26, -0.20), (-0.22, 0.0, -0.20)
# Long weapons are held close to the eyes, the forearm comes from below.
LOW_ELBOW = (-0.14, 0.02, -0.14)


def pistol_grip(trigger=(0.0418, -0.004), y=0.002, z=-0.033, lean=17.0, elbow=RIGHT_ELBOW, **more):
    """Firing hand: as high as possible, three fingers around the grip, the first one on the trigger."""
    a = math.radians(lean)
    pads = {**{k: v for k, v in PADS.items() if not k.startswith("index")}, **FIRST, **PALM}
    return grab((0, y, z), (0.05, math.cos(a), math.sin(a)), (-1, 0.05, 0), AROUND_GRIP[:16] + ACROSS, pads, elbow, trigger=trigger, pull=(0, 0.25, 1), wrap=True,
                **{"ahead": 0.095, "reach": 0.038, **more})


def under_drum(lean=17.0):
    """Firing hand of the grenade launcher: the plate of the drum sits right in front of the grip, there is no room for a finger, so all four go around the grip."""
    a = math.radians(lean)
    pads = {**PADS, "index_1": 0.4, **FIRST, **PALM}
    return grab((0, -0.006, -0.062), (0.05, math.cos(a), math.sin(a)), (-1, 0.05, 0), FIST, pads, RIGHT_ELBOW, pull=(0, 0.25, 1), wrap=True, beneath=(0.03, -0.05))


def stock_wrist(trigger, y=-0.02, z=0.02, down=38.0, elbow=(0.24, -0.22, -0.10), **more):
    """Firing hand on the neck of a wooden stock, the thumb goes over it."""
    a = math.radians(down)
    pads = {**{k: v for k, v in PADS.items() if not k.startswith("index")}, **FIRST, "palm_front": 0.8, "palm_thumb": 1.0, "palm_heel": 0.5}
    return grab((0, y, z), (-0.12, math.cos(a), -math.sin(a)), (-0.93, 0.05, -0.30), HOOK, pads, elbow, trigger=trigger, **more)


def below(y, z=None, elbow=LOW_ELBOW, roll=0.0, slant=58.0, **more):
    """Second hand under a guard or a wooden stock: palm up, fingers on the right side, thumb on the left. The guard lies slanted in the hand,
    because the forearm comes from behind: slant is the turn of the fingers from the right to the front in degrees."""
    r, s = math.radians(roll), math.radians(slant)
    pads = {**PADS, "index_1": 0.4, **FIRST, **PALM}
    return grab((0, y, z), (math.cos(s), math.sin(s), 0.12), (0.30 + math.sin(r), -0.22, 0.92), HOOK, pads, elbow, under=True, **more)


def front_grip(y, z=-0.03, elbow=LEFT_ELBOW, lean=6.0, aside=32.0, **more):
    """Second hand around an upright handle. The forearm comes from the left, aside is the turn of the hand around the handle in degrees."""
    a, b = math.radians(lean), math.radians(aside)
    pads = {**PADS, "index_1": 0.4, **FIRST, **PALM}
    return grab((0, y, z), (math.sin(b), math.cos(a) * math.cos(b), math.sin(a)), (math.cos(b), -math.sin(b), 0), FIST, pads, elbow, pull=(0, 0, 1), wrap=True, beneath=(y + 0.024, z), **more)


def two_hands(elbow=(-0.26, -0.22, -0.20), z=-0.05, **more):
    """Second hand at a pistol: fills the free side of the grip, the fingers lie on those of the firing hand, both thumbs show forward."""
    pads = {**PADS, "index_1": 0.4, **FIRST, "palm_front": 0.4, "palm_thumb": 1.0, "palm_heel": 1.0}
    return grab((-0.004, 0.018, z), (0.60, 0.79, 0.02), (0.80, -0.60, 0.05), HOOK, pads, elbow, with_other=True, thumb_forward=True, **more)


def handle_fist(y=0.0, angle=66.0, z=-0.001, thumb=(0.036, 0.35), roots=0.6, **more):
    """Closed fist around the handle of a blade or a tool, which lies along the weapon. The handle lies slanted in the hand: a knife that is pushed
    ahead almost along the forearm, a tool for blows more across. thumb: where its tip lies, ahead of the hand and up from the middle of the handle, None leaves the
    fingers to what they touch."""
    a = math.radians(angle)
    pads = {**PADS, "index_1": roots, "middle_1": roots, "ring_1": roots, "pinky_1": min(roots, 0.5) if roots < 1 else roots, "palm_front": 1.0, "palm_thumb": 0.8, "palm_heel": 0.6}
    return grab((0, y, z), (0, math.cos(a), -math.sin(a)), (-1, 0, 0), CLOSED, pads, None, **({} if thumb is None else {"fold": thumb}), **more)


TWO = {"grip": pistol_grip(), "support": two_hands()}
# Long things are held close to the end of the handle, the pommel in the ball of the hand.
KNIFE, MACHETE, TOOL = {"grip": handle_fist(-0.012, 64, thumb=(0.045, 0.75), roots=2.0)}, {"grip": handle_fist(-0.02, 60)}, {"grip": handle_fist(-0.045, 68)}
WEAPONS = {
    "pistol_standard": TWO, "pistol_burst": TWO, "pistol_silenced": TWO,
    "pistol_revolver": {"grip": pistol_grip(trigger=(0.0305, -0.004), y=-0.012, z=-0.02, lean=20), "support": two_hands(z=-0.04)},
    "pistol_auto": {"grip": pistol_grip(), "support": front_grip(0.101, -0.022, aside=7)},
    "pistol_dual": {"grip": pistol_grip(), "support": "mirror"},
    "taser": {"grip": pistol_grip(trigger=(0.047, 0.0), z=-0.028, lean=12), "support": two_hands(z=-0.042)},
    "shotgun_pump": {"grip": stock_wrist((0.0188, -0.012), y=-0.102, z=-0.004, down=26, span=0.058, web=(0.014, -0.094, 0.026), thumb_at=np.array([-0.017, -0.108, 0.015])), "support": below(0.25)},
    "shotgun_sawed": {"grip": pistol_grip(trigger=(0.006, -0.012), y=-0.085, z=-0.04, lean=22, span=None, beneath=None), "support": below(0.15)},
    "shotgun_semi": {"grip": pistol_grip(trigger=(0.0418, -0.012)), "support": below(0.265)},
    "shotgun_auto": {"grip": pistol_grip(y=-0.003), "support": below(0.285)},
    "smg_compact": {"grip": pistol_grip(), "support": below(0.205)},
    "smg_cheap": {"grip": pistol_grip(lean=5), "support": front_grip(0.131, -0.022, lean=2, aside=20)},
    "smg_fast": {"grip": pistol_grip(trigger=(0.0418, 0.003)), "support": front_grip(0.105, -0.022, aside=22)},
    "smg_silenced": {"grip": pistol_grip(lean=12), "support": front_grip(0.109, -0.018, lean=9, aside=18)},
    "smg_large": {"grip": pistol_grip(), "support": below(0.22)},
    "smg_piercing": {"grip": pistol_grip(), "support": front_grip(0.17, -0.028)},
    "rifle_allround": {"grip": pistol_grip(), "support": below(0.262)},
    "rifle_heavy": {"grip": pistol_grip(trigger=(0.0418, -0.006)), "support": below(0.29)},
    "rifle_heavy_scoped": {"grip": pistol_grip(trigger=(0.0418, -0.006)), "support": below(0.29)},
    "rifle_budget": {"grip": pistol_grip(trigger=(0.0418, -0.006)), "support": below(0.29)},
    "rifle_budget_b": {"grip": pistol_grip(), "support": below(0.2)},
    "rifle_burst": {"grip": pistol_grip(), "support": below(0.285)},
    "rifle_silenced": {"grip": pistol_grip(), "support": below(0.262)},
    "rifle_scoped": {"grip": pistol_grip(), "support": below(0.29)},
    "sniper_light": {"grip": stock_wrist((0.0188, -0.014), y=-0.078, z=-0.006, down=14), "support": below(0.265)},
    "sniper_heavy": {"grip": pistol_grip(trigger=(0.0418, -0.01)), "support": below(0.295)},
    "sniper_auto": {"grip": pistol_grip(), "support": below(0.285)},
    "sniper_auto_b": {"grip": pistol_grip(), "support": below(0.31)},
    "sniper_lever": {"grip": stock_wrist((0.0188, -0.012), y=-0.10, z=-0.004, down=26, span=0.058, web=(0.014, -0.10, 0.028), thumb_at=np.array([-0.017, -0.112, 0.016])), "support": below(0.24)},
    "mg_light": {"grip": pistol_grip(), "support": below(0.265)},
    "mg_medium": {"grip": pistol_grip(trigger=(0.041, -0.018)), "support": front_grip(0.254, -0.036)},
    "mg_heavy": {"grip": pistol_grip(trigger=(0.041, -0.02), elbow=(0.12, -0.24, 0.0)), "support": "carry"},
    "crossbow": {"grip": pistol_grip(trigger=(0.0418, -0.006)), "support": below(0.21)},
    "grenade_launcher": {"grip": under_drum(), "support": front_grip(0.288, -0.028)},
    "flamethrower": {"grip": pistol_grip(trigger=(0.0418, -0.005)), "support": front_grip(0.3455, -0.018)},
    "knife": {"grip": handle_fist(-0.022, 64, thumb=(0.045, 0.75), roots=2.0)}, "machete": MACHETE, "crowbar": {"grip": handle_fist(-0.05, 60)}, "axe": TOOL, "butter_knife": KNIFE, "throwing_knife": KNIFE,
}
# The shield: a fist around the upright handle on its back, and the other hand pushes at its edge.
WEAPONS["shield"] = {
    "grip": grab((0.265, -0.02, -0.02), (-0.55, 0.0, 0.83), (0, 1, 0), FLAT, {**PADS, **PALM}, (0.42, -0.32, -0.22)),
    "support": {**front_grip(0.0, elbow=(-0.18, -0.30, -0.10), aside=5), "point": (0.03, -0.059, 0.1), "along": (-0.1, 0.97, 0.2)},
}
# Grenades lie in the hand with the lever below the thumb.
BALL = {"grip": grab((0, 0, -0.012), (-0.10, 0.96, 0.25), (-1, 0.05, 0), HOOK, {**PADS, "index_1": 0.4, **FIRST, **PALM}, None)}
WEAPONS.update({f"grenade_{kind}": BALL for kind in ("frag", "flash", "smoke", "fire", "sticky", "decoy", "molotov")})
# A flat box: the hand goes around its side, below the button.
WEAPONS["grenade_sticky"] = {"grip": grab((0, 0, -0.032), (-0.10, 0.99, 0.02), (-1, 0.05, 0), HOOK, {**PADS, "index_1": 0.4, **FIRST, **PALM}, None)}
FUNNY = {
    "paint_gun": {"grip": pistol_grip(), "support": front_grip(0.105, -0.03)}, "confetti_cannon": {"grip": pistol_grip(), "support": front_grip(0.19, -0.03)},
    "potato_launcher": {"grip": pistol_grip(), "support": front_grip(0.26, -0.03)}, "rubber_chicken": {"grip": handle_fist(-0.03, 68, thumb=None)},
    "cable_whip": {"grip": handle_fist(-0.01, 62)}, "leaf_blower": {"grip": pistol_grip(), "support": front_grip(0.17, -0.03)}, "shrink_ray": TWO, "banana_peel": {"grip": handle_fist(-0.018, 66, thumb=None)},
}
WEAPONS.update(FUNNY)


def folder_of(name):
    return FUN if name in FUNNY else BASE


# What the hands do while reloading. Everything else follows from the parts of the model, see extra_grips.
BOXES = ("mg_medium", "mg_heavy", "flamethrower")
DRUMS = ("mg_light", "shotgun_auto")
SLAPPED = ("rifle_allround", "rifle_budget_b", "rifle_burst", "rifle_silenced", "smg_fast", "smg_piercing")
SHELL = {"shotgun_pump", "shotgun_semi", "shotgun_sawed", "sniper_lever", "grenade_launcher", "crossbow", "pistol_revolver"}


def on_magazine(points, elbow=(-0.24, -0.12, -0.36)):
    """Second hand around a box magazine: the palm on the left, the fingers around the front edge."""
    low = points[:, 2].min()
    height = low + min(0.05, (points[:, 2].max() - low) * 0.42)
    ring = points[np.abs(points[:, 2] - height) < 0.03]
    above = points[np.abs(points[:, 2] - height - 0.05) < 0.02]
    slope = (above[:, 1].mean() - ring[:, 1].mean()) / 0.05 if len(above) else 0
    a = math.atan(slope)
    pads = {**{k: v for k, v in PADS.items() if k != "thumb_3"}, "thumb_3": 0.7, **FIRST, "palm_front": 1.0, "palm_thumb": 0.8, "palm_heel": 0.4}
    if points[:, 2].max() - low < 0.05:
        # A flat one lies on the palm, otherwise the hand hides it and looks empty.
        return {**on_foot(points), "along": (0.45, 0.75, 0.45), "palm": (0.05, -0.45, 0.88), "elbow": elbow}
    return grab((ring[:, 0].mean(), (ring[:, 1].min() + ring[:, 1].max()) / 2, height), (0.30, math.cos(a), -math.sin(a) + 0.12), (0.95, -0.30, 0), HOOK, pads, elbow, reach=0.03)


def on_drum(points, elbow=(-0.26, -0.06, -0.38)):
    """Across the narrow side of a drum from below on the left, the fingers on the front plate."""
    middle, low = (points.min(0) + points.max(0)) / 2, points[:, 2].min()
    radius = np.ptp(points[:, 0]) / 2
    center = np.array([middle[0], middle[1], low + radius])
    way = unit(np.array([-0.60, 0, -0.80]))
    pads = {**PADS, "index_1": 0.4, **FIRST, "palm_front": 1.0, "palm_thumb": 0.6, "palm_heel": 0.6}
    return grab(center + way * (radius - 0.004) + (0, 0.012, 0), (0.14, 0.98, 0.04), -way, HOOK, pads, elbow, reach=0.024)


def on_box(points, elbow=(-0.24, -0.10, -0.42)):
    """Flat hand under a heavy box."""
    low, high = points.min(0), points.max(0)
    pads = {**PADS, "thumb_3": 0.4, "index_1": 0.5, **FIRST, **PALM}
    return grab(((low[0] + high[0]) / 2 - 0.012, (low[1] + high[1]) / 2, low[2] + 0.004), (0.70, 0.66, 0.05), (0.05, 0, 1), FLAT, pads, elbow, reach=0.026)


def on_foot(points):
    """Magazine of a pistol: its foot lies in the palm, the first finger along the front."""
    low, high = points.min(0), points.max(0)
    pads = {"index_1": 0.4, "index_2": 0.8, "index_3": 1.0, "middle_3": 0.8, "ring_3": 0.6, "thumb_3": 0.9, "palm_front": 0.6, "palm_thumb": 0.5, "palm_heel": 0.6}
    return grab(((low[0] + high[0]) / 2, (low[1] + high[1]) / 2 + 0.006, low[2]), (0.18, 0.62, 0.76), (0.12, -0.70, 0.70), [22, 0, 18, 10, 46, 0, 52, 30, 54, 0, 58, 34, 58, 0, 62, 36, -20, 0, 20, 15], pads,
                (-0.20, -0.16, -0.36), reach=0.028, ahead=0.066)


def on_knob(points, right):
    """Two fingers hook in front of a charging handle and pull it back."""
    low, high = points.min(0), points.max(0)
    side = 1 if right else -1
    outer = high[0] if right else low[0]
    pads = {"index_2": 1.0, "index_3": 0.6, "middle_2": 0.4, "thumb_3": 0.2}
    return grab((outer - side * 0.010, high[1] + 0.004, (low[2] + high[2]) / 2 - 0.008), (-side * 0.36, 0.76, 0.54), (-side * 0.80, -0.55, 0.24), [44, 0, 72, 30, 52, 0, 80, 36, 60, 0, 84, 40, 66, 0, 84, 40, 20, 0, 25, 25], pads,
                (side * 0.22, -0.26, -0.14), reach=0.020, ahead=0.092, stiff=4)


def on_top_knob(points):
    """Two fingers over the left edge in front of a knob on the top of the receiver. The wrist stays low and behind, so the arm does not cover the view."""
    low, high = points.min(0), points.max(0)
    pads = {"index_2": 1.0, "index_3": 0.6, "middle_2": 0.4, "thumb_3": 0.2}
    return grab(((low[0] + high[0]) / 2 - 0.004, high[1] + 0.004, high[2] - 0.006), (0.50, 0.78, 0.22), (0.62, -0.55, -0.42), [44, 0, 72, 30, 52, 0, 80, 36, 60, 0, 84, 40, 66, 0, 84, 40, 20, 0, 25, 25], pads,
                (-0.24, -0.30, -0.22), reach=0.020, ahead=0.092, stiff=4)


def on_bolt(points):
    """Right hand at the handle of a bolt-action rifle: the ball lies between the first two fingers and the thumb.
    The forearm comes from below, the back of the hand is outside: the player does not look into the palm."""
    ball = points[points[:, 0] > points[:, 0].max() - 0.016].mean(0)
    pads = {"index_2": 0.9, "index_3": 0.6, "middle_2": 0.9, "middle_3": 0.5, "palm_front": 0.4, "thumb_3": 0.8}
    return grab(ball, (-0.34, 0.74, 0.58), (-0.97, -0.20, -0.10), [42, 0, 64, 30, 46, 0, 68, 32, 54, 0, 72, 34, 60, 0, 74, 36, 15, 0, 20, 15], pads, (0.20, -0.30, -0.26), reach=0.022, ahead=0.086, stiff=4)


def on_slide(points):
    """Over the back of the slide of a pistol: palm on top, fingers on the right, thumb behind."""
    top, back = points[:, 2].max(), points[:, 1].min()
    pads = {"index_2": 0.8, "index_3": 1.0, "middle_2": 0.8, "middle_3": 1.0, "ring_2": 0.6, "ring_3": 0.6, "palm_front": 1.0, "thumb_3": 0.7}
    return grab((0, back + 0.032, top - 0.010), (0.88, 0.36, -0.10), (0.05, 0.05, -1), HOOK, pads, (-0.30, -0.10, 0.02), reach=0.026)


def on_side(weapon):
    """The palm hits the catch of the bolt on the left side of the receiver. The hand lies along the weapon with loose fingers and does not cover it."""
    # Some have an opening there.
    hit = next(point for point in (weapon.along((-0.2, 0.055, z), (1, 0, 0)) for z in (0.01, 0.02, 0.03)) if point is not None)
    pads = {"palm_front": 1.0, "palm_thumb": 0.7, "palm_heel": 0.5, "middle_1": 0.4, "index_1": 0.4}
    return grab(hit + (0.002, 0, 0), (0.12, 0.96, 0.24), (1, -0.12, 0.10), [24, 0, 30, 18, 28, 0, 34, 20, 34, 0, 38, 22, 40, 0, 40, 24, 10, 0, 20, 15], pads, (-0.26, -0.16, -0.24), reach=0.026)


def on_shell(right):
    """A cartridge that lies along the barrel, the middle of it at zero: on the first two fingers, the thumb pushes from behind."""
    side = 1 if right else -1
    pads = {"index_3": 1.0, "middle_3": 1.0, "middle_2": 0.4, "thumb_3": 1.0}
    return grab((0, -0.004, 0), (-side * 0.45, 0.62, 0.64), (-side * 0.35, 0.25, 0.90) if not right else (-0.90, 0.25, 0.35), PINCH, pads, (side * 0.18, -0.24, -0.24), reach=0.036, ahead=0.115)


def extra_grips(name, path):
    """{grip: (hand, what, what it holds)} for reloading: "magazine", "handle", "handle_right" and "shell"."""
    shapes, _ = hands.read_model(path)
    parts = {part: hands.samples(points, triangles, 0.004) for part, (points, triangles) in shapes.items()}
    whole = hands.solid(path)
    result = {}
    if "magazine" in parts:
        points = parts["magazine"]
        alone = hands.solid(path, "magazine")
        if name == "taser":
            result["magazine"] = ("_l", {**on_slide(points), "point": (0, points[:, 1].mean(), points[:, 2].max() - 0.012), "along": (0.75, -0.30, -0.1), "elbow": (-0.30, -0.05, -0.10)}, alone)
        elif name.startswith("pistol"):
            points = points[points[:, 0] > -0.1]
            result["magazine"] = ("_l", on_foot(points), whole)
        elif name in DRUMS:
            result["magazine"] = ("_l", on_drum(points), whole)
        elif name in BOXES:
            result["magazine"] = ("_l", on_box(points), whole)
        elif name == "smg_large":
            result["magazine"] = ("_l", below(0.24, elbow=(-0.24, 0.02, -0.34), slant=50.0), alone)
        else:
            result["magazine"] = ("_l", on_magazine(points), whole)
    bolt = parts.get("bolt")
    if name.startswith("pistol") and bolt is not None and name != "pistol_dual":
        result["handle"] = ("_l", on_slide(bolt), whole, ways_of_handle(name, path, bolt))
    elif name in ("sniper_light", "sniper_heavy"):
        result["handle_right"] = ("_r", on_bolt(bolt), whole, ways_of_handle(name, path, bolt))
    elif name == "smg_cheap":
        result["handle"] = ("_l", on_top_knob(bolt), whole, ways_of_handle(name, path, bolt))
    elif bolt is not None:
        right = bolt[:, 0].mean() > 0
        result["handle_right" if right else "handle"] = ("_r" if right else "_l", on_knob(bolt, right), whole, ways_of_handle(name, path, bolt))
    elif name in SLAPPED:
        result["handle"] = ("_l", on_side(whole), whole)
    if "cover" in parts:
        lid = parts["cover"]
        middle = lid.min(0) / 2 + lid.max(0) / 2
        result["cover"] = ("_l", grab((-0.004, middle[1] + 0.03, np.percentile(lid[:, 2], 80)), (0.72, 0.60, -0.15), (0.35, 0, -0.95), HOOK, {**PADS, "thumb_3": 0.4, **PALM}, (-0.30, -0.05, -0.02), reach=0.03), whole)
    if name == "crossbow":
        # The fingers reach over the rail in front of the string and take it back to where it is hooked in, below the scope.
        cord = parts["round"]
        pads = {"index_2": 0.8, "index_3": 0.6, "middle_2": 0.8, "middle_3": 0.6, "ring_3": 0.4}
        body = hands.solid(path, without=("round",))
        result["cover"] = ("_l", grab((-0.008, 0.047, cord[:, 2].min() + 0.006), (0.93, 0.22, -0.28), (-0.10, -0.93, -0.35), HOOK, pads, (-0.30, -0.12, -0.10), reach=0.03, ahead=0.105), whole,
                           [Pulled(body, np.eye(3), (0, ahead, 0)) for ahead in (0.03, 0.09, 0.15)])
    if name in SHELL:
        right = name == "sniper_lever"
        radius, length = {"sniper_lever": (0.0075, 0.06), "grenade_launcher": (0.0156, 0.072), "crossbow": (0.005, 0.2), "pistol_revolver": (0.017, 0.034)}.get(name, (0.0105, 0.066))
        result["shell"] = ("_r" if right else "_l", on_shell(right), Rod(radius, length))
    return result


class Pulled:
    """The weapon as the hand finds it after a handle has moved: whatever is there may not be in its way either."""

    def __init__(self, weapon, turned, away):
        self.weapon, self.turned, self.away = weapon, turned, np.asarray(away, float)

    def __call__(self, points):
        return self.weapon(points @ self.turned.T + self.away)


def ways_of_handle(name, path, bolt):
    """The weapon without its handle, seen from a hand at several places of the way. The same as HandleOffset and AtBolt in the game."""
    body = hands.solid(path, without=("bolt",))
    if name not in ("sniper_light", "sniper_heavy"):
        travel = 0.03 if name.startswith("pistol") else 0.045
        return [Pulled(body, np.eye(3), (0, -travel * share, 0)) for share in (0.5, 1)]
    _, marks = hands.read_model(path)
    middle = np.array([0, 0, marks["muzzle"][2]])
    ball = np.array([bolt[:, 0].max() - 0.008, 0, bolt[:, 2].min() + 0.008])
    result = []
    for up, back in ((0.5, 0), (1, 0), (1, 0.0375), (1, 0.075)):
        # Up to the left around the barrel, the hand turns with a third of it.
        whole, part = (turn(np.array([0, -1.0, 0]), math.degrees(up * share)) for share in (1, 0.35))
        result.append(Pulled(body, part, middle + whole @ (ball - middle) + (0, -back, 0) - part @ ball))
    return result


class Rod:
    """A round thing along the barrel, with its middle at zero."""

    def __init__(self, radius, length):
        self.radius, self.length = radius, length

    def __call__(self, points):
        aside = np.hypot(points[:, 0], points[:, 2]) - self.radius
        ahead = np.abs(points[:, 1]) - self.length / 2
        return np.where((aside > 0) & (ahead > 0), np.hypot(aside, ahead), np.maximum(aside, ahead))


class Skins:
    """The posed other hand as something that is in the way: the side of the nearest skin says what is inside."""

    def __init__(self, hand, pose):
        self.points = hand.skin(pose)
        turns, base = hand.turns(pose), hand.base(pose)
        self.normals = np.stack([base @ turns[owner] @ normal for owner, normal in zip(hand.owner, hand.normals)])
        self.tree = cKDTree(self.points)

    def __call__(self, points):
        far, near = self.tree.query(points, k=3)
        way = points[:, None] - self.points[near]
        beside = np.einsum("ijk,ijk->ij", way, self.normals[near]).mean(1)
        return np.where(far[:, 0] > 0.02, far[:, 0], np.where(beside > 0, np.minimum(far[:, 0], np.maximum(beside, 0)), np.maximum(beside, -0.02)))


def fit(hand, what, weapon, blocked=(), start=None):
    """Moves one hand into its grip. weapon: what it holds, blocked: what is only in the way."""
    along, palm = unit(np.array(what["along"], float)), np.array(what["palm"], float)
    palm = unit(palm - along * (palm @ along))
    point = np.array([0 if v is None else v for v in what["point"]], float)
    across = np.cross(along, palm) * hand.side
    if what.get("under"):
        # Under the guard: from the lowest place in the middle, the hand comes from below.
        hit = weapon.along((point[0], point[1], -0.25), (0, 0, 1), 0.5)
        point[2] = hit[2] + 0.012
    hand.start_turn = hand.aim(along, palm)
    pose = np.zeros(hand.SIZE)
    pose[:3] = point - along * what.get("ahead", 0.076) - palm * what.get("reach", 0.034)
    pose[6:] = what["fingers"]
    if start is not None:
        pose = start.copy()
    trigger = what.get("trigger")
    if trigger is not None:
        pose[6:10] = [24, 0, 34, 20]
    if what.get("thumb_forward"):
        pose[-4:] = [-15, -10, 5, 5]
    first = pose.copy()
    pads = [(hand.pads[name], weight, name) for name, weight in what["pads"].items() if len(hand.pads[name])]
    # Every third point of the skin is enough to find the place, the report looks at all of them.
    used = np.unique(np.concatenate([np.arange(0, len(hand.points), 3), hand.pads["index_tip"], *[rows for rows, _, _ in pads]]))
    few, many = [(np.searchsorted(used, rows), weight, name) for rows, weight, name in pads], math.sqrt(len(hand.points) / len(used))
    tips = [rows for rows, _, name in few if name in ("middle_3", "ring_3", "pinky_3")]
    tip = np.searchsorted(used, hand.pads["index_tip"])
    elbow = None if what["elbow"] is None else np.array(what["elbow"], float)
    pull = None if what.get("pull") is None else unit(np.array(what["pull"], float))
    index = [i for i, name in enumerate(hand.names) if "index" in name]
    free = ~np.isin(hand.owner, index)
    stiff = np.r_[np.full(3, 60.0), np.full(3, 2.2), np.tile([0.022, 0.09, 0.022, 0.03], 4), [0.03, 0.04, 0.03, 0.03]]
    stiff[6:22] *= what.get("stiff", 1)
    goals = []
    if "fold" in what:
        # The ends of the fingers come around to the other side of the handle, the thumb closes the fist above them.
        stiff[3:6] = 14
        side, top, low = (weapon.along(point - np.array(way) * 0.1, way) for way in ((hand.side, 0, 0), (0, 0, -1), (0, 0, 1)))
        if side is None or top is None or low is None:
            raise ValueError("no handle at this place")
        half = (top[2] - low[2]) / 2
        goals = [(rows, np.array([side[0] - 0.003 * hand.side, 0, low[2] + half * 0.7]), np.array([1.0, 0, 0.6])) for rows, _, name in few if name in ("index_3", "middle_3", "ring_3", "pinky_3")]
        ahead, up = what["fold"]
        what = {**what, "thumb_at": np.array([side[0] - 0.004 * hand.side, point[1] + ahead, low[2] + half * (1 + up)]), "beyond": abs(side[0]) * 1000}
        goals += [(rows, np.array([side[0] - 0.002 * hand.side, point[1] + ahead, low[2] + half * (1 + up)]), np.array([1.0, 0.5, 1.0])) for rows, _, name in few if name == "thumb_3"]
    if trigger is not None:
        stiff[6:10] = 0.012

    def rest(values, sharp):
        skin = hand.skin(values, used)
        deep = weapon(skin)
        for other in blocked:
            deep = np.minimum(deep, other(skin))
        result = [np.maximum(0, -deep - 0.0004) * 1000 * sharp * many]
        for rows, weight, name in few:
            far = np.sort(deep[rows])[:max(3, len(rows) // 3)]
            result.append([weight * 16 * math.log1p(max(far.mean(), 0) * 50)])
        if what.get("wrap"):
            # The tips have to come out on the other side and not lie flat on a magazine in front of the grip.
            result.append([max(0, skin[rows].mean(0)[0] * hand.side + 0.006) * 1000 * 0.8 for rows in tips])
        result += [(skin[rows].mean(0) - goal) * weights * 1000 * 0.3 for rows, goal, weights in goals]
        if trigger is not None:
            middle = skin[tip].mean(0)
            goal = np.array([0.0015 * hand.side, trigger[0] + 0.006, trigger[1]])
            result.append((middle - goal) * 1000 * 0.35)
        if pull is not None:
            result.append([((point - values[:3]) @ pull * 1000 + 40) * 0.05])
        base = hand.base(values)
        if elbow is not None:
            way = base.T @ unit(elbow - values[:3])
            back = -(way @ hand.along)
            bend, aside = math.degrees(math.atan2(way @ hand.palm, back)), math.degrees(math.atan2(way @ hand.across, back))
            result.append([max(0, abs(bend) - 35) * 0.12, max(0, aside - 14) * 0.15, max(0, -aside - 28) * 0.15])
        result.append((values - first) * stiff)
        # Fingers of one hand bend alike, and the last joint follows the second one: nobody can move it alone.
        bent = values[6:22].reshape(4, 4)[1 if trigger is not None else 0:]
        result.append(np.diff(bent[:, [0, 2]], axis=0).ravel() * 0.05)
        result.append((bent[:, 3] - FOLLOWS * bent[:, 2]) * 0.05)
        return np.concatenate(result)

    low, high = hand.LOW.copy(), hand.HIGH.copy()
    scale = np.r_[np.full(3, 0.01), np.full(3, 0.15), np.full(20, 12.0)]

    def climb(pose, sharp):
        # First loosely, so that the hand can slip into place, then without going into the weapon.
        pose = np.clip(pose, low + 1e-6, high - 1e-6)
        return least_squares(rest, pose, bounds=(low, high), args=(sharp,), x_scale=scale, diff_step=np.where(scale < 1, 1e-4, 2e-3), max_nfev=22)

    tries = []
    # From several places, because a finger that starts inside of the weapon may come out on the wrong side.
    for back, out, thumb, open_ in ((0, 0, 0, 1), (0.018, 0.008, 0, 0.6), (0.008, 0.022, -25, 0.45), (0.02, 0.0, 25, 0.8)) if start is None else ((0, 0, 0, 1),):
        pose = first.copy()
        pose[:3] -= along * back + palm * out
        pose[6:22] *= open_
        pose[22] += thumb
        tries.append(climb(pose, 0.25))
    # The two most promising ones go on.
    closes = (what["fingers"][:16] == AROUND_GRIP[:16] or what["fingers"] in (HOOK, FIST, CLOSED)) and what.get("stiff", 1) == 1
    tries = sorted(tries, key=lambda found: found.cost)[:1 if closes else 2]
    ends = []
    for found in tries:
        for sharp in (1.0,) if closes else (0.7, 1.6, 3.2):
            found = climb(found.x, sharp)
        ends.append(found)
    best = min(ends, key=lambda found: found.cost).x
    if closes:
        best = seat(hand, best, first, what, point, [weapon, *blocked])
        best = settle(hand, best, what, [weapon, *blocked])
    return best, {**report(hand, best, weapon, blocked, pads), "point": point}


FOLLOWS = 0.6
GIVES = 0.0012


def seat(hand, pose, first, what, point, solids):
    """Looks for the place of the hand at which most of it lies on after the fingers have closed: first the palm, then the fingers."""
    pads = {**what["pads"], **({"fork": 1.4} if what.get("trigger") is not None else {"fork": 0.5} if "fold" in what else {"fork": 1.2} if what.get("under") else {})}
    pull = None if what.get("pull") is None else unit(np.array(what["pull"], float))
    elbow = None if what["elbow"] is None else np.array(what["elbow"], float)
    trigger = what.get("trigger")
    # The thumb and the first finger on a trigger find their place afterwards.
    later = [i for i, name in enumerate(hand.names) if "thumb_2" in name or "thumb_3" in name or trigger is not None and "index" in name]
    fixed = np.nonzero(~np.isin(hand.owner, later))[0]
    fixed = fixed[::max(1, len(fixed) // 700)]
    used = np.unique(np.concatenate([fixed, *[hand.pads[name] for name in (*pads, "index_3", "middle_3", "ring_3", "pinky_3")]]))
    fixed, place = np.searchsorted(used, fixed), {name: np.searchsorted(used, hand.pads[name]) for name in (*pads, "index_3", "middle_3", "ring_3", "pinky_3")}
    # The ball of the hand gives way more than the fingers.
    soft = np.where(np.isin(hand.owner[used[fixed]], [0, 1]), 0.003, 0.0012)
    guard = None
    beneath = what["beneath"] if "beneath" in what else trigger if pull is not None else None
    if beneath is not None:
        guard = (min if trigger is None and not what.get("with_other") else max)((hit[2] for hit in (solids[0].along((0, beneath[0] + ahead, -0.12), (0, 0, 1), 0.18) for ahead in (0.004, 0.010, 0.016)) if hit is not None), default=None)
    roof = None
    if trigger is not None and pull is not None:
        back = solids[0].along((0, trigger[0] - 0.16, trigger[1] - 0.025), (0, 1, 0), 0.16)
        hit = None if back is None else solids[0].along(back - (0, 0.008, 0), (0, 0, 1), 0.07)
        roof = None if hit is None else hit[2]
    nearest = 9 if trigger is not None else 11
    second = hand.names.index(f"hand_{'middle' if trigger is not None else 'index'}_2{hand.tail}")
    # How far the ends of the fingers come out on the other side.
    beyond, ends_of = 6.0, ("middle_3", "ring_3", "pinky_3")
    if what.get("under"):
        side = solids[0].along(point + (-0.12 * hand.side, 0, 0.012), (hand.side, 0, 0))
        beyond = 24.0 if side is None else abs(side[0]) * 1000 + 3
        ends_of = ("index_3", *ends_of)
    elif "fold" in what:
        # A fist: the ends of all fingers come around to the side of the thumb.
        beyond, ends_of = what["beyond"], ("index_3", *ends_of)
    elif what.get("with_other"):
        beyond, ends_of = 8.0, ("index_3", *ends_of)
    loose = 10 if len(ends_of) > 3 else 0
    root = hand.names.index("hand_index_1" + hand.tail)

    def score(change):
        values = pose.copy()
        values[:3] += change[:3] * 0.01
        values[3:6] += change[3:] * 0.12
        values = settle(hand, values, what, solids, quick=True)
        skin = hand.skin(values, used)
        far = np.min([solid(skin) for solid in solids], axis=0)
        inside = np.maximum(0, -far[fixed] - soft) * 1000
        total = 0.10 * np.sum(np.sort(inside)[-40:] ** 2) ** 0.5 * 3 + 0.6 * max(0, inside.max())
        for name, weight in pads.items():
            if name.startswith("thumb"):
                continue
            if name == "palm_thumb" and what.get("under"):
                weight = 0.5
            rows = place[name]
            gap = max(0, np.sort(far[rows])[:max(3, len(rows) // (2 if name.startswith("palm") else 4))].mean() * 1000 - 0.5)
            total += weight * ((2.6 if trigger is not None else 4.0 if "fold" in what else 1.5) if name.startswith(("palm", "fork")) else 1.0) * gap / (1 + gap / 25) * 0.30
        if what.get("wrap") or trigger is not None or len(ends_of) > 3:
            # The ends of the fingers come out on the other side. A finger that hangs on the trigger guard does not.
            for finger in ends_of:
                total += min(max(0, skin[place[finger]].mean(0)[0] * hand.side * 1000 + beyond), 40) * (0.3 if len(ends_of) < 4 else 0.45)
        if "fold" in what:
            total += abs(skin[place["palm_front"]].mean(0)[1] - point[1] - 0.008) * 1000 * 0.12
        # What the fingers look like: all four alike, none stretched away.
        bent = values[6:22].reshape(4, 4)[1 if trigger is not None else 0:]
        total += 0.020 * np.abs(np.diff(bent[:, 0] + bent[:, 2])).sum() + 0.04 * np.maximum(0, 50 - bent[:, 0] - bent[:, 2]).sum()
        total += (np.linalg.norm(values[:3] - first[:3]) * 1000 / 22) ** 2 * 0.5 + (np.degrees(np.linalg.norm(values[3:6] - first[3:6])) / 20) ** 2 * 0.5
        base = hand.base(values)
        if trigger is not None:
            # The first finger reaches the trigger with a small bend.
            knuckle = values[:3] + base @ hand.starts[root]
            if what.get("span", 1) is not None:
                reach = np.linalg.norm(knuckle - (0, trigger[0] + 0.0065, trigger[1]))
                total += max(0, abs(reach - what.get("span", 0.064 if pull is None else 0.056)) * 1000 - (4 if pull is None else 10)) * 0.25 + max(0, (knuckle[2] - trigger[1]) * 1000 + 4, (trigger[1] - knuckle[2]) * 1000 - 24) * 0.3
            total += max(0, 0.010 - min(solid(knuckle[None])[0] for solid in solids)) * 1000 * 0.4
            if pull is not None:
                # The grip stands in the fork between thumb and first finger.
                total += max(0, abs(skin[place["fork"]].mean(0)[0]) * 1000 - 4) * 0.35
                # As high at the back as the frame allows.
                if roof is not None:
                    total += max(0, (roof - skin[place["fork"]][:, 2].max()) * 1000 - 3) * 0.22
        if guard is not None:
            # As high as possible, but the second finger still goes under the trigger guard.
            under = (guard - (values[:3] + base @ hand.places(hand.turns(values))[second])[2]) * 1000
            total += max(0, nearest - under, under - nearest - 6) * 0.5
        elif pull is not None:
            total += max(0, (point - values[:3]) @ pull * 1000 + 40) * 0.03
        if "web" in what:
            # Where the skin between thumb and first finger lies.
            total += np.linalg.norm(skin[place["fork"]].mean(0) - what["web"]) * 1000 * 0.5
        if elbow is not None:
            way = base.T @ unit(elbow - values[:3])
            back = -(way @ hand.along)
            bend, aside = math.degrees(math.atan2(way @ hand.palm, back)), math.degrees(math.atan2(way @ hand.across, back))
            total += max(0, abs(bend) - 35) * 0.12 + max(0, aside - 14 - loose) * 0.15 + max(0, -aside - 28 - loose) * 0.15
        return total

    if trigger is not None and pull is not None:
        pose = pose.copy()
        pose[-4:] = first[-4:]
    # Many places around the first one, each pushed to the weapon until the palm lies on. The best ones are made better.
    base = hand.base(first)
    axes = np.stack([base @ hand.along, base @ hand.across, base @ hand.palm], axis=1)
    palms = np.concatenate([hand.pads[name] for name in ("palm_front", "palm_thumb", "palm_heel")])
    tries = [np.zeros(6)]
    for along, across, *turned in (qmc.Sobol(5, seed=1).random(256) * 2 - 1) * (0.028, 0.024, 0.35, 0.35, 0.35):
        values = first.copy()
        values[3:6] += turned
        middle = first[:3] + axes[:, 0] * along + axes[:, 1] * across
        far, near = -0.06, 0.05
        for _ in range(8):
            values[:3] = middle + axes[:, 2] * (far + near) / 2
            deep = np.sort(np.min([solid(hand.skin(values, palms)) for solid in solids], axis=0))[:4].mean()
            far, near = ((far + near) / 2, near) if deep > -0.0008 else (far, (far + near) / 2)
        tries.append(np.r_[(values[:3] - pose[:3]) / 0.01, (values[3:6] - pose[3:6]) / 0.12])
    tries = sorted(tries, key=score)[:3]
    ends = [minimize(score, start, method="Nelder-Mead", options=dict(initial_simplex=np.vstack([start, start + np.eye(6) * 0.5]), maxfev=110, xatol=0.02, fatol=0.02)) for start in tries]
    best = min(ends, key=lambda found: found.fun)
    best = minimize(score, best.x, method="Nelder-Mead", options=dict(initial_simplex=np.vstack([best.x, best.x - np.eye(6) * 0.25]), maxfev=90, xatol=0.02, fatol=0.02))
    pose = pose.copy()
    pose[:3] += best.x[:3] * 0.01
    pose[3:6] += best.x[3:] * 0.12
    return pose


def settle(hand, pose, what, solids, quick=False):
    """The place of the hand stays, the fingers close around whatever is there: every part of a finger bends until it lies on, as in a real hand."""
    pose = pose.copy()
    trigger = what.get("trigger")

    def deep(values, rows):
        skin = hand.skin(values, rows)
        return np.min([solid(skin) for solid in solids], axis=0)

    mine = [number for number, finger in enumerate(hands.FINGERS) if not (finger == "index" and trigger is not None)]
    rows, starts = [], []
    for first in (1, 2, 3):
        parts = [np.nonzero(np.isin(hand.owner, [hand.names.index(f"hand_{hands.FINGERS[number]}_{k}{hand.tail}") for k in range(first, 4)]))[0] for number in mine]
        parts = [part[::max(1, len(part) // 45)] if quick else part for part in parts]
        rows.append(np.concatenate(parts))
        starts.append(np.cumsum([0] + [len(part) for part in parts[:-1]]))
    at = 6 + 4 * np.array(mine)

    def lowest(values, place):
        return np.minimum.reduceat(deep(values, rows[place]), starts[place])

    faster = 2.4 if quick else 1.0

    def close(second, last, which):
        # Every finger begins open, at the first angle at which it is free.
        values, free = pose.copy(), ~which
        values[at + 1] = np.clip(values[at + 1], -4, 4)
        values[at], values[at + 2], values[at + 3] = -4, second, last
        for start in range(-4, 60, 6 if quick else 3):
            values[at[~free]] = start
            free |= lowest(values, 0) > -GIVES * 1.6
            if free.all():
                break
        going, touched = free & which, np.zeros(len(mine), bool)
        while going.any():
            moved = np.zeros(len(mine), bool)
            for place, joint, step, limit in ((0, 0, 2.0, 86), (1, 2, 2.4, 104), (2, 3, 1.4, 66)):
                able = going & (values[at + joint] + step * faster <= limit)
                if joint == 3:
                    able &= values[at + 3] <= FOLLOWS * values[at + 2] + 14
                if not able.any():
                    continue
                after = values.copy()
                after[at[able] + joint] += step * faster
                fits = lowest(after, place) >= -GIVES
                touched |= able & ~fits
                take = able & fits
                values[at[take] + joint] = after[at[take] + joint]
                moved |= take
            going &= moved
        return values, touched & free

    values, touched = close(6, 3, np.ones(len(mine), bool))
    # A straight finger may hit something far ahead of the hand. Those try again already bent.
    bent = values[at] + values[at + 2]
    straight = bent < bent.max() - 36
    if straight.any():
        again, good = close(48, 28, straight)
        for i in np.nonzero(good & straight)[0]:
            values[at[i]:at[i] + 4], touched[i] = again[at[i]:at[i] + 4], True
    closed = [number for number, good in zip(mine, touched) if good]
    for number in closed:
        pose[6 + number * 4:10 + number * 4] = values[6 + number * 4:10 + number * 4]
    # A finger that found nothing bends like the one next to it.
    for number in range(4):
        if closed and number not in closed and not (number == 0 and trigger is not None):
            near = min(closed, key=lambda other: abs(other - number))
            for share in (1.0, 0.85, 0.7, 0.5, 0.3):
                pose[6 + number * 4:10 + number * 4] = pose[6 + near * 4:10 + near * 4] * share
                if lowest(pose, 0)[mine.index(number)] > -0.003:
                    break
    # A finger that was stopped on its way, by a trigger guard or an edge, lies next to its neighbour if there is room.
    for number, near in ((2, 1), (1, 2), (0, 1), (3, 2)):
        if number not in mine or near not in mine or not mine:
            continue
        own, other = pose[6 + number * 4:10 + number * 4], pose[6 + near * 4:10 + near * 4]
        if other[0] + other[2] - own[0] - own[2] < (20 if what.get("with_other") else 32):
            continue
        place = mine.index(number)
        for share, aside in ((1.0, 0), (0.9, 0), (1.0, -7), (1.0, 7), (0.9, -7), (0.9, 7), (0.78, 0)):
            values = pose.copy()
            values[6 + number * 4:10 + number * 4] = other * share
            values[7 + number * 4] += aside
            if lowest(values, 0)[place] > (-0.006 if what.get("with_other") else -0.003):
                pose = values
                break
    if quick:
        return pose
    # One that is still stretched away looks for a bent way past what stopped it.
    for number, near in ((1, 2), (2, 1), (0, 1), (3, 2)):
        if number not in mine or near not in mine:
            continue
        own, other = pose[6 + number * 4:10 + number * 4], pose[6 + near * 4:10 + near * 4]
        if other[0] + other[2] - own[0] - own[2] < 30:
            continue
        place, best = mine.index(number), None
        for first in range(-6, 67, 8):
            for aside in (-8, 0, 8):
                for second in range(20, 105, 12):
                    values = pose.copy()
                    values[6 + number * 4:10 + number * 4] = first, aside, second, 0.6 * second
                    inside = max(0, -lowest(values, 0)[place] - GIVES) * 1000
                    cost = 6 * inside + 0.12 * abs(other[0] + other[2] - first - second) + 0.05 * abs(other[0] - first) + 0.15 * abs(aside)
                    if inside < 3 and (best is None or cost < best[0]):
                        best = (cost, values)
        if best is not None:
            pose = best[1]
    if trigger is not None:
        pose = on_trigger(hand, pose, trigger, deep)
    return thumb_down(hand, pose, what, deep)


def on_trigger(hand, pose, trigger, deep):
    """Only the first finger: its last pad lies on the trigger, the rest goes along the side of the weapon."""
    rows = np.nonzero(np.isin(hand.owner, [i for i, name in enumerate(hand.names) if "index" in name]))[0]
    tip = hand.pads["index_tip"]
    goal = np.array([0.0005 * hand.side, trigger[0] + 0.0065, trigger[1]])

    def rest(values):
        whole = pose.copy()
        whole[6:10] = values
        return np.concatenate([np.maximum(0, -deep(whole, rows) - 0.0004) * 1000 * 0.9, (hand.skin(whole, tip).mean(0) - goal) * 1000 * 0.6,
                               [values[1] * 0.10, (values[3] - FOLLOWS * values[2]) * 0.06, max(0, -values[0]) * 0.2]])

    found = [least_squares(rest, start, bounds=((-8, -14, 0, 0), (80, 14, 100, 60)), x_scale=10, diff_step=2e-3, max_nfev=40) for start in ((24, 0, 30, 18), (8, 0, 50, 30), (40, 0, 20, 12))]
    pose = pose.copy()
    pose[6:10] = min(found, key=lambda one: one.cost).x
    return pose


def thumb_down(hand, pose, what, deep):
    """The thumb lies on the weapon or on the fingers, but never in them."""
    rows = np.nonzero(np.isin(hand.owner, [i for i, name in enumerate(hand.names) if "thumb_2" in name or "thumb_3" in name]))[0]
    pad, other = hand.pads["thumb_3"], np.nonzero(np.isin(hand.owner, [i for i, name in enumerate(hand.names) if i and "thumb" not in name]))[0]
    skin = cKDTree(hand.skin(pose, other))
    bones = hand.skin(pose, other)
    before = pose[-4:].copy()
    # Points in the middle of the fingers, to tell which side of their skin the thumb is on.
    middle = np.stack([bones[hand.owner[other] == i].mean(0) for i in np.unique(hand.owner[other])])
    owner = np.searchsorted(np.unique(hand.owner[other]), hand.owner[other])
    normals = unit_rows(bones - middle[owner])

    def rest(values):
        whole = pose.copy()
        whole[-4:] = values
        points = hand.skin(whole, rows)
        weapon = deep(whole, rows)
        far, near = skin.query(points)
        beside = np.einsum("ij,ij->i", points - bones[near], normals[near])
        inside = np.where(far < 0.012, np.maximum(0, -beside - 0.0005), 0)
        gap = np.sort(np.minimum(deep(whole, pad), skin.query(hand.skin(whole, pad))[0]))[:6].mean()
        # Beside a pistol the thumb stays on its own side and does not reach through the trigger guard.
        across = max(0, 0.017 - hand.skin(whole, pad)[:, 0].mean() * hand.side) * 1000 * 0.5 if what.get("with_other") else 0
        if what.get("trigger") is not None and what.get("pull") is not None:
            # The thumb of the firing hand ends on the other side of the grip.
            across = max(0, 0.006 + hand.skin(whole, pad)[:, 0].mean() * hand.side) * 1000 * 0.5
        if "thumb_at" in what:
            return np.concatenate([(hand.skin(whole, pad).mean(0) - what["thumb_at"]) * (1.0, 0.4, 0.8) * 1000 * 0.35, np.maximum(0, -weapon - 0.0006) * 900, inside * 700, (values - before) * 0.02, [(values[3] - 0.8 * values[2]) * 0.03]])
        return np.concatenate([[across], np.maximum(0, -weapon - 0.0006) * 900, inside * 700, [max(0, gap) * 1000 * 0.5 * what["pads"].get("thumb_3", 0.4)], (values - before) * 0.035, [(values[3] - 0.8 * values[2]) * 0.03]])

    starts = [before, before + (0, 0, -12, -8), before + (-15, 0, 0, 0), before + (15, 0, 0, 0), before + (0, 15, 0, 0), before + (0, -15, 0, 0)]
    if "web" in what:
        starts += [before + (a, b, c, c) for a in (-40, 0, 40) for b in (-30, 0, 30) for c in (0, 25)]
    found = [least_squares(rest, np.clip(start, hand.LOW[-4:] + 0.01, hand.HIGH[-4:] - 0.01), bounds=(hand.LOW[-4:], hand.HIGH[-4:]), x_scale=10, diff_step=2e-3, max_nfev=25) for start in starts]
    pose = pose.copy()
    pose[-4:] = min(found, key=lambda one: one.cost).x
    return pose


def unit_rows(rows):
    return rows / np.maximum(np.linalg.norm(rows, axis=1, keepdims=True), 1e-9)


def report(hand, pose, weapon, blocked, pads):
    skin = hand.skin(pose)
    deep = weapon(skin)
    for other in blocked:
        deep = np.minimum(deep, other(skin))
    gaps = {name: float(np.sort(deep[rows])[:3].mean() * 1000) for rows, _, name in pads}
    return dict(deep=float(max(0, -deep.min()) * 1000), who=hand.names[hand.owner[deep.argmin()]], gaps=gaps, touching=sum(gap < 2.5 for gap in gaps.values()) / len(gaps))


HANDS = {}
PAIR = 0.34


def hand_of(tail):
    if tail not in HANDS:
        # All figures wear the same gloves, see gloves.py.
        folder = os.path.join(BASE, "..", "characters")
        skins = [hands.gloves(os.path.join(folder, file), tail)[:3] for file in ("operator_arms.glb",) if hands.has_joints(os.path.join(folder, file))]
        HANDS[tail] = hands.Hand(tail, tuple(np.concatenate(rows) for rows in zip(*skins)) if skins else None)
    return HANDS[tail]


def carry_handle(path):
    """Heavy machine gun: over the handle on top, from the left and above."""
    pads = {**PADS, "index_1": 0.4, **FIRST, **PALM}
    return grab((0, 0.105, 0.124), (0.80, 0.25, -0.35), (0.35, -0.05, -0.93), FIST, pads, (-0.26, -0.12, 0.22))


def poses_of(name, only=None):
    """{grip: (hand, pose, report)} of one weapon."""
    path = os.path.join(folder_of(name), name + ".glb")
    weapon = hands.solid(path)
    result = {}
    for grip, what in WEAPONS[name].items():
        if only and grip not in only:
            continue
        hand = hand_of("_r" if grip == "grip" else "_l")
        blocked = []
        if what == "mirror":
            continue
        if what == "carry":
            what = carry_handle(path)
        if what.get("with_other"):
            what = {**what, "beneath": WEAPONS[name]["grip"].get("trigger")}
            other = hand_of("_r")
            other.start_turn = result["grip"][3]
            blocked = [Skins(other, result["grip"][1])]
        pose, told = fit(hand, what, weapon, blocked)
        result[grip] = (hand, pose, told, hand.start_turn)
    for grip, (tail, what, held, *ways) in extra_grips(name, path).items():
        if only and grip not in only:
            continue
        hand = hand_of(tail)
        pose, told = fit(hand, what, held, *ways)
        result[grip] = (hand, pose, told, hand.start_turn)
    return result


def numbers(values, digits=4):
    return [round(float(v), digits) for v in values]


def quaternion(turned):
    """(x, y, z, w) in the directions of the game: right, up, backwards."""
    m = GAME @ turned @ GAME.T
    w = math.sqrt(max(0, 1 + np.trace(m))) / 2
    if w > 0.1:
        return np.array([m[2, 1] - m[1, 2], m[0, 2] - m[2, 0], m[1, 0] - m[0, 1], 4 * w * w]) / (4 * w)
    values, vectors = np.linalg.eigh(m + m.T)
    axis = vectors[:, -1]
    angle = math.acos(max(-1, min(1, (np.trace(m) - 1) / 2)))
    if axis @ np.array([m[2, 1] - m[1, 2], m[0, 2] - m[2, 0], m[1, 0] - m[0, 1]]) < 0:
        axis = -axis
    return np.r_[axis * math.sin(angle / 2), math.cos(angle / 2)]


GAME = np.array([[1, 0, 0], [0, 0, 1], [0, -1, 0]], float)


def written(hand, pose, start_turn, mark=None):
    hand.start_turn = start_turn
    return {"side": "right" if hand.tail == "_r" else "left", "at": numbers(GAME @ pose[:3]), "turn": numbers(quaternion(hand.base(pose))), **({} if mark is None else {"mark": numbers(GAME @ mark)}),
            "fingers": [numbers(quaternion(matrix), 3) for matrix in hand.turns(pose)[1:]]}


def told(name):
    lines, found = [], poses_of(name)
    rows = [f'  "{grip}": ' + json.dumps(written(hand, pose, start_turn, report["point"] if grip == "support" else None)) for grip, (hand, pose, report, start_turn) in found.items()]
    if WEAPONS[name].get("support") == "mirror":
        # The other pistol is a copy to the left.
        hand, pose, _, start_turn = found["grip"]
        what = written(hand, pose, start_turn)
        what.update(side="left", at=[round(-what["at"][0] - PAIR, 4), *what["at"][1:]])
        for turned in (what["turn"], *what["fingers"]):
            turned[1], turned[2] = -turned[1], -turned[2]
        rows.append('  "support": ' + json.dumps(what))
    with open(os.path.join(folder_of(name), name + ".grips.json"), "w", encoding="utf-8") as file:
        file.write("{\n" + ",\n".join(rows) + "\n}\n")
    for grip, (_, _, what, _) in found.items():
        worst = sorted(what["gaps"].items(), key=lambda entry: -entry[1])[:4]
        lines.append(f"{name:18s}{grip:10s} deep {what['deep']:4.1f} mm ({what['who'][5:]}), touching {what['touching']:.0%}, gaps " + ", ".join(f"{k} {v:.1f}" for k, v in worst))
    return "\n".join(lines)


def main():
    names = [name for name in sys.argv[1:] if not name.startswith("--")] or list(WEAPONS)
    with multiprocessing.Pool(4) as pool:
        for lines in pool.imap_unordered(told, names, 1):
            print(lines, flush=True)


if __name__ == "__main__":
    main()
