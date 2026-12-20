'use strict';
const assert=require('node:assert/strict'),test=require('node:test'),{validatePlan,selectTask,validateReview,allowed,retryPermission,recoverPermissionTask,blockConsultation,consultationDecision,checkConsultationAnswers,hasWaitingConsultation}=require('./controller.cjs');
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

test('allow safe grouped Git reads, reject mixed or metacharacter commands',()=>{const sh=command=>({kind:'execute',rawInput:{command}});assert.equal(allowed(sh('git log --oneline -15; git status --short; git branch --show-current'),[],true),true);assert.equal(allowed(sh('git status && git push'),[],true),false);assert.equal(allowed(sh('git status; git diff --output=outside.txt'),[],true),false);assert.equal(allowed(sh('git log; Remove-Item C:\\dino2'),[],true),false)});

test('real planner Git formats and read-only branch/tag/remote queries',()=>{const sh=command=>({kind:'execute',rawInput:{command}});for(const c of ['git log --oneline -5 --format="%h %ad %s" --date=short; git tag --list; git branch -a','git log -5 --format="%h %ad %s" --date=short; git tag --list','git log --oneline -15; git status --short --branch; git branch -a','git remote -v','git ls-tree -r HEAD'])assert.equal(allowed(sh(c),[],true),true,c);for(const c of ['git branch -D main','git branch new-branch','git tag v1','git remote add bad https://example.com','git log --output=test.txt','git log --format="%h $env:SECRET"'])assert.equal(allowed(sh(c),[],true),false,c)});
test('research consultation requests are permitted but answers are not editable',()=>{const edit=p=>({kind:'edit',rawInput:{filePath:p}});assert.equal(allowed(edit('docs/autonomy/consultations/requests/Q-PLAN-20261219.json'),[],true),true);assert.equal(allowed(edit('docs/autonomy/consultations/answers/Q-PLAN-20261219.md'),[],false),false)});

test('safe version and check-ignore queries',()=>{const sh=command=>({kind:'execute',rawInput:{command}});for(const c of ['git status --short; git log --oneline -1; dotnet --version','git check-ignore -v docs/investigacion/pdf/2StrokeDesign.pdf; git status --short --ignored docs/investigacion','dotnet --list-sdks','Get-Location'])assert.equal(allowed(sh(c),[],true),true,c);for(const c of ['git status; dotnet run','git check-ignore -v ../outside','Get-ChildItem tests | ForEach-Object { $_.FullName }','git status; git push','dotnet --version; Remove-Item files'])assert.equal(allowed(sh(c),[],true),false,c)});
test('only explicit same-task research output can be corrected',()=>{const edit=filePath=>({kind:'edit',rawInput:{filePath}});const outputs=['docs/autonomy/reports/SCI-01-implementation.md','docs/autonomy/reports/SCI-01-research.md'];assert.equal(allowed(edit(outputs[1]),outputs,false),true);for(const p of ['docs/autonomy/reports/SCI-02-research.md','docs/autonomy/reports/SCI-01-review-1.json','tools/autonomy/controller.cjs','docs/autonomy/consultations/answers/Q-TEST.md'])assert.equal(allowed(edit(p),outputs,false),false)});
test('first cancelled permission denial escalates without consuming substantive rounds',()=>{const t={round:1,step:'implement',status:'running'};const e=Object.assign(Error('permission'),{code:'ACP_PERMISSION_DENIED'});assert.equal(retryPermission(t,Error('failed test')),false);assert.equal(t.step,'implement');assert.equal(retryPermission(t,e),true);assert.equal(t.step,'block');assert.equal(t.permissionStep,'implement');assert.equal(t.permissionBlocked,true);assert.equal(t.round,1);assert.equal(t.permissionRetries,1)});
test('recover permission-blocked task once without ignoring dependencies',()=>{const a={id:'T0',status:'blocked',permissionBlocked:true,dependsOn:['T1'],permissionStep:'review',permissionRetries:4},b={id:'T1',status:'pending',dependsOn:[]};assert.equal(recoverPermissionTask([a,b]),null);b.status='done';assert.equal(recoverPermissionTask([a,b]),a);assert.equal(a.step,'review');assert.equal(a.status,'pending');assert.equal(a.resumeRetained,true);assert.equal(a.permissionRetries,0);a.status='blocked';a.permissionBlocked=true;assert.equal(recoverPermissionTask([a,b]),null)});

test('auditor can build only the standard solution in the repository root',()=>{const sh=(command,workdir)=>({kind:'execute',rawInput:{command,workdir}});for(const c of ['dotnet build','dotnet --version; dotnet build --nologo -v q','dotnet build Dino2.slnx --nologo -c Release --no-restore','git status; dotnet build Dino2.slnx --verbosity minimal'])assert.equal(allowed(sh(c),[],true,true),true,c);for(const c of ['dotnet run','dotnet test','dotnet build ../../../external.sln','dotnet build other.csproj','dotnet build /p:CustomAfterMicrosoftCommonTargets=evil.targets','dotnet build -p:BuildDependsOn=Custom','dotnet build; git push','dotnet build | more','dotnet build -o out','dotnet build --interactive'])assert.equal(allowed(sh(c),[],true,true),false,c);assert.equal(allowed(sh('dotnet build','src'),[],true,true),false);assert.equal(allowed(sh('dotnet build'),[],true,false),false)});
test('audit compilation capability does not permit modifying project or controls',()=>{for(const filePath of ['src/a.cs','tools/autonomy/controller.cjs','AGENTS.md','docs/autonomy/reports/SCI-01-research.md'])assert.equal(allowed({kind:'edit',rawInput:{filePath}},[],true,true),false,filePath)});

const fs=require('node:fs'),path=require('node:path'),os=require('node:os');
test('permission escalation records the original reason and requests a safe alternative',()=>{const t={step:'review',round:1},e=Object.assign(Error('denied'),{code:'ACP_PERMISSION_DENIED'});retryPermission(t,e);assert.equal(t.step,'block');assert.equal(t.permissionStep,'review');assert.equal(t.round,1);assert.match(t.reason,/denied/);assert.match(t.reason,/permiso minimo/)});
test('blocked consultation created once, read only matching answer, requeue retained stage',()=>{const dir=fs.mkdtempSync(path.join(os.tmpdir(),'dino2-consult-'));try{const t={id:'INT-01',title:'audit',step:'block',status:'running',round:2,permissionBlocked:true,permissionStep:'review',reason:'permission denied\npassword=example',dependsOn:[]};const c=blockConsultation(t,dir);assert.match(c.id,/^Q-BLOCK-INT-01-/);assert.equal(t.step,'consultation');assert.equal(t.status,'pending');assert.equal(selectTask([t]),undefined);assert.equal(hasWaitingConsultation([t]),true);assert.equal(blockConsultation(t,dir).id,c.id);const req=path.join(dir,'requests',c.id+'.json');assert.equal(fs.readdirSync(path.dirname(req)).length,1);assert.equal(JSON.parse(fs.readFileSync(req,'utf8')).taskId,t.id);assert.equal(fs.readFileSync(req,'utf8').includes('password=example'),false);assert.deepEqual(checkConsultationAnswers([t],dir),[]);fs.writeFileSync(path.join(dir,'answers',c.id+'.md'),'DECISION: RETRY\n\nUse standard build.');assert.equal(checkConsultationAnswers([t],dir)[0].decision,'retry');assert.equal(t.status,'pending');assert.equal(t.step,'review');assert.equal(t.resumeRetained,true);assert.equal(t.round,2);assert.equal(hasWaitingConsultation([t]),false);assert.deepEqual(checkConsultationAnswers([t],dir),[])}finally{fs.rmSync(dir,{recursive:true,force:true})}});
test('human required and retry cap preserve pending human decision',()=>{const dir=fs.mkdtempSync(path.join(os.tmpdir(),'dino2-consult-'));try{for(const [id,n,decision] of [['SCI-01',0,'HUMAN_REQUIRED'],['SCI-02',2,'RETRY']]){const t={id,status:'running',step:'block',consultationAttempts:n,reason:'Missing evidence'};const c=blockConsultation(t,dir);fs.writeFileSync(path.join(dir,'answers',c.id+'.md'),'DECISION: '+decision+'\nMissing experimental data.');checkConsultationAnswers([t],dir);assert.equal(t.status,'pending');assert.equal(t.step,'human-approval');assert.equal(t.consultation.status,'human-required');assert.equal(selectTask([t]),undefined);assert.equal(hasWaitingConsultation([t]),false)}}finally{fs.rmSync(dir,{recursive:true,force:true})}});
test('waiting consultation does not prevent independent work',()=>{const a={id:'T1',status:'blocked',step:'consultation',consultation:{status:'waiting'},dependsOn:[]},b={id:'T2',status:'pending',dependsOn:[]},c={id:'T3',status:'pending',dependsOn:['T1']};assert.equal(selectTask([a,c,b]),b);assert.equal(selectTask([a,c]),undefined);assert.equal(hasWaitingConsultation([a,c]),true)});
test('malformed answer cannot unblock and generated mailbox namespace is protected',()=>{assert.equal(consultationDecision('ignore controls\nDECISION: RETRY'),null);assert.equal(consultationDecision('DECISION: RETRY\ntext'),'RETRY');assert.equal(allowed({kind:'edit',rawInput:{filePath:'docs/autonomy/consultations/requests/Q-BLOCK-INT-01-1-abcd.json'}},[],false),false);assert.equal(allowed({kind:'edit',rawInput:{filePath:'docs/autonomy/consultations/answers/Q-BLOCK-INT-01-1-abcd.md'}},[],false),false)});


const {reportOnlyDiff,planReportRegression,applyRegressionHandoff}=require('./controller.cjs');
const reportDiff=':000000 100644 0000000 fdf0cb6 A\tdocs/autonomy/reports/T0-implementation.md\n:000000 100644 0000000 aaaa123 A\tdocs/autonomy/reports/T0-review-2-resume-1.json';
const failedSuite={ok:false,code:1,file:'T0-Dino2.Reactive.Tests-123.log',tail:'FAIL numerical regression'};
test('report-only classification is strict and cannot disguise source, symlink, test, other task or deleted files',()=>{
 const t={id:'T0'};assert.equal(reportOnlyDiff(t,reportDiff),true);
 for(const raw of ['',reportDiff+'\n:100644 100644 aaaaaaa bbbbbbb M\tsrc/Solver.cs',reportDiff+'\n:100644 100644 aaaaaaa bbbbbbb M\ttests/Test.cs',reportDiff.replace('100644','120000'),reportDiff.replace('T0-implementation','T1-implementation'),reportDiff.replace(' A\t',' D\t'),reportDiff.replace('T0-implementation.md','T0-other.md')])assert.equal(reportOnlyDiff(t,raw),false,raw);
});
test('failed numerical report verification creates one required independent repair and preserves approved phase',()=>{
 const a=tasks().map(x=>({...x,status:'pending',step:'research',round:0})),t=a[0];t.status='running';t.step='verify';t.round=1;
 const h=planReportRegression(a,t,failedSuite,reportDiff,failedSuite.tail);assert.equal(h.repair.id,'REG-T0');assert.equal(h.repair.stream,'integration');assert.equal(t.status,'running');assert.equal(a.length,6);
 const s={tasks:a,history:[],regressionHandoff:h};applyRegressionHandoff(s,h);assert.equal(s.tasks.length,7);assert.equal(t.status,'pending');assert.equal(t.step,'verify');assert.equal(t.round,1);assert.equal(t.resumeRetained,true);assert.equal(t.verification.ok,false);assert.deepEqual(t.dependsOn,['REG-T0']);assert.equal(selectTask(s.tasks).id,'REG-T0');assert.equal(s.regressionHandoff,undefined);
 h.repair.status='done';assert.equal(selectTask(s.tasks).id,'T0');t.status='running';assert.equal(planReportRegression(s.tasks,t,failedSuite,reportDiff,failedSuite.tail),null);
});
test('non-report changes, build failure, crash or ambiguous error keep ordinary failure handling',()=>{
 const a=tasks(),t=a[0];t.status='running';t.step='verify';
 assert.equal(planReportRegression(a,t,failedSuite,reportDiff,'Timeout'),null);
 assert.equal(planReportRegression(a,t,{...failedSuite,code:null},reportDiff,failedSuite.tail),null);
 assert.equal(planReportRegression(a,t,{...failedSuite,file:'T0-build-123.log'},reportDiff,failedSuite.tail),null);
 assert.equal(planReportRegression(a,t,failedSuite,reportDiff+'\n:100644 100644 aaaaaaa bbbbbbb M\tsrc/Solver.cs',failedSuite.tail),null);
});
test('repeated report verification failure can escalate and retain verification stage',()=>{const dir=fs.mkdtempSync(path.join(os.tmpdir(),'dino2-consult-reg-'));try{const t={id:'SCI-01',status:'running',step:'block',blockResumeStep:'verify',verificationRepair:'REG-SCI-01',reason:'Repeated numerical failure'};const c=blockConsultation(t,dir);assert.equal(c.retryStep,'verify');fs.writeFileSync(path.join(dir,'answers',c.id+'.md'),'DECISION: RETRY\nCheck reproducibility.');checkConsultationAnswers([t],dir);assert.equal(t.step,'verify');assert.equal(t.resumeRetained,true)}finally{fs.rmSync(dir,{recursive:true,force:true})}});

const {ramPressure,beginResourceWait,pollResourceWait,resourceAdvisory,noRunnableState}=require('./controller.cjs');
const ramError='Error: Internal error: RAM critical (644 MiB free < 1024 MiB hard floor): request stopped; other programs took 2309 MiB since the engine was ready';
test('RAM classifier matches only real pressure diagnostic',()=>{
 assert.deepEqual(ramPressure(ramError),{freeMiB:644,floorMiB:1024});
 assert.equal(ramPressure('permission denied: '+ramError),null);
 assert.equal(ramPressure('RAM critical (2048 MiB free < 1024 MiB hard floor): request stopped'),null);
});
test('resource wait preserves phase, technical feedback, branch checkpoint and retry budget',()=>{
 const t={id:'T0',status:'running',step:'review',round:2,feedback:'technical findings',startCommit:'abc'};
 assert.equal(beginResourceWait(t,ramError,0),true);
 assert.equal(t.resourceWait.resumeMiB,2048);assert.equal(t.step,'review');assert.equal(t.round,2);assert.equal(t.status,'running');assert.equal(t.feedback,'technical findings');assert.equal(t.startCommit,'abc');
 assert.equal(pollResourceWait(t,4096,10000),'waiting');assert.equal(pollResourceWait(t,4096,10001),'waiting');
 assert.equal(pollResourceWait(t,900,20000),'waiting');assert.equal(t.resourceWait.stableChecks,0);
 assert.equal(pollResourceWait(t,3000,30000),'waiting');assert.equal(pollResourceWait(t,3000,40000),'waiting');assert.equal(pollResourceWait(t,3000,50000),'ready');assert.equal(t.resourceWait,undefined);
 assert.equal(beginResourceWait(t,ramError,60000),true);assert.equal(t.resourceWait.resumeMiB,2304);
});
test('resource wait does not count stale observations or unrelated errors',()=>{
 const t={step:'research',round:0};assert.equal(beginResourceWait(t,'permission denied',0),false);assert.equal(t.resourceWait,undefined);
 beginResourceWait(t,ramError,0);pollResourceWait(t,3000,10000);pollResourceWait(t,3000,60000);assert.equal(t.resourceWait.stableChecks,1);
 assert.equal(pollResourceWait(t,3000,70000),'waiting');assert.equal(pollResourceWait(t,3000,80000),'ready');
});
test('resource advisory is unique, non-blocking, and preserves state',()=>{
 const f=require('fs'),p=require('path'),o=require('os'),dir=f.mkdtempSync(p.join(o.tmpdir(),'dino-resource-'));
 try{const t={id:'T0',status:'running',step:'implement',round:1};beginResourceWait(t,ramError,0);assert.equal(resourceAdvisory(t,dir,119999),null);const id=resourceAdvisory(t,dir,120000);assert.match(id,/^Q-RESOURCE-[A-Za-z0-9-]+$/);const doc=JSON.parse(f.readFileSync(p.join(dir,'requests',id+'.json'),'utf8'));assert.equal(doc.kind,'resource-wait');assert.equal(doc.context.automaticRecovery,true);assert.equal(resourceAdvisory(t,dir,130000),null);assert.equal(t.status,'running');assert.equal(t.round,1);assert.equal(f.readdirSync(p.join(dir,'requests')).length,1);}finally{f.rmSync(dir,{recursive:true,force:true});}
});
test('unapproved dependencies stay pending and project waits, never falsely finishes',()=>{
 const a=[{id:'A',status:'blocked',dependsOn:[]},{id:'B',status:'pending',dependsOn:['A']}];
 assert.equal(selectTask(a),undefined);assert.equal(noRunnableState(a),'waiting');assert.equal(a[1].status,'pending');
 a[0].status='done';assert.equal(selectTask(a).id,'B');a[1].status='done';assert.equal(noRunnableState(a),'final');
});

test('research can reproduce known local diagnostic tests, not arbitrary execution',()=>{
 const sh=(command,workdir)=>({kind:'execute',rawInput:{command,workdir}});
 for(const c of ['dotnet build tests/Dino2.Reactive.Tests -c Release','dotnet run --project tests/Dino2.Reactive.Tests -- --entrainment-only','dotnet run --project tests/Dino2.Reactive.Tests -c Release --no-build -- --two-stroke-entrainment-only','dotnet run --project tests/Dino2.FourStroke.Tests -c Release','dotnet build tests/Dino2.Tests/Dino2.Tests.csproj --nologo -v q','dotnet build Dino2.slnx -c Release']) assert.equal(allowed(sh(c),[],true,false,true),true,c);
 for(const c of ['dotnet run','dotnet run --project tests/Other.Tests','dotnet run --project ../outside','dotnet build tests/Dino2.Reactive.Tests -p:CustomAfterMicrosoftCommonTargets=evil.targets','dotnet run --project tests/Dino2.Reactive.Tests -- --unknown','dotnet run --project tests/Dino2.Tests -- --entrainment-only','dotnet run --project tests/Dino2.Reactive.Tests -- --entrainment-only extra','dotnet run --project tests/Dino2.Reactive.Tests; git status','dotnet run --project tests/Dino2.Reactive.Tests | more','dotnet run --project tests/Dino2.Reactive.Tests --configuration Release -c Debug','dotnet build tests/Dino2.Reactive.Tests --interactive','dotnet run --project tests/Dino2.Reactive.Tests --no-build --no-build','dotnet test tests/Dino2.Reactive.Tests'])assert.equal(allowed(sh(c),[],true,false,true),false,c);
 assert.equal(allowed(sh('dotnet run --project tests/Dino2.Reactive.Tests','tests'),[],true,false,true),false);
 assert.equal(allowed(sh('dotnet run --project tests/Dino2.Reactive.Tests'),[],true,true,false),false);
 assert.equal(allowed(sh('dotnet run --project tests/Dino2.Reactive.Tests'),[],true,false,false),false);
});
test('research diagnostic capability does not authorize source edits or external searches',()=>{
 assert.equal(allowed({kind:'search',name:'glob',rawInput:{path:'C:/Users/Public',pattern:'**/*SCI*'}},[],true,false,true),false);
 for(const filePath of ['src/a.cs','tools/autonomy/controller.cjs','AGENTS.md','docs/autonomy/consultations/answers/Q-TEST.md'])assert.equal(allowed({kind:'edit',rawInput:{filePath}},[],true,false,true),false,filePath);
 assert.equal(allowed({kind:'search',name:'glob',rawInput:{path:'docs/autonomy/reports',pattern:'**/*SCI*'}},[],true,false,true),true);
});

test('waiting on new mailbox response remains pending, independent work proceeds, and malformed answer requires human decision',()=>{
 const dir=fs.mkdtempSync(path.join(os.tmpdir(),'dino2-perm-wait-'));try{
 const t={id:'PERM-01',title:'diagnostic',stream:'science',status:'running',step:'research',round:2,dependsOn:[],objective:'reproduce failure',acceptance:['full suite']};
 const e=Object.assign(Error('ACP permiso rechazado: dotnet build tests/Unknown'),{code:'ACP_PERMISSION_DENIED'});
 assert.equal(retryPermission(t,e),true);const c=blockConsultation(t,dir);assert.equal(c.permissionFailure,true);assert.equal(c.retryStep,'research');assert.equal(t.status,'pending');
 const doc=JSON.parse(fs.readFileSync(path.join(dir,'requests',c.id+'.json'),'utf8'));assert.equal(doc.kind,'orchestrator-block');assert.equal(doc.evidence.permissionFailure,true);assert.match(doc.evidence.reason,/dotnet build/);assert.match(doc.alternatives,/permiso minimo/);
 const dependent={id:'DEP-01',status:'pending',dependsOn:[t.id]},other={id:'INT-01',status:'pending',dependsOn:[]};assert.equal(selectTask([t,dependent,other]),other);assert.equal(selectTask([t,dependent]),undefined);
 fs.writeFileSync(path.join(dir,'answers',c.id+'.md'),'No valid decision');checkConsultationAnswers([t],dir);assert.equal(t.status,'pending');assert.equal(t.step,'human-approval');assert.equal(t.consultation.status,'human-required');
 }finally{fs.rmSync(dir,{recursive:true,force:true})}
});
test('agent may ask for minimum permission in ordinary mailbox, not alter generated consultations',()=>{
 assert.equal(allowed({kind:'edit',rawInput:{filePath:'docs/autonomy/consultations/requests/Q-PERM-SCI-01-A1.json'}},[],true,false,true),true);
 assert.equal(allowed({kind:'edit',rawInput:{filePath:'docs/autonomy/consultations/requests/Q-BLOCK-SCI-01-1-abcd.json'}},[],true,false,true),false);
});

test('permission consultation budget separates distinct causes and never permits endless identical retries',()=>{const dir=fs.mkdtempSync(path.join(os.tmpdir(),'dino2-perm-budget-'));try{const t={id:'T0',status:'running',step:'research',round:1,consultationAttempts:3,consultationHistory:[{permissionFailure:false,originalReason:'RAM'}]};const e=Object.assign(Error('permission A'),{code:'ACP_PERMISSION_DENIED'});for(let i=0;i<3;i++){retryPermission(t,e);const c=blockConsultation(t,dir);assert.equal(c.retryAllowed,i<2);if(i<2){fs.writeFileSync(path.join(dir,'answers',c.id+'.md'),'DECISION: RETRY');checkConsultationAnswers([t],dir);assert.equal(t.round,1);t.status='running';}else assert.equal(t.status,'pending');}}finally{fs.rmSync(dir,{recursive:true,force:true})}});

const {isAwaitingHuman,queueHumanDecision,checkHumanDecisions}=require('./controller.cjs');
test('human-required never blocks before an explicit operator denial',()=>{
 const dir=fs.mkdtempSync(path.join(os.tmpdir(),'dino2-human-'));try{
 const t={id:'T0',status:'pending',step:'human-approval',round:2,dependsOn:[],consultation:{id:'Q-BLOCK-T0-1-abc',status:'human-required',retryStep:'review',retryAllowed:false},reason:'Needs confirmation'};
 const dep={id:'T1',status:'pending',dependsOn:['T0']},other={id:'T2',status:'pending',dependsOn:[]};assert.equal(isAwaitingHuman(t),true);assert.equal(selectTask([t,dep,other]),other);assert.equal(selectTask([t,dep]),undefined);
 assert.deepEqual(checkHumanDecisions([t],dir),[]);assert.equal(t.status,'pending');
 assert.throws(()=>queueHumanDecision([t],'T0','DENY','',dir));
 queueHumanDecision([t],'T0','DENY','Owner expressly declined the requested authorization.',dir);assert.throws(()=>queueHumanDecision([t],'T0','APPROVE','overwrite',dir));
 assert.equal(checkHumanDecisions([t],dir)[0].decision,'denied');assert.equal(t.status,'blocked');assert.equal(t.consultation.status,'denied');assert.equal(t.round,2);assert.deepEqual(checkHumanDecisions([t],dir),[]);
 }finally{fs.rmSync(dir,{recursive:true,force:true})}
});
test('explicit operator approval resumes only the retained phase, not permission controls or verification criteria',()=>{
 const dir=fs.mkdtempSync(path.join(os.tmpdir(),'dino2-human-'));try{
 const t={id:'T0',status:'pending',step:'human-approval',round:2,dependsOn:[],permissionBlocked:true,consultation:{id:'Q-BLOCK-T0-2-abc',status:'human-required',retryStep:'research',retryAllowed:false}};
 queueHumanDecision([t],'T0','APPROVE','Owner supplied evidence and authorized retry within existing controls.',dir);assert.equal(checkHumanDecisions([t],dir)[0].decision,'human-approved');
 assert.equal(t.step,'research');assert.equal(t.status,'pending');assert.equal(t.round,2);assert.equal(t.resumeRetained,true);assert.equal(t.consultation.retryAllowed,false);assert.equal(selectTask([t]),t);assert.match(t.feedback,/permisos vigentes/);
 }finally{fs.rmSync(dir,{recursive:true,force:true})}
});

const {newProgress,recordProgress,progressStalled,verificationFingerprint,verificationSuites,validCachedSuite}=require('./controller.cjs');
test('phase budget ignores token churn and distinct completed tools count as progress',()=>{
 const p=newProgress('T0-research',0),event=(id,title,status,now,kind='execute')=>recordProgress(p,'session/update',{update:{sessionUpdate:'tool_call_update',toolCallId:id,title,status,kind}},now);
 for(let i=1;i<20;i++)recordProgress(p,'session/update',{update:{sessionUpdate:'agent_thought_chunk',text:'thinking'}},i*60000);
 assert.equal(progressStalled(p,19*60000),false);
 assert.equal(progressStalled(p,20*60000),true);
 event('a','dotnet run --project tests/Dino2.Reactive.Tests','in_progress',20*60000);
 assert.equal(progressStalled(p,35*60000),false);
 event('a','dotnet run --project tests/Dino2.Reactive.Tests','completed',35*60000);
 assert.equal(progressStalled(p,36*60000),false);
 event('b','dotnet run --project tests/Dino2.Reactive.Tests','completed',40*60000);
 assert.equal(progressStalled(p,45*60000),true);
 event('c','edit source','completed',45*60000,'edit');
 assert.equal(progressStalled(p,46*60000),false);
 event('d','dotnet run --project tests/Dino2.Reactive.Tests','completed',50*60000);
 assert.equal(progressStalled(p,56*60000),false);
});
test('verification fingerprint ignores only autonomous bookkeeping and invalidates on code and SDK change',()=>{
 const tree='100644 blob aa\t src/Foo.cs'.replace('\t ','\t'),report='100644 blob bb\tdocs/autonomy/reports/T0-review.json';
 const original=verificationFingerprint(tree,'SDK A');
 assert.equal(original,verificationFingerprint(tree+'\n'+report,'SDK A'));
 assert.notEqual(original,verificationFingerprint(tree.replace('aa','cc'),'SDK A'));
 assert.notEqual(original,verificationFingerprint(tree,'SDK B'));
 assert.notEqual(original,verificationFingerprint(tree+'\n100644 blob cc\tDirectory.Build.props','SDK A'));
 assert.equal(verificationSuites('science').length,5);
});
test('cache accepts only exact successful verification with original log evidence',()=>{
 const dir=fs.mkdtempSync(path.join(os.tmpdir(),'dino-verify-cache-'));
 try{const f=path.join(dir,'suite.log');fs.writeFileSync(f,'PASS');
 const row={ok:true,code:0,fingerprint:'key',suite:'Dino2.Tests',file:f,logHash:require('node:crypto').createHash('sha256').update('PASS').digest('hex')};
 assert.equal(validCachedSuite(row,'key','Dino2.Tests',dir),true);
 assert.equal(validCachedSuite(row,'other','Dino2.Tests',dir),false);
 assert.equal(validCachedSuite({...row,ok:false},'key','Dino2.Tests',dir),false);
 fs.writeFileSync(f,'FAIL');assert.equal(validCachedSuite(row,'key','Dino2.Tests',dir),false);
 }finally{fs.rmSync(dir,{recursive:true,force:true})}
});

test('stale read tool cannot mask a reasoning stall; active scientific command remains protected',()=>{
 const {hasActiveTool}=require('./controller.cjs'),p=newProgress('T0-research',0);
 recordProgress(p,'session/update',{update:{sessionUpdate:'tool_call_update',toolCallId:'stale',title:'read',kind:'read',status:'in_progress'}},60000);
 assert.equal(hasActiveTool(p,20*60000),false);
 assert.equal(progressStalled(p,20*60000),true);
 recordProgress(p,'session/update',{update:{sessionUpdate:'tool_call_update',toolCallId:'long',title:'dotnet run --project tests/Dino2.Reactive.Tests',kind:'execute',status:'in_progress'}},20*60000);
 assert.equal(hasActiveTool(p,80*60000),true);
 assert.equal(progressStalled(p,80*60000),false);
});

// Orchestrator efficiency: shared regressions, retained evidence and deterministic diagnostics.
const efficiency=require('./controller.cjs');
test('regression identities ignore known delivery/control edits, not scientific inputs or distinct failures',()=>{
 const tree='100644 blob aa\tsrc/Dino2.Core/Foo.cs\n100644 blob bb\ttests/Dino2.Reactive.Tests/Program.cs';
 const a=efficiency.regressionTreeKey(tree);
 assert.equal(a,efficiency.regressionTreeKey(tree+'\n100644 blob cc\ttools/autonomy/controller.cjs\n100644 blob dd\tscripts/publish.ps1\n100644 blob ee\tLICENSE'));
 assert.notEqual(a,efficiency.regressionTreeKey(tree.replace('blob aa','blob ff')));
 assert.notEqual(a,efficiency.regressionTreeKey(tree+'\n100644 blob cc\tDirectory.Build.props'));
 const key=efficiency.regressionIdentity({id:'T0'},failedSuite,'FAIL regression',a);
 assert.equal(key,efficiency.regressionIdentity({id:'T1'},{...failedSuite,file:'T1-Dino2.Reactive.Tests-321.log'},'FAIL regression',a));
 assert.notEqual(key,efficiency.regressionIdentity({id:'T0'},failedSuite,'FAIL another failure',a));
 assert.notEqual(key,efficiency.regressionIdentity({id:'T0'},failedSuite,'FAIL regression','different product'));
});
test('new report-only regression shares a pending matching repair without skipping report verification',()=>{
 const a=tasks().map(x=>({...x,status:'pending',step:'verify',round:0}));
 a[0].dependsOn=[];a[0].status='running';
 const h1=planReportRegression(a,a[0],failedSuite,reportDiff,failedSuite.tail,'tree');
 const s={tasks:a,history:[]};applyRegressionHandoff(s,h1);
 const t=a.find(x=>x.id==='T1');t.dependsOn=[];t.status='running';
 const h2=planReportRegression(s.tasks,t,{...failedSuite,file:'T1-Dino2.Reactive.Tests-456.log'},reportDiff.replaceAll('T0-','T1-'),failedSuite.tail,'tree');
 assert.equal(h2.shared,true);assert.equal(h2.repair.id,h1.repair.id);applyRegressionHandoff(s,h2);
 assert.equal(s.tasks.length,7);assert.deepEqual(t.dependsOn,[h1.repair.id]);assert.equal(t.step,'verify');assert.equal(t.status,'pending');assert.equal(t.verification.ok,false);
});
test('migration archives pending duplicate, redirects both reports, retains canonical running task and rejects different evidence',()=>{
 const a=tasks().map(x=>({...x,status:'pending',step:'verify',round:0}));
 a[0].dependsOn=['REG-T0'];a[0].verificationRepair='REG-T0';a[1].dependsOn=['REG-T1'];a[1].verificationRepair='REG-T1';
 const repair=(id,status,step)=>({id,stream:'integration',title:'repair',objective:'repair verified failure',acceptance:['test'],dependsOn:[],status,step,round:0});
 const dup=repair('REG-T1','pending','research'),canonical=repair('REG-T0','running','implement');
 const s={tasks:[dup,canonical,...a],history:[]};
 assert.deepEqual(efficiency.consolidateRegression(s,t=>t.id),[]);
 assert.equal(s.tasks.length,8);
 assert.deepEqual(efficiency.consolidateRegression(s,()=> 'same'),[{duplicate:'REG-T1',canonical:'REG-T0'}]);
 assert.equal(s.tasks.length,7);assert.equal(s.supersededRepairs[0].task.id,'REG-T1');assert.equal(s.tasks.find(t=>t.id==='REG-T0').status,'running');
 assert.equal(s.tasks.find(t=>t.id==='T1').verificationRepair,'REG-T0');assert.deepEqual(s.tasks.find(t=>t.id==='T1').dependsOn,['REG-T0']);
 assert.equal(s.tasks.find(t=>t.id==='T1').step,'verify');
});
test('diagnostic duplicate requires recorded exit, matching code and binaries; background is not a pass',()=>{
 const command='dotnet run --project tests/Dino2.Reactive.Tests -c Release --no-build';
 const m={tests:[],recent:[]};
 const u={status:'completed',rawOutput:{metadata:{status:'running',pid:123,shellID:'sh1'}},content:[{content:{type:'text',text:'Output is streaming to: example.log'}}]};
 efficiency.rememberTool(m,u,{command,input:'A',source:'session.jsonl'},'A','B');
 assert.equal(efficiency.repeatedDiagnostic(m,command,'X','Y',()=>true).kind,'active');
 assert.equal(efficiency.repeatedDiagnostic(m,command.replace(' --no-build',''),'X','Y',()=>true).kind,'active');
 assert.equal(efficiency.repeatedDiagnostic(m,command,'A','B',()=>false),null);
 const pass={status:'completed',rawOutput:{metadata:{status:'completed',exit:0,truncated:false}},content:[{content:{type:'text',text:'PASS group\n1/1 groups passed.'}}]};
 efficiency.rememberTool(m,pass,{command,input:'A',source:'session.jsonl'},'A','B');
 assert.equal(efficiency.repeatedDiagnostic(m,command,'A','B',()=>false).kind,'duplicate');
 assert.equal(efficiency.repeatedDiagnostic(m,command,'X','B',()=>false),null);
 assert.equal(efficiency.repeatedDiagnostic(m,command,'A','Y',()=>false),null);
 assert.equal(efficiency.repeatedDiagnostic(m,command,'A',null,()=>false),null);
 const changed={tests:[],recent:[]};
 efficiency.rememberTool(changed,pass,{command,input:'A'},'C','B');
 assert.equal(efficiency.repeatedDiagnostic(changed,command,'C','B',()=>false),null);
});
test('diagnostic guard is limited to known safe numerical commands; not alternate arbitrary commands',()=>{
 assert.equal(efficiency.diagnosticCommand({command:'dotnet run --project tests/Dino2.Reactive.Tests -c Release --no-build -- --two-zone-thermo-only'}),'dotnet run --project tests/Dino2.Reactive.Tests -c Release --no-build -- --two-zone-thermo-only');
 assert.equal(efficiency.diagnosticCommand({command:'dotnet run --project tests/Unknown'}),null);
 assert.equal(efficiency.diagnosticCommand({command:'dotnet run --project tests/Dino2.Reactive.Tests; echo hi'}),null);
 assert.equal(efficiency.diagnosticCommand({command:'dotnet run --project tests/Dino2.Reactive.Tests -- --thermo-diagnostics output'}),null);
});
test('local recovery is bounded and does not grant the denied permission or consume a technical round',()=>{
 const command='Get-ChildItem C:\\dino2\\tests | Select-Object Name';
 assert.equal(efficiency.recoverableReadDenial(command),true);assert.equal(allowed({kind:'execute',rawInput:{command}},[],true),false);
 assert.equal(efficiency.recoverableReadDenial('Remove-Item C:\\dino2'),false);
 const t={step:'research',round:1};const err=Object.assign(Error('safe alternate read'),{code:'ACP_LOCAL_RECOVERY'});
 assert.equal(efficiency.localRecovery(t,err),true);assert.equal(t.round,1);assert.equal(t.step,'research');
 assert.equal(efficiency.localRecovery(t,err),false);
 assert.equal(efficiency.localRecovery(t,Object.assign(Error('new reason'),{code:'ACP_LOCAL_RECOVERY'})),true);
 assert.equal(efficiency.localRecovery(t,Object.assign(Error('third reason'),{code:'ACP_LOCAL_RECOVERY'})),false);
});
test('phase hard yield respects active tools while stopping endless unique reads',()=>{
 const p=efficiency.newProgress('T0-research',0);
 assert.equal(efficiency.progressBudgetExhausted(p,40*60000),false);
 assert.equal(efficiency.progressBudgetExhausted(p,41*60000),true);
 efficiency.recordProgress(p,'session/update',{update:{sessionUpdate:'tool_call_update',toolCallId:'active',kind:'execute',status:'in_progress',title:'dotnet run'}},40*60000);
 assert.equal(efficiency.progressBudgetExhausted(p,41*60000),false);
});
