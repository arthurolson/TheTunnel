"""
Makes the Polio pentamer molecule from polio1.fbx (the holed pentamer, virus-twin-2mm1mm): run in Blender 3.0
(Blender 5.1's FBX importer stops on this file), from this folder:

    "/Applications/Blender 2.app/Contents/MacOS/Blender" -b --python make_pentamer.py -- polio1.fbx ..

Writes ../Polio pentamer.obj (in ångström, the capsid's centre at the origin, the pentamer's 5-fold axis along +Y
pointing out of the capsid) and ../Polio pentamer charges.json: the 10 holes in its 5 rim walls (each wall has one
hole near its middle, "+", and one near its corner, "-"), the walls' outward normals, the capsid's centre and the
5-fold axis, all in the OBJ's coordinates (Unity's OBJ import turns them into its own by negating x).

Scale: 12 pentamers make a capsid whose surface reaches 167 Å from its centre, as 2PLV's does.
"""
import bpy, sys, json, os
import numpy as np

fbx, out = sys.argv[-2], sys.argv[-1]
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.fbx(filepath=fbx)
obj = next(o for o in bpy.context.scene.objects if o.type == 'MESH' and o.name.startswith("virus-twin"))
mesh = obj.data
mw = np.array(obj.matrix_world)
V = np.array([list(v.co) for v in mesh.vertices])
V = V @ mw[:3, :3].T + mw[:3, 3]
F = [list(p.vertices) for p in mesh.polygons]

# Drop loose vertices (three stray points in the file).
used = sorted({i for f in F for i in f})
remap = {old: new for new, old in enumerate(used)}
V = V[used]
F = [[remap[i] for i in f] for f in F]

tris = np.array([[f[0], f[i], f[i + 1]] for f in F for i in range(1, len(f) - 1)])
a, b, c = V[tris[:, 0]], V[tris[:, 1]], V[tris[:, 2]]
n = np.cross(b - a, c - a)
area = np.linalg.norm(n, axis=1) / 2
nn = n / np.maximum(np.linalg.norm(n, axis=1, keepdims=True), 1e-12)
cen = (a + b + c) / 3

# The 5 rim walls: large flat clusters of triangles at 58 degrees to the 5-fold axis.
walls = []
used_t = np.zeros(len(tris), bool)
for i in np.argsort(-area):
    if used_t[i] or abs(abs(nn[i][2]) - 0.526) > 0.03:
        continue
    same = (nn @ nn[i] > 0.999) & (np.abs((cen - cen[i]) @ nn[i]) < 2.0)
    used_t |= same
    if area[same].sum() > 0.02 * area.sum():
        normal = np.average(nn[same], axis=0, weights=area[same])
        normal /= np.linalg.norm(normal)
        walls.append((normal, float(np.average(cen[same] @ normal, weights=area[same]))))
assert len(walls) == 5, f"found {len(walls)} walls"
N = np.array([w[0] for w in walls]); Dw = np.array([w[1] for w in walls])
inward = N.mean(0); inward /= np.linalg.norm(inward)      # the walls' normals lean toward the capsid's centre
axis = -inward                                            # the 5-fold axis, pointing out of the capsid
C = np.linalg.lstsq(N, Dw, rcond=None)[0]                 # the walls are planes through the capsid's centre

# The holes: each one's bottom is a flat ring of vertices, 3.6 units from its middle, 12.4 units behind its wall.
holes = []
for k, (normal, d) in enumerate(walls):
    s = V @ normal - d
    on = cen[np.abs(cen @ normal - d) < 0.5]
    middle = on.mean(0)
    lateral = (V - middle) - np.outer((V - middle) @ normal, normal)
    P = V[(s < -0.5) & (s > -18) & (np.linalg.norm(lateral, axis=1) < 113)]
    groups = []
    for p in P:
        for g in groups:
            if np.linalg.norm(g[0] - p) < 6.8:
                g.append(p); break
        else:
            groups.append([p])
    def ring(g):
        m = g.mean(0)
        r = np.linalg.norm((g - m) - np.outer((g - m) @ normal, normal), axis=1)
        return len(g) >= 6 and np.ptp(g @ normal) < 0.1 and 3.3 < np.median(r) < 3.9
    groups = [np.array(g) for g in groups if ring(np.array(g))]
    for g in groups:
        bottom = g.mean(0)
        mouth = bottom - (bottom @ normal - d) * normal
        radius = float(np.median(np.linalg.norm((g - bottom) - np.outer((g - bottom) @ normal, normal), axis=1)))
        depth = float(-(bottom @ normal - d))
        # How far across the wall from its middle (the middle is where the 5-fold axis's plane cuts it).
        across = np.cross(normal, axis - (axis @ normal) * normal); across /= np.linalg.norm(across)
        holes.append(dict(wall=k, mouth=mouth, radius=radius, depth=depth, offset=float((mouth - C) @ across)))
assert len(holes) == 10, f"found {len(holes)} holes"
for k in range(5):
    pair = [h for h in holes if h["wall"] == k]
    assert len(pair) == 2, f"wall {k} has {len(pair)} holes"
    middle = min(pair, key=lambda h: abs(h["offset"]))
    for h in pair:
        h["charge"] = 1 if h is middle else -1

# Into the OBJ's frame: the capsid's centre at the origin, the axis along +Y, in ångström.
# Rotation taking 'axis' to +Y (Rodrigues), then the scale that makes the capsid 2PLV's size.
y = np.array([0.0, 1.0, 0.0])
v = np.cross(axis, y); s_ = np.linalg.norm(v); c_ = axis @ y
if s_ < 1e-9:
    R = np.eye(3) if c_ > 0 else np.diag([1.0, -1.0, -1.0])
else:
    K = np.array([[0, -v[2], v[1]], [v[2], 0, -v[0]], [-v[1], v[0], 0]])
    R = np.eye(3) + K + K @ K * ((1 - c_) / s_ ** 2)
reach = np.linalg.norm(V - C, axis=1).max()
scale = 167.0 / reach
def P(p): return (R @ (np.asarray(p) - C)) * scale
def Dn(d): return R @ np.asarray(d)
W = np.array([P(p) for p in V])

name = "Polio pentamer"
with open(os.path.join(out, name + ".obj"), "w") as f:
    f.write(f"# {name}: poliovirus capsid pentamer with 10 magnet holes (polio1.fbx, virus-twin-2mm1mm), in angstrom;\n")
    f.write("# capsid centre at the origin, 5-fold axis +Y (out of the capsid); made by Source~/make_pentamer.py\n")
    for p in W:
        f.write("v %.4f %.4f %.4f\n" % tuple(p))
    for face in F:
        f.write("f " + " ".join(str(i + 1) for i in face) + "\n")

data = dict(
    source="polio1.fbx (virus-twin-2mm1mm)",
    angstromsPerModelUnit=scale,
    capsidCentre=[0.0, 0.0, 0.0],
    axis=[0.0, 1.0, 0.0],
    walls=[dict(normal=list(Dn(nrm))) for nrm, _ in walls],
    charges=[dict(position=list(P(h["mouth"])), normal=list(Dn(walls[h["wall"]][0])), wall=h["wall"], charge=h["charge"],
                  holeRadius=h["radius"] * scale, holeDepth=h["depth"] * scale, offset=h["offset"] * scale) for h in holes],
)
with open(os.path.join(out, name + " charges.json"), "w") as f:
    json.dump(data, f, indent=1)
print("PENTAMER", len(W), "vertices", len(F), "faces; scale %.5f A/unit; reach %.1f A" % (scale, 167.0))
for h in holes:
    print("HOLE wall %d charge %+d offset %.1f A radius %.2f A depth %.1f A" % (h["wall"], h["charge"], h["offset"] * scale, h["radius"] * scale, h["depth"] * scale))
