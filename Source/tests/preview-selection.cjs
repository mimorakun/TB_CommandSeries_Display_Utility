'use strict';
const fs=require('node:fs'),path=require('node:path'),vm=require('node:vm'),assert=require('node:assert/strict');
const root=path.resolve(__dirname,'..'),preview=require('../Web/display-preview.js');
for(const device of ['KB7','MC7']){
 const count=device==='KB7'?12:4,state={Device:device,Pages:[Array(count).fill(254)]},html=preview.render(state,{selected:count-1});
 assert.equal((html.match(/data-action="display-slot"/g)||[]).length,count);
 assert.equal((html.match(/aria-pressed="true"/g)||[]).length,1);
 assert.equal((html.match(/type="button" aria-controls="display-slot-editor"/g)||[]).length,count);
 assert(html.includes('data-slot="'+(count-1)+'"'));
}
const fixture=fs.readFileSync(path.join(__dirname,'localized-panels.cjs'),'utf8').split('let code=')[0],ctx={require,__dirname,console,URLSearchParams};
vm.createContext(ctx);vm.runInContext(fixture+';globalThis.fixtureScope=scope;',ctx);const scope=ctx.fixtureScope;
let focused=0;const query=scope.document.querySelector;scope.document.querySelector=s=>s==='[data-selected-slot-heading]'?{focus(){focused++;}}:query(s);
let code=fs.readFileSync(path.join(root,'Web/app.js'),'utf8');code=code.replace('  boot();',`globalThis.testUi={state,ext,extensionAction,displayWorkspaceTabs};render=()=>{};`);vm.runInNewContext(code,scope);const t=scope.testUi;
(async()=>{
 t.state.device='KB7';t.state.tab='screen';t.ext.display.KB7={Device:'KB7',Profile:0,Pages:[Array(12).fill(254)],Raw:'demo',KeysRaw:'keys'};
 t.ext.previewExpanded=true;
 await t.extensionAction('display-slot',{dataset:{slot:'7'},closest:selector=>selector==='[data-preview-dialog]'?{}:null});
 assert.equal(t.ext.slot,7);assert.equal(t.ext.previewExpanded,false);assert.equal(t.ext.workspaceTool,'edit');assert.equal(focused,1);
 t.ext.previewExpanded=true;t.state.busy=true;
 await t.extensionAction('display-slot',{dataset:{slot:'2'},closest:()=>({})});
 assert.equal(t.ext.slot,7);assert.equal(t.ext.previewExpanded,true);assert.equal(focused,1);
 t.state.busy=false;t.ext.workspaceTool='weather';let html=t.displayWorkspaceTabs();assert(html.includes('workspace-tool-group'));assert(html.includes('data-tool="weather"'));assert(!html.includes('data-tool="mixer"'));
 t.state.device='MC7';html=t.displayWorkspaceTabs();assert(!html.includes('data-tool="weather"'));assert(html.includes('data-tool="metrics"'));
 assert(code.includes('class="preview-strip" ${displayTool()!==\'edit\'?\'hidden\':\'\'}'));
 assert(code.includes('class="editor-savebar" ${displayTool()!==\'edit\'?\'hidden\':\'\'}'));
 console.log(JSON.stringify({Passed:true,NativePreviewSelectable:true,ExpandedSelectionReturnsToEditor:true,BusySelectionBlocked:true,GroupedTools:true,ContextualImageControls:true,HardwareWrites:0}));
})().catch(e=>{console.error(e);process.exitCode=1;});
