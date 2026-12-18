# Validación 4T

No hay aún motor 4T aceptado con entrainment. El núcleo y el acoplador geométrico ahora tienen pruebas de banco (ver MODELO-DOS-ZONAS.md y `two-zone-focused.log`), pero no se integraron a `ReactiveSimulator`. El host 4T actual mantiene una energía y composición global, calcula flujo por válvulas y aplica la reacción analítica prescrita en su etapa aceptada; requiere cambiar el vector de estado, residuos adaptativos, eventos de encendido, balances y periodicidad para alojar dos zonas sin mutar etapas rechazadas.

No se reportan CA10/50/90, trabajo, periodicidad, contacto de pared, comparación de motor ni trazas de presión de entrainment. Wiebe permanece intacta y predeterminada; no se levantó el bloqueo de motor.
