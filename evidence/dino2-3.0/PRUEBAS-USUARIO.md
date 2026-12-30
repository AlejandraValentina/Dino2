# Flujos de usuario desde Desktop

Esta tabla solo marca PASS cuando el flujo parte del ejecutable/ventana real y produce una evidencia reproducible. Un test de unidad no sustituye el recorrido de usuario.

| Caso | Pasos auditados | Estado/evidencia |
|---|---|---|
| A · 2T | Proyecto de ejemplo/wizard, geometría, lumbrera/escape, cálculo, curva, variante/optimización, exportar, guardar/reabrir | Suite Desktop Release pasó Design Tools, variantes, Pareto/estudios, edición, simulación, CSV y guardar/reabrir. La suite prueba flujos integrados; no se afirma certificación de cada recorrido manual ni interacción de usuario externa. |
| B · 4T | Crear mono, tapa/leva, análisis, solver, campaña, comparar A/B, exportar DXF, guardar/reabrir | 53/53 pruebas Desktop 4T pasaron: tapa/levas, cálculo, A/B, cancelación, proyecto, DXF y exportación. Core comprobó geometría DXF con lector independiente. |
| C · multicilindro | Configurar, colectores/sobrealimentación, simular, comparar, exportar | Suite Desktop generalizada aprobó V12/W12/V16/W16, split-pin, 2T multicilindro, estudios, A/B, persistencia y CSV; suites de redes/motores Release también pasaron. |
| D · calibración | Campaña, ejecutar, interrumpir/reanudar, trazabilidad y exportar | Stage16 verifica campañas sintéticas, refinamiento, fixtures físicos y continuación de checkpoints en CLI/Desktop; no equivale a calibración de mediciones experimentales. |
| E · recuperación | Cierre/fallo de escritura en proyectos de prueba y checkpoint | Persistencia atómica, leases y checkpoint cuentan con pruebas; queda pendiente una demostración integrada de recuperación Desktop con fallo controlado de disco/permisos. |

Las pruebas no usan proyectos personales. Suite y salidas Release: `REGRESION.stdout.log`; sus resultados sintéticos no se clasifican como validación experimental.
