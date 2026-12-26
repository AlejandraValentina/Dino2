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

Este resultado es un límite del cierre del harness: se registran 51 checks aprobados, pero no un código de salida natural. No se presenta como ejecución íntegra del proceso Desktop.

La evidencia visual histórica del repositorio contiene tamaños y DPI distintos en `artifacts/verification/`; no se volvió a capturar ni a atribuir como parte de esta fase.
