# SCI-04 · Revisión de Blair 1990/1996 y escalones de entrainment/combustión

**Informe destinado a:** `docs/autonomy/reports/SCI-04-research.md`
**Rol:** investigador (sin edición de producto en esta sesión)
**Tarea:** `SCI-04` (stream `science`, depende de `SCI-01`)
**Fecha de la copia analizada:** 2026-12-20

> **Declaración de método:** en esta copia **no se ejecutaron pruebas**. El manifiesto de la copia declara que «los tests no se ejecutaron en esta copia» (`_hybrid_evidence/manifest.json:8`, 498 archivos de texto, sin `.git`). Todos los estados de suite citados proceden de informes/logs documentados en el repositorio, no de ejecuciones de esta sesión. No había acceso web ni a la carpeta `evidence/` de la copia original (ver §7).

## 0. Resumen y veredicto

1. **Los bancos Blair 1990/1996 son referencia de modelo, no validación de motor.** Las clases `analytical` / `experimental-digitized` describen la procedencia del dato de contraste; declarar la clase «no certifica la fuente» (`docs/etapa16-calibracion.md:98`) y reproduce el ajuste publicado, no valida Dino2 (criterio ya fijado en SCI-01, `docs/autonomy/reports/SCI-01-research.md:20-22,86,108`).
2. **Existen dos cosas distintas llamadas «entrainment»** y no deben confundirse:
   - El **banco cuasidemensional** (`EntrainmentBurn2T`) está **bloqueado para simulación normal**: la predeterminada sigue siendo Wiebe (`SCI-01-research.md:52,66`; `README.md:5`).
   - El **entrainment dos-zonas 1.7 opt-in** (`src/Dino2.Core/Combustion/*`, adaptadores 4T/2T) está implementado y verificado parcialmente (4T monocilíndrico y punto sintético), pero el **punto 2T representativo no está aceptado** (límite 750 K, referencia incompleta) y multicilindro/Desktop están bloqueados sin iniciar (`SCI-01-research.md:81-83,158-159`).
3. **El fallo REG-SCI-01 en la suite Reactive está corregido en código en esta copia, pero no verificado en esta copia.** La corrección recomendada en `docs/autonomy/reports/REG-SCI-01-research.md:107-126` (omitir el chequeo de dominio cuando la zona no quemada está vacía) está presente literalmente en `src/Dino2.Core/Combustion/EntrainmentTwoZoneCoupler.cs:83-99`, con tasa cero en `massU <= 1e-14` (`:152`). Es implementación; falta la confirmación ejecutando Reactive.
4. **El indicador de detonación es diagnóstico, no predictivo ni de seguridad.** `KnockRisk2T` integra Livengood–Wu con inducción Douaud–Eyzat y declara explícitamente que `I < 1` «no declara seguridad» (`src/Dino2.Core/TwoStroke/KnockRisk2T.cs:11-22,73-74`).

**Veredicto científico:** implementación + verificación numérica parcial. **Ningún caso Blair, entrainment o knock alcanza validación experimental.** Estado general conservado: `0 VALIDATED` (`SCI-01-research.md:20,64,117`).

## 1. Hipótesis verificables contrastadas

| # | Hipótesis | Contraste en esta copia | Resultado |
|---|---|---|---|
| H1 | Los bancos Blair son validación independiente del motor | Fig. 3.16 (1996): «ajustes publicados a datos experimentales volumétricos, no mediciones individuales» (`Blair-1996-FUENTE-VERIFICADA.md:4`); en 1990 los puntos TEST son mediciones de banco separadas de la salida teórica del Prog. 3.2, y la pureza de escape Fig. 3.19 es teórica (`Blair-1990-FUENTE-VERIFICADA.md:5,8`); SCI-01 clasifica ambos como referencia (`SCI-01-research.md:86,108`) | **Refutada.** Son contraste de modelo con la curva que motivó el ajuste |
| H2 | Blair 1990 y 1996 son intercambiables | 1990: `log(1-SE)=M·SR+C`, Prog. 3.2 incremental (`Blair-1990…:4-6`). 1996: ajuste cuadrático `SEv=1-exp(g)`, acoplamiento termodinámico con temperaturas separadas y conversión masa↔volumen (`Blair-1996…:5,7`). FMEP: 100 (1990, `:11`) frente a 105 (1996, `Blair-1996…:9`) | **Refutada.** Deben mantenerse separados (encargo acotado de `Blair-1996…:14`) |
| H3 | «Entrainment bloqueado» = entrainment no implementado | Banco cuasidemensional bloqueado (`SCI-01:52`) **y** dos-zonas 1.7 opt-in implementado (`SCI-01:51,66`; `EntrainmentTwoZoneCoupler.cs:57-62`) | **Refutada en su forma simple.** Coexisten ambos escalones |
| H4 | El fallo Reactive 23/24 de REG-SCI-01 sigue presente en esta copia | REG-SCI-01 lo reproducía con `OutsideCorrelationDomain` espurio a 457,2741° (`REG-SCI-01-research.md:7,15-18`). En esta copia la guarda `massU <= 1e-14 \|\|` existe (`EntrainmentTwoZoneCoupler.cs:90`) con comentario de intención (`:83-89`) | **Refutada en código; verificación pendiente.** La guarda está implementada; sin ejecución no se afirma 24/24 |
| H5 | El indicador de knock predice detonación o declara motores seguros | Doc del código: `I>=1` indica riesgo *según la correlación*; `I<1` no es declaración de seguridad; ON 80–100 PRF extrapolado a gasolina comercial (`KnockRisk2T.cs:17-22,47-50,73-74`) | **Refutada.** Es diagnóstico con avisos |
| H6 | Wiebe es un modelo predictivo de combustión | «Wiebe prescribe fase y conversión»; parámetros no calibrados para Dino2 (`SCI-01:48,78`; `docs/modelo-4t.md:79`) | **Refutada.** Es ley prescrita, no predicción de llama |

## 2. Bancos Blair 1990/1996: qué son y qué no son

### 2.1 Blair 1990 (SAE R-104)

- **Forma del banco:** ajuste `SE=1-exp(M·SR+C)` (Fig. 3.14, p. 137 impresa) y modelo incremental isobárico/isotérmico de volumen constante (§3.3.2, pp. 138–141), con `S` (bypass) e `Y` (desplazamiento) dependientes de `SR`; el listado Prog. 3.2 usa `dSR=0,001`, 1400 pasos, donante del paso anterior (`Blair-1990-FUENTE-VERIFICADA.md:3-6`).
- **Procedencia separada:** parámetros de SCRE/YAM6 verificados visualmente en Figs. 3.17–3.18 (p. 142), pero «M/C teóricos y experimentales son diferentes. Los puntos TEST son mediciones de banco, no la salida del Prog. 3.2» (`:5,8`). Mantener ambas series separadas es requisito de cualquier reproducción.
- **Riesgos documentados:** no extrapolar a `SR=0` (interceptos no nulos, `:4`); las regularizaciones del BASIC (`SRPD=0,0001` si el usuario da cero; `SRM=SRPD+0,0001`) son del programa, no valores publicados del banco (`:6`); `MP=SC/SRPD` es línea vestigial que no define el cortocircuito (`:6`).
- **Acoplamiento a motor:** §5.1.5 (pp. 217–220) propone corregir `SRv` con razones de presión/densidad; son cierres aproximados y no deben imponerse sobre el inventario de especies a posteriori (`:10`). El banco de Dino2 (`BlairThermodynamicBank`) es independiente del solver 0D/1D y conserva masa/energía/trazador con balances explícitos (`src/Dino2.Core/TwoStroke/BlairThermodynamicBank.cs:46-54,161-193`), lo que lo sitúa en verificación numérica del cierre, no en validación de motor.

### 2.2 Blair 1996 (SAE R-161)

- **Forma del banco:** diez conjuntos `K0,K1,K2` cotejados visualmente (Fig. 3.16, p. 236 impresa / PDF 258), `SEv=1-exp(g(SRv))` con `g` cuadrático; banco isotermo/isóbaro/isovolumétrico con pureza de salida por derivación (`Blair-1996-FUENTE-VERIFICADA.md:4-5`).
- **Erratas que impiden copiar literalmente:** la ec. 3.3.12 impresa (p. 239) tiene signo incompatible con la derivada y con las Figs. 3.18/19; el script de curvas ya usa el signo correcto (`:5`). La ec. 3.3.17 (p. 243) deriva de un cociente de densidades impreso invertido; la conversión consistente es la indicada en `:7`. La regularización de valores nulos iniciales en Fig. 3.18 **no está documentada**: no inferirla sin fuente (`:5`).
- **Acoplamiento termodinámico:** temperaturas separadas fresca/residual (`Ctemp=0,65·Kcp·Kse`, ecs. 3.3.13–15), conversión `SE` masa→volumen e inversión de la curva para pureza instantánea (`:7`). Es el cambio sustantivo frente a 1990; exige derivación y casos límite verificados por separado (`:7,14`).
- **Caso Cartwright 125 racing (§5.5.2, pp. 394–402):** geometría y ajustes publicados (bore 56 mm, EVO 81°ATDC, Wiebe a=5,25/m=1,25, etc.) pero «faltan detalles de conductos, mapa de válvula y condiciones; no afirmar caso ejecutable completo» (`:11`). YAM14 es perfil **asumido** por Blair para ese caso, no medido; el punto 8800 rpm no es comparable sin modelar la posición de válvula variable (`:11`).

### 2.3 Clasificación de datos

Las clases `synthetic`, `experimental-raw`, `experimental-digitized` y `analytical` están definidas en el contrato de calibración (`src/Dino2.Core/Calibration/CalibrationModels.cs:36-37`), y SCI-01 los bancos Blair «de referencia (`analytical`/`experimental-digitized`); contraste de modelo, no banco independiente» (`SCI-01-research.md:86,108`). Consecuencia operativa: un banco Blair puede verificar que el cierre de barrido de Dino2 reproduce la curva publicada dentro de su dominio (verificación), pero **nunca** por sí solo valida potencia/presión de un motor concreto (validación), porque la curva ya contiene el ajuste del autor y, en el caso Cartwright, hipótesis asumidas (YAM14, temperaturas supuestas).

## 3. Estado del escalón de entrainment

| Escalón | Estado documentado | Evidencia en esta copia |
|---|---|---|
| Wiebe prescrita (predeterminada) | Prescribe fase/conversión; no calibrada | `SCI-01-research.md:48,78`; valor histórico conservado en plantilla 2T (`docs/desarrollo.md:48`) |
| Banco cuasidemensional `EntrainmentBurn2T` | **Bloqueado**: el solver lo rechaza para simulación normal; conserva el proyecto pero «no predice un ciclo» | `SCI-01:52`; test fuente `tests/Dino2.Tests/Stage13Checks.cs:156-176,297-313` (no ejecutado aquí) |
| Dos-zonas 1.7 opt-in 4T mono | Implementado; verificación numérica parcial (balances, reunión EVO); dominio de correlación 1977 rechazado fuera de rango | `SCI-01:51,79,81,135`; acoplador `EntrainmentTwoZoneCoupler.cs:57-62,90-103` |
| Dos-zonas 1.7 opt-in 2T | Implementado pero punto representativo **no aceptado** (750 K, referencia incompleta) | `SCI-01:82,135,158` |
| Multicilindro (C3) / Desktop+persistencia (C4) | **Bloqueadas, no iniciadas**; dependen de un 2T aceptado | `SCI-01:53-54,159` |

**Hallazgo nuevo de esta revisión (H4):** el fallo Reactive descrito en REG-SCI-01 (excepción espuria cuando `massU <= 1e-14` sustituye `Tu` por temperatura de quemados, `REG-SCI-01-research.md:84-93`) ya tiene su corrección raíz aplicada en esta copia (`EntrainmentTwoZoneCoupler.cs:83-99`): la guarda omite el chequeo de dominio solo con zona no quemada vacía y la tasa es cero (`:152`), mientras que con masa fresca el dominio «still applies» (`:88-89`). Esto **no relaja** el rango de correlación. Queda pendiente la confirmación por ejecución (ver §6, paso 1). Nótese además que la carpeta `evidence/dino2-1.7-entrainment/` citada por SCI-01 no forma parte de esta copia textual, por lo que los balances allí archivados no han podido re-contrastarse directamente aquí (§7).

## 4. Estado del indicador de detonación (diagnóstico)

- **Modelo:** `τ = 0,01768·(ON/100)^3,402 · p[atm]^−1,7 · exp(3800/T)` [s] (Douaud–Eyzat) integrado con Livengood–Wu por trapecios sobre la historia de gas no quemado, con onset interpolado donde `I` cruza 1 (`KnockRisk2T.cs:15,27-32,53-75`).
- **Declaración del propio código:** «EXPERIMENTAL: calibración PRF ON 80–100 extrapolada a gasolina comercial por el usuario; el número de octano declarado no es una composición… `I<1` **no** declara seguridad» (`:17-22`); avisos equivalentes se emiten en cada resultado (`:47-50,73-74`).
- **Verificación existente (fuente, no ejecutada aquí):** anclas de la correlación, monotonía ON 90 > ON 95 en integral y rechazo de ON fuera de correlación (`tests/Dino2.Tests/Stage13Checks.cs:176-193,307-310`). Eso verifica consistencia interna y orden correcto, no predicción de knock real: no hay en la copia un caso con presión medida oscilatoria, combustible caracterizado (RON/MON/composición) y reserva independiente.
- **Escalón alcanzado:** implementación + verificación de la correlación. **No** validación. SCI-01 lo clasifica igual: «Experimental (diagnóstico)… no hay predicción validada de detonación» (`SCI-01:47,85`).

## 5. Referencias bibliográficas comprobables en esta copia

Localizadores impresos salvo indicación contraria. «Sin DOI en las fuentes consultadas» significa que la copia no registra DOI para ese título; no se inventa ninguno.

1. **Blair, G. P.** *The Basic Design of Two-Stroke Engines*. SAE R-104, 1990 (2.ª impresión 1993). ISBN 1-56091-008-9. Sin DOI en las fuentes consultadas. Localizadores verificados: cap. 3, pp. 134–143 (Fig. 3.14, p. 137; §3.3.2, pp. 138–141; Figs. 3.17–3.18, p. 142; Fig. 3.19, p. 143); ProgList 3.2, pp. 466–469; §5.1.5, pp. 217–220; §5.1.6, p. 221. Fuentes: `docs/investigacion/fuentes.md:2`, `docs/investigacion/datos-qub/Blair-1990-FUENTE-VERIFICADA.md:2-11`.
2. **Blair, G. P.** *Design and Simulation of Two-Stroke Engines*. SAE R-161, 1996. ISBN 1-56091-685-0. Sin DOI en las fuentes consultadas. Localizadores verificados: §3.3.1–3.3.4, pp. 233–244 (Fig. 3.16, p. 236 / PDF 258; ec. 3.3.12, p. 239; ec. 3.3.17, p. 243); §5.4, pp. 378–379 (ec. 5.4.2); §5.5.1–5.5.2, pp. 380–402 (Cartwright, pp. 394–402 / PDF 414–422). Fuentes: `docs/investigacion/fuentes.md:3`, `docs/investigacion/datos-qub/Blair-1996-FUENTE-VERIFICADA.md:2,4-12`.
3. **Metghalchi, H.; Keck, J. C.** (1982), correlación de velocidad laminar de iso-octano. DOI: https://doi.org/10.1016/0010-2180(82)90127-4 (URL ScienceDirect PII 0010218082901274 registrada en `docs/etapa11.md:27`). Citado en `SCI-01-research.md:112` y como dominio de `ConditionedBurn` / enumerado en `EntrainmentTwoZoneCoupler.cs:13`. *Incidencia:* título/revista/páginas no transcritos en los archivos consultados; completar la ficha desde el DOI es tarea pendiente (§6.5), no un dato que este informe pueda afirmar.
4. **Douaud, A.; Eyzat, P.** (1978), tiempo de inducción de detonación — forma usada en `KnockRisk2T.cs:15-17`, con verificación declarada «en ANSYS Fluent/CFX Theory y en literatura de knock». *Incidencia:* la copia no contiene título, revista/páginas ni DOI de la fuente primaria, ni versión/sección del manual ANSYS; es el hueco bibliográfico principal de este escalón (§6.5).
5. **Livengood, J. C.; Wu, P. C.** Integral de autoencendido `I=∫dt/τ` — invocada en `KnockRisk2T.cs:7,12-13`. *Incidencia:* igual que (4), sin ficha primaria en la copia.
6. **Contexto (no banco Blair):** Ortenzi & Bossaglia 2023, *Energies* 16(13):4947, DOI https://doi.org/10.3390/en16134947 (`docs/investigacion/fuentes.md:4`) — solo como precedente de contraste diagnóstico X30 en SCI-01, fuera del alcance de bancos Blair de esta tarea.

Categorías de procedencia de datos ya definidas en el repositorio (`measured_raw`, `digitized`, `published_fit`, `published_simulation`, `assumed`, etc., `docs/investigacion/fuentes.md:8`): aplicarlas a cada serie Blair digitalizada antes de cualquier contraste.

## 6. Plan de validación concreto (siguiente paso verificable)

1. **Confirmar el arreglo REG-SCI-01 (única suite necesaria, causa concreta ya identificada).** *Programador:* `dotnet build tests/Dino2.Reactive.Tests -c Release` y `dotnet run --project tests/Dino2.Reactive.Tests -c Release`. Criterio: 24/24 grupos y el caso EVO=500° supera 457,2741° sin `ModelDomainException` (criterios ya escritos en `REG-SCI-01-research.md:130-139`). Si persiste el fallo en el mismo punto, instrumentar `massU` en la etapa RK4 antes de tocar tolerancias. Los selectores `-- --entrainment-only` / `-- --two-stroke-entrainment-only`, si se usan, son diagnóstico y no sustituyen la suite completa.
2. **Blair 1990:** digitalizar por separado los cruces TEST de Figs. 3.17–3.18 y la salida teórica del Prog. 3.2 (incluida la variante sin regularización `SRPD`), y contrastar el banco conservativo (`BlairThermodynamicBank`) contra ambas series sin fusionarlas (`Blair-1990…:8`). Criterio: residuos por serie y dominio `SR` declarado, sin extrapolar a `SR=0`.
3. **Blair 1996:** verificar la pureza de escape con el signo corregido de la ec. 3.3.12 frente a Figs. 3.18/19, resolver o acotar la regularización de los nulos iniciales, y derivar por separado los casos límite de la conversión de la ec. 3.3.17 (`Blair-1996…:5,7`). Criterio: nota de errata versionada junto a cada coeficiente usado.
4. **Validación de motor (único camino a `VALIDATED`):** un caso con geometría medida, presión angular sincronizada, composición/atrapamiento y combustible/encendido declarados, con predicciones congeladas antes de abrir la reserva y presupuesto de incertidumbre experimental (protocolo SCI-01: `docs/validacion-experimental.md` vía `SCI-01:168-172`). Cartwright 1996 solo será ejecutable tras obtener mapa de válvula, conductos y condiciones que hoy faltan (`Blair-1996…:11`). Hasta entonces, todo contraste Blair se reporta como referencia.
5. **Bibliografía primaria pendiente (consultor/programador):** ficha completa de Metghalchi–Keck 1982 desde su DOI; fuente primaria Douaud–Eyzat 1978 y Livengood–Wu (autor/título/revista/páginas o DOI); si se mantiene la verificación vía ANSYS, manual, versión y sección exactas. Sin esa ficha, el indicador de knock permanece diagnóstico sin cadena de procedencia completa.
6. **Entrainment 2T:** no reabrir multicilindro/Desktop hasta aceptar un punto 2T dentro de dominio sin alterar la distribución (estado E08 en SCI-01: `SCI-01:158-159,171`); identificar por separado turbulencia/escala/kernel/buja/avance/pérdida térmica antes de calibrar (`SCI-01:82,172`). Mientras tanto, el banco cuasidemensional sigue bloqueado y Wiebe sigue siendo la predeterminada.

## 7. Límites de esta revisión

- **Copia sin `evidence/`, sin `.git` y sin binarios:** el manifiesto (498 archivos de texto) excluye la carpeta `evidence/` y los logs de `.git/dino2-autonomy/`; por tanto, las evidencias archivadas citadas por SCI-01/REG-SCI-01 (p. ej. `DICTAMEN-FINAL.md`, `MATRIZ-LIMITACIONES`) y los CSV de `docs/investigacion/datos-qub/` y `datos-verificacion/` solo han podido inventariarse por nombre, no re-analizarse valor a valor. Las afirmaciones que dependen de ellas se atribuyen a SCI-01/REG-SCI-01, no a contraste directo.
- **Sin ejecución:** no se afirma que ninguna suite pase o falle en esta copia. El «24/24» de §6.1 es criterio de aceptación, no resultado.
- **Sin acceso web:** los DOI se transcriben tal como figuran en el repositorio; su resolución no se ha comprobado en esta sesión.
- **PDFs de Blair:** las notas de verificación de fuente primaria (con páginas impresas/PDF y erratas) son la evidencia usada; los PDF completos no forman parte de los archivos textuales consultados (`docs/investigacion/fuentes.md:13` advierte además de no distribuirlos sin revisar licencia).
- **Presupuesto de lecturas:** revisión documental acotada a los archivos citados; no se han repetido suites ya registradas ni se ha buscado en TEMP/fuera de la copia.

## 8. Correspondencia con la aceptación de SCI-04

- ✅ Informe que distingue bancos Blair (referencia) de validación de motor: §0, §1 (H1–H2), §2, §6.4.
- ✅ Estado del banco de entrainment (bloqueado cuasidemensional / opt-in dos-zonas / arreglo REG presente sin verificar) y del indicador de detonación diagnóstico: §0, §3, §4.
- ✅ Referencias con autor/título/página/ISBN y DOI/URL donde constan en la copia, con huecos explícitos donde no constan: §5.

**Cierre:** SCI-04 queda documentado como **implementación/verificación parcial, sin validación experimental**. La tarea siguiente verificable es el paso 1 de §6 (una sola suite, una causa concreta); la validación de motor —Blair, entrainment 2T o knock— exige los datos independientes descritos en §6.4–6.6 y no debe declararse con la evidencia actual.
