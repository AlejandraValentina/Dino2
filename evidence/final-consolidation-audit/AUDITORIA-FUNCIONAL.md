# Auditoría funcional

Alcance: facilidad de configuración, correspondencia diseñador↔solver,
persistencia, herramientas 1.1/1.2, comparación A/B, estudios, rendimiento,
recuperación, avisos, deuda JSON, exportaciones, documentación y
compatibilidad histórica. No se implementaron mejoras (solo una corrección
del arnés de verificación, ver `REGRESION.md`).

## Lo que funciona hoy

- **Configurar un motor:** plantilla 2T nueva con el predeterminado
  consolidado (SCRE etiquetado, Hohenberg zonal, fricción Blair), previews
  y avisos de procedencia/dominio en CLI y Desktop; proyectos históricos se
  abren sin reinterpretación (campos ausentes = comportamiento histórico;
  sello SHA-256 del archivo verificado al cargar).
- **Diseñador↔solver:** el transfer/escape principal y el escape generado
  se aplican al proyecto abierto preservando el resto (verificado en la
  prueba Desktop); el perfil de anchura viaja como `WidthProfile`.
- **Persistencia:** proyectos, resultados, estudios versionados y
  checkpoints/restart EVO con round-trip en la suite 2T/Desktop; las
  geometrías completas (lumbreras, mapas, segmentos de escape) se guardan
  en el JSON del proyecto con su sello.
- **Áreas-tiempo y escapes (1.1):** utilizables sin ejecutar el solver,
  con gráficos, comparación A/B interna y exportaciones.
- **Admisión y combustión (1.2):** pestaña «Admisión y combustión» con
  selector de sistema y editores de pistón/disco/láminas/combustión.
- **Comparación A/B y estudios:** variantes con diferencias y avisos de
  incompatibilidad de revisión; estudios con restricciones, ranking y
  recuperación (suites Desktop/Study verdes).
- **Recuperación:** borrador de proyecto y reanudación EVO con estado por
  punto (la prueba 1.0 agota presupuesto, guarda, reabre y reanuda).
- **Avisos científicos:** procedencia (SCRE prior, Cd estimado,
  combustión histórica/turbulenta experimental), dominio Cda con fracción
  fuera de casco y plateau, pie con el dictamen de la etapa 3.
- **Rendimiento:** un punto 2T a 24 celdas/runner ≈110 s en el caso de
  referencia de la etapa 1; la matriz de aceptación 1.2 (6 casos a
  5 000 rpm) tardó ~1 min en total. Sin benchmarks equivalentes frente a
  productos comerciales (ver `COMPARACION-COMERCIAL.md`).
- **Documentación:** manuales 1.0, manual de herramientas 1.1, notas de
  versión y limitaciones científicas dentro del portable; carpeta de
  evidencia por etapa en el repositorio.

## Deuda y huecos funcionales (sin implementar)

- **Sigue requiriendo JSON/CLI:** mapas Cd/Cda e importación de perfiles
  tabulares/CFD (CLI), bocas radiales y de entrada, secciones interiores
  de conducto, transferencia por runners con caras/mapas finos más allá
  del editor de caras existente, y perfiles Blair personalizados finos.
  El editor científico SI los cubre, pero no hay asistente gráfico de
  importación de mapas.
- **Lumbreras auxiliares/boost:** se diseñan y se dibujan, pero el solver
  no las simula como puertos independientes (1.2 no cambió esto).
- **Perfil variable en el lienzo:** el desarrollo dibuja el rectángulo
  equivalente; el contorno variable se integra pero no se dibuja.
- **Multicilíndrico V:** sin representación mecánica de la V (proxy
  gaseoso); las fases se configuran, no se derivan de la geometría de
  bancadas/pines.
- **Sin CAD ni importadores de geometría** (DXF de salida sí, de entrada no).
- **Sin optimización automática**: los estudios son paramétricos/manual­es
  con ranking, sin optimizador integrado.
- El arnés `smoke-publish.ps1` esperaba un texto de estado antiguo
  («Proyecto recuperado» frente a «Proyecto 4T recuperado»): corregido en
  esta consolidación por bloquear la verificación del portable (P2 en la matriz).
