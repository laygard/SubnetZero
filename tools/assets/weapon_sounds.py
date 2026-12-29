"""Calculates the sounds of the weapons: shots, far shots, reloading, explosions, impacts and footsteps.

Usage: python weapon_sounds.py <mods/base> [part of a weapon name ...]
Needs numpy, scipy and ffmpeg (libvorbis).
Shots, empty clicks and reloading of normal firearms are cut from recordings of real ones, see weapon_recordings.py. Set
SUBNETZERO_RECORDINGS to the folder of the recordings. Everything else is original synthesis, and without the recordings all is.

The model of a shot follows what is published about the acoustics of firearms:
  shock    N-shaped wave of a supersonic bullet, below 0.25 ms
  blast    pressure pulse of the muzzle (Friedlander curve), about 0.4 to 3 ms, with the turbulent gas behind it
  body     low rest of the blast, deeper for larger calibres
  action   slide, bolt, pump or lever: metal parts with their own resonances, tens of milliseconds later and much quieter
  place    reflections of ground and walls and a diffuse tail, which loses its high frequencies first
At the end comes a soft saturation, as a recorder would add it.
"""
import json
import os
import subprocess
import sys
import wave
import zlib
from dataclasses import dataclass, replace

import numpy as np
from scipy import signal

import weapon_recordings

RATE = 44100
OVER = 4
TAKES = 3
CEILING = 0.92


# ---------------------------------------------------------------- basics

def random(*names):
    return np.random.default_rng(zlib.crc32("/".join(str(name) for name in names).encode()))


def silence(seconds, rate=RATE):
    return np.zeros(int(seconds * rate))


def low(data, frequency, order=2, rate=RATE):
    return signal.sosfilt(signal.butter(order, min(frequency, rate * 0.45), "low", fs=rate, output="sos"), data)


def high(data, frequency, order=2, rate=RATE):
    return signal.sosfilt(signal.butter(order, frequency, "high", fs=rate, output="sos"), data)


def band(data, bottom, top, order=1, rate=RATE):
    return signal.sosfilt(signal.butter(order, [bottom, min(top, rate * 0.45)], "band", fs=rate, output="sos"), data)


def unit(data):
    """Same energy for every seed, so that the takes differ in their detail and not in their mixture."""
    return data / max(np.sqrt(np.mean(data ** 2)), 1e-12)


def add(target, data, start=0.0, gain=1.0, rate=RATE):
    first = int(start * rate)
    count = min(len(data), len(target) - first)
    if count > 0:
        target[first:first + count] += gain * data[:count]


def saturate(data, drive):
    """Soft limit at 1. Calculated with twice the rate against aliasing."""
    fine = signal.resample_poly(data, 2, 1)
    return signal.resample_poly(np.tanh(drive * fine) / np.tanh(drive), 1, 2)[:len(data)]


def loudness(data, seconds=0.1):
    """Loudest 100 ms as the ear counts it (K weighting of ITU-R BS.1770 for 44.1 kHz)."""
    data = signal.lfilter([1.5308412300498355, -2.6509799951536985, 1.1690790799210682], [1, -1.6636551132560204, 0.7125954280732254], np.pad(data, (0, int(seconds * RATE))))
    data = signal.lfilter([1, -2, 1], [1, -1.9891696736297957, 0.9891990357870394], data)
    return -0.691 + 10 * np.log10(max(np.convolve(data ** 2, np.ones(int(seconds * RATE)) / (seconds * RATE), "valid").max(), 1e-10))


def finish(data, level, fade=0.03):
    """No constant part, no click at the end, exact peak."""
    data = high(data, 28)
    count = min(int(fade * RATE), len(data) // 2)
    data[-count:] *= 0.5 + 0.5 * np.cos(np.linspace(0, np.pi, count))
    start = min(12, len(data))
    data[:start] *= np.linspace(0, 1, start)
    return data / max(np.abs(data).max(), 1e-9) * min(level, CEILING)


# ---------------------------------------------------------------- shots

@dataclass(frozen=True)
class Gun:
    """What is known about a weapon. Times in seconds, frequencies in hertz, everything else relative to the blast."""
    pulse: float                # length of the positive pressure: larger calibre and more powder, longer pulse
    bright: float               # high frequencies of the gas: short barrels let more of the pressure out
    body: float                 # middle frequency of the low part
    weight: float               # strength of the low part
    hold: float                 # time constant of the low part
    level: float                # peak in the file
    loud: float = -9.5          # a dense sound must not become louder than this, in LUFS, however low its peak is
    shock: float = 0            # 0 for bullets slower than sound
    drive: float = 2.2          # saturation, more makes a denser sound
    place: float = 0.5          # strength of the reflections
    tail: float = 0.8           # seconds until the diffuse part has fallen by 60 dB
    seconds: float = 1.0
    muffled: float = 0          # frequency above which a suppressor takes the sound away
    action: str = ""
    metal: float = 1700         # lowest resonance of the moving parts
    clack: float = 0.06         # how loud they are
    cycle: float = 0.05         # time until the bolt is back
    # What makes this one weapon recognizable. Calibre and barrel alone leave weapons of one class nearly alike.
    colour: tuple = ()          # (frequency, gain in dB, quality): stock, receiver and handguard favour some frequencies
    ring: tuple = ()            # (frequency, decay in seconds, strength): parts that go on ringing after the shot
    slap: tuple = ()            # (delay in seconds, strength, remaining high frequencies): single hard echoes
    crackle: float = 0          # torn, uneven gas, as from a very short or worn barrel


# Walls and ground of an average yard: delay in seconds, strength, remaining high frequencies. The same for all weapons.
PLACE = [(0.0068, 0.50, 7000), (0.0125, 0.34, 5200), (0.0217, 0.40, 4200), (0.0331, 0.27, 3600), (0.0478, 0.30, 2900), (0.0662, 0.19, 2500), (0.0915, 0.21, 2000), (0.128, 0.13, 1700), (0.171, 0.11, 1400)]
FAR_WALLS = [(0.262, 0.16, 1200), (0.405, 0.13, 900), (0.61, 0.09, 700)]


def friedlander(pulse, seconds, rate):
    t = np.arange(int(seconds * rate)) / rate
    return (1 - t / pulse) * np.exp(-1.1 * t / pulse) * np.minimum(1, t / 0.000015 + 0.2)


def n_wave(length, rate):
    count = max(4, int(length * rate))
    return np.linspace(1, -1, count)


def blast(gun, rng):
    """The first 0.4 s right at the weapon, without its surroundings."""
    rate = RATE * OVER
    result = silence(0.4, rate)
    t = np.arange(len(result)) / rate
    start = 0.0009 if gun.shock else 0.0002
    if gun.shock:
        add(result, n_wave(rng.uniform(0.00016, 0.00021), rate), 0.0001, gun.shock, rate)
    pulse = gun.pulse * rng.uniform(0.96, 1.04)
    add(result, friedlander(pulse, 0.03, rate), start, 1.0, rate)
    # The gas leaves in bubbles, not in one clean front.
    for _ in range(7):
        delay = pulse * rng.uniform(0.6, 7)
        strength = rng.uniform(0.15, 0.5) * np.exp(-delay / (pulse * 5)) * rng.choice([-1, 1, 1])
        add(result, friedlander(pulse * rng.uniform(0.35, 1.1), 0.02, rate), start + delay, strength, rate)
    since = np.maximum(t - start, 0)
    begun = np.minimum(1, since / 0.00012) * (t >= start)
    length = np.sqrt(gun.pulse / 0.0006)
    for bottom, top, decay, strength in ((3200, 15000, 0.0026, 0.30 * gun.bright), (900, 3800, 0.0062, 0.33 * gun.bright ** 0.5), (220, 1100, 0.0135, 0.38)):
        gas = unit(band(rng.standard_normal(len(t)), bottom, top, 1, rate))
        # Two slopes: the escaping gas and the slower mixing after it.
        result += strength * gas * begun * (0.8 * np.exp(-since / (decay * length)) + 0.2 * np.exp(-since / (decay * length * 3.6)))
    frequency = gun.body * rng.uniform(0.97, 1.03)
    rumble = unit(band(rng.standard_normal(len(t)), frequency * 0.6, frequency * 1.8, 1, rate))
    swing = np.sin(2 * np.pi * frequency * (since + 0.018 * (1 - np.exp(-since / 0.012))))
    result += gun.weight * begun * np.minimum(1, since / 0.0015) * np.exp(-since / gun.hold) * (0.22 * rumble + 0.85 * swing)
    result = signal.resample_poly(result, 1, OVER)
    return low(result, gun.muffled, 2) if gun.muffled else result


def surroundings(seconds, tail, rng, walls=()):
    """Answer of the place to one short pulse."""
    result = silence(seconds)
    t = np.arange(len(result)) / RATE
    for delay, strength, top in (*PLACE, *walls):
        delay *= rng.uniform(0.985, 1.015)
        tap = silence(0.012)
        # A rough wall spreads the reflection a little.
        for _ in range(5):
            tap[int(rng.uniform(0, 0.0035 if delay < 0.05 else 0.009) * RATE)] += rng.uniform(0.10, 0.24)
        add(result, low(tap, top, 1), delay, strength)
    onset = 1 - np.exp(-t / 0.018)
    for middle, length, strength in ((90, 0.9, 0.45), (190, 1.0, 0.8), (380, 1.0, 1.0), (760, 0.85, 0.85), (1500, 0.66, 0.62), (3000, 0.45, 0.40), (6000, 0.28, 0.22)):
        dense = unit(band(rng.standard_normal(len(t)), middle / 1.45, middle * 1.45))
        # Trees and houses do not answer evenly.
        uneven = 1 + 0.35 * low(rng.standard_normal(len(t)), 9, 1) / 0.02
        result += 0.0036 * strength * dense * onset * np.clip(uneven, 0.3, 1.8) * 10 ** (-3 * t / (tail * length))
    return result


def strike(name, lowest, seconds=0.09, rng=None, dull=1.0, thud=0.35):
    """One metal part hits another. The name decides about its resonances, so the same part always sounds alike."""
    part = random("part", name)
    rng = rng or part
    t = np.arange(int(seconds * RATE)) / RATE
    result = np.zeros(len(t))
    for i in range(11):
        frequency = lowest * (1 + i * 0.62 + part.uniform(-0.22, 0.22)) ** 1.06
        if frequency > 15000:
            break
        ring = 0.011 * (1700 / frequency) ** 0.55 * part.uniform(0.5, 1.8) / dull
        result += part.uniform(0.35, 1) * rng.uniform(0.8, 1.2) / (1 + i * 0.22 * dull) * np.sin(2 * np.pi * frequency * t + part.uniform(0, 6)) * np.exp(-t / ring)
    result += 1.3 * high(rng.standard_normal(len(t)), 1800, 1) * np.exp(-t / (0.0011 * dull))
    result += thud * 4 * np.sin(2 * np.pi * lowest * 0.16 * t) * np.exp(-t / 0.012)
    result = low(result * np.minimum(1, t / 0.0002), 13000 / dull, 1)
    return result / np.abs(result).max()


def slip(rng, seconds, bottom, top, rough=60):
    """Metal or plastic slides along something."""
    t = np.arange(int(seconds * RATE)) / RATE
    noise = unit(band(rng.standard_normal(len(t)), bottom, top, 2))
    grip = 0.6 + 0.4 * np.clip(low(rng.standard_normal(len(t)), rough, 1) * np.sqrt(RATE / rough) * 0.6, -1, 1.4)
    shape = np.sin(np.pi * np.minimum(1, t / seconds)) ** 0.7
    return 0.13 * noise * grip * shape


def spring(rng, seconds=0.12, frequency=2300):
    t = np.arange(int(seconds * RATE)) / RATE
    wobble = 1 + 0.03 * np.sin(2 * np.pi * 63 * t)
    return sum(np.sin(2 * np.pi * frequency * k * np.cumsum(wobble) / RATE + rng.uniform(0, 6)) / k ** 0.8 for k in (1, 1.51, 2.27, 3.4)) * np.exp(-t / (seconds / 5)) * 0.3


def case_falls(rng, large=1.0):
    """An empty case jumps on concrete."""
    result = silence(0.42)
    at, gap = 0.0, rng.uniform(0.09, 0.12)
    gain = 1.0
    for i in range(5):
        t = np.arange(int(0.06 * RATE)) / RATE
        ring = sum(rng.uniform(0.4, 1) * np.sin(2 * np.pi * f / large * rng.uniform(0.99, 1.01) * t) * np.exp(-t / d) for f, d in ((3900, 0.012), (5700, 0.016), (7900, 0.009), (10300, 0.006)))
        add(result, ring + 0.4 * high(rng.standard_normal(len(t)), 4000) * np.exp(-t / 0.0008), at, gain * 0.4)
        at += gap
        gap *= 0.68
        gain *= 0.62
    return result


def action(gun, name, rng, seconds):
    """What the weapon itself does after the shot."""
    result = silence(seconds)
    jitter = lambda: rng.uniform(-0.0015, 0.0015)
    metal = gun.metal
    if gun.action in ("slide", "bolt", "open"):
        heavy = {"slide": 1.0, "bolt": 0.85, "open": 0.62}[gun.action]
        add(result, strike(f"{name}-back", metal * heavy, 0.07, rng, 1.2), 0.42 * gun.cycle + jitter(), 0.75)
        add(result, strike(f"{name}-home", metal * heavy * 0.86, 0.09, rng, 1.0, 0.5), gun.cycle + jitter(), 1.0)
        add(result, slip(rng, gun.cycle * 0.5, 1800, 7000), gun.cycle * 0.45, 0.35)
        if gun.action == "bolt":
            add(result, spring(rng, 0.07, 1900), gun.cycle * 0.5, 0.25)
        if gun.cycle > 0.045:
            add(result, case_falls(rng), rng.uniform(0.34, 0.46), 0.16)
    elif gun.action == "belt":
        add(result, strike(f"{name}-back", metal * 0.72, 0.07, rng, 1.2, 0.6), 0.4 * gun.cycle + jitter(), 0.9)
        add(result, strike(f"{name}-home", metal * 0.6, 0.08, rng, 1.1, 0.6), gun.cycle + jitter(), 1.0)
        for _ in range(4):
            add(result, strike(f"{name}-link{rng.integers(3)}", 3100, 0.03, rng), rng.uniform(0.01, gun.cycle * 1.3), rng.uniform(0.12, 0.3))
    elif gun.action == "barrels":
        add(result, strike(f"{name}-breech", metal, 0.03, rng, 1.6, 0.4), gun.cycle * 0.6 + jitter(), 0.8)
        add(result, slip(rng, gun.cycle, 1200, 5000, 200), 0.004, 0.6)
    elif gun.action == "pump":
        add(result, slip(rng, 0.09, 900, 5200), 0.245, 1.0)
        add(result, strike(f"{name}-pump-back", metal * 0.62, 0.12, rng, 1.0, 0.8), 0.325 + jitter(), 1.0)
        add(result, case_falls(rng, 1.9), 0.62, 0.35)
        add(result, slip(rng, 0.09, 1100, 6000), 0.425, 0.9)
        add(result, strike(f"{name}-pump-home", metal * 0.74, 0.12, rng, 0.9, 0.8), 0.51 + jitter(), 1.15)
    elif gun.action == "lever":
        add(result, strike(f"{name}-lever-open", metal * 0.8, 0.1, rng, 1.0, 0.5), 0.215 + jitter(), 0.8)
        add(result, slip(rng, 0.1, 1500, 6500), 0.225, 0.8)
        add(result, case_falls(rng, 1.15), 0.45, 0.28)
        add(result, strike(f"{name}-lever-close", metal * 0.68, 0.12, rng, 0.9, 0.8), 0.41 + jitter(), 1.1)
    elif gun.action == "turn":
        at = gun.cycle
        add(result, strike(f"{name}-lift", metal * 1.15, 0.07, rng), at + jitter(), 0.7)
        add(result, slip(rng, 0.13, 1300, 6500), at + 0.05, 0.9)
        add(result, strike(f"{name}-stop", metal * 0.8, 0.1, rng, 1.0, 0.6), at + 0.17 + jitter(), 1.0)
        add(result, case_falls(rng, 1.25), at + 0.33, 0.3)
        add(result, slip(rng, 0.13, 1300, 6500), at + 0.27, 0.8)
        add(result, strike(f"{name}-lock", metal * 0.7, 0.1, rng, 0.9, 0.7), at + 0.42 + jitter(), 1.1)
    elif gun.action == "drum":
        add(result, strike(f"{name}-hammer", metal, 0.05, rng, 1.3), 0.004, 0.5)
        add(result, strike(f"{name}-turn", metal * 1.3, 0.05, rng), 0.15 + jitter(), 0.35)
    return result


def bell(data, frequency, gain, quality):
    """Raises or lowers one region, a peaking filter as in the cookbook of R. Bristow-Johnson."""
    a, w = 10 ** (gain / 40), 2 * np.pi * frequency / RATE
    alpha = np.sin(w) / (2 * quality)
    return signal.lfilter([1 + alpha * a, -2 * np.cos(w), 1 - alpha * a], [1 + alpha / a, -2 * np.cos(w), 1 - alpha / a], data)


def character(data, gun, rng, share=1.0):
    """The voice of one weapon: its favourite frequencies, ringing parts and hard echoes."""
    data = data / np.abs(data).max()
    t = np.arange(len(data)) / RATE
    if gun.crackle and share == 1:
        grains = np.zeros(len(data))
        for _ in range(26):
            grain = high(rng.standard_normal(220), 1200) * np.exp(-np.arange(220) / rng.uniform(8, 45))
            add(grains, grain, rng.exponential(0.028), rng.uniform(0.2, 1))
        data = data + gun.crackle * 0.35 * grains
    for frequency, decay, strength in gun.ring:
        beat = np.sin(2 * np.pi * frequency * rng.uniform(0.995, 1.005) * t) + 0.6 * np.sin(2 * np.pi * frequency * 1.007 * t + 1)
        data = data + share * strength * 0.6 * beat * np.minimum(1, t / 0.002) * np.exp(-t / decay)
    for delay, strength, top in gun.slap:
        echo = low(data[:int(0.09 * RATE)], top, 1)
        data = data.copy()
        add(data, echo * np.linspace(1, 0, len(echo)), delay * rng.uniform(0.98, 1.02), strength * share)
    for frequency, gain, quality in gun.colour:
        data = bell(data, frequency, gain * share, quality)
    return data


def shot(gun, name, take):
    rng = random(name, "take", take)
    dry = blast(gun, rng)
    result = silence(gun.seconds)
    add(result, dry)
    walls = FAR_WALLS if gun.seconds > 1.3 else ()
    room = surroundings(gun.seconds, gun.tail * rng.uniform(0.96, 1.04), rng, walls)
    result += gun.place * signal.fftconvolve(dry[:int(0.12 * RATE)], room)[:len(result)]
    result = saturate(result / np.abs(result).max(), gun.drive)
    if gun.colour or gun.ring or gun.slap or gun.crackle:
        result = character(result, gun, rng)
        result = saturate(result / np.abs(result).max(), 1.7)
    # The parts are not driven into the saturation. During a real blast one does not hear them either.
    result += gun.clack * action(gun, name, rng, gun.seconds)
    result = finish(result, gun.level * rng.uniform(0.97, 1.0), 0.3 * gun.seconds)
    return result * min(1, 10 ** ((gun.loud - loudness(result)) / 20))


def far_shot(gun, name):
    """From about 100 m: the bullet passes first, then the dull blast arrives, spread by many reflections."""
    rng = random(name, "far")
    seconds = min(2.6, gun.seconds * 1.35 + 0.35)
    distant = replace(gun, shock=0, weight=gun.weight * 1.25)
    dry = low(blast(distant, rng), 1500 - 380 * min(gun.pulse / 0.002, 1.5), 1)
    room = low(surroundings(seconds, gun.tail * 1.35, rng, FAR_WALLS if gun.seconds > 1 else ()), 2600, 1)
    result = silence(seconds)
    gap = 0.055 if gun.shock else 0
    thump = 0.8 * np.pad(dry, (0, max(0, len(result) - len(dry))))[:len(result)] + 1.5 * signal.fftconvolve(dry[:int(0.15 * RATE)], room)[:len(result)]
    add(result, thump / np.abs(thump).max(), gap)
    if gun.shock:
        crack = low(signal.resample_poly(np.pad(n_wave(0.00028, RATE * OVER), (0, 8000)), 1, OVER), 6500, 1)
        crack = np.pad(crack, (0, len(result)))[:len(result)]
        crack = crack + 0.55 * signal.fftconvolve(crack[:600], surroundings(seconds, gun.tail * 0.6, rng))[:len(result)]
        result += 0.75 * gun.shock * crack / np.abs(crack).max()
    result = character(result, gun, rng, 0.55)
    return finish(saturate(result / np.abs(result).max(), 1.6), 0.85, 0.35 * seconds)


# Pressure pulses and bodies by size: small pistol rounds, large pistol rounds, small rifle rounds, full rifle rounds, very large ones, shot shells.
PISTOL = Gun(pulse=0.00042, bright=1.15, body=205, weight=0.42, hold=0.022, level=0.76, loud=-12.5, shock=0.25, drive=3.0, place=0.50, tail=0.62, seconds=0.75, action="slide", metal=2300, clack=0.075, cycle=0.052)
SMG = Gun(pulse=0.00046, bright=0.95, body=175, weight=0.42, hold=0.020, level=0.74, loud=-13.5, shock=0.22, drive=3.0, place=0.40, tail=0.45, seconds=0.50, action="bolt", metal=1900, clack=0.085, cycle=0.045)
RIFLE = Gun(pulse=0.00085, bright=1.10, body=128, weight=0.46, hold=0.027, level=0.86, loud=-11, shock=0.55, drive=3.3, place=0.46, tail=0.62, seconds=0.75, action="bolt", metal=1750, clack=0.055, cycle=0.058)
SNIPER = Gun(pulse=0.00135, bright=1.15, body=90, weight=0.46, hold=0.040, level=0.91, loud=-9.5, shock=0.70, drive=3.0, place=0.70, tail=1.50, seconds=2.1, action="turn", metal=1600, clack=0.075, cycle=0.40)
SHOTGUN = Gun(pulse=0.00190, bright=0.90, body=84, weight=0.52, hold=0.036, level=0.91, loud=-9.5, shock=0.12, drive=3.0, place=0.60, tail=0.95, seconds=1.25, action="slide", metal=1350, clack=0.07, cycle=0.075)

GUNS = {
    # Pistols: dry crack, thin snap, two bells, nasal buzz, big boom, puff with a clack
    "pistol_standard": replace(PISTOL, colour=((950, 7, 1.0), (3800, -5, 0.8), (190, -3, 1.0)), slap=((0.034, 0.30, 3500),)),
    "pistol_burst": replace(PISTOL, pulse=0.00034, bright=1.5, body=250, weight=0.22, hold=0.012, metal=2900, clack=0.12, cycle=0.030, place=0.26, tail=0.30, seconds=0.36, colour=((2500, 11, 1.4), (300, -6, 0.7), (7500, -8, 0.8))),
    "pistol_dual": replace(PISTOL, pulse=0.00048, bright=0.9, body=170, weight=0.40, metal=1500, clack=0.17, place=0.60, tail=0.80, seconds=0.85, ring=((1480, 0.055, 0.20), (2310, 0.040, 0.12)), slap=((0.062, 0.42, 2600), (0.118, 0.24, 1800)), colour=((420, 5, 1.0), (5200, -8, 0.7))),
    "pistol_auto": replace(PISTOL, pulse=0.00040, bright=0.8, body=230, weight=0.30, hold=0.012, metal=2200, clack=0.11, cycle=0.032, place=0.18, tail=0.22, seconds=0.30, crackle=0.5, colour=((1350, 11, 1.6), (4800, -9, 0.7), (180, -8, 0.8))),
    "pistol_revolver": replace(PISTOL, pulse=0.00110, bright=1.6, body=92, weight=0.75, hold=0.048, level=0.90, loud=-10, shock=0.5, drive=3.4, place=0.85, tail=1.35, seconds=1.7, action="drum", metal=2100, clack=0.06, colour=((2700, 7, 1.0), (105, 6, 1.0), (600, -6, 0.9)), slap=((0.085, 0.42, 3200), (0.19, 0.26, 2000))),
    "pistol_silenced": replace(PISTOL, pulse=0.00095, bright=0.55, body=150, weight=0.18, hold=0.010, level=0.42, shock=0, drive=1.3, place=0.10, tail=0.18, seconds=0.36, muffled=4800, clack=0.30, metal=2700, cycle=0.060, colour=((4200, 9, 0.9), (300, -7, 0.8))),
    # Submachine guns: tight, sheet metal, zip, hollow, whip, sewing machine
    "smg_compact": replace(SMG, place=0.24, tail=0.28, seconds=0.38, colour=((1900, 8, 1.2), (420, -6, 0.9), (150, 3, 1.0))),
    "smg_cheap": replace(SMG, pulse=0.00075, bright=0.6, body=128, weight=0.40, hold=0.024, shock=0, action="open", metal=1150, clack=0.26, cycle=0.068, tail=0.55, seconds=0.60, ring=((640, 0.045, 0.24), (1130, 0.035, 0.16)), colour=((620, 8, 1.2), (3500, -8, 0.7))),
    "smg_fast": replace(SMG, pulse=0.00030, bright=1.6, body=260, weight=0.10, hold=0.006, level=0.78, metal=3300, clack=0.10, cycle=0.022, place=0.14, tail=0.16, seconds=0.24, colour=((7600, 11, 0.8), (260, -13, 0.6), (1700, -8, 0.8))),
    "smg_large": replace(SMG, pulse=0.00085, bright=0.45, body=145, weight=0.62, hold=0.030, shock=0, metal=1300, clack=0.12, cycle=0.055, place=0.34, tail=0.42, colour=((340, 9, 1.2), (2400, -9, 0.7), (6500, -8, 0.8))),
    "smg_piercing": replace(SMG, pulse=0.00044, bright=1.3, body=182, weight=0.24, shock=0.9, metal=2300, cycle=0.042, place=0.52, tail=0.62, seconds=0.66, colour=((7200, 9, 0.8), (780, -9, 0.9), (170, 5, 1.2)), slap=((0.048, 0.36, 7500),)),
    "smg_silenced": replace(SMG, pulse=0.00085, bright=0.18, body=175, weight=0.16, hold=0.008, level=0.40, shock=0, drive=1.3, place=0.08, tail=0.14, seconds=0.26, muffled=2200, clack=0.60, metal=2050, cycle=0.040, colour=((2200, 8, 1.4), (190, -8, 0.8))),
    # Rifles: full punch, clanking, papery, tight double, deep, clean with a long echo, dull thud
    "rifle_allround": replace(RIFLE, colour=((150, 6, 1.0), (2100, 5, 1.0), (560, -7, 0.9)), tail=0.66),
    "rifle_budget": replace(RIFLE, pulse=0.00088, bright=1.1, body=140, metal=1350, clack=0.20, cycle=0.066, crackle=0.45, ring=((1240, 0.040, 0.16), (1890, 0.030, 0.12)), colour=((1150, 9, 1.1), (130, -5, 1.0), (5500, -5, 0.8)), place=0.36),
    "rifle_budget_b": replace(RIFLE, pulse=0.00060, bright=1.5, body=165, weight=0.24, hold=0.016, shock=0.7, metal=2500, clack=0.11, cycle=0.046, place=0.26, tail=0.36, seconds=0.50, colour=((4300, 9, 0.8), (320, -9, 0.7))),
    "rifle_burst": replace(RIFLE, pulse=0.00078, bright=0.8, body=150, weight=0.42, hold=0.018, metal=1700, cycle=0.036, place=0.16, tail=0.24, seconds=0.36, colour=((820, 7, 1.0), (260, 5, 1.2), (3200, -8, 0.8)), slap=((0.021, 0.5, 5000),)),
    "rifle_heavy": replace(RIFLE, pulse=0.00150, bright=0.6, body=86, weight=0.85, hold=0.045, level=0.90, metal=1000, clack=0.12, cycle=0.078, tail=0.72, seconds=0.88, colour=((95, 7, 1.0), (1600, -7, 0.8), (6000, -7, 0.8), (420, 4, 1.4))),
    "rifle_scoped": replace(RIFLE, pulse=0.00080, bright=0.9, body=118, weight=0.34, shock=0.85, metal=2050, clack=0.04, cycle=0.064, place=0.80, tail=1.15, seconds=1.3, colour=((2900, 6, 0.9), (210, -5, 0.8)), slap=((0.105, 0.40, 4200), (0.23, 0.24, 2600))),
    "rifle_silenced": replace(RIFLE, pulse=0.00150, bright=0.30, body=118, weight=0.55, hold=0.022, level=0.46, shock=0, drive=1.5, place=0.16, tail=0.30, seconds=0.45, muffled=1500, clack=0.22, metal=1500, cycle=0.058, colour=((430, 8, 1.1), (110, 4, 1.0))),
    # Precision rifles: whip, wood and lever, dry boom, bell, cannon
    "sniper_light": replace(SNIPER, pulse=0.00085, bright=1.5, body=125, weight=0.24, hold=0.024, level=0.89, shock=1.0, place=0.78, tail=1.55, seconds=2.0, metal=2000, cycle=0.38, colour=((4600, 9, 0.7), (260, -8, 0.7)), slap=((0.14, 0.34, 6000), (0.29, 0.20, 3800))),
    "sniper_lever": replace(SNIPER, pulse=0.00140, bright=0.65, body=112, weight=0.55, hold=0.030, level=0.89, shock=0.25, place=0.42, tail=0.70, seconds=1.2, action="lever", metal=1500, clack=0.17, ring=((390, 0.050, 0.18),), colour=((480, 8, 1.1), (3800, -8, 0.7))),
    "sniper_auto": replace(SNIPER, pulse=0.00125, bright=0.9, body=100, weight=0.62, hold=0.036, level=0.90, place=0.30, tail=0.50, seconds=0.85, action="bolt", metal=1600, clack=0.12, cycle=0.075, colour=((125, 7, 1.1), (1500, 6, 1.2), (450, -8, 0.9))),
    "sniper_auto_b": replace(SNIPER, pulse=0.00155, bright=0.8, body=84, weight=0.50, hold=0.036, level=0.90, place=0.62, tail=1.15, seconds=1.5, action="bolt", metal=950, clack=0.16, cycle=0.090, ring=((1010, 0.150, 0.30), (1530, 0.110, 0.20)), colour=((1100, 8, 1.4), (6000, -8, 0.7), (230, -8, 0.8))),
    "sniper_heavy": replace(SNIPER, pulse=0.00300, bright=1.4, body=52, weight=0.95, hold=0.085, level=0.92, shock=0.75, drive=4.0, place=0.90, tail=2.30, seconds=2.8, metal=1000, clack=0.10, cycle=0.55, colour=((58, 9, 0.9), (2300, 4, 1.0), (380, -5, 0.9)), slap=((0.12, 0.45, 1800), (0.31, 0.38, 1100))),
    # Machine guns: rattling belt, pounding, saw
    "mg_light": replace(RIFLE, pulse=0.00080, bright=1.0, body=132, weight=0.36, hold=0.020, level=0.88, action="belt", metal=2300, clack=0.30, cycle=0.048, place=0.30, tail=0.40, seconds=0.52, ring=((2750, 0.030, 0.14),), colour=((2600, 7, 1.4), (700, 4, 1.4), (190, -5, 0.9))),
    "mg_medium": replace(RIFLE, loud=-10, pulse=0.00180, bright=0.75, body=74, weight=1.0, hold=0.040, level=0.91, drive=4.2, action="belt", metal=900, clack=0.16, cycle=0.064, place=0.50, tail=0.80, seconds=0.95, colour=((78, 8, 1.0), (750, 5, 1.2), (3400, -6, 0.8))),
    "mg_heavy": replace(RIFLE, pulse=0.00062, bright=1.2, body=190, weight=0.36, hold=0.010, level=0.88, shock=0.4, drive=4.5, action="barrels", metal=1500, clack=0.12, cycle=0.022, place=0.12, tail=0.20, seconds=0.26, crackle=0.8, colour=((520, 7, 1.0), (3000, 5, 1.0), (140, -6, 1.0))),
    # Shotguns: boom and pump, flat whump, bark, torn blast
    "shotgun_pump": replace(SHOTGUN, action="pump", clack=0.20, seconds=1.35, tail=0.80, colour=((210, 6, 1.0), (1300, 4, 1.0), (5000, -5, 0.8))),
    "shotgun_semi": replace(SHOTGUN, pulse=0.00240, bright=0.42, body=70, weight=0.85, hold=0.050, tail=0.85, seconds=1.1, metal=1050, clack=0.12, colour=((260, 8, 0.9), (2600, -12, 0.5), (75, -5, 1.0))),
    "shotgun_auto": replace(SHOTGUN, pulse=0.00140, bright=0.95, body=120, weight=0.36, hold=0.020, place=0.22, tail=0.30, seconds=0.50, action="open", metal=1250, clack=0.17, cycle=0.085, crackle=0.5, colour=((720, 9, 1.0), (110, -5, 0.9))),
    "shotgun_sawed": replace(SHOTGUN, pulse=0.00260, bright=2.0, body=64, weight=0.60, hold=0.048, level=0.92, drive=4.5, place=1.0, tail=1.35, seconds=1.7, action="", shock=0, crackle=1.4, colour=((3400, 8, 0.6), (75, 5, 1.0), (480, -5, 0.8)), slap=((0.075, 0.5, 4500),)),
}


# ---------------------------------------------------------------- everything that is not a normal gun

def swing(take, name, seconds, middle, width, weight, metal=0.0):
    """A blade or a bar through the air: the wind follows its speed."""
    rng = random(name, take)
    seconds *= rng.uniform(0.94, 1.06)
    t = np.arange(int((seconds + 0.06) * RATE)) / RATE
    # Faster in the beginning, because the hit already counts at the click.
    middle_of_swing = 0.36 * seconds
    speed = np.exp(-((t - middle_of_swing) / (seconds * np.where(t < middle_of_swing, 0.16, 0.26))) ** 2)
    noise = rng.standard_normal(len(t))
    result = np.zeros(len(t))
    for share in (0.45, 0.65, 0.85, 1.0):
        near = np.exp(-((speed - share) / 0.22) ** 2)
        result += near * speed ** 1.5 * unit(band(noise, middle * share / width, middle * share * width)) * share
    result += weight * unit(band(noise, 90, 320)) * speed ** 2 * 0.6
    if metal:
        add(result, strike(name, metal, 0.05, rng, 0.6, 0), 0.012, 0.05)
    return result


def taser(take):
    rng = random("taser", take)
    t = np.arange(int(0.75 * RATE)) / RATE
    result = np.zeros(len(t))
    add(result, 1.1 * strike("taser-gas", 1300, 0.05, rng, 1.4, 0.8))
    at = 0.03
    # About 25 discharges per second, each one a hard small crack.
    while at < 0.62:
        spark = band(rng.standard_normal(300), 1500, 6500) * np.exp(-np.arange(300) / 32)
        add(result, spark, at, rng.uniform(0.35, 0.6) * (1 - 0.5 * at))
        add(result, spark[::-1] * 0.3, at + 0.002, 0.2)
        at += 1 / 27 * rng.uniform(0.93, 1.07)
    hum = np.sign(np.sin(2 * np.pi * 108 * t)) * np.exp(-t * 3)
    return result + 0.06 * band(hum, 200, 3000)


def crossbow(take):
    rng = random("crossbow", take)
    t = np.arange(int(0.42 * RATE)) / RATE
    result = np.zeros(len(t))
    add(result, strike("crossbow-latch", 2100, 0.04, rng, 1.2, 0.3), 0, 0.5)
    since = np.maximum(t - 0.006, 0)
    cord = sum(np.sin(2 * np.pi * f * since + p) * np.exp(-since / d) * a for f, p, d, a in ((88, 0, 0.045, 1), (171, 0.4, 0.035, 0.55), (262, 1.1, 0.022, 0.35), (418, 0.2, 0.014, 0.25)))
    result += 0.8 * cord * (t >= 0.006)
    result += 0.5 * unit(band(rng.standard_normal(len(t)), 300, 2600)) * np.exp(-since / 0.012) * (t >= 0.006)
    add(result, swing(take, "bolt", 0.16, 2600, 1.7, 0.1), 0.012, 0.12)
    return result


LAUNCHER = Gun(pulse=0.0034, bright=0.30, body=92, weight=0.95, hold=0.040, level=0.80, drive=1.8, place=0.42, tail=0.75, seconds=0.95, muffled=2600, action="drum", metal=1200, clack=0.10)


def flame(take):
    rng = random("flame", take)
    t = np.arange(int(0.34 * RATE)) / RATE
    roar = 0.9 * unit(band(rng.standard_normal(len(t)), 80, 420)) + 0.42 * unit(band(rng.standard_normal(len(t)), 500, 2600)) + 0.16 * unit(high(rng.standard_normal(len(t)), 3500))
    flicker = 1 + 0.4 * unit(low(rng.standard_normal(len(t)), 24, 1))
    # The next shot comes after 0.1 s, so the edges are soft and a held trigger becomes one roar.
    return roar * np.clip(flicker, 0.4, 2) * np.sin(np.pi * np.clip(t / 0.34, 0, 1)) ** 0.8


def throw(name, take):
    rng = random(name, take)
    result = silence(0.62)
    if name == "grenade_sticky":
        add(result, slip(rng, 0.12, 1200, 7000, 240), 0, 1.3)
        add(result, strike("sticky-key", 2600, 0.04, rng, 1.3, 0.2), 0.13, 0.5)
    elif name == "grenade_decoy":
        add(result, strike("decoy-switch", 3000, 0.04, rng, 1.2, 0.2), 0, 0.6)
        add(result, strike("decoy-switch", 2700, 0.04, rng, 1.2, 0.2), 0.05, 0.45)
    elif name == "grenade_fire":
        add(result, slip(rng, 0.05, 2500, 9000, 400), 0, 1.3)
        glass = sum(np.sin(2 * np.pi * f * np.arange(4000) / RATE) * np.exp(-np.arange(4000) / RATE / d) for f, d in ((2850, 0.02), (4730, 0.012), (7220, 0.008)))
        add(result, glass, 0.09, 0.16)
        t = np.arange(int(0.25 * RATE)) / RATE
        add(result, unit(band(rng.standard_normal(len(t)), 150, 900)) * np.sin(np.pi * t / 0.25) ** 2, 0.11, 0.22)
    else:
        # Heavy iron, thin aluminium with two pins, and a can that already hisses.
        heavy, dull, first, second = {"grenade_frag": (1150, 0.7, 0.045, 0.19), "grenade_flash": (3400, 0.5, 0.02, 0.10), "grenade_smoke": (620, 1.7, 0.08, 0.26)}[name]
        add(result, slip(rng, 0.05, heavy, heavy * 4.5, 200), 0, 0.8)
        add(result, strike(f"{name}-pin", heavy * 1.7, 0.09, rng, dull, 0), first, 0.45)
        add(result, strike(f"{name}-lever", heavy, 0.14, rng, dull * 1.1, 0.2), second, 0.55)
        if name == "grenade_flash":
            add(result, strike(f"{name}-pin", heavy * 1.4, 0.09, rng, dull, 0), 0.16, 0.4)
        elif name == "grenade_frag":
            add(result, spring(rng, 0.16, 1500), 0.19, 0.3)
        else:
            t = np.arange(int(0.34 * RATE)) / RATE
            add(result, unit(band(rng.standard_normal(len(t)), 2600, 7500)) * np.minimum(1, t / 0.03) * np.exp(-t / 0.16), 0.27, 0.10)
    add(result, swing(take, f"{name}-arm", 0.24, 750, 2.0, 0.5), 0.2, 0.2)
    return result


# ---------------------------------------------------------------- reloading

class Steps:
    """Sounds in a row on a time line from 0 (start) to 1 (ready to shoot)."""

    def __init__(self, name, seconds, metal):
        self.name, self.seconds, self.metal = name, seconds, metal
        self.count = {}
        # In a recording the parts already slide.
        self.sliding = 0.3 if weapon_recordings.has_library() and name in weapon_recordings.PARTS else 1.0
        self.rng = random(name, "reload")
        self.data = silence(seconds + 0.1)

    def put(self, at, data, gain=1.0):
        add(self.data, data, at * self.seconds, gain)
        return self

    def hit(self, at, part, pitch=1.0, gain=1.0, dull=1.1, thud=0.5, seconds=0.11):
        number = self.count[part] = self.count.get(part, -1) + 1
        recorded = weapon_recordings.part_of(self.name, part, number)
        if recorded is not None:
            # The loudest moment comes exactly where the hand moves.
            data, middle = recorded
            first = int(at * self.seconds * RATE) - middle
            add(self.data, data[max(0, -first):], max(0, first) / RATE, gain)
            return self
        return self.put(at, strike(f"{self.name}-{part}", self.metal * pitch, seconds, self.rng, dull, thud), gain)

    def slide(self, at, seconds, gain=0.7, bottom=1100, top=6000, rough=70):
        return self.put(at, slip(self.rng, seconds, bottom, top, rough), gain * self.sliding)

    def cloth(self, at, seconds=0.3, gain=0.35):
        return self.put(at, slip(self.rng, seconds, 350, 2600, 14), gain * self.sliding)

    def rattle(self, at, seconds, count, pitch=2.0, gain=0.25):
        for i in range(count):
            self.put(at + (i + self.rng.uniform(0, 0.8)) / count * seconds / self.seconds, strike(f"{self.name}-loose{i % 4}", self.metal * pitch * (1 + 0.1 * (i % 4)), 0.05, self.rng, 1.0, 0.05), gain * self.rng.uniform(0.4, 1))
        return self

    def done(self, level):
        room = surroundings(0.25, 0.25, self.rng)
        # Close to the ear: nearly nothing of the surroundings.
        wet = self.data + 0.10 * signal.fftconvolve(self.data, room)[:len(self.data)]
        return finish(saturate(wet / np.abs(wet).max(), 1.3), level, 0.05)


def magazine(s, heavy=1.0, handle=True):
    s.cloth(0.01).hit(0.09, "catch", 1.7, 0.45, 1.0, 0.1).slide(0.10, 0.13, 0.7, 700, 4200).hit(0.155, "out", 0.8 / heavy, 0.5, 1.7, 0.6)
    s.cloth(0.24, 0.45, 0.45).rattle(0.36, 0.18, 3, 1.5, 0.14)
    s.slide(0.49, 0.14, 0.75, 700, 4200).hit(0.565, "in", 0.7 / heavy, 1.0, 1.4, 0.9).hit(0.60, "tap", 0.95 / heavy, 0.55, 1.6, 0.8)
    if handle:
        s.cloth(0.66, 0.2, 0.3).slide(0.755, 0.1, 0.9, 1300, 6500).hit(0.80, "pulled", 1.0, 0.75).put(0.81, spring(s.rng, 0.1, 1700), 0.2).hit(0.885, "home", 0.84, 1.0, 1.0, 0.8)
    else:
        s.cloth(0.68, 0.2, 0.3).hit(0.83, "slide-catch", 1.5, 0.4, 1.0, 0.1).slide(0.835, 0.04, 0.7, 1500, 7000).hit(0.86, "home", 0.9, 1.0, 1.0, 0.6)


def shells(s, count, first, last, end):
    for i in range(count):
        at = first + (last - first) * i / max(count - 1, 1) + s.rng.uniform(-0.006, 0.006)
        s.hit(at, "shell", 1.25, 0.35, 1.8, 0.4).slide(at + 0.01, 0.09, 0.65, 800, 4600).hit(at + 0.03 + 0.03 / s.seconds, "gate", 1.6, 0.6, 1.0, 0.3)
    end(s)


def belt(s, cover=0.08):
    s.cloth(0.01).hit(cover, "latch", 1.6, 0.5).hit(cover + 0.05, "cover-open", 0.7, 0.8, 0.9, 0.7)
    s.slide(0.20, 0.2, 0.6, 600, 3500).hit(0.24, "box-off", 0.5, 0.7, 1.7, 1.0).cloth(0.29, 0.5, 0.45)
    s.hit(0.43, "box-on", 0.46, 0.95, 1.6, 1.1).rattle(0.50, 0.9, 16, 1.9, 0.38).hit(0.645, "belt-in", 1.2, 0.5, 1.3)
    s.hit(0.72, "cover-shut", 0.55, 1.1, 1.1, 1.1).slide(0.83, 0.14, 0.9, 900, 5200).hit(0.865, "pulled", 0.8, 0.85).hit(0.93, "home", 0.66, 1.0, 1.0, 0.9)


def reload(name, seconds, metal):
    s = Steps(name, seconds, metal)
    pump = lambda x: x.slide(0.87, 0.07, 0.9, 900, 5000).hit(0.895, "back", 0.7, 0.9, 1.0, 0.8).slide(0.92, 0.06, 0.8, 900, 5000).hit(0.95, "home", 0.8, 1.0, 1.0, 0.8)
    if name == "pistol_revolver":
        s.hit(0.06, "open", 1.2, 0.7).rattle(0.17, 0.25, 6, 1.9, 0.45).slide(0.16, 0.07, 0.6).put(0.24, case_falls(s.rng), 0.35).put(0.28, case_falls(s.rng, 1.05), 0.3)
        s.cloth(0.33, 0.4, 0.45).slide(0.52, 0.12, 0.6).hit(0.57, "loader", 0.9, 0.7, 1.5, 0.6).hit(0.65, "release", 1.8, 0.4).hit(0.83, "close", 0.85, 1.0, 1.0, 0.8).rattle(0.86, 0.14, 6, 1.7, 0.2)
    elif name == "pistol_dual":
        for start in (0.0, 0.5):
            s.cloth(start + 0.01, 0.25).hit(start + 0.05, "catch", 1.7, 0.45, 1.0, 0.1).slide(start + 0.055, 0.1, 0.6, 700, 4200)
            s.slide(start + 0.24, 0.1, 0.7, 700, 4200).hit(start + 0.27, "in", 0.75, 0.95, 1.4, 0.8).hit(start + 0.40, "home", 0.95, 0.9, 1.0, 0.6)
    elif name.startswith("pistol"):
        magazine(s, handle=False)
    elif name == "shotgun_pump":
        shells(s, 6, 0.06, 0.74, pump)
    elif name == "shotgun_semi":
        shells(s, 6, 0.06, 0.74, lambda x: x.slide(0.87, 0.07, 0.9).hit(0.90, "pulled", 0.8, 0.7).hit(0.945, "home", 0.7, 1.0, 1.0, 0.8))
    elif name == "shotgun_sawed":
        s.hit(0.06, "lever", 1.3, 0.6).hit(0.13, "open", 0.6, 1.0, 1.1, 1.0).slide(0.22, 0.09, 0.6).put(0.29, case_falls(s.rng, 1.9), 0.4).put(0.33, case_falls(s.rng, 2.0), 0.4)
        s.cloth(0.33, 0.3, 0.45).slide(0.50, 0.09, 0.7).hit(0.54, "shell", 1.0, 0.7, 1.7, 0.6).slide(0.64, 0.09, 0.7).hit(0.68, "shell", 1.04, 0.7, 1.7, 0.6).hit(0.88, "shut", 0.55, 1.15, 0.9, 1.1)
    elif name == "sniper_lever":
        shells(s, 7, 0.05, 0.74, lambda x: x.hit(0.86, "lever-open", 0.8, 0.8).slide(0.87, 0.08, 0.7).hit(0.935, "lever-close", 0.68, 1.0, 1.0, 0.8))
    elif name in ("sniper_light", "sniper_heavy"):
        s.hit(0.03, "lift", 1.15, 0.6).slide(0.045, 0.12, 0.8).hit(0.09, "stop", 0.8, 0.8).cloth(0.12)
        s.hit(0.19, "catch", 1.7, 0.45, 1.0, 0.1).slide(0.20, 0.14, 0.7, 700, 4200).cloth(0.30, 0.5, 0.45).slide(0.53, 0.14, 0.75, 700, 4200).hit(0.585, "in", 0.62, 1.0, 1.4, 1.0)
        s.cloth(0.66, 0.2, 0.3).slide(0.80, 0.13, 0.9).hit(0.86, "home", 0.75, 0.9).hit(0.92, "lock", 0.7, 1.0, 0.9, 0.8)
    elif name == "mg_heavy":
        belt(s)
        s.put(0.955, whine(0.3, 0.05, 0.25)[:int(0.28 * RATE)], 0.35)
    elif name.startswith("mg"):
        belt(s)
    elif name == "grenade_launcher":
        s.hit(0.04, "open", 0.8, 0.9, 1.1, 1.0)
        shells(s, 6, 0.12, 0.76, lambda x: x.hit(0.87, "shut", 0.6, 1.1, 1.0, 1.1).rattle(0.90, 0.25, 6, 1.6, 0.35))
    elif name == "flamethrower":
        t = np.arange(int(0.6 * RATE)) / RATE
        hiss = unit(high(s.rng.standard_normal(len(t)), 2500)) * np.minimum(1, t / 0.01) * np.exp(-t / 0.13)
        s.hit(0.05, "valve", 1.4, 0.5).put(0.07, hiss, 0.35).hit(0.20, "unhook", 0.6, 0.8, 1.2, 1.0).cloth(0.25, 0.7, 0.5).hit(0.50, "tank", 0.33, 1.0, 1.1, 1.3)
        for i in range(4):
            s.slide(0.60 + i * 0.05, 0.14, 0.6, 900, 4500).hit(0.625 + i * 0.05, f"thread{i % 2}", 1.7, 0.25)
        s.hit(0.84, "valve", 1.3, 0.6).put(0.85, hiss[:int(0.35 * RATE)] * np.linspace(1, 0, int(0.35 * RATE)), 0.25).hit(0.95, "spark", 2.3, 0.45)
    elif name == "crossbow":
        s.cloth(0.02, 0.25)
        for i in range(9):
            s.hit(0.13 + i * 0.042, f"ratchet{i % 2}", 1.5 + i * 0.02, 0.4 + i * 0.02, 1.2, 0.3)
        s.slide(0.13, 0.62, 0.35, 250, 1600, 45).hit(0.54, "latch", 1.0, 1.0, 1.2, 0.8).cloth(0.60, 0.25).slide(0.76, 0.12, 0.6, 900, 4500).hit(0.86, "bolt-in", 1.4, 0.6, 1.8, 0.4)
    elif name == "taser":
        s.cloth(0.03).hit(0.12, "catch", 1.4, 0.6, 1.5, 0.2).slide(0.14, 0.1, 0.6).cloth(0.28, 0.6, 0.45).slide(0.57, 0.12, 0.6).hit(0.62, "cartridge", 1.0, 1.0, 1.7, 0.6)
        t = np.arange(int(0.5 * RATE)) / RATE
        s.put(0.76, np.sin(2 * np.pi * (1500 * t + 2600 * t * t)) * np.minimum(1, t * 20) * np.minimum(1, (0.5 - t) * 12), 0.10).hit(0.95, "ready", 1.8, 0.4)
    else:
        magazine(s, heavy={"smg_large": 1.35, "shotgun_auto": 1.35, "rifle_heavy": 1.15, "sniper_auto": 1.1, "sniper_auto_b": 1.2}.get(name, 1.0))
    return s.done(0.33)


def dry_click(gun, name):
    rng = random(name, "dry")
    result = silence(0.12)
    add(result, strike(f"{name}-hammer", gun.metal * 1.5, 0.08, rng, 1.2, 0.35), 0.004)
    add(result, spring(rng, 0.06, 2600), 0.006, 0.12)
    return finish(result, 0.26, 0.03)


def whine(up, steady, down):
    """Electric motor with gear and turning barrels. The pitch follows the speed."""
    t = np.arange(int((up + steady + down) * RATE)) / RATE
    rng = random("motor")
    speed = np.where(t < up, np.minimum(1, t / max(up, 0.001)) ** 0.7, 1.0)
    if down:
        speed = np.where(t > up + steady, np.exp(-(t - up - steady) / (down * 0.36)), speed)
    phase = 2 * np.pi * np.cumsum(speed) / RATE
    result = 0.30 * np.sin(phase * 466) + 0.22 * np.sin(phase * 932 + 0.3) + 0.16 * np.sin(phase * 1398) + 0.10 * np.sin(phase * 2330 + 1) + 0.07 * np.sin(phase * 3728)
    # 23 barrels pass per second.
    result *= 1 + 0.25 * np.sin(phase * 23.3)
    result += 0.20 * unit(band(rng.standard_normal(len(t)), 500, 4500)) * speed ** 2 * (1 + 0.5 * np.sin(phase * 23.3))
    return result * np.minimum(1, speed * 1.6) * np.minimum(1, t / 0.02)


# ---------------------------------------------------------------- the world

def explosion(take):
    gun = Gun(pulse=0.0052, bright=1.3, body=50, weight=0.75, hold=0.12, level=0.92, drive=3.8, place=0.9, tail=2.3, seconds=3.0)
    rng = random("explosion", take)
    dry = blast(gun, rng)
    result = silence(gun.seconds)
    add(result, dry)
    result += signal.fftconvolve(dry[:int(0.25 * RATE)], surroundings(gun.seconds, gun.tail, rng, FAR_WALLS))[:len(result)]
    result = saturate(result / np.abs(result).max(), gun.drive)
    # Earth and splinters come down again.
    for _ in range(46):
        at = 0.25 + rng.gamma(2.2, 0.28)
        grain = band(rng.standard_normal(900), rng.uniform(700, 2500), rng.uniform(3000, 9000)) * np.exp(-np.arange(900) / rng.uniform(40, 220))
        add(result, grain, at, 0.05 * rng.uniform(0.2, 1) * np.exp(-at * 0.7))
    return finish(result, gun.level, 0.9)


def flash_bang():
    gun = Gun(pulse=0.0011, bright=2.0, body=120, weight=0.45, hold=0.03, level=0.92, drive=4.5, place=0.9, tail=1.2, seconds=1.7)
    result = shot(gun, "flash", 0)
    t = np.arange(len(result)) / RATE
    ring = np.sin(2 * np.pi * 3650 * t) + 0.5 * np.sin(2 * np.pi * 5210 * t)
    return finish(result + 0.028 * ring * np.minimum(1, t / 0.05) * np.exp(-t / 0.5), gun.level, 0.4)


def smoke():
    rng = random("smoke")
    t = np.arange(int(2.4 * RATE)) / RATE
    hiss = unit(band(rng.standard_normal(len(t)), 1400, 7500)) + 0.4 * unit(band(rng.standard_normal(len(t)), 200, 900))
    result = 0.35 * hiss * np.minimum(1, t / 0.05) * np.exp(-t / 0.9) * (1 + 0.15 * unit(low(rng.standard_normal(len(t)), 12, 1)))
    add(result, strike("smoke-cap", 900, 0.12, rng, 1.6, 1.2), 0, 0.9)
    return finish(result, 0.42, 0.7)


def fire():
    """Two seconds that fit to themselves, for as long as it burns."""
    rng = random("fire")
    count, over = 2 * RATE, RATE // 4
    total = count + over
    roar = 0.55 * unit(band(rng.standard_normal(total), 60, 380)) + 0.18 * unit(band(rng.standard_normal(total), 700, 3500))
    result = roar * np.clip(1 + 0.4 * unit(low(rng.standard_normal(total), 7, 1)), 0.3, 2)
    for _ in range(55):
        grain = high(rng.standard_normal(500), 1500) * np.exp(-np.arange(500) / rng.uniform(12, 70))
        add(result, grain, rng.uniform(0, total / RATE - 0.02), rng.uniform(0.2, 1.1))
    blend = np.linspace(0, 1, over)
    result[:over] = result[:over] * np.sqrt(blend) + result[count:] * np.sqrt(1 - blend)
    result = result[:count]
    return result / np.abs(result).max() * 0.5


def impact(take):
    """A bullet hits concrete: a short crack, dust and crumbs."""
    rng = random("impact", take)
    result = silence(0.32)
    t = np.arange(len(result)) / RATE
    result += unit(band(rng.standard_normal(len(t)), 900, 7000)) * np.exp(-t / 0.0035) + 0.7 * np.sin(2 * np.pi * rng.uniform(230, 330) * t) * np.exp(-t / 0.010)
    result += 0.10 * unit(band(rng.standard_normal(len(t)), 500, 5000)) * np.exp(-t / 0.05)
    for _ in range(9):
        grain = band(rng.standard_normal(260), 2500, 9500) * np.exp(-np.arange(260) / rng.uniform(15, 50))
        add(result, grain, 0.03 + rng.gamma(1.6, 0.045), rng.uniform(0.05, 0.3))
    return finish(saturate(result / np.abs(result).max(), 1.8), 0.62, 0.1)


def step(take):
    """Boot on concrete: heel, sole, a little grit."""
    rng = random("step", take)
    result = silence(0.21)
    t = np.arange(len(result)) / RATE
    roll = rng.uniform(0.055, 0.075)
    for at, gain, pitch in ((0.0, 1.0, rng.uniform(92, 115)), (roll, 0.5, rng.uniform(140, 175))):
        since = np.maximum(t - at, 0)
        result += gain * (t >= at) * (np.sin(2 * np.pi * pitch * since) * np.exp(-since / 0.012) * 0.6 + 1.15 * unit(band(rng.standard_normal(len(t)), 380, 2300)) * np.exp(-since / 0.009))
    add(result, slip(rng, 0.09, 1500, 6500, 300), roll * 0.5, 0.6)
    # Same loudness as the other grounds in world_sounds.py. Deep thumps alone would be lost on small speakers.
    result = finish(result * np.minimum(1, t / 0.0008), 0.9, 0.06)
    return result * min(10 ** ((-21 - loudness(result)) / 20), CEILING / np.abs(result).max())


# ---------------------------------------------------------------- files

class Writer:
    def __init__(self, folder):
        self.folder = folder
        os.makedirs(os.path.join(folder, "weapons"), exist_ok=True)

    def wav(self, name, data):
        with wave.open(os.path.join(self.folder, f"{name}.wav"), "wb") as file:
            file.setnchannels(1)
            file.setsampwidth(2)
            file.setframerate(RATE)
            file.writeframes((data * 32767).astype("<i2").tobytes())

    def ogg(self, name, data, quality):
        # Without random numbers in the header, so the same sound gives the same file.
        subprocess.run(
            ["ffmpeg", "-v", "error", "-y", "-f", "f32le", "-ar", str(RATE), "-ac", "1", "-i", "-", "-map_metadata", "-1", "-c:a", "libvorbis", "-q:a", str(quality),
             "-flags", "+bitexact", "-fflags", "+bitexact", os.path.join(self.folder, f"{name}.ogg")],
            input=data.astype("<f4").tobytes(), check=True)


def weapon_sounds(name, seconds):
    """All sounds of one weapon by the name of the event. Lists are takes of the same sound."""
    takes = range(1, TAKES + 1)
    result = {}
    if name in weapon_recordings.MIXES and weapon_recordings.has_library():
        result["shot"] = [weapon_recordings.recorded_shot(name, take) for take in takes]
        if weapon_recordings.MIXES[name].far:
            result["shot_far"] = weapon_recordings.recorded_far_shot(name)
        result["dry"] = weapon_recordings.recorded_dry(name)
    elif name in GUNS or name == "grenade_launcher":
        gun = GUNS.get(name, LAUNCHER)
        result["shot"] = [shot(gun, name, take) for take in takes]
        if not gun.muffled or name == "grenade_launcher":
            result["shot_far"] = far_shot(gun, name)
        result["dry"] = dry_click(gun, name)
    elif name.startswith("grenade"):
        result["shot"] = [finish(throw(name, take), 0.42, 0.1) for take in takes]
    else:
        create, level = {
            "knife": (lambda take: swing(take, "knife", 0.17, 3400, 1.5, 0.05, 4200), 0.46),
            # Nothing to be afraid of: a soft puff and a little ringing of cutlery
            "butter_knife": (lambda take: swing(take, "butter_knife", 0.13, 1900, 1.9, 0.02, 2600), 0.27),
            "throwing_knife": (lambda take: swing(take, "throwing_knife", 0.2, 2700, 1.35, 0.06, 5200), 0.44),
            "machete": (lambda take: swing(take, "machete", 0.25, 2300, 1.6, 0.10, 3000), 0.50),
            "crowbar": (lambda take: swing(take, "crowbar", 0.22, 950, 1.35, 0.35), 0.52),
            "axe": (lambda take: swing(take, "axe", 0.36, 700, 1.8, 0.7), 0.60),
            "taser": (taser, 0.52),
            "crossbow": (crossbow, 0.50),
            "flamethrower": (flame, 0.50),
        }[name]
        result["shot"] = [finish(create(take), level, 0.06) for take in takes]
        if seconds:
            result["dry"] = dry_click(replace(PISTOL, metal=2000), name)
    if name == "mg_heavy":
        # Long enough for the whole belt.
        result["spin_up"] = finish(whine(0.75, 9.2, 0), 0.30, 0.4)
        result["spin_down"] = finish(whine(0, 0.05, 1.3), 0.30, 0.3)
    if seconds:
        result["reload"] = reload(name, seconds, GUNS[name].metal if name in GUNS else 1700)
    return result


def main():
    base, wanted = sys.argv[1], sys.argv[2:]
    writer = Writer(os.path.join(base, "assets", "sounds"))
    for file in sorted(os.listdir(os.path.join(base, "weapons"))):
        name = file[:-len(".json")]
        if wanted and not any(part in name for part in wanted):
            continue
        with open(os.path.join(base, "weapons", file), encoding="utf-8") as text:
            weapon = json.load(text)
        for event, data in weapon_sounds(name, weapon.get("reloadSeconds", 0)).items():
            for number, take in enumerate(data if isinstance(data, list) else [data], 1):
                writer.ogg(f"weapons/{name}_{event}{f'_{number}' if isinstance(data, list) else ''}", take, 7 if event == "shot" else 5)
        print(name, flush=True)
    if not wanted or "falling" in wanted:
        # What weapons lose: empty cases, shells of shotguns, magazines
        for take in (1, 2, 3):
            writer.wav(f"case_{take}", finish(case_falls(random("case", take), 0.9 + 0.12 * take), 0.5, 0.08))
        for take in (1, 2):
            rng = random("case_shell", take)
            writer.wav(f"case_shell_{take}", finish(low(case_falls(rng, 2.3 + 0.2 * take), 5200) + 0.4 * low(case_falls(rng, 7), 900), 0.45, 0.1))
            rng = random("magazine_falls", take)
            fall = silence(0.5)
            for at, gain in ((0.0, 1.0), (0.11 + 0.02 * take, 0.5), (0.2 + 0.02 * take, 0.24), (0.25 + 0.03 * take, 0.12)):
                add(fall, strike(f"falling-magazine{take}", 620 + 90 * take, 0.12, rng, 1.7, 1.2), at, gain)
            writer.wav(f"magazine_falls_{take}", finish(fall, 0.55, 0.1))
        print("falling", flush=True)
    if not wanted or "world" in wanted:
        # The first one keeps its old name, mods may use it.
        for take in (1, 2, 3):
            writer.wav("explosion" if take == 1 else f"explosion_{take}", explosion(take))
        writer.wav("flash", flash_bang())
        writer.wav("smoke", smoke())
        writer.wav("fire", fire())
        for take in range(1, 5):
            writer.wav(f"impact_{take}", impact(take))
        for take in range(1, 7):
            writer.wav(f"step_{take}", step(take))
        print("world", flush=True)


if __name__ == "__main__":
    main()
