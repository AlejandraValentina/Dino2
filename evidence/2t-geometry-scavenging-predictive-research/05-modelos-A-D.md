# 05 — Modelos A–D: formulación, respaldo, hipótesis e invalidación

Banco: `bancos/models_bank.py` (rig isobárico + motor termodinámico con reversos,
volumen variable, p común, conservación activa). Resultados en `resultados/modelos_*.csv`.

## A — Empírico Blair90 (incremental)
Ecuaciones: PlanIncrement (Y(SR), S(SR)) con donante-congelado por paso.
Respaldo: SCRE/YAM6 medidos en rig; resto reconstruidos (etiquetados).
Hipótesis: el perfil no depende del régimen instantáneo (solo de SR acumulado).
Invalida: entrega a presión ≫1 atm (SR a p instantánea ≠ ambiente), reversión fuerte.
Rig RMSE: 0,0116 (reconstruido; los exactos dan 0,010/0,005).

## B — Geométrico-categórico (LOCO)
Ecuaciones: mismas leyes A con (SRM,SCPD)=media de la arquitectura de las demás familias.
Respaldo: n=10 familias; arquitectura sí, geometría fina no.
Hipótesis: la categoría (uniflow/loop/cross, n puertos) captura el diseño.
Invalida: cilindro nuevo con orientación/foco novedosos dentro de la misma categoría.
Rig RMSE LOCO: 0,0319. Es el prior honesto por defecto.

## C — Dinámico por penetración
Ecuaciones: Lj(t) Hill–Ouellette (cercano 0,5Uj·t; lejano C√t(Ṁ/ρa)^¼, C=3);
r=Lj/Lpath; S=0,35·clip((r−0,65)/0,7); Y=(1−r·0,85)(1−S) acotado.
Respaldo: correlación de chorros validada (C=3±0,1); forma Y/S es propuesta (hipótesis).
Invalida: confinamiento (Lj>Lpath sostenido), chorros que giran por pared (loop real),
interacción multi-chorro no representada (momento total aproxima).
Rig RMSE: 0,0703 sin ajustar ni un parámetro por familia. Sensibilidad a Uj/Cj plana
en rig (invariancia de escala, hallazgo); en motor TE(C)=0,70 vs TE(A)=0,70 (TE D=0,62).

## D — Multizona con entrainment
Ecuaciones: núcleo fc=exp(−1,5r) a desplazamiento; intercambio Ricou–Spalding
m_e/m_j=0,32·(x/d)·√(ρa/ρj); salida por volumen.
Respaldo: constante 0,32 de literatura; estructura de intercambio conservativa.
Hipótesis: salida ∝ volumen (sin protección) — penalizada por los datos.
Invalida: tal cual, RMSE 0,1163 (peor). Lección: el intercambio solo no crea
desplazamiento; hace falta el frente (C/A) además del intercambio. D reformulado
(frente C + intercambio D + salida Lj) es el candidato natural a motor, no D puro.

## Incertidumbre predictiva (SEv, 1σ orientativo)
Familia hermana conocida (B): ±0,03 · Geometría nueva (C): ±0,07 · D actual: ±0,12.
En motor: atrapado ±7–10 % sin perfil propio. Ningún modelo debe exportarse sin banda.
Conservación: los cuatro bancos cierran masa/trazador por construcción (balance de
salida por inventario en rig; en motor, flujos firmados con donantes propios y
trabajo p·dV repartido por masa — el motor/Dino real usa CloseRates, aquí simplificado).
