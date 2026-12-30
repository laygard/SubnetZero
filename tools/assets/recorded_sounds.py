"""Mixes explosions, hits, breaking walls and things out of recordings of real ones.

Usage: python recorded_sounds.py <mods/base> <folder for the recordings> [part of a name ...]
Needs numpy, scipy and ffmpeg (libvorbis). Recordings that are not in the folder yet are loaded, about 10 MB.

All recordings are CC0 1.0. SOURCES names author, original page and the copy that is loaded, pinned to a commit; ASSETS.md
has the same list. A sound consists of a few layers: recording, from, seconds, start in the sound, gain in dB and optionally
speed, lowest and highest frequency. Every layer is brought to the same loudness first, so the gains mean what they say.
"""
import os
import subprocess
import sys
import urllib.parse
import urllib.request

import numpy as np
from scipy import signal

from weapon_sounds import RATE, Writer, add, high, loudness, low, saturate, silence

RAW = "https://raw.githubusercontent.com/"
GAMES = RAW + "webdevcody/survive-the-night-fps/9e32eb4514c27d6e418718b9ef3b7fe13297ac0e/client/audio/samples/"
GATES = RAW + "AnthonE/Gates/907e281edcfcb2e96b323cdc3ef6cb7ecac309ba/assets/sound/freesound/"
SIX = RAW + "jaher/shadow-six/fe0c992fdecce75507e019b650de697e8011fb7a/assets/audio/sfx/"
ISSEN = RAW + "Leonxlnx/issen/20b3fdd4a235d4bf1df8492d7f7a745d119418c3/audio/sfx/"
ARMOR = RAW + "scottschiller/ArmorAlley/20ffcb8ff05218f79acc568e3d2d3ea45c52227f/assets/audio/wav/"
ZUGRIFF = RAW + "birkmann/zugriff/4d0802ca1f826b073c0235d775681bbbca1e265f/assets/sounds/"
STRIKE = RAW + "StarKnightt/counter-strike-in-browser/190a277555ff6a1b7112090fc0a2db3189006db8/assets_src/audio_raw/"
REZ = RAW + "RezAIT00/rezsfx/2c8beb3a016d0521ad2eb37ee7902fe5ad49e1c9/packs/"
SECRET = "https://media.githubusercontent.com/media/Mooses2k/SecretHistories/902ce1c2702b9a9b5f71524ec35b8a5ff468f9a7/resources/sounds/impacts/"
BREAKING = ("rubberduck", "https://opengameart.org/content/75-cc0-breaking-falling-hit-sfx")
HARDWARE = ("rubberduck", "https://opengameart.org/content/100-cc0-metal-and-wood-sfx")
PROPS = ("rubberduck", "https://opengameart.org/content/100-cc0-sfx")
EFFECTS = ("rubberduck", "https://opengameart.org/content/100-cc0-sfx-2")
WATER = ("rubberduck", "https://opengameart.org/content/40-cc0-water-splash-slime-sfx")
HOUSE = ("OwlishMedia", "https://opengameart.org/content/202-more-sound-effects")


def freesound(*numbers):
    return " ".join(f"https://freesound.org/s/{number}/" for number in numbers)


# Name: copy that is loaded, author, original page.
SOURCES = {
    "near.ogg": (GAMES + "exp_near.ogg", "modusmogulus, derplayer", freesound(737321, 587193, 587194, 784163)),
    "far.ogg": (GAMES + "exp_far.ogg", "modusmogulus, Kinoton", freesound(734094, 516914)),
    "wood_break.ogg": (GAMES + "imp_wood_break.ogg", "Talitha5, egomassive, benjaminpotter, wavecal22", freesound(262538, 536777, 343164, 537459)),
    "body.ogg": (GAMES + "imp_body.ogg", "leonelmail", freesound(504626)),
    "bush.ogg": (GAMES + "bush_rustle.ogg", "j1987, DDT197, vibe_crc, sillygrizzlies", freesound(106114, 445788, 59315, 635053)),
    "branch.ogg": (GAMES + "branch_snap.ogg", "burnsie289, northern87, burbujafilms, kyles", freesound(152413, 369986, 392009, 452570)),
    "roar.ogg": (GAMES + "fire_roar.ogg", "kingsrow", freesound(181562)),
    "ignite.ogg": (GAMES + "fire_ignite.ogg", "ldezem, Jo000", freesound(386385, 687010)),
    "mountain.ogg": (GATES + "blast_0.ogg", "felix.blume", freesound(251401)),
    "demolition.ogg": (GATES + "blast_1.ogg", "alienistcog", freesound(125937)),
    "chimney.ogg": (GATES + "blast_2.ogg", "julujanus", freesound(768370)),
    "collapse_1.ogg": (GATES + "collapse_0.ogg", "xkeril", freesound(703247)),
    "collapse_2.ogg": (GATES + "collapse_1.ogg", "xkeril", freesound(703248)),
    "blast.flac": (RAW + "frostburn/amortization2/4f96af4fcdd4d290b208a3c980b50a312e4f0a78/sounds/855893__qubodup__blast.flac", "qubodup", freesound(855893)),
    "grenade.ogg": (SIX + "explosion_grenade/explosion_grenade_609587_0.ogg", "unfa", freesound(609587)),
    "ricochet_1.ogg": (SIX + "ricochet/ricochet_30932_2.ogg", "aust_paul", freesound(30932)),
    "ricochet_2.ogg": (SIX + "ricochet/ricochet_30932_3.ogg", "aust_paul", freesound(30932)),
    "planks_1.ogg": (SIX + "gate_debris/gate_debris_589866_1.ogg", "TheLittleCrow", freesound(589866)),
    "planks_2.ogg": (SIX + "gate_debris/gate_debris_589866_0.ogg", "TheLittleCrow", freesound(589866)),
    "splash_1.ogg": (SIX + "splash/splash_524524_1.ogg", "vero.marengere", freesound(524524)),
    "splash_2.ogg": (SIX + "splash/splash_524524_2.ogg", "vero.marengere", freesound(524524)),
    "splash_3.ogg": (SIX + "splash/splash_524524_3.ogg", "vero.marengere", freesound(524524)),
    "fall_1.ogg": (SIX + "body_fall/body_fall_853591_1.ogg", "Wigglesworth", freesound(853591)),
    "fall_2.ogg": (SIX + "body_fall/body_fall_853591_2.ogg", "Wigglesworth", freesound(853591)),
    "rockfall.mp3": (ISSEN + "debris__freesound_389303.mp3", "AlanCat", freesound(389303)),
    "bricks_fall.mp3": (ISSEN + "debris__freesound_567249.mp3", "iwanPlays", freesound(567249)),
    "brick_wall.mp3": (ISSEN + "debris__freesound_829103.mp3", "Squirrel_404", freesound(829103)),
    "bullet_concrete_1.wav": (SECRET + "522400__filmmakersmanual__bullet-concrete-hit-1.wav", "FilmmakersManual", freesound(522400)),
    "bullet_concrete_2.wav": (ARMOR + "522403__filmmakersmanual__bullet-concrete-hit-2_edit.wav", "FilmmakersManual", freesound(522403)),
    "bullet_concrete_3.wav": (ARMOR + "522402__filmmakersmanual__bullet-concrete-hit-3_edit.wav", "FilmmakersManual", freesound(522402)),
    "bullet_concrete_4.wav": (ARMOR + "522401__filmmakersmanual__bullet-concrete-hit-4_edit.wav", "FilmmakersManual", freesound(522401)),
    "bullet_metal_1.wav": (ARMOR + "522506__filmmakersmanual__bullet-metal-hit-2_edit.wav", "FilmmakersManual", freesound(522506)),
    "bullet_metal_2.wav": (ARMOR + "522507__filmmakersmanual__bullet-metal-hit-3_edit.wav", "FilmmakersManual", freesound(522507)),
    "bullet_metal_3.wav": (ARMOR + "522508__filmmakersmanual__bullet-metal-hit-4_edit.wav", "FilmmakersManual", freesound(522508)),
    "bullet_ground.mp3": (STRIKE + "impact_ground.mp3", "modusmogulus", freesound(789388)),
    "dirt_1.ogg": (ZUGRIFF + "impact_dirt_0.ogg", "worthahep88", freesound(319222, 319229)),
    "dirt_2.ogg": (ZUGRIFF + "impact_dirt_1.ogg", "worthahep88", freesound(319222, 319229)),
    "dirt_3.ogg": (ZUGRIFF + "impact_dirt_2.ogg", "worthahep88", freesound(319222, 319229)),
    "gas.ogg": (ZUGRIFF + "hiss_0.ogg", "Themiwa100", freesound(551429)),
    "flashbang.ogg": (ZUGRIFF + "flashbang_0.ogg", "modusmogulus", freesound(737326)),
    "debris_blast.ogg": (REZ + "field/audio/explosion-with-debris-367622.ogg", "FxKid2", freesound(367622)),
    "metal_boom.ogg": (REZ + "field/audio/metal-boom-209772.ogg", "Johnnyfarmer", freesound(209772)),
}
for prefix, origin, names in (
        ("break", BREAKING, "breaking-02 falling-06 metal-falling-01 metal-falling-02 rock-breaking-01 rock-breaking-02 rock-breaking-03 rock-falling-01 rock-falling-02 rock-falling-03 "
                            "rock-falling-08 rock-falling-09 wood-breaking-03 wood-breaking-04 wood-falling-01 wood-falling-02"),
        ("hardware", HARDWARE, "metal-falling-01 metal-falling-02 metal-hit-01 metal-hit-02 metal-sheet-01 metal-sheet-03 metal-sheet-05 metal-sheet-06 metal-slam-01 wood-breaking-01 wood-breaking-02 "
                               "wood-cracking-02 wood-cracking-03 wood-cracking-04 wood-falling-04 wood-falling-05 wood-hit-05 wood-hit-06 wood-hit-08 wood-slam-01 wood-slam-03 misc-07"),
        ("props", PROPS, "dishes-01 dishes-02 dishes-03 dishes-04"),
        ("effects", EFFECTS, "stones-01 stones-02 stones-03"),
        ("slime", WATER, "splash-04 splash-08 splash-09 splash-10"),
        ("household", HOUSE, "plastic-01 plastic-05 plastic-09 plastic-11 paper-stationery-06 paper-stationery-27")):
    for name in names.split():
        SOURCES[f"{prefix}-{name}.ogg"] = (f"{REZ}game/audio/{prefix}-{name}.ogg", *origin)

# Sound: file type, seconds, loudness of the loudest 100 ms, layers.
SOUNDS = {
    # Bang, pressure, and what comes down again.
    "explosion": ("wav", 3.0, -9.8, [("near", 0, 3.3, 0, 0), ("blast", 0, 1.7, 0, -4), ("bricks_fall", 0.5, 2.4, 0.4, -19, 1.1, 300)]),
    "explosion_2": ("wav", 3.0, -9.6, [("near", 9.458, 1.9, 0, 0), ("grenade", 0, 1.7, 0, -1), ("mountain", 0.05, 2.9, 0.05, -12), ("rockfall", 6.6, 2.2, 0.55, -21, 1.0, 300)]),
    "explosion_3": ("wav", 3.0, -10.2, [("near", 3.428, 3.0, 0, 0), ("far", 5.51, 2.9, 0.02, -8), ("debris_blast", 2.1, 2.4, 0.5, -17, 1.0, 250)]),
    "flash": ("wav", 1.9, -10.3, [("flashbang", 0, 1.9, 0, 0, 1.0, 60)]),
    "smoke": ("wav", 2.8, -17.5, [("gas", 0.05, 2.8, 0.03, 0), ("hardware-metal-hit-01", 0, 0.25, 0, 2, 0.8)]),
    "fire_start": ("ogg", 1.5, -15.0, [("ignite", 0.45, 1.1, 0, 0), ("ignite", 1.76, 0.75, 0.05, -3, 0.8), ("roar", 3, 1.4, 0.1, -10)]),

    # A bullet ends in something.
    "impact_1": ("wav", 0.4, -20.5, [("bullet_concrete_1", 0, 0.3, 0, 0), ("effects-stones-02", 0.02, 0.35, 0.03, -11, 1.1, 500)]),
    "impact_2": ("wav", 0.4, -20.5, [("bullet_concrete_2", 0, 0.35, 0, 0), ("effects-stones-03", 0.08, 0.35, 0.05, -10, 1.15, 500)]),
    "impact_3": ("wav", 0.4, -20.5, [("bullet_concrete_3", 0, 0.35, 0, 0), ("break-rock-falling-03", 0, 0.35, 0.05, -13, 1.2, 500)]),
    "impact_4": ("wav", 0.4, -20.5, [("bullet_concrete_4", 0, 0.35, 0, 0), ("break-rock-falling-08", 0.06, 0.3, 0.05, -11, 1.1, 500)]),
    "impact_metal_1": ("ogg", 0.65, -18.0, [("bullet_metal_1", 0, 0.6, 0, 0)]),
    "impact_metal_2": ("ogg", 0.65, -18.0, [("bullet_metal_2", 0, 0.6, 0, 0), ("ricochet_2", 0, 0.5, 0.01, -5)]),
    "impact_metal_3": ("ogg", 0.65, -18.0, [("bullet_metal_3", 0, 0.6, 0, 0)]),
    "impact_sheet_1": ("ogg", 0.45, -18.0, [("hardware-metal-sheet-05", 0, 0.27, 0, 0), ("bullet_metal_3", 0, 0.2, 0, -7)]),
    "impact_sheet_2": ("ogg", 0.45, -18.0, [("hardware-metal-sheet-01", 0, 0.4, 0, 0), ("hardware-metal-slam-01", 0, 0.4, 0, -3)]),
    "impact_sheet_3": ("ogg", 0.45, -18.0, [("hardware-metal-slam-01", 0, 0.4, 0, 0, 1.15), ("hardware-metal-hit-01", 0, 0.25, 0, -2)]),
    "impact_wood_1": ("ogg", 0.42, -18.0, [("hardware-wood-hit-08", 0, 0.35, 0, 0, 1.1), ("hardware-wood-cracking-02", 0, 0.24, 0, -2)]),
    "impact_wood_2": ("ogg", 0.42, -18.0, [("hardware-wood-hit-05", 0, 0.3, 0, 0), ("hardware-wood-cracking-04", 0, 0.24, 0, -1)]),
    "impact_wood_3": ("ogg", 0.42, -18.0, [("hardware-wood-slam-01", 0, 0.35, 0, 0, 1.2), ("hardware-wood-cracking-03", 0, 0.3, 0.004, -3)]),
    "impact_sand_1": ("ogg", 0.42, -18.0, [("bullet_ground", 0.245, 0.3, 0, 0), ("break-rock-falling-01", 0.3, 0.4, 0.05, -15, 1.3, 800)]),
    "impact_sand_2": ("ogg", 0.42, -18.0, [("dirt_3", 0, 0.4, 0, 0), ("bullet_ground", 0.245, 0.2, 0, -3, 0.9)]),
    "impact_sand_3": ("ogg", 0.42, -18.0, [("dirt_1", 0, 0.4, 0, -2), ("bullet_ground", 0.245, 0.3, 0, 0, 1.12)]),
    "impact_grass_1": ("ogg", 0.42, -18.0, [("dirt_1", 0, 0.4, 0, 0), ("bush", 0.05, 0.45, 0.01, -8, 1.1, 1200)]),
    "impact_grass_2": ("ogg", 0.42, -18.0, [("dirt_2", 0, 0.3, 0, 0, 1.1), ("bush", 2.344, 0.45, 0.01, -8, 1.1, 1200)]),
    "impact_grass_3": ("ogg", 0.42, -18.0, [("dirt_3", 0, 0.4, 0, 0, 0.85), ("bush", 6.682, 0.45, 0.01, -8, 1.1, 1200)]),
    "impact_tiles_1": ("ogg", 0.5, -18.0, [("bullet_concrete_1", 0, 0.3, 0, -2, 1.2, 200), ("props-dishes-02", 0, 0.45, 0, -2, 1.15), ("break-rock-breaking-03", 0, 0.4, 0.05, -9, 1.2, 800)]),
    "impact_tiles_2": ("ogg", 0.5, -18.0, [("bullet_concrete_3", 0, 0.3, 0, -2, 1.2, 200), ("props-dishes-04", 0, 0.45, 0, -2, 1.2), ("break-rock-breaking-02", 0, 0.4, 0.06, -9, 1.2, 800)]),
    "impact_tiles_3": ("ogg", 0.5, -18.0, [("bullet_concrete_4", 0, 0.3, 0, -2, 1.25, 200), ("props-dishes-03", 0, 0.5, 0, -3, 1.2), ("effects-stones-01", 0, 0.4, 0.08, -10, 1.2, 800)]),
    "impact_plastic_1": ("ogg", 0.42, -18.0, [("hardware-wood-hit-06", 0, 0.25, 0, 0, 1.15), ("household-plastic-09", 0.04, 0.35, 0, -3, 1.0, 400)]),
    "impact_plastic_2": ("ogg", 0.42, -18.0, [("hardware-wood-hit-05", 0, 0.25, 0, -2, 1.3), ("household-plastic-05", 0.1, 0.3, 0, -2, 1.0, 400)]),
    "impact_plastic_3": ("ogg", 0.42, -18.0, [("hardware-wood-hit-06", 0, 0.25, 0, 0, 1.0), ("household-plastic-11", 0.05, 0.3, 0, -3, 1.0, 400)]),
    "impact_water_1": ("ogg", 0.7, -18.0, [("slime-splash-09", 0, 0.35, 0, 0), ("splash_1", 0.5, 0.7, 0, -3, 1.2)]),
    "impact_water_2": ("ogg", 0.7, -18.0, [("slime-splash-10", 0, 0.3, 0, 0), ("splash_2", 0.42, 0.7, 0, -3, 1.2)]),
    "impact_water_3": ("ogg", 0.7, -18.0, [("slime-splash-09", 0, 0.35, 0, 0, 0.85), ("splash_3", 0.16, 0.7, 0, -3, 1.2)]),

    # Decoration breaks.
    "break_wood": ("wav", 0.95, -13.0, [("wood_break", 1.626, 0.9, 0, 0), ("hardware-wood-falling-05", 0, 0.65, 0.2, -9)]),
    "break_metal": ("wav", 1.1, -15.0, [("hardware-metal-sheet-03", 0, 0.55, 0, 0), ("hardware-metal-falling-02", 0, 0.9, 0.12, -5), ("hardware-metal-slam-01", 0, 0.5, 0, -2)]),
    "break_plastic": ("wav", 0.6, -16.0, [("break-breaking-02", 0, 0.45, 0, 0, 1.1, 150), ("household-plastic-01", 0.15, 0.45, 0.08, -8, 1.0, 400)]),
    "break_ceramic": ("wav", 0.85, -17.5, [("props-dishes-01", 0, 0.8, 0, 0, 1.05), ("break-rock-breaking-03", 0, 0.45, 0.12, -7, 1.1, 500)]),
    "break_cardboard": ("wav", 0.6, -19.0, [("household-paper-stationery-27", 0.26, 0.2, 0.02, -5, 0.7), ("dirt_1", 0, 0.3, 0, 0, 1.2), ("household-paper-stationery-06", 0.3, 0.5, 0.05, -13, 0.8)]),
    "break_plant": ("wav", 0.8, -17.0, [("bush", 6.682, 0.8, 0, 0), ("branch", 0, 0.4, 0.01, -3), ("branch", 2.32, 0.7, 0.06, -7)]),

    # Walls: a hole is torn, or it only gets cracks.
    "wall_concrete_1": ("ogg", 2.8, -11.5, [("chimney", 0, 2.3, 0, 0), ("collapse_1", 0, 2.5, 0.06, -2), ("bricks_fall", 0.3, 2.3, 0.45, -9, 0.9)]),
    "wall_concrete_2": ("ogg", 2.8, -11.5, [("demolition", 0.12, 2.6, 0, 0), ("break-rock-breaking-01", 0, 0.5, 0, 1, 0.7), ("rockfall", 6.6, 2.2, 0.5, -10, 0.9)]),
    "wall_concrete_3": ("ogg", 2.8, -11.5, [("collapse_2", 0, 2.3, 0, 0), ("brick_wall", 0.24, 2.6, 0, -2, 0.8), ("bricks_fall", 1.5, 2.2, 0.5, -10, 0.85)]),
    "wall_brick_1": ("ogg", 2.8, -11.5, [("brick_wall", 0.24, 2.8, 0, 0), ("collapse_1", 0, 2.4, 0.03, -7)]),
    "wall_brick_2": ("ogg", 2.8, -11.5, [("bricks_fall", 0, 3.0, 0.02, -1), ("brick_wall", 0.24, 0.8, 0, 0, 1.1), ("collapse_2", 0, 2.2, 0.03, -7)]),
    "wall_brick_3": ("ogg", 2.8, -11.5, [("brick_wall", 0.24, 2.8, 0, 0, 0.9), ("bricks_fall", 1.4, 2.6, 0.25, -4), ("chimney", 0, 1.5, 0, -7)]),
    "wall_sheet_1": ("ogg", 2.0, -12.0, [("metal_boom", 0.09, 1.2, 0, 0), ("hardware-metal-sheet-03", 0, 0.57, 0, 0, 0.75), ("hardware-metal-falling-01", 0, 1.7, 0.25, -7, 0.9)]),
    "wall_sheet_2": ("ogg", 2.0, -12.0, [("metal_boom", 0.09, 1.2, 0, -1, 1.15), ("hardware-metal-sheet-06", 0, 0.6, 0, 0, 0.7), ("break-metal-falling-01", 0, 1.1, 0.35, -5, 0.8)]),
    "wall_sheet_3": ("ogg", 2.0, -12.0, [("hardware-metal-slam-01", 0, 0.5, 0, 0, 0.7), ("hardware-metal-sheet-03", 0, 0.57, 0.02, 0, 0.65), ("hardware-metal-falling-02", 0, 0.9, 0.4, -5, 0.8)]),
    "wall_wood_1": ("ogg", 1.9, -12.0, [("wood_break", 1.626, 0.9, 0, 0, 0.85), ("hardware-wood-breaking-01", 0, 0.55, 0, -2, 0.8), ("planks_1", 0.04, 1.2, 0.35, -6)]),
    "wall_wood_2": ("ogg", 1.9, -12.0, [("wood_break", 0.2, 1.3, 0, 0), ("wood_break", 1.626, 0.4, 0, -2, 0.75), ("hardware-wood-falling-05", 0, 0.68, 0.5, -7, 0.8)]),
    "wall_wood_3": ("ogg", 1.9, -12.0, [("hardware-wood-slam-03", 0, 0.45, 0, 0, 0.7), ("wood_break", 3.676, 1.2, 0.02, -2), ("wood_break", 1.626, 0.9, 0.03, -3, 0.95), ("planks_2", 0.05, 0.7, 0.5, -7)]),
    "wall_concrete_crack": ("ogg", 1.3, -14.0, [("break-rock-breaking-01", 0, 0.6, 0, 0, 0.7), ("bullet_concrete_3", 0, 0.4, 0, 0, 0.6), ("rockfall", 6.6, 1.1, 0.12, -9)]),
    "wall_brick_crack": ("ogg", 1.3, -14.0, [("brick_wall", 0.24, 0.45, 0, 0, 1.15), ("break-rock-falling-09", 0, 0.7, 0.1, -5, 0.8), ("bricks_fall", 2.7, 1.1, 0.12, -9)]),
    "wall_sheet_crack": ("ogg", 1.0, -14.0, [("hardware-metal-slam-01", 0, 0.5, 0, 0, 0.8), ("hardware-metal-sheet-06", 0, 0.6, 0, -2, 0.8)]),
    "wall_wood_crack": ("ogg", 1.0, -14.0, [("hardware-wood-breaking-02", 0, 0.57, 0, -2, 0.8), ("hardware-wood-slam-03", 0, 0.45, 0, 0, 0.85), ("hardware-wood-cracking-03", 0, 0.3, 0.15, -6, 0.7)]),

    # Somebody with a lot of equipment falls down.
    "body_fall_1": ("ogg", 0.95, -17.0, [("body", 0.0, 0.95, 0, 0)]),
    "body_fall_2": ("ogg", 0.7, -17.0, [("fall_1", 0, 0.58, 0, 0)]),
    "body_fall_3": ("ogg", 0.7, -17.0, [("fall_2", 0, 0.6, 0, 0)]),
}

FOLDER = ""
READ = {}


def recording(name):
    if name not in READ:
        file = next(file for file in SOURCES if os.path.splitext(file)[0] == name)
        path = os.path.join(FOLDER, file)
        if not os.path.exists(path):
            address = urllib.parse.quote(SOURCES[file][0], safe=":/")
            with urllib.request.urlopen(address, timeout=60) as answer:
                data = answer.read()
            with open(path, "wb") as target:
                target.write(data)
        raw = subprocess.run(["ffmpeg", "-v", "error", "-i", path, "-f", "f32le", "-ac", "1", "-ar", str(RATE), "-"], capture_output=True, check=True).stdout
        READ[name] = np.frombuffer(raw, "<f4").astype(float)
    return READ[name]


def layer(name, start, seconds, speed=1.0, bottom=35, top=0):
    """A piece of a recording. It begins right where the sound does, so that layers hit together and nothing comes late."""
    data = recording(name)[int(start * RATE):int((start + seconds) * RATE)].copy()
    level = np.sqrt(np.convolve(data ** 2, np.ones(90) / 90, "same"))
    data = data[max(0, int(np.nonzero(level > level.max() * 0.12)[0][0]) - 60):]
    if speed != 1:
        data = signal.resample_poly(data, 1000, int(1000 * speed))
    data = high(data, bottom)
    if top:
        data = low(data, top)
    count, end = 40, min(int(0.35 * RATE), len(data) // 3)
    data[:count] *= np.linspace(0, 1, count)
    data[-end:] *= 0.5 + 0.5 * np.cos(np.linspace(0, np.pi, end))
    return data * 10 ** ((-20 - loudness(data)) / 20)


def mix(seconds, target, layers):
    result = silence(seconds)
    for name, start, length, at, gain, *more in layers:
        add(result, layer(name, start, length, *more), at, 10 ** (gain / 20))
    end = int(min(0.8, seconds / 3) * RATE)
    result[-end:] *= 0.5 + 0.5 * np.cos(np.linspace(0, np.pi, end))
    # Single peaks are rounded until the sound as a whole is as loud as it has to be.
    result /= np.abs(result).max()
    for drive in (0.01, 0.6, 1, 1.5, 2.2, 3, 4, 5.5):
        shaped = saturate(result, drive) * 0.92
        if loudness(shaped) >= target:
            break
    return shaped * min(1, 10 ** ((target - loudness(shaped)) / 20), 0.86 / np.abs(shaped).max())


def fire():
    """Three seconds that fit to themselves, for as long as it burns."""
    count, over = 3 * RATE, RATE // 2
    data = high(recording("roar")[6 * RATE:6 * RATE + count + over], 50)
    blend = np.linspace(0, 1, over)
    data[:over] = data[:over] * np.sqrt(blend) + data[count:] * np.sqrt(1 - blend)
    data = saturate(data[:count] / np.abs(data).max(), 2)
    return data * 10 ** ((-19 - loudness(data)) / 20)


def main():
    global FOLDER
    base, FOLDER, *wanted = sys.argv[1:]
    os.makedirs(FOLDER, exist_ok=True)
    writer = Writer(os.path.join(base, "assets", "sounds"))
    is_wanted = lambda name: not wanted or any(part in name for part in wanted)
    for name, (kind, *values) in SOUNDS.items():
        if is_wanted(name):
            data = mix(*values)
            writer.wav(name, data) if kind == "wav" else writer.ogg(name, data, 5)
            print(f"{name}: {loudness(data):.1f} LUFS, highest {np.abs(data).max():.2f}", flush=True)
    if is_wanted("fire"):
        writer.wav("fire", fire())


if __name__ == "__main__":
    main()
