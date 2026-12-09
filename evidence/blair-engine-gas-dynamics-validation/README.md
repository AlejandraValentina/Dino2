# P2/P3 — Influencia de conductos y preparación Cartwright 125

Evidencia de la investigación A–D posterior a P0/P1
(`evidence/blair-gas-dynamics-validation/`). Sin cambios en el solver ni en
defectos históricos; el banco termodinámico de barrido (Codex) no se toca.

## Contenido

- `03-informe.md` — respuestas 1–7, clasificadas por subsistema (fricción de
  pared, boca, Cartwright, Cd), con tablas cuantitativas.
- `run_factorial.py`, `results.csv`, `analyze_factorial.py` — factorial X30
  Senior (8500/11500/13500 rpm): rugosidad de escape/admisión, boca
  radial/reactiva, interacción. `run_transfers.py`, `transfers-results.csv` —
  fricción en transfers 1D (config. root-cause).
- `MouthBench/` — banco aislado de bocas: `qubsp-radial` (QUB-SP con boca
  radial) y `reactive-probe` (guarda de dominio lineal). Salidas en
  `mouth-reactive-probe.txt`.
- `cartwright-125-ficha.md` — ficha independiente del Cartwright 125 (§5.5.2):
  spec / assumed-Blair / unknown separados, topes de dominio de Dino.
- `cartwright-digitized.csv` — nudos digitalizados (Figs. 5.28/5.29 a
  11740 rpm por marcadores; Fig. 5.32 medida @100 mm y Fig. 5.33 cilindro,
  manuales con σ declarada; curvas calculadas de Blair excluidas).
- `build_cartwright.py`, `cartwright-base.json`, `runs/` — caso ejecutable
  congelado a 11740 rpm y sensibilidades etiquetadas (nunca ajustadas a las
  figuras de evaluación). `run_cartwright.py`, `cartwright-results.csv`.
- `cd_bench.py`, `cd-conversion-results.csv` — replay GPB estacionario que
  verifica la reducción Cda/Cdi de Blair (A2.3) y cuantifica Cdis implícito;
  base para convertir mapas al contrato de Dino sin copiar definiciones.

## Reproducir

```powershell
& "python" evidence/blair-engine-gas-dynamics-validation/run_factorial.py A1 A2 A3 B BX
& "python" evidence/blair-engine-gas-dynamics-validation/run_cartwright.py base
& "python" evidence/blair-engine-gas-dynamics-validation/cd_bench.py
dotnet build evidence/blair-engine-gas-dynamics-validation/MouthBench/MouthBench.csproj -c Release
& evidence/blair-engine-gas-dynamics-validation/MouthBench/bin/Release/net10.0/Dino2.TwoStroke.Tests.exe qubsp-radial
& evidence/blair-engine-gas-dynamics-validation/MouthBench/bin/Release/net10.0/Dino2.TwoStroke.Tests.exe reactive-probe
```

Requiere el CLI de Dino2 compilado en Release (`src/Dino2.Cli`) y Python con
numpy/scipy. Las corridas X30 tardan ~12 s/punto (radial ~110 s).
