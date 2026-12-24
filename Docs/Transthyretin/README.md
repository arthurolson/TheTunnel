# Transthyretin and tafamidis (segment 5)

Jeffery W. Kelly's work at Scripps Research (scripps.edu/kelly; "Kelly", not "Kelley"): why transthyretin (TTR) turns
into amyloid, the drug that stops it, tafamidis, and the project "Developing second generation transthyretin kinetic
stabilizers".

## What is here

- `make_meshes.py`: makes `ttr_meshes.bin` (the shapes in the Tafamidis and transthyretin movie) and the ribbon models
  of the two toys, `python3 make_meshes.py <folder with the structures> .` (numpy and scipy). The structures are at
  https://files.rcsb.org/download/: 2QGB-assembly1.cif, 3TCT-assembly1.cif and 9PX6.cif. The two .glb files go in
  Assets/Molecules/proteins/Transthyretin and .../Transthyretin tafamidis.
- `ttr_meshes.bin`: its output. Tunnel > Movie > Build Transthyretin reads it and makes
  Assets/Tunnel/Movie/Transthyretin/Transthyretin Meshes.asset.
- `ttr_images.py`: draws the five slides, `python3 ttr_images.py <folder>` (rsvg-convert and numpy). The PNGs here are
  copies; the Viewer reads them from Assets/StreamingAssets/Viewer/Images (git-ignored).
- `make_state.py` and `layout.json`: make the "Transthyretin" saved state from the Piezo state, with a fifth segment.
  Copy the result to ~/Library/Application Support/MGL/TheTunnel/Saved States/<id>.json, with <id>.txt holding its name
  and summary. Never adb-push a state to a headset whose app folder has github-token.txt: it would publish it to the
  public TheTunnelAsset repository.
- `add_to_state.py`: adds that fifth segment to another saved state; it made "State 9 + transthyretin" from State 9.

All the drawings are our own; no image or text is copied from a paper or a web page.

## What is real in the movie, and what is simplified

- Real shapes: transthyretin (2QGB), where tafamidis sits in it (3TCT, laid on 2QGB, 0.18 Å apart over 456 Cα atoms), and the amyloid's
  fold (9PX6, from a patient's heart), stacked with its published rise and twist (4.85 Å, -1.26° a layer). The amyloid
  shows only the parts of the chain seen in 9PX6 (residues 11 to 35 and 58 to 123).
- Drawn: the misfolded single copy. Nobody has a structure of it.
- The channel tafamidis goes into is drawn wider than it is (5.2 Å from its middle to its wall; in the real one an atom
  comes within 2.9 Å), so that tafamidis can be seen in it. Loose tafamidis is drawn twice its size, and taken sites glow.
- The crystal shows tafamidis two ways round in each site; one is drawn.
- Colours: in the movie every folded copy is the same yellow-orange, a little darker along the seams where copies meet.
  Pairs are more orange, single copies more still, and the misfolded copy and the amyloid deep orange: it shows how far
  a copy has gone, not anything measured. A folded copy fades into the misfolded one, and that into a new layer of the
  amyloid; how the chain really refolds isn't known. The slides use the movie's colours; the toys keep a colour
  for each copy (blues, teals).
- Rates are for watching, not measured. At the starting settings each transthyretin falls apart after about
  30 seconds on average; the real one lasts far longer. With one site taken it falls apart 25 times less
  often, with both 50 times. The second site takes tafamidis less readily than the first, as in life, but by less.
- A new transthyretin takes the place of each one that falls apart, as the liver makes more. The amyloid grows at both
  ends and never shrinks: tafamidis stops new amyloid, it doesn't clear what is there.

## Sources

Read as PubMed abstracts, PDB entries or the page named, on 23.12.2026.

- The lab's pages, scripps.edu/kelly: the project's title; tafamidis discovered there and developed by FoldRx, which
  Kelly cofounded (later part of Pfizer). The research page says the lab wants stabilizers that, taken by mouth, reach the
  eye and the brain; it names no compound.
- The slow step: Hammarström et al., Science 299:713 (2003), PMID 12560553. T119M protects carriers of V30M:
  Hammarström, Schneider & Kelly, Science 293:2459 (2001), PMID 11577236. V122I speeds the falling apart: Jiang, Buxbaum &
  Kelly, PNAS 98:14943 (2001), PMID 11752443.
- Benzoxazoles, tafamidis's family: Razavi et al., Angew. Chem. Int. Ed. 42:2758 (2003), PMID 12820260.
- Tafamidis, its structure and how tightly it binds (about 2 and 200 nM): Bulawa et al., PNAS 109:9629 (2012),
  PMID 22645360, PDB 3TCT.
- Diflunisal: Berk et al., JAMA 310:2658 (2013), PMID 24368466.
- The nerve trial: Coelho et al., Neurology 79:785 (2012), PMID 22843282; it missed both main goals in the whole group (and
  met them in the patients who could be evaluated). The heart trial: Maurer et al., NEJM 379:1007 (2018), PMID 30145929;
  deaths 78 of 264 with tafamidis, 76 of 177 with a placebo, over 30 months.
- Approvals: Europe, 16 November 2011, for the nerve disease (EMA's Vyndaqel page); USA 2019 and Europe 2020 for the heart.
- Tafamidis in the fluid round the brain: Monteiro et al. 2018, PMID 29993288; Tsai et al., Amyloid 30:279 (2023),
  PMID 36691999 (125 nM slowed transthyretin's falling apart by 42%, 500 nM by 87%, in fluid from healthy donors).
- Compound 1a, the piperazine amide of tafamidis: Sinha et al. (Kelly a co-author), ACS Med. Chem. Lett. 11:1973 (2020),
  PMID 33062181; led from Rockefeller University. Only the abstract could be read: it says 1a gets into and gathers in
  mouse brain, and that in mice it is turned back into tafamidis, not where. No crystal structure was found, so it
  isn't among the toys.
- Other stabilizers: Pfizer's series made to reach the spinal fluid, Wang et al., J. Med. Chem. 69:22942 (2026),
  PMID 42917948; tolcapone, Sant'Anna et al., Nat. Commun. 7:10787 (2016), PMID 26902880; AG10, now acoramidis, Penchala et
  al., PNAS 110:9992 (2013), PMID 23716704 (Kelly is a co-author there too).
- Amyloid from patients' hearts: PDB 9PX6, Kelly and Lander labs (2026), PMID 42089154.
- From general knowledge, not looked up: what transthyretin does and where it is made, that its hormone sites are nearly
  all empty in blood, the diseases' symptoms (slide 1), and that acoramidis is an approved heart medicine (slide 5).
  Worth an expert's eye before the segment is shown.
