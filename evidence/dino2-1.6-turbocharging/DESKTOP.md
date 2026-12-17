# Aceptación de Desktop 1.6

La prueba `--turbo-desktop` ejecuta las ventanas WPF de producción y acciona los controles de creación, sobrealimentación, simulación y resultados. Crea un L4 con compresor centrífugo y mapas sintéticos, un V8 con dos turbos por bancada y un W12 con cuatro turbos por fila. También configura y simula un 2T medio monocilíndrico a 6000 RPM a partir de la plantilla `TwoStrokeConfiguration.Example`.

| Proyecto | Configuración y comprobaciones |
|---|---|
| `l4-turbo.d4m` | Importación CSV de compresor y JSON de turbina por los mismos cargadores que usa el asistente. Punto dentro de ambos dominios, balance de eje y gráficas de los dos mapas. |
| `v8-turbo.d4m` | Dos turbocompresores por bancada. Sustitución de los parámetros del segundo turbo desde el asistente, balance y gráfica de régimen. |
| `w12-turbo.d4m` | Cuatro turbocompresores por fila y refrigeración independiente. Selección de eje, balance y gráfica de régimen. |
| `turbo-2t.d2t` | 2T medio desde el editor numérico, con traza angular y resultados de contrapresión, caudal y balance exterior. |

Cada caso guarda configuración y resultados, reabre el proyecto y exporta los datos. Las exportaciones de la red 4T incluyen los CSV de eje y componentes. El esquema de la red 4T representa los elementos activos, las bancadas y el eje que une compresor y turbina. El selector de turbo permite consultar cada balance por régimen. Los campos de mapa muestran el estado al final del ciclo y el diagnóstico evalúa la cobertura del ciclo. El 2T muestra el equilibrio medio junto a las curvas y trazas históricas del motor.

Las capturas se generan a `1366×768` y `1920×1080` para cada uno de los cuatro casos. Cuando la altura nativa está limitada por el monitor anfitrión, el ensayo organiza el árbol visual WPF de la ventana al tamaño objetivo antes de renderizar. También se comprobaron las dimensiones de los PNG. El directorio `artifacts/verification/turbo-desktop` contiene las capturas, proyectos con resultados, configuraciones reproducibles sin resultados y exportaciones. La verificación de versión comprueba `Dino2 1.6` y `1.6.0.0` desde el ejecutable compilado. [Registro de aceptación](verify-desktop-resolutions.log) · [Manifiesto de evidencia Desktop](desktop-artifacts.sha256)

La topología de un proyecto turbo existente se conserva cuando se edita un turbocompresor. El asistente ofrece importación de mapas en 4T. El editor numérico de 2T crea las variantes Roots turbo y combinada. Las configuraciones más generales de compresor y mapa 2T pueden persistirse por la API de proyectos y abrirse para simular.
