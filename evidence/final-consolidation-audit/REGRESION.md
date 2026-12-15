# Regresión integral sobre main (post fusión ff)

Compilación Release de `Dino2.slnx` sobre `main` (= `dd0c40d`):
**0 advertencias, 0 errores**.

| Suite | Resultado |
|---|---|
| Dino2.Tests (Core) | 51/51 grupos |
| Dino2.TwoStroke.Tests | Completa verde (geometría, malla, láminas, conservación, barrido, periodicidad, determinismo, variantes, límites, persistencia y CSV; incluye admisión por pistón y turbulenta de 1.2) |
| Dino2.FourStroke.Tests | 25/25 grupos |
| Dino2.Reactive.Tests | 17/17 grupos (incl. conservación 1D y MUSCL) |
| Dino2.Multicylinder.Tests | Salida 0 (2–4 cilindros, conservación y periodicidad) |
| Dino2.Studies.Tests | 7/7 grupos |
| Dino2.Desktop.Tests `--product-1.0` | Salida 0 (cuatro familias, A/B, estudios, persistencia, multicilíndricos con perfiles) |
| Dino2.Desktop.Tests `--design-tools-1.1` | Salida 0 (tres pestañas 1.1 + admisión/combustión 1.2, aplicación al proyecto) |

No se repitieron campañas científicas ni refinamientos extensos (sin
96/192 celdas); la evidencia numérica y experimental sigue siendo la de
las etapas 1–3.

## Corrección aplicada durante la verificación del portable

El humo sobre el portable extraído falló primero en una expectativa de
texto del arnés (`smoke-publish.ps1` esperaba «Proyecto recuperado» y la
aplicación actual informa «Proyecto 4T recuperado. …»). La app arrancó
fuera del repositorio y el caso representativo (cálculo 4T publicado,
11/11 RPM) había pasado antes del fallo de texto. Se corrigió únicamente
la cadena esperada en el arnés (defecto P2 de la matriz) y la verificación
completa pasó. Sin cambios en el solver ni en la aplicación.

## Verificación del portable definitivo

- Archivo: `artifacts/final-consolidation/distribucion/Dino2-1.2-win-x64.zip`
  (68 468 686 bytes; el portable anterior de la rama se preserva intacto).
- SHA-256 externo: `503C7FD13709542760634D26D03AB7016FD9AF284CAC0C21575A78CD5EA851F2`
  (coincide con el sidecar). `testzip` sin errores; 427/427 hashes internos.
- `RELEASE.json`: commit `dd0c40d…`, versión 1.2.0, Release, win-x64,
  autocontenido, `cleanTree: true` al publicar.
- Arranque fuera del repositorio: `verify-dino2-1.0-portable.ps1` extrajo
  el ZIP en `%TEMP%`, lanzó `Dino2.Desktop.exe` desde allí, ejecutó el
  cálculo 4T publicado completo, abrió el proyecto guardado y exportó
  curvas/traza CSV (salida 0, tras la corrección del arnés indicada).
- Herramientas de diseño y compatibilidad de proyectos: cubiertas por las
  pruebas Desktop de esta regresión sobre el mismo código publicado.
