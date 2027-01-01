# The Tunnel: status

What has been built, what is in progress, and where each build is. Updated as work lands; the plan ahead is in
[TODO.md](TODO.md). Last updated 16 December 2026 (version 15.12.2026.3).

## Accomplished

### Platform and delivery
- Unity 6000.6.7f1 (URP) with OpenXR for Meta Quest 3 and 3S, XR Interaction Toolkit 3, Netcode for GameObjects
  multiplayer and Vivox voice.
- Store builds signed with the release key and stamped with a version of the form DD.MM.YYYY.N; uploaded to the
  Meta store's ArtDev channel (app edu.scripps.tunnel) or installed on headsets directly.
- Editor builders (the Tunnel menu in Unity) regenerate the prefabs for molecules, containers, the 3D movie, paint,
  the Viewer and the SARS-CoV-2 virion, so changes are repeatable.

### The tunnel and the room
- Tunnel segments placed in the real room. Added segments lock to the tunnel's end. The upper walls and arch always
  cover the real ceiling, even a low one.
- Mixed reality occlusion from the Space Setup room mesh. Real people and objects hide virtual ones, using the
  headset's live depth, with smoothed, slightly widened edges.
- Co-location: a printed QR code on the floor (Printables/) lines up every player's headset with the same real room.
  Players aligned this way see each other's real bodies instead of avatars.
- Shared TS Menu: everyone sees the same menus and objects.
- The TS Menu is in three groups, so it stays short (30.12.2026.2): opening it shows only
  "+ Tunnel segment", "+ Content" and "+ Global ops". Pressing one opens its buttons under it (its "+" becomes "-")
  and closes any other group and any list open beside the menu; pressing it again closes it. Tunnel segment: Colors,
  Textures, Add Segment, Remove Segment, Align to QR (the Align to QR status line shows only with this group).
  Content: Molecules, Containers, 3D movies, Signage, Paint, New figure, New Browser, New Viewer. Global ops: Saved
  states, Delete, Clear all. The open group is shared like the rest of the menu, so every headset in a session needs
  the same build. Made by Tunnel > Menu > Build Menu Groups (TunnelMenuGroups lays the panel out; the other builders
  that add buttons keep the groups). Pictures in Docs/Menu.
- TS Menu > Content > 3D movies opens a list beside the menu of every 3D movie, built in and made here (the host's in a
  session), in columns. Pressing one puts a box beside the list with that movie chosen and its movie menu open, ready
  for Start (TunnelMovieListMenu, TunnelContainerMenu.PlaceWithMovie). Editor test Tunnel > Menu > Test Menu Groups
  (in Play mode) presses every group and checks what shows, then places "Spike: the spring, close up" from the list;
  it passes not connected and as host. Test Moves and Test Saved States pass both ways, Test Antibody Action not
  connected. Test Ligand Binding as a Person Would fails 7 of its magnification checks: after the test sets its
  segment's slider, the Molecules list's magnification still reads x20. Cause not confirmed: the menu change doesn't
  touch the slider (the scene's starts at x1 and the right slider is wired), and it isn't known whether the test
  passed just before this change.
- Each 3D movie with a wall setup has a check box beside its row in TS Menu > Content > 3D movies (31.12.2026.1). Ticked, pressing the movie puts its whole setup on its wall of the segment it was pressed in, for
  everyone: its mixed reality box set into the wall, with the Viewer of its slides and its signs, after taking away the
  boxes, Viewers, browsers and signs on that wall of that segment (and the molecules in those boxes); the rest of the
  tunnel stays. Setups come from "State 10 + ribosome + spike", shipped as Assets/Tunnel/Resources/MovieContexts.json
  and set by Tunnel > Movie > Set Movie Contexts from a Saved State (Tunnel > Movie > Log Movie Contexts lists them);
  each box gets the movie as the app has it now. Eight movies have one: Click reaction (left wall, opposite Click DNA
  labelling), Click DNA labelling (right wall: on the left in its own segment, so mirrored across, box only), Atorvastatin
  orbitals (right, box only), Piezo channel, Tafamidis and transthyretin, Ribosome assembly (left, each with 4 or 5
  slides and 2 signs), Spike: locked or sprung (left, opposite the spring) and Spike: the spring, close up (right, with
  its sign). A pair's rows say which wall each goes on, opposite the other. The older movies and those made here have
  no check box. The ticks are each person's own; what is put in is shared. MovieContexts, TunnelSaveState.PutOnWall,
  TunnelSaveStateMenu.PutMovieOnWall. Test Menu Groups now also ticks the spike pair and Click DNA labelling in a
  two-segment tunnel and checks each wall and that the other segment is untouched: passes not connected and as host;
  Test Saved States (its restore code was shared out for this) passes both ways. A tunnel with more boxes in walls than
  the occlusion list's 8 hides molecules in the extra ones where a real wall is behind them.
- The TS Menu on both walls (31.12.2026.2): each segment has a "TS Menu" button on the other wall too. Pressing it
  brings the menu there, open, for everyone, and leaves the button that brings it back on the first wall. Its lists,
  and what they put in (molecules, containers, signs, paint, 3D movie boxes), come out beside it on that wall; a New
  Browser or New Viewer goes on the wall the person faces. Which wall it is on is shared. TunnelMenu.BringToOtherWall,
  made by Tunnel > Menu > Build Menu Groups ("Other Wall TS Menu").
- A 3D movie's wall setup goes on the TS Menu's wall (31.12.2026.2), and a pair (Click reaction and Click DNA labelling;
  the two spike movies) goes up together on that one wall: both boxes, all the slides and the signs. Where the setup
  as saved doesn't fit beside the TS Menu's button, the boxes go in a row from the far end and the slides (and their
  title signs) are made smaller to fit the rest, down to 55 cm wide. A pair's rows in the 3D movies list say "with
  ..., one wall". MovieContexts.Place. Test Menu Groups ticks the spike pair with the menu on the right wall and the
  click pair with it on the left, and checks nothing covers anything else or the TS Menu's button: passes not
  connected and as host; Test Saved States passes as host. Test New Movie (9) and Test Ligand Binding as a Person
  Would (7) still fail their magnification-slider checks, as before these changes.
- Panels (01.01.2027.1): TS Menu > Content > Panels lists each lab's corner of the tunnel: its slides, title
  sign and 3D movies, sharing one wall of one segment. Five, from the reference state: Click chemistry (K. Barry
  Sharpless), Piezo (Ardem Patapoutian), transthyretin (Jeffery W. Kelly), ribosome (Jamie Williamson) and the spike
  (Andrew Ward), each row with its person. Pressing one puts it on the TS Menu's wall of that segment, for everyone,
  in place of what was on that wall. A panel shows one movie at a time: the slides and title stay the whole time, and
  the movie's box (set into the wall, its menu open) and its sign are in one place. A blue button sign under the
  movie's sign says where it goes ("Next: click a glowing dye onto DNA ►", "◄  Back: the click reaction"); pressing it
  takes away that box (and its molecules), sign and button and puts the other movie's in the same place, for everyone.
  The slides stay the same Viewer, on the slide they were on. Click chemistry: the click reaction first (its sign
  without its line about the next movie), then Click DNA labelling, with a new sign of its own ("Click DNA labelling:
  press Start and watch. Half the DNA pieces carry an alkyne (orange stick); a dye azide that meets one, with copper,
  clicks on and lights up: the labelled DNA stands out. Salic and Mitchison, PNAS 2008"). Spike: the spring close up
  first, then the spikes on the virus with antibodies. The others have one movie and no button. Where a movie's sign
  doesn't fit between the slides and the segment's end it is made smaller (the spike signs, to about 73%). A sign's
  action (a button's target, or that it belongs to a panel's stage) is shared and kept in saved states, so a restored
  state has working buttons. TunnelPanels, TunnelPanelListMenu, TunnelSign.action, TunnelSaveStateMenu.PutPanelOnWall
  and PanelButtonPressed; made by Tunnel > Menu > Build Menu Groups. The atorvastatin box (no slides or title) is not
  a panel; the 3D movies list and its check boxes are unchanged. New shared state (the sign's action, the Panels side
  list), so every headset in a session will need the build. Test Panels (Tunnel > Menu > Test Panels (in Play mode))
  passes not connected and as host; Test Menu Groups (Content now has 9 buttons, Panels after 3D movies) and Test
  Saved States pass as host.
- The 3D movies' controls on the box (31.12.2026.2): |◄ (play again), ►, ⏸ and ◄◄ / ►► (speed, with its readout, for
  the movies that have Speed) on a strip at the box's right side, and for Ribosome assembly and the two spike movies a
  Turn slider along the bottom of the box's front. Set in a wall they lie flat on the wall; on a free box they face
  the viewer. The movie menu is smaller (80%) and shows only the rows the movie uses: no picker (the movie is chosen in
  TS Menu > Content > 3D movies), no New movie, Match size or Delete, no Start, Pause or Play again rows. Paused, a
  movie's own slider (the ribosome's Step, the spring's Spring) moves it there and it stays paused until ►.
  TunnelMovieTransport, made inside the movie menu by Tunnel > Movie > Build Movie Panel; Tunnel > Movie > Test Box
  Controls (in Play mode) passes not connected and as host.
- TS Menu > Clear all (pressed twice within 4 s) takes away, for everyone, everything not on a tunnel wall: molecules
  (except inside a box set into a wall), containers and splat-boxes not set into a wall, Viewers and browsers not
  hanging on a wall, signs, palettes and painting copies not lying on a wall, and the spawn nozzle
  (TunnelClearAll; button made by Tunnel > Menu > Add Clear All Button).
- See-through walls and floor draw before every other see-through thing (queue 2900), so a Viewer or browser hung
  on a wall is never painted over by the wall (it used to vanish until pulled toward the middle).
- Wall textures (TS Menu > Textures): built-in ones ship in the app; a fine surface (White Stucco) repeats at about
  0.5 m (16 times round the profile) instead of one image stretched round the whole tunnel (TunnelTextureLibrary
  ImageSizeOnWall). Its repeat is hidden: the wall shows small hexagonal patches of the image, each randomly
  rotated and shifted, blended at their edges (OcclusionLit's _WALL_TILE_BREAKUP dynamic branch, three texture
  reads instead of one; only on such textures).

### Molecules
- Molecule toys built from Assets/Molecules, chosen from the TS Menu's Molecules list. A slider magnifies them
  from x1 to x20 (15.11.2026: its stops go x1 to x10 one at a time, then x12, x14, x16, x18, x20, so the low end keeps
  two thirds of the slider; ticks rebuilt by Tunnel > Molecules > Build Magnification Slider), and new molecules don't
  overlap. Everything that scales with it (colliders, the ligand's grab size, capture spheres, the binding glide, the
  nozzle's spray spacing) follows the molecule's own scale, so x20 needs nothing else; the nozzle's triangle budget
  doesn't depend on size.
- Sorted into category folders (15.11.2026): Assets/Molecules/viral capsids (2PLV, SARS, TBSV, Zika), proteins (EGFR,
  IGG), ligands (EGFR ligand), chemicals and nucleic acids (empty, each with a README). The Molecules list shows them
  under headings in that order, skipping empty categories; names, network ids and prefab references are unchanged
  (moved with AssetDatabase). Adding a molecule is still dropping a folder with a model into a category folder.
- Assemblies (16.11.2026.1): a sixth category, Assets/Molecules/assemblies, listed after Viral capsids, with the
  E. coli 50S ribosome (PDB 10QM, from Mol*): 31 chains, about 3.7 cm across at x1, a box collider. Since
  16.11.2026.4 it is the low-resolution one again, made from the first, coarse Mol* export (10QM.glb, 8.5k vertices /
  17k triangles); from 16.11.2026.2 to .3 it had been made from the Gaussian export, so it looked like Hi-res Ribosome.
  The Gaussian export (10QM-gaussian.glb, kept out of git like SARS's model) is in its Source~. An
  assembly is a surface (simplified like the others) but keeps the model's own colours, one per chain, since 2PLV's
  few colours can't tell dozens of chains apart. Editor test: Test Molecule Library passes with it.
  Builders find molecules by name wherever they are (MoleculeLibraryBuilder.ToyPath / FolderOf). Editor test:
  Tunnel > Molecules > Test Molecule Library (Edit or Play mode). The SARS model's .gitignore line follows the move.
- Hi-res Ribosome (16.11.2026.3, assemblies, after E. coli 50S ribosome): the Gaussian-surface export at full
  detail, 563k vertices / 1.13M triangles, never merged (MoleculeLibraryBuilder.k_FullDetail), for a close look at one
  or two at a time (the spawn nozzle's 3M-triangle budget allows 2). Its model is kept out of git; its meshes
  (49 MB) are in git. Not yet looked at on a headset.
- EGFR (proteins; egfr.glb from Mol*, PDB 9S3X): true scale, 1.24 x 0.98 x 1.16 cm at x1; surface merged on a 2 A
  grid, 61,984 to 8,409 triangles (IgG has 18,996); coloured like the other surfaces (2PLV's first chain colour, as
  the GLB's own colour is a single grey). Its body collider is 8 convex pieces of its surface with its ligand's
  pocket left open within 14 Å (Tunnel > Movie > Build Ligand Binding), not one ellipsoid. Even so the pocket lies
  at the end of a channel about 10 Å across: its centre is 9 Å from EGFR's centre and 21 Å below the channel's mouth,
  and a free ligand (9 x 12 x 18 Å) never got closer than 12–19 Å to it in Editor runs. So the capture sphere is now
  centred on the mouth (found by the builder from the body: the widest way out, and the point from which the body
  stays 9 Å or more away), 28 Å from EGFR's centre.
- EGFR ligand (ligands; 9S3X-ligand.glb from Mol*, the inhibitor NCL-26007 in PDB coordinates; the older OBJ and zip
  are in Source~): the free ligand is the inhibitor alone, spacefill in Mol*'s atom colours (carbon grey, nitrogen
  blue, oxygen red), 42,240 triangles, 0.16 x 0.21 x 0.32 cm at x1 (about 18 Å long). Ligands and chemicals keep the
  model's own atom colours; a model's tiny atoms-and-bonds toy keeps its collider at least 2 cm across in the headset
  until magnified past that (MoleculeGrabSize), drawn at true size; while a 3D movie plays round it, the collider fits
  the molecule instead.
- The spawn nozzle sprays them like any other (budget: EGFR 100, ligand 60 per spray).
- Physics:
  - each molecule's mass comes from its volume;
  - the heat's random kicks can no longer be infinite (15.11.2026: Random.value can be exactly 1, and the Gaussian's
    log(0) gave "angularVelocity ... Infinity" errors in the log);
  - molecules bounce, and drift when pushed;
  - gravity can be turned on or off;
  - the host can toggle gravity from a palm button.
- IgG with a tightest-fit ellipsoid collider.
- SARS-CoV-2 virion built from its bead model: about 310,000 triangles, with colliders on its membrane and on each of
  its 30 spikes.
- The molecule library simplifies any model over 200,000 vertices.
- Delete in the TS Menu calls up an eraser (a felt pad on a wooden block) in front of whoever pressed it, for
  everyone; the label reads Delete: ON in red. Only while a player holds it, whatever deletable thing its felt touches
  (molecule, virus, container by its edges, palette and marker, painting copy, spawn nozzle, sign) is deleted for
  everyone, with a haptic tick, a soft rub and a flash. It never deletes itself, menus, panels or the tunnel. Delete
  again removes it. Grabbing no longer deletes. Built by Tunnel > Eraser > Build Eraser; log tag [Eraser].
- Spawn nozzle (TS Menu > Molecules > Spawn nozzle check box): a grabbable spray gun placed in front of whoever ticks
  it, shared by everyone; untick to remove it. Let go of a molecule at the cup on its back to attach it (the ring turns
  green when it will); pull it off to swap in another. Its menu's Copies slider (1–100) and Spawn button spray that
  many copies of the attached molecule at its size from the mouth for everyone, one at a time (at most 20 per second,
  waiting while the mouth is full); Stop ends a spray. Each spray is capped at 3M triangles ('at most N of these':
  2PLV 50, TBSV 27, Zika 24, SARS-CoV-2 9, IgG 100). Built by Tunnel > Molecules > Build Spawn Nozzle; Editor test
  Tunnel > Molecules > Test Spawn Nozzle (in Play mode); log tag [Nozzle].
  Since 21.12.2026.2 a capsid can be attached too: a capped poliovirus capsid sprays new capped capsids, each with its
  own random layout of tube pentamers, and any other capsid sprays copies laid out as it is. Copies are counted against
  the budget at the simpler level of detail they're drawn at from a little way off (PentamerLods, with _Middle and
  _Far meshes for each cap pentamer's tubes and plate). Editor test: CapsidArrayEditorTests. Not yet tried in a headset.

### Signage
- TS Menu > Content > Signage: New sign puts a sign flat on the wall beside the list, with its menu open for
  whoever pressed it; Saved signs lists the signs stored on the host (tap one, then Place or Delete); "Edit buttons on
  signs" hides or shows every sign's Edit button for everyone.
- A sign is a shared, grabbable panel of text (two hands scale it). Let go within 25 cm of a flat wall, it lies flat on
  the wall; taking it in hand pulls it off. The TS Menu's eraser deletes it. Not connected, it works locally.
- Its menu (Edit button at its lower right) has Edit text (the browser's keyboard; Enter starts a new line, and each
  key shows for everyone), a list of 19 open-licence fonts each shown in its own font (sans, condensed, headline,
  monospace, serif, display, script and stencil), Regular / Bold / Italic, Left / Centre / Right, Drop shadow, a colour
  chooser for the letters, border or background (hue, saturation, brightness, opacity), and Border (on/off, width
  0.2–3 cm, space round the text 0–10 cm). Save keeps the sign on the host (files/Signs/<first line>.json) to call up
  again, also after a restart.
- Fonts live in Assets/Tunnel/Signage/Fonts with their licences (SIL OFL; Apache 2.0 for Roboto); Tunnel > Signage >
  Build Signage makes static 512x512 SDF atlases and the font library (drop in a new font folder and rebuild). Editor
  test: Tunnel > Signage > Test Signage (in Play mode). Log tag [Sign].
- The TS Menu's Align to QR status line sits under the menu panel again (it had overlapped the bottom buttons).

### Saved states
- TS Menu > Global ops > Saved states opens a list beside the menu. Save now keeps everything set up in every
  segment as a numbered state (State 1, State 2, ...), listed newest first with when it was saved and what it holds
  ("22 Nov 10:23 · 2 segments · 14 things · paint"). Tap one, then Restore, pressed twice within 4 s, puts it back for
  everyone, replacing what's in the tunnel now (on the walls too, unlike Clear all). Delete removes the checked one.
- Kept on the host in files/Saved States/<id>.json (with a small <id>.txt: name, date, summary), so states survive
  restarts. In a session everyone sees the host's list; Save, Restore and Delete from any headset are done by the
  host, and what it puts back is spawned for everyone. Not connected, it works locally.
- Shared between headsets through the asset repository (TunnelSharedStates; written 22.11.2026, not yet built):
  - a state's id is when it was saved (UTC) and three random letters (20261122-140531-k7q), so two headsets never
    make the same file; the list shows its name (State N, one more than the highest in the merged list);
  - Save now writes the state on the headset, then puts its .json and .txt in saved-states/ of the repository the
    asset list comes from (github.com/arthurolson/TheTunnelAsset, main, by default; catalog-url.txt or the host's
    list changes it) through GitHub's Contents API. Offline, or if GitHub refuses, it stays on the headset, marked
    "not uploaded", and is tried again on the next start or list open; it only moves out once GitHub has both files;
  - every headset reads the repository's list at start and on list open (at most once a minute; no token needed) and
    keeps a copy of the list and of every state in files/Saved States/Shared, so any of them restores offline too;
    a state not downloaded yet is downloaded when restored;
  - uploading and deleting need a fine-grained GitHub token (only TheTunnelAsset, Contents read and write) in
    files/github-token.txt on the headset, put there by hand with adb; it's never in either repository or the build
    (github-token.txt is git-ignored) and never logged, and goes only to api.github.com. Without it a headset reads
    and restores everything; its own saves stay on it, and the line under the list says so;
  - Delete: one not uploaded goes from the headset; a shared one is deleted from the repository (so from every
    headset, which drops its copy at the next read), which needs the token; without it Delete says so and keeps it;
  - the repository is public: a state holds no headset or player names; web addresses lose a user name and password
    and query parameters such as token, key, sig or session;
  - states saved by 22.11.2026.1 (State 1.json) are given an id and keep their name, and upload like new ones;
  - the line under the list (blue) says how sharing stands: shared through the repository, no token, offline, token
    refused, can't write;
  - Editor test: Tunnel > Menu > Test Shared Saved States (Edit mode, a fake GitHub in memory, two "headsets") passes;
    Read Shared Saved States (real repository) read the real repository without a token (no states yet).
- What a state holds:
  - the number of segments: Restore adds them at the tunnel's end or removes them from it;
  - each segment's colour, wall texture and wall paint (replayed stroke by stroke);
  - molecules (built-in and from the asset repository): size, frozen or parked, motion;
  - boxes, spheres and splat-boxes: size, mixed reality and which face is the front (a box set into a wall opens
    the wall again), viscosity, heat and motion, the movie chosen (kept whole, so a movie someone made comes back
    even if it was deleted), its binding time, sites' size and capture radius, whether its controls show, and the
    molecules inside, in the container's frame (the 3D movie's starting-state format, MovieSnapshot, reused and
    extended with repository ids, Freeze and the front face);
  - Viewers (what they show, content only, video loop, time and pause) and browsers (page, content only), with
    their size and whether they hang on a wall or stand free;
  - signs (text, style, size), palettes with their markers, painting copies with their marks, New figures and their
    size, and the spawn nozzle with its Copies setting and the molecule on its cup;
  - the Molecules list's magnification.
- Poses are kept in the frame of the segment each thing is in, counted along the tunnel from its first segment, so a
  state comes back in the same place in the tunnel even if the tunnel stands somewhere else in the room.
- Code: TunnelSavedState (the data and the store), TunnelSaveState (save and restore, on the host), TunnelSaveStateMenu
  (the list). Built by Tunnel > Menu > Add Saved States (run it again after Build Figure, Build Signage or Build Spawn
  Nozzle so it has their latest prefabs). Log tag [SaveState].
- Editor test: Tunnel > Menu > Test Saved States (in Play mode in SampleScene). It sets up 14 things in two segments
  plus paint and a segment colour, saves through the list, then clears all, adds a third segment and changes the
  colour and paint, restores through the list and compares. It passes not connected and with the Editor hosting a
  session (22.11.2026): 14 of 14 things in the same segment, within 2 mm and 1°, the same size and settings;
  segments, colours and paint as saved.
- Not kept: anything bound or playing in a 3D movie (a state comes back with the movie chosen but not started, and
  bound antibodies or ligands come back free where they were); a palette's colours, mode and the marker's size; the
  New movie menu and the movie panel's place; each molecule kind's Freeze checkbox in the Molecules list; gravity;
  the eraser; a browser's scroll position and history; Space Setup and where the tunnel stands in the room.
- "State 10 + ribosome + spike" on home-set (29.12.2026.1). Restored alone from a 1-segment tunnel, it came back with
  only part of the Williamson slide and nothing of the Ward segment (no sign, Viewer or box), though the tunnel's end
  showed. The user rebuilt both by hand.
  - The same state (the same file) on yellow-dots, also alone from 1 segment, came back whole all the way down the
    tunnel. In the Editor it comes back exact (7 segments, 31 things, all 8 mixed reality boxes in their walls) from
    1, 5 or 7 segments.
  - Ruled out:
    - home-set held only this one copy, pushed by its id, and the shared repository has no "State 10";
    - all 9 slides are in the APK;
    - the camera sees to 1000 m, and there is no limit on segments or Viewers;
    - 8 mixed reality boxes is within the limit of 8;
    - a teleport moves the player, not the tunnel, so nothing riding a wall moves.
  - Why home-set failed is not known.
  - For the next time (not yet in a build): after a restore, and again 5 s later, the log gets "[SaveState] where
    things are": each segment's pose, and every box, panel and sign in it with its place in that segment's frame
    (x across, y up, z along). A thing in the wrong segment, off its wall or hidden then shows in the headset's log.
- Found while looking: a restored Viewer used to choose the side of the wall from where the person stood. Standing
  outside the tunnel's wall line (the tunnel turned or moved in the room), every restored Viewer on that wall, in every
  segment, came back turned to face the wall, 4 cm out. BrowserPanel now keeps the side the panel was saved facing
  (keepFacing in TryFindClosestWall) when it is put back where it was; snapping and refitting still use where the
  person stands. Not yet in a build.
  - Test Saved States gained a check for it: it restores a 1-segment state, turns the tunnel 37° and moves it so the
    person stands outside the Viewer's wall, then restores again. The second segment must be added back and every
    thing must be where it was.
  - With the fix, the same case in a Play-mode probe came back with nothing off. The new check itself has not run yet,
    because the Unity link was down.

### Containers
- Box and sphere containers. A box has quarter-inch rod edges, and a Collider check box sets whether its walls hold
  molecules in.
- Viscosity (0 to 1) and temperature (0 to 100 °C). Molecules inside move randomly (Brownian) or ballistically, and
  random motion spins them too.
- Clear contents (Containers list): deletes everything inside the container placed or held last, for everyone, and
  leaves the container. Log tag [Container].
- Mixed reality boxes:
  - opaque walls and a glass front;
  - let go against a tunnel wall, a box sets itself into the wall, which opens there;
  - Unsnap from wall pulls the box back out, with the molecules inside;
  - since 27.11.2026.1, when someone moves the tunnel (handle or height), a box set into its wall goes with it and
    so do the molecules inside, and so do signs, palettes, painting copies and a movie menu laid on a wall
    (TunnelWallRide; browsers and Viewers already did). Editor test, offline and hosting: carrying the tunnel 2.5 m
    and turning it 60° leaves the box exactly where it was in the wall, the molecule inside it, and a sign on the
    other wall. Not yet tried on headsets or with a second player moving the tunnel;
  - fixed 24.12.2026, in 25.12.2026.1: signs, palettes and painting copies came off their wall when the tunnel was
    turned in small starts and stops, as a hand does (seen in "State 10"; in the Editor up to 1.9 m off after 8°). Each
    now remembers its exact place on its wall (TunnelWallRide.Rider), and turns too slow for Unity's Quaternion.Angle to
    notice count too. Tunnel > Signage > Test Moving The Tunnel (in Play mode) turns, carries and raises a five-segment
    tunnel and passes, not connected and as host; Test Signage and Test Saved States still pass, not connected;
  - balls on the front corners stretch the front.
- Splat-box (next to Box in the Containers list): a box that only frames a 3D portrait, a Gaussian splat baked to a
  vertex-coloured mesh. It has no walls, medium, heat or movie. The box fits the splat with a small margin and scales
  evenly with it. Its +Z side shows the splat, so it is placed facing the middle of the tunnel, and as a mixed reality
  box it always sets into a wall with that side facing in. A menu beside it lists the splats (built in: "David
  Goodsell" and, since 01.12.2026, "office-splat" (in 01.12.2026.3), an office captured as a room without its ceiling, 208k
  triangles with a 4096 texture, shown as a dollhouse) and shows the one picked for everyone. Splats are listed in Assets/Tunnel/Splats/SplatLibrary.asset and
  made by Tunnel > Containers > Build Splats (also run by Build Containers); a textured splat gets its own material,
  its picture saved beside it as a PNG compressed to ASTC 6x6 for the headset. Log tag [Splat].
- office-splat on ArtDev (01.12.2026.3) works, but its box was too low to look down into (0.60 x 0.18 x 0.55 m, just
  round the room). Since 02.12.2026.1 a splat can be marked as seen from above (SplatLibrary's
  viewFromAbove, set in SplatBuilder's list; office-splat 1.2): its box is made at least that many times as tall as the
  model is deep, the model on the box's floor, keeping its widest side across the floor, so looking down about 50
  degrees through the box's front (its window, set into a wall) shows the whole office. In Play mode: 0.60 x 0.66 x
  0.55 m, the office the same size as before with 0.47 m above it. Not yet seen on a headset.
- The container, splat and movie builders work in a scratch scene, so running them leaves the open scene unchanged.

### Ligand binding (the second 3D movie in a container)
- Chosen on the movie menu's picker (see 3D movies below); the Containers list's row reads 3D movie controls.
- EGFR carries one binding site: a capture sphere on the mouth of its ligand's pocket (15.11.2026; it was on the
  ligand's bound place, which free ligands can't reach), radius set by the Capture radius slider, 2 to 30 Å at the
  molecules' true scale (10 Å at first), shown by Show capture spheres. A free EGFR ligand touching it glides (0.6 s)
  down the channel into its exact pose in the crystal structure, at EGFR's size, and stays for the binding time (10 s
  to 1 min); then it is pushed out through the mouth and rests 3 s. While bound, EGFR is light blue, and Cys775 (the
  cysteine the inhibitor is covalently bonded to) shows once the ligand has settled, hidden again the moment it leaves.
  IgGs don't bind in the pocket; ligands don't bind to viruses.
- What was wrong (15.11.2026, after the user saw no binding in 15.11.2026.1): (1) the capture sphere was centred
  20 Å down a 10 Å channel, which free ligands never entered (closest approach 12–19 Å in 30–90 s runs, 0 bindings in
  40 s at x10 with 15 ligands); (2) a new container has no heat (absolute zero), so after being let go of in it
  nothing moves; Start now brings a container at absolute zero to 20 °C and says so; (3) once a movie had started its
  choice was fixed for good (no way back to Ready), so a box that had played Antibody action could never play Ligand
  binding; choosing another movie now stops the one playing (everything bound lets go); (4) the user's own log
  (760BMQ) shows Start pressed with Antibody action still chosen ("Put a virus ... first"): the choice row wasn't
  found or understood. Now the picker shows the movie's name and "2 of 2" between ◄ and ►, Start reads "Start Ligand
  binding", Start with another movie's molecules in the box (EGFR and ligands while Antibody action is chosen) chooses
  that movie and asks for Start again, and the not-ready message names the movie chosen, exactly what it needs, how
  many of them are outside the box, and the picker. Placing a molecule from the Molecules list now says how large it
  is ("EGFR placed beside this list at x1: only 1.2 cm across. Raise the magnification to see it better"). The Editor scenes also run
  with gravity on (the app starts with it off), which had piled every molecule on the box's floor in the earlier
  Editor numbers; tests now turn it off. And Build Ligand Binding no longer leaves the ligand weighing as much as 2PLV
  (its rebuilt toy's volume is saved before the binder is added).
- Logs ([Movie]): each touch ("touched ... capture sphere: gliding into its pocket"), binding ("binding N since it
  started, T s in"), and release; every 30 s on the host while it plays, how it goes (receptors, free and bound
  binders, bindings so far, heat, radius), and a warning naming the likely cause if nothing has bound after 50 s.
- Rates in Editor runs (gravity off, room temperature, 15 ligands, ligands started 2 cm clear of EGFR, 5 runs each,
  default 10 Å): x10 in a 30 cm box, first binding at 0–3 s (and a new one soon after each release); x20 in a 60 cm
  box, 0–5 s; x5 in a 30 cm box, 2–33 s; x1 (EGFR 1.2 cm) in a 30 cm box, none in a minute (30 Å: a few seconds). The
  default radius stays 10 Å.
- Play again, pause, saving ("Ligand binding N") and the movable menu work as in Antibody action. Built by Tunnel >
  Movie > Build Ligand Binding (also part of Build 3D Movie); Editor tests: Tunnel > Movie > Test Ligand Binding and
  Test Ligand Binding as a Person Would (both in Play mode; the second places the box, EGFR and 15 ligands from the
  TS Menu's lists at x1, x5, x10 and x20, 10 Å and 30 Å, and once from the spawn nozzle, and starts it from the movie
  menu).

### 3D movies as data, and the New movie menu (15.11.2026)
- A movie is a definition (MovieDefinition): receptor (a molecule with binding sites; empty for "any virus"), binder,
  pocket or surface sites, how many of each, capture radius or sites' size, binding time, the bound colour effect
  (shift toward a colour by the share of sites taken, or a solid colour while bound) and colour, and starting
  viscosity, heat and motion. Antibody action and Ligand binding are the two built-in binding ones, with their behaviour
  unchanged (green shift; light blue while bound). A movie can instead show a molecule's orbitals (its "orbitals"
  field): Atorvastatin orbitals, the third built-in one (see below).
- The movie menu's top row is a picker of every movie (◄ name ►, "2 of 3"); under it New movie... and Delete movie (a
  made movie only; a second tap within 4 s deletes it for everyone; containers with it chosen and not playing go back
  to Antibody action). The menu grew from 40 to 42 cm.
- New movie... opens the New movie menu (48 x 35 cm, two columns) beside the movie menu, on the side away from the
  container, for whoever pressed it; it can be carried by its bar and lies flat on a wall when let go within 25 cm.
  Left: name (tap, then the keyboard), receptor (◄ ►: 2PLV, SARS, TBSV, Zika, EGFR), binder (only those with site
  data: IGG for the viruses, EGFR ligand for EGFR), receptors 1–10, binders 1–100 (capped by the 3M-triangle budget:
  at most 70 EGFR ligands), capture radius (pocket) or sites' size (virus), binding time. Right: colour effect, six
  colours, viscosity, heat (°C), motion, Create and Close. Starting conditions come from the container (20 °C if it
  has no heat).
- Create stores the movie on the host (files/3D Movies/Movie definitions/<id>.json), lists it on every movie menu,
  chooses it on that container, empties the container and fills it with the receptors and binders at the Molecules
  list's magnification, scattered where they don't overlap and moving (a container too small is made larger). Choosing
  a made movie sets the container's medium and heat as made. Play again, Save starting state (named after it) and
  pausing work as for the built-in two. Shared in a session (the host's list on each container's movie; creating and
  deleting go to the host); works when not connected.
- Each movie has a magnification (15.11.2026.3), on the Molecules list's stops: Ligand binding x20,
  Antibody action x1 (at x1 the capsids are 6 to 8 cm across, SARS-CoV-2 32 cm with its spikes and an IgG 2.6 cm:
  large enough to watch, and the size it has always been played at), a made movie
  whatever its New movie menu's Magnification slider said (it starts at the Molecules list's value; movies stored
  before this have none and use the list's). Create fills the container at the movie's own magnification. Choosing a
  movie (with ◄ ►, or for you at Start) sets the Molecules list's Magnification to it, so molecules added by hand from
  the list come out at the movie's size; the slider is shared (the host's value is everyone's), as it already was.
  The picker shows it ("Ligand binding x20 · 2 of 2"). Molecules already in the container are not resized: when any
  is at another size, the status says so in yellow ("EGFR here is x10; this movie is x20. Match size resizes them.")
  and Match size (between New movie... and Delete) makes everything in the container the movie's size for everyone,
  each staying where it was in the container (the container grows first if they would crowd it; each headset resizes
  what it moves, so it is the same for all). Only before Start. Capture spheres and the rest still follow each
  molecule's actual size. Saved starting states record the movie's magnification too (each molecule's own scale was
  already kept).
- Built by Tunnel > Movie > Build 3D Movie (or Build Movie Menus); Editor test: Tunnel > Movie > Test New Movie (in
  Play mode; works in a test folder, the app's movies are untouched). Log tag [Movie].

### Antibody action (the 3D movie in a container)
- Capsids carry invisible antibody binding sites, found from each capsid's surface: TBSV on its 2-folds, poliovirus
  on its 5-folds, Zika on its 3-folds.
- SARS-CoV-2 takes part too: each of its 30 spikes is a binding site, and an IgG binds at the spike's tip.
- How binding works:
  - an IgG that touches a site is drawn in by a Fab tip and binds, adding its mass to the virus;
  - no limit: every free site can take one;
  - the virus's colour shifts toward green in proportion to the sites taken, fully green when all are, and back as
    antibodies leave (everyone sees it from the shared bindings);
  - each IgG stays bound for the binding time (slider, 10 s to 1 min, counted only while playing; applies to new
    bindings), then lets go: pushed off along the site's axis, resting 3 s before it can bind again.
- Its menu (3D movie controls in the Containers list), beside the container or flat on the wall next to a
  mixed reality box:
  - Start, Pause and Play; Play again lets every IgG go at once, counts down 5 s on the menu, then puts back the
    starting state (the same molecules where and as they were, the container's viscosity, heat and motion) and plays;
  - Show binding sites, and sliders for the sites' size and the binding time;
  - save the starting state by name (default "Antibody action N") to 3D Movies; older saved states still read;
  - a bar along its top to carry it by, for everyone; let go within 25 cm of a flat wall it lies flat on the wall
    (the signs' rule, TunnelWallSnap). Hiding and showing the controls puts it back beside the container.
- Editor test: Tunnel > Movie > Test Antibody Action (in Play mode), also covering Clear contents and the eraser.

### Atorvastatin orbitals (the third built-in 3D movie, 1.12.2026)
- Chosen on a container's movie menu picker like the other movies ("Atorvastatin orbitals · 3 of 3"). The drug
  atorvastatin appears as a ball-and-stick model in the middle of the container (element colours: carbon grey, hydrogen
  white, nitrogen blue, oxygen red, fluorine green; double bonds as two sticks), sized to fill 85% of the container's
  smallest side and following it, with one of its molecular orbitals round it as see-through surfaces, blue where the
  orbital is positive and red where it is negative, as in Mol*'s alpha-orbitals demo. Nothing binds: Start, Pause,
  Play again, the sites and the movie menu's two sliders are greyed, and Start says to use the orbital menu.
- Its own orbital menu (25 × 28 cm), beside the container on the right as you look at it (the movie menu is on the
  left), or flat on the wall right of a mixed reality box's front, shown while the movie is chosen and the 3D movie
  controls are on: the Orbital slider (0 to 233, numbered from 0 as in Mol*, a HOMO tick), ◄ ► one at a time, HOMO
  (106) and LUMO (107) buttons, its label (HOMO−2, LUMO+1, energy in eV, occupied or empty), and the Isosurface level
  slider, ×0.5 to ×3 of Mol*'s level in tenths (at ×1 the surfaces enclose 85% of the orbital's square, Mol*'s rule;
  the absolute level shows in atomic units). It starts at the HOMO, ×1. A hand or laser that takes the molecule turns
  it where it is. Orbital, level and turn are shared (the host's values are everyone's) and work when not connected.
  Since 1.12.2026 (later the same day) it has the movie menu's bar along its top: anyone can carry it, for everyone,
  and let go within 25 cm of a flat tunnel wall it lies flat on the wall (and rides with the tunnel when it is moved);
  hiding the 3D movie controls and showing them again puts it back beside the container.
- Saved states keep it (1.12.2026): a container showing it saves the orbital, the level and the molecule's turn, and
  Restore puts them back for everyone (older saves just choose the movie). The saved states test now has its mixed
  reality box in the wall showing orbital 110 at ×1.7, turned, changes it to orbital 3 at ×0.5 before restoring, and
  finds it back as saved; it passes not connected. With the Editor hosting, everything is restored (14 of 14, the
  orbitals too), but its last check fails: Delete doesn't remove State 2 (the menu never logs the delete, so the
  test's tap on the save doesn't seem to take while hosting; not looked into, the delete code is unchanged).
- Data: Mol*'s demo data (molstar/molstar examples/alpha-orbitals/src/example-data.ts, MIT): PubChem CID 60823's
  conformer, a valence-only Gaussian basis (s and p on heavy atoms, two s on hydrogens, 234 functions) and 234 alpha
  orbitals, 107 occupied. The demo doesn't say which program or basis set made them. Converted by
  Assets/Tunnel/Movie/Orbitals/Source~/make_orbital_data.py to Atorvastatin.bytes (231 kB; README.txt beside it).
- How it's drawn: the headset works the chosen orbital out on Mol*'s own grid (the atoms' box plus 4.5 bohr, 0.5 bohr
  apart: 75 × 54 × 51 points) with Mol*'s formula (contracted Gaussians times the s/p angular part, each shell cut off
  where it falls below 0.0015), off the main thread across the CPU's cores, finds Mol*'s level (85% rule, by a
  histogram instead of a full sort), and makes the two phases' surfaces as meshes (surface nets, smooth normals) side by
  side. The last 6 orbitals are remembered, so changing only the level is quicker. The surfaces are 2k–6k triangles
  each orbital (the model 30k), drawn by Tunnel/Orbital Surface: a depth-only pass, then the colour, more opaque at
  the outline, so only the nearest layer shows and the atoms show through. Chosen to keep the frame rate on Quest:
  plain meshes each frame instead of a raymarched volume, and a 231 kB file instead of 234 precomputed grids.
- In the Editor (M-series Mac): an orbital is worked out and shown 0.1–0.2 s after it is chosen (evaluation 25–40 ms,
  level 20 ms, surfaces about 25 ms each), a level change 0.05 s, a remembered orbital 0.04 s. The values match an
  independent numpy evaluation of the same formula to 6 digits, and Mol*'s levels (HOMO +0.05362 / −0.05381; orbital 0
  has only a negative phase). Not yet on a headset: expect 3–5 times longer there for a new orbital.
- Built by Tunnel > Movie > Build Orbitals (materials, the orbital menu Orbital_Panel.prefab, and TunnelOrbitals on the
  Box and Sphere containers; Build Containers adds it too). Editor test: Tunnel > Movie > Test Orbitals (in Play mode),
  passing not connected and with the Editor hosting: data and grid, values and levels against numpy, surfaces facing
  out, choosing it on the movie menu, both menus' places, ◄ ►, HOMO/LUMO and both sliders, fitting the box, turning by
  an interactor (40° hand turn, 40° molecule turn, staying in the middle), the orbital menu carried, laid flat on a
  tunnel wall and back beside the box after the controls are hidden, Start doing nothing, another movie hiding it and
  choosing it again. Log tag [Orbital].

### Poliovirus assembly (the fourth built-in 3D movie, 07.12.2026)
- Start puts 12 poliovirus capsid pentamers (one twelfth of 2PLV, from the 3D print's model polio1.fbx, thick toward the
  capsid's centre, with keel colliders) in a box, growing it a sixth at a time up to 1.5 m until they fit, and shakes it.
  Each rim wall carries a + and a - peg magnet (Charge length slider); + meets - where two pentamers meet in the capsid,
  and one turned over is pushed away. Magnet strength (10-150%) scales the pull.
- An Assembly menu beside the movie menu, for this movie only: Original / Capped, Add pentamer, Charge length, Magnet
  strength. All shared, and they work when not connected. Capped: there is one capped pentamer for each of the 10
  ways 5 tubes can join a pentamer's + and - ends without crossing (counting turns alike); Start puts in all 10 and two
  different ones again, chosen at random each Start so no pattern is favoured (08.12.2026.1; before, patterns 7 and 9
  were always the two doubled). For comparison, a hexamer would have 28 such patterns (24 counting mirror images alike).
- Pentamers that meet as in the capsid hold for the Hold time, then by their magnets; a hard collision knocks an edge
  apart. On closing they snap exactly into place and the host replaces the 12 with one network object,
  Toy_Polio capsid_Networked: a sphere collider just round its pentamers (167 Å plain, 156 Å capped), grabbed and
  scaled with two hands (0.3 to 10x) like the other molecules, kept in the tunnel when taken out of the box (through
  Play again). Capped capsids show coloured, pulsing loops of tubes.
- How the capped pentamers' tubes are drawn is chosen on the Assembly menu for everyone: Pulses, DNA, RNA, ssRNA or
  (in 25.12.2026.1) Snakes, as in the web game. Each loop of a closed capsid is then one snake in the
  loop's colour, crawling round head first at 40 Å/s with its head just behind its own tail. There are 16 kinds of
  markings, given out by the loop's length, longest first. It works on capsids closed in the box, the Capsid array and those the
  spawn nozzle sprays, and at all three levels of detail, with the same triangles and draw calls as Pulses (25
  capsids in the Editor). Loose pentamers show plain tubes, since only a closed loop has a head and a tail; HK97 capsids keep
  their pulses. The skins are baked in the Editor (Tunnel > Movie > Build Snake Skins; SnakeSkins, Shaders/SnakeTube).
  Snakes is a new value of the shared style, so every headset in a session should have the same build.
  Fixed with it: the menu's DNA, RNA and ssRNA buttons did nothing when pressed (found in the Editor; the panel's prefab
  never kept them, so the same must be true of the builds since 22.12.2026.1). Test Tube Models now presses each one,
  and closes a capsid in the box with Snakes on. Not yet tried in a headset: the frame rate with a spray of snakes in
  view, and two players.
- A double click of the trigger while holding the capsid opens a panel for everyone: time to assemble, date and time,
  capsids in the container then, and for capped ones the loops and the longest loop. With hands, holding it in one
  hand and pinching twice with the other (thumb to index) does the same (08.12.2026.1; works well on yellow-dots).
- Play again puts the pentamers back where they started in the box, wherever the box has been carried.
- The container closes in to 42 cm (19.12.2026, not yet built): Start still opens it to at least 60 cm to put the 12 in,
  then its walls close in over about 6 seconds to a 42 cm box (8.4 cm per magnification; a sphere 52 cm), or to the size
  it was if that was bigger, pushing the pentamers in ahead of them. Paused or counting down to play again, the walls
  wait; resized by hand, they stop. Play again opens it to its size at Start and closes it back in, and Add pentamer
  with no room left opens it the same way. Only Poliovirus
  assembly does this (HK97 assembly and Chiral separation keep their room). Why 42 cm: in about 700 timed headless runs
  of Capsid Assembly, a 42 cm cube closed within 4 minutes in 5 of 18 runs against 1 of 18 at 60 cm; 36 cm and 50 cm
  and up did worse. That was measured in Capsid Assembly, not in the Tunnel.
- Built by Tunnel > Movie > Build Pentamer Assembly; Tunnel > Movie > Test Pentamer Assembly (Play mode) passes not
  connected and hosting. The movie was developed in its own Unity project, /Users/olson/tunnel/PolioAssembly (the
  Quest app Capsid Assembly, edu.scripps.capsidassembly, debug-signed; private GitHub repo arthurolson/PolioAssembly),
  and brought back on 07.12.2026.
- Known: the New movie test (NewMovieEditorTests) is stale since Atorvastatin orbitals; it expects 2 built-in movies.
  Charge Sphere.asset is no longer used. Seen working in the Tunnel on yellow-dots in 07.12.2026.1.

#### Capsid Assembly in a web browser and on phones (PolioAssembly f6da9ee, 7b8bd32 and f9c31ee, 10-11.12.2026)
- Live at https://ccsb.scripps.edu/capsid-assembly/; the user played it on their phone from there on 10.12.2026.
- Capsid Assembly > Build for Browser builds Builds/CapsidAssemblyWeb (WebGL 2, gzip with decompression fallback; no
  build-setting changes needed).
- **On phones and tablets** the layout changes (Quest browsers keep the desktop one; ?mobile=1 or ?mobile=0 forces it):
  - The box fills the screen, and a ☰ icon at the top left opens the menu over it.
  - Drag a pentamer to move it, drag elsewhere to turn the view, and pinch to zoom; a second finger moves a held
    pentamer nearer or farther.
  - Sliders move only by their knob, so swiping over one scrolls the menu instead.
- **Shaking the phone** (needs https; iPhones ask once to allow motion):
  - A shake above 3.5 m/s² jolts the container the way the phone moved, as seen on screen, up to 11 cm, and it springs
    back.
  - The Shake damping slider (0-100, default 50) sets how much of the shake reaches the pentamers.
  - A chip at the top right shows the shake state and turns it on or off.
- **The leaderboard** opens when a capsid closes, and afterwards from the menu:
  - On screen each run shows only the name (asked once per device) and the time in seconds (pauses left out); capped
    runs add the longest tube and the number of loops (f9c31ee). Best time first, with Original and Capped tabs.
  - **Shared through a Google Sheet** (7b8bd32): the user's Sheet "Capsid Assembly Leader Board", through an Apps Script
    web app (Tools/GoogleSheet: Code.gs, a README with setup steps, and a node test). Its /exec address is in
    leaderboard-config.js, which Build for Browser copies beside index.html, so the address can change without a
    rebuild. Everyone on the lab site and on the Mac's server shares one board. Without that file it falls back to
    capsid_server.py's board (Builds/capsid-leaderboard.json), and then to each device's own.
  - Each run is a row of the Sheet's Runs tab: the board's columns (when, Id, name, seconds, pentamers, capped, longest,
    loops), then every setting of the run, one column each (f9c31ee): Start or Play again, device, container shape and
    size, magnification, temperature, viscosity, motion, charge size and length, hold time, magnet strength, edges
    formed, knocked apart and holds ended, loop sizes, shake state, damping and number of shakes, and whether any
    setting changed while it played. Bad settings are left blank; the run is still kept.
  - The Id is a random 10-character code the script gives each run, used only to mark the player's own new run.
  - Changing the script: paste Code.gs in Extensions > Apps Script, then Deploy > Manage deployments > New version (the
    /exec address stays). The user deployed the settings version on 10.12.2026, and a test run with settings was
    accepted.
- **The LAN server** is "Play Capsid Assembly on Phone.command" (Tools/WebServer/capsid_server.py, stdlib Python):
  - It serves http on port 8765 and https on 8766, with a self-signed certificate in Builds/.capsid-https that is remade
    when the Mac's address changes.
  - It prints the address as a QR code; https://MGL-Demo5.local:8766/ survives network changes.
- **The lab site** is /var/www/html/capsid-assembly on ccsb.scripps.edu:
  - The folder is owned by olson (made by HPC; olson has no sudo there).
  - Its .htaccess, which exists only on the server, marks the .unityweb files as gzip and opens index.html for the
    folder's address.
  - Update it with `rsync -rtv --exclude QR.svg ~/tunnel/PolioAssembly/Builds/CapsidAssemblyWeb/
    olson@ccsb.scripps.edu:/var/www/html/capsid-assembly/` (SSH key, no password). Never use --delete, which would
    remove the .htaccess.
- **Tests:** TouchControlsTests (38 checks) and LeaderboardTests pass, as does the mouse test, and
  Tools/GoogleSheet/test_code_gs.js passes.
- **Deployed 16.12.2026:** the lab site has the f9c31ee build, and the Sheet's web app the settings version of Code.gs
  (until then the /exec address still ran the 7b8bd32 script). The user played a run and every settings column was
  filled; runs before 16.12.2026 16:00 keep those columns blank. The deploy needs ssh to ccsb, which works from the TSRI Wi-Fi and wired network
  but times out from the BYOD Wi-Fi and the VPN. The site as it was is backed up in
  ~/capsid-assembly-backup-20261216-151221 on ccsb.
- **Untested:** the leaderboard popup and the name box after a real run on a phone, and Quest browsers keeping the desktop layout.

### HK97 assembly (the fifth built-in 3D movie, 08.12.2026.2)
- HK97 (the bacteriophage HK97 capsid, T=7, from the Mol* export HI97.glb) is in the Molecules list under viral capsids.
- HK97 assembly works like Poliovirus assembly in the same containers. Start puts in 12 tiles at x3 (18.7 cm each; the
  box grows to 70 cm) and shakes them. Each tile is one penton (violet) and the five hexons round it (sea green),
  thickened toward the centre. Its sides follow the hexons' zigzag, and each side has a + and a - peg magnet on the
  hexon edge that the 2-fold axis crosses. Colliders: a convex hull per capsomer and a keel. The Assembly menu is the
  same, titled HK97 assembly.
- Capped: smooth plates with tubes, the patterns chosen fresh each Start by the host and shared. Pentons get the 10
  pentagon patterns once and two different ones again. The 60 hexons get each of the 28 hexagon patterns twice and 4
  different ones a third time, shuffled, each turned at random. Tubes meet across every capsomer edge and never cross.
- Closed, the tiles freeze into "Patterned HK97 capsid": 420 tubes in coloured, pulsing loops (about 52 to 54), a
  sphere collider 31.8 cm across at x3, two-hand scaling (0.3 to 10x), and the info panel (trigger double click or
  hand double pinch) with the loops and the longest loop.
- Built by Tunnel > Movie > Build HK97 Assembly (Build Containers adds it to the containers). Tunnel > Movie > Test HK97
  Assembly (Play mode) passes not connected and hosting; Test Pentamer Assembly still passes both ways. The Molecule
  Library builder no longer overwrites the polio pentamer's weight.
- Not yet tried on a headset: frame rate with 12 tiles (31.6k triangles each plain, 23.2k capped, with detail levels),
  how long it takes to assemble when shaken (magnets at polio's defaults), the double pinch on the HK97 capsid.
- On home-set in 08.12.2026.2 the user found it works as specified, and asked for the changes below (09.12.2026.2):
  - Capped polio and HK97 pieces: a tube that leaves and comes back to the same side turns in a round half circle,
    square to the edge. Tubes are thinner to keep room: polio 16 Å (was 20), at least 10.7 Å apart; HK97 11 Å (was
    14), at least 3.8 Å apart. HK97 tube ends and magnets sit 0.29 of an edge from the corners (was 0.26).
  - Capped plates have a small bevel round their top edges (polio 4 x 3 Å, HK97 4 x 2.5 Å), so the pentagons and
    hexagons underneath show.
  - A frozen capped capsid's card (polio and HK97) has an "Only the tubes" check box: it hides the protein and plates
    and leaves the coloured loops, shared, with grab and scale still working. Plain capsids don't have it.
  - The assembly menu (both movies) offers Box or Sphere: Sphere puts a sphere of about the same room in the box's
    place with the same settings, for everyone; Start grows it to fit (HK97: 87 cm).
  - Tunnel > Movie > Build Movie Panel rebuilds only the movie panel. Fixed: in the Editor, freezing a capsid failed
    after a script recompile. Both movie tests pass not connected and hosting.
  - On yellow-dots in 09.12.2026.2 the user says the "Only the tubes" check box and the Sphere container work. Not yet
    tried on a headset: a second headset seeing the check box and shape change.

### Chiral separation (the sixth built-in 3D movie, 15.12.2026.3)
- Poliovirus assembly at x3 with two kinds of pentamer, told apart by their base colour: sage green (#407345, the usual
  magnets) and plum (#734066, every peg magnet reversed). Two of a kind hold together; a green one meeting a plum one is
  pushed away, so as they assemble the two kinds sort themselves into capsids of one colour each. Both colours were
  chosen to sit with the tube colours, before and after a capsid freezes. Carrying or shaking the container shakes them.
- Start puts in 15 of each (30) in a box as big as for 24 (45 cm); Capped gives each kind the 10 patterns and 5 again.
  Add pentamer adds the kind that has fewer frozen capsids (then the kind with fewer in the box). Once one kind has
  closed, extras are of the kind still to assemble. A closed capsid freezes into a green or plum capsid.
- Built by Tunnel > Movie > Build Chiral Separation (ChiralBuilder; Build Containers adds it to the containers). Tunnel
  > Movie > Test Chiral Separation (ChiralEditorTests) passes, and so does Test Pentamer Assembly.
- A leaderboard for the assembly movies (AssemblyLeaderboard): under the assembly menu, a "Leaderboard" row shows the
  best time; a tap opens the six best runs, the newest in yellow (below them if it isn't among them). Original and
  Capped are ranked apart. A run is named after the session's players and kept by the host in
  persistentDataPath/Leaderboard (one file per movie), so it lasts between sessions; the best runs are shared with
  everyone, and the board opens by itself on every headset when a run ends. In Chiral separation a run goes on the board
  once a green and a plum capsid have both frozen, with each kind's own time and, capped, its loops and longest tube;
  Poliovirus and HK97 assembly runs go on their own boards when the capsid freezes. Separate from Capsid Assembly's
  Google Sheet.
- 15.12.2026.1 (12 of each then) is on home-set. 15.12.2026.3 is on yellow-dots and starts without
  crashes; not yet tried in the headset: the 15 of each, Add pentamer's kind, the leaderboard, and a second headset
  seeing the board.

### Click chemistry (segment 1, and the seventh and eighth built-in 3D movies, 18.12.2026, one-wall version in 18.12.2026.2, Click DNA labelling in 18.12.2026.3, yellow flash, sequences and a movable slide Viewer in 19.12.2026.1)
- A saved state, "Click chemistry" (20261218-210009-gwg, kept in Docs/ClickChemistry with make_state.py and
  layout.json), is State 8 with its first segment given over to K. Barry Sharpless's click chemistry (Nobel Prize in
  Chemistry 2022, his second, with Morten Meldal and Carolyn Bertozzi), all on the left wall: a title sign, one Viewer
  with the four click chemistry slides (lowered to 1.6 m so its frame clears the title sign), and the Click reaction box at the far end with its sign above it (watch, not
  play: "press Start and watch", and that the next movie clicks a glowing dye onto DNA). The right wall is free. It is saved in the Editor's own saved states only (a copy that reached the shared repository by mistake
  on 18.12.2026 was deleted at the user's request; it stays in that repository's git history).
- "State 9" (20261221-205413-9pu, kept in Docs/ClickChemistry): the user's own save of the tunnel on yellow-dots, 21.12.2026,
  from 19.12.2026.1. Four segments with the click slides, Click reaction, Click DNA labelling and the atorvastatin orbitals;
  it was saved before Piezo and transthyretin, so it has neither. "State 9 + transthyretin" (20261224-113000-s9t, in
  Docs/Transthyretin with add_to_state.py) is the same with the transthyretin wall in a fifth segment; put back in the Editor. "State 10"
  (20261224-181601-y4p, in Docs/Transthyretin) is the user's own save on home-set, 24.12.2026, from 23.12.2026.3: the
  Transthyretin state with Click DNA labelling added. In it the four signs of segments 4 and 5 stand 1.3 to 2 m outside
  their wall, turned 7.55 degrees about the tunnel's start: it looks as if they came off it while the tunnel was being
  turned (the boxes, slides and first segment's signs kept to theirs). That was a bug in the app, now fixed
  (see TunnelWallRide, under Mixed reality boxes). "State 10 (signs back)" (20261224-181602-y4f, beside it) is the same with
  those signs on their walls, and the palettes and figure, which stand free in the room, back inside the tunnel.
- Four Viewer images of our own (Docs/ClickChemistry/click_images.py, 1920x1080, in StreamingAssets/Viewer/Images): the
  idea and its criteria, a timeline, the reaction (Huisgen's slow 1,4 + 1,5 mixture, copper's fast 1,4 only,
  copper-free strained rings) and its uses. Every fact is from the Nobel Committee's press release, popular information
  or scientific background, or the papers they cite; each image names its sources.
- Slide sets (new, for any Viewer): a Viewer can be limited to a set of slides, each a Viewer library name with a
  heading (ViewerPanel.SetSlides; saved in a state's panel as "slides"). It shows only the picture, with a menu of the
  headings on its right (ViewerSlides, made at run time from the Viewer's own parts); tapping a heading shows that slide
  for everyone, marked ► and bold. Like other Viewers it can be moved and resized, and its frame hidden and shown with
  the show frame button (the Click chemistry state starts it frameless); framed, it shows only the move handle and the
  hide-frame button, while the lists, keyboard, name field, close, < and > and the other media buttons stay hidden
  (ViewerSlides keeps them hidden every frame and gives them back if the set is taken off). The Viewer refuses anything
  outside the set (or an empty screen), so nothing else of the Viewer can be reached. Only a saved state puts a set on.
  Shared from the host; works when not connected.
  Tunnel > Viewer > Test Slide Set (in Play mode) passes, not connected and as host.
- Click reaction, the seventh built-in movie (TunnelClick on the Box and Sphere containers; Tunnel > Movie > Build Click
  Reaction): Start fills the box with benzyl azides and phenylacetylenes (PubChem 3D shapes, ball and stick, 1 cm per
  angstrom) and copper(I) pairs (the movie menu's "Copper(I) catalyst" row). An alkyne takes up a copper pair; an azide
  meeting it clicks into the 1,4 triazole with a loud click (150 ms, heard across the room), a yellow flash where it
  happened (Click Flash.mat, made by the builder), a longer swell, and a buzz in the hand that holds either one. A
  triazole, once made, stays: the sliders and the copper row never take one apart. Without copper they hardly react at
  room temperature, and when they do, as 1,4 or 1,5 at even odds (hotter, faster). Made to be watched (a hand can
  still take a molecule and move it). The panel counts the azides, alkynes, copper and each triazole made.
- Click DNA labelling, the eighth built-in movie (the same TunnelClick, reaction "CuAAC-DNA"; ◄ ► on the movie menu
  from the Click reaction): stiff pieces of B-DNA two turns long (21 base pairs, about 7 nm by 2 nm; ClickDna draws
  them in code, phosphate balls and base-pair rungs, 2 mm per angstrom in a 45 cm box). Half carry an EdU
  in the middle, its alkyne an orange stick in the major groove (Salic and Mitchison, PNAS 2008). The two kinds have
  their own sequences, each base its own colour, so they look different before any dye arrives: the alkyne DNA is
  AT-rich, ATTAGATATCTAATTACATAT with the EdU at the middle T (A red, T violet), the plain DNA GC-rich,
  GCCGTGCGGCAGCCGCAGGCG (G pale pink, C pale cyan). Dye azides are a
  dim green ball on a tether with a blue azide; copper pairs as in the Click reaction, drawn twice as big. Only an
  alkyne's tip reacts: a copper pair there is taken up, and a dye azide meeting a tip with copper clicks on (click,
  yellow flash), and only then does the dye glow, bright green with a halo (Click Dye.mat, unlit, made by the builder) as fluorogenic dye
  azides do (CalFluors, Shieh ... Bertozzi, JACS 2015; Sivakumar et al., Org Lett 2004). DNA without an alkyne never
  takes a dye. Near a tip (6 nm), copper and dyes drift toward it so the clicks come often enough to watch (made to
  be watched, not measured): in the Editor, 4 or 5 of the 5 labelled in 90 s, the first after 8 to 33 s. The DNA
  bumps as rods and stays inside end to end. The Click menu's sliders become DNA (0 to 20, half with an alkyne; 10)
  and Dye azides (0 to 20; 8); choosing either click movie sets its own counts. A labelled piece is never taken out.
  Tunnel > Movie > Test Click DNA Labelling (in Play mode) passes, not connected and as host.
- The Click menu beside the movie menu (built by Tunnel > Movie > Build Movie Panel; out only for this movie) has four
  sliders, shared: azides 0 to 20 and alkynes 0 to 20 (8 each to start), copper pairs 1 to 10 (4), and speed 10% to
  100% of the thermal speed (30%, slowed so each click can be watched: 1 to 4 clicks in 40 s on their own in the
  Editor; raise the speed for more). Moved while it plays, free molecules are put in or taken out at once; the next Start uses them. The movie
  menu's binding-site and binding-time sliders, which this movie doesn't use (and which were greyed out, so they
  wouldn't move), are put away for it. Shared from the host; works when not connected. The movie list entry carries a
  "reaction" field and the Click menu and slide sets add shared state, so every headset needs the same build.
  Tunnel > Movie > Test Click Reaction (in Play mode) passes, not connected and as host.
- AChE click (Molecules > Proteins): mouse acetylcholinesterase (PDB 1Q83) with the triazole inhibitor it clicked
  together in its own gorge (Lewis et al. 2002). Taken out of the segment at the user's request (a still structure
  doesn't show the reaction); the toy stays in the Molecule Library.
- Tried on home-set (18.12.2026.2, the state pushed with its GitHub token set aside): "the game works well"; and
  18.12.2026.3: Click DNA labelling "works well even with 20 DNAs". The flash colour (yellow, so it isn't taken for a
  dye's green glow, in both click movies), the DNA sequences and the movable slide Viewer came after it and need the
  next build (nothing new is shared, but an older build keeps the slides frameless while others show the frame, so
  every headset in a session needs it). The state with the slides starting frameless is in the Editor's saved
  states, not yet on a headset: push it with the next build (home-set's copy is the older one, which would open the
  slides framed over the title sign). Tested in the Editor, not connected and as host: Test Click Reaction, Test
  Click DNA Labelling and Test Slide Set pass, and a framed and a frameless slide Viewer resized by hand keep the
  heading menu beside the picture. Not yet tried: a second headset joining.
### Piezo channels (segment 4, and the ninth built-in 3D movie, 21.12.2026.2)
- Ardem Patapoutian's Piezo channels (Nobel Prize in Physiology or Medicine 2021, with David Julius): how a push
  becomes a nerve signal. A saved state, "Piezo" (20261221-150000-pzo, kept in Docs/Piezo with make_state.py and
  layout.json), is the Click chemistry state with segment 4's left wall given to it, laid out as segment 1: a title
  sign, one Viewer (1.3 m) with the four Piezo slides as a slide set, and the Piezo channel box at the far end, a
  mixed reality box set into the wall (its front opens the wall), with the recording flat on the wall just above the
  opening and the box's sign above that. The browser that was on that wall (a Google search) moves across to segment 4's right wall,
  clear of its TS Menu button. Saved in the Editor's own saved states, and pushed to yellow-dots (token set aside)
  with 21.12.2026.2 (that build's state had the box free in the tunnel; the new state sets it into the wall).
- Four Viewer images of our own (Docs/Piezo/piezo_images.py, 1920x1080, in StreamingAssets/Viewer/Images):
  Feeling a touch (a fingertip, a nerve ending, Julius and Patapoutian), Finding the gene (72 candidate genes
  silenced one at a time in a cell line that answers a poke; Piezo1, then Piezo2 by its likeness), The propeller (a
  top view of the real Piezo1 surface, and the curved closed and flattened open shapes side by side) and What it
  does for us (touch, body position, breathing, blood pressure, bladder, red blood cells, and the two patients of
  Chesler et al. 2016 who lack Piezo2). Facts are from the Nobel press release and the papers listed in
  Docs/Piezo/README.md.
- Piezo channel, the ninth built-in movie (TunnelPiezo on the Box and Sphere containers; Tunnel > Movie > Build Piezo
  Channel): one mouse Piezo1 in a patch of membrane. The channel is a smooth surface of the cryo-EM structures, curved
  (PDB 7WLT) with a blend shape to flattened (7WLU; Yang et al., Nature 2022), made by Docs/Piezo/make_mesh.py; each
  of the three copies one colour all through (purple, orange, green: its blade, its share of the cap and its pore
  helices, each a closed piece of its own), lit and shaded. The membrane is a solid lipid bilayer that curves into a
  bowl around the channel and flattens with it, textured: lipid heads packed on its surfaces (with a normal map),
  and the bilayer seen edge-on (heads, glycerol, two tails each) round its rim. Everything is solid: a cut plane
  parallel to the box's front (the Cut slider; 50%, through the pore, to start) takes away what is in front of it, and
  where it passes through something it shows a flat face, as a knife would: each piece of the channel in its copy's
  colour, the membrane as the bilayer, bent with the dome and the probe's dent. The shader (Tunnel/Piezo Cut) does it
  with the stencil, one closed piece at a time (surfaces behind the plane flip a bit; a face in the plane is drawn
  where the bit is set), so the channel, the probe and the ions in front of the cut are never hidden by it. The ions
  are never cut, so their flow stays in sight. (21.12.2026.3 instead pulled the inside surfaces to the plane: no
  shading, and the channel hid the ions and probe; and the channel's surface had been inside out since
  21.12.2026.2, its normals with it, fixed in PiezoBuilder.)
  The patch turns so that its front is the container's front. Stretching it (the Tension slider on the Piezo menu, or
  taking the probe by its flat handle, which sticks out of the front, and pressing it down) flattens the channel. The
  probe is opaque, a rod with a bar forward to the handle; by the handle it moves right and left, in and out (the
  handle always outside the front) and up and down. It rests behind the cut, in a gap between two blades, so its dent
  is on the half still drawn; flat enough, its pore
  opens and sodium and calcium ions above the membrane go in through the gaps under the cap and down the pore, with a
  tick and a buzz in the hand. Enough of them in a short time make a nerve signal: a pop, the recording above the box
  flashes red, a buzz (on a box set into a wall, the recording lies flat on the wall above the opening; otherwise
  it stands above the box, turned to whoever looks). Held stretched, the current fades (inactivation, slowed to about 1.6 s; the real channel takes
  tens of milliseconds) and comes back once it relaxes.
  The check row is "Piezo1 present": off, its gene is silenced, the channel goes and stretching does nothing. The
  Piezo menu beside the movie menu has Tension (0 to 100%), Ions (0 to 40; 24), Speed and Cut (0 to 100%; 50).
  The Cut setting is new shared state, so every headset needs the build after 21.12.2026.2. Ions move on each headset
  on its own; the shape, the probe, the opening and the counts are shared. Every headset in a session needs this
  build (the built-in movie list changed). Tunnel > Movie > Test Piezo Channel (in Play mode) passes (41 checks, the
  cut, the handle and the four sliders among them), not connected and as host (rerun 21.12.2026 after the solid cut,
  chain colours and membrane textures; run it in a fresh Play session, without the Piezo state loaded: its
  "channel is not shown" check looks at every Piezo1 in the scene), and Test Click Reaction and Test Click
  DNA Labelling still pass both ways (Click DNA Labelling's "dye waits for copper" check failed twice as host when run
  after other tests in the same Play session; it passes in a fresh one). The cut, the handle and the wall recording
  are not yet tried in a headset: the handle's feel, and a second headset joining.

### Transthyretin and tafamidis (segment 5, and the tenth built-in 3D movie; 23.12.2026.1)
- Jeffery Kelly's work at Scripps Research: how transthyretin turns into amyloid, how the drug tafamidis stops it, and
  the lab's second generation of such drugs. A saved state, "Transthyretin" (20261223-150000-ttr, kept in
  Docs/Transthyretin with make_state.py and layout.json), is the Piezo state with a fifth segment at the tunnel's end;
  nothing in the first four moves. Its left wall is laid out as Piezo's: a title sign, one Viewer with the five slides
  as a slide set, and the movie's box set into the wall, with its graph and sign above. It is in the Editor's saved
  states and on magenta.
- Tafamidis and transthyretin, the tenth built-in movie (TunnelTransthyretin on the Box and Sphere containers; Tunnel >
  Movie > Build Transthyretin). Six transthyretins, four copies each, drift about. Now and then one falls apart, into two
  pairs, then single copies, which lose their shape and join the end of the amyloid; a new transthyretin takes its
  place. Folded copies are all one yellow-orange, with darker seams where they meet; they turn more orange as they part
  into pairs and single copies, and a single copy fades into its misfolded shape, and that into a new layer of the
  amyloid (Tunnel/Model Fade). The check row lets tafamidis in: it goes into the two sites between the pairs, by itself or carried there by
  hand, and a transthyretin holding it falls apart 25 times less often (50 with both sites taken). The amyloid
  already there stays. A graph above the box shows the amyloid over time, lime while tafamidis is in, with the run before
  kept faint, to compare with and without. The Transthyretin menu has Transthyretin (1 to 10; 6), Tafamidis (1 to 20;
  12), Falls apart (10 to 100%; 40) and Speed (10 to 100%; 50). In one side-by-side run of about 65 seconds at these
  settings the amyloid grew by 36 copies without tafamidis and by 12 with it.
- The shapes are from the PDB (2QGB, 3TCT, and 9PX6, amyloid from a patient's heart), made by
  Docs/Transthyretin/make_meshes.py; the misfolded copy is drawn, not a structure, and the rates are for watching. What
  else is simplified, and the sources, are in Docs/Transthyretin/README.md.
- Two molecule toys under Proteins: Transthyretin, and Transthyretin tafamidis with the drug in its two sites; ribbons,
  one colour for each copy (MoleculeToyGeometry.k_OwnColourMolecules, MoleculeLibraryBuilder.k_FullDetail).
- Five Viewer images of our own (Docs/Transthyretin/ttr_images.py): The disease, The slow step, Tafamidis, In patients
  and The second generation (an amide of tafamidis that gets into the brains of mice).
- Every headset in a session needs build 23.12.2026.2 (23.12.2026.1 brought a new built-in movie, new shared state and two new toys). Tunnel > Movie > Test Transthyretin (in Play mode) passes, not connected and as
  host; Test Click Reaction, Test Click DNA Labelling and Test Piezo Channel still pass, not connected. Test Molecule
  Library fails two checks: its built-in list is of nine molecules, and there were already twelve (HK97, Polio pentamer and
  AChE click aren't in it) before these two. The state was put back in the Editor both ways. It runs on magenta. Seen there in 23.12.2026.1 and
  fixed in 23.12.2026.2: the amyloid stopped at 158 of 160 copies and the menu never said it was full; it now starts with 8 copies, not 6, so it fills and the menu says to play again. The test
  covers this and passes, not connected and as host; its waits now count the movie's own time, as a slow Editor made them run out. Changed with it, as the user asked: the
  molecules and the amyloid 10% larger (0.9 mm per Å in a 45 cm box; in the Sphere the amyloid lies a little higher, to
  fit), the new colours and fades, and a slower break-up (a pair lasts about 2.6 seconds, not 1.6, a single copy 3.6, not
  2.2). No new shared state, but the size is each headset's own, so all in a session should have the same build. Tried on home-set: the user says it looks great. Since 23.12.2026.3 slides 1 to 3 show
  transthyretin in the movie's colours (they were blue and teal; the two toys still are). Not yet checked: grabbing, reading the menus, and a second headset joining.

### Ribosome assembly (segment 6, and the eleventh built-in 3D movie; 29.12.2026.1)
- Jamie Williamson's work at Scripps Research on the order in which the small (30S) subunit of the bacterial ribosome
  builds itself. A saved state, "State 10 + ribosome" (20261228-170000-rib, kept in Docs/Ribosome with make_state.py
  and layout.json), is "State 10 (signs back)" with a sixth segment at the tunnel's end; nothing in the first five
  moves. Its left wall is laid out as the transthyretin one: a title sign, one Viewer with the four slides as a slide
  set, and the movie's box set into the wall, with its sign above. It is in the Editor's saved states; it is on no
  headset.
- Ribosome assembly, the eleventh built-in movie (TunnelRibosome on the Box and Sphere containers; Tunnel > Movie >
  Build Ribosome Assembly). The 16S rRNA is there in pieces apart, its twenty proteins, S2 to S21, swimming round it;
  they land one a step and take their places, each named and coloured by its class (red primary binders, amber
  secondary, blue tertiary), and each of the rRNA's four domains folds into its real shape as the proteins holding it
  bind. Each lands when its measured binding rate says (Talkington 2005), after those it needs on the Nomura assembly
  map as the Williamson lab draws it: body, then platform, then head. The Ribosome menu has Step (0 to 20), Speed (10
  to 100%; 50: all landed 75 s after Start) and Turn (-180 to 180°); the check row is "Proteins' names". Start goes
  through the steps by itself; Play again does it once more. Choosing it warms a container that has no heat to 20 °C,
  as Start does for other movies.
- The shapes are from the PDB (7K00, the E. coli ribosome at 2.0 Å), made by Docs/Ribosome/ribosome_meshes.py; the loose
  rRNA is drawn, not a structure, and it is one route of many. What else is simplified, and the sources, are in
  Docs/Ribosome/README.md.
- Four Viewer images of our own (Docs/Ribosome/ribosome_images.py), in this order: Jamie Williamson, The assembly map,
  Timing each protein and Many roads (renumbered 1 to 4 on 29.12.2026, Williamson first; both saved states too, "State 10 + ribosome + spike" remade from the renumbered one on 29.12.2026).
- Every headset in a session will need the build with it: a new built-in movie and new shared state (the menu's three
  sliders). Tunnel > Movie > Test Ribosome Assembly (in Play mode) passes, not connected and as host; Test
  Transthyretin, Test Piezo Channel, Test Click Reaction and Test Click DNA Labelling still pass as host. The state was
  put back in the Editor as host: six segments, all eight signs on their walls, the movie chosen in its box. Not yet
  tried in a headset.
- Fixed 28.12.2026: the proteins were drawn twice as far out as their places, floating off the rRNA, which then looked
  too small, as if a large piece were missing. Their meshes were already placed in the subunit and the movie placed them
  again; RibosomeBuilder now centres each protein mesh on its own middle (rerun Tunnel > Movie > Build Ribosome
  Assembly). The test now checks where each protein is drawn, and passes not connected; not rerun as host since. A
  recording of the whole assembly from the Editor is in the shared notes (ribosome-assembly.mp4).
- Reworked 28.12.2026 (after the user watched it): the rRNA now starts in pieces apart (each domain cut into a few pieces
  moved out and turned, the domains away from each other) and each piece closes in as the proteins that touch it in
  7K00 land, so the proteins visibly pull the RNA together; the RNA and the proteins jostle, less once in place.
  The apart shape is in Assets/Tunnel/Movie/Ribosome/Ribosome Shapes.asset (TunnelRibosomeShapes, made by Build
  Ribosome Assembly from ribosome_meshes.bin, now RIB2); the domain meshes have no blend shape any more, and each movie
  moves its own copy's vertices (about 24,000) every frame on the CPU: not yet measured on a Quest. Test Ribosome
  Assembly passes not connected and as host, with new checks (the apart RNA inside the box or sphere; each landed
  protein on its rRNA; the 5' domain closed up and the head still apart at step 5).
- Reworked 29.12.2026 (the user asked for all the proteins jostling in the box and binding by the timing on slide 3):
  all twenty proteins now swim free round the rRNA from the start, each in its own part of the box, and each lands when
  its measured binding rate says (Talkington 2005, as slide 3 has it), never before those it needs on the map; S7,
  S21 and S2, with no rate, go just before S7's first dependant and after the slowest. Start plays those times on a
  log clock, 3 s to 75 s at 50% speed, at least 0.9 s apart; Speed now sets that clock. The order changed: S4 S17 S20
  S8 S16 S15 S6 S18 S5 S7 S9 S10 S11 S19 S13 S3 S14 S12 S21 S2 (S7 earlier, S12 and S14 late). The subunit is drawn
  smaller to leave room to swim (0.0016 m a side; about 17 cm tall in the 45 cm box). Only the step is shared; the
  free proteins' swimming is each headset's own. The movie's sign in make_state.py says so, and the state was
  remade. Slides 2 and 4 still say S21, S3 and S2 (slide 2) and S2, S3, S14 and S21 (slide 4) come last, which still
  holds; S12 is now among the last too. Test Ribosome Assembly passes not connected and as host, with new checks
  (at step 0 every protein free, inside the container and clear of the rRNA, and swimming; each landed protein on its
  rRNA; the landing order follows the rates and the map); Test Spike still passes. The recording in the shared notes
  (ribosome-assembly.mp4) shows this version. Twenty more moving meshes: not yet measured on a Quest.
- Reworked 31.12.2026 (the user asked): the movie starts as slide 4 does, with the body alone, the 16S rRNA's 5' domain
  apart, all twenty proteins swimming round it. Each other domain fades in, still apart, as the first protein that holds
  it lands (a tenth of its rRNA, or riding it mostly, in 7K00): S20 brings the 3' minor domain (step 3), S8 the
  platform (step 4), S7 the head (step 10); each then closes up as its proteins bind, and fades out again if Step goes
  back before it. The menu's status says when a protein brings a domain in. Slides 2 and 4 now list S12 among the
  last to bind (slide 4's "Body and platform" no longer has S12 bound, and its loose head is the movie's apart shape;
  ribosome_images.py reads RIB2 now). The state's movie sign says "body first"; the state was remade. Test Ribosome
  Assembly passes not connected and as host, with checks on which domains are drawn at steps 0, 5, back to 3 and 20;
  Test Spike passes as host. The recording in the shared notes shows this version. No new shared state; not built.

### The SARS-CoV-2 spike and Andrew Ward (segment 7, and the twelfth built-in 3D movie; 29.12.2026.1)
- Andrew Ward's work at Scripps Research: cryo-EM of coronavirus spikes (HKU1 2016, MERS-CoV 2P 2017, SARS-CoV 2P
  2018, the Novavax spike 2020) and of the antibodies people make, and how that helped hold the spike in its first
  (prefusion) shape for the COVID-19 vaccines. Credit is as the papers have it: 2P was designed with the McLellan and
  Graham labs; the first SARS-CoV-2 spike structure (6VSB) and HexaPro (6XKL) are the McLellan lab's, the postfusion
  spike (6XRA) the Chen lab's (Docs/Spike/README.md has the table and sources). A saved state, "State 10 + ribosome +
  spike" (20261228-190000-spk, kept in Docs/Spike with make_state.py and layout.json), is "State 10 + ribosome" with a
  seventh segment at the tunnel's end; nothing in the first six moves. Its left wall is laid out as Piezo's: a title
  sign, one Viewer with the five slides as a slide set, and the movie's box set into the wall with its sign. It is in
  the Editor's saved states.
- Spike: locked or sprung, the twelfth built-in movie (TunnelSpike on the Box and Sphere containers; Tunnel > Movie >
  Build Spike). Four spikes stand on a patch of the virus's envelope, a lipid bilayer (lavender heads packed on top;
  along its cut edge both layers, heads out and cream tails meeting in the middle), their RBDs swinging up and down. Now and then a
  native one springs: its S1s drift off and fade, and S2 shoots up into the postfusion rod (blue flash, a falling
  twang). The Spike menu has Prolines (none, 2P, HexaPro; each gives fresh spikes, the prolines glowing magenta through
  them: Tunnel/Glow Through), Spikes (1 to 6; 4), Antibodies (1 to 20; 10) and Speed (10 to 100%; 50). 2P holds a spike
  25 times longer than none, HexaPro 125 times (a native spike with one RBD up springs about once a minute at room
  temperature); more RBDs up and more heat make it spring sooner. With 3, 5 or 6 spikes everything is drawn a little
  smaller (to 0.80 of the size in a sphere of six), so an antibody can reach every RBD without passing the walls. The check row lets
  antibodies in (IgG): one that meets an up RBD binds its tip and holds it up (gold flash, click); they can be grabbed
  and brought there; when a spike springs its antibodies let go. Shared: the spikes, the antibodies, the four settings
  and the count sprung; the host runs it 10 times a second, and not connected the headset does.
- The shapes are from the PDB (6XKL, 6XRA, 1IGT), made by Docs/Spike/spike_meshes.py; rates are for watching, and what
  else is simplified is in Docs/Spike/README.md.
- Five Viewer images of our own (Docs/Spike/spike_images.py): A spring-loaded spike, Seeing the spike, Two prolines, In
  the vaccines and Antibodies show the way.
- New built-in movie and new shared state, so every headset in a session needs the build that brings it.
  Tunnel > Movie > Test Spike (in Play mode) passes, not connected and as host (58 and 60 checks, box and sphere). Test
  Ribosome Assembly, Test Transthyretin, Test Piezo Channel, Test Click Reaction and Test Click DNA Labelling still
  pass, as host and not connected; not connected, Test Transthyretin ("nothing is left half faded") and Test Click DNA
  Labelling ("DNA without an alkyne takes neither copper nor a dye") each failed one check once and passed when run
  again. The saved state comes back whole in the Editor (7 segments, 31 things, its 10 signs on their walls) and its
  movie plays. Not tried in a headset.
- After the user tried 29.12.2026.1 on home-set (not yet in a build): the patch of envelope is curved as a virion is, at
  the spikes' own scale (SARS-CoV-2 is 91 ± 11 nm across to the outside of its bilayer: Ke et al., Nature 588:498, 2020,
  so a ball 455 Å in radius); it is round, the top of that ball out to 35°: in a box its rim on the floor, its top
  about 115 Å above the rim, bare floor round it; its bilayer made flat and bent onto the ball (heads now low six-sided
  domes: about 39,000 triangles in a box, 45,000 in the Sphere). The spikes stand at random places (at least 100 Å
  apart, a sixth very rarely down to 94 Å; chosen from the first spike's id so every headset agrees and a fresh set
  stands afresh; one added or taken away leaves the others), each straight out of the envelope and slowly tilting on
  its hinge by up to 15°, never toward a near neighbour and, near the patch's edge, never outward, by a clock the host
  shares. The Spike menu has a fifth slider, Turn (-180° to
  180°; 0), which turns the patch and its spikes round, as the Ribosome menu's does; it goes back to 0 when the movie
  is chosen. How small everything is drawn for each count is now measured (TunnelSpike.MeasureFit: the furthest a
  spike can stand, leaning with the curve and its tilt, at every turn, with an antibody on every up RBD) instead of a
  fixed table: drawn at 1.00, 0.81, 0.79, 0.76, 0.72 and 0.67 of full size for 1 to 6 spikes in a box (0.95 to 0.66 in
  the Sphere). Test Spike passes, not connected (68 checks) and as host (70), with new checks for the curve, the
  spacing, the fits, the tilt and the Turn slider; Test Ribosome Assembly, Test Transthyretin, Test Piezo Channel, Test
  Click Reaction and Test Click DNA Labelling still pass, as host and not connected (as host, Click Reaction once made
  no triazole in its 40 s, and not connected, Transthyretin once filled 159 of 160; both passed when run again). Not
  tried in a headset. Turn and the tilt clock are new shared state, so every headset in a session needs the build.
- Later on 29.12.2026 (not yet in a build): a bigger virus and a taller box. The envelope is now drawn for a virion
  120 nm across (a ball 600 Å in radius; Ke et al. give 91 ± 11 nm for virions from Vero E6 cells and 104 ± 13 nm from
  Calu-3 lung cells, Extended Data Fig. 2a), so the 35° patch is 344 Å from its top to its rim and 109 Å high, with
  nearly twice the membrane of before. The segment-7 box in the wall is 45 cm wide and deep and 70 cm high (it was a
  45 cm cube); the spikes are sized by the box's width, so the extra height is head room. The Spikes slider goes from 1
  to 12 (still 4 at the start), and the spikes are drawn smaller as there are more of them (measured, as before).
  A Sphere stays a ball. In the box they are drawn at 1.00, 0.85, 0.83, 0.80, 0.75, 0.69, 0.63, 0.59, 0.57, 0.54,
  0.52 and 0.50 of full size for 1 to 12 spikes (0.95 to 0.47 in the Sphere); 12 stand at least 102 Å apart at
  0.40 mm per Å, a spike about 6 cm tall. The membrane is now about 60,000 triangles in the box (45,000 in the
  Sphere); with 12 spikes and 20 antibodies the movie is about 620,000 triangles (12 × 30,000 + 20 × 9,900 + the
  membrane), against about 420,000 at the old most (6 spikes); at the start's 4 spikes and 10 antibodies, about
  280,000. Not yet measured on a headset.
- A second Ward movie, the thirteenth built-in: Spike: the spring, close up (TunnelSpring, on the Box and Sphere
  containers), in its own box in segment 7's other wall with its own sign. One spike's S2 stalk, drawn as three Cα
  tubes from residue 912 to 1146 (the end of HR1 orange, the hinge at 986-987, the central helix blue), with S1 and the
  RBDs see-through on top. Start sheds S1, and a native spike's HR1 swings up through the hinge into one long helix,
  its end (912, where the fusion peptide hangs on) ending about 180 Å above the central helix. With the two prolines
  (K986P, V987P, glowing magenta) it strains three times and falls back: the hinge cannot straighten. HexaPro adds
  four more prolines. The path is made from 6XKL and 6XRA by Docs/Spike/spring_path.py (bond lengths, angles and
  twists blended outward from the hinge, then eased so the chains keep apart and close to the axis). Its menu has
  Prolines, Spring (scrub by hand), Speed and Turn. The saved state "State 10 + ribosome + spike" now has both boxes
  (9 MR boxes; the occlusion shader takes 8, see the hand-over), so it needs the new build.
  Drawn at 2.6 mm per Å in the 45 × 70 cm box, 1.5 in a 45 cm Sphere.
- Tests (30.12.2026): Tunnel > Movie > Test Spring (in Play mode) and Test Spike pass, not connected and as host;
  Test Ribosome Assembly, Test Transthyretin and Test Piezo Channel pass both ways, Test Click Reaction and Test Click
  DNA Labelling as host (Transthyretin, not connected, again failed "nothing is left half faded" once and passed when
  run again). Test New Movie fails 10 checks that still expect the two built-in movies of 15.11.2026 (there are 13);
  that test is out of date, not the app. The spring has not been looked at in a picture or a headset yet.
- The spring close up, 31.12.2026: with 2P or HexaPro the prolines now flash (a little more than once a second, the
  balls swelling from 6 to 11 Å across, the hinge's tube flashing pale with them), so the mutation can't be missed. An
  antibody joins it, on by default and shown or hidden by a new Antibody button on the Spring menu: once S1 has gone,
  one Fab arm of the IgG (1IGT; a whole IgG would not fit at 2.6 mm per Å) comes in over 2.2 s and binds the top of
  S2, residues 984-989 of chain A, just above the hinge, and Start waits for it. Native, the spring pushes it off and
  it drifts away, fading (gone by 30% of the way); with prolines it stays on through every strain. The messages say
  so. It is drawn where an antibody that knows only the first shape would bind, not from a structure of one bound;
  where it sits was found by Docs/Spike/fab_place.py (clear of every chain through all the held frames, inside the box
  and the Sphere). The Fab is a new mesh in spike_meshes.bin (the other shapes come out byte for byte the same). The
  antibody shown and how far it has come in are shared, so every headset in a session needs this build.
- Spike: locked or sprung, 31.12.2026: an antibody that binds a spike's RBD now stays on: a spike holding an antibody
  stays in its first shape and never springs (before, it still could, and the antibody let go with S1). A pull by
  hand still takes one off.
- Tests (31.12.2026): Test Spring passes, not connected and as host, with new checks for the flashing, the antibody
  binding before the spring, pushed off native (gone by 29% of the way), staying on with 2P, inside the box and the
  Sphere, and the Antibody button. Test Spike passes not connected (and as host, run by the ribosome session), with
  a new check that a spike holding an antibody never springs. Looked at in an Editor render: the Fab sits on top of
  S2 with its tip at the flashing hinge. Not in a build yet, and not tried in a headset.
- Later on 31.12.2026: the close-up's Fab is drawn as its backbone (a tube through each chain's Cα, like S2), light
  chain pale green and heavy chain green as the other movie's IgGs, its loops' tubes 5.5 Å from the hinge region. The
  many-spike movie's IgGs have a finer surface (3.0 Å steps instead of 5.2, as transthyretin's), so their domains show:
  about 20,800 triangles each instead of 9,900 (10 by default: some 110,000 more at most, fewer at a distance, where
  their simpler versions are drawn). Their Fab tip, measured on the new surface, is about 6 Å further in. Test Spring
  and Test Spike pass again, not connected and as host; both looked at in Editor renders. Not in a build yet.
- The close-up's antibody now binds S1's RBD, 31.12.2026 (the user's request): at Start one Fab comes down onto the
  front RBD, lying down, at the epitope the many-spike movie's IgGs use. Native, HR1 swinging up pushes S1 (22 Å up)
  and the antibody off together, both fading, as it reaches S1; with 2P or HexaPro S1 and the antibody stay on, and HR1
  strains only a few Å (the first fifth of the held path, before it would meet S1) while the prolines flash. Where the
  Fab sits was found by Docs/Spike/rbd_fab_place.py (clear of every S1 and RBD atom and of S2, inside the box and the
  Sphere coming and going; the box did not need to be taller). How far S1 has gone is no longer shared on its own: it
  follows from the spring. Build Spike run; Test Spring passes every spring check, not connected and as host (the
  antibody binds 6.0 Å from the epitope; S1 and it are gone by 38-39% of the way; with 2P HR1's end moves 2.9 Å at
  most). With Build Movie Panel run, the menu's 2-slider check passes too. Looked at in Editor renders. In
  31.12.2026.2.

### Painting
- The TS Menu's Paint button places a palette and a marker:
  - the palette has a colour chooser and five colour disks;
  - its modes are Paint, Pencil (straight or Bezier lines), Airbrush and Eraser, plus Clear all marks;
  - the marker's diameter sets the size of its marks.
- Marks go on the tunnel walls and arch, shared with every player and with players who join later.
- The palette snaps flat onto a wall.
- Double-clicking the holder calls the marker back from anywhere.
- Close palette, beside the palette's title, takes that palette and its marker away for everyone (30.11.2026.3);
  each press of Paint on the TS Menu places another palette, and before this only the eraser removed one.
- The marker's grip lights up while it's marking.
- The airbrush sprays from up to 30 cm away: wider and fainter the farther it is.
- The virtual marker follows the hand every frame instead of in physics steps (09.11.2026.3).
- Real marker (10.11.2026.1; first tried 09.11.2026.3–.4 on a whiteboard found by a QR code): the palette's Real
  marker button tracks a physical marker by its blue cap through the passthrough camera.
  - Its colour and diameter are learned with the marker held sideways against white (the cap is 1.5 in long).
  - The surface is set by touching the cap's tip to three spots, each held still for 4 s until a beep and a dot.
  - The canvas is a white panel with a dark lettered box on each corner, outlined dark; with no marks, a tunnel wall
    lying on the touched surface (that paint is shared).
  - The tip is the cap's end away from the hand holding it. A disk at the tip shows the brush's colour and size;
    pinching it with the other hand and moving away or back sizes the brush.
  - Copy to wall puts the panel's painting (see-through where unpainted) on the tunnel wall in view, for everyone;
    its corners size and turn it.

- AR marker cube (11.11.2026.2, tracking test; the real-marker code is left in place, unused): the palette's AR
  marker cube row places, for everyone, a 60 mm wireframe cube on a printed 60 mm artoolkitX marker
  (Printables/TheTunnel-AR-marker-60mm-id1.pdf). Every headset tracks it with both passthrough cameras (artoolkitX
  stereo) and shares its sightings; the host publishes the best, each headset draws its own pose (green) or the
  shared one (blue). Log and snapshots in files/ARMarker on the headset.

### Viewer
- A Viewer hung on a see-through tunnel wall shows its picture (19.11.2026.2: the wall used to be drawn over it).
- Shared panel for images, videos and spatial (stereo) photos and videos. Quest stereo captures and screenshots are
  recognized as spatial.
- Look-around images (31.12.2026.1): a turntable series of pictures in one .lookaround file in
  Spatial Images, shown so each eye sees the thing from where it is (the ViewerLookAround shader picks each eye's
  picture from its own position: depth, and two people each see their own view; nothing about it is shared but the
  image). Over an arc it hangs flat; all the way round, the Viewer stands free with only its content showing and the
  picture turns to face each person on their own headset. Test images from the Mycoplasma movie: "Mycoplasma
  look-around 90" (61 pictures, 1.5° apart, 36 MB) and "Mycoplasma look-around 360" (120 pictures, 3° apart, 72 MB;
  the movie cuts the membrane and spills the DNA as it turns, so walking round it plays that). ASTC 6x6 with mipmaps.
  Made by Docs/LookAround/make_frames.py and Tunnel > Viewer > Make Look-around Image (README there). Tunnel >
  Viewer > Test Look-around (in Play mode) checks the picture sums, opens both, and renders them from several places:
  passes not connected and as host. Not yet seen in a headset: the depth, whether it looks round, and the frame rate.
- Look-around images slide between pictures instead of fading (31.12.2026.2; the user saw a jump as they moved). Each
  picture is now made at its exact angle (make_frames.py blends the two nearest movie frames along their optical flow,
  so the steps are even), and the file carries a motion map per picture (Docs/LookAround/add_flows.py: 256 x 256,
  where each part goes in the next picture and the one before). Between two pictures the shader moves both part of the
  way along those maps, then fades, so each molecule shows once instead of twice. New files: "Mycoplasma look-around
  90" (52 MB) and "360" (102 MB); the old ones are kept as "... (fade only)" to compare. Test Look-around renders from
  halfway between two pictures: sliding is 1.75 times as sharp as fading (Docs/LookAround/halfway slid vs faded.png);
  passes not connected and as host. Older builds can't read the new files (version 2).
- Lists the media built into the app and the headset's own captures by date, with < and > to step through them.
- Save, Delete and Rename.
- Video controls, including seeking, kept in step for every player.
- Copy an address from the browser and paste it into the Viewer. For a web page, the Viewer finds the page's main
  image or video.
- Images with transparency show what's behind them (cells, DNA, E. coli and viruses images included).
- Content only (10.11.2026.2): a button on the bar's top row hides the frame, menus, keyboard, video controls and
  backdrop for everyone, leaving just the media in place; a small button at the media's lower right corner brings them
  back. Kept when the media changes; video keeps playing. The panel can't be moved or resized until the frame is back.
- The dark backdrop no longer covers videos and opaque images (it had since the transparency change); it shows only
  for an empty screen, loading or errors.
- Microphone:
  - an indicator shows whether the mic is being recorded;
  - Mic to recording frees the mic from voice chat, so Quest recordings capture your voice;
  - other players' voices play at their heads and are recorded too.
- Videos from the asset repository (TheTunnelAsset video/, each with a .meta.json sidecar) are in every headset's
  Videos list with no build. 23.11.2026: three cellPACK videos added (HIV ingredient list, B cell, a cellPACK cell at
  2880×2160, 18 Mbit/s); they play in the Viewer on the Quest 3S. Since 24.11.2026.1 the same three are also built in
  (StreamingAssets/Viewer/Videos, named with their catalog titles so each is listed once and plays without the
  network); the APK grew from 418 MB to 541 MB. Installed on the Quest 3s …X0DTC and …BMQ and the Quest 3S …4041K and launch-tested (starts, reads the
  asset catalog); playing the built-in copies not yet tried.
- Mycoplasma turning in a box (24.12.2026, Spatial Videos, built in from 25.12.2026.1): the cellPACK Mycoplasma
  movie's 360 degree turn made into stereo, with each eye a frame 6 degrees of turn apart, and the cell set in a box
  like the MR box (slate walls, metal edge rods, the window at the panel's surface). The first version, with a
  rendered tunnel wall round the window, worked well on home-set. Now "Mycoplasma turning in a box_alpha":
  see-through round the box, so the real tunnel wall behind the Viewer shows there. 3840x2304 HEVC (side-by-side
  picture plus a see-through strip), 16 s, 85 MB at 43 Mbit/s (adds that to the APK). Remake with
  Docs/MycoplasmaStereo/make.sh (see its README for the method and limits).
- See-through videos (24.12.2026, in 25.12.2026.1): a video named "_alpha" keeps a grey picture of its
  see-through parts in the bottom sixth of each frame, and the Viewer (ViewerLibrary.HasAlphaMatte, the ViewerScreen
  shader's _AlphaMatte) shows what's behind it there and sizes the panel to the picture alone. Tried in the Editor's
  Viewer (the Tunnel wall shows round the box); not yet in a headset.

### Browser
- Shared web browser panels.
- Content only (11.11.2026.2): hides the frame, address bar and keyboard for everyone; a small button brings them back.
- Videos on a shared page play together on every headset (play, pause, seek, speed; late joiners catch up), except
  inside another site's embedded player or DRM video; a Loop button repeats them for everyone (11.11.2026.2).
- Close, Unsnap/Snap, copy, bookmarks, a shared search bar and address bar, and on-panel keyboards.
- Menus and keyboards can be moved.
- Read QR code (01.12.2026.2): a button on the bar's top row, between Loop and Copy. The
  player presses it and looks at a QR code on paper or a phone; the headset reads it with both passthrough cameras
  (the floor QR's camera path and ZXing decoder, AR marker tracking paused meanwhile) for up to 20 s, with "Looking
  for a QR code..." above the bar and the button turned into Cancel QR. An http/https address (or a bare one such as
  rcsb.org/structure/1HSG, given https://) opens for everyone through the shared navigation; anything else is shown
  and not opened. Logs: [QR] browser. Editor test (Tunnel > Browser > Test Read QR code, Play mode, with a pretend
  code) passes not connected and hosting. On the Quest 3 …BMQ in 01.12.2026.2 the user ran it and the button works.
  Not yet tried: the page opening for a second player, and the AR marker resuming after a scan.
  A code's page used to go on top of the pages before it (Back went to the previous code's). Since 02.12.2026.1 it replaces them on every headset: once it has loaded, the browser's earlier pages are forgotten (WebView
  ClearHistory, logged as [BrowserSync] ... forgetting the pages before it). Pages opened another way (address bar,
  saved pages, links) keep their history; the Saved pages list is unchanged. Editor test passes not connected and
  hosting; the forgetting itself only happens on the headset.

## In progress

| Item | State |
|---|---|
| Real marker on a panel or tunnel wall | First headset test of the new design (10.11.2026.1 on 4004X): the points and the disk were nowhere near the cap, and the corner marks weren't found; the headset's log was lost. 10.11.2026.2 adds a step that aligns the camera image with the tracked hand holding the marker (which way the image is read, and the cap's distance), and saves a log and annotated camera snapshots on the headset (files/RealMarker). Next: install, test, pull the folder and fix. |
| AR marker cube | Works on one headset (11.11.2026.3, on both 340YC Quest 3S): artoolkitX finds the marker with both cameras (about 93% of sightings), the outline sits on the printed marker in both camera images, and the cube sits on the marker in the user's view. Not yet tried: two headsets in one session (shared pose, handoff when a player looks away). |
| Browser content only, shared video, Loop | Built (11.11.2026.2), not yet tried on a headset. Next: two players, a direct .mp4 and YouTube; listen for echo between headsets in one room. |
| AR canvas | Two-player test of 12.11.2026.2: both cameras tracked; the canvas jittered. 12.11.2026.3 locks it: once the panel is found, the host settles the canvas on a robust average of the first good sightings (about 1 s), shares it, and every headset stops tracking; the palette button then reads Re-find canvas. The canvas is drawn 2 mm in front of the real panel (canvasLift) so the panel doesn't hide the painting. Tested in the Editor; next: headset test. Two-player test of 13.11.2026.1: the player saw the canvas outline partly hidden, and host and player disagreed on the marker. Causes: a sighting made before hosting (on the app's own clock) looked 23 minutes in the future once the session's clock took over, so the shared pose froze for 6 minutes; the shared source flipped back and forth (a joining headset's sightings arrived ~250 ms old against a 200 ms limit), restarting the lock each time (58 s); the canvas sat ~2° tilted, so its far side sank 1–2.5 cm into the real panel and real-depth occlusion hid it. 13.11.2026.2: sightings from another clock are dropped; joining headsets stamp sightings on the host's clock; a source is replaced only when another's is clearly newer, and kept at least 0.5 s; each headset's sightings are gathered separately for the lock; a canvas within 3° of level or upright is made exactly so (canvasLevelWithin, 0 turns it off); real surfaces within a few cm of the canvas no longer hide it (a hand 4 cm above still does). Editor test: Tunnel > Paint > Test AR Two-Player Fixes. 13.11.2026.2 and .3 crashed at start on every headset (sharedassets0.assets corrupted: a texture was added mid-build, and the next incremental build reused the damaged data); 13.11.2026.4, built with a clean build cache, starts normally. Next: two-player headset test. |
| Copy to wall | One-headset test of 12.11.2026.4: painting on the locked AR canvas works well (the real panel's surface helps); the copy floated where the gaze missed a wall, and Clear all marks wiped it. 12.11.2026.5: the copy lands flat on the placed tunnel's wall (looked at, else nearest; eye height; off the palette); Clear all marks no longer clears copies; under each copy a bar with Save to Viewer (every headset saves 'painting yyyy-MM-dd HH-mm', transparent where unpainted, to the Viewer's Images) and Content only (a small Frame button brings the frame back). 13.11.2026.1: marks drawn with the pencil and not yet finished are finished before copying, and touching a colour disk finishes a pencil line in its own colour (the copy left out unfinished lines); Save to Viewer keeps see-through paint's transparency right. Editor test (Tunnel > Paint > Test Copy to Wall Matches the Canvas) passes. Next: headset. |
| Splat-box | Built (13.11.2026.1): tested in the Editor, not connected (placing, even scaling, mixed reality, setting into a wall, unsnapping, the menu). Next: headset (colours, frame rate with 250k triangles on Quest 3S, grabbing and scaling by hand, the menu by ray and poke) and two players (same splat, size and pose; late joiner). The source model is mostly room around the figure, so Goodsell is small in the box. |
| Spawn nozzle | Built and passing its Editor test, not connected (14.11.2026.3; 14.11.2026.2 crashed at start, sharedassets0 corrupted by an incremental build after the new assets; .3 is a clean build and starts normally). Next: headset (grip, aiming, attaching and pulling off by hand and ray, the menu, frame rate during a full spray on Quest 3S) and two players (attached molecule riding on the nozzle for both, shared count and status, a client spraying and stopping, a late joiner). |
| Signage | Built and passing its Editor test, not connected (14.11.2026.4). Next: headset (grab, scale and snap to the wall by hand and ray; menu and keyboard by poke and ray; how legible the letters are at 1–3 m; the Edit button's size; the sliders' dark fill) and two players (typing and styling from a client, Save / Place / Delete from a client storing on the host, wall pose, late joiner). |
| Seeing the same things (lasers and menus) | Since 27.11.2026.2 every player sees the others' lasers: a line in the player's colour from their hand or controller to what it points at, curved as theirs is, with a dot where it touches a button, menu or thing; when they pinch it turns brighter and thicker (PlayerLaser on the networked player, put there by Tunnel > Players > Add Shared Lasers; the lines aren't part of the avatar, so they show for players in the same room too). And the menus that were each headset's own are shared: a sign's menu opens and closes for everyone, with the same colour tab, keyboard and font-list scroll; a splat-box's menu and the spawn nozzle's menu sit in one place, facing whoever last used them, and Hide menu works for everyone; the New movie menu opens for everyone and everything set on it, the name as it is typed included, is shared live. Editor tests: hosting, the player's own two lasers are shared and another headset's drawing of them (line, curve, dot, off again) works; the Signage, Spawn nozzle and Antibody action tests pass; the New movie test passes apart from its three Magnification slider checks, which read the scene's own Molecules list instead of the test's (old, nothing here touched them); hosting, a sign's menu opens and closes for everyone. Not yet tried with two players or on a headset. Not shared: the teleport aim line, a splat-box's download progress, the nozzle cup's ready ring, and the movie menu's Save starting state keyboard (saves are each headset's own). |
| Co-location (floor QR) | Two-player test: after aligning to the floor QR, the joining headset's AR-marker sighting sat 23–24 cm (briefly 30 cm) from the host's. 12.11.2026.4: the floor QR is read by both cameras through the AR marker's verified camera path (corner squares refined, floor height measured from the code; Editor: under 1 mm and 0.05°), and whenever a joining player and the host both see the AR marker held still, the player's view glides onto the host's (Editor: a 24 cm / 3° error corrected to within 3 mm). Next: two-player headset test. 13.11.2026.1 test: the floor QR left the player ~5 cm off; the marker alignment then corrected 29 mm and 7 mm, leaving under 1 cm. But it ran only because the canvas took a minute to lock: tracking stopped at the lock, so normally it never would. 13.11.2026.2: with other players present, tracking stays on for up to 15 s after the lock until each player's room is lined up with the host's by the marker; the logs say whether alignment ran, each correction and the totals. |
| Headset checks still owed | SARS-CoV-2 in the 3D movie (09.11.2026.1); the movie panel's placement on the wall beside a mixed reality box; transparent Viewer images (09.11.2026.2); Viewer Content only with two players and the backdrop fix (10.11.2026.2); the virtual marker following the hand instantly (09.11.2026.3). |
| Antibody action, Clear contents, eraser | Built and passing its Editor test, not connected (14.11.2026.5). Next: headset (the menu's bar by hand and ray, its wall snap; the eraser in the hand, haptics and sound; the green shift on each virus) and two players (bindings, releases and colour the same for both; Play again's countdown and restore from a client; menu position shared while carried; a client erasing something another player holds; late joiner). |
| Molecule categories, EGFR, EGFR ligand, Ligand binding | 15.11.2026.1 on a headset: the user saw no binding (no log). Fixed after it (capture sphere on the pocket's mouth, Start warms a container with no heat, a movie can be changed after it has played); Editor runs now bind within seconds at x10–x20 with the default 10 Å. Next: headset (Ligand binding at x10 and x20 with ~15 ligands: a binding within half a minute, the glide down the channel, Cys775, the light blue; the [Movie] reports in adb logcat; grabbing EGFR at x1 and the ligand's 2 cm grab collider; frame rate with many 42k-triangle ligands on Quest 3S) and two players (movie choice, capture radius, bindings, colour and Cys775 the same for both; late joiner). |
| Magnification x20, New movie menu, movies as data | Built and passing their Editor tests, not connected (15.11.2026.2, runs on both Quest 3s). 15.11.2026.3: each movie has its own magnification (Ligand binding x20, Antibody action x1), choosing one sets the Molecules list to it, and Match size; passing their Editor tests, not yet launch-tested. Next: headset (choosing Ligand binding turning the list to x20; the yellow size note and Match size on molecules placed at another size; the Magnification slider's stops by ray and poke; molecules at x20, about 25 cm for EGFR; New movie... and the New movie menu: its place beside the movie menu, the keyboard for the name, ◄ ►, the swatches, Create filling the box, Delete's second tap; the picker stopping a playing movie) and two players (a client creating and deleting a movie, the list the same for both, the host keeping it after a restart; late joiner). |
| New figure (a little person on the left stick) | 21.11.2026.1 on a Quest 3: looks right in passthrough. Since then the face is a high-resolution face scan of the same person (24k triangles, its own 2048 texture FigureFace.png), set into the front of the head and weighted to the head and neck bones; the old face is pushed behind it and the front of the neck slimmed so the collar stays clear in walk, run and jump poses (Editor renders). 21.11.2026.3 on the Quest 3: the face looked bigger than the head behind it, like a mask. Since then the old head above the neck is replaced by a smooth new skull as wide as the face (its own 512 texture FigureSkull.png, painted from the scan's skin and hair colours, fading to grainy grey-brown hair), and the figure wears black-rimmed semi-round glasses (their own black material Glasses, on the head bone). 21.11.2026.4 on the Quest 3: the glasses sat too high. Since then they are 13 mm lower with the bridge on the nose and tilted 10° so the arms rise to ear height, and the arms are new straight tubes that bend down behind the ears; 21.11.2026.5 on the Quest 3: the glasses look right. A 3D model of a real person made from a phone video with open-source tools only (COLMAP camera poses, carving from the person's outlines, MediaPipe for the joints; work files and scripts in ~/tunnel/figure-work and ~/tunnel/rig-tools, outside the repo), rigged in Blender to Quaternius's CC0 animation skeleton and exported to Assets/Tunnel/Figure/Model. Tunnel > Figure > Build Figure makes the 30 cm prefab, its animator (idle, walk, jog, sprint, jump, fall, land) and the TS Menu's New figure button (now under Content). Editor test, not connected: New figure in SampleScene puts the figure in front of the presser; it walks, runs, jumps, lands and steps up a 4 cm ledge, with its feet on the ground. Rough edges: the right foot hangs a little higher than the left, and there's a dark band at the waist. Next: headset (stick and X on a real controller, walking on Space Setup floors and tables, picking up and two-hand scaling, frame rate with 55k triangles on Quest 3S) and two players (the driver's motion and animation seen by the other, ownership moving with a grab, late joiner). Since 22.11.2026.3, the tunnel's walls and arch and the Containers' walls stop it: it slides along a wall it walks into, a box it is put into keeps it in (a mixed reality box's glass front too, and there the tunnel's walls don't touch it), it is pushed out of a wall it is put down across, and its head stops at a box's lid when it jumps; Editor test in Play mode (a 0.6 × 0.5 × 0.6 m box in SampleScene): it stops 4 cm (its body radius) from every wall, inside and out. Not yet on a headset. |
| Figure moves: high jump and broad jump (Muybridge, voice) | Since 03.12.2026.2: the standing broad jump, from Muybridge's Plate 31 (Docs/Reference/MuybridgeBroadJump.jpg): say "figure broad jump" and the figure stands tall with its arms up, swings them down and back into a crouch, flies out stretched in one slanting line, draws its knees up, lands in a deep squat, steps out and stands again as in the first photograph, arms up, before easing back to its own stance; about 3.6 s, 1.9 of its heights forward, no bar (Assets/Tunnel/Figure/Motions/BroadJump.asset: 15 key poses; it also answers to "board jump" and "brought jump", likely mishearings). The TS Menu's Figure high jump button is gone: New figure now also opens a Figure moves list beside the menu (for everyone, like the other lists) with High jump, Broad jump and Close, one button per FigureMotion in the Motions folder, so the moves work with the microphone off; its top line says what to say, or that the headset's microphone is off (the recognizer's error 9) and to turn it on in the headset's privacy settings, or that there is no figure yet (FigureMoveMenu). Editor test, renamed Tunnel > Figure > Test Moves (Play mode, SampleScene): both moves by voice and by their list buttons, the list opening with New figure, its microphone-off line and Close; passes not connected and hosting. In 03.12.2026.1, the high jump: On the Quest 3 …X0DTC, not connected: TS Menu > Figure high jump and the spoken "figure high jump" both start the jump (Meta's on-device recognizer, com.oculus.systemintelligence, heard it each time, as a partial result); with the headset's microphone switched off in its privacy settings the recognizer answers error 9 (no permission) every 10 s and only the button works. Not yet tried: two players (the jump seen by both, a guest saying it), voice with voice chat in a session, Quest 3S frame rate. Editor tests pass, not connected and hosting. Say "figure high jump" (or press TS Menu > Figure high jump, under New figure) and the figure you drive, or the one nearest you, runs up, scissors over a bar that appears in front of it, turns half round in the air, lands, crouches and stands up facing back the way it came, about 2.2 s; everyone sees the same jump, whoever asked. The key poses come from Eadweard Muybridge's high-jump plates (side and three-quarter views, 1880s, public domain; the book spread is in Docs/Reference/MuybridgeHighJump.jpg): four run-up poses, the eleven numbered photographs and one in-between for the trailing leg over the bar, as joint angles in degrees with the hips' height, distance and turn, in Assets/Tunnel/Figure/Motions/HighJump.asset (a FigureMotion: edit it in the Inspector, even in Play mode; the conventions are in FigureMotion.cs). FigureMotionPlayer (a NetworkBehaviour on the figure) lays the move over the figure's own animation each frame and eases between poses on smooth curves; the host starts it for everyone through an RPC; the figure stays put while its body travels and is moved to the landing spot by its driver at the end (other headsets keep the body there until the network brings the figure); the stick waits during the jump, picking it up stops it, a wall ahead shortens it. The bar's height (0.56 of the figure's) was lowered from the photo reading so the tucked trailing foot clears it. Voice (FigureVoice): Android's on-device SpeechRecognizer only (createOnDeviceSpeechRecognizer), no package, account or key, nothing leaves the headset; it listens only while a figure is in the tunnel and asks for the microphone permission if voice chat hasn't. Whether the Quest has an on-device recognizer at all is unknown (likely not): the log says "[Voice] can't listen: no on-device speech recognizer" if so, and the menu button still works. Built by Tunnel > Figure > Add Moves (also run by Build Figure). For the build: new assets (a material, the motion) and a new NetworkBehaviour on the figure, so a clean build and the same build on every headset. Next, on a headset: whether [Voice] listens at all, and with voice chat holding the microphone in a session; how it looks at 30 cm and bigger; a second player seeing the jump and the landing (the non-driver's hold has no Editor test); frame rate on Quest 3S. Logs: adb logcat | grep -E "\[Figure\]|\[Voice\]". On the Quest 3 …BMQ in 03.12.2026.2 (microphone off) the user ran the broad jump from New figure > Figure moves list: it works. Voice failed on …BMQ for both jumps, with the microphone on, and the headset beeped constantly. From its log: Meta's on-device recognizer (com.oculus.systemintelligence OnDeviceRecognitionService) ends every session after a fixed 5.1 s whatever is said, and plays a sound each time a session starts and stops, so FigureVoice restarting it about every 5.7 s makes the beeping, and a command spoken across a restart is cut in two. In about 4 minutes, only 4 of 73 sessions heard any words (7 to 22 letters), none of them a command. FigureVoice doesn't log words that aren't a command, so what it heard is unknown. Voice worked once on …X0DTC, probably by catching a whole window. Since 03.12.2026.3 FigureVoice listens silently and all the time with Vosk 0.3.47 (Assets/Plugins/Android: vosk-android-0.3.47.aar, jna-5.13.0.aar, Apache 2.0) and its small English model (vosk-model-small-en-us-0.15, in StreamingAssets/Vosk/en-us with a uuid file; copied out of the app to its files folder the first time, logged as [Voice] speech model ready). It listens only for a grammar made from the moves' phrases ("figure high jump", "figure broad jump" and the other two-word forms, plus [unk] for other talk), so nothing beeps, there are no 5-second windows, and nothing leaves the headset. Every result that isn't a command is logged ([Voice] heard "…" (not a command)). The microphone is shown as off when Android silences the recording (AudioRecordingConfiguration.isClientSilenced, checked every 2 s); whether the privacy switch sets that is not yet known. Editor test: passes, with checks of the grammar and of reading Vosk's results. Not yet tried on a headset: hearing the commands, the first model copy's time, and listening while voice chat also uses the microphone. On the Quest 3 …BMQ in 03.12.2026.3 the user says the voice commands work (log not read: the headset was unplugged). On yellow-dots (…8300NP) in 03.12.2026.3: with the microphone switched off in privacy settings the Figure moves list said so; switched on, "figure high jump" and "figure broad jump" worked (log: model copied and ready in 0.8 s, other talk heard as "high", "jump"). But the app crashed about a second after the listener stopped, both when the figure was removed (SIGABRT, Kaldi assertion in Recognizer.getResult) and when the app went to the background (SIGSEGV): Vosk's SpeechService.shutdown() only releases the microphone, and its listening thread went on using the recognizer we had just closed. Since 04.12.2026.1 stopping calls SpeechService.stop() first, which ends that thread and waits for it, and anything the engine sends after a stop is ignored. On yellow-dots in 04.12.2026.1 the user says removing the figure no longer crashes the app. |
| Frame rate on the right palm | Since 04.12.2026.2 the panel over the right palm (where the host's Gravity button is) shows for everyone, with the Gravity button for the host only, and under it the headset's frame rate: frames per second over the last half second against the display's rate ("72 fps of 72", green when it keeps up, yellow below 95%, red below 80%) and the slowest frame in that time. Every 10 s the same goes to the log as [FPS] (average, lowest half second, slowest frame), to compare activities afterwards with adb logcat; time with the headset off doesn't count. Made by code at start (FrameRateReadout.AddTo from HostGravityButton), so the scene is unchanged. Editor: the line shows under the button at a matching size and the log lines come every 10 s. On the Quest 3S "magenta" in 04.12.2026.2, at the start with nothing running ([FPS] in the log): 63 fps over the first 10 s while loading (one half second at 4 fps, one frame of 528 ms), then 72.0 and 71.9 of 72 (slowest frame 14 and 28 ms). On 04.12.2026 the user read the palm in the tunnel restored from State 8: 20 to 30 fps depending on where they looked; with most things deleted and only the tunnel, 60 to 70. State 8 restored in the Editor holds about 2.2 million triangles when everything is in view, almost all molecules: the 26 EGFR ligand toys of the Ligand binding box at 42,240 each (1.1 million, for a molecule 6 cm across), 19 antibodies at 19,000 (361,000), the Goodsell portrait splat (253,000), 19 EGFR at 8,400 (160,000), Zika and TBSV (235,000), the figure (54,000); the tunnel is 2,500. The toys have no detail levels, so a small or distant molecule draws every triangle. No shadow pass (the light casts none). Unity 6 can add detail levels to a mesh (MeshLodUtility.GenerateMeshLods, chosen by screen size): tried on copies, the ligand's 7,680-triangle part gets 3,838 / 1,920 / 960 / 512 / ... and an antibody part 6,656 / 3,456 / 1,790 / .... Since 04.12.2026.3 the molecules have them: Tunnel > Molecules > Add Detail Levels (MoleculeDetailLevels) added up to 8 simpler versions to the 46 molecule meshes over 2,000 triangles that toys draw (1.76 million triangles in full, 9,356 at their simplest), and 2PLV's OBJ surface through its importer; meshes a collider uses, the splats and the figure are left as they were, and reading a mesh's triangles still gives the full model. The Molecule Library adds them to toys it makes. Editor, State 8 from the start of the tunnel: 2.24 million triangles drawn in full detail, 457,000 with detail levels; the ligand box from 0.46 m looks the same either way; the molecule library test passes. Molecules from the repository (built in the headset) have none. On yellow-dots in 04.12.2026.3 with State 8 ([FPS] and Meta's VrApi lines, 15:30-15:38): mostly 36 to 50 fps (was 20 to 30 before), up to 55 in places; then about 69 of 72 after things were deleted. While slow, the GPU took 15 to 20 ms a frame (App=, over the 13.9 ms a 72 Hz frame allows) and was busy 92% of the time at GPU level 2 (456 MHz); with only the tunnel, about 7 to 8 ms. So State 8 is still GPU-bound after the detail levels. The GPU clock stays low because the app never asks for more: OpenXR's XR Performance Settings feature (XR_EXT_performance_settings) is off for Android. What else costs GPU time is not yet known per thing; candidates are the Goodsell splat (253,000 triangles of overlapping see-through patches) and the mixed reality box windows. Since 04.12.2026.4: the app asks the headset for sustained high processor and graphics speeds (OpenXR XR Performance Settings, now on for Android; asked from FrameRateReadout once the session is up and again after the background, logged as [FPS] asked the headset ...), and logs the headset's heat and frame warnings; and each [FPS] line ends with what was in view at least a third of those 10 s, by kind, with how many at once and the share of the time, and the triangles in view at full detail (ViewInventory, from Renderer.isVisible twice a second; about 0.25 ms a sample). In the Editor the Scene view counts too, so everything shows as in view. Not yet tried on a headset. Measured 16.12.2026 on yellow-dots: in 15.12.2026.3 the speed request leaves the processor at level 3 (2208 MHz) and the graphics chip at level 2, whose clock rises by itself under load (456 to 640 MHz), so the speed request changes little. With Chiral separation playing out of view in an empty tunnel it ran at 55 to 59 fps: the graphics chip needed 8.5 ms a frame but the Unity main thread was busy 92% of the time, almost all of it the assembly movie's magnets (PentamerAssembly.ApplyMagnets: 100 pairs of charges for each pair of nearby pentamers, each with its own physics call). Since 16.12.2026.1: the magnets work out where each pentamer's charges are once a physics step, each pair of pentamers once for both, and give each pentamer one push and one twist (the same motion), and [FPS] lines end with "assembly movie X ms a physics step"; on the headset 0.75 to 0.83 ms with 30 pentamers, and the empty tunnel 72 of 72. Fixed foveated rendering is on (OpenXR Foveated Rendering, SRP Foveation API, no eye tracking; FrameRateReadout sets Meta's medium level, logged as [FPS] fixed foveated rendering at level 0.5, VrApi Fov=2), and the real-depth occlusion pass is foveated like URP's own. State 8 on yellow-dots: 27.6 fps in 15.12.2026.3 (graphics chip 19.2 ms a frame), 34.5 fps in 16.12.2026.1 (17.2 ms), with more in view and a Chiral separation box playing too. Frames still take about 29 ms there against 17 ms of graphics: the main thread (antibody and ligand movies, molecule physics, other scripts) is now the limit; finding which needs a development build with the profiler. Notes and logs: the side-session notes folder (frame-rate-findings.md). |
| Saved states | Built in 22.11.2026.1; sharing through the asset repository built in 22.11.2026.2. On the two Quest 3s in 22.11.2026.2, each with a token: …X0DTC saved a state (an MR box in the wall holding TBSV, a membrane and the figure, a loose TBSV, a browser panel) and uploaded it; …BMQ uploaded a save it had made before it had a token, as soon as it got one; …BMQ restored …X0DTC's save and it worked. Not yet tried: Delete from the repository, a restore with a few dozen things or a lot of paint (and how long it takes on Quest 3S), and two players (a client saving and restoring through the host, everything appearing for both, a late joiner). Each headset numbers its own saves, so two can both be called State 1. On 28 Nov a painting seemed to lose everything drawn after an erase: the shared State 5 and State 6 end with the eraser strokes. On 30 Nov the Quest 3 "yellow-dots" (…8300NP, 27.11.2026.2) restored State 6, then painted, airbrushed, erased and painted again, and its State 7 holds all of it in order (Paint, Airbrush, Erase, Paint, Airbrush, Erase, Paint), so saving keeps what is drawn after an erase. State 7 stayed on that headset, which has no GitHub token. The 28 Nov strokes were most likely in a later save that stayed on the host, or never reached it. Restoring State 7 on yellow-dots alone brought back only a little of its painting, though the Editor puts all of it back (checked against a picture drawn straight from the saved strokes). A restore drew about 2,000 small batches a frame on the canvas (live painting draws one to three); since 30.11.2026.1 a stroke's stamps of one kind are drawn as one mesh, and a restore puts a stroke's saved batches back as fewer, at most 4,000 stamps or 60 batches a frame (State 7: 13,309 saved batches as 2,350, over 42 frames), with the same picture to within 1/255 in the Editor. The saved states test (now comparing paint by strokes, stamps and a checksum, not batches) and the Copy to wall test pass. Not yet tried on a headset. On yellow-dots 30.11.2026.1 still lost most of State 7's solid paint (the airbrush came back; the headset photo showed none of the lettering), so the batching wasn't it. Solid paint is the only kind drawn through the stencil, which is cleared at each end of a stroke, and a restore cleared it many times a frame where live painting clears it at most once. Since 30.11.2026.2 a canvas draws at most one end of a stroke a frame, the last thing it draws (State 7: about 120 frames); same picture in the Editor; the saved states and Copy to wall tests pass (Copy to wall now draws everything waiting before comparing). With a file paint-debug.txt in the app's storage, each restored canvas is saved as a picture in Paint debug/, and "batched" in the file brings back the old drawing, to compare on a headset. On yellow-dots in 30.11.2026.2 State 7's canvas, copied off the headset as a picture, has the whole painting (the same as the picture drawn from the saved strokes, but for the airbrush's random grain): fixed. |
| Atorvastatin orbitals | Built and passing its Editor test, not connected and hosting (1.12.2026, branch tunnel-asset-catalog; not yet in a build). Next: headset (frame rate on Quest 3 and 3S with the molecule filling the view and with your head inside it; how long a new orbital takes to appear; the colours and see-through look in passthrough and inside a mixed reality box; the sliders' 234 stops by ray and poke; turning the molecule by hand and by ray; carrying the orbital menu by its bar and laying it on a wall) and two players (orbital, level, turn and the menu's place the same for both; late joiner). Compare with the Mol* demo side by side. |
| Grab diagnostics | Every grab and release is logged (since 08.11.2026.1), to track down grabs that don't take. Still on. |
| Teleport along the tunnel | A Teleport check button under the Laser button over the left palm (Tunnel > Teleport > Add Teleport Button puts it in SampleScene). While it's on, a hand or controller pointed at a tunnel segment's floor shows a cyan line and ring where you'd land, and a pinch (or trigger or grip) takes you there through the XR Origin's Teleportation provider, still facing the same way; pointing at a toy, a panel or a wall, or holding something, does what it always did. Editor test in Play mode: the floor counts, a wall doesn't, the player lands on the spot. Built in 23.11.2026.1; works on the Quest 3 in 23.11.2026.1, and on ArtDev. On another headset in 23.11.2026.1 a teleport dropped the view so the tunnel sat about 1.5 m above the floor (the Teleportation provider also set the rig's height); since 23.11.2026.2 a teleport slides the rig along the floor only and logs the rig and head height before and after. 23.11.2026.2 on that headset (Quest 3 2G0YC1ZF8300NP): teleport keeps the height. That headset's tunnel floor sat 1.2 m below the real floor from the start (no Space Setup floor, so TunnelFloorAnchor never moved it); since 23.11.2026.3 the tunnel stands on the headset's own tracked floor when no Space Setup floor arrives within 5 s (logged as [Floor]), but only for a rig tracking from the floor, and this rig tracks from the head (Device), so it doesn't apply: a headset needs Space Setup in the room. On the Quest 3S 3497C10HC4041K (no Space Setup, tunnel too low) after running Space Setup in 23.11.2026.3: [Floor] stands on the Space Setup floor, the tunnel meets the real floor, and teleport works. Three players lined up with the room (24.11.2026.1): when one teleported, the tunnel moved against the others' real bodies (their avatars are hidden for aligned players, so the teleporter saw the real people next to them); wanted: the tunnel and the others stay put, and the teleporter sees them fall behind. Since 25.11.2026.1 (built, signed) each headset keeps how far its player has teleported (TunnelTeleport.offset, shared through CoLocation): the QR code and AR marker are measured without it, so a teleport never moves anyone's room alignment or the shared marker, and two aligned players at different places in the tunnel (more than 0.3 m apart in teleport) see each other's avatars ([Teleport] player N's avatar shown/hidden). Editor test: the offset is kept and reaches the host's list. Decided after that test: teleport is meant for one person in the tunnel, and players lined up with the room by the QR code teleport together. Since 25.11.2026.2 a teleport by an aligned player who has other aligned players at the same place in the tunnel goes to the host, which sends the same step to all of them (CoLocation.TeleportGroupRpc, logged as [Teleport] player N teleported … moving players …), so their real bodies stay where their places in the tunnel are; a player alone, or not aligned, still moves alone. Aligning to the QR code now puts a player at the host's place in the tunnel (takes on the host's teleport), and aligned players' avatars only show after they've been apart for 1.5 s, so a group teleport doesn't flash them. Editor test as host: alone, a teleport moves only this player; the host's relay reaches the group and moves along the floor only. Not yet tried on headsets. Once (26.11.2026) a mixed reality box set into a wall moved along with the player on a teleport instead of staying in the wall; not reproduced in the Editor (offline or hosting, the box stays in the wall) and it worked when tried again, so the cause is unknown: if it comes back, plug the headset in without closing the app and read its log. Not covered: the real-marker painting and whiteboard for players who have teleported. Since 02.12.2026.1 only the host can teleport in a session: on a guest's palm the button is greyed out and says "Teleport: host only", and a teleport that was on goes off when they join ([Teleport] a guest in a session). Not connected, it works as before. Editor: allowed not connected and hosting; a guest not tried (needs a second player). Next: controllers, several segments. |

## Builds and headsets

| Where | Version |
|---|---|
| Latest build (Builds/TheTunnelDev.apk) | 01.01.2027.1 (Panels in TS Menu > Content: each lab's slides, title sign and 3D movies on the TS Menu's wall, one movie at a time, with a blue button sign under the movie's sign to go to the other (click chemistry: the click reaction, then Click DNA labelling with a new sign; the spike: the spring close up, then the spikes on the virus), the slides staying on their slide; a sign's action is new shared state, so every headset in a session needs this build. Clean build, 36 min, signed with the release key; 983 MB; on home-set, where it starts and runs at 72 fps). 31.12.2026.2 (the TS Menu on both walls, with a TS Menu button on the other wall of each segment; a 3D movie's wall setup on the TS Menu's wall, and the click and spike pairs each together on one wall, slides made smaller where needed; play controls on the right of each 3D movie box and a Turn slider along the bottom for the ribosome and spike movies, a smaller movie menu showing only what the movie uses, and a paused movie's own slider moving it while it stays paused; look-around images sliding between pictures along motion maps, with new Mycoplasma 90° and 360° files (the old "fade only" ones kept to compare); in the spike close-up an antibody binding S1's RBD, pushed off with S1 by the spring unless the prolines hold. Shared state changed, so every headset in a session needs this build. Clean build, 46 min, signed with the release key; 983 MB; on home-set, where it starts and runs at 72 fps, and mb112, where it starts and runs). 31.12.2026.1 (check boxes in the 3D movies list that put a movie's whole wall setup (box set into the wall, slides, signs) on its wall of the segment it is pressed in; look-around images in the Viewer, with the Mycoplasma 90° and 360° test images (110 MB more); the ribosome movie starting with the body alone and its slides 2 and 4; the spike close-up's antibody binding the top of S2 and pushed off by the spring, drawn as a backbone tube, and finer antibodies in the many-spike movie. Shared state changed, so every headset in a session needs this build. Clean build, 40 min, signed with the release key; 870 MB; on home-set, where it starts and runs at 72 fps, and mb112, where it starts and runs). 30.12.2026.2 (the TS Menu in three groups, Tunnel segment, Content and Global ops, and a 3D movies list under Content that places a box with the chosen movie and its menu open; the open group is new shared state, so every headset in a session needs this build. Clean build, 46 min, signed with the release key; on mb112, where it starts and runs). 30.12.2026.1 (the SARS-CoV-2 spike reworked: the virus drawn 120 nm across with a curved membrane, randomly spaced spikes with up to 15° of tilt, a Turn slider, Spikes from 1 to 12, and a taller segment-7 box (45 × 70 × 45 cm); the thirteenth built-in movie, "Spike: the spring, close up", in its own second box in segment 7; and from save and restore, a restored Viewer keeps the wall side it was saved on, and a [SaveState] line logs where things are after a restore and again 5 s later. The built-in movie list and shared state changed, so every headset in a session needs this build, and the remade "State 10 + ribosome + spike" needs it too. Test Saved States was not run on this version, by the user's choice; Test Spike and Test Spring pass. The segment-7 state has 9 mixed reality boxes and the occlusion list still holds 8 (left as it is for now, by the user's choice), so on a headset one box can have its molecules hidden where a real wall or object is behind it. Up to about 620k triangles in the spike box at 12 spikes and 20 antibodies, not yet measured on a headset. Clean build, 83 min, signed with the release key; on home-set and mb112, where it starts and runs). 29.12.2026.1 (Ribosome assembly for Jamie Williamson, segment 6 and the eleventh built-in movie, and the SARS-CoV-2 spike for Andrew Ward, segment 7 and the twelfth; the built-in movie list and shared state changed, so every headset in a session needs this build. Clean build, 77 min, signed with the release key; on home-set, where it starts and runs; watch the frame rate in the spike box, whose lipid bilayer is about 100k triangles). 25.12.2026.1 (Snakes as a fifth tube style for capped capsids, and the DNA, RNA and ssRNA buttons working again; the see-through "Mycoplasma turning in a box_alpha" spatial video and see-through videos in the Viewer; signs, palettes and painting copies staying on their wall when the tunnel moves. Snakes is a new value of the shared tube style, so every headset in a session needs this build. Clean build, 22 min, signed with the release key; on home-set, where it starts and runs). 23.12.2026.3 (transthyretin slides 1 to 3 in the movie's colours, nothing else; nothing shared changed, so it works in a session with 23.12.2026.2; clean build, signed with the release key; on yellow-dots and magenta, where it starts and runs, and on home-set). 23.12.2026.2 (the transthyretin movie: molecules and amyloid 10% larger, folded copies one yellow-orange that deepens as they part, a slower break-up, fades from a single copy to the misfolded one and into the amyloid, and the amyloid now fills and says so; every headset in a session should have this build; clean build, signed with the release key; on home-set, where the user tried it: looks great). 23.12.2026.1 (Transthyretin: the tenth built-in movie, Tafamidis and transthyretin, two molecule toys and five slides for the fifth segment; the movie list and shared state changed, so every headset in a session needs this build; clean build, signed with the release key). 22.12.2026.1 (Piezo rendering: the channel shaded as a solid, no longer inside out, its three chains in three colours (purple, orange, green), and the cut plane cutting it and the membrane as solids, with flat cut faces in each chain's colour; a textured membrane with lipid heads on top and a bilayer pattern on its cut face; ions and the probe are never cut; clean build, signed with the release key). 21.12.2026.3 (Piezo in the wall: the Piezo box set into segment 4's left wall with its recording flat on the wall above the opening, an opaque probe moved by a flat handle out the front, and a Cut slider that moves a cut plane with solid, coloured cut faces; the Cut setting is new shared state, so every headset in a session needs this build; clean build, signed with the release key). 21.12.2026.2 (Piezo channels: the ninth built-in movie, Piezo channel, and its Piezo menu; also the DNA, RNA and ssRNA tube models for Poliovirus assembly, with a new shared variable; the built-in movie list changed, so every headset in a session needs this build; clean build, signed with the release key; 21.12.2026.1 was used up by a build that failed on scripts mid-edit). 19.12.2026.1 (click chemistry: a yellow click flash in both click movies, DNA bases coloured by sequence, the slide Viewer movable and resizable with its frame hidden and shown; older builds keep the slides frameless, so every headset in a session needs this build; clean build, signed with the release key). 18.12.2026.3 (Click DNA labelling, the eighth built-in movie, and the click box's watch-only sign; the built-in movie list changed, so every headset in a session needs this build; clean build, signed with the release key). 18.12.2026.2 (click chemistry on one wall: slide sets for the Viewer, the Click menu's sliders, a louder click and a flash; new shared state, so every headset in a session needs this build; clean build, signed with the release key). 18.12.2026.1 (click chemistry: the seventh built-in movie, Click reaction, and the AChE click toy; the movie list entry has a new reaction field, so every headset in a session needs this build; clean build, signed with the release key). 16.12.2026.1 (faster assembly-movie magnets, timed in the [FPS] lines; fixed foveated rendering at medium; clean build, signed with the release key). 15.12.2026.3 (the sixth built-in movie, Chiral separation: 15 green and 15 plum pentamers with reversed magnets; a leaderboard for the assembly movies; clean build, signed with the release key). 09.12.2026.2 (capped tubes: round U-turns, thinner; bevelled plates; "Only the tubes" on the capsid card; Box or Sphere on the assembly menu). 08.12.2026.2 (HK97 in the Molecules list and the fifth built-in movie, HK97 assembly, plain and capped). 08.12.2026.1 (Poliovirus assembly: Capped puts in the 10 patterns and two random ones again; a double pinch with the free hand shows the held capsid's panel). 07.12.2026.1: the fourth built-in 3D movie, Poliovirus assembly, brought back from the standalone Capsid Assembly project; has the speed request, [FPS] in-view logging and detail levels of 04.12.2026.4; clean build, signed with the release key) |
| Meta store, ArtDev channel | 15.12.2026.3 (uploaded with Developer Hub on 16.12.2026; the sixth built-in movie, Chiral separation, with 15 green and 15 plum pentamers, and a leaderboard for the assembly movies; not yet started from the store). 09.12.2026.2 (uploaded with Developer Hub on 09.12.2026; HK97 in the Molecules list and the HK97 assembly movie; capped tubes with round U-turns and bevelled plates; "Only the tubes" on the capsid card; Box or Sphere on the assembly menu; the user started it from the store and it runs). 07.12.2026.1 (uploaded with Developer Hub on 07.12.2026; the Poliovirus assembly movie is back in the Tunnel, with a capsid that can be taken out, scaled and inspected; the headset is asked for sustained high speed and [FPS] lines say what was in view; not yet started from the store) |
| Quest 3S 340YC10GBJ0HBJ | 11.11.2026.2 |
| Quest 3S 340YC10GBK08KX | 11.11.2026.2 |
| Quest 3S "magenta" 3497C10HC4041K | 23.12.2026.3 (installed 24.12.2026 by adb with "State 9" and "State 9 + transthyretin" pushed, its GitHub token still set aside; launch-tested: in the tunnel, no crash or asset errors, 71.9 fps of 72 with little in view; the states not yet tried on it). 23.12.2026.1 (installed 23.12.2026 by adb with the "Transthyretin" saved state pushed, its GitHub token still set aside; launch-tested 23.12.2026: the user has been in the tunnel, the same process has run for over 40 minutes with no crash, and about 64 to 68 fps of 72, 62.5 with four movie boxes in view; with the transthyretin movie playing in view, 64 to 66; the log of the start itself had already rolled off, so the first minutes were not read). 22.12.2026.1 (installed 22.12.2026 with the current "Piezo" saved state pushed, its GitHub token still set aside; the app process ran without crashes or asset errors after 45 s, but no one had the headset on, so Guardian held it in front and it is not yet tried in the headset). 04.12.2026.2 (launch-tested 04.12.2026: starts, focused, stands on the Space Setup floor at -0.71, reads the 7 shared states, logs [FPS] 72 of 72 once loaded; Space Setup done 23.11.2026; has a GitHub token since 30.11.2026); also has the standalone Capsid Assembly app, 7fc8ac9, installed and running 07.12.2026) |
| Quest 3S 3497C10HC4004X | 16.11.2026.4 |
| Quest 3 "home-set" 2G0YC1ZF760BMQ | 01.01.2027.1 (installed 01.01.2027 by adb, APK only, its GitHub token still set aside; launch-tested: no crash or corrupt sharedassets line, 71.9 of 72 fps once running; Panels not yet tried in the headset). 31.12.2026.2 (installed 31.12.2026 by adb; launch-tested: no crash or asset errors, 72 of 72 fps at the start; not yet tried in the headset). 31.12.2026.1 (installed 31.12.2026 by adb, with the remade "State 10 + ribosome + spike" (20261228-190000-spk, the ribosome sign saying body first) pushed, its GitHub token still set aside; it started and ran 40 s without a crash or a corrupt sharedassets line, 72 fps; not yet tried in the headset). 30.12.2026.1 (installed 30.12.2026 by adb with the remade "State 10 + ribosome + spike" (20261228-190000-spk, with the spring movie) pushed, its GitHub token still set aside; it started and ran 45 s without a crash or a corrupt sharedassets line; not yet tried in the headset. It again needed the USB debugging prompt accepted first). 29.12.2026.1 (installed 29.12.2026 by adb with "State 10 + ribosome + spike" (20261228-190000-spk) pushed, its GitHub token still set aside; it started and ran 45 s without a crash or a corrupt sharedassets line; not yet tried in the headset. It again needed reconnecting in Meta Quest Developer Hub and the USB debugging prompt accepted from the bell before adb could reach it). 25.12.2026.1 (installed 25.12.2026 by adb, APK only, its GitHub token still set aside; the old opaque "Mycoplasma turning in a box.mp4" removed from its Spatial Videos, since the see-through one is built in; it started and ran 45 s without a crash or a corrupt sharedassets line; not yet tried in the headset. home-set had lost this Mac's USB debugging approval: the prompt came back only after reconnecting it in Meta Quest Developer Hub). 23.12.2026.3 (installed 24.12.2026 by adb, APK only, its GitHub token still set aside; the headset was asleep, so the app paused as soon as it started: no crash, but not yet launch-tested). 23.12.2026.2 (installed 23.12.2026 by adb with the "Transthyretin" saved state pushed, its GitHub token still set aside; it started without a crash, then paused behind a Guardian dialog after a few seconds, then the user ran it, 23.12.2026: "looks great", no crash; the frame rate had rolled off the log). 22.12.2026.1 (installed 22.12.2026 by adb, APK only: the Piezo saved state on it is unchanged, GitHub token still set aside; the launch waited behind a Guardian dialog, so not yet started or tried in the headset). 21.12.2026.3 (installed 21.12.2026 with the "Piezo" saved state, its box set into the wall, pushed with the GitHub token still set aside; started without crashes after 50 s; not yet tried in the headset). 19.12.2026.1 (installed 19.12.2026 with the updated Click chemistry state, its GitHub token still set aside; started without crashes after 40 s). 18.12.2026.3 and 18.12.2026.2 (click chemistry, tried in the headset). 15.12.2026.1 (installed 15.12.2026; Chiral separation, 12 of each). 08.12.2026.2 (installed 08.12.2026; started without errors, not yet tried in the headset). 04.12.2026.4 (installed 04.12.2026; it came off USB before its first [FPS] line, so the launch and the speed request are not yet checked) |
| Quest 3 "mb112" 2G0YC1ZF7X0DTC | 31.12.2026.2 (installed 31.12.2026 by adb; launch-tested: no crash or asset errors after 65 s, no frame rate as no one had it on; not yet tried in the headset). 31.12.2026.1 (installed 31.12.2026 by adb, with the remade "State 10 + ribosome + spike" (20261228-190000-spk) pushed, its GitHub token still set aside; it started and ran 50 s in front without a crash or a corrupt sharedassets line, no [FPS] line yet (likely not being worn); not yet tried in the headset). 30.12.2026.2 (installed 31.12.2026 by adb, APK only, its saved states and set-aside GitHub token unchanged; it started and ran 40 s without a crash or a corrupt sharedassets line; the grouped TS Menu not yet tried in the headset). 30.12.2026.1 (installed 30.12.2026 by adb; then its GitHub token was set aside (github-token.txt.aside) and the remade "State 10 + ribosome + spike" (20261228-190000-spk) pushed; it started and ran 45 s without a crash or a corrupt sharedassets line; not yet tried in the headset). 18.12.2026.1 (installed 18.12.2026; started without crashes after 40 s; not yet tried in the headset). 03.12.2026.1 (launch-tested: starts, focused, reads the 7 shared states, no errors; no Space Setup floor arrived, as before; has Meta's speech recognizers, com.oculus.systemintelligence, including an on-device one) |
| Quest 3 "yellow-dots" 2G0YC1ZF8300NP | 29.12.2026.1 (installed 29.12.2026 by adb with "State 10 + ribosome + spike" (20261228-190000-spk) pushed, its GitHub token still set aside, and the old opaque "Mycoplasma turning in a box.mp4" removed; the user restored the state from a 1-segment tunnel, alone, and it all came back, all the way down the tunnel, with the Ribosome and Spike movies running in their boxes. On home-set the same state had come back with only part of a Williamson slide and nothing of the Ward segment; why is not known). 23.12.2026.3 (installed 24.12.2026 by adb, its GitHub token still set aside; launch-tested: in the tunnel, no crash or asset errors, 71.9 fps of 72 with little in view; the "Transthyretin" and "State 9 + transthyretin" saved states pushed after that, not yet tried on it). 22.12.2026.1 (installed 22.12.2026 with the current "Piezo" saved state pushed, its GitHub token still set aside; the app process ran without crashes or asset errors after 45 s, but no one had the headset on, so Guardian held it in front and it is not yet tried in the headset). 21.12.2026.2 (installed 21.12.2026 with the "Piezo" saved state pushed, its GitHub token still set aside; started without crashes after 55 s; not yet tried in the headset). 19.12.2026.1 (installed by adb 21.12.2026). 16.12.2026.1 (installed 16.12.2026; started without crashes, foveation on, 72 of 72 in the empty tunnel; State 8 at 34.5 fps, was 27.6 in 15.12.2026.3). 15.12.2026.3 (installed 16.12.2026; started without crashes after 30 s; not yet tried in the headset). 09.12.2026.2 (installed 09.12.2026; started without errors, 72 of 72 fps at the start; the user says the "Only the tubes" check box and the Sphere container work). 08.12.2026.1 (installed 08.12.2026; the user tried the double pinch on the held capsid and it works well. 07.12.2026.1: the user ran the Poliovirus assembly movie and it works; also has the standalone Capsid Assembly app, 7fc8ac9) |
