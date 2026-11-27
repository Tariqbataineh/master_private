const {chromium}=require('C:/Users/user/.cache/codex-runtimes/codex-primary-runtime/dependencies/node/node_modules/playwright');
const fs=require('node:fs'),path=require('node:path');
// Prior screenshot run compares source hrefs; this supplements it with real MVC clicks.
(async()=>{const browser=await chromium.launch({executablePath:'C:/Program Files/Google/Chrome/Application/chrome.exe',headless:true});
try{const context=await browser.newContext({ignoreHTTPSErrors:true,viewport:{width:390,height:844},reducedMotion:'reduce'}),page=await context.newPage();
 const steps=[];
 await page.goto('https://localhost:7199/visitor/html/place-details.html?id=missing-record',{waitUntil:'domcontentloaded'});
 await page.locator('.place-not-found-card a').click();await page.waitForURL('**/visitor/html/accessibility-map.html');steps.push({action:'missing-place back link',path:new URL(page.url()).pathname});
 await page.goto('https://localhost:7199/visitor/html/community-reviews.html',{waitUntil:'domcontentloaded'});
 await page.locator('a[href="./place-details.html?id=1"]').click();await page.waitForURL('**/place-details.html?id=1');
 await page.locator('.place-not-found-card').waitFor();steps.push({action:'existing static review details link',path:new URL(page.url()).pathname,query:new URL(page.url()).search,notFound:true});
 await page.locator('.navbar-brand').click();await page.waitForURL('**/visitor/html/home.html');steps.push({action:'brand home navigation',path:new URL(page.url()).pathname});
 fs.writeFileSync(path.resolve(__dirname,'../compatibility/discovery-browser/navigation.json'),JSON.stringify({steps,scope:'Disposable MVC context; no records or mocked responses'},null,2));
 console.log(JSON.stringify(steps));await context.close();}finally{await browser.close();}})().catch(e=>{console.error(e.message);process.exitCode=1;});
