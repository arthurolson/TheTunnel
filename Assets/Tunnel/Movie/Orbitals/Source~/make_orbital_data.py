#!/usr/bin/env python3
"""
Makes Atorvastatin.bytes, the molecule and molecular orbitals the Tunnel's "Atorvastatin orbitals" movie shows, from
Mol*'s alpha-orbitals demo data (example-data.ts here, from
https://github.com/molstar/molstar/blob/master/examples/alpha-orbitals/src/example-data.ts, MIT licence, see
molstar-LICENSE.txt).

    python3 -I make_orbital_data.py example-data.ts ../Atorvastatin.bytes

The demo's data: atorvastatin (PubChem CID 60823, 76 atoms, its PubChem 3D conformer as an SDF), a valence-only
Gaussian basis (one s and one p shell on each heavy atom, two s shells on each hydrogen: 234 basis functions, in bohr)
and its 234 alpha molecular orbitals (energy in hartree, occupancy, coefficients). 107 are occupied (2 electrons
each): the HOMO is index 106, the LUMO 107 (0-based).

The file written (little-endian; read by OrbitalData.cs):
    "ORB1"
    int32 atom count;   per atom: byte element number, float32 x, y, z (bohr; the basis centres, in the SDF's order)
    int32 bond count;   per bond: int16 atom a, int16 atom b, byte order (1, 2, 3; 4 aromatic)
    int32 shell count;  per shell: int16 atom, byte L (0 or 1), byte primitive count n,
                        float32 exponents[n], float32 contraction coefficients[n]
    int32 basis function count (1 per s shell, 3 per p shell, in shell order)
    int32 orbital count; per orbital: float32 energy (hartree), float32 occupancy,
                        float32 coefficients[basis count]: per s shell one, per p shell three in x, y, z order
                        (Mol*'s 'cca-reverse' order put back to x, y, z)
"""
import json
import re
import struct
import sys

BOHR = 0.529177210859
ELEMENTS = {"H": 1, "C": 6, "N": 7, "O": 8, "F": 9, "S": 16, "P": 15, "Cl": 17}


def read(path):
    text = open(path).read()
    start = text.index("`") + 1
    sdf = text[start:text.index("`", start)]
    data = text[text.index("export const DemoOrbitals"):]
    data = data[data.index("{"):]
    data = (data.replace("'cca-reverse' as SphericalBasisOrder", '"cca-reverse"')
            .replace("<Basis>", "").replace("<AlphaOrbital[]>", ""))
    data = re.sub(r"(\b[a-zA-Z]+\b)\s*:", r'"\1":', data)
    data = re.sub(r",(\s*[\]\}])", r"\1", data).rstrip().rstrip(";")
    return sdf, json.loads(data)


def parse_sdf(sdf):
    lines = sdf.splitlines()
    counts = lines[3]
    atoms, bonds = int(counts[0:3]), int(counts[3:6])
    elements, positions = [], []
    for line in lines[4:4 + atoms]:
        positions.append((float(line[0:10]), float(line[10:20]), float(line[20:30])))
        elements.append(line[31:34].strip())
    bond_list = []
    for line in lines[4 + atoms:4 + atoms + bonds]:
        bond_list.append((int(line[0:3]) - 1, int(line[3:6]) - 1, int(line[6:9])))
    return elements, positions, bond_list


def cca_reverse(L, alpha):
    """Mol*'s normalizeBasicOrder for 'cca-reverse': the order its spherical functions expect."""
    if L == 0:
        return alpha
    ret = [alpha[L]]
    for l in range(L):
        ret += [alpha[L - l - 1], alpha[L + l + 1]]
    return ret


def main():
    sdf, data = read(sys.argv[1])
    assert data["order"] == "cca-reverse"
    elements, positions, bonds = parse_sdf(sdf)
    atoms = data["basis"]["atoms"]
    assert len(atoms) == len(elements)
    worst = max(abs(c * BOHR - p) for a, q in zip(atoms, positions) for c, p in zip(a["center"], q))
    assert worst < 1e-3, f"the SDF and basis atoms don't line up ({worst} Å)"

    shells = []  # (atom, L, exponents, coefficients)
    for index, atom in enumerate(atoms):
        for shell in atom["shells"]:
            for k, L in enumerate(shell["angularMomentum"]):
                assert L <= 1, "only s and p shells are supported"
                shells.append((index, L, shell["exponents"], shell["coefficients"][k]))
    basis = sum(2 * L + 1 for _, L, _, _ in shells)
    orbitals = data["orbitals"]

    out = bytearray(b"ORB1")
    out += struct.pack("<i", len(atoms))
    for element, atom in zip(elements, atoms):
        out += struct.pack("<B3f", ELEMENTS[element], *atom["center"])
    out += struct.pack("<i", len(bonds))
    for a, b, order in bonds:
        out += struct.pack("<hhB", a, b, order)
    out += struct.pack("<i", len(shells))
    for atom, L, exponents, coefficients in shells:
        n = len(exponents)
        out += struct.pack(f"<hBB{n}f{n}f", atom, L, n, *exponents, *coefficients)
    out += struct.pack("<ii", basis, len(orbitals))
    for orbital in orbitals:
        alpha = orbital["alpha"]
        assert len(alpha) == basis
        coefficients, at = [], 0
        for _, L, _, _ in shells:
            a = cca_reverse(L, alpha[at:at + 2 * L + 1])
            at += 2 * L + 1
            # Mol*'s L1: a[0]*z + a[1]*x + a[2]*y; stored as x, y, z.
            coefficients += a if L == 0 else [a[1], a[2], a[0]]
        out += struct.pack(f"<ff{basis}f", orbital["energy"], orbital["occupancy"], *coefficients)
    open(sys.argv[2], "wb").write(out)
    homo = max(i for i, o in enumerate(orbitals) if o["occupancy"] > 0)
    print(f"{len(atoms)} atoms, {len(bonds)} bonds, {len(shells)} shells, {basis} basis functions, "
          f"{len(orbitals)} orbitals (HOMO {homo}), {len(out)} bytes")


if __name__ == "__main__":
    main()
