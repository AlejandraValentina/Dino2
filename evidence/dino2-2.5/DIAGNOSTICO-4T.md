# Diagnóstico de capacidades 4T — base Dino2 2.5

## Línea base reproducida

Base `4137d32d694d2decfd50d6a3440b916a0db2d9ea`, ahora en `feature/dino2-2.5-four-stroke-design`. Se reconstruyó y ejecutó `tests/Dino2.FourStroke.Tests` con el SDK local `.tools/dotnet` 10.0.404 y runtime 10.0.15: **25/25 grupos pasan**. Salida completa y exit code: `BASELINE-4T.log`, `BASELINE-4T.exit.txt`. Incluye motor 0D, perfiles medidos de alzada existentes, Cd de válvulas, ductos MUSCL, convergencia y balances.

## Inventario

| Capacidad | Estado en base | Reutilización necesaria en 2.5 |
|---|---|---|
| Termodinámica y combustión pseudoaire | Integradas en `FourStrokeSimulator` y `CylinderEquations`; ley de calor Wiebe y propiedades variables | Conservar simulador, combustión y objetivos existentes |
| Combustión reactiva y entrainment | Disponibles en `Thermochemistry` y `ReactiveCylinder`; opciones seleccionables por configuración | Mantener configuración de combustión; no introducir un segundo ciclo 0D |
| Admisión/escape 1D | Ductos, fronteras, intercambio 0D/1D y barrido espacial-temporal disponibles | Conectar la alzada sintetizada al mismo estado de válvula usado por el solver |
| MUSCL variable-área | Integrado desde 2.4 y verificado con boquilla analítica | Reutilizar y comparar sin cambios salvo evidencia |
| Válvulas y Cd | `PoppetValve`, área de cortina/garganta y mapas Cd direccionales; alzada sinusoidal histórica o perfil CSV medido con interpolación lineal | Ampliar representación/generación de perfiles sin romper JSON histórico; calcular área/flujo con el solver real |
| Tren de válvulas | No hay cinemática geométrica de balancín/rodillo, aceleración/jerk ni dinámica masa-resorte acoplada | Nuevo módulo preliminar y explícito en supuestos |
| Transferencia térmica/fricción | Hohenberg y MEP de pérdidas configurables, ya usados por el solver | Mantener y reportar trabajo de bombeo/fricción por separado |
| Multicilindro/sobrealimentación | Arquitecturas y componentes existentes, con cobertura de regresión | El diseño nuevo empieza con configuración 4T existente y debe preservar acoplamientos seleccionados |
| Estudios y optimización | `DesignCampaign`, `DesignEngine`, reanudación, restricciones y evaluador `FourStrokeDesignEvaluator`; infraestructura de Pareto genérica | Adaptar parámetros de leva/tracto al evaluador y conservar checkpoints/revalidación |
| Diseño de tapa y CAD | No hay asistente de tapa 4T ni geometría de leva exportable; DXF actual es de difusor 2T | Añadir geometría calculada y exportación 2D validable, sin prometer STEP |
| Desktop/Wizard | Motor 4T, wizard, proyecto A/B y estudios ya existen; Pareto expuesto en herramienta 2T, no en el flujo de diseño 4T | Añadir flujo de trabajo 4T que aplique una configuración derivada como variante B |

## Acoplamiento que se debe preservar

`ValveFlow.Lift` alimenta `GeometricArea` y `EffectiveArea`; `CylinderEquations` usa esas áreas para el caudal de admisión/escape y registra el área instantánea. Por tanto, un perfil generado como `PoppetValve.LiftProfile` puede cambiar de forma verificable masa fresca atrapada, residuales, bombeo, potencia y par si se evalúa con `EngineSimulation.Run`. Una calculadora de leva aislada no satisface este requisito.

El perfil importado actual tiene coordenada de **ángulo de cigüeñal 0–720°**, no de leva. La nueva API debe convertir explícitamente: una vuelta de árbol de levas corresponde a 720° de cigüeñal. El solver sigue consumiendo el perfil del proyecto; no se mantendrá una segunda ley de alzada para el flujo.

## Riesgos físicos y de dominio

- El Cd escalar de ejemplo es una estimación declarada en el código, no una medición de tapa. Mapas Cd existentes tienen una convención 0D específica y cobertura/dirección explícitas.
- Cinemática de perfil rígido no predice salto de válvula. El modelo masa-resorte inicial puede estimar fuerza de contacto y frecuencia, pero no certifica impacto, surge de resortes, tensiones de fatiga ni temperatura.
- El ángulo de presión, radio mínimo de curvatura, socavado y compatibilidad de seguidor dependen de la geometría concreta del mecanismo. Un perfil matemático suave no basta para afirmar fabricación.
- El área de cortina no es automáticamente el área de garganta ni el área efectiva Cd. Deben exponerse ambas restricciones para evitar sumar restricciones dos veces.
- Ningún resultado de geometría sintética sustituye banco de flujo, mediciones de alzada o prueba de motor.

## Bibliografía de partida

1. John B. Heywood, *Internal Combustion Engine Fundamentals*, 2nd ed., McGraw-Hill, 2018, ISBN 978-1-260-11611-3. Referencia para procesos 4T, intercambio gaseoso, transferencia térmica, fricción y modelos de motor: <https://www.mheducation.com/highered/mhp/product/internal-combustion-engine-fundamentals-2e.html>.
2. Gordon P. Blair, *Design and Simulation of Four-Stroke Engines*, SAE International, 1999, R-186, ISBN 0-7680-0440-3. Referencia para flujo por válvulas, área-tiempo, ductos, ondas y simulación de motor: <https://www.sae.org/publications/books/content/r-186/>.
3. Robert L. Norton, *Cam Design and Manufacturing Handbook*, 2nd ed., Industrial Press, 2009, ISBN 978-0-8311-3367-2. Perfiles, curvatura, generación y modelos multi-grado de libertad: <https://books.industrialpress.com/9780831133672/cam-design-and-manufacturing-handbook/>.
4. R. Huber, J. Clauberg, H. Ulbrich, “An Efficient Spring Model Based on a Curved Beam with Non-Smooth Contact Mechanics for Valve Train Simulations,” SAE 2010-01-1057, 2010, DOI <https://doi.org/10.4271/2010-01-1057>. Advierte que la respuesta dinámica de resorte puede diferir sustancialmente de la estática.
5. S. Poonia et al., “Valve-Train Dynamics Calculation, Model Simulation and Actual Testing for Friction Reduction to Improve FE,” SAE 2022-28-0074, 2022, DOI <https://doi.org/10.4271/2022-28-0074>. Distingue cálculo, simulación y prueba física del tren.

Las referencias motivan el alcance del modelo preliminar; sus correlaciones o datos no se presentan como calibrados para un motor concreto.

## Estado tras la implementación 2.5

La rama añade tipos de dominio `CamLobeDesign`, `CamKinematics`, `CamContactGeometry`, `ValveSpringModel`, `FourStrokeHeadDesign`, parámetros de campaña y exportación/importación CSV/DXF. Se conserva el fallback legacy para archivos sin `LiftProfile`; las propiedades nuevas son opcionales para compatibilidad. El perfil generado se guarda en la configuración de válvula y es consumido por `ValveFlow`/`EngineSimulation`.

Verificación actualizada en `CORE-4T.log` y `DESKTOP-4T.log`: 28/28 grupos Core, 53/53 checks de escritorio; exit code 0 en ambos. La línea base 25/25 arriba se refiere al commit base 2.4, antes de las adiciones 2.5.

Hallazgos por prioridad: el acoplamiento está demostrado cuantitativamente en un caso sintético, pero la diferencia no es validación experimental; el perfil controlado modifica el torque y puede empeorarlo. CAD se limita a DXF 2D directo. El rocker no genera contacto CAD. Geometría de tapa es estimada y no resuelve 3D. El panel usa el solver y tiene Pareto de alzada de admisión; faltan la campaña comparativa con X30/TCC-III, la optimización completa 4T de conductos/escape y la regresión Release/portable final. Ver `LIMITACIONES.md`.
