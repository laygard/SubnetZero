"""Calculates what the world answers: steps and bullets on different grounds, falling bodies and not so serious screams.

Usage: python world_sounds.py <mods/base> [part of a name ...]
Needs numpy, scipy and ffmpeg (libvorbis). No recordings are used and none is imitated, everything is original synthesis.
Concrete keeps the files step_1 to step_6 and impact_1 to impact_4 of weapon_sounds.py, mods may replace them.
"""
import os
import sys

import numpy as np
from scipy import signal

from weapon_sounds import RATE, Writer, add, band, finish, high, loudness, low, random, saturate, silence, slip, strike, surroundings, unit

STEP_TAKES, IMPACT_TAKES, SCREAMS = 4, 3, 6

# Steps are quiet things. The game decides how far they carry, so all grounds get the same loudness.
STEP_LOUDNESS, IMPACT_LOUDNESS = -21.0, -18.0


def even(data, loud, fade=0.05):
    result = finish(data, 0.9, fade)
    return result * min(10 ** ((loud - loudness(result)) / 20), 0.92 / np.abs(result).max())


def times(count):
    return np.arange(count) / RATE


def grains(rng, seconds, count, spread, bottom, top, length, start=0.0):
    """Many small parts, one after the other: sand, crumbs, leaves, drops."""
    result = silence(seconds)
    for _ in range(count):
        size = max(24, int(rng.uniform(0.4, 1.6) * length * RATE))
        grain = band(rng.standard_normal(size), bottom, top) * np.exp(-np.arange(size) / (size / 5))
        add(result, grain, start + rng.gamma(1.7, spread / 1.7), rng.uniform(0.2, 1))
    return result


def modes(rng, seconds, notes, start=0.0):
    """Something solid rings. notes: frequency, decay in seconds, strength."""
    result = silence(seconds)
    t = times(len(result) - int(start * RATE))
    add(result, sum(a * np.sin(2 * np.pi * f * rng.uniform(0.97, 1.03) * t + rng.uniform(0, 6)) * np.exp(-t / d) for f, d, a in notes) * np.minimum(1, t / 0.0006), start)
    return result


def bubble(rng, seconds, start, frequency, strength):
    """An air bubble in water: a short tone that rises."""
    result = silence(seconds)
    length = rng.uniform(0.02, 0.06)
    t = times(int(length * 4 * RATE))
    phase = 2 * np.pi * np.cumsum(frequency * (1 + 1.6 * t / length / 4)) / RATE
    add(result, strength * np.sin(phase) * np.exp(-t / length) * np.minimum(1, t / 0.002), start)
    return result


# ---------------------------------------------------------------- steps

def step(ground, take):
    """Heel, then the ball of the foot. The ground decides what they set in motion."""
    rng = random("step", ground, take)
    seconds = 0.34
    result = silence(seconds)
    roll = rng.uniform(0.055, 0.08)
    for at, gain in ((0.0, 1.0), (roll, rng.uniform(0.45, 0.65))):
        if ground == "wood":
            # A board over a hollow space.
            result += gain * modes(rng, seconds, ((124, 0.040, 0.6), (233, 0.034, 1.0), (398, 0.022, 0.9), (740, 0.012, 0.6)), at)
            add(result, strike("board", 900, 0.05, rng, 2.4, 0.4), at, gain * 0.30)
        elif ground == "metal":
            result += gain * modes(rng, seconds, ((247, 0.070, 0.8), (531, 0.085, 0.7), (894, 0.060, 0.5), (1630, 0.045, 0.35), (2710, 0.025, 0.2)), at)
            add(result, strike("grating", 1500, 0.09, rng, 0.9, 0.2), at, gain * 0.35)
        elif ground == "tiles":
            # Hard and wet: a sharp click and the answer of a tiled room.
            add(result, strike("tile", 2300, 0.04, rng, 1.5, 0.35), at, gain * 0.9)
            result += gain * modes(rng, seconds, ((165, 0.013, 0.6), (1180, 0.012, 0.35)), at)
        elif ground == "plastic":
            # A hollow, dull clack without any ringing.
            add(result, strike("plastic", 1100, 0.03, rng, 1.0, 0.1), at, gain * 0.5)
            result += gain * modes(rng, seconds, ((138, 0.020, 0.8), (410, 0.016, 0.55), (980, 0.009, 0.3)), at)
        elif ground == "sand":
            result += gain * modes(rng, seconds, ((74, 0.022, 0.55),), at)
            result += gain * 0.75 * grains(rng, seconds, 90, 0.045, 900, 5200, 0.006, at)
        elif ground == "grass":
            result += gain * modes(rng, seconds, ((82, 0.018, 0.7),), at)
            result += gain * 0.42 * grains(rng, seconds, 34, 0.055, 2600, 9000, 0.014, at)
        elif ground == "water":
            t = times(len(result))
            since = np.maximum(t - at, 0)
            result += gain * 0.5 * unit(band(rng.standard_normal(len(t)), 350, 2600)) * (t >= at) * np.minimum(1, since / 0.012) * np.exp(-since / 0.055)
            for _ in range(5):
                result += bubble(rng, seconds, at + rng.uniform(0.02, 0.14), rng.uniform(420, 1300), gain * rng.uniform(0.2, 0.6))
    if ground in ("wood", "metal", "tiles"):
        add(result, slip(rng, 0.08, 1500, 6500, 300), roll * 0.5, 0.10)
    if ground == "tiles":
        result = result + 0.5 * signal.fftconvolve(result, surroundings(0.3, 0.5, rng))[:len(result)]
    return even(result, STEP_LOUDNESS)


# ---------------------------------------------------------------- bullets

def impact(ground, take):
    rng = random("impact", ground, take)
    seconds = {"metal": 0.65, "glass": 0.7, "water": 0.6}.get(ground, 0.42)
    result = silence(seconds)
    t = times(len(result))
    if ground == "metal":
        # A plate rings, and sometimes the bullet flies on, whining.
        pitch = rng.uniform(0.8, 1.3)
        result += modes(rng, seconds, [(f * pitch, d, a) for f, d, a in ((610, 0.09, 0.6), (1370, 0.12, 0.8), (2240, 0.10, 0.7), (3480, 0.07, 0.5), (5120, 0.04, 0.35))])
        result += 1.2 * high(rng.standard_normal(len(t)), 2500) * np.exp(-t / 0.002)
        if take == 1:
            glide = 1900 * np.exp(-t * 1.6) + 40 * np.sin(2 * np.pi * 31 * t)
            result += 0.30 * np.sin(2 * np.pi * np.cumsum(glide) / RATE) * np.minimum(1, t / 0.03) * np.exp(-t / 0.18)
    elif ground == "sheet":
        # The door of a car: a short crack, then the large thin metal answers deep and hollow, damped by what is behind it.
        pitch = rng.uniform(0.85, 1.2)
        result += modes(rng, seconds, [(f * pitch, d, a) for f, d, a in ((128, 0.055, 0.9), (214, 0.045, 0.8), (347, 0.035, 0.7), (590, 0.022, 0.5), (1120, 0.014, 0.4), (2310, 0.008, 0.3))])
        result += 1.1 * unit(band(rng.standard_normal(len(t)), 1200, 7000)) * np.exp(-t / 0.003)
        # Loose parts rattle inside.
        result += 0.16 * grains(rng, seconds, 9, 0.06, 1500, 5000, 0.004, 0.02)
    elif ground == "wood":
        result += modes(rng, seconds, ((190, 0.028, 1.0), (410, 0.018, 0.8), (870, 0.009, 0.5)))
        result += 0.9 * unit(band(rng.standard_normal(len(t)), 600, 4200)) * np.exp(-t / 0.004)
        # Fibres tear.
        result += 0.5 * grains(rng, seconds, 16, 0.03, 1200, 6000, 0.004, 0.004)
    elif ground == "sand":
        result += 0.9 * unit(band(rng.standard_normal(len(t)), 120, 900)) * np.exp(-t / 0.016)
        result += 0.55 * grains(rng, seconds, 130, 0.09, 1500, 7500, 0.005, 0.01)
    elif ground == "grass":
        result += 0.9 * unit(band(rng.standard_normal(len(t)), 90, 520)) * np.exp(-t / 0.020)
        result += 0.6 * grains(rng, seconds, 40, 0.08, 2800, 9500, 0.013, 0.01)
    elif ground == "tiles":
        add(result, strike("tile-break", 2600, 0.08, rng, 1.2, 0.2), 0, 1.0)
        for i in range(11):
            add(result, strike(f"tile-bit{i % 4}", rng.uniform(2900, 5200), 0.04, rng, 1.0, 0.0), 0.02 + rng.gamma(1.8, 0.055), rng.uniform(0.08, 0.35))
    elif ground == "plastic":
        # A dry crack of the shell, its hollow answer, and light pieces that fall down.
        result += 0.9 * unit(band(rng.standard_normal(len(t)), 700, 5200)) * np.exp(-t / 0.007)
        result += modes(rng, seconds, ((210, 0.030, 0.8), (620, 0.022, 0.6), (1450, 0.012, 0.4)))
        for i in range(8):
            add(result, strike(f"plastic-bit{i % 4}", rng.uniform(1500, 3000), 0.025, rng, 0.8, 0.0), 0.03 + rng.gamma(1.8, 0.05), rng.uniform(0.06, 0.25))
    elif ground == "glass":
        result += 0.9 * high(rng.standard_normal(len(t)), 3000) * np.exp(-t / 0.004)
        for _ in range(26):
            f = rng.uniform(2400, 9500)
            result += modes(rng, seconds, ((f, rng.uniform(0.01, 0.05), rng.uniform(0.05, 0.3)), (f * 1.52, 0.012, 0.08)), rng.gamma(1.5, 0.09) % (seconds - 0.05))
    elif ground == "water":
        result += 0.9 * unit(band(rng.standard_normal(len(t)), 250, 3200)) * np.minimum(1, t / 0.004) * np.exp(-t / 0.05)
        result += modes(rng, seconds, ((96, 0.05, 0.9),))
        for _ in range(12):
            result += bubble(rng, seconds, rng.uniform(0.03, 0.34), rng.uniform(300, 1700), rng.uniform(0.15, 0.6))
    return even(saturate(result / np.abs(result).max(), 1.5), IMPACT_LOUDNESS, 0.1)


# ---------------------------------------------------------------- people

def body_fall(take):
    """Somebody with a lot of equipment hits the ground."""
    rng = random("fall", take)
    result = silence(0.6)
    for at, gain in ((0.0, 1.0), (rng.uniform(0.09, 0.14), 0.55), (rng.uniform(0.22, 0.3), 0.3)):
        result += gain * modes(rng, 0.6, ((72, 0.045, 0.7), (118, 0.035, 0.6), (205, 0.022, 0.4)), at)
        add(result, unit(band(rng.standard_normal(int(0.09 * RATE)), 150, 1400)) * np.exp(-times(int(0.09 * RATE)) / 0.018), at, gain * 0.8)
    for i in range(5):
        add(result, strike(f"buckle{i}", rng.uniform(1700, 3200), 0.05, rng, 1.2, 0.1), rng.uniform(0.01, 0.3), 0.10)
    return even(result, -17.0, 0.1)


# Middle frequencies of the first four formants, the mouth of a cartoon figure rather than of a real person.
VOWELS = {"a": (820, 1280, 2650, 3700), "o": (480, 850, 2500, 3500), "u": (330, 700, 2350, 3400), "i": (300, 2350, 3050, 3800), "e": (520, 1900, 2650, 3700), "ae": (700, 1700, 2600, 3700)}


def voice(name, seconds, pitch, mouth, size=1.0, wobble=(6.0, 0.02), breath=0.05, rough=0.0, loud=None):
    """Sings a line. pitch: (share of the time, hertz), mouth: (share, vowel), size: above 1 for a smaller head."""
    rng = random("voice", name)
    count = int(seconds * RATE)
    t = times(count)
    share = t / seconds
    base = np.exp(np.interp(share, [p[0] for p in pitch], np.log([p[1] for p in pitch])))
    base *= 1 + wobble[1] * np.sin(2 * np.pi * wobble[0] * t) + 0.006 * unit(low(rng.standard_normal(count), 18, 1))
    if rough:
        # Every second beat of the vocal cords is weaker.
        base *= 1 + rough * 0.04 * unit(low(rng.standard_normal(count), 90, 1))
    phase = np.cumsum(base) / RATE
    source = np.zeros(count)
    for k in range(1, 48):
        source += np.sin(2 * np.pi * k * phase) / k ** 1.15 * (base * k < 9000)
    if rough:
        source *= 1 + rough * 0.5 * np.sin(np.pi * phase * 2)
    source += breath * 12 * high(rng.standard_normal(count), 1500, 1) * np.clip(np.interp(share, [0, 0.1, 0.9, 1], [2.0, 1, 1, 3.0]), 0, 3)
    # The mouth moves in steps of 5 ms, faded into each other.
    size_ = int(0.01 * RATE)
    window = np.hanning(size_ * 2)
    result = np.zeros(count + size_ * 2)
    for start in range(0, count, size_):
        piece = source[start:start + size_ * 2]
        piece = np.pad(piece, (0, size_ * 2 - len(piece))) * window
        at = start / count
        values = np.array([np.interp(at, [m[0] for m in mouth], [VOWELS[m[1]][i] for m in mouth]) for i in range(4)]) * size
        spectrum = np.fft.rfft(piece, size_ * 4)
        frequency = np.fft.rfftfreq(size_ * 4, 1 / RATE)
        gain = sum(a / (1 + ((frequency - f) / (w * size)) ** 2) for f, a, w in zip(values, (1.0, 0.75, 0.45, 0.28), (75, 95, 140, 190)))
        shaped = np.fft.irfft(spectrum * (gain + 0.01))[:size_ * 2]
        result[start:start + size_ * 2] += shaped
    result = result[:count] / np.abs(result).max()
    shape = np.interp(share, *(zip(*loud) if loud else ([0, 0.04, 0.8, 1], [0, 1, 0.8, 0])))
    return result * shape


def scream(take):
    """Six small jokes. None of them follows a scream from a film."""
    if take == 1:
        # Down a very deep well: one long slide with an echo from below.
        dry = voice("well", 1.5, ((0, 520), (0.08, 610), (1, 150)), ((0, "a"), (0.5, "o"), (1, "u")), 1.05, (7.5, 0.035), loud=((0, 0), (0.03, 1), (0.5, 0.7), (1, 0)))
        result = silence(2.2)
        for i in range(4):
            add(result, low(dry, 6000 / (i + 1), 1), 0.19 * i, 0.55 ** i)
    elif take == 2:
        # Yodel: the voice jumps between two registers.
        result = voice("yodel", 1.25, ((0, 262), (0.13, 262), (0.16, 523), (0.34, 523), (0.37, 330), (0.52, 330), (0.55, 659), (0.80, 659), (0.83, 392), (1, 294)),
                       ((0, "o"), (0.15, "i"), (0.36, "o"), (0.54, "i"), (0.82, "o"), (1, "u")), 1.1, (5.5, 0.012))
    elif take == 3:
        # Somebody notices it only at the end: a small question.
        result = voice("question", 0.62, ((0, 170), (0.55, 165), (0.7, 240), (1, 470)), ((0, "u"), (0.6, "e"), (1, "i")), 1.0, (5, 0.008), breath=0.03, loud=((0, 0), (0.06, 0.8), (0.5, 0.45), (0.75, 1), (1, 0)))
    elif take == 4:
        # A squeaking toy that runs out of air.
        result = voice("squeak", 0.95, ((0, 700), (0.1, 1250), (0.3, 980), (0.4, 1180), (0.6, 760), (0.7, 880), (1, 300)), ((0, "i"), (0.5, "e"), (1, "u")), 1.55, (13, 0.05), breath=0.09)
    elif take == 5:
        # Waving arms at the edge: wo-wo-wo-wooah.
        beats = [(0, 0), (0.05, 1), (0.13, 0.2), (0.18, 1), (0.27, 0.2), (0.32, 1), (0.42, 0.2), (0.48, 1), (0.85, 0.8), (1, 0)]
        result = voice("edge", 1.35, ((0, 210), (0.13, 240), (0.27, 280), (0.42, 330), (0.6, 480), (1, 230)), ((0, "u"), (0.06, "o"), (0.13, "u"), (0.20, "o"), (0.27, "u"), (0.34, "o"), (0.42, "u"), (0.6, "o"), (0.8, "a"), (1, "a")), 1.0, (6, 0.02), rough=0.4, loud=beats)
    else:
        # Very much offended opera.
        result = voice("opera", 1.4, ((0, 392), (0.12, 440), (0.75, 440), (0.85, 330), (1, 220)), ((0, "a"), (0.7, "a"), (1, "o")), 0.92, (5.8, 0.045), breath=0.02)
    rng = random("scream", take)
    result = result + 0.22 * signal.fftconvolve(result, surroundings(0.6, 0.5, rng))[:len(result)]
    return even(saturate(result / np.abs(result).max(), 1.4), -15.0, 0.08)


def main():
    base, wanted = sys.argv[1], sys.argv[2:]
    writer = Writer(os.path.join(base, "assets", "sounds"))
    files = {}
    for ground in ("wood", "metal", "sand", "grass", "tiles", "water", "plastic"):
        files.update({f"step_{ground}_{take}": (step, ground, take) for take in range(1, STEP_TAKES + 1)})
    for ground in ("wood", "metal", "sand", "grass", "tiles", "water", "glass", "plastic", "sheet"):
        files.update({f"impact_{ground}_{take}": (impact, ground, take) for take in range(1, IMPACT_TAKES + 1)})
    files.update({f"body_fall_{take}": (body_fall, take) for take in (1, 2, 3)})
    files.update({f"scream_{take}": (scream, take) for take in range(1, SCREAMS + 1)})
    for name, (create, *values) in files.items():
        if not wanted or any(part in name for part in wanted):
            writer.ogg(name, create(*values), 5)
            print(name, flush=True)


if __name__ == "__main__":
    main()
