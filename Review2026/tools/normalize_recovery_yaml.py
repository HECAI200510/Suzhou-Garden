from pathlib import Path
root=Path(__file__).resolve().parents[2]/'RecoveredGarden/ExportedProject'
changed=0
for base in ('Assets','ProjectSettings'):
    for path in (root/base).rglob('*'):
        if path.suffix not in ('.asset','.mat','.prefab','.unity','.meta'):continue
        if path.parent.name in ('Mesh','Texture2D','Cubemap','NavMeshData'):continue
        data=path.read_bytes()
        if not data.startswith(b'%YAML'):continue
        clean=data
        while b'\r\r\n' in clean: clean=clean.replace(b'\r\r\n',b'\r\n')
        if clean!=data: path.write_bytes(clean);changed+=1
print('Normalized serialized line endings:',changed)
