# Referencias y conjuntos de datos

Las referencias se usan para identificar métodos y observables. No se importan números de una geometría a otra sin equivalencia documentada.

| Fuente | Qué aporta | Qué no permite concluir para Dino2 |
|---|---|---|
| Ortenzi, F.; Bossaglia, A. “A One-Dimensional Numerical Model for High-Performance Two-Stroke Engines”, *Energies* 16 (2023), 4947. [DOI](https://doi.org/10.3390/en16134947) | Modelo 1D 2T, X30 Senior/Junior y Screamer III, curva publicada y discusión de conservación en frontera. | El RMSE publicado (~0,5 kW) no es evidencia independiente de Dino2; el artículo usa sus propios datos/cierres. |
| Malzuabi, M. A. tesis de TCC-III, University of Michigan. [PDF](https://deepblue.lib.umich.edu/bitstream/2027.42/162972/1/malzuabi_1.pdf) | Geometría TCC-III y condiciones/estadística agregadas. | No se ha trazado un ID de sesión de la traza importada a una fila específica del banco. |
| Cahoon, tesis de Queen’s University Belfast sobre flujo no estacionario en un Greeves 380 2T. [PDF](https://pureadmin.qub.ac.uk/ws/portalfiles/portal/612264914/Unsteady_gas_flow_through_a_naturally_aspirated_two_stroke_internal_combustion_engine..pdf) | Prestaciones de tres variantes, presión-tiempo en cilindro/ductos y descripción del banco. | Curvas de presión aún no digitalizadas en el conjunto reproducible aquí; variantes y topología no coinciden con X30 ni con el 2T de puertos/láminas de Dino2. |
| Bosch Research, Bosch Engine Datasets. [Repositorio y licencia](https://github.com/boschresearch/Bosch-Engine-Datasets) | Datos de trayectorias y salidas de motor, licencia CC-BY-SA-4.0 declarada en el repositorio. | No es presión angular resuelta; es inadecuado para ajustar/validar trazas de presión o dinámica de ductos. |
| Metghalchi–Keck y correlaciones de transferencia térmica, documentadas en `docs/referencia-cientifica.md`. | Correlaciones y contexto para cierres termodinámicos. | Correlación/cierre no equivale a medición independiente del cilindro de interés. |
| Blair y bibliografía 2T ya enumerada en `docs/referencia-cientifica.md`, `docs/datos-experimentales-2t.md`, `docs/modelo-2t.md`. | Métodos de barrido, Cd, intercambios y dinámica de gases. | Sus parámetros dependen de definición de área, geometría, gas, sentido y régimen; no son universales. |

## Datos con trazabilidad local

- TCC: `../experimental-validation-13/tcc-iii/fuente.md`, `chamberPressure.txt`, perfiles de alzada y `engine.json`.
- X30: `../experimental-validation-13/x30-comparacion.csv`, configuración y metadatos en `../experimental-validation-13/x30-root-cause/`.
- Greeves: `../experimental-validation-13/greeves/fuente.md`, prestaciones tabuladas y análisis `../experimental-validation-13/casos.md` / `continuacion-focalizada.md`.
- La existencia local no convierte un dato publicado en un dato de uso libre: conservar atribución, licencia y condiciones del repositorio/tesis antes de redistribuir los ficheros.

## Vacíos que bloquean validación independiente

1. TCC: clave de sesión y contornos sincronizados con la traza; calibración/incertidumbre del canal y correlación de muestras.
2. X30: curva original de banco con incertidumbre, identificación de motor/escape/condición y una nueva sesión o puntos reservados antes de calibrar.
3. 2T: digitalizar presión Greeves con calibración de ejes/fase, y reconstruir de forma verificable la doble salida y la entrada por pistón.
4. 4T: un conjunto abierto con geometría, eventos/alzada, condiciones de admisión/escape, combustible, presión de cilindro y repetición/instrumentación de la misma sesión.
5. Todas las campañas: incertidumbre de medición por observable y covarianzas cuando un mismo instrumento o procesamiento genera varias series.
