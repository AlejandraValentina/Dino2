# Fase 2: elegibilidad del objetivo y verificación numérica

## Corrección verificada

El evaluador 4T calculaba `ObjectiveValue.LowMarginNm` para `HighTorqueLimitedLowLoss` pero descartaba su exclusión al crear `DesignEvaluation`. Por eso algunos candidatos fuera del límite seguían entrando al Pareto. La corrección preserva puntuación y causa, pero marca el candidato inviable si su margen de pérdida de torque es negativo. La revalidación ahora distingue una violación estable (`Infeasible`) de un margen que cruza cero dentro de la banda empírica (`DiscretizationSensitive`). El texto de la UI separa ambos conceptos.

La semántica del checkpoint cambió y el motor quedó en `opt-02-design-v3`. Un checkpoint v2 fue rechazado explícitamente: `Checkpoint incompatible: versión opt-02-design-v2 ≠ opt-02-design-v3`.

## Ejecución reproducible

```powershell
dotnet build Dino2.slnx -c Release --no-restore /m:1 /nodeReuse:false
dotnet tests/Dino2.Studies.Tests/bin/Release/net10.0/Dino2.Studies.Tests.dll
dotnet tests/Dino2.Tests/bin/Release/net10.0/Dino2.Tests.dll --design-core
dotnet tests/Dino2.FourStroke.Tests/bin/Release/net10.0/Dino2.FourStroke.Tests.dll
dotnet tests/Dino2.TwoStroke.Tests/bin/Release/net10.0/Dino2.TwoStroke.Tests.dll
dotnet tests/Dino2.Tests/bin/Release/net10.0/Dino2.Tests.dll --wizard
```

Resultados: build con 0 advertencias/errores; estudios 7/7; optimizador 38/38; 4T 25/25; suite 2T terminó exitosamente con cobertura de geometría, malla, reed, conservación, barrido, periodicidad, variantes, límites y archivos; Wizard 21/21.

La repetición CLI del caso de optimización 4T (`examples/4t-400cc.json`, seed 20261221, seis evaluaciones, banda baja 1000–3000 RPM, banda alta 4000–6000 RPM y pérdida permitida de 2 N·m) terminó con Pareto `[2]`. Candidatos 4 y 5 quedaron `Infeasible` por exceder la pérdida baja permitida; candidato 2 fue revalidado como `Superior`, con banda observada `3.29097e-05 N·m` entre escalas. Repetición de contraste en `Studies` conserva un caso con margen alternante como `DiscretizationSensitive`; significa que el contraste no queda resuelto a la precisión de malla ensayada. Es un resultado científico, no un fallo de test ni una excepción del solver.

Logs focalizados más recientes: `artifacts/dino2-1.7.1/recheck-studies.log`, `recheck-design-core.log`, `recheck-four-stroke.log`, `recheck-two-stroke.log`, `recheck-wizard.log` y `high-torque-verified/`.

## Lectura científica

Los resultados de balances cerrados, referencias analíticas, refinamientos y bancos de componentes verifican ecuaciones e implementación en sus dominios ensayados. No prueban capacidad predictiva universal del motor. La documentación existente mantiene como no determinada la validación experimental del conjunto 4T; los contrastes de puertos 2T contra Blair/QUB-SP están condicionados por geometría, apertura y coeficientes identificables. Ver [protocolo de validación](../../docs/validacion-experimental.md), [validación de dinámica de gases](../blair-gas-dynamics-validation/02-informe.md) y [límites de barrido Blair](../blair-scavenging-model/INFORME.md).
