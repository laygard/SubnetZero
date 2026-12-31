"""Mixes explosions, hits, breaking walls, water, signals, traps and chickens out of recordings of real ones.

Usage: python recorded_sounds.py <mods/base> <folder for the recordings> [part of a name ...]
Needs numpy, scipy and ffmpeg (libvorbis). Recordings that are not in the folder yet are loaded, about 15 MB.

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
ZUGRIFF = RAW + "birkmann/zugriff/4d0802ca1f826b073c0235d775681bbbca1e265f/assets/sounds/"
STRIKE = RAW + "StarKnightt/counter-strike-in-browser/190a277555ff6a1b7112090fc0a2db3189006db8/assets_src/audio_raw/"
REZ = RAW + "RezAIT00/rezsfx/2c8beb3a016d0521ad2eb37ee7902fe5ad49e1c9/packs/"
FIELD = REZ + "field/audio/"
SWIM = RAW + "cyberced21/project-serotonin/bc4dfe6948d14d58c5412039369651883abd0a09/audio/swim/"
IRINEU = RAW + "Mazzega720/irineu-mod/1530ab96ae785b8cb952f77de42b8703aad2a247/src/main/resources/assets/irineu/sounds/"
DARKWOOD = RAW + "Warexpor/DarkwoodMP-YokWare/a25513f1f6c3066d9dd9c619cbce89d3bafeb94a/DarkwoodMP.Mod/Resources/Radio/"
BREAKING = ("rubberduck", "https://opengameart.org/content/75-cc0-breaking-falling-hit-sfx")
HARDWARE = ("rubberduck", "https://opengameart.org/content/100-cc0-metal-and-wood-sfx")
PROPS = ("rubberduck", "https://opengameart.org/content/100-cc0-sfx")
WATER = ("rubberduck", "https://opengameart.org/content/40-cc0-water-splash-slime-sfx")
KENNEY = ("Kenney", "https://kenney.nl/assets/impact-sounds")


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
    "bullet_ground.mp3": (STRIKE + "impact_ground.mp3", "modusmogulus", freesound(789388)),
    "dirt_1.ogg": (ZUGRIFF + "impact_dirt_0.ogg", "worthahep88", freesound(319222, 319229)),
    "dirt_2.ogg": (ZUGRIFF + "impact_dirt_1.ogg", "worthahep88", freesound(319222, 319229)),
    "dirt_3.ogg": (ZUGRIFF + "impact_dirt_2.ogg", "worthahep88", freesound(319222, 319229)),
    "gas.ogg": (ZUGRIFF + "hiss_0.ogg", "Themiwa100", freesound(551429)),
    "flashbang.ogg": (ZUGRIFF + "flashbang_0.ogg", "modusmogulus", freesound(737326)),
    "metal_boom.ogg": (REZ + "field/audio/metal-boom-209772.ogg", "Johnnyfarmer", freesound(209772)),
    "bubbles.ogg": (FIELD + "bubbles-317654.ogg", "bernalchaves", freesound(317654)),
    "breath.ogg": (FIELD + "gasp-353924.ogg", "dr_skitz", freesound(353924)),
    "cough_1.ogg": (FIELD + "young-male-coughing-360890.ogg", "dinkdonkdork", freesound(360890)),
    "cough_2.ogg": (FIELD + "a-person-coughing-365476.ogg", "Caitlin_100", freesound(365476)),
    "glockenspiel.ogg": (FIELD + "glockenspiel-c-soft-long-161552.ogg", "frubu", freesound(161552)),
    "trumpet.ogg": (FIELD + "trumpet-e4-369912.ogg", "germanio", freesound(369912)),
    "snare.ogg": (FIELD + "snare-15-264787.ogg", "johnthewizar", freesound(264787)),
    "gong.ogg": (FIELD + "small-gong-soft-hit-369428.ogg", "cabled_mess", freesound(369428)),
    "horn.ogg": (FIELD + "beep-beep-394655.ogg", "DigPro120", freesound(394655)),
    "knock.ogg": (FIELD + "triple-knock-on-door-351144.ogg", "Tombombadil1988", freesound(351144)),
    "bell.ogg": (FIELD + "alarm-bell-418705.ogg", "Mrtenant", freesound(418705)),
    "cackling.ogg": (FIELD + "chicken-cackling-353252.ogg", "josepharaoh99 (now Jofae)", freesound(353252)),
    "hens.ogg": (FIELD + "chickens-hens-197103.ogg", "musicradiocreative", freesound(197103)),
    "cluck.ogg": (FIELD + "chicken-buck-233093.ogg", "JarredGibb", freesound(233093)),
    "hen_alarm.ogg": (FIELD + "chicken-single-alarm-call-316920.ogg", "Rudmer_Rotteveel", freesound(316920)),
    "rooster.ogg": (FIELD + "rooster-clucking-200335.ogg", "jsbarrett", freesound(200335)),
    "chicks.ogg": (FIELD + "rooster-and-chicks-116135.ogg", "Barbamiz", freesound(116135)),
    "wings_1.ogg": (FIELD + "bird-flap-330964.ogg", "Adam_N (account deleted)", freesound(330964)),
    "wings_2.ogg": (FIELD + "bird-flap-330966.ogg", "Adam_N (account deleted)", freesound(330966)),
    "scream_a.ogg": (FIELD + "cartoon-scream-1-416840.ogg", "AlineAudio (now tonsil5)", freesound(416840)),
    "scream_b.ogg": (FIELD + "weirdo-scream-353086.ogg", "GreatNate98", freesound(353086)),
    "scream_c.ogg": (FIELD + "cracky-scream-344029.ogg", "Reitanna", freesound(344029)),
    "scream_d.ogg": (FIELD + "scream01-360465.ogg", "Topschool", freesound(360465)),
    "scream_e.ogg": (FIELD + "scream-381951.ogg", "ngrib", freesound(381951)),
    "cowbell.ogg": (FIELD + "cowbell-single-02-350710.ogg", "RP1312", freesound(350710)),
    "cork.ogg": (REZ + "game/audio/accessory-bottle-glass-uncork-04.ogg", "Vehicle", "https://opengameart.org/content/fantasy-accessory-sfx-library"),
    "goose.ogg": (FIELD + "a-squeaking-goose-160686.ogg", "antique98", freesound(160686)),
    "ding.ogg": (FIELD + "microwave-ding-264152.ogg", "Reitanna", freesound(264152)),
    "saxophone.ogg": (FIELD + "toy-saxophone-126408.ogg", "wildebrasje", freesound(126408)),
    "giggle.ogg": (FIELD + "quick-giggle-351170.ogg", "Reitanna", freesound(351170)),
    "goat.ogg": (FIELD + "goat-273911.ogg", "beskhu", freesound(273911)),
    "strokes.mp3": (SWIM + "strokes.mp3", "dawidwmika", freesound(372518)),
    "below.mp3": (SWIM + "underwater.mp3", "Tim_Verberne", freesound(482167)),
    "siren.ogg": (SIX + "siren_handcrank/siren_handcrank_239498_0.ogg", "mikewest", freesound(239498)),
    "radio.wav": (DARKWOOD + "key.wav", "SEF7", freesound(701326)),
    "whistle.ogg": (IRINEU + "bestiario/flanelinha_assobio.ogg", "deleted_user_4389770", freesound(241258)),
    "boing.ogg": (IRINEU + "cultura/mola.ogg", "reelworldstudio", freesound(161122)),
    "scanner.ogg": (IRINEU + "economia/bip.ogg", "zerolagtime", freesound(144418)),
    "rain_open.ogg": (FIELD + "medium-rain-157433.ogg", "timgormly", freesound(157433)),
    "rain_close.ogg": (FIELD + "heavy-rain-close-up-382582.ogg", "macdaddyno1", freesound(382582)),
    "rain_on_roof.ogg": (FIELD + "heavy-rain-on-roof-397409.ogg", "edsward (now edschaefer)", freesound(397409)),
    "thunder_crack.ogg": (FIELD + "thunder2-394070.ogg", "sophoclesarvanitis", freesound(394070)),
    "thunder_huge.ogg": (FIELD + "06-10-2014-huge-thunder-from-lightning-strike-336314.ogg", "supercell10", freesound(336314)),
    "thunder_powerful.ogg": (FIELD + "thunder-powerful-242013.ogg", "Samulis", freesound(242013)),
    "thunder_isolated.ogg": (FIELD + "distant-thunder-isolated-414064.ogg", "dr19", freesound(414064)),
    "thunder_long.ogg": (FIELD + "long-thunder-edited-195436.ogg", "Littlebrojay", freesound(195436)),
    # No copy of these is known: download them from their page into the folder first, under the name that stands here.
    "winter_wind.mp3": (freesound(688841), "Elanor1995", freesound(688841)),
    "howling_wind.mp3": (freesound(405601), "DBlover", freesound(405601)),
    "ski_lift.mp3": (freesound(213382), "simeonleeder", freesound(213382)),
    "thunder_mountain.ogg": (FIELD + "thunderclap-on-the-mountain-of-the-high-atlas-in-morocco-155147.ogg", "felix.blume", freesound(155147)),
    "register.ogg": (IRINEU + "economia/caixa.ogg", "Zott820", freesound(209578)),
}
for prefix, origin, names in (
        ("break", BREAKING, "breaking-02 metal-falling-01 rock-breaking-01 rock-breaking-02 rock-breaking-03 rock-falling-01 rock-falling-02 rock-falling-03 rock-falling-05 "
                            "rock-falling-08 rock-falling-09"),
        ("hardware", HARDWARE, "metal-falling-01 metal-falling-02 metal-hit-01 metal-hit-02 metal-hit-03 metal-hit-04 metal-hit-05 metal-sheet-01 metal-sheet-03 metal-sheet-05 metal-sheet-06 metal-slam-01 wood-breaking-01 wood-breaking-02 "
                               "wood-cracking-02 wood-cracking-03 wood-cracking-04 wood-falling-05 wood-hit-05 wood-hit-06 wood-hit-08 wood-slam-01 wood-slam-03 metal-spring-02 tools-09"),
        ("props", PROPS, "dishes-01 dishes-02 dishes-03 dishes-04 other-02 other-05 other-06 other-07 spring-07 switch-01 switch-02"),
        ("slime", WATER, "splash-09 splash-10"),
        ("kenney-impact-impact", KENNEY, "soft-medium-000 soft-medium-001 soft-medium-002 punch-medium-000 punch-medium-001 punch-medium-002 punch-heavy-000 metal-light-000 bell-heavy-000 mining-000 mining-001 mining-002 mining-003")):
    for name in names.split():
        SOURCES[f"{prefix}-{name}.ogg"] = (f"{REZ}game/audio/{prefix}-{name}.ogg", *origin)

# Sound: file type, seconds, loudness of the loudest 100 ms, layers.
SOUNDS = {
    # Bang, pressure, and what comes down again.
    "explosion": ("wav", 3.0, -9.8, [("near", 0, 3.3, 0, 0), ("blast", 0, 1.7, 0, -4), ("bricks_fall", 0.5, 2.4, 0.4, -19, 1.1, 300)]),
    "explosion_2": ("wav", 3.0, -9.6, [("near", 9.458, 1.9, 0, 0), ("grenade", 0, 1.7, 0, -1), ("mountain", 0.05, 2.9, 0.05, -12), ("rockfall", 6.6, 2.2, 0.55, -21, 1.0, 300)]),
    "explosion_3": ("wav", 3.0, -10.2, [("near", 3.428, 3.0, 0, 0), ("far", 5.51, 2.9, 0.02, -8), ("bricks_fall", 1.5, 2.2, 0.5, -19, 0.95, 250)]),
    "flash": ("wav", 1.9, -10.3, [("flashbang", 0, 1.9, 0, 0, 1.0, 60)]),
    "smoke": ("wav", 2.8, -17.5, [("gas", 0.05, 2.8, 0.03, 0), ("hardware-metal-hit-01", 0, 0.25, 0, 2, 0.8)]),
    "fire_start": ("ogg", 1.5, -15.0, [("ignite", 0.45, 1.1, 0, 0), ("ignite", 1.76, 0.75, 0.05, -3, 0.8), ("roar", 3, 1.4, 0.1, -10)]),

    # A bullet ends in something.
    "impact_1": ("wav", 0.4, -20.5, [("break-rock-breaking-01", 0, 0.3, 0, 0, 1.15), ("kenney-impact-impact-mining-000", 0, 0.13, 0, -3, 1.2, 60), ("break-rock-falling-05", 0.05, 0.33, 0.04, -10, 1.15, 500)]),
    "impact_2": ("wav", 0.4, -20.5, [("break-rock-falling-02", 0, 0.3, 0, 0, 0.9), ("kenney-impact-impact-mining-001", 0, 0.13, 0, -3, 1.2, 60), ("break-rock-falling-09", 0.05, 0.33, 0.04, -10, 1.15, 500)]),
    "impact_3": ("wav", 0.4, -20.5, [("break-rock-falling-05", 0, 0.3, 0, 0, 0.85), ("kenney-impact-impact-mining-002", 0, 0.13, 0, -3, 1.2, 60), ("break-rock-falling-03", 0.05, 0.33, 0.04, -10, 1.15, 500)]),
    "impact_4": ("wav", 0.4, -20.5, [("break-rock-breaking-01", 0, 0.3, 0, 0, 0.95), ("kenney-impact-impact-mining-003", 0, 0.13, 0, -3, 1.2, 60), ("break-rock-falling-08", 0.05, 0.33, 0.04, -10, 1.15, 500)]),
    "impact_metal_1": ("ogg", 0.65, -18.0, [("hardware-metal-hit-04", 0, 0.37, 0, 0), ("hardware-metal-hit-03", 0, 0.4, 0, -4, 1.1)]),
    "impact_metal_2": ("ogg", 0.65, -18.0, [("hardware-metal-hit-05", 0, 0.3, 0, 0), ("ricochet_2", 0, 0.5, 0.01, -3)]),
    "impact_metal_3": ("ogg", 0.65, -18.0, [("hardware-metal-hit-02", 0, 0.42, 0, 0, 0.85), ("hardware-metal-hit-03", 0, 0.4, 0, -3, 1.35)]),
    "impact_sheet_1": ("ogg", 0.45, -18.0, [("hardware-metal-sheet-05", 0, 0.27, 0, 0), ("hardware-metal-hit-05", 0, 0.2, 0, -7)]),
    "impact_sheet_2": ("ogg", 0.45, -18.0, [("hardware-metal-sheet-01", 0, 0.4, 0, 0), ("hardware-metal-slam-01", 0, 0.4, 0, -3)]),
    "impact_sheet_3": ("ogg", 0.45, -18.0, [("hardware-metal-slam-01", 0, 0.4, 0, 0, 1.15), ("hardware-metal-hit-01", 0, 0.25, 0, -2)]),
    # A bullet ends in the plate of a shield, and a blow with it: first the air, then the plate.
    "impact_shield_1": ("ogg", 0.6, -16.5, [("hardware-metal-slam-01", 0, 0.45, 0, 0, 0.72), ("hardware-metal-hit-04", 0, 0.3, 0, -3, 0.8), ("kenney-impact-impact-punch-heavy-000", 0, 0.25, 0, -4, 0.8)]),
    "impact_shield_2": ("ogg", 0.6, -16.5, [("hardware-metal-slam-01", 0, 0.45, 0, 0, 0.64), ("hardware-metal-hit-05", 0, 0.3, 0, -2, 0.75), ("ricochet_2", 0, 0.45, 0.01, -9)]),
    "impact_shield_3": ("ogg", 0.6, -16.5, [("hardware-metal-hit-02", 0, 0.42, 0, 0, 0.62), ("hardware-metal-slam-01", 0, 0.4, 0, -2, 0.8), ("kenney-impact-impact-punch-heavy-000", 0, 0.25, 0, -4, 0.9)]),
    "impact_shield_4": ("ogg", 0.6, -16.5, [("hardware-metal-slam-01", 0, 0.45, 0, 0, 0.68), ("hardware-metal-hit-01", 0, 0.25, 0, -2, 0.7), ("hardware-metal-hit-03", 0, 0.35, 0.003, -7, 0.9)]),
    "weapons/shield_shot_1": ("wav", 0.6, -15.0, [("gas", 0.3, 0.2, 0, -14, 1.0, 60, 900), ("kenney-impact-impact-punch-heavy-000", 0, 0.35, 0.11, 0, 0.7), ("hardware-metal-slam-01", 0, 0.45, 0.11, -4, 0.6)]),
    "weapons/shield_shot_2": ("wav", 0.6, -15.0, [("gas", 0.7, 0.2, 0, -14, 1.0, 60, 900), ("kenney-impact-impact-punch-heavy-000", 0, 0.35, 0.11, 0, 0.62), ("hardware-metal-sheet-01", 0, 0.4, 0.11, -6, 0.6)]),
    "weapons/shield_shot_3": ("wav", 0.6, -15.0, [("gas", 1.1, 0.2, 0, -14, 1.0, 60, 900), ("kenney-impact-impact-punch-medium-001", 0, 0.35, 0.11, 0, 0.62), ("hardware-metal-slam-01", 0, 0.45, 0.11, -3, 0.68)]),
    "impact_wood_1": ("ogg", 0.42, -18.0, [("hardware-wood-hit-08", 0, 0.35, 0, 0, 1.1), ("hardware-wood-cracking-02", 0, 0.24, 0, -2)]),
    "impact_wood_2": ("ogg", 0.42, -18.0, [("hardware-wood-hit-05", 0, 0.3, 0, 0), ("hardware-wood-cracking-04", 0, 0.24, 0, -1)]),
    "impact_wood_3": ("ogg", 0.42, -18.0, [("hardware-wood-slam-01", 0, 0.35, 0, 0, 1.2), ("hardware-wood-cracking-03", 0, 0.3, 0.004, -3)]),
    "impact_sand_1": ("ogg", 0.42, -18.0, [("bullet_ground", 0.245, 0.3, 0, 0), ("break-rock-falling-01", 0.3, 0.4, 0.05, -15, 1.3, 800)]),
    "impact_sand_2": ("ogg", 0.42, -18.0, [("dirt_3", 0, 0.4, 0, 0), ("bullet_ground", 0.245, 0.2, 0, -3, 0.9)]),
    "impact_sand_3": ("ogg", 0.42, -18.0, [("dirt_1", 0, 0.4, 0, -2), ("bullet_ground", 0.245, 0.3, 0, 0, 1.12)]),
    "impact_grass_1": ("ogg", 0.42, -18.0, [("dirt_1", 0, 0.4, 0, 0), ("bush", 0.05, 0.45, 0.01, -8, 1.1, 1200)]),
    "impact_grass_2": ("ogg", 0.42, -18.0, [("dirt_2", 0, 0.3, 0, 0, 1.1), ("bush", 2.344, 0.45, 0.01, -8, 1.1, 1200)]),
    "impact_grass_3": ("ogg", 0.42, -18.0, [("dirt_3", 0, 0.4, 0, 0, 0.85), ("bush", 6.682, 0.45, 0.01, -8, 1.1, 1200)]),
    "impact_tiles_1": ("ogg", 0.5, -18.0, [("break-rock-falling-02", 0, 0.3, 0, -2, 1.0, 200), ("props-dishes-02", 0, 0.45, 0, -2, 1.15), ("break-rock-breaking-03", 0, 0.4, 0.05, -9, 1.2, 800)]),
    "impact_tiles_2": ("ogg", 0.5, -18.0, [("break-rock-falling-05", 0, 0.3, 0, -2, 1.0, 200), ("props-dishes-04", 0, 0.45, 0, -2, 1.2), ("break-rock-breaking-02", 0, 0.4, 0.06, -9, 1.2, 800)]),
    "impact_tiles_3": ("ogg", 0.5, -18.0, [("break-rock-breaking-01", 0, 0.3, 0, -2, 1.3, 200), ("props-dishes-03", 0, 0.5, 0, -3, 1.2), ("break-rock-falling-02", 0, 0.4, 0.08, -10, 1.2, 800)]),
    "impact_plastic_1": ("ogg", 0.42, -18.0, [("hardware-wood-hit-06", 0, 0.25, 0, 0, 1.15), ("props-other-05", 0, 0.35, 0, -3, 1.0, 400)]),
    "impact_plastic_2": ("ogg", 0.42, -18.0, [("hardware-wood-hit-05", 0, 0.25, 0, -2, 1.3), ("props-other-06", 0, 0.3, 0, -2, 1.0, 400)]),
    "impact_plastic_3": ("ogg", 0.42, -18.0, [("hardware-wood-hit-06", 0, 0.25, 0, 0, 1.0), ("props-other-07", 0, 0.3, 0, -3, 1.0, 400)]),
    "impact_water_1": ("ogg", 0.7, -18.0, [("slime-splash-09", 0, 0.35, 0, 0), ("splash_1", 0.5, 0.7, 0, -3, 1.2)]),
    "impact_water_2": ("ogg", 0.7, -18.0, [("slime-splash-10", 0, 0.3, 0, 0), ("splash_2", 0.42, 0.7, 0, -3, 1.2)]),
    "impact_water_3": ("ogg", 0.7, -18.0, [("slime-splash-09", 0, 0.35, 0, 0, 0.85), ("splash_3", 0.16, 0.7, 0, -3, 1.2)]),

    # Decoration breaks.
    "break_wood": ("wav", 0.95, -13.0, [("wood_break", 1.626, 0.9, 0, 0), ("hardware-wood-falling-05", 0, 0.65, 0.2, -9)]),
    "break_metal": ("wav", 1.1, -15.0, [("hardware-metal-sheet-03", 0, 0.55, 0, 0), ("hardware-metal-falling-02", 0, 0.9, 0.12, -5), ("hardware-metal-slam-01", 0, 0.5, 0, -2)]),
    "break_plastic": ("wav", 0.6, -16.0, [("break-breaking-02", 0, 0.45, 0, 0, 1.1, 150), ("props-other-02", 0, 0.31, 0.08, -8, 1.0, 400)]),
    "break_ceramic": ("wav", 0.85, -17.5, [("props-dishes-01", 0, 0.8, 0, 0, 1.05), ("break-rock-breaking-03", 0, 0.45, 0.12, -7, 1.1, 500)]),
    "break_cardboard": ("wav", 0.6, -19.0, [("kenney-impact-impact-soft-medium-001", 0, 0.18, 0, -2, 1.2), ("dirt_1", 0, 0.3, 0, 0, 1.2), ("bush", 2.344, 0.5, 0.05, -9, 0.9, 900)]),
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
    "wall_concrete_crack": ("ogg", 1.3, -14.0, [("break-rock-breaking-01", 0, 0.6, 0, 0, 0.7), ("kenney-impact-impact-mining-002", 0, 0.2, 0, -2, 0.9), ("rockfall", 6.6, 1.1, 0.12, -9)]),
    "wall_brick_crack": ("ogg", 1.3, -14.0, [("brick_wall", 0.24, 0.45, 0, 0, 1.15), ("break-rock-falling-09", 0, 0.7, 0.1, -5, 0.8), ("bricks_fall", 2.7, 1.1, 0.12, -9)]),
    "wall_sheet_crack": ("ogg", 1.0, -14.0, [("hardware-metal-slam-01", 0, 0.5, 0, 0, 0.8), ("hardware-metal-sheet-06", 0, 0.6, 0, -2, 0.8)]),
    "wall_wood_crack": ("ogg", 1.0, -14.0, [("hardware-wood-breaking-02", 0, 0.57, 0, -2, 0.8), ("hardware-wood-slam-03", 0, 0.45, 0, 0, 0.85), ("hardware-wood-cracking-03", 0, 0.3, 0.15, -6, 0.7)]),

    # Somebody with a lot of equipment falls down.
    "body_fall_1": ("ogg", 0.95, -17.0, [("body", 0.0, 0.95, 0, 0)]),
    "body_fall_2": ("ogg", 0.7, -17.0, [("fall_1", 0, 0.58, 0, 0)]),
    "body_fall_3": ("ogg", 0.7, -17.0, [("fall_2", 0, 0.6, 0, 0)]),

    # Water. "underwater" is a loop, see below.
    "swim_1": ("ogg", 0.95, -23.0, [("strokes", 63.5, 0.95, 0, 0, 1.0, 80)]),
    "swim_2": ("ogg", 0.95, -23.0, [("strokes", 33.18, 0.9, 0, 0, 1.0, 80)]),
    "swim_3": ("ogg", 0.95, -23.0, [("strokes", 5.68, 1.0, 0, 0, 1.0, 80)]),
    "gasp": ("ogg", 1.5, -19.0, [("breath", 0, 1.15, 0.1, 0, 0.9), ("splash_2", 0.42, 0.9, 0, -7)]),
    "choke_1": ("ogg", 1.25, -18.0, [("cough_1", 1.44, 1.0, 0, 0, 0.95, 60, 1600), ("bubbles", 0, 1.2, 0.05, -5)]),
    "choke_2": ("ogg", 1.25, -18.0, [("cough_2", 2.66, 1.2, 0, 0, 1.0, 60, 1600), ("bubbles", 0, 1.2, 0.1, -5, 0.9)]),
    "siren": ("ogg", 11.0, -17.0, [("siren", 3.0, 11.2, 0, 0, 1.0, 120)]),

    # Things that are done, and signals.
    "radio": ("wav", 0.62, -23.5, [("radio", 0.12, 0.55, 0, 0)]),
    "beep": ("wav", 0.13, -11.7, [("scanner", 0, 0.12, 0, 0)]),
    "buy": ("wav", 0.8, -18.0, [("register", 0.03, 0.85, 0, 0)]),
    "work": ("wav", 0.55, -24.9, [("hardware-tools-09", 0, 0.55, 0, 0)]),
    "level_up": ("wav", 0.9, -17.4, [("glockenspiel", 0, 0.5, 0, -2), ("glockenspiel", 0, 0.6, 0.09, -1, 1.26), ("glockenspiel", 0, 1.1, 0.18, 0, 1.498)]),
    "level_down": ("wav", 0.9, -17.7, [("glockenspiel", 0, 0.5, 0, 0, 0.749), ("glockenspiel", 0, 0.7, 0.16, 0, 0.561)]),
    "round_attack": ("wav", 1.6, -16.8, [("trumpet", 0.42, 0.25, 0, -2, 1.189), ("trumpet", 0.42, 0.25, 0.17, -2, 1.189), ("trumpet", 0.42, 1.3, 0.34, 0, 1.587),
                                         ("snare", 0, 0.5, 0, -6), ("snare", 0, 0.5, 0.17, -6), ("snare", 0, 0.9, 0.34, -3)]),
    "round_defend": ("wav", 1.6, -17.0, [("trumpet", 0.42, 0.45, 0, -1, 0.794), ("trumpet", 0.42, 1.3, 0.32, 0, 1.189), ("gong", 0.05, 1.8, 0, -10, 0.5), ("snare", 0, 0.9, 0.32, -6)]),
    "taunt_honk": ("wav", 0.72, -16.7, [("horn", 0.06, 0.66, 0, 0, 1.0, 150)]),
    "taunt_knock": ("wav", 1.0, -20.5, [("knock", 0.04, 1.1, 0, 0)]),
    "taunt_whistle": ("wav", 0.85, -9.4, [("whistle", 0, 0.82, 0, 0, 1.0, 400)]),
    "trap_alarm": ("wav", 1.05, -6.9, [("bell", 0.22, 1.1, 0, 0, 1.0, 200)]),
    "trap_click": ("wav", 0.3, -17.4, [("props-switch-02", 0, 0.3, 0, 0), ("hardware-metal-hit-02", 0, 0.2, 0.05, -8, 1.3)]),
    "trap_gift": ("wav", 1.1, -14.3, [("glockenspiel", 0, 0.5, 0, -2), ("glockenspiel", 0, 0.5, 0.11, -2, 1.26), ("glockenspiel", 0, 0.5, 0.22, -1, 1.498), ("glockenspiel", 0, 1.3, 0.33, 0, 2.0)]),
    "trap_snap": ("wav", 0.5, -16.2, [("hardware-wood-slam-01", 0, 0.35, 0, 0, 1.3), ("hardware-metal-spring-02", 0, 0.45, 0, -3)]),
    "trap_spring": ("wav", 0.9, -16.5, [("boing", 0, 0.86, 0, 0), ("props-spring-07", 0, 0.5, 0, -5)]),
    "hit": ("ogg", 0.12, -22.0, [("kenney-impact-impact-metal-light-000", 0, 0.12, 0, 0, 1.4, 500), ("kenney-impact-impact-punch-medium-000", 0, 0.12, 0, -4, 1.5, 200)]),
    "kill": ("ogg", 0.5, -18.0, [("kenney-impact-impact-bell-heavy-000", 0, 0.6, 0, 0, 1.2, 200), ("kenney-impact-impact-punch-heavy-000", 0, 0.3, 0, 0)]),
    # Somebody hits a head. A frying pan is a slow cowbell with a punch below it.
    "headshot_pan": ("ogg", 0.75, -15.5, [("cowbell", 0.03, 1.1, 0, 0, 0.66, 250), ("kenney-impact-impact-bell-heavy-000", 0, 0.7, 0, -3, 1.12, 200), ("kenney-impact-impact-punch-heavy-000", 0, 0.25, 0, -3)]),
    "headshot_spring": ("ogg", 0.85, -15.5, [("boing", 0, 0.86, 0.02, 0), ("cowbell", 0.03, 0.12, 0, -3, 0.9, 250), ("kenney-impact-impact-punch-heavy-000", 0, 0.2, 0, -4)]),
    "headshot_goose": ("ogg", 0.5, -15.5, [("goose", 3.05, 0.17, 0.03, 0, 0.95, 300), ("goose", 3.05, 0.17, 0.2, -2, 1.2, 300), ("kenney-impact-impact-punch-heavy-000", 0, 0.2, 0, -9)]),
    "headshot_cork": ("ogg", 0.8, -15.5, [("cork", 0, 0.4, 0, 0), ("ding", 0.03, 0.75, 0.12, 3, 1.0, 300)]),
    "headshot_horn": ("ogg", 1.0, -15.5, [("saxophone", 0, 1.2, 0.03, 0, 1.25, 200), ("kenney-impact-impact-punch-heavy-000", 0, 0.2, 0, -8)]),
    "headshot_giggle": ("ogg", 0.8, -15.5, [("cowbell", 0.03, 0.5, 0, 0, 0.66, 250), ("kenney-impact-impact-punch-heavy-000", 0, 0.25, 0, -3), ("giggle", 0.05, 0.5, 0.24, 0, 1.05, 250)]),
    "headshot_goat": ("ogg", 0.9, -15.5, [("goat", 0.55, 0.9, 0.05, 0, 1.05, 350), ("kenney-impact-impact-punch-heavy-000", 0, 0.25, 0, -8)]),
    "hurt_1": ("ogg", 0.35, -20.7, [("kenney-impact-impact-punch-medium-000", 0, 0.3, 0, 0), ("kenney-impact-impact-soft-medium-000", 0, 0.12, 0.03, -6)]),
    "hurt_2": ("ogg", 0.35, -20.7, [("kenney-impact-impact-punch-medium-001", 0, 0.3, 0, 0), ("kenney-impact-impact-soft-medium-001", 0, 0.18, 0.03, -6)]),
    "hurt_3": ("ogg", 0.35, -20.7, [("kenney-impact-impact-punch-medium-002", 0, 0.3, 0, 0), ("kenney-impact-impact-soft-medium-002", 0, 0.12, 0.03, -6)]),
    "menu": ("ogg", 0.12, -26.0, [("props-switch-01", 0, 0.12, 0, 0)]),

    # Chickens.
    "chicken_cluck_1": ("ogg", 0.7, -25.0, [("cluck", 0.28, 0.45, 0, 0, 1.0, 250), ("cluck", 0.8, 0.2, 0.45, -3, 1.05, 250)]),
    "chicken_cluck_2": ("ogg", 0.55, -25.0, [("hens", 0.03, 0.5, 0, 0, 1.0, 400)]),
    "chicken_cluck_3": ("ogg", 0.9, -25.0, [("cluck", 0.8, 0.5, 0, 0, 0.92, 250), ("cluck", 0.52, 0.15, 0.62, -3, 0.95, 250)]),
    "chicken_cluck_4": ("ogg", 0.9, -25.0, [("rooster", 8.9, 0.85, 0, 0, 1.0, 500)]),
    "chicken_cluck_5": ("ogg", 0.8, -25.0, [("rooster", 11.12, 0.72, 0, 0, 1.0, 500)]),
    "chicken_cackle_1": ("ogg", 1.2, -16.2, [("hen_alarm", 0, 1.16, 0, 0, 1.0, 300)]),
    "chicken_cackle_2": ("ogg", 1.65, -16.2, [("cackling", 4.0, 1.7, 0, 0, 1.0, 300)]),
    "chicken_cackle_3": ("ogg", 1.05, -16.2, [("cackling", 5.7, 1.1, 0, 0, 1.0, 300)]),
    "chicken_cackle_4": ("ogg", 1.6, -16.2, [("rooster", 8.2, 1.6, 0, 0, 1.0, 400)]),
    "chicken_flutter_1": ("ogg", 0.9, -21.1, [("wings_1", 0.1, 0.9, 0, 0, 1.0, 120)]),
    "chicken_flutter_2": ("ogg", 0.9, -21.1, [("wings_2", 0.08, 0.9, 0, 0, 1.0, 120)]),
    "chicken_flutter_3": ("ogg", 1.4, -21.1, [("wings_2", 0.08, 0.7, 0, 0, 1.15, 120), ("wings_1", 0.1, 0.9, 0.42, -1, 1.1, 120)]),
    "chicken_peep_1": ("ogg", 0.8, -27.2, [("chicks", 1.1, 0.8, 0, 0, 1.0, 2300)]),
    "chicken_peep_2": ("ogg", 0.8, -27.2, [("chicks", 2.3, 0.8, 0, 0, 1.0, 2300)]),
    "chicken_peep_3": ("ogg", 0.8, -27.2, [("chicks", 4.4, 0.6, 0, 0, 1.05, 2300)]),

    # Somebody dies in an unnecessarily dramatic way.
    "scream_1": ("ogg", 1.7, -15.0, [("scream_b", 0, 1.65, 0, 0, 1.0, 150)]),
    "scream_2": ("ogg", 1.1, -15.0, [("scream_a", 0, 1.0, 0, 0, 0.9, 150)]),
    "scream_3": ("ogg", 0.8, -15.0, [("scream_b", 2.0, 0.8, 0, 0, 1.0, 150)]),
    "scream_4": ("ogg", 0.8, -15.0, [("scream_c", 0, 0.62, 0, 0, 0.8, 150)]),
    "scream_5": ("ogg", 1.0, -15.0, [("scream_d", 0, 0.72, 0, 0, 0.75, 150)]),
    "scream_6": ("ogg", 1.4, -15.0, [("scream_e", 1.2, 1.2, 0, 0, 0.85, 150)]),

    # Lightning close by cracks, one far away only rolls. Between the peaks the recordings hiss, that is cut off at the top.
    "thunder_near_1": ("ogg", 4.2, -12.0, [("thunder_crack", 0.35, 4.2, 0, 0, 1.0, 35, 9000), ("thunder_powerful", 0.2, 4.2, 0.9, -5, 0.85, 30, 1800)]),
    "thunder_near_2": ("ogg", 8.0, -12.0, [("thunder_huge", 1.9, 8.0, 0, 0, 1.0, 30, 8000)]),
    "thunder_near_3": ("ogg", 7.5, -12.0, [("thunder_powerful", 0, 7.5, 0, 0, 1.0, 30, 3500), ("thunder_crack", 1.0, 3.0, 0.02, -7, 0.8, 200, 7000)]),
    "thunder_far_1": ("ogg", 13.0, -17.0, [("thunder_isolated", 0.1, 13.0, 0, 0, 1.0, 30, 900)]),
    "thunder_far_2": ("ogg", 7.9, -17.0, [("thunder_long", 0.1, 7.9, 0, 0, 0.9, 30, 1100)]),
    "thunder_far_3": ("ogg", 9.0, -17.0, [("thunder_mountain", 0.6, 9.0, 0, 0, 0.9, 30, 1100)]),
}

# Loop: file type, recording, from, seconds, lowest frequency, loudness.
LOOPS = {
    "rain_open": ("ogg", "rain_open", 2, 20, 90, -21),
    "rain_heavy": ("ogg", "rain_close", 0, 9, 90, -20),
    "rain_roof": ("ogg", "rain_on_roof", 1, 15, 60, -21),
    "fire": ("wav", "roar", 6, 3, 50, -19),
    "wind_winter": ("ogg", "winter_wind", 60, 40, 60, -22),
    "wind_blizzard": ("ogg", "howling_wind", 25, 40, 60, -20),
    "lift": ("ogg", "ski_lift", 48, 13, 50, -20),
    "underwater": ("ogg", "below", 20, 8, 40, -22),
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


def loop(name, start, seconds, bottom, target):
    """A piece that fits to itself, for as long as it is needed."""
    count, over = seconds * RATE, RATE // 2
    data = high(recording(name)[start * RATE:start * RATE + count + over], bottom)
    blend = np.linspace(0, 1, over)
    data[:over] = data[:over] * np.sqrt(blend) + data[count:] * np.sqrt(1 - blend)
    data = saturate(data[:count] / np.abs(data).max(), 2)
    return data * 10 ** ((target - loudness(data)) / 20)


def main():
    global FOLDER
    base, FOLDER, *wanted = sys.argv[1:]
    os.makedirs(FOLDER, exist_ok=True)
    writer = Writer(os.path.join(base, "assets", "sounds"))
    is_wanted = lambda name: not wanted or any(part in name for part in wanted)
    for name, (kind, *values) in (SOUNDS | LOOPS).items():
        if is_wanted(name):
            data = loop(*values) if name in LOOPS else mix(*values)
            writer.wav(name, data) if kind == "wav" else writer.ogg(name, data, 5)
            print(f"{name}: {loudness(data):.1f} LUFS, highest {np.abs(data).max():.2f}", flush=True)


if __name__ == "__main__":
    main()
