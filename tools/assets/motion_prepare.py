"""Makes motion.npz from the free animations of Mesh2Motion. Only needed again if other clips should be used.

Usage: python motion_prepare.py <folder static/assets/human/animations of mesh2motion-app>
Source: https://github.com/Mesh2Motion/mesh2motion-app, released as CC0 (LICENSE-CC0.MD there). No code of it is used.
Stored are, for every frame, how far each bone is turned from its rest pose and where the hips and ankles are.
"""
import json
import math
import os
import struct
import sys

import numpy

RATE = 30
CLIPS = ("rifle-idle", "rifle-walk", "rifle-run", "walk-backwards", "strafe-left", "strafe-right", "jog", "sprint", "crouch-idle", "crouch-walk", "jump-air",
         "death-a", "death-b", "death-c", "death-d", "hit-chest", "hit-head", "grenade-throw", "rifle-reload", "pistol-reload")
BONES = {"pelvis": "hips", "spine_01": "spine", "spine_02": "spine_2", "spine_03": "chest", "neck_01": "neck", "head": "head"}
for there, here in (("clavicle", "shoulder"), ("upperarm", "upper_arm"), ("lowerarm", "lower_arm"), ("hand", "hand"), ("thigh", "upper_leg"), ("calf", "lower_leg"), ("foot", "foot"), ("ball", "toe")):
    BONES.update({f"{there}_{side}": f"{here}_{side}" for side in "lr"})
KINDS = {5126: numpy.float32, 5123: numpy.uint16, 5121: numpy.uint8, 5125: numpy.uint32, 5122: numpy.int16, 5120: numpy.int8}
# From y up and z to the front to z up and y to the front.
TURN = numpy.array([[-1, 0, 0], [0, 0, 1], [0, 1, 0]], float)


def matrix(q):
    x, y, z, w = numpy.moveaxis(numpy.asarray(q, float) / numpy.linalg.norm(q, axis=-1, keepdims=True), -1, 0)
    return numpy.moveaxis(numpy.array([[1 - 2 * (y * y + z * z), 2 * (x * y - z * w), 2 * (x * z + y * w)], [2 * (x * y + z * w), 1 - 2 * (x * x + z * z), 2 * (y * z - x * w)],
                                       [2 * (x * z - y * w), 2 * (y * z + x * w), 1 - 2 * (x * x + y * y)]]), (0, 1), (-2, -1))


def unpack(data, count, stride):
    """The part "ATTRIBUTES" of the glTF extension EXT_meshopt_compression: bytes of equal place are stored as differences in groups of 16."""
    assert data[0] == 0xA0
    result = numpy.zeros((count, stride), numpy.uint8)
    last = numpy.frombuffer(data[len(data) - stride:], numpy.uint8).astype(int)
    block = min((8192 // stride) & ~15, 256)
    at = 1
    for start in range(0, count, block):
        number = min(block, count - start)
        groups = (number + 15) // 16
        for place in range(stride):
            head, at = data[at:at + (groups + 3) // 4], at + (groups + 3) // 4
            steps = []
            for group in range(groups):
                bits = (0, 2, 4, 8)[head[group // 4] >> (group % 4 * 2) & 3]
                if bits == 0:
                    steps += [0] * 16
                elif bits == 8:
                    steps += data[at:at + 16]
                    at += 16
                else:
                    small = [byte >> shift & (1 << bits) - 1 for byte in data[at:at + 2 * bits] for shift in range(8 - bits, -1, -bits)]
                    at += 2 * bits
                    for value in small:
                        if value == (1 << bits) - 1:
                            value, at = data[at], at + 1
                        steps.append(value)
            steps = numpy.array(steps[:number])
            steps = (steps >> 1) ^ -(steps & 1)
            line = (last[place] + numpy.cumsum(steps)) & 255
            result[start:start + number, place], last[place] = line, line[-1]
    return result.tobytes()


def quaternions(data):
    """The filter for turns: the largest part is left out and calculated."""
    rows = numpy.frombuffer(data, numpy.int16).reshape(-1, 4)
    three = rows[:, :3] * (math.sqrt(0.5) / (rows[:, 3] | 3))[:, None]
    result, missing = numpy.zeros((len(rows), 4)), rows[:, 3] & 3
    for k in range(3):
        result[numpy.arange(len(rows)), (missing + k + 1) & 3] = three[:, k]
    result[numpy.arange(len(rows)), missing] = numpy.sqrt(numpy.maximum(1 - (three ** 2).sum(axis=1), 0))
    return numpy.round(result * 32767).astype(numpy.int16).tobytes()


def numbers(data):
    """The filter for places: 8 bits for the exponent, 24 bits for the value."""
    rows = numpy.frombuffer(data, numpy.int32)
    return numpy.ldexp(((rows << 8) >> 8).astype(numpy.float32), rows >> 24).astype(numpy.float32).tobytes()


FILTERS = {"NONE": lambda data: data, "QUATERNION": quaternions, "EXPONENTIAL": numbers}


def read(path):
    data = open(path, "rb").read()
    size = struct.unpack("<I", data[12:16])[0]
    scene, binary = json.loads(data[20:20 + size]), data[28 + size:]
    views = {}

    def view_of(number):
        if number not in views:
            view = scene["bufferViews"][number]
            packed = view.get("extensions", {}).get("EXT_meshopt_compression")
            if packed:
                assert packed["mode"] == "ATTRIBUTES" and packed.get("filter", "NONE") in FILTERS
                plain = unpack(binary[packed.get("byteOffset", 0):packed.get("byteOffset", 0) + packed["byteLength"]], packed["count"], packed["byteStride"])
                views[number] = (FILTERS[packed.get("filter", "NONE")](plain), packed["byteStride"])
            else:
                views[number] = (binary[view.get("byteOffset", 0):view.get("byteOffset", 0) + view["byteLength"]], view.get("byteStride"))
        return views[number]

    def values(index):
        entry = scene["accessors"][index]
        content, stride = view_of(entry["bufferView"])
        width = {"SCALAR": 1, "VEC3": 3, "VEC4": 4, "MAT4": 16}[entry["type"]]
        kind = KINDS[entry["componentType"]]
        size_ = numpy.dtype(kind).itemsize
        rows = numpy.ndarray((entry["count"], width), kind, content, entry.get("byteOffset", 0), (stride if stride and stride >= size_ * width else size_ * width, size_))
        result = rows.astype(float)
        return numpy.maximum(result / numpy.iinfo(kind).max, -1) if entry.get("normalized") else result

    nodes, parents = scene["nodes"], {child: i for i, node in enumerate(scene["nodes"]) for child in node.get("children", [])}
    animation = scene["animations"][0]
    length = max(values(sampler["input"]).max() for sampler in animation["samplers"])
    times = numpy.arange(round(length * RATE) + 1) / RATE
    turns = {i: numpy.repeat(numpy.array([node.get("rotation", (0, 0, 0, 1))], float), len(times), 0) for i, node in enumerate(nodes)}
    places = {i: numpy.repeat(numpy.array([node.get("translation", (0, 0, 0))], float), len(times), 0) for i, node in enumerate(nodes)}
    for channel in animation["channels"]:
        sampler = animation["samplers"][channel["sampler"]]
        keys, data_ = values(sampler["input"])[:, 0], values(sampler["output"])
        if channel["target"]["path"] == "rotation":
            for i in range(1, len(data_)):
                data_[i] *= -1 if data_[i] @ data_[i - 1] < 0 else 1
        table = numpy.stack([numpy.interp(times, keys, data_[:, k]) for k in range(data_.shape[1])], axis=1)
        if channel["target"]["path"] == "rotation":
            turns[channel["target"]["node"]] = table
        elif channel["target"]["path"] == "translation":
            places[channel["target"]["node"]] = table
    ready = {}

    def whole(i):
        if i not in ready:
            turn, place = matrix(turns[i]), places[i]
            if i in parents:
                above, at = whole(parents[i])
                turn, place = above @ turn, at + numpy.einsum("nij,nj->ni", above, place)
            ready[i] = (turn, place)
        return ready[i]

    skin = scene["skins"][0]
    rest = {joint: numpy.linalg.inv(m.reshape(4, 4).T) for joint, m in zip(skin["joints"], values(skin["inverseBindMatrices"]))}
    result, start, place = {}, {}, {}
    for joint in skin["joints"]:
        if nodes[joint]["name"] in BONES:
            name = BONES[nodes[joint]["name"]]
            base = rest[joint][:3, :3] / numpy.linalg.norm(rest[joint][:3, :3], axis=0)
            result[name] = TURN @ whole(joint)[0] @ base.T @ TURN.T
            place[name] = whole(joint)[1] @ TURN.T
            start[name] = TURN @ rest[joint][:3, 3]
    return result, place, start


def main():
    stored = {}
    for clip in CLIPS:
        turns, places, start = read(os.path.join(sys.argv[1], clip + ".glb"))
        names = sorted(turns)
        stored["names"], stored["rest"] = numpy.array(names), numpy.array([start[name] for name in names], numpy.float32)
        stored[clip + "/turns"] = numpy.stack([turns[name] for name in names], axis=1).astype(numpy.float16)
        stored[clip + "/places"] = numpy.stack([places[name] for name in names], axis=1).astype(numpy.float32)
        hips, foot, other = places["hips"], places["foot_r"], places["foot_l"]
        speed = numpy.gradient(foot[:, 1]) * RATE
        low = foot[:, 2] < foot[:, 2].min() + 0.03
        gap = max(numpy.abs(turns[name][0] - turns[name][-1]).max() for name in names)
        print(f"{clip:16s}{len(hips) - 1:4d} frames  hips {hips[0].round(2)} way {numpy.ptp(hips, axis=0).round(2)}  foot on the ground {speed[low].mean():6.2f} m/s  sideways {(numpy.gradient(foot[:, 0]) * RATE)[low].mean():6.2f}  gap of the loop {gap:.2f}")
        del other
    target = os.path.join(os.path.dirname(os.path.abspath(__file__)), "motion.npz")
    numpy.savez_compressed(target, **stored)
    print(target, os.path.getsize(target) // 1024, "KB")
    print({name: place.round(2).tolist() for name, place in zip(stored["names"], stored["rest"])})


if __name__ == "__main__":
    main()
