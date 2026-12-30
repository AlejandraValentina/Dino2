# Parámetros y unidades

| Familia | Magnitudes principales | Unidades de trabajo | Advertencia |
|---|---|---|---|
| Geometría motor | diámetro, carrera, biela, áreas, volúmenes | SI internamente; UI puede mostrar mm, mm², cm³ | confirmar escala importada |
| Motor | régimen, presión, temperatura, masa/caudal | rpm, Pa/bar según control, K, kg/kg·s | conservar definición y referencia |
| 2T | ángulos de puerto, RPM, caudales, masa residual/fresca | grados de cigüeñal, rpm, SI | barrido/modelo tiene dominio propio |
| 4T | fase/alzada de válvula, trabajo, torque, BSFC | grados, m, J, N·m, unidades rotuladas | indicada/brake/ideal no son intercambiables |
| Optimización | límites, objetivo, seed, presupuesto | unidad del parámetro/objetivo | verificar binding al solver |
| CAD | coordenadas de DXF | mm cuando `$INSUNITS=4` | no equivalen a tolerancia de fabricación |
| Calibración | observado y sigma | unidad del observable | sigma y covarianza deben tener misma unidad |

Convenciones completas por ecuación están en `docs/referencia-cientifica.md`, `docs/modelo-2t.md`, `docs/modelo-4t.md` y el manual técnico de abajo. CSV de desarrollo usa punto decimal invariante y nombres de columna con sufijo de unidad.
