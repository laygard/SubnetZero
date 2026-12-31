"""Mixes steps and landings on every ground out of recordings of real boots.

Usage: python step_sounds.py <mods/base> <recordings> [part of a name ...]
Needs numpy, scipy and ffmpeg (libvorbis).

The recordings are single footfalls by Nox_Sound (CC0, see ASSETS.md), named "step-<ground>-<number>.*.mp3" as in
github.com/hoffspot/conquest, client/sounds. A recording is always the body of a step. Where nobody recorded a ground, or
where rubber soles make two of them sound alike, the calculated answer of the material lies on top of it: the hollow space
below a board, the ringing of a grating, the hard click of a tile.
"""
import glob
import os
import subprocess
import sys

import numpy as np
from scipy import signal

from weapon_sounds import RATE, Writer, add, band, bell, high, low, random, saturate, silence, strike, surroundings
from world_sounds import bubble, even, grains, modes

STEPS, LANDINGS = 6, 3
# A landing has to stand out clearly from the steps before it.
STEP_LOUDNESS, LAND_LOUDNESS = -21.0, -11.5
# Quiet hiss of the recordings must not become louder than this below the peak.
FLOOR = 0.004

GROUNDS = ("concrete", "asphalt", "stone", "gravel", "earth", "mud", "leaves", "sand", "snow", "grass", "wood", "metal", "tiles", "plastic", "water", "deep")

FOLDER = ""
READ = {}


def recording(ground, take):
    """One footfall, starting right at the first contact, with the same energy for all takes."""
    files = sorted(glob.glob(os.path.join(FOLDER, f"step-{ground}-*.mp3")))
    if not files:
        raise SystemExit(f"No recording step-{ground}-*.mp3 in {FOLDER}")
    path = files[take % len(files)]
    if path not in READ:
        raw = subprocess.run(["ffmpeg", "-v", "error", "-i", path, "-f", "f32le", "-ac", "1", "-ar", str(RATE), "-"], capture_output=True, check=True).stdout
        data = high(np.frombuffer(raw, "<f4").astype(float), 45)
        level = np.sqrt(np.convolve(data ** 2, np.ones(220) / 220, "same"))
        first = int(np.nonzero(level > level.max() * 0.06)[0][0])
        data = data[max(0, first - int(0.004 * RATE)):].copy()
        count = int(0.003 * RATE)
        data[:count] *= np.linspace(0, 1, count)
        # What is quieter than the noise of the microphone fades away.
        level = np.sqrt(np.convolve(data ** 2, np.ones(880) / 880, "same"))
        READ[path] = data * np.clip(level / (level.max() * FLOOR * 5), 0, 1) / level.max()
    return READ[path]


def speed(data, factor):
    """Above 1: shorter and higher, for a smaller and harder foot."""
    return signal.resample_poly(data, 1000, int(1000 * factor))


def bright(data, gain, frequency=2600):
    return bell(bell(data, frequency, gain, 0.5), frequency * 2.4, gain * 0.7, 0.6)


def footfall(ground, take, rng, seconds):
    result = silence(seconds)
    body = lambda name, factor=1.0: speed(recording(name, take), factor * rng.uniform(0.97, 1.03))
    if ground == "concrete":
        add(result, bright(body("dirt"), 5), 0)
    elif ground == "asphalt":
        # Rough: small stones scrape below the sole.
        add(result, bright(body("dirt", 0.94), 3), 0, 0.8)
        add(result, high(body("gravel", 1.2), 1500), 0.004, 1.1)
    elif ground == "stone":
        # The recording is dull. A hard edge at the heel tells stone from wood.
        add(result, bright(body("stone", 1.05), 14, 1900), 0)
        add(result, strike("stone", 1700, 0.03, rng, 1.8, 0.3), 0.001, 0.30)
    elif ground == "earth":
        add(result, low(body("dirt", 0.86), 900, 1), 0)
        add(result, body("grass", 0.9), 0, 0.35)
    elif ground in ("gravel", "mud", "leaves", "sand", "snow", "grass"):
        add(result, body(ground), 0)
        if ground == "grass":
            result = bright(result, 5, 3800)
    elif ground == "wood":
        add(result, body("wood"), 0)
        for at, gain in ((0.0, 0.42), (rng.uniform(0.055, 0.08), 0.2)):
            result += gain * modes(rng, seconds, ((118, 0.050, 0.8), (205, 0.042, 1.0), (362, 0.026, 0.7), (690, 0.013, 0.4)), at)
    elif ground == "metal":
        add(result, bright(body("stone", 1.08), 9), 0, 0.6)
        for at, gain in ((0.001, 0.6), (rng.uniform(0.055, 0.08), 0.3)):
            result += gain * modes(rng, seconds, ((247, 0.085, 0.7), (531, 0.105, 0.8), (894, 0.080, 0.6), (1630, 0.055, 0.45), (2710, 0.032, 0.3)), at)
            add(result, strike("grating", 1500, 0.09, rng, 0.9, 0.2), at, gain * 0.8)
    elif ground == "tiles":
        add(result, bright(body("stone", 1.2), 12, 3000), 0, 0.5)
        add(result, strike("tile", 2300, 0.04, rng, 1.2, 0.2), 0.001, 1.0)
        result += 0.45 * signal.fftconvolve(result, surroundings(0.3, 0.5, rng))[:len(result)]
    elif ground == "plastic":
        add(result, bright(body("dirt", 1.3), 4), 0, 0.5)
        result += 0.75 * modes(rng, seconds, ((176, 0.016, 0.6), (520, 0.020, 0.9), (1240, 0.013, 0.6)), 0.001)
    elif ground == "water":
        add(result, body("water", 1.05), 0)
    elif ground == "deep":
        # Up to the hips: slower, darker, and air comes up afterwards.
        add(result, low(body("water", 0.72), 2600, 1), 0)
        add(result, low(speed(recording("water", take + 2), 0.85), 1800, 1), 0.09, 0.6)
        for _ in range(7):
            result += bubble(rng, seconds, rng.uniform(0.08, 0.45), rng.uniform(220, 700), rng.uniform(0.06, 0.2))
    return result


LENGTHS = {"water": 0.6, "deep": 0.8, "leaves": 0.5, "gravel": 0.45, "sand": 0.5, "snow": 0.5, "mud": 0.5, "grass": 0.42, "metal": 0.45, "tiles": 0.4}


def step(ground, take):
    return even(footfall(ground, take - 1, random("recorded step", ground, take), LENGTHS.get(ground, 0.36)), STEP_LOUDNESS)


def land(ground, take):
    """Both feet at nearly the same time, with the whole weight: lower and longer than a step."""
    rng = random("landing", ground, take)
    seconds = LENGTHS.get(ground, 0.36) + 0.2
    result = silence(seconds)
    for i, (at, gain) in enumerate(((0.0, 1.0), (rng.uniform(0.018, 0.035), 0.85))):
        foot = footfall(ground, take * 2 + i, rng, seconds)
        add(result, signal.resample_poly(foot, 100, 88), at, gain)
    # The body goes into the knees, clothes and belt follow.
    weight = {"water": 0.35, "deep": 0.3, "sand": 0.8, "snow": 0.7, "grass": 0.8, "leaves": 0.7, "mud": 0.7}.get(ground, 1.0)
    result += weight * modes(rng, seconds, ((68, 0.050, 0.7), (104, 0.036, 0.5)), 0.002)
    result += 0.05 * grains(rng, seconds, 14, 0.06, 1200, 4200, 0.008, 0.03)
    if ground in ("water", "deep"):
        spray = band(rng.standard_normal(len(result)), 700, 6000)
        t = np.arange(len(result)) / RATE
        result += 0.22 * spray * np.minimum(1, t / 0.03) * np.exp(-t / 0.13)
        result += 0.5 * grains(rng, seconds, 40, 0.25, 1500, 6000, 0.006, 0.1)
    # The first contact is one short peak. Flattened, the whole landing can be louder.
    result = saturate(result / np.abs(result).max(), 3.5)
    return even(result, LAND_LOUDNESS, 0.08)


def main():
    global FOLDER
    base, FOLDER, wanted = sys.argv[1], sys.argv[2], sys.argv[3:]
    writer = Writer(os.path.join(base, "assets", "sounds"))
    for ground in GROUNDS:
        for kind, create, takes in (("step", step, STEPS), ("land", land, LANDINGS)):
            for take in range(1, takes + 1):
                name = f"{kind}_{ground}_{take}"
                if not wanted or any(part in name for part in wanted):
                    writer.ogg(name, create(ground, take), 5)
        print(ground, flush=True)


if __name__ == "__main__":
    main()
