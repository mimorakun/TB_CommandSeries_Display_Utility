'use strict';
importScripts('/module-engine.js');
self.onmessage=async event=>{try{const result=await DeviceDeskModuleEngine.execute(event.data.Code,event.data.Input);self.postMessage({ok:true,result});}catch(error){self.postMessage({ok:false,error:String(error.message||error).slice(0,400)});}};
