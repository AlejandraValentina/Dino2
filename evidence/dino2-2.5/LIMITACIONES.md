# Limitaciones y trabajo pendiente

- No hay validación experimental nueva de leva, tapa, tren de válvulas o motor. Verificación numérica, pruebas de software y validación experimental se mantienen separadas.
- Perfiles fuente no se declaran fabricables. No se calcula tensión, contacto elastohidrodinámico, fatiga, flutter/modal distribuido ni certificación del tren.
- Balancín tiene cinemática de brazos finitos; faltan coordenadas 2D de pivote/eje y contacto CAD. SOHC/DOHC no están modelados como arquitectura y tren físico separado.
- El CSV es importable/exportable; la interfaz no ofrece editor visual de controles spline ni superposición de gráficas.
- La tapa es conceptual, con asiento/garganta estimados en la UI; sin 3D/tolerancias no se certifica interferencia. No hay flujo/Cd inferido por falta de mapa/banco.
- DXF 2D está verificado estructuralmente y en unidades; no hay STEP/solid 3D ni evidencia de importación en Fusion 360.
- Pareto se verifica en Core y se expone para alzada intake con potencia/torque y presión; no cubre desde UI toda la optimización de conductos/temperatura/compresión/BSFC/VE/bombeo/cargas. UI de cancelación/resume y curvas de Pareto pendiente.
- No se ha corrido la campaña 2.4/2.5 completa en motores comerciales X30/TCC-III ni la regresión Release integral Stage16/portable final de 2.5.
- La aptitud comercial no queda demostrada mientras falten esos flujos y verificaciones externas. Los campos fuera de dominio del solver siguen clasificación propia del evaluador y no deben usarse para recomendar fuera del régimen válido.
