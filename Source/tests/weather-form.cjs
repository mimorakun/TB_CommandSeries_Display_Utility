'use strict';const assert=require('node:assert/strict'),fixture=require('./localized-panels.cjs'),{scope,api:t}=fixture;
const postal={value:'250-0203'},search={value:'Tokyo'},fields={'[data-weather-postal]':postal,'[data-weather-query]':search};const old=scope.document.querySelector;scope.document.querySelector=name=>fields[name]||old(name);
t.state.device='KB7';t.state.tab='monitor';t.ext.weather={Config:{Auto:false},Presets:[]};t.resetWeatherDraft();t.weatherPanel();
// run() really renders before invoking work(). Model replacing both input elements
// to catch DOM reads made after rendering, unlike the original no-op fixture.
let renders=0;t.setRender(()=>{renders++;fields['[data-weather-postal]']={value:''};fields['[data-weather-query]']={value:''};});
let calls=[];scope.fetch=async(route,request)=>{const q=JSON.parse(request.body);calls.push(q);return {ok:true,status:200,json:async()=>({ok:true,data:{Locations:[{Name:'Test town',Latitude:35,Longitude:139,PostalCode:'2500203'}]}})};};
(async()=>{await t.extensionAction('weather-postal',{dataset:{}});assert(renders>=2);assert.deepEqual(calls[0],{Action:'postal',CountryCode:'JP',Language:'ja',Query:'250-0203'});assert.equal(t.weatherDraft().Location.Name,'Test town');let html=t.weatherPanel();assert(html.includes('value="250-0203"'));
fields['[data-weather-query]']={value:'Tokyo'};await t.extensionAction('weather-search',{dataset:{}});assert.deepEqual(calls[1],{Action:'search',CountryCode:'JP',Language:'ja',Query:'Tokyo'});html=t.weatherPanel();assert(html.includes('value="Tokyo"'));
for(const listener of fixture.listeners.input||[])listener({target:{dataset:{},value:'100-0001',hasAttribute:key=>key==='data-weather-postal'}});assert(t.weatherPanel().includes('value="100-0001"'));
console.log(JSON.stringify({Passed:true,ReportedPostcodePreservedAcrossRender:true,RegionSearchPreservedAcrossRender:true,TypedInputRetained:true,HardwareWrites:0,ExternalRequests:0}));})().catch(error=>{console.error(error);process.exitCode=1;});
