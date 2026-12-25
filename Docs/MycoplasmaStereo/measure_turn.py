"""Measures how far the Mycoplasma cell has turned in each frame of the movie, in degrees.

The movie turns the cell once around (360 degrees, easing in and out) before the camera zooms in. This follows
the lower membrane, which stays in view all through the turn, from frame to frame, adds up its sideways shifts,
and scales them so the whole turn is 360 degrees. Writes turn.json.

  python measure_turn.py SOURCE.mp4 turn.json [END_FRAME]
"""
import json, subprocess, sys
import numpy as np

SRC, OUT = sys.argv[1], sys.argv[2]
END = int(sys.argv[3]) if len(sys.argv) > 3 else 441  # the frame where the turn has come all the way round
W, H = 1440, 1080  # analysed at half size

def frames():
    p = subprocess.Popen(["ffmpeg", "-v", "error", "-i", SRC, "-frames:v", str(END + 1), "-vf", f"scale={W}:{H}",
                          "-f", "rawvideo", "-pix_fmt", "rgb24", "-"], stdout=subprocess.PIPE)
    while True:
        b = p.stdout.read(W * H * 3)
        if len(b) < W * H * 3:
            break
        yield np.frombuffer(b, np.uint8).reshape(H, W, 3).astype(np.float32)

def shift(a, b):
    """Subpixel shift (dx, dy) that moves patch a onto patch b."""
    win = np.outer(np.hanning(a.shape[0]), np.hanning(a.shape[1]))
    F = np.fft.fft2((b - b.mean()) * win) * np.conj(np.fft.fft2((a - a.mean()) * win))
    F /= np.abs(F) + 1e-9
    r = np.real(np.fft.ifft2(F))
    y, x = np.unravel_index(r.argmax(), r.shape)
    def sub(m, c, p):
        d = m - 2 * c + p
        return 0.5 * (m - p) / d if abs(d) > 1e-9 else 0.0
    dx = x + sub(r[y, x - 1], r[y, x], r[y, (x + 1) % r.shape[1]])
    dy = y + sub(r[y - 1, x], r[y, x], r[(y + 1) % r.shape[0], x])
    if dx > r.shape[1] / 2: dx -= r.shape[1]
    if dy > r.shape[0] / 2: dy -= r.shape[0]
    return float(dx), float(dy)

rows, prev = [], None
for i, f in enumerate(frames()):
    g = f.mean(2)
    band = g[820:900, 620:820]  # lower membrane, below the cut-away all through the turn
    dx = shift(prev, band)[0] if prev is not None else 0.0
    prev = band
    rows.append({"i": i, "dx": dx})

total = sum(r["dx"] for r in rows)
acc = 0.0
for r in rows:
    acc += r["dx"]
    r["deg"] = 360.0 * acc / total
json.dump({"source": SRC, "end": END, "frames": rows}, open(OUT, "w"), indent=0)
print(f"frames {len(rows)}, band shift total {total:.1f} px")
