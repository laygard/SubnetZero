"""Speaks the announcements of kills in a row: a computed voice, made deeper and put into a large hall.

Nobody has recorded them, and no real announcer is copied. The voice is one of the stock voices of Kokoro 82M (weights under Apache 2.0).

    pip install sherpa-onnx numpy scipy soundfile
    curl -L https://github.com/k2-fsa/sherpa-onnx/releases/download/tts-models/kokoro-multi-lang-v1_0.tar.bz2 | tar xj
    python announcer.py kokoro-multi-lang-v1_0 [folder] [number of the voice]
"""
import sys
import tempfile
from math import gcd
from pathlib import Path

import numpy as np
import sherpa_onnx
import soundfile
from scipy import signal

RATE = 44100
VOICE = 14  # am_fenrir, the deepest one that stays easy to understand
OUT = Path(__file__).resolve().parents[2] / "mods/base/assets/sounds"

# file: what is said, speed of the speech, how often the beginning is stuttered, how long that piece is (seconds),
# how often the last word comes back, how deep the voice is (1 = as spoken)
LINES = {
    "double_kill": ("Double kill!", 0.8, 0, 0, 2, 0.8),
    "multi_kill": ("Multi kill!", 0.8, 2, 0.13, 2, 0.8),
    "ultra_kill": ("Ultra kill!", 0.8, 1, 0.11, 2, 0.8),
    "monster_kill": ("Monster kill!", 0.68, 4, 0.15, 3, 0.75),
    "killing_spree": ("Killing spree!", 0.8, 0, 0, 2, 0.8),
    "rampage": ("Rampage!", 0.78, 0, 0, 2, 0.83),
    "dominating": ("Dominating!", 0.72, 3, 0.13, 1, 0.79),
    "unstoppable": ("Unstoppable!", 0.66, 0, 0, 2, 0.78),
    "godlike": ("Godlike!", 0.6, 3, 0.15, 3, 0.74),
}
LOUDNESS = -17.0  # dB RMS of the loud parts
LONGEST = 4.0


def speech(engine, text, speed, voice):
    audio = engine.generate(text, sid=voice, speed=speed)
    samples = np.asarray(audio.samples, np.float64)
    loud = np.flatnonzero(np.abs(samples) > 0.02 * np.abs(samples).max())
    samples = samples[max(0, loud[0] - 200):loud[-1] + 1200]
    part = gcd(RATE, audio.sample_rate)
    return signal.resample_poly(samples, RATE // part, audio.sample_rate // part)


def slower(samples, share):
    """Lower and longer, like a tape. The throat sounds larger as well."""
    return signal.resample(samples, int(len(samples) / share))


def stutter(samples, times, seconds):
    """Mo-mo-mo-monster: the beginning again and again, faster and louder, until the word gets through."""
    if times == 0:
        return samples
    piece = samples[:int(seconds * RATE)].copy()
    piece *= min(4, 0.8 * level(samples) / level(piece))
    piece[:90] *= np.linspace(0, 1, 90)
    piece[-700:] *= np.linspace(1, 0, 700)
    parts = []
    for i in range(times):
        share = (i + 1) / (times + 1)
        parts += [piece * (0.65 + (0.35 * share)), np.zeros(int(RATE * (0.045 - (0.03 * share))))]
    return np.concatenate([*parts, samples])


def last_word(samples):
    """Where it begins: the quietest place in the second half, for a single word its last third."""
    window = int(RATE * 0.03)
    power = np.convolve(samples ** 2, np.ones(window) / window, "same")
    begin, end = int(len(samples) * 0.4), int(len(samples) * 0.72)
    return begin + int(np.argmin(power[begin:end]))


def echo(samples, times, start):
    """The last word comes back from the other end of the arena, duller every time."""
    word = samples[start:].copy()
    word[:400] *= np.linspace(0, 1, 400)
    gap = int(max(0.3 * RATE, len(word) * 0.72))
    out = np.concatenate([samples, np.zeros((gap * times) + len(word))])
    for i in range(1, times + 1):
        word = signal.sosfilt(signal.butter(1, 3200 / i, "lowpass", fs=RATE, output="sos"), word)
        out[start + (gap * i):start + (gap * i) + len(word)] += word * (0.55 ** i)
    return out


def octave_below(samples):
    """A voice below the voice: every second wave is turned around."""
    low = signal.sosfiltfilt(signal.butter(4, [50, 220], "bandpass", fs=RATE, output="sos"), samples)
    rising = np.flatnonzero((low[:-1] < 0) & (low[1:] >= 0))
    sign = np.where(np.searchsorted(rising, np.arange(len(low))) % 2 == 0, 1.0, -1.0)
    return signal.sosfilt(signal.butter(4, 170, "lowpass", fs=RATE, output="sos"), low * sign)


def hall(samples, random):
    """A few early echoes from walls, then a dark tail."""
    time = np.arange(int(RATE * 1.3)) / RATE
    tail = random.standard_normal(len(time)) * np.exp(-time * 4.6) * np.minimum(1, time / 0.02)
    tail = signal.sosfilt(signal.butter(2, [180, 3800], "bandpass", fs=RATE, output="sos"), tail)
    tail /= np.sqrt(np.sum(tail ** 2))
    tail *= 0.42
    for delay, level in ((0.019, 0.3), (0.037, 0.24), (0.061, 0.18), (0.093, 0.13)):
        tail[int(delay * RATE)] += level
    return signal.fftconvolve(samples, tail)


def level(samples):
    window = int(RATE * 0.05)
    power = np.convolve(samples ** 2, np.ones(window) / window, "same")
    return np.sqrt(np.mean(power[power > power.max() * 0.1]))


def announce(engine, line, voice, rough=0.95):
    text, speed, times, seconds, echoes, deeper = line
    random = np.random.default_rng(16)
    voice_part = slower(speech(engine, text, speed, voice), deeper)
    voice_part = signal.sosfilt(signal.butter(2, 60, "highpass", fs=RATE, output="sos"), voice_part)
    voice_part /= level(voice_part)
    below = octave_below(voice_part)
    body = voice_part + (0.45 * below / max(1e-9, level(below)))
    # Pressed together a little, as over loudspeakers. It stays easy to understand next to gunfire.
    body = np.tanh(body * rough)
    presence = signal.sosfilt(signal.butter(2, [1800, 5000], "bandpass", fs=RATE, output="sos"), body)
    body = body + (0.5 * presence)
    start = last_word(body)
    whole = len(body)
    body = stutter(body, times, seconds)
    spoken = len(body) / RATE
    body = echo(body, echoes, start + len(body) - whole)
    wet = hall(body, random)
    out = wet
    out[:len(body)] += body
    out *= 10 ** (LOUDNESS / 20) / level(out)
    out = out[:int(RATE * LONGEST)]
    fade = min(len(out), int(RATE * 0.5))
    out[-fade:] *= np.linspace(1, 0, fade) ** 1.5
    loud = np.flatnonzero(np.abs(out) > 0.004)
    out = out[:loud[-1] + 1]
    out[-2000:] *= np.linspace(1, 0, 2000)
    return np.tanh(out / 0.89) * 0.89, spoken


def main():
    model = Path(sys.argv[1])
    out = Path(sys.argv[2]) if len(sys.argv) > 2 else OUT
    voice = int(sys.argv[3]) if len(sys.argv) > 3 else VOICE
    # The dictionary of the model does not know this word and would skip it.
    words = Path(tempfile.mkdtemp()) / "words.txt"
    words.write_text("multi m ˈ ʌ l t i\n", encoding="utf-8")
    engine = sherpa_onnx.OfflineTts(sherpa_onnx.OfflineTtsConfig(model=sherpa_onnx.OfflineTtsModelConfig(
        kokoro=sherpa_onnx.OfflineTtsKokoroModelConfig(
            model=str(model / "model.onnx"), voices=str(model / "voices.bin"), tokens=str(model / "tokens.txt"),
            data_dir=str(model / "espeak-ng-data"), lexicon=f"{model / 'lexicon-us-en.txt'},{words}"), num_threads=4)))
    out.mkdir(parents=True, exist_ok=True)
    for name, line in LINES.items():
        samples, spoken = announce(engine, line, voice)
        soundfile.write(out / f"streak_{name}.ogg", samples, RATE, format="OGG", subtype="VORBIS")
        print(f"{name:15} {len(samples) / RATE:4.2f} s, words end at {spoken:4.2f} s, peak {20 * np.log10(np.abs(samples).max()):5.1f} dB")


if __name__ == "__main__":
    main()
