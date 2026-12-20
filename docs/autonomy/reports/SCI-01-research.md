# SCI-01 · Inventario científico actualizado de modelos 2T/4T

Rol: investigador. Fecha: 2026-12-19. Tarea `SCI-01` (stream `science`, sin dependencias).
Alcance: consolidar el inventario científico del repositorio Dino2 — modelos 2T/4T disponibles, contrastes experimentales, conservación, convergencia, límites de dominio e incertidumbre — distinguiendo **implementación**, **verificación numérica** y **validación experimental**. Este documento es la base para el plan reproducible (SCI-05); no edita producto, no ejecuta el solver y no declara validación experimental de ningún caso.

## 0. Estado verificado del entorno de esta sesión

- Rama de trabajo: `autonomous/work/sci-01`; HEAD `8149381` («autonomy SCI-01: review 1»); árbol limpio (`git status --short` sin entradas). *Corrección 2026-12-20 (fase de implementación): la redacción anterior citaba HEAD `945c7ff`; se actualiza al HEAD vigente. `git diff --stat 945c7ff HEAD` confirma que desde entonces solo se tocaron `docs/autonomy/reports/*` y `tools/autonomy/*`; ningún hallazgo científico depende de esos commits.*
- Base de la misión: `be1a07b` (evidence del motor representativo C2 y regresión 1.7). Commits posteriores: `c95f4da`, `f313a96`, `76b2f2f`, `bca5a2b`, `0bfa741` (investigación SCI-01), `a43fe7c` (informe de implementación), `ccc37c6`, `945c7ff`, `760b952` (informe de implementación 1), `64aab3f`, `43fa0ed`, `143a4bb`, `c8c0411`, `e212e15`, `8149381` (revisión SCI-01, veredicto pass); ninguno modifica `src`, `tests`, ejemplos ni ecuaciones.
- Versión de producto: `1.7.0` (`Directory.Build.props`, registrado en `docs/autonomy/reports/INVENTARIO.md`).
- Buzón de consultas `docs/autonomy/consultations/`: **vacío** (glob sin archivos). No hay respuestas externas que revisar al inicio de esta fase; ninguna duda técnica de esta tarea quedó sin resolver con evidencia local, por lo que no se escribió request.
- Limitación de sesión: no se reejecutaron build ni pruebas en esta fase (tarea documental). La verificación numérica citada proviene de evidencia ya documentada en el repositorio (logs y matrices en `evidence/`); el build base 0/0 y las suites pasantes fueron registrados por fases anteriores (`INVENTARIO.md`, `evidence/dino2-1.7-entrainment/REGRESION.md`, `evidence/stage16-final-r3/README.md`).

## 1. Criterios de clasificación usados

Definiciones aplicadas de forma estricta a lo largo del documento (alineadas con `docs/validacion-experimental.md` y `docs/referencia-cientifica.md`):

- **Implementación:** existe código en `src/` con configuración, dominio declarado y avisos; no implica exactitud física.
- **Verificación numérica:** existe evidencia reproducible en el repositorio (pruebas de suites, bancos analíticos, contrastes con Cantera/datos publicados, balances, refinamientos, periodicidad). Verifica el cálculo, no la exactitud frente a un motor real.
- **Validación experimental:** exige datos medidos independientes, con geometría, condiciones, incertidumbre y reserva fuera del ajuste, reproducibles desde el repositorio. **Actualmente no existe para ningún motor de Dino2**: la campaña etapa 3 conserva `13 FAILED / 177 NOT VALIDATED / 0 VALIDATED` (`README.md`, etapa 3 conservada) y todos los veredictos por capacidad son `NOT VALIDATED`/`RESTRICTED` (`evidence/experimental-validation-13/capacidad.csv`).

Regla adicional: reproducir los coeficientes ajustados de una publicación (p. ej. Metghalchi–Keck) es reproducción de su ajuste, no validación independiente de Dino2 (`docs/validacion-experimental.md`). Un contraste que usa la misma curva que motivó la selección de hipótesis es diagnóstico, no validación (`evidence/experimental-validation-13/x30-root-cause/INFORME.md`).

## 2. Tabla por capacidad (actualizada a 1.7.0)

Categorías: **Predeterminada** (ruta normal), **Alternativa** (opción soportada y verificada), **Experimental** (implementada con limitaciones declaradas, sin validación experimental suficiente), **Bloqueada** (banco desacoplado o dependencias no aceptadas), **No implementada**. Base: `evidence/dino2-1.3-final-consolidation/INVENTARIO-FUNCIONAL.md`, actualizado con los commits de entrainment 1.7 (`1953e1b`, `2c92779`, `f1aeede`, `5b9cd29`, `be1a07b`) y el estado r3 de calibración (`docs/etapa16-r3-matriz-pendientes.md`).

| Capacidad | Estado | Evidencia / notas |
|---|---|---|
| Simulación 2T monocilíndrica (curva, trazas, balances) | Predeterminada | `docs/modelo-2t.md`; `src/Dino2.Core/TwoStroke/`; `Dino2.TwoStroke.Tests` |
| Simulación 4T monocilíndrica | Predeterminada | `docs/modelo-4t.md`; `src/Dino2.Core/FourStroke/`; `Dino2.FourStroke.Tests` |
| Multicilíndricos 2T en línea (2–4) y 4T (V/bóxer solo cinemática) | Predeterminada | `docs/modelo-multicilindrico-2t.md`, `docs/modelo-multicilindrico-4t.md`; `Dino2.Multicylinder.Tests --stage10` |
| Termodinámica/termoquímica: especies, equilibrio UV, oxidación parcial | Predeterminada/Alternativa | `docs/modelo-termoquimico.md`, `docs/informe-etapa3.md`; conservación de elementos 1e-12 (`docs/investigacion/07-combustion.md`) |
| Dinámica de gases 1D (HLLC/HLL, MUSCL, conductos, bocas, paredes) | Predeterminada | `docs/informe-etapa4.md`, `docs/cierre-etapa4.md`; pruebas Sod/reflexión/conservación/refinamiento |
| Admisión por láminas estáticas (cuasiestática) | Predeterminada | `docs/modelo-2t.md` §láminas; contacto unilateral, rigidez/apertura medibles estáticamente |
| Láminas dinámicas (1er modo modal) | Experimental (alternativa) | `ReedDynamics.cs`; verificada analíticamente; sin lift medido; sin 2º modo (L08); `INVENTARIO-FUNCIONAL.md` |
| Admisión por pistón | Alternativa | `PistonIntake.cs`; verificada; sin contraste experimental propio |
| Disco rotativo | Alternativa | `RotaryIntake.cs`; ley trapezoidal verificada; sin validación experimental nueva |
| Transfers independientes 1D por cara | Alternativa | `TwoStrokeTransferDucts.cs`; Cd por cara/dirección; usado en diagnóstico X30 (no validación) |
| Barrido zonal Blair 1990 (SCRE/Yamaha6/Yamaha14/personalizado/CFD) | Predeterminada en plantilla moto | `Blair1990Scavenging.cs`, `CfdScavengingProfileImporter.cs`; requiere ports-v4; bancos son referencia, no validación |
| Barrido geométrico (curva SEv(SR) desde accesos) | Experimental estable | `GeometricScavenging2T.cs`; estable en solver (X30 3 regímenes); precisión sin datos por cara |
| JetReach multicara (extracción orientada) | Experimental estable | `TransferJet.cs`; con auxiliares/boost requiere geometría relativa de chorros |
| Barrido histórico jet–bulk / homogéneo | Alternativa (legacy) | No predeterminado desde 1.0 |
| Escapes auxiliares (directos y 1D) + colector común | Alternativa | `ExhaustBranches.cs` |
| Boost ports | Alternativa | Cara cárter→cilindro independiente |
| Powervalves (RoofShift/HeightScale, ley por régimen) | Alternativa | Ley geométrica sin validación |
| Indicador de detonación Livengood–Wu/Douaud–Eyzat | Experimental (diagnóstico) | `KnockRisk2T.cs`; ON declarado; **no declara seguridad**; no hay predicción validada de detonación (`docs/investigacion/07-combustion.md`) |
| Combustión Wiebe prescrita | Predeterminada | `docs/modelo-4t.md` §combustión; parámetros no calibrados para Dino2 |
| Combustión turbulenta MK 1.2 (duración) | Experimental | `TurbulentBurn2T.cs`; fuera de dominio MK en 2T típico, avisado |
| Wiebe escalada ConditionScaled 4T (Metghalchi–Keck) | Alternativa | `ConditionedBurn.cs`; con dominio declarado |
| Combustión entrainment dos zonas (1.7, opt-in) | Experimental | `src/Dino2.Core/Combustion/*`, `EntrainmentBurn2T.cs`, adaptadores 4T/2T; identificadores propios; ver §4 y §5 |
| Banco de entrainment cuasidemensional (desacoplado) | **Bloqueada** | El solver lo rechaza para simulación normal; predeterminada Wiebe (`README.md`, `INVENTARIO-FUNCIONAL.md`) |
| Entrainment en multicilindro (C3) | Bloqueada (no iniciada) | Depende de un punto 2T aceptado (`evidence/dino2-1.7-entrainment/DICTAMEN-FINAL.md`, MATRIZ E10) |
| Entrainment en Desktop/persistencia (C4) | Bloqueada (no iniciada) | `DESKTOP.md`, `PERSISTENCIA.md`; MATRIZ E13 |
| Sobrealimentación/turboconjunto (1.5/1.6) | Implementada | `src/Dino2.Core/Supercharging/*`; dominio con entrainment no verificado (MATRIZ E11) |
| Cd escalares / mapas Cd (0D y ports-v4) / Cda Blair | Alternativa | Contratos diferenciados; covarianza nodal Cd pendiente (INT-03) |
| Herramientas de diseño de lumbreras / áreas-tiempo / cámaras de expansión | Predeterminada (Desktop/Core) | `src/Dino2.Core/DesignTools/`; radio de esquina no transferido al solver (avisado) |
| Estudios paramétricos (≤96 variantes) y comparación A/B | Predeterminada | `src/Dino2.Core/Studies/`; `StudyPlan.MaximumVariants=96` |
| Calibración física (simplex, mapas Cd, acústica, refinamiento) | Implementada/integrada | `src/Dino2.Core/Calibration/`; evidencia `evidence/stage16-final-r3/`; campañas **sintéticas**, no identificación experimental |
| Continuación real del optimizador (cursor/PRNG/caché/reservas) | No implementada | Solo `exact-replay`/`approximate-restart`; pendiente r3 (INT-02) |
| Importación CAD (DXF/STEP) | No implementada | Flujo CAD→modelo manual |
| Optimización automática de diseño | No implementada | Estudios manuales; motor de diseño pendiente (OPT-01..05) |
| Co-simulación, tiempo real, acústica completa de planta | No implementada | Fuera del alcance declarado |
| Validación experimental absoluta | **No demostrada** | `0 VALIDATED` (etapa 3 conservada); uso comparativo condicionado (`README.md`, `docs/validacion-experimental.md`) |

Lectura: las rutas predeterminadas reproducen el comportamiento histórico cuando no se declara opción experimental; toda opción experimental se anuncia en `ConfigurationNotices` y en sus resultados. El entrainment 1.7 es opt-in con identificadores propios (`ModelOptions.cs`: `BurnLaw.EntrainmentTwoZone`, `four-stroke-isooctane-entrainment-two-zone-v1`); los valores predeterminados no cambian y no hay selector Desktop (`DICTAMEN-FINAL.md`).

## 3. Clasificación por fenómeno

Cada fenómeno se clasifica en el escalón más alto **evidenciado**: implementación → verificación numérica → validación experimental. Ninguno alcanza validación experimental.

| Fenómeno | Implementación | Verificación numérica | Validación experimental | Referencia de evidencia |
|---|---|---|---|---|
| Cinemática biela–manivela (2T/4T) | Sí | Sí | No | `docs/modelo-2t.md`, `docs/modelo-4t.md`; suites 2T/4T |
| Pseudoaire cp(T) NASA7 (200–6000 K) | Sí | Sí (contraste Cantera etapa 2) | No | `docs/modelo-4t.md` §termodinámica; `docs/informe-etapa2.md` |
| Especies iso-octano, equilibrio UV CO₂/CO y H₂O/H₂ | Sí | Sí (pruebas UV, energía, elementos, refinamiento) | No | `docs/informe-etapa3.md`; `Dino2.Reactive.Tests` |
| Oxidación parcial restringida (CO primero, φ≤25/17≈1,47) | Sí | Sí (conservación de elementos 1e-12; cota derivada) | No | `docs/investigacion/07-combustion.md` §etapa física 2T |
| Combustión Wiebe prescrita (avance/duración/`a`,`m`) | Sí | Sí (normalización, eventos separados, intervalo válido) | No | `docs/modelo-4t.md` §combustión; parámetros no calibrados |
| Correlación laminar Metghalchi 1977 (entrainment) | Sí | Dominio implementado y **rechazado fuera de rango** | No | `evidence/dino2-1.7-entrainment/VELOCIDAD-LAMINAR.md`; MATRIZ E06 |
| Correlaciones turbulentas/escala (MK82, closures C1) | Sí | Simplificación empírica declarada; no es Blizard–Keck exacto | No | `DICTAMEN-FINAL.md`; `TURBULENCIA.md`; MATRIZ E07 |
| Entrainment dos zonas 4T monocilíndrico | Sí (opt-in) | Sí: incorporación/consumo de masas, núcleo dos zonas, estado global al SOC verificados en banco y 4T mono | No | `BALANCES.md`, `ADAPTADOR-4T.md`, `VALIDACION-4T-1500RPM.csv`; MATRIZ E03–E05 |
| Entrainment dos zonas 2T anfitrión | Sí (opt-in) | Parcial: referencia incompleta; representativo **no aceptado** (límite 750 K, corridas rechazadas) | No | `VALIDACION-MOTORES-2T.md`, `VALIDACION-MOTORES-REPRESENTATIVOS.md`, `CIERRE-2T-CORRELACION-1977.json`; MATRIZ E08 |
| Punto 4T representativo con CA10/50/90 (EVO 500°) | Sí | Sí como **aceptación numérica sintética**; sin matriz completa de refinamiento/inicialización | No | `VALIDACION-4T-1500RPM-REPRESENTATIVO.csv`; `DICTAMEN-FINAL.md` §límites |
| Reunión de zonas (masa/energía, saltos p–S) | Sí | Sí: conservación con saltos cuantificados; no se añade energía para eliminarlos | No | `TRANSICIONES-TERMODINAMICAS.md`; `TRANSFERENCIA-TERMICA-ZONAL.md` |
| Indicador de detonación (Livengood–Wu/Douaud–Eyzat) | Sí | Diagnóstico con ON declarado | No; pmax/gradiente no son índice de knock | `KnockRisk2T.cs`; `docs/investigacion/07-combustion.md` |
| Barrido zonal Blair (SCRE/YAM6/YAM14) | Sí | Bancos de referencia `analytical`/`experimental-digitized`; contraste de modelo, no banco independiente | No | `evidence/blair-scavenging-model/`, `docs/investigacion/11-validacion.md` §nuevos casos Blair |
| Barrido geométrico SEv(SR) / JetReach | Sí | Estable en solver (X30 3 regímenes); precisión sin datos por cara | No | `INVENTARIO-FUNCIONAL.md`; `GeometricScavenging2T.cs`, `TransferJet.cs` |
| Lámina cuasiestática y modo modal 1 | Sí | Modal verificado analíticamente; sin lift medido | No | `INVENTARIO-FUNCIONAL.md`; `ReedDynamics.cs` |
| Flujo de válvulas/tobera (γ local, límite sónico) | Sí | Sí (conservación y límite sónico NASA Glenn; pruebas de flujo) | No | `docs/modelo-4t.md` §válvulas |
| Conductos 1D MUSCL/HLLC + contornos | Sí | Sí (Sod, reflexión, conservación, refinamiento E96→E192) | No | `docs/informe-etapa4.md`, `docs/cierre-etapa4.md`; `docs/investigacion/10-numerica.md` |
| ReservoirBoundary/DuctWall (recuperación 4T/2T) | Sí | Sí (reflexión extremo abierto, cuarto de onda, caída laminar) | No | `docs/referencia-cientifica.md`; `docs/etapa11.md` |
| Transferencia térmica Hohenberg | Sí | Correlación empírica transferida; multiplicador editable | No | `docs/modelo-4t.md` §térmica (Hohenberg SAE 790825) |
| Fricción Chen–Flynn/FMEP | Sí | Forma verificada; coeficientes transferidos con inconsistencia dimensional de QCF declarada | No | `docs/modelo-4t.md` §fricción; campaña sintética 4T r3 (69 evaluaciones) |
| Multicilindro: redes, fases, uniones compactas | Sí | Sí (sincronización, conservación, límite aislado, refinamiento A/B) | No | `docs/modelo-multicilindrico-2t.md`, `docs/etapa10.md`; `Dino2.TwoStroke.Tests --stage10` |
| Sobrealimentación/turboconjunto | Sí | Verificación de red; dominio con entrainment no verificado | No | `src/Dino2.Core/Supercharging/`; MATRIZ E11; `evidence/dino2-1.6-turbocharging/` |
| Periodicidad y convergencia de ciclo | Sí | Criterio numérico (dos ciclos consecutivos); refinamientos documentados | No | `docs/referencia-cientifica.md` §convergencia; `docs/investigacion/10-numerica.md` |
| Conservación masa/energía/marcador/especies | Sí | Sí (balances por ciclo, ledger, pruebas de suites) | No | `evidence/real-engines/ledger.csv`; `evidence/dino2-1.7-entrainment/BALANCES.md`; suites |
| Marcador de procedencia 2T (barrido dos inventarios) | Sí | Sí (balance global de marcador; cierre de escape registrado) | No | `docs/modelo-2t.md` §barrido; `docs/investigacion/05-barrido.md` |

## 4. Contrastes experimentales disponibles y su estado

| Fuente / caso | Qué aporta | Aptitud para Dino2 | Estado |
|---|---|---|---|
| Etapa 3 (conservada) | Veredictos por capacidad | — | `13 FAILED / 177 NOT VALIDATED / 0 VALIDATED` (`README.md`) |
| X30 Senior/Junior (Ortenzi y Bossaglia 2023, DOI 10.3390/en16134947) | Geometría Fig. 9 reconstruida; potencia de banco Fig. 10 digitalizada (19 puntos, 6500–15500 rpm) | Contraste **diagnóstico**: la curva motivó la selección de hipótesis; no es independiente | `NOT VALIDATED` con sesgo y huecos (`evidence/experimental-validation-13/x30-root-cause/INFORME.md`) |
| TCC-III (Michigan, DOI 10.7302/Z2H41PCD) | Anuncia geometría, presión, imágenes; combustibles metano/propano | Deep Blue HTTP 403; sin trazas descargadas; combustible fuera del modelo iso-octano; solo motored | No usado para validación (`docs/validacion-experimental.md`) |
| Greeves 380 (Cahoon, ensayos instrumentados) | 41 filas de prestaciones + geometría básica por variante | Candidato 2T nivel D para ondas y contrastes reservados; faltan operadores equivalentes | `NOT VALIDATED` (`capacidad.csv` fila Greeves; `evidence/experimental-validation-13/greeves/`) |
| Blair 1990/1996 (SAE R-104/R-161) | Bancos QUB-SP, SCRE/YAM6/YAM14, Cartwright 125 racing, Motosierra65, QUB400 | Referencia de modelo (`analytical`/`experimental-digitized`); figuras de simulación de Blair no son banco independiente | Bancos de referencia, no validación (`docs/investigacion/11-validacion.md`) |
| ETRF surrogate gasoline (Zenodo 21408734) | Canales agregados RPM/lambda/CA50/IMEP | Sin traza p–θ, geometría, alzadas/Cd; calibración ECU ≠ calibración Dino2 | Insuficiente (`docs/validacion-experimental.md`) |
| Cruccolini (Mendeley 6tjbcd9csy) y Yang (Mendeley vp596b2kdn) | Presión de combustiones; dual metanol/gas natural | Combustible/mezcla/corona fuera del modelo implementado | Candidatos de otro dominio, no validación |
| Darmstadt (Data in Brief, PMC9189782) | Geometría, válvulas, presiones tabuladas | La tabla 2 es **dato simulado** de contorno, no medición independiente | No presentable como medición |
| Metghalchi y Keck 1982 (DOI 10.1016/0010-2180(82)90127-4) | Coeficientes de velocidad laminar iso-octano | Fundamenta correlación; reproducir su ajuste no valida Dino2 | Correlación, no validación |
| Booy WSC 1969 / SAE 690135; Jones Adelaide 1978; Fleck SAE 972738 y 2004-01-3561; Vacas UWTSD; Foudray–Ghandhi SAE 2003-32-0081 | Instrumentación 2T, alzada de láminas, RS125, ciclo a ciclo KTM, muestreo de gases atrapados | Ninguno entrega geometría+condiciones+series sincronizadas del mismo motor con ajuste y reserva independientes | Insuficientes para validación (`docs/datos-experimentales-2t.md`) |
| Eindhoven (reflexión de boca) | Espécimen de banco digitalizado, ka≤0,25 | Ajuste retrospectivo; otra boca y sesión reservada pendientes | `RESTRICTED` (`capacidad.csv` fila 4) |
| LJ465Q, RSA125, Aprilia, X30 proxy | Configuraciones proxy con procedencia registrada | Contrastes de modelo y sensibilidad; plano a caja incompatible con cigüeñal (RSA125) | Proxy, no validación (`docs/biblioteca-validacion.md`; `evidence/real-engines/`) |

Conclusión de la sección: **no existe ningún conjunto reproducible que permita declarar validación experimental de Dino2**. Los motores de investigación (X30, TCC-III, Greeves, Blair, LJ465Q, RSA125) conservan veredictos `NOT VALIDATED`/`RESTRICTED` y huecos de datos documentados (`evidence/experimental-validation-13/capacidad.csv`, `docs/datos-experimentales-2t.md`, `docs/validacion-experimental.md`).

## 5. Conservación y convergencia (verificación numérica)

- **Conservación:** masa, energía y marcador se verifican por ciclo en las suites (2T/4T/multicilíndrico/reactiva); la oxidación parcial conserva elementos a 1e-12 (`docs/investigacion/07-combustion.md`); el entrainment conserva masa y energía en la reunión con saltos de presión y entropía congelada cuantificados, sin añadir energía para eliminarlos (`evidence/dino2-1.7-entrainment/BALANCES.md`, `TRANSICIONES-TERMODINAMICAS.md`); los balances por ciclo de los motores reales están en `evidence/real-engines/ledger.csv`.
- **Periodicidad:** criterio de dos ciclos consecutivos bajo tolerancia a la misma fase, con escalas de referencia de masa/energía/momento (`docs/modelo-2t.md`, `docs/modelo-4t.md` §método numérico). Los fallos de periodicidad se publican por RPM y quedan fuera de la clasificación; no se rellenan curvas con extrapolaciones.
- **Refinamiento documentado:** caso V4 mono 15000 rpm: 29,130 kW base frente a 29,508 kW con refinamiento conjunto; E96→E192 cambia el escape ~−0,156 % (no es validación física ni convergencia de todos los observables; diagnóstico radial pendiente) (`docs/investigacion/10-numerica.md`). X30 zonal: refinamiento combinado 32→64 y paso 0,65→0,325° cambia ~0,55 % a 11500 rpm, no generalizable a altas RPM (ibídem).
- **Refinamiento de calibración (r3):** campaña sintética 4T con `--refine-physical`: spread temporal máximo 0,01118 W frente a incertidumbre sintética declarada de 50 W; espacial `NotApplicable` por no existir malla espacial ajustable (`evidence/stage16-final-r3/README.md`, `refinement.json`).
- **Objetivos de ingeniería (no garantía):** diferencia de potencia entre mallas finas <1 %, fase angular <3° (referencia provisional), balances y periodicidad dentro de tolerancias justificadas (`docs/investigacion/10-numerica.md`).
- **Regresión 1.7 documentada:** `scripts/verify.ps1` completo con código 0 (Dino2.Tests 62/62, FourStroke 25/25, Reactive 24/24, Studies 7/7, 2T/multicilíndrico, Desktop 51/51, CLI Otto/4T/2T) en `evidence/dino2-1.7-entrainment/REGRESION.md` y `verify-C1-C2-full.log`; etapa 16 r3 `STAGE16_REGRESSION=PASS` (Core 34/34, Desktop 24/24) en `evidence/stage16-final-r3/`.
- Límite explícito: la convergencia observada es de resolubilidad numérica; una diferencia pequeña sigue requiriendo evidencia de resolubilidad y no implica exactitud física (`docs/referencia-cientifica.md`).

## 6. Límites de dominio

- **Propiedades:** intervalo 200–6000 K sin extrapolación silenciosa; picos >3000 K requieren cautela y se muestran sin interpretarse como admisibles (`docs/modelo-4t.md`).
- **4T pseudoaire:** 500–10000 RPM, ≤100 puntos por barrido; la combustión debe quedar íntegramente entre cierre de admisión y apertura de escape; no predice química, llama, detonación, disociación, ondas en tuberías, fugas, elasticidad, accionamiento de válvulas, emisiones ni límites mecánicos (`docs/modelo-4t.md`).
- **2T:** láminas cuasiestáticas (sin masa/amortiguamiento de pétalo, sin flutter ni flujo inverso de cierre), cárter adiabático, barrido que reduce la estratificación a dos inventarios; el barrido ampliado se verificó para un ejemplo de 125 cm³ a 20 regímenes entre 500 y 10000 RPM (`docs/modelo-2t.md`, `docs/referencia-cientifica.md` §límites).
- **Combustión:** Wiebe prescribe fase y conversión (no predice propagación de llama, autoencendido, picado, fallo de encendido ni efectos de aceite/mezclas comerciales); iso-octano no demuestra comportamiento de gasolina comercial ni RON95; oxidación parcial acotada φ≤25/17≈1,47 (`docs/modelo-2t.md`, `docs/investigacion/07-combustion.md`).
- **Entrainment 1.7:** requiere iso-octano, especies congeladas, motor atmosférico **sin conductos ni oxidación parcial** (`ModelOptions.cs`); la correlación laminar 1977 tiene dominio propio y se rechaza fuera de rango (MATRIZ E06); el punto 2T representativo alcanza el límite de 750 K y se rechaza (MATRIZ E08); la sobrealimentación con entrainment tiene dominio no verificado (MATRIZ E11).
- **Multicilindro:** alcance cinemático (en línea, V, bóxer), no estructural; colector avanzado por cilindro solo monocilíndrico (`INVENTARIO-FUNCIONAL.md`).
- **Acústica/boca:** Eindhoven restringido a ka≤0,25 (`capacidad.csv`).
- **Fricción/térmica:** Hohenberg y Chen–Flynn son cierres empíricos transferidos de otros motores; los coeficientes de FMEP deben reemplazarse por datos del motor objetivo antes de confiar en la potencia al cigüeñal (`docs/modelo-4t.md`).

## 7. Incertidumbre declarada

Presupuesto conservado en `evidence/experimental-validation-13/incertidumbre.csv` (extracto relevante):

- TCC-III: muestreo 0,5°; desviaciones intertanda de pico hasta 3,4 kPa y fase hasta 0,2° (Tabla A2 a 800 rpm); σ de pico intraensayo 16 kPa; caudal 3,50 g/s con σ 0,02 g/s.
- X30: ±0,2 kW de lectura de figura y ±0,4 kW conservador en la resta Senior−Junior; no incluye error de banco; par y trabajo derivados correlacionados de la misma potencia.
- Greeves: precisión de transductores ~±3 % de escala completa (no de la lectura).
- Cd y frontera térmica TCC-III: escenarios sin probabilidad (adiabático; pared externa; Cd conjunto 0,60/0,80).
- La dispersión entre barridos del diagnóstico X30 es **sensibilidad del modelo**, no incertidumbre experimental ni intervalo probabilístico (`x30-root-cause/INFORME.md`).
- Incertidumbres de transferencia: unidad de QCF dimensionalmente inconsistente en la fuente de Chen–Flynn (interpretada según la ecuación); Hohenberg es correlación transferida (`docs/modelo-4t.md`).

Regla del protocolo: el error experimental no se infiere del residual numérico; las tolerancias del solver no son incertidumbres experimentales (`docs/validacion-experimental.md`, `docs/modelo-4t.md`).

## 8. Bloqueos y casos no aceptados (explícitos)

| Bloqueo | Causa documentada | Referencia |
|---|---|---|
| Banco de entrainment cuasidemensional | Desacoplado; el solver lo rechaza para simulación normal | `README.md`, `INVENTARIO-FUNCIONAL.md` |
| Entrainment 2T representativo | Corridas con cierre alternativo alcanzan 750 K y se rechazan; referencia incompleta | `DICTAMEN-FINAL.md`, MATRIZ E08 |
| Entrainment multicilindro (C3) y Desktop/persistencia (C4) | Dependen de un punto 2T aceptado y refinamientos adicionales; no iniciados | `DICTAMEN-FINAL.md`, MATRIZ E10/E13 |
| TCC-III fired | Deep Blue HTTP 403; combustible metano/propano fuera del modelo | `docs/validacion-experimental.md` |
| Puntos históricos 4T/2T de entrainment | Combustión incompleta; CA50/CA90 permanecen NA; no se fuerza combustión completa | `DICTAMEN-FINAL.md` |
| Covarianza nodal Cd | Intento de marginalización rompió la recuperación ports-v4 (J=9,21e15); retirado | `docs/etapa16-r3-matriz-pendientes.md` |
| Operadores L/T/A/J/C/F integrados al solver | Parcial por canal; falta aceptación de observadores experimentales | `docs/etapa16-r3-matriz-pendientes.md` §estado por operador |
| Validación experimental de motores | Sin dataset crudo reproducible e independiente | `evidence/dino2-1.7-entrainment/VALIDACION-EXPERIMENTAL.md` (NOT VALIDATED) |

## 9. Huecos y tareas concretas que alimentan el plan reproducible

1. **SCI-02 (X30):** sesión independiente con geometría del escape medida, presión angular de cilindro y escape, indicador de atrapamiento/composición; congelar predicciones candidatas antes de abrirla. El contraste Fig. 10 actual es diagnóstico (sesgo −6,5 kW referencia; −3,8/−1,3 kW con transferencias 1D/jet; errores de signo y forma locales 8500–11500 y 13000–14500 rpm).
2. **SCI-03 (TCC-III):** registrar el bloqueo 403 y evaluar alternativas públicas; no asignar iso-octano a mediciones de metano/propano; el motored solo contrasta bombeo/pseudoaire (pico sobreestimado, `capacidad.csv` filas 9–10).
3. **SCI-04 (Blair/entrainment/detonación):** distinguir bancos Blair (referencia) de validación de motor; documentar banco de entrainment bloqueado y indicador de detonación como diagnóstico; identificar parámetros de turbulencia/kernel con evidencia antes de motor (MATRIZ E07).
4. **Entrainment:** completar propagación en traza de motor y refinamiento (E02), extender balances a 2T y cuantificar entropía de mezcla (E03), aceptar un punto 2T dentro de dominio sin alterar distribución (E08), refinar el cierre representativo 4T y contrastar con datos independientes (E09).
5. **Identificabilidad antes de calibrar:** separar intensidad turbulenta, escala, kernel, bujía, avance y pérdida térmica (`VALIDACION-EXPERIMENTAL.md`); seguir el protocolo de particiones congeladas de `docs/validacion-experimental.md`.
6. **Software pendiente que afecta a la ciencia:** continuación del optimizador (INT-02), covarianza nodal Cd (INT-03), aceptación de operadores L/T/A/J/C/F y smoke Desktop (INT-04); README desactualizado 1.3→1.7.0 (DEL-02).
7. **Datos 2T faltantes:** alzadas dinámicas y caída de presión, áreas/Cd por sentido, geometría de transfers y banco sin reproducir (filas 6–8, 13, 19 de `capacidad.csv`); casos Cartwright/QUB-SP/QUB400 tienen fichas preparadas pero no digitalización completa (`docs/investigacion/11-validacion.md`).

## 10. Referencias verificadas en esta sesión (solo árbol de trabajo)

- Git: rama `autonomous/work/sci-01`, HEAD `8149381` (revisión SCI-01), base `be1a07b`; árbol limpio; commits `1953e1b`, `2c92779`, `f1aeede`, `5b9cd29`, `be1a07b` (entrainment 1.7) revisados con `git show --stat`; `git diff --stat 945c7ff HEAD` confirma que desde `945c7ff` solo se tocaron `docs/autonomy/reports/*` y `tools/autonomy/*` (corrección 2026-12-20).
- Código: `src/Dino2.Core/Combustion/` (4 archivos), `src/Dino2.Core/TwoStroke/` (40 archivos), `src/Dino2.Core/Thermochemistry/` (11 archivos), `src/Dino2.Core/Supercharging/` (9 archivos), `src/Dino2.Core/Thermochemistry/ModelOptions.cs` (opt-in entrainment, identificadores).
- Documentos: `docs/modelo-2t.md`, `docs/modelo-4t.md`, `docs/referencia-cientifica.md`, `docs/validacion-experimental.md`, `docs/datos-experimentales-2t.md`, `docs/biblioteca-validacion.md`, `docs/consolidacion-etapa16-main.md`, `docs/etapa16-r3-matriz-pendientes.md`, `docs/investigacion/07-combustion.md`, `10-numerica.md`, `11-validacion.md`, `fuentes.md`.
- Evidencia: `evidence/experimental-validation-13/` (capacidad.csv, calidad.csv, incertidumbre.csv, REPRODUCIR.md, x30-root-cause/INFORME.md), `evidence/real-engines/` (REPRODUCIR.md, ledger.csv), `evidence/dino2-1.7-entrainment/` (DICTAMEN-FINAL.md, MATRIZ-LIMITACIONES.csv, VALIDACION-EXPERIMENTAL.md, REGRESION.md), `evidence/stage16-final-r3/README.md`, `evidence/dino2-1.3-final-consolidation/INVENTARIO-FUNCIONAL.md`, `README.md`.
- Bibliografía citada por el repositorio (fuente primaria, con localizador en `docs/investigacion/fuentes.md`): Blair 1990 (SAE R-104, ISBN 1-56091-008-9), Blair 1996 (SAE R-161, ISBN 1-56091-685-0), Ortenzi y Bossaglia 2023 (DOI 10.3390/en16134947), Metghalchi y Keck 1982 (DOI 10.1016/0010-2180(82)90127-4), Hohenberg (SAE 790825), TCC-III (DOI 10.7302/Z2H41PCD), NASA TM-4513/Cantera 3.2.0 (propiedades), Krieger et al. (SAE 690135), Benson 1977, Sher y Harari 1991, Fleck et al. (SAE 972738, 2004-01-3561), Jones 1978, Vacas, Foudray y Ghandhi (SAE 2003-32-0081), Booy (WSC 1969). Los PDF completos de Blair existen en `docs/investigacion/pdf/` y **no** deben incluirse en commits sin revisar autorización y licencia (`docs/investigacion/fuentes.md`).

## 11. Declaraciones de cierre

- No se declara validado ningún caso: todos los motores conservan `NOT VALIDATED`/`RESTRICTED` y la campaña etapa 3 `0 VALIDATED` permanece vigente.
- El escalón alcanzado por el entrainment 1.7 es **implementación + verificación numérica parcial** (4T mono y punto sintético representativo; 2T no aceptado), no validación experimental.
- Los bancos Blair y los casos proxy son referencia/contraste de modelo; reproducir un ajuste publicado no valida Dino2.
- Este inventario es la base de SCI-05 (plan científico reproducible); las tareas SCI-02/03/04 profundizan X30, TCC-III y Blair/entrainment sin calibrar arbitrariamente a un único resultado.