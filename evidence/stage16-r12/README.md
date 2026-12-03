# DINO2 · Etapa 16 r12

La revisión parte de `c750cbb` en `stage16/calibration-final`. El código de producción del portable corresponde a `73f6eba`. El expediente r10 conserva la caracterización física, la comparación C-4T, el continuador y los datos de referencia. [Expediente r10](../stage16-r10-partial/README.md)

## A. Dictamen técnico dentro del dominio declarado

**STAGE 16 TECHNICALLY COMPLETE WITHIN DECLARED DOMAIN / EXPERIMENTAL ACCEPTANCE OPEN**

El dominio comprende campañas con configuraciones válidas y observables disponibles en los cuatro solvers, con periodicidad aceptada por la ruta activa, procedencia explícita y covarianza válida. La disponibilidad de un observable concreto depende del modelo y del plano. Una estimación local describe el vector del ajuste y los controles ensayados. Para Cd, la elegibilidad de la incertidumbre depende además del diagnóstico de resolución del caso.

### Cd y resolución numérica

Se repitieron pares simétricos del mismo modo correlacionado a 5000 rpm y se refinó admisión y escape por separado, con paso máximo de 0,08125° y tolerancia periódica de 6,25 × 10⁻⁶. El caso conserva el contorno histórico de r10. Se usa como contraejemplo numérico. Los resultados son derivadas firmadas de potencia en W por sigma del modo.

| Celdas admisión/escape | MUSCL a 0,25 sigma | MUSCL a 0,5 sigma | Primer orden a 0,25 sigma |
|---|---:|---:|---:|
| 27/41 | −0,058344 | −0,058585 | −0,035469 |
| 41/41 | −0,058322 | — | — |
| 27/62 | −0,037306 | — | — |
| 41/62 | −0,036892 | −0,036901 | −0,040936 |

Aumentar solo la malla de escape explica casi todo el salto espacial de la serie MUSCL. La cuadratura independiente de presión por cambio de volumen sitúa cerca de 0,0215 W por sigma de la diferencia en el trabajo de cilindro entre 0° y 90° PMS. En las trazas consultadas, la transferencia usa la tobera isentrópica, con inversiones de caudal y razones de presión de 0,7007 a casi 1. La reducción cubre el rango de aperturas observado y las dos amplitudes. Los pares convergen en 63 o 64 ciclos y las evaluaciones temporales y periódicas del expediente r10 tienen efectos menores. La sensibilidad a la malla también existe con primer orden y cambia de signo. La evidencia acota el efecto a la discretización del escape y su acoplamiento al trabajo de expansión. Los diagnósticos disponibles registran pasos rechazados y régimen de descarga. La activación por celda del limitador queda fuera de esa observación. [Trazas MUSCL](cd/muscl-trace-summary.json) · [Control de primer orden](cd/first-order-trace-summary.json) · [Pasos refinados de r10](../stage16-r10-partial/cd/r10-Cd-fourth-level-refinement.json)

El presupuesto absoluto y el diferencial se exportan por separado. Ante un diferencial no resuelto, el ajuste auditado conserva las estimaciones y marca indeterminados los parámetros libres. Los intervalos, las correlaciones y la covarianza de parámetros del ajuste auditado quedan vacíos. Las magnitudes propagadas en el expediente de refinamiento sirven para reproducir el diagnóstico. Un ajuste Cd previo a esta comprobación lleva `PendingDifferentialRefinement`. El ajuste auditado se vincula por SHA-256 a la campaña que generó el ajuste.

En el vector Cd = 0,72, el caso 8/12 → 12/18 clasifica `WithinNumericalBudget` y 12/18 → 18/27 clasifica `NumericallyUnresolved`. Las dos auditorías contabilizan 25 corridas cada una. Para el vector 0,82 en la segunda serie, el diferencial conjunto fue 9,32 %, dentro del criterio del 10 %. La precisión local depende del vector y de los controles. Se rechazó reutilizar un ajuste tras modificar la observación del caso favorable. [Favorable](cd/cd-stable/audit.json) · [Desfavorable](cd/cd-unresolved/audit.json) · [Otro vector](cd/bound-vector-audit-r11.json) · [Campaña alterada](cd/changed-cd-campaign.log)

Una prueba separada ensancha el insumo incierto hasta que una sonda simétrica exige un Cd negativo. Con estado nominal periódico, el rechazo de esa sonda queda en el expediente, la evaluación absoluta sigue disponible y el estado global queda como `NumericallyUnresolved`. [Sonda rechazada](cd/failed-probe-retry-audit.json)

### Acústica y mediciones

El plano `uniform-reciprocal-lossy-stinger-probe` requiere atenuación no negativa en Np/m y número de onda de fase positivo en rad/m para cada armónico. El traslado usa una línea uniforme, recíproca, de onda plana, con gas en reposo y referencia modal común entre la boca y la sonda. Para la convención `exp(+iωt)`, el factor de ida y vuelta es `exp[−2(α+iβ)d]`. La respuesta de la sonda se aplica después. La operación utiliza constantes de propagación declaradas por el banco. Las guardias de la boca, la traza incidente y el límite `ka≤0,25` siguen activos. La matriz de presión y caudal complejo verificó los armónicos 2 y 4 con error complejo inferior a 2 × 10⁻¹⁶. Con observaciones solo en la sonda disipativa a 0,04 m, el ajuste físico recuperó `δ=0,7716` y `β=0,45` con J=0, cinco evaluaciones y ocho corridas. La pérdida conservó el estado `PartiallyIdentified`. Se rechazó el plano cónico y la reutilización de un estado templado a otras RPM. [Comparación](acoustic/comparison.json) · [Ajuste desde la sonda](acoustic/lossy-fit.json) · [Plano rechazado](acoustic/rejected.log) · [Estado inicial incompatible](acoustic/incompatible-fit-failures.json) · [Referencia primaria NIST TN 1994, apéndice B](https://nvlpubs.nist.gov/nistpubs/TechnicalNotes/NIST.TN.1994.pdf)

Los canales 2T de impulso de asiento, impulso de tope y energía de impacto son integrales del libro de balance de un ciclo completo. Una lámina estática se rechaza para esos canales. La comparación recuperó 0,0001616827 N·s en el asiento, 0 N·s en el tope y 0,0001384602 J de disipación de impacto. La temperatura de pared se toma como media axial del componente activo y el calor local como integral firmada de los ductos del miembro. En la referencia de pared resultaron 589,1691 K a 10° y −13,72154 J por ciclo. Las tomas de rama 2T, composición húmeda y fases locales de red conservan las referencias r10. [Comparación de componentes](contracts/comparison.json) · [Rama, fases y especies](../stage16-r10-partial/README.md)

El ejemplo de red 2T a 4000 rpm llegó a régimen periódico con el estado inicial nominal y con temperatura gaseosa inicial escalada por 0,98 y 1,02. Las tres potencias indicadas quedaron entre 5008,10 y 5008,23 W. Un ensayo de lámina de acero con dos semillas permaneció fuera de la tolerancia periódica y conservó el diagnóstico del colector. Con arranque acústico autenticado, los cambios numéricos requieren un estado de inicio compatible para cada variante. La auditoría registra esta condición como límite de control después de confirmar el estado nominal. [Semillas periódicas](contracts/periodic-seeds-retry.log) · [Ejemplo sin convergencia](contracts/seed-1.05.log) · [Límite del refinamiento acústico](acoustic/warm-refinement.json)

### Matriz de cierre

| Requisito | Clasificación | Alcance o comprobación |
|---|---|---|
| Cd 0D y ports-v4 | Satisfecho dentro del dominio declarado | Ajuste, instalación, cobertura por cara y sentido, correlación nodal y condicionamiento. Los insumos explícitos aceptan covarianza cruzada. Los bloques automáticos de mapas instalados son independientes. |
| Resolución de Cd | Satisfecho dentro del dominio declarado | El criterio conjunto exige concordancia diferencial y presupuesto absoluto. Una comparación desfavorable retira la precisión del ajuste auditado. |
| Sensibilidad de Cd a malla | Restricción científica explícita | El caso histórico 27/41 → 41/62 queda excluido de inferencia de incertidumbre. El contraste en 18/27 → 27/41 tampoco amplía el dominio por sí solo. |
| Incertidumbre geométrica | Satisfecho dentro del dominio declarado | La referencia 32 corridas de r6 contrasta el alesaje común y la correlación de observaciones dentro del dominio perturbado. |
| L / Lámina | Satisfecho dentro del dominio declarado | Lámina dinámica, alzada, fuerza, presión y balances de contacto. Los impulsos individuales temporalmente resueltos requieren otro contrato de medición. |
| T / Térmica | Satisfecho dentro del dominio declarado | Pared dinámica, media axial, pérdidas de cámara y balance local de ductos. Una potencia por celda o una lectura de termopar puntual queda fuera de este contrato. |
| A / Acústica | Satisfecho dentro del dominio declarado | Núcleo pasivo certificado y traslado en línea uniforme recíproca de parámetros de propagación declarados. |
| Propagación acústica general | Restricción científica explícita | Los planos con conicidad, flujo medio o propagación no recíproca quedan fuera del contrato de sonda. |
| J / Transporte y barrido | Satisfecho dentro del dominio declarado | Marcador fresco, caudal orientado, masa retenida, reflujo y caras del ducto de transferencia activo. El modelo agregado carece de tomas de rama. |
| C / Combustión | Satisfecho dentro del dominio declarado | Presión por fase, liberación de calor donde existe, composición húmeda de cámara y optimización conjunta con perfiles. |
| F / Fricción | Satisfecho dentro del dominio declarado | Continúa F-69. Un régimen puede dejar indeterminados ambos términos; la referencia de dos regímenes separa los efectos. |
| Covarianza dependiente del vector | Satisfecho dentro del dominio declarado | El Fisher combina Jacobiano y derivada de covarianza. La referencia escalar usa `1/σ² + ½[(∂σ²/∂θ)/σ²]²` y verifica el resultado a dos pasos. Los diagnósticos conservan ambos desacuerdos. |
| Cambios de soporte y solución | Satisfecho dentro del dominio declarado | Se rechazan los cambios de soporte de covarianza. Los perfiles distinguen mínimos competidores en la rejilla y contabilizan evaluaciones y corridas por fase. [Rechazo r12](optimization/changing-support.log) |
| Estados iniciales | Satisfecho dentro del dominio declarado | Verificación con tres semillas del ejemplo de red, rechazo explícito del estado acústico con otras RPM y requisito de certificación independiente cuando cambia la malla acústica. |
| Optimización y continuidad | Satisfecho | Presupuestos y contadores, continuación real de coordenadas y simplex, cancelación, descarte de un checkpoint incompatible y recuperación de diagnóstico y publicación. El portable r12 reproduce J=0,550846 en 176 corridas en C-4T. [C-4T](optimization/c4-simplex-result.json) · [Interrupción y continuación](optimization/simplex-publication-final.log) |
| Contabilidad e inspección Cd | Satisfecho | Las corridas nominales y de sonda se contabilizan por variante. Desktop muestra nodo, presión, apertura, cara, sentido, intervalos, correlaciones y fuente. |
| Sensores ajenos al estado modelado | Restricción científica explícita | Un canal físico ausente en la ruta se rechaza. Un plano arbitrario, una concentración óptica local o un sensor puntual de impacto carecen de representación equivalente. |
| Evidencia de motor y reserva | Pendiente de datos experimentales | Metrología, series independientes, tolerancias acordadas y custodia de la reserva siguen separadas de la verificación de software. |

La regresión integral desde el árbol limpio y la verificación del ZIP desde una extracción independiente terminaron con PASS. Core completó 43 de 43 grupos. La verificación del portable comprobó sus 699 entradas, los cuatro solvers, Desktop, la instalación de Cd, la acústica digitizada, los refinamientos y la continuación. La prueba adicional de Desktop inspeccionó la incertidumbre nodal desde ese mismo portable. [Regresión](verification/regression.log) · [Extracción](verification/portable/status.txt) · [Prueba Desktop](verification/desktop-nodes.log) · [SHA-256 del ZIP](verification/portable.sha256)

La auditoría cierra los defectos técnicos reproducidos en las rutas admitidas. Los límites numéricos y físicos observados figuran como restricciones en la matriz. La etapa 15 certificada, los ZIP previos y las referencias MahApps se preservan. La etapa 17 sigue sin iniciar. [ZIP anteriores](verification/preserved-zips.sha256) · [Referencias](verification/preserved-branches.txt)

El verificador de interrupción espera el final de búsqueda y observa la aparición del checkpoint de diagnóstico en una ruta nueva. Luego lee el archivo con el proceso detenido. Windows puede denegar un reemplazo si un observador externo mantiene abierto el destino, por lo que el verificador consulta la existencia del archivo durante la publicación. [Recuperación verificada](optimization/simplex-publication-final.log)

### Reproducción

`scripts/verify-stage16-cd-mesh-traces.py` ejecuta los pares sobre las cuatro mallas y reduce sus trazas en intervalos de 30°. La opción `--first-order` repite los dos extremos con el esquema de primer orden. `scripts/verify-stage16-declared-domain.py` ejecuta los casos `cd-stable`, `cd-unresolved`, `acoustic` y `components` desde un CLI publicado. `scripts/smoke-stage16-calibration.ps1` acepta `-CdPhysicalCampaign` para probar la inspección desde Desktop. El expediente conserva las rutas usadas y las sumas de las trazas crudas, que están en `artifacts/stage16-r11/cd-traces` y `artifacts/stage16-r11/cd-first-order`.

## B. Dictamen experimental

**Aceptación experimental abierta.** Eindhoven conserva su clasificación de banco experimental digitizado. Las campañas nuevas son comprobaciones sintéticas o analíticas. A0, A1, A4 y A5 siguen abiertas. A2 y A3 son parciales. [Puertas y requisitos de datos](../stage16-r10-partial/README.md)
