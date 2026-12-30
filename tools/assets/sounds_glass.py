"""Cuts recordings of breaking glass to length: cracks, falling panes, car windows, steps on shards and hits on small things.

Usage: python sounds_glass.py <mods/base> <folder with the recordings>
Needs numpy, scipy and ffmpeg (libvorbis). The recordings are CC0 and come from Freesound, see ASSETS.md; a file is found by the
Freesound number in its name. Nothing here is synthetic: a sound is one recording, or the burst of a pane and then another one that lands.
"""
import glob
import os
import subprocess
import sys

import numpy as np

from weapon_sounds import RATE, Writer, add, finish, high, loudness, silence

# Every part is (number of the recording, its first second, seconds or None for all, when it starts, gain, speed).
SOUNDS = {
    # The pane stays in its frame: only the hit, and a splinter or two.
    "glass_crack_1": (-17, 0.55, [(221528, 0.29, 0.5, 0, 1, 1)]),
    "glass_crack_2": (-17, 0.5, [(203372, 0, 0.42, 0, 1, 1.12)]),
    "glass_crack_3": (-17, 0.5, [(203380, 0, 0.45, 0, 1, 1)]),
    "glass_crack_4": (-17, 0.5, [(203373, 0, 0.38, 0, 1, 1.12)]),
    # The pane bursts and half a second later it is on the ground.
    "glass_break_1": (-14, 2.3, [(203375, 0, None, 0, 1, 1), (203374, 0, None, 0.46, 0.6, 1), (203379, 0, None, 0.95, 0.25, 1)]),
    "glass_break_2": (-14, 3.0, [(336425, 0, 3.0, 0, 1, 1)]),
    "glass_break_3": (-14, 2.2, [(203371, 0, None, 0, 1, 1), (203377, 0, None, 0.44, 0.75, 1), (203378, 0, None, 1.0, 0.25, 1)]),
    "glass_break_4": (-14, 2.6, [(203374, 0, None, 0, 1, 1), (203368, 0, None, 0.42, 0.7, 0.94), (203376, 2.4, 1.3, 0.75, 0.7, 1)]),
    # Toughened glass falls into crumbs: a bucket full of them.
    "glass_car_1": (-15, 1.7, [(203371, 0, None, 0, 1, 1.08), (203370, 0, None, 0.1, 0.7, 1.1)]),
    "glass_car_2": (-15, 1.9, [(203375, 0, 0.5, 0, 0.8, 1.12), (203369, 0.36, None, 0.02, 0.9, 1.08)]),
    # Broken glass that is pushed around below a boot.
    "glass_step_1": (-22, 0.36, [(203376, 0.30, 0.36, 0, 1, 1)]),
    "glass_step_2": (-22, 0.36, [(203376, 0.62, 0.36, 0, 1, 1)]),
    "glass_step_3": (-22, 0.36, [(203376, 1.42, 0.36, 0, 1, 1)]),
    "glass_step_4": (-22, 0.36, [(203376, 2.40, 0.36, 0, 1, 1)]),
    # A bullet hits something of glass that stays: single splinters, often several shots in a row, so quieter than a crack.
    "impact_glass_1": (-19, 0.6, [(203380, 0, 0.5, 0, 1, 1.1), (203381, 0, 0.45, 0.05, 0.5, 1)]),
    "impact_glass_2": (-19, 0.6, [(203380, 0, 0.5, 0, 1, 0.9), (203378, 0, 0.5, 0.04, 0.7, 1.1)]),
    "impact_glass_3": (-19, 0.6, [(203381, 0, 0.5, 0, 1, 1.05), (203373, 0, 0.3, 0, 0.5, 1.2)]),
    # Bottles, lamps and other small glass. Mods know it as a WAV file.
    "break_glass": (-15, 1.1, [(203372, 0, None, 0, 1, 1.08), (203373, 0, None, 0.09, 0.6, 1.12), (203378, 0, None, 0.4, 0.3, 1.1)]),
}
WAVES = ("break_glass",)


def read(folder, number):
    """A recording as one channel with a peak of 1, without the silence in front."""
    paths = [path for path in glob.glob(os.path.join(folder, "*")) if str(number) in os.path.basename(path)]
    if len(paths) != 1:
        raise SystemExit(f"{len(paths)} files for recording {number} in {folder}")
    data = np.frombuffer(subprocess.run(["ffmpeg", "-v", "error", "-i", paths[0], "-f", "f32le", "-ac", "1", "-ar", str(RATE), "-"], capture_output=True, check=True).stdout, "<f4").astype(float)
    return high(data / np.abs(data).max(), 60)


def cut(data, first, seconds, speed):
    data = data[int(first * RATE):]
    if seconds:
        data = data[:int(seconds * RATE)].copy()
        count = min(int(0.12 * RATE), len(data) // 2)
        data[-count:] *= 0.5 + 0.5 * np.cos(np.linspace(0, np.pi, count))
    return data if speed == 1 else np.interp(np.arange(0, len(data) - 1, speed), np.arange(len(data)), data)


def limit(data, ceiling=0.92):
    """Takes single peaks down for a few milliseconds, so that the rest can be loud."""
    count = int(0.004 * RATE)
    peak = np.lib.stride_tricks.sliding_window_view(np.pad(np.abs(data), count), 2 * count + 1).max(axis=1)
    gain = np.convolve(np.pad(np.minimum(1, ceiling / np.maximum(peak, 1e-9)), count, mode="edge"), np.hanning(2 * count + 1) / np.hanning(2 * count + 1).sum(), "valid")
    return np.clip(data * gain, -ceiling, ceiling)


def main():
    base, folder = sys.argv[1:3]
    writer = Writer(os.path.join(base, "assets", "sounds"))
    for name, (loud, length, parts) in SOUNDS.items():
        result = silence(length)
        for number, first, seconds, at, gain, speed in parts:
            add(result, cut(read(folder, number), first, seconds, speed), at, gain)
        result = finish(result, 0.9, 0.08 if length < 0.6 else 0.3)
        result = limit(result * 10 ** ((loud - loudness(result)) / 20))
        if name in WAVES:
            writer.wav(name, result)
        else:
            writer.ogg(name, result, 5)
        print(f"{name} {length:.2f} s, {loudness(result):.1f} dB, peak {np.abs(result).max():.2f}", flush=True)


if __name__ == "__main__":
    main()
