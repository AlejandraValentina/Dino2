# Regresión de la ronda 1

Fecha: 2026-12-17. Rama: `feature/dino2-1.6-turbocharging`.

`scripts/verify.ps1` terminó con código 0. La regresión completa ejecutó build Release, consistencia de versión, física/persistencia, sobrealimentación mecánica monocilíndrica 4T y 2T, red reactiva, estudios, redes multicilíndricas, matriz espacial/temporal, campañas 1.5, Desktop, validación generalizada y las reproducciones CLI 4T/2T/Otto. Las suites largas se ejecutaron, sin exclusiones. El script imprimió tiempo por etapa. Todavía no incluye casos turbo nuevos.

Recuentos destacados: `Dino2.Tests` 61/61; `Dino2.FourStroke.Tests` 25/25; `Dino2.Reactive.Tests` 19/19, incluidas expansión de turbina, interpolación de mapa, balance/raíz de eje y paso desde cero; shell Desktop pasó con versión `Dino2 1.6` y títulos `1.6.0.0`. Las campañas de sobrealimentación 1.5 conservaron resultados y balances.

`scripts/verify-version-consistency.ps1` confirmó `FileVersion=1.6.0.0` en Release y presentación `Dino2 1.6`. `git diff --check` pasó. El portable 1.5 preexistente se verificó por SHA-256: `82E92DF9DC9DA0F9C2F35CA751C0EDD34B1F07E860A66953290E5031913A8382`.

Esta verificación no es una aceptación de turboalimentación de motores; el acoplamiento de turbina/eje con el integrador y su regresión funcional todavía no están implementados.
