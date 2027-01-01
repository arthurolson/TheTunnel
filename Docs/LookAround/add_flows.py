"""Adds motion maps to a look-around image's frames, so the Viewer can slide between two pictures instead of fading.

A plain fade between two pictures a step apart shows both at once (each molecule twice, half-bright), which looks like a
jump as you move. With a motion map, each picture says where each of its pixels goes in the next picture and in the one
before; the ViewerLookAround shader moves both pictures part of the way toward each other along it, then fades. Seen
from between two pictures' angles, that is very close to a real picture from there.

For each frame_NNN.png in the folder this writes flow_NNN.png (256 x 256, 8 bits a channel, not colour): red and green
are the motion to the next picture, blue and alpha to the one before, each across and up in parts of the picture's
width, from -range to +range (lookaround.json's flowRange, written here). Over an arc the first picture has no "before"
and the last no "next" (both zero); all the way round they wrap. Then Tunnel > Viewer > Make Look-around Image puts
them in the .lookaround file.

  python add_flows.py FRAMES_DIR [--size 256] [--range 0.0625]
"""
import argparse, glob, json, os
import numpy as np
import cv2

ap = argparse.ArgumentParser()
ap.add_argument("folder")
ap.add_argument("--size", type=int, default=256)
ap.add_argument("--range", type=float, default=0.0625)
args = ap.parse_args()

meta_path = os.path.join(args.folder, "lookaround.json")
meta = json.load(open(meta_path))
files = sorted(glob.glob(os.path.join(args.folder, "frame_*.png")))
n = len(files)
wrap = bool(meta.get("wrap"))


def grey(path):
    """The picture over white, grey: what the motion is worked out on."""
    im = cv2.imread(path, cv2.IMREAD_UNCHANGED).astype(np.float32)
    a = im[..., 3:4] / 255 if im.shape[2] == 4 else 1.0
    over = im[..., :3] * a + 255 * (1 - a)
    return cv2.cvtColor(over.astype(np.uint8), cv2.COLOR_BGR2GRAY)


greys = [grey(f) for f in files]
size = greys[0].shape[1]
dis = cv2.DISOpticalFlow_create(cv2.DISOPTICAL_FLOW_PRESET_MEDIUM)


def motion(i, j):
    """Where each pixel of picture i is in picture j: (across, up) in parts of the width, at the map's size."""
    if j < 0 or j >= n:
        if not wrap:
            return np.zeros((args.size, args.size, 2), np.float32)
        j %= n
    f = dis.calc(greys[i], greys[j], None)
    f = cv2.resize(f, (args.size, args.size), interpolation=cv2.INTER_AREA) / size
    f[..., 1] *= -1  # picture rows run down; the texture's v runs up
    return f


def code(f):
    return np.clip(np.round(np.clip(f / args.range, -1, 1) * 127.5 + 127.5), 0, 255).astype(np.uint8)


worst = 0.0
for i in range(n):
    nxt, prev = motion(i, i + 1), motion(i, i - 1)
    worst = max(worst, float(np.abs(nxt).max()), float(np.abs(prev).max()))
    rgba = np.dstack([code(nxt), code(prev)])
    # Rows top-first in the file, as the pictures are (Unity flips both the same way on loading).
    cv2.imwrite(os.path.join(args.folder, f"flow_{i:03d}.png"), cv2.cvtColor(rgba, cv2.COLOR_RGBA2BGRA))
meta["flowRange"] = args.range
meta["flowSize"] = args.size
json.dump(meta, open(meta_path, "w"), indent=1)
print(f"[LookAround] wrote {n} motion maps to {args.folder}; largest motion {worst * size:.1f} pixels "
      f"({worst / args.range * 100:.0f}% of the range)")
