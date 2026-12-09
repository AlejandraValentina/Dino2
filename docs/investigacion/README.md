# Dino2 — Base científica y técnica 2T
Versión 1.1 · 9 diciembre 2026 · revisión documental de referencia main bd612121801d0d5df8d7ff93d4e08b89c4b18c33.
Estado global: NOT VALIDATED. Documento vivo, no certificación ni instrucción para cambiar el solver automáticamente.
## Propósito
Reunir el fundamento físico, las decisiones de implementación, los límites y las pruebas necesarias en un lugar consultable por agentes de desarrollo. Prioridad 2T; 4T se conserva como modelo distinto, no se considera validado por estas fuentes.
## Lectura
[01 Termodinámica](01-termodinamica.md) · [02 Geometría](02-geometria.md) · [03 Gas dinámica](03-gas-dinamica.md) · [04 Contornos y Cd](04-contornos-cd.md) · [05 Barrido](05-barrido.md) · [06 Admisión](06-admision.md) · [07 Combustión](07-combustion.md) · [08 Térmica](08-termica.md) · [09 Fricción](09-friccion.md) · [10 Numérica](10-numerica.md) · [11 Validación](11-validacion.md) · [12 Auditoría y prioridades](12-auditoria.md).
[Fuentes y datos](fuentes.md) · [Matriz de trazabilidad](trazabilidad.csv) · datos QUB en datos-qub/.
## Regla de trabajo
Distinguir fuente publicada, derivación matemática propia, hipótesis, resultado simulado y observación medida. No atribuir a Blair ecuaciones derivadas aquí. No tomar parámetros de una geometría para otra como si fueran mediciones. No inferir validación por convergencia o coincidencia puntual. Separar verificación del algoritmo, calibración y validación independiente. Cada cambio incorpora prueba aislada, procedencia de parámetros y revisión de compatibilidad. El alcance de esta primera versión es una lectura focalizada de las dos obras, no una transcripción exhaustiva de sus 988 páginas ni una auditoría línea a línea del repositorio.

## Revision 1.1
[13 Metrologia](13-metrologia-y-comparacion.md) - [14 Casos aislados](14-casos-verificacion-aislada.md) - [Registro](REVISION-1.1.md). Datos adicionales en datos-verificacion/.

## Revision Blair 1990
Modelo incremental B90 reproducido como banco aislado y comparado con mezcla perfecta, desplazamiento perfecto, el zonal histórico de Dino y ajustes Blair 1996. Hallazgos, curvas, datos y límites de integración: [informe de evidencia](../../evidence/blair1990-scavenging-model/INFORME-BLAIR-1990.md). Fuentes originales en `pdf/` quedan locales y excluidas de Git.

## Evaluación de adaptación termodinámica B90
La conversión de pureza volumétrica a másica se verificó con distintos `R` y `T`; el primer acoplamiento diagnóstico al solver no pasó disponibilidad del donante ni cierre conservativo y fue retirado. No hubo corridas válidas X30. Véase [informe de adaptación](../../evidence/blair1990-thermodynamic-scavenging/INFORME-ADAPTACION.md).

## Banco termodinámico independiente B90
Se construyó un banco de dos zonas con balances extensivos de masa por especie, energía y trazador, recuperación de SCRE/Yamaha 6 en el límite fijo y evaluación sintética de retornos y transferencias inversas. El banco verifica el inicio desde inventario residual puro; no conecta ni altera el solver. El [informe de fases y reversión](../../evidence/blair1990-thermodynamic-bank/INFORME-REVERSOS.md) registra resultados, límites y variables requeridas para una futura integración.

## Replay termodinámico de trayectorias
Se evaluaron trazas históricas del simulador para 8500, 11500 y 13500 rpm con perfiles SCRE y Yamaha 6 y tres refinamientos temporales. Los balances conservan masa, energía, trazador y positividad; las presiones y temperaturas emergentes difieren de la historia reconstruida. Faltan estados por zona y propiedades de los flujos para atribuir la discrepancia al modelo o a la reconstrucción, así que no se recomienda aún integrar. No se ejecutó el motor. [Informe, datos y curvas](../../evidence/blair1990-trajectory-validation/INFORME-TRAYECTORIAS.md).
