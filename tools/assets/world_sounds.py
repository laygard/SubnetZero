"""Calculates bullets on glass, and has the tools for other sounds of the world. What is made of recordings: recorded_sounds.py and step_sounds.py.

Usage: python world_sounds.py <mods/base> [part of a name ...]
Needs numpy, scipy and ffmpeg (libvorbis).
"""
import os
import sys

import numpy as np

from weapon_sounds import RATE, Writer, add, band, finish, high, loudness, random, saturate, silence

IMPACT_TAKES = 3

IMPACT_LOUDNESS = -18.0


def even(data, loud, fade=0.05):
    result = finish(data, 0.9, fade)
    return result * min(10 ** ((loud - loudness(result)) / 20), 0.92 / np.abs(result).max())


def times(count):
    return np.arange(count) / RATE


def grains(rng, seconds, count, spread, bottom, top, length, start=0.0):
    """Many small parts, one after the other: sand, crumbs, leaves, drops."""
    result = silence(seconds)
    for _ in range(count):
        size = max(24, int(rng.uniform(0.4, 1.6) * length * RATE))
        grain = band(rng.standard_normal(size), bottom, top) * np.exp(-np.arange(size) / (size / 5))
        add(result, grain, start + rng.gamma(1.7, spread / 1.7), rng.uniform(0.2, 1))
    return result


def modes(rng, seconds, notes, start=0.0):
    """Something solid rings. notes: frequency, decay in seconds, strength."""
    result = silence(seconds)
    t = times(len(result) - int(start * RATE))
    add(result, sum(a * np.sin(2 * np.pi * f * rng.uniform(0.97, 1.03) * t + rng.uniform(0, 6)) * np.exp(-t / d) for f, d, a in notes) * np.minimum(1, t / 0.0006), start)
    return result


def bubble(rng, seconds, start, frequency, strength):
    """An air bubble in water: a short tone that rises."""
    result = silence(seconds)
    length = rng.uniform(0.02, 0.06)
    t = times(int(length * 4 * RATE))
    phase = 2 * np.pi * np.cumsum(frequency * (1 + 1.6 * t / length / 4)) / RATE
    add(result, strength * np.sin(phase) * np.exp(-t / length) * np.minimum(1, t / 0.002), start)
    return result


# ---------------------------------------------------------------- bullets

def impact(ground, take):
    rng = random("impact", ground, take)
    seconds = 0.7
    result = silence(seconds)
    t = times(len(result))
    if ground == "glass":
        result += 0.9 * high(rng.standard_normal(len(t)), 3000) * np.exp(-t / 0.004)
        for _ in range(26):
            f = rng.uniform(2400, 9500)
            result += modes(rng, seconds, ((f, rng.uniform(0.01, 0.05), rng.uniform(0.05, 0.3)), (f * 1.52, 0.012, 0.08)), rng.gamma(1.5, 0.09) % (seconds - 0.05))
    return even(saturate(result / np.abs(result).max(), 1.5), IMPACT_LOUDNESS, 0.1)


def main():
    base, wanted = sys.argv[1], sys.argv[2:]
    writer = Writer(os.path.join(base, "assets", "sounds"))
    files = {}
    for ground in ("glass",):
        files.update({f"impact_{ground}_{take}": (impact, ground, take) for take in range(1, IMPACT_TAKES + 1)})
    for name, (create, *values) in files.items():
        if not wanted or any(part in name for part in wanted):
            writer.ogg(name, create(*values), 5)
            print(name, flush=True)


if __name__ == "__main__":
    main()
