# Diagnóstico físico y línea base Dino2 1.9

## Base reproducida

Rama `feature/dino2-1.9-physics-accuracy`, base exacta `21ef0a8fd1d3e838734d64f765ecc1593b325f5f` (Dino2 1.8.0). Antes de cambios físicos se compiló `Dino2.slnx` en Release con .NET 10.0.16, 0 advertencias y 0 errores. Se reprodujeron ambas campañas desde el ejecutable del CLI; salida y stderr se guardaron por separado bajo `artifacts/dino2-1.9/baseline/` (artefactos locales ignorados por Git).

```powershell
dotnet build Dino2.slnx -c Release
dotnet src/Dino2.Cli/bin/Release/net10.0/Dino2.Cli.dll --experimental tcc-iii . artifacts/dino2-1.9/baseline/tcc.json
dotnet src/Dino2.Cli/bin/Release/net10.0/Dino2.Cli.dll --experimental x30 . artifacts/dino2-1.9/baseline/x30.json
```

Las dos salidas reportaron el commit de compilación `21ef0a8...`, árbol limpio, código de salida 0. Los resúmenes por punto se conservan en [`tcc-iii-baseline-1.8.csv`](tcc-iii-baseline-1.8.csv) y [`x30-baseline-1.8.csv`](x30-baseline-1.8.csv). Las cifras mantienen exactamente las observaciones originales; no se recentraron ni filtraron.

| Caso | Observable | N válido | RMSE | MAE | Sesgo sim−obs | Diagnóstico |
|---|---|---:|---:|---:|---:|---|
| TCC-III, arrastre | Presión [bar] | 1440 | 0,248547 | 0,101995 | +0,093110 | Error mayor en compresión/expansión; pico +1,094705 bar y +0,5° respecto a la traza. Refinamiento previo cambia como máximo 0,0006123 bar. |
| X30 Senior | Potencia [kW] | 19 | 7,061822 | 6,504637 | −6,504637 | Déficit y régimen del pico desplazado. Curva digitalizada ya usada durante desarrollo. |
| X30 Junior | Potencia [kW] | 15 | 7,021757 | 6,704170 | −6,704170 | Cuatro puntos 14.000–15.500 rpm se rechazan por residual al encendido 0,30057–0,32401, fuera del dominio 0–0,30. |

## Descomposición de causas y calidad de evidencia

| Término solicitado | Evidencia actual | Estado causal |
|---|---|---|
| Masa fresca, eficiencia volumétrica, barrido y atrapamiento | El X30 informa masa y eficiencias simuladas; no hay medida sincronizada disponible. El contraste previo de transferencias/mezcla cambia fuerte la predicción y también invierte el error en zonas del mapa. | Sensible, no identificado experimentalmente. |
| Cortocircuito, gases residuales y composición retenida | El modelo de zonas y sus balances contabilizan trazador/especies; la figura X30 no da composición ni trapping experimental por régimen. | Modelo verificable internamente; contraste experimental pendiente. |
| Presión/temperatura de combustión, velocidad/duración, CA10/50/90 | TCC es motored, sin combustión. X30 no tiene presión angular. El caso Junior alto excede la correlación configurada de residual. | No se puede atribuir el déficit de potencia a combustión usando esos casos. |
| Trabajo indicado, bombeo y fricción | TCC permite trabajo de arrastre y contraste de presión; X30 publicado es potencia de banco, pero pérdidas internas, accesorios y montaje del escape no están identificados con suficiente detalle. | En X30 no separable con datos actuales. |
| Transferencia térmica | TCC es sensible a la pared, pero el ajuste de pared y Cd se correlaciona; la pared externa no equivale a la superficie interna. | No identificada. |
| Admisión/escape y ondas | La variante 1D reduce el RMSE X30 en una hipótesis, pero desplaza la forma y sobrepredice varios regímenes. El escape interno completo y contornos pulsantes no están reconstruidos. | Principal incertidumbre de modelo/entrada; sin causa única. |
| Error de implementación | 4T pseudoaire calculaba `combustible = masa_aire/(AFR+1)`, aunque el trazador `FreshMassKg` contiene aire fresco. | Confirmado y corregido en 1.9; prueba focalizada antes/después en `Dino2.FourStroke.Tests`. |

El error 4T anterior reduce el combustible calculado en el factor `AFR/(AFR+1)` frente a `masa_aire/AFR`; a AFR 14,7 equivale a 6,37 % menos combustible. No explica los resultados X30 2T ni el TCC motored, que permanecen iguales bajo este cambio. La corrección no se vende como reducción de esos RMSE.

## Interpretación

Conservación, periodicidad y refinamiento son **verificación numérica**. El contraste TCC es una traza de origen experimental con sesión/contornos incompletos; X30 es una figura digitalizada que ya participó en desarrollo. Ninguno constituye una evaluación experimental independiente de predicción. El balance de potencia sigue incompleto por falta de mediciones de masa atrapada, presión pulsante y pérdidas mecánicas sincronizadas.
