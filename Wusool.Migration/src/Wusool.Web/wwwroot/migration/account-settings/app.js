
import { href, icon } from "./components.js";
import { shell, heading } from "./ui.js";
import {
    initialize,
    showFailure,
    applySettings
} from "./store.js";

const routes = Object.freeze([
    ["Personal Information", "user-profile", "user"],
    ["Accessibility Settings", "accessibility-preferences", "access"],
    ["Favorites", "saved-places", "heart"],
    ["Language & Appearance", "account-settings", "globe"]
]);

const isArabic = () =>
    document.documentElement.lang === "ar";

function profileMenu(active) {
    return `
    <aside
      class="profile-menu"
      aria-label="Account Settings"
    >
      ${routes.map(([title, route, itemIcon]) => `
        <a
          class="${active === route ? "active" : ""}"
          href="${href(route)}"
          ${active === route ? 'aria-current="page"' : ""}
        >
          ${icon(itemIcon)}
          ${title}
        </a>
      `).join("")}
    </aside>
  `;
}

function currentLanguage() {
    return document.documentElement.lang === "ar"
        ? "ar"
        : "en";
}

function currentTheme() {
    const value = window.WusoolTheme?.preference;

    return ["light", "dark", "system"].includes(value)
        ? value
        : "system";
}

function showStatus(message, isError = false) {
    const status = document.getElementById(
        "account-preferences-status"
    );

    if (!status) return;

    status.textContent = message;
    status.setAttribute(
        "role",
        isError ? "alert" : "status"
    );
}

function messageFor(error) {
    if (error?.status === 412 || error?.code === "CONFLICT") {
        return isArabic()
            ? "تم تعديل الإعدادات في جلسة أخرى. حدّث الصفحة قبل إعادة المحاولة."
            : "Preferences changed in another session. Reload before retrying.";
    }

    return isArabic()
        ? "تعذر حفظ الإعدادات في الخادم. لم يتم تأكيد التغيير."
        : "The server could not confirm the preference save.";
}

function renderAccount() {
    const language = currentLanguage();
    const theme = currentTheme();

    shell(`
    ${heading("Language & Appearance")}

    <div class="profile-layout">
      ${profileMenu("account-settings")}

      <section class="panel plain-content">
        <h2>Display Preferences</h2>

        <p
          id="account-preferences-status"
          role="status"
          aria-live="polite"
        ></p>

        <label
          class="field"
          for="account-language"
        >
          Language

          <select
            id="account-language"
            name="language"
          >
            <option
              value="en"
              ${language === "en" ? "selected" : ""}
            >
              English
            </option>

            <option
              value="ar"
              ${language === "ar" ? "selected" : ""}
            >
              Arabic
            </option>
          </select>
        </label>

        <label
          class="field"
          for="account-theme"
        >
          Theme

          <select
            id="account-theme"
            name="theme"
          >
            <option
              value="light"
              ${theme === "light" ? "selected" : ""}
            >
              Light
            </option>

            <option
              value="dark"
              ${theme === "dark" ? "selected" : ""}
            >
              Dark
            </option>

            <option
              value="system"
              ${theme === "system" ? "selected" : ""}
            >
              System
            </option>
          </select>
        </label>

        <a
          class="btn primary"
          href="${href("accessibility-preferences")}"
        >
          Accessibility Preferences
        </a>
      </section>
    </div>
  `);

    bindEvents();
}

function bindEvents() {
    const languageSelect = document.getElementById(
        "account-language"
    );

    const themeSelect = document.getElementById(
        "account-theme"
    );

    if (!languageSelect || !themeSelect) {
        throw new Error(
            "Account Settings controls are unavailable."
        );
    }

    let saving = false;

    async function updatePreference(select, save, getCurrent) {
        if (saving) {
            select.value = getCurrent();
            return;
        }

        saving = true;

        const previous = getCurrent();
        const next = select.value;

        languageSelect.disabled = true;
        themeSelect.disabled = true;

        showStatus("");

        try {
            if (next !== previous) {
                await save(next);
            }

            showStatus(
                isArabic()
                    ? "تم تأكيد حفظ الإعدادات."
                    : "Preferences saved successfully."
            );

            // Show the authoritative value after the save.
            languageSelect.value = currentLanguage();
            themeSelect.value = currentTheme();

        } catch (error) {
            languageSelect.value = currentLanguage();
            themeSelect.value = currentTheme();

            showStatus(messageFor(error), true);

            console.error(
                "Account preference save failed:",
                error?.status || error?.code || "UNKNOWN"
            );

        } finally {
            saving = false;

            if (languageSelect.isConnected) {
                languageSelect.disabled = false;
            }

            if (themeSelect.isConnected) {
                themeSelect.disabled = false;
            }
        }
    }

    languageSelect.addEventListener(
        "change",
        async () => {
            await updatePreference(
                languageSelect,
                async language => {
                    if (
                        typeof window.WusoolPreferences?.setLanguage !==
                        "function"
                    ) {
                        throw new Error(
                            "Language service is unavailable."
                        );
                    }

                    await window.WusoolPreferences.setLanguage(language);
                },
                currentLanguage
            );
        }
    );

    themeSelect.addEventListener(
        "change",
        async () => {
            await updatePreference(
                themeSelect,
                async theme => {
                    if (
                        typeof window.WusoolTheme?.set !== "function"
                    ) {
                        throw new Error(
                            "Theme service is unavailable."
                        );
                    }

                    await window.WusoolTheme.set(
                        theme,
                        themeSelect
                    );
                },
                currentTheme
            );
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
                "wusool:preferences",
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
            "wusool:preferences",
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
                        "Language initialization unavailable."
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
        renderAccount();

    } catch (error) {
        showFailure(error);
    }
}

await start();
