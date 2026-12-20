# SCI-05 · Plan científico reproducible

**Destino previsto en el repositorio:** `docs/autonomy/reports/SCI-05-research.md`  
**Rol:** investigador, sin edición de producto en esta sesión.  
**Tarea:** `SCI-05`, stream `science`, depende de `SCI-02`, `SCI-03` y `SCI-04`.  
**Fecha de la copia analizada:** 2026-12-20.

> **Declaración de método.** En esta sesión no se ejecutaron pruebas, no se usó terminal, no hubo acceso web y no se escribió ningún archivo. El manifiesto de la copia declara expresamente que «los tests no se ejecutaron en esta copia» (`_hybrid_evidence/manifest.json:19`). Los estados de suites y métricas citados proceden de informes previos del árbol (`SCI-01` a `SCI-04`, `REG-SCI-01` e `INVENTARIO`), no de ejecuciones de esta revisión. Este texto es el contenido completo del informe para su archivo por el orquestador/implementador; no se afirma que ya esté guardado en el destino previsto.

Abreviaturas usadas en las citas: `SCI-01` = `docs/autonomy/reports/SCI-01-research.md`; `SCI-02` = `docs/autonomy/reports/SCI-02-research.md`; `SCI-03` = `docs/autonomy/reports/SCI-03-research.md`; `SCI-04` = `docs/autonomy/reports/SCI-04-research.md`; `SCI-02-impl`, `SCI-03-impl`, `SCI-04-impl` = informes de implementación homónimos; `validación` = `docs/validacion-experimental.md`; `fuentes` = `docs/investigacion/fuentes.md`; `referencia` = `docs/referencia-cientifica.md`.

---

## 0. Resumen ejecutivo y veredicto inicial

1. **El plan no declara validación experimental de ningún motor.** El estado conservado es `13 FAILED / 177 NOT VALIDATED / 0 VALIDATED` para la campaña etapa 3 y todos los veredictos por capacidad son `NOT VALIDATED`/`RESTRICTED` (`SCI-01:20`). La misión exige distinguir implementación, verificación numérica y validación experimental y «nunca declarar validado algo sin datos reproducibles» (`docs/autonomy/MISSION.md:7`).
2. **No existe todavía un conjunto experimental que cierre la cadena completa** —geometría medida, condiciones, combustible declarado, observables sincronizados, incertidumbre y reserva independiente— para el dominio iso-octano implementado en Dino2 (`SCI-01:117`; `SCI-03:49`; `validación:18-28`).
3. **X30 Fig. 10 es diagnóstico, no validación**, porque la misma curva motivó la selección de hipótesis, es fuente única, no existe partición congelada y par/trabajo son derivados correlacionados de la misma potencia (`SCI-02:36-41,43`).
4. **TCC-III fired está bloqueado con causa separada**: acceso HTTP 403 al conjunto fired, combustible metano/propano fuera del dominio iso-octano y ausencia de alternativa pública con derechos y observables suficientes; el 404 del DOI motored no es causa del bloqueo fired (`SCI-03:20-22,53`). El conjunto motored continúa solo como diagnóstico de bombeo/pseudoaire (`SCI-03:54`).
5. **Los bancos Blair 1990/1996 son referencia de modelo, no validación de motor** (`SCI-04:12,50`). Deben mantenerse separados y digitalizarse por series sin fusionar salidas teóricas y puntos TEST (`SCI-04:26,36-39,43-46`).
6. **El único gate numérico inmediato con causa concreta es la suite completa Reactive** para confirmar en ejecución el arreglo REG-SCI-01 ya presente en código según `SCI-04:16` y `SCI-04-impl:16`. Los selectores parciales citados por `SCI-04-impl:33-37` son diagnóstico y no sustituyen la suite completa (`SCI-04:86`; `SCI-04-impl:37,49`).
7. **La validación experimental de un motor solo podrá declararse tras el camino de este plan**: verificación sin ajustar el motor, identificación por etapas, partición congelada antes de ajustar, predicciones archivadas antes de abrir la reserva y métricas/definiciones fijadas de antemano (`validación:32-37,51,53`).

**Veredicto científico inicial de SCI-05: plan formulado; validación experimental `NOT VALIDATED` / `PENDIENTE`.** La misión ordena informar `PENDIENTE/INCOMPLETO` cuando falta evidencia y no prometer certificación científica (`docs/autonomy/MISSION.md:22`).

---

## 1. Taxonomía obligatoria: literatura, implementación, verificación, validación e hipótesis

Cada afirmación futura deberá llevar una de estas etiquetas. Re-etiquetar un resultado ya usado para seleccionar hipótesis o calibrar parámetros lo degrada automáticamente a diagnóstico (`SCI-01:22`; `SCI-02:32,43`; `validación:36`).

| Etiqueta | Definición operativa | Qué permite afirmar | Qué NO permite afirmar | Base en la copia |
|---|---|---|---|---|
| **Literatura / ajuste publicado** | Ecuación, coeficiente o figura procedentes de una fuente externa, con procedencia conservada por dato: unidad, página/figura, condiciones y categoría `measured_raw`, `digitized`, `published_fit`, `published_simulation`, `assumed`, etc. (`fuentes:8`) | «El cierre reproduce/contrasta con el ajuste publicado dentro de su dominio» | Validar Dino2 en un motor concreto; reproducir coeficientes ajustados ajenos es reproducción de ese ajuste, no validación independiente (`validación:3,14`; `SCI-01:22`) | `fuentes:8`; `SCI-04:50,82` |
| **Implementación** | Existe código con configuración, dominio declarado y avisos; no implica exactitud física (`SCI-01:18`). | «La opción existe, está acotada y se anuncia» | Exactitud, convergencia o representatividad física | `SCI-01:18,66` |
| **Verificación numérica** | Evidencia reproducible de cálculo: conservación, casos analíticos/cerrados, propiedades, refinamiento, periodicidad y suites (`SCI-01:19`; `validación:33`). | «El cálculo satisface balances y resuelve el modelo declarado» | Exactitud frente a un motor real; una diferencia pequeña entre mallas sigue requiriendo evidencia de resolubilidad y no implica exactitud física (`referencia:27`; `SCI-01:127`) | `SCI-01:19,121-127` |
| **Calibración identificada** | Parámetros estimados por etapas con partición congelada, valores previos/posteriores, método, incertidumbre y rango declarados (`validación:34-35`). | «Estos parámetros se identificaron con estos datos y esta incertidumbre» | Validez fuera de la partición usada para identificarlos | `validación:32,34-35` |
| **Validación experimental** | Predicción congelada evaluada contra datos medidos independientes, con geometría, condiciones, incertidumbre y reserva fuera del ajuste (`SCI-01:20`; `SCI-02:92`; `validación:36`) | «Caso concreto validado en el dominio, métricas y casos informados» | Sello universal para otros motores, combustibles o modificaciones; la comparación A/B sigue siendo sensibilidad hasta medir original y modificación (`validación:53`) | `validación:36,53`; `SCI-01:20` |
| **Hipótesis** | Explicación falsable de una discrepancia, con observable discriminante declarado antes del contraste (`MISSION:16-17`). | «Se contrasta esta alternativa contra esta otra midiendo este observable» | Elegirse por igualar una única curva; escoger variantes no medidas para igualar el banco confunde calibración con física (`SCI-02:88`) | `SCI-02:75-88`; `MISSION:17` |

Reglas transversales del plan, derivadas de la misión y del protocolo vigente:

- **R1. Sin invención.** No se inventan fuentes, datos, tolerancias ni pruebas (`MISSION:16`; `AGENTS.md:3`).
- **R2. Literatura ≠ hipótesis propia ≠ dato medido.** Toda serie externa retiene categoría de procedencia y localizador (`fuentes:8`); un parámetro desconocido se estima como tal y se estudia su incertidumbre o se excluye el caso, no se convierte en «experimental» por tomarlo del ejemplo (`validación:28`).
- **R3. Nada de calibración arbitraria a un único resultado.** Está prohibido seleccionar geometría efectiva, acceso al escape, mezcla o fricción porque minimizan el RMSE de la única curva disponible (`SCI-02:43,88,104`).
- **R4. Progresión por etapas.** Primero solver sin ajustar el motor; después intercambio/pérdidas; combustión solo con casos reservados para ella; la combustión no compensa admisión o fricción incorrectas (`validación:33-35`).
- **R5. Informar lo malo.** Se informan también resultados malos y fallos de dominio/convergencia, y no se recalibra con los casos de validación conservándolos como «independientes» (`validación:36`).

---

## 2. Hipótesis registradas

### 2.1 Hipótesis de clasificación ya contrastadas (cerradas salvo dato nuevo)

Estas hipótesis no se reabren por preferencia; solo cambian con evidencia nueva del tipo indicado.

| ID | Hipótesis | Contraste registrado | Estado para SCI-05 |
|---|---|---|---|
| C1 | Los bancos Blair validan un motor Dino2 | Fig. 3.16 Blair 1996 son «ajustes publicados a datos experimentales volumétricos, no mediciones individuales»; en Blair 1990 los puntos TEST son mediciones de banco separadas de la salida teórica del Prog. 3.2 y la pureza de escape Fig. 3.19 es teórica (`SCI-04:25`) | **Refutada.** Blair = referencia/contraste de modelo (`SCI-01:86,108`) |
| C2 | Blair 1990 y 1996 son intercambiables | 1990: `log(1-SE)=M·SR+C`, Prog. 3.2 incremental; 1996: ajuste cuadrático `SEv=1-exp(g)`, temperaturas separadas y conversión masa↔volumen; FMEP 100 en 1990 frente a 105 en 1996 (`SCI-04:26,36,43-45`) | **Refutada.** Series separadas obligatorias |
| C3 | «Entrainment bloqueado» significa «entrainment no implementado» | Coexisten el banco cuasidemensional bloqueado para simulación normal (`SCI-01:52`) y el entrainment dos-zonas 1.7 opt-in implementado (`SCI-01:51,66`; `SCI-04:27,58`) | **Refutada en su forma simple.** Hay dos escalones distintos que no deben confundirse (`SCI-04:13-15`) |
| C4 | El fallo Reactive REG-SCI-01 sigue presente en el código de la copia | La guarda que omite el chequeo de dominio con zona no quemada vacía (`massU <= 1e-14`) está presente y la tasa es cero en ese caso (`SCI-04:16,28,62`; confirmado en código por `SCI-04-impl:16`) | **Refutada en código; verificación ejecutada pendiente.** Sin ejecutar la suite completa no se afirma 24/24 (`SCI-04:86,96`) |
| C5 | El indicador de knock predice detonación o declara motores seguros | El propio código declara que `I<1` «no declara seguridad» y que ON 80–100 PRF se extrapola a gasolina comercial por el usuario (`SCI-04:17,29,66-69`) | **Refutada.** Diagnóstico con avisos; no predictivo ni de seguridad (`SCI-04:69`) |
| C6 | Wiebe es un modelo predictivo de combustión | «Wiebe prescribe fase y conversión» y sus parámetros no están calibrados para Dino2 (`SCI-04:30`; `referencia:31`) | **Refutada.** Ley prescrita, predeterminada operativa, no predicción de llama |

### 2.2 Hipótesis físicas abiertas para la discrepancia X30

La pregunta que agrupa estas hipótesis es la formulada en `SCI-02`: la brecha está acoplada a la forma resonante del barrido de escape y **no está identificado** cuál de geometría efectiva, flujo pulsante, distribución, atrapamiento, admisión o combustión la causa cuantitativamente (`SCI-02:30`). Ninguna se elige para igualar la curva (`SCI-02:77,88`).

| ID | Hipótesis alternativa falsable | Evidencia local de sensibilidad (atribuida, no recalculada en esta sesión) | Observable discriminante exigido |
|---|---|---|---|
| X-H1 | La geometría efectiva del escape (colector curvo + silenciador, longitud acústica real) difiere de la reconstrucción Fig. 9 segmentada y desplaza la resonancia de barrido | La homologación da cotas y no una conversión inequívoca a ductos rectos; las particiones 45/45/40 mm y fracciones 0,343/0,343/0,314 son estimaciones, no mediciones (`SCI-02:18,66`); hay discontinuidades de masa/potencia entre regímenes (`SCI-02:81`) | Geometría interna medida del escape completo (volumen y longitud acústica) + presión pulsante en varias estaciones de escape sincronizada con ángulo (`SCI-02:66-67,81`) |
| X-H2 | La mezcla turbulenta jet–bulk real (`τ = lT/u′`, energía de entrada desde caudal/velocidad/presión/área/momento) difiere del `τ` global 0,4 ms + acceso 0 ensayado | Ortenzi y Bossaglia describen ese modelo para X30 y advierten que sus coeficientes requieren calibración experimental/CFD; Dino2 no contiene velocidades de chorro espaciales ni energía turbulenta (`SCI-02:82`) | Velocidad/presión sincronizadas, masa atrapada y fracción cortocircuitada medidas, no simuladas (`SCI-02:68,82`) |
| X-H3 | El acceso al escape está dominado por la fracción de sección ocupada por el chorro | Acceso 0,5 a 13 500 rpm cambia la potencia efectiva 27,228 → 12,373 kW y la masa atrapada 133,639 → 74,880 mg en el diagnóstico archivado (`SCI-02:59,83`) | Composición de escape y cortocircuito medidos como indicador de atrapamiento (`SCI-02:68,83`) |
| X-H4 | La fricción correcta es la correlación Blair 1996 (FMEP = 105 × carrera[m] × RPM), otra correlación legacy o, preferentemente, FMEP medida | Blair mejora 11 500 rpm (−5,400 kW de error) pero empeora 12 500 (+3,060), 13 500 (+12,952) y Junior (−5,278): no mejora consistentemente la curva completa (`SCI-02:59,84`) | FMEP medida (arrastre/desaceleración) y par de banco independiente del cálculo de potencia, con accesorios y condiciones de banco declarados (`SCI-02:70,84`; `validación:26`) |
| X-H5 | La admisión real tiene alzadas dinámicas de lámina y Cd por sentido/área efectiva distintos de los supuestos | `capacidad.csv` fila 6 (citada en `SCI-02:85`): alzada dinámica y caída de presión faltantes; el modo modal está verificado analíticamente sin lift medido (`SCI-01:36`) | Alzada de lámina frente a ángulo de cigüeñal y caída de presión de admisión (`SCI-02:69,85`) |
| X-H6 | La combustión/cámara (squish, avance, mezcla rica fuera de dominio) explica parte de la brecha en bandas altas | Cuatro puntos Junior ≥14 000 rpm `OutsideDomain` con residual total al encendido 0,30057–0,32401 frente a guarda 0,30 (`SCI-02:56,86`); Wiebe prescribe fase sin predicción de llama (`referencia:31`) | p(θ) medida, CA10/50/90 con método de inferencia declarado, caudal de combustible y composición; combustible documentado, no iso-octano supuesto (`SCI-02:72,86`; `validación:35,51`) |

**Regla de decisión X30 (síntesis SCI-05).** Con geometría y observables medidos, cada hipótesis se acepta solo si mejora la predicción en la reserva congelada dentro del umbral pre-registrado (§7); una mejora de RMSE global en la Fig. 10 usada para seleccionar la hipótesis no acepta ninguna hipótesis (`SCI-02:43,92`).

### 2.3 Hipótesis abiertas 4T / TCC-III

| ID | Hipótesis | Evidencia local | Observable discriminante |
|---|---|---|---|
| T-H1 | La sobreestimación del pico motored TCC-III procede de temperatura de gas atrapado, geometría de frontera o contorno térmico mal identificados | El contraste motored «sobreestima pico; calibración indecidible por temperatura, gas atrapado y geometría de frontera» (`SCI-03:28`); la discrepancia no está atribuida entre escenarios sin probabilidad (`SCI-03:34`) | Medición de contorno completa con tolerancias de geometría y temperatura de pared/gas declaradas (`SCI-03:34,56`) |
| T-H2 | Los depósitos ideales del contraste son el término dominante del error de pico/fase | «Depósitos ideales; recuperar presión de puerto y caudal de la misma sesión» (`SCI-03:28,56`) | Presión de puerto y caudal de la misma sesión que la traza de cámara (`SCI-03:56`) |
| T-H3 | Un conjunto fired de metano/propano podría validar el modelo actual sustituyendo iso-octano | El protocolo prohíbe asignar iso-octano a metano/propano y exige campaña propia con combustible y coeficientes/condiciones propios (`SCI-03:21,53,56`) | No es observable: es incompatibilidad de dominio. Solo se desbloquea con termodinámica/combustión de ese combustible o con una campaña propia iso-octano que cumpla los datos mínimos (`validación:20-26`) |

### 2.4 Hipótesis numéricas y de identificabilidad abiertas

| ID | Hipótesis | Estado y evidencia | Condición de cierre |
|---|---|---|---|
| N-H1 | La guarda REG-SCI-01 corrige la raíz sin relajar el dominio de correlación | Causa raíz: chequeo de dominio aplicado a la temperatura sustituida (~2009 K) cuando `massU <= 1e-14`, con tasa correctamente cero (`REG-SCI-01:7-9,62,86-93`); el arreglo no modifica el rango 350–700 K (`REG-SCI-01:126`) | Suite Reactive completa 24/24 y caso EVO=500° superando 457,2741° sin excepción, manteniendo el rechazo con masa fresca fuera de rango (`REG-SCI-01:132-139`). Pendiente de ejecución (`SCI-04:16,86`) |
| N-H2 | Existe un punto 2T representativo de entrainment aceptable dentro de dominio sin alterar la distribución | El punto representativo 2T no está aceptado: límite 750 K y referencia incompleta (`SCI-01:82,135`; `SCI-04:15,59`) | Punto 2T dentro de dominio aceptado con refinamiento; hasta entonces multicilindro/Desktop bloqueados (`SCI-04:91`; `SCI-01:53-54,159`) |
| N-H3 | Intensidad turbulenta, escala, núcleo/kernel, bujía, avance y pérdida térmica son separables antes de calibrar | Sin esa separación, calibrar combustión absorbe errores de admisión/fricción (`validación:34`); la tarea explícita es identificarlos por separado (`SCI-01:172`; `SCI-04:91`) | Observables por subsistema (arrastre/caudales, térmica, FMEP) antes de tocar combustión (`validación:34`) |
| N-H4 | La convergencia observada implica exactitud física | Una diferencia pequeña entre resoluciones sigue requiriendo evidencia de resolubilidad y no implica exactitud (`referencia:27`; `SCI-01:127`); en X30 el refinamiento zonal cambia ~0,55 % a 11 500 rpm y no generaliza a altas RPM (`SCI-02:60`) | Refinamiento reportado por observable y régimen; nunca como sustituto de incertidumbre experimental (`validación:37`) |

---

## 3. Modelos a comparar (y modelos excluidos de comparación validante)

Principio general: un modelo solo se compara contra otro manteniendo fijos los demás subsistemas declarados; la identificación es por etapas y la combustión no compensa admisión o fricción (`validación:34`). Toda comparación A/B de simulaciones es sensibilidad hasta medir original y modificación con incertidumbres (`validación:53`).

### 3.1 Combustión

| Modelo | Estado en la copia | Rol en el plan | Conclusión permitida |
|---|---|---|---|
| Wiebe prescrita (`PrescribedWiebe`) | Predeterminada; «prescribe fase y conversión», parámetros no calibrados para Dino2 (`SCI-01:48`; `referencia:31`; `validación:57`) | Línea base obligada de toda comparación | Contraste de fase/conversión prescritas; nunca predicción de llama |
| Wiebe escalada por condición (Metghalchi–Keck), `ConditionedBurn` | Alternativa con dominio declarado (`SCI-01:50`); fundamenta una correlación, y reproducir sus coeficientes publicados no valida Dino2 (`validación:14`) | Comparación de correlación laminar dentro de dominio | Verificación de la correlación; no validación de duración turbulenta en motor |
| Turbulenta MK 1.2 (`TurbulentBurn2T`) | Experimental; fuera de dominio MK en 2T típico, avisado (`SCI-01:49`) | Solo sensibilidad dentro de dominio | Ninguna conclusión predictiva fuera de dominio |
| Entrainment dos-zonas 1.7 opt-in 4T monocilíndrico | Experimental; verificación numérica parcial en banco y 4T mono; dominio de correlación 1977 rechazado fuera de rango (`SCI-01:51,79,81`; `SCI-04:58`) | Candidato comparativo tras cerrar N-H1 | Verificación de balances/reunión; no validación experimental |
| Entrainment dos-zonas 1.7 opt-in 2T | Experimental; punto representativo **no aceptado** (750 K, referencia incompleta) (`SCI-01:82`; `SCI-04:59`) | Bloqueado para aceptación hasta cerrar N-H2 | Diagnóstico de dominio; no base para multicilindro/Desktop |
| Banco cuasidemensional `EntrainmentBurn2T` | **Bloqueado**: el solver lo rechaza para simulación normal; predeterminada Wiebe (`SCI-01:52`; `SCI-04-impl:20`) | **Excluido** de comparaciones de simulación normal | Solo estado de código/banco desacoplado |
| Indicador de detonación Livengood–Wu + Douaud–Eyzat (`KnockRisk2T`) | Experimental diagnóstico; `I<1` no declara seguridad (`SCI-04:17,66-69`) | **Excluido** de criterios de validación hasta existir presión oscilatoria medida, combustible caracterizado y reserva (`SCI-04:68`) | Diagnóstico con avisos |

Requisitos del escalón entrainment: iso-octano, especies congeladas, motor atmosférico sin conductos ni oxidación parcial; la correlación laminar 1977 tiene dominio propio y se rechaza fuera de rango; sobrealimentación con entrainment tiene dominio no verificado (`SCI-01:135`). Las fichas bibliográficas primarias incompletas de Douaud–Eyzat y Livengood–Wu mantienen el knock como diagnóstico sin cadena completa de procedencia (`SCI-04:78-79,90`).

### 3.2 Barrido, intercambio de gases y gasodinámica

| Modelo | Estado | Rol en el plan |
|---|---|---|
| Barrido zonal Blair 1990 (SCRE/YAM6/YAM14/personalizado/CFD) | Predeterminada en plantilla moto; bancos son referencia, no validación (`SCI-01:40,86`) | Comparación de referencia contra series 1990 separadas (TEST vs Prog. 3.2) |
| Banco termodinámico Blair 1996 (`BlairThermodynamicBank`) | Independiente del solver 0D/1D, conserva masa/energía/trazador con balances explícitos: verificación numérica del cierre, no validación de motor (`SCI-04:39,50`) | Verificación del cierre 1996 con signo corregido de la ec. 3.3.12 y conversión de la ec. 3.3.17 (`SCI-04:44-45`) |
| Barrido geométrico `SEv(SR)` desde accesos | Experimental estable; precisión sin datos por cara (`SCI-01:41,87`) | Sensibilidad geométrica; exige datos por cara para cualquier afirmación cuantitativa |
| JetReach multicara | Experimental estable; con auxiliares/boost requiere geometría relativa de chorros (`SCI-01:42`) | Sensibilidad X-H2/X-H3 solo con observables de chorro/atrapamiento |
| Transfers 1D independientes por cara (Cd por cara/dirección) | Alternativa usada en diagnóstico X30, no validación (`SCI-01:39`) | Comparación diagnóstica; acceso/tiempo de mezcla ensayados son parámetros supuestos, no magnitudes medidas en X30 (`SCI-02:88`) |
| Histórico jet–bulk / homogéneo | Alternativa legacy, no predeterminada desde 1.0 (`SCI-01:43`) | Solo contraste histórico de sensibilidad |
| Conductos 1D MUSCL/HLLC + contornos; `ReservoirBoundary`/`DuctWall` | Predeterminada, con pruebas Sod/reflexión/conservación/refinamiento (`SCI-01:34,90-91`; `referencia:13-14`) | Sustrato gasodinámico común; mallas comparables en A/B (`referencia:27`) |
| Termoquímica: pseudoaire, especies congeladas, equilibrio reducido, oxidación parcial | Predeterminada/alternativa; oxidación parcial acotada φ ≤ 25/17 ≈ 1,47 (`SCI-01:33,76-77,134`) | Mismo sustrato en toda comparación; fuera de φ acotado no hay comparación válida |

**Exclusiones de comparación validante:** los cierres Blair 1990 y 1996 no se intercambian (C2); el caso Cartwright 125 racing no es ejecutable completo —faltan conductos, mapa de válvula y condiciones, YAM14 es perfil asumido— (`SCI-04:46`); la regularización de nulos iniciales de Fig. 3.18 (1996) no está documentada y no se infiere sin fuente (`SCI-04:44`).

### 3.3 Admisión, térmica y fricción

| Subsistema | Estado | Discriminante exigido antes de calibrar |
|---|---|---|
| Láminas cuasiestáticas | Predeterminada; contacto unilateral, rigidez/apertura medibles estáticamente (`SCI-01:35`; `referencia:31`) | Apertura estática declarada como estimada si no hay medición |
| Láminas dinámicas, 1er modo modal | Experimental; verificada analíticamente, **sin lift medido** y sin 2º modo (`SCI-01:36`) | Alzada frente a ángulo y caída de presión (X-H5) |
| Admisión por pistón / disco rotativo | Alternativas verificadas, sin contraste experimental propio nuevo (`SCI-01:37-38`) | Contraste de caudal/Cd por sentido en banco de flujo o motor instrumentado |
| Transferencia térmica Hohenberg | Correlación empírica transferida; multiplicador editable (`SCI-01:92,138`) | Temperatura de metal o estimación explícita con incertidumbre; la de refrigerante no es pared uniforme medida (`validación:24`) |
| Fricción Chen–Flynn/FMEP | Forma verificada; coeficientes transferidos con inconsistencia dimensional de QCF declarada (`SCI-01:93,149`) | FMEP medida del motor objetivo antes de confiar en potencia al cigüeñal (`SCI-01:138`; X-H4) |
| Multicilindro y sobrealimentación | Multicilindro predeterminado cinemáticamente; sobrealimentación implementada con dominio+entrainment no verificado (`SCI-01:32,55,94-95,135`) | No se usan para desbloquear entrainment 2T; C3/C4 dependen de un 2T aceptado (`SCI-01:53-54`) |

---

## 4. Casos experimentales: aptitud actual y uso permitido

| Caso / fuente | Qué aporta en la copia | Aptitud para SCI-05 | Uso permitido |
|---|---|---|---|
| X30 Senior/Junior (Ortenzi & Bossaglia 2023, DOI 10.3390/en16134947) | Geometrías Fig. 9 reconstruidas; 19 puntos Senior 6500–15500 rpm (paso 500) digitalizados de Fig. 10, redondeo 0,001 kW, sin incertidumbre por punto (`SCI-02:18-19`; `fuentes:4`) | Diagnóstico in-sample: selección de hipótesis motivada por la misma curva, fuente única, sin partición congelada (`SCI-02:36-41`) | Sensibilidad y forma del error local; **nunca validación**. Métricas archivadas: referencia RMSE 7,062 kW/sesgo −6,505; transfers 1D 4,580/−3,782; jet 3,906/−1,304, con pico simulado desplazado 11 000→12 500→13 500 rpm frente a 11 500 rpm de banco (`SCI-02:47-58`) |
| TCC-III motored (ICengines/OpenFOAM, commit citado por `SCI-03:26`) | Traza de presión de arrastre 1440 muestras (0–719,5°, paso 0,5°), 800 rpm, depósitos 95,0/101,5 kPa, sin calor, fricción cero (`SCI-03:26-27`) | Diagnóstico de bombeo/pseudoaire; pico sobreestimado e indecidible sin presión de puerto/caudal de la misma sesión (`SCI-03:28,56`); licencia de redistribución NO VERIFICADA (`SCI-03:40,61`) | Solo evidencia interna diagnóstica; escenarios adiabático/pared 310,05 K y Cd 0,60/0,80 como sensibilidad sin probabilidad (`SCI-03:29`) |
| TCC-III fired (DOI 10.7302/Z2H41PCD) | Se anuncian geometría, presión, imágenes; combustibles metano/propano (`SCI-03:19`; `validación:9`) | **Bloqueado**: HTTP 403 + dominio de combustible incompatible (`SCI-03:53`) | Ninguno hasta cumplir la puerta de la tarea P6 (§8) |
| Blair 1990 / 1996 (SAE R-104/R-161) | Bancos y ajustes publicados con localizadores, series TEST/teóricas separables y erratas documentadas (`SCI-04:36-46`) | Referencia de modelo (`analytical`/`experimental-digitized`) | Verificar cierres de barrido contra series separadas; nunca validar potencia/presión de un motor (`SCI-04:50`) |
| ETRF surrogate gasoline (Zenodo 21408734) | Canales agregados RPM/lambda/CA50/IMEP sin traza p–θ, geometría ni alzadas/Cd (`validación:10`; `SCI-03:43`) | Insuficiente | Inspección documental; calibración ECU ≠ calibración Dino2 |
| Cruccolini; Yang et al. | Presión/combustiones de otros combustibles y corona/dual (`validación:11-12`; `SCI-03:44-45`) | Otro dominio | Candidatos futuros solo con su propia termodinámica/combustión implementada |
| Darmstadt (Data in Brief) | Tabla 2 expresamente simulada de contorno (`validación:13`; `SCI-03:46`) | No es medición independiente | No presentable como dato experimental |
| Metghalchi & Keck 1982 (DOI 10.1016/0010-2180(82)90127-4) | Coeficientes de velocidad laminar de iso-octano (`validación:14`) | Fundamenta una correlación | Reproducción de correlación; no validación independiente (`SCI-04:77`) |
| Greeves 380 y otros bancos 2T inventariados | Candidato 2T nivel D con 41 filas, sin operadores equivalentes aceptados (`SCI-01:107`) | No priorizado en la ruta crítica | Solo tras aceptación de operadores y datos equivalentes; no sustituye la campaña X30 discriminante |

Conclusión de aptitud: ninguna alternativa entrega un conjunto reproducible con derechos verificados, geometría, condiciones, incertidumbre y reserva fuera del ajuste para el modelo iso-octano (`SCI-03:49`).

---

## 5. Protocolo de medición de un caso elegible

Un caso solo entra al objetivo cuantitativo si cumple los datos mínimos de `validación:20-26`. Si falta un dato, se estima como tal y se estudia su incertidumbre o se excluye el caso del objetivo que lo necesita (`validación:28`).

### 5.1 Lista mínima general

1. **Identidad y procedencia:** identificador, versión y fuente; categoría de evidencia por dato con unidad, página/figura y condiciones (`validación:20`; `fuentes:8`); licencia/redistribución verificada o uso restringido a evidencia interna (`validación:16`; `SCI-03:61`).
2. **Combustible y carga:** composición, fase, humedad, lambda/AFR y su incertidumbre (`validación:20`); en 2T, combustible/mezcla del banco documentados —hoy ausentes para el modelo iso-octano (`SCI-02:72`).
3. **Geometría:** diámetro, carrera, biela, cámara/compresión, referencia de PMS y definición de volumen con cavidades especiales (`validación:21`); en X30, escape completo medido, no reconstrucción segmentada (`SCI-02:18,66`).
4. **Válvulas/lumbreras:** cantidad, diámetro y alzada frente a ángulo; distribución y Cd o información para identificarlos (`validación:22`); en admisión 2T, alzada dinámica, caída de presión y Cd por sentido (`SCI-02:69,85`).
5. **Contornos:** RPM, encendido con referencia, presión/temperatura/composición de admisión y escape, ubicación de sensores y estabilidad (`validación:23`).
6. **Térmica:** temperatura de metal o estimación explícita con incertidumbre; no tratar refrigerante como pared uniforme medida (`validación:24`).
7. **Presión angular:** presión absoluta de cilindro frente a ángulo con resolución, pegging, alineación de PMS, ciclos, variabilidad e intervalos ausentes/filtrados (`validación:25`). Como ejemplo de lo que debe registrarse —no transferible a otros motores— TCC-III motored documenta muestreo 0,5°, desviación de pico hasta 3,4 kPa y de fase hasta 0,2°, σ de pico 16 kPa y caudal 3,50 g/s con σ 0,02 g/s (`SCI-03:33`).
8. **Par de freno:** si se compara potencia al cigüeñal, par medido, accesorios incluidos, combustible/aire medidos y condiciones de banco; una presión de cilindro sola no identifica fricción y accesorios (`validación:26`).

### 5.2 Medición discriminante específica X30

La campaña independiente debe aportar, como mínimo: geometría interna del escape con volumen y longitud acústica reconstruidos; presión angular de cilindro y de escape pulsante en varias estaciones con pegging/alineación de PMS; masa fresca atrapada, fracción cortocircuitada y composición de escape; alzada dinámica de lámina y caída de presión con áreas/Cd por sentido; FMEP medida y par de banco independiente; caudal de aire/combustible y condiciones de banco con incertidumbre por punto; campaña de combustión/cámara instrumentada (squish, avance, combustible, CA10/50/90); y reserva independiente congelada antes de abrirla (`SCI-02:66-73`). Hasta entonces, las trazas angulares archivadas de X30 son simuladas, no experimentales (`SCI-02:67`).

### 5.3 Definiciones y métricas congeladas antes de medir/mirar la reserva

- Intervalo de comparación declarado (720° completo o intervalo cerrado) y tipo de IMEP (bruto/neto); sin presión durante el intercambio no se inventa trabajo de bombeo experimental (`validación:51`).
- Denominadores 2T conservados: entrega, atrapamiento, atrapada por entrega, barrido, carga y cortocircuito neto según las definiciones del modelo (`referencia:25`); potencia/par al cigüeñal distinguen pérdidas mecánicas modeladas de trabajo indicado (`referencia:22`).
- CA50/CA10/CA90 declaran el método de inferencia de calor y no se confunden con un sensor directo de fracción quemada (`validación:51`); CA50 o calor inferido comparten hipótesis con el modelo y no son medición independiente de todas sus variables (`validación:35`).
- Métricas de error: `RMSEp` y `sesgo_p` ponderados en malla angular común, `Wi_exp = ∮ p_exp dV`, `IMEP_exp = Wi_exp/Vd`, `error_CA50`, `error_par`, con las definiciones de `validación:44-51`. Las relativas solo con denominador no nulo y definición explícita (`validación:51`).

---

## 6. Protocolo de reproducción, separación y comparación

### 6.1 Secuencia obligatoria (sin saltos)

1. **Congelar protocolo y particiones antes de ajustar:** separar puntos completos de RPM/carga/avance y campañas o réplicas; no repartir aleatoriamente muestras angulares de una misma combustión entre entrenamiento y validación (`validación:32`).
2. **Verificar el solver sin ajustar el motor:** masa, elementos, energía química, casos cerrados, propiedades, refinamientos y periodicidad (`validación:33`).
3. **Identificar intercambio/pérdidas por etapas:** arrastre y caudales para Cd/contornos; calor/presión con temperaturas conocidas para térmica; arrastre o diferencia indicada/freno con accesorios definidos para FMEP (`validación:34`).
4. **Calibrar combustión solo con los casos reservados para ello,** documentando método, valores previos/posteriores, incertidumbre y rango (`validación:35`).
5. **Congelar parámetros y evaluar casos no utilizados,** informando resultados malos y fallos de dominio/convergencia (`validación:36`).
6. **Cuantificar error e incertidumbre por separado:** ruido/variabilidad de ciclo, PMS, presión, caudales, temperatura y geometría frente a discretización (`validación:37`).

Para X30, una advertencia crítica: como la Fig. 10 ya motivó la selección de hipótesis, no es válido «reservar ahora» un subconjunto de esa misma curva como si fuera independiente; la reserva debe ser una sesión o banda nueva con predicciones candidatas archivadas antes de abrirla (`SCI-02:36-37,92`).

### 6.2 Reglas de comparación de modelos

- Un factor cada vez en sensibilidad; interacciones solo tras la identificación por etapas (§3, `validación:34`).
- Misma malla angular común para métricas y mallas comparables en A/B (`validación:41`; `referencia:27`).
- Error **local** por régimen, no solo global: en X30 el caso jet mejora el RMSE agregado (7,06 → 3,91 kW) pero sobrepredice 8 500–11 500 y 13 000–14 500 rpm y desplaza el pico a 13 500 rpm (`SCI-02:55,58`); la resta Senior−Junior cambia de signo desde 11 500 rpm pese a coincidir en magnitud cerca del pico (`SCI-02:57`).
- Periodicidad: criterio de dos ciclos consecutivos a la misma fase; los fallos se publican por RPM, quedan fuera de la clasificación y no se rellenan curvas con extrapolaciones (`SCI-01:122`).
- Fuera de dominio: se excluye y se cuenta; no se extrapola (puntos Junior ≥14 000 rpm, `SCI-02:56,98`; `SR=0` en Blair 1990, `SCI-04:38`).
- Refinamiento y sensibilidad del modelo se reportan aparte de la incertidumbre experimental; la dispersión entre barridos X30 es sensibilidad del modelo, no incertidumbre experimental ni intervalo probabilístico (`SCI-02:60`; `SCI-01:148`).

### 6.3 Verificación numérica mínima de cada caso comparado

Conservación de masa, elementos, energía y marcador por ciclo; periodicidad; y refinamiento conjunto/espacial reportado por observable (`SCI-01:121-124`). Existen objetivos de ingeniería documentados —diferencia de potencia entre mallas finas <1 % y fase angular <3° como referencia provisional— que **no son garantía ni umbral de validación** (`SCI-01:125`). La cota de conservación de elementos 1e-12 documentada para oxidación parcial (`SCI-01:77`) aplica a ese subsistema, no como tolerancia universal inventada para todo el plan.

### 6.4 Reproducción ejecutable y paquete de evidencia por caso

La única reproducción inmediata autorizada por causa concreta es la confirmación REG-SCI-01, con comandos simples separados ejecutados por el programador/verificador:

```text
dotnet build tests/Dino2.Reactive.Tests -c Release
dotnet run --project tests/Dino2.Reactive.Tests -c Release
```

Criterio: 24/24 grupos, caso EVO=500° más allá de 457,2741° sin `ModelDomainException`, dominio intacto con masa fresca y sin regresión en EVO=450° (`REG-SCI-01:132-139`; `SCI-04:86`). Los selectores `--entrainment-only`, `--two-stroke-entrainment-only` y `--two-zone-thermo-only` son diagnóstico y no sustituyen la suite completa (`SCI-04:86`; `SCI-04-impl:37`).

Cada caso comparado debe archivar: configuración y versiónexactas, hash de datos/configuración, categoría de procedencia por dato (`fuentes:8`), comandos completos, resultados de suites afectados solo cuando haya causa concreta, y licencia de los datos. Las marcas de estado estimado/calibrado en la aplicación son declaración del usuario: no ejecutan ni certifican una calibración (`validación:57`).

---

## 7. Criterios de aceptación

### 7.1 Puertas (gates) para cualquier afirmación futura

| Puerta | Criterio binario de paso | Si falla |
|---|---|---|
| **L0 Procedencia** | Cada dato con categoría, unidad, página/figura o sensor, condiciones y licencia; discrepancias de hash registradas sin ocultar (lección de trazabilidad de `SCI-03-impl:68,104-105`) | Uso solo diagnóstico/interno; prohibida redistribución comercial si la licencia no está verificada (`SCI-03:61`) |
| **L1 Verificación numérica** | Conservación, periodicidad y refinamiento reportados por observable/régimen; fuera-de-dominio excluidos y contados (`SCI-01:121-123`; `validación:33`) | «No verificado»: no se calibra ni se compara físicamente ese caso |
| **L2 Identificabilidad** | Subsistemas identificados por etapas sin que combustión compense admisión/fricción; parámetros con prior/posterior, rango e incertidumbre (`validación:34-35`) | Solo sensibilidad; ningún parámetro se presenta como físico medido |
| **L3 Congelación** | Protocolo, particiones, definiciones/métricas y predicciones candidatas archivados antes de abrir la reserva (`validación:32,36`; `SCI-02:92`) | Todo contraste posterior es diagnóstico in-sample (`SCI-02:43`) |
| **L4 Holdout** | Error en reserva intocada mejor que el umbral pre-registrado (§7.2), con resultados malos y fallos de dominio informados (`validación:36`) | `NOT VALIDATED` para ese caso/dominio |
| **L5 Dominio y licencia** | Combustible, φ, temperatura/presión y geometría dentro del dominio declarado del modelo usado; licencia verificada para el uso previsto (`SCI-03:53`; `SCI-01:131-138`) | Caso fuera de objetivo cuantitativo o solo interno (`validación:28`; `SCI-03:61`) |

### 7.2 Umbrales experimentales: regla anti-invención

**Ningún umbral numérico de validación experimental se fija en este plan.** Fijarlo ahora, sin presupuesto de incertidumbre del futuro banco, sería inventar una tolerancia (`MISSION:16`). La regla ejecutable es:

1. Antes de abrir la reserva, el responsable del caso deriva el umbral por métrica (§5.3) desde el presupuesto de incertidumbre **medido** de esa campaña (presión, PMS, caudales, temperatura, geometría, variabilidad de ciclo) más la incertidumbre de discretización estimada en L1, manteniéndolas separadas (`validación:37`; `SCI-02:96-99`).
2. El umbral derivado, las métricas y el intervalo angular se archivan con fecha/hash junto a las predicciones congeladas (L3).
3. Si no puede derivarse un umbral defendible —por ejemplo, solo se dispone de ±0,2 kW de lectura de figura sin error de banco, como en X30 (`SCI-02:19,96`)— el veredicto máximo alcanzable es diagnóstico, no validado.

Esta regla de pre-registro es una síntesis normativa SCI-05 construida desde `validación:32,37,51` y `MISSION:16`; no se presenta como cita de literatura.

### 7.3 Degradación automática a diagnóstico

Se degrada a «diagnóstico/sensibilidad» cualquier resultado que: use la misma curva que seleccionó la hipótesis; recalibere tras ver la reserva; oculte errores locales tras un RMSE global (`SCI-02:58`); rellene puntos `OutsideDomain`; mezcle series TEST/teóricas Blair; use sintéticos como si fueran medición (`validación:59`); o presente A/B de simulaciones como mejora real (`validación:53`; `SCI-01:64`).

---

## 8. Plan ejecutable por tareas

| Tarea | Responsable | Entradas | Salida verificable | Criterio de salida | Desbloquea / bloquea |
|---|---|---|---|---|---|
| **P0 Bibliografía primaria** | Consultor + programador | Huecos de `SCI-04:77-79,90`; consulta `Q-SCI-04-BIBLIO-1` **respondida** (`docs/autonomy/consultations/answers/Q-SCI-04-BIBLIO-1.md`, 2026-12-20) | Fichas completas: Metghalchi–Keck 1982 (verificada en texto primario: *Combustion and Flame* 48, pp. 191–210, DOI 10.1016/0010-2180(82)90127-4); Douaud–Eyzat 1978 (SAE 780080, SAE Transactions 87, pp. 294–308, DOI 10.4271/780080; texto primario restringido, forma corroborada por documentación técnica ANSYS); Livengood–Wu 1955 (*Symposium (International) on Combustion* 5(1), pp. 347–356, DOI 10.1016/S0082-0784(55)80047-1; texto primario no inspeccionado); Hohenberg SAE 790825 sigue pendiente | Cada ficha con localizador comprobable o hueco explícito; sin fichas inventadas; distinguir texto primario inspeccionado / ficha editorial / corroboración secundaria | Hueco Metghalchi–Keck y Douaud–Eyzat/Livengood–Wu cubiertos; knock sigue diagnóstico (no validación) y Hohenberg pendiente |
| **P1 Gate Reactive completo** | Programador/verificador | Guarda REG presente en código (`SCI-04-impl:16`); criterios `REG-SCI-01:132-139` | Build + suite Reactive completa con los dos comandos de §6.4 | 24/24 y EVO=500° sin excepción espuria; con masa fresca el dominio sigue rechazando (`REG-SCI-01:134`) | Sin P1 no se usa entrainment para comparar modelos. Si falla en el mismo punto, instrumentar `massU` en etapa RK4 antes de tocar tolerancias (`SCI-04:86`) |
| **P2 Bancos Blair separados** | Programador | Localizadores y erratas de `SCI-04:36-46` | Digitalizaciones separadas: 1990 TEST (Figs. 3.17–3.18) vs salida Prog. 3.2 (incl. variante sin regularización `SRPD`); 1996 con signo corregido ec. 3.3.12, regularización de nulos acotada y casos límite ec. 3.3.17; nota de errata versionada por coeficiente | Residuos por serie y dominio `SR` declarado, sin extrapolar a `SR=0` (`SCI-04:87-88`) | Verificación de cierres; no habilita validación de motor |
| **P3 Matriz de verificación sin calibrar** | Programador | Protocolo `validación:33`; estado `SCI-01:121-127` | Matriz por subsistema: conservación masa/elementos/energía/marcador, casos cerrados, refinamiento y periodicidad, con fallos por régimen | Cada observable clasificado implementación/verificación; ningún caso etiquetado validación | Puerta L1 para P4–P8 |
| **P4 Identificación por etapas con datos existentes** | Programador + consultor | TCC motored diagnóstico (`SCI-03:54`); huecos X30 de admisión/fricción (`SCI-02:69-70`) | Identificación de Cd/contornos y FMEP solo donde exista observable del subsistema; huecos convertidos en especificación de medida (§5) | Ningún parámetro de combustión ajustado para compensar admisión/fricción (`validación:34`) | Puerta L2; alimenta P5/P7 |
| **P5 Campaña discriminante X30 o equivalente 2T** | Responsable de banco (externo al repo) + consultor | Especificación §5.2 desde `SCI-02:66-73` | Datos medidos (§5.1) con reserva congelada y predicciones candidatas X-H1…X-H6 archivadas antes de abrirla (`SCI-02:92`) | Datos mínimos completos o exclusiones declaradas por objetivo (`validación:28`) | Único camino a evaluar holdout X30 (P8) |
| **P6 Puerta TCC-III fired / campaña propia** | Consultor + responsable de banco | Bloqueo con causa (`SCI-03:53`); alternativa ETRF/Cruccolini/Yang/Darmstadt evaluadas (`SCI-03:43-46`) | Decisión documentada: (a) acceso lícito + termodinámica metano/propano propia, o (b) campaña iso-octano propia con §5.1; motored sigue diagnóstico | Prohibido asignar iso-octano a metano/propano (`SCI-03:53`) | Sin P6, TCC fired permanece bloqueado |
| **P7 Entrainment identificable y punto 2T** | Programador | N-H2/N-H3 (`SCI-01:82,172`; `SCI-04:91`) | Separación turbulencia/escala/kernel/buja/avance/pérdida térmica con observables; refinamiento del punto 4T representativo y aceptación de un punto 2T en dominio sin alterar la distribución | Punto 2T aceptado o bloqueo conservado; Wiebe sigue predeterminada mientras tanto (`SCI-04:91`) | Solo entonces se reabre multicilindro/Desktop (`SCI-01:53-54`) |
| **P8 Evaluación holdout pre-registrada** | Verificador independiente del ajuste | Reserva congelada (P5/P6), umbrales §7.2, métricas §5.3 | Informe de error por régimen/punto con malos resultados y fallos de dominio; veredicto por caso/dominio | Umbral pre-registrado cumplido en intocada reserva = validación acotada a ese caso; en caso contrario `NOT VALIDATED` (`validación:36,53`) | Cierre científico; no retroalimenta calibración sobre la misma reserva |
| **P9 Paquete reproducible y etiquetado** | Programador/verificador | Salidas P1–P8 | Por caso: config/versión/hash, procedencia por dato, comandos, suites con causa, licencias, límites de dominio y etiqueta final (`validación:57`; `fuentes:8`) | Reproductor externo puede regenerar predicciones y veredicto desde el paquete | Entrega; las etiquetas no sobreviven a cambios de dominio/datos |

Los selectores parciales de Reactive ya registrados como diagnóstico (`SCI-04-impl:33-35`) no se repiten como sustituto de P1; el resto de suites solo se ejecuta cuando un cambio concreto las afecte, conforme a la regla de no repetir baterías sin causa (`SCI-04-impl:29,49`).

---

## 9. Incertidumbre: presupuestos separados obligatorios

1. **Experimental vs numérica.** El error experimental no se infiere del residual numérico y las tolerancias del solver no son incertidumbres experimentales (`validación:37`; `SCI-02:99`).
2. **X30 actual incompleto.** ±0,2 kW es solo lectura de figura (±0,4 kW conservador en la resta Senior−Junior) y no incluye error de banco; par y trabajo son derivados correlacionados (`SCI-02:96`). Geometría sin medir perfiles/montaje y sensibilidad factorial sin distribución impiden propagar una incertidumbre completa (`SCI-02:97`).
3. **Escenarios sin probabilidad.** Cd 0,60/0,80 y frontera térmica TCC-III son escenarios de sensibilidad, no una distribución (`SCI-03:29,34`); igual para barridos de parámetros X30 (`SCI-01:148`).
4. **Transferencias entre motores.** Hohenberg y Chen–Flynn son cierres transferidos; los coeficientes FMEP deben reemplazarse por datos del motor objetivo antes de confiar en potencia al cigüeñal (`SCI-01:138,149`).
5. **Riesgo principal:** que un parámetro de combustión/mixing absorba errores de geometría efectiva, admisión o fricción y produzca una curva global mejor con errores locales peores —exactamente el patrón archivado en X30 (`SCI-02:55-59`)—. Por eso L2/L3 son puertas previas a cualquier ajuste.

---

## 10. Límites de esta revisión SCI-05

1. **Sin ejecución en esta sesión.** No se afirma que ninguna suite pase o falle en esta copia; el «24/24» de P1 es criterio de aceptación, no resultado (`SCI-04:96`). Los selectores con exit 0 citados en `SCI-04-impl:33-37` pertenecen a una fase previa y son parciales (`SCI-04-impl:49`).
2. **Copia acotada.** El manifiesto registra 509 archivos y 5 840 131 bytes en esta copia (`_hybrid_evidence/manifest.json:5-6`), con 3 246 rutas indexadas y el resto no seleccionado (`:16-17`), y advierte que los archivos no seleccionados no están necesariamente ausentes del repositorio real (`:19`). Por tanto **no se concluye que ningún archivo falte en el repositorio real** por no aparecer aquí; las afirmaciones sobre `evidence/`, CSV y notas de fuente Blair se atribuyen a `SCI-01`–`SCI-04` y a sus fases de implementación, que sí los verificaron sobre el árbol completo (p. ej. `SCI-03-impl:31-42,51-60`), y deben re-confirmarse localmente por el verificador con el árbol completo.
3. **Discrepancia de copia registrada.** La fase de implementación de SCI-03 verificó ocho artefactos versionados en el árbol y blobs en `f968756` (`SCI-03-impl:51-60`) y dejó constancia de que un auditor remoto parecía evaluar una copia parcial (`SCI-03-impl:42,104`). Esta limitación se resuelve re-evaluando sobre el árbol completo, no exigiendo repetir correcciones ya válidas.
4. **Sin acceso web.** Los DOI se transcriben tal como figuran en la copia; su resolución no se comprobó en esta sesión (`SCI-04:97`). El 403/404 de TCC-III no se re-verificó (`SCI-03:60`).
5. **Bibliografía: consulta respondida, con huecos remanentes.** La consulta `Q-SCI-04-BIBLIO-1` fue respondida el 2026-12-20 (`docs/autonomy/consultations/answers/Q-SCI-04-BIBLIO-1.md`): las tres fichas (Metghalchi–Keck 1982, Douaud–Eyzat 1978, Livengood–Wu 1955) son localizables por DOI y la de Metghalchi–Keck se verificó en texto primario; Douaud–Eyzat y Livengood–Wu solo tienen ficha editorial y corroboración en documentación técnica (texto primario completo restringido). La forma Douaud–Eyzat y los coeficientes Tabla 3A de Metghalchi–Keck se comprobaron contra el código local (`src/Dino2.Core/TwoStroke/KnockRisk2T.cs:15,31-32`; `src/Dino2.Core/Thermochemistry/ConditionedBurn.cs:34-37,55`). Huecos reales conservados: texto primario completo de Douaud–Eyzat/Livengood–Wu y ficha de Hohenberg SAE 790825 (`SCI-01:92,182`). Esta comprobación bibliográfica no convierte nada en validación de motor.
6. **PDFs de Blair.** Las notas de verificación con páginas impresas/PDF y erratas son la evidencia usada; la identidad binaria de los PDF locales no se verificó y no deben incluirse en commits/distribución sin revisar autorización y licencia (`fuentes:13`).
7. **Tolerancias no inventadas.** Los objetivos <1 % / <3° de `SCI-01:125` son provisionales de ingeniería y no validan; ningún umbral experimental se fija hasta disponer del presupuesto medido de la campaña (§7.2).

Si el verificador local con el repositorio completo encuentra que algún localizador de `evidence/` o de código citado vía informes previos no coincide, corresponde corregir la cita —como ya ocurrió con una cita inexistente en SCI-02 (`SCI-02-impl:57`)— sin alterar los veredictos salvo nueva evidencia.

---

## 11. Bibliografía y localizadores comprobables

### 11.1 Literatura con ficha suficiente en la copia

1. **Blair, G. P.** *The Basic Design of Two-Stroke Engines*. SAE R-104, 1990 (2.ª impresión 1993). ISBN 1-56091-008-9. Localizadores: cap. 3, pp. 135–143 (Fig. 3.14, p. 137; §3.3.2, pp. 138–141; Figs. 3.17–3.18, p. 142; Fig. 3.19, p. 143); ProgList 3.2, pp. 466–469; cap. 5, pp. 217–221 (`fuentes:2`; `SCI-04:75`).
2. **Blair, G. P.** *Design and Simulation of Two-Stroke Engines*. SAE R-161, 1996. ISBN 1-56091-685-0. Localizadores: §3.3.1–3.3.4, pp. 233–244 (Fig. 3.16, p. 236/PDF 258; ec. 3.3.12, p. 239; ec. 3.3.17, p. 243); §5.5.2 Cartwright, pp. 394–402 (`fuentes:3`; `SCI-04:76`).
3. **Ortenzi & Bossaglia** (2023). *Energies* 16(13), 4947. DOI 10.3390/en16134947. Fuente de los casos X30/Screamer y de las geometrías/potencia digitalizadas (`fuentes:4`; `SCI-02:12`).

### 11.2 Literatura con ficha completada por consulta externa respondida (Q-SCI-04-BIBLIO-1, 2026-12-20)

Distinción obligatoria conservada: **texto primario inspeccionado** ≠ **ficha editorial** ≠ **corroboración secundaria**. No inferir nombres expandidos ni números de ecuación no comprobados.

1. **Metghalchi & Keck** (1982). M. Metghalchi; J. C. Keck. *Burning velocities of mixtures of air with methanol, isooctane, and indolene at high pressure and temperature*. *Combustion and Flame* 48, pp. 191–210. DOI 10.1016/0010-2180(82)90127-4. **Texto primario completo inspeccionado** (archivo universitario citado en la respuesta). Eq. (15), pp. 197–198; Tabla 2 p. 199; Tablas 3A–3B p. 200. Rango publicado en resumen: φ 0,8–1,5, p 0,4–50 atm, T 298–700 K; ajuste recomendado p. 200 en 1–50 atm, 350–700 K. Dino2 usa el ajuste global Tabla 3A (`ConditionedBurn.cs:55`: 0,2632 − 0,8472·(φ−1,13)² m/s-equivalente en cm/s→m/s por 0,01); **no mezclar** con Tabla 3B (ajuste específico de Figura 5). La correlación experimental laminar no equivale a velocidad turbulenta de entrainment.
2. **Douaud & Eyzat** (1978). A. M. Douaud; P. Eyzat (Institut Français du Pétrole). *Four-Octane-Number Method for Predicting the Anti-Knock Behavior of Fuels and Engines*. SAE Technical Paper 780080; SAE Transactions 87 (1978), pp. 294–308. DOI 10.4271/780080. Ficha editorial primaria y paginación corroborada por bibliografía académica; **texto completo restringido**: no se verificó directamente página/ecuación ni expansión de nombres. Forma corroborada por ANSYS Fluent 2024 R2 §2.3.23.3 eq. (2–7) y Fluent 12.0 Theory Guide §12.2.2 eq. (12.2-2): τ[s] = 0,01768·(ON/100)^3,402·p_abs[atm]^(−1,7)·exp(3800/T_u[K]); p_atm = p_Pa/101325; ON es número de octano, no fracción. Es retardo empírico de autoencendido de end-gas; no valida por sí solo knock real de X30. Coincide con `KnockRisk2T.cs:15,31-32`.
3. **Livengood & Wu** (1955). J. C. Livengood; P. C. Wu (identificado como Philip C. K. Wu en el reporte institucional MIT de 1955). *Correlation of autoignition phenomena in internal combustion engines and rapid compression machines*. *Symposium (International) on Combustion* 5(1), 1955, pp. 347–356. DOI 10.1016/S0082-0784(55)80047-1. Nombres corroborados por MIT Report of the President 1955, p. 438 impresa; integral corroborada por ANSYS §2.3.23.3 eq. (2–6) y MIT OCW 2.61 Lecture 10, p. 13. **Texto primario completo no inspeccionado**. I(t) = ∫_{t0}^{t} dt′/τ(T_u, p_abs, ON), adimensional, umbral I=1; con rpm N y ángulo en grados, dt = dθ/(6N) en segundos.
4. **Hohenberg**, SAE 790825, solo identificador en la copia (`SCI-01:92,182`). Pendiente: ficha completa (P0 remanente).
5. **TCC-III**: DOI del depósito fired 10.7302/Z2H41PCD (`SCI-03:19`); Schiffmann et al. citados por DOI 10.2516/ogst/2015028 (tablas A1/A2) y 10.2516/ogst/2017036 (válvulas de 30 mm) vía `SCI-03:26`, sin título completo transcrito en lo consultado.

### 11.3 Evidencia local (informes y documentos del árbol, no literatura externa)

- `docs/autonomy/MISSION.md:7,12,16-18,22` — contrato de producto, método científico y cierre.
- `docs/validacion-experimental.md:3,14,18-37,39-59` — protocolo, datos mínimos, separación identificación/evaluación, métricas y procedencia.
- `docs/autonomy/reports/SCI-01-research.md:16-22,28-64,70-98,104-117,121-135,142-151,157-174,182,186-189` — inventario 1.7.0, taxonomía, convergencia, dominio e incertidumbre.
- `docs/autonomy/reports/SCI-02-research.md:18-23,29-43,47-60,66-73,79-92,96-99` y `SCI-02-implementation.md:8-9,38-51,57-71` — X30: sesgo, no independencia, H1–H6, prueba discriminante y veredicto conservado.
- `docs/autonomy/reports/SCI-03-research.md:19-34,40-49,53-62,74` y `SCI-03-implementation.md:31-42,51-76,95-106` — TCC-III: bloqueo separado por causas, alternativas, decisión y trazabilidad de evidencia.
- `docs/autonomy/reports/SCI-04-research.md:12-19,23-30,36-50,56-69,75-91,95-99` y `SCI-04-implementation.md:16-23,29-41,45-50` — Blair, dos entrainments, knock diagnóstico, guarda REG y huecos bibliográficos.
- `docs/autonomy/reports/REG-SCI-01-research.md:7-9,13-18,44-67,86-95,99-104,109-126,132-139` — reproducción, causa raíz, parche mínimo y criterios de aceptación Reactive.
- `docs/autonomy/reports/INVENTARIO.md:12,21-28,32-38,83,95-102` — arquitectura de pruebas, pipeline `verify.ps1` y brecha «falta plan científico reproducible».
- `docs/referencia-cientifica.md:3,9-18,22-27,31` — mapa modelo→ecuaciones→pruebas, definiciones 2T/4T y límites.
- `docs/investigacion/fuentes.md:2-4,8,10,13` — fichas Blair/OB23, categorías de evidencia y aviso de licencia de PDF.
- `_hybrid_evidence/manifest.json:5-6,16-19` — alcance de esta copia y declaración de no ejecución de tests.

---

## 12. Correspondencia con la aceptación de SCI-05

| Criterio de aceptación de la tarea | Sección de este plan |
|---|---|
| Plan científico en `docs/autonomy/` con hipótesis, modelos, protocolo y criterios | Hipótesis: §2. Modelos a comparar y excluidos: §3. Casos y aptitud: §4. Protocolo de medición: §5. Protocolo de reproducción/separación/comparación: §6. Criterios y puertas L0–L5: §7. Destino previsto `docs/autonomy/reports/SCI-05-research.md` (encabezado) |
| Cada afirmación referenciada a evidencia o bibliografía | Citas por localizador en cada sección; bibliografía y evidencia local separadas en §11; síntesis normativas del plan marcadas explícitamente como tales (§7.2) |
| Plan ejecutable por tareas y reproducible | Secuencia P0–P9 con responsable, entradas, salida verificable, criterio de salida y dependencias (§8); comandos simples del gate inmediato (§6.4); paquete de evidencia por caso (§6.4) |
| Distinguir literatura de hipótesis y no calibrar arbitrariamente | Taxonomía §1; hipótesis cerradas/abiertas §2; regla R3; prohibición de actualizar hipótesis con la curva que las seleccionó (§6.1) |

**Cierre.** SCI-05 queda formulado como plan reproducible con validación experimental conservada en `NOT VALIDATED`. El siguiente paso verificable único es **P1** (suite Reactive completa, §6.4); la validación de cualquier motor —X30, TCC-III fired, Blair como motor o entrainment 2T— exige los datos independientes y las congelaciones de §5–§8 y no debe declararse con la evidencia actual.
