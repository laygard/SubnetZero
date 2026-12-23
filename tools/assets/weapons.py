"""Builds the weapon models of the base game. Own designs without real manufacturers.

Usage: python weapons.py <output folder> [--preview folder] [--shapes] [weapon ...]
With --shapes nothing is exported, only quick pictures are made.
The origin is where the right hand holds the grip.
"""
import math
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from modeling import *  # noqa: E402,F403
import weapons_fun as fun  # noqa: E402
import weapons_more as more  # noqa: E402
from weapon_parts import flat  # noqa: E402
from weapons_details import details  # noqa: E402
from weapons_heavy import mg_heavy, mg_light, mg_medium  # noqa: E402
from weapons_snipers import sniper_auto, sniper_auto_b, sniper_heavy, sniper_lever, sniper_light  # noqa: E402
from weapons_smgs import smg_cheap, smg_compact, smg_fast, smg_large, smg_piercing, smg_silenced  # noqa: E402
from weapons_shotguns import shotgun_auto, shotgun_pump, shotgun_sawed, shotgun_semi  # noqa: E402
from weapons_pistols import pistol_auto, pistol_burst, pistol_dual, pistol_revolver, pistol_silenced, pistol_standard  # noqa: E402
from weapons_rifles import rifle_allround, rifle_budget, rifle_budget_b, rifle_burst, rifle_heavy, rifle_scoped, rifle_silenced  # noqa: E402


# Between the two pistols of a pair. The character holds its hands this far apart, too.
PAIR_DISTANCE = 0.34


def surfaces():
    """All finishes. Several of them share a name in the file, so that a skin changes them together."""
    dark_oak, oil = (0.045, 0.016, 0.006), dict(rounding=0.0006, touch=0.8)
    return {
        # Anodized aluminium, phosphated steel, blued steel, bare steel
        "metal": surface("metal", (0.034, 0.035, 0.038), 0.46, 0.55, 0.75, (0.36, 0.36, 0.37), bump=0.00004, bump_scale=1500, rounding=0.0006, touch=0.5),
        "park": surface("metal", (0.05, 0.051, 0.05), 0.62, 0.6, 0.65, (0.3, 0.3, 0.3), bump=0.00007, bump_scale=1300, rounding=0.0005, touch=0.4),
        "blued": surface("metal", (0.026, 0.029, 0.037), 0.29, 0.85, 0.7, (0.42, 0.42, 0.43), bump=0.00002, pattern="brushed", rounding=0.0006, touch=0.3),
        "steel": surface("steel", (0.42, 0.42, 0.43), 0.28, 1.0, 0.4, (0.7, 0.7, 0.7), bump=0.00002, pattern="brushed", rounding=0.0005),
        "polymer": surface("polymer", (0.024, 0.025, 0.026), 0.66, 0.0, 0.45, (0.085, 0.085, 0.085), bump=0.0001, bump_scale=1300, rounding=0.0007, touch=0.7),
        "stipple": surface("polymer", (0.021, 0.022, 0.023), 0.82, 0.0, 0.3, (0.07, 0.07, 0.07), bump=0.0006, bump_scale=1150, rounding=0.0005, touch=0.35),
        "checker_dark": surface("polymer", (0.024, 0.024, 0.025), 0.7, 0.0, 0.3, (0.08, 0.08, 0.08), bump=0.0007, bump_scale=560.0, pattern="checker", rounding=0.0005, touch=0.5),
        "rubber": surface("polymer", (0.014, 0.014, 0.0145), 0.9, 0.0, 0.15, (0.05, 0.05, 0.05), bump=0.0001, bump_scale=900, rounding=0.0007),
        "tan": surface("polymer", (0.19, 0.145, 0.088), 0.66, 0.0, 0.5, (0.32, 0.26, 0.18), bump=0.0001, bump_scale=1300, rounding=0.0007, touch=0.7),
        "tan_stipple": surface("polymer", (0.17, 0.13, 0.078), 0.82, 0.0, 0.3, (0.28, 0.22, 0.15), bump=0.0006, bump_scale=1150, rounding=0.0005, touch=0.35),
        "wood": surface("wood", (0.23, 0.093, 0.032), 0.4, 0.0, 0.35, (0.34, 0.18, 0.085), (dark_oak, 42.0, 0.11), bump=0.00012, pattern="rings", **oil),
        "checker": surface("wood", (0.16, 0.062, 0.021), 0.55, 0.0, 0.3, (0.3, 0.16, 0.08), (dark_oak, 42.0, 0.11), bump=0.0007, bump_scale=560.0, pattern="checker", **oil),
        "glass": surface("glass", (0.02, 0.035, 0.05), 0.12, 0.5),
        "olive": surface("body", (0.075, 0.085, 0.045), 0.62, 0.0, 0.7, (0.2, 0.2, 0.15), bump=0.0001, bump_scale=1100, rounding=0.0007, touch=0.6),
        "olive_stipple": surface("body", (0.066, 0.075, 0.04), 0.82, 0.0, 0.3, (0.16, 0.16, 0.12), bump=0.0006, bump_scale=1150, rounding=0.0005, touch=0.35),
        "grey": surface("body", (0.16, 0.175, 0.165), 0.55, 0.1, 0.8, (0.4, 0.4, 0.4), bump=0.0001, bump_scale=900, rounding=0.0007, touch=0.6),
        "white": surface("stripe", (0.55, 0.55, 0.5), 0.5, 0.0),
        "red": surface("mark", (0.6, 0.02, 0.01), 0.4, 0.0),
        "dark": surface("metal", (0.006, 0.006, 0.007), 0.8, 0.2),
        "mark_light": surface("metal", (0.2, 0.2, 0.2), 0.6, 0.4),
        "brass": surface("brass", (0.55, 0.36, 0.12), 0.3, 1.0, 0.4, (0.8, 0.6, 0.3), bump=0.00004, bump_scale=700, rounding=0.0005),
        "paint": surface("body", (0.32, 0.03, 0.02), 0.5, 0.2, 0.9, (0.4, 0.4, 0.41), bump=0.0001, bump_scale=500, rounding=0.0006),
        "yellow": surface("body", (0.62, 0.42, 0.02), 0.5, 0.0, 0.5, (0.75, 0.6, 0.2), bump=0.0001, bump_scale=1100, rounding=0.0007, touch=0.4),
        "orange": surface("mark", (0.72, 0.2, 0.01), 0.45, 0.0),
        "pink": surface("body", (0.7, 0.12, 0.3), 0.45, 0.0, 0.4, (0.8, 0.4, 0.5)),
        "blue": surface("stripe", (0.03, 0.2, 0.6), 0.4, 0.0),
        "green": surface("stripe", (0.08, 0.42, 0.1), 0.45, 0.0),
    }


def optic(m, y, z):
    """Compact sight without magnification."""
    return [
        ring((0, y, z + 0.022), 0.0185, 0.0155, 0.05, m["metal"]),
        # Open tube, so that one can look through it.
        box((0, y + 0.012, z + 0.0085), (0.004, 0.004, 0.005), m["red"], 0.0008),
        box((0, y, z + 0.0035), (0.024, 0.036, 0.009), m["metal"], 0.0015),
        peg((0.019, y + 0.004, z + 0.022), 0.007, 0.009, m["metal"]),
        peg((0, y + 0.004, z + 0.042), 0.006, 0.008, m["metal"], axis="Z"),
        box((0.0145, y, z + 0.004), (0.006, 0.012, 0.012), m["metal"], 0.001),
    ]


def pistol_grip(m, material, top=0.018, lean=0.022, length=0.105):
    """The hand sits at the origin."""
    points = [(0.022, top), (-0.022, top), (-0.026, top - 0.015), (-0.022 - lean * 0.4, top - length * 0.45),
              (-0.024 - lean, top - length), (0.012 - lean, top - length - 0.004), (0.016 - lean * 0.5, top - length * 0.6), (0.017, top - length * 0.35)]
    parts = [plate(points, 0.027, material, 0.007, 3)]
    for i in range(6):
        z = top - 0.034 - i * 0.0105
        parts.append(box((0, -0.004 - (top - z) * lean / length, z), (0.0285, 0.026, 0.0035), material, 0.0012, 12))
    return parts


def knife(m):
    blade = [(0.055, 0.017), (0.185, 0.014), (0.222, 0.004), (0.236, -0.006), (0.21, -0.012), (0.12, -0.016), (0.072, -0.013), (0.055, -0.013)]
    bm = bmesh.new()
    # Sharp lower edge: the thickness goes to zero towards the bottom.
    ridge = [(y, max(min(z - 0.004, 0.009), -0.002)) for y, z in blade]
    outline = [bm.verts.new((0, y, z)) for y, z in blade]
    sides = [[bm.verts.new((x * (0.35 if 0.2 < y else 1), y, z * 0.55)) for y, z in ridge] for x in (-0.0022, 0.0022)]
    for ring_, flip in ((sides[0], False), (sides[1], True)):
        for i in range(len(blade)):
            j = (i + 1) % len(blade)
            face = (outline[i], outline[j], ring_[j], ring_[i])
            bm.faces.new(face if not flip else tuple(reversed(face)))
        bm.faces.new(ring_ if not flip else list(reversed(ring_)))
    mesh = bpy.data.meshes.new("blade")
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    bm.to_mesh(mesh)
    item = bpy.data.objects.new("blade", mesh)
    bpy.context.scene.collection.objects.link(item)
    mesh.materials.append(m["steel"])
    grip = [(0.05, 0.013), (0.02, 0.016), (-0.03, 0.013), (-0.062, 0.015), (-0.07, 0.008), (-0.066, -0.013), (-0.05, -0.012), (-0.02, -0.016), (0.01, -0.012), (0.034, -0.017), (0.05, -0.013)]
    parts = [item, plate(grip, 0.024, m["polymer"], 0.008, 4), plate([(0.048, 0.024), (0.056, 0.024), (0.057, -0.024), (0.05, -0.028)], 0.014, m["metal"], 0.002), box((0, -0.072, 0.0), (0.018, 0.01, 0.022), m["metal"], 0.003)]
    for i in range(8):
        parts.append(box((0, 0.03 - i * 0.011, 0), (0.0255, 0.004, 0.026), m["polymer"], 0.0016))
    return parts, (0, 0.236, 0.0), None


def upright(item):
    """Turns a part from the barrel direction to the vertical."""
    item.data.transform(Matrix.Rotation(math.radians(90), 4, "X"))
    return item


def fuse(m, z):
    """Head with lever and ring, the same for all grenades."""
    ring_ = ring((0.024, -0.012, z + 0.006), 0.012, 0.0098, 0.0018, m["steel"], 24)
    return [
        upright(lathe([(z - 0.008, 0.013), (z, 0.013), (z + 0.004, 0.0095), (z + 0.017, 0.0095), (z + 0.019, 0.008)], 0, m["metal"], sides=24)),
        plate([(-0.006, z + 0.022), (0.016, z + 0.022), (0.03, z + 0.008), (0.031, z - 0.052), (0.027, z - 0.052), (0.026, z + 0.006), (0.014, z + 0.018), (-0.006, z + 0.018)], 0.011, m["metal"], 0.0012),
        ring_, peg((0.006, -0.001, z + 0.012), 0.0016, 0.03, m["steel"]),
    ]


def grenade_frag(m):
    body = [(-0.038, 0.012), (-0.034, 0.021), (-0.02, 0.0285), (0.0, 0.031), (0.018, 0.0275), (0.03, 0.018), (0.034, 0.013)]
    parts = [upright(lathe(body, 0, m["olive"], sides=36))] + fuse(m, 0.038)
    for z in (-0.022, -0.008, 0.006, 0.02):
        radius = 0.0312 - abs(z) * abs(z) * 14
        parts.append(upright(lathe([(z - 0.0018, radius - 0.002), (z - 0.0012, radius + 0.0009), (z + 0.0012, radius + 0.0009), (z + 0.0018, radius - 0.002)], 0, m["olive"], sides=36)))
    return parts, (0, 0.03, 0), None


def grenade_flash(m):
    parts = [upright(lathe([(-0.052, 0.0185), (0.036, 0.0185)], 0, m["metal"], sides=36, bevel=0.0015))] + fuse(m, 0.044)
    for z in (-0.05, 0.028):
        parts.append(upright(lathe([(z, 0.0215), (z + 0.012, 0.0215)], 0, m["metal"], sides=6, bevel=0.002)))
    for i in range(6):
        a = i * math.pi / 3
        for z in (-0.022, 0.004):
            hole = peg((0, 0, 0), 0.0062, 0.002, m["polymer"], axis="Y")
            hole.data.transform(Matrix.Rotation(a, 4, "Z") @ Matrix.Translation((0, 0.0182, z)))
            parts.append(hole)
    parts.append(upright(lathe([(0.018, 0.0189), (0.023, 0.0189)], 0, m["white"], sides=36)))
    return parts, (0, 0.03, 0), None


def grenade_smoke(m):
    parts = [upright(lathe([(-0.062, 0.0255), (-0.058, 0.0275), (0.04, 0.0275), (0.044, 0.0255), (0.044, 0.02)], 0, m["grey"], sides=40))] + fuse(m, 0.052)
    parts.append(upright(lathe([(-0.02, 0.0279), (-0.006, 0.0279)], 0, m["white"], sides=40)))
    for z in (-0.057, 0.036):
        parts.append(upright(lathe([(z - 0.002, 0.027), (z - 0.0012, 0.0286), (z + 0.0012, 0.0286), (z + 0.002, 0.027)], 0, m["grey"], sides=40)))
    return parts, (0, 0.03, 0), None


def charge(m):
    """Object of the tactical mode: packs with a control unit. The origin is the middle."""
    parts = [box((0, 0, -0.088), (0.32, 0.3, 0.018), m["metal"], 0.004)]
    for i in range(4):
        parts.append(box(((i - 1.5) * 0.074, 0.02, -0.03), (0.068, 0.22, 0.1), m["tan"], 0.009, segments=3))
    for y in (-0.05, 0.09):
        parts.append(box((0, y, -0.028), (0.306, 0.026, 0.108), m["polymer"], 0.004))
    parts += [
        box((0, 0.02, 0.042), (0.17, 0.13, 0.036), m["polymer"], 0.007, segments=3), box((0, 0.052, 0.0605), (0.12, 0.036, 0.004), m["glass"], 0.001),
        peg((0.062, -0.02, 0.064), 0.008, 0.012, m["red"], axis="Z"), peg((-0.05, -0.02, 0.064), 0.011, 0.01, m["steel"], axis="Z"),
        tube(-0.135, 0.13, 0.0045, 0.03, m["red"], x=0.115), tube(-0.135, 0.13, 0.0045, 0.03, m["metal"], x=-0.115),
        lathe([(-0.02, 0.0025), (0.0, 0.0025)], 0.06, m["metal"], 0.07),
    ]
    for x in range(3):
        for y in range(2):
            parts.append(box((-0.018 + x * 0.02, 0.004 - y * 0.02, 0.0615), (0.013, 0.013, 0.005), m["metal"], 0.0012))
    antenna = peg((0.075, 0.075, 0.1), 0.0025, 0.11, m["metal"], axis="Z", sides=10)
    parts.append(antenna)
    return parts, (0, 0, 0.1), None


def _slim_pistol(m):
    slide = [(-0.052, 0.034), (-0.05, 0.053), (-0.04, 0.0585), (0.13, 0.0585), (0.139, 0.052), (0.139, 0.036), (0.06, 0.034)]
    frame = [(-0.04, 0.035), (0.128, 0.035), (0.126, 0.026), (0.052, 0.018), (0.028, 0.012), (-0.026, 0.012), (-0.056, 0.034), (-0.058, 0.04), (-0.046, 0.039)]
    grip = [(0.024, 0.016), (-0.026, 0.016), (-0.034, 0.0), (-0.033, -0.03), (-0.045, -0.084), (-0.006, -0.09), (0.004, -0.04), (0.016, -0.008)]
    parts = [
        plate(slide, 0.024, m["steel"], 0.0035, 3), plate(frame, 0.022, m["steel"], 0.003), plate(grip, 0.022, m["steel"], 0.004), trigger(0.022, 0.017, m["metal"], m["steel"], 0.0055),
        lathe([(0.12, 0.0066), (0.146, 0.0066)], 0.047, m["metal"], hole=0.0045, bevel=0.0008), tube(0.06, 0.128, 0.0052, 0.03, m["metal"]),
        plate([(0.02, 0.008), (-0.026, 0.01), (-0.031, -0.005), (-0.031, -0.03), (-0.041, -0.078), (-0.01, -0.083), (0.0, -0.04), (0.012, -0.012)], 0.03, m["wood"], 0.006, 3),
        box((0, 0.128, 0.0605), (0.0035, 0.009, 0.005), m["metal"], 0.0008), box((0, -0.036, 0.0605), (0.014, 0.008, 0.0055), m["metal"], 0.0008),
        box((0.0092, 0.03, 0.052), (0.0065, 0.034, 0.0085), m["metal"], 0.001), plate([(-0.046, 0.04), (-0.038, 0.04), (-0.05, 0.058), (-0.06, 0.056)], 0.007, m["metal"], 0.0012),
        box((0, -0.026, -0.091), (0.024, 0.042, 0.006), m["metal"], 0.002, 6), peg((0.0, -0.014, -0.02), 0.003, 0.0312, m["steel"]), peg((0.0, -0.028, -0.066), 0.003, 0.0312, m["steel"]),
    ]
    for i in range(7):
        for x in (-0.0121, 0.0121):
            parts.append(box((x, -0.036 + i * 0.0045, 0.045), (0.0014, 0.0022, 0.018), m["metal"], 0.0004, 0, 1))
    return parts


def _scope(m, z, y0, y1, radius=0.0135, front=0.021):
    """Telescopic sight between y0 and y1 at the height z."""
    middle = (y0 + y1) / 2
    return [
        lathe([(y0, radius + 0.003), (y0 + 0.004, radius + 0.005), (y0 + 0.04, radius + 0.005), (y0 + 0.055, radius), (y1 - 0.09, radius), (y1 - 0.055, front), (y1 - 0.003, front), (y1, front - 0.0015)], z, m["metal"], sides=44),
        peg((0, y1 - 0.0005, z), front - 0.0025, 0.002, m["glass"], axis="Y", sides=40), peg((0, y0, z), radius + 0.0015, 0.002, m["glass"], axis="Y", sides=40),
        peg((0, middle - 0.01, z + radius + 0.005), 0.0095, 0.016, m["metal"], axis="Z", sides=32), peg((radius + 0.005, middle - 0.01, z), 0.0095, 0.016, m["metal"], sides=32),
    ]


def _bipod(m, y, z, length, spread=0.034):
    """Two legs folded back along the barrel."""
    parts = [box((0, y, z), (spread + 0.018, 0.024, 0.02), m["metal"], 0.004)]
    for side in (-1, 1):
        parts += [tube(y - length, y, 0.0062, z - 0.002, m["metal"], x=side * spread / 2), tube(y - length - 0.03, y - length + 0.004, 0.008, z - 0.002, m["polymer"], x=side * spread / 2)]
    return parts


def machete(m):
    blade = [(0.06, 0.02), (0.3, 0.022), (0.4, 0.026), (0.445, 0.018), (0.458, 0.0), (0.446, -0.022), (0.41, -0.036), (0.34, -0.036), (0.2, -0.024), (0.1, -0.018), (0.06, -0.017)]
    grip = [(0.066, 0.016), (0.03, 0.019), (-0.03, 0.016), (-0.062, 0.018), (-0.08, 0.008), (-0.084, -0.02), (-0.066, -0.026), (-0.05, -0.014), (-0.01, -0.017), (0.03, -0.015), (0.066, -0.019)]
    parts = [_blade(blade, 0.0019, m["steel"], 0.45), plate(grip, 0.026, m["wood"], 0.009, 4), box((0, 0.066, 0.0), (0.02, 0.008, 0.042), m["metal"], 0.002)]
    for y in (0.04, -0.005, -0.05):
        parts.append(peg((0, y, 0.0), 0.0042, 0.0275, m["steel"]))
    return parts, (0, 0.45, 0.0), None


def _blade(outline, half, material, sharp):
    """Flat piece that gets thinner towards its lower edge. sharp is how much of the height the taper covers."""
    bm = bmesh.new()
    top, low = max(z for _, z in outline), min(z for _, z in outline)
    ridge = [(y, max(z, low + (top - low) * sharp * 0.45)) for y, z in outline]
    edge = [bm.verts.new((0, y, z)) for y, z in outline]
    for x in (-half, half):
        side = [bm.verts.new((x, y, z)) for y, z in ridge]
        for i in range(len(outline)):
            j = (i + 1) % len(outline)
            bm.faces.new((edge[i], edge[j], side[j], side[i]))
        bm.faces.new(side)
    bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=0.00001)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    mesh = bpy.data.meshes.new("blade")
    bm.to_mesh(mesh)
    bm.free()
    item = bpy.data.objects.new("blade", mesh)
    bpy.context.scene.collection.objects.link(item)
    mesh.materials.append(material)
    return item


BUILDERS = [pistol_standard, pistol_revolver, shotgun_pump, smg_compact, rifle_allround, rifle_heavy, sniper_heavy, knife, grenade_frag, grenade_flash, grenade_smoke, charge,
            pistol_burst, pistol_dual, shotgun_sawed, smg_cheap, smg_fast, rifle_budget, rifle_burst, sniper_light, sniper_auto, mg_light, mg_medium, machete,
            rifle_budget_b, rifle_silenced, rifle_scoped, pistol_silenced, pistol_auto, shotgun_semi, shotgun_auto, smg_silenced, smg_large, smg_piercing, sniper_auto_b, sniper_lever, mg_heavy, *more.WEAPONS, more.grenade_fire, more.grenade_decoy, more.grenade_sticky, *more.OBJECTS, *fun.WEAPONS, *fun.OBJECTS]
WITHOUT_LEFT_HAND = [knife, machete, grenade_frag, grenade_flash, grenade_smoke, charge, *more.WITHOUT_LEFT_HAND, *more.OBJECTS, *fun.WITHOUT_LEFT_HAND, *fun.OBJECTS]


def main():
    arguments = sys.argv[1:]
    folder = os.path.abspath(arguments.pop(0))
    pictures = None
    if "--preview" in arguments:
        index = arguments.index("--preview")
        pictures = os.path.abspath(arguments[index + 1])
        del arguments[index:index + 2]
    shapes = "--shapes" in arguments
    if shapes:
        arguments.remove("--shapes")
    for builder in BUILDERS:
        name = builder.__name__
        if arguments and name not in arguments:
            continue
        reset()
        surfaces_of_this = surfaces()
        parts, muzzle, support, *left = builder(surfaces_of_this)
        item = join([*flat(parts), *details(name, surfaces_of_this)], weighted=True)
        touched(surfaces_of_this.values(), [(0, -0.01, -0.03), support or (0, 0, -9)])
        item.name = name
        if not shapes:
            bake(item, name, 1024 if len(item.data.polygons) > 5000 or name == "charge" else 512)
        anchor("muzzle", muzzle, item)
        if builder not in WITHOUT_LEFT_HAND:
            anchor("support_hand", support, item)
        if left:
            anchor("muzzle_left", left[0], item)
        if shapes:
            for slot in item.material_slots:
                show(slot.material)
            print(name, triangles(item), "triangles")
            preview(os.path.join(pictures, f"{name}.png"), (0, 0.13, 0.0), 1.9)
            continue
        # The charge is not a weapon but an object of the tactical mode, and the fun weapons are a mod of their own.
        target = os.path.join(folder, "..", "props") if builder is charge else os.path.join(folder, "..", "..", "..", "fun", "assets") if builder.__module__ == fun.__name__ else folder
        os.makedirs(target, exist_ok=True)
        export(os.path.join(target, f"{name}.glb"))
        print(name, triangles(item), "triangles")
        if pictures:
            low = min(v.co.y for v in item.data.vertices)
            high = max(v.co.y for v in item.data.vertices)
            preview(os.path.join(pictures, f"{name}.png"), (0, (low + high) / 2, 0.0), (high - low) * 1.9 + 0.08)


if __name__ == "__main__":
    main()
