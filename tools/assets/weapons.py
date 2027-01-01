"""Builds the weapon models of the base game. Own designs without real manufacturers.

The rifles rifle_heavy, rifle_heavy_scoped and rifle_budget come from weapons_wood_rifles.py.

Usage: python weapons.py <output folder> [--preview folder] [--shapes] [weapon ...]
With --shapes nothing is exported, only quick pictures are made.
The origin is where the right hand holds the grip.
"""
import math
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from modeling import *  # noqa: E402,F403
import chambers  # noqa: E402
import weapon_details  # noqa: E402
import weapon_raised  # noqa: E402
import weapon_split  # noqa: E402
import weapons_fun as fun  # noqa: E402
import weapons_more as more  # noqa: E402
import weapon_parts  # noqa: E402
from weapon_parts import flat  # noqa: E402
from weapons_heavy import mg_heavy, mg_light, mg_medium  # noqa: E402
from weapons_pistols import pistol_auto, pistol_burst, pistol_dual, pistol_revolver, pistol_silenced, pistol_standard  # noqa: E402
from weapons_carbines import rifle_allround, rifle_silenced  # noqa: E402
from weapons_rifles import rifle_budget_b, rifle_burst, rifle_scoped  # noqa: E402
from weapons_shotguns import shotgun_auto, shotgun_pump, shotgun_sawed, shotgun_semi  # noqa: E402
from weapons_smgs import smg_cheap, smg_compact, smg_fast, smg_large, smg_piercing, smg_silenced  # noqa: E402
from weapons_snipers import sniper_auto, sniper_auto_b, sniper_heavy, sniper_lever, sniper_light  # noqa: E402
from weapons_special import axe, butter_knife, crossbow, crowbar, flamethrower, grenade_launcher, knife, machete, taser, throwing_knife  # noqa: E402


def surfaces():
    """All finishes. Several of them share a name in the file, so that a skin changes them together."""
    dark_oak, oil = (0.045, 0.016, 0.006), dict(rounding=0.0006, touch=0.8)
    return {
        # Anodized aluminium, phosphated steel, blued steel, bare steel
        "metal": surface("metal", (0.05, 0.053, 0.059), 0.44, 0.55, 0.75, (0.36, 0.36, 0.37), bump=0.00004, bump_scale=1500, rounding=0.0006, touch=0.5),
        "park": surface("metal", (0.068, 0.068, 0.063), 0.62, 0.6, 0.65, (0.3, 0.3, 0.3), bump=0.00007, bump_scale=1300, rounding=0.0005, touch=0.4),
        "grey_metal": surface("metal", (0.072, 0.077, 0.082), 0.5, 0.5, 0.8, (0.42, 0.42, 0.43), bump=0.00004, bump_scale=1500, rounding=0.0006, touch=0.5),
        "aluminium": surface("metal", (0.115, 0.118, 0.12), 0.5, 0.6, 0.8, (0.45, 0.45, 0.46), bump=0.00005, bump_scale=1200, rounding=0.0005, touch=0.4),
        "shell": surface("polymer", (0.036, 0.040, 0.036), 0.6, 0.0, 0.6, (0.2, 0.205, 0.19), bump=0.0001, bump_scale=1200, rounding=0.0008, touch=0.7),
        "bottle": surface("glass", (0.055, 0.022, 0.006), 0.08, 0.0, 0.2, (0.12, 0.06, 0.03)),
        "fuel": surface("glass", (0.022, 0.009, 0.003), 0.1, 0.0),
        "cloth": surface("cloth", (0.24, 0.205, 0.15), 0.95, 0.0, 0.5, (0.11, 0.085, 0.055), bump=0.0005, bump_scale=700, rounding=0.0006, touch=0.3),
        "tape": surface("tape", (0.13, 0.135, 0.14), 0.45, 0.0, 0.5, (0.25, 0.25, 0.25), bump=0.0001, bump_scale=500),
        "smoke": surface("glass", (0.05, 0.042, 0.03), 0.22, 0.0, 0.4, (0.12, 0.11, 0.09), rounding=0.0006, touch=0.5),
        "blued": surface("metal", (0.026, 0.029, 0.037), 0.29, 0.85, 0.7, (0.42, 0.42, 0.43), bump=0.00002, pattern="brushed", rounding=0.0006, touch=0.3),
        "steel": surface("steel", (0.42, 0.42, 0.43), 0.28, 1.0, 0.4, (0.7, 0.7, 0.7), bump=0.00002, pattern="brushed", rounding=0.0005),
        "bright": surface("steel", (0.55, 0.54, 0.52), 0.3, 1.0, 0.4, (0.75, 0.75, 0.74), bump=0.00002, rounding=0.0004),
        "knurl": surface("steel", (0.46, 0.45, 0.43), 0.34, 1.0, 0.3, (0.75, 0.75, 0.74), bump=0.0005, bump_scale=760.0, pattern="checker", rounding=0.0004),
        "earth": surface("polymer", (0.125, 0.09, 0.054), 0.78, 0.0, 0.5, (0.2, 0.155, 0.1), bump=0.00012, bump_scale=1200, rounding=0.0006, touch=0.5),
        "polymer": surface("polymer", (0.024, 0.025, 0.026), 0.66, 0.0, 0.5, (0.12, 0.12, 0.118), bump=0.0001, bump_scale=1300, rounding=0.0007, touch=0.7),
        "stipple": surface("polymer", (0.021, 0.022, 0.023), 0.82, 0.0, 0.3, (0.07, 0.07, 0.07), bump=0.0006, bump_scale=1150, rounding=0.0005, touch=0.35),
        "checker_dark": surface("polymer", (0.024, 0.024, 0.025), 0.7, 0.0, 0.3, (0.08, 0.08, 0.08), bump=0.00045, bump_scale=560.0, pattern="checker", rounding=0.0005, touch=0.5),
        "rubber": surface("polymer", (0.014, 0.014, 0.0145), 0.9, 0.0, 0.15, (0.05, 0.05, 0.05), bump=0.0001, bump_scale=900, rounding=0.0007, dusty=0.25),
        "tan": surface("polymer", (0.19, 0.145, 0.088), 0.66, 0.0, 0.5, (0.32, 0.26, 0.18), bump=0.0001, bump_scale=1300, rounding=0.0007, touch=0.7),
        "tan_stipple": surface("polymer", (0.17, 0.13, 0.078), 0.82, 0.0, 0.3, (0.28, 0.22, 0.15), bump=0.0006, bump_scale=1150, rounding=0.0005, touch=0.35),
        "wood": surface("wood", (0.23, 0.093, 0.032), 0.4, 0.0, 0.35, (0.34, 0.18, 0.085), (dark_oak, 42.0, 0.11), bump=0.00012, pattern="rings", **oil),
        "checker": surface("wood", (0.16, 0.062, 0.021), 0.55, 0.0, 0.3, (0.3, 0.16, 0.08), (dark_oak, 42.0, 0.11), bump=0.00045, bump_scale=560.0, pattern="checker", **oil),
        "glass": surface("glass", (0.02, 0.035, 0.05), 0.12, 0.5),
        "olive": surface("body", (0.075, 0.085, 0.045), 0.62, 0.0, 0.7, (0.2, 0.2, 0.15), bump=0.0001, bump_scale=1100, rounding=0.0007, touch=0.6),
        "olive_stipple": surface("body", (0.066, 0.075, 0.04), 0.82, 0.0, 0.3, (0.16, 0.16, 0.12), bump=0.0006, bump_scale=1150, rounding=0.0005, touch=0.35),
        "grey": surface("body", (0.16, 0.175, 0.165), 0.55, 0.1, 0.8, (0.4, 0.4, 0.4), bump=0.0001, bump_scale=900, rounding=0.0007, touch=0.6),
        "white": surface("stripe", (0.55, 0.55, 0.5), 0.5, 0.0),
        "red": surface("mark", (0.6, 0.02, 0.01), 0.4, 0.0),
        "dark": surface("metal", (0.006, 0.006, 0.007), 0.8, 0.2),
        "bead": surface("stripe", (0.88, 0.87, 0.8), 0.55, 0.0),
        "mark_light": surface("metal", (0.2, 0.2, 0.2), 0.6, 0.4),
        "brass": surface("brass", (0.55, 0.36, 0.12), 0.3, 1.0, 0.4, (0.8, 0.6, 0.3), bump=0.00004, bump_scale=700, rounding=0.0005),
        "paint": surface("body", (0.32, 0.03, 0.02), 0.5, 0.2, 0.9, (0.4, 0.4, 0.41), bump=0.0001, bump_scale=500, rounding=0.0006),
        "yellow": surface("body", (0.62, 0.42, 0.02), 0.5, 0.0, 0.5, (0.75, 0.6, 0.2), bump=0.0001, bump_scale=1100, rounding=0.0007, touch=0.4),
        "orange": surface("mark", (0.72, 0.2, 0.01), 0.45, 0.0),
        "pink": surface("body", (0.7, 0.12, 0.3), 0.45, 0.0, 0.4, (0.8, 0.4, 0.5)),
        "blue": surface("stripe", (0.03, 0.2, 0.6), 0.4, 0.0),
        "green": surface("stripe", (0.08, 0.42, 0.1), 0.45, 0.0),
    }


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


BUILDERS = [pistol_standard, pistol_revolver, pistol_burst, pistol_dual, pistol_silenced, pistol_auto, shotgun_pump, shotgun_sawed, shotgun_semi, shotgun_auto,
            smg_compact, smg_cheap, smg_fast, smg_silenced, smg_large, smg_piercing, rifle_allround, rifle_budget_b, rifle_burst, rifle_silenced, rifle_scoped,
            sniper_light, sniper_heavy, sniper_auto, sniper_auto_b, sniper_lever, mg_light, mg_medium, mg_heavy, crossbow, grenade_launcher, flamethrower, taser, knife, machete, crowbar, axe, butter_knife, throwing_knife,
            grenade_frag, grenade_flash, grenade_smoke, *more.GRENADES, charge, *more.OBJECTS, *fun.WEAPONS, *fun.OBJECTS]
WITHOUT_LEFT_HAND = [knife, machete, crowbar, axe, butter_knife, throwing_knife, grenade_frag, grenade_flash, grenade_smoke, *more.GRENADES, charge, *more.OBJECTS, *fun.WITHOUT_LEFT_HAND, *fun.OBJECTS]


def close_pictures(target, name):
    """The large pictures lie next to the model. The game only loads them for the weapon in the own hands, the model itself gets half of the size."""
    for kind in ("albedo", "normal", "orm"):
        picture = bpy.data.images[f"{name}_{kind}"]
        if picture.size[0] <= 1024:
            continue
        picture.filepath_raw = os.path.join(target, f"{name}_close_{kind}.jpg")
        picture.file_format = "JPEG"
        # The relief shows every trace of a strong compression.
        picture.save(quality=88 if kind == "normal" and picture.size[0] > 2048 else 70 if picture.size[0] > 2048 else 77)
        picture.scale(1024, 1024)
        picture.pack()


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
        # What the player holds close to the eyes gets fine details that are drawn, and the large pictures.
        close = builder.__module__ != fun.__name__ and (builder not in WITHOUT_LEFT_HAND or builder in (knife, machete, crowbar, axe, butter_knife, throwing_knife))
        use_etching(None)
        raised = []
        weapon_parts.DRAWN.clear()
        if close:
            weapon_parts.MARKS.clear()
            finishes = surfaces()
            first = join(list(flat(builder(finishes)[0])))
            etching, raised = weapon_details.etching(name, first), weapon_raised.find(name, first, finishes)
            reset()
            use_etching(etching)
            weapon_parts.DRAWN.append(name)
        surfaces_of_this = surfaces()
        parts, muzzle, support, *left = builder(surfaces_of_this)
        item = join([*flat(parts), *weapon_raised.build(raised, surfaces_of_this)], weighted=True, clean=True)
        touched(surfaces_of_this.values(), [(0, -0.01, -0.03), support or (0, 0, -9)])
        item.name = name
        if not shapes:
            # The surfaces take several samples of their own, so few are enough here.
            bpy.context.scene.cycles.samples = 2 if close else 6
            bake(item, name, 4096 if close else 2048 if builder is charge or builder not in WITHOUT_LEFT_HAND else 1024 if builder in fun.WEAPONS else 512)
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
        close_pictures(target, name)
        export(os.path.join(target, f"{name}.glb"), export_image_quality=84)
        weapon_split.split(os.path.join(target, f"{name}.glb"))
        if name in chambers.CHANGES:
            chambers.main([name])
        print(name, triangles(item), "triangles")
        if pictures:
            low = min(v.co.y for v in item.data.vertices)
            high = max(v.co.y for v in item.data.vertices)
            preview(os.path.join(pictures, f"{name}.png"), (0, (low + high) / 2, 0.0), (high - low) * 1.9 + 0.08)


if __name__ == "__main__":
    main()
