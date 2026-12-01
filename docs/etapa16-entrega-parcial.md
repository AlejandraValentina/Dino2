# Etapa 16 · cierre técnico de esta intervención

**Fecha:** 2026-12-01  
**Rama:** `stage16/calibration`  
**Base efectiva:** `80706c5fc88e613cd989f8a421f99168d9e9e835` (`bf677ef` lineage); expediente de investigación preservado.

## Dictamen

La intervención amplía y verifica la infraestructura de calibración, pero **no completa íntegramente la misión técnica**. Se conserva como entrega parcial y se dejan identificados los pendientes de software que no dependen de datos de motor. No se afirma calibración experimental. La verificación sintética, la identificación de componentes en bancos analíticos y la calibración experimental de un motor permanecen como resultados distintos.

No se alteraron parámetros físicos de solver para compensar observación; no se ampliaron guardias certificadas de etapa 15; el expediente científico y la referencia Stage 15 no se modificaron; no hubo push/merge ni inicio de etapa 17.

## Matriz de requisitos y pruebas

| Requisito | Capacidad y evidencia de aceptación | Estado / límite técnico restante |
|---|---|---|
| Contrato físico de observaciones y trazabilidad | Operador tipado por ruta/componente/plano/posición/fase/unidad/respuesta; las cuatro rutas registran presión con transductor de cámara. Pruebas de plano incompatible y respuesta temporal; contraejemplos archivados. | **Parcial.** Solo existe operador experimental de presión de cámara. Transfer sigue correctamente `ObservableUnavailable`; no hay toma física instrumentada de transfer. No existe todavía un registro completo para cualquier sensor/canal, ni contratos experimentales para pared, lámina, acústica, transporte y barrido. |
| Estados, errores, recursos y presupuestos | Estados inadmisibles excluidos del residuo; registros de intentos, hash/revisión/costo, caché, división de presupuesto y retención de condiciones válidas. Regresión de las cuatro rutas y ejecución paralela. | Parcial: requiere completar una contabilidad unificada para todas las fases del solver y todos los tipos de ejecución, según la misión. |
| Mapas Cd y cobertura | Ajuste positivo por nodos en log(Cd), cara/sentido/apertura/relación de presión, cobertura observada, incertidumbre nodal y prior de suavidad explícito; fuera de cobertura se rechaza; área cerrada cero. CLI y prueba sintética 2×2 por cara/sentido. | **Parcial.** El mapa calibrado no se importa como resultado optimizado al modelo de descarga 0D/ports-v4 ni su matriz de covarianza nodal/correlación se preserva en el formato nativo de campaña. Las series UPV/NACA del expediente no se convierten a Cd de ventana sin contrato de área y planos equivalente. |
| Covarianza geométrica | Propagación lineal y Monte Carlo determinista con validación SPD; prueba de concordancia entre ambas. | Parcial: es un servicio matemático independiente, todavía no está encadenado a áreas, fases, caudal y residuo físico de cada observación. |
| Láminas (L) | Operador modal analítico de masa/rigidez/amortiguamiento, energía y guardia de contacto; prueba modal. | No está conectado como binding/observador de campaña física con fuerza–alzada faseada, precursor/impacto y parámetro estructuralmente no identificable. |
| Térmica (T) | Red concentrada con balance energético cerrado; ajuste de Gi/Ga/C mediante dos transitorios con pared y calor independientes. Dataset analítico reproducible e identificado como `analytical`; CLI genera resultado. | Parcial: no hay binding/celda térmica integrado a los solvers ni importador de canales térmicos experimentales. El banco térmico identifica un componente, no el motor. |
| Acústica (A) | Respuesta compleja, reflexión/pasividad y límite `ka≤0.25`; ajuste al CSV digitizado Eindhoven. Reproduce beta=0.27327831, delta=0.6464591, J=49.186067, 25 puntos. | Parcial: calibrador de banco auxiliar, no está enlazado a presión de boca/reflexión compleja del solver acústico ni al contrato de fase/covarianza por frecuencia en campañas. |
| Transporte/barrido (J), combustión (C), fricción (F) | F: campaña física sintética y perfil físico con reoptimización; J/C bindings existentes. Guardias y errores se conservan. | Parcial: no existen operadores experimentales suficientes para balance de trazador, presión de combustión por ciclo, arrastre de banco y temperaturas con planos trazables. |
| Identificabilidad y covarianza | Bloques SPD, blanqueo, covarianza afín dependiente de parámetros, log-determinante; perfil de parámetros físicos con reoptimización de molestos, límites abiertos/modos competidores; SVD/Jacobiano escalado y prueba de correlación. | **Parcial.** El Jacobiano/SVD local condiciona con Σ en el óptimo, pero no deriva Σ(x) dentro de Fisher/SVD. No hay proyección singular explícita en subespacio resoluble (se exige SPD). La evaluación de perfiles físicos no es una búsqueda multimodo global independiente. |
| Refinamiento numérico y error experimental | Comparador separa dispersión numérica de sigma experimental y estandariza por observable; prueba sintética. | **Pendiente técnico.** No hay orquestación que ejecute automáticamente variantes de malla, tiempo, periodicidad y conjuntos por observable desde una campaña física, ni un presupuesto de error agregado. |
| Persistencia y recuperación | Checkpoint atómico versionado, huellas de campaña/observables/covarianza/bindings/controles y fingerprint runtime. `exact-replay` da secuencia determinista idéntica a corrida ininterrumpida; `approximate-restart` reinicia explícitamente desde mejor vector/semilla derivada. Prueba exacta, rechazo de sigma modificada y cancelación Desktop. | Parcial respecto a «continuación exacta»: exact replay recomputa desde el inicio; el checkpoint no guarda estado íntegro de búsqueda, RNG, caché y reservas de trabajo para reanudar el siguiente paso sin replay. No hay prueba de cierre abrupto en cada frontera de escritura. |
| CLI/Desktop | CLI ofrece campañas físicas, perfiles y calibradores acústico/Cd/térmico; Desktop permite campaña física, cancelación/checkpoint, perfil y bancos auxiliares. Suite Desktop 24/24 4T, 11/11 estudios, auditorías multi y calibración. | Parcial: las salidas de bancos auxiliares aún no forman campañas físicas integradas; falta flujo Desktop para elegir semántica y continuar checkpoint. |
| Bancos del investigador | Banco experimental digitizado Eindhoven reproducido, hash y clase `experimental-digitized`; resultados guardados. Banco analítico térmico y bancos sintéticos Cd/F son identificables por clase. | Los bancos UPV/NACA de Cd requieren equivalencia de área/planos; no se admiten como Cd de ventana sin tal reducción. No existe un banco experimental de motor con custodia, metrología completa y reserva independiente. |

## Auditoría del portable «Curva 4T»

La discrepancia era del script de auditoría: `scripts/audit-desktop.ps1` esperaba que el estado coincidiera con `^\d+ RPM`, mientras Desktop publica `11/11 RPM · …`. La simulación y publicación funcional del binario no eran la causa: una ventana viva alcanzaba `11/11`, la suite de UI terminaba y la captura confirmaba las curvas. La condición se amplió a `^\d+(?:/\d+)? RPM`; la auditoría posterior midió 2.452 ms para 4T y terminó 2T/Otto con `exit=0`. Se extendió el plazo a 240 s para evitar falsos positivos en equipos lentos.

## Ejecuciones realizadas en el árbol de desarrollo

- `dotnet build Dino2.slnx -c Release -m:1`: 0 advertencias, 0 errores.
- `tests/Dino2.Tests`: 31/31 grupos.
- `tests/Dino2.Desktop.Tests`: smoke UI principal y calibración, 24/24 checks 4T, 11/11 estudios, auditoría y multi Desktop; finalizó correctamente.
- CLI térmica analítica: clase preservada, objetivo 0.00018240981.
- CLI mapa Cd sintético: 16 nodos, cobertura 100 % para las cuatro combinaciones cara/sentido.
- CLI acústica digitizada: referencia Eindhoven reproducida con los valores anteriores.
- Auditoría de Desktop en portable previo: completada tras corregir expresión de estado; la publicación final de esta intervención aún debe verificarse en extracción limpia.

## Puertas científicas

A0 (protocolo), A1 (datos de motor), A4 (calidad experimental) y A5 (reserva/reproducción independiente) continúan abiertas por falta de protocolo firmado, datos crudos compatibles, metrología y custodio/reserva. A2 y A3 tienen pruebas sintéticas y analíticas nuevas, pero siguen parciales por los pendientes de operadores, acoplamiento de incertidumbre y refinamiento de la matriz. Estos impedimentos científicos no justifican cerrar los pendientes técnicos enumerados arriba.

## Artefactos

La regresión integral desde worktree limpio concluyó con `STAGE16_REGRESSION=PASS`, incluida la suite Desktop y las cuatro rutas físicas sintéticas. El portable versionado está en `artifacts/Dino2-stage16-final-r1-win-x64.zip`; contiene `Dino2.Desktop.exe`, CLI autocontenido, ejemplos JSON/CSV y documentación. Su extracción limpia verificó el manifiesto, reprodujo acústica Eindhoven, ajustó los bancos analítico térmico y sintético Cd, generó una campaña 4T física, recuperó F-69, calculó un perfil y recuperó un checkpoint interrumpido por replay exacto. El Desktop extraído pasó la auditoría 4T/2T/Otto. Logs, campañas, resultados y manifiesto íntegro se conservan en [evidence/stage16-final-r1](../evidence/stage16-final-r1/README.md).

La auditoría de “Curva 4T” corresponde al matcher corregido en `scripts/audit-desktop.ps1`, no a regresión funcional del ejecutable. El empaquetador incluye CSV auxiliares y usa el nombre versionado `Dino2-stage16-final-r1-win-x64.zip`; los ZIP previos permanecen intactos.

## Cierre de integración física · r2

La revisión r2 parte de `834916a`. El mapa Cd tiene ahora una vía de integración física: el ajuste guarda transformación explícita de apertura física a apertura del solver; el instalador incorpora mapas por dirección al proyecto 2T 0D o ports-v4; cada mapa nativo conserva cobertura, procedencia, incertidumbre por nodo y covarianza; los bindings de campaña pueden ajustar nodos identificados por ruta y cara. La aceptación debe recorrer calibrador → instalador → configuración guardada → solver para producir observables → optimizador → resultado y checkpoint. La prueba de aceptación correspondiente usa una malla reducida legal y está en `Dino2.Tests`; sus mediciones son sintéticas.

También se añadió a la información de Fisher la contribución de derivadas de covarianza dependiente de parámetros. Esto no implementa todavía una proyección singular a subespacio resoluble; se siguen rechazando covarianzas no SPD.

| Requisito de cierre | Implementado | Integrado | Verificado con solver | Identificado experimentalmente | Puerta externa |
|---|---|---|---|---|---|
| Ajuste Cd y preservación nodal | Sí | Sí, mapa 0D agregado y puertos por cara/sentido | Sí, campaña sintética activa en 0D y ports-v4 | No | Sí, para cualquier motor real |
| Incertidumbre/covarianza del mapa | Sí, metadatos y diagnósticos de nodos | Parcial: queda asociada al mapa efectivo; la covarianza no se transforma todavía en likelihood conjunto de la campaña de solver | Sí para uso del mapa; no para cobertura estadística conjunta de la inferencia física | No | Sí |
| Geometría incierta hacia predicción/residuo | Propagador matemático existe | No, permanece separado de la configuración/observables físicos | No | No | No: es pendiente de software |
| Operadores L/T/A/J/C/F | Bancos y bindings parciales preexistentes | Parcial; no están todos ligados a operadores de medición con semántica física | Parcial, por los ensayos r1 y campañas F/2T previas | No, salvo banco digitizado de impedancia, que no identifica un motor | Sí para los datos de componente; no para integración de software pendiente |
| Covarianza dependiente del vector | Sí, derivada incorporada a Fisher | Sí en inferencia gaussiana local | Sí, prueba matemática de Fisher; falta aceptación de extremos/matriz dentro de campaña solver | No | No |
| Proyección explícita singular | No | No | No | No | No: pendiente de software |
| Refinamientos espaciales, temporales, periódicos y conjuntos orquestados por observable | Comparador aislado | No | No | No | No: pendiente de software |
| Continuación desde el siguiente paso del optimizador (RNG/caché/reservas) | No; exact-replay y approximate-restart existentes | No | No | No | No: pendiente de software |
| Desktop/CLI para flujo físico | CLI ajusta e instala mapas; campañas físicas existentes; Desktop puede abrir proyectos y ejecutar campañas | Parcial; falta flujo de calibrar-instalar mapa y continuar estado interno en Desktop; bancos no se importan automáticamente como campaña | CLI/solver sí para mapa; Desktop r2 portable requiere regresión limpia | No | No |

La matriz anterior separa cuatro estados de aceptación y el origen del bloqueo: “identificado experimentalmente” queda en No porque no se recibieron campañas de motor con metrología/custodia suficiente. Los pendientes “No” que dicen software no quedan justificados por la ausencia de esas mediciones. Por ello **esta revisión sigue siendo una entrega parcial y no cierra técnicamente la misión integral**, aunque el circuito Cd tenga una ruta solver-in-the-loop adicional.

La CLI añade `--install-cd-map fit.json base-2t.json salida-2t.json target face direction [pathIndex]`. `scripts/publish.ps1` genera el nombre nuevo `Dino2-stage16-final-r2-win-x64.zip` y destino de extracción independiente; conserva el ZIP r1.
