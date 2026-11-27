// Disposable Playwright contexts only; never attach to the user's browser/profile.
const { chromium } = require('C:/Users/user/.cache/codex-runtimes/codex-primary-runtime/dependencies/node/node_modules/playwright');
const http = require('node:http');
const fs = require('node:fs');
const path = require('node:path');
const root = path.resolve(__dirname, '../..');
const output = path.resolve(__dirname, '../compatibility/browser');
fs.mkdirSync(output, { recursive: true });
const types = { '.js':'text/javascript', '.mjs':'text/javascript', '.html':'text/html', '.css':'text/css', '.json':'application/json', '.svg':'image/svg+xml', '.png':'image/png', '.jpg':'image/jpeg', '.webp':'image/webp', '.woff2':'font/woff2', '.ttf':'font/ttf' };
const server = http.createServer((req,res) => {
  const p = path.resolve(root, '.' + decodeURIComponent(new URL(req.url, 'http://localhost').pathname));
  if (!p.startsWith(root + path.sep) || p.includes('Wusool.Migration') || !fs.existsSync(p) || !fs.statSync(p).isFile()) { res.writeHead(404).end(); return; }
  res.setHeader('Content-Type', types[path.extname(p)] || 'application/octet-stream');
  fs.createReadStream(p).pipe(res);
});
(async () => {
  await new Promise(resolve => server.listen(7198, '127.0.0.1', resolve));
  const browser = await chromium.launch({ executablePath:'C:/Program Files/Google/Chrome/Application/chrome.exe', headless:true });
  const report=[];
  try {
    for (const viewport of [{width:1440,height:1000},{width:390,height:844}]) {
      for (const [name,base] of [['original','http://127.0.0.1:7198'],['mvc','https://localhost:7199']]) {
        const context = await browser.newContext({viewport,ignoreHTTPSErrors:true,reducedMotion:'reduce',locale:'en-US'});
        const page=await context.newPage();
        const errors=[], failed=[], csp=[];
        const badResponses=[];
        page.on('response', r=>{if(r.status()>=400)badResponses.push({url:r.url(),status:r.status()});});
        page.on('pageerror', e=>errors.push(e.message));
        page.on('console', m=>{if(m.type()==='error')errors.push(m.text());});
        page.on('requestfailed', r=>failed.push({url:r.url(),error:r.failure()?.errorText}));
        await page.addInitScript(()=>document.addEventListener('securitypolicyviolation',e=>{(window.__csp ||= []).push({directive:e.violatedDirective,url:e.blockedURI});}));
        await page.goto(base+'/visitor/html/home.html?returnJourney=1', {waitUntil:'load',timeout:60000});
        await page.waitForTimeout(4000);
        await page.screenshot({path:path.join(output,`${name}-${viewport.width}.png`),animations:'disabled'});
        const state=await page.evaluate(()=>({title:document.title,lang:document.documentElement.lang,
          horizontalOverflow:document.documentElement.scrollWidth>innerWidth,
          images:[...document.images].filter(i=>!i.complete||!i.naturalWidth).map(i=>i.getAttribute('src')),
          scripts:[...document.scripts].map(s=>s.getAttribute('src')),
          mode:window.WusoolServices?.mode,
          canvas:!!document.querySelector('#journeyCanvas'),fallback:!!document.querySelector('.journey-fallback'),
          csp:window.__csp||[],links:[...document.querySelectorAll('a[href]')].map(a=>a.getAttribute('href'))}));
        const dialog=await page.evaluate(()=>{
          const d=document.querySelector('#academyDetails'); const b=document.querySelector('.academy-hotspot');
          if(!d||!b)return {available:false}; b.click(); const opened=d.open; return {available:true,opened};
        });
        await page.keyboard.press('Escape');
        dialog.closedByEscape=await page.locator('#academyDetails').evaluate(d=>!d.open).catch(()=>false);
        let mobile=null;
        if(viewport.width<500){const toggle=page.locator('.navbar-toggler');await toggle.click();await page.waitForTimeout(400);mobile=await toggle.getAttribute('aria-expanded');}
        await page.keyboard.press('Tab');
        const focus=await page.evaluate(()=>document.activeElement?.tagName);
        const behavior=await page.evaluate(()=>{
          const journey=document.querySelector('.wusool-journey');
          const before=scrollY;window.scrollTo(0,Math.min(1800,document.documentElement.scrollHeight-innerHeight));
          return {scrollRequested:true,journey:!!journey,canvasSize:document.querySelector('#journeyCanvas')?.width};
        });
        await page.waitForTimeout(700);
        behavior.scrollY=await page.evaluate(()=>scrollY);
        report.push({name,viewport,state,dialog,mobileMenuExpanded:mobile,keyboardFocus:focus,behavior,errors,failed,badResponses});
        await context.close();
      }
    }
    fs.writeFileSync(path.join(output,'results.json'),JSON.stringify(report,null,2));
    console.log(JSON.stringify(report.map(({name,viewport,state,dialog,mobileMenuExpanded,errors,failed})=>({name,width:viewport.width,mode:state.mode,overflow:state.horizontalOverflow,brokenImages:state.images,csp:state.csp,dialog,mobileMenuExpanded,errors,failed})),null,2));
  } finally {await browser.close();server.close();}
})().catch(e=>{console.error(e);server.close();process.exitCode=1;});
