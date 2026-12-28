# Dictamen Dino2 2.2

## Informe ejecutivo

Dino2 2.2 incorpora una búsqueda determinista de grilla Pareto sobre `TwoStrokeStudy`, con hasta dos parámetros, objetivos múltiples, restricciones físicas, reanudación, exportación y flujo WPF de comparación/revalidación/aplicación A/B. El solver y las ecuaciones físicas existentes no se modificaron. La verificación 1×/2×/4× es una comprobación numérica de discretización del mismo modelo.

Las pruebas focalizadas de Core, CLI y Desktop pasaron. La CLI evaluó 3 diseños, devolvió el frente `[0,1]` y produjo los mismos candidatos tras reanudar el checkpoint. Desktop ejecutó la búsqueda, comparó el frente, revalidó el candidato en mallas 1×/2×/4× y aplicó el candidato como B preservando A. La prueba confirmó que un checkpoint terminal vuelve a abrir con `cancelled=false`.

**Estado de entrega:** regresión integral Release aprobada con código 0; portable pendiente de publicación y comprobación extraída.

## Hallazgos por severidad

| ID | Severidad | Hallazgo | Evidencia/área | Efecto |
|---|---|---|---|---|
| F-01 | P1 | No existe validación experimental nueva de Dino2 2.2 ni incertidumbre cuantificada de modelo/parámetros. | `LIMITACIONES.md`, resultados de banco disponibles en el repositorio | No habilita uso predictivo comercial ni sustituye ensayo de banco. |
| F-02 | P2 | La búsqueda es una grilla discreta acotada (máximo 96 candidatos y dos ejes), sin optimización adaptativa ni propagación Monte Carlo. | `TwoStrokeStudy`, `TwoStrokeParetoDesign`, `LIMITACIONES.md` | Puede omitir óptimos entre puntos y no estima robustez ante dispersión. |
| F-03 | P2 | La interfaz expone tres restricciones de rendimiento; no certifica interferencias 3D, tolerancias, fatiga, materiales, ruido ni emisiones normativas. | `TwoStrokeDesignConstraintKind`, `RESTRICCIONES.md` | Los diseños requieren revisión de ingeniería y fabricación externa. |
| F-04 | P3 | ETA depende del coste real de cada caso y del equipo; todavía no hay benchmark representativo multiplataforma. | `RENDIMIENTO.md` | No se promete duración para campañas grandes. |
| — | P0 | Sin hallazgos P0 conocidos en la implementación auditada. | Pruebas focalizadas; regresión aún pendiente | El estado puede cambiar al cerrar la regresión y el portable. |

## Matriz de funcionalidades

| Área | Estado | Evidencia |
|---|---|---|
| Objetivos Pareto, dominancia y filtros de elegibilidad | Verificado | `--2t-pareto-hardening`; frente CLI `[0,1]` |
| Restricciones de presión, atrapamiento y masa fresca al escape | Verificado | Pruebas Core focalizadas con restricciones válidas e inválidas |
| Validación de geometría/dominio y exclusión de no convergidos | Verificado | `TwoStrokeStudy` existente, ejercitado por Core y CLI |
| Checkpoint, huella, rechazo de datos no válidos, cancelación/reanudación | Verificado | prueba Core; prueba Desktop de reapertura y estado terminal |
| Paralelismo y determinismo | Verificado | igualdad secuencial/paralela en prueba Core |
| Sensibilidad finita en vecinos de grilla | Verificado | prueba focalizada con diferencias entre candidatos vecinos |
| Wizard, unidades, filtro, CSV y flujo A/B | Verificado | `2T_PARETO_ARTIFACTS=PASS`; ejecución WPF completa |
| Revalidación refinada 1×/2×/4× | Verificado numéricamente | ejecución WPF con solver real; evidencia de candidatos |
| CLI y reanudación idéntica | Verificado | `CLI_RESUME_EQUAL=PASS` |
| Regresión integral Release | Aprobado | `REGRESION.exitcode.txt` = `0`; build sin warnings/errores; 126/126 grupos generales, 25/25 4T, 24/24 reactivos, 7/7 estudios y CLI 2T/4T pasaron. |
| Portable, manifiesto, SHA-256 y ejecución extraída | Pendiente | Se ejecutará tras regresión |
| Validación experimental nueva e incertidumbre predictiva | No disponible | No se introducen datos de banco en esta versión |

## Alcance científico y comercial

Se verificó que el ranking, las restricciones, la persistencia y la repetición numérica funcionan en los casos automatizados. La revalidación en malla refinada evalúa sensibilidad a resolución y convergencia con el solver vigente; no mide error respecto del motor real. No se presentan como mediciones los puntajes simulados ni se atribuye un óptimo global a una grilla finita.

La versión puede considerarse candidata a distribución técnica si regresión y portable pasan. No está preparada para predicción comercial de potencia, emisiones o durabilidad sin validación experimental independiente, cuantificación de incertidumbre y revisión de fabricación.

## Correcciones verificadas y plan restante

1. Corregir la marca terminal del checkpoint para que una búsqueda completa persista `cancelled=false`; prueba Desktop la reabre y comprueba el estado.
2. Mantener selección/aplicación bloqueada para campañas parciales y hasta revalidación numérica del candidato.
3. Regresión integral Release completada una sola vez con stdout, stderr nativo y código guardados en `REGRESION.log`; el stderr contiene la advertencia histórica de contorno no especificado del CLI 2T, y el proceso terminó con código 0.
4. Publicar localmente el portable, validar manifiesto y hashes, iniciar Desktop extraído y ejecutar CLI extraída.
5. Actualizar este dictamen con commits, rutas y resultados definitivos. La validación experimental seguirá identificada como pendiente científica si no hay datos nuevos.
