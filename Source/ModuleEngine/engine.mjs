import {newQuickJSWASMModuleFromVariant,newVariant} from 'quickjs-emscripten-core';
import variant from '@jitl/quickjs-wasmfile-release-sync';
import wasm from '@jitl/quickjs-wasmfile-release-sync/wasm';

// No host functions, module loader, DOM objects, credentials, or network objects are
// installed in this VM. User code is interpreted inside WebAssembly, never host eval.
export async function execute(code,input){
  if(typeof code!=='string'||code.length>32768)throw Error('Code must be at most 32 KB.');
  const json=JSON.stringify(input);if(json.length>600000)throw Error('Input is too large.');
  const memory=new WebAssembly.Memory({initial:256,maximum:1024});
  const engine=await newQuickJSWASMModuleFromVariant(newVariant(variant,{wasmBinary:wasm.buffer.slice(wasm.byteOffset,wasm.byteOffset+wasm.byteLength),wasmMemory:memory}));
  const runtime=engine.newRuntime();runtime.setMemoryLimit(8*1024*1024);runtime.setMaxStackSize(256*1024);
  const deadline=Date.now()+150;runtime.setInterruptHandler(()=>Date.now()>deadline);
  const vm=runtime.newContext();let result;
  try{
    result=vm.evalCode(`(()=>{const input=JSON.parse(${JSON.stringify(json)});const encode=JSON.stringify;const value=(function(input){'use strict';\n${code}\n})(input);if(value&&typeof value.then==='function')throw Error('Return a synchronous result. API data is already in input.data.');const text=encode(value);if(typeof text!=='string'||text.length>16384)throw Error('Result must be JSON and at most 16 KB.');return text;})()`,'user-module.js');
    if(result.error)throw Error(String(vm.dump(result.error)?.message||'Module execution failed.').slice(0,400));
    return JSON.parse(vm.getString(result.value));
  }finally{if(result)result.dispose();vm.dispose();runtime.dispose();}
}
