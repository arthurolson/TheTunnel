"""Draws the five transthyretin Viewer images for The Tunnel as SVG, then PNG with rsvg-convert (1920x1080).

    python3 ttr_images.py <output folder>      (reads ttr_meshes.bin beside it and the toys' .glb files, from make_meshes.py)

Our own diagrams; nothing is copied from a paper or a web page. The facts and where they are from are in README.md.
"""
import json, math, os, struct, subprocess, sys
import numpy as np
from make_meshes import COLOUR

HERE = os.path.dirname(os.path.abspath(__file__))
TOYS = os.path.join(HERE, "../../Assets/Molecules/proteins")
W, H = 1920, 1080
BG, FG, DIM, CARD = "#0e1726", "#f2f4f8", "#9aa7bd", "#152238"
WHOLE, PAIR, SINGLE = "#faba3a", "#f89c2c", "#f38024"   # folded transthyretin, as in the movie (TunnelTransthyretin's
                                             # k_Whole, k_Pair, k_Single): more orange as its copies part
ORANGE = "#f0681c"                           # misfolded, amyloid
BLUE = "#7cacf0"                             # the brain's side of the wall
LIME = "#bef53c"                             # tafamidis
GOLD = "#ffd76a"
FONT = "Helvetica Neue, Helvetica, Arial, sans-serif"


def linear(c):
    c = np.asarray(c, float) / 255
    return np.where(c <= .04045, c / 12.92, ((c + .055) / 1.055) ** 2.4)


def srgb(c):
    return np.where(c <= .0031308, c * 12.92, 1.055 * np.maximum(c, 0) ** (1 / 2.4) - .055) * 255


def rgb(colour):
    return [int(colour[i:i + 2], 16) for i in (1, 3, 5)]


def esc(s):
    return s.replace("&", "&amp;").replace("<", "&lt;").replace(">", "&gt;")


class Svg:
    def __init__(self, title, subtitle, foot):
        self.p = [f'<svg xmlns="http://www.w3.org/2000/svg" width="{W}" height="{H}" viewBox="0 0 {W} {H}">',
                  f'<rect width="{W}" height="{H}" fill="{BG}"/>']
        self.text(80, 120, title, 72, FG, "bold")
        self.text(80, 180, subtitle, 38, DIM)
        self.text(80, H - 40, "The Tunnel · our diagram · " + foot, 24, DIM)

    def text(self, x, y, s, size=34, fill=FG, weight="normal", anchor="start", style="normal"):
        self.p.append(f'<text x="{x:.1f}" y="{y:.1f}" font-family="{FONT}" font-size="{size}" fill="{fill}" '
                      f'font-weight="{weight}" font-style="{style}" text-anchor="{anchor}">{esc(s)}</text>')

    def lines(self, x, y, lines, size=32, fill=FG, step=None, anchor="start", weight="normal"):
        for i, t in enumerate(lines):
            self.text(x, y + i * (step or size * 1.32), t, size, fill, weight, anchor)

    def line(self, x1, y1, x2, y2, stroke=FG, width=5, dash=None):
        d = f' stroke-dasharray="{dash}"' if dash else ""
        self.p.append(f'<line x1="{x1:.1f}" y1="{y1:.1f}" x2="{x2:.1f}" y2="{y2:.1f}" stroke="{stroke}" stroke-width="{width}" stroke-linecap="round"{d}/>')

    def path(self, d, stroke=FG, width=5, fill="none", extra=""):
        self.p.append(f'<path d="{d}" fill="{fill}" stroke="{stroke}" stroke-width="{width}" stroke-linecap="round" stroke-linejoin="round" {extra}/>')

    def rect(self, x, y, w, h, fill="none", stroke=None, width=4, r=18):
        s = f' stroke="{stroke}" stroke-width="{width}"' if stroke else ""
        self.p.append(f'<rect x="{x:.1f}" y="{y:.1f}" width="{w:.1f}" height="{h:.1f}" rx="{r}" fill="{fill}"{s}/>')

    def circle(self, x, y, r, fill, stroke=None, width=3):
        s = f' stroke="{stroke}" stroke-width="{width}"' if stroke else ""
        self.p.append(f'<circle cx="{x:.1f}" cy="{y:.1f}" r="{r}" fill="{fill}"{s}/>')

    def arrow(self, x1, y1, x2, y2, colour=FG, width=6, head=24):
        a = math.atan2(y2 - y1, x2 - x1)
        c, n = math.cos(a), math.sin(a)
        self.line(x1, y1, x2 - head * .8 * c, y2 - head * .8 * n, colour, width)
        pts = [(x2, y2), (x2 - head * c + head * .55 * n, y2 - head * n - head * .55 * c), (x2 - head * c - head * .55 * n, y2 - head * n + head * .55 * c)]
        self.p.append('<polygon points="' + " ".join(f"{x:.1f},{y:.1f}" for x, y in pts) + f'" fill="{colour}"/>')

    def save(self, name):
        svg = os.path.join(OUT, name + ".svg")
        with open(svg, "w") as f:
            f.write("\n".join(self.p + ["</svg>"]))
        subprocess.run(["rsvg-convert", svg, "-o", os.path.join(OUT, name + ".png")], check=True)
        os.remove(svg)

    def model(self, parts, turn, cx, cy, scale):
        """Paints shaded triangles back to front, seen along -z after the turn; parts: (points, normals, colours 0-255, triangles)."""
        at, P, N, C, T = 0, [], [], [], []
        for p, n, c, t in parts:
            P.append(p), N.append(n), C.append(c[:, :3]), T.append(t + at)
            at += len(p)
        P, N, C, T = np.vstack(P) @ turn.T, np.vstack(N) @ turn.T, np.vstack(C), np.vstack(T)
        n = N[T].mean(1)
        n /= np.maximum(np.linalg.norm(n, axis=1, keepdims=True), 1e-9)
        light = np.array([-.45, .65, .6]) / np.linalg.norm([-.45, .65, .6])
        shade = .38 + .62 * np.clip(n @ light, 0, 1) + .12 * np.clip(n[:, 2], 0, 1)
        colour = (C[T].mean(1) * shade[:, None]).clip(0, 255).astype(int)
        for i in np.argsort(P[T][:, :, 2].mean(1)):
            if n[i, 2] < -.35:
                continue
            pts = " ".join(f"{cx + x * scale:.1f},{cy - y * scale:.1f}" for x, y, _ in P[T[i]])
            c = "#%02x%02x%02x" % tuple(colour[i])
            self.p.append(f'<polygon points="{pts}" fill="{c}" stroke="{c}" stroke-width="0.8"/>')


def rot(x=0, y=0, z=0):
    a, b, c = map(math.radians, (x, y, z))
    X = np.array([[1, 0, 0], [0, math.cos(a), -math.sin(a)], [0, math.sin(a), math.cos(a)]])
    Y = np.array([[math.cos(b), 0, math.sin(b)], [0, 1, 0], [-math.sin(b), 0, math.cos(b)]])
    Z = np.array([[math.cos(c), -math.sin(c), 0], [math.sin(c), math.cos(c), 0], [0, 0, 1]])
    return X @ Y @ Z


def shapes():
    """The movie's shapes, by name, turned back from Unity's left-handed axes."""
    b = open(os.path.join(HERE, "ttr_meshes.bin"), "rb").read()
    assert b[:4] == b"TTR1"
    o, out = 8, {}

    def take(dtype, n, shape):
        nonlocal o
        a = np.frombuffer(b, dtype, n, o).reshape(shape)
        o += a.nbytes
        return a
    for _ in range(struct.unpack("<i", b[4:8])[0]):
        k = int(take("<i4", 1, 1)[0])
        name = b[o:o + k].decode()
        o += k
        v, t = map(int, take("<i4", 2, 2))
        P, N, C, T = take("<f4", v * 3, (v, 3)), take("<f4", v * 3, (v, 3)), take("u1", v * 4, (v, 4)), take("<i4", t * 3, (t, 3))
        out[name] = (P * [1, 1, -1], N * [1, 1, -1], C.astype(float), T)
    return out


def ribbon(path):
    """A toy's ribbon model (.glb), its colours back from linear."""
    b = open(os.path.join(TOYS, path), "rb").read()
    n = struct.unpack("<I", b[12:16])[0]
    doc, data = json.loads(b[20:20 + n]), b[28 + n:]

    def get(i, dtype, k):
        a = doc["accessors"][i]
        v = doc["bufferViews"][a["bufferView"]]
        return np.frombuffer(data, dtype, a["count"] * k, v["byteOffset"]).reshape(-1, k)
    c = get(2, "u1", 4)[:, :3] / 255
    c = srgb(c)
    for copy in COLOUR.values():                  # the toys have a colour for each copy; here all are the movie's
        c[np.abs(c - copy).max(1) < 4] = rgb(WHOLE)
    return get(0, "<f4", 3), get(1, "<f4", 3), c, get(3, "<u4", 1).reshape(-1, 3)


def tinted(name, colour):
    """One of the movie's folded shapes turned from whole to another colour, as the movie does it."""
    P, N, C, T = M[name]
    C = C.copy()
    C[:, :3] = srgb(linear(C[:, :3]) * linear(rgb(colour)) / linear(rgb(WHOLE))).clip(0, 255)
    return P, N, C, T


def moved(part, by=(0, 0, 0), turn=None):
    P, N, C, T = part
    if turn is not None:
        P, N = P @ turn.T, N @ turn.T
    return P + np.array(by, float), N, C, T


def fibril(layers):
    """So many layers of the fibril, along x about its middle."""
    out = []
    for i in range(layers):
        k = i - (layers - 1) / 2
        out.append(moved(M["Fibril layer"], (k * 4.85, 0, 0), rot(x=-1.26 * k)))
    for k, side in ((-(layers - 1) / 2, -1), ((layers - 1) / 2, 1)):
        out.append(moved(M["Fibril end"], (k * 4.85 + side * .4, 0, 0), rot(x=-1.26 * k)))
    return out


# ------------------------------------------------------------------ 1. The disease
def disease():
    s = Svg("When a good protein goes wrong", "Transthyretin (TTR) and the amyloid diseases",
            "shapes: PDB 2QGB (transthyretin), 9PX6 (amyloid from a patient's heart, 2026) · Kelly lab, Scripps Research")
    s.rect(80, 240, 850, 400, CARD, WHOLE)
    s.model([M["Tetramer"]], rot(12, 25, 0), 250, 440, 3.6)
    s.text(430, 305, "Transthyretin", 44, WHOLE, "bold")
    s.lines(430, 360, ["Four copies of one protein,", "held together. Made mostly", "by the liver, it carries", "vitamin A (with a partner", "protein) and some thyroid", "hormone in our blood."], 32)
    s.rect(990, 240, 850, 400, CARD, ORANGE)
    s.model(fibril(30), rot(14, 38, 0), 1182, 440, 1.75)
    s.text(1370, 305, "Amyloid", 44, ORANGE, "bold")
    s.lines(1370, 360, ["Once apart, single copies", "can lose their shape and", "stack into fibrils: long,", "tough threads the body", "clears badly. They build", "up between our cells."], 32)
    s.arrow(938, 440, 984, 440, FG, 8, 28)
    cards = [("Heart", ["It stiffens, and pumps badly.", "Often with age and with", "ordinary transthyretin, or with", "a mutation such as V122I."]),
             ("Nerves", ["Numbness, pain and weakness,", "starting in the feet. Mostly", "inherited: V30M is the", "mutation seen most."]),
             ("Eye and brain", ["Clouded sight, and harm to", "the vessels round the brain.", "The eye and the brain make", "their own transthyretin."])]
    for i, (t, l) in enumerate(cards):
        x = 80 + i * 600
        s.rect(x, 680, 560, 290, "#241a1c", ORANGE, 3)
        s.text(x + 30, 742, t, 42, ORANGE, "bold")
        s.lines(x + 30, 796, l, 32)
    s.save(NAMES[0])


# ------------------------------------------------------------------ 2. The slow step
def slow_step():
    s = Svg("The slow step", "Jeffery Kelly's lab found where the trouble starts",
            "shapes: PDB 2QGB, 9PX6 · Hammarström, Schneider & Kelly, Science 293:2459 (2001); Hammarström et al., Science 299:713 (2003)")
    y = 400
    v = rot(12, 25, 0)
    s.model([M["Tetramer"]], v, 250, y, 3.0)
    s.model([tinted("Dimer 0", PAIR)], v, 690, y - 75, 3.0)
    s.model([tinted("Dimer 1", PAIR)], v, 690, y + 75, 3.0)
    for i, (dx, dy) in enumerate(((-52, -70), (52, -70), (-52, 70), (52, 70))):
        s.model([tinted(f"Copy {i}", SINGLE)], v, 1010 + dx, y + dy, 2.6)
    s.model([M["Misfolded"]], rot(10, 20, 0), 1290, y, 3.0)
    s.model(fibril(34), rot(14, 38, 0), 1665, y, 1.9)
    s.arrow(400, y, 565, y, GOLD, 14, 44)
    s.text(482, y - 62, "SLOW", 40, GOLD, "bold", "middle")
    for a, b in ((810, 885), (1130, 1205), (1372, 1447)):
        s.arrow(a, y, b, y, FG, 6, 24)
    for x, a, b, c in ((250, "four together", "safe", WHOLE), (690, "two pairs", "", PAIR), (1010, "single copies", "", SINGLE), (1290, "misfolded", "drawn, not a structure", ORANGE), (1665, "amyloid", "", ORANGE)):
        s.text(x, 590, a, 32, c, "bold", "middle")
        s.text(x, 626, b, 26, DIM, "normal", "middle")
    s.rect(80, 670, 850, 310, CARD, GOLD)
    s.text(110, 732, "Everything waits for one step", 42, GOLD, "bold")
    s.lines(110, 786, ["Amyloid can't form until the four copies come", "apart, and that takes longest. All that follows is", "fast. So the lab's idea: don't chase the amyloid,", "stop transthyretin from coming apart."], 34, step=46)
    s.rect(990, 670, 850, 310, CARD, LIME)
    s.text(1020, 732, "Nature had tried it: T119M", 42, LIME, "bold")
    s.lines(1020, 786, ["Some people carry the disease mutation V30M and", "stay well, for their other copy of the gene has a", "second change, T119M. One T119M copy or more", "among the four makes them hold together longer."], 34, step=46)
    s.save(NAMES[1])


# ------------------------------------------------------------------ 3. Tafamidis
def molecule(s, cx, cy, k):
    """Tafamidis drawn flat: a benzoxazole with an acid on one side and a ring with two chlorines on the other."""
    def hexagon(x, y, start):
        return [(x + k * math.cos(math.radians(start + 60 * i)), y + k * math.sin(math.radians(start + 60 * i))) for i in range(6)]

    def bond(a, b, double=None):
        s.line(*a, *b, LIME, 6)
        if double:
            (x1, y1), (x2, y2), (mx, my) = a, b, double
            f = .2
            q = [(x + (mx - x) * f, y + (my - y) * f) for x, y in ((x1, y1), (x2, y2))]
            s.line(*q[0], *q[1], LIME, 5)

    def label(p, t, colour, size=38):
        s.circle(p[0], p[1], size * .62, CARD)
        s.text(p[0], p[1] + size * .36, t, size, colour, "bold", "middle")
    # the benzoxazole's benzene ring, its right side shared with the five-membered ring
    A = hexagon(cx, cy, 30)                       # 0 lower right, 1 bottom, 2 lower left, 3 upper left, 4 top, 5 upper right
    for i in range(6):
        bond(A[i], A[(i + 1) % 6], (cx, cy) if i in (1, 3, 5) else None)
    r = k * .8506                                 # a regular pentagon on the shared side
    px = A[0][0] + k * .6882
    five = [(px + r * math.cos(math.radians(t)), cy + r * math.sin(math.radians(t))) for t in (-72, 0, 72)]
    N3, C2, O1 = five
    bond(A[5], N3), bond(N3, C2, (px, cy)), bond(C2, O1), bond(O1, A[0])
    B = hexagon(C2[0] + 2 * k, cy, 0)             # 3 points back at the benzoxazole
    bond(C2, B[3])
    for i in range(6):
        bond(B[i], B[(i + 1) % 6], (C2[0] + 2 * k, cy) if i in (0, 2, 4) else None)
    for i in (1, 5):                              # the 3 and 5 places
        d = (B[i][0] - C2[0] - 2 * k, B[i][1] - cy)
        p = (B[i][0] + d[0] * .95, B[i][1] + d[1] * .95)
        bond(B[i], p)
        label(p, "Cl", "#28c850")
    # the acid, on carbon 6 (across the ring from N's side, next but one to O's)
    c = (A[2][0] - k * .866, A[2][1] + k * .5)
    bond(A[2], c)
    o1, o2 = (c[0], c[1] + k), (c[0] - k * .866, c[1] - k * .5)
    bond(c, o1)
    s.line(c[0] + 12, c[1], o1[0] + 12, o1[1], LIME, 5)
    bond(c, o2)
    label(N3, "N", "#7f9cff"), label(O1, "O", "#ff6a50"), label(o1, "O", "#ff6a50"), label((o2[0] - 24, o2[1]), "HO", "#ff6a50")


def tafamidis():
    s = Svg("Tafamidis holds it together", "Two places to fit, between the two pairs",
            "structure: PDB 3TCT · Bulawa et al., PNAS 109:9629 (2012) · Kelly lab, scripps.edu/kelly · Berk et al., JAMA 310:2658 (2013)")
    s.rect(80, 230, 850, 500, CARD)
    s.model([R["tafamidis"]], rot(0, 0, 0), 505, 482, 6.3)
    s.text(110, 290, "one pair", 32, WHOLE, "bold")
    s.text(110, 700, "the other pair", 32, WHOLE, "bold")
    s.text(900, 700, "tafamidis, in both sites", 32, LIME, "bold", "end")
    s.rect(990, 230, 850, 500, CARD)
    s.text(1020, 290, "The drug: a small, flat molecule", 36, LIME, "bold")
    molecule(s, 1310, 505, 72)
    s.lines(80, 790, ["Transthyretin has two pockets for a thyroid hormone, and",
                      "in blood nearly all of them are empty. Tafamidis fits there",
                      "and grips both pairs at once, so they rarely come apart.",
                      "One in the first pocket is enough; the second binds about",
                      "100 times less tightly (about 2 and 200 nanomolar)."], 32, step=42)
    s.lines(990, 790, ["Designed and made in Jeffery Kelly's lab at Scripps",
                       "Research, and brought to patients by FoldRx, a company",
                       "Kelly helped start, and then by Pfizer."], 32, step=42)
    s.lines(990, 930, ["An older arthritis painkiller, diflunisal, fits the same", "pockets; it slowed the nerve disease in a trial (2013)."], 30, DIM, 40)
    s.save(NAMES[2])


# ------------------------------------------------------------------ 4. In patients
def patients():
    s = Svg("In patients", "What the trials found, and when the drug agencies said yes",
            "Razavi 2003 · Maurer et al., N. Engl. J. Med. 379:1007 (2018) · Coelho et al., Neurology 79:785 (2012) · European Medicines Agency; US FDA")
    x, y, w, h = 80, 240, 850, 740
    s.rect(x, y, w, h, CARD)
    s.text(x + 30, y + 62, "Amyloid of the heart: the 2018 trial", 40, FG, "bold")
    s.text(x + 30, y + 108, "441 patients followed for 30 months; how many died:", 30, DIM)
    base, top = y + 590, 420 / 50                 # px per percent
    for v in (0, 10, 20, 30, 40, 50):
        s.line(x + 110, base - v * top, x + w - 40, base - v * top, "#2b3a55", 2)
        s.text(x + 92, base - v * top + 10, f"{v}%", 26, DIM, "normal", "end")
    for cx, v, colour, a, b in ((x + 300, 42.9, ORANGE, "With a placebo", "76 of 177"), (x + 610, 29.5, LIME, "With tafamidis", "78 of 264")):
        s.rect(cx - 90, base - v * top, 180, v * top, colour, None, 0, 6)
        s.text(cx, base - v * top - 18, f"{v}%", 44, colour, "bold", "middle")
        s.text(cx, base + 46, a, 32, FG, "bold", "middle")
        s.text(cx, base + 84, b, 28, DIM, "normal", "middle")
    s.text(x + 30, y + h - 26, "Those taking it also went to hospital less for heart trouble.", 28, FG)
    X = 990
    s.text(X, 285, "The road there", 40, FG, "bold")
    s.line(X + 14, 330, X + 14, 724, DIM, 4)
    for i, (year, t) in enumerate((("2003", "First molecules of its family, in the lab"), ("2011", "Europe allows it for the nerve disease"),
                                   ("2012", "Its structure in transthyretin is published"), ("2018", "The heart trial succeeds"),
                                   ("2019", "US approval for the heart disease"), ("2020", "European approval for the heart disease"))):
        yy = 338 + i * 74
        s.circle(X + 14, yy, 12, LIME)
        s.text(X + 48, yy + 12, year, 34, LIME, "bold")
        s.text(X + 150, yy + 12, t, 32, FG)
    s.rect(X, 760, 850, 220, "#1d2b44", GOLD)
    s.text(X + 30, 812, "What it can't do", 38, GOLD, "bold")
    s.lines(X + 30, 858, ["It stops new amyloid; it doesn't clear what is there, so", "starting early matters. And the first nerve trial (2012)", "missed its main goals in the group as a whole."], 31, step=42)
    s.save(NAMES[3])


# ------------------------------------------------------------------ 5. The second generation
def second():
    s = Svg("The second generation", "Kelly lab project: “Developing second generation transthyretin kinetic stabilizers”",
            "scripps.edu/kelly · Tsai 2023 · Sinha 2020 · Wang, J. Med. Chem. 69:22942 (2026) · Sant'Anna 2016 · Penchala 2013")
    s.text(80, 262, "The goal: a pill whose medicine also reaches the eye and the brain, which make their own transthyretin.", 35, FG, "bold")
    # A head: blood on the left, the barrier, the brain on the right.
    x, y, w, h = 80, 300, 1760, 330
    wall = 900
    s.rect(x, y, wall - x, h, "#2a1a22", None, 0, 24)
    s.rect(wall, y, x + w - wall, h, "#17263f", None, 0, 24)
    s.text(x + 30, y + 50, "in the blood", 32, "#ff9a9a", "bold")
    s.text(x + w - 30, y + 50, "in the brain and its fluid", 32, BLUE, "bold", "end")
    for i in range(7):
        s.rect(wall - 22, y + 4 + i * 46.6, 44, 41, "#c98b6b", "#8a5a42", 3, 14)
    s.text(wall, y + h + 34, "the wall of the brain's blood vessels", 27, DIM, "normal", "middle")

    def pill(px, py, capped=False):
        s.p.append(f'<ellipse cx="{px}" cy="{py}" rx="25" ry="12" fill="{LIME}"/>')
        s.circle(px + 28, py - 8, 6, "#28aa3c"), s.circle(px + 28, py + 8, 6, "#28aa3c")
        if capped:
            s.circle(px - 32, py, 14, "#c88cff")
        else:
            s.circle(px - 28, py, 7, "#ff6a50")
    y1, y2 = y + 125, y + 250
    s.text(x + 30, y1 + 10, "Tafamidis", 34, LIME, "bold")
    for i in range(7):
        pill(x + 300 + (i % 4) * 95, y1 - 22 + (i // 4) * 44)
    s.arrow(wall - 115, y1, wall + 130, y1, LIME, 4, 20)
    pill(wall + 200, y1)
    s.text(wall + 260, y1 + 10, "only a little gets through", 32, FG)
    s.text(x + 30, y2 - 6, "Its amide, 1a", 34, "#c88cff", "bold")
    s.text(x + 30, y2 + 32, "one end covered", 26, DIM)
    for i in range(7):
        pill(x + 300 + (i % 4) * 95, y2 - 22 + (i // 4) * 44, True)
    s.arrow(wall - 115, y2, wall + 130, y2, "#c88cff", 14, 40)
    for i in range(6):
        pill(wall + 200 + (i % 3) * 95, y2 - 22 + (i // 3) * 44, True)
    s.text(wall + 460, y2 - 6, "gathers in the brains of mice", 32, FG)
    s.text(wall + 460, y2 + 32, "(and in mice is turned back into tafamidis)", 22, DIM)
    cw = 560
    for i, (t, c, l) in enumerate((
            ("Tafamidis itself", LIME, ["A little does reach the fluid round", "the brain. In samples of that fluid,", "125 nanomolar slowed transthyretin's", "falling apart by 42%, and 500 by 87%."]),
            ("Compound 1a", "#c88cff", ["A piperazine amide of tafamidis, from", "Rockefeller University and Kelly, 2020.", "It gets into the brains of mice well, and", "in mice is turned back into tafamidis.", "Tried in cells and in mice."]),
            ("Other stabilizers", GOLD, ["Pfizer's new series made to reach", "the brain's fluid (2026); tolcapone,", "a Parkinson's drug (Ventura lab);", "acoramidis, now a heart medicine."]))):
        X = 80 + i * 600
        s.rect(X, 700, cw, 285, CARD, c, 3)
        s.text(X + 26, 756, t, 38, c, "bold")
        s.lines(X + 26, 804, l, 30, step=40)
    s.save(NAMES[4])


NAMES = ["Transthyretin 1 - the disease", "Transthyretin 2 - the slow step", "Transthyretin 3 - tafamidis", "Transthyretin 4 - in patients",
         "Transthyretin 5 - the second generation"]
if __name__ == "__main__":
    OUT = sys.argv[1]
    os.makedirs(OUT, exist_ok=True)
    M = shapes()
    R = {"tafamidis": ribbon("Transthyretin tafamidis/transthyretin_tafamidis_3tct.glb")}
    for draw in (disease, slow_step, tafamidis, patients, second):
        draw()
    print("done")
