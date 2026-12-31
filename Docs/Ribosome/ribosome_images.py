"""Draws the four ribosome assembly Viewer slides for The Tunnel as SVG, then PNG with rsvg-convert (1920x1080).

    python3 ribosome_images.py <output folder> [assembly_map timing roads williamson]      (reads ribosome_meshes.bin beside it, from ribosome_meshes.py)

Our own diagrams; nothing is copied from a paper or a web page. The facts and where they are from are in README.md.
It borrows the drawing code of ../Transthyretin/ttr_images.py.
"""
import os, struct, sys
import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, os.path.join(HERE, "..", "Transthyretin"))
import ttr_images as T  # noqa: E402  (Svg, rot)
from ttr_images import Svg, rot, BG, FG, DIM, CARD  # noqa: E402

PRIMARY, SECONDARY, TERTIARY = "#e2483a", "#f4b228", "#408ce8"   # TunnelRibosome.k_BinderColours
GOLD = "#ffd76a"
# The order in the Viewer (Jamie Williamson first); NAMES[0..3] are still drawn as map, timing, roads, Williamson below.
NAMES = ["Ribosome 2 - the assembly map", "Ribosome 3 - timing each protein", "Ribosome 4 - many roads",
         "Ribosome 1 - Jamie Williamson"]
DOMAINS = ["5' domain", "Central domain", "3' major domain", "3' minor domain"]
CLASS = {"S4": 0, "S17": 0, "S20": 0, "S8": 0, "S15": 0, "S7": 0, "S16": 1, "S6": 1, "S18": 1, "S9": 1, "S13": 1, "S19": 1,
         "S5": 2, "S12": 2, "S11": 2, "S10": 2, "S14": 2, "S3": 2, "S2": 2, "S21": 2}
COLOURS = [PRIMARY, SECONDARY, TERTIARY]
# The order the movie goes in (TunnelRibosome.order): by binding time (slide 3), never before those it needs.
ORDER = ["S4", "S17", "S20", "S8", "S16", "S15", "S6", "S18", "S5", "S7", "S9", "S10", "S11", "S19", "S13", "S3", "S14",
         "S12", "S21", "S2"]
# Front: the side away from the large subunit, where most proteins are (the movie's default view).
FRONT = rot(-8, 180 + 18, 0)


def shapes():
    """The movie's meshes by name (right-handed again): points, normals, colours, triangles; and each domain apart, as the
    movie starts it (each ring moved by its apart offset, ribosome_meshes.bin's RIB2 apart shape)."""
    b = open(os.path.join(HERE, "ribosome_meshes.bin"), "rb").read()
    assert b[:4] == b"RIB2"
    o, out, loose = 8, {}, {}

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
        P, N, C, Tr = take("<f4", v * 3, (v, 3)), take("<f4", v * 3, (v, 3)), take("u1", v * 4, (v, 4)), take("<i4", t * 3, (t, 3))
        out[name] = (P * [1, 1, -1], N * [1, 1, -1], C.astype(float), Tr)
        assert int(take("<i4", 1, 1)[0]) == 0
    for _ in range(int(take("<i4", 1, 1)[0])):          # the places: name, 13 floats, domain
        k = int(take("<i4", 1, 1)[0])
        o += k + 13 * 4 + 4
    sides = int(take("<i4", 1, 1)[0])
    for name in DOMAINS:
        rings = int(take("<i4", 1, 1)[0])
        apart = take("<f4", rings * 3, (rings, 3)) * [1, 1, -1]
        take("<i4", rings * 3, (rings, 3))
        take("<f4", rings * 3, (rings, 3))
        P, N, C, Tr = out[name]
        loose[name] = (P + apart[np.arange(len(P)) // sides], N, C, Tr)
    return out, loose


def tinted(name, colour):
    P, N, C, Tr = M[name]
    C = np.tile(np.array(T.rgb(colour), float), (len(P), 1))
    return P, N, C, Tr


def subunit(proteins, domains=DOMAINS, loose=()):
    """The parts of the 30S to draw: some domains (some loose), and some proteins in their class's colour."""
    parts = [L[d] if d in loose else M[d] for d in domains]
    return parts + [tinted(p, COLOURS[CLASS[p]]) for p in proteins]


def legend(s, x, y, size=30):
    for i, (c, t) in enumerate(((PRIMARY, "primary: binds the rRNA by itself"), (SECONDARY, "secondary: needs a primary one first"),
                                (TERTIARY, "tertiary: needs a secondary one too"))):
        s.rect(x, y + i * size * 1.5 - size * .8, size, size, c, r=6)
        s.text(x + size * 1.5, y + i * size * 1.5, t, size)


# ------------------------------------------------------------------ 1. The assembly map
MAP = {  # where each protein's box is on the map: column (domain) and row (class)
    "S4": (0, 0), "S17": (1, 0), "S20": (2, 0), "S16": (1.5, 1), "S5": (0.6, 2), "S12": (1.8, 2),
    "S8": (3.4, 0), "S15": (4.6, 0), "S6:S18": (4.6, 1), "S11": (4.6, 2), "S21": (3.4, 2.9),
    "S7": (6.8, 0), "S9": (5.9, 1), "S13": (6.8, 1), "S19": (7.7, 1), "S10": (5.9, 2), "S14": (7.25, 2), "S3": (5.6, 2.9), "S2": (6.9, 2.9)}
ARROWS = [("S20", "S16"), ("S4", "S16"), ("S17", "S12"), ("S17", "S5"), ("S16", "S12"), ("S16", "S5"), ("S8", "S12"), ("S8", "S5"),
          ("S5", "S12"), ("S15", "S6:S18"), ("S6:S18", "S11"), ("S11", "S21"), ("S5", "S21"), ("S5", "S3"), ("S10", "S3"),
          ("S3", "S2"), ("S7", "S9"), ("S7", "S13"), ("S7", "S19"), ("S9", "S13"), ("S9", "S10"), ("S9", "S14"), ("S19", "S14")]


def assembly_map():
    s = Svg("The assembly map", "Which proteins need which, before they can bind the 16S rRNA",
            "Nomura's map (Mizushima & Nomura 1970; Held et al. 1974), as the Williamson lab draws it (Sashital et al., eLife 2014) · shape: PDB 7K00")
    s.rect(80, 230, 620, 760, CARD)
    s.lines(390, 290, ["The 30S subunit: one RNA (16S, 1542", "bases) and twenty proteins, S2 to S21"], 28, DIM, anchor="middle")
    s.model(subunit(CLASS), FRONT, 390, 590, 1.85)
    legend(s, 110, 870, 26)
    x0, y0, dx, dy = 840, 380, 116, 150
    s.rect(760, 230, 1080, 760, CARD)
    for i, (t, a, b, c) in enumerate((("5' domain: the body", 0, 2, "#b0bee2"), ("central: the platform", 3.4, 4.6, "#b2d6b6"),
                                      ("3' domain: the head", 5.6, 7.7, "#e2ccaa"))):
        s.text(x0 + (a + b) / 2 * dx + 40, 290, t, 28, c, "bold", "middle")
        s.line(x0 + a * dx - 6, 310, x0 + b * dx + 86, 310, c, 6)
    def box(name):
        col, row = MAP[name]
        return x0 + col * dx, y0 + row * dy
    for a, b in ARROWS:
        (xa, ya), (xb, yb) = box(a), box(b)
        if abs(ya - yb) < 1:
            s.arrow(xa + 82, ya + 22, xb - 4, yb + 22, DIM, 3, 14)
        else:
            s.arrow(xa + 40, ya + 52, xb + 40, yb - 4, DIM, 3, 14)
    for name, (col, row) in MAP.items():
        x, y = box(name)
        c = COLOURS[CLASS[name.split(":")[0]]]
        w = 130 if ":" in name else 80
        s.rect(x - (w - 80) / 2, y - 4, w, 52, c, r=10)
        s.text(x + 40, y + 34, name, 30, BG, "bold", "middle")
    for name in ("S4", "S17", "S20", "S8", "S15", "S7"):
        x, y = box(name)
        s.arrow(x + 40, 316, x + 40, y - 6, "#c8d0dc", 3, 12)
    s.text(800, 930, "S6 and S18 bind as a pair. S3, S12, S21 and S2 come last.", 24, DIM)
    s.text(800, 964, "S1 binds loosely and isn't on the map.", 24, DIM)
    s.save(NAMES[0])


# ------------------------------------------------------------------ 2. Timing each protein
RATES = {  # binding rate at 40 °C, per minute: Talkington et al. 2005, Fig. 2b groups and Fig. 3 (read off the figures).
           # The fastest group (20 or more) is drawn at 25; S6 and S10 at the middle of their groups.
    "S4": 25, "S8": 25, "S16": 25, "S17": 25, "S20": 25, "S6": 11, "S15": 9.5, "S18": 9, "S5": 2.2, "S9": 1.5, "S11": 1.3,
    "S10": 1.6, "S19": 1.2, "S13": 0.7, "S3": 0.4, "S12": 0.2, "S14": 0.25}


def timing():
    s = Svg("Timing each protein", "Pulse-chase and mass spectrometry: how fast each protein takes its place",
            "Talkington, Siuzdak & Williamson, Nature 438:628 (2005); rates read off its figures (40 °C, in the test tube)")
    s.rect(80, 230, 760, 760, CARD)
    s.text(110, 290, "How it works", 40, GOLD, "bold")
    steps = [("1", "Mix the 16S rRNA with its 20 proteins,", "all made with heavy nitrogen (¹⁵N)."),
             ("2", "After a while, flood it with the same", "proteins made with ordinary nitrogen."),
             ("3", "Let the subunits finish, then weigh", "their proteins in a mass spectrometer."),
             ("4", "A protein that was already bound is", "heavy; one that came later is light.")]
    for i, (n, a, b) in enumerate(steps):
        y = 360 + i * 150
        s.circle(130, y + 6, 30, GOLD)
        s.text(130, y + 18, n, 34, BG, "bold", "middle")
        s.lines(185, y, [a, b], 30)
    s.lines(110, 940, ["Repeat with longer waits: the heavy share grows,", "and how fast it grows is that protein's rate."], 26, DIM)
    # the rates, on a log scale
    x0, x1, top = 1000, 1780, 300
    def X(k):
        return x0 + (np.log10(k) - np.log10(0.1)) / (np.log10(40) - np.log10(0.1)) * (x1 - x0)
    s.rect(880, 230, 960, 760, CARD)
    s.text(910, 290, "Bound per minute (40 °C)", 40, GOLD, "bold")
    ordered = sorted(RATES, key=lambda p: -RATES[p])
    for i, p in enumerate(ordered):
        y = top + 50 + i * 29
        c = COLOURS[CLASS[p]]
        s.text(x0 - 20, y + 9, p, 23, c, "bold", "end")
        s.line(x0, y, X(RATES[p]), y, c, 14)
    s.text(X(25) + 14, top + 50 + 2 * 29 + 9, "20 or more", 23, DIM)
    for k in (0.1, 1, 10):
        s.line(X(k), top + 30, X(k), top + 530, "#3a4a66", 2)
        s.text(X(k), top + 562, f"{k:g}", 24, DIM, "normal", "middle")
    s.text(x1 + 40, top + 562, "a minute", 24, DIM, "normal", "end")
    s.lines(910, 920, ["About a hundredfold from first to last: body proteins first, head last.",
                       "Read off the paper's figures. No rate for S2, S7 and S21."], 25, DIM)
    s.save(NAMES[1])


# ------------------------------------------------------------------ 3. Many roads
def roads():
    s = Svg("Many roads to one subunit", "No single slow step: particles take parallel routes, and meet at the end",
            "Mulder et al., Science 330:673 (2010); Sashital et al., eLife 3:e04491 (2014) · drawn from PDB 7K00, not their maps")
    body = ["S4", "S16", "S17", "S20"]
    platform = ["S8", "S15", "S6", "S18", "S11"]
    stages = [("Body", "S4, S16, S17, S20", subunit(body, DOMAINS[:1])),
              ("Body and platform", "head just starting", subunit(body + platform + ["S5"], DOMAINS[:2] + [DOMAINS[2]], loose=[DOMAINS[2]])),
              ("Nearly there", "S2, S3, S12, S14 and S21 to come", subunit([p for p in CLASS if p not in ("S2", "S3", "S12", "S21", "S14")])),
              ("30S", "all twenty", subunit(CLASS))]
    for i, (t, u, parts) in enumerate(stages):
        x = 80 + i * 450
        s.rect(x, 230, 410, 470, CARD)
        s.model(parts, FRONT, x + 205, 458 if i == 1 else 440, 1.3)   # the loose head reaches higher
        s.text(x + 205, 640, t, 34, GOLD, "bold", "middle")
        s.text(x + 205, 680, u, 24, DIM, "normal", "middle")
        if i < 3:
            s.arrow(x + 412, 465, x + 448, 465, FG, 6, 20)
    s.rect(80, 730, 860, 250, CARD)
    s.text(110, 785, "Watched in the test tube (2010)", 34, GOLD, "bold")
    s.lines(110, 830, ["Over a million electron-microscope pictures of one", "assembly reaction, taken as it ran, sorted into 14", "kinds of particle in 4 groups: parallel routes,", "some of them dead ends. The box takes one route."], 28)
    s.rect(980, 730, 860, 250, CARD)
    s.text(1010, 785, "And in living cells (2014)", 34, GOLD, "bold")
    s.lines(1010, 830, ["Without the helper protein RimP the head hangs", "loose; without RimM it docks tilted. The head can", "be built before or after it is anchored."], 28)
    s.save(NAMES[2])


# ------------------------------------------------------------------ 4. Jamie Williamson
def williamson():
    s = Svg("Jamie Williamson", "How a ribosome builds itself, step by step: Scripps Research since 1998",
            "williamson.scripps.edu; scripps.edu/faculty/williamson; Scripps news 2005, 2008, 2010, 2015 · Davis et al., Cell 167:1610 (2016)")
    s.rect(80, 230, 860, 750, CARD)
    s.text(110, 290, "At Scripps Research", 40, GOLD, "bold")
    rows = [("1998", ["professor, from MIT (PhD Stanford, 1988)"]), ("2008", ["dean of graduate and postdoctoral studies"]),
            ("2015", ["also vice president for academic affairs;", "later executive vice president for", "research and academic affairs"]),
            ("now", ["chair, Integrative Structural and", "Computational Biology"])]
    y = 350
    for year, text in rows:
        s.text(110, y, year, 30, GOLD, "bold")
        s.lines(215, y, text, 30, step=42)
        y += 42 * len(text) + 22
    s.lines(110, y + 20, ["His lab's tools: pulse-chase mass spectrometry,", "and electron microscopy of half-built subunits."], 28, DIM, step=40)
    s.text(110, 960, "American Academy of Arts and Sciences, 2010", 24, DIM)
    s.rect(980, 230, 860, 750, CARD)
    s.text(1010, 290, "Why the order matters", 40, GOLD, "bold")
    s.lines(1010, 350, ["The ribosome makes every protein in the cell,",
                        "and many antibiotics work by jamming it.",
                        "A bacterium makes thousands of new ones each",
                        "time it divides, so how it builds them, and",
                        "where that can go wrong, is worth knowing.",
                        "",
                        "The same tools later took the large subunit",
                        "apart: cells short of one of its proteins left",
                        "13 half-built large subunits, seen by cryo-EM,",
                        "built in blocks along parallel routes (2016)."], 30, step=46)
    s.model(subunit(CLASS), FRONT, 1410, 880, 0.75)
    s.save(NAMES[3])


if __name__ == "__main__":
    T.OUT = sys.argv[1]
    os.makedirs(T.OUT, exist_ok=True)
    M, L = shapes()
    for draw in (assembly_map, timing, roads, williamson):
        if len(sys.argv) > 2 and draw.__name__ not in sys.argv[2:]:
            continue    # python3 ribosome_images.py <folder> timing roads   draws only those
        draw()
        print("drew", draw.__name__)
