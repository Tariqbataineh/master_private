import { mountInsight } from "./ai-insight.js";
import { renderMyReviews, renderWriteReview, redirectToBranch } from "./my-reviews.js";

import {
  institutions,
  services,
  branches,
  categories,
  categoryLabel,
} from "./data.js";

import {
  store,
  api,
  requireUser,
  refreshAccount,
  refreshCatalog,
  refreshBookings,
  applySettings,
  errorText,
  isPastVisit,
  localizeCatalog,
} from "./store.js";

import {
  asset,
  href,
  esc,
  icon,
  logo,
  search,
  badge,
  institutionCard,
  serviceCard,
  directoryBranchCard,
  officialUrl,
  empty,
  modal,
  toast,
  favoriteButton,
} from "./components.js";

import {
  shell,
  heading,
  bindFavorites,
  bindSearch,
  bindTabs,
  busy,
  safeDate,
  page,
  setCleanup,
} from "./ui.js";

import { renderWizard } from "./booking.js";
import { tracking } from "./tracking.js";
import { mapMarkup, mountMap, point } from "./map.js";
import { renderRecruitment } from "./recruitment.js?v=application-tracking";
import { sortRecords, sortControl } from "./sort.js";

import "./sql-preferences-bridge.js";
await import("/assets/interaction-theme.js");

if (!document.querySelector('link[href$="preferences.css"]')) {
  const style = document.createElement("link");
  style.rel = "stylesheet";
  style.href = new URL("/assets/preferences.css", location.origin).href;
  document.head.append(style);
}

if (!window.WusoolPreferences) {
  const script = document.createElement("script");
  script.src = new URL("/assets/preferences.js", location.origin).href;
  document.head.append(script);
}

const params = new URLSearchParams(location.search);

const state = {
  query: params.get("q") || "",
  category: categoryLabel(params.get("category") || "All Categories"),
  limit: 12,
  orgTab: "الخدمات",
  orgCategory: "All Services",
  bookingTab: "الكل",
  favoriteTab: "المؤسسات",
  institutionSort: "name-asc",
  serviceSort: "name-asc",
  bookingSort: "upcoming",
};

const orgById = (id) =>
  institutions.find((item) => item.id === id);

const serviceName = (booking) =>
  booking.serviceName ||
  booking.serviceSnapshot?.name ||
  booking.destination ||
  booking.purpose ||
  "Branch Visit";

const orgName = (booking) =>
  orgById(booking.institutionId || booking.organizationId)?.name ||
  booking.placeName ||
  booking.organizationName ||
  "Organization";

const bookingArtwork = "/migration/frontend/portal/reference-art/institutions.jpg";

const bookingThumbnail = (booking) => {
  const organization = orgById(booking.institutionId || booking.organizationId);
  const fallback = /orange coding academy|أكاديمية أورنج/i.test(orgName(booking))
    ? "/assets/images/orange_home.jpg"
    : bookingArtwork;
  const source = organization?.image ? asset(organization.image) : fallback;
  return `<img class="booking-thumbnail" src="${source}" data-booking-fallback="${fallback}" alt="" loading="lazy">`;
};

// Internal Arabic tab keys remain unchanged for compatibility.
const tabDisplayNames = {
  "نبذة عامة": "Overview",
  "الخدمات": "Services",
  "معلومات الوصول": "Access Information",
  "الفروع": "Branches",
  "التسهيلات وتحليل AI": "Accessibility & AI Analysis",
  "التقييمات": "Reviews",
  "الكل": "All",
  "القادمة": "Upcoming",
  "السابقة": "Past",
  "ملغاة": "Cancelled",
  "المؤسسات": "Organizations",
};

function englishTabs(labels, active, attr = "tab") {
  return `
    <div class="tabs" role="tablist">
      ${labels
        .map(
          (value) => `
            <button
              type="button"
              role="tab"
              id="tab-${esc(value).replaceAll(" ", "-")}"
              aria-selected="${value === active}"
              tabindex="${value === active ? 0 : -1}"
              class="${value === active ? "active" : ""}"
              data-${attr}="${esc(value)}"
            >
              ${esc(tabDisplayNames[value] || value)}
            </button>
          `
        )
        .join("")}
    </div>
  `;
}

let currentRender = null;

// ==================================================
// HOME
// ==================================================

// Visitor homepage: cinematic hero + search, category tiles, four aligned featured
// organizations (real catalog data, approved photo or a consistent fallback), quick links.
const HOME_CATEGORIES = [
  ["Government", "bank", "الحكومة"],
  ["Finance", "credit-card-2-front", "المالية"],
  ["Telecommunications", "broadcast", "الاتصالات"],
  ["Education", "book", "التعليم"],
  ["Healthcare", "activity", "الرعاية الصحية"],
  ["All Categories", "grid-3x3-gap", "كل الفئات"],
  ["Recruitment", "person", "التوظيف"],
];

const CATEGORY_ICONS = {
  Government: "bank",
  Finance: "credit-card-2-front",
  Telecommunications: "broadcast",
  Education: "mortarboard",
  Healthcare: "activity",
  "Digital Services": "phone",
  "Municipal Services": "buildings",
};

const bilingual = (en, ar) =>
  `<span data-wusool-en="${esc(en)}" data-wusool-ar="${esc(ar)}">${esc(document.documentElement.lang === "ar" ? ar : en)}</span>`;

function featuredSummary(org) {
  if (org.tagline) return org.tagline;
  const count = org.branches?.length || 0;
  const cities = [...new Set((org.branches || []).map((b) => b.city).filter(Boolean))];
  const parts = [`${org.category} services`];
  if (count) parts.push(`${count} published ${count === 1 ? "branch" : "branches"}`);
  if (cities.length) parts.push(cities.slice(0, 3).join(", "));
  return parts.join(" · ");
}

function featuredCard(org) {
  const category = org.category || "Other";
  const catIcon = CATEGORY_ICONS[category] || "building";
  const fallback = `
    <div class="wh-fallback" aria-hidden="true">
      <span class="wh-fallback-mark"><i class="bi bi-${catIcon}"></i></span>
    </div>`;
  return `
    <article class="wh-card">
      <div class="wh-media">
        ${org.image
          ? `<img class="wh-photo" src="${asset(org.image)}" alt="${esc(org.name)} building" loading="lazy" decoding="async">${fallback.replace('class="wh-fallback"', 'class="wh-fallback" hidden')}`
          : fallback}
        ${favoriteButton(org.id, true)}
        <span class="wh-chip"><i class="bi bi-${catIcon}" aria-hidden="true"></i>${esc(category)}</span>
      </div>
      <div class="wh-body">
        <h3><bdi>${esc(org.name)}</bdi></h3>
        <p><bdi>${esc(featuredSummary(org))}</bdi></p>
        <a class="wh-explore" href="${href("organization-services", { id: org.id })}" aria-label="Explore services of ${esc(org.name)}">Explore Services</a>
      </div>
    </article>`;
}

function bindFeaturedPhotos(root) {
  root.querySelectorAll("img.wh-photo").forEach((img) => {
    // Approved photo failed to load: show the same fallback used when no photo exists.
    const fallback = img.parentElement.querySelector(".wh-fallback");
    const swap = () => {
      img.remove();
      fallback?.removeAttribute("hidden");
    };
    img.addEventListener("error", swap, { once: true });
    if (img.complete && img.naturalWidth === 0) swap();
  });
}

function renderHome() {
  shell(
    `
      <section class="wh-hero" aria-labelledby="wh-hero-title">
        <img class="wh-hero-photo" src="${asset("/migration/frontend/portal/reference-art/home.jpg")}" alt="" aria-hidden="true" fetchpriority="high" decoding="async">
        <div class="wh-hero-copy">
          <h1 id="wh-hero-title">${bilingual("Find", "اعثر على")} <em>${bilingual("Accessible", "خدمات ميسّرة")}</em> ${bilingual("Services in Jordan", "في الأردن")}</h1>
          <p>${bilingual("Explore organizations, find services, and plan your next visit.", "استكشف المؤسسات، وابحث عن الخدمات، وخطط لزيارتك القادمة.")}</p>
          <form class="wh-search" role="search" data-search-form>
            <label class="sr-only" for="home-search">Search organizations or services</label>
            <i class="bi bi-search" aria-hidden="true"></i>
            <input id="home-search" type="search" placeholder="Search organizations or services" autocomplete="off">
            <button type="submit">Search</button>
          </form>
        </div>
      </section>

      <nav class="wh-categories" aria-label="Browse by category">
        ${HOME_CATEGORIES.map(([name, ic, ar]) => `
          <a class="wh-category" href="${href(
            name === "Recruitment" ? "recruitment" : "service-directory",
            name === "All Categories" || name === "Recruitment" ? {} : { category: name }
          )}">
            <i class="bi bi-${ic}" aria-hidden="true"></i>
            ${bilingual(name, ar)}
          </a>`).join("")}
      </nav>

      <section class="wh-featured" aria-labelledby="wh-featured-title">
        <div class="wh-section-head">
          <h2 id="wh-featured-title">${bilingual("Featured Organizations", "مؤسسات مميزة")}</h2>
          <div class="wh-section-actions">
            ${institutions.length > 4 ? `<button type="button" class="wh-next" data-carousel aria-label="Show more organizations"><i class="bi bi-arrow-repeat" aria-hidden="true"></i></button>` : ""}
            <a class="wh-view-all" href="${href("institutions")}">View All <i class="bi bi-chevron-right" aria-hidden="true"></i></a>
          </div>
        </div>
        <div class="wh-grid" id="featured-grid" aria-live="polite">
          ${institutions.length
            ? institutions.slice(0, 4).map(featuredCard).join("")
            : empty("No organizations with published branches are available yet.")}
        </div>
      </section>

      <nav class="wh-shortcuts" aria-label="Quick links">
        <a href="${href("saved-places")}"><i class="bi bi-heart" aria-hidden="true"></i>${bilingual("Favorites", "المفضلة")}</a>
        <a href="${href("recruitment")}"><i class="bi bi-people" aria-hidden="true"></i>${bilingual("Recruitment & Applications", "التوظيف والطلبات")}</a>
        <a href="${href("my-tickets")}"><i class="bi bi-calendar3" aria-hidden="true"></i>${bilingual("My Bookings & Visits", "حجوزاتي وزياراتي")}</a>
        <a href="${href("help-support")}"><i class="bi bi-gear" aria-hidden="true"></i>${bilingual("Account Services", "خدمات الحساب")}</a>
      </nav>
    `,
    "user-dashboard",
    "home-page"
  );

  // Scope class for home-portal.css; shell() runs this cleanup before the next page renders.
  document.documentElement.classList.add("wusool-home");
  setCleanup(() => document.documentElement.classList.remove("wusool-home"));

  const grid = document.querySelector("#featured-grid");
  bindFeaturedPhotos(grid);

  bindSearch((query) => {
    location.assign(href("service-directory", { q: query }));
  });

  let offset = 0;
  document.querySelector("[data-carousel]")?.addEventListener("click", () => {
    offset = (offset + 4) % institutions.length;
    const list = Array.from(
      { length: Math.min(4, institutions.length) },
      (_, index) => institutions[(offset + index) % institutions.length]
    );
    grid.innerHTML = list.map(featuredCard).join("");
    bindFavorites(grid);
    bindFeaturedPhotos(grid);
  });
}

// ==================================================
// ORGANIZATIONS
// ==================================================

function renderInstitutions() {
  shell(
    `
      ${heading(
        "Organizations",
        "Browse approved organizations with published branches and services."
      )}

      <div class="glass-toolbar">
        <form class="search-box glass-search" role="search" data-search-form>
          <label class="sr-only" for="search">Search organizations</label>
          ${icon("search")}
          <input id="search" type="search" placeholder="Search for an organization..." value="${esc(state.query)}" autocomplete="off">
          <button type="button" class="icon-btn glass-clear" data-clear-search aria-label="Clear search" ${state.query ? "" : "hidden"}>${icon("close")}</button>
        </form>

        ${sortControl(
          state.institutionSort,
          [
            { value: "name-asc", en: "Name A–Z", ar: "الاسم أ–ي" },
            { value: "name-desc", en: "Name Z–A", ar: "الاسم ي–أ" },
            { value: "branches", en: "Most branches", ar: "الأكثر فروعًا" },
          ],
          "institution-sort"
        )}
        <div class="institution-view-switch" role="group" aria-label="Organization layout">
          <button type="button" data-institution-view="grid" aria-label="Grid view" aria-pressed="${state.institutionView !== "list"}"><i class="bi bi-grid" aria-hidden="true"></i></button>
          <button type="button" data-institution-view="list" aria-label="List view" aria-pressed="${state.institutionView === "list"}"><i class="bi bi-list" aria-hidden="true"></i></button>
        </div>
      </div>

      <p class="glass-count" id="institution-count" role="status"></p>

      <div class="institution-grid" id="institution-results" data-view="${state.institutionView || "grid"}"></div>
    `,
    "institutions"
  );

  if (!["name-asc", "name-desc", "branches"].includes(state.institutionSort)) {
    state.institutionSort = "name-asc";
    document.querySelector("#institution-sort").value = "name-asc";
  }

  const input = document.querySelector("#search");
  const clear = document.querySelector("[data-clear-search]");

  function update() {
    const query = state.query.toLowerCase();
    const filtered = institutions.filter((organization) =>
      `${organization.name} ${organization.tagline} ${organization.category} ${organization.city || ""}`
        .toLowerCase()
        .includes(query)
    );

    const rules =
      state.institutionSort === "name-desc"
        ? [{ field: "name", direction: "desc" }]
        : state.institutionSort === "branches"
          ? [{ field: "branchCount", type: "number", direction: "desc" }, { field: "name" }]
          : [{ field: "name" }];

    const list = sortRecords(
      filtered.map((organization) => ({ ...organization, branchCount: organization.branches?.length || 0 })),
      rules
    );

    document.querySelector("#institution-count").textContent =
      `${list.length} ${list.length === 1 ? "organization" : "organizations"}`;

    const results = document.querySelector("#institution-results");
    // Pass `true` so every card gets its favorite heart (map() alone would pass the index).
    results.innerHTML = list.length
      ? list.map((organization) => institutionCard(organization, true)).join("")
      : empty(state.query ? "No organizations match your search." : "No organizations with published branches are available yet.");
    bindFavorites(results);
    clear.hidden = !state.query;
  }

  update();

  input.oninput = (event) => {
    state.query = event.target.value.trim();
    update();
  };

  clear.onclick = () => {
    input.value = "";
    state.query = "";
    update();
    input.focus();
  };

  const viewControls = [...document.querySelectorAll("[data-institution-view]")];
  for (const control of viewControls) {
    control.onclick = () => {
      state.institutionView = control.dataset.institutionView;
      document.querySelector("#institution-results").dataset.view = state.institutionView;
      for (const button of viewControls) button.setAttribute("aria-pressed", button === control);
    };
  }
  document.querySelector("#institution-sort").onchange = (event) => {
    state.institutionSort = event.target.value;
    update();
  };

  bindSearch((query) => {
    state.query = query;
    update();
  });
}

// ==================================================
// SERVICES
// ==================================================

function renderServices() {
  shell(
    `
      ${heading(
        "Explore Services",
        "Find available services at published organizations and branches."
      )}

      ${search("Search for a service or organization...", state.query)}

      <div class="category-chips" role="group" aria-label="Filter by category">
        ${categories
          .map(
            (category) => `
              <button
                class="chip ${
                  state.category === category ? "active" : ""
                }"
                data-category="${esc(category)}"
                aria-pressed="${state.category === category}"
              >
                <i class="bi bi-${CATEGORY_ICONS[category] || (category === "All Categories" ? "grid" : "three-dots")}" aria-hidden="true"></i>
                ${esc(category)}
              </button>
            `
          )
          .join("")}
      </div>

      <div class="glass-row">
      <p
        class="result-count glass-count"
        id="result-count"
        role="status"
      ></p>
      ${sortControl(
        state.serviceSort,
        [
          { value: "name-asc", en: "Alphabetical", ar: "أبجديًا" },
          { value: "name-desc", en: "Name Z–A", ar: "الاسم ي–أ" },
          { value: "bookable", en: "Bookable first", ar: "القابلة للحجز أولًا" },
          { value: "duration", en: "Shortest duration", ar: "الأقصر مدة" },
        ],
        "service-sort"
      )}
      </div>

      <div class="service-grid" id="service-results"></div>

      <button class="btn outline load-more" data-load-more>
        Load More
      </button>
    `,
    "service-directory"
  );

  if (!["name-asc", "name-desc", "bookable", "duration"].includes(state.serviceSort)) {
    state.serviceSort = "name-asc";
    document.querySelector("#service-sort").value = "name-asc";
  }

  function update() {
    const filtered = services.filter(
      (service) =>
        (
          state.category === "All Categories" ||
          service.category === state.category
        ) &&
        `${
          service.name
        } ${
          orgById(service.institutionId)?.name || ""
        } ${
          service.branchName || ""
        }`
          .toLowerCase()
          .includes(state.query.toLowerCase())
    );

    const rules =
      state.serviceSort === "name-desc"
        ? [{ field: "name", direction: "desc" }]
        : state.serviceSort === "bookable"
          ? [{ field: "bookableRank", type: "number" }, { field: "name" }]
          : state.serviceSort === "duration"
            ? [{ field: "durationRank", type: "number" }, { field: "name" }]
            : [{ field: "name" }];

    const list = sortRecords(
      filtered.map((service) => ({
        ...service,
        bookableRank: service.bookingEligible ? 0 : 1,
        durationRank: Number.isFinite(service.durationMinutes) ? service.durationMinutes : Number.MAX_SAFE_INTEGER,
      })),
      rules
    );

    document.querySelector("#result-count").textContent =
      `${list.length} ${list.length === 1 ? "result" : "results"}`;

    document.querySelector("#service-results").innerHTML =
      list.length
        ? list
            .slice(0, state.limit)
            .map((service) => serviceCard(service, false, true))
            .join("")
        : empty("No matching services are available.");

    document.querySelector("[data-load-more]").hidden =
      list.length <= state.limit;

    bindFavorites();
  }

  update();

  document.querySelector("#search").oninput = (event) => {
    state.query = event.target.value;
    state.limit = 12;
    update();
  };

  document.querySelector("#service-sort").onchange = (event) => {
    state.serviceSort = event.target.value;
    state.limit = 12;
    update();
  };

  bindSearch((query) => {
    state.query = query;
    update();
  });

  document.querySelectorAll("[data-category]").forEach((button) => {
    button.onclick = () => {
      state.category = button.dataset.category;
      state.limit = 12;

      document.querySelectorAll("[data-category]").forEach((element) => {
        element.classList.toggle("active", element === button);
        element.setAttribute("aria-pressed", element === button);
      });

      update();
    };
  });

  document.querySelector("[data-load-more]").onclick = () => {
    state.limit += 12;
    update();
  };
}

// ==================================================
// ORGANIZATION DETAILS
// ==================================================

function renderInstitution() {
  const organization = orgById(
    params.get("id") || params.get("institution")
  );

  if (!organization) {
    shell(
      `
        ${heading("Organization")}
        ${empty(
          "This organization is unavailable or has no published branches."
        )}
        <a
          class="btn outline"
          href="${href("institutions")}"
        >
          View Organizations
        </a>
      `,
      "institutions"
    );
    return;
  }

  const rating = organization.reviewCount
    ? `
      <span
        class="stars"
        aria-label="${organization.rating.toFixed(1)} out of 5"
      >
        ${"★".repeat(Math.round(organization.rating))}
      </span>

      <small>
        (${organization.reviewCount} reviews)
      </small>
    `
    : "<small>No approved reviews yet</small>";

  shell(
    `
      <div class="breadcrumb">
        <a href="${href("user-dashboard")}">Home</a>
        /
        <a href="${href("institutions")}">Organizations</a>
        /
        ${esc(organization.name)}
      </div>

      <section class="institution-banner">
        <div class="institution-intro">

          <div class="institution-title">
            ${logo(organization)}
            <div>
              <h1>${esc(organization.name)}</h1>
              <div class="rating">${rating}</div>
            </div>
          </div>

          <h2>Making Access Easier for Everyone</h2>

          <p>
            ${esc(
              organization.tagline ||
              "Explore this organization's services and branches, and book your visit."
            )}
          </p>

          <div class="banner-actions">
            ${
              organization.directoryOnly
                ? `
                  <a
                    class="btn primary"
                    href="${officialUrl(
                      organization.website || organization.sourceUrl
                    )}"
                    target="_blank"
                    rel="noopener noreferrer"
                  >
                    ${icon("building")} Official Website
                  </a>
                `
                : `
                  <a
                    class="btn primary"
                    href="${href("plan-visit", {
                      institution: organization.id,
                    })}"
                  >
                    ${icon("calendar")} Book Now
                  </a>
                `
            }

            <button
              class="btn outline"
              data-org-favorite
              aria-pressed="${
                store.favorites().includes(organization.id)
              }"
            >
              ${icon(
                store.favorites().includes(organization.id)
                  ? "heartFill"
                  : "heart"
              )}
              Add to Favorites
            </button>
          </div>
        </div>

        <div class="banner-photo">
          ${
            organization.image
              ? `
                <img
                  src="${asset(organization.image)}"
                  alt="${esc(organization.name)}"
                >
              `
              : '<div class="neutral-photo"></div>'
          }
        </div>
      </section>

      <div class="institution-tabs">
        ${englishTabs(
          [
            "نبذة عامة",
            "الخدمات",
            "معلومات الوصول",
            "الفروع",
            "التسهيلات وتحليل AI",
            "التقييمات",
          ],
          state.orgTab,
          "org-tab"
        )}
      </div>

      <div id="org-content" role="tabpanel"></div>
    `,
    "institutions"
  );

  document.querySelector("[data-org-favorite]").onclick = (event) => {
    const button = event.currentTarget;
    return busy(button, async () => {
      await store.toggleFavorite(organization.id);

      const selected = store.favorites().includes(organization.id);

      button.setAttribute("aria-pressed", selected);

      toast(
        selected
          ? "Added to favorites"
          : "Removed from favorites"
      );
    });
  };

  let localVersion = 0;

  async function content() {
    const revision = ++localVersion;
    const target = document.querySelector("#org-content");

    if (!target) return;

    target.setAttribute(
      "aria-labelledby",
      `tab-${state.orgTab.replaceAll(" ", "-")}`
    );

    if (state.orgTab === "الخدمات") {
      const available = services.filter(
        (service) => service.institutionId === organization.id
      );

      target.innerHTML = `
        ${
          organization.institutionServices?.length
            ? `
              <section class="panel plain-content">
                <h2>Organization Service Guide</h2>
                <p>
                  Check each service for its location.
                  Not all services are available at every branch.
                </p>

                <div class="directory-service-guide">
                  ${organization.institutionServices
                    .map(
                      (service) => `
                        <details>
                          <summary>${esc(service.name)}</summary>

                          ${Object.entries(service.facts || {})
                            .map(
                              ([key, value]) => `
                                <p>
                                  <strong>${esc(key)}:</strong>
                                  ${esc(value)}
                                </p>
                              `
                            )
                            .join("")}

                          <a
                            href="${officialUrl(service.sourceUrl)}"
                            target="_blank"
                            rel="noopener noreferrer"
                          >
                            Official Requirements,
                            Documents & Procedures
                          </a>
                        </details>
                      `
                    )
                    .join("")}
                </div>
              </section>
            `
            : ""
        }

        <div class="institution-services-head">
          <h2>Available Services</h2>

          ${search(
            document.documentElement.lang === "ar" ? `ابحث في خدمات ${organization.name}...` : `Search ${organization.name} services...`,
            "",
            "org-search"
          )}
        </div>

        <div class="institution-services-layout">
          <div class="detail-grid" id="org-service-grid"></div>

          <aside class="filter-sidebar" aria-label="Branches">
            <button data-org-branch="" class="active">
              ${icon("building")} All Branches
            </button>

            ${organization.branches
              .map(
                (branch) => `
                  <button data-org-branch="${esc(branch.id)}">
                    ${icon("pin")}
                    ${esc(branch.branchName)}
                  </button>
                `
              )
              .join("")}
          </aside>
        </div>
      `;

      let selectedBranch = params.get("branch") || "";
      let serviceLimit = 36;

      const more = document.createElement("button");
      more.className = "btn outline load-more";
      more.textContent = "Load More";

      more.onclick = () => {
        serviceLimit += 36;
        update();
      };

      target.append(more);

      const update = () => {
        const query = target.querySelector("#org-search").value;

        const list = available.filter(
          (service) =>
            service.name
              .toLowerCase()
              .includes(query.toLowerCase()) &&
            (!selectedBranch || service.branchId === selectedBranch)
        );

        target.querySelector("#org-service-grid").innerHTML =
          list.length
            ? list
                .slice(0, serviceLimit)
                .map((service) => serviceCard(service, true))
                .join("")
            : empty("No services match your selection.");

        more.hidden = list.length <= serviceLimit;

        target.querySelectorAll("[data-org-branch]").forEach((element) => {
          element.classList.toggle(
            "active",
            element.dataset.orgBranch === selectedBranch
          );
        });
      };

      update();

      target.querySelector("#org-search").oninput = update;

      target.querySelector("form").onsubmit = (event) => {
        event.preventDefault();
        update();
      };

      target.querySelectorAll("[data-org-branch]").forEach((button) => {
        button.onclick = () => {
          selectedBranch = button.dataset.orgBranch;
          serviceLimit = 36;
          update();
        };
      });
    } else if (state.orgTab === "التسهيلات وتحليل AI") {
      const labels = {
        accessibleEntrance: "Accessible Entrance",
        entranceRamp: "Entrance Ramp",
        widePathways: "Wide Pathways",
        elevator: "Elevator",
        accessibleParking: "Accessible Parking",
        accessibleRestroom: "Accessible Restroom",
        staffAssistance: "Staff Assistance",
        hearingSupport: "Hearing Assistance",
        automaticDoors: "Automatic Doors",
        tactilePaving: "Tactile Paving",
        brailleSigns: "Braille Signs",
        wheelchairAvailable: "Wheelchair Available",
      };

      target.innerHTML = `
        <section class="panel plain-content ai-tab">
          <h2>Accessibility & AI Analysis</h2>

          <label>
            Select Branch

            <select class="form-select" id="facility-branch">
              ${organization.branches
                .map(
                  (branch) => `
                    <option value="${esc(branch.id)}">
                      ${esc(branch.branchName)}
                    </option>
                  `
                )
                .join("")}
            </select>
          </label>

          <div id="facility-content"></div>
        </section>
      `;

      const renderFacilities = () => {
        const selected = organization.branches.find(
          (branch) =>
            branch.id === target.querySelector("#facility-branch").value
        );

        const box = target.querySelector("#facility-content");

        if (!selected) {
          box.innerHTML = empty("No published branches are available.");
          return;
        }

        const source =
          selected.accessibility ||
          selected.accessibilityFeatures ||
          {};

        const accessibility = Array.isArray(source)
          ? Object.fromEntries(
              source.map((item) => [
                item.key || item.id,
                item.status || item.value,
              ])
            )
          : source;

        const review = selected.aiReview;

        const demoReview =
          review?.source === "demo" &&
          review?.status === "completed";

        const actual =
          review &&
          ["completed", "uncertain", "failed", "unavailable"].includes(
            review.status
          ) &&
          selected.scoreSource !== "demo";

        const facilityBadges = Object.entries(labels)
          .map(([key, name]) => {
            const raw = accessibility[key];

            const value =
              raw && typeof raw === "object"
                ? raw.status || raw.value
                : raw;

            const status =
              value === "available" || value === true
                ? "Available"
                : value === "not-available" || value === false
                  ? "Unavailable"
                  : "Unknown";

            return badge(`${name} — ${status}`);
          })
          .join("");

        let fitMarkup = "";

        try {
          const matches = api().visits.fit(selected);

          fitMarkup =
            matches
              .map(
                (item) =>
                  badge(
                    `${labels[item.key] || item.key} — ${
                      {
                        available: "Compatible",
                        unavailable: "Unavailable",
                        unknown: "Unknown",
                      }[item.status] || "Unknown"
                    }`
                  )
              )
              .join("") ||
            "<p>You have not specified accessibility requirements in your preferences.</p>";
        } catch {
          fitMarkup = "<p>Accessibility compatibility is unavailable.</p>";
        }

        const photos = (selected.photos || [])
          .map((photo) => {
            const src =
              typeof photo === "string"
                ? photo
                : photo.url || photo.imageData;

            if (
              !src ||
              !/^(https?:|data:image\/|\.\.?\/|\/)/i.test(src)
            ) {
              return "";
            }

            return `
              <img
                src="${esc(src)}"
                alt="${esc(
                  photo.caption ||
                    photo.categoryKey ||
                    "Branch evidence"
                )}"
                style="max-width:180px"
              >
            `;
          })
          .join("");

        const locations = esc(
          (selected.services || [])
            .map((item) =>
              typeof item === "string"
                ? item
                : [item.name, item.floor].filter(Boolean).join(" — ")
            )
            .join(", ") || "Location details have not been provided."
        );

        const aiResult = actual
          ? `
            <p>Status: ${esc(review.status)}</p>
            <p>
              Source:
              ${esc(review.source || review.provider || "Not provided")}
            </p>
            <p>
              Analysis date:
              ${esc(
                review.analyzedAt ||
                review.createdAt ||
                "Not provided"
              )}
            </p>
            <p>${esc(review.summary || review.message || "")}</p>

            ${(review.recommendations || [])
              .map((recommendation) => `<p>${esc(recommendation)}</p>`)
              .join("")}

            <small>
              Automated findings based on branch data;
              no on-site verification was performed.
            </small>
          `
          : demoReview
            ? `
              <div role="note">
                <strong>
                  Demo Simulation — Not an Actual AI Result
                </strong>
                <p>${esc(review.summary)}</p>
                <p>
                  Date:
                  ${esc(review.analyzedAt || "Not provided")}
                </p>
                <p>
                  No verified score, image analysis,
                  or on-site verification is available.
                </p>
              </div>
            `
            : `
              <p>
                No completed AI analysis is available
                for this branch yet.
              </p>
            `;

        box.innerHTML = `
          <h3 class="ai-tab-title"><i class="bi bi-stars"></i> AI Analysis</h3>
          <div data-ai-insight></div>
          ${actual || demoReview ? `<div class="ai-tab-org">${aiResult}</div>` : ""}

          <h3>
            ${
              selected.accessibilitySource === "imported"
                ? "Accessibility data from a reference source — not verified by the organization"
                : "Accessibility features reported by the organization"
            }
          </h3>

          <div class="career-tags">${facilityBadges}</div>

          <h3>Compatibility with Your Needs</h3>
          ${fitMarkup}

          <h3>Evidence & Directions</h3>
          ${photos}
          <p>${locations}</p>

        `;
        mountInsight(box.querySelector("[data-ai-insight]"), selected.id);
      };

      target.querySelector("#facility-branch").onchange =
        renderFacilities;

      renderFacilities();
    } else if (state.orgTab === "نبذة عامة") {
      target.innerHTML = `
        <section
          class="panel plain-content"
          style="margin-top:24px"
        >
          <h2>${esc(organization.name)}</h2>

          <p>
            ${esc(
              organization.tagline ||
              "This organization has not provided a description yet."
            )}
          </p>

          <p>
            ${
              organization.branches.length
                ? `${organization.branches.length} published locations`
                : "Branches and services are not available yet."
            }
          </p>

          ${
            organization.directoryOnly
              ? `
                <p>${esc(organization.coverageNote)}</p>
                <p>
                  This is reference information from organizations,
                  not a live connection to their booking or queue systems.
                  Use official channels for appointments.
                </p>

                ${
                  organization.imageCaption
                    ? `<small>${esc(organization.imageCaption)}</small>`
                    : ""
                }

                <p>
                  <a
                    href="${officialUrl(organization.sourceUrl)}"
                    target="_blank"
                    rel="noopener noreferrer"
                  >
                    Official Directory Source
                  </a>
                  · Data retrieved 2026-10-14
                </p>
              `
              : ""
          }
        </section>
      `;
    } else if (
      state.orgTab === "الفروع" ||
      state.orgTab === "معلومات الوصول"
    ) {
      target.innerHTML = `
        <div class="branch-grid">
          ${organization.branches
            .map((branch) =>
              branch.directoryOnly
                ? directoryBranchCard(branch, organization)
                : `
                  <section class="panel plain-content">
                    <h2>${esc(branch.branchName)}</h2>

                    <p>
                      ${esc(
                        [branch.address, branch.city]
                          .filter(Boolean)
                          .join(", ")
                      )}
                    </p>

                    <p>
                      ${esc(
                        branch.scoreDescription ||
                        "Accessibility information provided by the organization."
                      )}
                    </p>

                    ${
                      branch.features?.length
                        ? `
                          <div class="career-tags">
                            ${branch.features
                              .map((feature) =>
                                badge(
                                  typeof feature === "string"
                                    ? feature
                                    : feature.name || ""
                                )
                              )
                              .join("")}
                          </div>
                        `
                        : `
                          <p>
                            No accessibility details have been published.
                          </p>
                        `
                    }

                    <a
                      class="btn soft"
                      href="${href("plan-visit", {
                        institution: organization.id,
                        branch: branch.id,
                      })}"
                    >
                      Book at This Branch
                    </a>

                    <a
                      class="btn outline"
                      href="${href("explore-places", {
                        branch: branch.id,
                      })}"
                    >
                      Map
                    </a>
                  </section>
                `
            )
            .join("")}
        </div>
      `;
    } else {
      target.innerHTML = `
        <p style="padding:24px">
          Loading reviews...
        </p>
      `;

      try {
        const reviews = (await api().getReviews()).filter(
          (review) =>
            organization.branches.some(
              (branch) => branch.id === review.branchId
            ) &&
            ["visible", "published", "approved"].includes(
              String(review.status).toLowerCase()
            )
        );

        if (revision !== localVersion || !target.isConnected) return;

        target.innerHTML = reviewsSection(reviews, organization);
        target.querySelectorAll("[data-review-photo]").forEach((button) =>
          button.addEventListener("click", () => {
            const d = document.createElement("dialog");
            d.className = "ai-lb";
            d.innerHTML = `<button type="button" class="ai-lb-x" aria-label="Close"><i class="bi bi-x-lg"></i></button><figure><img src="${esc(button.dataset.reviewPhoto)}" alt=""></figure>`;
            d.querySelector(".ai-lb-x").onclick = () => d.close();
            d.addEventListener("click", (e) => { if (e.target === d) d.close(); });
            d.addEventListener("close", () => d.remove());
            document.body.append(d);
            d.showModal();
          })
        );
      } catch (error) {
        if (target.isConnected) {
          target.innerHTML = empty(errorText(error));
        }
      }
    }
  }

  content();

  bindTabs("org-tab", (tab) => {
    state.orgTab = tab;
    content();
  });
}

// ==================================================
// MY BOOKINGS
// ==================================================


function renderBookings() {
  const pageSize = 6;
  let currentPage = 1;
  shell(
    `
      ${heading("My Bookings", "View your appointments and track your visits.", {
        actions: `<a class="btn primary glass-cta" href="${href("plan-visit")}">${icon("plus")} Create New Booking</a>`,
      })}

      <div class="glass-toolbar glass-toolbar-tabs">
      <div class="bookings-tabs">
        ${englishTabs(
          ["الكل", "القادمة", "السابقة", "ملغاة"],
          state.bookingTab,
          "booking-tab"
        )}
      </div>

      ${sortControl(
        state.bookingSort,
        [
          { value: "upcoming", en: "Upcoming first", ar: "Upcoming first" },
          { value: "newest", en: "Newest created", ar: "Newest created" },
          { value: "oldest", en: "Oldest created", ar: "Oldest created" },
          { value: "status", en: "Status", ar: "Status" },
        ],
        "booking-sort"
      )}
      </div>

      <p class="glass-count" id="booking-count" role="status"></p>

      <div
        class="booking-list"
        id="booking-results"
        role="tabpanel"
      ></div>
      <nav id="booking-pagination" aria-label="Booking pages" hidden></nav>
    `,
    "my-visits"
  );

  let reviews = [];
  let running = false;

  const currentUserId = () =>
    String(store.profile()?.id || "");

  const isCompleted = (booking) =>
    String(booking.statusCode || booking.status)
      .toLowerCase() === "completed";

  const isOwner = (booking) =>
    Boolean(currentUserId()) &&
    String(booking.userId) === currentUserId();

  const hasReviewed = (booking) =>
    reviews.some((review) => {
      const reviewBookingId =
        review.bookingId || review.visitId;

      return (
        review.isDeleted !== true &&
        String(reviewBookingId) === String(booking.id) &&
        String(review.userId) === currentUserId()
      );
    });

  const reviewAction = (booking) => {
    if (
      !isCompleted(booking) ||
      !isOwner(booking) ||
      booking.interviewId
    ) {
      return "";
    }

    if (hasReviewed(booking)) {
      return `
        <span
          class="badge status"
          aria-label="Visit reviewed"
        >
          ${icon("star")} Reviewed
        </span>
      `;
    }

    const url =
      new URL("./write-review.html", document.baseURI);

    url.searchParams.set("visitId", booking.id);

    return `
      <a
        class="btn primary"
        data-review-booking="${esc(booking.id)}"
        href="${esc(url.href)}"
      >
        ${icon("star")} Rate Your Visit
      </a>
    `;
  };

  async function loadReviews() {
    const response = await api().getReviews();

    if (Array.isArray(response)) {
      reviews = response;
    } else if (Array.isArray(response?.items)) {
      reviews = response.items;
    } else {
      throw new Error("Invalid reviews response");
    }
  }

  function update() {
    const filtered = store.bookings().filter((booking) =>
      state.bookingTab === "الكل" ||
      state.bookingTab === "ملغاة"
        ? state.bookingTab === "الكل" ||
          booking.statusCode === "cancelled"
        : state.bookingTab === "القادمة"
          ? [
              "pending",
              "confirmed",
              "in-progress",
              "waitlisted",
            ].includes(booking.statusCode) &&
            !isPastVisit(booking)
          : ["completed", "no-show"].includes(
              booking.statusCode
            ) || isPastVisit(booking)
    );

    const rules =
      state.bookingSort === "newest"
        ? [
            {
              field: "createdAt",
              type: "date",
              direction: "desc",
            },
          ]
        : state.bookingSort === "oldest"
          ? [
              {
                field: "createdAt",
                type: "date",
              },
            ]
          : state.bookingSort === "status"
            ? [
                { field: "statusCode" },
                { field: "date", type: "date" },
                { field: "time" },
              ]
            : [
                { field: "date", type: "date" },
                { field: "time" },
              ];

    const list = sortRecords(filtered, rules);
    const target = document.querySelector("#booking-results");

    if (!target) return;

    const pageCount = Math.ceil(list.length / pageSize);
    currentPage = Math.min(currentPage, Math.max(1, pageCount));
    const pageStart = (currentPage - 1) * pageSize;
    const pagination = document.querySelector("#booking-pagination");

    target.setAttribute(
      "aria-labelledby",
      `tab-${state.bookingTab}`
    );

    document.querySelector("#booking-count").textContent =
      `${list.length} ${list.length === 1 ? "booking" : "bookings"}`;

    target.innerHTML = list.length
      ? list.slice(pageStart, pageStart + pageSize)
          .map(
            (booking) => `
              <article class="booking-row" data-status="${esc(booking.statusCode || "")}">
                ${bookingThumbnail(booking)}

                <div class="booking-main">
                  <h3>${esc(serviceName(booking))}</h3>

                  <p class="booking-meta">
                    <span>${icon("government")} <bdi>${esc(orgName(booking))}</bdi></span>
                    <span>${icon("pin")} <bdi>${esc(booking.branch)}</bdi></span>
                  </p>

                  <p class="booking-meta">
                    <span>${icon("calendar")} ${esc(booking.day)}, <bdi>${esc(booking.date)}</bdi></span>
                    <span>${icon("clock")} <bdi>${esc(booking.time)}</bdi></span>
                  </p>

                  ${
                    booking.interviewId
                      ? `
                        <small class="block">
                          Job Interview Visit
                        </small>
                      `
                      : ""
                  }
                </div>

                ${badge(
                  booking.status,
                  `status ${
                    booking.statusCode === "cancelled"
                      ? "cancelled"
                      : ""
                  }`
                )}

                <div class="row-actions">
                  <button
                    type="button"
                    class="btn soft"
                    data-track="${esc(booking.id)}"
                  >
                    ${icon("pin")} Track Visit
                  </button>

                  ${reviewAction(booking)}

                  ${
                    [
                      "pending",
                      "confirmed",
                      "waitlisted",
                    ].includes(booking.statusCode) &&
                    !booking.interviewId
                      ? `
                        <button
                          type="button"
                          class="icon-btn row-menu"
                          data-booking-menu="${esc(booking.id)}"
                          aria-label="Booking Options"
                          aria-expanded="false"
                        >
                          ${icon("more")}
                        </button>
                      `
                      : ""
                  }
                </div>
              </article>
            `
          )
          .join("")
      : empty("No bookings in this section.");

    pagination.hidden = pageCount < 2;
    pagination.innerHTML = pageCount < 2 ? "" : Array.from({ length: pageCount }, (_, index) => {
      const number = index + 1;
      return `<button type="button" data-booking-page="${number}" aria-label="Page ${number}"${number === currentPage ? ' aria-current="page"' : ""}>${number}</button>`;
    }).join("");
    pagination.onclick = (event) => {
      const button = event.target.closest("[data-booking-page]");
      if (!button || Number(button.dataset.bookingPage) === currentPage) return;
      currentPage = Number(button.dataset.bookingPage);
      update();
      pagination.querySelector('[aria-current="page"]')?.focus();
      target.scrollIntoView({ block: "nearest" });
    };

    target.querySelectorAll(".booking-thumbnail").forEach((image) => {
      const recover = () => {
        if (image.getAttribute("src") === bookingArtwork) {
          image.hidden = true;
        } else if (image.getAttribute("src") === image.dataset.bookingFallback) {
          image.src = bookingArtwork;
        } else {
          image.src = image.dataset.bookingFallback;
        }
      };
      image.addEventListener("error", recover);
      if (image.complete && image.naturalWidth === 0) recover();
    });

    target.querySelectorAll("[data-track]").forEach(
      (button) => {
        button.onclick = (event) =>
          busy(event.currentTarget, () =>
            tracking(
              store.bookings().find(
                (booking) =>
                  booking.id === button.dataset.track
              ),
              update
            )
          );
      }
    );

    target
      .querySelectorAll("[data-booking-menu]")
      .forEach((button) => {
        button.onclick = () => {
          const booking = store.bookings().find(
            (item) =>
              item.id === button.dataset.bookingMenu
          );

          if (!booking) return;

          const dialog = modal(
            "Booking Options",
            `
              <h3>${esc(serviceName(booking))}</h3>

              <div class="form-actions">
                ${
                  canMoveBooking(booking)
                    ? `
                      <a
                        class="btn soft"
                        href="${href("reschedule-visit", {
                          id: booking.id,
                        })}"
                      >
                        Reschedule Appointment
                      </a>
                    `
                    : ""
                }

                <button
                  class="btn danger"
                  data-cancel-booking
                >
                  Cancel Booking
                </button>
              </div>
            `
          );

          dialog.host.querySelector(
            "[data-cancel-booking]"
          ).onclick = () => {
            dialog.close();
            cancelBooking(booking, update);
          };
        };
      });
  }

  document.querySelector(
    "#booking-sort"
  ).onchange = (event) => {
    state.bookingSort = event.target.value;
    currentPage = 1;
    update();
  };

  update();

  bindTabs("booking-tab", (tab) => {
    state.bookingTab = tab;
    currentPage = 1;
    update();
  });

  const refresh = async () => {
    if (running || document.hidden) return;

    running = true;

    try {
      await Promise.all([refreshBookings(), loadReviews()]);
      update();
    } catch (error) {
      toast(errorText(error));
    } finally {
      running = false;
    }
  };

  // Avoid full booking/review database reads every 10 seconds while idle.
  // Manual booking actions still refresh immediately; returning to the tab also refreshes.
  const timer = setInterval(refresh, 30000);
  const refreshWhenVisible = () => {
    if (!document.hidden) void refresh();
  };
  document.addEventListener("visibilitychange", refreshWhenVisible);
  setCleanup(() => {
    clearInterval(timer);
    document.removeEventListener("visibilitychange", refreshWhenVisible);
  });

  const created = params.has("created") && store.bookings().find(b=>b.id===params.get("created"));

  if (created && ["pending", "confirmed"].includes(created.statusCode)) {
    toast(
      created.statusCode === "pending"
        ? "Your booking was submitted and is awaiting organization approval."
        : document.documentElement.lang === "ar" ? "تم تأكيد حجزك." : "Your booking is confirmed."
    );

    history.replaceState(
      null,
      "",
      (window.WusoolPagePath || location.pathname)
    );
  }

  const tracked = params.get("track");

  if (tracked) {
    const record = store.bookings().find(
      (booking) => booking.id === tracked
    );

    if (record) {
      tracking(record, update);
    }
  }

  refresh().catch((error) => {
    toast(errorText(error));
  });
}

// ==================================================
// FAVORITES
// ==================================================

function renderFavorites() {
  const ids = store.favorites();
  const isOrg = state.favoriteTab === "المؤسسات";

  const list = isOrg
    ? [...institutions.filter((organization) => ids.includes(organization.id)),
       ...branches.filter(branch=>ids.includes(branch.id)).map(branch=>({...branch,name:branch.organizationName+' — '+branch.branchName,tagline:branch.address||branch.city||'',isBranch:true}))]
    : services.filter((service) =>
        ids.includes(service.favoriteId || service.id)
      );

  shell(
    `
      <div class="favorites-heading">
        <h1>Favorites</h1>

        ${englishTabs(
          ["المؤسسات", "الخدمات"],
          state.favoriteTab,
          "favorite-tab"
        )}
      </div>

      <div
        class="${isOrg ? "institution-grid" : "service-grid"}"
        role="tabpanel"
        aria-labelledby="tab-${state.favoriteTab}"
      >
        ${
          list.length
            ? list
                .map((item) =>
                  isOrg
                    ? institutionCard(item, true)
                    : serviceCard(item)
                )
                .join("")
            : empty("No available favorites yet.")
        }
      </div>
    `
  );

  bindFavorites(document, renderFavorites);

  bindTabs("favorite-tab", (tab) => {
    state.favoriteTab = tab;
    renderFavorites();
  });
}

// ==================================================
// PROFILE MENU
// ==================================================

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

// ==================================================
// PROFILE
// ==================================================

function renderProfile() {
  const profile = store.profile();
  const career = profile.career || {};

  const fields = [
    ["city", "City"],
    ["educationLevel", "Education Level"],
    ["university", "University"],
    ["major", "Major"],
    ["graduationYear", "Graduation Year"],
    ["gpa", "GPA"],
    ["employmentStatus", "Employment Status"],
    ["yearsExperience", "Years of Experience"],
    ["skills", "Skills"],
    ["linkedinUrl", "LinkedIn Profile URL"],
    ["portfolioUrl", "Portfolio URL"],
  ];

  shell(
    `
      ${heading("My Profile", "Manage your personal information, accessibility, and preferences.", { banner: "citadel", compact: true })}

      <div class="profile-layout">
        ${profileMenu("user-profile")}

        <section class="panel profile-card">
          <div class="profile-avatar">
            <span class="avatar-initial large-avatar">
              ${esc(profile.name.charAt(0))}
            </span>

            <div>
              <h3>${esc(profile.name)}</h3>
              <p>${esc(profile.email)}</p>
            </div>

            <button class="btn primary" data-edit-profile>
              Edit Profile
            </button>
          </div>

          <form class="profile-fields" id="profile-form">
            <h2>Personal Information</h2>

            <label class="field">
              Name
              <input
                name="name"
                value="${esc(profile.name)}"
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
                value="${esc(profile.email)}"
                required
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
                value="${esc(profile.phone)}"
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
              ${
                params.get("section") === "career"
                  ? "open"
                  : ""
              }
            >
              <summary><i class="bi bi-briefcase" aria-hidden="true"></i>Career Profile for Recruitment</summary>

              <p class="muted">
                This information is used to preview your
                job application and is shared only with your consent.
              </p>

              <div class="career-profile-grid">
                ${fields
                  .map(
                    ([key, title]) => `
                      <label class="field">
                        ${title}

                        <input
                          name="career:${key}"
                          value="${esc(career[key] || "")}"
                          ${
                            /Url$/.test(key)
                              ? 'type="url" dir="ltr"'
                              : ""
                          }
                          readonly
                        >
                      </label>
                    `
                  )
                  .join("")}
              </div>

              <label class="field">
                Professional Summary

                <textarea
                  name="career:professionalSummary"
                  readonly
                  maxlength="4000"
                >${esc(career.professionalSummary || "")}</textarea>
              </label>

              <label class="field" data-cv-field hidden>
                CV / Resume

                <input
                  name="cv"
                  type="file"
                  accept=".pdf,.doc,.docx"
                >
              </label>

              <p class="muted">
                ${
                  career.cvDocument?.uploaded === true
                    ? "Uploaded CV: " +
                      esc(
                        career.cvFileName ||
                        career.cvDocument.name
                      )
                    : "No CV has been uploaded to the file service."
                }
              </p>
            </details>

            <div class="profile-save form-actions" hidden>
              <button class="btn primary" type="submit">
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
              data-profile-error
            ></p>
          </form>
        </section>
      </div>
    `
  );

  const form = document.querySelector("#profile-form");

  document.querySelector("[data-edit-profile]").onclick = (event) => {
    form.querySelectorAll("input,textarea").forEach((element) => {
      element.readOnly = false;
    });

    form.querySelector(".profile-save").hidden = false;
    form.querySelector("[data-cv-field]").hidden = false;

    event.currentTarget.hidden = true;

    form.querySelector("input").focus();
  };

  document.querySelector("[data-profile-cancel]").onclick =
    renderProfile;

  form.onsubmit = (event) => {
    event.preventDefault();

    busy(form.querySelector('[type="submit"]'), async () => {
      const formData = new FormData(form);

      const name = String(formData.get("name") || "").trim();
      const phone = String(formData.get("phone") || "").trim();

      if (!name || !phone) {
        form.querySelector("[data-profile-error]").textContent =
          "Please enter valid information.";
        return;
      }

      const value = {
        name,
        email: formData.get("email"),
        phone,

        career: {
          ...career,

          ...Object.fromEntries(
            [...formData]
              .filter(([key]) => key.startsWith("career:"))
              .map(([key, fieldValue]) => [
                key.slice(7),
                String(fieldValue).trim(),
              ])
          ),

          firstName: name.split(" ")[0],
          lastName: name.split(" ").slice(1).join(" "),
          phoneNumber: phone,
          emailAddress: formData.get("email"),
        },
      };

      const cv = formData.get("cv");

      // Profile and optional CV are saved through the existing authenticated
      // profile store, which validates the file and uses server ETags.
      await store.saveProfile(value, cv?.size ? cv : null);

      renderProfile();

      toast("Your profile has been saved.");
    });
  };
}

// ==================================================
// ACCESSIBILITY
// ==================================================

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

// ==================================================
// MAP
// ==================================================

function renderMap() {
  shell(
    `
      ${heading(
        "Explore Map",
        "Find published branches by organization or branch name."
      )}

      <div class="glass-toolbar">
        ${search(
          "Search for an organization or branch...",
          state.query
        )}

        <div class="location-actions">
          <button type="button" class="btn soft" data-my-location>
            ${icon("locate")} My Location
          </button>
        </div>
      </div>

      <div class="map-layout">
        <div class="map-page-content">
          ${mapMarkup("discovery-map")}
        </div>

        <aside class="panel map-side" aria-labelledby="map-side-title">
          <h2 id="map-side-title">Branches</h2>
          <p class="muted" id="map-count" role="status"></p>
          <div class="map-list" id="map-results"></div>
        </aside>
      </div>
    `,
    "explore-places",
    "map-page"
  );

  let live = null;

  const update = () => {
    live?.destroy();

    const filtered = branches.filter((branch) =>
      `${
        branch.organizationName
      } ${
        branch.branchName
      } ${
        branch.address || ""
      } ${
        branch.city || ""
      }`
        .toLowerCase()
        .includes(state.query.toLowerCase())
    );

    const selected = filtered.find(
      (branch) => branch.id === params.get("branch")
    );

    live = mountMap(document, {
      records: filtered,
      destination: selected,
    });

    const omitted = filtered.filter(
      (branch) => !point(branch)
    ).length;

    document.querySelector("#map-count").textContent =
      `${filtered.length - omitted} branches on the map${
        omitted ? ` • ${omitted} without coordinates` : ""
      }`;

    // Each branch focuses its pin (popup has "Explore Services"); branches without
    // coordinates link straight to their services instead.
    document.querySelector("#map-results").innerHTML =
      filtered.length
        ? filtered
            .map((branch) => {
              const body = `
                  ${logo(orgById(branch.organizationId))}

                  <span>
                    <bdi>${esc(branch.organizationName)}</bdi>

                    <small class="block">
                      <bdi>${esc(branch.branchName)}</bdi>
                    </small>

                    ${
                      !point(branch)
                        ? `
                          <small class="block muted">
                            Location unavailable
                          </small>
                        `
                        : ""
                    }
                  </span>`;
              return point(branch)
                ? `<button type="button" class="map-item" data-map-focus="${esc(branch.id)}" aria-pressed="false">${body}</button>`
                : `<a class="map-item" href="${href("organization-services", { id: branch.organizationId, branch: branch.id })}">${body}</a>`;
            })
            .join("")
        : empty("No matching branches found.");

    document.querySelectorAll("[data-map-focus]").forEach((button) => {
      button.onclick = () => {
        document.querySelectorAll("[data-map-focus]").forEach((other) => {
          other.classList.toggle("active", other === button);
          other.setAttribute("aria-pressed", String(other === button));
        });
        live?.focus?.(button.dataset.mapFocus);
        if (matchMedia("(max-width: 900px)").matches) {
          document.querySelector(".live-map")?.scrollIntoView({ behavior: "smooth", block: "center" });
        }
      };
    });
  };

  update();

  document.querySelector("#search").oninput = (event) => {
    state.query = event.target.value;
    update();
  };

  bindSearch((query) => {
    state.query = query;
    update();
  });

  // Not [data-location]: the header's preferences panel also carries that attribute.
  document.querySelector("[data-my-location]").onclick = () =>
    live?.locate();

  setCleanup(() => live?.destroy());
}

// ==================================================
// NOTIFICATIONS
// ==================================================

// The notifications page was retired: old links land on the home page with the header dropdown open.
async function renderNotifications() {
  await renderHome();
  setTimeout(() => document.querySelector("[data-notifications]")?.click(), 400);
}

async function renderNotificationsPageRetired() {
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
                <h3>${esc(notification.title)}</h3>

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
      : empty("No notifications yet.");
  } catch (error) {
    const root = document.querySelector("#notifications-results");

    if (root) {
      root.innerHTML = empty(errorText(error));
    }
  }
}

// ==================================================
// HELP
// ==================================================

function renderHelp() {
  const B = bilingual;
  const actions = [
    ["support-request", "bi-headset", "Submit a support request", "إرسال طلب دعم", "Our team replies inside your account.", "يرد فريقنا داخل حسابك.", true],
    ["my-visits", "bi-calendar2-check", "My bookings & visits", "حجوزاتي وزياراتي", "Track, reschedule or cancel a visit.", "تتبّع زيارة أو أعد جدولتها أو ألغها."],
    ["recruitment", "bi-briefcase", "Jobs & applications", "الوظائف والطلبات", "Apply for jobs and follow your applications.", "قدّم على الوظائف وتابع طلباتك."],
    ["explore-places", "bi-map", "Explore the map", "استكشف الخريطة", "Find accessible branches near you.", "اعثر على فروع مهيأة بالقرب منك."],
    ["my-reviews", "bi-star", "My reviews", "تقييماتي", "See and edit the reviews you wrote.", "اعرض تقييماتك وعدّلها."],
    ["user-profile", "bi-person-gear", "Profile & settings", "الملف الشخصي والإعدادات", "Accessibility, favorites, language and theme.", "الوصول والمفضلة واللغة والمظهر."],
  ];
  const steps = [
    ["bi-search", "Find & book", "ابحث واحجز", "Choose the organization, branch, service and an available time.", "اختر المؤسسة والفرع والخدمة ووقتًا متاحًا."],
    ["bi-patch-check", "Approval", "الموافقة", "The organization confirms your booking; you get a notification.", "تؤكد المؤسسة حجزك ويصلك إشعار."],
    ["bi-signpost-split", "On your way", "في الطريق", "Tap “I'm on my way” and follow the route to the branch.", "اضغط «أنا في الطريق» واتبع المسار إلى الفرع."],
    ["bi-qr-code-scan", "Show your QR", "اعرض رمز QR", "Reception scans your Visit QR Pass to check you in.", "يمسح الاستقبال بطاقة الزيارة لتسجيل وصولك."],
    ["bi-stars", "AI indoor guide", "المرشد الذكي", "Take a photo inside and the AI tells you where to go.", "صوّر ما أمامك ويخبرك الذكاء الاصطناعي أين تتجه."],
  ];
  const faqs = [
    ["Why can't I see available times?", "لماذا لا تظهر أوقات متاحة؟", "Times appear only inside the branch working hours and capacity. If you need staff assistance, only slots with a free assistant are shown. Try another day or branch.", "تظهر الأوقات ضمن ساعات عمل الفرع وسعته فقط. إذا طلبت مساعدة موظف تظهر فقط الأوقات التي يتوفر فيها مساعد. جرّب يومًا أو فرعًا آخر."],
    ["Where is my QR pass?", "أين أجد بطاقة QR؟", "Open My Bookings, press Track Visit, then Visit QR Pass. It appears after the organization approves the booking.", "افتح حجوزاتي واضغط تتبع الزيارة ثم بطاقة الزيارة. تظهر بعد موافقة المؤسسة على الحجز."],
    ["How does the AI indoor guide work?", "كيف يعمل المرشد الذكي داخل الفرع؟", "After reception verifies your QR, open Track Visit and take a photo of what is in front of you. The on-site AI describes where you are and the next steps. Photos are not stored.", "بعد أن يتحقق الاستقبال من رمزك افتح تتبع الزيارة وصوّر ما أمامك. يصف الذكاء الاصطناعي المحلي مكانك والخطوات التالية. لا تُحفظ الصور."],
    ["How do I change the language or theme?", "كيف أغيّر اللغة أو المظهر؟", "Use the language button in the header, or open My Profile › Language & Appearance. Your choice is saved to your account.", "استخدم زر اللغة في الأعلى أو افتح الملف الشخصي › اللغة والمظهر. يُحفظ اختيارك في حسابك."],
    ["Can I reschedule or cancel?", "هل يمكنني تعديل الموعد أو إلغاؤه؟", "Yes. From My Bookings open the ••• menu on the booking card and choose Reschedule or Cancel.", "نعم. من حجوزاتي افتح قائمة ••• على بطاقة الحجز واختر تعديل الموعد أو الإلغاء."],
    ["What does the accessibility score mean?", "ماذا يعني تقييم إمكانية الوصول؟", "It is an AI estimate from the branch's published photos, not an on-site audit. Use it as a guide and check the visitor reviews.", "هو تقدير بالذكاء الاصطناعي من صور الفرع المنشورة وليس تدقيقًا ميدانيًا. استخدمه كدليل وراجع تقييمات الزوار."],
    ["Where are my notifications?", "أين الإشعارات؟", "Press the bell in the header to see booking and recruitment updates.", "اضغط الجرس في الأعلى لرؤية تحديثات الحجوزات والتوظيف."],
  ];
  shell(
    `
      ${heading("Help & Support", "Quick answers, clear steps, and a team ready to help.")}
      <div class="hp-page">
        <section class="hp-search panel">
          <div><h2>${B("How can we help?", "كيف نقدر نساعدك؟")}</h2><p>${B("Search the questions or jump straight to an action.", "ابحث في الأسئلة أو انتقل مباشرة إلى الإجراء.")}</p></div>
          <label class="hp-box"><i class="bi bi-search"></i><input type="search" id="hp-q" autocomplete="off" placeholder="${esc(document.documentElement.lang === "ar" ? "اكتب سؤالك… مثل QR أو موعد" : "Type a question… e.g. QR or appointment")}"></label>
        </section>

        <section class="hp-actions">${actions.map(([route, ic, en, ar, den, dar, main]) => `
          <a class="hp-action${main ? " main" : ""}" href="${href(route)}">
            <span class="hp-aico"><i class="bi ${ic}"></i></span>
            <span class="hp-atxt"><strong>${B(en, ar)}</strong><small>${B(den, dar)}</small></span>
            <i class="bi bi-arrow-right-short hp-go"></i>
          </a>`).join("")}
        </section>

        <section class="panel hp-steps">
          <h2>${B("How your visit works", "كيف تتم زيارتك")}</h2>
          <ol>${steps.map(([, en, ar, den, dar], i) => `
            <li><span class="hp-n">${i + 1}</span><img class="hp-step-art" src="/migration/frontend/portal/reference-art/help-step-${i + 1}.jpg" alt="" loading="lazy"><strong>${B(en, ar)}</strong><small>${B(den, dar)}</small></li>`).join("")}</ol>
        </section>

        <div class="hp-two">
          <section class="panel hp-faq">
            <h2>${B("Frequently asked questions", "الأسئلة الشائعة")}</h2>
            <div id="hp-faqs">${faqs.map(([qen, qar, aen, aar]) => `
              <details class="hp-q" data-text="${esc((qen + " " + qar + " " + aen + " " + aar).toLowerCase())}">
                <summary>${B(qen, qar)}<i class="bi bi-plus-lg"></i></summary>
                <p>${B(aen, aar)}</p>
              </details>`).join("")}</div>
            <p class="hp-none" hidden>${B("No matching question. Send us a support request.", "لا يوجد سؤال مطابق. أرسل لنا طلب دعم.")}</p>
          </section>
          <aside class="panel hp-contact">
            <img class="hp-contact-art" src="/migration/frontend/portal/reference-art/help-contact.jpg" alt="" loading="lazy">
            <h2>${B("Still need help?", "ما زلت بحاجة لمساعدة؟")}</h2>
            <p>${B("Send a request and our support team will answer inside your account. You can follow every update from the notifications bell.", "أرسل طلبًا وسيرد فريق الدعم داخل حسابك. تابع كل تحديث من جرس الإشعارات.")}</p>
            <a class="btn primary" href="${href("support-request")}"><i class="bi bi-send"></i> ${B("Submit support request", "إرسال طلب دعم")}</a>
            <ul><li><i class="bi bi-shield-lock"></i>${B("Your request stays private to you and the support team.", "طلبك خاص بك وبفريق الدعم فقط.")}</li>
            <li><i class="bi bi-universal-access"></i>${B("Tell us about any accessibility need.", "أخبرنا بأي احتياج للوصول.")}</li></ul>
          </aside>
        </div>
      </div>
    `,
    "help-support"
  );
  const q = document.querySelector("#hp-q");
  q?.addEventListener("input", () => {
    const v = q.value.trim().toLowerCase();
    let shown = 0;
    document.querySelectorAll(".hp-q").forEach((d) => {
      const hit = !v || d.dataset.text.includes(v);
      d.hidden = !hit; if (hit) shown++;
      if (v && hit) d.open = true;
    });
    document.querySelector(".hp-none").hidden = shown > 0;
  });
}

// ==================================================
// SUPPORT
// ==================================================

function renderSupport() {
  shell(
    `
      ${heading("Support Request")}

      <form class="panel" id="support-form">
        <label class="field">
          Subject
          <input
            name="subject"
            required
            maxlength="120"
          >
        </label>

        <label class="field">
          Request Details
          <textarea
            name="description"
            required
            maxlength="4000"
          ></textarea>
        </label>

        <button class="btn primary" type="submit">
          Submit Request
        </button>
      </form>
    `,
    "help-support"
  );

  document.querySelector("form").onsubmit = async (event) => {
    event.preventDefault();

    const form = event.currentTarget;

    if (!(await WusoolDialog.confirm(document.documentElement.lang === "ar" ? "إرسال طلب الدعم هذا؟" : "Send this support request?", { variant: "confirm", title: document.documentElement.lang === "ar" ? "طلب دعم جديد" : "New support request", okText: document.documentElement.lang === "ar" ? "إرسال" : "Send" }))) return;

    busy(form.querySelector("button"), async () => {
      const formData = new FormData(form);

      await api().saveTicket({
        kind: "support",
        category: formData.get("subject"),
        subject: formData.get("subject"),
        title: formData.get("subject"),
        description: formData.get("description"),
        requesterId: store.profile().id,
        status: "Open",
      });

      form.reset();

      toast("Your support request has been submitted.");
    });
  };
}

// ==================================================
// RESCHEDULE
// ==================================================

// Pending bookings can be moved; so can a confirmed visit without assistance that has not started.
function canMoveBooking(booking) {
  return booking.statusCode === "pending" || (
    booking.statusCode === "confirmed" &&
    !booking.requiresAssistant &&
    (booking.journeyState || "not-started") === "not-started" &&
    !booking.appointmentProposal
  );
}

async function renderReschedule() {
  const booking = store.bookings().find(
    (item) => item.id === params.get("id")
  );

  if (
    !booking ||
    !canMoveBooking(booking) ||
    booking.interviewId
  ) {
    shell(
      `
        ${heading("Reschedule Appointment")}
        ${empty(
          "This booking cannot be changed."
        )}
      `
    );
    return;
  }

  shell(
    `
      ${heading("Reschedule Appointment")}

      <form class="panel" id="reschedule-form">
        <h2>${esc(serviceName(booking))}</h2>

        <label class="field">
          Date
          <input
            type="date"
            name="date"
            required
            value="${esc(booking.date)}"
          >
        </label>

        ${booking.requiresAssistant ? `<label class="field">
          Time

          <select name="time" required>
            <option value="">Select a date first</option>
          </select>
        </label>` : `<label class="field">
          Time
          <input type="time" name="time" required value="${esc(booking.time)}">
        </label>`}

        <button class="btn primary" type="submit">
          ${booking.requiresAssistant
            ? "Submit Reschedule Request"
            : document.documentElement.lang === "ar" ? "احفظ الموعد الجديد" : "Save new time"}
        </button>

        <p
          class="validation"
          data-error
          role="alert"
        ></p>
      </form>
    `,
    "my-visits"
  );

  const form = document.querySelector("form");
  let revision = 0;

  const availability = async () => {
    const version = ++revision;

    form.querySelector("select").innerHTML =
      '<option value="">Loading available times...</option>';

    try {
      const result = await api().getBookingAvailability(
        booking.branchId,
        form.elements.date.value,
        booking.serviceId,
        {
          requiresAssistant: booking.requiresAssistant,
          excludeBookingId: booking.id,
        }
      );

      if (version !== revision) return;

      form.querySelector("select").innerHTML =
        '<option value="">Select a time</option>' +
        result.slots
          .map(
            (time) => `
              <option value="${esc(time)}">
                ${esc(time)}
              </option>
            `
          )
          .join("");

      if (!result.slots.length) {
        form.querySelector("[data-error]").textContent =
          "No appointment slots are available on the selected date.";
      }
    } catch (error) {
      form.querySelector("[data-error]").textContent =
        errorText(error);
    }
  };

  if (booking.requiresAssistant) form.elements.date.onchange = availability;

  form.onsubmit = (event) => {
    event.preventDefault();

    busy(form.querySelector("button"), async () => {
      await api().updateBooking(booking.id, {
        date: form.elements.date.value,
        time: form.elements.time.value,
        expectedRevision: booking.revision,
        requiresAssistant: booking.requiresAssistant,
        serviceId: booking.serviceId,
      });

      location.assign(href("my-visits"));
    });
  };

  if (booking.requiresAssistant) availability();
}

// ==================================================
// LANGUAGE AND THEME
// ==================================================

function renderAccount() {
  const language =
    document.documentElement.lang === "ar" ? "ar" : "en";

  const mode = window.WusoolTheme?.preference || "system";

  shell(
    `
      ${heading("Language & Appearance")}

      <div class="profile-layout">
        ${profileMenu("account-settings")}

        <section class="panel plain-content">
          <h2>Display Preferences</h2>

          <label class="field" for="account-language">
            Language

            <select id="account-language">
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

          <label class="field" for="account-theme">
            Theme

            <select id="account-theme">
              <option
                value="light"
                ${mode === "light" ? "selected" : ""}
              >
                Light
              </option>

              <option
                value="dark"
                ${mode === "dark" ? "selected" : ""}
              >
                Dark
              </option>

              <option
                value="system"
                ${mode === "system" ? "selected" : ""}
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
    `
  );

  document.querySelector("#account-language").onchange =
    async (event) => {
      await window.WusoolPreferences?.setLanguage(
        event.target.value
      );

      renderAccount();
    };

  document.querySelector("#account-theme").onchange =
    (event) =>
      window.WusoolTheme?.set(
        event.target.value,
        event.target
      );
}

// ==================================================
// ROUTES
// ==================================================

async function cancelBooking(booking,update){
 const dialog = modal(
   'Cancel Visit',
   '<form id="server-cancel"><label class="field">Reason<textarea name="reason" required maxlength="1000"></textarea></label></form>',
   { footer: '<button class="btn danger" type="submit" form="server-cancel">Confirm Cancellation</button>' }
 );
 const form = dialog.host.querySelector('form');
 const confirmButton = dialog.host.querySelector('[form="server-cancel"]');
 form.onsubmit = (event) => {
   event.preventDefault();
   busy(confirmButton, async () => {
     await api().cancelBooking(booking.id, form.elements.reason.value, booking.revision);
     dialog.close();
     await update();
   });
 };
}
const renders = {
  "user-dashboard": renderHome,
  institutions: renderInstitutions,
  "service-directory": renderServices,
  "organization-services": renderInstitution,
  "plan-visit": renderWizard,
  "my-visits": renderBookings,
  "my-tickets": renderBookings,
  "saved-places": () => location.replace(href("user-profile") + "#favorites"),
  "user-profile": renderProfile,
  "accessibility-preferences": () => location.replace(href("user-profile") + "#access"),
  "explore-places": renderMap,
  "help-support": renderHelp,
  notifications: renderNotifications,
  "account-settings": () => location.replace(href("user-profile") + "#display"),
  recruitment: renderRecruitment,
  "reschedule-visit": renderReschedule,
  "support-request": renderSupport,
  "my-reviews": renderMyReviews,
  "write-review": renderWriteReview,
  "user-place-details": redirectToBranch,
  "community-reviews": redirectToBranch,
  "visit-details": () => location.replace(href("my-visits")),
  "visit-summary": () => location.replace(href("my-visits")),
};

// ==================================================
// INITIALIZATION
// ==================================================

try {
  if (await store.initialize()) {
    const branchNames = new Map(
      branches.map((branch) => [branch.id, branch.branchName || ""])
    );
    services.forEach((service) => {
      service.favoriteId ??=
        `service:${service.branchId}:${service.id}`;
      service.branchName = branchNames.get(service.branchId) || "";
    });

    applySettings();

    currentRender = renders[page] || renderHome;

    await currentRender();

    // Switching language re-labels organizations from their server translations and redraws
    // the current page (the page's own cleanup runs first; state such as filters is kept).
    document.addEventListener("wusool:preferences", (event) => {
      const language = event.detail?.language;
      if (!["en", "ar"].includes(language)) return;
      localizeCatalog(language);
      // Never redraw pages that hold unsaved form input (booking wizard, reschedule, settings).
      const redraw = new Set(["user-dashboard", "institutions", "service-directory", "organization-services", "my-visits", "my-tickets", "saved-places", "explore-places"]);
      if (!redraw.has(page)) return;
      Promise.resolve(currentRender()).catch((error) => toast(errorText(error)));
    });
  }
} catch (error) {
  document.querySelector("#app").innerHTML = `
    <main class="page">
      <section class="panel">
        <h1>Unable to Load the User Portal</h1>

        <p>${esc(errorText(error))}</p>

        <button
          class="btn primary"
          data-retry-portal
        >
          Try Again
        </button>
      </section>
    </main>
  `;
  document.querySelector('[data-retry-portal]').addEventListener('click',()=>location.reload());
}

// ==================================================

// Reviews tab: rating summary + review cards (rating, text, accessibility notes, photo, recommendation).
function reviewsSection(reviews, organization) {
  const isAr = document.documentElement.lang === "ar";
  const L = (en, ar) => (isAr ? ar : en);
  const stars = (n) => {
    const v = Math.max(0, Math.min(5, Math.round(Number(n) || 0)));
    return `<span class="rv-stars" aria-label="${v}/5">${[1, 2, 3, 4, 5].map((i) => `<i class="bi bi-star${i <= v ? "-fill" : ""}"></i>`).join("")}</span>`;
  };
  const total = reviews.length;
  const avg = total ? reviews.reduce((a, r) => a + (Number(r.rating) || 0), 0) / total : 0;
  const dist = [5, 4, 3, 2, 1].map((n) => [n, reviews.filter((r) => Math.round(Number(r.rating) || 0) === n).length]);
  const recommended = reviews.filter((r) => /^(yes|true)$/i.test(String(r.recommended ?? ""))).length;
  const tagCount = {};
  reviews.forEach((r) => (r.accessibilityFeatures || []).forEach((f) => (tagCount[f] = (tagCount[f] || 0) + 1)));
  const topTags = Object.entries(tagCount).sort((a, b) => b[1] - a[1]).slice(0, 6);
  const branchName = (id) => organization.branches.find((b) => b.id === id)?.branchName || "";
  const photoUrl = (r) => typeof r.photo === "string" ? r.photo : r.photo?.url || r.photo?.dataUrl || "";
  return `
    <section class="panel plain-content rv-tab">
      <div class="rv-head">
        <h2>${L("Visitor Reviews", "تقييمات الزوار")}</h2>
        <span class="rv-count">${total} ${L(total === 1 ? "review" : "reviews", "تقييم")}</span>
      </div>
      ${total ? `
      <div class="rv-summary">
        <div class="rv-avg"><b>${avg.toFixed(1)}</b>${stars(avg)}<small>${L("Average rating", "متوسط التقييم")}</small></div>
        <div class="rv-dist">${dist.map(([n, c]) => `<div class="rv-bar"><span>${n} <i class="bi bi-star-fill"></i></span><div><i style="width:${total ? Math.round((c / total) * 100) : 0}%"></i></div><em>${c}</em></div>`).join("")}</div>
        <div class="rv-kpis">
          <div><b>${total ? Math.round((recommended / total) * 100) : 0}%</b><span>${L("would recommend", "يوصون بالمكان")}</span></div>
          ${topTags.length ? `<div class="rv-tags"><span>${L("Most mentioned", "الأكثر ذكرًا")}</span>${topTags.map(([t, c]) => `<em><i class="bi bi-universal-access"></i>${esc(t)} · ${c}</em>`).join("")}</div>` : ""}
        </div>
      </div>
      <div class="rv-grid">${reviews.sort((a, b) => Date.parse(b.createdAt) - Date.parse(a.createdAt)).map((r) => {
        const name = r.name || r.userName || L("Verified visitor", "زائر موثّق");
        const photo = photoUrl(r);
        return `<article class="rv-card" data-rating="${Math.round(Number(r.rating) || 0)}">
          <header><span class="rv-avatar">${esc(String(name).trim().charAt(0).toUpperCase() || "V")}</span>
            <div><strong>${esc(name)}</strong><small>${branchName(r.branchId) ? `<i class="bi bi-geo-alt"></i> ${esc(branchName(r.branchId))} · ` : ""}${esc(safeDate(r.createdAt))}</small></div>
            ${stars(r.rating)}</header>
          ${r.title && r.title !== r.comment ? `<h3>${esc(r.title)}</h3>` : ""}
          <p>${esc(r.comment || r.feedback || r.text || "")}</p>
          ${(r.accessibilityFeatures || []).length ? `<div class="rv-chips">${r.accessibilityFeatures.map((f) => `<em><i class="bi bi-check2-circle"></i>${esc(f)}</em>`).join("")}</div>` : ""}
          ${photo ? `<button type="button" class="rv-photo" data-review-photo="${esc(photo)}"><img src="${esc(photo)}" alt="" loading="lazy"><span><i class="bi bi-arrows-fullscreen"></i></span></button>` : ""}
          <footer>
            ${/^(yes|true)$/i.test(String(r.recommended ?? "")) ? `<span class="ok"><i class="bi bi-hand-thumbs-up-fill"></i> ${L("Recommends", "يوصي بالمكان")}</span>` : ""}
            ${/accurate/i.test(String(r.informationAccuracy ?? "")) ? `<span class="info"><i class="bi bi-patch-check-fill"></i> ${L("Information was accurate", "المعلومات كانت دقيقة")}</span>` : ""}
            <span class="verified"><i class="bi bi-shield-check"></i> ${L("Verified visit", "زيارة موثّقة")}</span>
          </footer>
        </article>`; }).join("")}</div>` : `
      <div class="rv-empty"><i class="bi bi-chat-square-heart"></i><strong>${L("No reviews yet", "لا توجد تقييمات بعد")}</strong><p>${L("Reviews appear here after visitors complete a visit and share their experience.", "تظهر التقييمات هنا بعد أن يكمل الزوار زياراتهم ويشاركوا تجربتهم.")}</p></div>`}
    </section>`;
}
