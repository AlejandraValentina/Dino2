# Dictamen independiente — etapa 3

**Dictamen global: NOT VALIDATED.** Motivo único y suficiente a la fecha de
esta auditoría: la campaña experimental de la etapa 3 **no se ha ejecutado**
(manifiesto congelado con `campaign_started=false`, verificado de forma
independiente: 33/33 SHA-256 coinciden). Sin los CSV de la campaña sobre las
entradas congeladas (24/48 celdas) no puede emitirse ningún `VALIDATED` ni
ningún `FAILED` definitivo de la etapa 3 conforme a los criterios congelados
en la etapa 2. Las herramientas de comparación están listas y probadas sobre
artefactos previos; al llegar los CSV de Codex se reejecutan sin cambiar
criterios, ejes ni definiciones.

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

1. Codex ejecuta la campaña congelada (Cartwright C/D 24/48 — registrando el
   `OutsideDomain` previsible de D estricta — y X30 Senior/Junior 24 con
   verificación a 48 a 8 500/11 500/14 500 rpm) sobre árbol limpio, y entrega
   los CSV de curva/traza y, para Fig. 5.32, la serie de presión a 100 mm.
2. Esta auditoría reejecuta `comparar.py`/`ejecutar_provisional.py` (con los
   CSV de campaña) y actualiza `METRICAS-INDEPENDIENTES.csv` y los veredictos
   por observable: `VALIDATED` solo si se cumple el criterio congelado con la
   incertidumbre propagada; `FAILED` solo si el exceso persiste tras propagar.
3. Como máximo dos rondas de corrección, auditadas según
   `AUDITORIA-CALIBRACIONES.md`; ninguna aceptada por potencia sola.
4. Greeves (sin subsistema de admisión por pistón ni escape doble, IVO con
   signo por resolver) y LJ465Q (sin serie medida) se cierran como
   **limitaciones documentadas**, no como validaciones, conforme a la consigna
   de no exigir perfección para cerrar Dino2 1.0.

Con la campaña ejecutada, el dictamen anterior se sustituye por veredictos
`VALIDATED`/`FAILED`/`NOT VALIDATED` por observable y caso; hasta entonces, el
estado honesto de la etapa 3 es: herramientas listas, datos auditados,
campaña pendiente.
