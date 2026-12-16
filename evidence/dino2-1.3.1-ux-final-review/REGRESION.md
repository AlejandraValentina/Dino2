# Regresión — Dino2 1.3.1 definitivo

## Solver idéntico

`git diff 7f2f05a..HEAD -- src/Dino2.Core src/Dino2.Storage src/Dino2.Cli` vacío en el commit definitivo (`d0ad7f4` + evidencia). Ninguna ecuación, modelo ni formato de archivo fue modificado en toda la rama: los cambios son Desktop (`src/Dino2.Desktop`), el script de publicación y el arnés de pruebas.

## Suite completa

`scripts/verify.ps1` sobre el commit `da7e972` (build Release de la solución + Dino2.Tests, FourStroke, Reactive, Studies, TwoStroke, TwoStroke `--stage10`, Multicylinder, **Desktop** + reproducciones CLI Otto/4T/2T): **exit 0** (log de sesión `verify-final131b.log`). Incluye persistencia (guardar/abrir/exportar), comparación A/B, contraste de malla, compatibilidad histórica (proyectos legacy abren y avisan), cancelación y accesibilidad UIA ejercitadas por la suite.

Nota: la primera corrida de `verify.ps1` de esta ronda falló solo por una DLL bloqueada por un proceso de pruebas residual; liberado el proceso, la corrida completa pasó sin cambios de código entre ambas.

## Equivalencia antes/después (mismo Core ⇒ mismos resultados)

| Configuración | 1.3.0 | 1.3.1 definitivo |
|---|---|---|
| 2T plantilla de código 4000–6000/1000 | 3/3 en 24,95 s / 24,19 s | 3/3 en 26,10 s (binario final, UIA) |
| 2T competición (Scre + auxiliar) | 3/3 en 46,48 s | 3/3 en 46,75 s (arnés) |
| 4T defecto 1000–6000/500 MUSCL | 11/11 (suite) | 11/11 en 109.170 ms (binario final) |
| Provocación de dominio combinada | 0/5 en 0,10 s | 0/5 en 0,04 s (mismo rechazo, ahora avisado en Curvas) |

Las diferencias de tiempo son varianza de ejecución; los puntos periódicos y diagnósticos son los del mismo solver (la CLI de `verify.ps1` reproduce además Otto/4T/2T con salida idéntica en estructura).

## Precisión numérica

Los campos editables conservan representación round-trip R (verificado: un formateo a 10 cifras rompía la igualdad exacta A/B del contraste de malla y fue revertido). El formateo limpio se limita a presentación (tablas G6 preexistentes, resúmenes, textos de verificación). Los proyectos guardados antes/después son intercambiables (suite + reapertura manual en el binario final: «Proyecto 2T recuperado»).

## Portable definitivo

- `artifacts/dino2-1.3.1-final2/distribucion/Dino2-1.3.1-win-x64.zip` — 68.564.980 bytes, 443 archivos.
- SHA-256 externo: `96CA24CA48836FB7301D7B0E726DEFC5231D2C611F1205504F40FC2022F8D9CC` (fichero `.zip.sha256` junto al ZIP, recomprobado).
- Interno: `SHA256SUMS.txt` con 442 entradas verificadas tras extraer (0 discrepancias); `RELEASE.json`: versión 1.3.1, commit `d0ad7f4e81c4626b27e927aa7c4a6ca26baaaae7`, `cleanTree true`, runtime 10.0.15.
- Arranque fuera del repositorio (extracción en `%TEMP%`), simulación representativa y guardado/reapertura ejecutados sobre este ZIP.
- Preservados sin sobrescribir: `artifacts/dino2-1.3-final/` (1.3.0), `artifacts/dino2-1.3.1-ux/` y `artifacts/dino2-1.3.1-final/` (intermedios de esta revisión).
