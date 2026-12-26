# Validación 4T

## TCC-III

La reproducción de presión da RMSE 0,24854715692988819 bar sobre 1440 puntos, MAE 0,10199528216221586 bar y sesgo +0,09310976242436488 bar. El pico calculado supera la observación en 1,094704641250527 bar y queda +0,5 CAD. Por fase, el error es pequeño en intercambio y mayor con cilindro cerrado: admisión/intercambio 0,0186 bar; compresión 0,3665; expansión 0,4756; escape 0,0241 (RMSE en el protocolo previo). La señal apoya la localización del desacuerdo, no identifica su causa.

La comparación se conserva sin recentrar la presión ni ajustar el modelo al pico. La traza candidata es experimental según la fuente que la distribuye, pero no está enlazada inequívocamente a una corrida concreta de la tabla agregada. Tampoco hay incertidumbre de canal/covarianza para la digitalización concreta. Por ello, no se denomina validación experimental independiente.

## Refinamiento y escenarios

El caso archivado muestra máximo cambio puntual 0,0006122614873 bar tras refinamiento. RMSE casi idéntico (0,2485472 vs 0,2485582 bar en el caso refinado, según resumen de campaña), por lo que la discrepancia de 0,25 bar no está dominada por esa perturbación numérica. El escenario adiabático empeora a 0,6800 bar; pared externa reduce a 0,2352 bar, pero esa pequeña reducción no es causalmente identificable. Cd 0,60 y 0,80 producen 0,2788 y 0,2219 bar. La respuesta correlacionada entre pared y Cd impide aislarlos con presión sola.

## Conclusión

El 4T verifica la cinemática, balances y ciclo frente a pruebas de código; TCC revela desacuerdo sistemático cerrado y una base experimental incompleta. No se ajustan masa, temperatura, Cd, coeficiente térmico, IVC o blow-by al único perfil. No hay conjunto público utilizable localizado aquí que reúna presión angular y condiciones de borde completas de un 4T equivalente para un segundo contraste independiente.
