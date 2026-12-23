# Assets

Source and license of every file that is not code.

| File | Author | Source | License |
|---|---|---|---|
| `mods/base/assets/**` | SubnetZero | made for this project with `tools/assets` | CC0 |
| `mods/base/maps/*.json`, `mods/base/decor/*.json` | SubnetZero | made for this project | CC0 |
| `mods/fun/assets/**` | SubnetZero | made for this project with `tools/assets` | CC0 |
| `mods/examples/*/assets/**`, `mods/examples/example_map/maps/*.json` | SubnetZero | made for this project with `tools/assets` | CC0 |

Models, textures and animations come from the scripts in `tools/assets` (Blender and Python), no external sources were used. This includes the maps `power_plant.glb`, `freibad.glb`, `karawanserei.glb` and `fischerdorf.glb` with their signs, markings and leaves (scripts of the same names, `decals.py`): the layouts are own designs, all symbols are generic and drawn by the script, no font is used. Sounds are calculated, by `tools/assets/weapon_sounds.py` (weapons, explosions, impacts, steps), by `tools/assets/sounds.py` (signals) or by the game itself. They contain no recordings. Fonts of the menus come from the operating system.

## Bilder der Startseite

`docs/bilder/` ist eigene Arbeit unter CC0: gezeichnet mit HTML und SVG, dazu Bildschirmfotos aus dem Spiel und Ansichten der eigenen Modelle. Die Beschriftung benutzt die Schrift Sofia Sans (SIL Open Font License 1.1). `src/Game/icon.png` und `packaging/icon.ico` sind ebenfalls eigene Arbeit unter CC0.
