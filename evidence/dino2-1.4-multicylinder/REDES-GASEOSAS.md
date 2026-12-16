# Redes gaseosas multicilíndricas — auditoría y contrato

La red ejecutable con conductos sucesivos, uniones, plenums, colectores y fronteras explícitas está documentada en [GRAFO-GASEOSO-DEFINITIVO.md](GRAFO-GASEOSO-DEFINITIVO.md). Las secciones siguientes preservan la auditoría y el contrato de la etapa de grupos.

## Forma objetivo

Un grafo persistible usa IDs estables independientes del orden de serialización. Los nodos describen volúmenes 0D, condiciones de frontera y conectores; las aristas describen ductos 1D y elementos de paso. Cilindros, válvulas, lumbreras, compresor futuro, intercooler futuro y turbina futura presentan puertos tipados con unidades, convención de signo, especies y energía transportadas. Cada conexión explícita tiene un origen y destino válidos y sus puertos no pueden conectarse dos veces salvo contrato que permita ramificación.

La simulación debe calcular las presiones/caudales de la red compartida como estado común. En una cara orientada de A hacia B, el mismo flujo evaluado se resta de A y suma a B para masa/especies/energía. Si aplica momento, mantener vector o eje local declarado. Los eventos coincidentes se evalúan juntos. La orden de nodos, caras, fronteras o cilindros no puede alterar el resultado más allá de tolerancia reproducible.

## Red explícita compilable (continuación 1.4)

Se añadió `GeneralizedGasNetwork`, serializable con IDs estables de componentes y conexiones. Su compilador permite cualquier subconjunto de cilindros por colector de admisión/escape (incluidos grupos asimétricos y cilindros no contiguos), más puertos sin conexión que conservan el ramal independiente. Ordena por ID antes de compilar, valida referencias y evita conectar dos veces el mismo puerto. `GeneralizedFourStrokeConfiguration.GasNetwork` conserva el grafo y `Validate()` comprueba que coincida con las asignaciones y grupos que resuelve el solver.

La topología ejecutable es la ya acoplada y conservativa: puerto de cilindro/ramal 1D → volumen mixto y troncal 1D del colector → frontera exterior de presión. La misma conexión firmada admite flujo inverso. Los componentes reservados `Compressor`, `Intercooler`, `Turbine`, `Wastegate` y `Bypass` fallan explícitamente al compilar; aún no se les asigna física de colector. Este paso no implementa una malla arbitraria de componentes conectados entre sí, múltiples uniones seriales, ni bifurcaciones dentro de un mismo ramal.

La aceptación focalizada `--generalized-gas graph` está guardada en `runs/network-graph.log`: L4 con admisión compartida en tres cilindros, admisión independiente en el cuarto y dos grupos de escape asimétricos. El solver convergió en 21 ciclos; al permutar los arreglos de componentes/conexiones obtuvo el mismo trabajo (1279.45703 J), periodicidad (0.000226348), pasos y balances. También comprobó serialización del proyecto, rechazo de puerto duplicado, marcador de flujo inverso y residuales de interfaz de masa/especies/energía dentro de los límites de la prueba.

## Implementación previa por agrupaciones

- El modelo 4T existente y su extensión generalizada usan cilindros con ramales 1D, uniones como volumen 0D mezclado y un ducto troncal. Los grupos se declaran común, por banco, por fila o individual.
- La red persistible nueva expresa la pertenencia de puertos de cilindro a colectores mixtos por ID. La simulación existente resuelve ese subgrafo con estados conservativos compartidos.
- En la etapa de grupos el grafo declaraba el colector y sus lados con la frontera contenida en `ManifoldSide`. La red física amplió esa representación a componentes y enlaces.
- Las configuraciones 4T distintas por cilindro son posibles si comparten barrido/solver, aunque el helper de plantilla empieza replicando la configuración gaseosa del primer cilindro.
- En 2T, el volumen común aporta el estado de especies, energía y trazador al solver conjunto. Láminas, transfers y boost intercambian masa y entalpía con ese estado. La matriz complementaria está en [CARTER-COMPARTIDO-FINAL.md](CARTER-COMPARTIDO-FINAL.md).

## Balances por cara

Para cada volumen de control, registrar por paso y por especie `Δm_k - Σ(ṁ_k,in−ṁ_k,out)Δt`, energía total frente a entalpía de flujo y trabajo/calor declarados, marcadores y momento de cada ducto. Se deben separar error de redondeo, error de estado periódico y residuo de solver. Flujos inversos son flujos firmados; no reconstruir entalpía desde dirección supuesta.

## Pruebas de invariancia y aceptación

- Reordenar IDs/arrays de cilindros, aristas y fronteras conservando el mismo grafo.
- Dos flujos opuestos simultáneos a volumen compartido y reflujo desde plenum a cilindro.
- Transferencia simultánea tubo↔volumen↔tubo con especie/trazador y energía.
- Eventos de válvula/lumbrera coincidentes y dos combustiones simultáneas.
- Inventario de masa/especies/energía entre paso, ciclo y estado periódico.
- Redes compartidas L4 4T, V8 por bancada, V12 y W12 cuatro filas; 2T V4 compartido y caso con escapes auxiliares.

Estado: la red por grupos y el subgrafo persistible cilindro→colector tienen pruebas ejecutables conservativas. V12/W12 se simulan y persisten desde la nueva ventana Desktop. La topología libre componente→componente y ductos/uniones seriales siguen fuera del alcance implementado; los ensayos numéricos no son validación experimental.
