"""Calculates the sounds of the mod "fun" and has the tools for other calculated sounds. Usage: python sounds.py <folder of the sounds of the mod>"""
import os
import sys
import wave

import numpy as np

RATE = 32000


def save(folder, name, data, volume=0.8):
    data = data / max(np.abs(data).max(), 1e-6) * volume
    fade = min(200, len(data) // 4)
    data[-fade:] *= np.linspace(1, 0, fade)
    with wave.open(os.path.join(folder, f"{name}.wav"), "wb") as file:
        file.setnchannels(1)
        file.setsampwidth(2)
        file.setframerate(RATE)
        file.writeframes((data * 32767).astype("<i2").tobytes())


def time(seconds):
    return np.arange(int(seconds * RATE)) / RATE


def noise(count, low_pass, seed):
    white = np.random.default_rng(seed).standard_normal(count)
    spectrum = np.fft.rfft(white)
    frequency = np.fft.rfftfreq(count, 1 / RATE)
    return np.fft.irfft(spectrum / (1 + (frequency / low_pass) ** 2), count)


def tone(t, frequency, decay):
    return np.sin(2 * np.pi * frequency * t) * np.exp(-t * decay)


if __name__ == "__main__":
    fun = sys.argv[1]
    os.makedirs(fun, exist_ok=True)
    t = time(0.42)
    pitch = 620 + 520 * np.sin(np.pi * np.minimum(t / 0.42, 1)) ** 0.7
    phase = 2 * np.pi * np.cumsum(pitch) / RATE
    save(fun, "shot_squeak", (np.sin(phase) + 0.5 * np.sin(2 * phase) + 0.35 * np.sin(3 * phase)) * np.minimum(1, t * 50) * np.minimum(1, (0.42 - t) * 12), 0.5)
    t = time(0.7)
    toot = sum(np.sin(2 * np.pi * f * t * k) / k for f in (523, 659) for k in range(1, 5)) * np.where(t > 0.12, np.minimum(1, (0.7 - t) * 5), 0) * 0.18
    save(fun, "shot_confetti", noise(len(t), 1500, 28) / np.std(noise(len(t), 1500, 28)) * np.exp(-t * 22) + toot, 0.65)
    t = time(0.16)
    save(fun, "shot_paint", noise(len(t), 1100, 29) / np.std(noise(len(t), 1100, 29)) * np.exp(-t * 48) + 2 * np.sin(2 * np.pi * (240 * t - 500 * t * t)) * np.exp(-t * 30), 0.5)
    t = time(0.5)
    thud = noise(len(t), 500, 30) / np.std(noise(len(t), 500, 30)) * np.exp(-t * 14)
    save(fun, "shot_potato", thud + 2.5 * np.sin(2 * np.pi * (55 * t + 5 * (1 - np.exp(-t * 14)))) * np.exp(-t * 10), 0.8)
