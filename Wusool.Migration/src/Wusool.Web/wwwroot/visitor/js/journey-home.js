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
 let frame=0,lastJourneyState=null;const reduced=matchMedia('(prefers-reduced-motion: reduce)');
 // Reveal the whole section only when its leading edge reaches the arrival
 // line (55% of viewport height), rather than when it first enters the screen.
 const panels=arrival.querySelectorAll('.academy-arrival-copy,.destination-join');
 journey.classList.add('journey-popups-enabled');
 panels.forEach(panel=>panel.classList.add('journey-pop-panel'));
 const update=()=>{frame=0;const bounds=journey.getBoundingClientRect();const p=Math.max(0,Math.min(1,-bounds.top/Math.max(1,journey.offsetHeight-innerHeight)));
 panels.forEach(panel=>{
   const rect=panel.getBoundingClientRect();
   if(reduced.matches)panel.classList.add('journey-pop-visible');
   else if(rect.top>=innerHeight||rect.bottom<=0)panel.classList.remove('journey-pop-visible');
   else if(rect.top<=innerHeight*.55)panel.classList.add('journey-pop-visible');
 });
 const visible=bounds.top<innerHeight*.8&&bounds.bottom>=innerHeight;
 hudBottom.style.visibility=visible?'visible':'hidden';
 const joins=arrival.querySelector('.destination-grid')?.getBoundingClientRect();
 if(joins&&joins.top<innerHeight&&joins.bottom>0)hudBottom.style.visibility='hidden';
 const atAcademy=arrival.getBoundingClientRect().top<innerHeight*.65;
 const state=atAcademy?'academy':'intro';
 if(state!==lastJourneyState){
   lastJourneyState=state;
   document.getElementById('journeyDirection').textContent=atAcademy?'You have arrived at Orange Academy':'Your journey starts here';
   document.getElementById('journeyDetail').textContent=atAcademy?'Select the building for details · Continue to the footer':'Follow the road to Orange Coding Academy';
 }
 journey.querySelector('.journey-track-bar span').style.width=`${p*100}%`;
 document.getElementById('journeyPercent').textContent=`${Math.round(p*100)}%`;
 const orgs=[...journey.querySelectorAll('.organization-stop')],orgIndex=orgs.findIndex(el=>{const r=el.getBoundingClientRect();return r.top<=0&&r.bottom>0;});let distance=0,focus=0,side=0,key='approach';const smooth=n=>{n=Math.max(0,Math.min(1,n));return n*n*(3-2*n);};
 if(orgIndex>=0){const el=orgs[orgIndex],t=Math.max(0,Math.min(1,-el.getBoundingClientRect().top/el.offsetHeight)),starts=[80,127,175,220],holds=[92,142,190,235],ends=[127,175,220,262];distance=t<.24?starts[orgIndex]+(holds[orgIndex]-starts[orgIndex])*smooth(t/.24):t<.72?holds[orgIndex]:holds[orgIndex]+(ends[orgIndex]-holds[orgIndex])*smooth((t-.72)/.28);focus=smooth(t/.2)*(1-smooth((t-.74)/.26));side=Number(el.dataset.side);key=el.dataset.stop;}
 else if(arrival.getBoundingClientRect().top<=0){distance=328;key='orange';}
 else if(orgs.at(-1)?.getBoundingClientRect().bottom<=0){const start=orgs.at(-1).getBoundingClientRect().bottom,end=arrival.getBoundingClientRect().top;distance=end<=start?328:262+66*Math.max(0,Math.min(1,-start/(end-start)));}
 else{const intro=journey.querySelector('.journey-intro');distance=80*Math.max(0,Math.min(1,-intro.getBoundingClientRect().top/intro.offsetHeight));}
 if(orgIndex>=0){const stop=window.WusoolShowcaseStops?.[orgIndex],ar=document.documentElement.dir==='rtl';document.getElementById('journeyDirection').textContent=stop?.name[ar?'ar':'en']||key;document.getElementById('journeyDetail').textContent=ar?'تابع الطريق نحو أورانج':'Continue along the street toward Orange';lastJourneyState=null;}
 orgs.forEach((el,i)=>el.querySelector('.showcase-panel').classList.toggle('is-current',i===orgIndex));
 journey.classList.toggle('at-academy',atAcademy);journey.dispatchEvent(new CustomEvent('journey-progress',{detail:{p,atAcademy,distance,focus,side,key,stopIndex:orgIndex,reduced:reduced.matches}}));};
 const schedule=()=>{if(!frame)frame=requestAnimationFrame(update);};
 addEventListener('scroll',schedule,{passive:true});addEventListener('resize',schedule);reduced.addEventListener('change',schedule);
 const layoutObserver=new ResizeObserver(schedule);
 layoutObserver.observe(content);
 if(header)new ResizeObserver(()=>{
   journey.style.setProperty('--visitor-header-height',`${header.offsetHeight}px`);
 }).observe(header);
 const stage=journey.querySelector('.journey-stage');
 const loadWorld=new IntersectionObserver(([entry])=>{
   if(entry.intersectionRatio<.35)return;
   loadWorld.disconnect();
   import('./journey-world.js')
     .then(world=>{world.startWorld(journey);schedule();})
     .catch(error=>{
       journey.classList.add('journey-fallback');
       void import('./orange-exploration.js').then(module=>module.mountOrange(journey));
       console.warn('Wusool 3D unavailable; Home content remains usable.',error);
     });
 },{threshold:.35});
 loadWorld.observe(stage);
 schedule();
})();

