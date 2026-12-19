'use strict';
const assert=require('node:assert/strict'),test=require('node:test'),{validatePlan,selectTask,validateReview,allowed}=require('./controller.cjs');
function tasks(){return ['science','integration','wizard','optimization','ux','delivery'].map((stream,i)=>({id:'T'+i,stream,title:stream,objective:'Implement and verify',acceptance:['check evidence'],dependsOn:i?['T'+(i-1)]:[],research:true}))}
test('plan complete, normalizes fields',()=>assert.equal(validatePlan({tasks:tasks()}).length,6));
test('missing stream rejected',()=>{const a=tasks();a[0].stream='ux';assert.throws(()=>validatePlan({tasks:a}),/Falta/)});
test('missing dependency rejected',()=>{const a=tasks();a[1].dependsOn=['XX'];assert.throws(()=>validatePlan({tasks:a}),/inexistente/)});
test('cycle rejected',()=>{const a=tasks();a[0].dependsOn=['T5'];assert.throws(()=>validatePlan({tasks:a}),/circular/)});
test('duplicate ID rejected',()=>{const a=tasks();a[1].id='T0';assert.throws(()=>validatePlan({tasks:a}),/duplicado/)});
test('only runnable dependency selected',()=>{const t=tasks().map(x=>({...x,status:'pending'}));t[0].status='done';assert.equal(selectTask(t).id,'T1');t[1].status='blocked';assert.equal(selectTask(t),undefined)});
test('review requires structured findings and verdict',()=>{assert.equal(validateReview({verdict:'pass',summary:'Evidence',findings:[]}).verdict,'pass');assert.throws(()=>validateReview({verdict:'ok',summary:'x',findings:[]}),/invalido/)});
test('protect control and outside paths',()=>{const edit=p=>({kind:'edit',rawInput:{filePath:p}});assert.equal(allowed(edit('AGENTS.md'),[],false),false);assert.equal(allowed(edit('..\\outside.txt'),[],false),false);assert.equal(allowed(edit('docs/autonomy/reports/x.json'),['docs/autonomy/reports/x.json'],true),true);assert.equal(allowed(edit('src/Dino2.Core/file.cs'),[],true),false);assert.equal(allowed(edit('src/Dino2.Core/file.cs'),[],false),true)});
test('reject push, compound shell and external execution',()=>{const sh=command=>({kind:'execute',rawInput:{command}});assert.equal(allowed(sh('git push'),[],false),false);assert.equal(allowed(sh('dotnet build; git push'),[],false),false);assert.equal(allowed(sh('dotnet build Dino2.slnx'),[],false),true);assert.equal(allowed(sh('dotnet build Dino2.slnx'),[],true),false);assert.equal(allowed(sh('git diff HEAD'),[],true),true)});
