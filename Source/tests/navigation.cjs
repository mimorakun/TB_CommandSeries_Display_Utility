'use strict';
const fs=require('node:fs'),vm=require('node:vm'),assert=require('node:assert/strict'),path=require('node:path');
const web=path.resolve(process.argv[2]||path.join(__dirname,'../Web'));
const calls=[],listeners={};
const app={innerHTML:'',querySelector(){return null;},querySelectorAll(){return [];}};
const scope={console,URLSearchParams,location:{hash:''},sessionStorage:{getItem(){return 'mock-session';}},document:{hidden:false,querySelector(s){return s==='#app'?app:null;},querySelectorAll(){return [];},addEventListener(name,fn){(listeners[name]??=[]).push(fn);}},window:{addEventListener(){}},setInterval(){},setTimeout(){},clearTimeout(){},DeviceDeskKeys:require(path.join(web,'key-editor.js')),DeviceDeskTemplateIcons:require(path.join(web,'template-icons.js')),DeviceDeskImageBackground:require(path.join(web,'image-background.js')),fetch:async(route,request)=>{const q=JSON.parse(request.body);calls.push({route,q});assert(['read','read-keys','status',undefined].includes(q.Action),'Navigation attempted a write: '+route);let data;
if(route==='/api/module-display')data={Displays:{}};
else if(route==='/api/info-feeds')data={Feeds:{},StockSymbols:{}};
else if(route==='/api/calendar-display')data={Config:{Auto:false},Events:[]};
else if(route==='/api/calendar-connections')data={Providers:[]};
else if(route==='/api/weather')data={Config:{Auto:false},Presets:[]};
else if(route==='/api/inventory')data={Endpoints:['KB7','KP7','MC7','Stealth Pro II'].map(Device=>({Device,ProductId:Device==='MC7'?'502E':'5038'}))};
else if(route==='/api/schema')data=[{key:'750',label:'ANC',min:0,max:1,choices:['off','on']}];
else if(route==='/api/integration-templates')data=[];
else if(route==='/api/display')data={Success:true,Device:q.Device,Connection:'usb',Profile:q.Profile,ActiveProfile:0,Pages:Array.from({length:3},()=>Array(q.Device==='KB7'?12:4).fill(254)),Raw:'display',KeysRaw:'keys'};
else if(route==='/api/icon-actions')data={Active:false,Bindings:[]};
else if(route==='/api/telemetry')data={Active:false};
else if(route==='/api/keyboard')data={Success:true,Device:q.Device,Raw:'keyboard',Brightness:50,Speed:3,Colors:Array(101).fill(0xffffff)};
else if(route==='/api/keypad-live')data={Active:false};
else if(route==='/api/physical-keys')data={Success:true,Device:q.Device,Layer:q.Layer,Profile:q.Profile,Raw:'physical',Keys:[],Choices:[]};
else if(route==='/api/advanced-keyboard')data={Success:true,Device:q.Device,Profile:q.Profile,RapidRaw:'rapid',ModesRaw:'modes',SocdRaw:'socd',SocdEnabled:false,Rapid:{EndAtActuation:true,ActuationTenths:12,DownTenths:4,UpstrokeEnabled:true,UpTenths:4},Keys:[{KeyId:47,Label:'W',Mode:0},{KeyId:69,Label:'S',Mode:0}]};
else if(route==='/api/analog')data={Success:true,Raw:'analog',TenthsMm:12};
else if(route==='/api/map')data={Svg:'<svg/>',Regions:1};
else if(route==='/api/mouse')data={Success:true,Connection:'wireless',Dpi:[800,1600,3200,6400,12800],Enabled:[true,true,true,true,true],StageColors:Array(5).fill(0xffffff),Extra:{},ExtraRaw:{},SensorRaw:'sensor',LightingRaw:'lighting'};
else if(route==='/api/headset')data={Success:true,State:{'750':1,'760':50,'620':20}};
else if(route==='/api/audio')data=[{id:'speaker',flow:0,volume:50,muted:false}];
else if(route==='/api/metrics')data={Running:false};
else if(route==='/api/mixer')data={Active:false,Audio:{Master:{Name:'Master',Volume:50},Apps:[]}};
else throw Error('Unexpected route '+route);
return {status:200,ok:true,json:async()=>({ok:true,data})};}};
let code=fs.readFileSync(path.join(web,'app.js'),'utf8').replace('  boot();','  render=()=>{};globalThis.testApi={boot,handleAction,state,ext,integratedTabs,readCurrent,navigateCurrent};');
vm.runInNewContext(code,scope);
(async()=>{const t=scope.testApi;await t.boot();assert.equal(t.state.message,null);assert.equal(t.state.schema.length,1);let pages=0;
for(const device of ['KB7','KP7','MC7','Stealth Pro II']){
 await t.handleAction('device',{dataset:{device}});assert.equal(t.state.device,device);assert.equal(t.state.message?.kind==='error',false,t.state.message?.text);
 for(const [tab] of t.integratedTabs(device)){
  await t.handleAction('tab',{dataset:{tab}});assert.equal(t.state.tab,tab);assert.notEqual(t.state.message?.kind,'error',device+'/'+tab+': '+t.state.message?.text);pages++;
 }
}
// Header read must route headset and live KP7 pages correctly, without map reads.
await t.handleAction('device',{dataset:{device:'Stealth Pro II'}});await t.handleAction('read',{});assert.equal(calls.at(-1).route,'/api/headset');
await t.handleAction('device',{dataset:{device:'KP7'}});await t.handleAction('read',{});assert.equal(calls.at(-1).route,'/api/keypad-live');
await t.handleAction('tab',{dataset:{tab:'actuation'}});assert.equal(t.ext.analog.KP7.TenthsMm,12);
// Navigation does not overwrite unsubmitted settings; explicit refresh still does.
await t.handleAction('device',{dataset:{device:'MC7'}});await t.handleAction('tab',{dataset:{tab:'sensor'}});t.state.drafts.MC7.Dpi[0]=1200;
await t.handleAction('tab',{dataset:{tab:'polling'}});await t.handleAction('tab',{dataset:{tab:'map'}});assert.equal(t.state.drafts.MC7.Dpi[0],1200);
await t.handleAction('read',{});assert.equal(t.state.drafts.MC7.Dpi[0],800);
let prior=t.state.tab;await t.handleAction('tab',{dataset:{tab:'actuation'}});assert.equal(t.state.tab,prior);
prior=t.state.device;await t.handleAction('device',{dataset:{device:'Unknown'}});assert.equal(t.state.device,prior);
assert(!calls.some(c=>c.route==='/api/keyboard'&&c.q.Device==='Stealth Pro II'));
assert(!calls.some(c=>c.route==='/api/display'&&!['KB7','MC7'].includes(c.q.Device)));
console.log(JSON.stringify({Passed:true,Devices:4,Pages:pages,ReadOnlyMockRequests:calls.length,UnsavedDraftPreserved:true,ExplicitRefreshVerified:true,HardwareWrites:0}));
})().catch(e=>{console.error(e);process.exitCode=1;});
