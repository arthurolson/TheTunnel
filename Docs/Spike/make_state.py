"""Makes the "State 10 + ribosome + spike" saved state: "State 10 + ribosome" (Docs/Ribosome) with a seventh segment at
the tunnel's end (index 6 here), on Andrew Ward's cryo-EM of the coronavirus spike and the two prolines that hold it in
the COVID-19 vaccines. On its left wall: a title sign, one Viewer limited to the five spike slides (a menu of their
headings beside it), and the Spike: locked or sprung movie in a box set into the wall as a mixed reality box, with its
sign: laid out as the Piezo, transthyretin and ribosome walls are, but the box is taller than it is wide (45 cm across,
70 cm high, its floor where theirs is), for room above the spikes. On the right wall opposite, the second movie, Spike:
the spring, close up, in a box of the same size set into the wall, with its own sign. Everything in the first six segments stays as it is.

    python3 make_state.py ["../Ribosome/State 10 + ribosome 20261228-170000-rib.json"]      (run it in this folder)

Positions are in layout.json. Writes "State 10 + ribosome + spike <id>.json" beside it; copy it to the Editor's Saved
States folder (~/Library/Application Support/MGL/TheTunnel/Saved States/<id>.json, with <id>.txt holding its name on the
first line and a summary on the second) to load it there. Never adb-push a state to a headset whose app folder has
github-token.txt: it would publish it to the public TheTunnelAsset repository. The slides and the movie are named in it,
not kept in it: they come from the app."""
import copy, json, sys

base = sys.argv[1] if len(sys.argv) > 1 else '../Ribosome/State 10 + ribosome 20261228-170000-rib.json'
s = json.load(open(base, encoding='utf-8'))
NEW_ID, SAVED, NAME = '20261228-190000-spk', '2026-12-28 19:00', 'State 10 + ribosome + spike'
MOVIE, TITLE = 'spike-locked-or-sprung', 'Spike: locked or sprung'   # MovieDefinition.SpikeLockedOrSprung
SPRING, SPRING_TITLE = 'spike-spring', 'Spike: the spring, close up'  # MovieDefinition.SpikeSpring
L = {"x": 0.0, "y": -0.7071067, "z": 0.0, "w": 0.7071068}  # a Viewer or sign on the left wall (x<0), facing in
R = {"x": 0.0, "y": 0.7071068, "z": 0.0, "w": 0.7071067}   # one on the right wall (x>0), facing in
ONE = {"x": 1.0, "y": 1.0, "z": 1.0}
P = json.load(open('layout.json'))
SEG = P['segment']


def at(pos, rot, scale=ONE):
    return {"segment": SEG, "position": dict(zip("xyz", pos)), "rotation": rot, "scale": scale}


SLIDES = [("Spike 1 - a spring-loaded spike", "A spring-loaded spike"), ("Spike 2 - seeing the spike", "Seeing the spike"),
          ("Spike 3 - two prolines", "Two prolines"), ("Spike 4 - in the vaccines", "In the vaccines"),
          ("Spike 5 - antibodies show the way", "Antibodies show the way")]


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
    sign("Holding the spike still\nAndrew Ward, Scripps Research\nCryo-EM of the coronavirus spike, and the\ntwo prolines that hold it in the vaccines",
         P['title'], L, True, P['titleScale']),
    sign("SARS-CoV-2 spikes on the virus's envelope.\nPress Start: now and then a native spike springs,\nS1 drifting off and S2 shooting up into a rod.\n"
         "Slide Prolines to 2P or HexaPro: they stay put.\nThe check row lets antibodies in: grab one.\n"
         "PDB 6XKL, 6XRA, 1IGT · Hsieh et al. 2020 · Cai et al. 2020",
         P['boxSign'], L, False, P['signScale']),
    sign("The spring, close up: S2 under its three S1s.\nPress Start: S1 lets go, and HR1 (orange) swings up\nat the hinge to join the central helix (blue).\n"
         "Slide Prolines to 2P: the hinge can't straighten.\nThe check row shows the parts' names.\n"
         "PDB 6XKL, 6XRA · Hsieh et al. 2020 · Cai et al. 2020",
         P['springBoxSign'], R, False, P['signScale'])]
template = [c for c in s['containers'] if c['movie'] and 'tafamidis-transthyretin' in c['movie']][0]
box = copy.deepcopy(template)
size = P['boxSize'] if isinstance(P['boxSize'], list) else [P['boxSize']] * 3     # across (into the wall), up, along
box['at'] = at(P['box'], {"x": 0.0, "y": 0.0, "z": 0.0, "w": 1.0}, dict(zip("xyz", size)))
box['state']['container']['size'] = dict(zip("xyz", size))
movie = json.loads(box['movie'])
movie.update(id=MOVIE, name=TITLE, reaction="Spike", receptors=4, binders=10, colour={"r": 0.95, "g": 0.25, "b": 0.85, "a": 1.0})
box['movie'] = json.dumps(movie, separators=(',', ':'))
box['state'].update(scenario=TITLE, movie=MOVIE, molecules=[])
# The second movie, Spike: the spring, close up, in a box of the same size set into the right wall opposite, its front
# (-x) facing into the tunnel.
spring = copy.deepcopy(box)
spring['at'] = at(P['springBox'], {"x": 0.0, "y": 0.0, "z": 0.0, "w": 1.0}, dict(zip("xyz", size)))
movie = json.loads(spring['movie'])
movie.update(id=SPRING, name=SPRING_TITLE, reaction="S2 spring", receptors=1, binders=0, colour={"r": 0.94, "g": 0.61, "b": 0.17, "a": 1.0})
spring['movie'] = json.dumps(movie, separators=(',', ':'))
spring['state'].update(scenario=SPRING_TITLE, movie=SPRING)
spring['state']['container']['frontFace'] = 0
s['containers'] = s['containers'] + [box, spring]
s.update(id=NEW_ID, name=NAME, saved=SAVED, savedFrom="")
out = f'{NAME} {NEW_ID}.json'
json.dump(s, open(out, 'w', encoding='utf-8'), indent=1, ensure_ascii=False)
print(out, *(f"{k} {len(s[k])}" for k in ('segments', 'panels', 'signs', 'containers', 'molecules')))
