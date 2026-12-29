"""Makes the shapes of the "Ribosome assembly" movie: the E. coli 30S ribosomal subunit, its 16S rRNA and the 20
proteins S2 to S21, from the cryo-EM structure PDB 7K00 (Watson et al., eLife 2020; the 70S ribosome at 2.0 Å, of which
the 30S half is used).

    python3 ribosome_meshes.py <folder with 7K00.cif> <output folder>

(numpy and scipy; the structure is at https://files.rcsb.org/download/7K00.cif.gz, unzipped. It borrows the surface
code of ../Transthyretin/make_meshes.py.)
Writes ribosome_meshes.bin, read by RibosomeBuilder (Tunnel > Movie > Build Ribosome Assembly).

The subunit's frame (ångströms): origin at the middle of the 30S, y up from the body to the head, z toward the 50S
(the side that faces the large subunit in a whole ribosome, so that side faces whoever looks into the box), x across.
Written for Unity: left-handed (z turned round), triangles facing out by cross(b - a, c - a).

The 16S rRNA is drawn as a tube along its backbone (its phosphorus atoms, eased), one mesh for each of its four domains,
in its folded place. Its apart shape is a drawing, not a structure: each domain is cut into a few pieces (its rings
grouped by place, so both strands of a helix stay together), and before any protein binds each piece sits moved out from
its domain's middle and turned a little, and each domain moved away from the others. The movie brings each piece home as
the proteins that touch it in 7K00 bind: a piece held by S4 and S16 closes half when S4 binds and the rest when S16 does;
a piece no protein touches follows the whole. Nobody has a structure of 16S rRNA before its proteins bind, nor of the
order its pieces close in; the drawing only shows that proteins pull the RNA together.

ribosome_meshes.bin, little-endian: 'RIB2', int meshes; for each: int name length, name (utf-8), int vertices, int
triangles, float32 position[v][3], float32 normal[v][3], uint8 colour[v][4], int32 triangle[t][3], int 0 (no loose shape;
RIB1 had one here). Then int places; for each: int name length, name, float32 middle[3], float32 outward[3] (unit),
float32 reach (Å from the middle to its farthest atom), float32 label[3] (a point just outside it along outward, for its
name), float32 shift[3] (zero: a protein rides its RNA, below), int domain (the 16S domain it touches most, 0 to 3, or -1
for a domain itself). Then the apart shape: int sides (vertices round each ring; a domain mesh's vertex v is on its ring
v / sides); for each of the four domains: int rings, float32 apart[rings][3] (how far each ring sits from its folded place
before anything binds, Å), int32 held[rings][3] (the proteins that bring it home, 0 to 19 for S2 to S21, or -1), float32
weight[rings][3] (each one's share; what is left follows the whole). Then for each protein, S2 to S21: int32 anchor[6]
(the rings it touches most, counted through all four domains, or -1), float32 anchorWeight[6]: it rides those rings.
"""
import struct, sys
from pathlib import Path
import numpy as np
from scipy.spatial import cKDTree

sys.path.insert(0, str(Path(__file__).resolve().parent.parent / "Transthyretin"))
import make_meshes as ttr  # noqa: E402  (smooth_surface, mesh, join, smooth)

# The four domains of 16S rRNA (E. coli numbering) and their tints: pale, so the proteins' colours stand out.
# Domain ranges from Xu & Culver, RNA 16:1990 (2010).
DOMAINS = [("5' domain", 1, 566, (176, 190, 226)),       # the body
           ("Central domain", 567, 915, (178, 214, 182)),  # the platform
           ("3' major domain", 916, 1396, (226, 204, 170)),  # the head
           ("3' minor domain", 1397, 1542, (214, 184, 214))]  # helices 44 and 45, down the interface side
PROTEIN = (236, 236, 236)
TUBE_R, SIDES = 4.2, 8           # the rRNA tube's radius (Å) and how many sides it has
PIECES = (12, 8, 10, 3)          # how many pieces each domain is cut into for its apart shape
PIECE_OUT, DOMAIN_AWAY = 24.0, 34.0  # apart: each piece out from its domain's middle, each domain away from the others (Å)
PIECE_TURN = (16.0, 30.0)        # and each piece turned by this many degrees, about a random axis
SMOOTH_RINGS = 4.0               # the apart shape and holds are eased along the chain over this many rings, so it stays whole
CONTACT = 5.0                    # a protein atom this close (Å) to an rRNA atom touches it
ROOM = 196.0                     # the apart RNA, with its tube and its motion, stays this close to the middle (Å; the box is ±208)
SEED = 30


def read(path):
    """Atoms of the 30S (entities 1 to 21: 16S rRNA, S2 to S21) without hydrogens or water, and the 23S rRNA's
    phosphorus atoms (entity 22, only to find which way the 50S lies)."""
    cols, out, p23, reading = [], [], [], False
    for line in open(path):
        s = line.strip()
        if s.startswith("_atom_site."):
            cols.append(s.split()[0][11:])
            continue
        if cols and not reading and not s.startswith("_"):
            reading = True
        if reading:
            if not s or s.startswith("#"):
                break
            c = dict(zip(cols, s.split()))
            e = int(c["label_entity_id"])
            if e > 22 or c["type_symbol"] in ("H", "D") or c["label_alt_id"] not in (".", "A"):
                continue
            x = np.array([float(c["Cartn_x"]), float(c["Cartn_y"]), float(c["Cartn_z"])])
            if e == 22:
                if c["label_atom_id"] == "P":
                    p23.append(x)
                continue
            out.append(dict(entity=e, n=int(c["auth_seq_id"]), name=c["label_atom_id"].strip('"'), xyz=x))
    return out, np.array(p23)


def tube(paths, r, sides):
    """A closed tube along each path (points in order), parallel-transported rings; one mesh. Positions and normals."""
    P, N, T, at = [], [], [], 0
    for Q in paths:
        t = np.gradient(Q, axis=0)
        t /= np.linalg.norm(t, axis=1, keepdims=True)
        u = np.cross(t[0], [1, 0, 0] if abs(t[0][0]) < .8 else [0, 1, 0])
        u /= np.linalg.norm(u)
        U = []
        for k in range(len(Q)):
            u = u - t[k] * (u @ t[k])
            u /= np.linalg.norm(u)
            U.append(u)
        U = np.array(U)
        W = np.cross(t, U)
        ang = np.arange(sides) * 2 * np.pi / sides
        n = (np.cos(ang)[None, :, None] * U[:, None] + np.sin(ang)[None, :, None] * W[:, None]).reshape(-1, 3)
        P.append(np.repeat(Q, sides, 0) + n * r)
        N.append(n)
        k = np.arange(len(Q) - 1)[:, None] * sides
        j = np.arange(sides)[None, :]
        a, b = k + j, k + (j + 1) % sides
        T.append(np.stack([a, a + sides, b, b, a + sides, b + sides], -1).reshape(-1, 3) + at)
        at += len(Q) * sides
    P, N, T = np.vstack(P), np.vstack(N), np.vstack(T)
    return P, T, N


def backbone(atoms, lo, hi):
    """The 16S backbone from residue lo to hi: its phosphorus atoms (or C4' where P is missing), split where the model
    has a gap. Returns the paths and their residue numbers."""
    by = {}
    for a in atoms:
        if a["entity"] == 1 and lo <= a["n"] <= hi and a["name"] in ("P", "C4'"):
            if a["name"] == "P" or a["n"] not in by:
                by[a["n"]] = a["xyz"]
    ns = sorted(by)
    paths, numbers, cur = [], [], [ns[0]]
    for n in ns[1:]:
        if n - cur[-1] > 2 or np.linalg.norm(by[n] - by[cur[-1]]) > 9.5:
            paths.append(cur)
            cur = []
        cur.append(n)
    paths.append(cur)
    paths = [p for p in paths if len(p) >= 3]
    return [np.array([by[n] for n in p]) for p in paths], paths


def kmeans(X, k, seed):
    """k groups of the points X by place (plain k-means, seeded); returns each point's group."""
    rng = np.random.default_rng(seed)
    C = X[rng.choice(len(X), k, replace=False)]
    for _ in range(60):
        g = np.argmin(((X[:, None] - C[None]) ** 2).sum(-1), 1)
        C = np.array([X[g == j].mean(0) if np.any(g == j) else C[j] for j in range(k)])
    return g


def ease(V, lengths, sigma):
    """Values on rings eased along each path (Gaussian over sigma rings), never across a gap in the chain."""
    out, at = np.empty_like(V), 0
    r = int(3 * sigma)
    w = np.exp(-0.5 * (np.arange(-r, r + 1) / sigma) ** 2)
    for n in lengths:
        seg = V[at:at + n]
        pad = np.concatenate([np.repeat(seg[:1], r, 0), seg, np.repeat(seg[-1:], r, 0)])
        out[at:at + n] = sum(w[j] * pad[j:j + n] for j in range(2 * r + 1)) / w.sum()
        at += n
    return out


def turn(axis, degrees):
    a = axis / np.linalg.norm(axis)
    t = np.radians(degrees)
    K = np.array([[0, -a[2], a[1]], [a[2], 0, -a[0]], [-a[1], a[0], 0]])
    return np.eye(3) + np.sin(t) * K + (1 - np.cos(t)) * K @ K


def main(source, out):
    source, out = Path(source), Path(out)
    atoms, p23 = read(source / "7K00.cif")
    every = np.array([a["xyz"] for a in atoms])
    centre = (every.max(0) + every.min(0)) / 2
    def mid(lo, hi):
        return np.array([a["xyz"] for a in atoms if a["entity"] == 1 and lo <= a["n"] <= hi]).mean(0)
    # y from the body (5' domain) to the head (3' major); z toward the 50S; x across
    y = mid(916, 1396) - mid(1, 566)
    y /= np.linalg.norm(y)
    z = p23.mean(0) - every.mean(0)
    z -= y * (z @ y)
    z /= np.linalg.norm(z)
    axes = np.stack([np.cross(y, z), y, z])
    for a in atoms:
        a["xyz"] = axes @ (a["xyz"] - centre)
    every = np.array([a["xyz"] for a in atoms])
    centre = (every.max(0) + every.min(0)) / 2
    for a in atoms:
        a["xyz"] = a["xyz"] - centre
    every = every - centre
    print("30S size (Å, x y z):", (every.max(0) - every.min(0)).round())
    meshes, places = {}, []
    flip = np.array([1, 1, -1])

    # which protein atoms touch which rRNA residues (7K00), for the holds and the anchors
    rna = [a for a in atoms if a["entity"] == 1]
    rna_tree = cKDTree(np.array([a["xyz"] for a in rna]))
    rna_domain = np.array([next(k for k, d in enumerate(DOMAINS) if a["n"] <= d[2]) for a in rna])
    touch = {}  # (residue, protein 0-19) -> atom contacts
    for e in range(2, 22):
        X = np.array([a["xyz"] for a in atoms if a["entity"] == e])
        for js in rna_tree.query_ball_point(X, CONTACT):
            for j in js:
                key = (rna[j]["n"], e - 2)
                touch[key] = touch.get(key, 0) + 1

    # ---- 16S rRNA: a tube per domain in its folded place, with its apart shape
    rng = np.random.default_rng(SEED)
    rings_of = {}            # residue -> (global ring index): the first ring on it
    apart_all, held_all, reaches, start = [], [], [], 0
    for i, (name, lo, hi, tint) in enumerate(DOMAINS):
        raw, numbers = backbone(atoms, lo, hi)
        paths = [ttr.smooth(p, 2, 2) for p in raw]
        lengths = [len(p) for p in paths]
        # each ring's residue (smooth makes two rings a residue, and one more at the end)
        residue = np.concatenate([np.array(nums)[np.minimum(np.arange(len(p)) // 2, len(nums) - 1)] for p, nums in zip(paths, numbers)])
        R = np.vstack(paths)
        for j, n in enumerate(residue):
            rings_of.setdefault(int(n), start + j)
        middle = R.mean(0)
        away = middle * [1, 0.35, 1]
        away /= max(np.linalg.norm(away), 1e-6)
        group = kmeans(R, PIECES[i], SEED + i)
        apart = np.zeros_like(R)
        hold = np.zeros((len(R), 21))   # 20 proteins, then "follows the whole"
        for g in range(PIECES[i]):
            m = group == g
            centre = R[m].mean(0)
            out_dir = centre - middle
            out_dir /= max(np.linalg.norm(out_dir), 1e-6)
            M = turn(rng.normal(size=3), rng.uniform(*PIECE_TURN))
            apart[m] = centre + (R[m] - centre) @ M.T + out_dir * PIECE_OUT + away * DOMAIN_AWAY - R[m]
            counts = np.zeros(20)
            for n in set(residue[m].tolist()):
                for q in range(20):
                    counts[q] += touch.get((int(n), q), 0)
            hold[m] = np.append(counts / counts.sum(), 0) if counts.sum() >= 12 else np.eye(21)[20]
        apart = ease(apart, lengths, SMOOTH_RINGS)
        hold = ease(hold, lengths, SMOOTH_RINGS)
        top = np.argsort(-hold[:, :20], 1)[:, :3]
        w = np.take_along_axis(hold[:, :20], top, 1)
        w[w < 0.04] = 0
        held_all.append((np.where(w > 0, top, -1), w))
        apart_all.append(apart)
        P, T, N = tube(paths, TUBE_R, SIDES)
        meshes[name] = (*ttr.mesh(P, T, N, tint), None, None)
        reach = np.linalg.norm(R + apart, axis=1).max()
        reaches.append(reach)
        print(f"  {name}: residues {numbers[0][0]}-{numbers[-1][-1]}, {sum(map(len, numbers))} seen, {len(paths)} pieces of chain, "
              f"{len(R)} rings, {PIECES[i]} apart pieces; apart it reaches {reach:.0f} Å from the middle")
        places.append((name, middle * flip, away * flip, np.linalg.norm(R - middle, axis=1).max(), (middle + away * 10) * flip, np.zeros(3), -1))
        start += len(R)
    # room in the container: the farthest apart ring from the middle, with the tube and the reach of the motion
    farthest = max(reaches) + TUBE_R + 6.0
    print(f"  apart, the RNA reaches {farthest:.0f} Å from the middle (room: {ROOM:.0f})")
    assert farthest <= ROOM, "the apart shape would leave the container: make PIECE_OUT or DOMAIN_AWAY smaller"

    # ---- the proteins S2 to S21 (entities 2 to 21), each riding the rings it touches most
    anchors = []
    for e in range(2, 22):
        name = f"S{e}"
        X = np.array([a["xyz"] for a in atoms if a["entity"] == e])
        P, T, N = ttr.smooth_surface(X)
        meshes[name] = (*ttr.mesh(P, T, N, PROTEIN), None, None)
        middle = X.mean(0)
        outward = middle / max(np.linalg.norm(middle), 1e-6)
        along = (X - middle) @ outward
        label = middle + outward * (along.max() + 7.0)
        near = [j for js in rna_tree.query_ball_point(X, 4.5) for j in js]
        domain = int(np.bincount(rna_domain[near], minlength=4).argmax())
        shift = np.zeros(3)
        mine = sorted(((c, n) for (n, q), c in touch.items() if q == e - 2 and n in rings_of), reverse=True)[:6]
        total = sum(c for c, _ in mine)
        anchors.append(([rings_of[n] for _, n in mine] + [-1] * (6 - len(mine)), [c / total for c, _ in mine] + [0.0] * (6 - len(mine))))
        print(f"  {name}: touches {', '.join(f'{DOMAINS[k][0]} {c}' for k, c in enumerate(np.bincount(rna_domain[near], minlength=4)) if c)}")
        places.append((name, middle * flip, outward * flip, np.linalg.norm(X - middle, axis=1).max(), label * flip, shift * flip, domain))

    with open(out / "ribosome_meshes.bin", "wb") as f:
        f.write(b"RIB2" + struct.pack("<i", len(meshes)))
        for name, (P, T, N, C, LP, LN) in meshes.items():
            b = name.encode()
            f.write(struct.pack("<i", len(b)) + b + struct.pack("<ii", len(P), len(T)))
            f.write(P.astype("<f4").tobytes() + N.astype("<f4").tobytes() + C.tobytes() + T.astype("<i4").tobytes())
            f.write(struct.pack("<i", 0 if LP is None else 1))
            if LP is not None:
                f.write(LP.astype("<f4").tobytes() + LN.astype("<f4").tobytes())
            print(f"  {name}: {len(P)} vertices, {len(T)} triangles")
        f.write(struct.pack("<i", len(places)))
        for name, middle, outward, reach, label, shift, domain in places:
            b = name.encode()
            f.write(struct.pack("<i", len(b)) + b + struct.pack("<13fi", *middle, *outward, reach, *label, *shift, domain))
        f.write(struct.pack("<i", SIDES))
        for apart, (held, w) in zip(apart_all, held_all):
            f.write(struct.pack("<i", len(apart)) + (apart * flip).astype("<f4").tobytes()
                    + held.astype("<i4").tobytes() + w.astype("<f4").tobytes())
        for ring, weight in anchors:
            f.write(np.array(ring, "<i4").tobytes() + np.array(weight, "<f4").tobytes())
    print("wrote", out / "ribosome_meshes.bin")


if __name__ == "__main__":
    main(*sys.argv[1:3])
