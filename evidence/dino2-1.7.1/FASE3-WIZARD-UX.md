# Fase 3: asistente y flujo de escritorio

## Wizard

Comprobación focalizada:

```powershell
dotnet tests/Dino2.Tests/bin/Release/net10.0/Dino2.Tests.dll --wizard
```

Resultado: 21/21 grupos. Se verificaron creación 2T/4T, validación progresiva y puerta final, procedencia medida/estimada/manual, edición, navegación atrás/adelante, serialización, restauración, escritura atómica y recuperación tras error. No se cambió el comportamiento del wizard en esta fase porque la suite focalizada no reprodujo un defecto.

Repetición durante el cierre de fases 2 y 3: 21/21 grupos, proceso terminado con código 0; log local `artifacts/dino2-1.7.1/recheck-wizard.log`.

## Desktop

```powershell
dotnet tests/Dino2.Desktop.Tests/bin/Release/net10.0-windows/Dino2.Desktop.Tests.dll
```

Resultado: el proceso imprimió `51/51 4T desktop checks passed.` y no terminó su proceso de forma autónoma. Tras comprobar que la suite había finalizado se cerró el proceso que seguía vivo. Los 51 checks cubren flujo A/B, edición, invalidación de resultados, cancelación, proyectos, trazas y modelos de conductos. Esta ejecución es evidencia de checks de Desktop, no prueba manual de todos los tamaños/DPI ni certifica una sesión interactiva completa.

La etapa focalizada de sobrealimentación de escritorio también se ejecutó desde un build Release fresco con `--supercharging-desktop artifacts/dino2-1.7.1/repro-supercharging-desktop-built`. Pasó Roots/intercooler, centrífugo, turbo, reapertura y exportación; el caso 2T informó régimen periódico, acoplamiento convergido, 20.27 W de potencia de eje y 198.53 W de calor extraído. El test ahora imprime el estado de UI, solver y sobrealimentación solo si vuelve a fallar.

La primera regresión integral falló una vez en la aserción 2T Roots+intercooler; una repetición focalizada desde build fresco pasó. La regresión integral final ejecutada desde un PowerShell hijo con stdout y stderr capturados por separado terminó con código 0 y pasó esa misma aserción. Con redirección global `*>`, PowerShell 5.1 convierte el aviso histórico de CLI.2T en `NativeCommandError` antes de observar el código del CLI; esa forma de captura no debe usarse para juzgar la regresión. El aviso se mantuvo y CLI.2T terminó con código 0 en el cierre final.

El proceso histórico general de Desktop imprimió `51/51 4T desktop checks passed.` pero no terminó por sí solo; esa ejecución no se presenta como código de salida natural. Las capturas históricas en `artifacts/verification/` no se atribuyen como evidencia nueva de esta fase.

La evidencia visual histórica del repositorio contiene tamaños y DPI distintos en `artifacts/verification/`; no se volvió a capturar ni a atribuir como parte de esta fase.
