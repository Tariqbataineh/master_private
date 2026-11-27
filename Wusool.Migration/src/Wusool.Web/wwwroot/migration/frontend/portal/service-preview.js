// User preview reads published SQL records; parent messages cannot supply business data.
import {refreshAccount,refreshCatalog} from './store.js';
import {services} from './data.js';
import {serviceCard} from './components.js';
const target=document.getElementById('preview');
function status(en,ar){const n=document.createElement('p');n.setAttribute('role','status');n.textContent=document.documentElement.lang==='ar'?ar:en;target.replaceChildren(n);}
try {
 await refreshAccount();await refreshCatalog();
 const query=new URLSearchParams(location.search);
 const service=query.get('serviceId')||query.get('service');
 const branch=query.get('branchId')||query.get('branch');
 const organization=query.get('organizationId')||query.get('institution');
 const selected=services.filter(s=>(!service||s.id===service)&&(!branch||s.branchId===branch)&&(!organization||s.institutionId===organization));
 if(!selected.length)status('No published service matches this selection.','لا توجد خدمة منشورة مطابقة للاختيار.');
 else target.innerHTML=selected.map(s=>serviceCard(s,true)).join('');
} catch(error){status('Service preview could not be loaded. Reload when the server is available.','تعذر تحميل معاينة الخدمات. أعد المحاولة عند توفر الخادم.');}
