
'use strict';

// User preferences are persisted exclusively through server APIs.
// Legacy scripts receive temporary memory, never durable browser storage.
(() => {
    const values = new Map();

    const allowed = new Set([
        'wusool-language',
        'language',
        'wusool-font-size',
        'wusool-high-contrast',
        'wusool-motion-enabled',
        'wusool-reduce-motion',
        'wusool-focus-mode',
        'wusool-magnify',
        'wusoolCursorLight',
        'wusool-theme',
        'wusool-color-mode'
    ]);

    // Map SDKs (Google Maps probes "__sak", "gm_*", ...) get the same volatile memory
    // allowance as /migration/frontend/ui-storage.js; nothing reaches native Web Storage.
    const sdk = key => /^(?:__sak$|maps\/|google|gm[_:-]|_?gmaps)/i.test(String(key));

    const guard = key => {
        if (!allowed.has(String(key)) && !sdk(key)) {
            throw Error('Browser persistence is unavailable.');
        }
    };

    const memory = Object.freeze({
        getItem: key => {
            guard(key);
            return values.get(String(key)) ?? null;
        },
        setItem: (key, value) => {
            guard(key);
            values.set(String(key), String(value));
        },
        removeItem: key => {
            guard(key);
            values.delete(String(key));
        },
        clear: () => values.clear(),
        key: i => [...values.keys()][i] ?? null,
        get length() {
            return values.size;
        }
    });

    Object.defineProperty(window, 'localStorage', {
        value: memory,
        configurable: false
    });

    Object.defineProperty(window, 'sessionStorage', {
        value: memory,
        configurable: false
    });

    Object.defineProperty(window, 'indexedDB', {
        get() {
            throw Error('Browser persistence is unavailable.');
        },
        configurable: false
    });

    let display = null;
    let access = null;
    let initializing = null;
    let owner = null;
    let busy = false;

    // Pages without the portal HTTP client (older visitor pages) still save language/theme:
    // a minimal same-origin JSON call to the same /api endpoints, with the antiforgery token.
    const fallbackRequest = async (path, options = {}) => {
        const headers = { Accept: 'application/json', ...(options.headers || {}) };
        let body;
        if (options.body !== undefined) {
            const token = await (await fetch('/api/auth/antiforgery', { credentials: 'same-origin', cache: 'no-store' })).json();
            if (!token?.requestToken) throw Error('Security token unavailable.');
            headers['X-CSRF-TOKEN'] = token.requestToken;
            headers['Content-Type'] = 'application/json';
            body = JSON.stringify(options.body);
        }
        const response = await fetch('/api' + path, { method: options.method || 'GET', headers, body, credentials: 'same-origin', cache: 'no-store' });
        const text = await response.text();
        const data = text ? JSON.parse(text) : null;
        if (!response.ok) {
            const failure = Error(data?.message || data?.detail || data?.title || 'Server request failed.');
            failure.status = response.status;
            failure.code = data?.code;
            throw failure;
        }
        return data;
    };

    const request = (path, options) =>
        typeof window.WusoolHttp?.request === 'function'
            ? window.WusoolHttp.request(path, options)
            : fallbackRequest(path, options);

    const ar = () => document.documentElement.lang === 'ar';

    function failure(error) {
        let status = document.getElementById('user-preferences-status');

        if (!status) {
            status = document.createElement('p');
            status.id = 'user-preferences-status';
            status.className = 'validation';
            status.setAttribute('role', 'alert');

            (document.querySelector('main') || document.body)
                .prepend(status);
        }

        status.textContent = ar()
            ? 'لم تُحفظ التفضيلات. أعد تحميل الصفحة للتحقق من إعدادات حسابك.'
            : 'Preferences were not saved. Reload to check your account settings.';

        return error;
    }

    function normalizeVersion(version) {
        if (typeof version !== 'string') {
            throw Error('Missing server version. Reload.');
        }

        const normalized = version.replaceAll('-', '').toLowerCase();

        if (!/^[0-9a-f]{32}$/.test(normalized)) {
            throw Error('Invalid server version. Reload.');
        }

        return normalized;
    }

    function validateDisplay(value) {
        if (
            !value ||
            typeof value.exists !== 'boolean' ||
            !['en', 'ar'].includes(value.language) ||
            !['light', 'dark', 'system'].includes(value.theme)
        ) {
            throw Error('Invalid server display preferences.');
        }

        if (value.exists) {
            normalizeVersion(value.version);
        } else if (value.version !== null) {
            throw Error('Invalid initial display version.');
        }

        return value;
    }

    function validateAccessibility(value) {
        if (!value || typeof value !== 'object') {
            throw Error('Invalid accessibility response.');
        }

        const settings = value.settings;

        if (
            !settings ||
            !['normal', 'large', 'xlarge'].includes(settings.size)
        ) {
            throw Error('Invalid accessibility settings.');
        }

        for (const key of [
            'contrast',
            'motion',
            'focus',
            'magnify'
        ]) {
            if (typeof settings[key] !== 'boolean') {
                throw Error('Invalid accessibility switch: ' + key);
            }
        }

        if (typeof value.exists !== 'boolean') {
            throw Error('Invalid accessibility existence flag.');
        }

        if (value.exists) {
            normalizeVersion(value.version);
        } else if (value.version !== null) {
            throw Error('Invalid initial accessibility version.');
        }

        return value;
    }

    function applyAccessibility(settings) {
        const sizes = {
            normal: '16px',
            large: '18px',
            xlarge: '20px'
        };

        document.documentElement.style.fontSize =
            sizes[settings.size] || sizes.normal;

        for (const key of [
            'contrast',
            'motion',
            'focus',
            'magnify'
        ]) {
            document.documentElement.classList.toggle(
                'a11y-' + key,
                settings[key]
            );
        }
    }

    async function ready() {
        if (window.WusoolPreferences?.ready) return;

        await new Promise((resolve, reject) => {
            let finished = false;

            const cleanup = () => {
                document.removeEventListener('wusool:preferences', check);
                clearTimeout(timeout);
            };

            const check = () => {
                if (finished || !window.WusoolPreferences?.ready) return;

                finished = true;
                cleanup();
                resolve();
            };

            document.addEventListener('wusool:preferences', check);

            const timeout = setTimeout(() => {
                if (finished) return;

                finished = true;
                cleanup();

                if (window.WusoolPreferences?.ready) {
                    resolve();
                } else {
                    reject(Error('Language initialization unavailable.'));
                }
            }, 15000);

            queueMicrotask(check);
        });
    }

    async function initialize() {
        if (initializing) return initializing;

        initializing = (async () => {
            const account = await request('/auth/me');

            if (
                account?.role !== 'User' ||
                account.authenticationStatus !== 'authenticated' ||
                typeof account.id !== 'string'
            ) {
                throw Error('Authenticated User session required.');
            }

            owner = account.id;

            const results = await Promise.all([
                request('/users/me/display-preferences'),
                request('/users/me/accessibility-preferences')
            ]);

            display = validateDisplay(results[0]);
            access = validateAccessibility(results[1]);

            await ready();

            await window.WusoolPreferences.setLanguage(
                display.language,
                false
            );

            await window.WusoolTheme.set(
                display.theme,
                null,
                false
            );

            applyAccessibility(access.settings);

            return true;
        })();

        try {
            return await initializing;
        } catch (error) {
            initializing = null;
            throw error;
        }
    }

    async function verifyOwner() {
        const account = await request('/auth/me');

        if (
            account?.id !== owner ||
            account.role !== 'User' ||
            account.authenticationStatus !== 'authenticated'
        ) {
            throw Error('User session changed. Reload.');
        }
    }

    function versionHeaders(value) {
        if (value.exists === false && value.version === null) {
            return { 'If-None-Match': '*' };
        }

        if (value.exists !== true) {
            throw Error('Invalid preference state. Reload.');
        }

        return {
            'If-Match': '"' + normalizeVersion(value.version) + '"'
        };
    }

    async function saveDisplay(patch) {
        let acquired = false;

        try {
            await initialize();

            // Wait for a save already in flight (e.g. a theme click right after a language
            // click) instead of rejecting the visitor's second change.
            for (let waited = 0; busy && waited < 15000; waited += 50) {
                await new Promise(resolve => setTimeout(resolve, 50));
            }
            if (busy) {
                throw Error('Another preference save is running.');
            }

            busy = true;
            acquired = true;

            await verifyOwner();

            const put = current => {
                const body = { language: current.language, theme: current.theme, ...patch };
                if (
                    !['en', 'ar'].includes(body.language) ||
                    !['light', 'dark', 'system'].includes(body.theme)
                ) {
                    throw Error('Invalid display preferences.');
                }
                return request('/users/me/display-preferences', {
                    method: 'PUT',
                    headers: versionHeaders(current),
                    body
                });
            };

            let response;
            try {
                response = await put(display);
            } catch (error) {
                // Another tab (or the account settings page) saved first, so this tab's
                // version is stale. Re-read the account's current preferences, keep the other
                // field as saved there, apply only this change, and retry once.
                if (error?.status !== 412 && error?.status !== 409) throw error;
                display = validateDisplay(await request('/users/me/display-preferences'));
                response = await put(display);
            }

            const saved = validateDisplay(response);

            if (!saved.exists) {
                throw Error('Server did not confirm display save.');
            }

            display = saved;

            document.getElementById('user-preferences-status')?.remove();

            return display;
        } catch (error) {
            throw failure(error);
        } finally {
            if (acquired) busy = false;
        }
    }

    async function saveAccessibility(draft) {
        let acquired = false;

        try {
            await initialize();

            if (busy) {
                throw Error('Another preference save is running.');
            }

            busy = true;
            acquired = true;

            await verifyOwner();

            if (
                !draft ||
                !['normal', 'large', 'xlarge'].includes(draft.size)
            ) {
                throw Error('Invalid font size.');
            }

            for (const key of [
                'contrast',
                'motion',
                'focus',
                'magnify'
            ]) {
                if (typeof draft[key] !== 'boolean') {
                    throw Error('Invalid accessibility preference: ' + key);
                }
            }

            const body = {
                size: draft.size,
                contrast: draft.contrast,
                motion: draft.motion,
                focus: draft.focus,
                magnify: draft.magnify
            };

            const saved = validateAccessibility(
                await request(
                    '/user/actions/accessibility-preferences/save',
                    {
                        method: 'POST',
                        headers: versionHeaders(access),
                        body
                    }
                )
            );

            if (!saved.exists) {
                throw Error('Server did not confirm accessibility save.');
            }

            access = saved;

            applyAccessibility(access.settings);

            document.getElementById('user-preferences-status')?.remove();

            return access.settings;
        } catch (error) {
            if (access?.settings) {
                applyAccessibility(access.settings);
            }

            throw failure(error);
        } finally {
            if (acquired) busy = false;
        }
    }

    window.WusoolUserPreferences = Object.freeze({
        initialize,
        saveDisplay,
        saveAccessibility,
        applyAccessibility,
        accessibility: () => access?.settings ?? null
    });
})();
