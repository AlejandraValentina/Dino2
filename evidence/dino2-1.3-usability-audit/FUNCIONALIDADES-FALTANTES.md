# Funcionalidades faltantes — solo las justificadas por el trabajo real observado

Criterio: una función se propone únicamente si un escenario ejecutado se detuvo, se enredó o exigió un rodeo por su ausencia. «Existe en otro programa» no basta (ver COMPARACION-COMERCIAL-UX.md).

## 1. Imprescindibles para el trabajo cotidiano (faltan hoy)

| Funcionalidad | Evidencia en ejecución | Justificación práctica |
|---|---|---|
| **Asistente/plantillas visibles al crear** | Arranque directo en 4T MUSCL; «Nuevo proyecto» carga una plantilla sin procedencia ni guía de qué tocar primero (U-01/U-18) | El primer modelo de un usuario debería construirse eligiendo tipo de motor y plantilla rotulada, con campos pre-rellenados editables y explicación de 1 línea por bloque |
| **Galería de ejemplos en la UI** | 14 ejemplos en el portable invisibles; Abrir aterriza en una carpeta de desarrollo (U-18) | Aprender por imitación ejecutable es el camino natural en este dominio; hoy exige conocer rutas del sistema de archivos |
| **Resumen del estado «activo» del motor** | Aux/boost/PV aplicados en Herramientas no se ven en el editor principal; Blair solo consta en JSON (U-10) | Sin saber qué está activo no se puede interpretar una curva: debe haber una franja permanente (admisión · barrido · escapes · Cd) con acceso a su editor |
| **Verificación previa a simular (equivalente STA/eventos)** | El primer diagnóstico real llega tras simular y exige leer la columna 38 (U-03) | Áreas-tiempo por lumbrera, eventos vs PMS/PMI, compresiones y suma del escape ya se calculan en el Core/Herramientas: falta presentarlos como portero de 10 segundos con saltos al campo |
| **Buscador de parámetros siempre visible** | Existe (`ParameterQuery`) pero vive dentro del panel Árbol, inicialmente oculto/no protagonista (U-05) | Con ~86 controles 2T y 53 en 4T, buscar «boom» por nombre es la vía rápida real; debe estar en la barra del documento |
| **Validación explicada junto a Simular** | Botón deshabilitado sin causa visible en CR/fases/formato (U-04) | Una frase + foco al campo convierte un callejón en un paso de 5 segundos |

## 2. Útiles y baratas (hacer junto a las anteriores)

- **Deshacer/rehacer de edición** del documento (hoy solo existe «Restaurar A» de la referencia): el coste de un error de tipeo en 86 campos es alto y la salida actual es reescribir. Complejidad media; prioridad P3 por no bloquear escenarios (U-24).
- **Historial de cambios visible** (qué campo cambió y cuándo) en Proyecto y variantes: apoya la comparación A/B honesta («¿qué toqué?»). La infraestructura de variantes ya guarda estado; falta la vista.
- **Estimación de costo antes de Simular**: Estudios ya previsualiza combinaciones (patrón a extender); el botón Simular podría mostrar «3 RPM ≈ 25–45 s según la última medición de esta sesión» usando las mediciones que la propia app declara (24,95 s, 29.916 ms…). Sin ETA inventada: solo histórico de sesión, etiquetado como tal.
- **Comparación simultánea de más de dos variantes en Curvas**: hoy A/B + Actual; el estudio ya ordena candidatos. Extender la leyenda con nombres de variante resuelve la ambigüedad A/B (U-14) sin crear otro sistema.
- **Ayuda en la app**: menú Ayuda con el manual local del portable, atajos y «qué es este campo» enlazado al diagrama correspondiente (el patrón ya existe en GeometryReference).

## 3. Consideradas y rechazadas por ahora (con motivo)

- **Optimizador automático:** los Estudios con preview, candidatos y verificación de malla cubren el trabajo observado; un optimizador exigiría gobierno de objetivo/restricciones que hoy no tiene UI. Volver cuando el resumen de dominio (U-03) exista.
- **Biblioteca de componentes / canvas gráfico tipo GT/WAVE:** Dino2 es un simulador de motor, no un ensamblador 1D generalista; el Esquema técnico navegable ya cumple la función de mapa sin el coste de un lienzo nuevo.
- **Importación de geometrías CAD:** fuera del alcance de un Desktop sin solver nuevo; la importación relevante y inmediata es la de **mapas** (Cd/alzada), que ya existe por botones, y la de **curvas medidas** para superposición (propuesta de COMPARACION, prioridad P2).
- **Informes automáticos:** «Informe HTML…» ya existe en Proyecto y variantes (44); el hueco no es generarlo sino descubrirlo — se resuelve con la reorganización, no con otra función.
- **Gestión de múltiples proyectos abiertos en pestañas del documento:** la shell ya conserva estado por documento; el problema observado no es de apertura sino de variantes (U-16).

## 4. Lo que no falta (no duplicar)

Abrir/Guardar/Guardar como por documento, exportaciones CSV/PNG por gráfico y tabla, A/B con verificación de malla, estudios con candidatos, mapas Cd con procedencia y covarianza, calibración con perfiles e identificabilidad, validación experimental con DOI y estado NOT VALIDATED explícito, y recuperación tras cancelación. Son superficie suficiente; el déficit es de presentación y descubrimiento, no de capacidad.
