"""Phase 2C literal dependency closure plus reviewed runtime resources; never edit sources."""
import hashlib, json, re
from pathlib import Path

migration=Path(__file__).resolve().parents[1]
source=migration.parent
web=migration/'src/Wusool.Web'
pages=['visitor/html/accessibility-map.html','visitor/html/place-details.html','visitor/html/community-reviews.html']
pattern=re.compile(r'''["'`(]([^"'`()<>\s]+\.(?:css|js|mjs|png|jpg|jpeg|webp|svg|woff2?|ttf|json)(?:\?[^"'`()<>\s]*)?)["'`)]''',re.I)
seen,edges,unresolved=set(),[],set()
for page in pages:
    entry=source/page;queue=[entry];visited=set()
    while queue:
        path=queue.pop()
        if path in visited:continue
        visited.add(path);seen.add(path)
        if path.suffix not in {'.html','.css','.js','.mjs','.json'}:continue
        for value in pattern.findall(path.read_text(encoding='utf-8-sig')):
            if value.startswith(('http:','https:','data:','//','#')) or '${' in value:continue
            value=value.split('?')[0].split('#')[0]
            candidates=[path.parent/value,entry.parent/value]
            if value.startswith('/'):candidates=[source/value.lstrip('/')]
            found=next((p.resolve() for p in candidates if p.is_file() and p.resolve().is_relative_to(source)),None)
            if found:
                edges.append({'page':page,'from':path.relative_to(source).as_posix(),'to':found.relative_to(source).as_posix()});queue.append(found)
            elif value.startswith(('./','../')):unresolved.add((page,path.relative_to(source).as_posix(),value))
# preferences.js computes its translation URL; google-map.js computes the stylesheet URL.
seen.update([source/'assets/translations/ar.json',source/'assets/map-place-cards.css'])
prior_targets=set()
for name in ['home-dependencies.json','auth-dependencies.json']:
    prior_targets.update(x['target'] for x in json.loads((migration/'compatibility'/name).read_text(encoding='utf-8-sig'))['files'])
files=[]
for path in sorted(seen):
    relative=path.relative_to(source).as_posix()
    target=web/('Views/Discovery/'+relative if relative in pages else 'wwwroot/'+relative)
    data=path.read_bytes()
    if target.exists() and target.read_bytes()!=data:raise RuntimeError('Refusing to overwrite differing verified asset: '+str(target))
    if not target.exists():target.parent.mkdir(parents=True,exist_ok=True);target.write_bytes(data)
    digest=hashlib.sha256(data).hexdigest()
    files.append({'source':relative,'target':target.relative_to(migration).as_posix(),'sourceSha256':digest,
                  'targetSha256':digest,'created':target.relative_to(migration).as_posix() not in prior_targets})
existing=set()
for name in ['HomeAssets.json','AuthAssets.json']:
    existing.update(json.loads((web/'Compatibility'/name).read_text(encoding='utf-8-sig')))
assets=sorted(x['source'] for x in files if x['source'] not in pages and x['source'] not in existing)
(migration/'compatibility/discovery-dependencies.json').write_text(json.dumps({'pages':pages,'files':files,'edges':edges,
 'runtimeResources':['assets/map-place-cards.css','assets/translations/ar.json'],
 'unresolvedCandidates':sorted(unresolved)},indent=2),encoding='utf-8')
(web/'Compatibility/DiscoveryAssets.json').write_text(json.dumps(assets,indent=2),encoding='utf-8')
print(json.dumps({'files':len(files),'newCopies':sum(x['created'] for x in files),'newAssetRoutes':len(assets),'unresolved':sorted(unresolved)}))
