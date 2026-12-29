# Cinemática y contacto

`CamKinematics.Analyze` recorre un ciclo de 720° de cigüeñal, reporta el ángulo correspondiente de árbol, velocidad, aceleración y jerk, apertura/cierre, duración total, duración sobre 0.5 y 1.0 mm y separación entre centros. Los derivados se obtienen por diferencias finitas centradas a paso restringido y se expresan en SI (m/s, m/s², m/s³); los ángulos se conservan en grados y se etiquetan por eje.

`CamContactGeometry` calcula envolvente radial directa y el ángulo de presión/radio de curvatura. El seguidor plano usa una envolvente distinta al rodillo. Informa mínimo de curvatura y riesgo geométrico de socavado según el radio de contacto. El reporte no es una certificación de contacto elástico, lubricación o tensiones.

Balancín usa la geometría angular finita: `sin φ = sin φ0 + s_cam/a_cam`, `y_valve = a_valve (sin φ − sin φ0)` con signos de orientación y cotas. No reemplaza una geometría con pivote móvil ni un análisis 2D de contacto. Para ese caso la exportación CAD falla explícitamente.

Comprobaciones reproducibles: conversión de fase, LSA 110° árbol desde centros sintéticos, finitud y cierre, ley/cinemática de balancín, ángulo de presión, envolvente plana/rodillo y rechazo explícito de contacto de rocker en `tests/Dino2.FourStroke.Tests/Program.cs`.

Pendiente: interfaz de gráficos superpuestos de admisión/escape y perfiles de velocidad/aceleración/jerk; controles de ángulo de presión máximo con criterio configurable; tablas editables para la spline. Los límites de fabricación no se inventan.
