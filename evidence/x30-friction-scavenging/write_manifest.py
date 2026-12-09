from __future__ import annotations
import hashlib, json, subprocess
from pathlib import Path

HERE=Path(__file__).resolve().parent
ROOT=HERE.parents[1]
def sha(path: Path): return hashlib.sha256(path.read_bytes()).hexdigest()
files={p.relative_to(HERE).as_posix():sha(p) for p in sorted(HERE.rglob('*'))
       if p.is_file() and p.name!='manifest.json' and '__pycache__' not in p.parts}
source_files=['src/Dino2.Core/TwoStroke/TwoStrokeConfiguration.cs',
 'src/Dino2.Core/TwoStroke/TwoStrokeIntegration.cs',
 'src/Dino2.Core/TwoStroke/MultiTwoStrokeSimulator.cs',
 'src/Dino2.Core/TwoStroke/TwoStrokeCycleEnergy.cs',
 'tests/Dino2.TwoStroke.Tests/Program.cs']
analysis_inputs=['evidence/experimental-validation-13/x30-comparacion.csv',
 'evidence/experimental-validation-13/x30-root-cause/transfer-1d-scavenging-input.json',
 'evidence/experimental-validation-13/x30-root-cause/transfer-1d-scavenging-raw.csv']
payload={'branch':subprocess.check_output(['git','branch','--show-current'],cwd=ROOT,text=True).strip(),
 'base_main':subprocess.check_output(['git','rev-parse','main'],cwd=ROOT,text=True).strip(),
 'implementation_commit':subprocess.check_output(['git','rev-parse','HEAD'],cwd=ROOT,text=True).strip(),
 'sdk':'10.0.404','cli_assembly_sha256':sha(ROOT/'src/Dino2.Cli/bin/Release/net10.0/Dino2.Cli.dll'),
 'source_files':{p:sha(ROOT/p) for p in source_files},
 'analysis_inputs':{p:sha(ROOT/p) for p in analysis_inputs},
 'formulation':'Blair 1996: FMEP[Pa]=105*stroke[m]*rpm, equivalent 3150*mean piston speed[m/s]',
 'artifacts_sha256':files}
(HERE/'manifest.json').write_text(json.dumps(payload,indent=2)+'\n',encoding='utf-8')
print(json.dumps({'branch':payload['branch'],'base_main':payload['base_main'],
 'implementation_commit':payload['implementation_commit'],'files':len(files)},indent=2))
