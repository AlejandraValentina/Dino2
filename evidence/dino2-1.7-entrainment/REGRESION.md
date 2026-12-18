# Regresión

La verificación focalizada B1/B2 pasó 2/2 grupos: `two-zone-focused.log`. Incluye el rechazo del kernel mínimo cuando no hay inventario entrained suficiente.

La ejecución integral final de `scripts/verify.ps1` terminó con código 0, sin `-SkipDesktop`, después del último cambio funcional. El log íntegro es `verify-C1-C2-full.log`. Pasaron compilación Release (0 advertencias/errores) y consistencia de versión; `Dino2.Tests` 62/62, FourStroke 25/25, Reactive 24/24 (incluye combustión entrainment 4T/2T y bloqueos de dominio), Studies 7/7, pruebas 2T y multicilindro, redes físicas/sensibilidad, cárter compartido, sobrealimentación, 51/51 verificaciones Desktop 4T, UI de estudios 11/11, auditorías, escenarios generalized multicylinder, smoke Desktop y CLI Otto/4T/2T.

Las etapas más largas de esta ejecución incluyeron 368,33 s para `Dino2.Tests`, 207,86 s Reactive, 160,44 s multicilindro agrupado, 133,18 s matriz física multicilindro, 224,30 s Desktop, 82,32 s generalized Desktop y 59,92 s Desktop sobrealimentado. Los CLI Otto, 4T y 2T completaron en 0,93 s, 1,47 s y 13,79 s. El log completo preserva también el detalle de ciclos, pasos, balances y sensibilidades de los bancos ejecutados.

Una primera ejecución integral anterior pasó todas las etapas salvo una excepción transitoria de archivo ocupado en `ScientificCompatibilityChecks` de 2T; la suite 2T focalizada pasó y la repetición integral final pasó también esa etapa. Las rutas históricas de 1.6 y las integraciones opt-in de B3/B4 quedan verificadas. Esto es aceptación numérica sintética, no validación experimental; siguen vigentes los límites de alcance enumerados en `DICTAMEN-FINAL.md`.
