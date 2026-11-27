// Real provider requests, no route interception/mocks, no invented catalog records.
const {chromium}=require('C:/Users/user/.cache/codex-runtimes/codex-primary-runtime/dependencies/node/node_modules/playwright');
const fs=require('node:fs'),path=require('node:path'),http=require('node:http');
const root=path.resolve(__dirname,'../..'),out=path.resolve(__dirname,'../compatibility/discovery-browser');fs.mkdirSync(out,{recursive:true});
const pages=JSON.parse(fs.readFileSync(path.resolve(__dirname,'../compatibility/discovery-dependencies.json'),'utf8')).pages;
const types={'.html':'text/html','.js':'text/javascript','.css':'text/css','.json':'application/json','.svg':'image/svg+xml','.png':'image/png','.jpg':'image/jpeg','.webp':'image/webp','.woff2':'font/woff2','.ttf':'font/ttf'};
const safe=value=>String(value).replace(/([?&](?:key|token|code)=)[^&\s"']+/gi,'$1REDACTED').replace(/AIza[\w-]+/g,'REDACTED');
const server=http.createServer((req,res)=>{const p=path.resolve(root,'.'+decodeURIComponent(new URL(req.url,'http://localhost').pathname));if(!p.startsWith(root+path.sep)||p.includes('Wusool.Migration')||!fs.existsSync(p)||!fs.statSync(p).isFile()){res.writeHead(404).end();return;}res.setHeader('Content-Type',types[path.extname(p)]||'application/octet-stream');fs.createReadStream(p).pipe(res);});
(async()=>{await new Promise(r=>server.listen(7198,'127.0.0.1',r));const browser=await chromium.launch({executablePath:'C:/Program Files/Google/Chrome/Application/chrome.exe',headless:true});const report=[];
try{for(const viewport of [{width:1440,height:1000},{width:390,height:844}])for(const route of pages)for(const [name,base] of [['original','http://127.0.0.1:7198'],['mvc','https://localhost:7199']]){
 const context=await browser.newContext({viewport,ignoreHTTPSErrors:true,reducedMotion:'reduce',locale:'en-US'}),page=await context.newPage();const errors=[],consoleErrors=[],failed=[],badResponses=[],requests=[];
 page.on('pageerror',e=>errors.push(safe(e.message)));page.on('console',m=>{if(m.type()==='error')consoleErrors.push(safe(m.text()));});
 page.on('request',r=>{if(!r.url().startsWith(base))requests.push(safe(r.url()));});
 page.on('requestfailed',r=>failed.push({url:safe(r.url()),error:r.failure()?.errorText}));
 page.on('response',r=>{if(r.status()>=400)badResponses.push({url:safe(r.url()),status:r.status()});});
 await page.addInitScript(()=>document.addEventListener('securitypolicyviolation',e=>{(window.__csp||=[]).push({directive:e.violatedDirective,url:e.blockedURI});}));
 await page.goto(base+'/'+route+'?id=missing-record&search=unmatched&returnTo=%2Fuser%2Fhtml%2Fmy-visits.html',{waitUntil:'domcontentloaded',timeout:60000});
 await page.waitForTimeout(1600);await page.evaluate(()=>Promise.race([document.fonts.ready,new Promise(r=>setTimeout(r,4000))]));
 if(route.includes('accessibility-map'))await page.evaluate(()=>Promise.race([window.WusoolGoogleMap?.ready||Promise.resolve(),new Promise(r=>setTimeout(r,17000))]));
 const key=route.replace(/[/\.]/g,'-')+'-'+viewport.width;
 await page.screenshot({path:path.join(out,name+'-'+key+'.png'),animations:'disabled'});
 const initial=await page.evaluate(()=>({mode:window.WusoolServices?.mode,dir:document.documentElement.dir,overflow:document.documentElement.scrollWidth>innerWidth,title:document.title,
   results:document.querySelector('#resultsCount')?.textContent,reviewCount:document.querySelectorAll('.review-item').length,notFound:!!document.querySelector('.place-not-found-card'),
   links:[...document.querySelectorAll('a[href]')].map(a=>a.getAttribute('href')),
   brokenImages:[...document.images].filter(i=>i.loading!=='lazy'&&(!i.complete||!i.naturalWidth)).map(i=>i.getAttribute('src'))}));
 const behavior={};
 if(route.includes('accessibility-map')){
  await page.locator('#searchInput').fill('unmatched search');await page.locator('#mapSearchForm').evaluate(f=>f.requestSubmit());
  for(const id of ['locationFilter','typeFilter','accessibilityFilter','scoreFilter']){const select=page.locator('#'+id);const value=await select.evaluate(e=>e.options[1]?.value);if(value!==undefined)await select.selectOption(value);}
  await page.locator('#applyFilters').click();behavior.filteredResults=await page.locator('#resultsCount').innerText();
  await page.locator('#clearFilters').click();behavior.cleared=await page.locator('#searchInput').inputValue();
  await page.locator('#googleMapRegion').selectOption('Amman');await page.locator('#googleMapType').selectOption('satellite');
  behavior.map=await page.evaluate(()=>({region:document.querySelector('#googleMapRegion').value,type:document.querySelector('#googleMapType').value,
   placeOptions:document.querySelector('#googleMapPlace').options.length,providerLoaded:!!window.google?.maps?.Map,
   error:document.querySelector('#googleMapError').textContent,frameVisible:!document.querySelector('#googleMapFrame').hidden,
   open:document.querySelector('#googleMapOpen').getAttribute('href')}));
 }
 if(route.includes('community-reviews')){
  await page.locator('#reviewSearch').fill('unmatched search');await page.locator('#reviewSearchForm').evaluate(f=>f.requestSubmit());
  behavior.searchMessage=await page.locator('#searchMessage').innerText();behavior.sorts=[];
  const values=await page.locator('#reviewSort').evaluate(e=>[...e.options].map(o=>o.value));
  for(const value of values){await page.locator('#reviewSort').selectOption(value);behavior.sorts.push(value);}
  behavior.loadMoreVisible=await page.locator('#loadMoreButton').isVisible();behavior.reviews=await page.locator('.review-item').count();
 }
 await page.evaluate(()=>window.WusoolPreferences.setLanguage('ar'));await page.waitForTimeout(500);
 behavior.rtl=await page.evaluate(()=>({lang:document.documentElement.lang,dir:document.documentElement.dir,overflow:document.documentElement.scrollWidth>innerWidth}));
 await page.evaluate(()=>scrollTo(0,0));await page.screenshot({path:path.join(out,name+'-'+key+'-rtl.png'),animations:'disabled'});
 await page.evaluate(()=>window.WusoolPreferences.setLanguage('en'));await page.waitForTimeout(200);
 await page.keyboard.press('Tab');behavior.focus=await page.evaluate(()=>document.activeElement?.tagName);
 const final=await page.evaluate(()=>{const d=JSON.parse(localStorage.getItem('wusool.database.v2')||'{}');return {csp:window.__csp||[],users:d.users?.length||0,organizations:d.organizations?.length||0,branches:d.branches?.length||0,reviews:d.reviews?.length||0,session:!!sessionStorage.getItem('wusool.session.v2')};});
 report.push({name,route,viewport,initial,behavior,final,errors,consoleErrors,failed,badResponses,requests});console.log(name+' '+route+' '+viewport.width+' done');await context.close();
 }fs.writeFileSync(path.join(out,'results.json'),JSON.stringify(report,null,2));}finally{await browser.close();server.close();}})().catch(e=>{console.error(safe(e));server.close();process.exitCode=1;});
