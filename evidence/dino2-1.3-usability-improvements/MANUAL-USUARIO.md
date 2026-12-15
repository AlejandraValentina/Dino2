# Manual de usuario — Dino2 1.3.1 (revisión de interfaz)

Guía breve del flujo de trabajo en la versión 1.3.1. El manual completo del portable sigue en `docs/manual-desktop.md` (menú **Ayuda → Manual local**).

## 1. Empezar

Al abrir Dino2 aparece la **pantalla de inicio**: elegí un motor (2T, 4T, multicilíndricos, Otto), abrí un proyecto reciente o empezá desde una **plantilla** (copia editable: guardar nunca sobrescribe el ejemplo). Si preferís saltar esta pantalla, marcá «Abrir directamente el último motor utilizado». Calibración y Validación están bajo **Herramientas de investigación**, no entre los motores diarios.

La barra superior del motor activo siempre muestra un **resumen** (cilindrada, compresiones, admisión, barrido, escape y subsistemas activos como auxiliares/boost/powervalve). El botón **Verificar…** de esa barra abre las comprobaciones previas.

## 2. Modos Básico y Avanzado

Por defecto se abre en **Modo Básico**: geometría, régimen, compresión, admisión, distribución, escape, combustión y parámetros principales. Lo avanzado (resolución numérica fina, paredes, lámina modal, mapas Cd detallados, modelos experimentales, JSON de opciones) queda plegado sin cambiar ningún valor. Para ver todo: menú **Editar → Modo Avanzado** (queda guardado). Si un error o la verificación te lleva a un campo avanzado, Dino2 activa el modo solo y te lleva allí. El buscador del árbol (menú Editar → Buscar parámetro) localiza cualquier campo por nombre.

## 3. Configurar un motor (2T sencillo)

1. Elegí **Motor 2T** (o la plantilla «2T monocilíndrico · 125 cc»): ya viene con Ø54×54,5 mm, lista para ajustar.
2. Ajustá diámetro, carrera, biela y RPM en «Motor y regímenes»; la cilindrada y las compresiones se ven siempre arriba del panel y en la barra de resumen.
3. En **Lumbreras y transfers** y **Escape de expansión** se definen techo/altura/ancho y el escape afinado; en **Combustión y pérdidas**, avance y AFR. Las ayudas junto a cada campo explican unidad e influencia.
4. Pulsá **Verificar…**: debe decir Correcta en geometría/distribución/escape o llevarte al campo si algo bloquea. Ojo: el dominio de la mezcla rica solo se conoce al simular (así se indica).
5. **Simular**. Si un punto queda fuera de dominio, el aviso aparece en la propia pestaña Curvas con la causa y botones a Resultados y al campo responsable.

## 4. Competición y herramientas de diseño

Los escapes auxiliares, boost ports y la powervalve se aplican desde **Herramientas de diseño** (botón del rail; pestaña «Escape avanzado 1.3»), igual que el diseñador de lumbreras, la calculadora de áreas-tiempo (ahora con ejes), las cámaras de expansión y los editores de admisión (láminas/disco/pistón). Lo aplicado se refleja en la barra de resumen del motor. El detalle de los modelos (qué es predeterminado, alternativo, experimental o está bloqueado) se explica en **Ayuda**.

## 5. Comparar y estudiar

**Conservar como A** fija la referencia; editá y simulá B; la pestaña **A/B** muestra diferencias en kW, N·m y %. El **Verificar** marca también si el contraste de malla es aplicable y por qué no cuando no lo es. En **Estudios**, cada eje lleva rótulos Inicio/Fin/Paso y el botón de preview indica variantes y combinaciones antes de ejecutar; durante el cálculo se puede cancelar sin perder el trabajo.

## 6. Errores frecuentes

- **«No se puede simular: …»** junto al botón Simular: pulsá el aviso para ir al campo; el texto dice la regla incumplida.
- **Curvas vacías con aviso amarillo en Curvas:** hay puntos fuera de dominio o no convergidos; el aviso cuenta cuántos y de qué tipo, y enlaza al campo cuando la causa es identificable (mezcla rica → AFR).
- **Campos en gris:** el tooltip explica el motivo (mapa Cd importado, modelo de fricción activo, conductos 1D).
- **Cancelar** detiene el cálculo y conserva lo anterior; el estado lo dice en una línea.

## 7. Unidades y precisión

Las unidades de entrada van junto a cada campo; las de los gráficos se cambian en **Configuración** (kW/HP, bar/kPa/psi, K/°C, N·m/lbf·ft). La vista redondea tablas a cifras de lectura, pero los valores guardados en los proyectos conservan su precisión completa.
