'use strict';
const fs=require('node:fs'),path=require('node:path'),vm=require('node:vm'),assert=require('node:assert/strict');
const root=path.resolve(__dirname,'..'),fixture=fs.readFileSync(path.join(__dirname,'localized-panels.cjs'),'utf8').split('let code=')[0],ctx={require,__dirname,console,URLSearchParams};vm.createContext(ctx);vm.runInContext(fixture+';globalThis.fixtureScope=scope;',ctx);const scope=ctx.fixtureScope,calls=[];
const a={Config:{Profile:0,Page:0,Slot:0,Mode:'countdown',Seconds:180,TextColor:'auto'},Enabled:true,Running:true,Remaining:100,Display:'01:40'},b={Config:{Profile:0,Page:0,Slot:1,Mode:'clock',Seconds:300,TextColor:'red'},Enabled:true,Running:false,Display:'12:34'};
// The legacy top-level value points to the last server selection, not the UI selection.
const status={...b,Frames:[a,b]};
scope.fetch=async(route,request)=>{const q=JSON.parse(request.body);calls.push({route,q});assert.equal(route,'/api/native-timer');return {ok:true,status:200,json:async()=>({ok:true,data:status})};};
let code=fs.readFileSync(path.join(root,'Web/app.js'),'utf8');code=code.replace('  boot();',`globalThis.__timerSlots={state,ext,nativeTimerPanel,nativeTimerForm,nativeTimerSaved,extensionAction};render=()=>{};`);vm.runInNewContext(code,scope);const t=scope.__timerSlots;
(async()=>{t.state.device='KB7';t.state.tab='screen';t.ext.nativeTimer=status;t.ext.display.KB7={Profile:0,EndpointId:'fixture',Pages:Array.from({length:3},()=>Array(12).fill(0))};t.ext.display.KB7.Pages[0][0]=t.ext.display.KB7.Pages[0][1]=70;t.ext.page=0;t.ext.slot=0;
assert.equal(t.nativeTimerForm().Mode,'countdown','Frame 1 must not inherit frame 2 clock mode');assert.equal(t.nativeTimerForm().TextColor,'auto');assert(t.nativeTimerPanel().includes('data-native-color'));
await t.extensionAction('timer-select',{dataset:{page:'0',slot:'1'}});assert.equal(t.nativeTimerForm().Mode,'clock');assert.equal(t.nativeTimerForm().TextColor,'red');assert.equal(calls.at(-1).q.Slot,1);assert.equal(calls.at(-1).q.HasTarget,true);
await t.extensionAction('timer-select',{dataset:{page:'0',slot:'0'}});assert.equal(t.nativeTimerForm().Mode,'countdown');t.nativeTimerForm().TextColor='white';await t.extensionAction('timer-save',{});assert.equal(calls.at(-1).q.Mode,'countdown');assert.equal(calls.at(-1).q.TextColor,'white');assert.equal(calls.at(-1).q.Slot,0);assert.equal(b.Config.Mode,'clock');assert.equal(b.Config.TextColor,'red');
await t.extensionAction('timer-off',{});assert.equal(calls.at(-1).q.Slot,0);assert.equal(calls.at(-1).q.HasTarget,true,'Stop is always addressed, never global');
assert.equal(calls.filter(v=>v.route==='/api/display').length,0,'Mode and colour edits do not save an image or layout');
console.log(JSON.stringify({Passed:true,PerFrameDraft:true,NoGlobalModeLeak:true,PerFrameColour:true,AddressedSaveAndStop:true,OtherFrameUnchanged:true,NoImageWrites:true}));
})().catch(e=>{console.error(e);process.exitCode=1;});
