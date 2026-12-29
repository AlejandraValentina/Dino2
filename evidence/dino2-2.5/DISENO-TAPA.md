# Diseño conceptual de tapa 4T

El análisis usa la geometría de cilindro vigente y datos editables por válvula: número, diámetro, asiento, garganta, alzada, ángulo e inclinación. Produce cilindrada, volumen de holgura/CR, áreas de asiento/cortina/garganta y área-tiempo geométrica integrada con una leva seleccionada. Si no se entrega una leva, área-tiempo queda ausente (no se rellena con un supuesto).

El fixture monocilíndrico genérico de 54 × 54.5 mm produce `124.817 cm³` y CR `10.5`. Es un ejemplo editable, no una especificación Honda/X30 ni de otro fabricante. El panel deriva diámetros de asiento/garganta de la válvula como valores conceptuales y conserva esa procedencia en `FourStrokeHeadDesign.Provenance`.

No se calcula caudal real sin mapa Cd aplicable; el solver sí puede usar los mapas por válvula y dirección que ya están en el proyecto. No se resuelven puentes 3D, fundición, agua, deformación térmica, pistón-válvula ni tolerancias. La distancia de puente es una proyección 2D y no certifica pared o resistencia. Velocidad de garganta con flujo no está disponible si falta un caudal convergido/área y temperatura del punto correspondiente.

Pruebas verifican cilindrada/CR, presencia de áreas, área-tiempo sólo con leva e inversa con RPM, y round-trip de configuración. Pendiente: editor guiado detallado para cámara/puertos/ángulos, representación 3D y análisis de interferencia con geometría completa.
