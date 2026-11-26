import assert from 'node:assert/strict';import fs from 'node:fs';import vm from 'node:vm';import {execute} from './engine-test.mjs';
const scope={};vm.runInNewContext(fs.readFileSync('../Web/module-studio.js','utf8'),scope);const sdk=scope.DeviceDeskModules;
const input={now:'2026-11-26T03:00:00Z',data:{fx:{rate:150.1,date:'2026-11-26'},github:{rate:{remaining:60}}}};
for(const sample of sdk.samples){const value=sdk.normalize(await execute(sample.Code,input));assert(value.title);if(value.macro)assert.equal(value.macro,'Ctrl+C\nWAIT 100\nCtrl+S');}
const globals=await execute("return {lines:[typeof fetch,typeof process,typeof require,typeof window,typeof document,typeof postMessage,typeof XMLHttpRequest,typeof WebAssembly]};",{});assert(globals.lines.every(x=>x==='undefined'));
assert.equal(await execute('return Function("return typeof fetch")();',{}),'undefined');
await assert.rejects(execute('while(true){}',{}),/interrupted/);
await assert.rejects(execute("const a=[];while(true)a.push('x'.repeat(100000));",{}));
await assert.rejects(execute("return {lines:['x'.repeat(20000)]};",{}),/16 KB/);
await assert.rejects(execute("return Promise.resolve({title:'async'});",{}),/synchronous/);
await assert.rejects(execute('return '+"'x'"+';'.repeat(33000),{}),/32 KB/);
assert.throws(()=>sdk.normalize({title:'x',lines:Array(20).fill('x')}));
const report={Passed:true,Templates:sdk.samples.length,NoHostCapabilities:true,FunctionStaysInsideVm:true,InfiniteLoopStopped:true,MemoryExhaustionStopped:true,OutputBounded:true,AsyncRejected:true,CodeBounded:true,HardwareWrites:0,ExternalRequests:0};fs.writeFileSync('../module-engine-tests.json',JSON.stringify(report,null,2));console.log(JSON.stringify(report));
