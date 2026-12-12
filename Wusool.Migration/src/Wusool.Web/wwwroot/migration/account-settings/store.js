
'use strict';

// WUSOOL Regular User - Account Settings
// Authentication and durable preferences are server-backed.
// No localStorage, sessionStorage, IndexedDB or local business persistence.

let current = null;
let checking = false;

const request = (path, options) => {
    if (typeof window.WusoolHttp?.request !== 'function') {
        throw new Error('Server HTTP adapter is unavailable.');
    }

    return window.WusoolHttp.request(path, options);
};

const login = () =>
    '/visitor/html/login.html?returnTo=' +
    encodeURIComponent((window.WusoolPagePath || location.pathname) + location.search);

const unsupported = () => {
    throw new Error(
        'This operation is not available on Account Settings.'
    );
};

const isArabic = () =>
    document.documentElement.lang === 'ar';

export const api = () => Object.freeze({
    request
});

export function errorText(error) {
    if (error?.code === 'UNAUTHENTICATED') {
        return isArabic()
            ? 'انتهت جلسة تسجيل الدخول.'
            : 'Your login session has expired.';
    }

    return error?.message || (
        isArabic()
            ? 'تعذر الاتصال بالخادم أو التحقق من الجلسة.'
            : 'Unable to contact the server or verify your session.'
    );
}

function displayError(message) {
    const host =
        document.getElementById('main-content') ||
        document.getElementById('app');

    if (!host) return;

    let status = document.getElementById(
        'account-settings-error'
    );

    if (!status) {
        status = document.createElement('p');
        status.id = 'account-settings-error';
        status.className = 'validation';
        status.setAttribute('role', 'alert');

        host.prepend(status);
    }

    status.textContent = message;
}

export function showFailure(error) {
    current = null;

    if (error?.code === 'UNAUTHENTICATED') {
        location.replace(login());
        return;
    }

    const host = document.getElementById('app');

    if (!host) {
        displayError(errorText(error));
        return;
    }

    const main = document.createElement('main');

    main.className = 'page';
    main.setAttribute('role', 'alert');
    main.textContent = errorText(error);

    host.replaceChildren(main);
}

export async function refreshAccount() {
    const value = await request('/auth/me');

    if (
        !value ||
        typeof value.id !== 'string' ||
        !value.id ||
        value.role !== 'User' ||
        value.authenticationStatus !== 'authenticated' ||
        typeof value.email !== 'string' ||
        Object.keys(value).some(
            key => ![
                'id',
                'role',
                'email',
                'authenticationStatus'
            ].includes(key)
        )
    ) {
        throw new Error('Invalid authenticated User context.');
    }

    current = Object.freeze({ ...value });

    return { ...current };
}

function preferences() {
    const service = window.WusoolUserPreferences;

    if (
        !service ||
        typeof service.initialize !== 'function' ||
        typeof service.accessibility !== 'function' ||
        typeof service.applyAccessibility !== 'function'
    ) {
        throw new Error(
            'SQL-backed user preferences are unavailable.'
        );
    }

    return service;
}

export async function initialize() {
    const account = await refreshAccount();

    await preferences().initialize();

    const verified = await refreshAccount();

    if (account.id !== verified.id) {
        throw new Error(
            'User account changed during initialization. Reload.'
        );
    }

    applySettings();

    return true;
}

export function applySettings() {
    const service = preferences();
    const settings = service.accessibility();

    if (!settings) {
        throw new Error(
            'Accessibility preferences have not loaded from the server.'
        );
    }

    service.applyAccessibility(settings);

    return settings;
}

async function logout() {
    try {
        await request('/auth/logout', {
            method: 'POST'
        });

        window.WusoolHttp.invalidate?.();

        let anonymous = false;

        try {
            await request('/auth/me');
        } catch (error) {
            if (
                error?.code === 'UNAUTHENTICATED' ||
                error?.status === 401
            ) {
                anonymous = true;
            } else {
                throw error;
            }
        }

        if (!anonymous) {
            throw new Error(
                'Logout was not confirmed by the server.'
            );
        }

        current = null;

        location.replace('/visitor/html/login.html');

    } catch (error) {
        displayError(
            isArabic()
                ? 'تعذر تأكيد تسجيل الخروج. قد تظل الجلسة نشطة.'
                : 'Sign-out could not be confirmed. Your session may still be active.'
        );

        throw error;
    }
}

export const store = Object.freeze({
    profile: () => current ? { ...current } : null,

    favorites: () => [],

    logout,

    toggleFavorite: unsupported
});

// Compatibility for legacy presentation scripts.
// This uses only the allowlisted, volatile memory bridge installed
// by user-preferences.js. Never persist account or business data here.

const allowed = new Set([
    'wusool-language',
    'wusool-font-size',
    'wusool-high-contrast',
    'wusool-motion-enabled',
    'wusool-reduce-motion',
    'wusool-focus-mode',
    'wusool-magnify',
    'wusoolCursorLight'
]);

function presentationMemory() {
    if (!window.WusoolUserPreferences) {
        throw new Error(
            'User preference memory bridge is unavailable.'
        );
    }

    // The bridge replaces native storage with volatile, page-lifetime
    // memory before this module is initialized.
    return window.localStorage;
}

window.WusoolServices = Object.freeze({
    mode: 'local',

    rawRead: async key => {
        if (!allowed.has(key)) {
            return unsupported();
        }

        return presentationMemory().getItem(key);
    },

    rawWrite: async (key, value) => {
        if (!allowed.has(key)) {
            return unsupported();
        }

        presentationMemory().setItem(key, value);
        return true;
    }
});

async function recheck() {
    if (checking || !current) return;

    checking = true;

    try {
        const previousId = current.id;
        const account = await refreshAccount();

        if (account.id !== previousId) {
            throw new Error(
                'Authenticated account changed. Reload.'
            );
        }

    } catch (error) {
        showFailure(error);

    } finally {
        checking = false;
    }
}

window.addEventListener('pageshow', event => {
    if (event.persisted) {
        void recheck();
    }
});

document.addEventListener('visibilitychange', () => {
    if (!document.hidden) {
        void recheck();
    }
});

setInterval(() => {
    if (!document.hidden) {
        void recheck();
    }
}, 15000);
