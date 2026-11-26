(function(root){'use strict';
 const locales=[['ja','日本語'],['en','English'],['ko','한국어'],['zh-Hans','简体中文'],['zh-Hant','繁體中文'],['de','Deutsch'],['fr','Français'],['it','Italiano'],['es','Español']];
 let locale='ja',catalog={},english={},source={},observer,pending=false,changing=false;
 const originals=new WeakMap(),attributeSources=new WeakMap(),missing=new Set();
 const own=(table,key)=>Object.prototype.hasOwnProperty.call(table,key)&&typeof table[key]==='string'?table[key]:'';
 function validate(doc,code){if(!doc||doc.schemaVersion!==1||doc.locale!==code||!doc.messages||Array.isArray(doc.messages)||typeof doc.messages!=='object')throw Error('Invalid language file');for(const [key,value] of Object.entries(doc.messages)){if(typeof value!=='string'||key.length>16384||value.length>32768)throw Error('Invalid translation');const args=s=>(s.match(/\{[a-zA-Z][a-zA-Z0-9_]*\}/g)||[]).sort().join('|');if(value&&args(key)!==args(value))throw Error('Translation placeholders differ: '+key);}return doc.messages;}
 async function load(code){const response=await fetch('/languages/'+code+'.json',{cache:'no-store'});if(!response.ok)throw Error('Language file unavailable');return validate(await response.json(),code);}
 function translate(text){if(typeof text!=='string')return text;const trimmed=text.trim(),prefix=text.slice(0,text.indexOf(trimmed)),suffix=text.slice(text.indexOf(trimmed)+trimmed.length);if(!trimmed)return text;let value=own(catalog,trimmed)||(locale==='ja'?'':own(english,trimmed));if(value)return prefix+value+suffix;
  // Explicit full-string patterns preserve numeric values and avoid changing user text.
  for(const pattern of ['プロファイル {n}','ページ {n}','枠 {n}','受信：{n}回','明るさ（{n}%）','本体のアプリ {n}','ミキサーのアプリ{n}','本体で使用中：プロファイル {n}']){const exp=new RegExp('^'+pattern.replace(/[.*+?^${}()|[\]\\]/g,'\\$&').replace('\\{n\\}','([0-9.]+)')+'$'),match=trimmed.match(exp);if(match){value=own(catalog,pattern)||(locale==='ja'?'':own(english,pattern));if(value)return prefix+value.replace('{n}',match[1])+suffix;}}
  if(Object.prototype.hasOwnProperty.call(source,trimmed))missing.add(trimmed);return text;
 }
 function picker(){return `<label class="language-picker" data-no-i18n><span>🌐</span><select data-ui-language aria-label="Language / 言語" ${changing?'disabled':''}>${locales.map(([code,name])=>`<option value="${code}"${code===locale?' selected':''}>${name}</option>`).join('')}</select><button type="button" data-reload-language title="Reload language files / 翻訳を再読み込み" aria-label="Reload language files / 翻訳を再読み込み">↻</button></label>`;}
 function origin(node,current){const old=originals.get(node);if(old&&old.output===current)return old.source;return current;}
 function walk(node){if(node.nodeType===3){const parent=node.parentElement;if(!parent||parent.closest('script,style,textarea,code,pre,[data-no-i18n],[contenteditable],.draft-preview,.screen-grid,.filename'))return;const current=node.nodeValue,raw=origin(node,current),output=translate(raw);originals.set(node,{source:raw,output});if(current!==output)node.nodeValue=output;return;}
  if(node.nodeType!==1&&node.nodeType!==9)return;
  if(node.nodeType===1){if(node.matches('script,style,textarea,[data-no-i18n],[contenteditable]'))return;
   // A localized option label must never change its submitted/internal value.
   if(node.tagName==='OPTION'&&!node.hasAttribute('value'))node.setAttribute('value',node.value);
   let saved=attributeSources.get(node);if(!saved){saved={};attributeSources.set(node,saved);}for(const name of ['title','placeholder','aria-label','alt','label']){if(!node.hasAttribute(name))continue;const current=node.getAttribute(name),old=saved[name],raw=old&&old.output===current?old.source:current,output=translate(raw);saved[name]={source:raw,output};if(current!==output)node.setAttribute(name,output);}}
  for(const child of Array.from(node.childNodes||[]))walk(child);
 }
 function refresh(){if(!root.document)return;if(observer)observer.disconnect();try{document.documentElement.lang=locale;walk(document.documentElement);document.querySelectorAll('[data-ui-language]').forEach(select=>{select.value=locale;select.disabled=changing;});if(!document.querySelector('[data-ui-language]')&&!document.querySelector('#app')){const bar=document.createElement('div');bar.className='standalone-language';bar.innerHTML=picker();document.body.prepend(bar);}}finally{if(observer)observer.observe(document.documentElement,{childList:true,subtree:true,characterData:true,attributes:true,attributeFilter:['title','placeholder','aria-label','alt','label']});}}
 async function switchLanguage(code,persist=true){if(!locales.some(x=>x[0]===code)||changing)return;changing=true;const previous=locale;refresh();try{const messages=await load(code);if(persist){const key=sessionStorage.getItem('deviceDesk.key');const response=await fetch('/api/language',{method:'POST',headers:{'Content-Type':'application/json','X-DeviceDesk-Key':key||''},body:JSON.stringify({Locale:code})});const result=await response.json();if(!response.ok||!result.ok)throw Error(result.error||'Language preference could not be saved');}locale=code;catalog=messages;missing.clear();}catch(error){locale=previous;if(root.document){let status=document.querySelector('#language-error');if(!status){status=document.createElement('p');status.id='language-error';status.setAttribute('role','status');document.body.appendChild(status);}status.textContent='Language / 言語: '+error.message;}throw error;}finally{changing=false;refresh();if(typeof root.CustomEvent==='function')document.dispatchEvent(new CustomEvent('devicedesk-language-changed'));}}
 async function reload(){const response=await fetch('/languages/manifest.json',{cache:'no-store'});if(!response.ok)throw Error('Language list unavailable');const manifest=await response.json();source=await load('ja');english=await load('en');await switchLanguage(manifest.locale,false);}
 function format(source,args={}){return translate(source).replace(/\{([a-zA-Z][a-zA-Z0-9_]*)\}/g,(token,name)=>Object.prototype.hasOwnProperty.call(args,name)?String(args[name]):token);}
 const api={format,locales,picker,translate,switchLanguage,reload,validate,get locale(){return locale;},get missing(){return Array.from(missing);}};
 root.DeviceDeskI18n=api;if(typeof module==='object'&&module.exports)module.exports=api;
 if(!root.document)return;
 const style=document.createElement('link');style.rel='stylesheet';style.href='/i18n.css';document.head.appendChild(style);
 observer=new MutationObserver(()=>{if(pending)return;pending=true;queueMicrotask(()=>{pending=false;refresh();});});
 // Capture the native input value before the editor's bubbling input handlers can
 // mutate a dirty/status label and trigger a refresh which resets the select.
 // change is also captured for browsers/assistive tools that omit input.
 function languageSelected(event){if(!event.target.matches('[data-ui-language]'))return;const selected=event.target.value;event.stopImmediatePropagation();if(changing||selected===locale)return;switchLanguage(selected).catch(()=>{});}
 document.addEventListener('input',languageSelected,true);
 document.addEventListener('change',languageSelected,true);
 document.addEventListener('click',event=>{if(event.target.closest('[data-reload-language]'))reload().catch(()=>{});});
 const start=()=>{refresh();reload().catch(()=>{});};if(document.readyState==='loading')document.addEventListener('DOMContentLoaded',start,{once:true});else start();
})(typeof globalThis!=='undefined'?globalThis:this);
