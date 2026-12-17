# Regresión de la ronda 1

Fecha: 2026-12-17. Rama: `feature/dino2-1.6-turbocharging`.

`scripts/verify.ps1` terminó con código 0. La regresión completa ejecutó build Release, consistencia de versión, física/persistencia, sobrealimentación mecánica monocilíndrica 4T y 2T, red reactiva, estudios, redes multicilíndricas, matriz espacial/temporal, campañas 1.5, Desktop, validación generalizada y las reproducciones CLI 4T/2T/Otto. Las suites largas se ejecutaron, sin exclusiones. El script imprimió tiempo por etapa. Todavía no incluye casos turbo nuevos.

Recuentos destacados: `Dino2.Tests` 61/61; `Dino2.FourStroke.Tests` 25/25; `Dino2.Reactive.Tests` 19/19, incluidas expansión de turbina, interpolación de mapa, balance/raíz de eje y paso desde cero; shell Desktop pasó con versión `Dino2 1.6` y títulos `1.6.0.0`. Las campañas de sobrealimentación 1.5 conservaron resultados y balances.

`scripts/verify-version-consistency.ps1` confirmó `FileVersion=1.6.0.0` en Release y presentación `Dino2 1.6`. `git diff --check` pasó. El portable 1.5 preexistente se verificó por SHA-256: `82E92DF9DC9DA0F9C2F35CA751C0EDD34B1F07E860A66953290E5031913A8382`.

La verificación de ronda 1 no fue una aceptación de turboalimentación de motores; en ese momento el acoplamiento de turbina/eje todavía no estaba integrado.

## Ronda 2 — eje integrado en la red multicilíndrica 4T

El build Release y la consistencia de versión se repitieron después de integrar el eje en el estado del ciclo. Se ejecutaron los suites completos de `Dino2.Tests` (61/61), `Dino2.FourStroke.Tests` (25/25), `Dino2.Reactive.Tests` (19/19), `Dino2.Studies.Tests` (7/7), `Dino2.TwoStroke.Tests`, `Dino2.Multicylinder.Tests`, `Dino2.Desktop.Tests` (51/51 base más generalizados y supercharging), y las seis reproducciones CLI (Otto, 4T y 2T). También se ejecutaron las suites dedicadas de sobrealimentación 4T/2T, campañas multicilíndricas, red física, matriz de resolución, casos compartidos 2T y nueva red turbo.

La verificación general se hizo en más de una invocación: una primera ejecución encontró una incompatibilidad del fixture `TurboShaftId`, que fue corregida; una segunda detectó doble contabilización de pérdidas en la ruta histórica de compresor mecánico. Tras limitar el término nuevo de pérdida a componentes conectados al eje turbo, se compilaron todos los proyectos, se repitieron `--supercharging-engines-full` (incluye L4, V8, W12 y W16 con Roots/tornillo/centrífugo), `--turbo-network`, Desktop base/generalizado/supercharging, los CLI y `verify-version-consistency.ps1`. Todos esos comandos terminaron correctamente. No se declara una única invocación ininterrumpida de `verify.ps1` posterior al último cambio contable.

Después se agregó la rama paralela de wastegate. El proyecto de pruebas multicilíndricas compiló sin warnings y pasaron `--supercharging` (incluye la ley de apertura y caudal de wastegate) y `--turbo-network` (incluye validación del grafo turbina+wastegate).

Tras ajustar el fixture de `--turbo-network`, el L4 sintético converge dentro del dominio declarado a 4000 rpm con Roots, turbina genérica, wastegate proporcional e intercooler: 179 ciclos, error periódico `9.10e-6`, eje `51527.7 rpm`, residuo medio `0.796 W`, caudal de turbina `0.001030 kg/ciclo`, caudal de wastegate `0.001195 kg/ciclo`, y energía global `-5.34e-12 J`. El trabajo del compresor turbo no se descuenta del cigüeñal. El caso también guarda y reabre la configuración y el resultado, incluido el estado de eje. Es una verificación numérica funcional con áreas y eficiencias genéricas; no representa un turbo comercial, no tiene validación experimental y no demuestra estabilidad dinámica.

El mismo stage valida además el biturbo paralelo L4: dos ejes independientes a `53127.3 rpm`, residuo medio `0.425 W` por eje, dominio `Inside`, periodicidad `9.20e-6`, potencia al freno `64.66 kW` y residuo global `5.34e-12 J`. Ambos compresores Roots, turbinas, wastegates e intercooler común están presentes en la red y en los ledgers.

Al cierre de la ronda 2, la verificación turbo de motor cubría el L4 simple y paralelo en Core. La prueba Desktop turbo llegó en la ronda 3.

## Ronda 3 — Desktop y regresión completa

La interfaz generalizada 4T recibió los modos Roots/tornillo/centrífugo accionados por turbo, parámetros principales de eje/turbina, importación CSV/JSON del mapa de turbina, wastegate proporcional y resumen de régimen/residuo. El smoke Desktop ejecutó un V4 turbo Roots con intercooler y wastegate, guardó y reabrió proyecto y resultados; también repitió las rutas V8 mecánicas, mapa centrífugo, 2T mecánico, exportaciones y capturas 1366×768/1920×1080. La compilación Release terminó sin warnings. Commit local: `0c6211ff08ba4e969af1253d6df862d9c9cfaa25`.

Luego se ejecutó `scripts/verify.ps1` completo e ininterrumpido en la rama actual, sin `-SkipDesktop`; terminó con código 0. Pasaron build Release (0 warnings), `verify-version-consistency` (configuración y ejecutable `1.6.0.0`, Desktop `Dino2 1.6`), Core 61/61, 4T 25/25, Reactive 19/19, Studies 7/7, suites 2T completa y dedicada, campañas multicilíndricas, biturbo/turbo, matriz de red física/resolución, shared-case, sobrealimentación, Desktop base, generalized, supercharging y las tres reproducciones CLI. Las etapas imprimieron duración; entre las más costosas: Core 386.34 s, Reactive 112.64 s, matrix 134.94 s, Desktop base 249.13 s, generalized 92.32 s y supercharging Desktop 65.68 s. En el mismo recorrido pasó la prueba turbo L4 más biturbo L4, incluida wastegate física y balances.

Esta regresión acredita conservación de Dino2 1.5 y el nuevo alcance funcional ejercitado; no completa la matriz de aceptación 1.6. Aún faltan acoplamiento turbo 2T, aceptación V8 por bancada/W12 turbo en Desktop, interfaz de multiturbina/twin-scroll, visualización del mapa de turbina y trazas turbo, sensibilidad/benchmark específicos y distribución portable 1.6. No se ha creado portable, publicado ni integrado esta rama en main.

## Aceptación funcional final

El 17 de diciembre de 2026, `scripts/verify.ps1` terminó con código `0` en una ejecución continua después del último cambio de producto, con Desktop habilitado. Pasaron las 29 etapas, incluido el build Release sin advertencias, versión de ejecutable `1.6.0.0` y pie de Desktop `Dino2 1.6`. [Salida completa](verify-full.log)

- Core 61/61, física 4T 25/25, termoquímica 20/20 y estudios 7/7.
- 2T histórico, sobrealimentación mecánica y redes compartidas. El turbo medio cubrió el punto aceptado, la variante combinada, la búsqueda sin equilibrio aceptado y el rechazo fuera de mapa.
- Red física 4T y resolución, L4 simple y paralelo, L4 centrífugo a tres regímenes, V6/V8/V12/W12/W16 turbo por grupos y veinte casos de sensibilidad. Las pruebas históricas de sobrealimentación 4T también pasaron.
- Desktop histórico, incluida la suite 4T 51/51, estudios 11/11, versiones, ventanas generalizadas y sobrealimentación. La nueva aceptación WPF cubrió L4 con mapa, V8 biturbo, W12 multiturbina y 2T turbo con simulación, guardado, reapertura y exportación.
- Reproducciones CLI Otto, 4T y 2T.

Los ajustes posteriores del entorno de pruebas añadieron la comprobación exacta del tamaño renderizado de WPF y los campos adicionales de conservación del caso combinado. Las ejecuciones dedicadas terminaron con código `0`. [Resoluciones Desktop](verify-desktop-resolutions.log) · [Salida 2T](two-stroke-turbo.log)
