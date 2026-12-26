# Fase 1: protección de rutas y recuperación

Rama `feature/dino2-1.7.1-hardening`; base `b84d9df7084f901eca54fa96bcb1685475cc8e87`.

## Cambios

- `OutputPathGuard` compara rutas normalizadas, resuelve directorios/reparse points y compara IDs físicos Win32 (volumen + índice), incluidos hard links.
- El CLI del optimizador valida solicitud, proyecto, checkpoint y resultado antes de modificar salidas. Toma leases exclusivos por ruta estable y por identidad física; la prueba inicia un proceso hijo con un lease retenido y confirma que un segundo proceso no puede adquirir el mismo destino.
- Escrituras JSON siguen siendo temporales y atómicas. El resultado se publica antes de avanzar el checkpoint; un fallo de resultado conserva el checkpoint previo.
- `HighTorqueLimitedLowLoss` requiere una curva base completa y convergida. En revalidación, la base se vuelve a simular con la misma malla ×1/×2/×4 que cada comparación.

## Evidencia reproducible

Desde `C:\dino2`:

```powershell
dotnet build Dino2.slnx -c Release --no-restore /m:1 /nodeReuse:false
dotnet tests/Dino2.Tests/bin/Release/net10.0/Dino2.Tests.dll --output-paths
dotnet tests/Dino2.Tests/bin/Release/net10.0/Dino2.Tests.dll --design-core
```

Resultados observados: compilación focalizada Release con 0 advertencias y 0 errores; el fixture aislado indicó `hard-link=verified`, `junction=verified`, ambos symbolic links `unavailable` y `concurrent-lease=same-process+cross-process-verified`. La primera regresión de cierre encontró que el fixture intentaba pasar la ruta DLL al apphost cuando `dotnet run` lo arranca directamente; ese modo no alcanzaba el punto de señalización y el test informó fallo. El fixture ahora distingue apphost de `dotnet` y se ejecutó correctamente desde ambos hosts. Windows no permitió crear enlaces simbólicos en este entorno; esa cobertura queda pendiente, sin inferencia de aprobación. El lease entre procesos se prueba con dos procesos .NET y no solo con dos handles del mismo proceso.

Recuperación de checkpoint ejecutada con `examples/4t-400cc.json` mediante `low-loss-request.json`: se pausó tras 2/6 evaluaciones (código 3), se intentó reanudar hacia un directorio para forzar fallo de publicación (código 1), el SHA-256 del checkpoint permaneció idéntico y una reanudación posterior al archivo válido terminó con código 0 y 6/6 evaluaciones. El CLI conserva el error de acceso en stderr.

`DiscretizationSensitive` es un resultado científico del contraste entre refinamientos: indica que la diferencia observada cambia de escala/signo dentro de la resolución estimada. No es una excepción ni un fallo del test. Para `HighTorqueLimitedLowLoss`, la comprobación posterior de márgenes de restricción distingue este resultado de `Infeasible`, que significa que la pérdida baja incumple el límite de forma estable. Ambos son resultados del modelo y ninguno equivale a validación experimental.

Logs detallados locales (ignorados por Git): `artifacts/dino2-1.7.1/path-cross-process.log`, `checkpoint-recovery-recheck/`, `design-core-after-hardening.log` y `high-torque-revalidation-final.log`.

## Límites de esta fase

Los hard links, junctions y lease concurrente entre procesos están verificados; los symbolic links no se pudieron crear. El flujo CLI de pausa/fallo/recuperación se repitió aisladamente: pausa código 3, error al publicar código 1, SHA-256 del checkpoint idéntico después del error, reanudación código 0 y 6/6 evaluaciones. No se ejecutó regresión integral en esta fase.
