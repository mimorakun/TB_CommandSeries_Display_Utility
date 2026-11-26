'use strict';
const fs=require('node:fs'),path=require('node:path'),vm=require('node:vm'),assert=require('node:assert/strict');
const root=path.resolve(__dirname,'..'),games=require('../Templates/games.json'),icons=require('../Web/template-icons.js');
const fixture=require('./localized-panels.cjs'),{ext,state}=fixture.api;
assert.equal(games.length,297);assert.equal(new Set(games.map(t=>t.GameId)).size,46);
for(const game of ['ow2','cyberpunk','cities1','cities2','warthunder','ets2','ac','acc','fs25','msfs24','dcs','il2','bms','fh6','atrain9','atraintour','aoe1','aoe2','aoe3','aoe4','livesplit','gta3de','gtavcde','gtasade','gta4','gta5legacy','gta5enhanced','gtaonline','mhwi','mhrise','eldenring','ds3','nioh2','wolong','sekiro','diablo4','poe2'])assert(games.some(t=>t.GameId===game),game);
const art=new Set();
for(const t of games){assert.equal(t.TargetApp,'');assert(t.Setup&&t.Genre&&t.Keys!==undefined);for(const style of ['simple','cool','cute']){const key=t.Id+'-'+style,svg=icons.catalog[key].svg;assert.equal(fs.readFileSync(path.join(root,'Web/icon-assets/games',key+'.svg'),'utf8'),svg);assert(svg.includes('fill="none"'));assert(!/<rect\b[^>]*width="(?:128|100%)"/.test(svg),'Opaque background');art.add(svg);}}
assert.equal(art.size,891);
for(const locale of ['en','ko','zh-Hans','zh-Hant','de','fr','it','es']){const m=require('../Languages/'+locale+'.json').messages;for(const t of games){assert(m[t.Name],locale+': '+t.Name);assert(m[t.Setup],locale+': setup '+t.Id);if(t.Preparation)assert(m[t.Preparation],locale+': preparation '+t.Id);for(const step of t.StepNames||[])assert(m[step],locale+': step '+step);}}
// Run the real draft-selection and save preflight logic with a simulated window.
const prefix=fs.readFileSync(path.join(__dirname,'localized-panels.cjs'),'utf8').split('let code=')[0];
const callbacks={},ctx={require,__dirname,console,URLSearchParams};vm.createContext(ctx);vm.runInContext(prefix+';globalThis.fixtureScope=scope;',ctx);
const addedTitles=new Set(['mhwi','mhrise','eldenring','ds3','nioh2','wolong','sekiro','diablo4','poe2']);
const added=games.filter(t=>addedTitles.has(t.GameId));assert.equal(added.length,72);assert.equal(added.filter(t=>t.Kind==='macro').length,17);
for(const id of addedTitles)assert(added.some(t=>t.GameId===id&&t.Kind==='macro'),'No macro for '+id);
assert.equal(games.find(t=>t.Id==='game-mhwi-palette-1-slot-2').Macro,'F1\nWAIT 250\n2');
assert.equal(games.find(t=>t.Id==='game-eldenring-next-item-use').Macro,'Down\nWAIT 300\nR');
assert.equal(games.find(t=>t.Id==='game-sekiro-prev-item-use').Macro,'C\nWAIT 300\nR');
assert.equal(games.find(t=>t.Id==='game-nioh2-prepare-items').Macro,'1\nWAIT 1800\n2');
assert.equal(games.find(t=>t.Id==='game-wolong-tool-change-use').Macro,'Shift+1\nWAIT 300\nQ');
assert(games.filter(t=>t.GameId==='mhrise').every(t=>t.SetupRequired));
assert(games.filter(t=>['diablo4','poe2'].includes(t.GameId)&&t.Kind==='hotkey').every(t=>t.SetupRequired));
const scope=ctx.fixtureScope;scope.window.chrome={webview:{postMessage(){},addEventListener(name,fn){callbacks[name]=fn;}}};
let code=fs.readFileSync(path.join(root,'Web/app.js'),'utf8').replace('  boot();','  render=()=>{};globalThis.api={ext,state,applyIntegrationTemplate,saveGuided,gameSetupView,integrationActionOptions,macroStepsView};');
vm.runInNewContext(code,scope);const a=scope.api;
(async()=>{a.ext.integrationTemplates=games;a.ext.integrationGroup='ゲーム';a.ext.integrationApp=games[0].App;a.ext.integrationId=games[0].Id;a.applyIntegrationTemplate();assert.equal(a.ext.actionTarget,'');await a.saveGuided();assert.equal(a.state.message.kind,'error');assert(a.state.message.text.includes('.exe'));
callbacks.message({data:{type:'game-target-chosen',name:'Game.exe'}});assert.equal(a.ext.actionTarget,'Game.exe');assert.equal(a.ext.gameTargets[games[0].GameId],'Game.exe');
const other=games.find(t=>t.GameId!==games[0].GameId);a.ext.integrationApp=other.App;a.ext.integrationId=other.Id;a.applyIntegrationTemplate();assert.equal(a.ext.actionTarget,'');a.ext.integrationApp=games[0].App;a.ext.integrationId=games[0].Id;a.applyIntegrationTemplate();assert.equal(a.ext.actionTarget,'Game.exe');
assert(a.gameSetupView(games[0]).includes('Game.exe'));
const macros=games.filter(t=>t.Kind==='macro'),recipes=games.filter(t=>t.NativeMacro);assert.equal(macros.length,42);assert.equal(recipes.length,6);
for(const t of games.filter(t=>t.Preparation)){a.ext.integrationApp=t.App;a.ext.integrationId=t.Id;a.applyIntegrationTemplate();assert.equal(a.ext.actionMacro,t.Macro);assert.equal(a.ext.actionKind,t.Kind);const html=a.gameSetupView(t);assert(html.includes(t.Preparation));assert(a.integrationActionOptions(games).includes(t.Kind==='macro'?'複数手順マクロ':'ゲーム内マクロ登録例'));if(t.Kind==='macro'){const lines=t.Macro.split('\n');assert.equal(t.StepNames.length,lines.filter(x=>!x.startsWith('WAIT ')).length);assert.equal((a.macroStepsView(t).match(/<li[ >]/g)||[]).length,lines.length);for(const step of t.StepNames)assert(html.includes(step));}}
assert.equal(games.find(t=>t.Id==='game-minecraft-clean-burst-three').Macro,'F1\nWAIT 350\nF2\nWAIT 500\nF2\nWAIT 500\nF2\nWAIT 500\nF1');
assert.equal(games.find(t=>t.Id==='game-fs25-tool-stop').Macro,'B\nWAIT 700\nV');
assert.equal(games.find(t=>t.Id==='game-livesplit-record-start').Macro,'Ctrl+Alt+F9\nWAIT 1000\nCtrl+Shift+F6');
assert.equal(games.find(t=>t.Id==='game-ffxiv-party-countdown').NativeMacro,'/p 10秒後に開始します。\n/countdown 10');
callbacks.message({data:{type:'program-chosen',path:'C:\\Apps\\Example.exe'}});assert.equal(a.ext.actionProgram,'C:\\Apps\\Example.exe');
console.log(JSON.stringify({Passed:true,Profiles:46,GameTemplates:297,Icons:art.size,MultiStepMacros:games.filter(t=>t.Kind==='macro').length,NativeMacroRecipes:games.filter(t=>t.NativeMacro).length,LocalizedGameActions:2376,UnconfiguredSaveBlocked:true,TargetRememberedPerGame:true,HardwareWrites:0,KeysSent:0}));})().catch(e=>{console.error(e);process.exitCode=1;});
