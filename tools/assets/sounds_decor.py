"""Calculates how decoration of glass breaks. Other materials: recorded_sounds.py. Usage: python sounds_decor.py <output folder>"""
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
    t = time(1.0)
    save(folder, "break_glass", 0.7 * level(noise(len(t), 12000, 46)) * np.exp(-t * 34) + hits(t, 46, 0.75, ring(2300, 9500, 28, 80), 47) * 0.55, 0.6)


if __name__ == "__main__":
    main()
