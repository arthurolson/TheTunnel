"""Makes the side-by-side stereo video of the Mycoplasma cell turning in a mixed reality box.

Each eye's picture is a frame of the original movie: the movie turns the cell once around, so two frames 6 degrees of
turn apart are the cell seen from two eyes. The left eye gets the later frame (the cell's front moves right as it
turns, as it would for an eye further left), the right eye the frame 6 degrees earlier. The cell is cut out of the
movie's white background and laid into the box rendered by render_box.py: behind it the box's walls, in front of
it the tunnel wall and the window.

  python make_stereo.py SOURCE.mp4 turn.json BOX_DIR OUT.mp4 [--opaque] [--preview N] [--frames A:B]

turn.json comes from measure_turn.py, BOX_DIR from render_box.py. --preview N writes only every Nth frame as
PNG pairs into OUT's folder, for a look; --frames A:B limits the output to those output frames.

The video is see-through around the box, so the Tunnel wall behind the Viewer shows there: name it with "_alpha"
(the Viewer's convention, ViewerLibrary.HasAlphaMatte). Headset video players can't carry transparency, so each frame
is 3840x2304: the side-by-side picture on top (3840x1920) and, below it, a grey picture of where it is see-through
(white solid, black clear), side by side too and squeezed to 3840x384. --opaque instead writes the old 3840x1920
video with the rendered blue-grey tunnel wall around the window.
"""
import argparse, json, math, os, subprocess
import numpy as np
import cv2
from scipy import ndimage

STEREO_DEG = 6.0          # the turn between the two eyes' frames
ROLL_DEG = 1.66           # the movie's camera sits above the cell, so a 6 degree turn also rolls the picture this much:
                          # each eye is turned back half of it (measured: see README.md)
SRC_W, SRC_H = 2880, 2160
SRC_FOCAL = 3260.0        # the movie camera's focal length in source pixels (from the turn; see README.md)
SRC_CENTER = (1442.0, 1066.0)  # the cell's centre in the source frames
HOLD = 30                 # frames the first and last pictures are held, so a loop rests a moment

ap = argparse.ArgumentParser()
ap.add_argument("source"); ap.add_argument("turn"); ap.add_argument("box"); ap.add_argument("out")
ap.add_argument("--opaque", action="store_true")
ap.add_argument("--preview", type=int, default=0)
ap.add_argument("--frames", default="")
ap.add_argument("--crf", type=int, default=18)
args = ap.parse_args()

turn = json.load(open(args.turn))
deg = np.array([r["deg"] for r in turn["frames"]])
end = turn["end"]
box = json.load(open(args.box + "/box.json"))
SIZE = box["size"]
k = box["focal_px"] / SRC_FOCAL     # source pixels to output pixels: same camera place, wider lens
DW, DH = round(SRC_W * k), round(SRC_H * k)
kx, ky = DW / SRC_W, DH / SRC_H

def load(path, alpha):
    im = cv2.imread(path, cv2.IMREAD_UNCHANGED)
    im = cv2.cvtColor(im, cv2.COLOR_BGRA2RGBA if im.shape[2] == 4 else cv2.COLOR_BGR2RGB).astype(np.float32) / 255
    if alpha:
        im[..., :3] *= im[..., 3:4]  # premultiplied
    return im

back = {e: load(f"{args.box}/back_{e}.png", True) for e in "LR"}
front = {e: load(f"{args.box}/front_{e}.png", True) for e in "LR"}
wall = {e: load(f"{args.box}/wall_{e}.png", True) for e in "LR"}
MATTE_H = SIZE // 5  # the see-through picture's height under each eye


def edge_fill(e):
    """The box's colour carried out into its clear surroundings, so the softer, smaller matte has no dark rim."""
    S = back[e] * (1 - front[e][..., 3:4]) + front[e]
    a = S[..., 3]
    solid = a > 0.5
    rgb = np.where(solid[..., None], S[..., :3] / np.maximum(a, 1e-4)[..., None], 0)
    _, (iy, ix) = ndimage.distance_transform_edt(~solid, return_indices=True)
    return rgb[iy, ix]


fill = {e: edge_fill(e) for e in "LR"}

# The pairs: each frame from 6 degrees on is a left eye; the right eye is the frame nearest 6 degrees before it.
first = int(np.argmax(deg >= STEREO_DEG))
pairs = [(i, int(np.abs(deg - (deg[i] - STEREO_DEG)).argmin())) for i in range(first, end + 1)]
timeline = [pairs[0]] * HOLD + pairs + [pairs[-1]] * HOLD
if args.frames:
    a, b = (int(x) for x in args.frames.split(":"))
    timeline = timeline[a:b]
gaps = [deg[l] - deg[r] for l, r in pairs]
print(f"[Mycoplasma] {len(timeline)} output frames; turn between eyes {min(gaps):.2f} to {max(gaps):.2f} degrees")


def matte(rgb):
    """The cell cut out of the white background: premultiplied RGBA, with no white fringe at its edge."""
    w = rgb.min(2).astype(np.float32)
    lab, _ = ndimage.label(w > 238)
    border = np.unique(np.concatenate([lab[0], lab[-1], lab[:, 0], lab[:, -1]]))
    bg = np.isin(lab, border[border > 0])
    inside = ~bg
    # Soft edge: near the background, how far from white a pixel is says how much of it is cell.
    dist_out = ndimage.distance_transform_edt(inside)
    soft = np.clip((250.0 - w) / 60.0, 0, 1)
    alpha = np.where(dist_out > 2.5, 1.0, np.where(inside, np.maximum(soft, 0.0), 0.0))
    # Edge colours from just inside the cell, so the white it was blended with doesn't show on the dark walls.
    core = dist_out > 2.5
    _, (iy, ix) = ndimage.distance_transform_edt(~core, return_indices=True)
    col = rgb.astype(np.float32) / 255
    col = np.where(core[..., None], col, col[iy, ix])
    out = np.dstack([col * alpha[..., None], alpha]).astype(np.float32)
    return out


def place(cell, eye):
    """The cell's picture for one eye: scaled already, turned back half the roll, centred where the box wants it."""
    phi = math.radians(ROLL_DEG / 2) * (-1 if eye == "L" else 1)  # left eye turned clockwise, right eye anticlockwise
    cx, cy = SRC_CENTER[0] * kx - 0.5 + 0.5 * kx, SRC_CENTER[1] * ky - 0.5 + 0.5 * ky
    tx, ty = box["eyes"][eye]["cell_center_px"]
    c, s = math.cos(phi), math.sin(phi)
    # Anticlockwise on screen (y down) by phi: (x, y) -> (x cos + y sin, -x sin + y cos), about the cell's centre.
    M = np.array([[c, s, tx - (c * cx + s * cy)], [-s, c, ty - (-s * cx + c * cy)]], np.float32)
    return cv2.warpAffine(cell, M, (SIZE, SIZE), flags=cv2.INTER_CUBIC, borderMode=cv2.BORDER_CONSTANT, borderValue=0)


def over(under, top):
    """Premultiplied RGBA: top laid over under."""
    return under * (1 - top[..., 3:4]) + top


def compose(cell, eye):
    """One eye's picture (RGB, 0-255) and, for the see-through version, where it is solid (0-1)."""
    c = np.clip(place(cell, eye), 0, 1)
    out = over(over(back[eye], c), front[eye])
    if args.opaque:
        out = over(out, wall[eye])
        return (np.clip(out[..., :3], 0, 1) * 255 + 0.5).astype(np.uint8), None
    a = out[..., 3:4]
    # Straight colour (the Viewer multiplies it by the matte); where it is mostly clear, the box's nearest edge colour.
    rgb = np.where(a > 0.5, out[..., :3] / np.maximum(a, 1e-4), fill[eye])
    return (np.clip(rgb, 0, 1) * 255 + 0.5).astype(np.uint8), a[..., 0]


def frame_of(l_cell, r_cell):
    (L, aL), (R, aR) = compose(l_cell, "L"), compose(r_cell, "R")
    picture = np.hstack([L, R])
    if args.opaque:
        return picture
    matte = np.hstack([cv2.resize(aL, (SIZE, MATTE_H), interpolation=cv2.INTER_AREA),
                       cv2.resize(aR, (SIZE, MATTE_H), interpolation=cv2.INTER_AREA)])
    matte = np.repeat((np.clip(matte, 0, 1) * 255 + 0.5).astype(np.uint8)[..., None], 3, axis=2)
    return np.vstack([picture, matte])


# Source frames, read once in order and kept while a later output still needs them.
need_last = {}
for t, (l, r) in enumerate(timeline):
    need_last[l] = t
    need_last[r] = t
reader = subprocess.Popen(["ffmpeg", "-v", "error", "-i", args.source, "-frames:v", str(end + 1),
                           "-vf", f"scale={DW}:{DH}:flags=lanczos", "-f", "rawvideo", "-pix_fmt", "rgb24", "-"],
                          stdout=subprocess.PIPE)
cache, next_src = {}, 0

def get(i):
    global next_src
    while i not in cache:
        b = reader.stdout.read(DW * DH * 3)
        if len(b) < DW * DH * 3:
            raise RuntimeError(f"source ended before frame {i}")
        if next_src in need_last:
            cache[next_src] = matte(np.frombuffer(b, np.uint8).reshape(DH, DW, 3))
        next_src += 1
    return cache[i]

writer = None
if not args.preview:
    writer = subprocess.Popen(["ffmpeg", "-v", "error", "-y", "-f", "rawvideo", "-pix_fmt", "rgb24",
                               "-s", f"{2 * SIZE}x{SIZE + (0 if args.opaque else MATTE_H)}", "-r", "30", "-i", "-",
                               "-c:v", "libx265", "-preset", "slow", "-crf", str(args.crf), "-pix_fmt", "yuv420p",
                               "-tag:v", "hvc1", "-x265-params", "log-level=error", "-movflags", "+faststart",
                               args.out], stdin=subprocess.PIPE)
out_dir = os.path.dirname(os.path.abspath(args.out))
for t, (l, r) in enumerate(timeline):
    if args.preview and t % args.preview:
        get(l); get(r)
    else:
        frame = frame_of(get(l), get(r))
        if writer:
            writer.stdin.write(frame.tobytes())
        else:
            cv2.imwrite(os.path.join(out_dir, f"pair_{t:04d}_L{l}_R{r}.png"), cv2.cvtColor(frame, cv2.COLOR_RGB2BGR))
    for i in [i for i in cache if need_last.get(i, -1) <= t]:
        del cache[i]
    if t % 50 == 0:
        print(f"[Mycoplasma] frame {t}/{len(timeline)}", flush=True)
reader.kill()
if writer:
    writer.stdin.close()
    writer.wait()
print("[Mycoplasma] done", args.out)
