# Informe general — De la geometría al barrido: qué puede predecirse y qué no

Base: `d18676f` + estado Codex registrado en `REGISTRO-ESTADO.md`. Sin tocar el solver.
Bancos ejecutados: `bancos/profile_db.py`, `bancos/models_bank.py`, `bancos/dimensional_bank.py`.

## Resultados cuantitativos centrales (rig isobárico vs 10 curvas publicadas de Blair 1996)
| Modelo | RMSE SEv medio (10 fam.) | Ajuste por familia |
|---|---|---|
| A Empírico (B90 exacto/reconstruido) | **0,0116** | SCRE/YAM6 exactos; resto *reconstruidos* ajustando B90 a B96 (no mediciones) |
| B Geométrico-categórico (LOCO por arquitectura) | 0,0319 | media de la categoría sin la familia |
| C Dinámico Lj (Hill–Ouellette, 0 parámetros de familia) | 0,0703 | constante de literatura Cj=3 |
| D Entrainment multizona (Ricou–Spalding) | 0,1163 | constante de literatura 0,32 |

Dispersión real entre familias: SEv(SR=1) = 0,681…0,787 (media 0,743, sd 0,033) pese a
arquitecturas radicalmente distintas (uniflow, cross con deflector, loop 2–5 puertos).
**La arquitectura categórica explica poco; la geometría fina (ángulos, áreas, focos)
no está publicada para ninguna de las 10 familias** — verificado en los CSV del repo:
solo constan arquitectura y nº de puertos. Toda correlación geometría→perfil ajustada
a estos datos es, honestamente, una correlación con n_puertos y tipo, no con geometría.

## Respuestas obligatorias (§15)
1. **¿Puede predecirse el barrido desde la geometría?** Parcialmente y con banda:
   con geometría completa y correlaciones externas (ángulos óptimos Xu/Mattarelli,
   Lj dinámico) el error esperado en SEv es ±0,05–0,07 (modelo C) frente a ±0,03 de
   usar la media categórica (B). Sin geometría fina medida, no: el dato Blair disponible
   no la contiene. Predecir ≠ inventar los datos de entrada.
2. **¿Qué variables geométricas influyen más?** Evidencia externa convergente:
   orientación del chorro (ángulos de inclinación/swirl y distancia focal) > área
   (Krishna PIV: orientación domina; Xu: óptimo estrecho a_geom≈27°, b_geom≈60° con
   caída de ηs del 73,7 % al 65,5 % al salir de la ventana; Mattarelli: mapas en
   2 ángulos + foco). Después: relación de áreas transfer/escape y timing EVO→TPO.
   Nº de puertos por sí solo: débil (las 10 familias caen en ±0,05 de SEv).
3. **¿Qué grupos adimensionales generalizan?** Re_j, Ma_j, St=f·Lpath/Uj, ρj/ρa,
   A_tr/A_ex, S/B, p_carter/p_cil, Lj/Lpath y tiempo de residencia normalizado
   (Cartwright: Re≈8,8e4, Ma≈0,12, St≈0,55, ρj/ρa≈2,9, Lj/Lpath lejano≈1,8 →
   confinamiento dominante). SEv(SR) es la variable de salida natural (adimensional
   por construcción del rig).
4. **¿Es suficiente Lj/H?** No como escalar único: es necesario pero insuficiente.
   (i) En rig, Lj/Lpath(SR) es invariante de escala (sensibilidad plana a Uj/Cj:
   hallazgo del banco) — no discrimina régimen. (ii) La correlación de chorro libre
   sobrepredice en confinamiento (Lj lejano 1,8·H en Cartwright: el chorro gira y
   choca antes). (iii) Penetración alta puede *empeorar* (cortocircuito si Lj>Lpath;
   vórtices atrapadores si rompe la estructura toroidal, cf. Epstein boost).
   Lj/H debe complementarse con orientación/foco y con el criterio de llegada al escape.
5. **¿Qué formulación representa mejor mezcla+desplazamiento?** En rig: A (empírico
   reconstruido) ≪ B < C < D. Pero Areconstruido no es predictivo (ajusta la curva que
   dice predecir). Entre predictivos sin ajuste de familia: C (0,070) > B (0,032, pero
   usa la categoría de las demás familias, que en un motor nuevo sí se conoce) > D.
   Recomendación: B como prior categórico + C como corrección dinámica, con banda
   entre ambos. D necesita reformulación (su salida por volumen actual lo penaliza).
6. **¿Cómo estimar el cortocircuito?** Tres vías concordantes: (a) S(SR) de Blair90
   por familia/categoría; (b) llegada del chorro: S crece cuando Lj supera la distancia
   transfer→escape (Xu: a_geom grande y b_geom pequeño aumentan cortocircuito);
   (c) Sher: parámetro de cortocircuito ε independiente de régimen/carga (propiedad
   del diseño, s=0,81). En motor: bypass realizado ≤ outflow concurrente (ya en Dino).
7. **¿Perfiles personalizados sin motor construido?** Sí, como *hipótesis acotada*:
   procedimiento de 8 pasos en `07-arquitectura.md` (geometría→Dino→Lj/entrainment→
   SEv(SR)→params admisibles→export). La incertidumbre honesta es SEv ±0,05–0,07;
   presentarlo como predicción sin banda sería deshonesto.
8. **Papel de CFD:** caracterizador fuera de línea (banco de chorro → sector de cilindro),
   nunca sustituto del 1D en el bucle de diseño. Protocolo y viabilidad en `06-*.md`.
9. **Precisión justificable hoy:** SEv ±0,03 (categoría conocida, familia hermana),
   ±0,05–0,07 (geometría nueva, modelos B/C), atrapado ±7–10 %. Nada mejor sin rig/CFD.
10. **Implementación para Codex:** ver plan en `07-arquitectura.md` §3 (orden: perfil
    usuario B96 → regla Lj dinámica opt-in → geometría de transfers por chorro →
    exportación de perfil generado con procedencia).
11. **Experimentos que faltan:** rig de barrido con geometría *publicada completa*
    (ángulos/áreas) en ≥3 cilindros que varíen orientación manteniendo área;
    PIV/LDV con pistón móvil; SEv(SR) a 2–3 regímenes para separar St de geometría.
12. **¿Sirve para el V4?** Sí como metodología (caracterizar cada cilindro antes de
    construir), no como licencia para simularlo ya: la consigna lo prohíbe y además
    faltan P1 en Dino (perfil propio) para que el resultado signifique algo.

## Dictamen
La conexión geometría→barrido es real pero está **subdeterminada por los datos públicos
de Blair**: las curvas son excelentes; la geometría que las produjo no se publicó.
Por tanto la metodología correcta es: prior categórico (B) + dinámica de chorro (C)
con banda, CFD de caracterización para cilindros nuevos, y rig cuando exista prototipo.
Generar perfiles «automáticos» sin esa cadena fabrica precisión falsa. El procedimiento
de 8 pasos propuesto produce perfiles admisibles con incertidumbre declarada — eso es
lo máximo defendible antes de construir el motor.
