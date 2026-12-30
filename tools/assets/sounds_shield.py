"""Calculates the sounds of a blow with the shield. Usage: python sounds_shield.py <output folder>"""
import sys

import numpy as np

from sounds import noise, save, time


def level(data):
    return data / max(np.std(data[:3000]), 1e-6)


def main():
    folder = sys.argv[1]
    for number, (low, seed) in enumerate(((96, 71), (88, 72), (104, 73)), 1):
        t = time(0.55)
        # First the air in front of the plate, then a dull thud with a little of the metal frame.
        air = level(noise(len(t), 700, seed)) * np.exp(-((t - 0.07) / 0.045) ** 2) * 0.35
        later = np.maximum(t - 0.11, 0)
        hit = t >= 0.11
        thud = np.sin(2 * np.pi * (low + 60 * np.exp(-later * 60)) * later) * np.exp(-later * 22)
        slap = level(noise(len(t), 2600, seed + 10)) * np.exp(-later * 90)
        plate = sum(np.sin(2 * np.pi * f * k * later + k) * np.exp(-later * d) * a for f, k, d, a in ((low * 4, 1.0, 26, 0.3), (low * 4, 1.73, 32, 0.22), (low * 4, 2.61, 44, 0.16), (low * 4, 5.2, 60, 0.08)))
        save(folder, f"shield_shot_{number}", air + hit * np.tanh(1.5 * (thud + 0.8 * slap + plate)), 0.75)


if __name__ == "__main__":
    main()
