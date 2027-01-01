"""Makes a look-around image's frames from a movie that turns its subject about a vertical axis.

A look-around image (see Docs/LookAround/README.md) is a series of pictures of one thing seen from evenly spaced
angles around it. This takes them from a movie: turn.json (from Docs/MycoplasmaStereo/measure_turn.py) says how far
the subject has turned in each frame. The movie's frames don't fall on the wanted angles (in the Mycoplasma movie they
are 0.2 to 1.4 degrees apart and uneven), and using the nearest frame made the steps uneven, which shows as a jump as
you move. So each picture is made at its exact angle from the two frames either side of it: each is moved part of the
way along its motion to the other (optical flow), then the two are blended. Each picture is cut out of
the movie's white background (straight colour and alpha, no white fringe), cropped to a square round the subject and
scaled. Writes frame_000.png ... and lookaround.json, which Tunnel > Viewer > Make Look-around Image turns into a
.lookaround file for the Viewer.

  python make_frames.py SOURCE.mp4 turn.json OUT_DIR --from 180 --to 270 --step 1.5 [--size 1024]
  python make_frames.py SOURCE.mp4 turn.json OUT_DIR --wrap --step 3 [--size 1024]

--from/--to: the arc of turn (degrees of turn.json) for an image hung on a wall, seen across that arc. --wrap: all
the way round (0 to 360 less one step), for one that stands free and can be walked round.
"""
import argparse, json, os, subprocess
import numpy as np
import cv2
from scipy import ndimage

SRC_W, SRC_H = 2880, 2160
CENTER = (1442.0, 1066.0)   # the cell's centre in the Mycoplasma movie (Docs/MycoplasmaStereo/README.md)
CROP = 1980                 # the square cropped round it, in source pixels (holds the cell and its surface proteins)

ap = argparse.ArgumentParser()
ap.add_argument("source"); ap.add_argument("turn"); ap.add_argument("out")
ap.add_argument("--from", dest="start", type=float, default=0.0)
ap.add_argument("--to", dest="end", type=float, default=90.0)
ap.add_argument("--wrap", action="store_true")
ap.add_argument("--step", type=float, default=2.0)
ap.add_argument("--size", type=int, default=1024)
ap.add_argument("--name", default="")
args = ap.parse_args()

turn = json.load(open(args.turn))
deg = np.array([r["deg"] for r in turn["frames"]])
end_frame = turn["end"]
if args.wrap:
    angles = np.arange(0.0, 360.0 - 1e-6, args.step)
    span = 360.0
else:
    n = int(round((args.end - args.start) / args.step)) + 1
    angles = np.linspace(args.start, args.end, n)
    span = args.end - args.start
# The two frames either side of each angle, and how far it is from the first to the second (frame 441 is frame 0
# again, so 360 wraps to it).
d = deg[:end_frame + 1].copy()
if d[end_frame] < d[end_frame - 1]:
    d[end_frame] += 360.0
brackets = []
for a in angles:
    i = int(np.searchsorted(d, a, side="right")) - 1
    i = min(max(i, 0), end_frame - 1)
    f = float(np.clip((a - d[i]) / max(d[i + 1] - d[i], 1e-6), 0.0, 1.0))
    brackets.append((i, i + 1, f))
need = {i for i, _, _ in brackets} | {j for _, j, _ in brackets}
picks = [i if f < 0.5 else j for i, j, f in brackets]
print(f"[LookAround] {len(angles)} pictures, {span:g} degrees, every {args.step:g}; "
      f"largest gap between movie frames used {max(d[j] - d[i] for i, j, _ in brackets):.2f} degrees")

def cut_out(rgb):
    """Straight colour and alpha (0-1): the subject cut out of the white background, its edge colours from inside."""
    w = rgb.min(2).astype(np.float32)
    lab, _ = ndimage.label(w > 238)
    border = np.unique(np.concatenate([lab[0], lab[-1], lab[:, 0], lab[:, -1]]))
    inside = ~np.isin(lab, border[border > 0])
    dist_out = ndimage.distance_transform_edt(inside)
    soft = np.clip((250.0 - w) / 60.0, 0, 1)
    alpha = np.where(dist_out > 2.5, 1.0, np.where(inside, soft, 0.0))
    core = dist_out > 2.5
    _, (iy, ix) = ndimage.distance_transform_edt(~core, return_indices=True)
    col = rgb.astype(np.float32) / 255
    col = np.where(core[..., None], col, col[iy, ix])
    return col, alpha.astype(np.float32)


os.makedirs(args.out, exist_ok=True)
x0, y0 = int(round(CENTER[0] - CROP / 2)), int(round(CENTER[1] - CROP / 2))
pictures = {}
p = subprocess.Popen(["ffmpeg", "-v", "error", "-i", args.source, "-frames:v", str(end_frame + 1),
                      "-f", "rawvideo", "-pix_fmt", "rgb24", "-"], stdout=subprocess.PIPE)
for i in range(end_frame + 1):
    b = p.stdout.read(SRC_W * SRC_H * 3)
    if len(b) < SRC_W * SRC_H * 3:
        break
    if i not in need:
        continue
    frame = np.frombuffer(b, np.uint8).reshape(SRC_H, SRC_W, 3)
    # Pad with white so the square can reach past the frame's top and bottom.
    padded = cv2.copyMakeBorder(frame, CROP, CROP, CROP, CROP, cv2.BORDER_CONSTANT, value=(255, 255, 255))
    square = padded[y0 + CROP:y0 + 2 * CROP, x0 + CROP:x0 + 2 * CROP]
    col, alpha = cut_out(square)
    rgba = np.dstack([col, alpha])
    rgba = cv2.resize(rgba, (args.size, args.size), interpolation=cv2.INTER_AREA)
    pictures[i] = (np.clip(rgba, 0, 1) * 255 + 0.5).astype(np.uint8)
p.stdout.close(); p.wait()

flow_maker = cv2.DISOpticalFlow_create(cv2.DISOPTICAL_FLOW_PRESET_MEDIUM)
flows = {}


def grey(rgba):
    """The picture over white, grey, for working out how things move."""
    a = rgba[..., 3:4].astype(np.float32) / 255
    over = rgba[..., :3].astype(np.float32) * a + 255 * (1 - a)
    return cv2.cvtColor(over.astype(np.uint8), cv2.COLOR_RGB2GRAY)


def flow(i, j):
    if (i, j) not in flows:
        flows[(i, j)] = flow_maker.calc(grey(pictures[i]), grey(pictures[j]), None)
    return flows[(i, j)]


def warp(rgba, by):
    """Premultiplied picture sampled at each pixel + by (pixels)."""
    h, w = by.shape[:2]
    gx, gy = np.meshgrid(np.arange(w, dtype=np.float32), np.arange(h, dtype=np.float32))
    pre = rgba.astype(np.float32) / 255
    pre[..., :3] *= pre[..., 3:4]
    return cv2.remap(pre, gx + by[..., 0], gy + by[..., 1], cv2.INTER_LINEAR, borderMode=cv2.BORDER_CONSTANT, borderValue=0)


def between(i, j, f):
    """The picture f of the way from frame i to frame j: each moved toward the other along its motion, then blended."""
    if f < 1e-3:
        return pictures[i]
    if f > 1 - 1e-3:
        return pictures[j]
    a = warp(pictures[i], f * flow(j, i))          # where each pixel of the in-between was in frame i
    b = warp(pictures[j], (1 - f) * flow(i, j))    # and in frame j
    out = (1 - f) * a + f * b
    alpha = out[..., 3:4]
    rgb = np.where(alpha > 1e-4, out[..., :3] / np.maximum(alpha, 1e-4), 0)
    return (np.clip(np.dstack([rgb, alpha]), 0, 1) * 255 + 0.5).astype(np.uint8)


for k, (i, j, f) in enumerate(brackets):
    cv2.imwrite(os.path.join(args.out, f"frame_{k:03d}.png"), cv2.cvtColor(between(i, j, f), cv2.COLOR_RGBA2BGRA))
meta = {"name": args.name, "frames": len(angles), "step": args.step, "span": span, "wrap": bool(args.wrap),
        "turnFrom": float(angles[0]), "sourceFrames": picks, "between": [[i, j, round(f, 3)] for i, j, f in brackets], "size": args.size}
json.dump(meta, open(os.path.join(args.out, "lookaround.json"), "w"), indent=1)
print(f"[LookAround] wrote {len(angles)} frames to {args.out}")
