# Investigación científica y decisiones de 2.4

La modificación implementada deriva del balance cuasi-1D de momento con área variable. Para presión MUSCL lineal en una celda, `∫p dA = [pA] − ∫A dp`; usando `V=∫A dx` y pendiente constante, el término exacto para el perfil reconstruido es `pR·AR − pL·AL − (pR−pL)·V/Δx`. La derivación dimensional y las hipótesis están en `ECUACIONES-Y-METODOS.md`.

Fuentes de método consultadas: Toro, Spruce y Speares (1994), flujo HLLC, DOI 10.1007/BF01414629; Zhang y Shu (2010), positividad en esquemas de alto orden, DOI 10.1016/j.jcp.2010.08.016; Yoon (2020), formulación cuasi-1D de gases, DOI 10.1155/2020/6787408; NASA-CR-191534 (1993), esquemas de volumen finito con positividad. Se enlazan desde `ECUACIONES-Y-METODOS.md`.

La evidencia de 2.4 es verificación matemática y comparación de solver. No se descargó ni usó código propietario; no hay nueva validación experimental de motor. La literatura por sí sola no valida los coeficientes de descarga, combustión, pared, impedancia ni el modelo de barrido del proyecto.
