"""Cuts shots and moving parts out of recordings of real firearms and mixes them for the weapons of the game.

The recordings are the "Free Firearm Sound Library" by Ben Jaszczak (CC0, mirror: github.com/buddingmonkey/FreeFirearmsSFXLibrary).
They are far too large for this repository. SUBNETZERO_RECORDINGS has to point to a copy of them.
Tracks have a letter for the weapon and a number, for example "X_39". This script uses only these names.

A shot in the game consists of
  near     microphone next to the muzzle: the crack itself, nearly without surroundings
  room     microphone some metres in front or behind: answer of ground and trees, which gives a shot its size
  parts    bolt, pump or lever of a real weapon, where one hears it
The voice of a weapon comes from its recording. Pitch and filters only move it towards the size of the weapon in the game.
"""
import functools
import glob
import os
import warnings
from dataclasses import dataclass

import numpy as np
from scipy import signal
from scipy.io import wavfile

RATE = 44100
LIBRARY = os.environ.get("SUBNETZERO_RECORDINGS", "")
BEFORE = 0.0015
ANSWER = 0.135


@dataclass(frozen=True)
class Mix:
    near: tuple                 # tracks of the crack, all shots in them are used
    room: tuple                 # tracks of the surroundings
    far: tuple                  # tracks from a long way off
    action: tuple = ()          # (track, start in the recording after its first noise, delay after the shot, gain)
    second: tuple = ()          # another recording under the first one, for calibres nobody recorded
    pitch: float = 1.0          # below 1: larger and slower
    under: float = 0.5          # strength of the second recording
    space: float = 0.9          # strength of the surroundings
    dense: float = 0.78         # 1 keeps the recording. Below, quiet moments come up, as in every produced recording of a shot.
    drive: float = 6.0          # a real shot is one short peak. The ear and every recorder flatten it.
    tail: float = 0.30          # seconds until the end has fallen by 20 dB more than in the recording
    seconds: float = 1.0
    level: float = 0.88
    loud: float = -11.0
    low: float = 5              # dB more below 170 Hz. The microphones stood in the open, where the pressure on the chest is missing.
    weight: float = 0.5         # the same shot an octave lower, only below 170 Hz
    colour: tuple = ()          # (frequency, gain in dB, quality), a small correction only


def has_library():
    return bool(LIBRARY) and os.path.isdir(os.path.join(LIBRARY, "Master Tracks"))


@functools.lru_cache(maxsize=None)
def track(name):
    """The better one of both channels. A sum of two microphones would cancel some frequencies."""
    path = glob.glob(os.path.join(glob.escape(LIBRARY), "Master Tracks", "*", f"{name}.wav"))[0]
    with warnings.catch_warnings():
        warnings.simplefilter("ignore")
        rate, data = wavfile.read(path)
    data = data.astype(np.float64)
    if data.ndim > 1:
        data = data[:, np.argmax([np.sum(data[:, i] ** 2) for i in range(data.shape[1])])]
    data = signal.resample_poly(data, RATE // 300, rate // 300)
    data = signal.sosfilt(signal.butter(2, 32, "high", fs=RATE, output="sos"), data)
    return data / np.abs(data).max()


def envelope(data, seconds=0.001):
    count = max(1, int(seconds * RATE))
    return np.sqrt(np.convolve(data ** 2, np.ones(count) / count, "same"))


@functools.lru_cache(maxsize=None)
def shots_of(name, threshold=0.35, gap=1.2):
    """Starts of single shots with enough silence behind them."""
    level = envelope(track(name))
    loud = np.nonzero(level > threshold * level.max())[0]
    starts, last = [], -RATE * 10
    for i in loud:
        if i - last > 0.25 * RATE:
            starts.append(i)
        last = max(last, i) if i - last <= 0.25 * RATE else i
    return [start for k, start in enumerate(starts) if (k + 1 == len(starts) or starts[k + 1] - start > gap * RATE) and start + 0.5 * RATE < len(track(name))]


def onset(data, around, reach=0.012):
    """The first sample that belongs to the shot."""
    first = max(0, around - int(reach * RATE))
    part = np.abs(data[first:around + int(reach * RATE)])
    return first + int(np.nonzero(part > 0.12 * part.max())[0][0])


def cut(name, number, seconds):
    data = track(name)
    starts = shots_of(name)
    begin = onset(data, starts[number % len(starts)]) - int(BEFORE * RATE)
    result = np.zeros(int(seconds * RATE))
    part = data[max(begin, 0):begin + len(result)]
    result[:len(part)] = part
    # No second noise at the end, only the way into silence.
    fade = min(len(part), int(0.25 * RATE))
    result[len(part) - fade:len(part)] *= np.linspace(1, 0, fade) ** 2
    return result / np.abs(result).max()


def all_shots(names):
    return [(name, i) for i in range(6) for name in names if i < len(shots_of(name))]


def change_pitch(data, pitch):
    if abs(pitch - 1) < 0.005:
        return data
    down = 200
    return signal.resample_poly(data, round(down / pitch), down)


def fit(data, count):
    return data[:count] if len(data) >= count else np.pad(data, (0, count - len(data)))


def clip(name, at=None, before=0.10, after=0.22, number=0):
    """One noise of a moving part with its loudest moment at the returned index."""
    data = track(name)
    if at is None:
        level = envelope(data, 0.004)
        peaks, _ = signal.find_peaks(level, height=0.3 * level.max(), distance=int(0.2 * RATE))
        peaks = sorted(peaks) or [int(np.argmax(level))]
        at = peaks[number % len(peaks)]
    first, last = max(0, at - int(before * RATE)), min(len(data), at + int(after * RATE))
    part = data[first:last].copy()
    rise, fall = min(int(0.02 * RATE), at - first), int(0.08 * RATE)
    if rise > 0:
        part[:rise] *= np.linspace(0, 1, rise)
    part[-fall:] *= np.linspace(1, 0, fall) ** 1.5
    return part / np.abs(part).max(), at - first


# ---------------------------------------------------------------- shots

NINE = Mix(near=("X_39", "X_41"), room=("X_38", "X_40"), far=("X_31", "X_33"), seconds=0.95, level=0.80, loud=-12.5, space=0.8)
SMALL = Mix(near=("F_46", "F_47"), room=("F_44", "F_45"), far=("F_42", "F_43"), seconds=0.9, level=0.80, loud=-12.5, space=0.8)
TUBE = Mix(near=("G_25", "G_31"), room=("G_26", "G_32"), far=("G_13", "G_19"), seconds=0.75, level=0.78, loud=-13, space=0.7, tail=0.20)
DRUM = Mix(near=("P_24", "P_30"), room=("P_25", "P_31"), far=("P_12", "P_14"), seconds=0.70, level=0.78, loud=-13, space=0.65, tail=0.18)
LIGHT = Mix(near=("D_31", "D_32"), room=("D_27", "D_29"), far=("D_25", "D_26"), seconds=0.95, level=0.88, loud=-11, space=0.8, tail=0.24)
HEAVY = Mix(near=("C_25", "C_28"), room=("C_39", "C_42"), far=("C_17", "C_23", "C_24"), seconds=0.95, level=0.89, loud=-11, space=0.8, tail=0.24)
CARBINE = Mix(near=("U_12", "U_14"), room=("U_13", "U_15"), far=("U_16", "U_18"), seconds=0.95, level=0.88, loud=-11, space=0.8, tail=0.24)
LONG = Mix(near=("W_27", "W_29"), room=("W_26", "W_28"), far=("W_23", "W_25"), seconds=2.0, level=0.91, loud=-9.5, space=1.1, tail=0.9, drive=6.5)
SHELL = Mix(near=("O_19", "O_21"), room=("O_18", "O_20"), far=("O_15", "O_17"), seconds=1.4, level=0.91, loud=-9.5, space=1.0, tail=0.5, drive=6.5)


def like(mix, **changes):
    from dataclasses import replace
    return replace(mix, **changes)


MIXES = {
    "pistol_standard": like(NINE, weight=0.35, colour=((1000, 4, 1.0), (4500, -4, 0.8))),
    "pistol_burst": like(SMALL, near=("R_32", "R_34", "R_35"), second=("X_39", "X_41"), under=0.7, pitch=0.95, tail=0.14, seconds=0.6, space=0.6, weight=0.15, colour=((3400, 8, 0.9), (500, -5, 0.8))),
    "pistol_dual": like(NINE, near=("A_41", "A_42"), room=("A_35", "A_36"), far=("A_39", "A_40"), pitch=1.05, weight=0.55, colour=((420, 5, 0.9), (2600, -4, 0.8))),
    "pistol_auto": like(SMALL, pitch=1.06, tail=0.14, seconds=0.6, space=0.6, weight=0.2, colour=((1400, 8, 1.1), (5000, -6, 0.7))),
    "pistol_revolver": like(NINE, near=("V_25", "V_27"), room=("V_24", "V_26"), far=("V_21", "V_23"), second=("L_21", "L_23"), under=0.6, pitch=0.86, seconds=1.6, tail=0.6, space=1.1, level=0.90, loud=-10, drive=7, low=7, weight=1.0, colour=((2400, 5, 0.9), (600, -5, 0.8))),
    "pistol_silenced": Mix(near=("X_43", "X_45"), room=("X_42", "X_44"), far=(), seconds=0.55, level=0.50, loud=-22, space=0.3, drive=2.2, tail=0.12, weight=0, colour=((4200, 5, 0.8), (400, -6, 0.8))),
    "smg_compact": like(TUBE, second=("X_39", "X_41"), under=0.5, pitch=1.12, action=("C_1", 0.04, 0.16), weight=0.3, colour=((1700, 9, 1.4), (450, -5, 0.8), (6000, -4, 0.8))),
    "smg_cheap": like(TUBE, pitch=0.86, low=7, tail=0.16, action=("G_3", 0.05, 0.30), weight=0.75, colour=((620, 9, 1.3), (3500, -5, 0.7))),
    "smg_fast": like(DRUM, pitch=1.18, seconds=0.55, tail=0.11, space=0.5, weight=0.1, colour=((6500, 6, 0.7), (500, -6, 0.7))),
    "smg_large": like(DRUM, pitch=0.92, low=7, action=("P_1", 0.05, 0.22), weight=0.55, colour=((900, 8, 1.1), (250, -6, 0.9), (5000, -5, 0.7))),
    "smg_piercing": like(TUBE, near=("Q_30", "Q_32"), room=("Q_29", "Q_31"), far=("Q_22", "Q_24"), second=("D_31", "D_32"), under=0.6, pitch=1.10, action=("Q_10", 0.04, 0.14), weight=0.2),
    "smg_silenced": Mix(near=("Q_34",), room=("Q_33",), far=(), second=("X_43", "X_45"), under=0.6, pitch=0.90, action=("G_3", 0.02, 0.35), seconds=0.45, level=0.48, loud=-23, space=0.25, drive=2.2, tail=0.09, weight=0),
    "rifle_allround": like(LIGHT, action=("D_13", 0.05, 0.10), weight=0.6, colour=((1900, 5, 0.9), (600, -5, 0.8))),
    "rifle_budget": like(HEAVY, pitch=1.08, action=("C_1", 0.055, 0.20), weight=0.45, colour=((1150, 7, 1.0), (300, -5, 0.9), (5000, -3, 0.8))),
    "rifle_budget_b": like(LIGHT, near=("T_25", "T_27"), room=("T_24", "T_26"), far=("T_17", "T_19"), pitch=1.14, tail=0.16, seconds=0.75, space=0.6, action=("D_12", 0.045, 0.12), weight=0.3, colour=((4500, 8, 0.8), (500, -5, 0.8))),
    "rifle_burst": like(CARBINE, pitch=1.05, tail=0.16, seconds=0.7, space=0.55, weight=0.6, colour=((480, 6, 0.9), (2400, 4, 1.2), (6000, -6, 0.7))),
    "rifle_heavy": like(HEAVY, pitch=0.93, low=8, tail=0.30, seconds=1.05, action=("C_1", 0.065, 0.14), weight=1.0, colour=((320, 5, 0.9), (2500, -4, 0.7))),
    "rifle_scoped": like(LIGHT, near=("L_21", "L_23"), room=("L_20", "L_22"), far=("L_17", "L_19"), second=("D_31", "D_32"), under=0.8, pitch=1.06, space=1.1, tail=0.45, seconds=1.2, weight=0.45, colour=((3000, 7, 0.8), (400, -4, 0.8))),
    "rifle_silenced": Mix(near=("T_29", "T_31"), room=("T_28", "T_30"), far=(), seconds=0.6, level=0.52, loud=-21, space=0.35, drive=2.4, tail=0.13, low=7, action=("D_12", 0.05, 0.18), weight=0.12, colour=((700, 7, 0.8), (6000, -9, 0.6))),
    "sniper_light": like(LONG, weight=0.6, colour=((3800, 7, 0.7), (450, -5, 0.8))),
    "sniper_lever": like(LONG, near=("I_20", "I_22"), room=("I_19", "I_21"), far=("I_16", "I_18"), seconds=1.5, tail=0.55, space=0.9, weight=0.7, colour=((550, 6, 0.9), (3800, -6, 0.7))),
    "sniper_auto": like(LONG, near=("M_19", "M_21"), room=("M_20", "M_22"), far=("M_23", "M_25"), pitch=1.05, seconds=1.2, tail=0.40, space=0.8, loud=-10, action=("C_1", 0.07, 0.12), weight=0.9, colour=((1500, 5, 1.0), (450, -6, 0.8))),
    "sniper_auto_b": like(LONG, near=("B_23", "B_24"), room=("B_17", "B_18"), far=("B_21", "B_22"), pitch=0.97, seconds=1.5, tail=0.55, loud=-10, action=("D_13", 0.08, 0.14), weight=0.8, colour=((1100, 9, 1.2), (250, -6, 0.8))),
    "sniper_heavy": like(LONG, near=("E_22", "E_25"), room=("E_20", "E_23"), far=("E_17", "E_19"), second=("W_27", "W_29"), under=0.8, pitch=0.74, seconds=2.8, tail=1.4, space=1.3, low=9, level=0.92, drive=8, weight=1.4),
    "mg_light": like(CARBINE, near=("C_28", "C_25"), second=("D_31", "D_32"), under=0.8, pitch=1.02, seconds=0.8, tail=0.18, space=0.6, action=("P_1", 0.045, 0.22), weight=0.4, colour=((2700, 8, 1.0), (350, -4, 0.8))),
    "mg_medium": like(HEAVY, near=("M_21", "M_19"), room=("M_22", "M_20"), far=("M_25", "M_23"), pitch=0.90, seconds=1.0, tail=0.26, loud=-10.5, drive=7.5, low=8, action=("G_3", 0.06, 0.18), weight=1.1, colour=((1700, 7, 1.0), (400, -5, 0.8))),
    "mg_heavy": like(LIGHT, near=("D_32", "D_31"), second=("U_12", "U_14"), under=0.7, pitch=1.10, seconds=0.45, tail=0.08, space=0.4, drive=8, weight=0.6, colour=((520, 6, 0.9), (2200, -4, 0.8))),
    "shotgun_pump": like(SHELL, weight=0.9, colour=((1300, 5, 0.9), (350, -4, 0.8))),
    "shotgun_semi": like(SHELL, near=("K_20", "K_22"), room=("K_19", "K_21"), far=("K_16", "K_18"), pitch=0.96, seconds=1.2, tail=0.40, action=("C_1", 0.075, 0.12), weight=1.1, colour=((300, 7, 0.8), (2600, -9, 0.6))),
    "shotgun_auto": like(SHELL, near=("H_19", "H_21"), room=("H_18", "H_20"), far=("H_15", "H_17"), pitch=1.06, seconds=0.9, tail=0.22, space=0.7, loud=-10.5, action=("G_3", 0.085, 0.16), weight=0.7, colour=((240, 5, 0.8), (1900, 7, 0.9), (700, -6, 0.9))),
    "shotgun_sawed": like(SHELL, near=("N_28", "N_30"), room=("N_27", "N_29"), far=("N_24", "N_26"), pitch=0.88, seconds=1.7, tail=0.7, space=1.3, low=8, drive=8, weight=1.2, colour=((5500, 9, 0.6), (900, -6, 0.8))),
}

# Weapons whose hand has to work after each shot: (track, seconds after the shot, gain). The times fit to the movements in ViewModel.cs.
WORK = {
    "shotgun_pump": (("O_4", 0.325, 0.20), ("O_5", 0.51, 0.22)),
    "sniper_lever": (("I_2", 0.215, 0.17), ("I_4", 0.41, 0.19)),
    "sniper_light": (("W_6", 0.38, 0.12), ("W_9", 0.55, 0.16), ("W_12", 0.72, 0.15), ("W_6", 0.80, 0.14)),
    "sniper_heavy": (("M_2", 0.55, 0.13), ("M_4", 0.72, 0.17), ("M_6", 0.89, 0.16), ("M_7", 0.97, 0.15)),
}


def lower(data, seconds, total):
    """Lets the end fade earlier, so that fast weapons stay clear. 20 dB per given time on top of the recording."""
    t = np.maximum(np.arange(len(data)) / RATE - 0.06, 0)
    result = data * 10 ** (-t / seconds)
    fade = int(0.3 * total * RATE)
    result[-fade:] *= 0.5 + 0.5 * np.cos(np.linspace(0, np.pi, fade))
    return result


def squeeze(data, power):
    """Halves, for example, the distance in dB between loud and quiet moments. A microphone at the muzzle hears 40 dB between the crack and the echo."""
    level = envelope(data, 0.0015)
    fall = np.exp(-1 / (0.030 * RATE))
    follow = signal.lfilter([1 - fall], [1, -fall], level)
    follow = np.maximum(level, follow)
    follow = np.convolve(follow, np.hanning(66) / np.hanning(66).sum(), "same")
    follow = np.maximum(follow / follow.max(), 0.002)
    return data * follow ** (power - 1)


def layer(names, take, mix):
    shots = all_shots(names)
    name, number = shots[(take - 1) % len(shots)]
    # With fewer recordings than takes the same shot comes back a little higher.
    again = (take - 1) // len(shots)
    return fit(change_pitch(cut(name, number, mix.seconds * mix.pitch + 0.1), mix.pitch * (1 + 0.018 * again)), int(mix.seconds * RATE))


def recorded_shot(name, take):
    from weapon_sounds import bell, finish, loudness, saturate
    mix = MIXES[name]
    t = np.arange(int(mix.seconds * RATE)) / RATE
    result = layer(mix.near, take, mix)
    if mix.second:
        result = result + mix.under * layer(mix.second, take + 1, mix)
    # The library was recorded on a field: a dry crack, a gap, and after 0.14 s the trees answer. Between houses the answer comes
    # at once. The same recorded answer therefore starts earlier, otherwise every shot would sound like two.
    result = result / np.abs(result).max() * np.minimum(1, np.exp(-(t - 0.045) / 0.03))
    # A large weapon is felt, not only heard. Small microphones lose that part.
    chest = change_pitch(result[:int(0.12 * RATE)], 0.5)
    chest = signal.sosfilt(signal.butter(3, [38, 170], "band", fs=RATE, output="sos"), chest)
    chest *= np.exp(-np.arange(len(chest)) / (0.035 * RATE))
    result[:len(chest)] += 0.7 * mix.weight * (chest / np.abs(chest).max())[:len(result)]
    answer = layer(mix.room, take, mix)[int(ANSWER / mix.pitch * RATE):]
    answer = squeeze(answer, 0.8)
    answer = answer / envelope(answer, 0.03).max() * np.minimum(1, np.arange(len(answer)) / (0.012 * RATE))
    begin = int(0.014 * RATE)
    result[begin:begin + len(answer)] += 0.075 * mix.space * answer[:len(result) - begin]
    if mix.low:
        result = result + (10 ** (mix.low / 20) - 1) * signal.sosfilt(signal.butter(1, 170, "low", fs=RATE, output="sos"), result)
    for frequency, gain, quality in mix.colour:
        result = bell(result, frequency, gain, quality)
    result = squeeze(result, mix.dense)
    result = lower(saturate(result / np.abs(result).max(), mix.drive), mix.tail, mix.seconds)
    parts = list(WORK.get(name, ()))
    if mix.action:
        parts.append(mix.action[0:1] + mix.action[1:])
    for part, at, gain in parts:
        noise, middle = clip(part, before=0.05, after=0.16)
        first = int(at * RATE) - middle
        noise = noise[max(0, -first):]
        first = max(0, first)
        noise = noise[:len(result) - first]
        result[first:first + len(noise)] += gain * noise
    result = finish(result, mix.level, 0.02)
    return result * min(1, 10 ** ((mix.loud - loudness(result)) / 20))


def recorded_far_shot(name):
    from weapon_sounds import finish, saturate
    mix = MIXES[name]
    seconds = min(3.0, mix.seconds * 1.25 + 0.6)
    track_name, number = all_shots(mix.far)[0]
    result = fit(change_pitch(cut(track_name, number, seconds * mix.pitch + 0.1), mix.pitch), int(seconds * RATE))
    # The microphone stood closer than the listener in the game. Air takes the high frequencies.
    result = signal.sosfilt(signal.butter(1, 3200, "low", fs=RATE, output="sos"), result)
    result = squeeze(result, 0.75)
    result = saturate(result / np.abs(result).max(), 2.0)
    return finish(lower(result, 1.6 if mix.seconds < 1.3 else 3.0, seconds), 0.85, 0.02)


# ---------------------------------------------------------------- moving parts

def names(letter, **parts):
    return {part.replace("_", "-"): f"{letter}_{number}" for part, number in parts.items()}


# The keys are the steps of the reloading in weapon_sounds.py.
PISTOL = names("X", catch=3, out=5, **{"in": 4}, tap=2, slide_catch=17, home=17)
PISTOL_45 = names("A", catch=3, out=5, **{"in": 4}, tap=2, slide_catch=17, home=17)
PISTOL_380 = names("F", catch=3, out=5, **{"in": 4}, tap=2, slide_catch=17, home=17)
RIFLE_A = names("D", catch=3, out=5, **{"in": 4}, tap=2, pulled=9, home=13)
RIFLE_B = names("C", catch=11, out=11, **{"in": 10}, tap=10, pulled=12, home=1)
RIFLE_C = names("Q", catch=3, out=3, **{"in": 2}, tap=2, pulled=6, home=9)
SMG_A = names("G", catch=9, out=9, **{"in": 8}, tap=8, pulled=10, home=2)
SMG_B = names("P", catch=7, out=7, **{"in": 6}, tap=6, pulled=8, home=0)
BELT = {"latch": "M_8", "cover-open": "E_1", "box-off": "C_11", "box-on": "C_10", "cover-shut": "E_2", "pulled": "G_10", "home": "C_1"}
PARTS = {
    "pistol_standard": PISTOL, "pistol_silenced": PISTOL, "pistol_burst": PISTOL_380, "pistol_auto": PISTOL_380, "pistol_dual": PISTOL_45,
    "pistol_revolver": {"open": "V_9", "loader": "V_18", "release": "V_6", "close": "V_15"},
    "smg_compact": SMG_A, "smg_cheap": SMG_A, "smg_silenced": SMG_A, "smg_fast": SMG_B, "smg_large": SMG_B, "smg_piercing": RIFLE_C,
    "rifle_allround": RIFLE_A, "rifle_budget_b": RIFLE_A, "rifle_burst": RIFLE_A, "rifle_scoped": RIFLE_A, "rifle_silenced": RIFLE_A,
    "rifle_budget": RIFLE_B, "rifle_heavy": RIFLE_B, "sniper_auto": RIFLE_B, "sniper_auto_b": RIFLE_A,
    "sniper_light": names("W", lift=6, stop=9, catch=3, **{"in": 4}, home=12, lock=6),
    "sniper_heavy": {**names("M", lift=2, stop=4, home=6, lock=7), "catch": "W_3", "in": "W_4"},
    "sniper_lever": names("I", shell=0, gate=0, lever_open=2, lever_close=4),
    "shotgun_pump": names("O", shell=3, gate=3, back=4, home=5),
    "shotgun_semi": names("K", shell=3, gate=3, pulled=4, home=5),
    "shotgun_auto": {**RIFLE_B, "catch": "N_3", "out": "N_11", "in": "N_10", "tap": "N_2"},
    "shotgun_sawed": names("N", lever=4, open=13, shell=12, shut=14),
    "mg_light": BELT, "mg_medium": BELT, "mg_heavy": BELT,
}
DRY = {
    "pistol_standard": "X_18", "pistol_silenced": "X_18", "pistol_burst": "F_23", "pistol_auto": "F_23", "pistol_dual": "A_19", "pistol_revolver": "V_5",
    "smg_compact": "G_7", "smg_cheap": "G_3", "smg_silenced": "G_7", "smg_fast": "P_5", "smg_large": "P_1", "smg_piercing": "Q_13",
    "rifle_allround": "D_16", "rifle_budget_b": "D_16", "rifle_scoped": "D_16", "rifle_silenced": "T_7", "rifle_burst": "U_6", "rifle_budget": "C_7", "rifle_heavy": "C_7",
    "sniper_light": "W_13", "sniper_heavy": "E_9", "sniper_lever": "I_8", "sniper_auto": "M_10", "sniper_auto_b": "B_9",
    "shotgun_pump": "O_8", "shotgun_semi": "K_7", "shotgun_auto": "H_8", "shotgun_sawed": "N_18", "mg_light": "C_7", "mg_medium": "G_3", "mg_heavy": "P_1",
}


def part_of(name, part, number=0):
    """The noise of one step of the reloading, or None if it is calculated."""
    source = PARTS.get(name, {}).get(part)
    if source is None or not has_library():
        return None
    pitch = MIXES[name].pitch ** 0.5
    data, middle = clip(source, number=number)
    return change_pitch(data, pitch), int(middle / pitch)


def recorded_dry(name):
    from weapon_sounds import finish
    data, middle = clip(DRY[name], before=0.012, after=0.16)
    return finish(data, 0.30, 0.04)
