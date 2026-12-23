"""Makes the "Transthyretin" saved state: the Piezo state with a fifth segment at the tunnel's end (index 4 here), and on
its left wall a title sign, one Viewer limited to the five transthyretin slides (a menu of their headings beside it), and
the Tafamidis and transthyretin movie in a box set into the wall as a mixed reality box, with its sign: laid out as the
Piezo channel is in segment 4. Everything in the first four segments stays as it is in the Piezo state.

    python3 make_state.py ["../Piezo/Piezo state 20261221-150000-pzo.json"]      (run it in this folder)

Positions are in layout.json. Writes "Transthyretin state <id>.json" beside it; copy it to the Editor's Saved States folder
(~/Library/Application Support/MGL/TheTunnel/Saved States/<id>.json, with <id>.txt holding the name) to load it there."""
import copy, json, sys

base = sys.argv[1] if len(sys.argv) > 1 else '../Piezo/Piezo state 20261221-150000-pzo.json'
s = json.load(open(base))
NEW_ID = '20261223-150000-ttr'
SAVED = '2026-12-23 15:00'
MOVIE, NAME = 'tafamidis-transthyretin', 'Tafamidis and transthyretin'   # MovieDefinition.TafamidisTransthyretin
L = {"x": 0.0, "y": -0.7071067, "z": 0.0, "w": 0.7071068}  # a Viewer or sign on the left wall (x<0), facing in
ONE = {"x": 1.0, "y": 1.0, "z": 1.0}
P = json.load(open('layout.json'))
SEG = P['segment']


def at(pos, rot, scale=ONE):
    return {"segment": SEG, "position": dict(zip("xyz", pos)), "rotation": rot, "scale": scale}


SLIDES = [("Transthyretin 1 - the disease", "The disease"), ("Transthyretin 2 - the slow step", "The slow step"),
          ("Transthyretin 3 - tafamidis", "Tafamidis"), ("Transthyretin 4 - in patients", "In patients"),
          ("Transthyretin 5 - the second generation", "The second generation")]


def slides_viewer(pos, rot, width):
    first = SLIDES[0][0]
    return {"at": at(pos, rot), "viewer": True, "width": width, "aspect": 16 / 9, "free": False, "contentOnly": True, "url": "",
            "mediaKind": 0, "mediaSource": first, "mediaIsUrl": False, "mediaTitle": first, "playing": True, "loop": False,
            "time": 0.0, "slides": [{"kind": 0, "name": n, "heading": h} for n, h in SLIDES]}


def sign(text, pos, rot, bold=False, scale=1.0):
    return {"at": at(pos, rot), "record": {"name": "", "text": text, "font": "Roboto (sans)", "bold": bold, "italic": False,
            "shadow": False, "border": True, "align": "Center", "textColor": "#FFFFFFFF", "borderColor": "#C8D6E6FF",
            "backgroundColor": "#1C222EDC", "borderWidth": 0.006, "padding": 0.03, "scale": scale, "saved": SAVED}}


assert len(s['segments']) == SEG, 'the base state should end just before the new segment'
s['segments'] = s['segments'] + [dict(copy.deepcopy(s['segments'][-1]), paint={"ops": []})]
s['panels'] = s['panels'] + [slides_viewer(P['viewer'], L, P['viewerWidth'])]
s['signs'] = s['signs'] + [
    sign("Stopping amyloid before it starts\nJeffery W. Kelly, Scripps Research\nTafamidis, and the second generation of\ntransthyretin kinetic stabilizers",
         P['title'], L, True, P['titleScale']),
    sign("Transthyretin falls apart now and then;\nits copies lose their shape and join the\namyloid. Press Start and watch, then tick\nTafamidis: it holds transthyretin together.\n"
         "Amyloid already there stays. Speeded up and\nsimplified; the misfolded shape is a drawing.\nPDB 2QGB, 3TCT (Bulawa et al., 2012), 9PX6",
         P['boxSign'], L, False, P['signScale'])]
template = [c for c in s['containers'] if c['movie'] and 'piezo-channel' in c['movie']][0]
box = copy.deepcopy(template)
size = P['boxSize']
box['at'] = at(P['box'], {"x": 0.0, "y": 0.0, "z": 0.0, "w": 1.0}, {"x": size, "y": size, "z": size})
movie = json.loads(box['movie'])
movie.update(id=MOVIE, name=NAME, reaction="TTR", receptors=6, binders=12, colour={"r": 0.75, "g": 0.96, "b": 0.24, "a": 1.0})
box['movie'] = json.dumps(movie, separators=(',', ':'))
box['state'].update(scenario=NAME, movie=MOVIE)
s['containers'] = s['containers'] + [box]
s.update(id=NEW_ID, name="Transthyretin", saved=SAVED, savedFrom="")
out = f'Transthyretin state {NEW_ID}.json'
json.dump(s, open(out, 'w'), indent=1)
print(out, *(f"{k} {len(s[k])}" for k in ('segments', 'panels', 'signs', 'containers', 'molecules')))
