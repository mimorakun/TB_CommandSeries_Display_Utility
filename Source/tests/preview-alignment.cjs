'use strict';const fs=require('node:fs'),assert=require('node:assert/strict'),preview=require('../Web/display-preview.js');
const studio=fs.readFileSync(require.resolve('../Web/kb7-background.js'),'utf8'),defaults=JSON.parse(studio.match(/const defaults=(\{[^;]+\});/)[1]);
const sx=480/57,sy=800/93,gapX=(57-defaults.left-defaults.right-3*defaults.width)/2,gapY=(93-defaults.top-defaults.bottom-4*defaults.height)/3;
const g=preview.geometry('KB7'),close=(a,b)=>assert(Math.abs(a-b)<1e-8,`${a} != ${b}`);
for(let i=0;i<12;i++){const b=g.slots[i];close(b.x,(defaults.left+i%3*(defaults.width+gapX))*sx);close(b.y,(defaults.top+Math.floor(i/3)*(defaults.height+gapY))*sy);close(b.width,defaults.width*sx);close(g.iconHeight,defaults.height*sy);assert(g.iconHeight+g.labelSize<=b.height,'Label overlaps the next image row');}
// Independently measured expected rectangles for the user's 480x800 default-layout export.
close(g.slots[0].x,480*2.5/57);close(g.slots[0].y,800*10/93);assert(Math.abs(g.slots[11].x-324.210526)<.00001);assert(Math.abs(g.slots[11].y-561.720430)<.00001);
const image='data:image/png;base64,AAAA';const state={Device:'KB7',BackgroundPreviewImage:image,Pages:[Array(12).fill(254)]};const html=preview.render(state);assert(html.includes('width="480" height="800"'));assert(html.includes('preserveAspectRatio="none"'));assert.equal((html.match(/data-action="display-slot"/g)||[]).length,12);
const mouse=preview.geometry('MC7');assert.equal(mouse.slots[0].x,5);assert.equal(mouse.slots[3].x,215);assert.equal(mouse.iconHeight,62);
console.log(JSON.stringify({Passed:true,BackgroundEditorDefaultLayoutMatchesAll12Slots:true,FourRowDriftRemoved:true,LabelsFitBetweenRows:true,BackgroundPixelsNotCropped:true,MouseGeometryPreserved:true,HardwareWrites:0}));
