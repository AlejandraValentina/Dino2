# Fase 1: protección de rutas y recuperación

Rama `feature/dino2-1.7.1-hardening`; base `b84d9df7084f901eca54fa96bcb1685475cc8e87`.

## Cambios

- `OutputPathGuard` compara rutas normalizadas, resuelve directorios/reparse points y compara IDs físicos Win32 (volumen + índice), incluidos hard links.
- El CLI del optimizador valida solicitud, proyecto, checkpoint y resultado antes de modificar salidas. Toma leases exclusivos por ruta estable y por identidad física; un segundo proceso no puede adquirir el mismo destino mientras el primer reemplazo está activo.
- Escrituras JSON siguen siendo temporales y atómicas. El resultado se publica antes de avanzar el checkpoint; un fallo de resultado conserva el checkpoint previo.
- `HighTorqueLimitedLowLoss` requiere una curva base completa y convergida. En revalidación, la base se vuelve a simular con la misma malla ×1/×2/×4 que cada comparación.

## Evidencia reproducible

Desde `C:\dino2`:

```powershell
dotnet build Dino2.slnx -c Release --no-restore /m:1 /nodeReuse:false
dotnet tests/Dino2.Tests/bin/Release/net10.0/Dino2.Tests.dll --output-paths
dotnet tests/Dino2.Tests/bin/Release/net10.0/Dino2.Tests.dll --design-core
```

Resultados observados: compilación Release con 0 advertencias y 0 errores; el fixture aislado indicó `hard-link=verified`, `junction=verified`, ambos symbolic links `unavailable` y `concurrent-lease=verified`; pruebas del motor de diseño 38/38. Windows rechazó crear enlaces simbólicos en este entorno; esa cobertura queda pendiente, sin inferencia de aprobación.

Recuperación de checkpoint ejecutada con `examples/4t-400cc.json` mediante `low-loss-request.json`: se pausó tras 2/6 evaluaciones (código 3), se intentó reanudar hacia un directorio para forzar fallo de publicación (código 1), el SHA-256 del checkpoint permaneció idéntico y una reanudación posterior al archivo válido terminó con código 0 y 6/6 evaluaciones. El CLI conserva el error de acceso en stderr.

La repetición final del caso `HighTorqueLimitedLowLoss` completó 6/6 evaluaciones y emitió `DiscretizationSensitive` con banda `5.188655094201522E-05 N·m` entre escalas. Se registra como resultado de sensibilidad a discretización numérica; no es una excepción ni un fallo de programación. Este resultado tampoco equivale a validación experimental.

Logs detallados locales: `artifacts/dino2-1.7.1/path-isolated-final.log`, `design-core-after-hardening.log`, `checkpoint-recovery/` y `high-torque-revalidation-final.log`.

## Límites de esta fase

Los hard links y junctions están verificados; los symbolic links no se pudieron crear. La adquisición exclusiva se comprobó dentro del mismo proceso mediante handles incompatibles de Windows, además del flujo CLI de pausa/fallo/recuperación. No se ejecutó regresión integral en esta fase.
