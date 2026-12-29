# The SARS-CoV-2 spike: Andrew Ward and the prolines that hold it still

The seventh tunnel segment (index 6 in a saved state): a title sign, five slides in one Viewer, and the built-in movie
**Spike: locked or sprung** in a box set into the left wall. It is about why the COVID-19 vaccines carry a spike held in
its first (prefusion) shape, and Andrew Ward's part in that, as a structural biologist at Scripps Research.

## What Ward's lab did, and what it didn't

Checked against the papers' author lists and PDB entries, not press releases alone:

| Year | What | Ward's part | Source |
|---|---|---|---|
| 2016 | First structure of a human coronavirus spike (HKU1, 4.0 Å, PDB 5I08) | cryo-EM in his lab; Kirchdoerfer first author | Kirchdoerfer et al., Nature 531:118 (2016), PMID 26935699 |
| 2017 | 2P designed for MERS-CoV; cryo-EM of MERS S-2P with antibody G4 (PDB 5W9H, 5W9I) | co-designed the study, cryo-EM; Pallesen first author, with the McLellan (then Dartmouth) and Graham (NIH VRC) labs | Pallesen et al., PNAS 114:E7348 (2017), PMID 28807998 |
| 2018 | SARS-CoV 2P (K968P/V969P) with ACE2 and after trypsin (PDB 6CRV, 6CRW, 6CRX) | cryo-EM in his lab | Kirchdoerfer et al., Sci. Rep. 8:15701 (2018), PMID 30356097 |
| 2020 | Novavax NVX-CoV2373, full-length 2P spike made in insect cells (PDB 7JJI, 7JJJ) | cryo-EM in his lab, with Novavax | Bangaru et al., Science 370:1089 (2020), PMID 33082295 |
| 2020 | Antibodies from COVID-19 patients (Amsterdam) | negative-stain EM of where they bind | Brouwer et al., Science 369:643 (2020), PMID 32540902 |
| 2022 | Antibody J08 | structure of its binding | Torres et al., PNAS 119:e2120976119 (2022), PMID 35549549 |
| 2025 | Antibodies in the blood of people given mRNA-1273 or NVX-CoV2373 (EMPEM) | his lab | Bangaru et al., Cell Rep. 44:115986 (2025), PMID 40632654 |

**Not Ward's**, though often told together with his work:

- The first SARS-CoV-2 spike structure, S-2P, February 2020 (PDB 6VSB): McLellan lab with Graham. Wrapp et al., Science
  367:1260 (2020), PMID 32075877.
- HexaPro (F817P, A892P, A899P, A942P on top of 2P; PDB 6XKL): McLellan lab. Hsieh et al., Science 369:1501 (2020),
  PMID 32703906. About 10 times the yield, about 5 °C more heat-stable, 2 days at room temperature, 3 freeze-thaws.
- The postfusion spike (PDB 6XRA): Chen lab. Cai et al., Science 369:1586 (2020), PMID 32694201; it showed purified
  spikes turn postfusion by themselves, and postfusion rods on inactivated virus particles.

The NIH's patent on prefusion coronavirus spikes (NIH TAB-3261, "Prefusion Coronavirus Spike Proteins and Their Use";
US 10,960,070 and US 11,964,010) names Graham as lead inventor, with Kanekiyo, Joyce, Corbett, Yassine, McLellan,
Cottrell, Wang, Pallesen, Turner, Kirchdoerfer and Ward. So the slides say: Ward's lab solved the structures that 2P was
designed on and tested with; McLellan's lab did the structure-based design; Graham's the vaccines and immunity.

Vaccines with 2P: mRNA-1273 (Corbett et al., Nature 586:567, 2020), BNT162b2 (Vogel et al., Nature 592:283, 2021),
NVX-CoV2373 (Bangaru 2020). Ad26.COV2.S also has 2P but is not on the slides.

The mechanism, in Hsieh et al.'s words, paraphrased: the two prolines sit in the turn between the central helix and
heptad repeat 1 (HR1), which must become one long helix in the postfusion shape; a proline breaks a helix, so the turn
stays a turn.

## The movie: Spike: locked or sprung

TunnelSpike on the Box and Sphere containers (Tunnel > Movie > Build Spike). Spikes stand on a lavender patch of the
virus's envelope at the bottom of the box (a disc low in the Sphere), drawn at 0.8 mm per Å in a 45 cm box.

- Each RBD swings up and down now and then (a hinge: one turn about one axis and a slide along it, fitted between the
  down and up RBDs of 6XKL; within 4 Å of the up RBD's place).
- A native spike now and then springs: its three S1s (with their RBDs) drift away and fade, and S2 shoots up into the
  postfusion rod of 6XRA. Blue flash, a falling twang, a buzz in the hand that's near. More RBDs up, sooner; warmer,
  sooner (it doubles every 10 °C).
- The **Spike menu**: Prolines (none, 2P, HexaPro; a fresh set of spikes each time), Spikes (1 to 6; 4), Antibodies (1
  to 20; 10) and Speed (10 to 100%; 50). 2P holds a spike 25 times longer than none, HexaPro 125 times. The prolines
  glow magenta through the spike (Tunnel/Glow Through), two on each copy for 2P, six for HexaPro.
- The **check row** lets antibodies in (IgG, PDB 1IGT, green). They drift; one that comes near an up RBD is drawn to it
  and binds its tip (gold flash, click) and holds that RBD up. They can be grabbed and brought to an RBD. When a spike
  springs, its antibodies let go: what they grip is gone.
- Shared: the spikes (stage, RBDs up, antibodies bound, prolines), the antibodies (where, bound to what), the four
  settings and the count sprung. The host runs it, 10 times a second; not connected, this headset runs it.

### Simplified

- Rates are for watching, not measured: a native spike springs about once a minute, far sooner than in a real sample.
- Spikes stand in a row, not packed as on a virion; the stalk is three twisting tubes, not the HR2 helices. The
  membrane is a lipid bilayer drawn simply: one kind of lipid (a round head and two tails, one kinked) about 40 Å thick,
  heads 8.7 Å apart, with no cholesterol, no M, E or other proteins, and flat, where the real envelope is curved.
- The RBD is a separate rigid piece; S1 drifts off whole. In the real spike, S1 is cut from S2 by furin first, and
  ACE2 or the cell's proteases set off the spring; here it springs by itself, as purified spikes do.
- Native spikes are drawn with the prefusion shape of HexaPro (6XKL), the prolines hidden.
- The antibody grips the RBD's tip, where ACE2 binds (residues 438–506); real antibodies grip many places.

## Files

- spike_meshes.py: the shapes, from 6XKL, 6XRA and 1IGT (surfaces through ../Transthyretin/make_meshes.py), to
  spike_meshes.bin. The PDB files are downloaded from RCSB; they are not kept here.
- spike_images.py: the five slides (uses ../Transthyretin/ttr_images.py), written as PNGs here and copied to
  Assets/StreamingAssets/Viewer/Images, with entries in its index.json.
- make_state.py, layout.json: the "State 10 + ribosome + spike" saved state (20261228-190000-spk), "State 10 +
  ribosome" with this segment added. Never adb-push a state to a headset whose app folder has github-token.txt.
- Code: Assets/Tunnel/Scripts/TunnelSpike.cs, Assets/Tunnel/Editor/SpikeBuilder.cs and SpikeEditorTests.cs,
  Assets/Tunnel/Shaders/GlowThrough.shader; the movie is wired into MovieDefinition, TunnelMovie, TunnelMoviePanel,
  MovieBuilder and ContainerBuilder.
