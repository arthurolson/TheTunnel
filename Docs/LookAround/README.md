# Look-around images (a Viewer kind of spatial image)

A look-around image is a series of pictures of one thing from evenly spaced angles round a vertical axis (a turntable
series). The Viewer shows it so that, as you move in front of it, you see the thing from where you are, and each eye
gets its own angle, so it has depth. Two people see it each from their own place: only the image and the Viewer's
place are shared, and each headset picks its own pictures (the ViewerLookAround shader, from each eye's position).

- **Over an arc** (for example 90°): the Viewer hangs flat on a wall like any picture. Straight in front you see the
  middle picture; at the arc's ends (45° either side) its first and last; beyond them the ends hold.
- **All the way round** (360°): the Viewer stands free with only its content showing, and the picture turns to face
  each person (on their own headset), so it can be walked round.

Moving left shows later pictures, as if the thing turned right: the way the Mycoplasma movie turns. Between two
pictures it blends. Only side-to-side movement changes the view: crouching or looking from above doesn't, and coming
closer only makes it bigger.

## Files

A `.lookaround` file in the Viewer's Spatial Images (Assets/StreamingAssets/Viewer/Spatial Images, or pushed to a
headset with `./push-media.sh spatial-images FILE`). Media is kept out of git: the files exist on this Mac and in builds
made here. Each picture is ASTC 6x6 with its mipmaps, which the Quest shows straight from memory: about 0.6 MB per
1024-pixel picture (LookAroundImage.cs has the layout).

## Making one

1. Frames: `make_frames.py` takes them from a movie that turns its subject, using the turn measured by
   Docs/MycoplasmaStereo/measure_turn.py (turn.json), cuts them out of the white background and crops a square.
   For another source (a Blender turntable render, say), write frame_000.png ... with transparent backgrounds and a
   lookaround.json like the one make_frames.py writes (name, frames, step, span, wrap).
2. In Unity: Tunnel > Viewer > Make Look-around Image, choose the frames folder. It writes
   `<name>.lookaround` into Spatial Images.

## The two Mycoplasma test images (31.12.2026)

From the cellPACK Mycoplasma movie (see Docs/MycoplasmaStereo/README.md for the source and the turn):

    python make_frames.py mycoplasma-model.mp4 turn.json f90 --from 180 --to 270 --step 1.5 --name "Mycoplasma look-around 90"
    python make_frames.py mycoplasma-model.mp4 turn.json f360 --wrap --step 3 --name "Mycoplasma look-around 360"

- **Mycoplasma look-around 90**: 61 pictures 1.5° apart, from 180° to 270° of the turn, where the membrane is already
  cut away halfway and nothing but the turn changes. 36 MB.
- **Mycoplasma look-around 360**: 120 pictures 3° apart, all the way round. 72 MB. The movie isn't a still object:
  as it turns, its membrane is cut away (up to about 200° of turn) and its DNA spills out (about 320° to 350°). So
  walking round it also plays those changes, and where 360° meets 0° the spilled cell meets the whole one.

A clean look-around needs a series of something that doesn't change while it turns, such as a Blender turntable
render of a model.

What isn't quite right: the movie's camera is 16° above the cell's equator, so you always see it a little from above,
and two pictures a few degrees apart differ by a slight roll (about 0.8° between the eyes at 1.2 m), which isn't
corrected. `mycoplasma_lookaround_views.jpg` shows both from several places (Editor renders).
