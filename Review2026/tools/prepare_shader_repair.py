from pathlib import Path
import tarfile, re, json

root = Path(__file__).resolve().parents[2]
project = root / 'RecoveredGarden' / 'ExportedProject'
package = project / 'Library/PackageCache/com.unity.textmeshpro@3.0.7/Package Resources/TMP Essential Resources.unitypackage'
out = root / 'Review2026/repair-prep/TMPShaders'
out.mkdir(parents=True, exist_ok=True)
rows = []
with tarfile.open(package, 'r:gz') as tar:
    for member in tar.getmembers():
        if not member.name.endswith('/pathname'): continue
        path = tar.extractfile(member).read().decode().strip()
        if not path.startswith('Assets/TextMesh Pro/Shaders/'): continue
        prefix = member.name.rsplit('/', 1)[0]
        try: data = tar.extractfile(prefix + '/asset').read()
        except KeyError: continue
        target = out / Path(path).name
        if target.suffix not in ('.shader', '.cginc', '.hlsl'): continue
        target.write_bytes(data)
        rows.append({'source': path, 'file': target.name})
(out / 'source-index.json').write_text(json.dumps(rows, indent=2), encoding='utf-8')
print('Prepared official TMP shader/include files:', len(rows))

original = {}
for f in (project / 'Assets/Shader').glob('*.shader'):
    m = re.search(r'Shader\s+"([^"]+)"', f.read_text(encoding='utf-8-sig'))
    original[m[1]] = str(f.relative_to(project))
matches = []
for f in out.glob('*.shader'):
    m = re.search(r'Shader\s+"([^"]+)"', f.read_text(encoding='utf-8-sig'))
    if m and m[1] in original:
        matches.append({'source': str(f), 'target': original[m[1]], 'name': m[1]})
(root / 'Review2026/evidence/tmp-shader-replacements.json').write_text(json.dumps(matches, ensure_ascii=False, indent=2), encoding='utf-8')
print('Matching recovered TMP shader names:', len(matches))
