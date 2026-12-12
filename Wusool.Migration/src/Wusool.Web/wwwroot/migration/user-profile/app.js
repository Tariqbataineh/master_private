
'use strict';

// WUSOOL Regular User Profile UI.
// All persistent data is handled by the authenticated server store.

import { href, icon, esc, toast } from './components.js';
import { shell, heading } from './ui.js?v=reference-art';
import { mountProfileHub } from './profile-hub.js';

import {
    store,
    initialize,
    showFailure,
    applySettings,
    errorText
} from './store.js';

const params = new URLSearchParams(location.search);

const text = (en, ar) =>
    document.documentElement.lang === 'ar' ? ar : en;

const careerFields = [
    ['city', 'City'],
    ['educationLevel', 'Education Level'],
    ['university', 'University'],
    ['major', 'Major'],
    ['graduationYear', 'Graduation Year'],
    ['gpa', 'GPA'],
    ['employmentStatus', 'Employment Status'],
    ['yearsExperience', 'Years of Experience'],
    ['skills', 'Skills'],
    ['linkedinUrl', 'LinkedIn Profile URL'],
    ['portfolioUrl', 'Portfolio URL']
];

const profileLinks = [
    ['Personal Information', 'user-profile', 'user'],
    ['Accessibility Settings', 'accessibility-preferences', 'access'],
    ['Favorites', 'saved-places', 'heart'],
    ['Language & Appearance', 'account-settings', 'globe']
];

let submitting = false;
let downloading = false;

function profileMenu(active) {
    return `
    <aside
      class="profile-menu"
      aria-label="Account Settings"
    >
      ${profileLinks.map(([title, route, itemIcon]) => `
        <a
          class="${active === route ? 'active' : ''}"
          href="${href(route)}"
          ${active === route ? 'aria-current="page"' : ''}
        >
          ${icon(itemIcon)}
          ${title}
        </a>
      `).join('')}
    </aside>
  `;
}

function careerInputs(career) {
    return careerFields.map(([key, title]) => {
        const value = career[key] ?? '';

        const isUrl = key.endsWith('Url');

        return `
      <label class="field">
        ${title}

        <input
          name="career:${key}"
          value="${esc(String(value))}"
          ${isUrl ? 'type="url" dir="ltr"' : 'type="text"'}
          readonly
        >
      </label>
    `;
    }).join('');
}

function cvInformation(career) {
    if (
        career.cvDocument?.uploaded === true
    ) {
        const fileName =
            career.cvFileName ||
            career.cvDocument.name ||
            'Uploaded CV';

        return `
      <a
        href="/user/actions/profile/cv/download"
        data-cv-download
      >
        ${text('Uploaded CV:', 'السيرة الذاتية المرفوعة:')}
        ${esc(fileName)}
      </a>
    `;
    }

    return text(
        'No CV has been uploaded.',
        'لم يتم رفع سيرة ذاتية بعد.'
    );
}

function showFormError(form, error) {
    const status = form.querySelector(
        '[data-profile-error]'
    );

    if (!status) return;

    status.textContent =
        typeof error === 'string'
            ? error
            : errorText(error);

    status.tabIndex = -1;
    status.focus();
}

function clearFormError(form) {
    const status = form.querySelector(
        '[data-profile-error]'
    );

    if (status) {
        status.textContent = '';
    }
}

function setEditing(form, editing) {
    const editButton = document.querySelector(
        '[data-edit-profile]'
    );

    const actions = form.querySelector(
        '.profile-save'
    );

    const cvField = form.querySelector(
        '[data-cv-field]'
    );

    form.querySelectorAll(
        'input:not([type="file"]), textarea'
    ).forEach(element => {
        if (element.name === 'email') {
            element.readOnly = true;
        } else {
            element.readOnly = !editing;
        }
    });

    if (editButton) {
        editButton.hidden = editing;
    }

    if (actions) {
        actions.hidden = !editing;
    }

    if (cvField) {
        cvField.hidden = !editing;
    }

    if (editing) {
        const nameInput = form.elements.namedItem(
            'name'
        );

        nameInput?.focus();
    }
}

function collectForm(form) {
    const formData = new FormData(form);

    const name = String(
        formData.get('name') || ''
    ).trim();

    const phone = String(
        formData.get('phone') || ''
    ).trim();

    if (!name || !phone) {
        throw new Error(
            text(
                'Name and phone number are required.',
                'الاسم ورقم الهاتف مطلوبان.'
            )
        );
    }

    const career = {};

    for (const [key] of careerFields) {
        career[key] = String(
            formData.get(`career:${key}`) ?? ''
        ).trim();
    }

    career.professionalSummary = String(
        formData.get('career:professionalSummary') ?? ''
    ).trim();

    const selectedFile = formData.get('cv');

    const cv =
        selectedFile instanceof File &&
            selectedFile.size > 0
            ? selectedFile
            : null;

    if (cv) {
        const allowed = /\.(pdf|doc|docx)$/i;

        if (
            !allowed.test(cv.name) ||
            cv.size > 8 * 1024 * 1024
        ) {
            throw new Error(
                text(
                    'Choose a PDF, DOC or DOCX file up to 8 MiB.',
                    'اختر ملف PDF أو DOC أو DOCX بحجم لا يتجاوز ٨ ميبيبايت.'
                )
            );
        }
    }

    return {
        value: {
            name,
            phone,
            career
        },
        cv
    };
}

function renderProfile() {
    const profile = store.profile();

    const career = profile.career || {};

    const initial =
        profile.name?.trim().charAt(0) || 'U';

    shell(`
    ${heading('My Profile', 'Manage your personal information, accessibility, and preferences.', { art: '/migration/frontend/portal/reference-art/user-profile.jpg', compact: true })}

    <div class="profile-layout">
      ${profileMenu('user-profile')}

      <section class="panel profile-card">

        <div class="profile-avatar">
          <span class="avatar-initial large-avatar">
            ${esc(initial)}
          </span>

          <div>
            <h3>${esc(profile.name || '')}</h3>
            <p>${esc(profile.email || '')}</p>
          </div>

          <button
            class="btn primary"
            type="button"
            data-edit-profile
          >
            Edit Profile
          </button>
        </div>

        <form
          class="profile-fields"
          id="profile-form"
        >
          <h2>Personal Information</h2>

          <label class="field">
            Name

            <input
              name="name"
              value="${esc(profile.name || '')}"
              required
              maxlength="80"
              readonly
              autocomplete="name"
            >
          </label>

          <label class="field">
            Email

            <input
              name="email"
              type="email"
              value="${esc(profile.email || '')}"
              readonly
              dir="ltr"
              autocomplete="email"
            >
          </label>

          <label class="field">
            Phone Number

            <input
              name="phone"
              type="tel"
              value="${esc(profile.phone || '')}"
              required
              minlength="8"
              maxlength="25"
              readonly
              dir="ltr"
              autocomplete="tel"
            >
          </label>

          <details
            id="career-profile"
            ${params.get('section') === 'career' ? 'open' : ''}
          >
            <summary><i class="bi bi-briefcase" aria-hidden="true"></i>
              Career Profile for Recruitment
            </summary>

            <p class="muted">
              This information is used to preview your
              job application and is shared only with your consent.
            </p>

            <div class="career-profile-grid">
              ${careerInputs(career)}
            </div>

            <label class="field">
              Professional Summary

              <textarea
                name="career:professionalSummary"
                readonly
                maxlength="4000"
              >${esc(career.professionalSummary || '')}</textarea>
            </label>

            <label
              class="field"
              data-cv-field
              hidden
            >
              CV / Resume

              <input
                name="cv"
                type="file"
                accept=".pdf,.doc,.docx"
              >
            </label>

            <p class="muted">
              ${cvInformation(career)}
            </p>
          </details>

          <div
            class="profile-save form-actions"
            hidden
          >
            <button
              class="btn primary"
              type="submit"
            >
              Save Changes
            </button>

            <button
              class="btn outline"
              type="button"
              data-profile-cancel
            >
              Cancel
            </button>
          </div>

          <p
            class="validation"
            role="alert"
            aria-live="assertive"
            data-profile-error
          ></p>
        </form>
      </section>
    </div>
  `);

    bindProfileEvents();
    mountProfileHub(href);
}

function bindProfileEvents() {
    const form = document.getElementById(
        'profile-form'
    );

    if (!form) {
        throw new Error(
            'Profile form is unavailable.'
        );
    }

    const editButton = document.querySelector(
        '[data-edit-profile]'
    );

    const cancelButton = form.querySelector(
        '[data-profile-cancel]'
    );

    const saveButton = form.querySelector(
        '[type="submit"]'
    );

    const downloadLink = form.querySelector(
        '[data-cv-download]'
    );

    if (store.isMissing()) {
        showFormError(
            form,
            text(
                'No saved profile exists. Edit and save to create one.',
                'لا يوجد ملف محفوظ. عدّل البيانات واحفظ لإنشائه.'
            )
        );
    }

    editButton?.addEventListener(
        'click',
        () => {
            clearFormError(form);

            setEditing(form, true);

            const email = form.elements.namedItem(
                'email'
            );

            if (email) {
                email.title = text(
                    'Changing email requires a separate verified identity workflow.',
                    'تغيير البريد الإلكتروني يتطلب إجراء تحقق منفصلًا.'
                );
            }

            toast(
                text(
                    'Your email address cannot be changed here.',
                    'لا يمكن تغيير البريد الإلكتروني من هذه الصفحة.'
                )
            );
        }
    );

    cancelButton?.addEventListener(
        'click',
        () => {
            if (submitting) return;

            // Re-render from the last server-confirmed profile,
            // discarding only unsaved edits.
            renderProfile();
        }
    );

    downloadLink?.addEventListener(
        'click',
        async event => {
            event.preventDefault();

            if (downloading) return;

            downloading = true;

            downloadLink.setAttribute(
                'aria-disabled',
                'true'
            );

            try {
                clearFormError(form);

                await store.downloadCv();

            } catch (error) {
                showFormError(form, error);

            } finally {
                downloading = false;

                if (downloadLink.isConnected) {
                    downloadLink.removeAttribute(
                        'aria-disabled'
                    );
                }
            }
        }
    );

    form.addEventListener(
        'submit',
        async event => {
            event.preventDefault();

            if (submitting) return;

            clearFormError(form);

            let input;

            try {
                input = collectForm(form);

            } catch (error) {
                showFormError(form, error);
                return;
            }

            submitting = true;

            if (saveButton) {
                saveButton.disabled = true;
                saveButton.setAttribute(
                    'aria-busy',
                    'true'
                );
            }

            if (cancelButton) {
                cancelButton.disabled = true;
            }

            try {
                await store.saveProfile(
                    input.value,
                    input.cv
                );

                // Re-render using the confirmed server response.
                renderProfile();

                toast(
                    text(
                        'Your profile has been saved.',
                        'تم حفظ ملفك الشخصي.'
                    )
                );

            } catch (error) {
                // Keep the entered fields and selected CV.
                // Do not re-render on failure.
                showFormError(form, error);

            } finally {
                submitting = false;

                if (saveButton?.isConnected) {
                    saveButton.disabled = false;
                    saveButton.removeAttribute(
                        'aria-busy'
                    );
                }

                if (cancelButton?.isConnected) {
                    cancelButton.disabled = false;
                }
            }
        }
    );
}

async function preferencesReady() {
    if (window.WusoolPreferences?.ready) {
        return;
    }

    await new Promise((resolve, reject) => {
        let settled = false;

        function cleanup() {
            document.removeEventListener(
                'wusool:preferences',
                check
            );

            clearTimeout(timeout);
        }

        function check() {
            if (settled) return;

            if (window.WusoolPreferences?.ready) {
                settled = true;

                cleanup();
                resolve();
            }
        }

        document.addEventListener(
            'wusool:preferences',
            check
        );

        const timeout = setTimeout(() => {
            if (settled) return;

            settled = true;
            cleanup();

            if (window.WusoolPreferences?.ready) {
                resolve();
            } else {
                reject(
                    new Error(
                        'Language initialization unavailable.'
                    )
                );
            }
        }, 15000);

        queueMicrotask(check);
    });
}

async function start() {
    try {
        await initialize();

        await preferencesReady();

        applySettings();

        renderProfile();

    } catch (error) {
        showFailure(error);
    }
}

await start();
