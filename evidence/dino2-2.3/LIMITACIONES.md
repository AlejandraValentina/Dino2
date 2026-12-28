# Limitaciones y trabajo pendiente

Este corte no completa Dino2 2.3. La referencia de mezcla perfecta es un control coincidente con el caso base y no reduce el error de potencia. PerfectDisplacement y DisplacementThenMixing (Benson–Brandham) ya completan ciclos 2T con balances y sensibilidad al paso verificados; esto constituye una mejora nueva de barrido integrada, aunque no validada experimentalmente.

Se ejecutaron las campañas X30 Senior/Junior (8500/11500/13500 rpm), Cartwright A–D y la grilla Pareto de referencia; resultados y exclusiones están en CAMPANAS.md. E/F/R0 de Cartwright no cierran periodicidad y no se usan para predicción. PerfectDisplacement cierra la banda Pareto en 1x/2x/4x; Benson–Brandham sigue bloqueado a 5000 rpm en 2x/4x. Quedan pendientes sensibilidad global y comparación A/B de la nueva ley en Desktop. El portable 2.3.0 está construido, con SHA-256 y CLI verificado; su smoke Desktop no pudo iniciarse con el árbol UI Automation oculto. La suite Desktop completa conserva además un fallo 4T de resaltado de geometría; los smoke tests enfocados de wizard 2T y optimizer 2T pasan. La validación experimental y aptitud comercial predictiva siguen sin demostrar.

Próximo trabajo: verificar reaparición de zona acoplada al motor; completar sensibilidad global y ensayos de precisión para los candidatos Pareto; investigar o mantener excluidos los casos no periódicos de Cartwright E/F/R0 con evidencia; completar portable.

## Transición numérica verificada

La solución limita el paso con el tiempo característico de agotamiento (`m/|m_dot|`) y activa la transición conservativa al llegar bulk a `1e-14 kg`. El paso no calcula composición o temperatura de una masa residual en cero. Especies, energía y tracer permanecen en el estado del cilindro y pasan al inventario activo; el estado de una zona conserva esos caudales tras la transición. La detección activa una fusión con masa residual finita, no una búsqueda de raíz del evento. Se verificaron PerfectDisplacement y Benson–Brandham a 4000 rpm, a paso nominal y medio paso, además de flujo inverso tras agotamiento y el banco termodinámico. Detalle reproducible en VALIDACION-MATEMATICA.md.

## Hipótesis de transición ensayada y descartada

Se probó redirigir gradualmente el caudal de salida del bulk hacia el inventario jet cuando el bulk bajaba del umbral numérico de proyección `1e−12 kg`. Aunque la partición algebraica conservaba el caudal firmado, la integración del motor terminó en una garganta de admisión fuera del intervalo termodinámico implementado `200–6000 K`. La hipótesis no conserva de forma demostrada la energía de los paquetes y se retiró del código; no se modificaron límites ni tolerancias. El error exacto se reproduce al volver a implementar el routing y ejecutar `--scavenging-reference-closures` en la revisión experimental que precedió a `36a2342`; se sustituyó por la transición conservativa documentada arriba.

