# Matriz de trazabilidad de auditoría

| Hallazgo / requisito | Severidad | Estado | Corrección/implementación | Prueba | Evidencia / commit | Riesgo residual |
|---|---|---|---|---|---|---|
| D3-001 DXF de difusor exacto/unidades | P1 | Cerrado; prueba Release aprobada | `src/Dino2.Core/DesignTools/ExpansionDesigner.cs:DevelopmentDxf` | Core Release 131/131; lector DXF independiente | `AUDITORIA-CAD.md`; `f14131b40db36b1ff12cee9cfe3feefbb4dfeaf5` | Sin lector CAD comercial/Fusion; no fabricación |
| D3-002 rechazo de entrada y cámara imposible | P1 | Cerrado; prueba Release aprobada | `ExpansionDesigner.Generate`, `SoundSpeed`, `Develop` | Core Release 131/131: inválidos, overflow, corto positivo y rechazo del contrato solver | `CORRECCIONES.md`; `f14131b40db36b1ff12cee9cfe3feefbb4dfeaf5` | dominio físico de método de tiempos de onda sigue aproximado |
| D3-003 validación de campos Design Tools | P1 | Cerrado; smoke Release aprobado | `DesignToolsWindow.Parse`, status/error en tab y acciones | Desktop `--design-tools-1.1` y suite completa | `PRUEBAS-USUARIO.md`; `f14131b40db36b1ff12cee9cfe3feefbb4dfeaf5` | Solo prueba el campo/control cubierto |
| D3-003 CSV precisión/cultura | P1 | Cerrado; prueba Release aprobada | `ExpansionDesigner.GeometryCsv` / `ExportEscapeCsv` | Core round-trip `fr-FR` y precisión ida y vuelta; Core 131/131 | `CORRECCIONES.md`; `f14131b40db36b1ff12cee9cfe3feefbb4dfeaf5` | Solo contratos del CSV generado aquí |
| Modelos 2T/4T y balances | Requisito científico | Regresión Release y Stage16 aprobadas | Core 2T/4T/reactivo/multicilindro | `REGRESION.stdout.log`, `STAGE16.stdout.log`, ambos códigos 0 | `STAGE16.md`; historial en `evidence/dino2-2.6` | Verificación numérica no es experimento |
| Motores reales / RMSE y dominio | Requisito científico | Datos históricos trazados; no nuevo replay experimental | sin ajuste arbitrario | Replays históricos revisados | `VALIDACION-MOTORES.md` y expedientes fuente | NOT VALIDATED; fuera de dominio explícito |
| Optimización y A/B | Funcional | Integración Release aprobada | baseline inmutable, checkpoints, revalidación | Core/Studies/Desktop y calibración Stage16 | `OPTIMIZACION.md`; suites completas | no óptimo global/ganancia experimental |
| CAD dimensional | Requisito P1 | DXF parseado analíticamente; importación CAD externa pendiente | cambio C3-01 | lectores independientes del productor en tests | `AUDITORIA-CAD.md` | Sin Fusion/STEP/ensamble |
| Escala/accesibilidad | Requisito UX | Parcial/no evaluado en varios escalados | sin cambio no reproducido | auditor Desktop final y pruebas existentes | `ACCESIBILIDAD-Y-ESCALADO.md` | 125/150/200% y lector de pantalla incompletos |
| Flujos Desktop completos | Requisito funcional | Parcial | mejoras input/error/export | Desktop test y Stage16 portable | `PRUEBAS-USUARIO.md` | casos A–E requieren cierre individual |
| NuGet/rutas/atomicidad | Seguridad | Escaneo de referencias sin alertas; cobertura parcial | sin bump innecesario | NuGet vulnerable scan, output-path tests | `SEGURIDAD.md` | límites de tamaño/contención de rutas revisables |
| Installer x64 | Distribución | No disponible | portable | no compiler/VM | `INSTALADOR.md` | producto solo portable probado |
| Portable 3.0 + manifest | Distribución | Cerrado; Stage16 extraído PASS | release 3.0.0.0 self-contained win-x64 | 740/740 hashes, calibraciones/refinamientos, continuation, CLI/Desktop | `PORTABLE.md`; source commit `2bfe8c64a24c2fc515a38f8ab1f334d739d2abd5` | Sin instalador; no prueba experimental |

Los commits se asignan únicamente al cerrar pruebas. Una fila no pasa a “cerrada” por existir código o commit sin reproducir la condición.
