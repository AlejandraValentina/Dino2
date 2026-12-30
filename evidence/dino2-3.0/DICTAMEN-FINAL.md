# Dictamen final Dino2 3.0

## Estado de puertas

| Puerta | Estado | Evidencia |
|---|---|---|
| Build Release y versión | PASS | `REGRESION.log`, 0 advertencias/errores |
| Regresión integral Release | PASS (`VERIFY_EXIT=0`) | `REGRESION.stdout.log` y `REGRESION.exit.txt` |
| Hallazgos funcionales P1 | PASS; corregidos y verificados | `HALLAZGOS-P0-P3.md`, `CORRECCIONES.md` |
| Auditoría científica/CAD/UX | Hecha con límites abiertos explícitos | `AUDITORIA-CIENTIFICA.md`, `AUDITORIA-CAD.md`, `ACCESIBILIDAD-Y-ESCALADO.md` |
| Stage16 de calibración/continuación | PASS, código 0; suites Release, 10 bancos sintéticos y cuatro fixtures físicos sintéticos | `STAGE16.stdout.log`, `STAGE16.exit.txt` |
| Portable final y prueba extraída | PASS; ZIP limpio, SHA verificado, 740/740 entradas, Stage16 portable PASS | `PORTABLE.md`, `portable-checks/` |

**Dictamen de release: PASS funcional y numérico para el alcance verificado.** No equivale a validación experimental general ni certificación de instalación/fabricación.

## Dictamen funcional y científico

Los tres defectos P1 de Design Tools se corrigieron en `f14131b40db36b1ff12cee9cfe3feefbb4dfeaf5`: exportación DXF exacta con unidades, rechazo conservativo de geometría imposible y validación visible de campos/CSV preciso e invariante. Core, FourStroke, Desktop, multicilindro, calibración y CLI pasaron la regresión Release integral.

La verificación numérica no se presenta como validación experimental. Las métricas de TCC-III, X30, Cartwright y otros bancos mantienen procedencia y límites existentes; no se afirma una validación experimental independiente nueva, precisión predictiva general ni equivalencia con software comercial. Los estados fuera de dominio/no convergidos permanecen identificados. CAD queda en DXF 2D; STEP, sólidos, importación CAD de terceros y fabricación no están certificados.

## Riesgos no cerrados por falta de evidencia reproducible

- No se probó instalador Windows, porque no hay compilador de instalador ni VM limpia disponible; se prepara distribución portable.
- 2560×1440, escalado físico 125/150/200% y lectores de pantalla completos no evaluados.
- No se ejecutó un fallo controlado de filesystem para recovery Desktop.
- No se generó dataset experimental independiente nuevo.

Release source commit: `2bfe8c64a24c2fc515a38f8ab1f334d739d2abd5`. El commit posterior de evidencia documenta la extracción/prueba y no modifica código ni archivos incluidos en el ZIP.
