# Propuesta de organización ideal de la interfaz

Principio rector: **misma potencia, otra entrada**. Nada de lo propuesto retira un parámetro, un modelo o un diagnóstico: cambia qué se ve primero, dónde vive cada cosa y qué se explica junto a cada control. El flujo de referencia del encargo (crear → geometría → subsistemas → diseñar → verificar → simular → analizar → comparar) se adopta porque coincide con el orden en que los escenarios se ejecutaron sin fricción cuando la información estaba visible.

## 1. Flujo propuesto (una sola columna de trabajo por documento)

```mermaid
flowchart LR
  A[1. Crear / elegir plantilla] --> B[2. Geometria<br/>resumen siempre visible]
  B --> C[3. Subsistemas<br/>admision · lumbreras · escape · combustion]
  C --> D[4. Disenar componentes<br/>panel lateral Herramientas]
  D --> E[5. Verificar<br/>STA/eventos/dominio con saltos]
  E --> F[6. Simular<br/>con costo estimado y progreso]
  F --> G[7. Analizar<br/>Curvas primero, detalle bajo demanda]
  G --> H[8. Comparar / estudiar<br/>variantes con nombre]
```

Correspondencia con lo actual: 1 se resuelve con la pantalla inicial §2; 2–3 reordenan los grupos existentes sin cambiar campos; 4 integra Herramientas como panel (no modal ajeno); 5 es la única pantalla nueva (y reutiliza cálculos ya existentes en Herramientas/Core); 6–8 conservan Simular/Curvas/A-B/Estudios con mejor presentación.

## 2. Pantalla inicial (nueva; prototipo textual)

```
┌ Dino2 ───────────────────────────────────────────────────────────────┐
│ ¿Qué motor vas a diseñar?        [Buscar parámetro...        ] [?]  │
│ ┌────────────┐ ┌────────────┐ ┌────────────┐ ┌────────────┐           │
│ │ Motor 2T   │ │ Motor 4T   │ │ Multicilin.│ │ Otto ideal │  ...      │
│ │ monocil.   │ │ monocil.   │ │ 2T / 4T    │ │ referencia │           │
│ └────────────┘ └────────────┘ └────────────┘ └────────────┘           │
│ Plantillas para empezar (ejecutables, con procedencia):              │
│  • 2T 125 cc láminas · escape afinado      [Abrir plantilla]          │
│  • 2T competición: aux + boost + válvula   [Abrir plantilla]          │
│  • 4T atmosférico 400 cc                    [Abrir plantilla]          │
│  • Multicilíndrico 4T ×3 en línea           [Abrir plantilla]          │
│ Abrir proyecto…   Abrir ejemplo…   Herramientas de investigación ▾   │
│   (Calibración · Validación experimental)                            │
└──────────────────────────────────────────────────────────────────────┘
```

Claves: Calibración/Validación salen del rail de motores diarios y quedan bajo «Herramientas de investigación»; las plantillas son los `examples/` que ya viajan en el portable, abiertos como copia editable. El rail lateral se conserva dentro de cada documento para cambiar de motor sin volver aquí.

## 3. Documento 2T reorganizado (prototipo textual)

```
┌ Izquierda (columnas con scroll propio) ─┬ Centro (análisis) ──────────┐
│ [Básico | Avanzado]  [Buscar parámetro] │ Curvas · Resultados · A/B   │
│ Resumen: 124,8 cm³ · atrapada 7,26     │ ── Potencia ──             │
│ Activo: láminas cuasiestáticas · SCRE  │   [aviso si hay puntos      │
│   · escape único Ø35 · Cd constante    │    fuera de dominio: ver U-03]│
│ ── Motor y regímenes (siempre)         │ Resultados (8 col. + detalle)│
│ ── Admisión                            │ Ciclo y flujos               │
│ ── Lumbreras y transfers               │ Estudios 2T                  │
│ ── Escape de expansión                 │ Mapas Cd                     │
│ ── Combustión y pérdidas               │ Ondas 1D · Motor en ciclo    │
│ ── Escape avanzado (plegado)           │                              │
│   powervalve · auxiliares · boosts     │                              │
│ ── Resolución numérica (Avanzado)      │                              │
│ ── Opciones científicas (JSON) (Avan.) │                              │
│ Botón Simular + frase de validación    │                              │
└─────────────────────────────────────────┴──────────────────────────────┘
```

Decisiones concretas:

- **Interruptor Básico/Avanzado persistente por usuario**, no prefijo en un combo: en Básico se ven 5 secciones (quedan plegadas Resolución, Opciones científicas y los subcampos de pared/modal/jet de las secciones visibles, marcadas «+N avanzados»). Ninguna hipótesis se oculta: cada sección muestra un chip «N parámetros avanzados».
- **Resumen y «Activo» fijos** encima del scroll: cilindrada, compresiones, régimen de barrido, escapes/boosts/powervalve/Cd si están activos, con clic que abre su sección. Es el puente entre Herramientas y el editor que hoy no existe (U-10).
- **Escape avanzado dentro del editor** (mismos campos que hoy viven en el modal, con combos para Modo/Tipo en vez de números): Herramientas deja de ser un modal desconectado y pasa a ser un panel lateral «Diseñar» con Lumbreras/Áreas/Cámaras/Admisión, compartido por 2T y Multi 2T.
- **Diagramas enlazados conservados** (GeometryReference/TechnicalReference) pero como referencia lateral plegable, no como antesala obligada de cada grupo.
- Barrido (Blair/jets/geométrico) como selector visible en Lumbreras con su nivel (predeterminado/experimental) rotulado —sustituye al JSON `blair1990Scavenging` como vía principal; el JSON queda en Avanzado.

## 4. Verificar antes de simular (pantalla nueva, reutiliza cálculos existentes)

Panel `Verificar` entre Subsistemas y Simular, con filas `ok / avisa / bloquea` y botón «Ir al campo»:

- Área-tiempo por lumbrera al régimen objetivo (Head/STA ya calculados en Herramientas).
- Eventos: apertura/cierre de escape/transfers/admisión en grados desde PMS.
- Compresiones geométrica/atrapada/primaria y volumen de cárter.
- Escape: longitudes y diámetros efectivos, volumen de unión si hay auxiliares.
- Dominio del modelo activo: AFR/equivalencia dentro/fuera, Cd dentro de política certificada o exploratoria, entrainment bloqueado.
- Incompatibilidades entre subsistemas (p. ej. laminar dinámico + disco, geométrico sin jets) con la regla en lenguaje llano.

Esto adapta el patrón público de utilidades previas de EngMod sin copiar ninguna pantalla suya (ver COMPARACION).

## 5. Resultados sin excavación

- **Curvas primero, con salud visible:** si hay puntos fuera de dominio o no periódicos, la propia Curva muestra el conteo y la causa dominante con botón al campo (resuelve U-03 sin tocar la tabla).
- **Resultados en dos niveles:** 8 columnas principales (RPM, Estado, Trabajo/Potencia indicada, Cigüeñal, Par, IMEP/BMEP, Consumo, Diagnóstico) y el resto tras «Todas las columnas». Diagnóstico nunca a 38 columnas de distancia.
- **Color por magnitud + guion redundante** en curvas; leyendas con nombre de variante («Base · difusor 270», «Candidato 290») en lugar de A/B genérico cuando hay estudio.
- **Formateo de ingeniería** en entrada y salida (U-08): 3–4 cifras significativas en tablas; la precisión interna no se redondea al guardar.

## 6. Variantes con un solo lenguaje

Un único concepto visible para el usuario: **variantes del documento** (A = referencia fijada con nombre; «Guardar como variante…» crea la entrada del workspace sin cambiar de pantalla). El workspace actual («Proyecto y variantes», captura 44) se conserva como lista de variantes del proyecto, pero se entra desde A/B y sus 15 botones se reetiquetan («Integrar editor» → «Guardar configuración actual como variante», «Cambiar excepción numérica» → «Ajustes numéricos de esta variante» con ayuda de una línea). Nada se elimina: se renombra y se cose.

## 7. Qué se preserva tal cual

Esquema técnico navegable (confróntese captura 43: promover, no cambiar), diagramas con campos enlazados, validación numérica inmediata y bloqueo de Simular, cancelación con estado claro, A/B con verificación de malla, Estudios con preview de costo y candidatos, unidades de gráfico configurables, banners de honestidad científica (en versión colapsable de una línea), y la cobertura UIA (nombres accesibles) que hizo posible esta auditoría automatizada.

## 8. Verificación de la propuesta contra los escenarios

A: plantilla con procedencia → los 5 grupos básicos visibles sin combo de 2 clics → Verificar avisa dominio antes de gastar 25 s → Curvas con salud. B: Escape avanzado visible en el editor + chip «Activo» → aplicar sin modal. C: misma estructura (el 4T ya usa tabs laterales: se le añade el interruptor Básico/Avanzado y el resumen fijo). E: A/B con nombres y estudio con rótulos Inicio/Fin/Paso. F: fases con mensaje en el grupo Motor y «Arquitectura» con opciones rotuladas. G: cada error provoca su frase junto al control que lo causó.
