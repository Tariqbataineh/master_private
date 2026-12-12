import './needs-editor.js';
import {href,esc,icon,empty,toast} from "./components.js";
import {shell,heading,busy} from "./ui.js";
import {store,api,initialize,showFailure,applySettings,errorText} from "./store.js";
function renderAccessibility() {
  const settings = store.settings();

  shell(
    `
      ${heading("Accessibility Preferences")}

      <div class="settings-layout">
        <form class="panel" id="accessibility-form">
          <h2>Font Size</h2>

          <div
            class="size-options"
            role="group"
            aria-label="Font Size"
          >
            ${[
              ["normal", "Normal"],
              ["large", "Large"],
              ["xlarge", "Extra Large"],
            ]
              .map(
                ([size, label]) => `
                  <button
                    type="button"
                    data-size="${size}"
                    class="${
                      settings.size === size ? "active" : ""
                    }"
                    aria-pressed="${settings.size === size}"
                  >
                    ${label}
                  </button>
                `
              )
              .join("")}
          </div>

          ${[
            ["magnify", "Magnify Text on Hover"],
            ["contrast", "High Contrast"],
            ["motion", "Reduce Motion"],
            ["focus", "Focus Mode"],
          ]
            .map(
              ([key, label]) => `
                <label class="switch-row">
                  <span>${label}</span>

                  <input
                    class="switch"
                    type="checkbox"
                    role="switch"
                    name="${key}"
                    ${settings[key] ? "checked" : ""}
                  >
                </label>
              `
            )
            .join("")}

          <button
            class="btn primary settings-save"
            type="submit"
          >
            Save Changes
          </button>
        </form>

        <aside class="panel preview-card">
          <h2>Preview</h2>

          <div class="preview-box">
            This is a preview text.
          </div>

          <p class="helper">
            Make sure these settings work for you.
          </p>
        </aside>
      </div>
    `
  );

  const draft = { ...settings };

  document.querySelectorAll("[data-size]").forEach((button) => {
    button.onclick = () => {
      draft.size = button.dataset.size;

      document.querySelectorAll("[data-size]").forEach((element) => {
        element.classList.toggle("active", element === button);
        element.setAttribute("aria-pressed", element === button);
      });

      applySettings(draft);
    };
  });

  document
    .querySelectorAll("#accessibility-form input")
    .forEach((input) => {
      input.onchange = () => {
        draft[input.name] = input.checked;
        applySettings(draft);
      };
    });

  document.querySelector("#accessibility-form").onsubmit = (event) => {
    event.preventDefault();

    busy(
      event.currentTarget.querySelector('[type="submit"]'),
      async () => {
        await store.saveSettings(draft);

        toast("Your accessibility settings have been saved.");
      }
    );
  };
}


async function preferencesReady(){
 if(window.WusoolPreferences?.ready)return;
 await new Promise((resolve,reject)=>{
  const complete=()=>{document.removeEventListener('wusool:preferences',changed);resolve();};
  const changed=()=>requestAnimationFrame(()=>{
   if(window.WusoolPreferences?.ready)complete();
   else{document.removeEventListener('wusool:preferences',changed);reject(new Error('Preferences initialization unavailable.'));}
  });
  document.addEventListener('wusool:preferences',changed,{once:true});
  // Close the subscribe/check boundary without a timer or a new global API.
  queueMicrotask(()=>{if(window.WusoolPreferences?.ready)complete();});
 });
}

try{await initialize();await preferencesReady();applySettings();renderAccessibility();window.dispatchEvent(new Event("wusool:accessibility-rendered"));}catch(error){showFailure(error);}

