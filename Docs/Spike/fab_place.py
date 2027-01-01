"""Found where the spring movie's antibody sat until 31.12.2026, on top of S2 (since then it binds S1's RBD: see
rbd_fab_place.py, which sets TunnelSpring's k_Fab constants now).

    python3 fab_place.py            (in this folder; reads spike_meshes.bin and spring_path.bin; numpy and scipy)

The antibody is one Fab arm of the IgG (the "Fab" mesh in spike_meshes.bin, in the IgG's frame, with the IgG's Fab tip
and the way out of it). It binds the top of S2, just above the hinge: its tip k_FabGap Å out from the middle of residues
984-989's Cα in one chain, as they are in the first shape. The Fab leans k_FabTilt from straight up, toward k_FabAround
round the spike's axis from that chain's own side, and is turned about itself by k_FabSpin, its tip pointing back in
(a negative gap: the tip a little inside that point).

It tries every chain, lean, turn and gap, and keeps those that stay inside the box and the Sphere (at most 74 Å from
the axis, 212 Å high, as the movie draws it) and touches nothing (no Cα within 4 Å of the Fab's surface) through every
frame of the held path, and the springing path's first 5% (before the spring pushes it off), except residues 978-1006
of its own chain, where it binds. Of those it prints the ones that face the front most (+z, the container's front, at
Turn 0), with how close the Fab comes to 978-1006. The movie takes one of the most frontal that sits closest to the
hinge: chain A (0), 150° round, 20° lean, 150° turn. Since 31.12.2026 the Fab is drawn as its backbone, whose tubes end
some 3 Å short of the tip, so the gap is -2 Å: the Fab's tubes 5.5 Å from the nearest Cα in 978-1006.

The axes are the spike's own, as in spike_meshes.bin (Unity's, left-handed; y up the three-fold axis). The turns are
done the way Unity does them (Quaternion.AngleAxis and FromToRotation), so the numbers carry over.
"""
import itertools
import struct
from pathlib import Path

import numpy as np
from scipy.spatial import cKDTree
from scipy.spatial.transform import Rotation as Rot

HERE = Path(__file__).resolve().parent
REACH, TOP = 74.0, 212.0          # Å: how far from the axis and how high the Fab may reach (inside the box and the Sphere)
TOUCH = 4.0                       # Å: a Cα nearer than this to the Fab's surface touches it
EPITOPE = (978, 1006)             # where it binds (its own chain's only)


def meshes_and_tip():
    b = (HERE / "spike_meshes.bin").read_bytes()
    at, n = 8, struct.unpack_from("<i", b, 4)[0]
    found = {}
    for _ in range(n):
        size = struct.unpack_from("<i", b, at)[0]
        name = b[at + 4:at + 4 + size].decode()
        at += 4 + size
        nv, nt = struct.unpack_from("<ii", b, at)
        at += 8
        found[name] = np.frombuffer(b[at:at + nv * 12], "<f4").reshape(nv, 3)
        at += nv * 24 + nv * 4 + nt * 12
    tail = b[at:]
    tip = np.array(struct.unpack_from("<3f", tail, len(tail) - 24))
    out = np.array(struct.unpack_from("<3f", tail, len(tail) - 12))
    return found["Fab"], tip, out


def paths():
    b = (HERE / "spring_path.bin").read_bytes()
    first, residues, chains, springing, held = struct.unpack_from("<5i", b, 4)
    frames = np.frombuffer(b[24:], "<f4").reshape(springing + held, chains, residues, 3)
    return first, frames[:springing], frames[springing:]


def from_to(a, b):
    a, b = a / np.linalg.norm(a), b / np.linalg.norm(b)
    v = np.cross(a, b)
    if np.linalg.norm(v) < 1e-8:
        return Rot.identity()
    return Rot.from_rotvec(v / np.linalg.norm(v) * np.arccos(np.clip(a @ b, -1, 1)))


def place(fab, tip, out, anchor, around, tilt, spin, gap):
    radial = np.array([anchor[0], 0.0, anchor[2]])
    radial = Rot.from_rotvec([0, np.radians(around), 0]).apply(radial / np.linalg.norm(radial))
    way = np.array([0.0, 1.0, 0.0]) * np.cos(np.radians(tilt)) + radial * np.sin(np.radians(tilt))
    turn = Rot.from_rotvec(way * np.radians(spin)) * from_to(out, -way)
    return turn.apply(fab - tip) + anchor + way * gap, way


def main():
    fab, tip, out = meshes_and_tip()
    first, springing, held = paths()
    early = springing[: int(len(springing) * 0.05) + 1]
    found = []
    for chain in range(3):
        anchor = springing[0][chain][984 - first:990 - first].mean(0)
        others = np.ones(springing.shape[1:3], bool)
        others[chain, EPITOPE[0] - first:EPITOPE[1] + 1 - first] = False
        near = np.concatenate([held[:, others].reshape(-1, 3), early[:, others].reshape(-1, 3)])
        own = np.concatenate([f[chain][EPITOPE[0] - first:EPITOPE[1] + 1 - first] for f in (springing[0], held[0], held[-1])])
        for around, tilt, spin, gap in itertools.product(range(0, 360, 30), (10, 15, 20, 25, 30), range(0, 360, 30), (-3, -2, 0, 3, 5, 7, 9)):
            points, way = place(fab, tip, out, anchor, around, tilt, spin, gap)
            if np.hypot(points[:, 0], points[:, 2]).max() > REACH or points[:, 1].max() > TOP:
                continue
            tree = cKDTree(points)
            d, _ = tree.query(near, distance_upper_bound=TOUCH)
            if np.isfinite(d).any():
                continue
            nearest = tree.query(own)[0].min()
            found.append((-round(way[2], 2), round(nearest, 1), chain, around, tilt, spin, gap))
    found.sort()
    print("front, nearest Å to the hinge, chain, around, tilt, spin, gap")
    for f in found[:15]:
        print(-f[0], *f[1:])


if __name__ == "__main__":
    main()
