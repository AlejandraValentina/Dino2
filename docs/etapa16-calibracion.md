# Etapa 16 · estado de calibración

## Linaje y alcance ejecutado

La rama `stage16/calibration` parte del cierre `82a137fa12ca4b24ffdeb44895fe3b60340c76b6`, descendiente del código certificado `7a3baa3f21ad315bf67fd71a7333070e2cd2fe07`. El cierre y el portable de etapa 15 se preservan. Este worktree no modifica la rama certificada ni la de integración.

Se añadió una primera infraestructura reproducible en `Dino2.Core.Calibration`: problemas y observaciones tipados, incertidumbre por observación, parámetros acotados/fijados/con prior de medición, importación CSV, búsqueda acotada multiarranque, objetivo ponderado, Jacobiano central, espectro de valores singulares, covarianza local conjunta, correlaciones, residuos blanqueados, modos competidores, hash de entradas y contabilidad de presupuesto. La CLI admite campañas JSON (`--calibrate`) y diseño más observaciones CSV (`--calibrate-csv`). Desktop abre campañas, muestra origen y estado inferencial, y exporta diagnósticos.

**Límite de implementación actual:** el evaluador incorporado solo admite `linear-feature`. No invoca todavía los simuladores 2T/4T ni modifica sus configuraciones efectivas. Las características deben proceder de un modelo externo documentado; no se debe presentar una calibración hecha con ellas como ajuste de un cierre físico de Dino2. Los intervalos son aproximaciones gaussianas lineales locales, no perfiles ni posteriores. Aún no hay caché de simulaciones, ejecución paralela de condiciones, covarianza completa entre observaciones/bloques, propagación de entradas geométricas, protocolo de estados del solver ni un custodio independiente.

## Fuentes experimentales y admisión

La revisión de catálogo no encontró archivos crudos locales admitidos para los motores o bancos objetivo. No se creó ni se publicó una curva experimental digitalizada en esta etapa. El inventario existente en [FUENTES-EXPERIMENTALES.md](../../dino2-research/stage15-certification/FUENTES-EXPERIMENTALES.md) distingue estos materiales; el estado observado se concreta así:

| Fuente | Material accesible encontrado | Admisión para ajuste en esta ejecución |
| --- | --- | --- |
| Honda RS125 / QUB, [SAE 2004-01-3561](https://saemobilus.sae.org/papers/validation-a-computer-simulation-a-high-performance-two-stroke-motorcycle-racing-engine-2004-01-3561) | Ficha del artículo describe banco a plena carga 9000–13000 rpm, potencia/BMEP/entrega y presiones de cilindro/escape. | No admitido: ficha editorial, no series crudas, trazas ni geometría completa/licencia de datos verificada. |
| 125 cm³ de Luján et al., [UPV/RiuNet](https://riunet.upv.es/server/api/core/bitstreams/68e49167-542a-4570-b567-a356cfddc481/content) | Tesis completa y curvas experimentales publicadas; describe banco de flujo, banco de impulsos y banco motor. Presiones en cilindro, cárter, admisión/transfer y escape, además de puntos de prestaciones. La propia tesis reporta resonancia de 900 Hz en una toma de presión. | No admitido: requiere digitalización por curva con escala/resolución y covarianza, asignación inequívoca de variante y régimen, metadatos instrumentales y revisión de permisos de cada serie. No convertir figuras ni resultados del modelo en medidas exactas. |
| Suzuki TS125 / Jones, [Adelaide](https://digital.library.adelaide.edu.au/items/bfdc255a-2118-44cc-891e-4f4aa9c6ab2b) | Tesis doctoral completa accesible; describe motor y ensayos de propagación/reflexión de pulsos en tubos y presenta figuras de presión/ruido. | No admitido: no hay datos sincronizados crudos recuperados; geometría de ensayo y error de digitalización deben separarse de la curva del motor. El motor usa admisión por lumbrera y no representa la familia de lámina. |
| Michigan [TCC-III](https://volker-sick.engin.umich.edu/home/downloads) | El sitio del grupo anuncia depósitos motored/fired con geometría, PIV e imagen de llama. | Descarga bloqueada en esta ejecución: el enlace DOI resuelve a Deep Blue, cuyo endpoint devolvió HTTP 403/Cloudflare. Además, PIV 2D no es directamente un observable de la ruta 0D/1D calibrable. No se importaron datos derivados de terceros. |
| SAE 2001-01-3317 / Torregrosa et al. | Ficha de artículo sobre bancos estacionario/de impulso y presión de motor 50 cm³. | No admitido: no se obtuvieron series, condiciones por fichero ni derechos de redistribución. |
| NACA, NASA, Caltech y Cahoon | Referencias históricas, de propiedades, topología o figuras; algunas tesis/informes son descargables. | Referencia/contraste solamente hasta comprobar correspondencia de ruta, planos, condiciones y derechos. NASA TM-4513 es una base de propiedades, no una medición de motor. |

Los impedimentos experimentales son concretos: no se ha seleccionado ni instrumentado un ejemplar físico; no hay número de serie/montaje, certificados de sensores, PMS sincronizado, campañas con réplicas y covarianza, medidas independientes de geometría y áreas, mapa de descarga en ambas caras, ensayo mecánico de lámina, motorizado con presión/par, escalones térmicos, ondas de boca faseadas ni trazador para barrido. No se infieren esos datos de la especificación nominal de un motor.

## Bancos sintéticos ejecutados

`dotnet Dino2.Cli.dll --calibrate-synthetic evidence/stage16-synthetic-results.json` ejecutó diez fixtures deterministas. El fixture bien condicionado recupera `gain=1.25` y `offset=-0.35`; los demás cubren columnas correlacionadas, deficiencia de rango, datos incompletos, ruido, varios arranques, cotas, agotamiento exacto del presupuesto, un parámetro fijado y dos soluciones simétricas. Los resultados completos, semillas, diagnósticos y residuos están en [stage16-synthetic-results.json](../evidence/stage16-synthetic-results.json). Se probaron además el formato [CSV](../examples/calibration-observations-synthetic.csv) y la [campaña JSON](../examples/calibration-problem-synthetic.json).

Estos bancos verifican el optimizador lineal por características. No verifican identificación del solver, estados periódicos/no periódicos, guardias de dominio, convergencia espacial/temporal ni un motor real. Esos casos quedan pendientes de un adaptador que ejecute el solver certificado y preserve sus contratos.

## Bloques científicos

| Bloque | Estado | Evidencia y límite |
| --- | --- | --- |
| G · Geometría/propiedades | Pendiente | Sin metrología de un espécimen seleccionado. |
| D · Descarga/recuperación | Pendiente | Sin series de banco por cara/sentido y cobertura. |
| L · Lámina | Pendiente | Sin banco mecánico/modal de polímero. |
| F · Fricción | Pendiente | Sin motorizado con presión indicada, par y temperatura. |
| T · Pared/pérdida térmica | Pendiente | Sin termometría, calorimetría y escalones. |
| A · Impedancia acústica | Pendiente | Sin pulsos faseados admisibles bajo cara fija y `ka ≤ 0,25`. |
| J · Transporte/barrido | Pendiente | Sin trazador y balance de recuperación. |
| C · Combustión | Pendiente | Sin presión por ciclo y metrología de PMS/combustible compatible. |

No hay configuración de motor calibrada, parcialmente identificada ni validada experimentalmente. Los parámetros del ejemplo sintético pertenecen exclusivamente al modelo lineal artificial.

## Puertas A0–A5

| Puerta | Estado | Motivo |
| --- | --- | --- |
| A0 · Protocolo | Abierta | No se ha admitido motor, banco, dominio físico ni piloto firmado. |
| A1 · Datos | Abierta | Catálogo bibliográfico localizado; faltan series admitidas, calibraciones y trazabilidad de canales. |
| A2 · Dominio/convergencia | Abierta | No se ejecutaron corridas de ajuste con observaciones experimentales ni cuota numérica por observable. |
| A3 · Identificación | Parcial, sintético solamente | Método recupera parámetros del banco sintético; ningún parámetro de motor se identifica. |
| A4 · Calidad de calibración | Abierta | No hay objetivo físico preregistrado ni residuos experimentales. |
| A5 · Reproducción/reserva | Abierta | El ejemplo es reproducible por semilla/hash local; no hay segundo operador, campaña independiente ni custodio/reserva sellada. |

No se ha iniciado la etapa 17 y no se simula la existencia de reserva o custodio. Antes de cualquier ajuste se deben asignar grupos de motor/geometría/instalación/sesión a desarrollo o reserva; los datos públicos ya consultados para decisiones del modelo se consideran desarrollo, nunca reserva independiente.

## Uso

```powershell
dotnet .\src\Dino2.Cli\bin\Release\net10.0\Dino2.Cli.dll --calibrate-synthetic .\evidence\stage16-synthetic-results.json
dotnet .\src\Dino2.Cli\bin\Release\net10.0\Dino2.Cli.dll --calibrate-csv .\examples\calibration-design-synthetic.json .\examples\calibration-observations-synthetic.csv .\evidence\stage16-csv-result.json
```

Para `--calibrate`, use un JSON completo del contrato `CalibrationProblem`. Cada fila debe declarar condición, observable, medida SI, incertidumbre estándar y características explícitas `feature_<parámetro>`. No se permiten incertidumbres nulas. La clasificación de datos distingue `synthetic`, `experimental-raw`, `experimental-digitized` y `analytical`; declarar una clase no certifica la fuente.
