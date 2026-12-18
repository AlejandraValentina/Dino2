# Regresión

La verificación focalizada B1/B2 pasó 2/2 grupos: `two-zone-focused.log`. Incluye el rechazo del kernel mínimo cuando no hay inventario entrained suficiente.

La última ejecución de `scripts/verify.ps1` terminó correctamente (exit 0), sin `-SkipDesktop`; su salida completa y tiempos por etapa están en `verify-full.log`. Incluye build Release (0 advertencias/errores), versión central, Dino2.Core/Storage 62/62, 4T 25/25, Reactive 22/22 (incluidas las pruebas B1/B2), estudios 7/7, 2T, redes multicilíndricas, sensibilidad, Desktop y CLI Otto/4T/2T. Se ejecutó tras el último cambio funcional. Una ejecución previa aislada tuvo una falla transitoria de foco visual; una repetición completa de Desktop terminó bien y la ejecución final completa también pasó.

Las rutas históricas de 1.6 siguen pasando. Esta regresión verifica el código existente y los componentes B1/B2; no convierte entrainment en un motor aceptado. Permanecen incompletos los adaptadores de motor 4T/2T, Desktop/persistencia específica, aceptación experimental y distribución 1.7.
