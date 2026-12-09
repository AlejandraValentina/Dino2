# Blair 1990 — evaluación de adaptación termodinámica

**Fecha:** 9 diciembre 2026
**Base:** `research/2t-scavenging-physical-model`, continuación desde `7d8933d`
**Resultado:** adaptación al solver no aceptada; banco volumétrico original se conserva.

## Alcance ejecutado

Se revisó el estado de `Blair1990Scavenging`, el cierre de zonas, el tratamiento de masa/energía del solver 2T y la integración firmada de transfers. Se verificó la relación de §5.1.5 para convertir pureza volumétrica a másica con densidades de los donantes, y se añadieron pruebas focalizadas para esa conversión. El SDK 10.0.100 ya instalado se reutilizó.

No se integró un modelo seleccionable: no se alcanzó una implementación con balances extensivos por mecanismo que superara las comprobaciones físicas. Se mantuvo intacto el código del solver, el modelo zonal histórico y la configuración predeterminada.

## Bloqueo observado

Se efectuó un ensayo de diagnóstico con la configuración archivada del X30 Senior a 8500 rpm y el perfil hipotético SCRE. No es un resultado de evaluación del motor. En ciclo 2, alrededor de 180.2°, el cierre de pureza de Blair requirió una composición para la cual uno de los inventarios donantes no estaba disponible. Una variante exploratoria proyectó la composición a la fracción disponible, pero produjo después rechazo por incompatibilidad entre densidad, presión y estado conservativo. La variante fue descartada; el código entregado no tiene clamp ni proyección de inventario. El caso y el log de fallo están bajo `diagnostic/` y `results/`.

Esto expone que la relación `Πe(SRv)` aislada no determina por sí sola un donante termodinámico realizable durante un ciclo periódico. El estado del solver sólo separa etiqueta fresca y especies restantes; no mantiene los inventarios extensivos independientes de desplazamiento, mezcla y bypass que usa el modelo incremental. Además, se necesita enlazar el volumen equivalente de entrada a presión/temperatura de referencia con el volumen instantáneo del cilindro, contabilizar entalpías de corrientes y pV una sola vez, y devolver desde el escape la composición/energía que realmente existe en el conducto. Reiniciar el progreso en el límite de ciclo tampoco resuelve la historia de inventario retenido.

No se ejecutaron 11500 ni 13500 rpm ni Yamaha 6 porque el único diagnóstico no pasó realizabilidad del donante. No se reportan potencia, atrapamiento, periodicidad o comparación experimental del X30 con B90. Esto evita presentar un fallo de acoplamiento como evidencia de desempeño. La configuración y el log de la tentativa se conservan como `SCRE-8500-attempt.dino2` y `SCRE-8500-failure.log`; los CSV incompletos no se consideran resultados.

## Pruebas y artefactos

- `dotnet run --project tests/Dino2.TwoStroke.Tests -- --blair-scavenging-bank`: PASS para la reproducción de banco B90 y las pruebas de conversión volumétrica/másica.
- `dotnet build src/Dino2.Cli/Dino2.Cli.csproj -c Release --no-restore`: PASS durante el diagnóstico; los cambios experimentales del solver se retiraron después.
- Se conserva el intento fallido y su configuración para reproducibilidad, identificados explícitamente como diagnóstico no válido.
- No se ejecutaron V4, Cartwright, modelo 4T, campañas ni portable.

## Siguiente condición de integración

Implementar primero un banco termodinámico aislado con estado extensivo por zona, volumen físico variable, volumen equivalente de suministro, masas por especie, energía interna y trazador. Sus pruebas deben cubrir compresión/expansión, corrientes de distinta composición y temperatura, entrada/salida simultánea, bypass, reversión a transfers, retorno real del escape, agotamiento sin clamps y refinamiento temporal. Sólo después de aprobar esos balances corresponde adaptar la cara de escape del solver y ejecutar los tres casos focalizados.
