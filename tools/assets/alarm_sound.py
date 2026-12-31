"""Alarm of the submarine as long as the charge ticks: a horn that sounds each time the red lamps flash, see WorldView.Alert.cs.

Usage: python alarm_sound.py ../../mods/base/assets/sounds"""
import os
import sys

import numpy as np
import soundfile

from weapon_sounds import RATE, band

PULSES_PER_SECOND, PULSES = 1.1, 4


def horn():
    """A row of pulses whose echo runs on from the end into the beginning, so nobody hears where it starts again."""
    rng = np.random.default_rng(941)
    total = round(PULSES / PULSES_PER_SECOND * RATE)
    result = np.zeros(total)
    for k in range(PULSES):
        t = np.arange(int(0.52 * RATE)) / RATE
        # The membrane needs a moment for its full pitch and sinks at the end.
        pitch = 392 * (1 - 0.16 * np.exp(-t / 0.035) - 0.05 * np.clip((t - 0.42) / 0.1, 0, 1))
        phase = np.cumsum(pitch) / RATE
        tone = sum(np.sin(2 * np.pi * n * phase * d + n) / n ** 0.75 for n in range(1, 15) for d in (1, 1.006))
        tone = np.tanh(tone * 0.7) * (1 + 0.25 * np.sin(2 * np.pi * 49 * t))
        tone *= np.minimum(1, t / 0.012) * np.clip((0.52 - t) / 0.05, 0, 1)
        start = round(k * total / PULSES)
        result[start:start + len(tone)] += tone
    result = band(np.tile(result, 3), 260, 3600)[total:2 * total]
    # Steel rooms: a dense echo of a good second
    t = np.arange(int(1.3 * RATE)) / RATE
    echo = band(rng.standard_normal(len(t)) * np.exp(-t / 0.28), 200, 2600)
    echo = np.concatenate([echo, np.zeros(max(0, total - len(echo)))])[:total]
    wet = np.fft.irfft(np.fft.rfft(result) * np.fft.rfft(echo), total)
    result = result / np.abs(result).max() + 0.55 * wet / np.abs(wet).max()
    return result / np.abs(result).max() * 0.6


if __name__ == "__main__":
    soundfile.write(os.path.join(sys.argv[1], "alarm.ogg"), horn(), RATE, format="OGG", subtype="VORBIS")
