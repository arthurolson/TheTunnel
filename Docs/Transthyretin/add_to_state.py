"""Adds the transthyretin segment to another saved state: a fifth segment at its end, with the title sign, slides, movie
box and its sign from the "Transthyretin" state. Everything the other state holds stays as it is.

    python3 add_to_state.py "../ClickChemistry/State 9 20261221-205413-9pu.json"      (run it in this folder)

Writes "<name> <id>.json" beside it. The slides and the movie are named in it, not kept in it: they come from the app, so
the colours are those of the build that opens it."""
import copy, json, sys

NEW_ID, SAVED, NAME = '20261224-113000-s9t', '2026-12-24 11:30', 'State 9 + transthyretin'
s = json.load(open(sys.argv[1], encoding='utf-8'))
ttr = json.load(open('Transthyretin state 20261223-150000-ttr.json', encoding='utf-8'))
SEG = json.load(open('layout.json'))['segment']
assert len(s['segments']) == SEG, 'the base state should end just before the new segment'
s['segments'] = s['segments'] + [dict(copy.deepcopy(s['segments'][-1]), paint={"ops": []})]
for k in ('containers', 'panels', 'signs'):
    s[k] = s[k] + [t for t in ttr[k] if t['at']['segment'] == SEG]
s.update(id=NEW_ID, name=NAME, saved=SAVED, savedFrom="")
out = f'{NAME} {NEW_ID}.json'
json.dump(s, open(out, 'w', encoding='utf-8'), indent=1, ensure_ascii=False)
print(out, *(f"{k} {len(s[k])}" for k in ('segments', 'panels', 'signs', 'containers', 'palettes')))
