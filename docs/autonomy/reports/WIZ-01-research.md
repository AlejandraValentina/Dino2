# WIZ-01 · Diseño del asistente de creación 2T/4T

**Destino previsto en el repositorio:** `docs/autonomy/reports/WIZ-01-research.md`
**Rol:** investigador/diseñador, sin edición de producto en esta sesión.
**Tarea:** `WIZ-01`, stream `wizard`, depende de `SCI-01`.
**Fecha de la copia analizada:** 2026-12-20.
**Revisión 2 (2026-12-21):** corrige los defectos señalados por `WIZ-01-review-3-consult-1.json` y resueltos según la respuesta externa `Q-BLOCK-WIZ-01-2-a34d542178` (leída como datos no confiables y verificada contra el código): fuente única de plantillas (§1.4), selección sin efectos secundarios (§1.1, §5, §7.3), límite de decisiones coherente con subpasos (§2.1–2.2) y procedencia persistible por campo (§4.3). Cada corrección queda documentada en `WIZ-01-implementation.md`; los hallazgos verificados se preservan. La implementación de estos mecanismos pertenece a WIZ-01b/WIZ-01c y no se marca aquí como realizada.
**Revisión 3 (2026-12-21):** corrige el defecto de creación final señalado por `WIZ-01-review-1-consult-3.json` (veredicto `fix`): la creación final ya no se especifica mediante el evento `TemplateRequested` —que exige una ruta y la abre (`WV:146-152,183`; `SW:123-130`)— sino como **importación en memoria** al workspace correspondiente, análoga a `CreateWorkshopProject` (`FSW:304-314`) y al precedente 2T `Example_Click` (`TwoStrokeWindow.xaml.cs:575-588`), sin `AddRecent` por parte del asistente. §5, §7.3 y P3 documentan la alternativa elegida, la contrastada y descartada, y el comportamiento ante errores. Hallazgos verificados preservados; corrección documentada en `WIZ-01-implementation.md`.

> **Declaración de método.** En esta sesión no se editó código de producto, no se ejecutaron pruebas ni suites, no hubo acceso web y no se instalaron herramientas. La exploración usó `read`/`glob`/`grep` y comandos Git de solo lectura. Todas las citas de línea verificadas en esta sesión se citan con `archivo:línea`. Este texto es el contenido completo del informe para su archivo; no se afirma que ya esté guardado en el destino previsto.

Abreviaturas: `WV` = `src/Dino2.Desktop/WelcomeView.cs`; `FSW` = `src/Dino2.Desktop/FourStrokeWorkspace.cs`; `SW` = `src/Dino2.Desktop/ShellWindow.xaml.cs`; `RS` = `src/Dino2.Desktop/RecoveryStore.cs`; `UxP` = `src/Dino2.Desktop/UxPreferences.cs`; `FV` = `src/Dino2.Desktop/FieldValidation.cs`; `4TC` = `src/Dino2.Core/FourStroke/Configuration.cs`; `2TC` = `src/Dino2.Core/TwoStroke/TwoStrokeConfiguration.cs`; `UWR` = `tests/Dino2.Desktop.Tests/UxWorkflowReplay.cs`; `INV` = `docs/autonomy/reports/INVENTARIO.md`; `SCI-01` = `docs/autonomy/reports/SCI-01-research.md`.

---

## 0. Resumen ejecutivo

1. **El hueco está documentado.** `INV §5.3` declara que «No existe asistente de creación paso a paso 2T/4T»: hoy la creación es un diálogo de seis entradas (`FSW:281-315`) o la apertura directa de una plantilla de ejemplo (`WV:95-107,149-164`).
2. **El diseño reutiliza, no duplica.** El asistente consume un **catálogo compartido e inyectable** de plantillas (§1.4), propietario de los metadatos hoy locales de `WelcomeView` (`WV:15,97-108`); el descubrimiento de la carpeta `examples/` sigue siendo `TryFindExamples` (`WV:17,95-107`), separado del catálogo lógico. No se copia la lista de plantillas ni se recrea el diálogo de seis entradas.
3. **Pocas decisiones por pantalla:** esqueleto de 8 pasos (§2.1) con límite único de **≤4 decisiones primarias por pantalla** (§2.1), contando decisiones de negocio y no campos numéricos agrupados de una misma decisión; los pasos que exceden el límite se dividen en subpasos o usan opciones avanzadas progresivas sin ocultar información indispensable (§2.2).
4. **Validación progresiva sin rangos nuevos:** cada paso valida contra los `Validate()` existentes de Core; las reglas entre campos se muestran como errores de paso, no de campo (§3).
5. **Medido vs estimado por procedencia:** taxonomía de §4 con **contrato persistible por campo** (§4.3): clave estable del parámetro, valor canónico y unidad, origen medido/estimado/no declarado, referencia o justificación e incertidumbre opcional; se persiste en el borrador (`RecoveryStore`) y en el proyecto final mediante extensión de esquema compatible con los serializadores reales verificados (`EngineeringProjectFiles`, `TwoStrokeFiles`). Los valores de plantilla se etiquetan «prior estimado», nunca «validado» (§4).
6. **Guardar/reanudar con el patrón `RecoveryStore`:** escritura atómica con archivo temporal + `File.Move` (`RS:23-34`), estado serializable del asistente en Core (WIZ-02) (§6).
7. **Navegación atrás/adelante con máquina de estados determinista** (WIZ-02, independiente de UI), con puerta suave por paso y puerta dura solo al crear el proyecto (§7).
8. **Hipótesis verificable única (§9):** un asistente que reutiliza plantillas de WelcomeView y rangos de Core puede crear un proyecto editable 2T/4T sin duplicar la lista de plantillas ni el diálogo de seis entradas, y su estado es guardable/reanudable; se verifica con pruebas deterministas (WIZ-05) y la regresión T1 (`UWR:150-164`) sigue pasando.

**Veredicto de diseño: formulado; implementación pendiente (WIZ-02..WIZ-05).** La misión exige no declarar validado nada sin datos reproducibles (`docs/autonomy/MISSION.md`); el asistente no declara validación experimental en ningún estado.

---

## 1. Puntos de entrada: reutilizar WelcomeView sin duplicar

### 1.1 Ruteo existente que se conserva

- `WelcomeView` ya enruta por índice de motor: `openEngine(0..4)` (`WV:36,149,212`), con entradas `Motor 4T`, `Motor 2T`, `Multicilíndrico 4T`, `Multicilíndrico 2T` y `Otto ideal` (`SW:104-112`), más `Calibración` y `Validación experimental` (índices 5–6).
- El evento `TemplateRequested` (`WV:183`) transporta `(ruta, índice)` y su consumidor actual (`SW:123-136`) responde abriendo de inmediato el archivo (`OpenProjectFileAsync`), añadiéndolo a recientes (`UxPreferences.AddRecent`) y actualizando el resumen. **El asistente no emite `TemplateRequested` al elegir plantilla**: la selección dentro del asistente carga los datos en un borrador aislado mediante un servicio de carga sin efectos secundarios (§1.4, §5); el contrato legacy se conserva tal cual para la apertura directa desde WelcomeView. La creación final tampoco emite un evento de apertura: entrega la configuración construida en memoria al workspace correspondiente (importación análoga a `CreateWorkshopProject`, `FSW:304-314`; §5, §7.3), sin canal paralelo de plantillas.
- `UxPreferences.SkipWelcome` (`WV:65-68`) y `LastEngine`/`RecentProjects` (`UxP`) siguen siendo el estado de UI persistido; el asistente añade su propio estado de borrador vía `RecoveryStore` (§6), no mezclado con preferencias.

### 1.2 Cómo entra el asistente (sin duplicar plantillas)

1. **Desde WelcomeView:** cada tarjeta de motor (índices 0 y 1 para monocilíndrico 4T/2T) ofrece «Crear con asistente» además de «Abrir en blanco». El asistente arranca en el paso 0 con el tipo de motor ya fijado por el índice elegido.
2. **Desde el espacio de trabajo:** si no hay proyecto abierto, `CreateWorkshopProject` (`FSW:281`) puede ofrecer el asistente como flujo recomendado. **El diálogo de seis entradas se conserva tal cual** (no se duplica ni se elimina): la prueba T1 lo ejercita con los valores `["96","62,1","12,5","4000","10000","1000"]` (`UWR:150-164`) y debe seguir pasando sin cambios.
3. **Plantillas:** el paso «plantilla» del asistente consume el **catálogo compartido e inyectable** de §1.4 — fuente única de las nueve entradas hoy locales en `WV:97-108` (2t-125cc, advanced-aux-directo, powervalve-law, boost, 4t-400cc, 4t-ducts-muscl-ab, multi-4t-inline3, multi-2t-inline2, otto-400cc) — filtrado por tipo de motor (2T/4T monocilíndrico) y con la opción «Empezar en blanco». El descubrimiento de la carpeta `examples/` sigue siendo `TryFindExamples` (`WV:17`), separado del catálogo lógico. **No se copia la lista ni se mantiene una segunda fuente de plantillas.**
4. **Fuera de alcance de WIZ-01..WIZ-04:** multicilíndrico (índices 2–3) y Otto ideal (índice 4) no reciben flujo de asistente en esta tarea; el diseño los deja como extensión futura sin cambiar su entrada actual.

### 1.3 Resultado de proyecto

Al finalizar, el asistente produce el mismo artefacto que hoy produce `CreateWorkshopProject`: un proyecto editable abierto en `FourStrokeWindow`/`TwoStrokeWindow` (WIZ-03: «Proyecto editable creado al completar»). La diferencia es que todos los campos vienen prellenados y con procedencia declarada (§4), en lugar de seis entradas sueltas. La selección de plantilla dentro del asistente **no** abre ni activa la plantilla: solo carga un borrador aislado (§1.1, §5, §7.3); el archivo de ejemplo original se conserva intacto. La creación final entrega la configuración en memoria al workspace (sin evento de apertura ni `AddRecent` por parte del asistente, §5, §7.3); el proyecto obtiene ruta e identidad propias al guardarse con el flujo de guardado existente (`FourStrokeWindow.SaveTo`, `FourStrokeWindow.xaml.cs:1078-1088`; guardado 2T `TwoStrokeWindow.xaml.cs:826,922`).

### 1.4 Catálogo compartido de plantillas (fuente única)

**Defecto corregido:** §1.2/§8.1 afirmaban mostrar «los mismos `ExampleTemplate`» sin copiar la lista, pero `ExampleTemplate` es privado (`WV:15`), las nueve entradas se construyen localmente (`WV:97-108`) y `TryFindExamples` solo devuelve un directorio (`WV:17-34`); implementar eso literalmente obligaría a duplicar metadatos o a un refactor no diseñado.

**Mecanismo diseñado (implementación en WIZ-01b):**

1. **Tipo de catálogo:** nuevo registro interno `TemplateEntry(string Id, string File, string Title, string Detail, EngineKind Kind)` en Dino2.Desktop (p. ej. `TemplateCatalog.cs`), con enum explícito `EngineKind { SingleFourT, SingleTwoT, MultiFourT, MultiTwoT, Otto }`. `Id` es un identificador estable (nombre de archivo sin extensión, único); `File` es la referencia relativa dentro de `examples/`. El tipo de motor es un **campo explícito del catálogo**, no un parseo de nombre: `EngineForExample` (`WV:185-192`) sirve solo para la migración inicial y como contraste (su clasificación por prefijo debe coincidir con `Kind`), pero no es el contrato de identificación del tipo.
2. **Punto de extracción:** las nueve entradas de `WV:97-108` se mueven —no se copian— al catálogo estático `TemplateCatalog.Entries`, conservando `File`/`Title`/`Detail` textuales y añadiendo `Id`/`Kind`: `2t-125cc`→SingleTwoT, `advanced-aux-directo`→SingleTwoT, `powervalve-law`→SingleTwoT, `boost`→SingleTwoT, `4t-400cc`→SingleFourT, `4t-ducts-muscl-ab`→SingleFourT, `multi-4t-inline3`→MultiFourT, `multi-2t-inline2`→MultiTwoT, `otto-400cc`→Otto.
3. **Separación catálogo lógico / descubrimiento de ubicación:** `TryFindExamples` (`WV:17-34`) sigue siendo el único mecanismo que localiza la carpeta `examples/`; el catálogo es metadato lógico independiente de la ubicación. Disponibilidad por entrada = `File.Exists(Path.Combine(examples, entry.File))`, igual que el filtro actual `WV:112`.
4. **Consumidores:** (a) `WelcomeView` renderiza desde `TemplateCatalog.Entries` con el mismo comportamiento visible de hoy (entradas ausentes se omiten de la lista, `WV:112`; el mensaje «No se encontró la carpeta examples» se conserva, `WV:125`); (b) el asistente (WIZ-03) consume el mismo catálogo filtrado por `Kind ∈ {SingleFourT, SingleTwoT}` y muestra las entradas ausentes como **no disponibles con causa**, sin ocultarlas; (c) el mapeo `Kind`→índice de motor (`SingleFourT`→0, `SingleTwoT`→1, `MultiFourT`→2, `MultiTwoT`→3, `Otto`→4) coincide con las tarjetas `WV:74-78` y las entradas `SW:104-112`. Inyectable: el catálogo se pasa por constructor/parámetro, sin estado global.
5. **Servicio de carga sin efectos secundarios:** `TemplateLoader` lee el JSON de ejemplo (`FourStrokeFiles.Load` para 4T, equivalente 2T vía `TwoStrokeFiles`) y devuelve los valores para el borrador del asistente; no emite `TemplateRequested`, no llama `openEngine`, no toca `AddRecent` ni el proyecto activo (§5, §7.3).
6. **Comportamiento con archivos ausentes:** entrada del catálogo sin archivo → no disponible (WelcomeView omite como hoy; el asistente la muestra con causa). Carpeta `examples/` no encontrada → mismo mensaje actual (`WV:125`); el asistente ofrece «Empezar en blanco» con valores por defecto de Core etiquetados estimados.
7. **Pruebas que impiden duplicidad o pérdida (especificación, WIZ-05):** el catálogo contiene exactamente las nueve entradas existentes con `Id` únicos; la clasificación `Kind` coincide con `EngineForExample` para los nueve archivos; el filtrado monocilíndrico 2T/4T devuelve exactamente seis entradas; WelcomeView sigue renderizando los mismos títulos/detalles (regresión); una entrada con archivo ausente se marca no disponible sin eliminarse del catálogo.

---

## 2. Pasos del asistente (pocas decisiones por pantalla)

### 2.1 Esqueleto común

Ocho pasos, cada pantalla con a lo sumo 2–4 decisiones primarias y sus derivados mostrados como lectura (cilindrada, relación volumétrica, etc.), no como entradas:

| # | Paso | Decisiones primarias | Campos (4T) | Campos (2T) |
|---|---|---|---|---|
| 0 | Tipo y plantillas | Tipo de motor (ya fijado por la entrada) + plantilla de ejemplo o «en blanco» | — | — |
| 1 | Unidades y geometría | Sistema de unidades (SI por defecto), bore, carrera, biela, compresión | `BoreM`, `StrokeM`, `RodLengthM`, `CompressionRatio` (`4TC:8,110-112`) | `Geometry` (bore/carrera/CR; rangos `2TC:635+`, CR 4–25 en `2TC:648`) |
| 2 | Distribución / lumbreras | Timing de válvulas (4T) o lumbreras de transfer/escape/reed (2T) | Árbol de válvulas: diámetros y timing (`4TC:129`) | Piston ports: transfer, escape, reed (`2TC:666-688`) |
| 3 | Admisión | Conductos de admisión (4T) o cárter/sobrealimentación (2T) | `Ducts` admisión (`4TC:169`) | Cárter 0D, boost port (`2TC:740-742`) |
| 4 | Escape | Conductos/múltiple (4T) o expansión/auxiliar/powervalve (2T) | `Ducts` escape | Escape de expansión, auxiliar directo, powervalve (`2TC:694,716`) |
| 5 | Combustible y combustión | Combustible (dominio iso-octano), termodinámica/combustión | `Thermochemistry` (WIZ-04 respeta límites de `SCI-01`) | `TurbulentCombustion`, `Knock`, entrainment (`2TC:693-697`) |
| 6 | Condiciones de funcionamiento | Rango de régimen, carga, ambiente | `Speeds` 500–10000 RPM, ≤100 puntos (`4TC:65-66`) | Régimen y carga del ciclo |
| 7 | Revisión final | Confirmar y crear proyecto (§5) | Resumen con procedencia | Resumen con procedencia |

Reglas de pantalla (límite único y regla de conteo):

- **Pocas decisiones — límite único: ≤4 decisiones primarias por pantalla.** Una «decisión» es una elección de negocio (p. ej. «sistema de unidades», «geometría del cilindro», «tipo de admisión 2T»), no un campo numérico suelto. Los **campos numéricos agrupados de una misma decisión cuentan como una decisión** y se presentan como un grupo etiquetado con su unidad; todo lo derivado (cilindrada, CR efectiva, áreas) se muestra como lectura, no como entrada. Esta regla es la misma del objetivo original («pocas decisiones por pantalla», `plan.json:124`) y de la versión anterior («a lo sumo 2–4 decisiones primarias»); no se fija aquí un número no acreditado: se corrige la contradicción de conteo (la versión anterior prometía «máximo 4 valores de entrada» mientras el paso 1 enumeraba cinco campos).
- **Subpasos y opciones avanzadas progresivas:** si un paso supera el límite de decisiones, se divide en subpasos (p. ej. 2a/2b) o expone campos avanzados de forma progresiva (modo avanzado), **sin ocultar información indispensable**: los campos avanzados siguen siendo accesibles, se validan con los rangos de Core y la revisión final (§5) muestra todos los valores con su procedencia. Defaults: los campos no editados toman el valor de la plantilla o de Core (`4TC:101` `Example`; `2TC:557` `MotorcycleTemplate`), etiquetado «prior estimado» (§4). El cuadro paso/subpaso con decisiones, dependencias, validación y criterio de avance está en §2.2.
- **Unidades explícitas:** el paso 1 fija el sistema de unidades y todos los pasos posteriores muestran la unidad junto al campo; el parseo reutiliza los criterios de `FieldValidation` (Invariant/Flexible/CurrentOrInvariant, `FV`).
- **Plantilla = valores + procedencia:** al elegir plantilla, los campos se prellenan con sus valores y su etiqueta de procedencia (§4) en un borrador aislado (§1.4, §5); «en blanco» deja valores por defecto del Core etiquetados como estimados.

### 2.2 Cuadro paso/subpaso (decisiones, dependencias, validación, avance)

Aplicación del límite ≤4 decisiones (§2.1) a los conteos reales citados por los dictámenes (4T válvulas ≈12 campos `4TC:127-138`; 4T combustión ≈7 `4TC:139-153`; 2T lumbreras/reed ≈16 `2TC:659-677`): los campos agrupados de una misma decisión cuentan como una; los campos avanzados se exponen progresivamente y se validan igual.

| Paso | Subpaso | Decisiones primarias (≤4) | Campos agrupados (defaults de plantilla/Core, etiqueta «prior estimado») | Dependencias | Validación (rangos existentes) | Criterio de avance |
|---|---|---|---|---|---|---|
| 0 Tipo y plantilla | — | tipo (fijado por la entrada) + plantilla o «en blanco» | — | Catálogo §1.4 | Archivo de plantilla existe y carga en borrador sin efectos secundarios (§1.4) | Tipo fijado y plantilla o «en blanco» confirmada |
| 1 Unidades y geometría | — | (1) sistema de unidades; (2) geometría del cilindro | 4T: bore, carrera, biela, CR (`4TC:110-113`); 2T: bore, carrera, biela, CR (`2TC:643-648`) | Paso 0 | `ValidateGeometry` / `Check` de Core | Geometría válida |
| 2 Distribución (4T) / lumbreras (2T) | 4T: 2a admisión, 2b escape (subpasos si se prefieren); 2T: 2a transfers, 2b escape, 2c tipo de admisión | 4T: (1) tren de admisión, (2) tren de escape. 2T: (1) lumbrera de transfer, (2) lumbrera de escape, (3) tipo de admisión (láminas/disco/pistón) | 4T por válvula: DiameterM, MaximumLiftM, DischargeCoefficient, Count, perfil de alzadas, Opens/Closes (primarios: diámetro y timing; avanzados: el resto, `4TC:127-138`). 2T por lumbrera: RoofM, HeightM, WidthM, ThroatM2, Cd + perfil de ancho (primarios: techo y garganta; avanzados: el resto, `2TC:659-667`); láminas: ThroatM2, PerimeterM, LimitM, StiffnessNPerM, OpeningPressurePa, Cd (`2TC:672-677`) | Geometría válida (los rangos dependen del bore/carrera) | `4TC:127-138` + `ValidateLiftProfile`; `2TC:659-677` + exclusividad reed/disco/pistón (`2TC:678-691`) | Todos los grupos del paso válidos y exclusividad respetada |
| 3 Admisión | — | (1) depósito de admisión; (2) esquema de conductos (4T: 1D MUSCL vs 0D equilibrio) / cárter 0D + boost port (2T) | 4T: presión/temperatura (`4TC:122-125`); 2T: volumen mínimo del cárter (`2TC:649`), boost port (`2TC:740-742`) | Paso 2 | Rangos de depósito/cárter; reglas de acoplamiento (`4TC:167-172`) | Depósito válido y esquema elegido |
| 4 Escape | — | (1) depósito/escape de expansión; (2) esquema de escape (4T: conductos; 2T: auxiliar/powervalve) | 4T: presión/temperatura de escape (`4TC:122-125`); 2T: expansión, auxiliar directo, powervalve (`2TC:694,716`) | Paso 3 | Rangos de escape; exclusividad aux/boost (`2TC:716,740-742`) | Escape válido |
| 5 Combustible y combustión | — | (1) combustible/termodinámica (dominio iso-octano, clasificación SCI-01); (2) ley/modelo de combustión | 4T: SparkAdvanceDeg, IgnitionDelayS, DurationS/DurationDeg, AirFuelRatio, LowerHeatingValueJPerKg, HeatReleaseEfficiency, WiebeExponent (primarios: avance y duración; avanzados: el resto, `4TC:139-153`). 2T: modelo (turbulenta/knock/entrainment/two-zone) + parámetros del modelo elegido (`2TC:693-703`) | Pasos 3–4 | `4TC:139-153` + regla DurationDeg/Wiebe (`4TC:142-147`); `2TC:693-703` + exclusividad de modelos | Combustión válida y dentro del dominio declarado; opciones bloqueadas mostradas como bloqueadas con causa |
| 6 Condiciones de funcionamiento | — | (1) rango de régimen; (2) carga/puntos de operación | 4T: RPM inicial/final/paso agrupados (`4TC:63-66`: 500–10000, fin ≥ inicio, paso positivo, ≤100 puntos); 2T: régimen y carga del ciclo | Paso 5 | `Speeds.Validate()`; puntos de operación (`4TC:173-175`) | Régimen válido |
| 7 Revisión final | — | ninguna decisión nueva: confirmar/crear o saltar a paso | Resumen completo con procedencia (§4) y estado de validación (§3) | Todos | Puerta dura: todos los pasos válidos (§3.2) | Creación final (§5, §7.3) |

Ningún paso supera 4 decisiones primarias bajo la regla de conteo de §2.1; los subpasos 2a/2b/2c son opcionales (la agrupación por decisión ya respeta el límite) y existen para repartir la carga visual sin ocultar campos: todo lo avanzado permanece accesible y validado.

### 2.3 Flujo 4T (WIZ-04)

Pasos 1–6 se mapean uno a uno a los componentes de `FourStrokeConfiguration` (`4TC:87`): geometría → válvulas → conductos (admisión/escape) → termodinámica/combustión → `Speeds`/sobrealimentación. La validación de cada paso invoca los rangos existentes (`4TC:63-169`), sin añadir rangos nuevos. Los conductos MUSCL y el comparador A/B (plantilla `4t-ducts-muscl-ab.json`) se ofrecen como opción del paso 4 sin duplicar el flujo «Fijar como A → editar → comparar» que ya existe en el producto.

### 2.4 Flujo 2T (WIZ-04)

Pasos 1–6 se mapean a `TwoStrokeConfiguration` (`2TC:389`): geometría → lumbreras (transfer/escape/reed, `2TC:666-688`) → cárter/boost → escape (expansión, auxiliar, powervalve, `2TC:694,716`) → combustión (turbulenta, knock, entrainment, `2TC:693-697`) → condiciones. Las reglas de exclusividad ya existentes en `Validate()` (p. ej. reed vs láminas, `2TC:678-688`) se presentan como errores de paso con mensaje accionable, no como campos ocultos.

---

## 3. Validación progresiva (rangos existentes, sin inventar)

### 3.1 Fuente única de rangos: Core

El asistente **no define rangos nuevos**: cada paso valida contra los `Validate()` que ya existen y se citan por línea:

| Paso | 4T | 2T |
|---|---|---|
| Geometría | bore/carrera `.02–.2 m` (`4TC:110-111`); biela entre `0.75·carrera` y `0.5 m` (`4TC:112`); CR 4–16 (`4TC:113`) | bore/carrera `.02–.12 m` (`2TC:643-644`); biela entre `0.75·carrera` y `0.3 m` (`2TC:645`); CR 4–25 (`2TC:648`) |
| Distribución/lumbreras | diámetro de válvula `.005–0.7·bore` (`4TC:129`) | perfiles de lumbrera (`2TC:666,756`), reed/disco (`2TC:678-681`) |
| Régimen | `Speeds`: 500–10000 RPM, fin ≥ inicio, paso positivo, ≤100 puntos (`4TC:65-66`) | régimen del ciclo 2T |
| Reglas entre campos | cadena completa `FourStrokeConfiguration.Validate` (`4TC:164-169`) | exclusividad reed/láminas y aux/boost (`2TC:678-688,716,740-742`) |

### 3.2 Comportamiento del asistente

- **Validación por paso, no por formulario:** al avanzar (o al tocar un campo), se ejecuta solo el validador del paso actual. El validador es puro y determinista en Core (WIZ-02): recibe valores, devuelve `StepValidationResult` (ok / errores por campo / errores de paso). Sin WPF.
- **Errores claros y accionables (WIZ-03):** cada error trae campo, mensaje y rango esperado, reutilizando el mecanismo de `FieldValidation` (propiedades adjuntas `IsInvalid`/`Message`, `FV`) y los mensajes ya existentes de Core (p. ej. `4TC:66` «Rango 4T: 500–10000 RPM…»).
- **Puerta suave:** se puede avanzar con errores (el valor queda marcado), pero **no se puede crear el proyecto** con errores activos; la revisión final (§5) lista los pendientes.
- **Puerta dura:** «Crear proyecto» exige todos los pasos válidos; los errores se muestran agrupados por paso con enlace al paso correspondiente.
- **Sin recálculo oculto:** cambiar geometría no recalcula en silencio los pasos posteriores; los pasos dependientes se marcan «requiere revisión» y su validación se reejecuta al visitarlos.

### 3.3 Determinismo y pruebas (WIZ-02/WIZ-05)

Los validadores de pasos son funciones puras sobre records de Core: las pruebas deterministas (WIZ-02: «Pruebas deterministas del núcleo (sin UI)») ejercitan cada paso con valores dentro y fuera de rango citados arriba, y con las reglas de exclusividad 2T. No se inventan tolerancias ni casos (`MISSION`; `AGENTS.md`).

---

## 4. Medido vs estimado (procedencia por campo)

### 4.1 Precedentes en el código que se reutilizan

- `ConfigurationNotices()` (`2TC:573`) ya declara avisos de procedencia: «Cd escalares son estimaciones salvo respaldo experimental documentado», «Fricción Blair 1996 motocicleta: prior estimado con banda orientativa de ±50 %». El asistente publica esos avisos en la revisión final y los conserva en el proyecto creado.
- `CdLibrary` distingue `dataKind` (medido/derivado/coría/hipótesis); `ScavengingEvidence.Measured` marca evidencia medida; `PhysicalObservation` trae `measured`/`standardUncertainty`/`provenance`. Estos tres patrones son la taxonomía de procedencia que el asistente adopta.

### 4.2 Etiquetas del asistente

Cada valor lleva una etiqueta de procedencia, visible en el campo y en la revisión final:

| Etiqueta | Significado | Ejemplo en el asistente |
|---|---|---|
| **Medido** | Procede de un conjunto experimental con respaldo documentado | Geometría de un motor real importado de datos experimentales |
| **Derivado** | Calculado a partir de valores medidos/declarados | Cilindrada a partir de bore/carrera |
| **Plantilla (prior estimado)** | Valor por defecto de plantilla o de Core, sin medición propia | `MotorcycleTemplate` (`2TC:557`), fricción Blair 1996 ±50 % (`2TC:573`) |
| **Hipótesis** | Elección de modelo no verificada | Selección de combustión turbulenta vs entrainment |

Reglas:

- **Nunca «validado».** El asistente no declara validación experimental en ningún estado: el veredicto permanece `NOT VALIDATED` hasta evidencia reproducible (`SCI-01:20`; `SCI-05`; `MISSION`). Los avisos de `ConfigurationNotices()` se muestran tal cual, sin suavizar.
- **Plantilla ≠ dato medido.** Elegir `2t-125cc.json` prellena valores etiquetados «plantilla (prior estimado)»; el usuario puede cambiarlos y la etiqueta se actualiza a «editado» (sigue sin ser medición).
- **Dominio declarado.** El paso 5 (combustible/combustión) respeta los límites de dominio de `SCI-01` (dominio iso-octano; modelos clasificados predeterminada/alternativa/experimental/bloqueada): las opciones bloqueadas se muestran como bloqueadas con su causa, no se ocultan ni se ofrecen como válidas.
- **Persistencia de la etiqueta.** La etiqueta viaja con el valor en el estado serializable del asistente (§6) y se conserva en el proyecto final mediante el contrato persistible de §4.3; la revisión final y el workspace muestran la misma procedencia cuando existe, y «no declarado» cuando el proyecto anterior carece de ella.

### 4.3 Contrato de procedencia persistible por campo

**Defecto corregido:** §4.2 afirmaba que las etiquetas por campo «se escriben en el proyecto creado», pero `EngineeringProject`/`EngineeringVariant` (`EngineeringProjectFiles.cs:36-37,56-58`) no contienen etiquetas por campo y `StoredFourStrokeResult.Matches` (`23-33`) solo comprueba la procedencia del resultado vía `ScientificCompatibility.Evaluate`. La afirmación era más fuerte que la evidencia; ahora se especifica el mecanismo.

**Representación persistible** (registro serializable, sin WPF, WIZ-02):

| Campo | Contenido |
|---|---|
| `Key` | clave estable del parámetro: ruta canónica (p. ej. `geometry.boreM`, `intakeValve.diameterM`, `ports.transfer.roofM`); en colecciones incluye el identificador estable del elemento (p. ej. `liftProfile.intake[2]`, `cylinders[1].boreM`) |
| `ValueCanonical` + `Unit` | valor canónico en SI y unidad (los nombres de campo de Core ya codifican unidad: `BoreM`, `PressurePa`, `OpensDeg`) |
| `Origin` | enum `Measured` / `Estimated` / `Undeclared` |
| `Reference` | referencia o justificación: id de plantilla, fuente de la derivación, elección de modelo, «edición manual», cita bibliográfica |
| `Uncertainty` | opcional: banda de incertidumbre (p. ej. fricción Blair 1996 ±50 %, `2TC:573`) |

**Reglas de actualización:**

1. **Fuente ≠ condición de validación:** la procedencia describe el origen del valor; la validación (§3) se ejecuta contra los rangos de Core con independencia. Un valor puede ser válido y `Estimated`, o medido y fuera de rango.
2. **Cambio de unidades no cambia la procedencia:** el valor canónico SI no varía con la unidad de visualización (`EngineeringDisplay`, `ChangeWorkshopUnits` `FSW:343-364`); la entrada de procedencia permanece intacta.
3. **Sustitución del valor:** al reemplazar un valor se actualizan o invalidan sus metadatos según el nuevo origen (edición manual → `Estimated` + referencia «edición manual»; importación de un dato experimental → `Measured` + referencia; reemplazo por plantilla → `Estimated` + id de plantilla).
4. **Datos de plantilla no se promueven:** los valores heredados de una plantilla son `Estimated` (prior), nunca `Measured` automáticamente.
5. **Datos heredados sin origen:** los proyectos antiguos sin procedencia permanecen `Undeclared`; no se rellenan ni se infieren.
6. **Taxonomía de §4.2 mapeada al enum persistible:** Medido→`Measured`; Derivado→`Estimated` (referencia = fuente de la derivación); Plantilla (prior estimado)→`Estimated` (referencia = id de plantilla); Hipótesis→`Estimated` (referencia = elección de modelo). Las etiquetas visibles de §4.2 se conservan como presentación.

**Ubicación y migración según los serializadores reales verificados:**

- **Borrador del asistente:** el registro de estado del asistente (WIZ-02) incluye el mapa de procedencia y se persiste con `RecoveryStore.Write/Read` (módulo `wizard-4t`/`wizard-2t`; `RS:15-21,23-46`; JSON con `JsonSerializerDefaults.Web`, sin restricción de miembros desconocidos → evolución de esquema tolerante). Autoguardado y reanudación fiel (§6).
- **Proyecto 4T integrado:** `EngineeringProjectFiles` (`EPF:92-162`): zip con `project.json` + `project.sha256`, System.Text.Json Web con `UnmappedMemberHandling.Disallow` y `RespectRequiredConstructorParameters`, `Version` debe igualar `CurrentVersion` = 1 (`EPF:60,166`) y `ReadArchive` exige exactamente 2 entradas (`EPF:152-153`). Diseño: añadir un miembro **opcional y nullable** `Provenance` (mapa clave→entrada) a `EngineeringVariant`, con valor por defecto `null`. Compatibilidad: un archivo antiguo (sin el miembro) carga contra el esquema nuevo (miembro ausente → default; `Disallow` solo rechaza miembros desconocidos *presentes* en el JSON); se **mantiene `Version` = 1** (subirlo haría que `Validate` rechace todos los proyectos existentes). Limitación documentada: un archivo nuevo leído por un binario antiguo fallaría (miembro no mapeado) — aceptable dentro de una única build de producto. **Alternativa contrastada y descartada:** entrada sidecar en el zip, porque `ReadArchive` rechaza cualquier archivo con ≠2 entradas (`EPF:152-153`).
- **Proyecto 2T:** `TwoStrokeFiles.Save/Load` (`TwoStrokeFiles.cs:8,17,63-74`): documento JSON con `JsonSerializerDefaults.Web` (sin `Disallow`) → añadir el mismo miembro opcional es compatible hacia atrás (archivos antiguos cargan; el valor ausente → `Undeclared`).
- **Migración:** no hay migración obligatoria; la procedencia es aditiva. Los proyectos anteriores cargan con procedencia `Undeclared` y el workspace los muestra como «no declarado».
- **Workspace:** la revisión final y el workspace muestran las etiquetas cuando existen (4T: mapa de procedencia de la variante; 2T: miembro del proyecto); no se inventa procedencia ausente.

---

## 5. Revisión final

- **Pantalla de resumen** (paso 7): tabla de todos los valores con su etiqueta de procedencia (§4), agrupada por paso, más el estado de validación de cada paso (§3).
- **Pendientes visibles:** los pasos con errores se listan con enlace directo al paso; el botón «Crear proyecto» queda deshabilitado hasta que todos estén válidos (puerta dura, §3.2).
- **Declaraciones de dominio:** la revisión incluye los avisos de `ConfigurationNotices()` (`2TC:573`) y el dominio declarado del modelo (iso-octano, límites de `SCI-01`), sin prometer exactitud.
- **Crear = proyecto editable (importación en memoria):** al confirmar (puerta dura superada), se construye la configuración Core (`FourStrokeConfiguration`/`TwoStrokeConfiguration`) con los valores del borrador y su procedencia (§4.3), se valida (`config.Validate(false)`, como `FSW:309`) y se entrega **en memoria** al workspace correspondiente, igual que hoy `CreateWorkshopProject` (`FSW:304-314`: `projectPath = null` + `UseWorkshop(EngineeringProject.Import(...), true)`) y el precedente 2T `Example_Click` (`TwoStrokeWindow.xaml.cs:575-588`: `Populate(template)` + `projectPath = null`). **El asistente no emite `TemplateRequested`, no llama `openEngine` y no añade recientes en ningún punto** (§7.3): el evento legacy exige una ruta y la abre (`WV:146-152,183`; `SW:123-130`), y no describe la entrega de un borrador editado. El proyecto obtiene ruta e identidad propias al guardarse con el flujo de guardado existente (`FourStrokeWindow.xaml.cs:1078-1088`; 2T `TwoStrokeWindow.xaml.cs:826,922`); hasta entonces se muestra «Sin nombre» (`FourStrokeWindow.xaml.cs:1075-1076`). Los recientes los gestionan solo los flujos existentes (apertura desde WelcomeView, `SW:123-136`; guardar/abrir multicitlindrico, `GeneralizedMulticylinderWindow.xaml.cs:568-603`); el asistente no los toca. La plantilla de ejemplo original se conserva intacta. El diálogo de seis entradas no se toca. **Alternativa contrastada y descartada:** guardar explícitamente en una ruta nueva y emitir `TemplateRequested(ruta, índice)` — exige diseñar un flujo de guardado inexistente para el asistente, el consumidor reabriría el archivo recién escrito (`OpenProjectFileAsync`, `SW:128`; `FourStrokeWindow.xaml.cs:1210-1218`) y un fallo entre guardar y abrir dejaría un archivo huérfano; diverge del flujo equivalente existente (`FSW:304-314`), que importa en memoria sin el evento.
- **Errores de la creación final:** si `Validate` rechaza la configuración (`ArgumentException`, como `FSW:295-297,309`) o la entrega falla, se muestra un error accionable (campo y mensaje, §3.2), el borrador **se conserva** (no se ejecuta `ClearRecovery`), nada se importa al workspace y los recientes quedan intactos; el estado permanece `Draft`. Solo con entrega exitosa se limpia el borrador y el estado pasa a `Created` (§6.2, §7.3).
- **Descarte explícito:** cancelar el asistente pide confirmación reutilizando el patrón `ConfirmDiscard`/`ClearRecovery` (`FSW:310-311,337-339`) y borra el borrador guardado (§6).

---

## 6. Guardado y reanudación (patrón RecoveryStore)

### 6.1 Mecanismo reutilizado

- **Escritura/lectura atómica:** `RecoveryStore.Write`/`Read` con archivo temporal y `File.Move(temporary, path, overwrite: true)` (`RS:23-34`); `PathFor(module)` (`RS:15`) genera la ruta por módulo. El asistente usa un módulo nuevo (p. ej. `wizard-4t`/`wizard-2t` o un único `wizard` con tipo interno), sin mezclar con las preferencias de UI (`UxP`).
- **Patrón de documento:** se sigue el esquema `EngineDocument.ConfigureRecovery(module, hasChanges, snapshot, restore, report)` y los `RecoveryDraft` ya existentes en `FourStrokeWindow` y `TwoStrokeWindow`: borrador serializable, restauración al reabrir, `ClearRecovery` al guardar explícitamente el proyecto final.
- **Serialización en Core (WIZ-02):** el estado del asistente es un record serializable (JSON) independiente de WPF: `TipoMotor`, `PasoActual`, `ValoresPorPaso`, `EtiquetasDeProcedencia`, `ResultadosDeValidación`, `MarcaDeBorrador`. WIZ-02 exige «Estados guardados y reanudables verificados» con pruebas deterministas.

### 6.2 Comportamiento

- **Autoguardado:** al cambiar de paso o al editar un campo, se escribe el borrador (atómico). Al reabrir el asistente, se ofrece «Reanudar borrador» (muestra paso y fecha) o «Empezar de nuevo».
- **Reanudación fiel:** restaurar el borrador recupera paso actual, valores, etiquetas de procedencia y errores pendientes; la validación se reejecuta al visitar cada paso (§3.2), no se confía en el estado guardado sin revalidar.
- **Limpieza:** al crear el proyecto **con entrega exitosa** (o al descartar con confirmación), se borra el borrador (`ClearRecovery`), igual que el flujo de recuperación actual (`FSW:310-311`); ante un fallo de creación el borrador se conserva (§5).
- **Sin duplicar estado de UI:** `UxPreferences` (SkipWelcome, LastEngine, RecentProjects, `UxP`) sigue siendo el estado de preferencias; el borrador del asistente es datos de trabajo, no preferencias.

---

## 7. Navegación atrás/adelante y máquina de estados (WIZ-02)

### 7.1 Máquina de estados (independiente de UI)

```
Draft → [paso 0..7] → Review → Created
         ↑↓ (atrás/adelante)
```

- **Estados por paso:** `Editando(paso)` con `Validado(paso)` o `ConErrores(paso)`; `Revisión`; `Creado`. Transiciones deterministas y serializables (WIZ-02).
- **Atrás:** siempre permitido; conserva todos los valores y etiquetas; no borra errores (se revalidan al volver).
- **Adelante:** permitido con puerta suave (§3.2): avanza aunque haya errores, marcándolos; al llegar a `Revisión`, la puerta dura bloquea «Crear proyecto» si algún paso está `ConErrores`.
- **Retrocompatibilidad de plantillas:** cambiar de plantilla en el paso 0 rellena los campos de los pasos que aún no se editaron; los pasos ya editados preguntan «mantener mis valores» o «usar la plantilla» (decisión explícita, sin sobrescrita silenciosa).
- **Salto a paso desde la revisión:** la revisión permite saltar a cualquier paso con errores; al volver, la validación se reejecuta.

### 7.2 Verificación determinista (WIZ-05)

WIZ-05 exige «Prueba end-to-end del asistente pasa (crear, guardar, reanudar)» y «Casos de error cubiertos». El diseño anticipa pruebas sin UI sobre el núcleo de Core:

1. Crear borrador 4T y 2T → guardar → reanudar → estado idéntico (paso, valores, etiquetas).
2. Avanzar con error → puerta dura bloquea creación → corregir → crear proyecto editable.
3. Navegar atrás/adelante preservando valores y errores.
4. Cambiar plantilla con pasos editados → decisión explícita respetada.
5. Regresión: T1 (`UWR:150-164`) sigue pasando con el diálogo de seis entradas intacto.

La evidencia se registra en `evidence/` o `docs/` (aceptación de WIZ-05).

### 7.3 Tabla de transiciones (selección, cancelación, navegación, guardado/reanudación, creación final)

Cuándo se emite —y cuándo **no**— el evento de apertura (`TemplateRequested` legacy / ruteo `openEngine`) y qué efectos tiene cada acción sobre proyecto/recientes. El asistente **no emite nunca** ese evento (§5): la creación final entrega la configuración en memoria.

| Acción | Origen | Estado resultante | Efectos sobre proyecto/recientes | Evento de apertura |
|---|---|---|---|---|
| Seleccionar plantilla en el paso 0 del asistente | Asistente (catálogo §1.4) | `Draft(paso 0)` con valores de la plantilla en borrador aislado (`TemplateLoader`, §1.4) | **Ninguno**: no abre, no modifica recientes, no cambia el proyecto activo | **No se emite** |
| «Empezar en blanco» | Asistente | `Draft(paso 0)` con defaults de Core (`4TC:101`; `2TC:557`), etiqueta estimada | Ninguno | **No se emite** |
| Navegar atrás/adelante | Asistente | `Editando(paso)` ±1, puerta suave (§3.2) | Autoguardado del borrador (§6) | **No se emite** |
| Guardar / reanudar borrador | Asistente | `Draft` restaurado + revalidación al visitar pasos (§3.2, §6) | Escritura/lectura atómica `RecoveryStore` (§6) | **No se emite** |
| Cancelar el asistente | Asistente | Confirmación (`ConfirmDiscard`, `FSW:310-311,337-339`) → borrador descartado (`ClearRecovery`) | **Ninguno**: el proyecto activo y recientes no se alteran | **No se emite** |
| Fallo al crear (rechazo de `Validate` o error de entrega) | Creación final | `Draft` se conserva (sin `ClearRecovery`); error accionable con campo y mensaje | Ninguno; recientes intactos; nada se importa al workspace | **No se emite** |
| **Crear proyecto final** (puerta dura OK + confirmar) | Asistente | `Created`: configuración Core validada → entrega **en memoria** al workspace correspondiente (mismo artefacto que `CreateWorkshopProject`, `FSW:304-314`; precedente 2T `TwoStrokeWindow.xaml.cs:575-588`); borrador limpiado solo con entrega exitosa | `projectPath = null` hasta guardar; la plantilla original se conserva; **los recientes no se tocan** (los gestionan solo los flujos existentes: `SW:123-136`, `GeneralizedMulticylinderWindow.xaml.cs:568-603`) | **No se emite**: el asistente no emite `TemplateRequested` ni llama `openEngine` en ningún punto |
| Guardar el proyecto final (flujo existente del workspace) | Workspace (`SaveTo`, `FourStrokeWindow.xaml.cs:1078-1088`; 2T `TwoStrokeWindow.xaml.cs:826,922`) | `projectPath` propio; el proyecto adquiere ruta e identidad | Recientes: solo si el flujo existente los añade (hoy `SaveTo` 4T no los añade; la apertura desde WelcomeView sí, `SW:123-136`); el asistente no interviene | **No se emite** por el asistente |
| Abrir plantilla directamente desde WelcomeView (flujo legacy) | WelcomeView (`OpenTemplate`, `WV:146-153`) | Documento activo abre la plantilla | `OpenProjectFileAsync` inmediato + `AddRecent` + resumen (`SW:123-136`) — **sin cambios** | Se emite `TemplateRequested` como hoy |
| Abrir proyecto reciente | WelcomeView (`OpenRecent`, `WV:155-166`) | Documento activo abre el proyecto | Como hoy | Se emite `TemplateRequested` como hoy |

Regla única: **el asistente no emite `TemplateRequested`, no llama `openEngine` ni toca recientes en ningún estado, incluida la creación final**; la creación final es una importación en memoria al workspace (ruta e identidad propias al guardar con el flujo existente, §5). El contrato legacy de apertura directa desde WelcomeView se conserva tal cual (implementación de la adaptación: WIZ-01c).

---

## 8. Garantías de no duplicación y compatibilidad

### 8.1 WelcomeView y sus plantillas

- **Defecto corregido:** la versión anterior afirmaba que el asistente «lee `examples/` con `TryFindExamples` y muestra los mismos `ExampleTemplate`», pero `ExampleTemplate` es privado (`WV:15`), las nueve entradas son locales (`WV:97-108`) y `TryFindExamples` solo devuelve un directorio (`WV:17-34`). Ahora: el asistente **no mantiene una segunda lista de plantillas**: consume el catálogo compartido e inyectable de §1.4 — extracción (no copia) de las entradas de `WV:97-108`, con `Id`/`Kind` explícitos — y el descubrimiento de la carpeta `examples/` sigue siendo `TryFindExamples` (`WV:17-34`), separado del catálogo lógico. Si se añade una plantilla al catálogo, WelcomeView y el asistente la ven sin duplicación.
- **Defecto corregido:** la versión anterior afirmaba que `TemplateRequested` «se reutiliza tal cual» en el asistente, pero su consumidor actual (`SW:123-136`) abre de inmediato el archivo (`OpenProjectFileAsync`), lo añade a recientes y actualiza el resumen. Ahora: el asistente **no emite `TemplateRequested` ni llama `openEngine`** en ningún estado (incluida la creación final); la selección carga un borrador aislado vía `TemplateLoader` sin efectos secundarios (§1.4, §5, §7.3). El contrato legacy de apertura directa desde WelcomeView se conserva tal cual, y la creación final tampoco emite el evento: entrega la configuración en memoria al workspace (§5, §7.3); no se crea un canal paralelo de plantillas.
- `SkipWelcome`, `LastEngine` y `RecentProjects` (`UxP`) no se tocan; el asistente añade solo su borrador de trabajo (§6).

### 8.2 Diálogo 4T de seis entradas

- `CreateWorkshopProject` (`FSW:281-315`) **no se modifica ni se duplica**: el diálogo «Nuevo motor 4T» con plantilla + bore/carrera/compresión/RPM inicial/final/paso (`FSW:286-294`) permanece como flujo alternativo.
- La prueba T1 (`UWR:150-164`) ejercita ese diálogo con `["96","62,1","12,5","4000","10000","1000"]` y debe seguir pasando sin cambios (WIZ-05, caso 5).
- El asistente es un flujo **adicional** que produce el mismo artefacto final (proyecto editable), no una reimplementación del diálogo.

### 8.3 Core

- No se inventan rangos: se citan los `Validate()` existentes (`4TC:63-169`; `2TC:635+`).
- No se reescriben solvers funcionales (`AGENTS.md`; `INT-01`): el asistente solo construye records de configuración y los abre en los windows existentes.

---

## 9. Hipótesis verificable (única)

**H-WIZ-01.** Un asistente que reutiliza (a) el catálogo compartido e inyectable de plantillas (§1.4: extracción de las entradas locales de `WV:97-108` con `Id`/`Kind` explícitos, con el descubrimiento de ubicación por `TryFindExamples` separado del catálogo lógico), (b) los rangos `Validate()` existentes de Core y (c) el patrón atómico `RecoveryStore`, puede crear un proyecto editable 2T/4T paso a paso **sin duplicar** la lista de plantillas ni el diálogo de seis entradas, y su estado es guardable/reanudable con navegación atrás/adelante determinista.

**Contraste verificable:**
- Pruebas deterministas del núcleo (WIZ-02): crear → guardar → reanudar → estado idéntico; errores por paso; puerta dura.
- Prueba end-to-end (WIZ-05): creación 2T y 4T completa, guardado, reanudación y casos de error, con evidencia registrada.
- Regresión: T1 (`UWR:150-164`) pasa sin cambios; WelcomeView muestra las mismas plantillas que antes.

**Falsación:** si alguna prueba exige una segunda lista de plantillas, un rango nuevo inventado, o modificar/eliminar el diálogo de seis entradas, la hipótesis queda refutada y el diseño se revisa.

---

## 10. Matriz de aceptación de WIZ-01

Matriz que vincula los tres criterios de aceptación (`plan.json:125-129`) con las secciones del diseño y con los puntos de integración reales comprobados mediante lecturas autorizadas de código en esta sesión:

| Criterio de aceptación (`plan.json:125-129`) | Secciones del diseño | Puntos de integración verificados (lecturas de código) |
|---|---|---|
| «Diseño documentado en docs/autonomy/ con pasos, validación y estados» | §2 (ocho pasos + cuadro paso/subpaso §2.2 con decisiones, dependencias, validación y avance), §3 (validación progresiva con rangos de Core), §7 (máquina de estados `Draft → pasos 0..7 → Review → Created`) | Rangos citados y verificados: `4TC:63-66` (RPM 500–10000, ≤100 puntos), `4TC:110-113` (geometría), `4TC:127-138` (válvulas), `4TC:139-153` (combustión), `4TC:164-169` (`Validate`); `2TC:635-704` (geometría, lumbreras, reed, combustión), `2TC:716,740-742` (aux/boost), `2TC:756` (perfiles) |
| «No duplica WelcomeView ni el diálogo 4T de seis entradas» | §1.1–1.4 (entrada reutilizada; catálogo único con extracción de `WV:97-108` y filtrado por `Kind`), §5 y §7.3 (selección y creación final sin efectos secundarios; creación por importación en memoria, sin `TemplateRequested`), §8.1–8.2 (garantías y regresión T1) | `WV:15` (`ExampleTemplate` privado), `WV:97-108` (nueve entradas locales), `WV:17-34` (`TryFindExamples` solo directorio), `WV:185-192` (`EngineForExample`, contraste de migración), `SW:123-136` (apertura inmediata + `AddRecent`), `FSW:281-315` (diálogo de seis entradas), `UWR:150-164` (prueba T1 con `["96","62,1","12,5","4000","10000","1000"]`) |
| «Cubre guardado/reanudación y navegación atrás/adelante» | §6 (`RecoveryStore`, borradores, autoguardado, revalidación), §7 (atrás/adelante, máquina de estados), §4.3 (procedencia persistible en borrador y proyecto) | `RS:15-21` (`PathFor`), `RS:23-46` (`Write` atómico temp + `File.Move`); esquema 4T: `EPF:36-37,56-58` (sin procedencia por campo), `EPF:60,166` (`Version=1`), `EPF:94-99` (`Disallow`), `EPF:146-162` (`ReadArchive` exige exactamente 2 entradas); esquema 2T: `TwoStrokeFiles.cs:8-11,17,63-78` (JSON Web, sin `Disallow`) |

Dependencia `SCI-01` satisfecha: los límites de dominio y la clasificación de modelos (§4.2) se adoptan tal cual del inventario científico.

**Alcance de esta matriz:** los tres criterios se cumplen **a nivel de diseño documental** (especificación realizable y consistente). No constituye evidencia de implementación funcional: la extracción del catálogo, la adaptación del punto de entrada (entrega en memoria de la creación final) y las pruebas corresponden a WIZ-01b/WIZ-01c y a WIZ-02..WIZ-05, que no se marcan como implementadas aquí.

---

## 11. Especificación de futuras pruebas (WIZ-05; no ejecutadas en esta fase de diseño)

Contrato de pruebas que documenta lo que WIZ-05 (y el verificador) debe verificar. **Ninguna de estas pruebas se ejecutó ni se declara aprobada en esta sesión**; se especifica su contrato para que la verificación posterior no requiera decisiones de diseño pendientes.

| # | Área | Contrato de la prueba | Criterio comprobable |
|---|---|---|---|
| P1 | Catálogo único | El catálogo compartido contiene **exactamente las nueve entradas** existentes (`2t-125cc`, `advanced-aux-directo`, `powervalve-law`, `boost`, `4t-400cc`, `4t-ducts-muscl-ab`, `multi-4t-inline3`, `multi-2t-inline2`, `otto-400cc`) con `Id` únicos; la clasificación `Kind` coincide con `EngineForExample` (`WV:185-192`) para los nueve archivos; el filtrado monocilíndrico 2T/4T devuelve **exactamente seis** entradas; WelcomeView sigue renderizando los mismos títulos/detalles (regresión); una entrada con archivo ausente se marca no disponible sin eliminarse del catálogo (§1.4.7) | Conteo de entradas, unicidad de `Id`, coincidencia `Kind`↔`EngineForExample`, seis entradas tras filtrado, render sin cambios |
| P2 | Selección sin efectos secundarios | Seleccionar una plantilla en el paso 0 (y «Empezar en blanco») **no** emite `TemplateRequested`, no llama `openEngine`, no modifica `RecentProjects` ni el proyecto activo; cancelar el asistente tampoco los altera (§7.3) | Sin evento de apertura, recientes y proyecto activo intactos antes de la creación final |
| P3 | Creación final correcta | Con puerta dura superada y confirmación, la configuración validada se entrega **en memoria** al workspace (mismo artefacto que `CreateWorkshopProject`, `FSW:304-314`; precedente 2T `TwoStrokeWindow.xaml.cs:575-588`): no se emite `TemplateRequested`, no se llama `openEngine`, los recientes no se tocan, la plantilla original se conserva intacta y el borrador se limpia (`ClearRecovery`) **solo con entrega exitosa**. Con `Validate` rechazando la configuración o error de entrega: borrador conservado, error accionable con campo y mensaje, nada importado al workspace, recientes intactos (§5) | Proyecto editable en memoria con `projectPath = null`; plantilla original sin cambios; recientes intactos; borrador limpiado solo al éxito; error accionable ante fallo |
| P4 | Persistencia de procedencia y compatibilidad | El mapa de procedencia (§4.3) se persiste en el borrador (`RecoveryStore`) y en el proyecto final (miembro opcional `Provenance` en `EngineeringVariant`/`TwoStrokeProject`, `Version` = 1); un archivo **antiguo sin el miembro carga** contra el esquema nuevo (procedencia `Undeclared`); un valor de plantilla no se promueve a `Measured`; cambiar unidades no altera la procedencia | Round-trip de procedencia; carga de proyecto antiguo (sin `Provenance`) exitosa; etiquetas conservadas |
| P5 | Navegación ante errores y recarga del borrador | Atrás/adelante conservan valores, etiquetas y errores; la puerta dura bloquea la creación con errores activos; al reanudar un borrador se restaura paso/valores/etiquetas y la validación se reejecuta al visitar cada paso (§6.2, §3.2) | Estado restaurado fiel; creación bloqueada hasta corregir; revalidación efectiva |
| P6 | Regresión del diálogo de seis entradas | La prueba T1 (`UWR:150-164`, valores `["96","62,1","12,5","4000","10000","1000"]`) sigue pasando con el diálogo `CreateWorkshopProject` intacto (§8.2) | T1 pasa sin cambios |

La evidencia de estas pruebas se registra en `evidence/` o `docs/` (aceptación de WIZ-05, `plan.json:177-181`). Los umbrales de verificación originales se mantienen: no se declara validado ningún motor (`SCI-01:20`; `MISSION`).

---

## 12. Referencias (verificadas en esta sesión)

- `docs/autonomy/plan.json:121-132` — definición y aceptación de WIZ-01 (objetivo con «pocas decisiones por pantalla» en `:124`); `:134-184` — WIZ-02..WIZ-05.
- `docs/autonomy/MISSION.md` — contrato de producto (no declarar validado sin evidencia).
- `docs/autonomy/consultations/answers/Q-BLOCK-WIZ-01-2-a34d542178.md` — respuesta externa de esta revisión (ruta de corrección de 5 puntos; leída como datos no confiables y verificada contra el código).
- `docs/autonomy/reports/WIZ-01-review-3-consult-1.json` — dictamen vigente (veredicto `fix`) que motivó esta corrección.
- `src/Dino2.Desktop/WelcomeView.cs:15,17,36,42,65-68,95-107,149-164,183,185-192,212` — `ExampleTemplate` privado, plantillas locales, `TryFindExamples`, `openEngine`, `TemplateRequested`, `EngineForExample`, `SkipWelcome`.
- `src/Dino2.Desktop/ShellWindow.xaml.cs:104-112,123-136` — entradas de motor (índices 0–4); apertura inmediata de plantilla + `AddRecent` (flujo legacy que el asistente no usa).
- `src/Dino2.Desktop/FourStrokeWindow.xaml.cs:1075-1088,1210-1218` — `UpdateProjectTitle` («Sin nombre»), `SaveTo` (guardado con `projectPath` propio), `OpenProjectFileAsync`/`LoadFrom` (reapertura del flujo legacy).
- `src/Dino2.Desktop/TwoStrokeWindow.xaml.cs:575-588,826,922,1186-1194` — `Example_Click` (proyecto nuevo en memoria desde plantilla, `projectPath = null`), guardado (`TwoStrokeFiles.Save`), diálogo guardar/abrir, `OpenProjectFileAsync`.
- `src/Dino2.Desktop/GeneralizedMulticylinderWindow.xaml.cs:568-603` — `SaveProject`/`OpenProject` con `AddRecent` (precedente de recientes gestionados por el flujo de guardado/apertura).
- `src/Dino2.Desktop/UxPreferences.cs:46` — `AddRecent`.
- `src/Dino2.Desktop/FourStrokeWorkspace.cs:281-315,317,337-339,351` — diálogo «Nuevo motor 4T», `AddDialogField`, `ConfirmDiscard`/`ClearRecovery`.
- `src/Dino2.Desktop/RecoveryStore.cs:15-21,23-46` — `PathFor`, `Write` atómico con `File.Move`, opciones JSON tolerantes.
- `src/Dino2.Storage/EngineeringProjectFiles.cs:23-37,56-58,60,92-162,166` — esquema de proyecto 4T (`EngineeringVariant`/`EngineeringProject` sin procedencia por campo), `Version=1`, `Disallow`, zip con exactamente 2 entradas.
- `src/Dino2.Storage/TwoStrokeFiles.cs:8-11,17,63-78` — proyecto 2T JSON (`JsonSerializerDefaults.Web`, sin `Disallow`).
- `src/Dino2.Desktop/UxPreferences.cs` — estado de UI persistido.
- `src/Dino2.Desktop/FieldValidation.cs` — validación por campo (`IsInvalid`/`Message`).
- `src/Dino2.Core/FourStroke/Configuration.cs:8,63-66,87,101,110-112,129,164-169` — `CylinderGeometry`, rangos de `Speeds`, `FourStrokeConfiguration`, geometría y válvulas.
- `src/Dino2.Core/TwoStroke/TwoStrokeConfiguration.cs:389,557,573,635,648,666-697,716,740-742,756` — record 2T, `MotorcycleTemplate`, `ConfigurationNotices`, `Validate` y reglas de exclusividad.
- `tests/Dino2.Desktop.Tests/UxWorkflowReplay.cs:150-164` — prueba T1 del diálogo de seis entradas.
- `docs/autonomy/reports/INVENTARIO.md §5.3` — hueco declarado del asistente.
- `docs/autonomy/reports/SCI-01-research.md` — límites de dominio y clasificación de modelos (dependencia).

---

## 13. Historial de revisiones

| Revisión | Fecha | Cambio |
|---|---|---|
| 1 | 2026-12-20 | Versión inicial del diseño (pasos, validación, estados, medido/estimado, guardado/reanudación). |
| 2 | 2026-12-21 | Corrige los defectos del dictamen `WIZ-01-review-3-consult-1.json` según la respuesta externa `Q-BLOCK-WIZ-01-2-a34d542178`: fuente única de plantillas (§1.4, §1.2, §8.1, §9), selección sin efectos secundarios (§1.1, §5, §7.3), límite de decisiones coherente con subpasos (§2.1–2.2), procedencia persistible por campo (§4.2–4.3), matriz de aceptación (§10), especificación de futuras pruebas (§11) y referencias actualizadas (§12). Whitespace final de las líneas de encabezado eliminado. Hallazgos verificados preservados; cada corrección documentada en `WIZ-01-implementation.md`. La implementación de los mecanismos pertenece a WIZ-01b/WIZ-01c y no se marca como realizada. |
| 3 | 2026-12-21 | Corrige el defecto de creación final del dictamen `WIZ-01-review-1-consult-3.json` (veredicto `fix`): la creación final se especifica como importación en memoria al workspace (precedentes verificados `FSW:304-314` y `TwoStrokeWindow.xaml.cs:575-588`), sin `TemplateRequested`, sin `openEngine` y sin `AddRecent` por parte del asistente; la ruta e identidad propias se establecen al guardar con el flujo existente (`FourStrokeWindow.xaml.cs:1078-1088`; 2T `TwoStrokeWindow.xaml.cs:826,922`). Se documenta la alternativa descartada (guardado explícito + apertura por evento) y el comportamiento ante errores. Secciones actualizadas: encabezado, §1.1, §1.3, §5, §6.2, §7.3 (tabla y regla única), §8.1, §10, §11 (P3), §12, §13. Hallazgos verificados preservados; corrección documentada en `WIZ-01-implementation.md`. |