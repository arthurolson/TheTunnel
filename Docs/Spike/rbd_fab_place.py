"""Finds where the spring movie's antibody sits on S1 (TunnelSpring's k_Fab constants, since 31.12.2026).

    python3 rbd_fab_place.py <folder with 6XKL.cif>     (in this folder; reads spike_meshes.bin and spring_path.bin;
                                                        numpy and scipy)

In the close-up the antibody binds S1's receptor-binding domain (RBD), lying down as it is in the first shape: one Fab
arm of the IgG (the "Fab" mesh in spike_meshes.bin, in the IgG's frame, with the IgG's Fab tip and the way out of it),
its tip k_FabGap Å out from the RBD's epitope (spike_meshes.bin's, the top of the receptor-binding motif, the place the
other movie's IgGs land) in one copy. The Fab leans k_FabTilt from the epitope's own way out, toward k_FabAround round
that way (0 is toward the spike's axis' up), and is turned about itself by k_FabSpin, its tip pointing back in.

It tries every copy, lean, turn and gap, and keeps those that stay inside the box and the Sphere (at most REACH Å from
the axis, TOP Å high, as the movie draws it) and touch nothing: no atom of S1 (every copy, its RBD down, as the movie
draws them) and no Cα of the S2 drawn (912-1146, the first shape and every frame of the held path) within TOUCH Å of
the Fab's surface, except the RBD it binds within EPITOPE Å of its epitope, and even those no nearer than TOUCH + 0.5. Of those it prints the ones that face the
front most (+z, the container's front, at Turn 0) and sit closest to the RBD. The movie takes the front-most that sits
closest: copy 2, 20° lean, 180° round, 330° turn, gap -6 (its loops' tubes 4.5 Å from the RBD's atoms). The axes are the spike's own (Unity's,
left-handed), and the turns are done the way Unity does them, so the numbers carry over.
"""
import itertools
import struct
import sys
from pathlib import Path

import numpy as np
from scipy.spatial import cKDTree
from scipy.spatial.transform import Rotation as Rot

HERE = Path(__file__).resolve().parent
sys.path.insert(0, str(HERE))
import spike_meshes as sm  # noqa: E402

REACH, TOP = 74.0, 212.0          # Å: how far from the axis and how high the Fab may reach
TOUCH = 3.0                       # Å: an atom nearer than this to the Fab's surface touches it
EPITOPE = 12.0                    # Å: the RBD's own atoms this near the epitope may touch (where it binds)


def read_bin():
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
    f = np.frombuffer(b[at:], "<f4")
    down = []
    for c in range(3):
        k = f[c * 23:c * 23 + 7]
        down.append((k[:3].copy(), Rot.from_quat(k[3:7])))
    epitope, epi_out = f[69:72].copy(), f[72:75].copy()
    tip, out = f[-6:-3].copy(), f[-3:].copy()
    return found, down, epitope, epi_out, tip, out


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


def way_out(base, tilt, around):
    """The Fab's way out: base leaned by tilt toward `around` degrees round it (0: toward up)."""
    side = np.cross(base, [0, 1.0, 0])
    if np.linalg.norm(side) < 1e-6:
        side = np.array([1.0, 0, 0])
    side /= np.linalg.norm(side)
    toward = Rot.from_rotvec(base * np.radians(around)).apply(np.cross(side, base))
    return base * np.cos(np.radians(tilt)) + toward * np.sin(np.radians(tilt))


def main(source):
    meshes, down, epitope, epi_out, tip, out = read_bin()
    fab = meshes["Fab"]
    first, springing, held = paths()

    pre = sm.read(Path(source) / "6XKL.cif")
    chains = sorted({a["chain"] for a in pre})
    origin, axes = sm.frame(pre, chains, 1138, 1146)
    sm.place(pre, origin, axes)
    rbd_lo, rbd_hi = sm.RBD_RANGE
    s1 = sm.xyz([a for a in pre if a["n"] <= sm.S1_END and not rbd_lo <= a["n"] <= rbd_hi])
    rbd_mid_chain = max(chains, key=lambda c: np.array(list(sm.cas(pre, c, *sm.RBD_RANGE).values())).mean(0)[1])
    rbd = sm.xyz([a for a in pre if a["chain"] == rbd_mid_chain and rbd_lo <= a["n"] <= rbd_hi])
    rbd = rbd - rbd.mean(0)
    s2 = np.concatenate([springing[:1].reshape(-1, 3), held.reshape(-1, 3)])

    found = []
    for copy in range(3):
        at, turn = down[copy]
        anchor = at + turn.apply(epitope)
        base = turn.apply(epi_out)
        base /= np.linalg.norm(base)
        mine = turn.apply(rbd) + at
        others = [turn2.apply(rbd) + at2 for k, (at2, turn2) in enumerate(down) if k != copy]
        keep = np.linalg.norm(mine - anchor, axis=1) > EPITOPE
        near = cKDTree(np.concatenate([s1, *others, mine[keep], s2]))
        own = cKDTree(mine)
        for tilt, around, spin, gap in itertools.product((0, 10, 20, 30, 40, 50), range(0, 360, 30), range(0, 360, 30), (-10, -8, -6, -4, -2, 0, 2)):
            if tilt == 0 and around:
                continue
            way = way_out(base, tilt, around)
            r = Rot.from_rotvec(way * np.radians(spin)) * from_to(out, -way)
            points = r.apply(fab - tip) + anchor + way * gap
            if np.hypot(points[:, 0], points[:, 2]).max() > REACH or points[:, 1].max() > TOP:
                continue
            if np.isfinite(near.query(points, distance_upper_bound=TOUCH)[0]).any():
                continue
            closest = own.query(points)[0].min()
            if closest < TOUCH + 0.5:
                continue
            found.append((-round(way[2], 2), round(closest, 1), copy, tilt, around, spin, gap, way.round(2)))
    found.sort(key=lambda f: (f[0], f[1]))
    print("front, nearest Å to its RBD, copy, tilt, around, spin, gap, way")
    for f in found[:20]:
        print(-f[0], *f[1:])
    for copy in range(3):
        at, turn = down[copy]
        print("copy", copy, "epitope at", (at + turn.apply(epitope)).round(1), "out", turn.apply(epi_out).round(2),
              "kept", sum(1 for f in found if f[2] == copy))


if __name__ == "__main__":
    main(sys.argv[1])
