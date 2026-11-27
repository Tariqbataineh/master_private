"""Phase 2B: preserve existing verified assets; copy only missing auth dependencies."""
import hashlib, json, re, shutil
from pathlib import Path

migration = Path(__file__).resolve().parents[1]
source = migration.parent
web = migration / 'src/Wusool.Web'
pages = ['visitor/html/login.html', 'visitor/html/register.html',
         'org/html/organization-login.html', 'org/html/organization-register.html',
         'admin/html/admin-login.html']
pattern = re.compile(r'''["'`(]([^"'`()<>\s]+\.(?:css|js|mjs|png|jpg|jpeg|webp|svg|woff2?|ttf|json)(?:\?[^"'`()<>\s]*)?)["'`)]''', re.I)
seen, edges, unresolved = set(), [], set()
for page in pages:
    home = source / page
    queue = [home]
    visited = set()
    while queue:
        path = queue.pop()
        if path in visited: continue
        visited.add(path); seen.add(path)
        if path.suffix not in {'.html','.css','.js','.mjs','.json'}: continue
        for value in pattern.findall(path.read_text(encoding='utf-8-sig')):
            if value.startswith(('http:','https:','data:','//','#')) or '${' in value: continue
            value = value.split('?')[0].split('#')[0]
            candidates = [path.parent/value, home.parent/value]
            if value.startswith('/'): candidates = [source/value.lstrip('/')]
            found = next((p.resolve() for p in candidates if p.is_file() and p.resolve().is_relative_to(source)), None)
            if found:
                edges.append({'page':page,'from':path.relative_to(source).as_posix(),'to':found.relative_to(source).as_posix()})
                queue.append(found)
            elif value.startswith(('./','../')): unresolved.add((page,path.relative_to(source).as_posix(),value))
seen.add(source/'assets/translations/ar.json')
files=[]
phase2a_targets={item['target'] for item in json.loads((migration/'compatibility/home-dependencies.json').read_text())['files']}
for path in sorted(seen):
    relative=path.relative_to(source).as_posix()
    target=web/('Views/Authentication/'+relative if relative in pages else 'wwwroot/'+relative)
    original=path.read_bytes(); data=original
    exception=None
    if relative=='admin/js/admin-login.js':
        text=original.decode('utf-8')
        # Explicit owner-approved exception: no fixture creation or local admin sign-in.
        text=re.sub(r"WusoolUI\.message\('Local administrator:[^']*', 'info'\);",
                    "WusoolUI.message('Local preview only: seeded admin disabled; no server sign-in.', 'info');",text)
        old="if (WusoolServices.mode === 'local') await WusoolServices.seedAdmin();"
        assert old in text
        text=text.replace(old,"if (WusoolServices.mode === 'local') throw Object.assign(new Error('Seeded administrator sign-in is disabled in this UI-only host. Backend authentication is not implemented.'), { code: 'DEVELOPMENT_ONLY' });")
        data=text.encode('utf-8');exception='Owner-approved: disable seeded administrator sign-in and credential hint.'
    existed=target.exists()
    if existed and target.read_bytes()!=data: raise RuntimeError('Refusing to overwrite different verified file: '+str(target))
    if not existed:
        target.parent.mkdir(parents=True,exist_ok=True);target.write_bytes(data)
    files.append({'source':relative,'target':target.relative_to(migration).as_posix(),
                  'sourceSha256':hashlib.sha256(original).hexdigest(),'targetSha256':hashlib.sha256(data).hexdigest(),
                  'created':target.relative_to(migration).as_posix() not in phase2a_targets,'exception':exception})
(migration/'compatibility/auth-dependencies.json').write_text(json.dumps({'pages':pages,'files':files,'edges':edges,'unresolvedCandidates':sorted(unresolved)},indent=2),encoding='utf-8')
existing=set(json.loads((web/'Compatibility/HomeAssets.json').read_text(encoding='utf-8-sig')))
assets=sorted(item['source'] for item in files if item['source'] not in pages and item['source'] not in existing)
(web/'Compatibility/AuthAssets.json').write_text(json.dumps(assets,indent=2),encoding='utf-8')
print(json.dumps({'files':len(files),'created':sum(x['created'] for x in files),'newAssetRoutes':len(assets),'unresolved':sorted(unresolved)}))
