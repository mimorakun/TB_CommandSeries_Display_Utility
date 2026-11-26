'use strict';
const fs=require('node:fs'),vm=require('node:vm'),assert=require('node:assert/strict'),path=require('node:path');
const web=path.resolve(path.join(__dirname,'../Web'));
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

const originalFetch=scope.fetch;let record={Success:true,Device:'KB7',EndpointId:'mock-endpoint',Profile:0,ActiveProfile:0,Raw:'original',Brightness:0,Mode:7,Speed:6,Colors:Array(101).fill(0xffffff)},writes=[];
scope.fetch=async(route,request)=>{const q=JSON.parse(request.body);if(route!=='/api/keyboard')return originalFetch(route,request);calls.push({route,q});if(q.Action==='read')record={...record,Profile:q.Profile};else{writes.push(q);assert.equal(q.Baseline,record.Raw);record={...record,Raw:'saved-'+writes.length,Written:q.Action!=='refresh-lighting',LightingReloaded:!!q.ReloadActiveLighting};if(q.Action==='write')record={...record,Brightness:q.Brightness,Mode:q.Mode||record.Mode};delete record.LightingWarning;}return {ok:true,status:200,json:async()=>({ok:true,data:JSON.parse(JSON.stringify(record))})};};
let code=fs.readFileSync(path.join(web,'app.js'),'utf8').replace('  boot();','  render=()=>{};globalThis.testApi={boot,handleAction,state,ext,keyboardLightingNotice,keyboardLightOn,keyboardLightingMessage,extensionAction,renderKeyboard,renderStorage,supportPanel,studioPanel,renderExtension,keyModeBar,keyColorPanel,footerText,snapshotCaption,pageDescription,integratedNav,integratedTabs,screenTile,imagePanel,actionPanel,backgroundPanel,mixerView,monitorPanel,calendarPanel,calendarDraft:()=>calendarDraft,resetCalendarDraft:()=>calendarDraft=null,refreshWeatherPreviewAppearance,weatherWind,weatherForecast,weatherPanel,weatherDraft:()=>weatherDraft,captureWeatherForm,setRender:fn=>render=fn,resetWeatherDraft:()=>weatherDraft=null,mixerLog,templateControls,standardControls,ownImageControls};');vm.runInNewContext(code,scope);
function buildPanels(){const html=[];const t=scope.testApi;
t.ext.integrationTemplates=[{Id:'windows-calculator',App:'電卓',Group:'Windows・便利ツール',Name:'電卓を開く',Kind:'program',Note:'Example application'}];t.ext.integrationId='windows-calculator';t.ext.integrationApp='電卓';t.ext.integrationGroup='Windows・便利ツール';
function add(name,content){html.push({name,html:content});}
for(const device of ['KB7','MC7']){t.state.device=device;t.state.profiles[device]=0;for(const imageSource of ['template','keys','file','builtin']){t.ext.imageSource=imageSource;add(device+' image '+imageSource,t.imagePanel());}for(const kind of ['none','key','hotkey','macro','program','text','reaction','api']){t.ext.actionKind=kind;t.ext.actionKeys=kind==='key'?'PrintScreen':'Ctrl+Shift+S';add(device+' action '+kind,t.actionPanel());}for(const mode of ['fill','original','remove']){t.ext.iconBackgroundMode=mode;add(device+' background '+mode,t.backgroundPanel());}}
t.state.device='KB7';t.ext.measuring=true;t.ext.monitor.KB7={Active:true,LastSent:'2026-11-23T00:00:00Z'};add('monitor active',t.monitorPanel());for(const operation of ['obs-scene','obs-mute']){t.ext.actionKind='api';t.ext.actionText=operation;add('api argument '+operation,t.actionPanel());}t.ext.mixer=null;add('mixer unloaded',t.mixerView());for(const active of [false,true])for(const applying of [false,true]){t.ext.mixer={Active:active,Applying:applying,Touches:2,Applied:1,LastTouch:'アプリ1：ミュート',LastIgnored:'アプリ3は対象外のため変更しません。',LastAction:'12:34:56 全体へ反映',Audio:{Master:{Name:'System Master',Volume:50,Muted:true},Apps:[{Id:'app1',Name:'TestApp',Volume:70,Muted:true,Active:true},{Id:'app2',Name:'IdleApp',Volume:20,Muted:false,Active:false}]}};t.ext.mixerApps=['app1','app2','stopped','','',''];add('mixer '+active+' '+applying,t.mixerView());}

t.ext.mixer.NamesSynced=true;add('mixer names sent',t.mixerView());t.ext.mixer.NamesSynced=false;t.ext.mixer.NameError='本体のアプリ名を更新できません。ミキサーを停止して開始し直してください。';add('mixer names error',t.mixerView());

for(const device of ['KB7','KP7','MC7','Stealth Pro II']){t.state.device=device;t.state.tab='support';add(device+' support',t.supportPanel());t.state.files[device]=[];t.state.tab='storage';add(device+' storage',t.renderStorage());}
for(const device of ['KB7','MC7']){t.state.device=device;t.state.tab='studio';add(device+' studio',t.studioPanel());}
t.state.device='KB7';t.state.tab='lighting';t.state.snapshots.KB7={Success:true,Mode:7,Brightness:10,Speed:10,Raw:'test',ActiveProfile:0};t.state.drafts.KB7={Mode:0,Brightness:10,Speed:10,Color:0xffffff};add('KB7 lighting ready',t.renderKeyboard());t.state.snapshots.KB7=null;add('KB7 lighting unread',t.renderKeyboard());t.state.snapshots.KB7={Success:true,Mode:7,Brightness:10,Speed:10,Raw:'test',ActiveProfile:0};
t.ext.maps['KB7-US']={Svg:'<svg/>',Regions:85,Source:'このPCにインストールされたSwarm II'};
t.state.tab='keycolor';add('key heading',t.keyModeBar());add('key color panel',t.keyColorPanel());t.state.tab='map';add('product image',t.renderExtension());
t.ext.weather={Config:{Auto:false},Presets:[{Name:'Tokyo',Latitude:35.68,Longitude:139.69}]};t.resetWeatherDraft();t.state.device='KB7';add('weather settings',t.weatherPanel());
t.ext.calendar={Config:{Auto:false},Events:[]};t.ext.calendarConnections={Providers:[{Provider:'google'},{Provider:'outlook'},{Provider:'icloud'}]};t.resetCalendarDraft();add('calendar settings',t.calendarPanel());
add('shared footer','<p>'+t.footerText(true)+'</p><p>'+t.footerText(false)+'</p><p>'+t.snapshotCaption('16:21')+'</p><span>設定を取得済み</span><span>設定は未取得</span>');
return html;}
module.exports={buildPanels,scope,listeners,api:scope.testApi};if(process.argv.includes('--extract'))console.log(JSON.stringify(buildPanels()));
