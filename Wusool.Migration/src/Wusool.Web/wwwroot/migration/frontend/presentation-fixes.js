'use strict';
(() => {
 function prepare(){
  const path=(window.WusoolPagePath || location.pathname);if(!['/org/html/organization-approved.html','/org/html/subscription-checkout.html'].includes(path))return;
  const title=document.querySelector('main h1');if(!title||title.closest('.page-heading'))return;
  // The shared preference normalizer otherwise selects the enclosing full-page
  // section and flattens every nested Bootstrap row as if it were a heading.
  const heading=document.createElement('section');heading.className='page-heading';title.before(heading);
  const label=heading.previousElementSibling;if(label?.matches('p'))heading.append(label);
  const description=title.nextElementSibling;heading.append(title);if(description?.matches('p'))heading.append(description);
  if(path==='/org/html/subscription-checkout.html'){const style=document.createElement('style');style.textContent='.org-subscription-checkout .registration-progress{min-width:0;max-width:100%;width:100%}.org-subscription-checkout .checkout-hero .row>div{min-width:0}';document.head.append(style);}
 }
 if(document.readyState==='loading')document.addEventListener('DOMContentLoaded',prepare,{once:true});else prepare();
})();
