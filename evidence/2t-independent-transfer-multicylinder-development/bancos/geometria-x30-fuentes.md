# Geometría X30: evidencia y clasificación

Consulta de fuentes públicas realizada para esta verificación. Este inventario separa los datos que aparecen en documentación homologada de las hipótesis de sensibilidad.

| Estado | Dato | Fuente/observación |
|---|---|---|
| Publicado | La homologación AIDKA 2024 cuenta tres ducts transfer en cilindro y tres en cárter. | [Ficha de homologación AIDKA 2024, sección A](https://www.aidka.com.au/wp-content/uploads/2024/01/2024-AIDKA-IAME-X30-125-Engine_V1.pdf#page=3) |
| Publicado | Las ventanas de transfer principal y tercer duct se verifican a 126° ±2° y 127° ±2°. | [Ficha AIDKA 2024, sección B](https://www.aidka.com.au/wp-content/uploads/2024/01/2024-AIDKA-IAME-X30-125-Engine_V1.pdf#page=4); [reglamento técnico IAME, art. 3.5/4.5](https://eolstoragewe.blob.core.windows.net/wm-553616-cmsimages/IAMETechinical2018Regs.pdf#page=8) |
| Publicado | El desarrollo de lumbreras incluye límites de ancho de cuerda B ≤36,5 mm, C1=C2 ≤30 mm, C3 ≤28,5 mm. | [Ficha AIDKA 2024, dibujo de desarrollo del cilindro](https://www.aidka.com.au/wp-content/uploads/2024/01/2024-AIDKA-IAME-X30-125-Engine_V1.pdf#page=6) |
| Publicado | La forma y altura deben compararse con una muestra/gálibo; los dibujos de base y secciones de transfer no incluyen dimensiones internas de los conductos. | [Ficha AIDKA 2024, páginas 6–8](https://www.aidka.com.au/wp-content/uploads/2024/01/2024-AIDKA-IAME-X30-125-Engine_V1.pdf#page=6); la homologación describe la función de identificación y control dimensional, no una tabla de runner lengths. |
| Publicado, pero inconsistente | La misma ficha presenta stroke 54,40 mm junto a cilindrada 123,67 cm³; 54 × 54 mm da esa cilindrada. La ficha MSA 2014 publica 54 mm. No usé 54,40 para cambiar el proyecto. | [AIDKA 2024](https://www.aidka.com.au/wp-content/uploads/2024/01/2024-AIDKA-IAME-X30-125-Engine_V1.pdf#page=3); [homologación MSA 2014, p. 4](https://www.wrightkarts.co.uk/wp-content/uploads/2014/04/IAME-X30-Homologation-Fiche.pdf#page=4) |
| Derivado del proyecto, procedencia de medición desconocida | Las configuraciones Senior/Junior de Dino2 declaran garganta de transfer 0,0014 m²; ese valor no aparece asociado a áreas individuales en las fichas consultadas. | [Chequeo reproducible](verificar-geometria-x30.ps1) y [CSV](geometria-x30-disponible.csv). No se interpreta como medición por runner. |
| Hipotético de sensibilidad | Tres runners idénticos, fracción de área 1/3, diámetro 30 mm y longitud 80/120/200 mm, con azimuts equiespaciados. | Valores elegidos únicamente para barrer sensibilidad del modelo. No describen dimensiones X30 medidas ni derivadas de homologación. |
| Desconocido | Longitud de centro de paso, sección hidráulica de cada runner, distribución real de área, curvatura, rugosidad y temperatura/composición inicial por rama. | No se identifican valores suficientes en las fichas homologadas revisadas ni en los proyectos congelados Senior/Junior del repositorio. |

No hay mediciones propias del interior de los ductos. Los resultados sintéticos se deben presentar como análisis de sensibilidad condicionado a estas hipótesis y no como reconstrucción o validación experimental del X30.
