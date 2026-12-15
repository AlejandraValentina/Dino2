# Consolidación definitiva en main — Informe general

## Integración (verificada, sin divergencia)

- `main` avanzó por **fast-forward** desde `bd61212` hasta `dd0c40d`
  (78 commits, base de fusión = antiguo `main`). No se hizo push y no se
  eliminó ninguna rama; `design/v4-500-2t` se preserva intacta.
- Etiquetas locales sobre los commits de código publicados:
  `v1.0.0`=`67f5915`, `v1.1.0`=`214b491`, `v1.2.0`=`0ca4f7c`
  (cierres documentales posteriores: `16c9b83`, `2d82c42`, `dd0c40d`).
  Inventario completo en `INVENTARIO-VERSIONES.md`.

## Regresión integral sobre main

Compilación Release 0/0 y suites verdes: Core 51/51, 2T completa,
4T 25/25, termoquímica 17/17, multicilíndricos (salida 0), estudios 7/7,
Desktop (producto y herramientas de diseño). Sin repetir campañas
científicas ni refinamientos extensos. Detalle en `REGRESION.md`.

Única corrección de esta consolidación: el texto esperado por el arnés
de humo del portable («Proyecto recuperado» → «Proyecto 4T recuperado»),
que bloqueaba la verificación; sin cambios en solver ni aplicación.

## Portable definitivo

`artifacts/final-consolidation/distribucion/Dino2-1.2-win-x64.zip`
(68 468 686 bytes), SHA-256
`503C7FD13709542760634D26D03AB7016FD9AF284CAC0C21575A78CD5EA851F2`,
427/427 hashes internos, `RELEASE.json` en `dd0c40d` limpio, arranque
fuera del repositorio y caso representativo verificados. El portable
anterior de la rama se preserva sin sobrescribir.

## Auditorías

- `AUDITORIA-CIENTIFICA.md`: subsistemas por nivel (implementado /
  verificado / contrastado / validado), conservando el dictamen de la
  etapa 3 (13 FAILED, 177 NOT VALIDATED, 0 VALIDATED).
- `AUDITORIA-FUNCIONAL.md`: usabilidad, persistencia, herramientas,
  rendimiento, recuperación, avisos y deuda JSON/CLI, sin implementar
  mejoras.
- `COMPARACION-COMERCIAL.md`: EngMod2T/4T, Ricardo WAVE y GT-POWER desde
  documentación oficial, sin atribuir superioridad sin benchmarks.
- `MATRIZ-LIMITACIONES.csv`: 16 hallazgos clasificados P1–P4
  (**ningún P0**: sin errores críticos de conservación/integridad en la
  regresión; el P2 del arnés quedó corregido).
- `LIMITACIONES-V4.md`: qué limita al V4 500 cc y qué exige prototipo.

## Dictamen

En `DICTAMEN-FINAL.md`: Dino2 queda consolidado en `main` como Dino2 1.2,
con capacidad comparativa condicionada y predicción absoluta no validada.
Cualquier desarrollo posterior (1.3, powervalves, CAD, knock, V4) requiere
una decisión nueva basada en esta auditoría.
