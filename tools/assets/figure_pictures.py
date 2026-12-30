"""Takes the pictures out of the finished figures and stores each of them once, compressed for the graphics card.

Usage: python -I figure_pictures.py <folder with the figures of figure_fit.py> <mods/base/assets/characters>
Needs the program ktx, see photo_textures.py. The five defenders share folds and shine, all nine the gloves. The models only keep tiny
pictures with the names of the files, ModAssets.SharePictures puts the real ones in their place.
Run gloves.py afterwards, it replaces the gloves and their pictures.
"""
import glob
import hashlib
import io
import json
import os
import shutil
import struct
import sys
import tempfile
from concurrent.futures import ThreadPoolExecutor

import numpy as np
from PIL import Image

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from photo_textures import encode  # noqa: E402


def read(path):
    with open(path, "rb") as file:
        data = file.read()
    size = struct.unpack_from("<I", data, 12)[0]
    return json.loads(data[20:20 + size]), data[28 + size:]


def write(path, scene, blob):
    text = json.dumps(scene, separators=(",", ":")).encode()
    text += b" " * (-len(text) % 4)
    blob += b"\0" * (-len(blob) % 4)
    with open(path, "wb") as file:
        file.write(struct.pack("<4sIIII", b"glTF", 2, 28 + len(text) + len(blob), len(text), 0x4E4F534A) + text + struct.pack("<II", len(blob), 0x004E4942) + blob)


def kind_of(name):
    return "albedo" if "color" in name or "albedo" in name else "normal" if "normal" in name else "orm"


def owner_of(figure, name):
    if name.startswith("character_"):
        return "gloves"
    if name.startswith("arms_"):
        return "gloves_own"
    return figure + ("_vest" if ".001" in name else "")


def main():
    source, target = sys.argv[1:3]
    files, tiny, known = {}, {}, {}
    for kind, color in (("albedo", (128, 128, 128)), ("normal", (128, 128, 255)), ("orm", (255, 200, 0))):
        buffer = io.BytesIO()
        Image.new("RGB", (4, 4), color).save(buffer, "JPEG")
        tiny[kind] = buffer.getvalue()
    for path in sorted(glob.glob(os.path.join(source, "*.glb")), key=lambda path: ("_arms" in path, path)):
        scene, blob = read(path)
        figure = os.path.basename(path)[:-4].replace("_arms", "")
        views, parts = {}, []
        for image in scene["images"]:
            view = scene["bufferViews"][image["bufferView"]]
            data = blob[view.get("byteOffset", 0):view.get("byteOffset", 0) + view["byteLength"]]
            kind = kind_of(image["name"])
            if Image.open(io.BytesIO(data)).size[0] < 256:
                continue
            # The sleeves of the own arms come from the picture of the same figure.
            part = (owner_of(figure, image["name"]), kind)
            if part not in known:
                known[part] = files.setdefault(hashlib.sha256(data).hexdigest(), ("_".join(part) + ".ktx2", data))[0]
            name = known[part]
            image["name"] = "base:assets/characters/" + name
            views[image["bufferView"]] = tiny[kind]
        end = 0
        for i, view in enumerate(scene["bufferViews"]):
            data = views.get(i, blob[view.get("byteOffset", 0):view.get("byteOffset", 0) + view["byteLength"]])
            view["byteOffset"], view["byteLength"] = end, len(data)
            data += b"\0" * (-len(data) % 4)
            parts.append(data)
            end += len(data)
        scene["buffers"][0]["byteLength"] = end
        write(os.path.join(target, os.path.basename(path)), scene, b"".join(parts))
    names = [name for name, _ in files.values()]
    assert len(set(names)) == len(names), sorted(names)

    def store(entry):
        name, data = entry
        # One picture takes about a minute, so what is there already is not made again.
        mark, wanted = os.path.join(source, name + ".sha"), hashlib.sha256(data).hexdigest()
        if os.path.exists(mark) and os.path.exists(os.path.join(target, name)):
            with open(mark, encoding="ascii") as file:
                if file.read() == wanted:
                    return
        with tempfile.TemporaryDirectory() as folder:
            encode(np.asarray(Image.open(io.BytesIO(data)).convert("RGB"), float) / 255, os.path.join(folder, name), kind_of(name) == "albedo", folder)
            shutil.move(os.path.join(folder, name), os.path.join(target, name))
        with open(mark, "w", encoding="ascii") as file:
            file.write(wanted)
        print(name, os.path.getsize(os.path.join(target, name)) // 1000, "kB")

    with ThreadPoolExecutor(4) as pool:
        list(pool.map(store, files.values()))


if __name__ == "__main__":
    main()
