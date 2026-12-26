# Revisión de modelos físicos y matemáticos

## 4T (0D de cilindro)

`src/Dino2.Core/FourStroke/Physics.cs` calcula la cinemática biela-manivela, volumen y área mojada, área de cortina de válvula y flujo compresible por tobera con condición crítica sónica. `ValveFlow` acepta alzada perfilada o una ley seno-cuadrado idealizada y Cd constante/mapa con convención/sentido validados. `CylinderEquations.cs` integra masa, energía interna sensible, combustible fresco, trabajo, bombeo, transferencia a pared, entalpía transportada y calor liberado. La propiedad pseudoaire usa polinomios NASA7 mezclados 79/21 N₂/O₂ (`AirProperties.cs`); no es química de productos ni equilibrio de combustión. La combustión de base es una fracción tipo Wiebe parametrizada; el retardo/tasa no sustituye un modelo de llama predictivo.

El modelo es físicamente consistente como 0D de orden reducido dentro de sus supuestos, pero no resuelve flujo/turbulencia 3D, válvula móvil, blow-by/crevices detallados ni combustión química detallada. Los parámetros del perfil/retardo, Cd, Hohenberg y pérdidas requieren identificación contra banco. La presión constante de plenum elimina pulsaciones de ductos salvo cuando se acopla la red gaseosa de multicilindro disponible.

## 2T (cilindro, cárter y conductos 1D)

`TwoStrokeSimulator.cs`, `GasDynamics`, `TwoStrokeDuct`, `TransferDucts`, `ExhaustBranches`, `ScavengingZones` y módulos de transferencia contienen el modelo más extenso: estados de especies/energía, flujos reversibles compresibles, admisión por láminas/puertos, colectores y ramas, barrido por zonas o correlaciones Blair, combustión por ley o llama entrainment y cierres configurables. Los balances reportan masa/especies/carbono/hidrógeno/oxígeno/nitrógeno/energía y marcadores frescos; los estados fuera de dominio y Cd sin sentido documentado se rechazan.

El 2T no es “CFD” ni resuelve estructuras espaciales internas del cilindro; los ductos 1D no resuelven distribución transversal ni un campo 3D de barrido. Las opciones Blair y las zonas de barrido son modelos de orden reducido, con dominios y calibración propios. Transferencias divididas y jet son opciones de fidelidad creciente pero no eliminan incertidumbre de geometría ni de condición de borde. Se deben contrastar frente a datos sincronizados antes de presentar potencia como predicción validada.

## Gas y turbomaquinaria

El solver de gas 1D usa estados/flujo y conservación en celdas con fronteras que reflejan/rechazan dominios incompatibles; el ensayo reporta errores numéricos y estados periódicos. Los componentes compartidos multicilindro acoplan redes y balances de interfaz. El turbo dispone de mapas de compresor/turbina, nodo/carrete y pérdidas, pero el `GenericTurbineModel` explícitamente supone composición congelada y gas caloríficamente perfecto con eficiencia impuesta; no modela triángulos de velocidad, incidencia, pulsación del rodete ni mapa de capacidad si no se suministra un mapa. La existencia del objeto no hace a todos los componentes aerodinámicos equivalentes a equipo de fabricante.

## Integración y solvers

- 4T: paso angular adaptativo por comparación de un paso y dos semipasos, con rechazo y control de periodicidad del ciclo (ver `FourStrokeSimulator.cs`).
- 2T: integración de estados acoplados y observables de auditoría; la convergencia se declara por residuos/ciclos y puede devolver fuera de dominio, no convergente o agotamiento de presupuesto.
- El error de balance reportado se distingue de error de discretización y discrepancia de medición. La conservación de una implementación discreta prueba consistencia interna, no exactitud experimental.
- En la evidencia heredada hay al menos un barrido 2T no periódico en una malla intermedia T09; no se debe interpolar ni llamar convergencia espacial al patrón. `continuacion-focalizada.md` mantiene ese estado como no resuelto.
- Los casos TCC refinados indican poca sensibilidad de presión a la resolución probada. No se extrapola a X30, todos los regímenes, turbo o multicilindro.

## Hallazgos de límites

No se halló sustento para cambiar ecuaciones como respuesta a los RMSE de base: masa/estado al cierre, perfiles, condiciones de presión, pérdidas y transferencia térmica permanecen correlacionados. Se mantienen los dominios físicos y las advertencias visibles. Los valores no medidos de alzada aproximada, Cd, mezcla o distribución deben etiquetarse estimados.
