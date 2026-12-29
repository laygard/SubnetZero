"""Calculates the sounds of the shield: python shield_sounds.py <mods/base>. Original synthesis, see weapon_sounds.py."""
import os
import sys

import numpy as np

from weapon_sounds import RATE, Writer, add, band, finish, random, saturate, silence, strike, unit


def _panel(rng, lowest, seconds):
    """The dull ring of a large plate that a hand holds."""
    t = np.arange(int(seconds * RATE)) / RATE
    result = np.zeros(len(t))
    for i in range(7):
        frequency = lowest * (1 + i * 0.71 + rng.uniform(-0.08, 0.08))
        result += np.sin(2 * np.pi * frequency * t + rng.uniform(0, 6)) * np.exp(-t * (16 + i * 9)) / (1 + i * 0.5)
    return result * np.minimum(1, t / 0.0004)


def bash(take):
    rng = random("shield-bash", take)
    result = silence(0.4)
    t = np.arange(len(result)) / RATE
    result += 0.5 * unit(band(rng.standard_normal(len(t)), 250, 1800)) * np.exp(-((t - 0.05) / 0.035) ** 2)
    add(result, _panel(rng, 135, 0.3), 0.085, 1.0)
    add(result, strike("shield-frame", 620, 0.09, rng, 1.6, 0.6), 0.085, 0.35)
    return finish(saturate(result / np.abs(result).max(), 1.5), 0.55, 0.08)


def block(take):
    """A bullet flattens on the plate: a hard crack, the plate and a whistle of what flies on."""
    rng = random("shield-block", take)
    result = silence(0.45)
    t = np.arange(len(result)) / RATE
    result += 1.1 * unit(band(rng.standard_normal(len(t)), 1800, 9000)) * np.exp(-t / 0.0028)
    add(result, _panel(rng, rng.uniform(210, 260), 0.4), 0, 0.8)
    add(result, strike(f"shield-plate-{take}", 1450, 0.12, rng, 0.8, 0.3), 0, 0.5)
    pitch = rng.uniform(2600, 3600)
    sweep = np.sin(2 * np.pi * np.cumsum(pitch * (1 - 0.45 * t / t[-1])) / RATE)
    result += 0.10 * sweep * np.exp(-t / 0.09) * np.minimum(1, t / 0.012)
    return finish(saturate(result / np.abs(result).max(), 1.7), 0.7, 0.1)


def broken():
    rng = random("shield-break")
    result = silence(1.1)
    add(result, _panel(rng, 110, 0.6), 0, 1.2)
    t = np.arange(int(0.2 * RATE)) / RATE
    add(result, unit(band(rng.standard_normal(len(t)), 700, 8000)) * np.exp(-t / 0.02), 0, 1.0)
    for i in range(16):
        add(result, strike(f"shard-{i % 5}", rng.uniform(1100, 3600), 0.1, rng, 0.8, 0.1), 0.03 + rng.gamma(2, 0.11), rng.uniform(0.08, 0.35))
    return finish(saturate(result / np.abs(result).max(), 1.6), 0.8, 0.25)


def main():
    writer = Writer(os.path.join(sys.argv[1], "assets", "sounds"))
    for number in (1, 2, 3):
        writer.ogg(f"weapons/shield_shot_{number}", bash(number), 6)
        writer.ogg(f"weapons/shield_block_{number}", block(number), 6)
    writer.ogg("weapons/shield_break", broken(), 6)


if __name__ == "__main__":
    main()
