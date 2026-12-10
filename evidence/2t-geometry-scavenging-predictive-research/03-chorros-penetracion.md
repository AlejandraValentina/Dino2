# 03 — Chorros y penetración: correlaciones, límites y crítica a Lj/H

## 1. Correlaciones publicadas utilizables
- **Campo cercano** (L ≲ 12–20 dj): L ≈ 0,5·Uj·t (velocidad de punta ~ mitad de Uj;
  Cossali 2001, Chen 2024 PLIF: 8,6 m/s con Uj=18,8).
- **Campo lejano autosimilar** (Hill & Ouellette 1999): L = C·√t·(Ṁ/ρa)^{1/4}, C=3±0,1,
  con Ṁ = ρj·Uj²·Aj momento del chorro; vale también compresible/subexpandido.
- **Entrainment** (Ricou & Spalding; Abraham 1996): masa incorporada ∝ L (tasa) y
  masa total ∝ L³; constante con dispersión ×2 en literatura — banda obligada.
- **Confinado** (Thawko 2021, PIV+schlieren): el confinamiento y la pared incidente
  modifican penetración y recirculación tras el impacto; correlación de chorro libre
  deja de aplicar cuando L ≳ Lpath.

## 2. Aplicación al cilindro 2T (banco dimensional)
Cartwright/X30 dan Lj lejano/H ≈ 1,5–1,8: el chorro de chorro-libre *sobrepasaría*
el cilindro. En realidad: golpea pared opuesta/extremo, gira (loop) y el frente
deja de ser penetración axial para ser desplazamiento del volumen. Por tanto:
- Lj de chorro libre solo es válido hasta min(Lpath, ~12dj) y antes del impacto.
- Después manda el **volumen barrido por el frente** y el ángulo de llegada al escape.
- Un Lj mayor no es mejor: si el frente llega al escape con fresco, S↑ (cortocircuito);
  si rompe el toroide (boost, Epstein) puede atrapar residual en cúpula. Óptimo
  intermedio en Xu (a_geom) y Mattarelli (foco): la penetración tiene ventana.

## 3. Crítica formal a la regla Lj/H de la investigación previa
La propuesta anterior (salida ∝ V·exp(−Lj/H)) es físicamente plausible como
*reparto de salida*, pero el banco revela:
1. En rig, Lj/Lpath(SR) es **invariante de escala** (RMSE plano ante Uj y Cj):
   no puede discriminar régimen; su poder predictivo real aparece solo en motor
   (ventana temporal fija en grados). Usarla para «predecir régimen» en rig es circular.
2. No contiene orientación: dos chorros con igual Lj y ángulos distintos barren
   distinto (Krishna/Xu). Lj/H escalar es insuficiente por construcción.
3. Como regla de *salida* mezcla dos papeles (penetración del frente e intensidad
   de extracción del escape, que depende de p_esc(θ) y A_ex(θ), no solo del chorro).
**Veredicto:** mantener Lj como variable de estado calculada (no prescrita), pero
acoplarla a (i) criterio de llegada al escape para S, (ii) orientación/foco para Y,
(iii) presión de escape para el reparto de salida. Así formulado es el modelo C del banco.
