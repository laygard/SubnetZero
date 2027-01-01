"""Trial for pictures: some weapons once more, heavier and darker. Nothing of it is in the game.

    python3.13 tools/assets/weapons_mean.py black|battle|savage folder [--shapes --preview folder] weapon...

black: everything dull black, a little blood red. battle: bare steel, worn down to the metal at all edges, scorched at the muzzle.
savage: black with deep bright gashes and dark red, blades, fangs at the muzzle and plates of armour with teeth."""
import functools
import math
import sys

import bpy  # noqa: F401, mathutils comes with it
from mathutils import Matrix

import weapons
from modeling import surface
from weapon_parts import S, barrel, body, box, cap_screw, cut, lathe, move, plate, prism
from weapons_carbines import AXIS

STYLE = sys.argv.pop(1)
usual = weapons.surfaces


def finishes():
    m = usual()
    if STYLE == "black":
        black, edge = (0.0095, 0.0095, 0.0105), (0.115, 0.115, 0.12)
        for name in ("metal", "park", "grey_metal", "aluminium"):
            m[name] = surface("metal", black, 0.5, 0.6, 0.55, edge, bump=0.00006, bump_scale=1400, rounding=0.0006, touch=0.35, dusty=0.25)
        m["blued"] = surface("metal", (0.007, 0.007, 0.008), 0.36, 0.8, 0.6, (0.16, 0.16, 0.17), bump=0.00003, pattern="brushed", rounding=0.0006, touch=0.3, dusty=0.2)
        for name in ("steel", "bright", "knurl"):
            m[name] = surface("steel", (0.05, 0.05, 0.054), 0.34, 1.0, 0.6, (0.3, 0.3, 0.31), bump=0.00003, rounding=0.0005, dusty=0.3)
        for name in ("polymer", "earth", "wood", "checker"):
            m[name] = surface("polymer", (0.0085, 0.0085, 0.009), 0.72, 0.0, 0.4, (0.06, 0.06, 0.06), bump=0.00016, bump_scale=1100, rounding=0.0007, touch=0.5, dusty=0.3)
        m["accent"] = surface("metal", (0.2, 0.004, 0.004), 0.38, 0.5, 0.7, (0.25, 0.22, 0.22), bump=0.00003, rounding=0.0005, dusty=0.3)
    elif STYLE == "savage":
        for name in ("metal", "park", "grey_metal", "aluminium"):
            m[name] = surface("metal", (0.009, 0.0088, 0.0092), 0.44, 0.85, 1.0, (0.5, 0.49, 0.47), bump=0.00007, bump_scale=1100, rounding=0.0008, touch=0.9, dusty=0.5)
        m["blued"] = surface("metal", (0.006, 0.006, 0.007), 0.3, 0.9, 1.0, (0.52, 0.51, 0.5), bump=0.00006, pattern="brushed", rounding=0.0008, touch=0.7, dusty=0.4)
        for name in ("steel", "bright", "knurl"):
            m[name] = surface("steel", (0.16, 0.155, 0.15), 0.3, 1.0, 0.9, (0.6, 0.59, 0.57), bump=0.00005, pattern="brushed", rounding=0.0006, dusty=0.5)
        for name in ("polymer", "wood", "checker"):
            m[name] = surface("polymer", (0.0045, 0.0043, 0.0043), 0.78, 0.0, 0.8, (0.09, 0.085, 0.08), bump=0.00014, bump_scale=1200, rounding=0.0009, touch=0.7, dusty=0.4)
        m["earth"] = m["accent"] = surface("metal", (0.13, 0.0022, 0.0026), 0.36, 0.55, 1.0, (0.42, 0.38, 0.36), bump=0.00005, bump_scale=1100, rounding=0.0008, touch=0.8, dusty=0.4)
        m["blade"] = surface("steel", (0.03, 0.03, 0.032), 0.36, 1.0, 0.8, (0.6, 0.59, 0.57), bump=0.00005, pattern="brushed", rounding=0.0006, dusty=0.3)
        m["edge"] = surface("steel", (0.52, 0.51, 0.5), 0.2, 1.0, 0.5, (0.75, 0.74, 0.72), bump=0.00003, pattern="brushed", rounding=0.0003)
    else:
        for name in ("metal", "park", "grey_metal", "aluminium"):
            m[name] = surface("metal", (0.085, 0.078, 0.07), 0.42, 0.95, 1.0, (0.62, 0.59, 0.54), bump=0.00012, bump_scale=800, rounding=0.0009, touch=1.0, dusty=0.9)
        m["blued"] = surface("metal", (0.055, 0.045, 0.042), 0.34, 0.95, 1.0, (0.55, 0.53, 0.5), bump=0.00008, pattern="brushed", rounding=0.0009, touch=0.8, dusty=0.8)
        for name in ("polymer", "earth"):
            m[name] = surface("polymer", (0.021, 0.0185, 0.016), 0.8, 0.0, 0.9, (0.15, 0.135, 0.115), bump=0.00025, bump_scale=900, rounding=0.0008, touch=0.8)
        m["wood"] = m["checker"] = surface("wood", (0.035, 0.019, 0.011), 0.5, 0.0, 0.9, (0.19, 0.105, 0.055), ((0.006, 0.004, 0.003), 42.0, 0.14), bump=0.0002, pattern="rings", rounding=0.0008, touch=0.8)
        m["accent"] = surface("steel", (0.36, 0.34, 0.31), 0.34, 1.0, 0.6, (0.72, 0.7, 0.66), bump=0.00006, pattern="brushed", rounding=0.0005)
    return m


def around(item, angle, z):
    """Turns a part about the barrel."""
    return move(item, Matrix.Translation((0, 0, z)) @ Matrix.Rotation(math.radians(angle), 4, "Y") @ Matrix.Translation((0, 0, -z)))


def brake(m, y0, length, radius, z, bore, teeth=6, chambers=3):
    """Muzzle with eight sides, deep chambers left and right and teeth in front."""
    end = y0 + length
    block = barrel([(y0, radius * 0.78), (y0 + 0.006, radius), (end - 0.0015, radius), (end, radius * 0.95)], z, m["park"], bore, sides=8)
    step = (length - 0.026) / chambers
    holes = [box((side * radius, y0 + 0.0125 + step * (i + 0.5), z), (radius * 1.25, step * 0.58, radius * 1.05), None, 0.0, -18) for side in (-1, 1) for i in range(chambers)]
    holes += [box((0, y0 + 0.0125 + step * (i + 0.5), z + radius), (radius * 0.7, step * 0.34, radius * 0.9), None, 0.0) for i in range(chambers)]
    cut(block, *holes, *[around(box((0, end, z + radius), (radius * 0.52, 0.013, radius * 1.1), None, 0.0), 360 * i / teeth + 30, z) for i in range(teeth)])
    return [block, lathe([(y0 - 0.0045, radius * 0.74), (y0 - 0.004, radius * 0.86), (y0 - 0.0008, radius * 0.86), (y0, radius * 0.74)], z, m["accent"], sides=32)]


def heavy_barrel(m, y0, y1, radius, z, bore, flutes=6):
    tube = barrel([(y0, radius * 0.88), (y0 + 0.003, radius), (y1 - 0.004, radius), (y1, radius * 0.86)], z, m["blued"], bore, sides=48)
    return cut(tube, *[around(lathe([(y0 + 0.014, 0.0005), (y0 + 0.019, radius * 0.3), (y1 - 0.019, radius * 0.3), (y1 - 0.014, 0.0005)], z + radius * 1.08, None, sides=12), 360 * i / flutes, z) for i in range(flutes)])


def rifle_allround(m, parts):
    end = 0.5235 + 0.082
    return [*parts[:-1], heavy_barrel(m, 0.4, 0.521, 0.0138, AXIS, 0.003), *brake(m, 0.5265, 0.082, 0.0185, AXIS, 0.0062)], (0, end, AXIS)


def pistol_standard(m, parts):
    z, y0, y1 = 0.0475, 0.1305, 0.176
    low, high = 0.0315, 0.0655
    block = body([S(y0, low, high, 0.0285, 0.0026, 0.0285, 0.002), S(y1 - 0.004, low, high, 0.0285, 0.0026, 0.0285, 0.002), S(y1, low + 0.0015, high - 0.0015, 0.0255, 0.0026, 0.0255, 0.002)], m["park"], steps=2)
    cut(block, lathe([(y0 - 0.01, 0.0068), (y1 + 0.01, 0.0068)], z, None, sides=24), *[box((0, y0 + 0.0105 + i * 0.0115, high), (0.0135, 0.0058, 0.02), None, 0.0) for i in range(3)],
        *[box((side * 0.0145, y0 + 0.0105 + i * 0.0115, z + 0.001), (0.0058, 0.0058, 0.0185), None, 0.0, -16) for side in (-1, 1) for i in range(3)],
        *[box((x, y1, edge), (0.0042, 0.011, 0.009), None, 0.0) for x in (-0.0075, 0, 0.0075) for edge in (low, high)], *[box((side * 0.0142, y1, height), (0.007, 0.011, 0.0042), None, 0.0) for side in (-1, 1) for height in (z - 0.0055, z + 0.0055)])
    line = body([S(y0 - 0.0012, low + 0.0008, high - 0.0008, 0.0272, 0.0024, 0.0272, 0.002), S(y0 + 0.0008, low + 0.0008, high - 0.0008, 0.0272, 0.0024, 0.0272, 0.002)], m["accent"], steps=2)
    return [*parts, block, line, *cap_screw(y0 + 0.006, low + 0.0045, 0.0141, m, 0.0023, 1), *cap_screw(y0 + 0.006, low + 0.0045, 0.0141, m, 0.0023, -1)], (0, y1 + 0.001, z)


def shotgun_pump(m, parts):
    z = 0.0525
    # Shield against the heat with long openings, held by two bands
    shield = barrel([(0.135, 0.0182), (0.137, 0.019), (0.494, 0.019), (0.496, 0.0182)], z, m["park"], 0.0172, sides=48)
    cut(shield, lathe([(0.12, 0.0172), (0.51, 0.0172)], z, None, sides=48), box((0, 0.3, z - 0.0165), (0.06, 0.4, 0.02), None, 0.0), *[around(box((0, 0.166 + i * 0.0325, z + 0.018), (0.0062, 0.021, 0.008), None, 0.0019), angle, z) for i in range(9) for angle in (-64, -22, 22, 64)])
    bands = [barrel([(y, 0.0192), (y + 0.0008, 0.0203), (y + 0.0082, 0.0203), (y + 0.009, 0.0192)], z, m["accent"], 0.0185, sides=48) for y in (0.1415, 0.4725)]
    for band in bands:
        cut(band, box((0, 0.3, z - 0.0165), (0.06, 0.5, 0.02), None, 0.0))
    return [*parts, shield, *bands, *brake(m, 0.585, 0.078, 0.0205, z, 0.0098, 8)], (0, 0.664, z)


def fangs(m, y, length, radius, z, count, first=0.0):
    """Crown of pointed teeth around the muzzle."""
    teeth = [plate([(y - 0.006, z + radius - 0.0052), (y - 0.006, z + radius), (y + length * 0.35, z + radius + 0.0012), (y + length, z + radius - 0.0035), (y + length * 0.45, z + radius - 0.0048)], radius * 0.5, m["steel"], 0.0011, 2) for _ in range(count)]
    return [around(tooth, first + 360 * i / count, z) for i, tooth in enumerate(teeth)]


def blade(m, y0, y1, top, height, x=0.0, thick=0.0042, teeth=5):
    """Bayonet under the barrel: sharp below, saw teeth on the back, point in front."""
    low = top - height
    back = [(y0 + (y1 - y0) * 0.52 * (i + part) / teeth, top - depth) for i in range(teeth) for part, depth in ((0, 0), (0.62, 0), (0.95, height * 0.24))]
    core = plate([(y0, low + height * 0.3), *back, (y0 + (y1 - y0) * 0.56, top), (y1 - 0.012, top - height * 0.3), (y1 - 0.004, low + height * 0.42), (y1 - 0.03, low + height * 0.3)], thick, m["blade"], 0.0007, 1, x=x)
    # The ground edge is thinner and bright
    edge = plate([(y0, low + height * 0.34), (y1 - 0.029, low + height * 0.34), (y1 - 0.012, low + height * 0.5), (y1, low + height * 0.42), (y1 - 0.022, low + height * 0.06), (y1 - 0.05, low), (y0 + 0.006, low + height * 0.05)], thick * 0.42, m["edge"], thick * 0.16, 1, x=x)
    return [core, edge]


def scales(m, y0, y1, low, high, x, count, lean=0.014, thick=0.0032, material="metal", tip=0.0):
    """Overlapping plates of armour on both sides, each with a point towards the front."""
    parts, step = [], (y1 - y0) / count
    middle = (low + high) / 2
    for side in (-1, 1):
        for i in range(count):
            y = y0 + i * step
            parts.append(move(plate([(y, low), (y + step * 0.84, low), (y + step * 0.84 + lean, middle + tip), (y + step * 0.84, high), (y, high), (y + lean, middle + tip)], thick, m[material], 0.0009, 2), Matrix.Translation((side * (x + 0.0006 * (i % 2)), 0, 0))))
            parts += cap_screw(y + step * 0.44 + lean * 0.6, middle + tip, x + thick * 0.45, m, 0.0021, side)
    return parts


def savage_rifle(m, parts):
    z, y0 = AXIS, 0.5265
    parts = [*parts[:-1], heavy_barrel(m, 0.4, 0.521, 0.0148, z, 0.003), *brake(m, y0, 0.088, 0.0225, z, 0.0062, 6, 3), *fangs(m, y0 + 0.088, 0.03, 0.0222, z, 6, 30)]
    # Bayonet with its holder below the barrel
    parts += [plate([(0.405, z - 0.012), (0.452, z - 0.012), (0.446, z - 0.045), (0.415, z - 0.045)], 0.0125, m["park"], 0.0018, 2), *blade(m, 0.432, 0.69, z - 0.023, 0.027, teeth=6), *cap_screw(0.423, z - 0.032, 0.0062, m, 0.0032, 1), *cap_screw(0.423, z - 0.032, 0.0062, m, 0.0032, -1)]
    # Armour at the handguard and the receiver
    parts += scales(m, 0.176, 0.326, z - 0.0135, z + 0.0135, 0.0306, 4, 0.013, material="accent")
    parts += scales(m, 0.008, 0.062, 0.0445, 0.0615, 0.0205, 1, 0.01, 0.003)
    # Hook in front of the magazine, points along the back of the magazine and below the stock
    parts.append(plate([(0.176, z - 0.03), (0.215, z - 0.03), (0.2, z - 0.044), (0.196, z - 0.075), (0.184, z - 0.05)], 0.02, m["metal"], 0.002, 2))
    parts += [plate([(-0.262 + i * 0.019, -0.007 + i * 0.0085), (-0.246 + i * 0.019, 0.0 + i * 0.0085), (-0.268 + i * 0.019, -0.03 + i * 0.0085)], 0.011, m["steel"], 0.001, 2) for i in range(4)]
    return parts, (0, y0 + 0.118, z)


def savage_pistol(m, parts):
    parts, muzzle = pistol_standard(m, parts)
    z, y1 = 0.0475, 0.176
    parts += [plate([(y1 - 0.006, height - 0.0032), (y1 - 0.006, height + 0.0032), (y1 + 0.016, height + up)], 0.0068, m["steel"], 0.0009, 2, x=x) for x in (-0.0105, 0.0105) for height, up in ((0.0362, -0.0022), (0.0612, 0.0022))]
    # Blade under the frame and a guard with spikes in front of the fingers
    parts += [plate([(0.062, 0.0195), (0.136, 0.0195), (0.13, 0.006), (0.072, 0.006)], 0.016, m["metal"], 0.002, 2), *blade(m, 0.078, 0.208, 0.0125, 0.0215, teeth=4, thick=0.0038)]
    guard = prism([(0.044, -0.0125), (0.0595, -0.0125), (0.0605, -0.022), (0.052, -0.05), (0.04, -0.081), (0.026, -0.1), (-0.008, -0.1), (-0.008, -0.091), (0.018, -0.091), (0.03, -0.076), (0.041, -0.048)], 0.0125, m["accent"])
    parts += [guard, *[move(lathe([(0, 0.0062), (0.0035, 0.0058), (0.016, 0.0006)], 0, m["steel"], sides=4), Matrix.Translation((0, y, height)) @ Matrix.Rotation(math.radians(-18), 4, "X")) for y, height in ((0.0545, -0.033), (0.0475, -0.052), (0.0395, -0.071))]]
    parts += scales(m, 0.082, 0.11, 0.0425, 0.06, 0.0142, 1, 0.006, 0.0022, "accent")
    return parts, muzzle


def savage_shotgun(m, parts):
    z, low = 0.0525, 0.0205
    parts, _ = shotgun_pump(m, parts)
    parts += [*fangs(m, 0.663, 0.032, 0.0205, z, 8), *blade(m, 0.54, 0.775, low + 0.007, 0.034, teeth=6, thick=0.0048), plate([(0.536, low + 0.012), (0.566, low + 0.012), (0.574, low - 0.014), (0.536, low - 0.02)], 0.0155, m["park"], 0.002, 2)]
    # Armour at the receiver, sawteeth on the shield and on the pump
    parts += scales(m, -0.06, -0.004, 0.02, 0.056, 0.0192, 1, 0.014, 0.003, "accent") + scales(m, 0.084, 0.112, 0.018, 0.06, 0.0192, 1, 0.008, 0.003, "accent")
    parts += [plate([(0.17 + i * 0.033, z + 0.0175), (0.196 + i * 0.033, z + 0.0175), (0.172 + i * 0.033, z + 0.0285)], 0.0058, m["steel"], 0.0009, 2) for i in range(8)]
    # Spikes below the stock and a plate of steel at its end
    parts += [plate([(-0.34 + i * 0.03, -0.088 + i * 0.011), (-0.316 + i * 0.03, -0.079 + i * 0.011), (-0.346 + i * 0.03, -0.112 + i * 0.011)], 0.015, m["steel"], 0.0014, 2) for i in range(4)]
    return parts, (0, 0.696, z)


def changed(builder, extra):
    @functools.wraps(builder)
    def build(m):
        parts, _, *rest = builder(m)
        parts, muzzle = extra(m, parts)
        return parts, muzzle, *rest
    return build


EXTRAS = dict(rifle_allround=savage_rifle, pistol_standard=savage_pistol, shotgun_pump=savage_shotgun) if STYLE == "savage" else dict(rifle_allround=rifle_allround, pistol_standard=pistol_standard, shotgun_pump=shotgun_pump)
weapons.surfaces = finishes
weapons.BUILDERS = [changed(builder, EXTRAS[builder.__name__]) for builder in weapons.BUILDERS if builder.__name__ in EXTRAS]

if __name__ == "__main__":
    weapons.main()
