"""Makes the "Piezo" saved state: the Click chemistry state with, on the left wall of segment 4 (index 3 here), a
title sign, one Viewer limited to the four Piezo slides (a menu of their headings beside it), and the Piezo channel
box set into the wall as a mixed reality box (its front opening the wall), with its sign, laid out as Click chemistry
is in segment 1. The browser that was on that wall moves across to
segment 4's right wall (clear of its TS Menu button); everything else, Click chemistry in segment 1 included, is kept
as it is in the base state.

    python3 make_state.py "../ClickChemistry/Click chemistry state 20261218-210009-gwg.json"

Positions are in layout.json. Writes "Piezo state <id>.json" beside it; copy it to the Editor's Saved States folder
(~/Library/Application Support/MGL/TheTunnel/Saved States/<id>.json, with <id>.txt holding the name) to load it there."""
import copy, json, sys

base = sys.argv[1] if len(sys.argv) > 1 else '../ClickChemistry/Click chemistry state 20261218-210009-gwg.json'
s = json.load(open(base))
NEW_ID = '20261221-150000-pzo'
SAVED = '2026-12-21 15:00'
movie = json.dumps({"id": "piezo-channel", "name": "Piezo channel", "builtIn": True, "receptor": "", "binder": "", "pocket": False,
                    "receptors": 1, "binders": 24, "magnification": 0, "captureRadius": 10.0, "siteDiameter": 0.10000000149011612,
                    "bindingTime": 30.0, "colourEffect": 0, "colour": {"r": 0.36, "g": 0.66, "b": 1.0, "a": 1.0}, "hasStart": False,
                    "viscosity": 1.0, "temperature": 10.0, "motion": "Random", "created": "", "createdWith": "", "orbitals": "",
                    "assembles": "", "reaction": "Piezo"}, separators=(',', ':'))
L = {"x": 0.0, "y": -0.7071067, "z": 0.0, "w": 0.7071068}  # a Viewer or sign on the left wall (x<0), facing in
R = {"x": 0.0, "y": 0.7071068, "z": 0.0, "w": 0.7071067}   # the same on the right wall (x>0)
ONE = {"x": 1.0, "y": 1.0, "z": 1.0}
P = json.load(open('layout.json'))
SEG = P['segment']


def at(pos, rot, scale=ONE):
    return {"segment": SEG, "position": dict(zip("xyz", pos)), "rotation": rot, "scale": scale}


SLIDES = [("Piezo 1 - feeling a touch", "Feeling a touch"), ("Piezo 2 - finding the gene", "Finding the gene"),
          ("Piezo 3 - the propeller", "The propeller"), ("Piezo 4 - what it does for us", "What it does for us")]


def slides_viewer(pos, rot, width):
    first = SLIDES[0][0]
    return {"at": at(pos, rot), "viewer": True, "width": width, "aspect": 16 / 9, "free": False, "contentOnly": True, "url": "",
            "mediaKind": 0, "mediaSource": first, "mediaIsUrl": False, "mediaTitle": first, "playing": True, "loop": False,
            "time": 0.0, "slides": [{"kind": 0, "name": n, "heading": h} for n, h in SLIDES]}


def sign(text, pos, rot, bold=False, scale=1.0):
    return {"at": at(pos, rot), "record": {"name": "", "text": text, "font": "Roboto (sans)", "bold": bold, "italic": False,
            "shadow": False, "border": True, "align": "Center", "textColor": "#FFFFFFFF", "borderColor": "#C8D6E6FF",
            "backgroundColor": "#1C222EDC", "borderWidth": 0.006, "padding": 0.03, "scale": scale, "saved": SAVED}}


def left_wall(x):
    return x['at']['segment'] == SEG and x['at']['position']['x'] < 0


# The browser on that wall goes across to the right wall, as it is.
for p in s['panels']:
    if left_wall(p) and not p.get('viewer'):
        p['at']['position'] = dict(zip("xyz", P['browserTo']))
        p['at']['rotation'] = R
assert not [x for x in s['panels'] + s['signs'] + s['containers'] if left_wall(x)], 'something else is on that wall'
s['panels'] = s['panels'] + [slides_viewer(P['viewer'], L, P['viewerWidth'])]
s['signs'] = s['signs'] + [
    sign("Touch and pressure: Piezo channels\nArdem Patapoutian, Scripps Research\nNobel Prize in Physiology or Medicine 2021,\nwith David Julius",
         P['title'], L, True, P['titleScale']),
    sign("The Piezo channel: press Start, then take\nthe probe by its handle and press it down\ninto the membrane, or slide Tension. Stretched,\n"
         "Piezo1 flattens, its pore opens, ions rush in;\nenough of them make a nerve signal. Held,\nit shuts again. Slide Cut to see inside.\n"
         "Piezo1: PDB 7WLT, 7WLU (Yang et al., 2022)",
         P['boxSign'], L, False, P['signScale'])]
template = [c for c in s['containers'] if c['movie'] and 'click-reaction' in c['movie']][0]
box = copy.deepcopy(template)
size = P['boxSize']
box['at'] = at(P['box'], {"x": 0.0, "y": 0.0, "z": 0.0, "w": 1.0}, {"x": size, "y": size, "z": size})
box['movie'] = movie
box['controlsShown'] = True
st = box['state']
st.update(scenario="Piezo channel", movie="piezo-channel", magnification=0, bindingTime=30.0)
st['molecules'] = []
c = st['container']
c.update(shape="Box", mixedReality=True, setInWall=True, size={"x": size, "y": size, "z": size},
         viscosity=1.0, temperatureSetting=10.0, temperatureCelsius=20.0, motion="Random", frontFace=1)  # +X: its front opens the left wall, facing in
s['containers'] = s['containers'] + [box]
s.update(id=NEW_ID, name="Piezo", saved=SAVED, savedFrom="")
out = f'Piezo state {NEW_ID}.json'
json.dump(s, open(out, 'w'), indent=1)
print(out, 'panels', len(s['panels']), 'signs', len(s['signs']), 'containers', len(s['containers']), 'molecules', len(s['molecules']))
