"""Draws the five Viewer images of the Andrew Ward segment (the stabilized SARS-CoV-2 spike) as SVG, then PNG with
rsvg-convert (1920x1080).

    python3 spike_images.py <output folder>      (reads spike_meshes.bin beside it, from spike_meshes.py)

Our own diagrams, with the movie's own shapes (PDB 6XKL, 6XRA, 1IGT) drawn flat; nothing is copied from a paper or a web
page. The facts and where they are from are in README.md. The drawing helpers are the transthyretin slides'
(../Transthyretin/ttr_images.py).
"""
import math, os, struct, sys
import numpy as np

sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "Transthyretin"))
import ttr_images as ti  # noqa: E402
from ttr_images import Svg, rot, FG, DIM, CARD, GOLD  # noqa: E402

HERE = os.path.dirname(os.path.abspath(__file__))
S1C, RBDC, S2C, POSTC = "#ec705c", "#f6c43e", "#5c80c4", "#7096d6"     # as in the movie (spike_meshes.py)
GREEN, PINK = "#56b078", "#ff40d9"                                     # antibodies; prolines
SCRIPPS = "#9fd3ff"


def shapes():
    """The movie's shapes, by name, turned back from Unity's left-handed axes; and the places after them."""
    b = open(os.path.join(HERE, "spike_meshes.bin"), "rb").read()
    assert b[:4] == b"SPK1"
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
    places = []
    for _ in range(3):
        f = take("<f4", 23, 23)
        places.append(dict(down=(f[0:3], f[3:7]), up=(f[7:10], f[10:14]), upInStructure=f[22] > .5))
    epitope = take("<f4", 6, 6)
    prolines = take("<f4", 54, (3, 6, 3)) * [1, 1, -1]
    tops = take("<f4", 3, 3)
    return out, places, prolines, tops


def quat(q):
    x, y, z, w = q
    return np.array([[1 - 2 * (y * y + z * z), 2 * (x * y - z * w), 2 * (x * z + y * w)],
                     [2 * (x * y + z * w), 1 - 2 * (x * x + z * z), 2 * (y * z - x * w)],
                     [2 * (x * z - y * w), 2 * (y * z + x * w), 1 - 2 * (x * x + y * y)]])


def placed(part, at, q):
    """A part moved as Unity would (its places are in Unity's axes), back in right-handed axes."""
    P, N, C, T = part
    M = np.diag([1., 1, -1])
    R = M @ quat(q) @ M
    return P @ R.T + np.asarray(at) * [1, 1, -1], N @ R.T, C, T


def spike(ups=(True, False, False)):
    """The prefusion spike: its three copies' S1 and S2, and each RBD up or down."""
    parts = [M[f"S1 {i}"] for i in range(3)] + [M[f"S2 {i}"] for i in range(3)]
    for i in range(3):
        at, q = PL[i]["up" if ups[i] else "down"]
        parts.append(placed(M["RBD"], at, q))
    return parts


def stalk_and(parts, stalk):
    """Parts lifted by the stalk's length, with the stalk under them."""
    return [ti.moved(p, (0, stalk, 0)) for p in parts] + [M["Stalk"] if stalk == 0 else ti.moved(M["Stalk"], (0, stalk, 0))]


def glow(s, x, y, r=9):
    s.circle(x, y, r * 2.2, PINK + "40")
    s.circle(x, y, r, PINK, "#ffffff", 2)


def project(points, turn, cx, cy, scale):
    P = np.asarray(points) @ turn.T
    return [(cx + p[0] * scale, cy - p[1] * scale) for p in P]


# ------------------------------------------------------------------ 1. A spring-loaded spike
def spring():
    s = Svg("A spring-loaded spike", "How SARS-CoV-2 gets into a cell, and why that makes a vaccine hard",
            "shapes: PDB 6XKL (prefusion; Hsieh et al. 2020) and 6XRA (postfusion; Cai et al., Science 369:1586, 2020)")
    v = rot(8, 30, 0)
    s.rect(80, 230, 1120, 600, CARD)
    s.model(stalk_and(spike(), 80), v, 330, 760, 1.62)
    s.model([M["Postfusion"]], v, 960, 760, 1.62)
    s.arrow(560, 520, 740, 520, GOLD, 12, 40)
    s.text(650, 480, "springs", 36, GOLD, "bold", "middle")
    s.text(330, 300, "prefusion", 40, FG, "bold", "middle")
    s.text(960, 300, "postfusion", 40, POSTC, "bold", "middle")
    s.line(110, 762, 1170, 762, "#b4a0c8", 10)
    s.text(1160, 806, "the virus's envelope", 26, DIM, "normal", "end")
    s.text(330, 345, "S1 on top, S2 below", 28, DIM, "normal", "middle")
    s.text(960, 345, "S1 gone, S2 refolded", 28, DIM, "normal", "middle")
    X = 1250
    for y, head, colour, lines in (
            (230, "S1 and its RBD", RBDC, ["S1 (coral) sits on top. Its receptor-binding", "domain (RBD, gold) swings up to grip the", "cell's receptor, ACE2."]),
            (440, "S2, a loaded spring", S2C, ["S2 (blue) holds energy, like a set trap. When", "S1 lets go, S2 refolds into a long rod that", "pulls the virus and the cell together."]),
            (650, "It springs by itself", POSTC, ["Purified spikes can turn postfusion with no", "cell near them, and rods like these were", "seen on inactivated virus particles."])):
        s.rect(X, y, 590, 190, CARD, colour, 3)
        s.text(X + 26, y + 52, head, 36, colour, "bold")
        s.lines(X + 26, y + 98, lines, 27, step=36)
    s.rect(80, 868, 1760, 150, "#1d2b44", GOLD)
    s.text(110, 920, "The problem for a vaccine", 38, GOLD, "bold")
    s.text(110, 972, "Antibodies that stop the virus mostly grip the prefusion shape; but the spike made by itself keeps springing.", 30)
    s.save(NAMES[0])


# ------------------------------------------------------------------ 2. Seeing the spike
def seeing():
    s = Svg("Seeing the spike", "Cryo-EM in Andrew Ward's lab at Scripps Research, with Jason McLellan and Barney Graham",
            "Kirchdoerfer, Nature 531:118 (2016) · Pallesen, PNAS 114:E7348 (2017) · Kirchdoerfer, Sci. Rep. 8:15701 (2018) · NIH TAB-3261")
    s.text(80, 270, "Cryo-electron microscopy: many thousands of pictures of single frozen molecules, sorted and averaged into a 3D shape.", 31, FG)
    X, top = 120, 330
    s.line(X, top, X, top + 520, DIM, 4)
    items = (("2016", "The first structure of a human coronavirus spike", "HKU1, a common-cold virus, 4.0 Å (PDB 5I08). S1 rests on S2 and", "holds it back: a spring held down. A start for designing vaccines."),
             ("2017", "Two prolines keep it in its first shape: 2P", "Designed for MERS-CoV, seen by cryo-EM (PDB 5W9H). Cells made", "more of it, all alike, and it raised strong antibody responses."),
             ("2018", "The same trick holds the SARS spike", "SARS-CoV 2P (PDB 6CRV): even bound to ACE2, or cut by trypsin,", "the stabilized spike did not change shape."))
    for i, (year, head, a, b) in enumerate(items):
        y = top + 20 + i * 175
        s.circle(X, y, 16, SCRIPPS)
        s.text(X + 40, y + 14, year, 40, SCRIPPS, "bold")
        s.text(X + 160, y + 14, head, 36, FG, "bold")
        s.text(X + 160, y + 62, a, 29, DIM)
        s.text(X + 160, y + 102, b, 29, DIM)
    s.rect(1220, 330, 620, 520, CARD, SCRIPPS, 3)
    s.text(1250, 386, "Who did what", 38, SCRIPPS, "bold")
    s.lines(1250, 438, ["Ward lab, Scripps Research:", "cryo-EM structures of the spikes"], 28, step=36)
    s.lines(1250, 532, ["McLellan lab (then at Dartmouth):", "structure-based design"], 28, step=36)
    s.lines(1250, 626, ["Graham lab, NIH Vaccine", "Research Center: vaccines, immunity"], 28, step=36)
    s.lines(1250, 734, ["The NIH's 2P patent names Graham first,", "with McLellan, Ward and nine others."], 26, DIM, 34)
    s.rect(80, 890, 1760, 120, "#1d2b44", GOLD)
    s.text(110, 940, "Ready before COVID-19", 36, GOLD, "bold")
    s.text(110, 988, "When SARS-CoV-2 appeared in January 2020, the way to hold its spike still was already known.", 30)
    s.save(NAMES[1])


# ------------------------------------------------------------------ 3. Two prolines
def prolines():
    s = Svg("Two prolines lock the spring", "2P: K986P and V987P, at the turn S2 must straighten to spring",
            "Hsieh et al., Science 369:1501 (2020), PDB 6XKL · Wrapp et al., Science 367:1260 (2020), PDB 6VSB · Pallesen et al. 2017")
    # The turn, drawn: native (helix, turn, helix) straightens; with two prolines it can't.
    def helix(x1, y1, x2, y2, colour, turns=7, amp=16):
        n = 80
        pts = []
        dx, dy = x2 - x1, y2 - y1
        L = math.hypot(dx, dy)
        ux, uy = dx / L, dy / L
        for i in range(n + 1):
            t = i / n
            w = amp * math.sin(t * turns * 2 * math.pi)
            pts.append((x1 + dx * t - uy * w, y1 + dy * t + ux * w))
        s.path("M " + " L ".join(f"{x:.1f},{y:.1f}" for x, y in pts), colour, 9)
    s.rect(80, 230, 860, 420, CARD)
    s.text(110, 285, "The native spike", 38, FG, "bold")
    helix(140, 560, 330, 380, S2C, 5)                # HR1
    s.path("M 330,380 Q 370,330 410,380", FG, 9)     # the turn
    helix(410, 380, 520, 560, S2C, 4)                # central helix
    s.text(200, 610, "HR1", 28, DIM, "normal", "middle")
    s.text(500, 610, "central helix", 28, DIM, "normal", "middle")
    s.arrow(560, 470, 650, 470, GOLD, 9, 30)
    helix(670, 300, 890, 300, S2C, 9, 14)
    s.text(780, 380, "one long helix:", 28, FG, "normal", "middle")
    s.text(780, 414, "the spring has gone off", 28, FG, "normal", "middle")
    s.rect(980, 230, 860, 420, CARD, PINK, 3)
    s.text(1010, 285, "With 2P", 38, PINK, "bold")
    helix(1040, 560, 1230, 380, S2C, 5)
    s.path("M 1230,380 Q 1270,330 1310,380", FG, 9)
    helix(1310, 380, 1420, 560, S2C, 4)
    glow(s, 1252, 352, 13), glow(s, 1288, 352, 13)
    s.text(1270, 312, "K986P  V987P", 28, PINK, "bold", "middle")
    s.arrow(1460, 470, 1550, 470, DIM, 9, 30)
    s.line(1478, 440, 1530, 500, "#ff5a5a", 9), s.line(1478, 500, 1530, 440, "#ff5a5a", 9)
    s.lines(1580, 450, ["A proline breaks", "a helix, so the", "turn stays a turn."], 28, step=38)
    # The real spike, its prolines glowing through it.
    s.rect(80, 690, 560, 320, CARD)
    v = rot(5, 30, 0)
    parts = spike()
    s.model(parts, v, 360, 990, 1.3)
    for copy in range(3):
        for k, (x, y) in enumerate(project(PRO[copy], v, 360, 990, 1.3)):
            glow(s, x, y, 7 if k < 2 else 5)
    s.text(110, 735, "In the spike: inside, under S1", 28, PINK, "bold")
    s.lines(680, 730, ["MERS-CoV, SARS-CoV, SARS-CoV-2: two prolines in the same", "place hold each spike in its first shape. The SARS-CoV-2 spike", "with 2P was the first one seen, in February 2020 (6VSB)."], 29, step=38)
    s.rect(680, 860, 1160, 150, "#1d2b44", PINK, 3)
    s.text(710, 908, "HexaPro: four more (F817P, A892P, A899P, A942P)", 32, PINK, "bold")
    s.lines(710, 952, ["McLellan lab, 2020: cells make about 10 times as much, about 5 °C more heat-stable,", "and it keeps its shape for 2 days at room temperature or 3 freezes and thaws."], 26, FG, 34)
    s.save(NAMES[2])


# ------------------------------------------------------------------ 4. In the vaccines
def vaccines():
    s = Svg("In the vaccines", "Three of the COVID-19 vaccines carry the spike with 2P",
            "Corbett, Nature 586:567 (2020) · Vogel, Nature 592:283 (2021) · Bangaru, Science 370:1089 (2020), PDB 7JJI · Scripps news, 2020")
    cards = (("Moderna", "mRNA-1273", ["Messenger RNA for the spike", "with 2P. Our cells make the", "spike and show it to the", "immune system."]),
             ("Pfizer and BioNTech", "BNT162b2", ["Messenger RNA for the whole", "spike, membrane anchor and", "all, held in its first shape", "by K986P and V987P."]),
             ("Novavax", "NVX-CoV2373", ["The spike protein itself, with", "2P, made in insect cells.", "Ward's lab looked at it by", "cryo-EM: see below."]))
    for i, (who, name, lines) in enumerate(cards):
        x = 80 + i * 600
        s.rect(x, 230, 560, 370, CARD, PINK, 3)
        s.text(x + 28, 290, who, 38, FG, "bold")
        s.text(x + 28, 336, name, 32, PINK, "bold")
        s.lines(x + 28, 396, lines, 30, step=42)
    s.rect(80, 640, 1100, 370, CARD, SCRIPPS, 3)
    s.text(110, 696, "Is the vaccine's spike the right shape?", 38, SCRIPPS, "bold")
    s.lines(110, 750, ["Ward's lab, with Novavax (2020): the full-length", "spike in the vaccine is in its prefusion shape,", "with only small differences in S1 from the", "spikes seen before. Its trimers also gather in", "twos and threes."], 30, step=42)
    v = rot(8, 30, 0)
    s.model(spike(), v, 960, 975, 1.4)
    for copy in range(3):
        for x, y in project(PRO[copy][:2], v, 960, 975, 1.4):
            glow(s, x, y, 6)
    s.rect(1220, 640, 620, 370, "#1d2b44", GOLD)
    s.text(1250, 696, "Two kinds of vaccine", 36, GOLD, "bold")
    s.lines(1250, 748, ["mRNA: the body makes", "the spike from the recipe.", "Protein: the spike is", "made first and injected.", "In both, 2P holds it still."], 30, step=42)
    s.save(NAMES[3])


# ------------------------------------------------------------------ 5. Antibodies show the way
def antibodies():
    s = Svg("Antibodies show the way", "Where the body's antibodies grip the spike guides the next antigens",
            "Brouwer et al., Science 369:643 (2020) · Torres et al., PNAS 119:e2120976119 (2022) · Bangaru et al., Cell Rep. 44:115986 (2025)")
    s.rect(80, 230, 700, 780, CARD)
    v = rot(8, 30, 0)
    s.model(stalk_and(spike((True, False, False)), 80), v, 430, 980, 2.3)
    s.model([M["IgG"]], rot(0, 0, 200), 230, 430, 1.05)
    s.model([M["IgG"]], rot(0, 0, 130), 650, 580, 1.05)
    s.arrow(300, 470, 400, 520, GREEN, 6, 22)
    s.arrow(610, 620, 560, 700, GREEN, 6, 22)
    s.text(110, 290, "an IgG antibody (PDB 1IGT)", 28, GREEN, "bold")
    s.text(470, 382, "RBD", 30, RBDC, "bold", "middle")
    s.text(560, 740, "NTD", 30, S1C, "bold")
    X = 820
    for y, head, lines in (
            (230, "Antibodies from patients (2020)", ["With Rogier Sanders and Marit van Gils (Amsterdam):", "antibodies from three people who had COVID-19.", "The Ward lab's electron microscopy showed them", "gripping several different places on the spike."]),
            (490, "A very strong one, J08 (2022)", ["It grips high on the RBD's ridge, away from most", "of the mutations in the variants, and still binds", "most of them tightly."]),
            (710, "What vaccines teach the body (2025)", ["The lab maps the antibodies in the blood of people", "given the Moderna or Novavax vaccine: many grip the", "N-terminal domain (NTD), not only the RBD. That shows", "which parts of an antigen to keep, hide or change."])):
        s.rect(X, y, 1020, 240 if y != 490 else 190, CARD, GREEN, 3)
        s.text(X + 28, y + 52, head, 36, GREEN, "bold")
        s.lines(X + 28, y + 98, lines, 28, step=36)
    s.save(NAMES[4])


NAMES = ["Spike 1 - a spring-loaded spike", "Spike 2 - seeing the spike", "Spike 3 - two prolines", "Spike 4 - in the vaccines",
         "Spike 5 - antibodies show the way"]
if __name__ == "__main__":
    ti.OUT = sys.argv[1]
    os.makedirs(ti.OUT, exist_ok=True)
    M, PL, PRO, TOPS = shapes()
    for draw in (spring, seeing, prolines, vaccines, antibodies):
        draw()
    print("done")
