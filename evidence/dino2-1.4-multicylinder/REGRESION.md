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

## Verificación integral de la ronda por grupos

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

## Verificación integral de cierre

El código de red física y cárter está en `cddc0c7` y el editor y las gráficas están en `beb5ead`. La ejecución completa de `scripts/verify.ps1` terminó con código 0 en **1265,24 s**. El log conserva las suites históricas y las nuevas etapas, junto con sus resultados y duraciones en la misma sesión.

| Etapa | Tiempo [s] |
|---|---:|
| Compilación Release, 0 advertencias y 0 errores | 7,23 |
| Física y persistencia, 61/61 | 381,16 |
| 4T, 25/25 | 17,45 |
| Reactiva, 17/17 | 110,64 |
| Estudios, 7/7 | 12,00 |
| 2T | 68,68 |
| 2T etapa 10 | 73,54 |
| Multicilíndrico histórico | 42,80 |
| Red física en serie y ramas | 31,50 |
| Matriz de redes y refinamiento | 138,86 |
| Cárter compartido, flujos opuestos y reinicio | 42,67 |
| Desktop histórico | 236,60 |
| Desktop generalizado y 2T | 84,78 |
| CLI Otto | 0,97 |
| CLI 4T | 1,51 |
| CLI 2T | 14,33 |

La calibración histórica coincidió en resultados con la ronda previa. Hubo mediciones focalizadas en procesos independientes durante parte de la ejecución. Las duraciones de etapas describen esta sesión y no una comparación bajo aislamiento. Log completo: [verify-1.4-final.log](runs/verify-1.4-final.log).

## Portable Windows x64

El commit de compilación fue `f44eda2418aa6de43005e572203a1555fbb7c14d`. El binario tiene versión 1.4.0.0 y se publicó con runtime 10.0.15 autocontenido. La verificación revisó 516 archivos del manifiesto y comprobó el arranque desde un directorio temporal externo al repositorio. El W12 salió periódico en 14 ciclos a 4000 RPM con 83,32 kW al eje. Se comprobó también la creación de V12, la gráfica de W12 y el guardado y reapertura con resultados. El proyecto de esa sesión está en `desktop-final/W12-portable.d4m`.

- Paquete en `artifacts/dino2-1.4-final/distribucion/Dino2-1.4-win-x64.zip`.
- SHA-256 externo `116DD4332E061BFB11ADD78196FF7E8AC08D0B74AAE9ACD457561EFB22D7B7DF`.
- Log de la aplicación publicada en [portable-verification.log](runs/portable-verification.log).
- Metadatos verificados en [portable-release.json](portable-release.json).

Para verificar el ZIP con el repositorio ya avanzado al commit de evidencia, ejecutar `pwsh -File scripts/verify-dino2-1.4-portable.ps1 -ExpectedCommit f44eda2418aa6de43005e572203a1555fbb7c14d`.
