'use strict';
// Served only by the server-controlled Development gate. No business adapter mutation.
WusoolUI.enqueue(async () => {
  WusoolUI.ready(async () => {
    const form = document.getElementById('loginForm');
    const alert = document.getElementById('loginAlert');
    const password = document.getElementById('password');
    const email = document.getElementById('email');
    const http = window.WusoolHttp;
    let busy = false;
    let verified = null;
    const ar = () => document.documentElement.lang === 'ar';
    const text = (en, arabic) => ar() ? arabic : en;
    const failure = (code) => Object.assign(new Error(code), { code });
    const account = (value) => {
      if (!value || typeof value.id !== 'string' || !value.id || value.role !== 'User' ||
          value.authenticationStatus !== 'authenticated' || typeof value.email !== 'string' ||
          Object.keys(value).some(key => !['id', 'role', 'email', 'authenticationStatus'].includes(key)))
        throw failure('AUTHENTICATION_INCOMPLETE');
      return Object.freeze({ ...value });
    };
    const show = (message, success = false, offerLogout = false) => {
      alert.replaceChildren();
      alert.className = 'alert ' + (success ? 'alert-success' : 'alert-warning');
      alert.setAttribute('role', success ? 'status' : 'alert');
      const content = document.createElement('span');
      content.textContent = message;
      alert.append(content);
      if (offerLogout) {
        const signout = document.createElement('button');
        signout.type = 'button';
        signout.className = 'btn btn-outline-secondary btn-sm ms-2';
        signout.textContent = text('Sign out of server session', 'تسجيل الخروج من جلسة الخادم');
        signout.addEventListener('click', () => logout(signout));
        alert.append(signout);
      }
    };
    const showVerified = () => show(text(
      'Server session verified. Account Settings is available; dashboards and Remember Me remain unavailable.',
      'تم التحقق من جلسة الخادم. إعدادات الحساب متاحة؛ لوحات التحكم وتذكر الدخول غير متاحين.'), true, true);
    const message = (error, uncertain = false) => {
      if (uncertain) return text('Server sign-in could not be confirmed. A session may exist. Check again or sign out; no local login was attempted.',
        'تعذر تأكيد الدخول إلى الخادم. قد توجد جلسة. أعد التحقق أو سجّل الخروج؛ لم تتم محاولة دخول محلية.');
      switch (error.code) {
        case 'INVALID_CREDENTIALS': return text('The email or password is incorrect.', 'البريد الإلكتروني أو كلمة المرور غير صحيحة.');
        case 'UNAUTHENTICATED': return text('No authenticated server session.', 'لا توجد جلسة خادم موثقة.');
        case 'AUTHENTICATION_INCOMPLETE': case 'FORBIDDEN': return text('This visitor pilot cannot complete authentication for this account.', 'لا تستطيع تجربة الزائر إكمال المصادقة لهذا الحساب.');
        case 'VALIDATION_ERROR': return text('Check the highlighted fields or refresh the page to obtain a new security token.', 'تحقق من الحقول أو حدّث الصفحة للحصول على رمز أمان جديد.');
        case 'TIMEOUT': case 'NETWORK_ERROR': return text('The server could not be reached. No local login was attempted.', 'تعذر الوصول إلى الخادم. لم تتم محاولة دخول محلية.');
        default: return text('Server authentication is unavailable. No local login was attempted.', 'مصادقة الخادم غير متاحة. لم تتم محاولة دخول محلية.');
      }
    };
    const fields = (error) => {
      for (const [key, values] of Object.entries(error.fields || {})) {
        const input = [...form.elements].find(node => (node.name || node.id || '').toLowerCase() === key.split('.').pop().toLowerCase());
        if (input && typeof input.setCustomValidity === 'function') {
          input.setCustomValidity(Array.isArray(values) ? values.join(' ') : String(values));
          input.addEventListener('input', () => input.setCustomValidity(''), { once: true });
        }
      }
      form.reportValidity();
    };
    async function confirm(expected) {
      const value = account(await http.request('/auth/me'));
      if (expected && (value.id !== expected.id || value.email !== expected.email))
        throw failure('AUTHENTICATION_INCOMPLETE');
      verified = value;
      showVerified();
      return value;
    }
    async function reconcile(error, existingSession = false) {
      http.invalidate();
      try {
        const current = account(await http.request('/auth/me'));
        if (existingSession) { verified = current; showVerified(); }
        else {
          verified = null;
          show(text('A server session exists, but this sign-in attempt was not confirmed. Sign out before retrying.',
            'توجد جلسة خادم، لكن لم يتم تأكيد محاولة الدخول هذه. سجّل الخروج قبل إعادة المحاولة.'), false, true);
        }
      }
      catch (check) {
        verified = null;
        show(message(error, check.code !== 'UNAUTHENTICATED'), false, check.code !== 'UNAUTHENTICATED');
      }
    }
    async function logout(button) {
      if (busy) return;
      busy = true;
      button.disabled = true;
      try {
        http.invalidate(); // Next unsafe request obtains a fresh identity-bound token.
        await http.request('/auth/logout', { method: 'POST' });
        http.invalidate();
        let anonymous = false;
        try { await http.request('/auth/me'); }
        catch (error) { if (error.code === 'UNAUTHENTICATED') anonymous = true; else throw error; }
        if (!anonymous) throw failure('LOGOUT_UNCONFIRMED');
        verified = null;
        password.value = '';
        show(text('Server sign-out verified.', 'تم التحقق من تسجيل الخروج من الخادم.'), true);
      } catch (error) {
        verified = null;
        show(text('Server sign-out could not be confirmed. The session may still exist; retry sign-out.',
          'تعذر تأكيد الخروج من الخادم. قد تظل الجلسة قائمة؛ أعد محاولة الخروج.'), false, true);
      } finally { busy = false; button.disabled = false; }
    }

    const remember = document.getElementById('rememberMe');
    remember.checked = false;
    remember.disabled = true;
    remember.title = text('Remember Me is unavailable in this server pilot.', 'تذكر الدخول غير متاح في تجربة الخادم.');
    document.getElementById('togglePassword').addEventListener('click', (event) => {
      password.dataset.password = 'true';
      password.type = password.type === 'password' ? 'text' : 'password';
      event.currentTarget.setAttribute('aria-label', password.type === 'password' ? 'Show password' : 'Hide password');
      event.currentTarget.setAttribute('aria-pressed', String(password.type === 'text'));
    });
    WusoolUI.listen(form, 'submit', async (event) => {
      event.preventDefault();
      if (busy) return;
      if (!WusoolPasswordPolicy.accepts(password.value, 'login')) {
        password.setCustomValidity(text('Use 6+ characters, an uppercase letter, a number, and @ or _.', 'استخدم ٦ أحرف على الأقل وحرفًا كبيرًا ورقمًا و @ أو _.'));
        password.reportValidity();
        return;
      }
      if (!form.reportValidity()) return;
      busy = true;
      verified = null;
      let attempted = false;
      try {
        attempted = true;
        const result = account(await http.request('/auth/login', { method: 'POST', body: { email: email.value.trim(), password: password.value, role: 'User' } }));
        http.invalidate();
        await confirm(result);
        password.value = '';
        const destination = document.querySelector('meta[name="wusool-login-destination"]')?.content;
        // Only the server-emitted route is used; browser returnTo/storage is never read.
        if (!destination) throw failure('AUTHENTICATION_INCOMPLETE');
        location.replace(destination);
      } catch (error) {
        verified = null;
        if (error.code === 'VALIDATION_ERROR') fields(error);
        // Invalid credentials/validation are definitive failures. Ambiguous transport
        // outcomes require /me reconciliation, never a retry or a local fallback.
        const definitive = ['INVALID_CREDENTIALS', 'VALIDATION_ERROR', 'FORBIDDEN'].includes(error.code) ||
          error.code === 'AUTHENTICATION_INCOMPLETE' && error.status === 403;
        if (attempted && !definitive)
          await reconcile(error);
        else show(message(error));
      } finally { busy = false; }
    });
    password.addEventListener('input', () => password.setCustomValidity(''));
    const modal = document.getElementById('forgotPasswordModal');
    const resetEmail = document.getElementById('resetEmail');
    const resetMessage = document.getElementById('resetMessage');
    modal.addEventListener('hidden.bs.modal', () => document.getElementById('forgotPasswordButton').focus());
    resetEmail.required = true;
    document.getElementById('forgotPasswordButton').addEventListener('click', () => {
      resetEmail.value = email.value;
      resetMessage.classList.add('d-none');
      bootstrap.Modal.getOrCreateInstance(modal).show();
    });
    document.getElementById('sendResetButton').addEventListener('click', () => {
      if (!resetEmail.reportValidity()) return;
      resetMessage.className = 'alert alert-warning mt-3';
      resetMessage.setAttribute('role', 'status');
      resetMessage.textContent = text('Password recovery is unavailable in this pilot. No request was sent.', 'استعادة كلمة المرور غير متاحة في هذه التجربة. لم يُرسل أي طلب.');
    });
    // Existing sessions are shown for explicit sign-out; only a newly confirmed
    // form login navigates, using the server-selected destination above.
    try { await confirm(); }
    catch (error) {
      verified = null;
      if (error.code !== 'UNAUTHENTICATED') show(message(error), false, true);
    }
    addEventListener('pageshow', (event) => { if (event.persisted) reconcile(failure('SESSION_UNVERIFIED'), true); });
  });
});
