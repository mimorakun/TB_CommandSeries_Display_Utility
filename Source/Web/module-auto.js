(() => {
 'use strict';let busy=false;
 window.chrome?.webview?.addEventListener('message',async event=>{
  const job=event.data;if(busy||!job||!/^[a-f0-9]{32}$/.test(job.Nonce)||typeof job.Code!=='string'||job.Code.length>32768)return;
  busy=true;try{const candidate=await DeviceDeskModules.execute(job.Code,job.Input);if(candidate.macro)throw Error('自動表示ではマクロを返せません。');window.chrome.webview.postMessage({Nonce:job.Nonce,Ok:true,Candidate:candidate});}catch(error){window.chrome.webview.postMessage({Nonce:job.Nonce,Ok:false,Error:String(error.message||error).slice(0,400)});}finally{busy=false;}
 });
})();
