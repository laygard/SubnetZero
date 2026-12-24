"""Calculates the voices of the chickens and their wings. Usage: python sounds_animals.py <mods/base> [part of a name ...]

A hen's voice is a buzzing source with many overtones in a small throat. Quiet sounds are short and fall in pitch,
the alarm is a row of short calls that ends in a long, rising one. No recordings are used, everything is original synthesis.
"""
import os
import sys

import numpy as np

from weapon_sounds import Writer, add, band, random, saturate, silence
from world_sounds import RATE, even, times


def call(rng, seconds, pitch, open_mouth=0.5, rough=0.3, attack=0.012):
    """One call. pitch: (share of the time, frequency), open_mouth: 0 for a hum, 1 for a scream."""
    t = times(int(seconds * RATE))
    share = t / seconds
    drift = 1 + 0.012 * np.interp(t, np.linspace(0, seconds, 9), rng.uniform(-1, 1, 9))
    frequency = np.interp(share, [p[0] for p in pitch], [p[1] for p in pitch]) * drift
    phase = 2 * np.pi * np.cumsum(frequency) / RATE
    # Two halves of the voice organ that do not quite agree give the croaking sound.
    wobble = 1 + rough * np.sin(2 * np.pi * np.cumsum(frequency * 0.0 + rng.uniform(52, 74)) / RATE + rng.uniform(0, 6))
    result = np.zeros(len(t))
    formants = ((950 + 500 * open_mouth, 420, 1.0), (2100 + 700 * open_mouth, 600, 0.35 + 0.5 * open_mouth), (3700, 900, 0.1 + 0.3 * open_mouth))
    for k in range(1, 15):
        tone = frequency * k
        loud = sum(a / (1 + ((tone - f) / w) ** 2) for f, w, a in formants) + 0.12 / k
        result += loud * np.sin(phase * k + rng.uniform(0, 6)) * (tone < RATE * 0.45)
    breath = band(rng.standard_normal(len(t)), 1200, 6500)
    result = result * wobble + breath * np.abs(result).max() * 0.05 * (1 + 2 * open_mouth)
    shape = np.minimum(1, t / attack) * np.minimum(1, (seconds - t) / min(0.05, seconds * 0.4)) * (1 - 0.35 * share)
    return result * shape


def cluck(take):
    """Quiet talk: one to four short, falling sounds, sometimes a drawn one that asks something."""
    rng, result = random("cluck", take), silence(1.6)
    start = 0.02
    if take in (3, 5):
        base = rng.uniform(330, 390)
        long = rng.uniform(0.5, 0.75)
        add(result, call(rng, long, ((0, base), (0.35, base * 1.12), (0.7, base * 1.02), (1, base * 1.3)), 0.12, 0.5, 0.05), start, 0.8)
        return even(result[:int((start + long + 0.1) * RATE)], -25.0)
    for _ in range(int(rng.integers(2, 5))):
        base, long = rng.uniform(420, 560), rng.uniform(0.055, 0.1)
        add(result, call(rng, long, ((0, base * 1.25), (0.3, base), (1, base * 0.66)), rng.uniform(0.15, 0.4), 0.25, 0.006), start, rng.uniform(0.6, 1))
        start += long + rng.uniform(0.09, 0.26)
    return even(result[:int((start + 0.05) * RATE)], -25.0)


def cackle(take):
    """Alarm: bok-bok-bok-bagaaawk."""
    rng, result = random("cackle", take), silence(3.0)
    start = 0.01
    if take % 2 == 0:
        # The fright itself: a shriek right at the beginning
        base = rng.uniform(780, 900)
        add(result, call(rng, 0.3, ((0, base * 0.7), (0.2, base * 1.3), (1, base * 0.8)), 1.0, 0.35, 0.004), start, 1.1)
        start += 0.36
    for _ in range(int(rng.integers(2, 5))):
        base, long = rng.uniform(500, 600), rng.uniform(0.06, 0.09)
        add(result, call(rng, long, ((0, base * 1.2), (1, base * 0.75)), 0.55, 0.3, 0.004), start, rng.uniform(0.6, 0.85))
        start += long + rng.uniform(0.06, 0.12)
    base, long = rng.uniform(560, 660), rng.uniform(0.42, 0.62)
    add(result, call(rng, long, ((0, base * 0.85), (0.18, base * 1.5), (0.55, base * 1.42), (1, base * 0.9)), 0.95, 0.42, 0.008), start, 1.0)
    start += long + 0.12
    return even(saturate(result[:int(start * RATE)] / np.abs(result).max(), 1.3), -16.0)


def flutter(take):
    """Wings that beat: puffs of air and dry feathers."""
    rng, seconds = random("flutter", take), rng_length(take)
    result, start, beat = silence(seconds + 0.2), 0.0, 0.062
    while start < seconds:
        long = rng.uniform(0.045, 0.06)
        t = times(int(long * RATE))
        puff = band(rng.standard_normal(len(t)), 130, 900) * np.sin(np.pi * t / long) ** 1.5
        dry = band(rng.standard_normal(len(t)), 2200, 8000) * np.sin(np.pi * t / long) ** 4 * rng.uniform(0.15, 0.32)
        fade = 1 - 0.6 * (start / seconds) ** 2
        add(result, puff + dry, start, fade * rng.uniform(0.75, 1))
        start += beat * rng.uniform(0.92, 1.12)
        beat *= 1.015
    return even(result, -21.0)


def rng_length(take):
    return (0.9, 1.15, 1.35)[take - 1]


def peep(take):
    """Chick: high, thin, rising and falling."""
    rng, result, start = random("peep", take), silence(1.4), 0.01
    for _ in range(int(rng.integers(2, 5))):
        base, long = rng.uniform(3000, 3600), rng.uniform(0.07, 0.12)
        t = times(int(long * RATE))
        frequency = base * (1 + 0.22 * np.sin(np.pi * np.minimum(1, t / long * 1.2)) - 0.18 * t / long)
        phase = 2 * np.pi * np.cumsum(frequency) / RATE
        tone = (np.sin(phase) + 0.16 * np.sin(2 * phase)) * np.sin(np.pi * t / long) ** 0.7
        add(result, tone, start, rng.uniform(0.7, 1))
        start += long + rng.uniform(0.1, 0.24)
    return even(result[:int((start + 0.03) * RATE)], -27.0)


def main():
    base, wanted = sys.argv[1], sys.argv[2:]
    writer = Writer(os.path.join(base, "assets", "sounds"))
    for create, takes in ((cluck, 5), (cackle, 4), (flutter, 3), (peep, 3)):
        for take in range(1, takes + 1):
            name = f"chicken_{create.__name__}_{take}"
            if not wanted or any(part in name for part in wanted):
                writer.ogg(name, create(take), 5)
                print(name, flush=True)


if __name__ == "__main__":
    main()
