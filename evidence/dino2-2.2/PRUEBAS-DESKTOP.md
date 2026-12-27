# Pruebas Desktop

El flujo WPF focalizado se ejecuta con:

```powershell
dotnet run --project tests/Dino2.Desktop.Tests -- --2t-optimizer evidence/dino2-2.2
```

Comprueba las pestanas integradas, ejecuta una busqueda, guarda checkpoint, selecciona candidato Pareto, invoca verificacion refinada y aplica B. Comprueba que A permanezca disponible y B cambie. Resultado: `2T_PARETO_DESKTOP=PASS campaign=run,checkpoint,compare,apply-as-B`; el barrido inicial de 3 candidatos tomo 48.0 s en este equipo. La verificacion ejecuto resoluciones x1/x2/x4 con el solver real.

La reapertura desde checkpoint, exportacion, comparacion y capturas se repiten sin volver a resolver con `--2t-optimizer-artifacts`: `2T_PARETO_ARTIFACTS=PASS reopened-checkpoint=1 csv=1 screenshot=1`. Artefactos: `optimizador-2t-plan.png`, `optimizador-2t-frente.png`, `optimizador-2t-variante-b.png`, `pareto-2t.csv` y `desktop-pareto-checkpoint.json`.
