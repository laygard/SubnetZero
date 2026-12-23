"""Makes human.npz, the body below the clothes, from the free base mesh of MakeHuman. Only needed again if the body should change.

Usage: python human_prepare.py <folder "data" of MPFB>
Source: https://github.com/makehumancommunity/mpfb2, folder src/mpfb/data. Only data that is released as CC0 is read:
the base mesh, the shapes for sex, age, muscles and proportions, and the weights for a skeleton. No code is used.
"""
import gzip
import json
import os
import sys

import numpy

HEIGHT = 1.735  # without boots, meters
# The mix of shapes has short upper arms and long hands, compared with measured adults.
LONGER_ARM, HAND = 0.03, 0.94
SHAPES = {
    "macrodetails/african-male-young": 1 / 3, "macrodetails/asian-male-young": 1 / 3, "macrodetails/caucasian-male-young": 1 / 3,
    "macrodetails/universal-male-young-averagemuscle-averageweight": 0.35, "macrodetails/universal-male-young-maxmuscle-averageweight": 0.65,
    "macrodetails/proportions/male-young-averagemuscle-averageweight-idealproportions": 0.2, "macrodetails/proportions/male-young-maxmuscle-averageweight-idealproportions": 0.4,
}
# Names of the bones there and here.
BONES = {"pelvis": "hips", "spine_01": "spine", "spine_02": "spine_2", "spine_03": "chest", "neck_01": "neck", "head": "head", "Root": "hips"}
for there, here in (("clavicle", "shoulder"), ("upperarm", "upper_arm"), ("lowerarm", "lower_arm"), ("hand", "hand"), ("thigh", "upper_leg"), ("calf", "lower_leg"), ("foot", "foot"), ("ball", "toe")):
    BONES.update({f"{there}_{side}": f"{here}_{side}" for side in "lr"})
for finger in ("thumb", "index", "middle", "ring", "pinky"):
    BONES.update({f"{finger}_0{i}_{side}": f"hand_{finger}_{i}_{side}" for side in "lr" for i in (1, 2, 3)})


def turned(points):
    """From y up and z to the front to z up and y to the front. The left side stays at negative x."""
    return numpy.stack([-points[:, 0], points[:, 2], points[:, 1]], axis=1) * 0.1


def main():
    folder = sys.argv[1]
    points, texture, faces, corners, groups, members, name = [], [], [], [], [], {}, ""
    with open(os.path.join(folder, "3dobjs", "base.obj")) as file:
        for line in file:
            kind, _, rest = line.strip().partition(" ")
            if kind == "v":
                points.append([float(v) for v in rest.split()])
            elif kind == "vt":
                texture.append([float(v) for v in rest.split()[:2]])
            elif kind == "g":
                name = rest
            elif kind == "f":
                pairs = [tuple(int(v) - 1 for v in corner.split("/")[:2]) for corner in rest.split()]
                members.setdefault(name, set()).update(a for a, _ in pairs)
                if name in ("body", "helper-l-eye", "helper-r-eye"):
                    faces.append([a for a, _ in pairs])
                    corners.append([b for _, b in pairs])
                    groups.append(0 if name == "body" else 1)
    points = numpy.array(points)
    for shape, share in SHAPES.items():
        with gzip.open(os.path.join(folder, "targets", shape + ".target.gz"), "rt") as file:
            for line in file:
                if line.strip() and not line.startswith("#"):
                    index, *way = line.split()
                    points[int(index)] += share * numpy.array([float(v) for v in way])
    points = turned(points)
    body = numpy.array(sorted(members["body"]))
    points[:, 2] -= points[body, 2].min()
    points *= HEIGHT / points[body, 2].max()
    with open(os.path.join(folder, "rigs", "standard", "weights.game_engine.json")) as file:
        source = json.load(file)
    assert source["license"] == "CC0"
    # Markers of joints have no weights, they belong to the arm if they lie there.
    belongs = numpy.ones(len(points))
    belongs[body] = 0
    for bone, entries in source["weights"].items():
        if bone.startswith(("upperarm", "lowerarm", "hand", "thumb", "index", "middle", "ring", "pinky")):
            for index, amount in entries:
                belongs[index] += amount if index in members["body"] else 0
    for side in "lr":
        shoulder, elbow, wrist = (points[sorted(members[f"joint-{side}-{key}"])].mean(axis=0) for key in ("shoulder", "elbow", "hand"))
        way = (elbow - shoulder) / numpy.linalg.norm(elbow - shoulder)
        sign = numpy.sign(shoulder[0])
        # Every point of the arm in one coordinate: 0 at the shoulder, 1 at the elbow, more below it.
        share = numpy.clip((points - shoulder) @ way / numpy.linalg.norm(elbow - shoulder), 0, 1)
        lower = (wrist - elbow) / numpy.linalg.norm(wrist - elbow)
        beyond = (points - wrist) @ lower
        arm = (points[:, 0] * sign > abs(shoulder[0]) - 0.03) & (points[:, 2] > 0.6 * points[:, 2].max() * 0.85)
        # The palm begins gently, so that the wrist does not get a step.
        small = 1 - (1 - HAND) * numpy.clip(beyond / 0.04, 0, 1)
        points = numpy.where((arm & (beyond > 0) & (belongs > 0.5))[:, None], wrist + (points - wrist) * small[:, None], points)
        points = points + numpy.where(arm, share * numpy.minimum(belongs, 1), 0)[:, None] * way * LONGER_ARM
    joints = {key[6:]: points[sorted(places)].mean(axis=0) for key, places in members.items() if key.startswith("joint-")}
    # Hips above the feet.
    middle = joints["l-ankle"][1] * 0.5 + joints["r-ankle"][1] * 0.5
    points[:, 1] -= middle
    joints = {key: place - (0, middle, 0) for key, place in joints.items()}

    used = sorted({index for face in faces for index in face})
    place = {old: new for new, old in enumerate(used)}
    names = sorted(set(BONES.values()))
    weights = numpy.zeros((len(used), len(names)), numpy.float32)
    for bone, entries in source["weights"].items():
        column = names.index(BONES[bone])
        for index, share in entries:
            if index in place:
                weights[place[index], column] += share
    for index in used:
        if groups and index in members["helper-l-eye"] | members["helper-r-eye"]:
            weights[place[index]] = 0
            weights[place[index], names.index("head")] = 1
    with open(os.path.join(folder, "rigs", "standard", "rig.game_engine.json")) as file:
        rig = json.load(file)

    def end(description):
        if description["strategy"] == "CUBE":
            return joints[description["cube_name"][6:]]
        return points[description["vertex_indices"] if "vertex_indices" in description else [description["vertex_index"]]].mean(axis=0)

    rig = {BONES[bone]: (end(entry["head"]), end(entry["tail"])) for bone, entry in rig.get("bones", rig).items() if bone in BONES and bone != "Root"}
    weights /= numpy.maximum(weights.sum(axis=1, keepdims=True), 1e-6)
    target = os.path.join(os.path.dirname(os.path.abspath(__file__)), "human.npz")
    texture = numpy.array(texture)
    numpy.savez_compressed(
        target, points=points[used].astype(numpy.float32), faces=numpy.array([[place[i] for i in (face if len(face) == 4 else [*face, face[-1]])] for face in faces], numpy.int32),
        eyes=numpy.array(groups, numpy.int8), picture=numpy.array([[texture[i] for i in (corner if len(corner) == 4 else [*corner, corner[-1]])] for corner in corners], numpy.float32),
        bones=numpy.array(names), ends=numpy.array([rig[bone] for bone in names], numpy.float32), weights=weights.astype(numpy.float16), joint_names=numpy.array(sorted(joints)), joints=numpy.array([joints[key] for key in sorted(joints)], numpy.float32))
    print(target, os.path.getsize(target) // 1024, "KB,", len(used), "points")


if __name__ == "__main__":
    main()
