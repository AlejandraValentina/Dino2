# Dictamen independiente — etapa 3

**Dictamen global: NOT VALIDATED para predicción absoluta de potencia/presión,
con FAILED por observable en la baseline de la campaña.** Durante la auditoría,
Codex entregó su baseline de la etapa 3 (`execution/`, solver `60e8c4e`, huellas
8/8 verificadas y errores recalculados sin discrepancias): Cartwright C/D y X30
a 24 celdas sobre las entradas congeladas. Sobre esa baseline sí pueden
emitirse veredictos por observable con los criterios congelados en la etapa 2 —
y varios son `FAILED` por márgenes que ninguna banda orientativa (lectura,
malla habitual) puede absorber. Siguen pendientes al cierre de esta actualización
la verificación a 48 celdas y las rondas de corrección (máx. 2); ninguno de los
veredictos `FAILED` de abajo depende de un margen fino, pero deberán confirmarse
tras la propagación 24→48 antes del cierre definitivo de la etapa. Ningún
observable alcanza `VALIDATED`.

## Baseline de la campaña (entradas congeladas, 24 celdas; recalculado en `ejecutar_campana.py`)

| Caso / observable | Resultado baseline | Criterio congelado | Veredicto |
|---|---|---|---|
| Cartwright D (estricta, Throw) | Solver: `OutsideDomain` (Cda fuera del casco sin plateau) | Ejecutable comparable | NOT VALIDATED (sin resultado) |
| Cartwright D (plateau) potencia | 28,42 kW (+9,3 % sobre 26,0) | ±10 % | NOT VALIDATED (dentro en potencia puntual; plateau 76,3 % > 25 % invalida certificar escape; 1 régimen) |
| Cartwright C potencia | 30,92 kW (+18,9 %) | ±10 % | **FAILED** (exceso > lectura ±2,7 % + banda de malla habitual) |
| Cartwright `p` expansión (C / D-plateau) | RMSE 7,89 / 9,01 bar, sesgo −6,5/−7,6 bar (n=5) | RMSE ≈ σ lectura (1,5 bar) como escala | **FAILED** (≈5–6σ) |
| Cartwright `p` escape a 100 mm (C y D-plateau, todas las subfases) | RMSE 0,26–0,47 (razón) | σ = 0,08 | **FAILED** (≥3σ en cada subfase) |
| Cartwright `p` compresión | RMSE 2,76 / 3,45 bar (n=4) | σ = 0,5–2,0 bar | NOT VALIDATED |
| Cartwright TE_metered | C: 0,694 aprox. (Δ+0,013); D: 0,720 aprox. (Δ+0,040) sobre 0,68 | σ=0,03 pero denominador ambiguo | NOT VALIDATED (la medida no certifica definición) |
| X30 Senior potencia (15 regímenes) | Sesgo +0,72 kW, RMSE 2,70 kW, máx. 6,0 kW; pico simulado en el borde 16 000 rpm (22,19 kW) | ±10 % pico y ±250 rpm | **FAILED** (régimen: Δ+4 500 rpm; forma no reproducida) |
| X30 Junior potencia (15 regímenes) | Sesgo +1,44 kW, RMSE 2,39 kW; pico 13 500 (16,95 kW) | Idem | **FAILED** (régimen Δ+2 500 rpm) |
| X30 diferencial Junior−Senior | RMSE 1,13 kW (n=15) sobre la diferencia | Lectura diferencial ±0,4 kW | NOT VALIDATED (el restrictor se capta en signo/orden, no en magnitud fina) |
| TCC-III `p(θ)` | Idéntico a etapa 13: admisión/escape RMSE ≤0,024 bar; compresión/expansión 0,37/0,48 bar con sesgo +0,23/+0,30 | Por fase, sesión emparejada | NOT VALIDATED (sesión no emparejada; desacuerdo localizado en cerrado) |
| Greeves Mk I/II/III | `sin_proyecto_representativo` en campaña | Observable comparable | NOT VALIDATED |
| LJ465Q | Proxy histórico ejecutado, sin serie medida | Idem | NOT VALIDATED |

Lectura de conjunto de la baseline: con la configuración congelada, Dino2
**sobreestima Cartwright** en potencia (peor en C, que solo difiere en Cd) y
falla la presión de expansión/escape por varios σ; en **X30 reproduce la
magnitud en la zona del pico medido pero no la forma** (la curva simulada sigue
creciendo hasta el borde de la malla). Son los mismos síntomas anticipados por
la auditoría integrada previa, ahora sobre las entradas congeladas: no son un
problema de malla (24 celdas, paso y periodicidad correctos) ni de lectura.

## Provisionales sobre artefactos previos (no campaña; `METRICAS-INDEPENDIENTES.csv`)

| Caso / observable | Fuente sim | Referencia | Resultado provisional | Veredicto |
|---|---|---|---|---|
| Cartwright D potencia 11 740 rpm | Etapa 2 Scre / Zonal / Wiebe (build a02df6f `dirty`) | 26,0 ±0,7 kW (Fig. 5.28) | 29,24 (+12,5 %) / 29,17 (+12,2 %) / 28,49 kW (+9,6 %) | NOT VALIDATED — indicio de fallo en potencia para Scre/Zonal frente al criterio ±10 % |
| Cartwright D `p(θ)` expansión (Zonal) | Traza etapa 2 | Fig. 5.33 (σ=1,5 bar) | n=5, sesgo −7,64 bar, RMSE 9,03 bar | NOT VALIDATED — indicio fuerte de fallo (RMSE ≈6σ de lectura) |
| Cartwright D `p(θ)` compresión (Zonal) | Traza etapa 2 | Fig. 5.33 (σ=0,5–2,0 bar) | n=4, sesgo −1,47 bar, RMSE 3,36 bar | NOT VALIDATED |
| Cartwright escape a 100 mm | Presión en cara (otro plano) | Fig. 5.32 (σ=0,08) | No comparable por plano | NOT VALIDATED |
| Cartwright TE | Scre etapa 2 | 0,68 ±0,03 (denominador ambiguo) | metered 0,723 (+0,043); bruta 0,699 (+0,019) | NOT VALIDATED (la medida no certifica definición) |
| X30 Senior potencia | Banco predictivo Scre (12/32, previo) | Fig. 10 (±0,2 kW) | n=20, sesgo −1,99 kW, RMSE 2,94 kW; pico 12 500 vs 11 500 rpm (Δ+1 000) | NOT VALIDATED (configuración distinta de la congelada; indicio de fallo de forma) |
| X30 Junior potencia | Idem | Idem | n=20, sesgo −1,47 kW, RMSE 2,08 kW; pico 13 500 vs 11 000 rpm (Δ+2 500) | NOT VALIDATED (idem; reservado, no ciego) |
| X30 diferencial Junior−Senior | Idem | Diferencia de lecturas ±0,4 kW | n=20, sesgo +0,51 kW, RMSE 0,98 kW | NOT VALIDATED |
| TCC-III `p(θ)` 800 rpm | Comparación etapa 13 archivada | Sesión sin emparejar | Admisión RMSE 0,019 bar; compresión 0,367 (sesgo +0,227); expansión 0,476 (+0,300); escape 0,024 bar | NOT VALIDATED (subsistema 4T; desacuerdo localizado en cerrado) |
| Greeves Mk I/II/III | — (sin proyecto ejecutable) | Potencia de Cahoon (hp) | Sin comparación posible | NOT VALIDATED |
| LJ465Q | Proxy histórico | Sin serie local | Sin comparación posible | NOT VALIDATED |
| Sensibilidad malla (etapa 1) | Caso sintético | — | 48→96 +2,23 % potencia (criterio <2 % no alcanzado) | NOT VALIDATED (APTO CONDICIONADO numérico) |

Ningún observable alcanza `VALIDATED` — ni siquiera los provisionales con mejor
aspecto (TCC-III admisión/escape, RMSE ≤0,024 bar) — porque ningún criterio
congelado se ha evaluado sobre la campaña de la etapa 3, y los provisionales
proceden de configuraciones distintas de las congeladas (fricción/celdas) o de
una sesión no emparejada.

## Utilidad para Dino2 1.0 (con los criterios de la etapa 2)

- **Comparar diseños: sí**, con configuración y malla idénticas en ambas ramas.
- **Estimar tendencias: sí**, declarando que la forma puede desplazarse en
  régimen (X30) aunque la magnitud mejore.
- **Optimizar geometrías: parcial** — escape/régimen con tendencias y sin
  plateau certificado; transfers, solo exploración.
- **Estimar potencia/par absolutos: no** con priors genéricos; solo tras la
  campaña, y por observable/caso, si se cumple ±10 % y ±250 rpm.
- **Diseñar preliminarmente motores nuevos: solo comparativo**, con bandas.

## Qué falta para cerrar la etapa 3 (sin abrir otra investigación)

1. **Hecho:** baseline 24 celdas ejecutada y auditada (tabla anterior). **Pendiente:**
   verificación a 48 celdas (Cartwright C/D; X30 a 8 500/11 500/14 500 rpm) para
   propagar la banda numérica sobre los `FAILED` — se espera que no los revierta
   (márgenes de 1 000–4 500 rpm y de 3–6σ), pero el cierre formal exige ese paso.
2. Como máximo dos rondas de corrección, auditadas según
   `AUDITORIA-CALIBRACIONES.md`; ninguna aceptada por potencia sola. Toda
   corrección se reejecuta contra los reservados sin re-ajuste.
3. Greeves (sin subsistema de admisión por pistón ni escape doble, IVO con
   signo por resolver en el ledger) y LJ465Q (sin serie medida) se cierran como
   **limitaciones documentadas**, no como validaciones, conforme a la consigna
   de no exigir perfección para cerrar Dino2 1.0.

Estado de la etapa 3 a esta actualización: **baseline auditada con veredictos
por observable; cierre definitivo condicionado a la propagación a 48 celdas y,
en su caso, a las (máx. dos) rondas de corrección auditadas.**
