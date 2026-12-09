# P2/P3 — Informe: fricción de pared, boca de escape, Cartwright 125 y Cd

Continúa P0/P1 (`evidence/blair-gas-dynamics-validation/`, commit 3281004).
Método: bancos aislados primero (MouthBench, replay GPB), después factorial
controlado en motor (un factor cada vez, modelo histórico de barrido salvo
donde se indica). Nada se ajusta a la curva que se usa para evaluarlo.

## A. Fricción de pared (`DuctWall`) en X30 Senior — `results.csv`, `transfers-results.csv`

Config histórica (fig9, homogéneo, `freshExtractionRatio=1`), pared adiabática
(T_ pared nula: solo fuente de momento por fricción, sin transferencia de calor
en conductos). Serie temporal de presión en cara de escape extraída de la traza.

| Factor | ΔP eje 8500 | ΔP 11500 | ΔP 13500 | Δ masa atrapada |
|---|---|---|---|---|
| Escape 0→50 µm | −0,02 % | +0,27 % | +0,25 % | ≤+0,16 % |
| Admisión 0→50 µm | −0,11 % | −0,41 % | −0,41 % | ≤−0,32 % |
| Ambos (20 µm) | −0,12 % | −0,09 % | −0,11 % | ≤0,11 % |
| Transfers 1D 0→50 µm (config. root-cause) | — | −0,25 % | −0,15 % | ≤0,18 % |

La presión en cara de escape casi no cambia (p. ej. a 11500 rpm el máximo
tardío 172,8→173,3 kPa y su ángulo 252,1° invariable). Periodicidad y cierres
de masa/energía se mantienen (error periódico ≤1,9e-4, balances ~1e-12 J).
**La ausencia de fricción de pared no explica el error del X30** (−38…−47 %):
su efecto físico es ≤0,4 % en potencia. En QUB-SP (tubo de 5,9 m) la fricción
sí era necesaria para el decaimiento entre estaciones; en el escape de 0,85 m
del X30 su recorrido es demasiado corto para mover la onda de retorno.

## B. Boca de escape — auditoría y factorial

Modelos existentes y dominio (ver `ReactiveRadiationBoundary.cs`,
`LowFrequencyRadiationLoad.cs`, `RadialMouth.cs`, `ReservoirBoundary.cs`):

- **Reservorio de presión:** nodo de presión lineal (reflexión −1), sin
  corrección de extremo ni resistencia de radiación dependiente de frecuencia.
  Espectro incorrecto a ka moderado; fase de retorno sin δ.
- **Radiación reactiva (lineal):** carga de 1 polo (Z=Ls/(1+sL/R)) con
  corrección 0,6133a (sin brida) / 0,8216a (con brida). Dominio explícito
  ±1 % en Δp/p, u/c y T/Tb. **Sonda ejecutable** (`mouth-reactive-probe.txt`):
  acepta Δp/p ≤1 %, rechaza 5 %, 30 %, 100 % y T+30 %. En X30: los 3 regímenes
  caen en OutsideDomain. **Inaplicable a ciclos encendidos**; útil solo para
  acústica motorizada de baja amplitud (como en stage15).
- **Radial cuasi-esférica:** malla FV exterior en simetría esférica con collar
  inercial (δ=0,6133a por defecto, radio lejano 8a). No lineal, válida a gran
  amplitud. Coste: ~10× el reservorio (30k pasos vs 2,3k en QUB-SP; 107–122 s
  vs ~12 s en X30) por las celdas exteriores pequeñas.
- **Corrección de extremo:** en reservorio no existe; en radial el parámetro
  EndCorrectionRatio (0,5–1,0 a) apenas mueve el retorno QUB-SP
  (0,670–0,672 de mínimo, 38,4–38,5 ms): la diferencia radial-vs-reservorio
  (0,670@38,47 ms vs 0,736@37,99 ms; medido ≈0,74@38,2) viene de la
  impedancia de radiación distribuida de la malla esférica, no de δ.
  Para el stinger X30 (Ø21 mm), δ≈0,61a≈6,4 mm desplaza el retorno
  ~0,2° de cigüeñal a 11500 rpm: despreciable frente a la fase de ondas del
  escape completo.

Factorial en motor (`results.csv`, filas B/BX):

| Boca | ΔP 8500 | ΔP 11500 | ΔP 13500 | Cara escape (máx. tardío) |
|---|---|---|---|---|
| Radial vs reservorio | −0,21 % | **+1,80 %** | +1,20 % | 180,5 kPa@252,3° vs 172,8@252,1° (11500) |
| Reactiva | OutsideDomain en los 3 regímenes | | | |
| Radial+escape20µm vs radial | +0,27 % | −0,45 % | −0,43 % | interacción débil |

La boca radial refuerza la succión (mínimo en cara 48,3 kPa @190,8° vs
61,8@176,4° a 11500 rpm) y sube la potencia hasta +1,8 %, pero en QUB-SP el
reservorio reproduce mejor el mínimo de retorno medido. Conclusión: la
elección de boca mueve el resultado a nivel de 1–2 %, no explica el error,
y la radial no es demostrablemente «más verdadera» con los datos actuales:
su tratamiento de campo lejano (radio 8a, frontera adaptada) merece su propio
banco de reflexión (coeficiente vs ka) antes de adoptarla por defecto.

## C. Cartwright 125 — ficha, digitalización y predicción congelada

Ficha completa en `cartwright-125-ficha.md`; escalares en
`cartwright-digitized.csv` (Fig. 5.32 medida @transductor a 100 mm, manual
σ≈0,08; Figs. 5.28/5.29 por marcadores a 11740 rpm). La presión calculada por
Blair **en el plano de lumbrera** (Fig. 5.32) y las Figs. 5.31/5.34/5.35
(simulación) quedan excluidas como medición.

**Topes de dominio de Dino encontrados (ninguno es física):** CR geométrica
≤16 (spec 17,71 → CRatrap 8,18 en vez de 9,0); garganta de láminas ≤0,002 m²
(spec 0,00376); perímetro ≤0,4 m (spec 0,619); tope de lámina ≤0,012 (spec
0,013); φ de oxidación parcial ≤1,3 (AFR spec 11,5 → 12,0 usado). El caso es
ejecutable solo recortando la especificación: son candidatos a ampliar guardas
tras verificación termodinámica, no a ignorar en silencio.

Predicción congelada a 11740 rpm (histórico homogéneo, fricción Blair1996,
Vibe Blair traducido, paredes de Blair): **17,82 kW (medido ≈26,0;
−31,4 %)**, BMEP 7,31 vs 10,4 bar, DR 0,90 vs 1,13, TE 0,57 vs 0,68,
CE 0,56 vs 0,77. Trazas: expansión de cilindro RMSE 14,5 bar (sesgo −12,8),
compresión −5,1 bar de sesgo, escape @100 mm RMSE 0,46 (sesgo −0,25):
misma firma que X30 (entrega/atrapamiento bajos, pulsos débiles).

Sensibilidades (diagnóstico, no ajuste): Cd +0,10 en todo → −12,4 % (palanca
mayor; TE no se mueve: 0,57); sin paredes de conducto (ni fricción ni calor)
→ −23,9 %; escape rectangular sin bulbo → −40,9 %; BurnFraction 0,96 → −37,3 %;
lámina dinámica → no convergida en 600 ciclos. La TE queda estancada en
0,54–0,57 en todas las variantes frente a 0,68 medido: el cierre homogéneo
histórico no atrapa como el YAM14 asumido por Blair. Cartwright confirma así,
en un motor independiente y sin tocar el X30, que el déficit principal está
en barrido/atrapamiento (+ Cd no medidos), no en propagación de ondas.

## D. Coeficientes de descarga — auditoría de contratos

Definiciones Blair (A2.3): Cdis (ideal isentrópico), Cdi (ideal GPB no
isentrópico), Cda = Aeff/At iterado para que el replay GPB reproduzca ṁ_meas.
Contratos Dino: Cd escalar = multiplicador de área dentro del solver de puerto
(semántica de área, como el Cd de GPB en ecs. 2.16.4/2.17.6 — P0 lo verificó a
≤0,3 %); mapa ports-v4 = semántica de caudal másico frente a tobera isentrópica
con presión estática en el plano mezclado (semántica tipo Cdis, no Cda);
mapa prescrito = área efectiva directamente.

Banco ejecutable `cd_bench.py`: replay GPB estacionario (sección 2 con flujo
llevado) sobre los mapas del propio Cartwright (Figs. A2.4–A2.7, k=0,437/0,716/
0,824, lecturas manuales σ≈0,01). Resultado: ṁ_GPB(Cda)/ṁ_GPB(1) reproduce el
Cdi digitalizado dentro de ±3,4 % (mayoría ≤2 %) → la reducción de Blair es
autoconsistente. El Cdis implícito difiere de Cda hasta −26 % (k=0,437, P=2):
**copiar un Cd tradicional escalar en el slot de área (o un Cda en un mapa de
caudal) introduce errores de esa magnitud.** Lo transferible correctamente:
- Cda → slot escalar de Dino (área), con la salvedad de que el Cd escalar
  Dino se aplica sobre el área geométricainstantánea, mientras Cda está
  tabulado contra (P, k=At/Ap) — hace falta mapa direccional o valor por
  régimen, no una constante global.
- Cdis → mapa ports-v4 solo tras recalcular el ideal con la presión del
  plano mezclado de Dino (no la estática de tubo de Blair); la conversión
  ejecutable es la de `cd_bench.py` (GPB estacionario), generalizable a
  parrilla (k,P) para producir el mapa.
- Nada de esto incluye Cd de láminas/transfers del Cartwright (no publicados):
  ahí se requieren ensayos estacionarios propios con reducción Cda (banco
  tipo Fig. A2.3) o mapas medidos con contrato ports-v4.

## Respuestas a las preguntas de entrega

1. **¿Cuánto explica la fricción de pared?** ≤0,4 % de potencia en X30
   (escape, admisión, transfers 1D por separado o juntos). En QUB-SP sí
   explica el decaimiento entre estaciones, pero el escape de motor es corto.
2. **¿Cuánto influye la boca abierta?** Radial vs reservorio: −0,2…+1,8 %.
   Reactiva lineal: inutilizable en encendido (fuera de dominio). La
   corrección de extremo por sí sola: ~0,2° de fase, despreciable aquí.
3. **¿Interacción rugosidad×boca?** Débil (−0,45 % al combinar a 11500 rpm);
   fricción y boca actúan sobre la misma onda de retorno pero con efectos
   pequeños y parcialmente compensados.
4. **¿Basta la frontera actual para motores de competición?** El reservorio
   de presión es suficiente para potencia (error de boca ≤2 %), pero no
   para fase fina de retorno; la radial no mejora QUB-SP y cuesta 10×.
   Se recomienda reservorio por defecto + radial como sensibilidad, y
   tratar δ solo si se calibra contra trazas de escape medidas.
5. **¿Cartwright ejecutable con fundamento?** Sí como caso de un punto con
   topes de dominio documentados (CR, láminas, φ), predicción congelada
   −31 % — reproducible y falsable, pero no «la» geometría spec exacta
   dentro de los guardas actuales.
6. **¿Qué deficiencias quedan?** Barrido homogéneo (TE estancada 0,57 vs
   0,68 en Cartwright y firma X30 análoga) — principal; Cd sin medir
   (escalar heredado, mapas Cda no convertidos a contrato Dino) — mayor
   palanca tras barrido; combustión prescrita (Vibe a Blair solo aproximado,
   sin Annand); pérdidas mecánicas por correlación de familia.
7. **Modificaciones concretas, por impacto demostrado:** (i) cierre de
   barrido conservativo (banco de Luna, fuera de alcance aquí); (ii) mapas
   Cd direccionales medidos/reducidos a Cda o convertidos con `cd_bench.py`
   e instalados como mapa ports-v4 o área prescrita; (iii) ampliar guardas
   de dominio (CR≤16, garganta/perímetro/tope de láminas, φ≤1,3) tras
   verificar termoquímica/numerica en esos rangos; (iv) rugosidad de pared
   pequeña por defecto en conductos 1D (efecto ≤0,4 %, pero físicamente
   correcta y necesaria para trazas); (v) difusor de escape por tramos
   (hoy un solo cono lineal frente al A2 de dos pendientes).
