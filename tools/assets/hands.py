"""Hands on weapons: solid weapon models that know how deep a point is inside of them, and a hand with all of its joints.

Everything is in the directions of the builders: +Y to the muzzle, +Z up, +X right, the origin is the grip, in meters.
Used by grips.py, which finds the grips, and by check_hands.py, which measures them.
"""
import math
import os
import tempfile

import numpy as np
from scipy import ndimage

import motion
from motion import between, frame, turn, unit
from human import Human
from weapon_split import _read, _values

STEP = 0.00125
FINGERS = ("index", "middle", "ring", "pinky")
PARTS = ("magazine", "bolt", "pump", "lever", "cylinder", "barrels", "spinning", "round", "cover")


# ---------- Weapons ----------

def read_model(path):
    """{node name: (points, triangles)} of a model, the body of the weapon is called "body". Also the places of the empty objects."""
    document, binary = _read(path)
    shapes, marks = {}, {}

    def walk(index, place):
        node = document["nodes"][index]
        here = place @ _matrix(node)
        name = node.get("name", "")
        if "mesh" in node:
            points, triangles, count = [], [], 0
            for primitive in document["meshes"][node["mesh"]]["primitives"]:
                corners = _values(document, binary, primitive["attributes"]["POSITION"]).astype(float)
                points.append(corners)
                triangles.append(_values(document, binary, primitive["indices"]).reshape(-1, 3).astype(np.int64) + count)
                count += len(corners)
            points = np.concatenate(points) @ here[:3, :3].T + here[:3, 3]
            points, triangles = np.stack([points[:, 0], -points[:, 2], points[:, 1]], axis=1), np.concatenate(triangles)
            key = name if name in PARTS else "body"
            if key in shapes:
                triangles, points = np.concatenate([shapes[key][1], triangles + len(shapes[key][0])]), np.concatenate([shapes[key][0], points])
            shapes[key] = (points, triangles)
        else:
            marks[name] = np.array([here[0, 3], -here[2, 3], here[1, 3]])
        for child in node.get("children", []):
            walk(child, here)

    for index in document["scenes"][document.get("scene", 0)]["nodes"]:
        walk(index, np.eye(4))
    return shapes, marks


def _matrix(node):
    if "matrix" in node:
        return np.array(node["matrix"], float).reshape(4, 4).T
    result = np.eye(4)
    if "rotation" in node:
        x, y, z, w = node["rotation"]
        result[:3, :3] = [[1 - 2 * (y * y + z * z), 2 * (x * y - z * w), 2 * (x * z + y * w)], [2 * (x * y + z * w), 1 - 2 * (x * x + z * z), 2 * (y * z - x * w)], [2 * (x * z - y * w), 2 * (y * z + x * w), 1 - 2 * (x * x + y * y)]]
    if "scale" in node:
        result[:3, :3] *= np.array(node["scale"], float)
    result[:3, 3] = node.get("translation", (0, 0, 0))
    return result


def samples(points, triangles, gap):
    """Points all over a surface, nowhere further apart than the gap."""
    a, b, c = (points[triangles[:, i]] for i in range(3))
    size = np.sqrt(np.max([((a - b) ** 2).sum(1), ((b - c) ** 2).sum(1), ((c - a) ** 2).sum(1)], axis=0))
    count = np.maximum(1, np.ceil(size / gap)).astype(int)
    result = [points]
    for n in np.unique(count):
        rows = count == n
        i, j = np.meshgrid(np.arange(n + 1), np.arange(n + 1), indexing="ij")
        inside = i + j <= n
        u, v = i[inside] / n, j[inside] / n
        result.append((a[rows, None] * (1 - u - v)[None, :, None] + b[rows, None] * u[None, :, None] + c[rows, None] * v[None, :, None]).reshape(-1, 3))
    return np.concatenate(result)


class Solid:
    """Signed distance to a shape: positive outside, negative inside. Everything the outside cannot reach counts as inside, also hollow bodies."""

    def __init__(self, shapes, margin=0.03, step=STEP):
        self.step = step
        cloud = np.concatenate([samples(points, triangles, step * 0.7) for points, triangles in shapes])
        self.low = cloud.min(0) - margin
        size = np.ceil((cloud.max(0) + margin - self.low) / step).astype(int) + 1
        shell = np.zeros(size, bool)
        shell[tuple(np.round((cloud - self.low) / step).astype(int).T)] = True
        outside, _ = ndimage.label(~shell)
        outside = self._closed(outside == outside[0, 0, 0])
        far = ndimage.distance_transform_edt(outside).astype(np.float32)
        deep = ndimage.distance_transform_edt(~outside).astype(np.float32)
        self.field = np.where(outside, far - 0.5, 0.5 - deep) * step
        self.field = self.field.astype(np.float32)

    def _closed(self, outside, ball=0.0045):
        """A receiver that is open at the back is a body too: what only a slit of less than 9 mm leads to does not count as outside."""
        free, _ = ndimage.label(ndimage.distance_transform_edt(outside) * self.step > ball)
        away = ndimage.distance_transform_edt(free != free[0, 0, 0]) * self.step
        hidden = outside & (away > ball + self.step)
        parts, count = ndimage.label(hidden)
        if count == 0:
            return outside
        # The small rests are only corners which the ball does not fill.
        numbers = np.arange(1, count + 1)
        real = (ndimage.maximum(away, parts, numbers) > ball + 0.006) & (ndimage.sum(hidden, parts, numbers) * self.step ** 3 > 1e-6)
        return outside & ~np.r_[False, real][parts]

    def __call__(self, points):
        place = (np.asarray(points) - self.low) / self.step
        limit = np.array(self.field.shape) - 1.001
        inner = np.clip(place, 0, limit)
        base = inner.astype(int)
        share = inner - base
        x, y, z = base.T
        fx, fy, fz = share.T
        f = self.field
        low = (f[x, y, z] * (1 - fx) + f[x + 1, y, z] * fx) * (1 - fy) + (f[x, y + 1, z] * (1 - fx) + f[x + 1, y + 1, z] * fx) * fy
        high = (f[x, y, z + 1] * (1 - fx) + f[x + 1, y, z + 1] * fx) * (1 - fy) + (f[x, y + 1, z + 1] * (1 - fx) + f[x + 1, y + 1, z + 1] * fx) * fy
        return low * (1 - fz) + high * fz + np.linalg.norm(place - inner, axis=1) * self.step

    def along(self, start, way, far=0.4):
        """First place on a straight line that is inside, or None."""
        way = unit(np.asarray(way, float))
        line = np.asarray(start, float) + way * np.arange(0, far, self.step / 2)[:, None]
        inside = np.nonzero(self(line) <= 0)[0]
        return line[inside[0]] if len(inside) else None


def solid(path, *names, without=()):
    """The whole weapon or only the named parts of it, remembered between two runs."""
    folder = os.path.join(tempfile.gettempdir(), "subnetzero-solids-closed")
    os.makedirs(folder, exist_ok=True)
    key = os.path.splitext(os.path.basename(path))[0] + "-" + "-".join(names or ("all",)) + "".join("-no-" + name for name in without)
    kept = os.path.join(folder, f"{key}-{os.stat(path).st_mtime_ns}.npz")
    if os.path.exists(kept):
        data = np.load(kept)
        result = Solid.__new__(Solid)
        result.low, result.step, result.field = data["low"], float(data["step"]), data["field"]
        return result
    shapes, _ = read_model(path)
    result = Solid([shape for name, shape in shapes.items() if (not names or name in names) and name not in without])
    np.savez(kept, low=result.low, step=result.step, field=result.field)
    return result


# ---------- Hands ----------

class Hand:
    """Skin of a hand with its joints. A pose is a row of numbers: place of the wrist, turn of the hand, and the angles of the fingers."""

    # Angles of a finger: at the knuckle, to the side, second joint, last joint. Thumb: two for its foot, two joints.
    SIZE = 6 + 4 * 4 + 4
    LOW = np.array([-9] * 3 + [-9] * 3 + [-5, -14, 0, 0] * 4 + [-55, -40, -12, -18], float)
    HIGH = np.array([9] * 3 + [9] * 3 + [88, 14, 108, 72] * 4 + [55, 40, 60, 78], float)

    def __init__(self, tail, skin=None):
        """skin: (points, {bone: weights}, normals) of other gloves on the same bones, usually the bare hand."""
        human = Human()
        self.tail, self.body = tail, motion.Body(human)
        self.side = 1 if tail == "_r" else -1
        self.along, self.palm = self.body.hand[tail]
        self.across = np.cross(self.along, self.palm) * self.side
        self.axes = np.stack([self.along, self.palm, self.across], axis=1)
        self.names = ["hand" + tail] + [f"hand_{finger}_{i}{tail}" for finger in ("thumb", *FINGERS) for i in (1, 2, 3)]
        self.wrist = self.body.start["hand" + tail]
        self.starts = np.array([self.body.start[name] for name in self.names]) - self.wrist
        self.ends = np.array([self.body.bones[name][2] for name in self.names]) - self.wrist
        self.ways = {name: self.body.way[name] for name in self.names}
        if skin is None:
            weights = np.stack([human.weights[:, human.names.index(name)] for name in self.names], axis=1)
            used = np.nonzero(weights.sum(1) > 0.5)[0]
            points, weights = human.points[used], weights[used]
            normals = _normals(human.points, human.faces)[used]
        else:
            points, weights, normals = skin
        self.points = points - self.wrist
        self.weights = weights / weights.sum(1, keepdims=True)
        self.normals = normals
        self.homogeneous = np.c_[self.points, np.ones(len(points))]
        self.owner = self.weights.argmax(1)
        self.finger_ways = np.array([unit(self.ways[f"hand_{finger}_{i}{tail}"]) for finger in FINGERS for i in (1, 2, 3)])
        self.spread = np.array([self.ways[f"hand_{finger}_1{tail}"] @ self.across for finger in FINGERS])
        thumb = [self.ways[f"hand_thumb_{i}{tail}"] for i in (1, 2, 3)]
        self.thumb_axis = unit(np.cross(thumb[0], thumb[2]))
        self._groups()

    def _groups(self):
        """Parts of the skin that should touch: the pads of the fingers and three places of the palm."""
        self.pads = {}
        inner = self.normals @ self.palm
        for i, name in enumerate(self.names[1:], 1):
            finger, part = name.split("_")[1:3]
            way = self.ways[name]
            # The pad of a finger looks to the palm, at a right angle to the finger. The thumb is turned by about a quarter.
            looks = unit(np.cross(self.thumb_axis, way)) if finger == "thumb" else unit(self.palm - way * (self.palm @ way))
            self.pads[f"{finger}_{part}"] = np.nonzero((self.owner == i) & (self.normals @ looks > 0.72))[0]
        local = self.points @ self.axes
        mine = (self.owner == 0) & (inner > 0.6)
        ahead, over = local[:, 0], local[:, 2]
        self.pads["palm_front"] = np.nonzero(mine & (ahead > 0.062))[0]
        self.pads["palm_thumb"] = np.nonzero(((self.owner == 0) | (self.owner == 1)) & (inner > 0.35) & (ahead < 0.062) & (over > 0.0))[0]
        self.pads["palm_heel"] = np.nonzero(mine & (ahead < 0.062) & (over < 0.0))[0]
        # The fork between the thumb and the first finger lies high at the back of a grip.
        fork = (self.starts[1 + 1] + self.starts[4]) / 2
        near = np.argsort(np.linalg.norm(self.points - fork, axis=1))[:14]
        self.pads["fork"] = near
        self.pads["index_tip"] = np.nonzero((self.owner == self.names.index("hand_index_3" + self.tail)) & (self.normals @ self.palm > 0.5))[0]

    def turns(self, pose):
        """Turn of every bone from its rest pose, relative to the hand."""
        result = [np.eye(3)]
        a, b, f1, f2 = pose[-4:]
        foot = turn(self.along, a * self.side) @ turn(self.palm, b * self.side)
        axis = foot @ self.thumb_axis
        second = turn(axis, f1) @ foot
        result += [foot, second, turn(axis, f2) @ second]
        first, spread, middle, last = pose[6:22].reshape(4, 4).T
        # A straight finger keeps its natural spread, bent ones come together.
        aside = self.spread * np.maximum(0.0, 1 - first / 110) + np.tan(np.radians(spread))
        angles = np.stack([first, first + middle, first + middle + last], axis=1)
        way = np.stack([np.cos(np.radians(angles)), np.sin(np.radians(angles)), aside[:, None] * np.cos(np.radians(np.minimum(angles, 90)))], axis=2).reshape(12, 3) @ self.axes.T
        way /= np.linalg.norm(way, axis=1, keepdims=True)
        # Shortest turn from the rest direction of every bone to the new one, for all bones at once.
        (ax, ay, az), (bx, by, bz) = self.finger_ways.T, way.T
        cross = np.zeros((12, 3, 3))
        x, y, z = ay * bz - az * by, az * bx - ax * bz, ax * by - ay * bx
        cross[:, 0, 1], cross[:, 0, 2], cross[:, 1, 2] = -z, y, -x
        cross[:, 1, 0], cross[:, 2, 0], cross[:, 2, 1] = z, -y, x
        dot = np.maximum(ax * bx + ay * by + az * bz, -0.9999)
        result.extend(np.eye(3) + cross + cross @ cross / (1 + dot)[:, None, None])
        return result

    def places(self, turns):
        """Places of the joints for turns relative to the hand, with the wrist at zero."""
        result = [np.zeros(3)]
        for i, name in enumerate(self.names[1:], 1):
            above = 0 if name.split("_")[2] == "1" else i - 1
            result.append(result[above] + turns[above] @ (self.starts[i] - self.starts[above]))
        return result

    def base(self, pose):
        """Turn of the hand itself: a base turn (kept outside) times a small one given by three numbers."""
        size = np.linalg.norm(pose[3:6])
        return self.start_turn if size < 1e-9 else turn(pose[3:6], math.degrees(size)) @ self.start_turn

    start_turn = np.eye(3)

    def skin(self, pose, rows=None):
        turns, base = self.turns(pose), self.base(pose)
        places = self.places(turns)
        moves = np.empty((len(turns), 3, 4))
        for i, (matrix, place) in enumerate(zip(turns, places)):
            whole = base @ matrix
            moves[i, :, :3] = whole
            moves[i, :, 3] = pose[:3] + base @ place - whole @ self.starts[i]
        points, weights = (self.homogeneous, self.weights) if rows is None else (self.homogeneous[rows], self.weights[rows])
        blended = (weights @ moves.reshape(len(turns), 12)).reshape(-1, 3, 4)
        return np.einsum("vij,vj->vi", blended, points)

    def aim(self, along, palm):
        """Turn that lays the hand along a direction with the palm to another one."""
        return frame(np.asarray(along, float), np.asarray(palm, float)) @ frame(self.along, self.palm).T


def _normals(points, faces):
    faces = np.asarray(faces)
    result = np.zeros_like(points)
    corners = [faces[:, [0, 1, 2]]] + ([faces[:, [0, 2, 3]]] if faces.shape[1] == 4 else [])
    for three in corners:
        a, b, c = (points[three[:, i]] for i in range(3))
        normal = np.cross(b - a, c - a)
        for i in range(3):
            np.add.at(result, three[:, i], normal)
    return result / np.maximum(np.linalg.norm(result, axis=1, keepdims=True), 1e-12)


def has_joints(path):
    return "skins" in _read(path)[0]


def gloves(path, tail):
    """Skin of one hand out of the arms of a figure, for Hand(skin=...): points, weights for the bones of the hand, normals. And its triangles."""
    document, binary = _read(path)
    skin = document["skins"][0]
    bones = [document["nodes"][i].get("name") for i in skin["joints"]]
    wanted = [f"hand{tail}"] + [f"hand_{finger}_{i}{tail}" for finger in ("thumb", *FINGERS) for i in (1, 2, 3)]
    name = "right" if tail == "_r" else "left"
    node = next(node for node in document["nodes"] if node.get("name") == name and "mesh" in node)
    points, weights, normals, triangles, count = [], [], [], [], 0
    for primitive in document["meshes"][node["mesh"]]["primitives"]:
        fields = primitive["attributes"]
        place, normal = (_values(document, binary, fields[key]).astype(float) for key in ("POSITION", "NORMAL"))
        bone, share = _values(document, binary, fields["JOINTS_0"]).astype(int), _values(document, binary, fields["WEIGHTS_0"]).astype(float)
        table = np.zeros((len(place), len(bones)))
        for k in range(4):
            np.add.at(table, (np.arange(len(place)), bone[:, k]), share[:, k])
        points.append(place)
        normals.append(normal)
        weights.append(table)
        triangles.append(_values(document, binary, primitive["indices"]).reshape(-1, 3).astype(np.int64) + count)
        count += len(place)
    points, normals = (np.concatenate(rows) @ np.array([[1, 0, 0], [0, 0, 1], [0, -1, 0]], float) for rows in (points, normals))
    weights, triangles = np.concatenate(weights), np.concatenate(triangles)
    mine = np.stack([weights[:, bones.index(bone)] for bone in wanted], axis=1)
    used = np.nonzero(mine.sum(1) > 0.5)[0]
    number = np.full(len(points), -1)
    number[used] = np.arange(len(used))
    triangles = number[triangles]
    return points[used], mine[used], normals[used], triangles[(triangles >= 0).all(1)]
