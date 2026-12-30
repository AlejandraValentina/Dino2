# Auditoría dimensional CAD

## Levas

El exportador de leva produce `LWPOLYLINE` 2D cerrada en milímetros (`$INSUNITS=4`) de la envolvente calculada por `CamContactGeometry`; el análisis de contacto no admite balancín sin su posición de pivote y ejes 2D. El solver recibe `CamLobeDesign.ApplyTo` como perfil de alzada independiente. El DXF representa la envolvente 2D exportable; no genera un árbol, alojamiento, pieza 3D ni geometría de balancín.

Se añadió lectura de pares DXF independiente del exportador en FourStroke.Tests. Comprueba bandera de cierre, 720 vértices finitos, radio de círculo base y alzada en centro de evento contra el perfil de leva consumido por el solver. La suite focal 4T pasó 29/29 grupos en Release; el cierre geométrico se compara contra el segmento de cierre calculado y no contra un umbral angular aproximado.

## Desarrollo del difusor

El desarrollo del tronco de cono utiliza generatriz `s = sqrt(L² + ((D-d)/2)²)`, radios `R1=sD/(D-d)`, `R2=sd/(D-d)` y sector `θ=π(D-d)/s`. El nuevo DXF incluye dos arcos concéntricos exactos y dos cierres radiales en mm. Un lector de grupos DXF escrito por separado calcula y contrasta radios/ángulos, valida endpoints y verifica que las longitudes de arco sean `πD` y `πd` bajo cultura `fr-FR`.

## Estado y fronteras

- Leva: lectura DXF y comprobaciones geométricas automatizadas, Release 29/29 grupos aprobados.
- Desarrollo de difusor: lectura DXF automatizada contra ecuaciones, Core Release 131/131 aprobada; se comprueban `$INSUNITS`, dos arcos, radios/ángulos/endpoints y longitudes de arco.
- Importación por una aplicación CAD independiente (LibreCAD/ODA/Fusion): no evaluada; no se detectó ni instaló un lector CAD comercial.
- Unidades, escala, orientación y coordenadas: comprobables desde el DXF parseado; las tolerancias de la prueba se indican en fuente.
- STEP, sólidos 3D, ensamblaje y fabricación: no implementados/no certificados.
- Correspondencia con el solver: leva directa comparada en el centro del evento; la exportación del difusor es un patrón conceptual, no un modelo del solver 1D con radios de curvatura finitos.
