# Informe general — Consolidación definitiva Dino2 1.3 en main

## Integración

- `main` estaba en `eea464d`; la rama `research/dino2-1.3-priority-limitations`
  contenía 5 commits por delante y **0 por detrás** (sin divergencia).
  Integración por `git merge --ff-only`: `main` queda en `a5217b7`.
- Etiqueta local **`v1.3.0`** creada sobre `a5217b7` (ligera, como las
  anteriores). Sin push. Todas las ramas y etiquetas anteriores se preservan.
- El proyecto V4 no se modificó (ni su rama `design/v4-500-2t` ni el
  directorio externo `E:\V4-2T-viabilidad`).

## Qué es Dino2 1.3 consolidado

Simulador 1D 2T/4T monocilíndrico y multicilíndrico con conductos descritos
en 1D, extracción zonal Blair, admisiones por láminas (estáticas/dinámicas),
pistón y disco rotativo, transfers independientes, escapes auxiliares con
colector común, boost ports y powervalves, arquitectura mecánica en
línea/V/bóxer (cinemática y dinámica de rígidos), herramientas de diseño de
lumbreras/áreas-tiempo/cámaras, estudios paramétricos, comparación A/B y
persistencia/exportación completas. Detalle y categorías (predeterminado /
alternativo / experimental / bloqueado / no implementado) en
`INVENTARIO-FUNCIONAL.md`.

## Dictamen científico (se conserva explícitamente)

- **Verificación numérica** superada en los casos ensayados (conservación,
  periodicidad, regresión integral verde en `a5217b7`).
- **Capacidad comparativa condicionada** entre configuraciones a igual malla
  y con los mismos priors; **predicción absoluta no validada**.
- Resultados históricos de la etapa 3 intactos: **13 FAILED, 177 NOT
  VALIDATED, 0 VALIDATED**. Ninguna corrida 1.3 los reevalúa.
- Barrido geométrico: **experimental estable** en los puntos evaluados
  (X30 a 7000/8500/10000 rpm, con error de potencia que empeora en dos
  puntos), **sin mejora predictiva global demostrada**.
- Entrainment: **bloqueado para simulación normal** (banco de investigación
  desacoplado); la combustión predeterminada sigue siendo Wiebe prescrita
  y la turbulenta MK de 1.2 queda como experimental.
- Detonación: **indicador experimental** Livengood–Wu/Douaud–Eyzat con ON
  declarado; no es garantía de seguridad para ninguna CR ni avance.
- Coeficientes Cd asumidos correctamente identificados como supuestos
  (presets con dominio declarado), no como mediciones.

Ampliar la funcionalidad no equivale a validar científicamente: el dictamen
de la etapa 3 y las limitaciones abiertas (`MATRIZ-LIMITACIONES-DEFINITIVA.csv`)
siguen vigentes donde así se declara.

## Distribución

Portable definitivo preservado sin regenerar:
`artifacts/dino2-1.3-final/distribucion/Dino2-1.3-win-x64.zip`
(68 519 197 bytes, SHA-256 `30E6DE8A…43FA` completo en
`INVENTARIO-VERSIONES.md`), generado desde el árbol limpio `a5217b7`.
Verificación de cierre en `VERIFICACION-INTEGRACION.md`. Los portables
1.0, 1.1, 1.2 (rama y main) y el de desarrollo 1.3 se preservan.

## Cierre

Esta consolidación es solo documental: no se inician desarrollos ni Dino2
1.4. Quedan registrados el inventario funcional y de limitaciones definitivo,
la comparación comercial actualizada, la evolución 1.0→1.3 y las capacidades
actuales frente al proyecto V4.
