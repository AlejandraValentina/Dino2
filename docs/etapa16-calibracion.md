# Etapa 16 · estado de calibración

## Linaje y alcance ejecutado

La rama `stage16/calibration` parte del cierre `82a137fa12ca4b24ffdeb44895fe3b60340c76b6`, descendiente del código certificado `7a3baa3f21ad315bf67fd71a7333070e2cd2fe07`. El cierre y el portable de etapa 15 se preservan. Este worktree no modifica la rama certificada ni la de integración.

Se añadió una primera infraestructura reproducible en `Dino2.Core.Calibration`: problemas y observaciones tipados, incertidumbre por observación, parámetros acotados/fijados/con prior de medición, importación CSV, búsqueda acotada multiarranque, objetivo ponderado, Jacobiano central, espectro de valores singulares, covarianza local conjunta, correlaciones, residuos blanqueados, modos competidores, hash de entradas y contabilidad de presupuesto. La CLI admite campañas JSON (`--calibrate`) y diseño más observaciones CSV (`--calibrate-csv`). Desktop abre campañas, muestra origen y estado inferencial, y exporta diagnósticos.

**Estado actualizado:** además del banco matemático independiente, `Dino2.Storage.PhysicalCalibrationService` conecta campañas con los solvers 2T, 4T y sus dos redes multicilíndricas. Aplica bindings permitidos sobre copias de configuración, conserva hash/revisión/estado/costo por corrida, exige estado periódico y no convierte estados inválidos en residuales. El caché es por vector de parámetros; el paralelismo de condiciones tiene límite configurable. `--generate-physical-synthetic` produce campañas ejecutando el solver indicado. Desktop ahora puede abrir y ejecutar una campaña física, guardar el diagnóstico y la configuración resultante.

El contrato actual admite bindings D, L, F, T, J y C únicamente en los campos enumerados por el validador. G y A se rechazan deliberadamente; no se implementaron mapas Cd, conductancias/capacidades térmicas ni impedancias acústicas como parámetros calibrables. Los observables disponibles y sus planos se limitan a las métricas extraídas por el adaptador. El CSV experimental solo se admite mediante el contrato matemático existente; campañas físicas usan JSON tipado con id, régimen, plano/unidad, ángulo/cilindro/canal y sigma. Potencia y torque de la misma familia no pueden duplicarse al mismo régimen.

Las campañas físicas exigen espécimen, instalación, sesión, condición, canal, plano, reloj, referencia PMS, ciclo, reducción, unidad e incertidumbre; transfer exige además rama, cara y sentido. Por ahora el único plano admitido es `solver-derived`. Los estados inadmisibles cuentan por clase y conservan vector, detalle y registros de corridas. Las condiciones paralelas que sí terminan se preservan cuando otra falla, y los fallos no se convierten en residuo físico. El presupuesto objetivo se reparte entre arranques antes de la búsqueda local.

La auditoría de presión de transfer ya no usa presión de cilindro como sustituto: la ruta 0D no expone una toma de transfer por rama y posición, así que ese canal produce `ObservableUnavailable`. La auditoría de calor de red 4T obtiene el calor integrado desde la última muestra acumulada de cada traza por cilindro, con selector de cilindro o suma de red; no usa cero artificial. La presión angular sigue requiriendo una muestra de traza. La reducción de picos e integrales se mantiene separada de muestras de fase.

La función objetivo admite bloques de covarianza fija SPD con Cholesky, validación de diagonal frente a sigmas declaradas y residuos/Jacobianos blanqueados. No admite todavía log-determinantes de covarianzas dependientes del vector ni proyecciones singulares. Los checkpoints atómicos guardan revisión, hashes de campaña, observables y sigmas, bindings y controles; al reanudar se rechazan cambios en esos hashes. La reanudación reinicia desde el mejor vector con semilla derivada, y el registro declara `restart-from-best-vector; not exact continuation`. Los intervalos siguen siendo aproximaciones gaussianas locales. Continúan pendientes los perfiles de verosimilitud con reoptimización, propagación de geometría, mapas Cd calibrables con cobertura direccional, incertidumbre de nodos, modelos identificables auxiliares T/A/L/J/C y refinamientos numéricos separados. Desktop ejecuta las campañas físicas en segundo plano y ofrece cancelación con token y checkpoint atómico; la continuación sigue siendo aproximada. Estos pendientes no habilitan una declaración de calibración experimental.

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

Estos diez bancos verifican el optimizador lineal por características. Se añadió también [diseño 4T físico](../examples/physical-4t-friction-design.json), la [campaña generada por solver](../examples/physical-4t-friction-campaign.json), su [verdad sintética](../examples/physical-4t-friction-truth.json) y el [resultado ejecutado](../artifacts/physical-4t-friction-result.json). La simulación 4T de 3000 rpm produjo potencia de freno; con una configuración inicial de 50 000 Pa, el ajuste recuperó el valor conocido de fricción `constantPa=62 000 Pa` en 69 evaluaciones, con objetivo ponderado `1.47e-13`. La ejecución usó un solver, una resolución y una observación; no verifica generalización entre resoluciones ni identifica fricción de un motor real.

Las cuatro rutas se ejercitaron con una corrida de generación por adaptador. Los fixtures `physical-*-adapter-*` son smoke tests sintéticos y conservan truth, revisión, periodicidad, tiempo y observables:

| Adaptador | Condición / binding | Resultado |
| --- | --- | --- |
| 2T monocilíndrico | 5000 rpm, Cd de lámina 0.72 | Periódico; 1 observación de potencia indicada. |
| 4T monocilíndrico | 3000 rpm, fricción 62 000 Pa | Recuperación del coeficiente documentada arriba; 69 evaluaciones. |
| Red 2T | 4000 rpm, Cd de lámina 0.72 | Periódico; potencia indicada 5013.69 W; corrida de red ~9.4 s. |
| Red 4T | 4000 rpm, fricción 62 000 Pa | Periódico; observación de potencia de freno; corrida ~4.1 s. |

Estos bancos cubren ejecución y recuperación sintética de los adaptadores presentes, no identificación científica integral. La regresión de esta campaña añade comprobaciones para rechazar planos arbitrarios, hacer explícita la falta de tomas de transfer y medir calor multicilíndrico desde las trazas. Aún faltan identificación física de descarga, combustión, térmica, láminas, barrido, covarianzas correlacionadas, perfiles, incertidumbre geométrica, fallos de dominio exhaustivos y refinamientos numéricos. Ningún resultado sintético constituye evidencia experimental.

## Bloques científicos

| Bloque | Estado | Evidencia y límite |
| --- | --- | --- |
| G · Geometría/propiedades | No calibrable; datos pendientes | Binding bloqueado para preservar magnitudes medidas. Sin metrología de espécimen. |
| D · Descarga/recuperación | Binding parcial; validación pendiente | Cd escalar incluido; mapas y series de banco por cara/sentido no disponibles. |
| L · Lámina | Binding parcial; validación pendiente | Rigidez/umbral y propiedades de hoja dinámica incluidas; sin banco mecánico/modal. |
| F · Fricción | Binding incluido; validación sintética limitada | Recuperación 4T sintética de un coeficiente; falta motorizado con presión indicada, par y temperatura. |
| T · Pared/pérdida térmica | Binding parcial; validación pendiente | Multiplicador Hohenberg; sin conductancias/capacidades libres, termometría, calorimetría o escalones. |
| A · Impedancia acústica | No implementado | Sin binding de impedancia ni pulsos faseados admisibles bajo cara fija y `ka ≤ 0,25`. |
| J · Transporte/barrido | Binding parcial; validación pendiente | Mezcla y acceso del jet incluidos en 2T; sin trazador y balance de recuperación. |
| C · Combustión | Binding parcial; validación pendiente | Fase/duración y forma de liberación admitidas por bindings; sin presión por ciclo ni metrología compatible. |

No hay configuración de motor calibrada, parcialmente identificada ni validada experimentalmente. Los parámetros del ejemplo sintético pertenecen exclusivamente al modelo lineal artificial.

## Puertas A0–A5

| Puerta | Estado | Motivo |
| --- | --- | --- |
| A0 · Protocolo | Abierta | No se ha admitido motor, banco, dominio físico ni piloto firmado. |
| A1 · Datos | Abierta | Catálogo bibliográfico localizado; faltan series admitidas, calibraciones y trazabilidad de canales. |
| A2 · Dominio/convergencia | Parcial, verificado sintéticamente | Además de conservar estados y canales no disponibles, el mapa Cd calibrado se instala en descarga agregada 0D y caras ports-v4 y modifica observables de campañas de solver; la regresión r2 pasa desde worktree limpio. Falta orquestación de refinamientos espacial/temporal/periódico/conjunto por observable y comparación cuantitativa completa contra sigma experimental. |
| A3 · Identificación | Parcial, sintético/analítico solamente | F-69 se recupera en 69 evaluaciones con los cuatro solvers de campaña; hay perfiles físicos con reoptimización, covarianza fija blanqueada, derivada de covarianza para Fisher y perfiles/rango sintéticos. Los bancos Cd, T y A identifican componentes bajo contratos propios. Faltan la proyección singular explícita, perfiles multimodo globales, geometría incierta en el likelihood físico y cobertura integrada de L/T/A/J/C/F. Ningún parámetro de motor real se identifica. |
| A4 · Calidad de calibración | Abierta | No hay objetivo físico preregistrado ni residuos experimentales. |
| A5 · Reproducción/reserva | Abierta | El ejemplo es reproducible por semilla/hash local; no hay segundo operador, campaña independiente ni custodio/reserva sellada. |

No se ha iniciado la etapa 17 y no se simula la existencia de reserva o custodio. Antes de cualquier ajuste se deben asignar grupos de motor/geometría/instalación/sesión a desarrollo o reserva; los datos públicos ya consultados para decisiones del modelo se consideran desarrollo, nunca reserva independiente.

## Uso

El portable autocontenido `artifacts/Dino2-win-x64.zip` incluye `Dino2.Desktop.exe` y la CLI independiente en `Cli/Dino2.Cli.exe`. Tras extraerlo en una carpeta limpia, la CLI puede validar el solver sin instalar .NET:

```powershell
.\Cli\Dino2.Cli.exe --calibrate-synthetic .\stage16-synthetic-results.json
.\Cli\Dino2.Cli.exe --generate-physical-synthetic .\examples\physical-4t-friction-design.json .\campaign.json .\truth.json
.\Cli\Dino2.Cli.exe --calibrate-physical .\campaign.json .\fit.json
```

Los archivos generados por los diseños sintéticos se etiquetan como synthetic y no son datos de motor.

```powershell
dotnet .\src\Dino2.Cli\bin\Release\net10.0\Dino2.Cli.dll --calibrate-synthetic .\evidence\stage16-synthetic-results.json
dotnet .\src\Dino2.Cli\bin\Release\net10.0\Dino2.Cli.dll --calibrate-csv .\examples\calibration-design-synthetic.json .\examples\calibration-observations-synthetic.csv .\evidence\stage16-csv-result.json
dotnet .\src\Dino2.Cli\bin\Release\net10.0\Dino2.Cli.dll --generate-physical-synthetic .\examples\physical-4t-friction-design.json .\examples\physical-4t-friction-campaign.json .\examples\physical-4t-friction-truth.json
dotnet .\src\Dino2.Cli\bin\Release\net10.0\Dino2.Cli.dll --calibrate-physical .\examples\physical-4t-friction-campaign.json .\artifacts\physical-4t-friction-result.json
```

Para `--calibrate`, use un JSON completo del contrato `CalibrationProblem`. Cada fila debe declarar condición, observable, medida SI, incertidumbre estándar y características explícitas `feature_<parámetro>`. No se permiten incertidumbres nulas. La clasificación de datos distingue `synthetic`, `experimental-raw`, `experimental-digitized` y `analytical`; declarar una clase no certifica la fuente.

La definición física usa `PhysicalSyntheticDesign` o `PhysicalCalibrationCampaign`. Sus rutas de configuración son relativas al JSON de campaña/diseño y sus bindings están sujetos a una allowlist explícita. La salida física incluye `*.checkpoint.json` durante la ejecución y `*.calibrated.json` con la configuración ajustada. Al cancelar la CLI con Ctrl+C se conserva el último checkpoint disponible; `ResumeFrom` toma su mejor vector como punto inicial. Esta es una reanudación aproximada, no una continuación bit a bit.

Para calibrar e instalar un mapa Cd sintético/experimental con transformación de abertura explícita: `--calibrate-cd-map request.json fit.json`, luego `--install-cd-map fit.json base-2t.json salida-2t.json aggregate-transfer-0d|ports-v4-crankcase|ports-v4-cylinder face forward|reverse [pathIndex]`. Esta ruta conserva cobertura, covarianza nodal y procedencia en el mapa activo; para inferir parámetros de nodos desde una campaña física, el binding usa `*.dischargeMap.points[n].cd` o el homólogo de cara ports-v4.

## Actualización de cierre técnico · 2026-12-01

La revisión de cierre `e535edf` integra el resultado del calibrador Cd con mapas activos del solver 0D/ports-v4, bindings por nodo y diagnósticos de incertidumbre/cobertura/covarianza; `6309122` preserva el SHA de proyectos históricos. La covarianza dependiente del vector aporta derivadas a Fisher. El portable r2 se verificó tras extracción limpia, incluyendo CLI mapa, campaña física 4T, checkpoint/replay exacto, Ctrl+Break (exit 130), Desktop 4T/2T/Otto y manifiesto de 697 archivos. El detalle restante está en [entrega parcial](etapa16-entrega-parcial.md) y [evidencia final-r2](../evidence/stage16-final-r2/README.md).

La identificación térmica usa un banco analítico de subcomponente, y acústica reproduce datos digitizados de Eindhoven; ninguno se presenta como calibración de motor. Los mapas Cd de laboratorio necesitan una conversión independiente de referencia de área antes de admitirlos como Cd de ventana. Continúan pendientes de software la integración completa de los operadores y geometría incierta en la campaña física, la proyección de covarianza singular, el refinamiento orquestado y la continuación del estado interno del optimizador. Las puertas experimentales A0/A1/A4/A5 no se cierran por falta de datos y custodia.
