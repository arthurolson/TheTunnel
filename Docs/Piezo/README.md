# Piezo channels (segment 4)

Ardem Patapoutian's touch sensors: Nobel Prize in Physiology or Medicine 2021, shared with David Julius,
"for their discoveries of receptors for temperature and touch".

## What is here

- `cif.py`: a small mmCIF reader (atoms without hydrogens).
- `make_mesh.py`: makes `piezo1_mesh.bin`, the Piezo1 surface the movie shows, from the curved and flattened
  cryo-EM structures: `python3 make_mesh.py 7WLT.cif 7WLU.cif piezo1_mesh.bin` (numpy and scipy). Download the two
  structures from https://files.rcsb.org/download/7WLT.cif and .../7WLU.cif. It puts each structure in its own frame
  (origin at the pore, +z to the cap, +x to chain A's blade), matches the chains by where they point (7WLU's C and E
  are 7WLT's E and C), and builds a Gaussian-density surface (surface nets) for each moving part of each copy (its
  blade, its share of the cap, its pore helices: nine closed pieces), each copy one colour (purple, orange, green). The flattened shape is a blend shape: each surface point moves as its 8 nearest atoms do. It also
  writes the membrane's measured middle height, curved and flat, which TunnelPiezo models.
- `piezo1_mesh.bin`: its output (21153 vertices, 42332 triangles; its normals point inward, which the builder turns round). Tunnel > Movie > Build Piezo Channel reads it and
  makes Assets/Tunnel/Movie/Piezo/Piezo1 Mesh.asset.
- `piezo_images.py`: draws the four slides (`python3 piezo_images.py <folder>`; needs rsvg-convert and numpy, and
  `piezo1_mesh.bin` for the top view on slide 3). The PNGs here are copies; the Viewer reads them from
  Assets/StreamingAssets/Viewer/Images (git-ignored), listed in its index.json.
- `make_state.py` and `layout.json`: make the "Piezo" saved state from the Click chemistry state
  (`python3 make_state.py "../ClickChemistry/Click chemistry state 20261218-210009-gwg.json"`). Copy the result to
  ~/Library/Application Support/MGL/TheTunnel/Saved States/<id>.json, with <id>.txt holding its name and summary.
  Never adb-push a state to a headset whose app folder has github-token.txt: it would publish it to the public
  TheTunnelAsset repository.

## Sources

- The Nobel Prize in Physiology or Medicine 2021, press release, 4 October 2021 (nobelprize.org): the cell line
  poked with a micropipette, 72 candidate genes silenced one by one, Piezo1 named from the Greek for pressure,
  Piezo2 found by its likeness; roles in touch, body position, blood pressure, breathing and bladder control.
- Coste et al., Science 2010: Piezo1 and Piezo2 found in Neuro2A cells with a glass probe and siRNA;
  the current carries sodium, potassium, calcium and magnesium, slightly preferring calcium; Piezo2 shuts within
  milliseconds.
- Coste et al., Nature 2012: Piezo1 alone makes the channel; about 1.2 MDa, three copies.
- Ranade et al., Nature 2014 (touch); Woo et al., Nat Neurosci 2015 (body position, proprioception); Nonomura et al.,
  Nature 2017 (airway stretch, breathing); Zeng et al., Science 2018 (blood pressure: Piezo1 and Piezo2 together);
  Cahalan et al., eLife 2015 (red blood cell volume).
- Chesler et al., NEJM 2016: two patients without working PIEZO2; little sense of touch by texture and vibration,
  very little sense of body position, unsteady without sight, scoliosis; yet they walk, talk and write.
- Wang et al., Nature 2019 (PDB 6KG7): Piezo2, 38 helices across the membrane in each of three blades (114), a dome
  about 28 nm across and 10 nm deep.
- Yang et al., Nature 2022 (PMID 35388220; PDB 7WLT curved, 7WLU flattened): mouse Piezo1 in membrane vesicles,
  curved and flattened; the movie's shapes.
