"""Makes the Piezo channel movie's Piezo1 surface: mouse PIEZO1 in a lipid bilayer, curved (PDB 7WLT) and flattened
(PDB 7WLU), both from Yang, Lin, Chen, Li, Li and Xiao, Nature 604:377 (2022). One smooth surface of the curved
structure (residues seen in both), with the change to the flattened structure as a blend shape: every point of the
surface moves as the atoms around it move between the two structures. Also measures the membrane's middle at each
distance from the pore in both structures, and where the cap and the pore are, for the movie.

    python3 make_mesh.py 7WLT.cif 7WLU.cif piezo1_mesh.bin

Frame (ångströms): origin at the pore (the inner helices and the C-terminal domain), +z out of the cell (towards the
cap), +x towards chain A's anchor. Writes a little-endian binary that PiezoBuilder (Tunnel > Movie > Build Piezo
Channel) turns into a Unity mesh:
  'PZ02', int vertices, int triangles,
  float32 position[v][3] (curved), float32 delta[v][3] (to flattened), float32 normal[v][3], float32 normalDelta[v][3],
  uint8 colour[v][4], int32 triangle[t][3],
  int bins, float32 radius[bins], float32 middleCurved[bins], float32 middleFlat[bins],
  float32 capBottomCurved, capBottomFlat, poreTop, poreBottom, capRadius
"""
import collections, struct, sys
import numpy as np
from scipy import ndimage
from scipy.spatial import cKDTree
sys.path.insert(0, __file__.rsplit("/", 1)[0] if "/" in __file__ else ".")
import cif

GRID = 3.7        # Å per grid step: sets how smooth (and how many triangles) the surface is
SIGMA = 3.0       # Å: how far each atom's blob spreads
LEVEL = 0.42      # where the surface is, as a share of one atom's peak density


def frame(atoms):
    """The pore frame of a structure: origin, and rows ex, ey, ez."""
    ca = [a for a in atoms if a[2] == "CA"]
    X = cif.xyz(ca)
    res = np.array([a[1] for a in ca])
    c = X.mean(0)
    ez = np.linalg.svd(X - c)[2][2]
    cap = (res >= 2210) & (res < 2460)
    if np.dot(X[cap].mean(0) - c, ez) < 0:
        ez = -ez
    o = X[res >= 2490].mean(0)
    a = np.array([t[0] == "A" and 1800 <= t[1] < 2200 for t in ca])
    v = X[a].mean(0) - o
    v -= ez * np.dot(v, ez)
    ex = v / np.linalg.norm(v)
    return o, np.stack([ex, np.cross(ez, ex), ez])


def local(atoms):
    o, L = frame(atoms)
    return (cif.xyz(atoms) - o) @ L.T


def chain_azimuth(atoms, Y, chain):
    m = np.array([t[0] == chain and t[2] == "CA" and 1800 <= t[1] < 2200 for t in atoms])
    w = Y[m].mean(0)
    return np.degrees(np.arctan2(w[1], w[0]))


def surface_nets(field, level):
    """Naive surface nets: one vertex per grid cell the surface passes through, one quad per grid edge it crosses."""
    f = field - level
    nx, ny, nz = f.shape
    inside = f > 0
    # Cells: corners (i..i+1, j..j+1, k..k+1).
    corners = [(dx, dy, dz) for dz in (0, 1) for dy in (0, 1) for dx in (0, 1)]
    cs = np.stack([inside[dx:nx - 1 + dx, dy:ny - 1 + dy, dz:nz - 1 + dz] for dx, dy, dz in corners])
    crossed = cs.any(0) & ~cs.all(0)
    idx = -np.ones(crossed.shape, np.int64)
    cells = np.argwhere(crossed)
    idx[tuple(cells.T)] = np.arange(len(cells))
    # Vertex: the mean of the points where the cell's edges cross the level.
    edges = [(a, b) for a in range(8) for b in range(a + 1, 8) if bin(a ^ b).count("1") == 1]
    pos = np.zeros((len(cells), 3))
    cnt = np.zeros(len(cells))
    ci, cj, ck = cells.T
    for a, b in edges:
        pa, pb = np.array(corners[a]), np.array(corners[b])
        va = f[ci + pa[0], cj + pa[1], ck + pa[2]]
        vb = f[ci + pb[0], cj + pb[1], ck + pb[2]]
        m = (va > 0) != (vb > 0)
        t = va[m] / (va[m] - vb[m])
        pos[m] += pa + (pb - pa) * t[:, None]
        cnt[m] += 1
    pos = cells + pos / cnt[:, None]
    # Quads: around every grid edge whose ends differ, the four cells sharing it.
    quads = []
    for axis in range(3):
        u, v = (axis + 1) % 3, (axis + 2) % 3
        sl0 = [slice(0, n) for n in f.shape]
        sl1 = list(sl0)
        sl0[axis] = slice(0, f.shape[axis] - 1)
        sl1[axis] = slice(1, f.shape[axis])
        a, b = inside[tuple(sl0)], inside[tuple(sl1)]
        diff = a != b
        # the edge must have cells on all four sides
        lim = [slice(1, n - 1) for n in diff.shape]
        lim[axis] = slice(0, diff.shape[axis])
        e = np.argwhere(diff[tuple(lim)])
        e[:, u] += 1
        e[:, v] += 1
        flip = a[tuple(e.T)]
        def cell(du, dv):
            c = e.copy()
            c[:, u] -= du
            c[:, v] -= dv
            return idx[tuple(c.T)]
        q = np.stack([cell(1, 1), cell(0, 1), cell(0, 0), cell(1, 0)], 1)
        q[flip] = q[flip][:, ::-1]
        quads.append(q)
    quads = np.vstack(quads)
    quads = quads[(quads >= 0).all(1)]
    tris = np.vstack([quads[:, [0, 1, 2]], quads[:, [0, 2, 3]]])
    return pos, tris


def normals(pos, tris):
    n = np.zeros_like(pos)
    fn = np.cross(pos[tris[:, 1]] - pos[tris[:, 0]], pos[tris[:, 2]] - pos[tris[:, 0]])
    for k in range(3):
        np.add.at(n, tris[:, k], fn)
    return n / np.maximum(np.linalg.norm(n, axis=1, keepdims=True), 1e-9)


def surface(X):
    """A smooth surface round these atoms (ångströms): points and triangles, small floating bits dropped."""
    lo = X.min(0) - 4 * SIGMA
    shape = np.ceil((X.max(0) + 4 * SIGMA - lo) / GRID).astype(int) + 1
    grid = np.zeros(shape)
    g = (X - lo) / GRID
    gi = np.floor(g).astype(int)
    fr = g - gi
    for dx in (0, 1):
        for dy in (0, 1):
            for dz in (0, 1):
                w = (fr[:, 0] if dx else 1 - fr[:, 0]) * (fr[:, 1] if dy else 1 - fr[:, 1]) * (fr[:, 2] if dz else 1 - fr[:, 2])
                np.add.at(grid, (gi[:, 0] + dx, gi[:, 1] + dy, gi[:, 2] + dz), w)
    s = SIGMA / GRID
    field = ndimage.gaussian_filter(grid, s, mode="constant")
    peak = 1.0 / ((2 * np.pi) ** 1.5 * s ** 3)
    pos, tris = surface_nets(field, LEVEL * peak)
    parent = list(range(len(pos)))
    def find(i):
        while parent[i] != i:
            parent[i] = parent[parent[i]]
            i = parent[i]
        return i
    for a, b, c in tris:
        ra = find(a)
        parent[find(b)] = ra
        parent[find(c)] = ra
    roots = np.array([find(i) for i in range(len(pos))])
    sizes = collections.Counter(roots[tris[:, 0]])
    tris = tris[np.array([sizes[r] >= 200 for r in roots[tris[:, 0]]])]
    used = np.unique(tris)
    remap = -np.ones(len(pos), int)
    remap[used] = np.arange(len(used))
    return lo + pos[used] * GRID, remap[tris]


def main(curved_path, flat_path, out):
    A = cif.atoms(curved_path, chains="ACE")
    B = cif.atoms(flat_path, chains="ACE")
    YA, YB = local(A), local(B)
    # The two depositions name their chains in opposite directions round the pore: match them by where they are.
    rename = {"A": "A"}
    for c in "CE":
        az = chain_azimuth(A, YA, c)
        rename[c] = min("CE", key=lambda d: abs((chain_azimuth(B, YB, d) - az + 180) % 360 - 180))
    print("chains, curved to flattened:", rename)
    flat_ca = {(t[0], t[1]): YB[i] for i, t in enumerate(B) if t[2] == "CA"}
    curved_ca = {(t[0], t[1]): YA[i] for i, t in enumerate(A) if t[2] == "CA"}
    shared = {k for k in curved_ca if (rename[k[0]], k[1]) in flat_ca}
    keep = np.array([(t[0], t[1]) in shared for t in A])
    atoms = [t for t, k in zip(A, keep) if k]
    X = YA[keep]
    move = np.array([flat_ca[(rename[t[0]], t[1])] - curved_ca[(t[0], t[1])] for t in atoms])
    print(f"{len(atoms)} atoms in {len(shared)} residues seen in both; mean move {np.linalg.norm(move, axis=1).mean():.1f} Å")

    # The surface, one piece for each part of each copy that moves on its own (its blade with its beam and anchor, its
    # share of the cap, its pore helices), so no skin stretches between parts that come apart as it flattens, and
    # each piece is one copy's, closed, so a cut through it shows that copy's colour.
    resn = np.array([t[1] for t in atoms])
    chain = np.array([t[0] for t in atoms])
    groups = [(chain == c) & part for c in "ACE" for part in ((resn < 2210), (resn >= 2210) & (resn < 2460), resn >= 2460)]
    P, tris, nearest, delta = [], [], [], []
    for g_ in groups:
        p, t = surface(X[g_])
        tree = cKDTree(X[g_])
        d, near = tree.query(p, k=8)
        w = 1.0 / np.maximum(d, 0.5) ** 2
        w /= w.sum(1, keepdims=True)
        delta.append((move[g_][near] * w[:, :, None]).sum(1))
        nearest.append(np.flatnonzero(g_)[near[:, 0]])
        tris.append(t + sum(len(q) for q in P))
        P.append(p)
    P, tris, nearest, delta = np.vstack(P), np.vstack(tris), np.concatenate(nearest), np.vstack(delta)
    N = normals(P, tris)
    NF = normals(P + delta, tris)

    # One colour for each copy, all the way through: its blade, beam, anchor, its third of the cap and its share of the
    # pore are all the same colour (and a cut through it shows that colour, flat).
    CHAIN = {"A": (117, 112, 179), "C": (217, 95, 2), "E": (27, 158, 119)}  # purple, orange, green
    col = np.zeros((len(P), 4), np.uint8)
    for i, j in enumerate(nearest):
        col[i] = (*CHAIN[atoms[j][0]], 255)

    # The membrane's middle at each distance from the pore: the blades' atoms (they lie in the membrane).
    ca = np.array([t[2] == "CA" for t in atoms])
    blade = ca & (resn < 2200) & ~((resn >= 1300) & (resn < 1370))
    r_c = np.hypot(X[blade, 0], X[blade, 1])
    r_f = np.hypot(*(X[blade] + move[blade])[:, :2].T)
    radii = np.arange(40.0, 111.0, 10.0)
    mid_c, mid_f = [], []
    for r in radii:
        mc = np.abs(r_c - r) < 8
        mf = np.abs(r_f - r) < 8
        mid_c.append(np.median(X[blade][mc, 2]) if mc.sum() > 10 else np.nan)
        mid_f.append(np.median((X[blade] + move[blade])[mf, 2]) if mf.sum() > 10 else np.nan)
    mid_c, mid_f = np.array(mid_c), np.array(mid_f)
    # Fill the ends where there are no blades by a quadratic through the rest.
    for m in (mid_c, mid_f):
        ok = ~np.isnan(m)
        p = np.polyfit(radii[ok] ** 2, m[ok], 1)
        m[~ok] = np.polyval(p, radii[~ok] ** 2)
    cap = ca & (resn >= 2210) & (resn < 2460)
    cap_bottom_c = np.percentile(X[cap, 2], 5)
    cap_bottom_f = np.percentile((X + move)[cap, 2], 5)
    cap_radius = np.percentile(np.hypot(X[cap, 0], X[cap, 1]), 95)
    pore = ca & (resn >= 2460)
    pore_top, pore_bottom = np.percentile(X[pore, 2], 95), np.percentile(X[pore, 2], 2)
    print(f"{len(P)} vertices, {len(tris)} triangles; extent {np.round(P.min(0))} to {np.round(P.max(0))}")
    print("membrane middle, curved:", np.round(mid_c, 1))
    print("membrane middle, flat:  ", np.round(mid_f, 1))
    print(f"cap bottom {cap_bottom_c:.1f} -> {cap_bottom_f:.1f}, cap radius {cap_radius:.1f}, pore {pore_bottom:.1f}..{pore_top:.1f}")

    with open(out, "wb") as f:
        f.write(b"PZ02")
        f.write(struct.pack("<ii", len(P), len(tris)))
        for a in (P, delta, N, NF - N):
            f.write(a.astype("<f4").tobytes())
        f.write(col.tobytes())
        f.write(tris.astype("<i4").tobytes())
        f.write(struct.pack("<i", len(radii)))
        for a in (radii, mid_c, mid_f):
            f.write(a.astype("<f4").tobytes())
        f.write(struct.pack("<5f", cap_bottom_c, cap_bottom_f, pore_top, pore_bottom, cap_radius))
    print("wrote", out)


if __name__ == "__main__":
    main(*sys.argv[1:4])
