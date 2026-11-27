const {chromium}=require('C:/Users/user/.cache/codex-runtimes/codex-primary-runtime/dependencies/node/node_modules/playwright');
const fs=require('node:fs'),path=require('node:path'),http=require('node:http');
const root=path.resolve(__dirname,'../..'),out=path.resolve(__dirname,'../compatibility/auth-browser');fs.mkdirSync(out,{recursive:true});
const pages=JSON.parse(fs.readFileSync(path.resolve(__dirname,'../compatibility/auth-dependencies.json'),'utf8')).pages;
const types={'.html':'text/html','.js':'text/javascript','.mjs':'text/javascript','.css':'text/css','.json':'application/json','.svg':'image/svg+xml','.png':'image/png','.jpg':'image/jpeg','.webp':'image/webp','.woff2':'font/woff2','.ttf':'font/ttf'};
const server=http.createServer((req,res)=>{const p=path.resolve(root,'.'+decodeURIComponent(new URL(req.url,'http://localhost').pathname));if(!p.startsWith(root+path.sep)||p.includes('Wusool.Migration')||!fs.existsSync(p)||!fs.statSync(p).isFile()){res.writeHead(404).end();return;}res.setHeader('Content-Type',types[path.extname(p)]||'application/octet-stream');fs.createReadStream(p).pipe(res);});
(async()=>{await new Promise(r=>server.listen(7198,'127.0.0.1',r));const browser=await chromium.launch({executablePath:'C:/Program Files/Google/Chrome/Application/chrome.exe',headless:true});const report=[];
try{for(const viewport of [{width:1440,height:1000},{width:390,height:844}])for(const route of pages)for(const [name,base] of [['original','http://127.0.0.1:7198'],['mvc','https://localhost:7199']]){
 const context=await browser.newContext({viewport,ignoreHTTPSErrors:true,reducedMotion:'reduce',locale:'en-US'}),page=await context.newPage();const errors=[],failed=[];
 page.on('pageerror',e=>errors.push(e.message));page.on('requestfailed',r=>failed.push({url:r.url(),error:r.failure()?.errorText}));
 await page.addInitScript(()=>document.addEventListener('securitypolicyviolation',e=>{(window.__csp||=[]).push({directive:e.violatedDirective,url:e.blockedURI});}));
 await page.goto(base+'/'+route+'?returnTo=%2Fuser%2Fhtml%2Fmy-visits.html',{waitUntil:'domcontentloaded',timeout:60000});
 await page.waitForTimeout(1500);await page.evaluate(()=>Promise.race([document.fonts.ready,new Promise(r=>setTimeout(r,4000))]));
 const key=route.replace(/[/\.]/g,'-')+'-'+viewport.width;
 // Never reproduce the source administrator credential hint in comparison artifacts.
 const masks=route.startsWith('admin/')?[page.locator('#wusoolServiceStatus')]:[];
 await page.screenshot({path:path.join(out,name+'-'+key+'.png'),animations:'disabled',mask:masks});
 const state=await page.evaluate(()=>({mode:window.WusoolServices?.mode,overflow:document.documentElement.scrollWidth>innerWidth,csp:window.__csp||[],links:[...document.querySelectorAll('a[href]')].map(a=>a.getAttribute('href')),brokenImages:[...document.images].filter(i=>i.loading!=='lazy'&&(!i.complete||!i.naturalWidth)).map(i=>i.getAttribute('src'))}));
 const toggle=page.locator('[id*=togglePassword],[id*=TogglePassword]').first();let visibility=null;
 if(await toggle.count()){await toggle.click();visibility=await page.locator('input[data-password],#password,#adminPassword').first().getAttribute('type');await toggle.click();}
 // Empty invalid submissions only. Never submit the original admin form: it seeds a fixture.
 let validation=null;
 if(!route.startsWith('admin/')){await page.locator('form').first().evaluate(f=>f.requestSubmit());await page.waitForTimeout(250);validation=await page.evaluate(()=>({invalid:document.querySelectorAll(':invalid,.is-invalid').length,validated:document.querySelectorAll('.was-validated').length}));}
 const dialogResults=[];
 if(route==='visitor/html/login.html'){
  const forgot=page.locator('#forgotPasswordButton,#forgotPassword').first();
  if(await forgot.count()){
   await forgot.click();await page.waitForTimeout(350);
   const opened=await page.locator('#forgotPasswordModal').evaluate(d=>d.classList.contains('show'));
   await page.keyboard.press('Escape');await page.waitForTimeout(350);
   dialogResults.push({target:'#forgotPasswordModal',opened,closedByEscape:await page.locator('#forgotPasswordModal').evaluate(d=>!d.classList.contains('show'))});
  }
 }
 for(const trigger of await page.locator('[data-bs-toggle="modal"]').all()){
  const target=await trigger.getAttribute('data-bs-target');if(!target)continue;
  await trigger.click();await page.waitForTimeout(350);const opened=await page.locator(target).evaluate(d=>d.classList.contains('show'));
  await page.keyboard.press('Escape');await page.waitForTimeout(350);dialogResults.push({target,opened,closedByEscape:await page.locator(target).evaluate(d=>!d.classList.contains('show'))});
 }
 let category=null;if(route.includes('organization-register')){await page.locator('#organizationType').selectOption('government');category=await page.locator('#organizationCategory').evaluate(e=>({disabled:e.disabled,options:e.options.length}));await page.locator('#password').fill('Invalid1@');await page.locator('#confirmPassword').fill('Mismatch1@');validation.passwordMismatch=await page.locator('#confirmPassword').evaluate(e=>!!e.validationMessage);}
 if(name==='mvc'&&route.startsWith('admin/')){await page.locator('#adminEmail').fill('unregistered@example.invalid');await page.locator('#adminPassword').fill('Invalid1@');await page.locator('form').evaluate(f=>f.requestSubmit());await page.waitForTimeout(300);validation={seedBlocked:await page.locator('body').innerText().then(t=>t.includes('Seeded administrator sign-in is disabled'))};}
 await page.keyboard.press('Tab');const keyboard=await page.evaluate(()=>document.activeElement?.tagName);
 const storage=await page.evaluate(()=>{const d=JSON.parse(localStorage.getItem('wusool.database.v2')||'{}');return {users:d.users?.length||0,organizations:d.organizations?.length||0,credentials:Object.keys(d.credentials||{}).length,session:!!sessionStorage.getItem('wusool.session.v2')};});
 const serverCookie=(await context.cookies()).some(c=>c.name==='__Host-Wusool.Auth');
 const destinations=await page.evaluate(()=>Object.fromEntries(['User','Organization','Admin'].map(role=>[role,{default:WusoolUI.destination(null,role),external:WusoolUI.destination('https://example.invalid/',role)}])));
 let menu=null;if(viewport.width<500){const button=page.locator('.navbar-toggler').first();if(await button.count()&&await button.isVisible()){await button.click();await page.waitForTimeout(350);menu=await button.getAttribute('aria-expanded');}}
 report.push({name,route,viewport,state,visibility,validation,dialogs:dialogResults,category,keyboard,storage,serverCookie,destinations,menu,errors,failed});console.log(name+' '+route+' '+viewport.width+' done');await context.close();
 }fs.writeFileSync(path.join(out,'results.json'),JSON.stringify(report,null,2));}finally{await browser.close();server.close();}})().catch(e=>{console.error(e);server.close();process.exitCode=1;});
