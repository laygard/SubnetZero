"""Movement of the figures: clips from motion.npz (CC0, see motion_prepare.py) on our bones, and arms that hold a weapon.

A pose is stored as the turn of every bone away from its rest pose, seen from outside. Together with the place of the hips
that gives all bones. The figure looks towards +Y, its right side is +X.
"""
import math
import os

import numpy as np

RATE = 30
X, Y, Z = np.eye(3)


def unit(v):
    return v / max(np.linalg.norm(v), 1e-9)


def turn(axis, degrees):
    a, angle = unit(np.asarray(axis, float)), math.radians(degrees)
    k = np.array([[0, -a[2], a[1]], [a[2], 0, -a[0]], [-a[1], a[0], 0]])
    return np.eye(3) + math.sin(angle) * k + (1 - math.cos(angle)) * k @ k


def between(a, b):
    """Shortest turn from one direction to another."""
    a, b = unit(a), unit(b)
    axis = np.cross(a, b)
    size = np.linalg.norm(axis)
    if size < 1e-7:
        return np.eye(3) if a @ b > 0 else turn(np.cross(a, X) if abs(a[0]) < 0.9 else np.cross(a, Y), 180)
    return turn(axis, math.degrees(math.atan2(size, a @ b)))


def straight(m):
    """Nearest real turn, after matrices were averaged."""
    u, _, v = np.linalg.svd(m)
    return u @ np.diag([1, 1, np.linalg.det(u @ v)]) @ v


def mix(a, b, share):
    """Turn on the way from a to b."""
    rest = straight(a.T @ b)
    angle = math.degrees(math.acos(max(-1, min(1, (np.trace(rest) - 1) / 2))))
    if angle < 1e-4:
        return a
    axis = np.array([rest[2, 1] - rest[1, 2], rest[0, 2] - rest[2, 0], rest[1, 0] - rest[0, 1]])
    if np.linalg.norm(axis) < 1e-6:
        axis = np.linalg.eigh(rest + rest.T)[1][:, -1]
    return a @ turn(axis, angle * share)


def twist(m, axis):
    """How far a turn goes around an axis, in degrees."""
    side = unit(np.cross(axis, X if abs(axis[0]) < 0.8 else Y))
    seen = between(m @ axis, axis) @ m @ side
    return math.degrees(math.atan2(np.cross(side, seen) @ axis, side @ seen))


def frame(a, n):
    """Axes from a direction and roughly the second one."""
    a = unit(a)
    n = unit(n - a * (n @ a))
    return np.stack([a, n, np.cross(a, n)], axis=1)


class Body:
    """The bones in their rest pose and the calculation of all others."""

    def __init__(self, human):
        self.bones = {name: (parent, np.asarray(start, float), np.asarray(end, float)) for name, (parent, start, end) in human.bones.items()}
        self.start = {name: start for name, (_, start, _) in self.bones.items()}
        self.way = {name: unit(end - start) for name, (_, start, end) in self.bones.items()}
        self.sole, joints = {}, human.joints
        self.hand = {}
        for tail, side in (("_r", 1), ("_l", -1)):
            ankle, key = self.start["foot" + tail], tail[1]
            ground = [(ankle[0], -0.078, 0.0), (ankle[0] - 0.045, 0.13, 0.0), (ankle[0] + 0.045 * side, 0.13, 0.0), (ankle[0], 0.21, 0.012)]
            self.sole[tail] = [np.array(p) for p in ground]
            wrist = joints[f"{key}-hand"]
            along = unit(joints[f"{key}-finger-3-1"] - wrist)
            across = joints[f"{key}-finger-2-1"] - joints[f"{key}-finger-5-1"]
            palm = unit(np.cross(along, across) * side)
            # The palm looks to the body and to the ground when the arms hang.
            if palm[2] > 0:
                palm = -palm
            self.hand[tail] = (along, palm)

    def solve(self, turns, hips):
        """Whole matrices for all bones. Bones that are not named move like their parent."""
        result, place, whole = {}, {}, {}
        for name, (parent, start, _) in self.bones.items():
            above = whole[parent] if parent else np.eye(3)
            whole[name] = turns.get(name, above)
            place[name] = hips if name == "hips" else (place[parent] + above @ (start - self.start[parent]) if parent else start)
            result[name] = (whole[name], place[name])
        if "_weapon" in turns:
            result["weapon"] = turns["_weapon"]
        return result

    def places(self, turns, hips, *names):
        solved = self.solve(turns, hips)
        return [solved[name][1] for name in names]

    def limb(self, first, second, start, target, hinge, axis):
        """Two bones that reach a target. hinge: axis of the joint between them, outside. axis: the same in the rest pose."""
        a, b = self.start[second] - self.start[first], None
        upper = np.linalg.norm(a)
        following = CHILD[second[:-2]] + second[-2:]
        b = self.start[following] - self.start[second]
        lower = np.linalg.norm(b)
        way = target - start
        far = min(np.linalg.norm(way), (upper + lower) * 0.9985)
        way = unit(way)
        hinge = unit(hinge - way * (hinge @ way))
        cosine = (upper ** 2 + far ** 2 - lower ** 2) / (2 * upper * far)
        angle = math.degrees(math.acos(max(-1, min(1, cosine))))
        first_way = turn(hinge, -angle) @ way
        middle = start + first_way * upper
        second_way = unit(start + way * far - middle)
        return frame(first_way, hinge) @ frame(a, axis).T, frame(second_way, hinge) @ frame(b, axis).T

    def finish(self, turns):
        """Adds the bones that share the twist of the arms."""
        for tail in ("_r", "_l"):
            if "lower_arm_twist" + tail not in self.bones:
                continue
            upper, lower, hand = (turns[f"{bone}{tail}"] for bone in ("upper_arm", "lower_arm", "hand"))
            axis = self.way["lower_arm" + tail]
            turns["lower_arm_twist" + tail] = lower @ turn(axis, twist(lower.T @ hand, axis) * 0.62)
            axis = self.way["upper_arm" + tail]
            turns["upper_arm_twist" + tail] = upper @ turn(axis, -twist(turns["shoulder" + tail].T @ upper, axis) * 0.65)
        return turns


# ---------- Holding a weapon ----------

# Direction of the three parts of a finger, seen from the hand: along it, into the palm, towards the thumb.
def curled(a, b, c, spread=0.0):
    return [(math.cos(math.radians(v)), math.sin(math.radians(v)), spread) for v in (a, a + b, a + b + c)]


GRIP = {"index": [(0.93, 0.34, 0.10), (0.94, 0.30, 0.02), (0.97, 0.20, 0.0)], "middle": curled(48, 72, 42), "ring": curled(52, 74, 42), "pinky": curled(56, 72, 42, -0.05),
        "thumb": [(0.55, 0.45, 0.62), (0.80, 0.55, 0.18), (0.88, 0.42, -0.05)]}
FIST = {**GRIP, "index": curled(46, 72, 42)}
# Below a handguard: a wide hook, the thumb on the other side.
BELOW = {"index": curled(30, 58, 34, 0.08), "middle": curled(33, 60, 36, 0.02), "ring": curled(36, 60, 36, -0.04), "pinky": curled(41, 58, 36, -0.10),
         "thumb": [(0.30, 0.42, 0.85), (0.30, 0.86, 0.40), (0.36, 0.92, 0.10)]}
# Around the other hand.
AROUND = {"index": curled(32, 58, 34, 0.05), "middle": curled(35, 58, 34), "ring": curled(38, 58, 34, -0.04), "pinky": curled(42, 58, 34, -0.10),
          "thumb": [(0.62, 0.30, 0.66), (0.90, 0.36, 0.16), (0.96, 0.22, 0.0)]}
LOOSE = {"index": curled(14, 20, 14, 0.06), "middle": curled(18, 24, 16), "ring": curled(22, 26, 18, -0.03), "pinky": curled(26, 28, 18, -0.08), "thumb": [(0.60, 0.25, 0.70), (0.80, 0.30, 0.42), (0.86, 0.30, 0.25)]}


def fingers(body, turns, tail, shape):
    if "hand_thumb_1" + tail not in body.bones:
        return
    along, palm = body.hand[tail]
    side = unit(np.cross(along, palm)) * (-1 if tail == "_r" else 1)
    thumb = body.way["hand_thumb_1" + tail]
    if side @ thumb < 0:
        side = -side
    axes = np.stack([along, palm, side], axis=1)
    hand = turns["hand" + tail]
    for finger, parts in shape.items():
        for i, direction in enumerate(parts, 1):
            name = f"hand_{finger}_{i}{tail}"
            turns[name] = hand @ between(body.way[name], axes @ unit(np.asarray(direction, float)))


def grasp(body, turns, hips, tail, point, along, palm, elbow, shape, reach=(0.074, 0.03)):
    """Puts a hand to a point. reach: how far the held thing is from the wrist, along the hand and out of the palm."""
    along = unit(np.asarray(along, float))
    palm = np.asarray(palm, float)
    palm = unit(palm - along * (palm @ along))
    rest_along, rest_palm = body.hand[tail]
    turns["hand" + tail] = frame(along, palm) @ frame(rest_along, rest_palm).T
    wrist = np.asarray(point, float) - along * reach[0] - palm * reach[1]
    shoulder, = body.places(turns, hips, "upper_arm" + tail)
    way = unit(wrist - shoulder)
    # The elbow points to where it should be, the joint works at a right angle to that.
    hinge = np.cross(unit(np.asarray(elbow, float)), way)
    upper, lower = body.way["upper_arm" + tail], body.way["lower_arm" + tail]
    turns["upper_arm" + tail], turns["lower_arm" + tail] = body.limb("upper_arm" + tail, "lower_arm" + tail, shoulder, wrist, hinge, np.cross(upper, lower if upper @ lower < 0.9999 else Y))
    fingers(body, turns, tail, shape)
    return float(np.linalg.norm(wrist - shoulder))


# Everybody stands half sideways: the right shoulder behind the weapon, the left one in front.
CHEST = turn(X, -9) @ turn(Z, -27)
# With a stock the body leans into the weapon. The stock sits in the pocket of the shoulder, its upper edge a little above it.
LEANING = turn(X, -15) @ turn(Z, -30)
HOLDS = {
    # grip: place of the weapon. support: where the second hand touches it, seen from the grip. mark: usual place of "support_hand"
    # in the models. way and palm: direction of the second hand and of its palm. reach: from the wrist to the held surface.
    "hold_long": dict(grip=(0.122, 0.350, 1.394), support=(0.0, 0.255, 0.012), mark=(0.0, 0.255, 0.004), way=(0.70, 0.70, 0.14), palm=(0.12, -0.20, 0.97), shape=BELOW, reach=(0.078, 0.022)),
    "hold_compact": dict(grip=(0.120, 0.350, 1.392), support=(0.0, 0.12, -0.034), mark=(0.0, 0.12, -0.03), way=(0.10, 0.95, 0.30), palm=(1, 0, 0), shape=FIST, reach=(0.074, 0.03)),
    "hold_short": dict(grip=(0.045, 0.44, 1.475), support=(-0.012, 0.012, -0.05), mark=(-0.004, 0.0, -0.045), way=(0.62, 0.74, 0.18), palm=(0.80, -0.58, 0.08), shape=AROUND, reach=(0.082, 0.040)),
    "hold_dual": dict(grip=(0.17, 0.48, 1.42), support=(-0.34, -0.006, -0.032), mark=(-0.34, 0.0, 0.0), way=(0.0, 0.95, 0.30), palm=(1, 0, 0), shape=GRIP, reach=(0.074, 0.03)),
    # Blades and tools: the fist closes around the handle, which lies along the weapon, and the blade stands up in front. The other hand is a guard.
    "hold_melee": dict(grip=(0.185, 0.40, 1.27), support=(-0.31, 0.03, 0.09), mark=(0.0, 0.0, 0.0), way=(0.22, 0.42, 0.88), palm=(0.78, 0.45, -0.40), shape=LOOSE, reach=(0.05, 0.0), turn=(46, 16)),
}

# The right hand at such a handle, seen from the weapon, and the forearm as the player sees it with the blade up.
HANDLE = dict(point=(0.0, -0.006, -0.001), way=(0.0, math.cos(math.radians(68)), -math.sin(math.radians(68))), palm=(-1, 0, 0), reach=(0.072, 0.026))
HANDLE_VIEW = turn(Z, 20) @ turn(X, 48)
HANDLE_FOREARM = HANDLE_VIEW.T @ np.array((0.27, -0.88, -0.38))


# The arms as the player sees them, seen from the weapon. From so close every bent wrist looks wrong, so these hands lie on the
# weapon the way the forearm comes: from below and from the side. forearm: from the wrist to the elbow.
UNDER = {"index": curled(26, 56, 40, 0.06), "middle": curled(29, 58, 42, 0.02), "ring": curled(32, 58, 42, -0.03), "pinky": curled(37, 56, 42, -0.08),
         "thumb": [(0.56, 0.44, 0.66), (0.84, 0.46, 0.28), (0.92, 0.26, 0.22)]}
VIEWS = {
    "hold_long": dict(way=(0.62, 0.76, 0.20), palm=(0.34, -0.26, 0.90), shape=UNDER, reach=(0.074, 0.019), forearm=(-0.46, -0.78, -0.42)),
    "hold_compact": dict(way=(0.58, 0.79, 0.20), palm=(0.40, -0.26, 0.88), shape=UNDER, reach=(0.072, 0.022), forearm=(-0.44, -0.78, -0.44)),
    "hold_short": dict(way=(0.62, 0.74, 0.22), palm=(0.80, -0.58, 0.08), shape=AROUND, reach=(0.082, 0.040), forearm=(-0.46, -0.78, -0.42)),
}


def view_hand(body, name):
    """Turns and places of the left hand and its fingers, with the point of the support in the middle."""
    values = VIEWS[name]
    along = unit(np.asarray(values["way"], float))
    palm = np.asarray(values["palm"], float)
    palm = unit(palm - along * (palm @ along))
    turns = {"hand_l": frame(along, palm) @ frame(*body.hand["_l"]).T}
    fingers(body, turns, "_l", values["shape"])
    solved = body.solve(turns, np.zeros(3))
    wrist = np.subtract(HOLDS[name]["support"], HOLDS[name]["mark"]) - along * values["reach"][0] - palm * values["reach"][1]
    move = wrist - solved["hand_l"][1]
    return {bone: (value[0], value[1] + move) for bone, value in solved.items() if bone.startswith("hand") and bone.endswith("_l")}, unit(np.asarray(values["forearm"], float))


def hold(body, turns, hips, name, breath=0.0):
    """Chest, arms and weapon for one kind of weapon."""
    values = HOLDS[name]
    stock = name in ("hold_long", "hold_compact")
    turns["chest"] = turn(X, breath * 0.5) @ (LEANING if stock else CHEST)
    for tail, side in (("_r", 1), ("_l", -1)):
        # Shoulders up and forward, as if something was pressed against them.
        forward, up = (6, 5) if side > 0 else (20, 4)
        if name == "hold_dual":
            forward, up = (12, 3) if side > 0 else (8, 3)
        turns["shoulder" + tail] = turn(Z, forward * side) @ turn(Y, -up * side) @ turns["chest"]
    weapon = np.array(values["grip"]) + (0, 0, breath * 0.0025)
    turns["_weapon"] = (np.eye(3), weapon)
    if name == "hold_melee":
        turned = turn(Z, values["turn"][1]) @ turn(X, values["turn"][0])
        turns["_weapon"] = (turned, weapon)
        grasp(body, turns, hips, "_r", weapon + turned @ HANDLE["point"], turned @ HANDLE["way"], turned @ HANDLE["palm"], (0.55, -0.35, -0.75), FIST, HANDLE["reach"])
        grasp(body, turns, hips, "_l", weapon + values["support"], values["way"], values["palm"], (-0.5, 0.05, -0.85), values["shape"], values["reach"])
        return
    grasp(body, turns, hips, "_r", weapon + (0.0, -0.006, -0.032), (0, 0.95, 0.30), (-1, 0, 0), (0.30, -0.22, -0.93) if stock else (0.62, -0.25, -0.75), GRIP)
    elbow = (-0.22, 0.05, -0.97) if stock else (-0.45, 0.05, -0.9) if name != "hold_dual" else (-0.62, -0.25, -0.75)
    grasp(body, turns, hips, "_l", weapon + values["support"], values["way"], values["palm"], elbow, values["shape"], values["reach"])


# ---------- Clips ----------

class Clip:
    def __init__(self, data, name):
        self.names = [str(n) for n in data["names"]]
        self.rest = dict(zip(self.names, data["rest"].astype(float)))
        self.turns, self.places = data[name + "/turns"].astype(float), data[name + "/places"].astype(float)
        self.count = len(self.turns) - 1

    def at(self, t, loop):
        """Turns and places at one moment between 0 and 1. The end of a loop is blended into its beginning."""
        value = t % 1 * self.count if loop else min(t, 1) * self.count
        low = min(int(value), self.count - 1)
        share = value - low

        def pick(table, i):
            if loop and i > self.count - 5:
                fade = (i - (self.count - 5)) / 5
                return table[i] * (1 - fade) + table[i - self.count] * fade if i - self.count >= -len(table) else table[i]
            return table[i]

        turns = pick(self.turns, low) * (1 - share) + pick(self.turns, low + 1) * share
        places = pick(self.places, low) * (1 - share) + pick(self.places, low + 1) * share
        return {n: straight(turns[k]) for k, n in enumerate(self.names)}, {n: places[k] for k, n in enumerate(self.names)}


SOURCES = {}


def source(name):
    if not SOURCES:
        data = np.load(os.path.join(os.path.dirname(os.path.abspath(__file__)), "motion.npz"))
        for clip in {key.split("/")[0] for key in data.files if "/" in key}:
            SOURCES[clip] = Clip(data, clip)
    return SOURCES[name]


CHILD = {"shoulder": "upper_arm", "upper_arm": "lower_arm", "lower_arm": "hand", "upper_leg": "lower_leg", "lower_leg": "foot"}


def retarget(body, clip, t, loop, arms=False, settle=1.0):
    """The legs, the back and on wish the arms of a clip on our bones."""
    turns, places = clip.at(t, loop)
    result = {name: turns[name] for name in ("hips", "spine", "spine_2", "chest", "neck", "head")}
    limbs = ("upper_leg", "lower_leg") + (("shoulder", "upper_arm", "lower_arm") if arms else ())
    for tail in ("_r", "_l"):
        for bone in limbs:
            name, after = bone + tail, CHILD[bone] + tail
            # The limbs of both bodies hang a little differently in their rest poses.
            result[name] = turns[name] @ between(body.start[after] - body.start[name], clip.rest[after] - clip.rest[name])
        for bone in ("foot", "toe"):
            result[bone + tail] = turns[bone + tail]
        if arms:
            result["hand" + tail] = turns["hand" + tail] @ between(body.start["hand" + tail] - body.start["lower_arm" + tail], clip.rest["hand" + tail] - clip.rest["lower_arm" + tail])

    def leg(start):
        return np.linalg.norm(start["lower_leg_r"] - start["upper_leg_r"]) + np.linalg.norm(start["foot_r"] - start["lower_leg_r"])

    size = leg(body.start) / leg(clip.rest)
    middle = np.mean([p[clip.names.index("hips")] for p in clip.places], axis=0) if loop else clip.places[0][clip.names.index("hips")]
    hips = body.start["hips"] + (places["hips"] - clip.rest["hips"]) * size
    # The body stays above the place of the player.
    hips[1] = -0.015 + (places["hips"][1] - middle[1]) * size
    hips[0] = (places["hips"][0] - middle[0]) * size
    # Feet: where the clip has them, but with the sole on the ground.
    solved = body.solve(result, hips)
    for tail in ("_r", "_l"):
        foot, toe = result["foot" + tail], result["toe" + tail]
        ankle = solved["foot" + tail][1].copy()
        wanted = (places["foot" + tail][2] - clip.rest["foot" + tail][2]) * size + body.start["foot" + tail][2]
        ankle[2] = ankle[2] * (1 - settle) + wanted * settle
        rest = body.start["foot" + tail]
        ball = body.bones["foot" + tail][2]
        heel, inner, outer, tip = body.sole[tail]
        joint = foot @ (ball - rest)
        lowest = min([(foot @ (p - rest))[2] for p in (heel, inner, outer)] + [(joint + toe @ (tip - ball))[2]])
        ankle[2] = max(ankle[2], -lowest)
        if settle and ankle[2] + lowest < 0.02:
            ankle[2] = -lowest
        hinge = result["upper_leg" + tail] @ -X
        upper, lower = body.limb("upper_leg" + tail, "lower_leg" + tail, solved["upper_leg" + tail][1], ankle, hinge, -X)
        result["upper_leg" + tail], result["lower_leg" + tail] = upper, lower
    return result, hips


# name: (seconds, clip, loop, lean of the upper back, share of the movement it takes part in). With a lean of 7 the weapon is level.
CLIPS = {
    "idle": (3.0, "rifle-idle", True, 7, 0.4),
    "walk": (1.0, "rifle-walk", True, 8, 0.45),
    "run": (0.7, "rifle-run", True, 9, 0.3),
    "crouch": (3.0, "crouch-idle", True, 4, 0.12),
    "crouch_walk": (1.2, "crouch-walk", True, 5, 0.15),
    "jump": (1.0, "jump-air", True, 9, 0.4),
    # To the knees and forwards, backwards, thrown backwards by a hard hit, and the one that nobody takes seriously.
    "death": (2.3, "death-a", False, 0, 1),
    "death_2": (1.6, "death-d", False, 0, 1),
    "death_3": (1.5, "death-b", False, 0, 1),
    "death_funny": (1.7, "death-c", False, 0, 1),
    "throw": (1.1, "grenade-throw", False, 7, 1),
    "hold_long": (3.0, "rifle-idle", True, 7, 0.4),
    "hold_short": (3.0, "rifle-idle", True, 7, 0.4),
    "hold_dual": (3.0, "rifle-idle", True, 7, 0.4),
    "hold_compact": (3.0, "rifle-idle", True, 7, 0.4),
    "hold_melee": (3.0, "rifle-idle", True, 7, 0.4),
}


def pose(body, name, t, hold_as=None):
    """Matrices of all bones for one moment of a clip, t from 0 to 1. hold_as: the arms of another clip."""
    _, clip_name, loop, lean, share = CLIPS[name]
    clip = source(clip_name)
    whole = name.startswith(("death", "throw"))
    turns, hips = retarget(body, clip, t, loop, arms=whole)
    if name.startswith("death"):
        # The weapon stays in the right hand.
        for tail in ("_r", "_l"):
            fingers(body, turns, tail, GRIP if tail == "_r" else LOOSE)
        along, palm = body.hand["_r"]
        hand = turns["hand_r"]
        wrist, = body.places(turns, hips, "hand_r")
        turned = frame(hand @ along, hand @ palm) @ frame(np.array([0, 0.95, 0.30]), np.array([-1.0, 0, 0])).T
        turns["_weapon"] = (turned, wrist + hand @ (along * 0.074 + palm * 0.03) - turned @ np.array([0.0, -0.006, -0.032]))
        return body.solve(body.finish(turns), hips)
    # The back carries the weapon: it keeps its lean and only follows the movement in part.
    upright = turn(X, -lean) @ turn(Z, -9)
    if not whole:
        turns["spine_2"] = mix(upright, turns["spine_2"], share * 0.5)
        turns["spine"] = mix(turns["hips"], turns["spine_2"], 0.55)
    else:
        for bone in ("spine", "spine_2"):
            turns[bone] = turns[bone]
    kind = hold_as or (name if name.startswith("hold_") else "hold_long")
    if name == "throw":
        for tail in ("_r", "_l"):
            fingers(body, turns, tail, FIST if tail == "_r" and t < 0.5 else LOOSE)
        wrist, = body.places(turns, hips, "hand_l")
        turns["_weapon"] = (turn(X, -50), wrist + (0, 0.03, -0.1))
        return body.solve(body.finish(turns), hips)
    # The arms are built for a back in its usual place and then moved along with it.
    still = {**turns, "hips": np.eye(3), "spine": turn(X, -4) @ turn(Z, -4), "spine_2": turn(X, -7) @ turn(Z, -9)}
    base = np.array([0, -0.015, HIPS])
    hold(body, still, base, kind, math.sin(2 * math.pi * t) if loop else 0.0)
    fixed, moved = body.solve(still, base), body.solve(turns, hips)
    carry = turns["spine_2"] @ still["spine_2"].T
    middle, target = fixed["chest"][1], moved["chest"][1]
    for bone, value in still.items():
        if bone == "_weapon":
            turns[bone] = (carry @ value[0], target + carry @ (value[1] - middle))
        elif bone.startswith(("chest", "shoulder", "upper_arm", "lower_arm", "hand")):
            turns[bone] = carry @ value
    # The head stays behind the sights: straight ahead, a little down and to the weapon.
    own = turns["head"]
    stock = kind in ("hold_long", "hold_compact")
    # The cheek lies on the stock: the neck goes forward and down, the head leans over to the weapon.
    ahead = turn(Y, 15) @ turn(X, -10) if stock else turn(Y, 2) @ turn(X, -7)
    turns["head"] = mix(ahead, own, 0.12)
    turns["neck"] = turn(Y, 19) @ turn(X, -43) if stock else mix(turns["chest"], turns["head"], 0.55)
    return body.solve(body.finish(turns), hips)


HIPS = 0.915


def natural_speed(body, name):
    """Meters per second at which the feet do not slide."""
    seconds, clip_name, loop, *_ = CLIPS[name]
    clip, count = source(clip_name), 60
    rows = []
    for i in range(count):
        turns, hips = retarget(body, clip, i / count, loop)
        solved = body.solve(turns, hips)
        rows.append([solved["foot" + tail][1] + solved["foot" + tail][0] @ (body.bones["foot" + tail][2] - body.start["foot" + tail]) for tail in ("_r", "_l")])
    rows = np.array(rows)
    step = (np.roll(rows, -1, axis=0) - rows) * count / seconds
    low = rows[:, :, 2] < rows[:, :, 2].min() + 0.015
    return np.array([np.median(step[:, :, k][low]) for k in range(3)])
