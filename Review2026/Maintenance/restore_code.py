"""Recover only context-matching edits to the new copy of level0's scripts."""
from pathlib import Path
import json, re

base = Path(__file__).resolve().parent
root = base.parents[1]
project = (root / 'RecoveredGarden/ExportedProject').resolve()
files = {}
for phase, relative, patch in json.loads((base/'gameplay-history.json').read_text('utf-8')):
    dest = (root / relative).resolve()
    assert dest.is_relative_to(project / 'Assets') and dest.suffix in ('.cs','.asset')
    lines = files.setdefault(dest, dest.read_text('utf-8-sig').splitlines())
    delta = 0
    for chunk in re.split(r'(?=^@@ -\d+)', patch.replace('\r\n','\n'), flags=re.M):
        if not chunk: continue
        head, *body = chunk.splitlines()
        start = re.match(r'@@ -(\d+)(?:,(\d+))? \+(\d+)(?:,(\d+))? @@', head)
        assert start
        before = [s[1:] for s in body if s.startswith(('-', ' '))]
        after = [s[1:] for s in body if s.startswith(('+',' '))]
        assert (len(before),len(after)) == (int(start[2] or 1),int(start[4] or 1))
        pos = int(start[1]) - 1 + delta
        if lines[pos:pos+len(before)] != before:
            matches = [j for j in range(len(lines)) if lines[j:j+len(before)] == before]
            if len(matches) != 1:
                raise ValueError(f'{phase}: {dest.name} / {head} has {len(matches)} matching contexts')
            pos = matches[0]
        lines[pos:pos+len(before)] = after
        delta += len(after) - len(before)
for file, lines in files.items():
    file.write_bytes(('\n'.join(lines)+'\n').encode('utf-8'))
print('Recovered',len(files),'files')
