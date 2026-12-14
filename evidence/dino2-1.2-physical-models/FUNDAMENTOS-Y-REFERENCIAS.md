# Fundamentos y referencias (1.2)

## Admisión por pistón

- Cinemática `x(θ)=r(1−cosθ)+L−√(L²−r²sin²θ)` (Blair 1990 §1.4.3, Fig. 1.10;
  ya implementada en `SliderCrank` y documentada en `docs/investigacion/02-geometria.md`).
- Área de lumbrera como integral del perfil de anchura entre techo y fondo,
  separando área de paso de proyección y garganta (misma convención que
  `PistonPort` desde la etapa física 2T).
- Ventana centrada en el PMS para admisión por falda (abre en ascendente):
  coherente con los tiempos típicos de admisión por pistón de la Fig. 1.9
  de Blair (aperturas de 65–100° antes del PMS según aplicación) y con el
  IVO ≈76° APMS documentado del Greeves 380 (tesis de Cahoon, QUB).

## Disco rotativo

- Ley trapezoidal de solape ventana/puerto de la implementación existente
  (`RotaryIntake.cs`, verificada en esta etapa): rampa de anchura de ventana,
  meseta y rampa simétrica; duración con envoltura por 0°.
- Referencia de aplicación: Aprilia RSA125 (admisión rotativa documentada
  en la biblioteca de validación: 54×54,5 mm; geometría fina no publicada —
  no se copian dimensiones).

## Láminas dinámicas

- Viga en voladizo uniforme, primer modo con forma normalizada en punta
  (β=1,875104): masa modal 0,236·M y rigidez en punta 3EI/L³ en la
  implementación previa; frecuencia exacta de viga
  `f₁=(β²/2π)√(EI/(ρAL⁴))` usada solo como contraste analítico (desvío <2 %).
- Área modal de presión `Aeff = ancho·∫franja φ(x)dx` derivada en la etapa
  física 2T (Cartwright: 2,53e-4 m² frente a 6,27e-4 en planta) — se
  conserva, no se recalibra.
- Contacto asiento/tope perfectamente inelástico con disipación
  contabilizada en el balance (implementación existente).

## Combustión turbulenta reducida

- Velocidad laminar: Metghalchi & Keck (1982), Ecs. 16–18, Tabla 3A,
  iso-octano, ya implementada y auditada en `ConditionedBurn.cs`
  (dominio práctico 350–700 K, 1–50 atm, φ 0,8–1,5; residuo solo φ≈1).
  Se reutiliza tal cual, sin reescribir coeficientes.
- Turbulencia como velocidad aditiva proporcional a la media del pistón
  (forma habitual de los modelos de entrainment tipo Keck, citados en la
  revisión de la etapa 2: Keck 1982; Bozza 2004; Ortenzi 2023 para 2T con
  K–k–ε cuasi-dimensional). Aquí se reduce a un único coeficiente declarado
  por el usuario porque no existe un valor publicado transferible a 2T
  dentro de la biblioteca local sin calibración experimental.
- La forma de fracción quemada se mantiene Wiebe (prescrita): este modelo
  predice la duración desde el estado, no la forma del frente.

## Áreas-tiempo y escapes (de 1.1, sin cambios)

- Específica `∫A dt/V_barrida` [s/m] y regresiones de Blair §6.1
  (documentación del proyecto, `02-geometria.md`).
- Tiempos de onda: velocidad acústica `√(γRT)` (Blair Ec. 2.1.1) y
  sincronía EVO→vértice→EPC (caps. 2 y 6).
