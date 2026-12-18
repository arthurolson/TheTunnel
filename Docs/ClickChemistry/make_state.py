import json, copy
s = json.load(open('state8.json'))
NEW_ID = '20261218-210009-gwg'
movie = json.dumps({"id":"click-reaction","name":"Click reaction","builtIn":True,"receptor":"","binder":"","pocket":False,"receptors":8,"binders":8,"magnification":0,"captureRadius":10.0,"siteDiameter":0.10000000149011612,"bindingTime":30.0,"colourEffect":0,"colour":{"r":0.35,"g":0.82,"b":0.6,"a":1.0},"hasStart":False,"viscosity":1.0,"temperature":10.0,"motion":"Random","created":"","createdWith":"","orbitals":"","assembles":"","reaction":"CuAAC"}, separators=(',',':'))
L = {"x":0.0,"y":-0.7071067,"z":0.0,"w":0.7071068}   # left wall (x<0), facing in
R = {"x":0.0,"y":0.7071068,"z":0.0,"w":0.7071067}    # right wall (x>0), facing in
SL = {"x":0.0,"y":0.7071067,"z":0.0,"w":-0.7071068}  # sign on left wall (as State 8)
SR = {"x":0.0,"y":-0.7071068,"z":0.0,"w":-0.7071067} # sign on right wall (as State 8)
ONE = {"x":1.0,"y":1.0,"z":1.0}
def at(pos, rot, scale=ONE): return {"segment":0,"position":dict(zip("xyz",pos)),"rotation":rot,"scale":scale}
W = 1.4
def viewer(name, pos, rot):
    return {"at":at(pos,rot),"viewer":True,"width":W,"aspect":16/9,"free":False,"contentOnly":True,"url":"","mediaKind":0,
            "mediaSource":name,"mediaIsUrl":False,"mediaTitle":name,"playing":True,"loop":False,"time":0.0}
def sign(text, pos, rot, bold=False, scale=1.0):
    return {"at":at(pos,rot),"record":{"name":"","text":text,"font":"Roboto (sans)","bold":bold,"italic":False,"shadow":False,"border":True,
            "align":"Center","textColor":"#FFFFFFFF","borderColor":"#C8D6E6FF","backgroundColor":"#1C222EDC","borderWidth":0.006,
            "padding":0.03,"scale":scale,"saved":"2026-12-18 13:00"}}
P = json.load(open('layout.json'))  # positions tuned in the Editor
s['panels'] = [p for p in s['panels'] if p['at']['segment'] != 0] + [
    viewer("Click 1 - the idea", P['c1'], L), viewer("Click 2 - timeline", P['c2'], L),
    viewer("Click 3 - the reaction", P['c3'], R), viewer("Click 4 - uses", P['c4'], R)]
s['signs'] = [x for x in s['signs'] if x['at']['segment'] != 0] + [
    sign("Click chemistry\nK. Barry Sharpless, Scripps Research\nNobel Prize in Chemistry 2022, with Morten Meldal and Carolyn Bertozzi", P['title'], SL, True, P['titleScale']),
    sign("The click reaction: press Start,\nthen bring an azide (blue end) to an alkyne\nholding copper and feel them click", P['boxSign'], SR, False, P['signScale']),
    sign("Acetylcholinesterase built its own inhibitor:\nwith no copper, the enzyme clicked an azide and\nan alkyne together in its gorge (Lewis et al. 2002)\nStructure: PDB 1Q83 (Bourne et al. 2004)", P['acheSign'], SR if P['acheSign'][0] > 0 else SL, False, P['signScale'])]
old = [c for c in s['containers'] if c['at']['segment'] == 0][0]
box = copy.deepcopy(old)
size = P['boxSize']
box['at'] = at(P['box'], {"x":0.0,"y":0.0,"z":0.0,"w":1.0}, {"x":size,"y":size,"z":size})
box['movie'] = movie; box['controlsShown'] = True
st = box['state']; st.update(scenario="Click reaction", movie="click-reaction", magnification=0, bindingTime=30.0)
st['molecules'] = []
c = st['container']; c.update(shape="Box", mixedReality=False, setInWall=False, size={"x":size,"y":size,"z":size},
    viscosity=1.0, temperatureSetting=10.0, temperatureCelsius=20.0, motion="Random", frontFace=0)
s['containers'] = [x for x in s['containers'] if x['at']['segment'] != 0] + [box]
mol = copy.deepcopy([m for m in s['molecules'] if m['at']['segment'] == 0][0])
mol['at'] = at(P['ache'], dict(zip("xyzw", P['acheRot'])), {"x":P['acheScale']}|{"y":P['acheScale'],"z":P['acheScale']})
m = mol['molecule']; m.update(molecule="AChE click", position=mol['at']['position'], rotation=mol['at']['rotation'], scale=P['acheScale'],
    velocity={"x":0,"y":0,"z":0}, spin={"x":0,"y":0,"z":0}, frozen=True)
s['molecules'] = [x for x in s['molecules'] if x['at']['segment'] != 0] + [mol]
s.update(id=NEW_ID, name="Click chemistry", saved="2026-12-18 13:00", savedFrom="")
json.dump(s, open(NEW_ID + '.json', 'w'), indent=1)
print('panels', len(s['panels']), 'signs', len(s['signs']), 'containers', len(s['containers']), 'molecules', len(s['molecules']))
