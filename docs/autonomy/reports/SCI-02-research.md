# SCI-02 · Revisión de evidencia X30 Senior/Junior

Rol: investigador. Fecha: 2026-12-20. Tarea `SCI-02` (stream `science`, depende de `SCI-01`).
Objetivo: revisar la evidencia X30 (geometrías Fig. 9, potencia de banco Fig. 10), documentar sesgo, huecos y por qué el contraste Fig. 10 no es independiente; proponer hipótesis alternativas y datos faltantes sin calibrar arbitrariamente a un único resultado. **No edita producto, no ejecuta el solver y no declara validación experimental.**

## 0. Estado verificado de esta sesión

- Rama de trabajo: `autonomous/work/sci-02`; HEAD `e21ec6b` (merge de `autonomous/dino2-commercial` sobre `autonomous/work/sci-01`); `git status --short` sin entradas (árbol limpio). *Corrección 2026-12-20 (fase de implementación): HEAD vigente es `069d3703` («autonomy SCI-02: research»), el commit que añadió este informe; `e21ec6b` era el HEAD al escribir §0. Ningún hallazgo científico depende de ese commit (solo añade este archivo).*
- Registro de fase `.git/dino2-autonomy/SCI-02-research-phase-memory.json` leído antes de explorar: solo registra lecturas/globs/greps de sesiones previas (`SCI-02-research-1797793509894/1797793563717/1797793605462.jsonl`); no había informe previo ni tests ejecutados. Este documento es el primer informe SCI-02.
- Buzón de consultas `docs/autonomy/consultations/`: **vacío** (glob sin archivos). No hay respuestas externas que revisar; ninguna duda técnica de esta tarea quedó sin resolver con evidencia local, por lo que no se escribió request ni request de permiso.
- Limitación de sesión: no se reejecutaron build, pruebas ni `analizar.py` (tarea documental; la evidencia archivada conserva hashes en `x30-root-cause/fuentes.sha256`). La operación rechazada previa (`Get-ChildItem ... | ...` con pipe) no se repitió: se usó `read`/`glob` sobre `.git/dino2-autonomy/`.
- Fuente primaria: Ortenzi y Bossaglia, *Energies* 16(13), 4947, 2023, DOI 10.3390/en16134947 (identificador `OB23` en `docs/investigacion/fuentes.md`). El artículo es fuente de datos, no de instrucciones.

## 1. Inventario de la evidencia X30 disponible

| Elemento | Contenido | Procedencia / estado |
|---|---|---|
| Geometrías Fig. 9 | Senior y Junior reconstruidas (`X30-{Senior,Junior}-trazado-fig9*.json` en `evidence/real-engines/configurations/`) | Reconstrucción propia a partir de la Fig. 9 del artículo; las particiones de las tres ramas 1D de transferencia (longitudes 45/45/40 mm, fracciones de área 0,343/0,343/0,314) son **estimaciones, no mediciones trazables** (`x30-root-cause/INFORME.md`) |
| Potencia de banco Fig. 10 | 19 puntos Senior, 6500–15500 rpm, paso 500 rpm (`x30-comparacion.csv`) | Digitalización de la figura; redondeo a 0,001 kW; sin incertidumbre de lectura por punto publicada |
| Junior | Curva de respuesta a restricción de escape (22,7 mm Junior frente a 39 mm Senior según el artículo) | `inventario.csv` BENCH-2T-002: «Fig. 10, respuesta a restricción. Falta presión, caudal y metrología»; 4 puntos ≥14000 rpm fuera de dominio |
| Homologación | Formulario IAME (expediente local; SHA-256 en `fuentes.sha256`) | Describe cotas de la instalación; **no** una conversión inequívoca a ductos rectos equivalentes |
| Diagnósticos archivados | `x30-root-cause/` (contraste de hipótesis), `x30-friction-scavenging/` (fricción Blair y sensibilidad de cierre) | Veredictos `NOT VALIDATED`; sin ajuste a la curva de banco |
| Calidad de datos | `calidad.csv` BENCH-2T-002/003: categoría C (parcial en geometría/bancos) | `inventario.csv`: «Parámetros del modelo ajeno no se transfieren como medidas» |

## 2. Veredicto actual: NOT VALIDATED (conservado)

El veredicto vigente es `NOT VALIDATED` y las causas quedan documentadas:

- Campaña etapa 3 conservada: `13 FAILED / 177 NOT VALIDATED / 0 VALIDATED` (`README.md` raíz, línea 3; corroborado por `evidence/dino2-1.3-final-consolidation/INFORME-GENERAL.md` línea 31; citado por SCI-01 §1). *Corrección 2026-12-20 (fase de implementación): la redacción anterior citaba `evidence/experimental-validation-13/README.md`, archivo que no existe; la cifra proviene del README raíz, como en SCI-01 §1.* Filas X30 de `capacidad.csv` en categorías C/D, todas `NOT VALIDATED`.
- `x30-root-cause/INFORME.md` (2026-12-08): la brecha responde fuertemente al modelo de transferencias y mezcla y está acoplada a la forma resonante del barrido de escape; **no identificado** cuál de geometría efectiva, flujo pulsante, distribución, atrapamiento, admisión o combustión causa cuantitativamente la brecha.
- `x30-friction-scavenging/INFORME.md`: X30 continúa `NOT VALIDATED`; ninguna pérdida se ajustó a la potencia de banco.
- Regla de clasificación (SCI-01 §1): un contraste que usa la misma curva que motivó la selección de hipótesis es **diagnóstico**, no validación.

## 3. Por qué el contraste Fig. 10 no es independiente

1. **Selección in-sample:** la curva digitalizada de la Fig. 10 motivó la selección de las hipótesis contrastadas (transferencias 1D, mezcla jet por zonas). Comparar contra esa misma curva no estima capacidad predictiva fuera de muestra (`x30-root-cause/INFORME.md`, §alcance).
2. **Fuente única:** no existe una segunda medición independiente del mismo motor (otro banco, otra sesión o banda de RPM reservada). La curva es un único conjunto de 19 puntos de una figura publicada.
3. **El ajuste publicado no vuelve independiente la curva compartida:** el artículo informa un modelo 1D de alto rendimiento calibrado con datos empíricos; su buen ajuste propio no aporta independencia a Dino2 (ibídem).
4. **Derivados correlacionados:** el par y el trabajo de la Fig. 10 son derivados de la misma potencia; la resta Senior−Junior hereda la misma digitalización (±0,4 kW conservador, `incertidumbre.csv` fila 9).
5. **Protocolo de particiones:** `docs/validacion-experimental.md` exige congelar protocolo y particiones antes de ajustar, informar resultados malos y no recalibrar con los casos de validación. Ninguna partición congelada existe para X30.
6. **Analogía Metghalchi–Keck:** reproducir coeficientes ajustados de una publicación es reproducción de su ajuste, no validación independiente (SCI-01 §1; `docs/validacion-experimental.md`).

Conclusión: el contraste Fig. 10 es **diagnóstico de modelo** (mide sensibilidad y forma del error), nunca validación. El RMSE más bajo no es evidencia de validación.

## 4. Sesgo documentado (cifras archivadas, no recalculadas)

Métricas de `x30-root-cause/metrics.json` sobre los 19 regímenes Senior comunes (potencia en kW, sesgo = media de simulación − banco):

| Caso | RMSE (kW) | Sesgo (kW) | Pico simulado | Pico banco | Periódicos |
|---|---:|---:|---|---|---|
| Referencia Dino2 archivada | 7,062 | −6,505 | 11 000 rpm; 12,748 kW | 11 500 rpm; 21,345 kW | — |
| Transferencias 1D independientes | 4,580 | −3,782 | 12 500 rpm; 20,724 kW | ídem | 19/19 |
| Transferencias 1D + mezcla jet (τ=0,4 ms, acceso 0) | 3,906 | −1,304 | 13 500 rpm; 27,228 kW | ídem | 19/19 |

- El sesgo global oculta errores **locales de signo y forma**: el caso jet sobrepredice 8 500–11 500 rpm y 13 000–14 500 rpm (p. ej. 13 500 rpm: banco 18,211 frente a 27,228 kW simulados); el caso 1D conserva un pico desplazado 1 000 rpm.
- `x30-comparacion.csv`: errores Senior entre −1,44 y −10,12 kW; Junior entre −1,86 y −8,65 kW, más cuatro puntos ≥14 000 rpm `OutsideDomain` (residual total al encendido 0,30057–0,32401 frente a guarda 0,30; combustion rica fuera de dominio, `docs/diagnostico-energetico-2t.md`).
- Resta Senior−Junior: el banco alcanza +5,89 kW a 12 000 rpm; la simulación +5,59 kW a 11 500 rpm y **cambia de signo** a partir de 11 500 rpm (hasta −1,76 kW a 13 000 rpm). `capacidad.csv` fila 18 (categoría D): «exceso de sensibilidad en 7000–10000 rpm; sin reserva independiente».
- La mejora agregada de RMSE (7,06→3,91) **no describe** los errores locales; el pico simulado se desplaza 11 000→12 500→13 500 rpm frente al banco 11 500 rpm.
- Sensibilidades archivadas (`x30-friction-scavenging/INFORME.md`): acceso al escape 0,5 a 13 500 rpm cambia la efectiva de 27,228 a 12,373 kW y la masa atrapada de 133,639 a 74,880 mg; fricción Blair mejora 11 500 rpm (−5,400 kW de error) pero empeora 12 500 (+3,060) y 13 500 (+12,952) kW y sigue muy por debajo del banco en Junior (−5,278 kW): **no mejora de forma consistente la curva completa**.
- Refinamiento zonal X30 (citado por SCI-01 §5): malla 32→64 y paso 0,65→0,325° cambia ~0,55 % a 11 500 rpm, no generalizable a altas RPM; malla 64 celdas −1,24 % (`docs/investigacion/trazabilidad.csv` V08). La dispersión entre barridos es **sensibilidad del modelo**, no incertidumbre experimental.

## 5. Huecos de datos (lo que falta para un contraste válido)

De `capacidad.csv` (filas 6, 15, 16, 18, 20), `incertidumbre.csv` (filas 9–13) y `x30-root-cause/INFORME.md`:

1. **Geometría interna medida del escape completo:** el escape real es un conjunto curvo con silenciador; la homologación da cotas, no una conversión inequívoca a ductos rectos; faltan volumen y longitud acústica reconstruidos.
2. **Presión angular sincronizada:** cilindro y escape pulsante (p–θ con resolución, pegging y alineación de PMS); las trazas archivadas son simuladas, no hay curva experimental angular X30.
3. **Atrapamiento y composición:** masa fresca atrapada medida, fracción cortocircuitada, composición de escape (indicador de atrapamiento).
4. **Admisión:** alzadas dinámicas de lámina y caída de presión; áreas y Cd por sentido; transferencia y escape con mapa Cd dinámico.
5. **Fricción y par:** pérdidas mecánicas medidas (FMEP) y **par de banco independiente** del cálculo de potencia; accesorios incluidos y condiciones del banco.
6. **Condiciones y metrología de banco:** caudal de aire/combustible, temperatura y presión de admisión, incertidumbre por punto (la de figura es ±0,2 kW de lectura y no incluye error de banco).
7. **Combustión/cámara:** campaña independiente instrumentada con temperaturas y combustible (squish, avance, CA10/50/90); el combustible y la mezcla del banco no están documentados para el modelo iso-octano.
8. **Reserva independiente:** sesión o banda de RPM congelada antes de cualquier comparación, con predicciones candidatas archivadas antes de abrirla.

## 6. Hipótesis alternativas (contrastadas, no calibradas)

Cada hipótesis es una explicación plausible de la brecha con su observable discriminante; ninguna se elige para igualar la curva:

| # | Hipótesis alternativa | Evidencia local de sensibilidad | Observable que la discrimina |
|---|---|---|---|
| H1 | Geometría efectiva del escape (colector curvo + silenciador, longitud acústica) frente a la reconstrucción Fig. 9 segmentada | Forma resonante del barrido acoplada a la brecha; discontinuidades de masa/potencia entre regímenes | Geometría medida + presión pulsante en varias estaciones de escape |
| H2 | Mezcla jet–bulk por turbulencia (`τ = lT/u′`, energía de entrada desde caudal/velocidad/presión/área/momento) en vez de τ global 0,4 ms + acceso 0 | Ortenzi y Bossaglia describen ese modelo para X30 y advierten que sus coeficientes requieren calibración experimental/CFD; Dino2 no contiene velocidades de chorro espaciales ni energía turbulenta | Velocidad/presión sincronizadas, masa atrapada y fracción cortocircuitada |
| H3 | Acceso al escape dominado por el chorro (fracción de sección ocupada por el jet) | Acceso 0,5 → efectiva 27,228→12,373 kW a 13 500 rpm; domina la sensibilidad frente al tiempo de mezcla | Composición de escape y cortocircuito medidos |
| H4 | Fricción: Blair 1996 (FMEP = 105 × carrera[m] × RPM) frente a coeficientes legacy o FMEP medida | Blair mejora 11 500 rpm pero empeora 12 500/13 500 y Junior; correlación global empírica sin términos por componente | FMEP medida (motored/desaceleración) y par de banco independiente |
| H5 | Admisión: alzadas dinámicas de lámina, Cd por sentido, área effective | `capacidad.csv` fila 6 (categoría A): alzada dinámica y caída de presión faltantes | Alzada frente a ángulo de cigüeñal y caída de presión de admisión |
| H6 | Combustión/cámara: squish, avance, mezcla rica (Junior ≥14 000 rpm fuera de dominio por residual) | Residual 0,30057–0,32401 rechaza corridas; Wiebe prescribe fase sin predicción de llama | p(θ) medida, CA10/50/90, caudal de combustible y composición |

Límite explícito: las variantes ensayadas (acceso, tiempo de mezcla, fricción) **no corresponden a magnitudes medidas en el X30**; escogerlas para igualar la curva confundiría calibración con física (`x30-friction-scavenging/INFORME.md`). No se implementó ningún «modelo alternativo» con coeficientes supuestos.

## 7. Prueba discriminante propuesta (hipótesis verificable)

Sesión independiente con geometría del escape medida, presión angular de cilindro y escape pulsante, e indicador de atrapamiento/composición; **congelar antes de abrirla** las configuraciones y predicciones candidatas (protocolo de `docs/validacion-experimental.md` §Separación: particiones por RPM/campaña, informar resultados malos, no recalibrar con la reserva). Hasta entonces, cualquier mejora de RMSE frente a la Fig. 10 es diagnóstico. Esta prueba es requisito para SCI-05 (plan científico reproducible) y no sustituye a las suites del verificador.

## 8. Incertidumbre declarada

- ±0,2 kW de lectura de figura; ±0,4 kW conservador en la resta Senior−Junior; **no incluye error de banco**; par y trabajo derivados correlacionados de la misma potencia (`incertidumbre.csv` fila 9).
- Geometría: barridos históricos explícitos; falta medir perfiles y montaje real para propagar (fila 10). Sensibilidad factorial sin distribución: correlaciones y soluciones alternativas compatibles con una medida escalar (fila 11).
- Resolución/periodicidad: leer malla y paso del archivo histórico; excluir `OutsideDomain`; refinamientos solo dentro del dominio de las opciones físicas (fila 12).
- El error experimental no se infiere del residual numérico; las tolerancias del solver no son incertidumbres experimentales (`docs/validacion-experimental.md`).

## 9. Cierre y limitaciones

- **Veredicto: `NOT VALIDATED`** (conservado; causas documentadas en §2–§4). No se declara validación experimental de ningún caso X30 ni de Dino2.
- No se calibró nada arbitrariamente a un único resultado: las hipótesis de §6 quedan como sensibilidad documentada con sus observables discriminantes.
- Limitaciones de esta sesión: tarea documental; no se reejecutaron build/pruebas ni `analizar.py` (evidencia archivada con hashes); no hubo consultas externas ni permisos rechazados nuevos; el registro de fase previo solo contenía exploración, conservada aquí.
- Tareas relacionadas: SCI-03 (TCC-III, bloqueo 403 documentado), SCI-05 (plan reproducible que debe incluir la prueba discriminante de §7), y las filas de hueco de `capacidad.csv` como requisitos de datos futuros.