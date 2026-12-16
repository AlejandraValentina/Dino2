# Regresión y verificación integral

Fecha: 2026-12-16. Rama `feature/dino2-1.4-multicylinder`. Comparación contra el commit base `53c433d` y el árbol 1.4 consolidado `82671b8` con los cambios finales de benchmark/verificación presentes.

## Investigación del grupo lento

La prueba señalada como prolongada era `Physical campaigns calibrate active 0D and ports-v4 Cd map nodes through the solver`. `Network wall heat comes from integrated cylinder traces`, que aparecía justo antes durante la salida parcial, sí pasa rápidamente. La calibración larga ejecuta simulaciones periódicas y ajuste sobre modelos físicos.

Se construyó `tests/Dino2.Tests` en Release por separado en ambos árboles con .NET SDK 10.0.100, y se ejecutó el mismo comando `dotnet run --project tests/Dino2.Tests -c Release --no-build`. Los 61 grupos pasaron en ambos casos:

| Árbol | Build Release | Prueba Dino2.Tests | Resultado |
|---|---:|---:|---|
| Baseline `53c433d` | 5.62 s | 372.39 s | 61/61, exit 0 |
| Actual `82671b8` + cambios finales | 5.49 s | 372.52 s | 61/61, exit 0 |

La diferencia medida de ejecución es 0.13 s (0.035%). La demora de alrededor de 6 min es costo histórico reproducible de la calibración; no se observó una regresión atribuible a 1.4. Los archivos `runs/regression-baseline-Dino2.Tests.log` y `runs/regression-current-Dino2.Tests.log` conservan salidas y tiempos.

## Verificación integral final

Se ejecutó `pwsh -NoLogo -NoProfile -File scripts/verify.ps1` sin omitir Desktop. El script ahora registra la duración de cada etapa con `VERIFY_STAGE_SECONDS` y mantiene las mismas suites, orden y condiciones de error. Log completo: `runs/verify-final.log`.

| Etapa | Tiempo (s) | Resultado |
|---|---:|---|
| Build Release de solución | 19.30 | 0 advertencias, 0 errores |
| `Dino2.Tests` | 370.88 | 61/61 |
| `Dino2.FourStroke.Tests` | 17.24 | 25/25 |
| `Dino2.Reactive.Tests` | 108.99 | 17/17 |
| `Dino2.Studies.Tests` | 12.01 | 7/7 |
| `Dino2.TwoStroke.Tests` | 67.26 | Aprobado |
| `Dino2.TwoStroke.Tests --stage10` | 72.10 | Periódicos 1–4 cilindros y balances aprobados |
| `Dino2.Multicylinder.Tests` | 40.68 | Aprobado |
| `Dino2.Desktop.Tests` | 231.39 | Desktop smoke, 4T, 2T, multi y shell aprobados |
| Reproducción CLI Otto | 1.00 | Aprobada |
| Reproducción CLI 4T | 1.45 | Aprobada |
| Reproducción CLI 2T | 13.93 | Aprobada |

Duración total observada: 956.66 s; exit code 0. Además de la regresión histórica, la aceptación específica 1.4, los benchmarks 1/2/4/6/8/12/16 y la usabilidad V12/W12 están en los logs, CSV, proyectos guardados y capturas referenciados por este directorio.

La regresión verifica compatibilidad numérica y funcional del software; no constituye validación experimental de predicción absoluta. No se desactivó ni eliminó ninguna prueba lenta.
