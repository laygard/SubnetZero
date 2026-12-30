"""Calculates the sounds of rising water: the siren, strokes of a swimmer, the world below the surface and the fight for air.

Usage: python water_sounds.py <mods/base> [part of a name ...]
Needs numpy, scipy and ffmpeg (libvorbis). Everything is original synthesis, no recordings are used.
"""
import os
import sys

import numpy as np
from scipy import signal

from weapon_sounds import RATE, Writer, add, band, high, low, random, saturate, silence, surroundings
from world_sounds import bubble, even, grains, times, voice


def siren():
    """A motor siren in a tower of concrete: it runs up, howls and runs down, twice."""
    seconds = 11.0
    t = times(int(seconds * RATE))
    speed = np.interp(t, [0, 2.6, 4.4, 5.6, 7.6, 8.9, 11], [90, 430, 440, 300, 440, 445, 110])
    speed = low(speed - speed[0], 3, 1) + speed[0]
    phase = 2 * np.pi * np.cumsum(speed) / RATE
    # Two rows of holes in the rotor give two tones, a minor third apart.
    tone = sum(gain * np.sin(phase * ratio * k + k) / k ** 1.25 for ratio, gain in ((1, 1), (1.2, 0.75)) for k in range(1, 9))
    rng = random("siren", 1)
    air = band(rng.standard_normal(len(t)), 300, 2500) * 0.12 * speed / 440
    loud = np.interp(t, [0, 1.2, 4.4, 5.6, 7.4, 9, 11], [0, 0.6, 1, 0.55, 1, 0.9, 0])
    dry = low(saturate((tone / 3 + air) * loud, 1.3), 3200, 1)
    room = signal.fftconvolve(dry, surroundings(1.8, 0.7, rng))[:len(dry)]
    return even(dry + 0.5 * room / np.abs(room).max(), -17.0, 0.4)


def swim(take):
    """An arm goes through the water: the hand dips in, a soft rush, drops at the end."""
    rng = random("swim", take)
    seconds = 0.95
    t = times(int(seconds * RATE))
    rush = band(rng.standard_normal(len(t)), 180, 1500) * np.exp(-((t - 0.24) / 0.15) ** 2)
    splash = high(band(rng.standard_normal(len(t)), 700, 5200), 700) * np.exp(-((t - 0.10) / 0.055) ** 2) * 0.5
    result = rush + splash + grains(rng, seconds, 34, 0.16, 900, 5200, 0.012, 0.22) * 0.35
    for _ in range(7):
        result += bubble(rng, seconds, rng.uniform(0.1, 0.6), rng.uniform(350, 950), rng.uniform(0.1, 0.35))
    return even(result, -23.0)


def underwater():
    """A dull roar with single bubbles. The end fits to the beginning, it runs as long as somebody dives."""
    seconds, over = 8.0, 1.0
    rng = random("underwater", 1)
    t = times(int((seconds + over) * RATE))
    result = band(rng.standard_normal(len(t)), 40, 260) * (1 + 0.35 * np.sin(2 * np.pi * t / 4 + 1))
    result = result / np.abs(result).max() + sum(0.05 * np.sin(2 * np.pi * f * t + rng.uniform(0, 6)) for f in (55.5, 83.0, 110.5))
    for start in np.sort(rng.uniform(0.2, seconds - 0.6, 16)):
        for i in range(rng.integers(1, 5)):
            result += bubble(rng, seconds + over, start + i * rng.uniform(0.04, 0.09), rng.uniform(260, 620), rng.uniform(0.08, 0.24))
    count = int(over * RATE)
    fade = np.linspace(0, 1, count)
    loop = result[:-count].copy()
    loop[:count] = loop[:count] * np.sqrt(fade) + result[-count:] * np.sqrt(1 - fade)
    return even(loop, -22.0, 0.002)


def gasp():
    """Somebody breaks through the surface and draws in air."""
    rng = random("gasp", 1)
    seconds = 1.5
    t = times(int(seconds * RATE))
    splash = band(rng.standard_normal(len(t)), 500, 5500) * np.exp(-t / 0.10) * 0.8 + grains(rng, seconds, 60, 0.22, 1200, 6000, 0.012, 0.05) * 0.5
    noise = rng.standard_normal(len(t))
    breath = sum(gain * band(noise, f * 0.8, f * 1.25) for f, gain in ((650, 0.5), (1250, 1.0), (2700, 0.7), (4300, 0.3)))
    breath *= np.interp(t, [0, 0.12, 0.42, 0.62, 0.78, 0.98, 1.3, 1.5], [0, 0.1, 1.2, 0.1, 0.1, 0.55, 0.12, 0])
    throat = voice("gasp", 0.55, ((0, 190), (0.6, 330), (1, 250)), ((0, "a"), (1, "o")), 1.0, (9, 0.02), breath=0.8, rough=0.5, loud=((0, 0), (0.4, 0.35), (1, 0)))
    result = splash + breath
    add(result, throat, 0.12, 0.3)
    return even(result, -19.0)


def choke(take):
    """No air any more: a dull cry in the throat and a burst of bubbles."""
    rng = random("choke", take)
    seconds = 1.25
    result = silence(seconds)
    start = 160 if take == 1 else 185
    cry = voice(f"choke{take}", 0.75, ((0, start), (0.25, start * 1.5), (0.6, start * 1.2), (1, start * 0.7)), ((0, "u"), (0.4, "o"), (1, "u")), 1.0, (11, 0.05), breath=0.3, rough=0.7,
                loud=((0, 0), (0.08, 1), (0.3, 0.3), (0.42, 0.9), (0.65, 0.25), (0.75, 0.6), (1, 0)))
    add(result, low(cry, 700, 2), 0.02, 1.0)
    for _ in range(34):
        result += bubble(rng, seconds, 0.05 + rng.gamma(2.2, 0.14), rng.uniform(240, 900), rng.uniform(0.12, 0.5))
    return even(result, -18.0)


def main():
    base, wanted = sys.argv[1], sys.argv[2:]
    writer = Writer(os.path.join(base, "assets", "sounds"))
    files = {"siren": (siren,), "underwater": (underwater,), "gasp": (gasp,)}
    files.update({f"swim_{take}": (swim, take) for take in (1, 2, 3)})
    files.update({f"choke_{take}": (choke, take) for take in (1, 2)})
    for name, (create, *values) in files.items():
        if not wanted or any(part in name for part in wanted):
            writer.ogg(name, create(*values), 5)
            print(name, flush=True)


if __name__ == "__main__":
    main()
