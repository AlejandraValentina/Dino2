# Matriz funcional

Estados: **Completa** = flujo implementado; **Parcial** = alcance limitado declarado; **Experimental** = hipótesis/modelo opt-in; **No disponible** = no expuesto. Verificación numérica no equivale a validación experimental.

| Área | Funcionalidad | Estado producto | Verificación numérica / evidencia | Experimental independiente |
|---|---|---|---|---|
| Motores | 2T mono, aspirado | Completa por configuraciones admitidas | Core/TwoStroke, ejemplos `2t-125cc`; dominio por etapas 10–16 | Parcial, bancos documentados |
| Motores | 2T mono sobrealimentado | Completa con componentes representados | suites supercharging/turbo-2t y mapas/condiciones | No general |
| Motores | 2T multicilindro en línea | Completa | `Dino2.Multicylinder.Tests`, etapa 10, archivos inline2/3/4 | Parcial |
| Motores | 2T V/W/bóxer | Parcial por plantilla/red y orden/fase admitidos | pruebas de red física / generalized | No general |
| Motores | 4T mono, aspirado | Completa | `Dino2.FourStroke.Tests`, CLI, Otto aparte | No general |
| Motores | 4T mono sobrealimentado | Completa dentro de contratos | FourStroke supercharging y Stage16 | Sintética/parcial |
| Motores | 4T multicilindro línea/V/W/bóxer | Parcial: templates y geometrías específicas tienen restricciones explícitas | suites multicilindro, turbo-network, physical matrix | No general |
| Física | Otto ideal de referencia | Completa como referencia ideal | smoke y comparación de trabajo/eficiencia ideal | No aplica a motor real |
| Física | Combustión Wiebe/termoquímica/equilibrio | Completa en los contratos existentes | Reactivo, conservación y límites | Bancos puntuales |
| Física | Entrainment dos zonas / detonación | Experimental u opt-in; diagnóstico de knock | regresión 1.7 y pruebas focales | Parcial; sin garantía de seguridad de motor |
| Física | Especies, calor, transporte | Parcial/implementado por modelo | suite Reactiva, contrapesos y sensibilidades | Parcial |
| Física | Barrido Blair / desplazamiento perfecto / Benson–Brandham | Parcial con parámetros/dominio declarados | evidencia 2.3–2.4 y regresión 2T | Validación no general |
| Física | Galindo | Experimental/parcial: implementación opt-in según el contrato existente | pruebas/evidencia del modelo en `evidence/` | No validación general |
| Física | Conductos 1D, MUSCL, contornos | Completa en casos contratados; restricciones de admisión/flujo explícitas | 2T/4T tests de conservación, MUSCL y límites | No universal |
| Física | Admisión, escape, fricción, transferencia térmica | Completa/parcial según modelo y calibración disponible | suites mono y multicilindro, Stage16 | No general |
| Física | Turbocompresores, compresor/shaft/network | Completa por mapas/redes soportados; dominio combinado restringido | mapped/grouped/network, sensibilidad L4/V8 | No general |
| Diseño | Lumbreras, áreas-tiempo, válvula de potencia | Completa para geometría representada | Design Tools + Core/Desktop tests | Parámetros conceptuales |
| Diseño | Cámara de expansión 1D y patrón de cono | Parcial conceptual; el patrón CAD se audita por separado | geometría/volumen/onda y prueba DXF 3.0 | Sin ensayo de fabricación |
| Diseño | Levas y análisis cinemático | Completa para leyes soportadas | FourStroke tests y perfil aplicado al solver | No califica fatiga/dinámica completa |
| Diseño | Dinámica preliminar de válvula | Parcial / estimación simplificada | objetivos 4T y restricciones | No validada experimentalmente |
| Diseño | Tapa conceptual | Parcial: datos geométricos/cálculo definido en alcance 2.5 | pruebas focales existentes | No certifica resistencia/temperatura |
| Diseño | DXF | Parcial: leva 2D y desarrollo difusor | lector independiente, unidades mm y geometría analítica; Core Release 131/131 y Stage16 PASS | Sin importación Fusion/STEP |
| Optimización | Pareto 2T | Completa como búsqueda/recomendación computacional dentro de parámetros expuestos | Tests Pareto deterministas, checkpoint y A/B | Ganancias simuladas, no experimentales |
| Optimización | 4T multiparámetro | Completa como búsqueda con solver/revalidación | studies/FourStroke, ×1/×2/×4 y persistencia | Óptimo global no garantizado |
| Optimización | Sensibilidad, límites, restricciones | Completa donde el parámetro tiene binding al solver; parcial para herramientas sin ecuación | pruebas de bindings, clasificación de inválidos | Sensibilidad condicional al modelo |
| Optimización | Checkpoint, cancelar/reanudar, A/B | Implementados; el proyecto base no se aplica sin decisión del usuario | suites de persistencia/continuación | No aplica |
| UX | Wizard, editor, proyectos y variantes | Implementados en flujos soportados | Wizard smoke, Desktop tests | — |
| UX | Gráficas, diagnóstico, calibración, exportación | Implementados con alcances separados por modelo | Desktop/CLI/Stage16 | — |
| UX | Escalado 125–200%, accesibilidad completa | No verificado | Sesión probada en tamaños incluidos en logs | No aplica |
| Distribución | Portable x64 self-contained | Completa; ZIP extraído y Stage16 portable PASS | `PORTABLE.md`, manifiesto de 740 entradas | — |
| Distribución | MSI/instalador | No disponible en este entorno auditado | no hay compilador y entorno limpio autorizados | — |

Los identificadores exactos de pruebas, dominios y commits se registran en `MATRIZ-DE-TRAZABILIDAD.md`; motores referencia y métricas se separan en `VALIDACION-MOTORES.md`.
