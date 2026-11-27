"""Copy the public home dependency closure only; never execute source JavaScript."""
import hashlib
import json
from pathlib import Path
import re
import shutil

migration = Path(__file__).resolve().parents[1]
source = migration.parent
web = migration / 'src/Wusool.Web'
home = source / 'visitor/html/home.html'
queue = [home]
seen = set()
edges = []
unresolved = set()
pattern = re.compile(r'''["'`(]([^"'`()<>\s]+\.(?:css|js|mjs|png|jpg|jpeg|webp|svg|woff2?|ttf|json)(?:\?[^"'`()<>\s]*)?)["'`)]''', re.I)
while queue:
    path = queue.pop()
    if path in seen:
        continue
    seen.add(path)
    if path.suffix.lower() not in {'.html', '.css', '.js', '.mjs', '.json'}:
        continue
    text = path.read_text(encoding='utf-8-sig')
    for value in pattern.findall(text):
        if value.startswith(('http:', 'https:', 'data:', '//', '#')) or '${' in value:
            continue
        value = value.split('?')[0].split('#')[0]
        candidates = [path.parent / value, home.parent / value]
        if value.startswith('/'):
            candidates = [source / value.lstrip('/')]
        resolved = next((p.resolve() for p in candidates if p.is_file() and p.resolve().is_relative_to(source)), None)
        if resolved:
            edges.append({'from': path.relative_to(source).as_posix(), 'to': resolved.relative_to(source).as_posix()})
            queue.append(resolved)
        elif value.startswith(('./', '../')):
            unresolved.add((path.relative_to(source).as_posix(), value))

# The 3D loader builds these URLs from showcase keys, so they are not literal references.
for path in (source / 'assets/images/journey').glob('*.webp'):
    seen.add(path)
    edges.append({'from': 'visitor/js/journey-world.js', 'to': path.relative_to(source).as_posix()})
# Runtime translation URL is relative to preferences.js.
seen.add(source / 'assets/translations/ar.json')
# Leaflet selects retina/shadow images at runtime; retain licensing alongside vendors.
for relative in ['assets/vendor/leaflet/images/marker-icon-2x.png',
                 'assets/vendor/leaflet/images/marker-shadow.png',
                 'assets/vendor/leaflet/LICENSE', 'assets/vendor/bootstrap-5.3.3/LICENSE',
                 'assets/vendor/bootstrap-icons/LICENSE', 'assets/ASSET_NOTICES.txt',
                 'assets/vendor/UI-DEPENDENCIES.md']:
    seen.add(source / relative)

files = []
for path in sorted(seen):
    relative = path.relative_to(source)
    target = web / ('Views/Public/Home.html' if path == home else Path('wwwroot') / relative)
    target.parent.mkdir(parents=True, exist_ok=True)
    shutil.copyfile(path, target)
    files.append({'source': relative.as_posix(), 'target': target.relative_to(migration).as_posix(),
                  'sha256': hashlib.sha256(path.read_bytes()).hexdigest()})
(migration / 'compatibility/home-dependencies.json').write_text(
    json.dumps({'page': 'visitor/html/home.html', 'files': files, 'edges': edges,
                'unresolvedCandidates': sorted(unresolved)}, indent=2), encoding='utf-8')
print(json.dumps({'copiedFiles': len(files), 'unresolvedCandidates': sorted(unresolved)}))
asset_paths = [item['target'].removeprefix('src/Wusool.Web/wwwroot/')
               for item in files if item['target'].startswith('src/Wusool.Web/wwwroot/')
               and Path(item['target']).suffix.lower() not in {'.md', '.txt', ''}]
(web / 'Compatibility').mkdir(exist_ok=True)
(web / 'Compatibility/HomeAssets.json').write_text(json.dumps(asset_paths, indent=2), encoding='utf-8')
