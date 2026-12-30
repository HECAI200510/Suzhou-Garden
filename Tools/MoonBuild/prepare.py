"""Create an isolated Unity project for the Moon Gate release. Python 3.9+, no dependencies."""
from pathlib import Path
import argparse
import hashlib
import json
import shutil

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[1]
SOURCE = ROOT / 'RecoveredGarden' / 'ExportedProject'
SUBTREES = ('Assets', 'Packages', 'ProjectSettings')


def checksum(path):
    with path.open('rb') as stream:
        digest = hashlib.sha256()
        for block in iter(lambda: stream.read(1024 * 1024), b''):
            digest.update(block)
        return digest.hexdigest()


def validate(path, expected):
    if not path.is_file() or path.resolve() != path or checksum(path) != expected:
        raise SystemExit(f'Unexpected file or digest: {path}')


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('destination', type=Path, nargs='?', help='New folder outside the checkout')
    parser.add_argument('--check', action='store_true', help='Verify sources and overlay only')
    parser.add_argument('--editable', action='store_true', help='Copy the full-resolution assets instead of substituting release assets')
    args = parser.parse_args()
    if args.check == bool(args.destination):
        parser.error('Choose --check or a new output directory')
    patches = json.loads((HERE / 'overlay.json').read_text(encoding='utf-8'))
    if len(patches) != 769:
        raise SystemExit('Release overlay is incomplete')
    for name, record in patches.items():
        if not name.startswith('Assets/') or '\\' in name or '..' in Path(name).parts:
            raise SystemExit(f'Invalid overlay key: {name}')
        validate(SOURCE / name, record['source'])
        validate(HERE / 'Overlay' / name, record['release'])
    print('Verified 769 pairs')
    if args.check:
        return
    out = args.destination.resolve()
    if out.exists() or ROOT == out or ROOT in out.parents:
        raise SystemExit('Use a new path outside the repository')
    src_files = [p for d in SUBTREES for p in (SOURCE / d).rglob('*') if p.is_file()]
    # Never follow a link into another project. All files here belong to one Unity root.
    if any(p.resolve() != p for p in src_files):
        raise SystemExit('The source tree contains redirected files')
    out.mkdir(parents=True, exist_ok=False)
    for p in src_files:
        name = p.relative_to(SOURCE).as_posix()
        origin = HERE / 'Overlay' / name if not args.editable and name in patches else p
        q = out / name
        q.parent.mkdir(parents=True, exist_ok=True)
        shutil.copyfile(origin, q)
        if checksum(q) != checksum(origin):
            raise SystemExit(f'Copy verification failed: {name}')
    print(f'Copied and checked {len(src_files)} files in {out}')


if __name__ == '__main__':
    main()
