# Diagnóstico de base reproducido

## Procedimiento

Checkout verificado: rama `feature/dino2-1.8-scientific-validation`, commit `1fe6d61803b06653c4a937cf3b106ddf24504f6a`. Se compiló el CLI del mismo árbol y se comprobaron los campos de identidad de compilación en ambas salidas.

```powershell
dotnet build src/Dino2.Cli -c Release --no-restore
dotnet src/Dino2.Cli/bin/Release/net10.0/Dino2.Cli.dll --experimental tcc-iii . artifacts/dino2-1.8-baseline-1fe/tcc-rebuilt.json
dotnet src/Dino2.Cli/bin/Release/net10.0/Dino2.Cli.dll --experimental x30 . artifacts/dino2-1.8-baseline-1fe/x30-rebuilt.json
```

El build terminó con 0 advertencias y 0 errores. Los JSON son artefactos ignorados localmente; el resumen y salida están en `../../artifacts/dino2-1.8-baseline-1fe/` en esta ejecución.

## Resultados exactos

### TCC-III

- N = 1440; presión RMSE = 0,24854715692988819 bar; MAE = 0,10199528216221586 bar; sesgo simulado menos observado = +0,09310976242436488 bar.
- Pico observado = 18,2665 bar; calculado = 19,361204641250527 bar; error +1,094704641250527 bar y fase +0,5 CAD.
- Máximo cambio puntual reportado por refinamiento = 0,0006122614873 bar.
- Sensibilidades ya archivadas: refinado 0,24855821063868513 bar RMSE; adiabático 0,6800445820759259; pared externa 0,23516369482303534; Cd 0,60: 0,2788206971523129; Cd 0,80: 0,22189258978095677.
- Los errores se concentran en compresión/expansión: 0,3665/0,4756 bar RMSE en el particionado de `continuacion-focalizada.md`, frente a 0,0186/0,0241 bar para admisión/escape.

### X30

| Serie | N usado | RMSE kW | MAE kW | Sesgo sim−banco kW |
|---|---:|---:|---:|---:|
| Senior | 19 | 7,061821580558404 | 6,504637253678654 | −6,504637253678654 |
| Junior | 15 | 7,021757458341652 | 6,704170051967864 | −6,704170051967864 |
| Senior − Junior emparejados | 15 | 1,2156619724373945 | 1,0463640899028583 | +0,23505397323961438 |

Pico Senior calculado previamente: 11.000 rpm, 12,748 kW; referencia digitalizada: 11.500 rpm, 21,345 kW. En Junior, cuatro puntos (14.000–15.500 rpm, paso 500) se excluyen del ajuste porque el residual al encendido (0,30057–0,32401) excede el dominio configurado `0–0,30`. La salida registra la exclusión, no una falla física corregida.

## Interpretación

La presión TCC es numéricamente estable respecto a la malla probada, pero mantiene desacuerdo de presión cerrada. Esto hace menos probable que ese error sea dominado por la resolución de aquella prueba; no identifica el modelo térmico ni los contornos. X30 mantiene un sesgo negativo y una curva/pico desplazados. El RMSE de Senior publicado en la literatura no se compara como umbral porque procede de otro código, datos y calibración. Ambos diagnósticos se etiquetan `NOT VALIDATED` para predicción independiente.

## Campaña de calibración de mapa Cd: reproducción aislada

La prueba independiente `dotnet run --project tests/Dino2.Tests/Dino2.Tests.csproj -c Release --no-build -- --int-04-campaign` terminó en 1577,485 s (26:17,485), exit code 0: `PASS Physical campaigns calibrate active 0D and ports-v4 Cd map nodes through the solver`, 1/1 grupos. El marginal ports-v4 tomó 1366,616 s (22:46,616); el callback de evaluación 3 se emitió a 771,218 s y quedó trabajo posterior sin callbacks de búsqueda. Ver `CALIBRACION-ETAPAS.csv`.

La suite completa anterior se interrumpió al llegar a este grupo por la misma duración sin progreso granular. La reproducción aislada demuestra latencia de una prueba costosa, sin deadlock y con finalización exitosa. No se cambiaron tolerancias, presupuesto ni ecuaciones.



## Incidencia historica PowerShell: advertencia CLI.2T

Se inspeccionaron artefactos MSI locales: `artifacts/dino2-1.7-manual-b84d9df7/verify-full.log` y `progress.log` (no se asume que esten en Git). El log completo termina tras `VERIFY_STAGE_SECONDS name=CLI.4T`; no contiene marcador CLI.2T ni un exit code nativo. El controlador registro `FAILED LEGACY / NO PREDICTIVO - contorno ausente en el archivo historico` en `progress.log` a las 10:00:17 -03:00. La cadena coincide con la primera advertencia escrita por `WriteTwoStrokeNotices` a stderr para el contorno historico ausente.

Reproduccion actual sin silenciar advertencias:

```powershell
dotnet run --project src/Dino2.Cli -c Release --no-build -- --2t examples/2t-125cc.json artifacts/dino2-1.8/cli2t-isolated/curve.csv artifacts/dino2-1.8/cli2t-isolated/angle.csv
```

Exit code nativo 0; 3 regimenes completados y cinco advertencias en stderr. Un controlador PowerShell 5.1 con `$ErrorActionPreference = 'Stop'` imprimio `NATIVE_EXIT_CODE=0` y `PASS isolated CLI.2T PowerShell controller completed`; su exit code fue 0. La regresion integral actual tambien completo CLI.2T en 9,29 s, con las cinco advertencias capturadas por separado y exit code global 0. Evidencia: `REGRESION.log`. La hipotesis queda confirmada para el controlador MSI historico: clasifico stderr como fallo antes de registrar el exit code nativo. No se reproduce con `scripts/verify.ps1` actual ni con el CLI actual; no es un fallo del solver. La politica y las advertencias no se modificaron.
