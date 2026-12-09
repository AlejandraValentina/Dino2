# Ficha independiente — Cartwright 125 cm³ (Blair 1996, §5.5.2, pp.394–402)

Motor de competición de 125 cm³ descrito por Cartwright [Blair ref. 4.35],
simulado por Blair con escape «A2». Fuente: B96 §5.5.2 (PDF idx. 413–420),
§§5.2/5.4 para fricción y lumbreras, Fig. 5.7 para el escape.
Categorías: **measured** (en el libro, con marcador), **spec** (especificación
publicada), **assumed-Blair** (hipótesis del autor), **unknown** (no publicado),
**derived** (derivación propia, indicada).

## Geometría y tiempos (spec)

| Parámetro | Valor untreated | Categoría |
|---|---|---|
| Diámetro × carrera | 56 × 50,6 mm (Vd=124,6 cm³) | spec |
| Biela | 110 mm | spec |
| CR atrapada (válvula arriba) | 9,0 | spec |
| CR geométrica (derivada, V(EVO)/8) | 17,71 (Vc=7,46 cm³) | derived («cartwright-geometria-derivada.csv») |
| CR de cárter | 1,35 → V_carter,mín=356 cm³ | spec → derived |
| Apertura escape (EVO) | 81° ATDC → recorrido 24,23 mm, altura 26,37 mm | spec → derived |
| Apertura transfers (TPO) | 115° ATDC → recorrido 38,99 mm, altura 11,61 mm | spec → derived |
| Escape | irregular: ancho 40→53→40 mm en los 10 mm superiores, luego 40 mm paralelo (Fig. 5.1b) | spec (forma exacta del bulbo: **unknown**) |
| Transfers | 6 lumbreras «regulares», ancho total 80,4 mm, radios 1 mm (Fig. 5.1a) | spec |

## Admisión (spec)

- Carburador de guillotina Ø38 mm, sin venturi, C_thr,máx=1.
- Láminas: 6 pétalos de fibra de vidrio de 38×22,7×0,42 mm; lumbreras en bloque
  32×19,6 mm (r=1 mm), inicio a 4 mm del empotramiento; semiángulo de bloque
  23,5°; entrada al bloque 38×38 mm (r=19 mm); tope de punta a 13 mm sobre la lámina.
- **Material (E, ρ, amortiguamiento): unknown** en §5.5.2 (§6.3.2 remite a
  Fleck et al. [1.13] sin dar la tabla en el libro). Rigidez equivalente: derivada
  de viga de los datos geométricos (sensibilidad obligatoria).
- Longitud del tracto de admisión: **unknown** (solo croquis Fig. 5.5).

## Escape A2 (spec, Fig. 5.7; L₁…L₇ y d₁…d₇ en p.395)

L = [83, 189, 209, 65, 78, 205, 250] mm; d = [37,5, 48,5, 100, 116, 116, 21, 21] mm.
Interpretación (difusor en dos tramos + belly): header paralelo Ø37,5×83 mm
(texto p.397 lo confirma), difusor hasta Ø116 en 189+209+65=463 mm con quiebres
en Ø48,5 y Ø100, belly Ø116×78 mm, cono trasero Ø116→21 en 205 mm, stinger
Ø21×250 mm. Dino `ExpansionChamber` admite un solo difusor lineal: se aproxima
linealmente 37,5→116 en 463 mm (**aproximación documentada**; la distribución
de reflexiones del difusor real en dos pendientes no se reproduce).

## Válvula de escape (spec parcial)

Válvula de control de altura de lumbrera. Completamente levantada a 9500 rpm
(p.396); posición a 8800 rpm desconocida (por eso Blair omite el punto calculado
a 8800 rpm). **A 11740 rpm: completamente levantada** → EVO=81° ATDC, CRatrap=9.
Este es el único régimen de presión instrumentado (Figs. 5.32–5.33), y el elegido.

## Combustión, combustible, térmica, fricción

| Parámetro | Valor | Categoría |
|---|---|---|
| Combustible | gasolina de aviación (§4.3.6), AFR 11,5 | spec (propiedades: no isoctano Dino) |
| Encendido | 20° BTDC hasta 11500, retardo lineal a 14° BTDC a 12300 → **18,2° BTDC a 11740** | spec → derived |
| Retardo de ignición | 12° | assumed-Blair (modelo GPB Fig. 4.7e) |
| Duración de combustión | 41° | assumed-Blair |
| Vibe | a=5,25, m=1,25; Cburn=0,85 | assumed-Blair |
| Barrido | YAM14 (K₀K₁K₂ de Fig. 3.16) | **assumed-Blair, no medido en este cilindro** (p.395) |
| Temperaturas de pared | cilindro 200 °C, cárter 80 °C, admisión 30 °C, transfers 100 °C, escape 350 °C | assumed-Blair (p.395) |
| Fricción | Eq. 5.4.2 motocicletas: fmep = 105·L_st·N (la cita «5.4.1» de p.395 es cruzada; 5.4.1 es industrial 150·L·N) | spec (correlación) |
| Cd de escape | Figs. A2.4–A2.7 (mapas medidos, no transcritos en este estudio) | measured en la fuente, **unknown aquí** |
| Cd de láminas / transfers | no publicados para este motor | unknown |

## Observables medidos disponibles (y qué NO es medición)

- Fig. 5.28: potencia (eje dcho., kW) y BMEP (eje izdo., bar) **medidos**
  (marcadores llenos) y calculados GPB (huecos) 8000–13000 rpm. A 11740 rpm
  (interpolación entre marcadores): ≈26,0±0,7 kW, ≈10,4±0,2 bar. 
- Fig. 5.29: DR/TE/CE medidos y calculados; a 11740: DR≈1,13±0,03,
  TE≈0,68±0,03, CE≈0,77±0,03 (lectura de marcadores, σ=lectura).
- Fig. 5.30: temperatura media de escape en mitad del tubo, medida vs calculada.
- **Fig. 5.32 (11740 rpm): presión de escape MEASURED @transdutor a 100 mm del
  plano de lumbrera; CALCULATED @transdutor; CALCULATED @puerto** (¡no usar la
  del puerto como medición!). Succión ~0,45@~175°, plugging ~2,0@~255°, EC=279°.
- **Fig. 5.33 (11740 rpm): presión de cilindro MEASURED y CALCULATED** en
  expansión y compresión. Blair: el pico calculado va 1° adelantado y 5 bar
  por encima del medido («ignition may be too advanced, or burn period too short»).
- Figs. 5.31/5.34/5.35: **solo simulación** (sensibilidad de válvula, mecanismo
  de carga, movimiento de láminas). No son banco independiente.

Digitalización: `cartwright-digitized.csv` (nudos manuales de la traza gruesa
MEASURED @transdutor de la Fig. 5.32, σ_ratio≈0,08, σ_ángulo≈3°, desde render
300 dpi; método declarado en 02-informe.md). Escalares de Figs. 5.28/5.29/5.33
en la misma ficha según tabla superior.

## Caso ejecutable (base congelada, ver `build_cartwright.py`)

Configuración Dino de un punto a 11740 rpm con: geometría spec; lumbreras con
`widthProfile` de escape; escape A2 con difusor linealizado; pared de escape/
admisión con temperaturas de Blair y rugosidad 10 µm (hipótesis declarada);
Hohenberg único a 473 K (Dino histórico — Annand de Blair no implementado);
Vibe a Blair traducido a duración en grados + BurnFraction 0,85 (a=5,25→a_Dino
6,908 normalizado: diferencia de formulación); fricción Blair1996 (105·S·N);
barrido homogéneo histórico (freshExtractionRatio=1) en sustitución del
YAM14 asumido por Blair; Cd desconocidos como hipótesis explícitas
(láminas 0,70, transfers 0,73, escape 0,75) con sensibilidades separadas.
Ningún parámetro se ajusta contra Figs. 5.28–5.33 en el caso base.
