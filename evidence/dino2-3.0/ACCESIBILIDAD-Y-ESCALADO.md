# Accesibilidad y escalado

## Evidencia disponible

Las verificaciones Desktop anteriores ejecutan flujos 4T/2T y pantallas multicilindro/calibración, guardan capturas PNG y registran el tamaño físico/DPI que el auditor observa. El nuevo smoke de Design Tools comprueba que una entrada numérica inválida se comunica en la pestaña activa. El verificador final copia capturas a `capturas/` y registra ruta, resolución, DPI y hash en la tabla inferior.

| Resolución | Escalado | Flujo/ventana | Resultado | Evidencia |
|---|---:|---|---|---|
| 1240×780, ventana Design Tools | captura WPF ≈96 DPI | Cámaras de expansión, áreas-tiempo, admisión y escape avanzado | Smoke Desktop pasó; tamaño y DPI son de la captura de ventana, no de la pantalla física | `capturas/design-tools-*.png`; SHA-256 por registrar |
| 1366×768 | prueba de layout | Desktop turbo 4T/2T y variantes | Aceptación de controles/área de diseño pasó en Release; validación de ventana mediante script de auditoría | `REGRESION.stdout.log`, `capturas/turbo-*-1366x768.png` |
| 1920×1080 | prueba de layout | Desktop turbo 4T y V8 | Aceptación de controles/área de diseño pasó en Release; captura 1920 documentada | `REGRESION.stdout.log`, `capturas/turbo-*-1920x1080.png` |
| 1440×850 / 1040×660 | bitmap WPF 96/144 DPI | Shell y editor | La suite Desktop ejecuta vistas a ambas escalas virtuales; no cambia el DPI global de Windows | `REGRESION.stdout.log`, capturas de smoke Desktop |
| 2560×1440 | 100% | No disponible en sesión | No evaluado | — |
| 125%, 200% | — | No se alteró la configuración global del escritorio | No evaluado | — |

## Capturas retenidas

Las imágenes se capturaron desde WPF/UI real o sus ventanas de aceptación y se conservaron en el repositorio. Hash SHA-256 del PNG:

| Archivo | Píxeles | DPI PNG | SHA-256 |
|---|---:|---:|---|
| `capturas/design-tools-admision.png` | 1240×780 | 95.99 | `5411B4BDBA120F0F92904B4DE5F72E17FC73723FF01354955E7D9AA274ED517F` |
| `capturas/design-tools-areas-tiempo.png` | 1240×780 | 95.99 | `524E74463EA8E38B6A6B4E8BAE64074CA2664DA78E61FCBC034214E26D190232` |
| `capturas/design-tools-avanzado.png` | 1240×780 | 95.99 | `15EB900574A2BC6A635916A66C7F3E3A70886863048D3FDAD09F3D874231BBBB` |
| `capturas/design-tools-escape.png` | 1240×780 | 95.99 | `9A07EBD40EE2277A70BE7FE3FEA30C21634F5F460C4460C86039445FCA0B3959` |
| `capturas/turbo-2t-1366x768.png` | 1366×768 | 95.99 | `17A7926DB26FEE9ABB930108A9EE0FBF15DC81AC1EEB8D3C56356AB76491E3C2` |
| `capturas/turbo-l4-1366x768.png` | 1366×768 | 95.99 | `F789DB991BF05142B254FE2944E0184F5DDAF1264B237A373D00B6ACA7FF88E6` |
| `capturas/turbo-l4-1920x1080.png` | 1920×1080 | 95.99 | `315D3C1A2F54F8BDF0D293A18B77EA14157D8EE66E936ACD8EA33FAD7B24CBF2` |
| `capturas/turbo-v8-1920x1080.png` | 1920×1080 | 95.99 | `7FFB3E20B5E55F4D83FBDAB8D54814641EE95B190163DBCE1E1B01936708AD7D` |
| `capturas/turbo-w12-1920x1080.png` | 1920×1080 | 95.99 | `35F8A727DC3B7AD97F2450299F5B0987C2881FC6B22BFA2B4EA2A6986C745528` |

## Teclado/lectores

La regresión comprueba algunos comandos con foco y propiedades de automatización, no un barrido integral de tab order, contraste o lector de pantalla. No se afirma compatibilidad WCAG ni soporte completo de Narrator. El inventario `Dino2.Desktop.Tests` conserva los controles y comandos cubiertos.

## Correcciones

La auditoría no encontró aún una superposición reproducida en las vistas examinadas. Se corrigió la información de error para entradas inválidas de Design Tools. Las pruebas de bitmap a 144 DPI representan escala de renderizado, no un cambio verificado de escala del monitor. Clipping/foco de 2560×1440, 125/200% y lectores de pantalla se mantienen sin evaluar.
