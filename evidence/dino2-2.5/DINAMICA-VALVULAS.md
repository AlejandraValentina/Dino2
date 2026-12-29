# Dinámica preliminar de válvulas

`ValveSpringModel` estima fuerza, inercia, amortiguamiento, fuerza de contacto requerida, frecuencia natural de una masa equivalente, relación entre frecuencia del evento y frecuencia natural y margen de compresión hasta altura sólida. Marca pérdida de contacto cuando el contacto requerido se hace negativo y bloqueo cuando el margen llega a cero.

Caso sintético, 6000 rpm: `fn=117.54 Hz`, razón evento/fn `0.425`, fuerza de contacto `140.84–459.16 N` y margen mínimo `12.00 mm`. Son valores del fixture 2.5, no resultados de motor medido ni recomendación de resorte. El test también fuerza masa/preload/altura extrema y verifica que ambos riesgos se reporten.

Hipótesis: leva prescrita, masa concentrada, rigidez lineal, amortiguamiento viscoso y fuerza de gas constante. No incluye onda/surge del resorte, modos distribuidos, flexión de válvula, elasticidad de balancín/cadena/árbol, impacto, rebote, lubricación, cargas de rodamiento ni fatiga. No certifica resortes, válvulas ni árbol. Para predicción dinámica validada hacen falta datos modales, materiales, fricción, temperatura y mediciones de banco.
