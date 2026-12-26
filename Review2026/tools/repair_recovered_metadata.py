"""Restore zero-sized dynamic font atlases omitted by PNG export, plus the build scene list."""
from pathlib import Path
import json, re, urllib.request

ROOT = Path(__file__).resolve().parents[2]
PROJECT = ROOT / 'RecoveredGarden' / 'ExportedProject'
EVIDENCE = ROOT / 'Review2026' / 'evidence'
expected = {}
for directory in ('MonoBehaviour', 'Resources/fonts & materials'):
    for font in (PROJECT / 'Assets' / directory).glob('*SDF*.asset'):
        desc = font.read_text(encoding='utf-8-sig')
        if 'm_AtlasPopulationMode: 1' not in desc: continue
        source = re.search(r'm_AtlasTextures:\s+- \{fileID: 2800000, guid: ([0-9a-f]{32})', desc)
        if not source: continue
        label = font.stem.replace(' - Fallback', '')
        if label == 'NotoSansSC-Regular SDF': continue
        if label == 'DENG SDF': label = 'DENG'
        expected[label+' Atlas'] = source[1]
assert len(expected)==7, list(expected)
endpoints = json.loads((EVIDENCE / 'recovery-font-atlas-endpoints.json').read_text(encoding='utf-8-sig'))
prepared = {}
for entry in endpoints:
    url = 'http://127.0.0.1:18684' + entry['url']
    source = json.loads(urllib.request.urlopen(url.replace('/Assets/View?', '/Assets/Json?')).read())
    if source['m_Width'] != 0 or source['m_Height'] != 0 or source['m_CompleteImageSize'] != 0:
        continue
    assert source['m_Name'] == entry['name'] and not source['m_ImageData']
    yaml = urllib.request.urlopen(url.replace('/Assets/View?', '/Assets/Yaml?')).read().decode('utf-8-sig')
    yaml = re.sub(r'\{m_FileID: 0, m_PathID: 0, m_TargetClassID: \d+\}', '{fileID: 0}', yaml)
    assert '--- !u!28 &2800000' in yaml
    prepared[entry['name']] = (source, yaml)
assert prepared.keys() == expected.keys(), prepared.keys()
changes = []
for name, guid in expected.items():
    source, yaml = prepared[name]
    target = PROJECT / 'Assets' / 'Texture2D' / (name + '.asset')
    if target.exists():
        assert target.read_text(encoding='utf-8') == yaml, target
    else:
        target.write_text(yaml, encoding='utf-8')
    Path(str(target) + '.meta').write_text(f'fileFormatVersion: 2\nguid: {guid}\nNativeFormatImporter:\n  externalObjects: {{}}\n  mainObjectFileID: 2800000\n  userData:\n  assetBundleName:\n  assetBundleVariant:\n', encoding='utf-8')
    changes.append({'path': str(target.relative_to(PROJECT)), 'guid': guid, 'reason': 'Original dynamic atlas has zero dimensions and no pixels; restored serialized object instead of a PNG.', 'source': source})
scene = PROJECT / 'Assets' / 'Scenes' / 'level0.unity'
guid = re.search(r'^guid: ([0-9a-f]{32})', Path(str(scene) + '.meta').read_text(), re.M)[1]
settings = PROJECT / 'ProjectSettings' / 'EditorBuildSettings.asset'
if settings.exists():
    previous = settings.read_text(encoding='utf-8-sig')
    assert 'm_Scenes: []' in previous or f'guid: {guid}' in previous, 'Refusing to replace another scene list.'
    backup = EVIDENCE / 'EditorBuildSettings-before-repair.asset.txt'
    if not backup.exists(): backup.write_text(previous, encoding='utf-8')
settings.write_text(f'%YAML 1.1\n%TAG !u! tag:unity3d.com,2011:\n--- !u!1045 &1\nEditorBuildSettings:\n  m_ObjectHideFlags: 0\n  serializedVersion: 2\n  m_Scenes:\n  - enabled: 1\n    path: Assets/Scenes/level0.unity\n    guid: {guid}\n  m_configObjects: {{}}\n', encoding='utf-8')
changes.append({'path': str(settings.relative_to(PROJECT)), 'reason': 'Source build contains one level; reconstruct build scene list omitted by the BuildSettings import error.'})
for p in (PROJECT / 'Assets').rglob('*'):
    if p.suffix not in ('.asset', '.mat'): continue
    # PNG references use type 3; the restored serialized Texture2D assets use type 2.
    if p.parent.name == 'Mesh': continue
    content = p.read_bytes()
    if not content.startswith(b'%YAML'): continue
    before = content.decode('utf-8-sig')
    after = before
    for texture_guid in expected.values():
        after = after.replace(f'guid: {texture_guid}, type: 3', f'guid: {texture_guid}, type: 2')
    if after != before:
        p.write_text(after, encoding='utf-8')
        changes.append({'path': str(p.relative_to(PROJECT)), 'reason': 'Rebind original texture GUID using native serialized asset reference type.'})
(EVIDENCE / 'recovered-metadata-repairs.json').write_text(json.dumps(changes, ensure_ascii=False, indent=2), encoding='utf-8')
print('Restored 7 original empty dynamic atlas objects and the single-scene build list.')
