# Integración Desktop

El botón “Diseño 4T: levas, dinámica, tapa y Pareto…” abre el panel desde el espacio de motor/variantes. Permite editar dos alzadas, duraciones, centros, ley de movimiento, mecanismo, seguidor, círculo base, rampas, holgura, radio rodillo y brazos/ángulo de rocker; generar perfiles; simular la configuración completa con `EngineSimulation`; analizar dinámica/tapa; crear campaña Pareto; importar CSV/exportar CSV y DXF. Aplicación de candidato verificado usa la ruta `ApplyStudyVariant`, que invalida B vigente y preserva A original.

El wizard continúa creando un proyecto 4T editable. Su editor abre el espacio de trabajo que contiene el acceso al diseñador. El diseño conceptual y los perfiles se serializan en el mismo `.json` del motor. No se abre automáticamente una segunda ventana desde el wizard.

Verificado en Windows/WPF: `DESKTOP-4T.log`, 53/53; build Release sin warnings. Hay soporte UI para A/B por la infraestructura existente y protección del proyecto hasta pulsar aplicar. Sección “Diseño 4T” no se ha enlazado aún al `DesignToolsWindow` genérico ni a informes de proyecto. Pendiente: wizard en pasos guiados de tapa/leva, visualizaciones de trazas/Pareto/cargas, controles para reanudar/pausar, comparación de curvas del candidato, persistencia del checkpoint desde UI y pruebas de resolución/DPI específicas del panel nuevo.
