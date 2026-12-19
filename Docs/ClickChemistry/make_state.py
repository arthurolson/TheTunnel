"""Makes the "Click chemistry" saved state: segment 1's left wall holds a title sign, one Viewer limited to the four
click chemistry slides (a menu of their headings beside it), and the Click reaction box with its sign. The other
segments are kept as they are in the base state.

    python3 make_state.py "Click chemistry state 20261218-210009-gwg.json"

Positions are in layout.json (tuned in the Editor). Writes <id>.json beside it."""
import copy, json, sys

base = sys.argv[1] if len(sys.argv) > 1 else 'Click chemistry state 20261218-210009-gwg.json'
s = json.load(open(base))
NEW_ID = '20261218-210009-gwg'
SAVED = '2026-12-18 16:00'
movie = json.dumps({"id": "click-reaction", "name": "Click reaction", "builtIn": True, "receptor": "", "binder": "", "pocket": False,
                    "receptors": 8, "binders": 8, "magnification": 0, "captureRadius": 10.0, "siteDiameter": 0.10000000149011612,
                    "bindingTime": 30.0, "colourEffect": 0, "colour": {"r": 0.35, "g": 0.82, "b": 0.6, "a": 1.0}, "hasStart": False,
                    "viscosity": 1.0, "temperature": 10.0, "motion": "Random", "created": "", "createdWith": "", "orbitals": "",
                    "assembles": "", "reaction": "CuAAC"}, separators=(',', ':'))
L = {"x": 0.0, "y": -0.7071067, "z": 0.0, "w": 0.7071068}   # a Viewer on the left wall (x<0), facing in
SL = {"x": 0.0, "y": 0.7071067, "z": 0.0, "w": -0.7071068}  # a sign on the left wall
ONE = {"x": 1.0, "y": 1.0, "z": 1.0}


def at(pos, rot, scale=ONE):
    return {"segment": 0, "position": dict(zip("xyz", pos)), "rotation": rot, "scale": scale}


SLIDES = [("Click 1 - the idea", "The idea"), ("Click 2 - timeline", "Timeline"),
          ("Click 3 - the reaction", "The reaction"), ("Click 4 - uses", "Uses")]


def slides_viewer(pos, rot, width):
    first = SLIDES[0][0]
    return {"at": at(pos, rot), "viewer": True, "width": width, "aspect": 16 / 9, "free": False, "contentOnly": False, "url": "",
            "mediaKind": 0, "mediaSource": first, "mediaIsUrl": False, "mediaTitle": first, "playing": True, "loop": False,
            "time": 0.0, "slides": [{"kind": 0, "name": n, "heading": h} for n, h in SLIDES]}


def sign(text, pos, rot, bold=False, scale=1.0):
    return {"at": at(pos, rot), "record": {"name": "", "text": text, "font": "Roboto (sans)", "bold": bold, "italic": False,
            "shadow": False, "border": True, "align": "Center", "textColor": "#FFFFFFFF", "borderColor": "#C8D6E6FF",
            "backgroundColor": "#1C222EDC", "borderWidth": 0.006, "padding": 0.03, "scale": scale, "saved": SAVED}}


P = json.load(open('layout.json'))
s['panels'] = [p for p in s['panels'] if p['at']['segment'] != 0] + [slides_viewer(P['viewer'], L, P['viewerWidth'])]
s['signs'] = [x for x in s['signs'] if x['at']['segment'] != 0] + [
    sign("Click chemistry\nK. Barry Sharpless, Scripps Research\nNobel Prize in Chemistry 2022, with Morten Meldal and Carolyn Bertozzi",
         P['title'], SL, True, P['titleScale']),
    sign("The click reaction: press Start and watch.\nAn alkyne (orange end) picks up a pair of coppers;\nan azide (blue end) that meets it snaps on: click!\nThe next movie clicks a glowing dye onto DNA",
         P['boxSign'], SL, False, P['signScale'])]
old = [c for c in s['containers'] if c['at']['segment'] == 0][0]
box = copy.deepcopy(old)
size = P['boxSize']
box['at'] = at(P['box'], {"x": 0.0, "y": 0.0, "z": 0.0, "w": 1.0}, {"x": size, "y": size, "z": size})
box['movie'] = movie
box['controlsShown'] = True
st = box['state']
st.update(scenario="Click reaction", movie="click-reaction", magnification=0, bindingTime=30.0)
st['molecules'] = []
c = st['container']
c.update(shape="Box", mixedReality=False, setInWall=False, size={"x": size, "y": size, "z": size},
         viscosity=1.0, temperatureSetting=10.0, temperatureCelsius=20.0, motion="Random", frontFace=0)
s['containers'] = [x for x in s['containers'] if x['at']['segment'] != 0] + [box]
s['molecules'] = [x for x in s['molecules'] if x['at']['segment'] != 0]  # AChE click is left out
s.update(id=NEW_ID, name="Click chemistry", saved=SAVED, savedFrom="")
json.dump(s, open(NEW_ID + '.json', 'w'), indent=1)
print('panels', len(s['panels']), 'signs', len(s['signs']), 'containers', len(s['containers']), 'molecules', len(s['molecules']))
