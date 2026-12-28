# Dictamen Dino2 2.2

## Informe ejecutivo

Dino2 2.2 integra una busqueda determinista de grilla Pareto sobre `TwoStrokeStudy`, con hasta dos parametros, objetivos multiples, restricciones fisicas, reanudacion, exportacion y flujo WPF de comparacion/revalidacion/aplicacion A/B. El solver y las ecuaciones fisicas existentes no se modificaron. La verificacion 1x/2x/4x mide sensibilidad a discretizacion del mismo modelo.

Las pruebas focalizadas de Core, CLI y Desktop pasaron. La CLI evaluo 3 disenos, devolvio el frente `[0,1]` y produjo candidatos y frente identicos tras reanudar. Desktop ejecuto la busqueda, comparo el frente, revalido el candidato con el solver real en mallas 1x/2x/4x y aplico B preservando A. Un checkpoint terminal se reabrio con `cancelled=false`.

La regresion integral Release termino con codigo 0. stdout, stderr, stderr nativo y codigo estan en `REGRESION.log`; `REGRESION.stderr.log` esta vacio. stderr nativo conserva una advertencia de datos historicos sin contorno especificado. El portable limpio verifico 713 archivos, inicio Desktop y ejecuto CLI con 3 candidatos y frente `[0,1]`. SHA-256: `D0789DA3904167BA8A1F5FA6A689703ACD7F07E20270A126DEC8DF1B1F367CCC` (`PORTABLE.md`).

**Dictamen: aprobado con reservas.** La entrega tecnica paso; el modelo no tiene nueva validacion experimental 2.2 ni incertidumbre predictiva cuantificada, por lo que no esta validado para uso predictivo comercial.

## Hallazgos por severidad

| ID | Severidad | Hallazgo | Evidencia/area | Efecto |
|---|---|---|---|---|
| F-01 | P1 | No hay validacion experimental nueva de Dino2 2.2 ni incertidumbre cuantificada del modelo/parametros. | `LIMITACIONES.md`; no se agregaron datos de banco | No habilita prediccion comercial ni reemplaza ensayos de banco. |
| F-02 | P2 | La busqueda es una grilla discreta de maximo 96 candidatos y dos ejes; no es adaptativa y no propaga incertidumbre Monte Carlo. | `TwoStrokeStudy`, `TwoStrokeParetoDesign`, `LIMITACIONES.md` | Puede omitir optimos entre puntos y no estima robustez ante dispersion. |
| F-03 | P2 | Hay tres restricciones de rendimiento; no se certifican interferencias 3D, tolerancias, fatiga, materiales, ruido ni emisiones normativas. | `TwoStrokeDesignConstraintKind`, `RESTRICCIONES.md` | Hace falta revision externa de ingenieria/fabricacion. |
| F-04 | P3 | La ETA depende del coste de cada caso y equipo; no hay benchmark multiplataforma representativo. | `RENDIMIENTO.md` | No se promete una duracion para grillas grandes. |
| — | P0 | Sin hallazgos P0 conocidos en el alcance implementado. | Pruebas focalizadas y regresion Release | — |

## Matriz de funcionalidades

| Area | Estado | Evidencia |
|---|---|---|
| Objetivos Pareto, dominancia y elegibilidad | Verificado | `--2t-pareto-hardening`; frente CLI `[0,1]` |
| Restricciones de presion, atrapamiento y masa fresca al escape | Verificado | Prueba Core con restricciones validas e invalidas |
| Geometria/dominio y exclusion de resultados no convergidos | Verificado | `TwoStrokeStudy`, Core y CLI |
| Checkpoint, huella, cancelacion y reanudacion | Verificado | Prueba Core y reapertura Desktop; terminal `cancelled=false` |
| Paralelismo determinista | Verificado | Igualdad secuencial/paralela en Core |
| Sensibilidad finita en vecinos de grilla | Verificado | Prueba Core focalizada |
| Asistente, unidades, filtro, CSV y flujo A/B | Verificado | `2T_PARETO_ARTIFACTS=PASS` y campana WPF completa |
| Revalidacion 1x/2x/4x | Verificado numericamente | Campana Desktop con solver real |
| CLI y reanudacion identica | Verificado | `CLI_RESUME_EQUAL=PASS`; 3 candidatos, frente `[0,1]` |
| Regresion integral Release | Aprobado | codigo 0; 126/126 general, 25/25 4T, 24/24 reactivo, 7/7 estudios, suites 2T/multicilindro/Desktop y CLI |
| Portable, manifiesto, SHA-256 y ejecucion extraida | Aprobado | `PORTABLE_VERIFY=PASS`; 713 hashes; Desktop y CLI ejecutados |
| Validacion experimental nueva/incertidumbre predictiva | No disponible | No se agregaron datos experimentales en esta version |

## Alcance cientifico y preparacion comercial

Los puntajes, restricciones, persistencia y repeticion numerica se verificaron en casos automatizados. Refinar la malla comprueba sensibilidad numerica y convergencia bajo el solver vigente; no mide error respecto del motor real. Los puntajes son predicciones de modelo y la grilla finita no demuestra un optimo global.

La version esta preparada para distribucion tecnica. No esta validada para prediccion comercial de potencia, emisiones o durabilidad sin validacion experimental independiente, cuantificacion de incertidumbre y revision de fabricacion.

## Plan de correccion priorizado

1. Para sostener predicciones, obtener ensayos de banco independientes y repetibles; documentar sensores, condiciones y dispersion, y evaluar casos fuera de la calibracion.
2. Cuantificar incertidumbre de parametros/modelo y estudiar optimizacion robusta; esto requiere datos y criterios cientificos que el repositorio no provee.
3. Agregar comprobaciones de fabricabilidad, interferencia 3D, materiales y durabilidad con datos/criterios de ingenieria apropiados.
4. Medir tiempos en equipos representativos antes de publicar promesas de rendimiento.

Los puntos 1-3 son limitaciones cientificas/de ingenieria externas a las pruebas de software completadas; no se presentan como defectos ocultos ni como validaciones hechas.
