# Assets

Source and license of every file that is not code.

| File | Author | Source | License |
|---|---|---|---|
| `mods/base/assets/**` | SubnetZero | made for this project with `tools/assets` | CC0 |
| `mods/base/maps/*.json`, `mods/base/decor/*.json` | SubnetZero | made for this project | CC0 |
| `mods/fun/assets/**` | SubnetZero | made for this project with `tools/assets` | CC0 |
| `mods/examples/*/assets/**`, `mods/examples/example_map/maps/*.json` | SubnetZero | made for this project with `tools/assets` | CC0 |

Models, textures and animations come from the scripts in `tools/assets` (Blender and Python), no external sources were used, except for the bodies of the figures, see below. This includes the map `power_plant.glb` with its signs and markings (`power_plant.py`, `decals.py`): all symbols are generic and drawn by the script, no font is used. Sounds are calculated, by `tools/assets/weapon_sounds.py` (weapons, explosions, impacts, steps), by `tools/assets/sounds.py` (signals) or by the game itself. They contain no recordings. Fonts of the menus come from the operating system.

## Body of the figures

`tools/assets/human_prepare.py` makes `human.npz` from the free base mesh of MakeHuman. Only data that the project releases as CC0 1.0 is read (`LICENSE.md`, part C, and `LICENSE.ASSETS.md` there), all from the folder `src/mpfb/data`:

- `3dobjs/base.obj`: base mesh and markers of the joints. The file itself says that it is CC0.
- `targets/macrodetails/`: the shapes named in the script for sex, age, muscles and proportions.
- `rigs/standard/rig.game_engine.json` and `weights.game_engine.json`: places of the bones and weights.

The program code of MakeHuman and MPFB (GPL and AGPL) is not used and not part of this repository. Clothes and equipment of the figures are made for this project.
