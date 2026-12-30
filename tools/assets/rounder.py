"""Rounds off what is meant to be round: cylinders, tires, pots and pipes whose outline shows corners.

Usage: python -I rounder.py <largest gap to the true curve in mm> <file.glb> ... [--dry]
       python -I rounder.py --map <file.glb> ...
For a map only wood, metal, cloth and tiles near the players are rounded, once. Its normals are stored in half the space, so
the file does not grow. Every script of a map ends with this.
Only edges that bend are split, their new middle lies on the curve that the shading already pretends.
Flat faces, bevelled boxes and materials stay as they are. Animated bodies with bones are left alone.
A model that was built anew must run through this again.
"""
import json
import os
import struct
import sys

import numpy

KINDS = {5120: "<i1", 5121: "<u1", 5122: "<i2", 5123: "<u2", 5125: "<u4", 5126: "<f4"}
WIDTHS = {"SCALAR": 1, "VEC2": 2, "VEC3": 3, "VEC4": 4, "MAT4": 16}
PASSES = 3
# Half the bend of one edge in degrees: less is round enough, more is a real corner.
LEAST, MOST = 3.0, 31.0


def unit(vectors):
    return vectors / numpy.maximum(numpy.linalg.norm(vectors, axis=-1, keepdims=True), 1e-12)


def read(path):
    with open(path, "rb") as file:
        data = file.read()
    size = struct.unpack("<I", data[12:16])[0]
    return json.loads(data[20:20 + size]), data[28 + size:]


def values(scene, blob, index):
    accessor = scene["accessors"][index]
    view = scene["bufferViews"][accessor["bufferView"]]
    kind, width = numpy.dtype(KINDS[accessor["componentType"]]), WIDTHS[accessor["type"]]
    start, step = view.get("byteOffset", 0) + accessor.get("byteOffset", 0), view.get("byteStride", 0) or kind.itemsize * width
    raw = numpy.frombuffer(blob, "u1", (accessor["count"] - 1) * step + kind.itemsize * width, start)
    rows = numpy.lib.stride_tricks.as_strided(raw, (accessor["count"], kind.itemsize * width), (step, 1))
    return numpy.ascontiguousarray(rows).view(kind).reshape(-1, width).copy()


# Materials of a map with round things. Ground, rock, plants and walls are uneven on purpose, and tiles of roofs are too many.
MAP_PARTS = ("crate", "metal", "cloth", "tiles", "brick")
MAP_GAPS, MAP_REACH, MAP_HEIGHT = (3.0, 4.0, 5.5), 46, 14
# MapModelTests allows 450,000 for a map.
MAP_TRIANGLES = 449_000


def bends(places, normals, faces, scale, gap):
    """Which edges have to be split, and where their middles belong. Keys are pairs of welded corners."""
    _, first, weld = numpy.unique(numpy.round(places * scale, 5), axis=0, return_index=True, return_inverse=True)
    weld = weld.ravel()
    ends = numpy.concatenate([faces[:, [0, 1]], faces[:, [1, 2]], faces[:, [2, 0]]])
    swap = weld[ends[:, 0]] > weld[ends[:, 1]]
    ends[swap] = ends[swap][:, ::-1]
    keys = weld[ends[:, 0]].astype("i8") * len(weld) + weld[ends[:, 1]]
    order = numpy.argsort(keys, kind="stable")
    names, start, count = numpy.unique(keys[order], return_index=True, return_counts=True)
    one = ends[order[start]]
    two = ends[order[start + numpy.minimum(count - 1, 1)]]
    base = places[first]
    low, high = names // len(weld), names % len(weld)
    chord = base[high] - base[low]
    long = numpy.linalg.norm(chord, axis=1)
    along = unit(chord)
    lean = []
    for side in (0, 1):
        a, b = normals[one[:, side]], normals[two[:, side]]
        flat = unit(along - (along * unit(a + b)).sum(1, keepdims=True) * unit(a + b))
        cross = numpy.cross(a, b)
        crease = numpy.linalg.norm(cross, axis=1) > 0.35
        run = unit(cross)
        run *= numpy.sign((run * along).sum(1, keepdims=True))
        lean.append(numpy.where(crease[:, None], run, flat))
    turn = [numpy.degrees(numpy.arccos(numpy.clip((way * along).sum(1), -1, 1))) for way in lean]
    push = (lean[0] - lean[1]) * long[:, None] / 8
    far = numpy.linalg.norm(push, axis=1) * scale * 1000
    # An arc leaves and arrives at the same angle, on the same side
    even = (numpy.abs(turn[0] - turn[1]) < 0.5 * numpy.maximum(turn[0], turn[1])) & (((lean[0] - along) * (lean[1] - along)).sum(1) < 0)
    ways = [-(2 * (along * lean[0]).sum(1, keepdims=True) * lean[0] - along), 2 * (along * lean[1]).sum(1, keepdims=True) * lean[1] - along]
    goes = [goes_on(base, low, high, end, way, long) for end, way in ((low, ways[0]), (high, ways[1]))]
    even &= (goes[0] >= 0) & (goes[1] >= 0) & (goes[0] + goes[1] > 0)
    good = (count <= 2) & (long > 0) & (far > gap) & even & (numpy.maximum(*turn) < MOST) & (numpy.minimum(*turn) > LEAST)
    return weld, names[good], ((base[low] + base[high]) / 2 + push)[good]


def goes_on(base, low, high, end, way, long):
    """Whether a curve runs on past the end of an edge: 1 with a similar step, 0 it ends there, -1 with a much shorter or longer one.
    Boards with rounded ends have bent normals too, but no curve that runs on."""
    start = numpy.concatenate([low, high])
    step = numpy.concatenate([base[high] - base[low], base[low] - base[high]])
    order = numpy.argsort(start, kind="stable")
    start, step = start[order], step[order]
    first, last = numpy.searchsorted(start, end), numpy.searchsorted(start, end, "right")
    number = last - first
    edge = numpy.repeat(numpy.arange(len(end)), number)
    near = numpy.arange(len(edge)) - numpy.repeat(numpy.cumsum(number) - number, number) + numpy.repeat(first, number)
    size = numpy.linalg.norm(step[near], axis=1)
    fits = (step[near] * way[edge]).sum(1) > 0.96 * size
    alike = fits & (size > 0.4 * long[edge]) & (size < 2.5 * long[edge])
    result = numpy.zeros(len(end), int)
    result[edge[fits]] = -1
    result[edge[alike]] = 1
    return result


def split(arrays, faces, weld, names, middles):
    """Divides the faces of one part along the marked edges."""
    pairs = numpy.stack([faces, numpy.roll(faces, -1, 1)], 2)
    ends = weld[pairs]
    keys = ends.min(2).astype("i8") * len(weld) + ends.max(2)
    at = numpy.minimum(numpy.searchsorted(names, keys), len(names) - 1)
    hit = names[at] == keys
    if not hit.any():
        return arrays, faces
    # Neighbors that share both corners share the new one too
    wanted = numpy.sort(pairs[hit], 1)
    fresh, where = numpy.unique(wanted, axis=0, return_inverse=True)
    spot = numpy.zeros(len(fresh), int)
    spot[where.ravel()] = at[hit]
    count = len(arrays["POSITION"])
    new = numpy.full(faces.shape, -1)
    new[hit] = where.ravel() + count
    made = {}
    for name, array in arrays.items():
        a, b = array[fresh[:, 0]].astype(float), array[fresh[:, 1]].astype(float)
        middle = (a + b) / 2
        if name == "POSITION":
            middle = middles[spot]
        elif name == "NORMAL":
            middle = unit(middle) * (1 if array.dtype.kind == "f" else 32767)
        elif name == "TANGENT":
            middle = numpy.concatenate([unit(middle[:, :3]), a[:, 3:]], 1)
        elif array.dtype.kind != "f":
            middle = numpy.round(middle)
        made[name] = numpy.concatenate([array, middle.astype(array.dtype)])
    result = [faces[~hit.any(1)]]
    number = hit.sum(1)
    for corner in range(3):
        a, b, c = (faces[:, (corner + i) % 3] for i in range(3))
        ab, bc, ca = (new[:, (corner + i) % 3] for i in range(3))
        only = (number == 1) & hit[:, corner]
        result += [numpy.stack(piece, 1)[only] for piece in ((a, ab, c), (ab, b, c))]
        both = (number == 2) & ~hit[:, (corner + 2) % 3]
        result += [numpy.stack(piece, 1)[both] for piece in ((ab, b, bc), (a, ab, bc), (a, bc, c))]
    every = number == 3
    a, b, c = faces[every].T
    ab, bc, ca = new[every].T
    result += [numpy.stack(piece, 1) for piece in ((a, ab, ca), (ab, b, bc), (ca, bc, c), (ab, bc, ca))]
    return made, numpy.concatenate(result)


def sizes(scene):
    """How large every mesh is shown."""
    found = {}

    def walk(index, scale):
        node = scene["nodes"][index]
        if "matrix" in node:
            scale *= numpy.linalg.norm(node["matrix"][:3])
        scale *= max(map(abs, node.get("scale", (1, 1, 1))))
        if "mesh" in node:
            found[node["mesh"]] = max(found.get(node["mesh"], 0), scale)
        for child in node.get("children", []):
            walk(child, scale)

    for index in scene["scenes"][scene.get("scene", 0)]["nodes"]:
        walk(index, 1.0)
    return found


def smoother(scene, blob, gap, wanted=lambda material: True, passes=PASSES, near=None):
    """Rounds every mesh of a scene. Returns the new arrays by accessor and the count of triangles before and after."""
    fresh, before, after = {}, 0, 0
    names = [material.get("name", "") for material in scene.get("materials", [])]
    for number, scale in sizes(scene).items():
        parts = [part for part in scene["meshes"][number]["primitives"] if part.get("mode", 4) == 4 and "indices" in part and "NORMAL" in part["attributes"] and "JOINTS_0" not in part["attributes"] and "targets" not in part and wanted(names[part["material"]] if "material" in part else "")]
        work = [({name: values(scene, blob, index) for name, index in part["attributes"].items()}, values(scene, blob, part["indices"]).reshape(-1, 3).astype(int)) for part in parts]
        before += sum(len(faces) for _, faces in work)
        changed = False
        for _ in range(passes if work else 0):
            shift = numpy.cumsum([0] + [len(arrays["POSITION"]) for arrays, _ in work])
            places = numpy.concatenate([arrays["POSITION"] for arrays, _ in work]).astype(float)
            # Whole numbers have the same direction
            normals = unit(numpy.concatenate([arrays["NORMAL"] for arrays, _ in work]).astype(float))
            faces = numpy.concatenate([faces + start for (_, faces), start in zip(work, shift)])
            weld, edges, middles = bends(places, normals, faces, scale, gap)
            if near:
                edges, middles = edges[near(middles)], middles[near(middles)]
            if not len(edges):
                break
            changed = True
            # The corner numbers of the weld go over all parts, so the keys need its full length
            work = [split(arrays, faces, Welded(weld[start:end], len(weld)), edges, middles) for (arrays, faces), start, end in zip(work, shift, shift[1:])]
        after += sum(len(faces) for _, faces in work)
        if changed:
            for part, (arrays, faces) in zip(parts, work):
                fresh[id(part)] = (part, arrays, faces)
    return fresh, before, after


class Welded:
    """The weld of one part that still knows how many corners the whole mesh has."""

    def __init__(self, numbers, whole):
        self.numbers, self.whole = numbers, whole

    def __getitem__(self, index):
        return self.numbers[index]

    def __len__(self):
        return self.whole


def compact(scene, blob, fresh):
    """Normals as whole numbers of 16 bits. The eye sees no difference, and the file gets much smaller."""
    for mesh in scene["meshes"]:
        for part in mesh["primitives"]:
            index = part["attributes"].get("NORMAL")
            if index is None or scene["accessors"][index]["componentType"] != 5126:
                continue
            if id(part) not in fresh:
                fresh[id(part)] = (part, {name: values(scene, blob, number) for name, number in part["attributes"].items()}, values(scene, blob, part["indices"]).reshape(-1, 3).astype(int))
            arrays = fresh[id(part)][1]
            arrays["NORMAL"] = numpy.round(unit(arrays["NORMAL"].astype(float)) * 32767).astype("<i2")
    # The standard also wants this name in "extensionsRequired". Godot 4.8 reads such normals, but refuses a file that says so.
    scene["extensionsUsed"] = sorted({*scene.get("extensionsUsed", []), "KHR_mesh_quantization"})


def write(path, scene, blob, fresh):
    views, accessors, data = [], [], bytearray()

    def store(raw, view):
        data.extend(b"\0" * (-len(data) % 4))
        views.append({**view, "buffer": 0, "byteOffset": len(data), "byteLength": len(raw)})
        data.extend(raw)
        return len(views) - 1

    moved = {}

    def old_view(index):
        if index not in moved:
            view = scene["bufferViews"][index]
            start = view.get("byteOffset", 0)
            moved[index] = store(blob[start:start + view["byteLength"]], {key: view[key] for key in view if key not in ("buffer", "byteOffset", "byteLength")})
        return moved[index]

    kept = {}

    def old_accessor(index):
        if index not in kept:
            accessor = dict(scene["accessors"][index])
            if "bufferView" in accessor:
                accessor["bufferView"] = old_view(accessor["bufferView"])
            accessors.append(accessor)
            kept[index] = len(accessors) - 1
        return kept[index]

    def new_accessor(array, like, target):
        accessor = {key: value for key, value in scene["accessors"][like].items() if key not in ("bufferView", "byteOffset", "min", "max", "sparse")}
        step = array.itemsize * array.shape[1]
        if target == 34962 and step % 4:
            wide = numpy.zeros((len(array), step + -step % 4), "u1")
            wide[:, :step] = array.view("u1").reshape(len(array), -1)
            accessor.update(bufferView=store(wide.tobytes(), {"target": target, "byteStride": wide.shape[1]}))
        else:
            accessor.update(bufferView=store(array.tobytes(), {"target": target}))
        if target == 34962 and array.dtype == numpy.dtype("<i2"):
            accessor.update(componentType=5122, normalized=True)
        accessor.update(count=len(array), min=array.min(0).tolist(), max=array.max(0).tolist())
        accessors.append(accessor)
        return len(accessors) - 1

    for mesh in scene["meshes"]:
        for part in mesh["primitives"]:
            if id(part) in fresh:
                _, arrays, faces = fresh[id(part)]
                part["attributes"] = {name: new_accessor(arrays[name], index, 34962) for name, index in part["attributes"].items()}
                numbers = faces.reshape(-1, 1).astype("<u2" if len(arrays["POSITION"]) < 65536 else "<u4")
                like = part["indices"]
                part["indices"] = new_accessor(numbers, like, 34963)
                accessors[-1]["componentType"] = 5123 if numbers.itemsize == 2 else 5125
            else:
                part["attributes"] = {name: old_accessor(index) for name, index in part["attributes"].items()}
                if "indices" in part:
                    part["indices"] = old_accessor(part["indices"])
                for target in part.get("targets", []):
                    target.update({name: old_accessor(index) for name, index in target.items()})
    for skin in scene.get("skins", []):
        if "inverseBindMatrices" in skin:
            skin["inverseBindMatrices"] = old_accessor(skin["inverseBindMatrices"])
    for animation in scene.get("animations", []):
        for sampler in animation["samplers"]:
            sampler["input"], sampler["output"] = old_accessor(sampler["input"]), old_accessor(sampler["output"])
    for image in scene.get("images", []):
        if "bufferView" in image:
            image["bufferView"] = old_view(image["bufferView"])
    data.extend(b"\0" * (-len(data) % 4))
    scene.update(accessors=accessors, bufferViews=views, buffers=[{"byteLength": len(data)}])
    text = json.dumps(scene, separators=(",", ":")).encode()
    text += b" " * (-len(text) % 4)
    with open(path, "wb") as file:
        file.write(struct.pack("<4sII", b"glTF", 2, 28 + len(text) + len(data)) + struct.pack("<I4s", len(text), b"JSON") + text + struct.pack("<I4s", len(data), b"BIN\0") + data)


def finish_map(path):
    """The finest rounding that the limit of triangles allows."""
    scene, blob = read(path)
    whole = sum(scene["accessors"][part["indices"]]["count"] // 3 for mesh in scene["meshes"] for part in mesh["primitives"])

    def wanted(material):
        return material.split(":")[-1] in MAP_PARTS

    def near(places):
        return (numpy.abs(places[:, [0, 2]]) < MAP_REACH).all(1) & (places[:, 1] < MAP_HEIGHT)

    for gap in MAP_GAPS:
        fresh, before, after = smoother(scene, blob, gap, wanted, 1, near)
        if whole - before + after < MAP_TRIANGLES:
            break
    else:
        fresh, before, after = {}, 0, 0
    compact(scene, blob, fresh)
    write(path, scene, blob, fresh)
    print(path.split("/")[-1], f"{gap} mm:" if fresh and after else "not rounded:", whole, "->", whole - before + after, "triangles", round(os.path.getsize(path) / 1e6, 2), "MB")


def main():
    if "--map" in sys.argv:
        for path in sys.argv[2:]:
            finish_map(path)
        return
    dry = "--dry" in sys.argv
    gap, *paths = [word for word in sys.argv[1:] if word != "--dry"]
    for path in paths:
        scene, blob = read(path)
        fresh, before, after = smoother(scene, blob, float(gap))
        print(path.split("/")[-1], before, "->", after)
        if fresh and not dry:
            write(path, scene, blob, fresh)


if __name__ == "__main__":
    main()
