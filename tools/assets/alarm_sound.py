"""Alarm of the submarine as long as the charge ticks, cut from an old recording so that it goes round without a seam.

The recording comes from the tape "45 Submarine Effects" of the USC sound effect archive (CC0 1.0),
https://archive.org/details/GOLD_TAPE_45_Submarine_Effects, saved as .wav in the folder that is named first.

Usage: python alarm_sound.py folder_with_recordings ../../mods/base/assets/sounds"""
import os
import sys

import numpy as np
import soundfile

from weapon_sounds import RATE, band

# name: recording, start and end in seconds, seconds that fade from the end into the beginning, lowest and highest frequency
CUTS = {
    "alarm": ("uboot-klang-alarm-kurze-stoesse.wav", 3.12, 11.0, 0.12, 180, 6500),
}


def loop(data, start, end, fade, low, high):
    """Cuts a piece and lets its end run into its own beginning. Both ends move to where the sound is most alike."""
    a, n = int(start * RATE), int(fade * RATE)
    data = band(data, low, high)
    envelope = np.convolve(np.abs(data), np.ones(480) / 480, "same")
    first = envelope[a - n:a + RATE // 2:48]
    spots = range(int((end - 0.8) * RATE), int((end + 0.6) * RATE), 480)
    best = min((b for b in spots if b + RATE // 2 < len(data)), key=lambda b: float(((envelope[b - n:b + RATE // 2:48] - first) ** 2).sum()), default=int(end * RATE))
    piece = data[a:best].copy()
    ramp = np.sin(np.linspace(0, np.pi / 2, n))
    piece[-n:] = piece[-n:] * ramp[::-1] + data[a - n:a] * ramp
    rms = np.sqrt((piece ** 2).mean())
    piece = np.tanh(piece * 0.16 / rms)
    return piece * 0.75 / np.abs(piece).max()


if __name__ == "__main__":
    for name, (source, *cut) in CUTS.items():
        sound, rate = soundfile.read(os.path.join(sys.argv[1], source))
        assert rate == RATE, f"{source} has {rate} Hz instead of {RATE}"
        result = loop(sound, *cut)
        soundfile.write(os.path.join(sys.argv[2], f"{name}.ogg"), result, RATE, format="OGG", subtype="VORBIS")
        print(name, round(len(result) / RATE, 2), "s")
