# Plan cerrado de implementación para Codex

Modificar el solver productivo **después** de liberar las regresiones de la
etapa 1. Nada de esto se ejecutó en la etapa 2. Principio rector: los
predeterminados nuevos aplican a plantillas/configuraciones nuevas; un archivo
congelado sin el campo se interpreta como antes (compatibilidad), nunca se
reescribe en silencio. Sin reescritura de arquitectura, sin modelo Lj nuevo,
sin CFD, sin 4T, sin ampliación de Desktop (fuera de alcance de esta lista).

| ID | Archivo/componente | Cambio concreto | Justificación | Prioridad | Prueba de aceptación | Riesgo de regresión |
|---|---|---|---|---|---|---|
| C1 | Plantilla 2T nueva (ejemplo/preset, no los ejemplos congelados) | Escribir `blair1990Scavenging: Scre`, `freshExtractionRatio: 1`, omitir `blairExtraction` | Activar la arquitectura congelada; hoy la plantilla es histórica | Alta | La plantilla nueva carga con revisión `-scavenging-blair-1990-thermodynamic-v1`; los ejemplos históricos reproducen sus hashes/potencias previas | Medio: la plantilla nueva dará potencias muy distintas; etiquetarla «prior Scre, no caracterización» |
| C2 | Plantilla 2T nueva | `cylinderHeatTransfer.splitByZoneVolume: true` (Hohenberg, sin Annand) | Cierra F4; efecto ≤2 % pero sistemático | Alta | Cartwright D zonal reproduce 29,17 kW / 138,9 mg del banco predictivo | Bajo |
| C3 | Plantilla 2T nueva | `frictionModel: Blair1996` explícito | Prior de familia declarado; ausente = legacy (compat.) | Alta | Round-trip JSON conserva `Blair1996`; archivo sin campo sigue legacy; identidad indicated−shaft verificada | Medio: archivos nuevos cambian potencia al eje frente a legacy; documentar la banda ±50 % |
| C4 | Plantilla 2T nueva | `combustion.wiebe` explícita con `normalize:false` y parámetros declarados del motor (sin valores inventados: si no hay motor, la plantilla conserva la ley histórica y lo dice) | Sin renormalización oculta (F6) | Alta | Con a=5,25, m=1,25, Cburn=0,85, 41°: Cartwright D CA50=10,42°, 28,49 kW ±0,05 | Medio: CA50/pmax cambian frente a la ley histórica; es el cambio buscado, avisarlo en la plantilla |
| C5 | Resultados/exportación 2T (si falta algún campo en CSV) | Garantizar las cuatro TE (bruta por transfer, neto, con retorno de escape, metered) + CE Blair + fracción de muestras Cda fuera de dominio | F2: la TE histórica doble-cuenta el retorno; el plateau debe contarse | Alta | Cartwright D-SCRE: TE 0,699/0,573/0,558/0,723; plateau D ≈76–79 % señalizado | Bajo (solo salida) |
| C6 | Diagnósticos/aviso de configuración | Avisos de una línea, patrón `BoundaryNotice` existente: perfil Scre = prior ajeno; `Wiebe` ausente = ley histórica normalizada; `DynamicLeaf`/`RotaryIntake`/boca radiativa o radial = experimental; `Exterior=UnspecifiedLegacy` ya avisado | Que ningún predeterminado se lea como medido | Media | Tests de texto de aviso por variante; sin cambios numéricos | Bajo |
| C7 | CLI/docs de presets numéricos | Presets con nombre en la documentación de CLI (no cambiar defaults de archivos): exploración 12/runner (admisión 12, expansión 32), habitual 24/runner (24/64), precisión 48/runner (48/128), paso 0,65°, Courant 0,44, Heun | Etapa 1: APTO CONDICIONADO; 96 no es de barrido | Media | El caso etapa 1 a 24 reproduce 2.756 W ±1 % (tiempo no asertado) | Bajo |
| C8 | `examples/` (nuevo archivo, sin tocar congelados) | Añadir un ejemplo 2T «caracterizado»: perfil `CustomBlairProfile` con fuente/incertidumbre, split zonal, Wiebe explícita, fricción Blair | Referencia legible del predeterminado congelado | Media | Carga, serializa round-trip y corre un punto periódico | Bajo |
| C9 | Datos de la etapa 3 (solo evidencia/docs) | Congelar entradas y SHA-256 de Cartwright C/D, X30 Senior/Junior, Greeves Mk I–III, TCC-III según `PLAN-VALIDACION.md` | Sin congelación no hay contraste reservado | Alta (antes de etapa 3) | Hashes verificables; reservados sin corridas de ajuste en el registro | Nulo en código |
| C10 | Tests 2T | Añadir contratos: (a) archivo sin campos nuevos = comportamiento histórico byte-equivalente en potencia; (b) plantilla nueva = Blair zonal; (c) `BlairExtraction.ByVolume` sigue siendo opt-in explícito | El riesgo principal es reinterpretar archivos viejos | Alta | Suite 2T verde incluyendo los contratos nuevos | Bajo |

Explícitamente fuera de esta lista: implementar el modelo dinámico Lj/C
(o κ de extracción), nuevos mapas Cd/Cda, sexto modo de lámina, subsistema de
admisión por pistón, cambios en 4T, Desktop, CFD/OpenFOAM, V4, y cualquier
«modelo» que se seleccione por potencia. Si un cambio de C1–C10 altera un
resultado congelado de regresión, se para y se documenta en vez de actualizar
el esperado en silencio.
