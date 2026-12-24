"""Clothes cut from the surface of the body and laid into folds by a cloth simulation.

A garment has a fine mesh with real folds and a light one for the game. The pictures of the light one are baked from the fine one.
Values of the points for the surface in fabric.py: "seam", "seam2" and "seam3" are the distances to seams, on both sides with different signs, "hem" the one to the border,
"along" the way along the limb, "crease" how much the cloth is wrinkled, "relief" whether a point is on a fold (1) or between two (-1).
The simulation takes minutes. With the environment variable FIGURE_CACHE its results are kept in a folder.
"""
import hashlib
import os

import numpy as np

from modeling import *  # noqa: F403


def bell(value, width):
    return np.exp(-(np.asarray(value) / width) ** 2)


def ramp(value, low, high):
    t = np.clip((np.asarray(value, float) - low) / (high - low), 0, 1)
    return t * t * (3 - 2 * t)


def coordinates(item, name="co"):
    data = np.empty(len(item.data.vertices) * 3)
    item.data.vertices.foreach_get(name, data)
    return data.reshape(-1, 3)


def place(item, points):
    item.data.vertices.foreach_set("co", np.asarray(points).ravel())
    item.data.update()


def neighbors(count, faces):
    """Pairs of points that are connected, each in both directions."""
    pairs = np.concatenate([faces[:, [i, (i + 1) % 4]] for i in range(4)])
    pairs = pairs[pairs[:, 0] != pairs[:, 1]]
    pairs = np.unique(np.sort(pairs, axis=1), axis=0)
    both = np.concatenate([pairs, pairs[:, ::-1]])
    return both, np.bincount(both[:, 0], minlength=count)


def relax(points, faces, rounds, amount=0.5, fixed=None):
    """Takes muscles and other small shapes out of a surface."""
    both, number = neighbors(len(points), faces)
    points = points.copy()
    for step in range(rounds * 2):
        middle = np.stack([np.bincount(both[:, 0], points[both[:, 1], k], len(points)) for k in range(3)], axis=1) / np.maximum(number, 1)[:, None]
        # Every second step grows again, so that the limb does not get thinner.
        move = (middle - points) * (amount if step % 2 == 0 else -amount * 1.02)
        if fixed is not None:
            move *= (1 - fixed)[:, None]
        points += move
    return points


def surface_normals(points, faces):
    a, b, c, d = (points[faces[:, i]] for i in range(4))
    face = np.cross(c - a, d - b)
    result = np.stack([np.bincount(faces.ravel(), np.repeat(face[:, k], 4), len(points)) for k in range(3)], axis=1)
    return result / np.maximum(np.linalg.norm(result, axis=1, keepdims=True), 1e-9)


def piece(human, mask, name, material, distance, rounds=6, shape=None):
    """A part of the skin, moved outwards. distance(points, weight of bones) gives the room below it in meters."""
    faces = human.faces[mask]
    used = np.unique(faces)
    place_of = np.full(len(human.points), -1)
    place_of[used] = np.arange(len(used))
    faces = place_of[faces]
    points = relax(human.points[used], faces, rounds) if rounds else human.points[used].copy()
    points = points + surface_normals(points, faces) * np.asarray(distance(points, lambda *names: human.share(*names)[used]))[:, None]
    if shape:
        points = shape(points, lambda *names: human.share(*names)[used])
    mesh = bpy.data.meshes.new(name)
    mesh.from_pydata([tuple(p) for p in points], [], [tuple(dict.fromkeys(int(i) for i in face)) for face in faces])
    item = bpy.data.objects.new(name, mesh)
    bpy.context.scene.collection.objects.link(item)
    layer = mesh.uv_layers.new(name="picture")
    corners = human.picture[mask]
    layer.data.foreach_set("uv", np.concatenate([corners[i][:len(face.vertices)] for i, face in enumerate(mesh.polygons)]).ravel())
    weights = human.weights[used]
    for column, bone in enumerate(human.names):
        touched = np.nonzero(weights[:, column] > 0.004)[0]
        if len(touched):
            group = item.vertex_groups.new(name=bone)
            for index in touched:
                group.add([int(index)], float(weights[index, column]), "REPLACE")
    mesh.materials.append(material)
    mesh.shade_smooth()
    return item


def apply(item, kind, **settings):
    for other in bpy.context.selected_objects:
        other.select_set(False)
    item.select_set(True)
    bpy.context.view_layer.objects.active = item
    modifier = item.modifiers.new("step", kind)
    for key, value in settings.items():
        setattr(modifier, key, value)
    bpy.ops.object.modifier_apply(modifier="step")
    return item


def drape(item, colliders, pinned, larger, frames=36, stiff=(16, 1.5), mass=0.4, gap=0.004):
    """Lets the cloth fall. pinned(points) says what is held, larger(points) gives the shape the cloth has when nothing pulls at it."""
    points = coordinates(item)
    held_at, wanted = np.asarray(pinned(points)), np.asarray(larger(points))
    key = hashlib.sha256()
    for data in (points, held_at, wanted, np.array([frames, *stiff, mass, gap]), *(coordinates(other) for other in colliders)):
        key.update(np.ascontiguousarray(np.round(np.asarray(data, float), 5)).tobytes())
    folder = os.environ.get("FIGURE_CACHE")
    kept = folder and os.path.join(folder, f"{item.name}_{key.hexdigest()[:16]}.npy")
    if kept and os.path.exists(kept):
        place(item, np.load(kept))
        return item
    group = item.vertex_groups.new(name="pinned")
    for index, held in enumerate(held_at):
        if held > 0:
            group.add([index], float(min(held, 1)), "REPLACE")
    item.shape_key_add(name="start")
    rest = item.shape_key_add(name="rest")
    rest.data.foreach_set("co", wanted.ravel())
    rest.value = 0
    item.active_shape_key_index = 0
    modifiers = []
    for other in colliders:
        modifier = other.modifiers.new("solid", "COLLISION")
        other.collision.thickness_outer, other.collision.cloth_friction = gap, 12
        modifiers.append((other, modifier))
    modifier = item.modifiers.new("cloth", "CLOTH")
    settings = modifier.settings
    settings.quality, settings.mass, settings.vertex_group_mass, settings.rest_shape_key = 5, mass, "pinned", rest
    settings.tension_stiffness = settings.compression_stiffness = stiff[0]
    settings.shear_stiffness, settings.bending_stiffness, settings.air_damping = stiff[0] / 3, stiff[1], 3
    settings.tension_damping = settings.compression_damping = settings.shear_damping = 8
    modifier.collision_settings.distance_min, modifier.collision_settings.collision_quality = gap, 3
    modifier.point_cache.frame_start, modifier.point_cache.frame_end = 1, frames
    scene = bpy.context.scene
    for frame in range(1, frames + 1):
        scene.frame_set(frame)
    view = bpy.context.evaluated_depsgraph_get()
    fallen = item.evaluated_get(view).to_mesh()
    data = np.empty(len(fallen.vertices) * 3)
    fallen.vertices.foreach_get("co", data)
    item.evaluated_get(view).to_mesh_clear()
    item.modifiers.remove(modifier)
    for other, modifier in modifiers:
        other.modifiers.remove(modifier)
    item.shape_key_clear()
    item.vertex_groups.remove(item.vertex_groups["pinned"])
    scene.frame_set(1)
    place(item, data.reshape(-1, 3))
    if kept:
        np.save(kept, data.reshape(-1, 3))
    return item


def beyond(distance, valid):
    """Distance to a seam that only exists where valid is true. The sign stays, or a line would appear at the border."""
    return np.where(valid, np.clip(distance, -0.2, 0.2), np.where(distance < 0, -0.2, 0.2))


def straight(item, value):
    """Real distance to the line where value changes its sign, with that sign. A value that jumps from point to point gives torn seams."""
    from mathutils.kdtree import KDTree
    pairs = np.empty(len(item.data.edges) * 2, np.int32)
    item.data.edges.foreach_get("vertices", pairs)
    a, b = pairs.reshape(-1, 2).T
    # 0.2 means that there is no seam at all, see beyond.
    over = ((value[a] < 0) != (value[b] < 0)) & (np.minimum(np.abs(value[a]), np.abs(value[b])) < 0.19)
    a, b = a[over], b[over]
    if not len(a):
        return value
    points = coordinates(item)
    share = (value[a] / (value[a] - value[b]))[:, None]
    line = points[a] * (1 - share) + points[b] * share
    tree = KDTree(len(line))
    for index, point in enumerate(line):
        tree.insert(point, index)
    tree.balance()
    # The line goes from edge to edge, a few neighbors together make it smooth.
    far = np.array([np.linalg.norm(np.mean([place_ for place_, *_ in tree.find_n(point, 5)], axis=0) - point) for point in points])
    return np.where(value < 0, -far, far).clip(-0.2, 0.2)


def mark(item, **values):
    """Stores values for the surface. hem is found by itself."""
    mesh = item.data
    for name in ("seam2", "seam3"):
        values.setdefault(name, np.full(len(mesh.vertices), 0.2))
    points = coordinates(item)
    edges = {}
    for face in mesh.polygons:
        for a, b in face.edge_keys:
            edges[(a, b)] = edges.get((a, b), 0) + 1
    border = sorted({index for edge, count in edges.items() if count == 1 for index in edge})
    from mathutils.kdtree import KDTree
    tree = KDTree(max(len(border), 1))
    for index in border:
        tree.insert(points[index], index)
    tree.balance()
    values["hem"] = np.array([tree.find(p)[2] if border else 1.0 for p in points])
    for name, data in values.items():
        field = mesh.attributes.get(name) or mesh.attributes.new(name, "FLOAT", "POINT")
        field.data.foreach_set("value", np.asarray(data, np.float32))


def fold(item, height, around, seed=0.0, tight=30.0):
    """Sharp folds that run into each other, where cloth is pushed together. height: meters for every point, around: place across the limb in meters."""
    from mathutils import noise
    points, along = coordinates(item), np.empty(len(item.data.vertices))
    item.data.attributes["along"].data.foreach_get("value", along)
    bend = np.array([noise.noise(Vector(p) * 9 + Vector((seed, 0, 0))) for p in points])
    size = 0.65 + 0.7 * np.array([noise.noise(Vector(p) * 14 + Vector((0, seed, 5))) for p in points])
    result = np.zeros(len(points))
    # Two families of slanted folds. Together they give the diamonds of a pushed up sleeve.
    for slant, shift in ((16.0, 0.0), (-13.0, 1.7), (3.0, 4.1)):
        phase = (along * tight + around * slant + bend * 2.6 + shift) % 2 - 1
        ridge = 1 - np.abs(phase)
        result = np.maximum(result, ridge * ridge * (3 - 2 * ridge) * (1.0 if slant < 10 else 0.85))
    # The ridges are rounded, the valleys between them narrow.
    push = (result ** 0.8 - 0.5) * np.asarray(height) * size * 2.7
    place(item, points + coordinates(item, "normal") * push[:, None])
    # The surface wants to know what is a ridge and what a valley.
    relief = np.zeros(len(points))
    kept = item.data.attributes.get("relief") or item.data.attributes.new("relief", "FLOAT", "POINT")
    kept.data.foreach_get("value", relief)
    kept.data.foreach_set("value", np.clip(relief + push / 0.005, -1, 1).astype(np.float32))
    return item


def soften(item, amount, rounds=20):
    """Averages neighbors, only where amount is above 0."""
    mesh = item.data
    pairs = np.empty(len(mesh.edges) * 2, np.int32)
    mesh.edges.foreach_get("vertices", pairs)
    pairs = pairs.reshape(-1, 2)
    both = np.concatenate([pairs, pairs[:, ::-1]])
    number = np.maximum(np.bincount(both[:, 0], minlength=len(mesh.vertices)), 1)[:, None]
    points = coordinates(item)
    for _ in range(rounds):
        middle = np.stack([np.bincount(both[:, 0], points[both[:, 1], k], len(points)) for k in range(3)], axis=1) / number
        points += (middle - points) * np.clip(np.asarray(amount), 0, 1)[:, None]
    place(item, points)
    return item


def lining(item, depth=0.03, inward=0.006):
    """The border is turned in, so that the cloth has a thickness and nobody can look into it."""
    bm = bmesh.new()
    bm.from_mesh(item.data)
    bm.normal_update()
    border = [edge for edge in bm.edges if edge.is_boundary]
    normals = {vertex: vertex.normal.copy() for edge in border for vertex in edge.verts}
    first = bmesh.ops.extrude_edge_only(bm, edges=border)["geom"]
    fresh = [v for v in first if isinstance(v, bmesh.types.BMVert)]
    way = {}
    for vertex in fresh:
        old = min((o for o in normals if (o.co - vertex.co).length < 1e-6), key=lambda o: (o.co - vertex.co).length)
        inner = [edge.other_vert(old).co - old.co for edge in old.link_edges if not edge.is_boundary and edge.other_vert(old) is not vertex and edge.other_vert(old) not in fresh]
        way[vertex] = (sum(inner, Vector()).normalized() if inner else Vector((0, 0, 1)), normals[old])
        vertex.co -= normals[old] * inward * 0.7
    second = bmesh.ops.extrude_edge_only(bm, edges=[e for e in first if isinstance(e, bmesh.types.BMEdge) and all(v in way for v in e.verts)])["geom"]
    for vertex in [v for v in second if isinstance(v, bmesh.types.BMVert)]:
        old = min(way, key=lambda o: (o.co - vertex.co).length)
        vertex.co += way[old][0] * depth - way[old][1] * inward * 0.6
    bm.to_mesh(item.data)
    bm.free()
    item.data.shade_smooth()
    return item


def lighter(item, count, name, keep=None):
    """A copy with about this many triangles. keep: 0..1 for every point, more triangles stay where it is high."""
    copy = item.copy()
    copy.data = item.data.copy()
    copy.name = name
    bpy.context.scene.collection.objects.link(copy)
    now = sum(len(face.vertices) - 2 for face in copy.data.polygons)
    if count >= now:
        return copy
    if keep is None:
        return apply(copy, "DECIMATE", ratio=count / now)
    group = copy.vertex_groups.new(name="keep")
    for index, value in enumerate(keep):
        group.add([index], float(value), "REPLACE")
    apply(copy, "DECIMATE", ratio=count / now, vertex_group="keep", vertex_group_factor=1.0, invert_vertex_group=True)
    copy.vertex_groups.remove(copy.vertex_groups["keep"])
    return copy
