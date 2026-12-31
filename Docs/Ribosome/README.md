# Ribosome assembly (segment 6)

James R. (Jamie) Williamson's work at Scripps Research on the order in which the bacterial small ribosomal subunit,
the 30S, builds itself: the 16S rRNA and twenty proteins, S2 to S21, in E. coli.

## What is here

- `ribosome_meshes.py`: makes `ribosome_meshes.bin`, the shapes in the Ribosome assembly movie:
  `python3 ribosome_meshes.py <folder with 7K00.cif> .` (numpy and scipy; it borrows the surface code of
  `../Transthyretin/make_meshes.py`). 7K00.cif is at https://files.rcsb.org/download/7K00.cif.
- `ribosome_meshes.bin`: its output. Tunnel > Movie > Build Ribosome Assembly reads it, makes
  Assets/Tunnel/Movie/Ribosome/Ribosome Meshes.asset and puts the movie on both container prefabs.
- `ribosome_images.py`: draws the four slides, `python3 ribosome_images.py <folder>` (rsvg-convert and numpy; it uses
  `../Transthyretin/ttr_images.py`). Name slides after the folder to draw only those:
  `python3 ribosome_images.py . assembly_map timing roads williamson`. All four take about 3.5 minutes. Slide 4's loose
  head is the movie's apart shape (ribosome_meshes.bin, RIB2). The PNGs here
  are copies; the Viewer reads them from Assets/StreamingAssets/Viewer/Images (git-ignored), listed in its index.json.
- `make_state.py` and `layout.json`: make "State 10 + ribosome" from "State 10 (signs back)" in ../Transthyretin, with a
  sixth segment: the slides, a title sign, and the movie in a box set in the wall with its sign. Copy the result to
  ~/Library/Application Support/MGL/TheTunnel/Saved States/<id>.json, with <id>.txt holding its name and summary.
  Never adb-push a state to a headset whose app folder has github-token.txt: it would publish it to the public
  TheTunnelAsset repository.

All the drawings are our own; no figure or text is copied from a paper or a web page.

## The movie

Choose Ribosome assembly on a box or sphere. As slide 4 begins, only the body is there at first: the 16S rRNA's 5'
domain in the middle, its pieces floating apart and jostling (cut into a few pieces, moved out and turned, with the
chain stretched between them). All twenty proteins swim round it, free, in the rest of the box (each in its own part of
it, tumbling as it goes). Each of the other three domains fades in, still apart, as the first protein that holds it
lands, and then closes up as its proteins bind, as the body does: S20 brings in the 3' minor domain (step 3), S8 the
platform, the central domain (step 4), and S7 the head, the 3' major domain (step 10). A domain comes with the first
protein to land that holds a tenth of its rRNA or rides it mostly, in 7K00. The Ribosome menu
beside the movie panel has three sliders, shared by everyone in the session:

- **Step** (0 to 20): how many proteins have bound. Each step one more protein leaves the swim, lands on the rRNA it
  touches in the finished subunit, and pulls those pieces in to their places, where they jostle less. It is named and
  coloured by its class: red for primary binders (they bind the rRNA by themselves), amber for secondary ones (they
  need a primary one first), blue for tertiary ones (they need a secondary one too). Sliding back sends them off to
  swim again.
- **Speed**: how fast Start's clock runs: at 50% all twenty have landed 75 seconds after Start.
- **Turn**: turns the subunit about its upright, to see round it.

Start goes from step 0 to 20 by itself, each protein landing when its binding rate says (below); Play again does it
once more. The check row is "Proteins' names".

## What is real, and what is simplified

- Real shapes: the 16S rRNA and the twenty proteins of the E. coli 30S, from the 70S at 2.0 Å (PDB 7K00, Watson et al.,
  eLife 2020). The rRNA is drawn as a tube through its phosphates; the proteins as smooth surfaces.
- The order and the timing, from slide 3. Each protein has the binding rate Talkington et al. (2005) measured at
  40 °C, as slide 3 shows it (from about 25 a minute for S4, S8, S16, S17 and S20 down to 0.2 for S12), and lands at the
  time that rate gives (one over the rate), but never before those it needs on the Nomura assembly map as the
  Williamson lab draws it (Sashital et al. 2014, Fig. 1A). Three have no measured rate: S7 lands just before the first
  protein that needs it, and S21 and S2 come after the slowest. Those times run from a few seconds to over five
  minutes, so Start plays them on a log clock, the first landing 3 seconds after Start and the last 75 (at 50% speed),
  at least 0.9 s apart. That gives S4 S17 S20 S8 S16 S15 S6 S18 S5 S7 S9 S10 S11 S19 S13 S3 S14 S12 S21 S2: the body
  quickly, then a slower platform and head, with S12, S14 and S3 among the last, as the rates (Talkington 2005; Bunner
  2010) and the electron microscopy (Mulder 2010) found. It is one route of many: real particles take parallel routes,
  and there is no single slow step. Slide 4 says so.
- Drawn: the domains coming in one by one. The whole 16S rRNA is there from the start in the test tube; the movie
  leaves out what no protein has bound yet, to show the body, then the platform, then the head, as slide 4 does. (In a
  cell the rRNA is still being made, 5' end first, as its proteins start to bind.)
- Drawn: the rRNA apart, the order its pieces close in, and the motion. Nobody has the shape of the free 16S rRNA. Each
  of the four domains (5', central, 3' major, 3' minor; Xu & Culver 2010) is cut into 12, 8, 10 and 3 pieces by place
  (k-means on its backbone, so both strands of a helix stay together); apart, each piece sits 24 Å out from its
  domain's middle and turned 16 to 30°, and each domain 34 Å away from the others (mostly sideways, to fit the box).
  What is real is which proteins hold which rRNA: each piece closes in by the proteins whose atoms touch it in 7K00
  (within 5 Å), each by its share of the contacts, once the protein has landed; a piece no protein touches much
  follows the whole. So the body closes round S4, S17, S20 and S16 first and the head stays open until S7 and the
  head proteins come. Each protein rides the rRNA it touches most. The swimming and the jostling (about 5 Å apart, under 1 Å in
  place; free proteins drift up to 55 Å round their own spots, which keep them clear of the rRNA) are a smooth
  made-up field, not a simulation or real diffusion; they are each headset's own (only the step is shared), and they
  stop when the movie is paused or the container is at absolute zero. The free proteins don't bump each other.
- Each protein is coloured by its class, not by anything measured in it. The order of landing follows the measured
  rates; the seconds between them are squeezed onto the log clock for watching.
- S1 binds loosely and isn't on the map; it isn't in the movie either. S6 and S18 bind as a pair, so they come one
  step apart.

## Sources

- Mizushima S, Nomura M. Nature 226:1214 (1970); Held WA et al. J Biol Chem 249:3103 (1974): the assembly map (not read:
  no free text; the map is taken as the Williamson lab redraws it).
- Talkington MWT, Siuzdak G, Williamson JR. An assembly landscape for the 30S ribosomal subunit. Nature 438:628 (2005),
  PMC1444899: pulse-chase quantitative mass spectrometry; the rates on slide 3 are read off its figures.
- Sykes MT, Williamson JR. Annu Rev Biophys 38:197 (2009), PMC5654522.
- Bunner AE, Beck AH, Williamson JR. PNAS 107:5417 (2010), PMC2851750.
- Xu Z, Culver GM. RNA 16:1990 (2010), PMC2941107: the four domains.
- Mulder AM et al. Visualizing ribosome biogenesis: parallel assembly pathways for the 30S subunit. Science 330:673
  (2010), PMC2990404: over a million electron-microscope particle images, 14 intermediates in 4 groups.
- Sashital DG et al. eLife 3:e04491 (2014), PMC4371863: the map (Fig. 1A), and assembly in cells without RimP or RimM.
- Davis JH et al. Modular assembly of the bacterial large ribosomal subunit. Cell 167:1610 (2016), PMC5145266.
- Watson ZL et al. Structure of the bacterial ribosome at 2 Å resolution. eLife 9:e60482 (2020): PDB 7K00.
- Williamson's career (slide 1): williamson.scripps.edu, scripps.edu/faculty/williamson and Scripps news releases.
  The two disagree on when he became executive vice president (2015 or 2017), so the slide says only "later".
- General knowledge, not from these papers: that the ribosome makes every protein, that many antibiotics act on it, and
  that a bacterium makes thousands of new ribosomes each time it divides, and that in cells the proteins start binding while the rRNA
  is still being made, 5' end first.

The fuller notes behind this (tables, quotes, what could not be checked) are in the session notes,
ribosome-research.md.
