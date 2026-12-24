"""Makes the shapes of the "Tafamidis and transthyretin" movie and the ribbon models of its two molecule toys.

    python3 make_meshes.py <folder with 3TCT-assembly1.cif, 2QGB-assembly1.cif, 9PX6.cif> <output folder>

(numpy and scipy; the structures are at https://files.rcsb.org/download/<name>)
Writes ttr_meshes.bin (read by TransthyretinBuilder: Tunnel > Movie > Build Transthyretin) and, for the toys,
transthyretin_2qgb.glb and transthyretin_tafamidis_3tct.glb, which go in Assets/Molecules/proteins/Transthyretin and
Assets/Molecules/proteins/Transthyretin tafamidis (Tunnel > Molecules > Update Molecule Library makes the toys).

Transthyretin (TTR) is four copies of one protein. A and B make one dimer (a strong interface), A-2 and B-2 the other;
the two dimers meet at a weaker interface, and tafamidis lies in the two thyroxine sites there. The tetramer's frame
(ångströms): origin at its centre, x along the channel that holds the two sites, y from the second dimer to the first.
Everything is written for Unity: left-handed (z turned round), triangles facing out by cross(b - a, c - a).

ttr_meshes.bin, little-endian: 'TTR1', int meshes; for each: int name length, name (utf-8), int vertices, int
triangles, float32 position[v][3], float32 normal[v][3], uint8 colour[v][4], int32 triangle[t][3]; then 2 x (float32
position[3], quaternion[4] x y z w): where tafamidis lies in each site; 6 x float32 position[3]: the middles of the two
dimers and the four copies in the tetramer; float32 rise (Å), twist (degrees) per layer of the fibril.
"""
import struct, sys
from pathlib import Path
import numpy as np
from scipy import ndimage
from scipy.spatial import cKDTree
from scipy.spatial.transform import Rotation

GRID, SIGMA, LEVEL = 2.9, 2.1, 0.55   # Å per grid step, how far each atom spreads, the surface's level
RISE, TWIST = 4.85, -1.26             # per layer of the fibril (9PX6, _em_helical_entity)
# The movie: every folded copy the same yellow-orange (TunnelTransthyretin turns it more orange as it comes apart: its
# k_Whole is FOLDED), a little darker along the seams where copies meet. Orange: misfolded, and amyloid. Lime: tafamidis.
FOLDED, SEAM = (250, 186, 58), .55
# The toys: a colour for each copy, blues for one dimer and teals for the other.
CHAINS = ["A", "B", "A-2", "B-2"]
COLOUR = {"A": (58, 112, 205), "B": (124, 172, 240), "A-2": (24, 146, 150), "B-2": (112, 206, 200)}
AMYLOID, AMYLOID_END = (226, 84, 20), (246, 128, 44)
MISFOLDED = (240, 108, 30)
LIME = (190, 245, 60)
DRUG = {"C": LIME, "O": (240, 70, 50), "N": (60, 90, 240), "CL": (40, 170, 60)}
HELIX = [(74, 82)]
STRANDS = [(12, 18), (29, 35), (41, 48), (54, 55), (67, 73), (88, 97), (104, 112), (115, 123)]


def read(path):
    """Atoms without hydrogens or water, first alternative place only: dicts of chain, number, name, element, residue, xyz."""
    cols, out, reading = [], [], False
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
            if c["type_symbol"] in ("H", "D") or c["label_comp_id"] == "HOH" or c["label_alt_id"] not in (".", "A"):
                continue
            out.append(dict(chain=c["auth_asym_id"], n=int(c["auth_seq_id"]), name=c["label_atom_id"].strip('"'),
                            el=c["type_symbol"].upper(), res=c["label_comp_id"],
                            xyz=np.array([float(c["Cartn_x"]), float(c["Cartn_y"]), float(c["Cartn_z"])])))
    return out


def xyz(atoms):
    return np.array([a["xyz"] for a in atoms])


def ca(atoms, chain):
    return {a["n"]: a["xyz"] for a in atoms if a["chain"] == chain and a["name"] == "CA"}


def fit(P, Q):
    """The rotation R and shift t that best take P onto Q (R p + t)."""
    p, q = P.mean(0), Q.mean(0)
    U, _, Vt = np.linalg.svd((P - p).T @ (Q - q))
    D = np.diag([1, 1, np.sign(np.linalg.det(Vt.T @ U.T))])
    R = Vt.T @ D @ U.T
    return R, q - R @ p


def frame(atoms):
    """The tetramer's own axes (rows), and its centre."""
    X = {c: ca(atoms, c) for c in CHAINS}
    shared = sorted(set.intersection(*(set(x) for x in X.values())))
    M = {c: np.array([X[c][n] for n in shared]) for c in CHAINS}
    centre = np.mean([M[c].mean(0) for c in CHAINS], axis=0)
    dimer1 = (M["A"].mean(0) + M["B"].mean(0)) / 2
    y = dimer1 - (M["A-2"].mean(0) + M["B-2"].mean(0)) / 2
    y /= np.linalg.norm(y)
    # the crystal's two-fold (A to A-2) runs along the channel
    R, _ = fit(M["A"], M["A-2"])
    x = Rotation.from_matrix(R).as_rotvec()
    x -= y * (x @ y)
    x /= np.linalg.norm(x)
    if (M["A"].mean(0) - centre) @ x < 0:
        x = -x
    return centre, np.stack([x, y, np.cross(x, y)])


# ------------------------------------------------------------------------------------------------------------ surfaces
def smooth_surface(X, channel=None):
    """A smooth surface round these atoms; channel (points, radius): kept open (so coarse a surface would close over it)."""
    lo = X.min(0) - 4 * SIGMA
    shape = np.ceil((X.max(0) + 4 * SIGMA - lo) / GRID).astype(int) + 1
    grid = np.zeros(shape)
    g = (X - lo) / GRID
    gi = np.floor(g).astype(int)
    f = g - gi
    for d in np.ndindex(2, 2, 2):
        w = np.prod([f[:, k] if d[k] else 1 - f[:, k] for k in range(3)], axis=0)
        np.add.at(grid, tuple((gi + d).T), w)
    s = SIGMA / GRID
    field = ndimage.gaussian_filter(grid, s, mode="constant") * (2 * np.pi) ** 1.5 * s ** 3
    if channel is not None:
        points, radius = channel
        at = lo + np.stack(np.meshgrid(*map(np.arange, shape), indexing="ij"), -1) * GRID
        d = cKDTree(points).query(at.reshape(-1, 3))[0].reshape(shape)
        field = np.minimum(field, LEVEL + (d - radius) / GRID * .5)
    P, T = surface_nets(field - LEVEL)
    grad = np.stack(np.gradient(field), -1)
    N = np.stack([ndimage.map_coordinates(grad[..., k], P.T, order=1) for k in range(3)], 1)
    N = -N / np.maximum(np.linalg.norm(N, axis=1, keepdims=True), 1e-9)
    return keep_largest(lo + P * GRID, T, N)


def surface_nets(f):
    inside = f > 0
    corners = np.array([(a, b, c) for a in (0, 1) for b in (0, 1) for c in (0, 1)])
    n = np.array(f.shape) - 1
    cs = np.stack([inside[a:a + n[0], b:b + n[1], c:c + n[2]] for a, b, c in corners])
    cells = np.argwhere(cs.any(0) & ~cs.all(0))
    index = -np.ones(n, int)
    index[tuple(cells.T)] = np.arange(len(cells))
    pos, count = np.zeros((len(cells), 3)), np.zeros(len(cells))
    for i in range(8):
        for j in range(i + 1, 8):
            if np.abs(corners[i] - corners[j]).sum() != 1:
                continue
            a, b = f[tuple((cells + corners[i]).T)], f[tuple((cells + corners[j]).T)]
            m = (a > 0) != (b > 0)
            t = a[m] / (a[m] - b[m])
            pos[m] += corners[i] + (corners[j] - corners[i]) * t[:, None]
            count[m] += 1
    pos = cells + pos / count[:, None]
    quads = []
    for axis in range(3):
        u, v = (axis + 1) % 3, (axis + 2) % 3
        a = np.take(inside, range(f.shape[axis] - 1), axis)
        b = np.take(inside, range(1, f.shape[axis]), axis)
        e = np.argwhere(a != b)
        e = e[(e[:, u] > 0) & (e[:, v] > 0) & (e[:, u] < n[u]) & (e[:, v] < n[v])]
        def cell(du, dv):
            c = e.copy()
            c[:, u] -= du
            c[:, v] -= dv
            return index[tuple(c.T)]
        quads.append(np.stack([cell(1, 1), cell(0, 1), cell(0, 0), cell(1, 0)], 1))
    q = np.vstack(quads)
    return pos, np.vstack([q[:, [0, 1, 2]], q[:, [0, 2, 3]]])


def keep_largest(P, T, N):
    from scipy.sparse import coo_matrix
    from scipy.sparse.csgraph import connected_components
    e = np.vstack([T[:, [0, 1]], T[:, [1, 2]]])
    _, label = connected_components(coo_matrix((np.ones(len(e)), e.T), shape=(len(P), len(P))), directed=False)
    big = np.bincount(label).argmax()
    keep = label == big
    remap = np.cumsum(keep) - 1
    return P[keep], remap[T[keep[T[:, 0]]]], N[keep]


def facing(P, T, N):
    """Triangles turned so cross(b - a, c - a) points as the normals do."""
    n = np.cross(P[T[:, 1]] - P[T[:, 0]], P[T[:, 2]] - P[T[:, 0]])
    flip = (n * N[T].sum(1)).sum(1) < 0
    T = T.copy()
    T[flip] = T[flip][:, ::-1]
    return T


def mesh(P, T, N, colour):
    """A mesh for Unity (z turned round)."""
    P, N = P * [1, 1, -1], N * [1, 1, -1]
    C = np.empty((len(P), 4), np.uint8)
    C[:] = (*colour, 255) if np.ndim(colour) == 1 else np.hstack([colour, np.full((len(P), 1), 255)])
    return P, facing(P, T, N), N, C


def join(parts):
    P, T, N, C, at = [], [], [], [], 0
    for p, t, n, c in parts:
        P.append(p); T.append(t + at); N.append(n); C.append(c)
        at += len(p)
    return np.vstack(P), np.vstack(T), np.vstack(N), np.vstack(C)


# --------------------------------------------------------------------------------------------------------- small shapes
def ball(centre, r, colour, steps=1):
    t = (1 + 5 ** .5) / 2
    v = np.array([(-1, t, 0), (1, t, 0), (-1, -t, 0), (1, -t, 0), (0, -1, t), (0, 1, t), (0, -1, -t), (0, 1, -t),
                  (t, 0, -1), (t, 0, 1), (-t, 0, -1), (-t, 0, 1)], float)
    f = [(0, 11, 5), (0, 5, 1), (0, 1, 7), (0, 7, 10), (0, 10, 11), (1, 5, 9), (5, 11, 4), (11, 10, 2), (10, 7, 6), (7, 1, 8),
         (3, 9, 4), (3, 4, 2), (3, 2, 6), (3, 6, 8), (3, 8, 9), (4, 9, 5), (2, 4, 11), (6, 2, 10), (8, 6, 7), (9, 8, 1)]
    v = list(v / np.linalg.norm(v[0]))
    for _ in range(steps):
        mid, g = {}, []
        def m(a, b):
            k = (min(a, b), max(a, b))
            if k not in mid:
                w = v[a] + v[b]
                v.append(w / np.linalg.norm(w))
                mid[k] = len(v) - 1
            return mid[k]
        for a, b, c in f:
            ab, bc, ca_ = m(a, b), m(b, c), m(c, a)
            g += [(a, ab, ca_), (b, bc, ab), (c, ca_, bc), (ab, bc, ca_)]
        f = g
    v = np.array(v)
    return mesh(centre + v * r, np.array(f), v, colour)


def stick(a, b, r, colour, sides=8):
    d = (b - a) / np.linalg.norm(b - a)
    u = np.cross(d, [1, 0, 0] if abs(d[0]) < .8 else [0, 1, 0])
    u /= np.linalg.norm(u)
    w = np.cross(d, u)
    ang = np.arange(sides) * 2 * np.pi / sides
    n = np.cos(ang)[:, None] * u + np.sin(ang)[:, None] * w
    k = np.arange(sides)
    j = (k + 1) % sides
    T = np.vstack([np.stack([k, j, k + sides], 1), np.stack([j, j + sides, k + sides], 1)])
    return mesh(np.vstack([a + n * r, b + n * r]), T, np.vstack([n, n]), colour)


def drug_model(atoms, ball_r, stick_r):
    X = xyz(atoms)
    parts = [ball(x, ball_r * (1.35 if a["el"] == "CL" else 1), DRUG[a["el"]]) for x, a in zip(X, atoms)]
    for i in range(len(X)):
        for j in range(i + 1, len(X)):
            if np.linalg.norm(X[i] - X[j]) < 1.9:
                m = (X[i] + X[j]) / 2
                parts += [stick(X[i], m, stick_r, DRUG[atoms[i]["el"]]), stick(m, X[j], stick_r, DRUG[atoms[j]["el"]])]
    return join(parts)


def smooth(P, k=2, times=1):
    """Points along a chain, eased and then k times as many (Catmull-Rom)."""
    P = P.copy()
    for _ in range(times):
        P[1:-1] = (P[:-2] + 2 * P[1:-1] + P[2:]) / 4
    if k == 1:
        return P
    Q = np.vstack([2 * P[0] - P[1], P, 2 * P[-1] - P[-2]])
    out = []
    for i in range(1, len(Q) - 2):
        for t in np.arange(k) / k:
            a, b, c, d = Q[i - 1:i + 3]
            out.append(.5 * (2 * b + (c - a) * t + (2 * a - 5 * b + 4 * c - d) * t * t + (3 * b - a - 3 * c + d) * t ** 3))
    return np.array(out + [Q[-2]])


def ribbon(P, U, width, thick, colour):
    """A flat band along P, U pointing across it (its broad way), with square edges."""
    T = np.gradient(P, axis=0)
    T /= np.linalg.norm(T, axis=1, keepdims=True)
    U = U - T * (U * T).sum(1, keepdims=True)
    U /= np.linalg.norm(U, axis=1, keepdims=True)
    W = np.cross(T, U)
    w, h = width[:, None] / 2, thick[:, None] / 2
    faces = [(U * w + W * h, -U * w + W * h, W), (-U * w - W * h, U * w - W * h, -W),
             (U * w - W * h, U * w + W * h, U), (-U * w + W * h, -U * w - W * h, -U)]
    n, k, parts = len(P), np.arange(len(P) - 1), []
    for a, b, N in faces:
        tri = np.vstack([np.stack([k, k + n, k + 1], 1), np.stack([k + n, k + n + 1, k + 1], 1)])
        parts.append(mesh(np.vstack([P + a, P + b]), tri, np.vstack([N, N]), colour))
    for i, s in ((0, -1), (n - 1, 1)):
        c = np.array([P[i] + U[i] * w[i] + W[i] * h[i], P[i] - U[i] * w[i] + W[i] * h[i], P[i] - U[i] * w[i] - W[i] * h[i], P[i] + U[i] * w[i] - W[i] * h[i]])
        parts.append(mesh(c, np.array([(0, 1, 2), (0, 2, 3)]), np.repeat(s * T[i:i + 1], 4, 0), colour))
    return join(parts)


def runs(numbers):
    """Stretches of residues seen without a break."""
    out = [[numbers[0]]]
    for n in numbers[1:]:
        if n == out[-1][-1] + 1:
            out[-1].append(n)
        else:
            out.append([n])
    return [r for r in out if len(r) > 2]


def cartoon(atoms, chain, colour):
    """A chain as a ribbon: broad arrows for its strands, a broad band for its helix, a cord elsewhere."""
    CA = ca(atoms, chain)
    O = {a["n"]: a["xyz"] for a in atoms if a["chain"] == chain and a["name"] == "O"}
    C = {a["n"]: a["xyz"] for a in atoms if a["chain"] == chain and a["name"] == "C"}
    parts, k = [], 6
    for r in runs(sorted(CA)):
        P = np.array([CA[n] for n in r])
        U = np.array([O[n] - C[n] for n in r])
        for i in range(1, len(U)):
            if U[i] @ U[i - 1] < 0:
                U[i] = -U[i]
        U = np.array([U[max(0, i - 1):i + 2].mean(0) for i in range(len(U))])
        strand = np.array([any(a <= n <= b for a, b in STRANDS) for n in r])
        S = P.copy()
        S[1:-1] = np.where(strand[1:-1, None], (P[:-2] + 2 * P[1:-1] + P[2:]) / 4, P[1:-1])
        fine = smooth(S, k)
        at = np.linspace(0, len(r) - 1, len(fine))
        Uf = np.stack([np.interp(at, range(len(r)), U[:, d]) for d in range(3)], 1)
        w, h = np.full(len(fine), 1.1), np.full(len(fine), 1.1)
        for i, x in enumerate(at):
            n = r[0] + x
            for a, b in STRANDS:
                if b - a > 2 and a <= n <= b:
                    w[i], h[i] = (3.4 if n < b - 1.6 else max(1.1, 5.4 * (b - n) / 1.6)), .9
            for a, b in HELIX:
                if a <= n <= b:
                    w[i], h[i] = 4.2, .9
        parts.append(ribbon(fine, Uf, w, h, colour))
    return join(parts)


# ---------------------------------------------------------------------------------------------------------- the fibril
def fibril_layer(path):
    """One copy of the protein in the fibril (9PX6, chain C, from inside the stack): its chain, laid across the axis."""
    atoms = read(path)
    chains = sorted({a["chain"] for a in atoms})
    X = {c: ca(atoms, c) for c in chains}
    order = sorted(chains, key=lambda c: np.mean([v[2] for v in X[c].values()]))
    mid = order[len(order) // 2]
    # the axis: along z in the map; its place from the turn between neighbours
    a, b = (np.array([X[order[len(order) // 2 + d]][n] for n in sorted(X[mid])]) for d in (0, 1))
    R, t = fit(a, b)
    v = Rotation.from_matrix(R).as_rotvec(degrees=True)
    print(f"fibril: from one copy to the next {t[2] + (R @ a.mean(0) - a.mean(0))[2]:.2f} Å and {v[2]:.2f} degrees (chains {order})")
    centre = np.linalg.solve(np.eye(2) - R[:2, :2], t[:2])
    P = {n: np.array([*(p[:2] - centre), p[2] - a[:, 2].mean()]) for n, p in X[mid].items()}
    return [np.array([P[n] for n in r]) for r in runs(sorted(P))], sorted(P)


def layer_sides(pieces, across, high):
    """The layer's chain as an upright band with no top or bottom (inside the stack they can't be seen); the fibril's axis is x."""
    parts, total, done = [], sum(len(p) for p in pieces), 0
    for piece in pieces:
        P = smooth(piece[:, [2, 0, 1]] * [.35, 1, 1], 1, 1)        # axis first; nearly level
        T = np.gradient(P, axis=0) * [0, 1, 1]
        T /= np.linalg.norm(T, axis=1, keepdims=True)
        side = np.cross([1., 0, 0], T)
        n = len(P)
        f = ((done + np.arange(n)) / total)[:, None]
        base = np.array(AMYLOID) * (1 - f) + np.array(AMYLOID_END) * f
        k = np.arange(n - 1)
        for s in (1, -1):
            V = np.vstack([P + side * s * across / 2 + np.array([d * high / 2, 0, 0]) for d in (-1, 1)])
            tri = np.vstack([np.stack([k, k + n, k + 1], 1), np.stack([k + n, k + n + 1, k + 1], 1)])
            shade = np.vstack([base * .62, base]).round().astype(np.uint8)
            parts.append(mesh(V, tri, np.vstack([side * s, side * s]), shade))
        done += n
    return join(parts)


def layer_whole(pieces, across, high):
    """The same with its top and bottom: the ends of the fibril."""
    parts = []
    for piece in pieces:
        P = smooth(piece[:, [2, 0, 1]] * [.35, 1, 1], 1, 1)
        U = np.tile([1., 0, 0], (len(P), 1))
        parts.append(ribbon(P, U, np.full(len(P), high), np.full(len(P), across), AMYLOID_END))
    return join(parts)


def tangle(points=46, seed=5):
    """A misfolded copy: a loose tangle of chain. Drawn, not a structure."""
    rng = np.random.default_rng(seed)
    P, d = [np.zeros(3)], np.array([1., 0, 0])
    for _ in range(points - 1):
        d = d * .62 + rng.normal(size=3) * .62 - P[-1] * .035
        d /= np.linalg.norm(d)
        P.append(P[-1] + d * 5.2)
    P = smooth(np.array(P) - np.mean(P, 0), 2, 2)
    U = np.cross(np.gradient(P, axis=0), [.3, .5, .8])
    return ribbon(P, U, np.full(len(P), 4.2), np.full(len(P), 4.2), MISFOLDED)


def write_glb(path, P, T, N, C, name):
    """A GLB with vertex colours, in ångströms (from Unity's frame back to glTF's right-handed one)."""
    import json
    P, N, T = P * [1, 1, -1], N * [1, 1, -1], T[:, ::-1]
    c = C[:, :3] / 255                                                # glTF's vertex colours are linear, ours sRGB
    C = np.hstack([np.where(c <= .04045, c / 12.92, ((c + .055) / 1.055) ** 2.4) * 255, C[:, 3:]]).round().astype("u1")
    data = [P.astype("<f4").tobytes(), N.astype("<f4").tobytes(), C.tobytes(), T.astype("<u4").tobytes()]
    views, at = [], 0
    for d, target in zip(data, (34962, 34962, 34962, 34963)):
        views.append({"buffer": 0, "byteOffset": at, "byteLength": len(d), "target": target})
        at += len(d)
    doc = {"asset": {"version": "2.0"}, "scene": 0, "scenes": [{"nodes": [0]}], "nodes": [{"mesh": 0, "name": name}],
           "meshes": [{"name": name, "primitives": [{"attributes": {"POSITION": 0, "NORMAL": 1, "COLOR_0": 2}, "indices": 3, "material": 0}]}],
           "materials": [{"name": name, "pbrMetallicRoughness": {"metallicFactor": 0, "roughnessFactor": .7}}],
           "buffers": [{"byteLength": at}], "bufferViews": views,
           "accessors": [{"bufferView": 0, "componentType": 5126, "count": len(P), "type": "VEC3", "min": P.min(0).tolist(), "max": P.max(0).tolist()},
                         {"bufferView": 1, "componentType": 5126, "count": len(P), "type": "VEC3"},
                         {"bufferView": 2, "componentType": 5121, "normalized": True, "count": len(P), "type": "VEC4"},
                         {"bufferView": 3, "componentType": 5125, "count": T.size, "type": "SCALAR"}]}
    j = json.dumps(doc).encode()
    j += b" " * (-len(j) % 4)
    b = b"".join(data)
    with open(path, "wb") as f:
        f.write(struct.pack("<4sII", b"glTF", 2, 28 + len(j) + len(b)) + struct.pack("<I4s", len(j), b"JSON") + j + struct.pack("<I4s", len(b), b"BIN\0") + b)


def main(source, out):
    source, out = Path(source), Path(out)
    meshes = {}

    # ---- folded transthyretin, from the structure without a drug
    apo = read(source / "2QGB-assembly1.cif")
    centre, axes = frame(apo)
    for a in apo:
        a["xyz"] = axes @ (a["xyz"] - centre)
    holo = read(source / "3TCT-assembly1.cif")
    # the two structures laid on each other by their Cα atoms, so the drug's place is right in both
    pairs = [(ca(holo, c), ca(apo, c)) for c in CHAINS]
    P = np.array([h[n] for h, a in pairs for n in h if n in a])
    Q = np.array([a[n] for h, a in pairs for n in h if n in a])
    R, t = fit(P, Q)
    print(f"3TCT on 2QGB: {len(P)} Cα, {np.sqrt((((P @ R.T + t) - Q) ** 2).sum(1).mean()):.2f} Å apart")
    for a in holo:
        a["xyz"] = R @ a["xyz"] + t
    # The channel along x that holds the two sites, from each site's inner end out to its mouth, is kept open and drawn
    # somewhat wider than it is (at its narrowest an atom comes within 2.9 Å of its middle), so tafamidis can be seen in it.
    channel = np.array([(s * x, 0, 0) for s in (1, -1) for x in np.arange(5, 40, 1.)])
    near = cKDTree(xyz(apo)).query(channel)[0]
    print("the channel's room, 5 to 39 Å out:", near[:35:4].round(1))
    surfaces = {c: smooth_surface(xyz([a for a in apo if a["chain"] == c]), (channel, 5.2)) for c in CHAINS}
    parts = {c: mesh(*surfaces[c], FOLDED) for c in CHAINS}
    # Copies together, each darker where it comes close to the next, so they can be told apart in one colour.
    trees = {c: cKDTree(xyz([a for a in apo if a["chain"] == c]) * [1, 1, -1]) for c in CHAINS}
    def together(chains):
        shaded = []
        for c in chains:
            P, T, N, C = parts[c]
            d = np.min([trees[o].query(P)[0] for o in chains if o != c], axis=0)
            f = np.clip((d - 4.5) / 4.5, 0, 1)[:, None]
            C = C.copy()
            C[:, :3] = (C[:, :3] * (SEAM + (1 - SEAM) * f)).round()
            shaded.append((P, T, N, C))
        return join(shaded)
    print({c: (len(p[0]), len(p[1])) for c, p in parts.items()})
    whole = together(CHAINS)
    centres = {c: xyz([a for a in apo if a["chain"] == c]).mean(0) for c in CHAINS}
    print("copies' centres:", {c: v.round(1).tolist() for c, v in centres.items()})
    print("size", (whole[0].max(0) - whole[0].min(0)).round())

    # ---- tafamidis: one model, and where it lies in each site (the crystal shows two ways round in each; one is used)
    sites = [[a for a in holo if a["res"] == "3MI" and a["chain"] == c] for c in ("A", "B")]
    sites.sort(key=lambda s: -xyz(s)[:, 0].mean())                     # site 1 at +x
    base = [dict(a) for a in sites[0]]
    X = xyz(base)
    mid = X.mean(0)
    long = np.linalg.svd(X - mid)[2]
    long = long * np.array([[np.sign(np.linalg.det(long))], [1], [1]])
    for a in base:
        a["xyz"] = long @ (a["xyz"] - mid)
    meshes["Tafamidis"] = drug_model(base, 1.35, .9)
    # Site 2 is site 1 turned half round about the protein's third axis (it falls on the crystal's own site 2, 0.14 Å off;
    # atom by atom it doesn't, for the drug is drawn there with its two like sides the other way about).
    poses, drugs = [], []
    mirror = np.diag([1., 1, -1])
    for turn in (np.eye(3), np.diag([-1., -1, 1])):
        X = xyz(sites[0]) @ turn
        q = Rotation.from_matrix(mirror @ turn @ long.T @ mirror).as_quat()
        poses.append((mirror @ turn @ mid, q))
        drugs.append(X * [1, 1, -1])
        off = min(np.sqrt((cKDTree(xyz(s)).query(X)[0] ** 2).mean()) for s in sites)
        print(f"tafamidis at {(turn @ mid).round(1)}, {off:.2f} Å from the crystal's, nearest protein atom "
              f"{cKDTree(xyz([a for a in holo if a['res'] != '3MI'])).query(X)[0].min():.1f} Å")

    # The tetramer, with neither, either or both sites taken: round a taken site its surface is lit lime.
    def lit(m, taken):
        P, T, N, C = m
        C = C.copy()
        for k in taken:
            d = cKDTree(drugs[k]).query(P)[0]
            f = np.clip((15.0 - d) / 5.0, 0, 1)[:, None] * .95
            C[:, :3] = (C[:, :3] * (1 - f) + np.array(LIME) * f).round()
        return P, T, N, C
    for name, taken in (("Tetramer", ()), ("Tetramer 1", (0,)), ("Tetramer 2", (1,)), ("Tetramer 12", (0, 1))):
        meshes[name] = lit(whole, taken)
    # The two dimers and the four copies, each about its own middle (and where that is in the tetramer).
    places = []
    def centred(m):
        c = (m[0].max(0) + m[0].min(0)) / 2
        places.append(c)
        return (m[0] - c, *m[1:])
    meshes["Dimer 0"] = centred(together(["A", "B"]))
    meshes["Dimer 1"] = centred(together(["A-2", "B-2"]))
    for i, c in enumerate(CHAINS):
        meshes[f"Copy {i}"] = centred(parts[c])
    meshes["Misfolded"] = tangle()

    # ---- the fibril
    pieces, numbers = fibril_layer(source / "9PX6.cif")
    print("residues in the fibril:", [(r[0], r[-1]) for r in runs(numbers)])
    meshes["Fibril layer"] = layer_sides(pieces, 4.6, RISE)
    meshes["Fibril end"] = layer_whole(pieces, 4.7, RISE * .96)

    with open(out / "ttr_meshes.bin", "wb") as f:
        f.write(b"TTR1" + struct.pack("<i", len(meshes)))
        for name, (P, T, N, C) in meshes.items():
            b = name.encode()
            f.write(struct.pack("<i", len(b)) + b + struct.pack("<ii", len(P), len(T)))
            f.write(P.astype("<f4").tobytes() + N.astype("<f4").tobytes() + C.tobytes() + T.astype("<i4").tobytes())
            print(f"  {name}: {len(P)} vertices, {len(T)} triangles, {np.abs(P).max(0).round(1)}")
        for p, q in poses:
            f.write(struct.pack("<7f", *p, *q))
        for c in places:
            f.write(struct.pack("<3f", *c))
        f.write(struct.pack("<2f", RISE, -TWIST))   # (turned the other way in Unity's left-handed axes)

    # ---- the toys: ribbons, one colour for each copy, tafamidis as thick balls and sticks in its two sites
    for atoms, name, file in ((apo, "Transthyretin", "transthyretin_2qgb.glb"), (holo, "Transthyretin tafamidis", "transthyretin_tafamidis_3tct.glb")):
        parts = [cartoon(atoms, c, COLOUR[c]) for c in CHAINS]
        if atoms is holo:
            parts += [drug_model(s, 1.2, .75) for s in sites]
        toy = join(parts)
        write_glb(out / file, *toy, name)
        print(file, len(toy[0]), "vertices", len(toy[1]), "triangles")


if __name__ == "__main__":
    main(*sys.argv[1:3])
