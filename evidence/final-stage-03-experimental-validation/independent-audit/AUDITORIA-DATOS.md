# Auditoría de datos — etapa 3 (independiente)

Base del solver: `60e8c4e`. Manifiesto congelado:
`evidence/final-stage-02-physical-consolidation/implementation/MANIFIESTO-VALIDACION.json`
(baseline `a02df6f`, fecha 2026-12-14). **Hecho central: `campaign_started=false` en el manifiesto.** Durante la auditoría llegó la
baseline ejecutada por Codex (`execution/`, solver `60e8c4e`); ambas cosas se
documentan: los artefactos previos (provisionales) y la baseline (campaña),
identificados por ámbito en `METRICAS-INDEPENDIENTES.csv` (ver §6).

## 1. SHA-256 de entradas congeladas — PASS (verificado dos veces)

`verificar-manifiesto.py` (reimplementación propia) recalcula los SHA-256 de los
33 archivos locales únicos (controles + configuraciones/geometría/datos/fuentes
de los 9 casos): **0 fallos**. El script de Codex (`verificar.py`) da el mismo
resultado. Roles confirmados: `calibracion_permitida` = Cartwright D y X30 Senior;
`reservado_sin_ajuste` = Cartwright C, X30 Junior, Greeves Mk II/III, TCC-III;
referencia de diseño = Greeves Mk I; solo proxy = LJ465Q. Todos:
`blind=false`, `previously_examined=true`, `calibration_runs_during_stage_02=[]`.
Es decir: **ningún caso reservado es ciego**; el contraste es «sin reajustar tras
congelar», no descubrimiento a ciegas. Cartwright C/D comparten motor, sesión y
curvas medidas: son una configuración, no dos motores independientes.

## 2. Correspondencia geometría publicada ↔ configuraciones (diffs verificados)

Comprobado por comparación campo a campo de los JSON congelados:

- **Cartwright C vs D:** difieren *solo* en la presencia de `blairCdaMap`/
  `blairCdaReverseMap` en el escape (120 hojas, todas bajo esos mapas). Misma
  geometría, combustión y térmica. El contraste C−D aísla descarga/térmica. ✓
- **Cartwright D estricta vs plateau:** difieren solo en
  `outsidePolicy: Throw→Plateau` (2 hojas). ✓
- **X30 Senior vs Junior:** difieren solo en `expansion.restriction`
  (Ø22,7 mm, Cd 0,74 fwd/rev, posición 0,8177 m). ✓ El diferencial es limpio.
- **24 vs 48 celdas:** solo `intakeDuct.cells` y `expansion.cells`. ✓
- **Cartwright (entrada) vs ficha Blair §5.5.2:** Ø56×50,6 mm, biela 110 mm,
  CR geométrica derivada 17,71, EVO 81°/TPO 115° vía `widthProfile`, escape A2
  segmentado (tramos 189/209/65 mm — mejor que la aproximación lineal que
  describe la ficha antigua), encendido 18,2° BTDC a 11 740 rpm, retardo 12°,
  duración 41°, Vibe a=5,25/m=1,25/Cburn=0,85 sin renormalizar, AFR 11,5,
  T_pared 473 K (=200 °C de Blair) y ductos 303/623 K. **Coinciden.**
  Desviaciones declaradas: combustible iso-octano (Dino) frente a gasolina de
  aviación (ficha, «propiedades: no iso-octano»); barrido **SCRE** en la entrada
  frente al YAM14 que Blair *asumió* (no midió) para su GPB; Cd de transfers y
  láminas no publicado → Cd escalar de la entrada.
- **X30 (entradas) vs geometría publicada:** Ø54×54 mm, biela 102 mm,
  CR 13,75 derivada del trazado de la Fig. 9 de Ortenzi & Bossaglia (proxy, no
  plano medido). La geometría interna por runner (longitudes, secciones por
  conducto) **no está publicada**: las entradas usan transfer agregado. Sin
  `p(θ)`, DR/TE ni Cd medidos del motor: la validación posible es solo potencia
  y diferencial por la restricción.
- **Greeves 380:** fichas geométricas en `configuration-ledger.csv`
  (Ø82×72 mm, biela 139,7 mm, CR cárter 1,6, CR atrapada 6,57/8,30/7,75 derivada,
  EVO 96/96/89°, TPO 115/111/111°), **sin proyecto ejecutable**: admisión por
  pistón sin subsistema en Dino2, escape doble que confluye, sin Cd ni áreas
  finas. Ambigüedad detectada: el ledger rotula `inlet_open_deg_after_tdc`
  con valores 76/78/78, pero la fuente (Cahoon vía `fuente.md`) los da en
  grados **antes** del PMS (APMS). El signo/referencia de IVO debe resolverse
  antes de cualquier configuración; tal como está, es un error latente de ~152°.
- **TCC-III:** `engine.json` de arrastre 4T a 800 rpm; la presión medida queda
  fuera de la entrada (correcto). **LJ465Q:** configuración proxy histórica;
  sin serie medida local (solo nominal 38,5 kW en bibliografía).

## 3. Unidades, planos y referencias angulares

| Caso | Magnitud | Unidad en origen → en comparación | Plano / referencia | Riesgo detectado |
|---|---|---|---|---|
| Cartwright D/C | Potencia Fig. 5.28 | kW interpolado entre marcadores (σ=0,7 kW) | Eje (freno); Dino `p_shaft_w` | Correcto si se usa potencia **al eje**, no indicada (`pi_w`) |
| Cartwright | `p` cilindro Fig. 5.33 | bar (σ: 1,5 expansión; 0,5–2,0 compresión) | Cilindro; °ATDC del PMS de encendido | La traza Dino cubre la ventana EVO→EVO (81..441°): θ<81 se mapea a θ+360 (mismo ángulo absoluto, declarado en el script; no es realineación) |
| Cartwright | `p` escape Fig. 5.32 | razón p/p_atm (σ=0,08) | **Transductor a 100 mm** del puerto | **No comparable** con `exhaust_face_pressure_pa` (cara del puerto): `comparar.py angular` lo rechaza sin serie en ese plano |
| Cartwright | TE 0,68 / DR 1,13 / CE 0,77 Fig. 5.29 | adimensional (σ=0,03) | — | **Denominador de TE ambiguo** en la fuente: no certifica ninguna definición concreta |
| X30 Senior/Junior | Potencia Fig. 10 | kW de banco, lectura ±0,2 kW | Plano de freno del motor (cigüeñal) | Par en el CSV = **derivado** de la misma potencia, no medido: no usarlo como observable independiente |
| X30 | Condiciones de admisión | Entrada: 100 kPa/300 K declarados | Banco sin condiciones normalizadas documentadas | Sesgo de condiciones no propagado |
| Greeves | Prestaciones Tablas 4.1–4.3 | **hp** de freno (corregido SAE), BMEP en psi, BSFC en lb/(hp·h) | Freno de agua; sin incertidumbre por punto | Conversión hp→kW (×0,7457) y psi→bar obligatorias; BMEP/BSFC/AFR son reducciones que comparten entradas |
| TCC-III | `p` cámara | Pa tal cual (1440 muestras, 0,5°) | Cámara; 0° = PMS de escape, 720° ciclo | Sesión de la curva **sin emparejar** con la tabla A2 (pico 18,27 bar ≈ A2 18,10 bar es plausibilidad, no identidad) |

## 4. Qué es medido, derivado, estimado o desconocido

- **Medido (con incertidumbre de lectura declarada):** Cartwright Fig. 5.32/5.33
  (digitalizado manual, σ en el CSV), Fig. 5.28/5.29 (marcadores interpolados,
  σ=0,7 kW / 0,03), X30 Fig. 10 (±0,2 kW), TCC-III `chamberPressure.txt`
  (trazado como experimental, sin σ por muestra), Greeves tablas 4.1–4.3
  (sin σ publicada).
- **Derivado:** CR geométrica de Cartwright y atrapadas de Greeves (cierre
  simétrico + cinemática supuesta), par X30 (desde potencia), BMEP/BSFC/AFR de
  Greeves (reducciones del ensayo), TE implícita (~115 mg) de Cartwright.
- **Estimado/assumed-Blair:** Vibe de Cartwright (a=5,25, Cburn=0,85), retardo
  12°, temperaturas de pared, rigidez de láminas (material no publicado),
  parámetros de combustión X30 (λ/avance son parámetros del modelo de Ortenzi,
  no mediciones), restrictor Junior (documentado, Cd 0,74 asumido en la entrada).
- **Desconocido:** geometría por runner de X30 y de Cartwright a nivel de
  conducto, Cd de transfers/láminas en ambos, perfil de barrido medido de
  cualquier motor de la campaña, fricción medida (motored) de cualquier caso,
  condiciones de banco de X30, sesión TCC-III.

## 5. Procedencia y bloqueos para la campaña

1. **Cartwright D estricta (`Throw`) presumiblemente no ejecutable:** la fracción
   en plateau medida en la etapa 2 es 76,3 % de muestras consultadas; con
   `Throw` la cara de escape saldrá de dominio en el blowdown. La campaña debe
   registrar el estado `OutsideDomain` como resultado (no forzarlo), y la
   variante plateau queda **fuera de certificación del escape** por el umbral
   congelado del 25 %.
2. **Presión de escape a 100 mm:** la campaña debe exportar la serie en ese
   plano (mapa de presiones de conducto con posición), o el observable Fig. 5.32
   queda no comparable — como ocurre con los artefactos actuales.
3. **Trazas de la etapa 2 con build `a02df6f` y árbol `dirty`** (línea
   `# provenance` de los CSV): reproducibilidad débil de los provisionales;
   la campaña debe correr sobre árbol limpio en `60e8c4e` o posterior declarado.
4. **Greeves:** sin subsistema de admisión por pistón ni escape doble, no hay
   configuración fiel posible; queda como contraste documental de potencia
   entre variantes, no como validación de motor completo.
5. **LJ465Q:** sin curvas digitalizadas locales no hay observable; solo proxy.

## 6. Actualización durante la auditoría: baseline de la campaña recibido

Durante la preparación de esta auditoría, Codex entregó en
`evidence/final-stage-03-experimental-validation/execution/` su ejecución
baseline (`ejecutar.py`/`consolidar.py`, solver `60e8c4e`): huellas verificadas
(8/8 en `HUELLAS-BASELINE.json`), errores de su columna `error` recalculados sin
discrepancias (54 filas Cartwright). Hallazgos de datos/campaña:

- **Cartwright D estricta: `OutsideDomain`** — confirmado el bloqueo anticipado
  en §5.1 (sin plateau el mapa Cda se sale del casco). Sin resultado comparable.
- **D plateau y C: `periodic`** a 11 740 rpm (28,42 y 30,92 kW).
- **Escape a 100 mm: sí exportado** en `curvas/cartwright-comparacion.csv`
  (canal `escape_100mm` con ángulo/fase): el problema de plano de §5.2 queda
  resuelto en la campaña, no en los artefactos previos.
- **X30: 15 regímenes periódicos por motor** (6500–16000 por mil, con densado
  10500–14500; el resto figura `regimen_no_muestreado` en sus curvas). No es la
  malla completa de ±500 rpm de la entrada congelada: el pico simulado de
  Senior cae en el borde (16 000 rpm), lo que refuerza el veredicto de régimen.
- **TCC-III:** reproduce exactamente las métricas de la etapa 13 (misma entrada).
- **Greeves Mk I/II/III:** código `sin_proyecto_representativo`; **LJ465Q:**
  proxy histórico `Converged`. Sin cambios respecto a §2.
- Verificación a 48 celdas, rondas de corrección y consolidados posteriores
  seguían en curso al cierre de esta actualización: las filas de campaña de
  `METRICAS-INDEPENDIENTES.csv` son la **baseline 24 celdas**, y
  `ejecutar_campana.py` las regenerará si los archivos cambian (recomprobar
  `HUELLAS-BASELINE.json` antes de citarlas).

## 7. Herramientas entregadas

`comparar.py` (potencia/par por rpm exacto, angular con ventana declarada y
rechazo de plano distinto, diferencial Junior−Senior y C−D, sensibilidad 24/48,
TCC-III por fases A1; nunca desplaza ejes), `verificar-manifiesto.py` (SHA-256
independiente), `ejecutar_provisional.py` (artefactos previos) y
`ejecutar_campana.py` (baseline de Codex, con chequeo de huellas y de su columna
de error) → `METRICAS-INDEPENDIENTES.csv`. Si llegan 48 celdas o rondas de
corrección, se reejecutan sin cambiar criterios ni introducir realineaciones.
