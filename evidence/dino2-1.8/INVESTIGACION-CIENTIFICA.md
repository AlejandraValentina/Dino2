# Investigación científica y alcance

## Dictamen resumido

Esta revisión separa cuatro niveles de evidencia: implementación de ecuaciones, verificación contra identidades/soluciones numéricas, comparación con medición y validación predictiva independiente. Dino2 1.8 en el commit base tiene una base numérica extensa y reproduce sus dos diagnósticos principales, pero los casos TCC-III y X30 disponibles no constituyen validación predictiva independiente. No se atribuye el desacuerdo a una sola causa cuando la evidencia no identifica masa atrapada, estado térmico, condiciones de borde, geometría efectiva o cierres simultáneamente.

## Preguntas científicas

1. ¿Se reproduce la presión TCC-III conservando fase y sin ajustar la traza? Sí: RMSE 0,248547 bar en 1440 observaciones de una traza digital, con error de pico +1,094705 bar. La procedencia no vincula de forma inequívoca esa traza a una sesión de la tabla citada.
2. ¿Se reproduce la potencia X30? Se reproduce el diagnóstico anterior: 7,061822 kW Senior (19 puntos), 7,021757 kW Junior (15 puntos en dominio). Junior omite cuatro regímenes fuera del dominio UV configurado. La curva procede de una figura usada en desarrollo y carece de incertidumbre por punto utilizable.
3. ¿La discretización explica el error TCC? En el caso concreto archivado, el máximo cambio puntual de presión al refinar es 0,0006123 bar, mucho menor que el RMSE. Esto solo caracteriza ese caso y esas discretizaciones; no valida otros estados ni contornos.
4. ¿Se identificó una corrección física con datos independientes? No. Las sensibilidades prueban que transferencia térmica, Cd y modelo de barrido influyen, pero no separan causas ni justifican retocar parámetros para reducir un único RMSE.

## Evidencia de referencia

- Las comparaciones existentes, datos y protocolo se encuentran en `../experimental-validation-13/`; no se reemplazaron.
- Reproducción nueva desde este checkout y JSON de salida: `../../artifacts/dino2-1.8-baseline-1fe/` (artefacto local ignorado por Git; el comando exacto está en `DIAGNOSTICO-BASE.md`).
- El artículo X30/Screamer presenta un modelo 1D con ecuaciones de Euler en ductos y reporta aproximadamente 0,5 kW de RMSE para sus comparaciones. Es una referencia metodológica, no un criterio transferible de aceptación ni validación de Dino2: [Ortenzi y Bossaglia, Energies 16 (2023), 4947](https://doi.org/10.3390/en16134947).
- El trabajo TCC-III candidato aporta geometría y ensayos agregados, pero la identificación de la curva de presión local con una sesión concreta sigue sin resolverse: [Malzuabi, tesis, University of Michigan](https://deepblue.lib.umich.edu/bitstream/2027.42/162972/1/malzuabi_1.pdf).
- La tesis Greeves describe un 2T de 380 cm³, banco y presión sincronizada en cilindro, admisión, transfer y escape. Su distribución y topología (entrada controlada por pistón y dos primarios de escape) no coinciden con los casos Dino2; es fuente de datos para trabajo futuro con reconstrucción, no sustituto directo: [Queen’s University Belfast, tesis Cahoon](https://pureadmin.qub.ac.uk/ws/portalfiles/portal/612264914/Unsteady_gas_flow_through_a_naturally_aspirated_two_stroke_internal_combustion_engine..pdf).
- El repositorio Bosch entrega trayectorias de operación/emisiones a 10 Hz y hojas de datos de motor estandarizadas; no aporta trazas de presión vs. ángulo para la validación aquí buscada. Licencia declarada CC-BY-SA-4.0: [Bosch Engine Datasets](https://github.com/boschresearch/Bosch-Engine-Datasets).

## Reglas de interpretación

- «PASS» de una prueba de unidad o conservación no significa validación experimental.
- La sensibilidad no es incertidumbre probabilística.
- Una curva de potencia extraída de una figura no tiene precisión instrumental conocida por el mero hecho de tener más decimales en el CSV.
- Las condiciones de banco, las mediciones, el modelo y su protocolo deben permanecer trazables por separado.
- No se ajustan modelos a puntos identificados como independientes reservados para contraste.

## Fases

La matriz de casos, procedencia y brechas está en `BASE-EXPERIMENTAL.md`; el diagnóstico de base en `DIAGNOSTICO-BASE.md`; los mecanismos y su dominio en `MODELOS-FISICOS.md`; resultados por ciclo en `VALIDACION-2T.md` y `VALIDACION-4T.md`; parámetros e identificabilidad en `CALIBRACION.md` e `INCERTIDUMBRE.md`. Los restantes aspectos de producto se describen en `BENCHMARK.md`, `COMPARACION-COMERCIAL.md` y `LIMITACIONES.md`.
