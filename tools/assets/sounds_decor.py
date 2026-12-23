"""Calculates how decoration breaks, one sound for each material. Usage: python sounds_decor.py <output folder>"""
import os
import sys

import numpy as np

from sounds import noise, save, time


def hits(t, count, seconds, make, seed, decay=1.6):
    """Many small sounds: the parts fall to the ground, fewer and quieter ones at the end."""
    rng = np.random.default_rng(seed)
    result = np.zeros(len(t))
    for i in range(count):
        start = seconds * rng.random() ** 1.5
        part = t >= start
        result[part] += make(t[part] - start, rng) * np.exp(-start * decay) * (0.35 + 0.65 * rng.random())
    return result


def ring(low, high, short, long):
    def make(t, rng):
        frequency = np.exp(rng.uniform(np.log(low), np.log(high)))
        decay = rng.uniform(short, long)
        return (np.sin(2 * np.pi * frequency * t) + 0.5 * np.sin(2 * np.pi * frequency * 2.76 * t) * np.exp(-t * decay)) * np.exp(-t * decay)
    return make


def level(data):
    return data / max(np.std(data[:3000]), 1e-6)


def main():
    folder = sys.argv[1]
    os.makedirs(folder, exist_ok=True)
    t = time(0.75)
    crack = level(noise(len(t), 1600, 41)) * np.exp(-t * 30) + 0.6 * level(noise(len(t), 5000, 42)) * np.exp(-t * 85)
    save(folder, "break_wood", np.tanh(crack + 1.3 * np.sin(2 * np.pi * 135 * t) * np.exp(-t * 26)) + hits(t, 13, 0.5, ring(260, 950, 45, 110), 43) * 0.55, 0.7)
    t = time(1.0)
    save(folder, "break_metal", 0.8 * np.tanh(level(noise(len(t), 2600, 44)) * np.exp(-t * 40)) + sum(np.sin(2 * np.pi * f * t) * np.exp(-t * d) * a for f, d, a in ((310, 9, 0.7), (523, 7, 0.55), (877, 10, 0.5), (1490, 12, 0.35), (2330, 18, 0.25))) + hits(t, 7, 0.7, ring(700, 2600, 16, 34), 45) * 0.4, 0.6)
    t = time(1.0)
    save(folder, "break_glass", 0.7 * level(noise(len(t), 12000, 46)) * np.exp(-t * 34) + hits(t, 46, 0.75, ring(2300, 9500, 28, 80), 47) * 0.55, 0.6)
    t = time(0.55)
    save(folder, "break_plastic", np.tanh(1.2 * level(noise(len(t), 2600, 48)) * np.exp(-t * 48)) + hits(t, 11, 0.4, ring(420, 1700, 75, 150), 49) * 0.7, 0.6)
    t = time(0.8)
    save(folder, "break_ceramic", 0.7 * level(noise(len(t), 6000, 50)) * np.exp(-t * 60) + hits(t, 22, 0.6, ring(1100, 4300, 45, 110), 51) * 0.65, 0.6)
    t = time(0.5)
    rustle = np.interp(t, np.linspace(0, 0.5, 26), np.random.default_rng(52).random(26))
    save(folder, "break_cardboard", 1.5 * level(noise(len(t), 420, 53)) * np.exp(-t * 26) + 0.45 * level(noise(len(t), 3200, 54)) * rustle * np.exp(-t * 8), 0.6)
    t = time(0.7)
    rustle = np.interp(t, np.linspace(0, 0.7, 60), np.random.default_rng(55).random(60) ** 2)
    save(folder, "break_plant", level(noise(len(t), 7000, 56)) * rustle * np.exp(-t * 6) * np.minimum(1, t * 60) + hits(t, 6, 0.3, ring(700, 1900, 60, 120), 57) * 0.8, 0.5)


if __name__ == "__main__":
    main()
