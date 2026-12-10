# Convergencia del acoplamiento 2T con dos transfers

Banco: SCRE, 4.000 RPM, dos runners asimétricos (área 60/40 %, longitudes 0,15/0,19 m; gargantas 0,08/0,07 m), frontera de recuperación. Hay tres ramas: refinamiento conjunto (malla 12/24/48 y paso 0,65/0,325/0,1625°), espacial puro (malla 12/24/48 a paso 0,65° fijo), y temporal (12 celdas, paso 0,65/0,325/0,1625° y Courant 0,44/0,22/0,11). La tolerancia de periodicidad se mantuvo fija en todos los niveles. CSV comparativo: `convergencia-2t-independiente.csv`. Reproducir todas las ramas con `ejecutar-convergencia-2t.ps1`; para repetir solo la rama espacial, ejecutar `ejecutar-convergencia-2t.ps1 --spatial-only`.

## Lectura

- El barrido temporal es estable: nivel 1→4 cambia potencia −0,026 %, masa atrapada −0,026 %, presión pico −0,015 %, SR máximo +0,012 % y los máximos de caudal por runner menos de 0,01 %. En este caso la resolución temporal es adecuada frente a la espacial ensayada.
- El barrido espacial puro a paso 0,65° fijo cambia potencia +8,52 %, masa atrapada +5,63 %, presión pico +4,33 % y eficiencia de atrapamiento +6,05 % entre mallas 12 y 48. El patrón coincide con la rama espacio-tiempo, aislando la sensibilidad dominante en la malla.
- Los caudales por runner suben 11,74 % (A) y 11,40 % (B) de malla 12 a 48, mientras las asimetrías impuestas se mantienen. Persisten cambios de 4 % aproximadamente por cada duplicación de malla; no se observa convergencia espacial asintótica y no se extrapola un valor físico convergido.
- Inventario zonal disponible en la traza pública: máximo de masa de la zona de desplazamiento; no se exponen series completas de inventarios de bulk, mezcla y trazador por zona para un estudio de orden formal. SR, eficiencias y este inventario están tabulados junto con las salidas principales.

Las tres ramas separan temporalmente el error de paso del error de malla. En estas condiciones, domina el error espacial; bajar más el paso no compensaría la falta de refinamiento de malla.
