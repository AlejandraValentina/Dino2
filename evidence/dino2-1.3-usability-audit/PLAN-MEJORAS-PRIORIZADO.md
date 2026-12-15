# Plan de mejoras priorizado — solo Desktop, sin tocar el solver

Ordenado por impacto/esfuerzo sobre lo ejecutado en esta auditoría. **Todos los ítems son Desktop** (`src/Dino2.Desktop`): ninguno requiere modificar `Dino2.Core` ni el solver; donde se reutilizan cálculos existentes (STA, eventos, preview de costo) se indica. No se implementa nada en esta auditoría.

## Nivel 0 — Correcciones imprescindibles (hacer antes de cualquier otra cosa)

| # | Cambio | Hallazgo | Esfuerzo | Impacto |
|---|---|---|---|---|
| 0.1 | Frase de validación junto a Simular (causa + «Ir al campo») y actualización del Status al deshabilitarse el botón. Aplica a formato, rangos y reglas entre campos (CR, fases, dominios simples) | U-04 | Bajo | Alto |
| 0.2 | Aviso en la pestaña Curvas cuando existan puntos fuera de dominio/no periódicos: conteo, causa dominante en lenguaje llano y botón «Ir al parámetro» (p. ej. AFR). Distinguir visualmente fuera-de-dominio de sin-datos | U-03 (U0) | Bajo–Medio | Muy alto |
| 0.3 | Formateo numérico de presentación en entrada/salida (tablas 3–4 cifras; AFR y tolerancias sin colas flotantes) | U-08 | Bajo | Medio-alto |
| 0.4 | Quitar el «Guardar como…» duplicado en Otto; pie de versión dinámico (hoy «Dino2 1.2»); iconos distintos para Calibración/Validación | U-12, U-21 | Muy bajo | Bajo (confianza) |

## Nivel 1 — Mejoras rápidas de alto impacto

| # | Cambio | Hallazgo | Esfuerzo |
|---|---|---|---|
| 1.1 | Pantalla inicial con elección de motor y plantillas de `examples/` rotuladas + Abrir proyecto/ejemplo; Calibración/Validación fuera del rail diario | U-01, U-18 | Medio |
| 1.2 | Menú global mínimo (Archivo con Abrir/Guardar, Editar, Ver, Ayuda con manual local) sin retirar las barras por documento; buscador de parámetros en la barra del documento | U-02, U-05 | Medio |
| 1.3 | Interruptor Básico/Avanzado persistente en 2T/Multi 2T y 4T (mismos campos, otra visibilidad por defecto; chips «+N avanzados») | U-06 | Medio |
| 1.4 | Franja fija de resumen (cilindrada/compresiones) y de subsistemas «activos» con salto al editor, en 2T y 4T | U-10, U-11 | Bajo–Medio |
| 1.5 | Banners de modelo a una línea colapsable («Ver detalle»); revisar los textos más crípticos con lenguaje de usuario | U-07 | Bajo |
| 1.6 | Etiquetas humanas en combos hoy crudos (`Muscl`, `PrescribedWiebe`, «Cambio potencia pct») y anuncio de fases auto-aplicadas en multicilíndricos | U-15 | Bajo |

## Nivel 2 — Reorganización de flujos de trabajo

| # | Cambio | Hallazgo | Esfuerzo |
|---|---|---|---|
| 2.1 | Panel «Verificar» previo a Simular (STA/eventos/compresiones/escape/dominio) reutilizando cálculos de Herramientas/MainWindow; cada fila salta a su campo | U-03, U-09 | Medio–Alto |
| 2.2 | Herramientas como panel lateral de diseño del editor 2T (no modal): en particular «Escape avanzado» integrado en el editor y enums con combos; layout adaptativo y ejes en Áreas-tiempo | U-09, U-10 | Medio–Alto |
| 2.3 | Resultados en dos niveles (8 columnas + detalle) con Diagnóstico siempre visible en la fila elegida; curvas con color por magnitud y leyendas con nombre de variante | U-13, U-14 | Medio |
| 2.4 | Unificar lenguaje de variantes A/B ↔ workspace: renombrar «Integrar editor» y compañía, con puente visible desde A/B; historial de cambios por variante | U-16 | Medio |
| 2.5 | Progreso de simulación limpio (barra por RPM, alto nivel) con el detalle técnico tras «Ver detalle»; ETA solo desde mediciones de la sesión, etiquetadas | U-17, U-22 | Medio |
| 2.6 | Opciones científicas: formulario para lo frecuente (contornos, política Cd, barrido) sincronizado con la vista JSON avanzada | U-25 | Medio–Alto |

## Nivel 3 — Mejoras avanzadas opcionales

| # | Cambio | Hallazgo | Esfuerzo |
|---|---|---|---|
| 3.1 | Deshacer/rehacer de edición del documento y buscador con foco ya existente promovido a global | U-24 | Medio–Alto |
| 3.2 | Superposición de curvas medidas (CSV de banco) con procedencia guardada como dato — patrón público de Post2T/WAVE (ver COMPARACION) | — | Medio |
| 3.3 | Comparación «Power Range» por banda de RPM entre variantes (patrón público EngMod) sobre A/B y candidatos existentes | — | Medio |
| 3.4 | Estimación de tiempo de simulación desde histórico de sesión en el botón Simular | U-22 | Bajo–Medio |

## Conjunto mínimo (la «versión considerablemente mejor»)

Si solo se hicieran **0.1 + 0.2 + 0.3 + 1.1 + 1.3 + 1.4**, el primer uso pasaría de «aterrrizar en MUSCL sin mapa» a «elegir plantilla, editar lo básico con resumen visible, verificar dominio antes de simular y entender un fallo en la propia Curva». Todo ello sin tocar una línea del solver y reutilizando plantillas, validación y cálculos que ya existen.

## Riesgos a vigilar al implementar

- No convertir Básico en «ocultar física»: cada parámetro diferido debe seguir contando en el chip y ser alcanzable en ≤2 acciones.
- No redondear valores guardados al formatear (solo presentación).
- Mantener los nombres accesibles UIA (`AutomationProperties`) en cada control nuevo: la cobertura actual (124 usos) es un activo para pruebas y lectores de pantalla.
- Verificar en hardware real a 100 %/125 %/150 % los paneles de 430 px de Herramientas antes de dar por cerrado U-09.
