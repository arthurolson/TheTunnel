"""Draws the four Piezo Viewer images for The Tunnel as SVG, then PNG with rsvg-convert (1920x1080).

    python3 piezo_images.py <output folder>      (reads piezo1_mesh.bin beside it, from make_mesh.py)

Our own diagrams. Facts, and where they are from (see sources.md):
- Nobel Prize in Physiology or Medicine 2021 press release (nobelprize.org, 4 Oct 2021): the prize's wording, the
  search for Piezo1 (a cell line that answers a poke with a micropipette, 72 candidate genes silenced one by one, the
  name from the Greek for pressure, Piezo2 found by its likeness), what the channels do, the laureates' biographies.
- Coste et al., Science 330:55 (2010): Neuro2A cells, a piezo-driven glass probe, siRNA knockdown, Fam38A; Na+, K+,
  Ca2+ and Mg2+ all pass, a slight preference for Ca2+; Piezo2 currents fade in about 7 ms.
- Coste et al., Nature 483:176 (2012): Piezo1 is itself the channel, about 1.2 million daltons.
- Wang et al., Nature 573:225 (2019), PDB 6KG7: Piezo2, three blades of 38 membrane-crossing helices (114), a dome
  28 nm across and 10 nm deep.
- Yang et al., Nature 604:377 (2022), PDB 7WLT and 7WLU: Piezo1 in a lipid membrane, curved and flattened; flattening
  bends the beam and lifts and turns the cap, which could open the pore; the flat one covers about 300 nm2 more.
- Ranade 2014 (touch), Woo 2015 (proprioception), Nonomura 2017 (breathing), Zeng 2018 (blood pressure, Piezo1 and
  Piezo2 together), Cahalan 2015 (red blood cells), Chesler 2016 (two people without working PIEZO2).
"""
import math, os, struct, subprocess, sys
import numpy as np

OUT = sys.argv[1]
HERE = os.path.dirname(os.path.abspath(__file__))
W, H = 1920, 1080
BG = "#0e1726"
FG = "#f2f4f8"
DIM = "#9aa7bd"
MEM = "#e9c46a"      # lipid heads
TAIL = "#8a7a52"     # lipid tails
NA = "#ffd24d"       # Na+
CA = "#7dff9a"       # Ca2+
SIG = "#ff6b6b"      # the nerve signal
P1 = "#5aa9ff"       # Piezo (blue blade)
FONT = "Helvetica Neue, Helvetica, Arial, sans-serif"


def esc(s):
    return s.replace("&", "&amp;").replace("<", "&lt;").replace(">", "&gt;")


class Svg:
    def __init__(self):
        self.p = [f'<svg xmlns="http://www.w3.org/2000/svg" width="{W}" height="{H}" viewBox="0 0 {W} {H}">',
                  f'<rect width="{W}" height="{H}" fill="{BG}"/>']

    def text(self, x, y, s, size=40, fill=FG, weight="normal", anchor="start", style="normal"):
        self.p.append(f'<text x="{x:.1f}" y="{y:.1f}" font-family="{FONT}" font-size="{size}" fill="{fill}" '
                      f'font-weight="{weight}" font-style="{style}" text-anchor="{anchor}">{esc(s)}</text>')

    def rich(self, x, y, parts, size=40, anchor="start"):
        spans = "".join(f'<tspan fill="{c}" font-weight="{w}">{esc(t)}</tspan>' for t, c, w in parts)
        self.p.append(f'<text x="{x:.1f}" y="{y:.1f}" font-family="{FONT}" font-size="{size}" text-anchor="{anchor}">{spans}</text>')

    def line(self, x1, y1, x2, y2, stroke=FG, width=5, cap="round", dash=None):
        d = f' stroke-dasharray="{dash}"' if dash else ""
        self.p.append(f'<line x1="{x1:.1f}" y1="{y1:.1f}" x2="{x2:.1f}" y2="{y2:.1f}" stroke="{stroke}" stroke-width="{width}" stroke-linecap="{cap}"{d}/>')

    def path(self, d, stroke=FG, width=5, fill="none", extra=""):
        self.p.append(f'<path d="{d}" fill="{fill}" stroke="{stroke}" stroke-width="{width}" stroke-linecap="round" stroke-linejoin="round" {extra}/>')

    def rect(self, x, y, w, h, fill="none", stroke=None, width=3, r=18):
        s = f' stroke="{stroke}" stroke-width="{width}"' if stroke else ""
        self.p.append(f'<rect x="{x}" y="{y}" width="{w}" height="{h}" rx="{r}" fill="{fill}"{s}/>')

    def circle(self, x, y, r, fill, stroke=None, width=3):
        s = f' stroke="{stroke}" stroke-width="{width}"' if stroke else ""
        self.p.append(f'<circle cx="{x:.1f}" cy="{y:.1f}" r="{r}" fill="{fill}"{s}/>')

    def arrow(self, x1, y1, x2, y2, colour=FG, width=6, head=24):
        a = math.atan2(y2 - y1, x2 - x1)
        bx, by = x2 - head * 0.8 * math.cos(a), y2 - head * 0.8 * math.sin(a)
        self.line(x1, y1, bx, by, colour, width)
        l = (x2 - head * math.cos(a) + head * 0.55 * math.sin(a), y2 - head * math.sin(a) - head * 0.55 * math.cos(a))
        r = (x2 - head * math.cos(a) - head * 0.55 * math.sin(a), y2 - head * math.sin(a) + head * 0.55 * math.cos(a))
        self.p.append(f'<polygon points="{x2:.1f},{y2:.1f} {l[0]:.1f},{l[1]:.1f} {r[0]:.1f},{r[1]:.1f}" fill="{colour}"/>')

    def raw(self, s):
        self.p.append(s)

    def save(self, name):
        self.p.append("</svg>")
        svg = os.path.join(OUT, name + ".svg")
        with open(svg, "w") as f:
            f.write("\n".join(self.p))
        subprocess.run(["rsvg-convert", svg, "-o", os.path.join(OUT, name + ".png")], check=True)
        os.remove(svg)


def header(s, title, subtitle):
    s.text(80, 120, title, 72, FG, "bold")
    s.text(80, 180, subtitle, 38, DIM)


def footer(s, text):
    s.text(80, H - 40, text, 24, DIM)


def ion(s, x, y, kind, r=17):
    colour = NA if kind == "Na" else CA
    s.circle(x, y, r, colour)
    s.text(x, y + r * 0.42, "+" if kind == "Na" else "2+", r * (1.1 if kind == "Na" else 0.9), BG, "bold", "middle")


# ------------------------------------------------------------------ the Piezo1 surface, drawn from the movie's mesh
def mesh():
    b = open(os.path.join(HERE, "piezo1_mesh.bin"), "rb").read()
    assert b[:4] == b"PZ02"
    nv, nt = struct.unpack("<ii", b[4:12])
    o = 12
    out = []
    for n, dt, shape in ((nv * 3, "<f4", (nv, 3)),) * 4 + ((nv * 4, "u1", (nv, 4)), (nt * 3, "<i4", (nt, 3))):
        a = np.frombuffer(b, dt, n, o).reshape(shape)
        o += a.nbytes
        out.append(a)
    return out  # position, delta, normal, normal delta, colour, triangles


def draw_mesh(s, flat, el, az, cx, cy, scale):
    """Paints the surface (back to front) seen from elevation el, turned az degrees, centred at cx, cy."""
    P, D, N, ND, C, T = mesh()
    Q, NN = (P + D, N + ND) if flat else (P, N)
    a, e = math.radians(az), math.radians(el)
    R1 = np.array([[math.cos(a), -math.sin(a), 0], [math.sin(a), math.cos(a), 0], [0, 0, 1]])
    R2 = np.array([[1, 0, 0], [0, math.cos(e), -math.sin(e)], [0, math.sin(e), math.cos(e)]])
    V = Q @ R1.T @ R2.T
    NV = NN @ R1.T @ R2.T
    tri = V[T]
    order = np.argsort(-tri[:, :, 1].mean(1))
    n = NV[T].mean(1)
    n /= np.linalg.norm(n, axis=1, keepdims=True)
    L = np.array([-0.4, -0.7, 0.6])
    L /= np.linalg.norm(L)
    shade = np.clip(n @ L, 0, 1) * 0.72 + 0.28
    col = (C[T].mean(1)[:, :3] * shade[:, None]).clip(0, 255).astype(int)
    for i in order:
        if n[i, 1] > 0.25:
            continue
        pts = " ".join(f"{cx + x * scale:.1f},{cy - z * scale:.1f}" for x, _, z in tri[i])
        r, g, bb = col[i]
        s.raw(f'<polygon points="{pts}" fill="rgb({r},{g},{bb})" stroke="rgb({r},{g},{bb})" stroke-width="0.7"/>')


# ------------------------------------------------------------------ 1. Feeling a touch
def touch():
    s = Svg()
    header(s, "How do we feel a touch?", "Nobel Prize in Physiology or Medicine 2021")
    # A fingertip pressing the skin; a nerve ending under it sends a signal.
    x0, y0 = 120, 300
    s.rect(x0, y0 + 230, 780, 300, "#3b2a2a", None, 0, 24)                    # skin
    s.rect(x0, y0 + 230, 780, 40, "#6d4c41", None, 0, 12)                     # its surface
    s.path(f"M {x0+300} {y0+40} Q {x0+300} {y0+250} {x0+390} {y0+262} Q {x0+480} {y0+250} {x0+480} {y0+40}",
           "#d7a98c", 6, "#c48b6c")                                            # fingertip
    s.arrow(x0 + 390, y0 - 20, x0 + 390, y0 + 90, FG, 8, 34)
    s.text(x0 + 420, y0 + 10, "a push", 36, FG, "bold")
    nerve = f"M {x0+390} {y0+300} C {x0+380} {y0+380} {x0+500} {y0+420} {x0+600} {y0+430} S {x0+760} {y0+470} {x0+840} {y0+450}"
    s.path(nerve, "#ffd6a5", 12)
    for dx in (-40, -14, 14, 40):                                              # the nerve ending's branches
        s.line(x0 + 390, y0 + 300, x0 + 390 + dx, y0 + 285, "#ffd6a5", 8)
    for i, x in enumerate((520, 610, 700, 790)):
        s.circle(x0 + x - 60, y0 + 425 + (8 if i % 2 else 0), 9, SIG)
    s.text(x0 + 560, y0 + 500, "an electrical signal runs to the brain", 30, SIG, "bold", "middle")
    s.text(x0 + 390, y0 + 610, "How does a push become an electrical signal?", 40, FG, "bold", "middle")
    s.text(x0 + 390, y0 + 660, "Until 2010 nobody knew which molecule did it.", 34, DIM, "normal", "middle")

    # The two laureates.
    x = 1000
    s.rect(x, 270, 840, 290, "#152238", "#ff9e64", 4)
    s.text(x + 30, 335, "David Julius", 48, "#ff9e64", "bold")
    s.text(x + 30, 380, "University of California, San Francisco", 30, DIM)
    s.text(x + 30, 440, "Used capsaicin, the burn of chili peppers,", 34, FG)
    s.text(x + 30, 485, "to find TRPV1: a sensor for painful heat", 34, FG)
    s.text(x + 30, 530, "in the nerve endings of the skin.", 34, FG)
    s.rect(x, 590, 840, 330, "#152238", P1, 4)
    s.text(x + 30, 655, "Ardem Patapoutian", 48, P1, "bold")
    s.text(x + 30, 700, "Scripps Research, La Jolla, California", 30, DIM)
    s.text(x + 30, 760, "Used cells that answer a poke to find", 34, FG)
    s.text(x + 30, 805, "Piezo1 and Piezo2: sensors for touch and", 34, FG)
    s.text(x + 30, 850, "pressure, in the skin and in our organs.", 34, FG)
    s.text(x + 30, 895, "Born 1967 in Beirut; at Scripps since 2000.", 28, DIM, "normal", "start", "italic")
    s.text(x, 975, "“for their discoveries of receptors for temperature and touch”", 32, FG, "normal", "start", "italic")
    footer(s, "The Tunnel · Scripps Research · our diagram · Nobel Prize press release, 4 October 2021")
    s.save("Piezo 1 - feeling a touch")


# ------------------------------------------------------------------ 2. Finding the gene
def finding():
    s = Svg()
    header(s, "Finding the touch sensor", "Patapoutian's lab, Scripps Research, 2010")
    steps = [
        ("1", "A cell that answers a poke", ["Mouse nerve-like cells (Neuro2A) give an electric", "current when a fine glass probe pokes them; a", "second glass pipette records it (patch clamp)."]),
        ("2", "72 suspects", ["Genes that might make the sensor: proteins", "that cross the cell membrane, as ion channels do."]),
        ("3", "Silence them one by one", ["Switch each gene off in turn (RNA interference),", "then poke and record again."]),
        ("4", "The one that matters", ["With one gene, Fam38A, silenced, the cells no longer", "answered the poke. It was renamed Piezo1, from the", "Greek píesi, pressure. Its look-alike, Piezo2, came next."]),
    ]
    y = 250
    for num, title, lines in steps:
        s.circle(120, y + 18, 32, P1)
        s.text(120, y + 31, num, 38, BG, "bold", "middle")
        s.text(176, y + 32, title, 40, P1, "bold")
        for j, t in enumerate(lines):
            s.text(176, y + 78 + j * 38, t, 30, FG)
        y += 92 + 38 * len(lines)

    # The 72 candidates, one lit; and the two recordings.
    gx, gy, cell = 1080, 280, 50
    s.text(gx, gy - 24, "72 candidate genes, tested one by one", 32, DIM)
    for i in range(72):
        r, c = divmod(i, 12)
        hit = i == 41
        s.rect(gx + c * cell, gy + r * cell, cell - 10, cell - 10, P1 if hit else "#24344f", "#ffffff" if hit else None, 4, 6)
    s.text(gx + 13 * cell - 10, gy + 3 * cell + 30, "Piezo1", 32, P1, "bold")

    def trace(x, y, w, colour, peak, label):
        s.line(x, y, x + w, y, "#3a4a66", 3)
        pts = []
        for i in range(101):
            t = i / 100 * w
            v = 0
            if t > w * 0.3:
                k = (t - w * 0.3) / (w * 0.06)
                v = peak * (1 - math.exp(-k * 3)) * math.exp(-max(0, k - 0.3) * 0.9)
            pts.append(f"{x + t:.1f},{y - v:.1f}")
        s.raw(f'<polyline points="{" ".join(pts)}" fill="none" stroke="{colour}" stroke-width="6" stroke-linejoin="round"/>')
        s.arrow(x + w * 0.3, y - 160, x + w * 0.3, y - 115, FG, 4, 18)
        s.text(x + w * 0.3 + 14, y - 135, "poke", 26, FG)
        s.text(x, y + 44, label, 30, colour, "bold")

    trace(1080, 800, 330, SIG, 120, "Normal: a current")
    trace(1480, 800, 330, DIM, 4, "Piezo1 silenced: none")
    s.text(1080, 910, "The current fades quickly even while the probe", 30, FG)
    s.text(1080, 950, "keeps pressing: the channel “adapts”.", 30, FG)
    footer(s, "The Tunnel · our diagram · Nobel Prize press release 2021; Coste et al., Science 330:55 (2010)")
    s.save("Piezo 2 - finding the gene")


def smooth(a, b, x):
    t = min(1.0, max(0.0, (x - a) / (b - a)))
    return t * t * (3 - 2 * t)


def middle(r, flat):
    """The membrane's middle (Å above the pore) at r Å from it, close to what make_mesh.py measures in 7WLT and 7WLU."""
    return 20 + 14 * smooth(40, 120, r) if flat else 32 + 50 * smooth(40, 125, r)


# ------------------------------------------------------------------ 3. A propeller in the membrane
def propeller():
    s = Svg()
    header(s, "A propeller in the membrane", "Piezo1: the shape of the channel decides when it opens")
    draw_mesh(s, False, 89, 0, 450, 660, 1.6)
    s.text(450, 930, "Piezo1 seen from outside the cell: three blades round", 30, FG, "normal", "middle")
    s.text(450, 970, "a central pore, a cap on top. Each colour is one copy.", 30, FG, "normal", "middle")

    def section(cx, cy, flat, title, colour):
        kx, kz = 1.75, 1.6  # px per Å
        def at(r, z):
            return cx + r * kx, cy - (z - 50) * kz
        s.text(cx, cy - 150, title, 38, colour, "bold", "middle")
        for side in (-1, 1):
            rs = list(range(40, 196, 4))
            band = [at(side * r, middle(r, flat)) for r in rs]
            s.raw(f'<polyline points="{" ".join(f"{x:.1f},{y:.1f}" for x, y in band)}" fill="none" stroke="{TAIL}" stroke-width="{40 * kz:.0f}" stroke-opacity="0.5"/>')
            for off in (20, -20):
                pts = [at(side * r, middle(r, flat) + off) for r in rs]
                s.raw(f'<polyline points="{" ".join(f"{x:.1f},{y:.1f}" for x, y in pts)}" fill="none" stroke="{MEM}" stroke-width="12" stroke-dasharray="1 10" stroke-linecap="round"/>')
            blade = [at(side * r, middle(r, flat)) for r in range(34, 112, 4)]
            s.raw(f'<polyline points="{" ".join(f"{x:.1f},{y:.1f}" for x, y in blade)}" fill="none" stroke="{P1}" stroke-width="26" stroke-linecap="round"/>')
        x, y = at(0, 80 if flat else 72)
        s.raw(f'<ellipse cx="{x:.1f}" cy="{y:.1f}" rx="52" ry="24" fill="#bcd6ff"/>')
        top, bottom = at(0, 48), at(0, -6)
        if flat:
            s.rect(cx - 18, top[1], 36, bottom[1] - top[1], "none", "#e8e8ee", 5, 10)
            for dy, kind in ((-46, "Na"), (6, "Ca"), (58, "Na"), (112, "Ca")):
                ion(s, cx, top[1] + 10 + dy, kind, 14)
            s.arrow(cx + 52, top[1] - 60, cx + 52, bottom[1] + 30, CA, 5, 20)
            s.text(cx + 72, bottom[1] + 30, "Na⁺, Ca²⁺ in", 28, CA, "bold")
        else:
            s.rect(cx - 14, top[1], 28, bottom[1] - top[1], "#e8e8ee", None, 0, 10)
            s.text(cx + 40, bottom[1] + 20, "pore shut", 28, DIM, "bold")
        s.text(cx - 340, cy - 105, "outside the cell", 24, DIM)
        s.text(cx - 340, cy + 125, "inside the cell", 24, DIM)

    section(1420, 390, False, "At rest: curved, closed", P1)
    section(1420, 790, True, "Membrane stretched: flat, open", CA)
    s.arrow(1840, 470, 1840, 640, FG, 6, 26)
    s.text(1820, 565, "stretch", 28, FG, "bold", "end")
    facts = ["Stretched, the blades flatten, the beam bends and the cap",
             "lifts and turns: this is thought to open the pore, and",
             "Na⁺ and Ca²⁺ rush into the cell. A nerve signal starts.",
             "Each blade crosses the membrane 38 times (in Piezo2),",
             "making a dome 28 nm across and 10 nm deep."]
    for j, t in enumerate(facts):
        s.text(80, 250 + j * 40, t, 30, FG if j < 3 else DIM)
    footer(s, "The Tunnel · our render of mouse Piezo1, PDB 7WLT, and shapes from 7WLT and 7WLU (Yang et al. 2022) · Piezo2: Wang et al. 2019 · Coste et al. 2010")
    s.save("Piezo 3 - the propeller")


# ------------------------------------------------------------------ 4. What it does for us
def uses():
    s = Svg()
    header(s, "What Piezo does for us", "Piezo channels sense force all over the body")
    cards = [
        ("Touch", P1, ["Piezo2 in skin nerve endings", "is the main sensor for light", "touch (mice, 2014)"]),
        ("Body position", P1, ["Piezo2 tells us where our", "limbs are and how they move", "(proprioception, 2015)"]),
        ("Breathing", CA, ["Piezo2 senses the lungs", "stretching as we breathe in", "(2017)"]),
        ("Blood pressure", SIG, ["Piezo1 and Piezo2 together", "sense the stretch of artery", "walls (2018)"]),
        ("Bladder", NA, ["Piezo channels help control", "the urinary bladder (Nobel", "press release, 2021)"]),
        ("Red blood cells", "#ff8a80", ["Piezo1 keeps red blood cells", "the right size as they are", "squeezed (2015)"]),
    ]
    cw, ch = 560, 250
    for i, (title, colour, lines) in enumerate(cards):
        x = 80 + (i % 3) * (cw + 40)
        y = 230 + (i // 3) * (ch + 22)
        s.rect(x, y, cw, ch, "#152238", colour, 4)
        s.text(x + 30, y + 62, title, 44, colour, "bold")
        for j, t in enumerate(lines):
            s.text(x + 30, y + 115 + j * 42, t, 32, FG)
    y = 790
    s.rect(80, y, 1760, 200, "#1d2b44", "#ffd76a", 4)
    s.text(110, y + 60, "People without working Piezo2", 42, "#ffd76a", "bold")
    s.text(110, y + 108, "Two young people with both copies of PIEZO2 broken could not tell touches apart and had almost no", 30, FG)
    s.text(110, y + 146, "sense of where their limbs were: they wobbled, worse with eyes closed, and their spines curved. Yet they", 30, FG)
    s.text(110, y + 184, "walked, talked and wrote, by watching what they did. (Chesler et al., New England Journal of Medicine, 2016)", 30, FG)
    footer(s, "The Tunnel · our diagram · Ranade 2014, Woo 2015, Cahalan 2015, Nonomura 2017, Zeng 2018 (Patapoutian lab); Nobel press release 2021")
    s.save("Piezo 4 - what it does for us")


os.makedirs(OUT, exist_ok=True)
touch(); finding(); propeller(); uses()
print("done")
