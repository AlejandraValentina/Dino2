# Exportación CAD

## Levas

La herramienta exporta CSV de alzada de válvula y DXF 2D de la envolvente de contacto de leva, con unidades declaradas en milímetros. Antes de transferirlo, valide radio base, perfil, orientación y continuidad en su CAD. El follower roller produce la envolvente correspondiente; balancín se rechaza cuando falta geometría de pivote/ejes.

## Escape

El DXF de difusor es un desarrollo plano de tronco de cono con arcos exactos y líneas radiales. Verifique Ø, longitud axial/generatriz y tolerancias de fabricación por separado.

No hay STEP/sólidos 3D ni ensamblajes. Un DXF correcto no es certificación de resistencia, fatiga, temperatura o aptitud de fabricación. La evidencia de lectura independiente está en `evidence/dino2-3.0/AUDITORIA-CAD.md`.
