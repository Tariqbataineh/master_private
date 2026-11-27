"""Narrow source-derived account-settings host. Never edits original frontend files."""
from pathlib import Path
import hashlib,json,re
solution=Path(__file__).resolve().parents[1]; source=solution.parent
web=solution/'src/Wusool.Web'; target=web/'wwwroot'; derived=target/'migration/account-settings'
derived.mkdir(parents=True,exist_ok=True)
manifest=[]; queue=[]; visited=set()
def digest(data): return hashlib.sha256(data).hexdigest()
def copy(rel):
    rel=Path(rel).as_posix()
    if rel in visited:return
    visited.add(rel);p=source/rel
    if not p.is_file():raise RuntimeError('Missing required dependency: '+rel)
    data=p.read_bytes();out=target/rel
    if out.exists() and out.read_bytes()!=data:raise RuntimeError('Refusing different existing copy: '+rel)
    created=not out.exists()
    if created:out.parent.mkdir(parents=True,exist_ok=True);out.write_bytes(data)
    manifest.append(dict(source=rel,target=out.relative_to(solution).as_posix(),sha256=digest(data),created=created))
    if p.suffix=='.css':
        for value in re.findall(r'url\([\s\"\']*([^\)\"\']+)',data.decode('utf-8-sig')):
            if value.startswith(('data:','http:','https:','#')):continue
            child=(p.parent/value.split('?')[0].split('#')[0]).resolve()
            copy(child.relative_to(source).as_posix())
html=(source/'user/html/account-settings.html').read_text(encoding='utf-8-sig')
keep={'../../assets/interaction-theme.js','../../assets/preferences.js','../../assets/api-config.js','../../assets/service-registry.js','../../assets/http-client.js'}
def script(m):
    tag=m.group();v=re.search(r'src="([^"]+)"',tag).group(1)
    if v in keep:return tag
    if v=='../../assets/wusool/app.js':return '<script type="module" src="/migration/account-settings/app.js"></script>'
    return ''
html=re.sub(r'<script\b[^>]*src="[^"]+"[^>]*>\s*</script>',script,html)
view=web/'Views/User/AccountSettings.html';view.parent.mkdir(parents=True,exist_ok=True);view.write_text(html,encoding='utf-8')
for url in re.findall(r'(?:src|href)="([^"]+)"',html):
    if url.startswith('../../'):copy(url[6:])
copy('assets/translations/ar.json')
for name in ['components.js','ui.js','data.js']:
    original=(source/'assets/wusool'/name).read_text(encoding='utf-8-sig')
    data=original
    if name=='components.js':data=data.replace('new URL("../../", import.meta.url)','new URL("/", location.origin)')
    (derived/name).write_text(data,encoding='utf-8')
app=(source/'assets/wusool/app.js').read_text(encoding='utf-8-sig')
def function(name):
    start=app.index('function '+name+'(');end=app.index('\n}\n',start)+3;return app[start:end]
renderer=function('profileMenu')+'\n'+function('renderAccount')
(derived/'app.js').write_text('import {href,icon} from "./components.js";\nimport {shell,heading} from "./ui.js";\nimport {initialize,showFailure,applySettings} from "./store.js";\n'+renderer+'\n'+"// The unchanged preferences script installs its heading observer only after async\n// language initialization. Render after that lifecycle boundary, never in its gap.\nasync function preferencesReady(){\n if(window.WusoolPreferences?.ready)return;\n await new Promise((resolve,reject)=>{\n  const complete=()=>{document.removeEventListener('wusool:preferences',changed);resolve();};\n  const changed=()=>requestAnimationFrame(()=>{\n   if(window.WusoolPreferences?.ready)complete();\n   else{document.removeEventListener('wusool:preferences',changed);reject(new Error('Preferences initialization unavailable.'));}\n  });\n  document.addEventListener('wusool:preferences',changed,{once:true});\n  // Close the subscribe/check boundary without a timer or a new global API.\n  queueMicrotask(()=>{if(window.WusoolPreferences?.ready)complete();});\n });\n}\ntry { await initialize(); await preferencesReady(); applySettings(); renderAccount(); } catch(error) { showFailure(error); }\n",encoding='utf-8')
files=sorted(set([x['target'].split('wwwroot/',1)[1] for x in manifest]+['migration/account-settings/'+n for n in ['components.js','ui.js','data.js','app.js','store.js']]))
(web/'Compatibility/AccountSettingsAssets.json').write_text(json.dumps(files,indent=2))
(solution/'compatibility/account-settings-dependencies.json').write_text(json.dumps({'page':'user/html/account-settings.html','files':manifest,'derivedModules':['app.js: original profileMenu/renderAccount extracted; scoped bootstrap','components.js: root URL import location only','ui.js: original module, scoped store import','data.js: original static module','store.js: server-only self/CSRF/logout boundary']},indent=2))
print(json.dumps({'sourceDependencies':len(manifest),'newCopies':sum(x['created'] for x in manifest),'assetRoutes':len(files)}))
