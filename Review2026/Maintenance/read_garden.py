from pathlib import Path
import re, json
root=Path(__file__).resolve().parents[2]
project=root/'RecoveredGarden/ExportedProject'
scene=(project/'Assets/Scenes/level0.unity').read_text(encoding='utf-8-sig')
scripts={re.search(r'guid: (\w+)',p.read_text())[1]:p.name[:-8] for p in (project/'Assets/Scripts/Assembly-CSharp').glob('*.cs.meta')}
data={int(m[2]):(int(m[1]),m[3]) for m in re.finditer(r'^--- !u!(\d+) &(-?\d+)(?: stripped)?\n([\s\S]+?)(?=^--- !u!|\Z)',scene,re.M)}
def get(s,k):
    m=re.search('^  '+k+': *(.*)$',s,re.M)
    if not m:return None
    t=m[1]
    if t.startswith('"'):
        try:return json.loads(t)
        except ValueError:return t
    return t
def fid(t):
    m=re.search('fileID: (-?[0-9]+)',t or '')
    return int(m[1]) if m else 0
g={i:[get(s,'m_Name'),get(s,'m_IsActive'),get(s,'m_Layer')] for i,(c,s) in data.items() if c==1}
owner={i:fid(get(s,'m_GameObject')) for i,(c,s) in data.items() if c in (4,224,114,65,64,135,136,143,23,20,82,111,95,320)}
tr={owner[i]:i for i,(c,s) in data.items() if c in (4,224)}
def path(i):
    if i not in g:return None
    p=owner.get(fid(get(data[tr[i]][1],'m_Father')))
    return ((path(p)+'/' if p in g else '')+('~' if g[i][1]=='0' else '')+g[i][0])
def ref(t):
    if not t:return t
    if t.startswith('{fileID: ') and 'guid:' not in t:
        i=fid(t)
        return str(i)+' '+str(path(i if i in g else owner.get(i))) if i else 0
    return t
items={}
for i,(c,s) in data.items():
    if c!=114:continue
    m=re.search('guid: ([0-9a-f]{32})',get(s,'m_Script') or '')
    if not m or m[1] not in scripts:continue
    n=scripts[m[1]]
    if owner[i] not in g: continue
    p=path(owner[i])
    extra={k:ref(get(s,k)) for k in re.findall(r'^  (\w+):',s,re.M) if not k.startswith('m_') and not re.search('token|prompt|key|secret|cred|url|message',k,re.I)}
    cols=[(int(j),data[int(j)][0],get(data[int(j)][1],'m_IsTrigger'),get(data[int(j)][1],'m_Enabled')) for j in re.findall('component: {fileID: (-?[0-9]+)}',data[owner[i]][1]) if int(j) in data and data[int(j)][0] in (64,65,135,136,143)]
    items.setdefault(n,[]).append(dict(id=i,root=owner[i],path=p,enabled=get(s,'m_Enabled'),layer=g[owner[i]][2],colliders=cols,fields=extra))
(root/'Review2026/evidence/scene-systems.json').write_text(json.dumps(items,ensure_ascii=False,indent=2),encoding='utf8')
print({n:len(rows) for n,rows in items.items()})
