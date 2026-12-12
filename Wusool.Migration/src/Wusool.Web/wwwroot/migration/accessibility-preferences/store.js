
import {
    store as session,
    initialize as initializeSession,
    refreshAccount,
    showFailure
} from '../account-settings/store.js';

export { refreshAccount, showFailure };

export const errorText = error =>
    error?.message ||
    (
        document.documentElement.lang === 'ar'
            ? 'تعذر حفظ التفضيلات.'
            : 'Preferences could not be saved.'
    );

const path = '/users/me/accessibility-preferences';

const sizes = ['normal', 'large', 'xlarge'];
const flags = ['contrast', 'motion', 'focus', 'magnify'];

let value = null;
let owner = null;
let saving = false;

const request = (url, options) =>
    window.WusoolHttp.request(url, options);

export const api = () => Object.freeze({
    request
});

function validateSettings(settings) {
    if (
        !settings ||
        typeof settings !== 'object' ||
        Array.isArray(settings) ||
        !sizes.includes(settings.size)
    ) {
        throw new Error('Invalid accessibility settings.');
    }

    if (
        Object.keys(settings).length !== 5 ||
        Object.keys(settings).some(
            key => key !== 'size' && !flags.includes(key)
        )
    ) {
        throw new Error('All five preferences are required.');
    }

    for (const key of flags) {
        if (typeof settings[key] !== 'boolean') {
            throw new Error(
                `Invalid accessibility preference: ${key}`
            );
        }
    }

    return {
        size: settings.size,
        contrast: settings.contrast,
        motion: settings.motion,
        focus: settings.focus,
        magnify: settings.magnify
    };
}

function normalizeVersion(version) {
    if (typeof version !== 'string') {
        throw new Error('Missing server version. Reload.');
    }

    const normalized = version.replaceAll('-', '').toLowerCase();

    if (!/^[0-9a-f]{32}$/.test(normalized)) {
        throw new Error('Invalid server version. Reload.');
    }

    return normalized;
}

function validate(response) {
    if (
        !response ||
        typeof response !== 'object' ||
        Array.isArray(response) ||
        typeof response.exists !== 'boolean'
    ) {
        throw new Error('Invalid server preferences response.');
    }

    if (
        Object.keys(response).some(
            key => !['exists', 'settings', 'version'].includes(key)
        )
    ) {
        throw new Error('Unexpected server preferences fields.');
    }

    const settings = validateSettings(response.settings);

    if (response.exists) {
        normalizeVersion(response.version);
    } else if (response.version !== null) {
        throw new Error('Invalid initial preferences version.');
    }

    return {
        exists: response.exists,
        version: response.version,
        settings
    };
}

function headersFor(current) {
    if (!current.exists && current.version === null) {
        return {
            'If-None-Match': '*'
        };
    }

    if (!current.exists) {
        throw new Error('Invalid preference state. Reload.');
    }

    return {
        'If-Match': `"${normalizeVersion(current.version)}"`
    };
}

export async function initialize() {
    await initializeSession();

    const account = await refreshAccount();

    if (
        !account ||
        account.id !== session.profile()?.id
    ) {
        throw new Error('User session changed. Reload.');
    }

    owner = account.id;

    const response = await request(path);

    value = validate(response);

    applySettings(value.settings);

    return true;
}

export function applySettings(draft = value?.settings) {
    if (!draft) return;

    const settings = validateSettings(draft);

    const fontSizes = {
        normal: '16px',
        large: '18px',
        xlarge: '20px'
    };

    document.documentElement.style.fontSize =
        fontSizes[settings.size];

    for (const key of flags) {
        document.documentElement.classList.toggle(
            `a11y-${key}`,
            settings[key]
        );
    }
}

export const store = Object.freeze({
    profile: session.profile,
    favorites: session.favorites,
    logout: session.logout,
    toggleFavorite: session.toggleFavorite,

    settings: () => {
        if (!value) {
            throw new Error(
                'Accessibility preferences have not loaded.'
            );
        }

        return { ...value.settings };
    },

    async saveSettings(draft) {
        if (!value || !owner) {
            throw new Error(
                'Accessibility preferences have not loaded.'
            );
        }

        if (saving) {
            throw new Error(
                'A preferences save is already in progress.'
            );
        }

        const body = validateSettings(draft);

        saving = true;

        try {
            const account = await refreshAccount();

            if (
                !account ||
                account.id !== owner ||
                session.profile()?.id !== owner
            ) {
                throw new Error('User session changed. Reload.');
            }

            const saved = await request(path, {
                method: 'PUT',
                headers: headersFor(value),
                body
            });

            const verified = validate(saved);

            if (!verified.exists) {
                throw new Error(
                    'Server did not confirm preferences save.'
                );
            }

            value = verified;

            applySettings(value.settings);

            return true;

        } catch (error) {
            // Restore the last server-confirmed settings.
            applySettings(value.settings);
            throw error;

        } finally {
            saving = false;
        }
    }
});
