'use strict';
// Unsupported privileged/provider operations must not execute original local success handlers.
for(const element of document.querySelectorAll('main button,main input,main textarea,main select')){element.disabled=true;element.title=document.documentElement.lang==='ar'?'غير متاح دون عقد أو مزود معتمد':'Unavailable until an approved contract or provider exists';}
