import {href,esc,icon,empty} from "./components.js";
import {shell,heading,safeDate} from "./ui.js";
import {store,api,initialize,showFailure,applySettings,errorText} from "./store.js";
function profileMenu(active) {
  const links = [
    ["Personal Information", "user-profile", "user"],
    ["Accessibility Settings", "accessibility-preferences", "access"],
    ["Favorites", "saved-places", "heart"],
    ["Language & Appearance", "account-settings", "globe"],
  ];

  return `
    <aside class="profile-menu" aria-label="Account Settings">
      ${links
        .map(
          ([title, route, itemIcon]) => `
            <a
              class="${active === route ? "active" : ""}"
              href="${href(route)}"
            >
              ${icon(itemIcon)}
              ${title}
            </a>
          `
        )
        .join("")}
    </aside>
  `;
}

async function renderNotifications() {
  shell(
    `
      ${heading("Notifications")}

      <div class="profile-layout">
        ${profileMenu("notifications")}

        <section
          class="panel plain-content"
          id="notifications-results"
        >
          <p>Loading notifications...</p>
        </section>
      </div>
    `
  );

  try {
    const account = store.profile();

    const rows = (await api().listAll("notifications")).items
      .filter((notification) => notification.ownerId === account.id);

    const root = document.querySelector("#notifications-results");

    if (!root) return;

    root.innerHTML = rows.length
      ? rows
          .sort(
            (a, b) =>
              Date.parse(b.createdAt) - Date.parse(a.createdAt)
          )
          .map(
            (notification) => `
              <article class="review-row">
                <h3>${esc(notification.title)}</h3>${notification.status==="unread"?`<button type="button" class="btn soft" data-read-notification="${esc(notification.id)}" data-version="${esc(notification.version)}">${document.documentElement.lang==="ar"?"تحديد كمقروء":"Mark as read"}</button>`:`<small>${document.documentElement.lang==="ar"?"مقروء":"Read"}</small>`}

                <p>
                  ${esc(notification.message || "")}
                </p>

                <small>
                  ${safeDate(notification.createdAt)}
                </small>

                <div>
                  ${
                    notification.bookingId
                      ? `
                        <a
                          class="btn soft"
                          href="${href("my-visits", {
                            track: notification.bookingId,
                          })}"
                        >
                          View Visit
                        </a>
                      `
                      : notification.kind === "recruitment"
                        ? `
                          <a
                            class="btn soft"
                            href="${href("recruitment")}"
                          >
                            Recruitment
                          </a>
                        `
                        : ""
                  }
                </div>
              </article>
            `
          )
          .join("")
      : empty("No notifications yet.");    root.querySelectorAll('[data-read-notification]').forEach(button=>button.onclick=async()=>{button.disabled=true;try{await api().request('/users/me/notifications/'+button.dataset.readNotification+'/read',{method:'POST',headers:{'If-Match':'"'+button.dataset.version.replaceAll('-','')+'"'}});await renderNotifications();}catch(error){const status=document.createElement('p');status.setAttribute('role','alert');status.textContent=errorText(error);button.after(status);button.disabled=false;}});
  } catch (error) {
    const root = document.querySelector("#notifications-results");

    if (root) {
      root.innerHTML = empty(errorText(error));
    }
  }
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

try{await initialize();await preferencesReady();applySettings();await renderNotifications();}catch(error){showFailure(error);}


