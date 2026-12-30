"""Mixes breaking glass from short recordings: cracks, falling panes, crumbling car windows and steps on shards.

Usage: python sounds_glass.py <mods/base> <folder with impactGlass_*.ogg>
Needs numpy, scipy and ffmpeg (libvorbis). The recordings are the "Impact Sounds" by Kenney (www.kenney.nl, CC0), see ASSETS.md.
They are single knocks on glass. A pane that breaks is many of them: large pieces first, then everything that lands on the ground.
"""
import glob
import os
import subprocess
import sys

import numpy as np
from scipy import signal

from weapon_sounds import RATE, Writer, add, band, finish, high, loudness, random, saturate, silence, surroundings, unit


def read(folder, weight):
    """All takes of one weight, without the silence in front."""
    takes = []
    for path in sorted(glob.glob(os.path.join(folder, f"impactGlass_{weight}_*.ogg"))):
        data = np.frombuffer(subprocess.run(["ffmpeg", "-v", "error", "-i", path, "-f", "f32le", "-ac", "1", "-ar", str(RATE), "-"], capture_output=True, check=True).stdout, "<f4").astype(float)
        data = data / np.abs(data).max()
        takes.append(data[max(0, np.argmax(np.abs(data) > 0.03) - 20):])
    if not takes:
        raise SystemExit(f"no recordings of {weight} glass in {folder}")
    return takes


def knock(takes, rng, low, high_, seconds=None):
    """One piece: another recording, another size, and sometimes damped by what lies on it."""
    data = takes[rng.integers(len(takes))]
    pitch = np.exp(rng.uniform(np.log(low), np.log(high_)))
    result = np.interp(np.arange(0, len(data) - 1, pitch), np.arange(len(data)), data)
    if seconds:
        result = result[:int(seconds * 4 * RATE)] * np.exp(-np.arange(min(len(result), int(seconds * 4 * RATE))) / (seconds * RATE))
    return result


def snap(rng, seconds, bottom=1800):
    """The crack itself runs faster than sound through the glass: a very short, bright noise."""
    count = int(seconds * 8 * RATE)
    return high(rng.standard_normal(count), bottom) * np.exp(-np.arange(count) / (seconds * RATE)) * 0.4


def even(data, loud, fade=0.08):
    result = finish(data, 0.9, fade)
    return result * min(10 ** ((loud - loudness(result)) / 20), 0.92 / np.abs(result).max())


def crack(glass, take):
    """A bullet goes through, the pane stays in its frame and tears."""
    rng = random("glass-crack", take)
    result = silence(0.6)
    add(result, snap(rng, 0.003), 0, 1.3)
    add(result, knock(glass["heavy"], rng, 1.0, 1.35), 0, 1.0)
    add(result, knock(glass["medium"], rng, 1.3, 1.9), 0.004, 0.6)
    at = 0.012
    for _ in range(rng.integers(5, 9)):
        at += rng.exponential(0.02)
        add(result, snap(rng, 0.0012, 3000), at, rng.uniform(0.25, 0.7))
        add(result, knock(glass["light"], rng, 1.8, 3.2, 0.02), at, rng.uniform(0.1, 0.3))
    for _ in range(9):
        add(result, knock(glass["light"], rng, 2.0, 3.6, 0.03), 0.12 + rng.gamma(2, 0.06), rng.uniform(0.04, 0.16))
    result = result + 1.1 * high(result, 3600)
    return even(saturate(result / np.abs(result).max(), 1.6), -17.0)


def breaking(glass, take):
    """The whole pane falls: it bursts, large pieces hit the frame and each other, and half a second later all of it is on the ground."""
    rng = random("glass-break", take)
    result = silence(1.9)
    add(result, snap(rng, 0.012, 1200), 0, 1.5)
    for _ in range(4):
        add(result, knock(glass["heavy"], rng, 0.75, 1.25), rng.uniform(0, 0.03), 0.8)
    for _ in range(26):
        add(result, knock(glass["heavy" if rng.random() < 0.3 else "medium"], rng, 1.2, 2.6), rng.gamma(1.4, 0.055), rng.uniform(0.2, 0.6))
    for _ in range(45):
        add(result, knock(glass["light"], rng, 1.6, 3.8, 0.05), 0.02 + rng.gamma(1.6, 0.09), rng.uniform(0.08, 0.35))
    # It lands: the large pieces break once more.
    land = rng.uniform(0.42, 0.5)
    for _ in range(9):
        at = land + rng.gamma(1.6, 0.05)
        add(result, snap(rng, 0.004), at, rng.uniform(0.2, 0.5))
        add(result, knock(glass["heavy"], rng, 1.1, 2.0, 0.06), at, rng.uniform(0.3, 0.6))
    for _ in range(80):
        at = land + rng.gamma(1.7, 0.12)
        add(result, knock(glass["medium" if rng.random() < 0.3 else "light"], rng, 1.4, 4.0, 0.045), at, rng.uniform(0.06, 0.38) * np.exp(-(at - land) * 1.4))
    # Knocks on a table are duller than a pane that nobody holds.
    result = result + 1.4 * high(result, 3600)
    result = result + 0.16 * signal.fftconvolve(result, surroundings(0.4, 0.5, rng))[:len(result)]
    return even(saturate(result / np.abs(result).max(), 2.2), -14.0, 0.25)


def car(glass, take):
    """Toughened glass bursts all at once with a dull bang and trickles down like gravel."""
    rng = random("glass-car", take)
    result = silence(1.4)
    add(result, unit(band(rng.standard_normal(int(0.12 * RATE)), 220, 2600)) * np.exp(-np.arange(int(0.12 * RATE)) / (0.011 * RATE)), 0, 0.5)
    add(result, snap(rng, 0.016, 2200), 0.001, 1.3)
    for _ in range(3):
        add(result, knock(glass["heavy"], rng, 0.8, 1.1, 0.04), rng.uniform(0, 0.012), 0.5)
    for _ in range(260):
        at = 0.01 + rng.gamma(1.5, 0.13)
        add(result, knock(glass["light"], rng, 2.0, 4.2, 0.012), at, rng.uniform(0.05, 0.28) * np.exp(-at * 1.5))
    return even(saturate(result / np.abs(result).max(), 2.0), -15.0, 0.2)


def step(glass, take):
    """Shards crunch below a boot."""
    rng = random("glass-step", take)
    result = silence(0.38)
    for at, gain, count in ((0.0, 1.0, 15), (rng.uniform(0.07, 0.1), 0.7, 11)):
        for _ in range(count):
            start = at + rng.gamma(1.6, 0.017)
            add(result, snap(rng, 0.0014, 2400), start, gain * rng.uniform(0.2, 0.8))
            add(result, knock(glass["light"], rng, 1.5, 3.4, 0.014), start, gain * rng.uniform(0.15, 0.5))
        add(result, unit(band(rng.standard_normal(int(0.1 * RATE)), 1500, 7000)) * np.exp(-np.arange(int(0.1 * RATE)) / (0.02 * RATE)), at, gain * 0.1)
    return even(result, -22.0)


def main():
    base, recordings = sys.argv[1:3]
    glass = {weight: read(recordings, weight) for weight in ("light", "medium", "heavy")}
    writer = Writer(os.path.join(base, "assets", "sounds"))
    for name, create, takes in (("glass_crack", crack, 4), ("glass_break", breaking, 4), ("glass_car", car, 2), ("glass_step", step, 4)):
        for take in range(1, takes + 1):
            writer.ogg(f"{name}_{take}", create(glass, take), 5)
            print(f"{name}_{take}", flush=True)


if __name__ == "__main__":
    main()
