# Dictamen final — Consolidación en main

## Consolidación completada

- `main` integra Dino2 1.2 por fast-forward (`bd61212` → `dd0c40d`, 78
  commits) sin divergencia, sin push y sin eliminar ramas; el V4 permanece
  independiente en `design/v4-500-2t` y en su directorio externo.
- Etiquetas locales: `v1.0.0` (`67f5915`), `v1.1.0` (`214b491`),
  `v1.2.0` (`0ca4f7c`), con sus cierres documentales registrados en
  `INVENTARIO-VERSIONES.md`.
- Regresión integral verde sobre `main` (compilación 0/0; Core 51/51,
  4T 25/25, termoquímica 17/17, estudios 7/7, suites 2T, multicilíndricos
  y Desktop de producto/herramientas sin fallos).

## Estado científico consolidado

Dino2 1.2 es un simulador 1D 2T/4T **verificado numéricamente** en
conservación, periodicidad, dinámica de gases y los subsistemas nuevos
de admisión verificados (pistón, disco y láminas dinámicas), con **predicción
comparativa condicionada** y **predicción absoluta no validada**
(13 FAILED / 177 NOT VALIDATED / 0 VALIDATED de la etapa 3, conservados).
Las limitaciones dominantes (perfil/extracción de barrido, Cd fuera de
casco, combustión sin p(θ) ni knock, convergencia espacial APTO
CONDICIONADO) están clasificadas P1–P4 en `MATRIZ-LIMITACIONES.csv`;
**no se encontró ningún P0** en la regresión integral. La única
corrección aplicada fue el texto esperado del arnés de humo del portable.

## Distribución

Portable definitivo desde `main`:
`artifacts/final-consolidation/distribucion/Dino2-1.2-win-x64.zip`,
SHA-256 `503C7FD13709542760634D26D03AB7016FD9AF284CAC0C21575A78CD5EA851F2`,
verificado en integridad interna (427/427), arranque fuera del repositorio
y ejecución de un caso representativo con guardado/reapertura/exportación.
Los portables 1.0/1.1/1.2 de rama se preservan intactos.

## Cierre

Con `main` consolidado, la regresión completada, el portable verificado y
el inventario de capacidades y limitaciones registrado, la línea
1.0→1.1→1.2 queda cerrada. Cualquier desarrollo posterior —incluidos
powervalves, detonación, CAD, co-simulación o el propio prototipo V4—
requiere una decisión independiente a partir de esta auditoría; no se
inicia Dino2 1.3.
