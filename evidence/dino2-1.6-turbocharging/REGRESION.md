# Regresión de la ronda 1

Fecha: 2026-12-17. Rama: `feature/dino2-1.6-turbocharging`.

`scripts/verify.ps1` terminó con código 0. La regresión completa ejecutó build Release, consistencia de versión, física/persistencia, sobrealimentación mecánica monocilíndrica 4T y 2T, red reactiva, estudios, redes multicilíndricas, matriz espacial/temporal, campañas 1.5, Desktop, validación generalizada y las reproducciones CLI 4T/2T/Otto. Las suites largas se ejecutaron, sin exclusiones. El script imprimió tiempo por etapa. Todavía no incluye casos turbo nuevos.

Recuentos destacados: `Dino2.Tests` 61/61; `Dino2.FourStroke.Tests` 25/25; `Dino2.Reactive.Tests` 19/19, incluidas expansión de turbina, interpolación de mapa, balance/raíz de eje y paso desde cero; shell Desktop pasó con versión `Dino2 1.6` y títulos `1.6.0.0`. Las campañas de sobrealimentación 1.5 conservaron resultados y balances.

`scripts/verify-version-consistency.ps1` confirmó `FileVersion=1.6.0.0` en Release y presentación `Dino2 1.6`. `git diff --check` pasó. El portable 1.5 preexistente se verificó por SHA-256: `82E92DF9DC9DA0F9C2F35CA751C0EDD34B1F07E860A66953290E5031913A8382`.

La verificación de ronda 1 no fue una aceptación de turboalimentación de motores; en ese momento el acoplamiento de turbina/eje todavía no estaba integrado.

## Ronda 2 — eje integrado en la red multicilíndrica 4T

El build Release y la consistencia de versión se repitieron después de integrar el eje en el estado del ciclo. Se ejecutaron los suites completos de `Dino2.Tests` (61/61), `Dino2.FourStroke.Tests` (25/25), `Dino2.Reactive.Tests` (19/19), `Dino2.Studies.Tests` (7/7), `Dino2.TwoStroke.Tests`, `Dino2.Multicylinder.Tests`, `Dino2.Desktop.Tests` (51/51 base más generalizados y supercharging), y las seis reproducciones CLI (Otto, 4T y 2T). También se ejecutaron las suites dedicadas de sobrealimentación 4T/2T, campañas multicilíndricas, red física, matriz de resolución, casos compartidos 2T y nueva red turbo.

La verificación general se hizo en más de una invocación: una primera ejecución encontró una incompatibilidad del fixture `TurboShaftId`, que fue corregida; una segunda detectó doble contabilización de pérdidas en la ruta histórica de compresor mecánico. Tras limitar el término nuevo de pérdida a componentes conectados al eje turbo, se compilaron todos los proyectos, se repitieron `--supercharging-engines-full` (incluye L4, V8, W12 y W16 con Roots/tornillo/centrífugo), `--turbo-network`, Desktop base/generalizado/supercharging, los CLI y `verify-version-consistency.ps1`. Todos esos comandos terminaron correctamente. No se declara una única invocación ininterrumpida de `verify.ps1` posterior al último cambio contable.

Después se agregó la rama paralela de wastegate. El proyecto de pruebas multicilíndricas compiló sin warnings y pasaron `--supercharging` (incluye la ley de apertura y caudal de wastegate) y `--turbo-network` (incluye validación del grafo turbina+wastegate). La rama de wastegate aún no tiene un punto de motor turbo aceptado en dominio.

El caso `--turbo-network` es periódico (104 ciclos, error `8.37e-6`) y su residuo global de energía es `-3.84e-11 J`. Se marca explícitamente `OutsideDomain` porque la relación de presión Roots excede el contrato del modelo y la turbina genérica sale de su expansión declarada. Sus valores (incluida potencia de freno negativa) no son una predicción física aceptada ni validación experimental. Sí verifican que el solver rechaza el punto y cierra el balance con energía rotacional, pérdidas de compresor/turbina y cojinetes.

Quedan sin evidencia turbo end-to-end dentro de dominio: 4T aceptado, 2T con turbo, multicilíndrico turbo, wastegate, multiturbina, editor/persistencia turbo, portable y sensibilidad/benchmark. La suite Desktop de sobrealimentación prueba la capacidad mecánica 1.5 y no constituye prueba de turbo.
