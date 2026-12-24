# DEL-02-FU-01 — Informe de implementación

**Tarea:** prueba de regresión del rechazo de miembros no mapeados (`BurnLaw.EntrainmentTwoZone`) por el editor de opciones físicas de Desktop.
**Base:** informe de investigación `DEL-02-FU-01-research.md` (diseño §4, plan §5). No hay dictamen de auditoría previo para esta tarea (solo `DEL-02-review-*`, que cierran DEL-02); no hay trabajo parcial (árbol limpio al inicio, `git status --porcelain` exit 0 sin salida).
**Alcance respetado:** solo prueba. No se modificó `ScientificOptionsWindow.cs`, ni la física, ni la documentación, ni las evidencias; ninguna prueba existente se relaja.

## 1. Hallazgos previos y correcciones

Único hallazgo concreto aplicable (de `DEL-02-implementation.md:110`, §8): no existe prueba automatizada del rechazo de miembros no mapeados; la garantía documental («entrainment no activable desde Desktop», `docs/manual-desktop.md:17`, `evidence/dino2-1.7-entrainment/DESKTOP.md:3`, `MATRIZ-LIMITACIONES.csv:14` E13) descansaba solo en lectura de código (`ScientificOptionsWindow.cs:89-96`).

| Hallazgo | Archivo | Corrección | Caso de regresión |
|---|---|---|---|
| Falta prueba del rechazo por `UnmappedMemberHandling.Disallow` | `tests/Dino2.Desktop.Tests/ScientificOptionsRejectionSmoke.cs` (nuevo) + enganche en `tests/Dino2.Desktop.Tests/Program.cs` (2 líneas) | Test que ejercita `ScientificOptionsWindow.Read<T>` real (ruta de producción, sin duplicar opciones ni automatizar WPF) con control positivo y caso negativo para 2T y 4T | Si mañana se expone `BurnLaw` en un record del editor o `Disallow` pasa a `Skip`, el aserto correspondiente lanza y la suite rompe: la deriva deja de ser silenciosa (P3 de la investigación) |

Riesgos de diseño de la investigación mitigados:
- **H4 (falso positivo por `RespectRequiredConstructorParameters`):** los baselines incluyen todos los parámetros de constructor (2T: 8, `ScientificOptionsWindow.cs:13-15`; 4T: 3, `:63-64`), y el control positivo confirma que el baseline deserializa; la única diferencia causal del caso negativo es el miembro no mapeado.
- **P4 (mensaje no verificado):** el aserto exige que el mensaje contenga `burnLaw`; la subcadena se confirmó con el mensaje real observado en la primera ejecución (ver §3), no por suposición de framework.

## 2. Archivos modificados

- `tests/Dino2.Desktop.Tests/ScientificOptionsRejectionSmoke.cs` (nuevo): clase estática `Run()` sin dependencias de ventana (patrón `Check` de `ProductReleaseSmoke.cs:17-21`); helper genérico `ExpectRejection<T>`; payload `"burnLaw":"EntrainmentTwoZone"` (camelCase por `JsonSerializerDefaults.Web`, `ScientificOptionsWindow.cs:89`).
- `tests/Dino2.Desktop.Tests/Program.cs` (+2 líneas):
  - Enganche en la ruta por defecto (junto a `UiPolishSmoke.Run()`, antes de `Desktop smoke checks passed`): el verificador ejecuta la suite sin argumentos y esta ruta queda ejercitada (diseño §4.3 de la investigación).
  - Selector focal nuevo `--options-rejection`: permite ejecutar solo la prueba afectada sin la batería completa (política: «ejecuta solo las pruebas concretas afectadas»). No sustituye al enganche por defecto; ambas rutas coexisten.
- `git diff --stat`: `Program.cs | 2 ++`; `git status --porcelain`: `M Program.cs` + `?? ScientificOptionsRejectionSmoke.cs`. Sin otros cambios.

## 3. Comandos ejecutados y resultados reales

| Comando | Resultado |
|---|---|
| `git status --porcelain` (inicio) | exit 0, sin salida (árbol limpio) |
| `dotnet build tests/Dino2.Desktop.Tests -c Release --nologo` (1.ª vez) | exit 1; 4 errores CS8321/CS0103 (`Check` local no visible desde `ExpectRejection`); corregido moviendo `Check` a método privado estático |
| `dotnet build tests/Dino2.Desktop.Tests -c Release --nologo` (2.ª vez) | «Compilación correcta. 0 Advertencia(s) 0 Errores» — criterio de compilación cumplido |
| `dotnet run --project tests/Dino2.Desktop.Tests -c Release --no-build -- --options-rejection` | 4 líneas `PASS options-reject …` (control positivo 2T, negativo 2T, control positivo 4T, negativo 4T), sin excepciones impresas. El ejecutor no imprimió código de salida explícito (mismo comportamiento que en UX-02-implementation.md:40); cualquier `Check` fallido lanza excepción y habría imprimido error con exit 1, por lo que la secuencia completa de PASS confirma el término sin fallo |
| `git diff --stat` / `git status --porcelain` (cierre) | exit 0; diff acotado a los 2 archivos citados |

Mensajes reales observados en el caso negativo (evidencia de P4, capturados en la primera ejecución):
- 2T: `The JSON property 'burnLaw' could not be mapped to any .NET member contained in type 'Dino2.Desktop.TwoStrokeScientificOptions'.`
- 4T: `The JSON property 'burnLaw' could not be mapped to any .NET member contained in type 'Dino2.Desktop.FourStrokeScientificOptions'.`

La subcadena fijada en el aserto es `burnLaw`, presente en ambos mensajes reales. No se fabricó ningún exit ni PASS: los registros proceden de la salida real de los comandos.

## 4. Verificación de límites y casos negativos

- **Caso negativo 2T y 4T:** `Read<T>` con baseline + `"burnLaw":"EntrainmentTwoZone"` lanza `JsonException` (tipo exacto exigido por la aceptación) y el mensaje identifica al miembro no mapeado; esto distingue el rechazo por `Disallow` de cualquier otro `JsonException`.
- **Control positivo:** el mismo baseline sin el miembro deserializa sin error y no devuelve `null` (un `null` habría lanzado `ArgumentException`, `ScientificOptionsWindow.cs:99`): aísla la causa causal del rechazo.
- **Sin relajar pruebas existentes:** el diff solo añade; ninguna aserción previa se modificó (`git diff` revisado).
- **Comportamiento del editor intacto:** `ScientificOptionsWindow.cs` sin cambios (confirmado por `git status`).

## 5. Limitaciones e incertidumbre

- **Comprobación de sensibilidad (§5.3 de la investigación, mutación temporal `Disallow`→`Skip` o añadir `BurnLaw` a un record): NO ejecutada.** La tarea prohíbe cambiar el editor y la política de checkpoints prohíbe sobrescribir/borrar; el control positivo ya aísla la causalidad (mismo baseline pasa; solo el miembro extra falla), por lo que la mutación es opcional y se deja sin ejecutar. Queda registrada como pendiente opcional para el verificador.
- **Suite de Desktop completa (ruta por defecto sin argumentos): no ejecutada en esta ronda.** La política operativa limita la ejecución a las pruebas concretas afectadas; el orquestador ejecutará las suites de aceptación requeridas tras la auditoría. El enganche en la ruta por defecto está en el código y compilado; su ejecución completa queda para el verificador.
- El mensaje de `System.Text.Json` es texto de framework en inglés; el aserto fija solo la subcadena `burnLaw` (estable y observada), no el wording completo, para no acoplar la prueba a redacción de framework no garantizada.
- No se consultaron fuentes externas: la regresión es de configuración/serialización y toda la evidencia es local y reproducible con los comandos de §3.
- La prueba fija la frontera de serialización del editor; no valida la física de entrainment ni su dominio en el solver. E13 (`MATRIZ-LIMITACIONES.csv:14`) permanece BLOQUEADO por sus propios criterios.

## 6. Estado

Implementación completada y verificada con la prueba focal afectada (4/4 PASS, compilación 0/0). Criterios de aceptación: (1) prueba de rechazo 2T y 4T — cumplido y ejecutado; (2) sin relajar pruebas ni tocar el editor — cumplido (diff revisado); (3) compilación limpia — cumplido; suite de Desktop completa — pendiente de ejecución por el verificador (ruta por defecto enganchada y compilada).