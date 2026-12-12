
'use strict';

// WUSOOL Regular User Profile
// All durable profile and CV operations use authenticated server APIs.
// No browser business storage, simulated saves, or SQLite.

import {
    store as session,
    initialize as initializeSession,
    refreshAccount,
    showFailure as sessionFailure,
    applySettings
} from '../account-settings/store.js';

export { applySettings, refreshAccount };

const PROFILE_PATH = '/users/me/profile';
const CV_DOWNLOAD_PATH = '/user/actions/profile/cv/download';

const MAX_CV_SIZE = 8 * 1024 * 1024;

const careerFields = Object.freeze([
    'city',
    'educationLevel',
    'university',
    'major',
    'graduationYear',
    'gpa',
    'employmentStatus',
    'yearsExperience',
    'skills',
    'linkedinUrl',
    'portfolioUrl',
    'professionalSummary'
]);

const versionPattern = /^[0-9a-f]{32}$/i;

const allowedCvTypes = Object.freeze({
    pdf: ['application/pdf'],
    doc: [
        'application/msword',
        'application/octet-stream'
    ],
    docx: [
        'application/vnd.openxmlformats-officedocument.wordprocessingml.document',
        'application/zip',
        'application/octet-stream'
    ]
});

let data = null;
let missing = false;
let owner = null;
let initialized = false;
let saving = false;
let downloading = false;
let downloadUrl = null;

const isArabic = () =>
    document.documentElement.lang === 'ar';

const request = (path, options) => {
    if (typeof window.WusoolHttp?.request !== 'function') {
        throw new Error('WUSOOL server adapter is unavailable.');
    }

    return window.WusoolHttp.request(path, options);
};

export const api = () => Object.freeze({
    request
});

function createError(message, code, status) {
    const error = new Error(message);

    if (code) error.code = code;
    if (status) error.status = status;

    return error;
}

export function errorText(error) {
    const messages = {
        CONFLICT: [
            'The profile changed. Your input is preserved. Reload before saving.',
            'تم تعديل الملف الشخصي. بقيت مدخلاتك محفوظة في النموذج. أعد التحميل قبل الحفظ.'
        ],

        PRECONDITION_REQUIRED: [
            'Reload the profile before saving.',
            'أعد تحميل الملف الشخصي قبل الحفظ.'
        ],

        PROFILE_UNAVAILABLE: [
            'Profile or private CV storage is unavailable. Reload to verify any unconfirmed save.',
            'الملف الشخصي أو تخزين السيرة غير متاح. أعد التحميل للتحقق من أي حفظ غير مؤكد.'
        ],

        INVALID_FILE: [
            'Choose a valid PDF, DOC or DOCX CV up to 8 MiB.',
            'اختر ملف سيرة PDF أو DOC أو DOCX بحجم لا يتجاوز ٨ ميبيبايت.'
        ],

        FILE_TOO_LARGE: [
            'The CV exceeds the 8 MiB limit.',
            'حجم السيرة الذاتية أكبر من ٨ ميبيبايت.'
        ],

        PARTIAL_PROFILE_SAVE: [
            'Profile fields were saved, but CV upload was not confirmed. Reload before trying again.',
            'تم حفظ بيانات الملف الشخصي، لكن رفع السيرة لم يتأكد. أعد التحميل قبل المحاولة.'
        ],

        SAVE_IN_PROGRESS: [
            'A profile save is already running.',
            'عملية حفظ الملف الشخصي قيد التنفيذ.'
        ],

        UNAUTHENTICATED: [
            'Your login session has expired.',
            'انتهت جلسة تسجيل الدخول.'
        ]
    };

    if (
        error?.status === 412 ||
        error?.code === 'CONFLICT'
    ) {
        return messages.CONFLICT[isArabic() ? 1 : 0];
    }

    if (
        error?.status === 428 ||
        error?.code === 'PRECONDITION_REQUIRED'
    ) {
        return messages.PRECONDITION_REQUIRED[isArabic() ? 1 : 0];
    }

    const message = messages[error?.code];

    return message?.[isArabic() ? 1 : 0] ||
        error?.message ||
        (
            isArabic()
                ? 'تعذر تنفيذ العملية على الملف الشخصي.'
                : 'The profile operation could not be completed.'
        );
}

export function showFailure(error) {
    data = null;
    initialized = false;

    if (
        error?.code === 'UNAUTHENTICATED' ||
        error?.status === 401
    ) {
        sessionFailure(error);
        return;
    }

    const host = document.getElementById('app');

    if (!host) return;

    const main = document.createElement('main');

    main.className = 'page';
    main.setAttribute('role', 'alert');
    main.textContent = errorText(error);

    host.replaceChildren(main);
}

function validateProfile(value) {
    if (
        !value ||
        typeof value !== 'object' ||
        Array.isArray(value) ||
        typeof value.name !== 'string' ||
        typeof value.phone !== 'string' ||
        typeof value.version !== 'string' ||
        !versionPattern.test(value.version) ||
        !value.career ||
        typeof value.career !== 'object' ||
        Array.isArray(value.career)
    ) {
        throw new Error('Invalid server profile response.');
    }

    const validRootFields = [
        'name',
        'phone',
        'career',
        'cv',
        'version'
    ];

    if (
        Object.keys(value).some(
            key => !validRootFields.includes(key)
        )
    ) {
        throw new Error('Unexpected profile response fields.');
    }

    if (
        Object.keys(value.career).some(
            key => !careerFields.includes(key)
        )
    ) {
        throw new Error('Unexpected career profile fields.');
    }

    for (const key of careerFields) {
        const field = value.career[key];

        if (
            field !== null &&
            typeof field !== 'string'
        ) {
            throw new Error(
                'Invalid career field: ' + key
            );
        }
    }

    if (value.cv !== null) {
        const cv = value.cv;

        const validCvFields = [
            'id',
            'name',
            'type',
            'size',
            'createdAt'
        ];

        if (
            !cv ||
            typeof cv !== 'object' ||
            Array.isArray(cv) ||
            typeof cv.id !== 'string' ||
            !cv.id ||
            typeof cv.name !== 'string' ||
            !cv.name ||
            typeof cv.type !== 'string' ||
            !cv.type ||
            !Number.isSafeInteger(cv.size) ||
            cv.size <= 0 ||
            cv.size > MAX_CV_SIZE ||
            typeof cv.createdAt !== 'string' ||
            Object.keys(cv).some(
                key => !validCvFields.includes(key)
            )
        ) {
            throw new Error('Invalid private CV metadata.');
        }
    }

    return structuredClone(value);
}

function validateDraft(value) {
    if (
        !value ||
        typeof value !== 'object' ||
        Array.isArray(value) ||
        typeof value.name !== 'string' ||
        !value.name.trim() ||
        typeof value.phone !== 'string' ||
        !value.phone.trim() ||
        !value.career ||
        typeof value.career !== 'object' ||
        Array.isArray(value.career)
    ) {
        throw createError(
            isArabic()
                ? 'أدخل الاسم ورقم الهاتف بشكل صحيح.'
                : 'Enter a valid name and phone number.',
            'VALIDATION_ERROR',
            400
        );
    }

    const career = {};

    for (const field of careerFields) {
        const input = value.career[field];

        if (
            input !== null &&
            input !== undefined &&
            typeof input !== 'string'
        ) {
            throw createError(
                'Invalid career profile field: ' + field,
                'VALIDATION_ERROR',
                400
            );
        }

        career[field] = input ?? null;
    }

    return {
        name: value.name,
        phone: value.phone,
        career
    };
}

function validateCv(file) {
    if (file === null || file === undefined) {
        return null;
    }

    if (!(file instanceof File)) {
        throw createError(
            errorText({ code: 'INVALID_FILE' }),
            'INVALID_FILE',
            400
        );
    }

    if (
        file.size <= 0 ||
        file.size > MAX_CV_SIZE
    ) {
        throw createError(
            errorText({
                code: file.size > MAX_CV_SIZE
                    ? 'FILE_TOO_LARGE'
                    : 'INVALID_FILE'
            }),
            file.size > MAX_CV_SIZE
                ? 'FILE_TOO_LARGE'
                : 'INVALID_FILE',
            400
        );
    }

    const extension = file.name
        .split('.')
        .pop()
        ?.toLowerCase();

    const acceptedTypes = allowedCvTypes[extension];

    if (
        !acceptedTypes ||
        (
            file.type &&
            !acceptedTypes.includes(file.type.toLowerCase())
        )
    ) {
        throw createError(
            errorText({ code: 'INVALID_FILE' }),
            'INVALID_FILE',
            400
        );
    }

    // The backend remains responsible for content validation,
    // malware checks, access control, and storage authorization.
    return file;
}

function versionHeaders() {
    if (missing) {
        return {
            'If-None-Match': '*'
        };
    }

    if (!data?.version || !versionPattern.test(data.version)) {
        throw createError(
            'Profile version unavailable. Reload.',
            'PRECONDITION_REQUIRED',
            428
        );
    }

    return {
        'If-Match': '"' + data.version.toLowerCase() + '"'
    };
}

async function checkOwner() {
    if (!initialized || !owner) {
        throw new Error(
            'Profile has not been initialized. Reload.'
        );
    }

    const account = await refreshAccount();

    if (
        account?.id !== owner ||
        session.profile()?.id !== owner ||
        account.role !== 'User' ||
        account.authenticationStatus !== 'authenticated'
    ) {
        throw createError(
            'Server account changed. Reload the profile.',
            'UNAUTHENTICATED',
            401
        );
    }

    return account;
}

function clearDownloadUrl() {
    if (!downloadUrl) return;

    URL.revokeObjectURL(downloadUrl);
    downloadUrl = null;
}

window.addEventListener(
    'pagehide',
    clearDownloadUrl
);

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

    data = null;
    missing = false;
    initialized = false;

    try {
        const response = await request(PROFILE_PATH);

        data = validateProfile(response);

    } catch (error) {
        if (
            error?.status === 404 &&
            error?.code === 'PROFILE_NOT_FOUND'
        ) {
            data = null;
            missing = true;
        } else {
            throw error;
        }
    }

    initialized = true;

    return true;
}

export const store = Object.freeze({
    profile: () => {
        const account = session.profile();

        return {
            id: owner,
            role: account?.role,
            email: account?.email,
            name: data?.name || '',
            phone: data?.phone || '',
            career: {
                ...(data?.career || {}),
                ...(
                    data?.cv
                        ? {
                            cvDocument: {
                                ...data.cv,
                                uploaded: true
                            },
                            cvFileName: data.cv.name
                        }
                        : {}
                )
            }
        };
    },

    isMissing: () => missing,

    favorites: () => [],

    toggleFavorite: () => {
        throw new Error(
            'Favorites are unavailable on Profile.'
        );
    },

    logout: session.logout,

    async downloadCv() {
        if (downloading) {
            throw new Error(
                'A CV download is already running.'
            );
        }

        downloading = true;

        try {
            await checkOwner();

            if (!data?.cv) {
                throw new Error('No CV is attached.');
            }

            const response = await fetch(
                CV_DOWNLOAD_PATH,
                {
                    method: 'GET',
                    credentials: 'same-origin',
                    headers: {
                        'If-Match': '"' + data.version + '"'
                    },
                    cache: 'no-store'
                }
            );

            if (!response.ok) {
                let problem = null;

                try {
                    problem = await response.json();
                } catch {
                    // The server did not return JSON.
                }

                const code =
                    problem?.code ||
                    problem?.extensions?.code ||
                    (
                        response.status === 401
                            ? 'UNAUTHENTICATED'
                            : 'PROFILE_UNAVAILABLE'
                    );

                throw createError(
                    problem?.detail || 'CV download failed.',
                    code,
                    response.status
                );
            }

            const responseType = response.headers
                .get('content-type')
                ?.split(';')[0]
                ?.trim()
                ?.toLowerCase();

            const expectedType = data.cv.type.toLowerCase();

            if (responseType !== expectedType) {
                throw new Error(
                    'CV download content type does not match.'
                );
            }

            const blob = await response.blob();

            if (
                blob.size <= 0 ||
                blob.size > MAX_CV_SIZE ||
                blob.size !== data.cv.size
            ) {
                throw new Error(
                    'CV download size does not match the saved file.'
                );
            }

            clearDownloadUrl();

            downloadUrl = URL.createObjectURL(blob);

            const link = document.createElement('a');

            link.href = downloadUrl;
            link.download = data.cv.name;
            link.style.display = 'none';

            document.body.append(link);
            link.click();
            link.remove();

            return true;

        } catch (error) {
            if (
                error?.status === 401 ||
                error?.status === 403
            ) {
                sessionFailure(error);
            }

            throw error;

        } finally {
            downloading = false;
        }
    },

    async saveProfile(value, cv = null) {
        if (saving) {
            throw createError(
                errorText({ code: 'SAVE_IN_PROGRESS' }),
                'SAVE_IN_PROGRESS'
            );
        }

        const body = validateDraft(value);
        const file = validateCv(cv);

        saving = true;

        try {
            await checkOwner();

            // Use the version loaded when editing began.
            // Never refresh the profile immediately before saving.
            const headers = versionHeaders();

            const response = await request(
                PROFILE_PATH,
                {
                    method: missing ? 'POST' : 'PATCH',
                    headers,
                    body
                }
            );

            // Profile fields are confirmed only after the server
            // returns a valid updated representation.
            data = validateProfile(response);
            missing = false;

            if (file) {
                const form = new FormData();

                form.append('file', file);

                try {
                    const cvResponse = await request(
                        PROFILE_PATH + '/cv',
                        {
                            method: 'PUT',
                            headers: {
                                'If-Match': '"' + data.version + '"'
                            },
                            body: form
                        }
                    );

                    data = validateProfile(cvResponse);

                } catch (error) {
                    // Profile fields may already be committed.
                    // Never present this as a complete success.
                    throw createError(
                        errorText({
                            code: 'PARTIAL_PROFILE_SAVE'
                        }),
                        'PARTIAL_PROFILE_SAVE'
                    );
                }
            }

            clearDownloadUrl();

            return structuredClone(data);

        } finally {
            saving = false;
        }
    }
});
