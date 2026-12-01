The Atorvastatin orbitals movie (TunnelOrbitals): the drug atorvastatin and its molecular orbitals.

Atorvastatin.bytes holds the molecule (76 atoms and 79 bonds; PubChem CID 60823's 3D conformer), a valence-only
Gaussian basis set (an s and a p shell on each heavy atom, two s shells on each hydrogen: 234 basis functions, in bohr)
and its 234 alpha molecular orbitals (energy in hartree, occupancy, coefficients; 107 occupied, so the HOMO is
orbital 106 and the LUMO 107, counting from 0 as Mol* does). The headset works an orbital out on Mol*'s grid from
these when it is chosen (OrbitalData.cs).

Source: the data of Mol*'s alpha-orbitals demo (https://molstar.org/demos/alpha-orbitals/), from
https://github.com/molstar/molstar/blob/master/examples/alpha-orbitals/src/example-data.ts (kept in Source~), MIT licence
(Source~/molstar-LICENSE.txt). The demo names neither the program nor the basis set the orbitals came from.

To make it again (or another molecule's, in the same TypeScript form):
    cd Assets/Tunnel/Movie/Orbitals
    python3 -I "Source~/make_orbital_data.py" "Source~/example-data.ts" Atorvastatin.bytes
then Tunnel > Movie > Build Orbitals (materials, the orbital menu, and the orbitals on the Box and Sphere containers).
