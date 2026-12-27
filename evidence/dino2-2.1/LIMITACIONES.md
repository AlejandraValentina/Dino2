# Limitaciones abiertas

1. No hay validación experimental nueva ni un modelo de barrido que reduzca la discrepancia X30/Cartwright de manera no calibrada. Se conservan los modelos de 2.0 y sus bandas de incertidumbre.
2. Cinco regímenes Junior de 14.000–16.000 rpm salen del dominio `residual ≤ 0,30` de oxidación parcial. No se aumentó el umbral.
3. Los datos no identifican por separado descarga por lumbrera, mezcla de chorro, pérdidas térmicas, corto circuito y onda de retorno.
4. La orientación y forma 3D de transfer no se simula como campo de velocidad; la regla de alcance no representa colisión con pared, curvatura o interacción de múltiples chorros.
5. Cd dinámico, respuesta térmica local, no uniformidad por cilindro, deformación, lubricación y variación de ciclo requieren caracterización propia.
6. El Pareto 2T nuevo es una búsqueda de grilla de 1–2 dimensiones, hasta 96 candidatos, sin checkpoint, reanudación, sensibilidad robusta ni UI específica. Aún no cubre todos los objetivos de consumo/presión/temperatura y fabricación que pide el proyecto.
7. No existe un ensayo integrado de extremo a extremo de edición Desktop → guardar/reabrir campaña Pareto. No se declara esa integración.
8. El portable 2.1 aún debe construirse y probarse contra este commit final limpio; runtime local disponible: .NET 10.0.16 y .NET 3.1.32.
9. La literatura permite contrastar mecanismos, pero no validar cuantitativamente el motor X30 sin mediciones de sus condiciones reales.
