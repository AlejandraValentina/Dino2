# Exportación CAD y trazas

CSV: `crank_angle_deg,lift_mm`, ciclo 0–720° de cigüeñal, puntos de evento explícitos, unidades declaradas en el encabezado. Importación acepta únicamente ese contrato, filas numéricas finitas crecientes, alzada ≤25 mm y cierre periódico. Asigna SHA-256 a la traza importada.

DXF: R2000 `LWPOLYLINE` cerrada, capa `CAM_PROFILE`, `$INSUNITS=4` (mm), contorno 2D para ataque directo con rodillo o seguidor plano. La prueba verifica cabecera de unidades, cantidad exacta de vértices, finitud y cierre del fixture. No se genera STEP ni sólido 3D. CAD DXF/Fusion 360 no ha sido ejecutado en esta estación; por tanto la interoperabilidad con una versión concreta de Fusion sigue pendiente, aunque el contenedor DXF y dimensiones están verificados desde código.

El contacto de balancín lanza `NotSupportedException` explicando los centros 2D faltantes. Si se elige esa geometría no se debe interpretar CSV de alzada como perfil físico de la leva.

Procedimiento: generar el CSV desde el panel, importarlo en el mismo editor para verificar trazabilidad/cierre; abrir el DXF en un CAD que implemente R2000, medir radio base y unidades; guardar captura y versión del importador antes de afirmar compatibilidad. Aún falta adjuntar esa evidencia externa.
