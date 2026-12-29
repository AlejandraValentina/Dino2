# Investigación científica para la dinámica de gases 1D

## Fuentes técnicas y uso

| Fuente | Uso | Límite de transferencia |
|---|---|---|
| Toro, Spruce y Speares (1994), HLLC, DOI [10.1007/BF01414629](https://doi.org/10.1007/BF01414629) | Contexto de flujo de Riemann conservativo y restauración de contacto | El flujo existente no fue reemplazado; no se copia código |
| Zhang y Shu (2010), positividad en esquemas de alto orden, DOI [10.1016/j.jcp.2010.08.016](https://doi.org/10.1016/j.jcp.2010.08.016) | Marco de consistencia entre reconstrucción, paso y positividad | No se implementó su limitador DG/FV ni se declara garantía global |
| Yoon (2020), formulación de dinámica de gases cuasi‑1D, DOI [10.1155/2020/6787408](https://doi.org/10.1155/2020/6787408) | Conservación y términos geométricos con sección variable | Modelo independiente; no valida coeficientes de Dino2 |
| NASA‑CR‑191534 (1993), esquemas de volumen finito con positividad, [ficha y manuscrito](https://ntrs.nasa.gov/citations/19940014844) | Antecedente de positividad en Euler compresible | No se incorporó un algoritmo NASA al producto |
| G. P. Blair, *Design and Simulation of Two‑Stroke Engines*, SAE R‑161 (1996), cap. 3, [capítulo público](https://www.dragonfly75.com/motorbike/2StrokeDesign.pdf#page=235) | Definiciones SR/SE/TE y cierres ideales de barrido | Curvas de referencia isobáricas/isotermas, no potencia ni validación experimental |
| J. B. Heywood, MIT 2.61, *Gas Exchange Processes*, [notas docentes](https://web.mit.edu/2.61/www/Lecture%20notes/Lec.%2008%20Gas%20exchange%20processes.pdf#page=8) | Definiciones de barrido, entrega y atrapamiento | Material docente; no medición de X30 |
| Merker y Gerstle, SAE 970358 (1997), [DOI 10.4271/970358](https://doi.org/10.4271/970358) | Taxonomía de modelos de barrido | Resumen bibliográfico; no se derivan parámetros de un abstract |
| Bozza y Gimelli, SAE 2004‑01‑0999, [DOI 10.4271/2004-01-0999](https://doi.org/10.4271/2004-01-0999) | Contexto de cierres multizona 1D en 2T | Sin texto/datos completos no se importan coeficientes |

## Contribución comprobada

La derivación integrada en 2.4 parte de la ecuación cuasi‑1D de momento y la reconstrucción MUSCL lineal de presión. La integración por partes da el integral exacto del término geométrico para ese perfil: `pR·AR − pL·AL − (pR−pL)·V/Δx`. Las unidades son N. FirstOrder conserva el resultado histórico. La evidencia analítica de boquilla suave en `NOZZLE-CONVERGENCE.csv` mide órdenes y balances.

La mejora es un cambio físico‑numérico del operador espacial: representa correctamente el trabajo axial de presión en área variable para el polinomio de presión reconstruido. No demuestra orden global de segundo grado, captura de choque, ni fidelidad de onda de escape. Los resultados verifican el método en dominios acotados; no son calibración experimental.

## Investigación que queda limitada por datos

Blair y Heywood respaldan nomenclatura y cotas ideales. No permiten descomponer las diferencias del X30 entre masa atrapada, cortocircuito, ondas, flujo inverso, coeficientes de descarga, bombeo, combustión y fricción. Para ello hacen falta presiones simultáneas en cilindro/escape, caudales por fase, tracer/pureza, geometría de puertos y descarga calibrada, señal de par/potencia con incertidumbre y repetibilidad. Las cifras 2.2/2.3/2.4 están separadas en `COMPARACION-X30.csv`; potencia simulada más alta no implica mejor predicción.
