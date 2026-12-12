'use strict';
// UI uses existing language/theme/session systems and the shared asynchronous service facade.
WusoolUI.enqueue(async()=>{if(!document.getElementById('recruitmentRoot'))return;const isPublic=(window.WusoolPagePath || location.pathname).includes('/visitor/');if(!isPublic&&!(await WusoolUI.guard()))return;WusoolUI.ready(async()=>{
 const root=document.getElementById('recruitmentRoot'),S=WusoolServices.recruitment,P=WusoolRecruitmentPolicy,E=WusoolUI.escape;
 root.setAttribute('translate','no');
 const pairs={'Accepted application and reached employment start are required.':'يلزم قبول طلب التوظيف وحلول موعد المباشرة المحدد.','Exam starts in:':'يبدأ الامتحان خلال:','days':'أيام','Default':'الافتراضي','Sort by':'ترتيب حسب','Newest first':'الأحدث أولًا','Oldest first':'الأقدم أولًا','Upcoming first':'الأقرب موعدًا','Name':'الاسم','End interview':'إنهاء المقابلة','Schedule work start':'جدولة بدء العمل','Workplace instructions':'تعليمات المباشرة','First name':'الاسم الأول','Last name':'اسم العائلة','City':'المدينة','Education':'المستوى التعليمي','University':'الجامعة','Major':'التخصص','Graduation year':'سنة التخرج','Experience':'الخبرة','Professional summary':'الملخص المهني','CV':'السيرة الذاتية','Uploaded CV reference':'مرجع سيرة مرفوعة','Preview only':'معاينة فقط',Recruitment:'التوظيف',Overview:'نظرة عامة',Vacancies:'الشواغر',Applications:'طلبات التوظيف',Interviews:'المقابلات',Offers:'العروض','Job opportunities':'فرص العمل','Accept offer':'قبول العرض','Decline offer':'رفض العرض',Search:'بحث',Status:'الحالة',All:'الكل',Details:'التفاصيل',Previous:'السابق',Next:'التالي',Close:'إغلاق',Cancel:'إلغاء',Save:'حفظ',Confirm:'تأكيد',Decline:'رفض الدعوة',Apply:'تقديم',Preview:'معاينة',Submit:'إرسال الطلب',Edit:'تعديل',Publish:'نشر',Reject:'رفض',Review:'إرسال للمراجعة',Archive:'الأرشيف',Current:'الحالية',Title:'المسمى الوظيفي',Description:'الوصف',Responsibilities:'المسؤوليات',Qualifications:'المؤهلات',Skills:'المهارات',Positions:'عدد الوظائف','Employment type':'نوع التوظيف','Work arrangement':'نظام العمل',Branch:'الفرع','Closing date':'آخر موعد للتقديم',Accommodations:'التسهيلات والدعم','Custom questions':'أسئلة إضافية','Question label':'السؤال',Required:'إلزامي','Add question':'إضافة سؤال',Remove:'حذف',draft:'مسودة',review:'قيد المراجعة',published:'منشور',rejected:'مرفوض',closed:'مغلق',pending:'بانتظار رد المؤسسة',invited:'دعوة بانتظار التأكيد',confirmed:'مؤكد',declined:'مرفوض من المرشح',cancelled:'ملغى',ended:'انتهت',issued:'عرض صادر',accepted:'عرض مقبول',withdrawn:'مسحوب','proceed-to-offer':'الانتقال للعرض','awaiting-start':'بانتظار بدء العمل','start-confirmed':'تم تأكيد بدء العمل','not-started':'لم يبدأ العمل','full-time':'دوام كامل','part-time':'دوام جزئي',contract:'عقد',internship:'تدريب',onsite:'حضوري',remote:'عن بعد',hybrid:'هجين',online:'عبر الإنترنت','in-person':'وجاهي','Create vacancy':'إنشاء شاغر','No records yet':'لا توجد سجلات بعد','Published vacancies':'الشواغر المنشورة','Awaiting organization decision':'بانتظار قرار المؤسسة','Upcoming interviews':'المقابلات القادمة','Pending confirmations':'تأكيدات المقابلات المعلقة','Offers awaiting response':'العروض بانتظار الرد','Confirmed employment starts':'بدء العمل المؤكد','Schedule round':'جدولة جولة','Interview round':'جولة المقابلة','Responsible interviewer':'المقابِل المسؤول','Start (Jordan time)':'البداية (توقيت الأردن)','Mode':'نوع المقابلة','Interview location':'مكان المقابلة','Meeting URL (optional)':'رابط الاجتماع (اختياري)','Candidate message':'رسالة للمرشح','Private evaluation':'تقييم خاص بالمؤسسة','Private information':'معلومات خاصة','Proceed to offer':'الانتقال إلى عرض','Continue':'متابعة','Issue offer':'إصدار عرض','Offer terms':'شروط العرض','Confirm employment start':'تأكيد بدء العمل','Join interview':'دخول المقابلة','Track linked visit':'تتبع الزيارة المرتبطة','Update history':'سجل التغييرات','Rejection time':'وقت الرفض','Applicant snapshot':'بيانات المتقدم وقت الإرسال','Application answers':'إجابات الطلب','Email':'البريد الإلكتروني','Phone':'الهاتف','Profile & CV':'الملف الشخصي والسيرة الذاتية','Review information shared with this organization':'راجع المعلومات التي ستشارك مع هذه المؤسسة','I agree to share this snapshot, CV reference and answers':'أوافق على مشاركة هذه البيانات ومرجع السيرة الذاتية والإجابات','No uploaded CV reference; filename is not proof of upload':'لا يوجد مرجع سيرة مرفوعة؛ اسم الملف لا يثبت الرفع','Pending visit approval':'بانتظار اعتماد الزيارة','No meeting has been created; awaiting backend configuration':'لم يتم إنشاء اجتماع؛ بانتظار تهيئة الخادم','Manual link; provider admission requires server configuration':'رابط يدوي؛ ضبط دخول الاجتماع يحتاج تهيئة الخادم','Attendance confirmation required':'يجب تأكيد الحضور','Entry opens 30 minutes before start':'يفتح الدخول قبل البداية بـ30 دقيقة','Entry closed':'الدخول مغلق','Minutes until entry':'دقائق حتى فتح الدخول','Exactly 30 minutes; candidate cannot change the time':'المدة 30 دقيقة بالضبط؛ لا يمكن للمرشح تغيير الموعد','Declining releases the slot without rejecting the application':'رفض الدعوة يحرر الموعد ولا يرفض طلب التوظيف','Changes require renewed confirmation; only the linked visit is cancelled':'التعديلات تتطلب تأكيدًا جديدًا؛ تُلغى الزيارة المرتبطة فقط','Organization interview resource':'مورد المقابلات المشترك للمؤسسة','Please renew your organization subscription to use recruitment.':'يرجى تجديد اشتراك المؤسسة لاستخدام التوظيف.','Renew subscription':'تجديد الاشتراك','Recruitment is locked until renewal':'التوظيف مغلق حتى تجديد الاشتراك','Confirm this action?':'هل تؤكد هذا الإجراء؟','Action completed':'تم الإجراء','Loading…':'جارٍ التحميل…','Sign in to apply':'سجّل الدخول للتقديم','Recruitment backend awaits configuration':'التوظيف بانتظار تهيئة الخادم','Local development records; no server operation is implied':'سجلات تطوير محلية؛ لا تعني تنفيذ عملية على الخادم','Employment start is separate from offer acceptance':'بدء العمل منفصل عن قبول العرض','Optional branch':'الفرع اختياري','Accessible assistance requested':'طلب مساعدة متاحة','Reason / message':'السبب / الرسالة','Confirm send vacancy for admin review':'تأكيد إرسال الشاغر لمراجعة الأدمن','Confirm publish vacancy':'تأكيد نشر الشاغر','Confirm application submission':'تأكيد تقديم الطلب','Confirm cancellation':'تأكيد الإلغاء','Send exam':'إرسال اختبار','Exam':'الاختبار','Exams':'الاختبارات','Create exam':'إنشاء اختبار','Exam deadline':'الموعد النهائي للاختبار','Duration minutes':'مدة الاختبار بالدقائق','Question type':'نوع السؤال','Multiple choice':'اختيار متعدد','True / False':'صح / خطأ','Correct answer':'الإجابة الصحيحة','Options':'الخيارات','Option':'خيار','Points':'النقاط','Add exam question':'إضافة سؤال اختبار','Start exam':'بدء الاختبار','Submit exam':'تسليم الاختبار','sent':'بانتظار وقت الاختبار','in-progress':'قيد الحل','under-review':'قيد مراجعة الشركة','reviewed':'تمت المراجعة','failed':'راسب','Exam opens':'وقت فتح الاختبار','Total score':'العلامة الكاملة','Pass score':'علامة النجاح','Time remaining':'الوقت المتبقي','Not open yet':'لم يفتح بعد','Show score to user':'إظهار العلامة للمواطن','Hide score from user':'إخفاء العلامة عن المواطن','View answers':'مشاهدة الإجابات','Answers':'الإجابات','Score hidden from user':'العلامة مخفية عن المواطن','Score visible to user':'العلامة ظاهرة للمواطن','Questions appear after starting the exam':'تظهر الأسئلة بعد بدء الاختبار','Meeting link':'رابط المقابلة','Copy meeting link':'نسخ رابط المقابلة','Open meeting':'دخول المقابلة','Interview entry window ended':'انتهى وقت دخول المقابلة','Exam time ended':'انتهى وقت الاختبار','Auto-submit when time ends':'يتم تسليم الاختبار تلقائيًا عند انتهاء الوقت','sent':'بانتظار وقت الاختبار','under-review':'قيد مراجعة الشركة','reviewed':'تمت المراجعة','failed':'راسب','Review exam':'مراجعة الاختبار','Score':'العلامة','Passed':'ناجح','Failed':'راسب','Awaiting company review':'بانتظار مراجعة الشركة','A reviewed passing exam score of 50 or more is required before scheduling an interview.':'يجب مراجعة الاختبار والحصول على 50 أو أكثر قبل جدولة المقابلة.','Online meeting provider must be configured; no link is generated automatically.':'يجب تهيئة مزود الاجتماعات عبر الإنترنت؛ لا يُنشأ أي رابط تلقائيًا.','Online fields':'حقول الأونلاين','In-person fields':'حقول الوجاهي','Select one of your system branches':'اختر فرعًا من فروعك الموجودة في النظام','Application tracking':'تتبع الطلب','Track application':'تتبع الطلب','Already applied':'تم التقديم مسبقًا','Application already submitted':'تم تقديم الطلب مسبقًا','Waiting for a decision; scheduling is not acceptance':'بانتظار قرار؛ جدولة مقابلة ليست قبولًا','Rejected applications remain current for 48 hours then move to archive':'تظهر الطلبات المرفوضة 48 ساعة ثم تنتقل للأرشيف','No national ID or private profile notes are shared':'لا تتم مشاركة رقم وطني أو ملاحظات الملف الخاصة','Cancel interview':'إلغاء المقابلة','Record outcome':'تسجيل النتيجة','Choose outcome':'اختر النتيجة','Decision needed':'بانتظار القرار','Ready to issue offer':'جاهز لإصدار العرض','Application preview':'معاينة الطلب','Information changed — refresh and retry':'تغيرت المعلومات — حدّث وأعد المحاولة','Terms':'الشروط','Location':'الموقع','Employment status':'حالة بدء العمل','Candidate':'المتقدم','Organization':'المؤسسة','Date':'التاريخ','Accept':'قبول','Application accepted':'تم قبول الطلب','Accepted after interview':'تم القبول بعد المقابلة','Employment start date and time':'تاريخ ووقت بداية الدوام','Employment start scheduled':'تم تحديد بداية الدوام','Acceptance message is required.':'رسالة القبول مطلوبة.','Choose a future employment start date and time.':'اختر تاريخ ووقت بداية دوام مستقبلي.','Decision':'القرار'};

 Object.assign(pairs,{
  'Your recruitment workspace':'مساحة التوظيف الخاصة بك',
  'Manage vacancies, assessments, interviews and offers in one place.':'إدارة الوظائف والامتحانات والمقابلات والعروض من مكان واحد.',
  'Discover opportunities, complete assessments, and track every application.':'اكتشف الوظائف، وقدّم الامتحانات، وتابع كل طلب خطوة بخطوة.',
  'Explore opportunities open to applicants.':'استكشف الفرص المتاحة للتقديم.',
  'Review applications and recruitment activity.':'راجع الطلبات ونشاط التوظيف.',
  'Everything at a glance':'كل شيء بنظرة واحدة',
  'Your hiring journey':'رحلتك في التوظيف',
  'Application submitted':'تم تقديم الطلب',
  'Assessment':'الامتحان',
  'Interview':'المقابلة',
  'Final decision':'القرار النهائي',
  'Assessment center':'مركز الامتحانات',
  'Application pipeline':'مراحل طلب التوظيف',
  'View application journey':'عرض رحلة الطلب',
  'Assessment details':'تفاصيل الامتحان',
  'Application details':'تفاصيل الطلب',
  'Choose a job to see full details and apply.':'اختر وظيفة لعرض التفاصيل والتقديم.',
  'Explore jobs':'استكشف الوظائف',
  'My applications':'طلباتي',
  'My assessments':'امتحاناتي',
  'My interviews':'مقابلاتي',
  'My offers':'عروضي',
  'Minutes':'دقيقة',
  'Questions':'الأسئلة',
  'Passing mark':'علامة النجاح',
  'Ready to begin?':'جاهز تبدأ؟',
  'Your timer starts when you start the assessment.':'يبدأ الوقت عندما تضغط على بدء الامتحان.',
  'Read every question carefully and submit before time expires.':'اقرأ الأسئلة بعناية وأرسل الإجابات قبل انتهاء الوقت.',
  'Question':'السؤال',
  'of':'من',
  'Answered':'تمت الإجابة',
  'Not answered':'لم تتم الإجابة',
  'Previous question':'السؤال السابق',
  'Next question':'السؤال التالي',
  'Assessment completed':'اكتمل الامتحان',
  'Your score':'علامتك',
  'Passing score':'علامة النجاح',
  'Result pending review':'النتيجة بانتظار المراجعة',
  'Your assessment is submitted and awaiting the organization review.':'تم تسليم الامتحان وبانتظار مراجعة المؤسسة.',
  'Recruitment journey':'رحلة التوظيف',
  'Track each step from submission to the final decision.':'تابع مراحل الطلب من التقديم وحتى القرار النهائي.',
  'Assessments':'الامتحانات',
  'Scheduled interviews':'المقابلات المجدولة',
  'Offer progress':'تقدم العروض',
  'No assessment scheduled yet':'لم يتم تحديد امتحان بعد',
  'No interviews scheduled yet':'لا توجد مقابلات مجدولة بعد',
  'No offers issued yet':'لم يتم إصدار عرض وظيفي بعد',
  'Job board':'لوحة الوظائف',
  'Career center':'مركز التوظيف',
  'Applications center':'مركز طلبات التوظيف',
  'Assessments center':'مركز الامتحانات',
  'Interviews center':'مركز المقابلات',
  'Offers center':'مركز العروض الوظيفية',
  'Complete your hiring milestones':'أنجز مراحل التوظيف خطوة بخطوة',
  'Find the next opportunity':'اكتشف فرصتك القادمة',
  'Start tracking':'ابدأ التتبع',
  'Candidate details':'تفاصيل المتقدم',
  'View assessment':'عرض الامتحان',
  'View interview':'عرض المقابلة',
  'View offer':'عرض العرض',
  'Assessment settings':'إعدادات الامتحان',
  'Question bank':'بنك الأسئلة',
  'Add each question with its options and correct answer.':'أضف كل سؤال مع خياراته وإجابته الصحيحة.',
  'Total points must equal the exam total score.':'مجموع نقاط الأسئلة يجب أن يساوي العلامة الكاملة.',
  'Search positions and candidates':'ابحث عن وظائف أو متقدمين',
  'No matching results':'لا توجد نتائج مطابقة',
  'Clear filters to see more records.':'امسح الفلاتر لعرض المزيد من السجلات.',
  'Open details':'عرض التفاصيل',
  'Current stage':'المرحلة الحالية',
  'Exam awaiting review':'الامتحان بانتظار المراجعة',
  'Your application status will update after the organization acts.':'سيتم تحديث حالة الطلب بعد اتخاذ المؤسسة إجراء.',
  'Preview application':'معاينة الطلب',
  'Application review':'مراجعة الطلب',
  'Interview scheduling':'جدولة المقابلة',
  'Offer and hiring':'العرض والتعيين'
 });

 Object.assign(pairs,{
 'Confirmed':'مؤكد',
 'Pending':'بانتظار الإجراء',
 'Rejected':'مرفوض',
 'Accepted':'مقبول',
 'Exam waiting for start':'الامتحان بانتظار البدء',
 'Exam in progress':'الامتحان قيد الحل',
 'Exam awaiting organization review':'الامتحان بانتظار مراجعة المؤسسة',
 'Exam passed':'تم اجتياز الامتحان',
 'Exam failed':'لم يتم اجتياز الامتحان',
 'Exam stage':'مرحلة الامتحان',
 'Interview stage':'مرحلة المقابلة',
 'Interview completed':'اكتملت المقابلة',
 'Awaiting organization decision':'بانتظار قرار المؤسسة',
 'Application rejected':'تم رفض الطلب',
 'Application accepted':'تم قبول الطلب',
 'Moved to offer':'انتقل إلى مرحلة العرض',
 'Organization decision':'قرار المؤسسة',
 'Offer awaiting response':'العرض بانتظار الرد',
 'Offer accepted':'تم قبول العرض',
 'Offer':'العرض الوظيفي',
 'Employment start':'بدء العمل',
 'Employment start confirmed':'تم تأكيد مباشرة العمل',
 'Employment start scheduled':'تم تحديد موعد مباشرة العمل',
 'Awaiting employment start':'بانتظار مباشرة العمل',
 'No exam required':'لا يوجد امتحان مطلوب',
 'Interview invited':'دعوة للمقابلة',
 'Interview confirmed':'المقابلة مؤكدة',
 'Interview ended':'انتهت المقابلة',
 'Question bank':'بنك الأسئلة',
 'Open details':'عرض التفاصيل'
 });
 Object.assign(pairs,{
   'Schedule Interview':'جدولة مقابلة',
   'View Exam Result':'عرض نتيجة الامتحان',
   'View Interview':'عرض المقابلة',
   'Edit Interview':'تعديل المقابلة',
   'Interview already scheduled':'تمت جدولة المقابلة',
   'Assessment Passed':'تم اجتياز الامتحان',
   'Ready for interview':'جاهز للمقابلة',
   'The candidate passed the assessment and is eligible for an interview.':'اجتاز المتقدم الامتحان وأصبح مؤهلًا لجدولة المقابلة.',
   'The interview has already been scheduled for this applicant.':'تمت جدولة مقابلة لهذا المتقدم بالفعل.',
   'Interview scheduling details':'تفاصيل جدولة المقابلة',
   'Meeting type':'نوع المقابلة',
   'Interview details':'تفاصيل المقابلة',
   'Duration':'المدة',
   '30 minutes':'30 دقيقة',
   'An approved passing assessment is required.':'يجب اعتماد نتيجة الامتحان واجتيازه أولًا.',
  'The assessment score is provisional until the organization reviews it.':'العلامة الأولية للامتحان لا تُعتمد حتى تراجعها المؤسسة.',
  'Review the submitted exam to unlock the interview stage when the passing mark is met.':'راجع الامتحان المُسلّم لاعتماد النتيجة وإتاحة جدولة المقابلة إذا تحققت علامة النجاح.',
   'Assessment pending review':'الامتحان بانتظار المراجعة',
   'Awaiting decision':'بانتظار القرار',
   'Change or cancel the existing interview instead of creating another.':'عدّل المقابلة الموجودة أو ألغِها بدل إنشاء مقابلة مكررة.',
   'Interview time must be in the future.':'يجب أن يكون موعد المقابلة في المستقبل.'
 });
 Object.assign(pairs,{'This exam is not in progress.':'هذا الاختبار ليس قيد الحل.','The exam time has expired.':'انتهى وقت الاختبار.','Invalid exam answer.':'إجابة اختبار غير صالحة.','Employment start can only be confirmed at or after its scheduled time.':'يمكن تأكيد مباشرة العمل عند حلول موعدها المحدد أو بعده.','Unable to save exam answers. Please retry before time ends.':'تعذر حفظ إجابات الاختبار. يرجى المحاولة قبل انتهاء الوقت.'});
 Object.assign(pairs,{
  'Total vacancies':'إجمالي الشواغر','Open vacancies':'الشواغر المفتوحة','Total applications':'إجمالي الطلبات',
  'Total assessments':'إجمالي الامتحانات','Reviewed assessments':'الامتحانات المراجعة','Total interviews':'إجمالي المقابلات',
  'Completed interviews':'المقابلات المكتملة','Total offers':'إجمالي العروض','Accepted offers':'العروض المقبولة',
  'Accepted applications':'الطلبات المقبولة','All vacancies':'كل الشواغر','View applications':'عرض الطلبات',
  'Vacancy filter':'تصفية حسب الشاغر','More vacancy actions':'إجراءات الشاغر','Close vacancy':'إغلاق الشاغر','Pending decisions':'القرارات المعلقة'
 });
 WusoolInteractionCopy.en.recruitment=Object.fromEntries(Object.keys(pairs).map(k=>[k,k]));WusoolInteractionCopy.ar.recruitment=pairs;
 const t=k=>WusoolInteractionCopy[document.documentElement.lang==='ar'?'ar':'en'].recruitment[k]||k;
 let account=await WusoolServices.getCurrentAccount(),role=account?.role||'Visitor',view=new URLSearchParams(location.search).get('view')||(role==='User'||isPublic?'vacancies':'overview'),page=1,search='',status='',sortOrder='default',archive=false,records=[],dialog=null,loadId=0,applicationByVacancy=new Map();let relatedApps=new Map(),relatedInterviews=new Map(),relatedExams=new Map();
 let vacancyFilter=new URLSearchParams(location.search).get('vacancy')||'',vacancyOptions=[];
 if(role==='Organization'){
  const badge=document.getElementById('topbarNotificationCount');
  if(badge){badge.textContent='';badge.classList.add('recruit-reference-unread');}
  fetch('/org/actions/topbar',{credentials:'same-origin',cache:'no-store'})
   .then(response=>response.ok?response.json():null)
   .then(data=>{
    if(!data)return;
    const name=document.getElementById('topbarOrganizationName');
    if(name&&data.name)name.textContent=data.name;
    if(badge&&Number.isInteger(data.unread)&&data.unread>0)badge.textContent=data.unread;
   }).catch(()=>{});
 }
 const views=['overview','vacancies','applications','exams','interviews','offers'];if(isPublic)view='vacancies';if(!views.includes(view))view='overview';

 const icons={overview:'grid-1x2',vacancies:'briefcase',applications:'file-earmark-person',exams:'journal-text',interviews:'calendar2-event',offers:'award'};
 const statusTone=v=>/rejected|failed|declined|cancelled|withdrawn/i.test(String(v||''))?'danger':/accepted|reviewed|confirmed|published|start-confirmed/i.test(String(v||''))?'success':/in-progress|under-review|invited|issued|sent|review/i.test(String(v||''))?'info':'pending';
 const ENUM_LABELS={'full-time':['Full-time','دوام كامل'],'part-time':['Part-time','دوام جزئي'],contract:['Contract','عقد'],internship:['Internship','تدريب'],temporary:['Temporary','مؤقت'],onsite:['On-site','حضوري'],'on-site':['On-site','حضوري'],remote:['Remote','عن بعد'],hybrid:['Hybrid','هجين'],online:['Online','عبر الإنترنت'],'in-person':['In person','وجاهي'],scheduled:['Scheduled','مجدولة'],completed:['Completed','مكتملة'],ended:['Ended','انتهت'],'awaiting-start':['Awaiting start','بانتظار بدء العمل'],'start-confirmed':['Start confirmed','تم تأكيد بدء العمل'],'not-started':['Not started','لم يبدأ العمل'],'under-review':['Under review','قيد المراجعة'],'in-progress':['In progress','قيد التنفيذ'],'proceed-to-offer':['Proceed to offer','الانتقال إلى عرض'],expired:['Expired','منتهي'],active:['Active','نشط'],hired:['Hired','تم التعيين'],started:['Started','بدأ العمل'],passed:['Passed','ناجح'],failed:['Failed','راسب']};
 const enumText=v=>{const s=String(v??'').trim();if(!s||/^(null|undefined)$/i.test(s))return '—';const m=ENUM_LABELS[s.toLowerCase()];if(document.documentElement.lang==='ar')return m?m[1]:t(s);if(m)return m[0];return /^[a-z][a-z0-9_-]*$/.test(s)?s.replace(/[_-]+/g,' ').replace(/^./,c=>c.toUpperCase()):t(s);};
 const pill=v=>`<span class="recruit-v2-pill is-${statusTone(v)}"><span aria-hidden="true"></span>${E(enumText(v||'pending'))}</span>`;
 const cardIcon=(name)=>`<span class="recruit-v2-icon" aria-hidden="true"><i class="bi bi-${name}"></i></span>`;
 const metric=(icon,value,label)=>`<article class="recruit-v2-metric">${cardIcon(icon)}<div><strong>${E(String(value??0))}</strong><span>${E(t(label))}</span></div></article>`;
 const actualScore=x=>x.score==null?null:Number(x.score);
 const resultVisual=x=>{const value=actualScore(x),max=Math.max(1,Number(x.maxScore)||100),pass=Number(x.passScore)||Math.ceil(max/2);if(value===null||!Number.isFinite(value))return '';const percentage=Math.max(0,Math.min(100,Math.round(100*value/max))),passed=value>=pass;return `<section class="recruit-v2-result"><div class="recruit-v2-donut ${passed?'passed':'failed'}" role="img" aria-label="${E(t('Your score'))}: ${value} / ${max}" style="--progress:${percentage}%"><div><strong>${percentage}%</strong><span>${E(t('Your score'))}</span></div></div><div class="recruit-v2-result-copy">${pill(x.status==='under-review'?'Assessment pending review':passed?'Passed':'Failed')}<h3>${E(t('Assessment completed'))}</h3><strong>${E(value)} / ${E(max)}</strong><p>${E(t('Passing score'))}: ${E(pass)} / ${E(max)}</p></div></section>`;};

 // Recruitment interview CTA: uses only reviewed, passing assessments and current application state.
 const assessmentPassMark=exam=>Number.isFinite(Number(exam?.passScore))&&Number(exam.passScore)>0?Number(exam.passScore):Math.ceil(Number(exam?.maxScore||100)/2);
 const approvedPass=exam=>!!exam&&['reviewed','passed'].includes(exam.status)&&exam.score!=null&&Number.isFinite(Number(exam.score))&&Number(exam.score)>=assessmentPassMark(exam);
 const awaitingReview=exam=>!!exam&&exam.status==='under-review';
 const reservedInterview=applicationId=>(relatedInterviews.get(applicationId)||[]).find(r=>P.reserves(r));
 const latestRelatedExam=applicationId=>(relatedExams.get(applicationId)||[]).slice().sort((a,b)=>Date.parse(b.createdAt||0)-Date.parse(a.createdAt||0))[0]||null;
 const canScheduleForApp=app=>app?.decision==='pending'&&(!latestRelatedExam(app.id)||approvedPass(latestRelatedExam(app.id)));
 // Make the next authorized step visible from both the Applications and Assessments lists.
 // A numeric grade is provisional until reviewed; it must never unlock scheduling by itself.
 const candidateNextAction=app=>{
   if(role!=='Organization'||!app||app.decision!=='pending')return '';
   const active=reservedInterview(app.id);
   if(active)return B('View Interview','view-interview',active.id);
   const exam=latestRelatedExam(app.id);
   if(awaitingReview(exam))return B('Review exam','review-exam',exam.id).replace('class="btn btn-outline-primary"','class="btn btn-primary recruit-v3-primary"');
   if(approvedPass(exam))return B('Schedule Interview','schedule-from-exam',exam.id).replace('class="btn btn-outline-primary"','class="btn btn-primary recruit-v3-primary"');
   return '';
 };
 const examResultCTA=exam=>{
   if(role!=='Organization'||!approvedPass(exam))return '';
   const app=relatedApps.get(exam.applicationId),active=reservedInterview(exam.applicationId);
   if(!app||app.decision!=='pending')return '';
   if(latestRelatedExam(exam.applicationId)?.id!==exam.id)return '';
   const score=Number(exam.score),max=Math.max(1,Number(exam.maxScore)||100),pass=Number(exam.passScore)||Math.ceil(max/2);
   return `<section class="recruit-v3-pass-cta" aria-label="${E(t('Ready for interview'))}"><div class="recruit-v3-pass-heading"><span class="recruit-v3-pass-icon"><i class="bi bi-patch-check-fill" aria-hidden="true"></i></span><div class="recruit-v3-pass-title"><span class="recruit-v3-eyebrow">${E(t('Assessment Passed'))}</span><h3>${E(t(active?'Interview already scheduled':'Ready for interview'))}</h3><p>${E(t(active?'The interview has already been scheduled for this applicant.':'The candidate passed the assessment and is eligible for an interview.'))}</p></div><span class="recruit-v3-pass-mark">${E(Math.round(100*score/max))}%<small>${E(score)} / ${E(max)}</small></span></div><div class="recruit-v3-pass-bottom"><span class="recruit-v3-pass-min"><i class="bi bi-bullseye"></i> ${E(t('Passing score'))}: ${E(pass)} / ${E(max)}</span><div class="recruit-v3-cta-actions">${B('View Exam Result','exam-result',exam.id).replace('class="btn btn-outline-primary"','class="btn btn-outline-primary recruit-v3-secondary"')}${active?B('View Interview','view-interview',active.id).replace('class="btn btn-outline-primary"','class="btn btn-primary recruit-v3-primary"'):B('Schedule Interview','schedule-from-exam',exam.id).replace('class="btn btn-outline-primary"','class="btn btn-primary recruit-v3-primary"')}</div></div></section>`;
 };
 const B=(label,action,id,extra='')=>`<button class="btn btn-outline-primary" type="button" data-action="${action}" data-id="${E(id||'')}" ${extra}>${E(t(label))}</button>`;
 const label=(name,key,type='text',value='',required=false,wide=false)=>`<label class="${wide?'wide':''}">${E(t(name))}<input name="${key}" type="${type}" value="${E(value??'')}" ${required?'required':''}></label>`;
 const area=(name,key,value='',required=false)=>`<label class="wide">${E(t(name))}<textarea name="${key}" ${required?'required':''}>${E(value??'')}</textarea></label>`;
 const select=(name,key,choices,value)=>`<label>${E(t(name))}<select name="${key}">${choices.map(([id,title])=>`<option value="${E(id)}" ${value===id?'selected':''}>${E(t(title))}</option>`).join('')}</select></label>`;
 const date=x=>x && Number.isFinite(Date.parse(x))
  ? new Date(x).toLocaleString(document.documentElement.lang==='ar'?'ar-JO':'en-GB',{timeZone:'Asia/Amman'})
  : '—';
 const profileHTML=p=>{const names={firstName:'First name',lastName:'Last name',emailAddress:'Email',phoneNumber:'Phone',city:'City',educationLevel:'Education',university:'University',major:'Major',graduationYear:'Graduation year',yearsExperience:'Experience',skills:'Skills',professionalSummary:'Professional summary',linkedinUrl:'LinkedIn',portfolioUrl:'Portfolio'};const values=Object.fromEntries(Object.entries(names).filter(([k])=>p[k]).map(([k,n])=>[n,p[k]]));if(p.cvFileName||p.cvDocument?.name)values.CV=(p.cvFileName||p.cvDocument.name)+' · '+t(p.cvDocument?.id&&p.cvDocument?.uploaded===true?'Uploaded CV reference':'Preview only');return dl(values)+(typeof p.cvDownloadUrl==='string'&&/^\/org\/actions\/organizations\/me\/recruitment\/applications\/[a-f0-9-]{36}\/cv$/i.test(p.cvDownloadUrl)?`<a class="btn btn-outline-primary" href="${E(p.cvDownloadUrl)}">${E(document.documentElement.lang==='ar'?'تنزيل نسخة السيرة المشتركة إن كانت متاحة':'Download consented CV version if available')}</a>`:'');};
 const notice=(msg,error=false)=>{const n=document.getElementById('recruitmentStatus');if(n){n.textContent=msg;n.classList.toggle('recruitment-danger',error);}};
 const PILL=Symbol('pill'),asPill=v=>v==null||v===''?'':{[PILL]:v},blank=v=>v==null||(typeof v==='string'&&/^\s*(null|undefined)?\s*$/i.test(v));
 const dl=p=>'<dl>'+Object.entries(p).map(([k,v])=>`<dt>${E(t(k))}</dt><dd data-user-content>${v&&typeof v==='object'&&PILL in v?pill(v[PILL]):blank(v)?'—':E(typeof v==='object'?JSON.stringify(v,null,2):String(v))}</dd>`).join('')+'</dl>';
 function modal(title,html,onSubmit){if(dialog)dialog.close();dialog=document.createElement('dialog');dialog.className='recruitment-dialog';dialog.setAttribute('translate','no');dialog.setAttribute('aria-labelledby','recruitmentDialogTitle');dialog.innerHTML=`<header><h2 id="recruitmentDialogTitle" class="h4">${E(t(title))}</h2>${B('Close','close')}</header><div class="recruitment-detail">${html}</div><p id="recruitmentDialogError" role="alert" class="recruitment-danger"></p>`;document.body.append(dialog);const previous=document.activeElement,node=dialog;dialog.addEventListener('close',()=>{node.remove();if(dialog===node)dialog=null;if(previous?.isConnected)previous.focus();},{once:true});{const foot=dialog.querySelector('form.recruitment-form > .recruit-v3-schedule-footer, form.recruitment-form > .wide:last-child');if(foot&&foot.querySelectorAll('button').length===1&&foot.querySelector('[type=submit]'))foot.insertAdjacentHTML('afterbegin',B('Cancel','close'));}dialog.querySelectorAll('[data-action=close]').forEach(n=>n.addEventListener('click',()=>dialog.close()));if(onSubmit)dialog.querySelector('form').addEventListener('submit',async e=>{e.preventDefault();const form=e.currentTarget;if(form.dataset.busy)return;form.dataset.busy='1';const buttons=[...form.querySelectorAll('button')];buttons.forEach(b=>b.disabled=true);try{await onSubmit(new FormData(form),form);if(dialog)dialog.close();await load();notice(t('Action completed'));}catch(err){document.getElementById('recruitmentDialogError').textContent=t(err.message);}finally{if(form.isConnected){delete form.dataset.busy;buttons.forEach(b=>b.disabled=false);}}});dialog.showModal();dialog.querySelector('input,textarea,select,button')?.focus();return dialog;}
 const confirm=(title,run,reason=false)=>modal(title,`<form class="recruitment-form"><p class="wide">${E(t('Confirm this action?'))}</p>${reason?area('Reason / message','reason','',true):''}<div class="wide">${B('Confirm','submit',null,'type="submit"').replace('type="button"','')} </div></form>`,fd=>run(String(fd.get('reason')||'')));
 async function userApplicationForVacancy(vacancyId){if(role!=='User')return null;try{return (await S.list('applications',{current:false})).find(a=>a.vacancyId===vacancyId)||null;}catch{return null;}}
 async function organizationSubscriptionReady(){if(role!=='Organization')return true;try{const list=await WusoolServices.list('subscriptions'),now=Date.now();const active=(list.items||[]).some(x=>String(x.status||'').toLowerCase()==='active'&&(!x.renewalDate||Date.parse(x.renewalDate)>=now)&&(!x.endDate||Date.parse(x.endDate)>=now));if(active)return true;}catch{}root.innerHTML=`<div class="recruitment-panel recruitment-locked"><div class="recruitment-kicker">WUSOOL / ${E(t('Recruitment'))}</div><h1>${E(t('Recruitment is locked until renewal'))}</h1><p>${E(t('Please renew your organization subscription to use recruitment.'))}</p><a class="btn btn-primary" href="./subscription-management.html">${E(t('Renew subscription'))}</a></div>`;return false;}
 async function load(){const token=++loadId;root.setAttribute('aria-busy','true');try{if(!(await organizationSubscriptionReady()))return;records=view==='overview'?[]:await S.list(view,{current:!archive});if (role === 'Organization' && view === 'offers') {
  const [apps, interviews] = await Promise.all([S.list('applications'), S.list('interviews')]);
  const pending = new Map(apps.filter(a => a.decision === 'pending').map(a => [a.id, a]));
  const issued = new Set(records.filter(offer => !['declined', 'withdrawn'].includes(offer.status)).map(offer => offer.applicationId));
  const decisions = interviews.filter(i => i.status === 'ended' && i.completedAt && !i.outcome && pending.has(i.applicationId))
    .map(i => ({ ...i, title: pending.get(i.applicationId).title, status: 'Decision needed', queueAction: 'outcome' }));
  const ready = apps.filter(a => a.decision === 'proceed-to-offer' && !issued.has(a.id) &&
    interviews.some(i => i.applicationId === a.id && i.status === 'ended' && i.outcome === 'accepted'))
    .map(a => ({ ...a, status: 'Ready to issue offer', queueAction: 'offer' }));
  records = [...decisions, ...ready, ...records];
 }
 if(view==='vacancies'&&role==='User'){try{applicationByVacancy=new Map((await S.list('applications',{current:false})).map(a=>[a.vacancyId,a]));}catch(_){applicationByVacancy=new Map();}}else applicationByVacancy=new Map();if(role==='Organization'&&(view==='exams'||view==='applications')){
  const [apps,interviews,exams]=await Promise.all([
    view==='applications'?Promise.resolve(records):S.list('applications',{current:false}),
    S.list('interviews',{current:false}),
    view==='exams'?Promise.resolve(records):S.list('exams',{current:false})
  ]);
  relatedApps=new Map(apps.map(a=>[a.id,a]));relatedInterviews=new Map();relatedExams=new Map();
  for(const interview of interviews){const list=relatedInterviews.get(interview.applicationId)||[];list.push(interview);relatedInterviews.set(interview.applicationId,list);}
  for(const exam of exams){const list=relatedExams.get(exam.applicationId)||[];list.push(exam);relatedExams.set(exam.applicationId,list);}
 }else{relatedApps=new Map();relatedInterviews=new Map();relatedExams=new Map();}
 if(role==='Organization'&&view==='applications')vacancyOptions=await S.list('vacancies',{current:false});
 const stats=isPublic?{}:await S.stats();if(token!==loadId)return;render(stats);if(dialog?.dataset.recordId){const updated=records.find(x=>x.id===dialog.dataset.recordId);if(updated&&updated.revision!==dialog.dataset.revision){if(role==='User'&&view==='exams'&&updated.status==='in-progress'&&dialog.querySelector('#examTimer'))dialog.dataset.revision=updated.revision;else await details(updated);}}}catch(err){if(token===loadId){root.innerHTML=`<div class="recruitment-panel"><h1>${E(t('Recruitment'))}</h1><p role="alert">${E(err.message)}</p><a href="../../visitor/html/home.html">Wusool</a></div>`;}}finally{if(token===loadId)root.setAttribute('aria-busy','false');}}
 function viewMetrics(stats){
  const state=(record)=>record.status||record.decision;
  const count=(...values)=>records.filter(record=>values.includes(state(record))).length;
  const cards={
   vacancies:[['briefcase',records.length,'Total vacancies'],['hourglass-split',stats.published,'Published vacancies'],['people',stats.applications,'Total applications'],['check2-circle',stats.starts,'Confirmed employment starts']],
   applications:[['file-earmark-person',records.length,'Total applications'],['hourglass-split',stats.pending,'Pending decisions'],['check2-circle',count('accepted'),'Accepted applications'],['person-check',stats.starts,'Confirmed employment starts']],
   exams:[['journal-text',records.length,'Total assessments'],['clock-history',count('under-review'),'Assessment pending review'],['patch-check',count('reviewed','passed'),'Reviewed assessments'],['hourglass-split',count('pending','sent','in-progress'),'Pending']],
   interviews:[['calendar2-event',records.length,'Total interviews'],['calendar-check',stats.upcoming,'Upcoming interviews'],['clock-history',stats.confirmations,'Pending confirmations'],['check2-circle',count('ended'),'Completed interviews']],
   offers:[['award',records.filter(record=>!record.queueAction).length,'Total offers'],['envelope-paper',stats.offersAwaiting,'Offers awaiting response'],['patch-check',count('accepted'),'Accepted offers'],['person-check',stats.starts,'Confirmed employment starts']]
  };
  const metrics=cards[view];
  return metrics?'<section class="recruitment-stats recruit-reference-metrics" aria-label="'+E(t('Recruitment'))+'">'+metrics.map(args=>metric(...args)).join('')+'</section>':'';
 }
 function render(stats){
  const titles={overview:'Overview',vacancies:role==='User'?'Explore jobs':'Vacancies',applications:role==='User'?'My applications':'Applications center',exams:role==='User'?'My assessments':'Assessments center',interviews:role==='User'?'My interviews':'Interviews center',offers:role==='User'?'My offers':'Offers center'};
  if(role==='Organization')Object.assign(titles,{applications:'Applications',exams:'Exams',interviews:'Interviews',offers:'Offers'});
  const toolbarTitle=document.querySelector('.organization-topbar .topbar-title span');
  if(toolbarTitle&&role==='Organization')toolbarTitle.textContent=t(titles[view]);
  const intro=role==='Organization'?'Manage vacancies, assessments, interviews and offers in one place.':role==='User'?'Discover opportunities, complete assessments, and track every application.':role==='Admin'?'Review applications and recruitment activity.':'Explore opportunities open to applicants.';
  const statsHtml=view==='overview'?`<section aria-labelledby="recruitOverviewTitle" class="recruit-v2-section"><div class="recruit-v2-section-heading"><div><div class="recruit-v2-eyebrow">WUSOOL ANALYTICS</div><h2 id="recruitOverviewTitle">${E(t('Everything at a glance'))}</h2></div></div><div class="recruitment-stats">${Object.entries({published:['briefcase','Published vacancies'],pending:['hourglass-split','Awaiting organization decision'],upcoming:['calendar-check','Upcoming interviews'],confirmations:['clock-history','Pending confirmations'],offers:['envelope-paper','Offers awaiting response'],starts:['check2-circle','Confirmed employment starts']}).map(([k,[icon,n]])=>metric(icon,k==='offers'&&role==='Organization'?stats.offersAwaiting:stats[k],n)).join('')}</div><div class="recruit-v2-guide"><div><div class="recruit-v2-eyebrow">RECRUITMENT FLOW</div><h3>${E(t('Your hiring journey'))}</h3><p>${E(t('Complete your hiring milestones'))}</p></div><div class="recruit-v2-flow">${[['file-earmark-check','Application submitted'],['journal-text','Assessment'],['calendar-check','Interview'],['patch-check','Final decision']].map(([icon,label],i)=>`<div class="recruit-v2-flow-step">${cardIcon(icon)}<strong>${E(t(label))}</strong><small>${String(i+1).padStart(2,'0')}</small></div>`).join('')}</div></div></section>`:'';
  const toolsHtml=view!=='overview'?`<div class="recruitment-tools recruit-v2-tools"><label><span class="recruit-v2-field-label">${E(t('Search'))}</span><div class="recruit-v2-search"><i class="bi bi-search" aria-hidden="true"></i><input class="form-control" id="recruitmentSearch" value="${E(search)}" type="search" placeholder="${E(t('Search positions and candidates'))}"></div></label><label><span class="recruit-v2-field-label">${E(t('Status'))}</span><select class="form-select" id="recruitmentFilter"><option value="">${E(t('All'))}</option>${[...new Set(records.map(x=>x.status||x.decision).filter(Boolean))].map(s=>`<option value="${E(s)}" ${s===status?'selected':''}>${E(t(s))}</option>`).join('')}</select></label>${role==='Organization'&&view==='vacancies'?B('Create vacancy','create'):''}${role==='User'&&view==='applications'?B(archive?'Current':'Archive','archive'):''}</div><div class="recruit-v2-list" id="recruitmentRows"></div>${view==='applications'?`<div class="recruitment-note">${E(t('Rejected applications remain current for 48 hours then move to archive'))}</div>`:''}`:'';
  root.innerHTML=`<section class="recruit-v2-hero"><div class="recruit-v2-hero-copy"><span class="recruit-v2-hero-kicker"><i class="bi bi-stars" aria-hidden="true"></i> WUSOOL / ${E(t('Career center'))}</span><h1>${E(t(titles[view]))}</h1><p>${E(t(intro))}</p><div class="recruit-v2-hero-small"><span><i class="bi bi-shield-check" aria-hidden="true"></i> ${E(t('Recruitment'))}</span><span><i class="bi bi-diagram-3" aria-hidden="true"></i> ${E(t('Application pipeline'))}</span></div></div><div class="recruit-v2-hero-art" aria-hidden="true"><div class="recruit-v2-orbit orbit-outer"></div><div class="recruit-v2-orbit orbit-inner"></div><div class="recruit-v2-art-center"><i class="bi bi-briefcase-fill"></i></div><span class="recruit-v2-float-icon first"><i class="bi bi-patch-check-fill"></i></span><span class="recruit-v2-float-icon second"><i class="bi bi-file-earmark-check-fill"></i></span><span class="recruit-v2-float-icon third"><i class="bi bi-mortarboard-fill"></i></span></div></section><nav class="recruitment-nav" aria-label="${E(t('Recruitment'))}">${(isPublic?['vacancies']:views).map(v=>`<a href="?view=${v}" data-view="${v}" ${view===v?'aria-current="page"':''}><i class="bi bi-${icons[v]}" aria-hidden="true"></i><span>${E(t(v[0].toUpperCase()+v.slice(1)))}</span></a>`).join('')}</nav><p id="recruitmentStatus" class="recruitment-status" role="status" aria-live="polite"></p>${statsHtml}${role==='Organization'?viewMetrics(stats):''}${toolsHtml}${WusoolServices.mode==='local'?`<p class="recruit-v2-dev-note">${E(t('Local development records; no server operation is implied'))}</p>`:''}`;
  if(view!=='overview'){const sortLabel=document.createElement('label');sortLabel.textContent=t('Sort by');const sortSelect=document.createElement('select');sortSelect.className='form-select';const options=[['default','Default'],['newest','Newest first'],['oldest','Oldest first'],['name','Name'],['status','Status']];if(['exams','interviews'].includes(view))options.push(['upcoming','Upcoming first']);for(const [value,title] of options)sortSelect.add(new Option(t(title),value));sortSelect.value=options.some(o=>o[0]===sortOrder)?sortOrder:'default';sortLabel.append(sortSelect);const tools=root.querySelector('.recruitment-tools');const primary=tools.querySelector('[data-action="create"]');tools.insertBefore(sortLabel,primary);
  if(role==='Organization'&&view==='applications'&&vacancyOptions.length){
   const label=document.createElement('label');label.textContent=t('Vacancy filter');
   const select=document.createElement('select');select.className='form-select';
   select.append(new Option(t('All vacancies'),''),...vacancyOptions.map(v=>new Option(v.title,v.id)));
   select.value=vacancyFilter;label.append(select);tools.insertBefore(label,sortLabel);
   select.onchange=()=>{vacancyFilter=select.value;const url=new URL(location.href);if(vacancyFilter)url.searchParams.set('vacancy',vacancyFilter);else url.searchParams.delete('vacancy');history.replaceState(null,'',url);page=1;renderRows();};
  }
  sortSelect.onchange=()=>{sortOrder=sortSelect.value;page=1;renderRows();};renderRows();root.querySelector('#recruitmentSearch').addEventListener('input',e=>{search=e.target.value;page=1;renderRows();});root.querySelector('#recruitmentFilter').addEventListener('change',e=>{status=e.target.value;page=1;renderRows();});}
}

 function organizationTable(target, filtered, pageSize, count) {
  const labels = {
   vacancies: ['Title', 'Branch', 'Positions', 'Closing date'],
   applications: ['Application', 'Candidate', 'Assessment', 'Date'],
   exams: ['Assessment', 'Duration', 'Score', 'Date'],
   interviews: ['Interview', 'Responsible interviewer', 'Mode', 'Date'],
   offers: ['Offer', 'Candidate', 'Employment status', 'Date']
  };
  const ar = document.documentElement.lang === 'ar';
  const actionsLabel = ar ? 'الإجراءات' : 'Actions';
  const resultsLabel = ar ? 'صفحات النتائج' : 'Result pages';
  const sectionTitle = t(view[0].toUpperCase() + view.slice(1));
  const first = (page - 1) * pageSize;
  const last = Math.min(first + pageSize, filtered.length);
  const rows = filtered.slice(first, last).map(x => {
   const state = x.status || x.decision || 'pending';
   const candidate = [x.snapshot?.firstName, x.snapshot?.lastName].filter(Boolean).join(' ');
   const score = x.score == null ? '—' : `${x.score} / ${x.maxScore ?? 100}`;
   const cells = {
    vacancies: [x.branchSnapshot?.city || x.branchSnapshot?.name, `${x.registeredCount ?? '—'} / ${x.positions ?? '—'}`, x.closingDate],
    applications: [candidate, x.examStatus && enumText(x.examStatus), date(x.createdAt)],
    exams: [x.durationMinutes == null ? '—' : `${x.durationMinutes} ${t('Minutes')}`, score, date(x.startAt || x.createdAt)],
    interviews: [x.interviewerName, x.mode && enumText(x.mode), date(x.startAt)],
    offers: [candidate, x.employmentStatus && enumText(x.employmentStatus), date(x.issuedAt || x.createdAt || x.completedAt)]
   };
   let actions = B('Open details', 'details', x.id);
   if (x.queueAction) actions = B(x.queueAction === 'outcome' ? 'Record outcome' : 'Issue offer', x.queueAction, x.id);
   if (view === 'vacancies') {
    actions += `<a class="btn recruit-reference-applications" data-vacancy-applications="${E(x.id)}" href="?view=applications&vacancy=${encodeURIComponent(x.id)}">${E(t('View applications'))}</a>`;
    if (state === 'published') actions += B('Close vacancy', 'closed', x.id);
    if (['draft', 'rejected'].includes(state)) actions += B('Edit', 'edit', x.id) + B('Review', 'review', x.id);
   }
   if (view === 'applications') actions += B('View application journey', 'track-app', x.id) + candidateNextAction(x);
   if (view === 'exams' && latestRelatedExam(x.applicationId)?.id === x.id) actions += candidateNextAction(relatedApps.get(x.applicationId));
   return `<tr><th scope="row">${E(x.title || t(labels[view][0]))}</th>${cells[view].map(value => `<td>${E(value || '—')}</td>`).join('')}<td>${pill(state)}</td><td><div class="recruit-table-actions">${actions}</div></td></tr>`;
  }).join('');
  const pageButton = (number, label, disabled = false) => `<button type="button" data-page="${number}" ${disabled ? 'disabled' : ''} ${label === number && number === page ? 'aria-current="page"' : ''}>${E(label)}</button>`;
  const visiblePages = [...new Set([1, page - 1, page, page + 1, count])]
   .filter(number => number >= 1 && number <= count).sort((a, b) => a - b);
  const numbers = visiblePages.map((number, index) =>
   (number - visiblePages[index - 1] > 1 ? '<span aria-hidden="true">…</span>' : '') + pageButton(number, number)
  ).join('');
  const range = ar ? `عرض ${filtered.length ? first + 1 : 0}–${last} من ${filtered.length}` : `Showing ${filtered.length ? first + 1 : 0}–${last} of ${filtered.length}`;
  target.innerHTML = `<section class="recruit-table-panel" aria-labelledby="recruit-table-title">
   <h2 id="recruit-table-title">${E(sectionTitle)}</h2>
   <div class="recruit-table-scroll" role="region" aria-labelledby="recruit-table-title" tabindex="0"><table class="recruit-data-table" aria-labelledby="recruit-table-title">
    <thead><tr>${[...labels[view].map(t), t('Status'), actionsLabel].map(title => `<th scope="col">${E(title)}</th>`).join('')}</tr></thead>
    <tbody>${rows || `<tr><td colspan="6">${E(t(search || status || vacancyFilter ? 'No matching results' : 'No records yet'))}</td></tr>`}</tbody>
   </table></div>
   <div class="recruit-table-footer"><span role="status">${E(range)}</span><nav class="recruit-table-pages" aria-label="${E(resultsLabel)}">
    ${pageButton(page - 1, t('Previous'), page === 1)}${numbers}${pageButton(page + 1, t('Next'), page === count)}
   </nav></div>
  </section>`;
  target.querySelector('.recruit-table-pages').addEventListener('click', event => {
   const button = event.target.closest('button[data-page]');
   if (!button || button.disabled || Number(button.dataset.page) === page) return;
   page = Number(button.dataset.page);
   renderRows();
   target.querySelector('[aria-current="page"]')?.focus();
  });
 }

 function renderRows(){
 let filtered=records.filter(x=>(view!=='applications'||!vacancyFilter||x.vacancyId===vacancyFilter)&&(!status||(x.status||x.decision)===status)&&[x.title,x.organizationName,x.snapshot?.firstName,x.snapshot?.lastName,x.interviewerName,x.candidateMessage].some(v=>String(v||'').toLowerCase().includes(search.toLowerCase()))).filter(x=>!(archive&&role==='User'&&view==='applications')||!P.current(x));
 const order=sortOrder==='default'?(['exams','interviews'].includes(view)?'upcoming':'newest'):sortOrder;const rules=order==='upcoming'?[{field:'startAt',type:'date'}]:order==='name'?[{field:'title'}]:order==='status'?[{field:'status'},{field:'decision'}]:[{field:'createdAt',type:'date',direction:order==='newest'?'desc':'asc'}];filtered=WusoolSort.stable(filtered,rules,document.documentElement.lang);const pageSize=role==='Organization'?9:8,count=Math.max(1,Math.ceil(filtered.length/pageSize));page=Math.min(page,count);
 const target=document.getElementById('recruitmentRows');if(!target)return;
 if (role === 'Organization') {
  organizationTable(target, filtered, pageSize, count);
  return;
 }
 const item=x=>{
  if(x.queueAction)return `<article class="recruit-v2-item">
    <div class="recruit-v2-item-header">${cardIcon('award')}<div class="recruit-v2-item-heading"><h3>${E(x.title||t('Application'))}</h3><p>${E(t('Offers'))}</p></div><div class="recruit-v2-state">${pill(x.status)}</div></div>
    <div class="recruit-v2-item-footer"><span class="recruit-v2-footer-sub">${E(t('Current stage'))}: ${E(enumText(x.status))}</span><div class="recruit-v2-footer-actions">${B(x.queueAction==='outcome'?'Record outcome':'Issue offer',x.queueAction,x.id)}</div></div>
  </article>`;
  const state=x.status||x.decision||'pending',subtitle=x.organizationName||[x.snapshot?.firstName,x.snapshot?.lastName].filter(Boolean).join(' ')||x.interviewerName||'',stamp=x.startAt?date(x.startAt):x.closingDate||date(x.createdAt),icon=icons[view]||'briefcase';
  const description=view==='vacancies'?`<div class="recruit-v2-meta"><span><i class="bi bi-geo-alt"></i> ${E(x.branchSnapshot?.city||x.branchSnapshot?.name||t('Location'))}</span><span><i class="bi bi-people"></i> ${E(x.registeredCount??'—')} / ${E(x.positions??'-')} ${E(document.documentElement.lang==='ar'?'مسجّل':'registered')} · ${E(x.remainingSeats??'—')} ${E(document.documentElement.lang==='ar'?'مقاعد متبقية':'seats remaining')}</span><span><i class="bi bi-clock"></i> ${E(stamp)}</span></div>`:view==='exams'?`<div class="recruit-v2-meta"><span><i class="bi bi-stopwatch"></i> ${E(x.durationMinutes??'-')} ${E(t('Minutes'))}</span><span><i class="bi bi-list-check"></i> ${E(x.questionCount||x.questions?.length||0)} ${E(t('Questions'))}</span><span><i class="bi bi-bullseye"></i> ${E(x.passScore??'-')} / ${E(x.maxScore||100)} ${E(t('Passing mark'))}</span></div>`:view==='interviews'?`<div class="recruit-v2-meta"><span><i class="bi bi-calendar-event"></i> ${E(date(x.startAt))}</span><span><i class="bi bi-camera-video"></i> ${E(t(x.mode||''))}</span></div>`:`<div class="recruit-v2-meta"><span><i class="bi bi-calendar3"></i> ${E(stamp)}</span>${x.employmentStatus?`<span>${E(t(x.employmentStatus))}</span>`:''}</div>`;
  const briefProgress=view==='applications'?`<div class="recruit-v2-card-progress"><div class="recruit-v2-card-progress-line"><span>${E(t('Application submitted'))}</span><span>${E(t(x.decision==='rejected'?'Rejected':x.decision==='accepted'?'Accepted':x.examStatus==='reviewed'?'Assessment':x.examStatus==='under-review'?'Exam awaiting review':'Pending'))}</span></div><div class="recruit-v2-track-mini"><span class="filled"></span><span class="${x.examStatus?'filled':''}"></span><span class="${x.decision==='accepted'||x.decision==='proceed-to-offer'?'filled':''}"></span><span class="${['rejected','accepted'].includes(x.decision)?'filled':''}"></span></div></div>`:'';
  const score=view==='exams'&&x.score!=null?`<span class="recruit-v2-score-mini">${E(x.score)} / ${E(x.maxScore||100)}</span>`:'';
  const vacancyCommands=role==='Organization'&&view==='vacancies'
   ? state==='published'?B('Close vacancy','closed',x.id)
    : ['draft','rejected'].includes(state)?B('Edit','edit',x.id)+B('Review','review',x.id):''
   : '';
  const vacancyMenu=vacancyCommands?`<details class="recruit-reference-more"><summary aria-label="${E(t('More vacancy actions'))}"><i class="bi bi-three-dots" aria-hidden="true"></i></summary><div>${vacancyCommands}</div></details>`:'';
  return `<article class="recruit-v2-item"><div class="recruit-v2-item-header">${cardIcon(icon)}<div class="recruit-v2-item-heading"><h3>${E(x.title||t(view[0].toUpperCase()+view.slice(1)))}</h3><p>${E(subtitle||t('Recruitment'))}</p></div><div class="recruit-v2-state">${pill(state)}${score}</div></div>${description}${briefProgress}<div class="recruit-v2-item-footer"><span class="recruit-v2-footer-sub"><i class="bi bi-arrow-up-right-circle" aria-hidden="true"></i> ${E(t('Current stage'))}: ${E(enumText(state))}</span><div class="recruit-v2-footer-actions">${B('Open details','details',x.id)}${view==='vacancies'&&role==='Organization'?'<a class="btn recruit-reference-applications" data-vacancy-applications="'+E(x.id)+'" href="?view=applications&vacancy='+encodeURIComponent(x.id)+'"><i class="bi bi-people" aria-hidden="true"></i> '+E(t('View applications'))+'</a>':''}${view==='vacancies'&&role==='User'&&x.status==='published'?(applicationByVacancy.has(x.id)?B('Track application','track-existing-app',applicationByVacancy.get(x.id).id):B('Apply','apply',x.id)):''}${view==='applications'?B('View application journey','track-app',x.id):''}${role==='Organization'&&view==='applications'?candidateNextAction(x):''}${role==='Organization'&&view==='exams'&&latestRelatedExam(x.applicationId)?.id===x.id?candidateNextAction(relatedApps.get(x.applicationId)):''}${vacancyMenu}</div></div></article>`;
 };
 target.innerHTML=filtered.length?`<div class="recruit-v2-list-title"><div><span class="recruit-v2-eyebrow">${E(t('Recruitment'))}</span><h2>${E(t(view[0].toUpperCase()+view.slice(1)))}</h2></div><span class="recruit-v2-count">${filtered.length}</span></div><div class="recruit-v2-item-grid">${filtered.slice((page-1)*pageSize,page*pageSize).map(item).join('')}</div><div class="recruitment-pagination">${B('Previous','previous',null,page===1?'disabled':'')}<span>${page} / ${count} · ${filtered.length}</span>${B('Next','next',null,page===count?'disabled':'')}</div>`:`<div class="recruitment-empty"><span class="recruit-v2-icon large"><i class="bi bi-search"></i></span><h2>${E(t(search||status?'No matching results':'No records yet'))}</h2><p>${E(t(search||status?'Clear filters to see more records.':'Complete your hiring milestones'))}</p></div>`;
}

  const vacancyTemplates = {
    description: [
      ['Operations support', 'Support daily operations, coordinate priorities, and document progress with the team.', 'دعم العمليات اليومية', 'دعم العمليات اليومية وتنسيق الأولويات وتوثيق التقدم مع الفريق.'],
      ['Customer service', 'Assist customers, answer inquiries, and follow up until requests are resolved.', 'خدمة العملاء', 'مساعدة العملاء والرد على الاستفسارات ومتابعة الطلبات حتى حلها.'],
      ['Technical role', 'Contribute to technical projects, troubleshoot issues, and document solutions.', 'وظيفة تقنية', 'المساهمة في المشاريع التقنية ومعالجة المشكلات وتوثيق الحلول.'],
    ],
    responsibilities: [
      ['Team coordination', 'Coordinate tasks with the team and communicate progress and blockers.', 'التنسيق مع الفريق', 'تنسيق المهام مع الفريق وإبلاغه بالتقدم والعوائق.'],
      ['Documentation', 'Keep records current and prepare regular progress reports.', 'التوثيق والتقارير', 'تحديث السجلات وإعداد تقارير دورية عن التقدم.'],
      ['Customer requests', 'Respond to requests, record outcomes, and escalate unresolved issues.', 'طلبات العملاء', 'الرد على الطلبات وتوثيق النتائج وتصعيد المشكلات غير المحلولة.'],
    ],
    qualifications: [
      ['Relevant degree or equivalent', 'A relevant degree or equivalent practical experience.', 'شهادة ذات صلة أو ما يعادلها', 'شهادة في مجال ذي صلة أو خبرة عملية معادلة.'],
      ['Entry level', 'Open to recent graduates and candidates with relevant training.', 'مستوى مبتدئ', 'متاح لحديثي التخرج والمرشحين الحاصلين على تدريب ذي صلة.'],
      ['Relevant experience', 'Practical experience in a similar role with examples of completed work.', 'خبرة ذات صلة', 'خبرة عملية في دور مشابه مع أمثلة على أعمال منجزة.'],
    ],
    skills: [
      ['Communication and teamwork', 'Clear communication, teamwork, and time management.', 'التواصل والعمل الجماعي', 'التواصل الواضح والعمل الجماعي وإدارة الوقت.'],
      ['Problem solving', 'Problem solving, attention to detail, and prioritization.', 'حل المشكلات', 'حل المشكلات والانتباه للتفاصيل وترتيب الأولويات.'],
      ['Digital tools', 'Comfort with digital collaboration and office productivity tools.', 'الأدوات الرقمية', 'القدرة على استخدام أدوات التعاون الرقمي والإنتاجية المكتبية.'],
    ],
    accommodations: [
      ['Accessible interview', 'Accessible interview arrangements are available on request.', 'مقابلة مهيأة', 'يمكن طلب ترتيبات مهيأة لإجراء المقابلة.'],
      ['Flexible interview format', 'Candidates may request an alternative interview format.', 'مرونة في طريقة المقابلة', 'يمكن للمرشحين طلب طريقة بديلة لإجراء المقابلة.'],
    ],
  };
  function vacancyArea(name, key, value = "", required = false) {
    const arabic = document.documentElement.lang.startsWith("ar");
    const options = vacancyTemplates[key].map(([enLabel, enText, arLabel, arText]) =>
      `<option value="${E(arabic ? arText : enText)}">${E(arabic ? arLabel : enLabel)}</option>`
    ).join("");
    return `<div class="vacancy-template-field">
      <label for="vacancy-${key}">${E(t(name))}</label>
      <select data-vacancy-template="${key}" aria-label="${E((arabic ? "قالب " : "Template for ") + t(name))}">
        <option value="">${arabic ? "اختر قالبًا" : "Choose a template"}</option>${options}
      </select>
      <textarea id="vacancy-${key}" name="${key}" rows="2"${required ? " required" : ""}>${E(value ?? "")}</textarea>
    </div>`;
  }
  function vacancyPositions(value = 1) {
    const current = Number(value) || 1;
    const common = Array.from({ length: 20 }, (_, index) => index + 1);
    const options = common.includes(current) ? common : [...common, current].sort((a, b) => a - b);
    const arabic = document.documentElement.lang.startsWith("ar");
    return `<div class="vacancy-template-field">
      <label for="vacancy-positions">${E(t("Positions"))}</label>
      <select id="vacancy-positions" data-vacancy-positions>
        ${options.map(number => `<option value="${number}"${number === current ? " selected" : ""}>${number}</option>`).join("")}
        <option value="">${arabic ? "عدد آخر" : "Other number"}</option>
      </select>
      <input type="number" name="positions" min="1" max="10000" value="${current}" required hidden aria-label="${E(t("Positions"))}">
    </div>`;
  }
  function bindVacancyTemplates(form) {
    const positions = form.elements.namedItem("positions");
    const positionList = form.querySelector("[data-vacancy-positions]");
    positionList.addEventListener("change", () => {
      positions.hidden = Boolean(positionList.value);
      if (positionList.value) positions.value = positionList.value;
      else positions.focus();
    });
    form.querySelectorAll("[data-vacancy-template]").forEach(choice => {
      choice.addEventListener("change", () => {
        if (!choice.value) return;
        const field = form.elements.namedItem(choice.dataset.vacancyTemplate);
        const lines = field.value.trimEnd().split("\n");
        if (!lines.includes(choice.value)) field.value = [...lines.filter(Boolean), choice.value].join("\n");
        choice.selectedIndex = 0;
      });
    });
  }

  async function vacancyForm(v={}){const branches=(await WusoolServices.getBranches()).filter(b=>b.organizationId===account.id&&!b.isDeleted);modal(v.id?'Edit':'Create vacancy',`<form class="recruitment-form vacancy-template-form">${label('Title','title','text',v.title,true,true)}${vacancyArea('Description','description',v.description,true)}${vacancyArea('Responsibilities','responsibilities',v.responsibilities)}${vacancyArea('Qualifications','qualifications',v.qualifications,true)}${vacancyArea('Skills','skills',v.skills)}${vacancyPositions(v.positions)}${select('Employment type','employmentType',['full-time','part-time','contract','internship'].map(x=>[x,x]),v.employmentType)}${select('Work arrangement','workArrangement',['onsite','remote','hybrid'].map(x=>[x,x]),v.workArrangement)}${select('Branch','branchId',[['','Optional branch'],...branches.map(b=>[b.id,b.name||b.branchName])],v.branchId)}${label('Closing date','closingDate','date',v.closingDate,true)}${vacancyArea('Accommodations','accommodations',v.accommodations)}<fieldset class="wide"><legend class="h6">${E(t('Custom questions'))}</legend><div id="recruitmentQuestions"></div>${B('Add question','add-question')}</fieldset><div class="wide"><button type="submit" class="btn btn-primary">${E(t('Save'))}</button></div></form>`,async(fd,form)=>{const input=Object.fromEntries(fd);input.questions=[...form.querySelectorAll('.recruitment-question')].map(row=>({label:row.querySelector('input[type=text]').value,required:row.querySelector('[type=checkbox]').checked}));await S.saveVacancy({...input,id:v.id,revision:v.revision});});bindVacancyTemplates(dialog.querySelector("form"));const add=q=>{const row=document.createElement('div');row.className='recruitment-question recruitment-tools';row.innerHTML=`<label>${E(t('Question label'))}<input type="text" value="${E(q?.label||'')}" required></label><label><input type="checkbox" ${q?.required?'checked':''}> ${E(t('Required'))}</label><button type="button" class="btn btn-outline-danger">${E(t('Remove'))}</button>`;row.querySelector('button').onclick=()=>row.remove();dialog.querySelector('#recruitmentQuestions').append(row);};(v.questions||[]).forEach(add);dialog.querySelector('[data-action=add-question]').onclick=()=>add();}
 async function applyForm(v){if(role!=='User'){location.href='../../visitor/html/login.html';return;}const profile=await S.profile();modal('Application preview',`<form class="recruitment-form"><p class="wide recruitment-note">${E(t('Review information shared with this organization'))} · ${E(v.organizationName)}<br>${E(t('No national ID or private profile notes are shared'))}</p><div class="wide recruitment-preview">${profileHTML(profile)}</div>${!(profile.cvDocument?.id&&profile.cvDocument?.uploaded===true)?`<p class="wide">${E(t('No uploaded CV reference; filename is not proof of upload'))}</p>`:''}${!profile.emailAddress?label('Email','emailAddress','email','',true):''}${!profile.phoneNumber?label('Phone','phoneNumber','tel','',true):''}${v.questions.map(q=>area(q.label,'q:'+q.id,'',q.required)).join('')}<a href="../../user/html/user-profile.html" class="wide">${E(t('Profile & CV'))}</a><label class="wide"><input type="checkbox" name="consent" required> ${E(t('I agree to share this snapshot, CV reference and answers'))}</label><div class="wide"><button class="btn btn-primary" type="submit">${E(t('Submit'))}</button></div></form>`,fd=>S.apply(v.id,{consent:fd.has('consent'),profileFingerprint:JSON.stringify(profile),missing:{emailAddress:fd.get('emailAddress'),phoneNumber:fd.get('phoneNumber')},answers:Object.fromEntries(v.questions.map(q=>[q.id,fd.get('q:'+q.id)]))}));}
 async function examForm(app){modal('Create exam',`<form class="recruitment-form recruitment-exam-builder"><div class="wide recruit-v2-builder-head"><span class="recruit-v2-eyebrow">WUSOOL / ${E(t('Assessment center'))}</span><h3>${E(t('Assessment settings'))}</h3><p>${E(app.title||'')}</p></div>${label('Exam opens','startAt','datetime-local','',true)}${label('Exam deadline','deadlineAt','datetime-local','',true)}${label('Duration minutes','durationMinutes','number',30,true)}${label('Total score','maxScore','number',100,true)}${label('Passing score','passScore','number',70,true)}<fieldset class="wide"><legend class="h6">${E(t('Question bank'))}</legend><p class="recruit-v2-muted">${E(t('Add each question with its options and correct answer.'))}</p><div id="examQuestions"></div>${B('Add exam question','add-exam-question')}</fieldset><div class="wide"><button type="submit" class="btn btn-primary">${E(t('Send exam'))}</button></div></form>`,async(fd,form)=>{const questions=[...form.querySelectorAll('.exam-question')].map(row=>({type:row.querySelector('[name=type]').value,text:row.querySelector('[name=text]').value,points:row.querySelector('[name=points]').value,options:row.querySelector('[name=options]').value.split('\n'),correct:row.querySelector('[name=correct]').value}));await S.createExam({applicationId:app.id,startAt:new Date(String(fd.get('startAt'))+':00+03:00').toISOString(),deadlineAt:new Date(String(fd.get('deadlineAt'))+':00+03:00').toISOString(),durationMinutes:Number(fd.get('durationMinutes')),maxScore:Number(fd.get('maxScore')),passScore:Number(fd.get('passScore')),questions});});const add=()=>{const row=document.createElement('div');row.className='exam-question recruitment-card';row.innerHTML=`<div class="recruitment-tools"><label>${E(t('Question type'))}<select name="type"><option value="multiple-choice">${E(t('Multiple choice'))}</option><option value="true-false">${E(t('True / False'))}</option></select></label><label>${E(t('Points'))}<input name="points" type="number" min="1" value="1"></label></div><label class="wide">${E(t('Question label'))}<input name="text" required></label><label class="wide">${E(t('Options'))}<textarea name="options" placeholder="Option 1\nOption 2" required></textarea></label><label class="wide">${E(t('Correct answer'))}<input name="correct" required></label><button type="button" class="btn btn-outline-danger">${E(t('Remove'))}</button>`;const type=row.querySelector('[name=type]'),opts=row.querySelector('[name=options]'),correct=row.querySelector('[name=correct]');type.onchange=()=>{if(type.value==='true-false'){opts.value='True\nFalse';correct.value='True';opts.readOnly=true;}else opts.readOnly=false;};row.querySelector('button').onclick=()=>row.remove();dialog.querySelector('#examQuestions').append(row);};add();dialog.querySelector('[data-action=add-exam-question]').onclick=()=>add();}
 function examDetails(x){
 const max=Math.max(1,Number(x.maxScore)||100),pass=Number(x.passScore)||Math.ceil(max/2),questionCount=x.questionCount||x.questions?.length||0,scoreVisible=role!=='User'||x.score!=null;
 let html=`<div class="recruit-v2-exam-overview"><div class="recruit-v2-eyebrow">WUSOOL / ${E(t('Assessment center'))}</div><h3>${E(x.title||t('Exam'))}</h3><div class="recruit-v2-exam-badges">${pill(x.status)}<span><i class="bi bi-stopwatch"></i> ${E(x.durationMinutes)} ${E(t('Minutes'))}</span><span><i class="bi bi-list-check"></i> ${E(questionCount)} ${E(t('Questions'))}</span><span><i class="bi bi-bullseye"></i> ${E(pass)} / ${E(max)} ${E(t('Passing mark'))}</span></div><div class="recruit-v2-exam-dates"><span>${E(t('Exam opens'))}: <strong>${E(date(x.startAt))}</strong></span><span>${E(t('Exam deadline'))}: <strong>${E(date(x.deadlineAt))}</strong></span></div></div>`;
 if(x.status==='sent'&&role==='User')html+=`<div class="recruit-v2-exam-welcome"><div class="recruit-v2-welcome-icon"><i class="bi bi-journal-check"></i></div><h3>${E(t('Ready to begin?'))}</h3><p>${E(t('Your timer starts when you start the assessment.'))}</p><p>${E(t('Read every question carefully and submit before time expires.'))}</p><div class="recruit-v2-exam-welcome-action">${B('Start exam','start-exam',x.id,'id="examStartButton"')}</div></div>`;
 if(x.status==='in-progress'&&role==='User')html+=`<div class="recruit-v2-timer-strip"><span><i class="bi bi-clock-history"></i> <strong id="examTimer" data-exam="${E(x.id)}"></strong></span><small>${E(t('Auto-submit when time ends'))}</small></div>`;
 if(['under-review','reviewed','passed','failed'].includes(x.status)){
  if(scoreVisible&&x.score!=null){
   if(awaitingReview(x))html+=`<div class="recruit-v2-awaiting" role="status"><i class="bi bi-hourglass-split" aria-hidden="true"></i><div><strong>${E(t('Assessment pending review'))}</strong><p>${E(t('The assessment score is provisional until the organization reviews it.'))}</p></div></div>`;
   html+=resultVisual(x);
  }
  else html+=`<div class="recruit-v2-awaiting"><i class="bi bi-hourglass-split"></i><div><strong>${E(t('Result pending review'))}</strong><p>${E(t('Your assessment is submitted and awaiting the organization review.'))}</p></div></div>`;
 }
 if(role==='Organization'&&approvedPass(x))html+=examResultCTA(x);
 if((x.questions||[]).length){
  const taking=role==='User'&&x.status==='in-progress';
  html+=`<section class="recruit-v2-question-area"><div class="recruit-v2-question-top"><div><div class="recruit-v2-eyebrow">${E(t('Assessment'))}</div><h3>${E(t('Questions'))}</h3></div><span class="recruit-v2-question-counter" id="assessmentSlideCount" aria-live="polite">${E(t('Question'))} 1 ${E(t('of'))} ${x.questions.length}</span></div><form class="recruitment-exam-list" id="recruitV2Questions"><div class="recruitment-assessment-progress" role="status"><div><strong id="assessmentProgress">0 / ${x.questions.length}</strong><span>${E(t('Answered'))}</span></div><div class="recruitment-progress-track"><div id="assessmentProgressFill"></div></div></div>${x.questions.map((q,i)=>`<article class="recruitment-card recruit-v2-question" data-question-index="${i}" ${taking&&i!==0?'hidden':''}><div class="recruit-v2-question-number"><i class="bi bi-journal-text"></i> ${E(t('Question'))} ${i+1} <span>${E(q.points||1)} ${E(t('Points'))}</span></div><h4>${E(q.text)}</h4><p class="recruit-v2-muted">${E(t(q.type==='true-false'?'True / False':'Multiple choice'))}</p><div class="recruit-v2-options">${(q.options||[]).map((o,j)=>`<label class="recruit-v2-option"><input type="radio" name="q:${E(q.id)}" value="${E(o)}" ${x.answers?.[q.id]===o?'checked':''} ${taking?'':'disabled'}><span class="recruit-v2-option-letter">${String.fromCharCode(65+j)}</span><span>${E(o)}</span><i class="bi bi-check-circle-fill" aria-hidden="true"></i></label>`).join('')}</div></article>`).join('')}</form>${taking?`<div class="recruit-v2-question-controls"><div class="recruit-v2-question-navigation"><button type="button" id="recruitV2PrevQuestion" class="btn btn-outline-primary"><i class="bi bi-arrow-left" aria-hidden="true"></i> ${E(t('Previous question'))}</button><button type="button" id="recruitV2NextQuestion" class="btn btn-outline-primary">${E(t('Next question'))} <i class="bi bi-arrow-right" aria-hidden="true"></i></button></div>${B('Submit exam','submit-exam',x.id)}</div>`:''}</section>`;
 }
  if(['Organization','Admin'].includes(role)&&awaitingReview(x))html+=`<div class="recruitment-actions recruit-v3-cta-actions"><span role="status">${E(t('Review the submitted exam to unlock the interview stage when the passing mark is met.'))}</span>${B('Review exam','review-exam',x.id).replace('class="btn btn-outline-primary"','class="btn btn-primary recruit-v3-primary"')}</div>`;
 if(['Organization','Admin'].includes(role)&&x.score!=null)html+=`<div class="recruitment-actions">${B(x.revealScore?'Hide score from user':'Show score to user','toggle-score',x.id)}${B('View answers','view-answers',x.id)}</div>`;
 modal('Exam',html);
 if(role==='User'&&x.status==='in-progress'){setupAssessmentDraft(x);let index=0;const slides=[...dialog.querySelectorAll('.recruit-v2-question')],prev=dialog.querySelector('#recruitV2PrevQuestion'),next=dialog.querySelector('#recruitV2NextQuestion'),count=dialog.querySelector('#assessmentSlideCount');const show=n=>{index=Math.max(0,Math.min(n,slides.length-1));slides.forEach((slide,i)=>slide.hidden=i!==index);if(prev)prev.disabled=index===0;if(next)next.disabled=index===slides.length-1;if(count)count.textContent=t('Question')+' '+(index+1)+' '+t('of')+' '+slides.length;};prev?.addEventListener('click',()=>show(index-1));next?.addEventListener('click',()=>show(index+1));show(0);}
 dialog.dataset.recordId=x.id;dialog.dataset.revision=x.revision;dialog.addEventListener('click',handle);updateExamTimer();
}

  // Exam answers are restored from SQL-backed server state; no browser-storage draft copy.
 const assessmentSaves=new Map();
 function currentExam(exam){return records.find(x=>x.id===exam.id)||exam;}
 function queueAssessmentSave(exam,answers){
   const task=(assessmentSaves.get(exam.id)||Promise.resolve()).then(async()=>{
     const current=currentExam(exam),updated=await S.saveExamAnswers(exam.id,Math.max(current.revision,exam.revision),{answers});
     Object.assign(current,updated);Object.assign(exam,updated);
     if(dialog?.dataset.recordId===exam.id)dialog.dataset.revision=updated.revision;
   }).catch(error=>{const message=document.getElementById('recruitmentDialogError');if(message&&dialog?.dataset.recordId===exam.id)message.textContent=t(error.code==='EXAM_EXPIRED'?error.message:'Unable to save exam answers. Please retry before time ends.');});
   assessmentSaves.set(exam.id,task);return task;
 }
 function updateEmploymentEntry(){for(const button of document.querySelectorAll('[data-action="confirm-start"]')){const app=records.find(x=>x.id===button.dataset.id);button.disabled=!app||app.decision!=='accepted'||app.employmentStatus==='start-confirmed'||!app.employmentStartAt||Date.now()<Date.parse(app.employmentStartAt);}}
 function setupAssessmentDraft(exam){
   const form=dialog?.querySelector('.recruitment-exam-list');if(!form)return;
   const saved=exam.savedAnswers||{};
   for(const field of form.querySelectorAll('input[type=radio]')){if(!form.querySelector('input[name="'+CSS.escape(field.name)+'"]:checked')&&saved[field.name.slice(2)]===field.value)field.checked=true;}
   const progress=()=>{const count=form.querySelectorAll('input[type=radio]:checked').length,total=exam.questions.length;const label=form.querySelector('#assessmentProgress'),fill=form.querySelector('#assessmentProgressFill');if(label)label.textContent=count+' / '+total;if(fill)fill.style.width=(total?count/total*100:0)+'%';};
   form.addEventListener('change',()=>{const answers=Object.fromEntries([...form.querySelectorAll('input[type=radio]:checked')].map(i=>[i.name.slice(2),i.value]));queueAssessmentSave(exam,answers);progress();});progress();if(!exam.savedAnswers&&Object.keys(saved).length&&Date.now()<Math.min(Date.parse(exam.deadlineAt),Date.parse(exam.startedAt)+Number(exam.durationMinutes)*60000))queueAssessmentSave(exam,saved);
 }
	 async function trackingModal(app){
 const data=await S.trackApplication(app.id),steps=data.steps||[],done=steps.filter(s=>s.done).length,active=Math.max(0,steps.findIndex(s=>s.active));
 const L2=(en,ar)=>document.documentElement.lang==='ar'?ar:en,keyName={applied:['Submit application','تقديم الطلب'],exam:['Exam','الامتحان'],interview:['Interview','المقابلة'],decision:['Organization decision','قرار المؤسسة'],offer:['Job offer','عرض العمل'],start:['Start work','بدء العمل']},keyIcon={applied:'send-check',exam:'pencil-square',interview:'camera-video',decision:'building-check',offer:'award',start:'briefcase'},lastExam=(data.exams||[]).slice().sort((a,b)=>Date.parse(b.createdAt||0)-Date.parse(a.createdAt||0))[0],lastInterview=(data.interviews||[]).slice().sort((a,b)=>Date.parse(b.startAt||0)-Date.parse(a.startAt||0))[0],lastOffer=(data.offers||[]).slice().sort((a,b)=>Date.parse(b.createdAt||0)-Date.parse(a.createdAt||0))[0],rejected=app.decision==='rejected',examFailed=lastExam?.status==='failed',hired=app.decision==='accepted'||(data.offers||[]).some(o=>o.status==='accepted')||app.employmentStatus==='start-confirmed';
 const st=steps.map(s=>({...s,state:s.done?'done':s.active?'current':'todo'}));st.forEach(s=>{if((s.key==='exam'&&examFailed)||(s.key==='decision'&&rejected))s.state='failed';});const fail=st.findIndex(s=>s.state==='failed');if(fail>=0)st.forEach((s,i)=>{if(i>fail)s.state='closed';});if(!st.some(s=>s.state==='current'||s.state==='failed')&&!hired){const n=st.find(s=>s.state==='todo');if(n)n.state='current';}const cur=Math.max(0,st.findIndex(s=>s.state==='current'||s.state==='failed'));st.forEach((s,i)=>{if((i<cur||hired)&&s.state==='todo')s.state='skipped';});
 const pct=fail>=0?100:Math.round(st.filter(s=>s.state==='done'||s.state==='skipped').length/Math.max(st.length,1)*100),stateTxt={done:L2('Completed','مكتملة'),current:L2('In progress','قيد التنفيذ'),failed:L2('Not successful','لم تنجح'),closed:L2('Closed','أُغلقت'),todo:L2('Upcoming','قادمة'),skipped:L2('Not required','غير مطلوبة')},stageName=s=>(keyName[s.key]?L2(keyName[s.key][0],keyName[s.key][1]):(t(s.label)||s.label));
 const detail=k=>k==='applied'?(app.createdAt?date(app.createdAt):''):k==='exam'?(lastExam?(lastExam.score!=null?L2('Score','العلامة')+' '+lastExam.score+' / '+(lastExam.maxScore||100):t(lastExam.status)):L2('No exam for this job','لا يوجد امتحان')):k==='interview'?(lastInterview?(lastInterview.startAt?date(lastInterview.startAt)+' · ':'')+t(lastInterview.status):''):k==='decision'?(app.decision&&app.decision!=='pending'?t(app.decision):''):k==='offer'?(lastOffer?t(lastOffer.status):''):k==='start'?(app.employmentStartAt?date(app.employmentStartAt):''):'';
 const outcome=fail>=0?'rejected':hired?'accepted':'progress',who=app.applicantName||app.snapshot?.name||app.snapshot?.fullName||'';
 const banner=outcome==='accepted'?`<div class="wu-result-banner is-accepted" role="status"><span class="wu-result-mark" aria-hidden="true"><i class="bi bi-check-lg"></i></span><div><span class="wu-result-eyebrow">${E(L2('Hiring result','نتيجة التوظيف'))}</span><strong>${E(L2('Candidate hired','تم قبول المتقدّم'))}${who?' — <bdi>'+E(who)+'</bdi>':''}</strong><p>${E(L2('This applicant passed every required stage and was accepted for the job.','اجتاز هذا المتقدّم كل المراحل المطلوبة وتم قبوله في الوظيفة.'))}</p></div></div>`:outcome==='rejected'?`<div class="wu-result-banner is-rejected" role="status"><span class="wu-result-mark" aria-hidden="true"><i class="bi bi-x-lg"></i></span><div><span class="wu-result-eyebrow">${E(L2('Application result','نتيجة الطلب'))}</span><strong>${E(examFailed&&!rejected?L2('Did not pass the exam','لم يجتز الامتحان'):L2('Application not accepted','لم يتم قبول الطلب'))}${who?' — <bdi>'+E(who)+'</bdi>':''}</strong><p>${E(L2('The application is closed. The candidate was informed of the result.','الطلب مغلق، وتم إبلاغ المتقدّم بالنتيجة.'))}</p></div></div>`:`<div class="wu-result-banner is-progress" role="status"><span class="wu-result-mark" aria-hidden="true"><i class="bi bi-hourglass-split"></i></span><div><strong>${E(L2('Application in progress','الطلب قيد التقدّم'))}</strong><p>${E(L2('Current stage:','المرحلة الحالية:'))} ${E(stageName(st[cur]||st[0]))}</p></div></div>`;
 const stages=`<section class="wu-rtrack is-${outcome}"><header class="wu-rtrack-head"><span class="wu-rtrack-icon" aria-hidden="true"><i class="bi bi-file-earmark-person"></i></span><div><div class="recruit-v2-eyebrow">WUSOOL / ${E(t('Recruitment journey'))}</div><h3>${E(app.title||t('Application tracking'))}</h3>${who?`<p><bdi>${E(who)}</bdi></p>`:''}</div></header>${banner}<div class="wu-rtrack-progress"><div class="wu-rtrack-progress-text"><span>${fail>=0?E(L2('Application closed','الطلب مغلق')):hired&&pct===100?E(L2('All stages completed','اكتملت كل المراحل')):E(L2('Stage','المرحلة'))+' <bdi>'+(cur+1)+' / '+st.length+'</bdi>'}</span><strong><bdi>${pct}%</bdi></strong></div><div class="wu-rtrack-bar" role="progressbar" aria-valuemin="0" aria-valuemax="100" aria-valuenow="${pct}"><span data-progress="${pct}"></span></div></div><ol class="wu-rtrack-steps" aria-label="${E(L2('Application stages','مراحل الطلب'))}">${st.map((s,i)=>{const d=detail(s.key),mark=s.state==='done'?'check-lg':s.state==='failed'?'x-lg':s.state==='skipped'?'skip-forward':(keyIcon[s.key]||'circle');return `<li class="is-${s.state}"${s.state==='current'||s.state==='failed'?' aria-current="step"':''}><span class="wu-rtrack-node" aria-hidden="true"><i class="bi bi-${mark}"></i></span><div class="wu-rtrack-body"><small>${E(L2('Stage','المرحلة'))} <bdi>${i+1}</bdi></small><strong>${E(stageName(s))}</strong><em>${E(stateTxt[s.state])}</em>${d?`<p><bdi>${E(d)}</bdi></p>`:''}</div></li>`;}).join('')}</ol></section>`;
 const mini=(type,records,empty)=>`<section class="recruit-v2-track-side"><h3><i class="bi bi-${type==='Assessments'?'journal-text':type==='Scheduled interviews'?'calendar-check':'envelope-check'}"></i> ${E(t(type))}</h3>${records.length?records.map(x=>`<article class="recruit-v2-mini-record"><div>${pill(x.status)}<strong>${E(x.title||x.round||t(type))}</strong></div><p>${type==='Assessments'?(x.score==null?E(t('Score hidden from user')):E(x.score+' / '+(x.maxScore||100))):type==='Scheduled interviews'?E(enumText(x.mode)+' · '+date(x.startAt)):E(enumText(x.employmentStatus||x.status))}</p></article>`).join(''):`<p class="recruit-v2-muted">${E(t(empty))}</p>`}</section>`;
 const html=`<div class="recruit-v2-tracker">${stages}<div class="recruit-v2-tracker-aside">${mini('Assessments',data.exams||[],'No assessment scheduled yet')}${mini('Scheduled interviews',data.interviews||[],'No interviews scheduled yet')}${mini('Offer progress',data.offers||[],'No offers issued yet')}</div></div>`;
 const trackDialog=modal('Application tracking',html),fill=trackDialog?.querySelector('.wu-rtrack-bar > [data-progress]');if(fill)requestAnimationFrame(()=>requestAnimationFrame(()=>{fill.style.width=(Number(fill.dataset.progress)||0)+'%';}));
}

  function latestRecord(list){return list.slice().sort((a,b)=>Date.parse(b.createdAt||b.startAt||0)-Date.parse(a.createdAt||a.startAt||0))[0];}
	 function applicationActions(app,track){if(role!=='Organization')return '';const exams=track.exams||[],interviews=track.interviews||[],offers=track.offers||[],latestExam=latestRecord(exams),reserved=interviews.find(x=>P.reserves(x)),ended=interviews.some(x=>x.status==='ended'),activeOffer=offers.find(x=>!['declined','withdrawn'].includes(x.status));let actions=B('Track application','track-app',app.id);if(app.decision==='accepted'&&app.employmentStatus!=='start-confirmed')actions+=B('Schedule work start','schedule-work-start',app.id);if(app.decision==='accepted'&&app.employmentStatus!=='start-confirmed'&&app.employmentStartAt)actions+=B('Confirm employment start','confirm-start',app.id,Date.now()<Date.parse(app.employmentStartAt)?'disabled':'');if(['rejected','accepted'].includes(app.decision))return `<div class="recruitment-actions">${actions}</div>`;if(app.decision==='proceed-to-offer')return `<div class="recruitment-actions">${actions}${activeOffer?'':B('Issue offer','offer',app.id)}</div>`;if(activeOffer)return `<div class="recruitment-actions">${actions}</div>`;if(reserved)return `<div class="recruitment-actions">${actions}${B('View Interview','view-interview',reserved.id)}${B('Reject','reject-app',app.id)}</div>`;if(latestExam&&latestExam.status==='under-review')return `<div class="recruitment-actions">${actions}${B('Review exam','review-exam',latestExam.id)}${B('Reject','reject-app',app.id)}</div>`;if(latestExam&&['sent','in-progress'].includes(latestExam.status))return `<div class="recruitment-actions">${actions}${B('Reject','reject-app',app.id)}</div>`;if(latestExam&&latestExam.status==='failed')return `<div class="recruitment-actions">${actions}${B('Create exam','create-exam',app.id)}${B('Reject','reject-app',app.id)}</div>`;if(approvedPass(latestExam))return `<div class="recruitment-actions">${actions}${B('Schedule Interview','schedule',app.id).replace('class="btn btn-outline-primary"','class="btn btn-primary recruit-v3-primary"')}${B('Reject','reject-app',app.id)}</div>`;if(ended)return `<div class="recruitment-actions">${actions}</div>`;return `<div class="recruitment-actions">${actions}${B('Create exam','create-exam',app.id)}${B('Schedule round','schedule',app.id)}${B('Reject','reject-app',app.id)}</div>`;}
 Object.assign(pairs,{'Application':'طلب توظيف','End Interview':'إنهاء المقابلة','The meeting opens on this device using the local Jitsi service.':'يُفتح الاجتماع على هذا الجهاز عبر خدمة Jitsi المحلية.','Verified linked appointment':'الموعد المرتبط المؤكد','Select a confirmed appointment':'اختر موعدًا مؤكدًا','Choose an existing confirmed candidate appointment. No service, slot or visit is fabricated.':'اختر موعدًا مؤكدًا موجودًا للمرشح. لا تُنشأ خدمة أو فترة متاحة أو زيارة وهمية.'});
 async function scheduleForm(app,round={}){const branches=await S.organizationBranches();const bookingOptions=await S.interviewOptions(app.id);const p=round.startAt?new Intl.DateTimeFormat('sv-SE',{timeZone:'Asia/Amman',year:'numeric',month:'2-digit',day:'2-digit',hour:'2-digit',minute:'2-digit',hourCycle:'h23'}).format(new Date(round.startAt)).replace(' ','T'):'';modal('Schedule Interview',`<form class="recruitment-form recruit-v3-schedule-form"><div class="wide recruit-v3-schedule-heading"><p>${E(app.title||'')} ${E((app.snapshot?.firstName||app.snapshot?.lastName)?' · '+[app.snapshot.firstName,app.snapshot.lastName].filter(Boolean).join(' '):'')}</p><div class="recruit-v3-schedule-pills"><span><i class="bi bi-clock"></i> ${E(t('30 minutes'))}</span><span><i class="bi bi-globe2"></i> Asia/Amman</span></div></div><div class="wide wu-form-callout" role="note"><i class="bi bi-info-circle" aria-hidden="true"></i><ul><li>${E(t('Exactly 30 minutes; candidate cannot change the time'))}</li><li>${E(t('Changes require renewed confirmation; only the linked visit is cancelled'))}</li></ul></div><h3 class="wide wu-form-section">${E(t('Interview details'))}</h3>${label('Responsible interviewer','interviewerName','text',round.interviewerName||account.name,true)}${label('Start (Jordan time)','start','datetime-local',p,true)}${select('Mode','mode',[['online','online'],['in-person','in-person']],round.mode||'online')}<section class="wide recruitment-mode-fields" data-fields="in-person"><h3 class="h6 wu-form-section">${E(t('In-person fields'))}</h3>${select('Branch','branchId',[['','Select one of your system branches'],...branches.map(b=>[b.id,[b.name,b.city,b.address].filter(Boolean).join(' · ')])],round.branchId)}${label('Interview location','location','text',round.location)}${select('Verified linked appointment','bookingId',[['','Select a confirmed appointment'],...bookingOptions.map(b=>[b.id,b.reference+' · '+b.date+' '+b.time+' · '+b.branchName])],round.visitId||round.bookingId)}<p class="recruitment-note">${E(t('Choose an existing confirmed candidate appointment. No service, slot or visit is fabricated.'))}</p></section><section class="wide recruitment-mode-fields wu-form-callout" data-fields="online" aria-label="${E(t('Online fields'))}"><i class="bi bi-camera-video" aria-hidden="true"></i><p>Jitsi · ${E(t('The meeting opens on this device using the local Jitsi service.'))}</p></section>${area('Candidate message','candidateMessage',round.candidateMessage)}<label class="wide"><input name="requiresAssistant" type="checkbox" ${round.requiresAssistant?'checked':''}> ${E(t('Accessible assistance requested'))}</label><div class="wide recruit-v3-schedule-footer"><button type="submit" class="btn btn-primary recruit-v3-primary"><i class="bi bi-calendar2-check" aria-hidden="true"></i> ${E(t(round.id?'Save':'Schedule Interview'))}</button></div></form>`,fd=>{const value=String(fd.get('start'));return S.schedule({id:round.id,revision:round.revision,applicationId:app.id,...Object.fromEntries(fd),startAt:new Date(value+':00+03:00').toISOString(),requiresAssistant:fd.has('requiresAssistant')});});const sync=()=>{const mode=dialog.querySelector('[name=mode]').value;dialog.querySelectorAll('[data-fields]').forEach(n=>n.hidden=n.dataset.fields!==mode);dialog.querySelector('[name=branchId]').required=mode==='in-person';dialog.querySelector('[name=location]').required=mode==='in-person';dialog.querySelector('[name=bookingId]').required=mode==='in-person';};dialog.querySelector('[name=mode]').addEventListener('change',sync);dialog.querySelector('[name=bookingId]').addEventListener('change',e=>{const selected=bookingOptions.find(b=>b.id===e.target.value);if(!selected)return;dialog.querySelector('[name=start]').value=new Intl.DateTimeFormat('sv-SE',{timeZone:'Asia/Amman',year:'numeric',month:'2-digit',day:'2-digit',hour:'2-digit',minute:'2-digit',hourCycle:'h23'}).format(new Date(selected.startsAt)).replace(' ','T');dialog.querySelector('[name=branchId]').value=selected.branchId;dialog.querySelector('[name=requiresAssistant]').checked=selected.requiresAssistant;});sync();}
 async function viewInterview(interviewId){
  const interviews=await S.list('interviews',{current:false}),r=interviews.find(x=>x.id===interviewId);
  if(!r)throw Error(t('Interview details')+': unavailable');
  const app=relatedApps.get(r.applicationId)||((await S.list('applications',{current:false})).find(a=>a.id===r.applicationId));
  const state=pill(r.status);
  const body=`<section class="recruit-v3-interview-detail"><div class="recruit-v3-eyebrow">WUSOOL / ${E(t('Interview details'))}</div><div class="recruit-v3-interview-title"><span class="recruit-v3-pass-icon"><i class="bi bi-calendar2-event"></i></span><div><h3>${E(app?.title||r.title||t('Interview'))}</h3><p>${E([app?.snapshot?.firstName,app?.snapshot?.lastName].filter(Boolean).join(' '))}</p></div>${state}</div><div class="recruit-v3-interview-grid"><div><span>${E(t('Date'))}</span><strong>${E(date(r.startAt))}</strong></div><div><span>${E(t('Duration'))}</span><strong>${E(t('30 minutes'))}</strong></div><div><span>${E(t('Mode'))}</span><strong>${E(t(r.mode))}</strong></div><div><span>${E(t('Responsible interviewer'))}</span><strong>${E(r.interviewerName||'—')}</strong></div></div>${r.mode==='in-person'?`<p class="recruitment-note">${E(r.branchSnapshot?.name||'')} · ${E(r.location||'')}</p>`:''}${role==='Organization'&&P.reserves(r)?`<div class="recruit-v3-cta-actions">${B('Edit Interview','edit-interview',r.id).replace('class="btn btn-outline-primary"','class="btn btn-primary recruit-v3-primary"')}</div>`:''}<p class="recruitment-note">${E(t('Change or cancel the existing interview instead of creating another.'))}</p></section>`;
 modal('View Interview', body);

if (
  role === 'Organization' &&
  r.status === 'confirmed' &&
  Date.now() >= Date.parse(r.startAt)
) {
  const actionBox =
    dialog.querySelector('.recruit-v3-cta-actions') ||
    dialog.querySelector('.recruit-v3-interview-detail');

  actionBox.insertAdjacentHTML(
    'beforeend',
    B('End Interview', 'end-interview', r.id)
  );
}

dialog.addEventListener('click', handle);
 }
	 async function details(x){let html='';if(view==='vacancies'){html=dl({Title:x.title,Description:x.description,Responsibilities:x.responsibilities,Qualifications:x.qualifications,Skills:x.skills,Positions:x.positions,'Employment type':enumText(x.employmentType),'Work arrangement':enumText(x.workArrangement),'Closing date':x.closingDate,Accommodations:x.accommodations,Branch:x.branchSnapshot?[x.branchSnapshot.name,x.branchSnapshot.city,x.branchSnapshot.address].filter(Boolean).join(' · '):'',Status:asPill(x.status)});if(x.moderationReason)html+=`<p>${E(x.moderationReason)}</p>`;html+='<div class="recruitment-actions">';if(role==='Organization'){if(['draft','rejected'].includes(x.status))html+=B('Edit','edit',x.id)+B('Review','review',x.id);if(x.status==='published')html+=B('Close vacancy','closed',x.id).replace('class="btn btn-outline-primary"','class="btn btn-outline-danger"');}else if(role==='Admin'&&x.status==='review')html+=B('Publish','published',x.id)+B('Reject','reject-vacancy',x.id);else if(['User','Visitor'].includes(role)&&x.status==='published'){const existing=await userApplicationForVacancy(x.id);if(existing)html+=`<span class="recruitment-badge">${E(t('Already applied'))}</span>`+B('Track application','track-existing-app',existing.id);else html+=B(role==='User'?'Apply':'Sign in to apply','apply',x.id,x.registrationOpen===false?'disabled':'');}html+='</div>';}else if(view==='applications'){html=dl({Title:x.title,Decision:asPill(x.decision),'Candidate message':x.candidateMessage||t('Waiting for a decision; scheduling is not acceptance'),Exam:x.examScore!=null?x.examScore+'/'+(x.examMaxScore||100)+' · '+enumText(x.examStatus||'pending'):'',...(x.rejectedAt?{'Rejection time':date(x.rejectedAt)}:{})})+`<h3 class="h6">${E(t('Applicant snapshot'))}</h3><div class="recruitment-preview">${profileHTML(x.snapshot)}</div><h3 class="h6 mt-3">${E(t('Application answers'))}</h3><div class="recruitment-preview">${dl(Object.fromEntries((x.questionSnapshot||[]).map(q=>[q.label,x.answers[q.id]])))}</div>`;if(role==='User')html+=`<div class="recruitment-actions">${B('Track application','track-app',x.id)}</div>`;if(role==='Organization'){const tracking=await S.trackApplication(x.id),latest=latestRecord(tracking.exams||[]);if(approvedPass(latest))html+=examResultCTA(latest);html+=applicationActions(x,tracking);}}else if(view==='exams'){return examDetails(x);}else if(view==='interviews'){html=dl({'Interview round':x.round,'Responsible interviewer':x.interviewerName,Date:date(x.startAt)+' — '+date(x.endAt),Mode:enumText(x.mode),Location:x.location,Branch:x.branchSnapshot?.name||'',Accommodations:x.branchSnapshot?.accessibility?Object.entries(x.branchSnapshot.accessibility).filter(([k,v])=>v==='available').map(([k])=>k).join(', '):'',Status:asPill(x.status),'Candidate message':x.candidateMessage})+`<p class="recruitment-note">${E(t('Exactly 30 minutes; candidate cannot change the time'))}</p>`;if(x.mode==='online'){html+=`<p>${E(t((x.meeting?.joinUrl||x.meeting?.linkAvailable)?'Manual link; provider admission requires server configuration':'No meeting has been created; awaiting backend configuration'))}</p><p id="recruitmentEntry" data-interview="${E(x.id)}"></p>`;if(['Organization','Admin'].includes(role)&&x.meeting?.joinUrl)html+=`<div class="recruitment-note"><strong>${E(t('Meeting link'))}</strong><br><a href="${E(x.meeting.joinUrl)}" target="_blank" rel="noopener noreferrer">${E(x.meeting.joinUrl)}</a><div class="recruitment-actions"><a class="btn btn-primary" href="${E(x.meeting.joinUrl)}" target="_blank" rel="noopener noreferrer">${E(t('Open meeting'))}</a></div></div>`;}if(role==='User'){if(x.status==='invited')html+=`<p>${E(t('Declining releases the slot without rejecting the application'))}</p>${B('Confirm','confirm-interview',x.id)}${B('Decline','decline-interview',x.id)}`;if(x.status==='confirmed'&&Date.now()<Date.parse(x.startAt))html+=B('Decline','decline-interview',x.id);if(x.mode==='online'&&Date.now()<Date.parse(x.endAt))html+=B('Join interview','join',x.id,'disabled id="recruitmentJoin"');else if(x.mode==='online')html+=`<p class="recruitment-note">${E(t('Interview entry window ended'))}</p>`;if(x.visitId)html+=`<a class="btn btn-outline-primary" href="./my-tickets.html?booking=${encodeURIComponent(x.visitId)}">${E(t('Track linked visit'))}</a><p>${E(t('Pending visit approval'))}</p>`;}if(role==='Organization'){html+=B('Edit','edit-interview',x.id)+B('Cancel interview','cancel-interview',x.id);if(x.status==='confirmed'&&Date.now()>=Date.parse(x.startAt))html+=B('End interview','end-interview',x.id);if((x.status==='confirmed'&&Date.now()>=Date.parse(x.endAt))||(x.status==='ended'&&x.completedAt&&!x.outcome))html+=B('Record outcome','outcome',x.id);html+=dl({'Private evaluation':x.privateEvaluation});}}else if(view==='offers'){html=dl({Title:x.title,Terms:x.terms,Status:asPill(x.status),'Employment status':asPill(x.employmentStatus)})+`<p class="recruitment-note">${E(t('Employment start is separate from offer acceptance'))}</p>`;if(role==='User'&&x.status==='issued')html+='<div class="recruitment-actions">'+B('Decline offer','decline-offer',x.id)+B('Accept offer','accept-offer',x.id).replace('class="btn btn-outline-primary"','class="btn btn-primary"')+'</div>';if(role==='Organization'&&x.status==='accepted'&&x.employmentStatus==='awaiting-start'){const ready=x.applicationDecision==='accepted'&&x.employmentStartAt&&Date.now()>=Date.parse(x.employmentStartAt);html+='<div class="recruitment-actions">'+B('Confirm employment start','start',x.id,ready?'':'disabled').replace('class="btn btn-outline-primary"','class="btn btn-primary"')+'</div>';if(!ready)html+='<p class="recruitment-note">'+E(t('Accepted application and reached employment start are required.'))+'</p>';}}
 if((x.history||[]).length)html+=`<details class="mt-4"><summary>${E(t('Update history'))}</summary>${(x.history||[]).map(h=>`<p>${E(date(h.at))} · ${E(enumText(h.action))}</p>`).join('')}</details>`;modal('Details',html);dialog.dataset.recordId=x.id;dialog.dataset.revision=x.revision;dialog.addEventListener('click',handle);updateEntry();}
	 async function handle(e){const button=e.target.closest('[data-action]');if(!button||button.dataset.busy||button.disabled)return;const action=button.dataset.action;if(action==='close')return;let x=records.find(r=>r.id===button.dataset.id);button.dataset.busy='1';button.disabled=true;try{if(action==='details')await details(x);else if(action==='create')await vacancyForm();else if(action==='edit')await vacancyForm(x);else if(action==='apply')await applyForm(x);else if(['review','published','closed','reject-vacancy'].includes(action))confirm(t(action==='reject-vacancy'?'Reject':action),reason=>S.vacancyAction(x.id,x.revision,action==='reject-vacancy'?'rejected':action,reason),action==='reject-vacancy');else if(action==='track-existing-app'){const apps=await S.list('applications',{current:false});await trackingModal(apps.find(a=>a.id===button.dataset.id));}else if(action==='create-exam')await examForm(x);else if(action==='track-app')await trackingModal(x);else if(action==='schedule')await scheduleForm(x);
 else if(action==='schedule-from-exam'){
  const exams=await S.list('exams',{current:false}),exam=exams.find(e=>e.id===button.dataset.id),apps=await S.list('applications',{current:false});
  const app=apps.find(a=>a.id===exam?.applicationId),otherExams=exams.filter(e=>e.applicationId===app?.id).sort((a,b)=>Date.parse(b.createdAt||0)-Date.parse(a.createdAt||0));
  if(!exam||!approvedPass(exam)||otherExams[0]?.id!==exam.id||app?.decision!=='pending')throw Error(t('An approved passing assessment is required.'));
  const interviews=await S.list('interviews',{current:false}),active=interviews.find(i=>i.applicationId===app.id&&P.reserves(i));
  if(active)await viewInterview(active.id);else await scheduleForm(app);
 }else if(action==='view-interview')await viewInterview(button.dataset.id);else if(action==='exam-result'){const exams=await S.list('exams',{current:false}),exam=exams.find(e=>e.id===button.dataset.id);if(!exam)throw Error(t('Assessment details')+': unavailable');examDetails(exam);}else if(action==='edit-interview'){const interviews=await S.list('interviews',{current:false}),interview=interviews.find(r=>r.id===button.dataset.id),apps=await S.list('applications',{current:false}),app=apps.find(a=>a.id===interview?.applicationId);if(!interview||!app)throw Error(t('Interview details')+': unavailable');await scheduleForm(app,interview);}else if(['reject-app','proceed-to-offer'].includes(action))confirm('Decision',reason=>S.decide(x.id,x.revision,action==='reject-app'?'rejected':action,reason),true);else if(action==='offer')modal('Issue offer',`<form class="recruitment-form">${area('Offer terms','terms','',true)}<button type="submit" class="btn btn-primary">${E(t('Issue offer'))}</button></form>`,fd=>S.issueOffer({applicationId:x.id,applicationRevision:x.revision,terms:fd.get('terms')}));else if(action==='schedule-work-start'){const branches=await S.organizationBranches();modal('Schedule work start',"<form class='recruitment-form'>"+label('Employment start date and time','startAt','datetime-local','',true)+select('Branch','branchId',branches.map(b=>[b.id,b.name]))+area('Workplace instructions','instructions')+"<button type='submit' class='btn btn-primary'>"+E(t('Save'))+"</button></form>",fd=>S.scheduleWorkStart(x.id,x.revision,{startAt:new Date(String(fd.get('startAt'))+':00+03:00').toISOString(),branchId:fd.get('branchId'),instructions:fd.get('instructions')}));}else if(action==='confirm-start'){confirm('Confirm employment start',()=>S.confirmEmploymentStart(x.id,x.revision));}else if(action==='start-exam'){await S.startExam(x.id,x.revision);await load();}else if(action==='submit-exam'){const exam=records.find(r=>r.id===button.dataset.id),answers=Object.fromEntries([...dialog.querySelectorAll('[name^=\"q:\"]:checked')].map(i=>[i.name.slice(2),i.value]));confirm('Submit exam',async()=>{await (assessmentSaves.get(exam.id)||Promise.resolve());const current=currentExam(exam),end=Math.min(Date.parse(current.deadlineAt),Date.parse(current.startedAt)+Number(current.durationMinutes)*60000);const result=await S.submitExam(exam.id,current.revision,Date.now()>=end?{}:{answers});return result;});}else if(action==='review-exam'){x=x||((await S.list('exams',{current:false})).find(r=>r.id===button.dataset.id));confirm('Review exam',()=>S.reviewExam(x.id,x.revision));}else if(action==='toggle-score')confirm(x.revealScore?'Hide score from user':'Show score to user',()=>S.setExamScoreVisibility(x.id,x.revision,!x.revealScore));else if(action==='view-answers')modal('Answers',`<div class="recruitment-exam-list">${(x.questions||[]).map(q=>`<article class="recruitment-card"><strong>${E(q.text)}</strong><p>${E(t('Correct answer'))}: ${E(q.correct||'')}</p><p>${E(t('Candidate'))}: ${E(x.answers?.[q.id]||'-')}</p></article>`).join('')}</div>`);else if(['confirm-interview','decline-interview'].includes(action))confirm(action==='confirm-interview'?'Confirm':'Decline',()=>S.respond(x.id,x.revision,action==='confirm-interview'?'confirmed':'declined'));else if(action==='cancel-interview')confirm('Cancel interview',()=>S.interviewAction(x.id,x.revision,'cancelled'));
 else if (action === 'end-interview') {
  const interviews = await S.list('interviews', {
    current: false
  });

  const interview = interviews.find(
    item => item.id === button.dataset.id
  );

  if (!interview) {
    throw new Error('Interview not found.');
  }

  confirm('End interview', async () => {
    await S.endInterview(interview.id, interview.revision);
    view = 'offers'; page = 1; status = ''; search = ''; archive = false;
    history.replaceState(null, '', '?view=offers');
  });
}else if(action==='outcome')modal('Record outcome',`<form class="recruitment-form">${select('Choose outcome','outcome',[['accepted','Accept'],['rejected','Reject']])}${label('Employment start date and time','employmentStart','datetime-local','',false,true)}${area('Candidate message','message','',true)}${area('Private evaluation','privateEvaluation',x.privateEvaluation)}<button type="submit" class="btn btn-primary">${E(t('Save'))}</button></form>`,(fd,form)=>{const data=Object.fromEntries(fd),value=String(fd.get('employmentStart')||'');if(value)data.employmentStartAt=new Date(value+':00+03:00').toISOString();return S.interviewAction(x.id,x.revision,fd.get('outcome'),data);});else if(['accept-offer','decline-offer','start'].includes(action))confirm(action==='start'?'Confirm employment start':'Confirm',()=>S.offerAction(x.id,x.revision,{'accept-offer':'accepted','decline-offer':'declined',start:'start-confirmed'}[action]));else if(action==='join'){const result=await S.join(x.id);const u=new URL(result.joinUrl);if(u.protocol!=='https:')throw Error('Invalid meeting URL');window.open(u.href,'_blank','noopener,noreferrer');}else if(action==='archive'){archive=!archive;page=1;await load();}else if(action==='previous'){page=Math.max(1,page-1);renderRows();}else if(action==='next'){page++;renderRows();}}catch(err){const target=document.getElementById('recruitmentDialogError');if(target)target.textContent=t(err.message);else notice(t(err.message),true);}finally{if(button.isConnected){delete button.dataset.busy;button.disabled=false;updateEntry();}}}
 async function autoSubmitExam(exam){try{await (assessmentSaves.get(exam.id)||Promise.resolve());const latest=(await S.list('exams',{current:false})).find(x=>x.id===exam.id);if(latest?.status==='in-progress')await S.submitExam(exam.id,latest.revision);await load();notice(t('Awaiting company review'));}catch(e){const target=document.getElementById('recruitmentDialogError');if(target)target.textContent=t(e.message);}}
 let examTimeoutSubmitting=false;function updateExamTimer(){const n=document.getElementById('examTimer'),btn=document.getElementById('examStartButton');const examId=(n?.dataset.exam)||btn?.dataset.id;if(!examId)return;const x=records.find(r=>r.id===examId);if(!x)return;const now=Date.now(),open=Date.parse(x.startAt),deadline=Date.parse(x.deadlineAt);if(btn){const enabled=x.status==='sent'&&now>=open&&now<deadline;btn.disabled=!enabled;btn.textContent=enabled?t('Start exam'):now>=deadline?t('Exam time ended'):t('Not open yet');let counter=document.getElementById('examOpeningCountdown');if(!counter){counter=document.createElement('p');counter.id='examOpeningCountdown';counter.setAttribute('role','timer');btn.before(counter);}const parts=P.countdown(x.startAt,now);counter.textContent=now<open&&parts?t('Exam starts in:')+' '+(parts.days?parts.days+' '+t('days')+' ':'')+parts.time:now>=deadline?t('Exam time ended'):t('Start exam');}if(n&&x.startedAt){const end=Math.min(Date.parse(x.startedAt)+Number(x.durationMinutes)*60000,deadline),left=end-now;if(left<=0){dialog?.querySelectorAll('input[name^="q:"],[data-action="submit-exam"]').forEach(e=>e.disabled=true);n.textContent=t('Exam time ended');if(!examTimeoutSubmitting){examTimeoutSubmitting=true;autoSubmitExam(x).finally(()=>{examTimeoutSubmitting=false;});}return;}const m=Math.floor(left/60000),sec=Math.floor((left%60000)/1000);n.textContent=t('Time remaining')+': '+String(m).padStart(2,'0')+':'+String(sec).padStart(2,'0');}}
 function updateEntry(){const n=document.getElementById('recruitmentEntry');if(!n)return;const r=records.find(x=>x.id===n.dataset.interview);if(!r)return;const remaining=Math.max(0,Math.ceil((Date.parse(r.startAt)-30*60000-Date.now())/60000));n.textContent=r.confirmation!=='confirmed'?t('Attendance confirmation required'):remaining?t('Minutes until entry')+': '+remaining:P.joinable(r)?t('Entry opens 30 minutes before start'):t('Entry closed');const b=document.getElementById('recruitmentJoin');if(b)b.disabled=!P.joinable(r)||!r.meeting?.linkAvailable;}
 root.addEventListener('click',handle);root.addEventListener('click',e=>{
  const a=e.target.closest('[data-view],[data-vacancy-applications]');if(!a)return;
  e.preventDefault();vacancyFilter=a.dataset.vacancyApplications||'';view=vacancyFilter?'applications':a.dataset.view;
  page=1;status='';search='';archive=false;history.replaceState(null,'',a.href);load();
 });let timer=setInterval(()=>{if(document.hidden)return;updateEntry();updateExamTimer();updateEmploymentEntry();if(view==='applications'&&role==='User'&&!archive&&records.some(x=>!P.current(x)))load();},1000);
 let refreshQueued=false;WusoolLive.watch('recruitment',()=>{if(refreshQueued)return;refreshQueued=true;queueMicrotask(()=>{refreshQueued=false;load();});});document.addEventListener('wxi:language',()=>{if(dialog){const walker=document.createTreeWalker(dialog,NodeFilter.SHOW_TEXT);const nodes=[];while(walker.nextNode())nodes.push(walker.currentNode);for(const node of nodes){if(node.parentElement.closest('textarea,input,option,[data-user-content],.recruitment-preview'))continue;const value=node.textContent.trim(),key=Object.keys(pairs).find(k=>k===value||pairs[k]===value);if(key)node.textContent=node.textContent.replace(value,t(key));}for(const option of dialog.querySelectorAll('option')){const key=Object.keys(pairs).find(k=>k===option.textContent||pairs[k]===option.textContent);if(key)option.textContent=t(key);}}load();document.querySelectorAll('[data-en][data-ar]').forEach(n=>n.textContent=n.dataset[document.documentElement.lang==='ar'?'ar':'en']);});window.addEventListener('pagehide',()=>{clearInterval(timer);if(dialog)dialog.close();},{once:true});await load();
});});
