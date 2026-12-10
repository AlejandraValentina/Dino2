# 07 — Capacidad predictiva, identificabilidad y protocolo de validación

## 1. Demostración (banco `sensitivity_identifiability.py`)
Modelo reducido (atrapado + Wiebe cerrado + Hohenberg escalado + fricción), LHS N=240:
correlaciones Spearman con la potencia: masa atrapada +0,96; duración −0,15; SOC −0,01;
m +0,11; multiplicador térmico −0,12; fricción −0,18. Con pmax: duración −0,64; masa +0,61;
SOC −0,34. **11 de 240 casos** reproducen la potencia base a ±1 % con pmax desviado >5 %
(`resultados/iso_power.csv`): existen manifolds iso-potencia físicamente distintos.
Conclusión falsable: calibrar {atrapado, fase, duración, calor, fricción} contra
potencia sola es no-identificable por construcción. Cada parámetro necesita su observable:
atrapado→DR/TE/BSFC; fase/duración→p(θ) (CA10/50/90); calor→T_esc y balance;
fricción→motored o Δ entre indicated y shaft; Cd→caudal estacionario o p_esc(θ).

## 2. Protocolo de validación cruzada (propuesto, normativo para Dino)
1. **Congelar entradas** con procedencia por dato (categorías de `docs/investigacion/fuentes.md`).
   Sin procedencia, el dato no entra.
2. **Verificación primero**: conservación independiente (∫p·dV, flujos netos), convergencia
   de malla/paso en los observables declarados (no solo potencia), periodicidad con
   semillas múltiples.
3. **Validación por subsistema**: QUB-SP (ondas), rig de Cd (caudal), rig de barrido
   (SEv(SR)), motored (fricción/calor), p(θ) en régimen documentado.
4. **Motor completo con observables múltiples simultáneos**: potencia + p(θ) cilindro +
   p a 100 mm escape + DR/TE armonizados (F2) + BSFC. RMSE por observable, sesgo y
   rpm de pico reportados por separado — nunca un escalar único.
5. **Cruzada entre motores**: calibrar en A, predecir B sin retocar (solo geometría y
   perfiles medidos de B). Aceptación: pico ±250 rpm, potencia ±10 % en B sin ajuste.
   Si falla, el modelo no generaliza: se reporta, no se re-calibra en silencio.
6. **Sensibilidad global** (Morris/Sobol) antes de optimizar: parámetros con índice
   <0,05 se fijan con prior; los dominantes se miden, no se ajustan.
7. **UQ**: propagar bandas de entrada (Cd ±0,05–0,1, perfil entre familias, T_pared)
   hasta bandas de salida; publicar intervalos, no curvas únicas.
8. **Artefactos**: cada predicción lleva configuración congelada, versión de código
   (hash), semilla y trazas. Sin artefacto no hay resultado.

## 3. Errores compensatorios: diagnóstico Cartwright (caso de estudio)
Síntoma: potencia +12 % sobre medido (29,2 vs 26,0 kW) con presión de expansión
todavía −7,6 bar. Descomposición (auditoría previa + banco 02): atrapado +21 %
(139 vs ~115 mg implícitos) dispara el pico (110,7 bar); quemado ~2° temprano y
calor por T_mezcla vacían la expansión. Ningún subsistema solo explica el patrón:
hace falta corregir F1+F4+F6 a la vez y re-auditar. Esto es exactamente el fallo que
el paso 5 del protocolo caza: en X30, la misma corrección sube magnitud pero desplaza
el pico +500…+2500 rpm (F12).

## 4. Diseño de experimentos para discriminar modelos
Para separar barrido de combustión: variar SR (restricción de escape) a combustión
fija y registrar TE_O₂ + p(θ) — el barrido mueve TE, la combustión no.
Para separar calor de fase: motored a igual régimen (sin inyección) mide calor+fricción
sin combustión. Para Cd: banco de flujo estacionario por puerto y sentido.
Mínimo experimental por motor nuevo: geometría completa, Cd por puerto, SEv(SR) de rig
o CFD validado, p(θ) a ≥3 regímenes, DR/TE con denominador declarado. Sin eso,
el motor es «no reproducible» (clase D del catálogo) y solo sirve de ilustración.
