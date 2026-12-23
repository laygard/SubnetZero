"""Shotguns of the base game. Own designs: each one mixes features that are common in its class."""
from weapon_parts import *  # noqa: F403


def wood_stock(m, material="wood", toe=-0.094, comb=0.034, end=-0.366, front=-0.045, width=0.041, wrist=0.031, knob=-0.056, checker="checker", top=0.046):
    """Stock with a half pistol grip: slim neck for the hand, full cheek, drop at the heel."""
    rows = [
        S(end, toe, comb, width * 0.80, 0.014, width * 0.84, 0.016), S(end + 0.03, toe + 0.007, comb + 0.001, width * 0.84, 0.0145, width * 0.94, 0.0175), S(end * 0.66, toe * 0.72, comb + 0.001, width * 0.74, 0.014, width, 0.019), S(end * 0.42, -0.05, comb - 0.002, width * 0.68, 0.0135, width * 0.92, 0.018),
        S(-0.108, -0.049, 0.0265, wrist * 0.98, 0.0145, wrist * 1.05, 0.0155), S(-0.085, knob, 0.0255, wrist * 0.97, 0.0148, wrist * 1.0, 0.015), S(-0.066, knob, 0.0285, wrist * 0.97, 0.0148, wrist * 0.98, 0.0145), S(-0.052, knob * 0.68, 0.034, wrist * 0.98, 0.0145, wrist, 0.0145), S(-0.038, -0.018, 0.0405, wrist, 0.0135, wrist * 1.02, 0.0135),
        S(front + 0.025, 0.0, top, wrist * 1.08, 0.011, wrist * 1.08, 0.0095)]
    item = body(rows, m[material], 5, 5, 0.0015)
    if checker:
        paint(item, m[checker], lambda p, n: abs(n.x) > 0.55 and -0.102 < p.y < -0.042 and -0.047 < p.z - 0.55 * (p.y + 0.07) < 0.020)
    return item


def tube_cap(m, y, radius, z, material="park"):
    return knurled([(y, radius * 0.95), (y + 0.001, radius), (y + 0.013, radius), (y + 0.016, radius * 0.86), (y + 0.0165, radius * 0.4)], z, m[material], teeth=24, depth=0.0007)


def shotgun_pump(m):
    """Repeating shotgun with a wooden stock and a grooved slide handle."""
    axis, low = 0.0525, 0.0205
    receiver = body([S(-0.098, 0.016, 0.0505, 0.026, 0.008, 0.026, 0.004, 0.0), S(-0.088, 0.008, 0.0585, 0.0325, 0.0105, 0.0335, 0.004), S(-0.066, 0.0045, 0.0665, 0.0352, 0.0125, 0.0352, 0.004), S(-0.04, 0.004, 0.0688, 0.0356, 0.013, 0.0356, 0.004), S(0.104, 0.004, 0.0688, 0.0356, 0.013, 0.0356, 0.004), S(0.111, 0.0048, 0.0675, 0.034, 0.012, 0.034, 0.004)], m["blued"], steps=5)
    cut(receiver, slot(0.036, 0.004, 0.09, 0.012, depth=0.0205, r=0.004))
    parts = [ejection_port(receiver, 0.002, 0.079, 0.0415, 0.0615, 0.0178, m, cover=False, r=0.004, split=0.8)]
    parts += [box((0, 0.036, 0.0075), (0.0195, 0.088, 0.002), m["steel"], 0.0006, -2), joint(-0.045, 0.0085, 0.11, 0.0085, 0.0176, m)]
    # Trigger group from below, held by two pins
    parts += [plate([(-0.06, 0.012), (-0.012, 0.012), (-0.012, 0.0015), (-0.05, 0.0015), (-0.062, 0.004)], 0.0215, m["park"], 0.002, 2), trigger_set(-0.006, 0.0035, m, "park", 0.0072, 0.032, 0.0585, 0.0034, 0.0135, "steel", foot=0.05), peg((0, 0.0605, 0.0065), 0.0035, 0.0262, m["steel"], sides=20), peg((0, 0.0605, 0.0065), 0.0022, 0.0274, m["red"], sides=20)]
    for y, z in ((-0.047, 0.0165), (0.012, 0.0165)):
        parts.append(pin(y, z, 0.0178, m, 0.0032))
    parts += [wood_stock(m), pad(-0.366, -0.0945, 0.035, 0.0345, m, thick=0.017, grooves=5, r=0.0145)]
    # Barrel, magazine tube and its clamp
    parts += [barrel([(0.1, 0.0148), (0.125, 0.0146), (0.165, 0.0125), (0.35, 0.0116), (0.6, 0.0110)], axis, m["blued"], 0.0092, sides=36), lathe([(0.1, 0.0128), (0.53, 0.0128)], low, m["blued"], sides=32), tube_cap(m, 0.528, 0.0138, low)]
    clamp = body([S(0.5, low - 0.0165, axis + 0.0128, 0.0262, 0.011, 0.0325, 0.0135), S(0.515, low - 0.0165, axis + 0.0128, 0.0262, 0.011, 0.0325, 0.0135)], m["park"], steps=5)
    cut(clamp, slot(0.5, (axis + low) / 2 + 0.0005, 0.06, 0.0034, x=0.0175, depth=0.0125, r=0.0005), slot(0.5, (axis + low) / 2 + 0.0005, 0.06, 0.0034, x=-0.0175, depth=0.0125, r=0.0005))
    parts += [clamp, bolt_head(0.5075, (axis + low) / 2 - 0.0045, 0.0148, m, 0.0032), sling_eye(0.5075, low - 0.0155, m)]
    # Slide handle with its two bars that reach into the receiver
    rows = [S(0.196, low - 0.014, low + 0.0165, 0.036, 0.010, 0.036, 0.012), S(0.204, low - 0.0175, low + 0.0185, 0.0418, 0.012, 0.0418, 0.0145)]
    for i in range(9):
        y = 0.219 + i * 0.0165
        rows += [S(y, low - 0.0195, low + 0.0195, 0.0446, 0.0125, 0.0452, 0.0155), S(y + 0.0011, low - 0.0177, low + 0.0186, 0.0412, 0.0118, 0.0418, 0.0145), S(y + 0.0046, low - 0.0177, low + 0.0186, 0.0412, 0.0118, 0.0418, 0.0145), S(y + 0.0057, low - 0.0195, low + 0.0195, 0.0446, 0.0125, 0.0452, 0.0155)]
    rows += [S(0.374, low - 0.019, low + 0.019, 0.0436, 0.0125, 0.0442, 0.015), S(0.384, low - 0.0165, low + 0.0165, 0.0385, 0.011, 0.0385, 0.0135)]
    parts.append(body(rows, m["wood"], steps=5, cap=0.002))
    parts += [lathe([(0.383, 0.0158), (0.3835, 0.0166), (0.389, 0.0166), (0.3895, 0.0156)], low, m["park"], sides=32)]
    for side in (-1, 1):
        parts.append(box((side * 0.0142, 0.155, low + 0.004), (0.0026, 0.1, 0.0098), m["steel"], 0.0006))
    parts += [body([S(0.584, axis + 0.0098, axis + 0.0128, 0.0064, 0.001), S(0.597, axis + 0.0098, axis + 0.0128, 0.0064, 0.001)], m["blued"]), lathe([(-0.0024, 0.0006), (-0.0018, 0.0016), (0, 0.0023), (0.0018, 0.0016), (0.0024, 0.0006)], 0, m["brass"], sides=16)]
    shift(parts[-1], y=0.5905, z=axis + 0.0142)
    parts += [body([S(-0.03, 0.0682, 0.0705, 0.0072, 0.0009), S(0.1, 0.0682, 0.0705, 0.0072, 0.0009)], m["blued"]), number("shotgun_pump", 0.045, 0.031, 0.0068, 0.0179, m), sling_eye(-0.315, -0.082, m, turn=-9)]
    cut(parts[-3], box((0, 0.035, 0.0712), (0.0028, 0.2, 0.0022), m["blued"], 0.0))
    return parts, (0, 0.601, axis), (0, 0.29, 0.002)
