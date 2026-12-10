# Contrato de intercambio con la caracterización CFD

## Geometría y plano de frontera

Cada runner 1D caracterizado puede declarar un objeto `jet` en `independentTransfers.paths[]`. El identificador es único por cilindro y vincula el runner con la cara CFD. El azimut pertenece a [0°, 360°). La inclinación vertical positiva apunta hacia la culata. La orientación horizontal positiva gira desde la radial entrante hacia azimut creciente. El vector unitario resultante está en la base local (radial entrante, tangencial, axial). El diámetro hidráulico es el dato suministrado para la sección completamente abierta. Las configuraciones con dato ausente omiten el campo correspondiente. Las aperturas geométricas instantáneas provienen de la cara cilindro y de la cinemática del pistón existentes.

## Estado por muestra

`transfer_jets_json` agrega a la traza del cilindro los runners con `jet` declarado. Para cada muestra entrega área geométrica (m²), área efectiva cuando la conoce ports-v4, flujo másico y de trazador (kg/s), flujo de entalpía total (W), presión del cilindro y de la celda de borde (Pa). Cuando existe solución de garganta aparecen su presión, temperatura estática, densidad, velocidad y flujo advectivo de cantidad de movimiento (N). Masa, velocidad y entalpía son positivas hacia el cilindro. El vector advectivo se orienta según el sentido instantáneo del flujo. El caudal y la entalpía son los del paquete aceptado de la cara. La salida utiliza una observación del runner existente, sin un nuevo estado conservativo. El ángulo de traza se cuenta en grados desde PMS y puede superar 360° en el ciclo EVO–EVO.

Las presiones de cárter y escape se obtienen de las columnas de frontera de la misma traza. Para una entrada CFD que necesita un perfil de estancamiento, identificar explícitamente la ubicación y transformar desde las variables estáticas usando el estado de gas asociado. Los datos históricos que solo tienen una lumbrera agregada no permiten desagregar áreas, direcciones ni flujos por puerto.

## Perfil de vuelta al solver

El JSON 2T puede recibir `customBlairProfile` con `id`, `source`, `maximumSr` y una representación. `source` declara referencia, clase (`Measured`, `Derived`, `Estimated` o `Cfd`), incertidumbre estándar de SEv, método y SHA-256 opcional de la caracterización. La representación es `incremental` con los cinco parámetros B90 o `curve` con pares `sr`/`se`. Incluir referencia de presión, temperatura y volumen en el método, junto con malla, balance de trazador y agregación por régimen si el origen es CFD. La curva se caracteriza en volumen, desde carga residual pura y con el mismo suministro/salida equivalente que el banco.

El acoplamiento termodinámico actual consume perfiles congelados con transfer agregado. Los runners 1D producen observaciones por cara para caracterizar esos perfiles. El uso simultáneo del cierre Blair con los runners independientes requerirá rutear cada paquete firmado directamente al cierre zonal.

## Importación tabulada

`Dino2.Cli --import-cfd-scavenging-profile <perfil.json> <perfil-dino.json>` importa el formato JSON/CSV del exportador Muse y escribe un `TwoStrokeBlairProfile` utilizable en `customBlairProfile`. La tabla SEv(SR) se conserva punto por punto y se valida sin suavizado, ajuste ni corrección automática. El dominio debe iniciar en (0,0), cubrir el SR máximo declarado, tener SR estrictamente creciente, SEv no decreciente y cada pendiente secante en [0,1], condición que mantiene no negativos los inventarios del banco conservativo. La salida, cuando exista, debe ser una fracción entre cero y uno. Errores de formato o de dominio identifican el archivo/observable afectado.

Se reconocen las claves heredadas del exportador (`curva_SEv_SR_origen`, `dominio_SR`, `incertidumbre_declarada`, `geometria`, `condiciones`, `fuente` y `medido`) y el esquema tabulado JSON (`curve`/`curva_SEv_SR`, `maximumSr`, `exhaustPurity`, `trappingEfficiency`, `shortCircuit`, `tracerEvolution`, `applicationDomain`, `resolution`, `verification`, `validation`, `provenance`). Los observables adicionales se retienen como evidencia adjunta; no se infieren unos de otros. El SHA-256 calculado identifica el CSV SEv importado.

La interfaz actual de Muse solo trae una tabla SEv, pureza de escape y metadatos de procedencia/geometría/condiciones. Eficiencia de atrapamiento, cortocircuito como función de SR, evolución espacio-temporal del trazador, incertidumbre por malla/tiempo y estado verificable de validación no están en el perfil slice heredado. Deben exportarse explícitamente cuando se midan. El importador etiqueta el perfil `Cfd`; esto documenta el origen, no valida el modelo contra un motor.

La restricción sobre transfers independientes anterior permanece vigente: esta importación no elimina el rechazo del acoplamiento Blair + runners 1D ni constituye integración multicilíndrica.
