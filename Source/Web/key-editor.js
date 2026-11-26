(function(root){
  'use strict';
  const groups=[
    {name:'英字',keys:Array.from({length:26},(_,i)=>String.fromCharCode(65+i))},
    {name:'数字',keys:Array.from({length:10},(_,i)=>String(i))},
    {name:'ファンクション',keys:Array.from({length:24},(_,i)=>'F'+(i+1))},
    {name:'編集・移動',keys:['Enter','Esc','Tab','Space','Backspace','Delete','Insert','Home','End','PageUp','PageDown','Left','Up','Right','Down','PrintScreen','ScrollLock','Pause']},
    {name:'メディア',keys:['VolumeUp','VolumeDown','Mute','PlayPause','NextTrack','PreviousTrack']}
  ];
  const keys=groups.flatMap(g=>g.keys),modifiers=['Ctrl','Shift','Alt','Win'];
  function canonical(value){return keys.find(k=>k.toUpperCase()===String(value||'').toUpperCase())||null;}
  function parse(value){const parts=String(value||'').split('+').map(x=>x.trim()),key=canonical(parts.pop());return {key:key||'S',modifiers:modifiers.filter(m=>parts.some(p=>p.toUpperCase()===m.toUpperCase())),known:!!key};}
  function compose(selected,key){key=canonical(key);if(!key)throw new Error('一覧からキーを選んでください。');return modifiers.filter(m=>selected.includes(m)).concat(key).join('+');}
  function fromEvent(e){
    if((e.code||'').startsWith('Numpad')||e.isComposing||e.repeat||['Dead','Process','Unidentified'].includes(e.key))return null;
    const map={Escape:'Esc',' ':'Space',ArrowLeft:'Left',ArrowRight:'Right',ArrowUp:'Up',ArrowDown:'Down',AudioVolumeUp:'VolumeUp',AudioVolumeDown:'VolumeDown',AudioVolumeMute:'Mute',MediaPlayPause:'PlayPause',MediaTrackNext:'NextTrack',MediaTrackPrevious:'PreviousTrack'};
    let key=map[e.key]||e.key;
    if(/^Key[A-Z]$/.test(e.code||''))key=e.code.slice(3);
    else if(/^Digit[0-9]$/.test(e.code||''))key=e.code.slice(5);
    key=canonical(key);if(!key)return null;
    return compose(modifiers.filter((m,i)=>[e.ctrlKey,e.shiftKey,e.altKey,e.metaKey][i]),key);
  }
  const api={groups,keys,modifiers,canonical,parse,compose,fromEvent};
  if(typeof module==='object'&&module.exports)module.exports=api;else root.DeviceDeskKeys=api;
})(typeof globalThis!=='undefined'?globalThis:this);
