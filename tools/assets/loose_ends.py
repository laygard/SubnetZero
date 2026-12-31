"""Finds pipes, cables and hoses that end in the air. A map calls report() once everything is built, see uboot.py --ends."""
import numpy as np

from geometry import unit


def report(mesh, others=()):
    import bpy  # noqa: F401  brings mathutils
    from mathutils import Vector
    from mathutils.bvhtree import BVHTree
    pieces = [p for p in [*mesh.pieces, *others] if len(p["faces"])]
    starts = np.cumsum([0] + [len(p["positions"]) for p in pieces])
    owner = np.concatenate([np.full(len(p["faces"]), i) for i, p in enumerate(pieces)])
    tree = BVHTree.FromPolygons(np.concatenate([p["positions"] for p in pieces]).tolist(), np.concatenate([p["faces"] + s for p, s in zip(pieces, starts)]).tolist())
    number = {id(p): i for i, p in enumerate(pieces)}
    loose = {}
    for point, way, radius, length, piece, maker in mesh.ends:
        if id(piece) not in number or length < 0.12:
            continue
        own = number[id(piece)]
        side = unit(np.cross(way, (0, 1, 0) if abs(way[1]) < 0.9 else (1, 0, 0)))
        touches = False
        for hit in tree.find_nearest_range(Vector(point), radius * 1.1 + 0.012):
            # A wall that a pipe runs along does not hold its end.
            gap = np.array(hit[0]) - point
            touches |= owner[hit[2]] != own and gap @ way > 0.5 * np.linalg.norm(gap) - 0.0005
        # Or it goes through a surface on its last stretch.
        for shift in (0, radius * 0.9, -radius * 0.9):
            start, gone = point + side * shift, 0.0
            while not touches and gone < min(0.16, length):
                hit = tree.ray_cast(Vector(start - way * gone), Vector(-way), min(0.16, length) - gone)
                if hit[0] is None:
                    break
                touches = owner[hit[2]] != own
                gone += hit[3] + 1e-4
        if not touches:
            ahead = tree.ray_cast(Vector(point + way * 0.003), Vector(way), 3.0)
            loose.setdefault((round(radius, 3), piece["material"], maker), []).append((point, way, ahead[3]))
    total = 0
    for (radius, material, maker), ends in sorted(loose.items(), key=lambda item: -item[0][0]):
        total += len(ends)
        print(f"   radius {radius} {material}: {len(ends)} loose ends, {maker}")
        for point, way, far in ends[:400]:
            print(f"      at {np.round(point, 2).tolist()} towards {np.round(way, 1).tolist()}, next surface {'none' if far is None else round(far, 2)}")
    print(f"   {total} of {len(mesh.ends)} ends are loose")
