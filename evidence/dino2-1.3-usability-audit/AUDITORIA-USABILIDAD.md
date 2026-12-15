# Auditoría de usabilidad — evaluación heurística con ejecución real

Alcance: Desktop WPF de Dino2 1.3 (`src/Dino2.Desktop`), binario portable ejecutado. Cada hallazgo remite a `MATRIZ-PROBLEMAS-USABILIDAD.csv` (U-01…U-25) y a capturas en `capturas/`. Severidades: U0 bloquea una tarea esencial; U1 confusión/errores frecuentes; U2 pasos innecesarios o aprendizaje dificultado; U3 cosmético; U4 opcional.

## 1. Evaluación heurística (Nielsen, adaptada a software de ingeniería)

| Heurística | Veredicto | Evidencia principal |
|---|---|---|
| Visibilidad del estado del sistema | **Débil** | Progreso por RPM en la barra inferior (bien), pero Simular deshabilitado sin causa junto al botón (U-04), diagnósticos a 38 columnas (U-03/U-13) y volcado interno del solver en Multi 2T (U-17). Lo bueno: resúmenes con procedencia al simular («Extrapolación de combustión: 4/4») y estado «Configuración modificada» |
| Correspondencia con el mundo real | **Débil** | Jerga permanente («borde adaptado histórico», «SCRE genérico · prior ajeno al cilindro», «Integrar editor», «Cambiar excepción numérica») y combos con identificadores internos (`Muscl`, `PrescribedWiebe`) (U-07, U-15, U-16) |
| Control y libertad del usuario | **Mixta** | Bien: Cancelar detiene y conserva datos; confirmaciones de descarte con Guardar/No guardar/Cancelar; Restaurar A. Mal: sin deshacer/rehacer de ediciones (U-24); «Nuevo proyecto» marca `*` antes de editar nada |
| Consistencia y estándares | **Débil** | 4T usa tabs laterales, 2T/Multi 2T combo «Básico/Avanzado», Multi 4T tabs; Otto duplica «Guardar como…» (U-12); barras de comando distintas por documento sin menú global (U-02, U-05) |
| Prevención de errores | **Mixta** | Bien: validación numérica inmediata (borde rojo, Simular deshabilitado), preview de costo e inadmisibles en Estudios. Mal: dominio físico (AFR rica) no se valida en el campo y solo se descubre tras simular (U-03); enums como texto libre en Herramientas (U-09) |
| Reconocer antes que recordar | **Débil** | Sin galería de ejemplos ni resumen de subsistemas activos; lo aplicado en Herramientas hay que recordarlo al volver al editor (U-10, U-18) |
| Flexibilidad y eficiencia | **Mixta** | Bien: árbol con buscador que enfoca el campo, diagramas enlazados a campos, atajos por documento. Mal: 2 clics por cambio de grupo 2T, tablas inabarcables, sin ETA general (U-05, U-13, U-17) |
| Estética y diseño minimalista | **Débil** | 21 botones 2T, ~86 controles, 11 tabs 4T, banners permanentes de 2 líneas: la pantalla de arranque ya es densa (U-02, U-06, U-07) |
| Ayudar a recuperarse de errores | **Débil** | Mensaje de formato genérico sin formato esperado (U-23); causa de dominio lejos del campo (U-03); explicación de Simular deshabilitado solo en status (U-04). Bien: Cancelar comunica «0 de 3 procesados» |
| Ayuda y documentación | **Ausente en la UI** | Sin menú/botón de ayuda; el manual vive fuera (`docs/manual-desktop.md`, portable `docs/`). Los tooltips existen (136 en código) pero el usuario debe posarse sobre cada control para descubrirlos |

## 2. Organización de la complejidad: ¿revelación progresiva?

Dino2 1.3 **ya insinúa** la separación (prefijos «Básico ·» / «Avanzado ·» en el combo 2T; pestaentas «Básico» en Multi 2T; tab «Avanzada» en 4T) pero **no la aplica**: el desplegable muestra todo junto, la pestaña «Avanzada» del 4T abre directamente un JSON, y los campos experimentales conviven con los básicos en el mismo grupo (en Combustión 2T: avance AFR junto a FMEP deshabilitados y barrido jet–masa). La propuesta no es ocultar hipótesis —toda opción seguiría accesible en dos clics— sino **diferir su lectura**: modo Básico por defecto con los parámetros de un motor convencional (≈20 controles 2T: geometría, RPM, compresión, lumbreras principales, escape principal, admisión básica, combustión Wiebe básica), y el resto bajo «Avanzado»expandible con el mismo etiquetado honesto que hoy usa la app para procedencia/dominio. Detalle en `PROPUESTA-INTERFAZ.md`.

## 3. Terminología, unidades y valores por defecto

- **Terminología:** mezcla de español de usuario («Simular», «Conservar como A»), jerga de modelo («contorno», «borde adaptado», «prior ajeno») e identificadores de código. Los banners permanentes son el mayor coste cognitivo por minuto de uso.
- **Unidades:** en los formularios principales las unidades van en el rótulo `[mm]`, `[kPa abs]`, `[N·m]` (bien) y cambian en gráficos desde Configuración (bien). Inconsistencias: coma decimal en 2T (54,5) frente a notación científica cruda en tolerancias; Transfers 1D por cara mezcla mm y m en la misma tabla (U-20); el editor JSON principal trabaja en SI sin convertir (declarado en su cabecera, pero exige conversión mental).
- **Defaults:** las plantillas 2T (124,8 cm³) y 4T (Ø80×80, 402 cm³) son sensatas y simulan limpio —es lo mejor del primer uso—. AFR 2T por defecto se muestra con 15 decimales porque proviene de un cálculo (estequiometría) sin redondeo de presentación (U-08).

## 4. Navegación y descubrimiento (síntesis de PRUEBAS-PRIMER-USO)

El usuario nuevo atraviesa tres sistemas de navegación antes de editar un campo: rail de motores (7 destinos, con Calibración/Validación mezclados entre simuladores), botones superiores de espacio de trabajo (Árbol/Esquema/Proyecto/Configuración, sin jerarquía) y el sistema propio de cada documento (tabs laterales, combo o tabs). El **Esquema técnico** —un diagrama de bloques navegable que lleva al grupo correcto— es la mejor herramienta de orientación existente y está escondida como un botón más (captura 43). El **árbol del proyecto** con buscador que enfoca el campo buscado (`ParameterQuery` + `WorkspaceProperties().Focus()`) es igualmente valioso y tampoco es protagonista. La propuesta invierte el protagonismo: Esquema + buscador visibles; el resto, secundario.

## 5. Gestión de errores (escenario G ejecutado)

| Caso provocado | Qué hizo la app | Qué debería hacer (según el encargo) |
|---|---|---|
| Texto no numérico («abc») | Borde rojo, tooltip genérico, Simular deshabilitado; datos conservados | Mensaje junto al campo con el formato esperado (coma/punto, sin miles) — U-23 |
| CR = −3 | Simular deshabilitado; el estado sigue diciendo «Simulá para actualizar la curva» | «Simular deshabilitado: Relación de compresión debe ser > 1 (actual: −3)» junto al botón — U-04 |
| AFR rica (dominio) | Curvas vacías; causa en la columna 38 de Resultados tras scroll horizontal | Aviso en Curvas con causa, parámetro y botón «Ir a AFR» — U-03 (U0) |
| Cancelar simulación | «Cálculo cancelado. 0 de 3 regímenes procesados»; pantalla útil conservada | Correcto: conservar como buena práctica |
| Fases duplicadas (Multi 4T) | Simular deshabilitado; mensaje concatenado con un fallo de autoguardado en la barra de estado | Mensaje único, en el grupo Motor, junto a los campos de fase — U-04 |

Diferenciación error numérico / configuración inválida / fuera de dominio: hoy el usuario debe inferirla leyendo textos técnicos («Fuera de dominio», «Periódico», «Pendiente de refinamiento»). La distinción existe en los datos; falta presentarla en tres lenguajes visuales estables (error de entrada / configuración no admisible / modelo fuera de dominio) sin convertirla en código de colores opaco: icono + frase + acción.

## 6. Qué observaciones son heurísticas y cuáles exigen usuarios humanos

Heurísticas automatizadas/expertas (esta auditoría): conteos de controles, UIA de estados deshabilitados, tiempos de solver declarados por la propia app, repetibilidad de la plantilla, existencia y localización de mensajes. **Requieren usuarios humanos** antes de afirmarlas: tiempo real de aprendizaje de un novato, tasa de abandono en el primer `Fuera de dominio`, legibilidad en hardware no-RDP a 100 %/150 %, y cualquier comparación de «facilidad» frente a comerciales ejecutados. El dictamen no convierte ninguna en hecho.
