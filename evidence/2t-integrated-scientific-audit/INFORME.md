# Auditoría científica integral — barrido termodinámico Blair 1990 integrado

Objeto: la integración experimental de Codex (`blair1990Scavenging=Scre|Yamaha6`)
sobre `236ed84`. Alcance: formulación vs Blair 1990/1996, balances y acoplamiento,
armonización de indicadores, convergencia, contraste experimental y generalización.
No se modificó el solver. Todos los runs de esta auditoría se reprodujeron desde
las configuraciones congeladas (`run_audit.py`, 38 runs, `audit-results.csv`).

## 0. Estado de la implementación auditada (bloqueante de proceso)

La integración de Codex **no está registrada en Git**: HEAD sigue en `236ed84` y
los cambios viven solo en el working tree (9 ficheros modificados, +172/−37, más
`evidence/blair1990-engine-integration/` sin trackear). La auditoría se congeló
contra ese estado: `codex-integration-snapshot.patch` + `codex-working-tree-sha256.txt`
en esta carpeta. Ninguna conclusión es reproducible desde Git hasta que la
integración se commitee como unidad separada. **Severidad: Alta (proceso).**

## 1. Qué se implementó realmente (mapa de mecanismos)

| Mecanismo | Fuente | Estado |
|---|---|---|
| Reparto Y/S por incremento con SR acumulativo de entrada positiva | Blair 1990 Prog. 3.2 (`Blair1990Scavenging.PlanIncrement`) | Fiel (Y/S evaluados en SR de etapa en Heun/RK4, segundo orden) |
| Inventarios extensivos desplazamiento/mezcla como subconjunto/complemento del estado total, presión común (`ScavengingZones.CloseRates`) | Adaptación Dino (banco 15C) | Conservativo por construcción; mezcla = complemento exacto |
| SR como estado ODE: `ṁ·R_kT_k/(p_c·V_d)`, fijo en reversión | Adaptación Dino (banco B90M: volumen equivalente a presión corriente) | Ver §3.3: coincide con SR ambiente en Cartwright a ±2° |
| Bypass realizado contra el flujo de escape concurrente (iteración de donante) | Adaptación Dino (el libro fuerza exhaust=inflow) | Acotado y convergentemente resuelto; ver F5 |
| Escape saliente y transfer inverso solo desde mezcla | Estructura Blair (rig isobárico) extrapolada a flujo variable | **F1: protección total, +7,3 % de atrapado vs ponderación por volumen** |
| Calor de pared 100 % a mezcla, evaluado con T_mezcla | Adaptación Dino | F4: efecto pequeño pero sistemático (~1–2 %) |
| Fusión de zonas al encendido (limpieza del subconjunto, SR→0) | Adaptación Dino | Conservativa exacta (el total no cambia) |

El modelo de Blair 1996 (pureza de salida desde la curva SEv–SRv vía K0/K1/K2,
§3.3.2–3.3.4) **no** es lo integrado: lo integrado es la estructura de zonas de
Blair 1990 (Prog. 3.2) extendida a termodinámica real. Son dos vías distintas y
correctamente no mezcladas en el código.

## 2. Verificación numérica (independiente de las pruebas de Codex)

- **Reproducción exacta** de los 15 puntos publicados (Cartwright 6 + X30 9) a
  paso 0,5°/0,65°: potencias idénticas a 0,01 kW.
- **Convergencia espacial** (3 niveles: escape 32/64/128 + admisión 8/16/32):
  D-SCRE 29,27 / 29,24 / 29,21 kW (dispersión 0,2 %); D-histórico +2,0 % en L1
  y 0,2 % L2→L3; C-SCRE dispersión ≤1 %. Indicadores y pico de presión
  convergen parejamente (peak 54,3→54,3 bar histórico; 109,7→111,2 SCRE).
- **Convergencia temporal**: D-SCRE paso 0,5°/0,25°/0,1° = 29,24/29,26/29,27 kW
  (≤0,1 %). Nota: a 0,5° hay 381 pasos rechazados de ~750 (0 a 0,25°): el
  limitador de zona pelea con el predictor; no afecta al resultado (F8).
- **Balances independientes desde traza** (no los acumuladores del solver):
  ∫p·dV trapezoidal sobre la traza = 161,94 J vs `work_cylinder_j`=162,0 J
  (D-SCRE); 78,94 vs 79,0 J (histórico). Integrales de flujo neto por ciclo:
  ≤0,1 mg. Residuales de ledger del solver ≤1e-12 J / 1e-18 kg (consistencia
  interna, no validación independiente).
- **Positividad**: sin proyecciones salvo clamp de 1e-14 kg en `ZoneMass`
  (`TwoStrokeScavenging.cs:38`); los estados inválidos provocan rechazo de
  paso, no corrección silenciosa. Mezcla nunca se agota en los 38 runs
  (mínimo 26 mg, Junior@11500).

Dictamen de verificación numérica: **APTO**.

## 3. Auditoría de formulación

### 3.1 Protección de la zona de desplazamiento (F1, Alto)

`ApplyBlairScavengingRates` (`TwoStrokeScavenging.cs:87`) solo abona
desplazamiento; `signedBulkOut` (`TwoStrokeSimulator.cs:401`) solo descarga
mezcla. La zona de desplazamiento es un trinquete monótono (verificado en
traza: monótona en los 8 casos con zonas). En el rig de Blair esto es
estructural (outflow ≡ inflow por construcción, pp.138–141 del libro 1990);
en el motor, con outflow ≫ inflow (blowdown tardío, retorno de escape,
reversión de transfers), no hay mecanismo que permita participar al
desplazamiento. Contraejemplo cuantificado (`analyze_traces.py` + réplica
`analyze3.py`, mismos flujos de traza, fk=0,95):

| Regla de salida | Fresco atrapado @EVC (D-SCRE) |
|---|---|
| Protegida (actual) | 136,1 mg (réplica; motor: 139,2) |
| Proporcional a masa de zona | 129,3 mg (−5,3 %) |
| **Proporcional a volumen de zona** | **126,8 mg (−7,3 %)** |

La protección explica ~9 mg del salto histórico→SCRE (67→139 mg): es un
sesgo del ~13 % de la ganancia, no su causa principal. Formulación propuesta
(sin coeficiente arbitrario): repartir salida/reversión según las fracciones
de volumen que ya devuelve `ClosePressure` (Vjet/(Vjet+Vbulk)), que es la
extensión conservativa natural del cierre a presión común. Prueba de
aceptación: A/B en motor con la réplica como referencia (±2 mg).

### 3.2 Transferencia térmica (F4, Medio)

El calor total se evalúa con T_mezcla (Hohenberg) y se resta íntegro de la
mezcla (`TwoStrokeSimulator.cs:433`, `TwoStrokeScavenging.cs:107`). Réplica
Hohenberg sobre traza D-SCRE (ventana EVO→SOC): Q(T_mezcla)=5,5 J frente a
Q(T_media ponderada por volumen)=3,2 J: la temperatura de mezcla sobreestima
el término de barrido en ~70 % de un término pequeño (≤2,3 J ≈ 1,4 % de
W_cyl). Además el desplazamiento (T≈T_cárter<T_pared) debería *ganar* calor
por pared, no ignorarlo. Corrección: evaluar Hohenberg con la temperatura
media ponderada por volumen y repartir Q por fracción de superficie mojada
de cada zona (volumen como proxy disponible en el cierre).

### 3.3 Progreso SR (conforme, con matiz)

SR_Dino (masa a R_kT_k/p_c instantáneo) vs SR_ambiente (referencia 101325 Pa):
Cartwright D-SCRE 1,526 vs 1,533; cruce SR=0,74 a 171° vs 169°. La definición
adaptada es inocua *en este motor* porque p_c promedia ~1 atm durante la
entrega. Con el denominador §1.5 (SV+CV) sería SR=1,446. Matiz (Medio):
el corte Y(SR) depende de la ponderación por p_c en motores con entrega a
presión muy distinta de la ambiente; la vía Blair 1996 (§3.3.4, invertir
SE→SRv) sería más fiel al dato de rig. SR se reinicia en la fusión al
encendido ✓, no retrocede en reversión ✓ (como Prog. 3.2).

### 3.4 Bypass (Medio, acotado)

`requestedBypass=S·transfer` realizado contra el outflow concurrente
(bisección sobre el donante, 32 iteraciones máx.). Si outflow<requested,
`displacementIn=Y·(transfer−bypassRealizado)` supera al libro
Y(1−S)·transfer. Acotado por S≤0,17 (solo YAM6; SCRE no tiene bypass y es
el caso principal). Pico medido: 23 g/s (YAM6 D). Sin impacto en SCRE.

### 3.5 Acoplamiento y fusión (conforme)

Donantes correctos en ambos sentidos (bulk para reversión, cárter para
entrega, mezcla+fracción cárter para bypass); la fusión al encendido no
toca totales; la reacción consume de los inventarios fusionados; el trabajo
del pistón entra una sola vez (cancelación `+pV̇` en `mixingPower` y reparto
`−p·dV̇_z` en `CloseRates` suman el trabajo total, verificado por ∫p·dV
independiente). Cortocircuito: entra por transfer y sale por escape en el
mismo balance de especies — no crea carga (ledger y réplica lo confirman).

## 4. Armonización de indicadores (F2, Alto)

Blair 1990 §1.5: TE=M_tas/M_as, CE=M_tas/M_sr (M_sr=(SV+CV)·D_at), SE=M_tas/M_tr.
El TE experimental por análisis de escape (§1.6.3, método O₂ de Kee/Watson)
mide 1−O₂neto/O₂suministrado contra el aire **medido en admisión**.
Candidatos Dino para D-SCRE (Cartwright, `indicators.csv`):

| Definición | Valor | ¿Denominador? |
|---|---|---|
| TE exportada (actual) | 0,558 | entrega bruta + retorno de escape (doble conteo del retorno) |
| TE por entrega de transfers | 0,699 | entrega bruta por transfers |
| TE suministro neto a cilindro | 0,573 | entrega − retorno transfer + retorno escape |
| TE metered / análoga O₂ | 0,723 | fresco medido en admisión (=1−pérdida neta/metido, identidad por balance periódico) |
| **Medido (Fig. 5.29)** | **≈0,68 ±0,03** | método O₂ o balance de Cartwright (no inequívoco en la ficha) |

Conclusión: el 0,68 medido es compatible con TE_metered (análoga O₂) y con
TE por entrega dentro de la incertidumbre de lectura; **no** con la TE
exportada, que penaliza dos veces el mismo aire retornado. La proximidad
TE_por_entrega≈0,69≈0,68 no debe leerse como validación sin esta cadena.
DR/CE: el exportado usa suministro bruto a cilindro y referencia de
barrido; con denominador §1.5 CE_book(1.5)=0,826 (D-SCRE) vs CE medido
≈0,77. Corrección: exportar las cuatro TE y CE §1.5 junto a las actuales.

## 5. Contraste experimental y descomposición D-SCRE

| Magnitud/ciclo | Histórico D | SCRE D | Medido (lectura) |
|---|---|---|---|
| Potencia eje | 13,04 kW | 29,24 kW | ≈26,0 kW |
| Trabajo cilindro | 79,0 J | 162,0 J | ≈140 J (indicado est.) |
| Fresco atrapado | 67,0 mg | 139,2 mg | ≈115 mg (TE×suministro implícito) |
| Pico de presión | 54,3 bar @13° | 110,7 bar @13° | GPB de Blair: medido+5 bar |
| Sesgo p @50–88° (Fig. 5.33) | −15,8 bar | −7,6 bar | 0 |
| RMSE escape @100 mm (Fig. 5.32) | 0,442 | 0,342 | σ≈0,08 |
| Q pared / Q ductos | 22,8 / −2,3 J | 43,8 / −33,3 J | — |
| Liberación (congelada) | 175 J | 365 J | — |

La aparente paradoja (potencia +12 % sobre lo medido con presión en
expansión aún −7,6 bar) se resuelve por fases: el pico a 13° se dispara
(110,7 bar: atrapado +21 % sobre lo implícito) y decae demasiado rápido
(quemado Dino más rápido que el Vibe de Blair — `HeatRelease` A=6,908
normalizado frente a a=5,25, CA50 ~2° antes — más Q pared duplicado por
T_mezcla). Errores compensatorios reales: **atrapamiento alto + quemado
temprano/rápido + calor excesivo**. La mejora de potencia es ~87 % física
(estructura de zonas) y ~13 % artefacto de protección (F1), pero la
sobrestimación neta (+3,2 kW) no es atribuible a un único subsistema:
atrapado +24 mg (≈+5 kW a eficiencia constante) compensado en presión por
quemado/calor. El RMSE de escape mejora (0,44→0,34) sin alcanzar σ=0,08:
las ondas siguen imperfectas y el plateau Cda (76–79 % de muestras) añade
±5 % de potencia de incertidumbre (±10 % en Cda → 27,7/30,4 kW, runs
cd09/cd11 de esta auditoría).

## 6. X30: magnitud sí, forma no (F12, Alto)

Senior (medido: pico 21,35 kW @11500–12000):

| rpm | Medido | Hist. | SCRE | YAM6 |
|---|---|---|---|---|
| 8500 | 12,96 | 7,83 (−40 %) | 10,63 (−18 %) | 9,68 (−25 %) |
| 10000 | 19,12 | 11,54 (−40 %) | 14,22 (−26 %) | 13,04 (−32 %) |
| 11500 | 21,34 | 13,15 (−38 %) | 17,04 (−20 %) | 15,71 (−26 %) |
| 12500 | 20,76 | 10,70 (−48 %) | 18,40 (−11 %) | 15,34 (−26 %) |
| 13500 | 18,21 | 9,61 (−47 %) | 17,27 (−5 %) | 14,67 (−19 %) |

Junior: SCRE −14 % @8500, −18 % @11500, −5 % @13500 (medido pico 15,5 kW
@11000, decreciente después; el simulado sigue creciendo a 13500).
El modelo Blair sube el atrapamiento en todos los regímenes pero **desplaza
el pico +500…+2500 rpm**: la forma de la curva no se reproduce. Causas no
identificables por separado con los observables actuales (perfil genérico
ajeno al cilindro, geometría fig.9 aproximada, escalares Cd heredados);
sí consta que no es un simple factor de escala.

## 7. Perfiles: YAM14 viable en el marco 1990 (banco independiente)

Blair 1990 no publica parámetros Y/S para el cilindro 14, y Blair 1996 solo
la curva SEv(SRv) con K0/K1/K2 (sin Y/S). El mapeo S=0 directo es infactible
(SE′(0)=1,082>1 ⇒ pureza de mezcla negativa; SEv(0)=−0,030 es artefacto del
ajuste). Ajuste en la familia estándar Blair 1990 (SRPD=0, YMAX=1, SCAT1=0)
sobre la curva SEv de YAM14 (`yam14_bank.py`, réplica validada reproduciendo
los M,C publicados de SCRE/YAM6 a 4 decimales):

**SRM=0,945, SCPD=0,114** — RMS en SE 0,0065, máximo 0,0205 (SR 0,05–1,8),
volumen de desplazamiento máximo 0,436 ≤1, inventarios positivos. Es una
vía conservativa y admisible para dotar al solver de un perfil YAM14
(añadir enum + preset), **sin** usar los K polinómicos como parámetros
incrementales. No se seleccionó por potencia de motor (no se ejecutó).

## 8. Generalización (sin implementar)

- **Transfers 1D**: bloqueado por validación. El camino exige rutear las
  especies del donante del conducto (hoy el término `tagged` Blair asume
  donante de cárter agregado, `TwoStrokeSimulator.cs:420`) y realizar el
  bypass en la cara cilindro del transfer. Sin duplicar estados: el
  subconjunto/complemento sirve tal cual.
- **Disco rotativo / láminas dinámicas**: compatibles en admisión (solo
  cambia el donante de cárter); sin bloqueos estructurales, sin probar.
- **Multicilíndrico**: `Evaluate` y `MergeScavengingZones` ya se reutilizan
  por miembro (`MultiTwoStrokeSimulator.cs:544,592`); solo falta retirar el
  rechazo explícito (`MultiTwoStrokeConfiguration.cs`) y probar la
  periodicidad por cilindro (escalas ya propagadas por Codex).
- Geometrías de escape distintas: sin acoplamiento (zonas en cilindro).

## 9. Respuestas (§10)

1. **¿Mejora física o artificial?** Mayoría física (estructura de zonas,
   +87 % del salto de atrapado), con sesgo artificial acotado de la
   protección total (+7,3 % de atrapado, F1) y sin errores de conservación.
2. **¿Desplazamiento excesivamente protegido?** Sí, en régimen de
   outflow≫inflow; en rig isobárico la protección es la estructura de Blair.
3. **¿Térmica adecuada?** No exacta (F4): sobreestima Q de barrido ~70 % de
   un término pequeño; efecto en potencia ≤~2 %.
4. **¿SR generalizable?** Provisionalmente sí (Cartwright ±2° vs definición
   ambiente); depende de ponderación por p_c en otros motores.
5. **¿Balances?** Correctos e verificados independientemente (∫p·dV,
   flujos, ledger de fresco definicional a 1e-18).
6. **¿Convergencia?** Sí: ≤0,2 % en malla L2→L3, ≤0,1 % en paso.
7. **¿Por qué Cartwright sobre y X30 subestima?** Cartwright: SR profundo
   (1,53), DR>1,25 y atrapado por encima de lo implícito medido, con quemado
   temprano que oculta el exceso en presión tardía. X30: DR≈1, SR≈1, perfil
   ajeno y geometría aproximada; el pico se desplaza a la derecha.
8. **¿Reparto de error?** Cartwright: barrido +21 % atrapado (≈+5 kW),
   quemado/calor compensan en presión; Cd ±5 % (plateau); fricción
   (Blair1996, 7,8 J) no explica el exceso. X30: atrapado insuficiente en
   todo el rango (−20 % en pico) con forma desplazada.
9. **¿Incertidumbre experimental?** Alta en TE (denominador no inequívoco,
   ±0,14 según definición), digitalización de presión (±1,5 bar ptos, σ_esc
   0,08), y sin medida de atrapado directo en ninguno de los dos motores.
10. **¿Imprescindible antes de predictivo?** F1 (salida ponderada por
   volumen), F2 (indicadores), F6 (traducción Vibe fiel), F11 (perfil por
   motor medido/derivado, candidato YAM14 del banco), F7 (datos Cd fuera
   de casco) y commitear la integración (F0).

## 10. Matriz de hallazgos

| ID | Sev. | Hallazgo | Ubicación | Evidencia | Corrección propuesta | Prueba de aceptación |
|---|---|---|---|---|---|---|
| F0 | Alta | Integración no commiteada | git HEAD 236ed84 vs working tree | snapshot+SHA256 en esta carpeta | Commit de Codex separado | `git log` reproducible |
| F1 | Alta | Protección total de desplazamiento | `TwoStrokeSimulator.cs:401`, `TwoStrokeScavenging.cs:87` | Réplica: +7,3 % vs volumen | Salida ponderada por volumen de zona | Réplica ±2 mg + A/B motor |
| F2 | Alto | TE exportada doble-cuenta retorno | `TwoStrokeIntegration.cs` (punto) | indicators.csv (0,558 vs 0,723 metered) | Exportar TE múltiples definiciones | Tabla indicadores vs §1.5/§1.6.3 |
| F4 | Medio | Calor todo a mezcla con T_mezcla | `TwoStrokeSimulator.cs:433` | Réplica Hohenberg: 5,5 vs 3,2 J | Q con T media ponderada, reparto por superficie | ΔQ pared acotado <0,5 J |
| F5 | Medio | Bypass realizado ≠ solicitado si outflow<requested | `TwoStrokeSimulator.cs:348` | Lectura de código; YAM6 pico 23 g/s | Documentar; sin cambio para SCRE | Integral bypass realizado vs solicitado |
| F6 | Alto | Sobrepotencia con presión baja: errores compensados (quemado) | `Physics.cs:107` (A=6,908) | Pico 110,7 bar, sesgo −7,6 bar, CA50 ~2° antes | Traducción fiel Vibe a=5,25 sin doble Cburn | Pico y sesgo vs Fig. 5.33 simultáneos |
| F7 | Medio | Dependencia de plateau Cda | `BlairCdaMap.cs` (Plateau) | ±10 % Cda → −5,3/+4,1 % potencia | Datos SAE 952138 o Throw honesto | Cobertura de casco en traza |
| F8 | Medio | 381 rechazos a paso 0,5° (Cartwright Blair) | limitador `dtZone` | rejected_steps 381→0 a 0,25° | Revisar limitador de zona | Rechazos ≈0 a 0,5° sin cambiar resultado |
| F9 | Medio | Cancelación complemento cuando desplazamiento→total | `TwoStrokeScavenging.cs:22` | bulkMin ≥26 mg en auditados (no disparado) | Guarda de dominio explícita | Test con SRM grande forzado |
| F11 | Medio | Perfil genérico ajeno al cilindro (SCRE/YAM6 en ambos motores) | `Blair1990Scavenging.cs:19` | Dispersión entre perfiles 2,5–12 % | Perfil por motor; banco YAM14 listo (SRM 0,945/SCPD 0,114) | SE(SR) de rig del motor objetivo |
| F12 | Alto | Forma de curva X30 desplazada (pico +500…2500 rpm) | — (sistema) | Tabla §6 | No usar para optimización hasta F11+geometría | Pico simulado ±250 rpm del medido |

Sin hallazgos Críticos de conservación: los balances extensivos, la fusión
y el reparto de trabajo son correctos en los 38 runs auditados.

## 11. Dictámenes

- **Verificación numérica: APTO.** Reproducibilidad exacta, convergencia
  temporal/espacial demostrada, balances independientes cerrados.
- **Consistencia física: CONDICIONADO.** Estructura Blair 1990 fiel en el
  rig; tres extrapolaciones no justificadas en motor (F1, F4, F2) con
  efectos acotados y cuantificados.
- **Contraste experimental: PARCIAL.** Cartwright: potencia y escape
  mejoran, presión no (errores compensados). X30: mejora sin alcanzar y
  con forma desplazada.
- **Capacidad predictiva: NO APTA aún para optimización.** Es una hipótesis
  comparativa acotada (intervalo entre perfiles), no una herramienta de
  diseño predictiva, hasta F0/F1/F2/F6/F11.
- **Generalización: VIABLE con cambios listados (§8)**, sin implementar.

## 12. Plan priorizado para Codex

1. Commitear la integración (F0) y exportar indicadores armonizados (F2).
2. Salida de zonas ponderada por volumen + test de aceptación vs réplica (F1).
3. Traducción fiel del Vibe de Blair (F6) y re-auditoría de presión/potencia.
4. Perfil por motor: integrar YAM14 del banco tras contraste con rig; medir
   o derivar el del X30 (F11). Prohibido seleccionar por potencia.
5. Datos Cd fuera de casco o política Throw (F7); calor por zonas (F4);
   limitador de paso (F8); compartir este informe en `docs/investigacion/05-barrido.md`.
