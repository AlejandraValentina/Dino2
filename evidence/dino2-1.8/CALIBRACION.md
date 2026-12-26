# CalibraciÃ³n, sensibilidad e identificabilidad

## Estado de la campaÃ±a de cÃ³digo

La prueba `Physical campaigns calibrate active 0D and ports-v4 Cd map nodes through the solver` cubre, con diseÃ±o sintÃ©tico, nodos de mapa Cd 0D y ports-v4 a travÃ©s de las ecuaciones reales del solver. Configura un punto a 5000 rpm, un nodo libre, un arranque y tres evaluaciones de optimizador. Para cada clase genera primero datos sintÃ©ticos y despuÃ©s corre ajuste y caso marginal con covarianza de nodos fijos. Hay al menos dos modelos, dos truth, dos calibraciones y dos ejecuciones marginales. Cada llamada puede resolver mÃºltiples ciclos periÃ³dicos y el ajuste puede solicitar hasta tres ejecuciones; por tanto, el costo no es â€œtres ciclosâ€.

La ejecución aislada instrumentada terminó con exit code 0 y `1/1 test groups passed`. Completó truth, ajuste y propagación marginal 0D y ports-v4. Tiempo total: 1577,485 s; el marginal ports-v4 tomó 1366,616 s. Los hitos de progreso y los objetivos están en `CALIBRACION-ETAPAS.csv`; el último callback visible no era el fin del trabajo interno. Se mantuvieron los límites físicos y las aserciones.

## Evidencia disponible

## Reproducción aislada instrumentada

La suite ejecutada separadamente en esta rama terminó con 1/1 PASS y código 0. Completó truth 0D, fit 0D (3/3), marginal 0D (3/3), truth ports-v4, fit ports-v4 (3/3) y marginal ports-v4 (3/3). Tiempos y objetivos por evaluación están en `CALIBRACION-ETAPAS.csv`. El callback de la evaluación marginal ports-v4 número 3 ocurrió a 771,218 s; las aserciones y el post-proceso acabaron luego, a 1366,616 s desde el inicio marginal.

El código usa pasos centrales a 0,25 y 0,5 sigma por cada modo de la covarianza de entradas, y vuelve a evaluar la red física en cada perturbación. `CdDifferentialPropagation.Evaluate` invoca dos signos para cada uno de esos dos pasos por modo, más la evaluación del centro. No reducir modos ni pasos numéricos para ocultar el costo.

- Los barridos TCC de Cd y transferencia tÃ©rmica mueven el RMSE, pero no lo cierran ni separan causa.
- En la auditorÃ­a X30 las transferencias 1D y el jet modifican masa atrapada y potencia con desplazamiento del mÃ¡ximo y errores locales; el mismo banco guiÃ³ esas hipÃ³tesis.
- `CalibrationEngine`, `PhysicalCalibrationService`, perfiles de verosimilitud, covarianza e incertidumbre se prueban con campaÃ±as analÃ­ticas/sintÃ©ticas. Pruebas de recuperaciÃ³n de parÃ¡metros sintÃ©ticos son verificaciÃ³n algorÃ­tmica, no calibraciÃ³n experimental.
- No hay parÃ¡metro experimental identificado con datos en un dominio independiente para TCC/X30.

## Riesgos de identificabilidad

En TCC, presiÃ³n de cilindro sola no separa masa atrapada, temperatura de carga, presiÃ³n/alzada de borde, Ã¡rea efectiva, pared, crevices y fugas. En X30, potencia sola mezcla distribuciÃ³n, descarga de lumbreras, cortocircuito, presiÃ³n pulsante y geometrÃ­a acÃºstica de escape, combustiÃ³n, fricciÃ³n y condiciones de banco. Un menor error agregado despuÃ©s de mover varios cierres no indica cuÃ¡l es correcto.

## Protocolo necesario para una calibraciÃ³n legÃ­tima

1. Fijar una sesiÃ³n identificada y congelar configuraciÃ³n/datos antes de ajuste.
2. Definir parÃ¡metros estimables, cotas con fuente, observables con unidades, incertidumbre y covarianza.
3. Ejecutar sensibilidad local/global y rango de matriz de informaciÃ³n; marcar colinealidad y perfiles planos/mÃºltiples mÃ­nimos.
4. Ajustar solo una particiÃ³n declarada; guardar estados fuera de dominio como tales.
5. Congelar parÃ¡metros y evaluar una sesiÃ³n/regÃ­menes reservados sin reoptimizar.
6. Reportar residuo y cobertura por observaciÃ³n, intervalo de incertidumbre y balances. No convertir incertidumbre de parÃ¡metros en error experimental.

Hasta disponer de la sesiÃ³n/mediciones, no se genera una â€œcalibraciÃ³n fÃ­sicaâ€ nueva para los RMSE base.

## Resultado aislado de la campaña sintética

El test `--int-04-campaign` terminó con código 0 y `1/1 test groups passed`. Completó truth, ajuste y propagación marginal para los casos 0D y ports-v4. Tiempo total: 1577,485 s (26:17,485); el marginal ports-v4 tomó 1366,616 s (22:46,616). El callback de evaluación 3 ocurrió a 771,218 s y el servicio siguió en trabajo interno posterior sin callbacks de búsqueda. Los objetivos y tiempos observados están en `CALIBRACION-ETAPAS.csv`.

El proceso usó CPU y terminó normalmente; el bloqueo aparente se explica por latencia de una prueba larga y telemetría limitada, no por deadlock observado. No se redujeron modos, pasos centrales, presupuesto, tolerancias ni criterios. La prueba emplea datos sintéticos: verifica el camino del algoritmo y no valida una calibración experimental de motor.

