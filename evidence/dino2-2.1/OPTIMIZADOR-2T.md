# Optimizador de diseño 2T

## Implementado

API de núcleo: `Dino2.Core.TwoStroke.TwoStrokeParetoDesign.Run`. Reutiliza `TwoStrokeStudy` para definir de uno a dos parámetros (incluye escape, transfer agregado, volumen de cárter y longitud de ramas 1D aplicables) con grilla discreta. El solver evalúa una curva completa una vez por configuración. Se permiten dos a seis objetivos: potencia/par pico o medio en banda, eficiencia de atrapamiento, eficiencia de barrido y masa fresca neta perdida por escape. Potencia, torque y eficiencias se maximizan; pérdida de mezcla se minimiza. El resultado contiene cada vector, scores, exclusión, estado, frente Pareto y curva/sweep original.

## Verificación

```powershell
dotnet build tests/Dino2.TwoStroke.Tests/Dino2.TwoStroke.Tests.csproj -c Release --no-restore
dotnet run --project tests/Dino2.TwoStroke.Tests/Dino2.TwoStroke.Tests.csproj -c Release --no-build -- --2t-pareto-design
```

Resultado observado: `2T_PARETO_DESIGN=PASS candidates=3 front=0 elapsed_ms=3878.9`, código 0. Incluye línea base y 2 geometrías de stinger a 4.000 rpm; solo la base resultó no dominada en esos objetivos. El registro completo de salida está en `phase2-pareto.stdout.log`, stderr en su archivo separado y código en `phase2-pareto.exitcode.txt`.

## Límites

Esto es una búsqueda de grilla multiobjetivo determinista, no NSGA-II ni una búsqueda global continua. Hereda el límite de 96 variantes y dos parámetros de `TwoStrokeStudy`; no incluye persistencia/checkpoint, reanudación, evaluación escalonada, tolerancias de fabricación ni UI de edición dedicada. El resultado es una selección de candidatos previstos, no una recomendación experimental. El siguiente incremento debe integrar el request JSON en CLI/Desktop y persistir campaña, restricciones y sensibilidad; no se presenta como completado.
