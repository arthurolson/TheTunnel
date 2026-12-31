"""Makes the "State 10 + ribosome" saved state: State 10 (signs back), the tunnel as the user saved it on home-set on
24.12.2026 with its signs put back on their walls, with a sixth segment at the tunnel's end (index 5 here). On its left
wall: a title sign, one Viewer limited to the four ribosome slides (a menu of their headings beside it), and the
Ribosome assembly movie in a box set into the wall as a mixed reality box, with its sign: laid out as the Piezo and
transthyretin walls are. Everything in the first five segments stays as it is.

    python3 make_state.py ["../Transthyretin/State 10 (signs back) 20261224-181602-y4f.json"]      (run it in this folder)

Positions are in layout.json. Writes "State 10 + ribosome <id>.json" beside it; copy it to the Editor's Saved States
folder (~/Library/Application Support/MGL/TheTunnel/Saved States/<id>.json, with <id>.txt holding its name on the first
line and a summary on the second) to load it there. Never adb-push a state to a headset whose app folder has
github-token.txt: it would publish it to the public TheTunnelAsset repository. The slides and the movie are named in it,
not kept in it: they come from the app."""
import copy, json, sys

base = sys.argv[1] if len(sys.argv) > 1 else '../Transthyretin/State 10 (signs back) 20261224-181602-y4f.json'
s = json.load(open(base, encoding='utf-8'))
NEW_ID, SAVED, NAME = '20261228-170000-rib', '2026-12-28 17:00', 'State 10 + ribosome'
MOVIE, TITLE = 'ribosome-assembly', 'Ribosome assembly'   # MovieDefinition.RibosomeAssembly
L = {"x": 0.0, "y": -0.7071067, "z": 0.0, "w": 0.7071068}  # a Viewer or sign on the left wall (x<0), facing in
ONE = {"x": 1.0, "y": 1.0, "z": 1.0}
P = json.load(open('layout.json'))
SEG = P['segment']


def at(pos, rot, scale=ONE):
    return {"segment": SEG, "position": dict(zip("xyz", pos)), "rotation": rot, "scale": scale}


SLIDES = [("Ribosome 1 - Jamie Williamson", "Jamie Williamson"), ("Ribosome 2 - the assembly map", "The assembly map"),
          ("Ribosome 3 - timing each protein", "Timing each protein"), ("Ribosome 4 - many roads", "Many roads")]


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
    sign("How a ribosome builds itself\nJamie Williamson, Scripps Research\nThe order in which the small subunit's\nproteins bind its RNA",
         P['title'], L, True, P['titleScale']),
    sign("The small ribosomal subunit assembling, body first.\nPress Start: its 20 proteins swim, and each binds\nthe 16S rRNA at its measured rate, or slide Step.\n"
         "Red: primary binders, amber: secondary, blue: tertiary.\nOne route of many; the RNA apart is a drawing.\n"
         "PDB 7K00 · Talkington et al. 2005 · Mulder et al. 2010",
         P['boxSign'], L, False, P['signScale'])]
template = [c for c in s['containers'] if c['movie'] and 'tafamidis-transthyretin' in c['movie']][0]
box = copy.deepcopy(template)
size = P['boxSize']
box['at'] = at(P['box'], {"x": 0.0, "y": 0.0, "z": 0.0, "w": 1.0}, {"x": size, "y": size, "z": size})
movie = json.loads(box['movie'])
movie.update(id=MOVIE, name=TITLE, reaction="30S", receptors=1, binders=20, colour={"r": 0.89, "g": 0.28, "b": 0.23, "a": 1.0})
box['movie'] = json.dumps(movie, separators=(',', ':'))
box['state'].update(scenario=TITLE, movie=MOVIE, molecules=[])
s['containers'] = s['containers'] + [box]
s.update(id=NEW_ID, name=NAME, saved=SAVED, savedFrom="")
out = f'{NAME} {NEW_ID}.json'
json.dump(s, open(out, 'w', encoding='utf-8'), indent=1, ensure_ascii=False)
print(out, *(f"{k} {len(s[k])}" for k in ('segments', 'panels', 'signs', 'containers', 'molecules')))
