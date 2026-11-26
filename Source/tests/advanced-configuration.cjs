'use strict';
const fs=require('node:fs'),vm=require('node:vm'),assert=require('node:assert/strict'),path=require('node:path');
const web=path.resolve(process.argv[2]||path.join(__dirname,'../Web'));
const calls=[],listeners={};
const app={innerHTML:'',querySelector(){return null;},querySelectorAll(){return [];}};
const scope={console,URLSearchParams,location:{hash:''},sessionStorage:{getItem(){return 'mock-session';}},document:{hidden:false,querySelector(s){return s==='#app'?app:null;},querySelectorAll(){return [];},addEventListener(name,fn){(listeners[name]??=[]).push(fn);}},window:{addEventListener(){}},setInterval(){},setTimeout(){},clearTimeout(){},DeviceDeskKeys:require(path.join(web,'key-editor.js')),DeviceDeskTemplateIcons:require(path.join(web,'template-icons.js')),DeviceDeskImageBackground:require(path.join(web,'image-background.js')),fetch:async(route,request)=>{const q=JSON.parse(request.body);calls.push({route,q});assert(['read','read-keys','status',undefined].includes(q.Action),'Navigation attempted a write: '+route);let data;
if(route==='/api/inventory')data={Endpoints:['KB7','KP7','MC7','Stealth Pro II'].map(Device=>({Device,ProductId:Device==='MC7'?'502E':'5038'}))};
else if(route==='/api/schema')data=[{key:'750',label:'ANC',min:0,max:1,choices:['off','on']}];
else if(route==='/api/integration-templates')data=[];
else if(route==='/api/display')data={Success:true,Device:q.Device,Connection:'usb',Profile:q.Profile,ActiveProfile:0,Pages:Array.from({length:3},()=>Array(q.Device==='KB7'?12:4).fill(254)),Raw:'display',KeysRaw:'keys'};
else if(route==='/api/icon-actions')data={Active:false,Bindings:[]};
else if(route==='/api/telemetry')data={Active:false};
else if(route==='/api/keyboard')data={Success:true,Device:q.Device,Raw:'keyboard',Brightness:50,Speed:3,Colors:Array(101).fill(0xffffff)};
else if(route==='/api/keypad-live')data={Active:false};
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

const fallbackFetch=scope.fetch;
let fixture={Success:true,Device:'KB7',Profile:0,EndpointId:'mock-endpoint',RapidRaw:'rapid-0',ModesRaw:'modes-0',SocdRaw:'socd-0',Written:false,SocdEnabled:false,Rapid:{EndAtActuation:true,ActuationTenths:12,DownTenths:4,UpstrokeEnabled:true,UpTenths:4},Keys:[{KeyId:68,Label:'A',Mode:0},{KeyId:70,Label:'D',Mode:0},{KeyId:47,Label:'W',Mode:0},{KeyId:69,Label:'S',Mode:0}]};
let writes=0;
scope.fetch=async(route,request)=>{
 if(route!=='/api/advanced-keyboard')return fallbackFetch(route,request);
 const q=JSON.parse(request.body);calls.push({route,q});fixture=JSON.parse(JSON.stringify(fixture));fixture.Written=q.Action!=='read';fixture.Profile=q.Profile;fixture.Device=q.Device;
 if(q.Action!=='read'){
  writes++;assert.equal(q.EndpointId,'mock-endpoint');
  if(q.Action==='socd-pair'){assert.equal(q.SocdBaseline,fixture.SocdRaw);fixture.SocdRaw='socd-'+writes;for(const k of fixture.Keys)if(k.KeyId===q.KeyId||k.KeyId===q.SecondKeyId){k.PartnerKeyId=k.KeyId===q.KeyId?q.SecondKeyId:q.KeyId;k.PartnerLabel=fixture.Keys.find(x=>x.KeyId===k.PartnerKeyId).Label;}}
  else if(q.Action==='socd-enable'){fixture.SocdEnabled=q.Enabled;fixture.SocdRaw='socd-'+writes;}
  else if(q.Action==='set-key'){assert.equal(q.ModesBaseline,fixture.ModesRaw);fixture.Keys.find(k=>k.KeyId===q.KeyId).Mode=q.Enabled?1:0;fixture.ModesRaw='modes-'+writes;}
  else if(q.Action==='restore'){assert.equal(q.RestoreKind,'modes');fixture.ModesRaw=q.RestoreRaw;fixture.Keys.find(k=>k.KeyId===47).Mode=0;}
  else if(q.Action==='save-rapid'){assert.equal(q.RapidBaseline,fixture.RapidRaw);fixture.Rapid={...q};fixture.RapidRaw='rapid-'+writes;}
  else throw Error('Unexpected advanced action '+q.Action);
 }
 return {status:200,ok:true,json:async()=>({ok:true,data:fixture})};
};
let code=fs.readFileSync(path.join(web,'app.js'),'utf8').replace('  boot();','  render=()=>{};globalThis.testApi={boot,handleAction,state,ext,changed};');
vm.runInNewContext(code,scope);
(async()=>{
 const t=scope.testApi;await t.boot();await t.handleAction('tab',{dataset:{tab:'socd'}});assert.equal(writes,0);
 await t.handleAction('advanced-preset',{dataset:{preset:'A|D'}});assert.equal(writes,0);assert.equal(t.ext.advancedDraft.KB7.PairA,68);assert.equal(t.ext.advancedDraft.KB7.PairB,70);
 await t.handleAction('advanced-pair',{dataset:{}});assert.equal(t.ext.advanced.KB7.SocdEnabled,false);assert.equal(t.ext.advanced.KB7.Keys.find(k=>k.KeyId===68).PartnerKeyId,70);assert.equal(writes,1);
 assert.equal(calls.at(-1).q.Enabled,undefined);
 await t.handleAction('tab',{dataset:{tab:'rapid'}});t.ext.advancedDraft.KB7.Rapid.DownTenths=3;t.ext.advancedDraft.KB7.KeyId=47;
 await t.handleAction('advanced-key-on',{dataset:{}});assert.equal(t.ext.advanced.KB7.Keys.find(k=>k.KeyId===47).Mode,1);assert.equal(t.ext.advancedDraft.KB7.Rapid.DownTenths,3);assert.equal(calls.at(-1).q.Profile,0);
 await t.handleAction('advanced-undo',{dataset:{}});assert.equal(t.ext.advanced.KB7.Keys.find(k=>k.KeyId===47).Mode,0);assert.equal(t.ext.advancedUndo.KB7,undefined);
 await t.handleAction('advanced-save-rapid',{dataset:{}});assert.equal(calls.at(-1).q.DownTenths,3);assert.equal(t.ext.advanced.KB7.Keys.filter(k=>k.Mode===1).length,0);
 const previousWrites=writes;t.changed({target:{value:'4',hasAttribute:s=>s==='data-profile',dataset:{}}});assert.equal(t.state.profiles.KB7,4);assert.equal(t.ext.advanced.KB7,undefined);assert.equal(t.ext.advancedDraft.KB7,undefined);assert.equal(t.ext.advancedUndo.KB7,undefined);assert.equal(writes,previousWrites);
 await t.handleAction('advanced-read',{dataset:{}});assert.equal(calls.at(-1).q.Profile,4);assert.equal(writes,previousWrites);
 console.log(JSON.stringify({Passed:true,HardwareWrites:0,MockWrites:writes,PairDoesNotEnableSocd:true,RapidChangesOneKey:true,UnsavedSensitivityPreserved:true,UndoVerified:true,ProfileChangeClearsStaleState:true}));
})().catch(e=>{console.error(e);process.exitCode=1;});
