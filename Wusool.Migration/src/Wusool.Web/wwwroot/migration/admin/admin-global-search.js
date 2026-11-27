'use strict';

WusoolUI.enqueue(async () => {
  if (!(await WusoolUI.guard())) return;
  const query = new URLSearchParams(window.location.search).get('q') || '';
  const service = WusoolDataService;
const container = document.querySelector(
  'main.main-content > div.container-fluid'
);  if(!query.trim())WusoolUI.message(document.documentElement.lang==='ar'?'أدخل كلمة بحث؛ لم يُنفّذ بحث بعد.':'Enter a search term; no search has run yet.','info');
  const result=query.trim()?await WusoolHttp.request('/admin/search?q='+encodeURIComponent(query)):{organizations:{items:[],total:0},branches:{items:[],total:0},users:{items:[],total:0},tickets:{items:[],total:0},reviews:{items:[],total:0},subscriptions:{items:[],total:0}};
  const organizations=result.organizations.items,branches=result.branches.items,users=result.users.items,tickets=result.tickets.items,reviews=result.reviews.items,subscriptions=result.subscriptions.items;
  const totals={Organizations:result.organizations.total,Branches:result.branches.total,Users:result.users.total,Tickets:result.tickets.total,Reviews:result.reviews.total,Subscriptions:result.subscriptions.total};
  const groups = [
    ['Organizations', organizations, 'name', './admin-organizations.html'],
    ['Branches', branches, 'name', './admin-branches.html'],
    ['Users', users, 'name', './admin-users.html'],
    ['Tickets', tickets, 'subject', './admin-tickets.html'],
    ['Reviews', reviews, 'title', './admin-reviews.html'],
    ['Subscriptions', subscriptions, 'plan', './admin-subscriptions.html'],
  ];
  if (container) {
    WusoolUI.html(
      container,
      `
        <article class="content-card mb-4">
            <label class="form-label fw-semibold" for="globalSearchBox">
                Search Wusool
            </label>

            <div class="input-group">
                <input
                    class="form-control"
                    id="globalSearchBox"
                    value="${WusoolUI.escape(query)}"
                    placeholder="Search users, organizations, branches, tickets..."
                >

                <button class="btn btn-wusool" id="globalSearchButton">
                    Search
                </button>
            </div>
        </article>

        ${groups
          .map(
            ([label, items, field, href]) => `
            <article class="content-card mb-4">
                <div class="d-flex justify-content-between align-items-center mb-3">
                    <h2 class="h5 fw-bold mb-0">${label}</h2>
                    <span class="badge text-bg-light border">${totals[label]}</span>
                </div>

                ${
                  items.length
                    ? items
                        .slice(0, 8)
                        .map(
                          (item) => `
                            <a class="admin-list-item text-reset text-decoration-none" href="${href}">
                                <span class="item-icon"><i class="bi bi-search"></i></span>

                                <div>
                                    <strong class="d-block">${WusoolUI.escape(item[field] || item.id)}</strong>
                                    <small class="text-secondary">${WusoolUI.escape(item.id)}</small>
                                </div>
                            </a>
                        `,
                        )
                        .join('')
                    : `<p class="text-secondary mb-0">No matches.</p>`
                }
            </article>
        `,
          )
          .join('')}
    `,
    );
    WusoolUI.listen(document.getElementById('globalSearchButton'), 'click', () => {
      const value = document.getElementById('globalSearchBox').value.trim();
      window.location.href = `./admin-global-search.html?q=${encodeURIComponent(value)}`;
    });
    WusoolUI.listen(document.getElementById('globalSearchBox'), 'keydown', (event) => {
      if (event.key === 'Enter') {
        document.getElementById('globalSearchButton').click();
      }
    });
  }
});
