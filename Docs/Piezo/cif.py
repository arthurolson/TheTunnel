"""Reads Cα (or all heavy atoms) of an mmCIF file: [(chain, residue number, atom name, element, x, y, z)]."""
import numpy as np


def atoms(path, chains=None, ca_only=False):
    cols, out, reading = [], [], False
    for line in open(path):
        s = line.strip()
        if s.startswith("_atom_site."):
            cols.append(s.split()[0][11:])
            continue
        if cols and not reading and not s.startswith("_"):
            reading = True
        if reading:
            if not s or s.startswith(("#", "loop_", "_")):
                break
            c = dict(zip(cols, s.split()))
            if c["group_PDB"] != "ATOM" or (chains and c["auth_asym_id"] not in chains):
                continue
            if ca_only and c["label_atom_id"] != "CA":
                continue
            if c["type_symbol"] == "H":
                continue
            out.append((c["auth_asym_id"], int(c["auth_seq_id"]), c["label_atom_id"], c["type_symbol"],
                        float(c["Cartn_x"]), float(c["Cartn_y"]), float(c["Cartn_z"])))
    return out


def xyz(a):
    return np.array([t[4:7] for t in a], float)
