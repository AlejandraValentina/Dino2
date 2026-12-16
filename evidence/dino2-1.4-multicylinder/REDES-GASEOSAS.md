# Redes gaseosas multicilíndricas — auditoría y contrato

## Forma objetivo

Un grafo persistible usa IDs estables independientes del orden de serialización. Los nodos describen volúmenes 0D, condiciones de frontera y conectores; las aristas describen ductos 1D y elementos de paso. Cilindros, válvulas, lumbreras, compresor futuro, intercooler futuro y turbina futura presentan puertos tipados con unidades, convención de signo, especies y energía transportadas. Cada conexión explícita tiene un origen y destino válidos y sus puertos no pueden conectarse dos veces salvo contrato que permita ramificación.

La simulación debe calcular las presiones/caudales de la red compartida como estado común. En una cara orientada de A hacia B, el mismo flujo evaluado se resta de A y suma a B para masa/especies/energía. Si aplica momento, mantener vector o eje local declarado. Los eventos coincidentes se evalúan juntos. La orden de nodos, caras, fronteras o cilindros no puede alterar el resultado más allá de tolerancia reproducible.

## Implementación visible al inicio de 1.4

- El modelo 4T existente y su extensión generalizada usan cilindros con ramales 1D, uniones como volumen 0D mezclado y un ducto troncal. Los grupos se declaran común, por banco, por fila o individual.
- El nuevo tipo `GeneralizedFourStrokeConfiguration` lleva las asignaciones explícitas por cilindro; la ejecución y su matriz de eventos están dentro de archivos modificados sin commit.
- La topología no es aún el grafo genérico solicitado. No hay prueba de importación arbitraria de redes, IDs de componente/puerto, resolución de circuitos desconectados o validador gráfico de toda conectividad.
- Las configuraciones 4T distintas por cilindro son posibles si comparten barrido/solver, aunque el helper de plantilla empieza replicando la configuración gaseosa del primer cilindro.
- 2T requiere contratos adicionales para cárter, admisión, transfer, cilindro y escapes principales/auxiliares. El archivo generalizado de configuración 2T no prueba por sí mismo que sus topologías sean aceptadas por simulador, ni que el cárter compartido se resuelva como un volumen común con contribución de varios pistones.

## Balances por cara

Para cada volumen de control, registrar por paso y por especie `Δm_k - Σ(ṁ_k,in−ṁ_k,out)Δt`, energía total frente a entalpía de flujo y trabajo/calor declarados, marcadores y momento de cada ducto. Se deben separar error de redondeo, error de estado periódico y residuo de solver. Flujos inversos son flujos firmados; no reconstruir entalpía desde dirección supuesta.

## Pruebas de invariancia y aceptación

- Reordenar IDs/arrays de cilindros, aristas y fronteras conservando el mismo grafo.
- Dos flujos opuestos simultáneos a volumen compartido y reflujo desde plenum a cilindro.
- Transferencia simultánea tubo↔volumen↔tubo con especie/trazador y energía.
- Eventos de válvula/lumbrera coincidentes y dos combustiones simultáneas.
- Inventario de masa/especies/energía entre paso, ciclo y estado periódico.
- Redes compartidas L4 4T, V8 por bancada, V12 y W12 cuatro filas; 2T V4 compartido y caso con escapes auxiliares.

Estado: especificación de contrato y auditoría inicial; no es aceptación de una red general ni validación de comportamiento pulsante.
