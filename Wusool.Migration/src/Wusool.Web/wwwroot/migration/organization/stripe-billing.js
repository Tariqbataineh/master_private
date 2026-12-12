'use strict';
// Wusool organization plans & payment. Identity, price, billing authority and payment verification
// remain server-controlled; the browser only selects a configured price, branch count and method.
(async () => {
 const main=document.querySelector('main'); if(!main||document.getElementById('stripeSandboxBilling'))return;
 const page=(window.WusoolPagePath || location.pathname).split('/').pop(), dedicated=['subscription-checkout.html','subscription-plans.html','payment-success.html','payment-failed.html'].includes(page);
 const manage=main.id==='organizationSubscription';
 const sheet=document.createElement('link');sheet.rel='stylesheet';sheet.href='/migration/organization/stripe-billing.css?v=15';document.head.append(sheet);
 const region=document.createElement('section');region.id='stripeSandboxBilling';region.className='wp';region.setAttribute('aria-label','Wusool billing');region.setAttribute('data-no-translate','');region.setAttribute('translate','no');
 if(dedicated)main.replaceChildren(region);else main.prepend(region);
 // The billing widget replaces the older "Manage Your Wusool Plan" blocks on the subscription page.
 if(manage||page==='subscription-management.html')for(const n of [...main.children])if(n!==region)n.style.setProperty('display','none','important');

 const ar=()=>document.documentElement.lang==='ar',t=(en,a)=>ar()?a:en;
 const el=(tag,cls,text)=>{const n=document.createElement(tag);if(cls)n.className=cls;if(text!==undefined)n.textContent=text;return n;};
 const TIERS=[
  {key:'starter',code:'wusool-branches-starter',min:1,max:1,name:['Starter','الأساسية'],tag:['For a single location','لموقع واحد']},
  {key:'business',code:'wusool-branches-business',min:2,max:5,name:['Business','الأعمال'],tag:['For growing networks','للشبكات المتنامية'],popular:true},
  {key:'enterprise',code:'wusool-branches-enterprise',min:6,max:100,name:['Enterprise','المؤسسات'],tag:['For large organizations','للمؤسسات الكبيرة']}];
 const FEATURES={serviceManagement:['Service management','إدارة الخدمات'],bookingManagement:['Booking management','إدارة الحجوزات'],queueManagement:['Queue management','إدارة الطوابير'],accessibilityEvidence:['Accessibility evidence','أدلة إمكانية الوصول'],reporting:['Reports & analytics','التقارير والتحليلات'],auditHistory:['Full audit history','سجل تدقيق كامل']};
 const states={pending:['Pending','قيد الانتظار'],succeeded:['Paid','مدفوعة'],expired:['Expired','منتهية'],failed:['Failed','فشلت'],cancelled:['Cancelled','ملغاة']};
 const stateText=s=>states[s]?t(...states[s]):t('Unknown','غير معروف');

 let info=null,result=null,error='',notice='',busy=false,loading=true,cliqEnabled=false;
 let command=crypto.randomUUID(),selectedPrice=null,tier='starter',branchCount=1,cycle='monthly',method='card';
 const cliqBase='/org/actions/billing/cliq/';
 let addCount=1,quote=null,quoteError='',quoteSeq=0,quoteTimer=0,reviewOpen=false,cancelRefreshTimer=0;

 const money=(amount,currency)=>{const n=Number(amount);return new Intl.NumberFormat(ar()?'ar-JO':'en-US',{style:'currency',currency,minimumFractionDigits:Number.isInteger(n)?0:2,maximumFractionDigits:currency==='JOD'?3:2}).format(n);};
 const date=v=>{const d=new Date(v);return Number.isNaN(d.getTime())?'—':d.toLocaleDateString(ar()?'ar-JO':'en-GB',{day:'numeric',month:'short',year:'numeric'});};

 async function call(path,body,base='/org/actions/billing/stripe/'){const headers={Accept:'application/json'};if(body!==undefined){const r=await fetch('/api/auth/antiforgery',{credentials:'same-origin',cache:'no-store'});if(!r.ok)throw Error(t('Security token unavailable. Please sign in again.','تعذر الحصول على رمز الحماية. يرجى تسجيل الدخول مجددًا.'));const token=await r.json();if(typeof token.requestToken!=='string'||!token.requestToken)throw Error(t('Security token unavailable','رمز الحماية غير متاح'));headers['X-CSRF-TOKEN']=token.requestToken;headers['Content-Type']='application/json';}
  const controller=new AbortController(),timer=setTimeout(()=>controller.abort(),base===cliqBase&&body!==undefined?105000:30000);try{const r=await fetch(base+path,{method:body===undefined?'GET':'POST',credentials:'same-origin',cache:'no-store',headers,signal:controller.signal,body:body===undefined?undefined:JSON.stringify(body)});const data=await r.json();if(!r.ok){
   const message=data.code==='CLIQ_REFERENCE_PENDING'
    ? t('This attempt has no confirmed JoPACC reference. Payment support must reconcile it before a new payment can be created.','هذه المحاولة ما إلها مرجع مؤكّد من JoPACC. لازم فريق الدفع يطابقها مع المزود قبل إنشاء دفعة جديدة.')
    : data.message||t('Payment unavailable. No success has been confirmed.','الدفع غير متاح. لم يتم تأكيد نجاح أي عملية.');
   throw Error(message);
  }return data;}finally{clearTimeout(timer);}}

 const tierOf=key=>TIERS.find(x=>x.key===key);
 const planFor=key=>info?.plans.find(p=>p.code===tierOf(key).code);
 const priceFor=(key,c)=>{const plan=planFor(key);return plan?info.prices.find(p=>p.planId===plan.id&&p.billingCycle===c):null;};
 const featuresFor=key=>{const plan=planFor(key);return plan?(info.features||[]).filter(f=>f.planId===plan.id&&f.enabled):[];};
 function featureLines(key){const out=[],have=new Set(featuresFor(key).map(f=>f.code));for(const code of Object.keys(FEATURES)){if(have.has(code))out.push(t(...FEATURES[code]));}const users=featuresFor(key).find(f=>f.code==='organizationUsers'),ai=featuresFor(key).find(f=>f.code==='aiAnalysesPerMonth');if(users?.limit)out.unshift(t(`Up to ${users.limit} team members`,`حتى ${users.limit} عضو فريق`));if(ai?.limit)out.push(t(`${ai.limit} AI accessibility analyses / month`,`${ai.limit} تحليل ذكي لإمكانية الوصول شهريًا`));return out;}
 function chooseTier(key){if(busy)return;const x=tierOf(key);tier=key;branchCount=Math.min(Math.max(branchCount,x.min),x.max);selectedPrice=null;render();}
 function setBranches(n){const x=tierOf(tier);if(!Number.isInteger(n))return;branchCount=Math.min(Math.max(n,x.min),x.max);selectedPrice=null;render();}

 function button(label,fn,cls='wp-btn'){const b=el('button',cls,label);b.type='button';b.disabled=busy;b.addEventListener('click',fn);return b;}

 function render(){
  region.replaceChildren();region.dir=ar()?'rtl':'ltr';region.setAttribute('aria-busy',String(loading||busy));
  // Header
  // Marked as the portal's primary heading so the site's heading unifier styles this block only.
  const head=el('div','wp-head wu-primary-heading plans-hero');
  const badge=el('span','wp-badge');badge.append(el('span','wp-dot'),document.createTextNode(t('Sandbox · test payments','تجريبي · مدفوعات اختبار')));
  const mine=manage||Boolean(info?.activeSubscription?.id);
  head.append(el('p','wp-eyebrow',t('Organization billing','اشتراكات المؤسسات')),el('h1','wp-title',mine?t('My subscription','اشتراكي'):t('Plans that grow with your branches','خطط تنمو مع فروعك')),el('p','wp-lead',mine?t('Your current plan, branch allowance and payments. Need more branches? Add them now — you pay only for the days left in this term.','خطتك الحالية وعدد الفروع والمدفوعات. بدك فروع زيادة؟ أضفها الآن وادفع فقط عن الأيام المتبقية من المدة.'):t('Simple per-branch pricing. Every plan includes the full Wusool toolkit — pick how many branches you serve and how you pay.','تسعير بسيط لكل فرع. كل الخطط تشمل أدوات وصول كاملة — اختر عدد فروعك وطريقة الدفع.')),badge);region.append(head);
  if(manage){
   head.classList.add('wp-subscription-hero');
   const copy=el('div','wp-subscription-copy');
   copy.append(...head.children);
   const art=el('img','wp-subscription-art');
   art.src='/org/images/subscription-illustration.png';
   art.alt='';
   head.append(copy,art);
   copy.querySelector('.wp-lead').textContent=t('View your current plan, branch allowance, and payments.','راجع خطتك الحالية وعدد الفروع المسموح بها والمدفوعات.');
  }

  // Feedback
  if(error||notice||loading||busy){const f=el('div','wp-alert'+(error?' wp-alert-error':notice?' wp-alert-ok':''));f.setAttribute('role',error?'alert':'status');f.setAttribute('aria-live','polite');f.textContent=error||notice||(busy?t('Processing your payment securely. Please keep this page open…','جارٍ معالجة الدفع بأمان. يرجى إبقاء الصفحة مفتوحة…'):t('Loading your plans…','جارٍ تحميل الخطط…'));region.append(f);}
  if(!info){if(!loading)region.append(button(t('Try again','إعادة المحاولة'),load,'wp-btn wp-btn-ghost wp-narrow'));return;}

  // Receipt after returning from card checkout
  if(result){const ok=result.state==='succeeded'&&result.subscriptionActive;const r=el('section','wp-receipt'+(ok?' wp-receipt-ok':''));r.append(el('span','wp-receipt-icon',ok?'✓':'!'),el('h2','',ok?t('Payment verified — you’re all set','تم التحقق من الدفع — كل شيء جاهز'):stateText(result.state)),el('p','',ok?t('Your card payment was confirmed and your subscription is now active.','تم تأكيد الدفع بالبطاقة وتفعيل اشتراكك.'):result.state==='succeeded'?t('Payment confirmed. Activation needs a quick review.','تم تأكيد الدفع. التفعيل يحتاج مراجعة سريعة.'):t('This payment is not confirmed. Returning from checkout alone does not prove payment.','لم يتم تأكيد هذه الدفعة. العودة من صفحة الدفع وحدها لا تثبت الدفع.')),el('strong','wp-receipt-amount',money(result.amount,result.currency)));region.append(r);}

  const pendingCard=info.payments.find(p=>p.state==='pending'&&p.provider!=='cliq');
  const active=info.activeSubscription,paid=result?.subscriptionActive===true||Boolean(active);
  if(active?.id){renderMine(active);renderHistory();return;}

  // Billing period
  const bar=el('div','wp-bar');const seg=el('div','wp-seg');seg.setAttribute('role','radiogroup');seg.setAttribute('aria-label',t('Billing period','مدة الفوترة'));
  for(const [key,label] of [['monthly',t('Monthly','شهري')],['annual',t('Yearly','سنوي')]]){const b=button(label,()=>{cycle=key;selectedPrice=null;render();},'wp-seg-btn'+(cycle===key?' is-on':''));b.setAttribute('role','radio');b.setAttribute('aria-checked',String(cycle===key));if(key==='annual')b.append(el('span','wp-save',t('Save 10%','وفّر 10%')));seg.append(b);}
  bar.append(seg,el('p','wp-bar-note',t('Prices per branch · No automatic renewal','الأسعار لكل فرع · بدون تجديد تلقائي')));region.append(bar);

  // Plan cards
  const grid=el('div','wp-plans');
  for(const x of TIERS){const price=priceFor(x.key,cycle);const card=el('article','wp-plan'+(tier===x.key?' is-selected':'')+(x.popular?' is-popular':''));
   if(x.popular)card.append(el('span','wp-ribbon',t('Most popular','الأكثر طلبًا')));
   card.append(el('h3','wp-plan-name',t(...x.name)),el('p','wp-plan-tag',t(...x.tag)));
   const pr=el('div','wp-plan-price');if(price){pr.append(el('span','wp-amount',money(price.amount,price.currency)),el('span','wp-per',cycle==='annual'?t('/ branch / year','/ فرع / سنة'):t('/ branch / month','/ فرع / شهر')));}else pr.append(el('span','wp-per',t('Not available','غير متاحة')));card.append(pr);
   card.append(el('p','wp-range',x.min===x.max?t('1 branch','فرع واحد'):t(`${x.min}–${x.max} branches`,`${x.min}–${x.max} فروع`)));
   const sel=button(tier===x.key?t('Selected','مختارة'):t('Choose plan','اختر الخطة'),()=>chooseTier(x.key),'wp-btn '+(tier===x.key?'':'wp-btn-ghost'));sel.disabled=busy||!price;sel.setAttribute('aria-pressed',String(tier===x.key));card.append(sel);
   const ul=el('ul','wp-features');for(const line of featureLines(x.key))ul.append(el('li','',line));card.append(ul);
   card.addEventListener('click',e=>{if(e.target.closest('button'))return;if(price)chooseTier(x.key);});grid.append(card);}
  region.append(grid);

  // Checkout: details + summary
  const x=tierOf(tier),price=priceFor(tier,cycle),checkout=el('div','wp-checkout');
  const details=el('section','wp-panel');details.append(el('h2','wp-panel-title',t('Complete your order','أكمل طلبك')));
  // Branches
  const bwrap=el('div','wp-field');const blabel=el('label','wp-label',t('Number of branches','عدد الفروع'));blabel.htmlFor='wpBranches';
  const stepper=el('div','wp-stepper');const minus=button('−',()=>setBranches(branchCount-1),'wp-step');minus.setAttribute('aria-label',t('Fewer branches','فروع أقل'));minus.disabled=busy||branchCount<=x.min;
  const input=el('input','wp-step-input');input.id='wpBranches';input.type='number';input.inputMode='numeric';input.min=String(x.min);input.max=String(x.max);input.value=String(branchCount);input.disabled=busy||x.min===x.max;input.addEventListener('change',()=>setBranches(Number(input.value)));
  const plus=button('+',()=>setBranches(branchCount+1),'wp-step');plus.setAttribute('aria-label',t('More branches','فروع أكثر'));plus.disabled=busy||branchCount>=x.max;
  stepper.append(minus,input,plus);bwrap.append(blabel,stepper,el('p','wp-hint',x.min===x.max?t('Starter covers exactly one branch. Need more? Choose Business.','الخطة الأساسية لفرع واحد. تحتاج أكثر؟ اختر خطة الأعمال.'):t(`${t(...x.name)} covers ${x.min}–${x.max} branches.`,`خطة ${t(...x.name)} تغطي ${x.min}–${x.max} فروع.`)));details.append(bwrap);
  // Payment method
  const mwrap=el('fieldset','wp-field wp-methods');mwrap.append(el('legend','wp-label',t('Payment method','طريقة الدفع')));
  const rate=info.cardCharge&&info.cardCharge.currency!=='JOD'?info.cardCharge:null;
  for(const m of [{key:'card',title:t('Credit or debit card','بطاقة ائتمان أو خصم'),desc:rate?t(`Visa · Mastercard — charged in ${rate.currency}`,`فيزا · ماستركارد — يُخصم بـ ${rate.currency}`):t('Visa · Mastercard','فيزا · ماستركارد'),brand:'VISA  ·  MC',ok:info.enabled},{key:'cliq',title:t('CliQ instant transfer','تحويل فوري عبر كليك'),desc:t('Pay from your Jordanian bank account in JOD','ادفع من حسابك البنكي الأردني بالدينار'),brand:'CliQ',ok:cliqEnabled}]){
   const lab=el('label','wp-method'+(method===m.key?' is-on':'')+(m.ok?'':' is-off'));const r=el('input');r.type='radio';r.name='wpMethod';r.value=m.key;r.checked=method===m.key;r.disabled=busy||!m.ok;r.addEventListener('change',()=>{method=m.key;render();});
   const body=el('span','wp-method-body');body.append(el('strong','',m.title),el('span','',m.ok?m.desc:t('Currently unavailable','غير متاح حاليًا')));const ico=el('i','bi '+(m.key==='card'?'bi-credit-card':'bi-bank'));ico.setAttribute('aria-hidden','true');lab.append(r,ico,body,el('span','wp-method-brand',m.brand));mwrap.append(lab);}
  details.append(mwrap);
  const trust=el('ul','wp-trust');for(const line of [t('Card details are entered only on Stripe’s secure page — never on Wusool.','تُدخل بيانات البطاقة على صفحة Stripe الآمنة فقط — وليس على وصول.'),t('Your plan activates only after the payment is verified.','يتفعّل اشتراكك فقط بعد التحقق من الدفع.'),t('Fixed term with no automatic renewal or hidden fees.','مدة محددة دون تجديد تلقائي أو رسوم مخفية.')])trust.append(el('li','',line));details.append(trust);

  // Summary
  const sum=el('aside','wp-summary');sum.append(el('h2','wp-panel-title',t('Order summary','ملخص الطلب')));
  if(price){const unit=Number(price.amount),total=unit*branchCount,monthly=priceFor(tier,'monthly'),save=cycle==='annual'&&monthly?Number(monthly.amount)*12*branchCount-total:0;
   const rows=el('dl','wp-lines');const line=(k,v,cls)=>{const d=el('div','wp-line'+(cls?' '+cls:''));d.append(el('dt','',k),el('dd','',v));rows.append(d);};
   line(t('Plan','الخطة'),t(...x.name));line(t('Billing','الفوترة'),cycle==='annual'?t('Yearly','سنوي'):t('Monthly','شهري'));line(t('Branches','الفروع'),`${branchCount} × ${money(unit,price.currency)}`);if(save>0)line(t('Yearly savings','توفير سنوي'),'− '+money(save,price.currency),'wp-line-save');sum.append(rows);
   const tot=el('div','wp-total');tot.append(el('span','',t('Total due today','المستحق اليوم')),el('strong','',money(total,price.currency)));sum.append(tot);
   if(method==='card'&&rate)sum.append(el('p','wp-fx',t(`Charged by card as ${money(Math.round(total*rate.rate*100)/100,rate.currency)} (1 JOD = ${rate.rate} ${rate.currency})`,`يُخصم بالبطاقة ${money(Math.round(total*rate.rate*100)/100,rate.currency)} (1 دينار = ${rate.rate} ${rate.currency})`)));
   const canPay=method==='card'?info.enabled:cliqEnabled;
   const pay=button(busy?t('Processing…','جارٍ المعالجة…'):paid?t('Subscription active','الاشتراك فعّال'):method==='card'?t(`Pay ${money(total,price.currency)} by card`,`ادفع ${money(total,price.currency)} بالبطاقة`):t(`Pay ${money(total,price.currency)} with CliQ`,`ادفع ${money(total,price.currency)} عبر كليك`),()=>method==='card'?payNow(price.id):payCliq(price.id,total,price.currency),'wp-btn wp-pay');
   pay.disabled=busy||paid||!canPay||(method==='card'&&Boolean(pendingCard));sum.append(pay);
   if(pendingCard&&!paid)sum.append(el('p','wp-hint',t('You have an unfinished card checkout. Resume it from your payment history below.','لديك عملية دفع بالبطاقة غير مكتملة. أكملها من سجل المدفوعات أدناه.')));
   else if(paid)sum.append(el('p','wp-hint',t('You can purchase a new term after the current one ends.','يمكنك شراء مدة جديدة بعد انتهاء المدة الحالية.')));
  }else sum.append(el('p','wp-hint',t('No price is configured for this selection. Contact your Wusool administrator.','لا يوجد سعر لهذا الاختيار. تواصل مع مسؤول وصول.')));
  checkout.append(details,sum);region.append(checkout);

  renderHistory();
 }

 function pendingPaymentActions(payment){
  const actions=el('div','wp-pending-actions');
  const cancel=button(t('Cancel Payment','إلغاء الدفعة'),()=>cancelPendingPayment(payment,false),'wp-btn wp-cancel-payment');
  const add=button(t('Add New Payment','إضافة دفعة جديدة'),()=>cancelPendingPayment(payment,true),'wp-btn wp-btn-ghost wp-new-payment');
  const canCancel=payment.canCancel===true;
  cancel.disabled=add.disabled=busy||!canCancel;
  for(const [control,icon] of [[cancel,'bi-x-circle'],[add,'bi-plus-lg']]){
   const symbol=el('i','bi '+icon);
   symbol.setAttribute('aria-hidden','true');
   control.prepend(symbol);
  }
  actions.append(cancel,add);
  return actions;
 }


 // Interactive CliQ payment sheet: live request progress, then the server-confirmed outcome with a receipt.
 const calm=()=>window.matchMedia&&matchMedia('(prefers-reduced-motion: reduce)').matches;
 const pause=ms=>calm()?Promise.resolve():new Promise(r=>setTimeout(r,ms));
 function paySheet(amount,currency,title){
  const prev=document.activeElement,back=el('div','wp-ps-back'),box=el('div','wp-ps');
  box.setAttribute('role','dialog');box.setAttribute('aria-modal','true');box.setAttribute('aria-label',t('CliQ payment','الدفع عبر كليك'));box.tabIndex=-1;
  const live=el('div','wp-ps-live');live.setAttribute('aria-live','polite');
  const bankIcon=el('div','wp-ps-bank');bankIcon.innerHTML='<svg viewBox="0 0 24 24" aria-hidden="true"><path d="M3 9.5 12 4l9 5.5M5 10.5v7m4.7-7v7m4.6-7v7M19 10.5v7M3.5 20h17"/></svg>';
  const head=el('div','wp-ps-head');head.append(bankIcon);
  if(Number.isFinite(Number(amount))&&amount!==null)head.append(el('div','wp-ps-amt',money(amount,currency)));
  head.append(el('div','wp-ps-sub',title));
  const list=el('ol','wp-ps-steps');
  const items=[t('Invoice created','تم إنشاء الفاتورة'),t('Sending via CliQ','الإرسال عبر كليك'),t('Bank confirmation','تأكيد البنك')].map(x=>{const li=el('li');li.append(el('i'),el('span','',x));list.append(li);return li;});
  const step=i=>{items.forEach((li,k)=>li.className=k<i?'done':k===i?'active':'');live.textContent=items[Math.min(i,2)].textContent;};
  box.append(head,list,live);back.append(box);region.append(back);
  requestAnimationFrame(()=>{back.classList.add('on');box.focus();});
  step(0);setTimeout(()=>{if(!back.dataset.final)step(1);},calm()?0:500);
  const key=e=>{if(e.key==='Escape'&&back.dataset.final)close();else if(e.key==='Tab'&&back.dataset.final){e.preventDefault();box.querySelector('button')?.focus();}};
  document.addEventListener('keydown',key);
  function close(){back.classList.remove('on');document.removeEventListener('keydown',key);setTimeout(()=>back.remove(),calm()?0:320);prev?.focus?.();}
  return {async done(kind,o={}){
   back.dataset.final='1';
   if(kind==='ok'){step(2);await pause(450);step(3);await pause(400);}else if(kind==='wait'){step(2);await pause(450);}
   const color=kind==='ok'?'ok':kind==='wait'?'warn':'err';
   const mark=kind==='ok'?'M30,50 L43,62 L67,36':kind==='wait'?'M48,28 L48,50 L62,58':'M35,35 L61,61 M61,35 L35,61';
   const res=el('div','wp-ps-result wp-ps-'+color);
   const ic=el('div','wp-ps-ic');ic.innerHTML='<svg viewBox="0 0 96 96" aria-hidden="true"><circle class="ring" cx="48" cy="48" r="40"/><path class="mark" d="'+mark+'"/></svg>';
   if(kind==='ok')ic.append(el('span','wp-ps-burst'));
   res.append(ic,el('h3','',o.heading||''));
   if(o.amount!=null)res.append(el('div','wp-ps-big',money(o.amount,o.currency||currency)));
   if(o.message)res.append(el('p','wp-ps-msg',o.message));
   if(o.badge)res.append(el('div','wp-ps-badge',o.badge));
   if(o.rows?.length){const rc=el('dl','wp-ps-rc');for(const [k,v,cls] of o.rows){const d=el('div');d.append(el('dt','',k),el('dd',cls||'',v));rc.append(d);}res.append(rc);}
   const ok=button(t('Done','تم'),close,'wp-btn wp-ps-done');ok.disabled=false;res.append(ok);
   box.replaceChildren(res,live);live.textContent=o.heading||'';
   requestAnimationFrame(()=>ok.focus());
  }};
 }
 function cliqReceipt(r,extra){
  const rows=[[t('Paid to','المستفيد'),t('Wusool','وصول')],[t('Method','الطريقة'),'CliQ']];
  if(extra)rows.push(extra);
  if(r.messageId)rows.push([t('Reference','المرجع'),r.messageId,'ref']);
  rows.push([t('Date','التاريخ'),new Date().toLocaleString(ar()?'ar-JO':'en-GB',{dateStyle:'medium',timeStyle:'short'})]);
  return rows;
 }
 const simulated=r=>r.providerResult==='LocalSandboxSimulated'?t('Simulated locally — the JoPACC sandbox is not responding','محاكاة محلية — بيئة JoPACC التجريبية لا تستجيب'):'';

 async function refreshCliqPayment(payment){
  if(busy)return;
  busy=true;error='';notice='';render();
  try{
   const outcome=await call('payments/'+encodeURIComponent(payment.id)+'/verify',{},'/org/actions/billing/cliq/');
   if(!Object.hasOwn(states,outcome.state))throw Error(t('The payment status could not be verified.','تعذّر التحقّق من حالة الدفعة.'));
   notice=t('Payment status: ','حالة الدفعة: ')+stateText(outcome.state);
  }catch(e){error=e.message;}
  busy=false;
  await load(true);
 }

 async function reviewAddOn(amount, pending){
  if(busy||reviewOpen||!amount)return;
  const count=addCount, selectedMethod=method;
  const total=pending?.amount??amount.total, currency=pending?.currency??amount.currency;
  const formatted=money(total,currency);
  const methodName=selectedMethod==='card'?t('Card','بطاقة'):'CliQ';
  const cardRate=info.cardCharge;
  const charged=selectedMethod==='card'&&cardRate&&cardRate.currency!==currency
   ? money(Math.round(total*cardRate.rate*100)/100,cardRate.currency) : formatted;
  const message=pending
   ? t(`${count} additional branches · ${formatted} · ${methodName}. Stripe will show the original charge before you pay.`,`${count} فروع إضافية · ${formatted} · ${methodName}. Stripe بعرض مبلغ الدفعة الأصلي قبل الدفع.`)
   : t(`${count} additional branches · ${formatted} · ${methodName}. Amount charged: ${charged}.`,`${count} فروع إضافية · ${formatted} · ${methodName}. المبلغ المخصوم: ${charged}.`);
  const heading=t('Review branch payment','راجع دفعة إضافة الفروع');
  reviewOpen=true;
  try{
   const confirmed=window.WusoolDialog
    ? await WusoolDialog.confirm(message,{title:heading,okText:t(selectedMethod==='card'?'Continue to Stripe':'Send via CliQ',selectedMethod==='card'?'المتابعة إلى Stripe':'إرسال عبر كليك')})
    : window.confirm(heading+'\n'+message);
   if(!confirmed||busy||count!==addCount||selectedMethod!==method||amount!==quote)return;
   if(selectedMethod==='card')await payAddOnCard(count,pending?.id);
   else await payAddOnCliq(count);
  }finally{reviewOpen=false;}
 }

 async function cancelPendingPayment(payment,replace){
  if(busy||payment.canCancel!==true)return;
  const cliq=payment.provider==='cliq';
  const message=cliq
   ? t('Close this unconfirmed sandbox attempt in Wusool?', 'إغلاق محاولة الدفع التجريبية غير المؤكدة في وصول؟')
   : t('Cancel this pending card checkout?', 'إلغاء عملية الدفع المعلّقة بالبطاقة؟');
  const prompt=replace?message+' '+t('You can then prepare a new payment.','بعدها بتقدر تجهّز دفعة جديدة.'):message;
  const confirmed=window.WusoolDialog?.confirm
   ? await WusoolDialog.confirm(prompt,{variant:'warning',okText:t(replace?'Prepare new payment':'Cancel payment',replace?'تجهيز دفعة جديدة':'إلغاء الدفعة')})
   : window.confirm(prompt);
  if(!confirmed||busy)return;
  busy=true;error='';notice='';render();
  let cancelled=false;
  try{
   const response=await call('payments/'+encodeURIComponent(payment.id)+'/cancel-addon',{},cliq?'/org/actions/billing/cliq/':undefined);
   if(response.state!==(cliq?'cancelled':'expired'))throw Error(t('Cancellation was not confirmed.','لم يتم تأكيد الإلغاء.'));
   cancelled=true;
   notice=replace?t('Choose a payment method and review the amount before paying.','اختر طريقة الدفع وراجع المبلغ قبل الدفع.')
    :t('Pending payment cancelled.','تم إلغاء الدفعة المعلّقة.');
   command=crypto.randomUUID();
  }catch(e){error=e.message;}
  busy=false;
  await load(true);
  if(cancelled&&replace)document.getElementById('wpAddBranches')?.focus();
 }

 function recordedPaymentDetails(payment){
  const details=el('details','wp-recorded-payment');
  details.append(el('summary','wp-link',t('Details','التفاصيل')));
  const data=el('dl','wp-lines');
  for(const [label,value] of [
   [t('Invoice','الفاتورة'),payment.number],
   [t('Date','التاريخ'),date(payment.createdAt)],
   [t('Amount','المبلغ'),money(payment.amount,payment.currency)],
   [t('Status','الحالة'),stateText(payment.state)]
  ]){
   const line=el('div','wp-line');
   line.append(el('dt','',label),el('dd','',value));
   data.append(line);
  }
  details.append(data);
  return details;
 }

 function renderHistory(){
  const hist=el('section','wp-history');if(manage)hist.id='wpPaymentHistory';hist.append(titleWithIcon('h2','wp-panel-title','bi-clock-history',t('Payment history','سجل المدفوعات')));
  if(!info.payments.length)hist.append(el('p','wp-empty',t('No payments yet. Your invoices will appear here.','لا توجد مدفوعات بعد. ستظهر فواتيرك هنا.')));
  else{const table=el('table','wp-table'),thead=el('thead'),hr=el('tr');for(const h of [t('Date','التاريخ'),t('Invoice','الفاتورة'),t('Method','الطريقة'),t('Amount','المبلغ'),t('Status','الحالة'),t('Actions','الإجراءات')])hr.append(el('th','',h));thead.append(hr);table.append(thead);const tb=el('tbody');
   for(const p of info.payments){const tr=el('tr',p.state==='pending'?'wp-payment-pending':'');const cells=[[t('Date','التاريخ'),date(p.createdAt)],[t('Invoice','الفاتورة'),p.addOn?t(`Add ${p.branches} branches`,`إضافة ${p.branches} فروع`):p.number],[t('Method','الطريقة'),p.provider==='cliq'?'CliQ':t('Card','بطاقة')],[t('Amount','المبلغ'),money(p.amount,p.currency)]];for(const [k,v] of cells){const td=el('td','',v);td.dataset.label=k;tr.append(td);}
    const st=el('td');st.dataset.label=t('Status','الحالة');st.append(titleWithIcon('span','wp-status wp-status-'+p.state,p.state==='pending'?'bi-hourglass-split':p.state==='succeeded'?'bi-check-circle-fill':'bi-info-circle',stateText(p.state)));tr.append(st);
    const act=el('td','wp-act');if(manage&&p.state==='pending'&&p.addOn){act.append(pendingPaymentActions(p));if(p.provider==='cliq')act.append(recordedPaymentDetails(p));}else if(p.provider!=='cliq'&&p.state==='pending'&&p.addOn&&Number.isInteger(p.branches)){act.append(button(t('Resume payment','إكمال الدفع'),()=>payAddOnCard(p.branches,p.id),'wp-btn wp-btn-ghost wp-btn-sm'));}else if(p.provider!=='cliq'&&p.state==='pending'&&p.priceId){act.append(button(t('Resume payment','إكمال الدفع'),()=>{if(Number.isInteger(p.branches)&&p.branches>=1&&p.branches<=100)branchCount=p.branches;payNow(p.priceId,p.id);},'wp-btn wp-btn-ghost wp-btn-sm'));}else if(p.provider!=='cliq'){const a=el('a','wp-link',t('Details','التفاصيل'));a.href='/org/html/payment-success.html?payment='+encodeURIComponent(p.id);act.append(a);}else if(manage){act.append(recordedPaymentDetails(p));}tr.append(act);tb.append(tr);}
   table.append(tb);hist.append(table);}
  region.append(hist);

  const foot=el('div','wp-foot');const back=el('a','wp-link',t('← Back to dashboard','العودة للوحة التحكم →'));back.href='/org/html/organization-dashboard.html';const help=el('a','wp-link',t('Questions about billing?','أسئلة عن الفوترة؟'));help.href='/org/html/help-support.html';foot.append(back,help);region.append(foot);
 }

 // Active paid subscription: show only "my subscription" + add branches for the rest of the term.
 function titleWithIcon(tag,cls,icon,label){
  const heading=el(tag,cls);
  const symbol=el('i','bi '+icon);
  symbol.setAttribute('aria-hidden','true');
  heading.append(symbol,document.createTextNode(label));
  return heading;
 }
 function renderMine(a){
  const end=new Date(a.endDate),left=Math.max(0,Math.ceil((end-Date.now())/864e5)),start=new Date(a.startDate),term=Math.max(1,Math.round((end-start)/864e5));
  const card=el('section','wp-mine');
  const top=el('div','wp-mine-top');const name=el('div');name.append(titleWithIcon('span','wp-mine-label','bi-layers',t('Current plan','الخطة الحالية')),el('h2','wp-mine-plan',a.planName||t('Wusool branches','فروع وصول')));
  top.append(name,el('span','wp-status wp-status-succeeded',t('Active','فعّال')));card.append(top);
  const stats=el('div','wp-mine-stats');const stat=(icon,k,v,sub)=>{const d=el('div','wp-stat');d.append(titleWithIcon('span','wp-stat-k',icon,k),el('strong','wp-stat-v',v));if(sub)d.append(el('span','wp-stat-sub',sub));stats.append(d);};
  stat('bi-diagram-3',t('Branches','الفروع'),`${a.usedBranches} / ${a.branches}`,t('active / allowed','فعّالة / مسموحة'));
  stat('bi-calendar3',t('Ends on','ينتهي في'),date(a.endDate),t(`${left} days left`,`باقي ${left} يوم`));
  stat('bi-credit-card',t('Paid with','طريقة الدفع'),a.origin==='cliq-sandbox'?'CliQ':t('Card','بطاقة'),t('No automatic renewal','بدون تجديد تلقائي'));
  card.append(stats);
  const meter=(label,now,max)=>{const w=el('div','wp-meter-wrap');const caption=el('div','wp-meter-caption');caption.append(el('span','wp-stat-sub',label),el('strong','',now+' / '+max));w.append(caption);const bar=el('div','wp-meter');bar.setAttribute('role','progressbar');bar.setAttribute('aria-label',label);bar.setAttribute('aria-valuemin','0');bar.setAttribute('aria-valuemax',String(max));bar.setAttribute('aria-valuenow',String(now));const fill=el('span');fill.style.width=Math.min(100,Math.round(now/Math.max(1,max)*100))+'%';bar.append(fill);w.append(bar);return w;};
  const meters=el('div','wp-meters');meters.append(meter(t('Branches used','الفروع المستخدمة'),a.usedBranches,a.branches),meter(t('Term elapsed','المدة المنقضية'),term-left,term));card.append(meters);
  region.append(card);

  // Add branches
  const max=100-a.branches,pendingAddOn=info.payments.find(p=>p.addOn&&p.state==='pending');
  const panel=el('section','wp-panel wp-addon');const addonHeading=el('div','wp-addon-heading');addonHeading.append(titleWithIcon('h2','wp-panel-title','bi-diagram-3',t('Add branches','إضافة فروع')),el('p','wp-hint',t(`New branches run until ${date(a.endDate)}, the same end date as your subscription. You pay only for the remaining days.`,`الفروع الجديدة بتنتهي بنفس تاريخ انتهاء اشتراكك (${date(a.endDate)}). بتدفع بس عن الأيام المتبقية.`)));
  if(max<1){panel.append(addonHeading,el('p','wp-hint',t('Your subscription already includes the maximum of 100 branches.','اشتراكك يشمل الحد الأقصى 100 فرع.')));region.append(panel);return;}
  const grid=el('div','wp-checkout');const details=el('div','wp-addon-details');details.append(addonHeading);
  const bwrap=el('div','wp-field');const blabel=el('label','wp-label',t('Branches to add','عدد الفروع المضافة'));blabel.htmlFor='wpAddBranches';
  const stepper=el('div','wp-stepper');const minus=button('−',()=>setAdd(addCount-1),'wp-step');minus.setAttribute('aria-label',t('Fewer branches','فروع أقل'));minus.disabled=busy||addCount<=1;
  const input=el('input','wp-step-input');input.id='wpAddBranches';input.type='number';input.inputMode='numeric';input.min='1';input.max=String(max);input.value=String(addCount);input.disabled=busy;input.addEventListener('change',()=>setAdd(Number(input.value)));
  const plus=button('+',()=>setAdd(addCount+1),'wp-step');plus.setAttribute('aria-label',t('More branches','فروع أكثر'));plus.disabled=busy||addCount>=max;
  stepper.append(minus,input,plus);bwrap.append(blabel,stepper,el('p','wp-hint',t(`After payment: ${a.branches+addCount} branches allowed.`,`بعد الدفع: ${a.branches+addCount} فروع مسموحة.`)));details.append(bwrap);
  const mwrap=el('fieldset','wp-field wp-methods');mwrap.append(el('legend','wp-label',t('Payment method','طريقة الدفع')));
  for(const m of [{key:'card',title:t('Credit or debit card','بطاقة ائتمان أو خصم'),desc:t('Visa · Mastercard','فيزا · ماستركارد'),brand:'VISA  ·  MC',ok:info.enabled},{key:'cliq',title:t('CliQ instant transfer','تحويل فوري عبر كليك'),desc:t('Pay from your Jordanian bank account in JOD','ادفع من حسابك البنكي الأردني بالدينار'),brand:'CliQ',ok:cliqEnabled}]){
   const lab=el('label','wp-method'+(method===m.key?' is-on':'')+(m.ok?'':' is-off'));const r=el('input');r.type='radio';r.name='wpAddMethod';r.value=m.key;r.checked=method===m.key;r.disabled=busy||!m.ok;r.addEventListener('change',()=>{method=m.key;render();});
   const body=el('span','wp-method-body');body.append(el('strong','',m.title),el('span','',m.ok?m.desc:t('Currently unavailable','غير متاح حاليًا')));const ico=el('i','bi '+(m.key==='card'?'bi-credit-card':'bi-bank'));ico.setAttribute('aria-hidden','true');lab.append(r,ico,body,el('span','wp-method-brand',m.brand));mwrap.append(lab);}
  details.append(mwrap);
  const sum=el('aside','wp-summary');sum.append(titleWithIcon('h2','wp-panel-title','bi-receipt',t('Amount due','المبلغ المستحق')));
  const q=quote&&quote.addBranches===addCount?quote:null;
  if(quoteError)sum.append(el('p','wp-alert wp-alert-error',quoteError));
  else if(!q)sum.append(el('p','wp-hint',t('Calculating…','جارٍ الحساب…')));
  else{const rows=el('dl','wp-lines');const line=(k,v)=>{const d=el('div','wp-line');d.append(el('dt','',k),el('dd','',v));rows.append(d);};
   line(t('Branch price for the full term','سعر الفرع للمدة كاملة'),money(q.termUnitAmount,q.currency));line(t('Days remaining','الأيام المتبقية'),`${q.remainingDays} / ${q.termDays}`);line(t('Branches','الفروع'),`${q.addBranches} × ${money(q.unitAmount,q.currency)}`);sum.append(rows);
   const tot=el('div','wp-total');tot.append(el('span','',t('Total due today','المستحق اليوم')),el('strong','',money(q.total,q.currency)));sum.append(tot);
   const rate=info.cardCharge&&info.cardCharge.currency!=='JOD'?info.cardCharge:null;if(method==='card'&&rate)sum.append(el('p','wp-fx',t(`Charged by card as ${money(Math.round(q.total*rate.rate*100)/100,rate.currency)}`,`يُخصم بالبطاقة ${money(Math.round(q.total*rate.rate*100)/100,rate.currency)}`)));}
  const resumeCard=manage&&method==='card'&&pendingAddOn?.provider==='stripe'&&pendingAddOn.branches===addCount;
  const canPay=(method==='card'?info.enabled:cliqEnabled)&&Boolean(q)&&(!pendingAddOn||resumeCard);
  const payLabel=resumeCard?t(`Resume ${money(pendingAddOn.amount,pendingAddOn.currency)} card payment`,`أكمل دفعة البطاقة بقيمة ${money(pendingAddOn.amount,pendingAddOn.currency)}`)
   :q?(method==='card'?t(`Pay ${money(q.total,q.currency)} by card`,`ادفع ${money(q.total,q.currency)} بالبطاقة`):t(`Pay ${money(q.total,q.currency)} with CliQ`,`ادفع ${money(q.total,q.currency)} عبر كليك`)):t('Pay','ادفع');
  const pay=button(busy?t('Processing…','جارٍ المعالجة…'):payLabel,
   ()=>reviewAddOn(q,resumeCard?pendingAddOn:undefined),'wp-btn wp-pay');
  const symbol=el('i','bi '+(method==='card'?'bi-credit-card':'bi-bank'));
  symbol.setAttribute('aria-hidden','true');
  pay.prepend(symbol);
  pay.disabled=busy||!canPay;sum.append(pay);
  if(manage&&pendingAddOn?.provider==='stripe'){
   sum.append(pendingPaymentActions(pendingAddOn),el('p','wp-hint',t('An add-branches payment is still pending. You can cancel it or prepare a new payment.','في دفعة إضافة فروع معلّقة. بتقدر تلغيها أو تجهّز دفعة جديدة.')));
  }else if(manage&&pendingAddOn?.provider==='cliq'){
   const verify=button(t('Check CliQ payment status','تحقّق من حالة دفعة كليك'),()=>refreshCliqPayment(pendingAddOn),'wp-btn wp-btn-ghost wp-btn-sm');
   verify.disabled=busy;
   const hint=pendingAddOn.canCancel
    ? t('This sandbox attempt has no JoPACC reference. You can close it locally and start again.','محاولة الساندبوكس ما إلها مرجع JoPACC. بتقدر تسكّرها محليًا وتبدأ من جديد.')
    : pendingAddOn.cancelEligibleAt
     ? t('The cancellation controls will update automatically when the sandbox attempt can be closed.','أزرار الإلغاء رح تتحدّث تلقائيًا لما تصير محاولة الساندبوكس قابلة للإغلاق.')
     : t('Check the pending CliQ status before starting a new payment.','تحقّق من حالة دفعة كليك المعلّقة قبل بدء دفعة جديدة.');
   sum.append(pendingPaymentActions(pendingAddOn),el('p','wp-hint',hint),verify);
  }
  grid.append(details,sum);panel.append(grid);region.append(panel);
  if(!q&&!quoteError)fetchQuote();
 }
 function setAdd(n){const max=100-(info?.activeSubscription?.branches||0);if(!Number.isInteger(n))return;addCount=Math.min(Math.max(n,1),Math.max(1,max));quote=null;quoteError='';command=crypto.randomUUID();render();}
 function fetchQuote(){clearTimeout(quoteTimer);const n=addCount,seq=++quoteSeq;quoteTimer=setTimeout(async()=>{try{const q=await call('quote?branches='+n,undefined,'/org/actions/billing/addon/');if(seq!==quoteSeq)return;if(!Number.isFinite(q.total)||q.addBranches!==n)throw Error(t('Quote could not be verified.','تعذر التحقق من السعر.'));quote=q;quoteError='';}catch(e){if(seq!==quoteSeq)return;quoteError=e.message;}render();},250);}
 async function payAddOnCard(n,existing){if(busy)return;if(existing)command=existing;busy=true;error='';notice='';render();try{const response=await call('addon',{commandId:command,addBranches:n});const url=new URL(response.url);if(url.protocol!=='https:'||url.hostname!=='checkout.stripe.com'||url.username||url.password||url.port)throw Error(t('Invalid checkout destination','وجهة دفع غير صالحة'));location.assign(url.href);}catch(e){error=e.name==='AbortError'?t('Checkout timed out. Retry the same attempt; no payment success is confirmed.','انتهت مهلة الدفع. أعد المحاولة نفسها؛ لم يتم تأكيد نجاح الدفع.'):e.message;busy=false;render();region.scrollIntoView({behavior:'smooth',block:'start'});}}
 async function payAddOnCliq(n){if(busy)return;busy=true;error='';notice='';render();const q0=quote&&quote.addBranches===n?quote:null;const ps=paySheet(q0?q0.total:null,q0?q0.currency:'JOD',t(`Add ${n} branches`,`إضافة ${n} فروع`));const branchRow=[t('Branches added','الفروع المضافة'),String(n)];try{const r=await call('addon',{commandId:crypto.randomUUID(),addBranches:n},'/org/actions/billing/cliq/');if(typeof r.state!=='string'||!Number.isFinite(r.amount))throw Error(t('Invalid CliQ response','استجابة كليك غير صالحة'));if(r.state==='succeeded'){notice=t(`CliQ payment of ${money(r.amount,r.currency)} confirmed — ${n} branches added.`,`تم تأكيد الدفع عبر كليك بمبلغ ${money(r.amount,r.currency)} — تمت إضافة ${n} فروع.`)+(simulated(r)?' ('+simulated(r)+')':'');addCount=1;await ps.done('ok',{heading:t('Payment completed','تم الدفع بنجاح'),amount:r.amount,currency:r.currency,message:t(`${n} branches were added to your subscription.`,`تمت إضافة ${n} فروع إلى اشتراكك.`),badge:simulated(r),rows:cliqReceipt(r,branchRow)});}else if(r.state==='failed'){error=t('Your bank rejected the CliQ payment. Your subscription is unchanged.','البنك رفض الدفع عبر كليك. اشتراكك ما تغيّر.');await ps.done('err',{heading:t('Payment declined','تم رفض الدفع'),message:error});}else{notice=t('Your CliQ payment is awaiting bank confirmation.','الدفع عبر كليك بانتظار تأكيد البنك.');await ps.done('wait',{heading:t('Awaiting bank confirmation','بانتظار تأكيد البنك'),amount:r.amount,currency:r.currency,message:t('We will update your payment history once the bank confirms. Nothing more is needed now.','رح نحدّث سجل الدفعات أول ما البنك يأكّد. ما في شي مطلوب منك هلأ.'),rows:cliqReceipt(r,branchRow)});}}catch(e){error=e.name==='AbortError'?t('CliQ request timed out. No success is confirmed.','انتهت مهلة طلب كليك. لم يتم تأكيد النجاح.'):e.message;await ps.done('err',{heading:t('Payment not completed','لم تكتمل عملية الدفع'),message:error});}busy=false;quote=null;command=crypto.randomUUID();await load(true);}

 async function payNow(price,existing){if(busy)return;if(!existing&&selectedPrice&&selectedPrice!==price)command=crypto.randomUUID();if(existing)command=existing;selectedPrice=price;busy=true;error='';notice='';render();try{const response=await call('checkout',{priceId:price,commandId:command,branchCount});const url=new URL(response.url);if(url.protocol!=='https:'||url.hostname!=='checkout.stripe.com'||url.username||url.password||url.port)throw Error(t('Invalid checkout destination','وجهة دفع غير صالحة'));location.assign(url.href);}catch(e){error=e.name==='AbortError'?t('Checkout timed out. Retry the same attempt; no payment success is confirmed.','انتهت مهلة الدفع. أعد المحاولة نفسها؛ لم يتم تأكيد نجاح الدفع.'):e.message;busy=false;render();region.scrollIntoView({behavior:'smooth',block:'start'});}}
 async function payCliq(price,amount,currency){if(busy)return;busy=true;error='';notice='';render();const ps=paySheet(amount??null,currency||'JOD',t(`Wusool subscription · ${branchCount} branches`,`اشتراك وصول · ${branchCount} فروع`));const branchRow=[t('Branches','الفروع'),String(branchCount)];try{const r=await call('checkout',{priceId:price,commandId:crypto.randomUUID(),branchCount},'/org/actions/billing/cliq/');if(typeof r.state!=='string'||!Number.isFinite(r.amount))throw Error(t('Invalid CliQ response','استجابة كليك غير صالحة'));notice=r.state==='succeeded'?t(`CliQ payment of ${money(r.amount,r.currency)} confirmed`,`تم تأكيد الدفع عبر كليك بمبلغ ${money(r.amount,r.currency)}`)+(r.subscriptionActive?t(' — your subscription is active.',' — اشتراكك فعّال الآن.'):'.')+(r.messageId?t(' Reference: ',' المرجع: ')+r.messageId:'')+(simulated(r)?' ('+simulated(r)+')':''):r.state==='failed'?'':t('Your CliQ payment is awaiting bank confirmation.','الدفع عبر كليك بانتظار تأكيد البنك.');if(r.state==='failed')error=t('Your bank rejected the CliQ payment. No subscription was activated.','رفض البنك الدفع عبر كليك. لم يتم تفعيل أي اشتراك.');
  if(r.state==='succeeded')await ps.done('ok',{heading:t('Payment completed','تم الدفع بنجاح'),amount:r.amount,currency:r.currency,message:r.subscriptionActive?t('Your subscription is active.','اشتراكك فعّال الآن.'):t('Your subscription will start once your organization is approved.','اشتراكك رح يبدأ أول ما تنعتمد مؤسستك.'),badge:simulated(r),rows:cliqReceipt(r,branchRow)});
  else if(r.state==='failed')await ps.done('err',{heading:t('Payment declined','تم رفض الدفع'),message:error});
  else await ps.done('wait',{heading:t('Awaiting bank confirmation','بانتظار تأكيد البنك'),amount:r.amount,currency:r.currency,message:t('We will activate your subscription once the bank confirms.','رح نفعّل اشتراكك أول ما البنك يأكّد.'),rows:cliqReceipt(r,branchRow)});
  busy=false;await load(true);region.scrollIntoView({behavior:'smooth',block:'start'});}catch(e){error=e.name==='AbortError'?t('CliQ timed out. No payment success is confirmed.','انتهت مهلة كليك. لم يتم تأكيد نجاح الدفع.'):e.message;await ps.done('err',{heading:t('Payment not completed','لم تكتمل عملية الدفع'),message:error});busy=false;render();region.scrollIntoView({behavior:'smooth',block:'start'});}}

 function scheduleCancellationRefresh(){
  clearTimeout(cancelRefreshTimer);
  if(!manage)return;
  const deadlines=info.payments.filter(p=>p.cancelEligibleAt&&!p.canCancel)
   .map(p=>Date.parse(p.cancelEligibleAt)-Date.parse(info.serverTime)).filter(Number.isFinite);
  if(!deadlines.length)return;
  const refresh=async()=>{
   if(busy||loading){cancelRefreshTimer=setTimeout(refresh,1000);return;}
   try{
    const current=await call('options');
    if(busy||loading){cancelRefreshTimer=setTimeout(refresh,1000);return;}
    info=current;
    render();
    scheduleCancellationRefresh();
   }catch{
    cancelRefreshTimer=setTimeout(refresh,5000);
   }
  };
  cancelRefreshTimer=setTimeout(refresh,Math.max(1000,Math.min(...deadlines)+1000));
 }

 async function load(keepMessages){try{const o=await call('options',undefined,cliqBase);cliqEnabled=o&&o.enabled===true&&o.mode==='Sandbox';}catch{cliqEnabled=false;}
  if(busy)return;loading=true;if(!keepMessages){error='';notice='';}render();
  try{const data=await call('options');if(data.mode!=='Sandbox'||data.automaticRenewal!==false||typeof data.enabled!=='boolean'||!Array.isArray(data.plans)||!Array.isArray(data.prices)||!Array.isArray(data.payments))throw Error(t('Billing configuration could not be verified.','تعذر التحقق من إعدادات الدفع.'));info=data;
   if(!info.enabled&&cliqEnabled)method='cliq';else if(info.enabled&&!cliqEnabled)method='card';
   const id=new URLSearchParams(location.search).get('payment');
   if(id){if(!/^[a-f0-9-]{36}$/i.test(id))throw Error(t('Invalid payment reference','مرجع دفعة غير صالح'));result=await call('payments/'+id+'/verify',{});if(typeof result.subscriptionActive!=='boolean'||!Number.isFinite(result.amount)||typeof result.currency!=='string'||!Object.hasOwn(states,result.state))throw Error(t('Payment status could not be verified.','تعذر التحقق من حالة الدفع.'));const p=info.payments.find(p=>p.id===id);if(p)p.state=result.state;if(result.subscriptionActive){const fresh=await call('options');info=fresh;}}
  }catch(e){result=null;error=e.name==='AbortError'?t('Billing request timed out. Please retry.','انتهت مهلة الطلب. يرجى المحاولة مجددًا.'):e.message;}
  finally{loading=false;render();if(info)scheduleCancellationRefresh();}}

 new MutationObserver(()=>render()).observe(document.documentElement,{attributes:true,attributeFilter:['lang']});await load();
})();
