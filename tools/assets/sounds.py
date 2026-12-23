"""Calculates signals and gestures of the base game and the sounds of the mod "fun". Weapons: see weapon_sounds.py. Usage: python sounds.py <output folder> [folder of the mod]"""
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
    folder = sys.argv[1]
    os.makedirs(folder, exist_ok=True)
    t = time(0.11)
    save(folder, "beep", tone(t, 1250, 12) * np.minimum(1, t * 900), 0.55)
    t = time(0.5)
    clicks = sum(np.where((t > start) & (t < start + 0.05), noise(len(t), 3500, i) * np.exp(-np.maximum(t - start, 0) * 90), 0) for i, start in enumerate((0.0, 0.14, 0.23, 0.38)))
    save(folder, "work", clicks, 0.4)
    t = time(0.16)
    save(folder, "buy", tone(t, 700, 30) + 0.8 * np.where(t > 0.06, tone(np.maximum(t - 0.06, 0), 1050, 30), 0), 0.35)
    t = time(0.18)
    save(folder, "radio", noise(len(t), 2500, 5) * np.exp(-t * 26) + 0.4 * tone(t, 900, 40), 0.3)
    t = time(0.9)
    whistle = np.sin(2 * np.pi * np.cumsum(1500 + 500 * np.sin(2 * np.pi * 1.3 * t) + 25 * np.sin(2 * np.pi * 24 * t)) / RATE)
    save(folder, "taunt_whistle", (whistle + 0.12 * noise(len(t), 7000, 8)) * np.minimum(1, t * 30) * np.minimum(1, (0.9 - t) * 8), 0.45)
    t = time(0.55)
    honk = sum(np.sin(2 * np.pi * f * k * t) / k for f in (311, 370) for k in range(1, 7)) * np.where((t > 0.22) & (t < 0.28), 0.0, 1.0)
    save(folder, "taunt_honk", honk * np.minimum(1, t * 60) * np.minimum(1, (0.55 - t) * 25), 0.4)
    t = time(0.7)
    save(folder, "taunt_knock", sum(np.where(t > s, (noise(len(t), 900, 11 + i) * 0.5 + 2.2 * np.std(noise(len(t), 900, 11)) * np.sin(2 * np.pi * 190 * (t - s))) * np.exp(-np.maximum(t - s, 0) * 38), 0) for i, s in enumerate((0.0, 0.16, 0.4))), 0.6)
    for name, notes in (("level_up", (660, 880)), ("level_down", (440, 311))):
        t = time(0.4)
        save(folder, name, sum(np.where(t > i * 0.09, tone(np.maximum(t - i * 0.09, 0), f, 11) + 0.3 * tone(np.maximum(t - i * 0.09, 0), 2 * f, 16), 0) for i, f in enumerate(notes)), 0.4)
    for name, notes in (("round_attack", (330, 392, 494)), ("round_defend", (294, 370, 440))):
        t = time(1.3)
        chord = sum(np.where(t > i * 0.13, tone(np.maximum(t - i * 0.13, 0), f, 3.2) + 0.3 * tone(np.maximum(t - i * 0.13, 0), 2 * f, 5), 0) for i, f in enumerate(notes))
        save(folder, name, chord, 0.4)
    if len(sys.argv) > 2:
        fun = sys.argv[2]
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
