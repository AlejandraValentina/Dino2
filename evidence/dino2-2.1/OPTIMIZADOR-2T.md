# Optimizador de diseño 2T

## Implementado

API de núcleo `Dino2.Core.TwoStroke.TwoStrokeParetoDesign.Run` y CLI `--design-2t-pareto`. Reutiliza `TwoStrokeStudy` para definir uno o dos parámetros con una grilla discreta, como puertos, longitud de escape, volumen de cárter y ramas 1D aplicables. El solver calcula una curva por configuración. Admite 2–6 objetivos: potencia/par pico o medio, eficiencia de atrapamiento, eficiencia de barrido y masa fresca neta perdida por escape. Potencia, torque y eficiencias se maximizan; la pérdida fresca se minimiza. Los resultados registran vector, score, exclusión, estado y frente. El proyecto se lee sin modificarlo.

## Verificación

```powershell
dotnet build tests/Dino2.TwoStroke.Tests/Dino2.TwoStroke.Tests.csproj -c Release --no-restore
dotnet run --project tests/Dino2.TwoStroke.Tests/Dino2.TwoStroke.Tests.csproj -c Release --no-build -- --2t-pareto-design
dotnet run --project src/Dino2.Cli -c Release -- --design-2t-pareto evidence/dino2-2.1/pareto-example-request.json artifacts/pareto.json
```

Prueba focalizada final: tres casos (base y stinger 120/140 mm), todos elegibles, frente `[0,1,2]`, código 0. Registro `phase2-pareto-approved.*`. Prueba CLI: tres curvas completas de 4.000–6.000 rpm, frente `[0,1]`, código 0; `phase6-cli-atomic.*`. Al repetir contra el mismo destino, la CLI devuelve 1 y conserva el SHA-256 previo (`phase6-cli-collision.*`). El JSON de salida permanece bajo `artifacts/`.

Los registros `phase2-pareto.*`, `phase2-pareto-final.*` y `phase6-cli.*` son intentos anteriores conservados. Algunos usaron una aserción insuficiente y otros pasaron 0,12–0,14 como si `StingerLength` estuviese en metros. No cuentan como aprobación; la solicitud vigente especifica milímetros.

## Límites

Es búsqueda exhaustiva discreta, no global continua/adaptativa. Hereda máximo 96 variantes y dos ejes; no incluye checkpoint, reanudación, perturbaciones robustas automáticas, límites de fabricación ni editor Desktop. Los resultados son predicciones del modelo, no recomendaciones experimentales.
