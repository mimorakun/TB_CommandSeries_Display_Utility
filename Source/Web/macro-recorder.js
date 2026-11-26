(function(root){
 'use strict';
 function key(e){
  if(e.isComposing||['Dead','Process','Unidentified'].includes(e.key))return null;
  const mods={Control:'Ctrl',Shift:'Shift',Alt:'Alt',Meta:'Win'};
  if(mods[e.key])return mods[e.key];
  if((e.code||'').startsWith('Numpad'))return null;
  return root.DeviceDeskKeys?.parse(root.DeviceDeskKeys.fromEvent({...e,ctrlKey:false,shiftKey:false,altKey:false,metaKey:false})||'').known?
   root.DeviceDeskKeys.fromEvent({...e,ctrlKey:false,shiftKey:false,altKey:false,metaKey:false}):null;
 }
 class Recording {
  constructor(){this.lines=[];this.held=new Set();this.last=null;this.duration=0;this.stopped=false;}
  stop(time){if(!this.stopped){if(this.held.size&&this.last!=null&&Number.isFinite(time)){let gap=Math.min(29000-this.duration,Math.max(0,Math.round(time-this.last)));while(gap>0&&this.lines.length<32-this.held.size){const ms=Math.min(5000,gap);this.lines.push('WAIT '+ms);this.duration+=ms;gap-=ms;}}for(const k of [...this.held].reverse())this.lines.push('KEYUP '+k);this.held.clear();this.stopped=true;}return this.lines.join('\n');}
  add(k,down,time){
   if(this.stopped||!k||down&&this.held.has(k)||!down&&!this.held.has(k))return false;
   const gap=this.last==null?0:Math.max(0,Math.round(time-this.last));
   const waits=[];for(let left=gap;left>0;left-=5000)waits.push('WAIT '+Math.min(5000,left));
   const nextHeld=this.held.size+(down?1:-1);
   if(this.lines.length+waits.length+1+nextHeld>32||this.duration+gap>29000){this.stop(time);return false;}
   this.lines.push(...waits,(down?'KEYDOWN ':'KEYUP ')+k);if(down)this.held.add(k);else this.held.delete(k);
   this.duration+=gap;this.last=time;return true;
  }
 }
 function open(onUse){
  if(document.querySelector('[data-macro-dialog]'))return;
  const t=s=>root.DeviceDeskI18n?.translate(s)||s;
  const box=document.createElement('dialog');box.dataset.macroDialog='';box.className='macro-record-dialog';
  const el=(tag,text)=>{const n=document.createElement(tag);if(text)n.textContent=t(text);return n;};
  box.append(el('h2','キー入力からマクロを作成'));
  box.append(el('p','この記録欄を選んでいる間だけ記録します。別のアプリへ移動すると停止します。Escは停止用です。Windowsやブラウザーの予約キー、IME入力は記録できない場合があります。'));
  const pad=el('div','記録開始を押して、この欄でキーを入力してください。');pad.tabIndex=0;pad.setAttribute('role','textbox');pad.setAttribute('aria-label',t('マクロ記録欄'));pad.className='macro-record-pad';box.append(pad);
  const status=el('p','未記録');status.setAttribute('role','status');box.append(status);
  const preview=el('textarea');preview.rows=9;preview.maxLength=4096;preview.setAttribute('aria-label',t('記録した手順を編集'));box.append(preview);
  box.append(el('p','KEYDOWN Aで押す、KEYUP Aで離します。WAIT 100で0.1秒待ちます。最大32行・30秒。取り込んだ後に動作を保存してください。'));
  const bar=el('div');bar.className='monitor-buttons';box.append(bar);
  const start=el('button','記録開始'),stop=el('button','記録停止'),use=el('button','この記録を使う'),close=el('button','閉じる');bar.append(start,stop,use,close);stop.disabled=true;use.disabled=true;
  let recording=null,timer=null,disposed=false;const previous=document.activeElement;
  function finish(){if(!recording||recording.stopped)return;preview.value=recording.stop(performance.now());clearTimeout(timer);timer=null;stop.disabled=true;start.disabled=false;preview.disabled=false;use.disabled=!preview.value.trim();status.textContent=t('記録を停止しました。手順を確認・編集してください。');}
  function cleanup(){if(disposed)return;disposed=true;clearTimeout(timer);window.removeEventListener('blur',finish);document.removeEventListener('visibilitychange',visibility);box.remove();previous?.focus?.();}
  function visibility(){if(document.hidden)finish();}
  start.onclick=()=>{recording=new Recording();preview.value='';preview.disabled=true;start.disabled=true;stop.disabled=false;use.disabled=true;status.textContent=t('記録中：Escまたは記録停止で終了');pad.focus();timer=setTimeout(finish,29000);};
  stop.onclick=finish;pad.onblur=finish;window.addEventListener('blur',finish);document.addEventListener('visibilitychange',visibility);
  function event(e,down){if(!recording||recording.stopped)return;e.preventDefault();e.stopImmediatePropagation();if(e.key==='Escape'){finish();return;}if(e.repeat)return;
   // KeyboardEvent properties are prototype accessors; copy explicitly rather than spreading the event.
   const k=key({key:e.key,code:e.code,isComposing:e.isComposing});
   if(!k){finish();status.textContent=t('未対応のキーのため停止しました。必要な手順は手動で追加してください。');return;}
   recording.add(k,down,performance.now());preview.value=recording.lines.join('\n');if(recording.stopped){clearTimeout(timer);stop.disabled=true;start.disabled=false;preview.disabled=false;use.disabled=!preview.value.trim();status.textContent=t('記録の上限に達しました。手順を確認してください。');}
  }
  pad.addEventListener('keydown',e=>event(e,true),true);pad.addEventListener('keyup',e=>event(e,false),true);
  preview.oninput=()=>use.disabled=!preview.value.trim();use.onclick=()=>{finish();const text=preview.value.trim();if(text){onUse(text);box.close();cleanup();}};
  close.onclick=()=>{finish();box.close();cleanup();};box.addEventListener('cancel',e=>{if(recording&&!recording.stopped){e.preventDefault();finish();}});box.addEventListener('close',cleanup);
  document.body.append(box);box.showModal();start.focus();
 }
 const api={Recording,key,open};if(typeof module==='object'&&module.exports)module.exports=api;else root.DeviceDeskMacroRecorder=api;
})(typeof globalThis!=='undefined'?globalThis:this);
