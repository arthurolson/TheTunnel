# Mycoplasma turning in a box (stereo video for the Viewer)

`Assets/StreamingAssets/Viewer/Spatial Videos/Mycoplasma turning in a box_alpha.mp4` is a side-by-side stereo video
(each eye 1920x1920, HEVC, 30 frames a second, 16 s). The whole Mycoplasma cell from the cellPACK movie turns once
around while its membrane is cut away and its DNA spills out, inside a box that looks like the Tunnel's mixed reality
box: slate-grey walls and metal rods along the edges. Around the box's window the video is see-through, so a Viewer
hung on a tunnel wall shows that wall there and the box looks set into it. The window sits at the panel's surface and
the box goes back from it.

See-through video needs builds from 24.12.2026 on (the Viewer's "_alpha" videos: ViewerLibrary.HasAlphaMatte and the
ViewerScreen shader). Headset video players can't carry transparency, so each frame is 3840x2304: the picture
(3840x1920) on top and, in the bottom sixth, a grey picture of where it is see-through (white solid, black clear),
side by side like the picture and squeezed to 3840x384. An older build shows that strip under the picture and a
streaky border instead. `make_stereo.py --opaque` makes the first version instead (3840x1920, with a rendered
blue-grey tunnel wall round the window), which every build plays.

Remake it with `Docs/MycoplasmaStereo/make.sh` (about 30 minutes). Media files are kept out of git, so the
video exists only on this Mac and in builds made here. Push it to a headset without a build:
`./push-media.sh spatial-videos "Assets/StreamingAssets/Viewer/Spatial Videos/Mycoplasma turning in a box_alpha.mp4"`.

## Source

The cellPACK Mycoplasma movie: `~/Documents/GRANTS/Goodsell-cellpack/Re _Modeling_mature_RBC/mycoplasma-model.mp4`
(2880x2160, 30 frames a second, 29.1 s). `~/Documents/meetings/cellVIS2/movie clips/mycoplasma-15sec.mp4` is the
same footage at twice the speed and 1280x720. The 29 s file is used because it has nearly seven times the pixels and
twice the frames, so the 6 degree pairs are closer to 6 degrees. Frames 0 to 441 turn the cell once around (360
degrees, easing in and out); after that the camera zooms in and nothing turns, so that part is left out.

## Fixed numbers

The camera numbers in render_box.py and make_stereo.py were measured once for this source and are not measured
again by make.sh: the camera's distance (3.72 silhouette radii) and focal length (3260 px), the roll for 6 degrees
(1.66 degrees), the camera's height (16 degrees) and the cell's centre in the frame (1442, 1066). For another movie
they have to be measured again (see 3 and 4 below).

## How the stereo is made

There is no 3D scene behind the movie, so the stereo comes from its turn: a frame and the frame 6 degrees of turn
before it show the cell from two eyes 6 degrees apart around it.

1. `measure_turn.py` follows the lower membrane (in view all through the turn) from frame to frame and adds up its
   sideways shifts. Frame 441 lines up with frame 0 again, so the total is scaled to 360 degrees. The turn peaks at
   1.2 degrees a frame. The nearest frame to 6 degrees is used, so the two eyes are between 5.4 and 6.6 degrees
   apart.
2. The left eye gets the later frame: the cell's front moves right as it turns, which is what an eye further left
   sees. Checked on the result: the front of the cell is nearer than its sides, so it looks round, not hollow.
3. The movie's camera sits about 16 degrees above the cell's equator, so the turn also rolls the picture slightly
   (points on the left move down while those on the right move up). Each eye is turned back half of that, 0.83
   degrees, so the eyes don't differ vertically.
4. The movie camera's place: the way the turn's speed falls off across the cell and the 360 degree total both fit a
   camera 4 sphere radii from the cell's centre (3.72 radii of the silhouette, surface proteins included), with a
   focal length of 3260 source pixels.
5. `render_box.py` (Blender, Cycles) renders the empty box from two eyes in that place, turned 2.88 degrees each way
   about the cell (3 degrees, times cos 16 for the camera's height), aimed at the cell, with a lens shift that puts
   the window's centre at the same place in both eyes, so the window is at the screen's depth. A wider lens than the
   movie's fits the window in, and the movie's frames are scaled to match it (same camera place, so the
   perspective matches). It renders three layers per eye: the box's inside, the window's rods, and the tunnel wall
   round the window (left out of the see-through version, but it still shades the box's inside).
   Colours come from ContainerBuilder.cs: walls (0.2, 0.22, 0.27), rods (0.78, 0.82, 0.88), half metallic.
6. `make_stereo.py` cuts the cell out of the white background (filled in from the frame's edge, with edge colours
   taken from just inside so no white fringe shows), lays it between the layers, writes the see-through strip
   below and encodes with libx265 (CRF 18, hvc1 tag, yuv420p), the same codec as the Quest's own spatial videos.
   Outside the box the colour is the box's nearest edge colour carried outwards, so the softer strip leaves no dark
   rim round the rods. The first and last pictures are held for a second.

## Depth

In each eye's 1920 pixels: the window is at 0, the front of the cell about 20 behind it, the cell's centre about 72
behind and the back wall about 110 behind (1%, 3.7% and 5.7% of the picture's width). The Viewer opens a square
video about 0.75 m wide (it keeps its 1 m x 0.56 m area), so the back wall is 43 mm apart between the eyes there,
under the 63 mm at which eyes would have to diverge. Seen from 1.2 m that puts the window at 1.2 m, the cell's front
at 1.4 m, its centre at 2.2 m and the back wall at 3.8 m: the box looks about three times deeper than it is wide.
That comes from the 6 degree pair: the depth is true to scale only for a picture about 0.45 m wide seen from about
0.45 m. A smaller Viewer looks more natural. Above about 1.1 m wide the back wall can't be fused. For a flatter
version, lower STEREO_DEG in make_stereo.py and HALF_ANGLE in render_box.py together (HALF_ANGLE = STEREO_DEG / 2 x
0.96).

## What is not quite right

- The two eyes come from moments 5 to 9 frames apart (up to 37 at the eased start and end). Whatever moves other
  than the turn differs a little between the eyes: the edge of the membrane as it is cut away (frames 60 to 150) and
  the DNA as it spills out (frames 340 to 390). Both can look slightly doubled while they move.
- The cell floats in the box: it casts no shadow on the walls, and the box's light doesn't fall on it.
