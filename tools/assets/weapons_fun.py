"""Weapons that nobody has to take seriously, for the mod "fun". Built by weapons.py."""
import math

from mathutils import Matrix

from modeling import *  # noqa: F403
from weapons_more import dot_sight, grip, move, upright


def rubber_chicken(m):
    """Held by the legs. The head swings in front."""
    parts = [
        lathe([(0.06, 0.006), (0.075, 0.024), (0.12, 0.043), (0.17, 0.046), (0.22, 0.034), (0.26, 0.02), (0.33, 0.0145), (0.36, 0.018), (0.385, 0.024), (0.41, 0.022), (0.428, 0.01), (0.431, 0.002)], 0, m["yellow"], sides=40),
        # Beak, open as if it shouted
        lathe([(0.42, 0.012), (0.44, 0.008), (0.465, 0.001)], 0.008, m["orange"], sides=16), lathe([(0.418, 0.01), (0.435, 0.0065), (0.452, 0.001)], -0.008, m["orange"], sides=16),
        plate([(0.36, 0.014), (0.364, 0.034), (0.372, 0.026), (0.38, 0.042), (0.39, 0.03), (0.4, 0.04), (0.41, 0.016)], 0.008, m["red"], 0.003, 3), plate([(0.396, -0.018), (0.412, -0.016), (0.41, -0.04), (0.402, -0.046), (0.395, -0.036)], 0.01, m["red"], 0.004, 3),
        plate([(0.07, 0.014), (0.03, 0.046), (0.044, 0.05), (0.05, 0.062), (0.062, 0.056), (0.1, 0.034)], 0.02, m["yellow"], 0.006, 3),
    ]
    for side in (-1, 1):
        parts += [peg((side * 0.019, 0.398, 0.01), 0.0068, 0.006, m["white"], sides=20, bevel=0.002), peg((side * 0.0222, 0.4, 0.01), 0.003, 0.004, m["metal"], sides=14), plate([(0.1, 0.012), (0.12, 0.026), (0.19, 0.02), (0.23, -0.006), (0.18, -0.014), (0.12, -0.01)], 0.012, m["yellow"], 0.005, 3, x=side * 0.044)]
        leg = lathe([(-0.09, 0.0062), (0.08, 0.0075)], 0, m["orange"], side * 0.012, sides=16, bevel=0.002)
        parts.append(leg)
        for a in (-0.5, 0.0, 0.5):
            toe = lathe([(-0.036, 0.003), (0.0, 0.0052)], 0, m["orange"], 0, sides=12, bevel=0.001)
            parts.append(move(toe, Matrix.Translation((side * 0.012, -0.088, 0)) @ Matrix.Rotation(a, 4, "X") @ Matrix.Rotation(side * 0.25, 4, "Z")))
    return parts, (0, 0.45, 0.0), None


def confetti_cannon(m):
    parts = [
        grip(m, m["blue"]), trigger(0.02, 0.014, m["metal"], m["yellow"], 0.007), lathe([(-0.12, 0.03), (-0.112, 0.036), (0.06, 0.036), (0.07, 0.042), (0.3, 0.054), (0.33, 0.066), (0.338, 0.066), (0.34, 0.062)], 0.054, m["pink"], hole=0.05, sides=56),
        lathe([(-0.15, 0.01), (-0.14, 0.022), (-0.118, 0.024)], 0.054, m["yellow"], sides=40), rail(-0.08, 0.04, 0.089, m["blue"]), dot_sight(m, -0.02, 0.096),
        plate([(0.17, 0.012), (0.21, 0.01), (0.204, -0.056), (0.196, -0.068), (0.18, -0.068), (0.172, -0.056)], 0.028, m["blue"], 0.008, 3), box((0, 0.0, 0.02), (0.03, 0.14, 0.014), m["yellow"], 0.004),
    ]
    for i, color in enumerate(("yellow", "blue", "green", "orange")):
        y = 0.09 + i * 0.055
        radius = 0.042 + (y - 0.07) * 0.0522
        parts.append(lathe([(y, radius + 0.0004), (y + 0.001, radius + 0.0022), (y + 0.017, radius + 0.003), (y + 0.018, radius + 0.0012)], 0.054, m[color], sides=56))
    colors = ("yellow", "blue", "green", "red", "white", "orange")
    for i in range(26):
        # What is about to fly out
        a, r = i * 2.4, 0.011 * math.sqrt(i)
        parts.append(move(box((0, 0, 0), (0.013, 0.002, 0.009), m[colors[i % 6]], 0.0004, i * 37 % 60, 1), Matrix.Translation((r * math.cos(a), 0.312 + (i * 7 % 5) * 0.003, 0.054 + r * math.sin(a))) @ Matrix.Rotation(i * 0.9, 4, "Y")))
    return parts, (0, 0.342, 0.054), (0, 0.19, -0.03)


def paint_gun(m):
    body = [(-0.1, 0.03), (-0.1, 0.06), (-0.088, 0.072), (0.12, 0.072), (0.128, 0.064), (0.128, 0.024), (0.05, 0.012), (-0.04, 0.012)]
    parts = [
        plate(body, 0.034, m["blue"], 0.007, 3), grip(m, m["polymer"], 0.016), trigger(0.018, 0.012, m["metal"], m["polymer"], 0.007), lathe([(0.12, 0.0145), (0.4, 0.0135), (0.404, 0.0125)], 0.048, m["metal"], hole=0.01, sides=40),
        # Hopper full of paint balls
        upright(lathe([(0.095, 0.02), (0.1, 0.036), (0.125, 0.044), (0.15, 0.04), (0.16, 0.026)], 0, m["polymer"], sides=40)), upright(lathe([(0.066, 0.013), (0.1, 0.013)], 0, m["metal"])), upright(lathe([(0.158, 0.027), (0.166, 0.027), (0.169, 0.022)], 0, m["orange"], sides=40)),
        # Air bottle behind the grip
        lathe([(-0.31, 0.014), (-0.304, 0.026), (-0.29, 0.03), (-0.15, 0.03), (-0.13, 0.022), (-0.118, 0.012), (-0.096, 0.012)], 0.03, m["green"], sides=40), lathe([(-0.24, 0.0304), (-0.21, 0.0304)], 0.03, m["white"], sides=40),
        plate([(0.09, 0.02), (0.124, 0.022), (0.118, -0.05), (0.11, -0.062), (0.094, -0.062), (0.088, -0.05)], 0.026, m["polymer"], 0.007, 3), box((0.0, 0.37, 0.066), (0.004, 0.012, 0.008), m["orange"], 0.001),
    ]
    for i in range(6):
        for a in (45, 135, 225, 315):
            hole = move(peg((0, 0, 0.0128), 0.0034, 0.0025, m["polymer"], axis="Z", sides=14), Matrix.Translation((0, 0.25 + i * 0.022, 0.048)) @ Matrix.Rotation(math.radians(a), 4, "Y"))
            parts.append(hole)
    for i, color in enumerate(("pink", "yellow", "green", "orange", "pink")):
        parts.append(move(peg((0, 0, 0), 0.0085, 0.004, m[color], sides=18, bevel=0.0015), Matrix.Translation((0.0185, -0.06 + i * 0.03, 0.046 + (i % 2) * 0.008))))
    return parts, (0, 0.406, 0.048), (0, 0.105, -0.03)


def _potato(m, y, x=0.0, z=0.0, scale=1.0):
    body = lathe([(-0.045, 0.004), (-0.04, 0.017), (-0.022, 0.027), (0.005, 0.03), (0.028, 0.025), (0.043, 0.012), (0.046, 0.003)], 0, m["tan"], sides=32)
    body.data.transform(Matrix.Translation((x, y, z)) @ Matrix.Rotation(0.25, 4, "Z") @ Matrix.Diagonal((scale * 1.08, scale, scale * 0.86, 1)))
    parts = [body]
    for a, along in ((0.4, -0.02), (2.2, 0.015), (3.7, -0.008), (5.2, 0.022), (1.2, 0.03)):
        eye = peg((0, 0, 0), 0.0028 * scale, 0.0015, m["wood"], axis="Z", sides=10)
        parts.append(move(eye, Matrix.Translation((x + 0.0285 * scale * math.sin(a), y + along * scale, z + 0.0238 * scale * math.cos(a))) @ Matrix.Rotation(a, 4, "Y")))
    return parts


def potato_launcher(m):
    """Plumbing pipes, a gas lighter and a potato."""
    parts = [
        lathe([(-0.26, 0.044), (-0.254, 0.05), (-0.226, 0.05), (-0.22, 0.044), (0.06, 0.044), (0.066, 0.05), (0.1, 0.05), (0.14, 0.036), (0.15, 0.036)], 0.05, m["white"], sides=48), lathe([(0.145, 0.0315), (0.52, 0.0315), (0.522, 0.03)], 0.05, m["white"], hole=0.027, sides=48), lathe([(0.49, 0.036), (0.512, 0.036)], 0.05, m["white"], hole=0.03, sides=48, bevel=0.002),
        grip(m, m["wood"], 0.012), trigger(0.02, 0.0, m["metal"], m["metal"], 0.007), box((0, 0.0, 0.008), (0.034, 0.11, 0.012), m["wood"], 0.003), _potato(m, 0.505, 0, 0.05, 0.86),
        peg((0.05, -0.1, 0.05), 0.011, 0.03, m["red"], sides=24), peg((0.067, -0.1, 0.05), 0.0055, 0.01, m["metal"]), tube(-0.1, 0.02, 0.0025, 0.012, m["red"], x=0.034),
        plate([(0.24, 0.03), (0.28, 0.03), (0.272, -0.046), (0.264, -0.058), (0.25, -0.058), (0.242, -0.046)], 0.03, m["wood"], 0.009, 3), dot_sight(m, 0.02, 0.092),
    ]
    for y, radius in ((-0.17, 0.045), (-0.02, 0.045), (0.26, 0.0325), (0.4, 0.0325)):
        # Tape and clamps hold everything together.
        parts.append(lathe([(y, radius - 0.0005), (y + 0.001, radius + 0.0012), (y + 0.027, radius + 0.0012), (y + 0.028, radius - 0.0005)], 0.05, m["grey"] if y < 0.2 else m["steel"], sides=48))
    parts.append(box((0, 0.26 + 0.014, 0.085), (0.016, 0.012, 0.012), m["steel"], 0.002))
    return parts, (0, 0.55, 0.05), (0, 0.26, -0.02)


def potato(m):
    return _potato(m, 0), (0, 0.04, 0), None


WEAPONS = [rubber_chicken, confetti_cannon, paint_gun, potato_launcher]
WITHOUT_LEFT_HAND = [rubber_chicken]
OBJECTS = [potato]
