# Etapa final 2 de 5 — Consolidación física de Dino2 (2T)

Fecha: 2026-12-14. Rama: `research/2t-scavenging-physical-model`, base HEAD `7d88aa5`.
Alcance: selección y congelación de formulaciones con la evidencia existente.
Sin modificación del solver productivo, sin CFD nuevo, sin simulaciones nuevas,
sin reabrir la etapa 1. En el momento del análisis coexistían cambios ajenos sin
commitear (`tests/Dino2.TwoStroke.Tests/Program.cs`, `evidence/final-stage-01-numerical-closure/`
sin trackear, regresión de la etapa 1 en curso); ninguno se incluye en esta entrega.

## 0. Dictamen en una página

**APTO CONDICIONADO para pasar a validación experimental (etapa 3), con selección
congelada.** La arquitectura física predeterminada queda:

1. **Barrido:** zonas desplazamiento/mezcla de Blair 1990 incremental
   (Prog. 3.2) acopladas termodinámicamente, SR como estado, bypass realizado
   contra el outflow concurrente, extracción **protegida** por defecto.
   Perfil: el medido del cilindro (`CustomBlairProfile`, evidencia `Measured`)
   cuando exista; en su ausencia, **`Scre` como prior genérico declarado**
   (no como predicción del motor objetivo).
2. **Combustión:** Wiebe prescrita **explícita** (`a`, `m`, SOC, duración,
   `Cburn`), sin renormalización oculta; validada contra `p(θ)`, nunca contra
   potencia. Sin escalado Metghalchi–Keck en 2T.
3. **Térmica:** Hohenberg con reparto por volumen zonal y signo firmado
   (`SplitByZoneVolume`); Annand queda experimental.
4. **Fricción:** Blair 1996 motocicleta (`105·S·N`) como prior en configuraciones
   nuevas, con banda ±50 %; `LegacyCoefficients` se conserva para reproducibilidad
   y como portador de una FMEP medida.
5. **Cd:** mapa medido con contrato compatible y política `Throw` cuando exista
   (Cda solo para escape); Cd escalar `Estimated` con banda en caso contrario.
   Nunca copiar Cda en un mapa ports-v4 ni al revés.
6. **Admisión:** lámina estática por defecto; dinámica modal y disco rotativo,
   alternativas según el motor real, con etiqueta experimental donde aplique.

La condición (heredada de la etapa 1, `APTO CONDICIONADO`): la sensibilidad
espacial malla/CFL no está cerrada (48→96: potencia +2,23 %). Toda predicción
debe declarar malla, perfil y bandas; ninguna potencia absoluta se declara
validada. Detalle: `MODELOS-PREDETERMINADOS.md`, `MATRIZ-MODELOS.csv`, `DICTAMEN.md`.

## 1. Método y corte de evidencia

Se revisaron, sin repetir investigación bibliográfica: `docs/investigacion/`
(05 barrido, 07 combustión, 08 térmica, 09 fricción, 04 Cd, 06 admisión),
`evidence/final-stage-01-numerical-closure/` (INFORME/DICTAMEN/CONVERGENCIA),
`2t-predictive-solver-development`, `2t-independent-transfer-multicylinder-development`,
`2t-integrated-scientific-audit`, `2t-advanced-predictive-research`,
`2t-geometry-scavenging-predictive-research`, `2t-cfd-verification-characterization`,
`2t-openfoam-scavenging-characterization`, `2t-scavenging-physical-model`,
`2t-physical-domain-discharge-development`, `x30-friction-scavenging`,
`experimental-validation-13` y el catálogo de `E:\V4-2T-viabilidad\biblioteca-validacion`.
La distinción «disponible / predeterminado / experimental» se verificó en el
código actual (`src/Dino2.Core/TwoStroke/`), no en planes previos: campo ausente
en JSON = comportamiento histórico, no el modelo de investigación más reciente.

Hallazgo de estado que condiciona todo lo demás: **el predeterminado actual en
plantillas es el histórico** (`examples/2t-125cc.json`: sin `blair1990Scavenging`,
sin `scavenging`, `freshExtractionRatio=1`, `wiebeExponent=2` sin `wiebe`,
fricción legacy). Los modelos de investigación existen y están verificados por
bancos, pero hay que activarlos. La consolidación consiste en fijar esa activación
para configuraciones nuevas sin reinterpretar archivos congelados (ver `PLAN-CODEX.md`).

## 2. Barrido — selección

Mecanismos implementados y verificados: histórico homogéneo (sin zonas),
histórico jet–bulk (`JetMixingTimeS` + `ExhaustJetAccess`, `TwoStrokeScavenging.cs:87`),
Blair 1990 incremental con perfiles `Scre`/`Yamaha6`
(`Blair1990Scavenging.cs:19`) y `Yamaha14` derivado (`TwoStrokeBlairProfile.cs:30`),
perfil personalizado incremental o curva SEv tabulada (`TwoStrokeBlairProfile.cs:88`
`Route`), y Blair 1996 solo como constantes de banco (`Blair1996Scavenging.cs`),
**no integrado** como solver. La vía multicilíndrica y por runners independientes
está verificada por paquetes `TransferJet` por cara (banco
`--blair-multicylinder-*`, permeable al orden de runners).

Evidencia decisiva (Cartwright 11 740 rpm, `2t-predictive-solver-development/cartwright.csv`):

| Variante | D (kW) | C (kW) | Fresco atrapado D (mg) |
|---|---:|---:|---:|
| Histórico | 13,04 | 13,04 | 67,0 |
| Blair90 SCRE protegido (predeterminado elegido) | 29,24 | 31,59 | 139,2 |
| SCRE + extracción por volumen | 13,16 | 13,15 | 67,5 |
| SCRE + Yamaha14 derivado | 29,18 | fuera de dominio (SR>1,8) | 138,9 |

Medido ≈26 kW, atrapado implícito ≈115 mg, TE≈0,68±0,03 (denominador ambiguo;
compatible con TE_metered=0,723 y TE por entrega=0,699, no con la TE exportada
histórica 0,558 que doble-cuenta el retorno de escape). En X30, SCRE sube la
magnitud (Senior hist. −40 % → SCRE −20 % en pico) pero desplaza el máximo
+500…+2500 rpm: mejora de estructura, no de forma. Conclusión: la estructura de
zonas es el avance físico; el perfil ajeno no es predicción.

**Extracción.** La protección total es estructural en el rig isobárico de Blair
(outflow≡inflow) y en el motor es una cota superior (auditoría F1: +7,3 % de
atrapado frente a ponderación por volumen sobre trazas congeladas). Pero la
extracción por volumen **implementada y acoplada** colapsa el resultado a
histórico (13,16 kW) — la réplica de un paso sobre trazas no predice el motor
acoplado. El CFD (§4) apoya participación parcial del núcleo puro, no nula ni
total. Decisión congelada: **protegida por defecto** (omitir `BlairExtraction`),
con la obligación de reportar la cota por volumen como sensibilidad en
validación. `JetReach` (Hill–Ouellette cercano/lejano acotado por
`min(Lj, Lpath)`, proyección `cos(ángulo)`, `TwoStrokeConfiguration.cs:363`)
queda **experimental**: exige geometría de chorro por runner que Cartwright y
X30 no publican, la guarda multicara permanece, y el modelo dinámico completo
(modelo C de la investigación geométrica, RMSE SEv 0,070 frente a 0,032 del
prior categórico) no está implementado ni debe implementarse en esta etapa.

**Perfil predeterminado.** Entre los implementados, `Scre` es el único
publicado B90 completo y el más próximo a la media de las 10 familias de Blair
1996 (SEv(SR=1)=0,757 frente a media 0,743, sd 0,033). Se congela como *prior
genérico etiquetado*, nunca como caracterización del motor simulado.
`Yamaha6`: alternativo para cilindros de esa familia. `Yamaha14`: derivado
ajustado a B96 (SRM=0,927, SCPD=0,116 en código; 0,945/0,114 en la auditoría
independiente — banda de rejilla ±0,02), alternativo/experimental, dominio
SR≤1,8 que Cartwright-C viola en el transitorio. Curvas tabuladas: la
realización conservativa (bypass = 1−pendiente, desplazamiento protegido)
reproduce el banco de igual volumen; su clase de evidencia viaja en
`ScavengingEvidence` (`Measured` predeterminado, `Derived` alternativo,
`Cfd` experimental hasta contraste con rig).

Qué puede estimarse de la geometría: solo un prior categórico (arquitectura y
n.º de puertos explican poco; la geometría fina —ángulos, focos, áreas— no está
publicada para ninguna familia B96). Qué exige medición: SEv(SR) del cilindro
objetivo (rig de trazador/O₂ o CFD validado contra él). Limitación a documentar
en todo uso: SR a presión instantánea coincide con la definición ambiente solo
cuando la entrega promedia ~1 atm (Cartwright ±2°); con entrega a presión muy
distinta, divergen.

## 3. CFD — uso cerrado (línea cerrada, sin casos nuevos)

Resultados existentes: CFD propio v2 verificado (advección orden ~1, difusión
~2, Poiseuille ~2; slice SE(SR≈1)=0,738 sin inclinación frente a 0,615 con
α=20°, inventario puro 57 %→35 %) y OpenFOAM 3D sintético
(`buoyantBoussinesqPimpleFoam`, β=0, pistón fijo, Rb=0,07 m, H=0,11 m):

| α_h | SEv(SR=1) | Pureza de salida (SR=1) | SEv(SR=1,2) |
|---:|---:|---:|---:|
| 90° (vertical, med) | 0,705 | 0,632 | 0,763 |
| 70° (med) | 0,696 | 0,413 | 0,778 |
| 50° (med) | 0,669 | 0,481 | 0,754 |

Incertidumbre de malla gruesa→media: ΔSEv≤0,026 (se declara ±0,03); dominio
exportado SR≤1,199. Trasladable de forma consistente al solver reducido:
(a) la curva SEv(SR) **de esa geometría sintética** como perfil `Cfd`
(dominio, pendientes [0,1] validadas por el importador); (b) el mecanismo
«inclinar hacia el escape baja la pureza a SEv casi constante» (−35 % a SR=1
de 90°→70°), que respalda cualitativamente el término de orientación de
`JetReach` y el cortocircuito dependiente de orientación; (c) la participación
parcial del núcleo en la salida (28 % del saliente con edad<1 en el slice),
que respalda `w_d ∝ V_puro + κ·V_mezcla` con κ<1 como hipótesis.

No trasladable: ningún valor absoluto a un motor real (rig incompresible,
pistón fijo, sin combustión, sin validación experimental — no existe caso
público con geometría completa y observable de barrido); el «óptimo» vertical
de esta geometría; el valor de κ (no identificado: falta el run A-only y un
rig); el régimen de llegada libre (el confinamiento invalida Lj más allá de
Lpath). La caracterización CFD **no** es requisito para simular: es una vía
de perfil `Cfd` experimental entre otras.

## 4. Combustión — selección

Ruta histórica: `HeatRelease.Fraction` con A=6,908 fijo y normalización a 1
(`src/Dino2.Core/FourStroke/Physics.cs:107`), `m` configurable. Traducción
infiel a Blair documentada: con duración 41° y mismo SOC, el CA50 de Dino
llega ~2,4° antes (0,464 vs 0,405 de la duración) y aplicar `BurnFraction=0,85`
sobre la ley ya normalizada duplica el `Cburn`. La ruta explícita ya existe:
`TwoStrokeWiebe(A, Normalize)` (`TwoStrokeConfiguration.cs:263`), con
`EffectiveBurnFraction` que reproduce `Cburn·(1−exp(−a·z^(m+1)))` sin renormar
cuando `Normalize=false` (`TwoStrokeSimulator.cs:779`).

Evidencia: en Cartwright D, la ley de Blair (a=5,25, m=1,25, Cburn=0,85,
41° desde −6,2° ATDC) desplaza CA50 8,55°→10,42°, baja el pico 110,8→99,9 bar
y apenas mueve potencia (29,24→28,49 kW) ni el RMSE de expansión (9,01→8,99).
La potencia es casi ciega a fase/duración (≤2 %); la presión no (5–13 %).
Por tanto: **predeterminado = Wiebe prescrita explícita con los cinco
parámetros declarados por motor**; sin ellos no hay valor predictivo, solo
banda. La ley histórica queda como alternativa legacy reproducible.
El escalado Metghalchi–Keck no se traslada a 2T: el estado al SOC de
Cartwright (~895 K, 45,5 bar, residuo 0,057) sale del dominio práctico del
fit (350–700 K, φ=1 frente a mezcla rica 2T) y la turbulencia 2T no es la
del escalado 4T. Oxidación parcial acotada φ≤25/17 (derivada del reparto
CO-primero, no arbitraria) y equilibrio UV opcional se conservan; sin modelo
de detonación (pmax/gradiente no son índice de knock). CA10/50/90 se refieren
a lo efectivamente quemado.

## 5. Transferencia térmica — selección y anomalía C/D con Annand

Hohenberg (`LossModels.HeatTransferCoefficient`, `Physics.cs:125`) reproduce
el Q del solver sobre traza (41,2 J frente a 43,8 J archivados, Δ≈6 % por
áreas/T_pared) y el reparto zonal ya implementado corrige el sesgo F4
(evaluar a T media ponderada por volumen, ΔT firmado por zona, la carga fría
puede ganar calor; efecto en potencia ≤~2 % pero de signo conocido).
**Predeterminado: Hohenberg × multiplicador declarado, con
`SplitByZoneVolume=true` cuando hay zonas.** Zonal quemado/no-quemado: no
justificado sin `p(θ)` que lo discrimine.

Annand: en D se comporta como esperado (Q 74,4 J frente a 43,4 J zonal,
atrapado 143,5 mg, 28,53 kW); en C colapsa (16,68 kW, atrapado 86,3 mg,
SR 1,77→1,19, pico 62,8 bar) **con Q total prácticamente igual al zonal**
(45,6 frente a 45,9 J). El refinamiento temporal a 0,25° reproduce el
colapso (16,69 kW), luego no es error de paso: es retroalimentación acoplada
entre el estado térmico durante el barrido y el mapa Cda del escape que
distingue C de D (densidad/presión durante la entrega → SR y delivery).
La evidencia no aísla un único mecanismo y prohíbe elegir Annand o Hohenberg
por este caso. Además la implementación Annand omite radiación y usa
propiedades de aire aproximadas. **Clasificación: experimental, solo como
banda de incertidumbre, nunca por defecto ni calibrado contra potencia.**
C–D queda como caso de contraste reservado en la etapa 3 (§8).

## 6. Fricción — selección

`LossModels.FrictionMep` legacy (constante + término en pmax + lineal +
cuadrático en velocidad media) es el predeterminado en código
(`TwoStrokeConfiguration.cs:430`, enum 0). Blair 1996 motocicleta:
FMEP=105·S·N ≡ 3150 Pa/(m/s) (industrial pequeño: 150·S·N; diésel automóvil:
34400+175·S·N — familia equivocada para un 2T de competición). Evidencia:
Blair reduce el error Senior a 11 500 rpm (17,83→20,72 kW frente a 21,35)
pero lo empeora a 12 500/13 500 y no explica el Junior (−34 %): mejora un
punto, no la forma. La fricción (7,8 J/ciclo en Cartwright) no explica el
exceso SCRE (+3,2 kW) ni compensa errores de barrido/combustión.
**Decisión: Blair1996 como prior en configuraciones nuevas** (familia
declarada: SI motocicleta/kart con rodamientos), banda ±50 %, trabajo
indicado (con bombeo ya incluido) separado del trabajo al eje;
`LegacyCoefficients` se conserva (a) para reproducibilidad de archivos
congelados y (b) como portador de una FMEP medida (motored). Sin reparto por
componentes: no hay cargas, lubricante ni geometría para sostenerlo.
Limitación: el ejemplo de Cartwright en Blair cita la correlación de moto
pese a clasificar el motor como racing; la discrepancia queda documentada,
no resuelta.

## 7. Lumbreras, Cd y admisión — selección

**Cd.** Tres contratos incompatibles entre sí, todos implementados:
(1) Cd escalar histórico (área geométrica × Cd, por sentido solo vía mapa);
(2) `DischargeMap` 2T-0D / ports-v4-equivalent-capacity (referencia y estados
declarados en metadatos; el código rechaza convenciones incompatibles);
(3) `BlairCdaMap` A2.3 (área efectiva iterada, familia Cda(P) por k, **solo
escape** — no hay mapas publicados de transfers ni láminas y no se inventan).
Copiar Cda en (2) introduciría hasta −43 % (Cdis implícito a P=3, k=0,127);
el banco GPB verifica el mapa Cda a ~2 % medio. Fuera del casco medido:
política `Throw` predeterminada (`BlairCdaMap.cs:11`); el plateau es opt-in
señalizado (`MapOutOfDomainSamples`) y en Cartwright D cubre el 76–79 % de
las muestras — eso es extrapolación contada, no validación (±10 % en Cd →
−5,3/+4,1 % en potencia).

Reglas congeladas: geometría completa + medición → mapa con contrato
declarado y `Throw`; solo dimensiones principales → Cd escalar por puerto y
sentido etiquetado `Estimated` (bandas orientativas: arista viva 0,6–0,75,
radio generoso 0,85–0,95, lumbrera con puente 0,55–0,85) con sensibilidad
obligatoria. `CdPolicy=Certified` distingue el uso predictivo del exploratorio.

**Admisión y gas.** Lámina estática (cuasiestática) predeterminada por
simplicidad; lámina dinámica modal de primer modo implementada
(área modal derivada, contacto inelástico contabilizado) pero **experimental**:
período-2 acoplado sensible a parámetros no publicados (longitud de tracto,
amortiguamiento), sin segundo modo ni presión distribuida, sin lift medido.
Disco rotativo: área geométrica angular exacta × Cd fwd/rev escalares —
alternativo cuando el motor es de disco, experimental como predicción
(sin deformación, juego axial ni mapas). No existe subsistema de admisión
por pistón en `TwoStrokeConfiguration`: motores así (Greeves) quedan como
proxy declarado. Conductos independientes y multicilíndrico/blair por
cilindro están verificados por bancos; la fricción no estacionaria de
conducto no está modelada (afecta fase más que amplitud). Boca exterior:
`PressureReservoir` predeterminado (sin impedancia real de boca);
radiativa lineal (small-signal) y radial cuasi-1D, experimentales opt-in;
`UnspecifiedLegacy` ya se etiqueta «LEGACY / NO PREDICTIVO».

## 8. Configuración numérica, capacidad predictiva y validación

La etapa 1 (APTO CONDICIONADO) fija: 12/24/48/96 celdas/runner =
2.648/2.756/2.874/2.938 W en ~34/111/418/1.885 s (caso sintético SCRE 4000 rpm);
48→96: potencia +2,23 %, masa +1,53 %, pico +1,04 %; el paso temporal a malla
fija mueve <0,03 %; la sensibilidad dominante es la resolución de los
runners/acoplamiento por cara, no la temporal. Presets adoptados en
`CONFIGURACION-NUMERICA.md`: exploración 12, habitual 24, precisión 48
(subconjunto de puntos), 96 solo contraste puntual. El detalle y los criterios
de reporte están en ese documento; no se reabre la convergencia.

Capacidad predictiva (detalle en `CAPACIDAD-PREDICTIVA.md`): comparaciones
relativas y tendencias (escape, régimen, geometría declarada) son el uso
sólido; potencia absoluta solo con perfil medido + Cd medido + `p(θ)`.
Dominan la incertidumbre, en este orden: perfil/extracción de barrido, Cd/Cda
(plateau), malla de runners, fase de combustión (sobre `p(θ)`), correlación
térmica, fricción. Nunca se calibra contra potencia sola: existen manifolds
iso-potencia físicamente distintos (11/240 casos a ±1 % en potencia con pmax
desviado >5 %).

Validación experimental (`PLAN-VALIDACION.md`): Cartwright-D y X30 Senior
como referencia/calibración ya vista (no ciega); Cartwright-C, X30 Junior
(diferencial Senior−Junior), Greeves Mk II/III y la presión TCC-III
(subsistema 4T de arrastre, fuera de la entrada) como contraste reservado;
LJ465Q solo como proxy multicilíndrico parcial. Sin ajuste sobre reservados.

## 9. Plan de implementación para Codex

Lista cerrada y mínima en `PLAN-CODEX.md` (10 partidas): activar en
*plantillas nuevas* el predeterminado congelado (§0) sin reinterpretar
archivos existentes, exportar las cuatro TE y la sensibilidad de extracción,
etiquetar Wiebe histórica y límites de dominio, presets numéricos con nombre,
y congelar entradas de la etapa 3. Sin reescritura, sin modelo Lj nuevo,
sin tocar 4T/Desktop/CFD. Esta etapa no modificó el solver.

## 10. Fuentes y trazabilidad

- Investigación: `docs/investigacion/{04,05,06,07,08,09,10,11}.md`, `fuentes.md`.
- Barrido/predictivo: `evidence/2t-predictive-solver-development/{INFORME,CONTRATO-CFD}.md`
  y `cartwright{,-angular}.csv`, `x30.csv`, `annand-paso-025.csv`;
  `evidence/2t-integrated-scientific-audit/INFORME.md` (F1–F12);
  `evidence/2t-advanced-predictive-research/0{1,2,3,4,5,7}-*.md`;
  `evidence/2t-geometry-scavenging-predictive-research/` (modelos A–D, base de datos).
- CFD cerrado: `evidence/2t-cfd-verification-characterization/INFORME.md`,
  `evidence/2t-openfoam-scavenging-characterization/INFORME.md`.
- Arquitectura verificada: `evidence/2t-independent-transfer-multicylinder-development/INFORME.md`.
- Cd/dominio: `evidence/2t-physical-domain-discharge-development/INFORME.md`.
- Fricción X30: `evidence/x30-friction-scavenging/INFORME.md`;
  barrido focalizado: `evidence/2t-scavenging-physical-model/INFORME.md`.
- Númerica: `evidence/final-stage-01-numerical-closure/{INFORME,DICTAMEN,CONVERGENCIA}.md/csv`.
- Casos: `evidence/experimental-validation-13/{casos,protocolo,continuacion-focalizada}.md`,
  `greeves/fuente.md`, `tcc-iii/fuente.md`;
  `E:\V4-2T-viabilidad\biblioteca-validacion\catalogo.csv` (BENCH-2T-010, BENCH-4T-006).
- Código verificado: `src/Dino2.Core/TwoStroke/{TwoStrokeConfiguration,TwoStrokeSimulator,TwoStrokeScavenging,TwoStrokeBlairProfile,Blair1990Scavenging,Blair1996Scavenging}.cs`,
  `src/Dino2.Core/FourStroke/Physics.cs`, `src/Dino2.Core/GasDynamics/BlairCdaMap.cs`.
