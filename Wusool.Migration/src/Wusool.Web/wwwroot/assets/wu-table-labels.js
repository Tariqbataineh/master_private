/* Wusool design system v2: give every data cell the text of its column header (td[data-label]),
   so tables can stack into cards on phones (CSS in wusool-redesign.css §23).
   Presentation only: never changes cell content, order or handlers. Rows rendered later by
   portal scripts are labelled through a MutationObserver. Opt out with table[data-wu-no-stack]. */
(() => {
  'use strict';
  const label = (table) => {
    if (table.hasAttribute('data-wu-no-stack')) return;
    const heads = table.tHead ? [...table.tHead.rows].pop() : null;
    if (!heads) return;
    // Tables whose page already lays rows out itself (timelines, grids) keep their own design.
    if (!table.classList.contains('wu-stackable')) {
      const first = table.tBodies[0] && table.tBodies[0].rows[0];
      if (first && getComputedStyle(first).display !== 'table-row') { table.setAttribute('data-wu-no-stack', 'own-layout'); return; }
    }
    const names = [];
    for (const th of heads.cells) {
      const text = (th.textContent || '').replace(/\s+/g, ' ').trim();
      for (let i = 0; i < (th.colSpan || 1); i++) names.push(text);
    }
    if (!names.some(Boolean)) return;
    table.classList.add('wu-stackable');
    for (const body of table.tBodies) {
      for (const row of body.rows) {
        // Empty / loading rows ("No data…" in one spanning cell) stay unlabelled.
        if (row.cells.length === 1 && (row.cells[0].colSpan || 1) > 1) { row.cells[0].removeAttribute('data-label'); continue; }
        let col = 0;
        for (const cell of row.cells) {
          const name = names[col] || '';
          if (name && cell.getAttribute('data-label') !== name) cell.setAttribute('data-label', name);
          col += cell.colSpan || 1;
        }
      }
    }
  };
  // Organization portal: one equal-width primary action per row, the rest in a "⋯" menu
  // (same pattern as the bookings table). Existing buttons are moved, never recreated,
  // so their handlers and data attributes keep working.
  const orgPortal = () => !!document.getElementById('organizationSidebar');
  const ar = () => (document.documentElement.lang || '').startsWith('ar');
  const PRIMARY = '.btn-primary,.btn-wusool,.btn-success,.btn-dark,.btn-teal,.btn-solid';
  const tidyActions = (table) => {
    if (table.closest('#bookingTicketsPanel') || table.hasAttribute('data-wu-no-actions')) return;
    const heads = table.tHead ? [...table.tHead.rows].pop() : null;
    if (!heads) return;
    const idx = [...heads.cells].findIndex((th) => /actions?|إجراء/i.test(th.textContent || ''));
    if (idx < 0) return;
    for (const body of table.tBodies) for (const row of body.rows) {
      const cell = row.cells[idx];
      if (!cell || cell.querySelector('.wu-row-actions, input, select, textarea')) continue;
      const btns = [...cell.querySelectorAll('button, a.btn, a[role=button]')].filter((b) => !b.closest('details'));
      if (btns.length < 2) { if (btns.length === 1) btns[0].classList.add('wu-row-primary'); continue; }
      const visible = btns.filter((b) => !b.hidden && getComputedStyle(b).display !== 'none');
      const primary = visible.find((b) => b.matches(PRIMARY)) || visible[0] || btns[0];
      const box = document.createElement('div'); box.className = 'wu-row-actions';
      const menu = document.createElement('details'); menu.className = 'wu-row-menu';
      const sum = document.createElement('summary'); sum.textContent = '⋯';
      sum.setAttribute('aria-label', ar() ? 'مزيد من الإجراءات' : 'More actions');
      const list = document.createElement('div'); list.className = 'wu-row-menu-list';
      menu.append(sum, list);
      const host = btns.every((b) => b.parentElement === btns[0].parentElement) ? btns[0].parentElement : cell;
      host.prepend(box);
      primary.classList.add('wu-row-primary'); box.append(primary, menu);
      for (const b of btns) if (b !== primary) list.append(b);
    }
    // One width per table: as wide as its longest primary label (never cut), at least 152px.
    const prim = [...table.querySelectorAll('.wu-row-primary')];
    if (prim.length) {
      table.style.removeProperty('--wu-primary-w');
      const w = Math.max(152, ...prim.map((b) => Math.ceil(b.scrollWidth)));
      table.style.setProperty('--wu-primary-w', w + 'px');
    }
  };
  document.addEventListener('click', (e) => {
    for (const d of document.querySelectorAll('details.wu-row-menu[open]')) {
      if (!d.contains(e.target) || (e.target.closest('.wu-row-menu-list') && e.target.closest('button,a'))) d.open = false;
    }
  });
  document.addEventListener('keydown', (e) => {
    if (e.key !== 'Escape') return;
    const d = document.querySelector('details.wu-row-menu[open]');
    if (d) { d.open = false; d.querySelector('summary').focus(); }
  });
  let queued = false;
  const run = () => {
    queued = false;
    const tables = document.querySelectorAll('main table, .main-content table');
    tables.forEach(label);
    if (orgPortal()) tables.forEach(tidyActions);
  };
  const schedule = () => { if (!queued) { queued = true; requestAnimationFrame(run); } };
  const start = () => {
    run();
    new MutationObserver((list) => {
      for (const m of list) {
        if (m.type === 'childList' && [...m.addedNodes].some((n) => n.nodeType === 1)) { schedule(); return; }
      }
    }).observe(document.body, { childList: true, subtree: true });
    document.addEventListener('wusool:language-changed', schedule);
    document.addEventListener('wusool:preferences', schedule);
  };
  if (document.readyState === 'loading') document.addEventListener('DOMContentLoaded', start, { once: true });
  else start();
})();
