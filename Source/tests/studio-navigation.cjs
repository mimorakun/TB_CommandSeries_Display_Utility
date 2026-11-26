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
else if(route==='/api/analog')data={Success:true,Raw:'analog',TenthsMm:12};
else if(route==='/api/map')data={Svg:'<svg/>',Regions:1};
else if(route==='/api/mouse')data={Success:true,Connection:'wireless',Dpi:[800,1600,3200,6400,12800],Enabled:[true,true,true,true,true],StageColors:Array(5).fill(0xffffff),Extra:{},ExtraRaw:{},SensorRaw:'sensor',LightingRaw:'lighting'};
else if(route==='/api/headset')data={Success:true,State:{'750':1,'760':50,'620':20}};
else if(route==='/api/audio')data=[{id:'speaker',flow:0,volume:50,muted:false}];
else if(route==='/api/metrics')data={Running:false};
else if(route==='/api/mixer')data={Active:false,Audio:{Master:{Name:'Master',Volume:50},Apps:[]}};
else throw Error('Unexpected route '+route);
return {status:200,ok:true,json:async()=>({ok:true,data})};}};

const code=fs.readFileSync(path.join(web,'app.js'),'utf8').replace('  boot();','  globalThis.testApi={state,studioPanel,integratedTabs,navigateCurrent,readCurrent};');vm.runInNewContext(code,scope);
(async()=>{const t=scope.testApi;
for(const [device,route,size] of [['KB7','/kb7-background.html','480 × 800'],['MC7','/mouse-display-studio.html','220 × 76']]){
 t.state.device=device;t.state.tab='studio';await t.navigateCurrent();await t.readCurrent();const html=t.studioPanel();assert(html.includes('href="'+route+'"'));assert(html.includes(size));assert(html.includes('本体へ背景を転送（全プロファイル共通）'));assert(html.includes('背景は全プロファイル共通です。'));assert(html.includes('現在の背景設定を読む'));assert(html.includes('加工した画像は、この画面で背景画像として選んで本体へ転送できます。'));assert(html.includes('rel="noopener"'));assert(!html.includes('#key='));assert(t.integratedTabs(device).some(([id])=>id==='studio'));
}
for(const device of ['KP7','Stealth Pro II'])assert(!t.integratedTabs(device).some(([id])=>id==='studio'));
assert.equal(calls.length,0);console.log(JSON.stringify({Passed:true,Studios:2,DeviceApiRequests:0,HardwareWrites:0,NativeTransferControlsClearlyLabeled:true,StudioNavigationDoesNotTransfer:true}));})().catch(e=>{console.error(e);process.exitCode=1;});
