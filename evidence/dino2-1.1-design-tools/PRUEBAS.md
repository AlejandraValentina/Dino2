# Pruebas — herramientas de diseño 1.1

## Core (`tests/Dino2.Tests` — «DesignTools …», suite completa 48/48)

| Grupo | Qué verifica |
|---|---|
| kinematics | PMS/PMI exactos, fórmula a 90°, simetría apertura/cierre (360°), área nula en PMS y positiva a 90° |
| areas | Cap por garganta (1200 mm² < 1254 mm² rectangular), anchura desarrollada > cuerda, solape detectado y ausencia de falso positivo, blowdown >0, CR atrapada entre 5 y CR geométrica |
| area-time | Escalado exacto 1/N entre 12 000 y 15 000 rpm (error <1e-9), convergencia al refinar paso 1°→0,0625° (<1 %), específica en orden de magnitud de la regresión de Blair (Ec. 6.1.12), blowdown interior, área efectiva `null` sin Cd conocido, caso analítico `A·60/N` |
| expansion | Longitudes por tiempos de onda (vértice 749 mm a los datos de prueba), resonancia = objetivo por construcción, volumen por troncos recomputado, conversión a `ExpansionChamber` con segmentos, desarrollo de cono verificado por arcos (`R·θ=πD`), SVG/DXF generados |
| persistence | Round-trip JSON de `PortDesign`, SVG/CSV con las lumbreras, aviso de pérdida del radio de esquina al convertir (nunca silencioso) |

## Desktop (`tests/Dino2.Desktop.Tests --design-tools-1.1 <salida>`)

Prueba real de interfaz sobre la ventana construida: se abre el Shell, se
selecciona el documento 2T, se abre «Herramientas de diseño», se recorren las
tres pestañas (capturas en `capturas/`), se pulsa **Aplicar escape principal**
y se comprueba que la configuración 2T abierta recibe la lumbrera
(ancho 46 mm). Salida: `PASS design-tools smoke (3 capturas + aplicación al proyecto)`.

Nota de aceptación visual (capturas): el desarrollo muestra las cinco
ventanas de la demostración V4 con la línea del pistón a 180°; áreas-tiempo
muestra la curva de área y la acumulada del escape principal a 12 000 rpm
(área-tiempo 0,022 cm²·s, específica 0,018 s/m); escapes muestra el perfil
longitudinal generado (total 996 mm, vértice 749 mm, volumen 2927 cc,
resonancia ≈13 000 rpm por construcción del método).

## Regresión

- Compilación Release de `Dino2.slnx`: 0 advertencias, 0 errores.
- `Dino2.Tests`: 48/48 grupos (43 previos + 5 nuevos de diseño).
- Sin cambios en las ecuaciones del solver: el diff de `src/Dino2.Core` se
  limita a archivos nuevos en `DesignTools/`; en Desktop, la ventana nueva,
  el botón de navegación y el pie «Dino2 1.1».

## Ejemplo reproducible

`ejemplos/generar_ejemplo.py` → `ejemplos/v4-demostracion-1.1.json`
(proyecto 2T con la geometría de las herramientas sobre la plantilla 1.0;
longitudes de escape idénticas a las de la ventana: difusor 134 mm,
cámara 468 mm, contracono 134 mm). No se ejecutó como simulación en esta
entrega: es un ejemplo de configuración para abrir y simular en Dino2 1.1.
