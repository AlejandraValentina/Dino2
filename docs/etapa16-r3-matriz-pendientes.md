# Etapa 16 R3 · matriz técnica de aceptación

Base solicitada: `529ec898a86e5d3b25c26e453988b841709005be`, rama `stage16/calibration`. La implementación Cd solver-in-the-loop r2 se conserva; esta matriz registra regresiones que deben cerrarse antes de la aceptación final.

| Requisito | Implementado | Integrado en solver/campaña | Verificado esta intervención | Identificado experimentalmente | Estado y evidencia |
|---|---:|---:|---:|---:|---|
| Proyección de covarianza PSD y subespacio resoluble | Sí | Sí, objetivo/Jacobiano/Fisher | Sí, analítico independiente, umbral λ/λmax=1e-10 | No | Parcialmente aceptado; prueba `Singular covariance projects residuals...` |
| Geometría medida → configuración efectiva → solver → Σ de observables | Sí | Sí | Sí, campaña 4T y guardia contra doble binding | No | Software integrado; prueba `Measured geometry is propagated...` |
| Covarianza de nodos Cd no ajustados dentro del likelihood conjunto | No | No | No | No | Pendiente: un primer intento de marginalización solver-in-the-loop rompió la recuperación ports-v4 (`J=9.21e15`, nodo final 0.795); se retiró para preservar el circuito Cd r2. Tras retirarlo, la regresión Cd 0D/ports-v4 vuelve a pasar. El bloque requiere un diseño de marginalización que preserve esa aceptación. |
| Refinamiento espacial/temporal/periódico/conjunto automatizado | Sí, variantes espaciales solo donde existe control espacial | Sí; `Refine` ejecuta variantes en solver | Sí para campaña sintética 4T: temporal/periódico/conjunto; espacial `NotApplicable`; spread 0.01118 W frente a σ=50 W | N/A | CLI `--refine-physical` ejecutado y JSON reproducible en `evidence/stage16-final-r3/refinement.json`; Desktop todavía sin recorrido dedicado aceptado. |
| Continuación efectiva del optimizador (cursor, PRNG, propuestas, caché y reservas) | No | No | No | N/A | Pendiente de software; siguen disponibles sólo `exact-replay` y `approximate-restart`. |
| L/T/A/J/C/F ligados a solver y contrato experimental componente/plano/fase | Parcial | Parcial según canales ya existentes | No para los seis operadores | Parcial de componentes auxiliares | Pendiente de software; no afirmar integración completa con bancos auxiliares aislados. |
| Desktop: instalación de mapa y exploración de refinamiento | Sí, handlers añadidos | Llama al instalador/campaña física | Build y suite Desktop preexistente pasan; las acciones nuevas no tienen smoke específico | N/A | Parcial; la ruta de código existe, pero el flujo interactivo no ha sido ejercitado. |
| CLI: refinamiento físico | Sí, `--refine-physical` | Sí, llama al servicio solver-in-the-loop | Sí, campaña sintética 4T | N/A | Aceptado para la variante 4T ensayada; espacial `NotApplicable` al no existir malla espacial configurable. |
| Portable r3 y extracción limpia | Sí, como `r3-partial` | CLI physical/refine y Desktop audit en extracción limpia | Sí para esas rutas; el flujo de instalación Cd y controles UI nuevos no se verificaron | N/A | `artifacts/Dino2-stage16-r3-partial-win-x64.zip`; SHA en `evidence/stage16-final-r3/portable.sha256.txt`. No es un portable de cierre técnico completo. |

## Ejecuciones realizadas

- SDK .NET 10.0.100 instalado localmente en `C:\dino2-stage16-dotnet`; no se cambió `global.json`.
- `dotnet build Dino2.slnx -c Release -m:1`: PASS, 0 advertencias/errores.
- `dotnet run --project tests/Dino2.Tests -c Release --no-build`: PASS, 34/34 grupos, tras retirar el intento fallido de marginalización Cd. Incluye la recuperación de nodos Cd activa en 0D y ports-v4, geometría, covarianza PSD, perfiles, Eindhoven, bancos analíticos y térmico.
- `dotnet run --project tests/Dino2.Desktop.Tests -c Release --no-build`: PASS; 24/24 4T y smoke UI físicos, estudios, multicilindro y cancelación/checkpoint. No ejercita el nuevo botón de instalación/refinamiento.
- CLI `--refine-physical` en campaña 4T sintética: PASS; temporal, periódico y conjunto evaluados; presupuesto por observable persistido. No se clasifica como aceptación experimental.
- `scripts/verify-stage16.ps1` desde el commit limpio `80f6aad`: PASS (`STAGE16_REGRESSION=PASS`). Incluye solución Release; Core 34/34; 4T; reactivo 15/15; estudios 7/7; 2T; multicilindro; Desktop 24/24 y smoke/cancelación; reproducciones CLI y cuatro campañas físicas sintéticas (2T, 4T, multi-2T, multi-4T). Las campañas están en `evidence/stage16-final-r3/campaigns/`.
- Publicación parcial: se generó `Dino2-stage16-r3-partial-win-x64.zip`, se comprobó su manifiesto desde extracción limpia, se generó y refinó una campaña física 4T por CLI y el audit Desktop capturó 4T/2T/Otto. Esto no cierra los requisitos técnicos abiertos ni acepta el instalador Cd nuevo de Desktop.

## Clasificación científica

No se afirma identificación experimental de motor ni componente. Los resultados geométricos y de covarianza son verificación de software; los bancos auxiliares existentes conservan sus clases `analytical`, `experimental-digitized` o `synthetic`. Las puertas por datos crudos, metrología, protocolo y reserva independiente continúan abiertas según la matriz A0–A5 existente.

La intervención queda **parcial**. Requisitos de continuación real, integración física completa L/T/A/J/C/F, covarianza de mapas Cd y aceptación integrada de refinamiento siguen siendo pendientes de software, no impedimentos experimentales. El build y el conjunto Core pasan; esto no equivale a regresión integral ni aceptación de los flujos Desktop/portable añadidos.

### Estado técnico por operador

| Operador | Lo que hoy toca el solver | Límite que mantiene abierto el cierre |
|---|---|---|
| L · lámina/reed | Parámetros de rigidez/apertura y leaf modal pueden enlazarse al modelo 2T; existe banco modal independiente | Falta aceptación de observadores experimentales ligados al leaf/cara/fase con la campaña modal reutilizada extremo a extremo. |
| T · térmico | El binding del motor 4T solo expone `thermal.hohenbergMultiplier`; red lumped Gi/Ga/C funciona en banco analítico aparte | No existe una red de conductancias/capacidad térmica acoplada al estado del solver ni observadores de pared que la identifiquen en campaña física. |
| A · acústico | Solver de ductos tiene magnitudes de presión/potencia acústica disponibles; el banco de impedancia compleja opera aparte | No existe binding de carga compleja ni observador solver-in-the-loop de reflexión/amplitud/fase por frecuencia con contrato certificado. |
| J · transporte/scavenging | `scavenging.jetMixingTimeS` y `exhaustJetAccess` afectan el modelo 2T | Falta contrato y aceptación de lecturas observadas de componente/plano/fase que identifiquen estos términos desde campaña física. |
| C · combustión | Parámetros de combustión se aplican en simulador reactivo 4T | Falta integración de observadores químicos/fase y prueba de identificación solver-in-the-loop con referencia experimental compatible. |
| F · fricción | Bindings de fricción actúan en potencia/freno y tienen campañas sintéticas 4T | Aceptación sintética de F existe; la identificación experimental requiere medición de fricción con procedencia/metrología. |

### Revisión cruzada de requisitos técnicos de la misión original

| Requisito original | Estado tras esta intervención |
|---|---|
| Contrato H_b tipado, clave de condición y linaje de cada operador de medición | Parcial: contratos físicos r2 requieren plano/ruta y trazabilidad básica, pero no se acepta aquí cobertura integral por operador/régimen y respuesta instrumental. |
| Errores por vector/condición, presupuesto y contabilidad completa de caché/derivadas/solver | Parcial en la infraestructura existente; no se contrastó en esta intervención el balance exhaustivo requerido por la misión. |
| Derivadas escaladas con pasos dobles, vector débil y modos competidores | No aceptado de extremo a extremo en esta intervención; hay diagnósticos SVD/perfiles previos, pero falta prueba independiente conjunta para los canales nuevos. |
| Reparto de presupuesto y solvers para datos físicos | Preexistente parcialmente; no se volvió a ejecutar toda la matriz de campañas ni se certificaron reservas por inicialización. |
| 4T mono F-69 exacto: valor, 69 evaluaciones y contabilidad integral | Hay evidencia r2 de recuperación sintética con 69 evaluaciones; no se regeneró ni revalidó el expediente F-69 en este r3. |
| Guardias de etapa 15, controles y estados iniciales medidos | Guardias sin modificación; pruebas Core pasan. La matriz temporal/conjunta automática se probó solo en 4T sintético y no cubre todos los estados iniciales físicos. |
| Cancelación y checkpoint | Desktop r2 smoke pasa cancelación/checkpoint; sigue siendo replay/restart, no continuación determinista desde propuesta siguiente. |
