'use strict';
// Accessibility readiness policy: the admin chooses which evidence counts and how much. No weight is filled in for them.
(async()=>{
 const host=document.querySelector('#adminManagement .wu-management-body');if(!host||document.getElementById('readinessPolicy'))return;
 const ar=()=>document.documentElement.lang==='ar',t=(en,a)=>ar()?a:en;
 const make=(tag,cls,text)=>{const n=document.createElement(tag);if(cls)n.className=cls;if(text!=null)n.textContent=text;return n};
 const FIXED=[
  ['navigation',t('Published indoor map with written directions','خريطة داخلية منشورة وفيها تعليمات مكتوبة'),t('Navigation','التنقل')],
  ['services',t('Services listed for the branch','خدمات مسجّلة للفرع'),t('Services','الخدمات')],
  ['reviewed-images',t('Reviewed reference photos','صور مرجعية تمت مراجعتها'),t('Evidence','الأدلة')],
  ['reviewed-map',t('Reviewed floor map image','صورة مخطط تمت مراجعتها'),t('Evidence','الأدلة')]];
 const card=make('article','content-card mt-3');card.id='readinessPolicy';
 card.append(make('p','page-label mb-1',t('ACCESSIBILITY','إمكانية الوصول')),make('h2','h4 fw-bold',t('Readiness score policy','سياسة درجة جاهزية الوصول')),
  make('p','text-secondary',t('Tick what counts and give each item a weight from 1 to 1000. A branch gets no score until this is saved. Evidence that is unknown or missing earns nothing.',
   'اختر البنود المحسوبة وأعطِ كل بند وزناً من 1 إلى 1000. لا تظهر درجة لأي فرع قبل الحفظ. الدليل الناقص أو غير المعروف لا يُحسب.')));
 const rows=make('div','vstack gap-2'),save=make('button','btn btn-wusool mt-3',t('Publish policy','نشر السياسة')),note=make('p','small mt-2 mb-0');
 save.type='button';save.disabled=true;note.setAttribute('role','status');
 card.append(rows,save,note);host.append(card);
 let state,entries=[];

 function row(key,label,category,saved,stairs){
  const line=make('div','row g-2 align-items-center'),id='rp-'+key.replace(/[^a-z0-9-]/gi,'-');
  const pick=make('div','col-12 col-md-5'),check=make('div','form-check'),box=make('input','form-check-input'),name=make('label','form-check-label',label);
  box.type='checkbox';box.id=id;box.checked=!!saved;name.htmlFor=id;check.append(box,name);pick.append(check);
  const field=(col,type,value,aria)=>{const wrap=make('div',col),input=make('input','form-control');input.type=type;input.value=value;input.setAttribute('aria-label',aria+': '+label);wrap.append(input);return[wrap,input]};
  const[categoryWrap,categoryInput]=field('col-6 col-md-3','text',saved?.category??category,t('Category','التصنيف'));categoryInput.maxLength=100;
  const[weightWrap,weightInput]=field('col-6 col-md-2','number',saved?.weight??'',t('Weight','الوزن'));weightInput.min='1';weightInput.max='1000';weightInput.placeholder=t('Weight','الوزن');
  line.append(pick,categoryWrap,weightWrap);
  let target=null;
  if(stairs){
   const wrap=make('div','col-12 col-md-2');target=make('select','form-select');target.setAttribute('aria-label',t('Counts when stairs are','تُحسب عندما يكون الدرج')+': '+label);
   for(const[value,text]of[['',t('Choose…','اختر…')],['false',t('Counts when absent','يُحسب إذا لا يوجد')],['true',t('Counts when present','يُحسب إذا يوجد')]]){const o=make('option',null,text);o.value=value;target.append(o);}
   target.value=saved?.targetAvailable==null?'':String(saved.targetAvailable);wrap.append(target);line.append(wrap);
  }
  rows.append(line);
  entries.push({key,box,categoryInput,weightInput,target,label});
 }

 function show(result){
  state=result;rows.replaceChildren();entries=[];
  const saved=new Map(result.criteria.map(c=>[c.key.toLowerCase(),c]));
  for(const[key,label,category]of FIXED)row(key,label,category,saved.get(key));
  for(const f of result.facilities)row('facility:'+f.id,f.name||f.code,t('Facilities','المرافق'),saved.get('facility:'+f.id.toLowerCase()),f.code==='stairs');
  note.textContent=result.exists?t('Published version ','النسخة المنشورة ')+result.number+' · '+new Date(result.publishedAt).toLocaleString(ar()?'ar-JO':'en-GB')
   :t('No policy published yet.','لم تُنشر أي سياسة بعد.');
 }

 save.addEventListener('click',async()=>{
  const criteria=[];
  for(const e of entries){
   if(!e.box.checked)continue;
   const weight=Number(e.weightInput.value),category=e.categoryInput.value.trim();
   if(!category||!(weight>=1&&weight<=1000)){note.textContent=t('Give a category and a weight from 1 to 1000 for: ','أدخل تصنيفاً ووزناً من 1 إلى 1000 للبند: ')+e.label;e.weightInput.focus();return;}
   const item={key:e.key,category,weight};
   if(e.target){
    if(!e.target.value){note.textContent=t('Choose when stairs count.','اختر متى يُحسب الدرج.');e.target.focus();return;}
    item.targetAvailable=e.target.value==='true';
   }
   criteria.push(item);
  }
  if(!criteria.length){note.textContent=t('Tick at least one item.','اختر بنداً واحداً على الأقل.');return;}
  save.disabled=true;
  try{
   const headers=state.exists?{'If-Match':'"'+state.version.replaceAll('-','')+'"'}:{'If-None-Match':'*'};
   show(await WusoolHttp.request('/admin/ai/readiness-policy',{method:'PUT',headers,body:{criteria}}));
  }catch(e){note.textContent=e.message;}
  finally{save.disabled=false;}
 });

 try{
  const context=await WusoolHttp.request('/auth/security-context');
  show(await WusoolHttp.request('/admin/ai/readiness-policy'));
  save.disabled=!context.permissionCodes?.includes('admin.write');
  if(save.disabled)note.textContent+=' '+t('You can view this but not change it.','يمكنك العرض دون التعديل.');
 }catch(e){note.textContent=e.message;}
})();
