# P0/P1 — Informe: capacidad predictiva de la dinámica de gases 2T de Dino2

Alcance: bancos aislados (sin motor completo) con componentes actuales de Dino
(`PortBoundary` ports-v4, `DuctMesh` FV MUSCL/1er orden, `ReservoirBoundary`,
`DuctWall`). No se modificó el solver. Bancos ejecutables:
`gpb_boundary.py` (replay GPB), `DinoBench/` (lado Dino, modo `boundary` y
`qubsp`), `digitize_traces.py`, `sensitivity.py`, `append_roughness.py`.

## Resumen cuantitativo

**P0 (fronteras vs tablas GPB publicadas).** Replay independiente de Blair:
error ≤0,25 % en caudal en los 9 casos. Lado Dino contra GPB: aire ≤0,3 %;
escape +3,1…3,6 % (atribuible por completo a γ/R: el propio Blair mide
+3,4 % por propiedades entre sus casos 1 y 2). M_t, p_t y régimen
(Jet/Step/Contraction) correctos; inversión de flujo cubierta por sondas.

**P1 (QUB-SP medido).** Con ley de apertura tipo corredera, Cd constante,
MUSCL 256 celdas y fricción de pared cuasi-estacionaria (rugosidad 20 µm):

| Observable (medido Blair) | Dino (outflow τ=7 ms, Cd=0,75) | Dino (inflow τ=7 ms, Cd=0,85) |
|---|---|---|
| m_fin/m_ini | 0,868 (0,866) | 1,099 (texto 1,311 ✗ / Fig. 2.31 ≈1,09 ✓) |
| p_cilindro final | 1,230 bar (Fig. 2.28 ≈1,23) | 0,907 bar (Fig. 2.31 ≈0,905) |
| Pico estación 1 | 1,321 @3,51 ms (1,308 @3,84) | 0,857 @3,70 ms (0,864 @~4,0) |
| Pico estación 2 | 1,284 (1,290) | 0,869 (0,871) |
| Extremo de retorno est. 1 | 0,736 @38,0 ms (≈0,74 @38,2) | 1,200 @37,8 ms (≈1,19 @38,3) |
| RMSE traza est. 1 vs digitalizada | 0,019 (razón de presión) | 0,018 |

Balance de masa del banco: residual ~10⁻¹⁸ kg (conservación exacta del
acoplamiento cilindro+malla+boca a precisión de redondeo).

## Clasificación de resultados

### Componentes verificados (P0, contra formulación publicada)

- Frontera de puerto ports-v4 en outflow subsónico y ahogado y en inflow
  subsónico: caudales, p_t, M_t y presiones superpuestas coinciden con GPB
  dentro del 0,3 % (aire) y dentro del efecto de propiedades declarado
  (escape). La distinción garganta/sección mezclada (Jet/Step) reproduce el
  tratamiento ahogado de Blair.
- Mapeo de convenciones GPB: G5=2/(γ−1), G7=2γ/(γ−1), G17=(γ−1)/(2γ),
  superposición X_s2 = X_i2+X_r2−1, p₀=101325 Pa. Sin este mapeo, cualquier
  comparación numérica (o ajuste de Cd) es espuria.

### Componentes contrastados experimentalmente (P1, contra medición QUB-SP)

- Propagación de onda de amplitud finita en tubo recto de 5,9 m: fase
  (tiempos de pico/retorno) dentro de ±0,3 ms (±0,8 %); amplitud del pulso
  incidente dentro de ~1 %; decaimiento estación 1→2 con fricción de pared
  (§ abajo); steepening sin formación de choque en el rango ensayado.
- Reflexión en extremo abierto plano: el retorno llega con fase correcta y,
  con fricción, amplitud/extremo correctos en ambos sentidos
  (0,736 vs ≈0,74 medido; 1,200 vs ≈1,19).
- Vaciado/llenado de recipiente a través de la frontera de puerto sin
  retorno de ondas: masa y presión final dentro del ~0,2 % en outflow una
  vez fijado el integral de apertura (ver incertidumbre).

### Deficiencias físicas (del modelo tal como se usa por defecto)

1. **Conductos sin fricción por defecto en 2T.** `DuctWall` implementa
   fricción cuasi-estacionaria (rugosidad + Re), pero ningún JSON 2T del
   repo (ejemplos ni campañas de motores reales; solo dos ejemplos 4T)
   activa rugosidad. Sin pared, el decaimiento est.1→est.2 es ~0 %
   (medido: −1,4 % en 3,37 m; GPB con su modelo: −2,6 %) y el extremo de
   retorno outflow cae a 0,60 en vez de ≈0,74 (convergido en malla:
   128→512 celdas MUSCL: 0,609/0,605/0,603). Con rugosidad física
   (2–50 µm, tubo de aluminio liso) se recupera lo medido. En un escape de
   motor (~1 m) el efecto es menor que en 5,9 m, pero la onda de retorno
   (plugging) es precisamente el mecanismo sensible del 2T: conviene
   activar rugosidad pequeña en los conductos 1D 2T y documentarla.
2. **Sin fricción no-estacionaria** tipo GPB §2.3: las reflexiones
   residuales pequeñas tras 8,5 ms (Fig. 2.58) no se reproducen; la
   fricción cuasi-estacionaria sí captura el decaimiento global del pulso.
   Impacto sobre potencia: secundario frente a barrido/combustión, pero
   limita la fidelidad de trazas de presión de escape finas.

### Diferencias de formulación (no son errores)

- **Rama ahogada:** GPB elimina el momento (residuo ≈113 N en su caso 1);
  Dino conserva momento en la cara (control de volumen con expansión a
  sección mezclada). El caudal ahogado coincide porque ambos imponen
  M_t=1 con la misma termodinámica de referencia; las presiones de sección
  mezclada difieren ≤0,4 %.
- **Termoquímica:** GPB usa propiedades constantes por pureza (aire
  γ1,4/R287; escape γ1,36/R300). Dino usa gas real (γ(T), composición).
  El +3,4 % de caudal en escape de P0 es esa diferencia; en el motor real
  la composición/temperatura del escape varía y el modelo Dino es el más
  general, pero **ningún Cd de Blair (Fig. 2.27, tipo Cda) es transferible
  sin conversión de contrato** a ports-v4.
- **Boca abierta:** Dino usa reservorio de presión (nodo de presión lineal)
  o radiación reactiva/radial opcionales; GPB §2.8 usa reflexión en extremo
  plano con corrección de longitud. En QUB-SP la fase de retorno concuerda
  a ±0,3 ms sin corrección adicional; en escapes cortos de motor la
  corrección de extremo (~0,3–0,6·d) sí desplaza la fase de retorno y debe
  tratarse con los modelos de radiación ya existentes, no con el reservorio.
- **Fricción de onda:** GPB integra atenuación por fricción en el método de
  ondas; Dino FV la añade como fuente de pared cuasi-estacionaria. A igual
  rugosidad efectiva los observables globales coinciden (§ resultados P1);
  la microestructura de reflexiones residuales difiere.

### Incertidumbre experimental y límites de identificación

- **Ley de apertura no publicada** para estos ensayos (solo «típico 0,008 s»;
  el registro del peine está en la tesis de Kirkpatrick, no en el libro).
  Barrido τ∈[6,10] ms × Cd∈[0,75,0,95] × forma: la masa descargada fija el
  producto Cd·∫apertura·dt, pero **ninguna** combinación constante-Cd
  reproduce a la vez masa (0,866), pico est.1 (1,308) y su tiempo
  (3,84 ms): las que aciertan la masa dan pico 1,34–1,36 @2,6–3,1 ms; las
  que aciertan el pico descargan de más. Hace falta la ley real y/o
  Cd(apertura, Δp) de la Fig. 2.27. Por tanto P1 valida la propagación/
  reflexión dados el pulso de entrada, y la frontera P0, pero **no**
  identifica apertura+ Cd conjuntamente.
- **Inconsistencia interna de Blair en inflow:** razón de masas del texto
  (1,311) incompatible con la Fig. 2.31 (p_final=0,905 bar) bajo llenado
  adiabático (exigiría T_final=253 K). Se adopta la figura como evidencia
  primaria. Quien use el 1,311 como criterio de validación heredará el error.
- Digitalización: σ≈0,01 en razón de presión y 0,2 ms en tiempo (tinta +
  ajuste de ejes); las trazas impresas superponen medido y calculado GPB,
  inseparables donde coinciden. El propio GPB yerra el pico en estación 2
  (−1,3 % outflow) frente a la medición: ni la referencia publicada es exacta.
- Referencia de presión: las razones de las figuras usan 1 bar nominal;
  ensayado 100000 vs 101325 Pa sin efecto en razones (todo el problema
  escala con patm).

### Cambios necesarios (propuestas, sin aplicar en esta etapa)

1. Activar/documentar rugosidad de pared por defecto pequeño en conductos
   1D 2T (admisión, transfers, escape) o al menos en estudios de ondas;
   hoy el defecto es inviscido.
2. Para validación experimental de motores: obtener la ley de apertura /
   alzada real y mapas Cd con contrato ports-v4 propio (banco estacionario
   medido, como la Fig. 2.27 pero reducido al contrato Dino), en vez de
   constantes Cd heredadas. La frontera ya está verificada (P0); lo que
   falta es su entrada medida.
3. Tratar la boca de escape con corrección de extremo/radiación al
   calibrar fase de retorno en motores; reservar el reservorio de presión
   para bancos sin retorno sensible.
4. No usar la razón de masas de inflow de Blair (1,311) como observable;
   corregir la ficha en `docs/investigacion/datos-verificacion/casos-blair.csv`
   si se incorpora el caso QUB-SP inflow.
5. Si se persigue la microestructura de fricción no-estacionaria
   (reflexiones residuales Fig. 2.58), haría falta un término de fricción
   unsteady tipo GPB §2.3; hoy no existe en Dino y su impacto en potencia
   se estima secundario.

## Relevancia para los errores en motores 2T

La dinámica de gases 1D + frontera de puerto **no** explica el déficit de
potencia del X30 (38–51 % inicial): P0/P1 muestran que ambos subsistemas
predicen caudal, fase y amplitud de onda a ~1 % en bancos aislados, y la
convergencia de malla/esquema mueve los observables ≤0,2 % (MUSCL) frente a
errores de motor de decenas de %. Las salvedades que sí se trasladan al
motor son de *configuración* (conductos sin fricción por defecto; boca de
escape sin corrección de extremo; Cd constante sin medir) y de
*identificación* (apertura+Cd degenerados). El error restante debe buscarse,
como ya indican los diagnósticos previos, en barrido/atrapamiento,
combustión y pérdidas — no en la propagación de ondas ni en la frontera de
lumbrera.
