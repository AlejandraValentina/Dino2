# Etapa de desarrollo físico 2T — geometría, dominio operativo y coeficientes de descarga

Continúa `c34ba5f` (P2/P3: fricción de conductos y boca de escape descartadas
como causas dominantes del déficit del X30; predicción Cartwright congelada
17,82 kW recortando la especificación). Esta etapa resuelve los topes de
dominio, la geometría de escape segmentada, el contrato Cda de Blair A2.3 y la
investigación de láminas dinámicas. El barrido queda histórico
(`freshExtractionRatio=1`, homogéneo) en todos los casos de motor: su
integración es posterior (Codex). Nada se ajusta contra potencia medida.

Commits por subsistema: `6827761` (dominio), `5a7c093` (escape segmentado),
`97e7e5a` (lámina modal), `e65e3b2` (mapa Cda), `d5b26a0` (diagnóstico piloto).

## 1. Dominio operativo — origen de cada restricción

| Guarda histórica | Valor | Origen | Nueva guarda | Justificación |
|---|---|---|---|---|
| CR geométrica 2T ≤ 16 | spec 17,71 | Límite de configuración compartido con 4T (`FourStroke/Configuration.cs:107`), sin base física para 2T | 4–25 solo en `TwoStroke.Validate` (4T intacto, probado) | Con EVO a 81° ATDC la CR geométrica supera largamente la atrapada (17,71 vs 9,0). El volumen de cámara es positivo para toda CR>1; 25 mantiene los estados de compresión dentro del dominio termodinámico 200–6000 K |
| Garganta láminas ≤ 0,002 m² | spec 0,0037632 | Límite arbitrario de configuración (bloque monopétalo histórico) | ≤ 0,01 m² | 6 pétalos de 32×19,6 mm. El flujo real sigue limitado por garganta, cortina y área del conducto de admisión (Ø38 mm), no por la cota |
| Perímetro ≤ 0,4 m | spec 0,6192 | Idem | ≤ 1,5 m | 6×2×(32+19,6) mm |
| Tope ≤ 0,012 m | spec 0,013 | Idem | ≤ 0,03 m | Tope de punta a 13 mm (B96 §5.5.2) |
| φ oxidación parcial ≤ 1,3 | AFR 11,5 → φ=1,307 | Cota de la semilla de investigación sin derivación | φ ≤ 25/17 = 1,4706 | El reparto de oxígeno deficitario asigna CO primero: déficit = 25−2·O₂/fuel ≤ 8 mol O equivale exactamente a φ≤25/17, con CO₂≥0 y sin asignar H₂. Más allá el reparto CO/H₂ no está determinado por la semilla y el balance no cierra con las 7 especies |

Verificación (`--2t-physical-domain`): la configuración con valores spec
valida; CR=25 valida y 25,01 rechaza; el validador 4T sigue rechazando 17,71;
productos ricos a AFR 11,5 conservan C/H/O/N a 1e-12, con CO>0, H₂=0 y
fuel/O₂ consumidos; en el borde φ=25/17 las especies son ≥0 y la inversión de
temperatura cierra. La cota 4T `AFR ≥ AFRstoich/1,3` no se tocó: ampliar la
semilla compartida no cambia el dominio 4T por configuración.

## 2. Escape segmentado (geometría A2)

`ExpansionChamber` admite `DiffuserSegments`/`ConeSegments` opcionales
(tramos lineales en diámetro, orden de flujo). Nulos ⇒ comportamiento
histórico byte a byte. La validación exige suma de longitudes = total
declarado y último diámetro = sección siguiente; los bordes de tramo son
nudos de malla (integración exacta de cada frustum). Revisión de modelo:
`-expansion-segments-v1`.

A2 (B96 Fig. 5.7): header Ø37,5×83 mm; difusor en tres tramos
(189 mm→Ø48,5; 209 mm→Ø100; 65 mm→Ø116); belly Ø116×78 mm; cono trasero
Ø116→21 en 205 mm; stinger Ø21×250 mm. Verificado: diámetros en juntas,
continuidad, volumen analítico por frustums contra volumen de malla a 32 y
64 celdas (error <1e-7 relativo), equivalencia con el cono único legacy
fuera del difusor, round-trip JSON. En el X30, dividir el difusor lineal en
dos tramos sobre el mismo perfil reproduce la potencia a 1e-10 relativo.

## 3. Coeficientes de descarga — contratos explicitados

| Coeficiente | Definición | Contrato Dino |
|---|---|---|
| Cdis | ṁ/ṁ_isentrópica de tobera (A2.3.2) | Mapa `ports-v4-equivalent-capacity-v1` (referencia = área, presión estática en plano mezclado) |
| Cdi | ṁ/ṁ_GPB ideal no isentrópico (A2.3.3) | Ninguno directo: es salida de reducción, no entrada de simulación |
| Cda | Aeff/At iterado para que el replay GPB reproduzca ṁ (A2.3.4) | **Nuevo** `BlairCdaMap` + `PortBoundary.BlairCdaFlux`: prescribe Aeff=Cda·At dentro del flujo ports-v4 e itera P en el estado mezclado aceptado |
| Cd escalar Dino | Multiplicador de área geométrica en el solver de puerto | Histórico intacto; fallback señalizado si falta un sentido en el mapa Cda |
| Área prescrita | Fracción de área a presión de pared cerrada | `ports-v4-prescribed-area-v1` (sin cambios) |

`BlairCdaMap` lleva curvas Cda(P) por k=At/Ap y sentido (forward P≥1,
reverse P≤1), interpolación bilineal dentro del casco medido y política
explícita fuera: `Throw` por defecto; `Plateau` (opt-in) mantiene el valor
medido más cercano y lo señaliza en la traza (`MapOutOfDomainSamples`).
Validación acota los mapas Cda a la lumbrera de escape: no se publican mapas
de transfers ni de láminas para este motor y no se inventan.

Datos: `blair-a23-cda-digitized.csv` (Figs. A2.4–A2.7, 8 curvas, lecturas
manuales σ_Cda≈0,01 desde el PDF de Blair 1996, pp.209–210), generado a JSON
por `cd_maps.py` con SHA-256 del CSV. Banco estacionario `cd_bench2.py`
(replay GPB de `cd_bench.py`): Cdi implícito desde Cda contra Cdi
digitalizado, n=27, media 2,05 %, mayoría ≤3 %; un punto cerca del inicio de
estrangulamiento (k=0,824, P=1,24) salta de rama en el replay (−13 %,
documentado, no suavizado). El Cdis implícito difiere de Cda hasta −43 %
(P=3, k=0,127): copiar Cda en un mapa ports-v4 introduciría ese error.
La frontera ports-v4 en sí está verificada contra GPB en P0 (≤0,3 % aire).

En el caso D la traza muestra MapCd entre 0,595 y 0,969 (media 0,679) con
plateau señalizado en el 79 % de las muestras (k>0,824 a plena apertura y
P más allá de cada curva en blowdown estrangulado). Es una extrapolación
explícita y contada, no una medición: el casco medido no cubre k≈1,01 ni
P de blowdown, y el manual de pruebas SAE 952138 no está en el libro.

## 4. Láminas dinámicas — derivación, banco aislado y cálculo acoplado

Parametrización histórica del caso dynreed: área de presión = área en planta
del puerto (6,27e-4 m²). Derivación modal correcta (primer modo de voladizo,
normalización en punta): Aeff = ancho·∫puerto φ dx = **2,53e-4 m²** para la
franja 4–36 mm. Con el área en planta, la alzada de equilibrio a Δp=10 kPa
era 41 mm (3× el tope); con la modal, 15 mm a 10 kPa y 9,8 mm a la Δp media
de diseño de Blair (6,4 kPa, Eq. 6.3.5): el pétalo trabaja contra el tope
solo cerca del máximo, como en el diseño real. `ReedLeaf.ModalEffectivePressureAreaM2`
implementa la integral; material de Fleck vía Blair §6.3.2 (E=21,5 GPa,
ρ=1850 kg/m³; f₁ exacta 160,2 Hz = Prog.6.4; modelo reducido 162,4 Hz).
Además `PetalCount` (defecto 1) totaliza trabajo de presión, disipación,
impactos y energía almacenada sobre los 6 pétalos idénticos en simulador,
acople de conducto, multicilíndrico y observable de calibración; la dinámica
por pétalo no cambia.

Banco aislado (`reed_bench.py`, + tests C#): ∫φ=0,39150, ∫φ²=0,25 exactos;
deflexión modal por franja contra integral de carga unitaria de viga:
cociente 1,050 (6,4 kPa y 10 kPa); decaimiento libre sin creación de energía
y contacto inelástico en asiento/tope; forzado periódico a 196 Hz: cierre
período-1 de 6e-6 m (RK4 fino) y 6e-5 m (Heun a 0,5°). El oscilador aislado
converge a período-1.

Cálculo acoplado (piloto estequiométrico del caso E, `ReedBench` por ciclo):
**período-2 exacto** — residuo a 1 ciclo constante 0,12087 desde el ciclo
~115, residuo a 2 ciclos ~1e-14, pérdidas por impacto alternando
2,85e-2 / 5,5e-5 J, residuales de energía ~1e-12 J. Sensibilidad
(`runs/reed-history-epilot.csv` y tabla en el texto de entrega): persiste
con paso 0,1° (0,1182), RK4 (0,1179), malla 32/128 (0,2477); cambia con
ζ=0,2 (0,662, dominante velocidad) y con PetalCount=1 (0,800); **converge a
período-1 con tracto de admisión de 0,30 m** (10,55 kW, 54 ciclos). La
parametrización histórica R0 da residuo 1,262 con dominante velocidad de
lámina ya a 150 ciclos.

Clasificación: oscilación física del sistema acoplado reducido
(pétalo 162 Hz forzado a 196 Hz, contacto en asiento/tope y realimentación
acústica del tracto de admisión), no inestabilidad numérica (invariante a
paso/integrador/malla, energía conservada, período-2 a precisión de máquina).
Agravantes de parametrización: longitud de tracto inventada (0,15 m; en el
libro solo hay croquis Fig. 5.5) y amortiguamiento ζ=0,05 asumido (el libro
no lo publica). Conclusión para el caso E: la mecánica de lámina queda
verificada en aislado, pero el punto de motor no es periódico bajo las
hipótesis documentadas y no se presenta potencia para E/F con lámina
dinámica. Se corrigió además la pérdida del diagnóstico del piloto de
oxidación (`EstablishOxidationStart` descartaba el historial; `d5b26a0`).

## 5. Cartwright 125 @11740 rpm — campaña A–F

Configuración reproducible en `build_cartwright.py` (ficha de Blair §5.5.2;
válvula de escape levantada; barrido histórico). Resultados completos,
trazas y balances en `cartwright-results.csv` y `runs/`:

| Var | Pot. eje kW | BMEP bar | DR | TE | CE | Masa fresca atrap. g | Pico p bar / T K | Estado |
|---|---|---|---|---|---|---|---|---|
| A histórica (topes) | 17,82 | 7,31 | 0,900 | 0,570 | 0,565 | 0,0896 | 67,5 / 2584 | periódico 59 cyc |
| B + dominio spec | 15,96 | 6,54 | 0,874 | 0,552 | 0,505 | 0,0803 | 67,6 / 2585 | periódico 94 cyc |
| C + escape segmentado | 13,04 | 5,35 | 1,159 | 0,362 | 0,420 | 0,0667 | 53,9 / 2535 | periódico 39 cyc |
| D + mapas Cda | 13,04 | 5,35 | 1,154 | 0,365 | 0,421 | 0,0670 | 54,3 / 2535 | periódico 39 cyc |
| E + lámina dinámica | — | — | — | — | — | — | — | NoConvergido período-2 (0,121) |
| F = C+D+E | — | — | — | — | — | — | — | NoConvergido (0,188) |
| R0 diagnóstico | — | — | — | — | — | — | — | NoConvergido (1,262) |
| Medido (Figs. 5.28/5.29) | ≈26,0 | ≈10,4 | ≈1,13 | ≈0,68 | ≈0,77 | — | — | — |

Errores de balance masa/energía/marcador ≤1e-12 J / 1e-18 kg en las
variantes periódicas. Trazas contra digitalizado: escape @100 mm RMSE
0,44–0,47 en todas (sesgo ≈−0,25); cilindro en expansión sesgo −12,8 (A) a
−15,9 bar (C/D): misma firma que antes. Lectura por factor, sin ajuste:

- **B−A (−10,5 %)**: CR geométrica 17,71, láminas spec y AFR 11,5 conjuntas
  bajan entrega y atrapamiento en el modelo histórico.
- **C−B (−18,3 %)**: el difusor A2 real (arranque lento 1,67°, luego 7°)
  pega peor con este barrido: sube DR a 1,16 pero TE colapsa a 0,36 (más
  cortocircuito, menos masa atrapada, pico de presión 67,6→53,9 bar). La
  linealización anterior era, en este modelo, accidentalmente favorable.
- **D−C (−0,01 %)**: los mapas Cda medidos cambian caudales locales
  (MapCd 0,60–0,97) pero no la potencia: con barrido homogéneo histórico el
  atrapamiento está limitado por el cierre de barrido, no por el área de
  escape. Confirmación independiente de la prioridad de barrido.
- **E**: sin punto periódico (§4); F hereda el fallo. La combinación
  físicamente justificada y periódica es **D (= C + mapas Cda)**.

## 6. Contraste X30 Senior/Junior

Sin mapas del Cartwright ni geometría A2 ajena (`x30-results.csv`): Senior
fig9 a 8500/11500/13500 rpm = 7,83 / **13,15** / 9,61 kW, idénticos al
factorial anterior (sin regresión por los cambios de dominio, que no le
afectan). Junior fig9 (con restricción de stinger): 5,94 / 7,56 / 6,50 kW.
Equivalencias: difusor segmentado sobre el mismo perfil lineal ⇒ potencia
idéntica a 1e-10; malla de escape 32→64 celdas: −1,24 % (sensibilidad de
malla ya conocida). Balances ~1e-12 J en todos los puntos.

## 7. Aceptación y regresión

- `--2t-physical-domain` (nuevo): dominio, termoquímica rica, A2,
  lámina modal, contrato Cda en ambos sentidos, conservación y JSON.
- `--stage15-local`: pasa tras cada subsistema (mapas Cd ports-v4,
  transfers 1D, pared de celda, Anderson, trabajo distribuido de lámina).
- Bancos independientes reutilizados: P0 GPB (frontera), replay GPB
  estacionario para Cda (`cd_bench2.py`), banco aislado de lámina.
- Compatibilidad: configuraciones previas sin cambios de significado
  (segmentos nulos, PetalCount=1 por defecto no serializado, phi≤1,3 sigue
  válido, Cd escalar intacto, 4T sin tocar).

## 8. Listo para integrar barrido (Codex)

1. Dominio operativo completo para motores de competición (CR 17,71,
   AFR 11,5 con oxidación parcial conservativa hasta φ=1,47).
2. Escape multi-tramo A2 con nudos de malla y volumen exacto.
3. Contrato `BlairCdaMap` (k, P, sentido, dominio honesto) acoplado a
   ports-v4; mapas A2.4–A2.7 digitalizados con procedencia y SHA-256.
4. Lámina modal derivada (área modal + PetalCount) verificada en aislado.
   El punto acoplado con tracto de admisión corto es período-2: la
   integración de barrido no debe depender de un punto periódico de
   lámina dinámica sin revisar longitud de tracto y amortiguamiento
   (ambos no publicados para este motor).
5. Sin tocar: cierre de barrido histórico (todas las comparaciones de esta
   etapa lo mantienen), bancos termodinámicos de Blair, modelo 4T, V4.

## 9. Limitaciones abiertas

- Plateau Cda fuera del casco medido (k>0,824 y P altos) es hipótesis
  señalizada; se requieren los datos SAE 952138 completos para eliminarla.
- Lámina dinámica: ζ y longitud de tracto de admisión no publicados;
  f₁ forzada cerca de resonancia por diseño (Blair §6.3.2).
- Combustible de aviación a AFR 11,5 modelado como iso-octano; Vibe de
  Blair traducido a duración/BurnFraction como en el caso congelado.
- Rugosidad de conductos 10 µm y temperaturas de pared son hipótesis
  declaradas de la ficha; longitud de admisión 0,15 m no publicada.
- El déficit restante frente a medición (TE 0,36–0,57 vs 0,68; potencia
  −31 % a −50 %) queda atribuido al cierre de barrido histórico, fuera de
  alcance de esta etapa por diseño experimental.
