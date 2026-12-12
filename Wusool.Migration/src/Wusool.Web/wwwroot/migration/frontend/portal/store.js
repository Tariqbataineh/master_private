// User-only server adapter. Module arrays are transient render state, never persistence.
import {institutions,branches,services,categoryLabel} from './data.js';
import {initialize as initializeProfile, store as profileStore} from '../../user-profile/store.js';
let account=null,bookingRows=[],favorites=[];
const request=(path,options)=>window.WusoolHttp.request(path,options);
const unavailable=()=>{throw new Error(document.documentElement.lang==='ar'?'هذه العملية غير متاحة من الخادم بعد؛ لم تُحفظ بيانات.':'This operation is unavailable from the server; no data was saved.');};
export const rootUrl=new URL('/',location.origin);
export const loginUrl=()=>'/visitor/html/login.html?returnTo='+encodeURIComponent((window.WusoolPagePath || location.pathname)+location.search);
export const errorText=e=>e?.message||'Server operation unavailable.';
export const signedAccount=()=>account;
export async function refreshAccount(){const a=await request('/auth/me');if(!a||a.role!=='User'||a.authenticationStatus!=='authenticated'||typeof a.id!=='string')throw new Error('Invalid authenticated User context.');account=Object.freeze({...a});return account;}
export const requireUser=async()=>{await refreshAccount();return true;};
export async function pages(path){const rows=[];for(let page=1;page<=1000;page++){const r=await request(path+'?page='+page+'&pageSize=100');if(!r||!Array.isArray(r.items)||!Number.isSafeInteger(r.total)||r.page!==page)throw new Error('Invalid server page.');rows.push(...r.items);if(rows.length>=r.total)return rows;if(!r.items.length)throw new Error('Server collection changed; reload.');}throw new Error('Collection too large.');}
async function refreshFavorites(){const r=await request('/users/me/portal/favorites');if(!r||!Array.isArray(r.items))throw new Error('Invalid favorites response.');favorites=r.items.map(x=>x.kind==='service'?'service:'+x.branchId+':'+x.id:x.kind==='catalog-service'?'catalog-service:'+x.id:x.id);return favorites;}
// Scoped geometry repair: unified-ui resets min-height despite absolutely positioned card content.
const cardStyle=document.createElement('link');cardStyle.rel='stylesheet';cardStyle.href='/migration/frontend/portal/catalog-compatibility.css';document.head.append(cardStyle);
export async function refreshCatalog(){const r=await request('/users/me/portal/catalog');if(!r||!['organizations','branches','services'].every(k=>Array.isArray(r[k])))throw new Error('Invalid catalog response.');
 branches.splice(0,branches.length,...r.branches.map(b=>({...b,name:b.branchName,accessibility:Object.fromEntries(b.facilities.map(f=>[f.code,f.verified!==true?'not-sure':f.available===true?'available':f.available===false?'not-available':'not-sure'])),bookingMode:b.bookingEnabled?'internal':'unavailable'})));
 // Index the SQL-backed catalog response once instead of repeatedly scanning it for each card.
 const branchesByOrganization=new Map(),branchesById=new Map();
 for(const branch of branches){branchesById.set(branch.id,branch);const group=branchesByOrganization.get(branch.organizationId)||[];group.push(branch);branchesByOrganization.set(branch.organizationId,group);}
 institutions.splice(0,institutions.length,...r.organizations.map(o=>({...o,baseName:o.name,baseDescription:o.description||'',category:categoryLabel(o.type),branches:branchesByOrganization.get(o.id)||[],tagline:o.description||'',rating:o.rating,reviewCount:o.reviewCount})));
 const organizationTypeById=new Map(r.organizations.map(o=>[o.id,o.type]));
 services.splice(0,services.length,...r.services.map(s=>({...s,institutionId:s.organizationId,branchName:branchesById.get(s.branchId)?.branchName||'',category:categoryLabel(s.category||organizationTypeById.get(s.organizationId)),duration:s.durationMinutes,favoriteId:'service:'+s.branchId+':'+s.id})));
 services.push(...r.organizationServices.map(s=>({...s,institutionId:s.organizationId,branchId:null,branchName:'',bookingEligible:false,unbookableReason:'BRANCH_SELECTION_REQUIRED',category:categoryLabel(s.category),favoriteId:'catalog-service:'+s.id})));
 localizeCatalog();
 return r;}
// Organization display names/descriptions follow the interface language (server translations,
// falling back to the stored name). Branch rows carry the organization name, so refresh them too.
export function localizeCatalog(language=document.documentElement.lang==='ar'?'ar':'en'){
 const en=language!=='ar';
 const byId=new Map();
 for(const o of institutions){
  o.name=(en?o.nameEn:o.nameAr)||o.baseName||o.name;
  o.tagline=(en?o.descriptionEn:o.descriptionAr)||o.baseDescription||'';
  o.baseAddress??=o.address;o.baseCity??=o.city;
  o.address=(en&&o.addressEn)||o.baseAddress;o.city=(en&&o.cityEn)||o.baseCity;
  byId.set(o.id,o.name);
 }
 const branchNames=new Map();
 for(const b of branches){
  b.baseBranchName??=b.branchName;
  b.branchName=(en&&b.branchNameEn)||b.baseBranchName;
  b.baseAddress??=b.address;b.baseCity??=b.city;
  b.address=(en&&b.addressEn)||b.baseAddress;b.city=(en&&b.cityEn)||b.baseCity;
  b.name=b.branchName;
  branchNames.set(b.id,b.branchName);
  if(byId.has(b.organizationId))b.organizationName=byId.get(b.organizationId);
 }
 for(const v of services){
  v.baseName??=v.name;v.baseDescription??=v.description;
  v.name=(en&&v.nameEn)||v.baseName;
  v.description=(en&&v.descriptionEn)||v.baseDescription;
  if(v.branchId&&branchNames.has(v.branchId))v.branchName=branchNames.get(v.branchId);
 }
 for(const r of bookingRows)localizeBooking(r,language);
}
// Booking rows: branch/service names from server translations, status + weekday in the UI language.
function localizeBooking(r,language=document.documentElement.lang==='ar'?'ar':'en'){
 const en=language!=='ar';
 r.baseBranchName??=r.branchName;r.baseServiceName??=r.serviceName;
 r.branchName=(en&&r.branchNameEn)||r.baseBranchName;r.branch=r.branchName;
 r.serviceName=(en&&r.serviceNameEn)||r.baseServiceName;
 r.baseAddress??=r.address;r.baseCity??=r.city;
 r.address=(en&&r.addressEn)||r.baseAddress;r.city=(en&&r.cityEn)||r.baseCity;
 r.status=statusLabel(r.statusCode);
 r.day=new Intl.DateTimeFormat(en?'en':'ar-JO',{weekday:'long',timeZone:'UTC'}).format(new Date(r.date+'T12:00:00Z'));
 return r;
}
const labels={pending:'Pending approval',confirmed:'Confirmed','in-progress':'In progress',completed:'Completed',cancelled:'Cancelled','no-show':'No show',waitlisted:'Waitlisted'};
const labelsAr={pending:'بانتظار الموافقة',confirmed:'مؤكد','in-progress':'قيد التنفيذ',completed:'مكتمل',cancelled:'ملغي','no-show':'لم يحضر',waitlisted:'قائمة الانتظار'};
export const statusLabel=v=>(document.documentElement.lang==='ar'?labelsAr[v]:labels[v])||labels[v]||v;
export const isPastVisit=b=>['pending','confirmed','waitlisted'].includes(b.statusCode)&&Date.parse(b.date+'T'+b.time+':00+03:00')+b.durationMinutes*60000<Date.now();
export async function refreshBookings(){bookingRows=(await pages('/bookings')).map(b=>localizeBooking({...b,institutionId:b.organizationId,statusCode:b.status}));return bookingRows;}
async function rawBooking(id){return request('/bookings/'+encodeURIComponent(id));}
const tag=b=>({'If-Match':'"'+b.version.replaceAll('-','')+'"'});
async function mutate(id,path,body){const b=await rawBooking(id);if(!Number.isSafeInteger(body.expectedRevision)||body.expectedRevision!==b.revision)throw new Error('Booking changed; reload before retrying.');const result=await request('/bookings/'+id+path,{method:'POST',headers:tag(b),body:{...body,expectedRevision:b.revision}});await refreshBookings();return result;}
async function logout(){window.WusoolHttp.invalidate();await request('/auth/logout',{method:'POST'});window.WusoolHttp.invalidate();let cleared=false;try{await request('/auth/me');}catch(e){if(e.code==='UNAUTHENTICATED')cleared=true;else throw e;}if(!cleared)throw new Error('Logout not confirmed.');location.assign('/visitor/html/login.html');}
let previewProfile=null;const exams=new Map();
async function recruitmentList(kind){
 const path=kind==='vacancies'?'/users/me/jobs':kind==='applications'?'/users/me/job-applications':'/users/me/recruitment/'+kind;
 const r=kind==='vacancies'||kind==='applications'?{items:await pages(path)}:await request(path);if(!Array.isArray(r?.items))throw new Error('Invalid recruitment response.');
 return r.items.map(x=>{if(kind==='exams'){exams.set(x.id,x);return {...x,savedAnswers:Object.fromEntries((x.savedAnswers||[]).map(a=>[a.questionId,x.questions.find(q=>q.id===a.questionId)?.options.find(o=>o.id===a.optionId)?.text||''])),questions:(x.questions||[]).map(q=>({...q,options:q.options.map(o=>o.text)}))};}return {...x,visitId:x.bookingId||null,revision:x.version};});
}
async function recruitmentAction(kind,id,action,answers=null,expected){if(typeof expected!=='string')throw new Error('Reload the resource before changing it.');const rows=await recruitmentList(kind);const row=rows.find(x=>x.id===id);if(!row)throw new Error('Resource unavailable.');const written=await request('/users/me/recruitment/'+kind+'/'+id+'/actions',{method:'POST',headers:tag({version:expected}),body:{action,answers}});const current=(await recruitmentList(kind)).find(x=>x.id===id);if(kind==='exams'&&(!current||typeof written?.version!=='string'||current.version!==written.version))throw Object.assign(new Error('The record changed after this action. Reload to review the current server state.'),{status:412,code:'CONFLICT'});return current;}
function examAnswers(id,answers){const exam=exams.get(id);if(!exam)throw new Error('Load the exam first.');return Object.entries(answers||{}).filter(([,value])=>value).map(([questionId,value])=>{const option=exam.questions.find(q=>q.id===questionId)?.options.find(o=>o.text===value);if(!option)throw new Error('Invalid exam answer.');return {questionId,answer:option.id};});}
const facade=Object.freeze({mode:'api',getCurrentAccount:refreshAccount,getBookings:async()=>{await refreshBookings();return bookingRows;},places:async()=>({items:branches}),
 getReviews:async()=>{const [mine,community]=await Promise.all([pages('/users/me/reviews'),pages('/users/me/community-reviews')]);return [...new Map([...community,...mine].map(x=>[x.id,x])).values()];},
 getBookingAvailability:async(id,date,service,options={})=>request('/users/me/booking-availability?branchId='+encodeURIComponent(id)+'&date='+encodeURIComponent(date)+'&serviceId='+encodeURIComponent(service)+'&requiresAssistant='+Boolean(options.requiresAssistant)+(options.excludeBookingId?'&excludeBookingId='+encodeURIComponent(options.excludeBookingId):'')),
 updateBooking:async(id,input)=>{const b=await rawBooking(id);if(input.expectedRevision!==b.revision)throw new Error('Booking changed; reload.');const updated=await request('/bookings/'+id+'/appointment',{method:'PATCH',headers:tag(b),body:{branchId:b.branchId,serviceId:b.serviceId,date:input.date,time:input.time,requiresAssistant:Boolean(input.requiresAssistant),reason:input.reason||'User requested rescheduling',expectedRevision:b.revision,timeZone:'Asia/Amman'}});await refreshBookings();return updated;},
 cancelBooking:(id,reason,expectedRevision)=>mutate(id,'/cancel',{reason,expectedRevision}),
 getVisitTracking:id=>request('/users/me/bookings/'+id+'/tracking'),
 journey:Object.freeze({change:(id,action,input={})=>mutate(id,'/journey',{action,reason:input.reason||'',expectedRevision:input.expectedRevision,timeZone:'Asia/Amman'}),appointment:b=>Date.parse(b.date+'T'+b.time+':00+03:00')}),
 visits:Object.freeze({respond:(id,accept,reason,expectedRevision)=>mutate(id,'/appointment/response',{accept,reason,expectedRevision}),pass:id=>request('/bookings/'+id+'/pass'),fit:unavailable}),
 recruitment:Object.freeze({list:recruitmentList,
 profile:async()=>{const p=await request('/users/me/profile');previewProfile=p;return {...p.career,displayName:p.name,emailAddress:account.email,phoneNumber:p.phone,cvFileName:p.cv?.name,cvDocument:p.cv};},
 apply:(id,input)=>{if(!previewProfile)throw new Error('Review your profile before submitting.');return request('/users/me/jobs/'+id+'/applications',{method:'POST',body:{consent:input.consent,profileVersion:previewProfile.version.replace(/^([0-9a-f]{8})([0-9a-f]{4})([0-9a-f]{4})([0-9a-f]{4})([0-9a-f]{12})$/i,'$1-$2-$3-$4-$5'),answers:Object.entries(input.answers||{}).map(([questionId,answer])=>({questionId,answer}))}});},
 trackApplication:async id=>{const rows=await recruitmentList('applications');const application=rows.find(x=>x.id===id);if(!application)throw new Error('Application unavailable.');const [interviews,offers,exams]=await Promise.all(['interviews','offers','exams'].map(recruitmentList));const appInterviews=interviews.filter(x=>x.applicationId===id),appOffers=offers.filter(x=>x.applicationId===id),appExams=exams.filter(x=>x.applicationId===id);const exam=appExams.at(0);const doneInterview=appInterviews.some(x=>x.status==='ended');const activeInterview=appInterviews.some(x=>['invited','confirmed'].includes(x.status));const accepted=appOffers.some(x=>x.status==='accepted');return {application,steps:[{key:'applied',done:true,label:'Application submitted'},{key:'exam',done:exam&&['reviewed','failed'].includes(exam.status),active:exam&&['sent','in-progress','under-review'].includes(exam.status),label:exam?'Assessment status':'No assessment assigned'},{key:'interview',done:doneInterview,active:activeInterview,label:'Interview'},{key:'decision',done:application.decision!=='pending',active:application.decision==='pending',label:'Organization decision'},{key:'offer',done:accepted||appOffers.some(x=>x.status==='declined'),active:appOffers.some(x=>x.status==='issued'),label:'Offer'},{key:'start',done:application.employmentStatus==='start-confirmed'||appOffers.some(x=>x.employmentStatus==='start-confirmed'),label:'Employment start'}],interviews:appInterviews,offers:appOffers,exams:appExams};},
 respond:(id,revision,response)=>recruitmentAction('interviews',id,response,null,revision),offerAction:(id,revision,action)=>recruitmentAction('offers',id,action,null,revision),join:async id=>{
   const rows=await recruitmentList('interviews');
   const url=rows.find(row=>row.id===id)?.meeting?.localJoinUrl;
   if(!url)throw Error('The local meeting opens after confirmation, 30 minutes before the interview.');
   return {joinUrl:url};
 },
 startExam:(id,revision)=>recruitmentAction('exams',id,'start',null,revision),saveExamAnswers:(id,revision,input)=>recruitmentAction('exams',id,'save',examAnswers(id,input.answers),revision),submitExam:(id,revision,input={})=>recruitmentAction('exams',id,'submit',input.answers?examAnswers(id,input.answers):null,revision)
 })});
export const api=()=>facade;

const settings = () => {
    const preferences = window.WusoolUserPreferences;

    if (!preferences?.accessibility) {
        throw new Error(
            'SQL-backed accessibility preferences are unavailable.'
        );
    }

    const value = preferences.accessibility();

    if (!value) {
        throw new Error(
            'Accessibility preferences have not loaded.'
        );
    }

    return value;
};

export function applySettings(value=settings()){document.documentElement.style.fontSize=({normal:'16px',large:'18px',xlarge:'20px'})[value.size]||'16px';for(const k of ['contrast','motion','focus','magnify'])document.documentElement.classList.toggle('a11y-'+k,Boolean(value[k]));}

// Keep SQL-backed operations independent: a failed bookings query must not block the catalog dashboard.
// Each dependent view still fails closed if its required server data cannot be loaded.
async function initializeUserPortal(){
 const step=async(name,operation)=>{try{return await operation();}catch(e){throw new Error('User Portal '+name+' failed: '+(e?.message||'Server unavailable.'),{cause:e});}};
 await step('authentication',()=>refreshAccount());
 const page=document.body.dataset.page;
 // The profile store owns the SQL-backed draft and its concurrency token.
 // Initialize it before rendering or saving the Portal profile page.
 if(page==='user-profile')await step('profile',()=>initializeProfile());
 // Requests below are independent once the authenticated User is verified.
 // Promise.all keeps failures visible while avoiding serial network waiting.
 const tasks=[
  step('accessibility preferences',()=>{
   if(!window.WusoolUserPreferences?.initialize)throw new Error('SQL-backed accessibility preferences are unavailable.');
   return window.WusoolUserPreferences.initialize();
  })
 ];
 // Only renderers that read catalog/favorite arrays pay for these requests.
 // Legacy document entry points load their own dependencies explicitly.
 const catalogPages=new Set(['user-dashboard','institutions','service-directory','organization-services','plan-visit','my-visits','my-tickets','saved-places','explore-places','reschedule-visit']);
 if(catalogPages.has(page))tasks.push(step('published catalog',()=>refreshCatalog()));
 if(['user-dashboard','institutions','service-directory','organization-services','saved-places','explore-places'].includes(page))tasks.push(step('favorites',()=>refreshFavorites()));
 if(['my-visits','my-tickets','reschedule-visit'].includes(page))tasks.push(step('bookings',()=>refreshBookings()));
 await Promise.all(tasks);
 return true;
}
export const store=Object.freeze({initialize:initializeUserPortal,
 profile:()=>document.body.dataset.page==='user-profile'?profileStore.profile():account,settings,bookings:()=>bookingRows,favorites:()=>favorites,logout,
 toggleFavorite:async key=>{const parts=String(key).split(':');const kind=parts[0]==='catalog-service'?'catalog-service':parts[0]==='service'?'service':branches.some(b=>b.id===key)?'branch':'organization';const id=['service','catalog-service'].includes(kind)?parts.at(-1):key;await request('/users/me/portal/favorites/'+kind+'/'+encodeURIComponent(id),{method:favorites.includes(key)?'DELETE':'PUT'});await refreshFavorites();return favorites.includes(key);},
 createBooking:async(draft,key)=>{const value=await request('/bookings',{method:'POST',headers:{'Idempotency-Key':key},body:{branchId:draft.branchId,serviceId:draft.serviceId,date:draft.date,time:draft.time,requiresAssistant:Boolean(draft.assistance),purpose:draft.notes||draft.purpose||'',guidanceMethod:draft.guidanceMethod||null,timeZone:'Asia/Amman'}});await refreshBookings();return value;},

    saveProfile: (value, cv = null) => profileStore.saveProfile(value, cv),

    saveSettings: async (draft) => {
        const preferences = window.WusoolUserPreferences;

        if (!preferences?.saveAccessibility) {
            throw new Error(
                'SQL-backed accessibility saving is unavailable.'
            );
        }

        try {
            return await preferences.saveAccessibility(draft);
        } catch (error) {
            applySettings();
            throw error;
        }
    }
});
