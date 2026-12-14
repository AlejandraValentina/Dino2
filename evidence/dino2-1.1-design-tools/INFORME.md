# Dino2 1.1 — Herramientas especializadas de ingeniería 2T

Rama `feature/dino2-1.1-design-tools` desde `16c9b83` (Dino2 1.0 cerrado).
Sin tocar las ecuaciones del solver ni el proyecto V4 de la etapa 5.

## Entregado

Las tres herramientas se integran en Desktop tras el botón **«Herramientas de
diseño»** del panel lateral, en una ventana con tres pestañas:

1. **Lumbreras** — desarrollo plano de la camisa con las cinco clases de
   ventana (escape principal/auxiliar, transfers principal/secundario,
   boost, admisión por pistón como geometría), edición numérica sincronizada
   con el lienzo, línea del pistón por deslizador angular, cotas derivadas
   en vivo (apertura/cierre/duración, área máxima limitada por garganta,
   blowdown, CR atrapada, anchura desarrollada vs cuerda, separaciones),
   detección de solapes con aviso, exportación SVG/PNG/CSV y aplicación del
   escape/transfer principal al proyecto 2T abierto avisando de lo no
   representable (radio de esquina, auxiliares, boost, admisión por pistón).
2. **Áreas-tiempo** — cinemática exacta y geometrías del diseñador (o de
   cualquier `PistonPort`): área geométrica y limitada por garganta frente
   al ángulo, acumulada, área-tiempo y específica a dos regímenes sin
   ejecutar el solver; área efectiva solo con Cd escalar conocido.
3. **Cámaras de expansión** — generador por tiempos de onda (Blair caps. 2/6):
   colector, difusor (segmentable), cámara, contracono y stinger con
   volumen, longitudes, ángulos y resonancia estimada; perfil longitudinal
   acotado en pantalla, comparación A/B, aplicación directa a
   `ExpansionChamber` con segmentos, exportación CSV y desarrollo plano de
   conos en SVG/DXF verificado por arcos.

Capturas de las tres pestañas en `capturas/` (prueba Desktop real, no
simulada). Ejemplo reproducible en `ejemplos/` (geometría V4 54×54,5×110
con las lumbreras y el escape de las herramientas).

## Decisiones y límites (ver LIMITACIONES.md)

- Un solo método de escape (tiempos de onda, ecuaciones mostradas en
  `FUNDAMENTOS-MATEMATICOS.md`): no se incorporó un segundo método por no
  poder verificarse completo contra una referencia local, según el encargo.
- La admisión por pistón se diseña como geometría; su simulación no forma
  parte de 1.1 (queda para 1.2 si se decide).
- Nada de lo generado se presenta como escape óptimo ni lumbrera validada:
  son herramientas de prediseño comparativo, coherentes con el dictamen
  científico de Dino2 1.0.

## Portable

`artifacts/dino2-1.1/distribucion/Dino2-1.1-win-x64.zip` (68 461 864 bytes,
427 hashes internos verificados, SHA-256 externo
`B6E262FD8AEC808457660070BB71BFDCD9F88F6A3362F46134466F57C870F011`;
detalle en `VERIFICACION-PORTABLE.md`).

Documentos: `FUNDAMENTOS-MATEMATICOS.md` · `MANUAL-HERRAMIENTAS.md` ·
`PRUEBAS.md` · `LIMITACIONES.md` · `DICTAMEN.md`.
