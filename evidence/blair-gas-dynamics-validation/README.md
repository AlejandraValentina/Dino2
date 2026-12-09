# Blair gas-dynamics validation (P0/P1) — evidencia

Estudio independiente de la capacidad predictiva de la dinámica de gases 2T
de Dino2 contra Blair (1996), cap. 2, sin modificar el solver. No interfieres
con el banco termodinámico de barrido de Luna (`src/Dino2.Core/TwoStroke/Blair1990*`,
`evidence/blair1990-*`): este trabajo vive solo aquí y solo *llama* a
componentes existentes de `Dino2.Core`.

## Contenido

- `01-documentacion-blair.md` — extracción fiel de Tablas 2.16/2.17 (§§2.16–2.17)
  y del banco QUB-SP (§2.19): ecuaciones GPB, convenciones (G5/G7/G17, p₀),
  geometría, apertura, Cd (Fig. 2.27), escalares medidos vs calculados,
  inconsistencia interna del inflow detectada.
- `02-informe.md` — conclusiones clasificadas (verificado / contrastado /
  deficiencias / diferencias de formulación / incertidumbre / cambios).
- `gpb_boundary.py` + `p0-results.csv` — replay independiente del sistema
  polinómico GPB (9 casos; error ≤0,25 % en caudal).
- `DinoBench/` — harness C# aislado (fuera de la solución; referencia solo a
  `Dino2.Core`). Modos: `boundary` (P0 lado Dino), `qubsp` (P1 transitorio
  QUB-SP sin motor), `probe`/`probe2` (sondas de puerto).
- `p0-dino-results.csv` — salida del modo `boundary`.
- `qubsp-out-base.csv`, `qubsp-in-base.csv` — trazas base (τ=8 ms, Cd=0,85,
  sin fricción de pared). `qubsp-out-rough.csv`, `qubsp-in-rough.csv` —
  casos con rugosidad 20 µm usados en la comparación con trazas digitalizadas.
- `qubsp-sensitivity.csv` — rejilla τ×Cd×forma×malla×esquema×rugosidad
  (`sensitivity.py` + `append_roughness.py`; T_final por identidad de gas ideal).
- `digitize_traces.py`, `fig229-station1-outflow-digitized.csv`,
  `fig232-station1-inflow-digitized.csv` — digitalización por píxeles de las
  Figs. 2.29/2.32 (superposición medido+calculado impresa), σ declarada.

## Reproducir

Requiere SDK .NET 10 (`.tools/dotnet` si existe; si no, `dotnet` del sistema
con SDK 10) y Python (numpy/scipy/Pillow/PyMuPDF):

```powershell
& "python" evidence/blair-gas-dynamics-validation/gpb_boundary.py --p0 101325 --out evidence/blair-gas-dynamics-validation/p0-results.csv
dotnet build evidence/blair-gas-dynamics-validation/DinoBench/DinoBench.csproj -c Release
& evidence/blair-gas-dynamics-validation/DinoBench/bin/Release/net10.0/Dino2.TwoStroke.Tests.exe boundary
& evidence/blair-gas-dynamics-validation/DinoBench/bin/Release/net10.0/Dino2.TwoStroke.Tests.exe qubsp --case out --tau-ms 7 --cd 0.75 --rough-um 20 --out evidence/blair-gas-dynamics-validation/qubsp-out-rough.csv
& "python" evidence/blair-gas-dynamics-validation/digitize_traces.py
& "python" evidence/blair-gas-dynamics-validation/sensitivity.py
```

Notas: el nombre de ensamblado del harness (`Dino2.TwoStroke.Tests`) solo
concede acceso a internos de `Dino2.Core` vía `InternalsVisibleTo`; el
proyecto no forma parte de `Dino2.slnx` ni altera ningún comportamiento.
Las trazas QUB-SP de Blair son de 1996: las figuras superponen medición y
simulación GPB; aquí se digitaliza la superposición impresa y se valida
contra los escalares del texto.
