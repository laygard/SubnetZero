"""Turns pictures of the maps into the photos for the choice of maps (800 x 450) and for the loading screen (1920 x 1080).

First take them, on a computer with a real graphics card, for every map (the views are called "menu" in Tour.MapViews):
godot --path src/Game --fixed-fps 60 -- --fire FOLDER --place base:arena,0,1.7,0,0 --decor --quality 3 --size 1920,1080 --map-views menu

Then: python3 tools/assets/menu_photos.py FOLDER
"""
import pathlib
import sys

from PIL import Image

MAPS = pathlib.Path(__file__).parents[2] / "mods/base/assets/maps"

for file in sorted(pathlib.Path(sys.argv[1]).glob("*-menu.*")):
    name = file.stem.removesuffix("-menu")
    photo = Image.open(file).convert("RGB")
    if photo.size != (1920, 1080):
        sys.exit(f"{file}: {photo.size} instead of 1920 x 1080")
    photo.save(MAPS / f"{name}_wide.jpg", quality=88, optimize=True)
    photo.resize((800, 450), Image.LANCZOS).save(MAPS / f"{name}.jpg", quality=90, optimize=True)
    print(name)
