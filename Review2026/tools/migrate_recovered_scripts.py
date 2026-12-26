from pathlib import Path
import json, re

root = Path(__file__).resolve().parents[2]
project = root / 'RecoveredGarden/ExportedProject'
evidence = root / 'Review2026/evidence'
old = json.loads((evidence / 'repair-before-script-map.json').read_text(encoding='utf-8-sig'))['scripts']
new = json.loads((evidence / 'repair-packages-script-map.json').read_text(encoding='utf-8-sig'))['scripts']
lookup = {(r['assembly'], r['type']): r for r in new}
mapping = {}
retired = set()
for f in (root / 'Review2026/recovery-backups/render-repair-20260925/retired-runtime-plugins').glob('*.dll.meta'):
    retired.add(re.search(r'^guid: ([0-9a-f]{32})', f.read_text(), re.M)[1])
unmapped = {}
for row in old:
    if row['guid'] not in retired: continue
    key = (str(row['fileID']), row['guid'])
    replacement = lookup.get((row['assembly'], row['type']))
    if replacement:
        mapping[key] = replacement
    else:
        unmapped[key] = row
pattern = re.compile(r'\{fileID: (-?\d+), guid: ([0-9a-f]{32}), type: (\d+)\}')
pending, changes, failures = [], [], []
for base in ('Assets', 'ProjectSettings'):
    for p in (project / base).rglob('*'):
        if p.suffix not in ('.unity','.prefab','.asset','.mat','.controller','.anim','.playable','.renderTexture'): continue
        if p.parent.name in ('Mesh','Texture2D','Cubemap','NavMeshData'): continue
        data = p.read_bytes()
        if not data.startswith(b'%YAML'): continue
        before = data.decode('utf-8-sig')
        used = []
        def replace(m):
            key = (m[1], m[2])
            if key in unmapped:
                failures.append({'path':str(p.relative_to(project)), 'script':unmapped[key]})
            if key not in mapping: return m[0]
            row = mapping[key]
            used.append(row['type'])
            return f"{{fileID: {row['fileID']}, guid: {row['guid']}, type: 3}}"
        after = pattern.sub(replace, before)
        if after != before:
            pending.append((p, after))
            changes.append({'path':str(p.relative_to(project)), 'count':len(used), 'types':sorted(set(used))})
if failures:
    (evidence/'script-migration-unmapped.json').write_text(json.dumps(failures,ensure_ascii=False,indent=2),encoding='utf-8')
    raise RuntimeError(f'{len(failures)} referenced types have no replacement; no files written')
for p, after in pending: p.write_text(after, encoding='utf-8')
(evidence/'script-reference-migration.json').write_text(json.dumps({'mappedTypes':len(mapping),'replacedReferences':sum(c['count'] for c in changes),'changes':changes},ensure_ascii=False,indent=2),encoding='utf-8')
print('Mapped types',len(mapping),'changed files',len(changes),'references',sum(c['count'] for c in changes))
