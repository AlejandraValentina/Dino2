# Campañas Dino2 2.3 — verificación numérica

Estas corridas verifican solver, conservación y respuesta de modelos. No validan predicciones contra experimentos ni ajustan parámetros a potencia medida.

## X30 Senior/Junior

Runners: `run_reference_campaign.py` (cierres analíticos PerfectDisplacement y DisplacementThenMixing) y la campaña congelada `../2t-physical-domain-discharge-development/run_x30.py` (caso histórico). Se ejecutaron 8500, 11500 y 13500 rpm para Senior y Junior. Los ocho casos históricos, segmentación equivalente y doble malla Senior fueron periódicos; balances de masa quedaron por debajo de `3e-18 kg` y de energía por debajo de `1.3e-12 J`.

Resultados 11500 rpm:

| Caso | Pi kW | eje kW | TE | fresco atrapado mg | nota |
|---|---:|---:|---:|---:|---|
| Senior histórico | 17.491 | 13.146 | 0.49446 | 84.752 | control congelado |
| Senior PerfectDisplacement | 23.638 | 19.182 | 0.63448 | 110.769 | ideal, no calibrado |
| Senior DisplacementThenMixing | 23.384 | 18.939 | 0.68284 | 109.385 | ideal, no calibrado |
| Junior histórico | 11.738 | 7.556 | 0.51875 | 59.013 | control congelado |
| Junior PerfectDisplacement | 21.890 | 17.511 | 0.98854 | 101.483 | ideal, no calibrado |
| Junior DisplacementThenMixing | 21.838 | 17.461 | 0.98383 | 101.263 | ideal, no calibrado |

El cambio grande frente al control histórico muestra que estos cierres son límites analíticos sensibles, no modelos X30 validados. La mitad de paso Benson–Brandham cambia el fresco atrapado Senior en `+0.1010 mg` (`+0.09%`) y Junior en `-0.0064 mg` (`-0.006%`); ambas siguen periódicas. Las trazas y curvas completas están bajo `campaigns/reference-x30/`.

## Cartwright 125

La campaña A–D a 11740 rpm pasó periodicidad y balances; C (geometría original especificada y difusor A2 segmentado) predijo `13.040 kW` al eje y D (C más mapa Cda) `13.039 kW`. E (reed dinámico verificado aislado) y F (E más mapa Cda) no convergieron en 600 ciclos. R0, la antigua área de presión de reed, tampoco convergió y queda como reproducción de fallo, no resultado utilizable.

E se volvió a correr con paso `0.25°`, Courant `0.22` y ambos Heun/RK4. Ninguno convergió en 600 ciclos. Heun terminó con cambio `0.7144` dominado por velocidad de lámina; RK4 con cambio `0.1186` dominado por marcador fresco de celda 50 del escape. No se elevó tolerancia ni se forzó periodicidad. C y D quedan como alternativas que sí completan el ciclo, sin atribuirles validación experimental.

## Optimización Pareto

Runners y solicitudes: `run_reference_pareto.py`, archivos `.request.json` y resultados en `campaigns/pareto-reference/`. Eje: stinger 180/200/220 mm; objetivos: potencia pico y masa fresca cortocircuitada, 4000–6000 rpm. Con PerfectDisplacement los cuatro candidatos (incluida base) fueron elegibles y frente `[3]`; a 220 mm obtuvo `6319.56 W` y `5.52878e-5 kg`. Con Benson–Brandham, 180 mm obtuvo `6419.80 W` y `5.59156e-5 kg`, 220 mm `6447.71 W` y `5.49360e-5 kg`; frente `[3]`. Base y 200 mm siguieron excluidos por no cerrar periodicidad en 300 ciclos a 6000 rpm (cambios `3.406e-4` y `4.134e-4`, tolerancia `5e-5`). Se conservaron diagnósticos y checkpoints. Es un frente de predicción, no recomendación de fabricación.

La revalidación del candidato 220 mm a 1×/2×/4× está en `campaigns/pareto-refinement/`. PerfectDisplacement cierra la banda completa a las tres precisiones; potencia pico por rpm varía menos de `0.03%` 1×→4×. Benson–Brandham cierra a 1×. A 2× y 4×, 5000 rpm no alcanza periodicidad en 300 ciclos, con el marcador fresco del escape como componente dominante. El retry 2× a 1000 ciclos conserva el mismo residual `4.796e-4`; el retry 4× a 1000 se interrumpió después de más de diez minutos sin terminar, y no se contabiliza como aprobado.

## Desktop y entrega

`--wizard-smoke` pasó los flujos 2T, persistencia y reanudación. `--2t-optimizer` pasó campaña, checkpoint, comparación y aplicación A/B. La suite Desktop completa falla en `FourStrokeSmoke`: no detecta el resaltado de geometría al enfocar el diámetro. No está ligado a estas corridas y queda abierto. La suite completa `Dino2.TwoStroke.Tests` sí pasa.

El primer smoke del portable detectó un índice inválido en la guarda de rutas de `--generate-physical-synthetic` (`args[4]` con solo cuatro argumentos). Se corrigió para proteger ambos outputs frente al diseño de entrada. El comando local genera ahora la campaña de prueba y `tests/Dino2.Tests` pasó `126/126` grupos, incluyendo calibraciones físicas 0D/ports-v4, wizard y Pareto. El segundo portable pasó integridad de manifiesto y los casos sintéticos 4T/2T mono y multicilíndricos, calibraciones y refinamientos; falló Eindhoven porque el empaquetador omitía CSV de ejemplos. Se corrigió la publicación para incluirlos.

El candidato actual está en `artifacts/dino2-2.3.0-final-r3/distribucion/Dino2-2.3.0-win-x64.zip`, SHA-256 `8B6502452510A9B76FD473006A636D1F5B34DC3C5457B5092D4FBDD13D6C7CC2`, 715 archivos; su manifiesto pasó. El verificador funcional pasó generación, calibración/refinamiento físico 4T, 4T multicilíndrico, 2T mono/multicilíndrico, mapa Cd, Eindhoven y continuación de calibración. Después, `audit-desktop.ps1` no encontró `CalculateButton` en el árbol UI Automation de la ventana oculta y no pudo iniciar la verificación Desktop; la suite Desktop independiente también tiene el fallo 4T de resaltado de geometría documentado arriba. El smoke de calibración UI no llegó a ejecutarse. Por eso el artefacto está construido e íntegro, pero la verificación funcional completa del portable sigue incompleta.
