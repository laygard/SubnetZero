"""Builds the visible part of a map from its collision boxes: walls get plinths and pillars, crates get frames and so on.

Usage: python maps.py <map.json> <output.glb> [samples]
With samples the model also gets traces of weather and soft light in its corners, like the big maps.
Materials are only names such as "base:brick". The game replaces them by the materials of the mods.
"""
import json
import math
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from modeling import *  # noqa: E402,F403


def material(name, color=(0.5, 0.5, 0.5)):
    found = bpy.data.materials.get(name)
    if found is None:
        found = bpy.data.materials.new(name)
        found.use_nodes = True
        found.node_tree.nodes["Principled BSDF"].inputs["Base Color"].default_value = (*color, 1)
    return found


def solid(low, high, name, bevel=0.012):
    """Box between two corners, given in the coordinates of the game (y up)."""
    low, high = [min(a, b) for a, b in zip(low, high)], [max(a, b) for a, b in zip(low, high)]
    size = [b - a for a, b in zip(low, high)]
    center = [(a + b) / 2 for a, b in zip(low, high)]
    return box((center[0], -center[2], center[1]), (size[0], size[2], size[1]), material(name), min(bevel, min(size) * 0.3), segments=1)


def pipe(a, b, radius, name):
    a, b = Vector((a[0], -a[2], a[1])), Vector((b[0], -b[2], b[1]))
    way = b - a
    item = lathe([(0, radius), (way.length, radius)], 0, material(name), sides=14)
    item.data.transform(Matrix.Translation(a) @ Vector((0, 1, 0)).rotation_difference(way).to_matrix().to_4x4())
    return item


class Frame:
    """Local view of a box: along its longer horizontal side, across, and up."""

    def __init__(self, low, high):
        self.low, self.high = low, high
        self.turned = high[2] - low[2] > high[0] - low[0]
        self.length = (high[2] - low[2]) if self.turned else (high[0] - low[0])
        self.width = (high[0] - low[0]) if self.turned else (high[2] - low[2])

    def point(self, along, up, across):
        base = self.low
        return (base[0] + across, base[1] + up, base[2] + along) if self.turned else (base[0] + along, base[1] + up, base[2] + across)

    def part(self, a, b, name, bevel=0.012):
        return solid(self.point(*a), self.point(*b), name, bevel)


def outer_wall(low, high, inside):
    frame = Frame(low, high)
    height = high[1] - low[1]
    ground = -low[1]
    # Side that faces the arena
    face = frame.width if inside > 0 else 0
    out = 1 if inside > 0 else -1
    parts = [
        frame.part((0, 0, 0), (frame.length, height - 0.2, frame.width), "base:brick"),
        frame.part((0, height - 0.2, -0.06), (frame.length, height, frame.width + 0.06), "base:concrete", 0.02),
        frame.part((0, ground, face - 0.02 * out), (frame.length, ground + 0.65, face + 0.05 * out), "base:concrete", 0.02),
        frame.part((0, ground + 3.6, face - 0.02 * out), (frame.length, ground + 3.85, face + 0.045 * out), "base:concrete", 0.015),
    ]
    count = max(2, round(frame.length / 6))
    for i in range(1, count):
        x = i * frame.length / count
        parts.append(frame.part((x - 0.3, ground, face - 0.02 * out), (x + 0.3, height - 0.2, face + 0.1 * out), "base:concrete", 0.02))
        if i % 2 == 0:
            side = x + 0.5
            parts.append(pipe(frame.point(side, ground + 0.1, face + 0.09 * out), frame.point(side, height - 0.25, face + 0.09 * out), 0.05, "base:trim"))
            for h in (0.6, 2.4, 4.2):
                if ground + h < height - 0.3:
                    parts.append(frame.part((side - 0.075, ground + h, face), (side + 0.075, ground + h + 0.05, face + 0.15 * out), "base:trim", 0.004))
    return parts


def crate(low, high):
    beam, depth = 0.075, 0.02
    parts = [solid([v + depth for v in low], [v - depth for v in high], "base:crate", 0.004)]
    for axis in range(3):
        others = [i for i in range(3) if i != axis]
        for first in (0, 1):
            for second in (0, 1):
                a, b = list(low), list(high)
                for other, end in zip(others, (first, second)):
                    a[other] = high[other] - beam if end else low[other]
                    b[other] = high[other] if end else low[other] + beam
                parts.append(solid(a, b, "base:trim", 0.006))
    if min(high[i] - low[i] for i in range(3)) > 1.1:
        middle = (low[1] + high[1]) / 2
        parts += [solid((low[0], middle - 0.04, low[2]), (high[0], middle + 0.04, high[2]), "base:trim", 0.006)]
    return parts


def partition(low, high):
    """Free standing wall with plaster."""
    frame = Frame(low, high)
    height = high[1] - low[1]
    return [
        frame.part((0.03, 0, 0.03), (frame.length - 0.03, height - 0.12, frame.width - 0.03), "base:plaster"),
        frame.part((0, height - 0.12, 0), (frame.length, height, frame.width), "base:concrete", 0.02),
        frame.part((0, 0, 0), (frame.length, 0.35, frame.width), "base:concrete", 0.02),
        frame.part((0, 0, 0.01), (0.22, height - 0.1, frame.width - 0.01), "base:concrete", 0.015),
        frame.part((frame.length - 0.22, 0, 0.01), (frame.length, height - 0.1, frame.width - 0.01), "base:concrete", 0.015),
    ]


def barrier(low, high):
    """Low cover made of ribbed metal plates."""
    frame = Frame(low, high)
    height = high[1] - low[1]
    parts = [frame.part((0.04, 0.03, 0.05), (frame.length - 0.04, height - 0.03, frame.width - 0.05), "base:cover", 0.01)]
    for up in (0, height - 0.08):
        parts.append(frame.part((0, up, 0), (frame.length, up + 0.08, frame.width), "base:trim", 0.01))
    count = max(2, round(frame.length / 0.62))
    for i in range(count + 1):
        x = min(max(i * frame.length / count, 0.05), frame.length - 0.05)
        parts.append(frame.part((x - 0.05, 0.04, 0.008), (x + 0.05, height - 0.04, frame.width - 0.008), "base:trim", 0.008))
    for i in range(count):
        a, b = (i + 0.3) * frame.length / count, (i + 0.7) * frame.length / count
        parts.append(frame.part((a, 0.2, 0.032), (b, height - 0.2, frame.width - 0.032), "base:cover", 0.014))
    return parts


def concrete_block(low, high):
    parts = [solid(low, high, "base:platform", 0.015)]
    if min(high[0] - low[0], high[2] - low[2]) < 0.5:
        # Stairs: a metal strip protects the edge.
        parts.append(solid((low[0] + 0.02, high[1] - 0.03, low[2] - 0.004), (high[0] - 0.02, high[1] + 0.004, low[2] + 0.05), "base:trim", 0.004))
        parts.append(solid((low[0] + 0.02, high[1] - 0.03, high[2] - 0.05), (high[0] - 0.02, high[1] + 0.004, high[2] + 0.004), "base:trim", 0.004))
        return parts
    for axis, other in ((0, 2), (2, 0)):
        for end in (0, 1):
            a, b = [low[0] - 0.012, high[1] - 0.14, low[2] - 0.012], [high[0] + 0.012, high[1] + 0.004, high[2] + 0.012]
            if end:
                a[other] = high[other] - 0.1
            else:
                b[other] = low[other] + 0.1
            parts.append(solid(a, b, "base:trim", 0.006))
    return parts


def pillar(low, high):
    parts = [solid((low[0] + 0.05, low[1], low[2] + 0.05), (high[0] - 0.05, high[1], high[2] - 0.05), "base:pillar", 0.06)]
    parts.append(solid(low, (high[0], low[1] + 0.4, high[2]), "base:concrete", 0.03))
    parts.append(solid((low[0], high[1] - 0.3, low[2]), high, "base:concrete", 0.03))
    return parts


def post(low, high):
    """Steel leg that carries something, with plates at both ends."""
    parts = [solid((low[0] + 0.02, low[1], low[2] + 0.02), (high[0] - 0.02, high[1], high[2] - 0.02), "base:trim", 0.008)]
    for up in (low[1], high[1] - 0.015):
        parts.append(solid((low[0], up, low[2]), (high[0], up + 0.015, high[2]), "base:trim", 0.004))
    return parts


def container(low, high, skin):
    """Freight container with ribbed walls and doors at one end."""
    frame = Frame(low, high)
    height = high[1] - low[1]
    parts = [frame.part((0.05, 0.06, 0.06), (frame.length - 0.05, height - 0.05, frame.width - 0.06), skin, 0.01)]
    for up in (0, height - 0.12):
        for across in (0, frame.width - 0.12):
            parts.append(frame.part((0, up, across), (frame.length, up + 0.12, across + 0.12), skin, 0.012))
        for along in (0, frame.length - 0.12):
            parts.append(frame.part((along, up, 0), (along + 0.12, up + 0.12, frame.width), skin, 0.012))
    for along in (0, frame.length - 0.14):
        for across in (0, frame.width - 0.14):
            parts.append(frame.part((along, 0, across), (along + 0.14, height, across + 0.14), skin, 0.015))
    count = round((frame.length - 0.3) / 0.28)
    for i in range(count):
        x = 0.2 + (i + 0.25) * (frame.length - 0.4) / count
        parts.append(frame.part((x, 0.11, 0.022), (x + 0.14, height - 0.11, frame.width - 0.022), skin, 0.02))
    for across in (0.45, 0.95, frame.width - 0.95, frame.width - 0.45):
        parts.append(pipe(frame.point(0.03, 0.1, across), frame.point(0.03, height - 0.1, across), 0.02, "base:trim"))
        parts.append(frame.part((0.01, 1.05, across - 0.02), (0.05, 1.1, across + 0.22), "base:trim", 0.004))
    return parts


def building(low, high):
    """Solid house: plinth, corner pillars, a roof edge and dark windows on all sides."""
    height = high[1] - low[1]
    parts = [
        solid(low, (high[0], high[1] - 0.25, high[2]), "base:building", 0.02),
        solid((low[0] - 0.05, low[1], low[2] - 0.05), (high[0] + 0.05, low[1] + 0.55, high[2] + 0.05), "base:concrete", 0.02),
        solid((low[0] - 0.12, high[1] - 0.3, low[2] - 0.12), (high[0] + 0.12, high[1], high[2] + 0.12), "base:concrete", 0.03),
        solid((low[0] - 0.04, low[1] + 3.0, low[2] - 0.04), (high[0] + 0.04, low[1] + 3.18, high[2] + 0.04), "base:concrete", 0.015),
    ]
    for x in (0, 1):
        for z in (0, 1):
            corner = (high[0] if x else low[0], high[2] if z else low[2])
            parts.append(solid((corner[0] - 0.3 + 0.24 * (x * 2 - 1) * -1 - 0.06, low[1], corner[1] - 0.3 + 0.24 * (z * 2 - 1) * -1 - 0.06),
                               (corner[0] + 0.3 + 0.24 * (x * 2 - 1) * -1 + 0.06, high[1] - 0.3, corner[1] + 0.3 + 0.24 * (z * 2 - 1) * -1 + 0.06), "base:concrete", 0.02))
    for axis, other in ((0, 2), (2, 0)):
        length = high[axis] - low[axis]
        count = int((length - 1.2) // 2.6)
        for end in (0, 1):
            wall = high[other] if end else low[other]
            out = 1 if end else -1
            for i in range(count):
                middle = low[axis] + (i + 0.5) * length / count
                for bottom, top in ((1.25, 2.6), (3.6, min(4.9, height - 0.6))):
                    if top - bottom < 0.7:
                        continue

                    def part(a, b, depth, name, bevel=0.01):
                        p, q = [0, low[1] + a[1], 0], [0, low[1] + b[1], 0]
                        p[axis], q[axis] = middle + a[0], middle + b[0]
                        p[other], q[other] = wall - 0.03 * out, wall + depth * out
                        parts.append(solid(p, q, name, bevel))

                    part((-0.75, bottom), (0.75, top), 0.012, "base:glass", 0.002)
                    part((-0.88, bottom - 0.12), (0.88, bottom), 0.1, "base:concrete")
                    part((-0.82, top), (0.82, top + 0.09), 0.06, "base:concrete")
                    for x in (-0.79, -0.025, 0.74):
                        part((x, bottom), (x + 0.05, top), 0.045, "base:trim", 0.004)
                    part((-0.75, (bottom + top) / 2 - 0.025), (0.75, (bottom + top) / 2 + 0.025), 0.04, "base:trim", 0.004)
    return parts


def ground_text(text, position, size):
    curve = bpy.data.curves.new("text", "FONT")
    curve.body, curve.size, curve.extrude = text, size, 0.004
    curve.align_x, curve.align_y = "CENTER", "CENTER"
    item = bpy.data.objects.new("text", curve)
    bpy.context.scene.collection.objects.link(item)
    bpy.context.view_layer.update()
    mesh = bpy.data.meshes.new_from_object(item)
    bpy.data.objects.remove(item)
    mesh.transform(Matrix.Translation((position[0], -position[2], position[1] + 0.006)))
    mesh.materials.clear()
    mesh.materials.append(material("base:paint"))
    result = bpy.data.objects.new("text", mesh)
    bpy.context.scene.collection.objects.link(result)
    return result


def outline(zone, ground):
    """Painted border around a target area."""
    (x, _, z), (w, _, d) = zone["center"], zone["size"]
    line = 0.12
    result = []
    for a, b in (((x - w / 2, z - d / 2), (x + w / 2, z - d / 2 + line)), ((x - w / 2, z + d / 2 - line), (x + w / 2, z + d / 2)),
                 ((x - w / 2, z - d / 2), (x - w / 2 + line, z + d / 2)), ((x + w / 2 - line, z - d / 2), (x + w / 2, z + d / 2))):
        result.append(solid((a[0], ground, a[1]), (b[0], ground + 0.008, b[1]), "base:paint", 0.001))
    return result


def weathered(item, data, target, samples):
    """Hands the finished body over to the tools of the big maps."""
    import numpy as np
    import map_kit as kit
    from map_finish import Weather, complete
    from map_plan import pictures
    body = item.data
    count = len(body.loops)
    vertices, normals = np.empty(len(body.vertices) * 3, np.float32), np.empty(count * 3, np.float32)
    corner = np.empty(count, np.int32)
    body.vertices.foreach_get("co", vertices)
    body.corner_normals.foreach_get("vector", normals)
    body.loops.foreach_get("vertex_index", corner)
    body.calc_loop_triangles()
    faces, slots = np.empty(len(body.loop_triangles) * 3, np.int32), np.empty(len(body.loop_triangles), np.int32)
    body.loop_triangles.foreach_get("loops", faces)
    body.loop_triangles.foreach_get("material_index", slots)

    def bodies(points, chosen):
        """Splits triangles into groups that hang together. points: numbers of their corners."""
        label = np.arange(points.max() + 1)
        while True:
            lowest = label[points].min(1)
            fresh = label.copy()
            np.minimum.at(fresh, points.ravel(), np.repeat(lowest, 3))
            if (fresh == label).all():
                break
            label = fresh
        group = label[points[:, 0]]
        order = np.argsort(group, kind="stable")
        return np.split(chosen[order], np.flatnonzero(np.diff(group[order])) + 1)

    def turned(values):
        return values.reshape(-1, 3).astype(float)[:, [0, 2, 1]] * (1, 1, -1)

    positions, normals, faces = turned(vertices)[corner], turned(normals), faces.reshape(-1, 3)
    for slot, material_slot in enumerate(item.material_slots):
        chosen = faces[slots == slot]
        if not len(chosen):
            continue
        # Corners with the same place and direction become one again, and every body becomes a part of its own.
        for body_faces in bodies(corner[chosen], chosen):
            used, fresh = np.unique(body_faces, return_inverse=True)
            key = np.round(np.concatenate([positions[used] * 2000, normals[used] * 50], 1)).astype(np.int64)
            _, first, number = np.unique(key, axis=0, return_index=True, return_inverse=True)
            kit.mesh.add(material_slot.material.name, positions[used][first], normals[used][first], number.reshape(-1)[fresh.reshape(-1)].reshape(-1, 3))
    # The outer sides of the border face away from everybody.
    size = max((e for e in data["boxes"] if e["material"] == "base:floor"), key=lambda e: e["size"][0])["size"]
    half = np.array((size[0], 0, size[2])) / 2
    for piece in kit.mesh.pieces:
        middle, way = piece["positions"][piece["faces"]].mean(1), piece["normals"][piece["faces"]].mean(1)
        away = ((np.abs(middle) > half + 0.3) & (middle * way > 0) & (np.abs(way) > 0.5))[:, [0, 2]].any(1)
        piece["faces"] = piece["faces"][~away]
    kit.mesh.pieces = [piece for piece in kit.mesh.pieces if len(piece["faces"])]
    boxes = [(np.array(e["center"], dtype=float) - np.array(e["size"]) / 2, np.array(e["center"], dtype=float) + np.array(e["size"]) / 2, e["material"].split(":")[1]) for e in data["boxes"]]
    time = Weather(boxes, half[[0, 2]])
    time.edges((186, 182, 174), ("platform",), 0.6)
    time.dirt((255, 255, 255), 0.75, 0.9, 0.55, wall=0.4)
    time.weeds(0.1, (128, 138, 78), 0.2)
    for name, number, sizes, alpha in (("damp", 16, (1.6, 3.4), 0.85), ("crackle", 14, (1.4, 2.8), 0.7), ("litter", 14, (1.0, 1.8), 0.9), ("joints", 14, (0.9, 1.7), 0.7), ("dust", 8, (1.6, 3.0), 0.5)):
        time.scatter(name, number, sizes, alpha=alpha)
    complete(boxes, samples, large=1.7, narrow=8.0, amount=0.006, high=0.008, things=data.get("things", []))
    kit.split_groups()
    kit.mesh.write(target, kit.materials(), pictures())
    print(target, kit.mesh.triangle_count(), "triangles,", round(os.path.getsize(target) / 1e6, 1), "MB")


def main():
    source, target = sys.argv[1], os.path.abspath(sys.argv[2])
    with open(source, encoding="utf-8") as file:
        data = json.load(file)
    reset()
    parts = []
    for entry in data["boxes"]:
        if entry.get("visible", True):
            continue
        low = [c - s / 2 for c, s in zip(entry["center"], entry["size"])]
        high = [c + s / 2 for c, s in zip(entry["center"], entry["size"])]
        kind = entry["material"].split(":")[1]
        if kind == "wall":
            axis = 0 if high[0] - low[0] < high[2] - low[2] else 2
            parts += outer_wall(low, high, -1 if entry["center"][axis] > 0 else 1)
        elif kind == "crate":
            parts += crate(low, high)
        elif kind == "cover":
            parts += partition(low, high) if high[1] - low[1] > 1.6 else barrier(low, high)
        elif kind == "building":
            parts += building(low, high)
        elif kind == "container":
            parts += container(low, high, entry["material"])
        elif kind == "trim":
            parts += post(low, high)
        elif kind == "pillar":
            parts += pillar(low, high)
        else:
            parts += concrete_block(low, high)
    for label in data.get("labels", []):
        parts.append(ground_text(label["text"], label["position"], label["size"]))
        for zone in data.get("zones", []):
            if zone["name"] == f"site_{label['text'].lower()}":
                parts += outline(zone, label["position"][1])
    item = join(parts)
    item.name = "map"
    if len(sys.argv) > 3:
        weathered(item, data, target, int(sys.argv[3]))
        return
    # Surfaces are projected in the game, so the model needs no texture coordinates.
    export(target, export_texcoords=False)
    print(target, triangles(item), "triangles")


if __name__ == "__main__":
    main()
