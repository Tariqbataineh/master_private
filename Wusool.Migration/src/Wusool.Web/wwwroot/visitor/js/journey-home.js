(() => {
 'use strict';
 const journey=document.querySelector('.wusool-journey');
 if(!journey)return;
 journey.removeAttribute('translate');
 journey.setAttribute('lang','en');journey.setAttribute('translate','yes');
 const content=journey.querySelector('.journey-content'),arrival=journey.querySelector('.academy-stop');
 const header=journey.parentElement.querySelector(':scope > .visitor-header');
 const hudBottom=journey.querySelector('.journey-bottom');
 journey.append(hudBottom);
 const dialog=document.getElementById('academyDetails');
 const open=()=>{if(!dialog.open)dialog.showModal();};
 journey.querySelector('.academy-hotspot').addEventListener('click',open);
 journey.querySelector('.academy-preview').addEventListener('click',open);
 dialog.querySelector('.academy-close').addEventListener('click',()=>dialog.close());
 dialog.addEventListener('click',e=>{if(e.target===dialog)dialog.close();});
 let frame=0,lastJourneyState=null,lastPercent=-1,cameraAtAcademy=false;const reduced=matchMedia('(prefers-reduced-motion: reduce)');
 const orgs=[...journey.querySelectorAll('.organization-stop')];
 const panels=orgs.map(stop=>stop.querySelector('.showcase-panel'));
 const intro=journey.querySelector('.journey-intro');
 const track=journey.querySelector('.journey-track-bar span');
 const percent=document.getElementById('journeyPercent');
 const direction=document.getElementById('journeyDirection');
 const detail=document.getElementById('journeyDetail');
 const academyCard=arrival.querySelector('.academy-arrival-copy');
 journey.classList.add('journey-popups-enabled');
 academyCard.classList.add('journey-pop-panel');
 const update=()=>{frame=0;const bounds=journey.getBoundingClientRect();const p=Math.max(0,Math.min(1,-bounds.top/Math.max(1,journey.offsetHeight-innerHeight)));
 const arrivalBounds=arrival.getBoundingClientRect();
 const arrivalLine=Math.max(0,header?.getBoundingClientRect().bottom??0)+1;
 const reachedAcademy=arrivalBounds.top<=arrivalLine;
 const atAcademy=reachedAcademy&&arrivalBounds.bottom>arrivalLine&&(cameraAtAcademy||journey.classList.contains('journey-fallback'));
 academyCard.classList.toggle('journey-pop-visible',atAcademy);
 academyCard.inert=!atAcademy;
 const visible=bounds.top<innerHeight*.8&&bounds.bottom>=innerHeight;
 hudBottom.style.visibility=visible&&!atAcademy?'visible':'hidden';
 track.style.width=`${p*100}%`;
 const progress=Math.round(p*100);
 if(progress!==lastPercent){
   lastPercent=progress;
   percent.textContent=`${progress}%`;
 }
 const orgIndex=reachedAcademy?-1:orgs.findIndex(el=>{const r=el.getBoundingClientRect();return r.top<=0&&r.bottom>0;});
 const ar=document.documentElement.dir==='rtl';
 const state=orgIndex>=0?`${orgIndex}:${ar}`:atAcademy?'academy':'intro';
 if(state!==lastJourneyState){
   lastJourneyState=state;
   const stop=window.WusoolShowcaseStops?.[orgIndex];
   direction.textContent=orgIndex>=0?(stop?.name[ar?'ar':'en']||orgs[orgIndex].dataset.stop):atAcademy?'You have arrived at Orange Academy':'Your journey starts here';
   detail.textContent=orgIndex>=0?(ar?'تابع الطريق نحو أورانج':'Continue along the street toward Orange'):atAcademy?'Select the building for details · Continue to the footer':'Follow the road to Orange Coding Academy';
 }
 let distance=0,focus=0,side=0,key='approach';const smooth=n=>{n=Math.max(0,Math.min(1,n));return n*n*(3-2*n);};
 if(reachedAcademy){distance=328;key='orange';}
 else if(orgIndex>=0){const el=orgs[orgIndex],t=Math.max(0,Math.min(1,-el.getBoundingClientRect().top/el.offsetHeight)),starts=[80,127,175,220],holds=[92,142,190,235],ends=[127,175,220,262];distance=t<.24?starts[orgIndex]+(holds[orgIndex]-starts[orgIndex])*smooth(t/.24):t<.72?holds[orgIndex]:holds[orgIndex]+(ends[orgIndex]-holds[orgIndex])*smooth((t-.72)/.28);focus=smooth(t/.2)*(1-smooth((t-.74)/.26));side=Number(el.dataset.side);key=el.dataset.stop;}
 else if(orgs.at(-1)?.getBoundingClientRect().bottom<=0){const start=orgs.at(-1).getBoundingClientRect().bottom,end=arrival.getBoundingClientRect().top;distance=end<=start?328:262+66*Math.max(0,Math.min(1,-start/(end-start)));}
 else{distance=80*Math.max(0,Math.min(1,-intro.getBoundingClientRect().top/intro.offsetHeight));}
 panels.forEach((panel,i)=>panel.classList.toggle('is-current',i===orgIndex&&focus>=.6));
 journey.classList.toggle('at-academy',atAcademy);journey.dispatchEvent(new CustomEvent('journey-progress',{detail:{p,atAcademy,distance,focus,side,key,stopIndex:orgIndex,reduced:reduced.matches}}));};
 const schedule=()=>{if(!frame)frame=requestAnimationFrame(update);};
 journey.addEventListener('academy-camera-arrival',event=>{
   cameraAtAcademy=event.detail;
   schedule();
 });
 addEventListener('scroll',schedule,{passive:true});addEventListener('resize',schedule);reduced.addEventListener('change',schedule);
 document.addEventListener('wxi:language',schedule);
 const layoutObserver=new ResizeObserver(schedule);
 layoutObserver.observe(content);
 if(header)new ResizeObserver(()=>{
   journey.style.setProperty('--visitor-header-height',`${header.offsetHeight}px`);
 }).observe(header);
 const stage=journey.querySelector('.journey-stage');
 const scriptUrl=new URL(document.currentScript.src);
 const worldUrl=new URL('./journey-world.js',scriptUrl);
 worldUrl.search=scriptUrl.search;
 const loadWorld=new IntersectionObserver(([entry])=>{
   if(entry.intersectionRatio<.35)return;
   loadWorld.disconnect();
   import(worldUrl.href)
     .then(world=>{world.startWorld(journey);schedule();})
     .catch(error=>{
       journey.classList.add('journey-fallback');
       schedule();
       void import('./orange-exploration.js').then(module=>module.mountOrange(journey));
       console.warn('Wusool 3D unavailable; Home content remains usable.',error);
     });
 },{threshold:.35});
 loadWorld.observe(stage);
 schedule();
})();

