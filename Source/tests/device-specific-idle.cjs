'use strict';
const fs=require('node:fs'),path=require('node:path'),vm=require('node:vm'),assert=require('node:assert/strict');
const source=path.join(__dirname,'..'),js=fs.readFileSync(path.join(source,'Web/app.js'),'utf8');
const code=js.match(/function telemetryLabel\(m\)\{[^\n]+/)[0];
const label=vm.runInNewContext('('+code+')',{uiText:x=>x,esc:x=>x});
assert(label({Device:'KB7',Active:true,PendingDisplayUpdate:true}).includes('キー入力が5秒'));
assert(label({Device:'MC7',Active:true,PendingDisplayUpdate:true}).includes('マウスの操作が5秒'));
assert(label({Device:'MC7',Active:true,PendingDisplayUpdate:false}).includes('送信中'));
assert(label({Device:'MC7',Active:false}).includes('停止中'));
for(const lang of ['ja','en','ko','zh-Hans','zh-Hant','de','fr','it','es']){
 const d=JSON.parse(fs.readFileSync(path.join(source,'Languages',lang+'.json'),'utf8'));
 for(const key of ['キー入力が5秒以上止まるのを待っています。マウス操作は待機条件に含めません。','マウスの操作が5秒以上止まるのを待っています。キー入力は待機条件に含めません。'])assert(d.messages[key]);
}
for(const name of ['WeatherDisplay.cs','CalendarDisplay.cs','InfoFeed.cs'])assert(fs.readFileSync(path.join(source,name),'utf8').includes('DisplayUpdateIdle.RequireQuiet(q.Device)'));
const telemetry=fs.readFileSync(path.join(source,'DeviceTelemetry.cs'),'utf8');assert.equal(telemetry.match(/DisplayUpdateIdle.Quiet\(q.Device\)/g).length,2);
console.log(JSON.stringify({Passed:true,KeyboardPendingLabel:true,MousePendingLabel:true,Languages:9,TargetDevicePassedToImageGuards:true,TelemetryChecksBeforeAndAfterGate:true,HardwareIo:false}));
