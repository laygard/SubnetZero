"""Furniture and larger things for rooms and yards from scanned models of Poly Haven (CC0).

Usage: python -I photo_furniture.py <folder with the unpacked models> <mods/base/assets/props> [names in the game ...]
In the folder every model lies in a folder of its own name. Every result stands on the ground in the middle of its box and looks to -Z.
"""
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from photo_things import thing  # noqa: E402

# Name in the game: (model, parts or None for all, triangles, size of the pictures, width, height and depth or None as it is)
FURNITURE = {
    "sofa_leather": ("sofa_02", None, 2728, 512, (1.81, 0.71, 0.82)),
    "sofa_old": ("sofa_03", None, 4200, 512, (2.3, 0.95, 0.85)),
    "armchair": ("ArmChair_01", None, 3600, 512, (0.8, 1.02, 0.74)),
    "bed_iron": ("old_bed_frame", None, 7000, 512, (0.91, 1.1, 2.0)),
    "stove": ("electric_stove", None, 4200, 512, (0.5, 0.86, 0.62)),
    "microwave": ("vintage_microwave", None, 2600, 512, (0.56, 0.31, 0.42)),
    "kettle": ("vintage_electric_kettle", None, 2400, 512, (0.26, 0.25, 0.21)),
    "suitcase": ("vintage_suitcase", tuple(f"vintage_suitcase_01_{part}" for part in ("bottom", "clasp", "handle", "top")), 3000, 512, None),
    "chair_plastic": ("plastic_monobloc_chair_01", None, 2600, 512, (0.62, 0.86, 0.61)),
    "picnic_table": ("wooden_picnic_table", None, 4400, 512, (1.8, 0.74, 2.4)),
    "generator": ("portable_generator", None, 5500, 512, (0.81, 0.58, 0.56)),
    "compost": ("compost_bags", ("compost_bags_standing",), 2600, 512, None),
    "planter_wood": ("planter_box_03", None, 3200, 512, (0.92, 0.86, 0.66)),
    "chalkboard": ("standing_chalkboard_01", None, 1600, 512, (0.7, 1.15, 0.58)),
    "watering_can": ("watering_can_metal_01", None, 3000, 512, (0.19, 0.2, 0.45)),
    "football": ("football", ("football_inflated",), 1400, 512, None),
    "street_lantern": ("street_lamp_01", None, 7000, 512, (0.7, 3.87, 0.39)),
    "power_cabinet": ("utility_box_02", None, 2600, 512, (0.92, 1.12, 0.43)),
}


def main():
    source, out = (os.path.abspath(path) for path in sys.argv[1:3])
    for name in sys.argv[3:] or FURNITURE:
        original, parts, triangles, size, box = FURNITURE[name]
        thing(source, out, name, original, parts, triangles, size, box, 2, 1.5, solid=True)


if __name__ == "__main__":
    main()
