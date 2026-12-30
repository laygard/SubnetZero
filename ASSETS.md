# Assets

Source and license of every file that is not code.

| File | Author | Source | License |
|---|---|---|---|
| `mods/base/assets/**` | SubnetZero | made for this project with `tools/assets` | CC0 |
| `mods/base/assets/textures/*_photo_*`, `mods/base/assets/textures/sky_clouds.ktx2` | Poly Haven | https://polyhaven.com, names of the pictures in `tools/assets/photo_textures.py` and `photo_sky.py`, changed in color, contrast and format | CC0 |
| `mods/base/assets/details/*.glb` | Poly Haven | https://polyhaven.com, models `shrub_03`, `dandelion_01`, `nettle_plant`, `utility_box_01`, `concrete_road_barrier`, reduced and recolored with `tools/assets/photo_objects.py` | CC0 |
| `mods/base/assets/textures/road_*`, cracks in `wear_photo_*` | ambientCG, Asphalt Damage Set 001 | https://ambientcg.com/view?id=AsphaltDamageSet001, cut and recolored with `tools/assets/photo_overlays.py` and `photo_wear.py` | CC0 |
| `tools/assets/human.npz` | MakeHuman: Data Collection AB, Joel Palmius, Jonas Hauquier | https://github.com/makehumancommunity/mpfb2, commit `30c159e4632ce72a6c0c6ec9650987cf432608cc`, details below | CC0 |
| `tools/assets/motion.npz` | Mesh2Motion | https://github.com/Mesh2Motion/mesh2motion-app, commit `342da14956893dab0d2a4687588c2ce09f423e01`, details below | CC0 |
| `mods/base/maps/*.json`, `mods/base/decor/*.json` | SubnetZero | made for this project | CC0 |
| `src/Game/title.jpg`, `src/Game/logo.png` | SubnetZero | made for this project, rendered from our own models. The letters of the logo are drawn with the font Anton (OFL) | CC0 |
| `src/Game/anton.ttf` | The Anton Project Authors | https://github.com/google/fonts/tree/main/ofl/anton, license in `src/Game/anton-OFL.txt` | SIL Open Font License 1.1 |
| `mods/fun/assets/**` | SubnetZero | made for this project with `tools/assets` | CC0 |
| `mods/examples/*/assets/**`, `mods/examples/example_map/maps/*.json` | SubnetZero | made for this project with `tools/assets` | CC0 |

Models, textures and animations come from the scripts in `tools/assets` (Blender and Python), no external sources were used, except for the photographed surfaces, the sky and the small scanned things from Poly Haven, the bodies and the movement of the figures, the shots of the firearms, the steps and the breaking glass, see below. This includes the maps `power_plant.glb`, `freibad.glb`, `karawanserei.glb`, `fischerdorf.glb`, `wadi.glb` and `pegelturm.glb` with their signs, markings and leaves (scripts of the same names, `decals.py`, `scars.py`): the layouts are own designs, all symbols are generic and drawn by the script, no font is used. The two patches on the clothes of the figures (a fox and a tower) are own inventions as well, drawn by `emblems.py`. The chickens come from `props_animals.py`, their voices from `sounds_animals.py`. The other sounds are calculated, by `tools/assets/weapon_sounds.py` (special weapons, explosions and impacts on concrete), by `tools/assets/world_sounds.py` (impacts on other grounds, falling bodies, screams), by `tools/assets/water_sounds.py` (siren, swimming, diving, drowning), by `tools/assets/sounds.py` (signals) or by the game itself. Except for the breaking glass, these contain no recordings, and the screams do not imitate any from films. Fonts of the menus come from the operating system.

## Shots of the firearms

Shots, empty clicks and the moving parts while reloading of pistols, submachine guns, rifles, machine guns and shotguns (`mods/base/assets/sounds/weapons/`) are cut from the "Free Firearm Sound Library" by Ben Jaszczak and others, released as CC0 1.0. Used was the mirror https://github.com/buddingmonkey/FreeFirearmsSFXLibrary, commit `beb2f4041f3d6740fa0aeaf0e71159bd65a78c1b`, folder `Master Tracks`. `tools/assets/weapon_recordings.py` lists the used tracks and mixes them. The recordings themselves (9 GB) are not part of this repository.

Pitch, strength and echo are changed, and some weapons are mixed from two recordings. The weapons of the game are invented and do not represent the recorded ones.

## Steps and landings

`mods/base/assets/sounds/step_*.ogg` and `land_*.ogg` are mixed by `tools/assets/step_sounds.py` from recordings by Nox_Sound on Freesound (https://freesound.org/people/Nox_Sound/), released as CC0 1.0: numbers 490951 (hard dirty ground, wading), 530384 (gritty stones), 543685 (wood), 548384 (mud), 556002 (gravel), 556042 (grass), 558472 (rock), 564893 (wet sand) and 496420 (leaves), each at `https://freesound.org/s/<number>/`. Used were the single footfalls cut from them in https://github.com/hoffspot/conquest, commit `2d73b28ff1641c5fe14bc90f699077dbe5b1b79a`, folder `client/sounds`. The ringing of metal, the hollow sound of boards and plastic and the click of tiles are calculated and lie on top of a recording.

## Breaking glass

`glass_crack_*`, `glass_break_*`, `glass_car_*` and `glass_step_*` in `mods/base/assets/sounds/` are recordings of real glass from Freesound, all released as CC0 1.0. `tools/assets/sounds_glass.py` cuts them to length, sets their loudness and puts one recording for the burst and another for the landing together. The table in it says which recording is used where.

| Recording | Author | Taken from |
| --- | --- | --- |
| [Breaking Glass Sounds](https://freesound.org/people/C_Rogers/packs/12990/), numbers 203368 to 203380 | C_Rogers | https://github.com/yGabrielT/MonoCromo, commit `7a8039b0ef32f4ce314add560f767cf427be8cc7`, with the licence file of Freesound |
| [Glass Break](https://freesound.org/people/unfa/sounds/221528/) | unfa | https://github.com/Leonxlnx/issen, commit `20b3fdd4a235d4bf1df8492d7f7a745d119418c3`, `audio/CREDITS.md` |
| [Glass Shattering and Falling](https://freesound.org/people/221Beimesche/sounds/336425/) | 221Beimesche | the same |

## Body of the figures

`tools/assets/human_prepare.py` makes `human.npz` from the free base mesh of MakeHuman. Only data that the project releases as CC0 1.0 is read (`LICENSE.md`, part C, and `LICENSE.ASSETS.md` there), all from the folder `src/mpfb/data`:

- `3dobjs/base.obj`: base mesh and markers of the joints. The file itself says that it is CC0.
- `targets/macrodetails/`: the shapes named in the script for sex, age, muscles and proportions.
- `rigs/standard/rig.game_engine.json` and `weights.game_engine.json`: places of the bones and weights.

The program code of MakeHuman and MPFB (GPL and AGPL) is not used and not part of this repository. Clothes and equipment of the figures are made for this project.

## Movement of the figures

`tools/assets/motion_prepare.py` makes `motion.npz` from animations of Mesh2Motion. `LICENSE-CC0.MD` there releases all 3D models, rigs and animations as CC0 1.0. Used are only these files from `static/assets/human/animations`, no models and no program code:

`rifle-idle`, `rifle-walk`, `rifle-run`, `walk-backwards`, `strafe-left`, `strafe-right`, `jog`, `sprint`, `crouch-idle`, `crouch-walk`, `jump-air`, `death-a`, `death-b`, `death-c`, `death-d`, `hit-chest`, `hit-head`, `grenade-throw`, `rifle-reload`, `pistol-reload` (each `.glb`).

`tools/assets/motion.py` transfers them to our skeleton. How the arms hold a weapon is calculated there and does not come from the library.

## Pictures of the front page

`docs/bilder/` is our own work under CC0: drawn with HTML and SVG, with screenshots of the game and views of our own models. The lettering uses the font Sofia Sans (SIL Open Font License 1.1). `src/Game/icon.png` and `packaging/icon.ico` are our own work under CC0, too.
