"""Makes spring_path.bin: how the spike's S2 springs, close up, for the Spike spring movie (TunnelSpring).

    python3 spring_path.py <folder with 6XKL.cif and 6XRA.cif> [spring_path.bin]      (run it in this folder)

The three S2 chains from residue 912 to 1146 (HR1, the hinge at 986-987, the central helix CH and below it, down to the
stalk), as their Cα atoms, in two paths:

- springing: from the prefusion shape (6XKL) to the postfusion shape (6XRA). The two are put together on residues
  1015-1055 of all three chains, which hardly change (1 Å apart); from there each chain is grown out both ways by its
  Cα bond lengths, angles and twists, each a mix of the two shapes, so a helix stays a helix and turns at its ends. HR1
  goes over from the hinge outward: the helix grows up from CH, through 986-987, one turn after another, and the end
  of HR1 (912, where the fusion peptide hangs on) arrives last, about 180 Å above CH. Each frame is then eased,
  starting from the frame before, to push apart Cα closer than 4.6 Å (except along a chain; it prints the closest that
  remain, about 2 Å), so the chains are kept from passing through one another, and to keep everything within about
  36 Å of the spike's axis (as wide as S2 is before and after), so what is not yet helix stays beside the helix.
- held: the same, but 2P's prolines at 986 and 987 can't join a helix, so the hinge stays as it is (residues 980-992
  keep their prefusion shape) and the rest gets only a fifth of the way before it falls back.

6XKL is HexaPro (it has P986 and P987); 6XRA is the native postfusion spike (K986, V987). Both are drawn here only as
paths of Cα, so the side chains don't matter.

Axes are the spike's own, as spike_meshes.bin's (Unity's, left-handed): y up the three-fold axis, the origin on that
axis at residue 1146 of the prefusion spike. Lengths in ångströms.

spring_path.bin, little-endian: 'SPR1', int first residue (912), int residues per chain (235), int chains (3),
int springing frames, int held frames; then each frame of the springing path and then of the held one, each chain's Cα
in residue order (float32 x, y, z).
"""
import struct, sys
from pathlib import Path
import numpy as np
from scipy.spatial import cKDTree

sys.path.insert(0, str(Path(__file__).resolve().parent))
import spike_meshes as sm  # noqa: E402  (read, frame: the spike's own axes)

LO, HI = 912, 1146
ANCHOR = (1015, 1055)
HINGE = (986, 987)
SPRING_FRAMES, HELD_FRAMES = 61, 21
CUT = 4.6
COLUMN = 36.0   # Å from the three-fold axis: the prefusion S2 core is 33 Å round it, the postfusion rod 32 Å


def kabsch(P, Q):
    pc, qc = P.mean(0), Q.mean(0)
    U, _, Vt = np.linalg.svd((P - pc).T @ (Q - qc))
    d = np.sign(np.linalg.det(Vt.T @ U.T))
    R = Vt.T @ np.diag([1, 1, d]) @ U.T
    return R, qc - R @ pc


def angle(a, b, c):
    u, v = a - b, c - b
    return np.arccos(np.clip(u @ v / np.linalg.norm(u) / np.linalg.norm(v), -1, 1))


def dihedral(a, b, c, d):
    b0, b1, b2 = a - b, c - b, d - c
    b1 = b1 / np.linalg.norm(b1)
    v, w = b0 - (b0 @ b1) * b1, b2 - (b2 @ b1) * b1
    return np.arctan2(np.cross(b1, v) @ w, v @ w)


def place(a, b, c, length, theta, phi):
    bc = (c - b) / np.linalg.norm(c - b)
    n = np.cross(b - a, bc)
    n /= np.linalg.norm(n)
    m = np.cross(n, bc)
    return c - length * np.cos(theta) * bc + length * np.sin(theta) * (np.cos(phi) * m + np.sin(phi) * n)


def internal(X):
    k = len(X)
    L, T, D = np.zeros(k), np.zeros(k), np.zeros(k)
    for i in range(1, k):
        L[i] = np.linalg.norm(X[i] - X[i - 1])
        if i >= 2:
            T[i] = angle(X[i - 2], X[i - 1], X[i])
        if i >= 3:
            D[i] = dihedral(X[i - 3], X[i - 2], X[i - 1], X[i])
    return L, T, D


def grow(start, Xa, Xb, s, first):
    """Grows on from start[:first] (in place), residue by residue, mixing a's and b's internal coordinates by s."""
    La, Ta, Da = internal(Xa)
    Lb, Tb, Db = internal(Xb)
    for i in range(first, len(start)):
        turn = (Db[i] - Da[i] + np.pi) % (2 * np.pi) - np.pi
        start[i] = place(start[i - 3], start[i - 2], start[i - 1], La[i] + (Lb[i] - La[i]) * s[i],
                         Ta[i] + (Tb[i] - Ta[i]) * s[i], Da[i] + turn * s[i])
    return start


def build(pre, post, s):
    a0, a1 = ANCHOR[0] - LO, ANCHOR[1] - LO
    X = pre.copy()
    X[a0:a1 + 1] = pre[a0:a1 + 1] + (post[a0:a1 + 1] - pre[a0:a1 + 1]) * s[a0:a1 + 1, None]
    X = grow(X, pre, post, s, a1 + 1)
    back = grow(X[::-1].copy(), pre[::-1], post[::-1], s[::-1], len(X) - a0)
    return back[::-1]


def smooth(x):
    x = np.clip(x, 0, 1)
    return x * x * (3 - 2 * x)


def progress(t, residues, held=False):
    """How far each residue has gone over (0 to 1) at time t (0 to 1) along the path."""
    r = residues
    # HR1 goes over from the hinge outward, a few residues at a time; CH and below settle first, a little.
    delay = np.where(r < 976, (976 - r) / (976 - LO) * 0.62 + 0.18, np.where(r < ANCHOR[0], 0.12, np.where(r > ANCHOR[1], 0.0, 0.05)))
    s = smooth((t - delay) / 0.2)
    if held:
        s = np.where((r >= 980) & (r <= 992), 0.0, np.minimum(s, 0.2))
    return s


def relaxer(n_chain, chains):
    N = n_chain * chains
    chain = np.repeat(np.arange(chains), n_chain)
    index = np.tile(np.arange(n_chain), chains)
    bonds = np.array([(k * n_chain + i, k * n_chain + i + 1) for k in range(chains) for i in range(n_chain - 1)])
    bends = np.array([(k * n_chain + i, k * n_chain + i + 2) for k in range(chains) for i in range(n_chain - 2)])

    def relax(X, target, iterations=150, pull=0.05):
        lb = np.linalg.norm(target[bonds[:, 0]] - target[bonds[:, 1]], axis=1)
        la = np.linalg.norm(target[bends[:, 0]] - target[bends[:, 1]], axis=1)
        for _ in range(iterations):
            X += (target - X) * pull
            pairs = cKDTree(X).query_pairs(CUT, output_type='ndarray')
            if len(pairs):
                i, j = pairs[:, 0], pairs[:, 1]
                keep = (chain[i] != chain[j]) | (np.abs(index[i] - index[j]) > 3)
                i, j = i[keep], j[keep]
                v = X[i] - X[j]
                d = np.linalg.norm(v, axis=1) + 1e-9
                push = ((CUT - d) / d * 0.25)[:, None] * v
                np.add.at(X, i, push)
                np.add.at(X, j, -push)
            # Nothing wanders far from the axis: what is not yet helix stays bunched beside the helix as it grows.
            r = np.linalg.norm(X[:, [0, 2]], axis=1)
            out = r > COLUMN
            X[out, 0] *= 1 - (1 - COLUMN / r[out]) * 0.3
            X[out, 2] *= 1 - (1 - COLUMN / r[out]) * 0.3
            for P, L in ((bonds, lb), (bends, la)):
                v = X[P[:, 1]] - X[P[:, 0]]
                d = np.linalg.norm(v, axis=1) + 1e-9
                fix = ((d - L) / d * 0.5)[:, None] * v
                np.add.at(X, P[:, 0], fix)
                np.add.at(X, P[:, 1], -fix)
        return X

    def closest(X):
        pairs = cKDTree(X).query_pairs(CUT, output_type='ndarray')
        if not len(pairs):
            return CUT
        i, j = pairs[:, 0], pairs[:, 1]
        keep = (chain[i] != chain[j]) | (np.abs(index[i] - index[j]) > 3)
        return np.linalg.norm(X[i[keep]] - X[j[keep]], axis=1).min() if keep.any() else CUT

    return relax, closest


def cas(atoms, chain):
    return {a["n"]: a["xyz"] for a in atoms if a["chain"] == chain and a["name"] == "CA"}


def main(source, out="spring_path.bin"):
    source = Path(source)
    pre_atoms = sm.read(source / "6XKL.cif")
    chains = sorted({a["chain"] for a in pre_atoms})
    origin, axes = sm.frame(pre_atoms, chains, 1138, 1146)
    sm.place(pre_atoms, origin, axes)
    post_atoms = sm.read(source / "6XRA.cif")
    residues = np.arange(LO, HI + 1)
    pre = {c: np.array([cas(pre_atoms, c)[n] for n in residues]) for c in chains}
    post_raw = {c: cas(post_atoms, c) for c in sorted({a["chain"] for a in post_atoms})}

    # Which postfusion chain is which prefusion chain: the pairing that puts the anchors closest together.
    import itertools
    best = None
    for perm in itertools.permutations(sorted(post_raw)):
        P = np.concatenate([np.array([post_raw[p][n] for n in range(*ANCHOR)]) for p in perm])
        Q = np.concatenate([pre[c][ANCHOR[0] - LO:ANCHOR[1] - LO] for c in chains])
        R, t = kabsch(P, Q)
        rms = np.sqrt((((P @ R.T + t) - Q) ** 2).sum(1).mean())
        if best is None or rms < best[0]:
            best = (rms, perm, R, t)
    rms, perm, R, t = best
    print(f"postfusion chains {perm} onto prefusion {chains}: anchors {rms:.2f} Å apart")
    post = {c: np.array([post_raw[p][n] for n in residues]) @ R.T + t for c, p in zip(chains, perm)}

    relax, closest = relaxer(len(residues), len(chains))
    paths = []
    for held, count in ((False, SPRING_FRAMES), (True, HELD_FRAMES)):
        frames, X, previous = [], None, None
        for t in np.linspace(0, 1, count):
            s = progress(t, residues, held)
            target = np.concatenate([build(pre[c], post[c], s) for c in chains])
            X = target.copy() if X is None else X + (target - previous)
            X = relax(X, target)
            previous = target
            frames.append(X.copy())
        worst = min(closest(f) for f in frames)
        print(f"{'held' if held else 'springing'}: {count} frames, Cα at least {worst:.2f} Å apart; "
              f"top from {frames[0][:, 1].max():.0f} to {max(f[:, 1].max() for f in frames):.0f} Å, ends at {frames[-1][:, 1].max():.0f} Å")
        paths.append(frames)

    with open(out, "wb") as f:
        f.write(b"SPR1")
        f.write(struct.pack("<5i", LO, len(residues), len(chains), len(paths[0]), len(paths[1])))
        for frames in paths:
            for X in frames:
                f.write(X.astype("<f4").tobytes())
    print("wrote", out)


if __name__ == "__main__":
    main(*sys.argv[1:3])
