"""The body below the clothes: shape, bones and weights of a real human, read from human.npz.

The mesh comes from MakeHuman (CC0), see human_prepare.py and ASSETS.md. The figure looks towards +Y, its right side is +X.
"""
import os

import numpy as np

SIDES = (("_r", 1), ("_l", -1))
FINGERS = ("thumb", "index", "middle", "ring", "pinky")
# Height of the sole below the foot.
SOLE = 0.03
# Bones a figure needs. All others make it move better, but the game works without them.
REQUIRED = ("root", "hips", "spine", "chest", "neck", "head", "weapon") + tuple(f"{bone}{tail}" for bone in ("shoulder", "upper_arm", "lower_arm", "hand", "upper_leg", "lower_leg", "foot") for tail in ("_r", "_l"))


def smooth(value, low, high):
    t = np.clip((np.asarray(value, float) - low) / (high - low), 0, 1)
    return t * t * (3 - 2 * t)


class Human:
    def __init__(self):
        data = np.load(os.path.join(os.path.dirname(os.path.abspath(__file__)), "human.npz"))
        self.points, self.faces, self.eyes = data["points"].astype(float), data["faces"], data["eyes"] == 1
        self.joints = {str(name): place.astype(float) for name, place in zip(data["joint_names"], data["joints"])}
        self.picture = data["picture"].astype(float)
        names = [str(name) for name in data["bones"]]
        ends = dict(zip(names, data["ends"].astype(float)))
        # The figure stands on its boots.
        self.points[:, 2] += SOLE
        for place in (*self.joints.values(), *ends.values()):
            place[..., 2] += SOLE
        self.bones = {"root": (None, np.zeros(3), np.array((0, 0.2, 0)))}

        def bone(name, parent, start=None, end=None):
            self.bones[name] = (parent, ends[name][0] if start is None else start, ends[name][1] if end is None else end)

        bone("hips", "root")
        bone("spine", "hips")
        bone("spine_2", "spine")
        bone("chest", "spine_2", end=ends["neck"][0])
        bone("neck", "chest")
        bone("head", "neck")
        bone("weapon", "chest", np.array((0, 0.3, 1.36)), np.array((0, 0.4, 1.36)))
        for tail, _ in SIDES:
            bone("shoulder" + tail, "chest")
            shoulder, elbow, wrist = ends["upper_arm" + tail][0], ends["lower_arm" + tail][0], ends["lower_arm" + tail][1]
            bone("upper_arm" + tail, "shoulder" + tail)
            bone("upper_arm_twist" + tail, "upper_arm" + tail, shoulder + (elbow - shoulder) * 0.05, shoulder + (elbow - shoulder) * 0.4)
            bone("lower_arm" + tail, "upper_arm" + tail)
            bone("lower_arm_twist" + tail, "lower_arm" + tail, elbow + (wrist - elbow) * 0.55, elbow + (wrist - elbow) * 0.95)
            bone("hand" + tail, "lower_arm" + tail, end=ends["hand_middle_1" + tail][0])
            for finger in FINGERS:
                for i in (1, 2, 3):
                    bone(f"hand_{finger}_{i}{tail}", "hand" + tail if i == 1 else f"hand_{finger}_{i - 1}{tail}")
            bone("upper_leg" + tail, "hips")
            bone("lower_leg" + tail, "upper_leg" + tail)
            bone("foot" + tail, "lower_leg" + tail)
            bone("toe" + tail, "foot" + tail)
        self.names = list(self.bones)
        source = data["weights"].astype(float)
        self.weights = np.zeros((len(self.points), len(self.names)))
        for i, name in enumerate(names):
            self.weights[:, self.names.index(name)] = source[:, i]
        for tail, _ in SIDES:
            # Skin near the shoulder does not turn with the arm, skin near the wrist turns with the hand.
            for limb, near, far in (("upper_arm", 0.75, 0.15), ("lower_arm", 0.35, 0.85)):
                main, twist = self.names.index(limb + tail), self.names.index(limb + "_twist" + tail)
                _, start, end = self.bones[limb + tail]
                t = (self.points - start) @ (end - start) / ((end - start) @ (end - start))
                share = self.weights[:, main] * smooth(t if near < far else -t, near if near < far else -near, far if near < far else -far)
                self.weights[:, twist] += share
                self.weights[:, main] -= share

    def share(self, *starts):
        """How much of every point belongs to the bones whose names begin like this."""
        return sum(self.weights[:, i] for i, name in enumerate(self.names) if name.startswith(starts))

    def measure(self):
        """The ratios an artist looks at, next to what is usual for an adult man."""
        p, j = self.points, self.joints
        height = p[:, 2].max() - SOLE
        front = (np.abs(p[:, 0]) < 0.02) & (self.share("head") > 0.6) & (p[:, 1] > j["head"][1] + 0.03)
        head = height + SOLE - p[front, 2].min()

        def length(*names):
            return sum(np.linalg.norm(j[a] - j[b]) for a, b in zip(names, names[1:]))

        outer = self.share("upper_arm") > 0.5
        hips = (np.abs(p[:, 2] - SOLE - 0.88) < 0.03) & (self.share("hand", "lower_arm") < 0.1)
        rows = [
            ("heads", height / head, 7.5, 8.0), ("shoulder joints / head", np.ptp([j["r-shoulder"][0], j["l-shoulder"][0]]) / head, 1.5, 1.85),
            ("width of the shoulders / head", 2 * (np.percentile(np.abs(p[outer, 0]), 12) + 0.02) / head, 1.9, 2.3), ("hips / head", np.ptp(p[hips, 0]) / head, 1.4, 1.65),
            ("hip joint / height", (j["r-upper-leg"][2] - SOLE) / height, 0.52, 0.55), ("knee / height", (j["r-knee"][2] - SOLE) / height, 0.27, 0.30),
            ("arm to the wrist / height", length("r-shoulder", "r-elbow", "r-hand") / height, 0.31, 0.34), ("upper arm / forearm", length("r-shoulder", "r-elbow") / length("r-elbow", "r-hand"), 1.0, 1.3),
            ("thigh / shin", length("r-upper-leg", "r-knee") / length("r-knee", "r-ankle"), 0.95, 1.1), ("hand / head", length("r-hand", "r-finger-3-1", "r-finger-3-4") / head, 0.75, 0.9),
            ("foot / height", np.ptp(p[(p[:, 0] > 0) & (p[:, 2] < 0.06 + SOLE), 1]) / height, 0.145, 0.16),
        ]
        print(f"height {height:.3f} m, head {head:.3f} m")
        for name, value, low, high in rows:
            print(f"  {name:32s}{value:6.3f}   usual {low}-{high}{'' if low * 0.97 <= value <= high * 1.03 else '   <-'}")


if __name__ == "__main__":
    Human().measure()
