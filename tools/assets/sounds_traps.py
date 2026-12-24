"""Calculates the sounds of the traps. Usage: python sounds_traps.py <output folder>"""
import sys

import numpy as np

from sounds import noise, save, time
from sounds_decor import hits, level, ring


def main():
    folder = sys.argv[1]
    t = time(0.45)
    # A switch gives way, then two warning beeps
    beep = sum(np.sin(2 * np.pi * 2300 * t) * ((t > a) & (t < a + 0.07)) for a in (0.12, 0.27))
    save(folder, "trap_click", 1.4 * level(noise(len(t), 5000, 61)) * np.exp(-t * 220) + hits(t, 3, 0.03, ring(1500, 3800, 60, 120), 62) + 0.7 * beep, 0.6)
    t = time(0.9)
    # The pitch of a spring that swings out
    pitch = 170 + 260 * np.exp(-t * 5) + 38 * np.sin(2 * np.pi * 13 * t) * np.exp(-t * 3)
    phase = 2 * np.pi * np.cumsum(pitch) / len(t) * 0.9
    save(folder, "trap_spring", np.tanh(1.6 * (np.sin(phase) + 0.45 * np.sin(2.01 * phase) + 0.25 * np.sin(3.03 * phase)) * np.exp(-t * 4.2)) + 0.6 * level(noise(len(t), 1800, 63)) * np.exp(-t * 60), 0.6)
    t = time(0.5)
    save(folder, "trap_snap", np.tanh(2 * level(noise(len(t), 3800, 64)) * np.exp(-t * 95)) + np.sin(2 * np.pi * 210 * t) * np.exp(-t * 40) + hits(t, 6, 0.12, ring(900, 3200, 24, 50), 65) * 0.6, 0.75)
    t = time(1.05)
    high = np.where((t % 0.35) < 0.175, 960, 720)
    save(folder, "trap_alarm", np.tanh(3 * np.sin(2 * np.pi * np.cumsum(high) / len(t) * 1.05)) * np.minimum(1, t * 80), 0.5)
    t = time(1.1)
    save(folder, "trap_gift", sum(np.where(t >= a, (np.sin(2 * np.pi * f * (t - a)) + 0.35 * np.sin(2 * np.pi * f * 2.76 * (t - a))) * np.exp(-np.maximum(t - a, 0) * 6), 0) for a, f in ((0, 784), (0.09, 988), (0.18, 1175), (0.27, 1568))), 0.5)


if __name__ == "__main__":
    main()
