"""Plays the fanfares for a captured flag on recordings of real trumpets, horns, trombones, drums and cymbals.

Usage: python fanfares.py <mods/base> <folder for the recordings> [part of a name ...]
Needs numpy, scipy and ffmpeg (libvorbis). Recordings that are not in the folder yet are loaded, about 100 MB.

The recordings are single notes of the "VSCO 2 Community Edition" by Versilian Studios and one cheering crowd, all of them
CC0 1.0. The tunes are written for the game, except "tell": that is the overture to "Guillaume Tell" by Rossini (1829).
A note is: beat, length in beats, pitch (60 is the middle C) and optionally a gain in dB.
"""
import functools
import os
import subprocess
import sys
import urllib.parse
import urllib.request
from concurrent.futures import ThreadPoolExecutor

import numpy as np
from scipy import signal

from weapon_sounds import RATE, high, loudness, low, random, saturate

ORCHESTRA = "https://raw.githubusercontent.com/sgossner/VSCO-2-CE/52ceb8232052f43e60090dbdccc6eff7d0252ac2/"
CROWD = "https://raw.githubusercontent.com/RezAIT00/rezsfx/2c8beb3a016d0521ad2eb37ee7902fe5ad49e1c9/packs/field/audio/crowd-cheer-ii-397435.ogg"
LOUDNESS = -18.5

# Pitch of every recorded note. The names in the library are an octave lower than usual.
NOTES = {
    "trumpet": ("Brass/Trumpet/sus/Sum_SHTrumpet_sus_{}_v3_rr1.wav", {57: "A2", 60: "C3", 63: "D#3", 67: "G3", 70: "A#3", 74: "D4", 77: "F4", 81: "A4", 84: "C5"}),
    "trumpet_short": ("Brass/Trumpet/stac/Sum_SHTrumpet_stac_{}_v3_rr1.wav", {57: "A2", 60: "C3", 63: "D#3", 67: "G3", 70: "A#3", 74: "D4", 77: "F4", 81: "A4", 84: "C5"}),
    "horn": ("Brass/F Horn/sus/MOHorn_sus_{}_1.wav", {50: "D2_v4", 53: "F2_v3", 57: "A2_v3", 60: "C3_v4", 74: "D4_v1", 77: "F4_v1"}),
    "horn_short": ("Brass/F Horn/stac/MOHorn_stac_{}_v3_rr1.wav", {50: "D2", 53: "F2", 57: "A2", 60: "C3", 74: "D4", 77: "F4"}),
    "trombone": ("Brass/Tenor Trombone/sus/tenortbn_sus_{}_v3_1.wav", {39: "D#1", 41: "F1", 46: "A#1", 50: "D2", 53: "F2", 60: "C3", 61: "C#3", 63: "D#3", 65: "F3"}),
    "trombone_short": ("Brass/Tenor Trombone/stac/tenortbn_stac_{}_v4_rr1.wav", {34: "A#0", 41: "F1", 46: "A#1", 53: "F2", 58: "A#2", 62: "D3", 65: "F3"}),
}
HITS = {
    "crash": "VSCO 1 Percussion/varMetal/Cymbals/clash/crash_hit_fff_loose.wav",
    "snare": "VSCO 1 Percussion/drums/snare/drum3_marching/snare3_f_1.wav",
    "snare_soft": "VSCO 1 Percussion/drums/snare/drum3_marching/snare3_mp_1.wav",
    "fall": "Brass/OldTrombone/Fall/Trombone_Fall_A#1_1.wav",
    "timpani": "Percussion/Timpani/Timpani2_Hit_v4_rr1_Sum.wav",
}
TIMPANI_PITCH = 46.8

FOLDER = ""


@functools.cache
def recording(address):
    path = os.path.join(FOLDER, address.rsplit("/", 1)[1])
    if not os.path.exists(path):
        with urllib.request.urlopen(urllib.parse.quote(address, safe=":/"), timeout=60) as answer:
            data = answer.read()
        with open(path, "wb") as target:
            target.write(data)
    raw = subprocess.run(["ffmpeg", "-v", "error", "-i", path, "-f", "f32le", "-ac", "1", "-ar", str(RATE), "-"], capture_output=True, check=True).stdout
    data = high(np.frombuffer(raw, "<f4").astype(float), 30)
    # It begins right where the tone does.
    level = np.sqrt(np.convolve(data ** 2, np.ones(220) / 220, "same"))
    first = int(np.nonzero(level > level.max() * 0.12)[0][0])
    return data[max(0, first - 100):]


def bent(data, semitones):
    """Another pitch, either one number or one for every sample of the result."""
    steps = 2 ** (np.asarray(semitones, float) / 12)
    if steps.ndim == 0:
        steps = np.full(int(len(data) / steps) - 1, float(steps))
    places = np.cumsum(steps) - steps[0]
    return np.interp(places[places < len(data) - 1], np.arange(len(data)), data)


def tone(instrument, pitch, seconds, bend=None):
    """One note as loud as every other. Short ones are tongued, long ones begin with a bit of that too."""
    def played(kind, length):
        path, notes = NOTES[kind]
        near = min(notes, key=lambda note: abs(note - pitch))
        data = recording(ORCHESTRA + path.format(notes[near]))[:int(length * RATE * 2.2)]
        data = bent(data, pitch - near if bend is None else pitch - near + bend(np.arange(int(length * RATE)) / RATE))[:int(length * RATE)]
        steady = data[int(0.03 * RATE):int(0.35 * RATE)]
        return data / max(np.sqrt(np.mean(steady ** 2)), 1e-9) * 0.1

    if seconds < 0.2:
        data = played(instrument + "_short", 0.4)
        end = int(0.07 * RATE)
        begin = min(int(seconds * RATE), len(data) - end)
        data = data[:begin + end]
        data[-end:] *= np.linspace(1, 0, end) ** 2
        return data
    data = played(instrument, seconds + 0.08)
    start = played(instrument + "_short", 0.18)
    start *= np.linspace(1, 0, len(start))
    data[:len(start)] = 0.75 * data[:len(start)] + 0.6 * start
    # Every note is struck and then steps back, a long one swells again. Otherwise it is an organ.
    time = np.arange(len(data)) / RATE
    data *= 0.68 + 0.42 * np.exp(-time / 0.11) + 0.3 * np.clip((time - 0.5) / 1.2, 0, 1)
    end = int(0.08 * RATE)
    data[-end:] *= np.linspace(1, 0, end) ** 2
    return data


class Stage:
    """Everybody has a place from -1 (left) to 1 (right)."""
    def __init__(self, name, tempo, seconds, room=1.3, wet=0.3):
        self.beat, self.room, self.wet = 60 / tempo, room, wet
        self.data = np.zeros((2, int(seconds * RATE)))
        self.rng = random("fanfare", name)

    def put(self, data, at, gain=0.0, side=0.0):
        first, count = int(max(0, at) * RATE), 0
        count = min(len(data), self.data.shape[1] - first)
        angle = (side + 1) * np.pi / 4
        for channel, share in enumerate((np.cos(angle), np.sin(angle))):
            self.data[channel, first:first + count] += data[:count] * share * 10 ** (gain / 20)

    def play(self, instrument, notes, gain=0.0, side=0.0, players=1):
        for player in range(players):
            tune = self.rng.normal(0, 0.05)
            for beat, length, pitch, *more in notes:
                late = abs(self.rng.normal(0, 0.007)) if player or beat else 0
                self.put(tone(instrument, pitch + tune, length * self.beat * 0.84), 0.02 + beat * self.beat + late,
                         gain + (more[0] if more else 0) - 3 * (players - 1) / 2, side + 0.18 * (player - (players - 1) / 2))

    def timpani(self, notes, gain=0.0):
        for beat, pitch, *more in notes:
            hit = bent(recording(ORCHESTRA + HITS["timpani"]), pitch - TIMPANI_PITCH)[:int(1.6 * RATE)]
            self.put(hit / np.abs(hit).max() * 0.5, 0.02 + beat * self.beat, gain + (more[0] if more else 0), 0.25)

    def hit(self, kind, beat, gain=0.0, side=-0.2):
        data = recording(ORCHESTRA + HITS[kind])
        self.put(data / np.abs(data).max() * 0.5, 0.02 + beat * self.beat, gain, side)

    def done(self):
        """A hall around it. Both ears get their own echo, and high tones die first."""
        count = int(self.room * RATE)
        time = np.arange(count) / RATE
        result = []
        for channel in range(2):
            noise = self.rng.standard_normal(count)
            echo = high(low(noise * np.exp(-6.9 * time / self.room), 6500, 1) + low(noise, 1800, 1) * np.exp(-6.9 * time / self.room), 220)
            echo[:int(0.012 * RATE)] = 0
            echo /= np.sqrt(np.sum(echo ** 2))
            result.append(self.data[channel] + self.wet * signal.fftconvolve(self.data[channel], echo)[:self.data.shape[1]])
        return np.array(result)


# ---------------------------------------------------------------- the tunes

ROYAL = [(0, 1 / 3, 65), (1 / 3, 1 / 3, 65), (2 / 3, 1 / 3, 65), (1, 1, 70), (2, 1 / 3, 70), (7 / 3, 1 / 3, 70), (8 / 3, 1 / 3, 70), (3, 1, 74),
         (4, 0.5, 74), (4.5, 0.5, 77), (5, 0.5, 75), (5.5, 0.5, 74), (6, 2.3, 77)]


def with_pitches(notes, pitches):
    return [(beat, length, pitch) for (beat, length, *_), pitch in zip(notes, pitches, strict=True)]


def royal():
    stage = Stage("royal", 142, 4.6)
    stage.play("trumpet", ROYAL, 0, -0.35, 2)
    stage.play("trumpet", with_pitches(ROYAL, [62, 62, 62, 65, 65, 65, 65, 70, 70, 74, 72, 70, 74]), -2, 0.05)
    stage.play("trumpet", with_pitches(ROYAL, [58, 58, 58, 62, 62, 62, 62, 65, 65, 70, 69, 65, 70]), -2, 0.3)
    stage.play("trombone", [(1, 1, 46), (3, 1, 50), (4, 1, 46), (5, 0.5, 41), (5.5, 0.5, 46), (6, 2.3, 46)], -1, 0.5)
    stage.play("trombone", [(1, 1, 53), (3, 1, 58), (5, 0.5, 57), (5.5, 0.5, 58), (6, 2.3, 53)], -3, 0.6)
    stage.timpani([(1, 46), (3, 46), (5, 41), (5.5, 41, -4), (5.75, 41, -2), (6, 46, 1)], -2)
    stage.hit("crash", 6, -9)
    return stage.done()


def hunt():
    stage = Stage("hunt", 345, 4.3, 1.8, 0.45)
    first = [(0, 1, 57), (1, 2, 62), (3, 1, 62), (4, 2, 66), (6, 1, 62), (7, 2, 69), (9, 1, 66), (10, 1, 69), (11, 1, 69), (12, 1, 69), (13, 5, 74)]
    stage.play("horn", first, 0, -0.3, 2)
    stage.play("horn", with_pitches(first, [50, 57, 57, 62, 57, 66, 62, 66, 66, 66, 66]), -1, 0.3, 2)
    stage.play("horn", [(13, 5, 57), (13, 5, 62)], -4, 0)
    return stage.done()


def film():
    stage = Stage("film", 112, 5.0, 2.0, 0.4)
    for beat, length, low_notes, high_notes in (
            (0, 1.5, (44, 51, 56, 60), (63, 68)), (1.5, 1.5, (46, 53, 58, 62), (65, 70)), (3, 3.6, (48, 55, 60, 64), (67, 72))):
        for index, pitch in enumerate(low_notes):
            stage.play("trombone", [(beat, length, pitch)], -2, 0.1 + 0.15 * index)
        for pitch in high_notes:
            stage.play("horn", [(beat, length, pitch)], -3, -0.5)
    top = [(0, 0.75, 72), (0.75, 0.75, 75), (1.5, 0.75, 74), (2.25, 0.75, 77), (3, 3.6, 79)]
    stage.play("trumpet", top, 0, -0.15, 2)
    stage.play("trumpet", with_pitches(top, [68, 72, 70, 74, 76]), -2, 0.1)
    stage.play("trombone", [(3, 3.6, 41 - 5)], -2, 0.6)
    stage.timpani([(0, 44), (1.5, 46), *((2.25 + step / 8, 48, step * 1.3 - 11) for step in range(6)), (3, 48, 2)], -1)
    stage.hit("crash", 0, -14)
    stage.hit("crash", 3, -6)
    return stage.done()


def stadium():
    stage = Stage("stadium", 150, 4.8, 1.6, 0.4)
    first = [(0, 0.5, 74), (0.5, 0.25, 74), (0.75, 0.25, 74), (1, 1, 79), (2, 0.5, 78), (2.5, 0.5, 76), (3, 0.5, 74), (3.5, 0.5, 79), (4, 2.6, 83)]
    stage.play("trumpet", first, 0, -0.25, 2)
    stage.play("trumpet", with_pitches(first, [71, 71, 71, 71, 74, 72, 71, 74, 79]), -2, 0.2, 2)
    stage.play("trombone", [(0, 0.5, 55), (1, 1, 55), (2, 0.5, 50), (2.5, 0.5, 48), (3, 0.5, 50), (3.5, 0.5, 50), (4, 2.6, 43), (4, 2.6, 55), (4, 2.6, 62)], -2, 0.5)
    for step in range(16):
        stage.hit("snare" if step % 4 == 0 or step in (6, 14, 15) else "snare_soft", step / 4, -13 if step % 4 == 0 else -18)
    stage.hit("snare", 4, -10)
    stage.hit("crash", 4, -9)
    cheer = high(recording(CROWD), 200)[int(1.0 * RATE):int(4.8 * RATE)]
    cheer = cheer / np.sqrt(np.mean(cheer ** 2)) * 0.05 * np.minimum(1, np.arange(len(cheer)) / RATE / 0.9)
    stage.put(cheer, 1.0, 0, -0.4)
    stage.put(np.roll(cheer, RATE // 3), 1.0, -1, 0.4)
    return stage.done()


def tell():
    stage = Stage("tell", 158, 4.9)
    gallop = lambda beat: [(beat - 0.5, 0.25, 71), (beat - 0.25, 0.25, 71), (beat, 0.5, 71)]
    first = [*gallop(0.5), *gallop(1.5), *gallop(2.5)[:2], (2.5, 0.5, 76), (3, 0.5, 78), (3.5, 0.5, 80), *gallop(4.5), *gallop(5.5),
             (6, 0.25, 76), (6.25, 0.25, 80), (6.5, 1.25, 83), (7.75, 0.25, 81), (8, 0.25, 80), (8.25, 0.25, 78), (8.5, 0.5, 76), (9, 0.5, 80), (9.5, 0.9, 76)]
    below = {71: 68, 76: 71, 78: 75, 80: 76, 83: 80, 81: 78}
    stage.play("trumpet", first, 0, -0.3, 2)
    stage.play("trumpet", [(beat, length, below[pitch]) for beat, length, pitch in first], -2, 0.15)
    stage.play("horn", [(beat, length, below[pitch] - 12 if pitch != 71 else 64) for beat, length, pitch in first], -4, 0.4)
    beats = [(0.5, 52), (1.5, 52), (2.5, 52), (3, 47), (3.5, 52), (4.5, 52), (5.5, 52), (6.5, 52), (7.5, 47), (8.5, 52), (9, 47), (9.5, 40)]
    stage.play("trombone", [(beat, 0.45, pitch) for beat, pitch in beats], -1, 0.5)
    stage.timpani([(beat, 40 if pitch != 47 else 47) for beat, pitch in beats], -4)
    stage.hit("crash", 6.5, -13)
    stage.hit("crash", 9.5, -11)
    return stage.done()


def wonky():
    """The royal one, but the trumpeter had his first lesson yesterday."""
    stage = Stage("wonky", 124, 4.9, 0.6, 0.15)
    wrong = [0.3, -0.35, 0.1, -0.45, 0.5, -0.2, 0.35, -0.6, 0.4, -1.1, 0.7, -0.4]
    late = [0, 0.03, -0.02, 0.05, 0.06, -0.03, 0.08, 0.02, 0.1, 0.02, 0.09, 0.05]
    for (beat, length, pitch), tune, delay in zip(ROYAL[:-1], wrong, late, strict=True):
        wobble = lambda time, tune=tune: tune + 0.25 * np.sin(2 * np.pi * 6 * time) - 0.7 * np.exp(-time / 0.04)
        stage.put(tone("trumpet", pitch, length * stage.beat * 0.9, wobble), (beat + delay) * stage.beat, 0, -0.1)
    # The high note breaks and slides down.
    crack = lambda time: np.where(time < 0.28, -0.4 + 0.5 * np.sin(2 * np.pi * 7 * time), np.where(time < 0.42, -4.7, -5.2 - 9 * np.maximum(0, time - 0.6) ** 1.5)) + 0.3 * np.sin(2 * np.pi * 8 * time)
    stage.put(tone("trumpet", 77, 1.25, crack), 6.15 * stage.beat, 0, -0.1)
    fall = recording(ORCHESTRA + HITS["fall"])
    stage.put(fall / np.sqrt(np.mean(fall[:RATE // 3] ** 2)) * 0.12, 9 * stage.beat, 0, 0.3)
    return stage.done()


def retro():
    """Four voices of an old console, calculated."""
    seconds, beat = 3.2, 60 / 168
    data = np.zeros((2, int(seconds * RATE)))

    def voice(notes, wave, gain, side):
        for at, length, pitch in notes:
            count = int(length * beat * RATE)
            time = np.arange(count) / RATE
            wobble = 0.15 * np.sin(2 * np.pi * 6.5 * time) * (time > 0.25)
            phase = np.cumsum(440 * 2 ** ((pitch + wobble - 69) / 12)) / RATE % 1
            tone_data = wave(phase) * np.exp(-time * (0.9 if length > 1 else 2.5)) * np.minimum(1, time / 0.004) * np.minimum(1, time[::-1] / (0.6 if length > 1 else 0.01))
            first = int(at * beat * RATE)
            for channel, share in enumerate((1 - side, 1 + side)):
                data[channel, first:first + count] += tone_data * gain * share

    pulse = lambda width: lambda phase: np.where(phase < width, 1.0, -1.0)
    triangle = lambda phase: 4 * np.abs(phase - 0.5) - 1
    run = [(index / 4, 0.25, pitch) for index, pitch in enumerate((67, 72, 76, 79, 68, 72, 75, 80, 70, 74, 77, 82))]
    voice([*run, (3, 0.33, 82), (3.33, 0.33, 82), (3.67, 0.33, 82), (4, 3.4, 84)], pulse(0.25), 0.1, -0.25)
    voice([(at + 0.125, length, pitch - 5) for at, length, pitch in run] + [(3, 0.33, 77), (3.33, 0.33, 77), (3.67, 0.33, 77), (4, 3.4, 79), (4, 3.4, 76)], pulse(0.5), 0.045, 0.3)
    voice([(0, 0.9, 48), (1, 0.9, 44), (2, 0.9, 46), (3, 0.33, 46), (3.33, 0.33, 46), (3.67, 0.33, 46), (4, 3.4, 48)], triangle, 0.13, 0)
    rng = random("fanfare", "retro")
    for at in (0, 1, 2, 3, 3.33, 3.67, 4):
        count, first = int(0.12 * RATE), int(at * beat * RATE)
        data[:, first:first + count] += np.repeat(rng.uniform(-1, 1, count // 6 + 1), 6)[:count] * np.exp(-np.arange(count) / RATE * 35) * 0.07
    return np.array([low(channel, 9000) for channel in data])


TUNES = {"royal": royal, "hunt": hunt, "film": film, "stadium": stadium, "tell": tell, "retro": retro, "wonky": wonky}


def finished(data):
    """All of them equally loud, with rounded peaks and a soft end."""
    end = int(0.7 * RATE)
    data[:, -end:] *= 0.5 + 0.5 * np.cos(np.linspace(0, np.pi, end))
    data /= np.abs(data).max()
    data = np.array([saturate(channel, 1.2) for channel in data])
    data *= 10 ** ((LOUDNESS - loudness(data.mean(axis=0))) / 20)
    return data * min(1, 0.86 / np.abs(data).max())


def main():
    global FOLDER
    base, FOLDER, *wanted = sys.argv[1:]
    os.makedirs(FOLDER, exist_ok=True)
    chosen = [name for name in TUNES if not wanted or any(part in name for part in wanted)]
    with ThreadPoolExecutor(4) as pool:
        for name, data in zip(chosen, pool.map(lambda name: finished(TUNES[name]()), chosen)):
            subprocess.run(
                ["ffmpeg", "-v", "error", "-y", "-f", "f32le", "-ar", str(RATE), "-ac", "2", "-i", "-", "-map_metadata", "-1", "-c:a", "libvorbis", "-q:a", "5",
                 "-flags", "+bitexact", "-fflags", "+bitexact", os.path.join(base, "assets", "sounds", f"fanfare_{name}.ogg")],
                input=data.T.astype("<f4").tobytes(), check=True)
            print(f"{name}: {data.shape[1] / RATE:.1f} s, {loudness(data.mean(axis=0)):.1f} LUFS, highest {np.abs(data).max():.2f}", flush=True)


if __name__ == "__main__":
    main()
