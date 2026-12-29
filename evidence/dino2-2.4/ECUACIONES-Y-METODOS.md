# Fuente geométrica MUSCL en ductos cuasi‑1D

## Ecuación y unidades

Para el momento axial de Euler cuasi‑1D en un ducto de área `A(x)`, la fuente geométrica integrada en la celda es

`F_A = ∫[xL,xR] p(x) dA/dx dx`  `[N]`.

En `DuctMesh`, MUSCL reconstruye presión linealmente entre las caras de celda. Para esa reconstrucción `dp/dx` es constante. Por integración por partes,

`F_A = pR·AR − pL·AL − (pR − pL)·V/Δx`,

porque `V = ∫ A(x) dx` `[m³]`. Cada término tiene unidades `Pa·m² = N`. La tasa de momento por volumen es `F_A/V` `[N/m³]`.

La forma anterior integra exactamente la fuente para una presión lineal reconstruida y el volumen geométrico de celda usado por el solver. En FirstOrder, `pL=pR=pCentro` y la expresión se reduce a `pCentro·(AR−AL)`, por lo que se mantiene el esquema previo como referencia. No se altera el flujo HLLC/HLL, el CFL ni los flujos de especies/energía.

## Hipótesis y límites

- Flujo compresible no estacionario, área variable, promediado en sección; sin resolver perfiles 2D.
- La presión de cada celda se reconstruye con la pendiente MUSCL limitada existente.
- `V` es la integral geométrica de área ya empleada para almacenar las variables conservadas.
- La identidad es exacta para la presión reconstruida; el error restante incluye reconstrucción, flux, frontera e integración temporal.
- La verificación de boquilla usa aire caloríficamente perfecto y una solución isentrópica analítica; no es validación experimental.

## Fuentes técnicas consultadas

- Toro, Spruce y Speares, “Restoration of the contact surface in the HLL-Riemann solver”, *Shock Waves* 4 (1994), 25–34. Referencia metodológica para el flujo HLLC conservativo; [DOI 10.1007/BF01414629](https://doi.org/10.1007/BF01414629).
- Zhang y Shu, “On positivity preserving high order discontinuous Galerkin schemes for compressible Euler equations on rectangular meshes”, *Journal of Computational Physics* 229 (2010), 8918–8934. La positividad de métodos de alto orden requiere compatibilidad de reconstrucción y paso; [DOI 10.1016/j.jcp.2010.08.016](https://doi.org/10.1016/j.jcp.2010.08.016).
- “Internal Combustion Engine Modeling Framework in Simulink: Gas Dynamics Modeling”, formulación cuasi‑1D no estacionaria con área, fricción y calor; [DOI 10.1155/2020/6787408](https://doi.org/10.1155/2020/6787408).
- NASA, “On Positivity Preserving Finite Volume Schemes for Compressible Euler Equations”, NASA‑CR‑191534 (1993); [ficha y manuscrito](https://ntrs.nasa.gov/citations/19940014844).

La forma de fuente integrada es una derivación propia aplicada al solver; no se copió código de terceros.
