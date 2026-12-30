"""Sounds of weapons that are built like another one: the same recordings, changed in pitch and colour, so that both can be told apart by ear.

Usage: python weapon_sound_variants.py <mod folder>   (needs ffmpeg)
"""
import os
import subprocess
import sys

# new weapon: (its relative, pitch, filters). The longer barrel with its brake sounds sharper, the heavier rifle a little lower.
VARIANTS = {"rifle_heavy_scoped": ("rifle_heavy", 0.945, "equalizer=f=2600:t=q:w=0.9:g=4,equalizer=f=170:t=q:w=1.0:g=2.5,equalizer=f=620:t=q:w=1.0:g=-3,alimiter=limit=0.94"),
            "grenade_molotov": ("grenade_fire", 0.82, "equalizer=f=1900:t=q:w=1.0:g=4,alimiter=limit=0.94")}


def main():
    folder = os.path.join(sys.argv[1], "assets", "sounds", "weapons")
    for name, (relative, pitch, colour) in VARIANTS.items():
        for file in sorted(os.listdir(folder)):
            kind = file.removeprefix(f"{relative}_").removesuffix(".ogg")
            if kind not in ("dry", "reload", "shot_1", "shot_2", "shot_3", "shot_far") or not file.startswith(relative):
                continue
            source = os.path.join(folder, file)
            rate = int(subprocess.run(["ffprobe", "-v", "error", "-show_entries", "stream=sample_rate", "-of", "csv=p=0", source], capture_output=True, text=True, check=True).stdout)
            # The time of reloading must stay the same, only the tone changes there.
            change = f"asetrate={round(rate * pitch)},aresample={rate}" + (f",atempo={1 / pitch:.5f}" if kind == "reload" else "")
            subprocess.run(["ffmpeg", "-v", "error", "-y", "-i", source, "-af", f"{change},{colour}", "-map_metadata", "-1", "-c:a", "libvorbis", "-q:a", "5", os.path.join(folder, f"{name}_{kind}.ogg")], check=True)
            print(name, kind)


if __name__ == "__main__":
    main()
