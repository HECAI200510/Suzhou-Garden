from pathlib import Path
import json, re, numpy as np
root=Path(__file__).resolve().parents[2]
d=json.loads((root/'Review2026/evidence/wall-survey.json').read_text(encoding='utf-8-sig'))
out=root/'Review2026/WallPCG';out.mkdir(exist_ok=True)
parts=[p for p in d['parts'] if any('/围墙 ('+str(i)+')/' in p['path'] for i in [13,14,15,16])]
ref={'parts':parts}
(out/'source-walls.json').write_text(json.dumps(ref,ensure_ascii=False,separators=(',',':')),encoding='utf-8')
walls=[]
for p in parts:
    if not p['path'].endswith('part_0000'):continue
    v=np.array([[a['x'],a['y'],a['z']] for a in p['vertices']]);xz=v[:,[0,2]]
    # The large plaster side quads identify the longitudinal direction more reliably
    # than the decorated roof ends. Use the floor strips from the same original root.
    siblings=[s for s in parts if s['path'].rsplit('/',1)[0]==p['path'].rsplit('/',1)[0] and len(s['vertices'])==4]
    sv=np.array([[a['x'],a['z']] for s in siblings for a in s['vertices']]);center=sv.mean(axis=0)
    _,_,e=np.linalg.svd(sv-center,full_matrices=False);direction=e[0]
    # Plane-strip geometry only spans part of the source, use actual roof bounds for endpoints.
    projections=(xz-center)@direction
    endpoints=[center+direction*q for q in (projections.min(),projections.max())]
    rec={'path':p['path'].rsplit('/',1)[0], 'center':center.tolist(),'direction':direction.tolist(),'endpoints':[e.tolist() for e in endpoints],'minY':float(v[:,1].min()),'maxY':float(v[:,1].max())}
    walls.append(rec)
print(json.dumps(walls,ensure_ascii=False,indent=2))
(out/'source-lines.json').write_text(json.dumps(walls,ensure_ascii=False,indent=2),encoding='utf-8')
