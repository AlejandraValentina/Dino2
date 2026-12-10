# 02 — Combustión: Wiebe prescrita vs predicción escalada

## 1. Estado en código (ruta 2T)
- Liberación: `HeatRelease.Fraction` con **A=6,908 fijo** y normalización 1−exp(−A)
  (`Physics.cs:107-113`); exponente m = `Combustion.WiebeExponent` (configurable 1–5).
- Cantidad quemada: `burnFuel = BurnFraction × min(combustible, O₂-limitado)` o, con
  oxidación parcial, sobre combustible (`TwoStrokeIntegration.cs:253-262`).
- Inicio/duración: avance + retardo + duración (ms o °, `TwoStrokeConfiguration`),
  **prescritos por configuración, no calculados del estado**.
- Química: especies con oxidación parcial acotada φ≤25/17=1,47 con reparto CO-primero
  (`RestrictedOxidation.cs:10,33-34`); equilibrio UV opcional (`ProductEquilibrium`).
  ISO-octano como combustible representativo (no gasolina comercial declarada).
- La ruta escalada `ConditionScaledWiebe` (Metghalchi–Keck, `ConditionedBurn.cs:24-42`)
  alimenta el 4T termoquímico; **el 2T no la usa**. Existen dos `BurnFraction` distintos
  (2T: fracción de mezcla reactiva; 4T: eficiencia de liberación) — no intercambiables.

## 2. El problema de traducción (F6 ampliado)
Vibe de Blair/Cartwright: a=5,25, m=1,25, Cburn=0,85, con
x_b = Cburn·[1−exp(−a·z^(m+1))] evaluado sin renormar (x_b(1)=0,995·Cburn).
Dino: x_b = [1−exp(−6,908·z^(m+1))]/0,9990. Consecuencias medidas (banco `combustion_ht_bank.py`):
CA10/50/90 como fracción de duración: Dino (m=2) 0,248/0,464/0,692 vs Blair 0,176/0,405/0,687.
Con duración 41° y mismo SOC, el CA50 de Dino llega **~2,4° antes** que el de Blair;
si además se aplica BurnFraction=0,85 sobre una ley ya normalizada a 1, se duplica el
efecto Cburn. No hay traducción fiel posible sin exponer `a` como parámetro o sin
renormar explícitamente con bitácora. Esto explica parte del pico de 110,7 bar en
Cartwright D-SCRE (atrapado +21 %) con expansión aún 7,6 bar baja: quemado temprano.

## 3. Sensibilidad (ciclo cerrado 0D, masa/Q fijos; banco 02)
Base SOC=−12°, dur=41°, m=2: pmax=66,8 bar, W=193,1 J.

| Cambio | Δpmax | ΔW |
|---|---|---|
| CA50 −2° | +4,7 % | +0,5 % |
| Duración −20 % | +13,5 % | +1,2 % |
| m 2→1,25 | +7,8 % | +0,7 % |
| Masa atrapada +10 % | +10,0 % | +10,0 % |

Lección: la potencia es casi ciega a fase/duración (≤2 %); la presión no (5–13 %).
Por eso «no ajustar encendido/duración para reproducir potencia» (consigna §5) es
también imposibilidad práctica: no hay señal. La validación de combustión exige p(θ).

## 4. Qué puede calcularse y qué no
**Calculable desde el estado instantáneo** (con correlaciones publicadas):
- Su laminar Metghalchi–Keck (banco: Su=0,28–0,95 m/s entre 400–700 K, 5–40 atm,
  φ=1,31; residuo f: 0→0,15 reduce Su un 31 % a 550 K/20 atm). Rango práctico del fit:
  350–700 K, 1–50 atm, φ 0,8–1,5 (en código `ConditionedBurn.cs:11-16`).
- Escalado de duración tipo `ConditionedBurn.DurationSeconds`: duración ∝ B·S_ref/S_eff
  con S_eff = Su + C_turb·velocidad media de pistón. Es una mejora real sobre prescribir,
  pero C_turb y la referencia siguen siendo calibración.
**Necesita caracterización:** turbulencia en SOC (tumble/squish 2T, como en Ortenzi 2023:
K–k–ε cuasi-dimensional con constantes reducidas pero aún ajustadas), fracción quemada
real en mezclas ricas 2T (φ atrapada ≫ φ fresca por cortocircuito selectivo), y disociación
a >2700 K (Cartwright SCRE alcanza 2695 K en traza: equilibrio UV activo).
**No calculable hoy:** detonación (sin modelo; pmax/gradiente no son índice de knock).

## 5. Oxidación parcial y mezclas ricas
La cota φ≤1,47 está derivada del reparto deficitario (`RestrictedOxidation.cs:7-10`),
no es arbitraria: por encima, CO₂<0 con el reparto CO-primero. Es honesta pero deja
fuera φ atrapada mayor (posible con cortocircuito de residual). La semilla CO/H₂ sin
equilibrar subestima liberación si luego no se equilibra; con `ProductEquilibrium`
se cierra en fase cerrada. La energía química cortocircuitada (arrastre de combustible
sin quemar) está contabilizada en el ledger de la auditoría (p. ej. 232 J/ciclo en
Cartwright C-SCRE): cualquier modelo que la ignore sobreestima BSFC favorablemente.

## 6. Recomendación
1. Exponer `a` (Wiebe sin renormar) + Cburn explícito en 2T, con bitácora de traducción
   desde Blair cuando se use su Vibe (P3). 2. Portar escalado MK a la ruta 2T como opción
   seleccionable validada contra p(θ) de Cartwright (P4), manteniendo prescripción como
   control. 3. No tocar encendido/duración contra potencia: solo contra presión medida.
Literatura: Bozza 2004 (fractal turbulento), Ortenzi 2023 (K–k–ε + tumble/squish,
RMSE 0,5 kW en X30/Screamer pero con coeficientes de [7,8,19]), Kuo & Reitz SAE 920425
(residuo en tiempo característico laminar), Keck 1982 (entrainment eddy).
