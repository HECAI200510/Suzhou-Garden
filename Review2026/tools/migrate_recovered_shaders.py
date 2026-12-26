from pathlib import Path
import json,re
root=Path(__file__).resolve().parents[2]
project=root/'RecoveredGarden/ExportedProject'
evidence=root/'Review2026/evidence'
rows=json.loads((evidence/'repair-shader-map.json').read_text(encoding='utf-8-sig'))['shaders']
official={r['name']:r for r in rows if r['path'].startswith('Packages/')}
mapping={}
retire=[]
unmatched=[]
for row in rows:
    if not row['path'].startswith('Assets/Shader/'): continue
    shader=project/row['path']
    if 'DummyShaderTextExporter' not in shader.read_text(encoding='utf-8-sig'): continue
    if row['name'] not in official:
        unmatched.append(row['name']); continue
    target=official[row['name']]
    mapping[(str(row['fileID']),row['guid'])]=target
    retire.append(row['path'])
pattern=re.compile(r'\{fileID: (-?\d+), guid: ([0-9a-f]{32}), type: (\d+)\}')
changes=[]
for base in ('Assets','ProjectSettings'):
    for p in (project/base).rglob('*'):
        if p.suffix not in ('.unity','.prefab','.asset','.mat','.controller','.anim','.playable','.renderTexture'):continue
        if p.parent.name in ('Mesh','Texture2D','Cubemap','NavMeshData'):continue
        data=p.read_bytes()
        if not data.startswith(b'%YAML'):continue
        old=data.decode('utf-8-sig'); count=[0]
        def swap(m):
            row=mapping.get((m[1],m[2]))
            if not row:return m[0]
            count[0]+=1
            return f"{{fileID: {row['fileID']}, guid: {row['guid']}, type: 3}}"
        new=pattern.sub(swap,old)
        if new!=old:
            p.write_text(new,encoding='utf-8')
            changes.append({'path':str(p.relative_to(project)),'references':count[0]})
(evidence/'shader-reference-migration.json').write_text(json.dumps({'matched':len(mapping),'changes':changes,'retire':retire,'compatibilityShaders':unmatched},ensure_ascii=False,indent=2),encoding='utf-8')
print('Official shader replacements:',len(mapping),'references:',sum(c['references'] for c in changes),'unmatched:',unmatched)
