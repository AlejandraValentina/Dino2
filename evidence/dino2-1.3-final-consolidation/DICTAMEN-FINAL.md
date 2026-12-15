# Dictamen final — Consolidación Dino2 1.3 en main

## Integración completada

- `main` integra Dino2 1.3 por fast-forward (`eea464d` → `a5217b7`, 5
  commits, sin divergencia), sin push y sin eliminar ramas. Etiqueta local
  **`v1.3.0`** sobre `a5217b7`. El V4 permanece independiente (rama
  `design/v4-500-2t` y directorio externo sin modificar).
- Código integrado idéntico al verificado: compilación Release 0/0 y
  portable definitivo preservado y re-verificado (SHA-256
  `30E6DE8A…43FA`, manifiesto del commit limpio `a5217b7`, 435 sumas,
  ejecución extraída OK). Sin regenerar la distribución.
- Este cierre es documental (posterior a la etiqueta): no cambia el código
  del portable.

## Estado científico consolidado (explícito)

- **Verificación numérica** en los casos ensayados (conservación a
  ~1e-12, periodicidad, regresión integral verde en `a5217b7`).
- **Capacidad comparativa condicionada**; **predicción absoluta no
  validada**. Etapa 3 intacta: **13 FAILED / 177 NOT VALIDATED /
  0 VALIDATED**.
- Barrido geométrico: **experimental estable** en los puntos evaluados,
  **sin mejora predictiva global demostrada** (X30: mejora a 7000 rpm,
  empeora a 8500/10000 rpm).
- Entrainment: **bloqueado para simulación normal** (banco de investigación
  desacoplado); predeterminada Wiebe, experimental la duración MK de 1.2.
- Detonación: **indicador experimental**, no garantía de seguridad de CR
  ni de avance para ninguna gasolina comercial.
- Cd asumidos correctamente identificados como supuestos con dominio
  declarado; contratos de frontera verificados y diferenciados.

## Limitaciones (resumen; detalle en la matriz definitiva)

16 limitaciones originales trazadas: **RESUELTA** L11 y L12;
**RESUELTA (alcance cinemático)** L15; **RESUELTA PARCIALMENTE**
L03/L06/L07/L10/L16; **EXPERIMENTAL ESTABLE** L02/L04/L09;
**EXPERIMENTAL NO APTO PARA SIMULACIÓN** L05; **NO RESUELTA** L01/L08;
**FUERA DEL ALCANCE** L13/L14. Las que requieren datos experimentales
(L01, L02-precisión, L03-específico, L04, L05, L08, L09) quedan
identificadas con el observable faltante en cada fila.

## Cierre

Con main en 1.3, la etiqueta `v1.3.0`, el portable definitivo preservado y
el inventario definitivo de capacidades, competitividad y limitaciones
registrado, la línea 1.0→1.3 queda cerrada. No se inicia Dino2 1.4 ni
ningún desarrollo nuevo en esta consolidación.
