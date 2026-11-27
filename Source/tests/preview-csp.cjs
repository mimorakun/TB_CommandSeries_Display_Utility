'use strict';
const fs=require('node:fs'),assert=require('node:assert/strict'),preview=require('../Web/display-preview.js');
const css=fs.readFileSync(require.resolve('../Web/app.css'),'utf8');
function style(selector){const start=css.lastIndexOf(selector+'{');assert(start>=0,selector);return Object.fromEntries(css.slice(start+selector.length+1,css.indexOf('}',start)).split(';').filter(Boolean).map(v=>v.split(':')));}
function close(a,b){assert(Math.abs(parseFloat(a)-b)<1e-7,`${a} != ${b}`);}
for(const device of ['KB7','MC7']){
 const g=preview.geometry(device),kind=device.toLowerCase(),state={Device:device,Pages:[Array(g.slots.length).fill(254)]},html=preview.render(state,{selected:0});
 assert(!/\sstyle=/.test(html),'No inline style dependencies may be reintroduced');
 g.slots.forEach((box,i)=>{const rule=style(`.${kind}-display .device-slot-hit[data-slot="${i}"]`);close(rule.left,box.x/g.width*100);close(rule.top,box.y/g.height*100);close(rule.width,box.width/g.width*100);close(rule.height,box.height/g.height*100);});
 const aspect=style(`.hardware-display.${kind}-display`);assert.equal(aspect['aspect-ratio'],g.width+'/'+g.height);
}
for(const page of [[69,-1,-1,254],[254,69,-1,-1]]){
 const state={Device:'MC7',Pages:[page]},items=preview.slots(state,0),merged=items.find(v=>v.span===3),html=preview.render(state);
 assert(merged);assert.equal(items.length,2);assert(html.includes('data-span="3"'));assert(!html.includes(`data-slot="${merged.index+1}"`));
 close(style('.mc7-display .device-slot-hit[data-span="3"]').width,merged.width/284*100);
}
const server=fs.readFileSync(require.resolve('../BrowserServer.cs'),'utf8');
assert(server.includes("script-src 'self'; style-src 'self';"),'The main editor security policy stays strict');
console.log(JSON.stringify({Passed:true,StrictCspCompatible:true,InlineStylesRequired:false,AllKb7AndMc7HitRectanglesMatchArtwork:true,MergedMouseWidgetPreserved:true,SecurityPolicyWeakened:false,HardwareWrites:0}));
