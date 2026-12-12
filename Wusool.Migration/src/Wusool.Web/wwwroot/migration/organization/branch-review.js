"use strict";
(async()=>{const ar=()=>document.documentElement.lang==='ar',text=(en,a)=>ar()?a:en,put=(id,v)=>{const n=document.getElementById(id);if(n)n.textContent=v??'—';},status=m=>{let n=document.getElementById('organizationServerStatus');if(!n){n=document.createElement('p');n.id='organizationServerStatus';n.className='alert alert-info m-3';n.setAttribute('role','status');document.querySelector('main')?.prepend(n);}n.textContent=m;};
try{const id=new URLSearchParams(location.search).get('id');if(!id||!/^[a-f0-9-]{36}$/i.test(id))throw Error(text('A valid branch link is required.','يلزم رابط فرع صحيح.'));const b=await WusoolServices.getBranchById(id),r=await WusoolHttp.request('/branches/'+id+'/review-status');if(r.id!==id||!r.version)throw Error('Unconfirmed branch context');
for(const [k,v]of Object.entries({branchName:b.name,branchCode:b.code,branchType:b.type,branchCity:b.city,branchAddress:b.address,branchPhone:b.phone,branchEmail:b.email,aiScore:'—',scoreLabel:text('No provider assessment is asserted.','لا يوجد تقييم مزود مؤكد.')}))put(k,v);
if (document.getElementById('scoreLabel')) {
  put('scoreLabel', text('Checking analysis status…', 'جارٍ التحقق من حالة التحليل…'));
  WusoolHttp.request('/branches/' + id + '/ai/knowledge').then(({ items }) => {
    const latest = items[0];
    const labels = {
      'vision-running': ['Analysis in progress', 'التحليل جارٍ'],
      'vision-unreviewed': ['Analysis ready for review', 'التحليل جاهز للمراجعة'],
      'vision-reviewed': ['Analysis reviewed', 'تمت مراجعة التحليل'],
      'vision-rejected': ['Analysis was rejected', 'تم رفض التحليل'],
      'vision-failed': ['Analysis failed. Open AI Review to retry.', 'تعذّر التحليل. افتح مراجعة الذكاء الاصطناعي لإعادة المحاولة.'],
    };
    put('scoreLabel', text(...(labels[latest?.state] || ['No analysis yet. Open AI Review to analyze a photo.', 'لا يوجد تحليل بعد. افتح مراجعة الذكاء الاصطناعي لتحليل صورة.'])));
  }).catch(() => put('scoreLabel', text('Analysis status unavailable', 'حالة التحليل غير متاحة')));
}
if((window.WusoolPagePath || location.pathname).endsWith('/branch-submission-success.html')){const event=r.history.find(e=>e.submittedAt);const heading=document.querySelector('.success-title'),description=document.querySelector('.success-description');if(heading)heading.textContent=event?text('Recorded branch submission','طلب فرع مسجل'):text('Submission is not confirmed','الإرسال غير مؤكد');if(description)description.textContent=event?text('Current server status: ','حالة الخادم الحالية: ')+r.status:text('No submission event exists for this branch.','لا يوجد سجل إرسال لهذا الفرع.');put('referenceNumber',event?.id);put('submittedDate',event?.submittedAt);put('branchLocation',[b.city,b.address].filter(Boolean).join(' · '));for(const badge of document.querySelectorAll('.status-badge,.pending-badge'))badge.textContent=r.status;}
for(const [k,path]of Object.entries({editDetailsLink:'edit-branch',editHoursLink:'branch-working-hours',editAccessibilityLink:'branch-accessibility',editPhotosLink:'branch-photos',viewAiReviewLink:'branch-ai-review'})){const n=document.getElementById(k);if(n)n.href='./'+path+'.html?id='+encodeURIComponent(id);}
put('workingHoursContainer',r.hasSchedule?text('A server schedule exists. Open Working Hours to inspect it.','يوجد جدول محفوظ في الخادم. افتح ساعات العمل لمراجعته.'):text('No verified operating schedule. Booking remains unavailable.','لا يوجد جدول تشغيل موثق. الحجز غير متاح.'));
put('accessibilityContainer',text('Accessibility evidence must be reviewed through its approved workflow.','تراجع أدلة إمكانية الوصول عبر مسارها المعتمد.'));put('photosContainer',text('No private media upload is claimed.','لا ندّعي رفع ملفات خاصة.'));
const button = document.getElementById('submitBranchButton');
const confirmation = document.getElementById('informationConfirmation');
const modal = document.getElementById('submitConfirmationModal');
if (button && confirmation && modal) {
  const submit = document.getElementById('confirmSubmissionButton');
  const error = document.getElementById('branchSubmissionError');
  const edit = document.getElementById('fixBranchBeforeSubmission');
  edit.href = './edit-branch.html?id=' + encodeURIComponent(id);
  const view = bootstrap.Modal.getOrCreateInstance(modal);
  let pending = false;
  const update = () => { button.disabled = pending || !confirmation.checked; };
  update();
  confirmation.addEventListener('change', update);
  modal.addEventListener('hide.bs.modal', (event) => {
    if (pending) event.preventDefault();
  });
  button.addEventListener('click', () => {
    if (!confirmation.checked || pending) return;
    error.classList.add('d-none');
    edit.classList.add('d-none');
    if (r.status === 'archived' || (!r.detailsComplete && r.status !== 'pending-review')) {
      error.textContent = r.status === 'archived'
        ? text('Activate this archived branch in Edit Branch and save it before submitting.', 'فعّل الفرع المؤرشف من صفحة تعديل الفرع واحفظه قبل الإرسال.')
        : text('Complete and save the required branch details before submitting.', 'أكمل بيانات الفرع المطلوبة واحفظها قبل الإرسال.');
      error.classList.remove('d-none');
      edit.classList.remove('d-none');
      submit.disabled = true;
    }
    view.show();
  });
  submit.addEventListener('click', async () => {
    if (pending || !confirmation.checked) return;
    pending = true;
    update();
    submit.disabled = true;
    const label = submit.textContent;
    submit.textContent = text('Submitting…', 'جارٍ الإرسال…');
    error.classList.add('d-none');
    try {
      const saved = await WusoolHttp.request('/branches/' + id + '/submit-review', {
        method: 'POST',
        headers: { 'If-Match': '"' + r.version.replaceAll('-', '') + '"' },
        body: { confirmed: true },
      });
      if (saved?.status !== 'pending-review') {
        throw Error(text('Submission was not confirmed.', 'لم يؤكّد الخادم الإرسال.'));
      }
      location.assign('./branch-submission-success.html?id=' + encodeURIComponent(id));
    } catch (e) {
      error.textContent = e.status === 412
        ? text('This branch changed. Refresh the page and review its details before submitting again.', 'تغيّرت بيانات الفرع. حدّث الصفحة وراجع التفاصيل قبل إعادة الإرسال.')
        : e.message;
      error.classList.remove('d-none');
      if (e.code === 'BRANCH_ARCHIVED' || e.code === 'BRANCH_DETAILS_INCOMPLETE') {
        edit.classList.remove('d-none');
      }
    } finally {
      pending = false;
      submit.disabled = false;
      submit.textContent = label;
      update();
    }
  });
}
status(text('Server status: ','حالة الخادم: ')+r.status);if(!button){const target=document.querySelector('main');const list=document.createElement('ul');list.className='list-group';for(const event of r.history){const item=document.createElement('li');item.className='list-group-item';item.textContent=event.state+' · '+(event.reason||'')+' · '+(event.decidedAt||event.submittedAt||event.createdAt);list.append(item);}target?.append(list);}
}catch(e){status(e.message);for(const n of document.querySelectorAll('main button'))n.disabled=true;}})();
