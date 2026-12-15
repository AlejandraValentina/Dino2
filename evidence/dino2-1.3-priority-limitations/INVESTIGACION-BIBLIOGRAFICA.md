# Investigación bibliográfica — Dino2 1.3

Método: búsqueda dirigida por problema (no revisión general), contrastando cada
formulación candidata con el código existente. Solo se implementa lo que trae
ecuaciones completas, dominio declarado y datos de respaldo identificables.
Las fuentes comerciales (EngMod2T/WAVE/GT-POWER) se usan solo para alcance
funcional, nunca como evidencia de precisión.

## A1/A2 — Lumbreras auxiliares, boost y powervalves (L07)

- **EngMod2T (Vannik, documentación oficial de producto)**: puertos de escape
  principales únicos o puenteados con auxiliares, controlados o no por
  powervalve (mecánica/servo/neumática, común o separada); sistemas de escape
  por tubo único, colector ramificado o log-manifold. Confirma el alcance
  funcional exigido; no publica ecuaciones.
- **Hata & Iio, SAE 810922 (YPVS, Yamaha)**: la válvula rotativa varía la
  **superficie/tiempo-área efectiva del puerto de escape** con el régimen; la
  entrega y el atrapamiento mejoran porque a bajo régimen el puerto efectivo es
  menor (cierre más temprano, menos cortocircuito) y a alto régimen se iguala
  al puerto alto. Mecanismo: válvula «carrete» sobre el techo del puerto que
  desciende y lo cubre parcialmente — exactamente el modo `RoofShift` adoptado.
- **Nomura et al., SAE 850183**: consumo con timing de escape variable y
  análisis por gases de escape, ciclo teórico y presión de combustión en el
  motor con YPVS. Confirma que el efecto pasa por atrapamiento/suministro, no
  por «potencia gratis».
- **Porting calculators / práctica de taller** (p. ej. Dragonfly PortCalc):
  distancias sobre puerto (mm sobre el borde de pistón) para escape, transfers
  y boost, con boost junto al escape y ángulo típico ~30°. Uso: solo
  terminología y orden de magnitud; no se adopta ninguna correlación de taller.
- **Integración**: reutiliza `PistonPort` (geometría, `WidthProfile`, mapas Cd
  0D y ports-v4), la malla 1D existente para ramas propias y una caja de unión
  bien mezclada. Coste: +1 volumen 0D y, por rama con conducto, 1 malla 1D.

## A3 — Arquitecturas multicilíndricas (L15)

- Cinemática biela-manivela exacta (la misma de `DesignKinematics`/Blair 1990
  §1.4.3 ya implementada): recorrido desde PMS
  `s(ψ)=r(1−cosψ)+L−√(L²−r²sin²ψ)`, con `ds/dψ` y `d²s/dψ²` analíticos.
- Fuerzas de inercia: `F=−m·ω²·s''(ψ)·eje`; la descomposición en armónicos
  primario (k=1) y secundario (k=2) se obtiene por proyección de Fourier de la
  aceleración exacta (el k=1 resulta exactamente `r·ω²`; el k=2 supera al
  `λ·r·ω²` del cálculo histórico en ~1,6 % para λ=0,2477). El par conjugado es
  `F·ds/dψ` (trabajo virtual).
- El informe independiente del V4 (`E:\V4-2T-viabilidad\etapa-05-diseno-final`,
  **no modificado**) se reproduce y se corrige en `ARQUITECTURAS-MULTICILINDRICAS.md`.

## B1 — Barrido dependiente de la geometría (L02/L09)

- **Blair, SAE 881265** y *The Basic Design of Two-Stroke Engines*, cap. 3:
  el aparato de rig de un ciclo (volumen constante e isotermo) produce la
  característica SEv(SR) de cada cilindro; ninguna teoría clásica la reproduce
  en todo el rango; el modelo incremental de Blair (desplazamiento Y,
  cortocircuito S, mezcla) sí, con parámetros por cilindro (SRM, SRPD, SCPD,
  SCAT1, YMAX). Es el modelo ya implementado (`Blair1990Scavenging`).
- **Smyth, Kenny & Blair, SAE 881267**: LDA en rig; el flujo al entrar **no**
  sigue la dirección de diseño del puerto (el chorro «plug flow» subestima el
  cortocircuito). Apoya tratar la penetración/acceso como fenómeno a
  caracterizar, no como geometría declarada.
- **Sweeney et al., SAE 851519** (CFD k-ε en 5 cilindros): el orden de mérito
  SEv(SR) del rig coincide con el CFD y con los resultados en banco. Sin rig
  del cilindro objetivo no hay caracterización transferible.
- **Creaven et al., IJER 2001** y la campaña CFD/JetReach previa de Dino2:
  la penetración del chorro sigue campo cercano `u·t/2` y campo lejano
  `∝ t^½·(flujo de cantidad de movimiento/ρ)^¼` (ley ya presente como
  `BlairJetReach`, C=3 por defecto). Se reutiliza sin coeficientes nuevos.
- **Conclusión**: la vía con fundamento es (a) acceso por chorro multicara
  dentro del solver y (b) curva SEv(SR) generada desde accesos geométricos
  declarados. Ninguna sustituye a SCRE sin rig del cilindro (ver BARRIDO).

## B2 — Coeficientes de descarga (L03)

- **Blair 1990, Anexo A2.3** (ya implementado como `BlairCdaMap`): Cda medido
  del escape de Cartwright en rig, con política de fuera de dominio explícita
  (estricta/plateau). Es la única medición de puerto del conjunto con trazabilidad
  completa en el repositorio.
- **Fleck, Cartwright & Thornhill, SAE 972738**: Cd de láminas medidos en banco
  (alzada, DR, materiales) — citado en la biblioteca de validación; sin geometría
  fiel de un motor de la campaña, no se convierte en mapa por defecto.
- Contratos existentes (`DischargeMap`, ports-v4 capacidad equivalente) ya
  rechazan fuera del casco medido. La biblioteca 1.3 añade presets con fuente,
  clase de dato y dominio declarados (`CdLibrary`); un Cd constante en grilla
  es interpolación declarada, no medición.
- **Conclusión**: sin banco de flujo nuevo no hay mapas nuevos medidos; se
  reduce el uso silencioso de escalares y se mide la fracción fuera de dominio.

## B3 — Combustión turbulenta (L05)

- **Metghalchi & Keck 1982** (iso-octano): `S_L0(φ)=0,2632−0,8472(φ−1,13)²` m/s,
  `α=2,18−0,8(φ−1)`, `β=−0,16+0,22(φ−1)`, dilución `(1−2,1·x_r)` — ya auditada
  en el código; dominio práctico 350–700 K, 1–50 atm, φ 0,8–1,5.
- **Rhodes & Keck 1985** (gasolina, vía ANSYS Forte Theory §7.4.2.1):
  `S_L0=30,5−54,9(φ−1,21)²` cm/s, `α=2,4−0,271·φ^3,51`, `β=−0,357+0,14·φ^2,77`
  (factores de residuo tipo `(1−2,06·x_b)` también reportados allí).
- **Jerzembeck et al. 2009** (Combustión y Llama): S_L de PRF87 ≈ gasolina
  hasta mezcla estequiométrica a 10–25 bar; en rico las simulaciones divergen
  de los datos. Respalda usar iso-octano/gasolina como sustitutos declarados.
- **Entrainment (Blizard–Keck / Tabaczynski)**: masa incorporada al frente
  `dm_e/dt=ρ_u·A_f·S_T` y quemado `dm_b/dt=m_e/τ_b`, `τ_b=λ/S_L`. Es la base
  del modelo 1.3 (forma simplificada, llama hemisférica, `S_T=S_L+u'`).
- **Conclusión**: fuera del dominio laminar típico de un 2T de competición
  (T≈850–950 K al encendido) toda correlación es extrapolación declarada; el
  modelo se implementa como experimental y se contrasta por fases CA (ver
  COMBUSTION-TURBULENTA: no mejora la predicción sin calibración con p(θ)).

## B4 — Detonación (L04)

- **Livengood & Wu (1955)**: `I=∫dt/τ(p,T)` sobre la historia del gas no
  quemado; autoencendido cuando `I` alcanza 1.
- **Douaud & Eyzat (1978)**: `τ=0,01768·(ON/100)^3,402·p[atm]^−1,7·exp(3800/T)` [s]
  para combustibles de referencia ON 80–100; forma verificada en ANSYS
  Fluent/CFX Theory (§7.16.3) y en literatura de knock revisada. Su uso en
  gasolinas reales exige recalibrar constantes con datos de motor.
- **Pipitone & Beccari (CRST 2014)** y la literatura COMODIA 2017 muestran que
  sin términos de φ/EGR el integral falla al variar dilución: por eso 1.3 lo
  reporta como **indicador de riesgo con incertidumbre**, nunca como permiso
  de CR/avance. La gasolina comercial de 95 RON no se representa como
  composición conocida: solo entra su ON declarado por el usuario.

## B5 — Casos experimentales (L01)

- Campaña de etapa 3 (`evidence/final-stage-03-experimental-validation`):
  Cartwright C/D, X30 Senior/Junior, TCC-III, LJ465Q, Greeves. Veredicto
  congelado: 13 FAILED / 177 NOT VALIDATED / 0 VALIDATED (se conservan).
- Biblioteca externa `E:\V4-2T-viabilidad\biblioteca-validacion` (27
  referencias, solo lectura): X30 Senior con geometría reconstruida y potencia
  de banco digitalizada (MDPI Energies, doi 10.3390/en16134947, fig. 10),
  rol `held_for_comparison`. Se usa como contraste independiente en
  VALIDACION-COMPARATIVA, sin ajustar parámetros a su potencia.
- Blair, SAE 930501: con barrido medido del cilindro y geometría completa el
  modelo 1D correlaciona con banco «con confianza» — la condición que falta
  en Dino2 es precisamente la caracterización por subsistema (SEv(SR), Cd y
  p(θ) del motor objetivo), no más coeficientes globales.

## L06/L16 — Numérica

- Etapa 1 del proyecto (presets 12/24/48 celdas, APTO CONDICIONADO) y auditoría
  1.2: 48→96 celdas +2,23 % de potencia; sensibilidad de runners +8,5 %.
  La campaña 1.3 repite solo la hipótesis concreta (dominio de la malla del
  escape) con el caso de referencia, sin barridos abiertos (ver
  RENDIMIENTO-NUMERICO).
