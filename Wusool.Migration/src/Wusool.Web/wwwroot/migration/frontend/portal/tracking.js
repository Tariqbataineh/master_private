
import { api, errorText, refreshBookings, statusLabel } from "./store.js";
import { institutions, branches } from "./data.js";
import {
  esc,
  icon,
  asset,
  favoriteButton,
  modal,
  toast,
} from "./components.js";
import { bindFavorites, busy, safeDate } from "./ui.js";
import { mapMarkup, mountMap, point } from "./map.js";
import { mountAiGuide, mountAcademyGuide } from "./ai-guide.js";
import { hasArrivalGuide, mountArrival } from "./orange-arrival.js";

let activeClose = null;

// Translate presentation labels only. The stored booking, branch, IDs,
// journey events, and API payloads remain unchanged.
const englishStatuses = {
  pending: "Pending approval",
  confirmed: "Confirmed",
  "in-progress": "In progress",
  completed: "Completed",
  cancelled: "Cancelled",
  "no-show": "No show",
  waitlisted: "Waitlisted",
};

const historyLabels = {
  approve: "Organization approval",
  depart: "On the way",
  arrive: "Arrival declared",
  receive: "Visitor received",
  finish: "Visit completed",
  cancel: "Visit cancelled",
  "booking-created": "Booking created",
  "queue-called": "Your turn was called",
};

function displayHistoryReason(event) {
  if (event.reasonEn) return event.reasonEn;
  if (event.reason === "رد المستخدم من بوابة الزيارة") {
    return "User response from the visit portal";
  }
  return event.reason || "";
}

export async function tracking(booking, onChange = () => {}) {
  activeClose?.();

  let dialog = null;
  let liveMap = null;let outdoorClose=null;
  let timer = null;
  let closed = false;
  let current = null;
  let refreshing = false;
  let previousRevision = null;
  let arrival = null;

  function stop() {
    if (closed) return;
    closed = true;

    clearInterval(timer);
    liveMap?.destroy();outdoorClose?.();arrival?.dispose();arrival=null;
    window.removeEventListener("wusool:data-changed", update);
    document.removeEventListener("visibilitychange", onVisibility);
    document.removeEventListener("wusool:preferences", onLanguage);

    activeClose = null;

    [...document.querySelectorAll("[data-track]")]
      .find((element) => element.dataset.track === booking.id)
      ?.focus();
  }


  const onVisibility = () => {
    if (!document.hidden) update();
  };

  // Language switch while open: redraw names/labels from the localized catalog immediately.
  const onLanguage = (event) => {
    if (!event.detail?.language || closed || !current) return;
    previousRevision = null;
    draw();
  };

  try {
    let disposeGuide = null;
    current = await api().getVisitTracking(booking.id);

    dialog = modal(
      "Track Visit",
      `
        <div class="tv-cols">
          <section class="tv-panel tv-progress" aria-labelledby="tv-progress-title">
            <h3 class="tv-panel-title" id="tv-progress-title">Visit Progress</h3>
            <div id="visit-timeline" class="timeline tv-timeline" aria-live="polite"></div>
            <div id="visit-actions" class="tracking-actions tv-journey-actions"></div>
            <p class="validation" role="status" id="visit-error"></p>
          </section>

          <section class="tv-panel tv-location tracking-map" aria-labelledby="tv-location-title">
            <h3 class="tv-panel-title" id="tv-location-title">Branch Location</h3>
            <div class="tv-map-host" id="tv-map-host"></div>
            <div id="tracking-place"></div>
            <div class="tv-buttons">
              <button type="button" class="btn soft tv-btn" data-live-location>
                ${icon("locate")} Enable Location & Route
              </button>
              <a class="btn outline tv-btn" id="tv-directions" target="_blank" rel="noopener noreferrer" hidden>
                ${icon("pin")} Open in Google Maps
              </a>
            </div>
            <p class="tv-note">
              With your permission, your location is used to calculate a route.
              Tracking stops when you close this window.
            </p>
          </section>
        </div>

        <div id="tv-ai-host"></div>

        <details class="history-panel tv-history">
          <summary>Visit Update History</summary>
          <div id="visit-history"></div>
        </details>
      `,
      { wide: true, onClose: () => { stop(); disposeGuide?.(); } },
    );
    // The Orange Irbid branch has its own camera guide that replaces the map on arrival; two guides must not share the camera.
    const ownGuide = hasArrivalGuide(current.branch);
    const disposeAi = ownGuide ? null : mountAiGuide(dialog.host.querySelector("#tv-ai-host"), booking.id);
    const disposeAcademy = ownGuide ? null : mountAcademyGuide(dialog.host.querySelector("#tv-ai-host"), booking, current.branch);
    disposeGuide = () => { disposeAi?.(); disposeAcademy?.(); };

    activeClose = dialog.close;
    dialog.host.querySelector("[data-close-tracking]")?.addEventListener("click", () => dialog.close());

    const sheet = dialog.host.querySelector(".modal");
    sheet.classList.add("tv-modal");
    const header = sheet.querySelector(".modal-header");
    const title = header.querySelector("h2");
    const titles = document.createElement("div");
    titles.className = "tv-titles";
    title.before(titles);
    titles.append(title);
    titles.insertAdjacentHTML("beforeend", '<p class="tv-subtitle" id="tv-subtitle"></p>');
    titles.insertAdjacentHTML("beforebegin", `<span class="tv-icon" aria-hidden="true">${icon("pin-map")}</span>`);
    header.querySelector("[data-close]")?.insertAdjacentHTML("beforebegin", '<span class="tv-status" id="tv-status" role="status"></span>');

    draw(true);

    if (ownGuide) {
      arrival = mountArrival({
        panel: dialog.host.querySelector(".tv-location"),
        others: dialog.host.querySelector("#tv-ai-host"),
        bookingId: booking.id,
        showPass: () => dialog.host.querySelector("[data-pass]")?.click(),
      });
      arrival.update(current.booking);
    }

    liveMap={destroy(){},locate(){outdoorClose?.start()}};

    // Location sharing stays opt-in: nothing is requested until this button is pressed.
    dialog.host.querySelector("[data-live-location]").onclick = () =>
      liveMap.locate();

    if (window.WusoolOutdoor) {
      outdoorClose = await WusoolOutdoor.mount(dialog.host.querySelector("#tv-map-host"), booking, { onChange: update });
    } else {
      dialog.host.querySelector("#tv-map-host").innerHTML = '<p class="outdoor-map-state" data-state="error" role="status">The live map component is unavailable.</p>';
    }
    timer = setInterval(update, 5000);
    window.addEventListener("wusool:data-changed", update);
    document.addEventListener("visibilitychange", onVisibility);
    document.addEventListener("wusool:preferences", onLanguage);
  } catch (error) {
    stop();
    toast(errorText(error));
    return;
  }

  async function update() {
    if (closed || refreshing || document.hidden) return;
    refreshing = true;

    try {
      const value = await api().getVisitTracking(booking.id);
      if (closed) return;

      const signature = JSON.stringify([
        value.booking.revision,
        value.queue,
        value.canDepart,
        value.canArrive,
        value.notice,
      ]);

      current = value;
      arrival?.update(value.booking);

      if (signature !== previousRevision) {
        previousRevision = signature;
        draw();
        await refreshBookings();
        onChange();
      }
    } catch (error) {
      if (!closed) {
        dialog.host.querySelector("#visit-error").textContent =
          errorText(error);

        if (
          ["FORBIDDEN", "UNAUTHENTICATED", "ACCOUNT_BLOCKED", "NOT_FOUND"]
            .includes(error.code)
        ) {
          dialog.close();
          toast(errorText(error));
        }
      }
    } finally {
      refreshing = false;
    }
  }

  function draw(initial = false) {
    const visit = current.booking;
    const journeyState = visit.journeyState || "not-started";
    const status = String(visit.status).toLowerCase().replaceAll(" ", "-");
    const queue = current.queue || {};

    const cancelled = ["cancelled", "no-show"].includes(status);
    const confirmed = ["confirmed", "in-progress", "completed"].includes(status);

    const steps = [
      [
        "Appointment Confirmation",
        confirmed
          ? visit.journeyHistory?.find((event) => event.event === "approve")?.at ||
              (visit.requiresAssistant ? visit.updatedAt : visit.createdAt)
          : visit.createdAt,
        confirmed ? "done" : "current",
        confirmed ? "Appointment confirmed" : "Awaiting organization approval",
        confirmed ? "check" : "clock",
      ],
      [
        "On the Way",
        visit.departedAt,
        ["on-the-way", "arrived", "serving", "completed"].includes(journeyState)
          ? "done"
          : "",
        'Displayed after selecting "I\'m on My Way"',
        "route",
      ],
      [
        "Arrival at Branch",
        visit.arrivedAt,
        ["arrived", "serving", "completed"].includes(journeyState)
          ? "done"
          : "",
        "Confirm your arrival when you reach the branch",
        "pin",
      ],
      [
        "Waiting in Queue",
        visit.calledAt,
        journeyState === "arrived"
          ? "current"
          : ["serving", "completed"].includes(journeyState)
            ? "done"
            : "",
        queue.position
          ? `Your queue position: ${queue.position} • ${queue.ahead} ahead of you • Estimated wait: ${queue.estimatedMinutes ?? "—"} minutes`
          : queue.called
            ? "Your number has been called. Please go to reception."
            : "Your queue position will appear after check-in",
        "wait",
      ],
      [
        "Receiving Service",
        visit.receivedAt,
        journeyState === "serving"
          ? "current"
          : journeyState === "completed"
            ? "done"
            : "",
        journeyState === "completed"
          ? "Your visit has been completed"
          : "This status is updated by organization staff",
        "service",
      ],
    ];

    const statusText = englishStatuses[status] || statusLabel(status);
    const notice = current.noticeEn || current.notice || "";

    const pill = dialog.host.querySelector("#tv-status");
    if (pill) {
      const tone = cancelled ? "closed" : status === "completed" ? "done" : status === "pending" || status === "waitlisted" ? "pending" : "active";
      pill.className = "tv-status tv-status--" + tone;
      pill.innerHTML = `${icon(tone === "pending" ? "clock" : tone === "closed" ? "close" : "check")}<span>${esc(statusText)}${cancelled ? " — Visit closed" : ""}</span>`;
    }

    dialog.host.querySelector("#visit-timeline").innerHTML = `
      ${steps
        .map(
          ([title, at, className, description, stepIcon]) => `
            <div class="timeline-step ${cancelled ? "" : className}">
              <span>${icon(className === "done" ? "check" : stepIcon)}</span>
              <div>
                <h3>${esc(title)}</h3>
                <p>${esc(description)}</p>
                ${at ? `<small class="muted">${esc(safeDate(at))}</small>` : ""}
              </div>
            </div>
          `,
        )
        .join("")}
      ${notice ? `<p class="notice">${esc(notice)}</p>` : ""}
    `;

    const actions = dialog.host.querySelector("#visit-actions");

    actions.innerHTML = `
      ${
        current.canDepart
          ? '<button class="btn primary" data-journey="depart">I\'m on My Way</button>'
          : ""
      }
      ${
        current.canArrive
          ? '<button class="btn primary" data-journey="arrive">I Have Arrived</button>'
          : ""
      }
      ${
        status === "confirmed"
          ? '<button class="btn outline" data-pass>Visit QR Pass</button>'
          : ""
      }
      ${
        !current.canDepart &&
        journeyState === "not-started" &&
        status === "confirmed"
          ? '<p class="muted">"I\'m on My Way" becomes available on the appointment date, from two hours before the appointment until its start time.</p>'
          : ""
      }
      ${
        visit.appointmentProposal
          ? `
            <div class="notice">
              <p>
                Proposed appointment:
                <bdi>${esc(visit.appointmentProposal.date)} ${esc(visit.appointmentProposal.time)}</bdi>
              </p>
              <button class="btn primary" data-proposal="yes">Accept Appointment</button>
              <button class="btn outline" data-proposal="no">Decline Appointment</button>
            </div>
          `
          : ""
      }
    `;

    actions.querySelectorAll("[data-journey]").forEach((button) => {
      button.onclick = (event) =>
        busy(event.currentTarget, async () => {
          if(button.dataset.journey==='depart'){if(!outdoorClose)throw Error('Live tracking component unavailable');outdoorClose.start();return;}
          if(button.dataset.journey==='arrive'){if(!outdoorClose)throw Error('Live tracking component unavailable');outdoorClose.arrive();return;}
          await api().journey.change(visit.id, button.dataset.journey, {
            expectedRevision: visit.revision,
          });
          await update();
          toast("Your visit status has been updated.");
        });
    });

    actions.querySelectorAll("[data-proposal]").forEach((button) => {
      button.onclick = (event) =>
        busy(event.currentTarget, async () => {
          await api().visits.respond(
            visit.id,
            button.dataset.proposal === "yes",
            "رد المستخدم من بوابة الزيارة",
            visit.revision,
          );
          await update();
        });
    });

    actions.querySelector("[data-pass]")?.addEventListener("click", (event) =>
      busy(event.currentTarget, async () => {
        const pass = await api().visits.pass(visit.id);

        const popup = modal(
          "Visit QR Pass",
          `
            <div class="visit-pass">
              <div data-qr></div>
              <strong>${esc(pass.reference || visit.reference)}</strong>
              <p><bdi>${esc(visit.date)} ${esc(visit.time)}</bdi></p>
              <p>Show this QR code to reception staff only.</p>
            </div>
          `,
        );

        const code = window.qrcode(0, "M");
        code.addData(pass.payload);
        code.make();
        const qrHost = popup.host.querySelector("[data-qr]");
        // A scannable pass needs a white quiet zone and fixed black-on-white colours (theme CSS must not recolour it).
        qrHost.innerHTML = code.createSvgTag(8, 4);
        const svg = qrHost.querySelector("svg");
        if (svg) {
          svg.removeAttribute("width"); svg.removeAttribute("height");
          svg.setAttribute("role", "img"); svg.setAttribute("aria-label", "Visit QR pass");
          svg.style.cssText = "display:block;width:min(280px,72vw);height:auto;margin:0 auto 12px;background:#fff;border-radius:14px;image-rendering:crisp-edges;shape-rendering:crispEdges";
          svg.querySelectorAll("rect").forEach((r) => (r.style.fill = "var(--c-ffffff)"));
          svg.querySelectorAll("path").forEach((p) => { p.style.fill = "var(--c-000000)"; p.style.stroke = "none"; });
        }
      }),
    );

    dialog.host.querySelector("#visit-history").innerHTML =
      (visit.journeyHistory || [])
        .map(
          (event) => `
            <div class="history-row">
              <strong>${esc(historyLabels[event.event] || "Visit updated")}</strong>
              <span>${esc(safeDate(event.at))}</span>
              ${
                event.reason || event.reasonEn
                  ? `<p>${esc(displayHistoryReason(event))}</p>`
                  : ""
              }
            </div>
          `,
        )
        .join("") || "<p>No visit updates have been recorded yet.</p>";

    if (initial) {
      const destination = current.branch;
      const catalogBranch = branches.find((item) => item.id === destination.id);
      const organizationId =
        destination.organizationId || visit.organizationId || booking.organizationId;
      const catalogOrganization = institutions.find(
        (item) => item.id === organizationId,
      );

      const branchName =
        catalogBranch?.branchName ||
        destination.branchNameEn ||
        destination.nameEn ||
        destination.branchName ||
        destination.name ||
        booking.branch ||
        "Branch";

      const organizationName =
        catalogOrganization?.name ||
        destination.organizationNameEn ||
        destination.organizationName ||
        booking.placeName ||
        "Organization";

      const address =
        catalogBranch?.address || destination.addressEn || destination.address;
      const city = catalogBranch?.city || destination.cityEn || destination.city;
      const firstPhoto = destination.photos?.[0];
      const photo =
        typeof firstPhoto === "string"
          ? firstPhoto
          : firstPhoto?.url || firstPhoto?.imageData;

      const coordinates = point(destination);
      const url = coordinates
        ? `https://www.google.com/maps/dir/?api=1&destination=${coordinates[0]},${coordinates[1]}`
        : `https://www.google.com/maps/search/?api=1&query=${encodeURIComponent(
            [
              destination.organizationName,
              destination.name,
              destination.address,
              destination.city,
            ]
              .filter(Boolean)
              .join(" "),
          )}`;

      const subtitle = dialog.host.querySelector("#tv-subtitle");
      if (subtitle) subtitle.innerHTML = `<bdi>${esc(organizationName)}</bdi>${city ? ` <span aria-hidden="true">·</span> <bdi>${esc(city)}</bdi>` : ""}`;

      const directions = dialog.host.querySelector("#tv-directions");
      if (directions) {
        directions.href = url;
        directions.hidden = false;
        directions.setAttribute("aria-label", `Open ${organizationName} — ${branchName} in Google Maps`);
      }

      dialog.host.querySelector("#tracking-place").innerHTML = `
        <article class="tracking-place tv-place">
          <span class="tv-place-icon" aria-hidden="true">${
            photo ? `<img src="${asset(photo)}" alt="">` : icon("building")
          }</span>
          <div class="tv-place-text">
            <h4><bdi>${esc(organizationName)}</bdi> — <bdi>${esc(branchName)}</bdi></h4>
            ${[address, city].filter(Boolean).length ? `<p><bdi>${esc([address, city].filter(Boolean).join(", "))}</bdi></p>` : ""}
            ${!coordinates ? '<p class="muted">Branch coordinates are unavailable.</p>' : ""}
          </div>
          ${favoriteButton(visit.organizationId)}
        </article>
      `;

      bindFavorites(dialog.host);
    }
  }
}
