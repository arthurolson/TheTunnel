"""AChE (PDB 1Q83, chain A) with the triazole inhibitor it made itself (TZ5): spacefill, protein pale, inhibitor bright.
Uses icosphere and write_glb from TheTunnelAsset's tools/molecule_to_glb.py (passed as the first argument's folder)."""
import sys, importlib.util
from pathlib import Path
import numpy as np
spec = importlib.util.spec_from_file_location("m2g", sys.argv[1]); m2g = importlib.util.module_from_spec(spec); spec.loader.exec_module(m2g)
cif, out = Path(sys.argv[2]), Path(sys.argv[3])
cols, atoms, reading = [], [], False
for line in cif.read_text().splitlines():
    s = line.strip()
    if s.startswith("_atom_site."):
        cols.append(s.split()[0][11:]); continue
    if cols and not reading and not s.startswith("_"):
        reading = True
    if reading:
        if not s or s.startswith(("#", "loop_", "_")):
            break
        c = dict(zip(cols, s.split()))
        if c["auth_asym_id"] != "A" or c["label_comp_id"] in ("HOH", "NAG", "FUL", "P6G"):
            continue
        atoms.append((float(c["Cartn_x"]), float(c["Cartn_y"]), float(c["Cartn_z"]), c["type_symbol"].upper(), c["label_comp_id"]))
lig = [a for a in atoms if a[4] == "TZ5"]
print("atoms", len(atoms), "inhibitor atoms", len(lig))
centres = np.array([a[:3] for a in atoms], np.float32); centres -= centres.mean(0)
unit, faces = m2g.icosphere(1)

shade = np.ones(len(unit))  # flat: one colour per element, so the toy is a few meshes (the shader lights it)
PROTEIN = {"C": (0.72, 0.76, 0.86), "N": (0.62, 0.68, 0.88), "O": (0.84, 0.68, 0.70), "S": (0.88, 0.84, 0.55)}
INHIB = {"C": (1.0, 0.80, 0.15), "N": (0.20, 0.40, 1.0), "O": (1.0, 0.15, 0.1)}
P, C, I = [], [], []
for i, (x, y, z, el, res) in enumerate(atoms):
    base = np.array((INHIB if res == "TZ5" else PROTEIN).get(el, (0.8, 0.8, 0.8)))
    P.append(unit * m2g.RADII.get(el, 1.7) + centres[i])
    rgb = np.clip(base[None, :] * shade[:, None], 0, 1)
    C.append(np.hstack([rgb * 255, np.full((len(unit), 1), 255)]).round())
    I.append(faces + i * len(unit))
pos = np.vstack(P)
m2g.write_glb(out, pos, np.vstack(C), np.vstack(I), "AChE with click inhibitor")
print(out, len(pos), "vertices", sum(len(f) for f in I), "triangles", (pos.max(0) - pos.min(0)).round())
