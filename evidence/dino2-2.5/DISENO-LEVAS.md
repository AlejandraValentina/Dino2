# Diseñador de levas

`CamLobeDesign` genera movimiento sinusoidal, armónico, cicloidal, 3-4-5, 4-5-6-7 y spline Hermite monótono con controles normalizados. Incluye alzada, duración y centro en grados de cigüeñal, rampas separadas, holgura, radio base y rodillo, selección de seguidor y cinemática de ataque directo/balancín de brazos finitos. `CamDesignParameters` permite optimizar alzadas, duración, centro y LSA (grados de árbol).

El perfil exportado/importado está definido sobre 0–720° de cigüeñal con los extremos periódicos. `ApplyTo` calcula SHA-256 del perfil y conserva el origen. La importación exige CSV `crank_angle_deg,lift_mm`, orden estricto, alzada no negativa y cierre periódico. Al importar una tabla no se infiere geometría de contacto ni una ley de leva.

La ley de levantamiento tiene rampas 4-5-6-7 de toma de holgura para impedir un salto de aceleración en contacto. La parte principal se evalúa con la familia elegida. Continuidad declarada es la de la función de desplazamiento ideal por familia; el empalme completo, contacto, fabricación, juego térmico y tren real requieren analizar el resultado del perfil y datos del mecanismo.

El panel está disponible desde el espacio de motor 4T. Las entradas son unidades indicadas en cada fila; edición no modifica el motor anfitrión hasta ejecutar acciones. El perfil llega al solver como `PoppetValve.LiftProfile`.

Límites actuales: la interfaz todavía no ofrece una tabla editable de puntos de control de spline ni trazado de perfil polar; la API Core sí acepta controles spline. SOHC/DOHC no son modelos geométricos separados. El balancín calcula alzada por brazos/ángulo, pero no se exporta su contacto CAD sin posición 2D del pivote y eje de árbol. Una ley suave no demuestra fabricabilidad.
