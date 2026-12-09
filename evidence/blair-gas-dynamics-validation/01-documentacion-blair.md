# P0/P1 — Extracción documental de Blair (1996), cap. 2

Fuente única: G. P. Blair, *Design and Simulation of Two-Stroke Engines* (SAE R-161,
1996), PDF local `docs/investigacion/pdf/2StrokeDesign.pdf` (641 hojas a doble
página). Las páginas citadas son las **impresas**; se verificaron contra imagen
renderizada (300 dpi), no solo contra el texto OCR del escaneo. Categorías de
evidencia según `docs/investigacion/fuentes.md:8`.

## P0 — Tablas 2.16 y 2.17 (fronteras cilindro–ducto)

Localizadores: §2.16 pp.130–135 (ecs. 2.16.1–2.16.13, Tablas 2.16.1–3 en p.133–134),
§2.17 pp.136–142 (ecs. 2.17.1–2.17.12, Tablas 2.17.1–3 en pp.140–141).
Transcripción previa en `docs/investigacion/datos-verificacion/fronteras-blair1996.csv`
(9 casos: 5 outflow + 4 inflow), cotejada aquí contra las tablas impresas.

### Sistema GPB de outflow (§2.16)

Funciones de propiedades (definidas por el uso en ecs. 2.16.1–2.16.11 y
verificadas numéricamente contra a₀₁ y P_s2 publicados):

- `G5 = 2/(γ−1)`, `G7 = 2γ/(γ−1)`, `G17 = (γ−1)/(2γ)`
- `X = (p/p₀)^G17`, `a = a₀·X`, `T₀₁ = T₁/X₁²`, `ρ ∝ X^G5`, `p/p₀ = X^G7`
- Superposición en estación 2: `X_s2 = X_i2 + X_r2 − 1`; velocidad de partícula
  `c_s2 = G5·a₀₂·(X_r2 − X_i2)` (signo outflow; en inflow §2.17 es
  `G5·a₀₂·(X_i2 − X_r2)`).

Ecuaciones (incógnitas X_r2, X_t, a₀₂, c_t): continuidad 2.16.8, primera ley
throat→estación 2 (2.16.9), primera ley cilindro→throat (2.16.10) y momento
2.16.11. **Rama ahogada (§2.16.1):** Blair *elimina la ecuación de momento* y
la reemplaza por c_t = a₀₁X_t (M_t=1, ec. 2.16.12) con la razón crítica
p_t/p₁ = (2/(γ+1))^(γ/(γ−1)) (ec. 2.16.13); resuelve solo continuidad + 2.16.9.
Verificación propia: con los valores publicados del caso 1 (ahogado),
`A₂(p_t−p_s2) ≈ 116 N` frente a `ṁ(c_t−c_s2) ≈ 2,3 N`: el momento **no** se
satisface en la rama ahogada de GPB (residuo ≈113 N), mientras que en los
casos subsónicos 3–5 sí se satisface (≤0,3 N). Es una decisión de modelado
documentada por Blair ("replaces two of the four equations", p.133), no un
error de transcripción.

### Sistema GPB de inflow (§2.17)

Hipótesis: velocidad en cilindro cero (ec. 2.17.1) y p_t = p₁ en subsónico
(ec. 2.17.2; disipación total throat→cilindro sin recuperación de presión).
Incógnitas X_r2 y c_t: continuidad 2.17.8 y primera ley 2.17.9. Rama sónica
§2.17.1 (ecs. 2.17.11–12) no ejercitada por ningún caso de la tabla
(M_t ≤ 0,921).

### Convenciones y constantes

- Razones de presión relativas a p₀. Los caudales publicados fijan
  **p₀ = 101325 Pa** (1 atm): con p₀ = 10⁵ Pa el replay GPB erra +1,3 % en
  masa; con 101325 Pa, ≤0,25 % en los 9 casos (`gpb_boundary.py`,
  `p0-results.csv`).
- Propiedades por pureza (p.134): aire γ=1,40, R=287 J/kgK; escape
  γ=1,36, R=300 J/kgK. Todos los casos de tabla tienen pureza 0 o 1 (sin
  mezcla intermedia).
- Cd entra como área efectiva `A_teff = Cd·A_t` en continuidad (Cd=Cc·Cs).
- **Naturaleza de los datos:** los 9 casos son `published_simulation`
  (salida del propio método GPB), no mediciones de banco. Sirven para
  verificar aritmética/convenciones, nunca como validación experimental.

### Resultado del replay GPB independiente (`gpb_boundary.py`)

Los 9 casos se reproducen con error en caudal másico ≤0,25 %, en presiones
≤0,03 %, en M_t ≤0,5 % (la mayor desviación es M_s2 del caso ahogado 1,
+1,1 %, con solo 2 cifras significativas publicadas: 0,025). Incluye la
sensibilidad de propiedades que Blair destaca: caso 1 (escape) vs caso 2
(aire), mismo resto de entradas: ṁ 3,54 vs 3,66 g/s (+3,4 %).

### Lado Dino en P0 (`DinoBench boundary`, `p0-dino-results.csv`)

Se impone el estado de superposición publicado (p_s2, T_s2, c_s2) como celda
de ducto y el cilindro como reservorio en reposo; `PortBoundary.DirectionalFlux`
(GasEquation de 1 especie: aire γ=1,40, R=287) resuelve garganta/caudal:

| Caso | ṁ Dino | ṁ GPB | error | p_t Dino/GPB | M_t Dino/GPB | Régimen Dino |
|---|---|---|---|---|---|---|
| Out 1 (escape) | 3,651 | 3,54 | +3,1 % | 2,641/2,676 | 1,000/1,0 | Jet (ahogado) |
| Out 2 (aire) | 3,651 | 3,66 | −0,25 % | 2,641/2,641 | 1,000/1,0 | Jet |
| Out 3 (escape) | 88,65 | 85,7 | +3,4 % | 1,308/1,319 | 0,691/0,69 | Step |
| Out 4 (escape) | 70,55 | 68,1 | +3,6 % | 1,539/1,546 | 0,478/0,48 | Step |
| Out 5 (escape) | 97,35 | 94,3 | +3,2 % | 1,013/1,025 | 0,945/0,945 | Step |
| In 1 / 3 / 2 / 4 (aire) | 36,01/21,04/57,31/59,98 | 36,0/21,1/57,3/60,0 | ≤0,3 % | 0,650/0,650 | = GPB ±0,001 | Contraction |

- El sesgo +3,1…3,6 % en los casos de escape es exactamente el efecto de
  propiedades de Blair (+3,4 % caso 2 vs 1) al usar aire en vez de
  γ=1,36/R=300: **diferencia de formulación/termoquímica declarada**, no un
  error de la frontera. Dino no tiene un modo GPB de propiedades constantes
  por pureza; su gas real (1 o 7 especies) representa escape con otra
  composición/γ(T).
- Régimen ahogado y M_t correctos, incluida la distinción garganta/sección
  mezclada (Jet vs Step de ports-v4).
- **Inversión:** ningún caso de tabla invierte el flujo. Sondas Dino
  propias: cilindro 0,9 bar con onda incidente de compresión en ducto →
  flujo hacia el cilindro (FlowFromReservoir=false, Contraction);
  cilindro 1,2 bar con succión incidente → outflow ahogado (Jet).
  La inversión queda cubierta como régimen, sin referencia GPB publicada.

## P1 — Banco QUB-SP (§2.19, pp.170–179; Figs. 2.26–2.33)

### Aparato (p.171, Fig. 2.26)

- Recipiente («cilindro») rígido de hierro fundido, **912 cm³**, hasta 10 bar
  y 500 °C, calefactor eléctrico (H), válvulas de carga (V).
- Lumbrera (P) de **Ø25 mm**; placa corredera de acero con agujero Ø25 mm
  actuada por cilindro neumático de impacto (S); movimiento registrado con
  peine de paso 2 mm + fotodetector infrarrojo. Amortiguador (D) tras el cierre.
- «A typical port opening lasts for 0.008 second» — valor típico, **no** la
  ley de apertura de estos dos ensayos. La ley registrada con el peine no se
  publica en el libro (remite a la tesis de Kirkpatrick [2.41]).
- Tubo recto de aluminio de **5901 mm × Ø25 mm interior**, extremo abierto a
  la atmósfera. Transductores de presión rápida en cilindro, estación 1 a
  **317 mm** del plano de lumbrera y estación 2 a **3691 mm**.

### Cd de la lumbrera (Fig. 2.27, p.172)

Superficie medida en flujo estacionario con aire: Cd frente a razón de
presiones cilindro/ducto (0,50–3,00) y relación de áreas puerto/ducto (0–1).
Rango aproximado 0,70–0,98 con depresión pronunciada (Cd≈0,70) en apertura
parcial y razón ≈1,1–1,3. Es una superficie 3D impresa: no digitalizable con
fiabilidad desde el papel; se usa como rango de sensibilidad (0,75–0,95) y
como evidencia de que Cd constante es una aproximación.
Blair advierte además (Ap. A2.3) que los Cd «tradicionales» Cdis/Cdi no son
intercambiables con el Cda de su modelo (diferencias hasta ~20 %): el Cd de
Fig. 2.27 es tipo Cda. El contrato ports-v4 de Dino es distinto; en este
banco Cd actúa como multiplicador de área efectiva (`DirectionalFlux`).

### Ensayos de tubo recto (§2.19.2)

| Magnitud | Outflow (i) | Inflow (ii) |
|---|---|---|
| Estado inicial cilindro | aire, 1,5 bar, 293 K | aire, 0,8 bar, 293 K |
| Tubo inicial | atmósfera | atmósfera |
| m_final/m_inicial medido | **0,866** (= calculado GPB) | **1,311** (calculado 1,308) — ver inconsistencia abajo |
| Pico estación 1 | 1,308 medido (1,307 calc.), t=0,00384 s | 0,864 medido (0,859 calc.), t≈0,004 s |
| Pico estación 2 | 1,290 medido (1,273 calc.) | 0,871 medido (0,876 calc.) |
| Retorno a estación 1 | t=0,0382 s (mínimo ≈0,74 en Fig. 2.29) | t=0,0383 s (máximo ≈1,19 en Fig. 2.32) |
| Cierre de lumbrera (Figs. 2.28/2.31) | ~0,008 s | ~0,0065 s (curva de cilindro plana desde ahí) |

Las Figs. 2.28–2.33 superponen trazas **medidas** y **calculadas GPB**
(casi coincidentes; Blair indica las diferencias discernibles con flechas).
En el texto (p.174): «no wave action impinged on the port» durante el
vaciado/llenado — el cilindro intercambia masa solo a través de la frontera
§2.16/2.17, sin retorno de ondas dentro de la ventana de apertura.

### Inconsistencia interna detectada en el inflow (nuevo hallazgo)

Con llenado adiabático (1ª ley: m₁cᵥT₁ = m₀cᵥT₀ + (m₁−m₀)cₚT_in, T_in=293 K):

- Si m₁/m₀ = 1,311 ⇒ T₁ = 320,8 K ⇒ p₁ = 1,148 bar.
- La Fig. 2.31 muestra p₁ final ≈ 0,905 bar (plano desde ~6,5 ms), que
  correspondería a m₁/m₀ ≈ 1,09 (adiabático) o 1,13 (isotermo).

Ambas no pueden ser ciertas: la razón de masas del texto (1,308/1,311)
exigiría T_in efectiva ≈ 89 K. Hipótesis: transposición tipográfica
(1,131/1,108) o definición de la razón contra otra referencia. Tratamiento
en este estudio: la **traza de presión (Fig. 2.31) es la evidencia primaria**;
la razón 1,311 se registra como `reported_measurement` no conforme y **no**
se usa como criterio de ajuste. El outflow sí es internamente consistente:
0,866^1,4·1,5 = 1,227 bar = lectura de la Fig. 2.28 (≈1,23).

### Digitalización de trazas (`digitize_traces.py`)

Figs. 2.29 (estación 1, outflow) y 2.32 (estación 1, inflow) a 300 dpi:
detección de caja de ejes, calibración por marcas (ajuste lineal), seguimiento
de la tinta con predicción de pendiente. Salidas:
`fig229-station1-outflow-digitized.csv`, `fig232-station1-inflow-digitized.csv`
(nudos cada 0,5 ms; σ_ratio = 0,01, σ_t = 0,2 ms).

Validación cruzada con el texto: Fig. 2.29 → pico 1,316 @ 3,81 ms
(texto: 1,308 @ 3,84 ms) y mínimo de retorno 0,739 @ 38,0 ms (texto: retorno
a 38,2 ms); Fig. 2.32 → mínimo 0,863 @ 3,54 ms (texto: 0,864 @ ~4 ms) y
máximo de retorno 1,185 @ 38,2 ms (texto: 38,3 ms). La traza extraída es la
**superposición** medido+calculado de la figura (no separa ambas curvas
donde coinciden); se declara como `digitized` de la superposición impresa.
