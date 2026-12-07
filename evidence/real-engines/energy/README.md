# Resultados del diagnóstico energético

Consulta el [informe científico y los comandos de reproducción](../../../docs/diagnostico-energetico-2t.md). La campaña nueva cubre ambos X30 entre 6.500 y 16.000 RPM, una variante térmica declarada antes de la comparación, 32 configuraciones factoriales, cinco variantes Aprilia de contraste, cuatro comparaciones en los X30 con distinto contorno y un barrido LJ465Q. La referencia es el operador de **bc283b1** y las curvas originales mantienen su procedencia.

| Archivo | Contenido |
|---|---|
| [audit-142.csv](audit-142.csv) | Auditoría de todas las filas de la matriz histórica, incluyendo el dominio del modelo |
| [balances.csv](balances.csv) | Flujos y trabajo por ciclo en cada caso 2T periódico, en unidades SI salvo las columnas documentadas |
| [curves.csv](curves.csv) y [paired.csv](paired.csv) | Banco, reproducción, alternativa térmica, errores en potencia y par, y descomposición del efecto de la restricción |
| [factorial-design.csv](factorial-design.csv) y [factorial.csv](factorial.csv) | Diseño codificado, potencia y dominio. Efectos alto menos bajo, incluidos los alias de interacción |
| [waves.csv](waves.csv) y [waves.png](waves.png) | Indicadores de la cara de escape en todo el ciclo y mapas por distancia desde lumbrera |
| [scavenging.csv](scavenging.csv) y [scavenging.png](scavenging.png) | Fracción fresca, atrapamiento por alimentación neta e ideales de mezcla y desplazamiento |
| [outside-domain.csv](outside-domain.csv) | Motivo de salida de dominio por corrida |
| [lj465q-curve.csv](lj465q-curve.csv) | Regresión 4T, incluida conservación y consumo específico |
| [summary.json](summary.json) | Cobertura, RMSE en regímenes compartidos, conservación e identificabilidad |

En ondas, la depresión positiva indica presión bajo el depósito. La temperatura y la velocidad acústica proceden de la primera celda del escape. El retorno fresco del archivo de ondas se integra sobre las muestras de la traza angular y el balance conserva el valor integrado en los pasos del solver. Los ideales del gráfico de barrido suponen masa constante, sin inversión de flujo y mezcla isotérmica. Se usan como referencias de forma ante una simulación no isotérmica con retorno. El gráfico usa fracción fresca en cilindro. El CSV informa además el atrapamiento por unidad de masa alimentada.

En las columnas de resumen energético, las energías químicas de admisión exterior y de descarga al exterior se refieren al potencial de oxidación del combustible, CO e H₂. Las contribuciones de fricción y el límite ideal se expresan por ciclo o en kW según el nombre de la columna. Las fases CA10, CA50 y CA90 son de masa reaccionada prescrita, en grados después de PMS. La comparación de pares del banco usa el par derivado de la misma medida de potencia.

![Curvas de potencia X30](x30-curves.png)

![Balances energéticos comparativos a 11.500 RPM](energy.png)
