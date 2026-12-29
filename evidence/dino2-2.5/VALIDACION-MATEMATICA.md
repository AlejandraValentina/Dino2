# Verificación matemática y numérica

Pruebas focalizadas Release ejecutadas con SDK local .NET 10.0.404/runtime 10.0.15:

- `CORE-4T.log`, exit 0: **28/28 grupos**; contiene familias de movimiento, perfiles periódicos, cinemática/contacto, balancín, resorte, geometría de 125 cc, integración con ciclo, Pareto, persistencia CSV/JSON y regresión física 4T previa.
- `DESKTOP-4T.log`, exit 0: **53/53**; además abre el panel de diseño, genera perfil trazable y adjunta tapa conceptual a la configuración usada por el solver.

Resultados sintéticos consignados por las pruebas: LSA 110° de árbol, perfil de válvula máximo 8 mm, presión máxima de contacto (fixture directo) 30.926°, fuerza resorte `140.84–459.16 N`, `fn=117.54 Hz`, razón evento/fn 0.425 y margen de bloqueo 12.00 mm. Fixture tapa 54 × 54.5 mm da Vd 124.817 cm³, CR 10.5 y área-tiempo efectiva geométrica pico 6.283 cm². Pareto tiene 3 candidatos evaluados, frente `[2]` en la seed 251024.

Refinamiento espacial/temporal preexistente 4T: el barrido documentado en la suite mantiene work alrededor de `488.69312 J` al variar paso 1, 0.5, 0.25°; el benchmark de 11 RPM informa mediana 546.66 ms, 107981 pasos aceptados, 1018 rechazados y 1307988 evaluaciones RHS (runtime instalado). Estos resultados corresponden al fixture de regresión, no a la tapa conceptual.

La diferencia de torque sintético entre fallback histórico y CSV sintético demuestra que la traza incide en el ciclo. No es comparación experimental, ni prueba de exactitud de modelo de válvula ni convergencia espacial/entre ciclos de un motor real. La precisión del derivado de jerk y el perfil cad se verifica matemáticamente por fixture, no por metrología.
