"""Finds sounds that are too quiet or too much alike. Usage: python sound_compare.py <mods/base> [--all]

Loudness: the loudest 100 ms with the K weighting of ITU-R BS.1770, so it follows the ear and not the peak.
Difference: mean distance in dB between two sounds in 20 bands of the ear and 9 stretches of time. Both sounds have the same
loudness for that, because a quieter copy is still a copy. Below 3 dB two shots are hard to tell apart.
"""
import json
import os
import sys

import numpy as np
from scipy import signal

from sound_check import RATE, centroid, decibel, read
from weapon_sounds import loudness

EDGES = np.array([0, 0.006, 0.015, 0.03, 0.055, 0.09, 0.14, 0.22, 0.36, 0.6])
BANDS = 20


def print_of(data):
    """Level in bands of the ear over the time since the start."""
    start = np.nonzero(np.abs(data) > 0.05 * np.abs(data).max())[0][0]
    data = np.pad(data[start:], (0, RATE))
    data = data / 10 ** (loudness(data) / 20)
    middles = 60 * (14000 / 60) ** (np.arange(BANDS + 1) / BANDS)
    result = np.zeros((BANDS, len(EDGES) - 1))
    for i in range(BANDS):
        part = signal.sosfilt(signal.butter(2, [middles[i], middles[i + 1]], "band", fs=RATE, output="sos"), data) ** 2
        for k in range(len(EDGES) - 1):
            result[i, k] = 10 * np.log10(part[int(EDGES[k] * RATE):int(EDGES[k + 1] * RATE)].mean() + 1e-6)
    return result


def difference(a, b):
    return float(np.abs(a - b).mean())


def main():
    base = sys.argv[1]
    rows, prints = [], {}
    for file in sorted(os.listdir(os.path.join(base, "weapons"))):
        with open(os.path.join(base, "weapons", file), encoding="utf-8") as text:
            weapon = json.load(text)
        takes = [read(os.path.join(base, path)) for path in weapon["sounds"]["shot"]]
        name = file[:-5]
        prints[name] = np.mean([print_of(take) for take in takes], axis=0)
        own = np.mean([difference(print_of(take), prints[name]) for take in takes])
        rows.append((name, np.mean([loudness(take) for take in takes]), np.max([np.abs(take).max() for take in takes]), len(takes[0]) / RATE, centroid(takes[0]), own))
    pairs = sorted((difference(prints[a], prints[b]), a, b) for i, a in enumerate(prints) for b in list(prints)[:i])
    print(f"{'':18}{'LUFS':>6}{'peak':>7}{'sec':>6}{'Hz':>7}{'takes':>7}  nearest")
    for name, loud, peak, seconds, middle, own in rows:
        near = min((value, a if b == name else b) for value, a, b in pairs if name in (a, b))
        print(f"{name:18}{loud:6.1f}{decibel(peak):7.1f}{seconds:6.2f}{middle:7.0f}{own:7.1f}  {near[1]} {near[0]:.1f}{'  ALIKE' if near[0] < 3 else ''}{'  QUIET' if loud < -34 else ''}")
    print("most alike:", ", ".join(f"{a}/{b} {value:.1f}" for value, a, b in pairs[:12]))
    print(f"pairs below 3 dB: {sum(value < 3 for value, *_ in pairs)} of {len(pairs)}, median {np.median([value for value, *_ in pairs]):.1f} dB")


if __name__ == "__main__":
    main()
