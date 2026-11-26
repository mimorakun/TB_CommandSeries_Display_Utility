'use strict';
const sample=document.querySelector('#sample-input'),result=document.querySelector('#input-result'),enters=document.querySelector('#enter-count');
document.querySelector('#focus-input').addEventListener('click',()=>{sample.value='';enters.textContent='0';result.textContent='待機中：本体のカスタム画像を押してください。';sample.focus();});
sample.addEventListener('input',()=>{result.textContent=sample.value==='👍 HeyGuys'?'絵文字とエモート名の入力を確認しました。':`入力を確認しました（${Array.from(sample.value).length}文字）。`;});
sample.addEventListener('keydown',event=>{if(event.key==='Enter'){event.preventDefault();enters.textContent=String(Number(enters.textContent)+1);}});

document.querySelector('#insert-demo').addEventListener('click',async()=>{sample.value='';enters.textContent='0';sample.focus();try{const key=sessionStorage.getItem('deviceDesk.key');const response=await fetch('/api/input-check',{method:'POST',headers:{'Content-Type':'application/json','X-DeviceDesk-Key':key||''},body:JSON.stringify({Action:'insert-demo'})});const data=await response.json();if(!response.ok||!data.ok)throw new Error(data.error||'入力を確認できませんでした。');}catch(error){result.textContent=error.message;}});
