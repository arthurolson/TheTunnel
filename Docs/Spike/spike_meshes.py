"""Makes the shapes of the "Spike: locked or sprung" movie (the Andrew Ward segment).

    python3 spike_meshes.py <folder with 6XKL.cif, 6XRA.cif and 1IGT.cif> <output folder>

(numpy and scipy; the structures are at https://files.rcsb.org/download/<name>; the surface code is the transthyretin
movie's, in ../Transthyretin/make_meshes.py.) Writes spike_meshes.bin, read by SpikeBuilder (Tunnel > Movie > Build
Spike).

The prefusion spike is HexaPro (PDB 6XKL, Hsieh et al. 2020, one RBD up): its shape is the native prefusion shape, and
the movie draws the prolines of 2P or HexaPro on it, or none. Each of its three copies (protomers) is cut in three
pieces: S1 without its RBD (the NTD and the two small domains under the RBD, residues 27-318 and 542-685), the RBD
(319-541) and S2 (686-1146). One RBD mesh serves all three: for each copy it has a "down" place and an "up" place,
and the movie swings it between them by turning it about one axis while sliding along it (a screw), the way a hinge
would. The postfusion spike is PDB 6XRA (Cai et al. 2020), S2 alone after S1 has gone. The antibody is an IgG (PDB
1IGT), and one of its Fab arms is also a mesh of its own ("Fab", in the IgG's frame) for the spring movie close up,
drawn as its backbone: a tube through each chain's Cα.

Axes (Unity's, left-handed: the structures' z turned round): y along the spike's three-fold axis, from the membrane
end up; the origin on that axis at the membrane end of the structure (residue 1146 for prefusion, 1197 for
postfusion). Lengths in ångströms. Triangles face out by cross(b - a, c - a).

spike_meshes.bin, little-endian: 'SPK1', int meshes; for each: int name length, name (utf-8), int vertices, int
triangles, float32 position[v][3], float32 normal[v][3], uint8 colour[v][4], int32 triangle[t][3]. Then for each of the
three copies: the RBD's down place (position[3], rotation x y z w) and up place (the same); then the screw from down
to up (axis[3], a point on the axis[3], angle in degrees, slide along the axis); whether this copy's RBD is up in 6XKL
(float 0 or 1). Then the RBD's epitope (where an antibody's Fab tip lands, in the RBD mesh's frame: point[3],
outward[3]); the prolines: for each copy, the Cα of residues 986, 987, 817, 892, 899, 942 (6 x [3]); then the
prefusion spike's top (float, Å above its origin) and the postfusion spike's top; the stalk's length (Å, below the
prefusion spike's origin); the IgG's first Fab tip (point[3], in the
IgG mesh's frame, its middle at the origin) and the way out of it (direction[3]).
"""
import struct, sys
from pathlib import Path
import numpy as np
from scipy.spatial import cKDTree
from scipy.spatial.transform import Rotation

sys.path.insert(0, str(Path(__file__).resolve().parent.parent / "Transthyretin"))
import make_meshes as ttr  # noqa: E402  (read, fit, smooth_surface, facing, join, keep_largest)

# A coarser surface than transthyretin's: the spike is ten times its size, and there are several of them in a box.
ttr.GRID, ttr.SIGMA, ttr.LEVEL = 4.0, 3.0, 0.55

# Colours: S1's NTD and small domains coral, the RBD gold (where antibodies land), S2 slate blue. The three copies a
# little lighter or darker, so the trimer reads as three.
S1, RBD, S2 = (236, 112, 92), (246, 196, 62), (92, 128, 196)
SHADE = [1.0, 0.86, 1.12]
POST = (112, 150, 214)
HEAVY, LIGHT = (86, 176, 120), (176, 226, 176)
PROLINES = [986, 987, 817, 892, 899, 942]          # 2P is the first two; HexaPro all six
RBD_RANGE, S1_END, S2_START = (319, 541), 685, 686
RBM = (438, 506)
STALK = 80.0                                        # Å from the membrane to residue 1146 (the stalk, drawn)                                    # the receptor-binding motif, the top of the RBD that ACE2 meets


def read(path):
    atoms = ttr.read(path)
    for a in atoms:
        a["xyz"] = a["xyz"] * [1, 1, -1]            # into Unity's left-handed axes
    return [a for a in atoms if a["res"] not in ("NAG", "BMA", "MAN", "FUC", "GAL")]


def xyz(atoms):
    return np.array([a["xyz"] for a in atoms])


def cas(atoms, chain, lo=-10 ** 6, hi=10 ** 6):
    return {a["n"]: a["xyz"] for a in atoms if a["chain"] == chain and a["name"] == "CA" and lo <= a["n"] <= hi}


def common(a, b):
    keys = sorted(set(a) & set(b))
    return np.array([a[k] for k in keys]), np.array([b[k] for k in keys])


def frame(atoms, chains, base_lo, base_hi):
    """The spike's axes (rows: x, y up the three-fold axis, z) and its origin (on the axis, at the membrane end)."""
    A, B = common(cas(atoms, chains[0]), cas(atoms, chains[1]))
    R, _ = ttr.fit(A, B)
    y = Rotation.from_matrix(R).as_rotvec()
    y /= np.linalg.norm(y)
    allca = np.array([v for c in chains for v in cas(atoms, c).values()])
    centre = allca.mean(0)
    base = np.array([v for c in chains for v in cas(atoms, c, base_lo, base_hi).values()]).mean(0)
    if (centre - base) @ y < 0:
        y = -y
    origin = centre + y * ((base - centre) @ y)
    x = np.cross(y, [0, 0, 1.0])
    x /= np.linalg.norm(x)
    z = np.cross(x, y)
    return origin, np.stack([x, y, z])


def place(atoms, origin, axes):
    for a in atoms:
        a["xyz"] = axes @ (a["xyz"] - origin)


def surface(X, colour, grid=None, sigma=None):
    """A smooth surface round these atoms, in one colour; grid: another step (Å) than the spike's, and sigma how far
    each atom spreads (Å; three quarters of the step if not given)."""
    saved = ttr.GRID, ttr.SIGMA
    if grid:
        ttr.GRID, ttr.SIGMA = grid, sigma if sigma else grid * .75
    try:
        P, T, N = ttr.smooth_surface(X)
    finally:
        ttr.GRID, ttr.SIGMA = saved
    C = np.empty((len(P), 4), np.uint8)
    C[:] = (*colour, 255)
    return P, ttr.facing(P, T, N), N, C


def backbone(ca, colour, radius=1.7, sides=6, steps=3):
    """A tube through these Cα (residue number to position), as TunnelSpring draws S2: Catmull-Rom, steps points from
    one Cα to the next, its rings kept from twisting; broken where residues are missing (Cα more than 4.3 Å apart)."""
    numbers = sorted(ca)
    pieces, piece = [], [numbers[0]]
    for a, b in zip(numbers, numbers[1:]):
        if np.linalg.norm(ca[b] - ca[a]) > 4.3:
            pieces.append(piece)
            piece = []
        piece.append(b)
    pieces.append(piece)
    P, N, T = [], [], []
    ring = np.linspace(0, 2 * np.pi, sides, endpoint=False)
    for piece in pieces:
        if len(piece) < 2:
            continue
        Q = np.array([ca[n] for n in piece])
        Q = np.vstack([Q[0], Q, Q[-1]])
        start = len(P)
        normal = prev = None
        count = 0
        for i in range(1, len(Q) - 2):
            for k in range(steps if i < len(Q) - 3 else steps + 1):
                u = k / steps
                p0, p1, p2, p3 = Q[i - 1], Q[i], Q[i + 1], Q[i + 2]
                point = 0.5 * (2 * p1 + (p2 - p0) * u + (2 * p0 - 5 * p1 + 4 * p2 - p3) * u * u + (3 * p1 - p0 - 3 * p2 + p3) * u ** 3)
                t = 0.5 * ((p2 - p0) + 2 * (2 * p0 - 5 * p1 + 4 * p2 - p3) * u + 3 * (3 * p1 - p0 - 3 * p2 + p3) * u * u)
                t = t / (np.linalg.norm(t) or 1)
                if normal is None:
                    normal = np.cross(t, [0, 1, 0] if abs(t[1]) < .9 else [1, 0, 0])
                else:
                    normal = normal - (normal @ t) * t
                normal = normal / np.linalg.norm(normal)
                binormal = np.cross(t, normal)
                for r in ring:
                    o = normal * np.cos(r) + binormal * np.sin(r)
                    P.append(point + o * radius)
                    N.append(o)
                count += 1
        for k in range(count - 1):
            for j in range(sides):
                a, b = start + k * sides + j, start + k * sides + (j + 1) % sides
                T += [(a, b + sides, b), (a, a + sides, b + sides)]
    P, N, T = np.array(P), np.array(N), np.array(T)
    C = np.empty((len(P), 4), np.uint8)
    C[:] = (*colour, 255)
    return P, ttr.facing(P, T, N), N, C


def shade(c, k):
    return tuple(int(min(255, round(v * k))) for v in c)


def strand(i, colour, length=STALK, radius=3.2, twist=5.5, sides=8, steps=24):
    """One of the stalk's three strands: a tube winding about the axis from y = 0 down to y = -length."""
    ring = np.linspace(0, 2 * np.pi, sides, endpoint=False)
    P, N, T = [], [], []
    for k in range(steps + 1):
        y = -length * k / steps
        a = 2 * np.pi * i / 3 + k / steps * np.pi * .8
        c = np.array([twist * np.cos(a), y, twist * np.sin(a)])
        for r in ring:
            n = np.array([np.cos(r), 0, np.sin(r)])
            P.append(c + n * radius)
            N.append(n)
    for k in range(steps):
        for j in range(sides):
            a, b = k * sides + j, k * sides + (j + 1) % sides
            T += [(a, b, b + sides), (a, b + sides, a + sides)]
    P, N, T = np.array(P), np.array(N), np.array(T)
    C = np.empty((len(P), 4), np.uint8)
    C[:] = (*colour, 255)
    return P, ttr.facing(P, T, N), N, C


def screw(Ra, ta, Rb, tb):
    """The turn about one axis and slide along it that takes place a (R, t) to place b: axis, a point on it, angle
    (degrees), slide."""
    R = Rb @ Ra.T
    t = tb - R @ ta
    rv = Rotation.from_matrix(R).as_rotvec()
    angle = np.linalg.norm(rv)
    u = rv / angle
    slide = t @ u
    # the point p on the axis: (I - R) p = t - slide u, in the plane at right angles to u
    p = np.linalg.lstsq(np.eye(3) - R, t - slide * u, rcond=None)[0]
    p -= u * (p @ u)
    return u, p, np.degrees(angle), slide


def main(source, out):
    source, out = Path(source), Path(out)
    meshes = {}

    # ---- prefusion: 6XKL
    pre = read(source / "6XKL.cif")
    chains = sorted({a["chain"] for a in pre})
    origin, axes = frame(pre, chains, 1138, 1146)
    place(pre, origin, axes)
    top = xyz(pre)[:, 1].max()
    rbd_mid = {c: np.array(list(cas(pre, c, *RBD_RANGE).values())).mean(0) for c in chains}
    up_chain = max(chains, key=lambda c: rbd_mid[c][1])
    print("RBD heights:", {c: round(v[1], 1) for c, v in rbd_mid.items()}, "up:", up_chain, "top", round(top, 1))

    for i, c in enumerate(chains):
        mine = [a for a in pre if a["chain"] == c]
        s1 = [a for a in mine if a["n"] <= S1_END and not RBD_RANGE[0] <= a["n"] <= RBD_RANGE[1]]
        s2 = [a for a in mine if a["n"] >= S2_START]
        meshes[f"S1 {i}"] = surface(xyz(s1), shade(S1, SHADE[i]))
        meshes[f"S2 {i}"] = surface(xyz(s2), shade(S2, SHADE[i]))

    # One RBD mesh, from the up copy's RBD, about its own middle.
    rbd_atoms = [a for a in pre if a["chain"] == up_chain and RBD_RANGE[0] <= a["n"] <= RBD_RANGE[1]]
    X = xyz(rbd_atoms)
    mid = X.mean(0)
    m = surface(X - mid, RBD)
    # The epitope: the top of the receptor-binding motif, pushed out from the RBD's middle.
    rbm = np.array(list(cas(pre, up_chain, *RBM).values())) - mid
    out_dir = rbm.mean(0) / np.linalg.norm(rbm.mean(0))
    epitope = out_dir * (np.max(m[0] @ out_dir))
    # A lighter patch on the RBD where antibodies land, so the eye finds it.
    d = np.linalg.norm(m[0] - epitope, axis=1)
    f = np.clip((22 - d) / 10, 0, 1)[:, None] * .55
    C = m[3].copy()
    C[:, :3] = (C[:, :3] * (1 - f) + np.array([255, 240, 170]) * f).round()
    meshes["RBD"] = (m[0], m[1], m[2], C)
    canon = {k: v - mid for k, v in cas(pre, up_chain, *RBD_RANGE).items()}

    # Places of that mesh for each copy: down and up.
    s2ca = {c: cas(pre, c, S2_START, 1146) for c in chains}
    def turn_between(a, b):               # the three-fold step that takes copy a's S2 onto copy b's
        return ttr.fit(*common(s2ca[a], s2ca[b]))
    places = {}
    downs = [c for c in chains if c != up_chain]
    for c in chains:
        if c == up_chain:
            up = (np.eye(3), mid)
            R, t = turn_between(downs[0], c)
            Rd, td = ttr.fit(*common(canon, cas(pre, downs[0], *RBD_RANGE)))
            down = (R @ Rd, R @ td + t)
        else:
            down = ttr.fit(*common(canon, cas(pre, c, *RBD_RANGE)))
            R, t = turn_between(up_chain, c)
            up = (R, R @ mid + t)
        places[c] = (down, up)
        A, B = common(canon, cas(pre, c, *RBD_RANGE))
        here = up if c == up_chain else down
        print(f"copy {c}: RBD placed {np.sqrt((((A @ here[0].T + here[1]) - B) ** 2).sum(1).mean()):.2f} Å from the"
              f" structure's; swing {np.degrees(np.linalg.norm(Rotation.from_matrix(up[0] @ down[0].T).as_rotvec())):.1f} deg")

    # ---- the stalk under it (drawn, not a structure: in 6XKL the spike ends at residue 1146), three strands twisting
    # down to the membrane, each in its copy's S2 colour.
    meshes["Stalk"] = ttr.join([strand(i, shade(S2, SHADE[i])) for i in range(3)])

    # ---- postfusion: 6XRA
    post = read(source / "6XRA.cif")
    pchains = sorted({a["chain"] for a in post})
    porigin, paxes = frame(post, pchains, 1190, 1197)
    place(post, porigin, paxes)
    # Its HR1 helices reach about 30 Å past the HR2 ends: the origin goes to its lowest atom, where the fusion peptide and
    # the membrane anchor would both be once it has sprung (neither is in the structure).
    low = xyz(post)[:, 1].min()
    for a in post:
        a["xyz"] = a["xyz"] - [0, low, 0]
    ptop = xyz(post)[:, 1].max()
    parts = [surface(xyz([a for a in post if a["chain"] == c]), shade(POST, SHADE[i])) for i, c in enumerate(pchains)]
    meshes["Postfusion"] = ttr.join(parts)
    print("postfusion: top", round(ptop, 1), "width", (xyz(post).max(0) - xyz(post).min(0)).round())

    # ---- the antibody: an IgG (PDB 1IGT, the structure the Tunnel's IgG toy is made from), light chains pale
    igg = read(source / "1IGT.cif")
    X = xyz(igg)
    centre = X.mean(0)
    for a in igg:
        a["xyz"] = a["xyz"] - centre
    parts = []
    for c in sorted({a["chain"] for a in igg}):
        heavy = max(a["n"] for a in igg if a["chain"] == c) > 300
        # (as fine as transthyretin's surfaces, so its domains show: 3.0 Å steps, 2.1 Å spread; until 31.12.2026 it was
        # 5.2 Å, half the triangles but a blob)
        parts.append(surface(xyz([a for a in igg if a["chain"] == c]), HEAVY if heavy else LIGHT, grid=3.0, sigma=2.1))
    meshes["IgG"] = ttr.join(parts)
    # One Fab arm alone (light chain A with heavy chain B up to 225, as below), in the IgG's own frame so its tip is the
    # IgG's: the antibody of the spring movie close up, where a whole IgG would not fit beside the spike. Drawn as its
    # backbone, a tube through each chain's Cα as the spring's S2 is, in the IgG's colours.
    meshes["Fab"] = ttr.join([backbone(cas(igg, "A"), LIGHT),
                              backbone(cas(igg, "B", hi=225), HEAVY)])
    # The first Fab's tip (light chain A with heavy chain B): the middle of its six CDR loops, pushed out along the Fab
    # to the surface, and the way out of the tip.
    cdr = {"A": [(24, 34), (50, 56), (89, 97)], "B": [(26, 35), (50, 65), (95, 102)]}
    loops = np.array([a["xyz"] for a in igg if a["name"] == "CA" and a["chain"] in cdr
                      and any(lo <= a["n"] <= hi for lo, hi in cdr[a["chain"]])])
    fab = np.array([a["xyz"] for a in igg if a["name"] == "CA" and (a["chain"] == "A" or (a["chain"] == "B" and a["n"] <= 225))])
    fab_dir = loops.mean(0) - fab.mean(0)
    fab_dir /= np.linalg.norm(fab_dir)
    tip = loops.mean(0) + fab_dir * max(0.0, np.max(meshes["IgG"][0] @ fab_dir) - loops.mean(0) @ fab_dir)
    print("IgG: extent", (X.max(0) - X.min(0)).round(), "tip", tip.round(1), "Fab", fab_dir.round(2))

    with open(out / "spike_meshes.bin", "wb") as f:
        f.write(b"SPK1" + struct.pack("<i", len(meshes)))
        for name, (P, T, N, C) in meshes.items():
            b = name.encode()
            f.write(struct.pack("<i", len(b)) + b + struct.pack("<ii", len(P), len(T)))
            f.write(P.astype("<f4").tobytes() + N.astype("<f4").tobytes() + C.astype(np.uint8).tobytes()
                    + T.astype("<i4").tobytes())
            print(f"  {name}: {len(P)} vertices, {len(T)} triangles")
        for c in chains:
            (Rd, td), (Ru, tu) = places[c]
            for R, t in ((Rd, td), (Ru, tu)):
                f.write(struct.pack("<7f", *t, *Rotation.from_matrix(R).as_quat()))
            u, p, angle, slide = screw(Rd, td, Ru, tu)
            f.write(struct.pack("<8f", *u, *p, angle, slide))
            f.write(struct.pack("<f", 1.0 if c == up_chain else 0.0))
        f.write(struct.pack("<6f", *epitope, *out_dir))
        for c in chains:
            ca = cas(pre, c)
            for n in PROLINES:
                f.write(struct.pack("<3f", *ca[n]))
        f.write(struct.pack("<3f", top, ptop, STALK))
        f.write(struct.pack("<6f", *tip, *fab_dir))
    print("triangles in all:", sum(len(v[1]) for v in meshes.values()))


if __name__ == "__main__":
    main(*sys.argv[1:3])
