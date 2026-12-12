"use strict";
(async()=>{const list=document.getElementById('sessionsList'),all=document.getElementById('terminateDemoSessions'),ar=()=>document.documentElement.lang==='ar';const selected=new Map();const sync=()=>{if(all){all.disabled=selected.size<1||selected.size>100;all.textContent=(ar()?'إبطال الأجهزة المختارة: ':'Revoke selected devices: ')+selected.size;}};sync();if(all)all.onclick=async()=>{const reason=(await WusoolDialog.prompt(ar()?'سبب الإبطال؛ قد يشمل جهازك الحالي ويتطلب دخولًا جديدًا.':'Reason; selecting this device may require a fresh login.'));if(!reason?.trim())return;all.disabled=true;try{const r=await WusoolHttp.request('/admin/security/session-records/revoke-selected',{method:'POST',body:{items:[...selected.values()],reason:reason.trim()}});if(r.revoked!==selected.size)throw Error('Revocation count unconfirmed');selected.clear();await load();}catch(e){WusoolUI.message(e.message);}finally{sync();}};if(!list)return;const search=document.getElementById('sessionSearch'),device=document.getElementById('sessionDevice'),status=document.getElementById('sessionStatus');
 const range=document.getElementById('sessionRange'),pager=document.getElementById('sessionPager'),overview=document.getElementById('sessionOverview');
 const t=(en,a)=>ar()?a:en;
 let records=[],page=1,loadVersion=0;
 const pageSize=50;
 const make=(tag,classes,text)=>{const node=document.createElement(tag);node.className=classes;if(text!=null)node.textContent=text;return node;};
 const stamp=value=>value?new Date(value).toLocaleString(ar()?'ar-JO':undefined):'—';
 function render(){
  const now=Date.now(),active=row=>!row.revokedAt&&Date.parse(row.expiresAt)>now;
  const devices=[...new Set(records.map(row=>row.deviceLabel).filter(Boolean))].sort();
  const last=Math.max(0,...records.map(row=>Date.parse(row.lastSeenAt||row.issuedAt)||0));
  const cards=[[t('Active sessions','جلسات نشطة'),records.filter(active).length,'bi-display'],[t('Device labels','أسماء الأجهزة'),devices.length,'bi-phone'],[t('Last activity','آخر نشاط'),last?stamp(last):'—','bi-calendar3'],[t('Total sessions','إجمالي الجلسات'),records.length,'bi-shield-check']];
  overview.replaceChildren(...cards.map(([label,count,icon])=>{
   const col=make('div','col-6 col-xl-3'),card=make('article','wu-management-stat'),glyph=make('i','bi '+icon+' wu-management-stat-icon'),copy=make('div','');
   glyph.setAttribute('aria-hidden','true');copy.append(make('small','',label),make('strong','',count));card.append(glyph,copy);col.append(card);return col;
  }));
  const q=search.value.trim().toLowerCase(), group=device.value, state=status.value;
  const matches=records.filter(row=>(!group||row.deviceLabel===group)&&(!state||state===(active(row)?'active':'ended'))&&
    (!q||[row.id,row.deviceLabel,row.userId].join(' ').toLowerCase().includes(q)));
  const pages=Math.max(1,Math.ceil(matches.length/pageSize));page=Math.min(page,pages);
  const offset=(page-1)*pageSize, shown=matches.slice(offset,offset+pageSize);
  const frame=make('div','table-responsive'),table=make('table','table align-middle');
  const header=table.createTHead().insertRow();
  for(const title of ['#',t('Session ID','معرّف الجلسة'),t('Device','الجهاز'),t('Account','الحساب'),t('Last activity','آخر نشاط'),t('Status','الحالة'),t('Actions','الإجراءات')]){
   const th=make('th','',title);th.scope='col';header.append(th);
  }
  const body=table.createTBody();
  for(const [idx,item] of shown.entries()){
   const row=body.insertRow(),isActive=active(item);
   for(const value of [offset+idx+1,String(item.id).slice(0,12),item.deviceLabel||'—',item.userId,stamp(item.lastSeenAt||item.issuedAt)])row.insertCell().textContent=value;
   const cell=row.insertCell();cell.append(make('span','badge '+(isActive?'badge-soft-success':'text-bg-secondary'),isActive?t('Active','نشطة'):t('Ended','منتهية')));
   const actions=row.insertCell();
   if(!isActive)continue;
   const check=make('input','form-check-input me-2');check.type='checkbox';check.checked=selected.has(item.id);
   check.setAttribute('aria-label',t('Select session ','اختيار الجلسة ')+item.id);
   check.onchange=()=>{if(check.checked)selected.set(item.id,{id:item.id,version:item.version});else selected.delete(item.id);sync();};
   const revoke=make('button','btn btn-sm btn-outline-danger',t('Revoke','إبطال'));revoke.type='button';
   revoke.onclick=async()=>{
    const reason=await WusoolDialog.prompt(t('Reason for revoking this device','سبب إبطال الجهاز'));if(!reason?.trim())return;
    revoke.disabled=true;
    try{await WusoolHttp.request('/admin/security/session-records/'+encodeURIComponent(item.id)+'/revoke',{method:'POST',headers:{'If-Match':'"'+item.version.replaceAll('-','')+'"'},body:{reason:reason.trim()}});await load();}
    catch(error){WusoolUI.message(error.message);revoke.disabled=false;}
   };
   actions.append(check,revoke);
  }
  if(!shown.length){const td=body.insertRow().insertCell();td.colSpan=7;td.textContent=t('No matching sessions.','لا توجد جلسات مطابقة.');}
  frame.append(table);list.replaceChildren(frame);
  range.textContent=shown.length?t(`Showing ${offset+1}–${offset+shown.length} of ${matches.length}`,`عرض ${offset+1}–${offset+shown.length} من ${matches.length}`):'';
  pager.replaceChildren();
  for(const [label,target] of [[t('Previous','السابق'),page-1],[t('Next','التالي'),page+1]]){
   const button=make('button','btn btn-sm btn-outline-secondary',label);
   button.type='button';button.disabled=target<1||target>pages;button.onclick=()=>{page=target;render();pager.querySelector('button:not(:disabled)')?.focus();};pager.append(button);
  }
  pager.hidden=pages<=1;
 }
 async function load(){
  const token=++loadVersion;
  try{
   const rows=[];
   for(let number=1;number<=100000;number++){
    const result=await WusoolHttp.request('/admin/security/session-records?page='+number);
    if(token!==loadVersion)return;
    if(!Array.isArray(result.items)||result.cookieBinding!=='enforced-new-login-legacy-rejected')throw Error('Invalid session registry');
    rows.push(...result.items);
    if(rows.length>=result.total)break;
    if(!result.items.length)throw Error('Registry changed; reload');
   }
   records=rows;selected.clear();sync();
   const previous=device.value;
   const labels=[...new Set(records.map(row=>row.deviceLabel).filter(Boolean))].sort();
   device.replaceChildren(new Option(t('All Devices','كل الأجهزة'),''),...labels.map(label=>new Option(label,label)));
   if(labels.includes(previous))device.value=previous;
   render();
  }catch(error){WusoolUI.message(error.message);}
 }
 const reset=()=>{page=1;render();};
 search.addEventListener('input',reset);device.addEventListener('change',reset);status.addEventListener('change',reset);
 document.addEventListener('wxi:language',render);
 await load();
})();
