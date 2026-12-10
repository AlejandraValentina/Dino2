# Contrato de intercambio con la caracterización CFD

## Geometría y plano de frontera

Cada runner 1D caracterizado puede declarar un objeto `jet` en `independentTransfers.paths[]`. El identificador es único por cilindro y vincula el runner con la cara CFD. El azimut pertenece a [0°, 360°). La inclinación vertical positiva apunta hacia la culata. La orientación horizontal positiva gira desde la radial entrante hacia azimut creciente. El vector unitario resultante está en la base local (radial entrante, tangencial, axial). El diámetro hidráulico es el dato suministrado para la sección completamente abierta. Las configuraciones con dato ausente omiten el campo correspondiente. Las aperturas geométricas instantáneas provienen de la cara cilindro y de la cinemática del pistón existentes.

## Estado por muestra

`transfer_jets_json` agrega a la traza del cilindro los runners con `jet` declarado. Para cada muestra entrega área geométrica (m²), área efectiva cuando la conoce ports-v4, flujo másico y de trazador (kg/s), flujo de entalpía total (W), presión del cilindro y de la celda de borde (Pa). Cuando existe solución de garganta aparecen su presión, temperatura estática, densidad, velocidad y flujo advectivo de cantidad de movimiento (N). Masa, velocidad y entalpía son positivas hacia el cilindro. El vector advectivo se orienta según el sentido instantáneo del flujo. El caudal y la entalpía son los del paquete aceptado de la cara. La salida utiliza una observación del runner existente, sin un nuevo estado conservativo. El ángulo de traza se cuenta en grados desde PMS y puede superar 360° en el ciclo EVO–EVO.

Las presiones de cárter y escape se obtienen de las columnas de frontera de la misma traza. Para una entrada CFD que necesita un perfil de estancamiento, identificar explícitamente la ubicación y transformar desde las variables estáticas usando el estado de gas asociado. Los datos históricos que solo tienen una lumbrera agregada no permiten desagregar áreas, direcciones ni flujos por puerto.

## Perfil de vuelta al solver

El JSON 2T puede recibir `customBlairProfile` con `id`, `source`, `maximumSr` y una representación. `source` declara referencia, clase (`Measured`, `Derived`, `Estimated` o `Cfd`), incertidumbre estándar de SEv, método y SHA-256 opcional de la caracterización. La representación es `incremental` con los cinco parámetros B90 o `curve` con pares `sr`/`se`. Incluir referencia de presión, temperatura y volumen en el método, junto con malla, balance de trazador y agregación por régimen si el origen es CFD. La curva se caracteriza en volumen, desde carga residual pura y con el mismo suministro/salida equivalente que el banco.

El acoplamiento termodinámico actual consume perfiles congelados con transfer agregado. Los runners 1D producen observaciones por cara para caracterizar esos perfiles. El uso simultáneo del cierre Blair con los runners independientes requerirá rutear cada paquete firmado directamente al cierre zonal.
