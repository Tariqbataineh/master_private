"use strict";

/* ========================================
   Wusool Home Page JavaScript
======================================== */

/* ========================================
   Smooth Scrolling
======================================== */

const pageLinks = document.querySelectorAll('a[href^="#"]');

pageLinks.forEach((link) => {
  if (link.matches('.journey-skip,.journey-road-arrival') || link.closest('.journey-stops-nav,.visitor-header')) return;
  link.addEventListener("click", (event) => {
    const targetId = link.getAttribute("href");

    if (!targetId || targetId === "#") {
      return;
    }

    const targetSection = document.querySelector(targetId);

    if (!targetSection) {
      return;
    }

    event.preventDefault();

    targetSection.scrollIntoView({
      behavior: "smooth",
      block: "start",
    });
  });
});

/* ========================================
   Close Mobile Navbar
======================================== */

const navbarLinks = document.querySelectorAll("#mainNavbar .nav-link");

const navbarCollapse = document.getElementById("mainNavbar");

navbarLinks.forEach((link) => {
  link.addEventListener("click", (event) => {
    if (navbarCollapse && navbarCollapse.classList.contains("show")) {
      const bootstrapCollapse =
        bootstrap.Collapse.getOrCreateInstance(navbarCollapse);

      const hash = link.getAttribute("href");
      if (hash.startsWith("#") && !event.metaKey && !event.ctrlKey && !event.shiftKey && !event.altKey) {
        event.preventDefault();
        navbarCollapse.addEventListener("hidden.bs.collapse", () => {
          if (location.hash === hash) document.getElementById(hash.slice(1))?.scrollIntoView();
          else location.hash = hash;
        }, { once: true });
      }
      bootstrapCollapse.hide();
    }
  });
});

/* ========================================
   Card Animation
======================================== */


/* ========================================
   Store Last Visit
======================================== */

const visitInformation = {
  page: "Home",
  visitedAt: new Date().toISOString(),
};

// Visit analytics are not persisted during frontend-only hosting.
