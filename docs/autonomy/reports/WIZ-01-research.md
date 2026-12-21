# WIZ-01 · Diseño del asistente de creación 2T/4T

**Destino previsto en el repositorio:** `docs/autonomy/reports/WIZ-01-research.md`  
**Rol:** investigador/diseñador, sin edición de producto en esta sesión.  
**Tarea:** `WIZ-01`, stream `wizard`, depende de `SCI-01`.  
**Fecha de la copia analizada:** 2026-12-20.

> **Declaración de método.** En esta sesión no se editó código de producto, no se ejecutaron pruebas ni suites, no hubo acceso web y no se instalaron herramientas. La exploración usó `read`/`glob`/`grep` y comandos Git de solo lectura. Todas las citas de línea verificadas en esta sesión se citan con `archivo:línea`. Este texto es el contenido completo del informe para su archivo; no se afirma que ya esté guardado en el destino previsto.

Abreviaturas: `WV` = `src/Dino2.Desktop/WelcomeView.cs`; `FSW` = `src/Dino2.Desktop/FourStrokeWorkspace.cs`; `SW` = `src/Dino2.Desktop/ShellWindow.xaml.cs`; `RS` = `src/Dino2.Desktop/RecoveryStore.cs`; `UxP` = `src/Dino2.Desktop/UxPreferences.cs`; `FV` = `src/Dino2.Desktop/FieldValidation.cs`; `4TC` = `src/Dino2.Core/FourStroke/Configuration.cs`; `2TC` = `src/Dino2.Core/TwoStroke/TwoStrokeConfiguration.cs`; `UWR` = `tests/Dino2.Desktop.Tests/UxWorkflowReplay.cs`; `INV` = `docs/autonomy/reports/INVENTARIO.md`; `SCI-01` = `docs/autonomy/reports/SCI-01-research.md`.

---

## 0. Resumen ejecutivo

1. **El hueco está documentado.** `INV §5.3` declara que «No existe asistente de creación paso a paso 2T/4T»: hoy la creación es un diálogo de seis entradas (`FSW:281-315`) o la apertura directa de una plantilla de ejemplo (`WV:95-107,149-164`).
2. **El diseño reutiliza, no duplica.** El asistente consume la lista de plantillas ya descubierta por `TryFindExamples` (`WV:17,95-107`) y los rangos de validación ya existentes en Core (`4TC:63-169`; `2TC:635+`). No se copia la lista de plantillas ni se recrea el diálogo de seis entradas.
3. **Pocas decisiones por pantalla:** esqueleto de 8 pasos (tipo+plantilla, unidades/geometría, distribución/lumbreras, admisión, escape, combustible/combustión, condiciones, revisión final), con a lo sumo 2–4 decisiones primarias por pantalla (§2).
4. **Validación progresiva sin rangos nuevos:** cada paso valida contra los `Validate()` existentes de Core; las reglas entre campos se muestran como errores de paso, no de campo (§3).
5. **Medido vs estimado por procedencia:** se reutiliza el canal `ConfigurationNotices()` (`2TC:573`) y los precedentes de procedencia del código (`CdLibrary dataKind`, `ScavengingEvidence.Measured`, `PhysicalObservation`); los valores de plantilla se etiquetan «prior estimado», nunca «validado» (§4).
6. **Guardar/reanudar con el patrón `RecoveryStore`:** escritura atómica con archivo temporal + `File.Move` (`RS:23-34`), estado serializable del asistente en Core (WIZ-02) (§6).
7. **Navegación atrás/adelante con máquina de estados determinista** (WIZ-02, independiente de UI), con puerta suave por paso y puerta dura solo al crear el proyecto (§7).
8. **Hipótesis verificable única (§9):** un asistente que reutiliza plantillas de WelcomeView y rangos de Core puede crear un proyecto editable 2T/4T sin duplicar la lista de plantillas ni el diálogo de seis entradas, y su estado es guardable/reanudable; se verifica con pruebas deterministas (WIZ-05) y la regresión T1 (`UWR:150-164`) sigue pasando.

**Veredicto de diseño: formulado; implementación pendiente (WIZ-02..WIZ-05).** La misión exige no declarar validado nada sin datos reproducibles (`docs/autonomy/MISSION.md`); el asistente no declara validación experimental en ningún estado.

---

## 1. Puntos de entrada: reutilizar WelcomeView sin duplicar

### 1.1 Ruteo existente que se conserva

- `WelcomeView` ya enruta por índice de motor: `openEngine(0..4)` (`WV:36,149,212`), con entradas `Motor 4T`, `Motor 2T`, `Multicilíndrico 4T`, `Multicilíndrico 2T` y `Otto ideal` (`SW:104-112`), más `Calibración` y `Validación experimental` (índices 5–6).
- El evento `TemplateRequested` (`WV:183`) ya transporta `(ruta, índice)` y `ShellWindow` abre el archivo de proyecto (`SW:104-154`). El asistente emite el mismo evento al elegir una plantilla de ejemplo: **no se inventa un segundo canal de plantillas**.
- `UxPreferences.SkipWelcome` (`WV:65-68`) y `LastEngine`/`RecentProjects` (`UxP`) siguen siendo el estado de UI persistido; el asistente añade su propio estado de borrador vía `RecoveryStore` (§6), no mezclado con preferencias.

### 1.2 Cómo entra el asistente (sin duplicar plantillas)

1. **Desde WelcomeView:** cada tarjeta de motor (índices 0 y 1 para monocilíndrico 4T/2T) ofrece «Crear con asistente» además de «Abrir en blanco». El asistente arranca en el paso 0 con el tipo de motor ya fijado por el índice elegido.
2. **Desde el espacio de trabajo:** si no hay proyecto abierto, `CreateWorkshopProject` (`FSW:281`) puede ofrecer el asistente como flujo recomendado. **El diálogo de seis entradas se conserva tal cual** (no se duplica ni se elimina): la prueba T1 lo ejercita con los valores `["96","62,1","12,5","4000","10000","1000"]` (`UWR:150-164`) y debe seguir pasando sin cambios.
3. **Plantillas:** el paso «plantilla» del asistente lee el mismo directorio `examples/` mediante `TryFindExamples` (`WV:17`) y muestra los mismos `ExampleTemplate` (`WV:99-107`: 2t-125cc, advanced-aux-directo, powervalve-law, boost, 4t-400cc, 4t-ducts-muscl-ab, multi-4t-inline3, multi-2t-inline2, otto-400cc). El asistente filtra por tipo de motor (2T/4T monocilíndrico) y ofrece «Empezar en blanco». **No se copia la lista ni se mantiene una segunda fuente de plantillas.**
4. **Fuera de alcance de WIZ-01..WIZ-04:** multicilíndrico (índices 2–3) y Otto ideal (índice 4) no reciben flujo de asistente en esta tarea; el diseño los deja como extensión futura sin cambiar su entrada actual.

### 1.3 Resultado de proyecto

Al finalizar, el asistente produce el mismo artefacto que hoy produce `CreateWorkshopProject`: un proyecto editable abierto en `FourStrokeWindow`/`TwoStrokeWindow` (WIZ-03: «Proyecto editable creado al completar»). La diferencia es que todos los campos vienen prellenados y con procedencia declarada (§4), en lugar de seis entradas sueltas.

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

Reglas de pantalla:

- **Pocas decisiones:** cada paso pide como máximo 4 valores de entrada; todo lo derivado (cilindrada, CR efectiva, áreas) se muestra como lectura.
- **Unidades explícitas:** el paso 1 fija el sistema de unidades y todos los pasos posteriores muestran la unidad junto al campo; el parseo reutiliza los criterios de `FieldValidation` (Invariant/Flexible/CurrentOrInvariant, `FV`).
- **Plantilla = valores + procedencia:** al elegir plantilla, los campos se prellenan con sus valores y su etiqueta de procedencia (§4); «en blanco» deja valores por defecto del Core (`4TC:101` `Example`; `2TC:557` `MotorcycleTemplate`) etiquetados como estimados.

### 2.2 Flujo 4T (WIZ-04)

Pasos 1–6 se mapean uno a uno a los componentes de `FourStrokeConfiguration` (`4TC:87`): geometría → válvulas → conductos (admisión/escape) → termodinámica/combustión → `Speeds`/sobrealimentación. La validación de cada paso invoca los rangos existentes (`4TC:63-169`), sin añadir rangos nuevos. Los conductos MUSCL y el comparador A/B (plantilla `4t-ducts-muscl-ab.json`) se ofrecen como opción del paso 4 sin duplicar el flujo «Fijar como A → editar → comparar» que ya existe en el producto.

### 2.3 Flujo 2T (WIZ-04)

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
- **Persistencia de la etiqueta.** La etiqueta viaja con el valor en el estado serializable del asistente (§6) y se escribe en el proyecto creado, de modo que la revisión final y el workspace muestran la misma procedencia.

---

## 5. Revisión final

- **Pantalla de resumen** (paso 7): tabla de todos los valores con su etiqueta de procedencia (§4), agrupada por paso, más el estado de validación de cada paso (§3).
- **Pendientes visibles:** los pasos con errores se listan con enlace directo al paso; el botón «Crear proyecto» queda deshabilitado hasta que todos estén válidos (puerta dura, §3.2).
- **Declaraciones de dominio:** la revisión incluye los avisos de `ConfigurationNotices()` (`2TC:573`) y el dominio declarado del modelo (iso-octano, límites de `SCI-01`), sin prometer exactitud.
- **Crear = proyecto editable:** al confirmar, se construye la configuración Core (`FourStrokeConfiguration`/`TwoStrokeConfiguration`) y se abre en el workspace correspondiente, igual que hoy `CreateWorkshopProject` (`FSW:281-315`) pero con valores prellenados y procedencia. El diálogo de seis entradas no se toca.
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
- **Limpieza:** al crear el proyecto (o al descartar con confirmación), se borra el borrador (`ClearRecovery`), igual que el flujo de recuperación actual (`FSW:310-311`).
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

---

## 8. Garantías de no duplicación y compatibilidad

### 8.1 WelcomeView y sus plantillas

- El asistente **no mantiene una segunda lista de plantillas**: lee `examples/` con `TryFindExamples` (`WV:17`) y muestra los mismos `ExampleTemplate` (`WV:99-107`). Si se añade una plantilla, WelcomeView y el asistente la ven sin cambios duplicados.
- El evento `TemplateRequested` (`WV:183`) y el ruteo `openEngine` (`WV:36,149,212`) se reutilizan tal cual; no se crea un canal paralelo de apertura.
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

**H-WIZ-01.** Un asistente que reutiliza (a) la lista de plantillas descubierta por `TryFindExamples` de WelcomeView, (b) los rangos `Validate()` existentes de Core y (c) el patrón atómico `RecoveryStore`, puede crear un proyecto editable 2T/4T paso a paso **sin duplicar** la lista de plantillas ni el diálogo de seis entradas, y su estado es guardable/reanudable con navegación atrás/adelante determinista.

**Contraste verificable:**
- Pruebas deterministas del núcleo (WIZ-02): crear → guardar → reanudar → estado idéntico; errores por paso; puerta dura.
- Prueba end-to-end (WIZ-05): creación 2T y 4T completa, guardado, reanudación y casos de error, con evidencia registrada.
- Regresión: T1 (`UWR:150-164`) pasa sin cambios; WelcomeView muestra las mismas plantillas que antes.

**Falsación:** si alguna prueba exige una segunda lista de plantillas, un rango nuevo inventado, o modificar/eliminar el diálogo de seis entradas, la hipótesis queda refutada y el diseño se revisa.

---

## 10. Mapeo a la aceptación de WIZ-01

| Criterio de aceptación (`plan.json:125-129`) | Dónde se cumple |
|---|---|
| «Diseño documentado en docs/autonomy/ con pasos, validación y estados» | §2 (pasos), §3 (validación), §7 (estados/máquina) |
| «No duplica WelcomeView ni el diálogo 4T de seis entradas» | §1 (entrada reutilizada), §8.1–8.2 (garantías y regresión T1) |
| «Cubre guardado/reanudación y navegación atrás/adelante» | §6 (RecoveryStore, borradores), §7 (atrás/adelante, máquina de estados) |

Dependencia `SCI-01` satisfecha: los límites de dominio y la clasificación de modelos (§4.2) se adoptan tal cual del inventario científico.

---

## 11. Referencias (verificadas en esta sesión)

- `docs/autonomy/plan.json:121-132` — definición y aceptación de WIZ-01; `:134-184` — WIZ-02..WIZ-05.
- `docs/autonomy/MISSION.md` — contrato de producto (no declarar validado sin evidencia).
- `src/Dino2.Desktop/WelcomeView.cs:15,17,36,42,65-68,95-107,149-164,183,212` — plantillas, `TryFindExamples`, `openEngine`, `TemplateRequested`, `SkipWelcome`.
- `src/Dino2.Desktop/ShellWindow.xaml.cs:104-112` — entradas de motor (índices 0–4).
- `src/Dino2.Desktop/FourStrokeWorkspace.cs:281-315,317,337-339,351` — diálogo «Nuevo motor 4T», `AddDialogField`, `ConfirmDiscard`/`ClearRecovery`.
- `src/Dino2.Desktop/RecoveryStore.cs:15,23-34` — `PathFor`, `Write` atómico con `File.Move`.
- `src/Dino2.Desktop/UxPreferences.cs` — estado de UI persistido.
- `src/Dino2.Desktop/FieldValidation.cs` — validación por campo (`IsInvalid`/`Message`).
- `src/Dino2.Core/FourStroke/Configuration.cs:8,63-66,87,101,110-112,129,164-169` — `CylinderGeometry`, rangos de `Speeds`, `FourStrokeConfiguration`, geometría y válvulas.
- `src/Dino2.Core/TwoStroke/TwoStrokeConfiguration.cs:389,557,573,635,648,666-697,716,740-742,756` — record 2T, `MotorcycleTemplate`, `ConfigurationNotices`, `Validate` y reglas de exclusividad.
- `tests/Dino2.Desktop.Tests/UxWorkflowReplay.cs:150-164` — prueba T1 del diálogo de seis entradas.
- `docs/autonomy/reports/INVENTARIO.md §5.3` — hueco declarado del asistente.
- `docs/autonomy/reports/SCI-01-research.md` — límites de dominio y clasificación de modelos (dependencia).