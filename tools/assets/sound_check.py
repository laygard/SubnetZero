"""Measures sounds, because the ones who calculate them cannot always listen. Usage: python sound_check.py <folder or files> [--picture out.png]

Per file: peak, RMS and crest factor, time from the peak until the level stays 20, 40 and 60 dB lower, spectral centroid of
the first 5 ms, of 5 to 50 ms and after 100 ms, share of the energy below 150 Hz, level in front of the attack, constant part, last sample.
"""
import json
import os
import subprocess
import sys

import numpy as np

RATE = 44100


def read(path):
    raw = subprocess.run(["ffmpeg", "-v", "error", "-i", path, "-f", "f32le", "-ac", "1", "-ar", str(RATE), "-"], capture_output=True, check=True).stdout
    return np.frombuffer(raw, "<f4").astype(float)


def decibel(value):
    return 20 * np.log10(max(value, 1e-7))


def level_curve(data, milliseconds=2):
    size = int(RATE * milliseconds / 1000)
    count = len(data) // size
    return np.sqrt(np.mean(data[:count * size].reshape(count, size) ** 2, axis=1)), size / RATE


def centroid(data):
    if len(data) < 32:
        return 0.0
    power = np.abs(np.fft.rfft(data * np.hanning(len(data)), max(4096, len(data)))) ** 2
    frequency = np.fft.rfftfreq(max(4096, len(data)), 1 / RATE)
    return float((power * frequency).sum() / max(power.sum(), 1e-20))


def measure(data):
    peak = int(np.abs(data).argmax())
    curve, step = level_curve(data)
    top = int(curve.argmax())
    falls = []
    for below in (20, 40, 60):
        louder = np.nonzero(curve[top:] > curve[top] * 10 ** (-below / 20))[0]
        falls.append(None if top + louder[-1] >= len(curve) - 1 else (louder[-1] + 1) * step * 1000)
    power = np.abs(np.fft.rfft(data)) ** 2
    frequency = np.fft.rfftfreq(len(data), 1 / RATE)
    onset = int(np.nonzero(np.abs(data) > 0.05 * np.abs(data).max())[0][0])
    ms = RATE // 1000
    return {
        "seconds": len(data) / RATE, "peak": decibel(np.abs(data).max()), "rms": decibel(np.sqrt(np.mean(data ** 2))),
        "crest": decibel(np.abs(data).max()) - decibel(np.sqrt(np.mean(data ** 2))), "falls": falls,
        "c0": centroid(data[max(0, onset - 5):onset + 5 * ms]), "c1": centroid(data[onset + 5 * ms:onset + 50 * ms]), "c2": centroid(data[onset + 100 * ms:]),
        "low": 100 * power[frequency < 150].sum() / power.sum(), "onset": onset / RATE * 1000, "before": decibel(np.abs(data[:max(onset - 44, 1)]).max()),
        "constant": abs(float(np.mean(data))), "end": abs(float(data[-1])), "peak_at": peak / RATE * 1000,
    }


def burst(shots, rate):
    """How far the level falls between two shots of a held trigger, in dB, and the highest value where they overlap."""
    gap = int(60 / rate * RATE)
    count = 12
    result = np.zeros(gap * count + max(len(shot) for shot in shots))
    for i in range(count):
        result[i * gap:i * gap + len(shots[i % len(shots)])] += shots[i % len(shots)]
    curve, step = level_curve(result[6 * gap:12 * gap], 4)
    size = max(1, round(gap / RATE / step))
    tops = [curve[i:i + size].max() for i in range(0, len(curve) - size + 1, size)]
    lows = [curve[i:i + size].min() for i in range(0, len(curve) - size + 1, size)]
    return decibel(np.mean(tops)) - decibel(np.mean(lows)), decibel(np.abs(result).max())


def bursts(base):
    """Usage: python sound_check.py --bursts <mods/base>"""
    for file in sorted(os.listdir(os.path.join(base, "weapons"))):
        with open(os.path.join(base, "weapons", file), encoding="utf-8") as text:
            weapon = json.load(text)
        if weapon.get("automatic") or weapon.get("burst", 1) > 1:
            rate = weapon.get("burstRpm", 900) if weapon.get("burst", 1) > 1 else weapon["fireRateRpm"]
            depth, peak = burst([read(os.path.join(base, sound)) for sound in weapon["sounds"]["shot"]], rate)
            print(f"{file[:-5]:18}{rate:6} rpm: falls by {depth:5.1f} dB between the shots, peak {peak:5.1f} dB")


def main():
    if sys.argv[1] == "--bursts":
        bursts(sys.argv[2])
        return
    arguments = sys.argv[1:]
    picture = None
    if "--picture" in arguments:
        at = arguments.index("--picture")
        picture = arguments[at + 1]
        del arguments[at:at + 2]
    files = [os.path.join(entry, name) for entry in arguments if os.path.isdir(entry) for name in sorted(os.listdir(entry))] + [entry for entry in arguments if os.path.isfile(entry)]
    files = [file for file in files if file.endswith((".wav", ".ogg"))]
    print(f"{'':32}{'sec':>5}{'peak':>6}{'rms':>7}{'crest':>6}{'-20':>6}{'-40':>6}{'-60 ms':>7}{'c<5':>6}{'c<50':>6}{'c>100':>6}{'<150':>6}{'onset':>6}")
    for file in files:
        m = measure(read(file))
        falls = "".join(f"{'-' if fall is None else round(fall):>6}" for fall in m["falls"])
        # A sound may start or stop inside of a movement, but never with a jump.
        wrong = [text for text, bad in (("CLIPPED", m["peak"] > -0.05), ("CONSTANT", m["constant"] > 0.002), ("END", m["end"] > 0.01), ("EARLY", m["onset"] > 1 and m["before"] > m["peak"] - 26)) if bad]
        print(f"{os.path.basename(file):32}{m['seconds']:5.2f}{m['peak']:6.1f}{m['rms']:7.1f}{m['crest']:6.1f}{falls} {m['c0']:6.0f}{m['c1']:6.0f}{m['c2']:6.0f}{m['low']:5.0f}%{m['onset']:6.1f} {' '.join(wrong)}")
    if picture:
        draw(files, picture)


def draw(files, picture):
    import matplotlib
    matplotlib.use("Agg")
    import matplotlib.pyplot as plt
    figure, axes = plt.subplots(len(files), 3, figsize=(16, 2.3 * len(files)), squeeze=False, width_ratios=(1, 1.4, 1.6), layout="constrained")
    for row, file in zip(axes, files):
        data = read(file)
        t = np.arange(len(data)) / RATE * 1000
        row[0].plot(t[:int(0.03 * RATE)], data[:int(0.03 * RATE)], lw=0.8)
        row[0].set_title(f"{os.path.basename(file)}: first 30 ms", fontsize=9)
        curve, step = level_curve(data)
        row[1].plot(np.arange(len(curve)) * step * 1000, 20 * np.log10(np.maximum(curve, 1e-5)), lw=0.8)
        row[1].set_ylim(-80, 0)
        row[1].set_title("level in dB", fontsize=9)
        row[2].specgram(data, NFFT=512, Fs=RATE, noverlap=384, vmin=-130, vmax=-35, cmap="magma")
        row[2].set_ylim(0, 16000)
        row[2].set_title("spectrogram, Hz over seconds", fontsize=9)
    figure.savefig(picture, dpi=70)


if __name__ == "__main__":
    main()
