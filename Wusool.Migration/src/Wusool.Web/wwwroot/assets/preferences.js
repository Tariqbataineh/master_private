
'use strict';
/* Shared in-place language/theme controls. Preserve dynamic translation and DOM events. */
(() => {
    if (window.WusoolPreferences) return;
    const root = document.documentElement;
    const script = document.currentScript;
    const originals = new WeakMap();
    const attributeOriginals = new WeakMap();
    let language = root.lang === 'ar' ? 'ar' : 'en';
    let dictionary = {}, normalized = new Map(), reverse = new Map();
    let translating = false, changingLanguage = false;
    const isUserPage = /\/user\/html\//.test((window.WusoolPagePath || location.pathname));
    const common = { Home: 'الرئيسية', 'Accessibility Map': 'خريطة إمكانية الوصول', 'How It Works': 'كيف يعمل وصول', Organizations: 'المؤسسات', 'About Us': 'من نحن', 'Log In': 'تسجيل الدخول', 'Get Started': 'ابدأ الآن', Dashboard: 'لوحة التحكم', 'Explore Places': 'استكشف الأماكن', 'My Tickets': 'تذاكري', 'Saved Places': 'الأماكن المحفوظة', 'My Reviews': 'تقييماتي', 'Visit Reviews': 'تقييمات الزيارات', 'User Tickets': 'تذاكر الزوار', Branches: 'الفروع', 'Branch Photos': 'صور الفروع', 'AI Reports': 'تقارير الذكاء الاصطناعي', Notifications: 'الإشعارات', 'Review History': 'سجل المراجعة', 'Audit Log': 'سجل النشاط', Subscription: 'الاشتراك', Settings: 'الإعدادات', 'Help & Support': 'المساعدة والدعم', 'Log Out': 'تسجيل الخروج', Logout: 'تسجيل الخروج', Users: 'المستخدمون', Tickets: 'التذاكر', Reviews: 'التقييمات', Subscriptions: 'الاشتراكات', 'Accessibility Tools': 'أدوات إمكانية الوصول', 'High Contrast': 'تباين عالٍ', 'Read Page': 'قراءة الصفحة', 'Voice Search': 'البحث الصوتي', 'Change language': 'تغيير اللغة', 'Open navigation menu': 'فتح قائمة التنقل', 'Close navigation menu': 'إغلاق قائمة التنقل', 'Search organizations or services': 'ابحث عن المؤسسات أو الخدمات', 'Show more organizations': 'عرض مؤسسات أخرى', 'Browse by category': 'تصفح حسب الفئة', 'Quick links': 'روابط سريعة', "Browse approved organizations with published branches": "تصفح المؤسسات المعتمدة ذات الفروع المنشورة", "Search for an organization...": "ابحث عن مؤسسة...", "Clear search": "مسح البحث", "No organizations match your search.": "لا توجد مؤسسات مطابقة لبحثك.", "Filter by category": "التصفية حسب الفئة", "Booking unavailable": "الحجز غير متاح", "Book Now": "احجز الآن", "Create New Booking": "إنشاء حجز جديد", "View your appointments and track your visits.": "اعرض مواعيدك وتابع زياراتك.", "My Career Profile": "ملفي المهني", "Explore jobs, track applications, and manage exams and interviews.": "استكشف الوظائف، وتابع الطلبات، وأدر الامتحانات والمقابلات.", "Check back for new opportunities.": "عد لاحقًا لفرص جديدة.", "Find published branches by organization or branch name.": "اعثر على الفروع المنشورة حسب اسم المؤسسة أو الفرع.", "My Location": "موقعي", "Personal Information": "المعلومات الشخصية", "Edit Profile": "تعديل الملف الشخصي", "Career Profile for Recruitment": "الملف المهني للتوظيف", "Load More": "عرض المزيد" };
    const attributes = ['placeholder', 'title', 'aria-label', 'alt'];
    const excluded = 'script,style,textarea,code,pre,[translate="no"],[data-no-translate],[data-user-content],[contenteditable]:not([contenteditable="false"]),.wusool-preferences';
    const excludedAttributes = excluded.replace('textarea,', '');
    const normalize = value => String(value).replace(/\s+/g, ' ').trim().toLocaleLowerCase('en');

    function reportError() {
        let node = document.getElementById('wusool-preference-error');
        if (!node) {
            node = document.createElement('p');
            node.id = 'wusool-preference-error';
            node.className = 'validation';
            node.setAttribute('role', 'alert');
            (panel.isConnected ? panel : document.querySelector('main') || document.body).append(node);
        }
        node.textContent = language === 'ar'
            ? 'تعذر حفظ التفضيلات على الخادم. لم يتم تأكيد التغيير.'
            : 'The preference could not be saved on the server. The change was not confirmed.';
    }

    function clearError() {
        document.getElementById('wusool-preference-error')?.remove();
    }

    function unifyPortalHeading() {
        if (!/\/(user|org|admin)\/html\//.test((window.WusoolPagePath || location.pathname))) return;
        const main = document.querySelector('main');
        if (!main) return;
        const selector = '.wu-primary-heading,.page-heading,.page-header,.page-hero,.dashboard-header,.content-header,.map-page-header,.recruit-v2-hero,.dashboard-hero,.welcome-section';
        let heading = [...main.querySelectorAll(selector)].find(el =>
            !el.closest('.modal,dialog') &&
            el.querySelector('h1,h2,.page-title,.dashboard-title')
        );
        if (!heading) {
            const title = [...main.querySelectorAll('h1,.page-title,.dashboard-title,#bookingTicketsPanel > h2')].find(el =>
                !el.closest('.modal,dialog,.organization-header,.organization-topbar,.user-topbar')
            );
            if (title) {
                const section = title.closest('section,header');
                if (section && !section.querySelector('form,table,[data-booking-host],.content-card,.booking-table-card')) {
                    heading = section;
                } else {
                    heading = document.createElement('section');
                    heading.className = 'wu-primary-heading';
                    title.before(heading);
                    const label = heading.previousElementSibling;
                    if (label?.matches('p,.section-label,.page-label')) heading.append(label);
                    const description = title.nextElementSibling;
                    heading.append(title);
                    if (description?.matches('p')) heading.append(description);
                }
            }
        }
        if (!heading) return;
        heading.classList.add('wu-primary-heading');
        const title = heading.querySelector('h1,h2,.page-title,.dashboard-title');
        if (!title) return;

        if (/\/(?:my-tickets|my-visits|visitor-tickets|admin-tickets)\.html$/.test((window.WusoolPagePath || location.pathname))) {
            const isOrganization = (window.WusoolPagePath || location.pathname).includes('/org/');
            const isAdmin = (window.WusoolPagePath || location.pathname).includes('/admin/');
            const descriptionAr = isOrganization
                ? 'راجع حجوزات الزوار ومواعيدهم، وتابع حالات الزيارات من مكان واحد.'
                : isAdmin
                    ? 'راجع الحجوزات والمواعيد وحالات الزيارات عبر مؤسسات النظام.'
                    : 'اعرض مواعيدك وتابع زياراتك.';
            const descriptionEn = isOrganization
                ? 'Review visitor bookings and appointments, and follow visit statuses in one place.'
                : isAdmin
                    ? 'Review bookings, appointments, and visit statuses across system organizations.'
                    : 'View your appointments and track your visits.';
            let description = title.nextElementSibling;
            if (!description?.matches('p')) {
                description = document.createElement('p');
                title.after(description);
            }
            description.classList.add('wu-ticket-description');
            description.dataset.wusoolAr = descriptionAr;
            description.dataset.wusoolEn = descriptionEn;
            const descriptionText = language === 'ar' ? descriptionAr : descriptionEn;
            if (description.textContent !== descriptionText) description.textContent = descriptionText;
        }

        if (title.tagName !== 'H1') {
            if (title.getAttribute('role') !== 'heading') title.setAttribute('role', 'heading');
            if (title.getAttribute('aria-level') !== '1') title.setAttribute('aria-level', '1');
        }
        heading.classList.add('wu-title-only');
        for (const text of heading.querySelectorAll('p,nav,.section-label,.page-label,.header-label,.header-eyebrow,.eyebrow,.recommendations-label,.recruit-v2-hero-kicker,.recruitment-kicker,.dashboard-date')) {
            if (!text.contains(title) &&
                !text.querySelector('button,input,select,a.btn') &&
                !text.closest('.wu-heading-actions')) {
                text.classList.add('wu-heading-secondary');
            }
        }
        const breadcrumb = heading.previousElementSibling;
        if (breadcrumb?.matches('nav[aria-label],.breadcrumb')) {
            breadcrumb.classList.add('wu-heading-secondary');
        }
    }

    function catalogue() {
        normalized = new Map();
        reverse = new Map();
        for (const [en, ar] of Object.entries(dictionary)) {
            if (en === ar) continue;
            normalized.set(normalize(en), { en, ar });
            if (!reverse.has(normalize(ar))) reverse.set(normalize(ar), { en, ar });
        }
    }

    function localCopy(source) {
        const key = normalize(source);
        const pair = normalized.get(key) || reverse.get(key);
        if (pair) {
            return source.replace(
                source.trim(),
                language === 'ar' ? pair.ar : normalized.has(key) ? source.trim() : pair.en
            );
        }

        if (language === 'en') {
            const clock = source.trim().match(/^توقيت الأردن الآن:\s*(.+)$/);
            if (clock) return 'Jordan time now: ' + clock[1];
            const bookings = source.trim().match(/^الحجوزات المعروضة:\s*([\d\s/]+)$/);
            if (bookings) return 'Showing bookings: ' + bookings[1];
        }

        const patterns = [
            [/^(Showing bookings:\s*)([\d\s/]+)$/i, 'الحجوزات المعروضة: '],
            [/^(Jordan time now:\s*)(.+)$/i, 'توقيت الأردن الآن: '],
            [/^(Showing\s+)(\d+)\s+(branches|notifications|reports|reviews|tickets|visits)$/i, null]
        ];

        if (language === 'ar') {
            for (const [pattern, label] of patterns) {
                const m = source.trim().match(pattern);
                if (!m) continue;
                if (label) return label + localCopy(m[2]);
                const nouns = {
                    branches: 'فروع', notifications: 'إشعارات', reports: 'بلاغات',
                    reviews: 'تقييمات', tickets: 'تذاكر', visits: 'زيارات'
                };
                return 'عرض ' + m[2] + ' ' + nouns[m[3].toLowerCase()];
            }
            const branchMeta = source.trim().match(/^Branch · (\d{4}-\d{2}-\d{2} \d{2}:\d{2})$/);
            if (branchMeta) return 'الفرع · ' + branchMeta[1];
            const visitMeta = source.trim().match(/^(\d{4}-\d{2}-\d{2} · \d{2}:\d{2} · )(pending|confirmed|completed|cancelled)$/i);
            if (visitMeta) {
                return visitMeta[1] + {
                    pending: 'معلق', confirmed: 'مؤكد', completed: 'مكتمل', cancelled: 'ملغى'
                }[visitMeta[2].toLowerCase()];
            }
            const count = source.trim().match(/^(\d+)\s+(places?|results?|photos?|branches?|reviews?|organizations?|pending)$/i);
            if (count) {
                const words = {
                    place: 'مكان', places: 'أماكن', result: 'نتيجة', results: 'نتائج',
                    photo: 'صورة', photos: 'صور', branch: 'فرع', branches: 'فروع',
                    review: 'تقييم', reviews: 'تقييمات', organization: 'مؤسسة',
                    organizations: 'مؤسسات', pending: 'معلق'
                };
                return count[1] + ' ' + words[count[2].toLowerCase()];
            }
            const shown = source.trim().match(/^Showing (\d+) (branch|review|ticket|visit|notification|report)s?$/i);
            if (shown) {
                const words = {
                    branch: 'فروع', review: 'تقييمات', ticket: 'تذاكر',
                    visit: 'زيارات', notification: 'إشعارات', report: 'بلاغات'
                };
                return 'عرض ' + shown[1] + ' ' + words[shown[2].toLowerCase()];
            }
            const ago = source.trim().match(/^(\d+) (minute|hour|day)s? ago$/i);
            if (ago) {
                return 'قبل ' + ago[1] + ' ' +
                    { minute: 'دقائق', hour: 'ساعات', day: 'أيام' }[ago[2].toLowerCase()];
            }
            const usage = source.trim().match(/^(?:Branch usage: )?(\d+) of (\d+) branches?$/i);
            if (usage) return usage[1] + ' من ' + usage[2] + ' فروع';
            const reviewCount = source.trim().match(/^(\d+) of (\d+) reviews · Automatic updates$/i);
            if (reviewCount) {
                return reviewCount[1] + ' من ' + reviewCount[2] + ' تقييمات · تحديث تلقائي';
            }
            const percentage = source.trim().match(/^(\d+(?:\.\d+)?)% (Match|accessibility score|· unverified)$/i);
            if (percentage) {
                return {
                    match: 'توافق',
                    'accessibility score': 'درجة إمكانية الوصول',
                    '· unverified': 'غير موثّق'
                }[percentage[2].toLowerCase()] + ' ' + percentage[1] + '%';
            }
            const prefix = source.trim().match(/^(Local administrator: |Accessibility review result: |Request audited access: |Remove |Save |Plan a visit to )(.*)$/);
            if (prefix) {
                return {
                    'Local administrator: ': 'حساب الإدارة المحلي: ',
                    'Accessibility review result: ': 'نتيجة مراجعة إمكانية الوصول: ',
                    'Request audited access: ': 'طلب وصول موثّق: ',
                    'Remove ': 'إزالة ',
                    'Save ': 'حفظ ',
                    'Plan a visit to ': 'خطط لزيارة '
                }[prefix[1]] + prefix[2];
            }
            const suffix = source.trim().match(/^(.*)( Working Hours| Accessibility| — Branch| — Organization · default hours)$/);
            if (suffix) {
                return suffix[1] + {
                    ' Working Hours': ' — ساعات العمل',
                    ' Accessibility': ' — إمكانية الوصول',
                    ' — Branch': ' — الفرع',
                    ' — Organization · default hours': ' — المؤسسة · الساعات الافتراضية'
                }[suffix[2]];
            }
            const preview = source.trim().match(/^(\d+) photo preview\(s\) selected$/);
            if (preview) return 'تم اختيار ' + preview[1] + ' معاينات صور';

            if (/\d{4}/.test(source) &&
                /(?:Jan|Feb|Mar|Apr|May|Jun|Jul|Aug|Sep|Oct|Nov|Dec)/i.test(source)) {
                const months = {
                    January: 'يناير', February: 'فبراير', March: 'مارس', April: 'أبريل',
                    May: 'مايو', June: 'يونيو', July: 'يوليو', August: 'أغسطس',
                    September: 'سبتمبر', October: 'أكتوبر', November: 'نوفمبر',
                    December: 'ديسمبر', Jan: 'يناير', Feb: 'فبراير', Mar: 'مارس',
                    Apr: 'أبريل', Jun: 'يونيو', Jul: 'يوليو', Aug: 'أغسطس',
                    Sep: 'سبتمبر', Sept: 'سبتمبر', Oct: 'أكتوبر', Nov: 'نوفمبر',
                    Dec: 'ديسمبر', Sunday: 'الأحد', Monday: 'الاثنين',
                    Tuesday: 'الثلاثاء', Wednesday: 'الأربعاء', Thursday: 'الخميس',
                    Friday: 'الجمعة', Saturday: 'السبت', AM: 'ص', PM: 'م',
                    at: 'الساعة'
                };
                return source.replace(
                    /\b(January|February|March|April|May|June|July|August|September|October|November|December|Jan|Feb|Mar|Apr|Jun|Jul|Aug|Sept|Sep|Oct|Nov|Dec|Sunday|Monday|Tuesday|Wednesday|Thursday|Friday|Saturday|AM|PM|at)\b/g,
                    m => months[m]
                );
            }
        }
        return source;
    }

    function textNode(node) {
        if (!node.parentElement ||
            node.parentElement.closest(excluded + ',[data-wusool-en]')) return;
        const current = node.nodeValue;
        const old = originals.get(node);
        const source = old && current === old.rendered ? old.source : current;
        const rendered = localCopy(source);
        originals.set(node, { source, rendered });
        if (current !== rendered) node.nodeValue = rendered;
    }

    function translate(scope = document.body) {
        if (!scope || translating) return;
        translating = true;
        try {
            if (scope.nodeType === Node.TEXT_NODE) {
                textNode(scope);
                return;
            }
            if (!scope.querySelectorAll) return;
            const elements = [scope, ...scope.querySelectorAll('*')];
            for (const element of elements) {
                if (!(element instanceof Element)) continue;
                if (element.matches('option:not([value])')) {
                    element.setAttribute('value', element.value);
                }
                if (element.matches('[data-wusool-en][data-wusool-ar]')) {
                    const value = element.dataset[language === 'ar' ? 'wusoolAr' : 'wusoolEn'];
                    if (element.textContent !== value) element.textContent = value;
                }
                if (element.closest(excludedAttributes)) continue;
                let saved = attributeOriginals.get(element);
                if (!saved) {
                    saved = new Map();
                    attributeOriginals.set(element, saved);
                }
                for (const name of attributes) {
                    if (!element.hasAttribute(name)) {
                        saved.delete(name);
                        continue;
                    }
                    const current = element.getAttribute(name);
                    const old = saved.get(name);
                    const source = old && current === old.rendered ? old.source : current;
                    const rendered = localCopy(source);
                    saved.set(name, { source, rendered });
                    if (current !== rendered) element.setAttribute(name, rendered);
                }
            }
            const walker = document.createTreeWalker(scope, NodeFilter.SHOW_TEXT);
            while (walker.nextNode()) textNode(walker.currentNode);
            for (const element of elements) {
                if (!element.matches?.('[data-wusool-label-en]')) continue;
                const value = language === 'ar'
                    ? element.dataset.wusoolLabelAr
                    : element.dataset.wusoolLabelEn;
                if (value && element.getAttribute('aria-label') !== value) {
                    element.setAttribute('aria-label', value);
                }
                if (value && element.tagName === 'IMG' &&
                    element.getAttribute('alt') !== value) {
                    element.setAttribute('alt', value);
                }
            }
        } finally {
            translating = false;
        }
    }

    const panel = document.createElement('div');
    panel.className = 'wusool-preferences';
    panel.setAttribute('translate', 'no');

    const languageButton = document.createElement('button');
    languageButton.id = 'wusoolLanguageButton';
    languageButton.type = 'button';

    const themeLabel = document.createElement('label');
    const theme = document.createElement('select');
    theme.id = 'wusoolThemePreference';
    themeLabel.htmlFor = theme.id;

    for (const value of ['light', 'dark', 'system']) {
        const option = document.createElement('option');
        option.value = value;
        theme.append(option);
    }
    // Visual controls: a globe language pill and a light / dark / auto switch. The native
    // select stays in the DOM (visually hidden) so existing change handling is untouched.
    const svg = d => '<svg viewBox="0 0 16 16" width="16" height="16" aria-hidden="true" focusable="false"><path fill="currentColor" d="' + d + '"/></svg>';
    const ICONS = {
        globe: 'M8 0a8 8 0 1 0 0 16A8 8 0 0 0 8 0m5.9 7.5h-2.4a12 12 0 0 0-.9-4.3 6.5 6.5 0 0 1 3.3 4.3M8 1.5c.7.8 1.4 2.4 1.5 6H6.5c.1-3.6.8-5.2 1.5-6M5.4 3.2a12 12 0 0 0-.9 4.3H2.1a6.5 6.5 0 0 1 3.3-4.3M2.1 8.5h2.4c.1 1.7.4 3.2.9 4.3a6.5 6.5 0 0 1-3.3-4.3M8 14.5c-.7-.8-1.4-2.4-1.5-6h3c-.1 3.6-.8 5.2-1.5 6m2.6-1.7c.5-1.1.8-2.6.9-4.3h2.4a6.5 6.5 0 0 1-3.3 4.3',
        light: 'M8 11a3 3 0 1 1 0-6 3 3 0 0 1 0 6m0-9a.5.5 0 0 1 .5.5v1a.5.5 0 0 1-1 0v-1A.5.5 0 0 1 8 2m0 10.5a.5.5 0 0 1 .5.5v1a.5.5 0 0 1-1 0v-1a.5.5 0 0 1 .5-.5M14 8a.5.5 0 0 1-.5.5h-1a.5.5 0 0 1 0-1h1A.5.5 0 0 1 14 8M3.5 8a.5.5 0 0 1-.5.5H2a.5.5 0 0 1 0-1h1a.5.5 0 0 1 .5.5m8.7-4.2a.5.5 0 0 1 0 .7l-.7.7a.5.5 0 1 1-.7-.7l.7-.7a.5.5 0 0 1 .7 0M5.2 10.8a.5.5 0 0 1 0 .7l-.7.7a.5.5 0 1 1-.7-.7l.7-.7a.5.5 0 0 1 .7 0m7 1.4a.5.5 0 0 1-.7 0l-.7-.7a.5.5 0 0 1 .7-.7l.7.7a.5.5 0 0 1 0 .7M5.2 5.2a.5.5 0 0 1-.7 0l-.7-.7a.5.5 0 1 1 .7-.7l.7.7a.5.5 0 0 1 0 .7',
        dark: 'M6 .3a.8.8 0 0 1 .1.8A6.5 6.5 0 0 0 14.9 9.9a.8.8 0 0 1 1 1A8 8 0 1 1 5.1.2a.8.8 0 0 1 .9.1',
        system: 'M8 15A7 7 0 1 0 8 1zm0 1A8 8 0 1 1 8 0a8 8 0 0 1 0 16'
    };
    languageButton.innerHTML = svg(ICONS.globe) + '<span class="wusool-lang-text"></span>';
    languageButton.classList.add('wusool-lang-pill');
    themeLabel.classList.add('wusool-sr-only');
    theme.classList.add('wusool-sr-only');
    const themeSwitch = document.createElement('div');
    themeSwitch.className = 'wusool-theme-seg';
    themeSwitch.setAttribute('role', 'radiogroup');
    const themeButtons = ['light', 'dark', 'system'].map(value => {
        const b = document.createElement('button');
        b.type = 'button';
        b.dataset.value = value;
        b.setAttribute('role', 'radio');
        b.innerHTML = svg(ICONS[value]);
        b.addEventListener('click', () => {
            if (theme.value === value) return;
            theme.value = value;
            theme.dispatchEvent(new Event('change', { bubbles: true }));
            paintTheme();
        });
        themeSwitch.append(b);
        return b;
    });
    function paintTheme() {
        const names = { light: language === 'ar' ? 'فاتح' : 'Light', dark: language === 'ar' ? 'داكن' : 'Dark', system: language === 'ar' ? 'حسب النظام' : 'Auto (system)' };
        themeSwitch.setAttribute('aria-label', language === 'ar' ? 'المظهر' : 'Theme');
        themeSwitch.dataset.value = theme.value;
        for (const b of themeButtons) {
            const on = b.dataset.value === theme.value;
            b.classList.toggle('is-on', on);
            b.setAttribute('aria-checked', String(on));
            b.setAttribute('aria-label', names[b.dataset.value]);
            b.title = names[b.dataset.value];
        }
    }
    panel.append(languageButton, themeLabel, theme, themeSwitch);

    const copy = (el, value) => {
        if (el.textContent !== value) el.textContent = value;
    };

    function sync() {
        copy(languageButton.querySelector('.wusool-lang-text') || languageButton, language === 'ar' ? 'English' : 'العربية');
        languageButton.setAttribute(
            'aria-label',
            language === 'ar' ? 'Switch language to English' : 'تغيير اللغة إلى العربية'
        );
        languageButton.setAttribute('aria-pressed', String(language === 'ar'));
        copy(themeLabel, language === 'ar' ? 'المظهر' : 'Theme');
        theme.setAttribute(
            'aria-label',
            language === 'ar' ? 'اختيار المظهر' : 'Choose color theme'
        );
        copy(theme.options[0], language === 'ar' ? 'فاتح' : 'Light');
        copy(theme.options[1], language === 'ar' ? 'داكن' : 'Dark');
        copy(theme.options[2], language === 'ar' ? 'النظام' : 'System');
        theme.value = window.WusoolTheme?.preference || 'system';
        paintTheme();
    }

    function mount() {
        const sidebar = document.querySelector('#userSidebar,#organizationSidebar,#adminSidebar');
        let host = sidebar?.querySelector('.user-sidebar-footer,.sidebar-footer,.sidebar-account') ||
            sidebar ||
            document.querySelector('.app-shell .header-tools,.wsp-global-links');
        if (!host) {
            const privatePage =
                /\/user\/html\//.test((window.WusoolPagePath || location.pathname)) ||
                (/\/(org|admin)\/html\//.test((window.WusoolPagePath || location.pathname)) &&
                    document.querySelector('#organizationSidebarContainer,#adminSidebarContainer'));
            if (privatePage) {
                // Private pages normally get a portal header or sidebar a moment after load. If none
                // appears, keep language/theme reachable in a small floating bar instead of hiding them.
                host = [...document.querySelectorAll('.main-navbar .container,.navbar .container')].find(el => el.offsetParent !== null) ||
                    document.getElementById('wusoolFloatingPreferences');
                if (!host) {
                    if (!mount.fallbackTimer) mount.fallbackTimer = setTimeout(() => {
                        if (panel.isConnected) return;
                        const bar = document.createElement('div');
                        bar.id = 'wusoolFloatingPreferences';
                        bar.className = 'wusool-floating-preferences';
                        bar.setAttribute('role', 'region');
                        bar.setAttribute('aria-label', language === 'ar' ? 'اللغة والمظهر' : 'Language and appearance');
                        document.body.append(bar);
                        mount();
                    }, 2000);
                    return;
                }
            } else {
            host = document.querySelector('[data-visitor-preferences]') ||
                document.querySelector('.main-navbar .container,.navbar .container,.navbar');
            if (!host) {
                let nav = document.getElementById('wusoolPublicPreferencesBar');
                if (!nav) {
                    nav = document.createElement('nav');
                    nav.id = 'wusoolPublicPreferencesBar';
                    nav.className = 'wusool-public-preferences-bar';
                    nav.setAttribute('aria-label', 'Wusool');
                    const brand = document.createElement('a');
                    brand.textContent = 'Wusool';
                    brand.href = new URL('../visitor/html/home.html', script.src).href;
                    nav.append(brand);
                    document.body.prepend(nav);
                }
                host = nav;
            }
            }
        }
        if (panel.parentElement !== host) host.prepend(panel);
        if (host.id !== 'wusoolFloatingPreferences') document.getElementById('wusoolFloatingPreferences')?.remove();
        if (sidebar) document.getElementById('wusoolPublicPreferencesBar')?.remove();
        panel.dataset.location = sidebar ? 'sidebar' : 'navbar';
        document.querySelectorAll('#wusoolLanguageButton').forEach(e => {
            if (e !== languageButton) e.remove();
        });
        document.querySelectorAll('.wxi-theme-controls,.language-switcher-floating').forEach(e => e.remove());
        sync();
    }

    // Language changes run one at a time. A click made while the page is still loading the
    // saved language waits for that load instead of being rejected, and once the visitor has
    // chosen a language in this page, a late server/initial load (persist=false) cannot undo it.
    let languageQueue = Promise.resolve();
    let languageChosenHere = false;
    function setLanguage(value, persist = true, force = false) {
        if (!['en', 'ar'].includes(value)) return Promise.reject(new Error('Invalid language.'));
        if (!persist && !force && languageChosenHere) return Promise.resolve();
        if (persist) languageChosenHere = true;
        const run = languageQueue.catch(() => { }).then(() => applyLanguage(value, persist));
        languageQueue = run;
        return run;
    }

    async function applyLanguage(value, persist) {
        changingLanguage = true;
        try {
            if (persist && isUserPage) {
                if (typeof window.WusoolUserPreferences?.saveDisplay !== 'function') {
                    throw new Error('SQL-backed User language preferences are unavailable.');
                }
                await window.WusoolUserPreferences.saveDisplay({ language: value });
            } else if (persist && window.WusoolUserPreferences) {
                await window.WusoolUserPreferences.saveDisplay({ language: value });
            }

            const focused = document.activeElement;
            const x = scrollX;
            const y = scrollY;
            const j = document.querySelector('.wusool-journey');
            const progress = j
                ? Math.max(0, Math.min(1, (y - j.offsetTop) / Math.max(1, j.offsetHeight - innerHeight)))
                : null;
            const anchor = j
                ? [...j.querySelectorAll('.journey-intro,.organization-stop,.journey-road-chapter,.academy-stop')].find(el => {
                    const top = el.getBoundingClientRect().top + y;
                    return y >= top && y < top + el.offsetHeight;
                })
                : null;
            const anchorProgress = anchor
                ? (-anchor.getBoundingClientRect().top) / Math.max(1, anchor.offsetHeight)
                : null;

            language = value;
            root.lang = value;
            root.dir = value === 'ar' ? 'rtl' : 'ltr';
            translate(document.documentElement);
            sync();

            if (persist && !isUserPage) {
                // Preserve non-User presentation compatibility for now.
                try { localStorage.setItem('wusool-language', value); } catch { }
                if (window.WusoolServices) {
                    await window.WusoolServices.rawWrite('wusool-language', value);
                }
            }

            clearError();
            document.dispatchEvent(new Event('wxi:language'));
            document.dispatchEvent(
                new CustomEvent('wusool:preferences', { detail: { language: value } })
            );

            if (persist) {
                requestAnimationFrame(() => {
                    if (focused?.isConnected) focused.focus?.({ preventScroll: true });
                    const target = anchor?.isConnected
                        ? anchor.getBoundingClientRect().top + scrollY +
                        anchorProgress * anchor.offsetHeight
                        : progress !== null && y >= j.offsetTop && y <= j.offsetTop + j.offsetHeight
                            ? j.offsetTop + progress * (j.offsetHeight - innerHeight)
                            : y;
                    window.scrollTo({ left: x, top: target, behavior: 'instant' });
                });
            }
        } catch (error) {
            reportError();
            throw error;
        } finally {
            changingLanguage = false;
        }
    }

    languageButton.addEventListener('click', async () => {
        languageButton.disabled = true;
        try {
            await setLanguage(language === 'ar' ? 'en' : 'ar');
        } catch {
            // Status already shown.
        } finally {
            languageButton.disabled = false;
        }
    });

    theme.addEventListener('change', async () => {
        theme.disabled = true;
        try {
            if (typeof window.WusoolTheme?.set !== 'function') {
                throw new Error('Theme service is unavailable.');
            }
            await window.WusoolTheme.set(theme.value, theme);
            clearError();
            sync();
        } catch {
            sync();
            reportError();
        } finally {
            theme.disabled = false;
        }
    });

    if (!isUserPage) {
        window.addEventListener('storage', e => {
            if (e.key === 'wusool-language' && ['en', 'ar'].includes(e.newValue)) {
                setLanguage(e.newValue, false, true).catch(reportError);
            }
        });
    }

    const pending = new Set();
    let frame = 0;
    const observer = new MutationObserver(records => {
        for (const r of records) {
            if (r.type === 'childList') {
                for (const node of r.addedNodes) {
                    if (!panel.contains(node)) pending.add(node);
                }
            } else if (!panel.contains(r.target)) {
                pending.add(r.target);
            }
        }
        if (pending.size && !frame) {
            frame = requestAnimationFrame(() => {
                frame = 0;
                unifyPortalHeading();
                mount();
                const work = [...pending];
                pending.clear();
                for (const node of work) {
                    if (node.isConnected && !panel.contains(node)) translate(node);
                }
            });
        }
    });

    window.WusoolPreferences = {
        get language() { return language; },
        setLanguage,
        refresh: () => { mount(); translate(); },
        translate
    };

    async function init() {
        unifyPortalHeading();
        dictionary = { ...common };
        try {
            const response = await fetch(new URL('./translations/ar.json', script.src));
            if (response.ok) {
                const data = await response.json();
                if (data && typeof data === 'object' && !Array.isArray(data)) {
                    dictionary = {
                        ...Object.fromEntries(Object.entries(data).filter(
                            ([k, v]) => typeof v === 'string' && k !== v
                        )),
                        ...common
                    };
                }
            }
        } catch {
            // Keep built-in translations.
        }
        catalogue();

        let saved = language;
        if (!isUserPage) {
            let bootstrapLanguage = '';
            try {
                bootstrapLanguage = localStorage.getItem('wusool-language') || '';
            } catch { }
            let serviceLanguage = '';
            if (window.WusoolServices?.rawRead) {
                try {
                    serviceLanguage = await window.WusoolServices.rawRead('wusool-language');
                } catch { }
            }
            saved = ['en', 'ar'].includes(serviceLanguage)
                ? serviceLanguage
                : bootstrapLanguage || language;
        }

        mount();
        await setLanguage(saved === 'ar' ? 'ar' : 'en', false);

        observer.observe(document.documentElement, {
            childList: true,
            subtree: true,
            characterData: true,
            attributes: true,
            attributeFilter: attributes
        });
        window.WusoolPreferences.ready = true;
        new MutationObserver(sync).observe(root, {
            attributes: true,
            attributeFilter: ['data-wusool-color-mode']
        });
        document.dispatchEvent(new CustomEvent('wusool:preferences', { detail: { language } }));
    }

    function start() {
        init().catch(reportError);
    }
    if (document.readyState === 'loading') {
        document.addEventListener('DOMContentLoaded', start, { once: true });
    } else {
        start();
    }
})();
