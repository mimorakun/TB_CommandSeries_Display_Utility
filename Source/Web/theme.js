(function(root){'use strict';
 const doc=root.document;if(!doc)return;
 let current=doc.documentElement.getAttribute('data-ui-theme')==='dark'?'dark':'light',saving=false,channel;
 const labels=['表示モード','ライト','ダーク','表示モードを保存できませんでした。'];
 const tr=s=>root.DeviceDeskI18n?.translate(s)||s;
 const valid=s=>s==='light'||s==='dark';
 function apply(value){current=value;doc.documentElement.setAttribute('data-ui-theme',value);doc.documentElement.style.colorScheme=value;refresh();}
 function picker(){return `<label class="theme-picker"><span data-theme-label>${tr(labels[0])}</span><select data-ui-theme-picker aria-label="${tr(labels[0])}" ${saving?'disabled':''}><option value="light" ${current==='light'?'selected':''}>${tr(labels[1])}</option><option value="dark" ${current==='dark'?'selected':''}>${tr(labels[2])}</option></select></label>`;}
 function refresh(){for(const select of doc.querySelectorAll('[data-ui-theme-picker]')){select.value=current;select.disabled=saving;select.setAttribute('aria-label',tr(labels[0]));for(const option of select.options)option.textContent=tr(option.value==='dark'?labels[2]:labels[1]);}for(const label of doc.querySelectorAll('[data-theme-label]'))label.textContent=tr(labels[0]);}
 function error(message){let el=doc.querySelector('#theme-error');if(!el){el=doc.createElement('p');el.id='theme-error';el.setAttribute('role','status');doc.body.appendChild(el);}el.textContent=message;}
 async function change(value){if(saving||!valid(value)||value===current)return;const previous=current;saving=true;apply(value);doc.querySelector('#theme-error')?.remove();try{
  const response=await root.fetch('/api/theme',{method:'POST',headers:{'Content-Type':'application/json','X-DeviceDesk-Key':root.sessionStorage.getItem('deviceDesk.key')||''},body:JSON.stringify({Theme:value})});const result=await response.json();if(!response.ok||!result.ok)throw Error('Preference rejected');channel?.postMessage({Theme:value});
 }catch(_){apply(previous);error(tr(labels[3]));}finally{saving=false;refresh();}}
 try{if(typeof root.BroadcastChannel==='function'){channel=new root.BroadcastChannel('DeviceDeskAppearance');channel.onmessage=e=>{if(!saving&&valid(e.data?.Theme))apply(e.data.Theme);};}}catch(_){}
 root.DeviceDeskTheme={picker,change,refresh,get current(){return current;},get saving(){return saving;}};
 doc.addEventListener('change',e=>{if(e.target.matches('[data-ui-theme-picker]')){e.stopImmediatePropagation();change(e.target.value);}},true);
 doc.addEventListener('devicedesk-language-changed',refresh);
 function mount(){apply(current);if(!doc.querySelector('#app')&&!doc.querySelector('[data-ui-theme-picker]')){let bar=doc.querySelector('.standalone-language');if(!bar){bar=doc.createElement('div');bar.className='standalone-theme';doc.body.prepend(bar);}const control=doc.createElement('div');control.innerHTML=picker();bar.appendChild(control);}refresh();}
 if(doc.readyState==='loading')doc.addEventListener('DOMContentLoaded',mount,{once:true});else mount();
})(typeof globalThis!=='undefined'?globalThis:this);
