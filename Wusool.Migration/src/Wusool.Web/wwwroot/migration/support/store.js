import {store,initialize,refreshAccount,showFailure,applySettings} from '../account-settings/store.js';
export {store,initialize,refreshAccount,showFailure,applySettings};
export const errorText=e=>e?.message||(document.documentElement.lang==='ar'?'تعذر إرسال الطلب.':'The request could not be submitted.');
let pending=null;
async function saveTicket(value){
 await refreshAccount();const owner=store.profile().id;
 if(value.kind!=='support')throw new Error('Only support requests are available here.');
 const body={subject:String(value.subject||'').trim(),description:String(value.description||'').trim()};
 const fingerprint=JSON.stringify({owner,...body});
 if(pending&&pending.fingerprint!==fingerprint)throw new Error(document.documentElement.lang==='ar'?'يوجد إرسال غير مؤكد. أعد المحاولة بنفس المحتوى للتحقق قبل إنشاء طلب آخر.':'A submission is unconfirmed. Retry the same content to confirm it before creating another request.');
 pending||={fingerprint,key:crypto.randomUUID()};
 try{
  const result=await window.WusoolHttp.request('/users/me/support-requests',{method:'POST',body,headers:{'Idempotency-Key':pending.key}});
  if(!result||typeof result.id!=='string'||result.subject!==body.subject||result.description!==body.description||result.status!=='Open'||typeof result.version!=='string'||!Number.isFinite(Date.parse(result.createdAt)))throw new Error('Invalid persistence confirmation.');
  pending=null;return result;
 }catch(error){if([400,401,403,413,415].includes(error.status))pending=null;throw error;}
}
export const api=()=>Object.freeze({saveTicket,request:window.WusoolHttp.request});
