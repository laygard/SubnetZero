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

    # A banana peel leaves the hand, and somebody slips on it
    t = time(0.22)
    save(fun, "shot_banana", noise(len(t), 900, 31) * np.sin(np.pi * t / 0.22) ** 2, 0.35)
    t = time(0.75)
    pitch = 480 + 1150 * (t / 0.75) ** 1.6 + 25 * np.sin(2 * np.pi * 9 * t)
    phase = 2 * np.pi * np.cumsum(pitch) / RATE
    thud = np.where(t > 0.62, tone(t - 0.62, 90, 30) * 1.6, 0)
    save(fun, "slip", (np.sin(phase) + 0.18 * np.sin(2 * phase)) * np.minimum(1, t * 40) * np.clip((0.66 - t) * 14, 0, 1) + thud, 0.55)

    # Leaf blower: a small two-stroke engine and a lot of air. The pieces run into each other.
    for number in range(3):
        t = time(0.2)
        engine = sum(np.sin(2 * np.pi * 105 * k * t + k * k) / k ** 0.7 for k in range(1, 9))
        air = noise(len(t), 2600, 40 + number)
        save(fun, f"shot_blower_{number + 1}", (engine * 0.35 + air / np.std(air)) * np.minimum(1, t * 25) * np.minimum(1, (0.2 - t) * 11), 0.34)

    # Whip: the cable swishes while it runs out, and its end cracks when it arrives (WhipCord.Crack). A wall answers quietly.
    for number, late in enumerate((0.25, 0.243)):
        t = time(0.55)
        swish = noise(len(t), 1800, 50 + number)
        snap = np.random.default_rng(60 + number).standard_normal(len(t))
        crack = sum(snap * np.where(t > late + after, np.exp(-(t - late - after) * fade), 0) * share for after, fade, share in ((0, 240, 1.6), (0.006, 110, 0.8), (0.07, 40, 0.07)))
        save(fun, f"shot_whip_{number + 1}", swish / np.std(swish) * np.exp(-((t - late + 0.035) / 0.05) ** 2) * 0.22 + crack + np.where(t > late, tone(t - late, 1900, 60), 0) * 0.6, 0.85)

    # Shrink ray: a falling tone that wobbles. Whoever is hit hears a longer one.
    for name, seconds, high, low, speed in (("shot_shrink", 0.38, 1900, 260, 34), ("shrink", 0.9, 1100, 2600, 11)):
        t = time(seconds)
        pitch = high * (low / high) ** (t / seconds) * (1 + 0.09 * np.sin(2 * np.pi * speed * t))
        phase = 2 * np.pi * np.cumsum(pitch) / RATE
        save(fun, name, (np.sin(phase) + 0.3 * np.sin(1.5 * phase) + 0.2 * np.sin(3 * phase)) * np.minimum(1, t * 120) * np.minimum(1, (seconds - t) * 9), 0.5)

    # A tiny voice that complains: two formants over a high, lively tone
    for number, notes in enumerate(((1.0, 1.25, 0.9), (1.2, 0.95), (0.9, 1.1, 1.3, 1.0), (1.3, 1.15, 0.85))):
        t = time(0.13 * len(notes))
        part = np.minimum((t / 0.13).astype(int), len(notes) - 1)
        inside = t / 0.13 - part
        pitch = 760 * np.array(notes)[part] * (1 + 0.16 * np.sin(np.pi * inside)) * (1 + 0.02 * np.sin(2 * np.pi * 27 * t))
        phase = 2 * np.pi * np.cumsum(pitch) / RATE
        voice = sum(np.sin(k * phase) * (np.exp(-((k * pitch - 1500) / 650) ** 2) + 0.7 * np.exp(-((k * pitch - 3300) / 900) ** 2) + 0.1) for k in range(1, 8))
        save(fun, f"squeak_{number + 1}", voice * np.sin(np.pi * np.clip(inside, 0, 1)) ** 0.5, 0.45)
