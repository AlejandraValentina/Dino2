# Contrato de intercambio CFD→Dino (actualización OpenFOAM)

Compatible con `evidence/2t-predictive-solver-development/CONTRATO-CFD.md` (Codex):
- Entrada (Dino→CFD): geometría por transfer (posición, vector de salida, área),
  paquetes por cara de los runners 1D (ṁ, T, ρ, h, momento) como condiciones
  *impuestas* solo donde sean compatibles (velocidad en transfers); presión de
  cilindro/escape como referencia emergente vía p_rgh=0 en escape, nunca simultánea
  con caudal impuesto en la misma frontera.
- Salida (CFD→Dino): `customBlairProfile` representación `curve` {sr,se} con
  **maximumSr = último SR realmente calculado** (el importador rechazó declarar
  2,0 con datos hasta 1,9694: el dominio exportado es el exacto), `exhaustPurity`
  tabulada, source.class=Cfd con incertidumbre, método (malla, solver, balance),
  y observables extendidos como evidencia adjunta retenida sin inferencia:
  cortocircuito integral, TE derivado con definición declarada, inventarios
  puro/mezclado, trazadores por transfer, extracción zonal estimada.
- Verificación/validación declaradas por separado; `medido:false` en bancos sintéticos.
