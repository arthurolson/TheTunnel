"""Draws the four click chemistry Viewer images for The Tunnel as SVG, then PNG with rsvg-convert.
Our own diagrams; every fact is from the Nobel 2022 press release, popular information and scientific background,
the Scripps news page, and the papers' PubMed/Crossref records (see click-chemistry-plan.md)."""
import math, subprocess, sys, os

OUT = sys.argv[1]
W, H = 1920, 1080
BG = "#0e1726"
FG = "#f2f4f8"
DIM = "#9aa7bd"
AZ = "#6f9bff"      # azide (nitrogen blue)
AL = "#ffb347"      # alkyne
CU = "#e08a4f"      # copper
TZ = "#5ad19a"      # triazole
SP = "#e07ad8"      # strain (Bertozzi)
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
    def line(self, x1, y1, x2, y2, stroke=FG, width=5, cap="round"):
        self.p.append(f'<line x1="{x1:.1f}" y1="{y1:.1f}" x2="{x2:.1f}" y2="{y2:.1f}" stroke="{stroke}" stroke-width="{width}" stroke-linecap="{cap}"/>')
    def rect(self, x, y, w, h, fill="none", stroke=None, width=3, r=18):
        s = f' stroke="{stroke}" stroke-width="{width}"' if stroke else ""
        self.p.append(f'<rect x="{x}" y="{y}" width="{w}" height="{h}" rx="{r}" fill="{fill}"{s}/>')
    def circle(self, x, y, r, fill, stroke=None, width=3):
        s = f' stroke="{stroke}" stroke-width="{width}"' if stroke else ""
        self.p.append(f'<circle cx="{x:.1f}" cy="{y:.1f}" r="{r}" fill="{fill}"{s}/>')
    def arrow(self, x1, y, x2, colour=FG, width=6):
        self.line(x1, y, x2 - 18, y, colour, width)
        self.p.append(f'<polygon points="{x2},{y} {x2-26},{y-14} {x2-26},{y+14}" fill="{colour}"/>')
    def raw(self, s):
        self.p.append(s)
    def save(self, name):
        self.p.append("</svg>")
        svg = os.path.join(OUT, name + ".svg")
        with open(svg, "w") as f:
            f.write("\n".join(self.p))
        subprocess.run(["rsvg-convert", svg, "-o", os.path.join(OUT, name + ".png")], check=True)

def header(s, title, subtitle):
    s.text(80, 120, title, 72, FG, "bold")
    s.text(80, 180, subtitle, 38, DIM)

def footer(s, text):
    s.text(80, H - 40, text, 24, DIM)

def bond(s, a, b, colour, double=False, triple=False, inner=None, w=5):
    (x1, y1), (x2, y2) = a, b
    s.line(x1, y1, x2, y2, colour, w)
    if triple or double:
        dx, dy = x2 - x1, y2 - y1
        L = math.hypot(dx, dy)
        nx, ny = -dy / L * 11, dx / L * 11
        if inner is not None:  # second line toward the ring's middle, a little shorter
            cx, cy = inner
            if (cx - x1) * nx + (cy - y1) * ny < 0:
                nx, ny = -nx, -ny
            k = 0.16
            s.line(x1 + dx * k + nx, y1 + dy * k + ny, x2 - dx * k + nx, y2 - dy * k + ny, colour, w)
        else:
            s.line(x1 + nx, y1 + ny, x2 + nx, y2 + ny, colour, w)
            if triple:
                s.line(x1 - nx, y1 - ny, x2 - nx, y2 - ny, colour, w)

def atom(s, x, y, label, colour, size=40):
    s.circle(x, y, size * 0.62, BG)
    s.text(x, y + size * 0.36, label, size, colour, "bold", "middle")

def triazole(s, cx, cy, r, r_at="C4", colour=TZ, label_r="R", label_r2="R′", turn=0, sub=55):
    """A 1,2,3-triazole ring: N1 left, N2 upper left, N3 upper right, C4 right, C5 bottom (before turning by 'turn'
    degrees clockwise). R on N1; R′ on C4 (the 1,4 isomer) or on C5 (the 1,5 isomer). The H on the other carbon is
    left implicit, as chemists draw it."""
    ang = {k: a + turn for k, a in {"N1": 162, "N2": 234, "N3": 306, "C4": 18, "C5": 90}.items()}
    p = {k: (cx + r * math.cos(math.radians(a)), cy + r * math.sin(math.radians(a))) for k, a in ang.items()}
    order = ["N1", "N2", "N3", "C4", "C5"]
    for i in range(5):
        a, b = order[i], order[(i + 1) % 5]
        dbl = (a, b) in (("N2", "N3"), ("C4", "C5"))
        bond(s, p[a], p[b], colour, double=dbl, inner=(cx, cy))
    def out(k, length):
        a = math.radians(ang[k])
        return (cx + (r + length) * math.cos(a), cy + (r + length) * math.sin(a)), math.cos(a), math.sin(a)
    for k, label, c in (("N1", label_r, AZ), (r_at, label_r2, AL)):
        (x, y), ux, uy = out(k, sub)
        s.line(*p[k], x, y, FG, 5)
        anchor = "end" if ux < -0.3 else "start" if ux > 0.3 else "middle"
        s.text(x + 14 * ux, y + 14 + 26 * max(0, uy) * (1 if anchor == "middle" else 0.4), label, 40, c, "bold", anchor)
    for k in ("N1", "N2", "N3"):
        atom(s, *p[k], "N", AZ, 36)
    for k, n in (("N1", "1"), ("N2", "2"), ("N3", "3"), ("C4", "4"), ("C5", "5")):
        a = math.radians(ang[k])
        s.text(cx + (r - 28) * math.cos(a), cy + (r - 28) * math.sin(a) + 9, n, 24, DIM, "normal", "middle")

def azide(s, x, y, size=44):
    s.rich(x, y, [("R", AZ, "bold"), ("–N=N⁺=N⁻", AZ, "bold")], size)

def alkyne(s, x, y, size=44):
    s.rich(x, y, [("R′", AL, "bold"), ("–C≡C–H", AL, "bold")], size)

# ---------------------------------------------------------------- 1. The idea
def idea():
    s = Svg()
    header(s, "Click chemistry", "K. Barry Sharpless, Scripps Research  ·  “a few good reactions”")
    # Two building blocks snapping together like a belt buckle.
    s.rect(110, 300, 300, 170, "#1d2b44", AZ, 6)
    s.text(260, 400, "building block", 34, FG, "normal", "middle")
    s.rect(560, 300, 300, 170, "#1d2b44", AL, 6)
    s.text(710, 400, "building block", 34, FG, "normal", "middle")
    s.raw(f'<polygon points="410,350 470,385 410,420" fill="{AZ}"/>')
    s.raw(f'<path d="M560,345 L500,345 L500,425 L560,425" fill="none" stroke="{AL}" stroke-width="8"/>')
    s.text(485, 530, "click!", 64, TZ, "bold", "middle")
    s.text(485, 600, "Small pieces with a strong urge", 34, FG, "normal", "middle")
    s.text(485, 645, "to join, linked through nitrogen", 34, FG, "normal", "middle")
    s.text(485, 690, "or oxygen, snap together like", 34, FG, "normal", "middle")
    s.text(485, 735, "a belt buckle: only one way, for good.", 34, FG, "normal", "middle")
    s.text(485, 820, "Simple pieces, endless combinations:", 32, DIM, "normal", "middle")
    s.text(485, 862, "new molecules that do the job.", 32, DIM, "normal", "middle")
    # The criteria.
    x = 1000
    s.text(x, 290, "What makes a reaction “click”", 46, TZ, "bold")
    items = [
        "Modular and wide in scope",
        "Very high yields",
        "Simple conditions; no solvent, or a benign one",
        "Only harmless by-products, easy to remove",
        "Gives a single product",
        "A strong driving force (over 20 kcal/mol):",
        "     fast, all the way to the end",
        "Ideally not bothered by water or oxygen",
    ]
    y = 370
    for t in items:
        if not t.startswith("     "):
            s.circle(x + 14, y - 13, 9, TZ)
        s.text(x + 44, y, t.strip(), 38, FG)
        y += 66
    s.text(x, y + 30, "Kolb, Finn & Sharpless, Angew. Chem. Int. Ed. 40, 2004 (2001)", 28, DIM, "normal", "start", "italic")
    footer(s, "The Tunnel · Scripps Research · our diagram · criteria as summarized in the Nobel Committee's scientific background (2022)")
    s.save("Click 1 - the idea")

# ---------------------------------------------------------------- 2. Timeline
def timeline():
    s = Svg()
    header(s, "Click chemistry: a timeline", "From a slow reaction to two Nobel Prizes")
    events = [
        ("1961–63", "Rolf Huisgen: azides and alkynes join into triazoles, but slowly, with heat, as a mixture", DIM),
        ("1999", "Sharpless and Hartmuth Kolb present “click chemistry” at an American Chemical Society meeting", TZ),
        ("2000", "Carolyn Bertozzi tags sugars on living cells with azides (a modified Staudinger reaction)", SP),
        ("2001", "Kolb, Finn & Sharpless: “Click chemistry: diverse chemical function from a few good reactions”", TZ),
        ("2001", "Sharpless: Nobel Prize in Chemistry, for chirally catalysed oxidation reactions", "#ffd76a"),
        ("2001–02", "Morten Meldal finds copper(I) makes azide and alkyne click at room temperature (published 2002)", CU),
        ("2002", "Sharpless, Valery Fokin and co-workers, independently: the copper reaction, in water", CU),
        ("2002", "Click in situ: the enzyme acetylcholinesterase builds its own femtomolar inhibitor", TZ),
        ("2004", "Bertozzi: copper-free click with a strained ring (copper is toxic to living things)", SP),
        ("2008", "Copper-free click follows sugars in developing zebrafish", SP),
        ("2014", "SuFEx, sulfur(VI) fluoride exchange: “another good reaction for click chemistry”", TZ),
        ("2022", "Nobel Prize in Chemistry: Bertozzi, Meldal and Sharpless, for click and bioorthogonal chemistry", "#ffd76a"),
    ]
    x0, y0, dy = 300, 270, 63
    s.line(x0, y0 - 30, x0, y0 + dy * (len(events) - 1) + 10, "#3a4a66", 6)
    for i, (year, what, colour) in enumerate(events):
        y = y0 + dy * i
        s.circle(x0, y - 12, 13, colour)
        s.text(x0 - 34, y, year, 36, colour, "bold", "end")
        s.text(x0 + 36, y, what, 33, FG)
    footer(s, "The Tunnel · Scripps Research · our diagram · sources: nobelprize.org (2001, 2022), Nobel scientific background 2022, Dong et al. 2014")
    s.save("Click 2 - timeline")

# ---------------------------------------------------------------- 3. The reaction
def reaction():
    s = Svg()
    header(s, "The click reaction", "An azide and an alkyne join into a ring of three nitrogens and two carbons: a 1,2,3-triazole")
    ys = (330, 600, 870)
    for y in ys:
        s.rect(50, y - 125, W - 100, 250, "#152238", "#26344f", 3)
    def reactants(y, partner=True):
        azide(s, 90, y - 25)
        s.text(250, y + 40, "+", 50, FG, "bold", "middle")
        if partner:
            alkyne(s, 90, y + 95)
    # Row 1: heat, a mixture.
    y = ys[0]
    reactants(y)
    s.arrow(440, y, 680, DIM); s.text(560, y - 25, "heat, hours to days", 28, DIM, "normal", "middle")
    triazole(s, 860, y - 5, 55, "C4"); s.text(860, y + 105, "1,4", 32, FG, "bold", "middle")
    s.text(1040, y + 12, "+", 50, FG, "bold", "middle")
    triazole(s, 1200, y - 15, 55, "C5", turn=-36); s.text(1200, y + 105, "1,5", 32, FG, "bold", "middle")
    s.text(1430, y - 40, "A mixture of two", 34, FG, "bold"); s.text(1430, y + 5, "isomers, often", 34, FG); s.text(1430, y + 50, "near 1 : 1", 34, FG)
    s.text(1430, y + 100, "Huisgen, 1960s", 26, DIM, "normal", "start", "italic")
    # Row 2: copper.
    y = ys[1]
    reactants(y)
    s.arrow(440, y, 680, CU, 8)
    s.circle(530, y - 50, 26, CU); s.text(530, y - 40, "Cu", 26, BG, "bold", "middle")
    s.circle(590, y - 50, 26, CU); s.text(590, y - 40, "Cu", 26, BG, "bold", "middle")
    s.text(560, y + 45, "copper(I), room", 26, CU, "normal", "middle"); s.text(560, y + 78, "temperature, water", 26, CU, "normal", "middle")
    triazole(s, 860, y - 5, 55, "C4"); s.text(860, y + 105, "1,4 only", 32, TZ, "bold", "middle")
    s.text(1170, y - 50, "CuAAC: the “crown jewel” of click", 34, CU, "bold")
    s.text(1170, y - 5, "Up to 10⁷ times faster; one isomer only", 34, FG)
    s.text(1170, y + 40, "Two copper atoms work together", 32, FG)
    s.text(1170, y + 92, "Meldal; Sharpless & Fokin, 2002 · Fokin and co-workers, 2013", 26, DIM, "normal", "start", "italic")
    # Row 3: no copper, a strained ring.
    y = ys[2]
    reactants(y, partner=False)
    cx, cy, r = 340, y + 45, 46
    pts = [(cx + r * math.cos(math.radians(22.5 + 45 * i)), cy + r * math.sin(math.radians(22.5 + 45 * i))) for i in range(8)]
    for i in range(8):
        bond(s, pts[i], pts[(i + 1) % 8], SP, triple=(i == 1), w=5)
    s.text(170, y + 108, "a cyclooctyne", 26, SP, "normal", "middle")
    s.arrow(440, y, 680, SP, 8); s.text(560, y - 25, "no copper", 28, SP, "normal", "middle")
    s.text(560, y + 45, "ring strain", 26, SP, "normal", "middle"); s.text(560, y + 78, "drives it", 26, SP, "normal", "middle")
    s.text(860, y - 5, "a triazole", 32, TZ, "bold", "middle"); s.text(860, y + 35, "fused to", 32, TZ, "bold", "middle"); s.text(860, y + 75, "the 8-ring", 32, TZ, "bold", "middle")
    s.text(1170, y - 50, "Bioorthogonal: works inside cells", 34, SP, "bold")
    s.text(1170, y - 5, "without disturbing their own chemistry", 34, FG)
    s.text(1170, y + 40, "(copper is toxic to living things)", 32, FG)
    s.text(1170, y + 92, "Agard, Prescher & Bertozzi, J. Am. Chem. Soc. 2004", 26, DIM, "normal", "start", "italic")
    footer(s, "The Tunnel · Scripps Research · our diagram · R, R′: any two building blocks · sources: Nobel scientific background 2022; Worrell, Malik & Fokin, Science 2013")
    s.save("Click 3 - the reaction")

# ---------------------------------------------------------------- 4. Uses
def uses():
    s = Svg()
    header(s, "What click chemistry is used for", "“It just says click – and the molecules are coupled together” (Nobel press release, 2022)")
    cards = [
        ("Medicines", TZ, ["Building and improving drug", "candidates from simple pieces.", "In 2002 an enzyme assembled", "its own inhibitor by click", "(click in situ, Scripps)"]),
        ("Mapping DNA", AZ, ["The Nobel Committee names", "mapping DNA among the", "uses of the copper", "click reaction"]),
        ("Materials", AL, ["An azide put in a plastic or", "fibre lets new functions be", "clicked in later: conducting", "electricity, capturing sunlight,", "antibacterial, blocking UV"]),
        ("Living cells", SP, ["Bertozzi's copper-free click", "lights up the sugars (glycans)", "on cells, and in zebrafish", "and mice, without harming", "them"]),
        ("Cancer", "#ff8a80", ["An antibody joined to enzymes", "that strip tumour glycans is in", "clinical trials; clickable", "antibodies can bring imaging", "or radiation to tumours"]),
        ("New click reactions", "#ffd76a", ["SuFEx (2014): sulfur(VI)", "fluoride exchange, “another", "good reaction for click", "chemistry”, from Sharpless", "and colleagues"]),
    ]
    cw, ch = 560, 345
    for i, (title, colour, lines) in enumerate(cards):
        x = 80 + (i % 3) * (cw + 40)
        y = 235 + (i // 3) * (ch + 25)
        s.rect(x, y, cw, ch, "#152238", colour, 4)
        s.text(x + 30, y + 64, title, 44, colour, "bold")
        for j, t in enumerate(lines):
            s.text(x + 30, y + 118 + j * 44, t, 33, FG)
    footer(s, "The Tunnel · Scripps Research · our diagram · uses as named by the Nobel Committee (press release, popular information, scientific background, 2022)")
    s.save("Click 4 - uses")

os.makedirs(OUT, exist_ok=True)
idea(); timeline(); reaction(); uses()
print("done")
