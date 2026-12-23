"""Small things that make the weapons look used and built: openings with a visible bolt, screws, seams, numbers and eyes for a sling."""
import zlib

from modeling import *  # noqa: F403

# Opening on the right side: middle (y, z), length, height, distance from the middle of the weapon.
PORTS = {
    "pistol_standard": (0.03, 0.053, 0.034, 0.0095, 0.0143), "pistol_burst": (0.024, 0.054, 0.036, 0.0095, 0.0153), "pistol_silenced": (0.026, 0.053, 0.034, 0.0095, 0.014), "pistol_auto": (0.028, 0.054, 0.038, 0.0095, 0.0156),
    "shotgun_pump": (0.03, 0.048, 0.07, 0.02, 0.0191), "shotgun_semi": (0.03, 0.05, 0.075, 0.021, 0.0194), "shotgun_auto": (0.03, 0.062, 0.08, 0.02, 0.0236),
    "smg_compact": (0.03, 0.057, 0.05, 0.016, 0.0196), "smg_fast": (0.02, 0.06, 0.05, 0.017, 0.0216), "smg_silenced": (0.028, 0.056, 0.05, 0.016, 0.0189), "smg_large": (0.04, 0.056, 0.09, 0.017, 0.0203), "smg_piercing": (0.02, 0.062, 0.06, 0.016, 0.0216),
    "rifle_budget": (0.03, 0.054, 0.08, 0.018, 0.0216), "rifle_budget_b": (-0.15, 0.052, 0.06, 0.018, 0.0236), "rifle_burst": (0.03, 0.06, 0.06, 0.017, 0.0186), "rifle_allround": (0.03, 0.06, 0.06, 0.017, 0.0186),
    "rifle_heavy": (-0.005, 0.054, 0.11, 0.018, 0.0216), "rifle_silenced": (0.03, 0.06, 0.06, 0.017, 0.0189), "rifle_scoped": (0.03, 0.056, 0.066, 0.017, 0.0206),
    "sniper_light": (0.03, 0.06, 0.07, 0.014, 0.0171), "sniper_heavy": (0.045, 0.058, 0.09, 0.016, 0.0186), "sniper_auto": (0.035, 0.06, 0.085, 0.018, 0.0216), "sniper_auto_b": (0.04, 0.06, 0.08, 0.019, 0.0216),
    "mg_light": (0.03, 0.062, 0.08, 0.018, 0.0226), "mg_medium": (0.05, 0.058, 0.1, 0.02, 0.0276),
}

# Screws: half thickness of the part, radius, places (y, z).
PINS = {
    "pistol_standard": (0.0146, 0.0022, [(-0.024, -0.002), (0.06, 0.0265)]), "pistol_revolver": (0.0092, 0.0024, [(-0.03, 0.03), (0.046, 0.0225), (-0.036, 0.062)]),
    "shotgun_pump": (0.0181, 0.0034, [(-0.03, 0.022), (0.078, 0.018), (-0.075, 0.045)]), "smg_compact": (0.0161, 0.003, [(0.008, 0.024), (0.108, 0.014)]),
    "rifle_allround": (0.0151, 0.0032, [(-0.083, 0.0295), (0.085, 0.012), (0.085, -0.012)]), "rifle_heavy": (0.0181, 0.0032, [(-0.09, 0.034), (0.0, 0.024), (0.094, 0.024), (0.12, 0.05)]),
    "sniper_heavy": (0.0201, 0.0036, [(-0.09, 0.024), (0.1, 0.016), (0.16, 0.026), (0.3, 0.024)]),
}

# Gaps between two parts: half thickness, lines (y0, z0, y1, z1).
SEAMS = {
    "pistol_standard": (0.0136, [(0.1, 0.034, 0.1, 0.058)]), "shotgun_pump": (0.0181, [(-0.045, 0.01, -0.045, 0.066), (0.085, 0.004, 0.085, 0.066)]),
    "smg_compact": (0.0181, [(-0.095, 0.037, -0.095, 0.071), (0.105, 0.037, 0.105, 0.071)]), "rifle_allround": (0.0171, [(-0.07, 0.039, -0.07, 0.075), (0.1, 0.039, 0.1, 0.075)]),
    "rifle_heavy": (0.0181, [(-0.11, 0.0635, 0.11, 0.0655), (0.125, 0.012, 0.125, 0.07)]), "sniper_heavy": (0.0171, [(-0.095, 0.039, -0.095, 0.071), (0.13, 0.039, 0.13, 0.071)]),
    "pistol_revolver": (0.0091, [(-0.02, 0.07, 0.048, 0.07)]),
}

# Number on the left side: y, z, height of the letters, half thickness.
NUMBERS = {
    "pistol_standard": (0.05, 0.046, 0.0062, 0.0136), "pistol_revolver": (0.12, 0.0455, 0.006, 0.0068), "shotgun_pump": (0.035, 0.05, 0.0085, 0.0181), "smg_compact": (0.03, 0.055, 0.008, 0.0181),
    "rifle_allround": (0.02, 0.0585, 0.0085, 0.0171), "rifle_heavy": (0.06, 0.052, 0.0085, 0.0181), "sniper_heavy": (0.05, 0.057, 0.009, 0.0171),
}

LOOPS = {
    "shotgun_pump": [(-0.3, -0.083), (0.5, 0.0)], "smg_compact": [(-0.13, 0.028)], "rifle_allround": [(-0.27, -0.044), (0.355, 0.026)], "rifle_heavy": [(-0.3, -0.073), (0.352, 0.012)], "sniper_heavy": [(-0.3, -0.053), (0.33, -0.004)],
}


# Weapons whose own builder already has all of this.
REWORKED = ("rifle_allround", "pistol_standard", "shotgun_pump", "rifle_heavy", "rifle_budget", "rifle_budget_b", "rifle_burst", "rifle_silenced", "rifle_scoped", "pistol_revolver", "pistol_burst", "pistol_dual", "pistol_silenced", "pistol_auto", "shotgun_sawed", "shotgun_semi", "shotgun_auto", "smg_compact", "smg_cheap", "smg_fast", "smg_silenced", "smg_large", "smg_piercing", "sniper_light", "sniper_heavy", "sniper_auto", "sniper_auto_b", "sniper_lever", "mg_light", "mg_medium", "mg_heavy")


def details(name, m):
    parts = []
    if name in REWORKED:
        return parts
    if name in PORTS:
        y, z, length, height, x = PORTS[name]
        parts.append(port(y - length / 2, y + length / 2, z - height / 2, z + height / 2, x, m["metal"], m["dark"], m["steel"]))
    if name in PINS:
        x, radius, places = PINS[name]
        parts.append(pins(places, x, radius, m["steel"], m["dark"]))
    if name in SEAMS:
        x, lines = SEAMS[name]
        parts += [seam(*line, x, m["dark"]) for line in lines]
    if name in NUMBERS:
        y, z, size, x = NUMBERS[name]
        # Always the same number for the same weapon.
        parts.append(marking(f"SZ {zlib.crc32(name.encode()) % 9000 + 1000}", y, z, size, x, m["mark_light"]))
    parts += [loop(y, z, m["steel"]) for y, z in LOOPS.get(name, [])]
    return list(_flat(parts))


def _flat(parts):
    for part in parts:
        if isinstance(part, (list, tuple)):
            yield from _flat(part)
        else:
            yield part
