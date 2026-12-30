"""Tools for sounds of the world that are calculated. step_sounds.py puts them on top of its recordings."""
import numpy as np

from weapon_sounds import RATE, add, band, finish, loudness, silence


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
