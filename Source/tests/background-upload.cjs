'use strict';
const assert=require('node:assert/strict'),vm=require('node:vm'),fixture=require('./localized-panels.cjs'),editor=require('../Web/background-editor.js'),preview=require('../Web/display-preview.js');
const t=fixture.api,scope=fixture.scope;let calls=0,lastRequest=null;
const oldQuery=scope.document.querySelector;const context={fillRect(){},drawImage(){},getImageData:()=>({data:new Uint8Array(480*800*4)})};
const canvas={getContext:()=>context,toDataURL:()=> 'data:image/png;base64,AAAA'},composition={innerHTML:''};
scope.document.querySelector=name=>name==='[data-background-canvas]'?canvas:name==='[data-background-composition]'?composition:oldQuery(name);
scope.DeviceDeskBackgroundEditor=editor;scope.DeviceDeskDisplayPreview=preview;
const display={Device:'KB7',Profile:0,Raw:'layout-baseline',KeysRaw:'keys-baseline',Pages:[Array(12).fill(254)]};
Object.assign(t.state,{device:'KB7',tab:'studio',busy:false});t.ext.backgrounds.KB7={Device:'KB7',Connection:'usb',Raw:'background-baseline',EndpointId:'test-endpoint',Index:1,Display:display};
const draft={image:{width:480,height:800},name:'test.png',fit:'cover',zoom:1,panX:0,panY:0,color:'#000000'};t.ext.backgroundDrafts.KB7=draft;
scope.fetch=async(route,request)=>{calls++;assert.equal(route,'/api/display-background');lastRequest=JSON.parse(request.body);return {ok:true,status:200,json:async()=>({ok:true,data:{Device:'KB7',Connection:'usb',Raw:'background-baseline',EndpointId:'test-endpoint',Index:1,Display:display}})};};
(async()=>{
 await t.extensionAction('background-apply',{dataset:{}});assert.equal(calls,1);assert.equal(lastRequest.Rgba.length,2048000);assert.equal(lastRequest.LayoutBaseline,'layout-baseline');assert.equal(lastRequest.KeyBaseline,'keys-baseline');assert.equal(lastRequest.Baseline,'background-baseline');assert.equal(t.state.message.kind,'success');assert.equal(t.ext.backgroundDrafts.KB7,draft);
 await t.extensionAction('background-refresh',{dataset:{}});assert.equal(calls,2);assert.equal(lastRequest.Action,'refresh');assert(!('Rgba' in lastRequest),'Redraw must never resend the image');assert.equal(t.ext.backgroundDrafts.KB7,draft);
 // Throw in the application's realm, like a native failed fetch, and count calls without retrying.
 scope.transportTest={calls:0};vm.runInContext('fetch=async()=>{transportTest.calls++;throw new TypeError("Failed to fetch")}',scope);
 await t.extensionAction('background-read',{dataset:{}});assert.equal(scope.transportTest.calls,1);assert.equal(t.ext.backgrounds.KB7,undefined);assert.equal(t.ext.backgroundDrafts.KB7,draft);assert.equal(t.state.message.kind,'error');assert(t.state.message.text.includes('自動再送は行いません'));assert.equal(t.state.busy,false);
 console.log(JSON.stringify({Passed:true,FullKeyboardPayloadEncoded:true,ConflictBaselinesIncluded:true,NetworkFailureHasUsefulMessage:true,NoAutomaticRetryOnDisconnect:true,FreshReadRequiredAfterFailure:true,SelectedImagePreserved:true,HardwareWrites:0,ExternalRequests:0}));
})().catch(e=>{console.error(e);process.exitCode=1;});
